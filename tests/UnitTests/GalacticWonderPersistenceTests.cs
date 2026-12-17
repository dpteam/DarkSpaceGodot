using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using DarkSpace.Core.Data;
using DarkSpace.Core.GalacticWonders;
using DarkSpace.Core.Systems.Orbital;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты JSON-состояния, клампов, битых данных и запрещённых API.</summary>
public sealed class GalacticWonderPersistenceTests
{
    [Fact]
    public void RoundTrip_Wonders_PreservesDataAndFlags()
    {
        var wonders = new List<WonderInstance>
        {
            MakeWonder(WonderCatalog.BlackHoleId, 1UL)
                .Discover(10.0, isFirstDiscoverer: true)
                .WithRewarded(),
            MakeComet(2UL),
            MakeDisk(3UL),
        };
        GalacticWonderState state = GalacticWonderState.Capture(wonders: wonders);
        string json = state.ToJson();
        Assert.Contains("\"schemaVersion\":1", json);
        Assert.Contains("\"wonders\":", json);
        Assert.Contains("\"planets\":", json);
        Assert.Contains("\"binaries\":", json);

        GalacticWonderState parsed = GalacticWonderState.FromJson(json);
        IReadOnlyList<WonderInstance> restored = parsed.ToWonders();
        Assert.Equal(wonders.Count, restored.Count);
        for (int i = 0; i < wonders.Count; i++)
        {
            Assert.Equal(GalacticWonderTestKit.FormatWonder(wonders[i]), GalacticWonderTestKit.FormatWonder(restored[i]));
        }

        Assert.Empty(parsed.ToPlanetClasses());
        Assert.Empty(parsed.ToBinaries());
    }

    [Fact]
    public void RoundTrip_PlanetClasses_PreservesFields()
    {
        var planets = new List<PlanetClass>
        {
            PlanetClassGenerator.Create(PlanetClassCatalog.IceId, 10UL).WithDiscovered().Terraform(),
            PlanetClassGenerator.Create(PlanetClassCatalog.CivilizedId, 11UL).WithDiscovered(),
            PlanetClassGenerator.Create(PlanetClassCatalog.GasGiantId, 12UL),
            PlanetClassGenerator.Create(PlanetClassCatalog.FairyTaleId, 13UL),
            PlanetClassGenerator.Create(PlanetClassCatalog.MoonId, 14UL, bodyIndex: 2),
        };
        GalacticWonderState state = GalacticWonderState.Capture(planets: planets);
        GalacticWonderState parsed = GalacticWonderState.FromJson(state.ToJson());
        IReadOnlyList<PlanetClass> restored = parsed.ToPlanetClasses();
        Assert.Equal(planets.Count, restored.Count);
        for (int i = 0; i < planets.Count; i++)
        {
            Assert.Equal(GalacticWonderTestKit.FormatPlanet(planets[i]), GalacticWonderTestKit.FormatPlanet(restored[i]));
        }

        Assert.Empty(parsed.ToWonders());
    }

    [Fact]
    public void RoundTrip_Binaries_RegenerateExactly()
    {
        var binaries = new List<BinaryStarOrbit>
        {
            BinaryStarGenerator.Generate(BinaryStarType.MM, 21UL),
            BinaryStarGenerator.Generate(BinaryStarType.GO, 22UL),
            BinaryStarGenerator.Generate(BinaryStarType.OO, 23UL),
        };
        GalacticWonderState state = GalacticWonderState.Capture(binaries: binaries);
        GalacticWonderState parsed = GalacticWonderState.FromJson(state.ToJson());
        IReadOnlyList<BinaryStarOrbit> restored = parsed.ToBinaries();
        Assert.Equal(binaries.Count, restored.Count);
        for (int i = 0; i < binaries.Count; i++)
        {
            Assert.Equal(GalacticWonderTestKit.FormatBinary(binaries[i]), GalacticWonderTestKit.FormatBinary(restored[i]));
        }
    }

    [Fact]
    public void RoundTrip_Center_PreservesState()
    {
        var center = new GalacticCenterSaveEntry { Seed = 5UL, Visited = true, RewardClaimed = true };
        GalacticWonderState state = GalacticWonderState.Capture(center: center);
        GalacticWonderState parsed = GalacticWonderState.FromJson(state.ToJson());
        Assert.NotNull(parsed.Center);
        Assert.Equal(5UL, parsed.Center!.Seed);
        Assert.True(parsed.Center.Visited);
        Assert.True(parsed.Center.RewardClaimed);
    }

