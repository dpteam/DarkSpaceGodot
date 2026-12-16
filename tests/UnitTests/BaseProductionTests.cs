using System;
using System.Collections.Generic;
using DarkSpace.Core.Bases;
using DarkSpace.Core.Data;
using DarkSpace.Core.Inventory;
using Xunit;

namespace DarkSpace.Tests.Unit;

public sealed class BaseProductionTests
{
    private static BaseSite SpaceSite(BaseSiteKind kind = BaseSiteKind.Orbital)
        => BaseTestKit.Normalize(BaseTestKit.FindOrbitalSite(kind, BaseSiteSize.Large));

    private static BaseSite PlanetSite(PlanetType type = PlanetType.Rocky)
        => BaseTestKit.Normalize(BaseTestKit.FindPlanetarySite(type, BaseSiteSize.Large));

    [Fact]
    public void PowerBalance_AllocatesByPriorityAndShedsLowPriorityConsumers()
    {
        BaseSite site = SpaceSite();
        BaseState state = BaseTestKit.NewState(site);
        BaseModuleState generator = BaseTestKit.Build(state, 0, BaseModuleType.Generator, 1);
        BaseModuleState habitat = BaseTestKit.Build(state, 1, BaseModuleType.Habitat, 1);
        BaseModuleState medbay = BaseTestKit.Build(state, 2, BaseModuleType.Medbay, 1);
        BaseModuleState fabricator = BaseTestKit.Build(state, 3, BaseModuleType.Fabricator, 1);
        BaseModuleState hangar = BaseTestKit.Build(state, 4, BaseModuleType.Hangar, 1);
        BaseModuleState sensor = BaseTestKit.Build(state, 5, BaseModuleType.Sensor, 1);
        BaseModuleState defense = BaseTestKit.Build(state, 6, BaseModuleType.Defense, 1);

        BasePowerReport power = BaseSystem.RecalculatePower(state);
        Assert.Equal(40.0, power.Generated, 6);
        Assert.Equal(82.0, power.Demand, 6);
        Assert.Equal(39.0, power.Consumed, 6);
        Assert.Equal(1.0, power.Surplus, 6);
        Assert.Equal(42.0, power.Deficit, 6);
        Assert.Equal(new[] { 3, 4, 5 }, power.UnpoweredSlots);

        Assert.True(generator.Powered);
        Assert.True(habitat.Powered);
        Assert.True(defense.Powered);
        Assert.True(medbay.Powered);
        Assert.False(fabricator.Powered);
        Assert.False(hangar.Powered);
        Assert.False(sensor.Powered);
        Assert.True(habitat.IsActive);
        Assert.False(fabricator.IsActive);

        BaseStatsSummary stats = BaseSystem.GetStats(state);
        Assert.Equal(7, stats.ModuleCount);
        Assert.Equal(7, stats.OperationalModules);
        Assert.Equal(4, stats.ActiveModules);
        Assert.Equal(3, stats.UnpoweredModules);
        Assert.Equal(40.0, stats.PowerGenerated, 6);
        Assert.Equal(82.0, stats.PowerDemand, 6);
        Assert.Equal(42.0, stats.PowerDeficit, 6);
        Assert.Equal(4, stats.MaxCrew);
        Assert.Equal(38.0, stats.Comfort, 6);
        Assert.True(stats.HasPoweredFabricator == false);
        Assert.True(stats.HasPoweredHangar == false);

        habitat.Enabled = false;
        BasePowerReport disabled = BaseSystem.RecalculatePower(state);
        Assert.False(habitat.Powered);
        Assert.Equal(70.0, disabled.Demand, 6);
        Assert.Equal(35.0, disabled.Consumed, 6);
        Assert.Equal(5.0, disabled.Surplus, 6);
        Assert.Equal(30.0, disabled.Deficit, 6);
        Assert.Equal(new[] { 3, 4 }, disabled.UnpoweredSlots);
        Assert.True(sensor.Powered);
        Assert.False(fabricator.Powered);
        Assert.False(hangar.Powered);
        BaseStatsSummary disabledStats = BaseSystem.GetStats(state);
        Assert.Equal(4, disabledStats.ActiveModules);
        Assert.Equal(2, disabledStats.UnpoweredModules);
        Assert.Equal(0, disabledStats.MaxCrew);

        habitat.Enabled = true;
        BasePowerReport restored = BaseSystem.RecalculatePower(state);
        Assert.Equal(39.0, restored.Consumed, 6);
    }

    [Fact]
    public void PowerBalance_AppliesSiteEfficiency()
    {
        BaseSite baseSite = BaseTestKit.FindOrbitalSite(BaseSiteKind.Orbital, BaseSiteSize.Large);
        BaseSite halfPower = BaseTestKit.Normalize(baseSite, power: 50);
        BaseState state = BaseTestKit.NewState(halfPower);
        BaseTestKit.Build(state, 0, BaseModuleType.Generator, 1);
        BaseTestKit.Build(state, 1, BaseModuleType.Habitat, 1);
        BaseTestKit.Build(state, 2, BaseModuleType.Sensor, 1);

        BasePowerReport power = BaseSystem.RecalculatePower(state);
        Assert.Equal(20.0, power.Generated, 6);
        Assert.Equal(20.0, power.Demand, 6);
        Assert.Equal(20.0, power.Consumed, 6);
        Assert.Equal(0.0, power.Deficit, 6);
        Assert.Equal(0.0, power.Surplus, 6);
        Assert.Empty(power.UnpoweredSlots);
        BaseStatsSummary stats = BaseSystem.GetStats(state);
        Assert.Equal(3, stats.ActiveModules);
        Assert.Equal(0, stats.UnpoweredModules);
    }

