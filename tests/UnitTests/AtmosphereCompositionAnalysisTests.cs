using System;
using DarkSpace.Core.Atmosphere;
using DarkSpace.Core.Data;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты выводов из состава: цвет неба/облаков, опасности, фильтры, парник, радиация, вход.</summary>
public sealed class AtmosphereCompositionAnalysisTests
{
    private static AtmosphereEnvironment Preset(AtmospherePresetKind kind) => AtmosphereCompositionAnalyzer.AnalyzePreset(kind);

    [Fact]
    public void AllPresets_ProduceValidAnalysis()
    {
        foreach (AtmospherePresetKind kind in AtmospherePresets.AllPresets)
        {
            AtmospherePreset preset = AtmospherePresets.Get(kind);
            Assert.Equal(kind, preset.Kind);
            AtmosphereColumn column = preset.ToColumn();
            Assert.Equal(column, column.Clamped());

            AtmosphereEnvironment env = AtmosphereCompositionAnalyzer.Analyze(column, preset.PlanetType, preset.Kind, AtmosphereBiome.Auto);
            Assert.Equal(kind, env.Preset);
            Assert.Equal(preset.PlanetType, env.PlanetType);
            Assert.Equal(column, env.Column);

            if (!column.IsAirless)
            {
                Assert.Equal(1.0, env.Column.Composition.TotalMoleFraction, 9);
            }

            Assert.InRange(env.Optics.SkyColorZenith.R, 0.0, 1.0);
            Assert.InRange(env.Optics.SkyLuminance01, 0.0, 1.0);
            Assert.InRange(env.Toxicity.ToxicityIndex01, 0.0, 1.0);
            Assert.InRange(env.Toxicity.Corrosivity01, 0.0, 1.0);
            Assert.InRange(env.Toxicity.RespiratoryBurn01, 0.0, 1.0);
            Assert.InRange(env.Weather.StormIntensity01, 0.0, 1.0);
            Assert.InRange(env.Weather.LightningActivity01, 0.0, 1.0);
            Assert.InRange(env.Greenhouse.GreenhouseIndex01, 0.0, 1.0);
            Assert.InRange(env.Radiation.UltravioletAbsorption01, 0.0, 1.0);
            Assert.True(env.Weather.WindSpeedMps >= 0.0 && double.IsFinite(env.Weather.WindSpeedMps));
            Assert.True(env.Weather.GustWindMps >= env.Weather.WindSpeedMps);

            for (int i = 0; i < env.Clouds.Layers.Count; i++)
            {
                AtmosphereCloudLayer layer = env.Clouds.Layers[i];
                Assert.True(layer.TopAltitudeKm > layer.BaseAltitudeKm);
                Assert.InRange(layer.Density01, 0.0, 1.0);
                Assert.InRange(layer.Coverage01, 0.0, 1.0);
                Assert.True(layer.OpticalDepth >= 0.0);
                if (i > 0)
                {
                    Assert.True(env.Clouds.Layers[i - 1].BaseAltitudeKm <= layer.BaseAltitudeKm);
                }
            }

            Assert.Equal(env.Clouds.HasClouds, env.Clouds.Primary is not null);
            Assert.Equal(env.Clouds.Primary is null ? AtmosphereCloudType.None : env.Clouds.Primary!.Kind, env.Clouds.PrimaryKind);
        }
    }

