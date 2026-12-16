using System;
using DarkSpace.Core.Seamless;
using DarkSpace.Core.UI;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты моста настроек качества мира в числовой профиль бесшовного мира.</summary>
public sealed class SeamlessQualityBindingTests
{
    [Fact]
    public void DefaultSettings_KeepCurrentFlightValues()
    {
        var settings = new WorldQualitySettings();
        SeamlessQualityBinding binding = SeamlessQualityBinding.Get(settings, lowSpec: false);

        Assert.True(binding.SettingsAvailable);
        Assert.False(binding.LowSpec);
        Assert.Equal(WorldQualityPreset.HighSchool, binding.Preset);
        Assert.Equal(SeamlessQualityLevel.High, binding.Profile.Level);
        Assert.Equal(1.25, binding.LodDetailScale, 12);
        Assert.Equal(1.5, binding.ObjectDistanceScale, 12);
        Assert.Equal(150.0, binding.ObjectCullDistanceAu(100.0), 9);
        Assert.Equal(420, binding.DustParticleCount(lowSpec: false));
        Assert.Equal(0.055f, binding.StarDensity(lowSpec: false));
        Assert.Equal(binding.Profile.ToBudget(), binding.Budget);
        Assert.Equal(800, binding.StarCount);
        Assert.Equal(100, binding.RenderScale);
        Assert.Equal(120, binding.FpsLimit);
        Assert.Equal(512, binding.RamBudgetMb);
        Assert.Equal(2, binding.Shadows);
        Assert.Equal(2, binding.Particles);
        Assert.Equal(2, binding.DustDensity);
        Assert.Equal(2, binding.AtmosphereQuality);
        Assert.Equal(2, binding.TerrainDetail);
        Assert.Equal(3, binding.LandLod);
        Assert.Equal(150, binding.GenerationSpeed);
    }

    [Fact]
    public void LowSpec_NeverWorsensDistancesAndKeepsLegacyDustAndSky()
    {
        SeamlessQualityBinding fallback = SeamlessQualityBinding.Fallback(lowSpec: true);
        var settings = new WorldQualitySettings();
        settings.ApplyPreset(WorldQualityPreset.IlyaAnbernic);
        SeamlessQualityBinding resolved = SeamlessQualityBinding.Get(settings, lowSpec: true);

        foreach (SeamlessQualityBinding binding in new[] { fallback, resolved })
        {
            Assert.True(binding.LowSpec);
            Assert.Equal(WorldQualityPreset.IlyaAnbernic, binding.Preset);
            Assert.True(binding.LodDetailScale >= 1.0);
            Assert.True(binding.ObjectDistanceScale >= 1.0);
            Assert.Equal(100.0, binding.ObjectCullDistanceAu(100.0), 9);
            Assert.Equal(SeamlessQualityBinding.LowSpecDustCount, binding.DustParticleCount(lowSpec: true));
            Assert.Equal(SeamlessQualityBinding.BaseStarDensity, binding.StarDensity(lowSpec: true));
            Assert.True(binding.Budget.MaxCachedObjects <= SeamlessStreamingBudget.MaxCachedObjectsCap);
            Assert.True(binding.Profile.TerrainLodBias >= SeamlessQualityProfile.MinScale);
        }
    }

    [Fact]
    public void NullSettings_FallBackToAutoPresetForDevice()
    {
        SeamlessQualityBinding normal = SeamlessQualityBinding.Get(null, lowSpec: false);
        SeamlessQualityBinding low = SeamlessQualityBinding.Get(null, lowSpec: true);

        Assert.False(normal.SettingsAvailable);
        Assert.Equal(WorldQualityPreset.HighSchool, normal.Preset);
        Assert.Equal(420, normal.DustParticleCount(lowSpec: false));
        Assert.Equal(150.0, normal.ObjectCullDistanceAu(100.0), 9);

        Assert.False(low.SettingsAvailable);
        Assert.Equal(WorldQualityPreset.IlyaAnbernic, low.Preset);
        Assert.Equal(SeamlessQualityBinding.LowSpecDustCount, low.DustParticleCount(lowSpec: true));
        Assert.Equal(SeamlessQualityBinding.BaseStarDensity, low.StarDensity(lowSpec: true));
    }