    [Fact]
    public void Drill_MinesDeterministicallyFromSiteVeins()
    {
        BaseSite site = SpaceSite(BaseSiteKind.Asteroid);
        Assert.NotEmpty(site.ResourceVeins);
        BaseState first = BaseTestKit.NewState(site);
        BaseModuleState generatorA = BaseTestKit.Build(first, 0, BaseModuleType.Generator, 1);
        BaseModuleState drillA = BaseTestKit.Build(first, 1, BaseModuleType.Drill, 1);
        Assert.True(generatorA.IsActive);
        Assert.True(drillA.IsActive);
        Assert.Equal(1, drillA.WorkTicks);

        BaseTickResult tickA = BaseSystem.Tick(first, 14);
        Assert.True(tickA.Valid);
        Assert.Single(tickA.Mined);
        BaseItemFlow flow = tickA.Mined[0];
        Assert.Contains(site.ResourceVeins, vein => vein.ItemId == flow.ItemId && vein.RequiredTier <= ToolTier.MkI);
        BaseResourceVein chosen = default!;
        foreach (BaseResourceVein vein in site.ResourceVeins)
        {
            if (vein.ItemId == flow.ItemId)
            {
                chosen = vein;
                break;
            }
        }

        Assert.NotNull(chosen);
        int expectedAmount = Math.Max(1, (chosen.Richness * 1) / 30);
        Assert.Equal(expectedAmount, flow.Count);
        Assert.Equal(expectedAmount, first.Stockpile.CountOf(flow.ItemId));
        Assert.Equal(1, drillA.CycleCount);
        Assert.Equal(0, drillA.WorkTicks);

        BaseState second = BaseTestKit.NewState(site);
        BaseTestKit.Build(second, 0, BaseModuleType.Generator, 1);
        BaseTestKit.Build(second, 1, BaseModuleType.Drill, 1);
        BaseTickResult tickB = BaseSystem.Tick(second, 14);
        Assert.Equal(tickA.Mined[0], tickB.Mined[0]);
        Assert.Equal(BaseSystem.ToJson(first), BaseSystem.ToJson(second));

        BaseTickResult secondCycleA = BaseSystem.Tick(first, 15);
        BaseTickResult secondCycleB = BaseSystem.Tick(second, 15);
        Assert.Single(secondCycleA.Mined);
        Assert.Equal(secondCycleA.Mined[0], secondCycleB.Mined[0]);
        Assert.Equal(2, drillA.CycleCount);
        Assert.Equal(BaseSystem.ToJson(first), BaseSystem.ToJson(second));
    }

    [Fact]
    public void Drill_RespectsRequiredTierAndReportsOverflow()
    {
        BaseSite baseSite = SpaceSite(BaseSiteKind.Asteroid);
        BaseSite rareOnly = baseSite with
        {
            ResourceVeins = new[] { new BaseResourceVein(ItemDefs.RareEarthMetalsId, 60, true, ToolTier.MkIII) },
        };

        BaseState low = BaseTestKit.NewState(rareOnly);
        BaseTestKit.Build(low, 0, BaseModuleType.Generator, 1);
        BaseModuleState lowDrill = BaseTestKit.Build(low, 1, BaseModuleType.Drill, 1);
        BaseTickResult lowTick = BaseSystem.Tick(low, 14);
        Assert.Empty(lowTick.Mined);
        Assert.Equal(0, low.Stockpile.CountOf(ItemDefs.RareEarthMetalsId));
        Assert.Equal(1, lowDrill.CycleCount);

        BaseState high = BaseTestKit.NewState(rareOnly);
        BaseTestKit.Build(high, 0, BaseModuleType.Generator, 2);
        BaseModuleState highDrill = BaseTestKit.Build(high, 1, BaseModuleType.Drill, 3);
        BaseTickResult highTick = BaseSystem.Tick(high, 14);
        Assert.Single(highTick.Mined);
        Assert.Equal(ItemDefs.RareEarthMetalsId, highTick.Mined[0].ItemId);
        Assert.Equal(6, highTick.Mined[0].Count);
        Assert.Equal(6, high.Stockpile.CountOf(ItemDefs.RareEarthMetalsId));
        Assert.Equal(1, highDrill.CycleCount);

        BaseSite stoneOnly = baseSite with
        {
            ResourceVeins = new[] { new BaseResourceVein(ItemDefs.StoneId, 45, false, ToolTier.MkI) },
        };
        BaseState full = BaseTestKit.NewState(stoneOnly);
        BaseTestKit.Build(full, 0, BaseModuleType.Generator, 1);
        BaseTestKit.Build(full, 1, BaseModuleType.Drill, 1);
        BaseTestKit.Give(full, ItemDefs.IronOreId, 160);
        BaseTestKit.Give(full, ItemDefs.StoneId, 10);
        BaseTestKit.Give(full, ItemDefs.QuartzId, 2);
        Assert.True(full.Stockpile.WeightKg > 199.0);
        int stoneBefore = full.Stockpile.CountOf(ItemDefs.StoneId);
        BaseTickResult overflowTick = BaseSystem.Tick(full, 14);
        Assert.Empty(overflowTick.Mined);
        Assert.Equal(1, overflowTick.OverflowItemsLost);
        Assert.Equal(stoneBefore, full.Stockpile.CountOf(ItemDefs.StoneId));
    }

