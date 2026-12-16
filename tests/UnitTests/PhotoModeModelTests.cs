using System;
using System.Collections.Generic;
using System.Linq;
using DarkSpace.Core.Input;
using DarkSpace.Core.UI;
using Xunit;

namespace DarkSpace.Tests.Unit;

public class PhotoModeModelTests
{
    [Fact]
    public void Open_SetsDefaultsAndResetsTransientState()
    {
        var model = new PhotoModeModel();
        model.Open(84f, networked: true);
        Assert.True(model.IsOpen);
        Assert.True(model.Networked);
        Assert.Equal(84f, model.Fov);
        Assert.Equal(84f, model.TargetFov);
        Assert.Equal(PhotoFilter.Normal, model.Filter);
        Assert.Equal(PhotoCameraView.Cockpit, model.CameraView);
        Assert.True(model.ShowPanel);
        Assert.False(model.ShowGrid);
        Assert.Equal(0f, model.Yaw);
        Assert.Equal(0f, model.Pitch);
        Assert.False(model.ToastVisible);
        Assert.Equal(0f, model.Flash);

        model.TogglePanel();
        model.ToggleGrid();
        model.ToggleCameraView();
        model.CycleFilter();
        model.Advance(0.25f);
        model.Close();

        Assert.False(model.IsOpen);
        Assert.True(model.ShowPanel);
        Assert.False(model.ShowGrid);
        Assert.Equal(PhotoCameraView.Cockpit, model.CameraView);
        Assert.Equal(PhotoFilter.Ps1, model.Filter);

        model.Open(78f);
        Assert.False(model.Networked);
        Assert.Equal(0f, model.Yaw);
        Assert.Equal(0f, model.Pitch);
        Assert.True(model.ShowPanel);
        Assert.False(model.ShowGrid);
        Assert.Equal(PhotoFilter.Ps1, model.Filter);
    }

    [Fact]
    public void Open_ClampsInvalidAndOutOfRangeFov()
    {
        var model = new PhotoModeModel();
        model.Open(5f);
        Assert.Equal(PhotoModeCatalog.MinFov, model.Fov);
        model.Close();
        model.Open(500f);
        Assert.Equal(PhotoModeCatalog.MaxFov, model.Fov);
        model.Close();
        model.Open(float.NaN);
        Assert.Equal(PhotoModeCatalog.DefaultFov, model.Fov);
    }

    [Fact]
    public void MouseLook_RightAndUpDirections_AreClampedByPitchAndWrapYaw()
    {
        var model = new PhotoModeModel();
        model.Open(78f);
        model.AddLookDelta(100f, 0f);
        Assert.True(model.TargetYaw > 0f);
        model.AddLookDelta(0f, -100f);
        Assert.True(model.TargetPitch > 0f);

        model.SetLookTarget(0f, 99f);
        Assert.Equal(PhotoModeCatalog.MaxPitchRadians, model.TargetPitch);
        model.SetLookTarget(0f, -99f);
        Assert.Equal(-PhotoModeCatalog.MaxPitchRadians, model.TargetPitch);

        model.SetLookTarget(100f * MathF.PI, 0f);
        Assert.InRange(model.TargetYaw, -MathF.PI, MathF.PI);
        Assert.True(float.IsFinite(model.TargetYaw));
    }

    [Fact]
    public void LookSmoothing_ApproachesTargetGraduallyAndConverges()
    {
        var model = new PhotoModeModel();
        model.Open(78f);
        model.SetLookTarget(0.5f, 0.3f);
        model.Advance(0.016f);
        Assert.True(model.Yaw > 0f && model.Yaw < 0.5f);
        Assert.True(model.Pitch > 0f && model.Pitch < 0.3f);

        for (int i = 0; i < 120; i++)
        {
            model.Advance(0.016f);
        }

        Assert.Equal(0.5f, model.Yaw, 3);
        Assert.Equal(0.3f, model.Pitch, 3);
    }

    [Fact]
    public void LookAxis_IsOptionalAndProducesSmoothMotion()
    {
        var model = new PhotoModeModel();
        model.Open(78f);
        model.ApplyLookAxis(1f, 0f, 0.1f);
        Assert.True(model.TargetYaw > 0f);
        model.Advance(0.016f);
        Assert.True(model.Yaw > 0f && model.Yaw < model.TargetYaw);
        Assert.Equal(0f, model.Pitch);
    }

