using System;
using System.Collections.Generic;
using DarkSpace.Core.Biosphere;
using DarkSpace.Core.Data;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты гиперземель: классификация массы, правила, гипердеревья, гигантская фауна, бюджеты.</summary>
public sealed class BiosphereHyperEarthTests
{
    [Fact]
    public void Classifier_PlanetData_DetectsHyperEarthByGravityAndRadius()
    {
        PlanetMassProfile hyper = HyperEarthClassifier.Classify(BiosphereTestKit.Planet(PlanetType.Jungle, 1.9));
        Assert.Equal(PlanetMassClass.HyperEarth, hyper.MassClass);
        Assert.True(hyper.IsHyperEarth);
        Assert.True(hyper.IsSuperEarth);
        Assert.True(hyper.HasSolidSurface);
        Assert.Equal(PlanetType.Jungle, hyper.Biome);
        Assert.InRange(hyper.RadiusKm, 7000.0, 7100.0);
        Assert.InRange(hyper.MassEarth, 2.0, 2.6);
        Assert.Equal(1.9, hyper.GravityG, 3);
        Assert.Equal("гиперземля", hyper.ClassTitle);
        Assert.Contains("M⊕", hyper.Description);

        PlanetMassProfile super = HyperEarthClassifier.Classify(BiosphereTestKit.Planet(PlanetType.Jungle, 1.0));
        Assert.Equal(PlanetMassClass.SuperEarth, super.MassClass);
        Assert.True(super.IsSuperEarth);
        Assert.False(super.IsHyperEarth);

        PlanetMassProfile desert = HyperEarthClassifier.Classify(BiosphereTestKit.Planet(PlanetType.Desert, 1.5));
        Assert.Equal(PlanetMassClass.Terrestrial, desert.MassClass);
        Assert.False(desert.IsSuperEarth);
        Assert.False(desert.IsHyperEarth);

        DarkSpace.Core.GalacticWonders.PlanetClass category = DarkSpace.Core.GalacticWonders.PlanetClassGenerator.Create(
            DarkSpace.Core.GalacticWonders.PlanetClassCatalog.BiosphereId,
            12345UL);
        PlanetMassProfile fromWonder = HyperEarthClassifier.Classify(category);
        Assert.Equal(PlanetType.Jungle, fromWonder.Biome);
        Assert.InRange(fromWonder.RadiusKm, 7000.0, 7100.0);
        Assert.True(fromWonder.IsSuperEarth);
        Assert.False(fromWonder.IsHyperEarth);

        Assert.Throws<ArgumentNullException>(() => HyperEarthClassifier.Classify((PlanetData)null!));
        Assert.Throws<ArgumentNullException>(() => HyperEarthClassifier.Classify((DarkSpace.Core.GalacticWonders.PlanetClass)null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => HyperEarthClassifier.Classify(BiosphereTestKit.Planet((PlanetType)999, 1.9)));
    }

    [Fact]
    public void Classifier_PhysicalBoundaries_ClassifyAllMassClasses()
    {
        Assert.Equal(PlanetMassClass.HyperEarth, HyperEarthClassifier.ClassifyPhysical(7008.0, 1.8).MassClass);
        Assert.Equal(PlanetMassClass.HyperEarth, HyperEarthClassifier.ClassifyPhysical(7008.0, 1.5).MassClass);
        Assert.Equal(PlanetMassClass.SuperEarth, HyperEarthClassifier.ClassifyPhysical(7008.0, 1.49).MassClass);
        Assert.Equal(PlanetMassClass.SuperEarth, HyperEarthClassifier.ClassifyPhysical(7008.0, 1.3).MassClass);
        Assert.Equal(PlanetMassClass.Terrestrial, HyperEarthClassifier.ClassifyPhysical(6371.0, 2.0).MassClass);
        Assert.Equal(PlanetMassClass.SubTerrestrial, HyperEarthClassifier.ClassifyPhysical(3389.0, 1.0).MassClass);
        Assert.Equal(PlanetMassClass.IceGiant, HyperEarthClassifier.ClassifyPhysical(16000.0, 1.0).MassClass);
        Assert.False(HyperEarthClassifier.ClassifyPhysical(16000.0, 1.0).HasSolidSurface);
        Assert.Equal(PlanetMassClass.GasGiant, HyperEarthClassifier.ClassifyPhysical(50000.0, 1.0).MassClass);
        Assert.False(HyperEarthClassifier.ClassifyPhysical(50000.0, 1.0).HasSolidSurface);
        Assert.Equal(PlanetMassClass.GasGiant, HyperEarthClassifier.ClassifyPhysical(9000.0, 1.0, PlanetType.GasGiant).MassClass);
        Assert.InRange(HyperEarthClassifier.ClassifyPhysical(7008.0, 1.8).GravityStress01, 0.0, 1.0);
        Assert.Equal(0.4, HyperEarthClassifier.ClassifyPhysical(7008.0, 1.8).GravityStress01, 3);
        Assert.Equal(0.0, HyperEarthClassifier.ClassifyPhysical(3389.0, 1.0).GravityStress01, 3);
    }

    [Fact]
    public void Classifier_FallbacksAndInvalidArguments_AreSafe()
    {
        PlanetMassProfile nanProfile = HyperEarthClassifier.ClassifyPhysical(double.NaN, double.NaN, PlanetType.Jungle);
        Assert.True(double.IsFinite(nanProfile.RadiusKm) && double.IsFinite(nanProfile.GravityG) && nanProfile.RadiusKm > 0.0);
        PlanetMassProfile fallback = HyperEarthClassifier.Classify(PlanetType.Jungle, double.NaN);
        Assert.True(fallback.RadiusKm > 0.0 && fallback.GravityG > 0.0);
        PlanetMassProfile negative = HyperEarthClassifier.ClassifyPhysical(-100.0, -5.0, PlanetType.Rocky);
        Assert.True(negative.RadiusKm > 0.0 && negative.GravityG > 0.0);
        Assert.Throws<ArgumentOutOfRangeException>(() => HyperEarthClassifier.Classify((PlanetType)999, 1.5));
        Assert.Throws<ArgumentOutOfRangeException>(() => HyperEarthClassifier.ClassifyPhysical(7008.0, 1.8, (PlanetType)999));
        Assert.Equal(PlanetMassClass.SuperEarth, HyperEarthClassifier.Classify(PlanetType.Jungle, 1.0).MassClass);
        Assert.False(HyperEarthClassifier.Classify(PlanetType.Jungle, 1.0).IsHyperEarth);
    }

    [Fact]
    public void Rules_ScaleWithGravity_AndDefineRiskAndBudgets()
    {
        HyperEarthRules moderate = HyperEarthClassifier.RulesFor(BiosphereTestKit.HyperProfile(1.6));
        HyperEarthRules high = HyperEarthClassifier.RulesFor(BiosphereTestKit.HyperProfile(1.9));
        HyperEarthRules extreme = HyperEarthClassifier.RulesFor(BiosphereTestKit.HyperProfile(2.6));
        HyperEarthRules none = HyperEarthClassifier.RulesFor(HyperEarthClassifier.Classify(PlanetType.Jungle, 1.0));

        Assert.True(moderate.Applies && high.Applies && extreme.Applies);
        Assert.False(none.Applies);
        Assert.Equal(HyperEarthRiskLevel.None, none.RiskLevel);
        Assert.Equal(HyperEarthRiskLevel.Moderate, moderate.RiskLevel);
        Assert.Equal(HyperEarthRiskLevel.High, high.RiskLevel);
        Assert.Equal(HyperEarthRiskLevel.Extreme, extreme.RiskLevel);
        Assert.True(moderate.HyperTreeHeightMultiplier < high.HyperTreeHeightMultiplier && high.HyperTreeHeightMultiplier < extreme.HyperTreeHeightMultiplier);
        Assert.True(moderate.FaunaSizeMultiplier < high.FaunaSizeMultiplier && high.FaunaSizeMultiplier < extreme.FaunaSizeMultiplier);
        Assert.True(moderate.MaxTiers < extreme.MaxTiers);
        Assert.True(high.MaxTiers >= 5 && extreme.MaxTiers >= 6);
        Assert.True(high.MaxCavitiesPerTree >= 3 && extreme.MaxCavitiesPerTree >= 4);
        Assert.True(high.FallRiskMultiplier > moderate.FallRiskMultiplier);
        Assert.True(high.StaminaDrainMultiplier > 1.0);
        Assert.InRange(high.SettlementPressure01, 0.0, 1.0);
        Assert.False(string.IsNullOrWhiteSpace(high.Summary));
        Assert.Equal(1.0, none.HyperTreeHeightMultiplier, 6);
        Assert.Equal(0, none.MaxTiers);
        Assert.Throws<ArgumentNullException>(() => HyperEarthClassifier.RulesFor(null!));
    }

    [Fact]
    public void HyperTrees_OnNonHyperEarth_AreEmpty()
    {
        foreach (PlanetType type in new[] { PlanetType.Rocky, PlanetType.Desert, PlanetType.Ice, PlanetType.GasGiant, PlanetType.Oceanic })
        {
            PlanetMassProfile profile = HyperEarthClassifier.Classify(type, 1.0);
            HyperTreeGrove grove = HyperTreeGenerator.Generate(1, 2, profile);
            Assert.Empty(grove.Trees);
            Assert.False(grove.IsHyperEarth);
            Assert.False(grove.Rules.Applies);
            Assert.Equal(0, grove.TotalTiers);
            Assert.Equal(0.0, grove.MaxHeightMeters);
            Assert.Empty(grove.UniqueResources);
        }

        Assert.Throws<ArgumentNullException>(() => HyperTreeGenerator.Generate(1, 2, null!));
    }

    [Fact]
    public void HyperTrees_OnHyperEarth_HaveTiersPlatformsCavitiesResourcesAndSymbiosis()
    {
        PlanetMassProfile profile = BiosphereTestKit.HyperProfile(1.9);
        for (ulong seed = 1; seed <= 5; seed++)
        {
            HyperTreeGrove grove = HyperTreeGenerator.Generate(900 + seed, seed, profile);
            Assert.True(grove.IsHyperEarth);
            Assert.InRange(grove.Trees.Count, 3, 6);
            Assert.Equal(FloraQualityTier.High, grove.Budget.Tier);
            Assert.True(grove.MaxHeightMeters > 80.0, $"Высота: {grove.MaxHeightMeters}");
            Assert.True(grove.TotalTiers >= grove.Trees.Count * 3);
            Assert.True(grove.TotalCavities >= grove.Trees.Count);
            Assert.True(grove.UniqueResources.Count >= 2);
            foreach (string resource in grove.UniqueResources)
            {
                Assert.False(string.IsNullOrWhiteSpace(resource));
            }

            var ids = new HashSet<string>(StringComparer.Ordinal);
            var speciesSeen = new HashSet<string>(StringComparer.Ordinal);
            foreach (HyperTreeInstance tree in grove.Trees)
            {
                Assert.True(ids.Add(tree.Id));
                speciesSeen.Add(tree.SpeciesId);
                Assert.NotNull(HyperTreeCatalog.Find(tree.SpeciesId));
                Assert.False(string.IsNullOrWhiteSpace(tree.Name));
                Assert.InRange(tree.X, -HyperTreeGenerator.PlacementHalfExtentMeters, HyperTreeGenerator.PlacementHalfExtentMeters);
                Assert.InRange(tree.Z, -HyperTreeGenerator.PlacementHalfExtentMeters, HyperTreeGenerator.PlacementHalfExtentMeters);
                Assert.True(tree.HeightMeters > 80.0);
                Assert.True(tree.TrunkDiameterMeters > 3.0);
                Assert.True(tree.CrownRadiusMeters > 10.0);
                Assert.True(tree.CollisionRadiusMeters > tree.TrunkDiameterMeters * 0.5);
                Assert.True(tree.RootSpreadMeters > tree.CollisionRadiusMeters);
                Assert.True(tree.ShadowRadiusMeters >= tree.CrownRadiusMeters);
                Assert.True(tree.TierCount >= 3);
                Assert.True(tree.PlatformCount >= 2);

                bool sawPlatform = false;
                for (int t = 0; t < tree.Tiers.Count; t++)
                {
                    HyperTreeTier tier = tree.Tiers[t];
                    Assert.Equal(t, tier.Index);
                    Assert.True(tier.TopHeightMeters >= tier.BaseHeightMeters);
                    Assert.True(tier.TopHeightMeters <= tree.HeightMeters + 0.05);
                    Assert.True(tier.PlatformRadiusMeters > 0.0);
                    Assert.InRange(tier.CanopyCover01, 0.0, 1.0);
                    Assert.False(string.IsNullOrWhiteSpace(tier.MicroBiome));
                    Assert.False(string.IsNullOrWhiteSpace(tier.ResourceId));
                    if (tier.Kind == HyperTreeTierKind.Platform)
                    {
                        sawPlatform = true;
                        Assert.True(tier.IsWalkablePlatform);
                    }
                }

                Assert.True(sawPlatform);
                Assert.True(tree.CavityCount >= 1 && tree.CavityCount <= grove.Rules.MaxCavitiesPerTree);
                bool sawShelter = false;
                foreach (HyperTreeCavity cavity in tree.Cavities)
                {
                    Assert.False(string.IsNullOrWhiteSpace(cavity.Id));
                    Assert.InRange(cavity.HeightMeters, 0.0, tree.HeightMeters);
                    Assert.True(cavity.RadiusMeters > 0.0 && cavity.DepthMeters > 0.0);
                    Assert.InRange(cavity.Hazard01, 0.0, 1.0);
                    Assert.False(string.IsNullOrWhiteSpace(cavity.Description));
                    sawShelter |= cavity.IsShelter;
                }

                Assert.True(sawShelter);
                Assert.NotEmpty(tree.Symbiosis.PartnerFaunaIds);
                Assert.NotEmpty(tree.Symbiosis.EpiphyteSpeciesIds);
                Assert.False(string.IsNullOrWhiteSpace(tree.Symbiosis.FungalPartnerId));
                Assert.InRange(tree.Symbiosis.PollinationService01, 0.0, 1.0);
                Assert.InRange(tree.Symbiosis.SeedDispersal01, 0.0, 1.0);
                Assert.InRange(tree.Symbiosis.SoilEnrichment01, 0.0, 1.0);
                Assert.InRange(tree.Symbiosis.ShelterForFauna01, 0.0, 1.0);
                Assert.NotEmpty(tree.UniqueResources);
                Assert.InRange(tree.BiomeImpact01, 0.0, 1.0);
                Assert.False(string.IsNullOrWhiteSpace(tree.SoundId));
                Assert.False(string.IsNullOrWhiteSpace(tree.ScentId));
                Assert.True(tree.CanSupportSettlement);
                Assert.True(tree.SettlementInfluenceRadiusMeters > 0.0);
            }

            Assert.True(speciesSeen.Count >= 2);
        }
    }

    [Fact]
    public void HyperTrees_Deterministic_RespectLimitsAndVaryByBiome()
    {
        PlanetMassProfile profile = BiosphereTestKit.HyperProfile(1.9);
        HyperTreeGrove first = HyperTreeGenerator.Generate(1234, 5678, profile);
        HyperTreeGrove second = HyperTreeGenerator.Generate(1234, 5678, profile);
        Assert.Equal(first.Trees.Count, second.Trees.Count);
        for (int i = 0; i < first.Trees.Count; i++)
        {
            HyperTreeInstance a = first.Trees[i];
            HyperTreeInstance b = second.Trees[i];
            Assert.Equal(a.Id, b.Id);
            Assert.Equal(a.SpeciesId, b.SpeciesId);
            Assert.Equal(a.Name, b.Name);
            Assert.Equal(a.X, b.X);
            Assert.Equal(a.Z, b.Z);
            Assert.Equal(a.HeightMeters, b.HeightMeters);
            Assert.Equal(a.TierCount, b.TierCount);
            Assert.Equal(a.CavityCount, b.CavityCount);
            Assert.Equal(a.Seed, b.Seed);
        }

        HyperTreeGrove other = HyperTreeGenerator.Generate(1234, 5679, profile);
        Assert.NotEqual(first.Trees[0].Seed, other.Trees[0].Seed);

        HyperTreeGrove single = HyperTreeGenerator.Generate(1234, 5678, profile, maxTrees: 1);
        Assert.Single(single.Trees);
        HyperTreeGrove clamped = HyperTreeGenerator.Generate(1234, 5678, profile, maxTrees: 999);
        Assert.InRange(clamped.Trees.Count, 1, 12);

        PlanetMassProfile desert = BiosphereTestKit.HyperProfile(1.7, PlanetType.Desert);
        HyperTreeGrove desertGrove = HyperTreeGenerator.Generate(1234, 5678, desert);
        Assert.NotEmpty(desertGrove.Trees);
        foreach (HyperTreeInstance tree in desertGrove.Trees)
        {
            Assert.Contains(tree.SpeciesId, new[] { "resin_bastion", "colossus_crown", "tiered_titan", "frost_spire", "spore_umbrella" });
            Assert.Contains(PlanetType.Desert, HyperTreeCatalog.Get(tree.SpeciesId).PreferredBiomes);
        }
    }

    [Fact]
    public void HyperTreeCatalog_HasCompleteSpeciesAndSafeLookups()
    {
        Assert.Equal(5, HyperTreeCatalog.Count);
        Assert.Equal(HyperTreeCatalog.All.Count, HyperTreeCatalog.Count);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (HyperTreeSpeciesDefinition species in HyperTreeCatalog.All)
        {
            Assert.True(ids.Add(species.Id));
            Assert.False(string.IsNullOrWhiteSpace(species.NameRu));
            Assert.False(string.IsNullOrWhiteSpace(species.Description));
            Assert.True(species.Weight > 0);
            Assert.NotEmpty(species.PreferredBiomes);
            Assert.True(species.HeightMinMeters < species.HeightMaxMeters);
            Assert.True(species.TrunkDiameterMinMeters < species.TrunkDiameterMaxMeters);
            Assert.True(species.CrownRadiusMinMeters < species.CrownRadiusMaxMeters);
            Assert.True(species.MinTiers >= 3 && species.MinTiers <= species.MaxTiers);
            Assert.InRange(species.PlatformRadiusFactor, 0.1, 1.0);
            Assert.NotEmpty(species.UniqueResources);
            Assert.NotEmpty(species.SymbiontFaunaIds);
            Assert.NotEmpty(species.EpiphyteSpeciesIds);
            Assert.False(string.IsNullOrWhiteSpace(species.SoundId));
            Assert.False(string.IsNullOrWhiteSpace(species.ScentId));
            Assert.Same(species, HyperTreeCatalog.Get(species.Id));
            Assert.Same(species, HyperTreeCatalog.Find(species.Id));
        }

        Assert.NotEmpty(HyperTreeCatalog.ForBiome(PlanetType.Jungle));
        Assert.NotEmpty(HyperTreeCatalog.ForBiome(PlanetType.Ice));
        Assert.NotEmpty(HyperTreeCatalog.ForBiome(PlanetType.Toxic));
        Assert.NotEmpty(HyperTreeCatalog.ForBiome((PlanetType)999));
        Assert.Null(HyperTreeCatalog.Find("missing"));
        Assert.Throws<KeyNotFoundException>(() => HyperTreeCatalog.Get("missing"));
        Assert.Throws<ArgumentNullException>(() => HyperTreeCatalog.Find(null!));
    }

    [Fact]
    public void GiantFauna_OnNonHyperEarth_IsEmpty()
    {
        foreach (PlanetType type in new[] { PlanetType.Rocky, PlanetType.Desert, PlanetType.GasGiant, PlanetType.Oceanic })
        {
            PlanetMassProfile profile = HyperEarthClassifier.Classify(type, 1.0);
            GiantFaunaPopulation population = GiantFaunaGenerator.Generate(1, 2, profile);
            Assert.Empty(population.Herds);
            Assert.False(population.IsHyperEarth);
            Assert.False(population.HasHerbivores);
            Assert.False(population.HasPredators);
            Assert.Equal(0, population.TotalIndividuals);
            Assert.Equal(0.0, population.TotalBiomassKg);
        }

        Assert.Throws<ArgumentNullException>(() => GiantFaunaGenerator.Generate(1, 2, null!));
    }

    [Fact]
    public void GiantFauna_OnHyperEarth_HasHerbivoresPredatorsAndValidData()
    {
        PlanetMassProfile profile = BiosphereTestKit.HyperProfile(1.9);
        for (ulong seed = 1; seed <= 7; seed++)
        {
            GiantFaunaPopulation population = GiantFaunaGenerator.Generate(2000 + seed, seed, profile);
            Assert.True(population.IsHyperEarth);
            Assert.InRange(population.Herds.Count, 2, 4);
            Assert.True(population.HasHerbivores);
            Assert.True(population.HasPredators);
            Assert.True(population.TotalIndividuals >= population.Herds.Count);
            Assert.True(population.TotalBiomassKg > 0.0);
            Assert.NotEmpty(population.HuntItems);
            Assert.InRange(population.SettlementThreat01, 0.0, 1.0);
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (GiantFaunaInstance herd in population.Herds)
            {
                Assert.True(ids.Add(herd.Id));
                Assert.False(string.IsNullOrWhiteSpace(herd.Name));
                Assert.NotNull(GiantFaunaCatalog.Find(herd.SpeciesId));
                Assert.InRange(herd.IndividualCount, 1, 500);
                Assert.InRange(herd.LengthMeters, 1.0, 140.0);
                Assert.InRange(herd.HeightMeters, 0.5, 70.0);
                Assert.InRange(herd.MassKg, 1.0, 500_000.0);
                Assert.InRange(herd.Aggression01, 0.0, 1.0);
                Assert.InRange(herd.Danger01, 0.0, 1.0);
                Assert.InRange(herd.TerritoryRadiusMeters, 20.0, 2000.0);
                Assert.InRange(herd.TerritoryCenterX, -GiantFaunaGenerator.PlacementHalfExtentMeters, GiantFaunaGenerator.PlacementHalfExtentMeters);
                Assert.InRange(herd.TerritoryCenterZ, -GiantFaunaGenerator.PlacementHalfExtentMeters, GiantFaunaGenerator.PlacementHalfExtentMeters);
                Assert.InRange(herd.Impact.GrazingPressure01, 0.0, 1.0);
                Assert.InRange(herd.Impact.Trampling01, 0.0, 1.0);
                Assert.InRange(herd.Impact.Predation01, 0.0, 1.0);
                Assert.InRange(herd.Impact.SeedDispersal01, 0.0, 1.0);
                Assert.InRange(herd.Impact.SettlementThreat01, 0.0, 1.0);
                Assert.InRange(herd.Impact.BiomeModification01, 0.0, 1.0);
                Assert.InRange(herd.Impact.AttractsHunters01, 0.0, 1.0);
                Assert.False(string.IsNullOrWhiteSpace(herd.Impact.Summary));
                Assert.True(herd.HuntYield >= 1 && herd.HuntYield <= 1000);
                Assert.False(string.IsNullOrWhiteSpace(herd.HuntItemId));
                Assert.False(string.IsNullOrWhiteSpace(herd.SoundId));
                Assert.True(herd.Seed != 0 || herd.IndividualCount > 0);
                if (herd.Role == GiantFaunaRole.Predator)
                {
                    Assert.NotEmpty(herd.PreyIds);
                    Assert.True(herd.Impact.Predation01 > 0.0);
                }

                if (herd.Role == GiantFaunaRole.Herbivore)
                {
                    Assert.True(herd.Impact.GrazingPressure01 > 0.0);
                    Assert.True(herd.Impact.SeedDispersal01 > 0.0);
                    Assert.Empty(herd.PreyIds);
                }
            }
        }
    }

    [Fact]
    public void GiantFauna_HerdBehaviorAndMigration_AreRepresented()
    {
        PlanetMassProfile profile = BiosphereTestKit.HyperProfile(2.0);
        var behaviors = new HashSet<HerdBehavior>();
        bool sawMigratory = false;
        bool sawSedentary = false;
        for (ulong seed = 1; seed <= 20; seed++)
        {
            GiantFaunaPopulation population = GiantFaunaGenerator.Generate(3000 + seed, seed, profile);
            foreach (GiantFaunaInstance herd in population.Herds)
            {
                behaviors.Add(herd.HerdBehavior);
                if (herd.IsMigratory)
                {
                    sawMigratory = true;
                    Assert.True(herd.MigrationPeriodDays > 0);
                    Assert.True(herd.MigrationPath.Count >= 2);
                    int previousDay = -1;
                    foreach (GiantFaunaWaypoint waypoint in herd.MigrationPath)
                    {
                        Assert.True(waypoint.AtDay > previousDay);
                        Assert.True(double.IsFinite(waypoint.X) && double.IsFinite(waypoint.Z));
                        previousDay = waypoint.AtDay;
                    }
                }

                if (herd.MigrationPattern == MigrationPattern.Sedentary)
                {
                    sawSedentary = true;
                    Assert.False(herd.IsMigratory);
                    Assert.Empty(herd.MigrationPath);
                    Assert.Equal(0, herd.MigrationPeriodDays);
                }
            }
        }

        Assert.True(sawMigratory);
        Assert.True(sawSedentary);
        Assert.True(behaviors.Count >= 3, $"Поведений: {behaviors.Count}");
    }

    [Fact]
    public void GiantFauna_ImpactsSettlementsAndBiomes_AndScalesWithGravity()
    {
        PlanetMassProfile lower = BiosphereTestKit.HyperProfile(1.6);
        PlanetMassProfile higher = BiosphereTestKit.HyperProfile(2.4);
        GiantFaunaPopulation population = GiantFaunaGenerator.Generate(444, 555, higher);
        Assert.True(population.Rules.FaunaSizeMultiplier > HyperEarthClassifier.RulesFor(lower).FaunaSizeMultiplier);
        Assert.True(population.SettlementThreat01 >= 0.3);
        bool anySettlementThreat = false;
        double totalModification = 0.0;
        foreach (GiantFaunaInstance herd in population.Herds)
        {
            anySettlementThreat |= herd.Impact.AffectsSettlements;
            totalModification += herd.Impact.BiomeModification01;
            Assert.True(herd.Impact.BiomeModification01 > 0.0);
            if (herd.Role == GiantFaunaRole.Predator)
            {
                Assert.True(herd.Danger01 > 0.3);
            }
        }

        Assert.True(anySettlementThreat);
        Assert.True(totalModification > 0.0);
        Assert.True(population.TotalBiomassKg > 1000.0);
        Assert.Equal(population.HuntItems.Count, new HashSet<string>(population.HuntItems).Count);
        Assert.Equal(population.TotalIndividuals, SumIndividuals(population));
        Assert.Equal(population.Herds.Count, population.HerbivoreHerds + population.PredatorHerds + population.ScavengerHerds);

        GiantFaunaPopulation smaller = GiantFaunaGenerator.Generate(444, 555, lower);
        Assert.True(population.Rules.FaunaSizeMultiplier > smaller.Rules.FaunaSizeMultiplier);
    }

    [Fact]
    public void GiantFauna_Deterministic_LimitsAndBiomeFiltering()
    {
        PlanetMassProfile profile = BiosphereTestKit.HyperProfile(1.9);
        GiantFaunaPopulation first = GiantFaunaGenerator.Generate(777, 888, profile);
        GiantFaunaPopulation second = GiantFaunaGenerator.Generate(777, 888, profile);
        Assert.Equal(first.Herds.Count, second.Herds.Count);
        for (int i = 0; i < first.Herds.Count; i++)
        {
            GiantFaunaInstance a = first.Herds[i];
            GiantFaunaInstance b = second.Herds[i];
            Assert.Equal(a.Id, b.Id);
            Assert.Equal(a.SpeciesId, b.SpeciesId);
            Assert.Equal(a.Name, b.Name);
            Assert.Equal(a.IndividualCount, b.IndividualCount);
            Assert.Equal(a.LengthMeters, b.LengthMeters);
            Assert.Equal(a.Seed, b.Seed);
        }

        GiantFaunaPopulation one = GiantFaunaGenerator.Generate(777, 888, profile, maxHerds: 1);
        Assert.Single(one.Herds);
        Assert.Equal(GiantFaunaRole.Herbivore, one.Herds[0].Role);
        GiantFaunaPopulation two = GiantFaunaGenerator.Generate(777, 888, profile, maxHerds: 2);
        Assert.Equal(2, two.Herds.Count);
        Assert.True(two.HasHerbivores && two.HasPredators);
        GiantFaunaPopulation clamped = GiantFaunaGenerator.Generate(777, 888, profile, maxHerds: 50);
        Assert.InRange(clamped.Herds.Count, 1, 8);

        PlanetMassProfile cold = BiosphereTestKit.HyperProfile(1.7, PlanetType.Ice);
        GiantFaunaPopulation coldPopulation = GiantFaunaGenerator.Generate(777, 888, cold);
        Assert.NotEmpty(coldPopulation.Herds);
        foreach (GiantFaunaInstance herd in coldPopulation.Herds)
        {
            Assert.Contains(PlanetType.Ice, GiantFaunaCatalog.Get(herd.SpeciesId).PreferredBiomes);
        }
    }

    [Fact]
    public void GiantFaunaCatalog_CoversAllRolesWithValidData()
    {
        Assert.True(GiantFaunaCatalog.Count >= 8);
        Assert.Equal(GiantFaunaCatalog.All.Count, GiantFaunaCatalog.Count);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var roles = new HashSet<GiantFaunaRole>();
        bool hasHerd = false;
        bool hasMigration = false;
        foreach (GiantFaunaDefinition definition in GiantFaunaCatalog.All)
        {
            Assert.True(ids.Add(definition.Id));
            roles.Add(definition.Role);
            hasHerd |= definition.HerdMax >= 4;
            hasMigration |= definition.MigrationPattern != MigrationPattern.Sedentary;
            Assert.False(string.IsNullOrWhiteSpace(definition.NameRu));
            Assert.False(string.IsNullOrWhiteSpace(definition.DietRu));
            Assert.False(string.IsNullOrWhiteSpace(definition.Description));
            Assert.True(definition.Weight > 0);
            Assert.NotEmpty(definition.PreferredBiomes);
            Assert.True(definition.LengthMinMeters > 0.0 && definition.LengthMinMeters < definition.LengthMaxMeters);
            Assert.True(definition.HeightMinMeters > 0.0 && definition.HeightMinMeters < definition.HeightMaxMeters);
            Assert.True(definition.MassKgMin > 0.0 && definition.MassKgMin < definition.MassKgMax);
            Assert.InRange(definition.BaseAggression01, 0.0, 1.0);
            Assert.InRange(definition.BaseDanger01, 0.0, 1.0);
            Assert.True(definition.HerdMin >= 1 && definition.HerdMin <= definition.HerdMax);
            Assert.True(definition.TerritoryRadiusMeters > 0.0);
            Assert.InRange(definition.GrazingPressure01, 0.0, 1.0);
            Assert.InRange(definition.Trampling01, 0.0, 1.0);
            Assert.InRange(definition.Predation01, 0.0, 1.0);
            Assert.InRange(definition.SeedDispersal01, 0.0, 1.0);
            Assert.InRange(definition.SettlementThreat01, 0.0, 1.0);
            Assert.False(string.IsNullOrWhiteSpace(definition.HuntItemId));
            Assert.True(definition.HuntYieldMin >= 1 && definition.HuntYieldMin <= definition.HuntYieldMax);
            Assert.False(string.IsNullOrWhiteSpace(definition.SoundId));
            if (definition.Role == GiantFaunaRole.Predator)
            {
                Assert.NotEmpty(definition.PreyIds);
            }

            Assert.Same(definition, GiantFaunaCatalog.Get(definition.Id));
            Assert.Same(definition, GiantFaunaCatalog.Find(definition.Id));
        }

        Assert.Contains(GiantFaunaRole.Herbivore, roles);
        Assert.Contains(GiantFaunaRole.Predator, roles);
        Assert.Contains(GiantFaunaRole.Scavenger, roles);
        Assert.True(hasHerd);
        Assert.True(hasMigration);
        Assert.NotEmpty(GiantFaunaCatalog.ForRoleAndBiome(GiantFaunaRole.Predator, PlanetType.Jungle));
        Assert.NotEmpty(GiantFaunaCatalog.ForBiome(PlanetType.Ice));
        Assert.NotEmpty(GiantFaunaCatalog.ForBiome((PlanetType)999));
        Assert.Null(GiantFaunaCatalog.Find("missing"));
        Assert.Throws<KeyNotFoundException>(() => GiantFaunaCatalog.Get("missing"));
        Assert.Throws<ArgumentNullException>(() => GiantFaunaCatalog.Find(null!));
    }

    [Fact]
    public void HyperEarthBudgets_LowSpecLessThanHigh_AndInvalidTierThrows()
    {
        HyperEarthBudget low = HyperEarthBudgetCatalog.Get(FloraQualityTier.LowSpec);
        HyperEarthBudget medium = HyperEarthBudgetCatalog.Get(FloraQualityTier.Medium);
        HyperEarthBudget high = HyperEarthBudgetCatalog.Get(FloraQualityTier.High);
        Assert.Equal(3, HyperEarthBudgetCatalog.All.Count);
        Assert.True(low.MaxTreesRendered < medium.MaxTreesRendered && medium.MaxTreesRendered < high.MaxTreesRendered);
        Assert.True(low.MaxTiersRendered < high.MaxTiersRendered);
        Assert.True(low.MaxHerdsRendered < high.MaxHerdsRendered);
        Assert.True(low.MaxFaunaIndividualsRendered < high.MaxFaunaIndividualsRendered);
        Assert.True(low.BudgetCostPerFrame < high.BudgetCostPerFrame);
        Assert.False(low.RenderCavities);
        Assert.True(high.RenderCavities);
        Assert.False(low.ShadowsEnabled);
        Assert.True(high.ShadowsEnabled);
        Assert.Same(low, HyperEarthBudgetCatalog.GetForDevice(true));
        Assert.Same(high, HyperEarthBudgetCatalog.GetForDevice(false));
        Assert.Throws<ArgumentOutOfRangeException>(() => HyperEarthBudgetCatalog.Get((FloraQualityTier)999));
    }

    private static int SumIndividuals(GiantFaunaPopulation population)
    {
        int sum = 0;
        foreach (GiantFaunaInstance herd in population.Herds)
        {
            sum += herd.IndividualCount;
        }

        return sum;
    }
}
