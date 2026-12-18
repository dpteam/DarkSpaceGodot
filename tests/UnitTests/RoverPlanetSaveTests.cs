using System;
using System.Collections.Generic;
using System.IO;
using DarkSpace.Core.Data;
using DarkSpace.Core.Inventory;
using DarkSpace.Core.Rover;
using DarkSpace.Core.Rover.Planets;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты JSON биомного состояния ровера: round-trip, клампы, повреждённые данные.</summary>
public sealed class RoverPlanetSaveTests
{
    public static IEnumerable<object[]> LandableTypes
        => RoverPlanetCatalog.LandableTypes.Select(type => new object[] { type });

    [Theory]
    [MemberData(nameof(LandableTypes))]
    public void Json_RoundTrip_PreservesEveryBiomeField(PlanetType type)
    {
        RoverContext context = RoverTestKit.CreateContext(type, siteSeed: 0x1234ABCDUL);
        RoverPlanetState state = RoverPlanetState.Create(type, 0UL);
        Assert.True(RoverPlanetRules.Deploy(state, context).Success);
        Assert.True(RoverPlanetRules.InstallKit(state, RoverPlanetKit.DustFilter).Success);
        Assert.True(RoverSystem.ApplyUpgrade(state.Rover, RoverUpgrade.Drill).Success);
        Assert.True(RoverSystem.ApplyUpgrade(state.Rover, RoverUpgrade.Battery).Success);
        Assert.True(RoverSystem.AddCargo(state.Rover, ItemDefs.StoneId, 2).Success);

        RoverPlanetSaveState save = RoverPlanetSerialization.Capture(state);
        save.DustLoad01 = 0.42;
        save.BurrowDepthMeters = 0.11;
        save.BurrowCycles = 4;
        save.HazardExposureSeconds = 12.5;
        save.ElapsedSeconds = 33.25;

        RoverPlanetState restored = RoverPlanetSerialization.FromSave(save);
        string json = RoverPlanetSerialization.ToJson(restored);
        RoverPlanetState roundTripped = RoverPlanetSerialization.ReadJson(json);

        Assert.Equal(state.PlanetType, roundTripped.PlanetType);
        Assert.Equal(state.SiteSeed, roundTripped.SiteSeed);
        Assert.Equal(state.Deployed, roundTripped.Deployed);
        Assert.Equal(state.Kits, roundTripped.Kits);
        Assert.Equal(0.42, roundTripped.DustLoad01, 9);
        Assert.Equal(0.11, roundTripped.BurrowDepthMeters, 9);
        Assert.Equal(4, roundTripped.BurrowCycles);
        Assert.Equal(12.5, roundTripped.HazardExposureSeconds, 9);
        Assert.Equal(33.25, roundTripped.ElapsedSeconds, 9);
        Assert.Equal(state.Rover.Upgrades, roundTripped.Rover.Upgrades);
        Assert.Equal(state.Rover.BatteryCapacity, roundTripped.Rover.BatteryCapacity, 9);
        Assert.Equal(state.Rover.Cargo.CapacitySlots, roundTripped.Rover.Cargo.CapacitySlots);
        Assert.Equal(
            state.Rover.Cargo.CountOf(ItemDefs.StoneId),
            roundTripped.Rover.Cargo.CountOf(ItemDefs.StoneId));
        Assert.Equal(json, RoverPlanetSerialization.ToJson(roundTripped));
    }

    [Fact]
    public void Json_UsesCamelCaseSchemaAndInvariantCulture()
    {
        RoverPlanetState state = RoverPlanetState.Create(PlanetType.Exotic, 0x99UL);
        string json = RoverPlanetSerialization.ToJson(state);

        Assert.Contains("\"schemaVersion\":1", json);
        Assert.Contains("\"planetType\"", json);
        Assert.Contains("\"dustLoad01\"", json);
        Assert.Contains("\"kits\"", json);
        Assert.Contains("\"rover\"", json);
        Assert.Contains("\"planetType\":", json);
        Assert.DoesNotContain("SchemaVersion", json);
    }

