using System;
using System.Collections.Generic;
using DarkSpace.Core.Atmosphere;
using DarkSpace.Core.Biosphere;
using DarkSpace.Core.Data;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты ядра флоры и лесов: каталог, климат, плотность по биомам/атмосферам, патчи, сезоны.</summary>
public sealed class BiosphereFloraTests
{
    [Fact]
    public void Catalog_CoversRequiredKinds_AndHasValidMetadata()
    {
        FloraKind[] required =
        {
            FloraKind.Conifer,
            FloraKind.Broadleaf,
            FloraKind.Palm,
            FloraKind.GiantFern,
            FloraKind.Fungal,
            FloraKind.Flowering,
            FloraKind.Shrub,
            FloraKind.Grass,
        };
        foreach (FloraKind kind in required)
        {
            Assert.NotEmpty(FloraCatalog.ForKind(kind));
        }

        Assert.Equal(FloraCatalog.All.Count, FloraCatalog.Count);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (FloraSpeciesDefinition species in FloraCatalog.All)
        {
            Assert.True(ids.Add(species.Id));
            Assert.False(string.IsNullOrWhiteSpace(species.NameRu));
            Assert.False(string.IsNullOrWhiteSpace(species.HarvestResourceId));
            Assert.False(string.IsNullOrWhiteSpace(species.SoundId));
            Assert.False(string.IsNullOrWhiteSpace(species.ScentId));
            Assert.True(species.Weight > 0);
            Assert.True(species.MinTemperatureC < species.MaxTemperatureC);
            Assert.InRange(species.MinHumidity01, 0.0, 1.0);
            Assert.InRange(species.PrefersHumidity01, 0.0, 1.0);
            Assert.True(species.HeightMinMeters > 0.0 && species.HeightMinMeters < species.HeightMaxMeters);
            Assert.True(species.CanopyMinMeters > 0.0 && species.CanopyMinMeters <= species.CanopyMaxMeters);
            Assert.True(species.TrunkRadiusMinMeters >= 0.0 && species.TrunkRadiusMinMeters <= species.TrunkRadiusMaxMeters);
            Assert.InRange(species.Shade01, 0.0, 1.0);
            Assert.InRange(species.Cover01, 0.0, 1.0);
            Assert.True(species.HarvestYieldMin >= 1 && species.HarvestYieldMin <= species.HarvestYieldMax);
            Assert.Same(species, FloraCatalog.Get(species.Id));
            Assert.Same(species, FloraCatalog.Find(species.Id));
        }

        Assert.Null(FloraCatalog.Find("no-such-species"));
        Assert.Throws<KeyNotFoundException>(() => FloraCatalog.Get("no-such-species"));
        Assert.Throws<ArgumentNullException>(() => FloraCatalog.Get("no-such-species".Length > 0 ? null! : string.Empty));
        Assert.Throws<ArgumentNullException>(() => FloraCatalog.Find(null!));
    }

