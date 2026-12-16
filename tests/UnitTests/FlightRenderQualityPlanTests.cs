using System;
using System.Collections.Generic;
using DarkSpace.Core.Seamless;
using DarkSpace.Core.UI;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты плана качества основного полёта: пресеты → числа сцены, LowSpec-минимумы,
/// отсутствие настроек (прежний вид), клампы и детерминизм.
/// </summary>
public sealed class FlightRenderQualityPlanTests
{
    [Fact]
    public void HighSchool_KeepsPreviousFlightLook()
    {
        FlightQualitySettings plan = FlightRenderQualityPlan.FromPreset(WorldQualityPreset.HighSchool, lowSpec: false);

        Assert.True(plan.SettingsAvailable);
        Assert.Equal(WorldQualityPreset.HighSchool, plan.Preset);
        Assert.Equal("High School", plan.PresetTitle);
        Assert.False(plan.LowSpec);
        Assert.Equal(100, plan.RenderScalePercent);
        Assert.Equal(1.0, plan.RenderScale, 12);
        Assert.Equal(120, plan.FpsLimit);
        Assert.Equal(2, plan.Shadows);
        Assert.Equal(2, plan.ShadowSplits);
        Assert.Equal(600.0f, plan.ShadowMaxDistance, 3);
        Assert.Equal(800, plan.StarCount);
        Assert.Equal(SeamlessQualityBinding.BaseStarDensity, plan.StarDensity, 6);
        Assert.Equal(SeamlessQualityBinding.DefaultDustCount, plan.DustParticles);
        Assert.Equal(48, plan.PlanetSegments);
        Assert.Equal(24, plan.PlanetRings);
        Assert.Equal(48, plan.AtmosphereSegments);
        Assert.Equal(24, plan.AtmosphereRings);
        Assert.Equal(48, plan.StationRingRings);
        Assert.Equal(12, plan.StationRingSegments);
        Assert.Equal(3, plan.PlanetOctaves);
        Assert.Equal(2, plan.OceanQuality);
        Assert.Equal(2, plan.CraterQuality);
        Assert.False(plan.LowSpecShaders);
        Assert.Equal(4, plan.StationBeacons);
        Assert.True(plan.ShowShipBlinkLights);
        Assert.False(plan.PowerSaving);
        Assert.Equal(1, plan.BackgroundUpdatePeriod);
    }

    [Fact]
    public void Potato_LowersRenderShadowsGeometryAndEffects()
    {
        FlightQualitySettings plan = FlightRenderQualityPlan.FromPreset(WorldQualityPreset.PotatoPc, lowSpec: false);

        Assert.Equal(50, plan.RenderScalePercent);
        Assert.Equal(0.5, plan.RenderScale, 12);
        Assert.Equal(30, plan.FpsLimit);
        Assert.Equal(0, plan.Shadows);
        Assert.Equal(0, plan.ShadowSplits);
        Assert.Equal(0.0f, plan.ShadowMaxDistance, 3);
        Assert.Equal(24, plan.PlanetSegments);
        Assert.Equal(12, plan.PlanetRings);
        Assert.Equal(24, plan.AtmosphereSegments);
        Assert.Equal(12, plan.AtmosphereRings);
        Assert.Equal(24, plan.StationRingRings);
        Assert.Equal(8, plan.StationRingSegments);
        Assert.Equal(0, plan.DustParticles);
        Assert.Equal(0, plan.StationBeacons);
        Assert.False(plan.ShowShipBlinkLights);
        Assert.Equal(100, plan.StarCount);
        Assert.Equal(0.006875, plan.StarDensity, 6);
        Assert.True(plan.LowSpecShaders);
        Assert.Equal(2, plan.PlanetOctaves);
        Assert.Equal(0, plan.OceanQuality);
        Assert.Equal(1, plan.CraterQuality);
    }

    [Fact]
    public void Quantum_RaisesEverythingToMaximum()
    {
        FlightQualitySettings plan = FlightRenderQualityPlan.FromPreset(WorldQualityPreset.DptQuantumPc2, lowSpec: false);

        Assert.Equal(100, plan.RenderScalePercent);
        Assert.Equal(0, plan.FpsLimit);
        Assert.Equal(3, plan.Shadows);
        Assert.Equal(4, plan.ShadowSplits);
        Assert.Equal(1500.0f, plan.ShadowMaxDistance, 3);
        Assert.Equal(2000, plan.StarCount);
        Assert.Equal(0.1375, plan.StarDensity, 6);
        Assert.Equal(FlightQualitySettings.MaxDustParticles, plan.DustParticles);
        Assert.Equal(48, plan.PlanetSegments);
        Assert.Equal(56, plan.AtmosphereSegments);
        Assert.Equal(28, plan.AtmosphereRings);
        Assert.Equal(4, plan.PlanetOctaves);
        Assert.Equal(2, plan.OceanQuality);
        Assert.Equal(3, plan.CraterQuality);
        Assert.Equal(4, plan.StationBeacons);
        Assert.False(plan.LowSpecShaders);
    }