    [Fact]
    public void Greenhouse_ProducesFoodOnPlanetOnly()
    {
        BaseSite site = PlanetSite(PlanetType.Rocky);
        BaseState state = BaseTestKit.NewState(site);
        BaseTestKit.Build(state, 0, BaseModuleType.Generator, 1);
        BaseModuleState greenhouse = BaseTestKit.Build(state, 1, BaseModuleType.Greenhouse, 1);
        Assert.True(greenhouse.IsActive);
        Assert.Equal(1, greenhouse.WorkTicks);

        BaseTickResult first = BaseSystem.Tick(state, 19);
        Assert.True(first.Valid);
        Assert.Single(first.Produced);
        Assert.Equal(ItemDefs.PlantFoodId, first.Produced[0].ItemId);
        Assert.Equal(1, first.Produced[0].Count);
        Assert.Equal(1, state.Stockpile.CountOf(ItemDefs.PlantFoodId));
        BaseStatsSummary stats = BaseSystem.GetStats(state);
        Assert.Equal(15.0, stats.Comfort, 6);
        Assert.Equal(2, stats.ActiveModules);

        BaseTickResult second = BaseSystem.Tick(state, 20);
        Assert.Single(second.Produced);
        Assert.Equal(2, state.Stockpile.CountOf(ItemDefs.PlantFoodId));
        Assert.Equal(0, second.OverflowItemsLost);
    }

    [Fact]
    public void Fabricator_CraftsInventoryRecipesAndRefinesResources()
    {
        BaseSite site = SpaceSite();
        BaseState state = BaseTestKit.NewState(site);
        BaseTestKit.Build(state, 0, BaseModuleType.Generator, 1);
        BaseModuleState fabricator = BaseTestKit.Build(state, 1, BaseModuleType.Fabricator, 1);
        Assert.True(fabricator.IsActive);

        BaseTestKit.Give(state, ItemDefs.IceId, 1);
        BaseTestKit.Give(state, ItemDefs.WaterId, 1);
        BaseTestKit.Give(state, ItemDefs.SuitBatteryId, 1);
        BaseResult craft = BaseSystem.Craft(state, RecipeCatalog.OxygenCartridge, 1);
        Assert.True(craft.Success, craft.Message);
        Assert.Equal(ItemDefs.OxygenCartridgeId, craft.ItemId);
        Assert.Equal(1, craft.Count);
        Assert.Equal(1, state.Stockpile.CountOf(ItemDefs.OxygenCartridgeId));
        Assert.Equal(0, state.Stockpile.CountOf(ItemDefs.IceId));
        Assert.Equal(0, state.Stockpile.CountOf(ItemDefs.WaterId));
        Assert.Equal(0, state.Stockpile.CountOf(ItemDefs.SuitBatteryId));

        BaseTestKit.Give(state, ItemDefs.IceId, 2);
        BaseTestKit.Give(state, ItemDefs.WaterId, 2);
        BaseTestKit.Give(state, ItemDefs.SuitBatteryId, 2);
        BaseResult craftTwo = BaseSystem.Craft(state, RecipeCatalog.OxygenCartridge, 2);
        Assert.True(craftTwo.Success, craftTwo.Message);
        Assert.Equal(2, craftTwo.Count);
        Assert.Equal(3, state.Stockpile.CountOf(ItemDefs.OxygenCartridgeId));

        BaseTestKit.Give(state, ItemDefs.FiberId, 2);
        BaseTestKit.Give(state, ItemDefs.PlantsId, 2);
        BaseTestKit.Give(state, ItemDefs.AcidReagentsId, 1);
        BaseResult medkit = BaseSystem.Craft(state, RecipeCatalog.Medkit, 1);
        Assert.True(medkit.Success, medkit.Message);
        Assert.Equal(1, state.Stockpile.CountOf(12));

        BaseResult unknown = BaseSystem.Craft(state, "no-such-recipe");
        Assert.Equal(BaseErrorCode.UnknownRecipe, unknown.Code);
        Assert.Contains("Неизвестный рецепт", unknown.Message);

        BaseResult missing = BaseSystem.Craft(state, RecipeCatalog.Filter, 1);
        Assert.Equal(BaseErrorCode.MissingIngredients, missing.Code);
        Assert.Contains("Не хватает ресурсов", missing.Message);
        Assert.Contains("Железная руда", missing.Message);

        BaseResult badCount = BaseSystem.Craft(state, RecipeCatalog.OxygenCartridge, 0);
        Assert.Equal(BaseErrorCode.InvalidCount, badCount.Code);

        BaseTestKit.Give(state, ItemDefs.SandId, 2);
        BaseResult silica = BaseSystem.Refine(state, BaseRefiningCatalog.Silica, 1);
        Assert.True(silica.Success, silica.Message);
        Assert.Equal(ItemDefs.QuartzId, silica.ItemId);
        Assert.Equal(1, state.Stockpile.CountOf(ItemDefs.QuartzId));

        BaseTestKit.Give(state, ItemDefs.IceId, 2);
        Assert.True(BaseSystem.Refine(state, BaseRefiningCatalog.Water, 1).Success);
        BaseTestKit.Give(state, ItemDefs.StoneId, 3);
        Assert.True(BaseSystem.Refine(state, BaseRefiningCatalog.Ore, 1).Success);
        Assert.Equal(1, state.Stockpile.CountOf(ItemDefs.IronOreId));
        BaseTestKit.Give(state, ItemDefs.IronOreId, 2);
        BaseTestKit.Give(state, ItemDefs.StoneId, 1);
        BaseResult nickel = BaseSystem.Refine(state, BaseRefiningCatalog.Nickel, 1);
        Assert.True(nickel.Success, nickel.Message);
        Assert.Equal(1, state.Stockpile.CountOf(ItemDefs.NickelId));

        BaseResult unknownRefine = BaseSystem.Refine(state, "refine-unknown");
        Assert.Equal(BaseErrorCode.UnknownRecipe, unknownRefine.Code);
        BaseResult missingRefine = BaseSystem.Refine(state, BaseRefiningCatalog.Nickel, 5);
        Assert.Equal(BaseErrorCode.MissingIngredients, missingRefine.Code);
    }

