using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using DarkSpace.Core.Bases;
using DarkSpace.Core.Data;
using DarkSpace.Core.Inventory;
using Xunit;

namespace DarkSpace.Tests.Unit;

public sealed class BasePersistenceTests
{
    private static BaseSite PlanetarySite()
        => BaseTestKit.FindPlanetarySite(PlanetType.Rocky, BaseSiteSize.Large);

    private static BaseSite OrbitalSite()
        => BaseTestKit.FindOrbitalSite(BaseSiteKind.Orbital, BaseSiteSize.Large);

    [Fact]
    public void JsonRoundTrip_PreservesAllState()
    {
        BaseState state = CreateRichState();
        string json = BaseSystem.ToJson(state);

        Assert.Contains("\"schemaVersion\":1", json);
        Assert.Contains("\"stockpile\"", json);
        Assert.Contains("\"modules\"", json);
        Assert.Contains("\"contributors\"", json);
        Assert.Contains("\"queue\"", json);
        Assert.DoesNotContain("\"SchemaVersion\"", json);

        BaseState restored = BaseSystem.ReadJson(json);
        Assert.Equal(json, BaseSystem.ToJson(restored));
        Assert.Equal(state.Site.SiteKey, restored.Site.SiteKey);
        Assert.Equal(state.Site.SiteSeed, restored.Site.SiteSeed);
        Assert.Equal(state.Site.Kind, restored.Site.Kind);
        Assert.Equal(state.Site.PlanetType, restored.Site.PlanetType);
        Assert.Equal(state.Name, restored.Name);
        Assert.Equal(state.TickCount, restored.TickCount);
        Assert.Equal(state.Population, restored.Population);
        Assert.Equal(state.Morale, restored.Morale);
        Assert.Equal(state.Fuel, restored.Fuel);
        Assert.Equal(state.ShieldCharge, restored.ShieldCharge);
        Assert.Equal(state.GrowthProgressTicks, restored.GrowthProgressTicks);
        Assert.Equal(state.RationTimerTicks, restored.RationTimerTicks);
        Assert.Equal(state.Stockpile.CapacitySlots, restored.Stockpile.CapacitySlots);
        Assert.Equal(state.Stockpile.MaxWeightKg, restored.Stockpile.MaxWeightKg);
        Assert.Equal(state.Stockpile.WeightKg, restored.Stockpile.WeightKg, 6);
        Assert.Equal(state.BuildQueue.Count, restored.BuildQueue.Count);
        Assert.Equal(state.Contributors.Count, restored.Contributors.Count);

        for (int i = 0; i < state.Contributors.Count; i++)
        {
            Assert.Equal(state.Contributors[i].ContributorId, restored.Contributors[i].ContributorId);
            Assert.Equal(state.Contributors[i].ItemsContributed, restored.Contributors[i].ItemsContributed);
            Assert.Equal(state.Contributors[i].ValueCredited, restored.Contributors[i].ValueCredited, 6);
        }

        for (int slot = 0; slot < state.Modules.Count; slot++)
        {
            BaseModuleState? expected = state.GetModule(slot);
            BaseModuleState? actual = restored.GetModule(slot);
            if (expected is null)
            {
                Assert.Null(actual);
                continue;
            }

            Assert.NotNull(actual);
            Assert.Equal(expected.Type, actual!.Type);
            Assert.Equal(expected.Tier, actual.Tier);
            Assert.Equal(expected.Status, actual.Status);
            Assert.Equal(expected.Enabled, actual.Enabled);
            Assert.Equal(expected.Durability, actual.Durability, 6);
            Assert.Equal(expected.BuildProgressTicks, actual.BuildProgressTicks);
            Assert.Equal(expected.BuildTicksRequired, actual.BuildTicksRequired);
            Assert.Equal(expected.UpgradeTier, actual.UpgradeTier);
            Assert.Equal(expected.UpgradeProgressTicks, actual.UpgradeProgressTicks);
            Assert.Equal(expected.UpgradeTicksRequired, actual.UpgradeTicksRequired);
            Assert.Equal(expected.WorkTicks, actual.WorkTicks);
            Assert.Equal(expected.CycleCount, actual.CycleCount);
        }

        for (int slot = 0; slot < state.Stockpile.CapacitySlots; slot++)
        {
            ItemStack? expected = state.Stockpile.GetSlot(slot);
            ItemStack? actual = restored.Stockpile.GetSlot(slot);
            if (expected is null)
            {
                Assert.Null(actual);
                continue;
            }

            Assert.Equal(expected.ItemId, actual!.ItemId);
            Assert.Equal(expected.Count, actual.Count);
            Assert.Equal(expected.DurabilityPercent, actual.DurabilityPercent);
            Assert.Equal(expected.Energy, actual.Energy);
            Assert.Equal(expected.GiftId, actual.GiftId);
            Assert.Equal(expected.ExtraWeightKg, actual.ExtraWeightKg, 6);
        }

        BaseStatsSummary expectedStats = BaseSystem.GetStats(state);
        BaseStatsSummary actualStats = BaseSystem.GetStats(restored);
        Assert.Equal(expectedStats.PowerGenerated, actualStats.PowerGenerated, 6);
        Assert.Equal(expectedStats.PowerDemand, actualStats.PowerDemand, 6);
        Assert.Equal(expectedStats.ActiveModules, actualStats.ActiveModules);
        Assert.Equal(expectedStats.UnpoweredModules, actualStats.UnpoweredModules);
        Assert.Equal(expectedStats.DefenseRating, actualStats.DefenseRating, 6);
        Assert.Equal(expectedStats.ShieldCapacity, actualStats.ShieldCapacity, 6);
        Assert.Equal(expectedStats.MaxCrew, actualStats.MaxCrew);
        Assert.Equal(expectedStats.Comfort, actualStats.Comfort, 6);
    }

