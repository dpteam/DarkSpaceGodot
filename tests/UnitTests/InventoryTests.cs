using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Inventory;
using DarkSpace.Core.Systems.Items;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты каталога предметов, контейнеров, личного инвентаря и переносов.</summary>
public sealed class InventoryTests
{
    [Fact]
    public void ItemDefs_BaseIdsPreserved_NewIdsAndKindsValid()
    {
        Assert.Equal(64, ItemDefs.Count);
        for (int id = 0; id < ItemCatalog.Count; id++)
        {
            Item baseItem = ItemCatalog.GetById(id);
            ItemDef def = ItemDefs.GetById(id);
            Assert.Equal(id, def.Id);
            Assert.Equal(baseItem.Name, def.Name);
            Assert.Equal(baseItem.Weight, def.WeightKg);
        }

        Assert.Equal(InventoryItemKind.Weapon, ItemDefs.GetById(0).Kind);
        Assert.Equal(InventoryItemKind.Armor, ItemDefs.GetById(4).Kind);
        Assert.Equal(InventoryItemKind.ShipModule, ItemDefs.GetById(8).Kind);
        Assert.Equal(InventoryItemKind.Consumable, ItemDefs.GetById(12).Kind);
        Assert.Equal(InventoryItemKind.QuestItem, ItemDefs.GetById(16).Kind);
        Assert.Equal(InventoryItemKind.Relic, ItemDefs.GetById(20).Kind);
        Assert.Equal(InventoryItemKind.Multitool, ItemDefs.GetById(ItemDefs.MultitoolMkIId).Kind);
        Assert.Equal(InventoryItemKind.Resource, ItemDefs.GetById(ItemDefs.StoneId).Kind);
        Assert.Equal(InventoryItemKind.GiftBox, ItemDefs.GetById(ItemDefs.GiftBoxId).Kind);
        Assert.Equal(InventoryItemKind.SuitModule, ItemDefs.GetById(ItemDefs.AirConverterId).Kind);

        for (int id = 0; id < ItemDefs.Count; id++)
        {
            Assert.Equal(id, ItemDefs.GetById(id).Id);
            Assert.True(ItemDefs.GetById(id).StackMax >= 1);
        }

        Assert.Throws<ArgumentOutOfRangeException>(() => ItemDefs.GetById(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => ItemDefs.GetById(ItemDefs.Count));
        Assert.False(ItemDefs.TryGet(999, out _));
    }

    [Fact]
    public void ItemDefs_TiersModesStacksAndQuestRestrictions()
    {
        ItemDef mk1 = ItemDefs.GetById(ItemDefs.MultitoolMkIId);
        ItemDef mk2 = ItemDefs.GetById(ItemDefs.MultitoolMkIIId);
        ItemDef mk3 = ItemDefs.GetById(ItemDefs.MultitoolMkIIIId);
        Assert.Equal(ToolTier.MkI, mk1.Tier);
        Assert.Equal(ToolTier.MkII, mk2.Tier);
        Assert.Equal(ToolTier.MkIII, mk3.Tier);
        Assert.True(mk1.SupportsToolMode(ToolMode.Mining));
        Assert.True(mk1.SupportsToolMode(ToolMode.Harvest));
        Assert.True(mk1.SupportsToolMode(ToolMode.Scan));
        Assert.False(mk1.SupportsToolMode(ToolMode.Drill));
        Assert.True(mk2.SupportsToolMode(ToolMode.Drill));
        Assert.True(mk3.SupportsToolMode(ToolMode.Drill));
        Assert.Equal(ToolTier.MkIII, ItemDefs.GetById(3).Tier);

        Assert.Equal(50, ItemDefs.GetById(ItemDefs.StoneId).StackMax);
        Assert.Equal(10, ItemDefs.GetById(ItemDefs.SuitBatteryId).StackMax);
        Assert.Equal(1, mk1.StackMax);
        Assert.Equal(1, ItemDefs.GetById(ItemDefs.GiftBoxId).StackMax);

        Assert.False(ItemDefs.GetById(16).Giftable);
        Assert.False(ItemDefs.GetById(ItemDefs.GiftBoxId).Giftable);
        Assert.True(ItemDefs.GetById(ItemDefs.StoneId).Giftable);
        Assert.True(ItemDefs.GetById(12).Giftable);
        Assert.Equal(ConsumableEffectKind.Heal, ItemDefs.GetById(12).Consumable!.Kind);
        Assert.Equal(40, ItemDefs.GetById(12).Consumable!.Amount);
        Assert.Null(ItemDefs.GetById(13).Consumable);
        Assert.Equal(600, ItemDefs.GetById(ItemDefs.OxygenTankSmallId).Consumable!.Amount);
        Assert.Equal(120, ItemDefs.GetById(ItemDefs.OxygenCartridgeId).Consumable!.Amount);
    }

    [Fact]
    public void Container_AddsStacksSplitsAndTracksWeight()
    {
        var container = new ItemContainer(StorageKind.Personal, 3, 100.0);
        Assert.True(container.IsEmpty);
        Assert.Equal(0, container.UsedSlots);

        InventoryResult first = container.TryAdd(ItemDefs.StoneId, 3);
        Assert.True(first.Success);
        Assert.Equal(InventoryErrorCode.None, first.Code);
        Assert.Equal(string.Empty, first.Message);
        Assert.Equal(3, container.GetSlot(0)!.Count);
        InventoryTestKit.Close(1.8, container.WeightKg);

        Assert.True(container.TryAdd(ItemDefs.StoneId, 2).Success);
        Assert.Equal(5, container.GetSlot(0)!.Count);
        Assert.Equal(1, container.UsedSlots);

        Assert.True(container.TryAdd(ItemDefs.StoneId, 47).Success);
        Assert.Equal(50, container.GetSlot(0)!.Count);
        Assert.Equal(2, container.GetSlot(1)!.Count);
        Assert.Equal(2, container.UsedSlots);
        Assert.Equal(52, container.CountOf(ItemDefs.StoneId));

        InventoryResult split = container.Split(0, 10);
        Assert.True(split.Success);
        Assert.Equal(40, container.GetSlot(0)!.Count);
        Assert.Equal(2, container.GetSlot(1)!.Count);
        Assert.Equal(10, container.GetSlot(2)!.Count);
        Assert.Equal(3, container.UsedSlots);

        InventoryResult full = container.TryAdd(ItemDefs.IronOreId, 1);
        Assert.False(full.Success);
        Assert.Equal(InventoryErrorCode.NoFreeSlot, full.Code);
        Assert.False(string.IsNullOrWhiteSpace(full.Message));
        Assert.Equal(3, container.UsedSlots);

        InventoryResult removed = container.Remove(0, 40);
        Assert.True(removed.Success);
        Assert.Null(container.GetSlot(0));
        Assert.False(container.Remove(0, 1).Success);
    }

    [Fact]
    public void Container_WeightLimit_RefusesAtomically()
    {
        var container = new ItemContainer(StorageKind.Rover, 3, 2.0);
        Assert.True(container.TryAdd(ItemDefs.StoneId, 3).Success);
        InventoryTestKit.Close(1.8, container.WeightKg);

        InventoryResult tooHeavy = container.TryAdd(ItemDefs.StoneId, 1);
        Assert.False(tooHeavy.Success);
        Assert.Equal(InventoryErrorCode.TooHeavy, tooHeavy.Code);
        Assert.Contains("веса", tooHeavy.Message);
        Assert.Equal(3, container.CountOf(ItemDefs.StoneId));
        Assert.Equal(1, container.UsedSlots);

        InventoryResult heavy = container.TryAdd(ItemDefs.IronOreId, 2);
        Assert.False(heavy.Success);
        Assert.Equal(InventoryErrorCode.TooHeavy, heavy.Code);
        Assert.Equal(0, container.CountOf(ItemDefs.IronOreId));
    }

    [Fact]
    public void Container_SlotLimit_AndArgumentErrors_HaveReasons()
    {
        var container = new ItemContainer(StorageKind.ShipHold, 1, 100.0);
        Assert.True(container.TryAdd(ItemDefs.StoneId, 50).Success);

        InventoryResult noSlot = container.TryAdd(ItemDefs.IronOreId, 1);
        Assert.False(noSlot.Success);
        Assert.Equal(InventoryErrorCode.NoFreeSlot, noSlot.Code);
        Assert.Contains("слота", noSlot.Message);

        Assert.Equal(InventoryErrorCode.UnknownItem, container.TryAdd(9999, 1).Code);
        Assert.Equal(InventoryErrorCode.InvalidCount, container.TryAdd(ItemDefs.StoneId, 0).Code);
        Assert.Equal(InventoryErrorCode.InvalidCount, container.TryAdd(ItemDefs.StoneId, -3).Code);
        Assert.Equal(InventoryErrorCode.InvalidParameter, container.TryAdd(ItemDefs.StoneId, 1, -1, -1, 0, -1).Code);
        Assert.Equal(InventoryErrorCode.StackLimitExceeded, container.TryAdd(ItemDefs.GiftBoxId, 2, giftId: 1).Code);
        Assert.Equal(InventoryErrorCode.NoFreeSlot, container.TryAdd(ItemDefs.GiftBoxId, 1, giftId: 1).Code);

        Assert.Equal(InventoryErrorCode.SlotOutOfRange, container.Remove(5, 1).Code);
        Assert.Equal(InventoryErrorCode.InvalidCount, container.Remove(0, 0).Code);
        Assert.True(container.Remove(0, 50).Success);
        Assert.Equal(InventoryErrorCode.EmptySlot, container.Remove(0, 1).Code);
    }

    [Fact]
    public void Container_MoveWithinMergeSwapSplitErrors()
    {
        var container = new ItemContainer(StorageKind.Personal, 4, 100.0);
        Assert.True(container.TryAdd(ItemDefs.StoneId, 10).Success);
        Assert.True(container.TryAdd(ItemDefs.IronOreId, 2).Success);
        Assert.True(container.TryAdd(ItemDefs.WoodId, 5).Success);

        Assert.Equal(InventoryErrorCode.SameSlot, container.MoveWithin(0, 0, 1).Code);
        Assert.Equal(InventoryErrorCode.SlotOutOfRange, container.MoveWithin(0, 9, 1).Code);
        Assert.Equal(InventoryErrorCode.InvalidCount, container.MoveWithin(0, 1, 0).Code);
        Assert.Equal(InventoryErrorCode.EmptySlot, container.MoveWithin(3, 0, 1).Code);
        Assert.Equal(InventoryErrorCode.NotEnoughItems, container.MoveWithin(0, 1, 11).Code);

        InventoryResult incompatiblePartial = container.MoveWithin(0, 1, 2);
        Assert.False(incompatiblePartial.Success);
        Assert.Equal(InventoryErrorCode.IncompatibleStack, incompatiblePartial.Code);

        InventoryResult swap = container.MoveWithin(0, 1, 10);
        Assert.True(swap.Success);
        Assert.Equal(ItemDefs.IronOreId, container.GetSlot(0)!.ItemId);
        Assert.Equal(ItemDefs.StoneId, container.GetSlot(1)!.ItemId);
        Assert.Equal(ItemDefs.WoodId, container.GetSlot(2)!.ItemId);

        Assert.True(container.Split(1, 3).Success);
        Assert.Equal(7, container.GetSlot(1)!.Count);
        Assert.Equal(3, container.GetSlot(3)!.Count);
        Assert.True(container.MoveWithin(3, 1, 3).Success);
        Assert.Equal(10, container.GetSlot(1)!.Count);
        Assert.Null(container.GetSlot(3));

        Assert.True(container.TryAdd(ItemDefs.StoneId, 40).Success);
        Assert.Equal(50, container.GetSlot(1)!.Count);
        Assert.Equal(InventoryErrorCode.InvalidCount, container.Split(1, 50).Code);
        Assert.Equal(InventoryErrorCode.InvalidCount, container.Split(1, 0).Code);
        Assert.True(container.Split(1, 3).Success);
        Assert.Equal(47, container.GetSlot(1)!.Count);
        Assert.Equal(3, container.GetSlot(3)!.Count);
        Assert.True(container.TryAdd(ItemDefs.StoneId, 3).Success);
        Assert.Equal(50, container.GetSlot(1)!.Count);
        Assert.Equal(3, container.GetSlot(3)!.Count);

        InventoryResult fullTarget = container.MoveWithin(3, 1, 1);
        Assert.False(fullTarget.Success);
        Assert.Equal(InventoryErrorCode.StackLimitExceeded, fullTarget.Code);
    }

    [Fact]
    public void PlayerInventory_QuickSlotsAndToolModes()
    {
        var inventory = new PlayerInventory(12, 100.0);
        Assert.Equal(4, PlayerInventory.QuickSlotCount);
        Assert.All(inventory.QuickSlots, slot => Assert.Equal(-1, slot));
        Assert.Equal(-1, inventory.ActiveToolSlot);
        Assert.Equal(ToolMode.None, inventory.ActiveToolMode);

        Assert.True(inventory.Add(ItemDefs.MultitoolMkIId, 1).Success);
        Assert.True(inventory.Add(12, 2).Success);
        Assert.True(inventory.Add(ItemDefs.StoneId, 5).Success);
        Assert.True(inventory.Add(0, 1).Success);
        Assert.True(inventory.Add(4, 1).Success);

        int toolSlot = InventoryTestKit.FindSlot(inventory, ItemDefs.MultitoolMkIId);
        int medkitSlot = InventoryTestKit.FindSlot(inventory, 12);
        int stoneSlot = InventoryTestKit.FindSlot(inventory, ItemDefs.StoneId);
        int weaponSlot = InventoryTestKit.FindSlot(inventory, 0);
        int armorSlot = InventoryTestKit.FindSlot(inventory, 4);

        Assert.Equal(InventoryErrorCode.ItemNotEquippable, inventory.EquipQuickSlot(stoneSlot, 0).Code);
        Assert.Equal(InventoryErrorCode.ItemNotEquippable, inventory.EquipQuickSlot(armorSlot, 0).Code);
        Assert.Equal(InventoryErrorCode.QuickSlotOutOfRange, inventory.EquipQuickSlot(toolSlot, 4).Code);
        Assert.Equal(InventoryErrorCode.QuickSlotOutOfRange, inventory.EquipQuickSlot(toolSlot, -1).Code);
        Assert.Equal(InventoryErrorCode.SlotOutOfRange, inventory.EquipQuickSlot(99, 0).Code);
        Assert.Equal(InventoryErrorCode.EmptySlot, inventory.EquipQuickSlot(10, 0).Code);

        Assert.True(inventory.EquipQuickSlot(toolSlot, 0).Success);
        Assert.True(inventory.EquipQuickSlot(medkitSlot, 1).Success);
        Assert.True(inventory.EquipQuickSlot(weaponSlot, 2).Success);
        Assert.Equal(toolSlot, inventory.QuickSlots[0]);
        Assert.Equal(medkitSlot, inventory.QuickSlots[1]);
        Assert.Equal(weaponSlot, inventory.QuickSlots[2]);
        Assert.Equal(toolSlot, inventory.ActiveToolSlot);
        Assert.Equal(ToolMode.Mining, inventory.ActiveToolMode);

        Assert.True(inventory.SelectToolMode(ToolMode.Scan).Success);
        Assert.Equal(ToolMode.Scan, inventory.ActiveToolMode);
        InventoryResult drill = inventory.SelectToolMode(ToolMode.Drill);
        Assert.False(drill.Success);
        Assert.Equal(InventoryErrorCode.ToolModeUnavailable, drill.Code);
        Assert.False(string.IsNullOrWhiteSpace(drill.Message));
        Assert.Equal(InventoryErrorCode.ToolModeUnavailable, inventory.SelectToolMode(ToolMode.None).Code);

        Assert.True(inventory.ClearQuickSlot(0).Success);
        Assert.Equal(-1, inventory.ActiveToolSlot);
        Assert.Equal(ToolMode.None, inventory.ActiveToolMode);
        Assert.Equal(InventoryErrorCode.NoToolEquipped, inventory.SelectToolMode(ToolMode.Mining).Code);
        Assert.Equal(InventoryErrorCode.QuickSlotOutOfRange, inventory.ClearQuickSlot(4).Code);

        Assert.True(inventory.Add(ItemDefs.MultitoolMkIIId, 1).Success);
        int mk2Slot = InventoryTestKit.FindSlot(inventory, ItemDefs.MultitoolMkIIId);
        Assert.True(inventory.EquipQuickSlot(mk2Slot, 0).Success);
        Assert.True(inventory.SelectToolMode(ToolMode.Drill).Success);
        Assert.Equal(ToolMode.Drill, inventory.ActiveToolMode);
    }

    [Fact]
    public void PlayerInventory_UseSlot_AppliesEffectsAndRefusesWithReasons()
    {
        var inventory = new PlayerInventory();
        var survival = new SurvivalState
        {
            Health = 50,
            OxygenSeconds = 100,
            SuitEnergy = 20,
            RadiationDose = 40,
        };

        Assert.True(inventory.Add(12, 2).Success);
        Assert.True(inventory.Add(ItemDefs.OxygenCartridgeId, 1).Success);
        Assert.True(inventory.Add(ItemDefs.SuitBatteryId, 1).Success);
        Assert.True(inventory.Add(ItemDefs.AntiRadId, 1).Success);
        Assert.True(inventory.Add(ItemDefs.WaterId, 2).Success);
        Assert.True(inventory.Add(ItemDefs.MultitoolMkIId, 1).Success);
        Assert.True(inventory.Add(13, 1).Success);

        int medkitSlot = InventoryTestKit.FindSlot(inventory, 12);
        InventoryResult heal = inventory.UseSlot(medkitSlot, survival);
        Assert.True(heal.Success);
        Assert.Equal(90, survival.Health);
        Assert.Equal(1, inventory.Slots[medkitSlot]!.Count);

        Assert.True(inventory.UseSlot(medkitSlot, survival).Success);
        InventoryTestKit.Close(100, survival.Health);
        Assert.Null(inventory.Slots[medkitSlot]);
        Assert.Equal(InventoryErrorCode.EmptySlot, inventory.UseSlot(medkitSlot, survival).Code);

        Assert.True(inventory.Add(12, 1).Success);
        int newMedkitSlot = InventoryTestKit.FindSlot(inventory, 12);
        InventoryResult fullHealth = inventory.UseSlot(newMedkitSlot, survival);
        Assert.False(fullHealth.Success);
        Assert.Equal(InventoryErrorCode.AlreadyAtMaximum, fullHealth.Code);
        Assert.Equal(1, inventory.Slots[newMedkitSlot]!.Count);

        int oxygenSlot = InventoryTestKit.FindSlot(inventory, ItemDefs.OxygenCartridgeId);
        Assert.True(inventory.UseSlot(oxygenSlot, survival).Success);
        InventoryTestKit.Close(220, survival.OxygenSeconds);

        int batterySlot = InventoryTestKit.FindSlot(inventory, ItemDefs.SuitBatteryId);
        Assert.True(inventory.UseSlot(batterySlot, survival).Success);
        InventoryTestKit.Close(70, survival.SuitEnergy);

        int antiRadSlot = InventoryTestKit.FindSlot(inventory, ItemDefs.AntiRadId);
        Assert.True(inventory.UseSlot(antiRadSlot, survival).Success);
        InventoryTestKit.Close(0, survival.RadiationDose);
        Assert.Equal(InventoryErrorCode.EmptySlot, inventory.UseSlot(antiRadSlot, survival).Code);

        Assert.True(inventory.Add(ItemDefs.AntiRadId, 1).Success);
        int antiRadSlot2 = InventoryTestKit.FindSlot(inventory, ItemDefs.AntiRadId);
        Assert.Equal(InventoryErrorCode.AlreadyAtMaximum, inventory.UseSlot(antiRadSlot2, survival).Code);

        int waterSlot = InventoryTestKit.FindSlot(inventory, ItemDefs.WaterId);
        survival.Health = 50;
        Assert.True(inventory.UseSlot(waterSlot, survival).Success);
        InventoryTestKit.Close(54, survival.Health);

        int toolSlot = InventoryTestKit.FindSlot(inventory, ItemDefs.MultitoolMkIId);
        InventoryResult notUsable = inventory.UseSlot(toolSlot, survival);
        Assert.False(notUsable.Success);
        Assert.Equal(InventoryErrorCode.ItemNotUsable, notUsable.Code);
        Assert.Contains("нельзя использовать", notUsable.Message);

        int fuelGelSlot = InventoryTestKit.FindSlot(inventory, 13);
        Assert.Equal(InventoryErrorCode.ItemNotUsable, inventory.UseSlot(fuelGelSlot, survival).Code);

        Assert.Equal(InventoryErrorCode.SlotOutOfRange, inventory.UseSlot(99, survival).Code);
        Assert.Equal(InventoryErrorCode.EmptySlot, inventory.UseQuickSlot(0, survival).Code);

        int quickMedkitSlot = InventoryTestKit.FindSlot(inventory, 12);
        Assert.True(inventory.EquipQuickSlot(quickMedkitSlot, 0).Success);
        survival.Health = 10;
        Assert.True(inventory.UseQuickSlot(0, survival).Success);
        InventoryTestKit.Close(50, survival.Health);
    }

    [Fact]
    public void PlayerInventory_DropAndMove_UpdateQuickSlotsAndQuestRestriction()
    {
        var inventory = new PlayerInventory();
        Assert.True(inventory.Add(16, 1).Success);
        Assert.True(inventory.Add(ItemDefs.StoneId, 5).Success);
        Assert.True(inventory.Add(ItemDefs.MultitoolMkIId, 1).Success);
        Assert.True(inventory.Add(12, 1).Success);

        int questSlot = InventoryTestKit.FindSlot(inventory, 16);
        InventoryResult questDrop = inventory.DropSlot(questSlot, 1);
        Assert.False(questDrop.Success);
        Assert.Equal(InventoryErrorCode.QuestItemRestricted, questDrop.Code);
        Assert.NotNull(inventory.Slots[questSlot]);

        int stoneSlot = InventoryTestKit.FindSlot(inventory, ItemDefs.StoneId);
        Assert.True(inventory.DropSlot(stoneSlot, 2).Success);
        Assert.Equal(3, inventory.Slots[stoneSlot]!.Count);
        Assert.True(inventory.DropSlot(stoneSlot, 3).Success);
        Assert.Null(inventory.Slots[stoneSlot]);

        int toolSlot = InventoryTestKit.FindSlot(inventory, ItemDefs.MultitoolMkIId);
        int medkitSlot = InventoryTestKit.FindSlot(inventory, 12);
        Assert.True(inventory.EquipQuickSlot(toolSlot, 0).Success);
        Assert.True(inventory.EquipQuickSlot(medkitSlot, 1).Success);

        Assert.True(inventory.MoveSlot(toolSlot, medkitSlot, 1).Success);
        Assert.Equal(medkitSlot, inventory.QuickSlots[0]);
        Assert.Equal(toolSlot, inventory.QuickSlots[1]);
        Assert.Equal(medkitSlot, inventory.ActiveToolSlot);

        int freeSlot = 5;
        Assert.True(inventory.MoveSlot(medkitSlot, freeSlot, 1).Success);
        Assert.Equal(freeSlot, inventory.QuickSlots[0]);
        Assert.Equal(freeSlot, inventory.ActiveToolSlot);
        Assert.Equal(ToolMode.Mining, inventory.ActiveToolMode);

        DropResultCheck(inventory);
    }

    private static void DropResultCheck(PlayerInventory inventory)
    {
        int toolSlot = inventory.ActiveToolSlot;
        Assert.True(inventory.DropSlot(toolSlot, 1).Success);
        Assert.Equal(-1, inventory.ActiveToolSlot);
        Assert.Equal(ToolMode.None, inventory.ActiveToolMode);
        Assert.Equal(-1, inventory.QuickSlots[0]);
    }

    [Fact]
    public void InventorySystem_TransferBetweenContainers_IsAtomic()
    {
        var system = new InventorySystem(personalSlots: 4, personalMaxWeightKg: 25, shipSlots: 4, shipMaxWeightKg: 10, roverSlots: 2, roverMaxWeightKg: 4);
        Assert.True(system.Personal.Add(ItemDefs.StoneId, 10).Success);
        Assert.True(system.Personal.Add(16, 1).Success);
        Assert.True(system.Personal.Add(ItemDefs.MultitoolMkIId, 1).Success);

        Assert.Equal(InventoryErrorCode.SameContainer, system.Transfer(StorageKind.Personal, 0, 1, StorageKind.Personal).Code);
        Assert.Equal(InventoryErrorCode.SlotOutOfRange, system.Transfer(StorageKind.Personal, 99, 1, StorageKind.ShipHold).Code);
        Assert.Equal(InventoryErrorCode.InvalidCount, system.Transfer(StorageKind.Personal, 0, 0, StorageKind.ShipHold).Code);
        Assert.Equal(InventoryErrorCode.NotEnoughItems, system.Transfer(StorageKind.Personal, 0, 11, StorageKind.ShipHold).Code);
        Assert.Equal(InventoryErrorCode.EmptySlot, system.Transfer(StorageKind.Personal, 3, 1, StorageKind.ShipHold).Code);

        Assert.True(system.MoveToShip(0, 4).Success);
        Assert.Equal(6, system.Personal.Container.CountOf(ItemDefs.StoneId));
        Assert.Equal(4, system.ShipHold.CountOf(ItemDefs.StoneId));
        InventoryTestKit.Close((6 * 0.6) + 0.1 + 4.0, system.Personal.WeightKg);
        InventoryTestKit.Close(4 * 0.6, system.ShipHold.WeightKg);

        Assert.True(system.MoveFromShip(0, 2).Success);
        Assert.Equal(8, system.Personal.Container.CountOf(ItemDefs.StoneId));
        Assert.Equal(2, system.ShipHold.CountOf(ItemDefs.StoneId));

        Assert.True(system.MoveToRover(0, 5).Success);
        Assert.Equal(3, system.Personal.Container.CountOf(ItemDefs.StoneId));
        Assert.Equal(5, system.Rover.CountOf(ItemDefs.StoneId));

        InventoryResult roverHeavy = system.Transfer(StorageKind.Personal, 0, 2, StorageKind.Rover);
        Assert.False(roverHeavy.Success);
        Assert.Equal(InventoryErrorCode.TooHeavy, roverHeavy.Code);
        Assert.Equal(3, system.Personal.Container.CountOf(ItemDefs.StoneId));
        Assert.Equal(5, system.Rover.CountOf(ItemDefs.StoneId));

        int toolSlot = InventoryTestKit.FindSlot(system.Personal, ItemDefs.MultitoolMkIId);
        Assert.True(system.Personal.EquipQuickSlot(toolSlot, 0).Success);
        Assert.True(system.MoveToShip(toolSlot, 1).Success);
        Assert.Equal(1, system.ShipHold.CountOf(ItemDefs.MultitoolMkIId));
        Assert.Equal(-1, system.Personal.ActiveToolSlot);
        Assert.Equal(-1, system.Personal.QuickSlots[0]);

        Assert.True(system.MoveToShip(1, 1).Success);
        Assert.Equal(1, system.ShipHold.CountOf(16));
    }

    [Fact]
    public void InventorySystem_TransferGiftBoxOnlyWhole()
    {
        var system = new InventorySystem(personalSlots: 4);
        Assert.True(system.Personal.Add(ItemDefs.StoneId, 3).Success);
        int stoneSlot = InventoryTestKit.FindSlot(system.Personal, ItemDefs.StoneId);
        InventoryResult wrap = system.WrapGift(new[] { stoneSlot }, "note", GiftWrapKind.Neutral);
        Assert.True(wrap.Success);
        int giftSlot = InventoryTestKit.FindSlot(system.Personal, ItemDefs.GiftBoxId);

        InventoryResult partial = system.Transfer(StorageKind.Personal, giftSlot, 0, StorageKind.ShipHold);
        Assert.False(partial.Success);
        Assert.Equal(InventoryErrorCode.InvalidCount, partial.Code);

        Assert.True(system.Transfer(StorageKind.Personal, giftSlot, 1, StorageKind.ShipHold).Success);
        Assert.Null(system.Personal.Container.GetSlot(giftSlot));
        Assert.Equal(1, system.ShipHold.CountOf(ItemDefs.GiftBoxId));
        Assert.True(system.ShipHold.WeightKg > 0.2);
    }
}
