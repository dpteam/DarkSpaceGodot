using System;
using System.Collections.Generic;
using System.Text;

namespace DarkSpace.Core.Language;

/// <summary>Параметры растрового атласа глифов.</summary>
/// <param name="CellSize">Размер ячейки в пикселях (8, 12, 16 или 24; иначе клампится к ближайшему).</param>
/// <param name="Columns">Число столбцов (клампится в 4…64).</param>
/// <param name="Format">Формат пикселей.</param>
public sealed record AlienAtlasOptions(
    int CellSize = 16,
    int Columns = 16,
    AlienBitmapFormat Format = AlienBitmapFormat.Alpha8)
{
    /// <summary>Допустимые размеры ячейки.</summary>
    public static IReadOnlyList<int> AllowedCellSizes { get; } = new[] { 8, 12, 16, 24 };

    /// <summary>Приводит размер ячейки к ближайшему допустимому (8, 12, 16, 24).</summary>
    /// <param name="size">Запрошенный размер.</param>
    public static int NormalizeCellSize(int size)
    {
        int best = AllowedCellSizes[0];
        int bestDistance = Math.Abs(size - best);
        foreach (int allowed in AllowedCellSizes)
        {
            int distance = Math.Abs(size - allowed);
            if (distance < bestDistance)
            {
                best = allowed;
                bestDistance = distance;
            }
        }

        return best;
    }

    /// <summary>Возвращает нормализованные параметры.</summary>
    public AlienAtlasOptions Normalize()
        => this with
        {
            CellSize = NormalizeCellSize(CellSize),
            Columns = Math.Clamp(Columns, 4, 64),
        };
}

/// <summary>Запись атласа: положение ячейки и метрики глифа в пикселях.</summary>
/// <param name="GlyphKey">Ключ глифа.</param>
/// <param name="X">Левый край ячейки в атласе.</param>
/// <param name="Y">Верхний край ячейки в атласе.</param>
/// <param name="Width">Ширина ячейки.</param>
/// <param name="Height">Высота ячейки.</param>
/// <param name="Column">Столбец упаковки.</param>
/// <param name="Row">Строка упаковки.</param>
/// <param name="AdvancePx">Продвижение в пикселях.</param>
/// <param name="BearingXPx">Боковой отступ в пикселях.</param>
/// <param name="BearingYPx">Отступ сверху до базовой линии в пикселях.</param>
/// <param name="IsEmpty">Пустая ли ячейка (не должно встречаться у сгенерированных глифов).</param>
public sealed record AlienAtlasEntry(
    string GlyphKey,
    int X,
    int Y,
    int Width,
    int Height,
    int Column,
    int Row,
    float AdvancePx,
    float BearingXPx,
    float BearingYPx,
    bool IsEmpty);

