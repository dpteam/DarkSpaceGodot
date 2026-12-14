using DarkSpace.Core.Data;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Simulation.Missions;
using DarkSpace.Core.Simulation.Run;
using DarkSpace.Core.Systems.Physics;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты квоты, таймера смены, уничтожения корабля, отказа от смены и «Ещё рейс».</summary>
public sealed class QuotaAndTimerTests
{
    [Fact]
    public void QuotaMet_CompletesRunImmediately_WithSummaryAndFrozenTimer()
    {
        WorldSimulation sim = M0TestKit.NewInStationSystem();
        M0TestKit.RunToQuota(sim);
        SimulationSnapshot snapshot = sim.CaptureSnapshot();

        Assert.Equal(RunStatus.QuotaMet, snapshot.Run.Status);
        Assert.True(snapshot.Run.EarnedCredits >= WorldSimulation.RunQuotaCredits);
        Assert.Equal(snapshot.Run.EarnedCredits, snapshot.Run.MissionRewardCredits, precision: 9);
        Assert.True(snapshot.Run.MissionsCompleted >= 3);
        Assert.Equal(0, snapshot.Run.MissionsFailed);
        Assert.Equal(RunRank.TitleFor(snapshot.Run.MissionsCompleted), snapshot.Run.RankTitle);
        Assert.Null(snapshot.Mission);
        Assert.Null(sim.ActiveMission);
        Assert.Contains(snapshot.Notices, n => n.Code == "run-quota-met");
        Assert.Equal("run-quota-met", snapshot.Notices[snapshot.Notices.Count - 1].Code);
        Assert.Equal(NoticeKind.Success, snapshot.Notices[snapshot.Notices.Count - 1].Kind);
        Assert.Equal(
            WorldSimulation.StartingCredits + snapshot.Run.MissionRewardCredits
                + snapshot.Run.TradeProfitCredits - snapshot.Run.RefuelSpentCredits,
            snapshot.Credits,
            precision: 6);

        double frozenRemaining = snapshot.Run.TimeRemainingSeconds;
        double frozenElapsed = snapshot.Run.ElapsedSeconds;
        M0TestKit.Advance(sim, 120);
        SimulationSnapshot later = sim.CaptureSnapshot();
        Assert.Equal(RunStatus.QuotaMet, later.Run.Status);
        Assert.Equal(frozenRemaining, later.Run.TimeRemainingSeconds, precision: 12);
        Assert.Equal(frozenElapsed, later.Run.ElapsedSeconds, precision: 12);
        Assert.Equal(snapshot.Run.EarnedCredits, later.Run.EarnedCredits, precision: 12);
        Assert.True(snapshot.Run.TimeRemainingSeconds > 0.0, "Квота должна быть выполнена до истечения таймера.");
    }

    [Fact]
    public void QuotaMet_NewContractsAreRejected()
    {
        WorldSimulation sim = M0TestKit.NewInStationSystem();
        M0TestKit.RunToQuota(sim);
        SimulationSnapshot closed = sim.CaptureSnapshot();
        int offerIndex = closed.MissionOffers[0].OfferIndex;
        sim.Enqueue(new AcceptMissionCommand(1, 5000, offerIndex));
        sim.Advance(M0TestKit.Dt);
        SimulationSnapshot after = sim.CaptureSnapshot();
        Assert.Null(after.Mission);
        Assert.Equal(RunStatus.QuotaMet, after.Run.Status);
        Assert.Contains(after.Notices, n => n.Code == "mission-accept-denied" && n.Text.Contains("Смена закрыта"));
    }

