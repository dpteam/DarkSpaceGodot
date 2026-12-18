using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text.Json.Serialization;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Input;
using DarkSpace.Core.UI;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Контракт каталога настроек графики/эффектов: каждая сериализуемая ручка модели
/// <see cref="VisualEffectsSettings"/> обязана иметь запись в <see cref="VisualEffectsCatalog"/>,
/// каждая запись — писать именно своё поле, клампы и форматирование согласованы,
/// а ручки интерфейса/озвучки правят существующие секции <see cref="GameSettings"/>.
/// </summary>
public sealed class VisualEffectsCatalogTests
{
    /// <summary>Карта «свойство модели → идентификатор ручки»: добавляя поле, добавь и ручку.</summary>
    private static readonly Dictionary<string, string> ModelCoverage = new(StringComparer.Ordinal)
    {
        ["DitheringEnabled"] = "ps1.dither",
        ["DitherStrength"] = "ps1.ditherStrength",
        ["ColorDepthEnabled"] = "ps1.colorDepth",
        ["ColorLevels"] = "ps1.colorLevels",
        ["ScanlinesEnabled"] = "ps1.scanlines",
        ["ScanlineStrength"] = "ps1.scanlineStrength",
        ["PixelSize"] = "ps1.pixelSize",
        ["VertexJitterEnabled"] = "ps1.vertexJitter",
        ["VertexJitterStrength"] = "ps1.vertexJitterStrength",
        ["ZDepthEnabled"] = "ps1.zDepth",
        ["TextureFilteringEnabled"] = "ps1.textureFiltering",
        ["CrtCurvatureEnabled"] = "post.crtCurvature",
        ["CrtCurvatureStrength"] = "post.crtCurvatureStrength",
        ["ScreenCurvatureEnabled"] = "post.screenCurvature",
        ["VignetteEnabled"] = "post.vignette",
        ["VignetteStrength"] = "post.vignetteStrength",
        ["GrainEnabled"] = "post.grain",
        ["GrainStrength"] = "post.grainStrength",
        ["BloomEnabled"] = "post.bloom",
        ["BloomStrength"] = "post.bloomStrength",
        ["ChromaticAberrationEnabled"] = "post.chroma",
        ["ChromaticAberrationStrength"] = "post.chromaStrength",
        ["MotionBlurEnabled"] = "post.motionBlur",
        ["MotionBlurStrength"] = "post.motionBlurStrength",
        ["CameraShakeEnabled"] = "camera.shake",
        ["CameraShakeScale"] = "camera.shakeStrength",
        ["FlashesEnabled"] = "camera.flashes",
        ["FlashIntensity"] = "camera.flashIntensity",
        ["DamageVignetteEnabled"] = "camera.damageVignette",
        ["DamageVignetteStrength"] = "camera.damageVignetteStrength",
        ["FieldOfView"] = "screen.fov",
        ["AntiAliasing"] = "screen.antiAliasing",
        ["VsyncEnabled"] = "screen.vsync",
        ["HudScalePercent"] = "hud.scale",
        ["SubtitleBackgroundOpacity"] = "screen.subtitleBackground",
    };

    private static readonly string[] ExtraIds =
    {
        "ps1.master",
        "hud.minimal",
        "hud.autoHideAmbient",
        "hud.ambientIdle",
        "hud.questTracker",
        "hud.stationCard",
        "hud.news",
        "hud.opacity",
        "ui.hints",
        "ui.subtitles",
        "ui.subtitleSize",
        "ui.tts",
        "ui.ttsImportantOnly",
        "ui.ttsLanguage",
    };

    [Fact]
    public void Catalog_EverySerializableModelPropertyHasAnOption()
    {
        string[] serialized = typeof(VisualEffectsSettings)
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(property => property.GetCustomAttribute<JsonIgnoreAttribute>() is null)
            .Select(property => property.Name)
            .Where(name => !string.Equals(name, nameof(VisualEffectsSettings.Version), StringComparison.Ordinal))
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();

        string[] covered = ModelCoverage.Keys.OrderBy(name => name, StringComparer.Ordinal).ToArray();
        Assert.Equal(serialized, covered);

        foreach (string id in ModelCoverage.Values)
        {
            Assert.NotNull(VisualEffectsCatalog.Find(id));
        }
    }

