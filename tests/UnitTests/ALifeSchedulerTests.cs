using System;
using System.Diagnostics;
using DarkSpace.Core.ALife;
using DarkSpace.Core.Data;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты часов, планировщика клеток, catch-up лимитов и независимости от порядка.</summary>
public sealed class ALifeSchedulerTests
{
    [Fact]
    public void Clock_FromSimTime_AndOfflineClamp_AreDeterministic()
    {
        Assert.Equal(0, ALifeClock.FromSimTime(0.0));
        Assert.Equal(1, ALifeClock.FromSimTime(1.5));
        Assert.Equal(2, ALifeClock.FromSimTime(1.9999999999));
        Assert.Equal(0, ALifeClock.FromSimTime(-5.0));
        Assert.Equal(0, ALifeClock.FromSimTime(double.NaN));
        Assert.Equal(0, ALifeClock.FromSimTime(double.PositiveInfinity));

        var saved = new DateTime(2026, 12, 15, 10, 0, 0, DateTimeKind.Utc);
        var now = saved.AddHours(3);
        Assert.Equal(3 * 3600, ALifeClock.ComputeOfflineSeconds(saved, now, 100_000));
        Assert.Equal(259_200, ALifeClock.ComputeOfflineSeconds(saved, saved.AddDays(30), 259_200));
        Assert.Equal(0, ALifeClock.ComputeOfflineSeconds(now, saved, 259_200));
        Assert.Equal(0, ALifeClock.ComputeOfflineSeconds(saved, now, 0));
    }

    [Fact]
    public void Clock_GameSecondsMode_AdvancesForwardOnly()
    {
        var clock = new ALifeClock();
        Assert.Equal(100, clock.AdvanceTo(100));
        Assert.Equal(0, clock.AdvanceTo(50));
        Assert.Equal(15, clock.AdvanceSeconds(15.9));
        Assert.Equal(0, clock.AdvanceSeconds(-10.0));
        Assert.Equal(0, clock.AdvanceSeconds(double.NaN));
        Assert.Equal(115, clock.Seconds);
        Assert.Throws<InvalidOperationException>(() => clock.AdvanceRealTime(new DateTime(2026, 12, 15, 0, 0, 0, DateTimeKind.Utc)));
    }

    [Fact]
    public void Clock_RealTimeMode_UsesInjectedTimeAndClamps()
    {
        var t0 = new DateTime(2026, 12, 15, 10, 0, 0, DateTimeKind.Utc);
        var clock = new ALifeClock(0, ALifeClockMode.RealTime);
        Assert.Equal(0, clock.AdvanceRealTime(t0));
        Assert.True(clock.HasAnchor);
        Assert.Equal(0, clock.Seconds);

        Assert.Equal(0, clock.AdvanceRealTime(t0.AddMilliseconds(400)));
        Assert.Equal(5, clock.AdvanceRealTime(t0.AddSeconds(5.4)));
        Assert.Equal(1, clock.AdvanceRealTime(t0.AddSeconds(6.0)));
        Assert.Equal(6, clock.Seconds);

        Assert.Equal(10, clock.AdvanceRealTime(t0.AddSeconds(1000), 10));
        Assert.Equal(16, clock.Seconds);
        Assert.Equal(0, clock.AdvanceRealTime(t0.AddSeconds(1000), 10));
        Assert.Equal(0, clock.AdvanceRealTime(t0.AddSeconds(999), 10));
        Assert.Equal(16, clock.Seconds);
    }

    [Fact]
    public void AdvanceTo_ClampsHorizonPerCall()
    {
        (SystemKey key, _, _) = ALifeTestKit.FindKeys();
        var config = new ALifeConfig
        {
            Enabled = true,
            MaxAdvanceSecondsPerCall = 1000,
            MaxCellStepsPerAdvance = 1_000_000,
        };
        var universe = new LivingUniverse(config, ALifeTestKit.WorldSeed);
        universe.WakeSystem(key, 0);

        ALifeAdvanceResult first = universe.AdvanceTo(1_000_000);
        Assert.True(first.Clamped);
        Assert.Equal(0, first.FromSecond);
        Assert.Equal(1000, first.ToSecond);
        Assert.Equal(1000, universe.Clock.Seconds);

        ALifeAdvanceResult second = universe.AdvanceTo(1_000_000);
        Assert.True(second.Clamped);
        Assert.Equal(1000, second.FromSecond);
        Assert.Equal(2000, second.ToSecond);

        ALifeAdvanceResult back = universe.AdvanceTo(1500);
        Assert.False(back.Clamped);
        Assert.Equal(2000, back.FromSecond);
        Assert.Equal(2000, back.ToSecond);
        Assert.Equal(0, back.CellSteps);
    }

