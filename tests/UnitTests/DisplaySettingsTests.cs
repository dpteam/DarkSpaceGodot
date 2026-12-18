using System;
using System.IO;
using DarkSpace.Core.Audio;
using DarkSpace.Core.UI;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Юнит-тесты модели настроек экрана: дефолты, клампы, JSON round-trip, миграция старого
/// поля <c>fullscreen</c> и каталог разрешений.
/// </summary>
public sealed class DisplaySettingsTests
{
    [Fact]
    public void Defaults_AreWindowed1280x960CanvasKeepInteger()
    {
        var display = new DisplaySettings();

        Assert.Equal(DisplayWindowMode.Windowed, display.WindowMode);
        Assert.Equal(1280, display.WindowWidth);
        Assert.Equal(960, display.WindowHeight);
        Assert.Equal(DisplayStretchMode.CanvasItems, display.StretchMode);
        Assert.Equal(DisplayStretchAspect.Keep, display.Aspect);
        Assert.True(display.PixelPerfect);
        Assert.True(display.VSync);
        Assert.Equal(DisplaySettings.DefaultUiScale, display.UiScale);
        Assert.Equal(1f, display.ContentScaleFactor);
        Assert.False(display.IsFullscreen);
        Assert.False(display.IsBorderless);
    }

    [Fact]
    public void Normalize_ClampsBrokenValues()
    {
        var display = new DisplaySettings
        {
            WindowMode = (DisplayWindowMode)99,
            WindowWidth = 99999,
            WindowHeight = -50,
            StretchMode = (DisplayStretchMode)(-7),
            Aspect = (DisplayStretchAspect)42,
            UiScale = 900,
            Version = 77,
        };

        display.Normalize();

        Assert.Equal(DisplayWindowMode.Windowed, display.WindowMode);
        Assert.Equal(DisplayResolutions.MaxWidth, display.WindowWidth);
        Assert.Equal(DisplayResolutions.MinHeight, display.WindowHeight);
        Assert.Equal(DisplayStretchMode.CanvasItems, display.StretchMode);
        Assert.Equal(DisplayStretchAspect.Keep, display.Aspect);
        Assert.Equal(DisplaySettings.MaxUiScale, display.UiScale);
        Assert.Equal(DisplaySettings.CurrentVersion, display.Version);

        display.UiScale = 1;
        display.Normalize();
        Assert.Equal(DisplaySettings.MinUiScale, display.UiScale);
    }

    [Fact]
    public void ContentScaleFactor_TracksUiScale()
    {
        var display = new DisplaySettings { UiScale = 150 };
        Assert.Equal(1.5f, display.ContentScaleFactor, 5);

        display.UiScale = 75;
        Assert.Equal(0.75f, display.ContentScaleFactor, 5);

        display.UiScale = 1000;
        Assert.Equal(2.0f, display.ContentScaleFactor, 5);
    }

    [Fact]
    public void Json_RoundTripsAllFields()
    {
        var original = new DisplaySettings
        {
            WindowMode = DisplayWindowMode.Borderless,
            WindowWidth = 1600,
            WindowHeight = 900,
            StretchMode = DisplayStretchMode.Viewport,
            Aspect = DisplayStretchAspect.Expand,
            PixelPerfect = false,
            VSync = false,
            UiScale = 130,
        };

        string json = original.ToJson();
        Assert.Contains("\"windowMode\"", json);
        Assert.Contains("\"stretchMode\"", json);
        Assert.Contains("\"pixelPerfect\": false", json);

        Assert.True(DisplaySettings.TryFromJson(json, out DisplaySettings parsed));
        Assert.Equal(original.WindowMode, parsed.WindowMode);
        Assert.Equal(original.WindowWidth, parsed.WindowWidth);
        Assert.Equal(original.WindowHeight, parsed.WindowHeight);
        Assert.Equal(original.StretchMode, parsed.StretchMode);
        Assert.Equal(original.Aspect, parsed.Aspect);
        Assert.False(parsed.PixelPerfect);
        Assert.False(parsed.VSync);
        Assert.Equal(130, parsed.UiScale);
    }

