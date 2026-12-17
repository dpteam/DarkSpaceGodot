using System;

namespace DarkSpace.Core.Horror;

/// <summary>
/// Настройки модуля «Страх и кирпичи»: интенсивность, пороги, скорости и лимиты.
/// </summary>
/// <remarks>
/// <para>
/// Все значения нормализуются в <see cref="Normalize"/>: числа клампятся, пороги выстраиваются
/// строго по возрастанию, неизвестные значения перечислений заменяются безопасными.
/// </para>
/// <para>
/// Интенсивность <see cref="HorrorIntensity.Off"/> полностью отключает страх и спавн кирпичей,
/// <see cref="HorrorIntensity.Soft"/> замедляет рост страха, ускоряет спад, уменьшает всплески
/// и включает цензурные реплики, <see cref="HorrorIntensity.Full"/> использует настройки как есть.
/// </para>
/// </remarks>
public sealed class FearBrickSettings
{
    /// <summary>Максимум одновременно активных кирпичей (верхняя граница настройки).</summary>
    public const int MaxActiveBricksLimit = 128;

    /// <summary>Максимум кирпичей в одном всплеске (верхняя граница настройки).</summary>
    public const int MaxBricksPerBurstLimit = 12;

    /// <summary>Максимум всплесков в одном эпизоде (верхняя граница настройки).</summary>
    public const int MaxBurstsPerEpisodeLimit = 32;

    /// <summary>Максимальный кулдаун эпизода/всплеска, секунды.</summary>
    public const int MaxCooldownSeconds = 3600;

    /// <summary>Конфигурация по умолчанию.</summary>
    public static FearBrickSettings Default { get; } = new();

    /// <summary>Интенсивность хоррора; по умолчанию полная.</summary>
    public HorrorIntensity Intensity { get; init; } = HorrorIntensity.Full;

    /// <summary>Максимум одновременно активных кирпичей (0..128, по умолчанию 32).</summary>
    public int MaxActiveBricks { get; init; } = 32;

    /// <summary>Максимум кирпичей в одном всплеске (1..12, по умолчанию 6).</summary>
    public int MaxBricksPerBurst { get; init; } = 6;

    /// <summary>Максимум всплесков в одном эпизоде (1..32, по умолчанию 6).</summary>
    public int MaxBurstsPerEpisode { get; init; } = 6;

    /// <summary>Кулдаун нового эпизода после запуска (0..3600 с, по умолчанию 45).</summary>
    public int EpisodeCooldownSeconds { get; init; } = 45;

    /// <summary>Кулдаун повторного всплеска при панике (1..3600 с, по умолчанию 12).</summary>
    public int PanicBurstCooldownSeconds { get; init; } = 12;

    /// <summary>Порог стадии <see cref="FearLevel.Uneasy"/> (1..96, по умолчанию 20).</summary>
    public double UneasyThreshold { get; init; } = 20.0;

    /// <summary>Порог стадии <see cref="FearLevel.Scared"/> (по умолчанию 45).</summary>
    public double ScaredThreshold { get; init; } = 45.0;

    /// <summary>Порог стадии <see cref="FearLevel.Terrified"/> (по умолчанию 70).</summary>
    public double TerrifiedThreshold { get; init; } = 70.0;

    /// <summary>Порог стадии <see cref="FearLevel.Panic"/> (по умолчанию 90).</summary>
    public double PanicThreshold { get; init; } = 90.0;

    /// <summary>Базовый спад страха в обычной зоне, единиц/с (0..50, по умолчанию 1.0).</summary>
    public double DecayPerSecond { get; init; } = 1.0;

    /// <summary>Спад страха в безопасной зоне, единиц/с (0..100, по умолчанию 14.0).</summary>
    public double SafeZoneDecayPerSecond { get; init; } = 14.0;

    /// <summary>Множитель роста страха в мягком режиме, промилле (100..900, по умолчанию 500).</summary>
    public int SoftGainPermille { get; init; } = 500;

    /// <summary>Множитель спада в мягком режиме, промилле (1000..2000, по умолчанию 1250).</summary>
    public int SoftDecayPermille { get; init; } = 1250;