    [Theory]
    [InlineData(WorldQualityPreset.PotatoPc, 50, 30, 0, 100, 0, 0, 24, 24)]
    [InlineData(WorldQualityPreset.IlyaAnbernic, 50, 30, 0, 150, 0, 0, 24, 24)]
    [InlineData(WorldQualityPreset.Easy, 70, 60, 1, 250, 300, 1, 32, 32)]
    [InlineData(WorldQualityPreset.Gadalka, 80, 60, 1, 400, 300, 2, 40, 32)]
    [InlineData(WorldQualityPreset.HighSchool, 100, 120, 2, 800, 420, 3, 48, 48)]
    [InlineData(WorldQualityPreset.SteamDeck, 100, 40, 3, 1500, 420, 3, 48, 56)]
    [InlineData(WorldQualityPreset.DptQuantumPc2, 100, 0, 3, 2000, 560, 3, 48, 56)]
    public void ConcretePresets_MapToExpectedFlightNumbers(
        WorldQualityPreset preset,
        int renderScale,
        int fps,
        int shadows,
        int stars,
        int dust,
        int detail,
        int planetSegments,
        int atmosphereSegments)
    {
        FlightQualitySettings plan = FlightRenderQualityPlan.FromPreset(preset, lowSpec: false);

        Assert.Equal(preset, plan.Preset);
        Assert.Equal(renderScale, plan.RenderScalePercent);
        Assert.Equal(fps, plan.FpsLimit);
        Assert.Equal(shadows, plan.Shadows);
        Assert.Equal(stars, plan.StarCount);
        Assert.Equal(dust, plan.DustParticles);
        Assert.Equal(detail, plan.ObjectDetail);
        Assert.Equal(planetSegments, plan.PlanetSegments);
        Assert.Equal(atmosphereSegments, plan.AtmosphereSegments);
    }

    [Fact]
    public void Presets_AreMonotonicInStarsAndPlanetDetail()
    {
        int previousStars = 0;
        int previousSegments = 0;
        foreach (WorldQualityPreset preset in WorldQualityPresets.ConcretePresets)
        {
            FlightQualitySettings plan = FlightRenderQualityPlan.FromPreset(preset, lowSpec: false);
            Assert.True(plan.StarCount >= previousStars, $"Звёзды не растут на {preset}.");
            Assert.True(plan.PlanetSegments >= previousSegments, $"Сегменты сферы не растут на {preset}.");
            previousStars = plan.StarCount;
            previousSegments = plan.PlanetSegments;
        }
    }

    [Fact]
    public void MissingSettings_KeepPreviousFlightLook()
    {
        FlightQualitySettings normal = FlightRenderQualityPlan.From(null, lowSpec: false);
        FlightQualitySettings low = FlightRenderQualityPlan.From(null, lowSpec: true);

        Assert.False(normal.SettingsAvailable);
        Assert.Equal(100, normal.RenderScalePercent);
        Assert.Equal(0, normal.FpsLimit);
        Assert.Equal(0, normal.Shadows);
        Assert.Equal(48, normal.PlanetSegments);
        Assert.Equal(24, normal.PlanetRings);
        Assert.Equal(48, normal.AtmosphereSegments);
        Assert.Equal(24, normal.AtmosphereRings);
        Assert.Equal(48, normal.StationRingRings);
        Assert.Equal(12, normal.StationRingSegments);
        Assert.Equal(SeamlessQualityBinding.DefaultDustCount, normal.DustParticles);
        Assert.Equal(SeamlessQualityBinding.BaseStarDensity, normal.StarDensity, 6);
        Assert.Equal(3, normal.PlanetOctaves);
        Assert.Equal(2, normal.OceanQuality);
        Assert.Equal(2, normal.CraterQuality);
        Assert.Equal(4, normal.StationBeacons);
        Assert.True(normal.ShowShipBlinkLights);
        Assert.False(normal.PowerSaving);

        Assert.False(low.SettingsAvailable);
        Assert.True(low.LowSpec);
        Assert.Equal(SeamlessQualityBinding.LowSpecDustCount, low.DustParticles);
        Assert.Equal(SeamlessQualityBinding.BaseStarDensity, low.StarDensity, 6);
        Assert.Equal(0, low.OceanQuality);
        Assert.True(low.LowSpecShaders);
    }

