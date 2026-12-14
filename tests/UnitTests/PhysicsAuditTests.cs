using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Generation;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Physics;
using DarkSpace.Core.Systems.Planets;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Регрессии P0-аудита физики V2: топливо, стыковка, посадка, спавн, прыжок, NaN, перегрузка.</summary>
public sealed class PhysicsAuditTests
{
    private const double Dt = 1.0 / 60.0;
    private const ulong StationSeed = 0x571A7104UL;

    private static (int SystemIndex, StarSystemModel Model) FindStationSystem()
    {
        GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(StationSeed, 0);
        for (int s = 0; s < galaxy.StarCount; s++)
        {
            StarSystemModel model = StarSystemModel.Create(galaxy, s);
            if (model.HasStation)
            {
                return (s, model);
            }
        }

        throw new Xunit.Sdk.XunitException("Не найдено системы со станцией для теста.");
    }

    private static void BurnFuelToZeroInNewtonian(WorldSimulation sim)
    {
        sim.InitializeShip(WorldSimulation.ShipSpawn, Vector3D.Zero);
        sim.Enqueue(new MoveCommand(1, 1, 1.0, 0.0, 0.0));
        int guard = 0;
        while (sim.Fuel > 0.0 && guard++ < 6000)
        {
            sim.Advance(Dt);
            Assert.True(double.IsFinite(sim.Fuel));
            Assert.True(sim.Fuel >= 0.0, "Топливо не может стать отрицательным.");
        }

        Assert.Equal(0.0, sim.Fuel);
        Assert.True(guard < 6000);
    }

    [Fact]
    public void ZeroFuel_ThrustHasNoEffect_Newtonian()
    {
        var idle = new WorldSimulation(4242) { FlightMode = FlightMode.Newtonian };
        var thrusting = new WorldSimulation(4242) { FlightMode = FlightMode.Newtonian };
        BurnFuelToZeroInNewtonian(idle);
        BurnFuelToZeroInNewtonian(thrusting);
        AssertSameMotion(idle.CaptureSnapshot(), thrusting.CaptureSnapshot());

        idle.Enqueue(new MoveCommand(1, 2, 0.0, 0.0, 0.0));
        thrusting.Enqueue(new MoveCommand(1, 2, 1.0, 0.0, 0.0));
        for (int i = 0; i < 30; i++)
        {
            idle.Advance(Dt);
            thrusting.Advance(Dt);
        }

        // Команда тяги в снимке отличается, но при нулевом топливе она не влияет на движение.
        Assert.Equal(0.0, idle.CaptureSnapshot().Fuel);
        Assert.Equal(0.0, thrusting.CaptureSnapshot().Fuel);
        AssertNotEqualThrust(idle.CaptureSnapshot(), thrusting.CaptureSnapshot());
        AssertSameMotion(idle.CaptureSnapshot(), thrusting.CaptureSnapshot());
    }

    [Fact]
    public void ZeroFuel_EliteAligned_ThrustHasNoEffect()
    {
        var sim = new WorldSimulation(4242, ShipPhysicsProfile.Default with { FuelMass = 0.0 });
        sim.InitializeShip(WorldSimulation.ShipSpawn, Vector3D.Zero);
        SimulationSnapshot before = sim.CaptureSnapshot();
        sim.Enqueue(new MoveCommand(1, 0, 1.0, 0.0, 0.0));
        for (int i = 0; i < 60; i++)
        {
            sim.Advance(Dt);
        }

        SimulationSnapshot after = sim.CaptureSnapshot();
        Assert.Equal(0.0, after.Speed, 12);
        Assert.Equal(before.Position, after.Position);
        Assert.Equal(0.0, after.Fuel, 12);
        Assert.Equal(0.0, after.GForce.Length, 12);
    }

    private static void AssertSameMotion(SimulationSnapshot expected, SimulationSnapshot actual)
    {
        Assert.Equal(expected.Position, actual.Position);
        Assert.Equal(expected.Velocity, actual.Velocity);
        Assert.Equal(expected.Speed, actual.Speed);
        Assert.Equal(expected.Fuel, actual.Fuel);
        Assert.Equal(expected.GForce, actual.GForce);
    }

