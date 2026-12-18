using System;
using System.Collections.Generic;
using DarkSpace.Core.Simulation.Run;

namespace DarkSpace.Core.Rewards;

/// <summary>
/// Система наград и достижений: статистика, разблокировки, прогресс, косметика и памятные записи.
/// </summary>
/// <remarks>
/// <para>
/// Оценка детерминирована: зависит только от переданного <see cref="RewardsContext"/>
/// (статистика + необязательный закрытый рейс + игровая секунда). Системные часы и случайность
/// не используются. Повторная оценка идемпотентна: уже разблокированные достижения не дублируются,
/// их игровая секунда не перезаписывается, памятные записи не повторяются.
/// </para>
/// <para>
/// Награды только косметические (титулы, рамки, записи) и никогда не отнимаются. Учёт рейсов
/// через <see cref="ApplyRun"/> защищён от повторного применения одного и того же рейса.
/// </para>
/// </remarks>
public sealed class RewardsSystem
{
    private readonly Dictionary<string, long> _unlockedAt = new(StringComparer.Ordinal);
    private readonly List<RecordedRunData> _recordedRuns = new();
    private PlayerStats _stats = new();

    /// <summary>Копия текущей накопленной статистики пилота.</summary>
    public PlayerStats Stats => _stats.Clone();

    /// <summary>Количество разблокированных достижений.</summary>
    public int UnlockedCount => _unlockedAt.Count;

    /// <summary>Разблокированные достижения в порядке каталога.</summary>
    public IReadOnlyList<AchievementDefinition> UnlockedAchievements
    {
        get
        {
            var list = new List<AchievementDefinition>(_unlockedAt.Count);
            foreach (AchievementDefinition definition in AchievementCatalog.All)
            {
                if (_unlockedAt.ContainsKey(definition.Id))
                {
                    list.Add(definition);
                }
            }

            return list;
        }
    }

    /// <summary>Памятные записи разблокированных достижений в порядке каталога.</summary>
    public IReadOnlyList<MemoryRecord> MemoryRecords
    {
        get
        {
            var records = new List<MemoryRecord>();
            foreach (AchievementDefinition definition in AchievementCatalog.All)
            {
                if (definition.Reward.Kind != RewardKind.Record)
                {
                    continue;
                }

                if (_unlockedAt.TryGetValue(definition.Id, out long second))
                {
                    records.Add(new MemoryRecord(
                        definition.Reward.Id,
                        definition.Id,
                        definition.Reward.Title,
                        definition.Reward.Description,
                        second));
                }
            }

            return records;
        }
    }

    /// <summary>Разблокированные титулы в порядке каталога.</summary>
    public IReadOnlyList<AchievementReward> UnlockedTitles => CollectUnlockedRewards(RewardKind.Title);

    /// <summary>Разблокированные рамки профиля в порядке каталога.</summary>
    public IReadOnlyList<AchievementReward> UnlockedFrames => CollectUnlockedRewards(RewardKind.Frame);

    /// <summary>Идентификатор активного титула или пустая строка.</summary>
    public string ActiveTitleId { get; private set; } = string.Empty;

    /// <summary>Идентификатор активной рамки или пустая строка.</summary>
    public string ActiveFrameId { get; private set; } = string.Empty;

    /// <summary>Активный титул или <see langword="null"/>, если титул не выбран.</summary>
    public AchievementReward? ActiveTitle => RewardCatalog.GetTitle(ActiveTitleId);

    /// <summary>Активная рамка или <see langword="null"/>, если рамка не выбрана.</summary>
    public AchievementReward? ActiveFrame => RewardCatalog.GetFrame(ActiveFrameId);

    /// <summary>Проверяет, разблокировано ли достижение.</summary>
    /// <param name="achievementId">Идентификатор достижения.</param>
    public bool IsUnlocked(string? achievementId)
        => !string.IsNullOrEmpty(achievementId) && _unlockedAt.ContainsKey(achievementId);

