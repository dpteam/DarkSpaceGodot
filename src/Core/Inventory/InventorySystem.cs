using System;
using System.Collections.Generic;
using DarkSpace.Core.Surface;

namespace DarkSpace.Core.Inventory;

/// <summary>
/// Фасад инвентаря и выживания игрока Phase 0: личный инвентарь, трюм корабля, трюм ровера,
/// реестр подарков, состояние скафандра. Не интегрирован в снимок/сеть/UI.
/// </summary>
/// <remarks>
/// Все операции атомарны и возвращают <see cref="InventoryResult"/> с кодом причины и русским текстом.
/// Детерминизм обеспечен отсутствием <c>System.Random</c>/<c>DateTime.Now</c> и инвариантной культурой.
/// </remarks>
public sealed partial class InventorySystem
{
    /// <summary>Базовая вместимость трюма корабля в слотах.</summary>
    public const int DefaultShipHoldSlots = 24;

    /// <summary>Базовый лимит веса трюма корабля, кг.</summary>
    public const double DefaultShipHoldWeightKg = 200.0;

    /// <summary>Базовая вместимость трюма ровера в слотах.</summary>
    public const int DefaultRoverSlots = 8;

    /// <summary>Базовый лимит веса трюма ровера, кг.</summary>
    public const double DefaultRoverWeightKg = 60.0;

    /// <summary>Создаёт систему инвентаря с заданными параметрами контейнеров.</summary>
    /// <param name="personalSlots">Слоты личного инвентаря (по умолчанию 12).</param>
    /// <param name="personalMaxWeightKg">Лимит веса личного инвентаря (по умолчанию 25 кг).</param>
    /// <param name="shipSlots">Слоты трюма корабля (по умолчанию 24).</param>
    /// <param name="shipMaxWeightKg">Лимит веса трюма корабля (по умолчанию 200 кг).</param>
    /// <param name="roverSlots">Слоты трюма ровера (по умолчанию 8).</param>
    /// <param name="roverMaxWeightKg">Лимит веса трюма ровера (по умолчанию 60 кг).</param>
    public InventorySystem(
        int personalSlots = PlayerInventory.DefaultCapacitySlots,
        double personalMaxWeightKg = PlayerInventory.DefaultMaxWeightKg,
        int shipSlots = DefaultShipHoldSlots,
        double shipMaxWeightKg = DefaultShipHoldWeightKg,
        int roverSlots = DefaultRoverSlots,
        double roverMaxWeightKg = DefaultRoverWeightKg)
    {
        Personal = new PlayerInventory(personalSlots, personalMaxWeightKg);
        ShipHold = new ItemContainer(StorageKind.ShipHold, shipSlots, shipMaxWeightKg);
        Rover = new ItemContainer(StorageKind.Rover, roverSlots, roverMaxWeightKg);
        Gifts = new GiftRegistry();
        Survival = new SurvivalState();
    }

    /// <summary>Личный инвентарь игрока (слоты, вес, быстрые слоты, активный мультитул).</summary>
    public PlayerInventory Personal { get; }

    /// <summary>Трюм корабля.</summary>
    public ItemContainer ShipHold { get; }

    /// <summary>Трюм ровера.</summary>
    public ItemContainer Rover { get; }

    /// <summary>Реестр содержимого подарочных коробок.</summary>
    public GiftRegistry Gifts { get; }

    /// <summary>Состояние скафандра и выживания.</summary>
    public SurvivalState Survival { get; }

    /// <summary>Возвращает контейнер по типу хранилища.</summary>
    /// <param name="kind">Тип хранилища.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если тип неизвестен.</exception>
    public ItemContainer GetContainer(StorageKind kind) => kind switch
    {
        StorageKind.Personal => Personal.Container,
        StorageKind.ShipHold => ShipHold,
        StorageKind.Rover => Rover,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Неизвестный тип контейнера."),
    };

