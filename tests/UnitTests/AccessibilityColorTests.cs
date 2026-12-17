using System;
using System.Collections.Generic;
using DarkSpace.Core.Accessibility;
using Xunit;

namespace DarkSpace.Tests.Unit;

public sealed class AccessibilityColorTests
{
    [Fact]
    public void Apply_NoneAndUnknownMode_AreIdentityAfterClamp()
    {
        var color = RgbColor.FromBytes(37, 142, 219);
        Assert.Equal(color, ColorVisionPalette.Apply(color, ColorVisionMode.None));
        Assert.Equal(color, ColorVisionPalette.Apply(color, (ColorVisionMode)99));

        var wild = new RgbColor(1.4f, -0.3f, float.NaN);
        Assert.Equal(new RgbColor(1f, 0f, 0f), ColorVisionPalette.Apply(wild, ColorVisionMode.None));
    }

    [Fact]
    public void Apply_AllModes_KeepChannelsInUnitRange()
    {
        float[] steps = { 0f, 0.25f, 0.5f, 0.75f, 1f };
        foreach (ColorVisionMode mode in AccessibilityCatalog.ColorVisionModes)
        {
            foreach (float r in steps)
            {
                foreach (float g in steps)
                {
                    foreach (float b in steps)
                    {
                        RgbColor result = ColorVisionPalette.Apply(new RgbColor(r, g, b), mode);
                        Assert.InRange(result.R, 0f, 1f);
                        Assert.InRange(result.G, 0f, 1f);
                        Assert.InRange(result.B, 0f, 1f);
                    }
                }
            }
        }
    }

    [Fact]
    public void Apply_ColorblindModes_PreserveNeutralGraysAndExtremes()
    {
        ColorVisionMode[] colorblind =
        {
            ColorVisionMode.Protanopia,
            ColorVisionMode.Deuteranopia,
            ColorVisionMode.Tritanopia,
        };

        foreach (ColorVisionMode mode in colorblind)
        {
            foreach (float gray in new[] { 0f, 0.25f, 0.5f, 0.75f, 1f })
            {
                RgbColor result = ColorVisionPalette.Apply(new RgbColor(gray, gray, gray), mode);
                Assert.InRange(result.R, gray - 0.004f, gray + 0.004f);
                Assert.InRange(result.G, gray - 0.004f, gray + 0.004f);
                Assert.InRange(result.B, gray - 0.004f, gray + 0.004f);
            }

            Assert.Equal(RgbColor.Black, ColorVisionPalette.Apply(RgbColor.Black, mode));
            RgbColor white = ColorVisionPalette.Apply(RgbColor.White, mode);
            Assert.InRange(white.R, 0.99f, 1f);
            Assert.InRange(white.G, 0.99f, 1f);
            Assert.InRange(white.B, 0.99f, 1f);
        }
    }

    [Fact]
    public void Apply_ProtanopiaAndDeuteranopia_ReduceRedGreenSeparation()
    {
        RgbColor red = new(1f, 0f, 0f);
        RgbColor green = new(0f, 1f, 0f);
        float original = ChannelDistance(red, green);
        Assert.Equal(2f, original, 3);

        foreach (ColorVisionMode mode in new[] { ColorVisionMode.Protanopia, ColorVisionMode.Deuteranopia })
        {
            RgbColor simulatedRed = ColorVisionPalette.Apply(red, mode);
            RgbColor simulatedGreen = ColorVisionPalette.Apply(green, mode);
            float simulated = ChannelDistance(simulatedRed, simulatedGreen);
            Assert.True(simulated < original * 0.6f, $"{mode}: {simulated} vs {original}");
            Assert.True(MathF.Abs(simulatedRed.R - simulatedRed.G) < 0.2f, $"{mode} red: {simulatedRed}");
            Assert.True(MathF.Abs(simulatedGreen.R - simulatedGreen.G) < 0.2f, $"{mode} green: {simulatedGreen}");
        }
    }

    [Fact]
    public void Apply_Tritanopia_ReducesBlueYellowSeparation()
    {
        RgbColor blue = new(0f, 0f, 1f);
        RgbColor yellow = new(1f, 1f, 0f);
        float original = ChannelDistance(blue, yellow);
        RgbColor simulatedBlue = ColorVisionPalette.Apply(blue, ColorVisionMode.Tritanopia);
        RgbColor simulatedYellow = ColorVisionPalette.Apply(yellow, ColorVisionMode.Tritanopia);
        float simulated = ChannelDistance(simulatedBlue, simulatedYellow);
        Assert.True(simulated < original * 0.7f, $"{simulated} vs {original}");
        Assert.True(simulated > 0f);
    }