    [Fact]
    public void Catalog_Candidates_RespectClimateAndEdgeFilters()
    {
        AtmosphereEnvironment tropical = BiosphereTestKit.Earthlike(PlanetType.Jungle, 300.15);
        FloraClimate tropicalClimate = FloraGenerator.EvaluateClimate(1, 2, PlanetType.Jungle, AtmosphereBiome.Jungle, tropical);
        IReadOnlyList<FloraSpeciesDefinition> trees = FloraCatalog.Candidates(tropicalClimate, understory: false, edge: false);
        var kinds = new HashSet<FloraKind>();
        foreach (FloraSpeciesDefinition species in trees)
        {
            kinds.Add(species.Kind);
            Assert.False(species.IsUnderstory);
            Assert.NotEqual(FloraKind.HyperTree, species.Kind);
        }

        Assert.Contains(FloraKind.Palm, kinds);
        Assert.Contains(FloraKind.GiantFern, kinds);
        Assert.Contains(FloraKind.Fungal, kinds);
        Assert.Contains(FloraKind.Flowering, kinds);
        Assert.DoesNotContain(FloraKind.Conifer, kinds);

        IReadOnlyList<FloraSpeciesDefinition> cold = FloraCatalog.Candidates(
            FloraGenerator.EvaluateClimate(1, 2, PlanetType.Rocky, AtmosphereBiome.Temperate, BiosphereTestKit.Earthlike(PlanetType.Rocky, 278.15)),
            understory: false,
            edge: false);
        Assert.Contains(cold, s => s.Kind == FloraKind.Conifer);

        IReadOnlyList<FloraSpeciesDefinition> edgeTrees = FloraCatalog.Candidates(tropicalClimate, understory: false, edge: true);
        Assert.NotEmpty(edgeTrees);
        foreach (FloraSpeciesDefinition species in edgeTrees)
        {
            Assert.Contains(species.Kind, new[] { FloraKind.Flowering, FloraKind.Broadleaf, FloraKind.GiantFern });
        }

        IReadOnlyList<FloraSpeciesDefinition> edgeUnderstory = FloraCatalog.Candidates(tropicalClimate, understory: true, edge: true);
        Assert.NotEmpty(edgeUnderstory);
        foreach (FloraSpeciesDefinition species in edgeUnderstory)
        {
            Assert.True(species.IsUnderstory);
            Assert.Contains(species.Kind, new[] { FloraKind.Shrub, FloraKind.Grass });
        }

        FloraClimate frozen = FloraGenerator.EvaluateClimate(1, 2, PlanetType.Jungle, AtmosphereBiome.Jungle, BiosphereTestKit.Earthlike(PlanetType.Jungle, 213.15));
        Assert.Empty(FloraCatalog.Candidates(frozen, understory: false, edge: false));
        Assert.Throws<ArgumentNullException>(() => FloraCatalog.Candidates(null!));
        Assert.Throws<ArgumentNullException>(() => FloraCatalog.PickSpecies(null!, tropicalClimate));
        Assert.Throws<ArgumentNullException>(() => FloraCatalog.PickSpecies(new DarkSpace.Core.Utils.DeterministicRandom(1), null!));
    }

    [Fact]
    public void ForestDensity_EarthlikeJungleAndOceanic_MuchGreaterThanDesertAndIce()
    {
        int jungleTotal = 0;
        int oceanicTotal = 0;
        int desertTotal = 0;
        int iceTotal = 0;
        for (ulong seed = 1; seed <= 4; seed++)
        {
            int jungle = FloraGenerator.Generate(100 + seed, seed, PlanetType.Jungle).TreeCount;
            int oceanic = FloraGenerator.Generate(100 + seed, seed, PlanetType.Oceanic).TreeCount;
            int desert = FloraGenerator.Generate(100 + seed, seed, PlanetType.Desert).TreeCount;
            int ice = FloraGenerator.Generate(100 + seed, seed, PlanetType.Ice).TreeCount;
            Assert.True(jungle > 40, $"Jungle seed {seed}: {jungle} деревьев.");
            Assert.True(oceanic > 30, $"Oceanic seed {seed}: {oceanic} деревьев.");
            Assert.Equal(0, desert);
            Assert.Equal(0, ice);
            jungleTotal += jungle;
            oceanicTotal += oceanic;
            desertTotal += desert;
            iceTotal += ice;
        }

        Assert.True(jungleTotal > (desertTotal + iceTotal) * 10 + 100);
        Assert.True(oceanicTotal > (desertTotal + iceTotal) * 10 + 80);

        FloraClimate jungleClimate = FloraGenerator.EvaluateClimate(7, 8, PlanetType.Jungle);
        FloraClimate oceanicClimate = FloraGenerator.EvaluateClimate(7, 8, PlanetType.Oceanic);
        Assert.True(jungleClimate.Density01 > 0.5);
        Assert.True(oceanicClimate.Density01 > 0.4);
        Assert.Contains(jungleClimate.DensityClass, new[] { "forest", "dense-forest" });
        Assert.Contains(oceanicClimate.DensityClass, new[] { "forest", "dense-forest" });
        Assert.True(FloraGenerator.BiomeBaseDensity(PlanetType.Jungle) > FloraGenerator.BiomeBaseDensity(PlanetType.Desert) * 5);
        Assert.Equal("barren", FloraGenerator.DensityClassFor(0.0));
        Assert.Equal("forest", FloraGenerator.DensityClassFor(0.5));
        Assert.Equal("dense-forest", FloraGenerator.DensityClassFor(0.9));
    }

