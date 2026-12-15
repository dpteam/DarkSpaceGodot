using System;
using DarkSpace.Core.Simulation;
using Xunit;

namespace DarkSpace.Tests.Unit;

public class NetworkSnapshotTimelineTests
{
    private static SimulationSnapshot BaseSnapshot(ulong seed = 0x51A7UL)
        => new WorldSimulation(seed).CaptureSnapshot();

    private static SimulationSnapshot At(SimulationSnapshot baseSnapshot, long tick, double simTime)
        => baseSnapshot with { Tick = tick, SimTime = simTime };

    [Fact]
    public void EmptyTimeline_ReturnsNoSample()
    {
        var timeline = new NetworkSnapshotTimeline();
        Assert.False(timeline.TrySample(1.0, out _, out _, out _));
        Assert.Null(timeline.Latest);
        Assert.Equal(double.PositiveInfinity, timeline.SnapshotAgeSeconds(1.0));
    }

    [Fact]
    public void SampleBetweenSnapshots_InterpolatesByDelay()
    {
        var timeline = new NetworkSnapshotTimeline(capacity: 8, interpolationDelaySeconds: 0.12);
        SimulationSnapshot baseSnapshot = BaseSnapshot();
        SimulationSnapshot first = At(baseSnapshot, 0, 0.0);
        SimulationSnapshot second = At(baseSnapshot, 3, 0.05);
        SimulationSnapshot third = At(baseSnapshot, 6, 0.10);
        timeline.Add(first, 0.0);
        timeline.Add(second, 0.05);
        timeline.Add(third, 0.10);

        Assert.True(timeline.TrySample(0.20, out SimulationSnapshot previous, out SimulationSnapshot current, out double alpha));
        // render = 0.10 + 0.10 − 0.12 = 0.08 → между 0.05 и 0.10, alpha = 0.6.
        Assert.Equal(second.Tick, previous.Tick);
        Assert.Equal(third.Tick, current.Tick);
        Assert.Equal(0.6, alpha, 6);
    }

    [Fact]
    public void StaleAndDuplicateSnapshots_AreIgnored()
    {
        var timeline = new NetworkSnapshotTimeline();
        SimulationSnapshot baseSnapshot = BaseSnapshot();
        timeline.Add(At(baseSnapshot, 30, 0.5), 0.50);
        timeline.Add(At(baseSnapshot, 24, 0.4), 0.55);
        timeline.Add(At(baseSnapshot, 30, 0.5), 0.60);

        Assert.Equal(1, timeline.Count);
        Assert.Equal(30, timeline.Latest!.Tick);
    }

    [Fact]
    public void NewRunIndex_ResetsBuffer()
    {
        var timeline = new NetworkSnapshotTimeline();
        SimulationSnapshot baseSnapshot = BaseSnapshot();
        SimulationSnapshot runZero = At(baseSnapshot, 90, 1.5);
        SimulationSnapshot runOne = runZero with
        {
            Tick = 0,
            SimTime = 0.0,
            Run = runZero.Run with { RunIndex = 1 },
        };
        timeline.Add(runZero, 1.5);
        timeline.Add(runOne, 1.6);

        Assert.Equal(1, timeline.Count);
        Assert.Equal(1, timeline.Latest!.Run.RunIndex);
    }

    [Fact]
    public void StarvedBuffer_ClampsToLastSnapshot()
    {
        var timeline = new NetworkSnapshotTimeline(interpolationDelaySeconds: 0.12);
        SimulationSnapshot baseSnapshot = BaseSnapshot();
        timeline.Add(At(baseSnapshot, 0, 0.0), 10.0);
        timeline.Add(At(baseSnapshot, 3, 0.05), 10.05);

        Assert.True(timeline.TrySample(20.0, out SimulationSnapshot previous, out SimulationSnapshot current, out double alpha));
        Assert.Equal(current.Tick, previous.Tick);
        Assert.Equal(1.0, alpha);
        Assert.Equal(3, current.Tick);
        Assert.Equal(9.95, timeline.SnapshotAgeSeconds(20.0), 6);
    }

    [Fact]
    public void SamplingBeforeFirstSnapshot_ReturnsFirstPairAtZeroAlpha()
    {
        var timeline = new NetworkSnapshotTimeline(interpolationDelaySeconds: 0.25);
        SimulationSnapshot baseSnapshot = BaseSnapshot();
        SimulationSnapshot first = At(baseSnapshot, 0, 0.0);
        SimulationSnapshot second = At(baseSnapshot, 3, 0.05);
        timeline.Add(first, 5.0);
        timeline.Add(second, 5.05);

        Assert.True(timeline.TrySample(5.05, out SimulationSnapshot previous, out SimulationSnapshot current, out double alpha));
        Assert.Equal(first.Tick, previous.Tick);
        Assert.Equal(second.Tick, current.Tick);
        Assert.Equal(0.0, alpha, 6);
    }
}
