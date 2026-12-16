using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.SkyEvents;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Директор событий неба: дельта шага (началось/закончилось), непрерывность через границы окон,
/// независимость от истории вызовов и согласованность с планом.
/// </summary>
public sealed class SkyEventsDirectorTests
{
    private const ulong WorldSeed = 0x5B1E7AUL;

    [Fact]
    public void Step_ReportsEveryStartAndEndExactlyOnce()
    {
        var director = new SkyEventDirector(Context(), simTime: 0.0);
        var started = new Dictionary<ulong, int>();
        var ended = new Dictionary<ulong, int>();
        const double step = 0.5;
        const double horizon = 6000.0;

        for (double t = 0.0; t <= horizon; t += step)
        {
            SkyEventStepResult result = director.Step(t);
            foreach (SkyEventInstance item in result.Started)
            {
                started.TryGetValue(item.Id, out int count);
                started[item.Id] = count + 1;
                Assert.True(item.IsActiveAt(t));
                Assert.True(item.StartSeconds <= t && item.EndSeconds > t);
            }

            foreach (SkyEventInstance item in result.Ended)
            {
                ended.TryGetValue(item.Id, out int count);
                ended[item.Id] = count + 1;
                Assert.False(item.IsActiveAt(t));
            }

            Assert.True(result.Active.Count <= 1, "События не должны пересекаться по времени.");
        }

        Assert.NotEmpty(started);
        foreach (KeyValuePair<ulong, int> pair in started)
        {
            Assert.Equal(1, pair.Value);
        }

        foreach (KeyValuePair<ulong, int> pair in ended)
        {
            Assert.Equal(1, pair.Value);
            Assert.Contains(pair.Key, started.Keys);
        }

        // Последние события горизонта могли ещё не закончиться — это нормально.
        Assert.True(ended.Count >= started.Count - 1);
    }

    [Fact]
    public void Step_ReplansAcrossWindowBoundariesWithoutLosingEvents()
    {
        var director = new SkyEventDirector(Context(), simTime: 0.0);
        double window = director.Config.WindowSeconds;
        int replans = 0;
        var seen = new HashSet<ulong>();

        for (double t = 0.0; t <= window * 4.0; t += 1.0)
        {
            SkyEventStepResult result = director.Step(t);
            if (result.Replanned)
            {
                replans++;
            }

            foreach (SkyEventInstance item in result.Active)
            {
                seen.Add(item.Id);
            }

            Assert.True(director.Plan.Covers(t));
        }

        Assert.True(replans >= 3, $"Ожидалось несколько пересборок окна, получено {replans}.");
        Assert.NotEmpty(seen);
        Assert.Equal(director.Active.Count, director.Plan.ActiveAt(director.Clock).Count);
    }

    [Fact]
    public void Director_IsIndependentOfCallHistory()
    {
        var stepped = new SkyEventDirector(Context(), simTime: 0.0);
        for (double t = 0.0; t <= 1200.0; t += 1.0)
        {
            stepped.Step(t);
        }

        var fresh = new SkyEventDirector(Context(), simTime: 1200.0);
        SkyEventStepResult a = stepped.Step(1200.0);
        SkyEventStepResult b = fresh.Step(1200.0);

        Assert.Equal(a.Active.Count, b.Active.Count);
        for (int i = 0; i < a.Active.Count; i++)
        {
            Assert.Equal(a.Active[i].Id, b.Active[i].Id);
            Assert.Equal(a.Active[i].StartSeconds, b.Active[i].StartSeconds);
        }

        Assert.Equal(a.Primary?.Id, b.Primary?.Id);
        Assert.Equal(stepped.Next?.Id, fresh.Next?.Id);
    }

    [Fact]
    public void Reset_ChangesContextAndPlan()
    {
        var director = new SkyEventDirector(Context(), simTime: 0.0);
        double firstSignature = director.Context.Signature;
        SkyEventPlanetContext night = Context() with { Daylight01 = 0.05 };
        director.Reset(night, 400.0);

        Assert.NotEqual(firstSignature, director.Context.Signature);
        Assert.Equal(night.Signature, director.Context.Signature);
        Assert.Equal(400.0, director.Clock);

        director.Reconfigure(new SkyEventPlanConfig { EventChanceBasisPoints = 0 });
        Assert.Empty(director.Plan.Events);
        Assert.Empty(director.Active);
        Assert.Null(director.Primary);
    }

    [Fact]
    public void Step_RejectsNonFiniteTime()
    {
        var director = new SkyEventDirector(Context(), simTime: 0.0);
        Assert.Throws<ArgumentOutOfRangeException>(() => director.Step(double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => director.Step(double.PositiveInfinity));
        Assert.Throws<ArgumentNullException>(() => new SkyEventDirector(null!));
        Assert.Throws<ArgumentNullException>(() => director.Reset(null!, 0.0));
        Assert.Throws<ArgumentNullException>(() => director.Reconfigure(null!));
    }

    [Fact]
    public void PrimarySnapshot_AndUpcomingSnapshot_AreUsableForHud()
    {
        var director = new SkyEventDirector(Context(), simTime: 0.0);
        bool sawActive = false;
        bool sawUpcoming = false;
        for (double t = 0.0; t <= 3000.0; t += 5.0)
        {
            director.Step(t);
            SkyEventSnapshot? upcoming = director.UpcomingSnapshot(t);
            if (upcoming is null)
            {
                continue;
            }

            sawUpcoming = true;
            sawActive |= upcoming.IsActive;
            Assert.False(string.IsNullOrWhiteSpace(upcoming.Title));
            Assert.False(string.IsNullOrWhiteSpace(SkyEventText.Line(upcoming, t)));
            Assert.False(string.IsNullOrWhiteSpace(SkyEventText.ToastText(upcoming)));
            Assert.False(string.IsNullOrWhiteSpace(SkyEventText.JournalLine(upcoming)));
            Assert.False(string.IsNullOrWhiteSpace(SkyEventText.ScannerLine(upcoming)));
            Assert.InRange(upcoming.AzimuthDeg, 0.0, 360.0);
            Assert.InRange(upcoming.AltitudeDeg, 0.0, 90.0);
        }

        Assert.True(sawUpcoming, "За 50 минут не нашлось ни одного события для HUD.");
        Assert.True(sawActive, "За 50 минут ни одно событие не было активным.");
        Assert.Null(director.PrimarySnapshot(double.NaN));
    }

    private static SkyEventPlanetContext Context() => new()
    {
        WorldSeed = WorldSeed,
        GalaxyIndex = 0,
        SystemIndex = 3,
        BodyIndex = 1,
        PlanetSeed = 0x9E3779B9UL,
        PlanetType = PlanetType.Ice,
        StarClass = SpectralClass.G,
        Site = SkyEventSite.Ground,
        Daylight01 = 0.2,
        HasStation = true,
        HasAsteroidBelt = true,
        HasSurfaceLiquid = true,
        GravityG = 1.0,
    };
}