    [Fact]
    public void Json_InvalidOrPartial_FallsBackSafely()
    {
        Assert.False(DisplaySettings.TryFromJson(null, out DisplaySettings fromNull));
        Assert.Equal(DisplayWindowMode.Windowed, fromNull.WindowMode);

        Assert.False(DisplaySettings.TryFromJson("{ broken", out DisplaySettings broken));
        Assert.Equal(DisplayStretchAspect.Keep, broken.Aspect);

        Assert.True(DisplaySettings.TryFromJson("{\"uiScale\": 999, \"windowWidth\": 2}", out DisplaySettings clamped));
        Assert.Equal(DisplaySettings.MaxUiScale, clamped.UiScale);
        Assert.Equal(DisplayResolutions.MinWidth, clamped.WindowWidth);
        Assert.Equal(DisplaySettings.DefaultWindowHeight, clamped.WindowHeight);
    }

    [Fact]
    public void CycleWindowMode_WrapsInBothDirections()
    {
        var display = new DisplaySettings { WindowMode = DisplayWindowMode.Windowed };

        display.CycleWindowMode(1);
        Assert.Equal(DisplayWindowMode.Borderless, display.WindowMode);
        display.CycleWindowMode(1);
        Assert.Equal(DisplayWindowMode.Fullscreen, display.WindowMode);
        display.CycleWindowMode(1);
        Assert.Equal(DisplayWindowMode.ExclusiveFullscreen, display.WindowMode);
        display.CycleWindowMode(1);
        Assert.Equal(DisplayWindowMode.Windowed, display.WindowMode);
        display.CycleWindowMode(-1);
        Assert.Equal(DisplayWindowMode.ExclusiveFullscreen, display.WindowMode);

        display.WindowMode = (DisplayWindowMode)55;
        display.CycleWindowMode(1);
        Assert.Equal(DisplayWindowMode.Borderless, display.WindowMode);
    }

    [Fact]
    public void ToggleFullscreen_FlipsBetweenWindowedAndFullscreen_IncludingBorderless()
    {
        var display = new DisplaySettings { WindowMode = DisplayWindowMode.Windowed };
        display.ToggleFullscreen();
        Assert.Equal(DisplayWindowMode.Fullscreen, display.WindowMode);
        Assert.True(display.IsFullscreen);

        display.ToggleFullscreen();
        Assert.Equal(DisplayWindowMode.Windowed, display.WindowMode);

        display.WindowMode = DisplayWindowMode.Borderless;
        display.ToggleFullscreen();
        Assert.Equal(DisplayWindowMode.Windowed, display.WindowMode);

        display.WindowMode = DisplayWindowMode.ExclusiveFullscreen;
        display.ToggleFullscreen();
        Assert.Equal(DisplayWindowMode.Windowed, display.WindowMode);
    }

    [Fact]
    public void CycleStretchAndAspect_WrapDeterministically()
    {
        var display = new DisplaySettings();

        display.CycleStretchMode(1);
        Assert.Equal(DisplayStretchMode.Viewport, display.StretchMode);
        display.CycleStretchMode(1);
        Assert.Equal(DisplayStretchMode.Disabled, display.StretchMode);
        display.CycleStretchMode(1);
        Assert.Equal(DisplayStretchMode.CanvasItems, display.StretchMode);

        display.CycleAspect(1);
        Assert.Equal(DisplayStretchAspect.Expand, display.Aspect);
        display.CycleAspect(-1);
        Assert.Equal(DisplayStretchAspect.Keep, display.Aspect);
        display.CycleAspect(-1);
        Assert.Equal(DisplayStretchAspect.Ignore, display.Aspect);
    }

    [Fact]
    public void CycleResolution_UsesCatalogAndNearestForUnknownSize()
    {
        var display = new DisplaySettings { WindowWidth = 1280, WindowHeight = 960 };

        display.CycleResolution(1);
        Assert.Equal((1366, 768), (display.WindowWidth, display.WindowHeight));

        display.WindowWidth = 1280;
        display.WindowHeight = 960;
        display.CycleResolution(-1);
        Assert.Equal((1280, 720), (display.WindowWidth, display.WindowHeight));

        display.WindowWidth = 1234;
        display.WindowHeight = 567;
        display.CycleResolution(1);
        Assert.Equal((1280, 720), (display.WindowWidth, display.WindowHeight));

        display.WindowWidth = 3840;
        display.WindowHeight = 2160;
        display.CycleResolution(1);
        Assert.Equal((640, 480), (display.WindowWidth, display.WindowHeight));
    }

