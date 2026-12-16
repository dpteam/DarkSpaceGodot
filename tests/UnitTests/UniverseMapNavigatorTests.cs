using System;
using System.Collections.Generic;
using System.Linq;
using DarkSpace.Core.Data;
using DarkSpace.Core.UniverseMap;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты навигации карты мироздания: зум/уровни, фокус, слои, выбор, hit-test и поиск.</summary>
public sealed class UniverseMapNavigatorTests
{
    private const ulong Seed = 0x51A7UL;

    [Fact]
    public void Zoom_MovesThroughAllLevels_AndClampsAtEdges()
    {
        var map = new UniverseMap(Seed);
        var nav = new UniverseMapNavigator(map);
        Assert.Equal(UniverseMapLevel.Galaxy, nav.Level);

        Assert.True(nav.ZoomToLevel(UniverseMapLevel.Universe));
        Assert.Equal(UniverseMapConfig.UniverseRadiusLy, nav.VisibleRadiusLy);
        Assert.Equal(UniverseMapLevel.Universe, nav.Level);

        for (int i = 0; i < 40; i++)
        {
            nav.Zoom(-1);
        }

        Assert.Equal(UniverseMapConfig.UniverseRadiusLy, nav.VisibleRadiusLy);
        Assert.Equal(UniverseMapLevel.Universe, nav.Level);

        for (int i = 0; i < 200; i++)
        {
            nav.Zoom(1);
        }

        Assert.Equal(UniverseMapLevel.System, nav.Level);
        Assert.True(nav.VisibleRadiusLy <= 1.0);
        Assert.True(nav.VisibleRadiusLy >= 0.001);

        Assert.True(nav.SetVisibleRadius(80.0));
        Assert.Equal(UniverseMapLevel.LocalStars, nav.Level);
        Assert.True(nav.SetVisibleRadius(80.001));
        Assert.Equal(UniverseMapLevel.Galaxy, nav.Level);
        Assert.Equal(1500.0, UniverseMapLod.RadiusForLevel(UniverseMapLevel.Galaxy));
    }

    [Fact]
    public void Zoom_IsReversibleAndDeterministic()
    {
        var map = new UniverseMap(Seed);
        var a = new UniverseMapNavigator(map);
        var b = new UniverseMapNavigator(map);
        for (int i = 0; i < 5; i++)
        {
            a.Zoom(1);
            b.Zoom(1);
        }

        Assert.Equal(a.VisibleRadiusLy, b.VisibleRadiusLy, 9);
        double afterIn = a.VisibleRadiusLy;
        Assert.True(afterIn < UniverseMapLod.RadiusForLevel(UniverseMapLevel.Galaxy));
        a.Zoom(-5);
        Assert.Equal(UniverseMapLod.RadiusForLevel(UniverseMapLevel.Galaxy), a.VisibleRadiusLy, 6);
    }

    [Fact]
    public void VisibleNodes_AreSortedByDistance_AndDeterministicAcrossInstances()
    {
        var map = new UniverseMap(Seed);
        UniverseNode galaxy = map.GetGalaxy(0)!;
        var a = new UniverseMapNavigator(map, galaxy.Id, 1500.0);
        var b = new UniverseMapNavigator(map, galaxy.Id, 1500.0);

        IReadOnlyList<UniverseNode> first = a.VisibleNodes();
        IReadOnlyList<UniverseNode> second = b.VisibleNodes();
        Assert.NotEmpty(first);
        Assert.Equal(galaxy.Id, first[0].Id);
        Assert.Equal(first.Select(node => node.Id), second.Select(node => node.Id));

        Vector3D origin = galaxy.PositionLy;
        for (int i = 1; i < first.Count; i++)
        {
            double previous = galaxy.DistanceTo(first[i - 1]);
            double current = galaxy.DistanceTo(first[i]);
            Assert.True(current >= previous - 1e-9);
        }

        Assert.True(first.Count <= UniverseMapNavigator.BudgetForLevel(UniverseMapLevel.Galaxy));
        Assert.Equal(origin, a.FocusPosition);
    }

