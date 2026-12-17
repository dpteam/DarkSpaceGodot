using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Gifting;
using DarkSpace.Core.Inventory;
using DarkSpace.Core.PlanetsExtra;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты каталогов, предметов-подарков, получателей и сидов модуля подарков.</summary>
public sealed class GiftingCatalogTests
{
    [Fact]
    public void Catalog_Validate_HasNoErrors()
    {
        IReadOnlyList<string> errors = GiftCatalog.Validate();
        Assert.Empty(errors);
    }

    [Fact]
    public void Catalog_Categories_CoverAllValuesAndRanges()
    {
        IReadOnlyList<GiftCategoryDefinition> categories = GiftCatalog.Categories;
        Assert.Equal(Enum.GetValues<GiftCategory>().Length, categories.Count);
        Assert.Equal(12, categories.Count);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (GiftCategoryDefinition definition in categories)
        {
            Assert.True(ids.Add(definition.Id), $"Дублирующийся id категории: {definition.Id}.");
            Assert.False(string.IsNullOrWhiteSpace(definition.DisplayName));
            Assert.Same(definition, GiftCatalog.GetCategory(definition.Category));
            Assert.Same(definition, GiftCatalog.FindCategory(definition.Id));
            foreach (GiftTechBand band in Enum.GetValues<GiftTechBand>())
            {
                Assert.InRange(definition.AppealFor(band), 0, 1000);
            }
        }

        Assert.Null(GiftCatalog.FindCategory("nope"));
        Assert.Null(GiftCatalog.FindCategory(null));
        Assert.Equal(GiftCategory.Food, GiftCatalog.GetCategory(GiftCategory.Food).Category);
        Assert.True(GiftCatalog.IsPerishableCategory(GiftCategory.Water));
        Assert.False(GiftCatalog.IsPerishableCategory(GiftCategory.Jewelry));
        Assert.True(GiftCatalog.IsCharityCategory(GiftCategory.Food));
        Assert.False(GiftCatalog.IsCharityCategory(GiftCategory.Weapons));
    }

    [Fact]
    public void Catalog_ReciprocalDefinitions_CoverAllKindsAndWeights()
    {
        IReadOnlyList<ReciprocalGiftDefinition> definitions = GiftCatalog.ReciprocalDefinitions;
        Assert.Equal(Enum.GetValues<ReciprocalGiftKind>().Length, definitions.Count);
        Assert.Equal(12, definitions.Count);
        foreach (ReciprocalGiftKind kind in Enum.GetValues<ReciprocalGiftKind>())
        {
            ReciprocalGiftDefinition definition = GiftCatalog.GetReciprocalDefinition(kind);
            Assert.Equal(kind, definition.Kind);
            Assert.False(string.IsNullOrWhiteSpace(definition.DisplayName));
            Assert.True(definition.BaseValueCredits > 0);
            Assert.Equal(4, definition.BaseWeights.Count);
            foreach (GiftTechBand band in Enum.GetValues<GiftTechBand>())
            {
                Assert.True(definition.WeightFor(band) >= 0);
            }
        }

        // Технологии и чертежи недоступны примитивным, но доступны развитым.
        Assert.Equal(0, GiftCatalog.GetReciprocalDefinition(ReciprocalGiftKind.Technology).WeightFor(GiftTechBand.Primitive));
        Assert.True(GiftCatalog.GetReciprocalDefinition(ReciprocalGiftKind.Technology).WeightFor(GiftTechBand.Developed) > 0);
        Assert.True(GiftCatalog.GetReciprocalDefinition(ReciprocalGiftKind.Necklace).IsCollectibleCandidate);
        Assert.False(GiftCatalog.GetReciprocalDefinition(ReciprocalGiftKind.Fruit).IsCollectibleCandidate);
    }