    [Fact]
    public void Earthlike_HasBlueSky_WhiteWaterClouds_AndIsBreathable()
    {
        AtmosphereEnvironment env = Preset(AtmospherePresetKind.Earthlike);

        // Голубое небо и тёплый закат.
        Assert.True(env.Optics.SkyColorZenith.B > env.Optics.SkyColorZenith.R * 1.5, "Небо Земли должно быть голубым.");
        Assert.True(env.Optics.SkyColorZenith.B > env.Optics.SkyColorZenith.G);
        Assert.True(env.Optics.SunsetColor.R > env.Optics.SunsetColor.B);
        Assert.True(env.Optics.SkyLuminance01 > 0.4 && env.Optics.SkyLuminance01 < 0.85);
        Assert.InRange(env.Optics.VisibilityKm, 15.0, 120.0);
        Assert.True(env.Optics.RayleighOpticalDepthBlue > env.Optics.RayleighOpticalDepthGreen);
        Assert.True(env.Optics.RayleighOpticalDepthGreen > env.Optics.RayleighOpticalDepthRed);

        // Водные облака: почти белые, не перекрывают всё небо наглухо.
        Assert.Equal(AtmosphereCloudType.Water, env.Clouds.PrimaryKind);
        Assert.False(env.Clouds.IsOpaque);
        Assert.True(env.Clouds.PrimaryColor.R > 0.9 && env.Clouds.PrimaryColor.G > 0.9 && env.Clouds.PrimaryColor.B > 0.9);
        Assert.True(env.Clouds.PrimaryTopAltitudeKm > env.Clouds.PrimaryBaseAltitudeKm);

        // Водный дождь, без коррозии.
        Assert.Equal(AtmospherePrecipitationKind.WaterRain, env.Weather.Precipitation);
        Assert.True(env.Weather.PrecipitationReachesSurface);
        Assert.False(env.Weather.PrecipitationCorrosive);
        Assert.True(env.Weather.PrecipitationIntensity01 > 0.1);

        // Дыхание и защита.
        Assert.True(env.Toxicity.IsBreathable);
        Assert.True(env.IsBreathable);
        Assert.Equal(AtmosphereProtection.None, env.Toxicity.RequiredProtection);
        Assert.False(env.Toxicity.RequiresFilter);
        Assert.False(env.Toxicity.RequiresAirConverter);
        Assert.False(env.Toxicity.RequiresSealedSuit);
        Assert.True(env.Toxicity.SupportsAirConverter);
        Assert.Equal(AtmosphereToxicityClass.Safe, env.Toxicity.ToxicityClass);
        Assert.True(env.Toxicity.ToxicityIndex01 < 0.01);
        Assert.True(env.Toxicity.Corrosivity01 < 0.01);
        Assert.InRange(env.Toxicity.OxygenPartialPressureKPa, 19.0, 23.0);
        Assert.InRange(env.Toxicity.CarbonDioxidePartialPressureKPa, 0.02, 0.06);

        // Пригодность для жизни.
        Assert.True(env.Habitability.HumanBreathable);
        Assert.Equal(AtmosphereHabitabilityClass.Habitable, env.Habitability.Class);
        Assert.True(env.Habitability.HabitabilityScore01 > 0.9);
        Assert.True(env.Habitability.AerobicLifeScore01 > 0.9);
        Assert.True(env.Habitability.PhotosynthesisScore01 > 0.9);

        // Умеренный парниковый эффект и защита от УФ.
        Assert.InRange(env.Greenhouse.GreenhouseDeltaTK, 20.0, 45.0);
        Assert.Equal(AtmosphereGreenhouseClass.Moderate, env.Greenhouse.GreenhouseClass);
        Assert.InRange(env.Greenhouse.EffectiveRadiatingTemperatureK, 250.0, 262.0);
        Assert.True(env.Radiation.UltravioletAbsorption01 > 0.85);
        Assert.InRange(env.Radiation.SurfaceRadiationTransmission01, 0.2, 0.4);

        // Эталонный вход: умеренный нагрев.
        Assert.InRange(env.Entry.EntryHeatCoefficient, 1.7e-4, 2.2e-4);
        Assert.InRange(env.Entry.HeatingSeverity01, 0.03, 0.2);
        Assert.InRange(env.Entry.RelativeDensityToEarth, 0.95, 1.05);
    }

