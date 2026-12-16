namespace DarkSpace.Core.StationGen;

/// <summary>Класс размера станции: задаёт диапазон числа комнат, этажей и населения.</summary>
public enum StationSizeClass
{
    /// <summary>Малая станция (аванпост, монастырь, пиратская вольница).</summary>
    Small = 0,

    /// <summary>Средняя станция (торговая, шахтёрская, научная).</summary>
    Medium = 1,

    /// <summary>Крупная станция (промышленная, курорт, военная).</summary>
    Large = 2,
}

/// <summary>Категория помещения для фильтрации, весов и визуализации.</summary>
public enum RoomCategory
{
    /// <summary>Общественный узел (конкорс, зал ожидания).</summary>
    Concourse = 0,

    /// <summary>Администрация и оформление контрактов.</summary>
    Administration = 1,

    /// <summary>Торговля и лавки.</summary>
    Commercial = 2,

    /// <summary>Еда и напитки.</summary>
    Food = 3,

    /// <summary>Культовые помещения.</summary>
    Sacred = 4,

    /// <summary>Жилые помещения и кубрики.</summary>
    Habitation = 5,

    /// <summary>Доки, шлюзы, ангары.</summary>
    Dock = 6,

    /// <summary>Ремонтные и инженерные помещения.</summary>
    Engineering = 7,

    /// <summary>Энергетика и реактор.</summary>
    Power = 8,

    /// <summary>Медицина и карантин.</summary>
    Medical = 9,

    /// <summary>Гидропоника и агрокультура.</summary>
    Agriculture = 10,

    /// <summary>Охрана, полиция, арсенал.</summary>
    Security = 11,

    /// <summary>Наука, обсерватория.</summary>
    Science = 12,

    /// <summary>Досуг, казино, аркады.</summary>
    Leisure = 13,

    /// <summary>Склады и грузовые трюмы.</summary>
    Cargo = 14,

    /// <summary>VIP-салоны и люксы.</summary>
    Luxury = 15,

    /// <summary>Технические коридоры и вентиляция.</summary>
    Technical = 16,

    /// <summary>Изолятор и карантинная зона.</summary>
    Quarantine = 17,

    /// <summary>Гараж и стоянка роверов.</summary>
    Garage = 18,
}

/// <summary>Ограничение размещения типа комнаты по этажу.</summary>
public enum RoomFloorRule
{
    /// <summary>Любой этаж.</summary>
    Any = 0,

    /// <summary>Только главная палуба (этаж 0).</summary>
    GroundOnly = 1,

    /// <summary>Только верхние палубы (этаж 1 и выше).</summary>
    UpperOnly = 2,
}

/// <summary>Тип интерактивного слота или объекта внутри комнаты.</summary>
public enum SlotKind
{
    /// <summary>Интерактивный терминал.</summary>
    Terminal = 0,

    /// <summary>Слот для NPC.</summary>
    Npc = 1,

    /// <summary>Торговый автомат.</summary>
    VendingMachine = 2,

    /// <summary>Койка или спальное место.</summary>
    Bed = 3,

    /// <summary>Шкафчик или сейф.</summary>
    Locker = 4,

    /// <summary>Рыночный лоток.</summary>
    MarketStall = 5,

    /// <summary>Доска контрактов.</summary>
    ContractBoard = 6,

    /// <summary>Верстак.</summary>
    Workbench = 7,

    /// <summary>Фабрикатор.</summary>
    Fabricator = 8,

    /// <summary>Ящик или контейнер.</summary>
    Crate = 9,

    /// <summary>Сундук или личный тайник.</summary>
    Chest = 10,

    /// <summary>Аркадный автомат.</summary>
    ArcadeCabinet = 11,

    /// <summary>Игровой стол.</summary>
    GameTable = 12,

    /// <summary>Алтарь или культовая точка.</summary>
    ChapelAltar = 13,

    /// <summary>Гидропонная грядка.</summary>
    HydroponicBed = 14,

    /// <summary>Пульт реактора.</summary>
    ReactorConsole = 15,

    /// <summary>Медицинский сканер.</summary>
    MedicalScanner = 16,

    /// <summary>Панорамное окно или телескоп.</summary>
    ObservationWindow = 17,

    /// <summary>Автоматическая турель.</summary>
    Turret = 18,

    /// <summary>Пост охраны.</summary>
    SecurityDesk = 19,

    /// <summary>Вывеска или табличка.</summary>
    Sign = 20,

    /// <summary>Заправочный киоск.</summary>
    FuelKiosk = 21,

    /// <summary>Стоянка ровера.</summary>
    VehicleBay = 22,

    /// <summary>Изоляционная капсула.</summary>
    QuarantinePod = 23,

