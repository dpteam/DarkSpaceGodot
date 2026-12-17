using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Systems.MultiStar;

/// <summary>
/// Детерминированное расписание звёздных затмений и планетных транзитов.
/// </summary>
/// <remarks>
/// <para>
/// Для пары на орбите соединения (линия взгляда вдоль Z) происходят при долготах
/// <c>ν + ω = π/2</c> и <c>3π/2</c>. Момент соединения находится точно через уравнение Кеплера,
/// прицельный параметр — <c>b = r(ν)·|cos i|</c>; затмение возможно при <c>b &lt; R₁ + R₂</c>.
/// Длительность оценивается по линейной скорости проекции вблизи соединения:
/// <c>Δt = 2·sqrt((R₁+R₂)² − b²) / (r·dν/dt)</c>.
/// </para>
/// <para>
/// Расписание детерминировано (без часов и ГПСЧ), события отсортированы по пику, затем по
/// индексу орбиты/типу/индексам звёзд. Звёздные затмения считаются для узлов, оба ребёнка
/// которых — звёзды; для вложенных орбит с составным ребёнком — только внутренние пары.
/// </para>
/// </remarks>
public static class MultiStarEclipses
{
    private const double TwoPi = 2.0 * Math.PI;
    private const double Epsilon = 1.0e-12;

