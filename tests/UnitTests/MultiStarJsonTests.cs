using System;
using System.IO;
using System.Text.Json;
using DarkSpace.Core.Systems.MultiStar;
using Xunit;

namespace DarkSpace.Tests.Unit;

public sealed class MultiStarJsonTests
{
    [Fact]
    public void Config_JsonRoundTrip_PreservesFieldsAndSchemaOne()
    {
        var config = new MultiStarConfig
        {
            WorldSeed = 0xDEADBEEFCAFEBABEUL,
            SystemIndex = 42,
            ForcedStarCount = 5,
            ForcedHierarchy = MultiStarHierarchyKind.QuintuplePairPlusTrinary,
        };
        string json = MultiStarJson.SerializeConfig(config);
        Assert.Contains("\"schemaVersion\":1", json, StringComparison.Ordinal);
        Assert.Contains("\"worldSeed\":", json, StringComparison.Ordinal);
        Assert.Contains("\"systemIndex\":42", json, StringComparison.Ordinal);
        Assert.Contains("QuintuplePairPlusTrinary", json, StringComparison.Ordinal);
        Assert.Equal(json, MultiStarJson.SerializeConfig(config));

        MultiStarConfig restored = MultiStarJson.DeserializeConfig(json);
        Assert.Equal(MultiStarConfig.CurrentSchemaVersion, restored.SchemaVersion);
        Assert.Equal(config.WorldSeed, restored.WorldSeed);
        Assert.Equal(config.SystemIndex, restored.SystemIndex);
        Assert.Equal(config.ForcedStarCount, restored.ForcedStarCount);
        Assert.Equal(config.ForcedHierarchy, restored.ForcedHierarchy);

        MultiStarConfig defaults = MultiStarJson.DeserializeConfig("{\"worldSeed\":7,\"systemIndex\":3}");
        Assert.Equal(1, defaults.SchemaVersion);
        Assert.Equal(7UL, defaults.WorldSeed);
        Assert.Equal(3, defaults.SystemIndex);
        Assert.Null(defaults.ForcedStarCount);
        Assert.Null(defaults.ForcedHierarchy);
    }

    [Fact]
    public void State_JsonRoundTrip_PreservesSystemAndSelection()
    {
        MultiStarSystem system = MultiStarGenerator.Generate(new MultiStarConfig
        {
            WorldSeed = 777UL,
            SystemIndex = 3,
            ForcedHierarchy = MultiStarHierarchyKind.QuadrupleDoublePair,
        });
        var state = new MultiStarState
        {
            WorldSeed = 777UL,
            SystemIndex = 3,
            SelectedStarIndex = 2,
            SelectedTab = 2,
            SelectedZoneIndex = 1,
            SimTimeSeconds = 12345.5,
        };
        state.SetSystem(system);
        state.SelectedStarIndex = 2;
        state.SelectedTab = 2;
        state.SelectedZoneIndex = 1;
        state.SimTimeSeconds = 12345.5;
        state.MarkVisited(2);
        Assert.Equal(new[] { 0, 2 }, state.VisitedStarIndices);

        string json = MultiStarJson.SerializeState(state);
        Assert.False(state.Clamped);
        Assert.Contains("\"schemaVersion\":1", json, StringComparison.Ordinal);
        Assert.Contains("\"selectedStarIndex\":2", json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"hierarchyNotation\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"starCount\"", json, StringComparison.Ordinal);
        Assert.Equal(json, MultiStarJson.SerializeState(state));

        MultiStarState restored = MultiStarJson.DeserializeState(json);
        Assert.Equal(1, restored.SchemaVersion);
        Assert.Equal(777UL, restored.WorldSeed);
        Assert.Equal(3, restored.SystemIndex);
        Assert.Equal(2, restored.SelectedStarIndex);
        Assert.Equal(2, restored.SelectedTab);
        Assert.Equal(1, restored.SelectedZoneIndex);
        Assert.Equal(12345.5, restored.SimTimeSeconds, 9);
        Assert.Equal(new[] { 0, 2 }, restored.VisitedStarIndices);
        Assert.False(restored.Clamped);
        Assert.NotNull(restored.System);
        Assert.Equal(system.StarCount, restored.System!.Stars.Count);
        Assert.Equal(system.Orbits.Count, restored.System.Orbits.Count);
        Assert.Equal(system.Zones.Count, restored.System.Zones.Count);
        Assert.Equal(system.HierarchyKind, restored.System.HierarchyKind);
        Assert.Equal(system.HierarchyNotation, restored.System.HierarchyNotation);
        Assert.Equal(system.TotalMassSolar, restored.System.TotalMassSolar, 10);
        Assert.Equal(system.TotalLuminositySolar, restored.System.TotalLuminositySolar, 10);
        for (int i = 0; i < system.Stars.Count; i++)
        {
            Assert.Equal(system.Stars[i].Id, restored.System.Stars[i].Id);
            Assert.Equal(system.Stars[i].MassSolar, restored.System.Stars[i].MassSolar);
            Assert.Equal(system.Stars[i].RadiusSolar, restored.System.Stars[i].RadiusSolar);
            Assert.Equal(system.Stars[i].LuminositySolar, restored.System.Stars[i].LuminositySolar);
            Assert.Equal(system.Stars[i].ColorRgb, restored.System.Stars[i].ColorRgb);
        }

        for (int i = 0; i < system.Orbits.Count; i++)
        {
            Assert.Equal(system.Orbits[i].Id, restored.System.Orbits[i].Id);
            Assert.Equal(system.Orbits[i].ParentOrbitIndex, restored.System.Orbits[i].ParentOrbitIndex);
            Assert.Equal(system.Orbits[i].PrimaryIsStar, restored.System.Orbits[i].PrimaryIsStar);
            Assert.Equal(system.Orbits[i].SecondaryIndex, restored.System.Orbits[i].SecondaryIndex);
            Assert.Equal(system.Orbits[i].SemiMajorAxisAu, restored.System.Orbits[i].SemiMajorAxisAu);
            Assert.Equal(system.Orbits[i].Eccentricity, restored.System.Orbits[i].Eccentricity);
            Assert.Equal(system.Orbits[i].PeriodYears, restored.System.Orbits[i].PeriodYears);
            Assert.Equal(system.Orbits[i].InclinationRadians, restored.System.Orbits[i].InclinationRadians);
            Assert.Equal(system.Orbits[i].PrimaryMassSolar, restored.System.Orbits[i].PrimaryMassSolar);
            Assert.Equal(system.Orbits[i].IsEclipsingCandidate, restored.System.Orbits[i].IsEclipsingCandidate);
        }

        for (int i = 0; i < system.Zones.Count; i++)
        {
            Assert.Equal(system.Zones[i].Id, restored.System.Zones[i].Id);
            Assert.Equal(system.Zones[i].Kind, restored.System.Zones[i].Kind);
            Assert.Equal(system.Zones[i].HabitableZoneInnerAu, restored.System.Zones[i].HabitableZoneInnerAu);
            Assert.Equal(system.Zones[i].HabitableZoneOuterAu, restored.System.Zones[i].HabitableZoneOuterAu);
            Assert.Equal(system.Zones[i].HabitableZoneFullyStable, restored.System.Zones[i].HabitableZoneFullyStable);
        }
    }

