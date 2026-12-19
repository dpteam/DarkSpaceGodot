using System;
using System.Collections.Generic;
using DarkSpace.Core.StationGen;

namespace DarkSpace.Core.Station.Mega;

/// <summary>
/// Детерминированный каталог мега-станций: 59 типов комнат, профили 9 типов станций,
/// обязательные службы, темы палуб, допустимые якоря текущего хаба и шаблоны текстов.
/// </summary>
/// <remarks>
/// Каталог — чистые данные без обращений к движку, времени и случайности. Все идентификаторы —
/// стабильные ASCII-строки. Типы станций переиспользуются из <see cref="StationCatalog"/>
/// (<c>coriolis_trade</c>, <c>orbital_industrial</c>, …), чтобы мега-план и текущий генератор
/// говорили на одном языке.
/// </remarks>
public static class MegaStationCatalog
{
    private static readonly string[] None = Array.Empty<string>();

    private static readonly IReadOnlyList<MegaRoomDefinition> RoomsValue = BuildRooms();
    private static readonly IReadOnlyDictionary<MegaRoomKind, MegaRoomDefinition> ByKind = BuildKindIndex();
    private static readonly IReadOnlyDictionary<string, MegaRoomDefinition> ById = BuildIdIndex();
    private static readonly IReadOnlyList<MegaStationProfile> ProfilesValue = BuildProfiles();
    private static readonly IReadOnlyDictionary<string, MegaStationProfile> ProfileByType = BuildProfileIndex();

    /// <summary>Обязательные службы, которые присутствуют и достижимы от дока на каждой станции.</summary>
    public static IReadOnlyList<StationServiceKind> MandatoryServices { get; } = new[]
    {
        StationServiceKind.Dock,
        StationServiceKind.Market,
        StationServiceKind.Contracts,
        StationServiceKind.Food,
        StationServiceKind.Shipyard,
        StationServiceKind.Refuel,
        StationServiceKind.Medical,
        StationServiceKind.SaveNetwork,
        StationServiceKind.InfoNpc,
        StationServiceKind.Evacuation,
    };

    /// <summary>Служба → обязательный тип комнаты, который её гарантирует.</summary>
    public static IReadOnlyDictionary<StationServiceKind, MegaRoomKind> MandatoryServiceRooms { get; } =
        new Dictionary<StationServiceKind, MegaRoomKind>
        {
            [StationServiceKind.Dock] = MegaRoomKind.Dock,
            [StationServiceKind.Market] = MegaRoomKind.MarketHall,
            [StationServiceKind.Contracts] = MegaRoomKind.ContractOffice,
            [StationServiceKind.Food] = MegaRoomKind.Bar,
            [StationServiceKind.Shipyard] = MegaRoomKind.Shipyard,
            [StationServiceKind.Refuel] = MegaRoomKind.FuelDepot,
            [StationServiceKind.Medical] = MegaRoomKind.Medbay,
            [StationServiceKind.SaveNetwork] = MegaRoomKind.CommsHub,
            [StationServiceKind.InfoNpc] = MegaRoomKind.Concourse,
            [StationServiceKind.Evacuation] = MegaRoomKind.EscapeBay,
        };

    /// <summary>Типы комнат, которые создаются только как тайные (скрытые) помещения.</summary>
    public static IReadOnlyList<MegaRoomKind> HiddenOnlyRooms { get; } = new[]
    {
        MegaRoomKind.HiddenVault,
        MegaRoomKind.HiddenAlcove,
        MegaRoomKind.ForgottenLab,
        MegaRoomKind.SecretMerchantStall,
        MegaRoomKind.HiddenLounge,
        MegaRoomKind.SecretShrine,
        MegaRoomKind.VentChamber,
    };

    /// <summary>Служба → тип комнаты, который её предоставляет (для проверки покрытия служб по тиру).</summary>
    public static IReadOnlyDictionary<StationServiceKind, MegaRoomKind> ServiceRoomKinds { get; } =
        new Dictionary<StationServiceKind, MegaRoomKind>
        {
            [StationServiceKind.Dock] = MegaRoomKind.Dock,
            [StationServiceKind.Market] = MegaRoomKind.MarketHall,
            [StationServiceKind.Contracts] = MegaRoomKind.ContractOffice,
            [StationServiceKind.Food] = MegaRoomKind.Bar,
            [StationServiceKind.Shipyard] = MegaRoomKind.Shipyard,
            [StationServiceKind.Refuel] = MegaRoomKind.FuelDepot,
            [StationServiceKind.Medical] = MegaRoomKind.Medbay,
            [StationServiceKind.SaveNetwork] = MegaRoomKind.CommsHub,
            [StationServiceKind.InfoNpc] = MegaRoomKind.Concourse,
            [StationServiceKind.Evacuation] = MegaRoomKind.EscapeBay,
            [StationServiceKind.Chapel] = MegaRoomKind.Chapel,
            [StationServiceKind.Lodging] = MegaRoomKind.CrewQuarters,
            [StationServiceKind.Arcade] = MegaRoomKind.Arcade,
            [StationServiceKind.Karaoke] = MegaRoomKind.KaraokeLounge,
            [StationServiceKind.Hydroponics] = MegaRoomKind.HydroponicsGarden,
            [StationServiceKind.Observatory] = MegaRoomKind.Observatory,
            [StationServiceKind.Engineering] = MegaRoomKind.EngineeringBay,
            [StationServiceKind.Reactor] = MegaRoomKind.ReactorCore,
            [StationServiceKind.Cargo] = MegaRoomKind.CargoHold,
            [StationServiceKind.Security] = MegaRoomKind.SecurityPost,
            [StationServiceKind.Armory] = MegaRoomKind.Armory,
            [StationServiceKind.Administration] = MegaRoomKind.AdministrationOffice,
            [StationServiceKind.Garage] = MegaRoomKind.Garage,
            [StationServiceKind.Smuggling] = MegaRoomKind.SmugglerDen,
            [StationServiceKind.Quarantine] = MegaRoomKind.QuarantineBay,
            [StationServiceKind.Research] = MegaRoomKind.ResearchLab,
            [StationServiceKind.BountyBoard] = MegaRoomKind.BountyOffice,
            [StationServiceKind.Storage] = MegaRoomKind.StorageVault,
            [StationServiceKind.ShipMarket] = MegaRoomKind.ShipDealer,
        };

    // Дополнительные службы по тиру: крупная станция обязана иметь инженерию, склады, охрану,
    // реактор, науку, сады и развлечения — «больше служб» без поломки базового контракта.
    private static readonly (StationServiceKind Service, int MinCount)[][] TierExtraServices =
    {
        new[] { (StationServiceKind.Lodging, 2), (StationServiceKind.Engineering, 1) },
        new[]
        {
            (StationServiceKind.Lodging, 2), (StationServiceKind.Engineering, 1), (StationServiceKind.Cargo, 2),
            (StationServiceKind.Administration, 1), (StationServiceKind.Security, 1), (StationServiceKind.Storage, 1),
        },
        new[]
        {
            (StationServiceKind.Lodging, 3), (StationServiceKind.Engineering, 2), (StationServiceKind.Cargo, 2),
            (StationServiceKind.Administration, 1), (StationServiceKind.Security, 2), (StationServiceKind.Storage, 2),
            (StationServiceKind.Reactor, 1), (StationServiceKind.Research, 2), (StationServiceKind.Hydroponics, 2),
            (StationServiceKind.Chapel, 1), (StationServiceKind.Garage, 1), (StationServiceKind.Arcade, 2),
        },
        new[]
        {
            (StationServiceKind.Lodging, 4), (StationServiceKind.Engineering, 3), (StationServiceKind.Cargo, 3),
            (StationServiceKind.Administration, 2), (StationServiceKind.Security, 3), (StationServiceKind.Storage, 3),
            (StationServiceKind.Reactor, 2), (StationServiceKind.Research, 3), (StationServiceKind.Hydroponics, 3),
            (StationServiceKind.Chapel, 1), (StationServiceKind.Garage, 2), (StationServiceKind.Arcade, 2),
            (StationServiceKind.Karaoke, 2), (StationServiceKind.Medical, 2), (StationServiceKind.Food, 2),
            (StationServiceKind.Market, 2), (StationServiceKind.Armory, 1), (StationServiceKind.BountyBoard, 1),
            (StationServiceKind.ShipMarket, 1), (StationServiceKind.Quarantine, 1), (StationServiceKind.Observatory, 1),
        },
    };

    // Крупные залы/галереи по тиру: «шире, выше, вместительнее» на уровне данных плана.
    private static readonly (MegaRoomKind Kind, int MinCount)[][] TierHallRooms =
    {
        new[] { (MegaRoomKind.GrandAtrium, 1) },
        new[] { (MegaRoomKind.GrandAtrium, 1), (MegaRoomKind.Promenade, 1) },
        new[] { (MegaRoomKind.GrandAtrium, 2), (MegaRoomKind.Promenade, 2), (MegaRoomKind.BanquetHall, 1) },
        new[]
        {
            (MegaRoomKind.GrandAtrium, 3), (MegaRoomKind.Promenade, 4),
            (MegaRoomKind.BanquetHall, 2), (MegaRoomKind.CargoTerminal, 2),
        },
    };

    /// <summary>
    /// Дополнительные комнаты служб, гарантированные тиром (сверх <see cref="MandatoryServices"/>),
    /// с учётом допустимости типа комнаты на данном типе станции.
    /// </summary>
    /// <param name="tier">Тир масштаба станции.</param>
    /// <param name="stationTypeId">Идентификатор типа станции из <see cref="StationCatalog"/>.</param>
    public static IReadOnlyList<MegaRequiredRoom> ExtraServiceRooms(MegaStationTier tier, string stationTypeId)
    {
        ArgumentNullException.ThrowIfNull(stationTypeId);
        int index = Math.Clamp((int)tier, 0, TierExtraServices.Length - 1);
        (StationServiceKind Service, int MinCount)[] table = TierExtraServices[index];
        var result = new List<MegaRequiredRoom>(table.Length);
        for (int i = 0; i < table.Length; i++)
        {
            if (!ServiceRoomKinds.TryGetValue(table[i].Service, out MegaRoomKind kind))
            {
                continue;
            }

            MegaRoomDefinition definition = GetRoom(kind);
            if (definition.HiddenOnly || !IsRoomAllowedOnStation(definition, stationTypeId))
            {
                continue;
            }

            result.Add(new MegaRequiredRoom(kind, table[i].MinCount));
        }

        return result;
    }

