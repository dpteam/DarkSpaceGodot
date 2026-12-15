using DarkSpace.Core.Data;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Physics;
using DarkSpace.Core.Systems.Planets;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты навигации по системе V2: наведение, гравитация звезды, посадка/взлёт.</summary>
public sealed class NavigationDockingTests
{
    private const double Dt = 1.0 / 30.0;

    private static readonly ulong LandingWorldSeed = V2TestKit.FindWorldSeed(
        type => type != PlanetType.GasGiant && type != PlanetType.Ice,
        requireStation: true);

    [Fact]
    public void SetTarget_StoresValidIndex()
    {
        var sim = new WorldSimulation(1234);
        sim.Enqueue(new SetTargetCommand(1, 0, 0));
        sim.Advance(Dt);
        Assert.Equal(0, sim.TargetBodyIndex);
    }

    [Fact]
    public void SetTarget_InvalidIndex_ClearsTarget()
    {
        var sim = new WorldSimulation(1234);
        sim.Enqueue(new SetTargetCommand(1, 0, 0));
        sim.Advance(Dt);
        sim.Enqueue(new SetTargetCommand(1, 1, 9999));
        sim.Advance(Dt);
        Assert.Equal(-1, sim.TargetBodyIndex);
    }

    [Fact]
    public void Dock_WithoutTarget_DoesNothing()
    {
        var sim = new WorldSimulation(1234);
        sim.Enqueue(new DockCommand(1, 0));
        sim.Advance(Dt);
        Assert.Equal(-1, sim.DockedBodyIndex);
        Assert.Equal(LandingPhase.None, sim.LandingPhase);
    }

    [Fact]
    public void Dock_WhenFarFromTarget_DoesNothing()
    {
        var sim = new WorldSimulation(1234);
        sim.Enqueue(new SetTargetCommand(1, 0, 0));
        sim.InitializeShip(WorldSimulation.ShipSpawn, Vector3D.Zero);
        sim.Enqueue(new DockCommand(1, 1));
        sim.Advance(Dt);
        Assert.Equal(-1, sim.DockedBodyIndex);
        Assert.Equal(LandingPhase.None, sim.LandingPhase);
    }

    [Fact]
    public void Dock_InCorridor_StartsDescent_ThenLandsAndZeroesVelocity()
    {
        var sim = new WorldSimulation(LandingWorldSeed);
        (Vector3D start, Vector3D nose) = V2TestKit.PlanetNormalApproach(sim, 0, clearance: 10.0 * sim.SystemModel.BodyRadius(0));
        V2TestKit.PlaceAt(sim, start, nose, speed: 0.0);
        sim.Enqueue(new SetTargetCommand(1, 1_000_000, 0));
        sim.Enqueue(new DockCommand(1, 1_000_001));
        sim.Advance(Dt);

        Assert.Equal(LandingPhase.Descent, sim.LandingPhase);
        Assert.Equal(-1, sim.DockedBodyIndex);
        double fuelAfterStart = sim.Fuel;
        V2TestKit.Close(50.0 - LandingProfile.LandingFuelCost, fuelAfterStart, 1e-12);

        // Оставшиеся 8 с снижения (всего 240 тиков по 1/30).
        for (int i = 1; i < 240; i++)
        {
            sim.Advance(Dt);
        }

        SimulationSnapshot landed = sim.CaptureSnapshot();
        Assert.Equal(LandingPhase.Landed, landed.Landing.Phase);
        Assert.Equal(0, landed.DockedBodyIndex);
        Assert.Equal(0, landed.Landing.BodyIndex);
        Assert.Equal(0.0, landed.Velocity.Length, 9);
        Assert.Equal(0.0, landed.Speed, 9);
        Assert.Equal(0.0, landed.GForce.Length, 9);
        Assert.Equal(fuelAfterStart, landed.Fuel, 12);

        // Перелёт на 4 с вперёд: корабль следует за орбитой планеты.
        for (int i = 0; i < 120; i++)
        {
            sim.Advance(Dt);
        }

        SimulationSnapshot later = sim.CaptureSnapshot();
        Assert.Equal(0, later.DockedBodyIndex);
        Assert.Equal(LandingPhase.Landed, later.Landing.Phase);
        Assert.Equal(0.0, later.Speed, 9);
    }

