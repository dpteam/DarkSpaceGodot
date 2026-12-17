using System;
using System.Globalization;

namespace DarkSpace.Core.GalacticWonders;

/// <summary>Цвет sRGB (0..255) без зависимости от движка, UI и шейдеров.</summary>
/// <param name="R">Красная компонента 0..255.</param>
/// <param name="G">Зелёная компонента 0..255.</param>
/// <param name="B">Синяя компонента 0..255.</param>
public readonly record struct WonderColor(byte R, byte G, byte B)
{
    /// <summary>Полностью чёрный цвет.</summary>
    public static WonderColor Black => new(0, 0, 0);

    /// <summary>Полностью белый цвет.</summary>
    public static WonderColor White => new(255, 255, 255);

    /// <summary>Глубокий космический фон по умолчанию.</summary>
    public static WonderColor DeepSpace => new(8, 12, 24);

    /// <summary>Возвращает цвет в виде шестнадцатеричной строки <c>#RRGGBB</c> без текущей культуры.</summary>
    public string ToHex()
        => string.Create(CultureInfo.InvariantCulture, $"#{R:X2}{G:X2}{B:X2}");

    /// <summary>Линейно смешивает два цвета: <c>t = 0</c> — этот цвет, <c>t = 1</c> — <paramref name="other"/>.</summary>
    /// <param name="other">Второй цвет.</param>
    /// <param name="t">Доля второго цвета; значения вне [0,1] прижимаются.</param>
    public WonderColor Lerp(WonderColor other, double t)
    {
        double clamped = Math.Clamp(t, 0.0, 1.0);
        return new WonderColor(
            (byte)Math.Round(R + ((other.R - R) * clamped), MidpointRounding.AwayFromZero),
            (byte)Math.Round(G + ((other.G - G) * clamped), MidpointRounding.AwayFromZero),
            (byte)Math.Round(B + ((other.B - B) * clamped), MidpointRounding.AwayFromZero));
    }

    /// <summary>Возвращает евклидово расстояние между цветами в пространстве RGB (0..441.7).</summary>
    /// <param name="other">Второй цвет.</param>
    public double DistanceTo(WonderColor other)
    {
        double dr = R - other.R;
        double dg = G - other.G;
        double db = B - other.B;
        return Math.Sqrt((dr * dr) + (dg * dg) + (db * db));
    }
}