    private static void AssertNotEqualThrust(SimulationSnapshot a, SimulationSnapshot b)
    {
        Assert.NotEqual(a.Thrust, b.Thrust);
    }

    [Fact]
    public void DockStation_FollowsMovingStationAfterTime()
    {
        (int systemIndex, _) = FindStationSystem();
        var sim = new WorldSimulation(StationSeed);
        sim.SetCurrentSystem(0, systemIndex);
        for (int i = 0; i < 300; i++)
        {
            sim.Advance(Dt);
        }

        Vector3D stationNow = sim.SystemModel.StationPosition(sim.SimTime);
        Vector3D hostNow = sim.SystemModel.BodyPosition(sim.SystemModel.Station!.HostBodyIndex, sim.SimTime);
        Vector3D outward = (stationNow - hostNow).Normalized();
        sim.InitializeShip(stationNow + (outward * (sim.SystemModel.StationDockRadius * 4.0)), Vector3D.Zero);
        sim.Enqueue(new DockStationCommand(1, 1));
        sim.Advance(Dt);
        Assert.True(sim.DockedStation);
        Assert.Equal(-1, sim.DockedBodyIndex);
        V2TestKit.Close(sim.SystemModel.StationDockRadius,
            sim.SystemModel.DistanceToStation(sim.CaptureSnapshot().Position, sim.SimTime), 1e-11);
        Vector3D dockedPosition = sim.CaptureSnapshot().Position;

        for (int i = 0; i < 600; i++)
        {
            sim.Advance(Dt);
        }

        SimulationSnapshot snapshot = sim.CaptureSnapshot();
        Assert.True(snapshot.DockedStation);
        Assert.True((snapshot.Position - dockedPosition).Length > sim.SystemModel.StationRadius,
            "Корабль должен двигаться вместе со станцией.");
        double distance = sim.SystemModel.DistanceToStation(snapshot.Position, snapshot.SimTime);
        Assert.True(distance <= sim.SystemModel.StationDockRadius + 1e-10,
            $"Состыкованный корабль отстал от станции: {distance}");
        Assert.Equal(0.0, snapshot.Velocity.Length, precision: 9);
        Assert.Equal(0.0, snapshot.GForce.Length, precision: 9);
        Assert.False(snapshot.Landing.Phase == LandingPhase.Landed);
    }

    [Fact]
    public void DockCommand_InCorridor_StartsDescentAndLandsOnSurface_FollowsOrbit()
    {
        ulong landingSeed = V2TestKit.FindWorldSeed(
            type => type != PlanetType.GasGiant && type != PlanetType.Ice,
            requireStation: true);
        var sim = new WorldSimulation(landingSeed);
        StarSystemModel model = sim.SystemModel;
        double bodyRadius = model.BodyRadius(0);
        (Vector3D start, Vector3D nose) = V2TestKit.PlanetNormalApproach(sim, 0, clearance: 10.0 * bodyRadius);
        V2TestKit.PlaceAt(sim, start, nose, speed: 0.0);
        sim.Enqueue(new SetTargetCommand(1, 0, 0));
        sim.Enqueue(new DockCommand(1, 1));
        sim.Advance(Dt);

        SimulationSnapshot descending = sim.CaptureSnapshot();
        Assert.Equal(LandingPhase.Descent, descending.Landing.Phase);
        Assert.Equal(-1, descending.DockedBodyIndex);
        V2TestKit.Close(50.0 - LandingProfile.LandingFuelCost, descending.Fuel, 1e-12);

        for (int i = 1; i < 480; i++)
        {
            sim.Advance(Dt);
        }

        SimulationSnapshot landed = sim.CaptureSnapshot();
        Assert.Equal(LandingPhase.Landed, landed.Landing.Phase);
        Assert.Equal(0, landed.DockedBodyIndex);
        Assert.False(landed.DockedStation);
        double surfaceDistance = model.DistanceToBody(0, landed.Position, landed.SimTime);
        double maxElevationAu = PlanetTerrain.MaxElevationKm / ScaleModelV2.AuKm;
        Assert.InRange(surfaceDistance, bodyRadius - 1e-12, bodyRadius + maxElevationAu + 1e-9);
        Assert.True(surfaceDistance >= bodyRadius - 1e-12, "Посадка не должна телепортировать корабль в центр планеты.");
        Assert.Equal(0.0, landed.Velocity.Length, precision: 9);
        Assert.Equal(0.0, landed.GForce.Length, precision: 9);

        Vector3D landedPosition = landed.Position;
        double landedDistance = surfaceDistance;
        for (int i = 0; i < 300; i++)
        {
            sim.Advance(Dt);
        }

        SimulationSnapshot later = sim.CaptureSnapshot();
        Assert.Equal(0, later.DockedBodyIndex);
        Assert.Equal(LandingPhase.Landed, later.Landing.Phase);
        Assert.True((later.Position - landedPosition).Length > bodyRadius * 10.0,
            "Севший корабль должен двигаться по орбите планеты.");
        V2TestKit.Close(landedDistance, model.DistanceToBody(0, later.Position, later.SimTime), 1e-9);
    }

