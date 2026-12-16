using System;
using DarkSpace.Core.Bases;
using DarkSpace.Core.Data;
using DarkSpace.Core.Inventory;
using Xunit;

namespace DarkSpace.Tests.Unit;

internal static class BaseTestKit
{
    public const ulong WorldSeed = 0xBA5E5EEDUL;

    public static BaseSite FindOrbitalSite(BaseSiteKind kind, BaseSiteSize? size = null)
    {
        for (int body = 0; body < 12; body++)
        {
            for (ulong anchor = 0; anchor < 64; anchor++)
            {
                BaseSite site = BaseSiteGenerator.GenerateOrbital(WorldSeed, 0, 1, body, anchor);
                if (site.Kind == kind && (!size.HasValue || site.Size == size.Value))
                {
                    return site;
                }
            }
        }

        throw new InvalidOperationException($"Не найдена космическая площадка {kind} размера {size}.");
    }

    public static BaseSite FindPlanetarySite(PlanetType type, BaseSiteSize? size = null)
    {
        for (int body = 0; body < 12; body++)
        {
            for (ulong anchor = 0; anchor < 64; anchor++)
            {
                BaseSite site = BaseSiteGenerator.GeneratePlanetary(WorldSeed, 0, 1, body, type, anchor);
                if (!size.HasValue || site.Size == size.Value)
                {
                    return site;
                }
            }
        }

        throw new InvalidOperationException($"Не найдена планетарная площадка {type} размера {size}.");
    }

    public static BaseSite Normalize(BaseSite site, int build = 100, int power = 100, int defense = 0)
        => site with { Restrictions = new BaseSiteRestrictions(build, power, defense, site.SlotCount) };

    public static BaseState NewState(BaseSite site, int population = 0, string? name = "Тестовая база")
        => BaseSystem.CreateState(site, name, population);

    public static BaseModuleDefinition Def(BaseModuleType type, int tier = 1) => BaseCatalog.Get(type, tier);

    public static void Give(BaseState state, int itemId, int count, int contributorId = 0)
    {
        BaseResult result = BaseSystem.Contribute(state, contributorId, itemId, count);
        Assert.True(result.Success, result.Message);
    }

    public static void GiveCost(BaseState state, BaseModuleDefinition definition)
    {
        for (int i = 0; i < definition.Cost.Count; i++)
        {
            Give(state, definition.Cost[i].ItemId, definition.Cost[i].Count);
        }
    }

    public static void BuildRaw(BaseState state, int slot, BaseModuleType type, int tier = 1)
    {
        BaseModuleDefinition definition = Def(type, tier);
        GiveCost(state, definition);
        BaseResult start = BaseSystem.StartConstruction(state, slot, type, tier);
        Assert.True(start.Success, start.Message);
    }

    public static BaseModuleState Build(BaseState state, int slot, BaseModuleType type, int tier = 1)
    {
        BuildRaw(state, slot, type, tier);
        BaseModuleState? module = state.GetModule(slot);
        Assert.NotNull(module);
        BaseTickResult tick = BaseSystem.Tick(state, module!.BuildTicksRequired);
        Assert.True(tick.Valid, tick.Message);
        Assert.Equal(BaseModuleStatus.Operational, module.Status);
        return module;
    }

    public static BaseState CreatePoweredSite(BaseSite site, params (int Slot, BaseModuleType Type, int Tier)[] modules)
    {
        BaseState state = NewState(site);
        foreach ((int slot, BaseModuleType type, int tier) in modules)
        {
            Build(state, slot, type, tier);
        }

        return state;
    }

    public static void Close(double expected, double actual, double tolerance = 1e-6)
    {
        Assert.True(
            Math.Abs(expected - actual) <= tolerance,
            $"Ожидалось {expected}, получено {actual} (допуск {tolerance}).");
    }
}

public sealed class BaseConstructionTests
{
    [Fact]
    public void CreateState_SetsDefaultsAndNormalizesName()
    {
        BaseSite site = BaseTestKit.Normalize(BaseTestKit.FindOrbitalSite(BaseSiteKind.Orbital, BaseSiteSize.Small));
        BaseState state = BaseSystem.CreateState(site, null, 2);

        Assert.Equal(BaseMessages.DefaultBaseName(site), state.Name);
        Assert.StartsWith("База ", state.Name);
        Assert.Equal(2, state.Population);
        Assert.Equal(BaseSystem.InitialMorale, state.Morale);
        Assert.Equal(0, state.TickCount);
        Assert.Equal(0.0, state.Fuel);
        Assert.Equal(0.0, state.ShieldCharge);
        Assert.Equal(BaseSystem.DefaultStockpileSlots, state.Stockpile.CapacitySlots);
        Assert.Equal(BaseSystem.DefaultStockpileWeightKg, state.Stockpile.MaxWeightKg);
        Assert.True(state.Stockpile.IsEmpty);
        Assert.Equal(site.SlotCount, state.Modules.Count);
        Assert.Empty(state.BuildQueue);
        Assert.Empty(state.Contributors);
        Assert.All(state.Modules, module => Assert.Null(module));
        Assert.Same(site, state.Site);
        Assert.Null(state.GetModule(-1));
        Assert.Null(state.GetModule(99));

        string longName = new string('Ж', 200);
        Assert.True(BaseSystem.TryCreateState(site, out BaseState? named, out BaseResult result, "  Имя  ", 1));
        Assert.True(result.Success);
        Assert.Equal("Имя", named!.Name);

        BaseState trimmed = BaseSystem.CreateState(site, longName);
        Assert.Equal(BaseSystem.MaxNameLength, trimmed.Name.Length);

        BaseState defaulted = BaseSystem.CreateState(site, "   ", 1);
        Assert.Equal(BaseMessages.DefaultBaseName(site), defaulted.Name);
    }

