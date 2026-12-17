using System;
using System.Collections.Generic;
using System.IO;
using DarkSpace.Core.Sandbox;

namespace DarkSpace.Core.Ranks;

/// <summary>
/// Детерминированный сервис знаков отличия и рангов Phase 1: принимает игровые события,
/// накапливает счётчики, повышает степени с учётом порогов и пререквизитов, начисляет
/// баллы отличия, вычисляет ранг 1…10 и открывает косметические титулы.
/// </summary>
/// <remarks>
/// <para>
/// Сервис — чистое ядро без движка, сети и системных часов: время передаётся явно
/// (<c>gameSecond</c>), случайность не используется, косметические «сияния» повышений
/// выводятся из детерминированных сидов <see cref="RankSeeds"/>.
/// </para>
/// <para>
/// Повышения только накапливаются: степень, однажды полученная, не снижается, а баллы и ранг
/// детерминированно выводятся из степеней. Повторное событие на максимуме не дублирует баллы.
/// </para>
/// <para>
/// <b>Песочница.</b> Если сервис создан с включённой <see cref="SandboxConfig"/>, состояние
/// помечается изолированным (<see cref="IsSandboxIsolated"/>), а события и переоценка не меняют
/// прогресс, баллы, ранг и награды (результат помечается <see cref="RankEvaluationResult.SuppressedBySandbox"/>).
/// Песочный сейв нельзя загрузить в обычной игре, а обычный — в песочнице
/// (<see cref="FromState"/> и <see cref="FromJson"/> бросают <see cref="InvalidDataException"/>).
/// </para>
/// </remarks>
public sealed class RankService
{
    private readonly ulong _worldSeed;
    private readonly ulong _seedRoot;
    private readonly Dictionary<RankEventKind, long> _counters = new();
    private readonly Dictionary<string, int> _degrees = new(StringComparer.Ordinal);
    private readonly Dictionary<string, long> _unlockedAt = new(StringComparer.Ordinal);
    private bool _sandboxIsolated;
    private long _currentSecond;
    private string _activeTitleId = string.Empty;

    private RankService(ulong worldSeed, SandboxConfig? sandbox)
    {
        _worldSeed = worldSeed;
        _seedRoot = RankSeeds.Root(worldSeed);
        _sandboxIsolated = IsSandboxEnabled(sandbox);
    }

    /// <summary>Мировой сид сервиса.</summary>
    public ulong WorldSeed => _worldSeed;

    /// <summary>Корневой детерминированный сид косметики <see cref="RankSeeds.Root"/>.</summary>
    public ulong SeedRoot => _seedRoot;

    /// <summary>Активна ли изоляция песочницы (прогресс и награды не меняются).</summary>
    public bool IsSandboxIsolated => _sandboxIsolated;

    /// <summary>Последняя обработанная игровая секунда.</summary>
    public long CurrentSecond => _currentSecond;

    /// <summary>Активный косметический титул или <see langword="null"/>, если титул не выбран.</summary>
    public RankRewardDefinition? ActiveTitle => RankRewardCatalog.Find(_activeTitleId);

    /// <summary>Идентификатор активного косметического титула или пустая строка.</summary>
    public string ActiveTitleId => _activeTitleId;

    /// <summary>Суммарные баллы отличия, выведенные из степеней знаков.</summary>
    public int TotalPoints
    {
        get
        {
            int total = 0;
            foreach (RankBadgeDefinition definition in RankBadgeCatalog.All)
            {
                total += PointsForBadge(definition, GetDegreeInternal(definition.Id));
            }

            return total;
        }
    }

    /// <summary>Текущий ранг отличия (1…10).</summary>
    public RankTierInfo Rank => RankTiers.ForPoints(TotalPoints);

    /// <summary>Название текущего ранга.</summary>
    public string RankTitle => Rank.Name;

