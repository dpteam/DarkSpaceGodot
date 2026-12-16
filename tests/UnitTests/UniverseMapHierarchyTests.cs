using System;
using System.Collections.Generic;
using System.Linq;
using DarkSpace.Core.Data;
using DarkSpace.Core.Generation;
using DarkSpace.Core.UniverseMap;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты иерархии, идентификаторов, LOD/видимости и секторов карты мироздания.</summary>
public sealed class UniverseMapHierarchyTests
{
    private const ulong Seed = 0x51A7UL;

    [Fact]
    public void Root_HasUniverseLevel_AndClustersAsChildren()
    {
        var map = new UniverseMap(Seed);
        Assert.Equal("u", map.Root.Id);
        Assert.Equal(UniverseMapLevel.Universe, map.Root.Level);
        Assert.Equal(UniverseNodeKind.Universe, map.Root.Kind);
        Assert.Null(map.Root.ParentId);

        IReadOnlyList<UniverseNode> clusters = map.GetChildren(map.Root);
        Assert.Equal(UniverseMapConfig.ClusterCount, clusters.Count);
        for (int i = 0; i < clusters.Count; i++)
        {
            Assert.Equal(UniverseMapLevel.Clusters, clusters[i].Level);
            Assert.Equal(UniverseNodeKind.Cluster, clusters[i].Kind);
            Assert.Equal(map.Root.Id, clusters[i].ParentId);
            Assert.Equal(i, clusters[i].ClusterIndex);
            Assert.Equal(UniverseNodeId.Cluster(i), clusters[i].Id);
            Assert.False(string.IsNullOrWhiteSpace(clusters[i].Name));
        }
    }

    [Fact]
    public void Hierarchy_ClustersGroupsGalaxies_IsConsistent()
    {
        var map = new UniverseMap(Seed);
        int totalGalaxies = 0;
        foreach (UniverseNode cluster in map.GetChildren(map.Root))
        {
            IReadOnlyList<UniverseNode> groups = map.GetChildren(cluster);
            Assert.Equal(UniverseMapConfig.GroupsPerCluster, groups.Count);
            foreach (UniverseNode group in groups)
            {
                Assert.Equal(UniverseMapLevel.LocalGroup, group.Level);
                Assert.Equal(cluster.Id, group.ParentId);
                Assert.Equal(cluster.ClusterIndex, group.ClusterIndex);
                IReadOnlyList<UniverseNode> galaxies = map.GetChildren(group);
                Assert.NotEmpty(galaxies);
                foreach (UniverseNode galaxy in galaxies)
                {
                    totalGalaxies++;
                    Assert.Equal(UniverseMapLevel.Galaxy, galaxy.Level);
                    Assert.Equal(group.Id, galaxy.ParentId);
                    Assert.Equal(group.GroupIndex, galaxy.GroupIndex);
                    Assert.Equal(group.ClusterIndex, galaxy.ClusterIndex);
                    Assert.Equal(galaxy.GalaxyIndex % UniverseMapConfig.GroupCount, galaxy.GroupIndex);
                    Assert.Equal(UniverseNodeId.Galaxy(galaxy.ClusterIndex, galaxy.GroupIndex, galaxy.GalaxyIndex), galaxy.Id);
                    Assert.True(galaxy.DistanceTo(group) <= UniverseMapConfig.GroupRadiusLy + 1e-6, "Галактика вне радиуса группы.");
                }
            }
        }

        Assert.Equal(UniverseMapConfig.GalaxyCount, totalGalaxies);
    }

    [Fact]
    public void GalaxyNode_DerivesFromGalaxyData_WithoutChangingIt()
    {
        var map = new UniverseMap(Seed);
        foreach (int galaxyIndex in new[] { 0, 1, 17, 127, 255 })
        {
            GalaxyData data = GalaxyGenerator.GenerateGalaxy(Seed, galaxyIndex);
            UniverseNode? galaxy = map.GetGalaxy(galaxyIndex);
            Assert.NotNull(galaxy);
            Assert.Equal(data.Name, galaxy!.Name);
            Assert.Equal(data.Seed, galaxy.Seed);
            Assert.Equal(UniverseMapConfig.GalaxyRadiusLy, galaxy.RadiusLy);
            Assert.Null(map.GetGalaxy(-1));
            Assert.Null(map.GetGalaxy(UniverseMapConfig.GalaxyCount));
        }
    }

