using System;
using System.Collections.Generic;
using System.IO;
using DarkSpace.Core.Input;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты Phase 1 тач-управления: раскладка стиков/кнопок в безопасной зоне на 640×480,
/// ландшафте и портрете, клампы настроек, JSON round-trip, математика мёртвой зоны/кривой,
/// мультитач-хит-тестинг и отсутствие недетерминированных/движковых API в новой логике.
/// </summary>
public sealed class TouchControlsLayoutTests
{
    private static readonly TouchControlsSettings Defaults = new();

    public static IEnumerable<object[]> Frames()
    {
        yield return new object[] { 640f, 480f, TouchOrientation.Landscape };
        yield return new object[] { 1280f, 720f, TouchOrientation.Landscape };
        yield return new object[] { 844f, 390f, TouchOrientation.Landscape };
        yield return new object[] { 2340f, 1080f, TouchOrientation.Landscape };
        yield return new object[] { 320f, 240f, TouchOrientation.Landscape };
        yield return new object[] { 480f, 854f, TouchOrientation.Portrait };
        yield return new object[] { 1080f, 2340f, TouchOrientation.Portrait };
        yield return new object[] { 480f, 480f, TouchOrientation.Landscape };
    }

    [Fact]
    public void Settings_Defaults_MatchTouchPhase1()
    {
        var settings = new TouchControlsSettings();

        Assert.Equal(TouchControlsSettings.CurrentVersion, settings.Version);
        Assert.False(settings.Enabled);
        Assert.Equal(1.0f, settings.Scale, 3);
        Assert.Equal(0.75f, settings.Opacity, 3);
        Assert.Equal(0.12f, settings.Deadzone, 3);
        Assert.Equal(1.0f, settings.Sensitivity, 3);
        Assert.Equal(1.3f, settings.Exponent, 3);
        Assert.False(settings.LeftHanded);
        Assert.True(settings.ShowActionButtons);
    }

    [Fact]
    public void Settings_Normalize_ClampsRanges_AndKeepsBooleans()
    {
        var settings = new TouchControlsSettings
        {
            Version = 0,
            Enabled = true,
            Scale = 9f,
            Opacity = -3f,
            Deadzone = 2f,
            Sensitivity = 0f,
            Exponent = 10f,
            LeftHanded = true,
            ShowActionButtons = false,
        };

        settings.Normalize();

        Assert.Equal(TouchControlsSettings.CurrentVersion, settings.Version);
        Assert.True(settings.Enabled);
        Assert.Equal(TouchControlsSettings.MaxScale, settings.Scale, 3);
        Assert.Equal(TouchControlsSettings.MinOpacity, settings.Opacity, 3);
        Assert.Equal(TouchControlsSettings.MaxDeadzone, settings.Deadzone, 3);
        Assert.Equal(TouchControlsSettings.MinSensitivity, settings.Sensitivity, 3);
        Assert.Equal(TouchControlsSettings.MaxExponent, settings.Exponent, 3);
        Assert.True(settings.LeftHanded);
        Assert.False(settings.ShowActionButtons);
    }

    [Fact]
    public void Settings_Normalize_ReplacesNaNAndInfinityWithDefaults()
    {
        var settings = new TouchControlsSettings
        {
            Scale = float.NaN,
            Opacity = float.PositiveInfinity,
            Deadzone = float.NegativeInfinity,
            Sensitivity = float.NaN,
            Exponent = float.PositiveInfinity,
        };

        settings.Normalize();

        Assert.Equal(TouchControlsSettings.DefaultScale, settings.Scale, 3);
        Assert.Equal(TouchControlsSettings.DefaultOpacity, settings.Opacity, 3);
        Assert.Equal(TouchControlsSettings.DefaultDeadzone, settings.Deadzone, 3);
        Assert.Equal(TouchControlsSettings.DefaultSensitivity, settings.Sensitivity, 3);
        Assert.Equal(TouchControlsSettings.DefaultExponent, settings.Exponent, 3);
    }