    /// <summary>Расчётное время, с.</summary>
    /// <param name="orbit">Орбита пары.</param>
    /// <param name="primaryRadiusAu">Радиус первичной звезды, AU.</param>
    /// <param name="secondaryRadiusAu">Радиус вторичной звезды, AU.</param>
    /// <returns>Истина, если хотя бы одно из двух соединений даёт перекрытие дисков.</returns>
    public static bool CanEclipse(MultiStarOrbit orbit, double primaryRadiusAu, double secondaryRadiusAu)
    {
        ArgumentNullException.ThrowIfNull(orbit);
        if (!(primaryRadiusAu > 0.0) || !(secondaryRadiusAu > 0.0) || !double.IsFinite(primaryRadiusAu) || !double.IsFinite(secondaryRadiusAu))
        {
            return false;
        }

        if (!(orbit.SemiMajorAxisAu > 0.0) || orbit.Eccentricity < 0.0 || orbit.Eccentricity >= 1.0 || !double.IsFinite(orbit.Eccentricity))
        {
            return false;
        }

        double sumRadii = primaryRadiusAu + secondaryRadiusAu;
        double cosI = Math.Abs(Math.Cos(orbit.InclinationRadians));
        for (int conjunction = 0; conjunction < 2; conjunction++)
        {
            double nu = ConjunctionTrueAnomaly(orbit.ArgumentOfPeriastronRadians, conjunction == 1);
            double r = KeplerMechanics.RadiusAu(orbit.SemiMajorAxisAu, orbit.Eccentricity, nu);
            if (r * cosI < sumRadii - Epsilon)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Истинная аномалия в момент соединения (0 — ν+ω=π/2, 1 — ν+ω=3π/2), в [0; 2π).</summary>
    /// <param name="argumentOfPeriastronRadians">Аргумент перицентра ω, рад.</param>
    /// <param name="second">Истина для второго соединения.</param>
    public static double ConjunctionTrueAnomaly(double argumentOfPeriastronRadians, bool second)
    {
        double target = (second ? 1.5 * Math.PI : 0.5 * Math.PI) - argumentOfPeriastronRadians;
        return KeplerMechanics.NormalizeTwoPi(target);
    }

    /// <summary>Расстояние в соединении, AU.</summary>
    /// <param name="orbit">Орбита.</param>
    /// <param name="second">Истина для второго соединения.</param>
    public static double ConjunctionSeparationAu(MultiStarOrbit orbit, bool second)
    {
        ArgumentNullException.ThrowIfNull(orbit);
        double nu = ConjunctionTrueAnomaly(orbit.ArgumentOfPeriastronRadians, second);
        return KeplerMechanics.RadiusAu(orbit.SemiMajorAxisAu, orbit.Eccentricity, nu);
    }

    /// <summary>
    /// Строит расписание звёздных затмений в окне [<paramref name="startSeconds"/>; start + window].
    /// </summary>
    /// <param name="system">Кратная система.</param>
    /// <param name="startSeconds">Начало окна, с (может быть отрицательным).</param>
    /// <param name="windowSeconds">Длина окна, с (≥ 0).</param>
    /// <param name="maxEvents">Максимум событий в результате (≥ 1).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="system"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если параметры окна/лимита некорректны.</exception>
    public static List<MultiStarEclipseEvent> ComputeSchedule(
        MultiStarSystem system,
        double startSeconds,
        double windowSeconds,
        int maxEvents = 64)
    {
        ArgumentNullException.ThrowIfNull(system);
        ValidateWindow(startSeconds, windowSeconds, maxEvents);

        var events = new List<MultiStarEclipseEvent>();
        double endSeconds = startSeconds + windowSeconds;
        for (int i = 0; i < system.Orbits.Count; i++)
        {
            MultiStarOrbit orbit = system.Orbits[i];
            if (!orbit.PrimaryIsStar || !orbit.SecondaryIsStar)
            {
                continue;
            }

            if (!HasValidStar(system, orbit.PrimaryIndex) || !HasValidStar(system, orbit.SecondaryIndex))
            {
                continue;
            }

            MultiStarStar primary = system.Stars[orbit.PrimaryIndex];
            MultiStarStar secondary = system.Stars[orbit.SecondaryIndex];
            AppendPairEvents(
                orbit,
                orbit.PeriodSeconds,
                orbit.PrimaryIndex,
                orbit.SecondaryIndex,
                primary.RadiusAu,
                secondary.RadiusAu,
                primary.LuminositySolar,
                secondary.LuminositySolar,
                planetTransit: false,
                hostStarIndex: -1,
                startSeconds,
                endSeconds,
                maxEvents,
                events);
        }

        SortEvents(events);
        if (events.Count > maxEvents)
        {
            events.RemoveRange(maxEvents, events.Count - maxEvents);
        }

        return events;
    }

    /// <summary>
    /// Строит расписание транзитов планеты по диску звезды-хозяина (круговая/эллиптическая орбита).
    /// </summary>
    /// <param name="system">Кратная система.</param>
    /// <param name="hostStarIndex">Индекс звезды-хозяина.</param>
    /// <param name="orbitRadiusAu">Большая полуось орбиты планеты, AU.</param>
    /// <param name="planetRadiusAu">Радиус планеты, AU.</param>
    /// <param name="eccentricity">Эксцентриситет орбиты [0; 1).</param>
    /// <param name="inclinationRadians">Наклонение орбиты к картинной плоскости, рад.</param>
    /// <param name="argumentOfPeriastronRadians">Аргумент перицентра, рад.</param>
    /// <param name="meanAnomalyEpochRadians">Средняя аномалия на эпоху, рад.</param>
    /// <param name="startSeconds">Начало окна, с.</param>
    /// <param name="windowSeconds">Длина окна, с.</param>
    /// <param name="maxEvents">Максимум событий.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если параметры некорректны.</exception>
    public static List<MultiStarEclipseEvent> ComputeTransitSchedule(
        MultiStarSystem system,
        int hostStarIndex,
        double orbitRadiusAu,
        double planetRadiusAu,
        double eccentricity,
        double inclinationRadians,
        double argumentOfPeriastronRadians,
        double meanAnomalyEpochRadians,
        double startSeconds,
        double windowSeconds,
        int maxEvents = 32)
    {
        ArgumentNullException.ThrowIfNull(system);
        ValidateWindow(startSeconds, windowSeconds, maxEvents);
        if (!HasValidStar(system, hostStarIndex))
        {
            throw new ArgumentOutOfRangeException(nameof(hostStarIndex), hostStarIndex, "Индекс звезды-хозяина вне диапазона.");
        }

        if (!double.IsFinite(orbitRadiusAu) || orbitRadiusAu <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(orbitRadiusAu), orbitRadiusAu, "Радиус орбиты должен быть положительным.");
        }

        if (!double.IsFinite(planetRadiusAu) || planetRadiusAu <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(planetRadiusAu), planetRadiusAu, "Радиус планеты должен быть положительным.");
        }

        if (!double.IsFinite(eccentricity) || eccentricity < 0.0 || eccentricity >= 1.0)
        {
            throw new ArgumentOutOfRangeException(nameof(eccentricity), eccentricity, "Эксцентриситет должен быть в [0; 1).");
        }

        if (!double.IsFinite(inclinationRadians) || !double.IsFinite(argumentOfPeriastronRadians) || !double.IsFinite(meanAnomalyEpochRadians))
        {
            throw new ArgumentOutOfRangeException(nameof(inclinationRadians), inclinationRadians, "Углы орбиты должны быть конечными.");
        }

        MultiStarStar host = system.Stars[hostStarIndex];
        if (!(host.MassSolar > 0.0) || !double.IsFinite(host.MassSolar))
        {
            throw new ArgumentOutOfRangeException(nameof(hostStarIndex), hostStarIndex, "Масса звезды-хозяина должна быть положительной.");
        }

        double periodYears = KeplerMechanics.PeriodYears(orbitRadiusAu, host.MassSolar);
        var orbit = new MultiStarOrbit
        {
            Index = -1,
            Id = "T-" + host.Id,
            SemiMajorAxisAu = orbitRadiusAu,
            Eccentricity = eccentricity,
            PeriodYears = periodYears,
            MeanAnomalyEpochRadians = meanAnomalyEpochRadians,
            ArgumentOfPeriastronRadians = argumentOfPeriastronRadians,
            InclinationRadians = inclinationRadians,
        };

        var events = new List<MultiStarEclipseEvent>();
        AppendPairEvents(
            orbit,
            periodYears * MultiStarCatalog.JulianYearSeconds,
            hostStarIndex,
            -1,
            host.RadiusAu,
            planetRadiusAu,
            host.LuminositySolar,
            0.0,
            planetTransit: true,
            hostStarIndex: hostStarIndex,
            startSeconds,
            startSeconds + windowSeconds,
            maxEvents,
            events);
        SortEvents(events);
        if (events.Count > maxEvents)
        {
            events.RemoveRange(maxEvents, events.Count - maxEvents);
        }

        return events;
    }

