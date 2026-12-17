using System;
using System.Collections.Generic;
using DarkSpace.Core.Atmosphere;
using DarkSpace.Core.Data;
using DarkSpace.Core.Landing;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Biosphere;

/// <summary>
/// Детерминированный генератор флоры и лесов: климат из атмосферы, плотность по биомам,
/// виды (<see cref="FloraCatalog"/>), рощи/поляны/тропы/опушки/островки/коридоры,
/// деревья и подлесок, сезонная палитра.
/// </summary>
/// <remarks>
/// <para>
/// Генерация зависит только от <c>(worldSeed, planetSeed, planetType, biome, atmosphere)</c>
/// (и необязательных сезона/настроек): сиды смешиваются через <see cref="BiosphereSeeds"/>
/// и <see cref="DeterministicRandom"/> (SplitMix64), без состояния, часов и системного ГПСЧ.
/// </para>
/// <para>
/// На Землеподобных/океанических/джунглевых мирах с пригодной атмосферой плотность лесов
/// значительно выше, чем на пустынных/ледяных/бесплодных: базовая плотность биома умножается на
/// температурную пригодность, влажность, давление, кислород, CO₂-бонус, фотосинтез и штраф токсичности.
/// Высота земли не вычисляется (регион плоский, <c>GroundHeightMeters = 0</c>) — интеграция с
/// <c>SurfaceLayout.HeightAt</c> остаётся следующей фазой.
/// </para>
/// </remarks>
public static class FloraGenerator
{
    /// <summary>Соль/тег производного сида флоры.</summary>
    public const string SeedSalt = "biosphere-flora";

    private const double MinDensityThreshold = 0.0005;
    private const double StandardGravityMps2 = 9.80665;
    private const double TreePerSquareMeterAtFullDensity = 0.036;
    private const int PlacementAttempts = 10;

    private static readonly (PlanetType Type, double BaseDensity)[] BiomeBaseDensities =
    {
        (PlanetType.Jungle, 1.00),
        (PlanetType.Oceanic, 0.82),
        (PlanetType.Exotic, 0.22),
        (PlanetType.Rocky, 0.20),
        (PlanetType.Toxic, 0.10),
        (PlanetType.Desert, 0.09),
        (PlanetType.Radioactive, 0.06),
        (PlanetType.Ice, 0.05),
        (PlanetType.Volcanic, 0.03),
        (PlanetType.GasGiant, 0.0),
    };

    /// <summary>Базовая плотность растительности для типа планеты (0..1).</summary>
    /// <param name="planetType">Тип планеты.</param>
    public static double BiomeBaseDensity(PlanetType planetType)
    {
        foreach ((PlanetType type, double density) in BiomeBaseDensities)
        {
            if (type == planetType)
            {
                return density;
            }
        }

        return 0.0;
    }

    /// <summary>Класс плотности растительности по значению 0..1.</summary>
    /// <param name="density01">Плотность (0..1).</param>
    public static string DensityClassFor(double density01)
    {
        double value = double.IsFinite(density01) ? Math.Clamp(density01, 0.0, 1.0) : 0.0;
        if (value < 0.02)
        {
            return "barren";
        }

        if (value < 0.15)
        {
            return "sparse";
        }

        if (value < 0.35)
        {
            return "woodland";
        }

        return value < 0.65 ? "forest" : "dense-forest";
    }

    /// <summary>
    /// Определяет сезон из фазы орбиты и сида планеты (детерминированно).
    /// </summary>
    /// <param name="planetSeed">Сид планеты.</param>
    /// <param name="orbitPhase01">Фаза года 0..1 (например, доля пройденной орбиты).</param>
    public static FloraSeason SeasonFor(ulong planetSeed, double orbitPhase01)
    {
        double phase = double.IsFinite(orbitPhase01) ? orbitPhase01 : 0.0;
        phase -= Math.Floor(phase);
        double seedPhase = ((planetSeed >> 11) % 1000) / 1000.0;
        double shifted = phase + seedPhase;
        shifted -= Math.Floor(shifted);
        int index = Math.Min(3, (int)Math.Floor(shifted * 4.0));
        return (FloraSeason)index;
    }

    /// <summary>
    /// Оценивает климат и плотность флоры по планете и атмосфере.
    /// </summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="planetSeed">Сид планеты.</param>
    /// <param name="planetType">Тип планеты.</param>
    /// <param name="biome">Климатический биом (Auto — по типу планеты).</param>
    /// <param name="atmosphere">Готовый анализ атмосферы; при null генерируется <see cref="AtmosphereGenerator"/>.</param>
    /// <returns>Климат и плотность растительности.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если тип планеты или биом не определены.</exception>
    public static FloraClimate EvaluateClimate(
        ulong worldSeed,
        ulong planetSeed,
        PlanetType planetType,
        AtmosphereBiome biome = AtmosphereBiome.Auto,
        AtmosphereEnvironment? atmosphere = null)
    {
        EnsureDefined(planetType, biome);
        AtmosphereEnvironment environment = atmosphere
            ?? AtmosphereGenerator.Generate(worldSeed, planetSeed, planetType, biome);
        return EvaluateClimateFromEnvironment(environment, planetType, biome);
    }