    [Fact]
    public void StartConstruction_DeductsResourcesAndCompletesOnTicks()
    {
        BaseSite site = BaseTestKit.Normalize(BaseTestKit.FindOrbitalSite(BaseSiteKind.Orbital, BaseSiteSize.Large));
        BaseState state = BaseTestKit.NewState(site);
        BaseModuleDefinition def = BaseTestKit.Def(BaseModuleType.Generator);

        BaseTestKit.GiveCost(state, def);
        BaseTestKit.Give(state, ItemDefs.IronOreId, 1);
        int ironBefore = state.Stockpile.CountOf(ItemDefs.IronOreId);
        int copperBefore = state.Stockpile.CountOf(ItemDefs.CopperId);
        int stoneBefore = state.Stockpile.CountOf(ItemDefs.StoneId);

        BaseResult start = BaseSystem.StartConstruction(state, 0, BaseModuleType.Generator, 1);
        Assert.True(start.Success, start.Message);
        Assert.Equal(0, start.SlotIndex);
        Assert.Equal(BaseErrorCode.None, start.Code);
        Assert.Equal(string.Empty, start.Message);

        int ironCost = 0;
        int copperCost = 0;
        int stoneCost = 0;
        foreach (BaseResourceCost cost in def.Cost)
        {
            if (cost.ItemId == ItemDefs.IronOreId)
            {
                ironCost = cost.Count;
            }
            else if (cost.ItemId == ItemDefs.CopperId)
            {
                copperCost = cost.Count;
            }
            else if (cost.ItemId == ItemDefs.StoneId)
            {
                stoneCost = cost.Count;
            }
        }

        Assert.Equal(ironBefore - ironCost, state.Stockpile.CountOf(ItemDefs.IronOreId));
        Assert.Equal(copperBefore - copperCost, state.Stockpile.CountOf(ItemDefs.CopperId));
        Assert.Equal(stoneBefore - stoneCost, state.Stockpile.CountOf(ItemDefs.StoneId));

        BaseModuleState? module = state.GetModule(0);
        Assert.NotNull(module);
        Assert.Equal(BaseModuleType.Generator, module!.Type);
        Assert.Equal(1, module.Tier);
        Assert.Equal(BaseModuleStatus.UnderConstruction, module.Status);
        Assert.True(module.IsUnderConstruction);
        Assert.Equal(def.MaxDurability, module.Durability);
        Assert.Equal(0, module.BuildProgressTicks);
        int required = BaseSystem.GetEffectiveBuildTicks(site, def.BuildTicks);
        Assert.Equal(required, module.BuildTicksRequired);
        Assert.Equal(required, def.BuildTicks);
        Assert.Single(state.BuildQueue);
        BaseWorkOrder order = state.BuildQueue[0];
        Assert.Equal(BaseWorkOrderKind.Construct, order.Kind);
        Assert.Equal(0, order.SlotIndex);
        Assert.Equal(BaseModuleType.Generator, order.Type);
        Assert.Equal(1, order.TargetTier);
        Assert.Equal(required, order.RequiredTicks);
        Assert.Equal(0, order.ProgressTicks);
        Assert.False(module.Powered);
        Assert.False(module.IsActive);

        BaseTickResult partial = BaseSystem.Tick(state, required - 1);
        Assert.True(partial.Valid);
        Assert.Equal(required - 1, partial.TicksProcessed);
        Assert.Equal(required - 1, partial.TickNumber);
        Assert.Equal(BaseModuleStatus.UnderConstruction, module.Status);
        Assert.Equal(required - 1, module.BuildProgressTicks);
        Assert.Single(state.BuildQueue);
        Assert.Equal(0, partial.ConstructionsCompleted);
        Assert.Empty(partial.CompletedSlots);

        BaseTickResult done = BaseSystem.Tick(state, 1);
        Assert.True(done.Valid);
        Assert.Equal(1, done.ConstructionsCompleted);
        Assert.Equal(0, done.UpgradesCompleted);
        Assert.Equal(new[] { 0 }, done.CompletedSlots);
        Assert.Empty(state.BuildQueue);
        Assert.Equal(BaseModuleStatus.Operational, module.Status);
        Assert.Equal(required, module.BuildProgressTicks);
        Assert.True(module.Powered);
        Assert.True(module.IsActive);
        BaseStatsSummary stats = BaseSystem.GetStats(state);
        Assert.Equal(1, stats.ModuleCount);
        Assert.Equal(1, stats.OperationalModules);
        Assert.Equal(1, stats.ActiveModules);
        Assert.Equal(0, stats.UnpoweredModules);
        Assert.Equal(def.PowerOutput, stats.PowerGenerated);
    }