    /// <summary>Площадь пересечения двух кругов радиусов r1 и r2 на расстоянии d между центрами.</summary>
    /// <param name="distance">Расстояние между центрами.</param>
    /// <param name="radius1">Радиус первого круга.</param>
    /// <param name="radius2">Радиус второго круга.</param>
    public static double CircleOverlapArea(double distance, double radius1, double radius2)
    {
        if (!(radius1 > 0.0) || !(radius2 > 0.0) || !double.IsFinite(distance) || distance < 0.0)
        {
            return 0.0;
        }

        if (distance >= radius1 + radius2)
        {
            return 0.0;
        }

        double minRadius = Math.Min(radius1, radius2);
        if (distance <= Math.Abs(radius1 - radius2))
        {
            return Math.PI * minRadius * minRadius;
        }

        double d2 = distance * distance;
        double r1Sq = radius1 * radius1;
        double r2Sq = radius2 * radius2;
        double cosAlpha = Math.Clamp((d2 + r1Sq - r2Sq) / (2.0 * distance * radius1), -1.0, 1.0);
        double cosBeta = Math.Clamp((d2 + r2Sq - r1Sq) / (2.0 * distance * radius2), -1.0, 1.0);
        double alpha = Math.Acos(cosAlpha);
        double beta = Math.Acos(cosBeta);
        double product = (-distance + radius1 + radius2) * (distance + radius1 - radius2) * (distance - radius1 + radius2) * (distance + radius1 + radius2);
        double term = 0.5 * Math.Sqrt(Math.Max(0.0, product));
        double area = (r1Sq * alpha) + (r2Sq * beta) - term;
        return Math.Max(0.0, area);
    }

