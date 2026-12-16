using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.SkyEvents;

/// <summary>
/// Каталог типов событий в небе планеты (Phase 0): метеоры, корабли, спутники/станции, сияния,
/// бури, приливы, затмения, вспышки, обломки и спускаемые капсулы.
/// </summary>
/// <remarks>
/// <para>
/// Каталог — единственный источник весов, окон, высот и текстов. Планировщик
/// <see cref="SkyEventPlanner"/> использует только совместимые с контекстом планеты типы,
/// поэтому события по биомам и условиям (ночь, атмосфера, станция, пояс астероидов, жидкость)
/// различаются детерминированно.
/// </para>
/// <para>
/// Порядок списка стабилен и входит в производный сид через веса (порядок обхода при взвешенном
/// выборе), поэтому вставлять новые типы в середину можно только с увеличением
/// <see cref="SkyEventSeeds.ContentVersion"/>.
/// </para>
/// </remarks>
public static class SkyEventCatalog
{
    /// <summary>Маска типа планеты для события.</summary>
    /// <param name="type">Тип планеты из ядра.</param>
    public static SkyBiomeMask BiomeOf(PlanetType type) => type switch
    {
        PlanetType.Rocky => SkyBiomeMask.Rocky,
        PlanetType.GasGiant => SkyBiomeMask.GasGiant,
        PlanetType.Ice => SkyBiomeMask.Ice,
        PlanetType.Oceanic => SkyBiomeMask.Oceanic,
        PlanetType.Volcanic => SkyBiomeMask.Volcanic,
        PlanetType.Toxic => SkyBiomeMask.Toxic,
        PlanetType.Radioactive => SkyBiomeMask.Radioactive,
        PlanetType.Desert => SkyBiomeMask.Desert,
        PlanetType.Jungle => SkyBiomeMask.Jungle,
        PlanetType.Exotic => SkyBiomeMask.Exotic,
        _ => SkyBiomeMask.Rocky,
    };

    /// <summary>
    /// Есть ли у типа планеты заметная атмосфера (каменистые миры считаются почти безвоздушными).
    /// Подсказка для условий и представления; состав атмосферы — отдельное ядро.
    /// </summary>
    /// <param name="type">Тип планеты из ядра.</param>
    public static bool HasAtmosphere(PlanetType type) => type != PlanetType.Rocky;