    /// <summary>
    /// Строит регион флоры (патчи, тропы, деревья, подлесок, сезонная палитра).
    /// </summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="planetSeed">Сид планеты.</param>
    /// <param name="planetType">Тип планеты.</param>
    /// <param name="biome">Климатический биом (Auto — по типу планеты).</param>
    /// <param name="atmosphere">Готовый анализ атмосферы; при null генерируется <see cref="AtmosphereGenerator"/>.</param>
    /// <param name="season">Сезон; при null выбирается детерминированно от сидов.</param>
    /// <param name="options">Настройки размера/плотности/подлеска.</param>
    /// <returns>Детерминированный регион флоры.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если тип планеты или биом не определены.</exception>
    public static FloraRegion Generate(
        ulong worldSeed,
        ulong planetSeed,
        PlanetType planetType,
        AtmosphereBiome biome = AtmosphereBiome.Auto,
        AtmosphereEnvironment? atmosphere = null,
        FloraSeason? season = null,
        FloraGenerationOptions? options = null)
    {
        EnsureDefined(planetType, biome);
        FloraGenerationOptions opts = (options ?? new FloraGenerationOptions()).Clamped();
        AtmosphereEnvironment environment = atmosphere
            ?? AtmosphereGenerator.Generate(worldSeed, planetSeed, planetType, biome);
        FloraClimate baseClimate = EvaluateClimateFromEnvironment(environment, planetType, biome);
        double effectiveDensity = Math.Clamp(baseClimate.Density01 * opts.DensityScale, 0.0, 1.0);
        FloraClimate climate = effectiveDensity.Equals(baseClimate.Density01)
            ? baseClimate
            : baseClimate with { Density01 = effectiveDensity, DensityClass = DensityClassFor(effectiveDensity) };

        ulong root = BiosphereSeeds.Root(worldSeed);
        ulong key = BiosphereSeeds.PackPlanet(planetSeed, (int)planetType);
        FloraSeason effectiveSeason = season ?? SeasonFor(planetSeed, (((root >> 13) % 1000) / 1000.0) + (key * 1e-6));
        ulong paletteSeed = BiosphereSeeds.For(root, BiosphereDomain.Flora, key, BiosphereSeeds.PurposeFloraSeason, 0);
        FloraSeasonPalette palette = FloraSeasonPalette.Resolve(effectiveSeason, planetType, paletteSeed, effectiveDensity);

        if (effectiveDensity <= MinDensityThreshold || !climate.HasSolidSurface || climate.IsAirless)
        {
            return new FloraRegion
            {
                WorldSeed = worldSeed,
                PlanetSeed = planetSeed,
                PlanetType = planetType,
                Biome = biome,
                Climate = climate,
                Season = effectiveSeason,
                SeasonPalette = palette,
                Patches = Array.Empty<FloraPatch>(),
                Trails = Array.Empty<FloraTrail>(),
                Trees = Array.Empty<TreeInstance>(),
            };
        }

        ulong featureSeed = BiosphereSeeds.For(root, BiosphereDomain.Flora, key, BiosphereSeeds.PurposeFloraPatches, 0);
        var featureRng = new DeterministicRandom(featureSeed);
        var builders = new List<PatchBuilder>();
        var trees = new List<TreeInstance>(Math.Min(opts.MaxTreesPerRegion + 64, 640));
        var trails = new List<FloraTrail>();
        var clearings = new List<(double X, double Z, double Radius)>();
        double extent = opts.HalfExtentMeters;

        // 1. Лесные тропы (только в достаточно плотных лесах).
        int trailCount = effectiveDensity >= 0.18 ? (effectiveDensity > 0.55 ? 2 : 1) : 0;
        for (int trailIndex = 0; trailIndex < trailCount; trailIndex++)
        {
            double width = 1.2 + (featureRng.NextDouble() * 1.0);
            IReadOnlyList<FloraPoint> path = BuildTrailPath(featureRng, extent, trailIndex);
            double length = PolylineLength(path);
            string id = "trail-" + trailIndex.ToString(System.Globalization.CultureInfo.InvariantCulture);
            trails.Add(new FloraTrail { Id = id, WidthMeters = width, LengthMeters = length, Path = path });
            builders.Add(BuildPolylinePatch(
                id,
                FloraPatchKind.Trail,
                path,
                Math.Max(1.0, width * 0.5),
                length,
                effectiveDensity,
                featureRng.NextUInt64(),
                boundsPad: width));
        }

        // 2. Поляны.
        int clearingCount = effectiveDensity >= 0.15
            ? 1 + (effectiveDensity > 0.5 ? 1 : 0) + (effectiveDensity > 0.75 ? 1 : 0)
            : 0;
        for (int clearingIndex = 0; clearingIndex < clearingCount; clearingIndex++)
        {
            double radius = 7.0 + (featureRng.NextDouble() * 7.0);
            (double cx, double cz) = SampleDisc(featureRng, extent, radius + 6.0, clearings, null, radius + 10.0);
            var builder = new PatchBuilder
            {
                Id = "clearing-" + clearingIndex.ToString(System.Globalization.CultureInfo.InvariantCulture),
                Kind = FloraPatchKind.Clearing,
                CenterX = cx,
                CenterZ = cz,
                RadiusMeters = radius,
                LengthMeters = 0.0,
                Density01 = effectiveDensity,
                BoundsMinX = cx - radius,
                BoundsMaxX = cx + radius,
                BoundsMinZ = cz - radius,
                BoundsMaxZ = cz + radius,
                Seed = featureRng.NextUInt64(),
            };
            builders.Add(builder);
            clearings.Add((cx, cz, radius));
        }

        // 3. Рощи / островки / коридоры.
        int groveCount = effectiveDensity < 0.12
            ? 1
            : Math.Clamp((int)Math.Round(1.0 + (effectiveDensity * 6.5)), 1, Math.Max(1, opts.MaxGrovePatches));
        if (effectiveDensity >= 0.12 && groveCount < opts.MaxGrovePatches && featureRng.NextBool(0.45))
        {
            groveCount++;
        }

        int treeBudget = opts.MaxTreesPerRegion;
        int treeTotal = 0;
        var placedPatchCenters = new List<(double X, double Z, double Radius)>();
        for (int patchIndex = 0; patchIndex < groveCount && treeBudget > 0; patchIndex++)
        {
            FloraPatchKind kind = ChoosePatchKind(featureRng, effectiveDensity, patchIndex);
            ulong patchSeed = featureRng.NextUInt64();
            var patchRng = new DeterministicRandom(patchSeed);
            string id = "patch-" + patchIndex.ToString(System.Globalization.CultureInfo.InvariantCulture);
            PatchBuilder builder;
            if (kind == FloraPatchKind.Corridor)
            {
                (double sx, double sz) = RandomPointWithin(featureRng, extent - 10.0);
                (double ex, double ez) = RandomPointWithin(featureRng, extent - 10.0);
                double length = Math.Sqrt(((ex - sx) * (ex - sx)) + ((ez - sz) * (ez - sz)));
                if (length < 35.0)
                {
                    double boost = 35.0 / Math.Max(1.0, length);
                    ex = Math.Clamp(sx + ((ex - sx) * boost), -extent + 8.0, extent - 8.0);
                    ez = Math.Clamp(sz + ((ez - sz) * boost), -extent + 8.0, extent - 8.0);
                    length = Math.Sqrt(((ex - sx) * (ex - sx)) + ((ez - sz) * (ez - sz)));
                }

                double width = 8.0 + (featureRng.NextDouble() * 8.0);
                double midX = (sx + ex) * 0.5;
                double midZ = (sz + ez) * 0.5;
                double perpX = length > 1e-6 ? -(ez - sz) / length : 0.0;
                double perpZ = length > 1e-6 ? (ex - sx) / length : 1.0;
                double bend = (patchRng.NextDouble() - 0.5) * width * 0.8;
                var path = new[]
                {
                    new FloraPoint(sx, sz),
                    new FloraPoint(midX + (perpX * bend), midZ + (perpZ * bend)),
                    new FloraPoint(ex, ez),
                };
                double halfWidth = width * 0.5;
                double minX = Math.Min(sx, Math.Min(midX + (perpX * bend), ex)) - halfWidth;
                double maxX = Math.Max(sx, Math.Max(midX + (perpX * bend), ex)) + halfWidth;
                double minZ = Math.Min(sz, Math.Min(midZ + (perpZ * bend), ez)) - halfWidth;
                double maxZ = Math.Max(sz, Math.Max(midZ + (perpZ * bend), ez)) + halfWidth;
                builder = new PatchBuilder
                {
                    Id = id,
                    Kind = kind,
                    CenterX = midX,
                    CenterZ = midZ,
                    RadiusMeters = halfWidth,
                    LengthMeters = length,
                    Density01 = effectiveDensity,
                    BoundsMinX = Math.Clamp(minX, -extent, extent),
                    BoundsMaxX = Math.Clamp(maxX, -extent, extent),
                    BoundsMinZ = Math.Clamp(minZ, -extent, extent),
                    BoundsMaxZ = Math.Clamp(maxZ, -extent, extent),
                    Path = path,
                    Seed = patchSeed,
                };
            }
            else
            {
                double radius = kind == FloraPatchKind.Island
                    ? 9.0 + (featureRng.NextDouble() * 9.0)
                    : 16.0 + (featureRng.NextDouble() * 14.0);
                (double cx, double cz) = SampleDisc(
                    featureRng,
                    extent,
                    radius + 2.0,
                    clearings,
                    placedPatchCenters,
                    Math.Max(8.0, radius * 0.8));
                builder = new PatchBuilder
                {
                    Id = id,
                    Kind = kind,
                    CenterX = cx,
                    CenterZ = cz,
                    RadiusMeters = radius,
                    LengthMeters = 0.0,
                    Density01 = effectiveDensity,
                    BoundsMinX = Math.Clamp(cx - radius, -extent, extent),
                    BoundsMaxX = Math.Clamp(cx + radius, -extent, extent),
                    BoundsMinZ = Math.Clamp(cz - radius, -extent, extent),
                    BoundsMaxZ = Math.Clamp(cz + radius, -extent, extent),
                    Seed = patchSeed,
                };
            }

            double area = kind == FloraPatchKind.Corridor
                ? builder.LengthMeters * Math.Max(2.0, builder.RadiusMeters * 2.0)
                : Math.PI * builder.RadiusMeters * builder.RadiusMeters;
            double localFactor = kind switch
            {
                FloraPatchKind.Island => 1.25,
                FloraPatchKind.Corridor => 0.95,
                _ => 1.0,
            };
            int patchTarget = (int)Math.Round(area * TreePerSquareMeterAtFullDensity * effectiveDensity * localFactor);
            int maxPerPatch = kind == FloraPatchKind.Island ? 48 : 110;
            patchTarget = Math.Clamp(patchTarget, 1, Math.Min(maxPerPatch, treeBudget));
            FloraSpeciesDefinition dominant = FloraCatalog.PickSpecies(patchRng, climate, understory: false, edge: false);
            builder.DominantSpeciesId = dominant.Id;
            bool firstTree = true;
            int placed = 0;
            for (int attempt = 0; attempt < patchTarget * PlacementAttempts && placed < patchTarget && treeBudget > 0; attempt++)
            {
                (double x, double z) = SamplePatchPoint(patchRng, builder);
                x = Math.Clamp(x, -extent + 1.0, extent - 1.0);
                z = Math.Clamp(z, -extent + 1.0, extent - 1.0);
                if (!IsOutsideClearings(clearings, x, z, 1.0) || IsOnTrail(trails, x, z, 1.0))
                {
                    continue;
                }

                FloraSpeciesDefinition species = firstTree
                    ? dominant
                    : FloraCatalog.PickSpecies(patchRng, climate, understory: false, edge: false);
                firstTree = false;
                TreeInstance tree = CreateInstance(
                    patchRng,
                    species,
                    builder.Id,
                    x,
                    z,
                    climate,
                    isUnderstory: false,
                    isEdge: false,
                    instanceIndex: trees.Count);
                trees.Add(tree);
                placed++;
                treeTotal++;
                treeBudget--;
            }

            builder.TreeCount = placed;
            if (placed > 0)
            {
                builders.Add(builder);
                if (kind != FloraPatchKind.Corridor)
                {
                    placedPatchCenters.Add((builder.CenterX, builder.CenterZ, builder.RadiusMeters));
                }
            }
        }

        // 4. Опушки вокруг полян: опушечные деревья и подлесок.
        int edgeIndex = 0;
        foreach ((double cx, double cz, double clearingRadius) in clearings)
        {
            double ringRadius = clearingRadius + 4.0;
            double circumference = 2.0 * Math.PI * ringRadius;
            int edgeTarget = (int)Math.Round(circumference * 0.14 * effectiveDensity);
            edgeTarget = Math.Clamp(edgeTarget, 1, 14);
            ulong edgeSeed = featureRng.NextUInt64();
            var edgeRng = new DeterministicRandom(edgeSeed);
            string edgeId = "edge-" + edgeIndex.ToString(System.Globalization.CultureInfo.InvariantCulture);
            var edgeBuilder = new PatchBuilder
            {
                Id = edgeId,
                Kind = FloraPatchKind.ForestEdge,
                CenterX = cx,
                CenterZ = cz,
                RadiusMeters = ringRadius,
                LengthMeters = 0.0,
                Density01 = effectiveDensity,
                BoundsMinX = Math.Clamp(cx - ringRadius - 3.0, -extent, extent),
                BoundsMaxX = Math.Clamp(cx + ringRadius + 3.0, -extent, extent),
                BoundsMinZ = Math.Clamp(cz - ringRadius - 3.0, -extent, extent),
                BoundsMaxZ = Math.Clamp(cz + ringRadius + 3.0, -extent, extent),
                Seed = edgeSeed,
            };
            int edgePlaced = 0;
            for (int i = 0; i < edgeTarget && treeBudget > 0; i++)
            {
                bool ok = false;
                double x = cx;
                double z = cz;
                for (int attempt = 0; attempt < PlacementAttempts; attempt++)
                {
                    double angle = edgeRng.NextDouble(0.0, Math.PI * 2.0);
                    double radius = ringRadius + edgeRng.NextDouble(-1.8, 2.4);
                    double candidateX = Math.Clamp(cx + (Math.Cos(angle) * radius), -extent + 1.0, extent - 1.0);
                    double candidateZ = Math.Clamp(cz + (Math.Sin(angle) * radius), -extent + 1.0, extent - 1.0);
                    if (IsOnTrail(trails, candidateX, candidateZ, 1.0))
                    {
                        continue;
                    }

                    x = candidateX;
                    z = candidateZ;
                    ok = true;
                    break;
                }

                if (!ok)
                {
                    continue;
                }

                FloraSpeciesDefinition species = FloraCatalog.PickSpecies(edgeRng, climate, understory: false, edge: true);
                TreeInstance tree = CreateInstance(edgeRng, species, edgeId, x, z, climate, false, true, trees.Count);
                if (edgePlaced == 0)
                {
                    edgeBuilder.DominantSpeciesId = species.Id;
                }

                trees.Add(tree);
                edgePlaced++;
                treeTotal++;
                treeBudget--;
            }

            // Травы/цветы на поляне и по опушке.
            if (opts.IncludeUnderstory && trees.Count < 900)
            {
                int clearingUnderstory = (int)Math.Round(Math.PI * clearingRadius * clearingRadius * 0.035 * (0.3 + effectiveDensity));
                clearingUnderstory = Math.Clamp(clearingUnderstory, 1, 18);
                PatchBuilder? clearingBuilder = builders.Find(b => b.Kind == FloraPatchKind.Clearing
                    && Math.Abs(b.CenterX - cx) < 1e-6 && Math.Abs(b.CenterZ - cz) < 1e-6);
                for (int i = 0; i < clearingUnderstory; i++)
                {
                    double angle = edgeRng.NextDouble(0.0, Math.PI * 2.0);
                    double rr = clearingRadius * Math.Sqrt(edgeRng.NextDouble()) * 0.92;
                    double x = Math.Clamp(cx + (Math.Cos(angle) * rr), -extent + 1.0, extent - 1.0);
                    double z = Math.Clamp(cz + (Math.Sin(angle) * rr), -extent + 1.0, extent - 1.0);
                    FloraSpeciesDefinition species = FloraCatalog.PickSpecies(edgeRng, climate, understory: true, edge: true);
                    TreeInstance item = CreateInstance(edgeRng, species, clearingBuilder?.Id ?? edgeId, x, z, climate, true, true, trees.Count);
                    trees.Add(item);
                    if (clearingBuilder is not null)
                    {
                        clearingBuilder.UnderstoryCount++;
                    }
                }

                int edgeUnderstory = (int)Math.Round(edgePlaced * 0.6);
                for (int i = 0; i < edgeUnderstory && trees.Count < 900; i++)
                {
                    double angle = edgeRng.NextDouble(0.0, Math.PI * 2.0);
                    double radius = ringRadius + edgeRng.NextDouble(-1.5, 1.5);
                    double x = Math.Clamp(cx + (Math.Cos(angle) * radius), -extent + 1.0, extent - 1.0);
                    double z = Math.Clamp(cz + (Math.Sin(angle) * radius), -extent + 1.0, extent - 1.0);
                    FloraSpeciesDefinition species = FloraCatalog.PickSpecies(edgeRng, climate, understory: true, edge: true);
                    TreeInstance item = CreateInstance(edgeRng, species, edgeId, x, z, climate, true, true, trees.Count);
                    trees.Add(item);
                    edgeBuilder.UnderstoryCount++;
                }
            }

            edgeBuilder.TreeCount = edgePlaced;
            if (edgePlaced > 0 || edgeBuilder.UnderstoryCount > 0)
            {
                builders.Add(edgeBuilder);
            }

            edgeIndex++;
        }

        // 5. Подлесок вокруг деревьев (в пределах бюджета).
        if (opts.IncludeUnderstory)
        {
            int maxUnderstory = Math.Min(opts.MaxTreesPerRegion, 280);
            var treeSnapshot = new List<TreeInstance>(trees.Count);
            for (int i = 0; i < trees.Count; i++)
            {
                if (!trees[i].IsUnderstory)
                {
                    treeSnapshot.Add(trees[i]);
                }
            }

            var understoryRng = new DeterministicRandom(BiosphereSeeds.For(root, BiosphereDomain.Flora, key, BiosphereSeeds.PurposeFloraTrees, 0));
            int understoryCount = 0;
            for (int i = 0; i < trees.Count; i++)
            {
                if (trees[i].IsUnderstory)
                {
                    understoryCount++;
                }
            }

            for (int t = 0; t < treeSnapshot.Count && understoryCount < maxUnderstory; t++)
            {
                TreeInstance tree = treeSnapshot[t];
                double chance = 0.55 * (0.4 + effectiveDensity);
                if (!understoryRng.NextBool(chance))
                {
                    continue;
                }

                int spawnCount = understoryRng.NextBool(0.35) ? 2 : 1;
                for (int s = 0; s < spawnCount && understoryCount < maxUnderstory; s++)
                {
                    double angle = understoryRng.NextDouble(0.0, Math.PI * 2.0);
                    double distance = 0.8 + (understoryRng.NextDouble() * (1.8 + (tree.CanopyRadiusMeters * 0.25)));
                    double x = Math.Clamp(tree.X + (Math.Cos(angle) * distance), -extent + 1.0, extent - 1.0);
                    double z = Math.Clamp(tree.Z + (Math.Sin(angle) * distance), -extent + 1.0, extent - 1.0);
                    if (!IsOutsideClearings(clearings, x, z, 0.5) || IsOnTrail(trails, x, z, 0.4))
                    {
                        continue;
                    }

                    FloraSpeciesDefinition species = FloraCatalog.PickSpecies(understoryRng, climate, understory: true, edge: false);
                    TreeInstance item = CreateInstance(understoryRng, species, tree.PatchId, x, z, climate, true, false, trees.Count);
                    trees.Add(item);
                    understoryCount++;
                    PatchBuilder? owner = builders.Find(b => b.Id == tree.PatchId);
                    if (owner is not null)
                    {
                        owner.UnderstoryCount++;
                    }
                }
            }
        }

        var patches = new List<FloraPatch>(builders.Count);
        for (int i = 0; i < builders.Count; i++)
        {
            patches.Add(builders[i].ToPatch());
        }

        return new FloraRegion
        {
            WorldSeed = worldSeed,
            PlanetSeed = planetSeed,
            PlanetType = planetType,
            Biome = biome,
            Climate = climate,
            Season = effectiveSeason,
            SeasonPalette = palette,
            Patches = patches,
            Trails = trails,
            Trees = trees,
        };
    }

