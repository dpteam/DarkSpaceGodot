using System;
using DarkSpace.Core.Atmosphere;
using DarkSpace.Core.Data;
using DarkSpace.Core.Landing;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты моста «состав атмосферы → параметры шейдеров»: маппинг архетипов, цвет дымки/терминатора,
/// облака/осадки кислотных, метановых и пылевых миров, тиры LowSpec и детерминизм.
/// Данные презентационные: снимок/digest/golden не участвуют.
/// </summary>
public sealed class AtmosphereVisualsTests
{
    private static AtmosphereEnvironment Preset(AtmospherePresetKind kind)
        => AtmosphereCompositionAnalyzer.AnalyzePreset(kind);

    [Theory]
    [InlineData(AtmospherePresetKind.Airless, AtmosphereVisualArchetype.Airless)]
    [InlineData(AtmospherePresetKind.VenusianAcid, AtmosphereVisualArchetype.Acidic)]
    [InlineData(AtmospherePresetKind.Earthlike, AtmosphereVisualArchetype.Earthlike)]
    [InlineData(AtmospherePresetKind.ThinMartian, AtmosphereVisualArchetype.Dusty)]
    [InlineData(AtmospherePresetKind.TitanMethane, AtmosphereVisualArchetype.Methane)]
    [InlineData(AtmospherePresetKind.Icy, AtmosphereVisualArchetype.Icy)]
    [InlineData(AtmospherePresetKind.Volcanic, AtmosphereVisualArchetype.Volcanic)]
    [InlineData(AtmospherePresetKind.GasGiant, AtmosphereVisualArchetype.GasGiant)]
    [InlineData(AtmospherePresetKind.ExoticChlorine, AtmosphereVisualArchetype.Chlorine)]
    [InlineData(AtmospherePresetKind.ExoticMetalVapor, AtmosphereVisualArchetype.MetalVapor)]
    [InlineData(AtmospherePresetKind.Radioactive, AtmosphereVisualArchetype.Radioactive)]
    public void Presets_MapToExpectedVisualArchetype(AtmospherePresetKind kind, AtmosphereVisualArchetype expected)
    {
        AtmosphereShaderLook look = AtmosphereVisuals.ForPreset(kind);

        Assert.Equal(expected, look.Archetype);
        Assert.Equal(expected, AtmosphereVisuals.Classify(Preset(kind)));
        Assert.Equal(kind == AtmospherePresetKind.Airless, look.IsAirless);
    }

    [Fact]
    public void AllPresets_ProduceValidShaderLook()
    {
        foreach (AtmospherePresetKind kind in AtmospherePresets.AllPresets)
        {
            AtmosphereShaderLook look = AtmosphereVisuals.ForPreset(kind);
            Assert.InRange(look.HazeDensity01, 0.0f, 1.0f);
            Assert.InRange(look.SunDimming01, 0.0f, 1.0f);
            Assert.InRange(look.StarVisibility01, 0.0f, 1.0f);
            Assert.InRange(look.CloudCoverage01, 0.0f, 1.0f);
            Assert.InRange(look.CloudDensity01, 0.0f, 1.0f);
            Assert.InRange(look.CloudDrift01, 0.0f, 1.0f);
            Assert.InRange(look.PrecipitationIntensity01, 0.0f, 1.0f);
            Assert.InRange(look.PrecipitationReachesSurface01, 0.0f, 1.0f);
            if (!look.IsAirless)
            {
                Assert.InRange(look.PlanetRimIntensity01, 0.2f, 1.3f);
            }
            else
            {
                Assert.Equal(0.0f, look.PlanetRimIntensity01);
            }

            Assert.InRange(look.TerminatorStrength01, 0.0f, 1.0f);
            Assert.InRange(look.VisibilityKm, 0.05f, AtmosphereVisuals.MaxVisibilityKm);
            Assert.InRange(look.CloudOctaves, 1, AtmosphereVisuals.HighCloudOctaves);
            Assert.Equal(look.HasClouds, look.CloudKind != AtmosphereCloudType.None && look.CloudCoverage01 > 0.01f);
        }
    }

