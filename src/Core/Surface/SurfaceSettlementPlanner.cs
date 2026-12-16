using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Inventory;
using DarkSpace.Core.PlanetsExtra;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Surface;

/// <summary>
/// Детерминированный планировщик руин и поселений вокруг посадочной площадки.
/// </summary>
/// <remarks>
/// <para>
/// Работает поверх уже созданного «пустого» <see cref="SurfaceLayout"/>: читает рельеф,
/// жидкость и границы, но не меняет существующие шесть интерактивных точек, их сиды и
/// снимок мира. Результат детерминирован от <c>(planetSeed, siteSeed, planetType, hasLife)</c>
/// и не использует системный ГПСЧ, часы или строковые хеши.
/// </para>
/// <para>
/// Типы объектов берутся из <see cref="StructureCatalog"/> и <see cref="SettlementCatalog"/>
/// через локальные фабрики <see cref="StructureGenerator.CreateSurfaceSite"/> и
/// <see cref="SettlementGenerator.CreateSurfaceSite"/>. На льду первая руина — заледеневшая,
/// на вулканическом мире — сгоревшая, на океаническом/джунглевом — заросшая. Поселение
/// выбирается по уровню развития и среде: племена/город на живых умеренных мирах, купола
/// в экстремальных условиях, руины поселения — как безопасный вариант для остальных.
/// </para>
/// </remarks>
public static class SurfaceSettlementPlanner
{
    /// <summary>Тег сида крупных объектов участка.</summary>
    public const string FeatureSeedTag = "surface-features-v1";

    /// <summary>Минимальное число крупных объектов на участке (при сажаемом биоме).</summary>
    public const int MinFeatures = 1;

    /// <summary>Максимальное число крупных объектов на участке.</summary>
    public const int MaxFeatures = 3;

    /// <summary>Минимальное расстояние от центра площадки до объекта, метры.</summary>
    public const double MinDistanceFromPadMeters = 42.0;

    /// <summary>Максимальное расстояние от центра площадки до объекта, метры.</summary>
    public const double MaxDistanceFromPadMeters = 132.0;

    /// <summary>Зазор между крупными объектами, метры.</summary>
    public const double MinFeatureGapMeters = 5.0;

    /// <summary>Число попыток детерминированной расстановки на один объект.</summary>
    public const int PlacementAttempts = 64;

    /// <summary>
    /// Планирует 1–3 руины/поселения вокруг площадки.
    /// </summary>
    /// <param name="site">Пустой участок с рельефом, жидкостью и границами.</param>
    /// <param name="planetSeed">Сид планеты.</param>
    /// <param name="siteSeed">Сид посадочной площадки.</param>
    /// <param name="hasLife">Есть ли на планете жизнь (для племён и городов).</param>
    /// <param name="points">Уже размещённые шесть точек — объекты не ставятся на них.</param>
    /// <returns>Список объектов; пустой для несажаемого биома или если места не нашлось.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="site"/> равен <see langword="null"/>.</exception>
    public static IReadOnlyList<SurfaceFeature> Plan(
        SurfaceLayout site,
        ulong planetSeed,
        ulong siteSeed,
        bool hasLife,
        IReadOnlyList<SurfacePointOfInterest>? points = null)
    {
        ArgumentNullException.ThrowIfNull(site);
        if (!EnvironmentTable.IsLandable(site.PlanetType))
        {
            return Array.Empty<SurfaceFeature>();
        }

        var random = new DeterministicRandom(SeedHelper.Combine(
            planetSeed,
            siteSeed,
            SeedHelper.FromString(FeatureSeedTag),
            (ulong)(uint)site.PlanetType,
            hasLife ? 1UL : 0UL));
        var features = new List<SurfaceFeature>(MaxFeatures);

        int structureCount = 1 + random.NextInt(2);
        for (int index = 0; index < structureCount && features.Count < MaxFeatures; index++)
        {
            ulong seed = random.NextUInt64();
            StructureKind? preferred = index == 0 ? PreferredRuinKind(site.PlanetType) : null;
            StructureInstance? structure = StructureGenerator.CreateSurfaceSite(
                site.PlanetType,
                seed,
                index,
                preferred);
            if (structure is null)
            {
                continue;
            }

            AddFeature(site, points, features, random, seed, index, structure, null);
        }

        if (features.Count < MaxFeatures)
        {
            ulong seed = random.NextUInt64();
            SettlementKind? preferred = PreferredSettlementKind(site.PlanetType, hasLife, random);
            SettlementInstance? settlement = SettlementGenerator.CreateSurfaceSite(
                site.PlanetType,
                hasLife,
                hasAsteroidBelt: false,
                seed,
                slot: 0,
                preferred);
            if (settlement is not null)
            {
                AddFeature(site, points, features, random, seed, 0, null, settlement);
            }
        }

        return features;
    }