    [Fact]
    public void Catalog_Reactions_CoverAllStylesAndOutcomes_WithoutPlaceholders()
    {
        foreach (GiftReactionStyle style in Enum.GetValues<GiftReactionStyle>())
        {
            foreach (GiftOutcome outcome in Enum.GetValues<GiftOutcome>())
            {
                for (ulong hash = 0; hash < 4; hash++)
                {
                    GiftReactionLine line = GiftCatalog.BuildReaction(style, outcome, "Стойбище", "Вода", hash);
                    Assert.False(string.IsNullOrWhiteSpace(line.SpeakerRole));
                    Assert.False(string.IsNullOrWhiteSpace(line.Text));
                    Assert.Contains("Стойбище", line.Text, StringComparison.Ordinal);
                    Assert.DoesNotContain("{0}", line.Text, StringComparison.Ordinal);
                    Assert.DoesNotContain("{1}", line.Text, StringComparison.Ordinal);
                    Assert.True(Enum.IsDefined(line.Tone));
                }
            }
        }
    }

    [Fact]
    public void Catalog_DiaryAndMedia_SubstitutePlaceholders()
    {
        foreach (GiftOutcome outcome in Enum.GetValues<GiftOutcome>())
        {
            for (ulong hash = 0; hash < 5; hash++)
            {
                string diary = GiftCatalog.BuildDiaryEntry(outcome, "Стойбище", "Вода", hash);
                Assert.False(string.IsNullOrWhiteSpace(diary));
                Assert.Contains("Стойбище", diary, StringComparison.Ordinal);
                Assert.Contains("Вода", diary, StringComparison.Ordinal);
                Assert.DoesNotContain("{", diary, StringComparison.Ordinal);

                string media = GiftCatalog.BuildMediaHeadline(outcome, "Стойбище", "Вода", "Глас-нет", hash);
                Assert.False(string.IsNullOrWhiteSpace(media));
                Assert.Contains("Стойбище", media, StringComparison.Ordinal);
                Assert.Contains("Вода", media, StringComparison.Ordinal);
                Assert.Contains("Глас-нет", media, StringComparison.Ordinal);
                Assert.DoesNotContain("{", media, StringComparison.Ordinal);

                string fallback = GiftCatalog.BuildMediaHeadline(outcome, "Стойбище", "Вода", "  ", hash);
                Assert.Contains("местные новости", fallback, StringComparison.Ordinal);
            }

            Assert.False(string.IsNullOrWhiteSpace(GiftCatalog.OutcomePhrase(outcome)));
        }
    }

    [Fact]
    public void Catalog_DefaultReligion_MatchesCultureAndEconomy()
    {
        Assert.Equal(
            GiftReligion.Architect,
            GiftCatalog.DefaultReligionFor(
                SettlementCulture.Theocracy, EconomyType.Industrial, SettlementKind.ModernCity, SettlementTechLevel.Industrial));
        Assert.Equal(
            GiftReligion.Architect,
            GiftCatalog.DefaultReligionFor(
                SettlementCulture.Clan, EconomyType.Religious, SettlementKind.ModernCity, SettlementTechLevel.Industrial));
        Assert.Equal(
            GiftReligion.Ancestors,
            GiftCatalog.DefaultReligionFor(
                SettlementCulture.Clan, EconomyType.Agricultural, SettlementKind.Tribal, SettlementTechLevel.Stone));
        Assert.Equal(
            GiftReligion.Ancestors,
            GiftCatalog.DefaultReligionFor(
                SettlementCulture.Guild, EconomyType.Industrial, SettlementKind.ModernCity, SettlementTechLevel.Bronze));
        Assert.Equal(
            GiftReligion.Void,
            GiftCatalog.DefaultReligionFor(
                SettlementCulture.Nomadic, EconomyType.Pirate, SettlementKind.AsteroidColony, SettlementTechLevel.Information));
        Assert.Equal(
            GiftReligion.Sun,
            GiftCatalog.DefaultReligionFor(
                SettlementCulture.Collective, EconomyType.Agricultural, SettlementKind.DomeHabitat, SettlementTechLevel.Information));
        Assert.Equal(
            GiftReligion.Machine,
            GiftCatalog.DefaultReligionFor(
                SettlementCulture.Guild, EconomyType.Technocratic, SettlementKind.ModernCity, SettlementTechLevel.Information));
        Assert.Equal(
            GiftReligion.None,
            GiftCatalog.DefaultReligionFor(
                SettlementCulture.Caste, EconomyType.Agricultural, SettlementKind.ModernCity, SettlementTechLevel.Industrial));
    }