    [Fact]
    public void RestoredState_ContinuesSimulationIdentically()
    {
        BaseState original = CreateRichState();
        string json = BaseSystem.ToJson(original);
        BaseState restored = BaseSystem.ReadJson(json);
        Assert.Equal(json, BaseSystem.ToJson(restored));

        BaseTickResult originalTick = BaseSystem.Tick(original, 100);
        BaseTickResult restoredTick = BaseSystem.Tick(restored, 100);
        Assert.True(originalTick.Valid);
        Assert.True(restoredTick.Valid);
        Assert.Equal(originalTick.TickNumber, restoredTick.TickNumber);
        Assert.Equal(originalTick.Mined, restoredTick.Mined);
        Assert.Equal(originalTick.Produced, restoredTick.Produced);
        Assert.Equal(originalTick.Consumed, restoredTick.Consumed);
        Assert.Equal(originalTick.Population, restoredTick.Population);
        Assert.Equal(originalTick.Morale, restoredTick.Morale);
        Assert.Equal(originalTick.ConstructionsCompleted, restoredTick.ConstructionsCompleted);
        Assert.Equal(originalTick.UpgradesCompleted, restoredTick.UpgradesCompleted);
        Assert.Equal(BaseSystem.ToJson(original), BaseSystem.ToJson(restored));
    }

    [Fact]
    public void JsonSerialization_IsCultureIndependent()
    {
        BaseState state = CreateRichState();
        CultureInfo originalCulture = CultureInfo.CurrentCulture;
        CultureInfo originalUiCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
            string invariantJson = BaseSystem.ToJson(state);

            CultureInfo.CurrentCulture = new CultureInfo("ru-RU");
            CultureInfo.CurrentUICulture = new CultureInfo("ru-RU");
            string russianJson = BaseSystem.ToJson(state);
            Assert.Equal(invariantJson, russianJson);

            BaseState restored = BaseSystem.ReadJson(russianJson);
            Assert.Equal(invariantJson, BaseSystem.ToJson(restored));
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
            CultureInfo.CurrentUICulture = originalUiCulture;
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("123")]
    public void FromJson_RejectsBrokenInput(string json)
    {
        Assert.Throws<InvalidDataException>(() => BaseSaveState.FromJson(json));
        Assert.False(BaseSaveState.TryFromJson(json, out BaseSaveState? state));
        Assert.Null(state);
        Assert.Throws<InvalidDataException>(() => BaseSystem.ReadJson(json));
        Assert.False(BaseSystem.TryReadJson(json, out BaseState? restored));
        Assert.Null(restored);
    }