    [Fact]
    public void Zoom_StepsAndTriggers_ClampFovAndSmooth()
    {
        var model = new PhotoModeModel();
        model.Open(78f);
        model.ZoomBySteps(1);
        Assert.True(model.TargetFov < 78f);
        Assert.Equal(78f, model.Fov);
        model.Advance(0.016f);
        Assert.True(model.Fov < 78f && model.Fov > model.TargetFov);

        model.ZoomBySteps(-50);
        Assert.Equal(PhotoModeCatalog.MaxFov, model.TargetFov);
        model.ZoomBySteps(100);
        Assert.Equal(PhotoModeCatalog.MinFov, model.TargetFov);

        model.AdjustZoom(-1f, 1f);
        float after = model.TargetFov;
        Assert.True(after > PhotoModeCatalog.MinFov);
        model.AdjustZoom(1f, 0f);
        Assert.Equal(after, model.TargetFov);
    }

    [Fact]
    public void Filters_CycleBothDirectionsAndHaveDistinctTitles()
    {
        var titles = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < PhotoModeCatalog.FilterCount; i++)
        {
            PhotoFilter filter = PhotoModeCatalog.FilterAt(i);
            Assert.Equal(i, (int)filter);
            string title = PhotoModeCatalog.FilterTitle(filter);
            Assert.False(string.IsNullOrWhiteSpace(title));
            Assert.True(titles.Add(title));
        }

        Assert.Equal(PhotoFilter.Normal, PhotoModeCatalog.CycleFilter(PhotoFilter.Crt, 1));
        Assert.Equal(PhotoFilter.Crt, PhotoModeCatalog.CycleFilter(PhotoFilter.Normal, -1));
        Assert.Equal(PhotoFilter.Normal, PhotoModeCatalog.CycleFilter(PhotoFilter.Ps1, -1));

        var model = new PhotoModeModel();
        model.Open(78f);
        for (int i = 0; i < PhotoModeCatalog.FilterCount; i++)
        {
            model.CycleFilter();
        }