    [Fact]
    public void Catalog_BiomeAndAtmosphere_MappingsAreComplete()
    {
        Assert.Equal(GiftAtmosphere.Breathable, GiftCatalog.AtmosphereFor(PlanetType.Oceanic));
        Assert.Equal(GiftAtmosphere.Breathable, GiftCatalog.AtmosphereFor(PlanetType.Jungle));
        Assert.Equal(GiftAtmosphere.Thin, GiftCatalog.AtmosphereFor(PlanetType.Rocky));
        Assert.Equal(GiftAtmosphere.Thin, GiftCatalog.AtmosphereFor(PlanetType.Desert));
        Assert.Equal(GiftAtmosphere.Thin, GiftCatalog.AtmosphereFor(PlanetType.Ice));
        Assert.Equal(GiftAtmosphere.Toxic, GiftCatalog.AtmosphereFor(PlanetType.Volcanic));
        Assert.Equal(GiftAtmosphere.Toxic, GiftCatalog.AtmosphereFor(PlanetType.Toxic));
        Assert.Equal(GiftAtmosphere.Toxic, GiftCatalog.AtmosphereFor(PlanetType.Radioactive));
        Assert.Equal(GiftAtmosphere.Dense, GiftCatalog.AtmosphereFor(PlanetType.Exotic));
        Assert.Equal(GiftAtmosphere.Supercritical, GiftCatalog.AtmosphereFor(PlanetType.GasGiant));

        foreach (PlanetType biome in Enum.GetValues<PlanetType>())
        {
            Assert.True(Enum.IsDefined(GiftCatalog.AtmosphereFor(biome)));
            Assert.False(string.IsNullOrWhiteSpace(GiftCatalog.BiomeDisplayName(biome)));
        }
    }

    [Fact]
    public void Catalog_GenerosityAndMood_AreDerivedAndBounded()
    {
        Assert.True(GiftCatalog.MoodFor(SettlementDisposition.Friendly) > GiftCatalog.MoodFor(SettlementDisposition.Curious));
        Assert.True(GiftCatalog.MoodFor(SettlementDisposition.Curious) > GiftCatalog.MoodFor(SettlementDisposition.Wary));
        Assert.True(GiftCatalog.MoodFor(SettlementDisposition.Wary) > GiftCatalog.MoodFor(SettlementDisposition.Fearful));
        Assert.True(GiftCatalog.MoodFor(SettlementDisposition.Fearful) > GiftCatalog.MoodFor(SettlementDisposition.Hostile));

        int tribal = GiftCatalog.GenerosityFor(SettlementCulture.Clan, SettlementKind.Tribal, EconomyType.Agricultural);
        int corporate = GiftCatalog.GenerosityFor(SettlementCulture.Corporate, SettlementKind.SpacerMegacity, EconomyType.Military);
        Assert.True(tribal > corporate);

        foreach (SettlementCulture culture in Enum.GetValues<SettlementCulture>())
        {
            foreach (SettlementKind kind in Enum.GetValues<SettlementKind>())
            {
                foreach (EconomyType economy in Enum.GetValues<EconomyType>())
                {
                    Assert.InRange(GiftCatalog.GenerosityFor(culture, kind, economy), 0, 1000);
                }
            }
        }
    }