    [Fact]
    public void ExplicitPreset_DrivesDustStarsDistanceAndBudgets()
    {
        var potato = new WorldQualitySettings();
        potato.ApplyPreset(WorldQualityPreset.PotatoPc);
        SeamlessQualityBinding low = SeamlessQualityBinding.Get(potato, lowSpec: false);

        Assert.Equal(WorldQualityPreset.PotatoPc, low.Preset);
        Assert.Equal(SeamlessQualityLevel.LowSpec, low.Profile.Level);
        Assert.Equal(0, low.DustParticleCount(lowSpec: false));
        Assert.Equal(0.5, low.LodDetailScale, 12);
        Assert.Equal(0.25, low.ObjectDistanceScale, 12);
        Assert.Equal(25.0, low.ObjectCullDistanceAu(100.0), 9);
        Assert.Equal(50, low.RenderScale);
        Assert.Equal(30, low.FpsLimit);
        Assert.Equal(0, low.Shadows);
        Assert.Equal(0, low.Particles);
        Assert.Equal(32, low.RamBudgetMb);
        Assert.Equal(0.055f * (100f / 800f), low.StarDensity(lowSpec: false));
        Assert.True(low.Budget.MaxCachedMemoryBytes <= 32L * 1024L * 1024L);

        var quantum = new WorldQualitySettings();
        quantum.ApplyPreset(WorldQualityPreset.DptQuantumPc2);
        SeamlessQualityBinding high = SeamlessQualityBinding.Get(quantum, lowSpec: false);
        Assert.Equal(SeamlessQualityLevel.Ultra, high.Profile.Level);
        Assert.Equal(560, high.DustParticleCount(lowSpec: false));
        Assert.Equal(200.0, high.ObjectCullDistanceAu(100.0), 9);
        Assert.Equal(0.055f * (2000f / 800f), high.StarDensity(lowSpec: false), 5);
        Assert.Equal(0, high.FpsLimit);
        Assert.True(high.Budget.MaxCachedObjects > low.Budget.MaxCachedObjects);
        Assert.True(high.Budget.MaxCachedMemoryBytes > low.Budget.MaxCachedMemoryBytes);
    }

    [Fact]
    public void OutOfRangeSettings_AreClampedWithoutNaN()
    {
        var broken = new WorldQualitySettings
        {
            Preset = WorldQualityPreset.Gadalka,
            RenderScale = 999,
            FpsLimit = -100,
            Shadows = 99,
            Particles = -3,
            StarCount = 999_999,
            DustDensity = 42,
            ObjectDistance = 9_999,
            LandLod = 77,
            ObjectDetail = 55,
            ChunkBudget = -4,
            MaxActiveObjects = 1,
            RamBudgetMb = -50,
            StreamingBudget = 10_000,
            GenerationSpeed = 10_000,
        };
        SeamlessQualityBinding binding = SeamlessQualityBinding.Get(broken, lowSpec: false);

        Assert.True(binding.SettingsAvailable);
        Assert.Equal(WorldQualitySettings.MaxRenderScale, binding.RenderScale);
        Assert.Equal(WorldQualitySettings.MinFpsLimit, binding.FpsLimit);
        Assert.Equal(WorldQualitySettings.MaxShadows, binding.Shadows);
        Assert.Equal(WorldQualitySettings.MinParticles, binding.Particles);
        Assert.Equal(WorldQualitySettings.MaxStarCount, binding.StarCount);
        Assert.Equal(WorldQualitySettings.MaxDustDensity, binding.DustDensity);
        Assert.Equal(WorldQualitySettings.MaxObjectDistance, binding.ObjectDistance);
        Assert.Equal(WorldQualitySettings.MaxLandLod, binding.LandLod);
        Assert.Equal(WorldQualitySettings.MaxObjectDetail, binding.ObjectDetail);
        Assert.Equal(WorldQualitySettings.MinChunkBudget, binding.ChunkBudget);
        Assert.Equal(WorldQualitySettings.MinMaxActiveObjects, binding.MaxActiveObjects);
        Assert.Equal(WorldQualitySettings.MinRamBudgetMb, binding.RamBudgetMb);
        Assert.True(double.IsFinite(binding.LodDetailScale));
        Assert.True(double.IsFinite(binding.TerrainLodBias));
        Assert.True(double.IsFinite(binding.GenerationSpeedMultiplier));
        Assert.True(double.IsFinite(binding.DrawDistanceScale));
        Assert.InRange(binding.LodDetailScale, SeamlessStreamingBudget.MinLodDetailScale, SeamlessStreamingBudget.MaxLodDetailScale);
        Assert.InRange(binding.TerrainLodBias, SeamlessQualityProfile.MinScale, SeamlessQualityProfile.MaxScale);
        Assert.True(binding.Profile.MaxCachedMemoryBytes <= 32L * 1024L * 1024L);
        Assert.Equal(binding.Budget, binding.Profile.ToBudget());
    }

