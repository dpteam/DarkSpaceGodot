using System;
using System.Linq;
using DarkSpace.Core.Data;
using DarkSpace.Core.Generation;
using DarkSpace.Core.Network;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Physics;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Инварианты варианта C плана масштаба: профиль корабля, тормозной лимитер подлёта,
/// локальная система отсчёта планеты и детерминированный суперкруиз.
/// </summary>
public sealed class ScalePhysicsTests
{
    private const ulong Seed = 0x51A7UL;
    private const ulong StationSeed = 0x571A7104UL;
    private const double Dt = 1.0 / 60.0;
    private const double SafeCruiseRadius = 50.0;

    private static readonly Vector3D SafeCruisePosition = new(0.0, 0.0, SafeCruiseRadius);
    private static readonly Vector3D CruiseNose = new(0.0, 0.0, 1.0);

    private static StarSystemModel SyntheticModel(SpectralClass star, int planetCount, bool hasStation, ulong seed)
        => new(new StarSystemData(
            0,
            0,
            "ScaleTest",
            star,
            planetCount,
            false,
            hasStation,
            EconomyType.Industrial,
            FactionType.EmpireOfDawn,
            0.0,
            0.0,
            0.0,
            seed));

    private static void PlaceAtSafeCruiseStart(WorldSimulation sim, Vector3D noseDirection)
    {
        Quaternion orientation = Quaternion.FromToRotation(ShipAxes.Forward, noseDirection.Normalized());
        sim.InitializeShip(SafeCruisePosition, Vector3D.Zero, orientation, Vector3D.Zero);
        Assert.True(
            sim.SystemModel.SpeedLimitAt(SafeCruisePosition, sim.SimTime, ShipPhysicsProfile.Default.MaxSpeed)
                >= ShipPhysicsProfile.Default.MaxSpeed,
            "Точка старта суперкруиза должна быть вне 16-SU тормозного конверта.");
    }

    private static int FindStationSystemIndex(ulong worldSeed)
    {
        GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(worldSeed, 0);
        for (int s = 0; s < galaxy.StarCount; s++)
        {
            if (StarSystemModel.Create(galaxy, s).HasStation)
            {
                return s;
            }
        }

        throw new Xunit.Sdk.XunitException("Не найдено системы со станцией для теста.");
    }

    // ---------- Профиль корабля ----------

    [Fact]
    public void ShipProfile_NewDefaults_MatchScale()
    {
        ShipPhysicsProfile profile = ShipPhysicsProfile.Default;
        Assert.Equal(50.0, profile.DryMass);
        Assert.Equal(50.0, profile.FuelMass);
        Assert.Equal(50.0, profile.Thrust);
        Assert.Equal(60.0, profile.ExhaustVelocity);
        Assert.Equal(4.0, profile.MaxSpeed);
        Assert.Equal(0.5, profile.SpeedAcceleration);
        Assert.Equal(1.0, GForce.StandardGravity);
        Assert.Equal(6.0, GForce.WarningThreshold);
        Assert.Equal(9.0, GForce.CriticalThreshold);
    }

    [Fact]
    public void ShipProfile_DeltaVAndBurnDuration_MatchRocketEquation()
    {
        ShipPhysicsProfile profile = ShipPhysicsProfile.Default;
        Assert.True(Math.Abs(profile.DeltaVBudget - 41.58883083359672) <= 1e-9,
            $"Δv = {profile.DeltaVBudget:R}, ожидалось 41.58883083359672.");
        Assert.Equal(50.0 / 60.0, profile.MassFlowRate(profile.Thrust), precision: 9);
        Assert.Equal(60.0, profile.FuelMass / profile.MassFlowRate(profile.Thrust), precision: 9);

        double deltaVOverMaxSpeed = profile.DeltaVBudget / profile.MaxSpeed;
        Assert.InRange(deltaVOverMaxSpeed, 5.0, 20.0);

        double escapeInnerG = Astro.EscapeSpeed(
            SystemScale.GravitationalParameter(SpectralClass.G),
            SystemScale.InnerOrbit);
        double deltaVOverEscape = profile.DeltaVBudget / escapeInnerG;
        Assert.InRange(deltaVOverEscape, 5.0, 30.0);

        // Полная тяга даёт 0.5 g, максимальный разворот на 4 SU/с — 7.2 g (жёлтая зона).
        double fullThrustG = profile.Thrust / profile.TotalMass / GForce.StandardGravity;
        Assert.Equal(0.5, fullThrustG, precision: 9);
        double maxTurnG = profile.MaxAngularRate * profile.MaxSpeed / GForce.StandardGravity;
        Assert.Equal(7.2, maxTurnG, precision: 9);
        Assert.True(maxTurnG > GForce.WarningThreshold && maxTurnG < GForce.CriticalThreshold);
    }