    [Fact]
    public void Forests_EarthlikeDefaults_ProduceTreesPatchesAndUnderstory()
    {
        FloraRegion region = FloraGenerator.Generate(55, 77, PlanetType.Jungle);
        Assert.True(region.IsVegetated);
        Assert.True(region.TreeCount > 40, $"Деревьев: {region.TreeCount}");
        Assert.True(region.GroveCount >= 1);
        Assert.True(region.UnderstoryCount > 0);
        Assert.True(region.SpeciesCount >= 3, $"Видов: {region.SpeciesCount}");
        Assert.True(region.Patches.Count >= 3);
        Assert.True(region.MaxHeightMeters > 5.0);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (TreeInstance tree in region.Trees)
        {
            Assert.True(ids.Add(tree.Id));
            Assert.NotNull(FloraCatalog.Find(tree.SpeciesId));
            Assert.InRange(tree.X, -96.0, 96.0);
            Assert.InRange(tree.Z, -96.0, 96.0);
            Assert.True(tree.HeightMeters > 0.0);
            Assert.True(tree.CanopyRadiusMeters > 0.0);
            Assert.InRange(tree.Shade01, 0.0, 1.0);
            Assert.InRange(tree.Cover01, 0.0, 1.0);
            Assert.InRange(tree.Variant01, 0.0, 1.0);
            Assert.True(tree.GroundHeightMeters == 0.0);
            if (tree.IsUnderstory)
            {
                Assert.True(tree.CollisionRadiusMeters >= 0.0);
                Assert.True(tree.IsHarvestable || tree.Form == FloraForm.Grass);
            }
            else
            {
                Assert.True(tree.CollisionRadiusMeters > 0.35);
                Assert.True(tree.TrunkRadiusMeters > 0.0);
            }
        }
    }

    [Fact]
    public void Forests_HaveClearingsTrailsEdgesAndCorridorsOrIslands()
    {
        FloraRegion dense = FloraGenerator.Generate(101, 202, PlanetType.Jungle);
        Assert.True(dense.ClearingCount >= 1);
        Assert.True(dense.Trails.Count >= 1);
        Assert.True(dense.EdgeCount >= 1);
        bool hasGrove = false;
        bool hasCorridorOrIsland = false;
        foreach (FloraPatch patch in dense.Patches)
        {
            if (patch.Kind == FloraPatchKind.Grove)
            {
                hasGrove = true;
            }

            if (patch.Kind is FloraPatchKind.Corridor or FloraPatchKind.Island)
            {
                hasCorridorOrIsland = true;
            }
        }

        Assert.True(hasGrove);
        Assert.True(hasCorridorOrIsland);

        // Деревья не растут внутри полян и на полотне троп (с учётом ширины).
        foreach (TreeInstance tree in dense.Trees)
        {
            if (tree.IsUnderstory)
            {
                continue;
            }

            foreach (FloraPatch clearing in dense.Patches)
            {
                if (clearing.Kind != FloraPatchKind.Clearing)
                {
                    continue;
                }

                double dx = tree.X - clearing.CenterX;
                double dz = tree.Z - clearing.CenterZ;
                Assert.True(Math.Sqrt((dx * dx) + (dz * dz)) >= clearing.RadiusMeters - 0.01);
            }

            foreach (FloraTrail trail in dense.Trails)
            {
                double minDistance = MinDistanceToPolyline(tree.X, tree.Z, trail.Path);
                Assert.True(minDistance >= (trail.WidthMeters * 0.5) - 0.01);
            }
        }

        // В разреженном биоме (пустыня с землеподобной атмосферой) — только лесные островки.
        AtmosphereEnvironment desertEarthlike = BiosphereTestKit.Earthlike(PlanetType.Desert, 288.15);
        FloraRegion sparse = FloraGenerator.Generate(303, 404, PlanetType.Desert, AtmosphereBiome.Desert, desertEarthlike);
        Assert.InRange(sparse.Density01, 0.001, 0.15);
        Assert.Equal(1, sparse.GroveCount);
        Assert.Contains(sparse.Patches, p => p.Kind == FloraPatchKind.Island);
        Assert.True(sparse.TreeCount >= 1 && sparse.TreeCount <= 8);
        Assert.Equal(0, sparse.ClearingCount);
        Assert.Empty(sparse.Trails);
        Assert.Equal(0, sparse.EdgeCount);
    }

