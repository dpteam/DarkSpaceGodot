using System;
using System.Collections.Generic;

namespace DarkSpace.Core.CosmicEvents;

/// <summary>
/// Каталог типов случайных космических событий (Phase 0): слияния чёрных дыр, сверхновые,
/// гамма-всплески, столкновения, пульсарные сбои, блуждающие тела, катастрофы станций,
/// социальные потрясения, вспышки звёзд, аномалии, червоточины и «тишина».
/// </summary>
/// <remarks>
/// <para>
/// Каталог — единственный источник весов, длительностей, масштабов, наблюдаемости, последствий
/// и текстов. Планировщик <see cref="CosmicEventPlanner"/> использует только этот список, поэтому
/// частота и состав событий полностью детерминированы содержимым каталога и сидом мира.
/// </para>
/// <para>
/// Порядок списка стабилен и влияет на взвешенный выбор: вставлять новые типы в середину можно
/// только с увеличением <see cref="CosmicEventSeeds.ContentVersion"/>, иначе расписания изменятся.
/// </para>
/// </remarks>
public static class CosmicEventCatalog
{
    /// <summary>Все типы событий в стабильном порядке.</summary>
    public static IReadOnlyList<CosmicEventDefinition> All { get; } = ValidateAll(new CosmicEventDefinition[]
    {
        new()
        {
            Id = "black-hole-merger",
            Kind = CosmicEventKind.BlackHoleMerger,
            Title = "Слияние чёрных дыр",
            Category = CosmicEventCategory.BlackHole,
            Rarity = CosmicEventRarity.Legendary,
            Weight = 2,
            MinDurationSeconds = 600L,
            MaxDurationSeconds = 3_600L,
            PeakFraction = 0.75,
            MinEnergy = 0.85,
            MaxEnergy = 1.0,
            Scale = CosmicEventScale.Galaxy,
            AddressLevel = CosmicEventAddressLevel.System,
            Observability = CosmicEventObservability.Instruments | CosmicEventObservability.Rumors,
            Consequences = CosmicEventConsequenceKind.OrbitShift | CosmicEventConsequenceKind.MassChange
                | CosmicEventConsequenceKind.DangerZone,
            RequiredData = CosmicEventDataRequirement.BlackHole,
            Cause = CosmicEventCause.Merger,
            DangerLevel = 5,
            ScannerCode = "СЧД",
            ScannerLine = "Слияние чёрных дыр: гравитационные волны и перестройка орбит.",
            JournalText = "Две чёрные дыры слились; одна поглотила другую, орбиты соседних тел дрогнули.",
            HintText = "Держитесь дальше от эпицентра: приливные силы не прощают любопытства.",
        },
        new()
        {
            Id = "supernova",
            Kind = CosmicEventKind.Supernova,
            Title = "Сверхновая",
            Category = CosmicEventCategory.Stellar,
            Rarity = CosmicEventRarity.Epic,
            Weight = 4,
            MinDurationSeconds = 300L,
            MaxDurationSeconds = 1_800L,
            PeakFraction = 0.25,
            MinEnergy = 0.8,
            MaxEnergy = 1.0,
            Scale = CosmicEventScale.Sector,
            AddressLevel = CosmicEventAddressLevel.System,
            Observability = CosmicEventObservability.All,
            Consequences = CosmicEventConsequenceKind.MassChange | CosmicEventConsequenceKind.OrbitShift
                | CosmicEventConsequenceKind.DangerZone | CosmicEventConsequenceKind.PopulationChange
                | CosmicEventConsequenceKind.PriceShock,
            RequiredData = CosmicEventDataRequirement.Star | CosmicEventDataRequirement.Planet,
            Cause = CosmicEventCause.StellarCollapse,
            DangerLevel = 5,
            ScannerCode = "СВН",
            ScannerLine = "Сверхновая: ударная волна идёт по системе, фон растёт.",
            JournalText = "Массивная звезда коллапсировала; ударная волна выжигает окрестности.",
            HintText = "Уходите в противоположную сторону и не смотрите на вспышку без фильтра.",
        },
        new()
        {
            Id = "hypernova",
            Kind = CosmicEventKind.Hypernova,
            Title = "Гиперновая",
            Category = CosmicEventCategory.Stellar,
            Rarity = CosmicEventRarity.Legendary,
            Weight = 1,
            MinDurationSeconds = 600L,
            MaxDurationSeconds = 7_200L,
            PeakFraction = 0.2,
            MinEnergy = 0.9,
            MaxEnergy = 1.0,
            Scale = CosmicEventScale.Galaxy,
            AddressLevel = CosmicEventAddressLevel.System,
            Observability = CosmicEventObservability.Instruments | CosmicEventObservability.Sky
                | CosmicEventObservability.Rumors,
            Consequences = CosmicEventConsequenceKind.MassChange | CosmicEventConsequenceKind.OrbitShift
                | CosmicEventConsequenceKind.DangerZone | CosmicEventConsequenceKind.BoundaryChange
                | CosmicEventConsequenceKind.PriceShock,
            RequiredData = CosmicEventDataRequirement.Star,
            Cause = CosmicEventCause.StellarCollapse,
            DangerLevel = 5,
            ScannerCode = "ГНВ",
            ScannerLine = "Гиперновая: луч и ударная волна меняют карту сектора.",
            JournalText = "Гиперновая выбросила вещество и излучение; границы влияния переписываются.",
            HintText = "После вспышки здесь появятся новые остатки и новые опасности.",
        },
        new()
        {
            Id = "gamma-ray-burst",
            Kind = CosmicEventKind.GammaRayBurst,
            Title = "Гамма-всплеск",
            Category = CosmicEventCategory.GammaRay,
            Rarity = CosmicEventRarity.Epic,
            Weight = 3,
            MinDurationSeconds = 60L,
            MaxDurationSeconds = 600L,
            PeakFraction = 0.15,
            MinEnergy = 0.85,
            MaxEnergy = 1.0,
            Scale = CosmicEventScale.Galaxy,
            AddressLevel = CosmicEventAddressLevel.System,
            Observability = CosmicEventObservability.All,
            Consequences = CosmicEventConsequenceKind.Radiation | CosmicEventConsequenceKind.PopulationChange
                | CosmicEventConsequenceKind.SignalLoss | CosmicEventConsequenceKind.DangerZone,
            RequiredData = CosmicEventDataRequirement.Star | CosmicEventDataRequirement.Pulsar,
            Cause = CosmicEventCause.StellarCollapse,
            DangerLevel = 5,
            ScannerCode = "ГВС",
            ScannerLine = "Гамма-всплеск: узкий луч, приборы зашкаливают.",
            JournalText = "Гамма-луч прошёл через регион; связь пропала, дозиметры закричали.",
            HintText = "Не входите в луч: экранирование не рассчитано на такой поток.",
        },
        new()
        {
            Id = "star-collision",
            Kind = CosmicEventKind.StarCollision,
            Title = "Столкновение звёзд",
            Category = CosmicEventCategory.Collision,
            Rarity = CosmicEventRarity.Epic,
            Weight = 2,
            MinDurationSeconds = 300L,
            MaxDurationSeconds = 3_600L,
            PeakFraction = 0.3,
            MinEnergy = 0.75,
            MaxEnergy = 0.95,
            Scale = CosmicEventScale.Galaxy,
            AddressLevel = CosmicEventAddressLevel.System,
            Observability = CosmicEventObservability.Instruments | CosmicEventObservability.Sky
                | CosmicEventObservability.Rumors,
            Consequences = CosmicEventConsequenceKind.MassChange | CosmicEventConsequenceKind.OrbitShift
                | CosmicEventConsequenceKind.DangerZone,
            RequiredData = CosmicEventDataRequirement.Star,
            Cause = CosmicEventCause.Tidal,
            DangerLevel = 4,
            ScannerCode = "СТЗ",
            ScannerLine = "Столкновение звёзд: двойная вспышка и общий остаток.",
            JournalText = "Две звезды столкнулись и слились в раскалённый остаток.",
            HintText = "Орбиты вокруг такого остатка нестабильны — не стройте там планы.",
        },
        new()
        {
            Id = "planet-collision",
            Kind = CosmicEventKind.PlanetCollision,
            Title = "Столкновение планет",
            Category = CosmicEventCategory.Collision,
            Rarity = CosmicEventRarity.Rare,
            Weight = 6,
            MinDurationSeconds = 120L,
            MaxDurationSeconds = 1_200L,
            PeakFraction = 0.25,
            MinEnergy = 0.4,
            MaxEnergy = 0.8,
            Scale = CosmicEventScale.Sector,
            AddressLevel = CosmicEventAddressLevel.Body,
            Observability = CosmicEventObservability.Orbit | CosmicEventObservability.Sky
                | CosmicEventObservability.Instruments,
            Consequences = CosmicEventConsequenceKind.OrbitShift | CosmicEventConsequenceKind.Loot
                | CosmicEventConsequenceKind.DangerZone | CosmicEventConsequenceKind.PopulationChange,
            RequiredData = CosmicEventDataRequirement.Planet,
            Cause = CosmicEventCause.Tidal,
            DangerLevel = 3,
            ScannerCode = "СПЛ",
            ScannerLine = "Столкновение планет: обломки и пыль на орбите.",
            JournalText = "Два тела столкнулись; на месте остался пояс обломков.",
            HintText = "В обломках бывает ценный материал, но траектории непредсказуемы.",
        },
        new()
        {
            Id = "asteroid-impact",
            Kind = CosmicEventKind.AsteroidImpact,
            Title = "Астероидный импакт",
            Category = CosmicEventCategory.Collision,
            Rarity = CosmicEventRarity.Uncommon,
            Weight = 12,
            MinDurationSeconds = 60L,
            MaxDurationSeconds = 600L,
            PeakFraction = 0.2,
            MinEnergy = 0.25,
            MaxEnergy = 0.65,
            Scale = CosmicEventScale.Sector,
            AddressLevel = CosmicEventAddressLevel.Body,
            Observability = CosmicEventObservability.All,
            Consequences = CosmicEventConsequenceKind.OrbitShift | CosmicEventConsequenceKind.Loot
                | CosmicEventConsequenceKind.PopulationChange | CosmicEventConsequenceKind.PriceShock
                | CosmicEventConsequenceKind.DangerZone,
            RequiredData = CosmicEventDataRequirement.AsteroidBelt | CosmicEventDataRequirement.Planet,
            Cause = CosmicEventCause.Natural,
            DangerLevel = 3,
            ScannerCode = "ИМП",
            ScannerLine = "Астероидный импакт: удар по поверхности, пыль в атмосфере.",
            JournalText = "Крупный астероид ударил в планету; на месте — кратер и выброс.",
            HintText = "Пыль ударит по экономике, но в кратере иногда находят руду.",
        },
        new()
        {
            Id = "planet-capture",
            Kind = CosmicEventKind.PlanetCapture,
            Title = "Захват планеты",
            Category = CosmicEventCategory.Planetary,
            Rarity = CosmicEventRarity.Rare,
            Weight = 6,
            MinDurationSeconds = 600L,
            MaxDurationSeconds = 7_200L,
            PeakFraction = 0.5,
            MinEnergy = 0.3,
            MaxEnergy = 0.7,
            Scale = CosmicEventScale.Sector,
            AddressLevel = CosmicEventAddressLevel.System,
            Observability = CosmicEventObservability.Instruments | CosmicEventObservability.Sky
                | CosmicEventObservability.Rumors,
            Consequences = CosmicEventConsequenceKind.OrbitShift | CosmicEventConsequenceKind.PopulationChange
                | CosmicEventConsequenceKind.BoundaryChange,
            RequiredData = CosmicEventDataRequirement.Star | CosmicEventDataRequirement.Planet,
            Cause = CosmicEventCause.Tidal,
            DangerLevel = 2,
            ScannerCode = "ЗХВ",
            ScannerLine = "Захват планеты: новая орбита и новые претенденты на неё.",
            JournalText = "Блуждающая планета захвачена звездой; орбиты соседей пересчитаны.",
            HintText = "Новая планета может стать и находкой, и спорной территорией.",
        },
        new()
        {
            Id = "star-birth",
            Kind = CosmicEventKind.StarBirth,
            Title = "Рождение звезды",
            Category = CosmicEventCategory.Stellar,
            Rarity = CosmicEventRarity.Rare,
            Weight = 5,
            MinDurationSeconds = 1_200L,
            MaxDurationSeconds = 14_400L,
            PeakFraction = 0.6,
            MinEnergy = 0.4,
            MaxEnergy = 0.85,
            Scale = CosmicEventScale.Sector,
            AddressLevel = CosmicEventAddressLevel.System,
            Observability = CosmicEventObservability.Instruments | CosmicEventObservability.Rumors,
            Consequences = CosmicEventConsequenceKind.MassChange | CosmicEventConsequenceKind.OrbitShift
                | CosmicEventConsequenceKind.Loot,
            RequiredData = CosmicEventDataRequirement.Star,
            Cause = CosmicEventCause.Accretion,
            DangerLevel = 1,
            ScannerCode = "РЖЗ",
            ScannerLine = "Рождение звезды: протозвезда разгорается в облаке.",
            JournalText = "В газовом облаке зажглась новая звезда; вокруг пошли первые орбиты.",
            HintText = "Молодая система богата материалом, но ещё не успокоилась.",
        },
        new()
        {
            Id = "star-death",
            Kind = CosmicEventKind.StarDeath,
            Title = "Смерть звезды",
            Category = CosmicEventCategory.Stellar,
            Rarity = CosmicEventRarity.Epic,
            Weight = 3,
            MinDurationSeconds = 900L,
            MaxDurationSeconds = 10_800L,
            PeakFraction = 0.4,
            MinEnergy = 0.6,
            MaxEnergy = 0.9,
            Scale = CosmicEventScale.Sector,
            AddressLevel = CosmicEventAddressLevel.System,
            Observability = CosmicEventObservability.Orbit | CosmicEventObservability.Instruments
                | CosmicEventObservability.Rumors,
            Consequences = CosmicEventConsequenceKind.MassChange | CosmicEventConsequenceKind.OrbitShift
                | CosmicEventConsequenceKind.DangerZone,
            RequiredData = CosmicEventDataRequirement.Star,
            Cause = CosmicEventCause.StellarCollapse,
            DangerLevel = 4,
            ScannerCode = "СМЗ",
            ScannerLine = "Смерть звезды: свет тускнеет, орбиты расползаются.",
            JournalText = "Звезда погасла без взрыва; система медленно уходит в темноту.",
            HintText = "Тёплые миры остывают быстро — запаситесь энергией.",
        },
        new()
        {
            Id = "pulsar-glitch",
            Kind = CosmicEventKind.PulsarGlitch,
            Title = "Пульсарный глитч",
            Category = CosmicEventCategory.Pulsar,
            Rarity = CosmicEventRarity.Uncommon,
            Weight = 12,
            MinDurationSeconds = 30L,
            MaxDurationSeconds = 300L,
            PeakFraction = 0.2,
            MinEnergy = 0.3,
            MaxEnergy = 0.7,
            Scale = CosmicEventScale.System,
            AddressLevel = CosmicEventAddressLevel.System,
            Observability = CosmicEventObservability.Instruments | CosmicEventObservability.Orbit
                | CosmicEventObservability.Rumors,
            Consequences = CosmicEventConsequenceKind.SignalLoss | CosmicEventConsequenceKind.Radiation
                | CosmicEventConsequenceKind.DangerZone,
            RequiredData = CosmicEventDataRequirement.Pulsar,
            Cause = CosmicEventCause.Natural,
            DangerLevel = 3,
            ScannerCode = "ГЛТ",
            ScannerLine = "Пульсарный глитч: период сбился, навигация врёт.",
            JournalText = "Пульсар дёрнул период; часы и навигация ушли вразнос.",
            HintText = "Не доверяйте пульсарной синхронизации, пока сигнал не успокоится.",
        },
        new()
        {
            Id = "magnetic-storm",
            Kind = CosmicEventKind.MagneticStorm,
            Title = "Магнитная буря",
            Category = CosmicEventCategory.Pulsar,
            Rarity = CosmicEventRarity.Uncommon,
            Weight = 11,
            MinDurationSeconds = 120L,
            MaxDurationSeconds = 1_200L,
            PeakFraction = 0.3,
            MinEnergy = 0.35,
            MaxEnergy = 0.75,
            Scale = CosmicEventScale.Sector,
            AddressLevel = CosmicEventAddressLevel.System,
            Observability = CosmicEventObservability.Instruments | CosmicEventObservability.Sky
                | CosmicEventObservability.Rumors,
            Consequences = CosmicEventConsequenceKind.SignalLoss | CosmicEventConsequenceKind.DangerZone
                | CosmicEventConsequenceKind.PriceShock,
            RequiredData = CosmicEventDataRequirement.Pulsar | CosmicEventDataRequirement.Star,
            Cause = CosmicEventCause.Natural,
            DangerLevel = 3,
            ScannerCode = "МБР",
            ScannerLine = "Магнитная буря: щиты и связь работают с перебоями.",
            JournalText = "Магнитная буря накрыла систему; приборы теряли сигнал.",
            HintText = "Переждите в тени или отключите лишнюю электронику.",
        },
        new()
        {
            Id = "rogue-planet",
            Kind = CosmicEventKind.RoguePlanet,
            Title = "Блуждающая планета",
            Category = CosmicEventCategory.Wanderer,
            Rarity = CosmicEventRarity.Rare,
            Weight = 7,
            MinDurationSeconds = 1_800L,
            MaxDurationSeconds = 21_600L,
            PeakFraction = 0.5,
            MinEnergy = 0.2,
            MaxEnergy = 0.6,
            Scale = CosmicEventScale.Sector,
            AddressLevel = CosmicEventAddressLevel.Body,
            Observability = CosmicEventObservability.Orbit | CosmicEventObservability.Instruments
                | CosmicEventObservability.Rumors,
            Consequences = CosmicEventConsequenceKind.OrbitShift | CosmicEventConsequenceKind.Loot
                | CosmicEventConsequenceKind.DangerZone,
            RequiredData = CosmicEventDataRequirement.Body | CosmicEventDataRequirement.Planet,
            Cause = CosmicEventCause.Natural,
            DangerLevel = 2,
            ScannerCode = "БЛП",
            ScannerLine = "Блуждающая планета: холодный мир без звезды на пути.",
            JournalText = "Планета-сирота прошла через сектор; на ней может быть что угодно.",
            HintText = "Проверьте недра: там либо ценный лут, либо ловушка.",
        },
        new()
        {
            Id = "wandering-comet",
            Kind = CosmicEventKind.WanderingComet,
            Title = "Блуждающая комета",
            Category = CosmicEventCategory.Wanderer,
            Rarity = CosmicEventRarity.Common,
            Weight = 18,
            MinDurationSeconds = 300L,
            MaxDurationSeconds = 3_600L,
            PeakFraction = 0.35,
            MinEnergy = 0.1,
            MaxEnergy = 0.4,
            Scale = CosmicEventScale.System,
            AddressLevel = CosmicEventAddressLevel.Body,
            Observability = CosmicEventObservability.Orbit | CosmicEventObservability.Sky
                | CosmicEventObservability.Instruments,
            Consequences = CosmicEventConsequenceKind.OrbitShift | CosmicEventConsequenceKind.Loot
                | CosmicEventConsequenceKind.DangerZone,
            RequiredData = CosmicEventDataRequirement.Body,
            Cause = CosmicEventCause.Natural,
            DangerLevel = 1,
            ScannerCode = "КМТ",
            ScannerLine = "Комета: ледяное тело тянет хвост через систему.",
            JournalText = "Комета прошла через систему; лёд и пыль остались на орбите.",
            HintText = "Хвост красив, но обломки могут встретить вас на выходе.",
        },
        new()
        {
            Id = "station-destroyed",
            Kind = CosmicEventKind.StationDestroyed,
            Title = "Разрушение станции",
            Category = CosmicEventCategory.Civilization,
            Rarity = CosmicEventRarity.Rare,
            Weight = 5,
            MinDurationSeconds = 60L,
            MaxDurationSeconds = 600L,
            PeakFraction = 0.2,
            MinEnergy = 0.4,
            MaxEnergy = 0.8,
            Scale = CosmicEventScale.System,
            AddressLevel = CosmicEventAddressLevel.System,
            Observability = CosmicEventObservability.Orbit | CosmicEventObservability.Instruments
                | CosmicEventObservability.Rumors,
            Consequences = CosmicEventConsequenceKind.PopulationChange | CosmicEventConsequenceKind.PriceShock
                | CosmicEventConsequenceKind.Loot | CosmicEventConsequenceKind.DangerZone,
            RequiredData = CosmicEventDataRequirement.Station,
            Cause = CosmicEventCause.Civilization,
            DangerLevel = 4,
            ScannerCode = "РЗС",
            ScannerLine = "Станция разрушена: в эфире обрывки аварийных сигналов.",
            JournalText = "Станция погибла; обломки и груз дрейфуют по орбите.",
            HintText = "Спасатели уже летят, но первыми обычно успевают мародёры.",
        },
        new()
        {
            Id = "settlement-destroyed",
            Kind = CosmicEventKind.SettlementDestroyed,
            Title = "Разрушение поселения",
            Category = CosmicEventCategory.Civilization,
            Rarity = CosmicEventRarity.Rare,
            Weight = 5,
            MinDurationSeconds = 120L,
            MaxDurationSeconds = 1_200L,
            PeakFraction = 0.25,
            MinEnergy = 0.35,
            MaxEnergy = 0.75,
            Scale = CosmicEventScale.Body,
            AddressLevel = CosmicEventAddressLevel.Body,
            Observability = CosmicEventObservability.All,
            Consequences = CosmicEventConsequenceKind.PopulationChange | CosmicEventConsequenceKind.PriceShock
                | CosmicEventConsequenceKind.Loot | CosmicEventConsequenceKind.DangerZone,
            RequiredData = CosmicEventDataRequirement.Settlement,
            Cause = CosmicEventCause.Civilization,
            DangerLevel = 4,
            ScannerCode = "РЗП",
            ScannerLine = "Поселение разрушено: дым над площадкой, сигналов нет.",
            JournalText = "Поселение уничтожено; причина пока неизвестна.",
            HintText = "На месте остались припасы — и те, кто их охраняет.",
        },
        new()
        {
            Id = "revolt",
            Kind = CosmicEventKind.Revolt,
            Title = "Бунт",
            Category = CosmicEventCategory.Social,
            Rarity = CosmicEventRarity.Uncommon,
            Weight = 13,
            MinDurationSeconds = 300L,
            MaxDurationSeconds = 3_600L,
            PeakFraction = 0.35,
            MinEnergy = 0.2,
            MaxEnergy = 0.6,
            Scale = CosmicEventScale.System,
            AddressLevel = CosmicEventAddressLevel.System,
            Observability = CosmicEventObservability.Instruments | CosmicEventObservability.Rumors,
            Consequences = CosmicEventConsequenceKind.PriceShock | CosmicEventConsequenceKind.PopulationChange
                | CosmicEventConsequenceKind.ReputationShift | CosmicEventConsequenceKind.BoundaryChange
                | CosmicEventConsequenceKind.DangerZone,
            RequiredData = CosmicEventDataRequirement.Settlement | CosmicEventDataRequirement.Faction,
            Cause = CosmicEventCause.Civilization,
            DangerLevel = 3,
            ScannerCode = "БНТ",
            ScannerLine = "Бунт: власть в системе сменилась, цены уже выросли.",
            JournalText = "В системе вспыхнул бунт; местные власти потеряли контроль.",
            HintText = "Не вставайте между сторонами, пока не поняли, кто победит.",
        },
        new()
        {
            Id = "epidemic",
            Kind = CosmicEventKind.Epidemic,
            Title = "Эпидемия",
            Category = CosmicEventCategory.Social,
            Rarity = CosmicEventRarity.Uncommon,
            Weight = 13,
            MinDurationSeconds = 600L,
            MaxDurationSeconds = 7_200L,
            PeakFraction = 0.4,
            MinEnergy = 0.15,
            MaxEnergy = 0.5,
            Scale = CosmicEventScale.System,
            AddressLevel = CosmicEventAddressLevel.System,
            Observability = CosmicEventObservability.Instruments | CosmicEventObservability.Rumors,
            Consequences = CosmicEventConsequenceKind.PopulationChange | CosmicEventConsequenceKind.PriceShock
                | CosmicEventConsequenceKind.BoundaryChange,
            RequiredData = CosmicEventDataRequirement.Settlement | CosmicEventDataRequirement.Faction,
            Cause = CosmicEventCause.Civilization,
            DangerLevel = 2,
            ScannerCode = "ЭПД",
            ScannerLine = "Эпидемия: карантин, очереди и рост цен на медикаменты.",
            JournalText = "В системе эпидемия; карантин меняет торговлю и население.",
            HintText = "Доставка медикаментов сейчас стоит дороже обычного.",
        },
        new()
        {
            Id = "blockade",
            Kind = CosmicEventKind.Blockade,
            Title = "Блокада",
            Category = CosmicEventCategory.Social,
            Rarity = CosmicEventRarity.Uncommon,
            Weight = 11,
            MinDurationSeconds = 600L,
            MaxDurationSeconds = 10_800L,
            PeakFraction = 0.3,
            MinEnergy = 0.25,
            MaxEnergy = 0.65,
            Scale = CosmicEventScale.Sector,
            AddressLevel = CosmicEventAddressLevel.Sector,
            Observability = CosmicEventObservability.Orbit | CosmicEventObservability.Instruments
                | CosmicEventObservability.Rumors,
            Consequences = CosmicEventConsequenceKind.PriceShock | CosmicEventConsequenceKind.PopulationChange
                | CosmicEventConsequenceKind.BoundaryChange | CosmicEventConsequenceKind.DangerZone,
            RequiredData = CosmicEventDataRequirement.Station | CosmicEventDataRequirement.Route
                | CosmicEventDataRequirement.Faction,
            Cause = CosmicEventCause.Civilization,
            DangerLevel = 3,
            ScannerCode = "БЛК",
            ScannerLine = "Блокада: маршрут перекрыт, грузы идут в обход.",
            JournalText = "Сектор блокирован; торговые пути изменились, цены поползли.",
            HintText = "Прорыв блокады — быстрый заработок и быстрый розыск.",
        },
        new()
        {
            Id = "solar-flare",
            Kind = CosmicEventKind.SolarFlare,
            Title = "Солнечная вспышка",
            Category = CosmicEventCategory.Solar,
            Rarity = CosmicEventRarity.Common,
            Weight = 20,
            MinDurationSeconds = 60L,
            MaxDurationSeconds = 900L,
            PeakFraction = 0.2,
            MinEnergy = 0.2,
            MaxEnergy = 0.6,
            Scale = CosmicEventScale.System,
            AddressLevel = CosmicEventAddressLevel.System,
            Observability = CosmicEventObservability.All,
            Consequences = CosmicEventConsequenceKind.Radiation | CosmicEventConsequenceKind.SignalLoss
                | CosmicEventConsequenceKind.DangerZone,
            RequiredData = CosmicEventDataRequirement.Star,
            Cause = CosmicEventCause.Natural,
            DangerLevel = 2,
            ScannerCode = "ВСП",
            ScannerLine = "Солнечная вспышка: фон растёт, связь трещит.",
            JournalText = "Звезда выбросила вспышку; дозиметры и радио ответили первыми.",
            HintText = "Спрячьтесь в тени корпуса или переждите в доке.",
        },
        new()
        {
            Id = "radiation-storm",
            Kind = CosmicEventKind.RadiationStorm,
            Title = "Радиационный шторм",
            Category = CosmicEventCategory.Solar,
            Rarity = CosmicEventRarity.Uncommon,
            Weight = 12,
            MinDurationSeconds = 300L,
            MaxDurationSeconds = 3_600L,
            PeakFraction = 0.3,
            MinEnergy = 0.3,
            MaxEnergy = 0.7,
            Scale = CosmicEventScale.Sector,
            AddressLevel = CosmicEventAddressLevel.System,
            Observability = CosmicEventObservability.Instruments | CosmicEventObservability.Sky
                | CosmicEventObservability.Rumors,
            Consequences = CosmicEventConsequenceKind.Radiation | CosmicEventConsequenceKind.PopulationChange
                | CosmicEventConsequenceKind.DangerZone | CosmicEventConsequenceKind.SignalLoss,
            RequiredData = CosmicEventDataRequirement.Star | CosmicEventDataRequirement.Planet,
            Cause = CosmicEventCause.Natural,
            DangerLevel = 3,
            ScannerCode = "РДШ",
            ScannerLine = "Радиационный шторм: щиты держат, но дозиметр уже считает.",
            JournalText = "Радиационный шторм накрыл систему; экипажи ушли в укрытия.",
            HintText = "Сократите время вылазок и не выключайте экранирование.",
        },
        new()
        {
            Id = "gravity-anomaly",
            Kind = CosmicEventKind.GravityAnomaly,
            Title = "Гравитационная аномалия",
            Category = CosmicEventCategory.Anomaly,
            Rarity = CosmicEventRarity.Rare,
            Weight = 6,
            MinDurationSeconds = 600L,
            MaxDurationSeconds = 7_200L,
            PeakFraction = 0.5,
            MinEnergy = 0.35,
            MaxEnergy = 0.8,
            Scale = CosmicEventScale.System,
            AddressLevel = CosmicEventAddressLevel.System,
            Observability = CosmicEventObservability.Instruments | CosmicEventObservability.Orbit
                | CosmicEventObservability.Rumors,
            Consequences = CosmicEventConsequenceKind.OrbitShift | CosmicEventConsequenceKind.DangerZone
                | CosmicEventConsequenceKind.SignalLoss,
            RequiredData = CosmicEventDataRequirement.Body,
            Cause = CosmicEventCause.Unknown,
            DangerLevel = 4,
            ScannerCode = "ГРА",
            ScannerLine = "Гравитационная аномалия: орбиты плывут, навигация сомневается.",
            JournalText = "В системе появилась гравитационная аномалия; орбиты тел искажены.",
            HintText = "Держитесь внешних орбит: внутри приливные силы непредсказуемы.",
        },
        new()
        {
            Id = "gravitational-lens",
            Kind = CosmicEventKind.GravitationalLens,
            Title = "Гравитационная линза",
            Category = CosmicEventCategory.Anomaly,
            Rarity = CosmicEventRarity.Rare,
            Weight = 5,
            MinDurationSeconds = 1_800L,
            MaxDurationSeconds = 21_600L,
            PeakFraction = 0.5,
            MinEnergy = 0.2,
            MaxEnergy = 0.6,
            Scale = CosmicEventScale.Galaxy,
            AddressLevel = CosmicEventAddressLevel.Galaxy,
            Observability = CosmicEventObservability.Instruments | CosmicEventObservability.Sky
                | CosmicEventObservability.Rumors,
            Consequences = CosmicEventConsequenceKind.SignalLoss | CosmicEventConsequenceKind.Loot,
            RequiredData = CosmicEventDataRequirement.Body,
            Cause = CosmicEventCause.Natural,
            DangerLevel = 0,
            ScannerCode = "ЛИН",
            ScannerLine = "Гравитационная линза: в небе двоятся далёкие огни.",
            JournalText = "Массивное тело искривило свет; на карте появились дуги и миражи.",
            HintText = "Линза помогает увидеть далёкое — и мешает понять, где вы.",
        },
        new()
        {
            Id = "wormhole",
            Kind = CosmicEventKind.Wormhole,
            Title = "Червоточина",
            Category = CosmicEventCategory.Wormhole,
            Rarity = CosmicEventRarity.Epic,
            Weight = 3,
            MinDurationSeconds = 600L,
            MaxDurationSeconds = 7_200L,
            PeakFraction = 0.4,
            MinEnergy = 0.6,
            MaxEnergy = 0.95,
            Scale = CosmicEventScale.Sector,
            AddressLevel = CosmicEventAddressLevel.System,
            Observability = CosmicEventObservability.Instruments | CosmicEventObservability.Orbit
                | CosmicEventObservability.Rumors,
            Consequences = CosmicEventConsequenceKind.OrbitShift | CosmicEventConsequenceKind.Loot
                | CosmicEventConsequenceKind.DangerZone,
            RequiredData = CosmicEventDataRequirement.Body,
            Cause = CosmicEventCause.Unknown,
            DangerLevel = 4,
            ScannerCode = "ЧРВ",
            ScannerLine = "Червоточина: стабильный проход, но выход неизвестен.",
            JournalText = "В системе открылась червоточина; сканеры видят другой горизонт.",
            HintText = "Проход может сэкономить недели — или вывести в пустоту.",
        },
        new()
        {
            Id = "space-rift",
            Kind = CosmicEventKind.SpaceRift,
            Title = "Разлом пространства",
            Category = CosmicEventCategory.Wormhole,
            Rarity = CosmicEventRarity.Rare,
            Weight = 6,
            MinDurationSeconds = 300L,
            MaxDurationSeconds = 3_600L,
            PeakFraction = 0.4,
            MinEnergy = 0.5,
            MaxEnergy = 0.85,
            Scale = CosmicEventScale.System,
            AddressLevel = CosmicEventAddressLevel.System,
            Observability = CosmicEventObservability.Instruments | CosmicEventObservability.Sky
                | CosmicEventObservability.Rumors,
            Consequences = CosmicEventConsequenceKind.SignalLoss | CosmicEventConsequenceKind.DangerZone
                | CosmicEventConsequenceKind.Loot,
            RequiredData = CosmicEventDataRequirement.Body,
            Cause = CosmicEventCause.Unknown,
            DangerLevel = 4,
            ScannerCode = "РЗЛ",
            ScannerLine = "Разлом пространства: нестабильный разрыв и помехи.",
            JournalText = "Пространство разошлось швом; приборы видят обрывки чужих координат.",
            HintText = "Не подходите близко: разлом закрывается так же внезапно, как открылся.",
        },
        new()
        {
            Id = "signal-silence",
            Kind = CosmicEventKind.SignalSilence,
            Title = "Тишина в эфире",
            Category = CosmicEventCategory.Silence,
            Rarity = CosmicEventRarity.Uncommon,
            Weight = 10,
            MinDurationSeconds = 600L,
            MaxDurationSeconds = 7_200L,
            PeakFraction = 0.3,
            MinEnergy = 0.15,
            MaxEnergy = 0.5,
            Scale = CosmicEventScale.Sector,
            AddressLevel = CosmicEventAddressLevel.Sector,
            Observability = CosmicEventObservability.Instruments | CosmicEventObservability.Rumors,
            Consequences = CosmicEventConsequenceKind.SignalLoss | CosmicEventConsequenceKind.PriceShock
                | CosmicEventConsequenceKind.PopulationChange,
            RequiredData = CosmicEventDataRequirement.Signal | CosmicEventDataRequirement.Station,
            Cause = CosmicEventCause.Unknown,
            DangerLevel = 1,
            ScannerCode = "ТШН",
            ScannerLine = "Тишина в эфире: сигналы сектора пропали одновременно.",
            JournalText = "Сектор замолчал; ни аварийных, ни торговых передач.",
            HintText = "Тишина редко бывает пустой — проверьте ближайшие станции.",
        },
        new()
        {
            Id = "disappearance",
            Kind = CosmicEventKind.Disappearance,
            Title = "Исчезновение",
            Category = CosmicEventCategory.Silence,
            Rarity = CosmicEventRarity.Rare,
            Weight = 5,
            MinDurationSeconds = 300L,
            MaxDurationSeconds = 3_600L,
            PeakFraction = 0.35,
            MinEnergy = 0.3,
            MaxEnergy = 0.7,
            Scale = CosmicEventScale.System,
            AddressLevel = CosmicEventAddressLevel.System,
            Observability = CosmicEventObservability.Instruments | CosmicEventObservability.Rumors,
            Consequences = CosmicEventConsequenceKind.SignalLoss | CosmicEventConsequenceKind.PopulationChange
                | CosmicEventConsequenceKind.Loot,
            RequiredData = CosmicEventDataRequirement.Station | CosmicEventDataRequirement.Settlement,
            Cause = CosmicEventCause.Unknown,
            DangerLevel = 3,
            ScannerCode = "ИСЧ",
            ScannerLine = "Исчезновение: объект пропал, обломков нет.",
            JournalText = "Станция исчезла без сигнала бедствия и без обломков.",
            HintText = "Иногда на месте остаётся груз. Иногда — ловушка.",
        },
    });

