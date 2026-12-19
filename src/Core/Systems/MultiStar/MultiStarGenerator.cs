using System;
using System.Collections.Generic;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Systems.MultiStar;

/// <summary>
/// Детерминированный генератор кратных звёздных систем из 2–5 светил.
/// </summary>
/// <remarks>
/// <para>
/// Генерация полностью детерминирована парой (мировой сид, индекс системы) и не использует
/// <see cref="System.Random"/>, часы или хеш-коды объектов. Сид системы выводится с отдельным
/// тегом <see cref="MultiStarSeeds.SystemTag"/>, поэтому существующая golden-генерация
/// <c>StarSystemGenerator</c> не затрагивается.
/// </para>
/// <para>
/// Иерархии строятся снизу вверх: внутренние пары получают тесные орбиты с запасом по
/// критерию Мардлинга — Аарсета, внешние — отделения, гарантирующие устойчивость. Наклонения
/// наследуются от родителя (малый джиттер), поэтому системы динамически устойчивы; затмения
/// возникают у пар, чья орбита близка к ребру наблюдателя. Планетные зоны S-type/P-type и
/// габитальные зоны рассчитываются <see cref="MultiStarPlanetZones"/>.
/// </para>
/// </remarks>
public static class MultiStarGenerator
{
    /// <summary>Минимальное число звёзд в кратной системе.</summary>
    public const int MinStars = 2;

    /// <summary>Максимальное число звёзд в кратной системе.</summary>
    public const int MaxStars = 5;

    /// <summary>Вероятность того, что корневая орбита ориентирована близко к ребру наблюдателя.</summary>
    public const double EdgeOnProbability = 0.45;

    private const string StarLetters = "ABCDE";
    private const double TwoPi = 2.0 * Math.PI;
    private const ulong InclinationSalt = 0x494E434C494E4154UL;
    private const ulong GlobalChoiceSalt = 0x474C4F42414C31UL;

    /// <summary>Число звёзд, требуемое конфигурацией иерархии.</summary>
    /// <param name="kind">Конфигурация иерархии.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если конфигурация неизвестна.</exception>
    public static int StarCountFor(MultiStarHierarchyKind kind) => kind switch
    {
        MultiStarHierarchyKind.Binary => 2,
        MultiStarHierarchyKind.TrinaryChain => 3,
        MultiStarHierarchyKind.QuadrupleDoublePair => 4,
        MultiStarHierarchyKind.QuadrupleChain => 4,
        MultiStarHierarchyKind.QuintuplePairPlusTrinary => 5,
        MultiStarHierarchyKind.QuintupleChain => 5,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Неизвестная конфигурация иерархии."),
    };

    /// <summary>
    /// Генерирует систему по конфигурации.
    /// </summary>
    /// <param name="config">Конфигурация (мировой сид, индекс системы, необязательные ограничения).</param>
    /// <returns>Детерминированная кратная система.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="config"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">Если версия схемы конфигурации не поддерживается.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если индекс системы или число звёзд некорректны.</exception>
    /// <exception cref="ArgumentException">Если конфигурация иерархии не соответствует числу звёзд.</exception>
    public static MultiStarSystem Generate(MultiStarConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        config.Validate();

        ulong systemSeed = MultiStarSeeds.ForSystem(config.WorldSeed, config.SystemIndex);
        var structureRandom = new DeterministicRandom(MultiStarSeeds.Mix(systemSeed, GlobalChoiceSalt, 0x53545255UL));
        MultiStarHierarchyKind kind = PickHierarchy(structureRandom, config.ForcedStarCount, config.ForcedHierarchy);
        int starCount = StarCountFor(kind);

        var stars = new List<MultiStarStar>(starCount);
        for (int i = 0; i < starCount; i++)
        {
            stars.Add(GenerateStar(i, MultiStarSeeds.ForStar(systemSeed, i), config.ForcedPrimarySpectralType));
        }

        List<MultiStarOrbit> orbits = BuildTopology(kind, out int rootIndex);
        AssignMasses(orbits, stars);
        AssignElements(orbits, stars, systemSeed);
        AssignInclinations(orbits, stars, systemSeed);
        FinalizeFlags(orbits, stars);

        if (rootIndex < 0 || rootIndex >= orbits.Count)
        {
            throw new InvalidOperationException("Не удалось построить корневую орбиту кратной системы.");
        }

        var system = new MultiStarSystem
        {
            Seed = systemSeed,
            SystemIndex = config.SystemIndex,
            HierarchyKind = kind,
            Stars = stars,
            Orbits = orbits,
        };
        system.Zones = MultiStarPlanetZones.BuildZones(system);
        return system;
    }

