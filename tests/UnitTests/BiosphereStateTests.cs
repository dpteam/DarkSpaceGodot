using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Atmosphere;
using DarkSpace.Core.Biosphere;
using DarkSpace.Core.Data;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты BiosphereState: JSON round-trip, строгая валидация битых данных, мягкие клампы, культура.</summary>
public sealed class BiosphereStateTests
{
    [Fact]
    public void State_RoundTrip_PlainAndDunePlanets()
    {
        BiospherePlanet oceanic = BiosphereGenerator.Generate(11, 22, PlanetType.Oceanic);
        BiosphereState state = BiosphereState.FromPlanet(oceanic);
        Assert.Equal(BiosphereState.CurrentSchemaVersion, state.SchemaVersion);
        Assert.Equal(1, state.SchemaVersion);
        Assert.Equal(oceanic.Flora.TreeCount, state.FloraTreeCount);
        Assert.Equal(oceanic.Flora.UnderstoryCount, state.FloraUnderstoryCount);
        Assert.Equal(oceanic.Flora.Patches.Count, state.FloraPatchCount);
        Assert.Equal(state.FloraPatches!.Count, state.FloraPatchCount);
        Assert.False(state.IsHyperEarth);
        Assert.Empty(state.HyperTrees!);
        Assert.Empty(state.HyperFauna!);
        Assert.Empty(state.OasisSites!);
        Assert.False(state.OasisIsDuneWorld);
        Assert.Equal(FloraGenerator.DensityClassFor(state.FloraDensity01), state.FloraDensityClass);

        string json = BiosphereState.ToJson(state);
        Assert.Contains("\"schemaVersion\":1", json);
        Assert.DoesNotContain("\n", json);
        BiosphereState parsed = BiosphereState.FromJson(json);
        Assert.Equal(json, BiosphereState.ToJson(parsed));
        Assert.Equal(state.WorldSeed, parsed.WorldSeed);
        Assert.Equal(state.PlanetSeed, parsed.PlanetSeed);
        Assert.Equal(state.PlanetType, parsed.PlanetType);
        Assert.Equal(state.Biome, parsed.Biome);
        Assert.Equal(state.Season, parsed.Season);
        Assert.Equal(state.FloraDensity01, parsed.FloraDensity01);
        Assert.Equal(state.FloraTreeCount, parsed.FloraTreeCount);
        Assert.Equal(state.RadiusKm, parsed.RadiusKm);
        Assert.Equal(state.GravityG, parsed.GravityG);

        BiospherePlanet dune = FindDunePlanet(includeNatural: true);
        BiosphereState duneState = BiosphereState.FromPlanet(dune);
        Assert.True(duneState.OasisIsDuneWorld);
        Assert.NotEmpty(duneState.OasisSites!);
        Assert.True(duneState.OasisSites!.Count <= BiosphereState.MaxOasisSites);
        string duneJson = BiosphereState.ToJson(duneState);
        BiosphereState duneParsed = BiosphereState.FromJson(duneJson);
        Assert.Equal(duneJson, BiosphereState.ToJson(duneParsed));
        Assert.Equal(duneState.OasisSites!.Count, duneParsed.OasisSites!.Count);
        for (int i = 0; i < duneState.OasisSites.Count; i++)
        {
            OasisSiteSave a = duneState.OasisSites[i];
            OasisSiteSave b = duneParsed.OasisSites[i];
            Assert.Equal(a.Id, b.Id);
            Assert.Equal(a.Kind, b.Kind);
            Assert.Equal(a.Name, b.Name);
            Assert.Equal(a.X, b.X);
            Assert.Equal(a.Z, b.Z);
            Assert.Equal(a.Features, b.Features);
            Assert.Equal(a.WaterSource, b.WaterSource);
            Assert.Equal(a.Events, b.Events);
            Assert.Equal(a.Resources, b.Resources);
            Assert.Equal(a.TradeGoods, b.TradeGoods);
            Assert.Equal(a.ContractIds, b.ContractIds);
            Assert.Equal(a.FloraSpeciesIds, b.FloraSpeciesIds);
            Assert.Equal(a.Seed, b.Seed);
        }
    }

