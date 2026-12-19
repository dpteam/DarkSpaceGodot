using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Inventory;

/// <summary>
/// Личный инвентарь игрока: контейнер слотов/веса, быстрые слоты 1–4, активный мультитул и его режим.
/// </summary>
public sealed class PlayerInventory
{
    /// <summary>Количество быстрых слотов (клавиши 1–4).</summary>
    public const int QuickSlotCount = 4;

    /// <summary>Базовая вместимость личного инвентаря в слотах.</summary>
    public const int DefaultCapacitySlots = 12;

    /// <summary>Базовый лимит веса личного инвентаря, кг.</summary>
    public const double DefaultMaxWeightKg = 25.0;

    private readonly ItemContainer _container;
    private readonly int[] _quickSlots = { -1, -1, -1, -1 };
    private int _activeToolSlot = -1;
    private ToolMode _activeToolMode = ToolMode.None;

    /// <summary>Создаёт личный инвентарь с заданными вместимостью и лимитом веса.</summary>
    /// <param name="capacitySlots">Количество слотов (по умолчанию 12).</param>
    /// <param name="maxWeightKg">Максимальный вес, кг (по умолчанию 25).</param>
    public PlayerInventory(int capacitySlots = DefaultCapacitySlots, double maxWeightKg = DefaultMaxWeightKg)
    {
        _container = new ItemContainer(StorageKind.Personal, capacitySlots, maxWeightKg);
    }

    /// <summary>Базовый контейнер личного инвентаря.</summary>
    public ItemContainer Container => _container;

    /// <summary>Количество слотов.</summary>
    public int CapacitySlots => _container.CapacitySlots;

    /// <summary>Лимит веса, кг.</summary>
    public double MaxWeightKg => _container.MaxWeightKg;

    /// <summary>Текущий вес, кг.</summary>
    public double WeightKg => _container.WeightKg;

    /// <summary>Слоты фиксированной длины (пустой — <see langword="null"/>).</summary>
    public IReadOnlyList<ItemStack?> Slots => _container.Slots;

    /// <summary>Количество занятых слотов.</summary>
    public int UsedSlots => _container.UsedSlots;

    /// <summary>Индексы слотов, привязанных к быстрым слотам 1–4 (−1 — пусто).</summary>
    public IReadOnlyList<int> QuickSlots => _quickSlots;

    /// <summary>Индекс слота активного мультитула или −1.</summary>
    public int ActiveToolSlot => _activeToolSlot;

    /// <summary>Текущий режим активного мультитула.</summary>
    public ToolMode ActiveToolMode => _activeToolMode;

    /// <summary>Атомарно добавляет предметы в личный инвентарь.</summary>
    /// <param name="itemId">Идентификатор предмета.</param>
    /// <param name="count">Количество.</param>
    /// <param name="durabilityPercent">Износ 0..100; −1 — по умолчанию.</param>
    /// <param name="energy">Энергия инструмента; −1 — максимум.</param>
    /// <param name="giftId">Идентификатор подарка (для обычных предметов 0).</param>
    /// <param name="extraWeightKg">Дополнительный вес подарочной коробки.</param>
    public InventoryResult Add(
        int itemId,
        int count,
        int durabilityPercent = -1,
        int energy = -1,
        int giftId = 0,
        double extraWeightKg = 0)
        => _container.TryAdd(itemId, count, durabilityPercent, energy, giftId, extraWeightKg);

    /// <summary>Удаляет указанное количество из слота (без проверки квестового статуса).</summary>
    /// <param name="slotIndex">Индекс слота.</param>
    /// <param name="count">Количество.</param>
    public InventoryResult Remove(int slotIndex, int count)
    {
        InventoryResult result = _container.Remove(slotIndex, count);
        if (result.Success)
        {
            RefreshQuickSlots();
        }

        return result;
    }