    /// <summary>
    /// Предпочтительный тип руины для биома: лёд → заледеневшая, вулкан → сгоревшая,
    /// океан/джунгли → заросшая; для остальных — любой совместимый тип каталога.
    /// </summary>
    /// <param name="biome">Тип планеты.</param>
    public static StructureKind? PreferredRuinKind(PlanetType biome) => biome switch
    {
        PlanetType.Ice => StructureKind.FrozenRuin,
        PlanetType.Volcanic => StructureKind.BurntRuin,
        PlanetType.Oceanic or PlanetType.Jungle => StructureKind.OvergrownRuin,
        _ => null,
    };

    /// <summary>
    /// Предпочтительный тип поселения для биома и наличия жизни.
    /// </summary>
    /// <param name="biome">Тип планеты.</param>
    /// <param name="hasLife">Есть ли жизнь.</param>
    /// <param name="random">Детерминированный ГПСЧ (выбирает племя или город на живом мире).</param>
    public static SettlementKind PreferredSettlementKind(
        PlanetType biome,
        bool hasLife,
        DeterministicRandom random)
    {
        ArgumentNullException.ThrowIfNull(random);
        if (biome is PlanetType.Ice or PlanetType.Toxic or PlanetType.Radioactive or PlanetType.Volcanic)
        {
            return SettlementKind.DomeHabitat;
        }

        if (hasLife && biome is PlanetType.Oceanic or PlanetType.Jungle or PlanetType.Desert or PlanetType.Rocky)
        {
            return random.NextBool(0.55) ? SettlementKind.Tribal : SettlementKind.ModernCity;
        }

        return SettlementKind.RuinedSettlement;
    }

    private static void AddFeature(
        SurfaceLayout site,
        IReadOnlyList<SurfacePointOfInterest>? points,
        List<SurfaceFeature> features,
        DeterministicRandom random,
        ulong seed,
        int index,
        StructureInstance? structure,
        SettlementInstance? settlement)
    {
        bool isSettlement = settlement is not null;
        double footprint = isSettlement ? SettlementFootprint(settlement!) : RuinFootprint(structure!);
        double height = isSettlement ? SettlementHeight(settlement!) : RuinHeight(structure!);

        double x = 0.0;
        double z = 0.0;
        bool placed = false;
        for (int attempt = 0; attempt < PlacementAttempts && !placed; attempt++)
        {
            double angle = random.NextDouble(0.0, Math.PI * 2.0);
            double radius = random.NextDouble(MinDistanceFromPadMeters, MaxDistanceFromPadMeters);
            double candidateX = Math.Cos(angle) * radius;
            double candidateZ = Math.Sin(angle) * radius;
            if (!IsLocationValid(site, points, features, candidateX, candidateZ, footprint))
            {
                continue;
            }

            x = candidateX;
            z = candidateZ;
            placed = true;
        }

        if (!placed)
        {
            // Детерминированный запасной вариант: луч, сдвинутый по индексу, без ГПСЧ.
            double angle = 0.8 + (index * 2.399963);
            double radius = MinDistanceFromPadMeters
                + ((index * 29.0 + features.Count * 17.0) % (MaxDistanceFromPadMeters - MinDistanceFromPadMeters));
            double candidateX = Math.Cos(angle) * radius;
            double candidateZ = Math.Sin(angle) * radius;
            if (!IsLocationValid(site, points, features, candidateX, candidateZ, footprint))
            {
                return;
            }

            x = candidateX;
            z = candidateZ;
        }

        double ground = site.HeightAt(x, z);
        features.Add(new SurfaceFeature
        {
            Id = (isSettlement ? "settlement-" : "ruin-") + index.ToString(System.Globalization.CultureInfo.InvariantCulture),
            Kind = isSettlement ? SurfaceFeatureKind.Settlement : SurfaceFeatureKind.Ruin,
            TypeId = structure?.TypeId ?? settlement!.TypeId,
            TypeTitle = isSettlement
                ? SettlementCatalog.FindKind(settlement!.TypeId)?.DisplayName ?? settlement.Kind.ToString()
                : StructureCatalog.Find(structure!.TypeId)?.DisplayName ?? structure.Kind.ToString(),
            X = x,
            Z = z,
            GroundHeightMeters = ground,
            InteractRadius = footprint + 1.8,
            CollisionRadius = footprint * 0.55,
            FootprintMeters = footprint,
            HeightMeters = height,
            MarkerHeightMeters = height + 2.5,
            VisualVariant = (int)(seed % 7UL),
            Seed = seed,
            Structure = structure,
            Settlement = settlement,
        });
    }

