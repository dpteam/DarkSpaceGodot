using System;
using System.Globalization;
using System.Threading;
using DarkSpace.Core.Audio;
using DarkSpace.Core.UI;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Юнит-тесты модели визуальных эффектов: дефолты (совпадают с прежним видом игры),
/// клампы/NaN/∞, JSON round-trip без зависимости от культуры, повреждённый JSON,
/// миграция схемы версии 1 и контракт <see cref="VisualEffectsProfile"/> (выключенный
/// переключатель даёт ноль, режимы сглаживания маппятся в ординалы движка).
/// </summary>
public sealed class VisualEffectsSettingsTests
{
    [Fact]
    public void Defaults_PreserveLegacyLook()
    {
        var settings = new VisualEffectsSettings();

        Assert.Equal(VisualEffectsSettings.CurrentVersion, settings.Version);
        Assert.Equal(2, VisualEffectsSettings.CurrentVersion);
        Assert.Equal(2, settings.PixelSize);
        Assert.Equal(14, settings.ColorLevels);
        Assert.Equal(0.35f, settings.DitherStrength, 5);
        Assert.Equal(0.03f, settings.ScanlineStrength, 5);
        Assert.Equal(0.16f, settings.VignetteStrength, 5);

        Assert.True(settings.DitheringEnabled);
        Assert.True(settings.ColorDepthEnabled);
        Assert.True(settings.ScanlinesEnabled);
        Assert.True(settings.VignetteEnabled);
        Assert.True(settings.ZDepthEnabled);
        Assert.True(settings.VertexJitterEnabled);
        Assert.False(settings.TextureFilteringEnabled);

        // Новые пост-эффекты по умолчанию выключены — первый запуск выглядит как раньше.
        Assert.False(settings.CrtCurvatureEnabled);
        Assert.False(settings.ScreenCurvatureEnabled);
        Assert.False(settings.GrainEnabled);
        Assert.False(settings.BloomEnabled);
        Assert.False(settings.ChromaticAberrationEnabled);
        Assert.False(settings.MotionBlurEnabled);

        Assert.True(settings.CameraShakeEnabled);
        Assert.True(settings.FlashesEnabled);
        Assert.True(settings.DamageVignetteEnabled);
        Assert.Equal(1f, settings.CameraShakeScale, 5);
        Assert.Equal(1f, settings.FlashIntensity, 5);

        Assert.Equal(VisualEffectsSettings.DefaultFieldOfView, settings.FieldOfView);
        Assert.Equal(AntiAliasingMode.Msaa2X, settings.AntiAliasing);
        Assert.True(settings.VsyncEnabled);
        Assert.Equal(100, settings.HudScalePercent);
        Assert.Equal(1f, settings.HudScaleFactor, 5);
        Assert.Equal(VisualEffectsSettings.DefaultSubtitleBackgroundOpacity, settings.SubtitleBackgroundOpacity, 5);
    }

