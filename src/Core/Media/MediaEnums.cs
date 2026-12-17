namespace DarkSpace.Core.Media;

/// <summary>
/// Архетип инопланетного издания или канала: от галактического агентства до пиратского радио.
/// </summary>
/// <remarks>
/// Значения стабильны и входят в JSON-сохранение; новые архетипы добавляются только в конец
/// перечисления, чтобы старые сейвы читались без миграции.
/// </remarks>
public enum MediaOutletKind
{
    /// <summary>Галактическое новостное агентство: скорость и официальные источники.</summary>
    NewsAgency = 0,

    /// <summary>Таблоид: сенсации, слухи и крупные заголовки.</summary>
    Tabloid = 1,

    /// <summary>Государственное вещание: линия власти и осторожные формулировки.</summary>
    StateBroadcaster = 2,

    /// <summary>Пиратское радио: быстрые, резкие и часто непроверенные выпуски.</summary>
    PirateRadio = 3,

    /// <summary>Научный журнал: приборы, ссылки и проверка данных.</summary>
    ScienceJournal = 4,

    /// <summary>Социальная сеть: короткие посты, слухи и перепосты.</summary>
    SocialNetwork = 5,

    /// <summary>Религиозный канал: знамения, проповеди и толкования.</summary>
    ReligiousChannel = 6,

    /// <summary>Корпоративный телеграф: рынки, контракты и пресс-релизы.</summary>
    CorporateWire = 7,

    /// <summary>Местный бюллетень станции, купола или города.</summary>
    LocalBulletin = 8,

    /// <summary>Оппозиционный листок: подпольные новости и критика власти.</summary>
    OppositionLeaflet = 9,

    /// <summary>Сатирическое обозрение: шутки, пародии и злая ирония.</summary>
    SatiricalReview = 10,

    /// <summary>Торговый бюллетень: фрахт, тарифы и караванные сводки.</summary>
    TradeBulletin = 11,

    /// <summary>Военная сводка: фронт, кордоны и приказы.</summary>
    MilitaryCommunique = 12,

    /// <summary>Светская хроника: элиты, скандалы и слухи о правителях.</summary>
    GossipColumn = 13,

    /// <summary>Хроника фронтира: дальние миры, пионеры и опасные маршруты.</summary>
    FrontierChronicle = 14,

    /// <summary>Информационный брокер: телеметрия, архивы и сухие цифры.</summary>
    DataBroker = 15,
}

/// <summary>Предвзятость издания.</summary>
public enum MediaBias
{
    /// <summary>Объективность: факты, источники и оговорки.</summary>
    Objective = 0,

    /// <summary>Сенсационность: преувеличение, эмоции и кричащие заголовки.</summary>
    Sensational = 1,

    /// <summary>Пропаганда: официальная линия и умолчание о неудобном.</summary>
    Propaganda = 2,

    /// <summary>Оппозиция: недоверие к власти и поиск скрытых мотивов.</summary>
    Opposition = 3,
}

/// <summary>Стиль и тон публикаций.</summary>
public enum MediaTone
{
    /// <summary>Нейтральный информационный тон.</summary>
    Neutral = 0,

    /// <summary>Сенсационный тон с восклицаниями.</summary>
    Sensational = 1,

    /// <summary>Официальный тон канцелярских сводок.</summary>
    Official = 2,

    /// <summary>Научный тон с оговорками и ссылками на приборы.</summary>
    Academic = 3,

    /// <summary>Религиозный тон проповеди и знамений.</summary>
    Religious = 4,

    /// <summary>Пиратский тон прямого эфира.</summary>
    Pirate = 5,

    /// <summary>Корпоративный тон отчёта и пресс-релиза.</summary>
    Corporate = 6,

    /// <summary>Сатирический тон с иронией.</summary>
    Satirical = 7,

    /// <summary>Военный тон сухой сводки.</summary>
    Military = 8,

    /// <summary>Светский тон сплетен и пересудов.</summary>
    Gossip = 9,
}

/// <summary>Стилевая группа шаблонов: нейтральная, официальная, сенсационная и т.д.</summary>
public enum MediaStyleGroup
{
    /// <summary>Нейтральный информационный стиль.</summary>
    Neutral = 0,

    /// <summary>Официальный, корпоративный или военный стиль.</summary>
    Official = 1,

    /// <summary>Сенсационный, светский или сатирический стиль.</summary>
    Sensational = 2,

    /// <summary>Научный стиль.</summary>
    Academic = 3,

    /// <summary>Религиозный стиль.</summary>
    Religious = 4,

    /// <summary>Пиратский стиль прямого эфира.</summary>
    Pirate = 5,
}