    /// <summary>
    /// Атомарно переносит предметы между контейнерами («инвентарь ↔ трюм / ровер»).
    /// </summary>
    /// <param name="fromKind">Исходный контейнер.</param>
    /// <param name="fromSlot">Индекс исходного слота.</param>
    /// <param name="count">Количество.</param>
    /// <param name="toKind">Целевой контейнер.</param>
    public InventoryResult Transfer(StorageKind fromKind, int fromSlot, int count, StorageKind toKind)
    {
        if (fromKind == toKind)
        {
            return InventoryResult.Fail(InventoryErrorCode.SameContainer, InventoryMessages.SameContainer);
        }

        ItemContainer source = GetContainer(fromKind);
        ItemContainer target = GetContainer(toKind);
        if ((uint)fromSlot >= (uint)source.CapacitySlots)
        {
            return InventoryResult.Fail(InventoryErrorCode.SlotOutOfRange, InventoryMessages.SlotOutOfRange);
        }

        if (count <= 0)
        {
            return InventoryResult.Fail(InventoryErrorCode.InvalidCount, InventoryMessages.InvalidCount);
        }

        ItemStack? stack = source.GetSlot(fromSlot);
        if (stack is null)
        {
            return InventoryResult.Fail(InventoryErrorCode.EmptySlot, InventoryMessages.EmptySlot);
        }

        if (count > stack.Count)
        {
            return InventoryResult.Fail(InventoryErrorCode.NotEnoughItems, InventoryMessages.NotEnoughItems);
        }

        if (!ItemDefs.TryGet(stack.ItemId, out ItemDef? def) || def is null)
        {
            return InventoryResult.Fail(InventoryErrorCode.UnknownItem, InventoryMessages.UnknownItem(stack.ItemId));
        }

        if ((def.Kind == InventoryItemKind.GiftBox || stack.ExtraWeightKg > 0) && count != stack.Count)
        {
            return InventoryResult.Fail(InventoryErrorCode.InvalidCount, "Подарочную коробку можно переносить только целиком.");
        }

        double extraWeight = stack.ExtraWeightKg;
        ItemStack?[] targetSnapshot = target.CloneSlots();
        InventoryResult addResult = target.TryAdd(
            stack.ItemId,
            count,
            stack.DurabilityPercent,
            stack.Energy,
            stack.GiftId,
            extraWeight);
        if (!addResult.Success)
        {
            target.RestoreSlots(targetSnapshot);
            return addResult;
        }

        InventoryResult removeResult = source.Remove(fromSlot, count);
        if (!removeResult.Success)
        {
            target.RestoreSlots(targetSnapshot);
            return removeResult;
        }

        Personal.RefreshQuickSlots();
        return InventoryResult.Ok(stack.ItemId, count, stack.GiftId);
    }

    /// <summary>Переносит предметы из личного инвентаря в трюм корабля.</summary>
    /// <param name="personalSlot">Индекс слота инвентаря.</param>
    /// <param name="count">Количество.</param>
    public InventoryResult MoveToShip(int personalSlot, int count)
        => Transfer(StorageKind.Personal, personalSlot, count, StorageKind.ShipHold);

    /// <summary>Переносит предметы из трюма корабля в личный инвентарь.</summary>
    /// <param name="shipSlot">Индекс слота трюма.</param>
    /// <param name="count">Количество.</param>
    public InventoryResult MoveFromShip(int shipSlot, int count)
        => Transfer(StorageKind.ShipHold, shipSlot, count, StorageKind.Personal);

    /// <summary>Переносит предметы из личного инвентаря в трюм ровера.</summary>
    /// <param name="personalSlot">Индекс слота инвентаря.</param>
    /// <param name="count">Количество.</param>
    public InventoryResult MoveToRover(int personalSlot, int count)
        => Transfer(StorageKind.Personal, personalSlot, count, StorageKind.Rover);

    /// <summary>Переносит предметы из трюма ровера в личный инвентарь.</summary>
    /// <param name="roverSlot">Индекс слота трюма ровера.</param>
    /// <param name="count">Количество.</param>
    public InventoryResult MoveFromRover(int roverSlot, int count)
        => Transfer(StorageKind.Rover, roverSlot, count, StorageKind.Personal);

