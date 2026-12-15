using System;
using System.Linq;
using DarkSpace.Core.Data;
using DarkSpace.Core.Generation;
using DarkSpace.Core.Input;
using DarkSpace.Core.Network;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Physics;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Регрессии помощи ручному полёту и движущихся целей: компактная подсказка HUD,
/// ретро-торможение Frontier6DOF, автонавигация и «Каскадёр» к движущейся станции/планете.
/// </summary>
public sealed class FlightAssistTests
{
    private const double Dt = 1.0 / 60.0;
    private const ulong FastStationSeed = 0x571A7108UL;
    private const int FastStationSystem = 1;

    private static WorldSimulation NewFastStationSim()
    {
        var sim = new WorldSimulation(FastStationSeed);
        sim.SetCurrentSystem(0, FastStationSystem);
        return sim;
    }

    private static WorldSimulation NewFastStationSimAtSpawn()
    {
        WorldSimulation sim = NewFastStationSim();
        V2TestKit.PlaceAt(sim, WorldSimulation.ShipSpawn, new Vector3D(0.0, 0.0, 1.0), 0.0);
        return sim;
    }

    private static SimulationSnapshot RunAutoUntilDone(WorldSimulation sim, double maxSeconds)
    {
        int guard = (int)(maxSeconds / Dt);
        SimulationSnapshot snapshot = sim.CaptureSnapshot();
        while (guard-- > 0 && sim.AutoNavActive)
        {
            sim.Advance(Dt);
            snapshot = sim.CaptureSnapshot();
            Assert.False(snapshot.Destroyed, "Корабль не должен погибать во время автонавигации.");
        }

        Assert.False(sim.AutoNavActive, $"Автонавигация не завершилась за {maxSeconds:F0} с.");
        Assert.Equal(AutoNavPhase.Arrived, snapshot.AutoNav.Phase);
        return snapshot;
    }

    [Fact]
    public void CompactFlightHelp_IsShort_AndMentionsStrafeInFrontier()
    {
        foreach (InputDeviceKind device in Enum.GetValues<InputDeviceKind>())
        {
            string classic = PromptFormatter.FlightHelpCompact(device, mode: FlightMode.EliteAligned);
            string frontier = PromptFormatter.FlightHelpCompact(device, mode: FlightMode.Newtonian);
            Assert.False(string.IsNullOrWhiteSpace(classic));
            Assert.False(string.IsNullOrWhiteSpace(frontier));
            Assert.True(classic.Length <= 220, $"Слишком длинная компактная подсказка: {classic}");
            Assert.True(frontier.Length <= 220, $"Слишком длинная компактная подсказка: {frontier}");
            Assert.DoesNotContain("{", classic);
            Assert.DoesNotContain("{", frontier);
            Assert.True(classic.Split('\n').Length <= 2, "Компактная подсказка ClassicElite — не больше 2 строк.");
            Assert.True(frontier.Split('\n').Length <= 2, "Компактная подсказка Frontier6DOF — не больше 2 строк.");
            Assert.Contains("смещение", frontier);
            Assert.Contains("цель", classic);
            Assert.Contains("цель", frontier);
        }
    }

    [Fact]
    public void RetroBrake_OpposesLocalVelocity_AndPreservesStrengthLimits()
    {
        Vector3D velocity = new(0.003, -0.004, 0.0);
        Vector3D brake = FlightInputMath.RetroBrake(velocity, 1.0);
        Assert.Equal(1.0, brake.Length, 12);
        Assert.True(Vector3D.Dot(brake, velocity) < 0.0, "Ретро-торможение должно быть направлено против скорости.");
        Assert.Equal(0.0, Vector3D.Cross(brake, velocity).Length, 12);

        Vector3D half = FlightInputMath.RetroBrake(velocity, 0.5);
        Assert.Equal(0.5, half.Length, 12);
        Assert.Equal(0.0, FlightInputMath.RetroBrake(Vector3D.Zero, 1.0).Length, 12);
        Assert.Equal(0.0, FlightInputMath.RetroBrake(velocity, 0.0).Length, 12);
        Assert.Equal(1.0, FlightInputMath.RetroBrake(velocity, 99.0).Length, 12);
    }

