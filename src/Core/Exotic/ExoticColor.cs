using System.Globalization;

namespace DarkSpace.Core.Exotic;

/// <summary>Цвет в пространстве sRGB (0..255) без зависимости от движка и UI-типов.</summary>
/// <param name="R">Красная компонента 0..255.</param>
/// <param name="G">Зелёная компонента 0..255.</param>
/// <param name="B">Синяя компонента 0..255.</param>
public readonly record struct ExoticColor(byte R, byte G, byte B)
{
    /// <summary>Полностью чёрный цвет.</summary>
    public static ExoticColor Black => new(0, 0, 0);

    /// <summary>Полностью белый цвет.</summary>
    public static ExoticColor White => new(255, 255, 255);

    /// <summary>Возвращает цвет в виде шестнадцатеричной строки <c>#RRGGBB</c>.</summary>
    public string ToHex()
        => string.Create(CultureInfo.InvariantCulture, $"#{R:X2}{G:X2}{B:X2}");
}
