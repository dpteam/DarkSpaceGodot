using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Horror;

/// <summary>
/// Директор модуля «Страх и кирпичи»: страх игрока, стадии, «кирпичные» эпизоды, спавн,
/// деспавн, подбор и сохранение состояния.
/// </summary>
/// <remarks>
/// <para>
/// Модуль автономен: не связан с <c>WorldSimulation</c>, снимком, golden, сетью и UI.
/// Все расчёты детерминированы от <c>(worldSeed, playerId, tick, seedSalt)</c> через
/// <see cref="FearBrickSeeds"/> с изолированным тегом <c>"fear-bricks"</c>.
/// </para>
/// <para>
/// Настройки нормализуются при создании; состояние ограничено лимитами
/// <see cref="FearBrickSettings"/> и может быть сохранено/восстановлено через
/// <see cref="WriteState"/> / <see cref="ReadState"/> (JSON schema 1).
/// </para>
/// </remarks>
public sealed class FearBrickDirector
{
    private const double MaxDeltaSeconds = 10.0;

    private const double StageThreatFactorDefault = 0.85;
    private const double StageDistanceFactorMin = 0.3;
    private const double StageDistancePenalty = 0.7;
    private const double SleepEyesFactor = 0.75;
    private const double MonsterEyesFactor = 0.65;
    private const double DarknessWithLightFactor = 0.35;

    private const double DarknessGainPerSecond = 1.6;
    private const double StormGainPerSecond = 0.8;
    private const double MonsterGainPerSecond = 2.6;
    private const double ChaseGainPerSecond = 4.5;
    private const double LowSanityGainPerSecond = 1.8;
    private const double IsolationGainPerSecond = 0.9;

    private const double LightningSpike = 5.0;
    private const double SharpSoundSpike = 3.5;

    private const double AllyReliefPerSecond = 0.45;
    private const double MaxRelievingAllies = 3.0;
    private const double CoopReliefPerSecond = 1.6;
    private const double LightReliefPerSecond = 1.0;
    private const double CoverReliefPerSecond = 0.8;
    private const double SedativeReliefPerSecond = 3.0;

    private const int SoftMaxTerrifiedBricks = 1;
    private const int SoftMaxPanicBricks = 2;

    private readonly FearBrickSettings _settings;
    private FearBrickState _state;

    private FearBrickDirector(ulong worldSeed, FearBrickSettings settings, FearBrickState state)
    {
        WorldSeed = worldSeed;
        _settings = settings;
        _state = state;
        _state.WorldSeed = worldSeed;
    }

    /// <summary>Мировой сид директора.</summary>
    public ulong WorldSeed { get; }

    /// <summary>Нормализованные настройки директора.</summary>
    public FearBrickSettings Settings => _settings;

    /// <summary>Текущее рантайм-состояние.</summary>
    public FearBrickState State => _state;

    /// <summary>Последний обработанный игровой тик.</summary>
    public long CurrentTick => _state.CurrentTick;

    /// <summary>Текущее значение страха 0..100.</summary>
    public double FearValue => _state.FearValue;

    /// <summary>Текущая стадия страха.</summary>
    public FearLevel Level => _state.Level;

    /// <summary>Активные кирпичи в порядке спавна.</summary>
    public IReadOnlyList<BrickSpawnSpec> ActiveBricks => _state.ActiveBricks;

    /// <summary>Создаёт директор для мирового сида.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="settings">Настройки или <see langword="null"/> — по умолчанию.</param>
    public static FearBrickDirector Create(ulong worldSeed, FearBrickSettings? settings = null)
    {
        FearBrickSettings effective = (settings ?? FearBrickSettings.Default).Normalize();
        var state = new FearBrickState { WorldSeed = worldSeed };
        return new FearBrickDirector(worldSeed, effective, state);
    }

    /// <summary>Сбрасывает состояние к спокойному старту, сохраняя сид и настройки.</summary>
    public void Reset()
    {
        _state = new FearBrickState { WorldSeed = WorldSeed };
    }

    /// <summary>Прижимает текущее состояние к лимитам и порогам настроек.</summary>
    public void Clamp()
    {
        _state.Normalize(_settings);
        _state.WorldSeed = WorldSeed;
    }