    [Fact]
    public void Frontier6Dof_AngularStabilizersStopRotationWhenControlsReleased()
    {
        var sim = new WorldSimulation(FastStationSeed) { FlightMode = FlightMode.Newtonian };
        sim.InitializeShip(WorldSimulation.ShipSpawn, Vector3D.Zero);
        sim.Enqueue(new RotateCommand(1, 0, 1.0, 0.0, 0.0));
        for (int i = 0; i < 30; i++)
        {
            sim.Advance(Dt);
        }

        Assert.True(sim.AngularVelocity.Length > 0.5, "Штурвал должен раскрутить корабль.");
        sim.Enqueue(new RotateCommand(1, 1, 0.0, 0.0, 0.0));
        for (int i = 0; i < 60; i++)
        {
            sim.Advance(Dt);
        }

        Assert.True(sim.AngularVelocity.Length < 0.01,
            "В Frontier6DOF стабилизаторы должны гасить вращение при отпущенных осях.");
    }

    [Fact]
    public void AutoNav_ToMovingStation_WithFastHost_TracksTargetAndDocksInsideCaptureZone()
    {
        StarSystemModel model = NewFastStationSim().SystemModel;
        StationData station = model.Station!;
        double stationWorldSpeed = model.StationVelocity(0.0).Length;
        double hostSpeed = model.BodyVelocity(station.HostBodyIndex, 0.0).Length;
        double stationRelSpeed = (model.StationVelocity(0.0) - model.BodyVelocity(station.HostBodyIndex, 0.0)).Length;
        Assert.True(stationWorldSpeed > ShipPhysicsProfile.Default.MaxSpeed * 0.95,
            "Регрессия: мировая скорость станции выше импульсного предела, но относительные скорости — нет.");
        Assert.True(hostSpeed <= ShipPhysicsProfile.Default.MaxSpeed * 0.95);
        Assert.True(stationRelSpeed <= ShipPhysicsProfile.Default.MaxSpeed * 0.95);

        SimulationSnapshot Run(bool observe)
        {
            WorldSimulation sim = NewFastStationSimAtSpawn();
            Vector3D stationStart = model.StationPosition(sim.SimTime);
            double fuelBefore = sim.Fuel;
            sim.Enqueue(new SetTargetCommand(1, 1, WorldSimulation.StationTargetIndex));
            sim.Enqueue(new SetAutoNavigateCommand(1, 2, true));
            sim.Advance(Dt);
            SimulationSnapshot engaged = sim.CaptureSnapshot();
            Assert.True(engaged.AutoNav.Active);
            Assert.Equal(NavigationTargetKind.Station, engaged.AutoNav.TargetKind);

            int guard = (int)(200.0 / Dt);
            SimulationSnapshot snapshot = engaged;
            while (guard-- > 0 && sim.AutoNavActive)
            {
                sim.Advance(Dt);
                snapshot = sim.CaptureSnapshot();
                Assert.False(snapshot.Destroyed);
                if (observe)
                {
                    Assert.Equal(WorldSimulation.StationTargetIndex, snapshot.TargetBodyIndex);
                    Assert.Equal(NavigationTargetKind.Station, snapshot.AutoNav.TargetKind);
                }
            }

            Assert.False(sim.AutoNavActive, "Автонавигация к движущейся станции не завершилась за 200 с.");
            Assert.Equal(AutoNavPhase.Arrived, snapshot.AutoNav.Phase);
            Assert.Equal("arrived", snapshot.AutoNav.Reason);
            Assert.Equal(WorldSimulation.StationTargetIndex, snapshot.TargetBodyIndex);

            Vector3D stationNow = model.StationPosition(snapshot.SimTime);
            Assert.True((stationNow - stationStart).Length > 0.1, "Станция должна заметно сместиться за время полёта.");
            double distance = model.DistanceToStation(snapshot.Position, snapshot.SimTime);
            Assert.True(distance <= model.StationCaptureRadius, $"Стоянка должна быть в зоне захвата: {distance:F5}.");
            Assert.True(distance <= WorldSimulation.AutoNavStationStandoff(model) * 1.03);

            Vector3D frameVel = model.BodyVelocity(station.HostBodyIndex, snapshot.SimTime);
            Vector3D shipActiveVel = snapshot.Orientation.Rotate(ShipAxes.Forward) * snapshot.Speed;
            Vector3D stationActiveVel = model.StationVelocity(snapshot.SimTime) - frameVel;
            Assert.True((shipActiveVel - stationActiveVel).Length <= 5.0e-5,
                "Относительная скорость у движущейся станции должна быть нулевой в её фрейме.");

            Assert.True(fuelBefore - snapshot.Fuel < 0.15 * sim.MaxFuel, "Полёт к станции должен быть экономичным.");
            Assert.True(snapshot.Fuel >= WorldSimulation.AutoNavFuelReserve);

            sim.Enqueue(new DockStationCommand(1, 10));
            sim.Advance(Dt);
            Assert.True(sim.CaptureSnapshot().DockedStation, "Сразу после прибытия G должна стыковать станцию.");
            return snapshot;
        }

        SimulationSnapshot first = Run(observe: true);
        SimulationSnapshot second = Run(observe: false);
        Assert.Equal(SnapshotDigest.Compute(first), SnapshotDigest.Compute(second));
        Assert.Equal(MessageCodec.EncodePayload(first), MessageCodec.EncodePayload(second));
    }