    [Fact]
    public void Catalog_ItemCategorization_MapsInventoryItems()
    {
        Assert.Equal(GiftCategory.Water, GiftCatalog.CategorizeItem(ItemDefs.WaterId));
        Assert.Equal(GiftCategory.Food, GiftCatalog.CategorizeItem(ItemDefs.PlantFoodId));
        Assert.Equal(GiftCategory.Fruit, GiftCatalog.CategorizeItem(ItemDefs.PlantsId));
        Assert.Equal(GiftCategory.Fabric, GiftCatalog.CategorizeItem(ItemDefs.FiberId));
        Assert.Equal(GiftCategory.Resources, GiftCatalog.CategorizeItem(ItemDefs.WoodId));
        Assert.Equal(GiftCategory.Resources, GiftCatalog.CategorizeItem(ItemDefs.StoneId));
        Assert.Equal(GiftCategory.Resources, GiftCatalog.CategorizeItem(ItemDefs.CrystalsId));
        Assert.Equal(GiftCategory.Tools, GiftCatalog.CategorizeItem(ItemDefs.MultitoolMkIId));
        Assert.Equal(GiftCategory.Tools, GiftCatalog.CategorizeItem(ItemDefs.DosimeterId));
        Assert.Equal(GiftCategory.Weapons, GiftCatalog.CategorizeItem(0));
        Assert.Equal(GiftCategory.Tools, GiftCatalog.CategorizeItem(4));
        Assert.Equal(GiftCategory.Tools, GiftCatalog.CategorizeItem(8));
        Assert.Equal(GiftCategory.Resources, GiftCatalog.CategorizeItem(13));
        Assert.Equal(GiftCategory.Food, GiftCatalog.CategorizeItem(14));
        Assert.Equal(GiftCategory.Food, GiftCatalog.CategorizeItem(15));
        Assert.Equal(GiftCategory.Artifacts, GiftCatalog.CategorizeItem(20));
        Assert.Equal(GiftCategory.BooksKnowledge, GiftCatalog.CategorizeItem(16));

        foreach (ItemDef definition in ItemDefs.All)
        {
            Assert.True(Enum.IsDefined(GiftCatalog.CategorizeItem(definition.Id)));
        }
    }

    [Fact]
    public void Catalog_GiftableItems_RespectRestrictions()
    {
        Assert.True(GiftCatalog.IsGiftableItem(ItemDefs.WaterId));
        Assert.True(GiftCatalog.IsGiftableItem(ItemDefs.MultitoolMkIId));
        Assert.True(GiftCatalog.IsGiftableItem(0));
        Assert.False(GiftCatalog.IsGiftableItem(16));
        Assert.False(GiftCatalog.IsGiftableItem(ItemDefs.GiftBoxId));
        Assert.False(GiftCatalog.IsGiftableItem(-1));
        Assert.False(GiftCatalog.IsGiftableItem(9999));

        Assert.Throws<ArgumentOutOfRangeException>(() => GiftItem.FromItemDef(16));
        Assert.Throws<ArgumentOutOfRangeException>(() => GiftItem.FromItemDef(ItemDefs.GiftBoxId));
        Assert.Throws<ArgumentOutOfRangeException>(() => GiftItem.FromItemDef(9999));
        Assert.False(GiftItem.TryFromItemDef(16, out GiftItem? item));
        Assert.Null(item);
    }

    [Fact]
    public void GiftItem_FromItemDef_CopiesFieldsAndValidates()
    {
        GiftItem item = GiftItem.FromItemDef(ItemDefs.WaterId, 700, 800, 3, "  Фляга  ");
        Assert.Equal(ItemDefs.WaterId, item.ItemId);
        Assert.Equal("Фляга", item.Name);
        Assert.False(string.IsNullOrWhiteSpace(item.Description));
        Assert.Equal(GiftCategory.Water, item.Category);
        Assert.Equal(ItemRarity.Common, item.Rarity);
        Assert.Equal(6, item.BaseValueCredits);
        Assert.Equal(700, item.QualityPermille);
        Assert.Equal(800, item.FreshnessPermille);
        Assert.Equal(3, item.Quantity);
        Assert.True(item.IsPerishable);
        Assert.Equal(0.7, item.Quality01, 6);
        Assert.Equal(0.8, item.Freshness01, 6);
    }

