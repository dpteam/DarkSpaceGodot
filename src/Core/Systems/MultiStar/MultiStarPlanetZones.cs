using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Systems.MultiStar;

/// <summary>
/// Расчёт планетных орбитальных зон S-type/P-type и габитальных зон кратных систем.
/// </summary>
/// <remarks>
/// <para>
/// Габитальная зона оценивается по болометрическому потоку: <c>a = sqrt(L / S)</c>, где
/// <c>S</c> — критический поток в единицах солнечной постоянной на 1 AU. Внутренняя граница
/// (парниковый эффект) — <see cref="HabitableFluxInnerSolar"/> = 1.1, внешняя (максимальный
/// парниковый эффект) — <see cref="HabitableFluxOuterSolar"/> = 0.356; для Солнца это даёт
/// 0.953–1.676 AU. Для P-type используется суммарная светимость подсистемы (приближение
/// «точечного» совокупного источника).
/// </para>
/// <para>
/// Устойчивость: S-type ограничивается критическим радиусом Холмана — Вигерта вокруг звезды
/// в каждой паре иерархии; P-type — формулой Холмана — Вигерта для циркумбинарных планет и
/// внешним пределом со стороны родительских орбит.
/// </para>
/// </remarks>
public static class MultiStarPlanetZones
{
    /// <summary>Внутренний критический поток габитальной зоны (парниковый эффект), S⊕.</summary>
    public const double HabitableFluxInnerSolar = 1.1;

    /// <summary>Внешний критический поток габитальной зоны (максимальный парниковый эффект), S⊕.</summary>
    public const double HabitableFluxOuterSolar = 0.356;

    /// <summary>Номинальная «бесконечная» внешняя граница зоны (конечное число для JSON), AU.</summary>
    public const double UnboundedZoneAu = 10_000.0;

    /// <summary>Минимальная внутренняя граница устойчивой зоны вокруг звезды, AU.</summary>
    public const double MinimumStableInnerAu = 0.005;

    /// <summary>Множитель радиуса звезды для внутренней границы устойчивой зоны (приливный барьер).</summary>
    public const double StellarRadiusClearance = 2.5;

    /// <summary>Габитальная зона по светимости: внутренняя и внешняя границы, AU.</summary>
    /// <param name="luminositySolar">Светимость, L☉.</param>
    /// <returns>Пара (inner, outer); для неположительной светимости обе границы равны 0.</returns>
    public static (double InnerAu, double OuterAu) HabitableZone(double luminositySolar)
    {
        if (!double.IsFinite(luminositySolar) || luminositySolar <= 0.0)
        {
            return (0.0, 0.0);
        }

        double inner = Math.Sqrt(luminositySolar / HabitableFluxInnerSolar);
        double outer = Math.Sqrt(luminositySolar / HabitableFluxOuterSolar);
        return (inner, outer);
    }

    /// <summary>
    /// Относительный критический радиус S-type по Холману — Виггерту:
    /// <c>0.464 − 0.380μ + 0.631e − 0.586μe + 0.150e² − 0.198μe²</c>.
    /// </summary>
    /// <param name="massRatio">Отношение массы компаньона к полной массе пары, 0..1.</param>
    /// <param name="eccentricity">Эксцентриситет пары, 0..1.</param>
    public static double STypeStableLimitRatio(double massRatio, double eccentricity)
    {
        double mu = Math.Clamp(massRatio, 0.0, 1.0);
        double e = Math.Clamp(eccentricity, 0.0, 0.95);
        double ratio = 0.464 - (0.380 * mu) + (0.631 * e) - (0.586 * mu * e) + (0.150 * e * e) - (0.198 * mu * e * e);
        return Math.Clamp(ratio, 0.05, 0.90);
    }

