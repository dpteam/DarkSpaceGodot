using System;
using System.Collections.Generic;
using DarkSpace.Core.Sectants;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты артефактов, «жёлтых радиоволн», засад, кражи и продажи.</summary>
public sealed class ArtifactSignalTests
{
    [Fact]
    public void Catalog_CountsAndValidate()
    {
        Assert.True(ArtifactCatalog.Validate(out string? error), error);
        Assert.Equal(7, ArtifactCatalog.Count);
        Assert.Equal(ArtifactCatalog.Count, ArtifactCatalog.All.Count);
        foreach (ArtifactDefinition def in ArtifactCatalog.All)
        {
            Assert.StartsWith("artifact_", def.Id, StringComparison.Ordinal);
            Assert.False(string.IsNullOrWhiteSpace(def.Name));
            Assert.True(def.BasePrice > 0);
        }
    }

    [Fact]
    public void Catalog_ScienceFolioScientistsDouble()
    {
        Assert.Equal(2400, ArtifactCatalog.GetSalePrice("artifact_science_folio", RaceValuationGroup.Scientists));
        Assert.Equal(1200, ArtifactCatalog.GetSalePrice("artifact_science_folio", RaceValuationGroup.Traders));
    }

    [Fact]
    public void Catalog_ValuationsDifferByRace()
    {
        Assert.True(ArtifactCatalog.GetSalePrice("artifact_science_folio", RaceValuationGroup.Scientists)
            > ArtifactCatalog.GetSalePrice("artifact_science_folio", RaceValuationGroup.Warriors));
        Assert.True(ArtifactCatalog.GetSalePrice("artifact_weapon_fragment", RaceValuationGroup.Warriors)
            > ArtifactCatalog.GetSalePrice("artifact_weapon_fragment", RaceValuationGroup.Scientists));
        Assert.True(ArtifactCatalog.GetSalePrice("artifact_ancient_relic", RaceValuationGroup.Mystics)
            > ArtifactCatalog.GetSalePrice("artifact_ancient_relic", RaceValuationGroup.Traders));
        Assert.True(ArtifactCatalog.GetSalePrice("artifact_navigation_core", RaceValuationGroup.Traders)
            > ArtifactCatalog.GetSalePrice("artifact_navigation_core", RaceValuationGroup.Mystics));
    }

    [Fact]
    public void Scan_ExploredReturnsNull()
    {
        ArtifactSystem artifacts = ArtifactSystem.Create(1UL);
        Assert.Null(artifacts.ScanPlanet(1UL, alreadyExplored: true));
        Assert.Equal(0, artifacts.CaptureState().ScanCount);
    }

    [Fact]
    public void Scan_ReturnsYellowWaveAndDeterministic()
    {
        ArtifactSystem first = ArtifactSystem.Create(2UL);
        ArtifactSystem second = ArtifactSystem.Create(2UL);

        ArtifactSignal? left = first.ScanPlanet(123UL, alreadyExplored: false);
        ArtifactSignal? right = second.ScanPlanet(123UL, alreadyExplored: false);

        Assert.True(left.HasValue);
        Assert.True(right.HasValue);
        Assert.Contains("Жёлтые радиоволны", left!.Value.Label, StringComparison.Ordinal);
        Assert.Equal(left.Value.Kind, right!.Value.Kind);
        Assert.Equal(left.Value.ArtifactId, right.Value.ArtifactId);
        Assert.Equal(1, first.CaptureState().ScanCount);
    }

    [Fact]
    public void Scan_CoversArtifactToolAndAmbush()
    {
        ArtifactSystem artifacts = ArtifactSystem.Create(3UL);
        var kinds = new HashSet<RadarSignalKind>();
        for (ulong key = 0; key < 200; key++)
        {
            ArtifactSignal? signal = artifacts.ScanPlanet(key, alreadyExplored: false);
            Assert.True(signal.HasValue);
            kinds.Add(signal!.Value.Kind);
        }

        Assert.Contains(RadarSignalKind.Artifact, kinds);
        Assert.Contains(RadarSignalKind.SurfaceTool, kinds);
        Assert.Contains(RadarSignalKind.PirateAmbush, kinds);
    }

    [Fact]
    public void Resolve_ArtifactAddsRecord()
    {
        ArtifactSystem artifacts = ArtifactSystem.Create(4UL);
        ArtifactSignal signal = FindSignal(artifacts, RadarSignalKind.Artifact);

        ArtifactResolution resolution = artifacts.ResolveSignal(signal, second: 42);

        Assert.False(resolution.IsAmbush);
        Assert.Equal(signal.ArtifactId, resolution.ArtifactId);
        Assert.Equal(1, artifacts.RecordCount);
        Assert.Equal(0, artifacts.AmbushCount);
        ArtifactRecord? record = artifacts.CaptureState().Find(signal.ArtifactId);
        Assert.NotNull(record);
        Assert.Equal(ArtifactOwnerKind.Neutral, record!.Owner);
        Assert.Equal(42L, record.DiscoveredSecond);
    }

    [Fact]
    public void Resolve_Ambush_ReturnsFleetAndJamming()
    {
        ArtifactSystem artifacts = ArtifactSystem.Create(5UL);
        ArtifactSignal signal = FindSignal(artifacts, RadarSignalKind.PirateAmbush);

        ArtifactResolution resolution = artifacts.ResolveSignal(signal);

        Assert.True(resolution.IsAmbush);
        Assert.Equal(string.Empty, resolution.ArtifactId);
        Assert.InRange(resolution.FleetSize, 2, 6);
        Assert.InRange(resolution.JammingStrength, 40, 90);
        Assert.Equal(1, artifacts.AmbushCount);
        Assert.Equal(0, artifacts.RecordCount);
    }