    [Fact]
    public void Settings_Json_RoundTrips_WithCamelCaseKeys()
    {
        var settings = new TouchControlsSettings
        {
            Enabled = true,
            Scale = 1.35f,
            Opacity = 0.4f,
            Deadzone = 0.2f,
            Sensitivity = 1.7f,
            Exponent = 2.1f,
            LeftHanded = true,
            ShowActionButtons = false,
        };

        string json = settings.ToJson();

        Assert.Contains("\"scale\"", json, StringComparison.Ordinal);
        Assert.Contains("\"deadzone\"", json, StringComparison.Ordinal);
        Assert.Contains("\"leftHanded\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"Scale\"", json, StringComparison.Ordinal);

        Assert.True(TouchControlsSettings.TryFromJson(json, out TouchControlsSettings parsed));
        Assert.True(parsed.Enabled);
        Assert.Equal(settings.Scale, parsed.Scale, 3);
        Assert.Equal(settings.Opacity, parsed.Opacity, 3);
        Assert.Equal(settings.Deadzone, parsed.Deadzone, 3);
        Assert.Equal(settings.Sensitivity, parsed.Sensitivity, 3);
        Assert.Equal(settings.Exponent, parsed.Exponent, 3);
        Assert.True(parsed.LeftHanded);
        Assert.False(parsed.ShowActionButtons);
    }

    [Fact]
    public void Settings_Json_ReadsStringsCommentsAndTrailingCommas_WithClamping()
    {
        const string json = """
        {
          // миграция старого settings.json
          "enabled": true,
          "scale": "5.0",
          "opacity": -2,
          "deadzone": 0.9,
          "sensitivity": 9,
          "exponent": 0.1,
        }
        """;

        Assert.True(TouchControlsSettings.TryFromJson(json, out TouchControlsSettings parsed));
        Assert.True(parsed.Enabled);
        Assert.Equal(TouchControlsSettings.MaxScale, parsed.Scale, 3);
        Assert.Equal(TouchControlsSettings.MinOpacity, parsed.Opacity, 3);
        Assert.Equal(TouchControlsSettings.MaxDeadzone, parsed.Deadzone, 3);
        Assert.Equal(TouchControlsSettings.MaxSensitivity, parsed.Sensitivity, 3);
        Assert.Equal(TouchControlsSettings.MinExponent, parsed.Exponent, 3);
    }

    [Fact]
    public void Settings_Json_BrokenOrEmpty_GivesDefaults()
    {
        Assert.False(TouchControlsSettings.TryFromJson(null, out TouchControlsSettings fromNull));
        Assert.False(fromNull.Enabled);
        Assert.Equal(TouchControlsSettings.DefaultScale, fromNull.Scale, 3);

        Assert.False(TouchControlsSettings.TryFromJson("  ", out TouchControlsSettings fromBlank));
        Assert.Equal(TouchControlsSettings.DefaultOpacity, fromBlank.Opacity, 3);

        Assert.False(TouchControlsSettings.TryFromJson("{ not json", out TouchControlsSettings fromBroken));
        Assert.False(fromBroken.Enabled);

        Assert.True(TouchControlsSettings.TryFromJson("{}", out TouchControlsSettings fromEmptyObject));
        Assert.False(fromEmptyObject.Enabled);
        Assert.Equal(TouchControlsSettings.DefaultDeadzone, fromEmptyObject.Deadzone, 3);
    }

    [Fact]
    public void Settings_Json_IgnoresUnknownProperties()
    {
        Assert.True(TouchControlsSettings.TryFromJson(
            "{\"scale\":1.2,\"holiday\":true}",
            out TouchControlsSettings parsed));
        Assert.Equal(1.2f, parsed.Scale, 3);
    }