    [Fact]
    public void GameSettings_LegacyFullscreenBoolMigratesToWindowMode()
    {
        Assert.True(GameSettings.TryFromJson("{\"fullscreen\": true}", out GameSettings legacy));
        Assert.True(legacy.Fullscreen);
        Assert.Equal(DisplayWindowMode.Fullscreen, legacy.Display.WindowMode);

        Assert.True(GameSettings.TryFromJson("{\"fullscreen\": false}", out GameSettings windowed));
        Assert.False(windowed.Fullscreen);
        Assert.Equal(DisplayWindowMode.Windowed, windowed.Display.WindowMode);

        // Если секция display идёт после старого поля — приоритет у секции.
        Assert.True(
            GameSettings.TryFromJson(
                "{\"fullscreen\": true, \"display\": {\"windowMode\": 1}}",
                out GameSettings borderless));
        Assert.Equal(DisplayWindowMode.Borderless, borderless.Display.WindowMode);
        Assert.False(borderless.Fullscreen);
    }

    [Fact]
    public void GameSettings_FullscreenFacadeTracksDisplayWindowMode()
    {
        var settings = new GameSettings();
        settings.Display.WindowMode = DisplayWindowMode.ExclusiveFullscreen;
        Assert.True(settings.Fullscreen);

        settings.Fullscreen = false;
        Assert.Equal(DisplayWindowMode.Windowed, settings.Display.WindowMode);

        settings.Fullscreen = true;
        Assert.Equal(DisplayWindowMode.Fullscreen, settings.Display.WindowMode);
    }

    [Fact]
    public void GameSettings_RoundTripsDisplayAndClonesDeeply()
    {
        var settings = new GameSettings
        {
            Display = new DisplaySettings
            {
                WindowMode = DisplayWindowMode.Borderless,
                WindowWidth = 1920,
                WindowHeight = 1080,
                StretchMode = DisplayStretchMode.Viewport,
                Aspect = DisplayStretchAspect.KeepWidth,
                PixelPerfect = false,
                VSync = false,
                UiScale = 125,
            },
        };

        Assert.True(GameSettings.TryFromJson(settings.ToJson(), out GameSettings parsed));
        Assert.Equal(DisplayWindowMode.Borderless, parsed.Display.WindowMode);
        Assert.Equal(1920, parsed.Display.WindowWidth);
        Assert.Equal(1080, parsed.Display.WindowHeight);
        Assert.Equal(DisplayStretchMode.Viewport, parsed.Display.StretchMode);
        Assert.Equal(DisplayStretchAspect.KeepWidth, parsed.Display.Aspect);
        Assert.False(parsed.Display.PixelPerfect);
        Assert.False(parsed.Display.VSync);
        Assert.Equal(125, parsed.Display.UiScale);
        Assert.False(parsed.Fullscreen);

        GameSettings clone = settings.Clone();
        clone.Display.UiScale = 200;
        Assert.Equal(125, settings.Display.UiScale);
        Assert.NotSame(settings.Display, clone.Display);
    }

    [Fact]
    public void ScaleMode_DefaultsToPixelPerfect_ForLegacyKeepIntegerPair()
    {
        var display = new DisplaySettings();

        Assert.Equal(DisplayStretchAspect.Keep, display.Aspect);
        Assert.True(display.PixelPerfect);
        Assert.Equal(DisplayScaleMode.PixelPerfect, display.ScaleMode);
        Assert.Equal(DisplayStretchAxis.Auto, display.StretchAxis);
        Assert.Equal(DisplayStretchAspect.Keep, display.ResolveAspect(1920, 1080));
        Assert.True(display.ResolveIntegerScale());
    }