    [Fact]
    public void GalaxyChildren_AreCatalogSystems_WithDeterministicCoordinates()
    {
        var map = new UniverseMap(Seed);
        GalaxyData data = GalaxyGenerator.GenerateGalaxy(Seed, 0);
        UniverseNode galaxy = map.GetGalaxy(0)!;
        IReadOnlyList<UniverseNode> systems = map.GetChildren(galaxy);
        Assert.Equal(data.StarCount, systems.Count);

        StarSystemData first = StarSystemGenerator.GenerateSystem(data, 0);
        UniverseNode node = systems[0];
        Assert.Equal(first.Name, node.Name);
        Assert.Equal(first.Seed, node.Seed);
        Assert.Equal(first.Star, node.StarClass);
        Assert.Equal(UniverseMapLevel.System, node.Level);
        Assert.Equal(UniverseNodeKind.Star, node.Kind);
        Assert.True(node.IsCatalogStar);
        Assert.False(node.IsDerived);
        Assert.Equal(galaxy.Id, node.ParentId);
        Assert.Equal(UniverseNodeId.System(galaxy.ClusterIndex, galaxy.GroupIndex, 0, 0), node.Id);
        Assert.Equal(galaxy.PositionLy.X + (first.X * UniverseMapConfig.GalacticUnitLy), node.PositionLy.X, 3);
        Assert.Equal(galaxy.PositionLy.Y + (first.Y * UniverseMapConfig.GalacticUnitLy), node.PositionLy.Y, 3);
        Assert.Equal(galaxy.PositionLy.Z + (first.Z * UniverseMapConfig.GalacticUnitLy), node.PositionLy.Z, 3);

        for (int i = 0; i < systems.Count; i++)
        {
            Assert.True(systems[i].DistanceTo(galaxy) <= UniverseMapConfig.GalaxyRadiusLy + 1e-6, "Система вне радиуса галактики.");
            Assert.Equal(galaxy.Id, map.GetNode(systems[i].Id)!.ParentId);
        }

        Assert.Null(map.GetSystem(0, systems.Count));
        Assert.Null(map.GetSystem(-1, 0));
    }

    [Fact]
    public void LocalStarsBubble_ContainsGeneratedNeighbors_WithBoundedDepth()
    {
        var map = new UniverseMap(Seed);
        UniverseNode system = map.GetSystem(0, 3)!;
        IReadOnlyList<UniverseNode> children = map.GetChildren(system);
        Assert.Single(children);
        UniverseNode bubble = children[0];
        Assert.Equal(UniverseMapLevel.LocalStars, bubble.Level);
        Assert.Equal(UniverseNodeKind.LocalStars, bubble.Kind);
        Assert.Equal(UniverseNodeId.LocalStars(system.Id), bubble.Id);
        Assert.Equal(system.PositionLy, bubble.PositionLy);
        Assert.Equal(UniverseMapConfig.LocalStarsRadiusLy, bubble.RadiusLy);

        IReadOnlyList<UniverseNode> stars = map.GetChildren(bubble);
        Assert.Equal(UniverseMapConfig.LocalStarCount, stars.Count);
        for (int i = 0; i < stars.Count; i++)
        {
            UniverseNode star = stars[i];
            Assert.Equal(UniverseNodeId.Neighbor(bubble.Id, i), star.Id);
            Assert.Equal(bubble.Id, star.ParentId);
            Assert.Equal(UniverseMapLevel.System, star.Level);
            Assert.True(star.IsDerived);
            Assert.False(star.IsCatalogStar);
            Assert.Equal(1, star.NeighborDepth);
            Assert.Equal(i, star.NeighborIndex);
            Assert.Equal(system.GalaxyIndex, star.GalaxyIndex);
            Assert.Equal(system.SystemIndex, star.SystemIndex);
            Assert.NotNull(star.StarClass);
            Assert.False(string.IsNullOrWhiteSpace(star.Name));
            double distance = star.DistanceTo(system);
            Assert.InRange(distance, UniverseMapConfig.LocalStarMinDistanceLy - 0.01, UniverseMapConfig.LocalStarsRadiusLy + 1.5);
        }

        // Второй уровень вложенности.
        UniverseNode neighbor = stars[0];
        UniverseNode nestedBubble = Assert.Single(map.GetChildren(neighbor));
        Assert.Equal(UniverseNodeId.LocalStars(neighbor.Id), nestedBubble.Id);
        IReadOnlyList<UniverseNode> nestedStars = map.GetChildren(nestedBubble);
        Assert.Equal(UniverseMapConfig.LocalStarCount, nestedStars.Count);
        Assert.All(nestedStars, s => Assert.Equal(2, s.NeighborDepth));
        Assert.Equal(nestedStars[2], map.GetNode(nestedStars[2].Id));
        Assert.Equal(nestedStars[2], map.GetNode(UniverseNodeId.Neighbor(nestedBubble.Id, 2)));

        // Третий уровень запрещён: у звезды глубины 2 окрестностей уже нет.
        Assert.Empty(map.GetChildren(nestedStars[0]));
        Assert.Null(map.GetNode(UniverseNodeId.LocalStars(nestedStars[0].Id)));
        Assert.Null(map.GetNode(nestedBubble.Id + "/ls/n3/ls/n1/ls/n0"));
    }

