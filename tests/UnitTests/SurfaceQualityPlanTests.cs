using System;
using System.Collections.Generic;
using DarkSpace.Core.Landing;
using DarkSpace.Core.Seamless;
using DarkSpace.Core.UI;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты плана качества поверхности (<see cref="SurfaceQualityPlan"/>): High School сохраняет
/// прежние константы участка, LowSpec не деградирует ниже старых значений, пресеты монотонны,
/// ручные ползунки зажимаются, а настройки и байтовый снимок поверхности детерминированы.
/// </summary>
public sealed class SurfaceQualityPlanTests
{
    /// <summary>Конкретные пресеты в порядке роста нагрузки.</summary>
    public static IEnumerable<object[]> PresetsInOrder => new[]
    {
        new object[] { WorldQualityPreset.PotatoPc },
        new object[] { WorldQualityPreset.IlyaAnbernic },
        new object[] { WorldQualityPreset.Easy },
        new object[] { WorldQualityPreset.Gadalka },
        new object[] { WorldQualityPreset.HighSchool },
        new object[] { WorldQualityPreset.SteamDeck },
        new object[] { WorldQualityPreset.DptQuantumPc2 },
    };

    [Fact]
    public void Default_IsHighSchoolLegacySurfaceConstants()
    {
        SurfaceQualityPlan plan = SurfaceQualityPlan.Default;

        Assert.Equal(WorldQualityPreset.HighSchool, plan.Preset);
        Assert.Equal("High School", plan.PresetTitle);
        Assert.False(plan.LowSpec);
        Assert.False(plan.LowSpecShaders);
        Assert.Equal(60, plan.TerrainSegments);
        Assert.Equal(26, plan.CloudCount);
        Assert.Equal(96, plan.PrecipitationCount);
        Assert.Equal(2, plan.Shadows);
        Assert.Equal(140.0f, plan.ShadowMaxDistance);
        Assert.False(plan.PowerSaving);
        Assert.Equal(plan, SurfaceQualityPlan.From((WorldQualitySettings?)null, lowSpec: false));
    }

    [Fact]
    public void NullSettings_OnLowSpec_PreservesPreviousLowSpecFloors()
    {
        SurfaceQualityPlan plan = SurfaceQualityPlan.From((WorldQualitySettings?)null, lowSpec: true);

        Assert.Equal(WorldQualityPreset.IlyaAnbernic, plan.Preset);
        Assert.True(plan.LowSpec);
        Assert.True(plan.LowSpecShaders);
        Assert.True(plan.PowerSaving);
        Assert.Equal(SurfaceQualityPlan.LowSpecTerrainSegments, plan.TerrainSegments);
        Assert.Equal(SurfaceQualityPlan.LowSpecCloudCount, plan.CloudCount);
        Assert.Equal(SurfaceQualityPlan.LowSpecPrecipitationCount, plan.PrecipitationCount);
        Assert.Equal(0, plan.Shadows);
        Assert.Equal(0.0f, plan.ShadowMaxDistance);
    }

    [Fact]
    public void AutoPreset_ResolvesByPlatformProfile()
    {
        var settings = new WorldQualitySettings();
        Assert.Equal(WorldQualityPreset.Auto, settings.Preset);

        SurfaceQualityPlan desktop = SurfaceQualityPlan.From(settings, lowSpec: false);
        SurfaceQualityPlan handheld = SurfaceQualityPlan.From(settings, lowSpec: true);

        Assert.Equal(WorldQualityPreset.HighSchool, desktop.Preset);
        Assert.Equal(WorldQualityPreset.IlyaAnbernic, handheld.Preset);
        Assert.Equal(60, desktop.TerrainSegments);
        Assert.Equal(34, handheld.TerrainSegments);
    }

    [Fact]
    public void Potato_IsCheapestButKeepsPlayableMinimum()
    {
        SurfaceQualityPlan plan = SurfaceQualityPlan.FromPreset(WorldQualityPreset.PotatoPc, lowSpec: false);

        Assert.Equal(32, plan.TerrainSegments);
        Assert.Equal(12, plan.CloudCount);
        Assert.Equal(64, plan.PrecipitationCount);
        Assert.Equal(0, plan.Shadows);
        Assert.Equal(0.0f, plan.ShadowMaxDistance);
        Assert.False(plan.PowerSaving);
    }

    [Fact]
    public void Quantum_HitsMaximumCloudsAndPrecipitation()
    {
        SurfaceQualityPlan plan = SurfaceQualityPlan.FromPreset(WorldQualityPreset.DptQuantumPc2, lowSpec: false);

        Assert.Equal(71, plan.TerrainSegments);
        Assert.Equal(SurfaceQualityPlan.MaxCloudCount, plan.CloudCount);
        Assert.Equal(SurfaceQualityPlan.MaxPrecipitationCount, plan.PrecipitationCount);
        Assert.Equal(3, plan.Shadows);
        Assert.Equal(210.0f, plan.ShadowMaxDistance);
    }

