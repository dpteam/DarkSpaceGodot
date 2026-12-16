using System;
using System.Collections.Generic;
using System.Linq;
using DarkSpace.Core.Data;
using DarkSpace.Core.Generation;
using DarkSpace.Core.UniverseMap;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты детерминированной генерации космологии, соседних звёзд и кластеров карты.</summary>
public sealed class UniverseMapGenerationTests
{
    private const ulong Seed = 0x51A7UL;

    [Fact]
    public void LocalStarGenerator_SameSeedIsDeterministic_AndDifferentSeedsDiffer()
    {
        var host = new Vector3D(100.0, -20.0, 40.0);
        ulong bubbleA = LocalStarGenerator.BubbleSeed(0xAAAAUL);
        ulong bubbleB = LocalStarGenerator.BubbleSeed(0xBBBBUL);

        IReadOnlyList<LocalStar> first = LocalStarGenerator.GenerateAll(bubbleA, host);
        IReadOnlyList<LocalStar> second = LocalStarGenerator.GenerateAll(bubbleA, host);
        IReadOnlyList<LocalStar> other = LocalStarGenerator.GenerateAll(bubbleB, host);

        Assert.Equal(UniverseMapConfig.LocalStarCount, first.Count);
        for (int i = 0; i < first.Count; i++)
        {
            Assert.Equal(first[i], second[i]);
            Assert.Equal(first[i], LocalStarGenerator.Generate(bubbleA, i, host));
            Assert.NotEqual(first[i].Seed, other[i].Seed);
            Assert.NotEqual(first[i].PositionLy, other[i].PositionLy);
        }

        Assert.NotEqual(
            first.Select(s => s.Name + "|" + s.PositionLy.X).ToArray(),
            other.Select(s => s.Name + "|" + s.PositionLy.X).ToArray());

        Assert.NotEqual(LocalStarGenerator.BubbleSeed(0xAAAAUL), LocalStarGenerator.BubbleSeed(0xAAABUL));
        Assert.NotEqual(LocalStarGenerator.StarSeed(bubbleA, 0), LocalStarGenerator.StarSeed(bubbleA, 1));
    }

