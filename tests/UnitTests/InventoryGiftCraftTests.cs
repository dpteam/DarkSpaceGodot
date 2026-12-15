using System;
using DarkSpace.Core.Inventory;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты подарочных коробок, дарения и детерминированного крафта.</summary>
public sealed class InventoryGiftCraftTests
{
    [Fact]
    public void Gift_WrapAndUnwrap_RestoresContentsWithoutDuplication()
    {
        var system = new InventorySystem();
        Assert.True(system.Personal.Add(ItemDefs.StoneId, 5).Success);
        Assert.True(system.Personal.Add(ItemDefs.IronOreId, 3).Success);
        Assert.True(system.Personal.Add(ItemDefs.MultitoolMkIId, 1, 77, 42).Success);

        int stoneSlot = InventoryTestKit.FindSlot(system.Personal, ItemDefs.StoneId);
        int ironSlot = InventoryTestKit.FindSlot(system.Personal, ItemDefs.IronOreId);
        int toolSlot = InventoryTestKit.FindSlot(system.Personal, ItemDefs.MultitoolMkIId);

        InventoryResult wrap = system.WrapGift(
            new[] { stoneSlot, ironSlot, toolSlot },
            "С Новым годом!",
            GiftWrapKind.NewYear);
        Assert.True(wrap.Success);
        Assert.Equal(ItemDefs.GiftBoxId, wrap.ItemId);
        Assert.Equal(1, wrap.GiftId);
        Assert.Equal(0, system.Personal.Container.CountOf(ItemDefs.StoneId));
        Assert.Equal(0, system.Personal.Container.CountOf(ItemDefs.IronOreId));
        Assert.Equal(0, system.Personal.Container.CountOf(ItemDefs.MultitoolMkIId));
        Assert.Equal(1, system.Personal.Container.CountOf(ItemDefs.GiftBoxId));
        Assert.Equal(1, system.Gifts.Count);

        Assert.True(system.Gifts.TryGet(wrap.GiftId, out GiftBoxData? gift));
        Assert.NotNull(gift);
        Assert.Equal("С Новым годом!", gift!.Note);
        Assert.Equal(GiftWrapKind.NewYear, gift.Wrap);
        Assert.Equal(3, gift.Contents.Count);

        int giftSlot = InventoryTestKit.FindSlot(system.Personal, ItemDefs.GiftBoxId);
        ItemStack giftStack = system.Personal.Slots[giftSlot]!;
        Assert.Equal(wrap.GiftId, giftStack.GiftId);
        double expectedContentsWeight = (5 * 0.6) + (3 * 1.2) + 4.0;
        InventoryTestKit.Close(expectedContentsWeight, giftStack.ExtraWeightKg, 1e-6);
        InventoryTestKit.Close(expectedContentsWeight + 0.2, system.Personal.WeightKg, 1e-6);

        double weightBeforeUnwrap = system.Personal.WeightKg;
        InventoryResult unwrap = system.UnwrapGift(giftSlot);
        Assert.True(unwrap.Success);
        Assert.Equal(0, system.Gifts.Count);
        Assert.Equal(5, system.Personal.Container.CountOf(ItemDefs.StoneId));
        Assert.Equal(3, system.Personal.Container.CountOf(ItemDefs.IronOreId));
        Assert.Equal(1, system.Personal.Container.CountOf(ItemDefs.MultitoolMkIId));
        InventoryTestKit.Close(weightBeforeUnwrap - 0.2, system.Personal.WeightKg, 1e-6);

        int restoredToolSlot = InventoryTestKit.FindSlot(system.Personal, ItemDefs.MultitoolMkIId);
        ItemStack restoredTool = system.Personal.Slots[restoredToolSlot]!;
        Assert.Equal(77, restoredTool.DurabilityPercent);
        Assert.Equal(42, restoredTool.Energy);

        InventoryResult missingBox = system.UnwrapGift(10);
        Assert.False(missingBox.Success);
        Assert.Equal(InventoryErrorCode.EmptySlot, missingBox.Code);
    }

