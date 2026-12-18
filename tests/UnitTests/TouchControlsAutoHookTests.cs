using System;
using System.IO;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Input;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Автоподключение тач-оверлея: определение платформы, секция <c>touchControls</c> в настройках,
/// выбор режима по контексту и видимость на модальных панелях/под клавиатурой/без фокуса.
/// </summary>
public sealed class TouchControlsAutoHookTests
{
    private static readonly TouchPlatformInfo Desktop = TouchPlatformInfo.Desktop;
    private static readonly TouchPlatformInfo Touch = TouchPlatformInfo.TouchDevice;
    private static readonly TouchPlatformInfo Headless = TouchPlatformInfo.HeadlessRuntime;

    // ------------------------------------------------------------------ Определение платформы

    [Fact]
    public void Platform_AutoAttach_OnlyOnTouchDevices()
    {
        Assert.False(Desktop.AutoAttach);
        Assert.True(Touch.AutoAttach);
        Assert.False(Headless.AutoAttach);
        Assert.False(Desktop.HasTouch);
        Assert.True(Touch.HasTouch);
    }

    [Fact]
    public void Platform_TouchscreenWithoutMobileFeature_StillAutoAttaches()
    {
        var touchscreenOnly = new TouchPlatformInfo(TouchscreenAvailable: true, MobileFeature: false, Headless: false);
        var mobileOnly = new TouchPlatformInfo(TouchscreenAvailable: false, MobileFeature: true, Headless: false);

        Assert.True(touchscreenOnly.AutoAttach);
        Assert.True(mobileOnly.AutoAttach);
    }

    [Fact]
    public void Platform_HeadlessNeverAutoAttaches_EvenWithTouch()
    {
        var headlessTouch = new TouchPlatformInfo(TouchscreenAvailable: true, MobileFeature: true, Headless: true);

        Assert.False(headlessTouch.AutoAttach);
        Assert.False(TouchControlsPolicy.ShouldActivate(TouchOverlayState.Flight, settings: null, headlessTouch));
    }

    [Fact]
    public void Resolve_WithoutSavedSection_UsesPlatformDefault()
    {
        Assert.True(TouchControlsPolicy.Resolve(null, Touch).Enabled);
        Assert.False(TouchControlsPolicy.Resolve(null, Desktop).Enabled);
        Assert.False(TouchControlsPolicy.Resolve(null, Headless).Enabled);
    }

    [Fact]
    public void Resolve_UserChoice_WinsOverPlatformDefault()
    {
        var disabled = new TouchControlsSettings { Enabled = false };
        var enabledOnDesktop = new TouchControlsSettings { Enabled = true, Scale = 1.4f, LeftHanded = true };

        Assert.False(TouchControlsPolicy.Resolve(disabled, Touch).Enabled);
        TouchControlsSettings desktop = TouchControlsPolicy.Resolve(enabledOnDesktop, Desktop);
        Assert.True(desktop.Enabled);
        Assert.Equal(1.4f, desktop.Scale, 3);
        Assert.True(desktop.LeftHanded);
    }

    [Fact]
    public void Resolve_ReturnsCopy_AndClampsValues()
    {
        var saved = new TouchControlsSettings { Enabled = true, Scale = 9f, Opacity = -3f, Deadzone = 0.9f };
        TouchControlsSettings resolved = TouchControlsPolicy.Resolve(saved, Touch);

        Assert.Equal(TouchControlsSettings.MaxScale, resolved.Scale, 3);
        Assert.Equal(TouchControlsSettings.MinOpacity, resolved.Opacity, 3);
        Assert.Equal(TouchControlsSettings.MaxDeadzone, resolved.Deadzone, 3);
        Assert.Equal(9f, saved.Scale, 3);
        Assert.NotSame(saved, resolved);
    }

    // ------------------------------------------------------------------ Настройки в settings.json