        Assert.Equal(PhotoFilter.Normal, model.Filter);
        model.CycleFilter(-1);
        Assert.Equal(PhotoFilter.Crt, model.Filter);
    }

    [Fact]
    public void ViewToggle_ResetsLookAndTogglesPanelAndGrid()
    {
        var model = new PhotoModeModel();
        model.Open(78f);
        model.SetLookTarget(1f, 0.4f);
        model.Advance(0.1f);
        model.ToggleCameraView();
        Assert.Equal(PhotoCameraView.External, model.CameraView);
        Assert.Equal(0f, model.Yaw);
        Assert.Equal(0f, model.Pitch);
        Assert.Equal(0f, model.TargetYaw);
        Assert.Equal(0f, model.TargetPitch);
        model.ToggleCameraView();
        Assert.Equal(PhotoCameraView.Cockpit, model.CameraView);
        Assert.Equal("КАБИНА", PhotoModeCatalog.ViewTitle(PhotoCameraView.Cockpit));
        Assert.Equal("ВНЕШНИЙ", PhotoModeCatalog.ViewTitle(PhotoCameraView.External));

        model.TogglePanel();
        Assert.False(model.ShowPanel);
        model.ToggleGrid();
        Assert.True(model.ShowGrid);
    }

    [Fact]
    public void ResultToast_AndFlash_ExpireByTimers()
    {
        var model = new PhotoModeModel();
        model.Open(78f);
        model.ShowResult(true, "СКРИНШОТ СОХРАНЁН: darkspace_test.png");
        Assert.True(model.ToastVisible);
        Assert.True(model.ToastSuccess);
        Assert.Equal(1f, model.Flash);
        model.Advance(PhotoModeCatalog.FlashSeconds * 0.5f);
        Assert.InRange(model.Flash, 0.01f, 0.99f);
        model.Advance(PhotoModeCatalog.FlashSeconds);
        Assert.Equal(0f, model.Flash);
        Assert.True(model.ToastVisible);
        model.Advance(PhotoModeCatalog.ToastSeconds);
        Assert.False(model.ToastVisible);
        Assert.Equal(string.Empty, model.ToastText);

        model.ShowResult(false, null);
        Assert.True(model.ToastVisible);
        Assert.False(model.ToastSuccess);
        Assert.Equal(0f, model.Flash);
        Assert.False(string.IsNullOrWhiteSpace(model.ToastText));
    }

    [Fact]
    public void Advance_IgnoresInvalidDeltaAndIsDeterministic()
    {
        var first = new PhotoModeModel();
        var second = new PhotoModeModel();
        foreach (PhotoModeModel model in new[] { first, second })
        {
            model.Open(78f);
            model.AddLookDelta(40f, -25f);
            model.ZoomBySteps(2);
            model.CycleFilter();
            model.ToggleCameraView();
        }

        float[] steps = { 0.016f, 0.033f, float.NaN, -1f, 0.1f, 0.25f };
        foreach (float dt in steps)
        {
            first.Advance(dt);
            second.Advance(dt);
        }

        Assert.Equal(first.Yaw, second.Yaw);
        Assert.Equal(first.Pitch, second.Pitch);
        Assert.Equal(first.Fov, second.Fov);
        Assert.True(float.IsFinite(first.Yaw));
        Assert.True(float.IsFinite(first.Fov));
    }

    [Fact]
    public void ScreenshotFileName_UsesTimestampAndAddsUniqueSuffix()
    {
        string baseName = PhotoModeCatalog.BuildScreenshotFileName("20261215_143005");
        Assert.Equal("darkspace_20261215_143005.png", baseName);

        var used = new HashSet<string>(StringComparer.Ordinal) { baseName, "darkspace_20261215_143005_2.png" };
        string unique = PhotoModeCatalog.BuildScreenshotFileName("20261215_143005", used.Contains);
        Assert.Equal("darkspace_20261215_143005_3.png", unique);
        Assert.DoesNotContain("/", unique);
        Assert.DoesNotContain("\\", unique);
    }

    [Fact]
    public void ScreenshotFileName_SanitizesTimestampAndFallsBack()
    {
        string sanitized = PhotoModeCatalog.BuildScreenshotFileName("../evil:name?");
        Assert.StartsWith("darkspace_", sanitized);
        Assert.EndsWith(".png", sanitized);
        Assert.DoesNotContain("/", sanitized);
        Assert.DoesNotContain("\\", sanitized);
        Assert.DoesNotContain(":", sanitized);
        Assert.DoesNotContain("..", sanitized);
        Assert.DoesNotContain("?", sanitized);

        Assert.Equal("darkspace_shot.png", PhotoModeCatalog.BuildScreenshotFileName(null));
        Assert.Equal("darkspace_shot.png", PhotoModeCatalog.BuildScreenshotFileName("   "));
        Assert.Equal("darkspace_shot.png", PhotoModeCatalog.BuildScreenshotFileName("///"));
    }

    [Fact]
    public void PhotoModeAction_HasF10BindingAndInputContextRules()
    {
        // F9 занят быстрой загрузкой: фоторежим переехал на F10 (см. docs/save-slots.md).
        IReadOnlyList<Binding> bindings = BindingTable.GetDeviceDefaults(InputDeviceKind.KeyboardMouse, InputAction.PhotoMode);
        Assert.Contains(bindings, b => b.Device == BindingDevice.Keyboard && b.Code == (int)KeyId.F10 && b.IsPhysical);
        Assert.Null(BindingTable.FindConflict(InputAction.PhotoMode, Binding.Key(KeyId.F10)));
        Assert.Equal("photo_mode", InputAction.PhotoMode.ToActionName());
        Assert.True(InputActionNames.TryParseActionName("photo_mode", out InputAction parsed));
        Assert.Equal(InputAction.PhotoMode, parsed);

        Assert.True(ContextResolver.IsActionAllowed(InputContext.Flight, InputAction.PhotoMode));
        Assert.True(ContextResolver.IsActionAllowed(InputContext.PhotoMode, InputAction.PhotoMode));
        Assert.False(ContextResolver.IsActionAllowed(InputContext.PhotoMode, InputAction.FlightSupercruise));
        Assert.True(InputContext.PhotoMode.IsModal());
        Assert.Equal(PointerMode.Captured, InputContext.PhotoMode.PointerModeFor());
        Assert.True(InputContext.PhotoMode.Priority() > InputContext.Pause.Priority());
        Assert.Equal("[F10]", PromptFormatter.Prompt(InputAction.PhotoMode, InputDeviceKind.KeyboardMouse));
        Assert.Equal("фоторежим", PromptFormatter.ActionName(InputAction.PhotoMode));

        foreach (InputDeviceKind device in Enum.GetValues<InputDeviceKind>())
        {
            string prompt = PromptFormatter.Prompt(InputAction.PhotoMode, device);
            Assert.False(string.IsNullOrWhiteSpace(prompt));
            Assert.DoesNotContain("?", prompt);
            string hint = PromptFormatter.PhotoModeHint(device);
            Assert.False(string.IsNullOrWhiteSpace(hint));
            Assert.True(hint.Length <= 220, $"Слишком длинная подсказка фоторежима ({hint.Length}): {hint}");
            if (PromptFormatter.IsGamepad(device))
            {
                Assert.DoesNotContain("[", hint);
                Assert.DoesNotContain("W/S", hint);
                Assert.DoesNotContain("Esc", hint);
                Assert.DoesNotContain("Enter", hint);
                Assert.DoesNotContain("Shift", hint);
            }
        }

        string compact = PromptFormatter.FlightHelpCompact(InputDeviceKind.KeyboardMouse);
        Assert.Contains("[F10]", compact);
        Assert.True(compact.Split('\n').All(line => line.Length <= 220));
    }
}