    [Fact]
    public void Queue_ProcessesOrdersSequentially()
    {
        BaseSite site = BaseTestKit.Normalize(BaseTestKit.FindOrbitalSite(BaseSiteKind.Orbital, BaseSiteSize.Large));
        BaseState state = BaseTestKit.NewState(site);
        BaseTestKit.BuildRaw(state, 0, BaseModuleType.Sensor);
        BaseTestKit.BuildRaw(state, 1, BaseModuleType.Sensor);

        BaseModuleState first = state.GetModule(0)!;
        BaseModuleState second = state.GetModule(1)!;
        Assert.Equal(2, state.BuildQueue.Count);

        BaseTickResult firstDone = BaseSystem.Tick(state, first.BuildTicksRequired);
        Assert.Equal(1, firstDone.ConstructionsCompleted);
        Assert.Equal(BaseModuleStatus.Operational, first.Status);
        Assert.Equal(BaseModuleStatus.UnderConstruction, second.Status);
        Assert.Equal(0, second.BuildProgressTicks);
        Assert.Single(state.BuildQueue);
        Assert.Equal(1, state.BuildQueue[0].SlotIndex);

        BaseTickResult secondDone = BaseSystem.Tick(state, second.BuildTicksRequired);
        Assert.Equal(1, secondDone.ConstructionsCompleted);
        Assert.Equal(BaseModuleStatus.Operational, second.Status);
        Assert.Empty(state.BuildQueue);
        Assert.Equal(first.BuildTicksRequired + second.BuildTicksRequired, state.TickCount);
    }

    [Fact]
    public void StartConstruction_Rejections_AreAtomicWithRussianMessages()
    {
        BaseSite site = BaseTestKit.Normalize(BaseTestKit.FindOrbitalSite(BaseSiteKind.Orbital, BaseSiteSize.Large));
        BaseState state = BaseTestKit.NewState(site);

        BaseResult outOfRange = BaseSystem.StartConstruction(state, 99, BaseModuleType.Generator);
        Assert.Equal(BaseErrorCode.SlotOutOfRange, outOfRange.Code);
        Assert.Contains("вне диапазона", outOfRange.Message);

        BaseResult unknownType = BaseSystem.StartConstruction(state, 0, (BaseModuleType)999);
        Assert.Equal(BaseErrorCode.UnknownModule, unknownType.Code);

        BaseResult badTierLow = BaseSystem.StartConstruction(state, 0, BaseModuleType.Generator, 0);
        Assert.Equal(BaseErrorCode.UnknownModule, badTierLow.Code);
        BaseResult badTierHigh = BaseSystem.StartConstruction(state, 0, BaseModuleType.Generator, 4);
        Assert.Equal(BaseErrorCode.UnknownModule, badTierHigh.Code);

        BaseResult insufficient = BaseSystem.StartConstruction(state, 0, BaseModuleType.Generator);
        Assert.Equal(BaseErrorCode.InsufficientResources, insufficient.Code);
        Assert.Contains("Не хватает ресурсов", insufficient.Message);
        Assert.Contains("Железная руда", insufficient.Message);
        Assert.Null(state.GetModule(0));
        Assert.Empty(state.BuildQueue);
        Assert.True(state.Stockpile.IsEmpty);

        BaseResult incompatible = BaseSystem.StartConstruction(state, 0, BaseModuleType.Greenhouse);
        Assert.Equal(BaseErrorCode.ModuleIncompatible, incompatible.Code);
        Assert.Contains("Оранжерея", incompatible.Message);
        Assert.Contains("орбита", incompatible.Message);
        Assert.Null(state.GetModule(0));
        Assert.Empty(state.BuildQueue);

        BaseResult drillIncompatible = BaseSystem.StartConstruction(state, 0, BaseModuleType.Drill);
        Assert.Equal(BaseErrorCode.ModuleIncompatible, drillIncompatible.Code);
        Assert.Null(state.GetModule(0));
        Assert.Empty(state.BuildQueue);

        BaseTestKit.Build(state, 0, BaseModuleType.Generator);
        BaseTestKit.GiveCost(state, BaseTestKit.Def(BaseModuleType.Sensor));
        int stoneBefore = state.Stockpile.CountOf(ItemDefs.IronOreId);
        BaseResult occupied = BaseSystem.StartConstruction(state, 0, BaseModuleType.Sensor);
        Assert.Equal(BaseErrorCode.SlotOccupied, occupied.Code);
        Assert.Contains("уже занят", occupied.Message);
        Assert.Equal(stoneBefore, state.Stockpile.CountOf(ItemDefs.IronOreId));
        Assert.Empty(state.BuildQueue);
    }