    [Fact]
    public void FromJson_RejectsNullArguments()
    {
        Assert.Throws<ArgumentNullException>(() => BaseSaveState.FromJson(null!));
        Assert.False(BaseSaveState.TryFromJson(null, out _));
        Assert.Throws<ArgumentNullException>(() => BaseSystem.ReadJson(null!));
        Assert.False(BaseSystem.TryReadJson(null, out _));
        Assert.Throws<ArgumentNullException>(() => BaseSystem.FromSave(null!));
    }

    [Fact]
    public void ReadJson_RejectsMissingOrIncompatibleSchema()
    {
        Assert.Throws<InvalidDataException>(() => BaseSystem.ReadJson("{}"));
        Assert.Throws<InvalidDataException>(() => BaseSystem.ReadJson("{\"schemaVersion\":0}"));
        Assert.False(BaseSystem.TryReadJson("{\"schemaVersion\":999}", out _));

        BaseState state = CreateRichState();
        BaseSaveState save = BaseSaveState.FromJson(BaseSystem.ToJson(state));
        save.SchemaVersion = 2;
        InvalidDataException ex = Assert.Throws<InvalidDataException>(() => BaseSystem.FromSave(save));
        Assert.Contains("Несовместимая версия схемы баз", ex.Message);
    }

    [Fact]
    public void FromSave_RejectsTamperedSiteAndForbiddenSites()
    {
        BaseState spaceState = BaseTestKit.NewState(OrbitalSite());
        BaseSaveState spaceSave = BaseSaveState.FromJson(BaseSystem.ToJson(spaceState));

        BaseSaveState gas = CloneSave(spaceSave);
        gas.PlanetType = (int)PlanetType.GasGiant;
        InvalidDataException gasEx = Assert.Throws<InvalidDataException>(() => BaseSystem.FromSave(gas));
        Assert.Contains("Газовые гиганты", gasEx.Message);

        BaseSaveState star = CloneSave(spaceSave);
        star.Kind = BaseSiteKind.Star;
        Assert.Throws<InvalidDataException>(() => BaseSystem.FromSave(star));

        BaseSaveState badKind = CloneSave(spaceSave);
        badKind.Kind = (BaseSiteKind)999;
        Assert.Throws<InvalidDataException>(() => BaseSystem.FromSave(badKind));

        BaseSaveState badPlanet = CloneSave(spaceSave);
        badPlanet.PlanetType = 999;
        Assert.Throws<InvalidDataException>(() => BaseSystem.FromSave(badPlanet));

        BaseSaveState mismatched = CloneSave(spaceSave);
        mismatched.Kind = spaceSave.Kind == BaseSiteKind.Orbital ? BaseSiteKind.Asteroid : BaseSiteKind.Orbital;
        InvalidDataException mismatchEx = Assert.Throws<InvalidDataException>(() => BaseSystem.FromSave(mismatched));
        Assert.Contains("не совпадает", mismatchEx.Message);

        BaseSaveState planetaryWithoutType = CloneSave(spaceSave);
        planetaryWithoutType.Kind = BaseSiteKind.Planetary;
        planetaryWithoutType.PlanetType = -1;
        Assert.Throws<InvalidDataException>(() => BaseSystem.FromSave(planetaryWithoutType));

        BaseSaveState negativeIndex = CloneSave(spaceSave);
        negativeIndex.GalaxyIndex = -1;
        Assert.Throws<InvalidDataException>(() => BaseSystem.FromSave(negativeIndex));

        BaseState planetaryState = BaseTestKit.NewState(PlanetarySite());
        BaseSaveState planetarySave = BaseSaveState.FromJson(BaseSystem.ToJson(planetaryState));
        BaseSaveState wrongKind = CloneSave(planetarySave);
        wrongKind.Kind = BaseSiteKind.Orbital;
        Assert.Throws<InvalidDataException>(() => BaseSystem.FromSave(wrongKind));
    }

