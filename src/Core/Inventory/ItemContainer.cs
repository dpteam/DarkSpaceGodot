using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace DarkSpace.Core.Inventory;

/// <summary>
/// Контейнер предметов: слоты, стаки, лимит веса. Используется для личного инвентаря,
/// трюма корабля и трюма ровера.
/// </summary>
/// <remarks>
/// Все операции атомарны: при отказе состояние контейнера не меняется, а результат содержит
/// код причины и русский текст. Контейнер не зависит от UI, сети и <c>System.Random</c>.
/// </remarks>
public sealed class ItemContainer
{
    private const double WeightEpsilon = 1e-9;
    private readonly ItemStack?[] _slots;

    /// <summary>Создаёт контейнер с заданной вместимостью.</summary>
    /// <param name="kind">Тип контейнера.</param>
    /// <param name="capacitySlots">Количество слотов (больше 0).</param>
    /// <param name="maxWeightKg">Максимальный вес в кг (конечное положительное число).</param>
    /// <exception cref="ArgumentOutOfRangeException">Если параметры вне допустимых границ.</exception>
    public ItemContainer(StorageKind kind, int capacitySlots, double maxWeightKg)
    {
        if (capacitySlots <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(capacitySlots), capacitySlots, "Нужно хотя бы один слот.");
        }

