using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Inventory;
using DarkSpace.Core.Rover;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты груза, апгрейдов, ремонта, батареи и добычи буром.</summary>
public sealed class RoverCargoDrillTests
{
    [Fact]
    public void Cargo_LoadUnloadWithPersonalInventory_AtomicAndKeepsCounts()
    {
        RoverContext context = RoverTestKit.CreateContext(PlanetType.Rocky);
        RoverState rover = RoverSystem.CreateState();
        var inventory = new InventorySystem();
        Assert.True(inventory.Personal.Add(ItemDefs.StoneId, 10).Success);

        InventoryResult load = RoverSystem.LoadFromInventory(inventory, StorageKind.Personal, 0, 4, rover);
        Assert.True(load.Success, load.Message);
        Assert.Equal(6, RoverTestKit.PersonalCount(inventory, ItemDefs.StoneId));
        Assert.Equal(4, RoverTestKit.CargoCount(rover, ItemDefs.StoneId));
        RoverTestKit.Close(4 * ItemDefs.GetById(ItemDefs.StoneId).WeightKg, rover.CargoWeightKg, 1e-9);

        InventoryResult unload = RoverSystem.UnloadToInventory(inventory, 0, 2, StorageKind.Personal, rover);
        Assert.True(unload.Success, unload.Message);
        Assert.Equal(8, RoverTestKit.PersonalCount(inventory, ItemDefs.StoneId));
        Assert.Equal(2, RoverTestKit.CargoCount(rover, ItemDefs.StoneId));

        InventoryResult same = RoverSystem.LoadFromInventory(inventory, StorageKind.Rover, 0, 1, rover);
        Assert.False(same.Success);
        Assert.Equal(InventoryErrorCode.SameContainer, same.Code);

        RoverStepResult step = RoverSystem.Step(rover, RoverInput.Idle, RoverTestKit.Tick, context);
        Assert.True(step.Valid);
    }

    [Fact]
    public void Cargo_WeightLimit_FailsWithReason_Atomic()
    {
        RoverState rover = RoverSystem.CreateState();
        var inventory = new InventorySystem();
        Assert.True(inventory.ShipHold.TryAdd(ItemDefs.IronOreId, 50).Success);
        Assert.True(inventory.ShipHold.TryAdd(ItemDefs.StoneId, 10).Success);

        int ironSlot = inventory.ShipHold.FindSlot(ItemDefs.IronOreId);
        int stoneSlot = inventory.ShipHold.FindSlot(ItemDefs.StoneId);
        InventoryResult heavy = RoverSystem.LoadFromInventory(inventory, StorageKind.ShipHold, ironSlot, 50, rover);
        Assert.True(heavy.Success, heavy.Message);
        RoverTestKit.Close(60.0, rover.CargoWeightKg, 1e-9);

        InventoryResult tooHeavy = RoverSystem.LoadFromInventory(inventory, StorageKind.ShipHold, stoneSlot, 1, rover);
        Assert.False(tooHeavy.Success);
        Assert.Equal(InventoryErrorCode.TooHeavy, tooHeavy.Code);
        Assert.False(string.IsNullOrWhiteSpace(tooHeavy.Message));
        Assert.Equal(10, inventory.ShipHold.CountOf(ItemDefs.StoneId));
        Assert.Equal(0, RoverTestKit.CargoCount(rover, ItemDefs.StoneId));
        Assert.Equal(50, RoverTestKit.CargoCount(rover, ItemDefs.IronOreId));
    }