    [Fact]
    public void StartConstruction_EnforcesModuleLimitAndQueueLength()
    {
        BaseSite site = BaseTestKit.Normalize(BaseTestKit.FindOrbitalSite(BaseSiteKind.Asteroid, BaseSiteSize.Large));
        BaseState state = BaseTestKit.NewState(site);

        for (int slot = 0; slot < 4; slot++)
        {
            BaseTestKit.BuildRaw(state, slot, BaseModuleType.Generator);
        }

        BaseTestKit.GiveCost(state, BaseTestKit.Def(BaseModuleType.Generator));
        int ironBefore = state.Stockpile.CountOf(ItemDefs.IronOreId);
        BaseResult limit = BaseSystem.StartConstruction(state, 4, BaseModuleType.Generator);
        Assert.Equal(BaseErrorCode.ModuleLimitReached, limit.Code);
        Assert.Contains("лимит", limit.Message);
        Assert.Null(state.GetModule(4));
        Assert.Equal(4, state.BuildQueue.Count);
        Assert.Equal(ironBefore, state.Stockpile.CountOf(ItemDefs.IronOreId));

        BaseSite orbSite = BaseTestKit.Normalize(BaseTestKit.FindOrbitalSite(BaseSiteKind.Orbital, BaseSiteSize.Large));
        BaseState queueState = BaseTestKit.NewState(orbSite);
        BaseModuleType[] fillers =
        {
            BaseModuleType.Generator,
            BaseModuleType.Storage,
            BaseModuleType.Fabricator,
            BaseModuleType.Hangar,
        };
        for (int slot = 0; slot < fillers.Length; slot++)
        {
            BaseTestKit.BuildRaw(queueState, slot, fillers[slot]);
        }

        BaseTestKit.GiveCost(queueState, BaseTestKit.Def(BaseModuleType.Habitat));
        int habitatIronBefore = queueState.Stockpile.CountOf(ItemDefs.IronOreId);
        BaseResult full = BaseSystem.StartConstruction(queueState, 4, BaseModuleType.Habitat);
        Assert.Equal(BaseErrorCode.QueueFull, full.Code);
        Assert.Contains("Очередь", full.Message);
        Assert.Equal(4, queueState.BuildQueue.Count);
        Assert.Null(queueState.GetModule(4));
        Assert.Equal(habitatIronBefore, queueState.Stockpile.CountOf(ItemDefs.IronOreId));
    }

    [Fact]
    public void BuildTime_DependsOnSiteSpeed()
    {
        BaseSite baseSite = BaseTestKit.FindOrbitalSite(BaseSiteKind.Orbital, BaseSiteSize.Large);
        BaseSite fastSite = baseSite with { Restrictions = new BaseSiteRestrictions(200, 100, 0, baseSite.SlotCount) };
        BaseSite slowSite = baseSite with { Restrictions = new BaseSiteRestrictions(50, 100, 0, baseSite.SlotCount) };

        BaseModuleDefinition def = BaseTestKit.Def(BaseModuleType.Generator);
        Assert.Equal(30, BaseSystem.GetEffectiveBuildTicks(fastSite, def.BuildTicks));
        Assert.Equal(120, BaseSystem.GetEffectiveBuildTicks(slowSite, def.BuildTicks));
        Assert.Equal(1, BaseSystem.GetEffectiveBuildTicks(fastSite, 1));

        BaseState fastState = BaseTestKit.NewState(fastSite);
        BaseTestKit.BuildRaw(fastState, 0, BaseModuleType.Generator);
        Assert.Equal(30, fastState.GetModule(0)!.BuildTicksRequired);

        BaseState slowState = BaseTestKit.NewState(slowSite);
        BaseTestKit.BuildRaw(slowState, 0, BaseModuleType.Generator);
        Assert.Equal(120, slowState.GetModule(0)!.BuildTicksRequired);
    }

