using System;
using System.Collections.Generic;
using DarkSpace.Core.Atmosphere;
using DarkSpace.Core.Data;
using DarkSpace.Core.GalacticWonders;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты категорий планет, флагов, атмосфер и маппинга на существующие типы.</summary>
public sealed class GalacticWonderPlanetTests
{
    [Fact]
    public void Catalog_Has21UniqueClasses()
    {
        Assert.Equal(21, PlanetClassCatalog.Count);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (PlanetClassDefinition definition in PlanetClassCatalog.All)
        {
            Assert.True(ids.Add(definition.Id));
            Assert.InRange(definition.Habitability, 0, 100);
            Assert.InRange(definition.EcosystemLevel, 0, 3);
            Assert.InRange(definition.LootTier, 0, 3);
            Assert.True(definition.MaxTemperatureC >= definition.MinTemperatureC);
        }
    }

    [Fact]
    public void T0Subtypes_AreAllPresent()
    {
        Assert.Equal(8, PlanetClassCatalog.ForTier(PlanetTier.T0).Count);
        foreach (PlanetClassSubtype subtype in new[]
        {
            PlanetClassSubtype.Ice,
            PlanetClassSubtype.Lava,
            PlanetClassSubtype.Rocky,
            PlanetClassSubtype.Water,
            PlanetClassSubtype.Plutonian,
            PlanetClassSubtype.Arid,
            PlanetClassSubtype.Boiling,
            PlanetClassSubtype.Melting,
        })
        {
            Assert.NotNull(PlanetClassCatalog.FindBySubtype(subtype));
        }
    }

    [Fact]
    public void HabitableTiers_ArePresent()
    {
        Assert.Single(PlanetClassCatalog.ForTier(PlanetTier.T1));
        Assert.Single(PlanetClassCatalog.ForTier(PlanetTier.T2));
        Assert.Single(PlanetClassCatalog.ForTier(PlanetTier.T3));
        Assert.Equal(PlanetClassSubtype.Microbial, PlanetClassCatalog.ForTier(PlanetTier.T1)[0].Subtype);
        Assert.Equal(PlanetClassSubtype.Biosphere, PlanetClassCatalog.ForTier(PlanetTier.T2)[0].Subtype);
        Assert.Equal(PlanetClassSubtype.Civilized, PlanetClassCatalog.ForTier(PlanetTier.T3)[0].Subtype);
    }

    [Fact]
    public void SpecialSubtypes_AreAllPresent()
    {
        Assert.Equal(10, PlanetClassCatalog.ForTier(PlanetTier.Special).Count);
        foreach (PlanetClassSubtype subtype in new[]
        {
            PlanetClassSubtype.Homeworld,
            PlanetClassSubtype.Cube,
            PlanetClassSubtype.FairyTale,
            PlanetClassSubtype.Spiceless,
            PlanetClassSubtype.SaveGameEcho,
            PlanetClassSubtype.Moon,
            PlanetClassSubtype.GasGiant,
            PlanetClassSubtype.Adventure,
            PlanetClassSubtype.Earth,
            PlanetClassSubtype.NoStageSign,
        })
        {
            Assert.NotNull(PlanetClassCatalog.FindBySubtype(subtype));
        }
    }

    [Fact]
    public void FairyKindsAndGasGiantPalettes_HaveExpectedCounts()
    {
        Assert.Equal(10, Enum.GetValues<FairyTaleKind>().Length);
        Assert.Equal(4, Enum.GetValues<GasGiantPalette>().Length);
    }

    [Fact]
    public void Catalog_GetTryGetAndUnknown()
    {
        Assert.Equal(PlanetTier.T0, PlanetClassCatalog.Get(PlanetClassCatalog.IceId).Tier);
        Assert.True(PlanetClassCatalog.TryGet(PlanetClassCatalog.EarthId, out PlanetClassDefinition? earth));
        Assert.NotNull(earth);
        Assert.Null(PlanetClassCatalog.Find("missing"));
        Assert.False(PlanetClassCatalog.TryGet("missing", out _));
        Assert.Throws<KeyNotFoundException>(() => PlanetClassCatalog.Get("missing"));
        Assert.NotNull(PlanetClassCatalog.ForBiome(PlanetType.GasGiant));
    }

