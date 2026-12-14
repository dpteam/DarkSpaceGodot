using DarkSpace.Core.Data;
using DarkSpace.Core.Generation;
using DarkSpace.Core.Network;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Simulation.Missions;
using DarkSpace.Core.Simulation.Run;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Physics;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты жизненного цикла смены «Смена»: инициализация, таймер, отказ, «Ещё рейс».</summary>
public sealed class RunLifecycleTests
{
    [Fact]
    public void InitialSnapshot_HasActiveRunAndGameplayDefaults()
    {
        (ulong seed, int systemIndex) = M0TestKit.StationWorld();
        var sim = new WorldSimulation(seed);
        sim.SetCurrentSystem(0, systemIndex);
        SimulationSnapshot snapshot = sim.CaptureSnapshot();

        Assert.Equal(0, sim.RunIndex);
        Assert.Equal(0, snapshot.Run.RunIndex);
        Assert.Equal(WorldSimulation.DeriveRunSeed(seed, 0), sim.RunSeed);
        Assert.Equal(sim.RunSeed, snapshot.Run.RunSeed);
        Assert.Equal(RunStatus.Active, snapshot.Run.Status);
        Assert.Equal(900.0, snapshot.Run.TimeLimitSeconds, precision: 12);
        Assert.Equal(900.0, snapshot.Run.TimeRemainingSeconds, precision: 12);
        Assert.Equal(0.0, snapshot.Run.ElapsedSeconds, precision: 12);
        Assert.Equal(2500.0, snapshot.Run.QuotaCredits, precision: 12);
        Assert.Equal(0.0, snapshot.Run.EarnedCredits, precision: 12);
        Assert.Equal(0.0, snapshot.Run.MissionRewardCredits, precision: 12);
        Assert.Equal(0.0, snapshot.Run.TradeProfitCredits, precision: 12);
        Assert.Equal(0.0, snapshot.Run.RefuelSpentCredits, precision: 12);
        Assert.Equal(0, snapshot.Run.MissionsCompleted);
        Assert.Equal(0, snapshot.Run.MissionsFailed);
        Assert.Equal(0, snapshot.Run.MissionsExpired);
        Assert.Equal(0, snapshot.Run.MissionsAbandoned);
        Assert.Equal(0, snapshot.Run.ReputationDelta);
        Assert.Equal(sim.Faction, snapshot.Run.Faction);
        Assert.Equal(RunRank.TitleFor(0), snapshot.Run.RankTitle);
        Assert.Null(snapshot.Mission);
        Assert.Equal(3, snapshot.MissionOffers.Count);
        Assert.Equal(WorldSimulation.TradeCargoCapacity, snapshot.TradeCargoCapacity);
        Assert.Equal(50, snapshot.TradeCargoCapacity);
        Assert.Equal(4, snapshot.Reputation.Count);
        Assert.All(snapshot.Reputation.Values, value => Assert.Equal(0, value));
        Assert.NotEmpty(snapshot.Notices);
        Assert.Equal(1, snapshot.Notices[0].Id);
        Assert.Equal(NoticeKind.Info, snapshot.Notices[0].Kind);
        Assert.Equal("run-started", snapshot.Notices[0].Code);
        Assert.Contains("СМЕНА 1 ОТКРЫТА", snapshot.Notices[0].Text);
        Assert.Contains("2500", snapshot.Notices[0].Text);
        Assert.Contains("15:00", snapshot.Notices[0].Text);
    }

