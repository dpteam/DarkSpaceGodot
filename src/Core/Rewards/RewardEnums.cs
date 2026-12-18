namespace DarkSpace.Core.Rewards;

/// <summary>Тир (ценность) достижения или медали.</summary>
public enum AchievementTier
{
    /// <summary>Бронза: первые шаги и простые вехи.</summary>
    Bronze = 0,

    /// <summary>Серебро: уверенное освоение петли «Смена → рейс».</summary>
    Silver = 1,

    /// <summary>Золото: долгий и заметный след в секторе.</summary>
    Gold = 2,

    /// <summary>Легендарка: редчайшие и сюжетные вехи.</summary>
    Legendary = 3,
}

/// <summary>Раздел каталога достижений.</summary>
/// <remarks>
/// <see cref="Main"/> — основные достижения: только они входят в платиновую ачивку «Архитектор».
/// <see cref="Jokes"/> и <see cref="Hardcore"/> — необязательные развлечения и испытания,
/// <see cref="Trade"/>, <see cref="Exploration"/> и <see cref="Combat"/> — дополнительные
/// побочные ветки. Ни один необязательный раздел не требуется для платины.
/// </remarks>
public enum AchievementCategory
{
    /// <summary>Основные достижения (контракты, торговля, исследования, станция, сюжет).</summary>
    Main = 0,

    /// <summary>Рофлы: шуточные достижения за нелепые и бытовые ситуации.</summary>
    Jokes = 1,

    /// <summary>314ZD3C: хардкор, спидран и безумные испытания.</summary>
    Hardcore = 2,

    /// <summary>Побочная торговля: большие обороты и коллекции товаров.</summary>
    Trade = 3,

    /// <summary>Побочные исследования: диковинки и дальние посадки.</summary>
    Exploration = 4,

    /// <summary>Побочный бой: большое число побед и пережитых бедствий.</summary>
    Combat = 5,
}

/// <summary>Вид косметической награды достижения. Награды не дают игровой силы.</summary>
public enum RewardKind
{
    /// <summary>Титул пилота для профиля и «Полётного листа».</summary>
    Title = 1,

    /// <summary>Рамка профиля (оформление карточки/записи).</summary>
    Frame = 2,

    /// <summary>Памятная запись в журнале достижений.</summary>
    Record = 3,
}

/// <summary>Сравнение значения счётчика с порогом условия.</summary>
public enum AchievementComparison
{
    /// <summary>Значение не меньше порога (основной многошаговый прогресс).</summary>
    AtLeast = 0,

    /// <summary>Значение не больше порога (например, «0 провалов»).</summary>
    AtMost = 1,

    /// <summary>Значение строго равно порогу.</summary>
    Equal = 2,
}

/// <summary>Область чтения счётчика условия: накопленная статистика или итог одного рейса.</summary>
public enum AchievementScope
{
    /// <summary>Счётчик из <see cref="PlayerStats"/> (накопительная статистика пилота).</summary>
    Lifetime = 0,

    /// <summary>Счётчик из <see cref="RunSummary"/> (итоги закрытого рейса).</summary>
    Run = 1,
}

/// <summary>
/// Метрика условия достижения. Значения <see cref="RunMissionsCompleted"/> и далее — рейсовые;
/// остальные — накопительные счётчики <see cref="PlayerStats"/>.
/// </summary>
public enum AchievementMetric
{
    /// <summary>Всего выполнено контрактов.</summary>
    MissionsCompleted = 0,

    /// <summary>Всего провалено контрактов.</summary>
    MissionsFailed = 1,

    /// <summary>Закрытых смен (рейсов) всего.</summary>
    RunsPlayed = 2,

    /// <summary>Смен, закрытых выполнением квоты.</summary>
    RunsQuotaMet = 3,

    /// <summary>Чистых смен (есть контракты и нет провалов).</summary>
    CleanRuns = 4,

    /// <summary>Текущая серия чистых смен.</summary>
    CleanRunStreak = 5,

    /// <summary>Лучшая серия чистых смен.</summary>
    CleanRunStreakBest = 6,

    /// <summary>Заработано контрактами всего, кр.</summary>
    TotalEarnedCredits = 7,