    [Fact]
    public void VenusianAcid_HasOpaqueYellowWhiteSulfuricClouds_AcidRain_AndLethalHazards()
    {
        AtmosphereEnvironment env = Preset(AtmospherePresetKind.VenusianAcid);

        Assert.Equal(AtmosphereCloudType.SulfuricAcid, env.Clouds.PrimaryKind);
        Assert.True(env.Clouds.IsOpaque);
        Assert.True(env.Clouds.PrimaryCoverage01 > 0.9);
        Assert.True(env.Clouds.PrimaryDensity01 > 0.9);
        AtmosphereColor cloud = env.Clouds.PrimaryColor;
        Assert.True(cloud.R > 0.9 && cloud.G > 0.85 && cloud.B > 0.6, "Кислотные облака Венеры должны быть жёлто-белыми.");
        Assert.True(cloud.R > cloud.B + 0.1);
        Assert.InRange(env.Clouds.PrimaryBaseAltitudeKm, 30.0, 60.0);
        Assert.InRange(env.Clouds.PrimaryTopAltitudeKm, 55.0, 90.0);

        // Плотная жёлто-белая дымка, небо тёплое, видимость мала.
        Assert.True(env.Optics.HazeOpticalDepth > 5.0);
        Assert.True(env.Optics.GasHazeOpticalDepth > 5.0);
        Assert.True(env.Optics.SkyColorZenith.R > 0.85);
        Assert.True(env.Optics.SkyColorZenith.G > 0.75);
        Assert.True(env.Optics.SkyColorZenith.R > env.Optics.SkyColorZenith.B + 0.15);
        Assert.True(env.Optics.SunDimming01 > 0.9);
        Assert.True(env.Optics.VisibilityKm < 1.0);

        // Кислотный дождь испаряется, не долетая до раскалённой поверхности.
        Assert.Equal(AtmospherePrecipitationKind.AcidRain, env.Weather.Precipitation);
        Assert.True(env.Weather.PrecipitationCorrosive);
        Assert.False(env.Weather.PrecipitationReachesSurface);
        Assert.True(env.Weather.PrecipitationIntensity01 > 0.5);
        Assert.True(env.Weather.LightningActivity01 > 0.4);

        // Смертельная токсичная среда: кислотный фильтр, антикоррозийная защита, конвертер и герметичный скафандр.
        Assert.False(env.Toxicity.IsBreathable);
        Assert.Equal(AtmosphereToxicityClass.Lethal, env.Toxicity.ToxicityClass);
        Assert.True(env.Toxicity.ToxicityIndex01 > 0.9);
        Assert.True(env.Toxicity.Corrosivity01 > 0.9);
        Assert.True(env.Toxicity.RespiratoryBurn01 > 0.9);
        Assert.True(env.Toxicity.RequiresFilter);
        Assert.True(env.Toxicity.RequiresAcidFilter);
        Assert.True(env.Toxicity.RequiresCorrosionProtection);
        Assert.True(env.Toxicity.RequiresAirConverter);
        Assert.True(env.Toxicity.RequiresSealedSuit);
        Assert.Equal(
            AtmosphereProtection.AcidFilter | AtmosphereProtection.CorrosionProtection | AtmosphereProtection.AirConverter | AtmosphereProtection.SealedSuit,
            env.Toxicity.RequiredProtection);
        Assert.False(env.Habitability.HumanBreathable);
        Assert.Equal(AtmosphereHabitabilityClass.Uninhabitable, env.Habitability.Class);

        // Неуправляемый парниковый эффект и экстремальный нагрев входа.
        Assert.True(env.Greenhouse.GreenhouseDeltaTK > 400.0);
        Assert.Equal(AtmosphereGreenhouseClass.Runaway, env.Greenhouse.GreenhouseClass);
        Assert.True(env.Greenhouse.GreenhouseIndex01 > 0.6);
        Assert.True(env.Entry.HeatingSeverity01 > 0.9);
        Assert.True(env.Entry.RelativeDensityToEarth > 20.0);
    }

    [Fact]
    public void TitanMethane_HasMethaneClouds_OrangeSky_AndNeedsFilterAndConverter()
    {
        AtmosphereEnvironment env = Preset(AtmospherePresetKind.TitanMethane);

        Assert.Equal(AtmosphereCloudType.Methane, env.Clouds.PrimaryKind);
        Assert.True(env.Clouds.ContainsKind(AtmosphereCloudType.PhotochemicalHaze));
        Assert.InRange(env.Clouds.Layers.Count, 2, 2);
        Assert.True(env.Clouds.PrimaryColor.R > env.Clouds.PrimaryColor.B);
        Assert.True(env.Clouds.PrimaryTopAltitudeKm > env.Clouds.PrimaryBaseAltitudeKm);

        // Оранжевое небо Титана: R > G > B.
        AtmosphereColor sky = env.Optics.SkyColorZenith;
        Assert.True(sky.R > 0.7, "Небо Титана должно быть ярким оранжевым.");
        Assert.True(sky.R > sky.G && sky.G > sky.B, "Небо Титана должно быть оранжевым (R > G > B).");
        Assert.True(sky.B < 0.55);
        Assert.True(env.Optics.GasHazeOpticalDepth > 1.0);
        Assert.True(env.Optics.SunDimming01 > 0.7);

        Assert.Equal(AtmospherePrecipitationKind.MethaneRain, env.Weather.Precipitation);
        Assert.True(env.Weather.PrecipitationReachesSurface);
        Assert.False(env.Weather.PrecipitationCorrosive);
        Assert.True(env.Weather.PrecipitationIntensity01 > 0.3);
        Assert.True(env.Weather.LightningActivity01 > 0.3);
        Assert.True(env.Weather.StormIntensity01 > 0.25);

        // Кислорода нет, атмосфера асфиксиантна и содержит раздражающую дымку.
        Assert.False(env.Toxicity.IsBreathable);
        Assert.True(env.Toxicity.OxygenPartialPressureKPa < 0.01);
        Assert.True(env.Toxicity.RequiresAirConverter);
        Assert.True(env.Toxicity.RequiresParticulateFilter);
        Assert.False(env.Toxicity.RequiresAcidFilter);
        Assert.Equal(
            AtmosphereProtection.AirConverter | AtmosphereProtection.ParticulateFilter,
            env.Toxicity.RequiredProtection);
        Assert.Equal(AtmosphereToxicityClass.Irritant, env.Toxicity.ToxicityClass);
        Assert.True(env.Toxicity.ToxicityIndex01 > 0.05 && env.Toxicity.ToxicityIndex01 < 0.5);
        Assert.False(env.Habitability.HumanBreathable);
        Assert.NotEqual(AtmosphereHabitabilityClass.Habitable, env.Habitability.Class);

        // Слабый парниковый эффект (метан+водород), экранирование радиации плотной атмосферой.
        Assert.InRange(env.Greenhouse.GreenhouseDeltaTK, 5.0, 20.0);
        Assert.Equal(AtmosphereGreenhouseClass.Weak, env.Greenhouse.GreenhouseClass);
        Assert.True(env.Radiation.ShieldingIndex01 > 0.9);
        Assert.True(env.Radiation.UltravioletAbsorption01 > 0.8);
        Assert.True(env.Entry.HeatingSeverity01 > 0.1 && env.Entry.HeatingSeverity01 < 0.5);
    }

