using System;
using DarkSpace.Core.Navigation;
using DarkSpace.Core.UI;
using DarkSpace.Core.UniverseMap;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Юнит-тесты временной шкалы гиперпрыжка: фазы, монотонный прогресс и счётчик дистанции,
/// пик скорости в коридоре, вспышка и callback прибытия ровно один раз, пропуск и отмена.
/// </summary>
public sealed class HyperjumpTimelineTests
{
    private const float Tolerance = 1e-4f;

    /// <summary>Синтетический переход с ровными фазами: 1 + 1 + 10 + 1 + 1 = 14 с.</summary>
    private static HyperjumpDuration FivePhase() => new()
    {
        DistanceLy = 1000.0,
        Drive = JumpTech.Standard,
        SpoolSeconds = 1.0f,
        AccelSeconds = 1.0f,
        CruiseSeconds = 10.0f,
        DecelSeconds = 1.0f,
        FlashSeconds = 1.0f,
    };

    [Fact]
    public void Timeline_StartsIdle()
    {
        var timeline = new HyperjumpTimeline();

        Assert.False(timeline.IsActive);
        Assert.False(timeline.IsSkippable);
        Assert.Equal(HyperjumpPhase.Idle, timeline.Phase);
        Assert.Equal(0.0f, timeline.Progress, 4);
        Assert.Equal(0.0, timeline.DistanceTravelledLy, 6);
        Assert.Equal(0.0f, timeline.Intensity, 4);
    }

    [Fact]
    public void Timeline_StartsInSpoolWithZeroDistance()
    {
        var timeline = new HyperjumpTimeline();
        HyperjumpDuration duration = FivePhase();

        timeline.Start(duration);

        Assert.True(timeline.IsActive);
        Assert.True(timeline.IsSkippable);
        Assert.Equal(HyperjumpPhase.Spooling, timeline.Phase);
        Assert.Equal(14.0f, timeline.TotalSeconds, 4);
        Assert.Equal(0.0f, timeline.Progress, 4);
        Assert.Equal(0.0, timeline.DistanceTravelledLy, 6);
        Assert.Equal(1000.0, timeline.DistanceRemainingLy, 6);
        Assert.Equal(0.0f, timeline.Flash, 4);
    }

    [Fact]
    public void Timeline_SpoolAccelCruiseDecelArrive_HasExpectedPhasesAndCounter()
    {
        var timeline = new HyperjumpTimeline();
        HyperjumpDuration duration = FivePhase();
        int arrivals = 0;
        timeline.Start(duration, () => arrivals++);

        // Половина раскрутки: полосы уже появляются, но корабль ещё не летит.
        timeline.Advance(0.5f);
        Assert.Equal(HyperjumpPhase.Spooling, timeline.Phase);
        Assert.Equal(0.5f, timeline.PhaseProgress, 4);
        Assert.Equal(0.5f / 14.0f, timeline.Progress, 4);
        Assert.Equal(0.0, timeline.DistanceTravelledLy, 6);
        Assert.InRange(timeline.Intensity, 0.01f, 0.55f);
        Assert.InRange(timeline.SpeedFactor, 0.0f, 0.2f);
        Assert.Equal(0, arrivals);

        // Конец раскрутки — вход в разгон.
        timeline.Advance(0.5f);
        Assert.Equal(HyperjumpPhase.Accelerating, timeline.Phase);
        Assert.Equal(0.0f, timeline.PhaseProgress, 4);

        // Конец разгона — крейсерский коридор: 2% дистанции уже пройдено.
        timeline.Advance(1.0f);
        Assert.Equal(HyperjumpPhase.Cruising, timeline.Phase);
        Assert.Equal(20.0, timeline.DistanceTravelledLy, 4);
        Assert.Equal(1.0f, timeline.SpeedFactor, 4);
        Assert.Equal(1.0f, timeline.Intensity, 4);

        // Половина коридора: половина дистанции, общий прогресс 7/14.
        timeline.Advance(5.0f);
        Assert.Equal(HyperjumpPhase.Cruising, timeline.Phase);
        Assert.Equal(0.5f, timeline.Progress, 4);
        Assert.Equal(500.0, timeline.DistanceTravelledLy, 4);
        Assert.Equal(0, arrivals);

        // Начало торможения: 98% дистанции, туннель гаснет.
        timeline.Advance(5.0f);
        Assert.Equal(HyperjumpPhase.Decelerating, timeline.Phase);
        Assert.Equal(980.0, timeline.DistanceTravelledLy, 4);
        Assert.InRange(timeline.Intensity, 0.2f, 1.0f);

        // Прибытие: вспышка на максимуме, callback ровно один раз, дистанция пройдена.
        timeline.Advance(1.0f);
        Assert.Equal(HyperjumpPhase.Arriving, timeline.Phase);
        Assert.Equal(1, arrivals);
        Assert.Equal(1.0f, timeline.Flash, 4);
        Assert.Equal(1000.0, timeline.DistanceTravelledLy, 4);
        Assert.Equal(0.0, timeline.DistanceRemainingLy, 4);
        Assert.True(timeline.ArrivalNotified);

        // Половина вспышки: она гаснет, но переход ещё активен.
        timeline.Advance(0.5f);
        Assert.Equal(HyperjumpPhase.Arriving, timeline.Phase);
        Assert.Equal(0.5f, timeline.Flash, 4);

        // Конец: Idle, прогресс 1, callback не повторяется.
        bool completed = timeline.Advance(0.5f);
        Assert.True(completed);
        Assert.False(timeline.IsActive);
        Assert.Equal(HyperjumpPhase.Idle, timeline.Phase);
        Assert.Equal(1.0f, timeline.Progress, 4);
        Assert.Equal(1000.0, timeline.DistanceTravelledLy, 4);
        Assert.Equal(1, arrivals);
    }

