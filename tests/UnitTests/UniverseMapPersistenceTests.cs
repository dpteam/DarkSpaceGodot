using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using DarkSpace.Core.UniverseMap;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты JSON-сохранения карты мироздания, валидации/клампов и запрещённых API.</summary>
public sealed class UniverseMapPersistenceTests
{
    private const ulong Seed = 0x51A7UL;

    [Fact]
    public void SaveState_RoundTrip_PreservesFields_AndUsesCamelCaseInvariantJson()
    {
        var map = new UniverseMap(Seed);
        UniverseNode star = map.GetSystem(0, 0)!;
        UniverseNode target = map.GetChildren(map.GetChildren(star)[0])[3];
        UniverseRoutePlan plan = UniverseRoutePlanner.Plan(map, star.Id, target.Id, TravelCapabilityCatalog.LightCheat);
        UniverseRoute route = plan.Route!;

        UniverseMapSaveState state = UniverseMapSaveState.Capture(
            map,
            TravelCapabilityCatalog.LightCheat,
            star.Id,
            route,
            new[] { map.Root.Id, star.Id, target.Id, map.GetGalaxy(0)!.Id });

        string json;
        CultureInfo original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("ru-RU");
            json = UniverseMapSaveState.ToJson(state);
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }

        Assert.Contains("\"schemaVersion\":1", json);
        Assert.Contains("\"worldSeed\"", json);
        Assert.Contains("\"currentNodeId\"", json);
        Assert.Contains("\"discoveredNodeIds\"", json);
        Assert.Contains("\"capability\"", json);
        Assert.Contains("\"lastRoute\"", json);
        Assert.Contains("\"visibleRadiusLy\":1500.0", json);
        Assert.DoesNotContain("\"SchemaVersion\"", json);
        Assert.DoesNotContain("0,5", json);
        Assert.Contains("0.5", json);

        UniverseMapSaveState parsed = UniverseMapSaveState.FromJson(json);
        UniverseMapSaveState normalized = parsed.Normalize(map, out UniverseMapSaveReport report);
        Assert.Equal(0, report.DroppedNodeIds);
        Assert.Equal(0, report.DuplicateNodeIds);
        Assert.False(report.SchemaVersionClamped);
        Assert.False(report.CapabilityReset);
        Assert.False(report.LastRouteDropped);
        Assert.False(report.VisibleRadiusClamped);

        Assert.Equal(Seed, normalized.WorldSeed);
        Assert.Equal(star.Id, normalized.CurrentNodeId);
        Assert.Equal(new[] { map.Root.Id, star.Id, target.Id, map.GetGalaxy(0)!.Id }, normalized.DiscoveredNodeIds);
        Assert.NotNull(normalized.Capability);
        Assert.Equal(JumpTech.PartialLightCheat, normalized.Capability!.Tech);
        Assert.Equal(2.5, normalized.Capability.PathShortening);
        Assert.NotNull(normalized.LastRoute);
        Assert.Equal(route.FromId, normalized.LastRoute!.FromId);
        Assert.Equal(route.ToId, normalized.LastRoute.ToId);
        Assert.Equal(route.Scope, normalized.LastRoute.Scope);
        Assert.Equal(route.RequiredTech, normalized.LastRoute.RequiredTech);
        Assert.Equal(route.DistanceLy, normalized.LastRoute.DistanceLy, 9);
        Assert.Equal(route.JumpCount, normalized.LastRoute.JumpCount);
        Assert.Equal(route.FuelCost, normalized.LastRoute.FuelCost, 9);
        Assert.Equal(route.EtaSeconds, normalized.LastRoute.EtaSeconds, 9);
        Assert.Equal(route.Risk, normalized.LastRoute.Risk, 12);
        Assert.Equal(route.Legs.Count, normalized.LastRoute.Legs.Count);

