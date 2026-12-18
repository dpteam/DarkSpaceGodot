using System;
using System.IO;
using DarkSpace.Core.Bases;
using DarkSpace.Core.Data;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Плоская или наклонная поверхность для проверки правил уклона без генерации планеты.</summary>
internal sealed class FixedSlopeTerrainSampler : IBaseTerrainSampler
{
    private readonly double _slope;

    public FixedSlopeTerrainSampler(double slopeDegrees)
    {
        _slope = slopeDegrees;
    }

    public double HeightMeters(BaseSite site, double xMeters, double yMeters) => 0.0;

    public double SlopeDegrees(BaseSite site, BaseGridCell cell) => _slope;
}

/// <summary>Тесты Phase 1: сетка/поворот, коллизии, уклон, связи, каталог, команды и сейв.</summary>
public sealed class BasePlacementTests
{
    private static BasePlacementState Placement(BaseState state, IBaseTerrainSampler? terrain = null)
        => BasePlacementState.Create(state, terrain ?? FlatTerrainSampler.Instance);

    private static BaseState FlatState(BaseSite site, string? name = "Тестовая стройка")
        => BaseSystem.CreateState(BaseTestKit.Normalize(site), name);

    private static void Finish(BaseState state, int slot)
    {
        BaseModuleState? module = state.GetModule(slot);
        Assert.NotNull(module);
        BaseTickResult tick = BaseSystem.Tick(state, module!.BuildTicksRequired);
        Assert.True(tick.Valid, tick.Message);
    }

    private static BasePlacementActionResult Build(
        BasePlacementState placement,
        int slot,
        BaseModuleType type,
        int tier = 1,
        BaseRotation rotation = BaseRotation.Deg0,
        bool finish = true)
    {
        BaseModuleDefinition definition = BaseCatalog.Get(type, tier);
        BaseTestKit.GiveCost(placement.Base, definition);
        BasePlacementActionResult result = BasePlacementSystem.Build(
            placement,
            new BasePlacementCandidate(slot, type, tier, rotation));
        Assert.True(result.Success, result.Message);
        if (finish)
        {
            Finish(placement.Base, slot);
        }

        return result;
    }

    [Theory]
    [InlineData(BaseRotation.Deg0, 2, 1)]
    [InlineData(BaseRotation.Deg90, 1, 2)]
    [InlineData(BaseRotation.Deg180, 2, 1)]
    [InlineData(BaseRotation.Deg270, 1, 2)]
    public void Footprint_RotationSwapsSidesAndKeepsAnchor(BaseRotation rotation, int width, int height)
    {
        var footprint = new BaseFootprint(2, 1, rotation);
        Assert.Equal(width, footprint.RotatedWidth);
        Assert.Equal(height, footprint.RotatedHeight);
        Assert.Equal(2, footprint.CellCount);

        Span<BaseGridCell> buffer = stackalloc BaseGridCell[BasePlacementRules.MaxFootprintCells];
        Assert.True(footprint.TryGetCells(1, 1, 6, 6, buffer, out int count));
        Assert.Equal(2, count);
        Assert.Equal(new BaseGridCell(1, 1), buffer[0]);
        Assert.NotEqual(rotation, BasePlacementRules.NextRotation(rotation));
        BaseRotation fullTurn = rotation;
        for (int i = 0; i < BasePlacementRules.RotationCount; i++)
        {
            fullTurn = BasePlacementRules.NextRotation(fullTurn);
        }

        Assert.Equal(rotation, fullTurn);
    }