    [Fact]
    public void GiftItem_EffectiveValue_FollowsFormula()
    {
        GiftItem jewelry = GiftItem.Custom("Бусы", GiftCategory.Jewelry, 100, 1000, 1000, 2);
        Assert.Equal(200, jewelry.EffectiveValueCredits);

        GiftItem food = GiftItem.Custom("Похлёбка", GiftCategory.Food, 100, 500, 500, 1);
        // 100 * (0.4 + 0.6*0.5) * (0.35 + 0.65*0.5) = 100 * 0.7 * 0.675 = 47.25 -> 47.
        Assert.Equal(47, food.EffectiveValueCredits);

        GiftItem rotten = GiftItem.Custom("Старьё", GiftCategory.Fruit, 100, 0, 0, 1);
        Assert.Equal(14, rotten.EffectiveValueCredits);

        GiftItem empty = GiftItem.Custom("Пусто", GiftCategory.Food, 100, 500, 500, 0);
        Assert.Equal(0, empty.EffectiveValueCredits);

        GiftItem dry = GiftItem.Custom("Камень", GiftCategory.Resources, 100, 0, 0, 1);
        Assert.Equal(40, dry.EffectiveValueCredits);
    }

    [Fact]
    public void GiftItem_Clamped_AppliesLimits()
    {
        var raw = new GiftItem
        {
            ItemId = 9999,
            Name = new string('Я', 200),
            Description = new string('О', 500),
            Category = (GiftCategory)999,
            Rarity = (ItemRarity)999,
            BaseValueCredits = 99_999_999,
            QualityPermille = 5000,
            FreshnessPermille = -10,
            Quantity = 5000,
        };
        GiftItem clamped = raw.Clamped();
        Assert.Equal(0, clamped.ItemId);
        Assert.Equal(120, clamped.Name.Length);
        Assert.Equal(400, clamped.Description.Length);
        Assert.Equal(GiftCategory.Resources, clamped.Category);
        Assert.Equal(ItemRarity.Common, clamped.Rarity);
        Assert.Equal(GiftItem.MaxBaseValueCredits, clamped.BaseValueCredits);
        Assert.Equal(1000, clamped.QualityPermille);
        Assert.Equal(0, clamped.FreshnessPermille);
        Assert.Equal(GiftItem.MaxQuantity, clamped.Quantity);
        Assert.Equal(clamped, clamped.Clamped());
    }

