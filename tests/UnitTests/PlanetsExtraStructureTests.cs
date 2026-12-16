using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Generation;
using DarkSpace.Core.Inventory;
using DarkSpace.Core.PlanetsExtra;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Planets;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты каталога структур/руин, генератора участка и совместимости с рельефом.</summary>
public sealed class PlanetsExtraStructureTests
{
    [Fact]
    public void Catalog_Structures_HaveUniqueIdsAndValidData()
    {
        IReadOnlyList<StructureDefinition> structures = StructureCatalog.Structures;
        Assert.True(structures.Count >= 12);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (StructureDefinition definition in structures)
        {
            Assert.True(ids.Add(definition.Id), $"Дублирующийся id структуры: {definition.Id}.");
            Assert.False(string.IsNullOrWhiteSpace(definition.DisplayName));
            Assert.NotEmpty(definition.CompatibleBiomes);
            Assert.NotEmpty(definition.Conditions);
            Assert.NotEmpty(definition.NamePatterns);
            Assert.NotEmpty(definition.Descriptions);
            Assert.NotEmpty(definition.Stories);
            Assert.True(definition.Weight > 0);
            Assert.True(definition.MinFootprintMeters > 0.0);
            Assert.True(definition.MaxFootprintMeters >= definition.MinFootprintMeters);
            Assert.True(definition.MaxHeightMeters >= definition.MinHeightMeters);
            Assert.InRange(definition.MinResearchValue, 0, 100);
            Assert.InRange(definition.MaxResearchValue, definition.MinResearchValue, 100);
            Assert.NotEqual(StructureLootKind.None, definition.LootKind);
            Assert.Same(definition, StructureCatalog.Find(definition.Id));
            foreach (PlanetType biome in definition.CompatibleBiomes)
            {
                Assert.True(EnvironmentTable.IsLandable(biome), $"{definition.Id} привязана к несажаемому биому {biome}.");
                Assert.True(StructureCatalog.SupportsBiome(definition, biome));
            }
        }

        Assert.Null(StructureCatalog.Find("nope"));
        Assert.Null(StructureCatalog.Find(null));
    }

    [Fact]
    public void Catalog_BiomeSpecificKinds_AreBoundToTheirBiomes()
    {
        StructureDefinition frozen = StructureCatalog.Find("frozen_ruin")!;
        Assert.Equal(StructureKind.FrozenRuin, frozen.Kind);
        Assert.Equal([PlanetType.Ice], frozen.CompatibleBiomes);

        StructureDefinition burnt = StructureCatalog.Find("burnt_ruin")!;
        Assert.Equal(StructureKind.BurntRuin, burnt.Kind);
        Assert.Equal([PlanetType.Volcanic], burnt.CompatibleBiomes);

        StructureDefinition overgrown = StructureCatalog.Find("overgrown_ruin")!;
        Assert.Equal(StructureKind.OvergrownRuin, overgrown.Kind);
        Assert.Contains(PlanetType.Oceanic, overgrown.CompatibleBiomes);
        Assert.Contains(PlanetType.Jungle, overgrown.CompatibleBiomes);
        Assert.DoesNotContain(PlanetType.Ice, overgrown.CompatibleBiomes);
        Assert.DoesNotContain(PlanetType.Volcanic, overgrown.CompatibleBiomes);

        var kinds = new HashSet<StructureKind>();
        foreach (StructureDefinition definition in StructureCatalog.Structures)
        {
            kinds.Add(definition.Kind);
        }

        Assert.Contains(StructureKind.Mine, kinds);
        Assert.Contains(StructureKind.Crater, kinds);
        Assert.Contains(StructureKind.Wreckage, kinds);
        Assert.Contains(StructureKind.Beacon, kinds);
        Assert.Contains(StructureKind.Temple, kinds);
        Assert.Contains(StructureKind.Laboratory, kinds);
        Assert.Contains(StructureKind.Outpost, kinds);
        Assert.Contains(StructureKind.AbandonedBuilding, kinds);
        Assert.Equal(Enum.GetValues<StructureKind>().Length, kinds.Count);
    }