    [Fact]
    public void State_RoundTrip_HyperEarthPlanet()
    {
        PlanetData planet = BiosphereTestKit.Planet(PlanetType.Jungle, 1.9, 8181UL);
        BiospherePlanet generated = BiosphereGenerator.GenerateForPlanet(planet, 77);
        Assert.True(generated.IsHyperEarth);
        BiosphereState state = BiosphereState.FromPlanet(generated);
        Assert.True(state.IsHyperEarth);
        Assert.True(state.IsSuperEarth);
        Assert.NotEmpty(state.HyperTrees!);
        Assert.NotEmpty(state.HyperFauna!);
        Assert.InRange(state.RadiusKm, 6500.0, 16000.0);
        Assert.True(state.MassEarth >= 1.8);
        Assert.True(state.GravityG >= 1.5);
        string json = BiosphereState.ToJson(state);
        BiosphereState parsed = BiosphereState.FromJson(json);
        Assert.Equal(json, BiosphereState.ToJson(parsed));
        Assert.Equal(state.HyperTrees!.Count, parsed.HyperTrees!.Count);
        Assert.Equal(state.HyperFauna!.Count, parsed.HyperFauna!.Count);
        for (int i = 0; i < state.HyperTrees.Count; i++)
        {
            HyperTreeSave a = state.HyperTrees[i];
            HyperTreeSave b = parsed.HyperTrees[i];
            Assert.Equal(a.Id, b.Id);
            Assert.Equal(a.SpeciesId, b.SpeciesId);
            Assert.Equal(a.Name, b.Name);
            Assert.Equal(a.HeightMeters, b.HeightMeters);
            Assert.Equal(a.TierCount, b.TierCount);
            Assert.Equal(a.CavityCount, b.CavityCount);
            Assert.Equal(a.UniqueResources, b.UniqueResources);
            Assert.Equal(a.Seed, b.Seed);
        }

        for (int i = 0; i < state.HyperFauna.Count; i++)
        {
            HyperFaunaSave a = state.HyperFauna[i];
            HyperFaunaSave b = parsed.HyperFauna[i];
            Assert.Equal(a.Id, b.Id);
            Assert.Equal(a.SpeciesId, b.SpeciesId);
            Assert.Equal(a.Role, b.Role);
            Assert.Equal(a.HerdBehavior, b.HerdBehavior);
            Assert.Equal(a.HerdSize, b.HerdSize);
            Assert.Equal(a.Trampling01, b.Trampling01);
            Assert.Equal(a.SettlementThreat01, b.SettlementThreat01);
            Assert.Equal(a.HuntItemId, b.HuntItemId);
            Assert.Equal(a.HuntYield, b.HuntYield);
        }
    }

    [Fact]
    public void State_Clamped_IsIdentityForValidGeneratedStates()
    {
        List<BiosphereState> states = new()
        {
            BiosphereState.FromPlanet(BiosphereGenerator.Generate(5, 6, PlanetType.Oceanic)),
            BiosphereState.FromPlanet(BiosphereGenerator.Generate(7, 8, PlanetType.Jungle)),
            BiosphereState.FromPlanet(BiosphereGenerator.GenerateForPlanet(BiosphereTestKit.Planet(PlanetType.Jungle, 1.9, 9090UL), 13)),
            BiosphereState.FromPlanet(FindDunePlanet(includeNatural: true)),
        };
        foreach (BiosphereState state in states)
        {
            string original = BiosphereState.ToJson(state);
            BiosphereState clamped = state.Clamped();
            string clampedJson = BiosphereState.ToJson(clamped);
            Assert.Equal(original, clampedJson);
            Assert.Equal(clampedJson, BiosphereState.ToJson(clamped.Clamped()));
            Assert.Equal(original, BiosphereState.ToJson(BiosphereState.FromJson(clampedJson)));
        }
    }

