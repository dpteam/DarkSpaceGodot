using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using DarkSpace.Core.Data;
using DarkSpace.Core.Inventory;
using DarkSpace.Core.Rover;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты JSON-сохранения ровера, валидации и устойчивости к повреждённым данным.</summary>
public sealed class RoverPersistenceTests
{
    [Fact]
    public void SaveJson_RoundTrip_PreservesStateCargoAndDeterminism()
    {
        RoverConfig config = RoverConfig.Default;
        RoverContext context = RoverTestKit.CreateContext(PlanetType.Desert, planetSeed: 4242UL, siteSeed: 0x777UL);
        RoverState state = RoverSystem.CreateState(config);
        Assert.True(RoverSystem.ApplyUpgrade(state, RoverUpgrade.CargoRack, config).Success);
        Assert.True(RoverSystem.ApplyUpgrade(state, RoverUpgrade.Battery, config).Success);
        Assert.True(RoverSystem.ApplyUpgrade(state, RoverUpgrade.Headlights, config).Success);
        Assert.True(RoverSystem.ApplyUpgrade(state, RoverUpgrade.Tires, config).Success);
        Assert.True(RoverSystem.ApplyUpgrade(state, RoverUpgrade.Drill, config).Success);
        Assert.True(RoverSystem.AddCargo(state, ItemDefs.StoneId, 7).Success);
        Assert.True(RoverSystem.AddCargo(state, ItemDefs.IronOreId, 3).Success);
        Assert.True(RoverSystem.AddCargo(state, ItemDefs.MultitoolMkIIId, 1, durabilityPercent: 42, energy: 77).Success);
        state.DrillDurabilityPercent = 64.5;
        state.HullPercent = 88.25;
        state.Condition = RoverCondition.Normal;

        var throttle = new RoverInput(0.7, 0.3, 0.0, true, false);
        RoverTestKit.StepMany(state, throttle, context, 120, RoverTestKit.Tick, config);
        state.DrillProgressSeconds = 0.4;

        string json = RoverSystem.ToJson(state, config);
        Assert.Contains("\"schemaVersion\":1", json);
        Assert.Contains("\"batteryCharge\"", json);
        Assert.Contains("\"cargo\"", json);
        Assert.Contains("\"upgrades\"", json);

        RoverState restored = RoverSystem.ReadJson(json, config);
        Assert.Equal(state.X, restored.X);
        Assert.Equal(state.Z, restored.Z);
        Assert.Equal(state.Y, restored.Y);
        Assert.Equal(state.HeadingDeg, restored.HeadingDeg);
        Assert.Equal(state.SpeedKmH, restored.SpeedKmH);
        Assert.Equal(state.PitchDeg, restored.PitchDeg);
        Assert.Equal(state.RollDeg, restored.RollDeg);
        Assert.Equal(state.BatteryCharge, restored.BatteryCharge);
        Assert.Equal(state.BatteryCapacity, restored.BatteryCapacity);
        Assert.Equal(state.HullPercent, restored.HullPercent);
        Assert.Equal(state.DrillDurabilityPercent, restored.DrillDurabilityPercent);
        Assert.Equal(state.ToolEnergy, restored.ToolEnergy);
        Assert.Equal(state.ToolEnergyMax, restored.ToolEnergyMax);
        Assert.Equal(state.Upgrades, restored.Upgrades);
        Assert.Equal(state.Condition, restored.Condition);
        Assert.Equal(state.DrillCycleCount, restored.DrillCycleCount);
        Assert.Equal(state.DrillProgressSeconds, restored.DrillProgressSeconds);
        Assert.Equal(state.HeadlightsOn, restored.HeadlightsOn);
        Assert.Equal(16, restored.CargoSlots);
        Assert.Equal(100.0, restored.Cargo.MaxWeightKg);
        Assert.Equal(RoverTestKit.CargoCount(state, ItemDefs.StoneId), RoverTestKit.CargoCount(restored, ItemDefs.StoneId));
        Assert.Equal(RoverTestKit.CargoCount(state, ItemDefs.IronOreId), RoverTestKit.CargoCount(restored, ItemDefs.IronOreId));
        int stateToolSlot = state.Cargo.FindSlot(ItemDefs.MultitoolMkIIId);
        int restoredToolSlot = restored.Cargo.FindSlot(ItemDefs.MultitoolMkIIId);
        Assert.Equal(stateToolSlot, restoredToolSlot);
        Assert.Equal(42, restored.Cargo.GetSlot(restoredToolSlot)!.DurabilityPercent);
        Assert.Equal(77, restored.Cargo.GetSlot(restoredToolSlot)!.Energy);

        Assert.Equal(json, RoverSystem.ToJson(restored, config));

        var input = new RoverInput(0.6, -0.2, 0.0, true, false);
        RoverTestKit.StepMany(state, input, context, 60, RoverTestKit.Tick, config);
        RoverTestKit.StepMany(restored, input, context, 60, RoverTestKit.Tick, config);
        Assert.Equal(RoverSystem.ToJson(state, config), RoverSystem.ToJson(restored, config));

        bool parsed = RoverSystem.TryReadJson(json, out RoverState? maybe, config);
        Assert.True(parsed);
        Assert.NotNull(maybe);
    }