    [Fact]
    public void Timeline_ProgressAndDistanceAreMonotonicAndClamped()
    {
        var timeline = new HyperjumpTimeline();
        timeline.Start(FivePhase());
        float previousProgress = 0.0f;
        double previousDistance = 0.0;
        bool sawCruise = false;
        bool sawArrival = false;
        for (int i = 0; i < 400 && timeline.IsActive; i++)
        {
            timeline.Advance(0.05f);
            Assert.InRange(timeline.Progress, 0.0f, 1.0f);
            Assert.InRange(timeline.PhaseProgress, 0.0f, 1.0f);
            Assert.InRange(timeline.SpeedFactor, 0.0f, 1.0f);
            Assert.InRange(timeline.Intensity, 0.0f, 1.0f);
            Assert.InRange(timeline.Flash, 0.0f, 1.0f);
            Assert.True(timeline.Progress + Tolerance >= previousProgress);
            Assert.True(timeline.DistanceTravelledLy + 1e-6 >= previousDistance);
            Assert.InRange(timeline.DistanceTravelledLy, 0.0, 1000.0);
            sawCruise |= timeline.Phase == HyperjumpPhase.Cruising;
            sawArrival |= timeline.Phase == HyperjumpPhase.Arriving;
            previousProgress = timeline.Progress;
            previousDistance = timeline.DistanceTravelledLy;
        }

        Assert.False(timeline.IsActive);
        Assert.True(sawCruise);
        Assert.True(sawArrival);
        Assert.Equal(1.0f, timeline.Progress, 4);
        Assert.Equal(1000.0, timeline.DistanceTravelledLy, 4);
    }

    [Fact]
    public void Timeline_NonFiniteAndNegativeDelta_AreIgnored()
    {
        var timeline = new HyperjumpTimeline();
        timeline.Start(FivePhase());
        timeline.Advance(1.5f);
        float progressBefore = timeline.Progress;
        double distanceBefore = timeline.DistanceTravelledLy;

        timeline.Advance(float.NaN);
        timeline.Advance(float.PositiveInfinity);
        timeline.Advance(-3.0f);

        Assert.Equal(progressBefore, timeline.Progress, 6);
        Assert.Equal(distanceBefore, timeline.DistanceTravelledLy, 6);
    }