    /// <summary>Все типы событий в стабильном порядке.</summary>
    public static IReadOnlyList<SkyEventDefinition> All { get; } = ValidateAll(new SkyEventDefinition[]
    {
        new()
        {
            Id = "meteor-shower",
            Kind = SkyEventKind.MeteorShower,
            Title = "Метеорный поток",
            Category = SkyEventCategory.Meteor,
            Rarity = SkyEventRarity.Uncommon,
            Weight = 24,
            MinDuration = 10.0,
            MaxDuration = 26.0,
            MinAltitudeDeg = 25.0,
            MaxAltitudeDeg = 72.0,
            Brightness = 0.85f,
            AngularSpeedDegPerSec = 46.0,
            AngularSizeDeg = 1.4,
            Consequence = SkyConsequenceKind.VisualOnly,
            DangerLevel = 0,
            ScannerCode = "МЕТ",
            ScannerLine = "Метеорный поток: серия ярких штрихов в небе.",
            JournalText = "Звёздопад над площадкой: камни сгорают, не долетая до грунта.",
            HintText = "Загадайте желание. По данным сканера, это бесплатно.",
        },
        new()
        {
            Id = "bolide",
            Kind = SkyEventKind.Bolide,
            Title = "Болид",
            Category = SkyEventCategory.Meteor,
            Rarity = SkyEventRarity.Rare,
            Weight = 7,
            RequiresAtmosphere = true,
            MinDuration = 4.0,
            MaxDuration = 8.0,
            MinAltitudeDeg = 12.0,
            MaxAltitudeDeg = 48.0,
            Brightness = 1.0f,
            AngularSpeedDegPerSec = 26.0,
            AngularSizeDeg = 2.6,
            Consequence = SkyConsequenceKind.Danger,
            DangerLevel = 1,
            ScannerCode = "БОЛ",
            ScannerLine = "Болид: ударная волна дойдёт через несколько секунд.",
            JournalText = "Одиночный болид: небо вспыхнуло, грунт вздрогнул.",
            HintText = "Держитесь дальше от скал и не стойте под наклонным склоном.",
        },
        new()
        {
            Id = "asteroid-pass",
            Kind = SkyEventKind.AsteroidPass,
            Title = "Пролетающий астероид",
            Category = SkyEventCategory.Celestial,
            Rarity = SkyEventRarity.Rare,
            Weight = 8,
            RequiresAsteroidBelt = true,
            MinDuration = 22.0,
            MaxDuration = 48.0,
            MinAltitudeDeg = 15.0,
            MaxAltitudeDeg = 58.0,
            Brightness = 0.5f,
            AngularSpeedDegPerSec = 2.2,
            AngularSizeDeg = 0.9,
            Consequence = SkyConsequenceKind.Find,
            DangerLevel = 1,
            ScannerCode = "АСТ",
            ScannerLine = "Астероид из пояса: траектория проходит выше горизонта.",
            JournalText = "Обломок пояса прошёл над участком; на грунт могли лечь осколки.",
            HintText = "Осколки иногда падают в стороне движения — стоит осмотреть грунт.",
        },
        new()
        {
            Id = "ship-trade",
            Kind = SkyEventKind.ShipTrade,
            Title = "Торговый корабль",
            Category = SkyEventCategory.Artificial,
            Rarity = SkyEventRarity.Common,
            Weight = 22,
            MinDuration = 26.0,
            MaxDuration = 60.0,
            MinAltitudeDeg = 8.0,
            MaxAltitudeDeg = 36.0,
            Brightness = 0.7f,
            AngularSpeedDegPerSec = 3.6,
            AngularSizeDeg = 0.8,
            Consequence = SkyConsequenceKind.Help,
            DangerLevel = 0,
            ScannerCode = "ТРГ",
            ScannerLine = "Транспорт торговца: идёт по расписанию, вас не заметил.",
            JournalText = "Торговый борт прошёл над участком, в эфире — сводка цен.",
            HintText = "Иногда сбрасывает лишний груз, если попросить вежливо и вовремя.",
            ShipRole = SkyEventShipRole.Trade,
        },
        new()
        {
            Id = "ship-patrol",
            Kind = SkyEventKind.ShipPatrol,
            Title = "Патрульный корабль",
            Category = SkyEventCategory.Artificial,
            Rarity = SkyEventRarity.Common,
            Weight = 16,
            MinDuration = 24.0,
            MaxDuration = 56.0,
            MinAltitudeDeg = 10.0,
            MaxAltitudeDeg = 40.0,
            Brightness = 0.72f,
            AngularSpeedDegPerSec = 4.2,
            AngularSizeDeg = 0.8,
            Consequence = SkyConsequenceKind.VisualOnly,
            DangerLevel = 0,
            ScannerCode = "ПТР",
            ScannerLine = "Патруль: сканирует участок, огонь не открывает.",
            JournalText = "Патрульный борт обошёл участок и ушёл к орбите.",
            HintText = "Не запускайте оружие в небо: патруль считает это заявкой.",
            ShipRole = SkyEventShipRole.Patrol,
        },
        new()
        {
            Id = "ship-pirate",
            Kind = SkyEventKind.ShipPirate,
            Title = "Пиратский корабль",
            Category = SkyEventCategory.Artificial,
            Rarity = SkyEventRarity.Uncommon,
            Weight = 10,
            MinDuration = 20.0,
            MaxDuration = 46.0,
            MinAltitudeDeg = 6.0,
            MaxAltitudeDeg = 30.0,
            Brightness = 0.66f,
            AngularSpeedDegPerSec = 5.4,
            AngularSizeDeg = 0.9,
            Consequence = SkyConsequenceKind.Danger,
            DangerLevel = 2,
            ScannerCode = "ПИР",
            ScannerLine = "Пиратский борт: заходит на вашу частоту и на ваш склад.",
            JournalText = "Пираты прошли низко над участком, явно присматриваясь.",
            HintText = "Уходите к кораблю: на открытом грунте вы — лёгкая цель.",
            ShipRole = SkyEventShipRole.Pirate,
        },
        new()
        {
            Id = "ship-cult",
            Kind = SkyEventKind.ShipCult,
            Title = "Корабль «Сектантов»",
            Category = SkyEventCategory.Artificial,
            Rarity = SkyEventRarity.Rare,
            Weight = 5,
            MinDuration = 30.0,
            MaxDuration = 70.0,
            MinAltitudeDeg = 8.0,
            MaxAltitudeDeg = 34.0,
            Brightness = 0.6f,
            AngularSpeedDegPerSec = 2.4,
            AngularSizeDeg = 1.0,
            Consequence = SkyConsequenceKind.Noise,
            DangerLevel = 1,
            ScannerCode = "СКТ",
            ScannerLine = "Борт «Сектантов»: транслирует проповедь на всех частотах.",
            JournalText = "«Сектанты» прошли над участком, обещая спасение за скромную плату.",
            HintText = "Не отвечайте на проповедь: они считают ответ согласием.",
            ShipRole = SkyEventShipRole.Cult,
        },
        new()
        {
            Id = "satellite-pass",
            Kind = SkyEventKind.SatellitePass,
            Title = "Спутник над головой",
            Category = SkyEventCategory.Artificial,
            Rarity = SkyEventRarity.Uncommon,
            Weight = 12,
            MinDuration = 34.0,
            MaxDuration = 80.0,
            MinAltitudeDeg = 30.0,
            MaxAltitudeDeg = 78.0,
            Brightness = 0.8f,
            AngularSpeedDegPerSec = 1.6,
            AngularSizeDeg = 0.4,
            Consequence = SkyConsequenceKind.VisualOnly,
            DangerLevel = 0,
            ScannerCode = "СПТ",
            ScannerLine = "Спутник: ровная точка идёт по низкой орбите.",
            JournalText = "Спутник прошёл в зените, передавая что-то в сторону станции.",
            HintText = "Иногда ретранслирует сигнал — проверьте журнал сканера.",
        },
        new()
        {
            Id = "station-pass",
            Kind = SkyEventKind.StationPass,
            Title = "Станция над горизонтом",
            Category = SkyEventCategory.Artificial,
            Rarity = SkyEventRarity.Uncommon,
            Weight = 8,
            RequiresStation = true,
            MinDuration = 45.0,
            MaxDuration = 96.0,
            MinAltitudeDeg = 5.0,
            MaxAltitudeDeg = 32.0,
            Brightness = 0.9f,
            AngularSpeedDegPerSec = 1.1,
            AngularSizeDeg = 1.2,
            Consequence = SkyConsequenceKind.VisualOnly,
            DangerLevel = 0,
            ScannerCode = "СТН",
            ScannerLine = "Станция системы видна над горизонтом — док открыт.",
            JournalText = "Станция поднялась над горизонтом и ушла к терминатору.",
            HintText = "Хороший ориентир для возвращения в орбитальную полосу.",
        },
        new()
        {
            Id = "aurora",
            Kind = SkyEventKind.Aurora,
            Title = "Северное сияние",
            Category = SkyEventCategory.Atmospheric,
            Rarity = SkyEventRarity.Uncommon,
            Weight = 12,
            Biomes = SkyBiomeMask.Ice | SkyBiomeMask.Rocky | SkyBiomeMask.Oceanic
                | SkyBiomeMask.Jungle | SkyBiomeMask.Exotic,
            Sites = SkyEventSite.Ground,
            RequiresNight = true,
            RequiresAtmosphere = true,
            MinDuration = 50.0,
            MaxDuration = 108.0,
            MinAltitudeDeg = 28.0,
            MaxAltitudeDeg = 76.0,
            Brightness = 0.75f,
            AngularSpeedDegPerSec = 0.35,
            AngularSizeDeg = 14.0,
            Consequence = SkyConsequenceKind.VisualOnly,
            DangerLevel = 0,
            ScannerCode = "СИЯ",
            ScannerLine = "Сияние: плазменные полосы над магнитным полюсом.",
            JournalText = "Небо светилось зелёным и фиолетовым — магнитное поле работает.",
            HintText = "Смотрите выше горизонта: полосы медленно смещаются к зениту.",
        },
        new()
        {
            Id = "dust-storm",
            Kind = SkyEventKind.DustStorm,
            Title = "Пылевая буря",
            Category = SkyEventCategory.Atmospheric,
            Rarity = SkyEventRarity.Common,
            Weight = 12,
            Biomes = SkyBiomeMask.Desert | SkyBiomeMask.Rocky | SkyBiomeMask.Volcanic,
            Sites = SkyEventSite.Ground,
            RequiresAtmosphere = true,
            MinDuration = 46.0,
            MaxDuration = 104.0,
            MinAltitudeDeg = 4.0,
            MaxAltitudeDeg = 18.0,
            Brightness = 0.32f,
            AngularSpeedDegPerSec = 7.0,
            AngularSizeDeg = 30.0,
            Consequence = SkyConsequenceKind.Danger,
            DangerLevel = 1,
            ScannerCode = "ПЫЛ",
            ScannerLine = "Пылевая стена: видимость падает, фильтры забиваются.",
            JournalText = "Стена пыли накрыла участок: горизонт исчез на несколько минут.",
            HintText = "Переждите в корабле или держитесь ближе к площадке.",
        },
        new()
        {
            Id = "acid-storm",
            Kind = SkyEventKind.AcidStorm,
            Title = "Кислотная буря",
            Category = SkyEventCategory.Atmospheric,
            Rarity = SkyEventRarity.Uncommon,
            Weight = 9,
            Biomes = SkyBiomeMask.Toxic | SkyBiomeMask.Radioactive,
            Sites = SkyEventSite.Ground,
            RequiresAtmosphere = true,
            MinDuration = 40.0,
            MaxDuration = 92.0,
            MinAltitudeDeg = 6.0,
            MaxAltitudeDeg = 24.0,
            Brightness = 0.4f,
            AngularSpeedDegPerSec = 6.0,
            AngularSizeDeg = 26.0,
            Consequence = SkyConsequenceKind.Radiation,
            DangerLevel = 2,
            ScannerCode = "КИС",
            ScannerLine = "Кислотная буря: коррозия и фон одновременно.",
            JournalText = "Кислотный фронт прошёл над участком; фильтры и костюм пострадали.",
            HintText = "В корабль: скафандр не рассчитан на такой дождь.",
        },
        new()
        {
            Id = "tide-surge",
            Kind = SkyEventKind.TideSurge,
            Title = "Прилив",
            Category = SkyEventCategory.Atmospheric,
            Rarity = SkyEventRarity.Uncommon,
            Weight = 8,
            Biomes = SkyBiomeMask.Oceanic | SkyBiomeMask.Jungle | SkyBiomeMask.Ice | SkyBiomeMask.Toxic,
            Sites = SkyEventSite.Ground,
            RequiresSurfaceLiquid = true,
            MinDuration = 44.0,
            MaxDuration = 100.0,
            MinAltitudeDeg = 1.0,
            MaxAltitudeDeg = 6.0,
            Brightness = 0.55f,
            AngularSpeedDegPerSec = 0.4,
            AngularSizeDeg = 40.0,
            Consequence = SkyConsequenceKind.Danger,
            DangerLevel = 1,
            ScannerCode = "ПРЛ",
            ScannerLine = "Прилив: уровень жидкости поднимается к берегу.",
            JournalText = "Прилив пришёл по расписанию спутников и поднял воду у площадки.",
            HintText = "Не отходите далеко от корабля: берег может отрезать путь.",
        },
        new()
        {
            Id = "eclipse",
            Kind = SkyEventKind.Eclipse,
            Title = "Затмение",
            Category = SkyEventCategory.Celestial,
            Rarity = SkyEventRarity.Rare,
            Weight = 4,
            MinDuration = 32.0,
            MaxDuration = 84.0,
            MinAltitudeDeg = 26.0,
            MaxAltitudeDeg = 74.0,
            Brightness = 0.7f,
            AngularSpeedDegPerSec = 0.12,
            AngularSizeDeg = 6.0,
            Consequence = SkyConsequenceKind.VisualOnly,
            DangerLevel = 0,
            ScannerCode = "ЗАТ",
            ScannerLine = "Затмение: диск света закрывает тело-компаньон.",
            JournalText = "Свет померк: компаньон прошёл между площадкой и звездой.",
            HintText = "Свет уйдёт на минуту; включите фонарь заранее.",
        },
        new()
        {
            Id = "solar-flare",
            Kind = SkyEventKind.SolarFlare,
            Title = "Солнечная вспышка",
            Category = SkyEventCategory.Celestial,
            Rarity = SkyEventRarity.Rare,
            Weight = 5,
            MinDuration = 22.0,
            MaxDuration = 62.0,
            MinAltitudeDeg = 18.0,
            MaxAltitudeDeg = 70.0,
            Brightness = 0.95f,
            AngularSpeedDegPerSec = 0.0,
            AngularSizeDeg = 8.0,
            Consequence = SkyConsequenceKind.Radiation,
            DangerLevel = 2,
            ScannerCode = "ВСП",
            ScannerLine = "Вспышка звезды: радиационный фон растёт.",
            JournalText = "Звезда выбросила вспышку; дозиметр предупредил о фоне.",
            HintText = "Держитесь в тени скалы или вернитесь в корабль до спада фона.",
        },
        new()
        {
            Id = "debris-fall",
            Kind = SkyEventKind.DebrisFall,
            Title = "Падающие обломки",
            Category = SkyEventCategory.Debris,
            Rarity = SkyEventRarity.Uncommon,
            Weight = 10,
            Sites = SkyEventSite.Ground | SkyEventSite.Orbit,
            RequiresAtmosphere = true,
            MinDuration = 14.0,
            MaxDuration = 34.0,
            MinAltitudeDeg = 20.0,
            MaxAltitudeDeg = 64.0,
            Brightness = 0.8f,
            AngularSpeedDegPerSec = 22.0,
            AngularSizeDeg = 1.6,
            Consequence = SkyConsequenceKind.Find,
            DangerLevel = 1,
            ScannerCode = "ОБЛ",
            ScannerLine = "Обломки: несколько фрагментов тянут дымные следы.",
            JournalText = "С неба сыпались обломки; часть упала в стороне от площадки.",
            HintText = "Ищите воронку по дымному следу — там бывает металл.",
        },
        new()
        {
            Id = "descent-capsule",
            Kind = SkyEventKind.DescentCapsule,
            Title = "Спускаемая капсула",
            Category = SkyEventCategory.Artificial,
            Rarity = SkyEventRarity.Exceptional,
            Weight = 6,
            Sites = SkyEventSite.Ground | SkyEventSite.Orbit,
            RequiresAtmosphere = true,
            MinDuration = 22.0,
            MaxDuration = 52.0,
            MinAltitudeDeg = 12.0,
            MaxAltitudeDeg = 42.0,
            Brightness = 0.85f,
            AngularSpeedDegPerSec = 5.5,
            AngularSizeDeg = 1.1,
            Consequence = SkyConsequenceKind.Help,
            DangerLevel = 0,
            ScannerCode = "КПС",
            ScannerLine = "Капсула: управляемый спуск с тормозным импульсом.",
            JournalText = "Капсула села в стороне; маяк включился через минуту.",
            HintText = "На маяк стоит сходить: в капсулах бывают припасы и данные.",
        },
    });