    private static FloraClimate EvaluateClimateFromEnvironment(
        AtmosphereEnvironment environment,
        PlanetType planetType,
        AtmosphereBiome biome)
    {
        AtmosphereColumn column = environment.Column;
        double temperatureC = column.SurfaceTemperatureCelsius;
        double pressure = column.SurfacePressureKPa;
        double gravityG = column.SurfaceGravityMps2 / StandardGravityMps2;
        if (!double.IsFinite(gravityG) || gravityG <= 0.0)
        {
            gravityG = 1.0;
        }

        bool airless = column.IsAirless;
        bool solid = column.HasSolidSurface && planetType != PlanetType.GasGiant;
        double h2o = airless ? 0.0 : column.Composition.GetFraction(AtmosphereSpecies.H2O);
        double co2 = airless ? 0.0 : column.Composition.GetFraction(AtmosphereSpecies.CO2);
        double o2 = airless ? 0.0 : column.Composition.GetFraction(AtmosphereSpecies.O2);

        double humidity = BiomeBaseHumidity(planetType) + (0.22 * Math.Clamp(h2o / 0.03, 0.0, 1.0));
        AtmosphereBiome effectiveBiome = AtmosphereGenerator.ResolveBiome(planetType, biome);
        humidity += effectiveBiome switch
        {
            AtmosphereBiome.Ocean or AtmosphereBiome.Jungle => 0.12,
            AtmosphereBiome.Desert => -0.06,
            AtmosphereBiome.Ice => -0.06,
            _ => 0.0,
        };
        humidity = Math.Clamp(humidity, 0.0, 1.0);

        double tempSuit = SmoothStep(-35.0, 0.0, temperatureC) * (1.0 - SmoothStep(42.0, 60.0, temperatureC));
        double pressureSuit = airless || !solid ? 0.0 : SmoothStep(4.0, 30.0, pressure) * (1.0 - SmoothStep(350.0, 900.0, pressure));
        double oxygenFactor = 0.35 + (0.65 * Math.Clamp(o2 / 0.16, 0.0, 1.0));
        double co2Ppm = co2 * 1.0e6;
        double co2Factor = Math.Clamp(0.85 + (0.27 * Math.Clamp(Math.Log10(1.0 + (co2Ppm / 50.0)) / 4.0, 0.0, 1.0)), 0.85, 1.15);
        double photo = Math.Clamp(environment.Habitability.PhotosynthesisScore01, 0.0, 1.0);
        double photoFactor = 0.4 + (0.6 * photo);
        double toxicityPenalty = 1.0 - Math.Clamp(
            Math.Max(environment.Toxicity.ToxicityIndex01, environment.Toxicity.Corrosivity01) * 1.05,
            0.0,
            1.0);
        double atmosphereSuit = airless || !solid
            ? 0.0
            : Math.Clamp(pressureSuit * oxygenFactor * co2Factor * photoFactor * toxicityPenalty, 0.0, 1.0);

        double moistureFactor = 0.35 + (0.65 * humidity);
        double biomeBase = BiomeBaseDensity(planetType);
        double density = airless || !solid
            ? 0.0
            : Math.Clamp(biomeBase * tempSuit * moistureFactor * atmosphereSuit, 0.0, 1.0);

        return new FloraClimate
        {
            PlanetType = planetType,
            Biome = biome,
            TemperatureC = temperatureC,
            PressureKPa = pressure,
            SurfaceGravityG = gravityG,
            Humidity01 = humidity,
            H2OFraction = h2o,
            Co2Fraction = co2,
            O2Fraction = o2,
            PhotosynthesisScore01 = photo,
            HabitabilityScore01 = Math.Clamp(environment.Habitability.HabitabilityScore01, 0.0, 1.0),
            Toxicity01 = Math.Clamp(environment.Toxicity.ToxicityIndex01, 0.0, 1.0),
            Corrosivity01 = Math.Clamp(environment.Toxicity.Corrosivity01, 0.0, 1.0),
            RadiationTransmission01 = Math.Clamp(environment.Radiation.SurfaceRadiationTransmission01, 0.0, 1.0),
            IsAirless = airless,
            HasSolidSurface = solid,
            TemperatureSuitability01 = tempSuit,
            AtmosphereSuitability01 = atmosphereSuit,
            Density01 = density,
            DensityClass = DensityClassFor(density),
        };
    }

