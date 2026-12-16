using DarkSpace.Core.Data;
using DarkSpace.Core.Landing;
using DarkSpace.Core.Network;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Physics;
using DarkSpace.Core.Systems.Planets;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты детерминированной посадки/взлёта V2, площадки, таймлайнов и ограничений команд.</summary>
public sealed class LandingTests
{
    private static readonly ulong LandingWorldSeed = V2TestKit.FindWorldSeed(
        type => type != PlanetType.GasGiant && type != PlanetType.Ice,
        requireStation: true);

    private static WorldSimulation StartDescent(ulong seed, out LandingSite expectedSite, double clearanceFactor = 10.0)
    {
        var sim = new WorldSimulation(seed);
        StarSystemModel model = sim.SystemModel;
        (Vector3D start, Vector3D nose) = V2TestKit.PlanetNormalApproach(sim, 0, clearance: clearanceFactor * model.BodyRadius(0));
        V2TestKit.PlaceAt(sim, start, nose, speed: 0.0);
        Vector3D bodyPosition = model.BodyPosition(0, sim.SimTime);
        Vector3D approachDir = (start - bodyPosition).Normalized();
        expectedSite = LandingSiteGenerator.Resolve(model.Body(0), approachDir);
        sim.Enqueue(new SetTargetCommand(1, 0, 0));
        sim.Enqueue(new DockCommand(1, 1));
        return sim;
    }

    [Fact]
    public void DockCommand_StartsDescent_ReachesLandedAfterEightSeconds_OnSurfaceElevation()
    {
        WorldSimulation sim = StartDescent(LandingWorldSeed, out LandingSite site);
        StarSystemModel model = sim.SystemModel;
        double radius = model.BodyRadius(0);

        sim.Advance(V2TestKit.Dt60);
        SimulationSnapshot first = sim.CaptureSnapshot();
        Assert.Equal(LandingPhase.Descent, first.Landing.Phase);
        Assert.Equal(0, first.Landing.BodyIndex);
        Assert.Equal(-1, first.DockedBodyIndex);
        Assert.False(first.DockedStation);
        V2TestKit.Close(50.0 - LandingProfile.LandingFuelCost, first.Fuel, 1e-12);
        Assert.True(first.Landing.Progress > 0.0 && first.Landing.Progress < 0.01);
        Assert.True(first.Landing.AltitudeKm > 1000.0);
        Assert.Equal(0.0, first.Speed, 12);
        Assert.Equal(0.0, first.GForce.Length, 12);
        Assert.Equal(0.0, first.Velocity.Length, 12);

        double maxHeat = 0.0;
        for (int tick = 1; tick < 480; tick++)
        {
            sim.Advance(V2TestKit.Dt60);
            SimulationSnapshot s = sim.CaptureSnapshot();
            Assert.InRange(s.Landing.EntryHeat, 0.0, 1.0);
            Assert.InRange(s.Landing.Progress, 0.0, 1.0);
            Assert.True(s.Landing.AltitudeKm >= 0.0);
            maxHeat = Math.Max(maxHeat, s.Landing.EntryHeat);
            if (tick < 479)
            {
                Assert.Equal(LandingPhase.Descent, s.Landing.Phase);
                Assert.Equal(-1, s.DockedBodyIndex);
            }
        }

        Assert.True(maxHeat > 0.1, "На входе в атмосферу должен быть нагрев обшивки.");
        SimulationSnapshot landed = sim.CaptureSnapshot();
        Assert.Equal(LandingPhase.Landed, landed.Landing.Phase);
        Assert.Equal(0, landed.Landing.BodyIndex);
        Assert.Equal(0, landed.DockedBodyIndex);
        Assert.False(landed.DockedStation);
        V2TestKit.Close(1.0, landed.Landing.Progress, 1e-12);
        V2TestKit.Close(0.0, landed.Landing.AltitudeKm, 1e-12);
        V2TestKit.Close(0.0, landed.Landing.EntryHeat, 1e-12);
        V2TestKit.Close(model.Body(0).Planet.Gravity, landed.Landing.SurfaceGravityG, 1e-12);
        Assert.Equal(0.0, landed.Speed, 12);
        Assert.Equal(0.0, landed.Velocity.Length, 12);
        Assert.Equal(0.0, landed.GForce.Length, 12);

        double surfaceDistance = model.DistanceToBody(0, landed.Position, landed.SimTime);
        double maxElevationAu = PlanetTerrain.MaxElevationKm / ScaleModelV2.AuKm;
        Assert.InRange(surfaceDistance, radius - 1e-12, radius + maxElevationAu + 1e-9);
        V2TestKit.Close(radius + site.ElevationAu, surfaceDistance, 1e-9, "корабль на R + Elevation, не в центре");

        Assert.Equal(site.LatitudeDeg, landed.Landing.SiteLatitudeDeg);
        Assert.Equal(site.LongitudeDeg, landed.Landing.SiteLongitudeDeg);
        Assert.Equal(site.HeadingDeg, landed.Landing.SiteHeadingDeg);
        Assert.Equal(site.Seed, landed.Landing.SiteSeed);
        Assert.Equal(site.Kind, landed.Landing.SiteKind);
    }