    [Fact]
    public void LegacyPlan_IsStableAndEqualForSameDevice()
    {
        FlightQualitySettings first = FlightRenderQualityPlan.Legacy(lowSpec: false);
        FlightQualitySettings second = FlightRenderQualityPlan.Legacy(lowSpec: false);

        Assert.Equal(first, second);
        Assert.False(first.SettingsAvailable);
        Assert.Equal(FlightRenderQualityPlan.Default, FlightRenderQualityPlan.FromPreset(WorldQualityPreset.HighSchool, false));
    }

    [Fact]
    public void LowSpec_KeepsStarsDustAndShaderDetailUnderAnyPreset()
    {
        foreach (WorldQualityPreset preset in WorldQualityPresets.ConcretePresets)
        {
            FlightQualitySettings plan = FlightRenderQualityPlan.FromPreset(preset, lowSpec: true);

            Assert.True(plan.LowSpec);
            Assert.Equal(SeamlessQualityBinding.LowSpecDustCount, plan.DustParticles);
            Assert.Equal(SeamlessQualityBinding.BaseStarDensity, plan.StarDensity, 6);
            Assert.Equal(FlightRenderQualityPlan.DefaultPlanetOctaves, plan.PlanetOctaves);
            Assert.Equal(0, plan.OceanQuality);
            Assert.Equal(FlightRenderQualityPlan.DefaultCraterQuality, plan.CraterQuality);
            Assert.True(plan.LowSpecShaders);
        }
    }

    [Fact]
    public void LowSpec_StillAppliesRenderScaleFpsShadowsAndSegments()
    {
        FlightQualitySettings potato = FlightRenderQualityPlan.FromPreset(WorldQualityPreset.PotatoPc, lowSpec: true);
        FlightQualitySettings high = FlightRenderQualityPlan.FromPreset(WorldQualityPreset.HighSchool, lowSpec: true);

        Assert.Equal(50, potato.RenderScalePercent);
        Assert.Equal(30, potato.FpsLimit);
        Assert.Equal(0, potato.Shadows);
        Assert.Equal(24, potato.PlanetSegments);
        Assert.Equal(24, potato.AtmosphereSegments);
        Assert.Equal(0, potato.StationBeacons);

        Assert.Equal(100, high.RenderScalePercent);
        Assert.Equal(120, high.FpsLimit);
        Assert.Equal(2, high.Shadows);
        Assert.Equal(48, high.PlanetSegments);
        Assert.Equal(4, high.StationBeacons);
    }

    [Fact]
    public void AutoPreset_ResolvesByDevice()
    {
        Assert.Equal(
            FlightRenderQualityPlan.FromPreset(WorldQualityPreset.HighSchool, lowSpec: false),
            FlightRenderQualityPlan.FromPreset(WorldQualityPreset.Auto, lowSpec: false));
        Assert.Equal(
            FlightRenderQualityPlan.FromPreset(WorldQualityPreset.IlyaAnbernic, lowSpec: true),
            FlightRenderQualityPlan.FromPreset(WorldQualityPreset.Auto, lowSpec: true));
        Assert.Equal(
            FlightRenderQualityPlan.Default,
            FlightRenderQualityPlan.FromPreset(WorldQualityPreset.Auto, lowSpec: false));
    }

    [Fact]
    public void PowerSaving_ThrottlesBackgroundUpdates()
    {
        FlightQualitySettings deck = FlightRenderQualityPlan.FromPreset(WorldQualityPreset.SteamDeck, lowSpec: false);
        FlightQualitySettings high = FlightRenderQualityPlan.FromPreset(WorldQualityPreset.HighSchool, lowSpec: false);

        Assert.True(deck.PowerSaving);
        Assert.Equal(FlightQualitySettings.PowerSavingBackgroundUpdatePeriod, deck.BackgroundUpdatePeriod);
        Assert.False(high.PowerSaving);
        Assert.Equal(FlightQualitySettings.DefaultBackgroundUpdatePeriod, high.BackgroundUpdatePeriod);
        Assert.Equal(2, FlightRenderQualityPlan.BackgroundUpdatePeriod(true));
        Assert.Equal(1, FlightRenderQualityPlan.BackgroundUpdatePeriod(false));
    }