    [Fact]
    public void Cargo_SlotLimit_FailsWithReason_AndRackExpands()
    {
        RoverState rover = RoverSystem.CreateState();
        int[] items =
        {
            ItemDefs.StoneId,
            ItemDefs.IronOreId,
            ItemDefs.NickelId,
            ItemDefs.CopperId,
            ItemDefs.QuartzId,
            ItemDefs.WoodId,
            ItemDefs.FiberId,
            ItemDefs.PlantsId,
        };
        foreach (int itemId in items)
        {
            Assert.True(RoverSystem.AddCargo(rover, itemId, 1).Success);
        }

        Assert.Equal(8, rover.Cargo.UsedSlots);
        var inventory = new InventorySystem();
        Assert.True(inventory.ShipHold.TryAdd(ItemDefs.StoneId, 1, durabilityPercent: 50).Success);
        int stoneSlot = inventory.ShipHold.FindSlot(ItemDefs.StoneId);
        InventoryResult full = RoverSystem.LoadFromInventory(inventory, StorageKind.ShipHold, stoneSlot, 1, rover);
        Assert.False(full.Success);
        Assert.Equal(InventoryErrorCode.NoFreeSlot, full.Code);
        Assert.True(inventory.ShipHold.HasItem(ItemDefs.StoneId));

        RoverResult rack = RoverSystem.ApplyUpgrade(rover, RoverUpgrade.CargoRack);
        Assert.True(rack.Success, rack.Message);
        Assert.Equal(16, rover.CargoSlots);
        Assert.Equal(100.0, rover.Cargo.MaxWeightKg);
        Assert.Equal(8, rover.Cargo.UsedSlots);
        Assert.Equal(1, RoverTestKit.CargoCount(rover, ItemDefs.StoneId));
        Assert.True(RoverSystem.LoadFromInventory(inventory, StorageKind.ShipHold, stoneSlot, 1, rover).Success);

        RoverResult again = RoverSystem.ApplyUpgrade(rover, RoverUpgrade.CargoRack);
        Assert.False(again.Success);
        Assert.Equal(RoverErrorCode.AlreadyInstalled, again.Code);
    }

    [Fact]
    public void Upgrades_ApplyAll_AndRejectInvalid()
    {
        RoverConfig config = RoverConfig.Default;
        RoverState state = RoverSystem.CreateState(config);

        Assert.True(RoverSystem.ApplyUpgrade(state, RoverUpgrade.Tires, config).Success);
        Assert.True(state.HasUpgrade(RoverUpgrade.Tires));
        Assert.True(RoverSystem.ApplyUpgrade(state, RoverUpgrade.Headlights, config).Success);
        Assert.True(RoverSystem.ApplyUpgrade(state, RoverUpgrade.Battery, config).Success);
        RoverTestKit.Close(150.0, state.BatteryCapacity, 1e-9);
        Assert.Equal(100.0, state.BatteryCharge);
        Assert.True(RoverSystem.ApplyUpgrade(state, RoverUpgrade.Drill, config).Success);
        Assert.True(state.HasUpgrade(RoverUpgrade.Drill));
        RoverTestKit.Close(100.0, state.ToolEnergyMax, 1e-9);
        RoverTestKit.Close(100.0, state.ToolEnergy, 1e-9);
        Assert.Equal(100.0, state.DrillDurabilityPercent);

        RoverResult none = RoverSystem.ApplyUpgrade(state, RoverUpgrade.None, config);
        Assert.Equal(RoverErrorCode.UnknownUpgrade, none.Code);
        RoverResult unknown = RoverSystem.ApplyUpgrade(state, (RoverUpgrade)1024, config);
        Assert.Equal(RoverErrorCode.UnknownUpgrade, unknown.Code);
        RoverResult multiple = RoverSystem.ApplyUpgrade(state, RoverUpgrade.Tires | RoverUpgrade.Headlights, config);
        Assert.Equal(RoverErrorCode.UnknownUpgrade, multiple.Code);
    }