    [Fact]
    public void Fabricator_RequiresActiveModuleAndRollsBackOnOutputOverflow()
    {
        BaseSite site = SpaceSite();
        BaseState noGenerator = BaseTestKit.NewState(site);
        BaseTestKit.Build(noGenerator, 0, BaseModuleType.Fabricator, 1);
        BaseTestKit.Give(noGenerator, ItemDefs.IceId, 1);
        BaseTestKit.Give(noGenerator, ItemDefs.WaterId, 1);
        BaseTestKit.Give(noGenerator, ItemDefs.SuitBatteryId, 1);
        BaseResult unpowered = BaseSystem.Craft(noGenerator, RecipeCatalog.OxygenCartridge, 1);
        Assert.Equal(BaseErrorCode.FabricatorUnavailable, unpowered.Code);
        Assert.Contains("фабрикатор", unpowered.Message);
        Assert.Equal(1, noGenerator.Stockpile.CountOf(ItemDefs.IceId));

        BaseState noFabricator = BaseTestKit.NewState(site);
        BaseTestKit.Build(noFabricator, 0, BaseModuleType.Generator, 1);
        BaseResult noModule = BaseSystem.Craft(noFabricator, RecipeCatalog.OxygenCartridge, 1);
        Assert.Equal(BaseErrorCode.FabricatorUnavailable, noModule.Code);
        BaseResult noModuleRefine = BaseSystem.Refine(noFabricator, BaseRefiningCatalog.Silica, 1);
        Assert.Equal(BaseErrorCode.FabricatorUnavailable, noModuleRefine.Code);

        BaseState rollback = BaseTestKit.NewState(site);
        BaseTestKit.Build(rollback, 0, BaseModuleType.Generator, 1);
        BaseTestKit.Build(rollback, 1, BaseModuleType.Fabricator, 1);
        BaseTestKit.Give(rollback, ItemDefs.FiberId, 20);
        BaseTestKit.Give(rollback, ItemDefs.WoodId, 10);
        BaseTestKit.Give(rollback, ItemDefs.PlantsId, 10);
        BaseResult noRoom = BaseSystem.Craft(rollback, RecipeCatalog.GiftBox, 10);
        Assert.Equal(BaseErrorCode.CraftOutputNoRoom, noRoom.Code);
        Assert.Contains("Не хватает места", noRoom.Message);
        Assert.Equal(20, rollback.Stockpile.CountOf(ItemDefs.FiberId));
        Assert.Equal(10, rollback.Stockpile.CountOf(ItemDefs.WoodId));
        Assert.Equal(10, rollback.Stockpile.CountOf(ItemDefs.PlantsId));
        Assert.Equal(0, rollback.Stockpile.CountOf(ItemDefs.GiftBoxId));
    }