    /// <summary>Перемещает/объединяет/меняет стаки между слотами личного инвентаря.</summary>
    /// <param name="fromSlot">Исходный слот.</param>
    /// <param name="toSlot">Целевой слот.</param>
    /// <param name="count">Количество.</param>
    public InventoryResult MoveSlot(int fromSlot, int toSlot, int count)
    {
        if ((uint)fromSlot >= (uint)_container.CapacitySlots || (uint)toSlot >= (uint)_container.CapacitySlots)
        {
            return InventoryResult.Fail(InventoryErrorCode.SlotOutOfRange, InventoryMessages.SlotOutOfRange);
        }

        ItemStack? sourceBefore = _container.GetSlot(fromSlot);
        ItemStack? targetBefore = _container.GetSlot(toSlot);
        InventoryResult result = _container.MoveWithin(fromSlot, toSlot, count);
        if (!result.Success)
        {
            return result;
        }

        bool swap = sourceBefore is not null
            && targetBefore is not null
            && !targetBefore.HasSameStackIdentity(sourceBefore)
            && count == sourceBefore.Count;
        bool movedWhole = sourceBefore is not null && count == sourceBefore.Count && targetBefore is null;

        if (swap)
        {
            for (int i = 0; i < _quickSlots.Length; i++)
            {
                if (_quickSlots[i] == fromSlot)
                {
                    _quickSlots[i] = toSlot;
                }
                else if (_quickSlots[i] == toSlot)
                {
                    _quickSlots[i] = fromSlot;
                }
            }

            if (_activeToolSlot == fromSlot)
            {
                _activeToolSlot = toSlot;
            }
            else if (_activeToolSlot == toSlot)
            {
                _activeToolSlot = fromSlot;
            }
        }
        else if (movedWhole || (_container.GetSlot(fromSlot) is null && _container.GetSlot(toSlot) is not null))
        {
            for (int i = 0; i < _quickSlots.Length; i++)
            {
                if (_quickSlots[i] == fromSlot)
                {
                    _quickSlots[i] = toSlot;
                }
            }

            if (_activeToolSlot == fromSlot)
            {
                _activeToolSlot = toSlot;
            }
        }

        RefreshQuickSlots();
        return result;
    }

    /// <summary>Разделяет стак в слоте, отделяя часть в первый свободный слот.</summary>
    /// <param name="slotIndex">Индекс слота.</param>
    /// <param name="count">Сколько единиц отделить.</param>
    public InventoryResult SplitStack(int slotIndex, int count)
    {
        InventoryResult result = _container.Split(slotIndex, count);
        if (result.Success)
        {
            RefreshQuickSlots();
        }

        return result;
    }

    /// <summary>Выбрасывает предметы из слота; квестовые предметы выбрасывать нельзя.</summary>
    /// <param name="slotIndex">Индекс слота.</param>
    /// <param name="count">Количество.</param>
    public InventoryResult DropSlot(int slotIndex, int count)
    {
        if ((uint)slotIndex >= (uint)_container.CapacitySlots)
        {
            return InventoryResult.Fail(InventoryErrorCode.SlotOutOfRange, InventoryMessages.SlotOutOfRange);
        }

        ItemStack? stack = _container.GetSlot(slotIndex);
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

        InventoryResult result = _container.Remove(slotIndex, count);
        if (result.Success)
        {
            RefreshQuickSlots();
        }

        return result;
    }

    /// <summary>Атомарно применяет эффект расходника/еды из слота и списывает 1 единицу.</summary>
    /// <param name="slotIndex">Индекс слота.</param>
    /// <param name="survival">Состояние выживания, к которому применяется эффект.</param>
    public InventoryResult UseSlot(int slotIndex, SurvivalState survival)
    {
        ArgumentNullException.ThrowIfNull(survival);

        if ((uint)slotIndex >= (uint)_container.CapacitySlots)
        {
            return InventoryResult.Fail(InventoryErrorCode.SlotOutOfRange, InventoryMessages.SlotOutOfRange);
        }

        ItemStack? stack = _container.GetSlot(slotIndex);
        if (stack is null)
        {
            return InventoryResult.Fail(InventoryErrorCode.EmptySlot, InventoryMessages.EmptySlot);
        }

        if (!ItemDefs.TryGet(stack.ItemId, out ItemDef? def) || def is null)
        {
            return InventoryResult.Fail(InventoryErrorCode.UnknownItem, InventoryMessages.UnknownItem(stack.ItemId));
        }

        ConsumableEffect? effect = def.Consumable;
        if (effect is null || effect.Kind == ConsumableEffectKind.None || effect.Amount <= 0)
        {
            return InventoryResult.Fail(InventoryErrorCode.ItemNotUsable, InventoryMessages.ItemNotUsable);
        }

        switch (effect.Kind)
        {
            case ConsumableEffectKind.Heal:
                if (survival.Health >= SurvivalState.MaxHealthValue)
                {
                    return InventoryResult.Fail(InventoryErrorCode.AlreadyAtMaximum, InventoryMessages.AlreadyAtMaximum);
                }

                survival.Health = Math.Min(SurvivalState.MaxHealthValue, survival.Health + effect.Amount);
                break;

            case ConsumableEffectKind.Oxygen:
                if (survival.OxygenSeconds >= survival.MaxOxygenSeconds - 1e-9)
                {
                    return InventoryResult.Fail(InventoryErrorCode.AlreadyAtMaximum, InventoryMessages.AlreadyAtMaximum);
                }

                survival.OxygenSeconds = Math.Min(survival.MaxOxygenSeconds, survival.OxygenSeconds + effect.Amount);
                break;

            case ConsumableEffectKind.Energy:
                if (survival.SuitEnergy >= survival.MaxSuitEnergy - 1e-9)
                {
                    return InventoryResult.Fail(InventoryErrorCode.AlreadyAtMaximum, InventoryMessages.AlreadyAtMaximum);
                }

                survival.SuitEnergy = Math.Min(survival.MaxSuitEnergy, survival.SuitEnergy + effect.Amount);
                break;

            case ConsumableEffectKind.AntiRadiation:
                if (survival.RadiationDose <= 0 && survival.ContaminationBq <= 0)
                {
                    return InventoryResult.Fail(InventoryErrorCode.AlreadyAtMaximum, InventoryMessages.AlreadyAtMaximum);
                }

                // Антирад выводит дозу и снимает 90 % заражённости (дезактивация из ядра радиации).
                survival.RadiationDose = Math.Max(0, survival.RadiationDose - effect.Amount);
                survival.ContaminationBq *= 0.1;
                break;

            default:
                return InventoryResult.Fail(InventoryErrorCode.ItemNotUsable, InventoryMessages.ItemNotUsable);
        }

        InventoryResult removeResult = _container.Remove(slotIndex, 1);
        if (!removeResult.Success)
        {
            // Не должно случаться после проверок выше, но откат состояния обязателен.
            return removeResult;
        }

        RefreshQuickSlots();
        return InventoryResult.Ok(stack.ItemId, 1);
    }

