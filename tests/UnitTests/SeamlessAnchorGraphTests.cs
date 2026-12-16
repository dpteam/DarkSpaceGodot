using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Seamless;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Physics;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты иерархии якорей, привязок, dock/undock, интерьеров и разрешения координат.</summary>
public sealed class SeamlessAnchorGraphTests
{
    private static readonly WorldAnchorId Star = new(10);
    private static readonly WorldAnchorId Planet = new(20);
    private static readonly WorldAnchorId Moon = new(21);
    private static readonly WorldAnchorId Station = new(30);
    private static readonly WorldAnchorId Ship = new(40);
    private static readonly WorldAnchorId Room = new(50);
    private static readonly WorldAnchorId Player = new(60);

    [Fact]
    public void AnchorId_StableKey_ToStringParse_RoundTrip()
    {
        WorldAnchorId first = WorldAnchorId.FromStableKey("system:0:planet:3");
        WorldAnchorId second = WorldAnchorId.FromStableKey("system:0:planet:3");
        WorldAnchorId other = WorldAnchorId.FromStableKey("system:0:planet:4");

        Assert.Equal(first, second);
        Assert.NotEqual(first, other);
        Assert.False(first.IsNone);
        Assert.False(WorldAnchorId.FromStableKey(string.Empty).IsNone);
        Assert.Equal(WorldAnchorId.SystemRoot, WorldAnchorId.Parse("A0000000000000001"));
        Assert.Equal(first, WorldAnchorId.Parse(first.ToString()));
        Assert.True(WorldAnchorId.TryParse("00000000000000FF", out WorldAnchorId parsed));
        Assert.Equal(new WorldAnchorId(255), parsed);
        Assert.False(WorldAnchorId.TryParse("zzz", out WorldAnchorId bad));
        Assert.True(bad.IsNone);
        Assert.Throws<FormatException>(() => WorldAnchorId.Parse("nope"));
        Assert.Throws<ArgumentNullException>(() => WorldAnchorId.Parse(null!));
        Assert.True(WorldAnchorId.SystemRoot.CompareTo(first) != 0);
        Assert.True(first.CompareTo(second) == 0);
    }