    [Fact]
    public void Presets_GrowMonotonically()
    {
        SurfaceQualityPlan previous = SurfaceQualityPlan.FromPreset(WorldQualityPreset.PotatoPc, lowSpec: false);
        foreach (object[] row in PresetsInOrder)
        {
            var preset = (WorldQualityPreset)row[0];
            if (preset == WorldQualityPreset.PotatoPc)
            {
                continue;
            }

            SurfaceQualityPlan current = SurfaceQualityPlan.FromPreset(preset, lowSpec: false);
            Assert.True(current.TerrainSegments >= previous.TerrainSegments, $"{preset}: рельеф");
            Assert.True(current.CloudCount >= previous.CloudCount, $"{preset}: облака");
            Assert.True(current.PrecipitationCount >= previous.PrecipitationCount, $"{preset}: осадки");
            Assert.True(current.Shadows >= previous.Shadows, $"{preset}: тени");
            previous = current;
        }
    }

    [Fact]
    public void LowSpec_PresetNeverWorseThanPreviousLowSpec()
    {
        foreach (object[] row in PresetsInOrder)
        {
            var preset = (WorldQualityPreset)row[0];
            SurfaceQualityPlan plan = SurfaceQualityPlan.FromPreset(preset, lowSpec: true);

            Assert.True(plan.LowSpecShaders, $"{preset}: low_spec");
            Assert.True(plan.TerrainSegments >= SurfaceQualityPlan.LowSpecTerrainSegments, $"{preset}: рельеф");
            Assert.True(plan.CloudCount >= SurfaceQualityPlan.LowSpecCloudCount, $"{preset}: облака");
            Assert.True(
                plan.PrecipitationCount >= SurfaceQualityPlan.LowSpecPrecipitationCount,
                $"{preset}: осадки");
        }
    }

    [Fact]
    public void ManualSliders_AreClampedToPlanRanges()
    {
        var settings = new WorldQualitySettings
        {
            LandLod = 99,
            TerrainDetail = -7,
            Particles = 99,
            AtmosphereQuality = -1,
            Shadows = 99,
            PowerSaving = true,
        };

        SurfaceQualityPlan plan = SurfaceQualityPlan.From(settings, lowSpec: false);

        Assert.InRange(
            plan.TerrainSegments,
            SurfaceQualityPlan.MinTerrainSegments,
            SurfaceQualityPlan.MaxTerrainSegments);
        Assert.InRange(plan.CloudCount, SurfaceQualityPlan.MinCloudCount, SurfaceQualityPlan.MaxCloudCount);
        Assert.InRange(
            plan.PrecipitationCount,
            SurfaceQualityPlan.MinPrecipitationCount,
            SurfaceQualityPlan.MaxPrecipitationCount);
        Assert.InRange(plan.Shadows, WorldQualitySettings.MinShadows, WorldQualitySettings.MaxShadows);
        Assert.True(plan.PowerSaving);
    }

    [Fact]
    public void ZeroParticlesAndAtmosphere_DoNotRemoveCloudsBelowFloor()
    {
        var settings = new WorldQualitySettings
        {
            Preset = WorldQualityPreset.PotatoPc,
            Particles = 0,
            AtmosphereQuality = 0,
        };

        SurfaceQualityPlan plan = SurfaceQualityPlan.From(settings, lowSpec: false);

        Assert.Equal(12, plan.CloudCount);
        Assert.Equal(64, plan.PrecipitationCount);
    }

    [Fact]
    public void BindingAndSettings_ProduceIdenticalPlans()
    {
        foreach (object[] row in PresetsInOrder)
        {
            var preset = (WorldQualityPreset)row[0];
            foreach (bool lowSpec in new[] { false, true })
            {
                var settings = new WorldQualitySettings();
                settings.ApplyPreset(preset, lowSpec);
                SeamlessQualityBinding binding = SeamlessQualityBinding.Get(settings, lowSpec);

                SurfaceQualityPlan fromSettings = SurfaceQualityPlan.From(settings, lowSpec);
                SurfaceQualityPlan fromBinding = SurfaceQualityPlan.From(binding);

                Assert.Equal(fromSettings, fromBinding);
            }
        }
    }

    [Fact]
    public void Plan_IsDeterministicAndDoesNotMutateSettings()
    {
        var settings = new WorldQualitySettings
        {
            Preset = WorldQualityPreset.Easy,
            LandLod = 3,
            TerrainDetail = 3,
            Particles = 1,
            AtmosphereQuality = 2,
            Shadows = 1,
            PowerSaving = true,
        };
        string before = settings.ToJson();

        SurfaceQualityPlan first = SurfaceQualityPlan.From(settings, lowSpec: false);
        SurfaceQualityPlan second = SurfaceQualityPlan.From(settings, lowSpec: false);

        Assert.Equal(first, second);
        Assert.Equal(before, settings.ToJson());
        Assert.Equal(first.TerrainSegments, second.TerrainSegments);
        Assert.Equal(first.CloudCount, second.CloudCount);
        Assert.Equal(first.ShadowMaxDistance, second.ShadowMaxDistance);
    }

    [Fact]
    public void Describe_IsStableInvariantAndIncludesKeyKnobs()
    {
        SurfaceQualityPlan plan = SurfaceQualityPlan.FromPreset(WorldQualityPreset.HighSchool, lowSpec: false);

        string text = plan.Describe();

        Assert.Contains("High School", text, StringComparison.Ordinal);
        Assert.Contains("рельеф 60", text, StringComparison.Ordinal);
        Assert.Contains("облака 26", text, StringComparison.Ordinal);
        Assert.Contains("осадки 96", text, StringComparison.Ordinal);
        Assert.Contains("тени 2/140 м", text, StringComparison.Ordinal);
        Assert.Contains("энерго нет", text, StringComparison.Ordinal);
    }
}