    [Fact]
    public void GetNode_RejectsUnknownMalformedAndMismatchedIds()
    {
        var map = new UniverseMap(Seed);
        string[] invalid =
        {
            "",
            "x",
            "u/",
            "u/c",
            "u/c00",
            "u/c6",
            "u/c0/g99",
            "u/c0/g2",
            "u/c1/g0",
            "u/c0/g0/x256",
            "u/c0/g0/x1",
            "u/c0/g0/x0/s9999",
            "u/c0/g0/x0/ls/n99",
            "u/c0/g0/x0/ls/ls",
            "u/c0/g0/x0/ls/n0/n1",
            "u/c0/g0/x0/s0/foo",
            "u/c0/g0/x0/s0/ls/n01",
            "u/c-1",
            "u/s0",
        };
        foreach (string id in invalid)
        {
            Assert.Null(map.GetNode(id));
        }

        Assert.Throws<ArgumentNullException>(() => map.GetNode(null!));
        Assert.False(map.TryGetNode(null, out UniverseNode? none));
        Assert.Null(none);
        Assert.False(map.TryGetNode("bad", out _));
        Assert.True(map.TryGetNode("u", out UniverseNode? root));
        Assert.Equal(map.Root, root);
    }

    [Fact]
    public void NodeId_BuildersAndParser_RoundTrip()
    {
        var map = new UniverseMap(Seed);
        UniverseNode system = map.GetSystem(0, 5)!;
        UniverseNode bubble = map.GetChildren(system)[0];
        UniverseNode neighbor = map.GetChildren(bubble)[3];
        UniverseNode nestedBubble = map.GetChildren(neighbor)[0];
        UniverseNode nestedStar = map.GetChildren(nestedBubble)[7];
        UniverseNode galaxy = map.GetGalaxy(0)!;
        UniverseNode group = map.GetNode(galaxy.ParentId!)!;

        UniverseNode[] nodes =
        {
            map.Root, map.GetNode(UniverseNodeId.Cluster(0))!, group, galaxy, system, bubble, neighbor, nestedBubble, nestedStar,
        };
        foreach (UniverseNode node in nodes)
        {
            Assert.True(UniverseNodeId.TryParse(node.Id, out UniverseNodeAddress? address), $"Не разобран {node.Id}");
            Assert.NotNull(address);
            Assert.Equal(node, map.GetNode(node.Id));
            if (node.Id != UniverseNodeId.RootId)
            {
                Assert.Equal(node.ClusterIndex, address!.ClusterIndex);
            }
        }

        UniverseNodeId.TryParse(nestedStar.Id, out UniverseNodeAddress? nestedAddress);
        Assert.NotNull(nestedAddress);
        Assert.Equal(7, nestedAddress!.LastNeighborIndex);
        Assert.Equal(2, nestedAddress.NeighborDepth);
        Assert.False(nestedAddress.EndsWithLocalStars);
        Assert.Equal(3, nestedAddress.NeighborPath[0]);

        UniverseNodeId.TryParse(nestedBubble.Id, out UniverseNodeAddress? bubbleAddress);
        Assert.True(bubbleAddress!.EndsWithLocalStars);
        Assert.Equal(1, bubbleAddress.NeighborDepth);

        Assert.Equal("u/c2/g5/x17/s4", UniverseNodeId.System(2, 5, 17, 4));
        Assert.Equal("u/c2/g5/x17/s4/ls/n9", UniverseNodeId.Neighbor(UniverseNodeId.LocalStars("u/c2/g5/x17/s4"), 9));
        Assert.Throws<ArgumentOutOfRangeException>(() => UniverseNodeId.Cluster(-1));
        Assert.Throws<ArgumentException>(() => UniverseNodeId.LocalStars(""));
        Assert.Throws<ArgumentOutOfRangeException>(() => UniverseNodeId.Neighbor("u/c0/g0/x0/s0/ls", -1));
    }

