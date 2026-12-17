using System;
using System.Collections.Generic;
using System.IO;

namespace DarkSpace.Core.Horror;

/// <summary>Событие перехода хоррорной встречи на следующую стадию.</summary>
public sealed class HorrorStageChange
{
    /// <summary>Создаёт событие перехода.</summary>
    /// <param name="encounterId">Идентификатор встречи.</param>
    /// <param name="raceId">Слаг расы.</param>
    /// <param name="siteKey">Ключ места.</param>
    /// <param name="from">Предыдущая стадия.</param>
    /// <param name="to">Новая стадия.</param>
    /// <param name="warning">Текст предупреждения новой стадии.</param>
    /// <param name="atSecond">Игровая секунда перехода.</param>
    public HorrorStageChange(
        ulong encounterId,
        string raceId,
        ulong siteKey,
        HorrorEncounterStage from,
        HorrorEncounterStage to,
        string warning,
        long atSecond)
    {
        EncounterId = encounterId;
        RaceId = raceId ?? string.Empty;
        SiteKey = siteKey;
        From = from;
        To = to;
        Warning = warning ?? string.Empty;
        AtSecond = atSecond;
    }

    /// <summary>Идентификатор встречи.</summary>
    public ulong EncounterId { get; }

    /// <summary>Слаг расы.</summary>
    public string RaceId { get; }

    /// <summary>Ключ места.</summary>
    public ulong SiteKey { get; }

    /// <summary>Предыдущая стадия.</summary>
    public HorrorEncounterStage From { get; }

    /// <summary>Новая стадия.</summary>
    public HorrorEncounterStage To { get; }

    /// <summary>Текст предупреждения новой стадии.</summary>
    public string Warning { get; }

    /// <summary>Игровая секунда перехода.</summary>
    public long AtSecond { get; }

    /// <summary>Возвращает культуронезависимое описание перехода.</summary>
    public string Describe() => $"{RaceId}: {From} -> {To} @ {AtSecond}: {Warning}";
}

/// <summary>
/// Директор хоррора Phase 0: редкие появления, кулдауны, эскалация стадий, плен и страх.
/// </summary>
/// <remarks>
/// <para>
/// Директор хранит только собственное состояние и не связан с <c>WorldSimulation</c>,
/// снимком, golden, сетью или UI. Время — внутренние игровые секунды либо внешний
/// <see cref="Func{TResult}"/>-клок; системные часы не используются.
/// </para>
/// <para>
/// Сохранение — <see cref="HorrorState"/> схемы 1 через <see cref="CaptureSave"/> /
/// <see cref="WriteState"/> / <see cref="ReadState"/> / <see cref="Restore"/>;
/// состояние ограничено лимитами <see cref="HorrorConfig"/>.
/// </para>
/// </remarks>
public sealed class HorrorDirector
{
    private readonly HorrorConfig _config;
    private readonly Func<long>? _clock;
    private readonly List<HorrorEncounter> _active = new();
    private readonly List<HorrorCaptivity> _captivities = new();
    private readonly Dictionary<ulong, long> _siteCooldowns = new();
    private readonly Dictionary<string, long> _raceCooldowns = new(StringComparer.Ordinal);
    private readonly List<string> _knownLore = new();

    private long _nowSeconds;
    private long _lastProcessedSlot = -1;
    private long _nextSpawnAllowedSecond;
    private int _spawnCount;
    private int _resolvedCount;
    private int _stress;