    [Fact]
    public void Normalize_ClampsRepairsAndRejectsUnknownEnum()
    {
        var settings = new VisualEffectsSettings
        {
            PixelSize = 99,
            ColorLevels = -5,
            DitherStrength = 5f,
            ScanlineStrength = 2f,
            CrtCurvatureStrength = 7f,
            VignetteStrength = 3f,
            VertexJitterStrength = -1f,
            GrainStrength = 4f,
            BloomStrength = float.NaN,
            ChromaticAberrationStrength = float.PositiveInfinity,
            MotionBlurStrength = -0.5f,
            CameraShakeScale = 2f,
            FlashIntensity = float.NegativeInfinity,
            DamageVignetteStrength = 9f,
            FieldOfView = 500,
            HudScalePercent = -10,
            SubtitleBackgroundOpacity = 4f,
            AntiAliasing = (AntiAliasingMode)42,
            Version = 0,
        };

        settings.Normalize();

        Assert.Equal(VisualEffectsSettings.CurrentVersion, settings.Version);
        Assert.Equal(VisualEffectsSettings.MaxPixelSize, settings.PixelSize);
        Assert.Equal(VisualEffectsSettings.MinColorLevels, settings.ColorLevels);
        Assert.Equal(1f, settings.DitherStrength, 5);
        Assert.Equal(VisualEffectsSettings.MaxScanlineStrength, settings.ScanlineStrength, 5);
        Assert.Equal(VisualEffectsSettings.MaxCrtCurvatureStrength, settings.CrtCurvatureStrength, 5);
        Assert.Equal(VisualEffectsSettings.MaxVignetteStrength, settings.VignetteStrength, 5);
        Assert.Equal(0f, settings.VertexJitterStrength, 5);
        Assert.Equal(1f, settings.GrainStrength, 5);
        Assert.Equal(VisualEffectsSettings.DefaultBloomStrength, settings.BloomStrength, 5);
        Assert.Equal(VisualEffectsSettings.DefaultChromaticAberrationStrength, settings.ChromaticAberrationStrength, 5);
        Assert.Equal(0f, settings.MotionBlurStrength, 5);
        Assert.Equal(1f, settings.CameraShakeScale, 5);
        Assert.Equal(VisualEffectsSettings.DefaultFlashIntensity, settings.FlashIntensity, 5);
        Assert.Equal(1f, settings.DamageVignetteStrength, 5);
        Assert.Equal(VisualEffectsSettings.MaxFieldOfView, settings.FieldOfView);
        Assert.Equal(VisualEffectsSettings.MinHudScalePercent, settings.HudScalePercent);
        Assert.Equal(1f, settings.SubtitleBackgroundOpacity, 5);
        Assert.Equal(AntiAliasingMode.Msaa2X, settings.AntiAliasing);
    }

    [Fact]
    public void JsonRoundTrip_IsCultureInvariantAndClamped()
    {
        var original = new VisualEffectsSettings
        {
            DitheringEnabled = false,
            DitherStrength = 0.73f,
            ColorLevels = 9,
            PixelSize = 3,
            ScanlinesEnabled = false,
            GrainEnabled = true,
            GrainStrength = 0.42f,
            CrtCurvatureEnabled = true,
            CrtCurvatureStrength = 0.61f,
            FieldOfView = 96,
            AntiAliasing = AntiAliasingMode.Fxaa,
            VsyncEnabled = false,
            HudScalePercent = 125,
            SubtitleBackgroundOpacity = 0.4f,
        };

        CultureInfo previousCulture = Thread.CurrentThread.CurrentCulture;
        CultureInfo previousUiCulture = Thread.CurrentThread.CurrentUICulture;
        try
        {
            // Запятая как десятичный разделитель не должна ломать JSON.
            Thread.CurrentThread.CurrentCulture = new CultureInfo("ru-RU");
            Thread.CurrentThread.CurrentUICulture = new CultureInfo("ru-RU");

            string json = original.ToJson();
            Assert.Contains("\"ditherStrength\": 0.73", json);
            Assert.Contains("\"pixelSize\": 3", json);
            Assert.Contains("\"antiAliasing\": 1", json);
            Assert.Contains("\"hudScalePercent\": 125", json);

            Assert.True(VisualEffectsSettings.TryFromJson(json, out VisualEffectsSettings parsed));
            Assert.False(parsed.DitheringEnabled);
            Assert.Equal(0.73f, parsed.DitherStrength, 5);
            Assert.Equal(9, parsed.ColorLevels);
            Assert.Equal(3, parsed.PixelSize);
            Assert.False(parsed.ScanlinesEnabled);
            Assert.True(parsed.GrainEnabled);
            Assert.Equal(0.42f, parsed.GrainStrength, 5);
            Assert.True(parsed.CrtCurvatureEnabled);
            Assert.Equal(0.61f, parsed.CrtCurvatureStrength, 5);
            Assert.Equal(96, parsed.FieldOfView);
            Assert.Equal(AntiAliasingMode.Fxaa, parsed.AntiAliasing);
            Assert.False(parsed.VsyncEnabled);
            Assert.Equal(125, parsed.HudScalePercent);
            Assert.Equal(0.4f, parsed.SubtitleBackgroundOpacity, 5);
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = previousCulture;
            Thread.CurrentThread.CurrentUICulture = previousUiCulture;
        }
    }