    [Theory]
    [InlineData(DisplayStretchAspect.Ignore)]
    [InlineData(DisplayStretchAspect.Keep)]
    [InlineData(DisplayStretchAspect.KeepWidth)]
    [InlineData(DisplayStretchAspect.KeepHeight)]
    [InlineData(DisplayStretchAspect.Expand)]
    public void ResolveAspect_CustomMode_UsesManualAspectUnchanged(DisplayStretchAspect aspect)
    {
        var display = new DisplaySettings { Aspect = aspect, PixelPerfect = false };
        display.SetScaleMode(DisplayScaleMode.Custom);

        Assert.Equal(aspect, display.ResolveAspect(1920, 1080));
        Assert.Equal(aspect, display.ResolveAspect(1000, 1000));
        Assert.False(display.ResolveIntegerScale());
    }

    [Fact]
    public void ResolveAspect_Presets_IgnoreManualFields()
    {
        // Ручные поля заведомо «неправильные»: пресеты должны их перекрывать.
        var display = new DisplaySettings { Aspect = DisplayStretchAspect.Ignore, PixelPerfect = false };

        display.SetScaleMode(DisplayScaleMode.Fit);
        Assert.Equal(DisplayStretchAspect.Keep, display.ResolveAspect(1920, 1080));
        Assert.False(display.ResolveIntegerScale());

        display.SetScaleMode(DisplayScaleMode.PixelPerfect);
        Assert.Equal(DisplayStretchAspect.Keep, display.ResolveAspect(1920, 1080));
        Assert.True(display.ResolveIntegerScale());
    }

    [Theory]
    [InlineData(1920, 1080)]
    [InlineData(2560, 1440)]
    [InlineData(3440, 1440)]
    [InlineData(1000, 1000)]
    [InlineData(1280, 1024)]
    [InlineData(640, 480)]
    [InlineData(480, 480)]
    public void ResolveAspect_StretchAuto_FillsWindowWithoutBars(int width, int height)
    {
        // «Растянуть/Авто» обязано заливать окно: в Godot KeepWidth/KeepHeight на широком окне
        // оставляют чёрные поля, поэтому режим разрешается в Ignore (кадр растягивается целиком).
        var display = new DisplaySettings { StretchAxis = DisplayStretchAxis.Auto };
        display.SetScaleMode(DisplayScaleMode.Stretch);

        Assert.Equal(DisplayStretchAspect.Ignore, display.ResolveAspect(width, height));
        Assert.False(display.ResolveIntegerScale());
        Assert.True(display.StretchesWithoutAspect);

        DisplayLayoutResult layout = DisplayLayout.ComputeForSettings(display, width, height);
        Assert.False(layout.HasBars);
        Assert.False(layout.IsCropped);
        Assert.Equal((double)width, layout.Content.Width, 6);
        Assert.Equal((double)height, layout.Content.Height, 6);
        Assert.Equal(640.0, layout.ViewportWidth, 6);
        Assert.Equal(480.0, layout.ViewportHeight, 6);
    }

    [Theory]
    [InlineData(DisplayStretchAxis.Width, DisplayStretchAspect.KeepWidth)]
    [InlineData(DisplayStretchAxis.Height, DisplayStretchAspect.KeepHeight)]
    [InlineData(DisplayStretchAxis.Free, DisplayStretchAspect.Ignore)]
    public void ResolveAspect_StretchAxis_MapsToExistingAspects(DisplayStretchAxis axis, DisplayStretchAspect expected)
    {
        var display = new DisplaySettings { StretchAxis = axis };
        display.SetScaleMode(DisplayScaleMode.Stretch);

        Assert.Equal(expected, display.ResolveAspect(1920, 1080));
        Assert.Equal(expected, display.ResolveAspect(1080, 1920));
    }