    private static double BiomeBaseHumidity(PlanetType planetType) => planetType switch
    {
        PlanetType.Jungle => 0.52,
        PlanetType.Oceanic => 0.46,
        PlanetType.Exotic => 0.30,
        PlanetType.Rocky => 0.22,
        PlanetType.Toxic => 0.18,
        PlanetType.Ice => 0.14,
        PlanetType.Radioactive => 0.10,
        PlanetType.Desert => 0.06,
        PlanetType.Volcanic => 0.05,
        _ => 0.0,
    };

    private static FloraPatchKind ChoosePatchKind(DeterministicRandom rng, double density, int patchIndex)
    {
        if (density < 0.12)
        {
            return FloraPatchKind.Island;
        }

        // Гарантируем разнообразие патчей: роща, коридор и островок присутствуют в лесах.
        if (patchIndex == 0)
        {
            return FloraPatchKind.Grove;
        }

        if (patchIndex == 1)
        {
            return FloraPatchKind.Corridor;
        }

        if (patchIndex == 2)
        {
            return FloraPatchKind.Island;
        }

        double roll = rng.NextDouble();
        if (roll < 0.6)
        {
            return FloraPatchKind.Grove;
        }

        return roll < 0.8 ? FloraPatchKind.Corridor : FloraPatchKind.Island;
    }