    [Fact]
    public void Preview_HangarOnSmallSite_IsOutOfBounds()
    {
        BaseSite site = BaseTestKit.FindOrbitalSite(BaseSiteKind.Orbital, BaseSiteSize.Small);
        BaseState state = FlatState(site);
        BasePlacementState placement = Placement(state);
        BaseTestKit.GiveCost(state, BaseCatalog.Get(BaseModuleType.Hangar, 1));

        BasePlacementPreview preview = BasePlacementSystem.Preview(
            placement,
            new BasePlacementCandidate(1, BaseModuleType.Hangar, 1));

        Assert.False(preview.CanBuild);
        Assert.Equal(BasePlacementErrorCode.OutOfBounds, preview.Code);
        Assert.Empty(preview.Cells);
    }

    [Fact]
    public void Preview_OverlappingFootprints_AreCollision()
    {
        BaseSite site = BaseTestKit.FindOrbitalSite(BaseSiteKind.Orbital, BaseSiteSize.Medium);
        BaseState state = FlatState(site);
        BasePlacementState placement = Placement(state);
        Build(placement, 0, BaseModuleType.Generator);
        Build(placement, 1, BaseModuleType.Storage, rotation: BaseRotation.Deg0, finish: false);

        BasePlacementPreview preview = BasePlacementSystem.Preview(
            placement,
            new BasePlacementCandidate(2, BaseModuleType.Generator, 1));

        Assert.False(preview.CanBuild);
        Assert.Equal(BasePlacementErrorCode.Collision, preview.Code);
        Assert.Contains(preview.Issues, issue => issue.Code == BasePlacementErrorCode.Collision && issue.Blocking);
    }

    [Fact]
    public void Preview_SteepSlope_IsRejected()
    {
        BaseSite site = BaseTestKit.FindOrbitalSite(BaseSiteKind.Orbital, BaseSiteSize.Medium);
        BaseState state = FlatState(site);
        BasePlacementState placement = Placement(state, new FixedSlopeTerrainSampler(30.0));
        BaseTestKit.GiveCost(state, BaseCatalog.Get(BaseModuleType.Generator, 1));

        BasePlacementPreview preview = BasePlacementSystem.Preview(
            placement,
            new BasePlacementCandidate(0, BaseModuleType.Generator, 1));

        Assert.False(preview.CanBuild);
        Assert.Equal(BasePlacementErrorCode.SlopeTooSteep, preview.Code);
        Assert.True(preview.MaxSlopeDegrees > 20.0);
        Assert.True(preview.SlopeLimitDegrees > 0.0);
    }

    [Fact]
    public void Preview_ConsumerWithoutGenerator_HasNoPowerLink()
    {
        BaseSite site = BaseTestKit.FindOrbitalSite(BaseSiteKind.Orbital, BaseSiteSize.Medium);
        BaseState state = FlatState(site);
        BasePlacementState placement = Placement(state);
        BaseTestKit.GiveCost(state, BaseCatalog.Get(BaseModuleType.Habitat, 1));

        BasePlacementPreview preview = BasePlacementSystem.Preview(
            placement,
            new BasePlacementCandidate(0, BaseModuleType.Habitat, 1));

        Assert.False(preview.CanBuild);
        Assert.Equal(BasePlacementErrorCode.NoPowerLink, preview.Code);
        Assert.False(preview.PowerLinked);
    }

    [Fact]
    public void Build_FirstGenerator_QueuesAndDeductsCosts()
    {
        BaseSite site = BaseTestKit.FindOrbitalSite(BaseSiteKind.Orbital, BaseSiteSize.Medium);
        BaseState state = FlatState(site);
        BasePlacementState placement = Placement(state);
        BaseModuleDefinition definition = BaseCatalog.Get(BaseModuleType.Generator, 2);
        BaseTestKit.GiveCost(state, definition);
        int ironBefore = state.Stockpile.CountOf(definition.Cost[0].ItemId);

        BasePlacementActionResult result = BasePlacementSystem.Build(
            placement,
            new BasePlacementCandidate(0, BaseModuleType.Generator, 2, BaseRotation.Deg90));

        Assert.True(result.Success, result.Message);
        Assert.NotNull(state.GetModule(0));
        Assert.Equal(BaseModuleStatus.UnderConstruction, state.GetModule(0)!.Status);
        Assert.Single(state.BuildQueue);
        Assert.True(state.Stockpile.CountOf(definition.Cost[0].ItemId) < ironBefore);
        BasePlacementEntry? entry = placement.GetEntry(0);
        Assert.NotNull(entry);
        Assert.Equal(BaseRotation.Deg90, entry!.Rotation);
        Assert.Equal(2, entry.Tier);
    }