        if (!double.IsFinite(maxWeightKg) || maxWeightKg <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxWeightKg), maxWeightKg, "Лимит веса должен быть положительным.");
        }

        Kind = kind;
        CapacitySlots = capacitySlots;
        MaxWeightKg = maxWeightKg;
        _slots = new ItemStack?[capacitySlots];
    }

    /// <summary>Тип контейнера.</summary>
    public StorageKind Kind { get; }

    /// <summary>Количество слотов.</summary>
    public int CapacitySlots { get; }

    /// <summary>Максимальный вес, кг.</summary>
    public double MaxWeightKg { get; }

    /// <summary>Слоты фиксированной длины; пустой слот — <see langword="null"/>.</summary>
    public IReadOnlyList<ItemStack?> Slots => _slots;

    /// <summary>Текущий суммарный вес, кг.</summary>
    public double WeightKg
    {
        get
        {
            double total = 0;
            for (int i = 0; i < _slots.Length; i++)
            {
                ItemStack? stack = _slots[i];
                if (stack is not null)
                {
                    total += stack.TotalWeightKg;
                }
            }

            return total;
        }
    }

    /// <summary>Количество занятых слотов.</summary>
    public int UsedSlots
    {
        get
        {
            int used = 0;
            for (int i = 0; i < _slots.Length; i++)
            {
                if (_slots[i] is not null)
                {
                    used++;
                }
            }

            return used;
        }
    }

    /// <summary>Пуст ли контейнер.</summary>
    public bool IsEmpty => UsedSlots == 0;

    /// <summary>Возвращает стак в слоте или <see langword="null"/>.</summary>
    /// <param name="slotIndex">Индекс слота.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если индекс вне диапазона.</exception>
    public ItemStack? GetSlot(int slotIndex)
    {
        if ((uint)slotIndex >= (uint)_slots.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(slotIndex), slotIndex, "Слот вне диапазона.");
        }

        return _slots[slotIndex];
    }

    /// <summary>Пытается получить стак из слота без исключения для невалидного индекса.</summary>
    /// <param name="slotIndex">Индекс слота.</param>
    /// <param name="stack">Стак или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если индекс валиден и слот занят.</returns>
    public bool TryGetSlot(int slotIndex, [NotNullWhen(true)] out ItemStack? stack)
    {
        if ((uint)slotIndex < (uint)_slots.Length && _slots[slotIndex] is { } found)
        {
            stack = found;
            return true;
        }

        stack = null;
        return false;
    }

    /// <summary>Суммарное количество предметов с указанным id.</summary>
    /// <param name="itemId">Идентификатор предмета.</param>
    public int CountOf(int itemId)
    {
        int total = 0;
        for (int i = 0; i < _slots.Length; i++)
        {
            ItemStack? stack = _slots[i];
            if (stack is not null && stack.ItemId == itemId)
            {
                total += stack.Count;
            }
        }

        return total;
    }

    /// <summary>Есть ли в контейнере хотя бы один предмет с указанным id.</summary>
    /// <param name="itemId">Идентификатор предмета.</param>
    public bool HasItem(int itemId) => CountOf(itemId) > 0;

    /// <summary>Возвращает индекс первого слота с предметом или −1.</summary>
    /// <param name="itemId">Идентификатор предмета.</param>
    public int FindSlot(int itemId)
    {
        for (int i = 0; i < _slots.Length; i++)
        {
            if (_slots[i] is { } stack && stack.ItemId == itemId)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>Возвращает индекс первого пустого слота или −1.</summary>
    public int FindEmptySlot()
    {
        for (int i = 0; i < _slots.Length; i++)
        {
            if (_slots[i] is null)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>
    /// Атомарно добавляет предметы: сначала добирает существующие стаки, затем занимает свободные слоты.
    /// </summary>
    /// <param name="itemId">Идентификатор предмета.</param>
    /// <param name="count">Количество (больше 0).</param>
    /// <param name="durabilityPercent">Износ 0..100; −1 — значение по умолчанию 100.</param>
    /// <param name="energy">Энергия инструмента; −1 — максимум предмета.</param>
    /// <param name="giftId">Идентификатор подарочной коробки (для обычных предметов 0).</param>
    /// <param name="extraWeightKg">Дополнительный вес для подарочной коробки (содержимое), кг.</param>
    public InventoryResult TryAdd(
        int itemId,
        int count,
        int durabilityPercent = -1,
        int energy = -1,
        int giftId = 0,
        double extraWeightKg = 0)
    {
        if (!ItemDefs.TryGet(itemId, out ItemDef? def) || def is null)
        {
            return InventoryResult.Fail(InventoryErrorCode.UnknownItem, InventoryMessages.UnknownItem(itemId));
        }

        if (count <= 0)
        {
            return InventoryResult.Fail(InventoryErrorCode.InvalidCount, InventoryMessages.InvalidCount);
        }

        if (!double.IsFinite(extraWeightKg) || extraWeightKg < 0)
        {
            return InventoryResult.Fail(InventoryErrorCode.InvalidParameter, InventoryMessages.InvalidExtraWeight);
        }

        if (def.Kind == InventoryItemKind.GiftBox && count != 1)
        {
            return InventoryResult.Fail(InventoryErrorCode.StackLimitExceeded, InventoryMessages.StackLimitExceeded);
        }

        if (extraWeightKg > 0 && count != 1)
        {
            return InventoryResult.Fail(InventoryErrorCode.InvalidParameter, InventoryMessages.InvalidParameter);
        }

        int durability = durabilityPercent < 0 ? 100 : Math.Clamp(durabilityPercent, 0, 100);
        int energyValue = energy < 0 ? def.MaxEnergy : Math.Clamp(energy, 0, def.MaxEnergy);
        if (def.MaxEnergy == 0)
        {
            energyValue = 0;
        }

        int stackMax = Math.Max(1, def.StackMax);

        // Проверка веса до расчёта слотов, чтобы не делать частичных изменений.
        double addedWeight = (count * def.WeightKg) + extraWeightKg;
        if (WeightKg + addedWeight > MaxWeightKg + WeightEpsilon)
        {
            return InventoryResult.Fail(InventoryErrorCode.TooHeavy, InventoryMessages.TooHeavy(Kind));
        }

        int remaining = count;
        int freeSlots = 0;
        for (int i = 0; i < _slots.Length; i++)
        {
            ItemStack? stack = _slots[i];
            if (stack is null)
            {
                freeSlots++;
                continue;
            }

            if (remaining > 0
                && extraWeightKg == 0
                && stack.ExtraWeightKg == 0
                && CanMerge(stack, itemId, durability, energyValue, giftId))
            {
                int room = stackMax - stack.Count;
                if (room > 0)
                {
                    remaining -= Math.Min(remaining, room);
                }
            }
        }

        if (remaining > 0)
        {
            int neededSlots = (remaining + stackMax - 1) / stackMax;
            if (freeSlots < neededSlots)
            {
                return InventoryResult.Fail(InventoryErrorCode.NoFreeSlot, InventoryMessages.NoFreeSlot(Kind));
            }
        }

        // Применение изменений: проверки уже пройдены, отказов быть не должно.
        if (extraWeightKg == 0)
        {
            int toMerge = count;
            for (int i = 0; i < _slots.Length && toMerge > 0; i++)
            {
                ItemStack? stack = _slots[i];
                if (stack is null
                    || stack.ExtraWeightKg != 0
                    || !CanMerge(stack, itemId, durability, energyValue, giftId))
                {
                    continue;
                }

                int room = stackMax - stack.Count;
                if (room <= 0)
                {
                    continue;
                }

                int moved = Math.Min(room, toMerge);
                _slots[i] = stack with { Count = stack.Count + moved };
                toMerge -= moved;
            }

            int left = toMerge;
            for (int i = 0; i < _slots.Length && left > 0; i++)
            {
                if (_slots[i] is not null)
                {
                    continue;
                }

                int moved = Math.Min(stackMax, left);
                _slots[i] = new ItemStack(itemId, moved, durability, energyValue, giftId, 0);
                left -= moved;
            }
        }
        else
        {
            int empty = FindEmptySlot();
            if (empty < 0)
            {
                return InventoryResult.Fail(InventoryErrorCode.NoFreeSlot, InventoryMessages.NoFreeSlot(Kind));
            }

            _slots[empty] = new ItemStack(itemId, count, durability, energyValue, giftId, extraWeightKg);
        }

        return InventoryResult.Ok(itemId, count, giftId);
    }

    /// <summary>Атомарно удаляет указанное количество из слота.</summary>
    /// <param name="slotIndex">Индекс слота.</param>
    /// <param name="count">Количество (больше 0).</param>
    public InventoryResult Remove(int slotIndex, int count)
    {
        if ((uint)slotIndex >= (uint)_slots.Length)
        {
            return InventoryResult.Fail(InventoryErrorCode.SlotOutOfRange, InventoryMessages.SlotOutOfRange);
        }

        if (count <= 0)
        {
            return InventoryResult.Fail(InventoryErrorCode.InvalidCount, InventoryMessages.InvalidCount);
        }

        ItemStack? stack = _slots[slotIndex];
        if (stack is null)
        {
            return InventoryResult.Fail(InventoryErrorCode.EmptySlot, InventoryMessages.EmptySlot);
        }

        if (count > stack.Count)
        {
            return InventoryResult.Fail(InventoryErrorCode.NotEnoughItems, InventoryMessages.NotEnoughItems);
        }

        if (count == stack.Count)
        {
            _slots[slotIndex] = null;
        }
        else
        {
            _slots[slotIndex] = stack with { Count = stack.Count - count };
        }

        return InventoryResult.Ok(stack.ItemId, count, stack.GiftId);
    }

    /// <summary>Атомарно разделяет стак: отделяет <paramref name="count"/> единиц в первый свободный слот.</summary>
    /// <param name="slotIndex">Индекс исходного слота.</param>
    /// <param name="count">Сколько единиц отделить (меньше текущего количества).</param>
    public InventoryResult Split(int slotIndex, int count)
    {
        if ((uint)slotIndex >= (uint)_slots.Length)
        {
            return InventoryResult.Fail(InventoryErrorCode.SlotOutOfRange, InventoryMessages.SlotOutOfRange);
        }

        ItemStack? stack = _slots[slotIndex];
        if (stack is null)
        {
            return InventoryResult.Fail(InventoryErrorCode.EmptySlot, InventoryMessages.EmptySlot);
        }

        if (count <= 0 || count >= stack.Count)
        {
            return InventoryResult.Fail(InventoryErrorCode.InvalidCount, "Разделить можно только часть стака.");
        }

        int empty = FindEmptySlot();
        if (empty < 0)
        {
            return InventoryResult.Fail(InventoryErrorCode.NoFreeSlot, InventoryMessages.NoFreeSlot(Kind));
        }

        _slots[slotIndex] = stack with { Count = stack.Count - count };
        _slots[empty] = stack with { Count = count };
        return InventoryResult.Ok(stack.ItemId, count, stack.GiftId);
    }

    /// <summary>
    /// Перемещает или объединяет предметы между слотами одного контейнера.
    /// </summary>
    /// <param name="fromSlot">Исходный слот.</param>
    /// <param name="toSlot">Целевой слот.</param>
    /// <param name="count">Количество; для обмена разными предметами требуется полный стак.</param>
    public InventoryResult MoveWithin(int fromSlot, int toSlot, int count)
    {
        if ((uint)fromSlot >= (uint)_slots.Length || (uint)toSlot >= (uint)_slots.Length)
        {
            return InventoryResult.Fail(InventoryErrorCode.SlotOutOfRange, InventoryMessages.SlotOutOfRange);
        }

        if (fromSlot == toSlot)
        {
            return InventoryResult.Fail(InventoryErrorCode.SameSlot, InventoryMessages.SameSlot);
        }

        if (count <= 0)
        {
            return InventoryResult.Fail(InventoryErrorCode.InvalidCount, InventoryMessages.InvalidCount);
        }

        ItemStack? source = _slots[fromSlot];
        if (source is null)
        {
            return InventoryResult.Fail(InventoryErrorCode.EmptySlot, InventoryMessages.EmptySlot);
        }

        if (count > source.Count)
        {
            return InventoryResult.Fail(InventoryErrorCode.NotEnoughItems, InventoryMessages.NotEnoughItems);
        }

        ItemStack? target = _slots[toSlot];
        if (target is null)
        {
            if (count == source.Count)
            {
                _slots[toSlot] = source;
                _slots[fromSlot] = null;
            }
            else
            {
                _slots[toSlot] = source with { Count = count };
                _slots[fromSlot] = source with { Count = source.Count - count };
            }

            return InventoryResult.Ok(source.ItemId, count, source.GiftId);
        }

        if (target.HasSameStackIdentity(source))
        {
            if (!ItemDefs.TryGet(source.ItemId, out ItemDef? def) || def is null)
            {
                return InventoryResult.Fail(InventoryErrorCode.UnknownItem, InventoryMessages.UnknownItem(source.ItemId));
            }

            int room = def.StackMax - target.Count;
            if (room <= 0)
            {
                return InventoryResult.Fail(InventoryErrorCode.StackLimitExceeded, InventoryMessages.StackLimitExceeded);
            }

            int moved = Math.Min(room, count);
            _slots[toSlot] = target with { Count = target.Count + moved };
            int remaining = source.Count - moved;
            _slots[fromSlot] = remaining > 0 ? source with { Count = remaining } : null;
            return InventoryResult.Ok(source.ItemId, moved, source.GiftId);
        }

        if (count != source.Count)
        {
            return InventoryResult.Fail(InventoryErrorCode.IncompatibleStack, InventoryMessages.IncompatibleStack);
        }

        _slots[fromSlot] = target;
        _slots[toSlot] = source;
        return InventoryResult.Ok(source.ItemId, count, source.GiftId);
    }

    /// <summary>Снимок слотов для атомарных транзакций (внутреннее API).</summary>
    internal ItemStack?[] CloneSlots() => (ItemStack?[])_slots.Clone();

    /// <summary>Восстанавливает слоты из снимка той же длины (внутреннее API).</summary>
    internal void RestoreSlots(ItemStack?[] snapshot)
    {
        if (snapshot.Length != _slots.Length)
        {
            throw new ArgumentException("Длина снимка не совпадает с числом слотов.", nameof(snapshot));
        }

        Array.Copy(snapshot, _slots, _slots.Length);
    }

    /// <summary>Записывает слот при загрузке после валидации (внутреннее API).</summary>
    internal void LoadSlot(int slotIndex, ItemStack? stack)
    {
        _slots[slotIndex] = stack;
    }

    private static bool CanMerge(ItemStack stack, int itemId, int durability, int energy, int giftId)
        => stack.ItemId == itemId
            && stack.DurabilityPercent == durability
            && stack.Energy == energy
            && stack.GiftId == giftId;
}