    /// <summary>Стеллаж или грузовая стойка.</summary>
    CargoRack = 24,
}

/// <summary>Тип прохода между комнатами.</summary>
public enum RoomConnectionKind
{
    /// <summary>Открытый коридор или широкий проход.</summary>
    Corridor = 0,

    /// <summary>Обычный дверной проём.</summary>
    Doorway = 1,

    /// <summary>Служебная дверь.</summary>
    ServiceDoor = 2,

    /// <summary>Лифт между этажами.</summary>
    Elevator = 3,

    /// <summary>Грузовой подъёмник между этажами.</summary>
    CargoLift = 4,

    /// <summary>Аварийный проход с гермодверью.</summary>
    EmergencyPassage = 5,
}

/// <summary>Тип дверного проёма или створа.</summary>
public enum DoorKind
{
    /// <summary>Открытая арка.</summary>
    Archway = 0,

    /// <summary>Раздвижная дверь.</summary>
    SlidingDoor = 1,

    /// <summary>Герметичная переборка.</summary>
    Bulkhead = 2,

    /// <summary>Дверь лифта.</summary>
    Elevator = 3,

    /// <summary>Ворота грузового подъёмника.</summary>
    CargoLift = 4,

    /// <summary>Служебный люк.</summary>
    ServiceHatch = 5,

    /// <summary>Аварийная дверь.</summary>
    EmergencyDoor = 6,
}

/// <summary>Сторона стены комнаты, на которой расположен проём (направление от комнаты A к комнате B).</summary>
public enum EdgeSide
{
    /// <summary>Северная стена (уменьшение Y).</summary>
    North = 0,

    /// <summary>Южная стена (увеличение Y).</summary>
    South = 1,

    /// <summary>Восточная стена (увеличение X).</summary>
    East = 2,

    /// <summary>Западная стена (уменьшение X).</summary>
    West = 3,

    /// <summary>Внутренний вертикальный переход (лифт/подъёмник).</summary>
    Internal = 4,
}

/// <summary>Риск, связанный с типом станции.</summary>
public enum StationRisk
{
    /// <summary>Опасное производственное окружение.</summary>
    IndustrialHazard = 0,

    /// <summary>Пиратские налёты.</summary>
    Piracy = 1,

    /// <summary>Контрабанда и чёрный рынок.</summary>
    Smuggling = 2,

    /// <summary>Полицейские облавы и досмотры.</summary>
    SecuritySweep = 3,

    /// <summary>Утечка радиации.</summary>
    RadiationLeak = 4,

    /// <summary>Вспышка инфекции и карантин.</summary>
    QuarantineOutbreak = 5,

    /// <summary>Нестабильность реактора.</summary>
    ReactorInstability = 6,

    /// <summary>Религиозные споры и раскол.</summary>
    CultDisputes = 7,

    /// <summary>Усталость конструкции.</summary>
    StructuralFatigue = 8,

    /// <summary>Перебои с топливом.</summary>
    FuelShortage = 9,

    /// <summary>Забастовка грузчиков или экипажа.</summary>
    LaborStrike = 10,
}

/// <summary>Услуга, доступная на станции данного типа.</summary>
public enum StationService
{
    /// <summary>Рынок и торговля.</summary>
    Market = 0,

    /// <summary>Заправка топливом.</summary>
    Refuel = 1,

    /// <summary>Ремонт и обслуживание.</summary>
    Repairs = 2,

    /// <summary>Доска контрактов.</summary>
    Contracts = 3,

    /// <summary>Медицинская помощь.</summary>
    Medical = 4,

    /// <summary>Храм или часовня.</summary>
    Chapel = 5,

    /// <summary>Буфет или бар.</summary>
    Bar = 6,

    /// <summary>Жильё и койки.</summary>
    Lodging = 7,

    /// <summary>Азартные игры и аркады.</summary>
    Gambling = 8,

    /// <summary>Гараж для роверов.</summary>
    Garage = 9,

    /// <summary>Корабельная верфь.</summary>
    Shipyard = 10,

    /// <summary>Оружейная и арсенал.</summary>
    Armory = 11,

    /// <summary>Научные исследования.</summary>
    Research = 12,

    /// <summary>Поставка гидропоники.</summary>
    Hydroponics = 13,

    /// <summary>Складские услуги.</summary>
    Storage = 14,

    /// <summary>Чёрный рынок и контрабанда.</summary>
    Smuggling = 15,

    /// <summary>Доска розыска и награды.</summary>
    BountyBoard = 16,

    /// <summary>Астрономические наблюдения.</summary>
    Observatory = 17,

    /// <summary>Административные услуги.</summary>
    Administration = 18,
}