    private static IReadOnlyList<FloraPoint> BuildTrailPath(DeterministicRandom rng, double extent, int trailIndex)
    {
        int segmentCount = 3 + rng.NextInt(2);
        double startX = -extent + 6.0 + (rng.NextDouble() * Math.Max(1.0, extent * 0.4));
        double startZ = (rng.NextDouble() < 0.5 ? -1.0 : 1.0) * (extent - 6.0 - (rng.NextDouble() * 10.0));
        var points = new List<FloraPoint>(segmentCount + 1)
        {
            new(startX, startZ),
        };
        double x = startX;
        double z = startZ;
        for (int i = 1; i <= segmentCount; i++)
        {
            double progress = i / (double)segmentCount;
            double targetX = (extent - 10.0) * (rng.NextDouble() * 2.0 - 1.0) * progress;
            double targetZ = -startZ * progress;
            x = Math.Clamp(x + ((targetX - x) * 0.55) + ((rng.NextDouble() - 0.5) * 22.0), -extent + 6.0, extent - 6.0);
            z = Math.Clamp(z + ((targetZ - z) * 0.55) + ((rng.NextDouble() - 0.5) * 12.0), -extent + 6.0, extent - 6.0);
            points.Add(new FloraPoint(x, z));
        }

        // Небольшой сдвиг по индексу тропы, чтобы тропы не совпадали при одинаковых сидах.
        if (trailIndex > 0)
        {
            points[0] = new FloraPoint(points[0].X + (trailIndex * 7.0), points[0].Z);
        }

        return points;
    }