    [Fact]
    public void Climate_DependsOnHumidityCarbonDioxideTemperatureAndToxicity()
    {
        AtmosphereComposition dry = AtmosphereComposition.FromParts(
            (AtmosphereSpecies.N2, 0.7896),
            (AtmosphereSpecies.O2, 0.21),
            (AtmosphereSpecies.CO2, 0.0004));
        AtmosphereComposition humid = AtmosphereComposition.FromParts(
            (AtmosphereSpecies.N2, 0.7596),
            (AtmosphereSpecies.O2, 0.21),
            (AtmosphereSpecies.H2O, 0.03),
            (AtmosphereSpecies.CO2, 0.0004));
        double dryDensity = FloraGenerator.EvaluateClimate(
            1,
            2,
            PlanetType.Jungle,
            AtmosphereBiome.Jungle,
            BiosphereTestKit.Earthlike(PlanetType.Jungle, 295.15, 101.325, dry)).Density01;
        double humidDensity = FloraGenerator.EvaluateClimate(
            1,
            2,
            PlanetType.Jungle,
            AtmosphereBiome.Jungle,
            BiosphereTestKit.Earthlike(PlanetType.Jungle, 295.15, 101.325, humid)).Density01;
        Assert.True(humidDensity > dryDensity * 1.15, $"Влажный {humidDensity} vs сухой {dryDensity}");
        Assert.True(dryDensity > 0.1);

        // CO₂-бонус: больше CO₂ (в пределах нетоксичных) — чуть выше плотность.
        AtmosphereComposition lowCo2 = AtmosphereComposition.FromParts(
            (AtmosphereSpecies.N2, 0.7899),
            (AtmosphereSpecies.O2, 0.21),
            (AtmosphereSpecies.CO2, 0.0001));
        AtmosphereComposition richCo2 = AtmosphereComposition.FromParts(
            (AtmosphereSpecies.N2, 0.787),
            (AtmosphereSpecies.O2, 0.21),
            (AtmosphereSpecies.CO2, 0.003));
        double lowCo2Density = FloraGenerator.EvaluateClimate(
            1,
            2,
            PlanetType.Jungle,
            AtmosphereBiome.Jungle,
            BiosphereTestKit.Earthlike(PlanetType.Jungle, 295.15, 101.325, lowCo2)).Density01;
        double richCo2Density = FloraGenerator.EvaluateClimate(
            1,
            2,
            PlanetType.Jungle,
            AtmosphereBiome.Jungle,
            BiosphereTestKit.Earthlike(PlanetType.Jungle, 295.15, 101.325, richCo2)).Density01;
        Assert.True(richCo2Density > lowCo2Density);

        // Температура: оптимум 22 °C выше холода и жары.
        double warm = FloraGenerator.EvaluateClimate(
            1,
            2,
            PlanetType.Jungle,
            AtmosphereBiome.Jungle,
            BiosphereTestKit.Earthlike(PlanetType.Jungle, 295.15)).Density01;
        double cold = FloraGenerator.EvaluateClimate(
            1,
            2,
            PlanetType.Jungle,
            AtmosphereBiome.Jungle,
            BiosphereTestKit.Earthlike(PlanetType.Jungle, 263.15)).Density01;
        double hot = FloraGenerator.EvaluateClimate(
            1,
            2,
            PlanetType.Jungle,
            AtmosphereBiome.Jungle,
            BiosphereTestKit.Earthlike(PlanetType.Jungle, 333.15)).Density01;
        Assert.True(warm > cold);
        Assert.True(warm > hot);
        Assert.Equal(0.0, hot, 6);

        // Токсичная примесь подавляет плотность.
        AtmosphereComposition toxic = AtmosphereComposition.FromParts(
            (AtmosphereSpecies.N2, 0.7566),
            (AtmosphereSpecies.O2, 0.21),
            (AtmosphereSpecies.H2O, 0.03),
            (AtmosphereSpecies.CO2, 0.0004),
            (AtmosphereSpecies.SO2, 0.003));
        double toxicDensity = FloraGenerator.EvaluateClimate(
            1,
            2,
            PlanetType.Jungle,
            AtmosphereBiome.Jungle,
            BiosphereTestKit.Earthlike(PlanetType.Jungle, 295.15, 101.325, toxic)).Density01;
        Assert.True(toxicDensity < humidDensity * 0.5, $"Токсичная {toxicDensity} vs {humidDensity}");
    }