    [Fact]
    public void TakeOff_WhileLanded_ReturnsToNormalFlight()
    {
        var sim = new WorldSimulation(LandingWorldSeed);
        StarSystemModel model = sim.SystemModel;
        (Vector3D start, Vector3D nose) = V2TestKit.PlanetNormalApproach(sim, 0, clearance: 10.0 * model.BodyRadius(0));
        V2TestKit.PlaceAt(sim, start, nose, speed: 0.0);
        sim.Enqueue(new SetTargetCommand(1, 1_000_000, 0));
        sim.Enqueue(new DockCommand(1, 1_000_001));
        for (int i = 0; i < 240; i++)
        {
            sim.Advance(Dt);
        }

        Assert.Equal(LandingPhase.Landed, sim.LandingPhase);
        double fuelLanded = sim.Fuel;

        sim.Enqueue(new TakeOffCommand(1, 1_000_002));
        sim.Advance(Dt);
        Assert.Equal(LandingPhase.Takeoff, sim.LandingPhase);
        Assert.Equal(-1, sim.DockedBodyIndex);
        V2TestKit.Close(fuelLanded - LandingProfile.TakeoffFuelCost, sim.Fuel, 1e-12);

        for (int i = 1; i < 120; i++)
        {
            sim.Advance(Dt);
        }

        SimulationSnapshot released = sim.CaptureSnapshot();
        Assert.Equal(LandingPhase.None, released.Landing.Phase);
        Assert.Equal(-1, released.DockedBodyIndex);
        Assert.Equal(0.0, released.Speed, 9);
        V2TestKit.Relative(40.0 * model.BodyRadius(0),
            model.DistanceToBody(0, released.Position, released.SimTime), 1e-6);
    }

    [Fact]
    public void Gravity_PullsShipTowardStar()
    {
        var sim = new WorldSimulation(777) { FlightMode = FlightMode.Newtonian, ApproachAssistEnabled = false };
        // Точка над плоскостью планет на 1.5 AU от звезды: планетная гравитация пренебрежима,
        // звезда замедляет удаляющийся радиально корабль.
        sim.InitializeShip(new Vector3D(0.0, 0.0, 1.5), Vector3D.Zero);
        for (int i = 0; i < 120; i++) // 4 с тяги «вверх» (локальный Up = +Z = наружу)
        {
            sim.Enqueue(new MoveCommand(1, i, 0.0, 0.0, 1.0));
            sim.Advance(Dt);
        }

        double speedBefore = sim.CaptureSnapshot().Velocity.Length;
        double radialBefore = sim.CaptureSnapshot().Position.Length;

        for (int i = 0; i < 120; i++) // 4 с свободного полёта
        {
            sim.Enqueue(new MoveCommand(1, 1000 + i, 0.0, 0.0, 0.0));
            sim.Advance(Dt);
        }

        SimulationSnapshot after = sim.CaptureSnapshot();
        Assert.False(after.Destroyed);
        Assert.True(after.Position.Length > radialBefore, "Корабль должен продолжать удаляться от звезды.");
        Assert.True(after.Velocity.Length < speedBefore, "Гравитация звезды должна замедлять удаляющийся корабль.");
    }

    [Fact]
    public void Determinism_WithNavigation_IsStable()
    {
        Assert.Equal(RunScript(), RunScript());
    }

    private static string RunScript()
    {
        var sim = new WorldSimulation(0x4E4156UL) { ApproachAssistEnabled = false };
        sim.InitializeShip(WorldSimulation.ShipSpawn, Vector3D.Zero);
        sim.Enqueue(new SetTargetCommand(1, 0, 1));
        sim.Enqueue(new MoveCommand(1, 1, 0.3, 0.2, -0.1));
        for (int i = 0; i < 90; i++)
        {
            sim.Advance(Dt);
        }

        sim.Enqueue(new DockCommand(1, 2));
        sim.Advance(Dt);

        SimulationSnapshot snap = sim.CaptureSnapshot();
        return $"{snap.Tick}|{snap.SimTime:0.000}|{snap.Position.X:0.000000000},{snap.Position.Y:0.000000000},{snap.Position.Z:0.000000000}|" +
               $"{snap.Velocity.Length:0.000000000}|{snap.TargetBodyIndex}|{snap.DockedBodyIndex}|{snap.Landing.Phase}";
    }
}