    [Fact]
    public void Hierarchy_AttachReparent_AndCycleProtection()
    {
        var graph = new WorldAnchorGraph();
        Assert.Equal(WorldAnchorId.SystemRoot, graph.SystemRootId);
        Assert.Equal(1, graph.AnchorCount);

        graph.AddAnchor(Star, AnchorKind.Star, null, WorldTransform.FromPosition(new Vector3D(0.5, 0, 0), SeamlessDistanceUnit.AstronomicalUnit));
        graph.AddAnchor(Planet, AnchorKind.Planet, Star, WorldTransform.FromPosition(new Vector3D(1.0, 0, 0), SeamlessDistanceUnit.AstronomicalUnit));
        graph.AddAnchor(Moon, AnchorKind.Moon, Planet, WorldTransform.FromPosition(new Vector3D(0.002, 0, 0), SeamlessDistanceUnit.AstronomicalUnit));
        graph.AddAnchor(Station, AnchorKind.Station, Planet, WorldTransform.FromPosition(new Vector3D(0, 0.01, 0), SeamlessDistanceUnit.AstronomicalUnit));
        graph.AddAnchor(Ship, AnchorKind.Ship, null, WorldTransform.FromPosition(new Vector3D(2, 0, 0), SeamlessDistanceUnit.AstronomicalUnit));

        Assert.Equal(6, graph.AnchorCount);
        Assert.Equal(Star, graph.ParentOf(Planet));
        Assert.Equal(Planet, graph.ParentOf(Moon));
        Assert.Equal(new[] { Star, Ship }, graph.ChildrenOf(WorldAnchorId.SystemRoot));
        Assert.Equal(new[] { Moon, Station }, graph.ChildrenOf(Planet));
        Assert.True(graph.IsAncestorOf(Star, Moon));
        Assert.True(graph.IsAncestorOf(Planet, Planet));
        Assert.False(graph.IsAncestorOf(Moon, Planet));

        WorldAnchorInfo info = graph.GetAnchor(Planet);
        Assert.Equal(AnchorKind.Planet, info.Kind);
        Assert.Equal(2, info.ChildCount);
        Assert.False(info.HasKeplerMotion);
        Assert.False(info.HasExternalState);

        WorldTransform planet = graph.ResolveSystemTransform(Planet, 0);
        Assert.Equal(1.5, planet.PositionAu.X, 12);
        Assert.Equal(0.0, planet.PositionAu.Y, 12);
        Assert.Equal(1.502, graph.ResolveSystemTransform(Moon, 0).PositionAu.X, 12);

        // Цикл: планету нельзя сделать потомком её луны или самой себя.
        Assert.Throws<InvalidOperationException>(() => graph.Reparent(Planet, Moon, WorldTransform.Identity));
        Assert.Throws<InvalidOperationException>(() => graph.Reparent(Planet, Planet, WorldTransform.Identity));

        // Недопустимый тип родителя: луна не может висеть прямо на системе.
        Assert.Throws<InvalidOperationException>(() => graph.AddAnchor(new WorldAnchorId(99), AnchorKind.Moon, null, WorldTransform.Identity));
        Assert.Throws<InvalidOperationException>(() => graph.AddAnchor(new WorldAnchorId(98), AnchorKind.Star, Planet, WorldTransform.Identity));

        // Дубликат и неизвестный родитель.
        Assert.Throws<ArgumentException>(() => graph.AddAnchor(Planet, AnchorKind.Planet, null, WorldTransform.Identity));
        Assert.Throws<ArgumentException>(() => graph.AddAnchor(WorldAnchorId.None, AnchorKind.Planet, null, WorldTransform.Identity));
        Assert.Throws<KeyNotFoundException>(() => graph.AddAnchor(new WorldAnchorId(97), AnchorKind.Planet, new WorldAnchorId(12345), WorldTransform.Identity));

        // Перепривязка с сохранением системной позиции.
        graph.SetExternalState(Planet, new AnchorSystemState(new Vector3D(10, 0, 0), Vector3D.Zero, Quaternion.Identity));
        WorldTransform before = graph.ResolveSystemTransform(Ship, 0);
        WorldTransform local = graph.ReparentPreservingSystemPosition(Ship, Planet, 0);
        Assert.Equal(new Vector3D(-8, 0, 0), local.PositionAu);
        Assert.Equal(Planet, graph.ParentOf(Ship));
        AssertVectorEqual(before.PositionAu, graph.ResolveSystemTransform(Ship, 0).PositionAu, 1e-12);

        WorldAnchorInfo moved = graph.GetAnchor(Ship);
        Assert.Equal(Planet, moved.ParentId);
        Assert.True(graph.Contains(Ship));
        Assert.Equal(new[] { Moon, Station, Ship }, graph.ChildrenOf(Planet));
    }

    [Fact]
    public void RemoveAnchor_DetachAndCascade_CleansHierarchy()
    {
        var graph = new WorldAnchorGraph();
        graph.AddAnchor(Planet, AnchorKind.Planet, null, WorldTransform.Identity);
        graph.AddAnchor(Station, AnchorKind.Station, Planet, WorldTransform.Identity);
        graph.AddAnchor(Ship, AnchorKind.Ship, Station, WorldTransform.Identity);
        graph.AddAnchor(Room, AnchorKind.InteriorRoom, Ship, WorldTransform.Identity);
        graph.AddAnchor(Player, AnchorKind.Player, Room, WorldTransform.Identity);

        Assert.Throws<InvalidOperationException>(() => graph.RemoveAnchor(WorldAnchorId.SystemRoot));
        Assert.Throws<InvalidOperationException>(() => graph.RemoveAnchor(Planet));
        Assert.Equal(5, graph.RemoveAnchor(Planet, cascade: true));
        Assert.Equal(1, graph.AnchorCount);
        Assert.False(graph.Contains(Station));
        Assert.False(graph.Contains(Player));
        Assert.Empty(graph.ChildrenOf(WorldAnchorId.SystemRoot));

        graph.AddAnchor(Star, AnchorKind.Star, null, WorldTransform.Identity);
        Assert.Equal(1, graph.RemoveAnchor(Star));
        Assert.Equal(1, graph.AnchorCount);
        Assert.Throws<KeyNotFoundException>(() => graph.GetAnchor(Star));
    }