    /// <summary>
    /// Упаковывает выбранные стаки в подарочную коробку (квестовые и сама коробка запрещены).
    /// </summary>
    /// <param name="slotIndices">Индексы слотов личного инвентаря (без дублей).</param>
    /// <param name="note">Записка (до 240 символов; null — пустая).</param>
    /// <param name="wrap">Вид обёртки.</param>
    /// <param name="emptyBoxSlot">Слот с пустой подарочной коробкой (если упаковка в неё), иначе −1.</param>
    public InventoryResult WrapGift(
        IReadOnlyList<int>? slotIndices,
        string? note,
        GiftWrapKind wrap,
        int emptyBoxSlot = -1)
    {
        if (slotIndices is null)
        {
            return InventoryResult.Fail(InventoryErrorCode.InvalidParameter, InventoryMessages.InvalidParameter);
        }

        if (slotIndices.Count == 0)
        {
            return InventoryResult.Fail(InventoryErrorCode.GiftEmpty, InventoryMessages.GiftEmpty);
        }

        string normalizedNote = note ?? string.Empty;
        if (normalizedNote.Length > InventoryMessages.MaxGiftNoteLength)
        {
            return InventoryResult.Fail(
                InventoryErrorCode.GiftNoteTooLong,
                InventoryMessages.GiftNoteTooLong(InventoryMessages.MaxGiftNoteLength));
        }

        if (!Enum.IsDefined(wrap))
        {
            return InventoryResult.Fail(InventoryErrorCode.InvalidParameter, InventoryMessages.InvalidParameter);
        }

        int capacity = Personal.CapacitySlots;
        var selected = new bool[capacity];
        var contents = new List<ItemStack>(slotIndices.Count);
        double contentsWeight = 0;
        for (int i = 0; i < slotIndices.Count; i++)
        {
            int slotIndex = slotIndices[i];
            if ((uint)slotIndex >= (uint)capacity)
            {
                return InventoryResult.Fail(InventoryErrorCode.SlotOutOfRange, InventoryMessages.SlotOutOfRange);
            }

            if (selected[slotIndex])
            {
                return InventoryResult.Fail(InventoryErrorCode.InvalidParameter, "Один и тот же слот выбран несколько раз.");
            }

            selected[slotIndex] = true;
            ItemStack? stack = Personal.Container.GetSlot(slotIndex);
            if (stack is null)
            {
                return InventoryResult.Fail(InventoryErrorCode.EmptySlot, InventoryMessages.EmptySlot);
            }

            if (!ItemDefs.TryGet(stack.ItemId, out ItemDef? def) || def is null)
            {
                return InventoryResult.Fail(InventoryErrorCode.UnknownItem, InventoryMessages.UnknownItem(stack.ItemId));
            }

            if (def.IsQuestItem)
            {
                return InventoryResult.Fail(InventoryErrorCode.QuestItemRestricted, InventoryMessages.QuestItemRestricted);
            }

            if (!def.Giftable || def.Kind == InventoryItemKind.GiftBox)
            {
                return InventoryResult.Fail(InventoryErrorCode.NotGiftable, InventoryMessages.NotGiftable(def.Name));
            }

            contents.Add(stack);
            contentsWeight += stack.TotalWeightKg;
        }

        if (emptyBoxSlot >= 0)
        {
            if ((uint)emptyBoxSlot >= (uint)capacity)
            {
                return InventoryResult.Fail(InventoryErrorCode.SlotOutOfRange, InventoryMessages.SlotOutOfRange);
            }

            if (selected[emptyBoxSlot])
            {
                return InventoryResult.Fail(InventoryErrorCode.InvalidParameter, "Пустая коробка не может быть содержимым подарка.");
            }

            ItemStack? boxStack = Personal.Container.GetSlot(emptyBoxSlot);
            if (boxStack is null)
            {
                return InventoryResult.Fail(InventoryErrorCode.EmptySlot, InventoryMessages.EmptySlot);
            }

            if (boxStack.ItemId != ItemDefs.GiftBoxId || boxStack.GiftId != 0 || boxStack.Count != 1)
            {
                return InventoryResult.Fail(InventoryErrorCode.NotGiftBox, "Для упаковки нужна пустая подарочная коробка.");
            }
        }

        ItemStack?[] snapshot = Personal.Container.CloneSlots();
        int[] quickSnapshot = CopyQuickSlots();
        int activeSlotSnapshot = Personal.ActiveToolSlot;
        ToolMode activeModeSnapshot = Personal.ActiveToolMode;

        for (int i = 0; i < contents.Count; i++)
        {
            int slotIndex = slotIndices[i];
            Personal.Container.LoadSlot(slotIndex, null);
        }

        if (emptyBoxSlot >= 0)
        {
            Personal.Container.LoadSlot(emptyBoxSlot, null);
        }

        int previousNextGift = Gifts.NextGiftId;
        GiftBoxData gift = Gifts.Allocate(wrap, normalizedNote, contents);
        InventoryResult addResult = Personal.Container.TryAdd(
            ItemDefs.GiftBoxId,
            1,
            100,
            0,
            gift.GiftId,
            contentsWeight);
        if (!addResult.Success)
        {
            Gifts.Remove(gift.GiftId);
            Gifts.SetNextGiftId(previousNextGift);
            Personal.Container.RestoreSlots(snapshot);
            Personal.RestoreQuickState(quickSnapshot, activeSlotSnapshot, activeModeSnapshot);
            return InventoryResult.Fail(InventoryErrorCode.GiftTooLarge, InventoryMessages.GiftTooLargeForWrap);
        }

        Personal.RefreshQuickSlots();
        return InventoryResult.Ok(ItemDefs.GiftBoxId, 1, gift.GiftId);
    }