    [Fact]
    public void Flora_NoVegetation_OnGasGiantAirlessVolcanicAndIcy()
    {
        (PlanetType Type, AtmosphereBiome Biome)[] cases =
        {
            (PlanetType.GasGiant, AtmosphereBiome.Auto),
            (PlanetType.Rocky, AtmosphereBiome.Auto),
            (PlanetType.Volcanic, AtmosphereBiome.Auto),
            (PlanetType.Ice, AtmosphereBiome.Auto),
            (PlanetType.Toxic, AtmosphereBiome.Auto),
        };
        foreach ((PlanetType type, AtmosphereBiome biome) in cases)
        {
            FloraRegion region = FloraGenerator.Generate(1, 2, type, biome);
            Assert.False(region.IsVegetated);
            Assert.Equal(0, region.TreeCount);
            Assert.Equal(0, region.UnderstoryCount);
            Assert.Empty(region.Trees);
            Assert.Empty(region.Patches);
            Assert.Empty(region.Trails);
            Assert.True(region.Density01 < 0.001, $"{type}: плотность {region.Density01}");
            Assert.Equal("barren", region.Climate.DensityClass);
        }

        // Вулканическая/венероподобная атмосфера даже на джунглях/океане не даёт леса.
        AtmosphereEnvironment venus = BiosphereTestKit.Preset(AtmospherePresetKind.VenusianAcid, PlanetType.Jungle);
        FloraRegion poisoned = FloraGenerator.Generate(1, 2, PlanetType.Jungle, AtmosphereBiome.Acid, venus);
        Assert.True(poisoned.Density01 < 0.001);
        Assert.Equal(0, poisoned.TreeCount);
    }