    [Fact]
    public void System_JsonRoundTrip_AndComputedPropertiesIgnored()
    {
        MultiStarSystem system = MultiStarGenerator.Generate(909UL, 8, forcedStarCount: 3);
        string json = MultiStarJson.SerializeSystem(system);
        Assert.DoesNotContain("starCount", json, StringComparison.Ordinal);
        Assert.DoesNotContain("hierarchyNotation", json, StringComparison.Ordinal);
        Assert.DoesNotContain("rootOrbit", json, StringComparison.Ordinal);
        Assert.DoesNotContain("periodSeconds", json, StringComparison.Ordinal);
        MultiStarSystem restored = MultiStarJson.DeserializeSystem(json);
        Assert.Equal(MultiStarJson.SerializeSystem(system), MultiStarJson.SerializeSystem(restored));
        Assert.Equal(system.HierarchyNotation, restored.HierarchyNotation);
    }

    [Fact]
    public void State_Normalize_ClampsAndMarksClamped()
    {
        MultiStarSystem system = MultiStarGenerator.Generate(5UL, 2, forcedStarCount: 4);
        var state = new MultiStarState
        {
            System = system,
            SelectedStarIndex = 99,
            SelectedTab = 99,
            SelectedZoneIndex = 99,
            SimTimeSeconds = -5.0,
            VisitedStarIndices = { 99, -1, 1, 1 },
        };
        state.Normalize();
        Assert.True(state.Clamped);
        Assert.Equal(system.Stars.Count - 1, state.SelectedStarIndex);
        Assert.Equal(MultiStarState.MaxTabIndex, state.SelectedTab);
        Assert.Equal(system.Zones.Count - 1, state.SelectedZoneIndex);
        Assert.Equal(0.0, state.SimTimeSeconds);
        Assert.Equal(new[] { 1 }, state.VisitedStarIndices);

        var negative = new MultiStarState { System = system, SelectedStarIndex = -5, SelectedTab = -2, SelectedZoneIndex = -9, SimTimeSeconds = double.NaN };
        negative.Normalize();
        Assert.True(negative.Clamped);
        Assert.Equal(0, negative.SelectedStarIndex);
        Assert.Equal(0, negative.SelectedTab);
        Assert.Equal(-1, negative.SelectedZoneIndex);
        Assert.Equal(0.0, negative.SimTimeSeconds);

        var fresh = new MultiStarState();
        fresh.Normalize();
        Assert.False(fresh.Clamped);
        Assert.Equal(0, fresh.SelectedStarIndex);
        Assert.Equal(-1, fresh.SelectedZoneIndex);

        var withoutSystem = new MultiStarState { SelectedStarIndex = 3, SelectedZoneIndex = 4, VisitedStarIndices = { 1 } };
        withoutSystem.Normalize();
        Assert.True(withoutSystem.Clamped);
        Assert.Equal(0, withoutSystem.SelectedStarIndex);
        Assert.Equal(-1, withoutSystem.SelectedZoneIndex);
        Assert.Empty(withoutSystem.VisitedStarIndices);
    }

