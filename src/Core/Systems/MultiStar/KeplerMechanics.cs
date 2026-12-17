using System;

namespace DarkSpace.Core.Systems.MultiStar;

/// <summary>
/// Детерминированная кеплеровская механика и иерархические барицентрические координаты.
/// </summary>
/// <remarks>
/// Единицы: длина — AU, масса — M☉, время — секунды (периоды также в юлианских годах),
/// углы — радианы. Третий закон Кеплера в этих единицах: <c>P(лет) = sqrt(a³ / M)</c>.
/// Барицентрические координаты вычисляются рекурсивно: каждый узел иерархии делит
/// относительное смещение между детьми обратно пропорционально их суммарным массам,
/// поэтому суммарный центр масс системы и каждого поддерева равен нулю.
/// </remarks>
public static class KeplerMechanics
{
    private const double TwoPi = 2.0 * Math.PI;
    private const double NewtonTolerance = 1.0e-13;
    private const int NewtonMaxIterations = 32;
    private const int BisectionMaxIterations = 80;

    /// <summary>Нормирует угол в [0; 2π).</summary>
    /// <param name="radians">Угол, рад.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если угол не конечен.</exception>
    public static double NormalizeTwoPi(double radians)
    {
        if (!double.IsFinite(radians))
        {
            throw new ArgumentOutOfRangeException(nameof(radians), radians, "Угол должен быть конечным.");
        }

        double value = radians % TwoPi;
        if (value < 0.0)
        {
            value += TwoPi;
        }

        return value >= TwoPi ? 0.0 : value;
    }

    /// <summary>Нормирует угол в [−π; π).</summary>
    /// <param name="radians">Угол, рад.</param>
    public static double NormalizePi(double radians)
    {
        double value = NormalizeTwoPi(radians);
        return value >= Math.PI ? value - TwoPi : value;
    }

    /// <summary>
    /// Решает уравнение Кеплера <c>M = E − e·sin E</c> методом Ньютона с бисекционным запасом.
    /// </summary>
    /// <param name="meanAnomalyRadians">Средняя аномалия M, рад.</param>
    /// <param name="eccentricity">Эксцентриситет 0 ≤ e &lt; 1.</param>
    /// <returns>Эксцентрическая аномалия E в [0; 2π).</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если M не конечна или e вне [0; 1).</exception>
    public static double SolveEccentricAnomaly(double meanAnomalyRadians, double eccentricity)
    {
        if (!double.IsFinite(meanAnomalyRadians))
        {
            throw new ArgumentOutOfRangeException(nameof(meanAnomalyRadians), meanAnomalyRadians, "Средняя аномалия должна быть конечной.");
        }

        if (!double.IsFinite(eccentricity) || eccentricity < 0.0 || eccentricity >= 1.0)
        {
            throw new ArgumentOutOfRangeException(nameof(eccentricity), eccentricity, "Эксцентриситет должен быть в диапазоне [0; 1).");
        }

        double mean = NormalizeTwoPi(meanAnomalyRadians);
        if (eccentricity == 0.0)
        {
            return mean;
        }

        double eccentricAnomaly = mean + (eccentricity * Math.Sin(mean));
        for (int i = 0; i < NewtonMaxIterations; i++)
        {
            double f = eccentricAnomaly - (eccentricity * Math.Sin(eccentricAnomaly)) - mean;
            double derivative = 1.0 - (eccentricity * Math.Cos(eccentricAnomaly));
            if (Math.Abs(f) < NewtonTolerance)
            {
                return NormalizeTwoPi(eccentricAnomaly);
            }

            double step = f / derivative;
            eccentricAnomaly -= step;
            if (Math.Abs(step) < NewtonTolerance)
            {
                return NormalizeTwoPi(eccentricAnomaly);
            }
        }

        // Гарантированный запас для очень больших e: функция E − e·sin E монотонна на [0; 2π].
        double low = 0.0;
        double high = TwoPi;
        for (int i = 0; i < BisectionMaxIterations; i++)
        {
            double mid = 0.5 * (low + high);
            double value = mid - (eccentricity * Math.Sin(mid)) - mean;
            if (Math.Abs(value) < NewtonTolerance)
            {
                return mid;
            }

            if (value < 0.0)
            {
                low = mid;
            }
            else
            {
                high = mid;
            }
        }

        return 0.5 * (low + high);
    }