    /// <summary>
    /// Относительный критический радиус P-type (циркумбинарный) по Холману — Виггерту:
    /// <c>1.60 + 5.10e − 2.22e² + 4.12μ − 4.27eμ − 5.09μ² + 4.61e²μ²</c>.
    /// </summary>
    /// <param name="massRatio">Отношение массы меньшего компаньона к полной массе пары, 0..0.5.</param>
    /// <param name="eccentricity">Эксцентриситет пары, 0..1.</param>
    public static double PTypeCriticalRadiusRatio(double massRatio, double eccentricity)
    {
        double mu = Math.Clamp(massRatio, 0.0, 0.5);
        double e = Math.Clamp(eccentricity, 0.0, 0.95);
        double e2 = e * e;
        double mu2 = mu * mu;
        double ratio = 1.60 + (5.10 * e) - (2.22 * e2) + (4.12 * mu) - (4.27 * e * mu) - (5.09 * mu2) + (4.61 * e2 * mu2);
        return Math.Max(1.0, ratio);
    }

    /// <summary>Строит S-type и P-type зоны для системы (S-type по одной на звезду, P-type по одной на узел).</summary>
    /// <param name="system">Кратная система.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="system"/> равен <see langword="null"/>.</exception>
    public static List<MultiStarPlanetZone> BuildZones(MultiStarSystem system)
    {
        ArgumentNullException.ThrowIfNull(system);
        var zones = new List<MultiStarPlanetZone>();

        for (int starIndex = 0; starIndex < system.Stars.Count; starIndex++)
        {
            zones.Add(BuildSTypeZone(system, starIndex));
        }

        for (int orbitIndex = 0; orbitIndex < system.Orbits.Count; orbitIndex++)
        {
            zones.Add(BuildPTypeZone(system, orbitIndex));
        }

        return zones;
    }

    /// <summary>Внешний устойчивый предел S-type вокруг звезды (минимум по родительским орбитам), AU.</summary>
    /// <param name="system">Кратная система.</param>
    /// <param name="starIndex">Индекс звезды.</param>
    public static double StableOuterAuForStar(MultiStarSystem system, int starIndex)
    {
        if (starIndex < 0 || starIndex >= system.Stars.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(starIndex), starIndex, "Индекс звезды вне диапазона.");
        }

        double limit = UnboundedZoneAu;
        int leafOrbitIndex = FindLeafOrbitForStar(system, starIndex);
        int current = leafOrbitIndex;
        int guard = 0;
        while (current >= 0 && current < system.Orbits.Count && guard++ < 64)
        {
            MultiStarOrbit orbit = system.Orbits[current];
            double selfMass;
            double otherMass;
            if (orbit.PrimaryIsStar && orbit.PrimaryIndex == starIndex)
            {
                selfMass = system.Stars[starIndex].MassSolar;
                otherMass = orbit.SecondaryMassSolar;
            }
            else if (orbit.SecondaryIsStar && orbit.SecondaryIndex == starIndex)
            {
                selfMass = system.Stars[starIndex].MassSolar;
                otherMass = orbit.PrimaryMassSolar;
            }
            else
            {
                // Звезда внутри дочернего орбитального узла: уточняем массу поддерева на пути.
                selfMass = SubtreeMassOnPath(system, orbit, starIndex);
                otherMass = selfMass == orbit.PrimaryMassSolar ? orbit.SecondaryMassSolar : orbit.PrimaryMassSolar;
            }

            double total = selfMass + otherMass;
            if (total > 0.0 && orbit.SemiMajorAxisAu > 0.0)
            {
                double mu = otherMass / total;
                double constraint = orbit.SemiMajorAxisAu * STypeStableLimitRatio(mu, orbit.Eccentricity);
                limit = Math.Min(limit, constraint);
            }

            current = orbit.ParentOrbitIndex;
        }

