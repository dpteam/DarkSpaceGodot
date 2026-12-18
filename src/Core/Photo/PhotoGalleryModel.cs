using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Photo;

/// <summary>Результат добавления кадра в альбом.</summary>
public enum PhotoGalleryAddResult
{
    /// <summary>Кадр добавлен.</summary>
    Added = 0,

    /// <summary>Альбом заполнен: предел <see cref="PhotoAlbumLimits.MaxEntries"/> достигнут.</summary>
    Full = 1,

    /// <summary>Кадр с таким именем файла уже есть в альбоме.</summary>
    Duplicate = 2,

    /// <summary>Запись некорректна (нет имени файла).</summary>
    Invalid = 3,
}

/// <summary>Геометрия и пределы сетки галереи фоторежима (640×480).</summary>
public static class PhotoGalleryCatalog
{
    /// <summary>Ширина макета панели.</summary>
    public const int DesignWidth = 640;

    /// <summary>Высота макета панели.</summary>
    public const int DesignHeight = 480;

    /// <summary>Число колонок миниатюр.</summary>
    public const int Columns = 3;

    /// <summary>Число строк миниатюр на странице.</summary>
    public const int Rows = 2;

    /// <summary>Число миниатюр на странице.</summary>
    public const int PageSize = Columns * Rows;

    /// <summary>Максимум кадров в альбоме (совпадает с пределом метаданных).</summary>
    public const int MaxEntries = PhotoAlbumLimits.MaxEntries;

    /// <summary>Полное число страниц при заполненном альбоме.</summary>
    public const int MaxPages = (MaxEntries + PageSize - 1) / PageSize;
}

/// <summary>
/// Чистая детерминированная модель галереи кадров: альбом с пределом записей, сетка 3×2,
/// выбор, подписи, удаление, JSON и текст публикации. Без Godot-типов и системного времени.
/// </summary>
public sealed class PhotoGalleryModel
{
    private readonly List<PhotoAlbumEntry> _entries = new();
    private int _selected;

    /// <summary>Открыта ли галерея (панель поверх фоторежима).</summary>
    public bool IsOpen { get; private set; }

    /// <summary>Записи альбома, новые первыми.</summary>
    public IReadOnlyList<PhotoAlbumEntry> Entries => _entries;

    /// <summary>Число кадров в альбоме.</summary>
    public int Count => _entries.Count;

    /// <summary>Предел кадров в альбоме.</summary>
    public int Capacity => PhotoGalleryCatalog.MaxEntries;

    /// <summary>Заполнен ли альбом до предела.</summary>
    public bool IsFull => _entries.Count >= Capacity;

    /// <summary>Индекс выбранного кадра в альбоме (0 при пустом альбоме).</summary>
    public int SelectedIndex => _entries.Count == 0 ? 0 : Math.Clamp(_selected, 0, _entries.Count - 1);

    /// <summary>Выбранный кадр или <see langword="null"/> для пустого альбома.</summary>
    public PhotoAlbumEntry? Selected => _entries.Count == 0 ? null : _entries[SelectedIndex];

    /// <summary>Индекс текущей страницы (0 при пустом альбоме).</summary>
    public int PageIndex => _entries.Count == 0 ? 0 : SelectedIndex / PhotoGalleryCatalog.PageSize;

    /// <summary>Число страниц (минимум одна — пустая галерея тоже страница).</summary>
    public int PageCount => Math.Max(1, (_entries.Count + PhotoGalleryCatalog.PageSize - 1) / PhotoGalleryCatalog.PageSize);

    /// <summary>Есть ли следующая страница.</summary>
    public bool HasNextPage => PageIndex + 1 < PageCount;

    /// <summary>Есть ли предыдущая страница.</summary>
    public bool HasPreviousPage => PageIndex > 0;

    /// <summary>Открывает галерею и удерживает выбор внутри альбома.</summary>
    public void Open()
    {
        IsOpen = true;
        _selected = _entries.Count == 0 ? 0 : Math.Clamp(_selected, 0, _entries.Count - 1);
    }