    [Fact]
    public void TimeWarnings_AppearOnceAt60And10Seconds_ThenTimeExpired()
    {
        WorldSimulation sim = M0TestKit.NewInStationSystem();
        M0TestKit.DockAtStation(sim);
        double elapsed0 = sim.CaptureSnapshot().Run.ElapsedSeconds;
        sim.Advance(840.0);
        SimulationSnapshot at60 = sim.CaptureSnapshot();
        Assert.Equal(RunStatus.Active, at60.Run.Status);
        Assert.Equal(900.0 - elapsed0 - 840.0, at60.Run.TimeRemainingSeconds, precision: 6);
        Assert.InRange(at60.Run.TimeRemainingSeconds, 59.9, 60.0);
        Assert.Equal(1, CountNotices(at60, "run-time-60"));
        Assert.Equal(0, CountNotices(at60, "run-time-10"));

        sim.Advance(50.0);
        SimulationSnapshot at10 = sim.CaptureSnapshot();
        Assert.Equal(RunStatus.Active, at10.Run.Status);
        Assert.Equal(900.0 - elapsed0 - 890.0, at10.Run.TimeRemainingSeconds, precision: 6);
        Assert.InRange(at10.Run.TimeRemainingSeconds, 9.9, 10.0);
        Assert.Equal(1, CountNotices(at10, "run-time-60"));
        Assert.Equal(1, CountNotices(at10, "run-time-10"));
        Assert.NotEmpty(at10.Notices);
        SimulationNotice lastWarning = at10.Notices[at10.Notices.Count - 1];
        Assert.Equal("run-time-10", lastWarning.Code);
        Assert.Equal(NoticeKind.Danger, lastWarning.Kind);

        sim.Advance(10.0);
        SimulationSnapshot expired = sim.CaptureSnapshot();
        Assert.Equal(RunStatus.TimeExpired, expired.Run.Status);
        Assert.Equal(0.0, expired.Run.TimeRemainingSeconds, precision: 12);
        Assert.Equal(900.0, expired.Run.ElapsedSeconds, precision: 6);
        Assert.Equal(1, CountNotices(expired, "run-time-60"));
        Assert.Equal(1, CountNotices(expired, "run-time-10"));
        Assert.Equal(1, CountNotices(expired, "run-time-expired"));
        Assert.Equal("run-time-expired", expired.Notices[expired.Notices.Count - 1].Code);
        Assert.Equal(NoticeKind.Danger, expired.Notices[expired.Notices.Count - 1].Kind);
        Assert.Contains("0 / 2500", expired.Notices[expired.Notices.Count - 1].Text);

        // После закрытия смены таймер не продолжает тикать и контракты не принимаются.
        double remaining = expired.Run.TimeRemainingSeconds;
        M0TestKit.Advance(sim, 60);
        sim.Enqueue(new AcceptMissionCommand(1, 6000, expired.MissionOffers[0].OfferIndex));
        sim.Advance(M0TestKit.Dt);
        SimulationSnapshot after = sim.CaptureSnapshot();
        Assert.Equal(RunStatus.TimeExpired, after.Run.Status);
        Assert.Equal(remaining, after.Run.TimeRemainingSeconds, precision: 12);
        Assert.Null(after.Mission);
    }

    [Fact]
    public void TimeExpired_WithActiveMission_FailsItAndPenalizesReputation()
    {
        WorldSimulation sim = M0TestKit.NewInStationSystem();
        M0TestKit.DockAtStation(sim);
        MissionOffer offer = sim.CaptureSnapshot().MissionOffers[0];
        M0TestKit.Accept(sim, offer);
        int reputationBefore = sim.ReputationFor(offer.Faction);

        sim.Advance(900.0);
        SimulationSnapshot expired = sim.CaptureSnapshot();
        Assert.Null(expired.Mission);
        Assert.Equal(RunStatus.TimeExpired, expired.Run.Status);
        Assert.Equal(1, expired.Run.MissionsFailed);
        Assert.Equal(1, expired.Run.MissionsExpired);
        Assert.Equal(0, expired.Run.MissionsCompleted);
        Assert.Equal(-WorldSimulation.MissionExpiredReputationPenalty, expired.Run.ReputationDelta);
        Assert.Equal(reputationBefore - WorldSimulation.MissionExpiredReputationPenalty, sim.ReputationFor(offer.Faction));
        Assert.Equal(1, CountNotices(expired, "mission-expired"));
        Assert.Equal(1, CountNotices(expired, "run-time-expired"));
        Assert.True(expired.Run.EarnedCredits < WorldSimulation.RunQuotaCredits);
    }

    [Fact]
    public void ShipDestroyed_FailsActiveMissionAndEndsRun()
    {
        (ulong seed, int systemIndex) = M0TestKit.StationWorld();
        var sim = new WorldSimulation(seed);
        sim.SetCurrentSystem(0, systemIndex);
        M0TestKit.DockAtStation(sim);
        SimulationSnapshot board = sim.CaptureSnapshot();
        MissionOffer offer = board.MissionOffers[0];
        int reputationBefore = sim.ReputationFor(offer.Faction);
        M0TestKit.Accept(sim, offer);

        double starRadius = sim.SystemModel.StarRadius;
        V2TestKit.PlaceAt(sim, new Vector3D(starRadius + 0.1, 0.0, 0.0), new Vector3D(-1.0, 0.0, 0.0), 0.02);
        sim.Advance(10.0);

        SimulationSnapshot destroyed = sim.CaptureSnapshot();
        Assert.True(destroyed.Destroyed);
        Assert.Equal(RunStatus.ShipDestroyed, destroyed.Run.Status);
        Assert.Null(destroyed.Mission);
        Assert.Equal(1, destroyed.Run.MissionsFailed);
        Assert.Equal(0, destroyed.Run.MissionsExpired);
        Assert.Equal(0, destroyed.Run.MissionsCompleted);
        Assert.Equal(-WorldSimulation.MissionExpiredReputationPenalty, destroyed.Run.ReputationDelta);
        Assert.Equal(reputationBefore - WorldSimulation.MissionExpiredReputationPenalty, sim.ReputationFor(offer.Faction));
        Assert.Equal(1, CountNotices(destroyed, "mission-failed"));
        Assert.Equal(1, CountNotices(destroyed, "run-ship-destroyed"));
        Assert.Equal("run-ship-destroyed", destroyed.Notices[destroyed.Notices.Count - 1].Code);
        Assert.True(destroyed.Run.TimeRemainingSeconds > 0.0);
    }

