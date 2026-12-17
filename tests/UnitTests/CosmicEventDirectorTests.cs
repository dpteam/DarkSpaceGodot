using System;
using DarkSpace.Core.CosmicEvents;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Директор космических событий: активные/будущие события, шаги, пересборка расписания,
/// наблюдаемость, журнал и сохранение/восстановление.
/// </summary>
public sealed class CosmicEventDirectorTests
{
    [Fact]
    public void Constructor_BuildsPlanAndQueue()
    {
        var director = new CosmicEventDirector(
            CosmicEventTestKit.WorldSeed,
            CosmicEventTestKit.Dense,
            0L,
            CosmicEventTestKit.DefaultRegion);
        Assert.NotNull(director.Plan);
        Assert.True(director.Plan.Count > 0);
        Assert.True(director.Queue.Count > 0);
        Assert.Equal(0L, director.ClockSecond);
        Assert.Equal(CosmicEventTestKit.DefaultRegion, director.Region);
    }

    [Fact]
    public void Step_DetectsStartedAndEndedEvents()
    {
        var director = new CosmicEventDirector(
            CosmicEventTestKit.WorldSeed,
            CosmicEventTestKit.Dense,
            0L,
            CosmicEventTestKit.DefaultRegion);
        CosmicEventInstance? target = null;
        foreach (CosmicEventInstance item in director.Plan.Events)
        {
            if (item.StartSecond > 0L
                && item.EndSecond < director.Plan.Window.EndSecond)
            {
                target = item;
                break;
            }
        }

        Assert.NotNull(target);
        CosmicEventStepResult started = director.Step(target!.StartSecond + 1L);
        Assert.Contains(started.Started, item => item.Id == target.Id);
        Assert.Contains(started.Active, item => item.Id == target.Id);
        Assert.Equal(target.StartSecond + 1L, director.ClockSecond);

        CosmicEventStepResult ended = director.Step(target.EndSecond);
        Assert.Contains(ended.Ended, item => item.Id == target.Id);
        Assert.DoesNotContain(ended.Active, item => item.Id == target.Id);
    }

    [Fact]
    public void Step_ReplansOutsidePlanWindow()
    {
        var director = new CosmicEventDirector(
            CosmicEventTestKit.WorldSeed,
            CosmicEventTestKit.Dense,
            0L);
        long outside = director.Plan.Window.EndSecond + 1L;
        CosmicEventStepResult result = director.Step(outside);
        Assert.True(result.Replanned);
        Assert.Equal(outside, director.ClockSecond);
    }

    [Fact]
    public void Step_NegativeTimeThrows()
    {
        var director = new CosmicEventDirector(CosmicEventTestKit.WorldSeed, CosmicEventTestKit.Dense);
        Assert.Throws<ArgumentOutOfRangeException>(() => director.Step(-1L));
    }

    [Fact]
    public void PrimaryAndNext_AreConsistentAfterPeak()
    {
        var director = new CosmicEventDirector(
            CosmicEventTestKit.WorldSeed,
            CosmicEventTestKit.Dense,
            0L);
        CosmicEventInstance target = director.Plan.Events[0];
        director.Step(target.PeakSecond);
        Assert.NotNull(director.Primary);
        Assert.True(director.Primary!.Intensity01(director.ClockSecond) > 0.0);
        if (director.Next != null)
        {
            Assert.True(director.Next.StartSecond > director.ClockSecond);
        }
    }

    [Fact]
    public void SetObserver_ChangesObservationChannels()
    {
        var director = new CosmicEventDirector(
            CosmicEventTestKit.WorldSeed,
            CosmicEventTestKit.Dense,
            0L,
            CosmicEventTestKit.DefaultRegion,
            CosmicEventTestKit.DefaultAddress);
        CosmicEventInstance item = CosmicEventTestKit.Event("supernova");
        CosmicEventObservation? near = director.Observe(item, item.PeakSecond);
        Assert.NotNull(near);
        Assert.True(near!.FromOrbit);
        Assert.True(near.FromRumors);

        CosmicEventAddress far = CosmicEventAddress.System(0, 0, 200, 100, 1000);
        director.SetObserver(far);
        CosmicEventObservation? distant = director.Observe(item, item.PeakSecond);
        Assert.NotNull(distant);
        Assert.False(distant!.FromOrbit);
        Assert.True(distant.FromRumors);
    }

    [Fact]
    public void Observe_WithoutObserverReturnsNull()
    {
        var director = new CosmicEventDirector(CosmicEventTestKit.WorldSeed, CosmicEventTestKit.Dense);
        CosmicEventInstance item = CosmicEventTestKit.Event("supernova");
        Assert.Null(director.Observe(item, item.StartSecond));
    }

