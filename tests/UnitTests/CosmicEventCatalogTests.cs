using System;
using System.Collections.Generic;
using DarkSpace.Core.CosmicEvents;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Каталог случайных космических событий: полнота, уникальность, редкость, обязательные
/// признаки типов (чёрные дыры, сверхновые, столкновения, социалка, пульсары, «тишина»).
/// </summary>
public sealed class CosmicEventCatalogTests
{
    [Fact]
    public void Catalog_HasAtLeastTwentyTypes()
    {
        Assert.True(CosmicEventCatalog.Count >= 20, "Каталог должен содержать минимум 20 типов событий.");
        Assert.NotEmpty(CosmicEventCatalog.All);
    }

    [Fact]
    public void Catalog_AllDefinitionsValidate()
    {
        foreach (CosmicEventDefinition definition in CosmicEventCatalog.All)
        {
            definition.Validate();
        }
    }

    [Fact]
    public void Catalog_IdsAndKindsAreUnique()
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var kinds = new HashSet<CosmicEventKind>();
        foreach (CosmicEventDefinition definition in CosmicEventCatalog.All)
        {
            Assert.True(ids.Add(definition.Id), $"Дубликат id: {definition.Id}");
            Assert.True(kinds.Add(definition.Kind), $"Дубликат kind: {definition.Kind}");
        }