    /// <summary>Закрывает галерею (альбом сохраняется).</summary>
    public void Close() => IsOpen = false;

    /// <summary>Переключает видимость галереи.</summary>
    public void Toggle()
    {
        if (IsOpen)
        {
            Close();
        }
        else
        {
            Open();
        }
    }

    /// <summary>
    /// Добавляет кадр в начало альбома и выбирает его. Некорректные записи, дубликаты имён
    /// и переполнение отклоняются без изменения альбома.
    /// </summary>
    /// <param name="entry">Запись альбома.</param>
    public PhotoGalleryAddResult TryAdd(PhotoAlbumEntry? entry)
    {
        if (!PhotoAlbumCatalog.IsValid(entry))
        {
            return PhotoGalleryAddResult.Invalid;
        }

        if (IsFull)
        {
            return PhotoGalleryAddResult.Full;
        }

        PhotoAlbumEntry normalized = PhotoAlbumCatalog.Normalize(entry);
        if (IndexOf(normalized.FileName) >= 0)
        {
            return PhotoGalleryAddResult.Duplicate;
        }

        _entries.Insert(0, normalized);
        _selected = 0;
        return PhotoGalleryAddResult.Added;
    }

    /// <summary>Удаляет выбранный кадр; выбор остаётся в пределах альбома.</summary>
    /// <returns><see langword="true"/>, если кадр удалён.</returns>
    public bool RemoveSelected() => RemoveAt(SelectedIndex);

    /// <summary>Удаляет кадр по индексу альбома.</summary>
    /// <param name="index">Индекс записи (0 — самый новый кадр).</param>
    /// <returns><see langword="true"/>, если кадр удалён.</returns>
    public bool RemoveAt(int index)
    {
        if (index < 0 || index >= _entries.Count)
        {
            return false;
        }

        _entries.RemoveAt(index);
        _selected = _entries.Count == 0 ? 0 : Math.Clamp(_selected, 0, _entries.Count - 1);
        return true;
    }

    /// <summary>Выбирает кадр по индексу с ограничением диапазона.</summary>
    /// <param name="index">Индекс записи.</param>
    /// <returns><see langword="true"/>, если выбор изменился.</returns>
    public bool Select(int index)
    {
        if (_entries.Count == 0)
        {
            _selected = 0;
            return false;
        }

        int target = Math.Clamp(index, 0, _entries.Count - 1);
        if (target == SelectedIndex)
        {
            return false;
        }

        _selected = target;
        return true;
    }

    /// <summary>
    /// Двигает выбор по сетке текущей страницы. Не выходит за границы страницы:
    /// для перехода между страницами есть <see cref="NextPage"/> и <see cref="PreviousPage"/>.
    /// </summary>
    /// <param name="deltaX">Смещение по колонкам (−1 влево, 1 вправо).</param>
    /// <param name="deltaY">Смещение по строкам (−1 вверх, 1 вниз).</param>
    /// <returns><see langword="true"/>, если выбор изменился.</returns>
    public bool MoveSelection(int deltaX, int deltaY)
    {
        if (_entries.Count == 0 || (deltaX == 0 && deltaY == 0))
        {
            return false;
        }

        int pageStart = PageIndex * PhotoGalleryCatalog.PageSize;
        int localCount = Math.Min(PhotoGalleryCatalog.PageSize, _entries.Count - pageStart);
        int local = Math.Clamp(SelectedIndex - pageStart, 0, localCount - 1);
        int rows = Math.Max(1, (localCount + PhotoGalleryCatalog.Columns - 1) / PhotoGalleryCatalog.Columns);
        int column = Math.Clamp(local % PhotoGalleryCatalog.Columns, 0, PhotoGalleryCatalog.Columns - 1);
        int row = Math.Clamp(local / PhotoGalleryCatalog.Columns, 0, rows - 1);
        column = Math.Clamp(column + deltaX, 0, PhotoGalleryCatalog.Columns - 1);
        row = Math.Clamp(row + deltaY, 0, rows - 1);
        int targetLocal = Math.Clamp((row * PhotoGalleryCatalog.Columns) + column, 0, localCount - 1);
        int target = pageStart + targetLocal;
        if (target == SelectedIndex)
        {
            return false;
        }

        _selected = target;
        return true;
    }