    [Fact]
    public void TryFromJson_InvalidOrPartial_FallsBackSafely()
    {
        Assert.False(VisualEffectsSettings.TryFromJson(null, out VisualEffectsSettings fromNull));
        Assert.Equal(VisualEffectsSettings.DefaultPixelSize, fromNull.PixelSize);

        Assert.False(VisualEffectsSettings.TryFromJson(string.Empty, out _));
        Assert.False(VisualEffectsSettings.TryFromJson("{ broken", out VisualEffectsSettings fromBroken));
        Assert.Equal(VisualEffectsSettings.DefaultColorLevels, fromBroken.ColorLevels);
        Assert.False(VisualEffectsSettings.TryFromJson("null", out _));
        Assert.False(VisualEffectsSettings.TryFromJson("[]", out _));

        // Частичный JSON: отсутствующие поля — дефолты, выход за диапазон — кламп, мусор — игнор.
        const string partial = "{\"pixelSize\": 99, \"grainEnabled\": true, \"unknownField\": 1}";
        Assert.True(VisualEffectsSettings.TryFromJson(partial, out VisualEffectsSettings parsed));
        Assert.Equal(VisualEffectsSettings.MaxPixelSize, parsed.PixelSize);
        Assert.True(parsed.GrainEnabled);
        Assert.Equal(VisualEffectsSettings.DefaultColorLevels, parsed.ColorLevels);

        Assert.False(VisualEffectsSettings.TryFromJson("{\"grainStrength\": \"шум\"}", out _));
    }

    [Fact]
    public void LegacySchemaVersion1_MigratesToCurrentVersion()
    {
        const string legacy = "{\"version\": 1, \"pixelSize\": 4, \"ditherStrength\": 0.9, "
            + "\"grainEnabled\": true, \"hudScalePercent\": 140, \"crtCurvatureEnabled\": true}";

        Assert.True(VisualEffectsSettings.TryFromJson(legacy, out VisualEffectsSettings parsed));

        Assert.Equal(VisualEffectsSettings.CurrentVersion, parsed.Version);
        // Прежние PS1-ручки сохраняются как были…
        Assert.Equal(4, parsed.PixelSize);
        Assert.Equal(0.9f, parsed.DitherStrength, 5);
        // …а поля, появившиеся в схеме 2, получают безопасные дефолты.
        Assert.False(parsed.GrainEnabled);
        Assert.False(parsed.CrtCurvatureEnabled);
        Assert.Equal(VisualEffectsSettings.DefaultHudScalePercent, parsed.HudScalePercent);
        Assert.Equal(AntiAliasingMode.Msaa2X, parsed.AntiAliasing);
    }

    [Fact]
    public void ResetToDefaults_AndCloneAreIndependent()
    {
        var settings = new VisualEffectsSettings
        {
            HudScalePercent = 150,
            FieldOfView = 100,
            GrainEnabled = true,
            GrainStrength = 0.9f,
        };

        VisualEffectsSettings clone = settings.Clone();
        clone.GrainEnabled = false;
        clone.FieldOfView = 60;
        Assert.True(settings.GrainEnabled);
        Assert.Equal(100, settings.FieldOfView);

        settings.ResetToDefaults();
        Assert.Equal(VisualEffectsSettings.CurrentVersion, settings.Version);
        Assert.Equal(VisualEffectsSettings.DefaultHudScalePercent, settings.HudScalePercent);
        Assert.Equal(VisualEffectsSettings.DefaultFieldOfView, settings.FieldOfView);
        Assert.False(settings.GrainEnabled);
    }