    private static void AppendPairEvents(
        MultiStarOrbit orbit,
        double periodSeconds,
        int primaryIndex,
        int secondaryIndex,
        double primaryRadiusAu,
        double secondaryRadiusAu,
        double primaryLuminosity,
        double secondaryLuminosity,
        bool planetTransit,
        int hostStarIndex,
        double startSeconds,
        double endSeconds,
        int maxEvents,
        List<MultiStarEclipseEvent> events)
    {
        if (!(periodSeconds > 0.0) || !double.IsFinite(periodSeconds))
        {
            return;
        }

        if (!(primaryRadiusAu > 0.0) || !(secondaryRadiusAu > 0.0))
        {
            return;
        }

        double eccentricity = orbit.Eccentricity;
        if (!double.IsFinite(eccentricity) || eccentricity < 0.0 || eccentricity >= 1.0)
        {
            return;
        }

        double semiMajorAxis = orbit.SemiMajorAxisAu;
        if (!(semiMajorAxis > 0.0) || !double.IsFinite(semiMajorAxis))
        {
            return;
        }

        double argument = orbit.ArgumentOfPeriastronRadians;
        double inclination = orbit.InclinationRadians;
        double meanEpoch = orbit.MeanAnomalyEpochRadians;
        double cosInclination = Math.Abs(Math.Cos(inclination));
        double sinInclination = Math.Sin(inclination);
        double sumRadii = primaryRadiusAu + secondaryRadiusAu;
        double totalLuminosity = primaryLuminosity + secondaryLuminosity;

        for (int conjunction = 0; conjunction < 2; conjunction++)
        {
            double nu = ConjunctionTrueAnomaly(argument, conjunction == 1);
            double rConjunction = KeplerMechanics.RadiusAu(semiMajorAxis, eccentricity, nu);
            double impact = rConjunction * cosInclination;
            if (impact >= sumRadii - Epsilon)
            {
                continue;
            }

            double meanAtConjunction = KeplerMechanics.MeanAnomalyFromTrue(nu, eccentricity);
            double phaseTime = KeplerMechanics.NormalizeTwoPi(meanAtConjunction - meanEpoch) * periodSeconds / TwoPi;
            double firstIndexReal = Math.Ceiling(((startSeconds - phaseTime) / periodSeconds) - Epsilon);
            double lastIndexReal = Math.Floor(((endSeconds - phaseTime) / periodSeconds) + Epsilon);
            if (!double.IsFinite(firstIndexReal) || !double.IsFinite(lastIndexReal) || lastIndexReal < firstIndexReal)
            {
                continue;
            }

            // Защита от огромных окон: не более maxEvents итераций на одно соединение.
            double countReal = lastIndexReal - firstIndexReal + 1.0;
            if (countReal > maxEvents)
            {
                lastIndexReal = firstIndexReal + maxEvents - 1.0;
            }

            long firstIndex = (long)firstIndexReal;
            long lastIndex = (long)lastIndexReal;
            if (lastIndex >= firstIndex + maxEvents)
            {
                lastIndex = firstIndex + maxEvents - 1;
            }

            double sinTheta = Math.Sin(nu + argument);
            bool secondaryInFront = sinTheta * sinInclination > 0.0;
            if (planetTransit && !secondaryInFront)
            {
                continue;
            }

            double rFront = secondaryInFront ? secondaryRadiusAu : primaryRadiusAu;
            double rBack = secondaryInFront ? primaryRadiusAu : secondaryRadiusAu;
            double lFront = secondaryInFront ? secondaryLuminosity : primaryLuminosity;
            double lBack = secondaryInFront ? primaryLuminosity : secondaryLuminosity;
            int frontIndex = planetTransit ? -1 : (secondaryInFront ? secondaryIndex : primaryIndex);
            int backIndex = planetTransit ? hostStarIndex : (secondaryInFront ? primaryIndex : secondaryIndex);

            double overlapArea = CircleOverlapArea(impact, rFront, rBack);
            double dimming;
            EclipseEventKind kind;
            if (planetTransit)
            {
                dimming = rBack > 0.0 ? overlapArea / (Math.PI * rBack * rBack) : 0.0;
                kind = EclipseEventKind.PlanetTransit;
            }
            else
            {
                double coveredFraction = rBack > 0.0 ? overlapArea / (Math.PI * rBack * rBack) : 0.0;
                dimming = totalLuminosity > 0.0 ? Math.Clamp(lBack * coveredFraction / totalLuminosity, 0.0, 1.0) : 0.0;
                bool primaryEclipsed = lBack > lFront || (lBack == lFront && backIndex < frontIndex);
                kind = primaryEclipsed ? EclipseEventKind.Primary : EclipseEventKind.Secondary;
            }

            double n = TwoPi / periodSeconds;
            double oneMinusESq = 1.0 - (eccentricity * eccentricity);
            double cosNu = Math.Cos(nu);
            double nuDot = n * (1.0 + (eccentricity * cosNu)) * (1.0 + (eccentricity * cosNu)) / Math.Pow(oneMinusESq, 1.5);
            double speed = rConjunction * nuDot;
            double halfChordSq = (sumRadii * sumRadii) - (impact * impact);
            if (!(halfChordSq > 0.0) || !(speed > 0.0) || !double.IsFinite(speed))
            {
                continue;
            }

            double halfDuration = Math.Sqrt(halfChordSq) / speed;
            if (!(halfDuration > 0.0) || !double.IsFinite(halfDuration))
            {
                continue;
            }

            bool isTotal;
            bool isAnnular;
            if (planetTransit)
            {
                isTotal = impact + secondaryRadiusAu <= primaryRadiusAu + 1.0e-12;
                isAnnular = false;
            }
            else
            {
                isTotal = impact + rBack <= rFront + 1.0e-12;
                isAnnular = !isTotal && impact + rFront <= rBack - 1.0e-12;
            }

            for (long k = firstIndex; k <= lastIndex; k++)
            {
                double peak = phaseTime + (k * periodSeconds);
                double duration = 2.0 * halfDuration;
                events.Add(new MultiStarEclipseEvent
                {
                    OrbitIndex = planetTransit ? -1 : orbit.Index,
                    OrbitId = planetTransit ? string.Empty : orbit.Id,
                    Kind = kind,
                    FrontStarIndex = frontIndex,
                    BackStarIndex = backIndex,
                    StartSeconds = peak - halfDuration,
                    PeakSeconds = peak,
                    EndSeconds = peak + halfDuration,
                    DurationSeconds = duration,
                    ImpactParameterAu = impact,
                    ConjunctionSeparationAu = rConjunction,
                    DimmingFraction = dimming,
                    IsTotal = isTotal,
                    IsAnnular = isAnnular,
                });
            }
        }
    }

