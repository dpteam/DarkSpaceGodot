using DarkSpace.Core.Input;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Регрессия Issue #3, комментарий 19: обзор мышью не должен зависеть от stretch/content scale
/// и не должен пропадать из-за округления логических пикселей.
/// </summary>
public class PointerLookTests
{
    [Fact]
    public void Resolve_PrefersScreenRelativeOverContentScaledRelative()
    {
        PointerDelta delta = PointerLook.Resolve(
            relativeX: 2f,
            relativeY: -3f,
            screenRelativeX: 10f,
            screenRelativeY: -15f);

        Assert.Equal(10f, delta.X);
        Assert.Equal(-15f, delta.Y);
    }

    [Fact]
    public void Resolve_FallsBackToRelativeWhenScreenRelativeIsMissing()
    {
        // Синтетические события и часть платформ не заполняют screen_relative.
        PointerDelta delta = PointerLook.Resolve(4f, -6f, 0f, 0f);

        Assert.Equal(4f, delta.X);
        Assert.Equal(-6f, delta.Y);
    }

    [Fact]
    public void Resolve_DropsNonFiniteAxesInsteadOfPoisoningAccumulator()
    {
        PointerDelta delta = PointerLook.Resolve(float.NaN, 5f, float.PositiveInfinity, 7f);

        Assert.Equal(0f, delta.X);
        Assert.Equal(0f, delta.Y);
    }

    [Fact]
    public void Resolve_ReturnsZeroForEmptyAndNoiseMotion()
    {
        Assert.Equal(default, PointerLook.Resolve(0f, 0f, 0f, 0f));
        Assert.Equal(default, PointerLook.Resolve(PointerLook.Epsilon * 0.5f, 0f, 0f, 0f));
    }

    [Fact]
    public void Resolve_PreservesSignsForYawAndPitch()
    {
        PointerDelta rightUp = PointerLook.Resolve(-1f, -1f, 8f, -8f);
        PointerDelta leftDown = PointerLook.Resolve(1f, 1f, -8f, 8f);

        Assert.Equal(8f, rightUp.X);
        Assert.Equal(-8f, rightUp.Y);
        Assert.Equal(-8f, leftDown.X);
        Assert.Equal(8f, leftDown.Y);
    }

    [Theory]
    [InlineData(10f)]
    [InlineData(5f)]
    [InlineData(10f / 3f)]
    public void Resolve_IsIndependentOfStretchScaleAtTheSamePhysicalMotion(float scaledRelative)
    {
        // Одно и то же физическое движение: relative = screen_relative / contentScale.
        // Обзор должен получить одинаковую дельту при любом растяжении окна.
        PointerDelta delta = PointerLook.Resolve(
            relativeX: scaledRelative,
            relativeY: 0f,
            screenRelativeX: 10f,
            screenRelativeY: 0f);

        Assert.Equal(10f, delta.X, 5);
        Assert.Equal(0f, delta.Y);
    }
}