    [Fact]
    public void Spawn_IsOutsideEveryBodyAndStar_ForSeveralWorlds()
    {
        ulong[] seeds = { 1234UL, 0x51A7UL, StationSeed };
        foreach (ulong seed in seeds)
        {
            var sim = new WorldSimulation(seed);
            int systems = Math.Min(5, GalaxyGenerator.GenerateGalaxy(seed, 0).StarCount);
            for (int s = 0; s < systems; s++)
            {
                sim.SetCurrentSystem(0, s);
                SimulationSnapshot snapshot = sim.CaptureSnapshot();
                Assert.True(snapshot.Position.Length > sim.SystemModel.StarRadius,
                    $"Спавн внутри звезды: seed={seed} system={s}");
                for (int b = 0; b < sim.SystemModel.BodyCount; b++)
                {
                    double distance = sim.SystemModel.DistanceToBody(b, snapshot.Position, snapshot.SimTime);
                    Assert.True(distance > sim.SystemModel.BodyRadius(b),
                        $"Спавн внутри тела {b}: seed={seed} system={s} distance={distance}");
                }

                if (sim.SystemModel.HasStation)
                {
                    double stationDistance = sim.SystemModel.DistanceToStation(snapshot.Position, snapshot.SimTime);
                    Assert.True(stationDistance > sim.SystemModel.StationRadius,
                        $"Спавн внутри станции: seed={seed} system={s}");
                }
            }
        }
    }

    [Fact]
    public void Spawn_FacesCurrentStation_AtNonZeroSimTime()
    {
        (int systemIndex, _) = FindStationSystem();
        var sim = new WorldSimulation(StationSeed);
        sim.SetCurrentSystem(0, systemIndex);
        for (int i = 0; i < 300; i++)
        {
            sim.Advance(Dt);
        }

        sim.SetCurrentSystem(0, systemIndex);
        SimulationSnapshot snapshot = sim.CaptureSnapshot();
        Vector3D station = sim.SystemModel.StationPosition(snapshot.SimTime);
        Vector3D toStation = (station - snapshot.Position).Normalized();
        Vector3D forward = snapshot.Orientation.Rotate(ShipAxes.Forward);
        Assert.True(Vector3D.Dot(forward, toStation) > 0.999, "Корабль должен смотреть на станцию.");
        double distance = (station - snapshot.Position).Length;
        Assert.True(distance >= (SystemScale.StationRadius * 10.0) - 1e-12,
            $"Спавн слишком близко к станции: {distance}");
        Assert.True(distance <= (SystemScale.StationRadius * 10.0) + 1e-12,
            "Спавн должен быть на 10 радиусах станции (20 км).");
    }