    [Fact]
    public void Focus_ResetsPan_AndMovesToParent()
    {
        var map = new UniverseMap(Seed);
        UniverseNode galaxy = map.GetGalaxy(0)!;
        IReadOnlyList<UniverseNode> systems = map.GetChildren(galaxy);
        Assert.NotEmpty(systems);
        UniverseNode system = systems[0];

        var nav = new UniverseMapNavigator(map, galaxy.Id, 1500.0);
        nav.PanBy(40.0, -15.0);
        Assert.Equal(40.0, nav.PanXPixels);
        Assert.Equal(-15.0, nav.PanYPixels);

        Assert.True(nav.FocusOn(system.Id));
        Assert.Equal(0.0, nav.PanXPixels);
        Assert.Equal(0.0, nav.PanYPixels);
        Assert.Equal(system.Id, nav.FocusId);
        Assert.Equal(UniverseMapLevel.Galaxy, nav.Level);
        Assert.False(nav.FocusOn(system.Id));

        Assert.True(nav.FocusOnParent());
        Assert.Equal(galaxy.Id, nav.FocusId);
        string? groupId = map.GetNode(galaxy.Id)?.ParentId;
        Assert.NotNull(groupId);
        Assert.True(nav.FocusOnParent());
        Assert.Equal(groupId, nav.FocusId);

        nav.ResetPan();
        Assert.Equal(0.0, nav.PanXPixels);
    }

    [Fact]
    public void Rotate_ClampsPitch_AndNormalizesYaw()
    {
        var map = new UniverseMap(Seed);
        var nav = new UniverseMapNavigator(map);
        nav.RotateBy(400.0, 500.0);
        Assert.Equal(UniverseMapNavigator.PitchLimitDegrees, nav.PitchDegrees, 9);
        Assert.InRange(nav.YawDegrees, 0.0, 360.0);

        nav.RotateBy(-800.0, -1000.0);
        Assert.Equal(-UniverseMapNavigator.PitchLimitDegrees, nav.PitchDegrees, 9);
        Assert.InRange(nav.YawDegrees, 0.0, 360.0);
        Assert.Equal(355.0, nav.YawDegrees, 9);
    }

    [Fact]
    public void SelectNext_CyclesVisibleNodes_AndWraps()
    {
        var map = new UniverseMap(Seed);
        UniverseNode galaxy = map.GetGalaxy(0)!;
        var nav = new UniverseMapNavigator(map, galaxy.Id, 1500.0);
        IReadOnlyList<UniverseNode> visible = nav.VisibleNodes();
        Assert.True(visible.Count > 2);

        Assert.Equal(UniverseMapLevel.Galaxy, nav.Selected!.Level);
        Assert.True(nav.SelectNext(1));
        Assert.Equal(visible[1].Id, nav.SelectedId);

        Assert.True(nav.SelectNext(-1));
        Assert.Equal(visible[0].Id, nav.SelectedId);

        Assert.True(nav.SelectNext(-1));
        Assert.Equal(visible[visible.Count - 1].Id, nav.SelectedId);

        Assert.False(nav.Select("нет-такого-узла"));
        Assert.True(nav.Select(null));
        Assert.Null(nav.SelectedId);
        Assert.False(nav.Select(null));
    }

    [Fact]
    public void SelectAt_PicksFocusUnderItsMarker_AndIgnoresEmptySpace()
    {
        var map = new UniverseMap(Seed);
        UniverseNode galaxy = map.GetGalaxy(0)!;
        var nav = new UniverseMapNavigator(map, galaxy.Id, 1500.0);
        nav.Select(null);

        UniverseMapFrame frame = nav.CreateFrame(208.0, 240.0, 372.0);
        (double x, double y, _) = frame.Project(galaxy.PositionLy, nav.FocusPosition);
        Assert.True(nav.SelectAt(x, y, frame));
        Assert.Equal(galaxy.Id, nav.SelectedId);

        nav.Select(null);
        Assert.False(nav.SelectAt(1.0, 479.0, frame));
        Assert.Null(nav.SelectedId);
    }