    /// <summary>Использует расходник из быстрого слота.</summary>
    /// <param name="quickSlot">Индекс быстрого слота 0..3.</param>
    /// <param name="survival">Состояние выживания.</param>
    public InventoryResult UseQuickSlot(int quickSlot, SurvivalState survival)
    {
        if ((uint)quickSlot >= (uint)QuickSlotCount)
        {
            return InventoryResult.Fail(InventoryErrorCode.QuickSlotOutOfRange, InventoryMessages.QuickSlotOutOfRange);
        }

        int slotIndex = _quickSlots[quickSlot];
        if (slotIndex < 0)
        {
            return InventoryResult.Fail(InventoryErrorCode.EmptySlot, "Быстрый слот пуст.");
        }

        return UseSlot(slotIndex, survival);
    }

    /// <summary>Выбирает мультитул без переназначения быстрых слотов.</summary>
    public InventoryResult EquipTool(int slotIndex)
    {
        if (!IsMultitoolSlot(slotIndex))
        {
            return InventoryResult.Fail(InventoryErrorCode.NoToolEquipped, InventoryMessages.NoToolEquipped);
        }

        ItemDef tool = ItemDefs.GetById(_container.GetSlot(slotIndex)!.ItemId);
        _activeToolSlot = slotIndex;
        _activeToolMode = DefaultToolMode(tool);
        return InventoryResult.Ok(tool.Id, 1);
    }

    /// <summary>Привязывает слот инвентаря к быстрому слоту 1–4.</summary>
    /// <param name="slotIndex">Индекс слота инвентаря.</param>
    /// <param name="quickSlot">Индекс быстрого слота 0..3.</param>
    public InventoryResult EquipQuickSlot(int slotIndex, int quickSlot)
    {
        if ((uint)quickSlot >= (uint)QuickSlotCount)
        {
            return InventoryResult.Fail(InventoryErrorCode.QuickSlotOutOfRange, InventoryMessages.QuickSlotOutOfRange);
        }

        if ((uint)slotIndex >= (uint)_container.CapacitySlots)
        {
            return InventoryResult.Fail(InventoryErrorCode.SlotOutOfRange, InventoryMessages.SlotOutOfRange);
        }

        ItemStack? stack = _container.GetSlot(slotIndex);
        if (stack is null)
        {
            return InventoryResult.Fail(InventoryErrorCode.EmptySlot, InventoryMessages.EmptySlot);
        }

        if (!ItemDefs.TryGet(stack.ItemId, out ItemDef? def) || def is null)
        {
            return InventoryResult.Fail(InventoryErrorCode.UnknownItem, InventoryMessages.UnknownItem(stack.ItemId));
        }

        if (!IsQuickEquippable(def.Kind))
        {
            return InventoryResult.Fail(InventoryErrorCode.ItemNotEquippable, InventoryMessages.ItemNotEquippable);
        }

        _quickSlots[quickSlot] = slotIndex;
        if (def.IsMultitool)
        {
            return EquipTool(slotIndex);
        }

        return InventoryResult.Ok(stack.ItemId, 1);
    }