    private static void SortEvents(List<MultiStarEclipseEvent> events)
    {
        events.Sort((a, b) =>
        {
            int byPeak = a.PeakSeconds.CompareTo(b.PeakSeconds);
            if (byPeak != 0)
            {
                return byPeak;
            }

            int byOrbit = a.OrbitIndex.CompareTo(b.OrbitIndex);
            if (byOrbit != 0)
            {
                return byOrbit;
            }

            int byKind = ((int)a.Kind).CompareTo((int)b.Kind);
            if (byKind != 0)
            {
                return byKind;
            }

            int byFront = a.FrontStarIndex.CompareTo(b.FrontStarIndex);
            return byFront != 0 ? byFront : a.BackStarIndex.CompareTo(b.BackStarIndex);
        });
    }

    private static void ValidateWindow(double startSeconds, double windowSeconds, int maxEvents)
    {
        if (!double.IsFinite(startSeconds))
        {
            throw new ArgumentOutOfRangeException(nameof(startSeconds), startSeconds, "Начало окна должно быть конечным.");
        }

        if (!double.IsFinite(windowSeconds) || windowSeconds < 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(windowSeconds), windowSeconds, "Длина окна должна быть неотрицательной и конечной.");
        }

        if (maxEvents < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(maxEvents), maxEvents, "Максимум событий должен быть не меньше 1.");
        }
    }

    private static bool HasValidStar(MultiStarSystem system, int index)
        => index >= 0 && index < system.Stars.Count;
}