    [Fact]
    public void GameSettings_ParsesVisualEffectsAndKeepsLegacyFiles()
    {
        // Старый settings.json без секции visualEffects получает дефолты и работает.
        const string legacySettings = "{\"ps1Enabled\": false, \"masterVolume\": 0.5}";
        Assert.True(GameSettings.TryFromJson(legacySettings, out GameSettings legacyParse));
        Assert.False(legacyParse.Ps1Enabled);
        Assert.False(legacyParse.VisualEffects.GrainEnabled);
        Assert.Equal(VisualEffectsSettings.DefaultPixelSize, legacyParse.VisualEffects.PixelSize);
        Assert.Equal(VisualEffectsSettings.DefaultColorLevels, legacyParse.VisualEffects.ColorLevels);

        const string modern = "{\"visualEffects\": {\"grainEnabled\": true, \"grainStrength\": 0.5, "
            + "\"hudScalePercent\": 130, \"antiAliasing\": 3}}";
        Assert.True(GameSettings.TryFromJson(modern, out GameSettings parsed));
        Assert.True(parsed.VisualEffects.GrainEnabled);
        Assert.Equal(0.5f, parsed.VisualEffects.GrainStrength, 5);
        Assert.Equal(130, parsed.VisualEffects.HudScalePercent);
        Assert.Equal(AntiAliasingMode.Msaa4X, parsed.VisualEffects.AntiAliasing);

        // Round-trip через общий файл настроек сохраняет секцию.
        string saved = parsed.ToJson();
        Assert.Contains("\"visualEffects\"", saved);
        Assert.True(GameSettings.TryFromJson(saved, out GameSettings again));
        Assert.True(again.VisualEffects.GrainEnabled);

        // Клон не делит объект с оригиналом.
        GameSettings clone = parsed.Clone();
        clone.VisualEffects.GrainEnabled = false;
        Assert.True(parsed.VisualEffects.GrainEnabled);
    }

    [Fact]
    public void Profile_DisabledTogglesZeroOutEffects()
    {
        var settings = new VisualEffectsSettings
        {
            DitheringEnabled = false,
            DitherStrength = 0.9f,
            ColorDepthEnabled = false,
            ColorLevels = 4,
            ScanlinesEnabled = false,
            ScanlineStrength = 0.2f,
            VignetteEnabled = false,
            VignetteStrength = 0.7f,
            GrainEnabled = false,
            GrainStrength = 0.8f,
            BloomEnabled = false,
            BloomStrength = 0.9f,
            ChromaticAberrationEnabled = false,
            ChromaticAberrationStrength = 0.6f,
            MotionBlurEnabled = false,
            MotionBlurStrength = 0.5f,
            CrtCurvatureEnabled = false,
            CrtCurvatureStrength = 0.9f,
            VertexJitterEnabled = false,
            VertexJitterStrength = 0.8f,
            CameraShakeEnabled = false,
            CameraShakeScale = 0.9f,
            FlashesEnabled = false,
            FlashIntensity = 0.9f,
            DamageVignetteEnabled = false,
            DamageVignetteStrength = 0.9f,
            ZDepthEnabled = false,
        };

        VisualEffectsProfile profile = VisualEffectsProfile.From(settings);

        Assert.Equal(0f, profile.DitherStrength, 5);
        Assert.Equal(0f, profile.ColorLevels, 5);
        Assert.Equal(0f, profile.ScanlineStrength, 5);
        Assert.Equal(0f, profile.VignetteStrength, 5);
        Assert.Equal(0f, profile.GrainStrength, 5);
        Assert.Equal(0f, profile.BloomStrength, 5);
        Assert.Equal(0f, profile.ChromaticAberration, 5);
        Assert.Equal(0f, profile.MotionBlur, 5);
        Assert.Equal(0f, profile.CrtCurvature, 5);
        Assert.Equal(0f, profile.VertexJitter, 5);
        Assert.Equal(0f, profile.CameraShakeScale, 5);
        Assert.Equal(0f, profile.FlashIntensity, 5);
        Assert.Equal(0f, profile.DamageVignette, 5);
        Assert.False(profile.ZDepthEnabled);
    }

