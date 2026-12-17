using System;
using DarkSpace.Core.CosmicEvents;
using DarkSpace.Core.Secrets;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Адрес секретной системы: резервный диапазон, детерминированное разрешение слота,
/// совместимость с картой мироздания и расстояния/направления.
/// </summary>
public sealed class SecretSystemLocationTests
{
    [Fact]
    public void Resolve_IsDeterministic()
    {
        ulong root = SecretSystemSeeds.Root(197_457_255UL);
        SecretSystemLocation first = SecretSystemLocation.Resolve(root, 3);
        SecretSystemLocation second = SecretSystemLocation.Resolve(root, 3);
        Assert.Equal(first, second);
        Assert.Equal(first.CanonicalId, second.CanonicalId);
    }

    [Fact]
    public void Resolve_DifferentSeedsGiveDifferentAddresses()
    {
        SecretSystemLocation first = SecretSystemLocation.Resolve(SecretSystemSeeds.Root(1UL), 0);
        SecretSystemLocation second = SecretSystemLocation.Resolve(SecretSystemSeeds.Root(2UL), 0);
        Assert.NotEqual(first.CanonicalId, second.CanonicalId);
    }

    [Fact]
    public void Resolve_SlotIsPreservedAndReserved()
    {
        for (int slot = 0; slot < SecretSystemLocation.MaxSecretSlots; slot++)
        {
            SecretSystemLocation location = SecretSystemLocation.Resolve(SecretSystemSeeds.Root(7UL), slot);
            Assert.Equal(slot, location.SecretSlot);
            Assert.InRange(
                location.SystemIndex,
                SecretSystemLocation.SecretSystemIndexMin,
                SecretSystemLocation.MaxSystemIndex);
            Assert.Equal(SecretSystemLocation.SecretSectorIndex, location.SectorIndex);
        }
    }

    [Fact]
    public void Resolve_RejectsOutOfRangeSlotAndNonReservedSystem()
    {
        ulong root = SecretSystemSeeds.Root(1UL);
        Assert.Throws<ArgumentOutOfRangeException>(() => SecretSystemLocation.Resolve(root, -1));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => SecretSystemLocation.Resolve(root, SecretSystemLocation.MaxSecretSlots));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new SecretSystemLocation(0, 0, 1, SecretSystemLocation.SecretSystemIndexMin - 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SecretSystemLocation(16, 0, 1, 4032));
    }

    [Fact]
    public void Location_AddressIsCompatibleWithUniverseNodeId()
    {
        SecretSystemLocation location = SecretSystemLocation.Resolve(SecretSystemSeeds.Root(42UL), 2);
        string nodeId = location.SystemNodeId;
        Assert.StartsWith("u/c", nodeId, StringComparison.Ordinal);
        string suffix = "/s" + location.SystemIndex.ToString(System.Globalization.CultureInfo.InvariantCulture);
        Assert.EndsWith(suffix, nodeId, StringComparison.Ordinal);
        Assert.True(DarkSpace.Core.UniverseMap.UniverseNodeId.TryParse(nodeId, out _));
    }

    [Fact]
    public void Location_TryFromNodeIdRoundTrips()
    {
        SecretSystemLocation original = SecretSystemLocation.Resolve(SecretSystemSeeds.Root(9UL), 5);
        Assert.True(SecretSystemLocation.TryFromNodeId(original.SystemNodeId, out SecretSystemLocation? parsed));
        Assert.NotNull(parsed);
        Assert.Equal(original, parsed);

        Assert.False(SecretSystemLocation.TryFromNodeId("u/c0/g0/x1/s1", out _));
        Assert.False(SecretSystemLocation.TryFromNodeId("garbage", out _));
        Assert.False(SecretSystemLocation.TryFromNodeId(null, out _));
    }

    [Fact]
    public void IsSecretAddress_DetectsReservedSector()
    {
        SecretSystemLocation location = SecretSystemLocation.Resolve(SecretSystemSeeds.Root(3UL), 1);
        Assert.True(SecretSystemLocation.IsSecretAddress(location.ToAddress()));
        Assert.True(SecretSystemLocation.IsSecretAddress(location.ToBodyAddress(4)));

        CosmicEventAddress ordinary = CosmicEventAddress.System(0, 0, 1, 2, 7);
        Assert.False(SecretSystemLocation.IsSecretAddress(ordinary));
        Assert.False(SecretSystemLocation.IsSecretAddress(null));
    }

    [Fact]
    public void Location_DistanceAndDirectionAreConsistent()
    {
        ulong worldSeed = 197_457_255UL;
        SecretSystemDefinition solar = SecretSystemCatalog.SolarSystem;
        SecretSystemLocation location = solar.Location(worldSeed);
        CosmicEventAddress observer = CosmicEventAddress.System(0, 0, 1, 3, 12);

        double distance = location.DistanceLyTo(observer);
        Assert.True(distance > 0.0);
        Assert.Equal(distance, location.ToAddress().DistanceLyTo(observer), 6);

        DarkSpace.Core.Data.Vector3D direction = location.DirectionFrom(observer);
        Assert.True(direction.Length > 0.0);
        string label = SecretHints.DirectionLabel(direction);
        Assert.False(string.IsNullOrWhiteSpace(label));
    }

    [Fact]
    public void Location_CanonicalIdContainsSecretSectorAndBody()
    {
        SecretSystemLocation location = SecretSystemLocation.Resolve(SecretSystemSeeds.Root(11UL), 0);
        Assert.Contains("/sec255", location.CanonicalId, StringComparison.Ordinal);
        Assert.Contains("/s4032", location.CanonicalId, StringComparison.Ordinal);
        Assert.Contains("/b3", location.ToBodyAddress(3).CanonicalId, StringComparison.Ordinal);
        Assert.Equal(location.CanonicalId, location.ToString());
    }
}
