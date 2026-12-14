using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Physics;

namespace DarkSpace.Core.Systems.Orbital;

/// <summary>
/// Шкала звёздной системы: размеры тел и расстояния, согласованные между моделью и рендером.
/// </summary>
/// <remarks>
/// <para>
/// Пропорции взяты из Солнечной системы (вариант C плана масштаба): звезда занимает не более
/// 1.5 % внутренней орбиты, планеты — доли процента, станция меньше любой планеты, орбиты идут
/// геометрическим шагом 1.4 от 200 SU. SU остаётся условной единицей, но законы Кеплера и
/// Циолковского сходятся внутри неё.
/// </para>
/// <para>
/// Единая точка истины: и <see cref="StarSystemModel"/>, и слои представления (карта, полёт)
/// берут размеры отсюда, поэтому «всё сходится».
/// </para>
/// </remarks>
public static class SystemScale
{
    /// <summary>Большая полуось самой внутренней орбиты (SU).</summary>
    public const double InnerOrbit = 200.0;

    /// <summary>Отношение соседних орбит (геометрическая прогрессия — как титус-боде, но проще).</summary>
    public const double OrbitRatio = 1.4;

    /// <summary>Длина сглаживания гравитации (SU) — убирает сингулярность в ядре звезды.</summary>
    public const double GravitySoftening = 0.05;

    /// <summary>Зазор между поверхностью планеты и точкой стыковки (SU).</summary>
    public const double DockingMargin = 0.01;

    /// <summary>Радиус станции (SU). Меньше любой планеты.</summary>
    public const double StationRadius = 0.006;

    /// <summary>Зазор между станцией и точкой стыковки (SU).</summary>
    public const double StationDockMargin = 0.008;

    /// <summary>Во сколько раз орбита станции дальше радиуса планеты-хозяина.</summary>
    public const double StationOrbitScale = 1.5;

    /// <summary>Дополнительный отступ орбиты станции от поверхности планеты-хозяина (SU).</summary>
    public const double StationOrbitClearance = 0.05;

    /// <summary>Минимальная орбитальная скорость станции вокруг планеты (SU/с).</summary>
    public const double StationOrbitSpeedMin = 0.002;

    /// <summary>Максимальная орбитальная скорость станции вокруг планеты (SU/с).</summary>
    public const double StationOrbitSpeedMax = 0.008;

    /// <summary>Максимальная большая полуось, до которой тянется геометрическое распределение (SU).</summary>
    public const double MaxOrbit = 9000.0;

    /// <summary>Минимальная скорость подлёта вблизи звезды, станции или планеты (SU/с).</summary>
    public const double ApproachMinSpeed = 0.02;

    /// <summary>Тормозное ускорение лимитера подлёта (SU/с²); совпадает с <see cref="ShipPhysicsProfile.SpeedAcceleration"/> по умолчанию.</summary>
    public const double ApproachDecel = 0.5;

    /// <summary>Множитель орбиты станции при расчёте радиуса локальной системы отсчёта планеты.</summary>
    public const double LocalFrameOrbitFactor = 2.5;

    /// <summary>Множитель радиуса планеты при расчёте радиуса локальной системы отсчёта.</summary>
    public const double LocalFramePlanetFactor = 8.0;

    /// <summary>
    /// Радиус звезды (SU) по спектральному классу. Пропорции близки к солнечным: от O (3.0 SU)
    /// до M (0.6 SU); компактные объекты (нейтронная звезда, чёрная дыра) — 0.05 SU.
    /// </summary>
    public static double StarRadius(SpectralClass star) => star switch
    {
        SpectralClass.O => 3.0,
        SpectralClass.B => 2.6,
        SpectralClass.A => 2.2,
        SpectralClass.F => 1.7,
        SpectralClass.G => 1.4,
        SpectralClass.K => 1.0,
        SpectralClass.M => 0.6,
        SpectralClass.NeutronStar => 0.05,
        SpectralClass.Binary => 1.6,
        SpectralClass.BlackHole => 0.05,
        _ => 1.2,
    };

    /// <summary>Радиус планеты (SU) по её типу. Газовые гиганты 0.24 SU, каменистые 0.012 SU.</summary>
    public static double PlanetRadius(PlanetType type) => type switch
    {
        PlanetType.GasGiant => 0.24,
        PlanetType.Ice => 0.07,
        PlanetType.Oceanic => 0.025,
        PlanetType.Jungle => 0.022,
        PlanetType.Exotic => 0.018,
        PlanetType.Toxic => 0.018,
        PlanetType.Radioactive => 0.016,
        PlanetType.Volcanic => 0.015,
        PlanetType.Desert => 0.014,
        PlanetType.Rocky => 0.012,
        _ => 0.015,
    };

    /// <summary>
    /// Гравитационный параметр μ звезды (SU³/с²) по спектральному классу. Размер и масса растут
    /// согласованно (крупнее звезда — сильнее гравитация), поэтому периоды орбит «звучат» правдоподобно.
    /// </summary>
    public static double GravitationalParameter(SpectralClass star) => star switch
    {
        SpectralClass.O => 1600.0,
        SpectralClass.B => 1350.0,
        SpectralClass.A => 1100.0,
        SpectralClass.F => 850.0,
        SpectralClass.G => 640.0,
        SpectralClass.K => 470.0,
        SpectralClass.M => 330.0,
        SpectralClass.NeutronStar => 2000.0,
        SpectralClass.Binary => 850.0,
        SpectralClass.BlackHole => 2400.0,
        _ => 500.0,
    };

    /// <summary>Большая полуось орбиты планеты с индексом <paramref name="index"/> (геометрический шаг).</summary>
    /// <param name="index">Индекс планеты (0 — ближайшая к звезде).</param>
    public static double OrbitSemiMajorAxis(int index)
    {
        double a = InnerOrbit * Math.Pow(OrbitRatio, Math.Max(0, index));
        return Math.Min(a, MaxOrbit);
    }

    /// <summary>
    /// Радиус орбиты станции вокруг планеты-хозяина: <c>R_планеты · 1.5 + 0.05</c> SU.
    /// </summary>
    /// <param name="hostPlanetRadius">Радиус планеты-хозяина (SU).</param>
    public static double StationOrbitRadius(double hostPlanetRadius)
        => (Math.Max(0.0, hostPlanetRadius) * StationOrbitScale) + StationOrbitClearance;

    /// <summary>
    /// Радиус локальной системы отсчёта планеты для <c>EliteAligned</c>:
    /// <c>max(2.5 · R_орбиты_станции, 8 · R_планеты)</c>. Внутри этой зоны позиция и скорость
    /// корабля считаются относительно планеты (станция входит в зону хозяина).
    /// </summary>
    /// <param name="planetRadius">Радиус планеты (SU).</param>
    public static double LocalFrameRadius(double planetRadius)
    {
        double radius = Math.Max(0.0, planetRadius);
        return Math.Max(LocalFrameOrbitFactor * StationOrbitRadius(radius), LocalFramePlanetFactor * radius);
    }
}
