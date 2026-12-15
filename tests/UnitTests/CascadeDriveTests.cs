using System.Collections.Generic;
using System.Linq;
using DarkSpace.Core.Data;
using DarkSpace.Core.Generation;
using DarkSpace.Core.Network;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Simulation.Missions;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Physics;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты внутрисистемного гиперпривода «Каскадёр»: зарядка/отмена, 3 стадии, кулдаун, топливо, безопасность.</summary>
public sealed class CascadeDriveTests
{
    private const double Dt = 1.0 / 60.0;
    private const ulong Seed = 0x571A7104UL;

    private static WorldSimulation NewStationSim(ShipPhysicsProfile? profile = null)
    {
        (ulong seed, int systemIndex) = M0TestKit.StationWorld();
        var sim = new WorldSimulation(seed, profile);
        sim.SetCurrentSystem(0, systemIndex);
        return sim;
    }

    private static MissionOffer FindOffer(WorldSimulation sim, MissionType type)
        => sim.CaptureSnapshot().MissionOffers.First(offer => offer.Type == type);

    private static WorldSimulation PlaceAtSpawnWithTarget(int targetRaw, ShipPhysicsProfile? profile = null)
    {
        WorldSimulation sim = NewStationSim(profile);
        V2TestKit.PlaceAt(sim, WorldSimulation.ShipSpawn, new Vector3D(0.0, 0.0, 1.0), 0.0);
        sim.Enqueue(new SetTargetCommand(1, 1, targetRaw));
        return sim;
    }

    private static SimulationSnapshot AdvanceToCooldown(WorldSimulation sim, double maxSeconds, List<CascadeDrivePhase>? seenPhases = null)
    {
        int guard = (int)(maxSeconds / Dt);
        SimulationSnapshot snapshot = sim.CaptureSnapshot();
        while (guard-- > 0 && snapshot.CascadeDrive.Phase != CascadeDrivePhase.Cooldown)
        {
            sim.Advance(Dt);
            snapshot = sim.CaptureSnapshot();
            seenPhases?.Add(snapshot.CascadeDrive.Phase);
            Assert.False(snapshot.Destroyed, "«Каскадёр» не должен уничтожать корабль на безопасном маршруте.");
        }

        Assert.Equal(CascadeDrivePhase.Cooldown, snapshot.CascadeDrive.Phase);
        return snapshot;
    }

    [Fact]
    public void Cascade_ChargeProgress_ThenCancelWithJ_NoFuelNoCooldown_CanReengageImmediately()
    {
        int target = FindOffer(NewStationSim(), MissionType.Delivery).TargetBodyIndex;
        WorldSimulation sim = PlaceAtSpawnWithTarget(target);

        sim.Enqueue(new SetCascadeDriveCommand(1, 2, true));
        sim.Advance(Dt);
        SimulationSnapshot first = sim.CaptureSnapshot();
        Assert.Equal(CascadeDrivePhase.Charging, first.CascadeDrive.Phase);
        Assert.Equal("charging", first.CascadeDrive.Reason);
        Assert.Equal(FlightSpeedMode.Cascade, first.SpeedMode);
        Assert.False(first.Supercruise);
        Assert.True(first.CascadeDrive.ChargeProgress > 0.0 && first.CascadeDrive.ChargeProgress < 0.02);
        Assert.Equal(0, first.CascadeDrive.Stage);
        Assert.Equal(0.0, first.CascadeDrive.StageProgress, 12);
        Assert.Equal(NavigationTargetKind.Body, first.CascadeDrive.TargetKind);
        Assert.Equal(target, first.CascadeDrive.TargetBodyIndex);
        Assert.True(first.CascadeDrive.FuelCost > 0.0);
        Assert.Equal(50.0, first.Fuel, 12);
        Assert.Equal(0.0, first.Thrust.Length, 12);
        Assert.Contains(first.Notices, n => n.Code == "cascade-charging");

        M0TestKit.Advance(sim, 60);
        SimulationSnapshot mid = sim.CaptureSnapshot();
        Assert.Equal(CascadeDrivePhase.Charging, mid.CascadeDrive.Phase);
        Assert.InRange(mid.CascadeDrive.ChargeProgress, 0.25, 0.32);
        Assert.Equal(50.0, mid.Fuel, 12);

        // Отмена командой Engage=false (J): без списания топлива, без кулдауна.
        sim.Enqueue(new SetCascadeDriveCommand(1, 3, false));
        sim.Advance(Dt);
        SimulationSnapshot cancelled = sim.CaptureSnapshot();
        Assert.Equal(CascadeDrivePhase.Idle, cancelled.CascadeDrive.Phase);
        Assert.Equal("cancelled", cancelled.CascadeDrive.Reason);
        Assert.Equal(0.0, cancelled.CascadeDrive.ChargeProgress, 12);
        Assert.Equal(0.0, cancelled.CascadeDrive.FuelCost, 12);
        Assert.Equal(50.0, cancelled.Fuel, 12);
        Assert.Equal(FlightSpeedMode.Impulse, cancelled.SpeedMode);
        Assert.Contains(cancelled.Notices, n => n.Code == "cascade-cancelled");

        // Сразу можно заряжаться снова (кулдауна нет).
        sim.Enqueue(new SetCascadeDriveCommand(1, 4, true));
        sim.Advance(Dt);
        Assert.Equal(CascadeDrivePhase.Charging, sim.CaptureSnapshot().CascadeDrive.Phase);
    }