    [Fact]
    public void Theft_NormalEmpireDeltaRange()
    {
        ArtifactSystem artifacts = ArtifactSystem.Create(6UL);

        ArtifactTheftResult result = artifacts.TrySteal(
            "artifact_science_folio",
            ArtifactOwnerKind.Empire,
            77UL);

        Assert.True(result.Success);
        Assert.InRange(result.RelationDelta, -7, -3);
        Assert.True(result.TriggersShipAttack);
        Assert.Equal(1, artifacts.StolenCount);
        Assert.True(artifacts.CaptureState().Find("artifact_science_folio")!.IsStolen);
    }

    [Fact]
    public void Theft_SectantsHundredAndAttack()
    {
        ArtifactSystem artifacts = ArtifactSystem.Create(7UL);

        ArtifactTheftResult result = artifacts.TrySteal(
            "artifact_ancient_relic",
            ArtifactOwnerKind.Sectants,
            88UL);

        Assert.True(result.Success);
        Assert.Equal(-100, result.RelationDelta);
        Assert.True(result.TriggersShipAttack);
        Assert.Contains("Сектантов", result.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Theft_NeutralFails()
    {
        ArtifactSystem artifacts = ArtifactSystem.Create(8UL);

        ArtifactTheftResult result = artifacts.TrySteal(
            "artifact_ancient_relic",
            ArtifactOwnerKind.Neutral,
            1UL);

        Assert.False(result.Success);
        Assert.Equal(0, result.RelationDelta);
        Assert.False(result.TriggersShipAttack);
        Assert.Equal(0, artifacts.StolenCount);
    }

    [Fact]
    public void Sell_And_Trophy()
    {
        ArtifactSystem seller = ArtifactSystem.Create(9UL);
        seller.TrySteal("artifact_science_folio", ArtifactOwnerKind.Empire, 1UL);
        int price = seller.Sell("artifact_science_folio", RaceValuationGroup.Scientists);
        int second = seller.Sell("artifact_science_folio", RaceValuationGroup.Scientists);

        Assert.Equal(2400, price);
        Assert.Equal(0, second);
        Assert.True(seller.CaptureState().Find("artifact_science_folio")!.IsSold);

        ArtifactSystem collector = ArtifactSystem.Create(10UL);
        collector.TrySteal("artifact_ancient_relic", ArtifactOwnerKind.Empire, 2UL);
        Assert.True(collector.PlaceTrophy("artifact_ancient_relic", "colony:ash"));
        Assert.Equal(1, collector.TrophyCount);
        Assert.Equal(2, collector.StolenCount + collector.TrophyCount);
        Assert.False(collector.PlaceTrophy("artifact_ancient_relic", string.Empty));
        Assert.False(collector.PlaceTrophy("artifact_unknown", "colony:ash"));
    }

    [Fact]
    public void SurfaceTool_PainterAndTerraformer()
    {
        ArtifactSystem artifacts = ArtifactSystem.Create(11UL);

        SurfaceChange painted = artifacts.ApplySurfaceTool(
            "artifact_surface_painter",
            5UL,
            "#A1B2C3");
        SurfaceChange terraformed = artifacts.ApplySurfaceTool(
            "artifact_terraformer",
            6UL,
            "#00FF00");

        Assert.False(painted.Terraformed);
        Assert.Equal("#A1B2C3", painted.ColorHex);
        Assert.True(terraformed.Terraformed);
        Assert.Equal("#00FF00", terraformed.ColorHex);
    }

    [Fact]
    public void SurfaceTool_RejectsNonToolAndBadColor()
    {
        ArtifactSystem artifacts = ArtifactSystem.Create(12UL);

        SurfaceChange notTool = artifacts.ApplySurfaceTool("artifact_science_folio", 1UL, "#FFFFFF");
        SurfaceChange badColor = artifacts.ApplySurfaceTool("artifact_surface_painter", 1UL, "red");

        Assert.False(notTool.Terraformed);
        Assert.Equal(string.Empty, notTool.ColorHex);
        Assert.Equal(string.Empty, badColor.ColorHex);
        Assert.False(ArtifactSystem.IsValidColor("#GGGGGG"));
        Assert.False(ArtifactSystem.IsValidColor(null));
        Assert.True(ArtifactSystem.IsValidColor("#a1B2c3"));
    }

    [Fact]
    public void StateNormalize_DropsUnknownAndClamps()
    {
        var state = new ArtifactState
        {
            StolenCount = -4,
            TrophyCount = -2,
            AmbushCount = -1,
            ScanCount = -9,
            Records = new List<ArtifactRecord>
            {
                new() { ArtifactId = "artifact_science_folio", DiscoveredSecond = -5 },
                new() { ArtifactId = "artifact_science_folio", IsSold = true, IsTrophy = true, ColonyId = "x" },
                new() { ArtifactId = "artifact_unknown" },
            },
        };

        state.Normalize();

        Assert.Equal(0, state.StolenCount);
        Assert.Equal(0, state.TrophyCount);
        Assert.Equal(0, state.AmbushCount);
        Assert.Equal(0, state.ScanCount);
        Assert.Single(state.Records);
        Assert.Equal(0L, state.Records[0].DiscoveredSecond);
        Assert.Equal(string.Empty, state.Records[0].ColonyId);
        Assert.False(state.Records[0].IsTrophy);
    }

    private static ArtifactSignal FindSignal(ArtifactSystem artifacts, RadarSignalKind kind)
    {
        for (ulong key = 0; key < 500; key++)
        {
            ArtifactSignal? signal = artifacts.ScanPlanet(key, alreadyExplored: false);
            if (signal.HasValue && signal.Value.Kind == kind)
            {
                return signal.Value;
            }
        }

        throw new InvalidOperationException($"Сигнал {kind} не найден.");
    }
}