    [Fact]
    public void Crew_ConsumesRationsGainsMoraleAndGrows()
    {
        BaseSite site = PlanetSite(PlanetType.Rocky);
        BaseState state = BaseTestKit.NewState(site);
        BaseTestKit.Build(state, 0, BaseModuleType.Generator, 1);
        BaseTestKit.Build(state, 1, BaseModuleType.Habitat, 1);
        BaseSystem.SetPopulation(state, 1);
        BaseTestKit.Give(state, ItemDefs.PlantFoodId, 100);
        BaseTestKit.Give(state, ItemDefs.WaterId, 100);
        Assert.Equal(BaseSystem.InitialMorale, state.Morale);

        BaseTickResult cycle1 = BaseSystem.Tick(state, 20);
        Assert.True(cycle1.Valid);
        Assert.Equal(0, cycle1.RationShortages);
        Assert.Equal(1, cycle1.Population);
        Assert.Equal(61.0, state.Morale, 6);
        Assert.Equal(20, state.GrowthProgressTicks);
        Assert.Equal(4, cycle1.MaxCrew);
        Assert.Equal(30.0, cycle1.Comfort, 6);
        Assert.Contains(cycle1.Consumed, flow => flow.ItemId == ItemDefs.PlantFoodId && flow.Count == 1);
        Assert.Contains(cycle1.Consumed, flow => flow.ItemId == ItemDefs.WaterId && flow.Count == 1);
        Assert.Equal(99, state.Stockpile.CountOf(ItemDefs.PlantFoodId));
        Assert.Equal(99, state.Stockpile.CountOf(ItemDefs.WaterId));

        BaseTickResult cycles2To5 = BaseSystem.Tick(state, 80);
        Assert.Equal(0, cycles2To5.RationShortages);
        Assert.Equal(2, cycles2To5.Population);
        Assert.Equal(65.0, state.Morale, 6);
        Assert.Equal(0, state.GrowthProgressTicks);
        Assert.Equal(95, state.Stockpile.CountOf(ItemDefs.PlantFoodId));
        Assert.Equal(95, state.Stockpile.CountOf(ItemDefs.WaterId));
        Assert.Contains(cycles2To5.Consumed, flow => flow.ItemId == ItemDefs.PlantFoodId && flow.Count == 4);

        BaseTickResult cycle6 = BaseSystem.Tick(state, 20);
        Assert.Equal(2, state.Population);
        Assert.Equal(66.0, state.Morale, 6);
        Assert.Equal(20, state.GrowthProgressTicks);
        Assert.Equal(93, state.Stockpile.CountOf(ItemDefs.PlantFoodId));
        Assert.Equal(93, state.Stockpile.CountOf(ItemDefs.WaterId));
        Assert.Contains(cycle6.Consumed, flow => flow.ItemId == ItemDefs.PlantFoodId && flow.Count == 2);
    }

    [Fact]
    public void Crew_ShortageAndOvercrowdingPenalizeMorale_MedbayBoostsMorale()
    {
        BaseSite site = PlanetSite(PlanetType.Rocky);
        BaseState hungry = BaseTestKit.NewState(site);
        BaseTestKit.Build(hungry, 0, BaseModuleType.Generator, 1);
        BaseTestKit.Build(hungry, 1, BaseModuleType.Habitat, 1);
        BaseSystem.SetPopulation(hungry, 1);
        BaseTickResult shortageTick = BaseSystem.Tick(hungry, 20);
        Assert.Equal(1, shortageTick.RationShortages);
        Assert.Empty(shortageTick.Consumed);
        Assert.Equal(55.0, hungry.Morale, 6);
        Assert.Equal(1, hungry.Population);
        Assert.Equal(0, hungry.GrowthProgressTicks);

        BaseState crowded = BaseTestKit.NewState(site);
        BaseTestKit.Build(crowded, 0, BaseModuleType.Generator, 1);
        BaseSystem.SetPopulation(crowded, 3);
        BaseTestKit.Give(crowded, ItemDefs.PlantFoodId, 10);
        BaseTestKit.Give(crowded, ItemDefs.WaterId, 10);
        BaseTickResult crowdedTick = BaseSystem.Tick(crowded, 20);
        Assert.Equal(0, crowdedTick.RationShortages);
        Assert.Equal(0, crowdedTick.MaxCrew);
        Assert.Equal(3, crowdedTick.Population);
        Assert.Equal(57.0, crowded.Morale, 6);
        Assert.Equal(7, crowded.Stockpile.CountOf(ItemDefs.PlantFoodId));
        Assert.Equal(7, crowded.Stockpile.CountOf(ItemDefs.WaterId));

        BaseState medbayState = BaseTestKit.NewState(site);
        BaseTestKit.Build(medbayState, 0, BaseModuleType.Generator, 1);
        BaseTestKit.Build(medbayState, 1, BaseModuleType.Habitat, 1);
        BaseTestKit.Build(medbayState, 2, BaseModuleType.Medbay, 1);
        BaseSystem.SetPopulation(medbayState, 1);
        BaseTestKit.Give(medbayState, ItemDefs.PlantFoodId, 10);
        BaseTestKit.Give(medbayState, ItemDefs.WaterId, 10);
        BaseTickResult medbayTick = BaseSystem.Tick(medbayState, 20);
        Assert.Equal(0, medbayTick.RationShortages);
        Assert.Equal(38.0, medbayTick.Comfort, 6);
        Assert.Equal(62.0, medbayState.Morale, 6);

        BaseState full = BaseTestKit.NewState(site);
        BaseTestKit.Build(full, 0, BaseModuleType.Generator, 1);
        BaseTestKit.Build(full, 1, BaseModuleType.Habitat, 1);
        BaseSystem.SetPopulation(full, 4);
        BaseTestKit.Give(full, ItemDefs.PlantFoodId, 30);
        BaseTestKit.Give(full, ItemDefs.WaterId, 20);
        BaseTickResult fullTick = BaseSystem.Tick(full, 100);
        Assert.Equal(4, fullTick.Population);
        Assert.Equal(0, full.GrowthProgressTicks);
        Assert.Equal(65.0, full.Morale, 6);
        Assert.Equal(10, full.Stockpile.CountOf(ItemDefs.PlantFoodId));
        Assert.Equal(0, full.Stockpile.CountOf(ItemDefs.WaterId));
    }

