using System.Linq;
using DarkSpace.Core.Data;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Simulation.Missions;
using DarkSpace.Core.Simulation.Run;
using DarkSpace.Core.Systems.Physics;
using DarkSpace.Core.Systems.Planets;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Топливный бюджет: автонавигация, «Каскадёр», миссии всех типов и осмысленность заправки.</summary>
public sealed class FuelBudgetTests
{
    private const double Dt = 1.0 / 60.0;

    private static MissionOffer FindOffer(WorldSimulation sim, MissionType type)
        => sim.CaptureSnapshot().MissionOffers.First(offer => offer.Type == type);

    private static SimulationSnapshot RunAutoUntilDone(WorldSimulation sim, double maxSeconds)
    {
        int guard = (int)(maxSeconds / Dt);
        SimulationSnapshot snapshot = sim.CaptureSnapshot();
        while (guard-- > 0 && sim.AutoNavActive)
        {
            sim.Advance(Dt);
            snapshot = sim.CaptureSnapshot();
            Assert.False(snapshot.Destroyed, "корабль погиб во время автонавигации.");
        }

        Assert.False(sim.AutoNavActive, "автонавигация не завершилась.");
        Assert.Equal(AutoNavPhase.Arrived, snapshot.AutoNav.Phase);
        return snapshot;
    }

    [Theory]
    [InlineData(MissionType.Delivery)]
    [InlineData(MissionType.Survey)]
    [InlineData(MissionType.Supply)]
    public void Mission_SoloAutoNavRoundTrip_CompletesWithinShiftAndDeadline_WithLargeFuelReserve(MissionType type)
    {
        WorldSimulation sim = M0TestKit.NewInStationSystem();
        M0TestKit.DockAtStation(sim);
        MissionOffer offer = FindOffer(sim, type);
        M0TestKit.Accept(sim, offer);
        if (offer.Type == MissionType.Supply)
        {
            M0TestKit.BuySupplyCargo(sim, offer);
        }

        double startFuel = sim.Fuel;
        long seq = 100;

        // Отход от станции на один тик и передача управления автонавигации.
        sim.Enqueue(new MoveCommand(1, seq++, 1.0, 0.0, 0.0));
        sim.Advance(Dt);
        Assert.False(sim.DockedStation);
        sim.Enqueue(new MoveCommand(1, seq++, 0.0, 0.0, 0.0));
        sim.Enqueue(new SetAutoNavigateCommand(1, seq++, true));
        sim.Advance(Dt);
        SimulationSnapshot engagedOut = sim.CaptureSnapshot();
        Assert.True(engagedOut.AutoNav.Active);
        double outboundEstimate = engagedOut.AutoNav.FuelRequired;
        SimulationSnapshot arrived = RunAutoUntilDone(sim, 180.0);
        Assert.True(arrived.AutoNav.DistanceAu <= WorldSimulation.AutoNavPlanetStandoff(sim.SystemModel, offer.TargetBodyIndex) * 1.03);

        if (offer.Type == MissionType.Survey)
        {
            // Точка стоянки внутри зоны сканирования: удержание 3 с завершает разведку.
            M0TestKit.Advance(sim, 190);
            Assert.NotNull(sim.ActiveMission);
            Assert.Equal(MissionStatus.ReadyToReport, sim.ActiveMission!.Status);
        }
        else
        {
            sim.Enqueue(new DockCommand(1, seq++));
            sim.Advance(Dt);
            Assert.Equal(LandingPhase.Descent, sim.LandingPhase);
            M0TestKit.Advance(sim, 480);
            Assert.Equal(LandingPhase.Landed, sim.LandingPhase);
            Assert.NotNull(sim.ActiveMission);
            Assert.Equal(MissionStatus.ReadyToReport, sim.ActiveMission!.Status);
            sim.Enqueue(new TakeOffCommand(1, seq++));
            M0TestKit.Advance(sim, 240);
            Assert.Equal(LandingPhase.None, sim.LandingPhase);
        }

        sim.Enqueue(new SetTargetCommand(1, seq++, WorldSimulation.StationTargetIndex));
        sim.Enqueue(new SetAutoNavigateCommand(1, seq++, true));
        sim.Advance(Dt);
        SimulationSnapshot engagedBack = sim.CaptureSnapshot();
        Assert.True(engagedBack.AutoNav.Active);
        double backEstimate = engagedBack.AutoNav.FuelRequired;
        SimulationSnapshot arrivedBack = RunAutoUntilDone(sim, 180.0);
        Assert.True(arrivedBack.AutoNav.DistanceAu <= WorldSimulation.AutoNavStationStandoff(sim.SystemModel) * 1.03);

        sim.Enqueue(new DockStationCommand(1, seq++));
        sim.Advance(Dt);
        SimulationSnapshot completed = sim.CaptureSnapshot();
        Assert.True(completed.DockedStation);
        Assert.Null(completed.Mission);
        Assert.Equal(1, completed.Run.MissionsCompleted);
        Assert.Equal(offer.RewardCredits, completed.Run.EarnedCredits, precision: 9);
        Assert.Equal(RunStatus.Active, completed.Run.Status);

        double used = startFuel - completed.Fuel;
        double remainingFraction = completed.Fuel / sim.MaxFuel;
        double maxLegEstimate = outboundEstimate + backEstimate;
        // Оценка автопилота консервативна: фактический расход импульсной части не превышает оценку
        // (плюс фиксированные стоимости посадки/взлёта, если они были).
        double fixedLanding = type == MissionType.Survey ? 0.0 : LandingProfile.LandingFuelCost + LandingProfile.TakeoffFuelCost;
        Assert.True(used <= maxLegEstimate + fixedLanding + 0.15,
            $"фактический расход {used:F3} должен укладываться в оценку {maxLegEstimate + fixedLanding:F3} (тип {type}).");
        Assert.True(remainingFraction >= 0.35,
            $"после рейса «{type}» должен остаться запас ≥35 %: осталось {completed.Fuel:F2} / {sim.MaxFuel} ({remainingFraction:P0}).");
        Assert.True(used <= 0.30 * sim.MaxFuel, $"рейс «{type}» израсходовал слишком много: {used:F2}.");
        Assert.True(completed.SimTime < offer.DeadlineSeconds, $"рейс «{type}» не уложился в дедлайн {offer.DeadlineSeconds:F0} с.");
        Assert.True(completed.Run.ElapsedSeconds < WorldSimulation.RunTimeLimitSeconds, "рейс уложился в 15-минутную смену.");
        Assert.True(completed.Fuel >= WorldSimulation.AutoNavFuelReserve);
    }

