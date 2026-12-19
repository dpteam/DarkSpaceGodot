using System;
using System.Collections.Generic;
using DarkSpace.Core.UI;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты чистой геометрии рамы кокпита: пилоны и приборная панель прижаты к фактическому кадру
/// (4:3, 16:9, 21:9, 5:4), точки не выходят за кадр, а рамка остаётся согласованной с зонами HUD.
/// </summary>
public sealed class CockpitFrameLayoutTests
{
    public static IEnumerable<object[]> FrameSizes()
    {
        yield return new object[] { 640f, 480f };  // кадр 4:3 — базовый HUD
        yield return new object[] { 853f, 480f };  // 16:9 (Expand/KeepHeight)
        yield return new object[] { 1137f, 480f }; // 21:9
        yield return new object[] { 640f, 512f };  // 5:4 (выше кадра)
        yield return new object[] { 568f, 320f };  // UI scale 150% на 16:9
    }

    [Theory]
    [MemberData(nameof(FrameSizes))]
    public void PilotsTouchFrameEdges_AndStayInside(float width, float height)
    {
        CockpitFrameShape shape = CockpitFrameLayout.Compute(width, height);

        Assert.Equal(5, shape.LeftPillar.Count);
        Assert.Equal(5, shape.RightPillar.Count);

        // Пилоны начинаются у краёв кадра: рама «обнимает» фактическое окно, а не висит в центре.
        Assert.Equal(new CockpitPoint(0f, 0f), shape.LeftPillar[0]);
        Assert.Equal(new CockpitPoint(width, 0f), shape.RightPillar[0]);
        Assert.Equal(0f, shape.LeftPillar[4].X);
        Assert.Equal(width, shape.RightPillar[4].X);

        foreach (CockpitPoint point in shape.LeftPillar)
        {
            AssertPointInside(point, width, height);
        }

        foreach (CockpitPoint point in shape.RightPillar)
        {
            AssertPointInside(point, width, height);
        }
    }

    [Theory]
    [MemberData(nameof(FrameSizes))]
    public void DashboardAndVisor_AreAnchoredToTheBottom(float width, float height)
    {
        CockpitFrameShape shape = CockpitFrameLayout.Compute(width, height);

        float expectedTop = MathF.Max(height * 0.5f, height - CockpitFrameLayout.DashboardHeight);
        Assert.Equal(expectedTop, shape.DashboardTop, 4);
        Assert.Equal(MathF.Min(20f, height * 0.06f), shape.TopBarHeight, 4);
        Assert.Equal(MathF.Min(14f, height * 0.04f), shape.VisorHeight, 4);
        Assert.Equal(shape.DashboardTop - shape.VisorHeight, shape.VisorTop, 4);
        Assert.True(shape.VisorTop >= 0f);
        Assert.True(shape.DashboardTop <= height);
    }

    [Theory]
    [MemberData(nameof(FrameSizes))]
    public void SidePillars_AreMirrored_AndDoNotCrossTheCentre(float width, float height)
    {
        CockpitFrameShape shape = CockpitFrameLayout.Compute(width, height);
        float centre = width * 0.5f;

        for (int i = 0; i < shape.LeftPillar.Count; i++)
        {
            CockpitPoint left = shape.LeftPillar[i];
            CockpitPoint right = shape.RightPillar[i];
            Assert.Equal(width - left.X, right.X, 4);
            Assert.Equal(left.Y, right.Y, 4);
        }

        // Пилоны не заходят за середину кадра даже при узком окне.
        Assert.True(shape.LeftPillar[2].X <= centre + 0.01f);
        Assert.True(shape.RightPillar[2].X >= centre - 0.01f);
    }

    [Fact]
    public void DegenerateFrame_ReturnsEmptyGeometry()
    {
        CockpitFrameShape shape = CockpitFrameLayout.Compute(0f, 0f);

        Assert.Empty(shape.LeftPillar);
        Assert.Empty(shape.RightPillar);
        Assert.Equal(0f, shape.DashboardTop);
        Assert.Equal(0f, shape.Width);
        Assert.Equal(0f, shape.Height);
    }

    [Fact]
    public void FrameGeometry_IsDeterministic()
    {
        CockpitFrameShape first = CockpitFrameLayout.Compute(853f, 480f);
        CockpitFrameShape second = CockpitFrameLayout.Compute(853f, 480f);

        Assert.Equal(first.LeftPillar.ToArray(), second.LeftPillar.ToArray());
        Assert.Equal(first.RightPillar.ToArray(), second.RightPillar.ToArray());
        Assert.Equal(first.DashboardTop, second.DashboardTop);
    }

    private static void AssertPointInside(CockpitPoint point, float width, float height)
    {
        Assert.True(float.IsFinite(point.X) && float.IsFinite(point.Y), $"NaN в раме: {point}");
        Assert.True(point.X >= -0.01f && point.X <= width + 0.01f, $"точка вне кадра по X: {point}");
        Assert.True(point.Y >= -0.01f && point.Y <= height + 0.01f, $"точка вне кадра по Y: {point}");
    }
}