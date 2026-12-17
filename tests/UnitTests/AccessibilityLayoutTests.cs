using System;
using DarkSpace.Core.Accessibility;
using Xunit;

namespace DarkSpace.Tests.Unit;

public sealed class AccessibilityLayoutTests
{
    [Fact]
    public void Compute_AtPs1DesignResolution_ProducesExpectedMetrics()
    {
        AccessibilityLayoutMetrics metrics = AccessibilityLayout.Compute(640f, 480f, 1.0f);

        Assert.Equal(640f, metrics.ViewportWidth);
        Assert.Equal(480f, metrics.ViewportHeight);
        Assert.Equal(1.0f, metrics.TextScale);
        Assert.False(metrics.ScaleClamped);
        Assert.Equal(17, metrics.HeadingFontSize);
        Assert.Equal(12, metrics.BodyFontSize);
        Assert.Equal(9, metrics.SmallFontSize);
        Assert.Equal(12, metrics.SubtitleFontSize);
        Assert.Equal(18f, metrics.LineHeight);
        Assert.Equal(26f, metrics.RowHeight);
        Assert.Equal(11, metrics.MaxVisibleRows);
        Assert.Equal(2, metrics.MaxSubtitleLines);

        Assert.Equal(new UiRect(16f, 16f, 608f, 46f), metrics.HeaderBounds);
        Assert.Equal(new UiRect(16f, 70f, 608f, 361f), metrics.ContentBounds);
        Assert.Equal(new UiRect(16f, 439f, 608f, 25f), metrics.FooterBounds);
        Assert.Equal(new UiRect(16f, 70f, 608f, 303f), metrics.ListBounds);
        Assert.Equal(new UiRect(32f, 381f, 576f, 50f), metrics.SubtitleBounds);
    }

    [Fact]
    public void Compute_TextScaleChangesFontsAndVisibleRowsMonotonically()
    {
        AccessibilityLayoutMetrics small = AccessibilityLayout.Compute(640f, 480f, AccessibilityProfile.MinTextScale);
        AccessibilityLayoutMetrics normal = AccessibilityLayout.Compute(640f, 480f, 1.0f);
        AccessibilityLayoutMetrics large = AccessibilityLayout.Compute(640f, 480f, AccessibilityProfile.MaxTextScale);

        Assert.Equal(14, small.HeadingFontSize);
        Assert.Equal(10, small.BodyFontSize);
        Assert.Equal(8, small.SmallFontSize);
        Assert.Equal(10, small.SubtitleFontSize);
        Assert.Equal(15f, small.LineHeight);
        Assert.Equal(23f, small.RowHeight);

        Assert.Equal(26, large.HeadingFontSize);
        Assert.Equal(18, large.BodyFontSize);
        Assert.Equal(14, large.SmallFontSize);
        Assert.Equal(18, large.SubtitleFontSize);
        Assert.Equal(27f, large.LineHeight);
        Assert.Equal(35f, large.RowHeight);

        Assert.True(small.HeadingFontSize < normal.HeadingFontSize);
        Assert.True(normal.HeadingFontSize < large.HeadingFontSize);
        Assert.True(small.BodyFontSize < normal.BodyFontSize);
        Assert.True(normal.BodyFontSize < large.BodyFontSize);

        Assert.Equal(13, small.MaxVisibleRows);
        Assert.Equal(11, normal.MaxVisibleRows);
        Assert.Equal(7, large.MaxVisibleRows);
        Assert.True(small.MaxVisibleRows > normal.MaxVisibleRows);
        Assert.True(normal.MaxVisibleRows > large.MaxVisibleRows);
        Assert.True(small.ListBounds.Height > normal.ListBounds.Height);
        Assert.True(normal.ListBounds.Height > large.ListBounds.Height);
    }

    [Fact]
    public void Compute_SubtitleSizeChangesOnlySubtitleFontAndKeepsLayoutValid()
    {
        AccessibilityLayoutMetrics small = AccessibilityLayout.Compute(640f, 480f, 1.0f, SubtitleSize.Small);
        AccessibilityLayoutMetrics medium = AccessibilityLayout.Compute(640f, 480f, 1.0f, SubtitleSize.Medium);
        AccessibilityLayoutMetrics large = AccessibilityLayout.Compute(640f, 480f, 1.0f, SubtitleSize.Large);
        AccessibilityLayoutMetrics unknown = AccessibilityLayout.Compute(640f, 480f, 1.0f, (SubtitleSize)99);

        Assert.Equal(10, small.SubtitleFontSize);
        Assert.Equal(12, medium.SubtitleFontSize);
        Assert.Equal(15, large.SubtitleFontSize);
        Assert.True(small.SubtitleFontSize < medium.SubtitleFontSize);
        Assert.True(medium.SubtitleFontSize < large.SubtitleFontSize);

        Assert.Equal(12, small.BodyFontSize);
        Assert.Equal(12, large.BodyFontSize);
        Assert.Equal(medium, unknown);
        Assert.True(large.SubtitleBounds.Height > medium.SubtitleBounds.Height);
        Assert.True(medium.SubtitleBounds.Height > small.SubtitleBounds.Height);
        Assert.False(large.ScaleClamped);
    }