    [Fact]
    public void Generate_IsDeterministic()
    {
        PlanetClass first = PlanetClassGenerator.Generate(GalacticWonderTestKit.DefaultWorldSeed, 1, 2, 3);
        PlanetClass second = PlanetClassGenerator.Generate(GalacticWonderTestKit.DefaultWorldSeed, 1, 2, 3);
        Assert.Equal(GalacticWonderTestKit.FormatPlanet(first), GalacticWonderTestKit.FormatPlanet(second));
    }

    [Fact]
    public void Generate_ProducesValidClassesAndAllTiersAreReachable()
    {
        var tiers = new HashSet<PlanetTier>();
        for (int body = 0; body < 3000; body++)
        {
            PlanetClass planet = PlanetClassGenerator.Generate(GalacticWonderTestKit.DefaultWorldSeed, 0, body / 12, body % 12);
            Assert.True(PlanetClassCatalog.TryGet(planet.DefinitionId, out PlanetClassDefinition? definition));
            Assert.NotNull(definition);
            Assert.Equal(definition!.Tier, planet.Tier);
            Assert.Equal(definition.Subtype, planet.Subtype);
            Assert.Equal(definition.Biome, planet.Biome);
            Assert.InRange(planet.Habitability, 0, 100);
            Assert.InRange(planet.TemperatureC, definition.MinTemperatureC, definition.MaxTemperatureC);
            tiers.Add(planet.Tier);
        }

        Assert.Contains(PlanetTier.T0, tiers);
        Assert.Contains(PlanetTier.T1, tiers);
        Assert.Contains(PlanetTier.T2, tiers);
        Assert.Contains(PlanetTier.T3, tiers);
        Assert.Contains(PlanetTier.Special, tiers);
    }

    [Fact]
    public void T0_Ice_CanTerraform_ThenColonize()
    {
        PlanetClass ice = PlanetClassGenerator.Create(PlanetClassCatalog.IceId, 1UL);
        Assert.False(ice.CanColonizeNow);
        Assert.True(ice.CanTerraformNow);
        PlanetClass terraformed = ice.Terraform();
        Assert.True(terraformed.Terraformed);
        Assert.True(terraformed.CanColonizeNow);
        Assert.True(terraformed.IsLandable);
    }

    [Fact]
    public void LavaAndMelting_CannotBeTerraformed()
    {
        PlanetClass lava = PlanetClassGenerator.Create(PlanetClassCatalog.LavaId, 2UL);
        Assert.False(lava.CanTerraformNow);
        Assert.Throws<InvalidOperationException>(() => lava.Terraform());
        PlanetClass melting = PlanetClassGenerator.Create(PlanetClassCatalog.MeltingId, 2UL);
        Assert.False(melting.CanTerraformNow);
        Assert.Throws<InvalidOperationException>(() => melting.Terraform());
    }

    [Fact]
    public void HabitableTiers_AreColonizable_AndNotTerraformable()
    {
        foreach (string id in new[] { PlanetClassCatalog.MicrobialId, PlanetClassCatalog.BiosphereId, PlanetClassCatalog.CivilizedId })
        {
            PlanetClass planet = PlanetClassGenerator.Create(id, 55UL);
            Assert.True(planet.CanColonizeNow);
            Assert.False(planet.CanTerraformNow);
            Assert.True(planet.IsLandable);
            Assert.True(planet.HasSpice);
        }
    }

    [Fact]
    public void GasGiant_IsNotLandableAndNotColonizable()
    {
        PlanetClass giant = PlanetClassGenerator.Create(PlanetClassCatalog.GasGiantId, 3UL);
        Assert.True(giant.IsGasGiant);
        Assert.False(giant.IsLandable);
        Assert.False(giant.CanColonizeNow);
        Assert.False(giant.CanTerraformNow);
        Assert.NotNull(giant.GiantPalette);
        Assert.Equal(PlanetAtmosphereKind.Dense, giant.AtmosphereKind);
        Assert.True(giant.PressureKPa > 50_000.0);
        Assert.Equal(0.0, giant.SurfaceAreaFactor);
    }