    [Fact]
    public void Profile_DefaultsMatchLegacyShaderLook()
    {
        VisualEffectsProfile profile = VisualEffectsProfile.From(new VisualEffectsSettings());

        Assert.Equal(2, profile.PixelSize);
        Assert.Equal(0.35f, profile.DitherStrength, 5);
        Assert.Equal(14f, profile.ColorLevels, 5);
        Assert.Equal(0.03f, profile.ScanlineStrength, 5);
        Assert.Equal(0f, profile.CrtCurvature, 5);
        Assert.False(profile.ScreenCurvature);
        Assert.Equal(0.16f, profile.VignetteStrength, 5);
        Assert.Equal(0f, profile.GrainStrength, 5);
        Assert.Equal(0f, profile.BloomStrength, 5);
        Assert.Equal(0f, profile.ChromaticAberration, 5);
        Assert.Equal(0f, profile.MotionBlur, 5);
        Assert.True(profile.ZDepthEnabled);
        Assert.Equal(0.5f, profile.VertexJitter, 5);
        Assert.True(profile.NearestTextureFiltering);
        Assert.Equal(1f, profile.CameraShakeScale, 5);
        Assert.Equal(1f, profile.FlashIntensity, 5);
        Assert.Equal(0.6f, profile.DamageVignette, 5);
        Assert.Equal(VisualEffectsSettings.DefaultFieldOfView, profile.FieldOfView);
        Assert.Equal(1, profile.MsaaMode);
        Assert.Equal(0, profile.ScreenSpaceAa);
        Assert.True(profile.VsyncEnabled);
        Assert.Equal(1f, profile.HudScale, 5);
        Assert.True(profile.UsesPostProcess);
    }

    [Fact]
    public void Profile_MapsAntiAliasingAndHudScale()
    {
        Assert.Equal((0, 0), VisualEffectsProfile.MapAntiAliasing(AntiAliasingMode.Off));
        Assert.Equal((0, 1), VisualEffectsProfile.MapAntiAliasing(AntiAliasingMode.Fxaa));
        Assert.Equal((1, 0), VisualEffectsProfile.MapAntiAliasing(AntiAliasingMode.Msaa2X));
        Assert.Equal((2, 0), VisualEffectsProfile.MapAntiAliasing(AntiAliasingMode.Msaa4X));
        Assert.Equal((0, 0), VisualEffectsProfile.MapAntiAliasing((AntiAliasingMode)99));

        Assert.Equal("Выкл.", VisualEffectsProfile.AntiAliasingTitle(AntiAliasingMode.Off));
        Assert.Equal("FXAA", VisualEffectsProfile.AntiAliasingTitle(AntiAliasingMode.Fxaa));
        Assert.Equal("MSAA 2×", VisualEffectsProfile.AntiAliasingTitle(AntiAliasingMode.Msaa2X));
        Assert.Equal("MSAA 4×", VisualEffectsProfile.AntiAliasingTitle(AntiAliasingMode.Msaa4X));

        Assert.Equal(AntiAliasingMode.Off, VisualEffectsProfile.ClampAntiAliasing(-5));
        Assert.Equal(AntiAliasingMode.Msaa4X, VisualEffectsProfile.ClampAntiAliasing(42));
        Assert.Equal(AntiAliasingMode.Fxaa, VisualEffectsProfile.ClampAntiAliasing(1.4));

        VisualEffectsProfile scaled = VisualEffectsProfile.From(new VisualEffectsSettings
        {
            HudScalePercent = 150,
            TextureFilteringEnabled = true,
            FieldOfView = 90,
        });
        Assert.Equal(1.5f, scaled.HudScale, 5);
        Assert.False(scaled.NearestTextureFiltering);
        Assert.Equal(90, scaled.FieldOfView);
    }

    [Fact]
    public void Profile_NullSettingsGiveDefaultsAndNoEffectsFlag()
    {
        VisualEffectsProfile profile = VisualEffectsProfile.From(null);
        Assert.Equal(VisualEffectsSettings.DefaultPixelSize, profile.PixelSize);
        Assert.True(profile.UsesPostProcess);

        var clean = new VisualEffectsSettings
        {
            PixelSize = 1,
            DitheringEnabled = false,
            ColorDepthEnabled = false,
            ScanlinesEnabled = false,
            VignetteEnabled = false,
            ScreenCurvatureEnabled = false,
        };
        Assert.False(VisualEffectsProfile.From(clean).UsesPostProcess);
    }
}