    [Fact]
    public void Cascade_ThreeStages_JumpToPlanetShell_DeductsFuel_CooldownBlocksReengage()
    {
        int target = FindOffer(NewStationSim(), MissionType.Delivery).TargetBodyIndex;
        WorldSimulation sim = PlaceAtSpawnWithTarget(target);
        double standoff = WorldSimulation.AutoNavPlanetStandoff(sim.SystemModel, target);
        double startFuel = sim.Fuel;
        double startTime = sim.SimTime;

        sim.Enqueue(new SetCascadeDriveCommand(1, 2, true));
        sim.Advance(Dt);
        SimulationSnapshot engage = sim.CaptureSnapshot();
        double expectedCost = engage.CascadeDrive.FuelCost;
        Assert.True(expectedCost > 0.0);
        // Стоимость фиксируется при старте зарядки по плановой дистанции до оболочки.
        double targetPosNow = sim.SystemModel.DistanceToBody(target, sim.CaptureSnapshot().Position, sim.SimTime);
        Assert.True(expectedCost <= WorldSimulation.CascadeFuelCost(60.0) + 1e-9);
        Assert.True(targetPosNow > 10.0);

        var phasesSeen = new List<CascadeDrivePhase>();
        var stageSeen = new HashSet<int>();
        int guard = (int)(6.0 / Dt);
        SimulationSnapshot snapshot = engage;
        double fuelAtStage1 = -1.0;
        while (guard-- > 0 && snapshot.CascadeDrive.Phase != CascadeDrivePhase.Cooldown)
        {
            sim.Advance(Dt);
            snapshot = sim.CaptureSnapshot();
            Assert.False(snapshot.Destroyed);
            phasesSeen.Add(snapshot.CascadeDrive.Phase);
            if (snapshot.CascadeDrive.Stage > 0)
            {
                stageSeen.Add(snapshot.CascadeDrive.Stage);
                Assert.Equal(FlightSpeedMode.Cascade, snapshot.SpeedMode);
                if (fuelAtStage1 < 0.0)
                {
                    fuelAtStage1 = snapshot.Fuel;
                    // Топливо списывается в момент старта прыжка (Stage1).
                    V2TestKit.Close(startFuel - expectedCost, snapshot.Fuel, 1e-9);
                }

                Assert.InRange(snapshot.CascadeDrive.StageProgress, 0.0, 1.0);
                Assert.InRange(snapshot.CascadeDrive.ChargeProgress, 0.0, 1.0);
            }
        }

        Assert.Equal(CascadeDrivePhase.Cooldown, snapshot.CascadeDrive.Phase);
        Assert.Contains(CascadeDrivePhase.Charging, phasesSeen);
        Assert.Contains(CascadeDrivePhase.Stage1, phasesSeen);
        Assert.Contains(CascadeDrivePhase.Stage2, phasesSeen);
        Assert.Contains(CascadeDrivePhase.Stage3, phasesSeen);
        Assert.Equal(new[] { 1, 2, 3 }, stageSeen.OrderBy(x => x));
        Assert.True(fuelAtStage1 >= 0.0, "не наблюдалась стадия 1");
        double jumpElapsed = snapshot.SimTime - startTime;
        Assert.InRange(jumpElapsed, 3.9, 4.3);
        Assert.Equal("arrived", snapshot.CascadeDrive.Reason);
        Assert.Equal(0, snapshot.CascadeDrive.Stage);
        Assert.Equal(0.0, snapshot.CascadeDrive.StageProgress, 12);
        Assert.Equal(WorldSimulation.CascadeCooldownSeconds, snapshot.CascadeDrive.CooldownSeconds);
        Assert.InRange(snapshot.CascadeDrive.CooldownRemainingSeconds, WorldSimulation.CascadeCooldownSeconds - 0.05, WorldSimulation.CascadeCooldownSeconds);
        Assert.Equal(WorldSimulation.AutoNavPlanetStandoff(sim.SystemModel, target), standoff, 12);
        Assert.Equal(FlightSpeedMode.Impulse, snapshot.SpeedMode);
        Assert.False(snapshot.Supercruise);
        Assert.Contains(snapshot.Notices, n => n.Code == "cascade-jump");
        Assert.Contains(snapshot.Notices, n => n.Code == "cascade-arrived");

        // Прибытие на безопасную оболочку: точная дистанция стоянки, нулевая скорость в локальном фрейме,
        // без столкновений и без туннелирования (минимум зазора > 0).
        double distance = sim.SystemModel.DistanceToBody(target, snapshot.Position, snapshot.SimTime);
        V2TestKit.Close(standoff, distance, 1e-6);
        Assert.True(distance > sim.SystemModel.ContactRadius(target) * 2.0);
        Assert.Equal(0.0, snapshot.Speed, 12);
        Assert.Equal(0.0, snapshot.Velocity.Length, 12);
        Assert.Equal(0.0, snapshot.GForce.Length, 12);
        Assert.Equal(1.0, snapshot.Orientation.Length, 12);
        Assert.True(V2TestKit.MinimumClearance(sim.SystemModel, snapshot.Position, snapshot.SimTime) > 0.0);
        Assert.Equal(AutoNavPhase.Idle, snapshot.AutoNav.Phase);

        // Во время кулдауна повторная зарядка запрещена.
        double fuelAfterJump = snapshot.Fuel;
        sim.Enqueue(new SetCascadeDriveCommand(1, 10, true));
        sim.Advance(Dt);
        SimulationSnapshot denied = sim.CaptureSnapshot();
        Assert.Equal(CascadeDrivePhase.Cooldown, denied.CascadeDrive.Phase);
        Assert.Equal("cooldown", denied.CascadeDrive.Reason);
        Assert.Equal(fuelAfterJump, denied.Fuel, 12);
        Assert.Contains(denied.Notices, n => n.Code == "cascade-denied" && n.Text.Contains("остывает"));

        // Через 10 с кулдаун заканчивается — привод снова готов.
        int cooldownTicks = (int)Math.Ceiling(WorldSimulation.CascadeCooldownSeconds / Dt) + 2;
        M0TestKit.Advance(sim, cooldownTicks);
        SimulationSnapshot cooled = sim.CaptureSnapshot();
        Assert.Equal(CascadeDrivePhase.Idle, cooled.CascadeDrive.Phase);
        Assert.Equal(0.0, cooled.CascadeDrive.CooldownRemainingSeconds, 12);
        Assert.Equal(0.0, cooled.CascadeDrive.FuelCost, 12);
        Assert.Equal(string.Empty, cooled.CascadeDrive.Reason);
        Assert.Equal(0.0, cooled.Speed, 12);

        // После кулдауна зарядка снова разрешена (в открытом космосе вне масс-лока; у планеты
        // масс-лок 0.05 AU ожидаемо требует сначала отойти от тела).
        sim.InitializeShip(WorldSimulation.ShipSpawn, Vector3D.Zero);
        sim.Enqueue(new SetTargetCommand(1, 10, target));
        sim.Enqueue(new SetCascadeDriveCommand(1, 11, true));
        sim.Advance(Dt);
        Assert.Equal(CascadeDrivePhase.Charging, sim.CaptureSnapshot().CascadeDrive.Phase);
    }