        return limit;
    }

    /// <summary>Внешний устойчивый предел P-type вокруг узла (ограничение со стороны родительских орбит), AU.</summary>
    /// <param name="system">Кратная система.</param>
    /// <param name="orbitIndex">Индекс орбитального узла.</param>
    public static double StableOuterAuForOrbit(MultiStarSystem system, int orbitIndex)
    {
        if (orbitIndex < 0 || orbitIndex >= system.Orbits.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(orbitIndex), orbitIndex, "Индекс орбиты вне диапазона.");
        }

        double limit = UnboundedZoneAu;
        int current = system.Orbits[orbitIndex].ParentOrbitIndex;
        int guard = 0;
        while (current >= 0 && current < system.Orbits.Count && guard++ < 64)
        {
            MultiStarOrbit parent = system.Orbits[current];
            double selfMass;
            double otherMass;
            if (!parent.PrimaryIsStar && parent.PrimaryIndex == orbitIndex)
            {
                selfMass = parent.PrimaryMassSolar;
                otherMass = parent.SecondaryMassSolar;
            }
            else if (!parent.SecondaryIsStar && parent.SecondaryIndex == orbitIndex)
            {
                selfMass = parent.SecondaryMassSolar;
                otherMass = parent.PrimaryMassSolar;
            }
            else
            {
                // Узел не является прямым ребёнком родителя (повреждённое дерево): пропускаем шаг.
                current = parent.ParentOrbitIndex;
                continue;
            }

            double total = selfMass + otherMass;
            if (total > 0.0 && parent.SemiMajorAxisAu > 0.0)
            {
                double mu = otherMass / total;
                double constraint = parent.SemiMajorAxisAu * STypeStableLimitRatio(mu, parent.Eccentricity);
                limit = Math.Min(limit, constraint);
            }

            current = parent.ParentOrbitIndex;
        }

        return limit;
    }

    /// <summary>Суммарная светимость подсистемы под узлом, L☉.</summary>
    /// <param name="system">Кратная система.</param>
    /// <param name="orbitIndex">Индекс узла.</param>
    public static double SubtreeLuminositySolar(MultiStarSystem system, int orbitIndex)
    {
        if (orbitIndex < 0 || orbitIndex >= system.Orbits.Count)
        {
            return 0.0;
        }

        return SubtreeLuminositySolar(system, orbitIndex, 0);
    }

    private static double SubtreeLuminositySolar(MultiStarSystem system, int orbitIndex, int depth)
    {
        if (depth > 32 || orbitIndex < 0 || orbitIndex >= system.Orbits.Count)
        {
            return 0.0;
        }

        MultiStarOrbit orbit = system.Orbits[orbitIndex];
        double primary = orbit.PrimaryIsStar
            ? StarLuminosity(system, orbit.PrimaryIndex)
            : SubtreeLuminositySolar(system, orbit.PrimaryIndex, depth + 1);
        double secondary = orbit.SecondaryIsStar
            ? StarLuminosity(system, orbit.SecondaryIndex)
            : SubtreeLuminositySolar(system, orbit.SecondaryIndex, depth + 1);
        return primary + secondary;
    }

    private static double StarLuminosity(MultiStarSystem system, int starIndex)
        => starIndex >= 0 && starIndex < system.Stars.Count ? Math.Max(0.0, system.Stars[starIndex].LuminositySolar) : 0.0;

    private static MultiStarPlanetZone BuildSTypeZone(MultiStarSystem system, int starIndex)
    {
        MultiStarStar star = system.Stars[starIndex];
        double luminosity = Math.Max(0.0, star.LuminositySolar);
        (double hzInner, double hzOuter) = HabitableZone(luminosity);
        double stableInner = Math.Max(star.RadiusAu * StellarRadiusClearance, MinimumStableInnerAu);
        double stableOuter = StableOuterAuForStar(system, starIndex);
        bool isStable = stableOuter > stableInner;
        bool hasHz = hzOuter > hzInner && hzInner > 0.0;
        bool partial = hasHz && hzInner <= stableOuter && hzOuter >= stableInner;
        bool full = partial && hzInner >= stableInner && hzOuter <= stableOuter;

        return new MultiStarPlanetZone
        {
            Id = "S-" + star.Id,
            Kind = PlanetOrbitZoneKind.SType,
            HostStarIndex = starIndex,
            HostOrbitIndex = -1,
            LuminositySolar = luminosity,
            StableInnerAu = stableInner,
            StableOuterAu = stableOuter,
            HabitableZoneInnerAu = hzInner,
            HabitableZoneOuterAu = hzOuter,
            CriticalSemiMajorAxisAu = stableOuter,
            IsStable = isStable,
            HabitableZonePartiallyStable = partial,
            HabitableZoneFullyStable = full,
        };
    }

    private static MultiStarPlanetZone BuildPTypeZone(MultiStarSystem system, int orbitIndex)
    {
        MultiStarOrbit orbit = system.Orbits[orbitIndex];
        double luminosity = SubtreeLuminositySolar(system, orbitIndex);
        (double hzInner, double hzOuter) = HabitableZone(luminosity);

        double mA = orbit.PrimaryMassSolar;
        double mB = orbit.SecondaryMassSolar;
        double total = mA + mB;
        double mu = total > 0.0 ? Math.Min(mA, mB) / total : 0.0;
        double critical = orbit.SemiMajorAxisAu > 0.0
            ? orbit.SemiMajorAxisAu * PTypeCriticalRadiusRatio(mu, orbit.Eccentricity)
            : 0.0;
        double stableInner = Math.Max(critical, MinimumStableInnerAu);
        double stableOuter = StableOuterAuForOrbit(system, orbitIndex);
        bool isStable = stableOuter > stableInner;
        bool hasHz = hzOuter > hzInner && hzInner > 0.0;
        bool partial = hasHz && hzInner <= stableOuter && hzOuter >= stableInner;
        bool full = partial && hzInner >= stableInner && hzOuter <= stableOuter;

        return new MultiStarPlanetZone
        {
            Id = "P-" + orbit.Id,
            Kind = PlanetOrbitZoneKind.PType,
            HostStarIndex = -1,
            HostOrbitIndex = orbitIndex,
            LuminositySolar = luminosity,
            StableInnerAu = stableInner,
            StableOuterAu = stableOuter,
            HabitableZoneInnerAu = hzInner,
            HabitableZoneOuterAu = hzOuter,
            CriticalSemiMajorAxisAu = critical,
            IsStable = isStable,
            HabitableZonePartiallyStable = partial,
            HabitableZoneFullyStable = full,
        };
    }

    private static int FindLeafOrbitForStar(MultiStarSystem system, int starIndex)
    {
        for (int i = 0; i < system.Orbits.Count; i++)
        {
            MultiStarOrbit orbit = system.Orbits[i];
            if ((orbit.PrimaryIsStar && orbit.PrimaryIndex == starIndex) || (orbit.SecondaryIsStar && orbit.SecondaryIndex == starIndex))
            {
                return i;
            }
        }

        return -1;
    }

    private static double SubtreeMassOnPath(MultiStarSystem system, MultiStarOrbit orbit, int starIndex)
    {
        // Если звезда входит в первичное поддерево, возвращаем его массу, иначе — вторичного.
        if (!orbit.PrimaryIsStar && ContainsStar(system, orbit.PrimaryIndex, starIndex, 0))
        {
            return orbit.PrimaryMassSolar;
        }

        return orbit.SecondaryMassSolar;
    }

    private static bool ContainsStar(MultiStarSystem system, int orbitIndex, int starIndex, int depth)
    {
        if (depth > 32 || orbitIndex < 0 || orbitIndex >= system.Orbits.Count)
        {
            return false;
        }

        MultiStarOrbit orbit = system.Orbits[orbitIndex];
        bool inPrimary = orbit.PrimaryIsStar ? orbit.PrimaryIndex == starIndex : ContainsStar(system, orbit.PrimaryIndex, starIndex, depth + 1);
        if (inPrimary)
        {
            return true;
        }

        return orbit.SecondaryIsStar ? orbit.SecondaryIndex == starIndex : ContainsStar(system, orbit.SecondaryIndex, starIndex, depth + 1);
    }
}