    private static PatchBuilder BuildPolylinePatch(
        string id,
        FloraPatchKind kind,
        IReadOnlyList<FloraPoint> path,
        double halfWidth,
        double length,
        double density,
        ulong seed,
        double boundsPad)
    {
        double minX = double.MaxValue;
        double maxX = double.MinValue;
        double minZ = double.MaxValue;
        double maxZ = double.MinValue;
        double sumX = 0.0;
        double sumZ = 0.0;
        for (int i = 0; i < path.Count; i++)
        {
            minX = Math.Min(minX, path[i].X);
            maxX = Math.Max(maxX, path[i].X);
            minZ = Math.Min(minZ, path[i].Z);
            maxZ = Math.Max(maxZ, path[i].Z);
            sumX += path[i].X;
            sumZ += path[i].Z;
        }

        return new PatchBuilder
        {
            Id = id,
            Kind = kind,
            CenterX = path.Count > 0 ? sumX / path.Count : 0.0,
            CenterZ = path.Count > 0 ? sumZ / path.Count : 0.0,
            RadiusMeters = halfWidth,
            LengthMeters = length,
            Density01 = density,
            BoundsMinX = minX - boundsPad,
            BoundsMaxX = maxX + boundsPad,
            BoundsMinZ = minZ - boundsPad,
            BoundsMaxZ = maxZ + boundsPad,
            Path = path,
            Seed = seed,
        };
    }

