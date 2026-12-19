using System;

namespace DarkSpace.Core.Station.Mega;

/// <summary>Тиры мега-станций: задают масштаб этажей, комнат и тайн.</summary>
public enum MegaStationTier
{
    /// <summary>Аванпост: 4–6 палуб, 44–68 обычных комнат (уже с широкими переходами и залом).</summary>
    Outpost = 0,

    /// <summary>Стандартная станция: 7–10 палуб, 76–120 обычных комнат.</summary>
    Standard = 1,

    /// <summary>Крупная станция: 11–15 палуб, 140–230 обычных комнат.</summary>
    Grand = 2,

    /// <summary>Мегаструктура: 16–20 палуб, 250–400 обычных комнат (атриумы, галереи и скрытые ярусы).</summary>
    Megastructure = 3,
}

/// <summary>Обязательные и опциональные службы станции (данные для генерации, карты и интеграции).</summary>
public enum StationServiceKind
{
    /// <summary>Док / причал / вход к кораблю (обязательно).</summary>
    Dock = 0,

    /// <summary>Рынок и торговля (обязательно).</summary>
    Market = 1,

    /// <summary>Доска контрактов и клерк (обязательно).</summary>
    Contracts = 2,

    /// <summary>Бар / буфет / еда (обязательно).</summary>
    Food = 3,

    /// <summary>Верфь и ремонт (обязательно).</summary>
    Shipyard = 4,

    /// <summary>Заправка топливом (обязательно).</summary>
    Refuel = 5,

    /// <summary>Медблок / аптека (обязательно).</summary>
    Medical = 6,

    /// <summary>Связь, сеть и сохранение (обязательно).</summary>
    SaveNetwork = 7,

    /// <summary>NPC и информация / конкорс (обязательно).</summary>
    InfoNpc = 8,

    /// <summary>Выход и эвакуация / спасательные капсулы (обязательно).</summary>
    Evacuation = 9,

    /// <summary>Храм / часовня.</summary>
    Chapel = 10,

    /// <summary>Жильё и койки.</summary>
    Lodging = 11,

    /// <summary>Аркада / казино.</summary>
    Arcade = 12,

    /// <summary>Караоке.</summary>
    Karaoke = 13,

    /// <summary>Гидропоника и сады.</summary>
    Hydroponics = 14,

    /// <summary>Обсерватория.</summary>
    Observatory = 15,

    /// <summary>Инженерные и ремонтные мастерские.</summary>
    Engineering = 16,

    /// <summary>Реактор и энергетика.</summary>
    Reactor = 17,

    /// <summary>Грузовой трюм.</summary>
    Cargo = 18,

    /// <summary>Охрана и безопасность.</summary>
    Security = 19,

    /// <summary>Оружейная и арсенал.</summary>
    Armory = 20,

    /// <summary>Администрация и таможня.</summary>
    Administration = 21,

    /// <summary>Гараж роверов.</summary>
    Garage = 22,

    /// <summary>Контрабанда и чёрный рынок.</summary>
    Smuggling = 23,

    /// <summary>Карантин и изолятор.</summary>
    Quarantine = 24,

    /// <summary>Научные лаборатории и архивы.</summary>
    Research = 25,

    /// <summary>Доска розыска и награды.</summary>
    BountyBoard = 26,

    /// <summary>Складские услуги.</summary>
    Storage = 27,

    /// <summary>Корабельный рынок / дилер.</summary>
    ShipMarket = 28,
}

/// <summary>Тип комнаты мега-станции (стабильный enum для каталога, карты и JSON).</summary>
public enum MegaRoomKind
{
    /// <summary>Главный зал ожидания / конкорс.</summary>
    Concourse = 0,

    /// <summary>Атриум / площадь для ориентирования.</summary>
    Atrium = 1,

    /// <summary>Транзитный узел с лифтами.</summary>
    TransitHub = 2,

    /// <summary>Основной док / причал.</summary>
    Dock = 3,

    /// <summary>Аварийный шлюз и спасательные капсулы.</summary>
    EscapeBay = 4,

