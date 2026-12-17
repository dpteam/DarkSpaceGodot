using System;

namespace DarkSpace.Core.CosmicEvents;

/// <summary>
/// Настройки планировщика космических событий: сетка времени, вероятности, бюджеты и радиусы
/// наблюдаемости.
/// </summary>
/// <remarks>
/// Расписание строится по глобальной сетке бакетов: бакет <c>k</c> покрывает
/// <c>[k·BucketSeconds; (k+1)·BucketSeconds)</c>. На каждый бакет независимо бросаются глобальное
/// событие (в любом месте вселенной) и локальное (рядом с регионом игрока). Поэтому одно и то же
/// событие появляется независимо от того, в каком окне его запросили.
/// </remarks>
public sealed record CosmicEventPlanConfig
{
    /// <summary>Длительность бакета по умолчанию, игровые секунды (1 час).</summary>
    public const long DefaultBucketSeconds = 3_600L;

    /// <summary>Минимальная длительность бакета, секунды.</summary>
    public const long MinBucketSeconds = 60L;

    /// <summary>Максимальная длительность бакета, секунды (1 сутки).</summary>
    public const long MaxBucketSeconds = 86_400L;

    /// <summary>Окно планирования по умолчанию, игровые секунды (1 сутки).</summary>
    public const long DefaultWindowSeconds = 86_400L;

    /// <summary>Максимальное окно планирования, игровые секунды (30 суток).</summary>
    public const long MaxWindowSeconds = 30L * 86_400L;

    /// <summary>Глобальный шанс события в бакете по умолчанию, промилле (6 %).</summary>
    public const int DefaultGlobalChancePermille = 60;

    /// <summary>Локальный шанс события в бакете по умолчанию, промилле (4 %).</summary>
    public const int DefaultLocalChancePermille = 40;

    /// <summary>Бюджет событий в одном плане по умолчанию.</summary>
    public const int DefaultMaxEventsPerPlan = 64;

    /// <summary>Радиус наблюдаемости «в небе», световые годы.</summary>
    public const double DefaultSkyRangeLy = 2_000.0;

    /// <summary>Радиус наблюдаемости приборами, световые годы.</summary>
    public const double DefaultInstrumentRangeLy = 50_000.0;

    /// <summary>Длительность бакета, игровые секунды.</summary>
    public long BucketSeconds { get; init; } = DefaultBucketSeconds;

    /// <summary>Длительность окна планирования по умолчанию, игровые секунды.</summary>
    public long WindowSeconds { get; init; } = DefaultWindowSeconds;

    /// <summary>Глобальный шанс события в бакете, промилле 0..1000.</summary>
    public int GlobalChancePermille { get; init; } = DefaultGlobalChancePermille;

    /// <summary>Локальный шанс события рядом с регионом игрока, промилле 0..1000.</summary>
    public int LocalChancePermille { get; init; } = DefaultLocalChancePermille;

    /// <summary>Максимум событий в одном плане (бюджет).</summary>
    public int MaxEventsPerPlan { get; init; } = DefaultMaxEventsPerPlan;

    /// <summary>Радиус, в котором событие видно в небе планеты, световые годы.</summary>
    public double SkyRangeLy { get; init; } = DefaultSkyRangeLy;

    /// <summary>Радиус, в котором событие фиксируется приборами, световые годы.</summary>
    public double InstrumentRangeLy { get; init; } = DefaultInstrumentRangeLy;

    /// <summary>Настройки по умолчанию: бакет 1 час, окно 1 сутки, 6 % / 4 %.</summary>
    public static CosmicEventPlanConfig Default { get; } = new();

    /// <summary>Проверяет инварианты настроек.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Если поля вне допустимых диапазонов.</exception>
    public void Validate()
    {
        if (BucketSeconds < MinBucketSeconds || BucketSeconds > MaxBucketSeconds)
        {
            throw new ArgumentOutOfRangeException(
                nameof(BucketSeconds),
                BucketSeconds,
                $"Длительность бакета должна быть {MinBucketSeconds}..{MaxBucketSeconds} с.");
        }

        if (WindowSeconds < BucketSeconds || WindowSeconds > MaxWindowSeconds)
        {
            throw new ArgumentOutOfRangeException(
                nameof(WindowSeconds),
                WindowSeconds,
                $"Окно должно быть не меньше бакета и не больше {MaxWindowSeconds} с.");
        }

        if (GlobalChancePermille is < 0 or > 1000)
        {
            throw new ArgumentOutOfRangeException(
                nameof(GlobalChancePermille),
                GlobalChancePermille,
                "Глобальный шанс задаётся в промилле 0..1000.");
        }

        if (LocalChancePermille is < 0 or > 1000)
        {
            throw new ArgumentOutOfRangeException(
                nameof(LocalChancePermille),
                LocalChancePermille,
                "Локальный шанс задаётся в промилле 0..1000.");
        }

        if (MaxEventsPerPlan is < 1 or > 1024)
        {
            throw new ArgumentOutOfRangeException(
                nameof(MaxEventsPerPlan),
                MaxEventsPerPlan,
                "Бюджет событий должен быть 1..1024.");
        }

        if (!double.IsFinite(SkyRangeLy) || SkyRangeLy < 0.0 || SkyRangeLy > 1_000_000_000.0)
        {
            throw new ArgumentOutOfRangeException(nameof(SkyRangeLy), SkyRangeLy, "Радиус неба вне диапазона.");
        }

        if (!double.IsFinite(InstrumentRangeLy) || InstrumentRangeLy < SkyRangeLy || InstrumentRangeLy > 1_000_000_000.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(InstrumentRangeLy),
                InstrumentRangeLy,
                "Радиус приборов должен быть не меньше радиуса неба.");
        }
    }

    /// <summary>Номер бакета, содержащего момент времени.</summary>
    /// <param name="timeSecond">Игровое время, секунды (≥ 0).</param>
    /// <exception cref="ArgumentOutOfRangeException">Если время отрицательно.</exception>
    public long BucketIndexAt(long timeSecond)
    {
        if (timeSecond < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(timeSecond), timeSecond, "Время не может быть отрицательным.");
        }

        return timeSecond / BucketSeconds;
    }

    /// <summary>Начало бакета с заданным номером, игровые секунды.</summary>
    /// <param name="bucketIndex">Номер бакета (≥ 0).</param>
    /// <exception cref="ArgumentOutOfRangeException">Если номер отрицателен.</exception>
    public long BucketStart(long bucketIndex)
    {
        if (bucketIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(bucketIndex), bucketIndex, "Номер бакета не может быть отрицательным.");
        }

        return bucketIndex * BucketSeconds;
    }
}