    [Fact]
    public void Gift_Wrap_RejectsQuestItemsGiftBoxesBadSelectionsAndLongNotes()
    {
        var system = new InventorySystem();
        Assert.True(system.Personal.Add(16, 1).Success);
        Assert.True(system.Personal.Add(ItemDefs.StoneId, 5).Success);
        Assert.True(system.Personal.Add(ItemDefs.GiftBoxId, 1).Success);

        int questSlot = InventoryTestKit.FindSlot(system.Personal, 16);
        int stoneSlot = InventoryTestKit.FindSlot(system.Personal, ItemDefs.StoneId);
        int boxSlot = InventoryTestKit.FindSlot(system.Personal, ItemDefs.GiftBoxId);
        int emptySlot = -1;
        for (int i = 0; i < system.Personal.CapacitySlots; i++)
        {
            if (system.Personal.Slots[i] is null)
            {
                emptySlot = i;
                break;
            }
        }

        Assert.True(emptySlot >= 0);

        InventoryResult nullSelection = system.WrapGift(null, "note", GiftWrapKind.Neutral);
        Assert.False(nullSelection.Success);
        Assert.Equal(InventoryErrorCode.InvalidParameter, nullSelection.Code);

        InventoryResult emptySelection = system.WrapGift(Array.Empty<int>(), "note", GiftWrapKind.Neutral);
        Assert.False(emptySelection.Success);
        Assert.Equal(InventoryErrorCode.GiftEmpty, emptySelection.Code);

        InventoryResult longNote = system.WrapGift(new[] { stoneSlot }, new string('а', InventoryMessages.MaxGiftNoteLength + 1), GiftWrapKind.Neutral);
        Assert.False(longNote.Success);
        Assert.Equal(InventoryErrorCode.GiftNoteTooLong, longNote.Code);
        Assert.Contains("Записка", longNote.Message);

        InventoryResult duplicate = system.WrapGift(new[] { stoneSlot, stoneSlot }, "note", GiftWrapKind.Neutral);
        Assert.False(duplicate.Success);
        Assert.Equal(InventoryErrorCode.InvalidParameter, duplicate.Code);

        InventoryResult outOfRange = system.WrapGift(new[] { 99 }, "note", GiftWrapKind.Neutral);
        Assert.False(outOfRange.Success);
        Assert.Equal(InventoryErrorCode.SlotOutOfRange, outOfRange.Code);

        InventoryResult emptySlotResult = system.WrapGift(new[] { emptySlot }, "note", GiftWrapKind.Neutral);
        Assert.False(emptySlotResult.Success);
        Assert.Equal(InventoryErrorCode.EmptySlot, emptySlotResult.Code);

        InventoryResult quest = system.WrapGift(new[] { questSlot }, "note", GiftWrapKind.Neutral);
        Assert.False(quest.Success);
        Assert.Equal(InventoryErrorCode.QuestItemRestricted, quest.Code);
        Assert.NotNull(system.Personal.Slots[questSlot]);

        InventoryResult nestedBox = system.WrapGift(new[] { boxSlot }, "note", GiftWrapKind.Neutral);
        Assert.False(nestedBox.Success);
        Assert.Equal(InventoryErrorCode.NotGiftable, nestedBox.Code);

        Assert.Equal(0, system.Gifts.Count);
        Assert.Equal(1, system.Gifts.NextGiftId);
        Assert.Equal(5, system.Personal.Container.CountOf(ItemDefs.StoneId));

        InventoryResult trimmedNote = system.WrapGift(
            new[] { stoneSlot },
            new string('б', InventoryMessages.MaxGiftNoteLength),
            GiftWrapKind.Autumn);
        Assert.True(trimmedNote.Success);
        Assert.True(system.Gifts.TryGet(trimmedNote.GiftId, out GiftBoxData? gift));
        Assert.Equal(InventoryMessages.MaxGiftNoteLength, gift!.Note.Length);
    }