    [Fact]
    public void Recipient_FromSettlement_CopiesAndDerives()
    {
        SettlementInstance? tribal = null;
        var config = new PlanetsExtraConfig
        {
            SettlementChanceBasisPoints = 10000,
            MaxSettlementsPerBody = 2,
        };
        for (int body = 0; body < 40 && tribal is null; body++)
        {
            IReadOnlyList<SettlementInstance> list = SettlementGenerator.GenerateForBody(
                GiftingTestKit.WorldSeed,
                0,
                3,
                body,
                PlanetType.Oceanic,
                hasLife: true,
                hasAsteroidBelt: false,
                config);
            foreach (SettlementInstance item in list)
            {
                if (item.Kind == SettlementKind.Tribal)
                {
                    tribal = item;
                    break;
                }
            }
        }

        Assert.NotNull(tribal);
        GiftRecipient recipient = GiftRecipient.FromSettlement(tribal!);
        Assert.Equal(tribal!.Id, recipient.RecipientId);
        Assert.Equal(tribal.Name, recipient.Name);
        Assert.Equal(tribal.Kind, recipient.Kind);
        Assert.Equal(tribal.TechLevel, recipient.TechLevel);
        Assert.Equal(tribal.Culture, recipient.Culture);
        Assert.Equal(tribal.Economy, recipient.Economy);
        Assert.Equal(tribal.Biome, recipient.Biome);
        Assert.Equal(tribal.ReactionKind, recipient.ReactionKind);
        Assert.Equal(tribal.Disposition, recipient.Disposition);
        Assert.Equal(tribal.SocialNetworkName, recipient.SocialNetworkName);
        Assert.Equal(
            GiftCatalog.DefaultReligionFor(tribal.Culture, tribal.Economy, tribal.Kind, tribal.TechLevel),
            recipient.Religion);
        Assert.Equal(GiftCatalog.AtmosphereFor(tribal.Biome), recipient.Atmosphere);
        Assert.Equal(GiftCatalog.MoodFor(tribal.Disposition), recipient.MoodPermille);
        Assert.Equal(tribal.ReputationPermille, recipient.ReputationPermille);
        Assert.InRange(recipient.GenerosityPermille, 0, 1000);
        Assert.False(recipient.IsRuin);
        Assert.Equal(GiftTechBand.Primitive, recipient.TechBand);

        GiftRecipient overridden = GiftRecipient.FromSettlement(
            tribal,
            religion: GiftReligion.Void,
            atmosphere: GiftAtmosphere.Vacuum,
            moodPermille: 123,
            generosityPermille: 777,
            reputationPermille: 456);
        Assert.Equal(GiftReligion.Void, overridden.Religion);
        Assert.Equal(GiftAtmosphere.Vacuum, overridden.Atmosphere);
        Assert.Equal(123, overridden.MoodPermille);
        Assert.Equal(777, overridden.GenerosityPermille);
        Assert.Equal(456, overridden.ReputationPermille);

        SettlementInstance? ruin = SettlementGenerator.CreateSurfaceSite(
            PlanetType.Rocky,
            hasLife: false,
            hasAsteroidBelt: false,
            seed: 12345UL,
            slot: 0,
            preferredKind: SettlementKind.RuinedSettlement);
        Assert.NotNull(ruin);
        GiftRecipient ruinRecipient = GiftRecipient.FromSettlement(ruin!);
        Assert.True(ruinRecipient.IsRuin);
        Assert.Throws<ArgumentNullException>(() => GiftRecipient.FromSettlement(null!));
    }

