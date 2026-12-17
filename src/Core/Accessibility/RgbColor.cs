using System;

namespace DarkSpace.Core.Accessibility;

/// <summary>
/// Чистый RGB-цвет ядра (каналы 0..1) для палитр доступности и превью без зависимости от Godot.
/// </summary>
/// <param name="R">Красный канал (0..1).</param>
/// <param name="G">Зелёный канал (0..1).</param>
/// <param name="B">Синий канал (0..1).</param>
public readonly record struct RgbColor(float R, float G, float B)
{
    /// <summary>Чёрный цвет (0, 0, 0).</summary>
    public static readonly RgbColor Black = new(0f, 0f, 0f);

    /// <summary>Белый цвет (1, 1, 1).</summary>
    public static readonly RgbColor White = new(1f, 1f, 1f);

    /// <summary>Относительная яркость по WCAG 2.x (0..1) в линейном пространстве.</summary>
    public float RelativeLuminance
    {
        get
        {
            RgbColor clamped = Clamped();
            return (0.2126f * ToLinear(clamped.R))
                + (0.7152f * ToLinear(clamped.G))
                + (0.0722f * ToLinear(clamped.B));
        }
    }

    /// <summary>Возвращает копию цвета с каналами, зажатыми в [0; 1] (NaN считается 0).</summary>
    public RgbColor Clamped() => new(Clamp01(R), Clamp01(G), Clamp01(B));

    /// <summary>Создаёт цвет из 8-битных каналов (0..255).</summary>
    /// <param name="r">Красный канал.</param>
    /// <param name="g">Зелёный канал.</param>
    /// <param name="b">Синий канал.</param>
    public static RgbColor FromBytes(byte r, byte g, byte b) => new(r / 255f, g / 255f, b / 255f);

    /// <summary>Преобразует цвет в 8-битные каналы с округлением от середины вверх.</summary>
    public (byte R, byte G, byte B) ToBytes()
    {
        RgbColor clamped = Clamped();
        return (ToByte(clamped.R), ToByte(clamped.G), ToByte(clamped.B));
    }

    /// <summary>Коэффициент контраста пары цветов по WCAG (от 1 до 21).</summary>
    /// <param name="first">Первый цвет.</param>
    /// <param name="second">Второй цвет.</param>
    public static float ContrastRatio(RgbColor first, RgbColor second)
    {
        float a = first.RelativeLuminance;
        float b = second.RelativeLuminance;
        float lighter = MathF.Max(a, b);
        float darker = MathF.Min(a, b);
        return (lighter + 0.05f) / (darker + 0.05f);
    }

    /// <summary>Линейная интерполяция двух цветов (t зажимается в [0; 1], NaN → 0).</summary>
    /// <param name="from">Начальный цвет.</param>
    /// <param name="to">Конечный цвет.</param>
    /// <param name="t">Доля смешивания.</param>
    public static RgbColor Lerp(RgbColor from, RgbColor to, float t)
    {
        float amount = float.IsFinite(t) ? Math.Clamp(t, 0f, 1f) : 0f;
        return new RgbColor(
            from.R + ((to.R - from.R) * amount),
            from.G + ((to.G - from.G) * amount),
            from.B + ((to.B - from.B) * amount));
    }

    /// <summary>Переводит sRGB-канал (0..1) в линейное пространство.</summary>
    internal static float ToLinear(float channel)
    {
        float c = Clamp01(channel);
        return c <= 0.04045f ? c / 12.92f : MathF.Pow((c + 0.055f) / 1.055f, 2.4f);
    }

    /// <summary>Переводит линейный канал (0..1) обратно в sRGB.</summary>
    internal static float FromLinear(float channel)
    {
        float c = Clamp01(channel);
        return c <= 0.0031308f ? c * 12.92f : (1.055f * MathF.Pow(c, 1f / 2.4f)) - 0.055f;
    }

    private static byte ToByte(float channel)
        => (byte)MathF.Round(Clamp01(channel) * 255f, MidpointRounding.AwayFromZero);

    private static float Clamp01(float value) => float.IsFinite(value) ? Math.Clamp(value, 0f, 1f) : 0f;
}