    // ---------- Тормозной лимитер подлёта ----------

    [Fact]
    public void ApproachLimit_MatchesBrakingFormula_AndIsMonotonic()
    {
        StarSystemModel model = SyntheticModel(SpectralClass.G, 1, hasStation: false, seed: 777UL);
        double maxSpeed = ShipPhysicsProfile.Default.MaxSpeed;
        double bodyRadius = model.BodyRadius(0);
        Vector3D bodyPosition = model.BodyPosition(0, 0.0);
        Vector3D outward = bodyPosition.Length > 1e-9 ? bodyPosition.Normalized() : new Vector3D(1.0, 0.0, 0.0);

        double[] clearances = { 0.0, 0.008, 0.01, 0.05, 0.1, 0.5, 1.0, 2.0, 4.0, 8.0, 16.0 };
        double previous = 0.0;
        foreach (double clearance in clearances)
        {
            Vector3D position = bodyPosition + (outward * (bodyRadius + clearance));
            double expected = Math.Min(
                maxSpeed,
                Math.Sqrt(
                    (SystemScale.ApproachMinSpeed * SystemScale.ApproachMinSpeed)
                    + (2.0 * SystemScale.ApproachDecel * clearance)));
            double actual = model.SpeedLimitAt(position, 0.0, maxSpeed);

            Assert.Equal(expected, actual, precision: 9);
            Assert.True(actual >= previous - 1e-12, "Лимит должен монотонно расти с зазором.");
            previous = actual;
        }

        Assert.Equal(SystemScale.ApproachMinSpeed, model.SpeedLimitAt(bodyPosition, 0.0, maxSpeed), precision: 9);
        Assert.Equal(maxSpeed, previous, precision: 12);
        Assert.Equal(0.092, Math.Sqrt(0.0004 + (2.0 * 0.5 * 0.008)), precision: 3);
    }

    [Fact]
    public void ApproachLimit_IncludesStarClearance()
    {
        StarSystemModel model = SyntheticModel(SpectralClass.G, 0, hasStation: false, seed: 42UL);
        Assert.Equal(0, model.BodyCount);
        double maxSpeed = ShipPhysicsProfile.Default.MaxSpeed;
        double starRadius = model.StarRadius;

        Assert.Equal(
            SystemScale.ApproachMinSpeed,
            model.SpeedLimitAt(new Vector3D(starRadius, 0.0, 0.0), 0.0, maxSpeed),
            precision: 9);
        Assert.Equal(
            SystemScale.ApproachMinSpeed,
            model.SpeedLimitAt(new Vector3D(starRadius * 0.5, 0.0, 0.0), 0.0, maxSpeed),
            precision: 9);
        Assert.True(
            model.SpeedLimitAt(new Vector3D(starRadius + 8.0, 0.0, 0.0), 0.0, maxSpeed) < maxSpeed,
            "У звезды на зазоре 8 SU лимит должен быть ниже MaxSpeed.");
        Assert.Equal(
            maxSpeed,
            model.SpeedLimitAt(new Vector3D(starRadius + 16.0, 0.0, 0.0), 0.0, maxSpeed),
            precision: 12);
    }

    [Fact]
    public void FollowingApproachLimitFrom16SuToSurface_TakesAbout796Seconds()
    {
        var sim = new WorldSimulation(1);
        double maxSpeed = ShipPhysicsProfile.Default.MaxSpeed;
        double starRadius = sim.SystemModel.StarRadius;
        var start = new Vector3D(starRadius + 16.0, 0.0, 0.0);
        Vector3D toStar = new Vector3D(-1.0, 0.0, 0.0);
        Quaternion orientation = Quaternion.FromToRotation(ShipAxes.Forward, toStar);
        Vector3D nose = orientation.Rotate(ShipAxes.Forward);
        sim.InitializeShip(start, nose * maxSpeed, orientation, Vector3D.Zero);

        // Мелкий шаг: явный Эйлер для dc/dt = -√(v_min² + 2ac) сходится к 7.96 с как O(dt).
        const double physicsDt = 1.0 / 1000.0;
        int guard = 0;
        while (sim.CaptureSnapshot().Position.Length - starRadius > 0.0 && guard++ < 12000)
        {
            sim.Advance(physicsDt);
        }

        Assert.True(guard < 12000, "Корабль не дошёл до поверхности звезды под лимитером.");
        Assert.InRange(sim.SimTime, 7.86, 8.06);
    }