    /// <summary>Дополнительный шлюз / ангар.</summary>
    Airlock = 5,

    /// <summary>Рынок / торговый ряд.</summary>
    MarketHall = 6,

    /// <summary>Канцелярия контрактов.</summary>
    ContractOffice = 7,

    /// <summary>Администрация / управление станцией.</summary>
    AdministrationOffice = 8,

    /// <summary>Таможня / паспортный контроль.</summary>
    Customs = 9,

    /// <summary>Бюро розыска и наград.</summary>
    BountyOffice = 10,

    /// <summary>Бар / буфет.</summary>
    Bar = 11,

    /// <summary>Столовая / закусочная.</summary>
    Canteen = 12,

    /// <summary>Верфь / ремонтный док.</summary>
    Shipyard = 13,

    /// <summary>Топливный склад / заправочная.</summary>
    FuelDepot = 14,

    /// <summary>Корабельный рынок / дилер.</summary>
    ShipDealer = 15,

    /// <summary>Медблок.</summary>
    Medbay = 16,

    /// <summary>Аптека.</summary>
    Pharmacy = 17,

    /// <summary>Карантин / изолятор.</summary>
    QuarantineBay = 18,

    /// <summary>Узел связи и сохранения.</summary>
    CommsHub = 19,

    /// <summary>Храм / часовня.</summary>
    Chapel = 20,

    /// <summary>Монастырская келья.</summary>
    MonasteryCell = 21,

    /// <summary>Часовня / маленькое святилище.</summary>
    Shrine = 22,

    /// <summary>Архив / библиотека.</summary>
    Archive = 23,

    /// <summary>Аркада / игровые автоматы.</summary>
    Arcade = 24,

    /// <summary>Караоке-зал.</summary>
    KaraokeLounge = 25,

    /// <summary>VIP-салон.</summary>
    VipLounge = 26,

    /// <summary>Смотровая палуба.</summary>
    ObservationDeck = 27,

    /// <summary>Кубрик экипажа.</summary>
    CrewQuarters = 28,

    /// <summary>VIP-каюта.</summary>
    VipCabin = 29,

    /// <summary>Отельный атриум.</summary>
    HotelAtrium = 30,

    /// <summary>Гидропоника / оранжерея.</summary>
    HydroponicsGarden = 31,

    /// <summary>Обсерватория.</summary>
    Observatory = 32,

    /// <summary>Научная лаборатория.</summary>
    ResearchLab = 33,

    /// <summary>Музей / экспозиция.</summary>
    Museum = 34,

    /// <summary>Реакторная.</summary>
    ReactorCore = 35,

    /// <summary>Инженерный отсек.</summary>
    EngineeringBay = 36,

    /// <summary>Переработка отходов.</summary>
    RecyclingPlant = 37,

    /// <summary>Рафинирование руды.</summary>
    Refinery = 38,

    /// <summary>Мастерская / верстаки.</summary>
    Workshop = 39,

    /// <summary>Грузовой трюм.</summary>
    CargoHold = 40,

    /// <summary>Склад / хранилище.</summary>
    StorageVault = 41,

    /// <summary>Гараж роверов.</summary>
    Garage = 42,

    /// <summary>Пост охраны.</summary>
    SecurityPost = 43,

    /// <summary>Оружейная / арсенал.</summary>
    Armory = 44,

    /// <summary>Карцер / блок заключения.</summary>
    Brig = 45,

    /// <summary>Технический коридор / тоннель.</summary>
    MaintenanceTunnel = 46,

    /// <summary>Вентиляционная камера.</summary>
    VentChamber = 47,

    /// <summary>Логово контрабандистов / чёрный рынок.</summary>
    SmugglerDen = 48,

    /// <summary>Скрытое хранилище / сейф.</summary>
    HiddenVault = 49,

    /// <summary>Тайное святилище.</summary>
    SecretShrine = 50,

    /// <summary>Тайная ниша / закуток.</summary>
    HiddenAlcove = 51,

