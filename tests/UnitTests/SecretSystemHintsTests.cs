using System;
using DarkSpace.Core.CosmicEvents;
using DarkSpace.Core.Data;
using DarkSpace.Core.Secrets;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Подсказки секретных систем: направление, полоса дистанции, слухи и раскрытие адреса
/// только при известных координатах.
/// </summary>
public sealed class SecretSystemHintsTests
{
    private const ulong WorldSeed = 197_457_255UL;

    [Fact]
    public void DirectionLabel_UsesDominantAxis()
    {
        Assert.Equal("к внешнему краю", SecretHints.DirectionLabel(new Vector3D(9.0, 1.0, 1.0)));
        Assert.Equal("к ядру галактики", SecretHints.DirectionLabel(new Vector3D(-9.0, 1.0, 1.0)));
        Assert.Equal("вдоль рукава на север", SecretHints.DirectionLabel(new Vector3D(0.0, 9.0, 1.0)));
        Assert.Equal("вдоль рукава на юг", SecretHints.DirectionLabel(new Vector3D(0.0, -9.0, 1.0)));
        Assert.Equal("над плоскостью диска", SecretHints.DirectionLabel(new Vector3D(0.0, 0.0, 9.0)));
        Assert.Equal("под плоскостью диска", SecretHints.DirectionLabel(new Vector3D(0.0, 0.0, -9.0)));
    }

    [Fact]
    public void DistanceBand_UsesThresholds()
    {
        Assert.Equal("совсем рядом", SecretHints.DistanceBand(5.0));
        Assert.Equal("в дне пути", SecretHints.DistanceBand(50.0));
        Assert.Equal("в нескольких прыжках", SecretHints.DistanceBand(500.0));
        Assert.Equal("далеко", SecretHints.DistanceBand(5_000.0));
        Assert.Equal("на другом краю", SecretHints.DistanceBand(50_000.0));
        Assert.Equal("совсем рядом", SecretHints.DistanceBand(double.NaN));
    }

    [Fact]
    public void Rumor_IsDeterministic()
    {
        SecretSystemDefinition solar = SecretSystemCatalog.SolarSystem;
        CosmicEventAddress observer = CosmicEventAddress.System(0, 0, 1, 3, 12);
        string first = SecretHints.Rumor(solar, WorldSeed, observer, 0);
        string second = SecretHints.Rumor(solar, WorldSeed, observer, 0);
        Assert.Equal(first, second);
        Assert.False(string.IsNullOrWhiteSpace(first));
        Assert.Contains(solar.ApproachHint, first, StringComparison.Ordinal);

        var distinct = new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);
        foreach (string rumor in SecretHints.Rumors(solar, WorldSeed, observer, 5))
        {
            distinct.Add(rumor);
        }

        Assert.True(distinct.Count >= 2, "Слухи должны различаться между собой.");
    }

    [Fact]
    public void Rumor_HidesExactAddress()
    {
        SecretSystemDefinition solar = SecretSystemCatalog.SolarSystem;
        CosmicEventAddress observer = CosmicEventAddress.System(0, 0, 1, 3, 12);
        string rumor = SecretHints.Rumor(solar, WorldSeed, observer, 2);
        Assert.DoesNotContain("u/c", rumor, StringComparison.Ordinal);
        Assert.DoesNotContain("/s4032", rumor, StringComparison.Ordinal);
    }

    [Fact]
    public void Rumors_RejectBadCountAndIndex()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => SecretHints.Rumors(SecretSystemCatalog.SolarSystem, WorldSeed, CosmicEventAddress.Universe(), 10));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => SecretHints.Rumor(SecretSystemCatalog.SolarSystem, WorldSeed, CosmicEventAddress.Universe(), -1));
    }

    [Fact]
    public void RevealedAddress_DependsOnCoordinates()
    {
        SecretSystemDefinition solar = SecretSystemCatalog.SolarSystem;
        Assert.Null(SecretHints.RevealedAddress(solar, WorldSeed, coordinatesKnown: false));
        string? address = SecretHints.RevealedAddress(solar, WorldSeed, coordinatesKnown: true);
        Assert.NotNull(address);
        Assert.Contains("Система", address!, StringComparison.Ordinal);
        Assert.Contains("Солнечная система", address!, StringComparison.Ordinal);
    }

    [Fact]
    public void HierarchyLine_ContainsNodeIdAndSlot()
    {
        SecretSystemDefinition solar = SecretSystemCatalog.SolarSystem;
        string line = SecretHints.HierarchyLine(solar, WorldSeed);
        SecretSystemLocation location = solar.Location(WorldSeed);
        Assert.Contains(location.SystemNodeId, line, StringComparison.Ordinal);
        Assert.Contains(location.CanonicalId, line, StringComparison.Ordinal);
        string slot = solar.SecretSlot.ToString(System.Globalization.CultureInfo.InvariantCulture);
        Assert.Contains(slot, line, StringComparison.Ordinal);
    }
}