/// <summary>Аудитория издания.</summary>
public enum MediaAudience
{
    /// <summary>Жители одной станции, купола или города.</summary>
    Local = 0,

    /// <summary>Жители сектора или нескольких систем.</summary>
    Regional = 1,

    /// <summary>Вся галактика и дальние колонии.</summary>
    Galactic = 2,

    /// <summary>Сторонники конкретной фракции.</summary>
    Faction = 3,

    /// <summary>Верующие и паломники.</summary>
    Religious = 4,

    /// <summary>Учёные, инженеры и аналитики.</summary>
    Scientific = 5,

    /// <summary>Подполье, контрабандисты и недовольные.</summary>
    Underground = 6,

    /// <summary>Торговцы, караванщики и фрахтовые брокеры.</summary>
    Trade = 7,

    /// <summary>Военные, патрули и флот.</summary>
    Military = 8,
}

/// <summary>Дальность распространения издания.</summary>
public enum MediaReach
{
    /// <summary>Локальная станция или поселение.</summary>
    Local = 0,

    /// <summary>Сектор и соседние системы.</summary>
    Regional = 1,

    /// <summary>Галактика и межгалактические каналы.</summary>
    Galactic = 2,
}

/// <summary>Тема публикации для фильтров ленты.</summary>
public enum MediaTopic
{
    /// <summary>Космические катастрофы и явления.</summary>
    Cosmic = 0,

    /// <summary>Война, флот и конфликты.</summary>
    War = 1,

    /// <summary>Политика, правители и границы.</summary>
    Politics = 2,

    /// <summary>Экономика, рынки и контракты.</summary>
    Economy = 3,

    /// <summary>Преступления, розыск и пиратство.</summary>
    Crime = 4,

    /// <summary>Наука, приборы и открытия.</summary>
    Science = 5,

    /// <summary>Культура, обычаи и праздники.</summary>
    Culture = 6,

    /// <summary>Религия, обряды и знамения.</summary>
    Religion = 7,

    /// <summary>Катастрофы, эпидемии и разрушения.</summary>
    Disaster = 8,

    /// <summary>Открытия, находки и новые маршруты.</summary>
    Discovery = 9,
}

/// <summary>Статус достоверности публикации.</summary>
public enum MediaVerification
{
    /// <summary>Подтверждено источниками или приборами.</summary>
    Confirmed = 0,

    /// <summary>Не подтверждено: данных мало, выводы предварительные.</summary>
    Unconfirmed = 1,

    /// <summary>Слух: источник не назван или сомнителен.</summary>
    Rumor = 2,

    /// <summary>Оспорено: издания или власти не согласны с версией.</summary>
    Disputed = 3,

    /// <summary>Опровергнуто: публикация отозвана или названа ложной.</summary>
    Retracted = 4,
}

/// <summary>Приоритет публикации в ленте.</summary>
public enum MediaPriority
{
    /// <summary>Низкий: фоновая сводка.</summary>
    Low = 0,

    /// <summary>Обычный: рабочая новость.</summary>
    Normal = 1,

    /// <summary>Высокий: важное событие региона.</summary>
    High = 2,

    /// <summary>Срочный: событие галактического масштаба.</summary>
    Breaking = 3,
}

/// <summary>Язык издания (для подписи и будущего перевода).</summary>
public enum MediaLanguage
{
    /// <summary>Имперский общий: официальный язык «Империи Зари».</summary>
    Imperial = 0,

    /// <summary>Канцелярский говор «Ордена Хранителей».</summary>
    KeeperCant = 1,

    /// <summary>Код и жаргон «Синдиката Пустоты».</summary>
    SyndicateCode = 2,

    /// <summary>Литургический язык «Прихода Великого Архитектора».</summary>
    ArchitectLiturgical = 3,

    /// <summary>Пиджин вольных торговцев.</summary>
    TradePidgin = 4,

    /// <summary>Грубый говор «Ржавых» и Свободных Кланов.</summary>
    ClanPidgin = 5,

    /// <summary>Машинный протокол дроидов и архивов.</summary>
    MachineBinary = 6,

    /// <summary>Хоровой язык далёких рас.</summary>
    AlienChoir = 7,
}

/// <summary>Политика проверки фактов у издания.</summary>
public enum MediaVerificationPolicy
{
    /// <summary>Сначала проверить, потом опубликовать.</summary>
    VerifyFirst = 0,

    /// <summary>Публиковать слухи с пометкой.</summary>
    PublishRumors = 1,

    /// <summary>Следовать официальной линии и подтверждать её.</summary>
    FollowLine = 2,

    /// <summary>Научная проверка и ссылки на приборы.</summary>
    PeerReview = 3,

    /// <summary>Оспаривать неудобные версии и отзывать их.</summary>
    DenyOpposition = 4,