    [Fact]
    public void GameSettings_TouchControls_RoundTripThroughJson()
    {
        var game = new GameSettings
        {
            TouchControls = new TouchControlsSettings
            {
                Version = TouchControlsSettings.CurrentVersion,
                Enabled = true,
                Scale = 1.25f,
                Opacity = 0.6f,
                Deadzone = 0.2f,
                Sensitivity = 1.4f,
                Exponent = 1.8f,
                LeftHanded = true,
                ShowActionButtons = false,
            },
        };

        string json = game.ToJson();
        Assert.Contains("\"touchControls\"", json, StringComparison.Ordinal);

        Assert.True(GameSettings.TryFromJson(json, out GameSettings parsed));
        Assert.NotNull(parsed.TouchControls);
        TouchControlsSettings touch = parsed.TouchControls!;
        Assert.Equal(TouchControlsSettings.CurrentVersion, touch.Version);
        Assert.True(touch.Enabled);
        Assert.Equal(1.25f, touch.Scale, 3);
        Assert.Equal(0.6f, touch.Opacity, 3);
        Assert.Equal(0.2f, touch.Deadzone, 3);
        Assert.Equal(1.4f, touch.Sensitivity, 3);
        Assert.Equal(1.8f, touch.Exponent, 3);
        Assert.True(touch.LeftHanded);
        Assert.False(touch.ShowActionButtons);
    }

    [Fact]
    public void GameSettings_WithoutTouchSection_StaysUnset()
    {
        Assert.Null(new GameSettings().TouchControls);

        Assert.True(GameSettings.TryFromJson("{}", out GameSettings empty));
        Assert.Null(empty.TouchControls);

        Assert.True(GameSettings.TryFromJson("{\"touchControls\": null}", out GameSettings explicitNull));
        Assert.Null(explicitNull.TouchControls);

        // Normalize не создаёт секцию: отсутствие в файле означает «авто по платформе».
        var settings = new GameSettings();
        settings.Normalize();
        Assert.Null(settings.TouchControls);
    }

    [Fact]
    public void GameSettings_CloneOfTouchSection_IsIndependent()
    {
        var original = new GameSettings
        {
            TouchControls = new TouchControlsSettings { Enabled = true, LeftHanded = true, Scale = 1.3f },
        };

        GameSettings clone = original.Clone();
        Assert.NotNull(clone.TouchControls);
        Assert.NotSame(original.TouchControls, clone.TouchControls);

        clone.TouchControls!.Enabled = false;
        clone.TouchControls.Scale = 0.7f;
        Assert.True(original.TouchControls!.Enabled);
        Assert.Equal(1.3f, original.TouchControls.Scale, 3);
    }

    [Fact]
    public void GameSettings_OutOfRangeTouchSection_IsClamped()
    {
        Assert.True(GameSettings.TryFromJson(
            "{\"touchControls\": {\"enabled\": true, \"scale\": 42, \"opacity\": 42, \"deadzone\": -5}}",
            out GameSettings parsed));
        Assert.NotNull(parsed.TouchControls);
        TouchControlsSettings touch = parsed.TouchControls!;
        Assert.True(touch.Enabled);
        Assert.Equal(TouchControlsSettings.MaxScale, touch.Scale, 3);
        Assert.Equal(TouchControlsSettings.MaxOpacity, touch.Opacity, 3);
        Assert.Equal(TouchControlsSettings.MinDeadzone, touch.Deadzone, 3);
    }

    [Fact]
    public void SavedSection_FromFile_DrivesResolvedSettings()
    {
        var json = "{\"touchControls\": {\"enabled\": false, \"scale\": 1.1}}";
        Assert.True(GameSettings.TryFromJson(json, out GameSettings parsed));

        TouchControlsSettings resolved = TouchControlsPolicy.Resolve(parsed.TouchControls, Touch);
        Assert.False(resolved.Enabled);
        Assert.Equal(1.1f, resolved.Scale, 3);
    }

    // ------------------------------------------------------------------ Режим по контексту