    [Fact]
    public void State_Clamped_FixesBrokenFieldsEnumsAndListsIdempotently()
    {
        var broken = new BiosphereState
        {
            SchemaVersion = 999,
            WorldSeed = 1,
            PlanetSeed = 2,
            PlanetType = (PlanetType)999,
            Biome = (AtmosphereBiome)999,
            Season = (FloraSeason)999,
            FloraDensity01 = double.NaN,
            FloraDensityClass = "???",
            FloraPatchCount = 77,
            FloraTreeCount = -10,
            FloraUnderstoryCount = 999999,
            RadiusKm = -5.0,
            MassEarth = double.NaN,
            GravityG = 0.0,
            IsSuperEarth = true,
            IsHyperEarth = true,
            OasisIsDuneWorld = true,
            OasisExtremity01 = -2.0,
            OasisSuitability01 = 5.0,
            FloraPatches = new List<FloraPatchSave>
            {
                null!,
                new() { Id = "", Kind = FloraPatchKind.Grove, RadiusMeters = 10.0 },
                new() { Id = "p1", Kind = (FloraPatchKind)999 },
                new() { Id = "p2", Kind = FloraPatchKind.Grove, CenterX = double.NaN, CenterZ = 999999.0, RadiusMeters = -4.0, TreeCount = -3, UnderstoryCount = 99999, DominantSpeciesId = "unknown-species" },
                new() { Id = "p2", Kind = FloraPatchKind.Island, RadiusMeters = 5.0 },
            },
            OasisSites = new List<OasisSiteSave>
            {
                null!,
                new() { Id = "" },
                new()
                {
                    Id = "s1",
                    Kind = (OasisKind)999,
                    Name = "",
                    X = double.NaN,
                    Z = 700000.0,
                    RadiusMeters = 0.0,
                    WaterSource = (OasisWaterSource)999,
                    HasOpenWater = false,
                    Features = (OasisFeature)(1 << 20),
                    Resources = new List<string> { "", "water", "water", null! },
                    Events = null!,
                    TradeGoods = null!,
                    ContractIds = null!,
                    FloraSpeciesIds = null!,
                    FactionAttraction01 = 5.0,
                    CaravanAttraction01 = -5.0,
                    Danger01 = double.NaN,
                    PopulationEstimate = 999999999,
                    LandingPadRadiusMeters = -10.0,
                    ScannerSignal01 = 2.0,
                    LatitudeDegrees = 500.0,
                    LongitudeDegrees = -900.0,
                },
                new()
                {
                    Id = "s1",
                    Kind = OasisKind.Domed,
                    Name = "Дубль",
                    RadiusMeters = 40.0,
                    WaterSource = OasisWaterSource.Condenser,
                    Features = OasisFeature.Water,
                    Resources = new List<string> { "water" },
                    Events = new List<OasisEventKind> { OasisEventKind.WaterTrade, (OasisEventKind)999 },
                    TradeGoods = new List<string> { "water" },
                    ContractIds = new List<string>(),
                    FloraSpeciesIds = new List<string> { "palm_dune" },
                    LandingPadRadiusMeters = 9.0,
                },
            },
            HyperTrees = new List<HyperTreeSave>
            {
                null!,
                new() { Id = "", SpeciesId = "colossus_crown" },
                new() { Id = "t1", SpeciesId = "unknown-species", Name = "?", HeightMeters = 100.0 },
                new()
                {
                    Id = "t2",
                    SpeciesId = "colossus_crown",
                    Name = null!,
                    X = double.NaN,
                    Z = 1.0,
                    HeightMeters = -50.0,
                    TrunkDiameterMeters = 0.0,
                    CrownRadiusMeters = 99999.0,
                    TierCount = 0,
                    CavityCount = 999,
                    UniqueResources = null!,
                },
                new() { Id = "t2", SpeciesId = "colossus_crown", Name = "Дубль", HeightMeters = 120.0 },
            },
            HyperFauna = new List<HyperFaunaSave>
            {
                null!,
                new() { Id = "f1", SpeciesId = "unknown", Role = GiantFaunaRole.Herbivore, HerdSize = 2, IndividualCount = 2 },
                new()
                {
                    Id = "f2",
                    SpeciesId = "titan_grazer",
                    Name = "",
                    Role = (GiantFaunaRole)999,
                    HerdBehavior = (HerdBehavior)999,
                    MigrationPattern = (MigrationPattern)999,
                    HerdSize = -3,
                    IndividualCount = 99999,
                    LengthMeters = double.NaN,
                    HeightMeters = 0.0,
                    MassKg = -5.0,
                    Aggression01 = 5.0,
                    Danger01 = -1.0,
                    TerritoryRadiusMeters = 1.0,
                    GrazingPressure01 = 2.0,
                    Trampling01 = -1.0,
                    Predation01 = 2.0,
                    SeedDispersal01 = -1.0,
                    SettlementThreat01 = 2.0,
                    HuntItemId = null!,
                    HuntYield = 99999,
                },
            },
        };

        BiosphereState clamped = broken.Clamped();
        Assert.Equal(BiosphereState.CurrentSchemaVersion, clamped.SchemaVersion);
        Assert.Equal(PlanetType.Rocky, clamped.PlanetType);
        Assert.Equal(AtmosphereBiome.Auto, clamped.Biome);
        Assert.Equal(FloraSeason.Summer, clamped.Season);
        Assert.Equal(0.0, clamped.FloraDensity01);
        Assert.Equal("barren", clamped.FloraDensityClass);
        Assert.Equal(1, clamped.FloraPatchCount);
        Assert.Single(clamped.FloraPatches!);
        Assert.Equal("p2", clamped.FloraPatches![0].Id);
        Assert.Equal(100000.0, clamped.FloraPatches[0].CenterZ);
        Assert.Equal(1.0, clamped.FloraPatches[0].RadiusMeters);
        Assert.Equal(0, clamped.FloraPatches[0].TreeCount);
        Assert.Equal(10_000, clamped.FloraPatches[0].UnderstoryCount);
        Assert.Equal(string.Empty, clamped.FloraPatches[0].DominantSpeciesId);
        Assert.Equal(0, clamped.FloraTreeCount);
        Assert.Equal(BiosphereState.MaxFloraCount, clamped.FloraUnderstoryCount);
        Assert.InRange(clamped.RadiusKm, 100.0, 200_000.0);
        Assert.InRange(clamped.MassEarth, 0.001, 1_000_000.0);
        Assert.Equal(0.0, clamped.OasisExtremity01);
        Assert.Equal(1.0, clamped.OasisSuitability01);
        Assert.False(clamped.OasisIsDuneWorld);
        Assert.Empty(clamped.OasisSites!);
        Assert.False(clamped.IsHyperEarth);
        Assert.Empty(clamped.HyperTrees!);
        Assert.Empty(clamped.HyperFauna!);
        string json = BiosphereState.ToJson(clamped);
        BiosphereState parsed = BiosphereState.FromJson(json);
        Assert.Equal(json, BiosphereState.ToJson(parsed));
        Assert.Equal(json, BiosphereState.ToJson(clamped.Clamped()));
    }