    [Fact]
    public void Cascade_JumpToStation_ArrivesInsideCaptureShell_AndAutoNavInteroperates()
    {
        WorldSimulation sim = NewStationSim();
        V2TestKit.PlaceAt(sim, WorldSimulation.ShipSpawn, new Vector3D(0.0, 0.0, 1.0), 0.0);
        sim.Enqueue(new SetTargetCommand(1, 1, WorldSimulation.StationTargetIndex));
        sim.Enqueue(new SetCascadeDriveCommand(1, 2, true));
        sim.Advance(Dt);
        SimulationSnapshot engage = sim.CaptureSnapshot();
        Assert.Equal(NavigationTargetKind.Station, engage.CascadeDrive.TargetKind);
        Assert.Equal(-1, engage.CascadeDrive.TargetBodyIndex);
        Assert.Equal(WorldSimulation.StationTargetIndex, sim.TargetBodyIndex);
        double cost = engage.CascadeDrive.FuelCost;
        double startFuel = sim.Fuel;

        SimulationSnapshot arrived = AdvanceToCooldown(sim, 6.0);
        V2TestKit.Close(startFuel - cost, arrived.Fuel, 9);
        double stationDistance = sim.SystemModel.DistanceToStation(arrived.Position, arrived.SimTime);
        double standoff = WorldSimulation.AutoNavStationStandoff(sim.SystemModel);
        V2TestKit.Close(standoff, stationDistance, 1e-6);
        Assert.True(stationDistance <= sim.SystemModel.StationCaptureRadius);
        Assert.Equal(0.0, arrived.Speed, 12);
        Assert.Equal(0.0, arrived.Velocity.Length, 12);
        Assert.True(V2TestKit.MinimumClearance(sim.SystemModel, arrived.Position, arrived.SimTime) > 0.0);
        Assert.False(arrived.Destroyed);

        // Можно сразу стыковаться (guided capture 0.05 AU).
        sim.Enqueue(new DockStationCommand(1, 20));
        sim.Advance(Dt);
        Assert.True(sim.DockedStation);

        // Интероп: свежий прыжок к планете + автонавигация сразу прибывает в ту же точку стоянки.
        int target = FindOffer(NewStationSim(), MissionType.Delivery).TargetBodyIndex;
        WorldSimulation interop = PlaceAtSpawnWithTarget(target);
        interop.Enqueue(new SetCascadeDriveCommand(1, 2, true));
        interop.Advance(Dt);
        SimulationSnapshot cascadeArrived = AdvanceToCooldown(interop, 6.0);
        double fuelAfterCascade = cascadeArrived.Fuel;
        interop.Enqueue(new SetAutoNavigateCommand(1, 3, true));
        interop.Advance(Dt);
        SimulationSnapshot autoDone = interop.CaptureSnapshot();
        Assert.False(autoDone.AutoNav.Active);
        Assert.Equal(AutoNavPhase.Arrived, autoDone.AutoNav.Phase);
        Assert.Equal("arrived", autoDone.AutoNav.Reason);
        Assert.Equal(fuelAfterCascade, autoDone.Fuel, 9);
        V2TestKit.Close(
            WorldSimulation.AutoNavPlanetStandoff(interop.SystemModel, target),
            interop.SystemModel.DistanceToBody(target, autoDone.Position, autoDone.SimTime),
            1e-6);
        _ = cascadeArrived;
    }


