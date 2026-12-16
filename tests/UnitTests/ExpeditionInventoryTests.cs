using DarkSpace.Core.Data.Save;
using DarkSpace.Core.Inventory;
using DarkSpace.Core.Simulation;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Снаряжение и добыча через команды симуляции, включая отказы без потери предметов.</summary>
public sealed class ExpeditionInventoryTests
{
    /// <summary>Части одного стака объединяются в обе стороны, их суммарная масса не меняется.</summary>
    [Fact]
    public void Transfers_MoveOneOrAllWithoutAffectingTradeCargo()
    {
        var kit = new InventorySystem();
        Assert.True(kit.Personal.Add(ItemDefs.CopperId, 5).Success);
        WorldSimulation sim = Start(kit);
        ExpeditionSnapshot original = sim.CaptureSnapshot().Expedition;
        ExpeditionSnapshot split = Apply(sim, ExpeditionAction.Stow, 0, 1).Expedition;
        Assert.Equal(4, split.Personal.Slots[0]!.Count);
        Assert.Equal(1, split.ShipHold.Slots[0]!.Count);
        Assert.Equal(original.Personal.WeightKg, split.Personal.WeightKg + split.ShipHold.WeightKg, 9);

        ExpeditionSnapshot stowed = Apply(sim, ExpeditionAction.Stow, 0, 4).Expedition;
        Assert.Null(stowed.Personal.Slots[0]);
        Assert.Equal(5, stowed.ShipHold.Slots[0]!.Count);
        ExpeditionSnapshot part = Apply(sim, ExpeditionAction.Retrieve, 0, 1).Expedition;
        Assert.Equal(1, part.Personal.Slots[0]!.Count);
        Assert.Equal(4, part.ShipHold.Slots[0]!.Count);

        SimulationSnapshot end = Apply(sim, ExpeditionAction.Retrieve, 0, 4);
        Assert.Equal(original.Personal.Slots, end.Expedition.Personal.Slots);
        Assert.Equal(original.ShipHold.Slots, end.Expedition.ShipHold.Slots);
        Assert.Empty(end.TradeCargo);
    }

    /// <summary>Полные контейнеры и ограничение по массе не вызывают частичного переноса.</summary>
    [Fact]
    public void Transfers_RejectFullDestinationAndExcessWeight()
    {
        var kit = new InventorySystem(personalSlots: 1, shipSlots: 1);
        Assert.True(kit.Personal.Add(ItemDefs.SandId, 2).Success);
        Assert.True(kit.ShipHold.TryAdd(ItemDefs.CopperId, 1).Success);
        WorldSimulation sim = Start(kit);
        Apply(sim, ExpeditionAction.Stow, 0, 1, denied: true);
        Apply(sim, ExpeditionAction.Retrieve, 0, 1, denied: true);

        kit = new InventorySystem(personalMaxWeightKg: 1);
        Assert.True(kit.ShipHold.TryAdd(ItemDefs.IronOreId, 1).Success);
        Apply(Start(kit), ExpeditionAction.Retrieve, 0, 1, denied: true);
    }

    /// <summary>После передачи инструмента в трюм быстрый слот не указывает на пустую ячейку.</summary>
    [Fact]
    public void BindQuick_EquipsToolAndStowingClearsBinding()
    {
        WorldSimulation sim = Start(StarterKit.CreateNewGame());
        ExpeditionSnapshot bound = Apply(sim, ExpeditionAction.BindQuick, 0, 3).Expedition;
        Assert.Equal(0, bound.QuickSlots[3]);
        Assert.Equal(0, bound.ActiveToolSlot);
        ExpeditionSnapshot stowed = Apply(sim, ExpeditionAction.Stow, 0, 1).Expedition;
        Assert.Equal(-1, stowed.ActiveToolSlot);
        Assert.Equal(-1, stowed.QuickSlots[3]);
        Assert.Equal(ToolMode.None, stowed.ActiveToolMode);
        Apply(sim, ExpeditionAction.QuickUse, 3, denied: true);
    }

    /// <summary>Улучшение расходует только доступные в рюкзаке ингредиенты и сразу экипирует Mk-II.</summary>
    [Fact]
    public void Craft_RequiresRetrievalAndEquipsUpgradeExactlyOnce()
    {
        var kit = StarterKit.CreateNewGame();
        Assert.True(kit.Personal.Add(ItemDefs.IronOreId, 2).Success);
        Assert.True(kit.ShipHold.TryAdd(ItemDefs.RareEarthMetalsId, 1).Success);
        WorldSimulation sim = Start(kit);
        int recipe = RecipeIndex(RecipeCatalog.MultitoolMkII);
        Apply(sim, ExpeditionAction.Craft, recipe, denied: true);
        Apply(sim, ExpeditionAction.Retrieve, 0, 1);
        ExpeditionSnapshot upgraded = Apply(sim, ExpeditionAction.Craft, recipe).Expedition;
        Assert.Equal(ItemDefs.MultitoolMkIIId, upgraded.Personal.Slots[upgraded.ActiveToolSlot]!.ItemId);
        Assert.DoesNotContain(upgraded.Personal.Slots, slot => slot?.ItemId is
            ItemDefs.MultitoolMkIId or ItemDefs.IronOreId or ItemDefs.RareEarthMetalsId);
        Apply(sim, ExpeditionAction.Craft, recipe, denied: true);
    }