    [Fact]
    public void Catalog_LootTexts_ExistForEveryLootKind()
    {
        foreach (StructureLootKind kind in Enum.GetValues<StructureLootKind>())
        {
            IReadOnlyList<string> texts = StructureCatalog.GetLootTexts(kind);
            Assert.NotEmpty(texts);
            foreach (string text in texts)
            {
                Assert.Contains("{0}", text);
            }
        }
    }

    [Fact]
    public void Generator_SameSeedTwice_IsIdentical()
    {
        for (int body = 0; body < 8; body++)
        {
            IReadOnlyList<StructureInstance> first = StructureGenerator.GenerateForBody(
                PlanetsExtraTestKit.DefaultWorldSeed,
                0,
                2,
                body,
                PlanetType.Rocky,
                PlanetsExtraTestKit.ForcedConfig());
            IReadOnlyList<StructureInstance> second = StructureGenerator.GenerateForBody(
                PlanetsExtraTestKit.DefaultWorldSeed,
                0,
                2,
                body,
                PlanetType.Rocky,
                PlanetsExtraTestKit.ForcedConfig());
            Assert.Equal(
                PlanetsExtraTestKit.FormatStructures(first),
                PlanetsExtraTestKit.FormatStructures(second));
            Assert.NotEmpty(first);
        }
    }

    [Fact]
    public void Generator_DifferentSeedOrBody_Differs()
    {
        PlanetsExtraConfig config = PlanetsExtraTestKit.ForcedConfig();
        string baseline = PlanetsExtraTestKit.FormatStructure(Only(
            StructureGenerator.GenerateForBody(PlanetsExtraTestKit.DefaultWorldSeed, 0, 2, 1, PlanetType.Rocky, config)));
        string otherSeed = PlanetsExtraTestKit.FormatStructure(Only(
            StructureGenerator.GenerateForBody(0xBADF00DUL, 0, 2, 1, PlanetType.Rocky, config)));
        string otherBody = PlanetsExtraTestKit.FormatStructure(Only(
            StructureGenerator.GenerateForBody(PlanetsExtraTestKit.DefaultWorldSeed, 0, 2, 2, PlanetType.Rocky, config)));
        Assert.NotEqual(baseline, otherSeed);
        Assert.NotEqual(baseline, otherBody);
    }

    [Fact]
    public void Generator_GasGiant_HasNoStructures()
    {
        PlanetsExtraConfig config = PlanetsExtraTestKit.ForcedConfig();
        for (int body = 0; body < 10; body++)
        {
            Assert.Empty(StructureGenerator.GenerateForBody(
                PlanetsExtraTestKit.DefaultWorldSeed,
                0,
                0,
                body,
                PlanetType.GasGiant,
                config));
        }

        // Высокий шанс, но нулевые лимиты/шансы — тоже пусто.
        Assert.Empty(StructureGenerator.GenerateForBody(
            PlanetsExtraTestKit.DefaultWorldSeed,
            0,
            0,
            0,
            PlanetType.Rocky,
            new PlanetsExtraConfig { StructureChanceBasisPoints = 0 }));
        Assert.Empty(StructureGenerator.GenerateForBody(
            PlanetsExtraTestKit.DefaultWorldSeed,
            0,
            0,
            0,
            PlanetType.Rocky,
            new PlanetsExtraConfig { MaxStructuresPerBody = 0 }));
    }

    [Fact]
    public void Generator_BiomeCompatibility_IsAlwaysRespected()
    {
        PlanetsExtraConfig config = PlanetsExtraTestKit.ForcedConfig();
        foreach (PlanetType biome in Enum.GetValues<PlanetType>())
        {
            for (int body = 0; body < 6; body++)
            {
                IReadOnlyList<StructureInstance> items = StructureGenerator.GenerateForBody(
                    PlanetsExtraTestKit.DefaultWorldSeed,
                    0,
                    1,
                    body,
                    biome,
                    config);
                if (!EnvironmentTable.IsLandable(biome))
                {
                    Assert.Empty(items);
                }

                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (StructureInstance item in items)
                {
                    StructureDefinition definition = StructureCatalog.Find(item.TypeId)!;
                    Assert.True(StructureCatalog.SupportsBiome(definition, biome), $"{item.TypeId} не поддерживает {biome}.");
                    Assert.Equal(biome, item.Biome);
                    Assert.Equal(definition.Kind, item.Kind);
                    Assert.True(seen.Add(item.TypeId), "Тип структуры повторяется на одном теле.");
                    Assert.InRange(item.SiteIndex, 0, config.MaxStructuresPerBody - 1);
                }

                Assert.True(items.Count <= config.MaxStructuresPerBody);
            }
        }
    }