    [Fact]
    public void Budget_RespectsRamAndChunkSettings()
    {
        var settings = new WorldQualitySettings();
        settings.ApplyPreset(WorldQualityPreset.Gadalka);
        settings.RamBudgetMb = 128;
        settings.ChunkBudget = 5;
        settings.MaxActiveObjects = 77;
        settings.StreamingBudget = 64;
        SeamlessQualityBinding binding = SeamlessQualityBinding.Get(settings, lowSpec: false);

        Assert.Equal(5, binding.Budget.MaxChunksPerFrame);
        Assert.Equal(40, binding.Budget.MaxCachedChunks);
        Assert.Equal(77, binding.Budget.MaxCachedObjects);
        Assert.Equal(4, binding.Budget.MaxObjectsPerFrame);
        Assert.True(binding.Budget.MaxCachedMemoryBytes <= 128L * 1024L * 1024L);
        Assert.True(binding.Budget.MaxMemoryBytesPerFrame > 0);
        Assert.True(binding.Budget.MaxMemoryBytesPerFrame <= 128L * 1024L * 1024L);
    }

    [Fact]
    public void SameSettings_ProduceIdenticalBindings()
    {
        var settings = new WorldQualitySettings();
        settings.ApplyPreset(WorldQualityPreset.SteamDeck);
        SeamlessQualityBinding first = SeamlessQualityBinding.Get(settings, lowSpec: false);
        SeamlessQualityBinding second = SeamlessQualityBinding.Get(settings.Clone(), lowSpec: false);

        Assert.Equal(first.Preset, second.Preset);
        Assert.Equal(first.Profile, second.Profile);
        Assert.Equal(first.Budget, second.Budget);
        Assert.Equal(first.DustParticleCount(false), second.DustParticleCount(false));
        Assert.Equal(first.StarDensity(false), second.StarDensity(false));
        Assert.Equal(first.ObjectCullDistanceAu(100.0), second.ObjectCullDistanceAu(100.0));
        Assert.True(first.PowerSaving);
        Assert.Equal(40, first.FpsLimit);
    }

    [Fact]
    public void ObjectCullDistance_RejectsInvalidBase()
    {
        SeamlessQualityBinding binding = SeamlessQualityBinding.Fallback(lowSpec: false);
        Assert.Equal(0.0, binding.ObjectCullDistanceAu(0.0));
        Assert.Equal(0.0, binding.ObjectCullDistanceAu(double.NaN));
        Assert.Equal(0.0, binding.ObjectCullDistanceAu(-5.0));
    }
}
