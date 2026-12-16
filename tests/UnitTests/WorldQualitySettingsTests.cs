using System;
using System.Globalization;
using System.Threading;
using DarkSpace.Core.Audio;
using DarkSpace.Core.UI;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Юнит-тесты настроек качества мира (SpaceEngine-стиль): пресеты, авто-выбор по LowSpec,
/// клампы/нормализация, копирование, JSON round-trip и обратная совместимость <see cref="GameSettings"/>.
/// </summary>
public sealed class WorldQualitySettingsTests
{
    [Fact]
    public void Defaults_MatchAutoHighPreset()
    {
        var settings = new WorldQualitySettings();

        Assert.Equal(WorldQualitySettings.CurrentVersion, settings.Version);
        Assert.Equal(WorldQualityPreset.Auto, settings.Preset);
        Assert.Equal(WorldQualityPreset.High, settings.DetectPreset());

        WorldQualitySettings high = WorldQualityPresets.Get(WorldQualityPreset.High).Values;
        Assert.True(WorldQualityPresets.Matches(settings, high));
        Assert.Equal(150, settings.GenerationSpeed);
        Assert.Equal(3, settings.LandLod);
        Assert.Equal(2, settings.AtmosphereQuality);
        Assert.Equal(2, settings.TerrainDetail);
        Assert.Equal(3, settings.ObjectDetail);
        Assert.Equal(256, settings.MaxActiveObjects);
    }

    [Fact]
    public void Presets_AreInRangeMonotonicAndDetectable()
    {
        int previousSpeed = 0;
        int previousObjects = 0;
        int previousChunks = 0;
        foreach (WorldQualityPreset preset in WorldQualityPresets.ConcretePresets)
        {
            WorldQualityPresetInfo info = WorldQualityPresets.Get(preset);
            Assert.Equal(preset, info.Id);
            Assert.False(string.IsNullOrWhiteSpace(info.Title));
            Assert.False(string.IsNullOrWhiteSpace(info.Hint));

            WorldQualitySettings values = info.Values;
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

            Assert.True(values.GenerationSpeed > previousSpeed);
            Assert.True(values.MaxActiveObjects > previousObjects);
            Assert.True(values.ChunkBudget > previousChunks);
            previousSpeed = values.GenerationSpeed;
            previousObjects = values.MaxActiveObjects;
            previousChunks = values.ChunkBudget;
        }

        Assert.Equal(5, WorldQualityPresets.ConcretePresets.Count);
        Assert.Equal(6, WorldQualityPresets.All.Count);
    }

    [Fact]
    public void LowSpecPreset_IsMinimumForWeakHandhelds()
    {
        WorldQualitySettings lowSpec = WorldQualityPresets.Get(WorldQualityPreset.LowSpec).Values;

        Assert.Equal(WorldQualitySettings.MinGenerationSpeed, lowSpec.GenerationSpeed);
        Assert.Equal(WorldQualitySettings.MinLandLod, lowSpec.LandLod);
        Assert.Equal(WorldQualitySettings.MinObjectDetail, lowSpec.ObjectDetail);
        Assert.Equal(WorldQualitySettings.MinObjectDistance, lowSpec.ObjectDistance);
        Assert.Equal(WorldQualitySettings.MinAtmosphereQuality, lowSpec.AtmosphereQuality);
        Assert.Equal(WorldQualitySettings.MinTerrainDetail, lowSpec.TerrainDetail);
        Assert.Equal(WorldQualitySettings.MinChunkBudget, lowSpec.ChunkBudget);
        Assert.True(lowSpec.MaxActiveObjects <= 32);
        Assert.True(lowSpec.EffectiveGenerationRate < 1.0);
        Assert.True(lowSpec.EffectiveStreamingBudget < 12.0);
    }