    [Fact]
    public void Preview_EmptyStockpile_ReportsMissingResources()
    {
        BaseSite site = BaseTestKit.FindOrbitalSite(BaseSiteKind.Orbital, BaseSiteSize.Medium);
        BaseState state = FlatState(site);
        BasePlacementState placement = Placement(state);

        BasePlacementPreview preview = BasePlacementSystem.Preview(
            placement,
            new BasePlacementCandidate(0, BaseModuleType.Generator, 1));

        Assert.False(preview.CanBuild);
        Assert.Equal(BasePlacementErrorCode.InsufficientResources, preview.Code);
        Assert.True(preview.MissingItemId > 0);
        Assert.True(preview.MissingCount > 0);
    }

    [Fact]
    public void Build_PlanetaryChain_ValidatesPowerAndOxygenLinks()
    {
        BaseSite site = BaseTestKit.FindPlanetarySite(PlanetType.Rocky, BaseSiteSize.Large);
        BaseState state = FlatState(site);
        BasePlacementState placement = Placement(state);

        Build(placement, 0, BaseModuleType.Generator);
        Build(placement, 1, BaseModuleType.Greenhouse);

        BaseTestKit.GiveCost(state, BaseCatalog.Get(BaseModuleType.Habitat, 1));
        BasePlacementPreview preview = BasePlacementSystem.Preview(
            placement,
            new BasePlacementCandidate(3, BaseModuleType.Habitat, 1, BaseRotation.Deg0));
        Assert.True(preview.CanBuild, preview.Message);
        Assert.True(preview.RequiresOxygen);
        Assert.True(preview.OxygenLinked);
        Assert.True(preview.PowerLinked);
        Assert.True(preview.PowerSourceSlot >= 0);
        Assert.True(preview.OxygenSourceSlot >= 0);

        BasePlacementActionResult built = BasePlacementSystem.Build(
            placement,
            new BasePlacementCandidate(3, BaseModuleType.Habitat, 1, BaseRotation.Deg0));
        Assert.True(built.Success, built.Message);
        Assert.Equal(3, built.SlotIndex);
    }

    [Fact]
    public void Preview_PlanetHabitatWithoutOxygenSource_IsRejected()
    {
        BaseSite site = BaseTestKit.FindPlanetarySite(PlanetType.Rocky, BaseSiteSize.Large);
        BaseState state = FlatState(site);
        BasePlacementState placement = Placement(state);
        Build(placement, 0, BaseModuleType.Generator);
        BaseTestKit.GiveCost(state, BaseCatalog.Get(BaseModuleType.Habitat, 1));

        BasePlacementPreview preview = BasePlacementSystem.Preview(
            placement,
            new BasePlacementCandidate(3, BaseModuleType.Habitat, 1));

        Assert.False(preview.CanBuild);
        Assert.Equal(BasePlacementErrorCode.NoOxygenLink, preview.Code);
        Assert.True(preview.RequiresOxygen);
    }

    [Fact]
    public void Demolish_RemovesModuleAndPlacementEntry()
    {
        BaseSite site = BaseTestKit.FindOrbitalSite(BaseSiteKind.Orbital, BaseSiteSize.Medium);
        BaseState state = FlatState(site);
        BasePlacementState placement = Placement(state);
        Build(placement, 0, BaseModuleType.Generator);

        BasePlacementActionResult result = BasePlacementSystem.Demolish(placement, 0);

        Assert.True(result.Success, result.Message);
        Assert.Null(state.GetModule(0));
        Assert.Null(placement.GetEntry(0));
        Assert.Empty(state.BuildQueue);
    }