    [Fact]
    public void Ancestors_ChainFromNodeToRoot()
    {
        var map = new UniverseMap(Seed);
        UniverseNode system = map.GetSystem(2, 4)!;
        UniverseNode bubble = map.GetChildren(system)[0];
        UniverseNode neighbor = map.GetChildren(bubble)[1];
        UniverseNode galaxy = map.GetGalaxy(2)!;
        UniverseNode group = map.GetNode(galaxy.ParentId!)!;
        UniverseNode cluster = map.GetNode(group.ParentId!)!;
        IReadOnlyList<UniverseNode> ancestors = map.GetAncestors(neighbor);
        Assert.Equal(
            new[] { bubble.Id, system.Id, galaxy.Id, group.Id, cluster.Id, map.Root.Id },
            ancestors.Select(a => a.Id).ToArray());
        Assert.Empty(map.GetAncestors(map.Root));
    }

    [Fact]
    public void Scope_IsClassifiedByLowestCommonHierarchyLevel()
    {
        var map = new UniverseMap(Seed);
        UniverseNode systemA = map.GetSystem(0, 0)!;
        UniverseNode bubbleA = map.GetChildren(systemA)[0];
        UniverseNode neighborA = map.GetChildren(bubbleA)[0];
        UniverseNode systemB = map.GetSystem(0, 1)!;
        UniverseNode galaxy0 = map.GetGalaxy(0)!;
        UniverseNode galaxy12 = map.GetGalaxy(12)!;
        UniverseNode galaxy1 = map.GetGalaxy(1)!;
        UniverseNode galaxy2 = map.GetGalaxy(2)!;
        UniverseNode group0 = map.GetNode(galaxy0.ParentId!)!;
        UniverseNode group1 = map.GetNode(galaxy1.ParentId!)!;
        UniverseNode cluster0 = map.GetNode(group0.ParentId!)!;
        UniverseNode group2 = map.GetNode(galaxy2.ParentId!)!;
        UniverseNode cluster1 = map.GetNode(group2.ParentId!)!;
        Assert.Equal(group0.Id, map.GetNode(galaxy12.ParentId!)!.Id);
        Assert.Equal(0, galaxy12.GroupIndex);

        Assert.Equal(UniverseRouteScope.SameSystem, map.GetScope(systemA, systemA));
        Assert.Equal(UniverseRouteScope.SameSystem, map.GetScope(systemA, bubbleA));
        Assert.Equal(UniverseRouteScope.SameSystem, map.GetScope(bubbleA, neighborA));
        Assert.Equal(UniverseRouteScope.SameGalaxy, map.GetScope(systemA, systemB));
        Assert.Equal(UniverseRouteScope.SameGalaxy, map.GetScope(systemA, galaxy0));
        Assert.Equal(UniverseRouteScope.SameGroup, map.GetScope(galaxy0, galaxy12));
        Assert.Equal(UniverseRouteScope.SameCluster, map.GetScope(group0, group1));
        Assert.Equal(UniverseRouteScope.SameCluster, map.GetScope(cluster0, galaxy1));
        Assert.Equal(UniverseRouteScope.SameCluster, map.GetScope(cluster0, group1));
        Assert.Equal(UniverseRouteScope.SameUniverse, map.GetScope(galaxy0, galaxy2));
        Assert.Equal(UniverseRouteScope.SameUniverse, map.GetScope(cluster0, cluster1));
        Assert.Equal(1, cluster1.ClusterIndex);
        Assert.Throws<ArgumentNullException>(() => map.GetScope(null!, systemA));
    }