    [Fact]
    public void AbandonRun_FailsActiveMission_EndsRunAndAllowsNextRun()
    {
        WorldSimulation sim = M0TestKit.NewInStationSystem();
        M0TestKit.DockAtStation(sim);
        MissionOffer offer = sim.CaptureSnapshot().MissionOffers[0];
        int reputationBefore = sim.ReputationFor(offer.Faction);
        M0TestKit.Accept(sim, offer);

        sim.Enqueue(new AbandonRunCommand(1, 10));
        sim.Advance(M0TestKit.Dt);
        SimulationSnapshot abandoned = sim.CaptureSnapshot();
        Assert.Equal(RunStatus.Abandoned, abandoned.Run.Status);
        Assert.Null(abandoned.Mission);
        Assert.Equal(1, abandoned.Run.MissionsFailed);
        Assert.Equal(1, abandoned.Run.MissionsAbandoned);
        Assert.Equal(0, abandoned.Run.MissionsExpired);
        Assert.Equal(-WorldSimulation.MissionAbandonedReputationPenalty, abandoned.Run.ReputationDelta);
        Assert.Equal(reputationBefore - WorldSimulation.MissionAbandonedReputationPenalty, sim.ReputationFor(offer.Faction));
        Assert.Equal(1, CountNotices(abandoned, "mission-abandoned"));
        Assert.Equal(1, CountNotices(abandoned, "run-abandoned"));

        // Повторный AbandonRun после закрытия смены — отказ без изменения состояния.
        sim.Enqueue(new AbandonRunCommand(1, 11));
        sim.Advance(M0TestKit.Dt);
        Assert.Equal(RunStatus.Abandoned, sim.RunStatus);
        Assert.Equal(1, sim.CaptureSnapshot().Run.MissionsFailed);
        Assert.Equal(1, CountNotices(sim.CaptureSnapshot(), "run-abandon-denied"));

        // «Ещё рейс» доступен после закрытой смены.
        sim.Enqueue(new NextRunCommand(1, 12));
        sim.Advance(M0TestKit.Dt);
        Assert.Equal(RunStatus.Active, sim.RunStatus);
        Assert.Equal(1, sim.RunIndex);
        Assert.Null(sim.ActiveMission);
    }

    [Fact]
    public void TwoRuns_WithDifferentRunIndex_HaveDifferentSeedAndOffers()
    {
        (ulong seed, int systemIndex) = M0TestKit.StationWorld();
        var run0 = new WorldSimulation(seed, runIndex: 0);
        run0.SetCurrentSystem(0, systemIndex);
        var run1 = new WorldSimulation(seed, runIndex: 1);
        run1.SetCurrentSystem(0, systemIndex);
        SimulationSnapshot a = run0.CaptureSnapshot();
        SimulationSnapshot b = run1.CaptureSnapshot();

        Assert.NotEqual(a.Run.RunSeed, b.Run.RunSeed);
        Assert.Equal(a.Run.RunSeed, WorldSimulation.DeriveRunSeed(seed, 0));
        Assert.Equal(b.Run.RunSeed, WorldSimulation.DeriveRunSeed(seed, 1));
        bool differs = a.MissionOffers.Count != b.MissionOffers.Count;
        for (int i = 0; i < a.MissionOffers.Count && !differs; i++)
        {
            differs = a.MissionOffers[i] != b.MissionOffers[i];
        }

        Assert.True(differs, "Разные RunIndex должны давать разные предложения.");
        Assert.Contains("СМЕНА 2", b.Notices[0].Text);
    }

    private static int CountNotices(SimulationSnapshot snapshot, string code)
    {
        int count = 0;
        foreach (SimulationNotice notice in snapshot.Notices)
        {
            if (notice.Code == code)
            {
                count++;
            }
        }

        return count;
    }
}
