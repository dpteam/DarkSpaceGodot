using System;
using DarkSpace.Core.CosmicEvents;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Общий набор данных для тестов случайных космических событий: мировые сиды, адреса,
/// плотные настройки и ручное построение экземпляров по каталогу.
/// </summary>
internal static class CosmicEventTestKit
{
    /// <summary>Мировой сид тестов.</summary>
    public const ulong WorldSeed = 0x0C05E7UL;

    /// <summary>Адрес системы по умолчанию: скопление 0, группа 0, галактика 1, сектор 2, система 7.</summary>
    public static CosmicEventAddress DefaultAddress => CosmicEventAddress.System(0, 0, 1, 2, 7, "KX-7");

    /// <summary>Адрес тела по умолчанию в системе <see cref="DefaultAddress"/>.</summary>
    public static CosmicEventAddress DefaultBodyAddress => CosmicEventAddress.Body(0, 0, 1, 2, 7, 3, "KX-7", "KX-7 III");

    /// <summary>Регион по умолчанию вокруг системы <see cref="DefaultAddress"/>.</summary>
    public static CosmicEventRegion DefaultRegion => CosmicEventRegion.System(0, 0, 1, 2, 7, 100.0);

    /// <summary>Другой регион (другая система) для проверки зависимости локальных событий.</summary>
    public static CosmicEventRegion OtherRegion => CosmicEventRegion.System(0, 0, 1, 3, 8, 100.0);

    /// <summary>Плотные настройки: событие в каждом бакете.</summary>
    public static CosmicEventPlanConfig Dense => new()
    {
        BucketSeconds = 600L,
        WindowSeconds = 7_200L,
        GlobalChancePermille = 1000,
        LocalChancePermille = 1000,
        MaxEventsPerPlan = 256,
        SkyRangeLy = 2_000.0,
        InstrumentRangeLy = 50_000.0,
    };

    /// <summary>Строит экземпляр события по идентификатору каталога с детерминированными временами.</summary>
    /// <param name="typeId">Идентификатор типа.</param>
    /// <param name="address">Адрес события; по умолчанию система тестов.</param>
    /// <param name="start">Секунда начала.</param>
    /// <param name="duration">Длительность.</param>
    /// <param name="seed">Сид экземпляра.</param>
    /// <param name="energy">Энергия 0..1.</param>
    public static CosmicEventInstance Event(
        string typeId,
        CosmicEventAddress? address = null,
        long start = 1_000L,
        long duration = 600L,
        ulong seed = 0x1234UL,
        double energy = 0.7)
    {
        CosmicEventDefinition definition = CosmicEventCatalog.ById(typeId)
            ?? throw new ArgumentException($"Нет типа события {typeId}.", nameof(typeId));
        long peakOffset = (long)Math.Round(duration * definition.PeakFraction, MidpointRounding.AwayFromZero);
        peakOffset = Math.Clamp(peakOffset, 1L, duration - 1L);
        return new CosmicEventInstance
        {
            Id = seed,
            TypeId = definition.Id,
            Kind = definition.Kind,
            Category = definition.Category,
            Rarity = definition.Rarity,
            Scale = definition.Scale,
            Cause = definition.Cause,
            Address = address ?? DefaultAddress,
            StartSecond = start,
            PeakSecond = start + peakOffset,
            EndSecond = start + duration,
            EnergyMagnitude = energy,
            Observability = definition.Observability,
            Consequences = definition.Consequences,
            DangerLevel = definition.DangerLevel,
            Seed = seed,
            Title = definition.Title,
            ScannerCode = definition.ScannerCode,
            ScannerLine = definition.ScannerLine,
            JournalText = definition.JournalText,
            HintText = definition.HintText,
        };
    }
}