    [Fact]
    public void Lod_SelectsLevelByVisibleRadius_AndRoundTrips()
    {
        Assert.Equal(UniverseMapLevel.System, UniverseMapLod.SelectLevel(0.5));
        Assert.Equal(UniverseMapLevel.System, UniverseMapLod.SelectLevel(UniverseMapConfig.SystemZoomLy));
        Assert.Equal(UniverseMapLevel.LocalStars, UniverseMapLod.SelectLevel(1.01));
        Assert.Equal(UniverseMapLevel.LocalStars, UniverseMapLod.SelectLevel(UniverseMapConfig.LocalStarsZoomLy));
        Assert.Equal(UniverseMapLevel.Galaxy, UniverseMapLod.SelectLevel(80.1));
        Assert.Equal(UniverseMapLevel.Galaxy, UniverseMapLod.SelectLevel(UniverseMapConfig.GalaxyZoomLy));
        Assert.Equal(UniverseMapLevel.LocalGroup, UniverseMapLod.SelectLevel(UniverseMapConfig.GalaxyZoomLy + 1.0));
        Assert.Equal(UniverseMapLevel.LocalGroup, UniverseMapLod.SelectLevel(UniverseMapConfig.GroupZoomLy));
        Assert.Equal(UniverseMapLevel.Clusters, UniverseMapLod.SelectLevel(UniverseMapConfig.GroupZoomLy + 1.0));
        Assert.Equal(UniverseMapLevel.Clusters, UniverseMapLod.SelectLevel(UniverseMapConfig.ClusterZoomLy));
        Assert.Equal(UniverseMapLevel.Universe, UniverseMapLod.SelectLevel(UniverseMapConfig.ClusterZoomLy + 1.0));
        Assert.Equal(UniverseMapLevel.Universe, UniverseMapLod.SelectLevel(double.PositiveInfinity));
        Assert.Equal(UniverseMapLevel.System, UniverseMapLod.SelectLevel(double.NaN));
        Assert.Equal(UniverseMapLevel.System, UniverseMapLod.SelectLevel(-100.0));

        foreach (UniverseMapLevel level in Enum.GetValues<UniverseMapLevel>())
        {
            double radius = UniverseMapLod.RadiusForLevel(level);
            Assert.Equal(level, UniverseMapLod.SelectLevel(radius));
            Assert.True(UniverseMapLod.NodeBudgetForLevel(level) > 0);
        }

        UniverseMapView fromRadius = UniverseMapView.FromRadius(50.0);
        Assert.Equal(UniverseMapLevel.LocalStars, fromRadius.Level);
        Assert.Equal(50.0, fromRadius.VisibleRadiusLy);
        Assert.Equal(UniverseMapConfig.MaxVisibleNodes, fromRadius.MaxNodes);

        UniverseMapView low = UniverseMapView.FromRadius(-5.0, 0);
        Assert.Equal(UniverseMapLevel.System, low.Level);
        Assert.Equal(1, low.MaxNodes);

        UniverseMapView forLevel = UniverseMapView.ForLevel(UniverseMapLevel.Clusters);
        Assert.Equal(UniverseMapLevel.Clusters, forLevel.Level);
        Assert.Equal(UniverseMapConfig.ClusterZoomLy, forLevel.VisibleRadiusLy);
        Assert.Throws<ArgumentOutOfRangeException>(() => UniverseMapLod.RadiusForLevel((UniverseMapLevel)99));
    }