    [Fact]
    public void LandedShip_FollowsPlanetOrbit_AndIgnoresFlightCommands()
    {
        WorldSimulation sim = StartDescent(LandingWorldSeed, out _);
        StarSystemModel model = sim.SystemModel;
        for (int tick = 0; tick < 480; tick++)
        {
            sim.Advance(V2TestKit.Dt60);
        }

        SimulationSnapshot landed = sim.CaptureSnapshot();
        Assert.Equal(LandingPhase.Landed, landed.Landing.Phase);
        double dockedDistance = model.DistanceToBody(0, landed.Position, landed.SimTime);

        // Move/Rotate/SetTarget/Dock/Jump/Supercruise в Landed игнорируются.
        double fuelBefore = sim.Fuel;
        sim.Enqueue(new MoveCommand(1, 10, 1.0, 0.3, 0.2));
        sim.Enqueue(new RotateCommand(1, 11, 0.5, 0.2, 0.4));
        sim.Enqueue(new SetTargetCommand(1, 12, -1));
        sim.Enqueue(new DockCommand(1, 13));
        sim.Enqueue(new DockStationCommand(1, 14));
        sim.Enqueue(new JumpCommand(1, 15, 5));
        sim.Enqueue(new SetSupercruiseCommand(1, 16, true));
        for (int tick = 0; tick < 600; tick++)
        {
            sim.Advance(V2TestKit.Dt60);
        }

        SimulationSnapshot later = sim.CaptureSnapshot();
        Assert.Equal(LandingPhase.Landed, later.Landing.Phase);
        Assert.Equal(0, later.DockedBodyIndex);
        Assert.False(later.DockedStation);
        Assert.Equal(0, later.TargetBodyIndex);
        Assert.Equal(0, later.GalaxyIndex);
        Assert.Equal(fuelBefore, later.Fuel, 12);
        Assert.Equal(0.0, later.Speed, 12);
        Assert.Equal(0.0, later.Velocity.Length, 12);
        Assert.Equal(0.0, later.GForce.Length, 12);
        Assert.Equal(0.0, later.Thrust.Length, 12);
        Assert.Equal(0.0, later.Rotation.Length, 12);
        V2TestKit.Close(1.0, later.Orientation.Length, 1e-12);
        V2TestKit.Close(dockedDistance, model.DistanceToBody(0, later.Position, later.SimTime), 1e-9);
        Assert.True((later.Position - landed.Position).Length > model.BodyRadius(0),
            "Севший корабль должен двигаться по орбите планеты.");
    }