    [Fact]
    public void RoundTrip_EmptyState_Works()
    {
        GalacticWonderState state = GalacticWonderState.Capture();
        GalacticWonderState parsed = GalacticWonderState.FromJson(state.ToJson());
        Assert.Empty(parsed.ToWonders());
        Assert.Empty(parsed.ToPlanetClasses());
        Assert.Empty(parsed.ToBinaries());
        Assert.Null(parsed.Center);
    }

    [Fact]
    public void FromJson_RejectsWrongVersion()
    {
        JsonObject node = EmptyJson();
        node["schemaVersion"] = 2;
        Assert.Throws<InvalidDataException>(() => GalacticWonderState.FromJson(node.ToJsonString()));
    }

    [Fact]
    public void FromJson_RejectsMissingArrays()
    {
        JsonObject node = EmptyJson();
        node.Remove("wonders");
        Assert.Throws<InvalidDataException>(() => GalacticWonderState.FromJson(node.ToJsonString()));
    }

    [Fact]
    public void FromJson_RejectsUnknownDefinitionAndDuplicateIds()
    {
        GalacticWonderState state = GalacticWonderState.Capture(wonders: new[] { MakeWonder(WonderCatalog.BlackHoleId, 1UL) });
        JsonObject node = JsonNode.Parse(state.ToJson())!.AsObject();
        node["wonders"]![0]!["definitionId"] = "missing";
        Assert.Throws<InvalidDataException>(() => GalacticWonderState.FromJson(node.ToJsonString()));

        JsonObject duplicate = JsonNode.Parse(state.ToJson())!.AsObject();
        JsonArray wonders = duplicate["wonders"]!.AsArray();
        wonders.Add(wonders[0]!.DeepClone());
        Assert.Throws<InvalidDataException>(() => GalacticWonderState.FromJson(duplicate.ToJsonString()));
    }

    [Fact]
    public void FromJson_RejectsBadBadgeAndOrbit()
    {
        GalacticWonderState state = GalacticWonderState.Capture(wonders: new[] { MakeComet(1UL) });
        JsonObject badgeNode = JsonNode.Parse(state.ToJson())!.AsObject();
        badgeNode["wonders"]![0]!["badge"] = "Nope";
        Assert.Throws<InvalidDataException>(() => GalacticWonderState.FromJson(badgeNode.ToJsonString()));

        JsonObject orbitNode = JsonNode.Parse(state.ToJson())!.AsObject();
        orbitNode["wonders"]![0]!["orbit"]!["eccentricity"] = 1.5;
        Assert.Throws<InvalidDataException>(() => GalacticWonderState.FromJson(orbitNode.ToJsonString()));

        JsonObject periodNode = JsonNode.Parse(state.ToJson())!.AsObject();
        periodNode["wonders"]![0]!["orbit"]!["periodSeconds"] = 0.0;
        Assert.Throws<InvalidDataException>(() => GalacticWonderState.FromJson(periodNode.ToJsonString()));
    }

    [Fact]
    public void FromJson_RejectsBadDisk()
    {
        GalacticWonderState state = GalacticWonderState.Capture(wonders: new[] { MakeDisk(1UL) });
        JsonObject node = JsonNode.Parse(state.ToJson())!.AsObject();
        node["wonders"]![0]!["disk"]!["innerRadiusAu"] = 0.0;
        Assert.Throws<InvalidDataException>(() => GalacticWonderState.FromJson(node.ToJsonString()));

        JsonObject outer = JsonNode.Parse(state.ToJson())!.AsObject();
        outer["wonders"]![0]!["disk"]!["outerRadiusAu"] = 0.1;
        outer["wonders"]![0]!["disk"]!["innerRadiusAu"] = 2.0;
        Assert.Throws<InvalidDataException>(() => GalacticWonderState.FromJson(outer.ToJsonString()));
    }

    [Fact]
    public void FromJson_RejectsTierSubtypeMismatchAndUnterformable()
    {
        GalacticWonderState state = GalacticWonderState.Capture(planets: new[] { PlanetClassGenerator.Create(PlanetClassCatalog.IceId, 1UL) });
        JsonObject node = JsonNode.Parse(state.ToJson())!.AsObject();
        node["planets"]![0]!["tier"] = "T3";
        Assert.Throws<InvalidDataException>(() => GalacticWonderState.FromJson(node.ToJsonString()));

        JsonObject terraformed = JsonNode.Parse(state.ToJson())!.AsObject();
        terraformed["planets"]![0]!["definitionId"] = PlanetClassCatalog.LavaId;
        terraformed["planets"]![0]!["tier"] = "T0";
        terraformed["planets"]![0]!["subtype"] = "Lava";
        terraformed["planets"]![0]!["terraformed"] = true;
        Assert.Throws<InvalidDataException>(() => GalacticWonderState.FromJson(terraformed.ToJsonString()));
    }