    [Fact]
    public void Jump_InsufficientFuel_RejectedWithoutStateChange()
    {
        var sim = new WorldSimulation(777) { FlightMode = FlightMode.Newtonian };
        sim.InitializeShip(WorldSimulation.ShipSpawn, Vector3D.Zero);
        double cost = sim.MaxFuel * WorldSimulation.JumpFuelFraction;
        sim.Enqueue(new MoveCommand(1, 1, 1.0, 0.0, 0.0));
        int guard = 0;
        while (sim.Fuel >= cost - 0.5 && guard++ < 4000)
        {
            sim.Advance(Dt);
        }

        Assert.True(sim.Fuel < cost);
        Assert.False(sim.Destroyed);
        sim.Enqueue(new MoveCommand(1, 2, 0.0, 0.0, 0.0));
        sim.Advance(Dt);
        double fuelBefore = sim.Fuel;
        int galaxyBefore = sim.GalaxyIndex;
        int systemBefore = sim.SystemIndex;

        sim.Enqueue(new JumpCommand(1, 3, 5));
        sim.Advance(Dt);

        SimulationSnapshot after = sim.CaptureSnapshot();
        Assert.Equal(galaxyBefore, after.GalaxyIndex);
        Assert.Equal(systemBefore, after.SystemIndex);
        Assert.Equal(fuelBefore, after.Fuel, precision: 9);
        Assert.False(after.Destroyed);
    }

    [Fact]
    public void Jump_WhileDockedStation_Rejected()
    {
        (int systemIndex, _) = FindStationSystem();
        var sim = new WorldSimulation(StationSeed);
        sim.SetCurrentSystem(0, systemIndex);
        sim.InitializeShip(sim.SystemModel.StationPosition(sim.SimTime), Vector3D.Zero);
        sim.Enqueue(new DockStationCommand(1, 0));
        sim.Advance(Dt);
        Assert.True(sim.DockedStation);

        sim.Enqueue(new JumpCommand(1, 1, 5));
        sim.Advance(Dt);

        SimulationSnapshot after = sim.CaptureSnapshot();
        Assert.True(after.DockedStation);
        Assert.Equal(0, after.GalaxyIndex);
        Assert.Equal(sim.MaxFuel, after.Fuel, precision: 9);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(999)]
    public void Jump_InvalidGalaxy_Ignored(int targetGalaxy)
    {
        var sim = new WorldSimulation(777);
        sim.Enqueue(new JumpCommand(1, 1, targetGalaxy));
        sim.Advance(Dt);

        SimulationSnapshot after = sim.CaptureSnapshot();
        Assert.Equal(0, after.GalaxyIndex);
        Assert.Equal(sim.MaxFuel, after.Fuel, precision: 9);
        Assert.False(after.Destroyed);
    }

    [Fact]
    public void NonFiniteCommands_AreIgnored()
    {
        var sim = new WorldSimulation(1234);
        sim.Enqueue(new MoveCommand(1, 1, double.NaN, 0.0, 0.0));
        sim.Enqueue(new RotateCommand(1, 2, double.PositiveInfinity, 0.0, 0.0));
        sim.Advance(Dt);

        SimulationSnapshot after = sim.CaptureSnapshot();
        Assert.True(double.IsFinite(after.Position.X) && double.IsFinite(after.Position.Y) && double.IsFinite(after.Position.Z));
        Assert.Equal(0.0, after.Thrust.Length);
        Assert.Equal(0.0, after.Rotation.Length);
        Assert.Equal(0.0, after.Speed);
    }