    [Fact]
    public void Flora_Deterministic_AndDependsOnSeedsAndSeason()
    {
        FloraRegion first = FloraGenerator.Generate(700, 701, PlanetType.Oceanic);
        FloraRegion second = FloraGenerator.Generate(700, 701, PlanetType.Oceanic);
        Assert.Equal(first.TreeCount, second.TreeCount);
        Assert.Equal(first.UnderstoryCount, second.UnderstoryCount);
        Assert.Equal(first.Season, second.Season);
        Assert.Equal(first.SeasonPalette, second.SeasonPalette);
        Assert.Equal(first.Climate, second.Climate);
        Assert.Equal(Fingerprint(first), Fingerprint(second));

        FloraRegion otherPlanet = FloraGenerator.Generate(700, 702, PlanetType.Oceanic);
        Assert.NotEqual(Fingerprint(first), Fingerprint(otherPlanet));
        FloraRegion otherWorld = FloraGenerator.Generate(800, 701, PlanetType.Oceanic);
        Assert.NotEqual(Fingerprint(first), Fingerprint(otherWorld));

        FloraRegion spring = FloraGenerator.Generate(700, 701, PlanetType.Oceanic, season: FloraSeason.Spring);
        FloraRegion winter = FloraGenerator.Generate(700, 701, PlanetType.Oceanic, season: FloraSeason.Winter);
        Assert.Equal(FloraSeason.Spring, spring.Season);
        Assert.Equal(FloraSeason.Winter, winter.Season);
        Assert.NotEqual(spring.SeasonPalette.CanopyColor, winter.SeasonPalette.CanopyColor);
        Assert.Equal(Fingerprint(spring), Fingerprint(FloraGenerator.Generate(700, 701, PlanetType.Oceanic, season: FloraSeason.Spring)));
    }

    [Fact]
    public void Seasons_ChangePaletteBloomLeafDropSnow_AndWrapAround()
    {
        FloraSeasonPalette spring = FloraSeasonPalette.Resolve(FloraSeason.Spring, PlanetType.Jungle, 11, 0.8);
        FloraSeasonPalette summer = FloraSeasonPalette.Resolve(FloraSeason.Summer, PlanetType.Jungle, 11, 0.8);
        FloraSeasonPalette autumn = FloraSeasonPalette.Resolve(FloraSeason.Autumn, PlanetType.Jungle, 11, 0.8);
        FloraSeasonPalette winter = FloraSeasonPalette.Resolve(FloraSeason.Winter, PlanetType.Jungle, 11, 0.8);
        Assert.True(spring.Bloom01 > winter.Bloom01);
        Assert.True(autumn.LeafDrop01 > summer.LeafDrop01);
        Assert.True(winter.SnowCover01 > summer.SnowCover01);
        Assert.True(summer.LeafDrop01 < spring.LeafDrop01);
        Assert.NotEqual(summer.CanopyColor, autumn.CanopyColor);
        Assert.NotEqual(summer.CanopyColor, winter.CanopyColor);
        Assert.All(new[] { spring, summer, autumn, winter }, p =>
        {
            Assert.False(string.IsNullOrWhiteSpace(p.Summary));
            Assert.InRange(p.LeafDrop01, 0.0, 1.0);
            Assert.InRange(p.Bloom01, 0.0, 1.0);
            Assert.InRange(p.SnowCover01, 0.0, 1.0);
        });
        Assert.Equal(spring, FloraSeasonPalette.Resolve(FloraSeason.Spring, PlanetType.Jungle, 11, 0.8));

        var seasonsSeen = new HashSet<FloraSeason>();
        for (int i = 0; i < 4; i++)
        {
            seasonsSeen.Add(FloraGenerator.SeasonFor(12345UL, i * 0.25));
        }

        Assert.Equal(4, seasonsSeen.Count);
        Assert.Equal(FloraGenerator.SeasonFor(12345UL, 0.37), FloraGenerator.SeasonFor(12345UL, 1.37));
        Assert.Equal(FloraGenerator.SeasonFor(12345UL, 0.0), FloraGenerator.SeasonFor(12345UL, double.NaN));
    }