    [Theory]
    [InlineData(InputContext.Flight, false, TouchControlsMode.Flight)]
    [InlineData(InputContext.FlightLanding, false, TouchControlsMode.Flight)]
    [InlineData(InputContext.ShipInterior, false, TouchControlsMode.Flight)]
    [InlineData(InputContext.StationRoam, false, TouchControlsMode.Hub)]
    [InlineData(InputContext.StationLaunch, false, TouchControlsMode.Hub)]
    [InlineData(InputContext.Flight, true, TouchControlsMode.Surface)]
    [InlineData(InputContext.FlightLanding, true, TouchControlsMode.Surface)]
    [InlineData(InputContext.StationRoam, true, TouchControlsMode.Hub)]
    public void Mode_MapsFromContext(InputContext context, bool surfaceWalking, TouchControlsMode expected)
    {
        Assert.True(TouchControlsPolicy.TryResolveMode(context, surfaceWalking, out TouchControlsMode mode));
        Assert.Equal(expected, mode);
        Assert.Equal(expected, TouchControlsPolicy.ModeFor(new TouchOverlayState(context, surfaceWalking, false, true)));
    }

    [Theory]
    [InlineData(InputContext.Menu)]
    [InlineData(InputContext.MenuModal)]
    [InlineData(InputContext.Transition)]
    [InlineData(InputContext.Intro)]
    [InlineData(InputContext.Summary)]
    [InlineData(InputContext.Pause)]
    [InlineData(InputContext.GuideModal)]
    [InlineData(InputContext.Palette)]
    [InlineData(InputContext.FlightModal)]
    [InlineData(InputContext.StationModal)]
    [InlineData(InputContext.PhotoMode)]
    public void Mode_IsUndefinedOutsideWorldContexts(InputContext context)
    {
        Assert.False(TouchControlsPolicy.TryResolveMode(context, surfaceWalking: false, out _));
        Assert.Null(TouchControlsPolicy.ModeFor(new TouchOverlayState(context, false, false, true)));
        Assert.False(TouchControlsPolicy.TryResolveMode(context, surfaceWalking: true, out _));
    }

    [Fact]
    public void Mode_FlightFamily_IsRecognised()
    {
        Assert.True(TouchControlsPolicy.IsFlightFamily(InputContext.Flight));
        Assert.True(TouchControlsPolicy.IsFlightFamily(InputContext.FlightLanding));
        Assert.True(TouchControlsPolicy.IsFlightFamily(InputContext.FlightModal));
        Assert.True(TouchControlsPolicy.IsFlightFamily(InputContext.PhotoMode));
        Assert.True(TouchControlsPolicy.IsFlightFamily(InputContext.ShipInterior));
        Assert.False(TouchControlsPolicy.IsFlightFamily(InputContext.StationRoam));
        Assert.False(TouchControlsPolicy.IsFlightFamily(InputContext.Menu));
    }

    // ------------------------------------------------------------------ Видимость

    [Fact]
    public void Visible_InFlightOnTouchDevice()
    {
        Assert.True(TouchControlsPolicy.ShouldActivate(TouchOverlayState.Flight, settings: null, Touch));
        Assert.True(TouchControlsPolicy.ShouldActivate(TouchOverlayState.SurfaceWalk, settings: null, Touch));
        Assert.True(TouchControlsPolicy.ShouldActivate(TouchOverlayState.Hub, settings: null, Touch));
    }

    [Theory]
    [InlineData(InputContext.Pause)]
    [InlineData(InputContext.FlightModal)]
    [InlineData(InputContext.StationModal)]
    [InlineData(InputContext.MenuModal)]
    [InlineData(InputContext.Summary)]
    [InlineData(InputContext.Palette)]
    public void Hidden_OnModalPanels(InputContext context)
    {
        var state = new TouchOverlayState(context, SurfaceWalking: false, VirtualKeyboardVisible: false, AppFocused: true);

        Assert.True(context.IsModal());
        Assert.False(TouchControlsPolicy.IsOverlayAllowed(state));
        Assert.False(TouchControlsPolicy.ShouldActivate(state, settings: null, Touch));
    }