    private static (double X, double Z) SampleDisc(
        DeterministicRandom rng,
        double extent,
        double radius,
        List<(double X, double Z, double Radius)> clearings,
        List<(double X, double Z, double Radius)>? placed,
        double minClearance)
    {
        double limit = Math.Max(1.0, extent - radius);
        for (int attempt = 0; attempt < 20; attempt++)
        {
            double x = rng.NextDouble(-limit, limit);
            double z = rng.NextDouble(-limit, limit);
            bool ok = true;
            for (int i = 0; i < clearings.Count; i++)
            {
                double dx = x - clearings[i].X;
                double dz = z - clearings[i].Z;
                double need = clearings[i].Radius + minClearance;
                if ((dx * dx) + (dz * dz) < need * need)
                {
                    ok = false;
                    break;
                }
            }

            if (ok && placed is not null)
            {
                for (int i = 0; i < placed.Count; i++)
                {
                    double dx = x - placed[i].X;
                    double dz = z - placed[i].Z;
                    double need = (placed[i].Radius + radius) * 0.55;
                    if ((dx * dx) + (dz * dz) < need * need)
                    {
                        ok = false;
                        break;
                    }
                }
            }

            if (ok)
            {
                return (x, z);
            }
        }

        return (rng.NextDouble(-limit, limit), rng.NextDouble(-limit, limit));
    }

    private static (double X, double Z) RandomPointWithin(DeterministicRandom rng, double extent)
        => (rng.NextDouble(-extent, extent), rng.NextDouble(-extent, extent));

    private static (double X, double Z) SamplePatchPoint(DeterministicRandom rng, PatchBuilder builder)
    {
        if (builder.Kind == FloraPatchKind.Corridor && builder.Path.Count >= 2)
        {
            double t = rng.NextDouble();
            double total = builder.LengthMeters;
            double target = t * total;
            double walked = 0.0;
            for (int i = 1; i < builder.Path.Count; i++)
            {
                FloraPoint a = builder.Path[i - 1];
                FloraPoint b = builder.Path[i];
                double dx = b.X - a.X;
                double dz = b.Z - a.Z;
                double segment = Math.Sqrt((dx * dx) + (dz * dz));
                if (segment <= 1e-9)
                {
                    continue;
                }

                if (walked + segment >= target || i == builder.Path.Count - 1)
                {
                    double localT = Math.Clamp((target - walked) / segment, 0.0, 1.0);
                    double px = a.X + (dx * localT);
                    double pz = a.Z + (dz * localT);
                    double perpX = -dz / segment;
                    double perpZ = dx / segment;
                    double lateral = (rng.NextDouble() - 0.5) * 2.0 * builder.RadiusMeters * 0.85;
                    return (px + (perpX * lateral), pz + (perpZ * lateral));
                }

                walked += segment;
            }
        }

        double angle = rng.NextDouble(0.0, Math.PI * 2.0);
        double rr = builder.RadiusMeters * Math.Sqrt(rng.NextDouble());
        return (builder.CenterX + (Math.Cos(angle) * rr), builder.CenterZ + (Math.Sin(angle) * rr));
    }