    [Fact]
    public void Cascade_FromSupercruise_AutoDropsSupercruiseAndJumps()
    {
        int target = FindOffer(NewStationSim(), MissionType.Delivery).TargetBodyIndex;
        WorldSimulation sim = PlaceAtSpawnWithTarget(target);
        sim.Enqueue(new SetSupercruiseCommand(1, 2, true));
        sim.Enqueue(new MoveCommand(1, 3, 1.0, 0.0, 0.0));
        M0TestKit.Advance(sim, 60);
        SimulationSnapshot cruising = sim.CaptureSnapshot();
        Assert.True(cruising.Supercruise);
        Assert.Equal(FlightSpeedMode.Supercruise, cruising.SpeedMode);
        Assert.True(cruising.Speed > 0.99);

        sim.Enqueue(new SetCascadeDriveCommand(1, 4, true));
        sim.Advance(Dt);
        SimulationSnapshot charging = sim.CaptureSnapshot();
        Assert.Equal(CascadeDrivePhase.Charging, charging.CascadeDrive.Phase);
        Assert.False(charging.Supercruise);
        Assert.Equal(FlightSpeedMode.Cascade, charging.SpeedMode);
        Assert.True(charging.Speed <= ShipPhysicsProfile.Default.MaxSpeed + 1e-12,
            "при переходе в «Каскадёр» суперкруиз сбрасывается до импульсной скорости.");
        Assert.True(charging.Speed > 0.0, "скорость не обнуляется мгновенно, а ограничивается MaxSpeed.");

        double cost = charging.CascadeDrive.FuelCost;
        double fuelAtEngage = charging.Fuel;
        SimulationSnapshot arrived = AdvanceToCooldown(sim, 8.0);
        V2TestKit.Close(fuelAtEngage - cost, arrived.Fuel, 9);
        V2TestKit.Close(
            WorldSimulation.AutoNavPlanetStandoff(sim.SystemModel, target),
            sim.SystemModel.DistanceToBody(target, arrived.Position, arrived.SimTime),
            1e-6);
        Assert.Equal(0.0, arrived.Speed, 12);
    }