    /// <summary>
    /// Удобная перегрузка генерации по мировому сиду и индексу системы.
    /// </summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="systemIndex">Индекс системы (≥ 0).</param>
    /// <param name="forcedStarCount">Принудительное число звёзд 2..5 или <see langword="null"/>.</param>
    /// <param name="forcedHierarchy">Принудительная конфигурация иерархии или <see langword="null"/>.</param>
    public static MultiStarSystem Generate(
        ulong worldSeed,
        int systemIndex,
        int? forcedStarCount = null,
        MultiStarHierarchyKind? forcedHierarchy = null)
        => Generate(new MultiStarConfig
        {
            WorldSeed = worldSeed,
            SystemIndex = systemIndex,
            ForcedStarCount = forcedStarCount,
            ForcedHierarchy = forcedHierarchy,
        });

    private static MultiStarHierarchyKind PickHierarchy(
        DeterministicRandom random,
        int? forcedStarCount,
        MultiStarHierarchyKind? forcedHierarchy)
    {
        if (forcedHierarchy is { } forced)
        {
            if (!Enum.IsDefined(typeof(MultiStarHierarchyKind), forced))
            {
                throw new ArgumentException($"Неизвестная конфигурация иерархии: {forced}.", nameof(forcedHierarchy));
            }

            int required = StarCountFor(forced);
            if (forcedStarCount is { } specified && specified != required)
            {
                throw new ArgumentException($"Конфигурация {forced} требует {required} звёзд, а задано {specified}.", nameof(forcedStarCount));
            }

            return forced;
        }

        int count = forcedStarCount ?? PickStarCount(random);
        if (count < MinStars || count > MaxStars)
        {
            throw new ArgumentOutOfRangeException(nameof(forcedStarCount), count, "Число звёзд должно быть в диапазоне 2..5.");
        }

        return count switch
        {
            2 => MultiStarHierarchyKind.Binary,
            3 => MultiStarHierarchyKind.TrinaryChain,
            4 => random.NextBool(0.65) ? MultiStarHierarchyKind.QuadrupleDoublePair : MultiStarHierarchyKind.QuadrupleChain,
            _ => random.NextBool(0.55) ? MultiStarHierarchyKind.QuintuplePairPlusTrinary : MultiStarHierarchyKind.QuintupleChain,
        };
    }

    private static int PickStarCount(DeterministicRandom random)
    {
        int roll = random.NextInt(1000);
        if (roll < 480)
        {
            return 2;
        }

        if (roll < 760)
        {
            return 3;
        }

        return roll < 920 ? 4 : 5;
    }

    private static MultiStarStar GenerateStar(int index, ulong starSeed, MultiStarSpectralType? forcedPrimarySpectralType)
    {
        var random = new DeterministicRandom(starSeed);
        bool isPrimary = index == 0;
        MultiStarSpectralType spectral = MultiStarSpectralType.M;
        MultiStarStarKind kind = MultiStarStarKind.MainSequence;

        if (isPrimary && forcedPrimarySpectralType is { } forcedPrimary)
        {
            // Интеграция со вселенной: класс A задан снаружи, кубик не бросаем вовсе.
            return CreateStar(index, MultiStarCatalog.Template(forcedPrimary, MultiStarStarKind.MainSequence));
        }

        if (!isPrimary)
        {
            double remnant = random.NextDouble();
            if (remnant < 0.006)
            {
                spectral = MultiStarSpectralType.WhiteDwarf;
                kind = MultiStarStarKind.WhiteDwarf;
            }
            else if (remnant < 0.009)
            {
                spectral = MultiStarSpectralType.NeutronStar;
                kind = MultiStarStarKind.NeutronStar;
            }
            else if (remnant < 0.012)
            {
                spectral = MultiStarSpectralType.BlackHole;
                kind = MultiStarStarKind.BlackHole;
            }
        }

        if (kind == MultiStarStarKind.MainSequence)
        {
            double roll = random.NextDouble();
            if (isPrimary)
            {
                spectral = roll switch
                {
                    < 0.004 => MultiStarSpectralType.O,
                    < 0.019 => MultiStarSpectralType.B,
                    < 0.054 => MultiStarSpectralType.A,
                    < 0.134 => MultiStarSpectralType.F,
                    < 0.294 => MultiStarSpectralType.G,
                    < 0.544 => MultiStarSpectralType.K,
                    _ => MultiStarSpectralType.M,
                };
            }
            else
            {
                spectral = roll switch
                {
                    < 0.001 => MultiStarSpectralType.O,
                    < 0.008 => MultiStarSpectralType.B,
                    < 0.030 => MultiStarSpectralType.A,
                    < 0.080 => MultiStarSpectralType.F,
                    < 0.200 => MultiStarSpectralType.G,
                    < 0.450 => MultiStarSpectralType.K,
                    _ => MultiStarSpectralType.M,
                };
            }

            bool giantCandidate = spectral is MultiStarSpectralType.F or MultiStarSpectralType.G or MultiStarSpectralType.K or MultiStarSpectralType.M;
            if (giantCandidate && random.NextBool(isPrimary ? 0.04 : 0.03))
            {
                kind = MultiStarStarKind.Giant;
            }
        }

        MultiStarStellarTemplate template = MultiStarCatalog.Template(spectral, kind);
        return CreateStar(index, template);
    }