    [Fact]
    public void DrillRoll_DeterministicFromSeedPositionAndTier()
    {
        BiomeResourceRoll? a = RoverSystem.RollDrillResource(PlanetType.Rocky, RoverTestKit.SiteSeed, 0.12, -0.34, ToolTier.MkII, 0);
        BiomeResourceRoll? b = RoverSystem.RollDrillResource(PlanetType.Rocky, RoverTestKit.SiteSeed, 0.12, -0.34, ToolTier.MkII, 0);
        Assert.NotNull(a);
        Assert.NotNull(b);
        Assert.Equal(a!.ItemId, b!.ItemId);
        Assert.Equal(a.Amount, b.Amount);
        Assert.Equal(a.RequiredTier, b.RequiredTier);
        Assert.Equal(a.NodeKind, b.NodeKind);
        Assert.Equal(a.TierSufficient, b.TierSufficient);

        BiomeResourceRoll? otherSeed = RoverSystem.RollDrillResource(PlanetType.Rocky, RoverTestKit.SiteSeed + 1, 0.12, -0.34, ToolTier.MkII, 0);
        BiomeResourceRoll? otherPos = RoverSystem.RollDrillResource(PlanetType.Rocky, RoverTestKit.SiteSeed, 5.12, -3.34, ToolTier.MkII, 0);
        Assert.NotNull(otherSeed);
        Assert.NotNull(otherPos);
        Assert.NotEqual(
            RoverSystem.DeriveNodeIndex(RoverTestKit.SiteSeed, PlanetType.Rocky, 0.12, -0.34),
            RoverSystem.DeriveNodeIndex(RoverTestKit.SiteSeed + 1, PlanetType.Rocky, 0.12, -0.34));
        Assert.NotEqual(
            RoverSystem.DeriveNodeIndex(RoverTestKit.SiteSeed, PlanetType.Rocky, 0.12, -0.34),
            RoverSystem.DeriveNodeIndex(RoverTestKit.SiteSeed, PlanetType.Rocky, 5.12, -3.34));
        Assert.Null(RoverSystem.RollDrillResource(PlanetType.GasGiant, RoverTestKit.SiteSeed, 0.0, 0.0, ToolTier.MkIII));

        // Ищем детерминированный сид, где на Rocky выпадает редкоземельный ресурс (нужен Mk-III).
        ulong rareSeed = 0;
        bool found = false;
        for (ulong seed = 1; seed <= 2000; seed++)
        {
            BiomeResourceRoll? roll = RoverSystem.RollDrillResource(PlanetType.Rocky, seed, 0.0, 0.0, ToolTier.MkII, 0);
            if (roll is not null && roll.RequiredTier == ToolTier.MkIII)
            {
                rareSeed = seed;
                found = true;
                break;
            }
        }

        Assert.True(found, "Должен существовать сид с редким ресурсом для проверки тира.");
        BiomeResourceRoll? low = RoverSystem.RollDrillResource(PlanetType.Rocky, rareSeed, 0.0, 0.0, ToolTier.MkII, 0);
        BiomeResourceRoll? high = RoverSystem.RollDrillResource(PlanetType.Rocky, rareSeed, 0.0, 0.0, ToolTier.MkIII, 0);
        Assert.False(low!.TierSufficient);
        Assert.True(high!.TierSufficient);
        Assert.Equal(low.ItemId, high.ItemId);
    }