    [Fact]
    public void Cascade_DeniedStates_NoTarget_MassLock_InsufficientFuel_Destroyed_Docked_Landed_Newtonian()
    {
        int target = FindOffer(NewStationSim(), MissionType.Delivery).TargetBodyIndex;

        // Нет цели.
        {
            WorldSimulation sim = NewStationSim();
            V2TestKit.PlaceAt(sim, WorldSimulation.ShipSpawn, new Vector3D(0.0, 0.0, 1.0), 0.0);
            sim.Enqueue(new SetCascadeDriveCommand(1, 1, true));
            sim.Advance(Dt);
            SimulationSnapshot s = sim.CaptureSnapshot();
            Assert.Equal(CascadeDrivePhase.Idle, s.CascadeDrive.Phase);
            Assert.Equal("no-target", s.CascadeDrive.Reason);
            Assert.Equal(50.0, s.Fuel, 12);
            Assert.Contains(s.Notices, n => n.Code == "cascade-denied");
        }

        // Масс-лок: слишком близко к звезде.
        {
            WorldSimulation sim = PlaceAtSpawnWithTarget(target);
            sim.InitializeShip(new Vector3D(sim.SystemModel.StarRadius + 0.01, 0.0, 0.0), Vector3D.Zero);
            sim.Enqueue(new SetTargetCommand(1, 2, target));
            sim.Enqueue(new SetCascadeDriveCommand(1, 3, true));
            sim.Advance(Dt);
            SimulationSnapshot s = sim.CaptureSnapshot();
            Assert.Equal(CascadeDrivePhase.Idle, s.CascadeDrive.Phase);
            Assert.Equal("mass-lock", s.CascadeDrive.Reason);
            Assert.Equal(50.0, s.Fuel, 12);
            Assert.Contains(s.Notices, n => n.Code == "cascade-denied" && n.Text.Contains("масс-лок"));
        }

        // Недостаточно топлива.
        {
            WorldSimulation sim = PlaceAtSpawnWithTarget(target, ShipPhysicsProfile.Default with { FuelMass = 0.2 });
            sim.Enqueue(new SetCascadeDriveCommand(1, 2, true));
            sim.Advance(Dt);
            SimulationSnapshot s = sim.CaptureSnapshot();
            Assert.Equal(CascadeDrivePhase.Idle, s.CascadeDrive.Phase);
            Assert.Equal("insufficient-fuel", s.CascadeDrive.Reason);
            Assert.Equal(0.2, s.Fuel, 12);
            Assert.True(s.CascadeDrive.FuelCost > s.Fuel);
            Assert.Contains(s.Notices, n => n.Code == "cascade-denied" && n.Text.Contains("недостаточно топлива"));
        }

        // Уничтоженный корабль.
        {
            WorldSimulation sim = PlaceAtSpawnWithTarget(target);
            double starRadius = sim.SystemModel.StarRadius;
            V2TestKit.PlaceAt(sim, new Vector3D(starRadius + 0.1, 0.0, 0.0), new Vector3D(-1.0, 0.0, 0.0), 0.02);
            sim.Advance(10.0);
            Assert.True(sim.Destroyed);
            sim.Enqueue(new SetTargetCommand(1, 2, target));
            sim.Enqueue(new SetCascadeDriveCommand(1, 3, true));
            sim.Advance(Dt);
            SimulationSnapshot s = sim.CaptureSnapshot();
            Assert.Equal("destroyed", s.CascadeDrive.Reason);
            Assert.Equal(CascadeDrivePhase.Idle, s.CascadeDrive.Phase);
        }

        // В доке.
        {
            WorldSimulation sim = M0TestKit.NewInStationSystem();
            M0TestKit.DockAtStation(sim);
            sim.Enqueue(new SetTargetCommand(1, 1, target));
            sim.Enqueue(new SetCascadeDriveCommand(1, 2, true));
            sim.Advance(Dt);
            SimulationSnapshot s = sim.CaptureSnapshot();
            Assert.Equal(CascadeDrivePhase.Idle, s.CascadeDrive.Phase);
            Assert.Equal("docked", s.CascadeDrive.Reason);
            Assert.Contains(s.Notices, n => n.Code == "cascade-denied");
        }

        // В посадке/на поверхности.
        {
            WorldSimulation sim = M0TestKit.NewInStationSystem();
            M0TestKit.LandOnBody(sim, target);
            sim.Enqueue(new SetCascadeDriveCommand(1, 50, true));
            sim.Advance(Dt);
            SimulationSnapshot s = sim.CaptureSnapshot();
            Assert.Equal(CascadeDrivePhase.Idle, s.CascadeDrive.Phase);
            Assert.Equal("landing", s.CascadeDrive.Reason);
        }

        // Newtonian.
        {
            var sim = new WorldSimulation(Seed) { FlightMode = FlightMode.Newtonian };
            sim.SetCurrentSystem(0, M0TestKit.StationWorld().SystemIndex);
            V2TestKit.PlaceAt(sim, WorldSimulation.ShipSpawn, new Vector3D(0.0, 0.0, 1.0), 0.0);
            sim.Enqueue(new SetTargetCommand(1, 1, target));
            sim.Enqueue(new SetCascadeDriveCommand(1, 2, true));
            sim.Advance(Dt);
            SimulationSnapshot s = sim.CaptureSnapshot();
            Assert.Equal(CascadeDrivePhase.Idle, s.CascadeDrive.Phase);
            Assert.Equal("flight-mode", s.CascadeDrive.Reason);
        }
    }