    [Fact]
    public void Generator_ProducesBiomeSpecificRuinTypes()
    {
        var ice = CollectTypes(PlanetType.Ice, 120);
        Assert.Contains("frozen_ruin", ice);

        var volcanic = CollectTypes(PlanetType.Volcanic, 120);
        Assert.Contains("burnt_ruin", volcanic);
        Assert.DoesNotContain("frozen_ruin", volcanic);

        var oceanic = CollectTypes(PlanetType.Oceanic, 120);
        Assert.Contains("overgrown_ruin", oceanic);

        var jungle = CollectTypes(PlanetType.Jungle, 120);
        Assert.Contains("overgrown_ruin", jungle);
        Assert.DoesNotContain("burnt_ruin", jungle);
        Assert.DoesNotContain("frozen_ruin", jungle);
    }

    [Fact]
    public void Generator_CoordinatesAndDirection_AreOnLandingGrid()
    {
        PlanetsExtraConfig config = PlanetsExtraTestKit.ForcedConfig();
        for (int body = 0; body < 24; body++)
        {
            IReadOnlyList<StructureInstance> items = StructureGenerator.GenerateForBody(
                PlanetsExtraTestKit.DefaultWorldSeed,
                0,
                3,
                body,
                PlanetType.Desert,
                config);
            foreach (StructureInstance item in items)
            {
                Assert.InRange(item.LatitudeDeg, -90.0, 90.0);
                Assert.InRange(item.LongitudeDeg, -180.0, 180.0);
                Assert.Equal(0.0, item.LatitudeDeg / StructureGenerator.GridStepDeg - Math.Round(item.LatitudeDeg / StructureGenerator.GridStepDeg), 9);
                Assert.Equal(0.0, item.LongitudeDeg / StructureGenerator.GridStepDeg - Math.Round(item.LongitudeDeg / StructureGenerator.GridStepDeg), 9);
                Assert.Equal(1.0, item.Direction.Length, 9);
                Vector3D fromGrid = StructureGenerator.DirectionFrom(item.LatitudeDeg, item.LongitudeDeg);
                Assert.Equal(fromGrid.X, item.Direction.X, 9);
                Assert.Equal(fromGrid.Y, item.Direction.Y, 9);
                Assert.Equal(fromGrid.Z, item.Direction.Z, 9);
            }
        }
    }

    [Fact]
    public void Generator_RangesLootAndResearch_MatchCatalog()
    {
        PlanetsExtraConfig config = PlanetsExtraTestKit.ForcedConfig();
        foreach (PlanetType biome in new[] { PlanetType.Rocky, PlanetType.Ice, PlanetType.Volcanic, PlanetType.Exotic, PlanetType.Oceanic })
        {
            for (int body = 0; body < 10; body++)
            {
                IReadOnlyList<StructureInstance> items = StructureGenerator.GenerateForBody(
                    PlanetsExtraTestKit.DefaultWorldSeed,
                    0,
                    4,
                    body,
                    biome,
                    config);
                foreach (StructureInstance item in items)
                {
                    StructureDefinition definition = StructureCatalog.Find(item.TypeId)!;
                    Assert.Contains(item.Condition, definition.Conditions);
                    Assert.Equal(definition.Hazards, item.Hazards);
                    Assert.Equal(definition.LootKind, item.LootKind);
                    Assert.InRange(item.RadiusMeters, definition.MinFootprintMeters, definition.MaxFootprintMeters);
                    Assert.InRange(item.HeightMeters, definition.MinHeightMeters, definition.MaxHeightMeters);
                    Assert.InRange(item.ResearchValue, definition.MinResearchValue, definition.MaxResearchValue);
                    Assert.InRange(item.ResearchValue, 0, 100);
                    Assert.True(item.LootQuantity > 0);
                    Assert.True(item.HasLoot);
                    Assert.False(item.Discovered);
                    Assert.False(item.Looted);
                    Assert.False(string.IsNullOrWhiteSpace(item.Name));
                    Assert.False(string.IsNullOrWhiteSpace(item.Description));
                    Assert.False(string.IsNullOrWhiteSpace(item.Story));
                    Assert.False(string.IsNullOrWhiteSpace(item.LootText));
                    Assert.DoesNotContain("{0}", item.LootText);
                    Assert.True(item.Seed != 0UL);
                }
            }
        }
    }