    [Fact]
    public void Drill_ExtractsResource_ConsumesBatteryToolEnergyAndWear()
    {
        ulong siteSeed = FindSeedWithSufficientTier(PlanetType.Rocky, ToolTier.MkII, cycles: 2);
        RoverContext context = RoverTestKit.CreateContext(PlanetType.Rocky, siteSeed: siteSeed);
        RoverState state = RoverSystem.CreateState();
        Assert.True(RoverSystem.ApplyUpgrade(state, RoverUpgrade.Drill).Success);
        BiomeResourceRoll expected = RoverSystem.RollDrillResource(
            PlanetType.Rocky,
            siteSeed,
            0.0,
            0.0,
            RoverConfig.Default.DrillTier,
            0)!;

        double batteryBefore = state.BatteryCharge;
        double toolBefore = state.ToolEnergy;
        double durabilityBefore = state.DrillDurabilityPercent;
        RoverInput drill = new(0.0, 0.0, 0.0, false, true);
        RoverStepResult result = RoverStepResult.Invalid("нет");
        int ticks = 0;
        do
        {
            result = RoverSystem.Step(state, drill, RoverTestKit.Tick, context);
            ticks++;
        }
        while (!result.Drill.CycleCompleted && ticks < 120);

        Assert.True(result.Valid);
        Assert.True(result.Drill.Success, result.Drill.Message);
        Assert.True(result.Drill.CycleCompleted, "Цикл добычи должен завершиться за ~1 секунду.");
        Assert.Equal(expected.ItemId, result.Drill.ItemId);
        Assert.Equal(expected.Amount, result.Drill.Amount);
        Assert.Equal(expected.Amount, RoverTestKit.CargoCount(state, expected.ItemId));
        Assert.Equal(1, state.DrillCycleCount);
        Assert.True(state.BatteryCharge < batteryBefore - 1.4);
        Assert.True(state.ToolEnergy < toolBefore - 3.9);
        RoverTestKit.Close(durabilityBefore - 1.0, state.DrillDurabilityPercent, 1e-9);
        RoverTestKit.Close(0.0, state.DrillProgressSeconds, 1e-9);

        // Второй цикл в той же точке использует номер цикла 1 и детерминированно даёт свой бросок.
        BiomeResourceRoll expectedSecond = RoverSystem.RollDrillResource(
            PlanetType.Rocky,
            siteSeed,
            0.0,
            0.0,
            RoverConfig.Default.DrillTier,
            1)!;
        double batterySecondBefore = state.BatteryCharge;
        ticks = 0;
        do
        {
            result = RoverSystem.Step(state, drill, RoverTestKit.Tick, context);
            ticks++;
        }
        while (!result.Drill.CycleCompleted && ticks < 120);

        Assert.True(result.Drill.CycleCompleted);
        Assert.Equal(expectedSecond.ItemId, result.Drill.ItemId);
        Assert.Equal(expectedSecond.Amount, result.Drill.Amount);
        Assert.Equal(2, state.DrillCycleCount);
        Assert.True(state.BatteryCharge < batterySecondBefore);
    }

