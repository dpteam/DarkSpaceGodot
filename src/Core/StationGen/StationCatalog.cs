using System;
using System.Collections.Generic;

namespace DarkSpace.Core.StationGen;

/// <summary>
/// Детерминированный каталог типов станций (9 тем) и типов комнат (21 помещение).
/// </summary>
/// <remarks>
/// <para>
/// Каталог — чистые данные: никаких внешних ассетов, случайных значений и обращений к движку.
/// Все идентификаторы типов — стабильные ASCII-строки, пригодные для JSON-сейва и сетевых сообщений.
/// </para>
/// <para>
/// Ограничения по типу станции задаются в <see cref="RoomTypeDefinition.AllowedStationTypes"/>
/// (пустой список — комната разрешена на всех станциях). Предпочтительные комнаты станции
/// задаются весами в <see cref="StationTypeDefinition.PreferredRooms"/>.
/// </para>
/// </remarks>
public static class StationCatalog
{
    private static readonly IReadOnlyList<StationTypeDefinition> StationTypesValue = BuildStationTypes();
    private static readonly IReadOnlyList<RoomTypeDefinition> RoomTypesValue = BuildRoomTypes();
    private static readonly IReadOnlyDictionary<string, StationTypeDefinition> StationByIdValue = BuildStationIndex();
    private static readonly IReadOnlyDictionary<string, RoomTypeDefinition> RoomByIdValue = BuildRoomIndex();

    /// <summary>Корневые типы комнат, обязательные для любой станции (док и конкорс).</summary>
    public static IReadOnlyList<string> GlobalRequiredRoomTypes { get; } = new[] { "dock", "concourse" };

    /// <summary>Каталог типов станций (9 типов).</summary>
    public static IReadOnlyList<StationTypeDefinition> StationTypes => StationTypesValue;

    /// <summary>Каталог типов комнат (21 тип).</summary>
    public static IReadOnlyList<RoomTypeDefinition> RoomTypes => RoomTypesValue;

    /// <summary>Индекс типов станций по идентификатору (ordinal).</summary>
    public static IReadOnlyDictionary<string, StationTypeDefinition> StationById => StationByIdValue;

    /// <summary>Индекс типов комнат по идентификатору (ordinal).</summary>
    public static IReadOnlyDictionary<string, RoomTypeDefinition> RoomById => RoomByIdValue;

    /// <summary>Суммарный вес всех типов станций при выборе по сиду.</summary>
    public static int TotalStationSelectionWeight { get; } = ComputeTotalStationWeight();

    /// <summary>Находит описание типа станции по идентификатору.</summary>
    /// <param name="id">Идентификатор типа.</param>
    /// <returns>Описание или <see langword="null"/>, если тип не найден.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="id"/> равен <see langword="null"/>.</exception>
    public static StationTypeDefinition? FindStationType(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        return StationByIdValue.TryGetValue(id, out StationTypeDefinition? definition) ? definition : null;
    }

    /// <summary>Находит описание типа комнаты по идентификатору.</summary>
    /// <param name="id">Идентификатор типа.</param>
    /// <returns>Описание или <see langword="null"/>, если тип не найден.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="id"/> равен <see langword="null"/>.</exception>
    public static RoomTypeDefinition? FindRoomType(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        return RoomByIdValue.TryGetValue(id, out RoomTypeDefinition? definition) ? definition : null;
    }