    [Fact]
    public void LocalStarGenerator_RespectsDistanceShellAndStarClasses()
    {
        var host = new Vector3D(-12.5, 7.25, 300.0);
        IReadOnlyList<LocalStar> stars = LocalStarGenerator.GenerateAll(LocalStarGenerator.BubbleSeed(Seed), host);
        foreach (LocalStar star in stars)
        {
            Assert.InRange(star.DistanceLy, UniverseMapConfig.LocalStarMinDistanceLy, UniverseMapConfig.LocalStarsRadiusLy);
            double actual = Distance(host, star.PositionLy);
            Assert.InRange(Math.Abs(actual - star.DistanceLy), 0.0, 0.01);
            Assert.False(string.IsNullOrWhiteSpace(star.Name));
            Assert.True(Enum.IsDefined(typeof(SpectralClass), star.Star));
            Assert.InRange(star.Index, 0, UniverseMapConfig.LocalStarCount - 1);
        }

        Assert.Equal(UniverseMapConfig.LocalStarCount, stars.Select(s => s.Name).Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void LocalStarGenerator_IndexIsStable_WhenCountChanges()
    {
        var host = new Vector3D(5.0, 6.0, 7.0);
        ulong bubble = LocalStarGenerator.BubbleSeed(Seed);
        LocalStar single = LocalStarGenerator.Generate(bubble, 4, host);
        IReadOnlyList<LocalStar> three = LocalStarGenerator.GenerateAll(bubble, host, 3);
        IReadOnlyList<LocalStar> many = LocalStarGenerator.GenerateAll(bubble, host, 20);
        Assert.Equal(3, three.Count);
        Assert.Equal(20, many.Count);
        Assert.Equal(single, many[4]);
        Assert.Equal(three[2], many[2]);
        Assert.Throws<ArgumentOutOfRangeException>(() => LocalStarGenerator.Generate(bubble, -1, host));
        Assert.Throws<ArgumentOutOfRangeException>(() => LocalStarGenerator.GenerateAll(bubble, host, -1));
    }

    [Fact]
    public void NeighborsOfSystem_AreDeterministic_AndDifferBySystemAndWorld()
    {
        var map = new UniverseMap(Seed);
        var repeat = new UniverseMap(Seed);
        var otherWorld = new UniverseMap(Seed + 1);

        UniverseNode systemA = map.GetSystem(0, 0)!;
        UniverseNode systemB = map.GetSystem(0, 1)!;
        UniverseNode bubbleA = map.GetChildren(systemA)[0];
        UniverseNode bubbleB = map.GetChildren(systemB)[0];
        UniverseNode bubbleARepeat = repeat.GetNode(bubbleA.Id)!;
        UniverseNode bubbleAOther = otherWorld.GetNode(bubbleA.Id)!;

        Assert.NotEqual(bubbleA.Seed, bubbleB.Seed);
        Assert.Equal(bubbleA.Seed, bubbleARepeat.Seed);
        Assert.NotEqual(bubbleA.Seed, bubbleAOther.Seed);

        string[] starsA = map.GetChildren(bubbleA).Select(s => StarFingerprint(s)).ToArray();
        string[] starsARepeat = repeat.GetChildren(bubbleARepeat).Select(s => StarFingerprint(s)).ToArray();
        string[] starsB = map.GetChildren(bubbleB).Select(s => StarFingerprint(s)).ToArray();
        string[] starsAOther = otherWorld.GetChildren(bubbleAOther).Select(s => StarFingerprint(s)).ToArray();

        Assert.NotEmpty(starsA);
        Assert.Equal(starsA, starsARepeat);
        Assert.NotEqual(starsA, starsB);
        Assert.NotEqual(starsA, starsAOther);
    }

    [Fact]
    public void NeighborsOfNestedStar_AreDeterministic_AndBoundToHost()
    {
        var map = new UniverseMap(Seed);
        UniverseNode system = map.GetSystem(0, 2)!;
        UniverseNode bubble = map.GetChildren(system)[0];
        UniverseNode neighbor = map.GetChildren(bubble)[0];
        UniverseNode nestedBubble = map.GetChildren(neighbor)[0];
        Assert.Equal(LocalStarGenerator.BubbleSeed(neighbor.Seed), nestedBubble.Seed);

        IReadOnlyList<UniverseNode> nested = map.GetChildren(nestedBubble);
        Assert.Equal(UniverseMapConfig.LocalStarCount, nested.Count);
        foreach (UniverseNode star in nested)
        {
            Assert.True(star.DistanceTo(neighbor) <= UniverseMapConfig.LocalStarsRadiusLy + 1.5);
            Assert.Equal(neighbor.GalaxyIndex, star.GalaxyIndex);
            Assert.Equal(neighbor.SystemIndex, star.SystemIndex);
            Assert.Equal(neighbor.Id, map.GetNode(star.ParentId!)!.ParentId);
        }
    }

    [Fact]
    public void Cosmology_IsDeterministic_AndWithinDeclaredRadii()
    {
        var mapA = new UniverseMap(Seed);
        var mapB = new UniverseMap(Seed);
        var mapC = new UniverseMap(Seed + 7);

        for (int i = 0; i < UniverseMapConfig.ClusterCount; i++)
        {
            UniverseClusterDescriptor a = UniverseCosmology.Cluster(Seed, i);
            UniverseClusterDescriptor b = UniverseCosmology.Cluster(Seed, i);
            Assert.Equal(a, b);
            Assert.Equal(a, mapA.Clusters[i]);
            Assert.NotEqual(a.PositionLy, mapC.Clusters[i].PositionLy);
            Assert.True(a.PositionLy.Length <= UniverseMapConfig.ClusterSpreadLy * 1.1);
            Assert.False(string.IsNullOrWhiteSpace(a.Name));
        }

        for (int i = 0; i < UniverseMapConfig.GroupCount; i++)
        {
            UniverseLocalGroupDescriptor group = UniverseCosmology.Group(Seed, i);
            Assert.Equal(group, UniverseCosmology.Group(Seed, i));
            Assert.Equal(group, mapB.Groups[i]);
            Assert.Equal(i / UniverseMapConfig.GroupsPerCluster, group.ClusterIndex);
            UniverseClusterDescriptor cluster = UniverseCosmology.Cluster(Seed, group.ClusterIndex);
            Assert.True(Distance(group.PositionLy, cluster.PositionLy) <= UniverseMapConfig.ClusterRadiusLy + 1e-6);
        }

        Assert.Throws<ArgumentOutOfRangeException>(() => UniverseCosmology.Cluster(Seed, UniverseMapConfig.ClusterCount));
        Assert.Throws<ArgumentOutOfRangeException>(() => UniverseCosmology.Group(Seed, -1));
    }

    [Fact]
    public void Galaxies_AreBalancedAcrossGroups_AndAnchorToHomeGroup()
    {
        var seen = new HashSet<int>();
        var homeGroup = UniverseCosmology.Group(Seed, 0);
        for (int galaxyIndex = 0; galaxyIndex < UniverseMapConfig.GalaxyCount; galaxyIndex++)
        {
            UniverseGalaxyAnchorDescriptor anchorA = UniverseCosmology.Galaxy(Seed, galaxyIndex);
            UniverseGalaxyAnchorDescriptor anchorB = UniverseCosmology.Galaxy(Seed, galaxyIndex);
            Assert.Equal(anchorA, anchorB);
            Assert.Equal(galaxyIndex % UniverseMapConfig.GroupCount, anchorA.GroupIndex);
            Assert.Equal(anchorA.GroupIndex / UniverseMapConfig.GroupsPerCluster, anchorA.ClusterIndex);
            UniverseLocalGroupDescriptor group = UniverseCosmology.Group(Seed, anchorA.GroupIndex);
            double offset = Distance(anchorA.PositionLy, group.PositionLy);
            Assert.True(offset <= (UniverseMapConfig.GroupRadiusLy * 0.9) + 1e-6);
            if (galaxyIndex == 0)
            {
                Assert.True(offset <= UniverseMapConfig.GroupRadiusLy * 0.05);
                Assert.True(Distance(anchorA.PositionLy, homeGroup.PositionLy) <= UniverseMapConfig.GroupRadiusLy * 0.05);
            }

            seen.Add(anchorA.GroupIndex);
        }

        Assert.Equal(UniverseMapConfig.GroupCount, seen.Count);
        Assert.Throws<ArgumentOutOfRangeException>(() => UniverseCosmology.Galaxy(Seed, UniverseMapConfig.GalaxyCount));
        Assert.Throws<ArgumentOutOfRangeException>(() => UniverseCosmology.GroupIndexForGalaxy(-1));
    }

    [Fact]
    public void GalaxiesInGroup_CoversAllGalaxiesOnce()
    {
        var all = new List<int>();
        for (int group = 0; group < UniverseMapConfig.GroupCount; group++)
        {
            int[] galaxies = UniverseCosmology.GalaxiesInGroup(group);
            Assert.NotEmpty(galaxies);
            Assert.All(galaxies, g => Assert.Equal(group, g % UniverseMapConfig.GroupCount));
            all.AddRange(galaxies);
        }

        Assert.Equal(UniverseMapConfig.GalaxyCount, all.Count);
        Assert.Equal(UniverseMapConfig.GalaxyCount, all.Distinct().Count());
        Assert.Empty(UniverseCosmology.GalaxiesInGroup(-1));
        Assert.Empty(UniverseCosmology.GalaxiesInGroup(UniverseMapConfig.GroupCount));
    }

    [Fact]
    public void GalaxyNeighbors_AreSiblingsInSameGroup_SortedByDistance()
    {
        var map = new UniverseMap(Seed);
        UniverseNode galaxy = map.GetGalaxy(0)!;
        IReadOnlyList<UniverseNode> neighbors = map.GetNeighbors(galaxy);
        int[] expected = UniverseCosmology.GalaxiesInGroup(0).Where(i => i != 0).ToArray();
        Assert.Equal(expected.Length, neighbors.Count);
        Assert.All(neighbors, n => Assert.Equal(0, n.GroupIndex));
        Assert.DoesNotContain(neighbors, n => n.GalaxyIndex == 0);
        double previous = -1.0;
        foreach (UniverseNode neighbor in neighbors)
        {
            double distance = galaxy.DistanceTo(neighbor);
            Assert.True(distance >= previous);
            previous = distance;
        }

        Assert.Equal(neighbors.Select(n => n.Id).ToArray(), map.GetNeighbors(galaxy).Select(n => n.Id).ToArray());

        UniverseNode group = map.GetNode(galaxy.ParentId!)!;
        Assert.Single(map.GetNeighbors(group));
        UniverseNode cluster = map.GetNode(group.ParentId!)!;
        Assert.Equal(UniverseMapConfig.ClusterCount - 1, map.GetNeighbors(cluster).Count);
        Assert.Equal(UniverseMapConfig.ClusterCount, map.GetNeighbors(map.Root).Count);
    }

    [Fact]
    public void AllGalaxies_MatchLegacyGeneratorData()
    {
        var map = new UniverseMap(Seed);
        GalaxyData[] legacy = GalaxyGenerator.GenerateUniverse(Seed);
        for (int i = 0; i < legacy.Length; i++)
        {
            UniverseNode? galaxy = map.GetGalaxy(i);
            Assert.NotNull(galaxy);
            Assert.Equal(legacy[i].Name, galaxy!.Name);
            Assert.Equal(legacy[i].Seed, galaxy.Seed);
            Assert.Equal(i, galaxy.GalaxyIndex);
        }

        foreach (int sample in new[] { 0, 17, 128, 255 })
        {
            Assert.Equal(legacy[sample].StarCount, map.GetChildren(map.GetGalaxy(sample)!).Count);
        }
    }

    private static string StarFingerprint(UniverseNode star)
        => string.Create(
            System.Globalization.CultureInfo.InvariantCulture,
            $"{star.Name}|{star.StarClass}|{star.PositionLy.X:R}|{star.PositionLy.Y:R}|{star.PositionLy.Z:R}|{star.Seed}");

    private static double Distance(Vector3D a, Vector3D b)
    {
        double dx = a.X - b.X;
        double dy = a.Y - b.Y;
        double dz = a.Z - b.Z;
        return Math.Sqrt((dx * dx) + (dy * dy) + (dz * dz));
    }
}