    [Fact]
    public void Hangar_ProducesFuelFromIceRefuelsShipsAndClampsOnDemolish()
    {
        BaseSite site = SpaceSite();
        BaseState state = BaseTestKit.NewState(site);
        BaseTestKit.Build(state, 0, BaseModuleType.Generator, 1);
        BaseTestKit.Build(state, 1, BaseModuleType.Hangar, 1);
        BaseDockInfo dock = BaseSystem.GetDockInfo(state);
        Assert.True(dock.HasDock);
        Assert.Equal(1, dock.DockCapacity);
        Assert.Equal(2.0, dock.ShipRepairPerTick, 6);
        Assert.Equal(100.0, dock.FuelCapacity, 6);
        Assert.Equal(0.0, dock.FuelStored, 6);
        Assert.Equal(5.0, dock.FuelPerCycle, 6);

        BaseTestKit.Give(state, ItemDefs.IceId, 10);
        BaseTickResult fuelTick = BaseSystem.Tick(state, 19);
        Assert.Contains(fuelTick.Consumed, flow => flow.ItemId == ItemDefs.IceId && flow.Count == 1);
        Assert.Equal(5.0, state.Fuel, 6);
        Assert.Equal(9, state.Stockpile.CountOf(ItemDefs.IceId));
        BaseSystem.Tick(state, 20);
        Assert.Equal(10.0, state.Fuel, 6);

        BaseResult add = BaseSystem.AddFuel(state, 30.0);
        Assert.True(add.Success, add.Message);
        Assert.Equal(40.0, state.Fuel, 6);
        Assert.Equal(BaseErrorCode.InvalidParameter, BaseSystem.AddFuel(state, 0.0).Code);
        Assert.Equal(BaseErrorCode.InvalidParameter, BaseSystem.AddFuel(state, double.NaN).Code);
        Assert.True(BaseSystem.AddFuel(state, 1000.0).Success);
        Assert.Equal(100.0, state.Fuel, 6);
        BaseResult tankFull = BaseSystem.AddFuel(state, 5.0);
        Assert.Equal(BaseErrorCode.AlreadyAtMaximum, tankFull.Code);
        Assert.Contains("полон", tankFull.Message);

        BaseRefuelResult refuel = BaseSystem.RefuelShip(state, 10.0, 50.0);
        Assert.True(refuel.Success, refuel.Message);
        Assert.Equal(40.0, refuel.FuelAdded, 6);
        Assert.Equal(50.0, refuel.ShipFuel, 6);
        Assert.Equal(60.0, refuel.BaseFuelRemaining, 6);
        Assert.Equal(100.0, refuel.BaseFuelCapacity, 6);

        BaseRefuelResult topOff = BaseSystem.RefuelShip(state, 49.5, 50.0);
        Assert.True(topOff.Success);
        Assert.Equal(0.5, topOff.FuelAdded, 6);
        Assert.Equal(59.5, state.Fuel, 6);

        BaseRefuelResult shipFull = BaseSystem.RefuelShip(state, 50.0, 50.0);
        Assert.False(shipFull.Success);
        Assert.Equal(BaseMessages.ShipTankFull, shipFull.Message);

        BaseRefuelResult drain = BaseSystem.RefuelShip(state, 0.0, 200.0);
        Assert.True(drain.Success);
        Assert.Equal(59.5, drain.FuelAdded, 6);
        Assert.Equal(0.0, state.Fuel, 6);
        BaseRefuelResult empty = BaseSystem.RefuelShip(state, 0.0, 100.0);
        Assert.False(empty.Success);
        Assert.Equal(BaseMessages.NoFuelInHangar, empty.Message);
        Assert.False(BaseSystem.RefuelShip(state, 0.0, 0.0).Success);

        Assert.True(BaseSystem.AddFuel(state, 25.0).Success);
        Assert.True(BaseSystem.Demolish(state, 1).Success);
        Assert.Equal(0.0, state.Fuel, 6);
        Assert.Equal(0.0, BaseSystem.GetStats(state).FuelCapacity, 6);
        Assert.False(BaseSystem.GetDockInfo(state).HasDock);
        BaseResult noHangar = BaseSystem.AddFuel(state, 5.0);
        Assert.Equal(BaseErrorCode.HangarUnavailable, noHangar.Code);
        BaseRefuelResult noDock = BaseSystem.RefuelShip(state, 0.0, 100.0);
        Assert.False(noDock.Success);
        Assert.Contains("ангар", noDock.Message);

        BaseState unpowered = BaseTestKit.NewState(site);
        BaseTestKit.Build(unpowered, 0, BaseModuleType.Hangar, 1);
        Assert.Equal(BaseErrorCode.HangarUnavailable, BaseSystem.AddFuel(unpowered, 5.0).Code);
        Assert.False(BaseSystem.RefuelShip(unpowered, 0.0, 100.0).Success);
        Assert.False(BaseSystem.GetDockInfo(unpowered).HasDock);
    }