    [Fact]
    public void AcidWorld_HasAcidCloudsWarmHazeAndPoorVisibility()
    {
        AtmosphereShaderLook look = AtmosphereVisuals.ForPreset(AtmospherePresetKind.VenusianAcid);

        Assert.Equal(AtmosphereCloudType.SulfuricAcid, look.CloudKind);
        Assert.True(look.HasClouds);
        Assert.True(look.CloudCoverage01 > 0.5f);
        Assert.True(look.HazeDensity01 > 0.5f);
        Assert.True(look.Haze.R > look.Haze.B, "Кислотная дымка Венеры должна быть тёплой (жёлто-белой).");
        Assert.True(look.VisibilityKm < 50.0f);
        Assert.True(look.StarVisibility01 < 0.2f, "Плотная пелена должна прятать звёзды.");
        Assert.True(look.PlanetRimIntensity01 >= 0.5f);
    }

    [Fact]
    public void MethaneWorld_HasOrangeHazeAndMethaneClouds()
    {
        AtmosphereShaderLook look = AtmosphereVisuals.ForPreset(AtmospherePresetKind.TitanMethane);

        Assert.Equal(AtmosphereVisualArchetype.Methane, look.Archetype);
        Assert.Equal(AtmosphereCloudType.Methane, look.CloudKind);
        Assert.True(look.Haze.R > look.Haze.B, "Метановая дымка Титана оранжевая, не голубая.");
        Assert.True(look.Terminator.R > look.Terminator.B);
        Assert.True(look.CloudDrift01 <= 0.35f, "Метановые облака дрейфуют медленно.");
    }

    [Fact]
    public void DustyWorld_HasOchreHazeAndMaskedStars()
    {
        AtmosphereShaderLook look = AtmosphereVisuals.ForPreset(AtmospherePresetKind.ThinMartian);

        Assert.Equal(AtmosphereVisualArchetype.Dusty, look.Archetype);
        Assert.Equal(AtmosphereCloudType.Dust, look.CloudKind);
        Assert.True(look.Haze.R > look.Haze.G, "Марсианская пыль даёт охристый горизонт.");
        Assert.True(look.Haze.G > look.Haze.B, "Пылевая дымка теплее, чем голубой рэлей.");
        Assert.True(look.StarVisibility01 < 0.2f);
        Assert.Equal(1.0f, look.CloudDrift01, 3);
    }

    [Fact]
    public void ChlorineWorld_ProducesYellowGreenHaze()
    {
        AtmosphereShaderLook look = AtmosphereVisuals.ForPreset(AtmospherePresetKind.ExoticChlorine);

        Assert.Equal(AtmosphereVisualArchetype.Chlorine, look.Archetype);
        Assert.True(look.Haze.G >= look.Haze.R, "Хлорная дымка желто-зелёная: зелёный канал ведущий.");
        Assert.True(look.Haze.G > look.Haze.B);
    }

    [Fact]
    public void Airless_IsEmptySkyWithFullStars()
    {
        AtmosphereShaderLook look = AtmosphereVisuals.ForPreset(AtmospherePresetKind.Airless);

        Assert.True(look.IsAirless);
        Assert.False(look.HasClouds);
        Assert.False(look.HasPrecipitation);
        Assert.Equal(0.0f, look.HazeDensity01);
        Assert.Equal(1.0f, look.StarVisibility01);
        Assert.Equal(AtmosphereColor.Black, look.SkyZenith);
        Assert.Equal(AtmosphereVisuals.MaxVisibilityKm, look.VisibilityKm);
        Assert.Equal(0.0f, look.PlanetRimIntensity01);
    }

    [Fact]
    public void Tiers_ChangeOnlyCloudOctaves()
    {
        foreach (AtmospherePresetKind kind in AtmospherePresets.AllPresets)
        {
            AtmosphereEnvironment environment = Preset(kind);
            AtmosphereShaderLook low = AtmosphereVisuals.Derive(environment, AtmosphereVisualTier.Low);
            AtmosphereShaderLook medium = AtmosphereVisuals.Derive(environment, AtmosphereVisualTier.Medium);
            AtmosphereShaderLook high = AtmosphereVisuals.Derive(environment, AtmosphereVisualTier.High);

            Assert.Equal(AtmosphereVisuals.LowCloudOctaves, low.CloudOctaves);
            Assert.Equal(AtmosphereVisuals.MediumCloudOctaves, medium.CloudOctaves);
            Assert.Equal(AtmosphereVisuals.HighCloudOctaves, high.CloudOctaves);

            // Цвета, плотности и осадки не зависят от тира качества.
            Assert.Equal(high.SkyZenith, low.SkyZenith);
            Assert.Equal(high.SkyHorizon, low.SkyHorizon);
            Assert.Equal(high.Haze, low.Haze);
            Assert.Equal(high.CloudColor, low.CloudColor);
            Assert.Equal(high.CloudCoverage01, low.CloudCoverage01);
            Assert.Equal(high.CloudDensity01, low.CloudDensity01);
            Assert.Equal(high.Precipitation, low.Precipitation);
            Assert.Equal(high.PrecipitationIntensity01, low.PrecipitationIntensity01);
            Assert.Equal(high.PlanetRimIntensity01, low.PlanetRimIntensity01);
            Assert.Equal(high.VisibilityKm, low.VisibilityKm);
        }
    }