    [Fact]
    public void Auto_ResolvesByLowSpecProfile()
    {
        var settings = new WorldQualitySettings();

        WorldQualitySettings desktop = settings.Resolve(lowSpec: false);
        WorldQualitySettings handheld = settings.Resolve(lowSpec: true);

        Assert.Equal(WorldQualityPreset.High, desktop.DetectPreset());
        Assert.Equal(WorldQualityPreset.High, desktop.Preset);
        Assert.Equal(WorldQualityPreset.LowSpec, handheld.DetectPreset());
        Assert.Equal(WorldQualityPreset.LowSpec, handheld.Preset);
        Assert.True(handheld.GenerationSpeed < desktop.GenerationSpeed);
        Assert.True(handheld.MaxActiveObjects < desktop.MaxActiveObjects);
        Assert.Equal(WorldQualityPreset.Auto, settings.Preset);
    }

    [Fact]
    public void Auto_DoesNotOverrideManualCustomValues()
    {
        var settings = new WorldQualitySettings { LandLod = 4 };
        settings.Normalize();

        WorldQualitySettings resolved = settings.Resolve(lowSpec: true);

        Assert.Equal(4, resolved.LandLod);
        Assert.Equal(WorldQualitySettings.DefaultMaxActiveObjects, resolved.MaxActiveObjects);
        Assert.Null(resolved.DetectPreset());
    }

    [Theory]
    [InlineData(WorldQualityPreset.Auto, false, WorldQualityPreset.High)]
    [InlineData(WorldQualityPreset.Auto, true, WorldQualityPreset.LowSpec)]
    [InlineData(WorldQualityPreset.LowSpec, false, WorldQualityPreset.LowSpec)]
    [InlineData(WorldQualityPreset.Low, false, WorldQualityPreset.Low)]
    [InlineData(WorldQualityPreset.Medium, false, WorldQualityPreset.Medium)]
    [InlineData(WorldQualityPreset.High, true, WorldQualityPreset.High)]
    [InlineData(WorldQualityPreset.Ultra, true, WorldQualityPreset.Ultra)]
    [InlineData((WorldQualityPreset)999, true, WorldQualityPreset.LowSpec)]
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
        settings.ApplyPreset(WorldQualityPreset.Medium);
        Assert.Equal(WorldQualityPreset.Medium, settings.DetectPreset());

        settings.LandLod = 4;
        Assert.Null(settings.DetectPreset());

        // Пресет остаётся выбранным (Medium), пока пользователь не сменит его вручную.
        Assert.Equal(WorldQualityPreset.Medium, settings.Preset);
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