    [Fact]
    public void StartUpgrade_ProgressesUpdatesTierAndRejectsInvalid()
    {
        BaseSite site = BaseTestKit.Normalize(BaseTestKit.FindOrbitalSite(BaseSiteKind.Orbital, BaseSiteSize.Large));
        BaseState state = BaseTestKit.NewState(site);
        BaseModuleState generator = BaseTestKit.Build(state, 0, BaseModuleType.Generator, 1);
        Assert.Equal(40.0, BaseSystem.GetStats(state).PowerGenerated);

        BaseModuleDefinition tier2 = BaseTestKit.Def(BaseModuleType.Generator, 2);
        BaseTestKit.GiveCost(state, tier2);
        BaseResult start = BaseSystem.StartUpgrade(state, 0);
        Assert.True(start.Success, start.Message);
        Assert.Equal(2, generator.UpgradeTier);
        Assert.Equal(1, generator.Tier);
        Assert.Equal(BaseModuleStatus.Operational, generator.Status);
        int required = tier2.BuildTicks;
        Assert.Equal(required, generator.UpgradeTicksRequired);
        Assert.Single(state.BuildQueue);
        Assert.Equal(BaseWorkOrderKind.Upgrade, state.BuildQueue[0].Kind);
        Assert.Equal(2, state.BuildQueue[0].TargetTier);

        BaseResult busy = BaseSystem.StartUpgrade(state, 0);
        Assert.Equal(BaseErrorCode.ModuleBusy, busy.Code);
        Assert.Contains("занят", busy.Message);

        BaseTickResult partial = BaseSystem.Tick(state, required - 1);
        Assert.Equal(0, partial.UpgradesCompleted);
        Assert.Equal(1, generator.Tier);
        Assert.Equal(required - 1, generator.UpgradeProgressTicks);
        Assert.Equal(40.0, BaseSystem.GetStats(state).PowerGenerated);

        BaseTickResult done = BaseSystem.Tick(state, 1);
        Assert.Equal(1, done.UpgradesCompleted);
        Assert.Equal(new[] { 0 }, done.CompletedSlots);
        Assert.Equal(2, generator.Tier);
        Assert.Equal(0, generator.UpgradeTier);
        Assert.Equal(0, generator.UpgradeProgressTicks);
        Assert.Equal(0, generator.UpgradeTicksRequired);
        Assert.Equal(tier2.MaxDurability, generator.Durability);
        Assert.Empty(state.BuildQueue);
        Assert.Equal(100.0, BaseSystem.GetStats(state).PowerGenerated);

        BaseTestKit.GiveCost(state, BaseTestKit.Def(BaseModuleType.Generator, 3));
        Assert.True(BaseSystem.StartUpgrade(state, 0).Success);
        BaseTickResult done3 = BaseSystem.Tick(state, generator.UpgradeTicksRequired);
        Assert.Equal(1, done3.UpgradesCompleted);
        Assert.Equal(3, generator.Tier);
        Assert.Equal(240.0, BaseSystem.GetStats(state).PowerGenerated);

        BaseResult max = BaseSystem.StartUpgrade(state, 0);
        Assert.Equal(BaseErrorCode.MaxTierReached, max.Code);
        Assert.Contains("максимального тира", max.Message);

        BaseResult empty = BaseSystem.StartUpgrade(state, 1);
        Assert.Equal(BaseErrorCode.SlotEmpty, empty.Code);
        BaseResult outOfRange = BaseSystem.StartUpgrade(state, 99);
        Assert.Equal(BaseErrorCode.SlotOutOfRange, outOfRange.Code);
    }

    [Fact]
    public void StartUpgrade_RejectsInsufficientResourcesAndUnfinishedModules()
    {
        BaseSite site = BaseTestKit.Normalize(BaseTestKit.FindOrbitalSite(BaseSiteKind.Orbital, BaseSiteSize.Large));
        BaseState state = BaseTestKit.NewState(site);
        BaseModuleState generator = BaseTestKit.Build(state, 0, BaseModuleType.Generator, 1);

        BaseResult insufficient = BaseSystem.StartUpgrade(state, 0);
        Assert.Equal(BaseErrorCode.InsufficientResources, insufficient.Code);
        Assert.Contains("Не хватает ресурсов", insufficient.Message);
        Assert.Equal(0, generator.UpgradeTier);
        Assert.Empty(state.BuildQueue);

        BaseTestKit.BuildRaw(state, 1, BaseModuleType.Sensor);
        BaseResult underConstruction = BaseSystem.StartUpgrade(state, 1);
        Assert.Equal(BaseErrorCode.ModuleUnderConstruction, underConstruction.Code);
        Assert.Contains("ещё строится", underConstruction.Message);
    }

