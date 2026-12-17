namespace DarkSpace.Core.Attractors;

/// <summary>Тип гиперскопления гравитационных аномалий (инвертированной галактики).</summary>
public enum AttractorHyperclusterKind
{
    /// <summary>Воронка: рукава закручены внутрь и вниз.</summary>
    Funnel = 0,

    /// <summary>Зеркальная спираль: рукава вывернуты наизнанку.</summary>
    MirrorSpiral = 1,

    /// <summary>Разлом: галактика разорвана гравитационным надрезом.</summary>
    ShatteredRift = 2,

    /// <summary>Коллапс: ядро провалилось, остался пустой контур.</summary>
    CollapsedCore = 3,

    /// <summary>Эхо-решётка: повторяющиеся кольца-отражения.</summary>
    EchoLattice = 4,

    /// <summary>Приливный жёлоб: вытянутая полоса приливных сил.</summary>
    TideTrench = 5,

    /// <summary>Тёмное течение: почти невидимый поток без ядра.</summary>
    DarkCurrent = 6,

    /// <summary>Плачущая пустота: мерцающий провал с ложными звёздами.</summary>
    WeepingVoid = 7,
}

/// <summary>Тип опасной гравитационной аномалии Аттракторов.</summary>
public enum AttractorAnomalyKind
{
    /// <summary>Гравитационный колодец.</summary>
    GravityWell = 0,

    /// <summary>Инвертированные орбиты.</summary>
    InvertedOrbits = 1,

    /// <summary>Струнная буря.</summary>
    StringStorm = 2,

    /// <summary>Зеркальная физика.</summary>
    MirrorPhysics = 3,

    /// <summary>Узел пространства-времени.</summary>
    SpacetimeKnot = 4,

    /// <summary>Тёмное течение.</summary>
    DarkTide = 5,

    /// <summary>Приливные жернова.</summary>
    TideMill = 6,

    /// <summary>Эхо-разлом.</summary>
    EchoRift = 7,

    /// <summary>Сингулярное гроздье.</summary>
    SingularCluster = 8,

    /// <summary>Гравитационная линза-обманка.</summary>
    PhantomLens = 9,

    /// <summary>Обратный горизонт.</summary>
    ReverseHorizon = 10,

    /// <summary>Пылевой шёпот (искажение датчиков).</summary>
    SensorWhisper = 11,

    /// <summary>Периодический сдвиг массы.</summary>
    MassShear = 12,

    /// <summary>Компасная ересь (ложные направления).</summary>
    CompassHeresy = 13,
}

/// <summary>Полоса опасности Аттрактора.</summary>
public enum AttractorDangerBand
{
    /// <summary>Нестабильно: 1–2 из 10.</summary>
    Unstable = 0,

    /// <summary>Опасно: 3–4 из 10.</summary>
    Perilous = 1,

    /// <summary>Смертельно: 5–6 из 10.</summary>
    Lethal = 2,

    /// <summary>Бездна: 7–8 из 10.</summary>
    Abyssal = 3,

    /// <summary>Сингулярно: 9–10 из 10.</summary>
    Singular = 4,
}

/// <summary>Редкость награды/лута Аттракторов.</summary>
public enum AttractorLootRarity
{
    /// <summary>Обычная.</summary>
    Common = 0,

    /// <summary>Необычная.</summary>
    Uncommon = 1,

    /// <summary>Редкая.</summary>
    Rare = 2,

    /// <summary>Легендарная.</summary>
    Legendary = 3,

    /// <summary>Аномальная (только Аттракторы).</summary>
    Anomalous = 4,
}

/// <summary>Режим входа в Аттрактор.</summary>
public enum AttractorMode
{
    /// <summary>Хардкорный спидраннерский контур: гейт Архитектора, рекорды и достижения.</summary>
    Hardcore = 0,

    /// <summary>Креатив/песочница: гейт снят, поведение хаотичное, рекорды и ачивки не начисляются.</summary>
    Creative = 1,
}

/// <summary>Причина отказа во входе в Аттрактор.</summary>
public enum AttractorGateDenialReason
{
    /// <summary>Отказа нет.</summary>
    None = 0,

    /// <summary>Недостаточный уровень развития Архитектора.</summary>
    ArchitectLevelTooLow = 1,

    /// <summary>Нет лицензии/ранга Архитектора.</summary>
    ArchitectLicenseMissing = 2,

    /// <summary>Глубина закрыта — нужен более высокий уровень Архитектора.</summary>
    DepthLocked = 3,

    /// <summary>Не хватает исследовательских очков на стоимость входа.</summary>
    ResearchPointsInsufficient = 4,

    /// <summary>Индекс Аттрактора вне диапазона −1…−256.</summary>
    InvalidIndex = 5,
}

/// <summary>Условие необязательной ачивки Аттракторов.</summary>
public enum AttractorAchievementCondition
{
    /// <summary>Посетить хотя бы N Аттракторов.</summary>
    VisitedCount = 0,

    /// <summary>Достичь глубины не меньше |index| (например, −100).</summary>
    DeepestDepth = 1,

    /// <summary>Закрыть хардкорный заход без смертей.</summary>
    NoDeathClear = 2,

    /// <summary>Закрыть хардкорный заход быстрее порога (секунды).</summary>
    SpeedrunSeconds = 3,

    /// <summary>Открыть N типов аномалий.</summary>
    AnomaliesDiscovered = 4,

    /// <summary>Собрать N кредитов лута в Аттракторах.</summary>
    TotalLootCredits = 5,
}

/// <summary>Категория спидраннерского зачёта Аттракторов.</summary>
public enum AttractorSpeedrunCategory
{
    /// <summary>Любой заход до порога времени.</summary>
    AnyPercent = 0,

    /// <summary>Без смертей.</summary>
    NoDeath = 1,

    /// <summary>Глубина −100 и глубже.</summary>
    Depth100 = 2,

    /// <summary>Полное погружение до −256.</summary>
    Depth256 = 3,
}