    /// <summary>Сначала сенсация, проверка — по возможности.</summary>
    Sensationalize = 5,
}

/// <summary>Семейство события для подбора шаблонов заголовков и абзацев.</summary>
public enum MediaEventFamily
{
    /// <summary>Чёрные дыры и гравитационные катастрофы.</summary>
    BlackHole = 0,

    /// <summary>Звёзды, сверхновые и радиация.</summary>
    Stellar = 1,

    /// <summary>Столкновения, захваты и блуждающие тела.</summary>
    Collision = 2,

    /// <summary>Станции, поселения, эпидемии и блокады.</summary>
    Civilization = 3,

    /// <summary>Бунты, войны и смена власти.</summary>
    Social = 4,

    /// <summary>Розыск, контракты и преступления.</summary>
    Crime = 5,

    /// <summary>Наука, аномалии и открытия.</summary>
    Science = 6,

    /// <summary>Тишина, исчезновения и потеря сигнала.</summary>
    Silence = 7,

    /// <summary>Катастрофы и бедствия.</summary>
    Disaster = 8,

    /// <summary>Прочие события без особой семьи.</summary>
    Generic = 9,
}

/// <summary>Тип события для генератора новостей (космические и социальные).</summary>
public enum MediaEventKind
{
    /// <summary>Слияние двух чёрных дыр.</summary>
    BlackHoleMerger = 0,

    /// <summary>Сверхновая.</summary>
    Supernova = 1,

    /// <summary>Гиперновая.</summary>
    Hypernova = 2,

    /// <summary>Гамма-всплеск.</summary>
    GammaRayBurst = 3,

    /// <summary>Столкновение звёзд.</summary>
    StarCollision = 4,

    /// <summary>Столкновение планет.</summary>
    PlanetCollision = 5,

    /// <summary>Падение астероида.</summary>
    AsteroidImpact = 6,

    /// <summary>Захват блуждающей планеты.</summary>
    PlanetCapture = 7,

    /// <summary>Рождение звезды.</summary>
    StarBirth = 8,

    /// <summary>Смерть звезды.</summary>
    StarDeath = 9,

    /// <summary>Пульсарный глитч.</summary>
    PulsarGlitch = 10,

    /// <summary>Магнитная буря.</summary>
    MagneticStorm = 11,

    /// <summary>Блуждающая планета.</summary>
    RoguePlanet = 12,

    /// <summary>Блуждающая комета.</summary>
    WanderingComet = 13,

    /// <summary>Разрушение станции.</summary>
    StationDestroyed = 14,

    /// <summary>Разрушение поселения.</summary>
    SettlementDestroyed = 15,

    /// <summary>Бунт или восстание.</summary>
    Revolt = 16,

    /// <summary>Эпидемия.</summary>
    Epidemic = 17,

    /// <summary>Блокада.</summary>
    Blockade = 18,

    /// <summary>Солнечная вспышка.</summary>
    SolarFlare = 19,

    /// <summary>Радиационный шторм.</summary>
    RadiationStorm = 20,

    /// <summary>Гравитационная аномалия.</summary>
    GravityAnomaly = 21,

    /// <summary>Гравитационная линза.</summary>
    GravitationalLens = 22,

    /// <summary>Червоточина.</summary>
    Wormhole = 23,

    /// <summary>Разлом пространства.</summary>
    SpaceRift = 24,

    /// <summary>Потеря сигнала в регионе.</summary>
    SignalSilence = 25,

    /// <summary>Исчезновение станции или поселения.</summary>
    Disappearance = 26,

    /// <summary>Война или крупный конфликт.</summary>
    War = 27,

    /// <summary>Контракт, сделка или тендер.</summary>
    Contract = 28,

    /// <summary>Розыск игрока или преступника.</summary>
    PlayerWanted = 29,

    /// <summary>Смена правителя.</summary>
    RulerChange = 30,

    /// <summary>Массовые беспорядки.</summary>
    Riot = 31,

    /// <summary>Катастрофа без уточнения.</summary>
    Disaster = 32,

    /// <summary>Открытие или находка.</summary>
    Discovery = 33,

    /// <summary>Произвольное событие.</summary>
    Generic = 34,
}

/// <summary>Статус загрузки состояния СМИ из JSON.</summary>
public enum MediaStateLoadStatus
{
    /// <summary>Загружено без исправлений.</summary>
    Ok = 0,

    /// <summary>Загружено с клампами и отброшенными записями.</summary>
    Repaired = 1,

    /// <summary>Данных не было — создано пустое состояние.</summary>
    Empty = 2,

    /// <summary>JSON повреждён.</summary>
    Corrupt = 3,
}