    [Fact]
    public void DockUndock_ReparentsShipAndPreservesSystemTransform()
    {
        var graph = new WorldAnchorGraph();
        graph.AddAnchor(Planet, AnchorKind.Planet, null, WorldTransform.Identity);
        graph.AddAnchor(Station, AnchorKind.Station, Planet, WorldTransform.FromKilometers(new Vector3D(0, 0, 500_000)));
        graph.SetExternalState(
            Planet,
            new AnchorSystemState(new Vector3D(1.2, -0.4, 0.3), new Vector3D(0.01, 0, 0), Quaternion.FromAxisAngle(new Vector3D(0, 0, 1), 0.7)));

        WorldTransform stationSystem = graph.ResolveSystemTransform(Station, 0);
        Quaternion localOrientation = Quaternion.FromAxisAngle(new Vector3D(0, 1, 0), 0.35);
        WorldTransform dockLocal = WorldTransform.FromKilometers(new Vector3D(0.003, -0.002, 0.001), localOrientation);
        WorldTransform shipSystem = stationSystem * dockLocal;
        graph.AddAnchor(Ship, AnchorKind.Ship, null, shipSystem);

        WorldTransform before = graph.ResolveSystemTransform(Ship, 0);
        WorldTransform dockComputed = graph.DockShipPreservingPosition(Ship, Station, 0);
        Assert.Equal(AnchorKind.DockedShip, graph.GetAnchor(Ship).Kind);
        Assert.Equal(Station, graph.ParentOf(Ship));
        AssertVectorEqual(dockLocal.PositionAu, dockComputed.PositionAu, 1e-12);
        AssertQuaternionEquivalent(localOrientation, dockComputed.Orientation);
        WorldTransform docked = graph.ResolveSystemTransform(Ship, 0);
        AssertVectorEqual(before.PositionAu, docked.PositionAu, 1e-12);
        AssertQuaternionEquivalent(before.Orientation, docked.Orientation);

        // В доке корабль движется вместе со станцией и планетой.
        graph.SetExternalState(
            Planet,
            new AnchorSystemState(new Vector3D(2.2, 0.6, 0.3), new Vector3D(0.01, 0, 0), Quaternion.Identity));
        WorldAnchorGraph graphNoRot = graph;
        WorldTransform stationLater = graphNoRot.ResolveSystemTransform(Station, 0);
        WorldTransform dockedLater = graphNoRot.ResolveSystemTransform(Ship, 0);
        Assert.Equal(1.0, stationLater.PositionAu.X - stationSystem.PositionAu.X, 10);
        Assert.True(dockedLater.PositionAu.X > stationLater.PositionAu.X);

        Assert.Throws<InvalidOperationException>(() => graph.DockShipPreservingPosition(Ship, Station, 0));

        WorldTransform undockLocal = graph.UndockShipPreservingPosition(Ship, 0);
        Assert.Equal(AnchorKind.Ship, graph.GetAnchor(Ship).Kind);
        Assert.Equal(WorldAnchorId.SystemRoot, graph.ParentOf(Ship));
        WorldTransform afterUndock = graph.ResolveSystemTransform(Ship, 0);
        AssertVectorEqual(dockedLater.PositionAu, afterUndock.PositionAu, 1e-12);
        AssertVectorEqual(dockedLater.PositionAu, undockLocal.PositionAu, 1e-12);

        // Явная стыковка/отстыковка по локальному трансформу.
        WorldTransform explicitDock = WorldTransform.FromMeters(new Vector3D(10, 0, 0));
        Assert.Equal(explicitDock, graph.DockShip(Ship, Station, explicitDock));
        Assert.Equal(AnchorKind.DockedShip, graph.GetAnchor(Ship).Kind);
        Assert.Throws<InvalidOperationException>(() => graph.DockShip(Ship, Station, explicitDock));
        Assert.Throws<InvalidOperationException>(() => graph.DockShip(Planet, Station, explicitDock));

        WorldTransform explicitUndock = WorldTransform.FromPosition(new Vector3D(3, 0, 0), SeamlessDistanceUnit.AstronomicalUnit);
        graph.UndockShip(Ship, explicitUndock);
        Assert.Equal(AnchorKind.Ship, graph.GetAnchor(Ship).Kind);
        Assert.Equal(explicitUndock, graph.GetAnchor(Ship).LocalTransform);
        Assert.Throws<InvalidOperationException>(() => graph.UndockShip(Ship, explicitUndock));

        // Ошибки: не станция и цикл.
        graph.AddAnchor(Moon, AnchorKind.Moon, Planet, WorldTransform.Identity);
        Assert.Throws<InvalidOperationException>(() => graph.DockShip(Ship, Moon, explicitDock));
    }