    [Theory]
    [MemberData(nameof(Frames))]
    public void Layout_PlacesSevenWidgets_InsideUsableArea(float width, float height, TouchOrientation expected)
    {
        TouchControlsFrame frame = TouchControlsLayout.Build(TouchControlsMode.Flight, Defaults, width, height);

        Assert.Equal(expected, frame.Orientation);
        Assert.False(frame.IsEmpty);
        Assert.Equal(7, frame.Widgets.Count);
        Assert.All(frame.Widgets, widget => AssertInside(widget.Rect, frame.UsableRect));
        Assert.All(frame.Widgets, widget => AssertInside(widget.Rect, frame.FrameRect));
        Assert.True(frame.HitSlop > 0f);
    }

    [Theory]
    [MemberData(nameof(Frames))]
    public void Layout_Widgets_NeverOverlap(float width, float height, TouchOrientation expected)
    {
        _ = expected;
        TouchControlsFrame frame = TouchControlsLayout.Build(TouchControlsMode.Surface, Defaults, width, height);

        for (int i = 0; i < frame.Widgets.Count; i++)
        {
            for (int j = i + 1; j < frame.Widgets.Count; j++)
            {
                TouchWidget first = frame.Widgets[i];
                TouchWidget second = frame.Widgets[j];
                Assert.False(
                    first.Rect.Intersects(second.Rect),
                    $"{first.Id} пересекается с {second.Id} на {width}×{height}");
            }
        }
    }

    [Theory]
    [MemberData(nameof(Frames))]
    public void Layout_SticksAtBottomCorners_ButtonsAboveThem(float width, float height, TouchOrientation expected)
    {
        _ = expected;
        TouchControlsFrame frame = TouchControlsLayout.Build(TouchControlsMode.Hub, Defaults, width, height);

        Assert.True(frame.TryGetWidget(TouchWidgetId.StickPrimary, out TouchWidget primary));
        Assert.True(frame.TryGetWidget(TouchWidgetId.StickSecondary, out TouchWidget secondary));

        Assert.True(primary.Rect.Left < secondary.Rect.Left);
        Assert.True(primary.Rect.Bottom > frame.UsableRect.Top + (frame.UsableRect.Height * 0.5f));
        Assert.Equal(frame.UsableRect.Bottom, primary.Rect.Bottom, 3);
        Assert.Equal(frame.UsableRect.Bottom, secondary.Rect.Bottom, 3);

        foreach (TouchWidgetId button in new[]
        {
            TouchWidgetId.ButtonInteract,
            TouchWidgetId.ButtonBack,
            TouchWidgetId.ButtonConfirm,
            TouchWidgetId.ButtonMap,
            TouchWidgetId.ButtonPause,
        })
        {
            Assert.True(frame.TryGetWidget(button, out TouchWidget widget));
            Assert.True(widget.Rect.Bottom <= primary.Rect.Top, $"{button} ниже стика");
        }
    }

    [Theory]
    [InlineData(TouchControlsMode.Flight)]
    [InlineData(TouchControlsMode.Surface)]
    [InlineData(TouchControlsMode.Hub)]
    public void Layout_SafeAreaInsets_PushWidgetsInward(TouchControlsMode mode)
    {
        var insets = new TouchInsets(24f, 10f, 30f, 48f);
        TouchControlsFrame frame = TouchControlsLayout.Build(mode, Defaults, 640f, 480f, insets);

        TouchRect safe = insets.Deflate(frame.FrameRect);
        Assert.All(frame.Widgets, widget => AssertInside(widget.Rect, safe));
        Assert.All(frame.Widgets, widget => AssertInside(widget.Rect, frame.UsableRect));
        Assert.True(frame.UsableRect.Left >= 24f + TouchControlsLayout.BaseEdgeInset - 0.01f);
        Assert.True(frame.UsableRect.Bottom <= 480f - 48f - TouchControlsLayout.BaseEdgeInset + 0.01f);
        Assert.Equal(mode, frame.Mode);
    }

    [Fact]
    public void Layout_640x480_KeepsSticksAboveBottomEdge()
    {
        TouchControlsFrame frame = TouchControlsLayout.Build(TouchControlsMode.Flight, Defaults, 640f, 480f);

        Assert.True(frame.TryGetWidget(TouchWidgetId.StickPrimary, out TouchWidget primary));
        Assert.Equal(TouchControlsLayout.BaseStickRadius, primary.Radius, 3);
        Assert.Equal(480f - TouchControlsLayout.BaseEdgeInset, primary.Rect.Bottom, 3);
        Assert.InRange(primary.CenterX, 0f, 640f);
    }

