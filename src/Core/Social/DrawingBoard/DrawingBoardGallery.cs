using System;
using System.Collections.Generic;
using System.Globalization;

namespace DarkSpace.Core.Social.DrawingBoard;

/// <summary>Экспонат галереи стены: снимок рисунка и вердикт критика.</summary>
/// <param name="Slot">Номер экспоната в сессии (растёт монотонно).</param>
/// <param name="Snapshot">Снимок рисунка (сетка, ревизия, хеш).</param>
/// <param name="Review">Вердикт NPC-критика.</param>
public sealed record DrawingBoardGalleryItem(int Slot, DrawingBoardSnapshot Snapshot, DrawingBoardReview Review)
{
    /// <summary>Строка-подпись под экспонатом: «ЭКСПОНАТ 3 · РЕВ. 12 · 7/10».</summary>
    public string Caption
        => "ЭКСПОНАТ " + Slot.ToString(CultureInfo.InvariantCulture)
            + " · РЕВ. " + Snapshot.Revision.ToString(CultureInfo.InvariantCulture)
            + " · " + Review.Score.ToString(CultureInfo.InvariantCulture) + "/10";
}

/// <summary>
/// Кольцевая галерея свежих рисунков стены (в памяти сессии, без диска и без новых сцен).
/// </summary>
/// <remarks>
/// Галерея пополняется, когда игрок открывает новую доску (снимок прежнего рисунка уходит
/// на стену) и когда хост публикует текущий рисунок. Ёмкость —
/// <see cref="DrawingBoardRules.GalleryCapacity"/>; старые экспонаты вытесняются.
/// </remarks>
public sealed class DrawingBoardGallery
{
    private readonly List<DrawingBoardGalleryItem> _items = new(DrawingBoardRules.GalleryCapacity);
    private int _nextSlot = 1;

    /// <summary>Максимум экспонатов (по умолчанию <see cref="DrawingBoardRules.GalleryCapacity"/>).</summary>
    public int Capacity { get; }

    /// <summary>Создаёт галерею.</summary>
    /// <param name="capacity">Ёмкость 1..32 (по умолчанию 8).</param>
    /// <exception cref="ArgumentOutOfRangeException">Если ёмкость вне 1..32.</exception>
    public DrawingBoardGallery(int capacity = DrawingBoardRules.GalleryCapacity)
    {
        if (capacity is < 1 or > 32)
        {
            throw new ArgumentOutOfRangeException(nameof(capacity), capacity, "Ёмкость галереи должна быть в диапазоне 1..32.");
        }

        Capacity = capacity;
    }

    /// <summary>Экспонаты от свежего к старому.</summary>
    public IReadOnlyList<DrawingBoardGalleryItem> Items => _items;

    /// <summary>Самый свежий экспонат или <see langword="null"/>, если стена пуста.</summary>
    public DrawingBoardGalleryItem? Latest => _items.Count > 0 ? _items[0] : null;

    /// <summary>Число экспонатов в галерее.</summary>
    public int Count => _items.Count;

    /// <summary>
    /// Добавляет рисунок в галерею; пустой холст не выставляется.
    /// </summary>
    /// <param name="snapshot">Снимок рисунка.</param>
    /// <param name="review">Вердикт критика.</param>
    /// <returns>Экспонат или <see langword="null"/>, если рисунок пуст.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="snapshot"/> или <paramref name="review"/> равны <see langword="null"/>.</exception>
    public DrawingBoardGalleryItem? Add(DrawingBoardSnapshot snapshot, DrawingBoardReview review)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(review);
        if (snapshot.IsEmpty)
        {
            return null;
        }

        var item = new DrawingBoardGalleryItem(_nextSlot++, snapshot, review);
        _items.Insert(0, item);
        if (_items.Count > Capacity)
        {
            _items.RemoveRange(Capacity, _items.Count - Capacity);
        }

        return item;
    }

    /// <summary>Очищает галерею (новая смена/станция).</summary>
    public void Clear()
    {
        _items.Clear();
        _nextSlot = 1;
    }
}