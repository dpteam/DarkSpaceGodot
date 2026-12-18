using DarkSpace.Core.Data;
using DarkSpace.Core.Generation;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Simulation.Run;
using DarkSpace.Core.Simulation.Start;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Physics;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Бесшовный старт смены: план старта (док станции + 3D-хаб поверх того же полёта) и доковое
/// размещение корабля в ядре — без отдельной сцены, интро-карточки и шторки станция → космос.
/// </summary>
/// <remarks>
/// Тесты чистые (без Godot): проверяют план, фазы и физику дока. Сцена полёта только применяет
/// план (<c>SystemFlightView</c>), поэтому регрессии здесь ловятся без запуска движка.
/// </remarks>
public sealed class SeamlessStartTests
{
    private const ulong Seed = 0x571A7104UL;
    private const double Dt = 1.0 / 60.0;

    [Fact]
    public void SeamlessPlan_IsDeterministicForSameSeed()
    {
        RunStartPlan first = RunStartPlan.Seamless(Seed);
        RunStartPlan second = RunStartPlan.Seamless(Seed);

        Assert.Equal(first, second);
        Assert.Equal(RunStartPlan.Standard(Seed), RunStartPlan.Standard(Seed));
    }

    [Fact]
    public void SeamlessPlan_StartsDockedWithStationHubAndWithoutCutscene()
    {
        RunStartPlan plan = RunStartPlan.Seamless(Seed);

        Assert.True(plan.StartDocked, "Бесшовный старт должен начинаться в доке станции.");
        Assert.True(plan.OpenStationHub, "3D-хаб станции открывается оверлеем в той же сцене.");
        Assert.True(plan.IsSeamless);
        Assert.NotEmpty(plan.StationName);
        Assert.Equal(StartingSystemSelector.Select(Seed).SystemIndex, plan.SystemIndex);

        RunStartPlan standard = RunStartPlan.Standard(Seed);
        Assert.False(standard.StartDocked);
        Assert.False(standard.OpenStationHub);
        Assert.False(standard.IsSeamless);
        Assert.Equal(plan.StationName, standard.StationName);
    }

    [Fact]
    public void SeamlessPlan_MatchesGeneratedStartStation()
    {
        RunStartPlan plan = RunStartPlan.Seamless(Seed);
        GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(Seed, 0);
        StarSystemModel model = StarSystemModel.Create(galaxy, plan.SystemIndex);

        Assert.True(model.HasStation, "Стартовая система должна иметь станцию.");
        Assert.Equal(model.Station!.Name, plan.StationName);
        int host = Math.Clamp(model.Station.HostBodyIndex, 0, model.BodyCount - 1);
        Assert.Equal(model.Body(host).Planet.Type, plan.PlanetType);
    }

    [Theory]
    [InlineData(true, true, RunStartPhase.StationHub)]
    [InlineData(false, true, RunStartPhase.Cockpit)]
    [InlineData(false, false, RunStartPhase.Flight)]
    public void ResolvePhase_MapsHubCockpitAndFlight(bool hubOpen, bool docked, RunStartPhase expected)
    {
        Assert.Equal(expected, RunStartPlan.ResolvePhase(hubOpen, docked));
    }

    [Fact]
    public void StartDockedAtStation_PutsShipAtDockPointWithoutChangingRunState()
    {
        var sim = new WorldSimulation(Seed);
        sim.SetCurrentSystem(0, RunStartPlan.Seamless(Seed).SystemIndex);
        SimulationSnapshot before = sim.CaptureSnapshot();

        Assert.True(sim.StartDockedAtStation());

        SimulationSnapshot docked = sim.CaptureSnapshot();
        Assert.True(docked.DockedStation);
        Assert.Equal(before.WorldSeed, docked.WorldSeed);
        Assert.Equal(before.Tick, docked.Tick);
        Assert.Equal(RunStatus.Active, docked.Run.Status);
        Assert.Equal(before.Fuel, docked.Fuel);
        Assert.Equal(before.Credits, docked.Credits);
        Assert.Equal(sim.SystemModel.Station!.Name, docked.StationName);
        Assert.Equal(0.0, docked.Speed, precision: 12);
        Assert.Equal(Vector3D.Zero, docked.Thrust);

        double distance = sim.SystemModel.DistanceToStation(docked.Position, docked.SimTime);
        Assert.Equal(sim.SystemModel.StationDockRadius, distance, precision: 12);

        // Нос смотрит от станции: тяга вперёд сразу снимает корабль с дока.
        Vector3D outward = (docked.Position - sim.SystemModel.StationPosition(docked.SimTime)).Normalized();
        Assert.True(Vector3D.Dot(docked.Orientation.Rotate(ShipAxes.Forward), outward) > 0.999);

        Assert.Equal("station-start-docked", docked.Notices[^1].Code);
    }