    // ---------- Локальная система отсчёта планеты ----------

    [Fact]
    public void LocalFrame_KeepsShipAtPlanetDockRadius_ForTenSeconds_EliteAligned()
    {
        var sim = new WorldSimulation(1234);
        Vector3D bodyPosition = sim.SystemModel.BodyPosition(0, sim.SimTime);
        Vector3D shipPosition = sim.CaptureSnapshot().Position;
        Vector3D radial = shipPosition - bodyPosition;
        radial = radial.Length > 1e-9 ? radial.Normalized() : new Vector3D(1.0, 0.0, 0.0);
        double dockRadius = sim.SystemModel.DockRadius(0);
        Vector3D start = bodyPosition + (radial * dockRadius);

        sim.InitializeShip(start, Vector3D.Zero);
        for (int i = 0; i < 600; i++)
        {
            sim.Advance(Dt);
        }

        SimulationSnapshot snapshot = sim.CaptureSnapshot();
        double distance = sim.SystemModel.DistanceToBody(0, snapshot.Position, snapshot.SimTime);
        Assert.Equal(dockRadius, distance, precision: 6);
        Assert.True((snapshot.Position - start).Length > 1.0,
            "В локальном фрейме корабль должен двигаться вместе с планетой.");
    }

    [Fact]
    public void LocalFrame_IsNotUsedInNewtonian_PlanetMovesAwayFromShip()
    {
        var sim = new WorldSimulation(1234) { FlightMode = FlightMode.Newtonian };
        Vector3D bodyPosition = sim.SystemModel.BodyPosition(0, sim.SimTime);
        Vector3D shipPosition = sim.CaptureSnapshot().Position;
        Vector3D radial = shipPosition - bodyPosition;
        radial = radial.Length > 1e-9 ? radial.Normalized() : new Vector3D(1.0, 0.0, 0.0);
        double dockRadius = sim.SystemModel.DockRadius(0);
        Vector3D start = bodyPosition + (radial * dockRadius);

        sim.InitializeShip(start, Vector3D.Zero);
        for (int i = 0; i < 600; i++)
        {
            sim.Advance(Dt);
        }

        SimulationSnapshot snapshot = sim.CaptureSnapshot();
        double distance = sim.SystemModel.DistanceToBody(0, snapshot.Position, snapshot.SimTime);
        Assert.True(distance > 5.0,
            $"В Newtonian локального фрейма нет, планета должна уйти: distance={distance:0.000}.");
    }

    [Fact]
    public void LocalFrame_KeepsShipNearMovingStationHost_ForTenSeconds()
    {
        int systemIndex = FindStationSystemIndex(StationSeed);
        var sim = new WorldSimulation(StationSeed);
        sim.SetCurrentSystem(0, systemIndex);

        Vector3D stationStart = sim.SystemModel.StationPosition(sim.SimTime);
        Vector3D hostStart = sim.SystemModel.BodyPosition(0, sim.SimTime);
        double initialOffset = (stationStart - hostStart).Length;
        sim.InitializeShip(stationStart, Vector3D.Zero);

        for (int i = 0; i < 600; i++)
        {
            sim.Advance(Dt);
        }

        SimulationSnapshot snapshot = sim.CaptureSnapshot();
        double hostDistance = sim.SystemModel.DistanceToBody(0, snapshot.Position, snapshot.SimTime);
        Assert.True(hostDistance <= sim.SystemModel.LocalFrameRadius(0));
        Assert.Equal(initialOffset, hostDistance, precision: 6);
        Assert.True((snapshot.Position - stationStart).Length > 0.001,
            "Корабль рядом со станцией должен следовать за планетой-хозяином.");
        Assert.False(snapshot.Supercruise);
    }

    // ---------- Суперкруиз ----------

