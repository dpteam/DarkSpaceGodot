namespace DarkSpace.Core.CosmicEvents;

/// <summary>
/// Категория случайного космического события: от слияния чёрных дыр до бунта на станции.
/// </summary>
public enum CosmicEventCategory
{
    /// <summary>Чёрные дыры: слияния, аккреция, поглощение.</summary>
    BlackHole = 0,

    /// <summary>Жизненный цикл звёзд: рождение, смерть, сверхновые.</summary>
    Stellar = 1,

    /// <summary>Гамма-всплески и релятивистские лучи.</summary>
    GammaRay = 2,

    /// <summary>Столкновения звёзд, планет и астероидов.</summary>
    Collision = 3,

    /// <summary>Планетные события: захват, дрейф, разрушение.</summary>
    Planetary = 4,

    /// <summary>Пульсары, магнетары и нейтронные звёзды.</summary>
    Pulsar = 5,

    /// <summary>Блуждающие тела: планеты-сироты и кометы.</summary>
    Wanderer = 6,

    /// <summary>Рукотворные катастрофы: станции и поселения.</summary>
    Civilization = 7,

    /// <summary>Социальные потрясения: бунты, эпидемии, блокады.</summary>
    Social = 8,

    /// <summary>Активность звезды: вспышки и радиационные шторма.</summary>
    Solar = 9,

    /// <summary>Гравитационные аномалии и линзы.</summary>
    Anomaly = 10,

    /// <summary>Червоточины и разломы пространства.</summary>
    Wormhole = 11,

    /// <summary>Тишина: исчезновение сигнала и пропавшие объекты.</summary>
    Silence = 12,
}

/// <summary>
/// Конкретный тип случайного космического события (стабильный машиночитаемый набор).
/// </summary>
public enum CosmicEventKind
{
    /// <summary>Слияние двух чёрных дыр с поглощением одной другой.</summary>
    BlackHoleMerger = 0,

    /// <summary>Сверхновая: коллапс массивной звезды.</summary>
    Supernova = 1,

    /// <summary>Гиперновая: редкий сверхмощный коллапс.</summary>
    Hypernova = 2,

    /// <summary>Гамма-всплеск с узким релятивистским лучом.</summary>
    GammaRayBurst = 3,

    /// <summary>Столкновение двух звёзд.</summary>
    StarCollision = 4,

    /// <summary>Столкновение двух планет.</summary>
    PlanetCollision = 5,

    /// <summary>Падение крупного астероида на планету или луну.</summary>
    AsteroidImpact = 6,

    /// <summary>Захват блуждающей планеты звездой.</summary>
    PlanetCapture = 7,

    /// <summary>Рождение новой звезды в облаке.</summary>
    StarBirth = 8,

    /// <summary>Тихое угасание/смерть звезды без взрыва.</summary>
    StarDeath = 9,

    /// <summary>Пульсарный глитч: сбой периода вращения.</summary>
    PulsarGlitch = 10,

    /// <summary>Магнитная буря пульсара/магнетара.</summary>
    MagneticStorm = 11,

    /// <summary>Блуждающая планета-сирота рядом с системой.</summary>
    RoguePlanet = 12,

    /// <summary>Блуждающая комета или ледяное тело.</summary>
    WanderingComet = 13,

    /// <summary>Разрушение станции.</summary>
    StationDestroyed = 14,

    /// <summary>Разрушение поселения на поверхности.</summary>
    SettlementDestroyed = 15,

    /// <summary>Бунт или восстание в системе.</summary>
    Revolt = 16,

    /// <summary>Эпидемия на станции или в поселении.</summary>
    Epidemic = 17,

    /// <summary>Блокада системы или торгового маршрута.</summary>
    Blockade = 18,

    /// <summary>Солнечная вспышка.</summary>
    SolarFlare = 19,

    /// <summary>Радиационный шторм в системе/секторе.</summary>
    RadiationStorm = 20,

    /// <summary>Гравитационная аномалия, искажающая орбиты.</summary>
    GravityAnomaly = 21,

    /// <summary>Гравитационная линза: миражи и дуги в небе.</summary>
    GravitationalLens = 22,

    /// <summary>Червоточина или стабильный пространственный проход.</summary>
    Wormhole = 23,

    /// <summary>Разлом пространства: нестабильный разрыв.</summary>
    SpaceRift = 24,

    /// <summary>«Тишина»: пропадание сигнала целого региона.</summary>
    SignalSilence = 25,

    /// <summary>Исчезновение станции/поселения без объяснения.</summary>
    Disappearance = 26,
}

/// <summary>
/// Редкость события: подсказка для журнала, новостей и приоритета в очереди.
/// </summary>
public enum CosmicEventRarity
{
    /// <summary>Обычное: случается регулярно.</summary>
    Common = 0,

    /// <summary>Нечастое: заметное, но не уникальное.</summary>
    Uncommon = 1,

    /// <summary>Редкое: запоминается надолго.</summary>
    Rare = 2,

    /// <summary>Эпическое: меняет карту и экономику региона.</summary>
    Epic = 3,

    /// <summary>Легендарное: событие масштаба галактики.</summary>
    Legendary = 4,
}

/// <summary>
/// Пространственный масштаб события.
/// </summary>
public enum CosmicEventScale
{
    /// <summary>Одно тело или планета.</summary>
    Body = 0,

    /// <summary>Звёздная система.</summary>
    System = 1,

    /// <summary>Сектор: несколько систем.</summary>
    Sector = 2,