    [Fact]
    public void Generator_MineralLoot_UsesBiomeResourceTable()
    {
        PlanetsExtraConfig config = PlanetsExtraTestKit.ForcedConfig();
        int checkedMinerals = 0;
        for (int body = 0; body < 30; body++)
        {
            IReadOnlyList<StructureInstance> items = StructureGenerator.GenerateForBody(
                PlanetsExtraTestKit.DefaultWorldSeed,
                0,
                5,
                body,
                PlanetType.Volcanic,
                config);
            foreach (StructureInstance item in items)
            {
                if (item.LootKind != StructureLootKind.Minerals)
                {
                    continue;
                }

                IReadOnlyList<int> biomeIds = BiomeResourceTable.GetResourceIds(PlanetType.Volcanic);
                Assert.Contains(item.LootItemId, biomeIds);
                checkedMinerals++;
            }
        }

        Assert.True(checkedMinerals > 0, "Не нашлось минеральных структур для проверки.");
    }

    [Fact]
    public void Generator_AllLootItems_AreKnownToItemCatalogOrZero()
    {
        PlanetsExtraConfig config = PlanetsExtraTestKit.ForcedConfig();
        for (int body = 0; body < 20; body++)
        {
            foreach (StructureInstance item in StructureGenerator.GenerateForBody(
                PlanetsExtraTestKit.DefaultWorldSeed,
                0,
                6,
                body,
                PlanetType.Rocky,
                config))
            {
                if (item.LootItemId != 0)
                {
                    Assert.True(ItemDefs.TryGet(item.LootItemId, out _), $"Неизвестный предмет лута: {item.LootItemId}.");
                }
            }
        }
    }