    [Fact]
    public void Deserialization_InvalidJsonAndUnsupportedSchemaThrow()
    {
        Assert.Throws<JsonException>(() => MultiStarJson.DeserializeConfig(string.Empty));
        Assert.Throws<JsonException>(() => MultiStarJson.DeserializeConfig("{bad"));
        Assert.Throws<JsonException>(() => MultiStarJson.DeserializeConfig("null"));
        Assert.Throws<JsonException>(() => MultiStarJson.DeserializeState(""));
        Assert.Throws<JsonException>(() => MultiStarJson.DeserializeState("{"));
        Assert.Throws<JsonException>(() => MultiStarJson.DeserializeState("null"));
        Assert.Throws<JsonException>(() => MultiStarJson.DeserializeSystem(""));
        Assert.Throws<JsonException>(() => MultiStarJson.DeserializeSystem("null"));

        string configV2 = MultiStarJson.SerializeConfig(MultiStarConfig.Create(1UL, 0)).Replace("\"schemaVersion\":1", "\"schemaVersion\":2", StringComparison.Ordinal);
        Assert.Throws<InvalidDataException>(() => MultiStarJson.DeserializeConfig(configV2));

        var state = new MultiStarState { WorldSeed = 1UL, SystemIndex = 0 };
        string stateV2 = MultiStarJson.SerializeState(state).Replace("\"schemaVersion\":1", "\"schemaVersion\":2", StringComparison.Ordinal);
        Assert.Throws<InvalidDataException>(() => MultiStarJson.DeserializeState(stateV2));
    }

    [Fact]
    public void GenerateAndConfig_InvalidInputsThrow()
    {
        Assert.Throws<ArgumentNullException>(() => MultiStarGenerator.Generate((MultiStarConfig)null!));
        Assert.Throws<ArgumentNullException>(() => MultiStarJson.SerializeConfig(null!));
        Assert.Throws<ArgumentNullException>(() => MultiStarJson.SerializeState(null!));
        Assert.Throws<ArgumentNullException>(() => MultiStarJson.SerializeSystem(null!));

        var negativeIndex = new MultiStarConfig { WorldSeed = 1UL, SystemIndex = -1 };
        Assert.Throws<ArgumentOutOfRangeException>(() => negativeIndex.Validate());
        Assert.Throws<ArgumentOutOfRangeException>(() => MultiStarGenerator.Generate(negativeIndex));
        Assert.Throws<ArgumentOutOfRangeException>(() => MultiStarGenerator.Generate(1UL, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => MultiStarJson.SerializeConfig(negativeIndex));

        Assert.Throws<ArgumentOutOfRangeException>(() => new MultiStarConfig { WorldSeed = 1UL, SystemIndex = 0, ForcedStarCount = 1 }.Validate());
        Assert.Throws<ArgumentOutOfRangeException>(() => new MultiStarConfig { WorldSeed = 1UL, SystemIndex = 0, ForcedStarCount = 6 }.Validate());
        Assert.Throws<ArgumentOutOfRangeException>(() => MultiStarGenerator.Generate(1UL, 0, forcedStarCount: 7));

        var mismatched = new MultiStarConfig
        {
            WorldSeed = 1UL,
            SystemIndex = 0,
            ForcedStarCount = 3,
            ForcedHierarchy = MultiStarHierarchyKind.Binary,
        };
        Assert.Throws<ArgumentException>(() => mismatched.Validate());
        Assert.Throws<ArgumentException>(() => MultiStarGenerator.Generate(mismatched));

        var unknownHierarchy = new MultiStarConfig
        {
            WorldSeed = 1UL,
            SystemIndex = 0,
            ForcedHierarchy = (MultiStarHierarchyKind)99,
        };
        Assert.Throws<ArgumentException>(() => unknownHierarchy.Validate());
        Assert.Throws<ArgumentException>(() => MultiStarGenerator.Generate(unknownHierarchy));

        var badSchema = new MultiStarConfig { SchemaVersion = 2, WorldSeed = 1UL, SystemIndex = 0 };
        Assert.Throws<InvalidOperationException>(() => badSchema.Validate());
        Assert.Throws<InvalidOperationException>(() => MultiStarGenerator.Generate(badSchema));
        Assert.Throws<InvalidOperationException>(() => MultiStarJson.SerializeConfig(badSchema));
    }
}
