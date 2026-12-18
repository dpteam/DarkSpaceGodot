using System;
using DarkSpace.Core.UI;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Юнит-тесты чистой математики вписывания кадра 640×480 в окно: letterbox/pillarbox,
/// целочисленный масштаб, обрезка и пересчёт координат мыши.
/// </summary>
public sealed class DisplayLayoutTests
{
    [Fact]
    public void Keep_AtExactDoubleScale_HasNoBars()
    {
        DisplayLayoutResult layout = DisplayLayout.ComputeDefault(1280, 960);

        Assert.Equal(0.0, layout.Content.X, 6);
        Assert.Equal(0.0, layout.Content.Y, 6);
        Assert.Equal(1280.0, layout.Content.Width, 6);
        Assert.Equal(960.0, layout.Content.Height, 6);
        Assert.Equal(2.0, layout.ScaleX, 6);
        Assert.Equal(0.0, layout.PillarboxWidth, 6);
        Assert.Equal(0.0, layout.LetterboxHeight, 6);
        Assert.False(layout.HasBars);
        Assert.False(layout.IsCropped);
        Assert.Equal(640.0, layout.ViewportWidth, 6);
        Assert.Equal(480.0, layout.ViewportHeight, 6);
    }

    [Fact]
    public void Keep_16By9Window_GivesPillarbox()
    {
        DisplayLayoutResult layout = DisplayLayout.ComputeDefault(1920, 1080, DisplayStretchAspect.Keep, integerScale: false);

        Assert.Equal(2.25, layout.ScaleX, 6);
        Assert.Equal(240.0, layout.Content.X, 6);
        Assert.Equal(0.0, layout.Content.Y, 6);
        Assert.Equal(1440.0, layout.Content.Width, 6);
        Assert.Equal(1080.0, layout.Content.Height, 6);
        Assert.Equal(480.0, layout.PillarboxWidth, 6);
        Assert.Equal(0.0, layout.LetterboxHeight, 6);
        Assert.True(layout.HasBars);
        Assert.False(layout.IsCropped);
    }

    [Fact]
    public void Keep_SquareWindow_GivesLetterbox()
    {
        DisplayLayoutResult layout = DisplayLayout.ComputeDefault(1000, 1000, DisplayStretchAspect.Keep, integerScale: false);

        Assert.Equal(1.5625, layout.ScaleX, 6);
        Assert.Equal(0.0, layout.Content.X, 6);
        Assert.Equal(125.0, layout.Content.Y, 6);
        Assert.Equal(1000.0, layout.Content.Width, 6);
        Assert.Equal(750.0, layout.Content.Height, 6);
        Assert.Equal(250.0, layout.LetterboxHeight, 6);
        Assert.Equal(0.0, layout.PillarboxWidth, 6);
    }

    [Fact]
    public void IntegerScale_RoundsDownAndAddsBothBars()
    {
        DisplayLayoutResult layout = DisplayLayout.ComputeDefault(1920, 1080, DisplayStretchAspect.Keep, integerScale: true);

        Assert.Equal(2.0, layout.ScaleX, 6);
        Assert.Equal(320.0, layout.Content.X, 6);
        Assert.Equal(60.0, layout.Content.Y, 6);
        Assert.Equal(1280.0, layout.Content.Width, 6);
        Assert.Equal(960.0, layout.Content.Height, 6);
        Assert.Equal(640.0, layout.PillarboxWidth, 6);
        Assert.Equal(120.0, layout.LetterboxHeight, 6);
    }

    [Fact]
    public void IntegerScale_NeverGoesBelowOne_SoSmallWindowCrops()
    {
        DisplayLayoutResult layout = DisplayLayout.ComputeDefault(320, 240);

        Assert.Equal(1.0, layout.ScaleX, 6);
        Assert.Equal(-160.0, layout.Content.X, 6);
        Assert.Equal(-120.0, layout.Content.Y, 6);
        Assert.Equal(640.0, layout.Content.Width, 6);
        Assert.Equal(480.0, layout.Content.Height, 6);
        Assert.True(layout.IsCropped);
        Assert.False(layout.HasBars);
    }

    [Fact]
    public void KeepWidth_FillsWidthAndCropsTopBottom()
    {
        DisplayLayoutResult layout = DisplayLayout.ComputeDefault(1920, 1080, DisplayStretchAspect.KeepWidth, integerScale: false);

        Assert.Equal(3.0, layout.ScaleX, 6);
        Assert.Equal(0.0, layout.Content.X, 6);
        Assert.Equal(-180.0, layout.Content.Y, 6);
        Assert.Equal(1920.0, layout.Content.Width, 6);
        Assert.Equal(1440.0, layout.Content.Height, 6);
        Assert.True(layout.IsCropped);
        Assert.False(layout.HasBars);
    }