    [Fact]
    public void EnterExitInterior_AndWalkOnSurface_ResolveHierarchy()
    {
        var graph = new WorldAnchorGraph();
        graph.AddAnchor(Planet, AnchorKind.Planet, null, WorldTransform.FromPosition(new Vector3D(2, 0, 0), SeamlessDistanceUnit.AstronomicalUnit));
        graph.SetExternalState(Planet, new AnchorSystemState(new Vector3D(2, 0, 0), new Vector3D(0, 0.01, 0), Quaternion.FromAxisAngle(new Vector3D(0, 0, 1), 0.2)));
        graph.AddAnchor(Station, AnchorKind.Station, Planet, WorldTransform.FromKilometers(new Vector3D(0, 0, 400_000)));
        WorldTransform dockLocal = WorldTransform.FromMeters(new Vector3D(5, 0, 0), Quaternion.FromAxisAngle(new Vector3D(1, 0, 0), 0.4));
        graph.AddAnchor(Ship, AnchorKind.Ship, null, WorldTransform.Identity);
        graph.DockShip(Ship, Station, dockLocal);

        WorldTransform roomLocal = WorldTransform.FromMeters(new Vector3D(3, 1, -2), Quaternion.FromAxisAngle(new Vector3D(0, 1, 0), 0.25));
        graph.EnterInterior(Room, Ship, roomLocal);
        WorldTransform playerLocal = WorldTransform.FromMeters(new Vector3D(0, 1, 4));
        graph.AddAnchor(Player, AnchorKind.Player, Room, playerLocal);

        WorldTransform shipSystem = graph.ResolveSystemTransform(Ship, 0);
        WorldTransform roomSystem = graph.ResolveSystemTransform(Room, 0);
        WorldTransform playerSystem = graph.ResolveSystemTransform(Player, 0);
        AssertVectorEqual((shipSystem * roomLocal).PositionAu, roomSystem.PositionAu, 1e-12);
        AssertVectorEqual((roomSystem * playerLocal).PositionAu, playerSystem.PositionAu, 1e-12);
        AssertQuaternionEquivalent((roomSystem * playerLocal).Orientation, playerSystem.Orientation);

        // Трансформы относительны текущих родителей и учитывают скорость носителя.
        AnchorSystemState shipState = graph.ResolveSystemState(Ship, 0);
        AnchorSystemState playerState = graph.ResolveSystemState(Player, 0);
        AssertVectorEqual(shipState.VelocityAuPerSec, playerState.VelocityAuPerSec, 1e-15);

        // Выход из непустого помещения запрещён, пока игрок внутри.
        Assert.Throws<InvalidOperationException>(() => graph.ExitInterior(Room));

        WorldTransform onShipLocal = WorldTransform.FromMeters(new Vector3D(1, 0, 0));
        graph.ExitInterior(Room, Player, Ship, onShipLocal);
        Assert.False(graph.Contains(Room));
        Assert.Equal(Ship, graph.ParentOf(Player));
        AssertVectorEqual((shipSystem * onShipLocal).PositionAu, graph.ResolveSystemTransform(Player, 0).PositionAu, 1e-12);

        // Повторный вход переиспользует/создаёт помещение.
        graph.EnterInterior(Room, Ship, roomLocal);
        Assert.Equal(AnchorKind.InteriorRoom, graph.GetAnchor(Room).Kind);
        graph.Reparent(Player, Room, playerLocal);

        // Прогулка по поверхности: игрок привязывается к планете.
        WorldTransform surfaceLocal = WorldTransform.FromKilometers(
            new Vector3D(6371, 0, 0),
            Quaternion.FromAxisAngle(new Vector3D(0, 1, 0), 0.5));
        graph.WalkOnSurface(Player, Planet, surfaceLocal);
        Assert.Equal(Planet, graph.ParentOf(Player));
        WorldTransform playerOnSurface = graph.ResolveSystemTransform(Player, 0);
        AssertVectorEqual(
            (graph.ResolveSystemTransform(Planet, 0) * surfaceLocal).PositionAu,
            playerOnSurface.PositionAu,
            1e-12);
        Assert.Throws<InvalidOperationException>(() => graph.WalkOnSurface(Player, Station, surfaceLocal));
        Assert.Throws<InvalidOperationException>(() => graph.WalkOnSurface(Planet, Planet, surfaceLocal));

        // Нельзя сделать помещением чужой якорь.
        Assert.Throws<InvalidOperationException>(() => graph.EnterInterior(Station, Ship, roomLocal));
        Assert.Throws<InvalidOperationException>(() => graph.EnterInterior(Moon, Planet, roomLocal));
    }