    [Fact]
    public void Drill_FailsWithReason_AndDoesNotConsumeEnergyWhenBlocked()
    {
        RoverContext context = RoverTestKit.CreateContext(PlanetType.Rocky);
        RoverInput drill = new(0.0, 0.0, 0.0, false, true);

        RoverState noDrill = RoverSystem.CreateState();
        RoverStepResult r1 = RoverSystem.Step(noDrill, drill, RoverTestKit.Tick, context);
        Assert.False(r1.Drill.Success);
        Assert.Equal(RoverErrorCode.NoDrill, r1.Drill.Code);
        Assert.False(string.IsNullOrWhiteSpace(r1.Drill.Message));

        RoverState moving = RoverSystem.CreateState();
        Assert.True(RoverSystem.ApplyUpgrade(moving, RoverUpgrade.Drill).Success);
        moving.SpeedKmH = 10.0;
        RoverStepResult r2 = RoverSystem.Step(moving, drill, RoverTestKit.Tick, context);
        Assert.Equal(RoverErrorCode.TooFast, r2.Drill.Code);

        RoverState empty = RoverSystem.CreateState();
        Assert.True(RoverSystem.ApplyUpgrade(empty, RoverUpgrade.Drill).Success);
        empty.BatteryCharge = 0.0;
        RoverStepResult r3 = RoverSystem.Step(empty, drill, RoverTestKit.Tick, context);
        Assert.Equal(RoverErrorCode.NoBattery, r3.Drill.Code);

        RoverState toolEmpty = RoverSystem.CreateState();
        Assert.True(RoverSystem.ApplyUpgrade(toolEmpty, RoverUpgrade.Drill).Success);
        toolEmpty.ToolEnergy = 0.0;
        double batteryBefore = toolEmpty.BatteryCharge;
        RoverStepResult r4 = RoverSystem.Step(toolEmpty, drill, RoverTestKit.Tick, context);
        Assert.Equal(RoverErrorCode.ToolDepleted, r4.Drill.Code);
        Assert.True(toolEmpty.BatteryCharge < batteryBefore); // только простой электроники, без расхода бура

        RoverState rolled = RoverSystem.CreateState();
        Assert.True(RoverSystem.ApplyUpgrade(rolled, RoverUpgrade.Drill).Success);
        rolled.Condition = RoverCondition.RolledOver;
        RoverStepResult r5 = RoverSystem.Step(rolled, drill, RoverTestKit.Tick, context);
        Assert.Equal(RoverErrorCode.RolledOver, r5.Drill.Code);

        RoverState broken = RoverSystem.CreateState();
        Assert.True(RoverSystem.ApplyUpgrade(broken, RoverUpgrade.Drill).Success);
        broken.DrillDurabilityPercent = 0.0;
        RoverStepResult r6 = RoverSystem.Step(broken, drill, RoverTestKit.Tick, context);
        Assert.Equal(RoverErrorCode.DrillBroken, r6.Drill.Code);

        RoverState full = RoverSystem.CreateState();
        Assert.True(RoverSystem.ApplyUpgrade(full, RoverUpgrade.Drill).Success);
        Assert.True(full.Cargo.TryAdd(ItemDefs.IronOreId, 50).Success);
        double fullBattery = full.BatteryCharge;
        RoverStepResult r7 = RoverSystem.Step(full, drill, RoverTestKit.Tick, context);
        Assert.False(r7.Drill.Success);
        Assert.Equal(RoverErrorCode.TooHeavy, r7.Drill.Code);
        RoverTestKit.Close(fullBattery - (RoverConfig.Default.IdleBatteryPerSecond * RoverTestKit.Tick), full.BatteryCharge, 1e-9);

        ulong rareSeed = FindSeedWithRareTier(PlanetType.Rocky);
        RoverConfig lowConfig = RoverConfig.Default with { DrillTier = ToolTier.MkII };
        RoverContext rareContext = RoverTestKit.CreateContext(PlanetType.Rocky, siteSeed: rareSeed);
        RoverState lowTier = RoverSystem.CreateState(lowConfig);
        Assert.True(RoverSystem.ApplyUpgrade(lowTier, RoverUpgrade.Drill, lowConfig).Success);
        RoverStepResult r8 = RoverSystem.Step(lowTier, drill, RoverTestKit.Tick, rareContext, lowConfig);
        Assert.False(r8.Drill.Success);
        Assert.Equal(RoverErrorCode.TierTooLow, r8.Drill.Code);
    }

    [Fact]
    public void Repair_RestoresHullAndDrill_UsesKits_AndRejectsFull()
    {
        RoverConfig config = RoverConfig.Default;
        RoverState state = RoverSystem.CreateState(config);
        Assert.True(RoverSystem.ApplyUpgrade(state, RoverUpgrade.Drill, config).Success);
        state.HullPercent = 20.0;
        state.DrillDurabilityPercent = 30.0;

        RoverResult noKits = RoverSystem.Repair(state, 0, config);
        Assert.False(noKits.Success);
        Assert.Equal(RoverErrorCode.NoRepairKits, noKits.Code);

        RoverResult one = RoverSystem.Repair(state, 1, config);
        Assert.True(one.Success, one.Message);
        Assert.Equal(1, one.Amount);
        RoverTestKit.Close(45.0, state.HullPercent, 1e-9);
        RoverTestKit.Close(55.0, state.DrillDurabilityPercent, 1e-9);

        RoverResult rest = RoverSystem.Repair(state, 10, config);
        Assert.True(rest.Success);
        Assert.Equal(3, rest.Amount);
        Assert.Equal(100.0, state.HullPercent);
        Assert.Equal(100.0, state.DrillDurabilityPercent);

        RoverResult full = RoverSystem.Repair(state, 1, config);
        Assert.False(full.Success);
        Assert.Equal(RoverErrorCode.AlreadyAtMaximum, full.Code);
    }