    [Fact]
    public void Layout_ScaleSetting_GrowsWidgets()
    {
        var small = new TouchControlsSettings { Scale = TouchControlsSettings.MinScale };
        var large = new TouchControlsSettings { Scale = TouchControlsSettings.MaxScale };

        TouchControlsFrame smallFrame = TouchControlsLayout.Build(TouchControlsMode.Flight, small, 640f, 480f);
        TouchControlsFrame largeFrame = TouchControlsLayout.Build(TouchControlsMode.Flight, large, 640f, 480f);

        Assert.True(smallFrame.TryGetWidget(TouchWidgetId.StickPrimary, out TouchWidget smallStick));
        Assert.True(largeFrame.TryGetWidget(TouchWidgetId.StickPrimary, out TouchWidget largeStick));
        Assert.True(largeStick.Radius > smallStick.Radius);
        Assert.True(largeFrame.HitSlop > smallFrame.HitSlop);

        Assert.True(largeFrame.TryGetWidget(TouchWidgetId.ButtonInteract, out TouchWidget largeButton));
        Assert.True(smallFrame.TryGetWidget(TouchWidgetId.ButtonInteract, out TouchWidget smallButton));
        Assert.True(largeButton.Rect.Width > smallButton.Rect.Width);
        Assert.All(largeFrame.Widgets, widget => AssertInside(widget.Rect, largeFrame.UsableRect));
    }

    [Fact]
    public void Layout_LeftHanded_MirrorsSticksAndButtons()
    {
        var rightHanded = new TouchControlsSettings();
        var leftHanded = new TouchControlsSettings { LeftHanded = true };

        TouchControlsFrame normal = TouchControlsLayout.Build(TouchControlsMode.Flight, rightHanded, 640f, 480f);
        TouchControlsFrame mirrored = TouchControlsLayout.Build(TouchControlsMode.Flight, leftHanded, 640f, 480f);

        Assert.True(normal.TryGetWidget(TouchWidgetId.StickPrimary, out TouchWidget normalPrimary));
        Assert.True(mirrored.TryGetWidget(TouchWidgetId.StickPrimary, out TouchWidget mirroredPrimary));
        Assert.True(mirroredPrimary.CenterX > normalPrimary.CenterX);

        Assert.True(normal.TryGetWidget(TouchWidgetId.ButtonInteract, out TouchWidget normalInteract));
        Assert.True(mirrored.TryGetWidget(TouchWidgetId.ButtonInteract, out TouchWidget mirroredInteract));
        Assert.Equal(
            mirrored.UsableRect.Left + mirrored.UsableRect.Right - normalInteract.Rect.Right,
            mirroredInteract.Rect.Left,
            3);
        Assert.All(mirrored.Widgets, widget => AssertInside(widget.Rect, mirrored.UsableRect));
    }

    [Fact]
    public void Layout_HideButtons_LeavesTwoSticks()
    {
        var settings = new TouchControlsSettings { ShowActionButtons = false };
        TouchControlsFrame frame = TouchControlsLayout.Build(TouchControlsMode.Flight, settings, 640f, 480f);

        Assert.Equal(2, frame.Widgets.Count);
        Assert.True(frame.HitTest(320f, 240f) is null);
        Assert.Null(frame.HitTest(586f, 359f));
        Assert.Equal(TouchWidgetId.StickPrimary, frame.HitTest(54f, 426f));
    }

    [Fact]
    public void Layout_TinyFrame_IsEmpty_AndSafe()
    {
        TouchControlsFrame frame = TouchControlsLayout.Build(TouchControlsMode.Flight, Defaults, 40f, 40f);

        Assert.True(frame.IsEmpty);
        Assert.Empty(frame.Widgets);
        Assert.Null(frame.HitTest(20f, 20f));
    }