    [Fact]
    public void CollectVisible_RespectsLevelRadiusBudgetAndDeterminism()
    {
        var map = new UniverseMap(Seed);
        var other = new UniverseMap(Seed);
        UniverseNode system = map.GetSystem(1, 2)!;

        IReadOnlyList<UniverseNode> systemView = map.CollectVisible(UniverseMapView.ForLevel(UniverseMapLevel.System), system.Id);
        Assert.Contains(systemView, n => n.Id == system.Id);
        Assert.All(systemView, n => Assert.Equal(UniverseMapLevel.System, n.Level));
        Assert.All(systemView, n => Assert.True(n.DistanceTo(system) <= UniverseMapConfig.SystemZoomLy + 1e-9));

        IReadOnlyList<UniverseNode> localView = map.CollectVisible(UniverseMapView.FromRadius(60.0), system.Id);
        Assert.Contains(localView, n => n.Id == system.Id);
        Assert.Contains(localView, n => n.IsDerived);
        Assert.DoesNotContain(localView, n => n.Kind == UniverseNodeKind.LocalStars);
        Assert.All(localView, n => Assert.True(n.DistanceTo(system) <= 60.0 + 1e-9));
        Assert.True(localView.Count >= 1 + UniverseMapConfig.LocalStarCount - 1);

        IReadOnlyList<UniverseNode> galaxyView = map.CollectVisible(UniverseMapView.FromRadius(1200.0), system.Id);
        Assert.Contains(galaxyView, n => n.Kind == UniverseNodeKind.Galaxy && n.GalaxyIndex == 1);
        Assert.Contains(galaxyView, n => n.Id == system.Id);
        Assert.All(galaxyView, n => Assert.True(n.DistanceTo(system) <= 1200.0 + 1e-9));

        IReadOnlyList<UniverseNode> budget = map.CollectVisible(new UniverseMapView(UniverseMapLevel.Galaxy, 1200.0, 5), system.Id);
        Assert.True(budget.Count <= 5);

        IReadOnlyList<UniverseNode> universeView = map.CollectVisible(UniverseMapView.ForLevel(UniverseMapLevel.Universe));
        Assert.NotEmpty(universeView);
        Assert.Contains(universeView, n => n.Id == map.Root.Id);
        Assert.True(universeView.Count <= UniverseMapConfig.MaxVisibleNodes);

        IReadOnlyList<UniverseNode> repeat = other.CollectVisible(UniverseMapView.FromRadius(60.0), system.Id);
        Assert.Equal(localView.Select(n => n.Id).ToArray(), repeat.Select(n => n.Id).ToArray());

        Assert.Empty(map.CollectVisible(UniverseMapView.ForLevel(UniverseMapLevel.Galaxy), "bad-id"));
        Assert.Throws<ArgumentOutOfRangeException>(() => map.CollectVisible(new UniverseMapView((UniverseMapLevel)42, 10.0, 10)));
    }

    [Fact]
    public void NodesAreIndependentOfAccessOrder_AndBelongToSingleMap()
    {
        var mapA = new UniverseMap(Seed);
        var mapB = new UniverseMap(Seed);
        int groupIndex = 3 % UniverseMapConfig.GroupCount;
        string systemId = UniverseNodeId.System(groupIndex / UniverseMapConfig.GroupsPerCluster, groupIndex, 3, 10);

        UniverseNode fromA = mapA.GetNode(systemId)!;
        _ = mapA.GetChildren(mapA.GetGalaxy(3)!);
        _ = mapA.GetNode(systemId);
        UniverseNode fromB = mapB.GetNode(systemId)!;
        Assert.Equal(fromA, fromB);

        var otherSeedMap = new UniverseMap(Seed + 1);
        Assert.Throws<ArgumentException>(() => otherSeedMap.GetChildren(fromA));
        Assert.Throws<ArgumentException>(() => otherSeedMap.GetNeighbors(fromA));
        Assert.Throws<ArgumentException>(() => otherSeedMap.GetAncestors(fromA));
        Assert.Throws<ArgumentException>(() => otherSeedMap.GetTravelTargets(fromA));
        Assert.Throws<ArgumentNullException>(() => mapA.GetChildren(null!));
    }