    [Fact]
    public void State_Clamped_RepairsOasisAndHyperEarthEntries()
    {
        BiospherePlanet dunePlanet = FindDunePlanet(includeNatural: true);
        BiosphereState state = Clone(BiosphereState.FromPlanet(BiosphereGenerator.GenerateForPlanet(BiosphereTestKit.Planet(PlanetType.Jungle, 1.9, 4242UL), 3)));
        HyperTreeSave tree = state.HyperTrees![0];
        tree.HeightMeters = 100000.0;
        tree.TierCount = 99;
        tree.CavityCount = -5;
        tree.UniqueResources = new List<string> { "amber-heart", "amber-heart", "", null! };
        tree.Name = " ";
        HyperFaunaSave herd = state.HyperFauna![0];
        herd.HerdSize = 0;
        herd.IndividualCount = 99999;
        herd.Aggression01 = 4.0;
        herd.HuntItemId = "";
        herd.HuntYield = 50;
        herd.TerritoryRadiusMeters = 1.0;
        herd.Name = "";

        BiosphereState clamped = state.Clamped();
        Assert.True(clamped.IsHyperEarth);
        Assert.NotNull(clamped.HyperTrees);
        Assert.NotNull(clamped.HyperFauna);
        HyperTreeSave clampedTree = clamped.HyperTrees![0];
        Assert.Equal(1000.0, clampedTree.HeightMeters);
        Assert.Equal(16, clampedTree.TierCount);
        Assert.Equal(0, clampedTree.CavityCount);
        Assert.Single(clampedTree.UniqueResources!);
        Assert.Equal("amber-heart", clampedTree.UniqueResources![0]);
        Assert.False(string.IsNullOrWhiteSpace(clampedTree.Name));
        HyperFaunaSave clampedHerd = clamped.HyperFauna![0];
        Assert.Equal(1, clampedHerd.HerdSize);
        Assert.Equal(500, clampedHerd.IndividualCount);
        Assert.Equal(1.0, clampedHerd.Aggression01);
        Assert.Equal(string.Empty, clampedHerd.HuntItemId);
        Assert.Equal(0, clampedHerd.HuntYield);
        Assert.Equal(10.0, clampedHerd.TerritoryRadiusMeters);
        Assert.False(string.IsNullOrWhiteSpace(clampedHerd.Name));

        // Повторное применение Clamped идемпотентно; JSON проходит строгую проверку.
        string json = BiosphereState.ToJson(clamped);
        Assert.Equal(json, BiosphereState.ToJson(clamped.Clamped()));
        Assert.Equal(json, BiosphereState.ToJson(BiosphereState.FromJson(json)));

        // Отдельно проверяем мягкий ремонт оазисов на дюнном состоянии.
        BiosphereState duneBroken = Clone(BiosphereState.FromPlanet(dunePlanet));
        for (int i = 0; i < duneBroken.OasisSites!.Count; i++)
        {
            OasisSiteSave s = duneBroken.OasisSites[i];
            if (s.Kind == OasisKind.Natural)
            {
                s.HasOpenWater = false;
                s.LandingPadRadiusMeters = 11.0;
                s.Features |= OasisFeature.LandingPad | (OasisFeature)(1 << 15);
            }
            else
            {
                s.Features = OasisFeature.None;
                s.LandingPadRadiusMeters = 0.0;
            }

            s.RadiusMeters = -10.0;
            s.Resources = new List<string> { "water", "water", "", null! };
            s.TradeGoods = null!;
            s.ContractIds = null!;
            s.FloraSpeciesIds = null!;
            s.Events = new List<OasisEventKind> { OasisEventKind.CaravanRest, (OasisEventKind)999, OasisEventKind.CaravanRest };
            s.Danger01 = 9.0;
            s.FactionAttraction01 = -3.0;
            s.PopulationEstimate = -50;
            s.LatitudeDegrees = double.NaN;
        }

        BiosphereState duneClamped = duneBroken.Clamped();
        Assert.True(duneClamped.OasisIsDuneWorld);
        Assert.NotEmpty(duneClamped.OasisSites!);
        foreach (OasisSiteSave s in duneClamped.OasisSites!)
        {
            Assert.InRange(s.RadiusMeters, 1.0, 2000.0);
            Assert.InRange(s.Danger01, 0.0, 1.0);
            Assert.InRange(s.FactionAttraction01, 0.0, 1.0);
            Assert.InRange(s.PopulationEstimate, 0, BiosphereState.MaxOasisPopulation);
            Assert.InRange(s.LatitudeDegrees, -90.0, 90.0);
            Assert.Single(s.Resources!);
            Assert.Equal("water", s.Resources![0]);
            Assert.NotNull(s.TradeGoods);
            Assert.NotNull(s.ContractIds);
            Assert.NotNull(s.FloraSpeciesIds);
            Assert.Single(s.Events!);
            Assert.Equal(OasisEventKind.CaravanRest, s.Events![0]);
            if (s.Kind == OasisKind.Natural)
            {
                Assert.True(s.HasOpenWater);
                Assert.Equal(0.0, s.LandingPadRadiusMeters);
                Assert.Equal(0, (int)(s.Features & OasisFeature.LandingPad));
            }
            else
            {
                Assert.NotEqual(0, (int)(s.Features & OasisFeature.Water));
                Assert.True(s.LandingPadRadiusMeters > 0.0);
            }

            Assert.Equal(0, ((int)s.Features) & (1 << 15));
        }

        string duneJson = BiosphereState.ToJson(duneClamped);
        Assert.Equal(duneJson, BiosphereState.ToJson(BiosphereState.FromJson(duneJson)));
        Assert.Equal(duneJson, BiosphereState.ToJson(duneClamped.Clamped()));
    }