    [Fact]
    public void Supercruise_AcceleratesToMaxInFiveSeconds_AndCovers500Su()
    {
        var sim = new WorldSimulation(Seed);
        PlaceAtSafeCruiseStart(sim, CruiseNose);
        sim.Enqueue(new SetSupercruiseCommand(1, 0, true));
        sim.Enqueue(new MoveCommand(1, 1, 1.0, 0.0));

        for (int i = 0; i < 300; i++)
        {
            sim.Advance(Dt);
        }

        SimulationSnapshot snapshot = sim.CaptureSnapshot();
        Assert.True(snapshot.Supercruise);
        Assert.True(sim.SupercruiseActive);
        Assert.Equal(WorldSimulation.SupercruiseMaxSpeed, snapshot.Speed, precision: 9);
        Assert.Equal(WorldSimulation.SupercruiseMaxSpeed, snapshot.Velocity.Length, precision: 9);

        double travelled = (snapshot.Position - SafeCruisePosition).Length;
        Assert.InRange(travelled, 495.0, 505.0);

        Vector3D nose = snapshot.Orientation.Rotate(ShipAxes.Forward);
        Assert.Equal(1.0, Vector3D.Dot(snapshot.Velocity.Normalized(), nose), precision: 9);

        // 5 с полного газа: 0.05 массы/с * 5 = 0.25.
        Assert.Equal(50.0 - 0.25, snapshot.Fuel, precision: 9);
    }

    [Fact]
    public void Supercruise_BurnsFuelProportionalToThrottle()
    {
        var sim = new WorldSimulation(Seed);
        PlaceAtSafeCruiseStart(sim, CruiseNose);
        sim.Enqueue(new SetSupercruiseCommand(1, 0, true));
        sim.Enqueue(new MoveCommand(1, 1, 1.0, 0.0));
        for (int i = 0; i < 120; i++)
        {
            sim.Advance(Dt);
        }

        SimulationSnapshot fullThrottle = sim.CaptureSnapshot();
        Assert.Equal(80.0, fullThrottle.Speed, precision: 9);
        Assert.Equal(50.0 - (WorldSimulation.SupercruiseFuelRate * 2.0), fullThrottle.Fuel, precision: 9);

        sim.Enqueue(new MoveCommand(1, 2, 0.5, 0.0));
        for (int i = 0; i < 120; i++)
        {
            sim.Advance(Dt);
        }

        SimulationSnapshot halfThrottle = sim.CaptureSnapshot();
        Assert.Equal(120.0, halfThrottle.Speed, precision: 9);
        Assert.Equal(
            50.0 - (WorldSimulation.SupercruiseFuelRate * 2.0) - (WorldSimulation.SupercruiseFuelRate * 0.5 * 2.0),
            halfThrottle.Fuel,
            precision: 9);
    }

    [Fact]
    public void Supercruise_EngageIsRejectedInsideEnvelope()
    {
        var sim = new WorldSimulation(Seed);
        double starRadius = sim.SystemModel.StarRadius;
        sim.InitializeShip(new Vector3D(starRadius + 8.0, 0.0, 0.0), Vector3D.Zero);

        sim.Enqueue(new SetSupercruiseCommand(1, 0, true));
        sim.Advance(Dt);

        Assert.False(sim.SupercruiseActive);
        Assert.False(sim.CaptureSnapshot().Supercruise);
    }

    [Fact]
    public void Supercruise_EngageIsRejectedWhileDockedAtStation()
    {
        int systemIndex = FindStationSystemIndex(StationSeed);
        var sim = new WorldSimulation(StationSeed);
        sim.SetCurrentSystem(0, systemIndex);
        Vector3D station = sim.SystemModel.StationPosition(sim.SimTime);
        sim.InitializeShip(station, Vector3D.Zero);

        sim.Enqueue(new DockStationCommand(1, 0));
        sim.Enqueue(new SetSupercruiseCommand(1, 1, true));
        sim.Advance(Dt);

        Assert.True(sim.DockedStation);
        Assert.False(sim.SupercruiseActive);
    }