    [Fact]
    public void Compute_AllScalesAtDesignResolution_AreContainedAndNonOverlapping()
    {
        for (int step = 0; step <= 65; step++)
        {
            float scale = AccessibilityProfile.MinTextScale + (step * 0.01f);
            foreach (SubtitleSize size in AccessibilityCatalog.SubtitleSizes)
            {
                AccessibilityLayoutMetrics m = AccessibilityLayout.Compute(640f, 480f, scale, size);
                Assert.False(m.ScaleClamped, $"scale {scale} must be in range");
                AssertContainedAndOrdered(m, 640f, 480f);
                Assert.True(m.MaxVisibleRows >= 4, $"scale {scale}: rows {m.MaxVisibleRows}");
                Assert.Equal(2, m.MaxSubtitleLines);
                Assert.True(m.HeadingFontSize >= AccessibilityLayout.MinFontSize);
                Assert.True(m.BodyFontSize >= AccessibilityLayout.MinFontSize);
                Assert.True(m.SmallFontSize >= AccessibilityLayout.MinFontSize);
                Assert.True(m.SubtitleFontSize >= AccessibilityLayout.MinFontSize);
            }
        }
    }

    [Fact]
    public void Compute_MinimumViewport_StillFitsHeaderListSubtitleAndFooter()
    {
        AccessibilityLayoutMetrics normal = AccessibilityLayout.Compute(320f, 240f, 1.0f);
        Assert.Equal(320f, normal.ViewportWidth);
        Assert.Equal(240f, normal.ViewportHeight);
        AssertContainedAndOrdered(normal, 320f, 240f);
        Assert.True(normal.MaxVisibleRows >= 1);

        AccessibilityLayoutMetrics worst = AccessibilityLayout.Compute(320f, 240f, 1.5f, SubtitleSize.Large);
        Assert.Equal(23, worst.SubtitleFontSize);
        Assert.Equal(1, worst.MaxSubtitleLines);
        AssertContainedAndOrdered(worst, 320f, 240f);
        Assert.True(worst.MaxVisibleRows >= 1);
        Assert.False(worst.ScaleClamped);
    }

    [Fact]
    public void Compute_SanitizesViewportAndClampsScale()
    {
        AccessibilityLayoutMetrics zero = AccessibilityLayout.Compute(0f, 0f, 1f);
        Assert.Equal(640f, zero.ViewportWidth);
        Assert.Equal(480f, zero.ViewportHeight);

        AccessibilityLayoutMetrics nonFinite = AccessibilityLayout.Compute(float.NaN, float.NegativeInfinity, 1f);
        Assert.Equal(640f, nonFinite.ViewportWidth);
        Assert.Equal(480f, nonFinite.ViewportHeight);

        AccessibilityLayoutMetrics tiny = AccessibilityLayout.Compute(100f, 50f, 1f);
        Assert.Equal(AccessibilityLayout.MinViewportWidth, tiny.ViewportWidth);
        Assert.Equal(AccessibilityLayout.MinViewportHeight, tiny.ViewportHeight);
        AssertContainedAndOrdered(tiny, 320f, 240f);

        AccessibilityLayoutMetrics capped = AccessibilityLayout.Compute(640f, 480f, 5f);
        AccessibilityLayoutMetrics max = AccessibilityLayout.Compute(640f, 480f, AccessibilityProfile.MaxTextScale);
        Assert.True(capped.ScaleClamped);
        Assert.Equal(max.TextScale, capped.TextScale);
        Assert.Equal(max.HeadingFontSize, capped.HeadingFontSize);
        Assert.Equal(max.ListBounds, capped.ListBounds);
        Assert.Equal(max.MaxVisibleRows, capped.MaxVisibleRows);
        Assert.False(max.ScaleClamped);

        AccessibilityLayoutMetrics floor = AccessibilityLayout.Compute(640f, 480f, 0.1f);
        AccessibilityLayoutMetrics min = AccessibilityLayout.Compute(640f, 480f, AccessibilityProfile.MinTextScale);
        Assert.True(floor.ScaleClamped);
        Assert.Equal(min.TextScale, floor.TextScale);
        Assert.Equal(min.ListBounds, floor.ListBounds);

        AccessibilityLayoutMetrics nanScale = AccessibilityLayout.Compute(640f, 480f, float.NaN);
        AccessibilityLayoutMetrics nanSize = AccessibilityLayout.Compute(640f, 480f, float.PositiveInfinity);
        Assert.True(nanScale.ScaleClamped);
        Assert.True(nanSize.ScaleClamped);
        Assert.Equal(1.0f, nanScale.TextScale);
        Assert.Equal(1.0f, nanSize.TextScale);
        Assert.Equal(11, nanScale.MaxVisibleRows);
    }