    [Fact]
    public void FromSave_ClampsScalarFieldsAndName()
    {
        BaseState state = BaseTestKit.NewState(OrbitalSite());
        BaseTestKit.Build(state, 0, BaseModuleType.Generator, 1);
        BaseTestKit.Build(state, 1, BaseModuleType.Storage, 1);
        BaseTestKit.Build(state, 2, BaseModuleType.Habitat, 1);
        BaseTestKit.Build(state, 3, BaseModuleType.Defense, 1);
        BaseTestKit.Build(state, 4, BaseModuleType.Hangar, 1);
        BaseSaveState save = BaseSaveState.FromJson(BaseSystem.ToJson(state));

        save.TickCount = -5;
        save.Population = 999999;
        save.Morale = 500.0;
        save.Fuel = 1e9;
        save.ShieldCharge = -10.0;
        save.GrowthProgressTicks = 99999;
        save.RationTimerTicks = -5;
        save.Name = "   ";
        BaseState restored = BaseSystem.FromSave(save);
        Assert.Equal(0, restored.TickCount);
        Assert.Equal(BaseSystem.MaxPopulation, restored.Population);
        Assert.Equal(100.0, restored.Morale, 6);
        Assert.Equal(BaseSystem.GetStats(restored).FuelCapacity, restored.Fuel, 6);
        Assert.Equal(100.0, restored.Fuel, 6);
        Assert.Equal(0.0, restored.ShieldCharge, 6);
        Assert.Equal(BaseSystem.GrowthPeriodTicks, restored.GrowthProgressTicks);
        Assert.Equal(0, restored.RationTimerTicks);
        Assert.Equal(BaseMessages.DefaultBaseName(restored.Site), restored.Name);

        save.Morale = double.NaN;
        save.Fuel = -50.0;
        save.ShieldCharge = 1e9;
        save.GrowthProgressTicks = -7;
        save.RationTimerTicks = 999;
        save.Name = new string('Я', 300);
        restored = BaseSystem.FromSave(save);
        Assert.Equal(BaseSystem.InitialMorale, restored.Morale, 6);
        Assert.Equal(0.0, restored.Fuel, 6);
        Assert.Equal(40.0, restored.ShieldCharge, 6);
        Assert.Equal(0, restored.GrowthProgressTicks);
        Assert.Equal(BaseSystem.RationPeriodTicks, restored.RationTimerTicks);
        Assert.Equal(BaseSystem.MaxNameLength, restored.Name.Length);
    }

    [Fact]
    public void FromSave_DropsInvalidModulesAndNormalizesState()
    {
        BaseSite site = OrbitalSite();
        BaseSaveState save = BaseSaveState.FromJson(BaseSystem.ToJson(BaseTestKit.NewState(site)));
        save.Modules = new List<BaseModuleSaveData>
        {
            new() { SlotIndex = -1, Type = BaseModuleType.Generator, Tier = 1, Status = BaseModuleStatus.Operational, Durability = 100 },
            new() { SlotIndex = 99, Type = BaseModuleType.Generator, Tier = 1, Status = BaseModuleStatus.Operational, Durability = 100 },
            new() { SlotIndex = 0, Type = (BaseModuleType)999, Tier = 1, Status = BaseModuleStatus.Operational, Durability = 100 },
            new() { SlotIndex = 1, Type = BaseModuleType.Generator, Tier = 0, Status = BaseModuleStatus.Operational, Durability = 100 },
            new() { SlotIndex = 2, Type = BaseModuleType.Generator, Tier = 4, Status = BaseModuleStatus.Operational, Durability = 100 },
            new() { SlotIndex = 3, Type = BaseModuleType.Greenhouse, Tier = 1, Status = BaseModuleStatus.Operational, Durability = 80 },
            new() { SlotIndex = 0, Type = BaseModuleType.Generator, Tier = 1, Status = BaseModuleStatus.Operational, Enabled = true, Durability = 9999, BuildProgressTicks = -50, WorkTicks = -5, CycleCount = 999999999 },
            new() { SlotIndex = 0, Type = BaseModuleType.Storage, Tier = 1, Status = BaseModuleStatus.Operational, Durability = 80 },
            new() { SlotIndex = 1, Type = BaseModuleType.Habitat, Tier = 1, Status = BaseModuleStatus.Destroyed, Durability = 9999 },
            new() { SlotIndex = 2, Type = BaseModuleType.Sensor, Tier = 1, Status = BaseModuleStatus.Operational, Durability = 0 },
            new() { SlotIndex = 4, Type = BaseModuleType.Storage, Tier = 1, Status = BaseModuleStatus.Operational, Durability = double.NaN },
            new() { SlotIndex = 5, Type = BaseModuleType.Defense, Tier = 1, Status = BaseModuleStatus.UnderConstruction, Durability = 100, BuildProgressTicks = 9999 },
        };

        BaseState restored = BaseSystem.FromSave(save);
        BaseModuleState? generator = restored.GetModule(0);
        Assert.NotNull(generator);
        Assert.Equal(BaseModuleType.Generator, generator!.Type);
        Assert.Equal(100.0, generator.Durability, 6);
        Assert.Equal(0, generator.WorkTicks);
        Assert.Equal(999_999_999, generator.CycleCount);
        Assert.Equal(BaseModuleStatus.Operational, generator.Status);
        Assert.Equal(BaseModuleStatus.Destroyed, restored.GetModule(1)!.Status);
        Assert.Equal(0.0, restored.GetModule(1)!.Durability, 6);
        Assert.Equal(BaseModuleStatus.Destroyed, restored.GetModule(2)!.Status);
        Assert.Equal(0.0, restored.GetModule(2)!.Durability, 6);
        Assert.Null(restored.GetModule(3));
        BaseModuleState? storage = restored.GetModule(4);
        Assert.NotNull(storage);
        Assert.Equal(BaseCatalog.Get(BaseModuleType.Storage, 1).MaxDurability, storage!.Durability, 6);
        Assert.Null(restored.GetModule(5));
        Assert.Equal(1, restored.CountModules(BaseModuleType.Generator));
        Assert.Equal(20, restored.Stockpile.CapacitySlots);
        Assert.Equal(400.0, restored.Stockpile.MaxWeightKg);
    }