    [Fact]
    public void State_FromJson_RejectsEmptyCorruptedAndUnsupportedVersion()
    {
        Assert.Throws<ArgumentNullException>(() => BiosphereState.FromJson(null!));
        BiosphereException empty = Assert.Throws<BiosphereException>(() => BiosphereState.FromJson("   "));
        Assert.Equal(BiosphereErrorCode.EmptyJson, empty.Code);
        Assert.Throws<BiosphereException>(() => BiosphereState.FromJson("not a json"));
        Assert.Equal(BiosphereErrorCode.CorruptedJson, Assert.Throws<BiosphereException>(() => BiosphereState.FromJson("{")).Code);
        Assert.Equal(BiosphereErrorCode.CorruptedJson, Assert.Throws<BiosphereException>(() => BiosphereState.FromJson("{}")).Code);
        Assert.Equal(BiosphereErrorCode.CorruptedJson, Assert.Throws<BiosphereException>(() => BiosphereState.FromJson("null")).Code);
        Assert.Equal(BiosphereErrorCode.CorruptedJson, Assert.Throws<BiosphereException>(() => BiosphereState.FromJson("[]")).Code);
        Assert.Equal(BiosphereErrorCode.CorruptedJson, Assert.Throws<BiosphereException>(() => BiosphereState.FromJson("{\"schemaVersion\":1}")).Code);

        BiosphereState valid = BiosphereState.FromPlanet(BiosphereGenerator.Generate(1, 2, PlanetType.Oceanic));
        BiosphereState wrongVersion = Clone(valid);
        wrongVersion.SchemaVersion = 2;
        BiosphereException versionError = Assert.Throws<BiosphereException>(() => BiosphereState.FromJson(BiosphereState.ToJson(wrongVersion)));
        Assert.Equal(BiosphereErrorCode.UnsupportedVersion, versionError.Code);
        Assert.Equal("schemaVersion", versionError.Field);

        string json = BiosphereState.ToJson(valid);
        string stringNumber = json.Replace("\"gravityG\":", "\"gravityG\":\"x\"", StringComparison.Ordinal);
        Assert.Equal(BiosphereErrorCode.CorruptedJson, Assert.Throws<BiosphereException>(() => BiosphereState.FromJson(stringNumber)).Code);
        Assert.True(BiosphereState.TryFromJson(json, out BiosphereState? parsed, out BiosphereException? error));
        Assert.NotNull(parsed);
        Assert.Null(error);
        Assert.False(BiosphereState.TryFromJson(null, out parsed, out error));
        Assert.Null(parsed);
        Assert.Equal(BiosphereErrorCode.EmptyJson, error!.Code);
        Assert.False(BiosphereState.TryFromJson("oops", out parsed, out error));
        Assert.Equal(BiosphereErrorCode.CorruptedJson, error!.Code);
    }

    [Fact]
    public void State_FromJson_RejectsUnknownEnumsAndLabels()
    {
        BiosphereState valid = BiosphereState.FromPlanet(BiosphereGenerator.Generate(1, 2, PlanetType.Oceanic));
        BiosphereState s = Clone(valid);
        s.PlanetType = (PlanetType)999;
        Assert.Equal(BiosphereErrorCode.UnknownPlanetType, AssertError(s).Code);

        s = Clone(valid);
        s.Biome = (AtmosphereBiome)999;
        Assert.Equal(BiosphereErrorCode.UnknownBiome, AssertError(s).Code);

        s = Clone(valid);
        s.Season = (FloraSeason)999;
        Assert.Equal(BiosphereErrorCode.UnknownSeason, AssertError(s).Code);

        s = Clone(valid);
        s.FloraDensityClass = "unknown-class";
        Assert.Equal(BiosphereErrorCode.UnknownLabel, AssertError(s).Code);

        s = Clone(valid);
        s.FloraPatches![0].Kind = (FloraPatchKind)999;
        Assert.Equal(BiosphereErrorCode.UnknownFloraValue, AssertError(s).Code);

        s = Clone(valid);
        s.FloraPatches![0].DominantSpeciesId = "missing-species";
        Assert.Equal(BiosphereErrorCode.UnknownFloraValue, AssertError(s).Code);

        s = Clone(valid);
        s.FloraPatches![0].DominantSpeciesId = null!;
        Assert.Equal(BiosphereErrorCode.InvalidList, AssertError(s).Code);
    }