    [Fact]
    public void Gift_Wrap_TooLarge_FailsAtomically()
    {
        var system = new InventorySystem(personalSlots: 2, personalMaxWeightKg: 6.0);
        Assert.True(system.Personal.Add(ItemDefs.StoneId, 10).Success);
        int stoneSlot = InventoryTestKit.FindSlot(system.Personal, ItemDefs.StoneId);

        InventoryResult wrap = system.WrapGift(new[] { stoneSlot }, "тяжёлый", GiftWrapKind.Neutral);
        Assert.False(wrap.Success);
        Assert.Equal(InventoryErrorCode.GiftTooLarge, wrap.Code);
        Assert.False(string.IsNullOrWhiteSpace(wrap.Message));
        Assert.Equal(10, system.Personal.Container.CountOf(ItemDefs.StoneId));
        Assert.Equal(1, system.Personal.UsedSlots);
        Assert.Equal(0, system.Gifts.Count);
        Assert.Equal(1, system.Gifts.NextGiftId);
        InventoryTestKit.Close(6.0, system.Personal.WeightKg, 1e-6);
    }

    [Fact]
    public void Gift_Unwrap_NotEnoughSlots_FailsAndKeepsBox()
    {
        var system = new InventorySystem(personalSlots: 3, personalMaxWeightKg: 100.0);
        Assert.True(system.Personal.Add(ItemDefs.StoneId, 5).Success);
        Assert.True(system.Personal.Add(ItemDefs.WoodId, 5).Success);
        int stoneSlot = InventoryTestKit.FindSlot(system.Personal, ItemDefs.StoneId);
        int woodSlot = InventoryTestKit.FindSlot(system.Personal, ItemDefs.WoodId);

        InventoryResult wrap = system.WrapGift(new[] { stoneSlot, woodSlot }, "два стака", GiftWrapKind.Birthday);
        Assert.True(wrap.Success);
        int boxSlot = InventoryTestKit.FindSlot(system.Personal, ItemDefs.GiftBoxId);
        Assert.True(boxSlot >= 0);

        Assert.True(system.Personal.Add(ItemDefs.MultitoolMkIId, 1).Success);
        Assert.True(system.Personal.Add(ItemDefs.IronOreId, 1).Success);
        Assert.Equal(3, system.Personal.UsedSlots);
        Assert.Equal(-1, system.Personal.Container.FindEmptySlot());

        string before = system.ToJson();
        InventoryResult unwrap = system.UnwrapGift(boxSlot);
        Assert.False(unwrap.Success);
        Assert.Equal(InventoryErrorCode.GiftTooLarge, unwrap.Code);
        Assert.Contains("распаковать", unwrap.Message);
        Assert.Equal(before, system.ToJson());
        Assert.Equal(1, system.Gifts.Count);
        Assert.Equal(1, system.Personal.Container.CountOf(ItemDefs.GiftBoxId));
        Assert.Equal(0, system.Personal.Container.CountOf(ItemDefs.StoneId));
        Assert.Equal(0, system.Personal.Container.CountOf(ItemDefs.WoodId));

        int toolSlot = InventoryTestKit.FindSlot(system.Personal, ItemDefs.MultitoolMkIId);
        Assert.True(system.Personal.DropSlot(toolSlot, 1).Success);
        InventoryResult unwrapped = system.UnwrapGift(boxSlot);
        Assert.True(unwrapped.Success);
        Assert.Equal(5, system.Personal.Container.CountOf(ItemDefs.StoneId));
        Assert.Equal(5, system.Personal.Container.CountOf(ItemDefs.WoodId));
        Assert.Equal(0, system.Gifts.Count);
        Assert.Equal(0, system.Personal.Container.CountOf(ItemDefs.GiftBoxId));
    }