    /// <summary>
    /// Гарантированные крупные залы/галереи по тиру (с учётом допустимости типа комнаты на станции).
    /// </summary>
    /// <param name="tier">Тир масштаба станции.</param>
    /// <param name="stationTypeId">Идентификатор типа станции из <see cref="StationCatalog"/>.</param>
    public static IReadOnlyList<MegaRequiredRoom> HallRooms(MegaStationTier tier, string stationTypeId)
    {
        ArgumentNullException.ThrowIfNull(stationTypeId);
        int index = Math.Clamp((int)tier, 0, TierHallRooms.Length - 1);
        (MegaRoomKind Kind, int MinCount)[] table = TierHallRooms[index];
        var result = new List<MegaRequiredRoom>(table.Length);
        for (int i = 0; i < table.Length; i++)
        {
            MegaRoomDefinition definition = GetRoom(table[i].Kind);
            if (definition.HiddenOnly || !IsRoomAllowedOnStation(definition, stationTypeId))
            {
                continue;
            }

            result.Add(new MegaRequiredRoom(table[i].Kind, table[i].MinCount));
        }

        return result;
    }

    /// <summary>Высота потолка комнаты в метрах: залы выше, технические ниши ниже.</summary>
    /// <param name="definition">Описание комнаты.</param>
    public static double CeilingMetersFor(MegaRoomDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        return definition.Kind switch
        {
            MegaRoomKind.GrandAtrium => 7.2,
            MegaRoomKind.BanquetHall => 6.8,
            MegaRoomKind.CargoTerminal => 6.8,
            MegaRoomKind.Promenade => 6.2,
            _ => definition.SizeWeight switch
            {
                1 => 3.6,
                2 => 5.0,
                _ => 6.4,
            },
        };
    }

    /// <summary>Истина для крупных залов/галерей с увеличенной площадью и высоким потолком.</summary>
    /// <param name="kind">Тип комнаты.</param>
    public static bool IsGrandHall(MegaRoomKind kind)
        => kind is MegaRoomKind.GrandAtrium or MegaRoomKind.Promenade or MegaRoomKind.BanquetHall
            or MegaRoomKind.CargoTerminal;

    /// <summary>Идентификаторы интерактивов текущего 3D-хаба, на которые можно ссылаться через слоты.</summary>
    public static IReadOnlyList<string> KnownHubInteractableIds { get; } = new[]
    {
        "mission_terminal",
        "refuel_kiosk",
        "boarding_gate",
        "arcade_terminal",
        "jukebox",
        "shipyard_terminal",
        "save_altar",
        "save_terminal",
        "save_bunk",
        "npc:clerk",
        "npc:monk",
        "npc:confessor",
        "npc:bartender",
        "npc:engineer",
        "npc:passenger",
        "npc:station_ai",
    };

    /// <summary>Все типы комнат каталога (59).</summary>
    public static IReadOnlyList<MegaRoomDefinition> Rooms => RoomsValue;

    /// <summary>Все профили типов станций (9, по одному на тип <see cref="StationCatalog"/>).</summary>
    public static IReadOnlyList<MegaStationProfile> Profiles => ProfilesValue;

    /// <summary>Находит описание комнаты по типу.</summary>
    /// <param name="kind">Тип комнаты.</param>
    /// <returns>Описание комнаты.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если тип отсутствует в каталоге.</exception>
    public static MegaRoomDefinition GetRoom(MegaRoomKind kind)
        => ByKind.TryGetValue(kind, out MegaRoomDefinition? definition)
            ? definition
            : throw new ArgumentOutOfRangeException(nameof(kind), kind, "Неизвестный тип комнаты мега-станции.");

    /// <summary>Пытается найти описание комнаты по типу.</summary>
    /// <param name="kind">Тип комнаты.</param>
    /// <param name="definition">Найденное описание или <see langword="null"/>.</param>
    public static bool TryGetRoom(MegaRoomKind kind, out MegaRoomDefinition? definition)
        => ByKind.TryGetValue(kind, out definition);

    /// <summary>Находит описание комнаты по стабильному ASCII-идентификатору.</summary>
    /// <param name="id">Идентификатор комнаты.</param>
    /// <returns>Описание или <see langword="null"/>.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="id"/> равен <see langword="null"/>.</exception>
    public static MegaRoomDefinition? FindRoomById(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        return ById.TryGetValue(id, out MegaRoomDefinition? definition) ? definition : null;
    }

    /// <summary>Находит профиль типа станции по идентификатору из <see cref="StationCatalog"/>.</summary>
    /// <param name="stationTypeId">Идентификатор типа станции.</param>
    /// <returns>Профиль или <see langword="null"/>.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="stationTypeId"/> равен <see langword="null"/>.</exception>
    public static MegaStationProfile? FindProfile(string stationTypeId)
    {
        ArgumentNullException.ThrowIfNull(stationTypeId);
        return ProfileByType.TryGetValue(stationTypeId, out MegaStationProfile? profile) ? profile : null;
    }

    /// <summary>Проверяет, разрешена ли комната данного типа на станции указанного типа.</summary>
    /// <param name="definition">Описание комнаты.</param>
    /// <param name="stationTypeId">Идентификатор типа станции.</param>
    public static bool IsRoomAllowedOnStation(MegaRoomDefinition definition, string stationTypeId)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(stationTypeId);
        if (definition.AllowedStationTypes.Count == 0)
        {
            return true;
        }