    private HorrorDirector(ulong worldSeed, HorrorConfig config, Func<long>? clock)
    {
        WorldSeed = worldSeed;
        _config = config;
        _clock = clock;
        RootSeed = HorrorSeeds.Root(worldSeed, config.ContentVersion, config.RulesetVersion);
    }

    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; }

    /// <summary>Корневой сид модуля хоррора.</summary>
    public ulong RootSeed { get; }

    /// <summary>Нормализованные настройки директора.</summary>
    public HorrorConfig Config => _config;

    /// <summary>Текущая игровая секунда.</summary>
    public long NowSeconds => _clock is null ? _nowSeconds : Math.Max(0, _clock());

    /// <summary>Последний обработанный слот расписания (−1 — слоты не обрабатывались).</summary>
    public long LastProcessedSlot => _lastProcessedSlot;

    /// <summary>Секунда, с которой разрешено следующее появление.</summary>
    public long NextSpawnAllowedSecond => _nextSpawnAllowedSecond;

    /// <summary>Сколько встреч порождено.</summary>
    public int SpawnCount => _spawnCount;

    /// <summary>Сколько встреч и пленов разрешено.</summary>
    public int ResolvedCount => _resolvedCount;

    /// <summary>Накопленный стресс 0..100.</summary>
    public int Stress => _stress;

    /// <summary>Активные встречи в порядке появления.</summary>
    public IReadOnlyList<HorrorEncounter> ActiveEncounters => _active;

    /// <summary>Активные плены в порядке захвата.</summary>
    public IReadOnlyList<HorrorCaptivity> Captivities => _captivities;

    /// <summary>Открытые записи кодекса.</summary>
    public IReadOnlyList<string> KnownLore => _knownLore;

    /// <summary>Создаёт директор для мирового сида.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="config">Настройки; <see langword="null"/> — по умолчанию.</param>
    /// <param name="clock">Необязательные внешние игровые часы.</param>
    public static HorrorDirector Create(ulong worldSeed, HorrorConfig? config = null, Func<long>? clock = null)
        => new(worldSeed, (config ?? HorrorConfig.Default).Normalize(), clock);

    /// <summary>Устанавливает игровую секунду (отрицательные значения приводятся к 0).</summary>
    /// <param name="seconds">Игровая секунда.</param>
    public void AdvanceTo(long seconds) => _nowSeconds = Math.Max(0, seconds);

    /// <summary>Продвигает игровое время на указанное число секунд.</summary>
    /// <param name="seconds">Прибавка; нечисловые и неположительные значения игнорируются.</param>
    public void AdvanceSeconds(double seconds)
    {
        if (!double.IsFinite(seconds) || seconds <= 0.0)
        {
            return;
        }

        long delta = (long)Math.Round(seconds, MidpointRounding.AwayFromZero);
        if (delta <= 0)
        {
            return;
        }

        _nowSeconds = _nowSeconds > long.MaxValue - delta ? long.MaxValue : _nowSeconds + delta;
    }

    /// <summary>
    /// Пытается породить хоррорную встречу в указанном месте в текущую секунду.
    /// </summary>
    /// <param name="site">Описание места.</param>
    /// <param name="encounter">Порождённая встреча или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если встреча порождена.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="site"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Если место некорректно.</exception>
    public bool TrySpawn(HorrorSiteDescriptor site, out HorrorEncounter? encounter)
    {
        ArgumentNullException.ThrowIfNull(site);
        site.Validate();
        encounter = null;

        if (!_config.SpawnsEnabled)
        {
            return false;
        }

        if (_active.Count >= _config.MaxActiveEncounters)
        {
            return false;
        }

        long now = NowSeconds;
        if (now < _nextSpawnAllowedSecond)
        {
            return false;
        }

        long slot = now / _config.SpawnSlotSeconds;
        if (slot <= _lastProcessedSlot)
        {
            return false;
        }

        if (_siteCooldowns.TryGetValue(site.SiteKey, out long siteLast)
            && now < siteLast + _config.SiteCooldownSeconds)
        {
            return false;
        }

        if (!HorrorSpawner.TryPlan(WorldSeed, site, now, _config, out HorrorEncounter? planned) || planned is null)
        {
            return false;
        }

        if (_raceCooldowns.TryGetValue(planned.RaceId, out long raceLast)
            && now < raceLast + _config.RaceCooldownSeconds)
        {
            return false;
        }

        _active.Add(planned);
        _lastProcessedSlot = slot;
        _nextSpawnAllowedSecond = now + _config.MinSpawnGapSeconds;
        _siteCooldowns[planned.SiteKey] = now;
        _raceCooldowns[planned.RaceId] = now;
        _spawnCount++;
        encounter = planned;
        return true;
    }

    /// <summary>
    /// Продвигает активные встречи к текущей секунде и возвращает произошедшие переходы стадий.
    /// </summary>
    public IReadOnlyList<HorrorStageChange> AdvanceEncounters()
    {
        long now = NowSeconds;
        var changes = new List<HorrorStageChange>();
        for (int i = 0; i < _active.Count; i++)
        {
            HorrorEncounter encounter = _active[i];
            HorrorEncounterStage from = encounter.Stage;
            int transitions = encounter.AdvanceTo(now);
            if (transitions > 0)
            {
                changes.Add(new HorrorStageChange(
                    encounter.Id,
                    encounter.RaceId,
                    encounter.SiteKey,
                    from,
                    encounter.Stage,
                    encounter.Warning,
                    now));
            }
        }

        return changes;
    }

    /// <summary>Убирает истёкшие встречи и возвращает их список.</summary>
    public IReadOnlyList<HorrorEncounter> ResolveExpired()
    {
        long now = NowSeconds;
        var expired = new List<HorrorEncounter>();
        for (int i = _active.Count - 1; i >= 0; i--)
        {
            if (_active[i].IsExpiredAt(now))
            {
                expired.Add(_active[i]);
                _active.RemoveAt(i);
                _resolvedCount++;
            }
        }

        expired.Reverse();
        return expired;
    }

    /// <summary>
    /// Принудительно заканчивает затянувшиеся плены аварийной эвакуацией (fail-forward).
    /// </summary>
    public IReadOnlyList<HorrorCaptivityOutcome> ResolveOverdueCaptivities()
    {
        long now = NowSeconds;
        var outcomes = new List<HorrorCaptivityOutcome>();
        for (int i = _captivities.Count - 1; i >= 0; i--)
        {
            HorrorCaptivity captivity = _captivities[i];
            if (!captivity.IsOverdueAt(now))
            {
                continue;
            }

            HorrorCaptivityOutcome outcome = HorrorCaptivityRules.ForceFailForward(captivity);
            _stress = Math.Clamp(_stress + outcome.FearAdded, 0, 100);
            outcomes.Add(outcome);
            _captivities.RemoveAt(i);
            _resolvedCount++;
        }

        outcomes.Reverse();
        return outcomes;
    }

    /// <summary>
    /// Переводит встречу в плен: существо утаскивает игрока в логово.
    /// </summary>
    /// <param name="encounter">Активная встреча на стадии погони или позднее.</param>
    /// <returns>Состояние плена или <see langword="null"/>, если встреча не активна.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="encounter"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">Если встреча ещё не дошла до погони.</exception>
    public HorrorCaptivity? Capture(HorrorEncounter encounter)
    {
        ArgumentNullException.ThrowIfNull(encounter);
        int index = _active.IndexOf(encounter);
        if (index < 0)
        {
            return null;
        }

        long now = NowSeconds;
        if (encounter.StageAt(now) < HorrorEncounterStage.Chase)
        {
            throw new InvalidOperationException("Существо ещё не готово тащить игрока в логово.");
        }

        long ordinal = _spawnCount + _resolvedCount + 1L;
        ulong id = HorrorSeeds.For(
            RootSeed,
            HorrorDomain.Captivity,
            encounter.SiteKey,
            HorrorSeeds.PurposeIdentity,
            ordinal);
        if (id == 0)
        {
            id = 1;
        }

        ulong seed = HorrorSeeds.For(
            RootSeed,
            HorrorDomain.Captivity,
            encounter.SiteKey,
            HorrorSeeds.PurposeInstanceSeed,
            ordinal);

        _active.RemoveAt(index);
        _resolvedCount++;
        var captivity = new HorrorCaptivity(id, seed, encounter, now);
        _captivities.Add(captivity);
        return captivity;
    }

    /// <summary>
    /// Выполняет действие игрока в плену и обновляет стресс/списки директора.
    /// </summary>
    /// <param name="captivity">Плен.</param>
    /// <param name="action">Действие.</param>
    /// <param name="alliesAvailable">Сколько союзников может вмешаться.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="captivity"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">Если плен не принадлежит директору или уже закончился.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если действие неизвестно.</exception>
    public HorrorCaptivityOutcome ResolveCaptivity(
        HorrorCaptivity captivity,
        HorrorCaptivityAction action,
        int alliesAvailable = 0)
    {
        ArgumentNullException.ThrowIfNull(captivity);
        if (!_captivities.Contains(captivity))
        {
            throw new InvalidOperationException("Этот плен не принадлежит директору или уже закончился.");
        }

        HorrorCaptivityOutcome outcome = HorrorCaptivityRules.Act(captivity, action, _config, alliesAvailable);
        _stress = Math.Clamp(_stress + outcome.FearAdded, 0, 100);
        if (outcome.Ended)
        {
            _captivities.Remove(captivity);
            _resolvedCount++;
        }

        return outcome;
    }

    /// <summary>
    /// Рассчитывает страх игрока по расе рядом, дистанции и условиям.
    /// </summary>
    /// <param name="raceId">Слаг расы рядом.</param>
    /// <param name="distance01">Дистанция 0..1 (0 — вплотную).</param>
    /// <param name="darkness01">Темнота 0..1.</param>
    /// <param name="hasLight">Есть ли свет.</param>
    /// <param name="inCover">Игрок в укрытии.</param>
    /// <param name="relicHeld">Игрок держит реликвию.</param>
    /// <param name="injuryLevel">Уровень травм 0..100.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="raceId"/> равен <see langword="null"/>.</exception>
    /// <exception cref="KeyNotFoundException">Если раса не найдена.</exception>
    public FearState ComposeFear(
        string raceId,
        double distance01,
        double darkness01,
        bool hasLight = false,
        bool inCover = false,
        bool relicHeld = false,
        int injuryLevel = 0)
    {
        HorrorRaceDefinition race = HorrorCatalog.GetById(raceId);
        return HorrorFearModel.Compose(new HorrorFearInput
        {
            Race = race,
            Distance01 = distance01,
            Darkness01 = darkness01,
            HasLight = hasLight,
            InCover = inCover,
            RelicHeld = relicHeld,
            InjuryLevel = injuryLevel,
            Stress = _stress,
            Config = _config,
        });
    }

    /// <summary>
    /// Выдаёт награды за встречу и запоминает открытый лор.
    /// </summary>
    /// <param name="encounter">Встреча.</param>
    /// <param name="verdict">Итог встречи.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="encounter"/> равен <see langword="null"/>.</exception>
    public IReadOnlyList<HorrorReward> AwardRewards(HorrorEncounter encounter, HorrorEncounterVerdict verdict)
    {
        ArgumentNullException.ThrowIfNull(encounter);
        IReadOnlyList<HorrorReward> rewards = HorrorRewardCatalog.ForVerdict(encounter.Seed, encounter.RaceId, verdict);
        for (int i = 0; i < rewards.Count; i++)
        {
            HorrorReward reward = rewards[i];
            if (reward.Kind == HorrorRewardKind.Lore && !_knownLore.Contains(reward.Id))
            {
                _knownLore.Add(reward.Id);
            }
        }

        return rewards;
    }

    /// <summary>Добавляет стресс (клампится 0..100).</summary>
    /// <param name="delta">Прибавка; отрицательные значения снижают стресс.</param>
    public void AddStress(int delta) => _stress = Math.Clamp(_stress + delta, 0, 100);

    /// <summary>Создаёт сохраняемое состояние (детерминированный порядок списков).</summary>
    public HorrorState CaptureSave()
    {
        var state = new HorrorState
        {
            SchemaVersion = HorrorState.CurrentSchemaVersion,
            ContentVersion = _config.ContentVersion,
            RulesetVersion = _config.RulesetVersion,
            WorldSeed = WorldSeed,
            ClockSeconds = NowSeconds,
            LastProcessedSlot = _lastProcessedSlot,
            NextSpawnAllowedSecond = _nextSpawnAllowedSecond,
            SpawnCount = _spawnCount,
            ResolvedCount = _resolvedCount,
            Stress = _stress,
        };

        var siteKeys = new List<ulong>(_siteCooldowns.Keys);
        siteKeys.Sort();
        for (int i = 0; i < siteKeys.Count; i++)
        {
            state.SiteCooldowns.Add(new HorrorState.SiteCooldownData
            {
                SiteKey = siteKeys[i],
                LastSpawnSecond = _siteCooldowns[siteKeys[i]],
            });
        }

        var raceIds = new List<string>(_raceCooldowns.Keys);
        raceIds.Sort(StringComparer.Ordinal);
        for (int i = 0; i < raceIds.Count; i++)
        {
            state.RaceCooldowns.Add(new HorrorState.RaceCooldownData
            {
                RaceId = raceIds[i],
                LastSpawnSecond = _raceCooldowns[raceIds[i]],
            });
        }

        for (int i = 0; i < _active.Count; i++)
        {
            HorrorEncounter encounter = _active[i];
            state.ActiveEncounters.Add(new HorrorState.ActiveHorrorData
            {
                Id = encounter.Id,
                Seed = encounter.Seed,
                RaceId = encounter.RaceId,
                SiteKey = encounter.SiteKey,
                SiteKind = encounter.SiteKind,
                Biome = encounter.Biome,
                SpawnedAtSecond = encounter.SpawnedAtSecond,
                ExpiresAtSecond = encounter.ExpiresAtSecond,
                Stage = encounter.Stage,
                StageEnteredAtSecond = encounter.StageEnteredAtSecond,
                WarningsShown = encounter.WarningsShown,
            });
        }

        for (int i = 0; i < _captivities.Count; i++)
        {
            HorrorCaptivity captivity = _captivities[i];
            state.Captivities.Add(new HorrorState.CaptivityData
            {
                Id = captivity.Id,
                Seed = captivity.Seed,
                EncounterId = captivity.EncounterId,
                RaceId = captivity.RaceId,
                SiteKey = captivity.SiteKey,
                CapturedAtSecond = captivity.CapturedAtSecond,
                TormentCount = captivity.TormentCount,
                FailedAttempts = captivity.FailedAttempts,
                Injuries = captivity.Injuries,
                LostGearUnits = captivity.LostGearUnits,
                LostCredits = captivity.LostCredits,
            });
        }

        state.KnownLore.AddRange(_knownLore);
        return state;
    }

    /// <summary>Сериализует состояние в JSON инвариантной культуры.</summary>
    public string WriteState() => HorrorState.ToJson(CaptureSave());

    /// <summary>Восстанавливает директор из JSON-строки.</summary>
    /// <param name="json">JSON, полученный из <see cref="WriteState"/>.</param>
    /// <param name="config">Настройки; <see langword="null"/> — по умолчанию.</param>
    /// <param name="clock">Необязательные внешние игровые часы.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON или состояние некорректны.</exception>
    public static HorrorDirector ReadState(string json, HorrorConfig? config = null, Func<long>? clock = null)
        => Restore(HorrorState.FromJson(json), config, clock);

    /// <summary>Восстанавливает директор из состояния с полной семантической валидацией.</summary>
    /// <param name="state">Состояние.</param>
    /// <param name="config">Настройки; <see langword="null"/> — по умолчанию.</param>
    /// <param name="clock">Необязательные внешние игровые часы.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если состояние некорректно.</exception>
    public static HorrorDirector Restore(HorrorState state, HorrorConfig? config = null, Func<long>? clock = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        HorrorConfig cfg = (config ?? HorrorConfig.Default).Normalize();
        ValidateState(state, cfg);

        var director = new HorrorDirector(state.WorldSeed, cfg, clock)
        {
            _nowSeconds = state.ClockSeconds,
            _lastProcessedSlot = state.LastProcessedSlot,
            _nextSpawnAllowedSecond = state.NextSpawnAllowedSecond,
            _spawnCount = state.SpawnCount,
            _resolvedCount = state.ResolvedCount,
            _stress = state.Stress,
        };

        if (state.SiteCooldowns is not null)
        {
            for (int i = 0; i < state.SiteCooldowns.Count; i++)
            {
                HorrorState.SiteCooldownData data = state.SiteCooldowns[i];
                director._siteCooldowns[data.SiteKey] = data.LastSpawnSecond;
            }
        }

        if (state.RaceCooldowns is not null)
        {
            for (int i = 0; i < state.RaceCooldowns.Count; i++)
            {
                HorrorState.RaceCooldownData data = state.RaceCooldowns[i];
                director._raceCooldowns[data.RaceId] = data.LastSpawnSecond;
            }
        }

        if (state.ActiveEncounters is not null)
        {
            for (int i = 0; i < state.ActiveEncounters.Count; i++)
            {
                HorrorState.ActiveHorrorData data = state.ActiveEncounters[i];
                HorrorRaceDefinition race = HorrorCatalog.GetById(data.RaceId);
                director._active.Add(new HorrorEncounter(
                    data.Id,
                    data.Seed,
                    race,
                    data.SiteKind,
                    data.Biome,
                    data.SiteKey,
                    data.SpawnedAtSecond,
                    data.ExpiresAtSecond,
                    data.Stage,
                    data.StageEnteredAtSecond,
                    data.WarningsShown,
                    cfg));
            }
        }

        if (state.Captivities is not null)
        {
            for (int i = 0; i < state.Captivities.Count; i++)
            {
                HorrorState.CaptivityData data = state.Captivities[i];
                director._captivities.Add(new HorrorCaptivity(
                    data.Id,
                    data.Seed,
                    HorrorCatalog.GetById(data.RaceId),
                    data.SiteKey,
                    data.EncounterId,
                    data.CapturedAtSecond,
                    data.TormentCount,
                    data.FailedAttempts,
                    data.Injuries,
                    data.LostGearUnits,
                    data.LostCredits,
                    cfg));
            }
        }

        if (state.KnownLore is not null)
        {
            for (int i = 0; i < state.KnownLore.Count; i++)
            {
                string lore = state.KnownLore[i];
                if (!director._knownLore.Contains(lore))
                {
                    director._knownLore.Add(lore);
                }
            }
        }

        return director;
    }

    private static void ValidateState(HorrorState state, HorrorConfig config)
    {
        if (state.SchemaVersion != HorrorState.CurrentSchemaVersion)
        {
            throw new InvalidDataException($"Неподдерживаемая схема хоррора: {state.SchemaVersion}.");
        }

        if (state.ContentVersion < 1 || state.RulesetVersion < 1)
        {
            throw new InvalidDataException("Версии контента/правил хоррора должны быть ≥ 1.");
        }

        if (state.ContentVersion != config.ContentVersion || state.RulesetVersion != config.RulesetVersion)
        {
            throw new InvalidDataException("Версии контента/правил не совпадают с настройками директора.");
        }

        if (state.ClockSeconds < 0 || state.LastProcessedSlot < -1 || state.NextSpawnAllowedSecond < 0)
        {
            throw new InvalidDataException("Времена директора хоррора некорректны.");
        }

        if (state.SpawnCount < 0 || state.ResolvedCount < 0 || state.Stress is < 0 or > 100)
        {
            throw new InvalidDataException("Счётчики или стресс директора хоррора некорректны.");
        }

        if (state.SiteCooldowns is null || state.RaceCooldowns is null
            || state.ActiveEncounters is null || state.Captivities is null || state.KnownLore is null)
        {
            throw new InvalidDataException("В сохранении хоррора отсутствуют обязательные списки.");
        }

        var siteKeys = new HashSet<ulong>();
        for (int i = 0; i < state.SiteCooldowns.Count; i++)
        {
            HorrorState.SiteCooldownData data = state.SiteCooldowns[i];
            if (data is null || data.SiteKey == 0 || data.LastSpawnSecond < 0 || !siteKeys.Add(data.SiteKey))
            {
                throw new InvalidDataException("Некорректный или повторный кулдаун места.");
            }
        }

        var raceIds = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < state.RaceCooldowns.Count; i++)
        {
            HorrorState.RaceCooldownData data = state.RaceCooldowns[i];
            if (data is null || string.IsNullOrWhiteSpace(data.RaceId) || data.LastSpawnSecond < 0
                || HorrorCatalog.FindById(data.RaceId) is null || !raceIds.Add(data.RaceId))
            {
                throw new InvalidDataException("Некорректный или повторный кулдаун расы.");
            }
        }

        if (state.ActiveEncounters.Count > config.MaxActiveEncounters)
        {
            throw new InvalidDataException("Активных встреч больше лимита настроек.");
        }

        var encounterIds = new HashSet<ulong>();
        for (int i = 0; i < state.ActiveEncounters.Count; i++)
        {
            HorrorState.ActiveHorrorData data = state.ActiveEncounters[i];
            if (data is null || data.Id == 0 || !encounterIds.Add(data.Id))
            {
                throw new InvalidDataException("Некорректный или повторный идентификатор встречи.");
            }

            if (string.IsNullOrWhiteSpace(data.RaceId) || HorrorCatalog.FindById(data.RaceId) is null)
            {
                throw new InvalidDataException("Активная встреча ссылается на неизвестную расу.");
            }

            if (data.SiteKey == 0
                || !Enum.IsDefined(typeof(HorrorSiteKind), data.SiteKind)
                || !Enum.IsDefined(typeof(HorrorBiome), data.Biome))
            {
                throw new InvalidDataException("Активная встреча содержит некорректное место.");
            }

            if (!Enum.IsDefined(typeof(HorrorEncounterStage), data.Stage)
                || data.Stage >= HorrorEncounterStage.Captivity)
            {
                throw new InvalidDataException("Активная встреча содержит некорректную стадию.");
            }

            if (data.SpawnedAtSecond < 0 || data.StageEnteredAtSecond < data.SpawnedAtSecond
                || data.StageEnteredAtSecond > state.ClockSeconds
                || data.ExpiresAtSecond < data.SpawnedAtSecond
                || data.WarningsShown is < 0 or > HorrorRaceDefinition.WarningCount)
            {
                throw new InvalidDataException("Активная встреча содержит некорректные времена.");
            }
        }

        var captivityIds = new HashSet<ulong>();
        HorrorInjuries allInjuries = AllInjuries();
        for (int i = 0; i < state.Captivities.Count; i++)
        {
            HorrorState.CaptivityData data = state.Captivities[i];
            if (data is null || data.Id == 0 || !captivityIds.Add(data.Id))
            {
                throw new InvalidDataException("Некорректный или повторный идентификатор плена.");
            }

            if (string.IsNullOrWhiteSpace(data.RaceId) || HorrorCatalog.FindById(data.RaceId) is null)
            {
                throw new InvalidDataException("Плен ссылается на неизвестную расу.");
            }

            if (data.SiteKey == 0 || data.EncounterId == 0)
            {
                throw new InvalidDataException("Плен содержит некорректный ключ места или встречи.");
            }

            if (data.CapturedAtSecond < 0 || data.CapturedAtSecond > state.ClockSeconds
                || data.TormentCount is < 0 or > 1000
                || data.FailedAttempts is < 0 or > 100
                || data.LostGearUnits < 0
                || data.LostCredits < 0)
            {
                throw new InvalidDataException("Плен содержит некорректные счётчики.");
            }

            if ((data.Injuries & ~allInjuries) != 0)
            {
                throw new InvalidDataException("Плен содержит неизвестные флаги травм.");
            }
        }

        var lore = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < state.KnownLore.Count; i++)
        {
            string? entry = state.KnownLore[i];
            if (string.IsNullOrWhiteSpace(entry) || entry.Length > 80)
            {
                throw new InvalidDataException("Некорректная запись кодекса хоррора.");
            }

            lore.Add(entry);
        }
    }

    private static HorrorInjuries AllInjuries()
    {
        HorrorInjuries all = HorrorInjuries.None;
        foreach (HorrorInjuries value in Enum.GetValues<HorrorInjuries>())
        {
            all |= value;
        }

        return all;
    }
}