    [Fact]
    public void Demolish_RemovesModuleWithoutRefundAndRejectsBusySlot()
    {
        BaseSite site = BaseTestKit.Normalize(BaseTestKit.FindOrbitalSite(BaseSiteKind.Orbital, BaseSiteSize.Large));
        BaseState state = BaseTestKit.NewState(site);
        BaseTestKit.Build(state, 0, BaseModuleType.Sensor);
        Assert.True(state.Stockpile.IsEmpty);

        BaseResult demolish = BaseSystem.Demolish(state, 0);
        Assert.True(demolish.Success, demolish.Message);
        Assert.Null(state.GetModule(0));
        Assert.True(state.Stockpile.IsEmpty);
        Assert.Equal(0, BaseSystem.GetStats(state).ModuleCount);

        BaseResult empty = BaseSystem.Demolish(state, 0);
        Assert.Equal(BaseErrorCode.SlotEmpty, empty.Code);
        Assert.Contains("пуст", empty.Message);
        BaseResult outOfRange = BaseSystem.Demolish(state, 99);
        Assert.Equal(BaseErrorCode.SlotOutOfRange, outOfRange.Code);

        BaseTestKit.BuildRaw(state, 1, BaseModuleType.Generator);
        BaseResult busyBuild = BaseSystem.Demolish(state, 1);
        Assert.Equal(BaseErrorCode.ModuleBusy, busyBuild.Code);
        Assert.NotNull(state.GetModule(1));
        Assert.Single(state.BuildQueue);
        BaseSystem.Tick(state, state.GetModule(1)!.BuildTicksRequired);

        BaseTestKit.Build(state, 2, BaseModuleType.Fabricator);
        BaseTestKit.GiveCost(state, BaseTestKit.Def(BaseModuleType.Fabricator, 2));
        Assert.True(BaseSystem.StartUpgrade(state, 2).Success);
        BaseResult busyUpgrade = BaseSystem.Demolish(state, 2);
        Assert.Equal(BaseErrorCode.ModuleBusy, busyUpgrade.Code);
        Assert.NotNull(state.GetModule(2));
    }

    [Fact]
    public void Storage_ExpandsAndShrinksStockpilePreservingItems()
    {
        BaseSite site = BaseTestKit.Normalize(BaseTestKit.FindOrbitalSite(BaseSiteKind.Orbital, BaseSiteSize.Large));
        BaseState state = BaseTestKit.NewState(site);
        Assert.Equal(8, state.Stockpile.CapacitySlots);
        Assert.Equal(200.0, state.Stockpile.MaxWeightKg);

        BaseTestKit.Build(state, 0, BaseModuleType.Storage, 1);
        Assert.Equal(20, state.Stockpile.CapacitySlots);
        Assert.Equal(400.0, state.Stockpile.MaxWeightKg);
        Assert.Equal(20, BaseSystem.GetStockpileSlots(state));
        Assert.Equal(400.0, BaseSystem.GetStockpileWeightKg(state));

        BaseTestKit.Give(state, ItemDefs.StoneId, 10);
        BaseTestKit.Give(state, ItemDefs.IronOreId, 5);
        double weightBefore = state.Stockpile.WeightKg;

        BaseTestKit.GiveCost(state, BaseTestKit.Def(BaseModuleType.Storage, 2));
        BaseResult upgrade = BaseSystem.StartUpgrade(state, 0);
        Assert.True(upgrade.Success, upgrade.Message);
        BaseTickResult tick = BaseSystem.Tick(state, state.GetModule(0)!.UpgradeTicksRequired);
        Assert.Equal(1, tick.UpgradesCompleted);
        Assert.Equal(32, state.Stockpile.CapacitySlots);
        Assert.Equal(800.0, state.Stockpile.MaxWeightKg);
        Assert.Equal(10, state.Stockpile.CountOf(ItemDefs.StoneId));
        Assert.Equal(5, state.Stockpile.CountOf(ItemDefs.IronOreId));
        BaseTestKit.Close(weightBefore, state.Stockpile.WeightKg);

        Assert.True(BaseSystem.Demolish(state, 0).Success);
        Assert.Equal(8, state.Stockpile.CapacitySlots);
        Assert.Equal(200.0, state.Stockpile.MaxWeightKg);
        Assert.Equal(10, state.Stockpile.CountOf(ItemDefs.StoneId));
        Assert.Equal(5, state.Stockpile.CountOf(ItemDefs.IronOreId));

        BaseTestKit.Build(state, 0, BaseModuleType.Storage, 1);
        BaseTestKit.Give(state, ItemDefs.IronOreId, 150);
        BaseTestKit.Give(state, ItemDefs.StoneId, 100);
        double heavyWeight = state.Stockpile.WeightKg;
        int heavyIron = state.Stockpile.CountOf(ItemDefs.IronOreId);
        int heavyStone = state.Stockpile.CountOf(ItemDefs.StoneId);
        Assert.True(heavyWeight > 200.0);
        Assert.True(heavyWeight <= 400.0);

        Assert.True(BaseSystem.Demolish(state, 0).Success);
        Assert.Equal(8, state.Stockpile.CapacitySlots);
        Assert.Equal(heavyWeight, state.Stockpile.MaxWeightKg, 6);
        Assert.Equal(heavyIron, state.Stockpile.CountOf(ItemDefs.IronOreId));
        Assert.Equal(heavyStone, state.Stockpile.CountOf(ItemDefs.StoneId));
        Assert.Equal(heavyWeight, state.Stockpile.WeightKg, 6);
    }

