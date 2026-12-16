using DarkSpace.Core.Data;
using DarkSpace.Core.Network;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Simulation.Missions;
using DarkSpace.Core.Simulation.Run;
using DarkSpace.Core.Systems.Economy;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Physics;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты полного жизненного цикла контрактов: принятие, прогресс по типам, сдача, провал, отказ.</summary>
public sealed class MissionFlowTests
{
    private static MissionOffer FindOffer(SimulationSnapshot snapshot, MissionType type)
    {
        foreach (MissionOffer offer in snapshot.MissionOffers)
        {
            if (offer.Type == type)
            {
                return offer;
            }
        }

        throw new Xunit.Sdk.XunitException($"На доске нет контракта типа {type}.");
    }

    private static void PlaceInSurveyZone(WorldSimulation sim, int bodyIndex)
    {
        StarSystemModel model = sim.SystemModel;
        Vector3D bodyPosition = model.BodyPosition(bodyIndex, sim.SimTime);
        Vector3D normal = V2TestKit.PlanetNormalApproach(
            sim,
            bodyIndex,
            clearance: 10.0 * model.BodyRadius(bodyIndex)).Nose * -1.0;
        Vector3D start = bodyPosition + (normal * (11.0 * model.BodyRadius(bodyIndex)));
        sim.InitializeShip(start, Vector3D.Zero);
    }

    private static bool HasNotice(SimulationSnapshot snapshot, string code)
    {
        foreach (SimulationNotice notice in snapshot.Notices)
        {
            if (notice.Code == code)
            {
                return true;
            }
        }

        return false;
    }

    [Fact]
    public void AcceptMission_Docked_AssignsTargetAdvancesBoardAndSetsAccepted()
    {
        WorldSimulation sim = M0TestKit.NewInStationSystem();
        M0TestKit.DockAtStation(sim);
        SimulationSnapshot before = sim.CaptureSnapshot();
        MissionOffer chosen = before.MissionOffers[0];

        MissionState mission = M0TestKit.Accept(sim, chosen);

        Assert.Equal(MissionStatus.Accepted, mission.Status);
        Assert.Equal(before.SimTime, mission.AcceptedAtSimTime, precision: 9);
        Assert.Equal(before.SimTime + chosen.DeadlineSeconds, mission.DeadlineSimTime, precision: 9);
        Assert.Equal(0.0, mission.ProgressSeconds, precision: 12);
        Assert.Equal(chosen.TargetBodyIndex, sim.CaptureSnapshot().TargetBodyIndex);

        SimulationSnapshot after = sim.CaptureSnapshot();
        Assert.Equal(3, after.MissionOffers.Count);
        Assert.Equal(chosen.OfferIndex + 1, after.MissionOffers[0].OfferIndex);
        Assert.Equal(chosen.OfferIndex + 2, after.MissionOffers[1].OfferIndex);
        Assert.Equal(chosen.OfferIndex + 3, after.MissionOffers[2].OfferIndex);
        foreach (MissionOffer offer in after.MissionOffers)
        {
            Assert.NotEqual(chosen.OfferIndex, offer.OfferIndex);
        }

        Assert.True(HasNotice(after, "mission-accepted"));
        Assert.Equal(chosen.OfferIndex, after.Mission!.Offer.OfferIndex);
    }