/// <summary>
/// Растровый атлас письменности: упакованные 1-бит/альфа-битмапы глифов и метрики.
/// </summary>
/// <remarks>
/// Упаковка — детерминированная построчная (shelf) по столбцам; порядок глифов задаёт
/// <see cref="AlienScript"/> и не зависит от хеш-таблиц. Атлас не содержит ссылок на Godot:
/// это массив пикселей и метаданные, пригодные для <c>Image.CreateFromData</c> в будущих фазах.
/// </remarks>
/// <param name="Seed">Сид письменности.</param>
/// <param name="CellSize">Размер ячейки.</param>
/// <param name="Columns">Число столбцов.</param>
/// <param name="Rows">Число строк.</param>
/// <param name="Width">Ширина атласа.</param>
/// <param name="Height">Высота атласа.</param>
/// <param name="Format">Формат пикселей.</param>
/// <param name="Pixels">Пиксели атласа (альфа или 0/255).</param>
/// <param name="Entries">Записи глифов в порядке упаковки.</param>
/// <param name="Bitmaps">Отдельные битмапы глифов (для тестов и предпросмотра).</param>
/// <param name="LineHeightPx">Межстрочный интервал в пикселях.</param>
/// <param name="AscentPx">Высота над базовой линией в пикселях.</param>
/// <param name="DescentPx">Глубина под базовой линией в пикселях.</param>
public sealed record AlienGlyphAtlas(
    ulong Seed,
    int CellSize,
    int Columns,
    int Rows,
    int Width,
    int Height,
    AlienBitmapFormat Format,
    byte[] Pixels,
    IReadOnlyList<AlienAtlasEntry> Entries,
    IReadOnlyList<AlienGlyphBitmap> Bitmaps,
    float LineHeightPx,
    float AscentPx,
    float DescentPx)
{
    /// <summary>Число глифов в атласе.</summary>
    public int Count => Entries.Count;

    /// <summary>Максимальная высота атласа (защита от переполнения).</summary>
    public const int MaxAtlasHeight = 4096;

    /// <summary>Строит атлас по письменности.</summary>
    /// <param name="script">Письменность.</param>
    /// <param name="options">Параметры атласа или <see langword="null"/>.</param>
    /// <param name="variantIndex">Индекс варианта начертания.</param>
    /// <exception cref="AlienLanguageException">Если вариант/глифы некорректны или атлас переполнен.</exception>
    public static AlienGlyphAtlas Build(
        AlienScript script,
        AlienAtlasOptions? options = null,
        int variantIndex = 0)
    {
        ArgumentNullException.ThrowIfNull(script);
        if (variantIndex < 0 || variantIndex >= script.VariantGlyphs.Count)
        {
            throw AlienLanguageMessages.Exception(
                AlienErrorCode.InvalidParameter,
                $"Индекс варианта вне диапазона: {variantIndex}.");
        }

        AlienAtlasOptions normalized = (options ?? new AlienAtlasOptions()).Normalize();
        IReadOnlyList<AlienGlyph> glyphs = script.VariantGlyphs[variantIndex];
        int columns = normalized.Columns;
        int rows = (glyphs.Count + columns - 1) / columns;
        int width = columns * normalized.CellSize;
        int height = rows * normalized.CellSize;
        if (height > MaxAtlasHeight)
        {
            throw AlienLanguageMessages.Exception(
                AlienErrorCode.AtlasOverflow,
                $"Атлас высотой {height}px превышает предел {MaxAtlasHeight}px.");
        }

        var pixels = new byte[width * height];
        var entries = new List<AlienAtlasEntry>(glyphs.Count);
        var bitmaps = new List<AlienGlyphBitmap>(glyphs.Count);
        for (int index = 0; index < glyphs.Count; index++)
        {
            AlienGlyph glyph = glyphs[index];
            AlienGlyphBitmap bitmap = AlienGlyphRasterizer.Rasterize(
                glyph,
                normalized.CellSize,
                normalized.Format);
            int column = index % columns;
            int row = index / columns;
            int cellX = column * normalized.CellSize;
            int cellY = row * normalized.CellSize;
            CopyInto(bitmap, pixels, width, cellX, cellY);
            bitmaps.Add(bitmap);
            entries.Add(new AlienAtlasEntry(
                glyph.Key,
                cellX,
                cellY,
                bitmap.Width,
                bitmap.Height,
                column,
                row,
                glyph.Advance * normalized.CellSize,
                glyph.SideBearing * normalized.CellSize,
                (1f - script.Metrics.Baseline) * normalized.CellSize,
                bitmap.IsEmpty));
        }

        return new AlienGlyphAtlas(
            script.Seed,
            normalized.CellSize,
            columns,
            rows,
            width,
            height,
            normalized.Format,
            pixels,
            entries.AsReadOnly(),
            bitmaps.AsReadOnly(),
            script.Metrics.LineHeight * normalized.CellSize,
            script.Metrics.Ascent * normalized.CellSize,
            script.Metrics.Descent * normalized.CellSize);
    }

    /// <summary>Ищет запись глифа по ключу.</summary>
    /// <param name="key">Ключ глифа.</param>
    /// <returns>Запись или <see langword="null"/>.</returns>
    public AlienAtlasEntry? Find(string key)
    {
        if (string.IsNullOrEmpty(key))
        {
            return null;
        }

        foreach (AlienAtlasEntry entry in Entries)
        {
            if (string.Equals(entry.GlyphKey, key, StringComparison.Ordinal))
            {
                return entry;
            }
        }

        return null;
    }

    /// <summary>Возвращает битмап глифа по ключу.</summary>
    /// <param name="key">Ключ глифа.</param>
    /// <returns>Битмап или <see langword="null"/>.</returns>
    public AlienGlyphBitmap? GetBitmap(string key)
    {
        for (int i = 0; i < Entries.Count; i++)
        {
            if (string.Equals(Entries[i].GlyphKey, key, StringComparison.Ordinal))
            {
                return Bitmaps[i];
            }
        }

        return null;
    }

    /// <summary>Возвращает стабильную контрольную сумму пикселей и метаданных.</summary>
    public ulong Checksum()
    {
        ulong hash = 0xCBF29CE484222325UL;
        const ulong prime = 0x100000001B3UL;
        foreach (byte pixel in Pixels)
        {
            hash ^= pixel;
            hash *= prime;
        }

        foreach (AlienAtlasEntry entry in Entries)
        {
            foreach (char symbol in entry.GlyphKey)
            {
                hash ^= symbol;
                hash *= prime;
            }

            hash ^= (ulong)(uint)entry.X;
            hash *= prime;
            hash ^= (ulong)(uint)entry.Y;
            hash *= prime;
        }

        return hash;
    }

    /// <summary>Возвращает компактную подпись атласа для тестов и логов.</summary>
    public string Signature()
    {
        var builder = new StringBuilder(64);
        builder.Append(CellSize);
        builder.Append('x');
        builder.Append(Columns);
        builder.Append('x');
        builder.Append(Rows);
        builder.Append('|');
        builder.Append((int)Format);
        builder.Append('|');
        builder.Append(Entries.Count);
        builder.Append('|');
        builder.Append(Checksum().ToString("X16", System.Globalization.CultureInfo.InvariantCulture));
        return builder.ToString();
    }

    private static void CopyInto(AlienGlyphBitmap bitmap, byte[] target, int targetWidth, int x, int y)
    {
        for (int row = 0; row < bitmap.Height; row++)
        {
            int sourceOffset = row * bitmap.Width;
            int targetOffset = ((y + row) * targetWidth) + x;
            Array.Copy(bitmap.Pixels, sourceOffset, target, targetOffset, bitmap.Width);
        }
    }
}