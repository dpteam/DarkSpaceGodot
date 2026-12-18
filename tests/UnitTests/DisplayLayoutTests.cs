using System;
using DarkSpace.Core.UI;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Юнит-тесты чистой математики вписывания кадра 640×480 в окно: letterbox/pillarbox,
/// целочисленный масштаб, растяжение, расширение логического viewport (Expand) и пересчёт
/// координат мыши. Ожидания повторяют <c>Window::_update_viewport_size</c> Godot 4.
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
        Assert.Equal(1.0, layout.DesignScale, 6);
        Assert.Equal(0.0, layout.DesignX, 6);
        Assert.Equal(0.0, layout.DesignY, 6);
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
        Assert.Equal(640.0, layout.ViewportWidth, 6);
        Assert.Equal(480.0, layout.ViewportHeight, 6);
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
    public void IntegerScale_NeverGoesBelowOne_SoSmallWindowCropsFromTopLeft()
    {
        // Godot прижимает кадр к левому верхнему углу и обрезает его окном (полей нет).
        DisplayLayoutResult layout = DisplayLayout.ComputeDefault(320, 240);

        Assert.Equal(1.0, layout.ScaleX, 6);
        Assert.Equal(0.0, layout.Content.X, 6);
        Assert.Equal(0.0, layout.Content.Y, 6);
        Assert.Equal(640.0, layout.Content.Width, 6);
        Assert.Equal(480.0, layout.Content.Height, 6);
        Assert.True(layout.IsCropped);
        Assert.False(layout.HasBars);
    }

    [Fact]
    public void KeepWidth_16By9Window_KeepsFrameProportionsWithBars()
    {
        // KeepWidth в Godot сохраняет ширину кадра: окно шире кадра → поля по бокам, а не обрезка.
        DisplayLayoutResult layout = DisplayLayout.ComputeDefault(1920, 1080, DisplayStretchAspect.KeepWidth, integerScale: false);

        Assert.Equal(2.25, layout.ScaleX, 6);
        Assert.Equal(240.0, layout.Content.X, 6);
        Assert.Equal(1440.0, layout.Content.Width, 6);
        Assert.Equal(0.0, layout.Content.Y, 6);
        Assert.Equal(640.0, layout.ViewportWidth, 6);
        Assert.Equal(480.0, layout.ViewportHeight, 6);
        Assert.True(layout.HasBars);
        Assert.False(layout.IsCropped);
    }

    [Fact]
    public void KeepWidth_TallerWindow_FillsWidthAndExtendsViewport()
    {
        // Окно уже кадра (5:4): KeepWidth заливает ширину и расширяет логический viewport по высоте.
        DisplayLayoutResult layout = DisplayLayout.ComputeDefault(1280, 1024, DisplayStretchAspect.KeepWidth, integerScale: false);

        Assert.Equal(2.0, layout.ScaleX, 6);
        Assert.Equal(2.0, layout.ScaleY, 6);
        Assert.Equal(0.0, layout.Content.X, 6);
        Assert.Equal(0.0, layout.Content.Y, 6);
        Assert.Equal(1280.0, layout.Content.Width, 6);
        Assert.Equal(1024.0, layout.Content.Height, 6);
        Assert.Equal(640.0, layout.ViewportWidth, 6);
        Assert.Equal(512.0, layout.ViewportHeight, 6);
        // Кадр 640×480 центрируется по высоте расширенного viewport.
        Assert.Equal(1.0, layout.DesignScale, 6);
        Assert.Equal(0.0, layout.DesignX, 6);
        Assert.Equal(16.0, layout.DesignY, 6);
        Assert.False(layout.HasBars);
    }

    [Fact]
    public void KeepHeight_16By9Window_FillsWindowAndExtendsViewport()
    {
        DisplayLayoutResult layout = DisplayLayout.ComputeDefault(1920, 1080, DisplayStretchAspect.KeepHeight, integerScale: false);

        Assert.Equal(1920.0 / 853.0, layout.ScaleX, 6);
        Assert.Equal(2.25, layout.ScaleY, 6);
        Assert.Equal(0.0, layout.Content.X, 6);
        Assert.Equal(0.0, layout.Content.Y, 6);
        Assert.Equal(1920.0, layout.Content.Width, 6);
        Assert.Equal(1080.0, layout.Content.Height, 6);
        Assert.Equal(853.0, layout.ViewportWidth, 6);
        Assert.Equal(480.0, layout.ViewportHeight, 6);
        Assert.False(layout.HasBars);
        Assert.False(layout.IsCropped);
        // Кадр 640×480 центрируется в расширенном viewport: (853 − 640) / 2 ≈ 106.
        Assert.Equal(1.0, layout.DesignScale, 6);
        Assert.Equal(106.0, layout.DesignX, 6);
        Assert.Equal(0.0, layout.DesignY, 6);
    }

    [Fact]
    public void Expand_16By9Window_FillsWindowWithoutBars()
    {
        DisplayLayoutResult layout = DisplayLayout.ComputeDefault(1920, 1080, DisplayStretchAspect.Expand, integerScale: false);

        Assert.Equal(0.0, layout.Content.X, 6);
        Assert.Equal(0.0, layout.Content.Y, 6);
        Assert.Equal(1920.0, layout.Content.Width, 6);
        Assert.Equal(1080.0, layout.Content.Height, 6);
        Assert.False(layout.HasBars);
        Assert.False(layout.IsCropped);
        Assert.Equal(853.0, layout.ViewportWidth, 6);
        Assert.Equal(480.0, layout.ViewportHeight, 6);
        Assert.Equal(1.0, layout.DesignScale, 6);
        Assert.Equal(106.0, layout.DesignX, 6);
        Assert.Equal(0.0, layout.DesignY, 6);
    }

    [Fact]
    public void Expand_21By9Window_FillsWindowWithoutBars()
    {
        DisplayLayoutResult layout = DisplayLayout.ComputeDefault(3440, 1440, DisplayStretchAspect.Expand, integerScale: false);

        Assert.False(layout.HasBars);
        Assert.False(layout.IsCropped);
        Assert.Equal(1146.0, layout.ViewportWidth, 6);
        Assert.Equal(480.0, layout.ViewportHeight, 6);
        Assert.Equal(1.0, layout.DesignScale, 6);
        Assert.Equal(253.0, layout.DesignX, 6);
    }

    [Fact]
    public void Expand_4By3Window_KeepsBaseViewport()
    {
        DisplayLayoutResult layout = DisplayLayout.ComputeDefault(1280, 960, DisplayStretchAspect.Expand, integerScale: false);

        Assert.Equal(640.0, layout.ViewportWidth, 6);
        Assert.Equal(480.0, layout.ViewportHeight, 6);
        Assert.Equal(0.0, layout.DesignX, 6);
        Assert.Equal(0.0, layout.DesignY, 6);
        Assert.False(layout.HasBars);
    }

    [Fact]
    public void Ignore_StretchesAxesIndependently()
    {
        DisplayLayoutResult layout = DisplayLayout.ComputeDefault(1000, 500, DisplayStretchAspect.Ignore, integerScale: true);

        // Ignore + целочисленный режим: Godot сначала растягивает кадр, потом округляет до целого множителя,
        // поэтому остаются поля — это ожидаемое (и документированное) поведение «1:1 пиксели».
        Assert.Equal(1.0, layout.ScaleX, 6);
        Assert.Equal(1.0, layout.ScaleY, 6);
        Assert.Equal(640.0, layout.Content.Width, 6);
        Assert.Equal(480.0, layout.Content.Height, 6);

        DisplayLayoutResult fractional = DisplayLayout.ComputeDefault(1000, 500, DisplayStretchAspect.Ignore, integerScale: false);
        Assert.Equal(1.5625, fractional.ScaleX, 6);
        Assert.Equal(500.0 / 480.0, fractional.ScaleY, 6);
        Assert.False(fractional.IsUniformScale);
        Assert.Equal(0.0, fractional.PillarboxWidth, 6);
        Assert.Equal(0.0, fractional.LetterboxHeight, 6);
        Assert.Equal(640.0, fractional.ViewportWidth, 6);
        Assert.Equal(480.0, fractional.ViewportHeight, 6);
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
    public void MouseMapping_ExpandCentersDesignFrame()
    {
        DisplayLayoutResult layout = DisplayLayout.ComputeDefault(1920, 1080, DisplayStretchAspect.Expand, integerScale: false);

        // Вся поверхность окна — содержимое, полей нет.
        foreach ((double x, double y) in new[] { (0.0, 0.0), (1919.0, 1079.0), (960.0, 540.0) })
        {
            Assert.True(DisplayLayout.ContainsWindowPoint(layout, x, y));
        }

        // Центр окна — центр кадра 640×480.
        DisplayPoint center = DisplayLayout.WindowToViewport(layout, 960, 540);
        Assert.Equal(320.5, center.X, 6);
        Assert.Equal(240.0, center.Y, 6);

        // Левый край расширенного viewport — левее кадра (там видно больше мира, но не UI).
        DisplayPoint left = DisplayLayout.WindowToViewport(layout, 0, 540);
        Assert.Equal(-106.0, left.X, 6);

        DisplayPoint back = DisplayLayout.ViewportToWindow(layout, 320.5, 240);
        Assert.Equal(960.0, back.X, 3);
        Assert.Equal(540.0, back.Y, 3);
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
    public void MouseMapping_RoundTripsInExpandedViewport()
    {
        DisplayLayoutResult layout = DisplayLayout.ComputeDefault(2560, 1080, DisplayStretchAspect.Expand, integerScale: false);

        foreach ((double x, double y) in new[] { (0.0, 0.0), (320.0, 240.0), (639.0, 479.0) })
        {
            DisplayPoint window = DisplayLayout.ViewportToWindow(layout, x, y);
            DisplayPoint viewport = DisplayLayout.WindowToViewport(layout, window.X, window.Y);
            Assert.Equal(x, viewport.X, 5);
            Assert.Equal(y, viewport.Y, 5);
        }
    }

    [Fact]
    public void ContentScaleFactor_ShrinksLogicalViewport_AndKeepsDesignInside()
    {
        DisplayLayoutResult layout = DisplayLayout.ComputeDefault(
            1280,
            960,
            DisplayStretchAspect.Keep,
            integerScale: false,
            contentScaleFactor: 1.5);

        Assert.Equal(640.0 / 1.5, layout.ViewportWidth, 6);
        Assert.Equal(480.0 / 1.5, layout.ViewportHeight, 6);
        // px окна на px кадра: кадр рисуется в 0.667 логического масштаба, а логика растянута в 3 раза.
        Assert.Equal(2.0, layout.ScaleX, 6);

        // Кадр 640×480 не влезает в уменьшенный логический viewport — ужимается и центрируется.
        Assert.Equal(1.0 / 1.5, layout.DesignScale, 6);
        Assert.Equal(0.0, layout.DesignX, 6);
        Assert.Equal(0.0, layout.DesignY, 6);
        Assert.Equal(640.0, layout.SafeDesignRect.Width, 6);
        Assert.Equal(480.0, layout.SafeDesignRect.Height, 6);
    }

    [Fact]
    public void ContentScaleFactor_IsFlooredInIntegerMode()
    {
        DisplayLayoutResult layout = DisplayLayout.ComputeDefault(
            1920,
            1080,
            DisplayStretchAspect.Keep,
            integerScale: true,
            contentScaleFactor: 1.5);

        // Godot округляет content_scale_factor вниз до целого: 1.5 → 1.
        Assert.Equal(640.0, layout.ViewportWidth, 6);
        Assert.Equal(480.0, layout.ViewportHeight, 6);
        Assert.Equal(2.0, layout.ScaleX, 6);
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
    public void StretchMode_FillsWindowWithoutBars_OnWidescreen()
    {
        var display = new DisplaySettings { StretchAxis = DisplayStretchAxis.Auto };
        display.SetScaleMode(DisplayScaleMode.Stretch);

        DisplayLayoutResult layout = DisplayLayout.ComputeForSettings(display, 1920, 1080);

        Assert.Equal(3.0, layout.ScaleX, 6);
        Assert.Equal(2.25, layout.ScaleY, 6);
        Assert.Equal(0.0, layout.Content.X, 6);
        Assert.Equal(0.0, layout.Content.Y, 6);
        Assert.Equal(1920.0, layout.Content.Width, 6);
        Assert.Equal(1080.0, layout.Content.Height, 6);
        Assert.False(layout.HasBars);
        Assert.False(layout.IsCropped);
        Assert.Equal(640.0, layout.ViewportWidth, 6);
        Assert.Equal(480.0, layout.ViewportHeight, 6);
        Assert.True(display.StretchesWithoutAspect);
    }

    [Fact]
    public void StretchMode_FillsWindowWithoutBars_OnUltrawideAndStandard()
    {
        var display = new DisplaySettings { StretchAxis = DisplayStretchAxis.Auto };
        display.SetScaleMode(DisplayScaleMode.Stretch);

        foreach ((int w, int h) in new[] { (2560, 1080), (3440, 1440), (1280, 1024), (1024, 768) })
        {
            DisplayLayoutResult layout = DisplayLayout.ComputeForSettings(display, w, h);

            Assert.False(layout.HasBars, $"{w}×{h}: остались поля");
            Assert.False(layout.IsCropped, $"{w}×{h}: кадр обрезан");
            Assert.Equal(0.0, layout.Content.X, 6);
            Assert.Equal(0.0, layout.Content.Y, 6);
            Assert.Equal((double)w, layout.Content.Width, 6);
            Assert.Equal((double)h, layout.Content.Height, 6);
            Assert.Equal(640.0, layout.ViewportWidth, 6);
            Assert.Equal(480.0, layout.ViewportHeight, 6);
        }
    }

    [Fact]
    public void StretchMode_ByHeight_KeepsFrameProportions()
    {
        var display = new DisplaySettings { StretchAxis = DisplayStretchAxis.Height };
        display.SetScaleMode(DisplayScaleMode.Stretch);

        DisplayLayoutResult layout = DisplayLayout.ComputeForSettings(display, 1920, 1080);

        // KeepHeight на широком окне заполняет его и расширяет логический viewport по ширине.
        Assert.False(layout.HasBars);
        Assert.Equal(853.0, layout.ViewportWidth, 6);
        Assert.Equal(480.0, layout.ViewportHeight, 6);
        Assert.Equal(1.0, layout.DesignScale, 6);
        Assert.Equal(106.0, layout.DesignX, 6);
        Assert.False(display.StretchesWithoutAspect);
    }

    [Fact]
    public void StretchMode_ByWidth_KeepsFrameProportions()
    {
        var display = new DisplaySettings { StretchAxis = DisplayStretchAxis.Width };
        display.SetScaleMode(DisplayScaleMode.Stretch);

        DisplayLayoutResult layout = DisplayLayout.ComputeForSettings(display, 1920, 1080);

        Assert.True(layout.HasBars);
        Assert.Equal(640.0, layout.ViewportWidth, 6);
        Assert.Equal(480.0, layout.ViewportHeight, 6);
    }

    [Fact]
    public void StretchMode_Free_StretchesBothAxes()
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

        // Expand + целый масштаб: логический viewport 640×640, окно 640×640 по центру с полями.
        Assert.Equal(1.0, layout.ScaleX, 6);
        Assert.Equal(640.0, layout.ViewportWidth, 6);
        Assert.Equal(640.0, layout.ViewportHeight, 6);
        Assert.Equal(180.0, layout.Content.X, 6);
        Assert.Equal(180.0, layout.Content.Y, 6);
        Assert.Equal(640.0, layout.Content.Width, 6);
        Assert.True(layout.HasBars);
    }

    [Fact]
    public void DisabledStretch_KeepsOneToOneFrameCentered()
    {
        var display = new DisplaySettings { StretchMode = DisplayStretchMode.Disabled, ScaleMode = DisplayScaleMode.Custom };

        DisplayLayoutResult layout = DisplayLayout.ComputeForSettings(display, 1920, 1080);

        // 1:1: логический viewport = окно, кадр 640×480 не растянут и стоит по центру.
        Assert.Equal(1920.0, layout.ViewportWidth, 6);
        Assert.Equal(1080.0, layout.ViewportHeight, 6);
        Assert.Equal(0.0, layout.Content.X, 6);
        Assert.Equal(1920.0, layout.Content.Width, 6);
        Assert.Equal(1.0, layout.ScaleX, 6);
        Assert.Equal(1.0, layout.DesignScale, 6);
        Assert.Equal(640.0, layout.DesignX, 6);
        Assert.Equal(300.0, layout.DesignY, 6);
        Assert.False(layout.HasBars);
    }

    [Fact]
    public void ComputeForSettings_Null_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => DisplayLayout.ComputeForSettings(null!, 640, 480));
    }
}