        Assert.Equal(json, UniverseMapSaveState.ToJson(normalized));
        Assert.Equal(json, UniverseMapSaveState.ToJson(UniverseMapSaveState.FromJson(json)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("{")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("\"text\"")]
    [InlineData("{\"schemaVersion\":\"abc\"}")]
    [InlineData("{\"schemaVersion\":2,\"worldSeed\":1}")]
    [InlineData("{\"schemaVersion\":99}")]
    public void FromJson_RejectsBrokenOrFutureData(string json)
    {
        Assert.Throws<InvalidDataException>(() => UniverseMapSaveState.FromJson(json));
    }

    [Fact]
    public void FromJson_RejectsNull()
    {
        Assert.Throws<ArgumentNullException>(() => UniverseMapSaveState.FromJson(null!));
        Assert.Throws<ArgumentNullException>(() => UniverseMapSaveState.ToJson(null!));
    }

    [Fact]
    public void Normalize_ClampsSchemaDropsInvalidAndUnknownIds_AndDeduplicates()
    {
        var map = new UniverseMap(Seed);
        var state = new UniverseMapSaveState
        {
            SchemaVersion = 99,
            WorldSeed = Seed,
            CurrentNodeId = "u/c99",
            DiscoveredNodeIds = new List<string>
            {
                "u",
                "u",
                " u ",
                "bad-id",
                "",
                "u/c99/g0/x0",
                "u/c0/g0/x99",
                "u/c0/g0/x0/s0",
                new string('x', UniverseMapSaveState.MaxNodeIdLength + 1),
            },
            Capability = null,
            VisibleRadiusLy = -50.0,
            LastRoute = new UniverseRouteSaveData
            {
                FromId = "u/c0/g0/x0/s0",
                ToId = "u/c0/g0/x0/s99999",
            },
        };

        UniverseMapSaveState normalized = state.Normalize(map, out UniverseMapSaveReport report);
        Assert.True(report.SchemaVersionClamped);
        Assert.Equal(UniverseMapSaveState.CurrentSchemaVersion, normalized.SchemaVersion);
        Assert.Null(normalized.CurrentNodeId);
        Assert.Equal(6, report.DroppedNodeIds);
        Assert.Equal(2, report.DuplicateNodeIds);
        Assert.Equal(new[] { "u", "u/c0/g0/x0/s0" }, normalized.DiscoveredNodeIds);
        Assert.True(report.CapabilityReset);
        Assert.Equal(TravelCapabilityCatalog.Starter, normalized.Capability);
        Assert.True(report.LastRouteDropped);
        Assert.Null(normalized.LastRoute);
        Assert.True(report.VisibleRadiusClamped);
        Assert.Equal(0.001, normalized.VisibleRadiusLy);

        // Исходное состояние не мутируется.
        Assert.Equal(99, state.SchemaVersion);
        Assert.Equal("u/c99", state.CurrentNodeId);
    }

    [Fact]
    public void Normalize_ClampsDiscoveredNodeCap_WithoutMap()
    {
        var state = new UniverseMapSaveState
        {
            SchemaVersion = 0,
            DiscoveredNodeIds = new List<string>(),
        };
        for (int i = 0; i < UniverseMapSaveState.MaxDiscoveredNodes + 5; i++)
        {
            state.DiscoveredNodeIds.Add(string.Create(CultureInfo.InvariantCulture, $"u/c0/g0/x{i % 256}/s{i}"));
        }

        UniverseMapSaveState normalized = state.Normalize(null, out UniverseMapSaveReport report);
        Assert.Equal(1, normalized.SchemaVersion);
        Assert.True(report.SchemaVersionClamped);
        Assert.Equal(UniverseMapSaveState.MaxDiscoveredNodes, normalized.DiscoveredNodeIds.Count);
        Assert.Equal(5, report.DroppedNodeIds);
        Assert.Equal(0, report.DuplicateNodeIds);
    }

    [Fact]
    public void Normalize_ResetsBrokenCapability_AndClampsRouteNumbers()
    {
        var map = new UniverseMap(Seed);
        var state = new UniverseMapSaveState
        {
            Capability = new TravelCapability { Tech = (JumpTech)77 },
            VisibleRadiusLy = 1e15,
            LastRoute = new UniverseRouteSaveData
            {
                FromId = "u/c0/g0/x0/s0",
                ToId = "u/c0/g0/x0/s1",
                Scope = UniverseRouteScope.SameGalaxy,
                RequiredTech = JumpTech.Standard,
                DistanceLy = -5.0,
                JumpCount = -3,
                FuelCost = -1.0,
                EtaSeconds = -2.0,
                Risk = 5.0,
                Legs = new List<UniverseRouteLegSaveData>
                {
                    new() { FromId = "u/c0/g0/x0/s0", ToId = "u/c0/g0/x0/s1", Kind = UniverseRouteLegKind.Interstellar, DistanceLy = -1.0, Jumps = -2, EtaSeconds = -3.0 },
                    new() { FromId = "bad", ToId = "u/c0/g0/x0/s1", Kind = UniverseRouteLegKind.Interstellar },
                    new() { FromId = "u/c0/g0/x0/s0", ToId = "u/c0/g0/x0/s1", Kind = (UniverseRouteLegKind)99 },
                },
            },
        };

        UniverseMapSaveState normalized = state.Normalize(map, out UniverseMapSaveReport report);
        Assert.True(report.CapabilityReset);
        Assert.Equal(TravelCapabilityCatalog.Starter.Tech, normalized.Capability!.Tech);
        Assert.True(report.VisibleRadiusClamped);
        Assert.Equal(UniverseMapConfig.UniverseRadiusLy, normalized.VisibleRadiusLy);
        Assert.False(report.LastRouteDropped);
        UniverseRouteSaveData route = normalized.LastRoute!;
        Assert.Equal(0.0, route.DistanceLy);
        Assert.Equal(0, route.JumpCount);
        Assert.Equal(0.0, route.FuelCost);
        Assert.Equal(0.0, route.EtaSeconds);
        Assert.Equal(1.0, route.Risk);
        Assert.Single(route.Legs);
        Assert.Equal(0.0, route.Legs[0].DistanceLy);
        Assert.Equal(0, route.Legs[0].Jumps);
        Assert.Equal(0.0, route.Legs[0].EtaSeconds);

        var badEnums = new UniverseMapSaveState
        {
            LastRoute = new UniverseRouteSaveData
            {
                FromId = "u/c0/g0/x0/s0",
                ToId = "u/c0/g0/x0/s1",
                Scope = (UniverseRouteScope)42,
                RequiredTech = JumpTech.Standard,
            },
        };
        UniverseMapSaveState badNormalized = badEnums.Normalize(map, out UniverseMapSaveReport badReport);
        Assert.True(badReport.LastRouteDropped);
        Assert.Null(badNormalized.LastRoute);
    }

    [Fact]
    public void TravelCapability_JsonRoundTrip_AndBrokenData()
    {
        foreach (TravelCapability capability in new[]
        {
            TravelCapabilityCatalog.Starter,
            TravelCapabilityCatalog.LightCheat,
            TravelCapabilityCatalog.PhysicsHack,
        })
        {
            string json = capability.ToJson();
            TravelCapability restored = TravelCapability.FromJson(json);
            Assert.Equal(capability.Normalized().Tech, restored.Tech);
            Assert.Equal(capability.Normalized().JumpRangeLy, restored.JumpRangeLy);
            Assert.Equal(capability.Normalized().FuelCapacity, restored.FuelCapacity);
            Assert.Equal(capability.Normalized().PathShortening, restored.PathShortening);
            Assert.Equal(capability.Normalized().SpeedC, restored.SpeedC);
            Assert.Equal(json, restored.ToJson());
            Assert.Equal(json, TravelCapability.FromJson(json).ToJson());
        }

        Assert.Contains("\"pathShortening\":2.5", TravelCapabilityCatalog.LightCheat.ToJson());
        Assert.DoesNotContain("2,5", TravelCapabilityCatalog.LightCheat.ToJson());

        Assert.Throws<ArgumentNullException>(() => TravelCapability.FromJson(null!));
        foreach (string broken in new[] { "", "  ", "{", "null", "[]", "{\"tech\":\"abc\"}", "{\"tech\":99}", "{\"schemaVersion\":99}" })
        {
            Assert.Throws<InvalidDataException>(() => TravelCapability.FromJson(broken));
        }

        TravelCapability clamped = TravelCapability.FromJson("{\"tech\":0,\"speedC\":9,\"pathShortening\":9,\"fuelCapacity\":-4}");
        Assert.Equal(1.0, clamped.SpeedC);
        Assert.Equal(TravelCapability.MaxPathShortening, clamped.PathShortening);
        Assert.Equal(0.0, clamped.FuelCapacity);
    }

    [Fact]
    public void SaveState_CaptureValidatesArguments()
    {
        var map = new UniverseMap(Seed);
        Assert.Throws<ArgumentNullException>(() => UniverseMapSaveState.Capture(null!, TravelCapabilityCatalog.Starter));
        Assert.Throws<ArgumentNullException>(() => UniverseMapSaveState.Capture(map, null!));

        UniverseMapSaveState state = UniverseMapSaveState.Capture(map, TravelCapabilityCatalog.Starter);
        Assert.Equal("u", state.CurrentNodeId);
        Assert.Empty(state.DiscoveredNodeIds);
        Assert.Null(state.LastRoute);
        Assert.Equal(UniverseMapSaveState.CurrentSchemaVersion, state.SchemaVersion);
    }

    [Fact]
    public void UniverseMapSources_DoNotUseForbiddenApis()
    {
        string? root = FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root), "Не найден корень репозитория (DarkSpace.sln).");
        string dir = Path.Combine(root!, "src", "Core", "UniverseMap");
        string[] files = Directory.GetFiles(dir, "*.cs");
        Assert.NotEmpty(files);

        string[] forbidden =
        {
            "DateTime.Now",
            "DateTime.UtcNow",
            "DateTimeOffset.Now",
            "DateTimeOffset.UtcNow",
            "System.Random",
            "new Random(",
            "Random.Shared",
            "Guid.NewGuid",
            "GetHashCode",
            "HashCode.Combine",
            "Godot",
            "Console.WriteLine",
        };
        foreach (string file in files)
        {
            string text = File.ReadAllText(file);
            foreach (string token in forbidden)
            {
                Assert.DoesNotContain(token, text, StringComparison.Ordinal);
            }
        }
    }

    private static string? FindRepoRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "DarkSpace.sln")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        return null;
    }
}