    [Fact]
    public void Contribute_TracksContributorsAndRejectsInvalid()
    {
        BaseSite site = BaseTestKit.Normalize(BaseTestKit.FindOrbitalSite(BaseSiteKind.Asteroid, BaseSiteSize.Large));
        BaseState state = BaseTestKit.NewState(site);

        Assert.True(BaseSystem.Contribute(state, 2, ItemDefs.StoneId, 10).Success);
        Assert.True(BaseSystem.Contribute(state, 1, ItemDefs.IronOreId, 3).Success);
        Assert.True(BaseSystem.Contribute(state, 2, ItemDefs.WaterId, 4).Success);

        Assert.Equal(2, state.Contributors.Count);
        Assert.Equal(1, state.Contributors[0].ContributorId);
        Assert.Equal(3, state.Contributors[0].ItemsContributed);
        Assert.Equal(ItemDefs.GetById(ItemDefs.IronOreId).BaseValue * 3, state.Contributors[0].ValueCredited, 6);
        Assert.Equal(2, state.Contributors[1].ContributorId);
        Assert.Equal(14, state.Contributors[1].ItemsContributed);
        double expectedValue = (ItemDefs.GetById(ItemDefs.StoneId).BaseValue * 10)
            + (ItemDefs.GetById(ItemDefs.WaterId).BaseValue * 4);
        Assert.Equal(expectedValue, state.Contributors[1].ValueCredited, 6);

        Assert.Equal(10, state.Stockpile.CountOf(ItemDefs.StoneId));
        Assert.Equal(3, state.Stockpile.CountOf(ItemDefs.IronOreId));
        Assert.Equal(4, state.Stockpile.CountOf(ItemDefs.WaterId));

        BaseResult negative = BaseSystem.Contribute(state, -1, ItemDefs.StoneId, 1);
        Assert.Equal(BaseErrorCode.InvalidParameter, negative.Code);
        Assert.Contains("неотрицательным", negative.Message);

        BaseResult unknown = BaseSystem.Contribute(state, 1, 9999, 1);
        Assert.Equal(BaseErrorCode.UnknownItem, unknown.Code);

        BaseResult zero = BaseSystem.Contribute(state, 1, ItemDefs.StoneId, 0);
        Assert.Equal(BaseErrorCode.InvalidCount, zero.Code);

        BaseResult full = BaseSystem.Contribute(state, 3, ItemDefs.IronOreId, 1000);
        Assert.Equal(BaseErrorCode.StorageFull, full.Code);
        Assert.Contains("Склад базы переполнен", full.Message);
        Assert.Equal(2, state.Contributors.Count);
        Assert.Equal(3, state.Stockpile.CountOf(ItemDefs.IronOreId));
        Assert.Equal(10, state.Stockpile.CountOf(ItemDefs.StoneId));

        Assert.Equal(BaseErrorCode.InvalidParameter, BaseSystem.SetPopulation(state, -1).Code);
        Assert.Equal(BaseErrorCode.None, BaseSystem.SetPopulation(state, 3).Code);
        Assert.Equal(3, state.Population);
        Assert.Equal(BaseErrorCode.None, BaseSystem.SetPopulation(state, 999999).Code);
        Assert.Equal(BaseSystem.MaxPopulation, state.Population);
    }