    [Fact]
    public void Cascade_TargetChangeCancelsCharge_ControlsLocked_DuringCharge_AndTransitCannotBeCancelled()
    {
        int target = FindOffer(NewStationSim(), MissionType.Delivery).TargetBodyIndex;
        int other = target == 0 ? 1 : 0;

        // Смена цели во время зарядки отменяет зарядку без расхода топлива.
        {
            WorldSimulation sim = PlaceAtSpawnWithTarget(target);
            sim.Enqueue(new SetCascadeDriveCommand(1, 2, true));
            M0TestKit.Advance(sim, 30);
            Assert.Equal(CascadeDrivePhase.Charging, sim.CascadePhase);
            sim.Enqueue(new SetTargetCommand(1, 3, other));
            sim.Advance(Dt);
            SimulationSnapshot s = sim.CaptureSnapshot();
            Assert.Equal(CascadeDrivePhase.Idle, s.CascadeDrive.Phase);
            Assert.Equal("target-changed", s.CascadeDrive.Reason);
            Assert.Equal(50.0, s.Fuel, 12);
            Assert.Equal(other, s.TargetBodyIndex);
            Assert.Contains(s.Notices, n => n.Code == "cascade-cancelled");
        }

        // Тяга/вращение/суперкруиз во время зарядки игнорируются (штурвал заблокирован).
        {
            WorldSimulation sim = PlaceAtSpawnWithTarget(target);
            sim.Enqueue(new SetCascadeDriveCommand(1, 2, true));
            sim.Advance(Dt);
            SimulationSnapshot before = sim.CaptureSnapshot();
            sim.Enqueue(new MoveCommand(1, 3, 1.0, 0.0, 0.0));
            sim.Enqueue(new RotateCommand(1, 4, 1.0, 1.0, 1.0));
            sim.Enqueue(new SetSupercruiseCommand(1, 5, true));
            sim.Advance(Dt);
            SimulationSnapshot afterStep = sim.CaptureSnapshot();
            Assert.Equal(CascadeDrivePhase.Charging, afterStep.CascadeDrive.Phase);
            Assert.Equal(0.0, afterStep.Thrust.Length, 12);
            Assert.Equal(0.0, afterStep.Rotation.Length, 12);
            Assert.False(afterStep.Supercruise);
            Assert.Equal(before.Speed, afterStep.Speed, 12);
            _ = before;
        }

        // В каскадном транзите отмена невозможна (3 быстрые стадии).
        {
            WorldSimulation sim = PlaceAtSpawnWithTarget(target);
            sim.Enqueue(new SetCascadeDriveCommand(1, 2, true));
            sim.Advance(Dt);
            int guard = 300;
            while (guard-- > 0 && sim.CascadePhase != CascadeDrivePhase.Stage1)
            {
                sim.Advance(Dt);
            }

            Assert.Equal(CascadeDrivePhase.Stage1, sim.CascadePhase);
            sim.Enqueue(new SetCascadeDriveCommand(1, 3, false));
            sim.Advance(Dt);
            SimulationSnapshot s = sim.CaptureSnapshot();
            Assert.Equal(CascadeDrivePhase.Stage1, s.CascadeDrive.Phase);
            Assert.Contains(s.Notices, n => n.Code == "cascade-denied" && n.Text.Contains("отмена невозможна"));
            SimulationSnapshot done = AdvanceToCooldown(sim, 4.0);
            Assert.Equal(CascadeDrivePhase.Cooldown, done.CascadeDrive.Phase);
        }
    }