    [Fact]
    public void State_FromJson_RejectsInvalidRangesCountsAndLists()
    {
        BiosphereState valid = BiosphereState.FromPlanet(BiosphereGenerator.Generate(1, 2, PlanetType.Oceanic));

        BiosphereState s = Clone(valid);
        s.FloraDensity01 = 1.5;
        Assert.Equal(BiosphereErrorCode.InvalidRange, AssertError(s).Code);

        s = Clone(valid);
        s.FloraTreeCount = -1;
        Assert.Equal(BiosphereErrorCode.InvalidRange, AssertError(s).Code);

        s = Clone(valid);
        s.FloraPatchCount += 1;
        Assert.Equal(BiosphereErrorCode.InconsistentState, AssertError(s).Code);

        s = Clone(valid);
        s.FloraPatches = null!;
        Assert.Equal(BiosphereErrorCode.InvalidList, AssertError(s).Code);

        s = Clone(valid);
        s.FloraPatches!.Add(null!);
        s.FloraPatchCount = s.FloraPatches.Count;
        Assert.Equal(BiosphereErrorCode.InvalidList, AssertError(s).Code);

        s = Clone(valid);
        s.FloraPatches!.Add(new FloraPatchSave { Id = s.FloraPatches[0].Id, Kind = FloraPatchKind.Grove, RadiusMeters = 10.0 });
        s.FloraPatchCount = s.FloraPatches.Count;
        Assert.Equal(BiosphereErrorCode.DuplicateId, AssertError(s).Code);

        s = Clone(valid);
        s.FloraPatches![0].RadiusMeters = 0.0;
        Assert.Equal(BiosphereErrorCode.InvalidRange, AssertError(s).Code);

        s = Clone(valid);
        s.RadiusKm = 10.0;
        Assert.Equal(BiosphereErrorCode.InvalidRange, AssertError(s).Code);

        s = Clone(valid);
        s.MassEarth = 0.00001;
        Assert.Equal(BiosphereErrorCode.InvalidRange, AssertError(s).Code);

        s = Clone(valid);
        s.OasisExtremity01 = 2.0;
        Assert.Equal(BiosphereErrorCode.InvalidRange, AssertError(s).Code);

        s = Clone(valid);
        s.OasisIsDuneWorld = true;
        Assert.Equal(BiosphereErrorCode.InconsistentState, AssertError(s).Code);
    }

    [Fact]
    public void State_FromJson_RejectsHyperEarthInconsistencies()
    {
        BiospherePlanet generated = BiosphereGenerator.GenerateForPlanet(BiosphereTestKit.Planet(PlanetType.Jungle, 1.9, 4242UL), 3);
        BiosphereState valid = BiosphereState.FromPlanet(generated);
        Assert.True(valid.IsHyperEarth);

        BiosphereState s = Clone(valid);
        s.IsSuperEarth = false;
        Assert.Equal(BiosphereErrorCode.InconsistentState, AssertError(s).Code);

        s = Clone(valid);
        s.IsHyperEarth = false;
        s.IsSuperEarth = false;
        Assert.Equal(BiosphereErrorCode.InconsistentState, AssertError(s).Code);

        s = Clone(valid);
        s.GravityG = 1.2;
        Assert.Equal(BiosphereErrorCode.InconsistentState, AssertError(s).Code);

        s = Clone(valid);
        s.RadiusKm = 50000.0;
        Assert.Equal(BiosphereErrorCode.InconsistentState, AssertError(s).Code);

        s = Clone(valid);
        s.HyperTrees!.Clear();
        Assert.Equal(BiosphereErrorCode.InconsistentState, AssertError(s).Code);

        s = Clone(valid);
        s.HyperFauna!.Clear();
        Assert.Equal(BiosphereErrorCode.InconsistentState, AssertError(s).Code);

        s = Clone(valid);
        s.HyperTrees![0].SpeciesId = "unknown";
        Assert.Equal(BiosphereErrorCode.UnknownFloraValue, AssertError(s).Code);

        s = Clone(valid);
        s.HyperTrees![0].HeightMeters = 5.0;
        Assert.Equal(BiosphereErrorCode.InvalidRange, AssertError(s).Code);

        s = Clone(valid);
        s.HyperTrees![0].UniqueResources = null!;
        Assert.Equal(BiosphereErrorCode.InvalidList, AssertError(s).Code);

        s = Clone(valid);
        s.HyperFauna![0].Role = (GiantFaunaRole)999;
        Assert.Equal(BiosphereErrorCode.UnknownFaunaValue, AssertError(s).Code);

        s = Clone(valid);
        s.HyperFauna![0].SpeciesId = "unknown";
        Assert.Equal(BiosphereErrorCode.UnknownFaunaValue, AssertError(s).Code);

        s = Clone(valid);
        s.HyperFauna![0].HerdSize = 0;
        Assert.Equal(BiosphereErrorCode.InvalidRange, AssertError(s).Code);

        s = Clone(valid);
        s.HyperFauna![0].HuntYield = 5;
        s.HyperFauna![0].HuntItemId = "";
        Assert.Equal(BiosphereErrorCode.InconsistentState, AssertError(s).Code);
    }

