using DarkSpace.Core.Atmosphere;
using Godot;

namespace DarkSpace.Gameplay.Visuals;

/// <summary>
/// Переносит выведенный из состава атмосферы <see cref="AtmosphereShaderLook"/> в юниформы шейдеров
/// неба поверхности, диска планеты и атмосферной оболочки.
/// </summary>
/// <remarks>
/// <para>
/// Тонкий слой представления: не считает химию и не меняет снимок мира, только раскладывает готовые
/// значения ядра по именам юниформов (<c>surface_sky</c>, <c>seamless_planet</c>, <c>planet_atmosphere</c>).
/// </para>
/// <para>
/// Параметры, которых нет в конкретном шейдере, Godot молча игнорирует, поэтому один и тот же облик
/// можно применять к разным материалам без ветвлений.
/// </para>
/// </remarks>
public static class AtmosphereShaderBinding
{
    /// <summary>Доля дымки состава в цвете атмосферной оболочки (остальное — цвет ореола).</summary>
    public const float ShellHazeShare = 0.65f;

    /// <summary>Базовая сила ореола, если вызывающий не задал свою.</summary>
    public const float DefaultShellIntensity = 0.8f;

    /// <summary>Половина дымки состава в оболочке (полная сила залила бы кромку).</summary>
    public const float ShellHazeStrengthScale = 0.5f;

    /// <summary>Преобразует цвет ядра в Godot <see cref="Color"/> (sRGB 1:1).</summary>
    /// <param name="color">Цвет из чистого ядра.</param>
    /// <returns>Цвет Godot.</returns>
    public static Color ToColor(AtmosphereColor color)
        => new((float)color.R, (float)color.G, (float)color.B);

    /// <summary>Применяет химию атмосферы к небу поверхности (дымка, терминатор, облака, осадки).</summary>
    /// <param name="material">Материал <c>surface_sky.gdshader</c>.</param>
    /// <param name="look">Облик из состава атмосферы.</param>
    /// <param name="lowSpec">LowSpec-тир: режет плотность штрихов осадков и октавы.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="material"/> равен <see langword="null"/>.</exception>
    public static void ApplySurfaceSky(ShaderMaterial material, AtmosphereShaderLook look, bool lowSpec)
    {
        ArgumentNullException.ThrowIfNull(material);
        material.SetShaderParameter("haze_color", ToColor(look.Haze));
        material.SetShaderParameter("haze_strength", look.HazeDensity01);
        material.SetShaderParameter("terminator_color", ToColor(look.Terminator));
        material.SetShaderParameter("terminator_strength", look.TerminatorStrength01);
        material.SetShaderParameter("cloud_tint", ToColor(look.CloudColor));
        material.SetShaderParameter("cloud_density", look.HasClouds ? look.CloudDensity01 : 0.0f);
        material.SetShaderParameter("precip_tint", ToColor(look.PrecipitationColor));
        material.SetShaderParameter(
            "precip_strength",
            look.HasPrecipitation ? look.PrecipitationIntensity01 * look.PrecipitationReachesSurface01 : 0.0f);
        material.SetShaderParameter("precip_kind", (float)(int)look.Precipitation);
        material.SetShaderParameter("low_spec", lowSpec ? 1.0f : 0.0f);
    }

    /// <summary>Применяет химию атмосферы к диску планеты (цвет/плотность облаков, терминатор).</summary>
    /// <param name="material">Материал <c>seamless_planet.gdshader</c>.</param>
    /// <param name="look">Облик из состава атмосферы.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="material"/> равен <see langword="null"/>.</exception>
    public static void ApplyPlanetSurface(ShaderMaterial material, AtmosphereShaderLook look)
    {
        ArgumentNullException.ThrowIfNull(material);
        material.SetShaderParameter("cloud_color", ToColor(look.CloudColor));
        material.SetShaderParameter("cloud_density", look.HasClouds ? look.CloudDensity01 : 0.0f);
        material.SetShaderParameter("terminator_color", ToColor(look.Terminator));
        material.SetShaderParameter("terminator_strength", look.TerminatorStrength01);
    }

    /// <summary>
    /// Применяет химию атмосферы к аддитивной оболочке планеты: цвет ореола/дымки, закат и сила.
    /// </summary>
    /// <param name="material">Материал <c>planet_atmosphere.gdshader</c> или <c>seamless_atmosphere.gdshader</c>.</param>
    /// <param name="look">Облик из состава атмосферы.</param>
    /// <param name="baseIntensity">Базовая сила ореола (отрицательное значение — <see cref="DefaultShellIntensity"/>).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="material"/> равен <see langword="null"/>.</exception>
    public static void ApplyAtmosphereShell(
        ShaderMaterial material,
        AtmosphereShaderLook look,
        float baseIntensity = -1.0f)
    {
        ArgumentNullException.ThrowIfNull(material);
        float intensity = baseIntensity >= 0.0f ? baseIntensity : DefaultShellIntensity;
        Color rimColor = ToColor(look.Haze).Lerp(ToColor(look.SkyHorizon), 1.0f - ShellHazeShare);
        material.SetShaderParameter("atmosphere_color", rimColor);
        material.SetShaderParameter("sunset_color", ToColor(look.Terminator));
        material.SetShaderParameter("haze_color", ToColor(look.Haze));
        material.SetShaderParameter("haze_strength", look.HazeDensity01 * ShellHazeStrengthScale);
        material.SetShaderParameter("intensity", ShellIntensity(look, intensity));
        material.SetShaderParameter("density", PlanetDensity(look));
    }

    /// <summary>Итоговая сила ореола: базовая сила × вклад оптической толщи состава.</summary>
    /// <param name="look">Облик из состава атмосферы.</param>
    /// <param name="baseIntensity">Базовая сила.</param>
    /// <returns>Сила для юниформа <c>intensity</c>.</returns>
    public static float ShellIntensity(AtmosphereShaderLook look, float baseIntensity)
        => baseIntensity * (0.55f + (0.65f * look.PlanetRimIntensity01));

    /// <summary>Относительная плотность газа оболочки (для юниформа <c>density</c>).</summary>
    /// <param name="look">Облик из состава атмосферы.</param>
    /// <returns>Плотность 0.55…1.25; для вакуума — 0.</returns>
    public static float PlanetDensity(AtmosphereShaderLook look)
        => look.IsAirless ? 0.0f : 0.55f + (0.7f * look.HazeDensity01);
}