    [Fact]
    public void Timeline_SkipToArrival_CompletesAndNotifiesOnce()
    {
        var timeline = new HyperjumpTimeline();
        int arrivals = 0;
        timeline.Start(FivePhase(), () => arrivals++);
        timeline.Advance(2.0f);
        Assert.Equal(0, arrivals);

        bool skipped = timeline.SkipToArrival();

        Assert.True(skipped);
        Assert.False(timeline.IsActive);
        Assert.Equal(HyperjumpPhase.Idle, timeline.Phase);
        Assert.Equal(1, arrivals);
        Assert.Equal(1.0f, timeline.Progress, 4);
        Assert.Equal(1000.0, timeline.DistanceTravelledLy, 4);

        // Повторный пропуск ничего не делает и не вызывает callback второй раз.
        Assert.False(timeline.SkipToArrival());
        Assert.Equal(1, arrivals);
    }

    [Fact]
    public void Timeline_Cancel_ResetsWithoutArrivalCallback()
    {
        var timeline = new HyperjumpTimeline();
        int arrivals = 0;
        timeline.Start(FivePhase(), () => arrivals++);
        timeline.Advance(3.0f);

        timeline.Cancel();

        Assert.False(timeline.IsActive);
        Assert.Equal(HyperjumpPhase.Idle, timeline.Phase);
        Assert.Equal(0.0f, timeline.Progress, 4);
        Assert.Equal(0.0, timeline.DistanceTravelledLy, 6);
        Assert.Equal(0, arrivals);
        Assert.False(timeline.Advance(100.0f));
        Assert.Equal(0, arrivals);
    }

    [Fact]
    public void Timeline_LargeDelta_CrossesAllPhasesAndNotifiesArrivalOnce()
    {
        var timeline = new HyperjumpTimeline();
        int arrivals = 0;
        timeline.Start(FivePhase(), () => arrivals++);

        bool completed = timeline.Advance(1000.0f);

        Assert.True(completed);
        Assert.Equal(1, arrivals);
        Assert.False(timeline.IsActive);
        Assert.Equal(HyperjumpPhase.Idle, timeline.Phase);
        Assert.Equal(1.0f, timeline.Progress, 4);
        Assert.Equal(1000.0, timeline.DistanceTravelledLy, 4);
    }

    [Fact]
    public void Timeline_Restart_ResetsAndAllowsNewArrival()
    {
        var timeline = new HyperjumpTimeline();
        int arrivals = 0;
        timeline.Start(FivePhase(), () => arrivals++);
        timeline.SkipToArrival();
        Assert.Equal(1, arrivals);

        timeline.Start(FivePhase(), () => arrivals++);

        Assert.Equal(HyperjumpPhase.Spooling, timeline.Phase);
        Assert.Equal(0.0f, timeline.Progress, 4);
        Assert.Equal(0.0, timeline.DistanceTravelledLy, 6);
        Assert.False(timeline.ArrivalNotified);
        timeline.SkipToArrival();
        Assert.Equal(2, arrivals);
    }

    [Fact]
    public void CreativeTimeline_IsAboutOneSecondAndCompletes()
    {
        HyperjumpDuration duration = HyperjumpDuration.For(
            5_000_000.0,
            JumpTech.PhysicsHack,
            creative: true);
        var timeline = new HyperjumpTimeline();
        int arrivals = 0;

        timeline.Start(duration, () => arrivals++);
        Assert.InRange(timeline.TotalSeconds, 0.9f, 1.1f);

        bool completed = timeline.Advance(2.0f);
        Assert.True(completed);
        Assert.Equal(1, arrivals);
        Assert.Equal(1.0f, timeline.Progress, 4);
        Assert.Equal(5_000_000.0, timeline.DistanceTravelledLy, 3);
    }

    [Fact]
    public void Smooth01_ClampsAndSmooths()
    {
        Assert.Equal(0.0f, HyperjumpTimeline.Smooth01(-1.0f), 4);
        Assert.Equal(0.0f, HyperjumpTimeline.Smooth01(float.NaN), 4);
        Assert.Equal(1.0f, HyperjumpTimeline.Smooth01(2.0f), 4);
        Assert.Equal(0.5f, HyperjumpTimeline.Smooth01(0.5f), 4);
        Assert.Equal(0.15625f, HyperjumpTimeline.Smooth01(0.25f), 4);
    }
}