    [Theory]
    [InlineData(0, AtmosphereVisualTier.Low)]
    [InlineData(1, AtmosphereVisualTier.Low)]
    [InlineData(2, AtmosphereVisualTier.Medium)]
    [InlineData(3, AtmosphereVisualTier.High)]
    public void AtmosphereQualityMapsToTier(int quality, AtmosphereVisualTier expected)
    {
        Assert.Equal(expected, AtmosphereVisuals.TierFromAtmosphereQuality(quality));
    }

    [Fact]
    public void Derive_IsDeterministicFromPresetsAndSeeds()
    {
        foreach (AtmospherePresetKind kind in AtmospherePresets.AllPresets)
        {
            Assert.Equal(AtmosphereVisuals.ForPreset(kind), AtmosphereVisuals.ForPreset(kind));
        }

        foreach (PlanetType type in Enum.GetValues<PlanetType>())
        {
            AtmosphereBiome biome = AtmosphereBiome.Auto;
            AtmosphereShaderLook first = AtmosphereVisuals.ForPlanet(0x5EED1234UL, 0x77UL, type, biome);
            AtmosphereShaderLook second = AtmosphereVisuals.ForPlanet(0x5EED1234UL, 0x77UL, type, biome);
            Assert.Equal(first, second);
        }
    }

    [Fact]
    public void LandingAdapter_MatchesEnvironmentDerivation()
    {
        foreach (AtmospherePresetKind kind in AtmospherePresets.AllPresets)
        {
            AtmosphereEnvironment environment = Preset(kind);
            AtmosphereShaderLook direct = AtmosphereVisuals.Derive(environment);
            AtmosphereShaderLook viaLanding = LandingAtmosphereVisuals.Derive(
                LandingAtmosphereLook.FromEnvironment(environment));

            Assert.Equal(direct.Archetype, viaLanding.Archetype);
            Assert.Equal(direct.CloudKind, viaLanding.CloudKind);
            Assert.Equal(direct.Precipitation, viaLanding.Precipitation);
            AssertColorNear(direct.SkyZenith, viaLanding.SkyZenith);
            AssertColorNear(direct.SkyHorizon, viaLanding.SkyHorizon);
            AssertColorNear(direct.Haze, viaLanding.Haze);
            AssertColorNear(direct.CloudColor, viaLanding.CloudColor);
            Assert.Equal(direct.CloudOctaves, viaLanding.CloudOctaves);
            Assert.Equal(direct.HazeDensity01, viaLanding.HazeDensity01, 4);
            Assert.Equal(direct.CloudCoverage01, viaLanding.CloudCoverage01, 4);
            Assert.Equal(direct.CloudDensity01, viaLanding.CloudDensity01, 4);
            Assert.Equal(direct.PlanetRimIntensity01, viaLanding.PlanetRimIntensity01, 4);
            Assert.Equal(direct.VisibilityKm, viaLanding.VisibilityKm, 3);
        }
    }

    [Fact]
    public void EmptyLandingLook_ProducesAirlessLook()
    {
        AtmosphereShaderLook look = LandingAtmosphereVisuals.Derive(LandingAtmosphereLook.Empty);

        Assert.True(look.IsAirless);
        Assert.False(look.HasClouds);
        Assert.Equal(1.0f, look.StarVisibility01);
    }

    [Fact]
    public void InvalidArguments_Throw()
    {
        Assert.Throws<ArgumentNullException>(() => AtmosphereVisuals.Derive(null!));
        Assert.Throws<ArgumentNullException>(() => AtmosphereVisuals.Classify(null!));
    }

    private static void AssertColorNear(AtmosphereColor expected, AtmosphereColor actual)
    {
        Assert.Equal(expected.R, actual.R, 6);
        Assert.Equal(expected.G, actual.G, 6);
        Assert.Equal(expected.B, actual.B, 6);
    }
}