    [Fact]
    public void DefenseShieldDamageAndRepair_WorkDeterministically()
    {
        BaseSite site = SpaceSite();
        BaseState state = BaseTestKit.NewState(site);
        BaseModuleState generator = BaseTestKit.Build(state, 0, BaseModuleType.Generator, 1);
        BaseModuleState habitat = BaseTestKit.Build(state, 1, BaseModuleType.Habitat, 1);
        BaseModuleState defense = BaseTestKit.Build(state, 2, BaseModuleType.Defense, 1);
        BaseModuleState sensor = BaseTestKit.Build(state, 3, BaseModuleType.Sensor, 1);

        BaseStatsSummary stats = BaseSystem.GetStats(state);
        Assert.Equal(10.0, stats.DefenseRating, 6);
        Assert.Equal(40.0, stats.ShieldCapacity, 6);
        Assert.Equal(200.0, stats.SensorRangeKm, 6);
        BaseSystem.Tick(state, 30);
        Assert.Equal(40.0, state.ShieldCharge, 6);

        BaseDamageResult first = BaseSystem.ApplyDamage(state, 20.0);
        Assert.True(first.Valid);
        Assert.Equal(20.0, first.IncomingDamage, 6);
        Assert.Equal(2.0, first.AbsorbedByDefense, 6);
        Assert.Equal(18.0, first.AbsorbedByShield, 6);
        Assert.Equal(0.0, first.AppliedToModules, 6);
        Assert.Equal(0, first.ModulesDestroyed);
        Assert.Empty(first.DamagedSlots);
        Assert.Equal(22.0, state.ShieldCharge, 6);
        Assert.Equal(100.0, generator.Durability, 6);

        BaseDamageResult second = BaseSystem.ApplyDamage(state, 20.0);
        Assert.Equal(18.0, second.AbsorbedByShield, 6);
        Assert.Equal(0.0, second.AppliedToModules, 6);
        Assert.Empty(second.DamagedSlots);
        Assert.Equal(4.0, state.ShieldCharge, 6);

        BaseDamageResult third = BaseSystem.ApplyDamage(state, 20.0);
        Assert.Equal(4.0, third.AbsorbedByShield, 6);
        Assert.Equal(14.0, third.AppliedToModules, 6);
        Assert.Equal(new[] { 0, 1, 2, 3 }, third.DamagedSlots);
        Assert.Equal(0.0, state.ShieldCharge, 6);
        Assert.Equal(96.5, generator.Durability, 6);
        Assert.Equal(96.5, habitat.Durability, 6);
        Assert.Equal(136.5, defense.Durability, 6);
        Assert.Equal(66.5, sensor.Durability, 6);
        Assert.All(new[] { generator, habitat, defense, sensor }, module => Assert.Equal(BaseModuleStatus.Operational, module.Status));

        BaseResult noIron = BaseSystem.RepairModule(state, 3);
        Assert.Equal(BaseErrorCode.InsufficientResources, noIron.Code);
        Assert.Contains("Железная руда", noIron.Message);

        BaseTestKit.Give(state, ItemDefs.IronOreId, 5);
        BaseResult repairSensor = BaseSystem.RepairModule(state, 3);
        Assert.True(repairSensor.Success, repairSensor.Message);
        Assert.Equal(70.0, sensor.Durability, 6);
        Assert.Equal(4, state.Stockpile.CountOf(ItemDefs.IronOreId));
        BaseResult notDamaged = BaseSystem.RepairModule(state, 3);
        Assert.Equal(BaseErrorCode.NotDamaged, notDamaged.Code);
        Assert.Contains("не повреждён", notDamaged.Message);

        BaseDamageResult huge = BaseSystem.ApplyDamage(state, 10000.0);
        Assert.True(huge.Valid);
        Assert.Equal(4, huge.ModulesDestroyed);
        Assert.Equal(4, huge.DamagedSlots.Count);
        Assert.All(new[] { generator, habitat, defense, sensor }, module =>
        {
            Assert.Equal(BaseModuleStatus.Destroyed, module.Status);
            Assert.Equal(0.0, module.Durability);
            Assert.False(module.Powered);
        });
        BaseStatsSummary broken = BaseSystem.GetStats(state);
        Assert.Equal(0, broken.ActiveModules);
        Assert.Equal(0, broken.OperationalModules);
        Assert.Equal(4, broken.DestroyedModules);
        Assert.Equal(0.0, broken.PowerGenerated, 6);
        Assert.Equal(0.0, broken.ShieldCapacity, 6);

        BaseResult upgradeDestroyed = BaseSystem.StartUpgrade(state, 1);
        Assert.Equal(BaseErrorCode.ModuleDestroyed, upgradeDestroyed.Code);
        Assert.Contains("разрушен", upgradeDestroyed.Message);

        BaseResult repairGenerator1 = BaseSystem.RepairModule(state, 0);
        Assert.True(repairGenerator1.Success, repairGenerator1.Message);
        Assert.Equal(25.0, generator.Durability, 6);
        Assert.Equal(BaseModuleStatus.Operational, generator.Status);
        Assert.True(generator.Powered);
        Assert.Equal(40.0, BaseSystem.GetStats(state).PowerGenerated, 6);
        Assert.True(BaseSystem.RepairModule(state, 0).Success);
        Assert.Equal(50.0, generator.Durability, 6);
        Assert.True(BaseSystem.RepairModule(state, 0).Success);
        Assert.Equal(75.0, generator.Durability, 6);
        Assert.True(BaseSystem.RepairModule(state, 0).Success);
        Assert.Equal(100.0, generator.Durability, 6);
        Assert.Equal(BaseErrorCode.SlotEmpty, BaseSystem.RepairModule(state, 5).Code);
        Assert.Equal(BaseErrorCode.SlotOutOfRange, BaseSystem.RepairModule(state, 99).Code);

        BaseDamageResult invalidDamage = BaseSystem.ApplyDamage(state, 0.0);
        Assert.False(invalidDamage.Valid);
        Assert.Contains("Урон", invalidDamage.Message);
        Assert.False(BaseSystem.ApplyDamage(state, -5.0).Valid);
        Assert.False(BaseSystem.ApplyDamage(state, double.NaN).Valid);

        BaseState empty = BaseTestKit.NewState(site);
        BaseDamageResult noTargets = BaseSystem.ApplyDamage(empty, 10.0);
        Assert.False(noTargets.Valid);
        Assert.Contains("нет построенных модулей", noTargets.Message);
    }

