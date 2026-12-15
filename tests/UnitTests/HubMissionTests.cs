using System.Linq;
using DarkSpace.Core.Data;
using DarkSpace.Core.Generation;
using DarkSpace.Core.Network;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Simulation.Missions;
using DarkSpace.Core.Simulation.Run;
using DarkSpace.Core.Systems.Orbital;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты старта контракта из 3D-хаба станции (опциональный initialMissionOfferIndex).</summary>
public sealed class HubMissionTests
{
    private static ulong FindWorldWithOffers(out int systemIndex)
    {
        for (ulong seed = 0; seed < 512; seed++)
        {
            GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(seed, 0);
            for (int s = 0; s < galaxy.StarCount; s++)
            {
                StarSystemModel model = StarSystemModel.Create(galaxy, s);
                if (!model.HasStation || model.BodyCount == 0)
                {
                    continue;
                }

                IReadOnlyList<MissionOffer> offers = MissionGenerator.GenerateOffers(seed, 0, s, 0, 0, model);
                if (offers.Count == 3)
                {
                    systemIndex = s;
                    return seed;
                }
            }
        }

        throw new Xunit.Sdk.XunitException("Не найдена система со станцией и контрактами.");
    }

    [Fact]
    public void InitialMission_Null_PreservesDefaultBehaviorAndGoldenCompatibility()
    {
        SimulationSnapshot a = new WorldSimulation(0x51A7UL).CaptureSnapshot();
        SimulationSnapshot b = new WorldSimulation(0x51A7UL, runIndex: 0, initialMissionOfferIndex: null).CaptureSnapshot();
        Assert.Null(a.Mission);
        Assert.Null(b.Mission);
        Assert.Single(a.Notices);
        Assert.Equal(a.Notices, b.Notices);
        Assert.Equal(a.MissionOffers, b.MissionOffers);
        Assert.Equal(MessageCodec.EncodePayload(a), MessageCodec.EncodePayload(b));
        Assert.Equal(SnapshotDigest.Compute(a), SnapshotDigest.Compute(b));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void InitialMission_ValidOffer_IsActiveFromTickZero_Deterministically(int slot)
    {
        SimulationSnapshot reference = new WorldSimulation(0x51A7UL).CaptureSnapshot();
        MissionOffer expected = reference.MissionOffers[slot];

        var first = new WorldSimulation(0x51A7UL, runIndex: 0, initialMissionOfferIndex: expected.OfferIndex);
        SimulationSnapshot snapshot = first.CaptureSnapshot();
        Assert.NotNull(snapshot.Mission);
        Assert.Equal(expected.OfferIndex, snapshot.Mission!.Offer.OfferIndex);
        Assert.Equal(MissionStatus.Accepted, snapshot.Mission.Status);
        Assert.Equal(0.0, snapshot.Mission.AcceptedAtSimTime, 12);
        Assert.Equal(expected.DeadlineSeconds, snapshot.Mission.DeadlineSimTime, 12);
        Assert.Equal(0.0, snapshot.Mission.ProgressSeconds, 12);
        Assert.Equal(expected.TargetBodyIndex, snapshot.TargetBodyIndex);
        Assert.Equal(3, snapshot.MissionOffers.Count);
        Assert.Equal(expected.OfferIndex + 1, snapshot.MissionOffers[0].OfferIndex);
        Assert.Equal(expected.OfferIndex + 2, snapshot.MissionOffers[1].OfferIndex);
        Assert.Equal(expected.OfferIndex + 3, snapshot.MissionOffers[2].OfferIndex);
        Assert.Equal(2, snapshot.Notices.Count);
        Assert.Equal("run-started", snapshot.Notices[0].Code);
        Assert.Equal("mission-accepted", snapshot.Notices[1].Code);
        Assert.Equal(NoticeKind.Success, snapshot.Notices[1].Kind);
        Assert.Contains(expected.TargetPlanetName, snapshot.Notices[1].Text);
        // Контракт принят из хаба до старта полёта: корабль не в доке, но контракт уже Accepted.
        Assert.False(snapshot.DockedStation);
        Assert.Equal(RunStatus.Active, snapshot.Run.Status);
        Assert.Equal(900.0, snapshot.Run.TimeRemainingSeconds, 12);

        var second = new WorldSimulation(0x51A7UL, runIndex: 0, initialMissionOfferIndex: expected.OfferIndex);
        Assert.Equal(MessageCodec.EncodePayload(first.CaptureSnapshot()), MessageCodec.EncodePayload(second.CaptureSnapshot()));
        Assert.Equal(SnapshotDigest.Compute(snapshot), SnapshotDigest.Compute(second.CaptureSnapshot()));

        // На первом тике вне станции контракт переходит в InTransit, как и обычный принятый контракт.
        first.Advance(1.0 / 60.0);
        SimulationSnapshot afterTick = first.CaptureSnapshot();
        Assert.NotNull(afterTick.Mission);
        Assert.Equal(MissionStatus.InTransit, afterTick.Mission!.Status);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(3)]
    [InlineData(9999)]
    [InlineData(int.MaxValue)]
    public void InitialMission_InvalidOffer_IsSafelyDeniedWithoutStateChanges(int badOfferIndex)
    {
        SimulationSnapshot baseline = new WorldSimulation(0x51A7UL).CaptureSnapshot();
        var sim = new WorldSimulation(0x51A7UL, runIndex: 0, initialMissionOfferIndex: badOfferIndex);
        SimulationSnapshot snapshot = sim.CaptureSnapshot();
        Assert.Null(snapshot.Mission);
        Assert.Equal(-1, snapshot.TargetBodyIndex);
        Assert.Equal(baseline.MissionOffers, snapshot.MissionOffers);
        Assert.Equal(2, snapshot.Notices.Count);
        Assert.Equal("run-started", snapshot.Notices[0].Code);
        Assert.Equal("mission-accept-denied", snapshot.Notices[1].Code);
        Assert.Equal(NoticeKind.Warning, snapshot.Notices[1].Kind);
        Assert.Equal("Такого контракта нет на доске.", snapshot.Notices[1].Text);
        Assert.Equal(RunStatus.Active, snapshot.Run.Status);
        sim.Advance(1.0 / 60.0);
        Assert.Null(sim.ActiveMission);
    }

    [Fact]
    public void InitialMission_WithRunIndex_UsesBoardForThatRun()
    {
        SimulationSnapshot board = new WorldSimulation(0x51A7UL, runIndex: 2).CaptureSnapshot();
        MissionOffer offer = board.MissionOffers[1];
        var sim = new WorldSimulation(0x51A7UL, runIndex: 2, initialMissionOfferIndex: offer.OfferIndex);
        SimulationSnapshot snapshot = sim.CaptureSnapshot();
        Assert.Equal(2, snapshot.Run.RunIndex);
        Assert.NotNull(snapshot.Mission);
        Assert.Equal(offer, snapshot.Mission!.Offer);
        Assert.Equal(offer.TargetBodyIndex, snapshot.TargetBodyIndex);
        Assert.Equal(offer.OfferIndex + 1, snapshot.MissionOffers[0].OfferIndex);
    }

    [Fact]
    public void InitialMission_FromHub_CanBeCompletedThroughNormalFlightFlow()
    {
        ulong worldSeed = 0x51A7UL;
        SimulationSnapshot board = new WorldSimulation(worldSeed).CaptureSnapshot();
        MissionOffer offer = board.MissionOffers[0];
        var sim = new WorldSimulation(worldSeed, initialMissionOfferIndex: offer.OfferIndex);
        Assert.Equal(MissionStatus.Accepted, sim.ActiveMission!.Status);
        M0TestKit.Advance(sim, 1);
        Assert.Equal(MissionStatus.InTransit, sim.ActiveMission!.Status);
        // Завершение через обычную посадку/стыковку (телепорт-хелперы только задают позицию).
        if (offer.Type == MissionType.Survey)
        {
            StarSystemModel model = sim.SystemModel;
            Vector3D bodyPosition = model.BodyPosition(offer.TargetBodyIndex, sim.SimTime);
            Vector3D normal = V2TestKit.PlanetNormalApproach(
                sim,
                offer.TargetBodyIndex,
                clearance: 10.0 * model.BodyRadius(offer.TargetBodyIndex)).Nose * -1.0;
            sim.InitializeShip(bodyPosition + (normal * (11.0 * model.BodyRadius(offer.TargetBodyIndex))), Vector3D.Zero);
            M0TestKit.Advance(sim, 181);
            Assert.Equal(MissionStatus.ReadyToReport, sim.ActiveMission!.Status);
        }
        else
        {
            M0TestKit.LandOnBody(sim, offer.TargetBodyIndex);
            Assert.Equal(MissionStatus.ReadyToReport, sim.ActiveMission!.Status);
        }

        M0TestKit.DockAtStation(sim);
        SimulationSnapshot completed = sim.CaptureSnapshot();
        Assert.Null(completed.Mission);
        Assert.Equal(1, completed.Run.MissionsCompleted);
        Assert.Equal(offer.RewardCredits, completed.Run.EarnedCredits, precision: 9);
    }

    [Fact]
    public void GameServer_InitialMissionOffer_ShowsActiveMissionFromTickZero_AndValidatesAgainstBoard()
    {
        // Для сервера берём мир, где стартовая система 0 со станцией и тремя контрактами.
        ulong seed0 = 0;
        bool found = false;
        for (ulong s = 0; s < 512 && !found; s++)
        {
            StarSystemModel m0 = StarSystemModel.Create(GalaxyGenerator.GenerateGalaxy(s, 0), 0);
            if (m0.HasStation && MissionGenerator.GenerateOffers(s, 0, 0, 0, 0, m0).Count == 3)
            {
                seed0 = s;
                found = true;
            }
        }

        Assert.True(found);
        IReadOnlyList<MissionOffer> offers = MissionGenerator.GenerateOffers(seed0, 0, 0, 0, 0, StarSystemModel.Create(GalaxyGenerator.GenerateGalaxy(seed0, 0), 0));
        var defaultServer = new GameServer(seed0);
        Assert.Null(defaultServer.CurrentSnapshot.Mission);

        var server = new GameServer(seed0, runIndex: 0, initialMissionOfferIndex: offers[0].OfferIndex);
        SimulationSnapshot initial = server.CurrentSnapshot;
        Assert.NotNull(initial.Mission);
        Assert.Equal(offers[0].OfferIndex, initial.Mission!.Offer.OfferIndex);
        Assert.Equal(offers[0].TargetBodyIndex, initial.TargetBodyIndex);
        Assert.Equal(offers[0].OfferIndex + 1, initial.MissionOffers[0].OfferIndex);

        var invalidServer = new GameServer(seed0, runIndex: 0, initialMissionOfferIndex: 777);
        Assert.Null(invalidServer.CurrentSnapshot.Mission);
        Assert.Contains(invalidServer.CurrentSnapshot.Notices, n => n.Code == "mission-accept-denied");

        // Через loopback сервер рассылает снимок с активным контрактом сразу при подключении.
        LoopbackTransport.CreatePair(out LoopbackTransport clientTransport, out LoopbackTransport serverTransport);
        var client = new GameClient(clientTransport);
        server.AddConnection(1, serverTransport);
        Assert.NotNull(client.Latest);
        Assert.Equal(offers[0].OfferIndex, client.Latest!.Mission?.Offer.OfferIndex);
        server.Step(1.0 / 30.0);
        Assert.NotNull(client.Latest);
        Assert.Equal(offers[0].OfferIndex, client.Latest!.Mission?.Offer.OfferIndex);
        Assert.Equal(MissionStatus.InTransit, client.Latest.Mission!.Status);
    }
}