    [Fact]
    public void Catalog_ContainsAllRequirementIdsAndGroups()
    {
        foreach (string id in ExtraIds)
        {
            Assert.NotNull(VisualEffectsCatalog.Find(id));
        }

        // Главный PS1-тумблер остаётся в GameSettings (совместимость со старыми settings.json).
        VisualEffectsOption master = VisualEffectsCatalog.Find("ps1.master")!;
        Assert.True(master.IsToggle);
        var settings = new GameSettings();
        master.Apply(settings, 0);
        Assert.False(settings.Ps1Enabled);
        master.Apply(settings, 1);
        Assert.True(settings.Ps1Enabled);

        Assert.Equal(6, VisualEffectsCatalog.Groups.Count);
        Assert.Equal(
            new[]
            {
                VisualEffectsGroup.Ps1,
                VisualEffectsGroup.Post,
                VisualEffectsGroup.Camera,
                VisualEffectsGroup.Screen,
                VisualEffectsGroup.Hud,
                VisualEffectsGroup.Interface,
            },
            VisualEffectsCatalog.Groups.ToArray());

        int total = 0;
        foreach (VisualEffectsGroup group in VisualEffectsCatalog.Groups)
        {
            IReadOnlyList<VisualEffectsOption> options = VisualEffectsCatalog.ForGroup(group);
            Assert.NotEmpty(options);
            total += options.Count;
            Assert.False(string.IsNullOrWhiteSpace(VisualEffectsCatalog.GroupTitle(group)));
            Assert.False(string.IsNullOrWhiteSpace(VisualEffectsCatalog.GroupShortTitle(group)));
            foreach (VisualEffectsOption option in options)
            {
                Assert.Equal(group, option.Group);
            }
        }

        Assert.Equal(total, VisualEffectsCatalog.Options.Count);
        Assert.Equal(total, VisualEffectsCatalog.Options.Select(option => option.Id).Distinct().Count());
    }

    [Fact]
    public void Catalog_EveryOptionWritesItsOwnPropertyWithinRange()
    {
        foreach ((string propertyName, string id) in ModelCoverage)
        {
            PropertyInfo? property = typeof(VisualEffectsSettings).GetProperty(propertyName);
            Assert.NotNull(property);

            VisualEffectsOption option = VisualEffectsCatalog.Find(id)!;
            var settings = new GameSettings();

            option.Apply(settings, option.Max);
            double expectedMax = ExpectedPropertyValue(option, option.Max);
            Assert.Equal(expectedMax, ToDouble(property!.GetValue(settings.VisualEffects)), 4);
            Assert.Equal(option.Max, option.Read(settings), 4);

            option.Apply(settings, option.Min);
            double expectedMin = ExpectedPropertyValue(option, option.Min);
            Assert.Equal(expectedMin, ToDouble(property.GetValue(settings.VisualEffects)), 4);
            Assert.Equal(option.Min, option.Read(settings), 4);

            // Мусорные значения (NaN/∞/огромные) зажимаются, а не портят модель.
            option.Apply(settings, double.NaN);
            Assert.Equal(option.Min, option.Read(settings), 4);
            option.Apply(settings, double.PositiveInfinity);
            Assert.Equal(option.Max, option.Read(settings), 4);
        }
    }

    [Fact]
    public void Catalog_DefaultsRoundTripThroughEveryOption()
    {
        var settings = new GameSettings();
        settings.Normalize();

        foreach (VisualEffectsOption option in VisualEffectsCatalog.Options)
        {
            double value = option.Read(settings);
            Assert.InRange(value, option.Min, option.Max);
            option.Apply(settings, value);
            Assert.Equal(value, option.Read(settings), 4);
            Assert.False(string.IsNullOrWhiteSpace(option.FormatValue(settings)));
            Assert.False(string.IsNullOrWhiteSpace(option.Label));
            Assert.True(option.Step > 0.0);
        }
    }