    [Fact]
    public void DefenseBonus_AppliesToRatingAndShieldRecharges()
    {
        BaseSite baseSite = BaseTestKit.FindOrbitalSite(BaseSiteKind.Asteroid, BaseSiteSize.Large);
        BaseSite fortified = BaseTestKit.Normalize(baseSite, defense: 20);
        BaseState state = BaseTestKit.NewState(fortified);
        BaseTestKit.Build(state, 0, BaseModuleType.Generator, 2);
        BaseModuleState defense = BaseTestKit.Build(state, 1, BaseModuleType.Defense, 2);
        Assert.Equal(100.0, BaseSystem.GetStats(state).PowerGenerated, 6);
        BaseStatsSummary stats = BaseSystem.GetStats(state);
        Assert.Equal(30.0, stats.DefenseRating, 6);
        Assert.Equal(110.0, stats.ShieldCapacity, 6);

        double before = state.ShieldCharge;
        Assert.True(before >= 0.5);
        BaseSystem.Tick(state, 10);
        Assert.Equal(Math.Min(110.0, before + 5.0), state.ShieldCharge, 6);

        BaseDamageResult hit = BaseSystem.ApplyDamage(state, 100.0);
        Assert.True(hit.Valid);
        double expectedReduction = Math.Clamp(stats.DefenseRating * BaseSystem.DefenseDamageReductionPerPoint, 0.0, BaseSystem.MaxDefenseDamageReduction);
        Assert.Equal(100.0 * expectedReduction, hit.AbsorbedByDefense, 6);
        Assert.Equal(100.0 - (100.0 * expectedReduction), hit.AbsorbedByShield + hit.AppliedToModules + 0.0, 6);
        Assert.True(defense.Durability <= defense.Definition.MaxDurability);
        Assert.True(defense.Durability >= 0.0);
    }

    [Fact]
    public void Tick_IsDeterministicAndRejectsNonPositiveTicks()
    {
        BaseSite site = PlanetSite(PlanetType.Rocky);
        BaseState first = RunMixedScenario(site);
        BaseState second = RunMixedScenario(site);

        Assert.Equal(BaseSystem.ToJson(first), BaseSystem.ToJson(second));
        Assert.Equal(first.TickCount, second.TickCount);
        Assert.Equal(first.Population, second.Population);
        Assert.Equal(first.Morale, second.Morale);
        Assert.Equal(first.ShieldCharge, second.ShieldCharge);

        BaseTickResult tickA = BaseSystem.Tick(first, 120);
        BaseTickResult tickB = BaseSystem.Tick(second, 120);
        Assert.True(tickA.Valid);
        Assert.Equal(tickA.TicksProcessed, tickB.TicksProcessed);
        Assert.Equal(tickA.TickNumber, tickB.TickNumber);
        Assert.Equal(tickA.Population, tickB.Population);
        Assert.Equal(tickA.Morale, tickB.Morale);
        Assert.Equal(tickA.Mined, tickB.Mined);
        Assert.Equal(tickA.Produced, tickB.Produced);
        Assert.Equal(tickA.Consumed, tickB.Consumed);
        Assert.Equal(tickA.OverflowItemsLost, tickB.OverflowItemsLost);
        Assert.Equal(tickA.RationShortages, tickB.RationShortages);
        Assert.Equal(BaseSystem.ToJson(first), BaseSystem.ToJson(second));

        string beforeInvalid = BaseSystem.ToJson(first);
        int tickCount = first.TickCount;
        BaseTickResult zero = BaseSystem.Tick(first, 0);
        BaseTickResult negative = BaseSystem.Tick(first, -5);
        Assert.False(zero.Valid);
        Assert.Contains("положительным", zero.Message);
        Assert.False(negative.Valid);
        Assert.Equal(0, zero.TicksProcessed);
        Assert.Equal(0, negative.TicksProcessed);
        Assert.Equal(tickCount, first.TickCount);
        Assert.Equal(beforeInvalid, BaseSystem.ToJson(first));
    }

    private static BaseState RunMixedScenario(BaseSite site)
    {
        BaseState state = BaseTestKit.NewState(site);
        BaseTestKit.Build(state, 0, BaseModuleType.Generator, 2);
        BaseTestKit.Build(state, 1, BaseModuleType.Drill, 1);
        BaseTestKit.Build(state, 2, BaseModuleType.Habitat, 1);
        BaseTestKit.Build(state, 3, BaseModuleType.Greenhouse, 1);
        BaseTestKit.Build(state, 4, BaseModuleType.Storage, 1);
        BaseSystem.SetPopulation(state, 1);
        BaseTestKit.Give(state, ItemDefs.PlantFoodId, 100);
        BaseTestKit.Give(state, ItemDefs.WaterId, 100);
        BaseTickResult result = BaseSystem.Tick(state, 150);
        Assert.True(result.Valid);
        Assert.True(result.Population >= 1);
        return state;
    }
}