    [Fact]
    public void InitializeShip_NonFiniteOrZeroQuaternion_Throws()
    {
        var sim = new WorldSimulation(1234);
        Assert.Throws<ArgumentOutOfRangeException>(() => sim.InitializeShip(new Vector3D(double.NaN, 0, 0), Vector3D.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => sim.InitializeShip(Vector3D.Zero, new Vector3D(double.PositiveInfinity, 0, 0)));
        Assert.Throws<ArgumentOutOfRangeException>(() => sim.InitializeShip(Vector3D.Zero, Vector3D.Zero, new Quaternion(0, 0, 0, 0), Vector3D.Zero));
    }

    [Theory]
    [InlineData(0.0, 50.0)]
    [InlineData(50.0, -1.0)]
    [InlineData(double.NaN, 50.0)]
    [InlineData(50.0, double.NaN)]
    public void Profile_InvalidValues_Throw(double dryMass, double fuelMass)
    {
        ShipPhysicsProfile profile = ShipPhysicsProfile.Default with { DryMass = dryMass, FuelMass = fuelMass };
        Assert.ThrowsAny<ArgumentException>(() => new WorldSimulation(1, profile));
    }

    [Fact]
    public void Setters_RejectInvalidValues()
    {
        var sim = new WorldSimulation(1234);
        Assert.Throws<ArgumentOutOfRangeException>(() => sim.FlightMode = (FlightMode)99);
        Assert.Throws<ArgumentOutOfRangeException>(() => sim.FlightAssistDrag = -1.0);
        Assert.Throws<ArgumentOutOfRangeException>(() => sim.FlightAssistDrag = double.NaN);
        Assert.Throws<ArgumentOutOfRangeException>(() => sim.AngularAssistDamping = -1.0);
        Assert.Throws<ArgumentOutOfRangeException>(() => sim.AngularAssistDamping = double.PositiveInfinity);
    }

    [Fact]
    public void GForce_EliteTurn_CountsCentripetalOnce()
    {
        var sim = new WorldSimulation(4242) { ApproachAssistEnabled = false };
        sim.InitializeShip(WorldSimulation.ShipSpawn, Vector3D.Zero);
        sim.Enqueue(new MoveCommand(1, 1, 1.0, 0.0, 0.0));
        for (int i = 0; i < 60; i++)
        {
            sim.Advance(Dt);
        }

        sim.Enqueue(new MoveCommand(1, 2, 0.0, 0.0, 0.0));
        sim.Enqueue(new RotateCommand(1, 3, 1.0, 0.0, 0.0));
        for (int i = 0; i < 30; i++)
        {
            sim.Advance(Dt);
        }

        SimulationSnapshot snapshot = sim.CaptureSnapshot();
        Assert.True(snapshot.Speed > 0.001);
        Assert.True(snapshot.AngularVelocity.Length > 0.1);
        double expected = Vector3D.Cross(snapshot.AngularVelocity, snapshot.Velocity).Length / GForce.StandardGravity;
        V2TestKit.Relative(expected, snapshot.GForce.Length, 1e-9, "ω×v учитывается один раз и делится на g₀ = 0.1816");
        Assert.True(expected < GForce.WarningThreshold);
    }

    [Fact]
    public void GForce_Newtonian_FreeFallIsZero_AndThrustEqualsFOverM()
    {
        var sim = new WorldSimulation(4242) { FlightMode = FlightMode.Newtonian };
        sim.Advance(Dt);
        Assert.Equal(0.0, sim.CaptureSnapshot().GForce.Length, precision: 12);

        sim.Enqueue(new MoveCommand(1, 2, 1.0, 0.0, 0.0));
        sim.Advance(Dt);
        SimulationSnapshot after = sim.CaptureSnapshot();
        double expected = ShipPhysicsProfile.Default.Thrust / (ShipPhysicsProfile.Default.DryMass + sim.Fuel)
            / GForce.StandardGravity;
        V2TestKit.Relative(expected, after.GForce.Length, 1e-9);
    }

    [Fact]
    public void OrbitalMechanics_InvalidInputs_Throw()
    {
        var orbit = new OrbitData(0, 100.0, 0.2, 0.0, 0.0, 0.0, 0.0, 1000.0, 1);
        Assert.Throws<ArgumentOutOfRangeException>(() => OrbitalMechanics.PositionAt(orbit, double.NaN));
        Assert.Throws<ArgumentException>(() => OrbitalMechanics.PositionAt(orbit with { PeriodSeconds = 0.0 }, 1.0));
        Assert.Throws<ArgumentException>(() => OrbitalMechanics.PositionAt(orbit with { SemiMajorAxis = -1.0 }, 1.0));
        Assert.Throws<ArgumentException>(() => OrbitalMechanics.PositionAt(orbit with { Eccentricity = 1.0 }, 1.0));
        Assert.Throws<ArgumentException>(() => OrbitalMechanics.VelocityAt(orbit with { Eccentricity = 1.0 }, 1.0));
        Assert.Throws<ArgumentException>(() => OrbitalMechanics.VelocityAt(orbit with { PeriodSeconds = -5.0 }, 1.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => OrbitalMechanics.SolveKepler(1.0, 1.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => OrbitalMechanics.SolveKepler(double.NaN, 0.1));
    }
}