    [Fact]
    public void Gift_GiveGift_FullRecipient_ExactMessage_AndBoxStaysWithSender()
    {
        var sender = new InventorySystem();
        Assert.True(sender.Personal.Add(ItemDefs.StoneId, 2).Success);
        int stoneSlot = InventoryTestKit.FindSlot(sender.Personal, ItemDefs.StoneId);
        InventoryResult wrap = sender.WrapGift(new[] { stoneSlot }, "подарок", GiftWrapKind.Neutral);
        Assert.True(wrap.Success);
        int giftSlot = InventoryTestKit.FindSlot(sender.Personal, ItemDefs.GiftBoxId);

        var fullBySlots = new InventorySystem(personalSlots: 1, personalMaxWeightKg: 25.0);
        Assert.True(fullBySlots.Personal.Add(ItemDefs.StoneId, 1).Success);

        string senderBefore = sender.ToJson();
        InventoryResult fullResult = sender.GiveGift(giftSlot, fullBySlots);
        Assert.False(fullResult.Success);
        Assert.Equal(InventoryErrorCode.RecipientInventoryFull, fullResult.Code);
        Assert.Equal("У вас чот слишком крупный подарок, почистите инвентарь", fullResult.Message);
        Assert.Equal(InventoryMessages.GiftRecipientInventoryFull, fullResult.Message);
        Assert.Equal(senderBefore, sender.ToJson());
        Assert.Equal(1, sender.Gifts.Count);
        Assert.Equal(0, fullBySlots.Gifts.Count);
        Assert.Equal(1, fullBySlots.Personal.Container.CountOf(ItemDefs.StoneId));
        Assert.Equal(0, fullBySlots.Personal.Container.CountOf(ItemDefs.GiftBoxId));

        var overweight = new InventorySystem(personalSlots: 4, personalMaxWeightKg: 1.0);
        Assert.True(overweight.Personal.Add(ItemDefs.PlantFoodId, 1).Success);
        InventoryResult heavyResult = sender.GiveGift(giftSlot, overweight);
        Assert.False(heavyResult.Success);
        Assert.Equal(InventoryErrorCode.RecipientInventoryFull, heavyResult.Code);
        Assert.Equal("У вас чот слишком крупный подарок, почистите инвентарь", heavyResult.Message);
        Assert.Equal(1, sender.Gifts.Count);
        Assert.Equal(0, overweight.Gifts.Count);
        Assert.Equal(0, overweight.Personal.Container.CountOf(ItemDefs.GiftBoxId));

        InventoryResult self = sender.GiveGift(giftSlot, sender);
        Assert.False(self.Success);
        Assert.Equal(InventoryErrorCode.CannotGiftToSelf, self.Code);
        Assert.False(string.IsNullOrWhiteSpace(self.Message));

        Assert.True(sender.Personal.Add(ItemDefs.WoodId, 1).Success);
        int woodSlot = InventoryTestKit.FindSlot(sender.Personal, ItemDefs.WoodId);
        InventoryResult notBox = sender.GiveGift(woodSlot, fullBySlots);
        Assert.False(notBox.Success);
        Assert.Equal(InventoryErrorCode.NotGiftBox, notBox.Code);

        Assert.True(sender.Personal.Add(ItemDefs.GiftBoxId, 1).Success);
        int emptyBoxSlot = -1;
        for (int i = 0; i < sender.Personal.CapacitySlots; i++)
        {
            ItemStack? stack = sender.Personal.Slots[i];
            if (stack is not null && stack.ItemId == ItemDefs.GiftBoxId && stack.GiftId == 0)
            {
                emptyBoxSlot = i;
                break;
            }
        }

        Assert.True(emptyBoxSlot >= 0);
        InventoryResult emptyBox = sender.GiveGift(emptyBoxSlot, fullBySlots);
        Assert.False(emptyBox.Success);
        Assert.Equal(InventoryErrorCode.GiftEmpty, emptyBox.Code);
        Assert.Equal(1, sender.Gifts.Count);
    }