    [Fact]
    public void Compute_WithProfile_UsesProfileValuesAndValidatesNull()
    {
        var profile = new AccessibilityProfile
        {
            TextScale = 1.25f,
            SubtitleSize = SubtitleSize.Large,
        };

        AccessibilityLayoutMetrics fromProfile = AccessibilityLayout.Compute(profile);
        AccessibilityLayoutMetrics direct = AccessibilityLayout.Compute(640f, 480f, 1.25f, SubtitleSize.Large);
        Assert.Equal(direct, fromProfile);

        AccessibilityLayoutMetrics customViewport = AccessibilityLayout.Compute(profile, 800f, 600f);
        Assert.Equal(800f, customViewport.ViewportWidth);
        Assert.Equal(600f, customViewport.ViewportHeight);
        AssertContainedAndOrdered(customViewport, 800f, 600f);

        Assert.Throws<ArgumentNullException>(() => AccessibilityLayout.Compute(null!));
    }

    [Fact]
    public void ScaleFont_ClampsScaleAndMinimumFontSize()
    {
        Assert.Equal(18, AccessibilityLayout.ScaleFont(12, 1.5f));
        Assert.Equal(10, AccessibilityLayout.ScaleFont(12, 0.85f));
        Assert.Equal(12, AccessibilityLayout.ScaleFont(12, 1.0f));
        Assert.Equal(AccessibilityLayout.ScaleFont(17, 1.5f), AccessibilityLayout.ScaleFont(17, 10f));
        Assert.Equal(AccessibilityLayout.ScaleFont(17, 1.0f), AccessibilityLayout.ScaleFont(17, float.NaN));
        Assert.Equal(AccessibilityLayout.MinFontSize, AccessibilityLayout.ScaleFont(1, 0.85f));
    }

    [Fact]
    public void Compute_IsDeterministicAcrossRepeatedCalls()
    {
        for (int i = 0; i < 20; i++)
        {
            float scale = 0.85f + (i * 0.03f);
            SubtitleSize size = AccessibilityCatalog.SubtitleSizes[i % AccessibilityCatalog.SubtitleSizes.Count];
            AccessibilityLayoutMetrics first = AccessibilityLayout.Compute(640f, 480f, scale, size);
            AccessibilityLayoutMetrics second = AccessibilityLayout.Compute(640f, 480f, scale, size);
            Assert.Equal(first, second);
        }
    }

    [Fact]
    public void UiRect_ContainsAndEdgesWork()
    {
        var rect = new UiRect(10f, 20f, 100f, 50f);
        Assert.Equal(110f, rect.Right);
        Assert.Equal(70f, rect.Bottom);
        Assert.False(rect.IsEmpty);
        Assert.True(rect.Contains(10f, 20f));
        Assert.True(rect.Contains(110f, 70f));
        Assert.False(rect.Contains(9.9f, 20f));
        Assert.True(rect.Contains(new UiRect(20f, 30f, 10f, 10f)));
        Assert.False(rect.Contains(new UiRect(20f, 30f, 200f, 10f)));
        Assert.True(new UiRect(0f, 0f, 0f, 10f).IsEmpty);
    }

    private static void AssertContainedAndOrdered(AccessibilityLayoutMetrics m, float width, float height)
    {
        var viewport = new UiRect(0f, 0f, width, height);
        Assert.True(m.HeaderBounds.Width >= 0f && m.HeaderBounds.Height >= 0f);
        Assert.True(m.ContentBounds.Width >= 0f && m.ContentBounds.Height >= 0f);
        Assert.True(m.ListBounds.Width >= 0f && m.ListBounds.Height >= 0f);
        Assert.True(m.SubtitleBounds.Width >= 0f && m.SubtitleBounds.Height >= 0f);
        Assert.True(m.FooterBounds.Width >= 0f && m.FooterBounds.Height >= 0f);

        Assert.True(viewport.Contains(m.HeaderBounds), $"header outside at {m.ViewportWidth}x{m.ViewportHeight}");
        Assert.True(viewport.Contains(m.ContentBounds), $"content outside at {m.ViewportWidth}x{m.ViewportHeight}");
        Assert.True(viewport.Contains(m.ListBounds), $"list outside at {m.ViewportWidth}x{m.ViewportHeight}");
        Assert.True(viewport.Contains(m.SubtitleBounds), $"subtitle outside at {m.ViewportWidth}x{m.ViewportHeight}");
        Assert.True(viewport.Contains(m.FooterBounds), $"footer outside at {m.ViewportWidth}x{m.ViewportHeight}");

        Assert.True(m.HeaderBounds.Bottom <= m.ContentBounds.Y + 0.001f);
        Assert.True(m.ContentBounds.Bottom <= m.FooterBounds.Y + 0.001f);
        Assert.True(m.ContentBounds.Contains(m.ListBounds));
        Assert.True(m.ContentBounds.Contains(m.SubtitleBounds));
        Assert.True(m.ListBounds.Bottom <= m.SubtitleBounds.Y + 0.001f);
        Assert.True(m.SubtitleBounds.Bottom <= m.ContentBounds.Bottom + 0.001f);

        Assert.True(m.LineHeight > 0f);
        Assert.True(m.RowHeight > m.LineHeight);
        Assert.True(m.MaxVisibleRows >= 0);
        int expectedRows = (int)MathF.Floor(m.ListBounds.Height / m.RowHeight);
        Assert.Equal(expectedRows, m.MaxVisibleRows);
    }
}