    [Fact]
    public void TakeOffCommand_FliesTo40R_AndReturnsToNormalFlight()
    {
        WorldSimulation sim = StartDescent(LandingWorldSeed, out _);
        StarSystemModel model = sim.SystemModel;
        double radius = model.BodyRadius(0);
        for (int tick = 0; tick < 480; tick++)
        {
            sim.Advance(V2TestKit.Dt60);
        }

        Assert.Equal(LandingPhase.Landed, sim.LandingPhase);
        double fuelAfterLanding = sim.Fuel;
        V2TestKit.Close(50.0 - LandingProfile.LandingFuelCost, fuelAfterLanding, 1e-12);

        sim.Enqueue(new TakeOffCommand(1, 100));
        sim.Advance(V2TestKit.Dt60);
        SimulationSnapshot first = sim.CaptureSnapshot();
        Assert.Equal(LandingPhase.Takeoff, first.Landing.Phase);
        Assert.Equal(-1, first.DockedBodyIndex);
        V2TestKit.Close(fuelAfterLanding - LandingProfile.TakeoffFuelCost, first.Fuel, 1e-12);
        Assert.True(first.Landing.AltitudeKm > 0.0);

        double previousAltitude = first.Landing.AltitudeKm;
        for (int tick = 1; tick < 240; tick++)
        {
            sim.Advance(V2TestKit.Dt60);
            SimulationSnapshot s = sim.CaptureSnapshot();
            if (tick < 239)
            {
                Assert.Equal(LandingPhase.Takeoff, s.Landing.Phase);
                Assert.True(s.Landing.AltitudeKm >= previousAltitude - 1e-9, "Высота на взлёте не должна убывать.");
                previousAltitude = s.Landing.AltitudeKm;
                Assert.Equal(0.0, s.Landing.EntryHeat, 12);
            }
        }

        SimulationSnapshot released = sim.CaptureSnapshot();
        Assert.Equal(LandingPhase.None, released.Landing.Phase);
        Assert.Equal(-1, released.Landing.BodyIndex);
        V2TestKit.Close(0.0, released.Landing.Progress, 12);
        Assert.Equal(-1, released.DockedBodyIndex);
        Assert.False(released.DockedStation);
        Assert.Equal(0.0, released.Speed, 12);
        Assert.Equal(0.0, released.GForce.Length, 12);
        double distance = model.DistanceToBody(0, released.Position, released.SimTime);
        V2TestKit.Relative(40.0 * radius, distance, 1e-10, "после взлёта корабль на 40R");

        // Следующие тики — обычный полёт; у хозяина станции точка 40R лежит в локальном фрейме,
        // поэтому корабль остаётся на 40R с нулевой относительной скоростью (без скачка).
        for (int tick = 0; tick < 120; tick++)
        {
            sim.Advance(V2TestKit.Dt60);
        }

        SimulationSnapshot coast = sim.CaptureSnapshot();
        Assert.Equal(LandingPhase.None, coast.Landing.Phase);
        Assert.Equal(0.0, coast.Speed, 9);
        V2TestKit.Relative(40.0 * radius, model.DistanceToBody(0, coast.Position, coast.SimTime), 1e-6);
        Assert.False(coast.Destroyed);
    }