    [Fact]
    public void Moon_RequiresHost_AndDiesWithIt()
    {
        PlanetClass moon = PlanetClassGenerator.Create(PlanetClassCatalog.MoonId, 4UL, bodyIndex: 3);
        Assert.True(moon.IsMoon);
        Assert.True(moon.DiesWithHost);
        Assert.Equal(2, moon.HostBodyIndex);
        Assert.True(moon.IsLandable);
        Assert.False(moon.HasSpice);
        Assert.InRange(moon.SurfaceAreaFactor, 0.0, 0.1);
    }

    [Fact]
    public void FairyTale_HasOneOfTenKinds()
    {
        PlanetClass fairy = PlanetClassGenerator.Create(PlanetClassCatalog.FairyTaleId, 5UL);
        Assert.True(fairy.IsFairyTale);
        Assert.NotNull(fairy.FairyKind);
        Assert.InRange((int)fairy.FairyKind!.Value, 0, 9);
    }

    [Fact]
    public void Homeworld_HasFreeServicesAndNoToolDiscounts()
    {
        PlanetClass home = PlanetClassGenerator.Create(PlanetClassCatalog.HomeworldId, 6UL);
        Assert.True(home.IsHomeworld);
        Assert.True(home.ProvidesFreeRepair);
        Assert.True(home.ProvidesFreeRecharge);
        Assert.True(home.ToolsNoDiscount);
        Assert.True(home.HasStageSign);
    }

    [Fact]
    public void Earth_IsProtectedFromTerraforming()
    {
        PlanetClass earth = PlanetClassGenerator.Create(PlanetClassCatalog.EarthId, 7UL);
        Assert.True(earth.IsEarth);
        Assert.False(earth.CanTerraformNow);
        Assert.Throws<InvalidOperationException>(() => earth.Terraform());
        Assert.True(earth.ProvidesFreeRepair);
    }

    [Fact]
    public void Spiceless_HasNoSpice_AndNoStageSignHasNoSign()
    {
        PlanetClass spiceless = PlanetClassGenerator.Create(PlanetClassCatalog.SpicelessId, 8UL);
        Assert.True(spiceless.IsSpiceless);
        Assert.False(spiceless.HasSpice);
        PlanetClass noStage = PlanetClassGenerator.Create(PlanetClassCatalog.NoStageSignId, 8UL);
        Assert.False(noStage.HasStageSign);
    }

    [Fact]
    public void CubeSaveGameAndAdventure_FlagsWork()
    {
        PlanetClass cube = PlanetClassGenerator.Create(PlanetClassCatalog.CubeId, 9UL);
        Assert.True(cube.IsCube);
        PlanetClass save = PlanetClassGenerator.Create(PlanetClassCatalog.SaveGameEchoId, 9UL);
        Assert.True(save.IsSaveGameEcho);
        Assert.False(save.HasStageSign);
        PlanetClass adventure = PlanetClassGenerator.Create(PlanetClassCatalog.AdventureId, 9UL);
        Assert.True(adventure.IsAdventure);
        Assert.Equal(PlanetTier.Special, adventure.Tier);
    }

    [Fact]
    public void Atmosphere_BreathableHasOxygen_AndIsBreathable()
    {
        (AtmosphereComposition composition, double pressure) = PlanetClassGenerator.BuildAtmosphere(PlanetAtmosphereKind.Breathable, 10UL);
        Assert.Equal(1.0, composition.TotalMoleFraction, 10);
        Assert.True(composition.Count >= 3);
        Assert.Equal(AtmosphereSpecies.N2, composition.MajorSpecies);
        double oxygen = 0.0;
        foreach (AtmosphereGasShare share in composition.Shares)
        {
            if (share.Species == AtmosphereSpecies.O2)
            {
                oxygen = share.MoleFraction;
            }
        }

        Assert.True(oxygen > 0.2);
        Assert.True(PlanetClassGenerator.IsBreathable(PlanetAtmosphereKind.Breathable, pressure));
        Assert.False(PlanetClassGenerator.IsBreathable(PlanetAtmosphereKind.Breathable, 10.0));
        Assert.False(PlanetClassGenerator.IsBreathable(PlanetAtmosphereKind.Toxic, 101.3));
    }

