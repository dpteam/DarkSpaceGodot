using System;
using System.Globalization;
using System.Threading;
using DarkSpace.Core.Audio;
using DarkSpace.Core.UI;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Юнит-тесты настроек качества мира и графики: пресеты «Potato PC», «Илья Anbernic», «Easy»,
/// «Гадалка», «High School», «Steam Deck», «DPT Quantum PC2» + «Авто», клампы/нормализация,
/// миграция старых settings.json (tier 1..5), JSON round-trip и обратная совместимость <see cref="GameSettings"/>.
/// </summary>
public sealed class WorldQualitySettingsTests
{
    [Fact]
    public void Defaults_MatchAutoHighSchoolPreset()
    {
        var settings = new WorldQualitySettings();

        Assert.Equal(WorldQualitySettings.CurrentVersion, settings.Version);
        Assert.Equal(2, WorldQualitySettings.CurrentVersion);
        Assert.Equal(WorldQualityPreset.Auto, settings.Preset);
        Assert.Equal(WorldQualityPreset.HighSchool, settings.DetectPreset());

        WorldQualitySettings high = WorldQualityPresets.Get(WorldQualityPreset.HighSchool).Values;
        Assert.True(WorldQualityPresets.Matches(settings, high));
        Assert.Equal(150, settings.GenerationSpeed);
        Assert.Equal(3, settings.LandLod);
        Assert.Equal(2, settings.AtmosphereQuality);
        Assert.Equal(2, settings.TerrainDetail);
        Assert.Equal(3, settings.ObjectDetail);
        Assert.Equal(256, settings.MaxActiveObjects);
        Assert.Equal(100, settings.RenderScale);
        Assert.Equal(120, settings.FpsLimit);
        Assert.Equal(2, settings.Shadows);
        Assert.Equal(2, settings.Particles);
        Assert.Equal(512, settings.RamBudgetMb);
        Assert.Equal(800, settings.StarCount);
        Assert.Equal(2, settings.DustDensity);
        Assert.Equal(2, settings.TextureDetail);
        Assert.False(settings.PowerSaving);
    }