    [Fact]
    public void DockCommand_RejectsInvalidConditions()
    {
        // 1) Вне коридора 40R.
        {
            var sim = new WorldSimulation(LandingWorldSeed);
            StarSystemModel model = sim.SystemModel;
            (Vector3D start, Vector3D nose) = V2TestKit.PlanetNormalApproach(sim, 0, clearance: 50.0 * model.BodyRadius(0));
            V2TestKit.PlaceAt(sim, start, nose, speed: 0.0);
            sim.Enqueue(new SetTargetCommand(1, 0, 0));
            sim.Enqueue(new DockCommand(1, 1));
            sim.Advance(V2TestKit.Dt60);
            Assert.Equal(LandingPhase.None, sim.LandingPhase);
            Assert.Equal(-1, sim.DockedBodyIndex);
            V2TestKit.Close(50.0, sim.Fuel, 1e-12);
        }

        // 2) Газовый гигант.
        {
            ulong gasSeed = V2TestKit.FindWorldSeed(type => type == PlanetType.GasGiant, requireStation: false);
            var sim = new WorldSimulation(gasSeed);
            StarSystemModel model = sim.SystemModel;
            (Vector3D start, Vector3D nose) = V2TestKit.PlanetNormalApproach(sim, 0, clearance: 5.0 * model.BodyRadius(0));
            V2TestKit.PlaceAt(sim, start, nose, speed: 0.0);
            sim.Enqueue(new SetTargetCommand(1, 0, 0));
            sim.Enqueue(new DockCommand(1, 1));
            sim.Advance(V2TestKit.Dt60);
            Assert.Equal(LandingPhase.None, sim.LandingPhase);
            Assert.Equal(-1, sim.DockedBodyIndex);
            V2TestKit.Close(50.0, sim.Fuel, 1e-12);
        }

        // 3) Без цели.
        {
            WorldSimulation sim = StartDescent(LandingWorldSeed, out _);
            var simNoTarget = new WorldSimulation(LandingWorldSeed);
            StarSystemModel model = simNoTarget.SystemModel;
            (Vector3D start, Vector3D nose) = V2TestKit.PlanetNormalApproach(simNoTarget, 0, clearance: 10.0 * model.BodyRadius(0));
            V2TestKit.PlaceAt(simNoTarget, start, nose, speed: 0.0);
            simNoTarget.Enqueue(new DockCommand(1, 1));
            simNoTarget.Advance(V2TestKit.Dt60);
            Assert.Equal(LandingPhase.None, simNoTarget.LandingPhase);
            Assert.NotNull(sim);
        }

        // 4) Недостаточно топлива для посадки + резерва взлёта: отказ; ровно сумма — успех с резервом взлёта.
        {
            double dockNeed = LandingProfile.LandingFuelCost + LandingProfile.TakeoffFuelCost;
            ShipPhysicsProfile lowFuel = ShipPhysicsProfile.Default with { FuelMass = dockNeed - 0.001 };
            var sim = new WorldSimulation(LandingWorldSeed, lowFuel);
            StarSystemModel model = sim.SystemModel;
            (Vector3D start, Vector3D nose) = V2TestKit.PlanetNormalApproach(sim, 0, clearance: 10.0 * model.BodyRadius(0));
            V2TestKit.PlaceAt(sim, start, nose, speed: 0.0);
            sim.Enqueue(new SetTargetCommand(1, 0, 0));
            sim.Enqueue(new DockCommand(1, 1));
            sim.Advance(V2TestKit.Dt60);
            Assert.Equal(LandingPhase.None, sim.LandingPhase);
            V2TestKit.Close(dockNeed - 0.001, sim.Fuel, 1e-12);

            ShipPhysicsProfile exactFuel = ShipPhysicsProfile.Default with { FuelMass = dockNeed };
            var exact = new WorldSimulation(LandingWorldSeed, exactFuel);
            (Vector3D start2, Vector3D nose2) = V2TestKit.PlanetNormalApproach(exact, 0, clearance: 10.0 * exact.SystemModel.BodyRadius(0));
            V2TestKit.PlaceAt(exact, start2, nose2, speed: 0.0);
            exact.Enqueue(new SetTargetCommand(1, 0, 0));
            exact.Enqueue(new DockCommand(1, 1));
            exact.Advance(V2TestKit.Dt60);
            Assert.Equal(LandingPhase.Descent, exact.LandingPhase);
            V2TestKit.Close(
                LandingProfile.TakeoffFuelCost,
                exact.Fuel,
                1e-12,
                "после посадки остаётся ровно резерв взлёта");
            for (int tick = 0; tick < 480; tick++)
            {
                exact.Advance(V2TestKit.Dt60);
            }

            Assert.Equal(LandingPhase.Landed, exact.LandingPhase);
            exact.Enqueue(new TakeOffCommand(1, 2));
            exact.Advance(V2TestKit.Dt60);
            Assert.Equal(LandingPhase.Takeoff, exact.LandingPhase);
            V2TestKit.Close(0.0, exact.Fuel, 1e-12);
        }
    }