    /// <summary>Множитель роста страха под успокоительным, промилле (100..1000, по умолчанию 500).</summary>
    public int SedativeGainPermille { get; init; } = 500;

    /// <summary>Эффективный множитель роста страха, промилле.</summary>
    public int EffectiveGainPermille => Intensity switch
    {
        HorrorIntensity.Off => 0,
        HorrorIntensity.Soft => Math.Clamp(SoftGainPermille, 100, 900),
        _ => 1000,
    };

    /// <summary>Эффективный множитель спада страха, промилле.</summary>
    public int EffectiveDecayPermille => Intensity switch
    {
        HorrorIntensity.Off => 0,
        HorrorIntensity.Soft => Math.Clamp(SoftDecayPermille, 1000, 2000),
        _ => 1000,
    };

    /// <summary>Эффективный лимит активных кирпичей (мягкий режим ограничивает 8).</summary>
    public int EffectiveActiveBrickLimit
    {
        get
        {
            int limit = Math.Clamp(MaxActiveBricks, 0, MaxActiveBricksLimit);
            return Intensity == HorrorIntensity.Soft ? Math.Min(limit, 8) : limit;
        }
    }

    /// <summary>Эффективный лимит всплесков в эпизоде (мягкий режим ограничивает 2).</summary>
    public int EffectiveBurstsPerEpisode
    {
        get
        {
            int limit = Math.Clamp(MaxBurstsPerEpisode, 1, MaxBurstsPerEpisodeLimit);
            return Intensity == HorrorIntensity.Soft ? Math.Min(limit, 2) : limit;
        }
    }

    /// <summary>Возвращает нормализованную копию настроек с безопасными значениями.</summary>
    public FearBrickSettings Normalize()
    {
        HorrorIntensity intensity = Enum.IsDefined(typeof(HorrorIntensity), Intensity)
            ? Intensity
            : HorrorIntensity.Full;

        double uneasy = Finite(UneasyThreshold, 20.0, 1.0, 96.0);
        double scared = Finite(ScaredThreshold, 45.0, uneasy + 1.0, 97.0);
        double terrified = Finite(TerrifiedThreshold, 70.0, scared + 1.0, 98.0);
        double panic = Finite(PanicThreshold, 90.0, terrified + 1.0, 99.0);

        return new FearBrickSettings
        {
            Intensity = intensity,
            MaxActiveBricks = Math.Clamp(MaxActiveBricks, 0, MaxActiveBricksLimit),
            MaxBricksPerBurst = Math.Clamp(MaxBricksPerBurst, 1, MaxBricksPerBurstLimit),
            MaxBurstsPerEpisode = Math.Clamp(MaxBurstsPerEpisode, 1, MaxBurstsPerEpisodeLimit),
            EpisodeCooldownSeconds = Math.Clamp(EpisodeCooldownSeconds, 0, MaxCooldownSeconds),
            PanicBurstCooldownSeconds = Math.Clamp(PanicBurstCooldownSeconds, 1, MaxCooldownSeconds),
            UneasyThreshold = uneasy,
            ScaredThreshold = scared,
            TerrifiedThreshold = terrified,
            PanicThreshold = panic,
            DecayPerSecond = Finite(DecayPerSecond, 1.0, 0.0, 50.0),
            SafeZoneDecayPerSecond = Finite(SafeZoneDecayPerSecond, 14.0, 0.0, 100.0),
            SoftGainPermille = Math.Clamp(SoftGainPermille, 100, 900),
            SoftDecayPermille = Math.Clamp(SoftDecayPermille, 1000, 2000),
            SedativeGainPermille = Math.Clamp(SedativeGainPermille, 100, 1000),
        };
    }

    /// <summary>Синоним <see cref="Normalize"/>: возвращает нормализованную копию настроек.</summary>
    public FearBrickSettings Clamped() => Normalize();

    private static double Finite(double value, double fallback, double min, double max)
    {
        double safe = double.IsFinite(value) ? value : fallback;
        return Math.Clamp(safe, min, max);
    }
}
