namespace DarkSpace.Core.Ranks;

/// <summary>Раздел каталога знаков отличия и рангов.</summary>
public enum RankBadgeCategory
{
    /// <summary>Войны и победы в них.</summary>
    Wars = 0,

    /// <summary>Союзы и договоры.</summary>
    Alliances = 1,

    /// <summary>Открытия, диковинки и артефакты.</summary>
    Discoveries = 2,

    /// <summary>Торговля, прибыль и контрабанда.</summary>
    Trade = 3,

    /// <summary>Исследование планет и систем.</summary>
    Exploration = 4,

    /// <summary>Бой, пираты и дуэли.</summary>
    Combat = 5,

    /// <summary>Религия, паломничества и обряды.</summary>
    Religion = 6,

    /// <summary>Кооперативная игра и взаимовыручка.</summary>
    Coop = 7,

    /// <summary>Аттракторы, аномалии и глубокие заходы.</summary>
    Attractors = 8,

    /// <summary>Мегастанции, стыковки и их тайны.</summary>
    MegaStations = 9,

    /// <summary>Особые знаки с единственной степенью.</summary>
    Special = 10,
}

/// <summary>
/// Игровые события, которые двигают прогресс знаков.
/// </summary>
/// <remarks>
/// Значение <c>0</c> не используется: оно зарезервировано под отсутствие события и
/// отвергается валидацией сохранений и <c>RecordEvent</c>.
/// </remarks>
public enum RankEventKind
{
    /// <summary>Объявлена война.</summary>
    WarDeclared = 1,

    /// <summary>Война выиграна.</summary>
    WarWon = 2,

    /// <summary>Заключён союз.</summary>
    AllianceFormed = 3,

    /// <summary>Соблюдён договор или союзное обязательство.</summary>
    TreatyHonored = 4,

    /// <summary>Сделано открытие.</summary>
    DiscoveryMade = 5,

    /// <summary>Открыта диковинка.</summary>
    CurioDiscovered = 6,

    /// <summary>Найден и вывезен артефакт.</summary>
    ArtifactRecovered = 7,

    /// <summary>Закрыта торговая сделка.</summary>
    TradeDealClosed = 8,

    /// <summary>Получена торговая прибыль (сумма в кредитах за событие).</summary>
    TradeProfitEarned = 9,

    /// <summary>Совершён контрабандный рейс.</summary>
    ContrabandRun = 10,

    /// <summary>Планета нанесена на карту.</summary>
    PlanetCharted = 11,

    /// <summary>Посещена звёздная система.</summary>
    SystemVisited = 12,

    /// <summary>Совершена посадка на планету.</summary>
    PlanetLanded = 13,

    /// <summary>Побеждён пират.</summary>
    PirateDefeated = 14,

    /// <summary>Выиграна дуэль.</summary>
    DuelWon = 15,

    /// <summary>Выигран бой.</summary>
    BattleWon = 16,

    /// <summary>Совершено паломничество.</summary>
    PilgrimageMade = 17,

    /// <summary>Проведён обряд.</summary>
    RitualPerformed = 18,

    /// <summary>Обращён верующий.</summary>
    ConvertMade = 19,

    /// <summary>Оказана помощь напарнику.</summary>
    CoopAssistGiven = 20,

    /// <summary>Завершено совместное задание.</summary>
    CoopMissionCompleted = 21,

    /// <summary>Спасён напарник.</summary>
    CoopRescueMade = 22,

    /// <summary>Посещён Аттрактор.</summary>
    AttractorGalaxyVisited = 23,

    /// <summary>Найдена аномалия Аттрактора.</summary>
    AttractorAnomalyFound = 24,

    /// <summary>Очищен глубокий заход в Аттрактор.</summary>
    AttractorDeepCleared = 25,

    /// <summary>Совершена стыковка с мегастанцией.</summary>
    MegaStationDocked = 26,

    /// <summary>Найдена тайна мегастанции.</summary>
    MegaStationSecretFound = 27,

    /// <summary>Совершён подлог или обман системы.</summary>
    SharperTrick = 28,

    /// <summary>Заключён союз с Империей Сектантов.</summary>
    SectantAllied = 29,

    /// <summary>Уничтожена Империя Сектантов.</summary>
    SectantEradicated = 30,

    /// <summary>Пилот признан капитаном дальнего рейса.</summary>
    CaptainPromoted = 31,
}

/// <summary>Вид косметической награды за знак или ранг.</summary>
public enum RankRewardKind
{
    /// <summary>Титул за максимальную степень знака.</summary>
    BadgeTitle = 0,

    /// <summary>Титул за достигнутый ранг.</summary>
    RankTitle = 1,
}

/// <summary>Назначение независимого детерминированного сида модуля рангов.</summary>
public enum RankSeedPurpose : ulong
{
    /// <summary>Детерминированное «сияние» повышения степени.</summary>
    PromotionFlourish = 1,

    /// <summary>Акцентный цвет карточки знака (0…3).</summary>
    Accent = 2,

    /// <summary>Детерминированная вариация повышения ранга.</summary>
    RankFlourish = 3,
}
