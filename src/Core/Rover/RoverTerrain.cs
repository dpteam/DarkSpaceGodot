using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Planets;

namespace DarkSpace.Core.Rover;

/// <summary>Замер рельефа в локальной системе координат сайта (км).</summary>
/// <param name="HeightKm">Высота точки в локальных км относительно уровня сайта (ось Y вверх).</param>
/// <param name="TerrainElevationKm">Абсолютная высота рельефа над опорной сферой планеты, км.</param>
/// <param name="RadiusKm">Опорный радиус планеты, км.</param>
/// <param name="GradientX">Градиент высоты по локальной оси X (восток), км/км.</param>
/// <param name="GradientZ">Градиент высоты по локальной оси Z (юг), км/км.</param>
/// <param name="SlopeDeg">Полный уклон поверхности, градусы.</param>
/// <param name="PitchDeg">Продольный наклон по курсу (в гору положителен), градусы.</param>
/// <param name="RollDeg">Поперечный крен (правый борт выше — положителен), градусы.</param>
/// <param name="Direction">Единичное направление от центра планеты к точке.</param>
public readonly record struct RoverTerrainSample(
    double HeightKm,
    double TerrainElevationKm,
    double RadiusKm,
    double GradientX,
    double GradientZ,
    double SlopeDeg,
    double PitchDeg,
    double RollDeg,
    Vector3D Direction);

/// <summary>
/// Детерминированный сэмплер рельефа <see cref="PlanetTerrain"/> в локальных км сайта.
/// </summary>
/// <remarks>
/// <para>
/// Соглашения локального фрейма (как в <c>docs/landing-plan.md</c>): X — восток, Y — вверх,
/// Z — юг (север = −Z), начало координат — точка сайта на поверхности. Высота берётся из
/// сферической функции <see cref="PlanetTerrain"/> с точной сферической проекцией и плоским
/// диском площадки радиусом 30 м с блендингом до 80 м.
/// </para>
/// <para>
/// Сэмплер не использует генераторы случайных чисел и системное время; результат зависит только
/// от данных планеты, сайта, координат и курса. Газовые гиганты не сажаются — выборка для них
/// бросает <see cref="ArgumentOutOfRangeException"/>.
/// </para>
/// </remarks>
public static class RoverTerrain
{
    /// <summary>Радиус плоского диска площадки, км (30 м).</summary>
    public const double PadFlatRadiusKm = RoverConfig.PadFlatRadiusKm;

    /// <summary>Радиус плавного перехода от площадки к рельефу, км (80 м).</summary>
    public const double PadBlendRadiusKm = RoverConfig.PadBlendRadiusKm;

    /// <summary>Шаг конечных разностей по умолчанию, км (10 м).</summary>
    public const double GradientStepKm = RoverConfig.DefaultGradientStepKm;

    /// <summary>Высота поверхности в локальных км относительно уровня сайта.</summary>
    /// <param name="planet">Данные планеты.</param>
    /// <param name="site">Посадочная площадка (начало локальных координат).</param>
    /// <param name="xKm">Локальная координата X (восток), км.</param>
    /// <param name="zKm">Локальная координата Z (юг), км.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="planet"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Для газового гиганта или нечисловых координат.</exception>
    public static double HeightKm(PlanetData planet, LandingSite site, double xKm, double zKm)
    {
        ArgumentNullException.ThrowIfNull(planet);
        if (planet.Type == PlanetType.GasGiant)
        {
            throw new ArgumentOutOfRangeException(nameof(planet), planet.Type, "Газовые гиганты не сажаются.");
        }

        if (!double.IsFinite(xKm) || !double.IsFinite(zKm))
        {
            throw new ArgumentOutOfRangeException(nameof(xKm), "Локальные координаты должны быть конечными.");
        }

        double radiusKm = ScaleModelV2.Planet(planet.Type).RadiusKm;
        double s = Math.Sqrt((xKm * xKm) + (zKm * zKm));
        double theta = s / radiusKm;

        Vector3D direction = DirectionAt(planet, site, xKm, zKm);
        double terrainElevationKm = PlanetTerrain.ElevationKm(planet, direction);
        double relativeElevationKm = terrainElevationKm - site.ElevationKm;

        double padBlend;
        if (s <= PadFlatRadiusKm)
        {
            padBlend = 0.0;
        }
        else if (s >= PadBlendRadiusKm)
        {
            padBlend = 1.0;
        }
        else
        {
            double u = (s - PadFlatRadiusKm) / (PadBlendRadiusKm - PadFlatRadiusKm);
            padBlend = u * u * (3.0 - (2.0 * u));
        }

        double hKm = relativeElevationKm * padBlend;
        return ((radiusKm + hKm) * Math.Cos(theta)) - radiusKm;
    }