    /// <summary>Истинная аномалия по эксцентрической.</summary>
    /// <param name="eccentricAnomalyRadians">Эксцентрическая аномалия E, рад.</param>
    /// <param name="eccentricity">Эксцентриситет 0 ≤ e &lt; 1.</param>
    public static double TrueAnomalyFromEccentric(double eccentricAnomalyRadians, double eccentricity)
    {
        if (!double.IsFinite(eccentricAnomalyRadians) || !double.IsFinite(eccentricity) || eccentricity < 0.0 || eccentricity >= 1.0)
        {
            throw new ArgumentOutOfRangeException(nameof(eccentricity), eccentricity, "Некорректные аргументы истинной аномалии.");
        }

        double half = 0.5 * eccentricAnomalyRadians;
        double y = Math.Sqrt(1.0 + eccentricity) * Math.Sin(half);
        double x = Math.Sqrt(1.0 - eccentricity) * Math.Cos(half);
        return 2.0 * Math.Atan2(y, x);
    }

    /// <summary>Эксцентрическая аномалия по истинной.</summary>
    /// <param name="trueAnomalyRadians">Истинная аномалия ν, рад.</param>
    /// <param name="eccentricity">Эксцентриситет 0 ≤ e &lt; 1.</param>
    public static double EccentricAnomalyFromTrue(double trueAnomalyRadians, double eccentricity)
    {
        if (!double.IsFinite(trueAnomalyRadians) || !double.IsFinite(eccentricity) || eccentricity < 0.0 || eccentricity >= 1.0)
        {
            throw new ArgumentOutOfRangeException(nameof(eccentricity), eccentricity, "Некорректные аргументы эксцентрической аномалии.");
        }

        double half = 0.5 * trueAnomalyRadians;
        double y = Math.Sqrt(1.0 - eccentricity) * Math.Sin(half);
        double x = Math.Sqrt(1.0 + eccentricity) * Math.Cos(half);
        return 2.0 * Math.Atan2(y, x);
    }

    /// <summary>Средняя аномалия по истинной (через эксцентрическую).</summary>
    /// <param name="trueAnomalyRadians">Истинная аномалия ν, рад.</param>
    /// <param name="eccentricity">Эксцентриситет 0 ≤ e &lt; 1.</param>
    public static double MeanAnomalyFromTrue(double trueAnomalyRadians, double eccentricity)
    {
        double eccentricAnomaly = EccentricAnomalyFromTrue(trueAnomalyRadians, eccentricity);
        return eccentricAnomaly - (eccentricity * Math.Sin(eccentricAnomaly));
    }

    /// <summary>Радиус орбиты на истинной аномалии: <c>r = a(1 − e²) / (1 + e·cos ν)</c>.</summary>
    /// <param name="semiMajorAxisAu">Большая полуось, AU.</param>
    /// <param name="eccentricity">Эксцентриситет.</param>
    /// <param name="trueAnomalyRadians">Истинная аномалия, рад.</param>
    public static double RadiusAu(double semiMajorAxisAu, double eccentricity, double trueAnomalyRadians)
    {
        if (!double.IsFinite(semiMajorAxisAu) || semiMajorAxisAu <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(semiMajorAxisAu), semiMajorAxisAu, "Большая полуось должна быть положительной.");
        }

        if (!double.IsFinite(eccentricity) || eccentricity < 0.0 || eccentricity >= 1.0)
        {
            throw new ArgumentOutOfRangeException(nameof(eccentricity), eccentricity, "Эксцентриситет должен быть в диапазоне [0; 1).");
        }