    [Fact]
    public void Trees_CarryCollisionHarvestCoverShadeSoundAndScentData()
    {
        FloraRegion region = FloraGenerator.Generate(31, 41, PlanetType.Jungle);
        Assert.True(region.Trees.Count > 0);
        bool sawUnderstory = false;
        bool sawGrass = false;
        foreach (TreeInstance tree in region.Trees)
        {
            FloraSpeciesDefinition definition = FloraCatalog.Get(tree.SpeciesId);
            Assert.Equal(definition.Kind, tree.Kind);
            Assert.Equal(definition.Form, tree.Form);
            Assert.Equal(definition.SoundId, tree.SoundId);
            Assert.Equal(definition.ScentId, tree.ScentId);
            Assert.Equal(definition.IsUnderstory, tree.IsUnderstory);
            bool shouldHarvest = definition.Form != FloraForm.Grass;
            Assert.Equal(shouldHarvest, tree.IsHarvestable);
            if (shouldHarvest)
            {
                Assert.Equal(definition.HarvestResourceId, tree.HarvestResourceId);
                Assert.InRange(tree.HarvestYield, definition.HarvestYieldMin, definition.HarvestYieldMax);
            }
            else
            {
                Assert.Equal(string.Empty, tree.HarvestResourceId);
                Assert.Equal(0, tree.HarvestYield);
                Assert.Equal(0.0, tree.CollisionRadiusMeters);
                Assert.True(tree.IsUnderstory);
                sawGrass = true;
            }

            if (tree.IsUnderstory)
            {
                sawUnderstory = true;
            }
        }

        Assert.True(sawUnderstory);
        Assert.True(sawGrass);
    }

    [Fact]
    public void Understory_ToggleAndPatchCounters_AreConsistent()
    {
        FloraRegion without = FloraGenerator.Generate(41, 51, PlanetType.Jungle, options: new FloraGenerationOptions { IncludeUnderstory = false });
        Assert.Equal(0, without.UnderstoryCount);
        Assert.True(without.TreeCount > 0);
        foreach (TreeInstance tree in without.Trees)
        {
            Assert.False(tree.IsUnderstory);
        }

        FloraRegion with = FloraGenerator.Generate(41, 51, PlanetType.Jungle);
        Assert.True(with.UnderstoryCount > 0);
        var understoryByPatch = new Dictionary<string, int>(StringComparer.Ordinal);
        var treesByPatch = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (TreeInstance tree in with.Trees)
        {
            Assert.Contains(with.Patches, p => p.Id == tree.PatchId);
            if (tree.IsUnderstory)
            {
                understoryByPatch[tree.PatchId] = understoryByPatch.TryGetValue(tree.PatchId, out int c) ? c + 1 : 1;
            }
            else
            {
                treesByPatch[tree.PatchId] = treesByPatch.TryGetValue(tree.PatchId, out int c) ? c + 1 : 1;
            }
        }

        foreach (FloraPatch patch in with.Patches)
        {
            int expectedUnderstory = understoryByPatch.TryGetValue(patch.Id, out int u) ? u : 0;
            int expectedTrees = treesByPatch.TryGetValue(patch.Id, out int t) ? t : 0;
            Assert.Equal(expectedUnderstory, patch.UnderstoryCount);
            Assert.Equal(expectedTrees, patch.TreeCount);
        }
    }

    [Fact]
    public void Options_ScaleClampAndLimits_AreRespected()
    {
        FloraRegion zero = FloraGenerator.Generate(1, 2, PlanetType.Jungle, options: new FloraGenerationOptions { DensityScale = 0.0 });
        Assert.Equal(0, zero.TreeCount);
        Assert.Empty(zero.Patches);
        Assert.False(zero.IsVegetated);

        FloraRegion limited = FloraGenerator.Generate(1, 2, PlanetType.Jungle, options: new FloraGenerationOptions { MaxTreesPerRegion = 3 });
        Assert.InRange(limited.TreeCount, 1, 3);

        FloraRegion doubleScale = FloraGenerator.Generate(1, 2, PlanetType.Jungle, options: new FloraGenerationOptions { DensityScale = 2.0 });
        Assert.InRange(doubleScale.Density01, 0.0, 1.0);
        Assert.True(doubleScale.TreeCount <= new FloraGenerationOptions().MaxTreesPerRegion);

        FloraGenerationOptions clamped = new FloraGenerationOptions
        {
            HalfExtentMeters = double.NaN,
            MaxTreesPerRegion = -5,
            MaxGrovePatches = 999,
            DensityScale = double.PositiveInfinity,
        }.Clamped();
        Assert.Equal(96.0, clamped.HalfExtentMeters);
        Assert.Equal(0, clamped.MaxTreesPerRegion);
        Assert.Equal(24, clamped.MaxGrovePatches);
        Assert.Equal(1.0, clamped.DensityScale);

        Assert.Throws<ArgumentOutOfRangeException>(() => FloraGenerator.Generate(1, 2, (PlanetType)999));
        Assert.Throws<ArgumentOutOfRangeException>(() => FloraGenerator.Generate(1, 2, PlanetType.Jungle, (AtmosphereBiome)999));
        Assert.Throws<ArgumentOutOfRangeException>(() => FloraGenerator.EvaluateClimate(1, 2, (PlanetType)999));
        Assert.Throws<ArgumentOutOfRangeException>(() => FloraGenerator.EvaluateClimate(1, 2, PlanetType.Jungle, (AtmosphereBiome)(-3)));
    }