    [Fact]
    public void Constructor_WithRunIndex_DerivesSeedAndOffers_AndRejectsNegative()
    {
        (ulong seed, int systemIndex) = M0TestKit.StationWorld();
        var sim = new WorldSimulation(seed, runIndex: 3);
        sim.SetCurrentSystem(0, systemIndex);
        Assert.Equal(3, sim.RunIndex);
        Assert.Equal(WorldSimulation.DeriveRunSeed(seed, 3), sim.RunSeed);
        Assert.NotEqual(WorldSimulation.DeriveRunSeed(seed, 0), sim.RunSeed);

        StarSystemModel model = StarSystemModel.Create(GalaxyGenerator.GenerateGalaxy(seed, 0), systemIndex);
        IReadOnlyList<MissionOffer> expected = MissionGenerator.GenerateOffers(seed, 0, systemIndex, 3, 0, model);
        Assert.Equal(expected, sim.CaptureSnapshot().MissionOffers);
        Assert.Throws<ArgumentOutOfRangeException>(() => new WorldSimulation(seed, runIndex: -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => WorldSimulation.DeriveRunSeed(seed, -1));
    }

    [Fact]
    public void Advance_Docked_CountsDownRunTimerDeterministically()
    {
        WorldSimulation sim = M0TestKit.NewInStationSystem();
        M0TestKit.DockAtStation(sim);
        SimulationSnapshot before = sim.CaptureSnapshot();
        M0TestKit.Advance(sim, 60);
        SimulationSnapshot snapshot = sim.CaptureSnapshot();
        Assert.Equal(RunStatus.Active, snapshot.Run.Status);
        Assert.Equal(
            900.0 - before.Run.ElapsedSeconds - 1.0,
            snapshot.Run.TimeRemainingSeconds,
            precision: 6);
        Assert.Equal(before.Run.ElapsedSeconds + 1.0, snapshot.Run.ElapsedSeconds, precision: 6);
        Assert.Equal(snapshot.SimTime, snapshot.Run.ElapsedSeconds, precision: 9);
    }

    [Fact]
    public void NextRun_WhileActive_IsRejectedWithNotice()
    {
        WorldSimulation sim = M0TestKit.NewInStationSystem();
        M0TestKit.DockAtStation(sim);
        sim.Enqueue(new NextRunCommand(1, 0));
        sim.Advance(M0TestKit.Dt);
        SimulationSnapshot snapshot = sim.CaptureSnapshot();
        Assert.Equal(0, snapshot.Run.RunIndex);
        Assert.Equal(RunStatus.Active, snapshot.Run.Status);
        Assert.Contains(snapshot.Notices, n => n.Code == "next-run-denied");
    }

    [Fact]
    public void NextRun_AfterClosedRun_ResetsRunCreditsFuelCargoAndShip_WithNewOffers()
    {
        WorldSimulation sim = M0TestKit.NewInStationSystem();
        M0TestKit.DockAtStation(sim);
        int commodityId = sim.SystemModel.Market.Stock(0) > 0 ? 0 : 3;
        int buyQuantity = Math.Min(2, sim.SystemModel.Market.Stock(commodityId));
        if (buyQuantity > 0)
        {
            sim.Enqueue(new BuyCommodityCommand(1, 100, commodityId, buyQuantity));
            sim.Advance(M0TestKit.Dt);
        }

        MissionOffer offer = sim.CaptureSnapshot().MissionOffers[0];
        M0TestKit.Accept(sim, offer);
        sim.Enqueue(new AbandonRunCommand(1, 101));
        sim.Advance(M0TestKit.Dt);
        SimulationSnapshot ended = sim.CaptureSnapshot();
        Assert.Equal(RunStatus.Abandoned, ended.Run.Status);
        Assert.Null(ended.Mission);
        Assert.Equal(1, ended.Run.MissionsFailed);
        Assert.Equal(1, ended.Run.MissionsAbandoned);
        long lastNoticeBeforeNext = ended.Notices[ended.Notices.Count - 1].Id;
        ulong seed = sim.WorldSeed;
        int galaxyIndex = sim.GalaxyIndex;
        int systemIndex = sim.SystemIndex;
        IReadOnlyList<MissionOffer> oldOffers = ended.MissionOffers;

        sim.Enqueue(new NextRunCommand(1, 102));
        sim.Advance(M0TestKit.Dt);

        SimulationSnapshot next = sim.CaptureSnapshot();
        Assert.Equal(1, sim.RunIndex);
        Assert.Equal(1, next.Run.RunIndex);
        Assert.Equal(WorldSimulation.DeriveRunSeed(seed, 1), sim.RunSeed);
        Assert.NotEqual(ended.Run.RunSeed, next.Run.RunSeed);
        Assert.Equal(RunStatus.Active, next.Run.Status);
        // Тик, в котором применена команда NextRunCommand, уже идёт как первый тик новой смены.
        Assert.Equal(900.0 - M0TestKit.Dt, next.Run.TimeRemainingSeconds, precision: 9);
        Assert.Equal(M0TestKit.Dt, next.Run.ElapsedSeconds, precision: 9);
        Assert.Equal(0.0, next.Run.EarnedCredits, precision: 12);
        Assert.Equal(0.0, next.Run.MissionRewardCredits, precision: 12);
        Assert.Equal(0.0, next.Run.TradeProfitCredits, precision: 12);
        Assert.Equal(0.0, next.Run.RefuelSpentCredits, precision: 12);
        Assert.Equal(0, next.Run.MissionsCompleted);
        Assert.Equal(0, next.Run.MissionsFailed);
        Assert.Equal(0, next.Run.MissionsExpired);
        Assert.Equal(0, next.Run.MissionsAbandoned);
        Assert.Equal(0, next.Run.ReputationDelta);
        Assert.Equal(RunRank.TitleFor(0), next.Run.RankTitle);

        Assert.Equal(WorldSimulation.StartingCredits, next.Credits, precision: 9);
        Assert.Equal(sim.MaxFuel, next.Fuel, precision: 12);
        Assert.Empty(next.TradeCargo);
        Assert.Empty(next.Cargo);
        Assert.False(next.Destroyed);
        Assert.False(next.DockedStation);
        Assert.Equal(-1, next.TargetBodyIndex);
        Assert.Equal(-1, next.DockedBodyIndex);
        Assert.Equal(LandingPhase.None, next.Landing.Phase);
        Assert.Equal(seed, next.WorldSeed);
        Assert.Equal(galaxyIndex, next.GalaxyIndex);
        Assert.Equal(systemIndex, next.SystemIndex);
        Assert.Null(next.Mission);
        Assert.Equal(3, next.MissionOffers.Count);
        for (int slot = 0; slot < next.MissionOffers.Count; slot++)
        {
            Assert.Equal(slot, next.MissionOffers[slot].OfferIndex);
        }

        // Доска регенерирована под runIndex=1 (отличается от старой хотя бы одним предложением).
        bool offersDiffer = oldOffers.Count != next.MissionOffers.Count;
        for (int i = 0; i < oldOffers.Count && !offersDiffer; i++)
        {
            offersDiffer = oldOffers[i] != next.MissionOffers[i];
        }

        Assert.True(offersDiffer);

        // Уведомления очищены и начинаются с нового брифинга, Id остаётся монотонным.
        Assert.Equal("run-started", next.Notices[0].Code);
        Assert.Contains("СМЕНА 2", next.Notices[0].Text);
        Assert.True(next.Notices[0].Id > lastNoticeBeforeNext);
        Assert.DoesNotContain(next.Notices, n => n.Code == "run-abandoned");

        // Репутация мира сохраняется между сменами, но ReputationDelta новой смены = 0.
        Assert.Equal(-WorldSimulation.MissionAbandonedReputationPenalty, next.Reputation[sim.Faction]);
        Assert.Equal(0, next.Run.ReputationDelta);
    }

    [Fact]
    public void NextRun_AfterShipDestroyed_RestoresShipAndRun()
    {
        (ulong seed, int systemIndex) = M0TestKit.StationWorld();
        var sim = new WorldSimulation(seed);
        sim.SetCurrentSystem(0, systemIndex);
        double starRadius = sim.SystemModel.StarRadius;
        V2TestKit.PlaceAt(sim, new Vector3D(starRadius + 0.1, 0.0, 0.0), new Vector3D(-1.0, 0.0, 0.0), 0.02);
        sim.Advance(10.0);
        Assert.True(sim.Destroyed);
        Assert.Equal(RunStatus.ShipDestroyed, sim.RunStatus);

        sim.Enqueue(new NextRunCommand(1, 0));
        sim.Advance(M0TestKit.Dt);
        SimulationSnapshot next = sim.CaptureSnapshot();
        Assert.False(next.Destroyed);
        Assert.Equal(RunStatus.Active, next.Run.Status);
        Assert.Equal(1, next.Run.RunIndex);
        Assert.Equal(WorldSimulation.StartingCredits, next.Credits, precision: 9);
        Assert.Equal(sim.MaxFuel, next.Fuel, precision: 12);
        Assert.Equal(LandingPhase.None, next.Landing.Phase);
    }

    [Fact]
    public void TwoSimulations_SameRunScript_ProduceIdenticalSnapshotsAndDigest()
    {
        SimulationSnapshot a = RunScript();
        SimulationSnapshot b = RunScript();
        Assert.Equal(MessageCodec.EncodePayload(a), MessageCodec.EncodePayload(b));
        Assert.Equal(SnapshotDigest.Compute(a), SnapshotDigest.Compute(b));
        Assert.Equal(RunStatus.Active, a.Run.Status);
        Assert.Equal(1, a.Run.RunIndex);
        Assert.Equal(0.0, a.Run.EarnedCredits, precision: 9);
        Assert.NotEmpty(a.Notices);
        Assert.Equal("run-started", a.Notices[0].Code);
    }

    private static SimulationSnapshot RunScript()
    {
        WorldSimulation sim = M0TestKit.NewInStationSystem();
        M0TestKit.DockAtStation(sim);
        M0TestKit.RunToQuota(sim);
        sim.Enqueue(new NextRunCommand(1, 999));
        sim.Advance(M0TestKit.Dt);
        return sim.CaptureSnapshot();
    }
}
