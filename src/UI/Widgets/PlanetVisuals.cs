using DarkSpace.Core.Data;
using DarkSpace.Core.Landing;
using Godot;

namespace DarkSpace.UI.Widgets;

/// <summary>
/// Процедурные визуальные характеристики планет и звёзд (цвета, размеры).
/// </summary>
/// <remarks>
/// Общий модуль для слоя представления: используется и фоном главного меню
/// (<c>shaders/planet_background.gdshader</c>), и 3D-картой системы.
/// Цвета не хранятся как ассеты — они выводятся из типа планеты/спектрального класса.
/// </remarks>
public static class PlanetVisuals
{
    /// <summary>Цветовая палитра планеты.</summary>
    public readonly record struct Palette(
        Color Deep,
        Color Land,
        Color High,
        Color Atmosphere,
        bool HasWater,
        bool GasBands,
        float SeaLevel,
        float Clouds,
        float Emissive,
        Color EmissiveColor);

    /// <summary>
    /// Возвращает палитру для типа планеты. Значения приходят из чистого ядра
    /// (<see cref="PlanetPalettes.For"/>), чтобы полёт, снижение и поверхность использовали один источник истины.
    /// </summary>
    public static Palette For(PlanetType type)
    {
        PlanetPalette palette = PlanetPalettes.For(type);
        return new Palette(
            ToColor(palette.Deep),
            ToColor(palette.Land),
            ToColor(palette.High),
            ToColor(palette.Atmosphere),
            palette.HasWater,
            palette.GasBands,
            palette.SeaLevel,
            palette.Clouds,
            palette.Emissive,
            ToColor(palette.EmissiveColor));
    }

    /// <summary>Конвертирует цвет ядра в Godot <see cref="Color"/> (sRGB-компоненты 1:1).</summary>
    /// <param name="color">Цвет из чистого ядра.</param>
    public static Color ToColor(RgbColor color) => new(color.R, color.G, color.B);

    /// <summary>Базовый цвет поверхности планеты (для 3D-сферы).</summary>
    public static Color BaseColor(PlanetType type) => For(type).Land;

    /// <summary>Радиус 3D-сферы планеты в условных единицах сцены.</summary>
    public static float Radius(PlanetType type) => type switch
    {
        PlanetType.GasGiant => 0.95f,
        PlanetType.Oceanic or PlanetType.Jungle => 0.55f,
        PlanetType.Volcanic or PlanetType.Desert => 0.5f,
        PlanetType.Exotic => 0.6f,
        _ => 0.45f,
    };

    /// <summary>Цвет и интенсивность свечения звезды по спектральному классу.</summary>
    public static (Color Color, float Energy) Star(SpectralClass spectral) => spectral switch
    {
        SpectralClass.O => (new Color(0.55f, 0.70f, 1.0f), 3.5f),
        SpectralClass.B => (new Color(0.65f, 0.78f, 1.0f), 3.0f),
        SpectralClass.A => (new Color(0.85f, 0.90f, 1.0f), 2.6f),
        SpectralClass.F => (new Color(1.0f, 0.97f, 0.90f), 2.2f),
        SpectralClass.G => (new Color(1.0f, 0.92f, 0.65f), 2.0f),
        SpectralClass.K => (new Color(1.0f, 0.75f, 0.45f), 1.7f),
        SpectralClass.M => (new Color(1.0f, 0.50f, 0.35f), 1.4f),
        SpectralClass.NeutronStar => (new Color(0.75f, 0.85f, 1.0f), 5.0f),
        SpectralClass.Binary => (new Color(1.0f, 0.90f, 0.70f), 2.5f),
        SpectralClass.BlackHole => (new Color(0.06f, 0.03f, 0.10f), 0.4f),
        _ => (new Color(1.0f, 1.0f, 1.0f), 2.0f),
    };
}