    [Fact]
    public void ThinMartian_HasDustAndIceClouds_ThinDustySky_LowGreenhouse_AndSealedSuitWithFilter()
    {
        AtmosphereEnvironment env = Preset(AtmospherePresetKind.ThinMartian);

        Assert.Equal(AtmosphereCloudType.Dust, env.Clouds.PrimaryKind);
        Assert.True(env.Clouds.ContainsKind(AtmosphereCloudType.IceCirrus));
        Assert.False(env.Clouds.IsOpaque);
        AtmosphereColor sky = env.Optics.SkyColorZenith;
        Assert.True(sky.R > 0.55, "Пыльное небо Марса должно быть охристо-тёплым.");
        Assert.True(sky.R > sky.G && sky.G > sky.B, "Пыльное небо Марса: R > G > B.");
        Assert.True(env.Optics.GasHazeOpticalDepth > 0.1);
        Assert.True(env.Optics.VisibilityKm < 30.0);

        Assert.Equal(AtmospherePrecipitationKind.Snow, env.Weather.Precipitation);
        Assert.False(env.Weather.PrecipitationCorrosive);
        Assert.True(env.Weather.DustStormRisk01 > 0.3);
        Assert.True(env.Weather.LightningActivity01 < 0.2);

        Assert.False(env.Toxicity.IsBreathable);
        Assert.True(env.Toxicity.OxygenPartialPressureKPa < 0.01);
        Assert.True(env.Toxicity.RequiresSealedSuit);
        Assert.True(env.Toxicity.RequiresParticulateFilter);
        Assert.False(env.Toxicity.RequiresAirConverter);
        Assert.False(env.Toxicity.RequiresAcidFilter);
        Assert.Equal(
            AtmosphereProtection.SealedSuit | AtmosphereProtection.ParticulateFilter,
            env.Toxicity.RequiredProtection);
        Assert.True(env.Toxicity.ToxicityIndex01 < 0.05);
        Assert.Equal(AtmosphereToxicityClass.Irritant, env.Toxicity.ToxicityClass);

        Assert.InRange(env.Greenhouse.GreenhouseDeltaTK, 2.0, 12.0);
        Assert.True(env.Greenhouse.GreenhouseDeltaTK < 12.0);
        Assert.True(env.Radiation.SurfaceRadiationTransmission01 > 0.9);
        Assert.True(env.Radiation.UltravioletAbsorption01 < 0.6);
        Assert.True(env.Entry.HeatingSeverity01 < 0.02);
        Assert.True(env.Entry.RelativeHeatingToEarth < 0.1);
    }