    [Fact]
    public void FromSave_ValidatesQueueAndDropsOrphans()
    {
        BaseSite site = OrbitalSite();
        BaseState state = BaseTestKit.NewState(site);
        BaseTestKit.BuildRaw(state, 0, BaseModuleType.Generator);
        BaseSaveState save = BaseSaveState.FromJson(BaseSystem.ToJson(state));
        save.Queue![0].ProgressTicks = 99999;
        BaseState restored = BaseSystem.FromSave(save);
        BaseModuleState module = restored.GetModule(0)!;
        Assert.Equal(module.BuildTicksRequired, module.BuildProgressTicks);
        Assert.Equal(module.BuildTicksRequired, restored.BuildQueue[0].ProgressTicks);
        BaseTickResult tick = BaseSystem.Tick(restored, 1);
        Assert.Equal(1, tick.ConstructionsCompleted);
        Assert.Equal(BaseModuleStatus.Operational, module.Status);

        BaseState state2 = BaseTestKit.NewState(site);
        BaseTestKit.BuildRaw(state2, 0, BaseModuleType.Generator);
        BaseSaveState save2 = BaseSaveState.FromJson(BaseSystem.ToJson(state2));
        save2.Queue![0].ProgressTicks = -10;
        BaseState restored2 = BaseSystem.FromSave(save2);
        Assert.Equal(0, restored2.GetModule(0)!.BuildProgressTicks);
        Assert.Equal(0, restored2.BuildQueue[0].ProgressTicks);

        BaseSaveState mismatched = BaseSaveState.FromJson(BaseSystem.ToJson(state2));
        mismatched.Queue![0].Type = BaseModuleType.Sensor;
        BaseState restored3 = BaseSystem.FromSave(mismatched);
        Assert.Null(restored3.GetModule(0));
        Assert.Empty(restored3.BuildQueue);

        BaseSaveState noQueue = BaseSaveState.FromJson(BaseSystem.ToJson(state2));
        noQueue.Queue = new List<BaseOrderSaveData>();
        BaseState restored4 = BaseSystem.FromSave(noQueue);
        Assert.Null(restored4.GetModule(0));
        Assert.Empty(restored4.BuildQueue);

        BaseState upgradeState = BaseTestKit.NewState(site);
        BaseTestKit.Build(upgradeState, 0, BaseModuleType.Generator, 1);
        BaseTestKit.GiveCost(upgradeState, BaseTestKit.Def(BaseModuleType.Generator, 2));
        Assert.True(BaseSystem.StartUpgrade(upgradeState, 0).Success);
        BaseTickResult partial = BaseSystem.Tick(upgradeState, 5);
        Assert.True(partial.Valid);
        BaseSaveState upgradeSave = BaseSaveState.FromJson(BaseSystem.ToJson(upgradeState));
        upgradeSave.Queue![0].ProgressTicks = 999999;
        BaseState restoredUpgrade = BaseSystem.FromSave(upgradeSave);
        BaseModuleState upgradedModule = restoredUpgrade.GetModule(0)!;
        Assert.Equal(2, upgradedModule.UpgradeTier);
        Assert.Equal(upgradedModule.UpgradeTicksRequired, restoredUpgrade.BuildQueue[0].ProgressTicks);
        BaseSystem.Tick(restoredUpgrade, 1);
        Assert.Equal(2, upgradedModule.Tier);
        Assert.Equal(0, upgradedModule.UpgradeTier);
        Assert.Empty(restoredUpgrade.BuildQueue);

        BaseSaveState orphanUpgrade = BaseSaveState.FromJson(BaseSystem.ToJson(upgradeState));
        orphanUpgrade.Queue = new List<BaseOrderSaveData>();
        BaseState restoredOrphan = BaseSystem.FromSave(orphanUpgrade);
        Assert.Equal(0, restoredOrphan.GetModule(0)!.UpgradeTier);
        Assert.Equal(0, restoredOrphan.GetModule(0)!.UpgradeTicksRequired);
        Assert.Equal(1, restoredOrphan.GetModule(0)!.Tier);
    }

