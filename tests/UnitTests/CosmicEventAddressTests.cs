using System;
using DarkSpace.Core.CosmicEvents;
using DarkSpace.Core.UniverseMap;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Иерархические адреса космических событий: уровни, совместимость с картой мироздания,
/// форматирование, дистанции и разбор канонических идентификаторов.
/// </summary>
public sealed class CosmicEventAddressTests
{
    [Fact]
    public void UniverseAddress_HasUniverseLevelAndRootId()
    {
        CosmicEventAddress address = CosmicEventAddress.Universe();
        Assert.Equal(CosmicEventAddressLevel.Universe, address.Level);
        Assert.Equal("u", address.CanonicalId);
        Assert.Equal("Вселенная", address.FormatFull());
        Assert.Equal("Вселенная", address.FormatShort());
        Assert.Null(address.SystemNodeId);
    }

    [Fact]
    public void ClusterAddress_HasClusterLevel()
    {
        CosmicEventAddress address = CosmicEventAddress.Cluster(3);
        Assert.Equal(CosmicEventAddressLevel.Cluster, address.Level);
        Assert.Equal("u/c3", address.CanonicalId);
        Assert.Contains("Скопление 3", address.FormatFull(), StringComparison.Ordinal);
    }

    [Fact]
    public void GroupAddress_HasGroupLevel()
    {
        CosmicEventAddress address = CosmicEventAddress.Group(1, 2);
        Assert.Equal(CosmicEventAddressLevel.Group, address.Level);
        Assert.Contains("Группа 2", address.FormatFull(), StringComparison.Ordinal);
    }

    [Fact]
    public void GalaxyAddress_HasGalaxyLevel()
    {
        CosmicEventAddress address = CosmicEventAddress.Galaxy(1, 2, 42);
        Assert.Equal(CosmicEventAddressLevel.Galaxy, address.Level);
        Assert.Contains("Галактика 42", address.FormatFull(), StringComparison.Ordinal);
        Assert.Contains("Галактика 42", address.FormatShort(), StringComparison.Ordinal);
    }

    [Fact]
    public void SystemAddress_HasSystemLevelAndMatchesUniverseMapId()
    {
        CosmicEventAddress address = CosmicEventAddress.System(0, 0, 1, 2, 7, "KX-7");
        Assert.Equal(CosmicEventAddressLevel.System, address.Level);
        Assert.Equal(UniverseNodeId.System(0, 0, 1, 7), address.SystemNodeId);
        Assert.Equal("u/c0/g0/x1/sec2/s7", address.CanonicalId);
        Assert.Contains("Система KX-7", address.FormatFull(), StringComparison.Ordinal);
    }

    [Fact]
    public void BodyAddress_HasBodyLevelAndCanonicalSuffix()
    {
        CosmicEventAddress address = CosmicEventAddress.Body(0, 0, 1, 2, 7, 3, "KX-7", "KX-7 III");
        Assert.Equal(CosmicEventAddressLevel.Body, address.Level);
        Assert.Equal("u/c0/g0/x1/sec2/s7/b3", address.CanonicalId);
        Assert.Contains("Тело KX-7 III", address.FormatFull(), StringComparison.Ordinal);
        Assert.Contains("тело KX-7 III", address.FormatShort(), StringComparison.Ordinal);
    }

    [Fact]
    public void FormatFull_ContainsEveryHierarchyLevel()
    {
        CosmicEventAddress address = CosmicEventAddress.Body(0, 1, 2, 3, 4, 5);
        string text = address.FormatFull();
        Assert.Contains("Вселенная", text, StringComparison.Ordinal);
        Assert.Contains("Скопление 0", text, StringComparison.Ordinal);
        Assert.Contains("Группа 1", text, StringComparison.Ordinal);
        Assert.Contains("Галактика 2", text, StringComparison.Ordinal);
        Assert.Contains("Сектор 3", text, StringComparison.Ordinal);
        Assert.Contains("Система 4", text, StringComparison.Ordinal);
        Assert.Contains("Тело 5", text, StringComparison.Ordinal);
    }

    [Fact]
    public void FormatShort_ContainsGalaxySectorSystemAndBody()
    {
        string text = CosmicEventAddress.Body(0, 0, 1, 2, 7, 3).FormatShort();
        Assert.Contains("Галактика 1", text, StringComparison.Ordinal);
        Assert.Contains("сектор 2", text, StringComparison.Ordinal);
        Assert.Contains("система 7", text, StringComparison.Ordinal);
        Assert.Contains("тело 3", text, StringComparison.Ordinal);
    }