    /// <summary>Возвращает нормализованную копию состояния (снимок).</summary>
    public FearBrickState Snapshot() => _state.Clamped(_settings);

    /// <summary>
    /// Обрабатывает один игровой тик: страх, стадии, триггеры, спавн/деспавн кирпичей и шум.
    /// </summary>
    /// <param name="input">Входные данные тика.</param>
    /// <returns>Результат тика с порождёнными кирпичами, стадией, шумом и нарративом.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="input"/> равен <see langword="null"/>.</exception>
    public FearBrickTickResult Update(FearBrickInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        FearBrickRules.DescribeFlags(input, out FearDriverKind drivers, out FearModifierKind modifiers);

        long requestedTick = input.Tick < 0 ? 0 : input.Tick;
        bool first = !_state.HasProcessedTick;
        FearLevel previousLevel = _state.Level;

        long tick = requestedTick;
        double delta;
        if (first)
        {
            delta = double.IsFinite(input.DeltaSeconds) ? Math.Clamp(input.DeltaSeconds, 0.0, MaxDeltaSeconds) : 0.0;
            _state.HasProcessedTick = true;
            _state.CurrentTick = tick;
        }
        else if (tick > _state.CurrentTick)
        {
            delta = Math.Min((double)(tick - _state.CurrentTick), MaxDeltaSeconds);
            _state.CurrentTick = tick;
        }
        else
        {
            tick = _state.CurrentTick;
            delta = 0.0;
        }

        if (delta <= 0.0)
        {
            return BuildResult(
                input,
                tick,
                0.0,
                previousLevel,
                drivers,
                modifiers,
                Array.Empty<BrickSpawnSpec>(),
                Array.Empty<ulong>(),
                narrative: null,
                panicSeriesActive: IsPanicSeriesActive());
        }

        List<ulong> despawned = DespawnExpired(tick);
        UpdateFear(input, delta);

        var spawned = new List<BrickSpawnSpec>();
        FearBrickNarrative? narrative = null;
        bool panicSeriesActive = false;

        if (_state.Level < FearLevel.Terrified && _state.ActiveEpisodeId != 0UL)
        {
            CloseEpisode();
        }

        if (_settings.Intensity != HorrorIntensity.Off)
        {
            if (!input.InSafeZone)
            {
                int available = _settings.EffectiveActiveBrickLimit - _state.ActiveBricks.Count;
                if (available > 0)
                {
                    bool panic = _state.Level == FearLevel.Panic;
                    if (_state.Level >= FearLevel.Terrified
                        && _state.ActiveEpisodeId == 0UL
                        && EpisodeCooldownElapsed(tick))
                    {
                        StartEpisode(tick);
                        BrickSpawnCause cause = panic ? BrickSpawnCause.PanicBurst : BrickSpawnCause.TerrifiedThreshold;
                        int count = SpawnBurst(input, tick, cause, available, spawned);
                        _state.LastTerrifiedTriggerTick = tick;
                        if (panic)
                        {
                            _state.LastPanicBurstTick = tick;
                        }

                        if (count > 0)
                        {
                            narrative = ComposeNarrative(input, tick, cause, count);
                        }
                    }
                    else if (panic
                        && _state.ActiveEpisodeId != 0UL
                        && _state.EpisodeBurstCount > 0
                        && _state.EpisodeBurstCount < _settings.EffectiveBurstsPerEpisode
                        && PanicCooldownElapsed(tick))
                    {
                        const BrickSpawnCause cause = BrickSpawnCause.PanicSeries;
                        int count = SpawnBurst(input, tick, cause, available, spawned);
                        _state.LastPanicBurstTick = tick;
                        if (count > 0)
                        {
                            narrative = ComposeNarrative(input, tick, cause, count);
                        }
                    }
                }
            }
        }

        panicSeriesActive = IsPanicSeriesActive();
        return BuildResult(
            input,
            tick,
            delta,
            previousLevel,
            drivers,
            modifiers,
            spawned,
            despawned,
            narrative,
            panicSeriesActive);
    }

