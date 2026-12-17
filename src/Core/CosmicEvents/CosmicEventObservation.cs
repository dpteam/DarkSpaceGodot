using System;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.CosmicEvents;

/// <summary>
/// Наблюдение космического события: что видно с орбиты, в небе, приборами или известно только
/// по слухам, на какой дистанции и с какой задержкой света.
/// </summary>
/// <remarks>
/// Наблюдение — производная величина, которая не хранится в снимке мира. Дальние события
/// приходят с задержкой <see cref="LightDelaySeconds"/>: расстояние в световых годах переводится
/// в игровые секунды по скорости света. Это подсказка для новостей и журнала, а не физика полёта.
/// </remarks>
public sealed record CosmicEventObservation
{
    /// <summary>Секунд в одном световом годе (юлианский год).</summary>
    public const double LightSecondsPerLightYear = 31_557_600.0;

    /// <summary>Идентификатор события.</summary>
    public required ulong EventId { get; init; }

    /// <summary>Идентификатор типа события.</summary>
    public required string TypeId { get; init; }

    /// <summary>Название события.</summary>
    public required string Title { get; init; }

    /// <summary>Полный текст адреса для журнала/новостей.</summary>
    public required string AddressText { get; init; }

    /// <summary>Короткий код сканера.</summary>
    public required string ScannerCode { get; init; }

    /// <summary>Строка сканера.</summary>
    public required string ScannerLine { get; init; }

    /// <summary>Строка журнала.</summary>
    public required string JournalText { get; init; }

    /// <summary>Подсказка игроку.</summary>
    public required string HintText { get; init; }

    /// <summary>Видно с орбиты (та же система).</summary>
    public bool FromOrbit { get; init; }

    /// <summary>Видно в небе планеты.</summary>
    public bool FromSky { get; init; }

    /// <summary>Фиксируется приборами на дистанции.</summary>
    public bool FromInstruments { get; init; }

    /// <summary>Известно только по слухам/новостям.</summary>
    public bool FromRumors { get; init; }

    /// <summary>Дистанция от наблюдателя, световые годы.</summary>
    public double DistanceLy { get; init; }

    /// <summary>Задержка света до наблюдателя, игровые секунды.</summary>
    public long LightDelaySeconds { get; init; }

    /// <summary>Интенсивность события в момент наблюдения, 0..1.</summary>
    public double Intensity01 { get; init; }

    /// <summary>Уровень опасности 0..5.</summary>
    public int DangerLevel { get; init; }

    /// <summary>Момент начала события, игровые секунды.</summary>
    public long StartSecond { get; init; }

    /// <summary>Есть ли прямой канал наблюдения (орбита/небо/приборы).</summary>
    public bool IsDirect => FromOrbit || FromSky || FromInstruments;

    /// <summary>Есть ли хотя бы один канал наблюдения.</summary>
    public bool HasAnyChannel => IsDirect || FromRumors;

    /// <summary>Флаги доступных каналов.</summary>
    public CosmicEventObservability Channels
    {
        get
        {
            CosmicEventObservability channels = CosmicEventObservability.None;
            if (FromOrbit)
            {
                channels |= CosmicEventObservability.Orbit;
            }

            if (FromSky)
            {
                channels |= CosmicEventObservability.Sky;
            }

            if (FromInstruments)
            {
                channels |= CosmicEventObservability.Instruments;
            }

            if (FromRumors)
            {
                channels |= CosmicEventObservability.Rumors;
            }

            return channels;
        }
    }

    /// <summary>
    /// Строит наблюдение события из адреса наблюдателя.
    /// </summary>
    /// <param name="instance">Событие.</param>
    /// <param name="observer">Адрес наблюдателя.</param>
    /// <param name="timeSecond">Момент наблюдения, игровые секунды.</param>
    /// <param name="instrumentRangeLy">Радиус приборов, световые годы.</param>
    /// <param name="skyRangeLy">Радиус неба, световые годы.</param>
    /// <exception cref="ArgumentNullException">Если событие или наблюдатель равны <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если радиусы или время некорректны.</exception>
    public static CosmicEventObservation Build(
        CosmicEventInstance instance,
        CosmicEventAddress observer,
        long timeSecond,
        double instrumentRangeLy = CosmicEventPlanConfig.DefaultInstrumentRangeLy,
        double skyRangeLy = CosmicEventPlanConfig.DefaultSkyRangeLy)
    {
        ArgumentNullException.ThrowIfNull(instance);
        ArgumentNullException.ThrowIfNull(observer);
        if (!double.IsFinite(instrumentRangeLy) || instrumentRangeLy < 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(instrumentRangeLy), instrumentRangeLy, "Радиус приборов вне диапазона.");
        }

        if (!double.IsFinite(skyRangeLy) || skyRangeLy < 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(skyRangeLy), skyRangeLy, "Радиус неба вне диапазона.");
        }

        double distance = instance.Address.DistanceLyTo(observer);
        bool fromOrbit = (instance.Observability & CosmicEventObservability.Orbit) != 0
            && observer.SystemIndex >= 0
            && instance.Address.IsSameSystem(observer);
        bool fromSky = (instance.Observability & CosmicEventObservability.Sky) != 0
            && distance <= skyRangeLy;
        bool fromInstruments = (instance.Observability & CosmicEventObservability.Instruments) != 0
            && distance <= instrumentRangeLy;
        bool fromRumors = (instance.Observability & CosmicEventObservability.Rumors) != 0;
        return new CosmicEventObservation
        {
            EventId = instance.Id,
            TypeId = instance.TypeId,
            Title = instance.Title,
            AddressText = instance.Address.FormatFull(),
            ScannerCode = instance.ScannerCode,
            ScannerLine = instance.ScannerLine,
            JournalText = instance.JournalText,
            HintText = instance.HintText,
            FromOrbit = fromOrbit,
            FromSky = fromSky,
            FromInstruments = fromInstruments,
            FromRumors = fromRumors,
            DistanceLy = distance,
            LightDelaySeconds = ComputeLightDelaySeconds(distance),
            Intensity01 = instance.Intensity01(timeSecond),
            DangerLevel = instance.DangerLevel,
            StartSecond = instance.StartSecond,
        };
    }

    /// <summary>Переводит расстояние в световых годах в секунды задержки света.</summary>
    /// <param name="distanceLy">Расстояние, световые годы (≥ 0).</param>
    /// <exception cref="ArgumentOutOfRangeException">Если расстояние отрицательно или не конечно.</exception>
    public static long ComputeLightDelaySeconds(double distanceLy)
    {
        if (!double.IsFinite(distanceLy) || distanceLy < 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(distanceLy), distanceLy, "Расстояние должно быть конечным и неотрицательным.");
        }

        double seconds = Math.Round(distanceLy * LightSecondsPerLightYear, MidpointRounding.AwayFromZero);
        return seconds >= long.MaxValue ? long.MaxValue : (long)seconds;
    }
}