    [Fact]
    public void Layout_HitTest_RespectsSlop_AndReturnsTopmost()
    {
        TouchControlsFrame frame = TouchControlsLayout.Build(TouchControlsMode.Flight, Defaults, 640f, 480f);
        Assert.True(frame.TryGetWidget(TouchWidgetId.ButtonInteract, out TouchWidget interact));

        // Внутри кнопки и чуть выше её видимой рамки (в пределах допуска пальца).
        Assert.Equal(TouchWidgetId.ButtonInteract, frame.HitTest(interact.CenterX, interact.CenterY));
        Assert.Equal(
            TouchWidgetId.ButtonInteract,
            frame.HitTest(interact.CenterX, interact.Rect.Top - 1.5f));

        // Далеко от элементов — промах.
        Assert.Null(frame.HitTest(320f, 200f));

        // Ручная раскладка: последний элемент списка перекрывает первый.
        var overlap = new TouchRect(10f, 10f, 20f, 20f);
        var widgets = new List<TouchWidget>
        {
            new(TouchWidgetId.ButtonMap, TouchWidgetKind.Button, overlap, 0f),
            new(TouchWidgetId.ButtonPause, TouchWidgetKind.Button, overlap, 0f),
        };
        var manual = new TouchControlsFrame(
            TouchControlsMode.Flight,
            TouchOrientation.Landscape,
            new TouchRect(0f, 0f, 640f, 480f),
            new TouchRect(0f, 0f, 640f, 480f),
            widgets,
            0f);
        Assert.Equal(TouchWidgetId.ButtonPause, manual.HitTest(15f, 15f));
    }

    [Fact]
    public void SafeInsets_ConvertFromScreenPixels()
    {
        TouchInsets insets = TouchControlsLayout.ConvertSafeInsets(120f, 0f, 120f, 33f, 2400f, 1080f, 640f, 480f);

        Assert.Equal(32f, insets.Left, 3);
        Assert.Equal(0f, insets.Top, 3);
        Assert.Equal(32f, insets.Right, 3);
        Assert.Equal(33f * 480f / 1080f, insets.Bottom, 3);
    }

    [Fact]
    public void SafeInsets_DegenerateInputs_GiveZero()
    {
        Assert.Equal(TouchInsets.Zero, TouchControlsLayout.ConvertSafeInsets(10f, 10f, 10f, 10f, 0f, 0f, 640f, 480f));
        Assert.Equal(TouchInsets.Zero, TouchControlsLayout.ConvertSafeInsets(10f, 10f, 10f, 10f, 800f, 600f, 0f, 0f));

        var insets = new TouchInsets(float.NaN, -5f, float.PositiveInfinity, 4f);
        TouchRect safe = insets.Deflate(new TouchRect(0f, 0f, 640f, 480f));
        Assert.Equal(new TouchRect(0f, 0f, 640f, 476f), safe);
    }

    [Fact]
    public void Orientation_DetectedFromFrameAspect()
    {
        Assert.Equal(TouchOrientation.Landscape, TouchControlsLayout.DetectOrientation(640f, 480f));
        Assert.Equal(TouchOrientation.Portrait, TouchControlsLayout.DetectOrientation(480f, 854f));
        Assert.Equal(TouchOrientation.Landscape, TouchControlsLayout.DetectOrientation(480f, 480f));
    }

