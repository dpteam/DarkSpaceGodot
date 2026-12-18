using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Social.DrawingBoard;

/// <summary>Пигмент доски: индекс клетки (0 — пусто/ластик), русское название и RGB (0xRRGGBB).</summary>
/// <param name="Index">Индекс палитры 0..15 (0 — пустая клетка/ластик).</param>
/// <param name="Name">Короткое русское название для палитры UI.</param>
/// <param name="Rgb">Цвет 0xRRGGBB (для клетки 0 не используется).</param>
public readonly record struct DrawingBoardInk(int Index, string Name, uint Rgb);

/// <summary>
/// Фиксированная палитра стенной доски буфета: 16 индексов, из которых 0 — пустая клетка
/// (ластик), а 1..15 — пигменты. Один символ <c>0</c>..<c>F</c> кодирует индекс в строке клеток,
/// поэтому снимок доски 48×32 занимает 1536 символов и детерминированно хешируется.
/// </summary>
/// <remarks>
/// Палитра обязана быть стабильной: индексы входят в снимки доски, сетевые сообщения и JSON-документы.
/// Менять цвета можно, удалять/переставлять индексы — нельзя (старые рисунки «перекрасятся»).
/// </remarks>
public static class DrawingBoardPalette
{
    /// <summary>Индекс пустой клетки (ластик).</summary>
    public const int EmptyIndex = 0;

    /// <summary>Всего индексов палитры, включая пустой.</summary>
    public const int InkCount = 16;

    /// <summary>Число рисуемых цветов (без пустого индекса).</summary>
    public const int ColorCount = InkCount - 1;

    /// <summary>Символы кодирования индексов: <c>0</c>..<c>9</c>, <c>A</c>..<c>F</c>.</summary>
    public const string Alphabet = "0123456789ABCDEF";

    private static readonly DrawingBoardInk[] Table =
    {
        new(0, "Ластик", 0x000000),
        new(1, "Мел", 0xF2F5F0),
        new(2, "Янтарь", 0xFFB347),
        new(3, "Оранж", 0xFF7A28),
        new(4, "Сурьма", 0xD93B31),
        new(5, "Магента", 0xE8489B),
        new(6, "Фиолет", 0x9B5CF6),
        new(7, "Индиго", 0x5B7CFA),
        new(8, "Циан", 0x38E8F0),
        new(9, "Бирюза", 0x22C7A9),
        new(10, "Кислота", 0x8CF84A),
        new(11, "Мох", 0x4E9E3A),
        new(12, "Олива", 0xB9C24A),
        new(13, "Ржавь", 0xA1652C),
        new(14, "Сталь", 0x8A97A8),
        new(15, "Сажа", 0x2B2F38),
    };

    private static readonly DrawingBoardInk[] Colors = BuildColors();

    /// <summary>Все индексы палитры, включая пустой (0).</summary>
    public static IReadOnlyList<DrawingBoardInk> All => Table;

    /// <summary>Только рисуемые цвета (индексы 1..15) в порядке палитры.</summary>
    public static IReadOnlyList<DrawingBoardInk> Inks => Colors;

    /// <summary>Проверяет, что индекс — рисуемый цвет (1..15, не ластик).</summary>
    /// <param name="index">Индекс палитры.</param>
    /// <returns><see langword="true"/> для 1..15.</returns>
    public static bool IsInk(int index) => index > EmptyIndex && index < InkCount;

    /// <summary>Проверяет, что индекс вообще существует в палитре (0..15).</summary>
    /// <param name="index">Индекс палитры.</param>
    /// <returns><see langword="true"/> для 0..15.</returns>
    public static bool IsValidIndex(int index) => index >= 0 && index < InkCount;

    /// <summary>Возвращает пигмент по индексу.</summary>
    /// <param name="index">Индекс 0..15.</param>
    /// <param name="ink">Найденный пигмент.</param>
    /// <returns><see langword="false"/> для индекса вне палитры.</returns>
    public static bool TryGet(int index, out DrawingBoardInk ink)
    {
        if (!IsValidIndex(index))
        {
            ink = Table[EmptyIndex];
            return false;
        }

        ink = Table[index];
        return true;
    }

    /// <summary>Название пигмента; для неизвестного индекса — «Ластик».</summary>
    /// <param name="index">Индекс палитры.</param>
    /// <returns>Русское название.</returns>
    public static string NameOf(int index) => TryGet(index, out DrawingBoardInk ink) ? ink.Name : Table[EmptyIndex].Name;

    /// <summary>Символ кодирования индекса (<c>0</c>..<c>F</c>).</summary>
    /// <param name="index">Индекс 0..15.</param>
    /// <returns>Символ алфавита палитры; для недопустимого индекса — <c>0</c>.</returns>
    public static char CharFor(int index) => IsValidIndex(index) ? Alphabet[index] : Alphabet[EmptyIndex];

    /// <summary>Индекс палитры по символу строки клеток.</summary>
    /// <param name="symbol">Символ <c>0</c>..<c>9</c>/<c>A</c>..<c>F</c> (регистр не важен).</param>
    /// <returns>Индекс 0..15 или −1, если символ не принадлежит палитре.</returns>
    public static int IndexOf(char symbol)
    {
        int index = Alphabet.IndexOf(char.ToUpperInvariant(symbol));
        return index;
    }

    private static DrawingBoardInk[] BuildColors()
    {
        var colors = new DrawingBoardInk[ColorCount];
        for (int i = 0; i < ColorCount; i++)
        {
            colors[i] = Table[i + 1];
        }

        return colors;
    }
}