    [Fact]
    public void DistanceToSelf_IsZero()
    {
        CosmicEventAddress address = CosmicEventTestKit.DefaultAddress;
        Assert.Equal(0.0, address.DistanceLyTo(address), 9);
        Assert.True(address.IsSameSystem(address));
    }

    [Fact]
    public void DistanceBetweenDifferentSystems_IsPositive()
    {
        CosmicEventAddress first = CosmicEventAddress.System(0, 0, 1, 2, 7);
        CosmicEventAddress second = CosmicEventAddress.System(0, 0, 1, 2, 8);
        Assert.True(first.DistanceLyTo(second) > 0.0);
        Assert.False(first.IsSameSystem(second));
    }

    [Fact]
    public void Address_RejectsChildWithoutParent()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new CosmicEventAddress(-1, 0, -1, -1, -1, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CosmicEventAddress(-1, -1, 1, -1, -1, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CosmicEventAddress(0, 0, 1, 2, -1, 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CosmicEventAddress(0, 0, -1, 2, -1, -1));
    }

    [Fact]
    public void Address_RejectsOutOfRangeIndices()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new CosmicEventAddress(16, -1, -1, -1, -1, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CosmicEventAddress(-2, -1, -1, -1, -1, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CosmicEventAddress(0, 0, 256, -1, -1, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CosmicEventAddress(0, 0, 1, 2, 4096, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CosmicEventAddress(0, 0, 1, 2, 7, 64));
    }

    [Fact]
    public void TryParse_CanonicalRoundTrip()
    {
        CosmicEventAddress original = CosmicEventAddress.Body(0, 1, 2, 3, 4, 5, "S", "B");
        Assert.True(CosmicEventAddress.TryParse(original.CanonicalId, out CosmicEventAddress? parsed));
        Assert.NotNull(parsed);
        Assert.Equal(original.ClusterIndex, parsed!.ClusterIndex);
        Assert.Equal(original.GroupIndex, parsed.GroupIndex);
        Assert.Equal(original.GalaxyIndex, parsed.GalaxyIndex);
        Assert.Equal(original.SectorIndex, parsed.SectorIndex);
        Assert.Equal(original.SystemIndex, parsed.SystemIndex);
        Assert.Equal(original.BodyIndex, parsed.BodyIndex);
        Assert.Equal(original.Level, parsed.Level);
    }

    [Fact]
    public void TryParse_RejectsBrokenIdentifiers()
    {
        string[] broken =
        {
            null!,
            string.Empty,
            "   ",
            "x",
            "u/",
            "u/c0/g0/x1/s7/sec2",
            "u/c00/g0/x1/sec2/s7",
            "u/c0/g0/x1/sec2/s7/b3/extra",
            "u/c0/g0/x1/sec2/s7/b",
            "u/c0/g0/x9999999",
            "u/n1",
        };
        foreach (string id in broken)
        {
            Assert.False(CosmicEventAddress.TryParse(id, out CosmicEventAddress? parsed), id);
            Assert.Null(parsed);
        }
    }

    [Fact]
    public void ApproximatePosition_ChangesBetweenSystems()
    {
        CosmicEventAddress first = CosmicEventAddress.System(0, 0, 1, 2, 7);
        CosmicEventAddress second = CosmicEventAddress.System(0, 0, 1, 2, 8);
        Assert.NotEqual(first.PositionLy, second.PositionLy);
        Assert.True(double.IsFinite(first.PositionLy.X));
        Assert.True(double.IsFinite(first.PositionLy.Y));
        Assert.True(double.IsFinite(first.PositionLy.Z));
    }

    [Fact]
    public void NamesAreTrimmedAndLimited()
    {
        CosmicEventAddress shortName = CosmicEventAddress.System(0, 0, 1, 2, 7, "  KX-7  ");
        Assert.Equal("KX-7", shortName.SystemName);
        CosmicEventAddress longName = CosmicEventAddress.System(0, 0, 1, 2, 7, new string('A', 100));
        Assert.Equal(CosmicEventAddress.MaxNameLength, longName.SystemName.Length);
    }
}
