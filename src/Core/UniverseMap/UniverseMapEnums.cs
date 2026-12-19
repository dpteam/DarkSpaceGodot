using System;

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

/// <summary>
/// Режим отображения карты мироздания: объёмный 3D или плоский 2D.
/// </summary>
/// <remarks>
/// 3D — основной режим: поворот/наклон и перспектива подчёркивают реальное расположение
/// галактик, скоплений и звёзд по трём осям. 2D остаётся опцией для тех, кому нужна
/// привычная плоская карта: проекция сверху без перспективы.
/// </remarks>
public enum UniverseMapViewMode
{
    /// <summary>Плоская карта сверху (ось X вправо, ось Y вверх), без перспективы.</summary>
    Planar2D = 0,

    /// <summary>Объёмная карта: поворот, наклон и перспективное уменьшение дальних узлов.</summary>
    Volumetric3D = 1,
}

/// <summary>
/// Детерминированные правила режимов карты: углы плоского вида, сила перспективы и подписи.
/// </summary>
public static class UniverseMapViewModes
{
    /// <summary>Поворот плоского вида: ось X смотрит вправо, ось Y — вверх.</summary>
    public const double PlanarYawDegrees = 270.0;

    /// <summary>Наклон плоского вида: камера сверху, плоскость карты параллельна экрану.</summary>
    public const double PlanarPitchDegrees = 90.0;

    /// <summary>
    /// Глубина камеры в единицах видимого радиуса для перспективы 3D. Дистанция 5 радиусов
    /// даёт мягкое уменьшение дальних узлов (≈0.83) и увеличение ближних (≈1.25) без «рыбьего глаза».
    /// </summary>
    public const double DefaultPerspectiveDepthFactor = 5.0;

    /// <summary>Допустимый диапазон множителя перспективы (защита от сингулярности у камеры).</summary>
    public const double MinPerspectiveScale = 0.4;

    /// <summary>Верхняя граница множителя перспективы (ближние узлы).</summary>
    public const double MaxPerspectiveScale = 2.5;

    /// <summary>Проверяет значение режима и возвращает безопасный вариант.</summary>
    /// <param name="mode">Режим из сохранения/UI.</param>
    /// <returns><paramref name="mode"/>, если он определён, иначе <see cref="UniverseMapViewMode.Volumetric3D"/>.</returns>
    public static UniverseMapViewMode Sanitize(UniverseMapViewMode mode)
        => Enum.IsDefined(typeof(UniverseMapViewMode), mode) ? mode : UniverseMapViewMode.Volumetric3D;

    /// <summary>Переключает режим 3D ↔ 2D (неизвестное значение трактуется как 3D).</summary>
    /// <param name="mode">Текущий режим.</param>
    /// <returns>Противоположный режим.</returns>
    public static UniverseMapViewMode Toggle(UniverseMapViewMode mode)
        => Sanitize(mode) == UniverseMapViewMode.Planar2D
            ? UniverseMapViewMode.Volumetric3D
            : UniverseMapViewMode.Planar2D;

    /// <summary>Короткая подпись режима для заголовка/статуса.</summary>
    /// <param name="mode">Режим карты.</param>
    /// <returns>«2D» или «3D».</returns>
    public static string Label(UniverseMapViewMode mode)
        => Sanitize(mode) == UniverseMapViewMode.Planar2D ? "2D" : "3D";

    /// <summary>Нормализует поворот в [0; 360), NaN заменяет запасным значением.</summary>
    /// <param name="yawDegrees">Поворот, градусы.</param>
    /// <param name="fallback">Значение при NaN/бесконечности.</param>
    /// <returns>Поворот в допустимом диапазоне.</returns>
    public static double NormalizeYaw(double yawDegrees, double fallback)
    {
        double value = double.IsNaN(yawDegrees) || double.IsInfinity(yawDegrees) ? fallback : yawDegrees;
        double yaw = value % 360.0;
        return yaw < 0.0 ? yaw + 360.0 : yaw;
    }

    /// <summary>Прижимает наклон к ±<see cref="UniverseMapNavigator.PitchLimitDegrees"/>.</summary>
    /// <param name="pitchDegrees">Наклон, градусы.</param>
    /// <param name="fallback">Значение при NaN/бесконечности.</param>
    /// <returns>Наклон в допустимом диапазоне.</returns>
    public static double ClampPitch(double pitchDegrees, double fallback)
    {
        double value = double.IsNaN(pitchDegrees) || double.IsInfinity(pitchDegrees) ? fallback : pitchDegrees;
        return Math.Clamp(value, -UniverseMapNavigator.PitchLimitDegrees, UniverseMapNavigator.PitchLimitDegrees);
    }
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