    [Fact]
    public void FromSave_LimitsQueueLengthToMaximum()
    {
        BaseSite site = OrbitalSite();
        BaseSaveState save = BaseSaveState.FromJson(BaseSystem.ToJson(BaseTestKit.NewState(site)));
        BaseModuleType[] types =
        {
            BaseModuleType.Generator,
            BaseModuleType.Storage,
            BaseModuleType.Fabricator,
            BaseModuleType.Hangar,
            BaseModuleType.Habitat,
        };
        save.Modules = new List<BaseModuleSaveData>();
        save.Queue = new List<BaseOrderSaveData>();
        for (int slot = 0; slot < types.Length; slot++)
        {
            save.Modules.Add(new BaseModuleSaveData
            {
                SlotIndex = slot,
                Type = types[slot],
                Tier = 1,
                Status = BaseModuleStatus.UnderConstruction,
                Enabled = true,
                Durability = BaseCatalog.Get(types[slot], 1).MaxDurability,
                BuildProgressTicks = 1,
            });
            save.Queue.Add(new BaseOrderSaveData
            {
                Kind = BaseWorkOrderKind.Construct,
                SlotIndex = slot,
                Type = types[slot],
                TargetTier = 1,
                ProgressTicks = 1,
                RequiredTicks = 999999,
            });
        }

        BaseState restored = BaseSystem.FromSave(save);
        Assert.Equal(BaseSystem.MaxQueueLength, restored.BuildQueue.Count);
        for (int slot = 0; slot < BaseSystem.MaxQueueLength; slot++)
        {
            Assert.NotNull(restored.GetModule(slot));
            Assert.Equal(restored.GetModule(slot)!.BuildTicksRequired, restored.BuildQueue[slot].RequiredTicks);
            Assert.Equal(1, restored.BuildQueue[slot].ProgressTicks);
        }

        Assert.Null(restored.GetModule(4));
    }