    [Fact]
    public void Json_RejectsCorruptedEmptyAndUnsupportedData()
    {
        Assert.False(RoverPlanetSaveState.TryFromJson(null, out _));
        Assert.False(RoverPlanetSaveState.TryFromJson("   ", out _));
        Assert.False(RoverPlanetSerialization.TryReadJson("{ not json", out _));
        Assert.False(RoverPlanetSerialization.TryReadJson(string.Empty, out _));

        Assert.Throws<ArgumentNullException>(() => RoverPlanetSaveState.FromJson(null!));
        Assert.Throws<InvalidDataException>(() => RoverPlanetSaveState.FromJson("null"));
        Assert.Throws<InvalidDataException>(() => RoverPlanetSaveState.FromJson("{ broken"));
        Assert.False(RoverPlanetSaveState.TryFromJson("null", out _));
    }

    [Fact]
    public void Json_RejectsWrongSchemaVersionGasGiantAndMissingRover()
    {
        RoverPlanetState state = RoverPlanetState.Create(PlanetType.Rocky);
        RoverPlanetSaveState save = RoverPlanetSerialization.Capture(state);

        save.SchemaVersion = 999;
        Assert.Throws<InvalidDataException>(() => RoverPlanetSerialization.FromSave(save));

        RoverPlanetSaveState gas = RoverPlanetSerialization.Capture(state);
        gas.PlanetType = PlanetType.GasGiant;
        Assert.Throws<InvalidDataException>(() => RoverPlanetSerialization.FromSave(gas));

        RoverPlanetSaveState noRover = RoverPlanetSerialization.Capture(state);
        noRover.Rover = null;
        Assert.Throws<InvalidDataException>(() => RoverPlanetSerialization.FromSave(noRover));

        Assert.False(RoverPlanetSerialization.TryReadJson(
            RoverPlanetSaveState.ToJson(gas),
            out _));
    }

    [Fact]
    public void FromSave_ClampsOutOfRangeValues_AndMasksUnknownFlags()
    {
        RoverPlanetState source = RoverPlanetState.Create(PlanetType.Desert, 0x77UL);
        RoverPlanetSaveState save = RoverPlanetSerialization.Capture(source);
        save.DustLoad01 = 5.0;
        save.BurrowDepthMeters = -3.0;
        save.BurrowCycles = -10;
        save.HazardExposureSeconds = double.NaN;
        save.ElapsedSeconds = double.PositiveInfinity;
        save.Kits = RoverPlanetKit.All | (RoverPlanetKit)4096;

        RoverPlanetState restored = RoverPlanetSerialization.FromSave(save);

        Assert.Equal(1.0, restored.DustLoad01);
        Assert.Equal(0.0, restored.BurrowDepthMeters);
        Assert.Equal(0, restored.BurrowCycles);
        Assert.Equal(0.0, restored.HazardExposureSeconds);
        Assert.Equal(0.0, restored.ElapsedSeconds);
        Assert.Equal(RoverPlanetKit.All, restored.Kits);

        RoverPlanetSaveState deep = RoverPlanetSerialization.Capture(source);
        deep.BurrowDepthMeters = 999.0;
        RoverPlanetState clamped = RoverPlanetSerialization.FromSave(deep);
        Assert.Equal(
            RoverPlanetCatalog.Get(PlanetType.Desert).BurrowMaxDepthMeters * RoverPlanetRules.DeepAugerDepthMultiplier,
            clamped.BurrowDepthMeters,
            9);
    }