    [Fact]
    public void Advance_SecondsQuantized_AndInvalidNoOp()
    {
        (SystemKey key, _, _) = ALifeTestKit.FindKeys();
        var universe = ALifeTestKit.CreateEnabled();
        universe.WakeSystem(key, 0);
        ALifeAdvanceResult result = universe.Advance(29.999);
        Assert.Equal(29, result.ToSecond);
        Assert.Equal(1, result.CellSteps);
        Assert.Equal(29, universe.Advance(0.0).ToSecond);
        Assert.Equal(29, universe.Advance(double.NaN).ToSecond);
        Assert.Equal(29, universe.Advance(-5.0).ToSecond);
    }

    [Fact]
    public void WakeOrderAndChunking_DoNotAffectDigest()
    {
        (SystemKey a, SystemKey b, SystemKey c) = ALifeTestKit.FindKeys();
        var first = ALifeTestKit.CreateEnabled();
        first.WakeSystem(a, 0);
        first.WakeSystem(b, 0);
        first.WakeSystem(c, 0);
        first.AdvanceTo(900);
        first.AdvanceTo(1800);
        first.AdvanceTo(3600);

        var second = ALifeTestKit.CreateEnabled();
        second.WakeSystem(c, 0);
        second.WakeSystem(b, 0);
        second.WakeSystem(a, 0);
        second.AdvanceTo(3600);

        Assert.Equal(first.ComputeMetaDigest(), second.ComputeMetaDigest());
        Assert.Equal(first.GetNews().Count, second.GetNews().Count);
    }

    [Fact]
    public void SleepingCell_CatchesUpOnWake_SameAsContinuousAdvance()
    {
        (SystemKey key, _, _) = ALifeTestKit.FindKeys();
        var sleeping = ALifeTestKit.CreateEnabled();
        sleeping.WakeSystem(key, 0);
        sleeping.AdvanceTo(900);
        Assert.True(sleeping.SleepSystem(key));
        sleeping.AdvanceTo(1800);
        long beforeWake = sleeping.GetCellLastEvaluatedSecond(key);
        Assert.Equal(900, beforeWake);
        Assert.True(sleeping.WakeSystem(key, 1800));
        Assert.Equal(1800, sleeping.GetCellLastEvaluatedSecond(key));

        var continuous = ALifeTestKit.CreateEnabled();
        continuous.WakeSystem(key, 0);
        continuous.AdvanceTo(1800);

        Assert.Equal(continuous.ComputeMetaDigest(), sleeping.ComputeMetaDigest());
        Assert.Equal(1800, sleeping.Clock.Seconds);
    }

    [Fact]
    public void FirstWakeMaterializesAtNow_WithoutRetroactiveSteps()
    {
        (SystemKey key, _, _) = ALifeTestKit.FindKeys();
        var universe = ALifeTestKit.CreateEnabled();
        universe.AdvanceTo(1800);
        Assert.True(universe.WakeSystem(key, 1800));
        Assert.Equal(1800, universe.GetCellLastEvaluatedSecond(key));
        StationSnapshot snapshot = Assert.IsType<StationSnapshot>(universe.GetStationSnapshot(key));
        for (int id = 0; id < snapshot.DemandPermille.Length; id++)
        {
            Assert.Equal(1000, snapshot.DemandPermille[id]);
            Assert.Equal(1000, snapshot.PriceModifierPermille[id]);
        }

        universe.AdvanceTo(1815);
        Assert.Equal(1815, universe.GetCellLastEvaluatedSecond(key));
    }

    [Fact]
    public void BudgetCap_ExhaustsAndResumes_ToSameDigest()
    {
        (SystemKey a, SystemKey b, _) = ALifeTestKit.FindKeys();
        var cappedConfig = new ALifeConfig
        {
            Enabled = true,
            MaxCellStepsPerAdvance = 50,
            MaxCellCatchUpStepsPerWake = 100_000,
            MaxAdvanceSecondsPerCall = 100_000,
        };
        var capped = new LivingUniverse(cappedConfig, ALifeTestKit.WorldSeed);
        capped.WakeSystem(a, 0);
        capped.WakeSystem(b, 0);
        ALifeAdvanceResult result = capped.AdvanceTo(1500);
        Assert.True(result.BudgetExhausted);
        Assert.Equal(50, result.CellSteps);
        int calls = 1;
        while (result.BudgetExhausted && calls < 100)
        {
            result = capped.AdvanceTo(1500);
            calls++;
        }

        Assert.False(result.BudgetExhausted);
        Assert.True(calls > 1);
        Assert.Equal(4, calls);

        var uncapped = ALifeTestKit.CreateEnabled();
        uncapped.WakeSystem(a, 0);
        uncapped.WakeSystem(b, 0);
        uncapped.AdvanceTo(1500);

        Assert.Equal(uncapped.ComputeMetaDigest(), capped.ComputeMetaDigest());
    }