    [Fact]
    public void Wrecked_BlocksMovement_UntilRepaired()
    {
        RoverConfig config = RoverConfig.Default with { SiteRadiusKm = 0.05 };
        RoverContext context = RoverTestKit.CreateContext(PlanetType.Rocky);
        RoverState state = RoverSystem.CreateState(config);
        state.HullPercent = 0.0;
        var throttle = new RoverInput(1.0, 0.0, 0.0, false, false);

        RoverStepResult wrecked = RoverTestKit.StepMany(state, throttle, context, 10, RoverTestKit.Tick, config);
        Assert.Equal(RoverCondition.Wrecked, state.Condition);
        Assert.Equal(0.0, state.SpeedKmH);
        Assert.Equal(0.0, state.X);
        Assert.Equal(0.0, state.Z);
        Assert.Equal(RoverCondition.Wrecked, wrecked.Condition);

        RoverResult recover = RoverSystem.Recover(state, config);
        Assert.False(recover.Success);
        Assert.Equal(RoverErrorCode.Wrecked, recover.Code);

        RoverResult repair = RoverSystem.Repair(state, 4, config);
        Assert.True(repair.Success, repair.Message);
        Assert.Equal(RoverCondition.Normal, state.Condition);
        Assert.True(state.HullPercent > 0.0);
        Assert.True(RoverSystem.Recover(state, config).Success);
    }

    [Fact]
    public void Battery_ZeroUnpowered_RechargeRestoresMovement()
    {
        RoverContext context = RoverTestKit.CreateContext(PlanetType.Oceanic);
        RoverState state = RoverSystem.CreateState();
        Assert.True(RoverSystem.ApplyUpgrade(state, RoverUpgrade.Drill).Success);
        state.BatteryCharge = 0.0;
        var throttle = new RoverInput(1.0, 0.0, 0.0, true, false);

        RoverStepResult dead = RoverTestKit.StepMany(state, throttle, context, 30);
        Assert.Equal(RoverCondition.Unpowered, state.Condition);
        Assert.Equal(0.0, state.SpeedKmH);
        Assert.False(state.HeadlightsOn);
        Assert.Equal(0.0, dead.HeadlightRangeMeters);

        RoverResult charged = RoverSystem.AddBatteryCharge(state, 25.0);
        Assert.True(charged.Success);
        Assert.Equal(RoverCondition.Normal, state.Condition);
        RoverTestKit.Close(25.0, state.BatteryCharge, 1e-9);

        RoverTestKit.StepMany(state, throttle, context, 30);
        Assert.True(state.SpeedKmH > 0.0);

        RoverResult full = RoverSystem.FullRecharge(state);
        Assert.True(full.Success);
        Assert.Equal(state.BatteryCapacity, state.BatteryCharge);
        Assert.Equal(state.ToolEnergyMax, state.ToolEnergy);
        RoverResult again = RoverSystem.FullRecharge(state);
        Assert.Equal(RoverErrorCode.AlreadyAtMaximum, again.Code);
    }