        settings.Version = 0;
        settings.Normalize();
        Assert.Equal(WorldQualitySettings.CurrentVersion, settings.Version);
    }

    [Fact]
    public void Clone_AndCopyFrom_AreIndependent()
    {
        var original = new WorldQualitySettings();
        original.ApplyPreset(WorldQualityPreset.Ultra);

        WorldQualitySettings clone = original.Clone();
        clone.LandLod = 0;
        clone.Preset = WorldQualityPreset.LowSpec;

        Assert.Equal(4, original.LandLod);
        Assert.Equal(WorldQualityPreset.Ultra, original.Preset);

        var target = new WorldQualitySettings();
        target.CopyFrom(original);
        Assert.True(WorldQualityPresets.Matches(target, original));
        Assert.Equal(WorldQualityPreset.Ultra, target.Preset);
        Assert.Throws<ArgumentNullException>(() => target.CopyFrom(null!));
    }

    [Fact]
    public void JsonRoundTrip_IsCultureInvariantAndCamelCase()
    {
        var original = new WorldQualitySettings();
        original.ApplyPreset(WorldQualityPreset.LowSpec);
        original.LandLod = 2;

        CultureInfo previousCulture = Thread.CurrentThread.CurrentCulture;
        CultureInfo previousUiCulture = Thread.CurrentThread.CurrentUICulture;
        try
        {
            Thread.CurrentThread.CurrentCulture = new CultureInfo("ru-RU");
            Thread.CurrentThread.CurrentUICulture = new CultureInfo("ru-RU");
            string json = original.ToJson();

            Assert.Contains("\"version\": 1", json);
            Assert.Contains("\"tier\": 1", json);
            Assert.Contains("\"generationSpeed\": 50", json);
            Assert.Contains("\"landLod\": 2", json);
            Assert.Contains("\"maxActiveObjects\": 24", json);
            Assert.DoesNotContain("preset", json, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Preset", json, StringComparison.Ordinal);

            Assert.True(WorldQualitySettings.TryFromJson(json, out WorldQualitySettings parsed));
            Assert.Equal(original.Version, parsed.Version);
            Assert.Equal(original.Preset, parsed.Preset);
            Assert.Equal(original.LandLod, parsed.LandLod);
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

        Assert.False(WorldQualitySettings.TryFromJson("", out _));
        Assert.False(WorldQualitySettings.TryFromJson("{ not json", out WorldQualitySettings fromBroken));
        Assert.Equal(WorldQualitySettings.DefaultLandLod, fromBroken.LandLod);
        Assert.False(WorldQualitySettings.TryFromJson("null", out _));
        Assert.False(WorldQualitySettings.TryFromJson("[]", out _));
        Assert.False(WorldQualitySettings.TryFromJson("{\"generationSpeed\": \"not-a-number\"}", out _));
        Assert.False(WorldQualitySettings.TryFromJson("{\"generationSpeed\": 1e999}", out _));

        const string partial = "{\"version\": 99, \"tier\": 77, \"generationSpeed\": 999, \"landLod\": -3, \"unknownField\": 42}";
        Assert.True(WorldQualitySettings.TryFromJson(partial, out WorldQualitySettings parsed));
        Assert.Equal(WorldQualitySettings.CurrentVersion, parsed.Version);
        Assert.Equal(WorldQualityPreset.Auto, parsed.Preset);
        Assert.Equal(WorldQualitySettings.MaxGenerationSpeed, parsed.GenerationSpeed);
        Assert.Equal(WorldQualitySettings.MinLandLod, parsed.LandLod);
        Assert.Equal(WorldQualitySettings.DefaultObjectDetail, parsed.ObjectDetail);

        // Числа строками и комментарии/висячие запятые допускаются общими опциями JSON.
        const string lenient = "{ /* comment */ \"generationSpeed\": \"175\", \"chunkBudget\": 8, }";
        Assert.True(WorldQualitySettings.TryFromJson(lenient, out WorldQualitySettings lenientParsed));
        Assert.Equal(175, lenientParsed.GenerationSpeed);
        Assert.Equal(8, lenientParsed.ChunkBudget);
    }

    [Fact]
    public void GameSettings_RoundTripsWorldQualityAndKeepsOldFilesCompatible()
    {
        // Старый settings.json без секции worldQuality получает Auto + дефолты High.
        const string oldJson = "{\"masterVolume\": 0.5, \"muted\": true}";
        Assert.True(GameSettings.TryFromJson(oldJson, out GameSettings old));
        Assert.NotNull(old.WorldQuality);
        Assert.Equal(WorldQualityPreset.Auto, old.WorldQuality.Preset);
        Assert.Equal(WorldQualityPreset.High, old.WorldQuality.DetectPreset());
        Assert.Equal(0.5f, old.MasterVolume, 5);
        Assert.True(old.Muted);

        var settings = new GameSettings();
        settings.WorldQuality.ApplyPreset(WorldQualityPreset.LowSpec);
        settings.WorldQuality.GenerationSpeed = 65;

        string json = settings.ToJson();
        Assert.Contains("\"worldQuality\"", json);
        Assert.Contains("\"tier\": 1", json);
        Assert.DoesNotContain("preset", json, StringComparison.OrdinalIgnoreCase);

        Assert.True(GameSettings.TryFromJson(json, out GameSettings parsed));
        Assert.Equal(WorldQualityPreset.LowSpec, parsed.WorldQuality.Preset);
        Assert.Equal(65, parsed.WorldQuality.GenerationSpeed);
        Assert.True(WorldQualityPresets.Matches(settings.WorldQuality, parsed.WorldQuality));

        // Клон не разделяет вложенный объект качества мира.
        GameSettings clone = settings.Clone();
        clone.WorldQuality.LandLod = 4;
        Assert.Equal(0, settings.WorldQuality.LandLod);
        Assert.Equal(4, clone.WorldQuality.LandLod);

        // Нулевая/битая секция в JSON нормализуется, а не роняет загрузку.
        const string brokenSection = "{\"worldQuality\": {\"tier\": 99, \"landLod\": 999, \"maxActiveObjects\": -5}}";
        Assert.True(GameSettings.TryFromJson(brokenSection, out GameSettings normalized));
        Assert.Equal(WorldQualityPreset.Auto, normalized.WorldQuality.Preset);
        Assert.Equal(WorldQualitySettings.MaxLandLod, normalized.WorldQuality.LandLod);
        Assert.Equal(WorldQualitySettings.MinMaxActiveObjects, normalized.WorldQuality.MaxActiveObjects);

        Assert.True(GameSettings.TryFromJson("{\"worldQuality\": null}", out GameSettings nullSection));
        Assert.Equal(WorldQualityPreset.Auto, nullSection.WorldQuality.Preset);

        var withNull = new GameSettings { WorldQuality = null! };
        withNull.Normalize();
        Assert.NotNull(withNull.WorldQuality);
    }

    [Fact]
    public void EffectiveFormulas_AreDerivedFromFields()
    {
        WorldQualitySettings settings = WorldQualityPresets.Get(WorldQualityPreset.Medium).Values;

        Assert.Equal(1.0, settings.LandLodFactor, 5);
        Assert.Equal(1.0, settings.ObjectDistanceScale, 5);
        Assert.Equal(6.0, settings.EffectiveGenerationRate, 5);
        Assert.Equal(48.0, settings.EffectiveStreamingBudget, 5);
        Assert.Equal(4, settings.TerrainOctaves);
        Assert.Equal(12, settings.AtmosphereSteps);

        settings.GenerationSpeed = 200;
        Assert.Equal(12.0, settings.EffectiveGenerationRate, 5);
        Assert.Equal(96.0, settings.EffectiveStreamingBudget, 5);

        Assert.Equal(0.25, WorldQualityPresets.Get(WorldQualityPreset.LowSpec).Values.LandLodFactor, 5);
        Assert.Equal(2.0, WorldQualityPresets.Get(WorldQualityPreset.Ultra).Values.LandLodFactor, 5);
        Assert.Equal(8, WorldQualityPresets.Get(WorldQualityPreset.LowSpec).Values.AtmosphereSteps);
        Assert.Equal(24, WorldQualityPresets.Get(WorldQualityPreset.Ultra).Values.AtmosphereSteps);
        Assert.Equal(2, WorldQualityPresets.Get(WorldQualityPreset.LowSpec).Values.TerrainOctaves);
        Assert.Equal(5, WorldQualityPresets.Get(WorldQualityPreset.Ultra).Values.TerrainOctaves);
    }

    [Fact]
    public void TitlesAndCycle_WrapAround()
    {
        Assert.Equal("Авто (Высокое)", WorldQualityPresets.DisplayTitle(WorldQualityPreset.Auto, lowSpec: false));
        Assert.Equal("Авто (LowSpec)", WorldQualityPresets.DisplayTitle(WorldQualityPreset.Auto, lowSpec: true));
        Assert.Equal("LowSpec", WorldQualityPresets.DisplayTitle(WorldQualityPreset.LowSpec, lowSpec: false));

        Assert.Equal(WorldQualityPreset.LowSpec, WorldQualityPresets.NextPreset(WorldQualityPreset.Auto, 1));
        Assert.Equal(WorldQualityPreset.Auto, WorldQualityPresets.NextPreset(WorldQualityPreset.Ultra, 1));
        Assert.Equal(WorldQualityPreset.Ultra, WorldQualityPresets.NextPreset(WorldQualityPreset.Auto, -1));
        Assert.Equal(WorldQualityPreset.LowSpec, WorldQualityPresets.NextPreset((WorldQualityPreset)999, 1));
        Assert.Same(WorldQualityPresets.Get(WorldQualityPreset.Auto), WorldQualityPresets.Get((WorldQualityPreset)999));
    }
}