    [Fact]
    public void WakeAndAnchoredCaps_EnforceLimitsDeterministically()
    {
        (SystemKey a, SystemKey b, SystemKey c) = ALifeTestKit.FindKeys();
        var config = new ALifeConfig
        {
            Enabled = true,
            MaxWakeCells = 1,
            MaxAnchoredCells = 2,
        };
        var universe = new LivingUniverse(config, ALifeTestKit.WorldSeed);
        Assert.True(universe.WakeSystem(a, 0));
        Assert.True(universe.WakeSystem(b, 0));
        Assert.True(universe.WakeSystem(c, 0));
        Assert.Equal(2, universe.CellCount);
        WorldMetaSnapshot meta = universe.CaptureMeta();
        Assert.Equal(1, CountActive(meta.Cells));
    }

    [Fact]
    public void RealTimeMode_InjectedProvider_MatchesGameSeconds()
    {
        (SystemKey key, _, _) = ALifeTestKit.FindKeys();
        DateTime now = new(2026, 12, 15, 10, 0, 0, DateTimeKind.Utc);
        var realtime = new LivingUniverse(
            ALifeConfig.Phase0Enabled,
            ALifeTestKit.WorldSeed,
            restored: null,
            utcNowProvider: () => now,
            clockMode: ALifeClockMode.RealTime,
            startSecond: 0);
        realtime.WakeSystem(key, 0);
        ALifeAdvanceResult anchor = realtime.Advance();
        Assert.Equal(0, anchor.ToSecond);
        Assert.Equal(0, realtime.Clock.Seconds);

        now = now.AddSeconds(30);
        ALifeAdvanceResult stepped = realtime.Advance();
        Assert.Equal(30, stepped.ToSecond);
        Assert.Equal(2, stepped.CellSteps);
        Assert.Equal(30, realtime.Clock.Seconds);

        var game = ALifeTestKit.CreateEnabled();
        game.WakeSystem(key, 0);
        game.AdvanceTo(30);
        Assert.Equal(game.ComputeMetaDigest(), realtime.ComputeMetaDigest());
    }

    [Fact]
    public void RealTimeMode_AdvanceDateTime_ClampsHugeJump()
    {
        (SystemKey key, _, _) = ALifeTestKit.FindKeys();
        var config = new ALifeConfig
        {
            Enabled = true,
            MaxAdvanceSecondsPerCall = 100,
            MaxCellStepsPerAdvance = 100_000,
        };
        DateTime now = new(2026, 12, 15, 10, 0, 0, DateTimeKind.Utc);
        var universe = new LivingUniverse(config, ALifeTestKit.WorldSeed, null, null, ALifeClockMode.RealTime);
        universe.WakeSystem(key, 0);
        Assert.Equal(0, universe.Advance(now).ToSecond);
        now = now.AddHours(5);
        ALifeAdvanceResult result = universe.Advance(now);
        Assert.True(result.Clamped);
        Assert.Equal(100, result.ToSecond);
        Assert.Equal(100, universe.Clock.Seconds);
        Assert.Equal(0, universe.Advance(now).ToSecond - 100);
        Assert.Equal(0, universe.Advance(now).CellSteps);
    }

    [Fact]
    public void Budget_32Cells_30EconDays_OperationCounts()
    {
        const int cells = 32;
        const int days = 30;
        const long seconds = days * 300L;
        const int stepsPerCell = (int)(seconds / 15);
        GalaxyData galaxy = DarkSpace.Core.Generation.GalaxyGenerator.GenerateGalaxy(ALifeTestKit.WorldSeed, 0);
        Assert.True(galaxy.StarCount >= cells);
        var universe = ALifeTestKit.CreateEnabled();
        int stationCells = 0;
        for (int i = 0; i < cells; i++)
        {
            var key = new SystemKey(0, i);
            universe.WakeSystem(key, 0);
            SystemStaticInfo info = ALifeSystemStatics.Describe(ALifeTestKit.WorldSeed, key);
            if (info.HasStation)
            {
                stationCells++;
            }
        }

        var stopwatch = Stopwatch.StartNew();
        ALifeAdvanceResult result = universe.AdvanceTo(seconds);
        stopwatch.Stop();

        Assert.False(result.BudgetExhausted);
        Assert.Equal(cells * stepsPerCell, result.CellSteps);
        Assert.Equal((long)cells * stepsPerCell, universe.Metrics.CellSteps);
        Assert.Equal((long)stationCells * stepsPerCell * 17, universe.Metrics.CommoditySteps);
        Assert.Equal(days, universe.Metrics.FactionSteps);
        Assert.Equal((long)cells * days, universe.Metrics.SocialUpdates);
        Assert.Equal((long)stationCells * days, universe.Metrics.EventRolls);
        Console.WriteLine(
            $"ALife budget: {cells} cells x {days} EconDays = {result.CellSteps} cell-steps, " +
            $"{universe.Metrics.CommoditySteps} commodity-steps, {stopwatch.ElapsedMilliseconds} ms.");
        Assert.True(stopwatch.ElapsedMilliseconds < 10_000, "Операционный бюджет не должен быть катастрофическим.");
    }

    private static int CountActive(SystemCellMeta[] cells)
    {
        int active = 0;
        foreach (SystemCellMeta cell in cells)
        {
            if (cell.Active)
            {
                active++;
            }
        }

        return active;
    }
}