    /// <summary>Возвращает игровую секунду разблокировки достижения или <see langword="null"/>.</summary>
    /// <param name="achievementId">Идентификатор достижения.</param>
    public long? GetUnlockedAtSecond(string? achievementId)
    {
        if (string.IsNullOrEmpty(achievementId))
        {
            return null;
        }

        return _unlockedAt.TryGetValue(achievementId, out long second) ? second : null;
    }

    /// <summary>Проверяет, учтён ли уже рейс с данным сидом и номером смены.</summary>
    /// <param name="runSeed">Сид смены.</param>
    /// <param name="runIndex">Номер смены.</param>
    public bool IsRunRecorded(ulong runSeed, int runIndex)
    {
        int normalizedIndex = runIndex < 0 ? 0 : runIndex;
        for (int i = 0; i < _recordedRuns.Count; i++)
        {
            RecordedRunData run = _recordedRuns[i];
            if (run.RunSeed == runSeed && run.RunIndex == normalizedIndex)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Оценивает все достижения на контексте и возвращает новые разблокировки.
    /// </summary>
    /// <remarks>
    /// Статистика из контекста нормализуется и становится текущей статистикой системы;
    /// сам объект <see cref="RewardsContext.Stats"/> не изменяется. Повторный вызов с тем же
    /// контекстом не даёт новых разблокировок.
    /// </remarks>
    /// <param name="context">Статистика, необязательный рейс и игровая секунда.</param>
    /// <returns>Новые разблокировки и новые памятные записи.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="context"/> равен <see langword="null"/>.</exception>
    public RewardsEvaluationResult Evaluate(RewardsContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _stats = context.Stats.Clone();
        _stats.Normalize();
        var normalized = new RewardsContext(_stats, context.Run, context.GameSecond);
        var newlyUnlocked = new List<AchievementDefinition>();
        foreach (AchievementDefinition definition in AchievementCatalog.All)
        {
            if (_unlockedAt.ContainsKey(definition.Id))
            {
                continue;
            }

            AchievementProgress progress = AchievementEvaluator.Evaluate(definition, normalized, isUnlocked: false);
            if (!progress.IsSatisfied)
            {
                continue;
            }

            _unlockedAt[definition.Id] = normalized.GameSecond;
            newlyUnlocked.Add(definition);
        }

        return RewardsEvaluationResult.Create(newlyUnlocked, _unlockedAt.Count, normalized.GameSecond);
    }

    /// <summary>
    /// Учитывает итоги закрытого рейса и сразу оценивает достижения.
    /// </summary>
    /// <remarks>
    /// Активный рейс игнорируется. Повторный вызов для того же рейса (тот же сид и номер смены)
    /// ничего не меняет и возвращает результат без новых разблокировок.
    /// </remarks>
    /// <param name="run">Итоги рейса.</param>
    /// <param name="gameSecond">Игровая секунда закрытия рейса.</param>
    /// <returns>Новые разблокировки.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="run"/> равен <see langword="null"/>.</exception>
    public RewardsEvaluationResult ApplyRun(RunSummary run, long gameSecond = 0)
    {
        ArgumentNullException.ThrowIfNull(run);
        long normalizedSecond = gameSecond < 0 ? 0 : gameSecond;
        if (!run.IsClosed)
        {
            return RewardsEvaluationResult.Create(
                Array.Empty<AchievementDefinition>(),
                _unlockedAt.Count,
                normalizedSecond);
        }

        int runIndex = run.RunIndex < 0 ? 0 : run.RunIndex;
        if (IsRunRecorded(run.RunSeed, runIndex))
        {
            return RewardsEvaluationResult.Create(
                Array.Empty<AchievementDefinition>(),
                _unlockedAt.Count,
                normalizedSecond);
        }

        _recordedRuns.Add(new RecordedRunData
        {
            RunIndex = runIndex,
            RunSeed = run.RunSeed,
            Status = run.Status,
        });
        while (_recordedRuns.Count > RewardsSaveState.MaxRecordedRuns)
        {
            _recordedRuns.RemoveAt(0);
        }

        _stats.ApplyRun(run);
        return Evaluate(new RewardsContext(_stats, run, normalizedSecond));
    }

    /// <summary>
    /// Учитывает закрытый рейс для рейсовых условий и истории смен, не суммируя повторно
    /// счётчики активностей, которые уже накоплены событиями (<c>AchievementService.Record*</c>).
    /// </summary>
    /// <remarks>
    /// В отличие от <see cref="ApplyRun"/> обновляет только производную историю смен
    /// (<see cref="PlayerStats.RunsPlayed"/>, серию чистых смен, дальние рейсы, лучшие значения за смену,
    /// кооп-смены, сходки и печати) и сразу оценивает все достижения с контекстом этого рейса.
    /// Повторный вызов для той же пары <c>(RunSeed, RunIndex)</c> идемпотентен, как и <see cref="ApplyRun"/>.
    /// </remarks>
    /// <param name="run">Итоги закрытой смены.</param>
    /// <param name="gameSecond">Игровая секунда закрытия смены.</param>
    /// <returns>Новые разблокировки.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="run"/> равен <see langword="null"/>.</exception>
    public RewardsEvaluationResult EvaluateClosedRun(RunSummary run, long gameSecond = 0)
    {
        ArgumentNullException.ThrowIfNull(run);
        long normalizedSecond = gameSecond < 0 ? 0 : gameSecond;
        if (!run.IsClosed)
        {
            return RewardsEvaluationResult.Create(
                Array.Empty<AchievementDefinition>(),
                _unlockedAt.Count,
                normalizedSecond);
        }

        int runIndex = run.RunIndex < 0 ? 0 : run.RunIndex;
        if (IsRunRecorded(run.RunSeed, runIndex))
        {
            return RewardsEvaluationResult.Create(
                Array.Empty<AchievementDefinition>(),
                _unlockedAt.Count,
                normalizedSecond);
        }

        _recordedRuns.Add(new RecordedRunData
        {
            RunIndex = runIndex,
            RunSeed = run.RunSeed,
            Status = run.Status,
        });
        while (_recordedRuns.Count > RewardsSaveState.MaxRecordedRuns)
        {
            _recordedRuns.RemoveAt(0);
        }

        ApplyRunHistory(run);
        return Evaluate(new RewardsContext(_stats, run, normalizedSecond));
    }

    private void ApplyRunHistory(RunSummary run)
    {
        long completed = PlayerStats.SanitizeInt(run.MissionsCompleted);
        long failed = PlayerStats.SanitizeInt(run.MissionsFailed);
        long elapsedSeconds = PlayerStats.ToCounter(run.ElapsedSeconds);
        long earned = PlayerStats.ToCounter(run.EarnedCredits);
        long reward = PlayerStats.ToCounter(run.MissionRewardCredits);
        long profit = PlayerStats.ToCounter(run.TradeProfitCredits);

        _stats.RunsPlayed = PlayerStats.AddCounter(_stats.RunsPlayed, 1);
        if (run.Status == RunStatus.QuotaMet)
        {
            _stats.RunsQuotaMet = PlayerStats.AddCounter(_stats.RunsQuotaMet, 1);
        }

        if (run.Status == RunStatus.ShipDestroyed)
        {
            _stats.Crashes = PlayerStats.AddCounter(_stats.Crashes, 1);
        }

        bool clean = completed > 0 && failed == 0;
        if (clean)
        {
            _stats.CleanRuns = PlayerStats.AddCounter(_stats.CleanRuns, 1);
            _stats.CleanRunStreak = PlayerStats.AddCounter(_stats.CleanRunStreak, 1);
            if (_stats.CleanRunStreak > _stats.CleanRunStreakBest)
            {
                _stats.CleanRunStreakBest = _stats.CleanRunStreak;
            }
        }
        else
        {
            _stats.CleanRunStreak = 0;
        }

        if (earned > _stats.BestRunEarnedCredits)
        {
            _stats.BestRunEarnedCredits = earned;
        }

        if (profit > _stats.BestRunTradeProfitCredits)
        {
            _stats.BestRunTradeProfitCredits = profit;
        }

        if (reward > _stats.BestRunMissionRewardCredits)
        {
            _stats.BestRunMissionRewardCredits = reward;
        }

        bool hasResult = completed > 0 || earned > 0;
        if (hasResult && elapsedSeconds >= PlayerStats.LongHaulMinSeconds)
        {
            _stats.LongHaulRuns = PlayerStats.AddCounter(_stats.LongHaulRuns, 1);
        }

        if (elapsedSeconds > _stats.LongestRunSeconds)
        {
            _stats.LongestRunSeconds = elapsedSeconds;
        }

        if (PlayerStats.SanitizeInt(run.CoopPlayers) >= 2)
        {
            _stats.CoopRuns = PlayerStats.AddCounter(_stats.CoopRuns, 1);
        }

        if (run.GatheringPlayed)
        {
            _stats.GatheringsPlayed = PlayerStats.AddCounter(_stats.GatheringsPlayed, 1);
        }

        _stats.RecognitionSealsEarned = PlayerStats.AddCounter(
            _stats.RecognitionSealsEarned,
            PlayerStats.SanitizeInt(run.RecognitionSeals));
    }

    /// <summary>
    /// Вычисляет прогресс достижения на контексте без изменения состояния системы.
    /// </summary>
    /// <param name="achievementId">Идентификатор достижения.</param>
    /// <param name="context">Контекст статистики и необязательного рейса.</param>
    /// <returns>Прогресс достижения; для разблокированного — завершённый.</returns>
    /// <exception cref="ArgumentException">Если достижение с таким идентификатором не найдено.</exception>
    /// <exception cref="ArgumentNullException">Если <paramref name="context"/> равен <see langword="null"/>.</exception>
    public AchievementProgress GetProgress(string achievementId, RewardsContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        AchievementDefinition? definition = RewardCatalog.Get(achievementId);
        if (definition is null)
        {
            throw new ArgumentException($"Неизвестное достижение: {achievementId}.", nameof(achievementId));
        }

        return AchievementEvaluator.Evaluate(definition, context, _unlockedAt.ContainsKey(definition.Id));
    }

    /// <summary>Вычисляет прогресс всех достижений каталога на контексте.</summary>
    /// <param name="context">Контекст статистики и необязательного рейса.</param>
    /// <returns>Прогресс в порядке каталога.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="context"/> равен <see langword="null"/>.</exception>
    public IReadOnlyList<AchievementProgress> GetAllProgress(RewardsContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var list = new List<AchievementProgress>(AchievementCatalog.All.Count);
        foreach (AchievementDefinition definition in AchievementCatalog.All)
        {
            list.Add(AchievementEvaluator.Evaluate(definition, context, _unlockedAt.ContainsKey(definition.Id)));
        }

        return list;
    }

    /// <summary>
    /// Строит локальную доску почёта: все достижения с прогрессом и памятные записи.
    /// </summary>
    /// <param name="context">Контекст статистики и необязательного рейса.</param>
    /// <returns>Доска почёта в порядке каталога.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="context"/> равен <see langword="null"/>.</exception>
    public HonorBoard BuildHonorBoard(RewardsContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var entries = new List<HonorBoardEntry>(AchievementCatalog.All.Count);
        foreach (AchievementDefinition definition in AchievementCatalog.All)
        {
            bool unlocked = _unlockedAt.TryGetValue(definition.Id, out long second);
            AchievementProgress progress = AchievementEvaluator.Evaluate(definition, context, unlocked);
            entries.Add(new HonorBoardEntry(
                definition.Id,
                definition.Title,
                definition.Description,
                definition.Glyph,
                definition.Tier,
                definition.Category,
                definition.IsSecret,
                unlocked,
                unlocked ? second : 0,
                progress.Current,
                progress.Target,
                progress.Ratio));
        }

        return new HonorBoard(entries, MemoryRecords);
    }

    /// <summary>
    /// Выбирает активный титул среди разблокированных; пустая строка или <see langword="null"/>
    /// снимает титул.
    /// </summary>
    /// <param name="titleId">Идентификатор титула или пустое значение.</param>
    /// <returns><see langword="true"/>, если выбор принят; <see langword="false"/> для неизвестного или заблокированного титула.</returns>
    public bool TrySetActiveTitle(string? titleId)
    {
        if (string.IsNullOrEmpty(titleId))
        {
            ActiveTitleId = string.Empty;
            return true;
        }

        AchievementReward? title = RewardCatalog.GetTitle(titleId);
        if (title is null)
        {
            return false;
        }

        string? owner = RewardCatalog.GetOwnerAchievementId(title.Id);
        if (owner is null || !_unlockedAt.ContainsKey(owner))
        {
            return false;
        }

        ActiveTitleId = title.Id;
        return true;
    }

    /// <summary>
    /// Выбирает активную рамку среди разблокированных; пустая строка или <see langword="null"/>
    /// снимает рамку.
    /// </summary>
    /// <param name="frameId">Идентификатор рамки или пустое значение.</param>
    /// <returns><see langword="true"/>, если выбор принят; <see langword="false"/> для неизвестной или заблокированной рамки.</returns>
    public bool TrySetActiveFrame(string? frameId)
    {
        if (string.IsNullOrEmpty(frameId))
        {
            ActiveFrameId = string.Empty;
            return true;
        }

        AchievementReward? frame = RewardCatalog.GetFrame(frameId);
        if (frame is null)
        {
            return false;
        }

        string? owner = RewardCatalog.GetOwnerAchievementId(frame.Id);
        if (owner is null || !_unlockedAt.ContainsKey(owner))
        {
            return false;
        }

        ActiveFrameId = frame.Id;
        return true;
    }

    /// <summary>
    /// Сливает другое состояние наград в систему: объединяет разблокировки и учтённые рейсы,
    /// статистику берёт поэлементно по максимуму, сохраняет доступные активные титул и рамку.
    /// </summary>
    /// <remarks>
    /// Операция идемпотентна: повторное слияние того же состояния не меняет результат.
    /// Награды, разблокированные в любой из сторон, сохраняются и не отнимаются.
    /// </remarks>
    /// <param name="other">Состояние другой системы наград.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="other"/> равен <see langword="null"/>.</exception>
    public void Merge(RewardsSaveState other)
    {
        ArgumentNullException.ThrowIfNull(other);
        RewardsSaveState sanitized = other.CloneNormalized();
        _stats.MergeMax(sanitized.Stats);

        foreach (UnlockedAchievementData entry in sanitized.Unlocked)
        {
            if (!_unlockedAt.TryGetValue(entry.Id, out long existing) || entry.UnlockedAtSecond < existing)
            {
                _unlockedAt[entry.Id] = entry.UnlockedAtSecond;
            }
        }

        foreach (RecordedRunData run in sanitized.RecordedRuns)
        {
            if (!IsRunRecorded(run.RunSeed, run.RunIndex))
            {
                _recordedRuns.Add(new RecordedRunData
                {
                    RunIndex = run.RunIndex,
                    RunSeed = run.RunSeed,
                    Status = run.Status,
                });
            }
        }

        while (_recordedRuns.Count > RewardsSaveState.MaxRecordedRuns)
        {
            _recordedRuns.RemoveAt(0);
        }

        if (string.IsNullOrEmpty(ActiveTitleId) && !string.IsNullOrEmpty(sanitized.ActiveTitleId))
        {
            ActiveTitleId = sanitized.ActiveTitleId;
        }

        if (string.IsNullOrEmpty(ActiveFrameId) && !string.IsNullOrEmpty(sanitized.ActiveFrameId))
        {
            ActiveFrameId = sanitized.ActiveFrameId;
        }

        if (!IsActiveRewardAvailable(ActiveTitleId, RewardKind.Title))
        {
            ActiveTitleId = string.Empty;
        }

        if (!IsActiveRewardAvailable(ActiveFrameId, RewardKind.Frame))
        {
            ActiveFrameId = string.Empty;
        }
    }

    /// <summary>Создаёт снимок состояния для сохранения/слияния.</summary>
    public RewardsSaveState CaptureSaveState()
    {
        var state = new RewardsSaveState
        {
            SchemaVersion = RewardsSaveState.CurrentSchemaVersion,
            Stats = _stats.Clone(),
            Unlocked = new List<UnlockedAchievementData>(),
            ActiveTitleId = ActiveTitleId,
            ActiveFrameId = ActiveFrameId,
            RecordedRuns = new List<RecordedRunData>(),
        };

        foreach (AchievementDefinition definition in AchievementCatalog.All)
        {
            if (_unlockedAt.TryGetValue(definition.Id, out long second))
            {
                state.Unlocked.Add(new UnlockedAchievementData
                {
                    Id = definition.Id,
                    UnlockedAtSecond = second,
                });
            }
        }

        foreach (RecordedRunData run in _recordedRuns)
        {
            state.RecordedRuns.Add(new RecordedRunData
            {
                RunIndex = run.RunIndex,
                RunSeed = run.RunSeed,
                Status = run.Status,
            });
        }

        state.Normalize();
        return state;
    }

    /// <summary>Сериализует состояние системы наград в JSON (camelCase, инвариантная культура).</summary>
    public string ToJson() => CaptureSaveState().ToJson();

    /// <summary>Восстанавливает систему наград из нормализованного состояния.</summary>
    /// <param name="state">Состояние наград.</param>
    /// <returns>Новая система с восстановленными разблокировками, статистикой и косметикой.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static RewardsSystem FromSaveState(RewardsSaveState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        RewardsSaveState sanitized = state.CloneNormalized();
        var system = new RewardsSystem
        {
            _stats = sanitized.Stats.Clone(),
            ActiveTitleId = sanitized.ActiveTitleId,
            ActiveFrameId = sanitized.ActiveFrameId,
        };
        foreach (UnlockedAchievementData entry in sanitized.Unlocked)
        {
            system._unlockedAt[entry.Id] = entry.UnlockedAtSecond;
        }

        foreach (RecordedRunData run in sanitized.RecordedRuns)
        {
            system._recordedRuns.Add(new RecordedRunData
            {
                RunIndex = run.RunIndex,
                RunSeed = run.RunSeed,
                Status = run.Status,
            });
        }

        return system;
    }

    /// <summary>
    /// Разбирает JSON состояния наград; при ошибке возвращает <see langword="false"/> и пустую систему.
    /// </summary>
    /// <param name="json">Текст JSON.</param>
    /// <param name="system">Восстановленная система или новая пустая при ошибке.</param>
    /// <returns><see langword="true"/>, если JSON успешно разобран.</returns>
    public static bool TryFromJson(string? json, out RewardsSystem system)
    {
        if (!RewardsSaveState.TryFromJson(json, out RewardsSaveState state))
        {
            system = new RewardsSystem();
            return false;
        }

        system = FromSaveState(state);
        return true;
    }

    /// <summary>Разбирает JSON состояния наград, бросая исключение на битых данных.</summary>
    /// <param name="json">Текст JSON.</param>
    /// <returns>Восстановленная система наград.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="System.IO.InvalidDataException">Если JSON пуст, повреждён или несовместим.</exception>
    public static RewardsSystem FromJson(string json)
        => FromSaveState(RewardsSaveState.FromJson(json));

    private bool IsActiveRewardAvailable(string rewardId, RewardKind kind)
    {
        if (string.IsNullOrEmpty(rewardId))
        {
            return true;
        }

        AchievementReward? reward = RewardCatalog.GetReward(rewardId);
        if (reward is null || reward.Kind != kind)
        {
            return false;
        }

        string? owner = RewardCatalog.GetOwnerAchievementId(reward.Id);
        return owner is not null && _unlockedAt.ContainsKey(owner);
    }

    private List<AchievementReward> CollectUnlockedRewards(RewardKind kind)
    {
        var list = new List<AchievementReward>();
        foreach (AchievementDefinition definition in AchievementCatalog.All)
        {
            if (definition.Reward.Kind == kind && _unlockedAt.ContainsKey(definition.Id))
            {
                list.Add(definition.Reward);
            }
        }

        return list;
    }
}