    /// <summary>Проверяет, разрешена ли комната данного типа на станции указанного типа.</summary>
    /// <param name="roomType">Описание комнаты.</param>
    /// <param name="stationTypeId">Идентификатор типа станции.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="roomType"/> или <paramref name="stationTypeId"/> равны <see langword="null"/>.</exception>
    public static bool IsRoomAllowedOnStation(RoomTypeDefinition roomType, string stationTypeId)
    {
        ArgumentNullException.ThrowIfNull(roomType);
        ArgumentNullException.ThrowIfNull(stationTypeId);
        if (roomType.AllowedStationTypes.Count == 0)
        {
            return true;
        }

        for (int i = 0; i < roomType.AllowedStationTypes.Count; i++)
        {
            if (string.Equals(roomType.AllowedStationTypes[i], stationTypeId, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static IReadOnlyList<StationTypeDefinition> BuildStationTypes()
    {
        return new[]
        {
            new StationTypeDefinition(
                "coriolis_trade",
                "Кориолис-торговая",
                StationSizeClass.Medium,
                18,
                21,
                32,
                2,
                5,
                450,
                2600,
                new StationPalette("#C8C8C8", "#5E6B7A", "#FFB347", "#FFE3B0", new[] { "coriolis", "commercial", "public", "neon" }),
                new[]
                {
                    new StationRoomWeight("market_row", 30),
                    new StationRoomWeight("contracts_office", 18),
                    new StationRoomWeight("buffet_bar", 22),
                    new StationRoomWeight("crew_quarters", 14),
                    new StationRoomWeight("cargo_hold", 14),
                    new StationRoomWeight("vip_lounge", 8),
                    new StationRoomWeight("casino_arcade", 10),
                    new StationRoomWeight("medbay", 8),
                    new StationRoomWeight("maintenance_corridor", 8),
                    new StationRoomWeight("airlock_hangar", 8),
                    new StationRoomWeight("security_post", 6),
                    new StationRoomWeight("garage_rovers", 4),
                    new StationRoomWeight("chapel", 4),
                },
                new[] { "market_row", "contracts_office", "buffet_bar" },
                new[] { StationRisk.Smuggling, StationRisk.LaborStrike, StationRisk.QuarantineOutbreak },
                new[]
                {
                    StationService.Market, StationService.Refuel, StationService.Repairs, StationService.Contracts,
                    StationService.Medical, StationService.Bar, StationService.Lodging, StationService.Gambling,
                    StationService.Storage, StationService.Administration, StationService.Chapel,
                },
                new[] { "Тор «{0}»", "Кор-Станция «{0}»", "Торговый узел «{0}»" },
                new[]
                {
                    "Классический вращающийся тор на орбите обитаемой планеты: очереди за лицензиями, шумный рынок и вечное «ваша заявка на рассмотрении».",
                    "Торговая станция старой постройки: половина палуб переоборудована под лавки, вторая половина — под склады, а лифты работают по расписанию, которое знает только диспетчер.",
                }),
            new StationTypeDefinition(
                "orbital_industrial",
                "Орбитальная промышленная",
                StationSizeClass.Large,
                14,
                27,
                42,
                3,
                6,
                800,
                6200,
                new StationPalette("#6E6E6E", "#3A3F45", "#FF7A3D", "#FFD08A", new[] { "industrial", "rust", "heavy", "chain" }),
                new[]
                {
                    new StationRoomWeight("engineering_bay", 28),
                    new StationRoomWeight("reactor_core", 20),
                    new StationRoomWeight("cargo_hold", 20),
                    new StationRoomWeight("crew_quarters", 18),
                    new StationRoomWeight("maintenance_corridor", 16),
                    new StationRoomWeight("garage_rovers", 10),
                    new StationRoomWeight("security_post", 8),
                    new StationRoomWeight("medbay", 10),
                    new StationRoomWeight("contracts_office", 8),
                    new StationRoomWeight("market_row", 6),
                    new StationRoomWeight("buffet_bar", 8),
                    new StationRoomWeight("hydroponics", 4),
                    new StationRoomWeight("airlock_hangar", 8),
                    new StationRoomWeight("quarantine_bay", 5),
                },
                new[] { "engineering_bay", "reactor_core", "cargo_hold", "crew_quarters" },
                new[] { StationRisk.IndustrialHazard, StationRisk.ReactorInstability, StationRisk.StructuralFatigue, StationRisk.LaborStrike },
                new[]
                {
                    StationService.Repairs, StationService.Market, StationService.Contracts, StationService.Storage,
                    StationService.Shipyard, StationService.Medical, StationService.Bar, StationService.Refuel,
                },
                new[] { "Комбинат «{0}»", "Верфь «{0}»", "Завод-станция «{0}»" },
                new[]
                {
                    "Промышленный комбинат на орбите газового гиганта: сборочные цеха, реакторная в три смены и вечный запах горелой изоляции.",
                    "Огромная станция-завод: грузовые подъёмники гремят круглосуточно, а инженеры уверяют, что реактор «так и должно трясти».",
                }),
            new StationTypeDefinition(
                "asteroid_mining",
                "Астероидная шахтёрская",
                StationSizeClass.Medium,
                14,
                18,
                30,
                2,
                5,
                250,
                1900,
                new StationPalette("#7D6A55", "#3F3227", "#F2C14E", "#FFD9A0", new[] { "mining", "dust", "rock", "amber" }),
                new[]
                {
                    new StationRoomWeight("cargo_hold", 30),
                    new StationRoomWeight("engineering_bay", 20),
                    new StationRoomWeight("crew_quarters", 20),
                    new StationRoomWeight("maintenance_corridor", 14),
                    new StationRoomWeight("garage_rovers", 14),
                    new StationRoomWeight("medbay", 8),
                    new StationRoomWeight("buffet_bar", 8),
                    new StationRoomWeight("contracts_office", 8),
                    new StationRoomWeight("market_row", 6),
                    new StationRoomWeight("airlock_hangar", 10),
                    new StationRoomWeight("reactor_core", 8),
                    new StationRoomWeight("security_post", 4),
                    new StationRoomWeight("hydroponics", 4),
                },
                new[] { "cargo_hold", "garage_rovers", "engineering_bay" },
                new[] { StationRisk.StructuralFatigue, StationRisk.ReactorInstability, StationRisk.Smuggling, StationRisk.FuelShortage, StationRisk.Piracy },
                new[]
                {
                    StationService.Storage, StationService.Repairs, StationService.Market, StationService.Contracts,
                    StationService.Medical, StationService.Bar, StationService.Refuel, StationService.Garage,
                },
                new[] { "Рудник «{0}»", "Шахта «{0}»", "Прииск «{0}»" },
                new[]
                {
                    "Шахтёрская станция, вросшая в астероид: в трюмах пыль, в кубриках ругань, а в кассе — вечная нехватка сменных фильтров.",
                    "Буровая платформа на осколке породы: половина отсеков вырублена в камне, половина собрана из списанных грузовых модулей.",
                }),
            new StationTypeDefinition(
                "order_monastery",
                "Храмовая / монастырь Ордена",
                StationSizeClass.Small,
                10,
                14,
                23,
                2,
                3,
                90,
                750,
                new StationPalette("#3B2F4A", "#1E1726", "#D4AF37", "#C9A2FF", new[] { "sacred", "candle", "violet", "stone" }),
                new[]
                {
                    new StationRoomWeight("chapel", 40),
                    new StationRoomWeight("crew_quarters", 22),
                    new StationRoomWeight("buffet_bar", 12),
                    new StationRoomWeight("medbay", 10),
                    new StationRoomWeight("hydroponics", 12),
                    new StationRoomWeight("observatory", 8),
                    new StationRoomWeight("maintenance_corridor", 8),
                    new StationRoomWeight("cargo_hold", 8),
                    new StationRoomWeight("contracts_office", 6),
                    new StationRoomWeight("airlock_hangar", 5),
                },
                new[] { "chapel", "crew_quarters" },
                new[] { StationRisk.CultDisputes, StationRisk.StructuralFatigue, StationRisk.FuelShortage },
                new[]
                {
                    StationService.Chapel, StationService.Contracts, StationService.Medical, StationService.Bar,
                    StationService.Lodging, StationService.Hydroponics, StationService.Storage,
                },
                new[] { "Монастырь «{0}»", "Обитель «{0}»", "Скит «{0}»" },
                new[]
                {
                    "Тихий монастырь Ордена Хранителей: свечи, длинные службы и строгий учёт каждой исповеди в отдельной книге.",
                    "Орбитальная обитель, где молятся за сохранность Технических Мануалов и не доверяют лифтам без благословения.",
                }),
            new StationTypeDefinition(
                "resort_hotel",
                "Курорт / отель",
                StationSizeClass.Large,
                9,
                26,
                39,
                3,
                6,
                550,
                4200,
                new StationPalette("#E8D8C3", "#7A5C4B", "#FFD37A", "#FFE9C4", new[] { "resort", "gold", "palm", "soft" }),
                new[]
                {
                    new StationRoomWeight("vip_lounge", 20),
                    new StationRoomWeight("buffet_bar", 20),
                    new StationRoomWeight("casino_arcade", 18),
                    new StationRoomWeight("hydroponics", 12),
                    new StationRoomWeight("medbay", 10),
                    new StationRoomWeight("crew_quarters", 14),
                    new StationRoomWeight("market_row", 10),
                    new StationRoomWeight("garage_rovers", 8),
                    new StationRoomWeight("maintenance_corridor", 8),
                    new StationRoomWeight("cargo_hold", 8),
                    new StationRoomWeight("chapel", 6),
                    new StationRoomWeight("contracts_office", 4),
                    new StationRoomWeight("security_post", 4),
                },
                new[] { "vip_lounge", "buffet_bar" },
                new[] { StationRisk.Piracy, StationRisk.Smuggling, StationRisk.LaborStrike, StationRisk.QuarantineOutbreak },
                new[]
                {
                    StationService.Lodging, StationService.Bar, StationService.Gambling, StationService.Market,
                    StationService.Medical, StationService.Chapel, StationService.Garage, StationService.Storage,
                },
                new[] { "Отель «{0}»", "Курорт «{0}»", "Санаторий «{0}»" },
                new[]
                {
                    "Курортная станция с искусственными пальмами, панорамными люксами и ценами, от которых трезвеет даже бармен.",
                    "Отель на орбите тёплого мира: верхние палубы утопают в золотом свете, а нижние тихо гудят вентиляцией и сплетнями.",
                }),
            new StationTypeDefinition(
                "naval_police",
                "Военная / полицейская",
                StationSizeClass.Large,
                10,
                27,
                41,
                3,
                6,
                650,
                3600,
                new StationPalette("#2E3440", "#4C566A", "#88C0D0", "#D8E4F0", new[] { "naval", "steel", "discipline", "cold" }),
                new[]
                {
                    new StationRoomWeight("security_post", 24),
                    new StationRoomWeight("armory", 20),
                    new StationRoomWeight("crew_quarters", 18),
                    new StationRoomWeight("medbay", 12),
                    new StationRoomWeight("cargo_hold", 10),
                    new StationRoomWeight("engineering_bay", 10),
                    new StationRoomWeight("reactor_core", 8),
                    new StationRoomWeight("maintenance_corridor", 10),
                    new StationRoomWeight("quarantine_bay", 10),
                    new StationRoomWeight("contracts_office", 8),
                    new StationRoomWeight("buffet_bar", 6),
                    new StationRoomWeight("airlock_hangar", 10),
                    new StationRoomWeight("garage_rovers", 6),
                },
                new[] { "security_post", "armory", "crew_quarters" },
                new[] { StationRisk.SecuritySweep, StationRisk.Piracy, StationRisk.ReactorInstability, StationRisk.QuarantineOutbreak },
                new[]
                {
                    StationService.BountyBoard, StationService.Armory, StationService.Medical, StationService.Contracts,
                    StationService.Refuel, StationService.Repairs, StationService.Storage, StationService.Bar,
                },
                new[] { "Форпост «{0}»", "База «{0}»", "Кордон «{0}»" },
                new[]
                {
                    "Военный форпост с пропускным режимом: каждый коридор просматривается, а каждый ящик пересчитан дважды.",
                    "Полицейская станция на перекрёстке торговых путей: здесь проверяют документы, грузы и, если повезёт, совесть.",
                }),
            new StationTypeDefinition(
                "science_observatory",
                "Научная / обсерватория",
                StationSizeClass.Medium,
                10,
                20,
                30,
                3,
                5,
                160,
                1250,
                new StationPalette("#1F2A44", "#394867", "#9BB7FF", "#CFE0FF", new[] { "science", "glass", "starlight", "clean" }),
                new[]
                {
                    new StationRoomWeight("observatory", 22),
                    new StationRoomWeight("medbay", 16),
                    new StationRoomWeight("engineering_bay", 12),
                    new StationRoomWeight("reactor_core", 10),
                    new StationRoomWeight("crew_quarters", 14),
                    new StationRoomWeight("hydroponics", 12),
                    new StationRoomWeight("maintenance_corridor", 10),
                    new StationRoomWeight("quarantine_bay", 10),
                    new StationRoomWeight("contracts_office", 8),
                    new StationRoomWeight("buffet_bar", 8),
                    new StationRoomWeight("cargo_hold", 6),
                    new StationRoomWeight("security_post", 4),
                    new StationRoomWeight("chapel", 4),
                },
                new[] { "observatory", "medbay" },
                new[] { StationRisk.RadiationLeak, StationRisk.QuarantineOutbreak, StationRisk.ReactorInstability, StationRisk.FuelShortage },
                new[]
                {
                    StationService.Research, StationService.Observatory, StationService.Medical, StationService.Contracts,
                    StationService.Hydroponics, StationService.Storage, StationService.Bar, StationService.Refuel,
                },
                new[] { "Обсерватория «{0}»", "Институт «{0}»", "Станция-лаборатория «{0}»" },
                new[]
                {
                    "Научная станция под куполом обсерватории: здесь измеряют всё, включая скорость остывания чая и моральный дух смены.",
                    "Исследовательский комплекс с длинными тихими коридорами, карантинным блоком и вечным спором о том, кто украл последнюю капсулу кофе.",
                }),
            new StationTypeDefinition(
                "free_pirate",
                "Вольная / пиратская",
                StationSizeClass.Small,
                12,
                12,
                21,
                2,
                3,
                70,
                950,
                new StationPalette("#3A2A2A", "#1A1414", "#FF5A5A", "#FF9E7A", new[] { "pirate", "rust", "neon", "smoke" }),
                new[]
                {
                    new StationRoomWeight("buffet_bar", 20),
                    new StationRoomWeight("cargo_hold", 18),
                    new StationRoomWeight("armory", 14),
                    new StationRoomWeight("casino_arcade", 14),
                    new StationRoomWeight("crew_quarters", 14),
                    new StationRoomWeight("market_row", 12),
                    new StationRoomWeight("maintenance_corridor", 12),
                    new StationRoomWeight("garage_rovers", 8),
                    new StationRoomWeight("medbay", 6),
                    new StationRoomWeight("engineering_bay", 8),
                    new StationRoomWeight("reactor_core", 6),
                    new StationRoomWeight("security_post", 6),
                    new StationRoomWeight("airlock_hangar", 8),
                    new StationRoomWeight("hydroponics", 4),
                },
                new[] { "buffet_bar", "cargo_hold" },
                new[] { StationRisk.Piracy, StationRisk.Smuggling, StationRisk.SecuritySweep, StationRisk.StructuralFatigue, StationRisk.FuelShortage },
                new[]
                {
                    StationService.Smuggling, StationService.Market, StationService.Bar, StationService.Gambling,
                    StationService.Storage, StationService.Armory, StationService.Refuel, StationService.Repairs,
                },
                new[] { "Вольница «{0}»", "Логово «{0}»", "Схрон «{0}»" },
                new[]
                {
                    "Вольная станция без лишних вопросов: рынок работает, пока не пришла полиция, а склад охраняют те, кому есть что терять.",
                    "Пиратская стоянка в тени астероида: дешёвый алкоголь, дорогие патроны и очень короткая память у местных.",
                }),
            new StationTypeDefinition(
                "hydroponic_agri",
                "Сельскохозяйственная / гидропоника",
                StationSizeClass.Small,
                10,
                15,
                24,
                2,
                3,
                220,
                1600,
                new StationPalette("#2F4A32", "#1E2F20", "#A8FF9E", "#D8FFC8", new[] { "agri", "green", "growlamp", "warm" }),
                new[]
                {
                    new StationRoomWeight("hydroponics", 34),
                    new StationRoomWeight("cargo_hold", 16),
                    new StationRoomWeight("crew_quarters", 14),
                    new StationRoomWeight("engineering_bay", 10),
                    new StationRoomWeight("buffet_bar", 12),
                    new StationRoomWeight("market_row", 10),
                    new StationRoomWeight("contracts_office", 8),
                    new StationRoomWeight("medbay", 8),
                    new StationRoomWeight("maintenance_corridor", 10),
                    new StationRoomWeight("garage_rovers", 8),
                    new StationRoomWeight("reactor_core", 6),
                    new StationRoomWeight("airlock_hangar", 6),
                },
                new[] { "hydroponics", "cargo_hold" },
                new[] { StationRisk.QuarantineOutbreak, StationRisk.StructuralFatigue, StationRisk.LaborStrike, StationRisk.FuelShortage },
                new[]
                {
                    StationService.Hydroponics, StationService.Market, StationService.Contracts, StationService.Medical,
                    StationService.Bar, StationService.Storage, StationService.Refuel, StationService.Garage,
                },
                new[] { "Ферма «{0}»", "Теплица «{0}»", "Агро-станция «{0}»" },
                new[]
                {
                    "Агро-станция с длинными оранжереями: под лампами растут овощи, специи и слухи о неурожае.",
                    "Гидропонная ферма на орбите: воздух влажный, как в бане, а палубы пахнут зеленью с примесью машинного масла.",
                }),
        };
    }

    private static IReadOnlyList<RoomTypeDefinition> BuildRoomTypes()
    {
        return new[]
        {
            new RoomTypeDefinition(
                "concourse",
                "Конкорс / зал ожидания",
                RoomCategory.Concourse,
                StationSizeClass.Medium,
                2,
                120,
                420,
                RoomFloorRule.GroundOnly,
                1,
                Array.Empty<string>(),
                new[]
                {
                    new RoomSlotSpec(SlotKind.Npc, "Дежурный по залу", true, true, 10000),
                    new RoomSlotSpec(SlotKind.Terminal, "Информационное табло", true, true, 10000),
                    new RoomSlotSpec(SlotKind.Sign, "Вывеска конкорса", true, false, 10000),
                    new RoomSlotSpec(SlotKind.VendingMachine, "Автомат с напитками", false, true, 7000),
                    new RoomSlotSpec(SlotKind.Locker, "Ячейка хранения", false, true, 5000),
                    new RoomSlotSpec(SlotKind.Npc, "Пассажир с чемоданом", false, true, 6000),
                },
                new RoomAtmosphere("hum_concourse", "Гул толпы и объявлений", "warm_public", "#FFD9A0", 75),
                new[] { "Зал ожидания «{0}»", "Конкорс «{0}»", "Главный холл «{0}»" }),
            new RoomTypeDefinition(
                "dock",
                "Док / причал",
                RoomCategory.Dock,
                StationSizeClass.Large,
                3,
                220,
                640,
                RoomFloorRule.GroundOnly,
                1,
                Array.Empty<string>(),
                new[]
                {
                    new RoomSlotSpec(SlotKind.Terminal, "Стыковочный терминал", true, true, 10000),
                    new RoomSlotSpec(SlotKind.Sign, "Табло причала", true, false, 10000),
                    new RoomSlotSpec(SlotKind.Npc, "Диспетчер дока", true, true, 10000),
                    new RoomSlotSpec(SlotKind.Crate, "Грузовой контейнер", false, false, 7000),
                    new RoomSlotSpec(SlotKind.FuelKiosk, "Заправочный пилон", false, true, 4000),
                },
                new RoomAtmosphere("dock_clamps", "Лязг стыковочных захватов", "warning_amber", "#FFB347", 65),
                new[] { "Док «{0}»", "Причал «{0}»", "Стыковочный узел «{0}»" }),
            new RoomTypeDefinition(
                "contracts_office",
                "Канцелярия контрактов",
                RoomCategory.Administration,
                StationSizeClass.Medium,
                2,
                120,
                420,
                RoomFloorRule.Any,
                1,
                Array.Empty<string>(),
                new[]
                {
                    new RoomSlotSpec(SlotKind.ContractBoard, "Доска контрактов", true, true, 10000),
                    new RoomSlotSpec(SlotKind.Terminal, "Терминал контрактов", true, true, 10000),
                    new RoomSlotSpec(SlotKind.Npc, "Клерк контрактов", true, true, 10000),
                    new RoomSlotSpec(SlotKind.Locker, "Архив заявок", false, true, 5000),
                    new RoomSlotSpec(SlotKind.Crate, "Ящик с бланками", false, false, 4000),
                },
                new RoomAtmosphere("office_murmur", "Стук клавиш и очередь", "cold_office", "#DCEBFF", 70),
                new[] { "Канцелярия «{0}»", "Бюро контрактов «{0}»", "Окно приёма «{0}»" }),
            new RoomTypeDefinition(
                "market_row",
                "Рынок / торговый ряд",
                RoomCategory.Commercial,
                StationSizeClass.Large,
                3,
                220,
                640,
                RoomFloorRule.Any,
                2,
                Array.Empty<string>(),
                new[]
                {
                    new RoomSlotSpec(SlotKind.MarketStall, "Торговый ряд", true, true, 10000),
                    new RoomSlotSpec(SlotKind.Terminal, "Табло котировок", true, true, 10000),
                    new RoomSlotSpec(SlotKind.MarketStall, "Лоток менялы", false, true, 7000),
                    new RoomSlotSpec(SlotKind.Crate, "Ящик с товаром", false, false, 7000),
                    new RoomSlotSpec(SlotKind.Npc, "Торговец", false, true, 8000),
                    new RoomSlotSpec(SlotKind.VendingMachine, "Автомат с расходниками", false, true, 4000),
                },
                new RoomAtmosphere("market_crowd", "Гомон торга и звон кредитов", "neon_market", "#FF7EDB", 80),
                new[] { "Рынок «{0}»", "Торговый ряд «{0}»", "Барахолка «{0}»" }),
            new RoomTypeDefinition(
                "buffet_bar",
                "Буфет / бар",
                RoomCategory.Food,
                StationSizeClass.Medium,
                2,
                120,
                420,
                RoomFloorRule.Any,
                2,
                Array.Empty<string>(),
                new[]
                {
                    new RoomSlotSpec(SlotKind.Npc, "Бармен", true, true, 10000),
                    new RoomSlotSpec(SlotKind.Terminal, "Меню буфета", true, true, 10000),
                    new RoomSlotSpec(SlotKind.GameTable, "Стол с картами", false, true, 5000),
                    new RoomSlotSpec(SlotKind.ArcadeCabinet, "Музыкальный автомат", false, true, 5000),
                    new RoomSlotSpec(SlotKind.Locker, "Камера хранения", false, true, 3000),
                    new RoomSlotSpec(SlotKind.VendingMachine, "Кофейный автомат", false, true, 6000),
                },
                new RoomAtmosphere("bar_chatter", "Звон посуды и тихая музыка", "warm_bar", "#FFC06A", 65),
                new[] { "Буфет «{0}»", "Бар «{0}»", "Столовая «{0}»" }),
            new RoomTypeDefinition(
                "chapel",
                "Храм / часовня",
                RoomCategory.Sacred,
                StationSizeClass.Medium,
                2,
                120,
                420,
                RoomFloorRule.Any,
                1,
                Array.Empty<string>(),
                new[]
                {
                    new RoomSlotSpec(SlotKind.ChapelAltar, "Алтарь", true, true, 10000),
                    new RoomSlotSpec(SlotKind.Npc, "Священник", true, true, 10000),
                    new RoomSlotSpec(SlotKind.Sign, "Иконостас", true, false, 10000),
                    new RoomSlotSpec(SlotKind.Locker, "Свечная лавка", false, true, 4000),
                    new RoomSlotSpec(SlotKind.Crate, "Ящик пожертвований", false, true, 5000),
                },
                new RoomAtmosphere("chapel_drone", "Тихий хор и гул свечей", "candle_violet", "#B58CFF", 45),
                new[] { "Храм «{0}»", "Часовня «{0}»", "Молельная «{0}»" }),
            new RoomTypeDefinition(
                "crew_quarters",
                "Кубрик экипажа",
                RoomCategory.Habitation,
                StationSizeClass.Medium,
                2,
                120,
                420,
                RoomFloorRule.Any,
                3,
                Array.Empty<string>(),
                new[]
                {
                    new RoomSlotSpec(SlotKind.Bed, "Койка", true, false, 10000),
                    new RoomSlotSpec(SlotKind.Locker, "Шкафчик", true, true, 10000),
                    new RoomSlotSpec(SlotKind.Bed, "Вторая койка", false, false, 7000),
                    new RoomSlotSpec(SlotKind.Terminal, "Терминал заправки", false, true, 5000),
                    new RoomSlotSpec(SlotKind.Npc, "Отдыхающий член экипажа", false, true, 5000),
                    new RoomSlotSpec(SlotKind.Chest, "Сундук с пожитками", false, true, 4000),
                },
                new RoomAtmosphere("quarters_hum", "Гудение вентиляции и храп", "dim_blue", "#7FA6D9", 40),
                new[] { "Кубрик «{0}»", "Каюты «{0}»", "Жилой блок «{0}»" }),
            new RoomTypeDefinition(
                "airlock_hangar",
                "Шлюз / ангар",
                RoomCategory.Dock,
                StationSizeClass.Large,
                3,
                220,
                640,
                RoomFloorRule.GroundOnly,
                2,
                Array.Empty<string>(),
                new[]
                {
                    new RoomSlotSpec(SlotKind.Terminal, "Шлюзовой терминал", true, true, 10000),
                    new RoomSlotSpec(SlotKind.Sign, "Табло шлюза", true, false, 10000),
                    new RoomSlotSpec(SlotKind.Crate, "Грузовой поддон", false, false, 6000),
                    new RoomSlotSpec(SlotKind.Npc, "Техник шлюза", false, true, 5000),
                    new RoomSlotSpec(SlotKind.Locker, "Аварийный шкафчик", false, true, 5000),
                },
                new RoomAtmosphere("airlock_cycle", "Шипение пневматики и сирена", "cold_airlock", "#9FD8FF", 60),
                new[] { "Шлюз «{0}»", "Ангар «{0}»", "Стыковочный шлюз «{0}»" }),
            new RoomTypeDefinition(
                "engineering_bay",
                "Инженерный отсек",
                RoomCategory.Engineering,
                StationSizeClass.Medium,
                2,
                120,
                420,
                RoomFloorRule.Any,
                2,
                Array.Empty<string>(),
                new[]
                {
                    new RoomSlotSpec(SlotKind.Workbench, "Верстак", true, true, 10000),
                    new RoomSlotSpec(SlotKind.Fabricator, "Фабрикатор", true, true, 10000),
                    new RoomSlotSpec(SlotKind.Terminal, "Пульт инженера", true, true, 10000),
                    new RoomSlotSpec(SlotKind.Npc, "Инженер-снабженец", false, true, 7000),
                    new RoomSlotSpec(SlotKind.Crate, "Ящик с запчастями", false, false, 7000),
                    new RoomSlotSpec(SlotKind.Locker, "Шкаф с инструментом", false, true, 5000),
                },
                new RoomAtmosphere("engineering_clatter", "Стук инструмента и сварка", "flicker_work", "#FFE08A", 70),
                new[] { "Инженерный отсек «{0}»", "Мастерская «{0}»", "Ремонтный бокс «{0}»" }),
            new RoomTypeDefinition(
                "reactor_core",
                "Реакторная",
                RoomCategory.Power,
                StationSizeClass.Large,
                3,
                220,
                640,
                RoomFloorRule.Any,
                1,
                Array.Empty<string>(),
                new[]
                {
                    new RoomSlotSpec(SlotKind.ReactorConsole, "Пульт реактора", true, true, 10000),
                    new RoomSlotSpec(SlotKind.Terminal, "Монитор радиации", true, true, 10000),
                    new RoomSlotSpec(SlotKind.Locker, "Шкаф защиты", false, true, 4000),
                    new RoomSlotSpec(SlotKind.Crate, "Контейнер с топливными стержнями", false, false, 4000),
                    new RoomSlotSpec(SlotKind.Npc, "Дежурный инженер", false, true, 5000),
                },
                new RoomAtmosphere("reactor_hum", "Низкий гул реактора", "warning_red", "#FF6B5A", 50),
                new[] { "Реакторная «{0}»", "Энергоблок «{0}»", "Сердце станции «{0}»" }),
            new RoomTypeDefinition(
                "medbay",
                "Медотсек",
                RoomCategory.Medical,
                StationSizeClass.Medium,
                2,
                120,
                420,
                RoomFloorRule.Any,
                2,
                Array.Empty<string>(),
                new[]
                {
                    new RoomSlotSpec(SlotKind.MedicalScanner, "Медицинский сканер", true, true, 10000),
                    new RoomSlotSpec(SlotKind.Bed, "Койка медотсека", true, true, 10000),
                    new RoomSlotSpec(SlotKind.Npc, "Врач", true, true, 10000),
                    new RoomSlotSpec(SlotKind.Locker, "Шкаф с медикаментами", false, true, 7000),
                    new RoomSlotSpec(SlotKind.Terminal, "Терминал медотсека", false, true, 6000),
                    new RoomSlotSpec(SlotKind.Crate, "Ящик аптечек", false, false, 4000),
                },
                new RoomAtmosphere("medbay_beep", "Ровный писк мониторов", "clean_white", "#DFF6FF", 85),
                new[] { "Медотсек «{0}»", "Лазарет «{0}»", "Клиника «{0}»" }),
            new RoomTypeDefinition(
                "hydroponics",
                "Гидропоника / оранжерея",
                RoomCategory.Agriculture,
                StationSizeClass.Medium,
                2,
                120,
                420,
                RoomFloorRule.Any,
                2,
                Array.Empty<string>(),
                new[]
                {
                    new RoomSlotSpec(SlotKind.HydroponicBed, "Гидропонная грядка", true, true, 10000),
                    new RoomSlotSpec(SlotKind.HydroponicBed, "Гидропонная грядка", true, true, 10000),
                    new RoomSlotSpec(SlotKind.Terminal, "Пульт полива", false, true, 6000),
                    new RoomSlotSpec(SlotKind.Npc, "Агроном", false, true, 6000),
                    new RoomSlotSpec(SlotKind.Crate, "Ящик с рассадой", false, false, 5000),
                    new RoomSlotSpec(SlotKind.Locker, "Шкаф с удобрениями", false, true, 4000),
                },
                new RoomAtmosphere("greenhouse_drip", "Капель воды и шелест листвы", "grow_lamp", "#A8FF9E", 70),
                new[] { "Оранжерея «{0}»", "Гидропоника «{0}»", "Зелёный отсек «{0}»" }),
            new RoomTypeDefinition(
                "armory",
                "Оружейная / арсенал",
                RoomCategory.Security,
                StationSizeClass.Medium,
                2,
                120,
                420,
                RoomFloorRule.Any,
                1,
                new[] { "naval_police", "free_pirate" },
                new[]
                {
                    new RoomSlotSpec(SlotKind.Locker, "Оружейный шкаф", true, true, 10000),
                    new RoomSlotSpec(SlotKind.Terminal, "Терминал выдачи", true, true, 10000),
                    new RoomSlotSpec(SlotKind.Workbench, "Верстак оружейника", false, true, 5000),
                    new RoomSlotSpec(SlotKind.Crate, "Ящик боеприпасов", false, false, 7000),
                    new RoomSlotSpec(SlotKind.Npc, "Оружейник", false, true, 6000),
                },
                new RoomAtmosphere("armory_hum", "Гул вентиляции и щелчки затворов", "harsh_white", "#E6F0FF", 75),
                new[] { "Арсенал «{0}»", "Оружейная «{0}»", "Склад оружия «{0}»" }),
            new RoomTypeDefinition(
                "security_post",
                "Пост охраны / полиции",
                RoomCategory.Security,
                StationSizeClass.Medium,
                2,
                120,
                420,
                RoomFloorRule.Any,
                2,
                Array.Empty<string>(),
                new[]
                {
                    new RoomSlotSpec(SlotKind.SecurityDesk, "Пост охраны", true, true, 10000),
                    new RoomSlotSpec(SlotKind.Terminal, "Терминал розыска", true, true, 10000),
                    new RoomSlotSpec(SlotKind.Npc, "Сержант охраны", false, true, 8000),
                    new RoomSlotSpec(SlotKind.Turret, "Автотурель", false, true, 4000),
                    new RoomSlotSpec(SlotKind.Locker, "Шкаф с бронежилетами", false, true, 5000),
                    new RoomSlotSpec(SlotKind.Crate, "Ящик наручников", false, false, 3000),
                },
                new RoomAtmosphere("security_radio", "Радиопомехи и лязг брони", "cold_white", "#CFE4FF", 80),
                new[] { "Пост охраны «{0}»", "Полицейский участок «{0}»", "КПП «{0}»" }),
            new RoomTypeDefinition(
                "observatory",
                "Обсерватория",
                RoomCategory.Science,
                StationSizeClass.Large,
                3,
                220,
                640,
                RoomFloorRule.UpperOnly,
                1,
                new[] { "science_observatory", "order_monastery" },
                new[]
                {
                    new RoomSlotSpec(SlotKind.ObservationWindow, "Панорамный телескоп", true, true, 10000),
                    new RoomSlotSpec(SlotKind.Terminal, "Пульт наблюдений", true, true, 10000),
                    new RoomSlotSpec(SlotKind.Npc, "Астроном", false, true, 7000),
                    new RoomSlotSpec(SlotKind.Workbench, "Стол расчётов", false, true, 4000),
                    new RoomSlotSpec(SlotKind.Locker, "Шкаф с картами", false, true, 4000),
                },
                new RoomAtmosphere("observatory_whir", "Шёпот приводов купола", "starlight", "#B7C8FF", 35),
                new[] { "Обсерватория «{0}»", "Купол «{0}»", "Звёздный зал «{0}»" }),
            new RoomTypeDefinition(
                "casino_arcade",
                "Казино / аркада",
                RoomCategory.Leisure,
                StationSizeClass.Large,
                3,
                220,
                640,
                RoomFloorRule.Any,
                1,
                new[] { "coriolis_trade", "resort_hotel", "free_pirate" },
                new[]
                {
                    new RoomSlotSpec(SlotKind.GameTable, "Игровой стол", true, true, 10000),
                    new RoomSlotSpec(SlotKind.ArcadeCabinet, "Аркадный автомат", true, true, 10000),
                    new RoomSlotSpec(SlotKind.ArcadeCabinet, "Автомат «Archi-16»", false, true, 7000),
                    new RoomSlotSpec(SlotKind.GameTable, "Стол для ставок", false, true, 6000),
                    new RoomSlotSpec(SlotKind.Npc, "Крупье", false, true, 6000),
                    new RoomSlotSpec(SlotKind.VendingMachine, "Автомат с жетонами", false, true, 4000),
                },
                new RoomAtmosphere("casino_jingles", "Звон автоматов и костей", "neon_pink", "#FF6AD5", 90),
                new[] { "Казино «{0}»", "Аркада «{0}»", "Игорный зал «{0}»" }),
            new RoomTypeDefinition(
                "garage_rovers",
                "Гараж / роверы",
                RoomCategory.Garage,
                StationSizeClass.Large,
                3,
                220,
                640,
                RoomFloorRule.GroundOnly,
                1,
                new[] { "asteroid_mining", "orbital_industrial", "resort_hotel", "naval_police", "hydroponic_agri", "free_pirate", "coriolis_trade" },
                new[]
                {
                    new RoomSlotSpec(SlotKind.VehicleBay, "Стоянка ровера", true, true, 10000),
                    new RoomSlotSpec(SlotKind.Workbench, "Верстак механика", true, true, 10000),
                    new RoomSlotSpec(SlotKind.Terminal, "Зарядный терминал", true, true, 10000),
                    new RoomSlotSpec(SlotKind.Crate, "Ящик с шинами", false, false, 6000),
                    new RoomSlotSpec(SlotKind.Npc, "Механик", false, true, 6000),
                    new RoomSlotSpec(SlotKind.Locker, "Шкаф с ключами", false, true, 4000),
                },
                new RoomAtmosphere("garage_echo", "Эхо гаража и дрель", "amber_work", "#FFC978", 65),
                new[] { "Гараж «{0}»", "Роверный бокс «{0}»", "Депо «{0}»" }),
            new RoomTypeDefinition(
                "cargo_hold",
                "Склад / трюм",
                RoomCategory.Cargo,
                StationSizeClass.Large,
                3,
                220,
                640,
                RoomFloorRule.Any,
                2,
                Array.Empty<string>(),
                new[]
                {
                    new RoomSlotSpec(SlotKind.CargoRack, "Стеллаж с грузом", true, true, 10000),
                    new RoomSlotSpec(SlotKind.Crate, "Грузовой контейнер", true, false, 10000),
                    new RoomSlotSpec(SlotKind.Terminal, "Терминал склада", true, true, 10000),
                    new RoomSlotSpec(SlotKind.Crate, "Штабель ящиков", false, false, 8000),
                    new RoomSlotSpec(SlotKind.Npc, "Кладовщик", false, true, 5000),
                    new RoomSlotSpec(SlotKind.Locker, "Шкаф учёта", false, true, 4000),
                },
                new RoomAtmosphere("cargo_hum", "Гул погрузчиков и эхо", "dim_industrial", "#D9B070", 45),
                new[] { "Склад «{0}»", "Трюм «{0}»", "Пакгауз «{0}»" }),
            new RoomTypeDefinition(
                "vip_lounge",
                "VIP / люкс",
                RoomCategory.Luxury,
                StationSizeClass.Large,
                3,
                220,
                640,
                RoomFloorRule.UpperOnly,
                1,
                new[] { "resort_hotel", "coriolis_trade" },
                new[]
                {
                    new RoomSlotSpec(SlotKind.Npc, "Стюард", true, true, 10000),
                    new RoomSlotSpec(SlotKind.Bed, "Люкс-каюта", true, true, 10000),
                    new RoomSlotSpec(SlotKind.Locker, "Сейф для ценностей", true, true, 10000),
                    new RoomSlotSpec(SlotKind.ObservationWindow, "Панорамное окно", false, true, 8000),
                    new RoomSlotSpec(SlotKind.GameTable, "Стол для VIP-гостей", false, true, 5000),
                    new RoomSlotSpec(SlotKind.Terminal, "Консьерж-терминал", false, true, 5000),
                },
                new RoomAtmosphere("lounge_piano", "Мягкий джаз и звон бокалов", "gold_soft", "#FFD37A", 55),
                new[] { "VIP-салон «{0}»", "Люкс «{0}»", "Зал для гостей «{0}»" }),
            new RoomTypeDefinition(
                "maintenance_corridor",
                "Тех. коридор / вентиляция",
                RoomCategory.Technical,
                StationSizeClass.Small,
                1,
                70,
                230,
                RoomFloorRule.Any,
                0,
                Array.Empty<string>(),
                new[]
                {
                    new RoomSlotSpec(SlotKind.Sign, "Схема коммуникаций", true, false, 10000),
                    new RoomSlotSpec(SlotKind.Terminal, "Пульт вентиляции", false, true, 6000),
                    new RoomSlotSpec(SlotKind.Locker, "Шкаф с предохранителями", false, true, 5000),
                    new RoomSlotSpec(SlotKind.Crate, "Ящик с крепежом", false, false, 5000),
                    new RoomSlotSpec(SlotKind.Npc, "Техник-обходчик", false, true, 3000),
                },
                new RoomAtmosphere("vent_rattle", "Скрип вентиляции и капель", "flicker_cold", "#8FD3FF", 30),
                new[] { "Техкоридор «{0}»", "Вентиляция «{0}»", "Служебный проход «{0}»" }),
            new RoomTypeDefinition(
                "quarantine_bay",
                "Карантин / изолятор",
                RoomCategory.Quarantine,
                StationSizeClass.Medium,
                2,
                120,
                420,
                RoomFloorRule.Any,
                1,
                new[] { "science_observatory", "naval_police", "orbital_industrial" },
                new[]
                {
                    new RoomSlotSpec(SlotKind.QuarantinePod, "Изоляционная капсула", true, true, 10000),
                    new RoomSlotSpec(SlotKind.MedicalScanner, "Сканер карантина", true, true, 10000),
                    new RoomSlotSpec(SlotKind.Terminal, "Терминал карантина", true, true, 10000),
                    new RoomSlotSpec(SlotKind.Npc, "Врач-карантинщик", false, true, 6000),
                    new RoomSlotSpec(SlotKind.Locker, "Шкаф с защитными костюмами", false, true, 6000),
                    new RoomSlotSpec(SlotKind.Crate, "Ящик с пробами", false, false, 4000),
                },
                new RoomAtmosphere("quarantine_alarm", "Приглушённый сигнал тревоги", "biohazard_green", "#9BFF7A", 55),
                new[] { "Карантин «{0}»", "Изолятор «{0}»", "Санитарный шлюз «{0}»" }),
        };
    }

    private static IReadOnlyDictionary<string, StationTypeDefinition> BuildStationIndex()
    {
        var index = new Dictionary<string, StationTypeDefinition>(StringComparer.Ordinal);
        foreach (StationTypeDefinition definition in StationTypesValue)
        {
            index.Add(definition.Id, definition);
        }

        return index;
    }

    private static IReadOnlyDictionary<string, RoomTypeDefinition> BuildRoomIndex()
    {
        var index = new Dictionary<string, RoomTypeDefinition>(StringComparer.Ordinal);
        foreach (RoomTypeDefinition definition in RoomTypesValue)
        {
            index.Add(definition.Id, definition);
        }

        return index;
    }

    private static int ComputeTotalStationWeight()
    {
        int total = 0;
        foreach (StationTypeDefinition definition in StationTypesValue)
        {
            total += definition.SelectionWeight;
        }

        return total;
    }
}
