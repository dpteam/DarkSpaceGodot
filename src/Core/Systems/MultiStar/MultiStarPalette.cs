using System;

namespace DarkSpace.Core.Systems.MultiStar;

/// <summary>PS1-совместимая фиксированная палитра (16 цветов, packed RGB 0xRRGGBB).</summary>
public static class MultiStarPalette
{
    private static readonly uint[] Colors =
    {
        0x000000, // Black
        0x0B1430, // DarkBlue
        0x1C1C20, // DarkGray
        0x707078, // Gray
        0xFFFFFF, // White
        0xFFD23C, // Yellow
        0xFF8C1A, // Orange
        0xE63946, // Red
        0x38E8E8, // Cyan
        0x3CE06A, // Green
        0xD45CF0, // Magenta
        0x7A4B24, // Brown
        0x8CC8FF, // LightBlue
        0x145A2A, // DarkGreen
        0xC8D0DC, // LightGray
        0x6E1414, // DarkRed
    };

    /// <summary>Возвращает packed RGB (0xRRGGBB) цвета палитры.</summary>
    /// <param name="color">Цвет палитры.</param>
    public static uint ToRgb(MultiStarPaletteColor color)
    {
        int index = (int)color;
        if (index < 0 || index >= Colors.Length)
        {
            return Colors[(int)MultiStarPaletteColor.LightGray];
        }

        return Colors[index];
    }

    /// <summary>Разбирает packed RGB на компоненты 0..255.</summary>
    /// <param name="rgb">Packed RGB (0xRRGGBB).</param>
    public static (byte R, byte G, byte B) Unpack(uint rgb)
        => ((byte)((rgb >> 16) & 0xFF), (byte)((rgb >> 8) & 0xFF), (byte)(rgb & 0xFF));

    /// <summary>Упаковывает компоненты 0..255 в 0xRRGGBB.</summary>
    /// <param name="r">Красный.</param>
    /// <param name="g">Зелёный.</param>
    /// <param name="b">Синий.</param>
    public static uint Pack(byte r, byte g, byte b)
        => ((uint)r << 16) | ((uint)g << 8) | b;

    /// <summary>Выбирает ближайший цвет палитры для packed RGB (PS1-квантование).</summary>
    /// <param name="rgb">Исходный packed RGB.</param>
    public static MultiStarPaletteColor Nearest(uint rgb)
    {
        (int r, int g, int b) = ((int)((rgb >> 16) & 0xFF), (int)((rgb >> 8) & 0xFF), (int)(rgb & 0xFF));
        MultiStarPaletteColor best = MultiStarPaletteColor.LightGray;
        int bestDistance = int.MaxValue;
        for (int i = 0; i < Colors.Length; i++)
        {
            (int cr, int cg, int cb) = ((int)((Colors[i] >> 16) & 0xFF), (int)((Colors[i] >> 8) & 0xFF), (int)(Colors[i] & 0xFF));
            int dr = r - cr;
            int dg = g - cg;
            int db = b - cb;
            int distance = (dr * dr) + (dg * dg) + (db * db);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = (MultiStarPaletteColor)i;
            }
        }

        return best;
    }

    /// <summary>Число цветов палитры.</summary>
    public static int Count => Colors.Length;

    /// <summary>Проверяет, что значение перечисления задаёт цвет палитры.</summary>
    /// <param name="color">Проверяемый цвет.</param>
    public static bool IsDefined(MultiStarPaletteColor color)
    {
        int index = (int)color;
        return index >= 0 && index < Colors.Length;
    }

    /// <summary>Возвращает цвет палитры по индексу (с зажимом в диапазон).</summary>
    /// <param name="index">Индекс 0..15.</param>
    public static MultiStarPaletteColor FromIndex(int index)
        => (MultiStarPaletteColor)Math.Clamp(index, 0, Colors.Length - 1);
}
