using System;
using System.Collections.Generic;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.UI;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты фактического кадра HUD: в «Растянуть»/Expand кадр 640×480 доходит до краёв окна
/// (без боковых полос мира без HUD), в «Вписать»/«Пикселях» остаётся центрированным, а
/// безопасные зоны не выходят за кадр и не пересекаются после преобразования.
/// </summary>
public sealed class HudFrameLayoutTests
{
    /// <summary>Логические viewport-ы 16:9, 21:9, 4:3 и 5:4 (как их считает DisplayLayout).</summary>
    public static IEnumerable<object[]> FillViewports()
    {
        // 16:9 (1280×720, Expand/KeepHeight): ширина расширена до 853, высота 480.
        yield return new object[] { 853f, 480f };
        // 21:9 (2560×1080): ширина 1137, высота 480.
        yield return new object[] { 1137f, 480f };
        // 4:3 (1280×960, Keep/пиксели): кадр 640×480 без полей внутри кадра.
        yield return new object[] { 640f, 480f };
        // 5:4 (1280×1024, Expand): ширина 640, высота расширена до 512.
        yield return new object[] { 640f, 512f };
        // UI scale 150% на 16:9: логический viewport 568×320.
        yield return new object[] { 568f, 320f };
    }

    [Theory]
    [MemberData(nameof(FillViewports))]
    public void Fill_CoversWholeViewport_WithoutBars(float width, float height)
    {
        HudFrameTransform frame = HudFrameLayout.Compute(width, height, HudFrameFit.Fill);

        Assert.True(frame.ScaleX > 0f && frame.ScaleY > 0f);
        Assert.Equal(0f, frame.OffsetX, 3);
        Assert.Equal(0f, frame.OffsetY, 3);

        // Углы кадра совпадают с углами viewport — боковых/верхних полос без HUD нет.
        (float left, float top) = frame.ToViewport(0f, 0f);
        (float right, float bottom) = frame.ToViewport(HudLayoutZones.DesignWidth, HudLayoutZones.DesignHeight);
        Assert.Equal(0f, left, 3);
        Assert.Equal(0f, top, 3);
        Assert.Equal(width, right, 3);
        Assert.Equal(height, bottom, 3);
    }

    [Theory]
    [MemberData(nameof(FillViewports))]
    public void Fill_KeepsFlightZonesInsideFrame_AndDisjoint(float width, float height)
    {
        HudFrameTransform frame = HudFrameLayout.Compute(width, height, HudFrameFit.Fill);
        var mapped = new List<HudRect>();
        foreach (HudRect zone in HudLayoutZones.AllFlight)
        {
            HudRect screen = frame.ToViewportRect(zone);
            Assert.False(screen.IsEmpty, $"зона стала пустой: {zone}");
            Assert.True(screen.X >= -0.01f && screen.Y >= -0.01f, $"зона вне кадра: {zone} → {screen}");
            Assert.True(screen.Right <= width + 0.01f, $"зона вышла справа: {zone} → {screen}");
            Assert.True(screen.Bottom <= height + 0.01f, $"зона вышла снизу: {zone} → {screen}");
            mapped.Add(screen);
        }

        for (int i = 0; i < mapped.Count; i++)
        {
            for (int j = i + 1; j < mapped.Count; j++)
            {
                Assert.False(
                    OverlapsByMoreThan(mapped[i], mapped[j], 0.05f),
                    $"зоны пересеклись после растяжения: {mapped[i]} vs {mapped[j]} ({width}×{height})");
            }
        }
    }

    /// <summary>Пересечение с площадью больше допуска (касание краями и округление не считаются).</summary>
    private static bool OverlapsByMoreThan(HudRect a, HudRect b, float tolerance)
    {
        float overlapX = Math.Min(a.Right, b.Right) - Math.Max(a.Left, b.Left);
        float overlapY = Math.Min(a.Bottom, b.Bottom) - Math.Max(a.Top, b.Top);
        return overlapX > tolerance && overlapY > tolerance;
    }

    [Theory]
    [MemberData(nameof(FillViewports))]
    public void Fill_ToDesign_IsInverseOfToViewport(float width, float height)
    {
        HudFrameTransform frame = HudFrameLayout.Compute(width, height, HudFrameFit.Fill);

        foreach ((float x, float y) in new[] { (0f, 0f), (320f, 240f), (639f, 479f), (96f, 300f) })
        {
            (float vx, float vy) = frame.ToViewport(x, y);
            (float dx, float dy) = frame.ToDesign(vx, vy);
            Assert.Equal(x, dx, 2);
            Assert.Equal(y, dy, 2);
        }
    }

    [Fact]
    public void Fill_OnExactDesignFrame_IsIdentity()
    {
        HudFrameTransform frame = HudFrameLayout.Compute(640f, 480f, HudFrameFit.Fill);

        Assert.True(frame.IsIdentity);
        Assert.True(frame.IsUniform);
        Assert.Equal((320f, 240f), frame.ToViewport(320f, 240f));
    }

    [Theory]
    [MemberData(nameof(FillViewports))]
    public void Letterbox_MatchesLegacyCenteredTransform(float width, float height)
    {
        HudViewportTransform legacy = HudLayoutModel.ComputeTransform(width, height);
        HudFrameTransform frame = HudFrameLayout.Compute(width, height, HudFrameFit.Letterbox);

        Assert.Equal(legacy.Scale, frame.ScaleX, 5);
        Assert.Equal(legacy.Scale, frame.ScaleY, 5);
        Assert.Equal(legacy.OffsetX, frame.OffsetX, 5);
        Assert.Equal(legacy.OffsetY, frame.OffsetY, 5);
        Assert.True(frame.IsUniform);
    }