    /// <summary>Создаёт пустой сервис для мира.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="sandbox">Конфигурация песочницы или <see langword="null"/> (обычная игра).</param>
    public static RankService Create(ulong worldSeed, SandboxConfig? sandbox = null)
        => new(worldSeed, sandbox);

    /// <summary>Восстанавливает сервис из состояния с проверкой изоляции песочницы.</summary>
    /// <param name="state">Состояние для восстановления.</param>
    /// <param name="sandbox">Конфигурация песочницы или <see langword="null"/> (обычная игра).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если состояние повреждено или его метка песочницы не совпадает с режимом.</exception>
    public static RankService FromState(RankSaveState state, SandboxConfig? sandbox = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        RankSaveState normalized = state.CloneNormalized();
        bool sandboxEnabled = IsSandboxEnabled(sandbox);
        if (normalized.SandboxIsolated != sandboxEnabled)
        {
            throw new InvalidDataException(
                sandboxEnabled
                    ? "Обычный сейв рангов нельзя загрузить в песочнице."
                    : "Песочный сейв рангов нельзя загрузить в обычной игре.");
        }

        var service = new RankService(normalized.WorldSeed, sandbox)
        {
            _sandboxIsolated = sandboxEnabled,
            _currentSecond = normalized.CurrentSecond,
            _activeTitleId = normalized.ActiveTitleId,
        };

        if (normalized.Counters is not null)
        {
            foreach (RankCounterEntry entry in normalized.Counters)
            {
                service._counters[entry.Event] = entry.Value;
            }
        }

        if (normalized.Badges is not null)
        {
            foreach (RankBadgeEntry entry in normalized.Badges)
            {
                service._degrees[entry.BadgeId] = entry.Degree;
                service._unlockedAt[entry.BadgeId] = entry.UnlockedAtSecond;
            }
        }

        return service;
    }

    /// <summary>Восстанавливает сервис из JSON состояния с проверкой изоляции песочницы.</summary>
    /// <param name="json">JSON, созданный <see cref="ToJson"/>.</param>
    /// <param name="sandbox">Конфигурация песочницы или <see langword="null"/> (обычная игра).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON повреждён, несовместим или нарушает изоляцию песочницы.</exception>
    public static RankService FromJson(string json, SandboxConfig? sandbox = null)
        => FromState(RankSaveState.FromJson(json), sandbox);