    [Fact]
    public void Catalog_HudScaleAlignsToStep()
    {
        VisualEffectsOption option = VisualEffectsCatalog.Find("hud.scale")!;
        var settings = new GameSettings();

        option.Apply(settings, 103);
        Assert.Equal(105, settings.Hud.ScalePercent);
        Assert.Equal(0, settings.Hud.ScalePercent % 5);
        // Секция эффектов хранит зеркало масштаба: движок читает одно значение.
        Assert.Equal(settings.Hud.ScalePercent, settings.VisualEffects.HudScalePercent);

        option.Apply(settings, 1000);
        Assert.Equal(HudSettings.MaxScalePercent, settings.Hud.ScalePercent);
        Assert.Equal(HudSettings.MaxScalePercent, settings.VisualEffects.HudScalePercent);
    }

    [Fact]
    public void Catalog_HudGroupControlsHudSection()
    {
        IReadOnlyList<VisualEffectsOption> hud = VisualEffectsCatalog.ForGroup(VisualEffectsGroup.Hud);
        Assert.Equal(8, hud.Count);
        Assert.Equal("ИНТЕРФЕЙС / HUD", VisualEffectsCatalog.GroupTitle(VisualEffectsGroup.Hud));
        Assert.Equal("HUD", VisualEffectsCatalog.GroupShortTitle(VisualEffectsGroup.Hud));

        var settings = new GameSettings();

        // Дефолты ненавязчивые: полный HUD, но ambient-строки сами прячутся после паузы.
        Assert.False(settings.Hud.MinimalHud);
        Assert.True(settings.Hud.AutoHideAmbient);
        Assert.True(settings.Hud.ShowQuestTracker);
        Assert.True(settings.Hud.ShowStationCard);
        Assert.True(settings.Hud.ShowNews);
        Assert.Equal(HudSettings.DefaultOpacityPercent, settings.Hud.OpacityPercent);

        VisualEffectsCatalog.Find("hud.minimal")!.Apply(settings, 1);
        Assert.True(settings.Hud.MinimalHud);

        VisualEffectsCatalog.Find("hud.ambientIdle")!.Apply(settings, 1000);
        Assert.Equal(HudSettings.MaxAmbientIdleSeconds, settings.Hud.AmbientIdleSeconds);

        VisualEffectsCatalog.Find("hud.opacity")!.Apply(settings, 1);
        Assert.Equal(HudSettings.MinOpacityPercent, settings.Hud.OpacityPercent);

        VisualEffectsCatalog.Find("hud.news")!.Apply(settings, 0);
        Assert.False(settings.Hud.ShowNews);

        VisualEffectsCatalog.Find("hud.stationCard")!.Apply(settings, 0);
        Assert.False(settings.Hud.ShowStationCard);

        VisualEffectsCatalog.Find("hud.questTracker")!.Apply(settings, 0);
        Assert.False(settings.Hud.ShowQuestTracker);

        VisualEffectsCatalog.Find("hud.autoHideAmbient")!.Apply(settings, 0);
        Assert.False(settings.Hud.AutoHideAmbient);
    }