    [Fact]
    public void SelectAt_PicksClusterCenter_AtUniverseScale()
    {
        var map = new UniverseMap(Seed);
        var nav = new UniverseMapNavigator(map, UniverseNodeId.RootId, UniverseMapConfig.UniverseRadiusLy);
        Assert.Equal(UniverseMapLevel.Universe, nav.Level);
        IReadOnlyList<UniverseNode> visible = nav.VisibleNodes();
        UniverseNode cluster = visible.First(node => node.Kind == UniverseNodeKind.Cluster);

        UniverseMapFrame frame = nav.CreateFrame(208.0, 240.0, 372.0);
        (double x, double y, _) = frame.Project(cluster.PositionLy, nav.FocusPosition);
        Assert.True(nav.SelectAt(x, y, frame));
        Assert.Equal(cluster.Id, nav.SelectedId);
    }

    [Fact]
    public void Layers_HideNodes_AndProtectLastStructuralLayer()
    {
        var map = new UniverseMap(Seed);
        UniverseNode galaxy = map.GetGalaxy(0)!;
        var nav = new UniverseMapNavigator(map, galaxy.Id, 1500.0);
        Assert.Contains(nav.VisibleNodes(), node => node.Kind == UniverseNodeKind.Star);

        Assert.True(nav.ToggleLayer(UniverseMapLayer.Stars));
        Assert.DoesNotContain(nav.VisibleNodes(), node => node.Kind == UniverseNodeKind.Star);
        Assert.Single(nav.VisibleNodes());

        Assert.True(nav.ToggleLayer(UniverseMapLayer.Galaxies));
        Assert.True(nav.ToggleLayer(UniverseMapLayer.LocalGroups));
        // Последний структурный слой не отключается: набор остаётся рабочим.
        Assert.False(nav.ToggleLayer(UniverseMapLayer.Clusters));
        Assert.NotEqual(UniverseMapLayer.None, nav.Layers & UniverseMapLayers.Structural);
        Assert.True(UniverseMapLayers.IsEnabled(nav.Layers, UniverseMapLayer.Universe));

        nav.SetLayers(UniverseMapLayers.All);
        Assert.True(UniverseMapLayers.IsEnabled(nav.Layers, UniverseMapLayer.Anomalies));
    }

    [Fact]
    public void Layers_ShowBlackHolesAndPulsars_WhenStarsHidden()
    {
        var map = new UniverseMap(Seed);
        UniverseNode galaxy = map.GetGalaxy(0)!;
        var nav = new UniverseMapNavigator(map, galaxy.Id, 1500.0);
        nav.SetLayers(UniverseMapLayer.Universe | UniverseMapLayer.Galaxies);

        UniverseNode blackHole = SyntheticStar("u/bh", SpectralClass.BlackHole);
        UniverseNode pulsar = SyntheticStar("u/psr", SpectralClass.NeutronStar);
        Assert.False(UniverseMapLayers.IsNodeVisible(nav.Layers, blackHole));
        Assert.False(UniverseMapLayers.IsNodeVisible(nav.Layers, pulsar));

        nav.SetLayers(UniverseMapLayer.Universe | UniverseMapLayer.Galaxies | UniverseMapLayer.BlackHoles);
        Assert.True(UniverseMapLayers.IsNodeVisible(nav.Layers, blackHole));
        Assert.False(UniverseMapLayers.IsNodeVisible(nav.Layers, pulsar));

        nav.SetLayers(UniverseMapLayer.Universe | UniverseMapLayer.Galaxies | UniverseMapLayer.Pulsars);
        Assert.False(UniverseMapLayers.IsNodeVisible(nav.Layers, blackHole));
        Assert.True(UniverseMapLayers.IsNodeVisible(nav.Layers, pulsar));
        Assert.False(UniverseMapLayers.IsNodeVisible(nav.Layers, SyntheticStar("u/plain", SpectralClass.G)));

        // Реальная карта: обычные звёзды скрыты, когда выключен слой звёзд.
        nav.SetLayers(UniverseMapLayer.Universe | UniverseMapLayer.Galaxies);
        Assert.DoesNotContain(nav.VisibleNodes(), node => node.Kind == UniverseNodeKind.Star);
    }