    [Fact]
    public void Save_InvalidJsonAndSchema_ThrowsOrReturnsFalse()
    {
        RoverConfig config = RoverConfig.Default;
        string[] broken =
        {
            "",
            "   ",
            "{",
            "null",
            "[]",
            "\"just a string\"",
            "{\"schemaVersion\":1,\"x\":\"not-a-number\"}",
        };

        foreach (string json in broken)
        {
            Assert.False(RoverSystem.TryReadJson(json, out _, config));
        }

        Assert.Throws<InvalidDataException>(() => RoverSystem.ReadJson("{", config));
        Assert.Throws<InvalidDataException>(() => RoverSystem.ReadJson("null", config));
        Assert.Throws<InvalidDataException>(() => RoverSystem.ReadJson(string.Empty, config));
        Assert.Throws<InvalidDataException>(() => RoverSystem.ReadJson("{\"schemaVersion\":0}", config));
        Assert.Throws<InvalidDataException>(() => RoverSystem.ReadJson("{\"schemaVersion\":99}", config));
        Assert.Throws<ArgumentNullException>(() => RoverSystem.ReadJson(null!, config));
        Assert.Throws<ArgumentNullException>(() => RoverSystem.CaptureSave(null!));
        Assert.Throws<ArgumentNullException>(() => RoverSystem.FromSave(null!, config));
        Assert.False(RoverSystem.TryReadJson(null, out _));
        Assert.False(RoverSaveState.TryFromJson("[]", out _));
        Assert.False(RoverSaveState.TryFromJson(null, out _));
    }

    [Fact]
    public void Save_ClampsAndSanitizesCorruptedFields()
    {
        RoverConfig config = RoverConfig.Default;
        var dto = new RoverSaveState
        {
            SchemaVersion = RoverSaveState.CurrentSchemaVersion,
            X = 9999.0,
            Z = 9999.0,
            Y = double.NaN,
            HeadingDeg = -45.0,
            SpeedKmH = 99999.0,
            PitchDeg = 500.0,
            RollDeg = -500.0,
            BatteryCharge = 99999.0,
            BatteryCapacity = 1.0,
            HullPercent = 500.0,
            DrillDurabilityPercent = -20.0,
            ToolEnergy = 999.0,
            ToolEnergyMax = 999.0,
            Upgrades = RoverUpgrade.Battery | (RoverUpgrade)4096,
            Condition = (RoverCondition)123,
            DrillProgressSeconds = 999.0,
            DrillCycleCount = -5,
            StuckTimerSeconds = -10.0,
            HeadlightsOn = true,
            Cargo = new ContainerSaveData
            {
                CapacitySlots = 8,
                MaxWeightKg = 60.0,
                Slots = new List<StackSaveData?>
                {
                    new StackSaveData { ItemId = 999, Count = 5 }, // неизвестный предмет
                    new StackSaveData { ItemId = ItemDefs.StoneId, Count = 999, DurabilityPercent = -50, Energy = 500, GiftId = 7, ExtraWeightKg = 50.0 },
                    new StackSaveData { ItemId = ItemDefs.GiftBoxId, Count = 5, DurabilityPercent = 150, Energy = 50, GiftId = 9, ExtraWeightKg = 1.5 },
                    null,
                    new StackSaveData { ItemId = ItemDefs.IronOreId, Count = 50, DurabilityPercent = 100 }, // 60 кг не влезет после камней
                    new StackSaveData { ItemId = ItemDefs.WoodId, Count = 0 },
                },
            },
        };

        RoverState state = RoverSystem.FromSave(dto, config);

        RoverTestKit.Close(config.SiteRadiusKm, state.DistanceFromShipKm, 1e-9);
        Assert.Equal(0.0, state.Y);
        Assert.Equal(315.0, state.HeadingDeg);
        Assert.Equal(config.MaxForwardSpeedKmH * 2.0, state.SpeedKmH);
        Assert.Equal(90.0, state.PitchDeg);
        Assert.Equal(-90.0, state.RollDeg);
        Assert.Equal(config.GetBatteryCapacity(RoverUpgrade.Battery), state.BatteryCapacity);
        Assert.Equal(state.BatteryCapacity, state.BatteryCharge);
        Assert.Equal(100.0, state.HullPercent);
        Assert.Equal(0.0, state.DrillDurabilityPercent);
        Assert.Equal(0.0, state.ToolEnergyMax);
        Assert.Equal(0.0, state.ToolEnergy);
        Assert.True(state.HasUpgrade(RoverUpgrade.Battery));
        Assert.False(state.HasUpgrade(RoverUpgrade.Drill));
        Assert.Equal(RoverUpgrade.Battery, state.Upgrades);
        Assert.Equal(0.0, state.DrillProgressSeconds);
        Assert.Equal(0, state.DrillCycleCount);
        Assert.Equal(0.0, state.StuckTimerSeconds);

        int stoneSlot = state.Cargo.FindSlot(ItemDefs.StoneId);
        Assert.True(stoneSlot >= 0);
        ItemStack stone = state.Cargo.GetSlot(stoneSlot)!;
        Assert.Equal(50, stone.Count); // кламп по StackMax
        Assert.Equal(0, stone.DurabilityPercent);
        Assert.Equal(0, stone.Energy);
        Assert.Equal(0, stone.GiftId);
        Assert.Equal(0.0, stone.ExtraWeightKg);
        int giftSlot = state.Cargo.FindSlot(ItemDefs.GiftBoxId);
        Assert.True(giftSlot >= 0);
        ItemStack gift = state.Cargo.GetSlot(giftSlot)!;
        Assert.Equal(1, gift.Count);
        Assert.Equal(100, gift.DurabilityPercent);
        Assert.Equal(0, gift.Energy);
        Assert.Equal(9, gift.GiftId);
        Assert.Equal(1.5, gift.ExtraWeightKg);
        Assert.False(state.Cargo.HasItem(ItemDefs.IronOreId)); // не влезло по весу
        Assert.False(state.Cargo.HasItem(999));
        Assert.True(state.Cargo.WeightKg <= state.Cargo.MaxWeightKg + 1e-9);

        // Сериализация нормализованного состояния не зависит от текущей культуры.
        RoverSaveState clean = RoverSystem.CaptureSave(state, config);
        string jsonInvariant = SaveWithCulture(clean, "en-US");
        string jsonRu = SaveWithCulture(clean, "ru-RU");
        Assert.Equal(jsonInvariant, jsonRu);
        Assert.Contains("\"schemaVersion\":1", jsonInvariant);
        Assert.Contains("\"batteryCharge\":150", jsonInvariant);
        Assert.Contains(".", jsonInvariant);
    }