    [Fact]
    public void Apply_HighContrast_PushesTonesAwayFromMidGrayAndKeepsExtremes()
    {
        RgbColor mid = ColorVisionPalette.Apply(new RgbColor(0.5f, 0.5f, 0.5f), ColorVisionMode.HighContrast);
        Assert.Equal(new RgbColor(0.5f, 0.5f, 0.5f), mid);
        Assert.Equal(RgbColor.Black, ColorVisionPalette.Apply(RgbColor.Black, ColorVisionMode.HighContrast));
        Assert.Equal(RgbColor.White, ColorVisionPalette.Apply(RgbColor.White, ColorVisionMode.HighContrast));

        RgbColor dark = ColorVisionPalette.Apply(new RgbColor(0.3f, 0.3f, 0.3f), ColorVisionMode.HighContrast);
        RgbColor bright = ColorVisionPalette.Apply(new RgbColor(0.7f, 0.7f, 0.7f), ColorVisionMode.HighContrast);
        Assert.True(dark.R < 0.3f);
        Assert.True(bright.R > 0.7f);

        RgbColor colored = ColorVisionPalette.Apply(new RgbColor(0.8f, 0.5f, 0.2f), ColorVisionMode.HighContrast);
        Assert.Equal(0.98f, colored.R, 3);
        Assert.Equal(0.5f, colored.G, 3);
        Assert.Equal(0.02f, colored.B, 3);
    }

    [Fact]
    public void ApplyContrast_IsIdentityAtOneClampsFactorAndFallsBackForNonFinite()
    {
        var color = new RgbColor(0.2f, 0.6f, 0.9f);
        Assert.Equal(color, ColorVisionPalette.ApplyContrast(color, 1f));
        Assert.Equal(color, ColorVisionPalette.ApplyContrast(color, float.NaN));
        Assert.Equal(color, ColorVisionPalette.ApplyContrast(color, float.PositiveInfinity));

        RgbColor extreme = ColorVisionPalette.ApplyContrast(color, 100f);
        RgbColor capped = ColorVisionPalette.ApplyContrast(color, ColorVisionPalette.MaxContrastFactor);
        Assert.Equal(capped, extreme);

        RgbColor flat = ColorVisionPalette.ApplyContrast(color, -5f);
        Assert.Equal(new RgbColor(0.5f, 0.5f, 0.5f), flat);
    }

    [Fact]
    public void ApplyContrast_HighContrastModeMatchesFactorConstant()
    {
        var color = new RgbColor(0.25f, 0.55f, 0.85f);
        Assert.Equal(
            ColorVisionPalette.ApplyContrast(color, ColorVisionPalette.HighContrastFactor),
            ColorVisionPalette.Apply(color, ColorVisionMode.HighContrast));
    }

    [Fact]
    public void ContrastRatio_FollowsWcagBoundsAndSymmetry()
    {
        Assert.Equal(21f, RgbColor.ContrastRatio(RgbColor.Black, RgbColor.White), 2);
        Assert.Equal(21f, RgbColor.ContrastRatio(RgbColor.White, RgbColor.Black), 2);
        Assert.Equal(1f, RgbColor.ContrastRatio(RgbColor.White, RgbColor.White), 4);

        float midGrayOnWhite = RgbColor.ContrastRatio(new RgbColor(0.5f, 0.5f, 0.5f), RgbColor.White);
        Assert.InRange(midGrayOnWhite, 3.5f, 4.1f);
        Assert.Equal(1f, RgbColor.White.RelativeLuminance, 4);
        Assert.Equal(0f, RgbColor.Black.RelativeLuminance, 4);
    }

    [Fact]
    public void RgbColor_BytesClampAndRoundTrip()
    {
        RgbColor color = RgbColor.FromBytes(10, 128, 250);
        Assert.Equal((10, 128, 250), color.ToBytes());
        Assert.Equal((255, 0, 0), new RgbColor(1.5f, -0.2f, float.NaN).ToBytes());
        Assert.Equal(new RgbColor(1f, 0f, 0f), new RgbColor(1.5f, -0.2f, float.NaN).Clamped());
    }

    [Fact]
    public void RgbColor_LerpClampsFractionAndHandlesNaN()
    {
        Assert.Equal(RgbColor.Black, RgbColor.Lerp(RgbColor.Black, RgbColor.White, 0f));
        Assert.Equal(RgbColor.White, RgbColor.Lerp(RgbColor.Black, RgbColor.White, 1f));
        Assert.Equal(RgbColor.White, RgbColor.Lerp(RgbColor.Black, RgbColor.White, 5f));
        Assert.Equal(new RgbColor(0.5f, 0.5f, 0.5f), RgbColor.Lerp(RgbColor.Black, RgbColor.White, 0.5f));
        Assert.Equal(RgbColor.Black, RgbColor.Lerp(RgbColor.Black, RgbColor.White, float.NaN));
    }

    [Fact]
    public void PaletteTransform_IsDeterministicForSwatches()
    {
        IReadOnlyList<RgbColor> swatches = AccessibilityCatalog.PreviewSwatches;
        Assert.True(swatches.Count >= 6);
        foreach (ColorVisionMode mode in AccessibilityCatalog.ColorVisionModes)
        {
            foreach (RgbColor swatch in swatches)
            {
                RgbColor first = ColorVisionPalette.Apply(swatch, mode);
                RgbColor second = ColorVisionPalette.Apply(swatch, mode);
                Assert.Equal(first, second);
                Assert.InRange(first.R, 0f, 1f);
                Assert.InRange(first.G, 0f, 1f);
                Assert.InRange(first.B, 0f, 1f);
            }
        }
    }

    private static float ChannelDistance(RgbColor a, RgbColor b)
        => MathF.Abs(a.R - b.R) + MathF.Abs(a.G - b.G) + MathF.Abs(a.B - b.B);
}