    private static UniverseNode SyntheticStar(string id, SpectralClass spectral) => new(
        id,
        null,
        UniverseMapLevel.System,
        UniverseNodeKind.Star,
        "тестовая звезда",
        Vector3D.Zero,
        UniverseMapConfig.SystemRadiusLy,
        1UL,
        spectral,
        -1,
        -1,
        -1,
        -1,
        -1,
        0,
        false);

    [Fact]
    public void Search_FindsGalaxyByName_PrefixAndId_Deterministically()
    {
        var map = new UniverseMap(Seed);
        var nav = new UniverseMapNavigator(map, UniverseNodeId.RootId, UniverseMapConfig.UniverseRadiusLy);
        UniverseNode galaxy = map.GetGalaxy(7)!;

        IReadOnlyList<UniverseNode> byId = nav.Search(galaxy.Id);
        Assert.Contains(byId, node => node.Id == galaxy.Id);

        string name = galaxy.Name;
        IReadOnlyList<UniverseNode> byName = nav.Search(name, 8);
        Assert.NotEmpty(byName);
        Assert.Contains(byName, node => node.Id == galaxy.Id);
        Assert.Equal(byName.Select(node => node.Id), nav.Search(name, 8).Select(node => node.Id));

        string lowerName = name.ToLowerInvariant();
        Assert.Equal(
            byName.Select(node => node.Id),
            nav.Search(lowerName, 8).Select(node => node.Id));

        string prefix = name.Substring(0, Math.Min(4, name.Length));
        IReadOnlyList<UniverseNode> byPrefix = nav.Search(prefix, 8);
        Assert.NotEmpty(byPrefix);
        Assert.True(byPrefix.Count <= 8);
        Assert.True(byPrefix.All(node => node.Name.Contains(prefix, StringComparison.OrdinalIgnoreCase)
            || string.Equals(node.Id, prefix, StringComparison.OrdinalIgnoreCase)));

        Assert.Empty(nav.Search("   "));
        Assert.Empty(nav.Search(null));
        Assert.True(nav.Search(galaxy.Name, 4).Count <= 4);
    }

    [Fact]
    public void Projection_IsInverseToScreenDelta()
    {
        var frame = new UniverseMapFrame(208.0, 240.0, 372.0, 1500.0, 35.0, 26.0, 0.0, 0.0);
        var origin = new Vector3D(10.0, -20.0, 5.0);
        const double dx = 120.0;
        const double dy = -45.0;

        Vector3D deltaWorld = frame.ScreenDeltaToWorld(dx, dy);
        (double x, double y, _) = frame.Project(origin + deltaWorld, origin);
        Assert.Equal(frame.CenterX + dx, x, 6);
        Assert.Equal(frame.CenterY + dy, y, 6);

        (double ox, double oy, double depth) = frame.Project(origin, origin);
        Assert.Equal(frame.CenterX, ox, 9);
        Assert.Equal(frame.CenterY, oy, 9);
        Assert.Equal(0.0, depth, 9);
    }