    [Fact]
    public void FromSave_ClampsStockpileAndUsesCanonicalCapacity()
    {
        BaseSite site = OrbitalSite();
        BaseState empty = BaseTestKit.NewState(site);
        BaseSaveState save = BaseSaveState.FromJson(BaseSystem.ToJson(empty));
        save.Stockpile = new ContainerSaveData
        {
            CapacitySlots = 999,
            MaxWeightKg = 999999.0,
            Slots = new List<StackSaveData?>
            {
                new() { ItemId = 9999, Count = 5 },
                new() { ItemId = ItemDefs.StoneId, Count = 0 },
                new() { ItemId = ItemDefs.IronOreId, Count = 999, DurabilityPercent = 999, Energy = 50 },
                new() { ItemId = ItemDefs.WaterId, Count = -5 },
                new() { ItemId = ItemDefs.GiftBoxId, Count = 5, DurabilityPercent = 999, Energy = 99, GiftId = -3, ExtraWeightKg = 50.0 },
                new() { ItemId = ItemDefs.IronOreId, Count = 50 },
                new() { ItemId = ItemDefs.IronOreId, Count = 50 },
                new() { ItemId = ItemDefs.IronOreId, Count = 50 },
                new() { ItemId = ItemDefs.IronOreId, Count = 50 },
            },
        };

        BaseState restored = BaseSystem.FromSave(save);
        Assert.Equal(8, restored.Stockpile.CapacitySlots);
        Assert.Equal(200.0, restored.Stockpile.MaxWeightKg);
        Assert.True(restored.Stockpile.WeightKg <= 200.0 + 1e-9);
        Assert.Equal(150, restored.Stockpile.CountOf(ItemDefs.IronOreId));
        Assert.Equal(0, restored.Stockpile.CountOf(ItemDefs.StoneId));
        Assert.Equal(0, restored.Stockpile.CountOf(ItemDefs.WaterId));
        Assert.Equal(1, restored.Stockpile.CountOf(ItemDefs.GiftBoxId));
        ItemStack? gift = FindGiftBox(restored);
        Assert.NotNull(gift);
        Assert.Equal(1, gift!.Count);
        Assert.Equal(100, gift.DurabilityPercent);
        Assert.Equal(0, gift.Energy);
        Assert.Equal(0, gift.GiftId);
        Assert.Equal(0.0, gift.ExtraWeightKg, 6);
        for (int i = 0; i < restored.Stockpile.CapacitySlots; i++)
        {
            ItemStack? stack = restored.Stockpile.GetSlot(i);
            if (stack is not null && stack.ItemId == ItemDefs.IronOreId)
            {
                Assert.InRange(stack.Count, 1, 50);
            }
        }

        BaseState withStorage = BaseTestKit.NewState(site);
        BaseTestKit.Build(withStorage, 0, BaseModuleType.Storage, 1);
        BaseTestKit.Give(withStorage, ItemDefs.IronOreId, 300);
        BaseSaveState storageSave = BaseSaveState.FromJson(BaseSystem.ToJson(withStorage));
        storageSave.Modules = new List<BaseModuleSaveData>();
        BaseState shrunk = BaseSystem.FromSave(storageSave);
        Assert.Equal(8, shrunk.Stockpile.CapacitySlots);
        Assert.Equal(200.0, shrunk.Stockpile.MaxWeightKg);
        Assert.True(shrunk.Stockpile.WeightKg <= 200.0 + 1e-9);
        Assert.True(shrunk.Stockpile.CountOf(ItemDefs.IronOreId) <= 150);
    }

    [Fact]
    public void FromSave_ValidatesContributors()
    {
        BaseSite site = OrbitalSite();
        BaseSaveState save = BaseSaveState.FromJson(BaseSystem.ToJson(BaseTestKit.NewState(site)));
        save.Contributors = new List<BaseContributorSaveData>
        {
            new() { ContributorId = -5, ItemsContributed = 10, ValueCredited = 10 },
            new() { ContributorId = 5, ItemsContributed = -10, ValueCredited = double.NaN },
            new() { ContributorId = 2, ItemsContributed = 3, ValueCredited = 50 },
            new() { ContributorId = 2, ItemsContributed = 999, ValueCredited = 999 },
            new() { ContributorId = 1, ItemsContributed = 4, ValueCredited = -100 },
        };
        for (int id = 10; id < 90; id++)
        {
            save.Contributors.Add(new BaseContributorSaveData { ContributorId = id, ItemsContributed = 1, ValueCredited = 1 });
        }

        BaseState restored = BaseSystem.FromSave(save);
        Assert.Equal(BaseSystem.MaxContributors, restored.Contributors.Count);
        Assert.Equal(1, restored.Contributors[0].ContributorId);
        Assert.Equal(0.0, restored.Contributors[0].ValueCredited, 6);
        Assert.Equal(2, restored.Contributors[1].ContributorId);
        Assert.Equal(3, restored.Contributors[1].ItemsContributed);
        Assert.Equal(50.0, restored.Contributors[1].ValueCredited, 6);
        Assert.Equal(5, restored.Contributors[2].ContributorId);
        Assert.Equal(0, restored.Contributors[2].ItemsContributed);
        Assert.Equal(0.0, restored.Contributors[2].ValueCredited, 6);
        for (int i = 1; i < restored.Contributors.Count; i++)
        {
            Assert.True(restored.Contributors[i - 1].ContributorId < restored.Contributors[i].ContributorId);
        }
    }