    private static MultiStarStar CreateStar(int index, MultiStarStellarTemplate template)
    {
        int subclass = MultiStarCatalog.Subclass(template.SpectralType, template.TemperatureK);
        string label = MultiStarCatalog.SpectralLabel(template.SpectralType, template.Kind, template.TemperatureK);
        uint color = MultiStarCatalog.TemperatureToRgb(template.TemperatureK);
        return new MultiStarStar
        {
            Index = index,
            Id = StarLetters[index].ToString(),
            SpectralType = template.SpectralType,
            Kind = template.Kind,
            Subclass = subclass,
            SpectralLabel = label,
            MassSolar = template.MassSolar,
            RadiusSolar = template.RadiusSolar,
            TemperatureK = template.TemperatureK,
            LuminositySolar = template.LuminositySolar,
            ColorRgb = color,
        };
    }

    private static List<MultiStarOrbit> BuildTopology(MultiStarHierarchyKind kind, out int rootIndex)
    {
        var orbits = new List<MultiStarOrbit>();
        switch (kind)
        {
            case MultiStarHierarchyKind.Binary:
                rootIndex = AddNode(orbits, true, 0, true, 1);
                break;
            case MultiStarHierarchyKind.TrinaryChain:
            {
                int inner = AddNode(orbits, true, 0, true, 1);
                rootIndex = AddNode(orbits, false, inner, true, 2);
                break;
            }
            case MultiStarHierarchyKind.QuadrupleDoublePair:
            {
                int left = AddNode(orbits, true, 0, true, 1);
                int right = AddNode(orbits, true, 2, true, 3);
                rootIndex = AddNode(orbits, false, left, false, right);
                break;
            }
            case MultiStarHierarchyKind.QuadrupleChain:
            {
                int first = AddNode(orbits, true, 0, true, 1);
                int second = AddNode(orbits, false, first, true, 2);
                rootIndex = AddNode(orbits, false, second, true, 3);
                break;
            }
            case MultiStarHierarchyKind.QuintuplePairPlusTrinary:
            {
                int pair = AddNode(orbits, true, 0, true, 1);
                int pair2 = AddNode(orbits, true, 2, true, 3);
                int trinary = AddNode(orbits, false, pair2, true, 4);
                rootIndex = AddNode(orbits, false, pair, false, trinary);
                break;
            }
            case MultiStarHierarchyKind.QuintupleChain:
            {
                int first = AddNode(orbits, true, 0, true, 1);
                int second = AddNode(orbits, false, first, true, 2);
                int third = AddNode(orbits, false, second, true, 3);
                rootIndex = AddNode(orbits, false, third, true, 4);
                break;
            }
            default:
                throw new ArgumentOutOfRangeException(nameof(kind), kind, "Неизвестная конфигурация иерархии.");
        }

        for (int i = 0; i < orbits.Count; i++)
        {
            MultiStarOrbit orbit = orbits[i];
            if (!orbit.PrimaryIsStar)
            {
                orbits[orbit.PrimaryIndex].ParentOrbitIndex = orbit.Index;
            }

            if (!orbit.SecondaryIsStar)
            {
                orbits[orbit.SecondaryIndex].ParentOrbitIndex = orbit.Index;
            }
        }

        orbits[rootIndex].ParentOrbitIndex = -1;
        return orbits;
    }

    private static int AddNode(
        List<MultiStarOrbit> orbits,
        bool primaryIsStar,
        int primaryIndex,
        bool secondaryIsStar,
        int secondaryIndex)
    {
        string primaryLabel = primaryIsStar ? StarLetters[primaryIndex].ToString() : orbits[primaryIndex].Id;
        string secondaryLabel = secondaryIsStar ? StarLetters[secondaryIndex].ToString() : orbits[secondaryIndex].Id;
        int index = orbits.Count;
        orbits.Add(new MultiStarOrbit
        {
            Index = index,
            Id = primaryLabel + secondaryLabel,
            ParentOrbitIndex = -1,
            PrimaryIsStar = primaryIsStar,
            PrimaryIndex = primaryIndex,
            SecondaryIsStar = secondaryIsStar,
            SecondaryIndex = secondaryIndex,
        });
        return index;
    }