    [Fact]
    public void GasGiant_HasAmmoniaAndDeepWaterClouds_NoSolidSurface_AndSevereStorms()
    {
        AtmosphereEnvironment env = Preset(AtmospherePresetKind.GasGiant);
        AtmosphereColumn column = env.Column;

        Assert.False(column.HasSolidSurface);
        Assert.Equal(2, env.Clouds.Layers.Count);
        Assert.Equal(AtmosphereCloudType.Ammonia, env.Clouds.PrimaryKind);
        AtmosphereCloudLayer? water = env.Clouds.FindLayer(AtmosphereCloudType.Water);
        Assert.NotNull(water);
        Assert.True(water!.BaseAltitudeKm < 0.0, "Глубинный водный слой газового гиганта лежит ниже уровня 1 бар.");
        Assert.True(water.BaseAltitudeKm < env.Clouds.PrimaryBaseAltitudeKm);
        Assert.True(env.Clouds.PrimaryColor.G > 0.7);

        Assert.False(env.Toxicity.IsBreathable);
        Assert.Equal(AtmosphereToxicityClass.Lethal, env.Toxicity.ToxicityClass);
        Assert.True(env.Toxicity.RequiresAirConverter);
        Assert.True(env.Toxicity.RequiresAcidFilter);
        Assert.True(env.Toxicity.RequiresCorrosionProtection);
        Assert.True(env.Toxicity.RequiresSealedSuit);

        Assert.True(env.Weather.LightningActivity01 > 0.7);
        Assert.True(env.Weather.StormIntensity01 > 0.6);
        Assert.True(env.Weather.WindSpeedMps > 10.0);
        Assert.True(env.Weather.GustWindMps > env.Weather.WindSpeedMps);
        Assert.InRange(env.Greenhouse.GreenhouseDeltaTK, 3.0, 15.0);
        Assert.Equal(AtmosphereGreenhouseClass.Weak, env.Greenhouse.GreenhouseClass);

        // На опорном уровне 1 бар плотность ниже земной; вход мягче земного, но сжатие/штормы опасны.
        Assert.True(env.Entry.RelativeDensityToEarth < 1.0);
        Assert.True(env.Entry.HeatingSeverity01 < 0.05);
        AtmosphereEnvironment earth = Preset(AtmospherePresetKind.Earthlike);
        Assert.True(env.Entry.HeatingSeverity01 < earth.Entry.HeatingSeverity01);
    }

    [Fact]
    public void Volcanic_HasAshAndDarkSky_AshFall_AndAllProtection()
    {
        AtmosphereEnvironment env = Preset(AtmospherePresetKind.Volcanic);

        Assert.Equal(AtmosphereCloudType.VolcanicAsh, env.Clouds.PrimaryKind);
        Assert.True(env.Clouds.ContainsKind(AtmosphereCloudType.PhotochemicalHaze));
        Assert.True(env.Clouds.IsOpaque);
        Assert.Equal(AtmospherePrecipitationKind.AshFall, env.Weather.Precipitation);
        Assert.True(env.Weather.PrecipitationReachesSurface);
        Assert.True(env.Weather.LightningActivity01 > 0.7);
        Assert.True(env.Weather.DustStormRisk01 > 0.3);

        AtmosphereEnvironment earth = Preset(AtmospherePresetKind.Earthlike);
        Assert.True(env.Optics.SkyLuminance01 < earth.Optics.SkyLuminance01, "Небо вулканического мира должно быть мрачнее земного.");
        Assert.True(env.Optics.SkyLuminance01 < 0.5);
        Assert.True(env.Optics.SunDimming01 > 0.8);
        Assert.True(env.Optics.VisibilityKm < 2.0);

        Assert.Equal(AtmosphereToxicityClass.Lethal, env.Toxicity.ToxicityClass);
        Assert.True(env.Toxicity.ToxicityIndex01 > 0.9);
        Assert.True(env.Toxicity.Corrosivity01 > 0.9);
        Assert.True(env.Toxicity.RespiratoryBurn01 > 0.9);
        Assert.True(env.Toxicity.RequiresParticulateFilter);
        Assert.True(env.Toxicity.RequiresAcidFilter);
        Assert.True(env.Toxicity.RequiresCorrosionProtection);
        Assert.True(env.Toxicity.RequiresAirConverter);
        Assert.True(env.Toxicity.RequiresSealedSuit);
        Assert.Equal(
            AtmosphereProtection.ParticulateFilter | AtmosphereProtection.AcidFilter | AtmosphereProtection.CorrosionProtection
                | AtmosphereProtection.AirConverter | AtmosphereProtection.SealedSuit,
            env.Toxicity.RequiredProtection);

        Assert.True(env.Greenhouse.GreenhouseDeltaTK > 300.0);
        Assert.Equal(AtmosphereGreenhouseClass.Runaway, env.Greenhouse.GreenhouseClass);
    }