    [Fact]
    public void DockCommand_DuringApproach_CancelsRefundsFuel_AndFlightResumes()
    {
        WorldSimulation sim = StartDescent(LandingWorldSeed, out _);
        for (int tick = 0; tick < 30; tick++)
        {
            sim.Advance(V2TestKit.Dt60);
        }

        SimulationSnapshot descending = sim.CaptureSnapshot();
        Assert.Equal(LandingPhase.Descent, descending.Landing.Phase);
        Assert.True(descending.Landing.Progress < LandingPresentation.ApproachEndProgress);
        Assert.True(LandingPresentation.IsCancellable(descending.Landing.Phase, descending.Landing.Progress));
        V2TestKit.Close(50.0 - LandingProfile.LandingFuelCost, descending.Fuel, 1e-12);

        sim.Enqueue(new DockCommand(1, 100));
        sim.Advance(V2TestKit.Dt60);
        SimulationSnapshot cancelled = sim.CaptureSnapshot();
        Assert.Equal(LandingPhase.None, cancelled.Landing.Phase);
        Assert.Equal(-1, cancelled.Landing.BodyIndex);
        Assert.Equal(-1, cancelled.DockedBodyIndex);
        Assert.False(cancelled.Destroyed);
        V2TestKit.Close(50.0, cancelled.Fuel, 1e-12);
        Assert.Contains(cancelled.Notices, n => n.Code == "landing-cancelled");
        Assert.True(double.IsFinite(cancelled.Speed) && cancelled.Speed < 0.01);

        // После отмены снова работает обычный полёт: тяга разгоняет корабль.
        sim.Enqueue(new MoveCommand(1, 101, 1.0, 0.0, 0.0));
        for (int tick = 0; tick < 10; tick++)
        {
            sim.Advance(V2TestKit.Dt60);
        }

        SimulationSnapshot resumed = sim.CaptureSnapshot();
        Assert.Equal(LandingPhase.None, resumed.Landing.Phase);
        Assert.True(resumed.Speed > 0.0, "После отмены захода корабль должен снова слушаться управления.");
        Assert.True(resumed.Fuel < 50.0);
    }

    [Fact]
    public void DockCommand_AfterPointOfNoReturn_DoesNotCancel()
    {
        WorldSimulation sim = StartDescent(LandingWorldSeed, out _);
        for (int tick = 0; tick < 130; tick++)
        {
            sim.Advance(V2TestKit.Dt60);
        }

        SimulationSnapshot descending = sim.CaptureSnapshot();
        Assert.Equal(LandingPhase.Descent, descending.Landing.Phase);
        Assert.True(descending.Landing.Progress >= LandingPresentation.ApproachEndProgress);
        Assert.False(LandingPresentation.IsCancellable(descending.Landing.Phase, descending.Landing.Progress));
        double fuelBefore = sim.Fuel;

        sim.Enqueue(new DockCommand(1, 100));
        sim.Advance(V2TestKit.Dt60);
        SimulationSnapshot stillDescending = sim.CaptureSnapshot();
        Assert.Equal(LandingPhase.Descent, stillDescending.Landing.Phase);
        V2TestKit.Close(fuelBefore, stillDescending.Fuel, 1e-12);
        Assert.Contains(stillDescending.Notices, n => n.Code == "planet-dock-busy");

        for (int tick = 0; tick < 360; tick++)
        {
            sim.Advance(V2TestKit.Dt60);
        }

        Assert.Equal(LandingPhase.Landed, sim.LandingPhase);
        Assert.Equal(0, sim.DockedBodyIndex);
    }

    [Fact]
    public void DockCommand_WorksInNewtonianMode_AutopilotIgnoresGravity()
    {
        var sim = new WorldSimulation(LandingWorldSeed) { FlightMode = FlightMode.Newtonian };
        StarSystemModel model = sim.SystemModel;
        (Vector3D start, Vector3D nose) = V2TestKit.PlanetNormalApproach(sim, 0, clearance: 10.0 * model.BodyRadius(0));
        V2TestKit.PlaceAt(sim, start, nose, speed: 0.0);
        sim.Enqueue(new SetTargetCommand(1, 0, 0));
        sim.Enqueue(new DockCommand(1, 1));
        sim.Advance(V2TestKit.Dt60);
        Assert.Equal(LandingPhase.Descent, sim.LandingPhase);

        for (int tick = 1; tick < 480; tick++)
        {
            sim.Advance(V2TestKit.Dt60);
        }

        SimulationSnapshot landed = sim.CaptureSnapshot();
        Assert.Equal(LandingPhase.Landed, landed.Landing.Phase);
        Assert.Equal(0, landed.DockedBodyIndex);
        Assert.False(landed.Destroyed);
        V2TestKit.Close(model.BodyRadius(0) + sim.CurrentLandingSite!.Value.ElevationAu,
            model.DistanceToBody(0, landed.Position, landed.SimTime), 1e-9);
    }