    [Fact]
    public void Cascade_DeterministicTwoRuns_AndCodecRoundTrip()
    {
        int target = FindOffer(NewStationSim(), MissionType.Delivery).TargetBodyIndex;

        ReplayCommand[] script =
        {
            new(0, new SetTargetCommand(1, 0, target)),
            new(0, new SetCascadeDriveCommand(1, 1, true)),
            new(250, new SetAutoNavigateCommand(1, 2, true)),
        };

        ReplayResult a = RunManual(script, 300);
        ReplayResult b = RunManual(script, 300);
        Assert.Equal(a.SnapshotHash, b.SnapshotHash);
        Assert.Equal(MessageCodec.EncodePayload(a.Snapshot), MessageCodec.EncodePayload(b.Snapshot));
        Assert.Equal(CascadeDrivePhase.Cooldown, a.Snapshot.CascadeDrive.Phase);
        Assert.False(a.Snapshot.AutoNav.Active);
        Assert.Equal(AutoNavPhase.Arrived, a.Snapshot.AutoNav.Phase);
    }

    private static ReplayResult RunManual(ReplayCommand[] script, int ticks)
    {
        var sim = NewStationSim();
        V2TestKit.PlaceAt(sim, WorldSimulation.ShipSpawn, new Vector3D(0.0, 0.0, 1.0), 0.0);
        int next = 0;
        for (int tick = 0; tick < ticks; tick++)
        {
            while (next < script.Length && script[next].Tick == tick)
            {
                sim.Enqueue(CommandCodec.Decode(CommandCodec.Encode(script[next].Command)));
                next++;
            }

            sim.Advance(Dt);
        }

        SimulationSnapshot snapshot = sim.CaptureSnapshot();
        return new ReplayResult(snapshot, SnapshotDigest.Compute(snapshot));
    }