    [Fact]
    public void Structure_SurfaceHelpers_MatchPlanetTerrain()
    {
        GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(PlanetsExtraTestKit.DefaultWorldSeed, 0);
        StarSystemData system = StarSystemGenerator.GenerateSystem(galaxy, 0);
        PlanetData planet = PlanetGenerator.GeneratePlanet(system, 0);
        var structure = new StructureInstance
        {
            Id = 7,
            Seed = 7,
            TypeId = "beacon_placeholder",
            Kind = StructureKind.Beacon,
            Biome = PlanetType.Rocky,
            LatitudeDeg = 12.5,
            LongitudeDeg = -40.0,
            Direction = StructureGenerator.DirectionFrom(12.5, -40.0),
            RadiusMeters = 10.0,
            HeightMeters = 10.0,
        };
        double elevationKm = structure.SurfaceElevationKm(planet);
        Assert.Equal(PlanetTerrain.ElevationKm(planet, structure.Direction), elevationKm, 12);
        Assert.InRange(elevationKm, 0.0, PlanetTerrain.MaxElevationKm);

        double radiusAu = ScaleModelV2.PlanetRadiusAu(planet.Type);
        Vector3D surfaceAu = structure.SurfacePositionAu(planet, radiusAu);
        double expectedRadius = radiusAu + PlanetTerrain.HeightAu(planet, structure.Direction);
        Assert.Equal(expectedRadius, surfaceAu.Length, 12);
        Assert.Equal(structure.Direction.X, surfaceAu.X / surfaceAu.Length, 9);

        Assert.Throws<ArgumentNullException>(() => structure.SurfacePositionAu(null!, radiusAu));
        Assert.Throws<ArgumentOutOfRangeException>(() => structure.SurfacePositionAu(planet, 0.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => structure.SurfacePositionAu(planet, double.NaN));
    }

    [Fact]
    public void Generator_ForPlanet_MatchesForBodyAndSkipsGasGiant()
    {
        PlanetsExtraConfig config = PlanetsExtraTestKit.ForcedConfig();
        GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(PlanetsExtraTestKit.DefaultWorldSeed, 0);
        StarSystemData system = StarSystemGenerator.GenerateSystem(galaxy, 0);

        bool checkedLandable = false;
        bool checkedGasGiant = false;
        for (int body = 0; body < system.PlanetCount; body++)
        {
            PlanetData planet = PlanetGenerator.GeneratePlanet(system, body);
            IReadOnlyList<StructureInstance> viaPlanet = StructureGenerator.GenerateForPlanet(
                PlanetsExtraTestKit.DefaultWorldSeed,
                0,
                0,
                body,
                config);
            IReadOnlyList<StructureInstance> viaBody = StructureGenerator.GenerateForBody(
                PlanetsExtraTestKit.DefaultWorldSeed,
                0,
                0,
                body,
                planet.Type,
                config);
            Assert.Equal(
                PlanetsExtraTestKit.FormatStructures(viaPlanet),
                PlanetsExtraTestKit.FormatStructures(viaBody));
            if (planet.Type == PlanetType.GasGiant)
            {
                Assert.Empty(viaPlanet);
                checkedGasGiant = true;
            }
            else if (EnvironmentTable.IsLandable(planet.Type))
            {
                Assert.NotEmpty(viaPlanet);
                checkedLandable = true;
            }
        }

        Assert.True(checkedLandable, "В системе 0 не нашлось сажаемой планеты.");
        _ = checkedGasGiant; // газовый гигант в системе 0 может отсутствовать — проверен отдельным тестом
    }

    [Fact]
    public void Structure_WithState_UpdatesFlagsOnly()
    {
        StructureInstance item = Only(
            StructureGenerator.GenerateForBody(
                PlanetsExtraTestKit.DefaultWorldSeed,
                0,
                2,
                0,
                PlanetType.Ice,
                PlanetsExtraTestKit.ForcedConfig()));
        StructureInstance updated = item.WithState(true, true);
        Assert.True(updated.Discovered);
        Assert.True(updated.Looted);
        Assert.Equal(item.Id, updated.Id);
        Assert.Equal(item.TypeId, updated.TypeId);
        Assert.Equal(item.LootQuantity, updated.LootQuantity);
    }

    [Fact]
    public void Generator_ValidatesArguments()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => StructureGenerator.GenerateForBody(1UL, -1, 0, 0, PlanetType.Rocky));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => StructureGenerator.GenerateForBody(1UL, 256, 0, 0, PlanetType.Rocky));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => StructureGenerator.GenerateForBody(1UL, 0, -1, 0, PlanetType.Rocky));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => StructureGenerator.GenerateForBody(1UL, 0, 0, -1, PlanetType.Rocky));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => StructureGenerator.GenerateForBody(1UL, 0, 0, 0, PlanetType.Rocky, new PlanetsExtraConfig { StructureChanceBasisPoints = 10001 }));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => StructureGenerator.GenerateForPlanet(PlanetsExtraTestKit.DefaultWorldSeed, 0, 0, 99));
    }

    private static StructureInstance Only(IReadOnlyList<StructureInstance> items)
    {
        Assert.NotEmpty(items);
        return items[0];
    }

    private static HashSet<string> CollectTypes(PlanetType biome, int bodies)
    {
        var types = new HashSet<string>(StringComparer.Ordinal);
        PlanetsExtraConfig config = PlanetsExtraTestKit.ForcedConfig();
        for (int body = 0; body < bodies; body++)
        {
            foreach (StructureInstance item in StructureGenerator.GenerateForBody(
                PlanetsExtraTestKit.DefaultWorldSeed,
                0,
                7,
                body,
                biome,
                config))
            {
                types.Add(item.TypeId);
            }
        }

        return types;
    }
}