    /// <summary>Распаковывает подарочную коробку: возвращает содержимое, коробка удаляется.</summary>
    /// <param name="slotIndex">Индекс слота с коробкой в личном инвентаре.</param>
    public InventoryResult UnwrapGift(int slotIndex)
    {
        if ((uint)slotIndex >= (uint)Personal.CapacitySlots)
        {
            return InventoryResult.Fail(InventoryErrorCode.SlotOutOfRange, InventoryMessages.SlotOutOfRange);
        }

        ItemStack? stack = Personal.Container.GetSlot(slotIndex);
        if (stack is null)
        {
            return InventoryResult.Fail(InventoryErrorCode.EmptySlot, InventoryMessages.EmptySlot);
        }

        if (!ItemDefs.TryGet(stack.ItemId, out ItemDef? def) || def is null || def.Kind != InventoryItemKind.GiftBox)
        {
            return InventoryResult.Fail(InventoryErrorCode.NotGiftBox, InventoryMessages.NotGiftBox);
        }

        if (stack.GiftId == 0)
        {
            return InventoryResult.Fail(InventoryErrorCode.GiftEmpty, InventoryMessages.GiftBoxIsEmpty);
        }

        if (!Gifts.TryGet(stack.GiftId, out GiftBoxData? gift) || gift is null)
        {
            return InventoryResult.Fail(InventoryErrorCode.GiftContentsMissing, InventoryMessages.GiftContentsMissing);
        }

        ItemStack?[] snapshot = Personal.Container.CloneSlots();
        int[] quickSnapshot = CopyQuickSlots();
        int activeSlotSnapshot = Personal.ActiveToolSlot;
        ToolMode activeModeSnapshot = Personal.ActiveToolMode;

        Personal.Container.LoadSlot(slotIndex, null);

        for (int i = 0; i < gift.Contents.Count; i++)
        {
            ItemStack content = gift.Contents[i];
            InventoryResult addResult = Personal.Container.TryAdd(
                content.ItemId,
                content.Count,
                content.DurabilityPercent,
                content.Energy,
                content.GiftId,
                content.ExtraWeightKg);
            if (!addResult.Success)
            {
                Personal.Container.RestoreSlots(snapshot);
                Personal.RestoreQuickState(quickSnapshot, activeSlotSnapshot, activeModeSnapshot);
                return InventoryResult.Fail(InventoryErrorCode.GiftTooLarge, InventoryMessages.GiftTooLargeToUnwrap);
            }
        }

        Gifts.Remove(stack.GiftId);
        Personal.RefreshQuickSlots();
        return InventoryResult.Ok(ItemDefs.GiftBoxId, 1, stack.GiftId);
    }