    [Fact]
    public void PresetTitles_AreExactUserNames()
    {
        Assert.Equal("Авто", WorldQualityPresets.Get(WorldQualityPreset.Auto).Title);
        Assert.Equal("Potato PC", WorldQualityPresets.Get(WorldQualityPreset.PotatoPc).Title);
        Assert.Equal("Илья Anbernic", WorldQualityPresets.Get(WorldQualityPreset.IlyaAnbernic).Title);
        Assert.Equal("Easy", WorldQualityPresets.Get(WorldQualityPreset.Easy).Title);
        Assert.Equal("Гадалка", WorldQualityPresets.Get(WorldQualityPreset.Gadalka).Title);
        Assert.Equal("High School", WorldQualityPresets.Get(WorldQualityPreset.HighSchool).Title);
        Assert.Equal("Steam Deck", WorldQualityPresets.Get(WorldQualityPreset.SteamDeck).Title);
        Assert.Equal("DPT Quantum PC2", WorldQualityPresets.Get(WorldQualityPreset.DptQuantumPc2).Title);

        Assert.Equal(7, WorldQualityPresets.ConcretePresets.Count);
        Assert.Equal(8, WorldQualityPresets.All.Count);
        Assert.Equal(7, WorldQualityPresets.MaxTier);

        foreach (WorldQualityPreset preset in WorldQualityPresets.ConcretePresets)
        {
            WorldQualityPresetInfo info = WorldQualityPresets.Get(preset);
            Assert.Equal(preset, info.Id);
            Assert.False(string.IsNullOrWhiteSpace(info.Title));
            Assert.False(string.IsNullOrWhiteSpace(info.Hint));
            Assert.DoesNotContain("1 апреля", info.Title + " " + info.Hint, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("пасхал", info.Title + " " + info.Hint, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("праздн", info.Title + " " + info.Hint, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void Presets_AreInRangeMonotonicAndDetectable()
    {
        int previousSpeed = -1;
        int previousRate = -1;
        int previousStreaming = -1;
        int previousLandLod = -1;
        int previousObjectDetail = -1;
        int previousObjectDistance = -1;
        int previousAtmosphere = -1;
        int previousTerrain = -1;
        int previousObjects = -1;
        int previousChunks = -1;
        int previousRenderScale = -1;
        int previousShadows = -1;
        int previousParticles = -1;
        int previousRam = -1;
        int previousStars = -1;
        int previousDust = -1;
        int previousTextures = -1;

        foreach (WorldQualityPreset preset in WorldQualityPresets.ConcretePresets)
        {
            WorldQualitySettings values = WorldQualityPresets.Get(preset).Values;
            Assert.Equal(preset, values.Preset);
            Assert.Equal(preset, values.DetectPreset());
            Assert.InRange(values.GenerationSpeed, WorldQualitySettings.MinGenerationSpeed, WorldQualitySettings.MaxGenerationSpeed);
            Assert.InRange(values.GenerationRate, WorldQualitySettings.MinGenerationRate, WorldQualitySettings.MaxGenerationRate);
            Assert.InRange(values.StreamingBudget, WorldQualitySettings.MinStreamingBudget, WorldQualitySettings.MaxStreamingBudget);
            Assert.InRange(values.LandLod, WorldQualitySettings.MinLandLod, WorldQualitySettings.MaxLandLod);
            Assert.InRange(values.ObjectDetail, WorldQualitySettings.MinObjectDetail, WorldQualitySettings.MaxObjectDetail);
            Assert.InRange(values.ObjectDistance, WorldQualitySettings.MinObjectDistance, WorldQualitySettings.MaxObjectDistance);
            Assert.InRange(values.AtmosphereQuality, WorldQualitySettings.MinAtmosphereQuality, WorldQualitySettings.MaxAtmosphereQuality);
            Assert.InRange(values.TerrainDetail, WorldQualitySettings.MinTerrainDetail, WorldQualitySettings.MaxTerrainDetail);
            Assert.InRange(values.MaxActiveObjects, WorldQualitySettings.MinMaxActiveObjects, WorldQualitySettings.MaxMaxActiveObjects);
            Assert.InRange(values.ChunkBudget, WorldQualitySettings.MinChunkBudget, WorldQualitySettings.MaxChunkBudget);
            Assert.InRange(values.RenderScale, WorldQualitySettings.MinRenderScale, WorldQualitySettings.MaxRenderScale);
            Assert.InRange(values.FpsLimit, WorldQualitySettings.MinFpsLimit, WorldQualitySettings.MaxFpsLimit);
            Assert.InRange(values.Shadows, WorldQualitySettings.MinShadows, WorldQualitySettings.MaxShadows);
            Assert.InRange(values.Particles, WorldQualitySettings.MinParticles, WorldQualitySettings.MaxParticles);
            Assert.InRange(values.RamBudgetMb, WorldQualitySettings.MinRamBudgetMb, WorldQualitySettings.MaxRamBudgetMb);
            Assert.InRange(values.StarCount, WorldQualitySettings.MinStarCount, WorldQualitySettings.MaxStarCount);
            Assert.InRange(values.DustDensity, WorldQualitySettings.MinDustDensity, WorldQualitySettings.MaxDustDensity);
            Assert.InRange(values.TextureDetail, WorldQualitySettings.MinTextureDetail, WorldQualitySettings.MaxTextureDetail);

            Assert.True(values.GenerationSpeed >= previousSpeed);
            Assert.True(values.GenerationRate >= previousRate);
            Assert.True(values.StreamingBudget >= previousStreaming);
            Assert.True(values.LandLod >= previousLandLod);
            Assert.True(values.ObjectDetail >= previousObjectDetail);
            Assert.True(values.ObjectDistance >= previousObjectDistance);
            Assert.True(values.AtmosphereQuality >= previousAtmosphere);
            Assert.True(values.TerrainDetail >= previousTerrain);
            Assert.True(values.MaxActiveObjects > previousObjects);
            Assert.True(values.ChunkBudget > previousChunks);
            Assert.True(values.RenderScale >= previousRenderScale);
            Assert.True(values.Shadows >= previousShadows);
            Assert.True(values.Particles >= previousParticles);
            Assert.True(values.RamBudgetMb >= previousRam);
            Assert.True(values.StarCount >= previousStars);
            Assert.True(values.DustDensity >= previousDust);
            Assert.True(values.TextureDetail >= previousTextures);

            previousSpeed = values.GenerationSpeed;
            previousRate = values.GenerationRate;
            previousStreaming = values.StreamingBudget;
            previousLandLod = values.LandLod;
            previousObjectDetail = values.ObjectDetail;
            previousObjectDistance = values.ObjectDistance;
            previousAtmosphere = values.AtmosphereQuality;
            previousTerrain = values.TerrainDetail;
            previousObjects = values.MaxActiveObjects;
            previousChunks = values.ChunkBudget;
            previousRenderScale = values.RenderScale;
            previousShadows = values.Shadows;
            previousParticles = values.Particles;
            previousRam = values.RamBudgetMb;
            previousStars = values.StarCount;
            previousDust = values.DustDensity;
            previousTextures = values.TextureDetail;
        }

        Assert.Equal(WorldQualityPreset.DptQuantumPc2, WorldQualityPresets.ConcretePresets[^1]);
        Assert.Equal(WorldQualityPreset.PotatoPc, WorldQualityPresets.ConcretePresets[0]);
    }

    [Fact]
    public void PotatoPcPreset_IsAbsoluteMinimum()
    {
        WorldQualitySettings potato = WorldQualityPresets.Get(WorldQualityPreset.PotatoPc).Values;

        Assert.Equal(WorldQualitySettings.MinGenerationSpeed, potato.GenerationSpeed);
        Assert.Equal(WorldQualitySettings.MinGenerationRate, potato.GenerationRate);
        Assert.Equal(WorldQualitySettings.MinStreamingBudget, potato.StreamingBudget);
        Assert.Equal(WorldQualitySettings.MinLandLod, potato.LandLod);
        Assert.Equal(WorldQualitySettings.MinObjectDetail, potato.ObjectDetail);
        Assert.Equal(WorldQualitySettings.MinObjectDistance, potato.ObjectDistance);
        Assert.Equal(WorldQualitySettings.MinAtmosphereQuality, potato.AtmosphereQuality);
        Assert.Equal(WorldQualitySettings.MinTerrainDetail, potato.TerrainDetail);
        Assert.Equal(WorldQualitySettings.MinMaxActiveObjects, potato.MaxActiveObjects);
        Assert.Equal(WorldQualitySettings.MinChunkBudget, potato.ChunkBudget);
        Assert.Equal(WorldQualitySettings.MinRenderScale, potato.RenderScale);
        Assert.Equal(30, potato.FpsLimit);
        Assert.True(potato.HasFpsLimit);
        Assert.Equal(WorldQualitySettings.MinShadows, potato.Shadows);
        Assert.Equal(WorldQualitySettings.MinParticles, potato.Particles);
        Assert.Equal(WorldQualitySettings.MinRamBudgetMb, potato.RamBudgetMb);
        Assert.Equal(WorldQualitySettings.MinStarCount, potato.StarCount);
        Assert.Equal(WorldQualitySettings.MinDustDensity, potato.DustDensity);
        Assert.Equal(WorldQualitySettings.MinTextureDetail, potato.TextureDetail);
        Assert.False(potato.PowerSaving);
        Assert.True(potato.EffectiveGenerationRate < 1.0);
        Assert.True(potato.EffectiveStreamingBudget < 12.0);
    }

    [Fact]
    public void DptQuantumPc2Preset_IsMaximum()
    {
        WorldQualitySettings dpt = WorldQualityPresets.Get(WorldQualityPreset.DptQuantumPc2).Values;

        Assert.Equal(WorldQualitySettings.MaxGenerationSpeed, dpt.GenerationSpeed);
        Assert.Equal(WorldQualitySettings.MaxGenerationRate, dpt.GenerationRate);
        Assert.Equal(WorldQualitySettings.MaxStreamingBudget, dpt.StreamingBudget);
        Assert.Equal(WorldQualitySettings.MaxLandLod, dpt.LandLod);
        Assert.Equal(WorldQualitySettings.MaxObjectDetail, dpt.ObjectDetail);
        Assert.Equal(WorldQualitySettings.MaxObjectDistance, dpt.ObjectDistance);
        Assert.Equal(WorldQualitySettings.MaxAtmosphereQuality, dpt.AtmosphereQuality);
        Assert.Equal(WorldQualitySettings.MaxTerrainDetail, dpt.TerrainDetail);
        Assert.Equal(WorldQualitySettings.MaxMaxActiveObjects, dpt.MaxActiveObjects);
        Assert.Equal(WorldQualitySettings.MaxChunkBudget, dpt.ChunkBudget);
        Assert.Equal(WorldQualitySettings.MaxRenderScale, dpt.RenderScale);
        Assert.Equal(WorldQualitySettings.MinFpsLimit, dpt.FpsLimit);
        Assert.False(dpt.HasFpsLimit);
        Assert.Equal(0, dpt.EffectiveFpsLimit);
        Assert.Equal(WorldQualitySettings.MaxShadows, dpt.Shadows);
        Assert.Equal(WorldQualitySettings.MaxParticles, dpt.Particles);
        Assert.Equal(WorldQualitySettings.MaxRamBudgetMb, dpt.RamBudgetMb);
        Assert.Equal(WorldQualitySettings.MaxStarCount, dpt.StarCount);
        Assert.Equal(WorldQualitySettings.MaxDustDensity, dpt.DustDensity);
        Assert.Equal(WorldQualitySettings.MaxTextureDetail, dpt.TextureDetail);
        Assert.False(dpt.PowerSaving);
    }

    [Fact]
    public void IlyaAnbernicPreset_IsEconomicalHandheld()
    {
        WorldQualitySettings anbernic = WorldQualityPresets.Get(WorldQualityPreset.IlyaAnbernic).Values;
        WorldQualitySettings potato = WorldQualityPresets.Get(WorldQualityPreset.PotatoPc).Values;
        WorldQualitySettings easy = WorldQualityPresets.Get(WorldQualityPreset.Easy).Values;

        Assert.Equal(WorldQualitySettings.MinRenderScale, anbernic.RenderScale);
        Assert.InRange(anbernic.FpsLimit, 1, 30);
        Assert.True(anbernic.PowerSaving);
        Assert.InRange(anbernic.RamBudgetMb, WorldQualitySettings.MinRamBudgetMb, 64);
        Assert.True(anbernic.RamBudgetMb < easy.RamBudgetMb);
        Assert.Equal(WorldQualitySettings.MinGenerationSpeed, anbernic.GenerationSpeed);
        Assert.Equal(WorldQualitySettings.MinGenerationRate, anbernic.GenerationRate);
        Assert.Equal(WorldQualitySettings.MinLandLod, anbernic.LandLod);
        Assert.Equal(WorldQualitySettings.MinObjectDetail, anbernic.ObjectDetail);
        Assert.InRange(anbernic.ObjectDistance, WorldQualitySettings.MinObjectDistance, 40);
        Assert.Equal(WorldQualitySettings.MinAtmosphereQuality, anbernic.AtmosphereQuality);
        Assert.Equal(WorldQualitySettings.MinTerrainDetail, anbernic.TerrainDetail);
        Assert.InRange(anbernic.MaxActiveObjects, WorldQualitySettings.MinMaxActiveObjects, 32);
        Assert.InRange(anbernic.ChunkBudget, WorldQualitySettings.MinChunkBudget, 2);
        Assert.Equal(0, anbernic.Shadows);
        Assert.Equal(0, anbernic.Particles);
        Assert.Equal(0, anbernic.DustDensity);
        Assert.Equal(0, anbernic.TextureDetail);
        Assert.True(anbernic.EffectiveGenerationRate < 1.0);

        // Портативный профиль лежит между Potato PC и Easy по всем числовым полям.
        Assert.True(potato.GenerationSpeed <= anbernic.GenerationSpeed && anbernic.GenerationSpeed <= easy.GenerationSpeed);
        Assert.True(potato.StreamingBudget <= anbernic.StreamingBudget && anbernic.StreamingBudget <= easy.StreamingBudget);
        Assert.True(potato.ObjectDistance <= anbernic.ObjectDistance && anbernic.ObjectDistance <= easy.ObjectDistance);
        Assert.True(potato.MaxActiveObjects <= anbernic.MaxActiveObjects && anbernic.MaxActiveObjects <= easy.MaxActiveObjects);
        Assert.True(potato.ChunkBudget <= anbernic.ChunkBudget && anbernic.ChunkBudget <= easy.ChunkBudget);
        Assert.True(potato.RenderScale <= anbernic.RenderScale && anbernic.RenderScale <= easy.RenderScale);
        Assert.True(potato.RamBudgetMb <= anbernic.RamBudgetMb && anbernic.RamBudgetMb <= easy.RamBudgetMb);
        Assert.True(potato.StarCount <= anbernic.StarCount && anbernic.StarCount <= easy.StarCount);
        Assert.True(potato.FpsLimit <= anbernic.FpsLimit && anbernic.FpsLimit <= easy.FpsLimit);
    }

    [Fact]
    public void SteamDeckPreset_HasUltraQualityWithPowerNuances()
    {
        WorldQualitySettings deck = WorldQualityPresets.Get(WorldQualityPreset.SteamDeck).Values;
        WorldQualitySettings dpt = WorldQualityPresets.Get(WorldQualityPreset.DptQuantumPc2).Values;
        WorldQualitySettings high = WorldQualityPresets.Get(WorldQualityPreset.HighSchool).Values;

        Assert.Equal(WorldQualitySettings.MaxLandLod, deck.LandLod);
        Assert.Equal(WorldQualitySettings.MaxObjectDetail, deck.ObjectDetail);
        Assert.Equal(WorldQualitySettings.MaxAtmosphereQuality, deck.AtmosphereQuality);
        Assert.Equal(WorldQualitySettings.MaxTerrainDetail, deck.TerrainDetail);
        Assert.Equal(WorldQualitySettings.MaxTextureDetail, deck.TextureDetail);
        Assert.Equal(WorldQualitySettings.MaxShadows, deck.Shadows);
        Assert.Equal(WorldQualitySettings.MaxRenderScale, deck.RenderScale);
        Assert.InRange(deck.FpsLimit, 1, 40);
        Assert.True(deck.FpsLimit < high.FpsLimit);
        Assert.True(deck.HasFpsLimit);
        Assert.True(deck.PowerSaving);
        Assert.True(deck.GenerationSpeed < dpt.GenerationSpeed);
        Assert.True(deck.GenerationRate < dpt.GenerationRate);
        Assert.True(deck.StreamingBudget < dpt.StreamingBudget);
        Assert.True(deck.ChunkBudget < dpt.ChunkBudget);
        Assert.True(deck.MaxActiveObjects < dpt.MaxActiveObjects);
        Assert.True(deck.RamBudgetMb < dpt.RamBudgetMb);
        Assert.True(deck.RamBudgetMb >= 1024);
        Assert.True(deck.EffectiveGenerationRate < dpt.EffectiveGenerationRate);
        Assert.True(deck.EffectiveStreamingBudget < dpt.EffectiveStreamingBudget);
    }

    [Fact]
    public void EasyGadalkaHighSchool_HaveExpectedTierIdentity()
    {
        WorldQualitySettings easy = WorldQualityPresets.Get(WorldQualityPreset.Easy).Values;
        WorldQualitySettings gadalka = WorldQualityPresets.Get(WorldQualityPreset.Gadalka).Values;
        WorldQualitySettings high = WorldQualityPresets.Get(WorldQualityPreset.HighSchool).Values;

        Assert.Equal(WorldQualitySettings.MinLandLod + 1, easy.LandLod);
        Assert.Equal(60, easy.FpsLimit);
        Assert.Equal(64, easy.RamBudgetMb);

        Assert.Equal(2, gadalka.LandLod);
        Assert.Equal(2, gadalka.ObjectDetail);
        Assert.Equal(128, gadalka.RamBudgetMb);
        Assert.Equal(60, gadalka.FpsLimit);

        Assert.Equal(3, high.LandLod);
        Assert.Equal(3, high.ObjectDetail);
        Assert.Equal(512, high.RamBudgetMb);
        Assert.Equal(120, high.FpsLimit);
        Assert.False(high.PowerSaving);
    }

    [Fact]
    public void Auto_ResolvesByLowSpecProfile()
    {
        var settings = new WorldQualitySettings();

        WorldQualitySettings desktop = settings.Resolve(lowSpec: false);
        WorldQualitySettings handheld = settings.Resolve(lowSpec: true);

        Assert.Equal(WorldQualityPreset.HighSchool, desktop.DetectPreset());
        Assert.Equal(WorldQualityPreset.HighSchool, desktop.Preset);
        Assert.Equal(WorldQualityPreset.IlyaAnbernic, handheld.DetectPreset());
        Assert.Equal(WorldQualityPreset.IlyaAnbernic, handheld.Preset);
        Assert.True(handheld.GenerationSpeed < desktop.GenerationSpeed);
        Assert.True(handheld.MaxActiveObjects < desktop.MaxActiveObjects);
        Assert.True(handheld.RamBudgetMb < desktop.RamBudgetMb);
        Assert.True(handheld.PowerSaving);
        Assert.Equal(WorldQualityPreset.Auto, settings.Preset);
    }

    [Fact]
    public void Auto_DoesNotOverrideManualCustomValues()
    {
        var settings = new WorldQualitySettings { LandLod = 4, RenderScale = 55 };
        settings.Normalize();

        WorldQualitySettings resolved = settings.Resolve(lowSpec: true);

        Assert.Equal(4, resolved.LandLod);
        Assert.Equal(55, resolved.RenderScale);
        Assert.Equal(WorldQualitySettings.DefaultMaxActiveObjects, resolved.MaxActiveObjects);
        Assert.Null(resolved.DetectPreset());
    }

    [Theory]
    [InlineData(WorldQualityPreset.Auto, false, WorldQualityPreset.HighSchool)]
    [InlineData(WorldQualityPreset.Auto, true, WorldQualityPreset.IlyaAnbernic)]
    [InlineData(WorldQualityPreset.PotatoPc, false, WorldQualityPreset.PotatoPc)]
    [InlineData(WorldQualityPreset.IlyaAnbernic, false, WorldQualityPreset.IlyaAnbernic)]
    [InlineData(WorldQualityPreset.Easy, true, WorldQualityPreset.Easy)]
    [InlineData(WorldQualityPreset.Gadalka, false, WorldQualityPreset.Gadalka)]
    [InlineData(WorldQualityPreset.HighSchool, true, WorldQualityPreset.HighSchool)]
    [InlineData(WorldQualityPreset.SteamDeck, true, WorldQualityPreset.SteamDeck)]
    [InlineData(WorldQualityPreset.DptQuantumPc2, true, WorldQualityPreset.DptQuantumPc2)]
    [InlineData((WorldQualityPreset)999, true, WorldQualityPreset.IlyaAnbernic)]
    [InlineData((WorldQualityPreset)999, false, WorldQualityPreset.HighSchool)]
    public void ApplyPreset_SetsCanonicalValuesAndKeepsRequestedTier(
        WorldQualityPreset requested,
        bool lowSpec,
        WorldQualityPreset expectedConcrete)
    {
        var settings = new WorldQualitySettings
        {
            GenerationSpeed = 1,
            GenerationRate = 99,
            StreamingBudget = 1,
            LandLod = 9,
            ObjectDetail = -5,
            ObjectDistance = 1,
            AtmosphereQuality = 77,
            TerrainDetail = -2,
            MaxActiveObjects = 1,
            ChunkBudget = 100,
            RenderScale = -10,
            FpsLimit = -5,
            Shadows = 99,
            Particles = -1,
            RamBudgetMb = 1,
            StarCount = 99999,
            DustDensity = 99,
            TextureDetail = -7,
            PowerSaving = true,
        };

        settings.ApplyPreset(requested, lowSpec);

        WorldQualityPreset expectedTier = requested == (WorldQualityPreset)999 ? WorldQualityPreset.Auto : requested;
        Assert.Equal(expectedTier, settings.Preset);
        Assert.Equal(expectedConcrete, settings.DetectPreset());
        Assert.True(WorldQualityPresets.Matches(settings, WorldQualityPresets.Get(expectedConcrete).Values));
        Assert.Equal(WorldQualitySettings.CurrentVersion, settings.Version);
    }

    [Fact]
    public void DetectPreset_ReturnsNullAfterManualChange()
    {
        var settings = new WorldQualitySettings();
        settings.ApplyPreset(WorldQualityPreset.Gadalka);
        Assert.Equal(WorldQualityPreset.Gadalka, settings.DetectPreset());

        settings.LandLod = 4;
        Assert.Null(settings.DetectPreset());
        Assert.Equal(WorldQualityPreset.Gadalka, settings.Preset);

        settings.ApplyPreset(WorldQualityPreset.SteamDeck);
        Assert.Equal(WorldQualityPreset.SteamDeck, settings.DetectPreset());
        settings.FpsLimit = 60;
        Assert.Null(settings.DetectPreset());

        settings.ApplyPreset(WorldQualityPreset.SteamDeck);
        settings.PowerSaving = false;
        Assert.Null(settings.DetectPreset());

        settings.ApplyPreset(WorldQualityPreset.IlyaAnbernic);
        settings.RenderScale = 55;
        Assert.Null(settings.DetectPreset());
    }

    [Fact]
    public void Normalize_ClampsRangesAndFixesBrokenValues()
    {
        var settings = new WorldQualitySettings
        {
            Version = 42,
            Preset = (WorldQualityPreset)123,
            GenerationSpeed = -100,
            GenerationRate = 0,
            StreamingBudget = 9999,
            LandLod = 99,
            ObjectDetail = -7,
            ObjectDistance = 0,
            AtmosphereQuality = 50,
            TerrainDetail = -1,
            MaxActiveObjects = 100000,
            ChunkBudget = 0,
            RenderScale = -20,
            FpsLimit = -30,
            Shadows = 99,
            Particles = -1,
            RamBudgetMb = 999999,
            StarCount = 0,
            DustDensity = 99,
            TextureDetail = -5,
            PowerSaving = true,
        };

        settings.Normalize();

        Assert.Equal(WorldQualitySettings.CurrentVersion, settings.Version);
        Assert.Equal(WorldQualityPreset.Auto, settings.Preset);
        Assert.Equal(WorldQualitySettings.MinGenerationSpeed, settings.GenerationSpeed);
        Assert.Equal(WorldQualitySettings.MinGenerationRate, settings.GenerationRate);
        Assert.Equal(WorldQualitySettings.MaxStreamingBudget, settings.StreamingBudget);
        Assert.Equal(WorldQualitySettings.MaxLandLod, settings.LandLod);
        Assert.Equal(WorldQualitySettings.MinObjectDetail, settings.ObjectDetail);
        Assert.Equal(WorldQualitySettings.MinObjectDistance, settings.ObjectDistance);
        Assert.Equal(WorldQualitySettings.MaxAtmosphereQuality, settings.AtmosphereQuality);
        Assert.Equal(WorldQualitySettings.MinTerrainDetail, settings.TerrainDetail);
        Assert.Equal(WorldQualitySettings.MaxMaxActiveObjects, settings.MaxActiveObjects);
        Assert.Equal(WorldQualitySettings.MinChunkBudget, settings.ChunkBudget);
        Assert.Equal(WorldQualitySettings.MinRenderScale, settings.RenderScale);
        Assert.Equal(WorldQualitySettings.MinFpsLimit, settings.FpsLimit);
        Assert.Equal(WorldQualitySettings.MaxShadows, settings.Shadows);
        Assert.Equal(WorldQualitySettings.MinParticles, settings.Particles);
        Assert.Equal(WorldQualitySettings.MaxRamBudgetMb, settings.RamBudgetMb);
        Assert.Equal(WorldQualitySettings.MinStarCount, settings.StarCount);
        Assert.Equal(WorldQualitySettings.MaxDustDensity, settings.DustDensity);
        Assert.Equal(WorldQualitySettings.MinTextureDetail, settings.TextureDetail);
        Assert.True(settings.PowerSaving);

        // Верхние/нижние границы новых полей с другой стороны.
        settings.Version = 0;
        settings.RenderScale = 999;
        settings.FpsLimit = 9999;
        settings.Shadows = -3;
        settings.Particles = 99;
        settings.RamBudgetMb = 1;
        settings.StarCount = 99999;
        settings.DustDensity = -2;
        settings.TextureDetail = 99;
        settings.Normalize();
        Assert.Equal(WorldQualitySettings.CurrentVersion, settings.Version);
        Assert.Equal(WorldQualitySettings.MaxRenderScale, settings.RenderScale);
        Assert.Equal(WorldQualitySettings.MaxFpsLimit, settings.FpsLimit);
        Assert.Equal(WorldQualitySettings.MinShadows, settings.Shadows);
        Assert.Equal(WorldQualitySettings.MaxParticles, settings.Particles);
        Assert.Equal(WorldQualitySettings.MinRamBudgetMb, settings.RamBudgetMb);
        Assert.Equal(WorldQualitySettings.MaxStarCount, settings.StarCount);
        Assert.Equal(WorldQualitySettings.MinDustDensity, settings.DustDensity);
        Assert.Equal(WorldQualitySettings.MaxTextureDetail, settings.TextureDetail);
    }

    [Fact]
    public void LegacyVersion1Json_MigratesNewFieldsByTier()
    {
        const string oldLowSpec =
            "{\"version\": 1, \"tier\": 1, \"generationSpeed\": 50, \"generationRate\": 1, \"streamingBudget\": 12,"
            + " \"landLod\": 0, \"objectDetail\": 0, \"objectDistance\": 25, \"atmosphereQuality\": 0,"
            + " \"terrainDetail\": 0, \"maxActiveObjects\": 24, \"chunkBudget\": 1}";
        Assert.True(WorldQualitySettings.TryFromJson(oldLowSpec, out WorldQualitySettings migratedLow));
        Assert.Equal(WorldQualitySettings.CurrentVersion, migratedLow.Version);
        Assert.Equal(WorldQualityPreset.PotatoPc, migratedLow.Preset);
        Assert.Equal(WorldQualityPreset.PotatoPc, migratedLow.DetectPreset());
        Assert.Equal(WorldQualitySettings.MinRamBudgetMb, migratedLow.RamBudgetMb);
        Assert.Equal(WorldQualitySettings.MinRenderScale, migratedLow.RenderScale);
        Assert.Equal(WorldQualitySettings.MinShadows, migratedLow.Shadows);
        Assert.False(migratedLow.PowerSaving);

        const string oldUltra =
            "{\"version\": 1, \"tier\": 5, \"generationSpeed\": 200, \"generationRate\": 16, \"streamingBudget\": 192,"
            + " \"landLod\": 4, \"objectDetail\": 3, \"objectDistance\": 200, \"atmosphereQuality\": 3,"
            + " \"terrainDetail\": 3, \"maxActiveObjects\": 512, \"chunkBudget\": 32}";
        Assert.True(WorldQualitySettings.TryFromJson(oldUltra, out WorldQualitySettings migratedUltra));
        Assert.Equal(WorldQualityPreset.DptQuantumPc2, migratedUltra.Preset);
        Assert.Equal(WorldQualityPreset.DptQuantumPc2, migratedUltra.DetectPreset());
        Assert.Equal(WorldQualitySettings.MaxRamBudgetMb, migratedUltra.RamBudgetMb);
        Assert.Equal(WorldQualitySettings.MaxGenerationRate, migratedUltra.GenerationRate);
        Assert.Equal(WorldQualitySettings.MaxMaxActiveObjects, migratedUltra.MaxActiveObjects);
        Assert.Equal(0, migratedUltra.FpsLimit);

        // Пользовательская правка старого пресета сохраняет старые поля, новые заполняются по tier.
        const string oldCustom =
            "{\"version\": 1, \"tier\": 3, \"generationSpeed\": 65, \"generationRate\": 4, \"landLod\": 1}";
        Assert.True(WorldQualitySettings.TryFromJson(oldCustom, out WorldQualitySettings custom));
        Assert.Equal(WorldQualityPreset.Gadalka, custom.Preset);
        Assert.Equal(65, custom.GenerationSpeed);
        Assert.Equal(4, custom.GenerationRate);
        Assert.Equal(1, custom.LandLod);
        WorldQualitySettings gadalka = WorldQualityPresets.Get(WorldQualityPreset.Gadalka).Values;
        Assert.Equal(gadalka.RamBudgetMb, custom.RamBudgetMb);
        Assert.Equal(gadalka.StarCount, custom.StarCount);
        Assert.Equal(gadalka.FpsLimit, custom.FpsLimit);
        Assert.Null(custom.DetectPreset());

        // Старый Auto (tier 0) с дефолтами High остаётся Auto и узнаётся как High School.
        const string oldAuto =
            "{\"version\": 1, \"tier\": 0, \"generationSpeed\": 150, \"generationRate\": 10, \"streamingBudget\": 96,"
            + " \"landLod\": 3, \"objectDetail\": 3, \"objectDistance\": 150, \"atmosphereQuality\": 2,"
            + " \"terrainDetail\": 2, \"maxActiveObjects\": 256, \"chunkBudget\": 16}";
        Assert.True(WorldQualitySettings.TryFromJson(oldAuto, out WorldQualitySettings auto));
        Assert.Equal(WorldQualityPreset.Auto, auto.Preset);
        Assert.Equal(WorldQualityPreset.HighSchool, auto.DetectPreset());
        Assert.Equal(WorldQualitySettings.DefaultRamBudgetMb, auto.RamBudgetMb);
        Assert.Equal(WorldQualityPreset.IlyaAnbernic, auto.Resolve(lowSpec: true).Preset);
    }

    [Fact]
    public void Clone_AndCopyFrom_AreIndependent()
    {
        var original = new WorldQualitySettings();
        original.ApplyPreset(WorldQualityPreset.SteamDeck);

        WorldQualitySettings clone = original.Clone();
        clone.LandLod = 0;
        clone.RenderScale = 55;
        clone.FpsLimit = 60;
        clone.RamBudgetMb = 64;
        clone.PowerSaving = false;
        clone.Preset = WorldQualityPreset.PotatoPc;

        Assert.Equal(4, original.LandLod);
        Assert.Equal(100, original.RenderScale);
        Assert.Equal(40, original.FpsLimit);
        Assert.Equal(1024, original.RamBudgetMb);
        Assert.True(original.PowerSaving);
        Assert.Equal(WorldQualityPreset.SteamDeck, original.Preset);

        var target = new WorldQualitySettings();
        target.CopyFrom(original);
        Assert.True(WorldQualityPresets.Matches(target, original));
        Assert.Equal(WorldQualityPreset.SteamDeck, target.Preset);
        Assert.Equal(40, target.FpsLimit);
        Assert.True(target.PowerSaving);
        Assert.Throws<ArgumentNullException>(() => target.CopyFrom(null!));
    }

    [Fact]
    public void JsonRoundTrip_IsCultureInvariantAndCamelCase()
    {
        var canonical = new WorldQualitySettings();
        canonical.ApplyPreset(WorldQualityPreset.SteamDeck);

        var original = new WorldQualitySettings();
        original.ApplyPreset(WorldQualityPreset.IlyaAnbernic);
        original.RenderScale = 55;
        original.FpsLimit = 45;
        original.RamBudgetMb = 96;
        original.PowerSaving = false;

        CultureInfo previousCulture = Thread.CurrentThread.CurrentCulture;
        CultureInfo previousUiCulture = Thread.CurrentThread.CurrentUICulture;
        try
        {
            Thread.CurrentThread.CurrentCulture = new CultureInfo("ru-RU");
            Thread.CurrentThread.CurrentUICulture = new CultureInfo("ru-RU");

            string canonicalJson = canonical.ToJson();
            Assert.Contains("\"version\": 2", canonicalJson);
            Assert.Contains("\"tier\": 6", canonicalJson);
            Assert.True(WorldQualitySettings.TryFromJson(canonicalJson, out WorldQualitySettings canonicalParsed));
            Assert.Equal(WorldQualityPreset.SteamDeck, canonicalParsed.Preset);
            Assert.Equal(WorldQualityPreset.SteamDeck, canonicalParsed.DetectPreset());
            Assert.True(WorldQualityPresets.Matches(canonical, canonicalParsed));
            Assert.Contains("\"powerSaving\": true", canonicalJson);

            string json = original.ToJson();
            Assert.Contains("\"version\": 2", json);
            Assert.Contains("\"tier\": 7", json);
            Assert.Contains("\"renderScale\": 55", json);
            Assert.Contains("\"fpsLimit\": 45", json);
            Assert.Contains("\"shadows\": 0", json);
            Assert.Contains("\"particles\": 0", json);
            Assert.Contains("\"ramBudgetMb\": 96", json);
            Assert.Contains("\"starCount\": 150", json);
            Assert.Contains("\"dustDensity\": 0", json);
            Assert.Contains("\"textureDetail\": 0", json);
            Assert.Contains("\"powerSaving\": false", json);
            Assert.DoesNotContain("preset", json, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Preset", json, StringComparison.Ordinal);

            Assert.True(WorldQualitySettings.TryFromJson(json, out WorldQualitySettings parsed));
            Assert.Equal(original.Version, parsed.Version);
            Assert.Equal(original.Preset, parsed.Preset);
            Assert.Equal(original.RenderScale, parsed.RenderScale);
            Assert.Equal(original.FpsLimit, parsed.FpsLimit);
            Assert.Equal(original.RamBudgetMb, parsed.RamBudgetMb);
            Assert.Equal(original.PowerSaving, parsed.PowerSaving);
            Assert.True(WorldQualityPresets.Matches(original, parsed));
            Assert.Null(parsed.DetectPreset());
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = previousCulture;
            Thread.CurrentThread.CurrentUICulture = previousUiCulture;
        }
    }

    [Fact]
    public void InvalidOrPartialJson_FallsBackSafely()
    {
        Assert.False(WorldQualitySettings.TryFromJson(null, out WorldQualitySettings fromNull));
        Assert.Equal(WorldQualityPreset.Auto, fromNull.Preset);
        Assert.Equal(WorldQualitySettings.DefaultGenerationSpeed, fromNull.GenerationSpeed);
        Assert.Equal(WorldQualitySettings.DefaultRamBudgetMb, fromNull.RamBudgetMb);

        Assert.False(WorldQualitySettings.TryFromJson("", out _));
        Assert.False(WorldQualitySettings.TryFromJson("{ not json", out WorldQualitySettings fromBroken));
        Assert.Equal(WorldQualitySettings.DefaultLandLod, fromBroken.LandLod);
        Assert.False(WorldQualitySettings.TryFromJson("null", out _));
        Assert.False(WorldQualitySettings.TryFromJson("[]", out _));
        Assert.False(WorldQualitySettings.TryFromJson("{\"generationSpeed\": \"not-a-number\"}", out _));
        Assert.False(WorldQualitySettings.TryFromJson("{\"generationSpeed\": 1e999}", out _));

        const string partial =
            "{\"version\": 99, \"tier\": 77, \"generationSpeed\": 999, \"landLod\": -3, \"renderScale\": 999,"
            + " \"fpsLimit\": -10, \"shadows\": 9, \"particles\": 9, \"ramBudgetMb\": 999999, \"starCount\": 1,"
            + " \"dustDensity\": 9, \"textureDetail\": -5, \"unknownField\": 42}";
        Assert.True(WorldQualitySettings.TryFromJson(partial, out WorldQualitySettings parsed));
        Assert.Equal(WorldQualitySettings.CurrentVersion, parsed.Version);
        Assert.Equal(WorldQualityPreset.Auto, parsed.Preset);
        Assert.Equal(WorldQualitySettings.MaxGenerationSpeed, parsed.GenerationSpeed);
        Assert.Equal(WorldQualitySettings.MinLandLod, parsed.LandLod);
        Assert.Equal(WorldQualitySettings.MaxRenderScale, parsed.RenderScale);
        Assert.Equal(WorldQualitySettings.MinFpsLimit, parsed.FpsLimit);
        Assert.Equal(WorldQualitySettings.MaxShadows, parsed.Shadows);
        Assert.Equal(WorldQualitySettings.MaxParticles, parsed.Particles);
        Assert.Equal(WorldQualitySettings.MaxRamBudgetMb, parsed.RamBudgetMb);
        Assert.Equal(WorldQualitySettings.MinStarCount, parsed.StarCount);
        Assert.Equal(WorldQualitySettings.MaxDustDensity, parsed.DustDensity);
        Assert.Equal(WorldQualitySettings.MinTextureDetail, parsed.TextureDetail);
        Assert.Equal(WorldQualitySettings.DefaultObjectDetail, parsed.ObjectDetail);
        Assert.False(parsed.PowerSaving);

        // Числа строками и комментарии/висячие запятые допускаются общими опциями JSON.
        const string lenient = "{ /* comment */ \"generationSpeed\": \"175\", \"renderScale\": \"75\", \"chunkBudget\": 8, }";
        Assert.True(WorldQualitySettings.TryFromJson(lenient, out WorldQualitySettings lenientParsed));
        Assert.Equal(175, lenientParsed.GenerationSpeed);
        Assert.Equal(75, lenientParsed.RenderScale);
        Assert.Equal(8, lenientParsed.ChunkBudget);
    }

    [Fact]
    public void GameSettings_RoundTripsWorldQualityAndKeepsOldFilesCompatible()
    {
        // Старый settings.json без секции worldQuality получает Auto + дефолты High School.
        const string oldJson = "{\"masterVolume\": 0.5, \"muted\": true}";
        Assert.True(GameSettings.TryFromJson(oldJson, out GameSettings old));
        Assert.NotNull(old.WorldQuality);
        Assert.Equal(WorldQualityPreset.Auto, old.WorldQuality.Preset);
        Assert.Equal(WorldQualityPreset.HighSchool, old.WorldQuality.DetectPreset());
        Assert.Equal(0.5f, old.MasterVolume, 5);
        Assert.True(old.Muted);

        var settings = new GameSettings();
        settings.WorldQuality.ApplyPreset(WorldQualityPreset.SteamDeck);
        settings.WorldQuality.FpsLimit = 50;

        string json = settings.ToJson();
        Assert.Contains("\"worldQuality\"", json);
        Assert.Contains("\"tier\": 6", json);
        Assert.Contains("\"powerSaving\": true", json);
        Assert.DoesNotContain("preset", json, StringComparison.OrdinalIgnoreCase);

        Assert.True(GameSettings.TryFromJson(json, out GameSettings parsed));
        Assert.Equal(WorldQualityPreset.SteamDeck, parsed.WorldQuality.Preset);
        Assert.Equal(50, parsed.WorldQuality.FpsLimit);
        Assert.True(WorldQualityPresets.Matches(settings.WorldQuality, parsed.WorldQuality));

        // Клон не разделяет вложенный объект качества мира.
        GameSettings clone = settings.Clone();
        clone.WorldQuality.LandLod = 0;
        clone.WorldQuality.RamBudgetMb = 32;
        clone.WorldQuality.PowerSaving = false;
        Assert.Equal(4, settings.WorldQuality.LandLod);
        Assert.Equal(1024, settings.WorldQuality.RamBudgetMb);
        Assert.True(settings.WorldQuality.PowerSaving);
        Assert.Equal(0, clone.WorldQuality.LandLod);
        Assert.Equal(32, clone.WorldQuality.RamBudgetMb);

        // Нулевая/битая секция в JSON нормализуется, а не роняет загрузку.
        const string brokenSection =
            "{\"worldQuality\": {\"version\": 2, \"tier\": 99, \"landLod\": 999, \"maxActiveObjects\": -5,"
            + " \"ramBudgetMb\": 1, \"shadows\": 99}}";
        Assert.True(GameSettings.TryFromJson(brokenSection, out GameSettings normalized));
        Assert.Equal(WorldQualityPreset.Auto, normalized.WorldQuality.Preset);
        Assert.Equal(WorldQualitySettings.MaxLandLod, normalized.WorldQuality.LandLod);
        Assert.Equal(WorldQualitySettings.MinMaxActiveObjects, normalized.WorldQuality.MaxActiveObjects);
        Assert.Equal(WorldQualitySettings.MinRamBudgetMb, normalized.WorldQuality.RamBudgetMb);
        Assert.Equal(WorldQualitySettings.MaxShadows, normalized.WorldQuality.Shadows);
        Assert.Equal(WorldQualitySettings.CurrentVersion, normalized.WorldQuality.Version);

        Assert.True(GameSettings.TryFromJson("{\"worldQuality\": null}", out GameSettings nullSection));
        Assert.Equal(WorldQualityPreset.Auto, nullSection.WorldQuality.Preset);

        var withNull = new GameSettings { WorldQuality = null! };
        withNull.Normalize();
        Assert.NotNull(withNull.WorldQuality);

        // Старый worldQuality версии 1 в общем settings.json тоже мигрирует.
        const string oldGameJson =
            "{\"masterVolume\": 0.5, \"worldQuality\": {\"version\": 1, \"tier\": 1, \"generationSpeed\": 50,"
            + " \"generationRate\": 1, \"streamingBudget\": 12, \"landLod\": 0, \"objectDetail\": 0,"
            + " \"objectDistance\": 25, \"atmosphereQuality\": 0, \"terrainDetail\": 0,"
            + " \"maxActiveObjects\": 24, \"chunkBudget\": 1}}";
        Assert.True(GameSettings.TryFromJson(oldGameJson, out GameSettings legacyGame));
        Assert.Equal(WorldQualityPreset.PotatoPc, legacyGame.WorldQuality.Preset);
        Assert.Equal(WorldQualityPreset.PotatoPc, legacyGame.WorldQuality.DetectPreset());
        Assert.Equal(WorldQualitySettings.CurrentVersion, legacyGame.WorldQuality.Version);
    }

    [Fact]
    public void EffectiveFormulas_AreDerivedFromFields()
    {
        WorldQualitySettings settings = WorldQualityPresets.Get(WorldQualityPreset.Gadalka).Values.Clone();

        Assert.Equal(1.0, settings.LandLodFactor, 5);
        Assert.Equal(1.0, settings.ObjectDistanceScale, 5);
        Assert.Equal(0.8, settings.RenderScaleFactor, 5);
        Assert.Equal(6.0, settings.EffectiveGenerationRate, 5);
        Assert.Equal(48.0, settings.EffectiveStreamingBudget, 5);
        Assert.Equal(4, settings.TerrainOctaves);
        Assert.Equal(12, settings.AtmosphereSteps);
        Assert.Equal(60, settings.EffectiveFpsLimit);
        Assert.True(settings.HasFpsLimit);
        Assert.Equal(1.0 / 3.0, settings.ParticleDensity, 5);

        settings.GenerationSpeed = 200;
        Assert.Equal(12.0, settings.EffectiveGenerationRate, 5);
        Assert.Equal(96.0, settings.EffectiveStreamingBudget, 5);

        WorldQualitySettings potato = WorldQualityPresets.Get(WorldQualityPreset.PotatoPc).Values;
        Assert.Equal(0.25, potato.LandLodFactor, 5);
        Assert.Equal(0.5, potato.RenderScaleFactor, 5);
        Assert.Equal(8, potato.AtmosphereSteps);
        Assert.Equal(2, potato.TerrainOctaves);
        Assert.Equal(30, potato.EffectiveFpsLimit);
        Assert.Equal(0.0, potato.ParticleDensity, 5);

        WorldQualitySettings dpt = WorldQualityPresets.Get(WorldQualityPreset.DptQuantumPc2).Values;
        Assert.Equal(2.0, dpt.LandLodFactor, 5);
        Assert.Equal(1.0, dpt.RenderScaleFactor, 5);
        Assert.Equal(24, dpt.AtmosphereSteps);
        Assert.Equal(5, dpt.TerrainOctaves);
        Assert.Equal(0, dpt.EffectiveFpsLimit);
        Assert.Equal(1.0, dpt.ParticleDensity, 5);

        WorldQualitySettings deck = WorldQualityPresets.Get(WorldQualityPreset.SteamDeck).Values;
        Assert.Equal(1.0, deck.RenderScaleFactor, 5);
        Assert.Equal(40, deck.EffectiveFpsLimit);
        Assert.Equal(2.0 / 3.0, deck.ParticleDensity, 5);
    }

    [Fact]
    public void TitlesAndCycle_WrapAround()
    {
        Assert.Equal("Авто (High School)", WorldQualityPresets.DisplayTitle(WorldQualityPreset.Auto, lowSpec: false));
        Assert.Equal("Авто (Илья Anbernic)", WorldQualityPresets.DisplayTitle(WorldQualityPreset.Auto, lowSpec: true));
        Assert.Equal("Potato PC", WorldQualityPresets.DisplayTitle(WorldQualityPreset.PotatoPc, lowSpec: false));
        Assert.Equal("Илья Anbernic", WorldQualityPresets.DisplayTitle(WorldQualityPreset.IlyaAnbernic, lowSpec: true));
        Assert.Equal("Easy", WorldQualityPresets.DisplayTitle(WorldQualityPreset.Easy, lowSpec: false));
        Assert.Equal("Гадалка", WorldQualityPresets.DisplayTitle(WorldQualityPreset.Gadalka, lowSpec: false));
        Assert.Equal("High School", WorldQualityPresets.DisplayTitle(WorldQualityPreset.HighSchool, lowSpec: true));
        Assert.Equal("Steam Deck", WorldQualityPresets.DisplayTitle(WorldQualityPreset.SteamDeck, lowSpec: false));
        Assert.Equal("DPT Quantum PC2", WorldQualityPresets.DisplayTitle(WorldQualityPreset.DptQuantumPc2, lowSpec: true));
        Assert.Equal("Авто", WorldQualityPresets.DisplayTitle((WorldQualityPreset)999, lowSpec: false));

        Assert.Equal(WorldQualityPreset.PotatoPc, WorldQualityPresets.NextPreset(WorldQualityPreset.Auto, 1));
        Assert.Equal(WorldQualityPreset.IlyaAnbernic, WorldQualityPresets.NextPreset(WorldQualityPreset.PotatoPc, 1));
        Assert.Equal(WorldQualityPreset.Easy, WorldQualityPresets.NextPreset(WorldQualityPreset.IlyaAnbernic, 1));
        Assert.Equal(WorldQualityPreset.Gadalka, WorldQualityPresets.NextPreset(WorldQualityPreset.Easy, 1));
        Assert.Equal(WorldQualityPreset.HighSchool, WorldQualityPresets.NextPreset(WorldQualityPreset.Gadalka, 1));
        Assert.Equal(WorldQualityPreset.SteamDeck, WorldQualityPresets.NextPreset(WorldQualityPreset.HighSchool, 1));
        Assert.Equal(WorldQualityPreset.DptQuantumPc2, WorldQualityPresets.NextPreset(WorldQualityPreset.SteamDeck, 1));
        Assert.Equal(WorldQualityPreset.Auto, WorldQualityPresets.NextPreset(WorldQualityPreset.DptQuantumPc2, 1));
        Assert.Equal(WorldQualityPreset.DptQuantumPc2, WorldQualityPresets.NextPreset(WorldQualityPreset.Auto, -1));
        Assert.Equal(WorldQualityPreset.PotatoPc, WorldQualityPresets.NextPreset((WorldQualityPreset)999, 1));
        Assert.Equal(WorldQualityPreset.DptQuantumPc2, WorldQualityPresets.NextPreset((WorldQualityPreset)999, -1));
        Assert.Same(WorldQualityPresets.Get(WorldQualityPreset.Auto), WorldQualityPresets.Get((WorldQualityPreset)999));
    }
}