    /// <summary>Если после расхода ингредиентов нет места для батареи, они остаются у игрока.</summary>
    [Fact]
    public void Craft_RollsBackWhenOutputCannotFit()
    {
        var kit = new InventorySystem(personalSlots: 3);
        Assert.True(kit.Personal.Add(ItemDefs.CopperId, 2).Success);
        Assert.True(kit.Personal.Add(ItemDefs.NickelId, 2).Success);
        Assert.True(kit.Personal.Add(ItemDefs.AcidReagentsId, 2).Success);
        Apply(Start(kit), ExpeditionAction.Craft, RecipeIndex(RecipeCatalog.SuitBattery), denied: true);
    }

    /// <summary>Только в доке можно обменять добычу на кредиты. Прибыль отражается в полётном листе.</summary>
    [Fact]
    public void Sell_RequiresStationAndPaysOncePerUnitOutsideContractQuota()
    {
        var kit = new InventorySystem();
        Assert.True(kit.Personal.Add(ItemDefs.CopperId, 3).Success);
        Assert.True(kit.Personal.Add(ItemDefs.SuitBatteryId, 1).Success);
        WorldSimulation sim = Start(kit);
        Apply(sim, ExpeditionAction.Sell, 0, 1, denied: true);
        M0TestKit.DockAtStation(sim);
        Apply(sim, ExpeditionAction.Sell, 1, 1, denied: true);
        double price = ItemDefs.GetById(ItemDefs.CopperId).BaseValue;
        double balance = sim.Credits;
        SimulationSnapshot partial = Apply(sim, ExpeditionAction.Sell, 0, 1);
        Assert.Equal(balance + price, partial.Credits);
        Assert.Equal(price, partial.Run.TradeProfitCredits);
        Assert.Equal(2, partial.Expedition.Personal.Slots[0]!.Count);
        SimulationSnapshot sold = Apply(sim, ExpeditionAction.Sell, 0, 2);
        Assert.Equal(balance + 3 * price, sold.Credits);
        Assert.Equal(3 * price, sold.Run.TradeProfitCredits);
        Assert.Equal(0, sold.Run.EarnedCredits);
        Assert.Null(sold.Expedition.Personal.Slots[0]);
        Apply(sim, ExpeditionAction.Sell, 0, 1, denied: true);
    }

    /// <summary>Сервер отклоняет некорректные индексы, количества и неподходящие предметы.</summary>
    [Theory]
    [InlineData(ExpeditionAction.Stow, -1, 1)]
    [InlineData(ExpeditionAction.Stow, 0, 0)]
    [InlineData(ExpeditionAction.Stow, 0, 2)]
    [InlineData(ExpeditionAction.Retrieve, int.MaxValue, 1)]
    [InlineData(ExpeditionAction.Retrieve, 0, -1)]
    [InlineData(ExpeditionAction.Retrieve, 0, 2)]
    [InlineData(ExpeditionAction.Craft, -1, 1)]
    [InlineData(ExpeditionAction.Craft, int.MaxValue, 1)]
    [InlineData(ExpeditionAction.BindQuick, 0, 0)]
    [InlineData(ExpeditionAction.BindQuick, 1, PlayerInventory.QuickSlotCount)]
    [InlineData(ExpeditionAction.BindQuick, 1, -1)]
    [InlineData(ExpeditionAction.Sell, -1, 1)]
    [InlineData(ExpeditionAction.Sell, 0, -1)]
    [InlineData(ExpeditionAction.Sell, 0, 0)]
    [InlineData(ExpeditionAction.Sell, 0, int.MaxValue)]
    public void InvalidRequests_LeaveKitAndBalanceUntouched(ExpeditionAction action, int index, int amount)
    {
        var kit = new InventorySystem();
        Assert.True(kit.Personal.Add(ItemDefs.CopperId, 1).Success);
        Assert.True(kit.Personal.Add(ItemDefs.SuitBatteryId, 1).Success);
        Assert.True(kit.ShipHold.TryAdd(ItemDefs.StoneId, 1).Success);
        WorldSimulation sim = Start(kit);
        M0TestKit.DockAtStation(sim);
        Apply(sim, action, index, amount, denied: true);
    }

    private static int RecipeIndex(string id) => RecipeCatalog.All.ToList().FindIndex(item => item.Id == id);

    private static WorldSimulation Start(InventorySystem kit)
    {
        (ulong seed, int system) = M0TestKit.StationWorld();
        var state = new ExpeditionSaveState { Inventory = kit.CaptureSave() };
        var sim = new WorldSimulation(seed, initialExpedition: state);
        sim.SetCurrentSystem(0, system);
        return sim;
    }

    private static SimulationSnapshot Apply(
        WorldSimulation sim, ExpeditionAction action, int index, int amount = 1, bool denied = false)
    {
        SimulationSnapshot before = sim.CaptureSnapshot();
        string? state = denied ? InventorySaveState.ToJson(sim.CaptureExpeditionSave().Inventory) : null;
        sim.Enqueue(new ExpeditionCommand(1, sim.Tick, action, index, amount));
        sim.Advance(M0TestKit.Dt);
        SimulationSnapshot after = sim.CaptureSnapshot();
        Assert.True(after.Notices[^1].Id > before.Notices[^1].Id);
        Assert.Equal(denied ? "expedition-denied" : "expedition-item", after.Notices[^1].Code);
        Assert.False(string.IsNullOrWhiteSpace(after.Notices[^1].Text));
        Assert.Equal(before.Expedition.Revision + (denied ? 0 : 1), after.Expedition.Revision);
        if (denied)
        {
            Assert.Equal(state, InventorySaveState.ToJson(sim.CaptureExpeditionSave().Inventory));
            Assert.Equal(before.Credits, after.Credits);
            Assert.Equal(before.Run.TradeProfitCredits, after.Run.TradeProfitCredits);
        }

        return after;
    }
}