    /// <summary>
    /// Дарит подарочную коробку другому игроку: проверяет место у получателя, при нехватке
    /// возвращает отказ с текстом «У вас чот слишком крупный подарок, почистите инвентарь»,
    /// коробка остаётся у отправителя.
    /// </summary>
    /// <param name="senderSlotIndex">Индекс слота с коробкой у отправителя.</param>
    /// <param name="recipient">Инвентарь получателя.</param>
    public InventoryResult GiveGift(int senderSlotIndex, InventorySystem recipient)
    {
        ArgumentNullException.ThrowIfNull(recipient);

        if (ReferenceEquals(this, recipient))
        {
            return InventoryResult.Fail(InventoryErrorCode.CannotGiftToSelf, InventoryMessages.CannotGiftToSelf);
        }

        if ((uint)senderSlotIndex >= (uint)Personal.CapacitySlots)
        {
            return InventoryResult.Fail(InventoryErrorCode.SlotOutOfRange, InventoryMessages.SlotOutOfRange);
        }

        ItemStack? stack = Personal.Container.GetSlot(senderSlotIndex);
        if (stack is null)
        {
            return InventoryResult.Fail(InventoryErrorCode.EmptySlot, InventoryMessages.EmptySlot);
        }

        if (!ItemDefs.TryGet(stack.ItemId, out ItemDef? def) || def is null || def.Kind != InventoryItemKind.GiftBox)
        {
            return InventoryResult.Fail(InventoryErrorCode.NotGiftBox, InventoryMessages.NotGiftBox);
        }

        if (stack.GiftId == 0)
        {
            return InventoryResult.Fail(InventoryErrorCode.GiftEmpty, InventoryMessages.GiftBoxIsEmpty);
        }

        if (!Gifts.TryGet(stack.GiftId, out GiftBoxData? gift) || gift is null)
        {
            return InventoryResult.Fail(InventoryErrorCode.GiftContentsMissing, InventoryMessages.GiftContentsMissing);
        }

        ItemStack?[] senderSnapshot = Personal.Container.CloneSlots();
        int[] senderQuickSnapshot = CopyQuickSlots();
        int senderActiveSnapshot = Personal.ActiveToolSlot;
        ToolMode senderModeSnapshot = Personal.ActiveToolMode;
        ItemStack?[] recipientSnapshot = recipient.Personal.Container.CloneSlots();

        int previousRecipientNextGift = recipient.Gifts.NextGiftId;
        GiftBoxData transferred = recipient.Gifts.Allocate(gift.Wrap, gift.Note, gift.Contents);
        InventoryResult addResult = recipient.Personal.Container.TryAdd(
            stack.ItemId,
            stack.Count,
            stack.DurabilityPercent,
            stack.Energy,
            transferred.GiftId,
            stack.ExtraWeightKg);
        if (!addResult.Success)
        {
            recipient.Gifts.Remove(transferred.GiftId);
            recipient.Gifts.SetNextGiftId(previousRecipientNextGift);
            recipient.Personal.Container.RestoreSlots(recipientSnapshot);
            return InventoryResult.Fail(InventoryErrorCode.RecipientInventoryFull, InventoryMessages.GiftRecipientInventoryFull);
        }

        InventoryResult removeResult = Personal.Container.Remove(senderSlotIndex, 1);
        if (!removeResult.Success)
        {
            recipient.Gifts.Remove(transferred.GiftId);
            recipient.Gifts.SetNextGiftId(previousRecipientNextGift);
            recipient.Personal.Container.RestoreSlots(recipientSnapshot);
            Personal.Container.RestoreSlots(senderSnapshot);
            Personal.RestoreQuickState(senderQuickSnapshot, senderActiveSnapshot, senderModeSnapshot);
            return removeResult;
        }

        Gifts.Remove(stack.GiftId);
        Personal.RefreshQuickSlots();
        recipient.Personal.RefreshQuickSlots();
        return InventoryResult.Ok(ItemDefs.GiftBoxId, 1, transferred.GiftId);
    }

    /// <summary>Использует расходник/еду из личного инвентаря.</summary>
    /// <param name="slotIndex">Индекс слота.</param>
    public InventoryResult UseSlot(int slotIndex) => Personal.UseSlot(slotIndex, Survival);

    /// <summary>Выполняет детерминированный крафт по рецепту.</summary>
    /// <param name="recipeId">Идентификатор рецепта.</param>
    /// <param name="count">Количество повторов (по умолчанию 1).</param>
    public InventoryResult Craft(string recipeId, int count = 1) => CraftingRules.TryCraft(this, recipeId, count);

    /// <summary>Выполняет тик выживания для текущего скафандра и личного инвентаря.</summary>
    /// <param name="profile">Профиль среды (локальный, с учётом точки участка).</param>
    /// <param name="dt">Шаг времени, секунды.</param>
    /// <param name="seed">Сид эвакуации.</param>
    /// <param name="hazard">Локальная опасность поверхности или <see langword="null"/>.</param>
    /// <param name="chemistry">Химико-радиационная обстановка из ядра или <see langword="null"/>.</param>
    public SurvivalTickResult TickSurvival(
        EnvironmentProfile profile,
        double dt,
        ulong seed,
        SurfaceHazardState? hazard = null,
        SurvivalChemistryState? chemistry = null)
        => SurvivalSystem.Tick(Survival, Personal, profile, dt, seed, hazard, chemistry);

    private int[] CopyQuickSlots()
    {
        var copy = new int[PlayerInventory.QuickSlotCount];
        for (int i = 0; i < copy.Length; i++)
        {
            copy[i] = Personal.QuickSlots[i];
        }

        return copy;
    }
}