    private static bool IsOutsideClearings(List<(double X, double Z, double Radius)> clearings, double x, double z, double margin)
    {
        for (int i = 0; i < clearings.Count; i++)
        {
            double dx = x - clearings[i].X;
            double dz = z - clearings[i].Z;
            double need = clearings[i].Radius + margin;
            if ((dx * dx) + (dz * dz) < need * need)
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsOnTrail(List<FloraTrail> trails, double x, double z, double margin)
    {
        for (int i = 0; i < trails.Count; i++)
        {
            FloraTrail trail = trails[i];
            double half = (trail.WidthMeters * 0.5) + margin;
            double halfSq = half * half;
            for (int p = 1; p < trail.Path.Count; p++)
            {
                if (DistanceSquaredToSegment(x, z, trail.Path[p - 1], trail.Path[p]) < halfSq)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static double DistanceSquaredToSegment(double x, double z, FloraPoint a, FloraPoint b)
    {
        double dx = b.X - a.X;
        double dz = b.Z - a.Z;
        double lengthSq = (dx * dx) + (dz * dz);
        if (lengthSq <= 1e-12)
        {
            double ex = x - a.X;
            double ez = z - a.Z;
            return (ex * ex) + (ez * ez);
        }

        double t = Math.Clamp((((x - a.X) * dx) + ((z - a.Z) * dz)) / lengthSq, 0.0, 1.0);
        double px = a.X + (dx * t);
        double pz = a.Z + (dz * t);
        double rx = x - px;
        double rz = z - pz;
        return (rx * rx) + (rz * rz);
    }

    private static double PolylineLength(IReadOnlyList<FloraPoint> path)
    {
        double length = 0.0;
        for (int i = 1; i < path.Count; i++)
        {
            double dx = path[i].X - path[i - 1].X;
            double dz = path[i].Z - path[i - 1].Z;
            length += Math.Sqrt((dx * dx) + (dz * dz));
        }

        return length;
    }

    private static TreeInstance CreateInstance(
        DeterministicRandom rng,
        FloraSpeciesDefinition species,
        string patchId,
        double x,
        double z,
        FloraClimate climate,
        bool isUnderstory,
        bool isEdge,
        int instanceIndex)
    {
        double heightT = rng.NextDouble();
        double baseHeight = Lerp(species.HeightMinMeters, species.HeightMaxMeters, heightT);
        double climateScale = Math.Clamp(0.85 + (0.25 * climate.AtmosphereSuitability01), 0.8, 1.15);
        double gravityScale = Math.Clamp(1.05 - (0.08 * (climate.SurfaceGravityG - 1.0)), 0.85, 1.15);
        double height = isUnderstory ? baseHeight : Math.Max(0.5, baseHeight * climateScale * gravityScale);
        double canopyT = rng.NextDouble();
        double canopy = Lerp(species.CanopyMinMeters, species.CanopyMaxMeters, canopyT);
        if (!isUnderstory)
        {
            canopy = Math.Max(canopy * climateScale, height * 0.18);
        }

        double trunk = isUnderstory ? 0.0 : Lerp(species.TrunkRadiusMinMeters, species.TrunkRadiusMaxMeters, rng.NextDouble()) * gravityScale;
        double collision = isUnderstory
            ? (species.Form == FloraForm.Grass ? 0.0 : Math.Max(0.12, species.TrunkRadiusMaxMeters))
            : trunk + 0.35;
        double shade = isUnderstory
            ? species.Shade01 * 0.3
            : Math.Clamp(species.Shade01 * (canopy / Math.Max(1.0, species.CanopyMaxMeters)) * (0.75 + (0.5 * climate.Humidity01)), 0.0, 1.0);
        double cover = Math.Clamp(
            species.Cover01 * (isUnderstory ? 0.9 : (isEdge ? 1.2 : 1.0)),
            0.0,
            1.0);
        bool harvestable = species.Form != FloraForm.Grass;
        int harvestYield = harvestable ? rng.NextInt(species.HarvestYieldMin, species.HarvestYieldMax + 1) : 0;
        double variant = rng.NextDouble();
        ulong seed = BiosphereSeeds.Mix(rng.NextUInt64() ^ (ulong)(uint)instanceIndex);

        return new TreeInstance
        {
            Id = "tree-" + instanceIndex.ToString(System.Globalization.CultureInfo.InvariantCulture),
            SpeciesId = species.Id,
            Kind = species.Kind,
            Form = species.Form,
            PatchId = patchId,
            X = x,
            Z = z,
            GroundHeightMeters = 0.0,
            HeightMeters = Math.Round(height, 2, MidpointRounding.AwayFromZero),
            CanopyRadiusMeters = Math.Round(Math.Max(0.1, canopy), 2, MidpointRounding.AwayFromZero),
            TrunkRadiusMeters = Math.Round(trunk, 3, MidpointRounding.AwayFromZero),
            CollisionRadiusMeters = Math.Round(collision, 3, MidpointRounding.AwayFromZero),
            Shade01 = Math.Round(Math.Clamp(shade, 0.0, 1.0), 3, MidpointRounding.AwayFromZero),
            Cover01 = Math.Round(cover, 3, MidpointRounding.AwayFromZero),
            IsUnderstory = isUnderstory,
            IsEdge = isEdge,
            IsHarvestable = harvestable,
            HarvestResourceId = harvestable ? species.HarvestResourceId : string.Empty,
            HarvestYield = harvestYield,
            SoundId = species.SoundId,
            ScentId = species.ScentId,
            Variant01 = Math.Round(variant, 4, MidpointRounding.AwayFromZero),
            Seed = seed,
        };
    }

    private static double Lerp(double min, double max, double t) => min + ((max - min) * Math.Clamp(t, 0.0, 1.0));

    private static double SmoothStep(double edge0, double edge1, double value)
    {
        if (edge1 <= edge0)
        {
            return value >= edge1 ? 1.0 : 0.0;
        }

        double t = Math.Clamp((value - edge0) / (edge1 - edge0), 0.0, 1.0);
        return t * t * (3.0 - (2.0 * t));
    }

    private static void EnsureDefined(PlanetType planetType, AtmosphereBiome biome)
    {
        if (!Enum.IsDefined(typeof(PlanetType), planetType))
        {
            throw new ArgumentOutOfRangeException(nameof(planetType), planetType, "Неизвестный тип планеты.");
        }

        if (!Enum.IsDefined(typeof(AtmosphereBiome), biome))
        {
            throw new ArgumentOutOfRangeException(nameof(biome), biome, "Неизвестный биом атмосферы.");
        }
    }

    private sealed class PatchBuilder
    {
        public string Id { get; init; } = string.Empty;
        public FloraPatchKind Kind { get; init; }
        public double CenterX { get; init; }
        public double CenterZ { get; init; }
        public double RadiusMeters { get; init; }
        public double LengthMeters { get; init; }
        public string DominantSpeciesId { get; set; } = string.Empty;
        public int TreeCount { get; set; }
        public int UnderstoryCount { get; set; }
        public double Density01 { get; init; }
        public double BoundsMinX { get; init; }
        public double BoundsMaxX { get; init; }
        public double BoundsMinZ { get; init; }
        public double BoundsMaxZ { get; init; }
        public IReadOnlyList<FloraPoint> Path { get; init; } = Array.Empty<FloraPoint>();
        public ulong Seed { get; init; }

        public FloraPatch ToPatch() => new()
        {
            Id = Id,
            Kind = Kind,
            CenterX = CenterX,
            CenterZ = CenterZ,
            RadiusMeters = RadiusMeters,
            LengthMeters = LengthMeters,
            DominantSpeciesId = DominantSpeciesId,
            TreeCount = TreeCount,
            UnderstoryCount = UnderstoryCount,
            Density01 = Density01,
            BoundsMinX = BoundsMinX,
            BoundsMaxX = BoundsMaxX,
            BoundsMinZ = BoundsMinZ,
            BoundsMaxZ = BoundsMaxZ,
            Path = Path,
            Seed = Seed,
        };
    }
}