    [Fact]
    public void Hidden_WhileVirtualKeyboardIsOpen()
    {
        var state = new TouchOverlayState(InputContext.Flight, false, VirtualKeyboardVisible: true, AppFocused: true);

        Assert.False(TouchControlsPolicy.IsOverlayAllowed(state));
        Assert.False(TouchControlsPolicy.ShouldActivate(state, settings: null, Touch));
    }

    [Fact]
    public void Hidden_WhenWindowLosesFocus()
    {
        var state = new TouchOverlayState(InputContext.StationRoam, false, false, AppFocused: false);

        Assert.False(TouchControlsPolicy.IsOverlayAllowed(state));
        Assert.False(TouchControlsPolicy.ShouldActivate(state, settings: null, Touch));
    }

    [Fact]
    public void Hidden_WhenUserTurnedItOff()
    {
        var off = new TouchControlsSettings { Enabled = false };
        var on = new TouchControlsSettings { Enabled = true };

        Assert.False(TouchControlsPolicy.ShouldActivate(TouchOverlayState.Flight, off, Touch));
        Assert.True(TouchControlsPolicy.ShouldActivate(TouchOverlayState.Flight, on, Touch));
    }

    [Fact]
    public void DesktopToggle_TurnsOverlayOnWithoutTouchscreen()
    {
        var on = new TouchControlsSettings { Enabled = true };

        Assert.False(TouchControlsPolicy.ShouldActivate(TouchOverlayState.Flight, settings: null, Desktop));
        Assert.True(TouchControlsPolicy.ShouldActivate(TouchOverlayState.Flight, on, Desktop));
        Assert.True(TouchControlsPolicy.ShouldActivate(TouchOverlayState.Hub, on, Desktop));
    }

    [Fact]
    public void Hidden_InMenuEvenWhenEnabled()
    {
        var on = new TouchControlsSettings { Enabled = true };
        var menu = new TouchOverlayState(InputContext.Menu, false, false, true);

        Assert.False(TouchControlsPolicy.ShouldActivate(menu, on, Touch));
        Assert.False(TouchControlsPolicy.ShouldActivate(menu, on, Desktop));
    }

    [Fact]
    public void ShouldActivate_ByEnabledFlag_MatchesSettingsOverload()
    {
        TouchOverlayState[] states =
        {
            TouchOverlayState.Flight,
            TouchOverlayState.SurfaceWalk,
            TouchOverlayState.Hub,
            new(InputContext.Pause, false, false, true),
            new(InputContext.Flight, false, true, true),
            new(InputContext.Flight, false, false, false),
        };

        TouchPlatformInfo[] platforms = { Desktop, Touch, Headless };
        foreach (TouchControlsSettings? settings in new TouchControlsSettings?[]
                 {
                     null,
                     new TouchControlsSettings { Enabled = true },
                     new TouchControlsSettings { Enabled = false },
                 })
        {
            foreach (TouchPlatformInfo platform in platforms)
            {
                bool expected = TouchControlsPolicy.Resolve(settings, platform).Enabled;
                foreach (TouchOverlayState state in states)
                {
                    Assert.Equal(
                        TouchControlsPolicy.ShouldActivate(state, settings, platform),
                        TouchControlsPolicy.ShouldActivate(state, expected, platform));
                }
            }
        }
    }

    // ------------------------------------------------------------------ Запреты

    [Fact]
    public void CorePolicySource_HasNoForbiddenApis()
    {
        string path = Path.Combine(FindRepoRoot(), "src", "Core", "Input", "TouchControlsPolicy.cs");
        Assert.True(File.Exists(path), $"Нет файла {path}");
        string source = File.ReadAllText(path);

        Assert.DoesNotContain("Godot", source, StringComparison.Ordinal);
        string[] forbidden =
        {
            "DateTime",
            "System.Random",
            "Random.Shared",
            "Console.WriteLine",
            "Thread.Sleep",
        };

        foreach (string token in forbidden)
        {
            Assert.DoesNotContain(token, source, StringComparison.Ordinal);
        }
    }

    private static string FindRepoRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "DarkSpace.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Не найден корень репозитория (DarkSpace.sln).");
    }
}