    private static readonly Dictionary<string, CosmicEventDefinition> ByIdLookup = BuildLookup();
    private static readonly Dictionary<CosmicEventKind, CosmicEventDefinition> ByKindLookup = BuildKindLookup();

    /// <summary>Число типов в каталоге.</summary>
    public static int Count => All.Count;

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

    /// <summary>Возвращает описание по идентификатору или <see langword="null"/>.</summary>
    /// <param name="id">Идентификатор типа события.</param>
    public static CosmicEventDefinition? ById(string? id)
        => !string.IsNullOrEmpty(id) && ByIdLookup.TryGetValue(id, out CosmicEventDefinition? definition)
            ? definition
            : null;

    /// <summary>Возвращает описание по типу события или <see langword="null"/>.</summary>
    /// <param name="kind">Тип события.</param>
    public static CosmicEventDefinition? ByKind(CosmicEventKind kind)
        => ByKindLookup.TryGetValue(kind, out CosmicEventDefinition? definition) ? definition : null;

    /// <summary>Возвращает все типы заданной категории в стабильном порядке.</summary>
    /// <param name="category">Категория.</param>
    public static IReadOnlyList<CosmicEventDefinition> ByCategory(CosmicEventCategory category)
    {
        var result = new List<CosmicEventDefinition>();
        for (int i = 0; i < All.Count; i++)
        {
            if (All[i].Category == category)
            {
                result.Add(All[i]);
            }
        }

        return result;
    }