    [Fact]
    public void Cascade_FuelCost_ScalesWithDistanceAndStages_AndIsEconomical()
    {
        Assert.Equal(
            WorldSimulation.CascadeFuelBaseCost
                + (WorldSimulation.CascadeFuelCostPerAu * 10.0)
                + (WorldSimulation.CascadeFuelCostPerStage * WorldSimulation.CascadeStageCount),
            WorldSimulation.CascadeFuelCost(10.0),
            12);
        Assert.True(WorldSimulation.CascadeFuelCost(40.0) > WorldSimulation.CascadeFuelCost(10.0));
        Assert.True(WorldSimulation.CascadeFuelCost(10.0) > WorldSimulation.CascadeFuelCost(0.0));
        Assert.Equal(3, WorldSimulation.CascadeStageCount);

        WorldSimulation sim = M0TestKit.NewInStationSystem();
        int target = FindOffer(sim, MissionType.Delivery).TargetBodyIndex;
        V2TestKit.PlaceAt(sim, WorldSimulation.ShipSpawn, new Vector3D(0.0, 0.0, 1.0), 0.0);
        sim.Enqueue(new SetTargetCommand(1, 1, target));
        sim.Enqueue(new SetCascadeDriveCommand(1, 2, true));
        sim.Advance(Dt);
        SimulationSnapshot engage = sim.CaptureSnapshot();
        double cost = engage.CascadeDrive.FuelCost;
        Assert.True(cost > WorldSimulation.CascadeFuelBaseCost + (WorldSimulation.CascadeFuelCostPerStage * WorldSimulation.CascadeStageCount) - 1e-9);
        Assert.True(cost <= 0.10 * sim.MaxFuel, $"прыжок через систему должен стоить не больше 10 % бака: {cost:F2} из {sim.MaxFuel}.");
        double fuelBefore = sim.Fuel;

        int guard = 360;
        SimulationSnapshot snapshot = engage;
        while (guard-- > 0 && snapshot.CascadeDrive.Phase != CascadeDrivePhase.Cooldown)
        {
            sim.Advance(Dt);
            snapshot = sim.CaptureSnapshot();
        }

        Assert.Equal(CascadeDrivePhase.Cooldown, snapshot.CascadeDrive.Phase);
        Assert.Equal(fuelBefore - cost, snapshot.Fuel, 9);
        Assert.True(snapshot.Fuel >= 0.85 * sim.MaxFuel, "после одного прыжка «Каскадёра» остаётся не меньше 85 % бака.");

        // Автонавигация из точки прибытия «Каскадёра» не тратит топливо (корабль уже на стоянке).
        sim.Enqueue(new SetAutoNavigateCommand(1, 3, true));
        sim.Advance(Dt);
        SimulationSnapshot autoDone = sim.CaptureSnapshot();
        Assert.Equal(AutoNavPhase.Arrived, autoDone.AutoNav.Phase);
        Assert.Equal(snapshot.Fuel, autoDone.Fuel, 9);
    }

    [Fact]
    public void RefuelCost_RemainsMeaningfulAgainstQuota()
    {
        double fullTankCost = System.Math.Ceiling(ShipPhysicsProfile.Default.FuelMass * WorldSimulation.RefuelPricePerUnit - 1e-9);
        Assert.Equal(3.0, WorldSimulation.RefuelPricePerUnit);
        Assert.Equal(150.0, fullTankCost, 9);
        double shareOfQuota = fullTankCost / WorldSimulation.RunQuotaCredits;
        Assert.InRange(shareOfQuota, 0.04, 0.12);
        // Стартовый бак полный, так что заправка не нужна для первой миссии, но её цена заметна относительно квоты.
        Assert.True(fullTankCost >= 100.0);
    }
}
