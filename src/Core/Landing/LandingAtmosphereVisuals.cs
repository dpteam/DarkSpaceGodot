using System;
using DarkSpace.Core.Atmosphere;

namespace DarkSpace.Core.Landing;

/// <summary>
/// Адаптер «атмосферный паспорт → параметры шейдеров» для слоя представления посадки/поверхности.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="LandingAtmosphereLook"/> уже содержит цвет неба/горизонта/заката, дымку, облачный
/// слой, осадки, затенение и видимость, выведенные из состава. Здесь они один-в-один упаковываются
/// в <see cref="AtmosphereShaderLook"/>, чтобы небу/облакам/поверхности не приходилось пересчитывать
/// генератор атмосферы повторно.
/// </para>
/// <para>Чистая функция без Godot, времени и состояния; golden не затрагивает.</para>
/// </remarks>
public static class LandingAtmosphereVisuals
{
    /// <summary>
    /// Строит параметры шейдеров из атмосферного паспорта планеты.
    /// </summary>
    /// <param name="look">Атмосферный паспорт (может быть пустым/вакуумом).</param>
    /// <param name="tier">Тир качества визуала.</param>
    /// <returns>Детерминированный облик для шейдеров.</returns>
    public static AtmosphereShaderLook Derive(
        LandingAtmosphereLook look,
        AtmosphereVisualTier tier = AtmosphereVisualTier.High)
    {
        if (!look.HasAtmosphere)
        {
            return AtmosphereVisuals.Airless(tier);
        }

        AtmosphereVisualArchetype archetype = AtmosphereVisuals.ArchetypeFor(look.Preset, look.CloudKind);
        float hazeDensity = Clamp01((float)(1.0 - Math.Exp(-Math.Max(0.0, look.HazeOpticalDepth))));
        float rim = Clamp(
            0.30f + (0.85f * (1.0f - (float)Math.Exp(-0.6 * Math.Max(0.0, look.HazeOpticalDepth)))),
            0.2f,
            1.3f);
        float stars = Clamp01(1.0f - (1.9f * look.SkyLuminance01));
        if (archetype is AtmosphereVisualArchetype.Dusty
            or AtmosphereVisualArchetype.Volcanic
            or AtmosphereVisualArchetype.Acidic
            or AtmosphereVisualArchetype.MetalVapor)
        {
            stars *= 0.35f;
        }

        AtmosphereColor terminator = ToColor(look.Sunset);
        if (look.CloudKind is AtmosphereCloudType.Dust
            or AtmosphereCloudType.VolcanicAsh
            or AtmosphereCloudType.MetalSilicate
            or AtmosphereCloudType.PhotochemicalHaze)
        {
            terminator = terminator.Lerp(ToColor(look.CloudColor), 0.35);
        }

        return new AtmosphereShaderLook
        {
            Archetype = archetype,
            Tier = tier,
            SkyZenith = ToColor(look.SkyTop),
            SkyHorizon = ToColor(look.SkyHorizon),
            Terminator = terminator,
            Haze = ToColor(look.Haze),
            HazeDensity01 = hazeDensity,
            SunDimming01 = Clamp01(look.SunDimming01),
            StarVisibility01 = stars,
            CloudKind = look.CloudKind,
            CloudColor = ToColor(look.CloudColor),
            CloudCoverage01 = Clamp01(look.CloudCoverage01),
            CloudDensity01 = Clamp01(look.CloudDensity01),
            CloudOctaves = AtmosphereVisuals.CloudOctavesFor(tier),
            CloudDrift01 = DriftFor(archetype),
            Precipitation = look.Precipitation,
            PrecipitationColor = ToColor(look.PrecipitationColor),
            PrecipitationIntensity01 = Clamp01(look.PrecipitationIntensity01),
            PrecipitationReachesSurface01 = look.PrecipitationReachesSurface ? 1.0f : 0.3f,
            PlanetRimIntensity01 = rim,
            TerminatorStrength01 = Clamp(0.45f + (0.55f * look.SunDimming01), 0.2f, 1.0f),
            VisibilityKm = Clamp(look.VisibilityKm, 0.05f, AtmosphereVisuals.MaxVisibilityKm),
        };
    }

    private static float DriftFor(AtmosphereVisualArchetype archetype) => archetype switch
    {
        AtmosphereVisualArchetype.Airless => 0.0f,
        AtmosphereVisualArchetype.Dusty => 1.0f,
        AtmosphereVisualArchetype.Volcanic => 0.8f,
        AtmosphereVisualArchetype.Earthlike => 0.6f,
        AtmosphereVisualArchetype.Icy => 0.5f,
        AtmosphereVisualArchetype.Acidic => 0.35f,
        AtmosphereVisualArchetype.Methane => 0.30f,
        AtmosphereVisualArchetype.GasGiant => 0.25f,
        AtmosphereVisualArchetype.Chlorine => 0.55f,
        AtmosphereVisualArchetype.MetalVapor => 0.7f,
        AtmosphereVisualArchetype.Radioactive => 0.65f,
        _ => 0.5f,
    };

    private static AtmosphereColor ToColor(RgbColor color) => new(color.R, color.G, color.B);

    private static float Clamp01(float value) => float.IsFinite(value) ? Math.Clamp(value, 0.0f, 1.0f) : 0.0f;

    private static float Clamp(float value, float min, float max)
        => float.IsFinite(value) ? Math.Clamp(value, min, max) : min;
}