    /// <summary>Возвращает все типы заданной редкости в стабильном порядке.</summary>
    /// <param name="rarity">Редкость.</param>
    public static IReadOnlyList<CosmicEventDefinition> ByRarity(CosmicEventRarity rarity)
    {
        var result = new List<CosmicEventDefinition>();
        for (int i = 0; i < All.Count; i++)
        {
            if (All[i].Rarity == rarity)
            {
                result.Add(All[i]);
            }
        }

        return result;
    }

    /// <summary>
    /// Средний интервал между событиями данного типа при настройках планировщика, игровые секунды.
    /// </summary>
    /// <remarks>
    /// Оценка: <c>BucketSeconds · 1000 · TotalWeight / (GlobalChancePermille · Weight)</c>.
    /// Чем меньше вес и реже глобальный бросок, тем больше интервал. Значение — подсказка для
    /// баланса и документации, а не точное расписание.
    /// </remarks>
    /// <param name="definition">Описание типа.</param>
    /// <param name="config">Настройки планировщика.</param>
    /// <exception cref="ArgumentNullException">Если аргументы равны <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если шанс/вес нулевые.</exception>
    public static double AverageIntervalSeconds(CosmicEventDefinition definition, CosmicEventPlanConfig config)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(config);
        if (config.GlobalChancePermille <= 0 || definition.Weight <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(config), config.GlobalChancePermille, "Шанс и вес должны быть положительными.");
        }

        double share = (double)definition.Weight / TotalWeight;
        double perBucket = config.GlobalChancePermille / 1000.0 * share;
        return config.BucketSeconds / perBucket;
    }

    private static Dictionary<string, CosmicEventDefinition> BuildLookup()
    {
        var lookup = new Dictionary<string, CosmicEventDefinition>(All.Count, StringComparer.Ordinal);
        for (int i = 0; i < All.Count; i++)
        {
            CosmicEventDefinition definition = All[i];
            if (lookup.ContainsKey(definition.Id))
            {
                throw new InvalidOperationException($"Дублирующийся идентификатор космического события: {definition.Id}.");
            }

            lookup.Add(definition.Id, definition);
        }

        return lookup;
    }

    private static Dictionary<CosmicEventKind, CosmicEventDefinition> BuildKindLookup()
    {
        var lookup = new Dictionary<CosmicEventKind, CosmicEventDefinition>(All.Count);
        for (int i = 0; i < All.Count; i++)
        {
            CosmicEventDefinition definition = All[i];
            if (lookup.ContainsKey(definition.Kind))
            {
                throw new InvalidOperationException($"Дублирующийся тип космического события: {definition.Kind}.");
            }

            lookup.Add(definition.Kind, definition);
        }

        return lookup;
    }

    private static IReadOnlyList<CosmicEventDefinition> ValidateAll(CosmicEventDefinition[] definitions)
    {
        if (definitions.Length == 0)
        {
            throw new InvalidOperationException("Каталог космических событий не может быть пустым.");
        }

        var ids = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < definitions.Length; i++)
        {
            definitions[i].Validate();
            if (!ids.Add(definitions[i].Id))
            {
                throw new InvalidOperationException(
                    $"Идентификатор космического события встречается дважды: {definitions[i].Id}.");
            }
        }

        return definitions;
    }
}