    private static readonly Dictionary<string, SkyEventDefinition> ByIdLookup = BuildLookup();

    /// <summary>Возвращает описание по идентификатору или <see langword="null"/>.</summary>
    /// <param name="id">Идентификатор типа события.</param>
    public static SkyEventDefinition? ById(string? id)
        => !string.IsNullOrEmpty(id) && ByIdLookup.TryGetValue(id, out SkyEventDefinition? definition)
            ? definition
            : null;

    /// <summary>Суммарный вес всех типов каталога.</summary>
    public static int TotalWeight
    {
        get
        {
            int total = 0;
            for (int i = 0; i < All.Count; i++)
            {
                total += All[i].Weight;
            }

            return total;
        }
    }

    private static Dictionary<string, SkyEventDefinition> BuildLookup()
    {
        var lookup = new Dictionary<string, SkyEventDefinition>(All.Count, StringComparer.Ordinal);
        for (int i = 0; i < All.Count; i++)
        {
            SkyEventDefinition definition = All[i];
            if (lookup.ContainsKey(definition.Id))
            {
                throw new InvalidOperationException($"Дублирующийся идентификатор события неба: {definition.Id}.");
            }

            lookup.Add(definition.Id, definition);
        }

        return lookup;
    }

    private static IReadOnlyList<SkyEventDefinition> ValidateAll(SkyEventDefinition[] definitions)
    {
        if (definitions.Length == 0)
        {
            throw new InvalidOperationException("Каталог событий неба не может быть пустым.");
        }

        var ids = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < definitions.Length; i++)
        {
            definitions[i].Validate();
            if (!ids.Add(definitions[i].Id))
            {
                throw new InvalidOperationException(
                    $"Идентификатор события неба встречается в каталоге дважды: {definitions[i].Id}.");
            }
        }

        return definitions;
    }
}