    [Fact]
    public void FromJson_RejectsRewardBeforeDiscoveryAndInconsistentCenter()
    {
        GalacticWonderState state = GalacticWonderState.Capture(wonders: new[] { MakeWonder(WonderCatalog.BlackHoleId, 1UL) });
        JsonObject node = JsonNode.Parse(state.ToJson())!.AsObject();
        node["wonders"]![0]!["rewarded"] = true;
        Assert.Throws<InvalidDataException>(() => GalacticWonderState.FromJson(node.ToJsonString()));

        GalacticWonderState centerState = GalacticWonderState.Capture(center: new GalacticCenterSaveEntry { Seed = 1, Visited = true, RewardClaimed = true });
        JsonObject centerNode = JsonNode.Parse(centerState.ToJson())!.AsObject();
        centerNode["center"]!["visited"] = false;
        Assert.Throws<InvalidDataException>(() => GalacticWonderState.FromJson(centerNode.ToJsonString()));
    }

    [Fact]
    public void FromJson_ClampsNumbers()
    {
        var wonder = MakeWonder(WonderCatalog.BlackHoleId, 1UL) with
        {
            VisualRadiusAu = 5.0,
            BodyCount = 10,
            CollisionRiskPerCrossing = 0.5,
        };
        PlanetClass planet = PlanetClassGenerator.Create(PlanetClassCatalog.IceId, 2UL);
        GalacticWonderState state = GalacticWonderState.Capture(wonders: new[] { wonder }, planets: new[] { planet });
        JsonObject node = JsonNode.Parse(state.ToJson())!.AsObject();
        node["wonders"]![0]!["visualRadiusAu"] = 1.0e15;
        node["wonders"]![0]!["bodyCount"] = -5;
        node["wonders"]![0]!["collisionRiskPerCrossing"] = 9.0;
        node["wonders"]![0]!["positionX"] = 1.0e20;
        node["planets"]![0]!["temperatureC"] = 99_999.0;
        node["planets"]![0]!["habitability"] = 500;

        GalacticWonderState parsed = GalacticWonderState.FromJson(node.ToJsonString());
        WonderInstance restoredWonder = parsed.ToWonders()[0];
        Assert.Equal(GalacticWonderState.MaxVisualRadiusAu, restoredWonder.VisualRadiusAu);
        Assert.Equal(0, restoredWonder.BodyCount);
        Assert.Equal(1.0, restoredWonder.CollisionRiskPerCrossing);
        Assert.Equal(GalacticWonderState.MaxPositionAu, restoredWonder.LocalPositionAu.X);
        PlanetClass restoredPlanet = parsed.ToPlanetClasses()[0];
        Assert.Equal(1_000.0, restoredPlanet.TemperatureC);
        Assert.Equal(100, restoredPlanet.Habitability);
    }

    [Fact]
    public void TryFromJson_ReturnsFalse_ForBrokenJson()
    {
        Assert.False(GalacticWonderState.TryFromJson(null, out _));
        Assert.False(GalacticWonderState.TryFromJson("", out _));
        Assert.False(GalacticWonderState.TryFromJson("{", out _));
        Assert.False(GalacticWonderState.TryFromJson("[]", out _));
        Assert.False(GalacticWonderState.TryFromJson("{\"schemaVersion\":2}", out _));
        Assert.True(GalacticWonderState.TryFromJson(EmptyJson().ToJsonString(), out GalacticWonderState? state));
        Assert.NotNull(state);
    }

    [Fact]
    public void Capture_RejectsDuplicateIds()
    {
        WonderInstance first = MakeWonder(WonderCatalog.BlackHoleId, 1UL);
        WonderInstance duplicate = first with { DefinitionId = WonderCatalog.WormholeId };
        Assert.Throws<InvalidDataException>(() => GalacticWonderState.Capture(wonders: new[] { first, duplicate }));
        PlanetClass planet = PlanetClassGenerator.Create(PlanetClassCatalog.IceId, 2UL);
        Assert.Throws<InvalidDataException>(() => GalacticWonderState.Capture(planets: new[] { planet, planet }));
        Assert.Throws<InvalidDataException>(() => GalacticWonderState.Capture(binaries: new[]
        {
            BinaryStarGenerator.Generate(BinaryStarType.MM, 5UL),
            BinaryStarGenerator.Generate(BinaryStarType.MM, 5UL),
        }));
    }