    [Fact]
    public void Gift_GiveGift_Success_RecipientUnwraps_NoDup()
    {
        var sender = new InventorySystem();
        Assert.True(sender.Personal.Add(ItemDefs.StoneId, 5).Success);
        Assert.True(sender.Personal.Add(ItemDefs.WoodId, 3).Success);
        int stoneSlot = InventoryTestKit.FindSlot(sender.Personal, ItemDefs.StoneId);
        int woodSlot = InventoryTestKit.FindSlot(sender.Personal, ItemDefs.WoodId);
        InventoryResult wrap = sender.WrapGift(new[] { stoneSlot, woodSlot }, "Держи", GiftWrapKind.Autumn);
        Assert.True(wrap.Success);
        int giftSlot = InventoryTestKit.FindSlot(sender.Personal, ItemDefs.GiftBoxId);

        var recipient = new InventorySystem();
        InventoryResult give = sender.GiveGift(giftSlot, recipient);
        Assert.True(give.Success);
        Assert.Equal(0, sender.Gifts.Count);
        Assert.Equal(0, sender.Personal.Container.CountOf(ItemDefs.GiftBoxId));
        Assert.Equal(1, recipient.Gifts.Count);
        Assert.Equal(1, recipient.Personal.Container.CountOf(ItemDefs.GiftBoxId));
        Assert.True(recipient.Gifts.TryGet(give.GiftId, out GiftBoxData? gift));
        Assert.Equal("Держи", gift!.Note);
        Assert.Equal(GiftWrapKind.Autumn, gift.Wrap);
        Assert.Equal(2, gift.Contents.Count);

        int recipientGiftSlot = InventoryTestKit.FindSlot(recipient.Personal, ItemDefs.GiftBoxId);
        Assert.True(recipient.UnwrapGift(recipientGiftSlot).Success);
        Assert.Equal(0, recipient.Gifts.Count);
        Assert.Equal(5, recipient.Personal.Container.CountOf(ItemDefs.StoneId));
        Assert.Equal(3, recipient.Personal.Container.CountOf(ItemDefs.WoodId));
        Assert.Equal(0, sender.Personal.Container.CountOf(ItemDefs.StoneId));
        Assert.Equal(0, sender.Personal.Container.CountOf(ItemDefs.WoodId));
        Assert.Equal(0, recipient.Personal.Container.CountOf(ItemDefs.GiftBoxId));
    }

    [Fact]
    public void Gift_CraftedEmptyBox_WrapIntoIt_AndUnwrapEmptyFails()
    {
        var system = new InventorySystem();
        Assert.True(system.Personal.Add(ItemDefs.GiftBoxId, 1).Success);
        int emptyBoxSlot = InventoryTestKit.FindSlot(system.Personal, ItemDefs.GiftBoxId);

        InventoryResult emptyUnwrap = system.UnwrapGift(emptyBoxSlot);
        Assert.False(emptyUnwrap.Success);
        Assert.Equal(InventoryErrorCode.GiftEmpty, emptyUnwrap.Code);
        Assert.Equal(InventoryMessages.GiftBoxIsEmpty, emptyUnwrap.Message);
        Assert.Equal(1, system.Personal.Container.CountOf(ItemDefs.GiftBoxId));

        Assert.True(system.Personal.Add(ItemDefs.StoneId, 3).Success);
        int stoneSlot = InventoryTestKit.FindSlot(system.Personal, ItemDefs.StoneId);
        double weightBefore = system.Personal.WeightKg;

        InventoryResult wrap = system.WrapGift(new[] { stoneSlot }, "в коробке", GiftWrapKind.Neutral, emptyBoxSlot);
        Assert.True(wrap.Success);
        Assert.Equal(1, system.Gifts.Count);
        Assert.Equal(1, system.Personal.Container.CountOf(ItemDefs.GiftBoxId));
        Assert.Equal(0, system.Personal.Container.CountOf(ItemDefs.StoneId));
        InventoryTestKit.Close(weightBefore, system.Personal.WeightKg, 1e-6);

        int giftSlot = InventoryTestKit.FindSlot(system.Personal, ItemDefs.GiftBoxId);
        Assert.True(system.UnwrapGift(giftSlot).Success);
        Assert.Equal(3, system.Personal.Container.CountOf(ItemDefs.StoneId));
        Assert.Equal(0, system.Personal.Container.CountOf(ItemDefs.GiftBoxId));
    }

