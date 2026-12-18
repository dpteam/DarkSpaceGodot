using System;
using Newtonsoft.Json;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Social.DrawingBoard;

/// <summary>Правила и лимиты стенной доски буфета (общие для ядра, UI и сети).</summary>
public static class DrawingBoardRules
{
    /// <summary>Версия формата снимка доски (JSON и сетевое поле <c>state</c>).</summary>
    public const int SnapshotVersion = 1;

    /// <summary>Минимальный интервал между действиями одного игрока, секунды модельного времени (~33 Гц).</summary>
    public const double MinActionIntervalSeconds = 0.03;

    /// <summary>Минимальный интервал между широковещательными снимками доски, секунды (10 Гц).</summary>
    public const double MinBroadcastIntervalSeconds = 0.1;

    /// <summary>Сколько последних рисунков держит галерея стены (в памяти сессии).</summary>
    public const int GalleryCapacity = 8;
}

/// <summary>
/// Неизменяемый снимок доски: сетка в виде строки символов палитры, ревизия, число мазков и хеш.
/// </summary>
/// <remarks>
/// <para>
/// Снимок — единственный формат, который пересекает границу ядра/UI/сети и попадает в JSON.
/// Клетки кодируются строкой длиной <c>Width × Height</c> из символов
/// <see cref="DrawingBoardPalette.Alphabet"/>; <see cref="Hash"/> — FNV-1a от этой строки,
/// поэтому одинаковые рисунки дают одинаковый хеш независимо от истории мазков.
/// </para>
/// <para>
/// Снимок не содержит времени и случайных чисел: детерминированный рейтинг NPC считается
/// только из содержимого, мирового сида и личности критика.
/// </para>
/// </remarks>
/// <param name="Version">Версия формата (<see cref="DrawingBoardRules.SnapshotVersion"/>).</param>
/// <param name="Width">Ширина сетки в клетках.</param>
/// <param name="Height">Высота сетки в клетках.</param>
/// <param name="Revision">Хост-авторитетная ревизия доски (монотонно растёт на каждое принятое действие).</param>
/// <param name="StrokeCount">Число мазков в журнале доски (для отмены и статистики).</param>
/// <param name="Rows">Клетки построчно без разделителей: <c>Width × Height</c> символов палитры.</param>
/// <param name="Hash">FNV-1a хеш строки клеток.</param>
/// <param name="LastAuthorId">PlayerId автора последнего мазка (0 — локально/неизвестно).</param>
public sealed record DrawingBoardSnapshot(
    [property: JsonProperty("version")] int Version,
    [property: JsonProperty("width")] int Width,
    [property: JsonProperty("height")] int Height,
    [property: JsonProperty("revision")] int Revision,
    [property: JsonProperty("strokes")] int StrokeCount,
    [property: JsonProperty("rows")] string Rows,
    [property: JsonProperty("hash")] ulong Hash,
    [property: JsonProperty("author")] int LastAuthorId)
{
    /// <summary>Клетка палитры по координатам снимка.</summary>
    /// <param name="x">Столбец.</param>
    /// <param name="y">Строка.</param>
    /// <returns>Индекс палитры 0..15; 0 для координат вне сетки.</returns>
    public int CellAt(int x, int y)
    {
        if (Rows.Length == 0 || x < 0 || y < 0 || x >= Width || y >= Height)
        {
            return DrawingBoardPalette.EmptyIndex;
        }

        int offset = (y * Width) + x;
        if (offset >= Rows.Length)
        {
            return DrawingBoardPalette.EmptyIndex;
        }

        int index = DrawingBoardPalette.IndexOf(Rows[offset]);
        return index < 0 ? DrawingBoardPalette.EmptyIndex : index;
    }

    /// <summary>Строка клеток по индексу (срез <see cref="Rows"/>); пустая строка вне сетки.</summary>
    /// <param name="y">Индекс строки 0..Height−1.</param>
    /// <returns>Строка из <see cref="Width"/> символов палитры.</returns>
    public string RowText(int y)
    {
        if (y < 0 || y >= Height)
        {
            return string.Empty;
        }

        int offset = y * Width;
        return offset + Width <= Rows.Length ? Rows.Substring(offset, Width) : string.Empty;
    }

    /// <summary>Число непустых клеток (подсчёт по строке клеток).</summary>
    public int InkedCells
    {
        get
        {
            int count = 0;
            for (int i = 0; i < Rows.Length; i++)
            {
                if (Rows[i] != DrawingBoardPalette.CharFor(DrawingBoardPalette.EmptyIndex))
                {
                    count++;
                }
            }

            return count;
        }
    }

    /// <summary>Доска пуста (все клетки — ластик).</summary>
    public bool IsEmpty => InkedCells == 0;

    /// <summary>Проверяет версию, размеры, строку клеток и совпадение хеша.</summary>
    /// <param name="error">Причина отказа или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если снимок можно применять и рисовать.</returns>
    public bool IsValid(out string? error)
    {
        if (Version != DrawingBoardRules.SnapshotVersion)
        {
            error = "version_unsupported";
            return false;
        }

        if (Width < DrawingBoard.MinSize || Width > DrawingBoard.MaxWidth
            || Height < DrawingBoard.MinSize || Height > DrawingBoard.MaxHeight)
        {
            error = "size_out_of_range";
            return false;
        }

        if (Revision < 0 || StrokeCount < 0)
        {
            error = "negative_counter";
            return false;
        }

        if (Rows is null || Rows.Length != Width * Height)
        {
            error = "rows_mismatch";
            return false;
        }

        for (int i = 0; i < Rows.Length; i++)
        {
            if (!DrawingBoardPalette.IsValidIndex(DrawingBoardPalette.IndexOf(Rows[i])))
            {
                error = "rows_character";
                return false;
            }
        }

        if (Hash != SeedHelper.FromString(Rows))
        {
            error = "hash_mismatch";
            return false;
        }

        error = null;
        return true;
    }

    /// <summary>Сериализует снимок в JSON-документ (camelCase-поля, без форматирования).</summary>
    /// <returns>JSON-строка.</returns>
    public string ToJson() => JsonConvert.SerializeObject(this);

    /// <summary>
    /// Разбирает снимок из JSON и проверяет его теми же правилами, что и сетевой приём.
    /// </summary>
    /// <param name="json">JSON-документ.</param>
    /// <param name="snapshot">Разобранный снимок или <see langword="null"/>.</param>
    /// <param name="error">Причина отказа или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если документ корректен.</returns>
    public static bool TryFromJson(string? json, out DrawingBoardSnapshot? snapshot, out string? error)
    {
        snapshot = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            error = "json_empty";
            return false;
        }

        DrawingBoardSnapshot? parsed;
        try
        {
            parsed = JsonConvert.DeserializeObject<DrawingBoardSnapshot>(json);
        }
        catch (JsonException)
        {
            error = "json_invalid";
            return false;
        }

        if (parsed is null)
        {
            error = "json_invalid";
            return false;
        }

        if (!parsed.IsValid(out error))
        {
            return false;
        }

        snapshot = parsed;
        return true;
    }
}