    [Fact]
    public void AcceptMission_NotDockedOrInvalidOrSecond_IsRejectedWithNotice()
    {
        WorldSimulation sim = M0TestKit.NewInStationSystem();
        MissionOffer offer = sim.CaptureSnapshot().MissionOffers[0];

        // Не на станции.
        sim.Enqueue(new AcceptMissionCommand(1, 0, offer.OfferIndex));
        sim.Advance(M0TestKit.Dt);
        Assert.Null(sim.ActiveMission);
        Assert.Contains(sim.CaptureSnapshot().Notices, n => n.Code == "mission-accept-denied" && n.Text.Contains("станции"));

        // На станции, но неверный индекс.
        M0TestKit.DockAtStation(sim);
        sim.Enqueue(new AcceptMissionCommand(1, 1, 9999));
        sim.Advance(M0TestKit.Dt);
        Assert.Null(sim.ActiveMission);
        Assert.Contains(sim.CaptureSnapshot().Notices, n => n.Code == "mission-accept-denied");

        // Успешное принятие и отказ во втором активном контракте.
        SimulationSnapshot board = sim.CaptureSnapshot();
        MissionOffer first = board.MissionOffers[0];
        M0TestKit.Accept(sim, first);
        int nextIndex = sim.CaptureSnapshot().MissionOffers[0].OfferIndex;
        SimulationSnapshot beforeSecond = sim.CaptureSnapshot();
        sim.Enqueue(new AcceptMissionCommand(1, 2, nextIndex));
        sim.Advance(M0TestKit.Dt);
        SimulationSnapshot afterSecond = sim.CaptureSnapshot();
        Assert.Equal(first.OfferIndex, afterSecond.Mission!.Offer.OfferIndex);
        Assert.Equal(beforeSecond.MissionOffers.Count, afterSecond.MissionOffers.Count);
        Assert.Equal(nextIndex, afterSecond.MissionOffers[0].OfferIndex);
        Assert.Contains(afterSecond.Notices, n => n.Code == "mission-accept-denied" && n.Text.Contains("уже активен"));
    }

    [Fact]
    public void Undock_AfterStationDock_ThrustForward_ClearsStationSafely()
    {
        WorldSimulation sim = M0TestKit.NewInStationSystem();
        M0TestKit.DockAtStation(sim);
        Vector3D stationPosition = sim.SystemModel.StationPosition(sim.SimTime);
        double distanceBefore = sim.SystemModel.DistanceToStation(sim.CaptureSnapshot().Position, sim.SimTime);

        sim.Enqueue(new MoveCommand(1, 1, 1.0, 0.0, 0.0));
        M0TestKit.Advance(sim, 60);
        SimulationSnapshot after = sim.CaptureSnapshot();
        Assert.False(after.DockedStation);
        Assert.False(after.Destroyed);
        double distanceAfter = sim.SystemModel.DistanceToStation(after.Position, after.SimTime);
        Assert.True(distanceAfter > distanceBefore, "Корабль должен отойти от станции, а не врезаться в неё.");
        Assert.True(distanceAfter > sim.SystemModel.StationRadius * 2.0);
    }

    [Fact]
    public void AcceptedMission_BecomesInTransit_WhenShipLeavesStation()
    {
        WorldSimulation sim = M0TestKit.NewInStationSystem();
        M0TestKit.DockAtStation(sim);
        M0TestKit.Accept(sim, sim.CaptureSnapshot().MissionOffers[0]);

        M0TestKit.Advance(sim, 5);
        Assert.Equal(MissionStatus.Accepted, sim.ActiveMission!.Status);

        sim.InitializeShip(WorldSimulation.ShipSpawn, Vector3D.Zero);
        sim.Advance(M0TestKit.Dt);
        Assert.Equal(MissionStatus.InTransit, sim.ActiveMission!.Status);
    }