    [Fact]
    public void StickMath_AppliesDeadzoneCurveAndGain()
    {
        const float radius = 100f;

        Assert.True(TouchStickMath.Evaluate(0f, 0f, radius, 0.12f, 1f, 1.3f).IsIdle);
        Assert.True(TouchStickMath.Evaluate(radius * 0.1f, 0f, radius, 0.12f, 1f, 1.3f).IsIdle);
        Assert.True(TouchStickMath.Evaluate(radius * 0.12f, 0f, radius, 0.12f, 1f, 1.3f).IsIdle);

        TouchStickVector shaped = TouchStickMath.Evaluate(radius * 0.6f, 0f, radius, 0.12f, 1f, 1.3f);
        Assert.Equal(0.4548f, shaped.X, 3);
        Assert.Equal(0f, shaped.Y, 3);

        TouchStickVector boosted = TouchStickMath.Evaluate(radius * 0.6f, 0f, radius, 0.12f, 2f, 1.3f);
        Assert.Equal(0.9097f, boosted.X, 3);

        TouchStickVector linear = TouchStickMath.Evaluate(radius * 0.5f, 0f, radius, 0f, 1f, 1f);
        Assert.Equal(0.5f, linear.X, 3);
    }

    [Fact]
    public void StickMath_ClampsToUnitCircle_AndKeepsDirection()
    {
        TouchStickVector saturated = TouchStickMath.Evaluate(300f, 400f, 50f, 0f, 1f, 1f);

        Assert.Equal(0.6f, saturated.X, 3);
        Assert.Equal(0.8f, saturated.Y, 3);
        Assert.Equal(1f, saturated.Magnitude, 3);
    }

    [Fact]
    public void StickMath_DegenerateInputs_ReturnZero()
    {
        Assert.True(TouchStickMath.Evaluate(float.NaN, 0f, 50f, 0f, 1f, 1f).IsIdle);
        Assert.True(TouchStickMath.Evaluate(0f, float.PositiveInfinity, 50f, 0f, 1f, 1f).IsIdle);
        Assert.True(TouchStickMath.Evaluate(10f, 10f, 0f, 0f, 1f, 1f).IsIdle);
        Assert.True(TouchStickMath.Evaluate(10f, 10f, float.NaN, 0f, 1f, 1f).IsIdle);
    }

    [Fact]
    public void Tracker_SupportsTwoSticksAtOnce_AndIgnoresOccupiedWidgets()
    {
        TouchControlsFrame frame = TouchControlsLayout.Build(TouchControlsMode.Flight, Defaults, 640f, 480f);
        Assert.True(frame.TryGetWidget(TouchWidgetId.StickPrimary, out TouchWidget primary));
        Assert.True(frame.TryGetWidget(TouchWidgetId.StickSecondary, out TouchWidget secondary));
        Assert.True(frame.TryGetWidget(TouchWidgetId.ButtonInteract, out TouchWidget interact));

        var tracker = new TouchControlsPointerTracker();

        TouchPointerUpdate? first = tracker.Down(frame, 0, primary.CenterX, primary.CenterY);
        Assert.NotNull(first);
        Assert.Equal(TouchWidgetId.StickPrimary, first!.Value.Widget);
        Assert.Equal(TouchPointerPhase.Down, first.Value.Phase);
        Assert.True(first.Value.Stick.IsIdle);

        TouchPointerUpdate? second = tracker.Down(frame, 1, secondary.CenterX, secondary.CenterY);
        Assert.NotNull(second);
        Assert.Equal(TouchWidgetId.StickSecondary, second!.Value.Widget);
        Assert.Equal(2, tracker.ActiveCount);

        // Третий палец на занятый стик игнорируется.
        Assert.Null(tracker.Down(frame, 2, primary.CenterX, primary.CenterY));

        // Кнопка доступна, пока оба стика заняты.
        TouchPointerUpdate? button = tracker.Down(frame, 3, interact.CenterX, interact.CenterY);
        Assert.NotNull(button);
        Assert.Equal(TouchWidgetId.ButtonInteract, button!.Value.Widget);
        Assert.True(TouchControlsLabels.IsButton(button.Value.Widget));
        Assert.Equal(3, tracker.ActiveCount);

        // Оба стика двигаются независимо.
        TouchPointerUpdate? movePrimary = tracker.Move(0, primary.CenterX + (primary.Radius * 0.8f), primary.CenterY);
        TouchPointerUpdate? moveSecondary = tracker.Move(
            1,
            secondary.CenterX,
            secondary.CenterY + (secondary.Radius * 0.8f));
        Assert.NotNull(movePrimary);
        Assert.NotNull(moveSecondary);
        Assert.True(movePrimary!.Value.Stick.X > 0.5f);
        Assert.True(MathF.Abs(movePrimary.Value.Stick.Y) < 0.001f);
        Assert.True(moveSecondary!.Value.Stick.Y > 0.5f);
        Assert.True(MathF.Abs(moveSecondary.Value.Stick.X) < 0.001f);
    }