    [Fact]
    public void ExoticWorlds_HaveExpectedCloudsSkiesAndHazards()
    {
        AtmosphereEnvironment chlorine = Preset(AtmospherePresetKind.ExoticChlorine);
        Assert.Equal(AtmosphereCloudType.PhotochemicalHaze, chlorine.Clouds.PrimaryKind);
        AtmosphereColor chlorineSky = chlorine.Optics.SkyColorZenith;
        Assert.True(chlorineSky.G > chlorineSky.R && chlorineSky.R > chlorineSky.B, "Хлорное небо должно быть жёлто-зелёным.");
        Assert.True(chlorineSky.G > chlorineSky.B * 1.4);
        Assert.Equal(AtmospherePrecipitationKind.AcidRain, chlorine.Weather.Precipitation);
        Assert.True(IsCorrosiveAcidRain(chlorine));
        Assert.Equal(AtmosphereToxicityClass.Lethal, chlorine.Toxicity.ToxicityClass);
        Assert.Equal(
            AtmosphereProtection.ParticulateFilter | AtmosphereProtection.AcidFilter | AtmosphereProtection.CorrosionProtection
                | AtmosphereProtection.AirConverter | AtmosphereProtection.SealedSuit,
            chlorine.Toxicity.RequiredProtection);
        Assert.True(chlorine.Greenhouse.GreenhouseDeltaTK > 150.0);

        AtmosphereEnvironment metal = Preset(AtmospherePresetKind.ExoticMetalVapor);
        Assert.Equal(AtmosphereCloudType.MetalSilicate, metal.Clouds.PrimaryKind);
        Assert.Equal(AtmospherePrecipitationKind.AshFall, metal.Weather.Precipitation);
        Assert.Equal(AtmosphereToxicityClass.Lethal, metal.Toxicity.ToxicityClass);
        Assert.True(metal.Toxicity.RequiresParticulateFilter);
        Assert.True(metal.Toxicity.RequiresSealedSuit);
        Assert.True(metal.Toxicity.RequiresAcidFilter);
        Assert.True(metal.Greenhouse.GreenhouseDeltaTK > 150.0);
        Assert.True(metal.Optics.SkyLuminance01 < Preset(AtmospherePresetKind.Earthlike).Optics.SkyLuminance01);

        AtmosphereEnvironment icy = Preset(AtmospherePresetKind.Icy);
        Assert.Equal(AtmosphereCloudType.IceCirrus, icy.Clouds.PrimaryKind);
        Assert.Equal(AtmospherePrecipitationKind.Snow, icy.Weather.Precipitation);
        Assert.Equal(AtmosphereProtection.SealedSuit, icy.Toxicity.RequiredProtection);
        Assert.False(icy.Toxicity.IsBreathable);
        Assert.Equal(AtmosphereGreenhouseClass.Negligible, icy.Greenhouse.GreenhouseClass);
        Assert.True(icy.Optics.VisibilityKm > 50.0);
        Assert.True(icy.Entry.HeatingSeverity01 < 0.01);

        AtmosphereEnvironment radioactive = Preset(AtmospherePresetKind.Radioactive);
        Assert.Equal(AtmosphereCloudType.Dust, radioactive.Clouds.PrimaryKind);
        Assert.Equal(AtmosphereToxicityClass.Lethal, radioactive.Toxicity.ToxicityClass);
        Assert.True(radioactive.Toxicity.RequiresSealedSuit);
        Assert.True(radioactive.Toxicity.RequiresAirConverter);
        Assert.True(radioactive.Toxicity.RequiresParticulateFilter);
        Assert.True(radioactive.Weather.DustStormRisk01 > 0.1);
    }

    private static bool IsCorrosiveAcidRain(AtmosphereEnvironment env)
        => env.Weather.PrecipitationCorrosive && env.Weather.PrecipitationReachesSurface && env.Weather.PrecipitationIntensity01 > 0.3;