    [Fact]
    public void HitTest_PrefersClosest_ThenDepth_ThenOrdinalId()
    {
        var points = new List<UniverseMapScreenPoint>
        {
            new("u/b", 100.0, 100.0, 4.0, 40.0),
            new("u/a", 100.0, 100.0, 4.0, 40.0),
            new("u/c", 100.0, 100.0, 4.0, 10.0),
            new("u/d", 160.0, 160.0, 4.0, -5.0),
        };

        Assert.Equal(2, UniverseMapHitTest.Pick(points, 100.0, 100.0));
        Assert.Equal(3, UniverseMapHitTest.Pick(points, 160.0, 160.0));
        Assert.Equal(-1, UniverseMapHitTest.Pick(points, 300.0, 300.0));
        Assert.Equal(-1, UniverseMapHitTest.Pick(points, double.NaN, 1.0));

        var sameDepth = new List<UniverseMapScreenPoint>
        {
            new("u/b", 50.0, 50.0, 4.0, 20.0),
            new("u/a", 50.0, 50.0, 4.0, 20.0),
        };
        Assert.Equal(1, UniverseMapHitTest.Pick(sameDepth, 50.0, 50.0));
    }

    [Fact]
    public void Markers_ArePositiveAndGrowWithZoom()
    {
        var map = new UniverseMap(Seed);
        UniverseNode galaxy = map.GetGalaxy(0)!;
        IReadOnlyList<UniverseNode> systems = map.GetChildren(galaxy);
        UniverseNode system = systems[0];

        double near = UniverseMapMarkers.RadiusPixels(system, 100.0);
        double far = UniverseMapMarkers.RadiusPixels(system, 1.0);
        Assert.True(near > 0.0);
        Assert.True(far > 0.0);
        Assert.True(near >= far);
        Assert.True(UniverseMapMarkers.RadiusPixels(galaxy, double.NaN) > 0.0);
        Assert.Throws<ArgumentNullException>(() => UniverseMapMarkers.RadiusPixels(null!, 1.0));
    }

    [Fact]
    public void ViewFocus_MovesUpHierarchy_ForCoarseLevels()
    {
        var map = new UniverseMap(Seed);
        UniverseNode galaxy = map.GetGalaxy(0)!;
        IReadOnlyList<UniverseNode> systems = map.GetChildren(galaxy);
        UniverseNode system = systems[0];

        var nav = new UniverseMapNavigator(map, system.Id, UniverseMapConfig.GalaxyZoomLy);
        Assert.Equal(UniverseMapLevel.Galaxy, nav.Level);
        Assert.Equal(galaxy.Id, nav.ViewFocus.Id);
        Assert.Equal(galaxy.PositionLy, nav.ViewFocusPosition);

        nav.SetVisibleRadius(UniverseMapConfig.GroupZoomLy);
        Assert.Equal(UniverseMapLevel.LocalGroup, nav.Level);
        Assert.Equal(galaxy.ParentId, nav.ViewFocus.Id);

        nav.SetVisibleRadius(UniverseMapConfig.UniverseRadiusLy);
        Assert.Equal(UniverseMapLevel.Universe, nav.Level);
        Assert.Equal(UniverseNodeId.RootId, nav.ViewFocus.Id);

        nav.SetVisibleRadius(UniverseMapConfig.LocalStarsZoomLy);
        Assert.Equal(UniverseMapLevel.LocalStars, nav.Level);
        Assert.Equal(system.Id, nav.ViewFocus.Id);
    }

    [Fact]
    public void CoarseView_ShowsGalaxiesOfGroup_WithoutSystems()
    {
        var map = new UniverseMap(Seed);
        UniverseNode galaxy = map.GetGalaxy(0)!;
        UniverseNode system = map.GetChildren(galaxy)[0];
        var nav = new UniverseMapNavigator(map, system.Id, UniverseMapConfig.GroupZoomLy);

        IReadOnlyList<UniverseNode> visible = nav.VisibleNodes();
        Assert.NotEmpty(visible);
        Assert.Contains(visible, node => node.Kind == UniverseNodeKind.Galaxy);
        Assert.DoesNotContain(visible, node => node.Kind == UniverseNodeKind.Star);
        Assert.All(visible, node => Assert.True(node.Level >= nav.Level));
        Assert.All(visible, node => Assert.True(node.DistanceTo(nav.ViewFocusPosition) <= nav.VisibleRadiusLy + 1e-9));

        // Фокус (система корабля) не входит в выборку крупного масштаба — она выше уровнем.
        Assert.DoesNotContain(visible, node => node.Id == system.Id);
    }