    [Fact]
    public void Supercruise_EngageIsRejectedWithZeroFuelInNewtonianAndWhenDestroyed()
    {
        var noFuel = new WorldSimulation(Seed, ShipPhysicsProfile.Default with { FuelMass = 0.0 });
        PlaceAtSafeCruiseStart(noFuel, CruiseNose);
        noFuel.Enqueue(new SetSupercruiseCommand(1, 0, true));
        noFuel.Advance(Dt);
        Assert.False(noFuel.SupercruiseActive);

        var newtonian = new WorldSimulation(Seed) { FlightMode = FlightMode.Newtonian };
        PlaceAtSafeCruiseStart(newtonian, CruiseNose);
        newtonian.Enqueue(new SetSupercruiseCommand(1, 0, true));
        newtonian.Advance(Dt);
        Assert.False(newtonian.SupercruiseActive);

        WorldSimulation? destroyed = null;
        for (ulong candidateSeed = 0; candidateSeed < 256 && destroyed is null; candidateSeed++)
        {
            var candidate = new WorldSimulation(candidateSeed);
            candidate.Enqueue(new JumpCommand(1, 0, 5));
            candidate.Advance(Dt);
            if (candidate.CaptureSnapshot().Destroyed)
            {
                destroyed = candidate;
            }
        }

        Assert.NotNull(destroyed);
        PlaceAtSafeCruiseStart(destroyed!, CruiseNose);
        destroyed!.Enqueue(new SetSupercruiseCommand(1, 1, true));
        destroyed.Advance(Dt);
        Assert.False(destroyed.SupercruiseActive);
    }

    [Fact]
    public void Supercruise_DisengageCommand_ReturnsToNormalSpeed()
    {
        var sim = new WorldSimulation(Seed);
        PlaceAtSafeCruiseStart(sim, CruiseNose);
        sim.Enqueue(new SetSupercruiseCommand(1, 0, true));
        sim.Enqueue(new MoveCommand(1, 1, 1.0, 0.0));
        for (int i = 0; i < 120; i++)
        {
            sim.Advance(Dt);
        }

        Assert.Equal(80.0, sim.Speed, precision: 9);
        Assert.True(sim.SupercruiseActive);

        sim.Enqueue(new SetSupercruiseCommand(1, 2, false));
        sim.Advance(Dt);

        SimulationSnapshot snapshot = sim.CaptureSnapshot();
        Assert.False(snapshot.Supercruise);
        Assert.Equal(ShipPhysicsProfile.Default.MaxSpeed, snapshot.Speed, precision: 9);
        Assert.Equal(ShipPhysicsProfile.Default.MaxSpeed, snapshot.Velocity.Length, precision: 9);
    }

    [Fact]
    public void Supercruise_AutoDropsAtBrakingEnvelopeBoundary()
    {
        var sim = new WorldSimulation(Seed);
        double starRadius = sim.SystemModel.StarRadius;
        Quaternion orientation = Quaternion.FromToRotation(ShipAxes.Forward, new Vector3D(0.0, 0.0, -1.0));
        sim.InitializeShip(SafeCruisePosition, Vector3D.Zero, orientation, Vector3D.Zero);
        sim.Enqueue(new SetSupercruiseCommand(1, 0, true));
        sim.Enqueue(new MoveCommand(1, 1, 1.0, 0.0));

        int guard = 0;
        do
        {
            sim.Advance(Dt);
            guard++;
        }
        while (sim.SupercruiseActive && guard < 1200);

        Assert.False(sim.SupercruiseActive);
        Assert.True(guard < 1200, "Суперкруиз должен автоматически сброситься у границы 16 SU.");
        SimulationSnapshot snapshot = sim.CaptureSnapshot();
        Assert.False(snapshot.Supercruise);
        Assert.True(snapshot.Speed <= ShipPhysicsProfile.Default.MaxSpeed + 1e-9);
        double clearance = snapshot.Position.Length - starRadius;
        Assert.InRange(clearance, 15.0, 17.0);
        Assert.True(snapshot.Fuel < 50.0);
    }

    [Fact]
    public void Supercruise_AutoDropsWhenFuelIsEmpty()
    {
        var sim = new WorldSimulation(Seed, ShipPhysicsProfile.Default with { FuelMass = 0.5 });
        PlaceAtSafeCruiseStart(sim, CruiseNose);
        sim.Enqueue(new SetSupercruiseCommand(1, 0, true));
        sim.Enqueue(new MoveCommand(1, 1, 1.0, 0.0));

        int guard = 0;
        do
        {
            sim.Advance(Dt);
            guard++;
        }
        while (sim.SupercruiseActive && guard < 1000);

        Assert.False(sim.SupercruiseActive);
        Assert.True(guard < 1000, "Суперкруиз должен автоматически сброситься при Fuel == 0.");
        SimulationSnapshot snapshot = sim.CaptureSnapshot();
        Assert.False(snapshot.Supercruise);
        Assert.Equal(0.0, snapshot.Fuel, precision: 9);
        Assert.Equal(ShipPhysicsProfile.Default.MaxSpeed, snapshot.Speed, precision: 9);
        Assert.True(snapshot.Position.Z > SafeCruisePosition.Z);
    }