    [Fact]
    public void DepositFromInventory_MovesItemsAtomically()
    {
        BaseSite site = BaseTestKit.Normalize(BaseTestKit.FindOrbitalSite(BaseSiteKind.Orbital, BaseSiteSize.Large));
        BaseState state = BaseTestKit.NewState(site);
        InventorySystem inventory = StarterKit.CreateNewGame();
        Assert.True(inventory.Personal.Add(ItemDefs.StoneId, 10).Success);
        int stoneSlot = inventory.Personal.Container.FindSlot(ItemDefs.StoneId);
        Assert.True(stoneSlot >= 0);

        BaseResult deposit = BaseSystem.DepositFromInventory(inventory, state, stoneSlot, 4, 7);
        Assert.True(deposit.Success, deposit.Message);
        Assert.Equal(ItemDefs.StoneId, deposit.ItemId);
        Assert.Equal(4, deposit.Count);
        Assert.Equal(4, state.Stockpile.CountOf(ItemDefs.StoneId));
        Assert.Equal(6, inventory.Personal.Container.GetSlot(stoneSlot)!.Count);
        Assert.Single(state.Contributors);
        Assert.Equal(7, state.Contributors[0].ContributorId);
        Assert.Equal(4, state.Contributors[0].ItemsContributed);
        Assert.Equal(ItemDefs.GetById(ItemDefs.StoneId).BaseValue * 4, state.Contributors[0].ValueCredited, 6);

        Assert.Equal(BaseErrorCode.InvalidParameter, BaseSystem.DepositFromInventory(inventory, state, stoneSlot, 1, -1).Code);
        Assert.Equal(BaseErrorCode.InvalidCount, BaseSystem.DepositFromInventory(inventory, state, stoneSlot, 0, 1).Code);
        Assert.Equal(BaseErrorCode.SlotOutOfRange, BaseSystem.DepositFromInventory(inventory, state, 99, 1, 1).Code);
        int emptySlot = inventory.Personal.Container.FindEmptySlot();
        Assert.True(emptySlot >= 0);
        BaseResult empty = BaseSystem.DepositFromInventory(inventory, state, emptySlot, 1, 1);
        Assert.Equal(BaseErrorCode.SlotEmpty, empty.Code);
        Assert.Contains("пуст", empty.Message);

        BaseResult tooMany = BaseSystem.DepositFromInventory(inventory, state, stoneSlot, 7, 1);
        Assert.Equal(BaseErrorCode.NotEnoughItems, tooMany.Code);
        Assert.Equal(6, inventory.Personal.Container.GetSlot(stoneSlot)!.Count);
        Assert.Equal(4, state.Stockpile.CountOf(ItemDefs.StoneId));

        BaseState fullState = BaseTestKit.NewState(site);
        BaseTestKit.Give(fullState, ItemDefs.IronOreId, 160);
        BaseTestKit.Give(fullState, ItemDefs.StoneId, 10);
        BaseTestKit.Give(fullState, ItemDefs.QuartzId, 2);
        int stockStoneBefore = fullState.Stockpile.CountOf(ItemDefs.StoneId);
        double stockWeightBefore = fullState.Stockpile.WeightKg;
        int contributorsBefore = fullState.Contributors.Count;
        BaseResult full = BaseSystem.DepositFromInventory(inventory, fullState, stoneSlot, 6, 1);
        Assert.Equal(BaseErrorCode.StorageFull, full.Code);
        Assert.Contains("Склад базы переполнен", full.Message);
        Assert.Equal(6, inventory.Personal.Container.GetSlot(stoneSlot)!.Count);
        Assert.Equal(stockStoneBefore, fullState.Stockpile.CountOf(ItemDefs.StoneId));
        Assert.Equal(stockWeightBefore, fullState.Stockpile.WeightKg);
        Assert.Equal(contributorsBefore, fullState.Contributors.Count);
    }

    [Fact]
    public void Registry_ManagesBasesDeterministically()
    {
        BaseSite siteA = BaseTestKit.Normalize(BaseTestKit.FindOrbitalSite(BaseSiteKind.Orbital, BaseSiteSize.Medium));
        BaseSite siteB = BaseTestKit.Normalize(BaseTestKit.FindOrbitalSite(BaseSiteKind.Asteroid, BaseSiteSize.Small));
        Assert.NotEqual(siteA.SiteKey, siteB.SiteKey);

        BaseState stateA = BaseSystem.CreateState(siteA, "Альфа");
        BaseState stateB = BaseSystem.CreateState(siteB, "Бета");
        var registry = new BaseRegistry();
        Assert.Equal(0, registry.Count);
        Assert.Empty(registry.All);

        BaseResult addA = registry.Register(stateA);
        Assert.True(addA.Success, addA.Message);
        BaseResult duplicate = registry.Register(stateA);
        Assert.Equal(BaseErrorCode.BaseExists, duplicate.Code);
        Assert.Contains("уже зарегистрирована", duplicate.Message);
        Assert.Equal(1, registry.Count);

        Assert.True(registry.Register(stateB).Success);
        Assert.Equal(2, registry.Count);
        Assert.True(registry.TryGet(siteA.SiteKey, out BaseState? foundA));
        Assert.Same(stateA, foundA);
        Assert.True(registry.TryGetBySite(siteB, out BaseState? foundB));
        Assert.Same(stateB, foundB);
        Assert.False(registry.TryGet(123456789UL, out BaseState? missing));
        Assert.Null(missing);

        ulong minKey = Math.Min(siteA.SiteKey, siteB.SiteKey);
        Assert.Equal(minKey, registry.All[0].Site.SiteKey);
        var saves = registry.CaptureSaves();
        Assert.Equal(2, saves.Count);
        Assert.Equal(registry.All[0].Name, saves[0].Name);
        Assert.Equal(registry.All[1].Name, saves[1].Name);
        Assert.Equal(registry.All[0].Site.Kind, saves[0].Kind);

        Assert.True(registry.Remove(siteA.SiteKey));
        Assert.False(registry.Remove(siteA.SiteKey));
        Assert.False(registry.TryGet(siteA.SiteKey, out _));
        Assert.Equal(1, registry.Count);
        Assert.Equal("Бета", registry.CaptureSaves()[0].Name);

        Assert.Throws<ArgumentNullException>(() => registry.Register(null!));
        Assert.Throws<ArgumentNullException>(() => registry.TryGetBySite(null!, out _));
    }
}