    /// <summary>Переходит на первую запись следующей страницы.</summary>
    /// <returns><see langword="true"/>, если страница изменилась.</returns>
    public bool NextPage()
    {
        if (!HasNextPage)
        {
            return false;
        }

        _selected = (PageIndex + 1) * PhotoGalleryCatalog.PageSize;
        return true;
    }

    /// <summary>Переходит на первую запись предыдущей страницы.</summary>
    /// <returns><see langword="true"/>, если страница изменилась.</returns>
    public bool PreviousPage()
    {
        if (!HasPreviousPage)
        {
            return false;
        }

        _selected = (PageIndex - 1) * PhotoGalleryCatalog.PageSize;
        return true;
    }

    /// <summary>Меняет подпись кадра по индексу (нормализуется, лишнее обрезается).</summary>
    /// <param name="index">Индекс записи.</param>
    /// <param name="caption">Новая подпись.</param>
    /// <returns><see langword="true"/>, если подпись изменилась.</returns>
    public bool SetCaption(int index, string? caption)
    {
        if (index < 0 || index >= _entries.Count)
        {
            return false;
        }

        string normalized = PhotoAlbumCatalog.Sanitize(
            caption,
            PhotoAlbumLimits.MaxCaptionLength,
            PhotoCaptionCatalog.Default);
        if (string.Equals(_entries[index].Caption, normalized, StringComparison.Ordinal))
        {
            return false;
        }

        _entries[index] = _entries[index] with { Caption = normalized };
        return true;
    }

    /// <summary>Переключает подпись выбранного кадра по каталогу подписей.</summary>
    /// <param name="index">Индекс записи.</param>
    /// <param name="step">Шаг переключения.</param>
    /// <returns><see langword="true"/>, если подпись изменилась.</returns>
    public bool CycleCaption(int index, int step = 1)
    {
        if (index < 0 || index >= _entries.Count)
        {
            return false;
        }

        return SetCaption(index, PhotoCaptionCatalog.Cycle(_entries[index].Caption, step));
    }

    /// <summary>Текст публикации выбранного кадра (пустая строка для пустого альбома).</summary>
    public string BuildShareText() => PhotoShareText.Build(Selected);

    /// <summary>Сериализует альбом в JSON (схема <see cref="PhotoAlbumCatalog.SchemaVersion"/>).</summary>
    public string ExportJson() => PhotoAlbumCatalog.WriteJson(_entries);

    /// <summary>
    /// Заменяет альбом данными из JSON с проверкой схемы и предела записей.
    /// При ошибке альбом не меняется.
    /// </summary>
    /// <param name="json">JSON альбома.</param>
    /// <param name="error">Описание ошибки или пустая строка.</param>
    /// <returns><see langword="true"/>, если альбом загружен.</returns>
    public bool ImportJson(string? json, out string error)
    {
        if (!PhotoAlbumCatalog.TryParseJson(json, out IReadOnlyList<PhotoAlbumEntry> parsed, out error))
        {
            return false;
        }

        if (parsed.Count > Capacity)
        {
            error = $"Слишком много кадров в альбоме: {parsed.Count}.";
            return false;
        }

        _entries.Clear();
        for (int i = 0; i < parsed.Count; i++)
        {
            _entries.Add(parsed[i]);
        }

        _selected = 0;
        error = string.Empty;
        return true;
    }

    /// <summary>Очищает альбом и выбор.</summary>
    public void Clear()
    {
        _entries.Clear();
        _selected = 0;
    }

    private int IndexOf(string fileName)
    {
        for (int i = 0; i < _entries.Count; i++)
        {
            if (string.Equals(_entries[i].FileName, fileName, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }
}