    [Fact]
    public void Catalog_ChoicesFormatTitlesAndClamp()
    {
        VisualEffectsOption aa = VisualEffectsCatalog.Find("screen.antiAliasing")!;
        var settings = new GameSettings();
        aa.Apply(settings, 0);
        Assert.Equal(AntiAliasingMode.Off, settings.VisualEffects.AntiAliasing);
        Assert.Equal("Выкл.", aa.FormatValue(settings));
        aa.Apply(settings, 2);
        Assert.Equal(AntiAliasingMode.Msaa2X, settings.VisualEffects.AntiAliasing);
        Assert.Equal("MSAA 2×", aa.FormatValue(settings));
        aa.Apply(settings, 99);
        Assert.Equal(AntiAliasingMode.Msaa4X, settings.VisualEffects.AntiAliasing);

        VisualEffectsOption language = VisualEffectsCatalog.Find("ui.ttsLanguage")!;
        Assert.Equal("Русский", language.Format(0));
        Assert.Equal("English", language.Format(1));
        Assert.Equal("Lietuvių", language.Format(2));
        Assert.Equal("Polski", language.Format(3));
        Assert.Equal("Инопланетный", language.Format(4));
        language.Apply(settings, 2);
        Assert.Equal(TtsLanguage.Lithuanian, settings.Tts.Language);
        language.Apply(settings, 99);
        Assert.Equal(TtsLanguage.Alien, settings.Tts.Language);

        VisualEffectsOption subtitleSize = VisualEffectsCatalog.Find("ui.subtitleSize")!;
        subtitleSize.Apply(settings, 1);
        Assert.Equal(TtsSubtitleSize.Large, settings.Tts.SubtitleSize);
        Assert.Equal("Крупный", subtitleSize.FormatValue(settings));
        subtitleSize.Apply(settings, 0);
        Assert.Equal(TtsSubtitleSize.Normal, settings.Tts.SubtitleSize);
        Assert.Equal("Обычный", subtitleSize.FormatValue(settings));
    }

    [Fact]
    public void Catalog_InterfaceOptionsRouteToExistingSettingsSections()
    {
        var settings = new GameSettings();

        VisualEffectsCatalog.Find("ui.hints")!.Apply(settings, 0);
        Assert.False(settings.Controls.ShowHints);
        VisualEffectsCatalog.Find("ui.hints")!.Apply(settings, 1);
        Assert.True(settings.Controls.ShowHints);

        VisualEffectsCatalog.Find("ui.subtitles")!.Apply(settings, 0);
        Assert.False(settings.Tts.SubtitlesEnabled);

        VisualEffectsCatalog.Find("ui.tts")!.Apply(settings, 0);
        Assert.False(settings.Tts.Enabled);

        VisualEffectsCatalog.Find("ui.ttsImportantOnly")!.Apply(settings, 0);
        Assert.False(settings.Tts.ImportantOnly);
        VisualEffectsCatalog.Find("ui.ttsImportantOnly")!.Apply(settings, 1);
        Assert.True(settings.Tts.ImportantOnly);
    }

    [Fact]
    public void Catalog_ResetButtonCoversEffectsOnly()
    {
        var settings = new GameSettings
        {
            MasterVolume = 0.42f,
            Ps1Enabled = false,
        };
        settings.VisualEffects.HudScalePercent = 150;
        settings.VisualEffects.GrainEnabled = true;
        settings.Tts.Language = TtsLanguage.Polish;
        settings.Controls.ShowHints = false;

        settings.VisualEffects.ResetToDefaults();
        settings.Normalize();

        Assert.Equal(VisualEffectsSettings.DefaultHudScalePercent, settings.VisualEffects.HudScalePercent);
        Assert.False(settings.VisualEffects.GrainEnabled);
        // Сброс эффектов не трогает звук, главный PS1-тумблер, TTS и управление.
        Assert.Equal(0.42f, settings.MasterVolume, 5);
        Assert.False(settings.Ps1Enabled);
        Assert.Equal(TtsLanguage.Polish, settings.Tts.Language);
        Assert.False(settings.Controls.ShowHints);
    }

    private static double ExpectedPropertyValue(VisualEffectsOption option, double sliderValue)
        => option.Kind == VisualEffectsOptionKind.Percent ? sliderValue / 100.0 : sliderValue;

    private static double ToDouble(object? value) => value switch
    {
        bool flag => flag ? 1.0 : 0.0,
        int number => number,
        float number => number,
        double number => number,
        Enum value2 => Convert.ToInt32(value2, CultureInfo.InvariantCulture),
        null => double.NaN,
        _ => throw new InvalidOperationException("Неизвестный тип значения: " + value.GetType().Name),
    };
}
