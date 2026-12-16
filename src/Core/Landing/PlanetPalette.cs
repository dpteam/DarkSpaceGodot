using System;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Landing;

/// <summary>Цвет в линейной/экранной палитре представления без зависимости от Godot (компоненты 0..1).</summary>
/// <param name="R">Красный канал.</param>
/// <param name="G">Зелёный канал.</param>
/// <param name="B">Синий канал.</param>
public readonly record struct RgbColor(float R, float G, float B)
{
    /// <summary>Чёрный цвет.</summary>
    public static RgbColor Black => new(0.0f, 0.0f, 0.0f);

    /// <summary>Белый цвет.</summary>
    public static RgbColor White => new(1.0f, 1.0f, 1.0f);

    /// <summary>Линейная интерполяция цветов (t клампится в [0, 1]).</summary>
    /// <param name="other">Второй цвет.</param>
    /// <param name="t">Доля второго цвета.</param>
    public RgbColor Lerp(RgbColor other, float t)
    {
        float k = Math.Clamp(t, 0.0f, 1.0f);
        return new RgbColor(
            R + ((other.R - R) * k),
            G + ((other.G - G) * k),
            B + ((other.B - B) * k));
    }

    /// <summary>Затемняет цвет к чёрному на долю <paramref name="amount"/>.</summary>
    /// <param name="amount">Доля затемнения [0, 1].</param>
    public RgbColor Darkened(float amount) => Lerp(Black, amount);

    /// <summary>Осветляет цвет к белому на долю <paramref name="amount"/>.</summary>
    /// <param name="amount">Доля осветления [0, 1].</param>
    public RgbColor Lightened(float amount) => Lerp(White, amount);

    /// <summary>Умножает каналы на коэффициент (для энергии свечения/света).</summary>
    /// <param name="scale">Множитель.</param>
    public RgbColor Scaled(float scale) => new(R * scale, G * scale, B * scale);
}

/// <summary>
/// Единая процедурная палитра планеты (без Godot): один источник истины для 3D-сферы в полёте,
/// шейдера снижения, биомного пейзажа касания и 3D-сцены поверхности.
/// </summary>
/// <param name="Deep">Глубокий/низкий тон (океан, тёмные низины).</param>
/// <param name="Land">Основной тон суши/поверхности.</param>
/// <param name="High">Светлый тон (вершины, лёд, облака).</param>
/// <param name="Atmosphere">Цвет атмосферы/дымки.</param>
/// <param name="HasWater">Есть ли на планете вода.</param>
/// <param name="GasBands">Полосы газового гиганта.</param>
/// <param name="SeaLevel">Уровень моря [0, 1].</param>
/// <param name="Clouds">Плотность облаков [0, 1].</param>
/// <param name="Emissive">Сила собственного свечения [0, 1].</param>
/// <param name="EmissiveColor">Цвет собственного свечения.</param>
/// <remarks>
/// Цвета палитры остаются функцией только типа планеты (исторические константы). Детерминированная
/// химия атмосферы добавляется отдельным слотом <see cref="AtmosphereLook"/> через
/// <see cref="PlanetPalettes.WithAtmosphere(PlanetType, ulong)"/>; <see cref="PlanetPalettes.For(PlanetType)"/>
/// оставлен без изменений для совместимости палитр/сидов.
/// </remarks>
public readonly record struct PlanetPalette(
    RgbColor Deep,
    RgbColor Land,
    RgbColor High,
    RgbColor Atmosphere,
    bool HasWater,
    bool GasBands,
    float SeaLevel,
    float Clouds,
    float Emissive,
    RgbColor EmissiveColor)
{
    /// <summary>Детерминированная химия атмосферы планеты (состав, небо, облака, опасности) или пустое значение.</summary>
    public LandingAtmosphereLook AtmosphereLook { get; init; } = LandingAtmosphereLook.Empty;
}

