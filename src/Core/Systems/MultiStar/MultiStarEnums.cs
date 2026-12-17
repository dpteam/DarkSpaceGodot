namespace DarkSpace.Core.Systems.MultiStar;

/// <summary>Иерархическая конфигурация кратной системы (2–5 светил).</summary>
public enum MultiStarHierarchyKind
{
    /// <summary>Двойная: (A B).</summary>
    Binary = 0,

    /// <summary>Тройная цепочка: ((A B) C).</summary>
    TrinaryChain = 1,

    /// <summary>Четверная двойная пара: ((A B) (C D)).</summary>
    QuadrupleDoublePair = 2,

    /// <summary>Четверная цепочка: (((A B) C) D).</summary>
    QuadrupleChain = 3,

    /// <summary>Пятерная «пара + тройная»: ((A B) ((C D) E)).</summary>
    QuintuplePairPlusTrinary = 4,

    /// <summary>Пятерная цепочка: ((((A B) C) D) E).</summary>
    QuintupleChain = 5,
}

/// <summary>Тип звезды по стадии/природе (для масс, радиусов и светимости).</summary>
public enum MultiStarStarKind
{
    /// <summary>Звезда главной последовательности.</summary>
    MainSequence = 0,

    /// <summary>Гигант (увеличенный радиус при той же массе).</summary>
    Giant = 1,

    /// <summary>Белый карлик.</summary>
    WhiteDwarf = 2,

    /// <summary>Нейтронная звезда (пульсар).</summary>
    NeutronStar = 3,

    /// <summary>Чёрная дыра (не светит в видимом диапазоне).</summary>
    BlackHole = 4,
}

/// <summary>Спектральный класс/тип светила.</summary>
public enum MultiStarSpectralType
{
    /// <summary>O — горячие массивные звёзды.</summary>
    O = 0,

    /// <summary>B — голубые звёзды.</summary>
    B = 1,

    /// <summary>A — белые звёзды.</summary>
    A = 2,

    /// <summary>F — жёлто-белые звёзды.</summary>
    F = 3,

    /// <summary>G — жёлтые звёзды (солнечный тип).</summary>
    G = 4,

    /// <summary>K — оранжевые звёзды.</summary>
    K = 5,

    /// <summary>M — красные карлики.</summary>
    M = 6,

    /// <summary>Белый карлик.</summary>
    WhiteDwarf = 7,

    /// <summary>Нейтронная звезда.</summary>
    NeutronStar = 8,

    /// <summary>Чёрная дыра.</summary>
    BlackHole = 9,
}

/// <summary>Тип планетной орбитальной зоны в кратной системе.</summary>
public enum PlanetOrbitZoneKind
{
    /// <summary>S-type: планета обращается вокруг одной звезды.</summary>
    SType = 0,

    /// <summary>P-type (circumbinary): планета обращается вокруг пары/подсистемы целиком.</summary>
    PType = 1,
}

/// <summary>Важность предупреждения валидации устойчивости.</summary>
public enum MultiStarStabilitySeverity
{
    /// <summary>Информация: система динамически устойчива, но есть особенность.</summary>
    Info = 0,

    /// <summary>Предупреждение: возможна неустойчивость или тесное сближение.</summary>
    Warning = 1,

    /// <summary>Ошибка: заведомо некорректная система.</summary>
    Error = 2,
}

/// <summary>Код предупреждения/ошибки валидации кратной системы.</summary>
public enum MultiStarStabilityCode
{
    /// <summary>Иерархия слишком тесная по критерию Мардлинга — Аарсета.</summary>
    HierarchyTooTight = 0,

    /// <summary>Орбиты пересекаются (перицентр внешней внутри апоцентра внутренней).</summary>
    OrbitCrossing = 1,

    /// <summary>Звёзды соприкасаются/сталкиваются на перицентре.</summary>
    StellarCollision = 2,

    /// <summary>Контактная двойная (перицентр чуть больше суммы радиусов).</summary>
    ContactBinary = 3,

    /// <summary>Экстремальный эксцентриситет (≥ 0.9).</summary>
    ExtremeEccentricity = 4,

    /// <summary>Большое взаимное наклонение орбит (возможен механизм Козаи — Лидова).</summary>
    HighMutualInclination = 5,

    /// <summary>Габитальная зона S-type частично/полностью вне устойчивой зоны.</summary>
    HabitableZoneOutsideStableZone = 6,

    /// <summary>Габитальная зона P-type пересекает внутренний предел устойчивости.</summary>
    CircumbinaryZoneUnstable = 7,

    /// <summary>Некорректная масса/радиус/светимость.</summary>
    InvalidStar = 8,

    /// <summary>Некорректные элементы орбиты (a, e, период, ссылки).</summary>
    InvalidOrbit = 9,

    /// <summary>Период не согласуется с третьим законом Кеплера.</summary>
    KeplerMismatch = 10,
}

/// <summary>Тип события в расписании затмений/транзитов.</summary>
public enum EclipseEventKind
{
    /// <summary>Основное затмение (затмевается более яркая звезда).</summary>
    Primary = 0,

    /// <summary>Вторичное затмение (затмевается менее яркая звезда).</summary>
    Secondary = 1,

    /// <summary>Транзит планеты по диску звезды.</summary>
    PlanetTransit = 2,
}

/// <summary>Фиксированная PS1-палитра для сводок и панели (без ассетов).</summary>
public enum MultiStarPaletteColor
{
    /// <summary>Чёрный фон.</summary>
    Black = 0,

    /// <summary>Тёмно-синий.</summary>
    DarkBlue = 1,

    /// <summary>Тёмно-серый.</summary>
    DarkGray = 2,

    /// <summary>Серый.</summary>
    Gray = 3,

    /// <summary>Белый.</summary>
    White = 4,

    /// <summary>Жёлтый.</summary>
    Yellow = 5,

    /// <summary>Оранжевый.</summary>
    Orange = 6,

    /// <summary>Красный.</summary>
    Red = 7,

    /// <summary>Голубой/циан.</summary>
    Cyan = 8,

    /// <summary>Зелёный.</summary>
    Green = 9,

    /// <summary>Пурпурный.</summary>
    Magenta = 10,

    /// <summary>Коричневый.</summary>
    Brown = 11,

    /// <summary>Светло-голубой.</summary>
    LightBlue = 12,

    /// <summary>Тёмно-зелёный.</summary>
    DarkGreen = 13,

    /// <summary>Светло-серый (текст).</summary>
    LightGray = 14,

    /// <summary>Тёмно-красный.</summary>
    DarkRed = 15,
}
