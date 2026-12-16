namespace DarkSpace.Core.UniverseMap;

/// <summary>
/// Уровень масштаба карты мироздания: от одной системы до всей вселенной.
/// </summary>
/// <remarks>
/// Порядок значений выбран так, чтобы «крупнее» означало меньшее число:
/// <see cref="Universe"/> = 0 … <see cref="System"/> = 5. Сравнение уровней используется
/// LOD-фильтром: узел виден, если его уровень не крупнее запрошенного
/// (<c>node.Level &gt;= view.Level</c>).
/// </remarks>
public enum UniverseMapLevel
{
    /// <summary>Вся вселенная (корень карты).</summary>
    Universe = 0,

    /// <summary>Скопления галактик.</summary>
    Clusters = 1,

    /// <summary>Местные группы галактик.</summary>
    LocalGroup = 2,

    /// <summary>Галактика и её звёздные системы.</summary>
    Galaxy = 3,

    /// <summary>Окрестности одной звезды: ближайшие звёзды в радиусе нескольких св. лет.</summary>
    LocalStars = 4,

    /// <summary>Одна звёздная система (лист карты уровней мироздания).</summary>
    System = 5,
}

/// <summary>Тип узла карты мироздания.</summary>
public enum UniverseNodeKind
{
    /// <summary>Корень: вся вселенная.</summary>
    Universe = 0,

    /// <summary>Скопление галактик.</summary>
    Cluster = 1,

    /// <summary>Местная группа галактик.</summary>
    LocalGroup = 2,

    /// <summary>Галактика.</summary>
    Galaxy = 3,

    /// <summary>Окрестности звезды (групповой узел для соседних звёзд).</summary>
    LocalStars = 4,

    /// <summary>Звезда/звёздная система: каталожная или сгенерированная как соседняя.</summary>
    Star = 5,
}

/// <summary>
/// Технология межзвёздных путешествий. Определяет, насколько далеко и быстро можно летать
/// и снимает ли корабль предел скорости света.
/// </summary>
public enum JumpTech
{
    /// <summary>
    /// Обычный прыжок: дальность ограничена, локальная скорость не превышает скорость света.
    /// </summary>
    Standard = 0,

    /// <summary>
    /// «Частичный обман скорости света»: эффективная скорость маршрута в 2–3 раза выше,
    /// но локальный предел <c>c</c> не снимается (сокращается эффективная длина пути).
    /// </summary>
    PartialLightCheat = 1,

    /// <summary>
    /// «Взлом физики»: поздний анлок, снимающий предел скорости света и открывающий
    /// межгалактические маршруты (местные группы, скопления, вся вселенная).
    /// </summary>
    PhysicsHack = 2,
}

/// <summary>Масштаб маршрута: насколько «далеко» находятся начальный и конечный узлы.</summary>
public enum UniverseRouteScope
{
    /// <summary>Один и тот же узел (или звезда и её собственные окрестности).</summary>
    SameSystem = 0,

    /// <summary>Одна галактика.</summary>
    SameGalaxy = 1,

    /// <summary>Одна местная группа галактик.</summary>
    SameGroup = 2,

    /// <summary>Одно скопление галактик.</summary>
    SameCluster = 3,

    /// <summary>Разные скопления/вся вселенная.</summary>
    SameUniverse = 4,
}

/// <summary>Тип участка маршрута.</summary>
public enum UniverseRouteLegKind
{
    /// <summary>Переход между соседними звёздами (включая сгенерированные окрестные).</summary>
    LocalStar = 0,

    /// <summary>Межзвёздный переход внутри галактики.</summary>
    Interstellar = 1,

    /// <summary>Иерархический переход: звезда ↔ галактика ↔ группа ↔ скопление ↔ вселенная.</summary>
    Hierarchy = 2,
}

/// <summary>Причина отказа при построении маршрута.</summary>
public enum RouteDenialReason
{
    /// <summary>Маршрут построен, отказа нет.</summary>
    None = 0,

    /// <summary>Начальный и конечный узлы совпадают.</summary>
    SameNode = 1,

    /// <summary>Идентификатор узла неизвестен или некорректен.</summary>
    UnknownNode = 2,

    /// <summary>Не хватает технологии путешествий для такого масштаба маршрута.</summary>
    TechLocked = 3,

    /// <summary>Маршрут не найден в пределах бюджета поиска.</summary>
    NoPath = 4,

    /// <summary>Участок длиннее, чем допустимое число прыжков при данной дальности.</summary>
    RangeExceeded = 5,

    /// <summary>Не хватает топлива (с учётом обязательного резерва).</summary>
    FuelInsufficient = 6,

    /// <summary>Маршрут дольше допустимого бюджета времени.</summary>
    TimeExceeded = 7,

    /// <summary>Суммарный риск выше допустимого.</summary>
    RiskTooHigh = 8,
}