    [Fact]
    public void KeepHeight_FillsHeightAndPillarboxes()
    {
        DisplayLayoutResult layout = DisplayLayout.ComputeDefault(1920, 1080, DisplayStretchAspect.KeepHeight, integerScale: false);

        Assert.Equal(2.25, layout.ScaleX, 6);
        Assert.Equal(240.0, layout.Content.X, 6);
        Assert.Equal(0.0, layout.Content.Y, 6);
        Assert.Equal(1440.0, layout.Content.Width, 6);
        Assert.Equal(1080.0, layout.Content.Height, 6);
        Assert.Equal(480.0, layout.PillarboxWidth, 6);
    }

    [Fact]
    public void Expand_FillsWindowAndExpandsLogicalViewport()
    {
        DisplayLayoutResult layout = DisplayLayout.ComputeDefault(1000, 1000, DisplayStretchAspect.Expand, integerScale: false);

        Assert.Equal(1.5625, layout.ScaleX, 6);
        Assert.Equal(0.0, layout.Content.X, 6);
        Assert.Equal(0.0, layout.Content.Y, 6);
        Assert.Equal(1000.0, layout.Content.Width, 6);
        Assert.Equal(1000.0, layout.Content.Height, 6);
        Assert.Equal(640.0, layout.ViewportWidth, 6);
        Assert.Equal(640.0, layout.ViewportHeight, 6);
        Assert.False(layout.HasBars);
    }

    [Fact]
    public void Ignore_StretchesAxesIndependently()
    {
        DisplayLayoutResult layout = DisplayLayout.ComputeDefault(1000, 500, DisplayStretchAspect.Ignore, integerScale: true);

        Assert.Equal(1.5625, layout.ScaleX, 6);
        Assert.Equal(500.0 / 480.0, layout.ScaleY, 6);
        Assert.False(layout.IsUniformScale);
        Assert.Equal(0.0, layout.PillarboxWidth, 6);
        Assert.Equal(0.0, layout.LetterboxHeight, 6);
        Assert.Equal(640.0, layout.ViewportWidth, 6);
        Assert.Equal(480.0, layout.ViewportHeight, 6);
    }

    [Fact]
    public void MouseMapping_AccountsForBarsAndScale()
    {
        DisplayLayoutResult layout = DisplayLayout.ComputeDefault(1920, 1080, DisplayStretchAspect.Keep, integerScale: false);

        DisplayPoint topLeft = DisplayLayout.WindowToViewport(layout, 240, 0);
        Assert.Equal(0.0, topLeft.X, 6);
        Assert.Equal(0.0, topLeft.Y, 6);

        DisplayPoint center = DisplayLayout.WindowToViewport(layout, 960, 540);
        Assert.Equal(320.0, center.X, 6);
        Assert.Equal(240.0, center.Y, 6);

        DisplayPoint inBar = DisplayLayout.WindowToViewport(layout, 100, 540);
        Assert.True(inBar.X < 0.0);

        Assert.False(DisplayLayout.ContainsWindowPoint(layout, 100, 540));
        Assert.True(DisplayLayout.ContainsWindowPoint(layout, 960, 540));
        Assert.True(DisplayLayout.ContainsWindowPoint(layout, 240, 0));

        DisplayPoint back = DisplayLayout.ViewportToWindow(layout, center.X, center.Y);
        Assert.Equal(960.0, back.X, 6);
        Assert.Equal(540.0, back.Y, 6);
    }

    [Fact]
    public void MouseMapping_RoundTripsOnArbitraryWindow()
    {
        DisplayLayoutResult layout = DisplayLayout.Compute(640, 480, 1333, 777, DisplayStretchAspect.Keep, integerScale: true);

        foreach ((double x, double y) in new[] { (0.0, 0.0), (320.0, 240.0), (639.0, 479.0) })
        {
            DisplayPoint window = DisplayLayout.ViewportToWindow(layout, x, y);
            DisplayPoint viewport = DisplayLayout.WindowToViewport(layout, window.X, window.Y);
            Assert.Equal(x, viewport.X, 6);
            Assert.Equal(y, viewport.Y, 6);
        }
    }

    [Fact]
    public void CustomBaseSize_IsHonoured()
    {
        DisplayLayoutResult layout = DisplayLayout.Compute(320, 200, 1280, 800, DisplayStretchAspect.Keep, integerScale: false);

        Assert.Equal(4.0, layout.ScaleX, 6);
        Assert.Equal(1280.0, layout.Content.Width, 6);
        Assert.Equal(800.0, layout.Content.Height, 6);
        Assert.Equal(320.0, layout.ViewportWidth, 6);
        Assert.Equal(200.0, layout.ViewportHeight, 6);
    }