    [Fact]
    public void Upgrade_AfterCompletion_SyncsPlacementTier()
    {
        BaseSite site = BaseTestKit.FindOrbitalSite(BaseSiteKind.Orbital, BaseSiteSize.Medium);
        BaseState state = FlatState(site);
        BasePlacementState placement = Placement(state);
        Build(placement, 0, BaseModuleType.Generator);
        BaseModuleDefinition next = BaseCatalog.Get(BaseModuleType.Generator, 2);
        BaseTestKit.GiveCost(state, next);

        BasePlacementActionResult result = BasePlacementSystem.Upgrade(placement, 0);
        Assert.True(result.Success, result.Message);
        Assert.Equal(2, state.GetModule(0)!.UpgradeTier);

        BaseModuleState upgrading = state.GetModule(0)!;
        BaseTickResult tick = BaseSystem.Tick(state, upgrading.UpgradeTicksRequired);
        Assert.True(tick.Valid, tick.Message);
        BasePlacementSystem.Sync(placement);
        Assert.Equal(2, placement.GetEntry(0)!.Tier);
        Assert.Equal(2, state.GetModule(0)!.Tier);
    }

    [Fact]
    public void Catalog_ReportsFootprintsCostsAndLimits()
    {
        BaseSite site = BaseTestKit.FindOrbitalSite(BaseSiteKind.Orbital, BaseSiteSize.Large);
        BaseState state = FlatState(site);
        var generator = BaseCatalog.Get(BaseModuleType.Generator, 1);
        for (int i = 0; i < generator.MaxPerBase; i++)
        {
            BaseTestKit.BuildRaw(state, i, BaseModuleType.Generator);
            Finish(state, i);
        }

        var options = BasePlacementCatalog.Options(state);
        Assert.Equal(BaseCatalog.All.Count, options.Count);
        BaseBuildOption? generatorOption = BasePlacementCatalog.FindOption(state, BaseModuleType.Generator, 1);
        Assert.NotNull(generatorOption);
        Assert.True(generatorOption!.AtLimit);
        Assert.False(generatorOption.Available);
        Assert.Equal(generator.MaxPerBase, generatorOption.ExistingCount);
        Assert.Equal(1, generatorOption.Footprint.RotatedWidth);
        Assert.Equal(1, generatorOption.Footprint.RotatedHeight);
        Assert.Equal(BasePlacementCatalog.TotalCostUnits(generator), generatorOption.TotalCostUnits);
        Assert.Equal(BasePlacementCatalog.GetMaxSlopeDegrees(BaseModuleType.Generator), generatorOption.MaxSlopeDegrees);

        BaseBuildOption? hangar = BasePlacementCatalog.FindOption(state, BaseModuleType.Hangar, 1);
        Assert.NotNull(hangar);
        Assert.Equal(2, hangar!.Footprint.RotatedWidth);
        Assert.Equal(2, hangar.Footprint.RotatedHeight);
        Assert.False(BasePlacementCatalog.RequiresOxygen(BaseSiteKind.Orbital, BaseModuleType.Habitat, 1));
        Assert.True(BasePlacementCatalog.RequiresOxygen(BaseSiteKind.Planetary, BaseModuleType.Habitat, 1));
        Assert.True(BasePlacementCatalog.ProvidesOxygen(BaseModuleType.Greenhouse, 1));
    }