    [Fact]
    public void AutoNav_ToMovingPlanet_TracksOrbitAndArrivesAtStandoff()
    {
        WorldSimulation sim = M0TestKit.NewInStationSystem();
        int target = 1;
        Assert.True(target < sim.SystemModel.BodyCount);
        Vector3D planetStart = sim.SystemModel.BodyPosition(target, sim.SimTime);
        sim.InitializeShip(WorldSimulation.ShipSpawn, Vector3D.Zero);
        sim.Enqueue(new SetTargetCommand(1, 1, target));
        sim.Enqueue(new SetAutoNavigateCommand(1, 2, true));
        sim.Advance(Dt);
        SimulationSnapshot engaged = sim.CaptureSnapshot();
        Assert.True(engaged.AutoNav.Active);

        SimulationSnapshot arrived = RunAutoUntilDone(sim, 120.0);
        Assert.Equal(target, arrived.TargetBodyIndex);
        Assert.Equal(target, arrived.AutoNav.TargetBodyIndex);
        Assert.Equal(NavigationTargetKind.Body, arrived.AutoNav.TargetKind);
        Vector3D planetNow = sim.SystemModel.BodyPosition(target, arrived.SimTime);
        Assert.True((planetNow - planetStart).Length > 0.1, "Планета должна сместиться по орбите за время полёта.");

        double standoff = WorldSimulation.AutoNavPlanetStandoff(sim.SystemModel, target);
        double distance = sim.SystemModel.DistanceToBody(target, arrived.Position, arrived.SimTime);
        Assert.InRange(distance, standoff * 0.95, standoff * 1.03);
        Assert.True(distance <= sim.SystemModel.LandingApproachRadius(target));

        // В локальном фрейме планеты цель неподвижна, поэтому активная скорость корабля
        // (вдоль носа в этом фрейме) должна быть нулевой.
        Vector3D shipActiveVel = arrived.Orientation.Rotate(ShipAxes.Forward) * arrived.Speed;
        Assert.True(shipActiveVel.Length <= 5.0e-5,
            "В локальном фрейме планеты относительная скорость должна быть нулевой.");
    }