    [Fact]
    public void Region_Helpers_CountSpeciesHeightsAndRadiusSearch()
    {
        FloraRegion region = FloraGenerator.Generate(61, 71, PlanetType.Jungle);
        int sum = 0;
        foreach (FloraKind kind in Enum.GetValues<FloraKind>())
        {
            sum += region.CountByKind(kind);
        }

        Assert.Equal(region.Trees.Count, sum);
        Assert.True(region.SpeciesCount > 0);
        double max = 0.0;
        foreach (TreeInstance tree in region.Trees)
        {
            if (!tree.IsUnderstory && tree.HeightMeters > max)
            {
                max = tree.HeightMeters;
            }
        }

        Assert.Equal(max, region.MaxHeightMeters, 6);
        IReadOnlyList<TreeInstance> within = region.TreesWithin(0.0, 0.0, 25.0);
        Assert.True(within.Count <= region.Trees.Count);
        foreach (TreeInstance tree in within)
        {
            Assert.True(Math.Sqrt((tree.X * tree.X) + (tree.Z * tree.Z)) <= 25.0 + 1e-9);
        }

        Assert.Empty(region.TreesWithin(0.0, 0.0, -1.0));
        Assert.Empty(region.TreesWithin(double.NaN, 0.0, 10.0));
        var empty = new FloraRegion();
        Assert.False(empty.IsVegetated);
        Assert.Equal(0, empty.MaxHeightMeters);
        Assert.Equal(0, empty.TreeCount);
    }

    private static string Fingerprint(FloraRegion region)
    {
        var parts = new List<string> { region.TreeCount.ToString(), region.UnderstoryCount.ToString(), region.Season.ToString() };
        for (int i = 0; i < region.Trees.Count; i++)
        {
            TreeInstance tree = region.Trees[i];
            parts.Add($"{tree.SpeciesId}:{tree.X:0.###}:{tree.Z:0.###}:{tree.HeightMeters:0.##}:{tree.PatchId}");
        }

        return string.Join("|", parts);
    }

    private static double MinDistanceToPolyline(double x, double z, IReadOnlyList<FloraPoint> path)
    {
        double best = double.MaxValue;
        for (int i = 1; i < path.Count; i++)
        {
            FloraPoint a = path[i - 1];
            FloraPoint b = path[i];
            double dx = b.X - a.X;
            double dz = b.Z - a.Z;
            double lengthSq = (dx * dx) + (dz * dz);
            double t = lengthSq <= 1e-12 ? 0.0 : Math.Clamp((((x - a.X) * dx) + ((z - a.Z) * dz)) / lengthSq, 0.0, 1.0);
            double px = a.X + (dx * t);
            double pz = a.Z + (dz * t);
            double rx = x - px;
            double rz = z - pz;
            best = Math.Min(best, Math.Sqrt((rx * rx) + (rz * rz)));
        }

        return best == double.MaxValue ? 0.0 : best;
    }
}