    [Fact]
    public void State_FromJson_RejectsOasisInconsistencies()
    {
        BiospherePlanet dune = FindDunePlanet(includeNatural: true);
        BiosphereState valid = BiosphereState.FromPlanet(dune);
        Assert.True(valid.OasisSites!.Count >= 2);

        BiosphereState s = Clone(valid);
        s.PlanetType = PlanetType.Oceanic;
        s.OasisIsDuneWorld = false;
        Assert.Equal(BiosphereErrorCode.InconsistentState, AssertError(s).Code);

        s = Clone(valid);
        s.OasisIsDuneWorld = false;
        Assert.Equal(BiosphereErrorCode.InconsistentState, AssertError(s).Code);

        s = Clone(valid);
        s.OasisSites![0].Kind = (OasisKind)999;
        Assert.Equal(BiosphereErrorCode.UnknownOasisValue, AssertError(s).Code);

        s = Clone(valid);
        s.OasisSites![0].Features = (OasisFeature)(1 << 25);
        Assert.Equal(BiosphereErrorCode.UnknownOasisValue, AssertError(s).Code);

        s = Clone(valid);
        s.OasisSites![0].WaterSource = (OasisWaterSource)999;
        Assert.Equal(BiosphereErrorCode.UnknownOasisValue, AssertError(s).Code);

        s = Clone(valid);
        s.OasisSites![0].Events = new List<OasisEventKind> { (OasisEventKind)999 };
        Assert.Equal(BiosphereErrorCode.UnknownOasisValue, AssertError(s).Code);

        s = Clone(valid);
        s.OasisSites![0].Events = null!;
        Assert.Equal(BiosphereErrorCode.InvalidList, AssertError(s).Code);

        s = Clone(valid);
        s.OasisSites![0].Resources = null!;
        Assert.Equal(BiosphereErrorCode.InvalidList, AssertError(s).Code);

        s = Clone(valid);
        s.OasisSites![0].Resources = new List<string> { "" };
        Assert.Equal(BiosphereErrorCode.InvalidList, AssertError(s).Code);

        s = Clone(valid);
        s.OasisSites![0].Name = " ";
        Assert.Equal(BiosphereErrorCode.InvalidList, AssertError(s).Code);

        s = Clone(valid);
        s.OasisSites![0].Danger01 = -0.5;
        Assert.Equal(BiosphereErrorCode.InvalidRange, AssertError(s).Code);

        s = Clone(valid);
        s.OasisSites![0].LatitudeDegrees = 120.0;
        Assert.Equal(BiosphereErrorCode.InvalidRange, AssertError(s).Code);

        s = Clone(valid);
        s.OasisSites![0].ScannerSignal01 = 2.0;
        Assert.Equal(BiosphereErrorCode.InvalidRange, AssertError(s).Code);

        s = Clone(valid);
        s.OasisSites![0].Kind = OasisKind.Natural;
        s.OasisSites![0].HasOpenWater = false;
        s.OasisSites![0].LandingPadRadiusMeters = 0.0;
        s.OasisSites![0].Features &= ~OasisFeature.LandingPad;
        Assert.Equal(BiosphereErrorCode.InconsistentState, AssertError(s).Code);

        s = Clone(valid);
        s.OasisSites![0].Kind = OasisKind.Domed;
        s.OasisSites![0].Features &= ~OasisFeature.Water;
        s.OasisSites![0].LandingPadRadiusMeters = 9.0;
        Assert.Equal(BiosphereErrorCode.InconsistentState, AssertError(s).Code);

        s = Clone(valid);
        s.OasisSites![0].LandingPadRadiusMeters = 0.0;
        s.OasisSites![0].Features = OasisFeature.Water;
        s.OasisSites![0].Kind = OasisKind.Domed;
        Assert.Equal(BiosphereErrorCode.InconsistentState, AssertError(s).Code);

        s = Clone(valid);
        while (s.OasisSites!.Count <= BiosphereState.MaxOasisSites)
        {
            OasisSiteSave copy = CloneSite(s.OasisSites[0]);
            copy.Id = "extra-" + s.OasisSites.Count.ToString(CultureInfo.InvariantCulture);
            s.OasisSites.Add(copy);
        }

        // Сначала срабатывает проверка лимита списка (раньше проверки уникальности/дороги).
        Assert.Equal(BiosphereErrorCode.InvalidRange, AssertError(s).Code);

        s = Clone(valid);
        s.OasisSites![1].Id = s.OasisSites[0].Id;
        Assert.Equal(BiosphereErrorCode.DuplicateId, AssertError(s).Code);
    }