    /// <summary>Забытая лаборатория.</summary>
    ForgottenLab = 52,

    /// <summary>Тайный торговец.</summary>
    SecretMerchantStall = 53,

    /// <summary>Тайная лаунж-комната / убежище.</summary>
    HiddenLounge = 54,

    /// <summary>Большой атриум / центральный зал с высоким куполом.</summary>
    GrandAtrium = 55,

    /// <summary>Широкая торговая галерея-променад.</summary>
    Promenade = 56,

    /// <summary>Банкетный зал / большой общий зал.</summary>
    BanquetHall = 57,

    /// <summary>Крупный грузовой терминал с погрузочными пролётами.</summary>
    CargoTerminal = 58,
}

/// <summary>Категория комнаты для зонирования, весов и иконок карты.</summary>
public enum StationRoomCategory
{
    /// <summary>Общественный узел / конкорс.</summary>
    Concourse = 0,

    /// <summary>Транзит и вертикальные связи.</summary>
    Transit = 1,

    /// <summary>Доки, шлюзы, ангары.</summary>
    Dock = 2,

    /// <summary>Торговля.</summary>
    Commercial = 3,

    /// <summary>Администрация и службы.</summary>
    Administration = 4,

    /// <summary>Еда и напитки.</summary>
    Food = 5,

    /// <summary>Медицина.</summary>
    Medical = 6,

    /// <summary>Верфь и корабельные службы.</summary>
    Shipyard = 7,

    /// <summary>Промышленность и переработка.</summary>
    Industrial = 8,

    /// <summary>Инженерия и мастерские.</summary>
    Engineering = 9,

    /// <summary>Энергетика и реактор.</summary>
    Power = 10,

    /// <summary>Жилые отсеки.</summary>
    Habitation = 11,

    /// <summary>Досуг и развлечения.</summary>
    Leisure = 12,

    /// <summary>Люкс и курорт.</summary>
    Luxury = 13,

    /// <summary>Культовые помещения.</summary>
    Sacred = 14,

    /// <summary>Склады и груз.</summary>
    Cargo = 15,

    /// <summary>Охрана и безопасность.</summary>
    Security = 16,

    /// <summary>Гидропоника и сады.</summary>
    Agriculture = 17,

    /// <summary>Наука и обсерватория.</summary>
    Science = 18,

    /// <summary>Технические тоннели и вентиляция.</summary>
    Technical = 19,

    /// <summary>Тайные и скрытые помещения.</summary>
    Secret = 20,

    /// <summary>Карантин.</summary>
    Quarantine = 21,

    /// <summary>Гараж и роверы.</summary>
    Garage = 22,
}

/// <summary>Тип связи между комнатами (коридор, лифт, служебный/тайный проход).</summary>
public enum StationConnectionKind
{
    /// <summary>Обычный коридор.</summary>
    Corridor = 0,

    /// <summary>Дверной проём.</summary>
    Doorway = 1,

    /// <summary>Служебный проход (технические помещения).</summary>
    ServicePassage = 2,

    /// <summary>Лифт между соседними палубами.</summary>
    Elevator = 3,

    /// <summary>Грузовой подъёмник.</summary>
    CargoLift = 4,

    /// <summary>Лестница / трап между палубами.</summary>
    Stairwell = 5,

    /// <summary>Тайный проход (стена, сдвижная панель).</summary>
    SecretPassage = 6,

    /// <summary>Вентиляционная шахта.</summary>
    VentShaft = 7,

    /// <summary>Аварийный технический тоннель.</summary>
    EmergencyTunnel = 8,
}

/// <summary>Тема палубы (используется для зонирования, названий и иконок карты).</summary>
public enum StationDeckTheme
{
    /// <summary>Главная палуба: доки, рынок, вход.</summary>
    Ground = 0,

    /// <summary>Торговая палуба.</summary>
    Commercial = 1,

    /// <summary>Жилая палуба.</summary>
    Residential = 2,

    /// <summary>Промышленная палуба.</summary>
    Industrial = 3,