    [Fact]
    public void Delivery_CompleteFlow_PaysOnceAndUpdatesReputation()
    {
        WorldSimulation sim = M0TestKit.NewInStationSystem();
        M0TestKit.DockAtStation(sim);
        MissionOffer offer = FindOffer(sim.CaptureSnapshot(), MissionType.Delivery);
        int reputationBefore = sim.ReputationFor(offer.Faction);
        double creditsBefore = sim.Credits;

        MissionState mission = M0TestKit.Accept(sim, offer);
        M0TestKit.LandOnBody(sim, offer.TargetBodyIndex);

        SimulationSnapshot landed = sim.CaptureSnapshot();
        Assert.Equal(MissionStatus.ReadyToReport, landed.Mission!.Status);
        Assert.Contains(landed.Notices, n => n.Code == "mission-ready" && n.Text.Contains("Груз доставлен"));
        Assert.Equal(creditsBefore, landed.Credits, precision: 9);

        // Выплата происходит только при стыковке со станцией.
        M0TestKit.DockAtStation(sim);
        SimulationSnapshot completed = sim.CaptureSnapshot();
        Assert.Null(completed.Mission);
        Assert.Equal(RunStatus.Active, completed.Run.Status);
        Assert.Equal(creditsBefore + offer.RewardCredits, completed.Credits, precision: 9);
        Assert.Equal(offer.RewardCredits, completed.Run.EarnedCredits, precision: 9);
        Assert.Equal(offer.RewardCredits, completed.Run.MissionRewardCredits, precision: 9);
        Assert.Equal(1, completed.Run.MissionsCompleted);
        Assert.Equal(0, completed.Run.MissionsFailed);
        Assert.Equal(reputationBefore + offer.RewardReputation, sim.ReputationFor(offer.Faction));
        Assert.Equal(offer.RewardReputation, completed.Run.ReputationDelta);
        Assert.Equal(sim.ReputationFor(offer.Faction), completed.Reputation[offer.Faction]);
        Assert.Contains(completed.Notices, n => n.Code == "mission-completed");
        Assert.Equal(mission.Offer.OfferIndex, offer.OfferIndex);

        // Повторная стыковка/повторная команда не платит второй раз.
        string payloadBeforeRetry = MessageCodec.EncodePayload(completed);
        sim.Enqueue(new DockStationCommand(1, 100));
        sim.Advance(M0TestKit.Dt);
        sim.InitializeShip(WorldSimulation.ShipSpawn, Vector3D.Zero);
        sim.Advance(M0TestKit.Dt);
        M0TestKit.DockAtStation(sim);
        SimulationSnapshot afterRetry = sim.CaptureSnapshot();
        Assert.Equal(creditsBefore + offer.RewardCredits, afterRetry.Credits, precision: 9);
        Assert.Equal(1, afterRetry.Run.MissionsCompleted);
        Assert.Equal(offer.RewardCredits, afterRetry.Run.MissionRewardCredits, precision: 9);
        Assert.NotEqual(payloadBeforeRetry, MessageCodec.EncodePayload(afterRetry));
    }

    [Fact]
    public void Supply_WithoutCargo_LandsButStaysInTransit_WithNotice()
    {
        WorldSimulation sim = M0TestKit.NewInStationSystem();
        M0TestKit.DockAtStation(sim);
        MissionOffer offer = FindOffer(sim.CaptureSnapshot(), MissionType.Supply);
        M0TestKit.Accept(sim, offer);

        M0TestKit.LandOnBody(sim, offer.TargetBodyIndex);
        SimulationSnapshot landed = sim.CaptureSnapshot();
        Assert.NotNull(landed.Mission);
        Assert.Equal(MissionStatus.InTransit, landed.Mission!.Status);
        Assert.Contains(landed.Notices, n => n.Code == "mission-supply-short");
        Assert.Empty(landed.TradeCargo);
        Assert.Equal(0.0, landed.Run.EarnedCredits, precision: 9);
        Assert.Equal(0, landed.Run.MissionsCompleted);
    }

