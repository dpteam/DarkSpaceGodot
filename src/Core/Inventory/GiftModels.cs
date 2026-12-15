using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Inventory;

/// <summary>Содержимое подарочной коробки, хранимое в реестре (вне стака).</summary>
public sealed class GiftBoxData
{
    /// <summary>Создаёт описание подарка.</summary>
    /// <param name="giftId">Уникальный идентификатор подарка.</param>
    /// <param name="wrap">Вид обёртки.</param>
    /// <param name="note">Записка.</param>
    /// <param name="contents">Содержимое (полные стаки).</param>
    public GiftBoxData(int giftId, GiftWrapKind wrap, string note, IReadOnlyList<ItemStack> contents)
    {
        GiftId = giftId;
        Wrap = wrap;
        Note = note ?? string.Empty;
        var copy = new ItemStack[contents.Count];
        double weight = 0;
        for (int i = 0; i < contents.Count; i++)
        {
            copy[i] = contents[i];
            weight += contents[i].TotalWeightKg;
        }

        Contents = copy;
        ContentsWeightKg = weight;
    }

    /// <summary>Идентификатор подарка.</summary>
    public int GiftId { get; }

    /// <summary>Вид обёртки.</summary>
    public GiftWrapKind Wrap { get; }

    /// <summary>Записка к подарку.</summary>
    public string Note { get; }

    /// <summary>Содержимое подарка.</summary>
    public IReadOnlyList<ItemStack> Contents { get; }

    /// <summary>Суммарный вес содержимого, кг.</summary>
    public double ContentsWeightKg { get; }
}

/// <summary>Реестр содержимого подарочных коробок с детерминированными идентификаторами.</summary>
public sealed class GiftRegistry
{
    private readonly SortedDictionary<int, GiftBoxData> _gifts = new();

    /// <summary>Следующий свободный идентификатор подарка.</summary>
    public int NextGiftId { get; private set; } = 1;

    /// <summary>Количество подарков в реестре.</summary>
    public int Count => _gifts.Count;

    /// <summary>Подарки в порядке возрастания идентификатора.</summary>
    public IEnumerable<GiftBoxData> All => _gifts.Values;

    /// <summary>Пытается получить подарок по идентификатору.</summary>
    /// <param name="giftId">Идентификатор подарка.</param>
    /// <param name="data">Данные подарка или <see langword="null"/>.</param>
    public bool TryGet(int giftId, out GiftBoxData? data)
    {
        if (_gifts.TryGetValue(giftId, out GiftBoxData? found))
        {
            data = found;
            return true;
        }

        data = null;
        return false;
    }

    /// <summary>Создаёт новую запись подарка с новым идентификатором.</summary>
    /// <param name="wrap">Вид обёртки.</param>
    /// <param name="note">Записка.</param>
    /// <param name="contents">Содержимое.</param>
    public GiftBoxData Allocate(GiftWrapKind wrap, string note, IReadOnlyList<ItemStack> contents)
    {
        int id = NextGiftId;
        NextGiftId++;
        var data = new GiftBoxData(id, wrap, note, contents);
        _gifts[id] = data;
        return data;
    }

    /// <summary>Удаляет запись подарка (после распаковки или передачи).</summary>
    /// <param name="giftId">Идентификатор подарка.</param>
    public bool Remove(int giftId) => _gifts.Remove(giftId);

    /// <summary>Проверяет наличие записи подарка.</summary>
    /// <param name="giftId">Идентификатор подарка.</param>
    public bool Contains(int giftId) => _gifts.ContainsKey(giftId);

    /// <summary>Восстанавливает запись из сохранения (внутреннее API).</summary>
    internal void InsertRestored(GiftBoxData data)
    {
        _gifts[data.GiftId] = data;
        if (data.GiftId >= NextGiftId)
        {
            NextGiftId = data.GiftId + 1;
        }
    }

    /// <summary>Устанавливает счётчик идентификаторов после загрузки (внутреннее API).</summary>
    internal void SetNextGiftId(int nextGiftId)
    {
        int minimum = 1;
        foreach (KeyValuePair<int, GiftBoxData> pair in _gifts)
        {
            if (pair.Key + 1 > minimum)
            {
                minimum = pair.Key + 1;
            }
        }

        NextGiftId = Math.Max(Math.Max(nextGiftId, 1), minimum);
    }
}