    /// <summary>Инженерная палуба.</summary>
    Engineering = 4,

    /// <summary>Командная / административная палуба.</summary>
    Command = 5,

    /// <summary>Медицинская палуба.</summary>
    Medical = 6,

    /// <summary>Развлекательная палуба.</summary>
    Leisure = 7,

    /// <summary>Культовая палуба.</summary>
    Sacred = 8,

    /// <summary>Научная палуба.</summary>
    Science = 9,

    /// <summary>Грузовая палуба.</summary>
    Cargo = 10,

    /// <summary>Палуба гидропоники / садов.</summary>
    Hydroponics = 11,

    /// <summary>Палуба охраны.</summary>
    Security = 12,

    /// <summary>Технический / скрытый ярус.</summary>
    Technical = 13,
}

/// <summary>Вид тайны станции (Hogwarts/Dungeon in space).</summary>
public enum StationSecretKind
{
    /// <summary>Скрытая комната за неприметной дверью.</summary>
    HiddenRoom = 0,

    /// <summary>Лабиринт вентиляции.</summary>
    VentMaze = 1,

    /// <summary>Запертое хранилище / сейф.</summary>
    LockedVault = 2,

    /// <summary>Контрабандный тайник.</summary>
    SmugglerCache = 3,

    /// <summary>Секретный торговец.</summary>
    SecretMerchant = 4,

    /// <summary>Терминал-головоломка.</summary>
    RiddleTerminal = 5,

    /// <summary>Лорное / культовое место.</summary>
    LoreShrine = 6,

    /// <summary>«Неправильная» дверь или лифт.</summary>
    WrongDoor = 7,

    /// <summary>Редкий секретный этаж.</summary>
    SecretDeck = 8,

    /// <summary>Подсказка-граффити или знак.</summary>
    GraffitiClue = 9,

    /// <summary>Тайный культовый зал.</summary>
    CultRoom = 10,

    /// <summary>Скрытый лифт / шахта.</summary>
    HiddenLift = 11,
}

/// <summary>Способы обнаружения тайны (флаги; тайна может иметь несколько).</summary>
[Flags]
public enum StationSecretDetection
{
    /// <summary>Нет способа обнаружения (недопустимо).</summary>
    None = 0,

    /// <summary>Навык внимательности / восприятия.</summary>
    Perception = 1,

    /// <summary>Профессия (инженер, медик, священник, контрабандист и т. п.).</summary>
    Profession = 2,

    /// <summary>Нужный предмет в инвентаре.</summary>
    Item = 4,

    /// <summary>Услышанный слух.</summary>
    Rumor = 8,

    /// <summary>Случайная находка (шанс в базисных пунктах).</summary>
    RandomFind = 16,

    /// <summary>Поиск скрытых проходов (осмотр стен / сканирование).</summary>
    HiddenPassage = 32,

    /// <summary>Головоломка / взлом терминала.</summary>
    Puzzle = 64,
}

/// <summary>Тип награды за раскрытую тайну.</summary>
public enum StationSecretRewardKind
{
    /// <summary>Кредиты.</summary>
    Credits = 0,

    /// <summary>Тайник с предметами.</summary>
    ItemCache = 1,

    /// <summary>Запись лора / дневника.</summary>
    LoreEntry = 2,

    /// <summary>Чертёж или схема.</summary>
    Blueprint = 3,

    /// <summary>Координаты другой тайны.</summary>
    Coordinates = 4,

    /// <summary>Репутация у фракции.</summary>
    Reputation = 5,

    /// <summary>Ключ от следующей двери.</summary>
    Key = 6,
}

/// <summary>Уровень качества для бюджета стриминга и LOD.</summary>
public enum StationQualityProfile
{
    /// <summary>LowSpec: минимум активных комнат и палуб одновременно.</summary>
    LowSpec = 0,

    /// <summary>Сбалансированный профиль по умолчанию.</summary>
    Balanced = 1,

    /// <summary>Высокий профиль: больше активных комнат и чанков.</summary>
    High = 2,
}