    [Fact]
    public void Supply_WithCargo_ConsumesCommodityAndPays()
    {
        WorldSimulation sim = M0TestKit.NewInStationSystem();
        M0TestKit.DockAtStation(sim);
        MissionOffer offer = FindOffer(sim.CaptureSnapshot(), MissionType.Supply);
        double creditsBefore = sim.Credits;
        int unitPrice = sim.SystemModel.Market.BuyPrice(offer.CommodityId);
        long expectedCost = (long)unitPrice * offer.Quantity;

        M0TestKit.Accept(sim, offer);
        sim.Enqueue(new BuyCommodityCommand(1, 10, offer.CommodityId, offer.Quantity));
        sim.Advance(M0TestKit.Dt);
        SimulationSnapshot afterBuy = sim.CaptureSnapshot();
        Assert.Equal(offer.Quantity, afterBuy.TradeCargo.GetValueOrDefault(offer.CommodityId));
        Assert.Equal(creditsBefore - expectedCost, afterBuy.Credits, precision: 9);
        Assert.Equal(-expectedCost, afterBuy.Run.TradeProfitCredits, precision: 9);

        M0TestKit.LandOnBody(sim, offer.TargetBodyIndex);
        SimulationSnapshot landed = sim.CaptureSnapshot();
        Assert.Equal(MissionStatus.ReadyToReport, landed.Mission!.Status);
        Assert.Equal(0, landed.TradeCargo.GetValueOrDefault(offer.CommodityId));
        Assert.Contains(landed.Notices, n => n.Code == "mission-ready" && n.Text.Contains("Груз сдан"));

        M0TestKit.DockAtStation(sim);
        SimulationSnapshot completed = sim.CaptureSnapshot();
        Assert.Null(completed.Mission);
        Assert.Equal(1, completed.Run.MissionsCompleted);
        Assert.Equal(offer.RewardCredits, completed.Run.EarnedCredits, precision: 9);
        Assert.Equal(creditsBefore - expectedCost + offer.RewardCredits, completed.Credits, precision: 9);
        Assert.Equal(offer.RewardReputation, sim.ReputationFor(offer.Faction));
        Assert.Equal(offer.RewardReputation, completed.Run.ReputationDelta);
    }

    [Fact]
    public void Supply_KeepsOtherCargo_AndDeductsOnlyContractQuantity()
    {
        WorldSimulation sim = M0TestKit.NewInStationSystem();
        M0TestKit.DockAtStation(sim);
        MissionOffer offer = FindOffer(sim.CaptureSnapshot(), MissionType.Supply);
        M0TestKit.Accept(sim, offer);

        // Покупаем ровно контрактное количество и ещё один другой товар (если есть место и деньги).
        int other = offer.CommodityId == 0 ? 1 : 0;
        int otherStock = sim.SystemModel.Market.Stock(other);
        if (otherStock > 0 && offer.Quantity < WorldSimulation.TradeCargoCapacity)
        {
            sim.Enqueue(new BuyCommodityCommand(1, 20, other, 1));
        }

        sim.Enqueue(new BuyCommodityCommand(1, 21, offer.CommodityId, offer.Quantity));
        sim.Advance(M0TestKit.Dt);
        int otherOwned = sim.CaptureSnapshot().TradeCargo.GetValueOrDefault(other);
        M0TestKit.LandOnBody(sim, offer.TargetBodyIndex);
        SimulationSnapshot landed = sim.CaptureSnapshot();
        Assert.Equal(MissionStatus.ReadyToReport, landed.Mission!.Status);
        Assert.Equal(0, landed.TradeCargo.GetValueOrDefault(offer.CommodityId));
        Assert.Equal(otherOwned, landed.TradeCargo.GetValueOrDefault(other));
    }

    [Fact]
    public void Survey_AccumulatesInZone_PausesOutside_AndCompletes()
    {
        WorldSimulation sim = M0TestKit.NewInStationSystem();
        M0TestKit.DockAtStation(sim);
        MissionOffer offer = FindOffer(sim.CaptureSnapshot(), MissionType.Survey);
        Assert.Equal(WorldSimulation.SurveyHoldSeconds, offer.HoldSeconds);
        M0TestKit.Accept(sim, offer);

        PlaceInSurveyZone(sim, offer.TargetBodyIndex);
        M0TestKit.Advance(sim, 61);
        SimulationSnapshot partial = sim.CaptureSnapshot();
        Assert.NotNull(partial.Mission);
        Assert.Equal(MissionStatus.InTransit, partial.Mission!.Status);
        Assert.InRange(partial.Mission.ProgressSeconds, 0.9, 1.1);

        // Вне зоны прогресс не растёт.
        sim.InitializeShip(WorldSimulation.ShipSpawn, Vector3D.Zero);
        M0TestKit.Advance(sim, 61);
        double progressPaused = sim.ActiveMission!.ProgressSeconds;
        Assert.Equal(partial.Mission.ProgressSeconds, progressPaused, precision: 6);
        Assert.Equal(MissionStatus.InTransit, sim.ActiveMission!.Status);

        // Возврат в зону: суммарный прогресс до 3 с → ReadyToReport.
        PlaceInSurveyZone(sim, offer.TargetBodyIndex);
        M0TestKit.Advance(sim, 121);
        SimulationSnapshot ready = sim.CaptureSnapshot();
        Assert.Equal(MissionStatus.ReadyToReport, ready.Mission!.Status);
        Assert.Equal(WorldSimulation.SurveyHoldSeconds, ready.Mission.ProgressSeconds, precision: 6);
        Assert.Contains(ready.Notices, n => n.Code == "mission-ready" && n.Text.Contains("Данные сняты"));

        M0TestKit.DockAtStation(sim);
        SimulationSnapshot completed = sim.CaptureSnapshot();
        Assert.Null(completed.Mission);
        Assert.Equal(1, completed.Run.MissionsCompleted);
        Assert.Equal(offer.RewardCredits, completed.Run.EarnedCredits, precision: 9);
        Assert.Equal(offer.RewardReputation, completed.Run.ReputationDelta);
    }

