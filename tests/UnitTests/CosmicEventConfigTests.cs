using System;
using DarkSpace.Core.CosmicEvents;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Настройки и окна планировщика космических событий: сетка бакетов, выравнивание, границы
/// и отказ при некорректных значениях.
/// </summary>
public sealed class CosmicEventConfigTests
{
    [Fact]
    public void DefaultConfig_IsValid()
    {
        CosmicEventPlanConfig.Default.Validate();
        Assert.Equal(CosmicEventPlanConfig.DefaultBucketSeconds, CosmicEventPlanConfig.Default.BucketSeconds);
        Assert.Equal(CosmicEventPlanConfig.DefaultWindowSeconds, CosmicEventPlanConfig.Default.WindowSeconds);
        Assert.InRange(CosmicEventPlanConfig.Default.GlobalChancePermille, 0, 1000);
        Assert.InRange(CosmicEventPlanConfig.Default.LocalChancePermille, 0, 1000);
        Assert.True(CosmicEventPlanConfig.Default.MaxEventsPerPlan >= 1);
        Assert.True(CosmicEventPlanConfig.Default.InstrumentRangeLy >= CosmicEventPlanConfig.Default.SkyRangeLy);
    }

    [Fact]
    public void Config_BucketIndexAndStartAreConsistent()
    {
        CosmicEventPlanConfig config = CosmicEventPlanConfig.Default;
        Assert.Equal(0L, config.BucketIndexAt(0L));
        Assert.Equal(0L, config.BucketIndexAt(config.BucketSeconds - 1L));
        Assert.Equal(1L, config.BucketIndexAt(config.BucketSeconds));
        Assert.Equal(config.BucketSeconds * 3L, config.BucketStart(3L));
    }

    [Fact]
    public void Config_RejectsInvalidValues()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => (CosmicEventPlanConfig.Default with { BucketSeconds = 1L }).Validate());
        Assert.Throws<ArgumentOutOfRangeException>(() => (CosmicEventPlanConfig.Default with { BucketSeconds = 100_000L }).Validate());
        Assert.Throws<ArgumentOutOfRangeException>(() => (CosmicEventPlanConfig.Default with { WindowSeconds = 1L }).Validate());
        Assert.Throws<ArgumentOutOfRangeException>(() => (CosmicEventPlanConfig.Default with { GlobalChancePermille = -1 }).Validate());
        Assert.Throws<ArgumentOutOfRangeException>(() => (CosmicEventPlanConfig.Default with { LocalChancePermille = 1001 }).Validate());
        Assert.Throws<ArgumentOutOfRangeException>(() => (CosmicEventPlanConfig.Default with { MaxEventsPerPlan = 0 }).Validate());
        Assert.Throws<ArgumentOutOfRangeException>(() => (CosmicEventPlanConfig.Default with { SkyRangeLy = -1.0 }).Validate());
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            (CosmicEventPlanConfig.Default with { SkyRangeLy = 10.0, InstrumentRangeLy = 5.0 }).Validate());
    }

    [Fact]
    public void Config_RejectsNegativeTime()
    {
        CosmicEventPlanConfig config = CosmicEventPlanConfig.Default;
        Assert.Throws<ArgumentOutOfRangeException>(() => config.BucketIndexAt(-1L));
        Assert.Throws<ArgumentOutOfRangeException>(() => config.BucketStart(-1L));
    }

    [Fact]
    public void Window_AlignedContainsMoment()
    {
        CosmicEventWindow window = CosmicEventWindow.Aligned(12_345L, 3_600L);
        Assert.Equal(10_800L, window.StartSecond);
        Assert.Equal(14_400L, window.EndSecond);
        Assert.Equal(3_600L, window.DurationSeconds);
        Assert.True(window.Contains(12_345L));
        Assert.False(window.Contains(14_400L));
        Assert.False(window.Contains(10_799L));
    }

    [Fact]
    public void Window_RejectsInvalidBounds()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new CosmicEventWindow(-1L, 10L));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CosmicEventWindow(10L, 10L));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CosmicEventWindow(10L, 5L));
        Assert.Throws<ArgumentOutOfRangeException>(() => CosmicEventWindow.Aligned(-1L, 10L));
        Assert.Throws<ArgumentOutOfRangeException>(() => CosmicEventWindow.Aligned(0L, 0L));
    }

    [Fact]
    public void Region_RequiresGalaxyAndValidRadius()
    {
        Assert.Throws<ArgumentNullException>(() => new CosmicEventRegion(null!));
        Assert.Throws<ArgumentException>(() => new CosmicEventRegion(CosmicEventAddress.Universe()));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CosmicEventRegion(CosmicEventTestKit.DefaultAddress, -1.0));
        CosmicEventRegion region = CosmicEventRegion.Galaxy(0, 0, 1);
        Assert.Equal(1, region.Center.GalaxyIndex);
        Assert.True(region.RadiusLy > 0.0);
    }
}