    [Fact]
    public void Tracker_ReleasesPointers_AndRejectsUnknownOrDuplicate()
    {
        TouchControlsFrame frame = TouchControlsLayout.Build(TouchControlsMode.Surface, Defaults, 640f, 480f);
        Assert.True(frame.TryGetWidget(TouchWidgetId.StickPrimary, out TouchWidget primary));

        var tracker = new TouchControlsPointerTracker();

        Assert.Null(tracker.Move(7, 10f, 10f));
        Assert.Null(tracker.Up(7));
        Assert.Null(tracker.Down(frame, -1, primary.CenterX, primary.CenterY));
        Assert.Null(tracker.Down(frame, 0, float.NaN, primary.CenterY));

        Assert.NotNull(tracker.Down(frame, 0, primary.CenterX, primary.CenterY));
        Assert.Null(tracker.Down(frame, 0, primary.CenterX, primary.CenterY));

        TouchPointerUpdate? released = tracker.Up(0);
        Assert.NotNull(released);
        Assert.Equal(TouchPointerPhase.Up, released!.Value.Phase);
        Assert.True(released.Value.Stick.IsIdle);
        Assert.Equal(0, tracker.ActiveCount);

        // После отпускания элемент снова свободен.
        Assert.NotNull(tracker.Down(frame, 1, primary.CenterX, primary.CenterY));
    }

    [Fact]
    public void Tracker_ReleaseAll_ReturnsHeldWidgets_InTouchOrder()
    {
        TouchControlsFrame frame = TouchControlsLayout.Build(TouchControlsMode.Hub, Defaults, 640f, 480f);
        Assert.True(frame.TryGetWidget(TouchWidgetId.StickPrimary, out TouchWidget primary));
        Assert.True(frame.TryGetWidget(TouchWidgetId.ButtonBack, out TouchWidget back));

        var tracker = new TouchControlsPointerTracker();
        Assert.NotNull(tracker.Down(frame, 4, primary.CenterX, primary.CenterY));
        Assert.NotNull(tracker.Down(frame, 5, back.CenterX, back.CenterY));

        IReadOnlyList<TouchWidgetId> released = tracker.ReleaseAll();

        Assert.Equal(2, released.Count);
        Assert.Equal(TouchWidgetId.StickPrimary, released[0]);
        Assert.Equal(TouchWidgetId.ButtonBack, released[1]);
        Assert.Equal(0, tracker.ActiveCount);
        Assert.Empty(tracker.ReleaseAll());
        Assert.True(tracker.GetStick(TouchWidgetId.StickPrimary).IsIdle);
    }

    [Fact]
    public void Tracker_UsesSettingsDeadzoneAndSensitivity()
    {
        var settings = new TouchControlsSettings { Deadzone = 0.3f, Sensitivity = 0.5f, Exponent = 1f };
        TouchControlsFrame frame = TouchControlsLayout.Build(TouchControlsMode.Flight, settings, 640f, 480f);
        Assert.True(frame.TryGetWidget(TouchWidgetId.StickPrimary, out TouchWidget primary));

        var tracker = new TouchControlsPointerTracker(settings);
        Assert.NotNull(tracker.Down(frame, 0, primary.CenterX, primary.CenterY));

        // Внутри мёртвой зоны 0.3 — ноль.
        TouchPointerUpdate? near = tracker.Move(0, primary.CenterX + (primary.Radius * 0.2f), primary.CenterY);
        Assert.NotNull(near);
        Assert.True(near!.Value.Stick.IsIdle);

        // На краю радиуса: (1 − 0.3) / 0.7 = 1 → ×0.5 = 0.5.
        TouchPointerUpdate? edge = tracker.Move(0, primary.CenterX + primary.Radius, primary.CenterY);
        Assert.NotNull(edge);
        Assert.Equal(0.5f, edge!.Value.Stick.X, 2);

        Assert.True(tracker.TryGetPointer(TouchWidgetId.StickPrimary, out int pointerId));
        Assert.Equal(0, pointerId);
        Assert.True(tracker.IsHeld(TouchWidgetId.StickPrimary));
    }