    [Fact]
    public void Survey_LandingOnTarget_CompletesImmediately()
    {
        WorldSimulation sim = M0TestKit.NewInStationSystem();
        M0TestKit.DockAtStation(sim);
        MissionOffer offer = FindOffer(sim.CaptureSnapshot(), MissionType.Survey);
        M0TestKit.Accept(sim, offer);

        M0TestKit.LandOnBody(sim, offer.TargetBodyIndex);
        SimulationSnapshot landed = sim.CaptureSnapshot();
        Assert.Equal(MissionStatus.ReadyToReport, landed.Mission!.Status);
        Assert.Equal(offer.HoldSeconds, landed.Mission.ProgressSeconds, precision: 9);
        Assert.Contains(landed.Notices, n => n.Code == "mission-ready");

        // Взлёт и возврат на станцию.
        sim.Enqueue(new TakeOffCommand(1, 500));
        M0TestKit.Advance(sim, 240);
        M0TestKit.DockAtStation(sim);
        SimulationSnapshot completed = sim.CaptureSnapshot();
        Assert.Null(completed.Mission);
        Assert.Equal(1, completed.Run.MissionsCompleted);
    }

    [Fact]
    public void Survey_LandingWithInsufficientFuel_IsNotRequiredToComplete()
    {
        // Разведка завершается удержанием в зоне и без посадки/взлёта (traverse fuel irrelevant).
        WorldSimulation sim = M0TestKit.NewInStationSystem();
        M0TestKit.DockAtStation(sim);
        MissionOffer offer = FindOffer(sim.CaptureSnapshot(), MissionType.Survey);
        M0TestKit.Accept(sim, offer);
        PlaceInSurveyZone(sim, offer.TargetBodyIndex);
        double fuelBefore = sim.Fuel;
        M0TestKit.Advance(sim, 185);
        Assert.Equal(MissionStatus.ReadyToReport, sim.ActiveMission!.Status);
        Assert.Equal(fuelBefore, sim.Fuel, precision: 9);
    }

    [Fact]
    public void MissionDeadlineSoon_EmitsSingleWarningWithRemainingTime()
    {
        WorldSimulation sim = M0TestKit.NewInStationSystem();
        M0TestKit.DockAtStation(sim);
        MissionOffer offer = FindOffer(sim.CaptureSnapshot(), MissionType.Delivery);
        M0TestKit.Accept(sim, offer);

        double threshold = MissionDeadline.WarningThreshold(offer.DeadlineSeconds);
        sim.Advance(offer.DeadlineSeconds - threshold + 1.0);

        SimulationSnapshot warned = sim.CaptureSnapshot();
        Assert.NotNull(warned.Mission);
        Assert.Contains(
            warned.Notices,
            n => n.Code == "mission-deadline-soon"
                && n.Text.Contains("осталось")
                && n.Text.Contains(MissionDeadline.Format(threshold - 1.0)));
        int warnings = warned.Notices.Count(n => n.Code == "mission-deadline-soon");
        Assert.Equal(1, warnings);

        // Предупреждение разовое: второй тик не дублирует уведомление.
        sim.Advance(1.0);
        Assert.Equal(
            1,
            sim.CaptureSnapshot().Notices.Count(n => n.Code == "mission-deadline-soon"));
    }