    [Fact]
    public void TerrainSampler_IsDeterministicAndFlatInSpace()
    {
        BaseSite orbital = BaseTestKit.FindOrbitalSite(BaseSiteKind.Orbital, BaseSiteSize.Medium);
        BaseSite rocky = BaseTestKit.FindPlanetarySite(PlanetType.Rocky, BaseSiteSize.Medium);
        Assert.Equal(0.0, BaseTerrainSampler.AmplitudeMeters(orbital));
        Assert.True(BaseTerrainSampler.AmplitudeMeters(rocky) > 0.0);

        double first = BaseTerrainSampler.Instance.HeightMeters(rocky, 13.7, -4.2);
        double second = BaseTerrainSampler.Instance.HeightMeters(rocky, 13.7, -4.2);
        Assert.Equal(first, second, 12);
        Assert.Equal(0.0, BaseTerrainSampler.Instance.HeightMeters(orbital, 13.7, -4.2));
        Assert.Equal(0.0, BaseTerrainSampler.Instance.SlopeDegrees(orbital, new BaseGridCell(0, 0)));
    }

    [Fact]
    public void Save_Roundtrip_PreservesRotationsAndIsStable()
    {
        BaseSite site = BaseTestKit.FindOrbitalSite(BaseSiteKind.Orbital, BaseSiteSize.Large);
        BaseState state = FlatState(site);
        BasePlacementState placement = Placement(state);
        Build(placement, 0, BaseModuleType.Generator);
        BaseTestKit.GiveCost(state, BaseCatalog.Get(BaseModuleType.Storage, 1));
        BasePlacementActionResult storage = BasePlacementSystem.Build(
            placement,
            new BasePlacementCandidate(1, BaseModuleType.Storage, 1, BaseRotation.Deg90));
        Assert.True(storage.Success, storage.Message);

        string placementJson = BasePlacementPersistence.ToJson(placement);
        Assert.Contains("\"schemaVersion\":1", placementJson, StringComparison.Ordinal);
        Assert.Contains("\"placements\"", placementJson, StringComparison.Ordinal);
        Assert.Contains("\"slotIndex\"", placementJson, StringComparison.Ordinal);
        Assert.Contains("\"rotation\"", placementJson, StringComparison.Ordinal);

        string baseJson = BaseSystem.ToJson(state);
        BaseState restoredBase = BaseSystem.ReadJson(baseJson);
        BasePlacementState restored = BasePlacementPersistence.ReadJson(
            restoredBase,
            placementJson,
            FlatTerrainSampler.Instance);

        Assert.Equal(placement.Count, restored.Count);
        Assert.Equal(BaseRotation.Deg90, restored.GetEntry(1)!.Rotation);
        Assert.Equal(BaseRotation.Deg0, restored.GetEntry(0)!.Rotation);
        Assert.Equal(placement.GetCells(1), restored.GetCells(1));
        Assert.Equal(placementJson, BasePlacementPersistence.ToJson(restored));
        Assert.True(BasePlacementPersistence.TryReadJson(restoredBase, placementJson, out BasePlacementState? parsed));
        Assert.NotNull(parsed);
    }

    [Fact]
    public void Save_RejectsCorruptJsonAndForeignSite()
    {
        BaseSite site = BaseTestKit.FindOrbitalSite(BaseSiteKind.Orbital, BaseSiteSize.Medium);
        BaseState state = FlatState(site);
        BasePlacementState placement = Placement(state);
        Build(placement, 0, BaseModuleType.Generator);
        BasePlacementSaveState save = BasePlacementPersistence.Capture(placement);

        Assert.False(BasePlacementSaveState.TryFromJson("{", out _));
        Assert.False(BasePlacementSaveState.TryFromJson(string.Empty, out _));
        Assert.Throws<InvalidDataException>(() => BasePlacementSaveState.FromJson("null"));

        BaseSite otherSite = BaseTestKit.FindOrbitalSite(BaseSiteKind.Lagrange, BaseSiteSize.Medium);
        BaseState other = FlatState(otherSite);
        Assert.Throws<InvalidDataException>(() => BasePlacementPersistence.Restore(other, save));

        save.SchemaVersion = 99;
        Assert.Throws<InvalidDataException>(() => BasePlacementPersistence.Restore(state, save));
    }
}