    [Fact]
    public void Gift_Unwrap_MissingRegistryEntry_FailsSafely()
    {
        var system = new InventorySystem();
        Assert.True(system.Personal.Add(ItemDefs.GiftBoxId, 1, giftId: 77, extraWeightKg: 0.5).Success);
        int slot = InventoryTestKit.FindSlot(system.Personal, ItemDefs.GiftBoxId);
        InventoryResult result = system.UnwrapGift(slot);
        Assert.False(result.Success);
        Assert.Equal(InventoryErrorCode.GiftContentsMissing, result.Code);
        Assert.Equal(1, system.Personal.Container.CountOf(ItemDefs.GiftBoxId));
        Assert.Equal(0, system.Gifts.Count);
    }

    [Fact]
    public void Craft_OxygenCartridge_IsDeterministicAndConsumesIngredients()
    {
        static InventorySystem Build()
        {
            var system = new InventorySystem();
            Assert.True(system.Personal.Add(ItemDefs.IceId, 2).Success);
            Assert.True(system.Personal.Add(ItemDefs.WaterId, 2).Success);
            Assert.True(system.Personal.Add(ItemDefs.SuitBatteryId, 2).Success);
            return system;
        }

        InventorySystem first = Build();
        InventorySystem second = Build();
        InventoryResult r1 = first.Craft(RecipeCatalog.OxygenCartridge, 2);
        InventoryResult r2 = second.Craft(RecipeCatalog.OxygenCartridge, 2);
        Assert.True(r1.Success);
        Assert.Equal(r2, r1);
        Assert.Equal(ItemDefs.OxygenCartridgeId, r1.ItemId);
        Assert.Equal(2, r1.Count);
        Assert.Equal(0, first.Personal.Container.CountOf(ItemDefs.IceId));
        Assert.Equal(0, first.Personal.Container.CountOf(ItemDefs.WaterId));
        Assert.Equal(0, first.Personal.Container.CountOf(ItemDefs.SuitBatteryId));
        Assert.Equal(2, first.Personal.Container.CountOf(ItemDefs.OxygenCartridgeId));
        Assert.Equal(first.ToJson(), second.ToJson());
    }

    [Theory]
    [InlineData(RecipeCatalog.SuitBattery)]
    [InlineData(RecipeCatalog.Medkit)]
    [InlineData(RecipeCatalog.Filter)]
    [InlineData(RecipeCatalog.GiftBox)]
    [InlineData(RecipeCatalog.MultitoolMkII)]
    [InlineData(RecipeCatalog.MultitoolMkIII)]
    public void Craft_BasicRecipes_ProduceExpectedOutputs(string recipeId)
    {
        Assert.True(RecipeCatalog.TryGet(recipeId, out RecipeDef? recipe));
        Assert.NotNull(recipe);
        var system = new InventorySystem();
        foreach (RecipeIngredient ingredient in recipe!.Ingredients)
        {
            Assert.True(system.Personal.Add(ingredient.ItemId, ingredient.Count).Success);
        }

        InventoryResult result = system.Craft(recipeId);
        Assert.True(result.Success);
        Assert.Equal(recipe.OutputItemId, result.ItemId);
        Assert.Equal(recipe.OutputCount, result.Count);
        Assert.Equal(recipe.OutputCount, system.Personal.Container.CountOf(recipe.OutputItemId));

        foreach (RecipeIngredient ingredient in recipe.Ingredients)
        {
            if (ingredient.ItemId != recipe.OutputItemId)
            {
                Assert.Equal(0, system.Personal.Container.CountOf(ingredient.ItemId));
            }
        }

        if (recipeId == RecipeCatalog.GiftBox)
        {
            int boxSlot = InventoryTestKit.FindSlot(system.Personal, ItemDefs.GiftBoxId);
            Assert.Equal(0, system.Personal.Slots[boxSlot]!.GiftId);
        }

        if (recipeId == RecipeCatalog.MultitoolMkII)
        {
            int mk2Slot = InventoryTestKit.FindSlot(system.Personal, ItemDefs.MultitoolMkIIId);
            Assert.Equal(ItemDefs.GetById(ItemDefs.MultitoolMkIIId).MaxEnergy, system.Personal.Slots[mk2Slot]!.Energy);
        }
    }