        Assert.Equal(CosmicEventCatalog.Count, ids.Count);
        Assert.Equal(CosmicEventCatalog.Count, kinds.Count);
    }

    [Fact]
    public void Catalog_ByIdAndByKindRoundTrip()
    {
        foreach (CosmicEventDefinition definition in CosmicEventCatalog.All)
        {
            Assert.Same(definition, CosmicEventCatalog.ById(definition.Id));
            Assert.Same(definition, CosmicEventCatalog.ByKind(definition.Kind));
        }
    }

    [Fact]
    public void Catalog_ByIdUnknownReturnsNull()
    {
        Assert.Null(CosmicEventCatalog.ById(null));
        Assert.Null(CosmicEventCatalog.ById(string.Empty));
        Assert.Null(CosmicEventCatalog.ById("no-such-event"));
        Assert.Null(CosmicEventCatalog.ById("BLACK-HOLE-MERGER"));
    }

    [Fact]
    public void Catalog_AllTextsAndScannerCodesNonEmpty()
    {
        foreach (CosmicEventDefinition definition in CosmicEventCatalog.All)
        {
            Assert.False(string.IsNullOrWhiteSpace(definition.Title));
            Assert.False(string.IsNullOrWhiteSpace(definition.ScannerCode));
            Assert.False(string.IsNullOrWhiteSpace(definition.ScannerLine));
            Assert.False(string.IsNullOrWhiteSpace(definition.JournalText));
            Assert.False(string.IsNullOrWhiteSpace(definition.HintText));
            Assert.True(definition.ScannerCode.Length <= 8, $"Слишком длинный код сканера: {definition.ScannerCode}");
        }
    }

    [Fact]
    public void Catalog_UsesAllRarities()
    {
        var rarities = new HashSet<CosmicEventRarity>();
        foreach (CosmicEventDefinition definition in CosmicEventCatalog.All)
        {
            rarities.Add(definition.Rarity);
        }

        Assert.Equal(Enum.GetValues<CosmicEventRarity>().Length, rarities.Count);
    }

    [Fact]
    public void Catalog_CoversAllCategories()
    {
        var categories = new HashSet<CosmicEventCategory>();
        foreach (CosmicEventDefinition definition in CosmicEventCatalog.All)
        {
            categories.Add(definition.Category);
        }

        foreach (CosmicEventCategory category in Enum.GetValues<CosmicEventCategory>())
        {
            Assert.Contains(category, categories);
        }
    }

    [Fact]
    public void BlackHoleMerger_RequiresBlackHoleAndChangesOrbitsMassAndDanger()
    {
        CosmicEventDefinition definition = CosmicEventCatalog.ById("black-hole-merger")!;
        Assert.Equal(CosmicEventKind.BlackHoleMerger, definition.Kind);
        Assert.Equal(CosmicEventCategory.BlackHole, definition.Category);
        Assert.True((definition.RequiredData & CosmicEventDataRequirement.BlackHole) != 0);
        Assert.True((definition.Consequences & CosmicEventConsequenceKind.OrbitShift) != 0);
        Assert.True((definition.Consequences & CosmicEventConsequenceKind.MassChange) != 0);
        Assert.True((definition.Consequences & CosmicEventConsequenceKind.DangerZone) != 0);
        Assert.True((definition.Observability & CosmicEventObservability.Instruments) != 0);
        Assert.Equal(CosmicEventRarity.Legendary, definition.Rarity);
    }

    [Fact]
    public void Supernovae_RequireStarAndAreDangerous()
    {
        foreach (string id in new[] { "supernova", "hypernova" })
        {
            CosmicEventDefinition definition = CosmicEventCatalog.ById(id)!;
            Assert.Equal(CosmicEventCategory.Stellar, definition.Category);
            Assert.True((definition.RequiredData & CosmicEventDataRequirement.Star) != 0);
            Assert.True((definition.Consequences & CosmicEventConsequenceKind.MassChange) != 0);
            Assert.True((definition.Consequences & CosmicEventConsequenceKind.DangerZone) != 0);
            Assert.True(definition.DangerLevel >= 4);
        }
    }

    [Fact]
    public void GammaRayBurst_HasRadiationAndSignalLoss()
    {
        CosmicEventDefinition definition = CosmicEventCatalog.ById("gamma-ray-burst")!;
        Assert.Equal(CosmicEventCategory.GammaRay, definition.Category);
        Assert.True((definition.Consequences & CosmicEventConsequenceKind.Radiation) != 0);
        Assert.True((definition.Consequences & CosmicEventConsequenceKind.SignalLoss) != 0);
        Assert.Equal(5, definition.DangerLevel);
    }

    [Fact]
    public void Collisions_CoverStarsPlanetsAndAsteroids()
    {
        Assert.NotNull(CosmicEventCatalog.ById("star-collision"));
        Assert.NotNull(CosmicEventCatalog.ById("planet-collision"));
        CosmicEventDefinition impact = CosmicEventCatalog.ById("asteroid-impact")!;
        Assert.True((impact.RequiredData & CosmicEventDataRequirement.AsteroidBelt) != 0);
        Assert.True((impact.Consequences & CosmicEventConsequenceKind.Loot) != 0);
    }

    [Fact]
    public void PlanetaryEvents_CoverCaptureAndStarLifecycle()
    {
        Assert.NotNull(CosmicEventCatalog.ById("planet-capture"));
        Assert.NotNull(CosmicEventCatalog.ById("star-birth"));
        Assert.NotNull(CosmicEventCatalog.ById("star-death"));
    }

    [Fact]
    public void SocialEvents_ChangePricesPopulationBoundariesOrReputation()
    {
        foreach (string id in new[] { "revolt", "epidemic", "blockade" })
        {
            CosmicEventDefinition definition = CosmicEventCatalog.ById(id)!;
            Assert.Equal(CosmicEventCategory.Social, definition.Category);
            Assert.True((definition.Consequences & CosmicEventConsequenceKind.PriceShock) != 0);
            Assert.True((definition.Consequences & CosmicEventConsequenceKind.PopulationChange) != 0);
            Assert.True((definition.RequiredData & CosmicEventDataRequirement.Faction) != 0);
        }

        CosmicEventDefinition revolt = CosmicEventCatalog.ById("revolt")!;
        Assert.True((revolt.Consequences & CosmicEventConsequenceKind.ReputationShift) != 0);
        Assert.True((revolt.Consequences & CosmicEventConsequenceKind.BoundaryChange) != 0);
    }

    [Fact]
    public void PulsarEvents_RequirePulsarAndDisturbSignal()
    {
        foreach (string id in new[] { "pulsar-glitch", "magnetic-storm" })
        {
            CosmicEventDefinition definition = CosmicEventCatalog.ById(id)!;
            Assert.Equal(CosmicEventCategory.Pulsar, definition.Category);
            Assert.True((definition.RequiredData & CosmicEventDataRequirement.Pulsar) != 0);
            Assert.True((definition.Consequences & CosmicEventConsequenceKind.SignalLoss) != 0);
        }
    }

    [Fact]
    public void Wanderers_IncludeRoguePlanetAndComet()
    {
        foreach (string id in new[] { "rogue-planet", "wandering-comet" })
        {
            CosmicEventDefinition definition = CosmicEventCatalog.ById(id)!;
            Assert.Equal(CosmicEventCategory.Wanderer, definition.Category);
            Assert.Equal(CosmicEventAddressLevel.Body, definition.AddressLevel);
            Assert.True((definition.Consequences & CosmicEventConsequenceKind.Loot) != 0);
        }
    }

    [Fact]
    public void WormholesAndRifts_ExistAndAreDangerous()
    {
        CosmicEventDefinition wormhole = CosmicEventCatalog.ById("wormhole")!;
        CosmicEventDefinition rift = CosmicEventCatalog.ById("space-rift")!;
        Assert.Equal(CosmicEventCategory.Wormhole, wormhole.Category);
        Assert.Equal(CosmicEventCategory.Wormhole, rift.Category);
        Assert.True(wormhole.DangerLevel >= 4);
        Assert.True(rift.DangerLevel >= 4);
        Assert.True((wormhole.Consequences & CosmicEventConsequenceKind.DangerZone) != 0);
        Assert.True((rift.Consequences & CosmicEventConsequenceKind.SignalLoss) != 0);
    }

    [Fact]
    public void SilenceEvents_LoseSignalAndPopulation()
    {
        foreach (string id in new[] { "signal-silence", "disappearance" })
        {
            CosmicEventDefinition definition = CosmicEventCatalog.ById(id)!;
            Assert.Equal(CosmicEventCategory.Silence, definition.Category);
            Assert.True((definition.Consequences & CosmicEventConsequenceKind.SignalLoss) != 0);
            Assert.True((definition.Observability & CosmicEventObservability.Rumors) != 0);
        }
    }

    [Fact]
    public void GravitationalLens_HasNoDirectDangerButAffectsSignal()
    {
        CosmicEventDefinition definition = CosmicEventCatalog.ById("gravitational-lens")!;
        Assert.Equal(0, definition.DangerLevel);
        Assert.True((definition.Consequences & CosmicEventConsequenceKind.SignalLoss) != 0);
        Assert.Equal(CosmicEventAddressLevel.Galaxy, definition.AddressLevel);
    }

    [Fact]
    public void Catalog_WeightsDurationsEnergyAndDangerAreWithinBounds()
    {
        foreach (CosmicEventDefinition definition in CosmicEventCatalog.All)
        {
            Assert.InRange(definition.Weight, 1, 100);
            Assert.InRange(definition.DangerLevel, 0, 5);
            Assert.True(definition.MinDurationSeconds >= CosmicEventDefinition.MinAllowedDurationSeconds);
            Assert.True(definition.MaxDurationSeconds <= CosmicEventDefinition.MaxAllowedDurationSeconds);
            Assert.True(definition.MinDurationSeconds <= definition.MaxDurationSeconds);
            Assert.InRange(definition.PeakFraction, 0.05, 0.95);
            Assert.InRange(definition.MinEnergy, 0.0, 1.0);
            Assert.InRange(definition.MaxEnergy, definition.MinEnergy, 1.0);
            Assert.NotEqual(CosmicEventObservability.None, definition.Observability);
            Assert.NotEqual(CosmicEventConsequenceKind.None, definition.Consequences);
        }
    }

    [Fact]
    public void Catalog_AverageIntervalGrowsWithRarity()
    {
        CosmicEventPlanConfig config = CosmicEventPlanConfig.Default;
        double common = CosmicEventCatalog.AverageIntervalSeconds(
            CosmicEventCatalog.ById("wandering-comet")!,
            config);
        double legendary = CosmicEventCatalog.AverageIntervalSeconds(
            CosmicEventCatalog.ById("black-hole-merger")!,
            config);
        Assert.True(legendary > common * 4.0, "Легендарное событие должно быть заметно реже обычного.");
        Assert.True(double.IsFinite(legendary) && legendary > 0.0);
    }

    [Fact]
    public void Catalog_RequiredDataIsNeverEmpty()
    {
        foreach (CosmicEventDefinition definition in CosmicEventCatalog.All)
        {
            Assert.NotEqual(CosmicEventDataRequirement.None, definition.RequiredData);
        }
    }
}