    [Fact]
    public void TakeOffCommand_OutsideLanded_IsIgnored()
    {
        var sim = new WorldSimulation(LandingWorldSeed);
        sim.InitializeShip(WorldSimulation.ShipSpawn, Vector3D.Zero);
        sim.Enqueue(new TakeOffCommand(1, 0));
        sim.Advance(V2TestKit.Dt60);
        Assert.Equal(LandingPhase.None, sim.LandingPhase);
        Assert.Equal(-1, sim.DockedBodyIndex);
        V2TestKit.Close(50.0, sim.Fuel, 1e-12);
    }

    [Fact]
    public void Descent_IgnoresFlightCommands_AndJump()
    {
        WorldSimulation sim = StartDescent(LandingWorldSeed, out _);
        sim.Advance(V2TestKit.Dt60);
        double fuelBefore = sim.Fuel;
        sim.Enqueue(new MoveCommand(1, 2, 1.0, 0.0, 0.0));
        sim.Enqueue(new RotateCommand(1, 3, 1.0, 1.0, 1.0));
        sim.Enqueue(new SetTargetCommand(1, 4, -1));
        sim.Enqueue(new JumpCommand(1, 5, 5));
        sim.Enqueue(new SetSupercruiseCommand(1, 6, true));
        double progressBefore = sim.LandingProgress;
        for (int tick = 0; tick < 60; tick++)
        {
            sim.Advance(V2TestKit.Dt60);
        }

        SimulationSnapshot snapshot = sim.CaptureSnapshot();
        Assert.Equal(LandingPhase.Descent, snapshot.Landing.Phase);
        Assert.Equal(0, snapshot.TargetBodyIndex);
        Assert.Equal(0, snapshot.GalaxyIndex);
        Assert.Equal(fuelBefore, snapshot.Fuel, 12);
        Assert.Equal(0.0, snapshot.Thrust.Length, 12);
        Assert.Equal(0.0, snapshot.Rotation.Length, 12);
        Assert.True(snapshot.Landing.Progress > progressBefore + 0.1);
    }

    [Fact]
    public void InitializeShip_AndSetCurrentSystem_ResetLandingState()
    {
        WorldSimulation sim = StartDescent(LandingWorldSeed, out _);
        for (int tick = 0; tick < 30; tick++)
        {
            sim.Advance(V2TestKit.Dt60);
        }

        Assert.Equal(LandingPhase.Descent, sim.LandingPhase);
        sim.InitializeShip(WorldSimulation.ShipSpawn, Vector3D.Zero);
        Assert.Equal(LandingPhase.None, sim.LandingPhase);
        SimulationSnapshot reset = sim.CaptureSnapshot();
        Assert.Equal(LandingPhase.None, reset.Landing.Phase);
        Assert.Equal(-1, reset.Landing.BodyIndex);
        Assert.Equal(0.0, reset.Landing.Progress, 12);
        Assert.Equal(0UL, reset.Landing.SiteSeed);

        WorldSimulation sim2 = StartDescent(LandingWorldSeed, out _);
        for (int tick = 0; tick < 480; tick++)
        {
            sim2.Advance(V2TestKit.Dt60);
        }

        Assert.Equal(LandingPhase.Landed, sim2.LandingPhase);
        sim2.SetCurrentSystem(0, 0);
        Assert.Equal(LandingPhase.None, sim2.LandingPhase);
        Assert.Equal(-1, sim2.DockedBodyIndex);
        Assert.Equal(LandingPhase.None, sim2.CaptureSnapshot().Landing.Phase);
    }

