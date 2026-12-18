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