    private static void AssignMasses(List<MultiStarOrbit> orbits, List<MultiStarStar> stars)
    {
        for (int i = 0; i < orbits.Count; i++)
        {
            MultiStarOrbit orbit = orbits[i];
            double primaryMass = orbit.PrimaryIsStar ? stars[orbit.PrimaryIndex].MassSolar : orbits[orbit.PrimaryIndex].TotalMassSolar;
            double secondaryMass = orbit.SecondaryIsStar ? stars[orbit.SecondaryIndex].MassSolar : orbits[orbit.SecondaryIndex].TotalMassSolar;
            orbit.PrimaryMassSolar = primaryMass;
            orbit.SecondaryMassSolar = secondaryMass;
            orbit.TotalMassSolar = primaryMass + secondaryMass;
            orbit.ReducedMassSolar = primaryMass * secondaryMass / orbit.TotalMassSolar;
        }
    }

    private static void AssignElements(List<MultiStarOrbit> orbits, List<MultiStarStar> stars, ulong systemSeed)
    {
        for (int i = 0; i < orbits.Count; i++)
        {
            MultiStarOrbit orbit = orbits[i];
            var random = new DeterministicRandom(MultiStarSeeds.ForOrbit(systemSeed, orbit.Index));
            bool hasInternalChild = !orbit.PrimaryIsStar || !orbit.SecondaryIsStar;
            double semiMajorAxisAu;
            double eccentricity;

            if (!hasInternalChild)
            {
                MultiStarStar primary = stars[orbit.PrimaryIndex];
                MultiStarStar secondary = stars[orbit.SecondaryIndex];
                double radiusSumAu = (primary.RadiusSolar + secondary.RadiusSolar) * MultiStarCatalog.SolarRadiusAu;
                double scale = Math.Max(radiusSumAu * 3.0, 0.008);
                semiMajorAxisAu = scale * Math.Exp(random.NextDouble() * Math.Log(28.0));
                if (random.NextDouble() < 0.15)
                {
                    semiMajorAxisAu *= random.NextDouble(2.5, 10.0);
                }

                double u = random.NextDouble();
                eccentricity = 0.48 * u * u;
                double minimumPeriastron = radiusSumAu * 2.2;
                if (semiMajorAxisAu * (1.0 - eccentricity) < minimumPeriastron)
                {
                    semiMajorAxisAu = minimumPeriastron / (1.0 - eccentricity);
                }

                if (semiMajorAxisAu < 0.001)
                {
                    semiMajorAxisAu = 0.001;
                }
            }
            else
            {
                double u = random.NextDouble();
                eccentricity = 0.26 * u * u;
                double required = 0.0;
                for (int childSlot = 0; childSlot < 2; childSlot++)
                {
                    bool childIsStar = childSlot == 0 ? orbit.PrimaryIsStar : orbit.SecondaryIsStar;
                    if (childIsStar)
                    {
                        continue;
                    }

                    int childIndex = childSlot == 0 ? orbit.PrimaryIndex : orbit.SecondaryIndex;
                    MultiStarOrbit child = orbits[childIndex];
                    double siblingMass = childSlot == 0 ? orbit.SecondaryMassSolar : orbit.PrimaryMassSolar;
                    double innerApoastron = child.SemiMajorAxisAu * (1.0 + child.Eccentricity);
                    // Берём консервативный множитель наклонения 1.0 (без послабления), чтобы запас гарантировал устойчивость.
                    double threshold = MultiStarStability.HierarchyThresholdRatio(child.TotalMassSolar, siblingMass, eccentricity, 0.0);
                    double needed = innerApoastron * threshold / (1.0 - eccentricity);
                    if (double.IsFinite(needed) && needed > required)
                    {
                        required = needed;
                    }
                }

                double margin = random.NextDouble(1.45, 2.8);
                semiMajorAxisAu = Math.Max(required * margin, 0.02);
            }

            orbit.SemiMajorAxisAu = semiMajorAxisAu;
            orbit.Eccentricity = eccentricity;
            orbit.PeriodYears = KeplerMechanics.PeriodYears(semiMajorAxisAu, orbit.TotalMassSolar);
            orbit.PrimaryBarycenterRadiusAu = semiMajorAxisAu * orbit.SecondaryMassSolar / orbit.TotalMassSolar;
            orbit.SecondaryBarycenterRadiusAu = semiMajorAxisAu * orbit.PrimaryMassSolar / orbit.TotalMassSolar;
            orbit.MeanAnomalyEpochRadians = random.NextDouble(0.0, TwoPi);
            orbit.ArgumentOfPeriastronRadians = random.NextDouble(0.0, TwoPi);
        }
    }