    [Fact]
    public void AcceptAndCompleteDelivery_WithinNewDeadline_CountsAsCompleted()
    {
        WorldSimulation sim = M0TestKit.NewInStationSystem();
        M0TestKit.DockAtStation(sim);
        MissionOffer offer = FindOffer(sim.CaptureSnapshot(), MissionType.Delivery);
        Assert.InRange(
            offer.DeadlineSeconds,
            MissionGenerator.DeliveryDeadlineMinSeconds,
            MissionGenerator.DeliveryDeadlineMaxSeconds);

        M0TestKit.Accept(sim, offer);
        double deadline = sim.ActiveMission!.DeadlineSimTime;
        M0TestKit.LandOnBody(sim, offer.TargetBodyIndex);
        M0TestKit.DockAtStation(sim);

        SimulationSnapshot completed = sim.CaptureSnapshot();
        Assert.Null(completed.Mission);
        Assert.Equal(1, completed.Run.MissionsCompleted);
        Assert.Equal(0, completed.Run.MissionsExpired);
        Assert.True(sim.SimTime <= deadline, "Сдача должна произойти до истечения срока.");
        Assert.DoesNotContain(completed.Notices, n => n.Code == "mission-expired");
    }

    [Fact]
    public void MissionDeadlineExpiry_FailsWithPenaltyAndAllowsNextContract()
    {
        WorldSimulation sim = M0TestKit.NewInStationSystem();
        M0TestKit.DockAtStation(sim);
        MissionOffer offer = FindOffer(sim.CaptureSnapshot(), MissionType.Delivery);
        int reputationBefore = sim.ReputationFor(offer.Faction);
        M0TestKit.Accept(sim, offer);

        sim.Advance(offer.DeadlineSeconds + 1.0);

        SimulationSnapshot expired = sim.CaptureSnapshot();
        Assert.Null(expired.Mission);
        Assert.Equal(RunStatus.Active, expired.Run.Status);
        Assert.Equal(1, expired.Run.MissionsFailed);
        Assert.Equal(1, expired.Run.MissionsExpired);
        Assert.Equal(0, expired.Run.MissionsCompleted);
        Assert.Equal(-WorldSimulation.MissionExpiredReputationPenalty, expired.Run.ReputationDelta);
        Assert.Equal(reputationBefore - WorldSimulation.MissionExpiredReputationPenalty, sim.ReputationFor(offer.Faction));
        Assert.Contains(
            expired.Notices,
            n => n.Code == "mission-expired"
                && n.Text.Contains("Срок контракта истёк")
                && n.Text.Contains(MissionDeadline.Format(offer.DeadlineSeconds))
                && n.Text.Contains("Репутация −5"));
        Assert.Equal(3, expired.MissionOffers.Count);

        // Доска по-прежнему доступна, можно взять следующий контракт.
        MissionOffer next = expired.MissionOffers[0];
        StateAfterAccept(sim, next);
    }

    private static void StateAfterAccept(WorldSimulation sim, MissionOffer offer)
    {
        Assert.True(sim.DockedStation);
        sim.Enqueue(new AcceptMissionCommand(1, 1000, offer.OfferIndex));
        sim.Advance(M0TestKit.Dt);
        Assert.NotNull(sim.ActiveMission);
        Assert.Equal(offer.OfferIndex, sim.ActiveMission!.Offer.OfferIndex);
    }

