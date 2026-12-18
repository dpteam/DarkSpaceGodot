using DarkSpace.Core.Data;
using DarkSpace.Core.Generation;
using DarkSpace.Core.Network;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Simulation.Missions;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Physics;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты явного старта из дока станции (<see cref="UndockStationCommand"/>): после посадки на корабль
/// <c>DockedStation</c> снимается сразу, повторная стыковка доступна, а одинаковые отказы не дублируются.
/// </summary>
public sealed class UndockStationTests
{
    private const double Dt = 1.0 / 60.0;
    private const ulong Seed = 0x571A7104UL;

    [Fact]
    public void UndockStation_FromDock_ReturnsToFreeFlightAtDockPoint()
    {
        WorldSimulation sim = DockedSimulation();
        SimulationSnapshot docked = sim.CaptureSnapshot();
        Vector3D outward = (docked.Position - sim.SystemModel.StationPosition(sim.SimTime)).Normalized();

        sim.Enqueue(new UndockStationCommand(1, 1));
        sim.Advance(Dt);
        SimulationSnapshot after = sim.CaptureSnapshot();

        Assert.False(after.DockedStation, "После старта из дока корабль не должен оставаться на станции.");
        Assert.Equal(-1, after.DockedBodyIndex);
        Assert.Equal(0.0, after.Speed);
        Assert.Equal(0.0, after.Velocity.Length);
        // Позиция не телепортируется: корабль выпущен в док-точке и за один тик остаётся в зоне
        // захвата (станция уходит по своей орбите — это законный относительный дрейф, не скачок).
        double distance = sim.SystemModel.DistanceToStation(after.Position, after.SimTime);
        Assert.True(distance >= sim.SystemModel.StationRadius, $"Корабль не должен оказаться в корпусе станции ({distance:R} а.е.).");
        Assert.True(
            distance <= sim.SystemModel.StationCaptureRadius * 0.01,
            $"После отстыковки корабль должен оставаться у дока, а не телепортироваться ({distance:R} а.е.).");
        // Нос по нормали дока от станции: тяга вперёд уводит от станции, а не в её корпус.
        double noseOutward = Vector3D.Dot(after.Orientation.Rotate(ShipAxes.Forward), outward);
        Assert.True(noseOutward > 0.999, $"Нос должен смотреть от станции, получено {noseOutward:R}.");
        Assert.Single(after.Notices, notice => notice.Code == "station-undocked");
    }

    [Fact]
    public void UndockStation_ThenDockStation_AllowsDockingAgain()
    {
        WorldSimulation sim = DockedSimulation();

        sim.Enqueue(new UndockStationCommand(1, 1));
        sim.Advance(Dt);
        Assert.False(sim.DockedStation);

        sim.Enqueue(new DockStationCommand(1, 2));
        sim.Advance(Dt);

        SimulationSnapshot after = sim.CaptureSnapshot();
        Assert.True(after.DockedStation, "После отстыковки стыковка (G) должна снова работать.");
        Assert.Single(after.Notices, notice => notice.Code == "station-docked");
    }

    [Fact]
    public void DockStation_WhileDocked_AddsSingleDeniedNotice()
    {
        WorldSimulation sim = DockedSimulation();

        // Два нажатия в одном тике и ещё одно на следующем: строка «Вы уже на станции» должна быть одна.
        sim.Enqueue(new DockStationCommand(1, 1));
        sim.Enqueue(new DockStationCommand(1, 2));
        sim.Advance(Dt);
        sim.Enqueue(new DockStationCommand(1, 3));
        sim.Advance(Dt);

        SimulationSnapshot snapshot = sim.CaptureSnapshot();
        Assert.True(snapshot.DockedStation);
        SimulationNotice denied = Assert.Single(snapshot.Notices, notice => notice.Code == "station-dock-denied");
        Assert.StartsWith("Вы уже на станции", denied.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void UndockStation_WhenNotDocked_DoesNothing()
    {
        var sim = new WorldSimulation(Seed);
        sim.SetCurrentSystem(sim.GalaxyIndex, FindStationSystemIndex());
        sim.InitializeShip(sim.SystemModel.StationPosition(sim.SimTime), Vector3D.Zero);
        int noticesBefore = sim.CaptureSnapshot().Notices.Count;

        sim.Enqueue(new UndockStationCommand(1, 1));
        sim.Advance(Dt);

        SimulationSnapshot after = sim.CaptureSnapshot();
        Assert.False(after.DockedStation);
        Assert.Equal(noticesBefore, after.Notices.Count);
    }

    [Fact]
    public void UndockStation_Command_RoundTripsThroughNetworkCodec()
    {
        var command = new UndockStationCommand(3, 42);
        string json = CommandCodec.Encode(command);

        Assert.Contains("\"type\":\"UndockStation\"", json);
        Assert.Equal(command, CommandCodec.Decode(json));
    }

    /// <summary>Готовит корабль, состыкованный со станцией системы (через обычную команду стыковки).</summary>
    private static WorldSimulation DockedSimulation()
    {
        var sim = new WorldSimulation(Seed);
        sim.SetCurrentSystem(sim.GalaxyIndex, FindStationSystemIndex());
        sim.InitializeShip(sim.SystemModel.StationPosition(sim.SimTime), Vector3D.Zero);
        sim.Enqueue(new DockStationCommand(1, 0));
        sim.Advance(Dt);
        Assert.True(sim.DockedStation, "Подготовка теста: корабль должен состыковаться со станцией.");
        return sim;
    }

    private static int FindStationSystemIndex()
    {
        GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(Seed, 0);
        for (int systemIndex = 0; systemIndex < galaxy.StarCount; systemIndex++)
        {
            if (StarSystemModel.Create(galaxy, systemIndex).HasStation)
            {
                return systemIndex;
            }
        }

        throw new Xunit.Sdk.XunitException("Не найдено системы со станцией для теста.");
    }
}