    private static void AssignInclinations(List<MultiStarOrbit> orbits, List<MultiStarStar> stars, ulong systemSeed)
    {
        var globalRandom = new DeterministicRandom(MultiStarSeeds.Mix(systemSeed, GlobalChoiceSalt, 0x494E434CUL));
        bool rootEdgeOn = globalRandom.NextBool(EdgeOnProbability);
        double rootRandomInclination = globalRandom.NextDouble(0.08, 1.35);

        // Родительские узлы всегда имеют больший индекс, поэтому идём от корня к листьям.
        for (int i = orbits.Count - 1; i >= 0; i--)
        {
            MultiStarOrbit orbit = orbits[i];
            var random = new DeterministicRandom(MultiStarSeeds.Mix(systemSeed, (ulong)(uint)orbit.Index, InclinationSalt));
            bool leafPair = orbit.PrimaryIsStar && orbit.SecondaryIsStar;
            double radiusSumAu = leafPair
                ? (stars[orbit.PrimaryIndex].RadiusSolar + stars[orbit.SecondaryIndex].RadiusSolar) * MultiStarCatalog.SolarRadiusAu
                : 0.0;

            double inclination;
            if (orbit.ParentOrbitIndex < 0)
            {
                if (rootEdgeOn)
                {
                    inclination = leafPair ? ChooseEclipseInclination(random, orbit, radiusSumAu) : Math.PI * 0.5;
                }
                else
                {
                    double candidate = rootRandomInclination + (leafPair ? random.NextDouble(-0.04, 0.04) : 0.0);
                    inclination = Math.Clamp(candidate, 0.05, Math.PI - 0.05);
                }
            }
            else
            {
                MultiStarOrbit parent = orbits[orbit.ParentOrbitIndex];
                double parentInclination = parent.InclinationRadians;
                double jitter = random.NextDouble(-0.05, 0.05);
                inclination = Math.Clamp(parentInclination + jitter, 0.03, Math.PI - 0.03);
                bool parentNearEdgeOn = Math.Abs(parentInclination - (Math.PI * 0.5)) <= 0.20;
                if (leafPair && parentNearEdgeOn && random.NextBool(0.75))
                {
                    double target = ChooseEclipseInclination(random, orbit, radiusSumAu);
                    if (Math.Abs(target - parentInclination) <= 0.35)
                    {
                        inclination = target;
                    }
                }
            }

            orbit.InclinationRadians = inclination;
        }
    }

    private static double ChooseEclipseInclination(DeterministicRandom random, MultiStarOrbit orbit, double radiusSumAu)
    {
        double first = MultiStarEclipses.ConjunctionSeparationAu(orbit, false);
        double second = MultiStarEclipses.ConjunctionSeparationAu(orbit, true);
        double maxSeparation = Math.Max(first, second);
        if (!(maxSeparation > 0.0) || !(radiusSumAu > 0.0))
        {
            return Math.PI * 0.5;
        }

        double fraction = random.NextDouble(0.08, 0.62);
        double cosInclination = Math.Clamp(fraction * radiusSumAu / maxSeparation, 0.0, 0.999);
        return Math.Acos(cosInclination);
    }

    private static void FinalizeFlags(List<MultiStarOrbit> orbits, List<MultiStarStar> stars)
    {
        for (int i = 0; i < orbits.Count; i++)
        {
            MultiStarOrbit orbit = orbits[i];
            if (!orbit.PrimaryIsStar || !orbit.SecondaryIsStar)
            {
                orbit.IsContact = false;
                orbit.IsEclipsingCandidate = false;
                continue;
            }

            MultiStarStar primary = stars[orbit.PrimaryIndex];
            MultiStarStar secondary = stars[orbit.SecondaryIndex];
            double radiusSumAu = primary.RadiusAu + secondary.RadiusAu;
            double periastron = orbit.SemiMajorAxisAu * (1.0 - orbit.Eccentricity);
            orbit.IsContact = radiusSumAu > 0.0 && periastron <= radiusSumAu * MultiStarStability.ContactRadiusFactor;
            orbit.IsEclipsingCandidate = MultiStarEclipses.CanEclipse(orbit, primary.RadiusAu, secondary.RadiusAu);
        }
    }
}