    /// <summary>Наград за контракты всего, кр.</summary>
    TotalMissionRewardCredits = 8,

    /// <summary>Прибыли торговли всего, кр.</summary>
    TotalTradeProfitCredits = 9,

    /// <summary>Оборот торговли (покупки + продажи) всего, кр.</summary>
    TotalTradeVolumeCredits = 10,

    /// <summary>Сделок купли/продажи всего.</summary>
    TradeDeals = 11,

    /// <summary>Разных торговавшихся товаров (по маске каталога).</summary>
    DistinctCommoditiesTraded = 12,

    /// <summary>Лучший заработок контрактами за смену, кр.</summary>
    BestRunEarnedCredits = 13,

    /// <summary>Лучшая прибыль торговли за смену, кр.</summary>
    BestRunTradeProfitCredits = 14,

    /// <summary>Лучшие награды за контракты за смену, кр.</summary>
    BestRunMissionRewardCredits = 15,

    /// <summary>Открыто диковинок космоса всего.</summary>
    CuriositiesDiscovered = 16,

    /// <summary>Открыто планет всего.</summary>
    PlanetsDiscovered = 17,

    /// <summary>Дальних рейсов (10+ минут с результатом) всего.</summary>
    LongHaulRuns = 18,

    /// <summary>Самая длинная закрытая смена, с.</summary>
    LongestRunSeconds = 19,

    /// <summary>Прыжков всего.</summary>
    JumpsMade = 20,

    /// <summary>Стыковок всего.</summary>
    Dockings = 21,

    /// <summary>Посадок всего.</summary>
    Landings = 22,

    /// <summary>Выполнено редких контрактов-обёрток всего.</summary>
    RareContractsCompleted = 23,

    /// <summary>Побед в бою всего.</summary>
    CombatWins = 24,

    /// <summary>Пережито бедствий и станционных событий всего.</summary>
    DisastersSurvived = 25,

    /// <summary>Эвакуаций после провала вылазки всего.</summary>
    Evacuations = 26,

    /// <summary>Кооперативных смен (2+ игрока) всего.</summary>
    CoopRuns = 27,

    /// <summary>Отправлено кооп-пингов всего.</summary>
    CoopPings = 28,

    /// <summary>Оказано помощи экипажу всего.</summary>
    CoopAssists = 29,

    /// <summary>Сыграно сходок всего.</summary>
    GatheringsPlayed = 30,

    /// <summary>Получено печатей признания всего.</summary>
    RecognitionSealsEarned = 31,

    /// <summary>Оставлено чаевых всего, кр.</summary>
    TipsLeft = 32,

    /// <summary>Посещений буфета (покупок) всего.</summary>
    BuffetVisits = 33,

    /// <summary>Сыграно партий в аркаду всего.</summary>
    ArcadeGamesPlayed = 34,

    /// <summary>Побед в аркаде всего.</summary>
    ArcadeWins = 35,

    /// <summary>Сделано фото в фото-режиме всего.</summary>
    PhotosTaken = 36,

    /// <summary>Прочитано статей путеводителя всего.</summary>
    GuideArticlesRead = 37,

    /// <summary>Пройдено сюжетных вех всего.</summary>
    StoryMilestones = 38,

    /// <summary>Услышано тихих сигналов (сюжетная/секретная запись) всего.</summary>
    QuietSignalsFound = 39,

    /// <summary>Попыток тарана чёрной дыры на полной скорости всего.</summary>
    BlackHoleRamTricks = 40,

    /// <summary>Разбито кораблей (смена закрылась с уничтоженным кораблём) всего.</summary>
    Crashes = 41,

    /// <summary>Взаимодействий с питомцем (игра/кормление) всего.</summary>
    PetsPetted = 42,

    /// <summary>Открытий доски контрактов всего.</summary>
    ContractBoardsViewed = 43,

    /// <summary>Услышано озвученных TTS-реплик всего.</summary>
    TtsLinesHeard = 44,

    /// <summary>Изучено инопланетных слов (первое открытие слова) всего.</summary>
    AlienWordsLearned = 45,