    /// <summary>Возвращает единичное направление от центра планеты к локальной точке.</summary>
    /// <param name="planet">Данные планеты.</param>
    /// <param name="site">Посадочная площадка.</param>
    /// <param name="xKm">Локальная координата X, км.</param>
    /// <param name="zKm">Локальная координата Z, км.</param>
    public static Vector3D DirectionAt(PlanetData planet, LandingSite site, double xKm, double zKm)
    {
        ArgumentNullException.ThrowIfNull(planet);
        Vector3D siteDirection = site.Direction.Length > 1e-12
            ? site.Direction.Normalized()
            : new Vector3D(1.0, 0.0, 0.0);
        double radiusKm = ScaleModelV2.Planet(planet.Type).RadiusKm;
        double s = Math.Sqrt((xKm * xKm) + (zKm * zKm));
        if (s <= 1e-12)
        {
            return siteDirection;
        }

        BuildTangentBasis(siteDirection, out Vector3D east, out Vector3D south);
        Vector3D tangent = ((east * xKm) + (south * zKm)) * (1.0 / s);
        double theta = s / radiusKm;
        return (siteDirection * Math.Cos(theta)) + (tangent * Math.Sin(theta));
    }

    /// <summary>Снимает замер высоты, уклона, продольного наклона и крена в локальной точке.</summary>
    /// <param name="planet">Данные планеты.</param>
    /// <param name="site">Посадочная площадка.</param>
    /// <param name="xKm">Локальная координата X, км.</param>
    /// <param name="zKm">Локальная координата Z, км.</param>
    /// <param name="headingDeg">Курс ровера (0° — север = −Z, 90° — восток = +X).</param>
    /// <param name="gradientStepKm">Шаг конечных разностей, км; ≤ 0 — значение по умолчанию.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="planet"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Для газового гиганта или нечисловых аргументов.</exception>
    public static RoverTerrainSample Sample(
        PlanetData planet,
        LandingSite site,
        double xKm,
        double zKm,
        double headingDeg,
        double gradientStepKm = GradientStepKm)
    {
        ArgumentNullException.ThrowIfNull(planet);
        if (planet.Type == PlanetType.GasGiant)
        {
            throw new ArgumentOutOfRangeException(nameof(planet), planet.Type, "Газовые гиганты не сажаются.");
        }

        if (!double.IsFinite(xKm) || !double.IsFinite(zKm) || !double.IsFinite(headingDeg))
        {
            throw new ArgumentOutOfRangeException(nameof(xKm), "Координаты и курс должны быть конечными.");
        }

        double step = double.IsFinite(gradientStepKm) && gradientStepKm > 0.0 ? gradientStepKm : GradientStepKm;
        double heightKm = HeightKm(planet, site, xKm, zKm);
        double heightLeft = HeightKm(planet, site, xKm - step, zKm);
        double heightRight = HeightKm(planet, site, xKm + step, zKm);
        double heightBack = HeightKm(planet, site, xKm, zKm - step);
        double heightFront = HeightKm(planet, site, xKm, zKm + step);
        double gradientX = (heightRight - heightLeft) / (2.0 * step);
        double gradientZ = (heightFront - heightBack) / (2.0 * step);
        double slopeDeg = Math.Atan(Math.Sqrt((gradientX * gradientX) + (gradientZ * gradientZ))) * (180.0 / Math.PI);

        double headingRad = headingDeg * (Math.PI / 180.0);
        double sin = Math.Sin(headingRad);
        double cos = Math.Cos(headingRad);
        double alongForward = (gradientX * sin) + (gradientZ * -cos);
        double alongRight = (gradientX * cos) + (gradientZ * sin);
        double pitchDeg = Math.Atan(alongForward) * (180.0 / Math.PI);
        double rollDeg = Math.Atan(alongRight) * (180.0 / Math.PI);

        double radiusKm = ScaleModelV2.Planet(planet.Type).RadiusKm;
        Vector3D direction = DirectionAt(planet, site, xKm, zKm);
        double terrainElevationKm = PlanetTerrain.ElevationKm(planet, direction);
        return new RoverTerrainSample(
            heightKm,
            terrainElevationKm,
            radiusKm,
            gradientX,
            gradientZ,
            slopeDeg,
            pitchDeg,
            rollDeg,
            direction);
    }

    private static void BuildTangentBasis(Vector3D siteDirection, out Vector3D east, out Vector3D south)
    {
        // Ось планеты Z; восток = normalize(Z × siteDir), юг = normalize(siteDir × восток) с обратным знаком.
        Vector3D axis = new(0.0, 0.0, 1.0);
        Vector3D eastRaw = Vector3D.Cross(axis, siteDirection);
        if (eastRaw.Length <= 1e-9)
        {
            // Полюс: выбираем произвольный детерминированный базис.
            Vector3D fallback = new(1.0, 0.0, 0.0);
            eastRaw = Vector3D.Cross(fallback, siteDirection);
            if (eastRaw.Length <= 1e-9)
            {
                eastRaw = Vector3D.Cross(new Vector3D(0.0, 1.0, 0.0), siteDirection);
            }
        }

        east = eastRaw.Normalized();
        Vector3D north = Vector3D.Cross(siteDirection, east).Normalized();
        south = north * -1.0;
    }
}