    [Fact]
    public void AirlessWorld_HasNoCloudsNoSkyNoEntryAndNeedsSealedSuit()
    {
        AtmosphereEnvironment env = Preset(AtmospherePresetKind.Airless);
        Assert.True(env.Column.IsAirless);
        Assert.False(env.HasAtmosphere);
        Assert.False(env.Clouds.HasClouds);
        Assert.Equal(AtmosphereCloudType.None, env.Clouds.PrimaryKind);
        Assert.Empty(env.Clouds.Layers);
        Assert.Equal(AtmosphereColor.Black, env.Optics.SkyColorZenith);
        Assert.Equal(AtmosphereColor.Black, env.Optics.SkyColorHorizon);
        Assert.Equal(AtmosphereColor.Black, env.Optics.SunsetColor);
        Assert.Equal(0.0, env.Optics.SkyLuminance01);
        Assert.Equal(0.0, env.Optics.SunDimming01);
        Assert.Equal(AtmosphereOptics.MaxVisibilityKm, env.Optics.VisibilityKm);
        Assert.Equal(0.0, env.Optics.RayleighOpticalDepthVisible);

        Assert.Equal(0.0, env.Entry.HeatingSeverity01);
        Assert.Equal(0.0, env.Entry.RelativeHeatingToEarth);
        Assert.Equal(0.0, env.Entry.EntryHeatCoefficient);
        Assert.Equal(0.0, env.Greenhouse.GreenhouseDeltaTK);
        Assert.Equal(AtmosphereGreenhouseClass.Negligible, env.Greenhouse.GreenhouseClass);
        Assert.Equal(0.0, env.Radiation.ShieldingIndex01);
        Assert.Equal(1.0, env.Radiation.SurfaceRadiationTransmission01);
        Assert.Equal(0.0, env.Radiation.UltravioletAbsorption01);
        Assert.Equal(AtmospherePrecipitationKind.None, env.Weather.Precipitation);
        Assert.Equal(0.0, env.Weather.WindSpeedMps);
        Assert.Equal(0.0, env.Weather.StormIntensity01);

        Assert.False(env.Toxicity.IsBreathable);
        Assert.Equal(AtmosphereProtection.SealedSuit, env.Toxicity.RequiredProtection);
        Assert.False(env.Toxicity.RequiresAirConverter);
        Assert.Equal(AtmosphereHabitabilityClass.Uninhabitable, env.Habitability.Class);
        Assert.Equal(0.0, env.Habitability.HabitabilityScore01);
    }

    [Fact]
    public void CrossPresetOrders_HoldForGreenhouseEntryRadiationAndToxicity()
    {
        AtmosphereEnvironment airless = Preset(AtmospherePresetKind.Airless);
        AtmosphereEnvironment icy = Preset(AtmospherePresetKind.Icy);
        AtmosphereEnvironment mars = Preset(AtmospherePresetKind.ThinMartian);
        AtmosphereEnvironment earth = Preset(AtmospherePresetKind.Earthlike);
        AtmosphereEnvironment titan = Preset(AtmospherePresetKind.TitanMethane);
        AtmosphereEnvironment venus = Preset(AtmospherePresetKind.VenusianAcid);
        AtmosphereEnvironment volcanic = Preset(AtmospherePresetKind.Volcanic);
        AtmosphereEnvironment giant = Preset(AtmospherePresetKind.GasGiant);

        // Парниковый эффект: Венера > Вулкан > Земля > Титан > Марс > Лёд.
        Assert.True(venus.Greenhouse.GreenhouseDeltaTK > volcanic.Greenhouse.GreenhouseDeltaTK);
        Assert.True(volcanic.Greenhouse.GreenhouseDeltaTK > earth.Greenhouse.GreenhouseDeltaTK);
        Assert.True(earth.Greenhouse.GreenhouseDeltaTK > titan.Greenhouse.GreenhouseDeltaTK);
        Assert.True(titan.Greenhouse.GreenhouseDeltaTK > mars.Greenhouse.GreenhouseDeltaTK);
        Assert.True(mars.Greenhouse.GreenhouseDeltaTK > icy.Greenhouse.GreenhouseDeltaTK);
        Assert.True(giant.Greenhouse.GreenhouseDeltaTK > mars.Greenhouse.GreenhouseDeltaTK);

        // Вход: Венера > Земля > Марс; безвоздушный — ноль; лёд мягче Марса.
        Assert.True(venus.Entry.HeatingSeverity01 > earth.Entry.HeatingSeverity01);
        Assert.True(earth.Entry.HeatingSeverity01 > mars.Entry.HeatingSeverity01);
        Assert.True(mars.Entry.HeatingSeverity01 > icy.Entry.HeatingSeverity01);
        Assert.Equal(0.0, airless.Entry.HeatingSeverity01);
        Assert.True(venus.Entry.RelativeDragToEarth > earth.Entry.RelativeDragToEarth);
        Assert.True(earth.Entry.RelativeDragToEarth > mars.Entry.RelativeDragToEarth);

        // Радиация: пропускание к поверхности Венера < Земля < Марс; УФ Земля > Марс.
        Assert.True(venus.Radiation.SurfaceRadiationTransmission01 < earth.Radiation.SurfaceRadiationTransmission01);
        Assert.True(earth.Radiation.SurfaceRadiationTransmission01 < mars.Radiation.SurfaceRadiationTransmission01);
        Assert.True(earth.Radiation.UltravioletAbsorption01 > mars.Radiation.UltravioletAbsorption01);
        Assert.True(venus.Radiation.ShieldingIndex01 > earth.Radiation.ShieldingIndex01);
        Assert.True(titan.Radiation.ShieldingIndex01 > earth.Radiation.ShieldingIndex01);

        // Токсичность: Земля безопасна, Венера/Вулкан/Хлор/Металл смертельны, Титан/Марс раздражают.
        Assert.Equal(AtmosphereToxicityClass.Safe, earth.Toxicity.ToxicityClass);
        Assert.Equal(AtmosphereToxicityClass.Lethal, venus.Toxicity.ToxicityClass);
        Assert.Equal(AtmosphereToxicityClass.Lethal, volcanic.Toxicity.ToxicityClass);
        Assert.Equal(AtmosphereToxicityClass.Lethal, giant.Toxicity.ToxicityClass);
        Assert.Equal(AtmosphereToxicityClass.Irritant, titan.Toxicity.ToxicityClass);
        Assert.Equal(AtmosphereToxicityClass.Irritant, mars.Toxicity.ToxicityClass);
        Assert.Equal(AtmosphereToxicityClass.Safe, airless.Toxicity.ToxicityClass);

        // Небо: Венера/Титан тёплые, Земля голубая; облака у всех разные.
        Assert.True(venus.Optics.SkyColorZenith.R > venus.Optics.SkyColorZenith.B);
        Assert.True(titan.Optics.SkyColorZenith.R > titan.Optics.SkyColorZenith.B);
        Assert.True(earth.Optics.SkyColorZenith.B > earth.Optics.SkyColorZenith.R);
        Assert.Equal(AtmosphereCloudType.SulfuricAcid, venus.Clouds.PrimaryKind);
        Assert.Equal(AtmosphereCloudType.Water, earth.Clouds.PrimaryKind);
        Assert.Equal(AtmosphereCloudType.Methane, titan.Clouds.PrimaryKind);
        Assert.Equal(AtmosphereCloudType.Ammonia, giant.Clouds.PrimaryKind);
        Assert.Equal(AtmosphereCloudType.VolcanicAsh, volcanic.Clouds.PrimaryKind);
        Assert.Equal(AtmosphereCloudType.Dust, mars.Clouds.PrimaryKind);
        Assert.NotEqual(venus.Clouds.PrimaryColor, earth.Clouds.PrimaryColor);
        Assert.NotEqual(titan.Clouds.PrimaryColor, earth.Clouds.PrimaryColor);
    }