    [Fact]
    public void KeplerMotion_ResolvesPlanetAndStation_WithExternalOverride()
    {
        var graph = new WorldAnchorGraph();
        var planetOrbit = new OrbitData(0, 1.0, 0.0, 0.0, 0.0, 0.0, 0.0, 600.0, 7UL);
        var stationOrbit = new OrbitData(0, 0.01, 0.0, 0.0, 0.0, 0.0, 0.0, 100.0, 9UL);
        graph.AddAnchor(Planet, AnchorKind.Planet, null, WorldTransform.Identity);
        graph.AddAnchor(Station, AnchorKind.Station, Planet, WorldTransform.Identity);
        graph.SetKeplerMotion(Planet, planetOrbit, relativeToParent: true);
        graph.SetKeplerMotion(Station, stationOrbit, relativeToParent: true);

        foreach (double time in new[] { 0.0, 75.0, 150.0, 275.5 })
        {
            Vector3D planetPosition = OrbitalMechanics.PositionAt(planetOrbit, time);
            Vector3D planetVelocity = OrbitalMechanics.VelocityAt(planetOrbit, time);
            Vector3D stationOffset = OrbitalMechanics.PositionAt(stationOrbit, time);
            Vector3D stationVelocityOffset = OrbitalMechanics.VelocityAt(stationOrbit, time);

            AnchorSystemState planetState = graph.ResolveSystemState(Planet, time);
            AnchorSystemState stationState = graph.ResolveSystemState(Station, time);
            AssertVectorEqual(planetPosition, planetState.PositionAu, 1e-12);
            AssertVectorEqual(planetVelocity, planetState.VelocityAuPerSec, 1e-12);
            AssertVectorEqual(planetPosition + stationOffset, stationState.PositionAu, 1e-12);
            AssertVectorEqual(planetVelocity + stationVelocityOffset, stationState.VelocityAuPerSec, 1e-12);

            WorldTransform local = graph.ResolveLocalTransform(Station, Planet, time);
            AssertVectorEqual(stationOffset, local.PositionAu, 1e-12);
        }

        // Внешнее состояние из словаря перекрывает кеплерово движение и передаётся потомкам.
        var external = new Dictionary<WorldAnchorId, AnchorSystemState>
        {
            [Planet] = new AnchorSystemState(new Vector3D(5.0, 0.0, 0.0), new Vector3D(0.0, 0.1, 0.0), Quaternion.Identity),
        };
        AnchorSystemState externalPlanet = graph.ResolveSystemState(Planet, 150.0, external);
        AssertVectorEqual(new Vector3D(5.0, 0.0, 0.0), externalPlanet.PositionAu, 1e-15);
        AssertVectorEqual(new Vector3D(0.0, 0.1, 0.0), externalPlanet.VelocityAuPerSec, 1e-15);
        AnchorSystemState externalStation = graph.ResolveSystemState(Station, 150.0, external);
        AssertVectorEqual(
            new Vector3D(5.0, 0.0, 0.0) + OrbitalMechanics.PositionAt(stationOrbit, 150.0),
            externalStation.PositionAu,
            1e-12);
        AssertVectorEqual(
            new Vector3D(0.0, 0.1, 0.0) + OrbitalMechanics.VelocityAt(stationOrbit, 150.0),
            externalStation.VelocityAuPerSec,
            1e-12);

        // Постоянное внешнее состояние тоже работает и очищается.
        graph.SetExternalState(Planet, AnchorSystemState.AtRest(new Vector3D(7, 0, 0)));
        AssertVectorEqual(new Vector3D(7, 0, 0), graph.ResolveSystemTransform(Planet, 0).PositionAu, 1e-15);
        graph.ClearExternalState(Planet);
        AssertVectorEqual(OrbitalMechanics.PositionAt(planetOrbit, 150.0), graph.ResolveSystemTransform(Planet, 150.0).PositionAu, 1e-12);

        // Абсолютная орбита игнорирует родителя.
        graph.SetKeplerMotion(Planet, planetOrbit, relativeToParent: false);
        AssertVectorEqual(OrbitalMechanics.PositionAt(planetOrbit, 150.0), graph.ResolveSystemTransform(Planet, 150.0).PositionAu, 1e-12);

        Assert.Throws<ArgumentOutOfRangeException>(() => graph.ResolveSystemTransform(Planet, double.NaN));
        Assert.Throws<KeyNotFoundException>(() => graph.ResolveSystemTransform(new WorldAnchorId(999), 0));
    }