    [Fact]
    public void Supercruise_ReplayWithCodecRoundTrip_IsDeterministic()
    {
        ReplayCommand[] commands =
        {
            new(0, new SetSupercruiseCommand(1, 0, true)),
            new(0, new MoveCommand(1, 1, 1.0, 0.0)),
            new(120, new MoveCommand(1, 2, 0.0, 0.0)),
            new(180, new SetSupercruiseCommand(1, 3, false)),
            new(240, new MoveCommand(1, 4, 1.0, 0.0)),
        };

        SimulationSnapshot first = RunSupercruiseManual(commands, out string firstHash);
        SimulationSnapshot second = RunSupercruiseManual(commands, out string secondHash);

        Assert.Equal(firstHash, secondHash);
        Assert.Equal(SnapshotDigest.Compute(first), firstHash);
        Assert.Equal(MessageCodec.EncodePayload(first), MessageCodec.EncodePayload(second));
        Assert.False(first.Supercruise);
        Assert.Equal(300, first.Tick);

        ReplayResult replayA = SimulationReplay.Run(Seed, Dt, 300, commands);
        ReplayResult replayB = SimulationReplay.Run(Seed, Dt, 300, commands);
        Assert.Equal(replayA.SnapshotHash, replayB.SnapshotHash);
        Assert.Equal(MessageCodec.EncodePayload(replayA.Snapshot), MessageCodec.EncodePayload(replayB.Snapshot));
    }

    [Fact]
    public void Supercruise_ChangesSnapshotAndDigest_ComparedToNormalFlight()
    {
        SimulationSnapshot cruise = RunShortFlight(engageSupercruise: true, out string cruiseHash);
        SimulationSnapshot normal = RunShortFlight(engageSupercruise: false, out string normalHash);

        Assert.NotEqual(cruiseHash, normalHash);
        Assert.True(cruise.Supercruise);
        Assert.False(normal.Supercruise);
        Assert.Equal(40.0, cruise.Speed, precision: 9);
        Assert.Equal(0.5, normal.Speed, precision: 9);
    }

    [Fact]
    public void Digest_V4_DependsOnSupercruiseField()
    {
        Assert.Equal("darkspace-snapshot-v4", SnapshotDigest.FormatVersion);
        SimulationSnapshot snapshot = new WorldSimulation(Seed).CaptureSnapshot();
        Assert.False(snapshot.Supercruise);
        Assert.NotEqual(
            SnapshotDigest.Compute(snapshot),
            SnapshotDigest.Compute(snapshot with { Supercruise = true }));
    }

    private static SimulationSnapshot RunShortFlight(bool engageSupercruise, out string hash)
    {
        var sim = new WorldSimulation(Seed);
        PlaceAtSafeCruiseStart(sim, CruiseNose);
        sim.Enqueue(new SetSupercruiseCommand(1, 0, engageSupercruise));
        sim.Enqueue(new MoveCommand(1, 1, 1.0, 0.0));
        for (int i = 0; i < 60; i++)
        {
            sim.Advance(Dt);
        }

        SimulationSnapshot snapshot = sim.CaptureSnapshot();
        hash = SnapshotDigest.Compute(snapshot);
        return snapshot;
    }

    private static SimulationSnapshot RunSupercruiseManual(ReplayCommand[] commands, out string hash)
    {
        var sim = new WorldSimulation(Seed);
        PlaceAtSafeCruiseStart(sim, CruiseNose);
        for (int tick = 0; tick < 300; tick++)
        {
            foreach (ReplayCommand entry in commands.Where(entry => entry.Tick == tick))
            {
                sim.Enqueue(CommandCodec.Decode(CommandCodec.Encode(entry.Command)));
            }

            sim.Advance(Dt);
        }

        SimulationSnapshot snapshot = sim.CaptureSnapshot();
        hash = SnapshotDigest.Compute(snapshot);
        return snapshot;
    }
}