    private static bool IsLocationValid(
        SurfaceLayout site,
        IReadOnlyList<SurfacePointOfInterest>? points,
        List<SurfaceFeature> features,
        double x,
        double z,
        double footprint)
    {
        if (!site.IsWithinWalkableBounds(x, z))
        {
            return false;
        }

        double radius = Math.Sqrt((x * x) + (z * z));
        if (radius + footprint + 2.0 > site.WalkableLimitMeters)
        {
            return false;
        }

        if (radius < site.PadBlendRadiusMeters + footprint + 2.0)
        {
            return false;
        }

        if (site.DistanceToShipHull(x, z) < footprint + 5.0)
        {
            return false;
        }

        double spawnDx = x - site.SpawnX;
        double spawnDz = z - site.SpawnZ;
        if ((spawnDx * spawnDx) + (spawnDz * spawnDz) < (footprint + 3.0) * (footprint + 3.0))
        {
            return false;
        }

        if (site.Liquid != SurfaceLiquid.None && site.HeightAt(x, z) < site.LiquidLevelMeters + 0.25)
        {
            return false;
        }

        if (points is not null)
        {
            for (int i = 0; i < points.Count; i++)
            {
                SurfacePointOfInterest point = points[i];
                double dx = x - point.X;
                double dz = z - point.Z;
                double minDistance = footprint + point.CollisionRadius + 2.5;
                if ((dx * dx) + (dz * dz) < minDistance * minDistance)
                {
                    return false;
                }
            }
        }

        for (int i = 0; i < features.Count; i++)
        {
            SurfaceFeature feature = features[i];
            double dx = x - feature.X;
            double dz = z - feature.Z;
            double minDistance = footprint + feature.FootprintMeters + MinFeatureGapMeters;
            if ((dx * dx) + (dz * dz) < minDistance * minDistance)
            {
                return false;
            }
        }

        return true;
    }

    private static double RuinFootprint(StructureInstance structure)
        => Math.Clamp(structure.RadiusMeters * 0.09, 3.2, 7.5);

    private static double RuinHeight(StructureInstance structure)
        => Math.Clamp(structure.HeightMeters, 3.0, 12.0);

    private static double SettlementFootprint(SettlementInstance settlement) => settlement.Kind switch
    {
        SettlementKind.Tribal => 5.0,
        SettlementKind.ModernCity => 7.0,
        SettlementKind.SpacerMegacity => 8.0,
        SettlementKind.DomeHabitat => 6.0,
        SettlementKind.FloatingCity => 8.0,
        SettlementKind.RuinedSettlement => 7.0,
        _ => 6.0,
    };

    private static double SettlementHeight(SettlementInstance settlement) => settlement.Kind switch
    {
        SettlementKind.Tribal => 3.5,
        SettlementKind.ModernCity => 8.0,
        SettlementKind.SpacerMegacity => 11.0,
        SettlementKind.DomeHabitat => 4.5,
        SettlementKind.FloatingCity => 9.0,
        SettlementKind.RuinedSettlement => 7.0,
        _ => 6.0,
    };
}