    [Fact]
    public void Headlights_ConsumeBattery_UpgradeExtendsRangeAndReducesPower()
    {
        RoverContext context = RoverTestKit.CreateContext(PlanetType.Rocky);
        RoverState baseState = RoverSystem.CreateState();
        RoverState upgraded = RoverSystem.CreateState();
        Assert.True(RoverSystem.ApplyUpgrade(upgraded, RoverUpgrade.Headlights).Success);
        var lights = new RoverInput(0.0, 0.0, 0.0, true, false);

        RoverStepResult baseStep = RoverSystem.Step(baseState, lights, RoverTestKit.Tick, context);
        RoverStepResult upgradedStep = RoverSystem.Step(upgraded, lights, RoverTestKit.Tick, context);

        Assert.True(baseStep.HeadlightsOn);
        Assert.True(upgradedStep.HeadlightsOn);
        Assert.Equal(30.0, baseStep.HeadlightRangeMeters);
        Assert.Equal(65.0, upgradedStep.HeadlightRangeMeters);
        Assert.True(upgradedStep.BatteryUsed < baseStep.BatteryUsed);

        RoverStepResult off = RoverSystem.Step(upgraded, RoverInput.Idle, RoverTestKit.Tick, context);
        Assert.False(off.HeadlightsOn);
        Assert.Equal(0.0, off.HeadlightRangeMeters);
    }

    [Fact]
    public void DescentRegen_RecoversBattery_OnDownhillCoast()
    {
        // Планетарный шум даёт очень пологие локальные склоны; ищем точку вне площадки с ненулевым уклоном.
        RoverContext context = RoverTestKit.CreateContext(PlanetType.Oceanic);
        RoverState state = RoverSystem.CreateState();
        bool found = false;
        for (int ix = -4; ix <= 4 && !found; ix++)
        {
            for (int iz = -4; iz <= 4 && !found; iz++)
            {
                double x = ix * 0.25;
                double z = iz * 0.25;
                if (Math.Sqrt((x * x) + (z * z)) < 0.1)
                {
                    continue;
                }

                for (int heading = 0; heading < 360; heading += 45)
                {
                    RoverTerrainSample sample = RoverTerrain.Sample(context.Planet, context.Site, x, z, heading);
                    if (Math.Abs(sample.PitchDeg) > 1e-5)
                    {
                        state.X = x;
                        state.Z = z;
                        state.HeadingDeg = heading;
                        // Едем вниз: если уклон в гору (pitch>0), едем назад (отрицательная скорость).
                        state.SpeedKmH = sample.PitchDeg > 0 ? -8.0 : 8.0;
                        found = true;
                        break;
                    }
                }
            }
        }

        Assert.True(found, "На тестовом сайте должен найтись участок с ненулевым уклоном.");
        state.BatteryCharge = 50.0;
        var coast = new RoverInput(0.0, 0.0, 0.0, false, false);
        RoverStepResult result = RoverSystem.Step(state, coast, RoverTestKit.Tick, context);
        Assert.True(result.BatteryRegen > 0.0,
            $"Ожидалась рекуперация на спуске, pitch={state.PitchDeg}, speed={state.SpeedKmH}, regen={result.BatteryRegen}, used={result.BatteryUsed}, cond={state.Condition}, valid={result.Valid}, msg={result.Message}");
        Assert.True(state.BatteryCharge > 50.0 - result.BatteryUsed);
    }

    private static ulong FindSeedWithSufficientTier(PlanetType type, ToolTier tier, int cycles = 1)
    {
        for (ulong seed = 1; seed <= 500; seed++)
        {
            bool ok = true;
            for (int cycle = 0; cycle < cycles && ok; cycle++)
            {
                BiomeResourceRoll? roll = RoverSystem.RollDrillResource(type, seed, 0.0, 0.0, tier, cycle);
                ok = roll is not null && roll.TierSufficient;
            }

            if (ok)
            {
                return seed;
            }
        }

        throw new InvalidOperationException("Не найден сид с подходящим тиром.");
    }

    private static ulong FindSeedWithRareTier(PlanetType type)
    {
        for (ulong seed = 1; seed <= 2000; seed++)
        {
            BiomeResourceRoll? roll = RoverSystem.RollDrillResource(type, seed, 0.0, 0.0, ToolTier.MkII, 0);
            if (roll is not null && !roll.TierSufficient)
            {
                return seed;
            }
        }

        throw new InvalidOperationException("Не найден сид с ресурсом высокого тира.");
    }
}
