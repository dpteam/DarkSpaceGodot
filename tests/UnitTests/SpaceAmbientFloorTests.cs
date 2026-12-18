using System;
using DarkSpace.Core.Lighting;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Ambient-пол космического полёта (<see cref="SpaceAmbientFloor"/>): deep-space ambient
/// поднимается до читаемой яркости с сохранением оттенка. Проверяются чистые функции без движка:
/// границы, идемпотентность, устойчивость к нулю/NaN и детерминизм.
/// </summary>
public sealed class SpaceAmbientFloorTests
{
    /// <summary>Допуск сравнения яркости: усиление и кламп каналов дают ошибку порядка 1e-15.</summary>
    private const double Tolerance = 1e-9;

    [Fact]
    public void DeepSpaceAmbient_IsRaisedToReadableLuminance()
    {
        LightingRgb source = LightingContext.DeepSpaceAmbient;
        Assert.True(
            source.Luminance < SpaceAmbientFloor.MinReadableLuminance,
            "Тест потерял смысл: deep-space ambient уже считается читаемым.");

        LightingRgb result = SpaceAmbientFloor.Apply(source);

        Assert.InRange(
            result.Luminance,
            SpaceAmbientFloor.MinReadableLuminance - Tolerance,
            1.0);
        Assert.True(result.IsFinite);
    }

    [Fact]
    public void Apply_KeepsHueOfTheAmbient()
    {
        LightingRgb source = LightingContext.DeepSpaceAmbient;
        LightingRgb result = SpaceAmbientFloor.Apply(source);

        // Холодный синеватый оттенок космоса не должен превращаться в нейтральный серый.
        Assert.True(result.B > result.R, "Холодный ambient обязан остаться холодным.");
        double sourceRatio = source.B / Math.Max(source.R, 1e-9);
        double resultRatio = result.B / Math.Max(result.R, 1e-9);
        Assert.InRange(resultRatio, sourceRatio * 0.9, sourceRatio * 1.1);
    }

    [Fact]
    public void Apply_IsIdempotent()
    {
        LightingRgb once = SpaceAmbientFloor.Apply(LightingContext.DeepSpaceAmbient);
        LightingRgb twice = SpaceAmbientFloor.Apply(once);

        Assert.Equal(once.R, twice.R, Tolerance);
        Assert.Equal(once.G, twice.G, Tolerance);
        Assert.Equal(once.B, twice.B, Tolerance);
    }

    [Fact]
    public void AlreadyBrightAmbient_IsNotDimmed()
    {
        var daylight = new LightingRgb(0.62, 0.66, 0.74);
        LightingRgb result = SpaceAmbientFloor.Apply(daylight);

        Assert.Equal(daylight.R, result.R, Tolerance);
        Assert.Equal(daylight.G, result.G, Tolerance);
        Assert.Equal(daylight.B, result.B, Tolerance);
    }

    [Theory]
    [InlineData(0.0, 0.0, 0.0)]
    [InlineData(-1.0, -1.0, -1.0)]
    [InlineData(double.NaN, double.NaN, double.NaN)]
    [InlineData(double.PositiveInfinity, 0.0, 0.0)]
    public void DegenerateAmbient_FallsBackToNeutralFloor(double r, double g, double b)
    {
        LightingRgb result = SpaceAmbientFloor.Apply(new LightingRgb(r, g, b));

        Assert.True(result.IsFinite);
        Assert.InRange(result.Luminance, SpaceAmbientFloor.MinReadableLuminance - Tolerance, 1.0);
        Assert.Equal(result.R, result.G, Tolerance);
        Assert.Equal(result.G, result.B, Tolerance);
    }

    [Fact]
    public void SaturatedAmbient_DoesNotOverflowThePalette()
    {
        // Багровая туманность: усиление ограничено MaxGain, каналы остаются в 0..1.
        var red = new LightingRgb(0.30, 0.01, 0.01);
        LightingRgb result = SpaceAmbientFloor.Apply(red);

        Assert.True(result.IsFinite);
        Assert.InRange(result.R, 0.0, 1.0);
        Assert.InRange(result.G, 0.0, 1.0);
        Assert.InRange(result.B, 0.0, 1.0);
        Assert.True(result.R > result.G, "Красный оттенок обязан сохраниться.");
    }

    [Fact]
    public void Apply_IsDeterministic()
    {
        LightingRgb first = SpaceAmbientFloor.Apply(LightingContext.DeepSpaceAmbient);
        LightingRgb second = SpaceAmbientFloor.Apply(LightingContext.DeepSpaceAmbient);

        Assert.Equal(first, second);
    }
}