/// <summary>
/// Детерминированные палитры типов планет. Значения совпадают с историческими константами
/// <c>PlanetVisuals.For</c>; сам <c>PlanetVisuals</c> теперь только конвертирует их в Godot <c>Color</c>.
/// </summary>
public static class PlanetPalettes
{
    /// <summary>Возвращает палитру для типа планеты. Чистая функция без сида и времени.</summary>
    /// <param name="type">Тип планеты.</param>
    public static PlanetPalette For(PlanetType type) => type switch
    {
        PlanetType.Rocky => new(
            new RgbColor(0.14f, 0.12f, 0.11f), new RgbColor(0.42f, 0.35f, 0.27f), new RgbColor(0.62f, 0.60f, 0.56f),
            new RgbColor(0.35f, 0.50f, 0.80f), false, false, 0.5f, 0.05f, 0.0f, RgbColor.Black),
        PlanetType.GasGiant => new(
            new RgbColor(0.30f, 0.20f, 0.12f), new RgbColor(0.78f, 0.62f, 0.40f), new RgbColor(0.92f, 0.86f, 0.72f),
            new RgbColor(0.70f, 0.50f, 0.30f), false, true, 0.5f, 0.12f, 0.0f, RgbColor.Black),
        PlanetType.Ice => new(
            new RgbColor(0.10f, 0.18f, 0.30f), new RgbColor(0.72f, 0.82f, 0.92f), new RgbColor(0.95f, 0.98f, 1.00f),
            new RgbColor(0.60f, 0.80f, 1.00f), false, false, 0.5f, 0.35f, 0.0f, RgbColor.Black),
        PlanetType.Oceanic => new(
            new RgbColor(0.01f, 0.08f, 0.25f), new RgbColor(0.10f, 0.45f, 0.20f), new RgbColor(0.75f, 0.80f, 0.65f),
            new RgbColor(0.25f, 0.60f, 1.00f), true, false, 0.62f, 0.30f, 0.0f, RgbColor.Black),
        PlanetType.Volcanic => new(
            new RgbColor(0.10f, 0.02f, 0.01f), new RgbColor(0.22f, 0.10f, 0.08f), new RgbColor(0.45f, 0.20f, 0.12f),
            new RgbColor(1.00f, 0.35f, 0.10f), false, false, 0.5f, 0.10f, 1.0f, new RgbColor(1.00f, 0.30f, 0.05f)),
        PlanetType.Toxic => new(
            new RgbColor(0.06f, 0.12f, 0.04f), new RgbColor(0.35f, 0.42f, 0.12f), new RgbColor(0.60f, 0.68f, 0.20f),
            new RgbColor(0.60f, 0.90f, 0.20f), false, false, 0.5f, 0.25f, 0.5f, new RgbColor(0.70f, 0.90f, 0.20f)),
        PlanetType.Radioactive => new(
            new RgbColor(0.04f, 0.10f, 0.04f), new RgbColor(0.15f, 0.28f, 0.10f), new RgbColor(0.35f, 0.55f, 0.18f),
            new RgbColor(0.50f, 1.00f, 0.30f), false, false, 0.5f, 0.12f, 0.8f, new RgbColor(0.50f, 1.00f, 0.25f)),
        PlanetType.Desert => new(
            new RgbColor(0.20f, 0.14f, 0.08f), new RgbColor(0.72f, 0.55f, 0.30f), new RgbColor(0.88f, 0.78f, 0.55f),
            new RgbColor(0.80f, 0.60f, 0.30f), false, false, 0.5f, 0.02f, 0.0f, RgbColor.Black),
        PlanetType.Jungle => new(
            new RgbColor(0.02f, 0.10f, 0.08f), new RgbColor(0.08f, 0.32f, 0.10f), new RgbColor(0.55f, 0.65f, 0.35f),
            new RgbColor(0.30f, 0.80f, 0.50f), true, false, 0.55f, 0.28f, 0.0f, RgbColor.Black),
        PlanetType.Exotic => new(
            new RgbColor(0.10f, 0.02f, 0.16f), new RgbColor(0.35f, 0.10f, 0.42f), new RgbColor(0.75f, 0.45f, 0.85f),
            new RgbColor(0.80f, 0.40f, 1.00f), false, false, 0.5f, 0.20f, 0.6f, new RgbColor(0.90f, 0.30f, 1.00f)),
        _ => new(
            new RgbColor(0.10f, 0.10f, 0.12f), new RgbColor(0.40f, 0.38f, 0.35f), new RgbColor(0.65f, 0.63f, 0.60f),
            new RgbColor(0.40f, 0.60f, 0.90f), false, false, 0.5f, 0.10f, 0.0f, RgbColor.Black),
    };

    /// <summary>
    /// Палитра типа планеты с детерминированным атмосферным паспортом от сида планеты.
    /// Цвета при этом те же, что у <see cref="For(PlanetType)"/>: химия добавляется аддитивно и не
    /// меняет исторические палитры/сиды визуала.
    /// </summary>
    /// <param name="type">Тип планеты.</param>
    /// <param name="planetSeed">Сид планеты.</param>
    /// <returns>Палитра планеты с заполненным <see cref="PlanetPalette.AtmosphereLook"/>.</returns>
    public static PlanetPalette WithAtmosphere(PlanetType type, ulong planetSeed)
        => For(type) with
        {
            AtmosphereLook = LandingAtmosphereLook.Generate(planetSeed, type, LandingVisualIdentity.BiomeFor(type)),
        };
}