    [Fact]
    public void UniverseView_ShowsClustersAndGroups_Deterministically()
    {
        var map = new UniverseMap(Seed);
        var a = new UniverseMapNavigator(map, UniverseNodeId.RootId, UniverseMapConfig.UniverseRadiusLy);
        var b = new UniverseMapNavigator(map, UniverseNodeId.RootId, UniverseMapConfig.UniverseRadiusLy);

        IReadOnlyList<UniverseNode> visible = a.VisibleNodes();
        Assert.Equal(UniverseMapLevel.Universe, a.Level);
        Assert.Equal(visible.Select(node => node.Id), b.VisibleNodes().Select(node => node.Id));
        Assert.Contains(visible, node => node.Kind == UniverseNodeKind.Cluster);
        Assert.Contains(visible, node => node.Kind == UniverseNodeKind.LocalGroup);
        Assert.All(visible, node => Assert.NotEqual(UniverseNodeKind.Star, node.Kind));
        Assert.True(visible.Count <= UniverseMapNavigator.BudgetForLevel(UniverseMapLevel.Universe));
    }

    [Fact]
    public void Layers_ProtectRootAndKeepUniverseFlag()
    {
        Assert.Equal(UniverseMapLayer.Universe, UniverseMapLayers.Toggle(UniverseMapLayer.None, UniverseMapLayer.Universe));
        UniverseMapLayer onlyStars = UniverseMapLayer.Stars;
        Assert.Equal(onlyStars | UniverseMapLayer.Universe, UniverseMapLayers.Toggle(onlyStars, UniverseMapLayer.Stars));
        Assert.Equal(onlyStars | UniverseMapLayer.Universe | UniverseMapLayer.BlackHoles, UniverseMapLayers.Toggle(onlyStars, UniverseMapLayer.BlackHoles));
        Assert.Null(UniverseMapLayers.Find(UniverseMapLayer.None));
        UniverseMapLayerInfo anomalies = UniverseMapLayers.Find(UniverseMapLayer.Anomalies)!.Value;
        Assert.False(anomalies.HasData);
        Assert.True(UniverseMapLayers.Find(UniverseMapLayer.Pulsars)!.Value.HasData);
        Assert.True(UniverseMapLayers.Find(UniverseMapLayer.BlackHoles)!.Value.HasData);
        Assert.Contains(UniverseMapLayers.Catalog, info => info.Layer == UniverseMapLayer.Settlements && info.HasData);
    }

    [Fact]
    public void FocusChange_KeepsRadiusAndRefreshesVisibleSet()
    {
        var map = new UniverseMap(Seed);
        var nav = new UniverseMapNavigator(map, UniverseNodeId.RootId, UniverseMapConfig.UniverseRadiusLy);
        nav.SetQuery("x");
        Assert.Equal("x", nav.Query);
        nav.SetQuery(null);
        Assert.Equal(string.Empty, nav.Query);

        IReadOnlyList<UniverseNode> clusters = map.GetChildren(map.Root);
        UniverseNode cluster = clusters[0];
        Assert.True(nav.FocusOn(cluster.Id));
        Assert.Equal(UniverseMapConfig.UniverseRadiusLy, nav.VisibleRadiusLy);
        Assert.Equal(UniverseMapLevel.Universe, nav.Level);
        Assert.All(nav.VisibleNodes(), node => Assert.True(UniverseMapLayers.IsNodeVisible(nav.Layers, node)));
        Assert.Contains(nav.VisibleNodes(), node => node.Id == cluster.Id);
    }
}