    [Fact]
    public void Cascade_SafeShellAndNoTunneling_AcrossWorldsTargetsAndStation()
    {
        int runs = 0;
        for (ulong offset = 0; offset < 12 && runs < 8; offset++)
        {
            ulong worldSeed = Seed + offset;
            GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(worldSeed, 0);
            for (int systemIndex = 0; systemIndex < Math.Min(3, galaxy.StarCount) && runs < 8; systemIndex++)
            {
                StarSystemModel model = StarSystemModel.Create(galaxy, systemIndex);
                if (model.BodyCount == 0)
                {
                    continue;
                }

                var sim = new WorldSimulation(worldSeed);
                sim.SetCurrentSystem(0, systemIndex);
                V2TestKit.PlaceAt(sim, WorldSimulation.ShipSpawn, new Vector3D(0.0, 0.0, 1.0), 0.0);
                // Выбираем последнюю планету (часто дальше и с иной орбитой), плюс станцию, если есть.
                int body = model.BodyCount - 1;
                var targets = new List<int> { body };
                if (model.HasStation)
                {
                    targets.Add(WorldSimulation.StationTargetIndex);
                }

                foreach (int targetRaw in targets)
                {
                    var run = new WorldSimulation(worldSeed);
                    run.SetCurrentSystem(0, systemIndex);
                    V2TestKit.PlaceAt(run, WorldSimulation.ShipSpawn, new Vector3D(0.0, 0.0, 1.0), 0.0);
                    run.Enqueue(new SetTargetCommand(1, 1, targetRaw));
                    run.Enqueue(new SetCascadeDriveCommand(1, 2, true));
                    run.Advance(Dt);
                    SimulationSnapshot engage = run.CaptureSnapshot();
                    if (engage.CascadeDrive.Reason is "mass-lock" or "target-too-fast" or "no-safe-shell"
                        or "insufficient-fuel" or "no-target")
                    {
                        continue;
                    }

                    Assert.Equal(CascadeDrivePhase.Charging, engage.CascadeDrive.Phase);
                    var seen = new List<CascadeDrivePhase>();
                    int guard = 360;
                    SimulationSnapshot s = engage;
                    while (guard-- > 0 && s.CascadeDrive.Phase != CascadeDrivePhase.Cooldown)
                    {
                        run.Advance(Dt);
                        s = run.CaptureSnapshot();
                        seen.Add(s.CascadeDrive.Phase);
                        Assert.False(s.Destroyed, $"seed={worldSeed} system={systemIndex} target={targetRaw}: корабль погиб.");
                        Assert.True(
                            V2TestKit.MinimumClearance(run.SystemModel, s.Position, s.SimTime) > 0.0,
                            $"seed={worldSeed} system={systemIndex} target={targetRaw}: туннелирование/контакт на стадии {s.CascadeDrive.Stage}.");
                    }

                    Assert.Equal(CascadeDrivePhase.Cooldown, s.CascadeDrive.Phase);
                    Assert.Contains(CascadeDrivePhase.Stage1, seen);
                    Assert.Contains(CascadeDrivePhase.Stage2, seen);
                    Assert.Contains(CascadeDrivePhase.Stage3, seen);
                    double distance = targetRaw == WorldSimulation.StationTargetIndex
                        ? run.SystemModel.DistanceToStation(s.Position, s.SimTime)
                        : run.SystemModel.DistanceToBody(targetRaw, s.Position, s.SimTime);
                    double standoff = targetRaw == WorldSimulation.StationTargetIndex
                        ? WorldSimulation.AutoNavStationStandoff(run.SystemModel)
                        : WorldSimulation.AutoNavPlanetStandoff(run.SystemModel, targetRaw);
                    V2TestKit.Close(standoff, distance, 1e-6);
                    Assert.Equal(0.0, s.Speed, 12);
                    Assert.Equal(0.0, s.Velocity.Length, 12);
                    runs++;
                }
            }
        }

        Assert.True(runs >= 4, $"Недостаточно проверенных прыжков «Каскадёра»: {runs}");
    }
}