    [Fact]
    public void Observe_RecordsEachEventOnce()
    {
        var director = new CosmicEventDirector(
            CosmicEventTestKit.WorldSeed,
            CosmicEventTestKit.Dense,
            0L,
            CosmicEventTestKit.DefaultRegion,
            CosmicEventTestKit.DefaultAddress);
        CosmicEventInstance item = CosmicEventTestKit.Event("supernova");
        Assert.NotNull(director.Observe(item, item.PeakSecond));
        Assert.NotNull(director.Observe(item, item.PeakSecond + 1L));
        Assert.Equal(1, director.Log.Count);
        Assert.Equal(1L, director.ObservedTotal);
        Assert.True(director.Log.Contains(item.Id));
    }

    [Fact]
    public void SetRegion_RebuildsPlanWithLocalEvents()
    {
        var director = new CosmicEventDirector(
            CosmicEventTestKit.WorldSeed,
            CosmicEventTestKit.Dense,
            0L);
        int before = director.Plan.Count;
        director.SetRegion(CosmicEventTestKit.DefaultRegion);
        Assert.NotNull(director.Region);
        Assert.True(director.Plan.Count > before);
    }

    [Fact]
    public void Reconfigure_ChangesRatesAndPlan()
    {
        var director = new CosmicEventDirector(
            CosmicEventTestKit.WorldSeed,
            CosmicEventTestKit.Dense,
            0L,
            CosmicEventTestKit.DefaultRegion);
        director.Reconfigure(CosmicEventTestKit.Dense with
        {
            GlobalChancePermille = 0,
            LocalChancePermille = 0,
        });
        Assert.Empty(director.Plan.Events);
        Assert.Empty(director.Active);
    }

    [Fact]
    public void WriteStateReadState_RestoresClockObserverLogAndPlan()
    {
        var director = new CosmicEventDirector(
            CosmicEventTestKit.WorldSeed,
            CosmicEventTestKit.Dense,
            0L,
            CosmicEventTestKit.DefaultRegion,
            CosmicEventTestKit.DefaultAddress);
        CosmicEventInstance item = director.Plan.Events[0];
        director.Step(item.StartSecond);
        Assert.NotNull(director.Observe(item, director.ClockSecond));
        string json = director.WriteState();
        CosmicEventDirector restored = CosmicEventDirector.ReadState(json, CosmicEventTestKit.Dense);
        Assert.Equal(director.ClockSecond, restored.ClockSecond);
        Assert.Equal(director.Log.Count, restored.Log.Count);
        Assert.Equal(director.Observer!.CanonicalId, restored.Observer!.CanonicalId);
        Assert.Equal(director.Region!.Center.CanonicalId, restored.Region!.Center.CanonicalId);
        Assert.Equal(director.Plan.Count, restored.Plan.Count);
        for (int i = 0; i < director.Plan.Count; i++)
        {
            Assert.Equal(director.Plan.Events[i].Id, restored.Plan.Events[i].Id);
        }
    }

    [Fact]
    public void RestoreFromSave_RejectsWrongWorldSeed()
    {
        var director = new CosmicEventDirector(
            CosmicEventTestKit.WorldSeed,
            CosmicEventTestKit.Dense,
            0L);
        CosmicEventState state = director.CaptureSave();
        state.WorldSeed = CosmicEventTestKit.WorldSeed + 1UL;
        var other = new CosmicEventDirector(CosmicEventTestKit.WorldSeed, CosmicEventTestKit.Dense);
        Assert.Throws<System.IO.InvalidDataException>(() => other.RestoreFromSave(state));
    }

    [Fact]
    public void RestoreFromSave_RejectsUnknownSchema()
    {
        var director = new CosmicEventDirector(
            CosmicEventTestKit.WorldSeed,
            CosmicEventTestKit.Dense,
            0L);
        CosmicEventState state = director.CaptureSave();
        state.SchemaVersion = 99;
        Assert.Throws<System.IO.InvalidDataException>(() => director.RestoreFromSave(state));
    }

    [Fact]
    public void HistoryAndQueue_AreExposed()
    {
        var director = new CosmicEventDirector(
            CosmicEventTestKit.WorldSeed,
            CosmicEventTestKit.Dense,
            0L,
            CosmicEventTestKit.DefaultRegion,
            CosmicEventTestKit.DefaultAddress);
        Assert.NotNull(director.Log.Entries);
        Assert.True(director.PlannedTotal > 0L);
        Assert.Equal(director.Plan.Count, director.PlannedTotal);
    }
}