    /// <summary>
    /// Пытается подобрать активный кирпич: удаляет его из активных и возвращает данные подбора.
    /// </summary>
    /// <param name="brickId">Идентификатор кирпича.</param>
    /// <param name="playerId">Идентификатор подобравшего игрока.</param>
    /// <param name="tick">Игровой тик подбора.</param>
    /// <returns>Данные подбора или <see langword="null"/>, если кирпич не найден.</returns>
    public BrickPickup? TryPickup(ulong brickId, ulong playerId, long tick)
    {
        for (int i = 0; i < _state.ActiveBricks.Count; i++)
        {
            BrickSpawnSpec spec = _state.ActiveBricks[i];
            if (spec.BrickId != brickId)
            {
                continue;
            }

            _state.ActiveBricks.RemoveAt(i);
            return BrickPickupRules.CreatePickup(spec, playerId, tick);
        }

        return null;
    }

    /// <summary>Сериализует текущее состояние в JSON schema 1.</summary>
    public string WriteState() => FearBrickStateSave.ToJson(_state, _settings);

    /// <summary>Восстанавливает состояние из JSON schema 1.</summary>
    /// <param name="json">JSON, полученный из <see cref="WriteState"/>.</param>
    /// <param name="settings">Настройки или <see langword="null"/> — по умолчанию.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="System.IO.InvalidDataException">Если JSON повреждён или структурно невалиден.</exception>
    public static FearBrickDirector ReadState(string json, FearBrickSettings? settings = null)
    {
        FearBrickStateSave save = FearBrickStateSave.FromJson(json);
        FearBrickSettings effective = (settings ?? FearBrickSettings.Default).Normalize();
        FearBrickState state = save.Normalize(effective);
        return new FearBrickDirector(state.WorldSeed, effective, state);
    }