    /// <summary>Очищает быстрый слот; если в нём был активный мультитул — снимает его.</summary>
    /// <param name="quickSlot">Индекс быстрого слота 0..3.</param>
    public InventoryResult ClearQuickSlot(int quickSlot)
    {
        if ((uint)quickSlot >= (uint)QuickSlotCount)
        {
            return InventoryResult.Fail(InventoryErrorCode.QuickSlotOutOfRange, InventoryMessages.QuickSlotOutOfRange);
        }

        int slotIndex = _quickSlots[quickSlot];
        _quickSlots[quickSlot] = -1;
        if (slotIndex >= 0 && slotIndex == _activeToolSlot)
        {
            _activeToolSlot = -1;
            _activeToolMode = ToolMode.None;
        }

        return InventoryResult.Ok();
    }

    /// <summary>Переключает режим активного мультитула с проверкой тира.</summary>
    /// <param name="mode">Желаемый режим.</param>
    public InventoryResult SelectToolMode(ToolMode mode)
    {
        if (!TryGetActiveTool(out ItemDef? def))
        {
            return InventoryResult.Fail(InventoryErrorCode.NoToolEquipped, InventoryMessages.NoToolEquipped);
        }

        if (mode == ToolMode.None || !def.SupportsToolMode(mode))
        {
            return InventoryResult.Fail(InventoryErrorCode.ToolModeUnavailable, InventoryMessages.ToolModeUnavailable(mode));
        }

        _activeToolMode = mode;
        return InventoryResult.Ok(def.Id, 1);
    }

    /// <summary>Проверяет инварианты быстрых слотов и активного инструмента после изменений.</summary>
    public void RefreshQuickSlots()
    {
        for (int i = 0; i < _quickSlots.Length; i++)
        {
            int slotIndex = _quickSlots[i];
            if (!IsQuickEquippableSlot(slotIndex))
            {
                _quickSlots[i] = -1;
            }
        }

        if (!IsMultitoolSlot(_activeToolSlot))
        {
            _activeToolSlot = -1;
            _activeToolMode = ToolMode.None;
            return;
        }

        ItemDef def = ItemDefs.GetById(_container.GetSlot(_activeToolSlot)!.ItemId);
        if (_activeToolMode == ToolMode.None || !def.SupportsToolMode(_activeToolMode))
        {
            _activeToolMode = DefaultToolMode(def);
        }
    }

    internal void RestoreQuickState(int[]? quickSlots, int activeToolSlot, ToolMode activeToolMode)
    {
        for (int i = 0; i < _quickSlots.Length; i++)
        {
            _quickSlots[i] = quickSlots is not null
                && i < quickSlots.Length
                && IsQuickEquippableSlot(quickSlots[i])
                    ? quickSlots[i]
                    : -1;
        }

        _activeToolSlot = IsMultitoolSlot(activeToolSlot) ? activeToolSlot : -1;
        if (_activeToolSlot < 0)
        {
            _activeToolMode = ToolMode.None;
        }
        else
        {
            ItemDef def = ItemDefs.GetById(_container.GetSlot(_activeToolSlot)!.ItemId);
            _activeToolMode = activeToolMode != ToolMode.None && def.SupportsToolMode(activeToolMode)
                ? activeToolMode
                : DefaultToolMode(def);
        }

        RefreshQuickSlots();
    }

    private bool TryGetActiveTool(out ItemDef def)
    {
        if ((uint)_activeToolSlot < (uint)_container.CapacitySlots
            && _container.GetSlot(_activeToolSlot) is { } stack
            && ItemDefs.TryGet(stack.ItemId, out ItemDef? found)
            && found is not null
            && found.IsMultitool)
        {
            def = found;
            return true;
        }

        def = null!;
        return false;
    }

    private bool IsQuickEquippableSlot(int slotIndex)
    {
        if ((uint)slotIndex >= (uint)_container.CapacitySlots || _container.GetSlot(slotIndex) is not { } stack)
        {
            return false;
        }

        return ItemDefs.TryGet(stack.ItemId, out ItemDef? def)
            && def is not null
            && IsQuickEquippable(def.Kind);
    }

    private bool IsMultitoolSlot(int slotIndex)
    {
        if ((uint)slotIndex >= (uint)_container.CapacitySlots || _container.GetSlot(slotIndex) is not { } stack)
        {
            return false;
        }

        return ItemDefs.TryGet(stack.ItemId, out ItemDef? def) && def is not null && def.IsMultitool;
    }

    private static bool IsQuickEquippable(InventoryItemKind kind)
        => kind is InventoryItemKind.Weapon or InventoryItemKind.Multitool or InventoryItemKind.Consumable;

    private static ToolMode DefaultToolMode(ItemDef def)
    {
        for (int i = 0; i < def.ToolModes.Count; i++)
        {
            if (def.ToolModes[i] != ToolMode.None)
            {
                return def.ToolModes[i];
            }
        }

        return ToolMode.None;
    }
}
