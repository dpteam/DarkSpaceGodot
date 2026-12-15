using System;
using DarkSpace.Core.Data;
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

    [Fact]
    public void ArrivalJitter_DoesNotMoveRenderTimeBackward()
    {
        var timeline = new NetworkSnapshotTimeline(interpolationDelaySeconds: 0.12);
        SimulationSnapshot baseSnapshot = BaseSnapshot();
        SimulationSnapshot first = At(baseSnapshot, 0, 0.0);
        SimulationSnapshot second = At(baseSnapshot, 3, 0.05);
        timeline.Add(first, 0.00);
        timeline.Add(second, 0.05);

        double previousSampled = SampleSimTime(timeline, 0.17);
        Assert.Equal(2, timeline.Count);
        Assert.InRange(previousSampled, 0.05, 0.050001);

        // Следующий снимок опоздал на 100 мс (джиттер): без сглаживания времени рендера
        // был бы откат назад, а с ним — монотонное продвижение вперёд.
        SimulationSnapshot third = At(baseSnapshot, 6, 0.10);
        timeline.Add(third, 0.20);

        double afterLate = SampleSimTime(timeline, 0.21);
        Assert.True(afterLate >= previousSampled - 1e-9, $"render time moved backward: {afterLate} < {previousSampled}");
        Assert.InRange(afterLate, 0.05, 0.10);

        // И дальше время рендера не убывает на серии неравномерных приходов.
        double last = afterLate;
        for (int i = 0; i < 8; i++)
        {
            double arrival = 0.20 + ((i + 1) * 0.05) + (((i % 2) == 0) ? 0.03 : -0.01);
            double simTime = 0.10 + ((i + 1) * 0.05);
            timeline.Add(At(baseSnapshot, 6 + ((i + 1) * 3), simTime), arrival);
            double sampled = SampleSimTime(timeline, arrival + 0.01);
            Assert.True(sampled >= last - 1e-9, $"render time moved backward at step {i}: {sampled} < {last}");
            last = sampled;
        }
    }

    [Fact]
    public void DockTeleport_ResetsBufferAndSnapsToDockedSnapshot()
    {
        var timeline = new NetworkSnapshotTimeline(interpolationDelaySeconds: 0.12);
        SimulationSnapshot baseSnapshot = BaseSnapshot();
        SimulationSnapshot beforeDock = At(baseSnapshot, 0, 0.0) with
        {
            Position = new Vector3D(1.0, 2.0, 3.0),
            Velocity = new Vector3D(0.01, 0.0, 0.0),
        };
        SimulationSnapshot docked = At(baseSnapshot, 3, 0.05) with
        {
            Position = new Vector3D(8.0, 9.0, 10.0),
            Velocity = Vector3D.Zero,
            DockedStation = true,
        };
        Assert.True(NetworkSnapshotTimeline.IsTeleport(beforeDock, docked));

        timeline.Add(beforeDock, 0.0);
        timeline.Add(docked, 0.05);
        Assert.Equal(1, timeline.Count);
        Assert.Equal(3, timeline.Latest!.Tick);
        Assert.True(timeline.TrySample(0.05, out SimulationSnapshot prev, out SimulationSnapshot curr, out double alpha));
        Assert.Equal(3, prev.Tick);
        Assert.Equal(3, curr.Tick);
        Assert.Equal(0.0, alpha, 6);
        Assert.Equal(docked.Position, curr.Position);

        // Следующие снимки в доке снова интерполируются плавно.
        SimulationSnapshot dockedNext = At(baseSnapshot, 6, 0.10) with
        {
            Position = new Vector3D(8.05, 9.0, 10.0),
            Velocity = Vector3D.Zero,
            DockedStation = true,
        };
        Assert.False(NetworkSnapshotTimeline.IsTeleport(docked, dockedNext));
        timeline.Add(dockedNext, 0.10);
        Assert.Equal(2, timeline.Count);
        Assert.True(timeline.TrySample(0.20, out prev, out curr, out alpha));
        Assert.Equal(3, prev.Tick);
        Assert.Equal(6, curr.Tick);
        Assert.Equal(0.6, alpha, 6);
    }

    [Fact]
    public void Undock_KeepsTimelineAndDoesNotCountAsTeleport()
    {
        var timeline = new NetworkSnapshotTimeline(interpolationDelaySeconds: 0.12);
        SimulationSnapshot baseSnapshot = BaseSnapshot();
        SimulationSnapshot docked = At(baseSnapshot, 0, 0.0) with
        {
            Position = new Vector3D(8.0, 9.0, 10.0),
            Velocity = Vector3D.Zero,
            DockedStation = true,
        };
        SimulationSnapshot undocked = At(baseSnapshot, 3, 0.05) with
        {
            Position = new Vector3D(8.001, 9.0, 10.0),
            Velocity = new Vector3D(0.02, 0.0, 0.0),
            DockedStation = false,
        };
        Assert.False(NetworkSnapshotTimeline.IsTeleport(docked, undocked));

        timeline.Add(docked, 0.0);
        timeline.Add(undocked, 0.05);
        Assert.Equal(2, timeline.Count);
        Assert.True(timeline.TrySample(0.15, out SimulationSnapshot prev, out SimulationSnapshot curr, out double alpha));
        Assert.Equal(0, prev.Tick);
        Assert.Equal(3, curr.Tick);
        Assert.InRange(alpha, 0.59, 0.61);
        Assert.False(curr.DockedStation);
    }

    [Fact]
    public void LargePositionJump_ResetsAsTeleport()
    {
        var timeline = new NetworkSnapshotTimeline();
        SimulationSnapshot baseSnapshot = BaseSnapshot();
        SimulationSnapshot first = At(baseSnapshot, 0, 0.0) with { Position = new Vector3D(0, 0, 0), Velocity = Vector3D.Zero };
        SimulationSnapshot jumped = At(baseSnapshot, 3, 0.05) with { Position = new Vector3D(100, 0, 0), Velocity = Vector3D.Zero };
        Assert.True(NetworkSnapshotTimeline.IsTeleport(first, jumped));
        timeline.Add(first, 0.0);
        timeline.Add(jumped, 0.05);
        Assert.Equal(1, timeline.Count);
        Assert.Equal(3, timeline.Latest!.Tick);
    }

    private static double SampleSimTime(NetworkSnapshotTimeline timeline, double nowSeconds)
    {
        Assert.True(timeline.TrySample(nowSeconds, out SimulationSnapshot previous, out SimulationSnapshot current, out double alpha));
        return previous.SimTime + ((current.SimTime - previous.SimTime) * alpha);
    }
}