    [Fact]
    public void Cascade_ToMovingStation_ArrivesOnActualShellAndAllowsImmediateDock()
    {
        SimulationSnapshot Run()
        {
            StarSystemModel model = NewFastStationSim().SystemModel;
            WorldSimulation sim = NewFastStationSimAtSpawn();
            Vector3D stationAtEngage = model.StationPosition(sim.SimTime);
            sim.Enqueue(new SetTargetCommand(1, 1, WorldSimulation.StationTargetIndex));
            sim.Enqueue(new SetCascadeDriveCommand(1, 2, true));
            sim.Advance(Dt);
            SimulationSnapshot engage = sim.CaptureSnapshot();
            Assert.Equal(CascadeDrivePhase.Charging, engage.CascadeDrive.Phase);

            int guard = 400;
            SimulationSnapshot snapshot = engage;
            while (guard-- > 0 && snapshot.CascadeDrive.Phase != CascadeDrivePhase.Cooldown)
            {
                sim.Advance(Dt);
                snapshot = sim.CaptureSnapshot();
                Assert.False(snapshot.Destroyed);
                Assert.Equal(WorldSimulation.StationTargetIndex, snapshot.TargetBodyIndex);
                Assert.Equal(-1, snapshot.CascadeDrive.TargetBodyIndex);
                Assert.Equal(NavigationTargetKind.Station, snapshot.CascadeDrive.TargetKind);
            }

            Assert.Equal(CascadeDrivePhase.Cooldown, snapshot.CascadeDrive.Phase);
            Vector3D stationAtArrival = model.StationPosition(snapshot.SimTime);
            Assert.True((stationAtArrival - stationAtEngage).Length > 0.005,
                "Станция сдвигается по орбите за зарядку и транзит — оболочка должна считаться по новой позиции.");

            double distance = model.DistanceToStation(snapshot.Position, snapshot.SimTime);
            double standoff = WorldSimulation.AutoNavStationStandoff(model);
            V2TestKit.Close(standoff, distance, 1e-6);
            Assert.True(distance <= model.StationCaptureRadius);
            Assert.Equal(0.0, snapshot.Speed, 12);
            Assert.Equal(0.0, snapshot.Velocity.Length, 12);
            Assert.True(V2TestKit.MinimumClearance(model, snapshot.Position, snapshot.SimTime) > 0.0);

            // Смена цели во время кулдауна/после прибытия не должна сбивать саму цель прибытия.
            Assert.Equal(WorldSimulation.StationTargetIndex, snapshot.TargetBodyIndex);
            sim.Enqueue(new DockStationCommand(1, 20));
            sim.Advance(Dt);
            Assert.True(sim.CaptureSnapshot().DockedStation, "«Каскадёр» к станции должен позволять стыковку сразу.");
            return snapshot;
        }

        SimulationSnapshot a = Run();
        SimulationSnapshot b = Run();
        Assert.Equal(MessageCodec.EncodePayload(a), MessageCodec.EncodePayload(b));
        Assert.Equal(SnapshotDigest.Compute(a), SnapshotDigest.Compute(b));
    }

    [Fact]
    public void Cascade_ToMovingStation_IsRobustToNonSixtiethDeltaTime()
    {
        StarSystemModel model = NewFastStationSim().SystemModel;
        WorldSimulation sim = NewFastStationSimAtSpawn();
        sim.Enqueue(new SetTargetCommand(1, 1, WorldSimulation.StationTargetIndex));
        sim.Enqueue(new SetCascadeDriveCommand(1, 2, true));
        double dt = 1.0 / 45.0;
        sim.Advance(dt);
        int guard = 400;
        SimulationSnapshot snapshot = sim.CaptureSnapshot();
        while (guard-- > 0 && snapshot.CascadeDrive.Phase != CascadeDrivePhase.Cooldown)
        {
            sim.Advance(dt);
            snapshot = sim.CaptureSnapshot();
            Assert.False(snapshot.Destroyed);
        }

        Assert.Equal(CascadeDrivePhase.Cooldown, snapshot.CascadeDrive.Phase);
        double distance = model.DistanceToStation(snapshot.Position, snapshot.SimTime);
        double standoff = WorldSimulation.AutoNavStationStandoff(model);
        V2TestKit.Close(standoff, distance, 1e-6);
        Assert.True(distance <= model.StationCaptureRadius);
    }
}
