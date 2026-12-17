using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Horror;

/// <summary>Рантайм-состояние модуля «Страх и кирпичи».</summary>
/// <remarks>
/// Хранит значение и стадию страха, активный эпизод, счётчики, кулдауны и активные кирпичи.
/// Методы <see cref="Clamped"/> и <see cref="Normalize"/> приводят состояние к безопасным
/// пределам и согласуют стадию с порогами настроек.
/// </remarks>
public sealed class FearBrickState
{
    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Последний обработанный игровой тик (≥ 0).</summary>
    public long CurrentTick { get; set; }

    /// <summary>Был ли уже обработан хотя бы один тик (для расчёта первого шага времени).</summary>
    public bool HasProcessedTick { get; set; }

    /// <summary>Значение страха 0..100.</summary>
    public double FearValue { get; set; }

    /// <summary>Стадия страха (после нормализации выводится из <see cref="FearValue"/>).</summary>
    public FearLevel Level { get; set; }

    /// <summary>Идентификатор текущего эпизода или 0.</summary>
    public ulong ActiveEpisodeId { get; set; }

    /// <summary>Игровой тик старта текущего эпизода (0, если эпизода нет).</summary>
    public long EpisodeStartedTick { get; set; }

    /// <summary>Число всплесков в текущем эпизоде.</summary>
    public int EpisodeBurstCount { get; set; }

    /// <summary>Тик последнего запуска эпизода (−1 — не было).</summary>
    public long LastTerrifiedTriggerTick { get; set; } = -1;

    /// <summary>Тик последнего панического всплеска (−1 — не было).</summary>
    public long LastPanicBurstTick { get; set; } = -1;

    /// <summary>Сколько эпизодов запущено за всё время.</summary>
    public long TotalEpisodes { get; set; }

    /// <summary>Сколько панических всплесков (включая серии) выполнено.</summary>
    public long TotalPanicBursts { get; set; }

    /// <summary>Сколько кирпичей порождено за всё время.</summary>
    public long TotalBricksSpawned { get; set; }

    /// <summary>Активные кирпичи в порядке спавна (новые в конце).</summary>
    public List<BrickSpawnSpec> ActiveBricks { get; set; } = new();

    /// <summary>Возвращает нормализованную копию состояния с учётом лимитов настроек.</summary>
    /// <param name="settings">Настройки или <see langword="null"/> — по умолчанию.</param>
    public FearBrickState Clamped(FearBrickSettings? settings = null)
    {
        FearBrickSettings effective = (settings ?? FearBrickSettings.Default).Normalize();
        long currentTick = CurrentTick < 0 ? 0 : CurrentTick;
        double fear = double.IsFinite(FearValue) ? Math.Clamp(FearValue, 0.0, 100.0) : 0.0;
        FearLevel level = FearBrickRules.LevelFor(fear, effective);

        ulong activeEpisodeId = ActiveEpisodeId;
        int burstCount = EpisodeBurstCount;
        long episodeStarted = EpisodeStartedTick;
        if (activeEpisodeId == 0UL || burstCount <= 0)
        {
            activeEpisodeId = 0UL;
            burstCount = 0;
            episodeStarted = 0;
        }
        else
        {
            burstCount = Math.Clamp(burstCount, 1, effective.EffectiveBurstsPerEpisode);
            episodeStarted = Math.Clamp(episodeStarted, 0, currentTick);
        }

        var bricks = new List<BrickSpawnSpec>();
        var seenIds = new HashSet<ulong>();
        if (ActiveBricks is not null)
        {
            for (int i = 0; i < ActiveBricks.Count; i++)
            {
                BrickSpawnSpec? raw = ActiveBricks[i];
                if (raw is null)
                {
                    continue;
                }

                BrickSpawnSpec clamped = raw.Clamped();
                if (clamped.BrickId == 0UL || clamped.DespawnTick <= currentTick)
                {
                    continue;
                }

                if (!seenIds.Add(clamped.BrickId))
                {
                    continue;
                }

                bricks.Add(clamped);
            }
        }

        int limit = effective.EffectiveActiveBrickLimit;
        if (bricks.Count > limit)
        {
            bricks.RemoveRange(0, bricks.Count - limit);
        }

        if (limit == 0)
        {
            bricks.Clear();
        }

        return new FearBrickState
        {
            WorldSeed = WorldSeed,
            CurrentTick = currentTick,
            HasProcessedTick = HasProcessedTick,
            FearValue = fear,
            Level = level,
            ActiveEpisodeId = activeEpisodeId,
            EpisodeStartedTick = episodeStarted,
            EpisodeBurstCount = burstCount,
            LastTerrifiedTriggerTick = NormalizeSentinel(LastTerrifiedTriggerTick, currentTick),
            LastPanicBurstTick = NormalizeSentinel(LastPanicBurstTick, currentTick),
            TotalEpisodes = Math.Max(0L, TotalEpisodes),
            TotalPanicBursts = Math.Max(0L, TotalPanicBursts),
            TotalBricksSpawned = Math.Max(0L, TotalBricksSpawned),
            ActiveBricks = bricks,
        };
    }

    /// <summary>Нормализует состояние на месте и возвращает его же.</summary>
    /// <param name="settings">Настройки или <see langword="null"/> — по умолчанию.</param>
    public FearBrickState Normalize(FearBrickSettings? settings = null)
    {
        FearBrickState clamped = Clamped(settings);
        WorldSeed = clamped.WorldSeed;
        CurrentTick = clamped.CurrentTick;
        HasProcessedTick = clamped.HasProcessedTick;
        FearValue = clamped.FearValue;
        Level = clamped.Level;
        ActiveEpisodeId = clamped.ActiveEpisodeId;
        EpisodeStartedTick = clamped.EpisodeStartedTick;
        EpisodeBurstCount = clamped.EpisodeBurstCount;
        LastTerrifiedTriggerTick = clamped.LastTerrifiedTriggerTick;
        LastPanicBurstTick = clamped.LastPanicBurstTick;
        TotalEpisodes = clamped.TotalEpisodes;
        TotalPanicBursts = clamped.TotalPanicBursts;
        TotalBricksSpawned = clamped.TotalBricksSpawned;
        ActiveBricks = clamped.ActiveBricks;
        return this;
    }

    private static long NormalizeSentinel(long value, long currentTick)
    {
        if (value < 0L)
        {
            return -1L;
        }

        return value > currentTick ? currentTick : value;
    }
}