        if (!double.IsFinite(trueAnomalyRadians))
        {
            throw new ArgumentOutOfRangeException(nameof(trueAnomalyRadians), trueAnomalyRadians, "Истинная аномалия должна быть конечной.");
        }

        return semiMajorAxisAu * (1.0 - (eccentricity * eccentricity)) / (1.0 + (eccentricity * Math.Cos(trueAnomalyRadians)));
    }

    /// <summary>Период по третьему закону Кеплера в годах: <c>sqrt(a³ / M)</c>.</summary>
    /// <param name="semiMajorAxisAu">Большая полуось, AU.</param>
    /// <param name="totalMassSolar">Суммарная масса, M☉.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если a или M не положительны/не конечны.</exception>
    public static double PeriodYears(double semiMajorAxisAu, double totalMassSolar)
    {
        if (!double.IsFinite(semiMajorAxisAu) || semiMajorAxisAu <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(semiMajorAxisAu), semiMajorAxisAu, "Большая полуось должна быть положительной.");
        }

        if (!double.IsFinite(totalMassSolar) || totalMassSolar <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(totalMassSolar), totalMassSolar, "Масса должна быть положительной.");
        }

        return Math.Sqrt((semiMajorAxisAu * semiMajorAxisAu * semiMajorAxisAu) / totalMassSolar);
    }

    /// <summary>Период по третьему закону Кеплера в секундах.</summary>
    /// <param name="semiMajorAxisAu">Большая полуось, AU.</param>
    /// <param name="totalMassSolar">Суммарная масса, M☉.</param>
    public static double PeriodSeconds(double semiMajorAxisAu, double totalMassSolar)
        => PeriodYears(semiMajorAxisAu, totalMassSolar) * MultiStarCatalog.JulianYearSeconds;

    /// <summary>
    /// Относительное положение вторичного ребёнка относительно первичного в системе координат
    /// наблюдателя (X, Y — картинная плоскость, Z — к наблюдателю; наклонение i от картинной плоскости).
    /// </summary>
    /// <param name="orbit">Орбитальный узел.</param>
    /// <param name="timeSeconds">Время, с.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="orbit"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если элементы орбиты или время недопустимы.</exception>
    public static MultiStarVec3 RelativePositionAu(MultiStarOrbit orbit, double timeSeconds)
    {
        ArgumentNullException.ThrowIfNull(orbit);
        if (!double.IsFinite(timeSeconds))
        {
            throw new ArgumentOutOfRangeException(nameof(timeSeconds), timeSeconds, "Время должно быть конечным.");
        }

        if (!double.IsFinite(orbit.PeriodSeconds) || orbit.PeriodSeconds <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(orbit), orbit.PeriodSeconds, "Период орбиты должен быть положительным.");
        }

        double meanMotion = TwoPi / orbit.PeriodSeconds;
        double meanAnomaly = orbit.MeanAnomalyEpochRadians + (meanMotion * timeSeconds);
        double eccentricAnomaly = SolveEccentricAnomaly(meanAnomaly, orbit.Eccentricity);
        double trueAnomaly = TrueAnomalyFromEccentric(eccentricAnomaly, orbit.Eccentricity);
        double radius = RadiusAu(orbit.SemiMajorAxisAu, orbit.Eccentricity, trueAnomaly);
        double theta = trueAnomaly + orbit.ArgumentOfPeriastronRadians;
        double u = radius * Math.Cos(theta);
        double v = radius * Math.Sin(theta);
        double cosInclination = Math.Cos(orbit.InclinationRadians);
        double sinInclination = Math.Sin(orbit.InclinationRadians);
        return new MultiStarVec3(u, v * cosInclination, v * sinInclination);
    }

    /// <summary>
    /// Вычисляет барицентрические положения всех звёзд системы в момент времени.
    /// </summary>
    /// <param name="system">Кратная система.</param>
    /// <param name="timeSeconds">Модельное время, с.</param>
    /// <returns>Массив позиций длиной <see cref="MultiStarSystem.StarCount"/> (индекс = индекс звезды).</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="system"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Если ссылки в иерархии некорректны.</exception>
    public static MultiStarVec3[] ComputeStarPositionsAu(MultiStarSystem system, double timeSeconds)
    {
        ArgumentNullException.ThrowIfNull(system);
        if (!double.IsFinite(timeSeconds))
        {
            throw new ArgumentOutOfRangeException(nameof(timeSeconds), timeSeconds, "Время должно быть конечным.");
        }

        var positions = new MultiStarVec3[system.Stars.Count];
        for (int i = 0; i < system.Orbits.Count; i++)
        {
            MultiStarOrbit orbit = system.Orbits[i];
            if (orbit.ParentOrbitIndex < 0)
            {
                ResolveOrbit(system, i, MultiStarVec3.Zero, timeSeconds, positions, 0);
            }
        }

        return positions;
    }

    /// <summary>Барицентр системы в момент времени (взвешенное по массам среднее позиций).</summary>
    /// <param name="system">Кратная система.</param>
    /// <param name="timeSeconds">Модельное время, с.</param>
    public static MultiStarVec3 ComputeBarycenterAu(MultiStarSystem system, double timeSeconds)
    {
        ArgumentNullException.ThrowIfNull(system);
        MultiStarVec3[] positions = ComputeStarPositionsAu(system, timeSeconds);
        double totalMass = 0.0;
        double x = 0.0;
        double y = 0.0;
        double z = 0.0;
        for (int i = 0; i < system.Stars.Count; i++)
        {
            double mass = system.Stars[i].MassSolar;
            totalMass += mass;
            x += positions[i].X * mass;
            y += positions[i].Y * mass;
            z += positions[i].Z * mass;
        }

        if (!(totalMass > 0.0))
        {
            return MultiStarVec3.Zero;
        }

        return new MultiStarVec3(x / totalMass, y / totalMass, z / totalMass);
    }

    private static void ResolveOrbit(
        MultiStarSystem system,
        int orbitIndex,
        MultiStarVec3 basePosition,
        double timeSeconds,
        MultiStarVec3[] positions,
        int depth)
    {
        if (orbitIndex < 0 || orbitIndex >= system.Orbits.Count || depth > 32)
        {
            throw new ArgumentException($"Некорректная ссылка на орбиту {orbitIndex} в иерархии.", nameof(system));
        }

        MultiStarOrbit orbit = system.Orbits[orbitIndex];
        MultiStarVec3 relative = RelativePositionAu(orbit, timeSeconds);
        double massPrimary = orbit.PrimaryMassSolar;
        double massSecondary = orbit.SecondaryMassSolar;
        double total = massPrimary + massSecondary;
        if (!(total > 0.0) || !double.IsFinite(total))
        {
            throw new ArgumentException($"Орбита {orbit.Id} имеет некорректные массы подсистем.", nameof(system));
        }

        // r_primary = −r · m_secondary / M, r_secondary = +r · m_primary / M.
        MultiStarVec3 primaryOffset = relative * (-massSecondary / total);
        MultiStarVec3 secondaryOffset = relative * (massPrimary / total);
        ResolveChild(system, orbit.PrimaryIsStar, orbit.PrimaryIndex, basePosition + primaryOffset, timeSeconds, positions, depth);
        ResolveChild(system, orbit.SecondaryIsStar, orbit.SecondaryIndex, basePosition + secondaryOffset, timeSeconds, positions, depth);
    }

    private static void ResolveChild(
        MultiStarSystem system,
        bool isStar,
        int childIndex,
        MultiStarVec3 position,
        double timeSeconds,
        MultiStarVec3[] positions,
        int depth)
    {
        if (isStar)
        {
            if (childIndex < 0 || childIndex >= positions.Length)
            {
                throw new ArgumentException($"Некорректная ссылка на звезду {childIndex} в иерархии.");
            }

            positions[childIndex] = position;
            return;
        }

        ResolveOrbit(system, childIndex, position, timeSeconds, positions, depth + 1);
    }
}