    [Fact]
    public void State_Serialization_IsCultureInvariant()
    {
        BiosphereState state = BiosphereState.FromPlanet(FindDunePlanet(includeNatural: true));
        CultureInfo original = CultureInfo.CurrentCulture;
        string baseline;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("en-US");
            baseline = BiosphereState.ToJson(state);
            CultureInfo.CurrentCulture = new CultureInfo("ru-RU");
            string ru = BiosphereState.ToJson(state);
            Assert.Equal(baseline, ru);
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            string de = BiosphereState.ToJson(state);
            Assert.Equal(baseline, de);
            BiosphereState parsed = BiosphereState.FromJson(de);
            Assert.Equal(baseline, BiosphereState.ToJson(parsed));
            Assert.Contains("\"floraDensity01\":", baseline);
            Assert.Contains("\"schemaVersion\":1", baseline);
            Assert.DoesNotContain(";", baseline);
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }

        Assert.False(string.IsNullOrWhiteSpace(baseline));
    }

    [Fact]
    public void State_FromPlanet_ValidatesArguments()
    {
        Assert.Throws<ArgumentNullException>(() => BiosphereState.FromPlanet(null!));
        Assert.Throws<ArgumentNullException>(() => BiosphereState.ToJson(null!));
        BiosphereState valid = BiosphereState.FromPlanet(BiosphereGenerator.Generate(1, 2, PlanetType.Jungle));
        Assert.NotNull(valid);
        Assert.Equal(BiosphereState.CurrentSchemaVersion, valid.SchemaVersion);
    }

    private static BiosphereState Clone(BiosphereState state)
        => BiosphereState.FromJson(BiosphereState.ToJson(state));

    private static BiosphereException AssertError(BiosphereState state)
    {
        string json = BiosphereState.ToJson(state);
        return Assert.Throws<BiosphereException>(() => BiosphereState.FromJson(json));
    }

    private static OasisSiteSave CloneSite(OasisSiteSave site) => new()
    {
        Id = site.Id,
        Kind = site.Kind,
        Name = site.Name,
        X = site.X,
        Z = site.Z,
        RadiusMeters = site.RadiusMeters,
        WaterSource = site.WaterSource,
        HasOpenWater = site.HasOpenWater,
        Features = site.Features,
        Resources = new List<string>(site.Resources!),
        Events = new List<OasisEventKind>(site.Events!),
        TradeGoods = new List<string>(site.TradeGoods!),
        ContractIds = new List<string>(site.ContractIds!),
        FloraSpeciesIds = new List<string>(site.FloraSpeciesIds!),
        FactionAttraction01 = site.FactionAttraction01,
        CaravanAttraction01 = site.CaravanAttraction01,
        Danger01 = site.Danger01,
        PopulationEstimate = site.PopulationEstimate,
        LandingPadRadiusMeters = site.LandingPadRadiusMeters,
        ScannerSignal01 = site.ScannerSignal01,
        LatitudeDegrees = site.LatitudeDegrees,
        LongitudeDegrees = site.LongitudeDegrees,
        Seed = site.Seed,
    };

    private static BiospherePlanet FindDunePlanet(bool includeNatural)
    {
        var config = new OasisConfig
        {
            MaxSites = 4,
            MaxDomed = 3,
            MaxNatural = 1,
            DomedChanceScale01 = 2.0,
            NaturalChanceScale01 = 2.0,
        };
        for (int seed = 1; seed <= 300; seed++)
        {
            BiospherePlanet planet = BiosphereGenerator.Generate(
                5000UL + (ulong)seed,
                (ulong)seed * 7919UL,
                PlanetType.Desert,
                AtmosphereBiome.Temperate,
                BiosphereTestKit.HumidDune(0.015),
                oasisConfig: config);
            int domed = 0;
            int natural = 0;
            foreach (OasisSite site in planet.Oases.Sites)
            {
                if (site.Kind == OasisKind.Domed)
                {
                    domed++;
                }
                else
                {
                    natural++;
                }
            }

            if (domed >= 1 && (!includeNatural || natural >= 1))
            {
                return planet;
            }
        }

        throw new InvalidOperationException("Не найдена дюнная планета с нужными оазисами.");
    }
}