    [Fact]
    public void Labels_AndActions_CoverAllWidgets()
    {
        Assert.Equal("ПОЛЁТ", TouchControlsLabels.ModeTitle(TouchControlsMode.Flight));
        Assert.Equal("ПОВЕРХНОСТЬ", TouchControlsLabels.ModeTitle(TouchControlsMode.Surface));
        Assert.Equal("ХАБ", TouchControlsLabels.ModeTitle(TouchControlsMode.Hub));

        Assert.Equal("E", TouchControlsLabels.Label(TouchWidgetId.ButtonInteract));
        Assert.Equal("OK", TouchControlsLabels.Label(TouchWidgetId.ButtonConfirm));
        Assert.Equal("", TouchControlsLabels.Label(TouchWidgetId.StickPrimary));
        Assert.False(TouchControlsLabels.IsButton(TouchWidgetId.StickPrimary));
        Assert.False(TouchControlsLabels.IsButton(TouchWidgetId.StickSecondary));

        var actions = new HashSet<InputAction>();
        foreach (TouchWidgetId widget in Enum.GetValues<TouchWidgetId>())
        {
            string label = TouchControlsLabels.Label(widget);
            if (TouchControlsLabels.IsButton(widget))
            {
                Assert.False(string.IsNullOrWhiteSpace(label));
                Assert.True(label.Length <= 7);
                InputAction action = TouchControlsLabels.Action(widget);
                Assert.True(Enum.IsDefined(action));
                Assert.True(actions.Add(action), $"Действие {action} повторяется");
            }
            else
            {
                Assert.Equal(string.Empty, label);
            }
        }

        Assert.Equal(5, actions.Count);
    }

    [Fact]
    public void CoreTouchSources_DoNotUseForbiddenApis()
    {
        string root = FindRepoRoot();
        string[] files =
        {
            Path.Combine(root, "src", "Core", "Input", "TouchControlsLayout.cs"),
            Path.Combine(root, "src", "UI", "Input", "TouchControlsOverlay.cs"),
        };

        string[] forbidden =
        {
            "DateTime",
            "System.Random",
            "new Random(",
            "Random.Shared",
            "Guid",
            "GetHashCode",
            "Console.WriteLine",
            "Thread.Sleep",
            "Stopwatch",
            "Environment.TickCount",
            "CultureInfo.CurrentCulture",
        };

        foreach (string file in files)
        {
            Assert.True(File.Exists(file), $"Нет файла {file}");
            string source = File.ReadAllText(file);
            if (file.Contains(Path.Combine("Core", "Input"), StringComparison.OrdinalIgnoreCase))
            {
                Assert.DoesNotContain("Godot", source, StringComparison.Ordinal);
            }

            foreach (string token in forbidden)
            {
                Assert.DoesNotContain(token, source, StringComparison.Ordinal);
            }
        }
    }

    private static void AssertInside(TouchRect rect, TouchRect bounds)
    {
        const float epsilon = 0.01f;
        Assert.False(rect.IsEmpty);
        Assert.True(rect.Left >= bounds.Left - epsilon, $"{rect.Left} < {bounds.Left}");
        Assert.True(rect.Top >= bounds.Top - epsilon, $"{rect.Top} < {bounds.Top}");
        Assert.True(rect.Right <= bounds.Right + epsilon, $"{rect.Right} > {bounds.Right}");
        Assert.True(rect.Bottom <= bounds.Bottom + epsilon, $"{rect.Bottom} > {bounds.Bottom}");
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