    [Fact]
    public void Atmosphere_NoneIsEmpty_AndAllKindsNormalize()
    {
        (AtmosphereComposition none, double nonePressure) = PlanetClassGenerator.BuildAtmosphere(PlanetAtmosphereKind.None, 11UL);
        Assert.True(none.IsEmpty);
        Assert.Equal(0.0, nonePressure);

        foreach (PlanetAtmosphereKind kind in new[]
        {
            PlanetAtmosphereKind.Thin,
            PlanetAtmosphereKind.Breathable,
            PlanetAtmosphereKind.Toxic,
            PlanetAtmosphereKind.Dense,
            PlanetAtmosphereKind.Steam,
        })
        {
            (AtmosphereComposition composition, double pressure) = PlanetClassGenerator.BuildAtmosphere(kind, 11UL);
            Assert.Equal(1.0, composition.TotalMoleFraction, 10);
            Assert.True(pressure > 0.0);
            Assert.NotNull(composition.MajorSpecies);
        }
    }

    [Fact]
    public void Atmosphere_ToxicAndDenseHaveExpectedMajorSpecies()
    {
        (AtmosphereComposition toxic, _) = PlanetClassGenerator.BuildAtmosphere(PlanetAtmosphereKind.Toxic, 12UL);
        Assert.Equal(AtmosphereSpecies.CO2, toxic.MajorSpecies);
        (AtmosphereComposition dense, _) = PlanetClassGenerator.BuildAtmosphere(PlanetAtmosphereKind.Dense, 12UL);
        Assert.Equal(AtmosphereSpecies.H2, dense.MajorSpecies);
    }

    [Fact]
    public void Classify_MapsExistingPlanets_WithoutChangingData()
    {
        PlanetClass gas = PlanetClassGenerator.Classify(GalacticWonderTestKit.Planet(PlanetType.GasGiant), 1UL);
        Assert.True(gas.IsGasGiant);
        Assert.False(gas.IsLandable);

        PlanetClass ice = PlanetClassGenerator.Classify(GalacticWonderTestKit.Planet(PlanetType.Ice), 1UL);
        Assert.Equal(PlanetClassSubtype.Ice, ice.Subtype);
        Assert.Equal(PlanetType.Ice, ice.Biome);

        PlanetClass exotic = PlanetClassGenerator.Classify(GalacticWonderTestKit.Planet(PlanetType.Exotic), 1UL);
        Assert.True(exotic.IsCube);

        PlanetClass melting = PlanetClassGenerator.Classify(GalacticWonderTestKit.Planet(PlanetType.Volcanic, temperature: 700.0), 1UL);
        Assert.Equal(PlanetClassSubtype.Melting, melting.Subtype);

        PlanetClass biosphere = PlanetClassGenerator.Classify(
            GalacticWonderTestKit.Planet(PlanetType.Oceanic, hasLife: true),
            1UL);
        Assert.Equal(PlanetTier.T2, biosphere.Tier);

        PlanetClass civilized = PlanetClassGenerator.Classify(
            GalacticWonderTestKit.Planet(PlanetType.Jungle, hasLife: true, hasFlora: true, aggressive: true),
            1UL);
        Assert.Equal(PlanetTier.T3, civilized.Tier);
    }

    [Fact]
    public void FindAdventureReplacement_ReturnsNearestUnexploredT0()
    {
        var planets = new List<PlanetClass>
        {
            PlanetClassGenerator.Create(PlanetClassCatalog.IceId, 1UL).WithDiscovered(),
            PlanetClassGenerator.Create(PlanetClassCatalog.RockyId, 2UL),
            PlanetClassGenerator.Create(PlanetClassCatalog.AdventureId, 3UL),
            PlanetClassGenerator.Create(PlanetClassCatalog.AridId, 4UL),
        };
        Assert.Equal(1, PlanetClassGenerator.FindAdventureReplacement(planets, 2));
        Assert.Equal(-1, PlanetClassGenerator.FindAdventureReplacement(planets, -1));
        Assert.Equal(-1, PlanetClassGenerator.FindAdventureReplacement(planets, 99));
    }
}