    [Fact]
    public void CycleScaleMode_WrapsAndKeepsStretchModeAlive()
    {
        var display = new DisplaySettings { StretchMode = DisplayStretchMode.Disabled };

        // По умолчанию режим выводится как «Пиксели»; одно нажатие — «Растянуть».
        Assert.Equal(DisplayScaleMode.PixelPerfect, display.ScaleMode);
        display.CycleScaleMode(1);
        Assert.Equal(DisplayScaleMode.Stretch, display.ScaleMode);
        Assert.Equal(DisplayStretchMode.CanvasItems, display.StretchMode);

        display.CycleScaleMode(1);
        Assert.Equal(DisplayScaleMode.Fit, display.ScaleMode);
        display.CycleScaleMode(1);
        Assert.Equal(DisplayScaleMode.Custom, display.ScaleMode);
        display.CycleScaleMode(1);
        Assert.Equal(DisplayScaleMode.PixelPerfect, display.ScaleMode);
        display.CycleScaleMode(-1);
        Assert.Equal(DisplayScaleMode.Custom, display.ScaleMode);

        // В ручном режиме «без масштаба» — осознанный выбор пользователя, не трогаем.
        display.StretchMode = DisplayStretchMode.Disabled;
        display.SetScaleMode(DisplayScaleMode.Custom);
        Assert.Equal(DisplayStretchMode.Disabled, display.StretchMode);

        display.SetScaleMode((DisplayScaleMode)99);
        Assert.Equal(DisplayScaleMode.Custom, display.ScaleMode);
    }

    [Fact]
    public void CycleStretchAxis_WrapsDeterministically()
    {
        var display = new DisplaySettings();

        display.CycleStretchAxis(1);
        Assert.Equal(DisplayStretchAxis.Width, display.StretchAxis);
        display.CycleStretchAxis(1);
        Assert.Equal(DisplayStretchAxis.Height, display.StretchAxis);
        display.CycleStretchAxis(1);
        Assert.Equal(DisplayStretchAxis.Free, display.StretchAxis);
        display.CycleStretchAxis(1);
        Assert.Equal(DisplayStretchAxis.Auto, display.StretchAxis);
        display.CycleStretchAxis(-1);
        Assert.Equal(DisplayStretchAxis.Free, display.StretchAxis);

        display.StretchAxis = (DisplayStretchAxis)77;
        display.CycleStretchAxis(1);
        Assert.Equal(DisplayStretchAxis.Width, display.StretchAxis);
    }

    [Fact]
    public void Normalize_ResetsUnknownScaleModeAndAxis()
    {
        var display = new DisplaySettings
        {
            ScaleMode = (DisplayScaleMode)42,
            StretchAxis = (DisplayStretchAxis)(-3),
        };

        display.Normalize();

        Assert.Equal(DisplayScaleMode.Custom, display.ScaleMode);
        Assert.Equal(DisplayStretchAxis.Auto, display.StretchAxis);
    }

    [Fact]
    public void Json_RoundTripsScaleModeAndAxis()
    {
        var original = new DisplaySettings
        {
            StretchAxis = DisplayStretchAxis.Height,
            Aspect = DisplayStretchAspect.Expand,
        };
        original.SetScaleMode(DisplayScaleMode.Stretch);

        string json = original.ToJson();
        Assert.Contains("\"scaleMode\"", json);
        Assert.Contains("\"stretchAxis\"", json);

        Assert.True(DisplaySettings.TryFromJson(json, out DisplaySettings parsed));
        Assert.Equal(DisplayScaleMode.Stretch, parsed.ScaleMode);
        Assert.Equal(DisplayStretchAxis.Height, parsed.StretchAxis);
        Assert.Equal(DisplayStretchAspect.Expand, parsed.Aspect);
        Assert.Equal(DisplayStretchAspect.KeepHeight, parsed.ResolveAspect(1920, 1080));
    }