        for (int i = 0; i < definition.AllowedStationTypes.Count; i++)
        {
            if (string.Equals(definition.AllowedStationTypes[i], stationTypeId, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Возвращает вес комнаты для добора с учётом профиля типа станции.</summary>
    /// <param name="stationTypeId">Идентификатор типа станции.</param>
    /// <param name="definition">Описание комнаты.</param>
    public static int FillWeight(string stationTypeId, MegaRoomDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        MegaStationProfile? profile = FindProfile(stationTypeId);
        if (profile is not null)
        {
            for (int i = 0; i < profile.PreferredRooms.Count; i++)
            {
                MegaRoomWeight weight = profile.PreferredRooms[i];
                if (weight.Kind == definition.Kind)
                {
                    return Math.Max(0, weight.Weight);
                }
            }
        }

        return definition.BaseWeight;
    }

    /// <summary>
    /// Возвращает множитель совместимости категории комнаты с темой палубы (в процентах, 100 = нейтрально).
    /// </summary>
    /// <param name="theme">Тема палубы.</param>
    /// <param name="category">Категория комнаты.</param>
    public static int ThemeAffinityPercent(StationDeckTheme theme, StationRoomCategory category)
    {
        if (IsPrimaryThemeCategory(theme, category))
        {
            return 300;
        }

        if (IsSecondaryThemeCategory(theme, category))
        {
            return 160;
        }

        if (theme == StationDeckTheme.Technical || category == StationRoomCategory.Technical
            || category == StationRoomCategory.Transit || category == StationRoomCategory.Secret)
        {
            return 100;
        }

        return 45;
    }

    private static bool IsPrimaryThemeCategory(StationDeckTheme theme, StationRoomCategory category)
        => theme switch
        {
            StationDeckTheme.Ground => category is StationRoomCategory.Dock or StationRoomCategory.Concourse,
            StationDeckTheme.Commercial => category is StationRoomCategory.Commercial or StationRoomCategory.Food,
            StationDeckTheme.Residential => category is StationRoomCategory.Habitation,
            StationDeckTheme.Industrial => category is StationRoomCategory.Industrial or StationRoomCategory.Cargo,
            StationDeckTheme.Engineering => category is StationRoomCategory.Engineering or StationRoomCategory.Power,
            StationDeckTheme.Command => category is StationRoomCategory.Administration or StationRoomCategory.Security,
            StationDeckTheme.Medical => category is StationRoomCategory.Medical or StationRoomCategory.Quarantine,
            StationDeckTheme.Leisure => category is StationRoomCategory.Leisure or StationRoomCategory.Luxury,
            StationDeckTheme.Sacred => category is StationRoomCategory.Sacred,
            StationDeckTheme.Science => category is StationRoomCategory.Science,
            StationDeckTheme.Cargo => category is StationRoomCategory.Cargo or StationRoomCategory.Garage,
            StationDeckTheme.Hydroponics => category is StationRoomCategory.Agriculture,
            StationDeckTheme.Security => category is StationRoomCategory.Security,
            _ => false,
        };

    private static bool IsSecondaryThemeCategory(StationDeckTheme theme, StationRoomCategory category)
        => theme switch
        {
            StationDeckTheme.Ground => category is StationRoomCategory.Commercial or StationRoomCategory.Food
                or StationRoomCategory.Administration or StationRoomCategory.Cargo or StationRoomCategory.Security,
            StationDeckTheme.Commercial => category is StationRoomCategory.Concourse or StationRoomCategory.Luxury
                or StationRoomCategory.Administration,
            StationDeckTheme.Residential => category is StationRoomCategory.Medical or StationRoomCategory.Food
                or StationRoomCategory.Leisure or StationRoomCategory.Sacred,
            StationDeckTheme.Industrial => category is StationRoomCategory.Engineering or StationRoomCategory.Power
                or StationRoomCategory.Shipyard,
            StationDeckTheme.Engineering => category is StationRoomCategory.Industrial or StationRoomCategory.Technical,
            StationDeckTheme.Command => category is StationRoomCategory.Concourse or StationRoomCategory.Science,
            StationDeckTheme.Medical => category is StationRoomCategory.Habitation or StationRoomCategory.Science,
            StationDeckTheme.Leisure => category is StationRoomCategory.Concourse or StationRoomCategory.Food
                or StationRoomCategory.Habitation,
            StationDeckTheme.Sacred => category is StationRoomCategory.Habitation or StationRoomCategory.Science
                or StationRoomCategory.Concourse,
            StationDeckTheme.Science => category is StationRoomCategory.Medical or StationRoomCategory.Luxury
                or StationRoomCategory.Administration,
            StationDeckTheme.Cargo => category is StationRoomCategory.Dock or StationRoomCategory.Engineering
                or StationRoomCategory.Shipyard,
            StationDeckTheme.Hydroponics => category is StationRoomCategory.Cargo or StationRoomCategory.Science
                or StationRoomCategory.Medical,
            StationDeckTheme.Security => category is StationRoomCategory.Administration or StationRoomCategory.Cargo
                or StationRoomCategory.Dock,
            _ => false,
        };

    private static MegaSlotSpec Req(SlotKind kind, string label, string hub = "")
        => new(kind, label, true, 10000, hub);

    private static MegaSlotSpec Opt(SlotKind kind, string label, int chance, string hub = "")
        => new(kind, label, true, chance, hub);

    private static MegaSlotSpec Deco(SlotKind kind, string label, int chance)
        => new(kind, label, false, chance, "");
    private static MegaRoomDefinition R(
        MegaRoomKind kind,
        string id,
        string displayName,
        StationRoomCategory category,
        StationServiceKind? service,
        int sizeWeight,
        RoomFloorRule floorRule,
        int maxPerStation,
        int baseWeight,
        bool hiddenOnly,
        string[] allowed,
        MegaSlotSpec[] slots,
        string[] signs,
        string description,
        string sound,
        string lightHex,
        int lightLevel,
        string iconKey)
        => new(
            kind,
            id,
            displayName,
            category,
            service,
            sizeWeight,
            floorRule,
            maxPerStation,
            baseWeight,
            hiddenOnly,
            allowed,
            slots,
            signs,
            description,
            sound,
            lightHex,
            lightLevel,
            iconKey);

    private static IReadOnlyList<MegaRoomDefinition> BuildRooms()
    {
        return new[]
        {
            R(MegaRoomKind.Concourse, "concourse", "Конкорс / зал ожидания", StationRoomCategory.Concourse,
                StationServiceKind.InfoNpc, 3, RoomFloorRule.GroundOnly, 1, 4, false, None,
                new[]
                {
                    Req(SlotKind.Npc, "Дежурный по залу", "npc:passenger"),
                    Req(SlotKind.Terminal, "Информационное табло"),
                    Req(SlotKind.Sign, "Вывеска конкорса"),
                    Opt(SlotKind.Terminal, "Терминал сохранения", 7000, "save_terminal"),
                    Opt(SlotKind.VendingMachine, "Автомат с напитками", 6000),
                    Opt(SlotKind.Npc, "Пассажир с чемоданом", 5000, "npc:passenger"),
                },
                new[] { "Конкорс «{0}»", "Главный холл «{0}»", "Зал ожидания «{0}»" },
                "Сердце станции: табло рейсов, указатели и вечная очередь за печатью.",
                "hum_concourse", "#FFD9A0", 75, "info"),
            R(MegaRoomKind.Atrium, "atrium", "Атриум / площадь", StationRoomCategory.Concourse,
                null, 3, RoomFloorRule.Any, 12, 4, false, None,
                new[]
                {
                    Req(SlotKind.Sign, "Схема палубы"),
                    Opt(SlotKind.Npc, "Горожане", 6000),
                    Opt(SlotKind.VendingMachine, "Кофейный автомат", 5000),
                    Opt(SlotKind.ObservationWindow, "Панорамный купол", 4000),
                },
                new[] { "Атриум «{0}»", "Площадь «{0}»", "Ярус «{0}»" },
                "Открытая площадка с указателями и вечно спешащими прохожими.",
                "atrium_echo", "#BFD8FF", 65, "concourse"),
            R(MegaRoomKind.TransitHub, "transit_hub", "Транзитный узел", StationRoomCategory.Transit,
                null, 2, RoomFloorRule.Any, 0, 0, false, None,
                new[]
                {
                    Req(SlotKind.Sign, "Указатель палуб"),
                    Req(SlotKind.Terminal, "Терминал маршрутов"),
                    Opt(SlotKind.Npc, "Диспетчер лифтов", 4000),
                    Opt(SlotKind.Locker, "Камера хранения", 3000),
                },
                new[] { "Транзитный узел «{0}»", "Лифтовый холл «{0}»", "Пересадочная «{0}»" },
                "Узел лифтов, лестниц и грузовых подъёмников между палубами.",
                "lift_hum", "#A8D8FF", 70, "transit"),
            R(MegaRoomKind.Dock, "dock", "Док / причал", StationRoomCategory.Dock,
                StationServiceKind.Dock, 3, RoomFloorRule.GroundOnly, 1, 3, false, None,
                new[]
                {
                    Req(SlotKind.Terminal, "Стыковочный шлюз", "boarding_gate"),
                    Req(SlotKind.Terminal, "Стыковочный терминал"),
                    Req(SlotKind.Npc, "Диспетчер дока"),
                    Req(SlotKind.Sign, "Табло причала"),
                    Opt(SlotKind.Crate, "Грузовой контейнер", 7000),
                    Opt(SlotKind.FuelKiosk, "Заправочный пилон", 4000),
                },
                new[] { "Док «{0}»", "Причал «{0}»", "Стыковочный узел «{0}»" },
                "Причалы, стыковочные захваты и выход к кораблю.",
                "dock_clamps", "#FFB347", 65, "dock"),
            R(MegaRoomKind.EscapeBay, "escape_bay", "Аварийный шлюз / капсулы", StationRoomCategory.Dock,
                StationServiceKind.Evacuation, 2, RoomFloorRule.Any, 6, 2, false, None,
                new[]
                {
                    Req(SlotKind.Terminal, "Пульт эвакуации"),
                    Req(SlotKind.Sign, "Схема эвакуации"),
                    Opt(SlotKind.Locker, "Аварийный шкафчик", 6000),
                    Opt(SlotKind.Npc, "Техник шлюза", 4000),
                },
                new[] { "Аварийный шлюз «{0}»", "Спасательный пост «{0}»", "Капсульная «{0}»" },
                "Спасательные капсулы и аварийный выход; всегда на главной палубе и ближе к верху.",
                "airlock_cycle", "#9FD8FF", 60, "evacuation"),
            R(MegaRoomKind.Airlock, "airlock", "Шлюз / ангар", StationRoomCategory.Dock,
                null, 3, RoomFloorRule.GroundOnly, 6, 4, false, None,
                new[]
                {
                    Req(SlotKind.Terminal, "Шлюзовой терминал"),
                    Req(SlotKind.Sign, "Табло шлюза"),
                    Opt(SlotKind.Crate, "Грузовой поддон", 6000),
                    Opt(SlotKind.Npc, "Техник шлюза", 5000),
                    Opt(SlotKind.Locker, "Аварийный шкафчик", 5000),
                },
                new[] { "Шлюз «{0}»", "Ангар «{0}»", "Стыковочный шлюз «{0}»" },
                "Дополнительные створы, грузовые платформы и техники в оранжевых жилетах.",
                "airlock_cycle", "#9FD8FF", 60, "dock"),
            R(MegaRoomKind.MarketHall, "market_hall", "Рынок / торговый ряд", StationRoomCategory.Commercial,
                StationServiceKind.Market, 3, RoomFloorRule.Any, 14, 5, false, None,
                new[]
                {
                    Req(SlotKind.MarketStall, "Торговый ряд"),
                    Req(SlotKind.Terminal, "Табло котировок"),
                    Req(SlotKind.Npc, "Торговец"),
                    Opt(SlotKind.MarketStall, "Лоток менялы", 7000),
                    Opt(SlotKind.Crate, "Ящик с товаром", 7000),
                    Opt(SlotKind.VendingMachine, "Автомат с расходниками", 4000),
                },
                new[] { "Рынок «{0}»", "Торговый ряд «{0}»", "Барахолка «{0}»" },
                "Лавки, лотки и гомон торга; в дальних рядах продают то, что не показывают в каталоге.",
                "market_crowd", "#FF7EDB", 80, "market"),
            R(MegaRoomKind.ContractOffice, "contract_office", "Канцелярия контрактов", StationRoomCategory.Administration,
                StationServiceKind.Contracts, 2, RoomFloorRule.Any, 1, 4, false, None,
                new[]
                {
                    Req(SlotKind.ContractBoard, "Доска контрактов", "mission_terminal"),
                    Req(SlotKind.Terminal, "Терминал контрактов", "mission_terminal"),
                    Req(SlotKind.Npc, "Клерк контрактов", "npc:clerk"),
                    Opt(SlotKind.Locker, "Архив заявок", 5000),
                    Opt(SlotKind.Crate, "Ящик с бланками", 4000),
                },
                new[] { "Канцелярия «{0}»", "Бюро контрактов «{0}»", "Окно приёма «{0}»" },
                "Окна приёма, доска заявок и клерк, который знает, где вы были в прошлый четверг.",
                "office_murmur", "#DCEBFF", 70, "contracts"),
            R(MegaRoomKind.AdministrationOffice, "admin_office", "Администрация станции", StationRoomCategory.Administration,
                StationServiceKind.Administration, 2, RoomFloorRule.Any, 6, 3, false, None,
                new[]
                {
                    Req(SlotKind.Terminal, "Пульт управления"),
                    Req(SlotKind.Npc, "Чиновник"),
                    Opt(SlotKind.Locker, "Сейф с печатями", 5000),
                    Opt(SlotKind.Sign, "Портрет Архитектора", 6000),
                },
                new[] { "Администрация «{0}»", "Управа «{0}»", "Кабинет «{0}»" },
                "Кабинеты, печати, очереди и документы, без которых лифт не поедет.",
                "office_murmur", "#E6ECFF", 70, "admin"),
            R(MegaRoomKind.Customs, "customs", "Таможня и контроль", StationRoomCategory.Administration,
                StationServiceKind.Administration, 2, RoomFloorRule.GroundOnly, 4, 2, false, new[] { "naval_police", "coriolis_trade", "orbital_industrial", "resort_hotel", "free_pirate" },
                new[]
                {
                    Req(SlotKind.SecurityDesk, "Стойка досмотра"),
                    Req(SlotKind.Terminal, "Терминал деклараций"),
                    Opt(SlotKind.Npc, "Таможенник", 7000),
                    Opt(SlotKind.Crate, "Конфискованный груз", 5000),
                },
                new[] { "Таможня «{0}»", "Контроль «{0}»", "Досмотр «{0}»" },
                "Стойки досмотра и конфискат; здесь лучше не шутить про «забытый» ящик.",
                "office_murmur", "#DCEBFF", 75, "admin"),
            R(MegaRoomKind.BountyOffice, "bounty_office", "Бюро розыска и наград", StationRoomCategory.Security,
                StationServiceKind.BountyBoard, 2, RoomFloorRule.Any, 3, 2, false, None,
                new[]
                {
                    Req(SlotKind.Terminal, "Доска розыска"),
                    Req(SlotKind.Npc, "Охотник за головами"),
                    Opt(SlotKind.SecurityDesk, "Стойка регистрации", 6000),
                },
                new[] { "Бюро розыска «{0}»", "Доска наград «{0}»", "Охотничья «{0}»" },
                "Портреты должников, награды и очередь желающих сдать кого-нибудь за кредиты.",
                "security_radio", "#CFE4FF", 70, "bounty"),
            R(MegaRoomKind.Bar, "bar", "Бар / буфет", StationRoomCategory.Food,
                StationServiceKind.Food, 2, RoomFloorRule.Any, 10, 5, false, None,
                new[]
                {
                    Req(SlotKind.Npc, "Бармен", "npc:bartender"),
                    Req(SlotKind.Terminal, "Меню буфета"),
                    Opt(SlotKind.GameTable, "Стол с картами", 5000),
                    Opt(SlotKind.ArcadeCabinet, "Музыкальный автомат", 5000, "jukebox"),
                    Opt(SlotKind.Locker, "Камера хранения", 3000),
                    Opt(SlotKind.VendingMachine, "Кофейный автомат", 6000),
                },
                new[] { "Буфет «{0}»", "Бар «{0}»", "Столовая «{0}»" },
                "Стойка, компот и главный источник слухов о тёмных углах станции.",
                "bar_chatter", "#FFC06A", 65, "food"),
            R(MegaRoomKind.Canteen, "canteen", "Столовая", StationRoomCategory.Food,
                StationServiceKind.Food, 2, RoomFloorRule.Any, 10, 3, false, None,
                new[]
                {
                    Req(SlotKind.Npc, "Повар"),
                    Req(SlotKind.Terminal, "Меню раздачи"),
                    Opt(SlotKind.VendingMachine, "Автомат с пайками", 6000),
                    Opt(SlotKind.GameTable, "Длинный стол", 5000),
                },
                new[] { "Столовая «{0}»", "Камбуз «{0}»", "Раздача «{0}»" },
                "Длинные столы, подносы и борщ, который здесь называют «орбитальным».",
                "bar_chatter", "#FFD08A", 70, "food"),
            R(MegaRoomKind.Shipyard, "shipyard", "Верфь / ремонтный док", StationRoomCategory.Shipyard,
                StationServiceKind.Shipyard, 3, RoomFloorRule.GroundOnly, 1, 4, false, None,
                new[]
                {
                    Req(SlotKind.Terminal, "Терминал верфи", "shipyard_terminal"),
                    Req(SlotKind.Workbench, "Верстак ремонтника"),
                    Req(SlotKind.Npc, "Инженер-снабженец", "npc:engineer"),
                    Opt(SlotKind.Fabricator, "Фабрикатор деталей", 7000),
                    Opt(SlotKind.VehicleBay, "Ремонтный стапель", 6000),
                    Opt(SlotKind.Crate, "Ящик с запчастями", 7000),
                },
                new[] { "Верфь «{0}»", "Ремонтный док «{0}»", "Стапель «{0}»" },
                "Стапели, сварочные искры и вечное «ваш корпус ещё в очереди».",
                "engineering_clatter", "#FFE08A", 70, "shipyard"),
            R(MegaRoomKind.FuelDepot, "fuel_depot", "Топливный склад / заправка", StationRoomCategory.Shipyard,
                StationServiceKind.Refuel, 2, RoomFloorRule.GroundOnly, 1, 3, false, None,
                new[]
                {
                    Req(SlotKind.FuelKiosk, "Терминал заправки", "refuel_kiosk"),
                    Req(SlotKind.Terminal, "Пульт топливных линий"),
                    Opt(SlotKind.Npc, "Заправщик", 6000),
                    Opt(SlotKind.Locker, "Шкаф с фильтрами", 5000),
                },
                new[] { "Топливный склад «{0}»", "Заправка «{0}»", "Бак «{0}»" },
                "Топливные линии, тяжёлый запах и очередь кораблей у пилонов.",
                "fuel_pump", "#FFB86B", 65, "refuel"),
            R(MegaRoomKind.ShipDealer, "ship_dealer", "Корабельный рынок", StationRoomCategory.Shipyard,
                StationServiceKind.ShipMarket, 3, RoomFloorRule.GroundOnly, 3, 2, false, None,
                new[]
                {
                    Req(SlotKind.Terminal, "Терминал продаж"),
                    Req(SlotKind.Npc, "Корабельный дилер"),
                    Opt(SlotKind.ObservationWindow, "Витрина корпусов", 6000),
                    Opt(SlotKind.Locker, "Сейф с документами", 4000),
                },
                new[] { "Корабельный рынок «{0}»", "Салон «{0}»", "Дилерская «{0}»" },
                "Голо-витрины корпусов, кредитные калькуляторы и запах новой обшивки.",
                "showroom_hum", "#FFE0B0", 70, "ship_market"),
            R(MegaRoomKind.Medbay, "medbay", "Медблок", StationRoomCategory.Medical,
                StationServiceKind.Medical, 2, RoomFloorRule.Any, 10, 3, false, None,
                new[]
                {
                    Req(SlotKind.MedicalScanner, "Медицинский сканер"),
                    Req(SlotKind.Bed, "Койка медотсека"),
                    Req(SlotKind.Npc, "Врач"),
                    Opt(SlotKind.Locker, "Шкаф с медикаментами", 7000),
                    Opt(SlotKind.Terminal, "Терминал медотсека", 6000),
                    Opt(SlotKind.Crate, "Ящик аптечек", 4000),
                },
                new[] { "Медблок «{0}»", "Лазарет «{0}»", "Клиника «{0}»" },
                "Сканеры, койки и ровный писк мониторов; здесь штопают и людей, и репутацию.",
                "medbay_beep", "#DFF6FF", 85, "medical"),
            R(MegaRoomKind.Pharmacy, "pharmacy", "Аптека", StationRoomCategory.Medical,
                StationServiceKind.Medical, 1, RoomFloorRule.Any, 8, 2, false, None,
                new[]
                {
                    Req(SlotKind.Npc, "Фармацевт"),
                    Req(SlotKind.Terminal, "Каталог препаратов"),
                    Opt(SlotKind.Locker, "Шкаф с препаратами", 7000),
                },
                new[] { "Аптека «{0}»", "Зелёная аптека «{0}»", "Аптечный киоск «{0}»" },
                "Витражные шкафы с ампулами и очередь за «чем-нибудь от всего».",
                "medbay_beep", "#D8FFE8", 80, "medical"),
            R(MegaRoomKind.QuarantineBay, "quarantine_bay", "Карантин / изолятор", StationRoomCategory.Quarantine,
                StationServiceKind.Quarantine, 2, RoomFloorRule.Any, 3, 1, false, new[] { "science_observatory", "naval_police", "orbital_industrial" },
                new[]
                {
                    Req(SlotKind.QuarantinePod, "Изоляционная капсула"),
                    Req(SlotKind.MedicalScanner, "Сканер карантина"),
                    Req(SlotKind.Terminal, "Терминал карантина"),
                    Opt(SlotKind.Npc, "Врач-карантинщик", 6000),
                    Opt(SlotKind.Locker, "Шкаф с защитными костюмами", 6000),
                },
                new[] { "Карантин «{0}»", "Изолятор «{0}»", "Санитарный шлюз «{0}»" },
                "Стеклянные капсулы, мигающий зелёный сигнал и табличка «не кормить».",
                "quarantine_alarm", "#9BFF7A", 55, "quarantine"),
            R(MegaRoomKind.CommsHub, "comms_hub", "Узел связи и сохранения", StationRoomCategory.Technical,
                StationServiceKind.SaveNetwork, 2, RoomFloorRule.Any, 1, 3, false, None,
                new[]
                {
                    Req(SlotKind.Terminal, "Терминал сохранения", "save_terminal"),
                    Req(SlotKind.Terminal, "Пульт связи"),
                    Opt(SlotKind.Npc, "Станционный ИИ", 7000, "npc:station_ai"),
                    Opt(SlotKind.Sign, "Схема сети", 7000),
                    Opt(SlotKind.Locker, "Шкаф с резервными носителями", 5000),
                },
                new[] { "Узел связи «{0}»", "Телепорт-станция «{0}»", "Архив связи «{0}»" },
                "Серверные стойки, антенны и терминал, у которого пилоты просят «сохраниться».",
                "server_hum", "#7FE8FF", 65, "save"),
            R(MegaRoomKind.Chapel, "chapel", "Храм / часовня", StationRoomCategory.Sacred,
                StationServiceKind.Chapel, 2, RoomFloorRule.Any, 1, 4, false, None,
                new[]
                {
                    Req(SlotKind.ChapelAltar, "Алтарь"),
                    Req(SlotKind.Npc, "Священник", "npc:confessor"),
                    Req(SlotKind.Sign, "Иконостас"),
                    Opt(SlotKind.Locker, "Тихий угол", 8000, "save_altar"),
                    Opt(SlotKind.Crate, "Ящик пожертвований", 5000),
                    Opt(SlotKind.Npc, "Монах-бухгалтер", 4000, "npc:monk"),
                },
                new[] { "Храм «{0}»", "Часовня «{0}»", "Молельная «{0}»" },
                "Свечи, витражи и долгие службы о сохранности Технических Мануалов.",
                "chapel_drone", "#B58CFF", 45, "chapel"),
            R(MegaRoomKind.MonasteryCell, "monastery_cell", "Монастырская келья", StationRoomCategory.Sacred,
                StationServiceKind.Lodging, 1, RoomFloorRule.Any, 14, 1, false, None,
                new[]
                {
                    Req(SlotKind.Bed, "Келья"),
                    Req(SlotKind.Locker, "Шкафчик послушника"),
                    Opt(SlotKind.Npc, "Послушник", 5000),
                    Opt(SlotKind.Sign, "Расписание служб", 6000),
                },
                new[] { "Келья «{0}»", "Обитель «{0}»", "Скит «{0}»" },
                "Узкая койка, свеча и книга учёта грехов; пахнет воском и древней бумагой.",
                "chapel_drone", "#C9A2FF", 40, "chapel"),
            R(MegaRoomKind.Shrine, "shrine", "Святилище", StationRoomCategory.Sacred,
                StationServiceKind.Chapel, 1, RoomFloorRule.Any, 5, 2, false, None,
                new[]
                {
                    Req(SlotKind.ChapelAltar, "Алтарь святилища"),
                    Opt(SlotKind.Npc, "Служитель", 5000),
                    Opt(SlotKind.Locker, "Свечная лавка", 5000),
                },
                new[] { "Святилище «{0}»", "Часовня «{0}»", "Молельный угол «{0}»" },
                "Маленькое святилище с одной иконой и очень внимательным служителем.",
                "chapel_drone", "#C9A2FF", 45, "chapel"),
            R(MegaRoomKind.Archive, "archive", "Архив / библиотека", StationRoomCategory.Science,
                StationServiceKind.Research, 2, RoomFloorRule.Any, 8, 2, false, None,
                new[]
                {
                    Req(SlotKind.Locker, "Стеллаж с документами"),
                    Req(SlotKind.Terminal, "Каталог архива"),
                    Opt(SlotKind.Npc, "Архивариус", 6000),
                    Opt(SlotKind.Workbench, "Стол с картами", 5000),
                },
                new[] { "Архив «{0}»", "Библиотека «{0}»", "Хранилище «{0}»" },
                "Стеллажи с Техническими Мануалами и картами, часть которых помечена «не открывать».",
                "archive_quiet", "#D8D2FF", 50, "archive"),
            R(MegaRoomKind.Arcade, "arcade", "Аркада / казино", StationRoomCategory.Leisure,
                StationServiceKind.Arcade, 3, RoomFloorRule.Any, 10, 3, false, None,
                new[]
                {
                    Req(SlotKind.ArcadeCabinet, "Аркадный автомат", "arcade_terminal"),
                    Req(SlotKind.GameTable, "Игровой стол"),
                    Opt(SlotKind.ArcadeCabinet, "Автомат «Archi-16»", 7000),
                    Opt(SlotKind.Npc, "Крупье", 6000),
                    Opt(SlotKind.VendingMachine, "Автомат с жетонами", 4000),
                },
                new[] { "Аркада «{0}»", "Казино «{0}»", "Игорный зал «{0}»" },
                "Неон, звон жетонов и автоматы, которые иногда выдают подсказки вместо призов.",
                "casino_jingles", "#FF6AD5", 90, "arcade"),
            R(MegaRoomKind.KaraokeLounge, "karaoke_lounge", "Караоке-зал", StationRoomCategory.Leisure,
                StationServiceKind.Karaoke, 2, RoomFloorRule.Any, 10, 3, false, None,
                new[]
                {
                    Req(SlotKind.Terminal, "Караоке-пульт"),
                    Req(SlotKind.Npc, "Ведущий караоке"),
                    Opt(SlotKind.GameTable, "Столик с микрофонами", 7000),
                    Opt(SlotKind.ArcadeCabinet, "Автомат «Хиты смены»", 5000, "jukebox"),
                },
                new[] { "Караоке «{0}»", "Клуб «{0}»", "Сцена «{0}»" },
                "Кабинки, микрофоны и очередь из пилотов, которым «только одну песню».",
                "karaoke_reverb", "#FF8AD8", 80, "karaoke"),
            R(MegaRoomKind.VipLounge, "vip_lounge", "VIP-салон", StationRoomCategory.Luxury,
                StationServiceKind.Lodging, 3, RoomFloorRule.UpperOnly, 3, 2, false, new[] { "resort_hotel", "coriolis_trade" },
                new[]
                {
                    Req(SlotKind.Npc, "Стюард"),
                    Req(SlotKind.Bed, "Люкс-каюта"),
                    Req(SlotKind.Locker, "Сейф для ценностей"),
                    Opt(SlotKind.ObservationWindow, "Панорамное окно", 8000),
                    Opt(SlotKind.GameTable, "Стол для VIP-гостей", 5000),
                },
                new[] { "VIP-салон «{0}»", "Люкс «{0}»", "Зал для гостей «{0}»" },
                "Мягкий джаз, золотые поручни и сейфы, за которыми присматривает очень вежливая охрана.",
                "lounge_piano", "#FFD37A", 55, "luxury"),
            R(MegaRoomKind.ObservationDeck, "observation_deck", "Смотровая палуба", StationRoomCategory.Luxury,
                null, 3, RoomFloorRule.UpperOnly, 8, 3, false, new[] { "resort_hotel", "coriolis_trade", "science_observatory", "order_monastery" },
                new[]
                {
                    Req(SlotKind.ObservationWindow, "Панорамный купол"),
                    Req(SlotKind.Sign, "Карта созвездий"),
                    Opt(SlotKind.Npc, "Экскурсовод", 6000),
                    Opt(SlotKind.Locker, "Бинокли", 4000),
                },
                new[] { "Смотровая палуба «{0}»", "Купол «{0}»", "Звёздный балкон «{0}»" },
                "Стеклянный пол, звёзды и туристы, которые не замечают, что происходит за спиной.",
                "observatory_whir", "#B7C8FF", 35, "observatory"),
            R(MegaRoomKind.CrewQuarters, "crew_quarters", "Кубрик экипажа", StationRoomCategory.Habitation,
                StationServiceKind.Lodging, 2, RoomFloorRule.Any, 16, 3, false, None,
                new[]
                {
                    Req(SlotKind.Bed, "Койка · лог смены", "save_bunk"),
                    Req(SlotKind.Locker, "Шкафчик"),
                    Opt(SlotKind.Bed, "Вторая койка", 7000),
                    Opt(SlotKind.Terminal, "Терминал смены", 5000),
                    Opt(SlotKind.Npc, "Отдыхающий член экипажа", 5000),
                    Opt(SlotKind.Chest, "Сундук с пожитками", 4000),
                },
                new[] { "Кубрик «{0}»", "Каюты «{0}»", "Жилой блок «{0}»" },
                "Двухъярусные койки, шкафчики с бирками и храп за тонкой переборкой.",
                "quarters_hum", "#7FA6D9", 40, "lodging"),
            R(MegaRoomKind.VipCabin, "vip_cabin", "VIP-каюта", StationRoomCategory.Luxury,
                StationServiceKind.Lodging, 2, RoomFloorRule.UpperOnly, 12, 2, false, new[] { "resort_hotel", "coriolis_trade" },
                new[]
                {
                    Req(SlotKind.Bed, "Люкс-кровать"),
                    Req(SlotKind.Locker, "Мини-сейф"),
                    Opt(SlotKind.ObservationWindow, "Окно на орбиту", 7000),
                    Opt(SlotKind.Npc, "Горничная", 4000),
                },
                new[] { "VIP-каюта «{0}»", "Люкс «{0}»", "Номер «{0}»" },
                "Пахнет свежим бельём и деньгами; за дверью иногда слышны споры о долгах.",
                "lounge_piano", "#FFD37A", 50, "luxury"),
            R(MegaRoomKind.HotelAtrium, "hotel_atrium", "Отельный атриум", StationRoomCategory.Luxury,
                null, 3, RoomFloorRule.Any, 6, 2, false, new[] { "resort_hotel", "coriolis_trade" },
                new[]
                {
                    Req(SlotKind.Sign, "Стойка регистрации"),
                    Req(SlotKind.Npc, "Портье"),
                    Opt(SlotKind.VendingMachine, "Автомат с элитным чаем", 6000),
                    Opt(SlotKind.GameTable, "Лобби-стол", 5000),
                },
                new[] { "Атриум «{0}»", "Лобби «{0}»", "Фойе «{0}»" },
                "Фонтан, пальмы в кадках и портье, который помнит всех гостей по именам.",
                "atrium_echo", "#FFE0B0", 60, "luxury"),
            R(MegaRoomKind.HydroponicsGarden, "hydroponics_garden", "Гидропоника / оранжерея", StationRoomCategory.Agriculture,
                StationServiceKind.Hydroponics, 2, RoomFloorRule.Any, 14, 3, false, None,
                new[]
                {
                    Req(SlotKind.HydroponicBed, "Гидропонная грядка"),
                    Req(SlotKind.HydroponicBed, "Гидропонная грядка"),
                    Opt(SlotKind.Terminal, "Пульт полива", 6000),
                    Opt(SlotKind.Npc, "Агроном", 6000),
                    Opt(SlotKind.Crate, "Ящик с рассадой", 5000),
                    Opt(SlotKind.Locker, "Шкаф с удобрениями", 4000),
                },
                new[] { "Оранжерея «{0}»", "Гидропоника «{0}»", "Зелёный отсек «{0}»" },
                "Ярусы зелени под фитолампами и влажный воздух, пахнущий жизнью.",
                "greenhouse_drip", "#A8FF9E", 70, "hydroponics"),
            R(MegaRoomKind.Observatory, "observatory", "Обсерватория", StationRoomCategory.Science,
                StationServiceKind.Observatory, 3, RoomFloorRule.UpperOnly, 1, 1, false, new[] { "science_observatory", "order_monastery" },
                new[]
                {
                    Req(SlotKind.ObservationWindow, "Панорамный телескоп"),
                    Req(SlotKind.Terminal, "Пульт наблюдений"),
                    Opt(SlotKind.Npc, "Астроном", 7000),
                    Opt(SlotKind.Workbench, "Стол расчётов", 4000),
                    Opt(SlotKind.Locker, "Шкаф с картами", 4000),
                },
                new[] { "Обсерватория «{0}»", "Купол «{0}»", "Звёздный зал «{0}»" },
                "Купол раскрывается на орбиту; астрономы делают вид, что не заметили лишнюю звезду.",
                "observatory_whir", "#B7C8FF", 35, "observatory"),
            R(MegaRoomKind.ResearchLab, "research_lab", "Научная лаборатория", StationRoomCategory.Science,
                StationServiceKind.Research, 2, RoomFloorRule.Any, 8, 2, false, new[] { "science_observatory", "orbital_industrial", "order_monastery", "naval_police" },
                new[]
                {
                    Req(SlotKind.Workbench, "Лабораторный стол"),
                    Req(SlotKind.Terminal, "Терминал анализов"),
                    Opt(SlotKind.Npc, "Учёный", 6000),
                    Opt(SlotKind.Locker, "Шкаф с образцами", 5000),
                    Opt(SlotKind.Crate, "Контейнер с пробой", 5000),
                },
                new[] { "Лаборатория «{0}»", "Отдел «{0}»", "НИИ «{0}»" },
                "Пробирки, голограммы и оборудование, часть которого старше самой станции.",
                "lab_hum", "#9FE8FF", 75, "research"),
            R(MegaRoomKind.Museum, "museum", "Музей / экспозиция", StationRoomCategory.Science,
                StationServiceKind.Research, 2, RoomFloorRule.Any, 3, 1, false, None,
                new[]
                {
                    Req(SlotKind.Sign, "Экспозиция"),
                    Req(SlotKind.Locker, "Витрина с артефактом"),
                    Opt(SlotKind.Npc, "Смотритель", 6000),
                    Opt(SlotKind.Terminal, "Аудиогид", 6000),
                },
                new[] { "Музей «{0}»", "Экспозиция «{0}»", "Кунсткамера «{0}»" },
                "Витрины с находками со свалок Архитектора; таблички противоречат друг другу.",
                "archive_quiet", "#E0D8FF", 55, "museum"),
            R(MegaRoomKind.ReactorCore, "reactor_core", "Реакторная", StationRoomCategory.Power,
                StationServiceKind.Reactor, 3, RoomFloorRule.Any, 1, 1, false, None,
                new[]
                {
                    Req(SlotKind.ReactorConsole, "Пульт реактора"),
                    Req(SlotKind.Terminal, "Монитор радиации"),
                    Opt(SlotKind.Locker, "Шкаф защиты", 4000),
                    Opt(SlotKind.Crate, "Контейнер с топливными стержнями", 4000),
                    Opt(SlotKind.Npc, "Дежурный инженер", 5000),
                },
                new[] { "Реакторная «{0}»", "Энергоблок «{0}»", "Сердце станции «{0}»" },
                "Низкий гул, синий свет и табличка «не входить без допуска».",
                "reactor_hum", "#FF6B5A", 50, "reactor"),
            R(MegaRoomKind.EngineeringBay, "engineering_bay", "Инженерный отсек", StationRoomCategory.Engineering,
                StationServiceKind.Engineering, 2, RoomFloorRule.Any, 14, 3, false, None,
                new[]
                {
                    Req(SlotKind.Workbench, "Верстак"),
                    Req(SlotKind.Fabricator, "Фабрикатор"),
                    Req(SlotKind.Terminal, "Пульт инженера"),
                    Opt(SlotKind.Npc, "Инженер", 7000),
                    Opt(SlotKind.Crate, "Ящик с запчастями", 7000),
                    Opt(SlotKind.Locker, "Шкаф с инструментом", 5000),
                },
                new[] { "Инженерный отсек «{0}»", "Мастерская «{0}»", "Ремонтный бокс «{0}»" },
                "Стук инструмента, сварка и вечная нехватка фильтров.",
                "engineering_clatter", "#FFE08A", 70, "engineering"),
            R(MegaRoomKind.RecyclingPlant, "recycling_plant", "Переработка отходов", StationRoomCategory.Industrial,
                StationServiceKind.Engineering, 2, RoomFloorRule.Any, 8, 2, false, None,
                new[]
                {
                    Req(SlotKind.Fabricator, "Переработчик"),
                    Req(SlotKind.Crate, "Бункер вторсырья"),
                    Opt(SlotKind.Npc, "Оператор", 6000),
                    Opt(SlotKind.Terminal, "Пульт сортировки", 5000),
                },
                new[] { "Переработка «{0}»", "Утиль «{0}»", "Цех «{0}»" },
                "Гул дробилок и горы того, что когда-то было кораблями.",
                "industrial_drone", "#D9B070", 55, "engineering"),
            R(MegaRoomKind.Refinery, "refinery", "Рафинирование руды", StationRoomCategory.Industrial,
                StationServiceKind.Engineering, 2, RoomFloorRule.Any, 8, 2, false, None,
                new[]
                {
                    Req(SlotKind.Fabricator, "Плавильный узел"),
                    Req(SlotKind.CargoRack, "Стеллаж с рудой"),
                    Opt(SlotKind.Terminal, "Пульт плавки", 6000),
                    Opt(SlotKind.Crate, "Контейнер со шлаком", 5000),
                },
                new[] { "Рафинирование «{0}»", "Плавильня «{0}»", "Рудный цех «{0}»" },
                "Жар печей, искры и руда, которая иногда оказывается не тем, чем кажется.",
                "industrial_drone", "#FF9A5A", 60, "industrial"),
            R(MegaRoomKind.Workshop, "workshop", "Мастерская", StationRoomCategory.Engineering,
                StationServiceKind.Engineering, 2, RoomFloorRule.Any, 8, 2, false, None,
                new[]
                {
                    Req(SlotKind.Workbench, "Верстак"),
                    Req(SlotKind.Locker, "Шкаф с материалами"),
                    Opt(SlotKind.Fabricator, "Малый фабрикатор", 5000),
                    Opt(SlotKind.Npc, "Мастер", 6000),
                },
                new[] { "Мастерская «{0}»", "Цех «{0}»", "Верстачная «{0}»" },
                "Запах масла, разобранные механизмы и мастер, который всё чинит «почти».",
                "engineering_clatter", "#FFE08A", 65, "engineering"),
            R(MegaRoomKind.CargoHold, "cargo_hold", "Грузовой трюм", StationRoomCategory.Cargo,
                StationServiceKind.Cargo, 3, RoomFloorRule.Any, 16, 3, false, None,
                new[]
                {
                    Req(SlotKind.CargoRack, "Стеллаж с грузом"),
                    Req(SlotKind.Crate, "Грузовой контейнер"),
                    Req(SlotKind.Terminal, "Терминал склада"),
                    Opt(SlotKind.Crate, "Штабель ящиков", 8000),
                    Opt(SlotKind.Npc, "Кладовщик", 5000),
                    Opt(SlotKind.Locker, "Шкаф учёта", 4000),
                },
                new[] { "Склад «{0}»", "Трюм «{0}»", "Пакгауз «{0}»" },
                "Штабеля контейнеров, погрузчики и ящики, которых нет в накладных.",
                "cargo_hum", "#D9B070", 45, "cargo"),
            R(MegaRoomKind.StorageVault, "storage_vault", "Склад / хранилище", StationRoomCategory.Cargo,
                StationServiceKind.Storage, 2, RoomFloorRule.Any, 10, 2, false, None,
                new[]
                {
                    Req(SlotKind.Locker, "Ячейка хранения"),
                    Req(SlotKind.Crate, "Контейнер"),
                    Opt(SlotKind.Terminal, "Пульт ячеек", 6000),
                    Opt(SlotKind.Npc, "Кладовщик", 5000),
                },
                new[] { "Хранилище «{0}»", "Склад «{0}»", "Ячейки «{0}»" },
                "Ряды ячеек с кодовыми замками; некоторые двери будто бы открывались сами.",
                "cargo_hum", "#D9B070", 45, "storage"),
            R(MegaRoomKind.Garage, "garage", "Гараж роверов", StationRoomCategory.Garage,
                StationServiceKind.Garage, 3, RoomFloorRule.GroundOnly, 6, 2, false, new[] { "asteroid_mining", "orbital_industrial", "resort_hotel", "naval_police", "hydroponic_agri", "free_pirate", "coriolis_trade" },
                new[]
                {
                    Req(SlotKind.VehicleBay, "Стоянка ровера"),
                    Req(SlotKind.Workbench, "Верстак механика"),
                    Req(SlotKind.Terminal, "Зарядный терминал"),
                    Opt(SlotKind.Crate, "Ящик с шинами", 6000),
                    Opt(SlotKind.Npc, "Механик", 6000),
                    Opt(SlotKind.Locker, "Шкаф с ключами", 4000),
                },
                new[] { "Гараж «{0}»", "Роверный бокс «{0}»", "Депо «{0}»" },
                "Гусеницы, домкраты и эхо гаража, в котором пахнет смазкой и приключениями.",
                "garage_echo", "#FFC978", 65, "garage"),
            R(MegaRoomKind.SecurityPost, "security_post", "Пост охраны", StationRoomCategory.Security,
                StationServiceKind.Security, 2, RoomFloorRule.Any, 8, 3, false, None,
                new[]
                {
                    Req(SlotKind.SecurityDesk, "Пост охраны"),
                    Req(SlotKind.Terminal, "Терминал розыска"),
                    Opt(SlotKind.Npc, "Сержант охраны", 8000),
                    Opt(SlotKind.Turret, "Автотурель", 4000),
                    Opt(SlotKind.Locker, "Шкаф с бронежилетами", 5000),
                },
                new[] { "Пост охраны «{0}»", "Полицейский участок «{0}»", "КПП «{0}»" },
                "Мониторы, рация и скучающий сержант, который записывает всех подряд.",
                "security_radio", "#CFE4FF", 80, "security"),
            R(MegaRoomKind.Armory, "armory", "Оружейная / арсенал", StationRoomCategory.Security,
                StationServiceKind.Armory, 2, RoomFloorRule.Any, 1, 1, false, new[] { "naval_police", "free_pirate" },
                new[]
                {
                    Req(SlotKind.Locker, "Оружейный шкаф"),
                    Req(SlotKind.Terminal, "Терминал выдачи"),
                    Opt(SlotKind.Workbench, "Верстак оружейника", 5000),
                    Opt(SlotKind.Crate, "Ящик боеприпасов", 7000),
                    Opt(SlotKind.Npc, "Оружейник", 6000),
                },
                new[] { "Арсенал «{0}»", "Оружейная «{0}»", "Склад оружия «{0}»" },
                "Запертые шкафы, тяжёлые двери и строгий учёт каждой обоймы.",
                "armory_hum", "#E6F0FF", 75, "security"),
            R(MegaRoomKind.Brig, "brig", "Карцер / блок заключения", StationRoomCategory.Security,
                StationServiceKind.Security, 2, RoomFloorRule.Any, 3, 1, false, new[] { "naval_police", "free_pirate" },
                new[]
                {
                    Req(SlotKind.Locker, "Камера заключения"),
                    Req(SlotKind.SecurityDesk, "Пост надзирателя"),
                    Opt(SlotKind.Npc, "Надзиратель", 6000),
                    Opt(SlotKind.Terminal, "Журнал заключённых", 5000),
                },
                new[] { "Карцер «{0}»", "Блок «{0}»", "Гауптвахта «{0}»" },
                "Пустые камеры с царапинами на стенах и очень тихий коридор.",
                "security_radio", "#CFE4FF", 60, "security"),
            R(MegaRoomKind.MaintenanceTunnel, "maintenance_tunnel", "Технический тоннель", StationRoomCategory.Technical,
                null, 1, RoomFloorRule.Any, 30, 2, false, None,
                new[]
                {
                    Req(SlotKind.Sign, "Схема коммуникаций"),
                    Opt(SlotKind.Terminal, "Пульт вентиляции", 6000),
                    Opt(SlotKind.Locker, "Шкаф с предохранителями", 5000),
                    Opt(SlotKind.Crate, "Ящик с крепежом", 5000),
                },
                new[] { "Техтоннель «{0}»", "Вентиляция «{0}»", "Служебный ход «{0}»" },
                "Трубы, кабели, тусклые лампы и следы чьих-то ботинок на пыльном полу.",
                "vent_rattle", "#8FD3FF", 30, "technical"),
            R(MegaRoomKind.VentChamber, "vent_chamber", "Вентиляционная камера", StationRoomCategory.Technical,
                null, 1, RoomFloorRule.Any, 0, 0, true, None,
                new[]
                {
                    Req(SlotKind.Sign, "Развилка воздуховодов"),
                    Opt(SlotKind.Locker, "Тайник в вентиляции", 7000),
                    Opt(SlotKind.Terminal, "Пульт заслонок", 5000),
                },
                new[] { "Венткамера «{0}»", "Воздуховод «{0}»", "Шахта «{0}»" },
                "Узкий лабиринт воздуховодов, где слышно каждый шёпот палубы.",
                "vent_rattle", "#8FD3FF", 25, "technical"),
            R(MegaRoomKind.SmugglerDen, "smuggler_den", "Логово контрабандистов", StationRoomCategory.Secret,
                StationServiceKind.Smuggling, 2, RoomFloorRule.Any, 6, 2, false, None,
                new[]
                {
                    Req(SlotKind.MarketStall, "Чёрный рынок"),
                    Req(SlotKind.Crate, "Немаркированный ящик"),
                    Opt(SlotKind.Npc, "Контрабандист", 7000),
                    Opt(SlotKind.Locker, "Тайник", 6000),
                },
                new[] { "Логово «{0}»", "Серый рынок «{0}»", "Нора «{0}»" },
                "Занавески, неон и товар без накладных; сюда ведут очень странные слухи.",
                "smuggler_hum", "#C08CFF", 40, "smuggling"),
            R(MegaRoomKind.HiddenVault, "hidden_vault", "Скрытое хранилище", StationRoomCategory.Secret,
                null, 2, RoomFloorRule.Any, 0, 0, true, None,
                new[]
                {
                    Req(SlotKind.Chest, "Сейф"),
                    Opt(SlotKind.Locker, "Шкаф с документами", 6000),
                    Opt(SlotKind.Terminal, "Терминал доступа", 5000),
                },
                new[] { "Хранилище «{0}»", "Сейфовая «{0}»", "Тайник «{0}»" },
                "За толстой дверью — то, что владельцы станции предпочли забыть.",
                "vault_hum", "#FFD37A", 30, "secret"),
            R(MegaRoomKind.SecretShrine, "secret_shrine", "Тайное святилище", StationRoomCategory.Secret,
                null, 2, RoomFloorRule.Any, 0, 0, true, None,
                new[]
                {
                    Req(SlotKind.ChapelAltar, "Алтарь"),
                    Opt(SlotKind.Locker, "Реликвия", 7000),
                    Opt(SlotKind.Sign, "Настенные письмена", 6000),
                },
                new[] { "Святилище «{0}»", "Алтарь «{0}»", "Молельня «{0}»" },
                "Свечи горят ровно, хотя сюда давно никто не заходил.",
                "chapel_drone", "#B58CFF", 35, "secret"),
            R(MegaRoomKind.HiddenAlcove, "hidden_alcove", "Тайная ниша", StationRoomCategory.Secret,
                null, 1, RoomFloorRule.Any, 0, 0, true, None,
                new[]
                {
                    Req(SlotKind.Chest, "Тайник"),
                    Opt(SlotKind.Crate, "Ящик", 6000),
                    Opt(SlotKind.Npc, "Скрытный торговец", 5000),
                },
                new[] { "Ниша «{0}»", "Закуток «{0}»", "Щель «{0}»" },
                "Тесное пространство за панелью, где кто-то хранит свои маленькие секреты.",
                "vault_hum", "#C0A0FF", 25, "secret"),
            R(MegaRoomKind.ForgottenLab, "forgotten_lab", "Забытая лаборатория", StationRoomCategory.Secret,
                null, 2, RoomFloorRule.Any, 0, 0, true, None,
                new[]
                {
                    Req(SlotKind.Workbench, "Стол с приборами"),
                    Req(SlotKind.Terminal, "Терминал экспериментов"),
                    Opt(SlotKind.Crate, "Контейнер с образцами", 7000),
                    Opt(SlotKind.Locker, "Шкаф с журналами", 6000),
                },
                new[] { "Лаборатория «{0}»", "Отсек «{0}»", "Кабинет «{0}»" },
                "Оборудование покрыто пылью, но индикатор на одном приборе всё ещё мигает.",
                "lab_hum", "#9FE8FF", 30, "secret"),
            R(MegaRoomKind.SecretMerchantStall, "secret_merchant", "Тайный торговец", StationRoomCategory.Secret,
                StationServiceKind.Smuggling, 1, RoomFloorRule.Any, 0, 0, true, None,
                new[]
                {
                    Req(SlotKind.MarketStall, "Прилавок"),
                    Req(SlotKind.Npc, "Тайный торговец"),
                    Opt(SlotKind.Chest, "Сундук с редкостями", 6000),
                },
                new[] { "Лавка «{0}»", "Прилавок «{0}»", "Торговец «{0}»" },
                "Прилавок без вывески и торговец, который знает, зачем вы пришли.",
                "market_crowd", "#C08CFF", 35, "secret"),
            R(MegaRoomKind.HiddenLounge, "hidden_lounge", "Тайная лаунж-комната", StationRoomCategory.Secret,
                null, 2, RoomFloorRule.Any, 0, 0, true, None,
                new[]
                {
                    Req(SlotKind.GameTable, "Стол"),
                    Opt(SlotKind.Bed, "Койка", 5000),
                    Opt(SlotKind.Locker, "Шкафчик", 5000),
                    Opt(SlotKind.Npc, "Завсегдатай", 5000),
                },
                new[] { "Лаунж «{0}»", "Убежище «{0}»", "Клуб «{0}»" },
                "Комната, которой нет на планах: кресла, старые афиши и тихие разговоры.",
                "lounge_piano", "#C0A0FF", 30, "secret"),
            R(MegaRoomKind.GrandAtrium, "grand_atrium", "Большой атриум", StationRoomCategory.Concourse,
                null, 3, RoomFloorRule.Any, 6, 3, false, None,
                new[]
                {
                    Req(SlotKind.Sign, "Схема ярусов"),
                    Req(SlotKind.ObservationWindow, "Световой купол"),
                    Opt(SlotKind.Npc, "Смотритель зала", 6000),
                    Opt(SlotKind.VendingMachine, "Кофейный автомат", 5000),
                    Opt(SlotKind.GameTable, "Скамья ожидания", 5000),
                    Deco(SlotKind.Sign, "Гирлянда указателей", 4000),
                },
                new[] { "Атриум «{0}»", "Центральный зал «{0}»", "Купол «{0}»" },
                "Многосветный зал под куполом: ярусы балконов, эхо шагов и вечная очередь к лифтам.",
                "atrium_echo", "#CFE4FF", 70, "concourse"),
            R(MegaRoomKind.Promenade, "promenade", "Торговая галерея", StationRoomCategory.Commercial,
                StationServiceKind.Market, 2, RoomFloorRule.Any, 8, 2, false, None,
                new[]
                {
                    Req(SlotKind.MarketStall, "Лавка у витрины"),
                    Req(SlotKind.Sign, "Указатель галереи"),
                    Opt(SlotKind.MarketStall, "Лоток у перил", 7000),
                    Opt(SlotKind.Npc, "Зазывала", 6000),
                    Opt(SlotKind.VendingMachine, "Автомат с расходниками", 4000),
                },
                new[] { "Галерея «{0}»", "Променад «{0}»", "Пассаж «{0}»" },
                "Широкая галерея с витринами в два яруса: здесь торгуют, спорят и назначают встречи.",
                "market_crowd", "#FF9AD9", 75, "market"),
            R(MegaRoomKind.BanquetHall, "banquet_hall", "Банкетный зал", StationRoomCategory.Food,
                StationServiceKind.Food, 3, RoomFloorRule.Any, 4, 2, false, None,
                new[]
                {
                    Req(SlotKind.GameTable, "Длинный стол"),
                    Req(SlotKind.Terminal, "Меню банкета"),
                    Req(SlotKind.Npc, "Распорядитель"),
                    Opt(SlotKind.VendingMachine, "Буфет с напитками", 6000),
                    Deco(SlotKind.Sign, "Гирлянда ламп", 5000),
                },
                new[] { "Банкетный зал «{0}»", "Общий зал «{0}»", "Трапезная «{0}»" },
                "Огромный общий зал: длинные столы, гул голосов и смена, которая здесь отмечает всё подряд.",
                "bar_chatter", "#FFD08A", 70, "food"),
            R(MegaRoomKind.CargoTerminal, "cargo_terminal", "Грузовой терминал", StationRoomCategory.Cargo,
                StationServiceKind.Cargo, 3, RoomFloorRule.GroundOnly, 6, 2, false, None,
                new[]
                {
                    Req(SlotKind.CargoRack, "Стеллаж терминала"),
                    Req(SlotKind.VehicleBay, "Погрузочный пролёт"),
                    Req(SlotKind.Terminal, "Терминал накладных"),
                    Opt(SlotKind.Crate, "Штабель контейнеров", 8000),
                    Opt(SlotKind.Npc, "Диспетчер грузов", 6000),
                },
                new[] { "Терминал «{0}»", "Грузовой двор «{0}»", "Пакгауз «{0}»" },
                "Погрузочные пролёты, краны и контейнеры, которые «точно никуда не денутся».",
                "cargo_hum", "#D9B070", 50, "cargo"),
        };
    }

    private static IReadOnlyDictionary<MegaRoomKind, MegaRoomDefinition> BuildKindIndex()
    {
        var index = new Dictionary<MegaRoomKind, MegaRoomDefinition>(RoomsValue.Count);
        foreach (MegaRoomDefinition room in RoomsValue)
        {
            index.Add(room.Kind, room);
        }

        return index;
    }

    private static IReadOnlyDictionary<string, MegaRoomDefinition> BuildIdIndex()
    {
        var index = new Dictionary<string, MegaRoomDefinition>(RoomsValue.Count, StringComparer.Ordinal);
        foreach (MegaRoomDefinition room in RoomsValue)
        {
            index.Add(room.Id, room);
        }

        return index;
    }

    private static IReadOnlyList<MegaStationProfile> BuildProfiles()
    {
        return new[]
        {
            new MegaStationProfile(
                "coriolis_trade",
                new[]
                {
                    new MegaRequiredRoom(MegaRoomKind.MarketHall, 2),
                    new MegaRequiredRoom(MegaRoomKind.AdministrationOffice, 1),
                    new MegaRequiredRoom(MegaRoomKind.Arcade, 1),
                    new MegaRequiredRoom(MegaRoomKind.CargoHold, 1),
                },
                new[]
                {
                    new MegaRoomWeight(MegaRoomKind.MarketHall, 28),
                    new MegaRoomWeight(MegaRoomKind.ContractOffice, 10),
                    new MegaRoomWeight(MegaRoomKind.Bar, 12),
                    new MegaRoomWeight(MegaRoomKind.CrewQuarters, 8),
                    new MegaRoomWeight(MegaRoomKind.CargoHold, 8),
                    new MegaRoomWeight(MegaRoomKind.Arcade, 9),
                    new MegaRoomWeight(MegaRoomKind.VipLounge, 6),
                    new MegaRoomWeight(MegaRoomKind.AdministrationOffice, 6),
                    new MegaRoomWeight(MegaRoomKind.Medbay, 6),
                    new MegaRoomWeight(MegaRoomKind.Atrium, 8),
                    new MegaRoomWeight(MegaRoomKind.Canteen, 6),
                    new MegaRoomWeight(MegaRoomKind.CommsHub, 4),
                    new MegaRoomWeight(MegaRoomKind.SecurityPost, 5),
                    new MegaRoomWeight(MegaRoomKind.BountyOffice, 4),
                    new MegaRoomWeight(MegaRoomKind.ShipDealer, 4),
                    new MegaRoomWeight(MegaRoomKind.Pharmacy, 4),
                    new MegaRoomWeight(MegaRoomKind.MaintenanceTunnel, 5),
                }),
            new MegaStationProfile(
                "orbital_industrial",
                new[]
                {
                    new MegaRequiredRoom(MegaRoomKind.ReactorCore, 1),
                    new MegaRequiredRoom(MegaRoomKind.EngineeringBay, 2),
                    new MegaRequiredRoom(MegaRoomKind.CargoHold, 2),
                    new MegaRequiredRoom(MegaRoomKind.Refinery, 1),
                    new MegaRequiredRoom(MegaRoomKind.RecyclingPlant, 1),
                    new MegaRequiredRoom(MegaRoomKind.Workshop, 1),
                },
                new[]
                {
                    new MegaRoomWeight(MegaRoomKind.EngineeringBay, 26),
                    new MegaRoomWeight(MegaRoomKind.ReactorCore, 14),
                    new MegaRoomWeight(MegaRoomKind.CargoHold, 16),
                    new MegaRoomWeight(MegaRoomKind.Refinery, 12),
                    new MegaRoomWeight(MegaRoomKind.RecyclingPlant, 10),
                    new MegaRoomWeight(MegaRoomKind.Workshop, 10),
                    new MegaRoomWeight(MegaRoomKind.CrewQuarters, 10),
                    new MegaRoomWeight(MegaRoomKind.MaintenanceTunnel, 10),
                    new MegaRoomWeight(MegaRoomKind.Medbay, 6),
                    new MegaRoomWeight(MegaRoomKind.Bar, 6),
                    new MegaRoomWeight(MegaRoomKind.ContractOffice, 6),
                    new MegaRoomWeight(MegaRoomKind.MarketHall, 5),
                    new MegaRoomWeight(MegaRoomKind.SecurityPost, 5),
                    new MegaRoomWeight(MegaRoomKind.Garage, 4),
                    new MegaRoomWeight(MegaRoomKind.Airlock, 4),
                }),
            new MegaStationProfile(
                "asteroid_mining",
                new[]
                {
                    new MegaRequiredRoom(MegaRoomKind.Refinery, 1),
                    new MegaRequiredRoom(MegaRoomKind.CargoHold, 2),
                    new MegaRequiredRoom(MegaRoomKind.EngineeringBay, 1),
                    new MegaRequiredRoom(MegaRoomKind.Garage, 1),
                },
                new[]
                {
                    new MegaRoomWeight(MegaRoomKind.CargoHold, 24),
                    new MegaRoomWeight(MegaRoomKind.Refinery, 18),
                    new MegaRoomWeight(MegaRoomKind.EngineeringBay, 14),
                    new MegaRoomWeight(MegaRoomKind.Garage, 12),
                    new MegaRoomWeight(MegaRoomKind.Workshop, 10),
                    new MegaRoomWeight(MegaRoomKind.MaintenanceTunnel, 10),
                    new MegaRoomWeight(MegaRoomKind.CrewQuarters, 10),
                    new MegaRoomWeight(MegaRoomKind.Medbay, 6),
                    new MegaRoomWeight(MegaRoomKind.Bar, 7),
                    new MegaRoomWeight(MegaRoomKind.ContractOffice, 6),
                    new MegaRoomWeight(MegaRoomKind.MarketHall, 6),
                    new MegaRoomWeight(MegaRoomKind.SecurityPost, 4),
                    new MegaRoomWeight(MegaRoomKind.Airlock, 4),
                }),
            new MegaStationProfile(
                "order_monastery",
                new[]
                {
                    new MegaRequiredRoom(MegaRoomKind.Chapel, 1),
                    new MegaRequiredRoom(MegaRoomKind.MonasteryCell, 2),
                    new MegaRequiredRoom(MegaRoomKind.Shrine, 1),
                    new MegaRequiredRoom(MegaRoomKind.HydroponicsGarden, 1),
                    new MegaRequiredRoom(MegaRoomKind.Observatory, 1),
                    new MegaRequiredRoom(MegaRoomKind.Archive, 1),
                },
                new[]
                {
                    new MegaRoomWeight(MegaRoomKind.Chapel, 30),
                    new MegaRoomWeight(MegaRoomKind.MonasteryCell, 22),
                    new MegaRoomWeight(MegaRoomKind.Shrine, 14),
                    new MegaRoomWeight(MegaRoomKind.Archive, 12),
                    new MegaRoomWeight(MegaRoomKind.HydroponicsGarden, 10),
                    new MegaRoomWeight(MegaRoomKind.Observatory, 8),
                    new MegaRoomWeight(MegaRoomKind.CrewQuarters, 12),
                    new MegaRoomWeight(MegaRoomKind.Canteen, 8),
                    new MegaRoomWeight(MegaRoomKind.Medbay, 6),
                    new MegaRoomWeight(MegaRoomKind.MaintenanceTunnel, 6),
                    new MegaRoomWeight(MegaRoomKind.Museum, 6),
                    new MegaRoomWeight(MegaRoomKind.Atrium, 6),
                }),
            new MegaStationProfile(
                "resort_hotel",
                new[]
                {
                    new MegaRequiredRoom(MegaRoomKind.VipLounge, 1),
                    new MegaRequiredRoom(MegaRoomKind.ObservationDeck, 1),
                    new MegaRequiredRoom(MegaRoomKind.HotelAtrium, 1),
                    new MegaRequiredRoom(MegaRoomKind.VipCabin, 2),
                    new MegaRequiredRoom(MegaRoomKind.HydroponicsGarden, 1),
                },
                new[]
                {
                    new MegaRoomWeight(MegaRoomKind.VipCabin, 20),
                    new MegaRoomWeight(MegaRoomKind.HotelAtrium, 16),
                    new MegaRoomWeight(MegaRoomKind.VipLounge, 14),
                    new MegaRoomWeight(MegaRoomKind.ObservationDeck, 12),
                    new MegaRoomWeight(MegaRoomKind.Bar, 10),
                    new MegaRoomWeight(MegaRoomKind.Canteen, 10),
                    new MegaRoomWeight(MegaRoomKind.Arcade, 10),
                    new MegaRoomWeight(MegaRoomKind.KaraokeLounge, 10),
                    new MegaRoomWeight(MegaRoomKind.HydroponicsGarden, 10),
                    new MegaRoomWeight(MegaRoomKind.Museum, 8),
                    new MegaRoomWeight(MegaRoomKind.Medbay, 6),
                    new MegaRoomWeight(MegaRoomKind.Pharmacy, 5),
                    new MegaRoomWeight(MegaRoomKind.MarketHall, 8),
                    new MegaRoomWeight(MegaRoomKind.Atrium, 8),
                    new MegaRoomWeight(MegaRoomKind.CrewQuarters, 8),
                    new MegaRoomWeight(MegaRoomKind.CommsHub, 4),
                    new MegaRoomWeight(MegaRoomKind.MaintenanceTunnel, 4),
                }),
            new MegaStationProfile(
                "naval_police",
                new[]
                {
                    new MegaRequiredRoom(MegaRoomKind.SecurityPost, 2),
                    new MegaRequiredRoom(MegaRoomKind.Armory, 1),
                    new MegaRequiredRoom(MegaRoomKind.Brig, 1),
                    new MegaRequiredRoom(MegaRoomKind.Customs, 1),
                    new MegaRequiredRoom(MegaRoomKind.AdministrationOffice, 1),
                },
                new[]
                {
                    new MegaRoomWeight(MegaRoomKind.SecurityPost, 22),
                    new MegaRoomWeight(MegaRoomKind.Brig, 14),
                    new MegaRoomWeight(MegaRoomKind.Armory, 10),
                    new MegaRoomWeight(MegaRoomKind.Customs, 10),
                    new MegaRoomWeight(MegaRoomKind.AdministrationOffice, 10),
                    new MegaRoomWeight(MegaRoomKind.CrewQuarters, 12),
                    new MegaRoomWeight(MegaRoomKind.CargoHold, 8),
                    new MegaRoomWeight(MegaRoomKind.Medbay, 8),
                    new MegaRoomWeight(MegaRoomKind.Canteen, 6),
                    new MegaRoomWeight(MegaRoomKind.ContractOffice, 6),
                    new MegaRoomWeight(MegaRoomKind.Shipyard, 6),
                    new MegaRoomWeight(MegaRoomKind.MaintenanceTunnel, 8),
                    new MegaRoomWeight(MegaRoomKind.BountyOffice, 8),
                    new MegaRoomWeight(MegaRoomKind.CommsHub, 4),
                    new MegaRoomWeight(MegaRoomKind.Atrium, 4),
                }),
            new MegaStationProfile(
                "science_observatory",
                new[]
                {
                    new MegaRequiredRoom(MegaRoomKind.Observatory, 1),
                    new MegaRequiredRoom(MegaRoomKind.ResearchLab, 2),
                    new MegaRequiredRoom(MegaRoomKind.Archive, 1),
                    new MegaRequiredRoom(MegaRoomKind.Museum, 1),
                    new MegaRequiredRoom(MegaRoomKind.QuarantineBay, 1),
                    new MegaRequiredRoom(MegaRoomKind.HydroponicsGarden, 1),
                },
                new[]
                {
                    new MegaRoomWeight(MegaRoomKind.ResearchLab, 24),
                    new MegaRoomWeight(MegaRoomKind.Observatory, 16),
                    new MegaRoomWeight(MegaRoomKind.Archive, 14),
                    new MegaRoomWeight(MegaRoomKind.Museum, 10),
                    new MegaRoomWeight(MegaRoomKind.QuarantineBay, 10),
                    new MegaRoomWeight(MegaRoomKind.HydroponicsGarden, 10),
                    new MegaRoomWeight(MegaRoomKind.Medbay, 10),
                    new MegaRoomWeight(MegaRoomKind.Pharmacy, 8),
                    new MegaRoomWeight(MegaRoomKind.CrewQuarters, 10),
                    new MegaRoomWeight(MegaRoomKind.Canteen, 6),
                    new MegaRoomWeight(MegaRoomKind.MaintenanceTunnel, 8),
                    new MegaRoomWeight(MegaRoomKind.CommsHub, 4),
                    new MegaRoomWeight(MegaRoomKind.Atrium, 6),
                }),
            new MegaStationProfile(
                "free_pirate",
                new[]
                {
                    new MegaRequiredRoom(MegaRoomKind.SmugglerDen, 1),
                    new MegaRequiredRoom(MegaRoomKind.CargoHold, 1),
                    new MegaRequiredRoom(MegaRoomKind.Canteen, 1),
                },
                new[]
                {
                    new MegaRoomWeight(MegaRoomKind.SmugglerDen, 20),
                    new MegaRoomWeight(MegaRoomKind.CargoHold, 16),
                    new MegaRoomWeight(MegaRoomKind.MaintenanceTunnel, 14),
                    new MegaRoomWeight(MegaRoomKind.Bar, 12),
                    new MegaRoomWeight(MegaRoomKind.Arcade, 10),
                    new MegaRoomWeight(MegaRoomKind.MarketHall, 10),
                    new MegaRoomWeight(MegaRoomKind.EngineeringBay, 8),
                    new MegaRoomWeight(MegaRoomKind.SecurityPost, 6),
                    new MegaRoomWeight(MegaRoomKind.CrewQuarters, 10),
                    new MegaRoomWeight(MegaRoomKind.Workshop, 8),
                    new MegaRoomWeight(MegaRoomKind.ShipDealer, 4),
                    new MegaRoomWeight(MegaRoomKind.Garage, 4),
                    new MegaRoomWeight(MegaRoomKind.KaraokeLounge, 6),
                }),
            new MegaStationProfile(
                "hydroponic_agri",
                new[]
                {
                    new MegaRequiredRoom(MegaRoomKind.HydroponicsGarden, 3),
                    new MegaRequiredRoom(MegaRoomKind.CargoHold, 1),
                    new MegaRequiredRoom(MegaRoomKind.Refinery, 1),
                    new MegaRequiredRoom(MegaRoomKind.EngineeringBay, 1),
                },
                new[]
                {
                    new MegaRoomWeight(MegaRoomKind.HydroponicsGarden, 30),
                    new MegaRoomWeight(MegaRoomKind.CargoHold, 14),
                    new MegaRoomWeight(MegaRoomKind.Refinery, 10),
                    new MegaRoomWeight(MegaRoomKind.EngineeringBay, 10),
                    new MegaRoomWeight(MegaRoomKind.RecyclingPlant, 8),
                    new MegaRoomWeight(MegaRoomKind.CrewQuarters, 10),
                    new MegaRoomWeight(MegaRoomKind.Canteen, 8),
                    new MegaRoomWeight(MegaRoomKind.MarketHall, 8),
                    new MegaRoomWeight(MegaRoomKind.Bar, 8),
                    new MegaRoomWeight(MegaRoomKind.Medbay, 6),
                    new MegaRoomWeight(MegaRoomKind.MaintenanceTunnel, 8),
                    new MegaRoomWeight(MegaRoomKind.Garage, 6),
                    new MegaRoomWeight(MegaRoomKind.Atrium, 4),
                }),
        };
    }

    private static IReadOnlyDictionary<string, MegaStationProfile> BuildProfileIndex()
    {
        var index = new Dictionary<string, MegaStationProfile>(ProfilesValue.Count, StringComparer.Ordinal);
        foreach (MegaStationProfile profile in ProfilesValue)
        {
            index.Add(profile.StationTypeId, profile);
        }

        return index;
    }
}