    [Fact]
    public void FromSave_RestoresDeploymentAndAllowsImmediateTick()
    {
        RoverContext context = RoverTestKit.CreateContext(PlanetType.Jungle, siteSeed: 0x4242UL);
        RoverPlanetState state = RoverPlanetState.Create(PlanetType.Jungle);
        Assert.True(RoverPlanetRules.Deploy(state, context).Success);
        var input = new RoverInput(0.6, 0.1, 0.0, true, false);
        for (int i = 0; i < 120; i++)
        {
            RoverPlanetRules.Step(state, input, RoverTestKit.Tick, context);
        }

        string json = RoverPlanetSerialization.ToJson(state);
        RoverPlanetState restored = RoverPlanetSerialization.ReadJson(json);
        Assert.True(restored.Deployed);
        Assert.True(restored.DustLoad01 > 0.0);

        RoverPlanetStepResult result = RoverPlanetRules.Step(
            restored,
            input,
            RoverTestKit.Tick,
            context);
        Assert.True(result.Valid);
        Assert.True(restored.ElapsedSeconds > state.ElapsedSeconds);
    }

    [Fact]
    public void PlanetCargoExpansion_SurvivesSaveWithoutItemLoss()
    {
        RoverContext context = RoverTestKit.CreateContext(PlanetType.Desert, siteSeed: 0xCAFEUL);
        RoverPlanetState state = RoverPlanetState.Create(PlanetType.Desert);
        Assert.True(RoverPlanetRules.Deploy(state, context).Success);
        Assert.Equal(RoverConfig.Default.BaseCargoSlots + 1, state.Rover.Cargo.CapacitySlots);

        int[] itemIds =
        {
            ItemDefs.StoneId,
            ItemDefs.IronOreId,
            ItemDefs.NickelId,
            ItemDefs.CopperId,
            ItemDefs.RareEarthMetalsId,
            ItemDefs.QuartzId,
            ItemDefs.WoodId,
            ItemDefs.FiberId,
            ItemDefs.PlantsId,
        };
        foreach (int itemId in itemIds)
        {
            InventoryResult added = RoverSystem.AddCargo(state.Rover, itemId, 1);
            Assert.True(added.Success, added.Message);
        }

        string json = RoverPlanetSerialization.ToJson(state);
        RoverPlanetState restored = RoverPlanetSerialization.ReadJson(json);

        Assert.Equal(state.Rover.Cargo.CapacitySlots, restored.Rover.Cargo.CapacitySlots);
        Assert.Equal(state.Rover.Cargo.MaxWeightKg, restored.Rover.Cargo.MaxWeightKg, 9);
        foreach (int itemId in itemIds)
        {
            Assert.Equal(1, restored.Rover.Cargo.CountOf(itemId));
        }
    }

    [Fact]
    public void Json_IsDeterministicForIdenticalStates()
    {
        RoverContext context = RoverTestKit.CreateContext(PlanetType.Ice, siteSeed: 0x5150UL);
        RoverPlanetState first = RoverPlanetState.Create(PlanetType.Ice);
        RoverPlanetState second = RoverPlanetState.Create(PlanetType.Ice);
        Assert.True(RoverPlanetRules.Deploy(first, context).Success);
        Assert.True(RoverPlanetRules.Deploy(second, context).Success);
        var input = new RoverInput(0.9, -0.2, 0.0, false, false);
        for (int i = 0; i < 240; i++)
        {
            RoverPlanetRules.Step(first, input, RoverTestKit.Tick, context);
            RoverPlanetRules.Step(second, input, RoverTestKit.Tick, context);
        }

        Assert.Equal(
            RoverPlanetSerialization.ToJson(first),
            RoverPlanetSerialization.ToJson(second));
    }

    [Fact]
    public void Capture_FailsFastOnNullState()
    {
        Assert.Throws<ArgumentNullException>(() => RoverPlanetSerialization.Capture(null!));
        Assert.Throws<ArgumentNullException>(() => RoverPlanetSerialization.ToJson(null!));
        Assert.Throws<ArgumentNullException>(() => RoverPlanetSerialization.FromSave(null!));
        Assert.Throws<ArgumentNullException>(() => RoverPlanetSaveState.ToJson(null!));
    }
}