    [Fact]
    public void Json_LegacyFileWithoutScaleMode_InfersEquivalentBehaviour()
    {
        // Схема v1: поля scaleMode/stretchAxis отсутствуют — режим и ось выводятся.
        Assert.True(
            DisplaySettings.TryFromJson(
                "{\"version\": 1, \"aspect\": 1, \"pixelPerfect\": true}",
                out DisplaySettings integer));
        Assert.Equal(DisplayScaleMode.PixelPerfect, integer.ScaleMode);
        Assert.Equal(DisplayStretchAspect.Keep, integer.ResolveAspect(1920, 1080));
        Assert.True(integer.ResolveIntegerScale());

        Assert.True(
            DisplaySettings.TryFromJson(
                "{\"version\": 1, \"aspect\": 1, \"pixelPerfect\": false}",
                out DisplaySettings smooth));
        Assert.Equal(DisplayScaleMode.Fit, smooth.ScaleMode);
        Assert.False(smooth.ResolveIntegerScale());

        // Аспекты, которых нет среди пресетов, остаются ручными — поведение не меняется.
        Assert.True(
            DisplaySettings.TryFromJson(
                "{\"version\": 1, \"aspect\": 0, \"pixelPerfect\": true}",
                out DisplaySettings distort));
        Assert.Equal(DisplayScaleMode.Custom, distort.ScaleMode);
        Assert.Equal(DisplayStretchAspect.Ignore, distort.ResolveAspect(1920, 1080));
        Assert.True(distort.ResolveIntegerScale());

        // Явно сохранённый ручной режим не переигрывается при загрузке.
        Assert.True(
            DisplaySettings.TryFromJson(
                "{\"scaleMode\": 0, \"aspect\": 1, \"pixelPerfect\": true}",
                out DisplaySettings manual));
        Assert.Equal(DisplayScaleMode.Custom, manual.ScaleMode);
        Assert.Equal(DisplayStretchAspect.Keep, manual.ResolveAspect(1920, 1080));
    }

    [Fact]
    public void GameSettings_PersistsScaleModeAndAxis()
    {
        var settings = new GameSettings();
        settings.Display.StretchAxis = DisplayStretchAxis.Width;
        settings.Display.SetScaleMode(DisplayScaleMode.Stretch);

        Assert.True(GameSettings.TryFromJson(settings.ToJson(), out GameSettings parsed));
        Assert.Equal(DisplayScaleMode.Stretch, parsed.Display.ScaleMode);
        Assert.Equal(DisplayStretchAxis.Width, parsed.Display.StretchAxis);
        Assert.Equal(DisplayStretchAspect.KeepWidth, parsed.Display.ResolveAspect(2560, 1440));
        Assert.Equal(DisplayStretchAspect.KeepWidth, parsed.Display.ResolveAspect(1280, 960));
    }

    [Fact]
    public void GameSettings_CloneCopiesScaleModeAndAxis()
    {
        var settings = new GameSettings();
        settings.Display.SetScaleMode(DisplayScaleMode.Fit);
        settings.Display.StretchAxis = DisplayStretchAxis.Free;

        GameSettings clone = settings.Clone();
        Assert.Equal(DisplayScaleMode.Fit, clone.Display.ScaleMode);
        Assert.Equal(DisplayStretchAxis.Free, clone.Display.StretchAxis);

        clone.Display.SetScaleMode(DisplayScaleMode.Custom);
        Assert.Equal(DisplayScaleMode.Fit, settings.Display.ScaleMode);

        var target = new DisplaySettings();
        target.CopyFrom(settings.Display);
        Assert.Equal(DisplayScaleMode.Fit, target.ScaleMode);
        Assert.Equal(DisplayStretchAxis.Free, target.StretchAxis);
    }

    [Fact]
    public void DisplaySectionInProject_ConfiguresSharp640x480IntegerStretch()
    {
        string repoRoot = FindRepoRoot();
        string project = File.ReadAllText(Path.Combine(repoRoot, "project.godot"));

        Assert.Contains("window/size/viewport_width=640", project, StringComparison.Ordinal);
        Assert.Contains("window/size/viewport_height=480", project, StringComparison.Ordinal);
        Assert.Contains("window/stretch/mode=\"canvas_items\"", project, StringComparison.Ordinal);
        Assert.Contains("window/stretch/aspect=\"keep\"", project, StringComparison.Ordinal);
        Assert.Contains("window/stretch/scale_mode=\"integer\"", project, StringComparison.Ordinal);
        Assert.Contains("Display=\"*res://src/UI/Display/DisplayManager.tscn\"", project, StringComparison.Ordinal);
    }

    private static string FindRepoRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "project.godot")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Не найден корень репозитория с project.godot.");
    }
}