    [Fact]
    public void Save_WreckedAndUnpoweredConditions_AreNormalized()
    {
        RoverConfig config = RoverConfig.Default;
        var wreckedDto = new RoverSaveState
        {
            SchemaVersion = RoverSaveState.CurrentSchemaVersion,
            HullPercent = 0.0,
            BatteryCharge = 50.0,
            Condition = RoverCondition.Normal,
            SpeedKmH = 12.0,
            HeadlightsOn = true,
        };
        RoverState wrecked = RoverSystem.FromSave(wreckedDto, config);
        Assert.Equal(RoverCondition.Wrecked, wrecked.Condition);
        Assert.Equal(0.0, wrecked.SpeedKmH);
        Assert.False(wrecked.HeadlightsOn);

        var unpoweredDto = new RoverSaveState
        {
            SchemaVersion = RoverSaveState.CurrentSchemaVersion,
            HullPercent = 80.0,
            BatteryCharge = 0.0,
            Condition = RoverCondition.Normal,
            HeadlightsOn = true,
        };
        RoverState unpowered = RoverSystem.FromSave(unpoweredDto, config);
        Assert.Equal(RoverCondition.Unpowered, unpowered.Condition);
        Assert.False(unpowered.HeadlightsOn);

        var drillDto = new RoverSaveState
        {
            SchemaVersion = RoverSaveState.CurrentSchemaVersion,
            HullPercent = 80.0,
            BatteryCharge = 50.0,
            Condition = RoverCondition.RolledOver,
            Upgrades = RoverUpgrade.Drill | RoverUpgrade.CargoRack,
            DrillDurabilityPercent = 10.0,
            ToolEnergy = 100.0,
            Cargo = null,
        };
        RoverState drilled = RoverSystem.FromSave(drillDto, config);
        Assert.Equal(RoverCondition.RolledOver, drilled.Condition);
        Assert.Equal(16, drilled.CargoSlots);
        Assert.True(drilled.Cargo.IsEmpty);
        Assert.Equal(config.DrillToolMaxEnergy, drilled.ToolEnergyMax);
        Assert.Equal(config.DrillToolMaxEnergy, drilled.ToolEnergy);
    }

    private static string SaveWithCulture(RoverSaveState dto, string cultureName)
    {
        CultureInfo previous = Thread.CurrentThread.CurrentCulture;
        try
        {
            Thread.CurrentThread.CurrentCulture = CultureInfo.GetCultureInfo(cultureName);
            return RoverSaveState.ToJson(dto);
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = previous;
        }
    }
}