    [Fact]
    public void Recipient_ClampedAndReactionStyle_AreStable()
    {
        Assert.Equal(GiftReactionStyle.Primitive, GiftingTestKit.Tribal().ReactionStyle);
        Assert.Equal(GiftReactionStyle.Warlike, GiftingTestKit.Warlike().ReactionStyle);
        Assert.Equal(GiftReactionStyle.Devout, GiftingTestKit.Devout().ReactionStyle);
        Assert.Equal(GiftReactionStyle.Mercantile, GiftingTestKit.Modern().ReactionStyle);
        Assert.Equal(GiftReactionStyle.Mercantile, GiftingTestKit.Megacity().ReactionStyle);

        GiftRecipient collective = GiftingTestKit.Megacity() with
        {
            Culture = SettlementCulture.Collective,
            Economy = EconomyType.Technocratic,
            ReactionKind = SettlementReactionKind.AwedNatives,
            Name = "Улей",
        };
        Assert.Equal(GiftReactionStyle.Developed, collective.ReactionStyle);

        GiftRecipient nomad = GiftingTestKit.Modern() with
        {
            Kind = SettlementKind.AsteroidColony,
            Culture = SettlementCulture.Nomadic,
            Economy = EconomyType.Pirate,
            TechLevel = SettlementTechLevel.Information,
            ReactionKind = SettlementReactionKind.Smugglers,
        };
        Assert.Equal(GiftReactionStyle.Nomad, nomad.ReactionStyle);

        Assert.Equal(GiftTechBand.Primitive, GiftCatalog.TechBandFor(SettlementTechLevel.Stone));
        Assert.Equal(GiftTechBand.Primitive, GiftCatalog.TechBandFor(SettlementTechLevel.Bronze));
        Assert.Equal(GiftTechBand.Developing, GiftCatalog.TechBandFor(SettlementTechLevel.Industrial));
        Assert.Equal(GiftTechBand.Developing, GiftCatalog.TechBandFor(SettlementTechLevel.Information));
        Assert.Equal(GiftTechBand.Developed, GiftCatalog.TechBandFor(SettlementTechLevel.Interplanetary));
        Assert.Equal(GiftTechBand.Developed, GiftCatalog.TechBandFor(SettlementTechLevel.Stellar));
        Assert.Equal(GiftTechBand.Transcendent, GiftCatalog.TechBandFor(SettlementTechLevel.Architect));

        GiftRecipient raw = new()
        {
            RecipientId = 42UL,
            Name = new string('И', 150),
            SocialNetworkName = new string('С', 150),
            Kind = (SettlementKind)99,
            TechLevel = (SettlementTechLevel)99,
            Culture = (SettlementCulture)99,
            Economy = (EconomyType)99,
            Biome = (PlanetType)99,
            Atmosphere = (GiftAtmosphere)99,
            Religion = (GiftReligion)99,
            Disposition = (SettlementDisposition)99,
            ReactionKind = (SettlementReactionKind)99,
            ReputationPermille = 5000,
            MoodPermille = -5000,
            GenerosityPermille = 5000,
        };
        GiftRecipient clamped = raw.Clamped();
        Assert.Equal(120, clamped.Name.Length);
        Assert.Equal(120, clamped.SocialNetworkName.Length);
        Assert.Equal(SettlementKind.Tribal, clamped.Kind);
        Assert.Equal(SettlementTechLevel.Stone, clamped.TechLevel);
        Assert.Equal(SettlementCulture.Clan, clamped.Culture);
        Assert.Equal(EconomyType.Agricultural, clamped.Economy);
        Assert.Equal(PlanetType.Rocky, clamped.Biome);
        Assert.Equal(GiftAtmosphere.Thin, clamped.Atmosphere);
        Assert.Equal(GiftReligion.None, clamped.Religion);
        Assert.Equal(SettlementDisposition.Wary, clamped.Disposition);
        Assert.Equal(SettlementReactionKind.Primitives, clamped.ReactionKind);
        Assert.Equal(1000, clamped.ReputationPermille);
        Assert.Equal(-1000, clamped.MoodPermille);
        Assert.Equal(1000, clamped.GenerosityPermille);
    }

    [Fact]
    public void GiftingSeeds_AreDeterministicAndSensitive()
    {
        ulong root = GiftingSeeds.Root(GiftingTestKit.WorldSeed);
        Assert.Equal(root, GiftingSeeds.Root(GiftingTestKit.WorldSeed));
        Assert.NotEqual(root, GiftingSeeds.Root(GiftingTestKit.WorldSeed + 1UL));

        ulong a = GiftingSeeds.For(root, GiftingDomain.Offer, 7UL, GiftingSeeds.PurposeOfferEvaluate, 3);
        ulong b = GiftingSeeds.For(root, GiftingDomain.Offer, 7UL, GiftingSeeds.PurposeOfferEvaluate, 3);
        Assert.Equal(a, b);
        Assert.NotEqual(a, GiftingSeeds.For(root, GiftingDomain.Reciprocity, 7UL, GiftingSeeds.PurposeOfferEvaluate, 3));
        Assert.NotEqual(a, GiftingSeeds.For(root, GiftingDomain.Offer, 8UL, GiftingSeeds.PurposeOfferEvaluate, 3));
        Assert.NotEqual(a, GiftingSeeds.For(root, GiftingDomain.Offer, 7UL, GiftingSeeds.PurposeOfferJitter, 3));
        Assert.NotEqual(a, GiftingSeeds.For(root, GiftingDomain.Offer, 7UL, GiftingSeeds.PurposeOfferEvaluate, 4));

        for (int i = 0; i < 128; i++)
        {
            ulong hash = GiftingSeeds.For(root, GiftingDomain.Identity, (ulong)i, GiftingSeeds.PurposeReciprocalIdentity, i);
            Assert.InRange(GiftingSeeds.BasisPoints(hash), 0, 9999);
            Assert.InRange(GiftingSeeds.Permille(hash), 0, 999);
        }
    }
}