    [Fact]
    public void LandingSite_IsDeterministic_AndWaterWorldsRespectElevationRule()
    {
        foreach (PlanetType type in Enum.GetValues<PlanetType>())
        {
            var planet = new PlanetData("P", type, 1.0, "a", 0.0, false, false, false, Array.Empty<string>(), "d", 0x5EED1234UL + (ulong)type);
            Vector3D dir = new Vector3D(0.3, -0.5, 0.8).Normalized();
            double first = PlanetTerrain.Elevation01(planet, dir);
            double second = PlanetTerrain.Elevation01(planet, dir);
            Assert.Equal(first, second);
            Assert.InRange(first, 0.0, 1.0);
            V2TestKit.Close(second * PlanetTerrain.MaxElevationKm, PlanetTerrain.ElevationKm(planet, dir), 1e-15);

            var body = new SystemBody(0, new OrbitData(0, 1.0, 0.05, 0.0, 0.0, 0.0, 0.0, 600.0, 1UL), planet, ScaleModelV2.PlanetRadiusAu(type));
            LandingSite siteA = LandingSiteGenerator.Resolve(body, dir);
            LandingSite siteB = LandingSiteGenerator.Resolve(body, dir);
            Assert.Equal(siteA, siteB);
            Assert.InRange(siteA.LatitudeDeg, -90.0, 90.0);
            Assert.InRange(siteA.LongitudeDeg, -180.0, 180.0);
            Assert.InRange(siteA.HeadingDeg, 0.0, 359.0);
            Assert.InRange(siteA.ElevationKm, 0.0, PlanetTerrain.MaxElevationKm);
            V2TestKit.Close(1.0, siteA.Direction.Length, 1e-12);
            V2TestKit.Close(siteA.ElevationKm / ScaleModelV2.AuKm, siteA.ElevationAu, 1e-18);

            if (type is PlanetType.Oceanic or PlanetType.Jungle)
            {
                if (siteA.Kind == LandingSiteKind.OpenGround)
                {
                    Assert.True(PlanetTerrain.Elevation01(planet, siteA.Direction) >= LandingSiteGenerator.WaterMinElevation01 - 1e-12);
                }
                else
                {
                    V2TestKit.Close(0.62 * PlanetTerrain.MaxElevationKm, siteA.ElevationKm, 1e-12);
                }
            }
            else
            {
                Assert.Equal(LandingSiteKind.OpenGround, siteA.Kind);
            }
        }
    }

    [Fact]
    public void LandingProfile_TimelinesAreBoundedAndMonotonic()
    {
        const double startClearance = 0.001;
        double radius = ScaleModelV2.EarthRadiusAu;
        double previousAltitude = double.MaxValue;
        for (int i = 0; i <= 80; i++)
        {
            double t = i * LandingProfile.DescentDuration / 80.0;
            DescentSample sample = LandingProfile.SampleDescent(t, startClearance, radius, PlanetType.Oceanic);
            Assert.InRange(sample.Progress, 0.0, 1.0);
            Assert.InRange(sample.EntryHeat, 0.0, 1.0);
            Assert.True(sample.AltitudeKm >= 0.0);
            Assert.True(sample.AltitudeKm <= previousAltitude + 1e-12, "Высота снижения должна не возрастать.");
            previousAltitude = sample.AltitudeKm;
            V2TestKit.Close(sample.AltitudeAu * ScaleModelV2.AuKm, sample.AltitudeKm, 1e-9);
        }

        DescentSample end = LandingProfile.SampleDescent(LandingProfile.DescentDuration, startClearance, radius, PlanetType.Oceanic);
        V2TestKit.Close(0.0, end.AltitudeKm, 1e-12);
        V2TestKit.Close(1.0, end.Progress, 1e-12);
        V2TestKit.Close(0.0, end.EntryHeat, 1e-12);
        DescentSample highStart = LandingProfile.SampleDescent(
            LandingProfile.EntryEnd,
            startClearance,
            radius,
            PlanetType.Oceanic);
        V2TestKit.Close(LandingProfile.DescentAltitudeKm, highStart.AltitudeKm, 1e-9);

        double previousTakeoff = -1.0;
        for (int i = 0; i <= 40; i++)
        {
            double t = i * LandingProfile.TakeoffDuration / 40.0;
            TakeoffSample sample = LandingProfile.SampleTakeoff(t, radius, PlanetType.Oceanic);
            Assert.InRange(sample.Progress, 0.0, 1.0);
            Assert.Equal(0.0, sample.EntryHeat, 12);
            Assert.True(sample.AltitudeKm >= previousTakeoff - 1e-9, "Высота взлёта должна не убывать.");
            Assert.True(sample.AltitudeAu >= 0.0);
            previousTakeoff = sample.AltitudeKm;
        }

        TakeoffSample takeoffEnd = LandingProfile.SampleTakeoff(LandingProfile.TakeoffDuration, radius, PlanetType.Oceanic);
        V2TestKit.Close(39.0 * radius, takeoffEnd.AltitudeAu, 1e-12);
        V2TestKit.Close(1.0, takeoffEnd.Progress, 1e-12);
    }
}