    [Fact]
    public void Analyzer_RejectsInvalidArguments()
    {
        AtmosphereColumn earth = AtmospherePresets.Get(AtmospherePresetKind.Earthlike).ToColumn();
        Assert.Throws<ArgumentNullException>(() => AtmosphereCompositionAnalyzer.Analyze(null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => AtmosphereCompositionAnalyzer.Analyze(earth, (PlanetType)999));
        Assert.Throws<ArgumentOutOfRangeException>(() => AtmosphereCompositionAnalyzer.Analyze(earth, PlanetType.Oceanic, (AtmospherePresetKind)999));
        Assert.Throws<ArgumentOutOfRangeException>(() => AtmosphereCompositionAnalyzer.Analyze(earth, PlanetType.Oceanic, AtmospherePresetKind.Earthlike, (AtmosphereBiome)999));
        Assert.Throws<ArgumentOutOfRangeException>(() => AtmosphereCompositionAnalyzer.AnalyzePreset(AtmospherePresetKind.Custom));
        Assert.Throws<ArgumentOutOfRangeException>(() => AtmospherePresets.Get(AtmospherePresetKind.Custom));
        Assert.Throws<ArgumentOutOfRangeException>(() => AtmospherePresets.Get((AtmospherePresetKind)999));
        Assert.Throws<ArgumentNullException>(() => AtmosphereCloudModel.Derive(null!));
        Assert.Throws<ArgumentNullException>(() => AtmosphereOptics.Derive(null!));
        Assert.Throws<ArgumentNullException>(() => AtmosphereWeatherModel.Derive(null!));
        Assert.Throws<ArgumentNullException>(() => AtmosphereHazards.DeriveToxicity(null!));
        Assert.Throws<ArgumentNullException>(() => AtmosphereHazards.DeriveHabitability(null!));
        Assert.Throws<ArgumentNullException>(() => AtmosphereThermal.DeriveGreenhouse(null!));
        Assert.Throws<ArgumentNullException>(() => AtmosphereThermal.DeriveRadiation(null!));
        Assert.Throws<ArgumentNullException>(() => AtmosphereEntryModel.Derive(null!));
    }
}