    [Fact]
    public void Graph_DeterministicAcrossInsertionOrder()
    {
        WorldAnchorGraph a = BuildGraph(reverseInsertion: false);
        WorldAnchorGraph b = BuildGraph(reverseInsertion: true);

        Assert.Equal(a.AnchorIds, b.AnchorIds);
        Assert.Equal(a.ChildrenOf(WorldAnchorId.SystemRoot), b.ChildrenOf(WorldAnchorId.SystemRoot));
        Assert.Equal(a.ChildrenOf(Planet), b.ChildrenOf(Planet));
        foreach (WorldAnchorId id in a.AnchorIds)
        {
            WorldTransform first = a.ResolveSystemTransform(id, 123.25);
            WorldTransform second = b.ResolveSystemTransform(id, 123.25);
            Assert.Equal(first.PositionAu, second.PositionAu);
            Assert.Equal(first.Orientation, second.Orientation);
        }
    }

    private static WorldAnchorGraph BuildGraph(bool reverseInsertion)
    {
        var graph = new WorldAnchorGraph();
        graph.AddAnchor(Star, AnchorKind.Star, null, WorldTransform.Identity);
        graph.AddAnchor(Planet, AnchorKind.Planet, Star, WorldTransform.FromPosition(new Vector3D(1, 0, 0), SeamlessDistanceUnit.AstronomicalUnit));
        if (!reverseInsertion)
        {
            graph.AddAnchor(Moon, AnchorKind.Moon, Planet, WorldTransform.FromKilometers(new Vector3D(384_400, 0, 0)));
            graph.AddAnchor(Station, AnchorKind.Station, Planet, WorldTransform.FromKilometers(new Vector3D(0, 2_000, 0)));
            graph.AddAnchor(Ship, AnchorKind.Ship, Station, WorldTransform.FromMeters(new Vector3D(1, 2, 3)));
            graph.AddAnchor(Room, AnchorKind.InteriorRoom, Ship, WorldTransform.FromMeters(new Vector3D(0, 0, 5)));
            graph.AddAnchor(Player, AnchorKind.Player, Room, WorldTransform.FromMeters(new Vector3D(2, 0, 0)));
        }
        else
        {
            graph.AddAnchor(Station, AnchorKind.Station, Planet, WorldTransform.FromKilometers(new Vector3D(0, 2_000, 0)));
            graph.AddAnchor(Ship, AnchorKind.Ship, Station, WorldTransform.FromMeters(new Vector3D(1, 2, 3)));
            graph.AddAnchor(Room, AnchorKind.InteriorRoom, Ship, WorldTransform.FromMeters(new Vector3D(0, 0, 5)));
            graph.AddAnchor(Player, AnchorKind.Player, Room, WorldTransform.FromMeters(new Vector3D(2, 0, 0)));
            graph.AddAnchor(Moon, AnchorKind.Moon, Planet, WorldTransform.FromKilometers(new Vector3D(384_400, 0, 0)));
        }

        return graph;
    }

    private static void AssertVectorEqual(Vector3D expected, Vector3D actual, double tolerance)
    {
        double error = (expected - actual).Length;
        Assert.True(error <= tolerance, $"Ошибка вектора {error:E3} > {tolerance:E3}: ожидалось {expected}, получено {actual}.");
    }

    private static void AssertQuaternionEquivalent(Quaternion expected, Quaternion actual)
    {
        Quaternion a = expected.Normalized();
        Quaternion b = actual.Normalized();
        double dot = (a.W * b.W) + (a.X * b.X) + (a.Y * b.Y) + (a.Z * b.Z);
        Assert.True(Math.Abs(Math.Abs(dot) - 1.0) <= 1e-12, $"Кватернионы не совпадают: {a} vs {b} (dot={dot}).");
    }
}