    /// <summary>Пытается восстановить сервис из JSON без исключения.</summary>
    /// <param name="json">JSON состояния (может быть <see langword="null"/>).</param>
    /// <param name="service">Восстановленный сервис или <see langword="null"/> при ошибке.</param>
    /// <param name="sandbox">Конфигурация песочницы или <see langword="null"/> (обычная игра).</param>
    /// <returns><see langword="true"/>, если JSON успешно разобран и прошёл проверку изоляции.</returns>
    public static bool TryFromJson(string? json, out RankService? service, SandboxConfig? sandbox = null)
    {
        service = null;
        if (!RankSaveState.TryFromJson(json, out RankSaveState? state) || state is null)
        {
            return false;
        }

        try
        {
            service = FromState(state, sandbox);
            return true;
        }
        catch (InvalidDataException)
        {
            return false;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    /// <summary>Снимает нормализованную копию состояния для сохранения.</summary>
    public RankSaveState CaptureState()
    {
        var state = new RankSaveState
        {
            SchemaVersion = RankSaveState.CurrentSchemaVersion,
            ContentVersion = RankBadgeCatalog.ContentVersion,
            WorldSeed = _worldSeed,
            SandboxIsolated = _sandboxIsolated,
            CurrentSecond = _currentSecond,
            Counters = new List<RankCounterEntry>(),
            Badges = new List<RankBadgeEntry>(),
            ActiveTitleId = _activeTitleId,
        };

        for (int i = 0; i < RankBadgeCatalog.EventOrder.Count; i++)
        {
            RankEventKind kind = RankBadgeCatalog.EventOrder[i];
            if (_counters.TryGetValue(kind, out long value) && value > 0)
            {
                state.Counters.Add(new RankCounterEntry { Event = kind, Value = value });
            }
        }

        for (int i = 0; i < RankBadgeCatalog.Count; i++)
        {
            RankBadgeDefinition definition = RankBadgeCatalog.All[i];
            if (_degrees.TryGetValue(definition.Id, out int degree) && degree > 0)
            {
                state.Badges.Add(new RankBadgeEntry
                {
                    BadgeId = definition.Id,
                    Degree = degree,
                    UnlockedAtSecond = _unlockedAt.TryGetValue(definition.Id, out long second) ? second : 0L,
                });
            }
        }

        return state;
    }

    /// <summary>Сериализует состояние сервиса в JSON (схема 1, camelCase).</summary>
    public string ToJson() => CaptureState().ToJson();

    /// <summary>Возвращает значение счётчика события.</summary>
    /// <param name="kind">Событие.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если событие неизвестно.</exception>
    public long GetCounter(RankEventKind kind)
    {
        ValidateEventKind(kind);
        return GetCounterInternal(kind);
    }

    /// <summary>Возвращает достигнутую степень знака (0 — не получен).</summary>
    /// <param name="badgeId">Идентификатор знака.</param>
    public int GetDegree(string? badgeId)
        => string.IsNullOrEmpty(badgeId) ? 0 : GetDegreeInternal(badgeId);

    /// <summary>Проверяет, выполнен ли пререквизит знака.</summary>
    /// <param name="badgeId">Идентификатор знака.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="badgeId"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если знак не найден.</exception>
    public bool IsPrerequisiteMet(string badgeId)
        => IsPrerequisiteMet(RankBadgeCatalog.Get(badgeId));

    /// <summary>Возвращает подробный прогресс знака.</summary>
    /// <param name="badgeId">Идентификатор знака.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="badgeId"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если знак не найден.</exception>
    public RankBadgeProgress GetProgress(string badgeId)
    {
        RankBadgeDefinition definition = RankBadgeCatalog.Get(badgeId);
        int degree = GetDegreeInternal(definition.Id);
        int maxDegree = definition.MaxDegree;
        bool complete = degree >= maxDegree;
        long counter = GetCounterInternal(definition.EventKind);
        long currentThreshold = degree > 0 ? definition.ThresholdForDegree(degree) : 0L;
        long nextThreshold = complete ? currentThreshold : definition.ThresholdForDegree(degree + 1);
        double ratio = complete
            ? 1.0
            : nextThreshold > currentThreshold
                ? Math.Clamp((counter - currentThreshold) / (double)(nextThreshold - currentThreshold), 0.0, 1.0)
                : 0.0;
        bool hasPrerequisite = !string.IsNullOrEmpty(definition.PrerequisiteBadgeId);
        RankBadgeDefinition? prerequisite = hasPrerequisite
            ? RankBadgeCatalog.Find(definition.PrerequisiteBadgeId)
            : null;
        int prerequisiteDegree = prerequisite is null ? 0 : GetDegreeInternal(prerequisite.Id);
        bool prerequisiteMet = !hasPrerequisite
            || (prerequisite is not null && prerequisiteDegree >= definition.PrerequisiteMinDegree);
        return new RankBadgeProgress
        {
            BadgeId = definition.Id,
            Name = definition.Name,
            Description = definition.Description,
            Glyph = definition.Glyph,
            Category = definition.Category,
            EventKind = definition.EventKind,
            Degree = degree,
            MaxDegree = maxDegree,
            IsExceptional = definition.IsExceptional,
            IsComplete = complete,
            Points = PointsForBadge(definition, degree),
            NextPoints = complete ? 0 : definition.PointsForDegree(degree + 1),
            Counter = counter,
            CurrentThreshold = currentThreshold,
            NextThreshold = nextThreshold,
            Ratio = ratio,
            PrerequisiteBadgeId = definition.PrerequisiteBadgeId ?? string.Empty,
            PrerequisiteName = prerequisite?.Name ?? string.Empty,
            PrerequisiteMinDegree = definition.PrerequisiteMinDegree,
            PrerequisiteCurrentDegree = prerequisiteDegree,
            PrerequisiteMet = prerequisiteMet,
            IsLocked = !prerequisiteMet,
            Title = definition.Name,
            TitleId = definition.TitleId,
            TitleUnlocked = complete,
            RewardText = definition.RewardText,
            LinkedAchievementId = definition.LinkedAchievementId ?? string.Empty,
            AccentIndex = RankSeeds.AccentIndex(_seedRoot, definition.Id),
        };
    }

    /// <summary>Возвращает прогресс всех знаков в порядке каталога.</summary>
    public IReadOnlyList<RankBadgeProgress> GetAllProgress()
    {
        var list = new List<RankBadgeProgress>(RankBadgeCatalog.Count);
        for (int i = 0; i < RankBadgeCatalog.Count; i++)
        {
            list.Add(GetProgress(RankBadgeCatalog.All[i].Id));
        }

        return list;
    }

    /// <summary>Проверяет, открыта ли косметическая награда с указанным идентификатором.</summary>
    /// <param name="rewardId">Идентификатор награды.</param>
    public bool IsRewardUnlocked(string? rewardId)
    {
        RankRewardDefinition? reward = RankRewardCatalog.Find(rewardId);
        return reward is not null && IsRewardDefinitionUnlocked(reward);
    }

    /// <summary>Возвращает все косметические награды с признаками открытия и активности.</summary>
    public IReadOnlyList<RankRewardInfo> GetRewards()
    {
        var list = new List<RankRewardInfo>(RankRewardCatalog.Count);
        for (int i = 0; i < RankRewardCatalog.All.Count; i++)
        {
            RankRewardDefinition reward = RankRewardCatalog.All[i];
            list.Add(ToRewardInfo(reward, IsRewardDefinitionUnlocked(reward)));
        }

        return list;
    }

    /// <summary>Возвращает только открытые косметические награды в порядке каталога.</summary>
    public IReadOnlyList<RankRewardInfo> GetUnlockedRewards()
    {
        var list = new List<RankRewardInfo>();
        for (int i = 0; i < RankRewardCatalog.All.Count; i++)
        {
            RankRewardDefinition reward = RankRewardCatalog.All[i];
            if (IsRewardDefinitionUnlocked(reward))
            {
                list.Add(ToRewardInfo(reward, isUnlocked: true));
            }
        }

        return list;
    }

    /// <summary>
    /// Надевает открытый косметический титул; пустая строка или <see langword="null"/> снимают титул.
    /// </summary>
    /// <param name="titleId">Идентификатор косметической награды-титула.</param>
    /// <returns><see langword="true"/>, если титул существует, открыт и теперь активен.</returns>
    public bool SetActiveTitle(string? titleId)
    {
        if (string.IsNullOrEmpty(titleId))
        {
            _activeTitleId = string.Empty;
            return true;
        }

        RankRewardDefinition? reward = RankRewardCatalog.Find(titleId);
        if (reward is null || !IsRewardDefinitionUnlocked(reward))
        {
            return false;
        }

        _activeTitleId = reward.Id;
        return true;
    }

    /// <summary>Обрабатывает событие рангов.</summary>
    /// <param name="evt">Событие с видом, приращением и игровой секундой.</param>
    public RankEvaluationResult RecordEvent(RankEvent evt) => RecordEvent(evt.Kind, evt.Amount, evt.GameSecond);

    /// <summary>
    /// Обрабатывает событие рангов: увеличивает счётчик и выдаёт все достижимые степени/ранги.
    /// </summary>
    /// <param name="kind">Событие.</param>
    /// <param name="amount">Приращение счётчика (не больше <see cref="RankLimits.MaxEventAmount"/>).</param>
    /// <param name="gameSecond">Игровая секунда события (отрицательная считается нулём).</param>
    /// <returns>Повышения, новые награды и ранг; в песочнице изменения подавлены.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если событие неизвестно.</exception>
    public RankEvaluationResult RecordEvent(RankEventKind kind, long amount = 1, long gameSecond = 0)
    {
        ValidateEventKind(kind);
        long safeSecond = gameSecond < 0 ? 0 : gameSecond;
        int points = TotalPoints;
        RankTierInfo rank = RankTiers.ForPoints(points);
        if (_sandboxIsolated)
        {
            return RankEvaluationResult.CreateNoChange(points, rank, safeSecond, 0, suppressedBySandbox: true);
        }

        if (amount <= 0)
        {
            _currentSecond = Math.Max(_currentSecond, safeSecond);
            return RankEvaluationResult.CreateNoChange(
                points,
                rank,
                safeSecond,
                GetCounterInternal(kind),
                suppressedBySandbox: false);
        }

        long safeAmount = amount > RankLimits.MaxEventAmount ? RankLimits.MaxEventAmount : amount;
        long currentCounter = GetCounterInternal(kind);
        long nextCounter = currentCounter > RankLimits.MaxCounter - safeAmount
            ? RankLimits.MaxCounter
            : currentCounter + safeAmount;
        _counters[kind] = nextCounter;
        _currentSecond = Math.Max(_currentSecond, safeSecond);
        return EvaluateCore(_currentSecond, nextCounter);
    }

    /// <summary>
    /// Повторно оценивает все знаки по накопленным счётчикам и пререквизитам без нового события.
    /// </summary>
    /// <param name="gameSecond">Игровая секунда переоценки.</param>
    public RankEvaluationResult Evaluate(long gameSecond = 0)
    {
        long safeSecond = gameSecond < 0 ? 0 : gameSecond;
        int points = TotalPoints;
        RankTierInfo rank = RankTiers.ForPoints(points);
        if (_sandboxIsolated)
        {
            return RankEvaluationResult.CreateNoChange(points, rank, safeSecond, 0, suppressedBySandbox: true);
        }

        _currentSecond = Math.Max(_currentSecond, safeSecond);
        return EvaluateCore(_currentSecond, 0);
    }

    private RankEvaluationResult EvaluateCore(long timestamp, long eventCounter)
    {
        int pointsBefore = TotalPoints;
        RankTierInfo rankBefore = RankTiers.ForPoints(pointsBefore);
        var promotions = new List<RankPromotion>();
        var unlockedBadgeRewards = new List<string>();
        int passes = 0;
        bool progressed;

        do
        {
            progressed = false;
            for (int i = 0; i < RankBadgeCatalog.Count; i++)
            {
                RankBadgeDefinition definition = RankBadgeCatalog.All[i];
                int current = GetDegreeInternal(definition.Id);
                if (current >= definition.MaxDegree || !IsPrerequisiteMet(definition))
                {
                    continue;
                }

                long counter = GetCounterInternal(definition.EventKind);
                int allowed = definition.DegreeForCounter(counter);
                if (allowed <= current)
                {
                    continue;
                }

                int target = Math.Min(allowed, definition.MaxDegree);
                while (current < target)
                {
                    int next = current + 1;
                    int awarded = definition.PointsForDegree(next);
                    _degrees[definition.Id] = next;
                    if (!_unlockedAt.ContainsKey(definition.Id))
                    {
                        _unlockedAt[definition.Id] = timestamp;
                    }

                    bool unlocksTitle = next == definition.MaxDegree;
                    string titleId = unlocksTitle ? RankRewardCatalog.BadgeTitleId(definition.Id) : string.Empty;
                    string title = unlocksTitle ? definition.Name : string.Empty;
                    ulong flourishSeed = RankSeeds.PromotionFlourish(_seedRoot, definition.Id, next, timestamp);
                    int accentIndex = RankSeeds.AccentIndex(_seedRoot, definition.Id);
                    promotions.Add(new RankPromotion(
                        definition.Id,
                        definition.Name,
                        definition.Category,
                        current,
                        next,
                        definition.MaxDegree,
                        awarded,
                        definition.ThresholdForDegree(next),
                        timestamp,
                        unlocksTitle,
                        titleId,
                        title,
                        flourishSeed,
                        accentIndex));
                    if (unlocksTitle)
                    {
                        unlockedBadgeRewards.Add(titleId);
                    }

                    current = next;
                }

                progressed = true;
            }

            passes++;
        }
        while (progressed && passes <= RankBadgeCatalog.Count + 1);

        int pointsAfter = TotalPoints;
        RankTierInfo rankAfter = RankTiers.ForPoints(pointsAfter);
        var rewards = new List<RankRewardInfo>(unlockedBadgeRewards.Count + Math.Max(0, rankAfter.Rank - rankBefore.Rank));
        for (int i = 0; i < unlockedBadgeRewards.Count; i++)
        {
            RankRewardDefinition? reward = RankRewardCatalog.Find(unlockedBadgeRewards[i]);
            if (reward is not null)
            {
                rewards.Add(ToRewardInfo(reward, isUnlocked: true));
            }
        }

        for (int tier = rankBefore.Rank + 1; tier <= rankAfter.Rank; tier++)
        {
            RankTierInfo info = RankTiers.ByRank(tier);
            rewards.Add(ToRewardInfo(RankRewardCatalog.ForRank(info), isUnlocked: true));
        }

        return new RankEvaluationResult(
            promotions,
            rewards,
            pointsBefore,
            pointsAfter,
            rankBefore,
            rankAfter,
            suppressedBySandbox: false,
            timestamp,
            eventCounter);
    }

    private bool IsRewardDefinitionUnlocked(RankRewardDefinition reward)
    {
        if (reward.Kind == RankRewardKind.BadgeTitle)
        {
            return GetDegreeInternal(reward.SourceId) >= reward.RequiredDegree;
        }

        return reward.Kind == RankRewardKind.RankTitle && Rank.Rank >= reward.RequiredRank;
    }

    private RankRewardInfo ToRewardInfo(RankRewardDefinition reward, bool isUnlocked)
        => new(
            reward.Id,
            reward.Kind,
            reward.Title,
            reward.Description,
            reward.SourceId,
            isUnlocked,
            string.Equals(reward.Id, _activeTitleId, StringComparison.Ordinal));

    private bool IsPrerequisiteMet(RankBadgeDefinition definition)
    {
        if (string.IsNullOrEmpty(definition.PrerequisiteBadgeId))
        {
            return true;
        }

        return GetDegreeInternal(definition.PrerequisiteBadgeId) >= definition.PrerequisiteMinDegree;
    }

    private int GetDegreeInternal(string badgeId)
        => _degrees.TryGetValue(badgeId, out int degree) ? degree : 0;

    private long GetCounterInternal(RankEventKind kind)
        => _counters.TryGetValue(kind, out long value) ? value : 0L;

    private static int PointsForBadge(RankBadgeDefinition definition, int degree)
    {
        int total = 0;
        int max = Math.Min(degree, definition.MaxDegree);
        for (int d = 1; d <= max; d++)
        {
            total += definition.PointsForDegree(d);
        }

        return total;
    }

    private static bool IsSandboxEnabled(SandboxConfig? sandbox) => sandbox is { IsEnabled: true };

    private static void ValidateEventKind(RankEventKind kind)
    {
        if (!Enum.IsDefined(kind) || kind == (RankEventKind)0)
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Неизвестное событие рангов.");
        }
    }
}