    [Fact]
    public void MissionDeadlineExpiry_AlsoFailsReadyToReportContract()
    {
        WorldSimulation sim = M0TestKit.NewInStationSystem();
        M0TestKit.DockAtStation(sim);
        MissionOffer offer = FindOffer(sim.CaptureSnapshot(), MissionType.Delivery);
        M0TestKit.Accept(sim, offer);
        M0TestKit.LandOnBody(sim, offer.TargetBodyIndex);
        Assert.Equal(MissionStatus.ReadyToReport, sim.ActiveMission!.Status);

        sim.Advance(offer.DeadlineSeconds + 1.0);
        SimulationSnapshot snapshot = sim.CaptureSnapshot();
        Assert.Null(snapshot.Mission);
        Assert.Equal(1, snapshot.Run.MissionsFailed);
        Assert.Equal(1, snapshot.Run.MissionsExpired);
        Assert.Equal(0, snapshot.Run.MissionsCompleted);
        Assert.Contains(snapshot.Notices, n => n.Code == "mission-expired");
    }

    [Fact]
    public void AbandonMission_OnlyOnStation_AppliesPenaltyAndNotice()
    {
        WorldSimulation sim = M0TestKit.NewInStationSystem();
        M0TestKit.DockAtStation(sim);
        MissionOffer offer = FindOffer(sim.CaptureSnapshot(), MissionType.Delivery);
        int reputationBefore = sim.ReputationFor(offer.Faction);
        M0TestKit.Accept(sim, offer);

        // В полёте расторгнуть нельзя.
        sim.InitializeShip(WorldSimulation.ShipSpawn, Vector3D.Zero);
        sim.Advance(M0TestKit.Dt);
        sim.Enqueue(new AbandonMissionCommand(1, 5));
        sim.Advance(M0TestKit.Dt);
        Assert.NotNull(sim.ActiveMission);
        Assert.Contains(sim.CaptureSnapshot().Notices, n => n.Code == "mission-abandon-denied");

        M0TestKit.DockAtStation(sim);
        sim.Enqueue(new AbandonMissionCommand(1, 6));
        sim.Advance(M0TestKit.Dt);
        SimulationSnapshot abandoned = sim.CaptureSnapshot();
        Assert.Null(abandoned.Mission);
        Assert.Equal(1, abandoned.Run.MissionsFailed);
        Assert.Equal(1, abandoned.Run.MissionsAbandoned);
        Assert.Equal(0, abandoned.Run.MissionsExpired);
        Assert.Equal(-WorldSimulation.MissionAbandonedReputationPenalty, abandoned.Run.ReputationDelta);
        Assert.Equal(reputationBefore - WorldSimulation.MissionAbandonedReputationPenalty, sim.ReputationFor(offer.Faction));
        Assert.Contains(abandoned.Notices, n => n.Code == "mission-abandoned" && n.Text.Contains("Репутация −3"));
        Assert.Equal(RunStatus.Active, abandoned.Run.Status);

        // Повторный отказ без активного контракта ничего не меняет.
        sim.Enqueue(new AbandonMissionCommand(1, 7));
        sim.Advance(M0TestKit.Dt);
        SimulationSnapshot afterSecond = sim.CaptureSnapshot();
        Assert.Equal(1, afterSecond.Run.MissionsFailed);
        Assert.Contains(afterSecond.Notices, n => n.Code == "mission-abandon-denied" && n.Text.Contains("Нет активного"));
    }

    [Fact]
    public void AcceptMission_WhenRunClosed_IsRejected()
    {
        WorldSimulation sim = M0TestKit.NewInStationSystem();
        M0TestKit.DockAtStation(sim);
        sim.Enqueue(new AbandonRunCommand(1, 0));
        sim.Advance(M0TestKit.Dt);
        Assert.Equal(RunStatus.Abandoned, sim.RunStatus);
        SimulationSnapshot board = sim.CaptureSnapshot();
        Assert.Equal(3, board.MissionOffers.Count);

        sim.Enqueue(new AcceptMissionCommand(1, 1, board.MissionOffers[0].OfferIndex));
        sim.Advance(M0TestKit.Dt);
        Assert.Null(sim.ActiveMission);
        Assert.Contains(sim.CaptureSnapshot().Notices, n => n.Code == "mission-accept-denied" && n.Text.Contains("Смена закрыта"));
    }
}