    [Fact]
    public void CoreBaseSources_DoNotUseForbiddenApis()
    {
        string? root = FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root), "Не найден корень репозитория (DarkSpace.sln).");
        string basesDir = Path.Combine(root!, "src", "Core", "Bases");
        string[] files = Directory.GetFiles(basesDir, "*.cs");
        Assert.NotEmpty(files);

        string[] forbidden =
        {
            "DateTime.Now",
            "DateTime.UtcNow",
            "DateTimeOffset.Now",
            "DateTimeOffset.UtcNow",
            "Environment.TickCount",
            "System.Random",
            "new Random(",
            "Random.Shared",
            "Guid.NewGuid",
            "GetHashCode",
            "Godot",
            "Console.WriteLine",
            "Math.Pow",
            "Math.Exp",
            "WorldSimulation",
            "SimulationSnapshot",
            "SnapshotDigest",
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

    private static BaseState CreateRichState()
    {
        BaseSite site = PlanetarySite();
        BaseState state = BaseTestKit.NewState(site);
        BaseTestKit.Build(state, 0, BaseModuleType.Generator, 2);
        BaseTestKit.Build(state, 1, BaseModuleType.Habitat, 1);
        BaseTestKit.Build(state, 2, BaseModuleType.Storage, 1);
        BaseTestKit.Build(state, 3, BaseModuleType.Fabricator, 1);
        BaseTestKit.Build(state, 4, BaseModuleType.Drill, 1);
        BaseTestKit.Build(state, 5, BaseModuleType.Defense, 1);
        BaseTestKit.Build(state, 6, BaseModuleType.Hangar, 1);
        BaseSystem.SetPopulation(state, 2);
        BaseTestKit.Give(state, ItemDefs.PlantFoodId, 100, 2);
        BaseTestKit.Give(state, ItemDefs.WaterId, 100, 5);
        BaseTestKit.Give(state, ItemDefs.IceId, 5, 2);
        BaseTestKit.Give(state, ItemDefs.IronOreId, 20, 5);
        BaseSystem.Tick(state, 50);

        BaseTestKit.GiveCost(state, BaseTestKit.Def(BaseModuleType.Sensor, 1));
        BaseResult startSensor = BaseSystem.StartConstruction(state, 7, BaseModuleType.Sensor, 1);
        Assert.True(startSensor.Success, startSensor.Message);
        BaseSystem.Tick(state, 20);

        BaseTestKit.GiveCost(state, BaseTestKit.Def(BaseModuleType.Fabricator, 2));
        BaseResult startUpgrade = BaseSystem.StartUpgrade(state, 3);
        Assert.True(startUpgrade.Success, startUpgrade.Message);
        BaseSystem.Tick(state, 5);

        BaseDamageResult damage = BaseSystem.ApplyDamage(state, 60.0);
        Assert.True(damage.Valid, damage.Message);
        Assert.NotNull(state.GetModule(7));
        Assert.Equal(BaseModuleStatus.UnderConstruction, state.GetModule(7)!.Status);
        Assert.Equal(2, state.GetModule(3)!.UpgradeTier);
        Assert.Equal(2, state.GetModule(0)!.Tier);
        Assert.Equal(3, state.Contributors.Count);
        Assert.Equal(0, state.Contributors[0].ContributorId);
        Assert.Equal(2, state.Contributors[1].ContributorId);
        Assert.Equal(5, state.Contributors[2].ContributorId);
        return state;
    }

    private static BaseSaveState CloneSave(BaseSaveState source)
        => BaseSaveState.FromJson(BaseSaveState.ToJson(source));

    private static ItemStack? FindGiftBox(BaseState state)
    {
        for (int i = 0; i < state.Stockpile.CapacitySlots; i++)
        {
            ItemStack? stack = state.Stockpile.GetSlot(i);
            if (stack is not null && stack.ItemId == ItemDefs.GiftBoxId)
            {
                return stack;
            }
        }

        return null;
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