    [Fact]
    public void Craft_MissingUnknownAndInvalid_DoNotMutate()
    {
        var system = new InventorySystem();
        Assert.True(system.Personal.Add(ItemDefs.IceId, 1).Success);
        Assert.True(system.Personal.Add(ItemDefs.MultitoolMkIId, 1).Success);
        int toolSlot = InventoryTestKit.FindSlot(system.Personal, ItemDefs.MultitoolMkIId);
        Assert.True(system.Personal.EquipQuickSlot(toolSlot, 0).Success);

        string before = system.ToJson();
        InventoryResult missing = system.Craft(RecipeCatalog.OxygenCartridge, 1);
        Assert.False(missing.Success);
        Assert.Equal(InventoryErrorCode.MissingIngredients, missing.Code);
        Assert.Contains("Кислородный картридж", missing.Message);
        Assert.Contains("Вода", missing.Message);
        Assert.Equal(before, system.ToJson());
        Assert.Equal(toolSlot, system.Personal.ActiveToolSlot);

        InventoryResult unknown = system.Craft("unknown-recipe", 1);
        Assert.False(unknown.Success);
        Assert.Equal(InventoryErrorCode.UnknownRecipe, unknown.Code);
        Assert.Contains("unknown-recipe", unknown.Message);

        InventoryResult emptyId = system.Craft(string.Empty, 1);
        Assert.False(emptyId.Success);
        Assert.Equal(InventoryErrorCode.UnknownRecipe, emptyId.Code);

        InventoryResult zeroCount = system.Craft(RecipeCatalog.OxygenCartridge, 0);
        Assert.False(zeroCount.Success);
        Assert.Equal(InventoryErrorCode.InvalidCount, zeroCount.Code);

        InventoryResult negativeCount = system.Craft(RecipeCatalog.OxygenCartridge, -2);
        Assert.False(negativeCount.Success);
        Assert.Equal(InventoryErrorCode.InvalidCount, negativeCount.Code);

        InventoryResult overflow = system.Craft(RecipeCatalog.Medkit, int.MaxValue);
        Assert.False(overflow.Success);
        Assert.Equal(InventoryErrorCode.InvalidCount, overflow.Code);
        Assert.Equal(before, system.ToJson());
    }

    [Fact]
    public void Craft_MultitoolUpgrade_KeepsQuickSlotOnNewTool()
    {
        var system = new InventorySystem();
        Assert.True(system.Personal.Add(ItemDefs.MultitoolMkIId, 1).Success);
        Assert.True(system.Personal.Add(ItemDefs.IronOreId, 2).Success);
        Assert.True(system.Personal.Add(ItemDefs.RareEarthMetalsId, 1).Success);
        int toolSlot = InventoryTestKit.FindSlot(system.Personal, ItemDefs.MultitoolMkIId);
        Assert.True(system.Personal.EquipQuickSlot(toolSlot, 0).Success);
        Assert.Equal(toolSlot, system.Personal.ActiveToolSlot);
        Assert.Equal(ToolMode.Mining, system.Personal.ActiveToolMode);

        InventoryResult craft = system.Craft(RecipeCatalog.MultitoolMkII, 1);
        Assert.True(craft.Success);
        Assert.Equal(0, system.Personal.Container.CountOf(ItemDefs.MultitoolMkIId));
        Assert.Equal(1, system.Personal.Container.CountOf(ItemDefs.MultitoolMkIIId));
        int upgradedSlot = InventoryTestKit.FindSlot(system.Personal, ItemDefs.MultitoolMkIIId);
        Assert.Equal(upgradedSlot, system.Personal.ActiveToolSlot);
        Assert.Equal(upgradedSlot, system.Personal.QuickSlots[0]);
        Assert.Equal(ToolMode.Mining, system.Personal.ActiveToolMode);
    }
}