    [Fact]
    public void StartDockedAtStation_IsIdempotentAndAddsNoDuplicateNotice()
    {
        var sim = new WorldSimulation(Seed);
        sim.SetCurrentSystem(0, RunStartPlan.Seamless(Seed).SystemIndex);

        Assert.True(sim.StartDockedAtStation());
        SimulationSnapshot first = sim.CaptureSnapshot();
        Assert.True(sim.StartDockedAtStation());
        SimulationSnapshot second = sim.CaptureSnapshot();

        Assert.Equal(first.Position, second.Position);
        Assert.Single(second.Notices, notice => notice.Code == "station-start-docked");
    }

    [Fact]
    public void StartDockedAtStation_ForwardThrustUndocksInPlace()
    {
        var sim = new WorldSimulation(Seed);
        sim.SetCurrentSystem(0, RunStartPlan.Seamless(Seed).SystemIndex);
        Assert.True(sim.StartDockedAtStation());

        sim.Enqueue(new MoveCommand(1, 0, 1.0, 0.0, 0.0));
        sim.Advance(Dt);

        SimulationSnapshot after = sim.CaptureSnapshot();
        Assert.False(after.DockedStation, "Тяга вперёд снимает корабль с дока.");
        Assert.True(after.Speed > 0.0);
        Assert.Equal(RunStatus.Active, after.Run.Status);
        double distance = sim.SystemModel.DistanceToStation(after.Position, after.SimTime);
        Assert.True(
            distance <= sim.SystemModel.StationCaptureRadius,
            $"После отстыковки корабль остаётся у станции: {distance} а.е.");
    }

    [Fact]
    public void DefaultStart_IsNotDocked_RegressionForGoldenFlow()
    {
        var sim = new WorldSimulation(Seed);
        sim.SetCurrentSystem(0, RunStartPlan.Seamless(Seed).SystemIndex);
        SimulationSnapshot snapshot = sim.CaptureSnapshot();

        Assert.False(snapshot.DockedStation);
        Assert.DoesNotContain(snapshot.Notices, notice => notice.Code == "station-start-docked");
        Assert.Contains(snapshot.Notices, notice => notice.Code == "run-started");
    }

    /// <summary>
    /// Структурный страж бесшовности: интро-карточка «СМЕНА НАЧАЛАСЬ» не возвращается в основной
    /// поток — главное меню не хостит станцию, доковый хаб стартует только с планом и без кат-сцены,
    /// а legacy-интро помечено техдолгом.
    /// </summary>
    [Fact]
    public void MainStartFlow_DoesNotShowIntroCardOrSwapScenes()
    {
        string root = RepoRoot();
        string menu = File.ReadAllText(Path.Combine(root, "src", "UI", "Menus", "MainMenu.cs"));
        Assert.Contains("GameContext.RequestSeamlessStart", menu, StringComparison.Ordinal);
        Assert.Contains("ChangeSceneWithWarp(GameScene)", menu, StringComparison.Ordinal);
        Assert.DoesNotContain("StationHubView", menu, StringComparison.Ordinal);
        Assert.DoesNotContain("StartHub(", menu, StringComparison.Ordinal);

        string flight = File.ReadAllText(Path.Combine(root, "src", "Gameplay", "Ship", "SystemFlightView.cs"));
        Assert.Contains("boardingCutscene: false", flight, StringComparison.Ordinal);
        Assert.Contains("CloseDockedHubAfterBoarding", flight, StringComparison.Ordinal);
        Assert.Contains("TryOpenSeamlessStartHub", flight, StringComparison.Ordinal);

        string flightStation = File.ReadAllText(Path.Combine(root, "src", "Gameplay", "Ship", "SystemFlightView.Station.cs"));
        Assert.Contains("StartDockedAtStation", flightStation, StringComparison.Ordinal);
        Assert.Contains("RunStartPlan.ResolvePhase", flightStation, StringComparison.Ordinal);
        Assert.Contains("OpenDockedHub(latest)", flightStation, StringComparison.Ordinal);

        string hub = File.ReadAllText(Path.Combine(root, "src", "Gameplay", "Station", "StationHubView.cs"));
        Assert.Contains("BoardingCutsceneEnabled", hub, StringComparison.Ordinal);
        Assert.Contains("if (!BoardingCutsceneEnabled)", hub, StringComparison.Ordinal);

        string legacy = File.ReadAllText(Path.Combine(root, "src", "Gameplay", "Intro", "StationIntroView.cs"));
        Assert.Contains("TODO: [TECH]", legacy, StringComparison.Ordinal);
    }

    private static string RepoRoot()
    {
        string? dir = AppContext.BaseDirectory;
        while (!string.IsNullOrEmpty(dir))
        {
            if (File.Exists(Path.Combine(dir, "DarkSpace.sln")))
            {
                return dir;
            }

            dir = Directory.GetParent(dir)?.FullName;
        }

        throw new InvalidOperationException("Не найден корень репозитория (DarkSpace.sln).");
    }
}