    /// <summary>Восстанавливает директор из рантайм-состояния (с клампами и лимитами настроек).</summary>
    /// <param name="state">Состояние для восстановления.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public void Restore(FearBrickState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        FearBrickState clamped = state.Clamped(_settings);
        clamped.WorldSeed = WorldSeed;
        _state = clamped;
    }

    private void UpdateFear(FearBrickInput input, double delta)
    {
        if (_settings.Intensity == HorrorIntensity.Off)
        {
            _state.FearValue = 0.0;
            _state.Level = FearLevel.Calm;
            return;
        }

        int gainPermille = _settings.EffectiveGainPermille;
        if (input.SedativeActive)
        {
            gainPermille = (gainPermille * Math.Clamp(_settings.SedativeGainPermille, 100, 1000)) / 1000;
        }

        int decayPermille = _settings.EffectiveDecayPermille;
        double reliefPerSecond = 0.0;
        int allies = Math.Clamp(input.AllyCount, 0, 8);
        if (allies > 0)
        {
            reliefPerSecond += Math.Min(allies, (int)MaxRelievingAllies) * AllyReliefPerSecond;
        }

        if (input.CoopSupport)
        {
            reliefPerSecond += CoopReliefPerSecond;
        }

        if (input.HasLight)
        {
            reliefPerSecond += LightReliefPerSecond;
        }

        if (input.InCover)
        {
            reliefPerSecond += CoverReliefPerSecond;
        }

        if (input.SedativeActive)
        {
            reliefPerSecond += SedativeReliefPerSecond;
        }

        double positive;
        if (input.InSafeZone)
        {
            positive = 0.0;
        }
        else
        {
            double positivePerSecond = 0.0;
            double eyeFactor = input.AvoidsEyeContact ? SleepEyesFactor : 1.0;

            if (input.EncounterStage.HasValue
                && Enum.IsDefined(typeof(HorrorEncounterStage), input.EncounterStage.Value))
            {
                double distance = FearBrickRules.Safe01(input.EncounterDistance01);
                double distanceFactor = 1.0 - (StageDistancePenalty * distance);
                if (distanceFactor < StageDistanceFactorMin)
                {
                    distanceFactor = StageDistanceFactorMin;
                }

                double threatFactor = input.Threat.HasValue
                    && Enum.IsDefined(typeof(HorrorThreat), input.Threat.Value)
                    ? FearBrickRules.ThreatFactor(input.Threat)
                    : StageThreatFactorDefault;
                positivePerSecond += FearBrickRules.StageGainPerSecond(input.EncounterStage.Value)
                    * threatFactor * distanceFactor * eyeFactor;
            }

            double darkness = FearBrickRules.Safe01(input.Darkness01);
            if (darkness > 0.0)
            {
                positivePerSecond += darkness * DarknessGainPerSecond * (input.HasLight ? DarknessWithLightFactor : 1.0);
            }

            if (input.Storm)
            {
                positivePerSecond += StormGainPerSecond;
            }

            if (input.MonsterSeen)
            {
                positivePerSecond += MonsterGainPerSecond * (input.AvoidsEyeContact ? MonsterEyesFactor : 1.0);
            }

            if (input.InChase)
            {
                positivePerSecond += ChaseGainPerSecond;
            }

            if (input.LowSanity)
            {
                positivePerSecond += LowSanityGainPerSecond;
            }

            if (allies <= 0)
            {
                positivePerSecond += IsolationGainPerSecond;
            }

            double spike = 0.0;
            if (input.LightningFlash)
            {
                spike += LightningSpike;
            }

            if (input.SharpSound)
            {
                spike += SharpSoundSpike;
            }

            positive = ((positivePerSecond * delta) + spike) * gainPermille / 1000.0;
        }

        double negative;
        if (input.InSafeZone)
        {
            negative = ((_settings.SafeZoneDecayPerSecond * delta) + (reliefPerSecond * delta))
                * decayPermille / 1000.0;
        }
        else
        {
            negative = ((reliefPerSecond + _settings.DecayPerSecond) * delta) * decayPermille / 1000.0;
        }

        double next = Math.Clamp(_state.FearValue + positive - negative, 0.0, 100.0);
        _state.FearValue = next;
        _state.Level = FearBrickRules.LevelFor(next, _settings);
    }

    private int SpawnBurst(
        FearBrickInput input,
        long tick,
        BrickSpawnCause cause,
        int available,
        List<BrickSpawnSpec> spawned)
    {
        double threat01 = FearBrickRules.Threat01(input.Threat);
        int desired = ComputeBurstCount(_state.Level, threat01);
        desired = Math.Min(desired, _settings.MaxBricksPerBurst);
        desired = Math.Min(desired, available);
        if (_settings.Intensity == HorrorIntensity.Soft)
        {
            int softCap = _state.Level == FearLevel.Panic ? SoftMaxPanicBricks : SoftMaxTerrifiedBricks;
            desired = Math.Min(desired, softCap);
        }

        if (desired <= 0)
        {
            return 0;
        }

        var request = new BrickSpawnRequest
        {
            WorldSeed = WorldSeed,
            PlayerId = input.PlayerId,
            Tick = tick,
            SeedSalt = input.SeedSalt,
            EpisodeId = _state.ActiveEpisodeId,
            Cause = cause,
            Level = _state.Level,
            Fear01 = FearBrickRules.Safe01(_state.FearValue / 100.0),
            Threat01 = threat01,
            RequestedCount = desired,
        };
        List<BrickSpawnSpec> specs = BrickSpawnGenerator.Generate(request);
        if (specs.Count == 0)
        {
            return 0;
        }

        for (int i = 0; i < specs.Count; i++)
        {
            _state.ActiveBricks.Add(specs[i]);
            spawned.Add(specs[i]);
        }

        _state.EpisodeBurstCount = _state.EpisodeBurstCount >= int.MaxValue
            ? int.MaxValue
            : _state.EpisodeBurstCount + 1;
        _state.TotalBricksSpawned = AddCounter(_state.TotalBricksSpawned, specs.Count);
        if (cause == BrickSpawnCause.PanicBurst || cause == BrickSpawnCause.PanicSeries)
        {
            _state.TotalPanicBursts = AddCounter(_state.TotalPanicBursts, 1L);
        }

        return specs.Count;
    }

    private FearBrickNarrative ComposeNarrative(
        FearBrickInput input,
        long tick,
        BrickSpawnCause cause,
        int brickCount)
    {
        ulong tickSeed = FearBrickSeeds.For(WorldSeed, input.PlayerId, tick, input.SeedSalt);
        ulong lineSeed = FearBrickSeeds.ForPurpose(tickSeed, FearBrickSeeds.PurposeLines);
        bool soft = _settings.Intensity == HorrorIntensity.Soft;
        bool panicSeries = cause == BrickSpawnCause.PanicSeries;
        bool firstEpisode = _state.TotalEpisodes == 1 && !panicSeries;
        return FearBrickLines.Compose(_state.Level, cause, soft, lineSeed, brickCount, firstEpisode, panicSeries);
    }

    private List<ulong> DespawnExpired(long tick)
    {
        var removed = new List<ulong>();
        for (int i = _state.ActiveBricks.Count - 1; i >= 0; i--)
        {
            if (_state.ActiveBricks[i].DespawnTick <= tick)
            {
                removed.Add(_state.ActiveBricks[i].BrickId);
                _state.ActiveBricks.RemoveAt(i);
            }
        }

        removed.Reverse();
        return removed;
    }

    private void StartEpisode(long tick)
    {
        long next = _state.TotalEpisodes < long.MaxValue ? _state.TotalEpisodes + 1 : long.MaxValue;
        _state.TotalEpisodes = next;
        _state.ActiveEpisodeId = next <= 0 ? 1UL : (ulong)next;
        _state.EpisodeStartedTick = tick;
        _state.EpisodeBurstCount = 0;
    }

    private void CloseEpisode()
    {
        _state.ActiveEpisodeId = 0UL;
        _state.EpisodeStartedTick = 0;
        _state.EpisodeBurstCount = 0;
    }

    private bool EpisodeCooldownElapsed(long tick)
    {
        long last = _state.LastTerrifiedTriggerTick;
        return last < 0L || tick - last >= _settings.EpisodeCooldownSeconds;
    }

    private bool PanicCooldownElapsed(long tick)
    {
        long last = _state.LastPanicBurstTick;
        return last < 0L || tick - last >= _settings.PanicBurstCooldownSeconds;
    }

    private bool IsPanicSeriesActive()
        => _state.Level == FearLevel.Panic
            && _state.ActiveEpisodeId != 0UL
            && _state.EpisodeBurstCount > 0
            && _state.EpisodeBurstCount < _settings.EffectiveBurstsPerEpisode;

    private FearBrickTickResult BuildResult(
        FearBrickInput input,
        long tick,
        double delta,
        FearLevel previousLevel,
        FearDriverKind drivers,
        FearModifierKind modifiers,
        IReadOnlyList<BrickSpawnSpec> spawned,
        IReadOnlyList<ulong> despawned,
        FearBrickNarrative? narrative,
        bool panicSeriesActive)
    {
        int tremor = FearBrickRules.TremorPercent(_state.FearValue, _settings, input.SedativeActive);
        int breath = FearBrickRules.BreathPerMinute(_state.FearValue, _settings, input.SedativeActive);
        double noise = FearBrickRules.AttentionNoise01(
            _state.FearValue,
            tremor,
            breath,
            _settings,
            input.SedativeActive,
            input.InSafeZone);
        bool attracts = noise >= FearBrickRules.AttentionNoiseThreshold;

        return new FearBrickTickResult
        {
            Tick = tick,
            DeltaSeconds = delta,
            PlayerId = input.PlayerId,
            FearValue = _state.FearValue,
            Level = _state.Level,
            PreviousLevel = previousLevel,
            LevelChanged = _state.Level != previousLevel,
            InSafeZone = input.InSafeZone,
            TremorPercent = tremor,
            BreathPerMinute = breath,
            AttentionNoise01 = noise,
            AttractsAttention = attracts,
            Drivers = drivers,
            Modifiers = modifiers,
            SpawnedBricks = spawned,
            DespawnedBrickIds = despawned,
            ActiveBrickCount = _state.ActiveBricks.Count,
            EpisodeId = _state.ActiveEpisodeId,
            EpisodeBurstCount = _state.EpisodeBurstCount,
            PanicSeriesActive = panicSeriesActive,
            Narrative = narrative,
        };
    }

    private static int ComputeBurstCount(FearLevel level, double threat01)
    {
        double threat = FearBrickRules.Safe01(threat01);
        if (level == FearLevel.Panic)
        {
            return 2 + (int)Math.Floor(threat * 2.999);
        }

        return 1 + (int)Math.Floor(threat * 2.999);
    }

    private static long AddCounter(long value, long delta)
    {
        if (value < 0L)
        {
            value = 0L;
        }

        return value > long.MaxValue - delta ? long.MaxValue : value + delta;
    }
}