    [Fact]
    public void Determinism_SameInputsProduceSameJson()
    {
        WonderSystem firstSystem = WonderGenerator.GenerateSystem(GalacticWonderTestKit.DefaultWorldSeed, 0, 0, Forced);
        WonderSystem secondSystem = WonderGenerator.GenerateSystem(GalacticWonderTestKit.DefaultWorldSeed, 0, 0, Forced);
        string firstJson = GalacticWonderState.Capture(
            wonders: firstSystem.Wonders,
            planets: new[] { PlanetClassGenerator.Generate(GalacticWonderTestKit.DefaultWorldSeed, 0, 0, 0) },
            binaries: firstSystem.BinaryStar is null ? null : new[] { firstSystem.BinaryStar }).ToJson();
        string secondJson = GalacticWonderState.Capture(
            wonders: secondSystem.Wonders,
            planets: new[] { PlanetClassGenerator.Generate(GalacticWonderTestKit.DefaultWorldSeed, 0, 0, 0) },
            binaries: secondSystem.BinaryStar is null ? null : new[] { secondSystem.BinaryStar }).ToJson();
        Assert.Equal(firstJson, secondJson);
    }

    [Fact]
    public void CoreGalacticWonderSources_DoNotUseForbiddenApis()
    {
        string? root = GalacticWonderTestKit.FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root), "Не найден корень репозитория (DarkSpace.sln).");
        string directory = Path.Combine(root!, "src", "Core", "GalacticWonders");
        string[] files = Directory.GetFiles(directory, "*.cs");
        Assert.NotEmpty(files);
        string[] forbidden =
        {
            "DateTime",
            "DateTimeOffset",
            "System.Random",
            "new Random(",
            "Random.Shared",
            "Guid",
            "GetHashCode",
            "Godot",
            "Console.WriteLine",
            "Thread.Sleep",
            "Stopwatch",
            "Environment.TickCount",
            "CultureInfo.CurrentCulture",
            "CultureInfo.CurrentUICulture",
        };
        foreach (string file in files)
        {
            string text = File.ReadAllText(file);
            foreach (string token in forbidden)
            {
                Assert.DoesNotContain(token, text, StringComparison.Ordinal);
            }
        }

        string seedsFile = Path.Combine(directory, "GalacticWonderSeeds.cs");
        string seedsText = File.ReadAllText(seedsFile);
        Assert.Contains("SeedHelper.Combine", seedsText, StringComparison.Ordinal);
        Assert.Contains("Mix(", seedsText, StringComparison.Ordinal);
    }

    private static readonly GalacticWonderConfig Forced = new()
    {
        BinaryStarChanceBasisPoints = 10_000,
        SystemWonderChanceBasisPoints = 10_000,
        MaxWondersPerSystem = 8,
    };

    private static JsonObject EmptyJson()
        => new()
        {
            ["schemaVersion"] = 1,
            ["wonders"] = new JsonArray(),
            ["planets"] = new JsonArray(),
            ["binaries"] = new JsonArray(),
        };

    private static WonderInstance MakeWonder(string definitionId, ulong id)
    {
        WonderDefinition definition = WonderCatalog.Get(definitionId);
        return new WonderInstance
        {
            Id = id,
            Seed = id,
            DefinitionId = definition.Id,
            GalaxyIndex = 0,
            SystemIndex = 0,
            LocalPositionAu = new Vector3D(10.0, 0.0, 0.0),
            VisualRadiusAu = definition.RadiusMinAu,
            RotationPeriodSeconds = 1.0,
            Tint = new WonderColor(10, 20, 30),
        };
    }

    private static WonderInstance MakeComet(ulong id)
    {
        WonderDefinition definition = WonderCatalog.Get(WonderCatalog.CometId);
        return MakeWonder(WonderCatalog.CometId, id) with
        {
            Orbit = new OrbitData(-1, 5.0, 0.6, 0.1, 0.2, 0.3, 0.4, 6_000.0, id),
            TailLengthAu = 0.02,
            CollisionRiskPerCrossing = 0.05,
            VisualRadiusAu = definition.RadiusMinAu,
        };
    }

    private static WonderInstance MakeDisk(ulong id)
    {
        ProtoplanetaryDisk disk = ProtoplanetaryDiskGenerator.Generate(id);
        return MakeWonder(WonderCatalog.ProtostarDiskId, id) with { Disk = disk };
    }
}