    [Fact]
    public void Letterbox_OnWideExpandViewport_CentersTheFrame()
    {
        // Прежнее поведение «Вписать»: кадр 640×480 по центру расширенного viewport.
        HudFrameTransform frame = HudFrameLayout.Compute(853f, 480f, HudFrameFit.Letterbox);

        Assert.Equal(1f, frame.ScaleX, 5);
        Assert.Equal(106f, frame.OffsetX, 3);
        Assert.Equal(0f, frame.OffsetY, 3);
    }

    [Fact]
    public void InvalidViewport_FallsBackToIdentity()
    {
        HudFrameTransform frame = HudFrameLayout.Compute(0f, -5f, HudFrameFit.Fill);

        Assert.True(frame.IsIdentity);
        Assert.Equal((640f, 480f), frame.ToViewport(640f, 480f));
    }

    public static IEnumerable<object[]> HudFillSettings()
    {
        // name, stretchMode, scaleMode, aspect, expected
        yield return new object[] { "pixel-perfect", DisplayStretchMode.CanvasItems, DisplayScaleMode.PixelPerfect, DisplayStretchAspect.Keep, false };
        yield return new object[] { "fit", DisplayStretchMode.CanvasItems, DisplayScaleMode.Fit, DisplayStretchAspect.Keep, false };
        yield return new object[] { "custom-keep", DisplayStretchMode.CanvasItems, DisplayScaleMode.Custom, DisplayStretchAspect.Keep, false };
        yield return new object[] { "custom-expand", DisplayStretchMode.CanvasItems, DisplayScaleMode.Custom, DisplayStretchAspect.Expand, true };
        yield return new object[] { "custom-keep-width", DisplayStretchMode.Viewport, DisplayScaleMode.Custom, DisplayStretchAspect.KeepWidth, true };
        yield return new object[] { "custom-keep-height", DisplayStretchMode.CanvasItems, DisplayScaleMode.Custom, DisplayStretchAspect.KeepHeight, true };
        yield return new object[] { "custom-ignore", DisplayStretchMode.CanvasItems, DisplayScaleMode.Custom, DisplayStretchAspect.Ignore, true };
        yield return new object[] { "stretch-auto", DisplayStretchMode.CanvasItems, DisplayScaleMode.Stretch, DisplayStretchAspect.Keep, true };
        yield return new object[] { "stretch-height", DisplayStretchMode.CanvasItems, DisplayScaleMode.Stretch, DisplayStretchAspect.Keep, true };
        yield return new object[] { "disabled-ignore", DisplayStretchMode.Disabled, DisplayScaleMode.Custom, DisplayStretchAspect.Ignore, false };
    }

    [Theory]
    [MemberData(nameof(HudFillSettings))]
    public void DisplaySettings_DecidesWhetherHudFillsViewport(
        string name,
        DisplayStretchMode stretchMode,
        DisplayScaleMode scaleMode,
        DisplayStretchAspect aspect,
        bool expected)
    {
        var settings = new DisplaySettings
        {
            StretchMode = stretchMode,
            ScaleMode = scaleMode,
            Aspect = aspect,
        };

        Assert.True(expected == settings.HudFillsViewport, $"{name}: ожидалось {expected}");
    }

    [Fact]
    public void StretchAxis_KeepsHudFillingForAllAxes()
    {
        var settings = new DisplaySettings { ScaleMode = DisplayScaleMode.Stretch };
        foreach (DisplayStretchAxis axis in DisplaySettings.StretchAxisCycle)
        {
            settings.StretchAxis = axis;
            Assert.True(settings.HudFillsViewport, $"ось {axis} должна заливать viewport");
        }
    }

    [Fact]
    public void DisplayFrame_LayoutOnSixteenByNine_HasNoWorldBars()
    {
        // 1280×720, режим «Растянуть»: логический viewport шире кадра, HUD обязан заполнить его.
        DisplaySettings settings = new()
        {
            ScaleMode = DisplayScaleMode.Stretch,
            WindowWidth = 1280,
            WindowHeight = 720,
        };
        DisplayLayoutResult layout = DisplayLayout.ComputeForSettings(settings, 1280, 720);
        HudFrameTransform frame = HudFrameLayout.Compute(
            (float)layout.ViewportWidth,
            (float)layout.ViewportHeight,
            settings.HudFillsViewport ? HudFrameFit.Fill : HudFrameFit.Letterbox);

        Assert.False(layout.HasBars);
        Assert.Equal(0f, frame.OffsetX, 3);
        (float right, _) = frame.ToViewport(HudLayoutZones.DesignWidth, 0f);
        Assert.Equal((float)layout.ViewportWidth, right, 3);
    }

    [Theory]
    [InlineData(3, false, 3, true)]
    [InlineData(3, false, 4, false)]
    [InlineData(WorldSimulation.StationTargetIndex, true, -1, true)]
    [InlineData(3, true, 3, false)]
    [InlineData(-1, false, -1, false)]
    public void IsSameSelectedTarget_ComparesBodyAndStationIndices(
        int selectedBodyIndex,
        bool destinationIsStation,
        int destinationBodyIndex,
        bool expected)
    {
        bool same = HudOverlayPolicy.IsSameSelectedTarget(
            selectedBodyIndex,
            destinationIsStation,
            destinationBodyIndex,
            WorldSimulation.StationTargetIndex);

        Assert.Equal(expected, same);
    }
}