    /// <summary>Суммарное изменение репутации (знаковое) за карьеру.</summary>
    TotalReputationDelta = 46,

    /// <summary>Рейсовых: выполнено контрактов.</summary>
    RunMissionsCompleted = 1000,

    /// <summary>Рейсовых: провалено контрактов.</summary>
    RunMissionsFailed = 1001,

    /// <summary>Рейсовых: провалено по таймеру.</summary>
    RunMissionsExpired = 1002,

    /// <summary>Рейсовых: расторгнуто игроком или сменой системы.</summary>
    RunMissionsAbandoned = 1003,

    /// <summary>Рейсовых: длительность смены, с.</summary>
    RunElapsedSeconds = 1004,

    /// <summary>Рейсовых: заработано контрактами, кр.</summary>
    RunEarnedCredits = 1005,

    /// <summary>Рейсовых: награды за контракты, кр.</summary>
    RunMissionRewardCredits = 1006,

    /// <summary>Рейсовых: прибыль торговли, кр.</summary>
    RunTradeProfitCredits = 1007,

    /// <summary>Рейсовых: оборот торговли, кр.</summary>
    RunTradeVolumeCredits = 1008,

    /// <summary>Рейсовых: сделок купли/продажи.</summary>
    RunTradeDeals = 1009,

    /// <summary>Рейсовых: изменение репутации (знаковое).</summary>
    RunReputationDelta = 1010,

    /// <summary>Рейсовых: выполнено редких обёрток.</summary>
    RunRareContracts = 1011,

    /// <summary>Рейсовых: открыто диковинок.</summary>
    RunCuriositiesDiscovered = 1012,

    /// <summary>Рейсовых: открыто планет.</summary>
    RunPlanetsDiscovered = 1013,

    /// <summary>Рейсовых: прыжков.</summary>
    RunJumpsMade = 1014,

    /// <summary>Рейсовых: стыковок.</summary>
    RunDockings = 1015,

    /// <summary>Рейсовых: посадок.</summary>
    RunLandings = 1016,

    /// <summary>Рейсовых: побед в бою.</summary>
    RunCombatWins = 1017,

    /// <summary>Рейсовых: пережито бедствий.</summary>
    RunDisastersSurvived = 1018,

    /// <summary>Рейсовых: эвакуаций.</summary>
    RunEvacuations = 1019,

    /// <summary>Рейсовых: игроков в экипаже (1 — соло, 2+ — кооп).</summary>
    RunCoopPlayers = 1020,

    /// <summary>Рейсовых: отправлено пингов.</summary>
    RunCoopPings = 1021,

    /// <summary>Рейсовых: помощи экипажу.</summary>
    RunCoopAssists = 1022,

    /// <summary>Рейсовых: получено печатей признания.</summary>
    RunRecognitionSeals = 1023,

    /// <summary>Рейсовых: оставлено чаевых, кр.</summary>
    RunTipsLeft = 1024,

    /// <summary>Рейсовых: покупок в буфете.</summary>
    RunBuffetVisits = 1025,

    /// <summary>Рейсовых: побед в аркаде.</summary>
    RunArcadeWins = 1026,

    /// <summary>Рейсовых: прочитано статей.</summary>
    RunGuideArticlesRead = 1027,

    /// <summary>Рейсовых: сделано фото.</summary>
    RunPhotosTaken = 1028,

    /// <summary>Рейсовых: пройдено сюжетных вех.</summary>
    RunStoryMilestones = 1029,

    /// <summary>Рейсовых: услышано тихих сигналов.</summary>
    RunQuietSignalsFound = 1030,

    /// <summary>Рейсовых: 1, если смена закрыта.</summary>
    RunClosed = 1031,

    /// <summary>Рейсовых: 1, если квота выполнена.</summary>
    RunQuotaMet = 1032,

    /// <summary>Рейсовых: 1, если есть контракты и нет провалов.</summary>
    RunClean = 1033,

    /// <summary>Рейсовых: 1, если смена длилась 600+ с и есть результат.</summary>
    RunLongHaul = 1034,

    /// <summary>Рейсовых: 1, если закрытая смена с результатом не тратила кредиты на заправку.</summary>
    RunZeroRefuel = 1035,
}