    /// <summary>Галактика.</summary>
    Galaxy = 3,

    /// <summary>Вся вселенная/скопление галактик.</summary>
    Universe = 4,
}

/// <summary>
/// Уровень адреса, к которому привязано событие.
/// </summary>
public enum CosmicEventAddressLevel
{
    /// <summary>Вся вселенная (без индексов).</summary>
    Universe = 0,

    /// <summary>Скопление галактик.</summary>
    Cluster = 1,

    /// <summary>Местная группа галактик.</summary>
    Group = 2,

    /// <summary>Галактика.</summary>
    Galaxy = 3,

    /// <summary>Сектор внутри галактики.</summary>
    Sector = 4,

    /// <summary>Звёздная система.</summary>
    System = 5,

    /// <summary>Тело внутри системы: планета, луна, астероид.</summary>
    Body = 6,
}

/// <summary>
/// Фаза события во времени.
/// </summary>
public enum CosmicEventPhase
{
    /// <summary>Ещё не началось.</summary>
    Awaiting = 0,

    /// <summary>Развитие: интенсивность растёт к пику.</summary>
    BuildUp = 1,

    /// <summary>Пик: максимальная интенсивность.</summary>
    Peak = 2,

    /// <summary>Спад: интенсивность падает к концу.</summary>
    Decay = 3,

    /// <summary>Послесловие: событие закончилось, остались последствия.</summary>
    Aftermath = 4,
}

/// <summary>
/// Каналы наблюдаемости события (флаги).
/// </summary>
[Flags]
public enum CosmicEventObservability
{
    /// <summary>Наблюдать нельзя.</summary>
    None = 0,

    /// <summary>Видно с орбиты/из системы.</summary>
    Orbit = 1,

    /// <summary>Видно в небе планеты.</summary>
    Sky = 2,

    /// <summary>Фиксируется приборами/сканером на дистанции.</summary>
    Instruments = 4,

    /// <summary>Доходит только слухами и новостями.</summary>
    Rumors = 8,

    /// <summary>Все каналы.</summary>
    All = Orbit | Sky | Instruments | Rumors,
}

/// <summary>
/// Виды последствий события (флаги) — контракты для будущей интеграции с A-Life.
/// </summary>
[Flags]
public enum CosmicEventConsequenceKind
{
    /// <summary>Последствий нет.</summary>
    None = 0,

    /// <summary>Изменение орбит тел.</summary>
    OrbitShift = 1,

    /// <summary>Изменение массы звезды/тела.</summary>
    MassChange = 2,

    /// <summary>Скачок цен на товар.</summary>
    PriceShock = 4,

    /// <summary>Изменение населения.</summary>
    PopulationChange = 8,

    /// <summary>Изменение репутации у фракции.</summary>
    ReputationShift = 16,

    /// <summary>Лут/находки на месте события.</summary>
    Loot = 32,

    /// <summary>Изменение границ/контроля.</summary>
    BoundaryChange = 64,

    /// <summary>Опасная зона вокруг события.</summary>
    DangerZone = 128,

    /// <summary>Потеря сигнала/связи.</summary>
    SignalLoss = 256,

    /// <summary>Радиационное облучение.</summary>
    Radiation = 512,
}

/// <summary>
/// Какие данные нужны событию, чтобы существовать в мире (флаги).
/// </summary>
[Flags]
public enum CosmicEventDataRequirement
{
    /// <summary>Данные не нужны.</summary>
    None = 0,

    /// <summary>Звезда.</summary>
    Star = 1,

    /// <summary>Планета.</summary>
    Planet = 2,

    /// <summary>Любое тело/луна/астероид.</summary>
    Body = 4,

    /// <summary>Чёрная дыра.</summary>
    BlackHole = 8,

    /// <summary>Пульсар/нейтронная звезда/магнетар.</summary>
    Pulsar = 16,

    /// <summary>Пояс астероидов.</summary>
    AsteroidBelt = 32,

    /// <summary>Станция.</summary>
    Station = 64,

    /// <summary>Поселение.</summary>
    Settlement = 128,

    /// <summary>Фракция/раса.</summary>
    Faction = 256,

    /// <summary>Экономика/рынок.</summary>
    Economy = 512,

    /// <summary>Торговый маршрут.</summary>
    Route = 1024,

    /// <summary>Сигнал/связь.</summary>
    Signal = 2048,
}

/// <summary>
/// Причина события: естественная или связанная с цивилизацией.
/// </summary>
public enum CosmicEventCause
{
    /// <summary>Естественный процесс.</summary>
    Natural = 0,

    /// <summary>Коллапс звезды.</summary>
    StellarCollapse = 1,

    /// <summary>Слияние компактных объектов.</summary>
    Merger = 2,

    /// <summary>Приливное взаимодействие.</summary>
    Tidal = 3,

    /// <summary>Аккреция вещества.</summary>
    Accretion = 4,

    /// <summary>Действие цивилизации/фракции.</summary>
    Civilization = 5,

    /// <summary>Причина неизвестна.</summary>
    Unknown = 6,
}

/// <summary>
/// Статус загрузки состояния событий из JSON.
/// </summary>
public enum CosmicEventStateLoadStatus
{
    /// <summary>Загружено без исправлений.</summary>
    Ok = 0,

    /// <summary>Загружено с клампами/исправлениями.</summary>
    Repaired = 1,

    /// <summary>Данных не было — создано пустое состояние.</summary>
    Empty = 2,

    /// <summary>JSON повреждён.</summary>
    Corrupt = 3,
}