    [Fact]
    public void InvalidBaseSize_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => DisplayLayout.Compute(0, 480, 640, 480, DisplayStretchAspect.Keep, false));
        Assert.Throws<ArgumentOutOfRangeException>(() => DisplayLayout.Compute(640, 0, 640, 480, DisplayStretchAspect.Keep, false));
    }

    [Fact]
    public void NonPositiveWindow_IsTreatedAsOnePixel()
    {
        DisplayLayoutResult layout = DisplayLayout.ComputeDefault(0, -10);

        Assert.Equal(1, layout.WindowWidth);
        Assert.Equal(1, layout.WindowHeight);
        Assert.True(layout.IsCropped);
    }

    [Fact]
    public void PixelPerfectMode_GivesIntegerScaleAndBars()
    {
        var display = new DisplaySettings();
        display.SetScaleMode(DisplayScaleMode.PixelPerfect);

        DisplayLayoutResult layout = DisplayLayout.ComputeForSettings(display, 1920, 1080);

        Assert.Equal(2.0, layout.ScaleX, 6);
        Assert.True(layout.IsUniformScale);
        Assert.Equal(320.0, layout.Content.X, 6);
        Assert.Equal(60.0, layout.Content.Y, 6);
        Assert.Equal(1280.0, layout.Content.Width, 6);
        Assert.Equal(960.0, layout.Content.Height, 6);
        Assert.True(layout.HasBars);
        Assert.False(layout.IsCropped);
    }

    [Fact]
    public void StretchMode_FillsWindowWithoutBars()
    {
        var display = new DisplaySettings { StretchAxis = DisplayStretchAxis.Auto };
        display.SetScaleMode(DisplayScaleMode.Stretch);

        DisplayLayoutResult layout = DisplayLayout.ComputeForSettings(display, 1920, 1080);

        Assert.Equal(3.0, layout.ScaleX, 6);
        Assert.Equal(0.0, layout.Content.X, 6);
        Assert.Equal(-180.0, layout.Content.Y, 6);
        Assert.Equal(1920.0, layout.Content.Width, 6);
        Assert.Equal(1440.0, layout.Content.Height, 6);
        Assert.False(layout.HasBars);
        Assert.True(layout.IsCropped);
    }

    [Fact]
    public void StretchMode_ByHeight_KeepsAspectAndPillarboxes()
    {
        var display = new DisplaySettings { StretchAxis = DisplayStretchAxis.Height };
        display.SetScaleMode(DisplayScaleMode.Stretch);

        DisplayLayoutResult layout = DisplayLayout.ComputeForSettings(display, 1920, 1080);

        Assert.Equal(2.25, layout.ScaleX, 6);
        Assert.Equal(240.0, layout.Content.X, 6);
        Assert.Equal(480.0, layout.PillarboxWidth, 6);
        Assert.Equal(0.0, layout.LetterboxHeight, 6);
    }

    [Fact]
    public void StretchMode_Free_DistortsAxesIndependently()
    {
        var display = new DisplaySettings { StretchAxis = DisplayStretchAxis.Free };
        display.SetScaleMode(DisplayScaleMode.Stretch);

        DisplayLayoutResult layout = DisplayLayout.ComputeForSettings(display, 1000, 500);

        Assert.False(layout.IsUniformScale);
        Assert.Equal(1.5625, layout.ScaleX, 6);
        Assert.Equal(500.0 / 480.0, layout.ScaleY, 6);
        Assert.False(layout.HasBars);
        Assert.True(display.StretchesWithoutAspect);
    }

    [Fact]
    public void FitMode_KeepsWholeFrameWithFractionalScale()
    {
        var display = new DisplaySettings();
        display.SetScaleMode(DisplayScaleMode.Fit);

        DisplayLayoutResult layout = DisplayLayout.ComputeForSettings(display, 1920, 1080);

        Assert.Equal(2.25, layout.ScaleX, 6);
        Assert.Equal(240.0, layout.Content.X, 6);
        Assert.Equal(0.0, layout.Content.Y, 6);
        Assert.Equal(1440.0, layout.Content.Width, 6);
        Assert.Equal(1080.0, layout.Content.Height, 6);
        Assert.True(layout.HasBars);
        Assert.False(layout.IsCropped);
    }

    [Fact]
    public void CustomMode_KeepsLegacyExpandBehaviour()
    {
        var display = new DisplaySettings { Aspect = DisplayStretchAspect.Expand, PixelPerfect = true };
        display.SetScaleMode(DisplayScaleMode.Custom);

        DisplayLayoutResult layout = DisplayLayout.ComputeForSettings(display, 1000, 1000);

        Assert.Equal(1.0, layout.ScaleX, 6);
        Assert.Equal(1000.0, layout.ViewportWidth, 6);
        Assert.Equal(1000.0, layout.ViewportHeight, 6);
        Assert.False(layout.HasBars);
    }

    [Fact]
    public void ComputeForSettings_Null_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => DisplayLayout.ComputeForSettings(null!, 640, 480));
    }
}