    [Theory]
    [InlineData(-5, 0)]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(3, 4)]
    [InlineData(9, 4)]
    public void ShadowSplits_AreClamped(int shadows, int expected)
        => Assert.Equal(expected, FlightRenderQualityPlan.ShadowSplits(shadows));

    [Theory]
    [InlineData(-1, 0.0f)]
    [InlineData(0, 0.0f)]
    [InlineData(1, 250.0f)]
    [InlineData(2, 600.0f)]
    [InlineData(3, 1500.0f)]
    [InlineData(7, 1500.0f)]
    public void ShadowMaxDistance_IsClamped(int shadows, float expected)
        => Assert.Equal(expected, FlightRenderQualityPlan.ShadowMaxDistance(shadows), 3);

    [Theory]
    [InlineData(-3, 24, 12)]
    [InlineData(0, 24, 12)]
    [InlineData(1, 32, 16)]
    [InlineData(2, 40, 20)]
    [InlineData(3, 48, 24)]
    [InlineData(11, 48, 24)]
    public void PlanetSphere_IsClamped(int detail, int segments, int rings)
    {
        (int actualSegments, int actualRings) = FlightRenderQualityPlan.PlanetSphere(detail);
        Assert.Equal(segments, actualSegments);
        Assert.Equal(rings, actualRings);
    }

    [Theory]
    [InlineData(-1, 24, 12)]
    [InlineData(0, 24, 12)]
    [InlineData(1, 32, 16)]
    [InlineData(2, 48, 24)]
    [InlineData(3, 56, 28)]
    [InlineData(8, 56, 28)]
    public void AtmosphereSphere_IsClamped(int quality, int segments, int rings)
    {
        (int actualSegments, int actualRings) = FlightRenderQualityPlan.AtmosphereSphere(quality);
        Assert.Equal(segments, actualSegments);
        Assert.Equal(rings, actualRings);
    }

    [Theory]
    [InlineData(0, 2)]
    [InlineData(1, 2)]
    [InlineData(2, 3)]
    [InlineData(3, 4)]
    [InlineData(42, 4)]
    public void PlanetOctaves_StayInShaderRange(int texture, int expected)
        => Assert.Equal(expected, FlightRenderQualityPlan.PlanetOctaves(texture));

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(3, 2)]
    public void OceanAndCraterQuality_StayInShaderRange(int texture, int expectedOcean)
    {
        Assert.Equal(expectedOcean, FlightRenderQualityPlan.OceanQuality(texture));
        Assert.InRange(FlightRenderQualityPlan.CraterQuality(texture), 1, 4);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 2)]
    [InlineData(2, 4)]
    [InlineData(3, 4)]
    [InlineData(-1, 0)]
    public void StationBeacons_FollowParticleDensity(int particles, int expected)
        => Assert.Equal(expected, FlightRenderQualityPlan.StationBeacons(particles));

    [Theory]
    [InlineData("potato", WorldQualityPreset.PotatoPc)]
    [InlineData("Potato_PC", WorldQualityPreset.PotatoPc)]
    [InlineData("lowspec", WorldQualityPreset.PotatoPc)]
    [InlineData("h700", WorldQualityPreset.IlyaAnbernic)]
    [InlineData("gadalka", WorldQualityPreset.Gadalka)]
    [InlineData("normal", WorldQualityPreset.Gadalka)]
    [InlineData("HIGH", WorldQualityPreset.HighSchool)]
    [InlineData("deck", WorldQualityPreset.SteamDeck)]
    [InlineData("quantum", WorldQualityPreset.DptQuantumPc2)]
    [InlineData("Авто", WorldQualityPreset.Auto)]
    [InlineData("3", WorldQualityPreset.Gadalka)]
    [InlineData("7", WorldQualityPreset.IlyaAnbernic)]
    public void TryParsePreset_AcceptsKnownNames(string text, WorldQualityPreset expected)
    {
        Assert.True(FlightRenderQualityPlan.TryParsePreset(text, out WorldQualityPreset preset));
        Assert.Equal(expected, preset);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    [InlineData("ультрамега")]
    [InlineData("99")]
    [InlineData("potato;rm")]
    public void TryParsePreset_RejectsUnknownValues(string? text)
    {
        Assert.False(FlightRenderQualityPlan.TryParsePreset(text, out WorldQualityPreset preset));
        Assert.Equal(WorldQualityPreset.Auto, preset);
    }

    [Fact]
    public void Describe_IsInvariantAndMentionsKeyNumbers()
    {
        FlightQualitySettings plan = FlightRenderQualityPlan.FromPreset(WorldQualityPreset.Gadalka, lowSpec: false);
        string text = plan.Describe();

        Assert.Contains("Гадалка", text, StringComparison.Ordinal);
        Assert.Contains("render 80%", text, StringComparison.Ordinal);
        Assert.Contains("FPS 60", text, StringComparison.Ordinal);
        Assert.Contains("звёзды 400 (0.0275)", text, StringComparison.Ordinal);
        Assert.Contains("пыль 300", text, StringComparison.Ordinal);
        Assert.Contains("сфера 40x20", text, StringComparison.Ordinal);
        Assert.DoesNotContain(",", text, StringComparison.Ordinal);

        FlightQualitySettings unlimited = FlightRenderQualityPlan.FromPreset(WorldQualityPreset.DptQuantumPc2, lowSpec: false);
        Assert.Contains("без лимита", unlimited.Describe(), StringComparison.Ordinal);
        Assert.Contains("энергосбережение", FlightRenderQualityPlan.FromPreset(WorldQualityPreset.SteamDeck, false).Describe(), StringComparison.Ordinal);
    }

    [Fact]
    public void ManualSliders_FlowIntoPlanWithoutChangingPresetValues()
    {
        var settings = new WorldQualitySettings();
        settings.ApplyPreset(WorldQualityPreset.Gadalka);
        settings.RenderScale = 60;
        settings.FpsLimit = 45;
        settings.Shadows = 3;
        settings.ObjectDetail = 0;
        settings.AtmosphereQuality = 3;
        settings.DustDensity = 3;
        settings.StarCount = 1200;
        settings.PowerSaving = true;

        FlightQualitySettings plan = FlightRenderQualityPlan.From(settings, lowSpec: false);

        Assert.True(plan.SettingsAvailable);
        Assert.Equal(60, plan.RenderScalePercent);
        Assert.Equal(0.6, plan.RenderScale, 12);
        Assert.Equal(45, plan.FpsLimit);
        Assert.Equal(4, plan.ShadowSplits);
        Assert.Equal(24, plan.PlanetSegments);
        Assert.Equal(56, plan.AtmosphereSegments);
        Assert.Equal(1200, plan.StarCount);
        Assert.Equal(560, plan.DustParticles);
        Assert.True(plan.PowerSaving);
        Assert.Equal(2, plan.BackgroundUpdatePeriod);

        // Настройки не мутируются планом (Resolve возвращает копию).
        Assert.Equal(60, settings.RenderScale);
        Assert.Equal(1200, settings.StarCount);
    }

    [Fact]
    public void Plan_IsDeterministicAndCompareByValue()
    {
        FlightQualitySettings first = FlightRenderQualityPlan.FromPreset(WorldQualityPreset.Easy, lowSpec: false);
        FlightQualitySettings second = FlightRenderQualityPlan.FromPreset(WorldQualityPreset.Easy, lowSpec: false);
        FlightQualitySettings other = FlightRenderQualityPlan.FromPreset(WorldQualityPreset.Easy, lowSpec: false)
            with { DustParticles = 1 };

        Assert.Equal(first, second);
        Assert.NotEqual(first, other);
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
    }

    [Fact]
    public void AllPresets_ProduceWriteableValues()
    {
        var plans = new List<FlightQualitySettings>();
        foreach (WorldQualityPreset preset in WorldQualityPresets.ConcretePresets)
        {
            foreach (bool lowSpec in new[] { false, true })
            {
                FlightQualitySettings plan = FlightRenderQualityPlan.FromPreset(preset, lowSpec);
                plans.Add(plan);

                Assert.InRange(plan.RenderScale, 0.5, 1.0);
                Assert.InRange(plan.FpsLimit, WorldQualitySettings.MinFpsLimit, WorldQualitySettings.MaxFpsLimit);
                Assert.InRange(plan.Shadows, WorldQualitySettings.MinShadows, WorldQualitySettings.MaxShadows);
                Assert.InRange(plan.PlanetSegments, 12, 128);
                Assert.InRange(plan.PlanetRings, 6, 64);
                Assert.InRange(plan.AtmosphereSegments, 12, 128);
                Assert.InRange(plan.StationRingRings, 8, 128);
                Assert.InRange(plan.StationRingSegments, 4, 64);
                Assert.InRange(plan.StarDensity, 0.0, 0.2);
                Assert.InRange(plan.DustParticles, 0, FlightQualitySettings.MaxDustParticles);
                Assert.InRange(plan.PlanetOctaves, 1, 4);
                Assert.InRange(plan.OceanQuality, 0, 2);
                Assert.InRange(plan.CraterQuality, 1, 4);
                Assert.InRange(plan.StationBeacons, 0, 4);
                Assert.InRange(plan.BackgroundUpdatePeriod, 1, 2);
                Assert.False(string.IsNullOrWhiteSpace(plan.Describe()));
            }
        }

        Assert.NotEmpty(plans);
    }
}