    [Fact]
    public void Sectors_ClusterGalaxySystems_Deterministically()
    {
        var map = new UniverseMap(Seed);
        UniverseNode galaxy = map.GetGalaxy(0)!;
        IReadOnlyList<UniverseSectorCluster> sectors = map.GetSectors(galaxy);
        IReadOnlyList<UniverseNode> systems = map.GetChildren(galaxy);

        Assert.NotEmpty(sectors);
        Assert.Equal(systems.Count, sectors.Sum(s => s.Count));
        Assert.Equal(systems.Count, sectors.Sum(s => s.NodeIds.Count));
        HashSet<string> allIds = sectors.SelectMany(s => s.NodeIds).ToHashSet(StringComparer.Ordinal);
        Assert.Equal(systems.Count, allIds.Count);
        Assert.Equal(systems.Count, systems.Count(s => allIds.Contains(s.Id)));

        for (int i = 0; i < sectors.Count; i++)
        {
            UniverseSectorCluster sector = sectors[i];
            Assert.Equal(sector.Count, sector.NodeIds.Count);
            Assert.True(sector.RadiusLy >= 0.0);
            Assert.All(sector.NodeIds, id => Assert.Equal(sector.Sector, map.GetSector(map.GetNode(id)!, UniverseMapConfig.SectorSizeLy)));
            if (i > 0)
            {
                Assert.True(CompareSectors(sectors[i - 1].Sector, sector.Sector) < 0);
            }
        }

        var other = new UniverseMap(Seed);
        IReadOnlyList<UniverseSectorCluster> repeat = other.GetSectors(other.GetGalaxy(0)!);
        Assert.Equal(sectors.Select(s => s.Sector.Id).ToArray(), repeat.Select(s => s.Sector.Id).ToArray());
        Assert.Equal(sectors.Select(s => s.Count).ToArray(), repeat.Select(s => s.Count).ToArray());

        IReadOnlyList<UniverseSectorCluster> fine = map.GetSectors(galaxy, 10.0);
        Assert.True(fine.Count >= sectors.Count);

        Assert.Throws<ArgumentException>(() => map.GetSectors(map.GetSystem(0, 0)!));
        Assert.Throws<ArgumentOutOfRangeException>(() => map.GetSectors(galaxy, 0.0));
        Assert.Throws<ArgumentNullException>(() => map.GetSector(null!));
    }

    [Fact]
    public void CatalogNeighbors_AreWithinRadius_SortedAndSymmetric()
    {
        var map = new UniverseMap(Seed);
        UniverseNode galaxy = map.GetGalaxy(0)!;
        IReadOnlyList<UniverseNode> systems = map.GetChildren(galaxy);
        int pairs = 0;
        foreach (UniverseNode system in systems.Take(80))
        {
            IReadOnlyList<UniverseNode> neighbors = map.GetNeighbors(system);
            double previous = -1.0;
            foreach (UniverseNode neighbor in neighbors)
            {
                Assert.NotEqual(system.Id, neighbor.Id);
                Assert.Equal(system.GalaxyIndex, neighbor.GalaxyIndex);
                double distance = system.DistanceTo(neighbor);
                Assert.True(distance <= UniverseMapConfig.NeighborQueryRadiusLy + 1e-9);
                Assert.True(distance >= previous);
                previous = distance;
                pairs++;
            }
        }

        Assert.True(pairs > 0, "В галактике 0 не нашлось каталожных пар ближе радиуса соседства.");
    }

    [Fact]
    public void TravelTargets_ListNearestGoalNodes()
    {
        var map = new UniverseMap(Seed);
        UniverseNode system = map.GetSystem(0, 0)!;
        IReadOnlyList<UniverseNode> targets = map.GetTravelTargets(system, 8);
        Assert.InRange(targets.Count, 1, 8);
        Assert.DoesNotContain(targets, t => t.Id == system.Id);
        Assert.Contains(targets, t => t.Kind == UniverseNodeKind.LocalStars);
        Assert.Contains(targets, t => t.IsDerived);
        double previous = -1.0;
        foreach (UniverseNode target in targets)
        {
            double distance = system.DistanceTo(target);
            Assert.True(distance >= previous);
            previous = distance;
        }

        Assert.Equal(targets.Select(t => t.Id).ToArray(), map.GetTravelTargets(system, 8).Select(t => t.Id).ToArray());
    }

    private static int CompareSectors(UniverseSector a, UniverseSector b)
    {
        int byX = a.X.CompareTo(b.X);
        if (byX != 0)
        {
            return byX;
        }

        int byY = a.Y.CompareTo(b.Y);
        return byY != 0 ? byY : a.Z.CompareTo(b.Z);
    }
}
