using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Data;
using DarkSpace.Core.Gifting;
using DarkSpace.Core.Inventory;
using DarkSpace.Core.PlanetsExtra;

namespace DarkSpace.Tests.Unit;

/// <summary>Общие хелперы тестов модуля подарков и ответных даров.</summary>
internal static class GiftingTestKit
{
    public const ulong WorldSeed = 0x6A17UL;
    public const long StartSecond = 1_000L;

    public static GiftRecipient Tribal(
        ulong id = 1001UL,
        PlanetType biome = PlanetType.Oceanic,
        GiftAtmosphere atmosphere = GiftAtmosphere.Breathable,
        int reputation = 0,
        int mood = 0,
        int generosity = 500)
    {
        return new GiftRecipient
        {
            RecipientId = id,
            Name = "Стойбище Тест",
            Kind = SettlementKind.Tribal,
            TechLevel = SettlementTechLevel.Stone,
            Culture = SettlementCulture.Clan,
            Economy = EconomyType.Agricultural,
            Biome = biome,
            Atmosphere = atmosphere,
            Religion = GiftReligion.Ancestors,
            Disposition = SettlementDisposition.Friendly,
            ReactionKind = SettlementReactionKind.Primitives,
            SocialNetworkName = "Глас-нет",
            ReputationPermille = reputation,
            MoodPermille = mood,
            GenerosityPermille = generosity,
        };
    }

    public static GiftRecipient Modern(
        ulong id = 2001UL,
        PlanetType biome = PlanetType.Rocky,
        GiftAtmosphere atmosphere = GiftAtmosphere.Thin,
        int reputation = 0,
        int mood = 0,
        int generosity = 500)
    {
        return new GiftRecipient
        {
            RecipientId = id,
            Name = "Город Тест",
            Kind = SettlementKind.ModernCity,
            TechLevel = SettlementTechLevel.Industrial,
            Culture = SettlementCulture.Guild,
            Economy = EconomyType.Industrial,
            Biome = biome,
            Atmosphere = atmosphere,
            Religion = GiftReligion.Machine,
            Disposition = SettlementDisposition.Curious,
            ReactionKind = SettlementReactionKind.Traders,
            SocialNetworkName = "Купол-нет",
            ReputationPermille = reputation,
            MoodPermille = mood,
            GenerosityPermille = generosity,
        };
    }

    public static GiftRecipient Megacity(
        ulong id = 3001UL,
        PlanetType biome = PlanetType.Rocky,
        GiftAtmosphere atmosphere = GiftAtmosphere.Thin,
        int reputation = 0,
        int mood = 0,
        int generosity = 500)
    {
        return new GiftRecipient
        {
            RecipientId = id,
            Name = "Мегаполис Тест",
            Kind = SettlementKind.SpacerMegacity,
            TechLevel = SettlementTechLevel.Interplanetary,
            Culture = SettlementCulture.Corporate,
            Economy = EconomyType.Industrial,
            Biome = biome,
            Atmosphere = atmosphere,
            Religion = GiftReligion.Machine,
            Disposition = SettlementDisposition.Wary,
            ReactionKind = SettlementReactionKind.Bureaucrats,
            SocialNetworkName = "Сотывеб",
            ReputationPermille = reputation,
            MoodPermille = mood,
            GenerosityPermille = generosity,
        };
    }

    public static GiftRecipient Dome(
        ulong id = 4501UL,
        PlanetType biome = PlanetType.Ice,
        int reputation = 0,
        int mood = 0,
        int generosity = 500)
    {
        return new GiftRecipient
        {
            RecipientId = id,
            Name = "Купол Тест",
            Kind = SettlementKind.DomeHabitat,
            TechLevel = SettlementTechLevel.Information,
            Culture = SettlementCulture.Collective,
            Economy = EconomyType.Technocratic,
            Biome = biome,
            Atmosphere = GiftAtmosphere.Thin,
            Religion = GiftReligion.Sun,
            Disposition = SettlementDisposition.Curious,
            ReactionKind = SettlementReactionKind.Scientists,
            SocialNetworkName = "Соты-веб",
            ReputationPermille = reputation,
            MoodPermille = mood,
            GenerosityPermille = generosity,
        };
    }

    public static GiftRecipient Asteroid(
        ulong id = 5501UL,
        int reputation = 0,
        int mood = 0,
        int generosity = 500)
    {
        return new GiftRecipient
        {
            RecipientId = id,
            Name = "Прииск Тест",
            Kind = SettlementKind.AsteroidColony,
            TechLevel = SettlementTechLevel.Information,
            Culture = SettlementCulture.Nomadic,
            Economy = EconomyType.Pirate,
            Biome = PlanetType.Rocky,
            Atmosphere = GiftAtmosphere.Thin,
            Religion = GiftReligion.Void,
            Disposition = SettlementDisposition.Wary,
            ReactionKind = SettlementReactionKind.Smugglers,
            IsOrbital = true,
            SocialNetworkName = "Поток-чарт",
            ReputationPermille = reputation,
            MoodPermille = mood,
            GenerosityPermille = generosity,
        };
    }

    public static GiftRecipient Floating(
        ulong id = 4001UL,
        int reputation = 0,
        int mood = 0,
        int generosity = 500)
    {
        return new GiftRecipient
        {
            RecipientId = id,
            Name = "Парящий Тест",
            Kind = SettlementKind.FloatingCity,
            TechLevel = SettlementTechLevel.Architect,
            Culture = SettlementCulture.Guild,
            Economy = EconomyType.Technocratic,
            Biome = PlanetType.GasGiant,
            Atmosphere = GiftAtmosphere.Supercritical,
            Religion = GiftReligion.Machine,
            Disposition = SettlementDisposition.Wary,
            ReactionKind = SettlementReactionKind.Traders,
            SocialNetworkName = "Эфир-лайн",
            ReputationPermille = reputation,
            MoodPermille = mood,
            GenerosityPermille = generosity,
        };
    }

    public static GiftRecipient Orbital(
        ulong id = 5001UL,
        int reputation = 0,
        int mood = 0,
        int generosity = 500)
    {
        return new GiftRecipient
        {
            RecipientId = id,
            Name = "Орбиталь Тест",
            Kind = SettlementKind.OrbitalColony,
            TechLevel = SettlementTechLevel.Interplanetary,
            Culture = SettlementCulture.Corporate,
            Economy = EconomyType.Industrial,
            Biome = PlanetType.Rocky,
            Atmosphere = GiftAtmosphere.Vacuum,
            Religion = GiftReligion.Machine,
            Disposition = SettlementDisposition.Wary,
            ReactionKind = SettlementReactionKind.Bureaucrats,
            IsOrbital = true,
            SocialNetworkName = "Виток-веб",
            ReputationPermille = reputation,
            MoodPermille = mood,
            GenerosityPermille = generosity,
        };
    }

    public static GiftRecipient Warlike(
        ulong id = 6001UL,
        PlanetType biome = PlanetType.Oceanic,
        GiftAtmosphere atmosphere = GiftAtmosphere.Breathable)
    {
        return new GiftRecipient
        {
            RecipientId = id,
            Name = "Цитадель Тест",
            Kind = SettlementKind.ModernCity,
            TechLevel = SettlementTechLevel.Industrial,
            Culture = SettlementCulture.Caste,
            Economy = EconomyType.Military,
            Biome = biome,
            Atmosphere = atmosphere,
            Religion = GiftReligion.None,
            Disposition = SettlementDisposition.Hostile,
            ReactionKind = SettlementReactionKind.MilitaryAlarm,
            SocialNetworkName = "Рой-лайн",
            ReputationPermille = 0,
            MoodPermille = 0,
            GenerosityPermille = 500,
        };
    }

    public static GiftRecipient Devout(
        ulong id = 7001UL,
        PlanetType biome = PlanetType.Desert,
        GiftAtmosphere atmosphere = GiftAtmosphere.Thin)
    {
        return new GiftRecipient
        {
            RecipientId = id,
            Name = "Храм Тест",
            Kind = SettlementKind.ModernCity,
            TechLevel = SettlementTechLevel.Industrial,
            Culture = SettlementCulture.Theocracy,
            Economy = EconomyType.Religious,
            Biome = biome,
            Atmosphere = atmosphere,
            Religion = GiftReligion.Architect,
            Disposition = SettlementDisposition.Wary,
            ReactionKind = SettlementReactionKind.Pilgrims,
            SocialNetworkName = "Шёпот-нет",
            ReputationPermille = 0,
            MoodPermille = 0,
            GenerosityPermille = 500,
        };
    }

    public static GiftRecipient Ruined(ulong id = 8001UL)
    {
        return new GiftRecipient
        {
            RecipientId = id,
            Name = "Руины Тест",
            Kind = SettlementKind.RuinedSettlement,
            TechLevel = SettlementTechLevel.Industrial,
            Culture = SettlementCulture.Clan,
            Economy = EconomyType.Technocratic,
            Biome = PlanetType.Rocky,
            Atmosphere = GiftAtmosphere.Thin,
            Religion = GiftReligion.None,
            Disposition = SettlementDisposition.Wary,
            ReactionKind = SettlementReactionKind.Primitives,
            IsRuin = true,
        };
    }

    public static GiftRecipient With(
        GiftRecipient recipient,
        PlanetType? biome = null,
        GiftAtmosphere? atmosphere = null,
        SettlementCulture? culture = null,
        GiftReligion? religion = null,
        EconomyType? economy = null,
        int? reputation = null,
        int? mood = null,
        int? generosity = null)
    {
        return recipient with
        {
            Biome = biome ?? recipient.Biome,
            Atmosphere = atmosphere ?? recipient.Atmosphere,
            Culture = culture ?? recipient.Culture,
            Religion = religion ?? recipient.Religion,
            Economy = economy ?? recipient.Economy,
            ReputationPermille = reputation ?? recipient.ReputationPermille,
            MoodPermille = mood ?? recipient.MoodPermille,
            GenerosityPermille = generosity ?? recipient.GenerosityPermille,
        };
    }

    public static GiftItem Water(int quality = 600, int freshness = 1000, int quantity = 1)
        => GiftItem.FromItemDef(ItemDefs.WaterId, quality, freshness, quantity);

    public static GiftItem Fruit(int quality = 600, int freshness = 1000)
        => GiftItem.FromItemDef(ItemDefs.PlantsId, quality, freshness, 1);

    public static GiftItem Food(int quality = 600, int freshness = 1000)
        => GiftItem.FromItemDef(ItemDefs.PlantFoodId, quality, freshness, 1);

    public static GiftItem Weapon()
        => GiftItem.FromItemDef(0, 600, 1000, 1);

    public static GiftItem Artifact(int quality = 600, int quantity = 1)
        => GiftItem.FromItemDef(20, quality, 1000, quantity);

    public static GiftItem Fiber()
        => GiftItem.FromItemDef(ItemDefs.FiberId, 600, 1000, 1);

    public static GiftItem Jewelry(int quality = 600, ItemRarity rarity = ItemRarity.Common)
        => GiftItem.Custom("Бусы Тест", GiftCategory.Jewelry, 60, quality, 1000, 1, rarity);

    public static GiftItem Books(int quality = 600, int baseValue = 80)
        => GiftItem.Custom("Книга Тест", GiftCategory.BooksKnowledge, baseValue, quality, 1000, 1, ItemRarity.Common);

    public static GiftItem Toys(int quality = 600)
        => GiftItem.Custom("Игрушка Тест", GiftCategory.Toys, 25, quality, 1000, 1, ItemRarity.Common);

    public static GiftItem Strange(int quality = 600, int baseValue = 100)
        => GiftItem.Custom("Странный шар", GiftCategory.StrangeItems, baseValue, quality, 1000, 1, ItemRarity.Common);

    public static GiftItem ArtifactCustom(int baseValue, int quality = 600, ItemRarity rarity = ItemRarity.Common)
        => GiftItem.Custom("Артефакт Тест", GiftCategory.Artifacts, baseValue, quality, 1000, 1, rarity);

    public static GiftOffer Offer(GiftRecipient recipient, GiftItem gift, long second = StartSecond)
        => GiftOffer.Create(recipient, gift, second);

    public static ReciprocalGiftPolicy FastPolicy(
        long delaySeconds = 0,
        long cooldownSeconds = 0,
        long forgetAfterSeconds = 1000,
        int maxPending = 4,
        int maxRecipients = 64,
        int maxHistory = 32,
        int maxCollection = 128,
        int queueCostPrimitive = 16,
        int queueCostDeveloping = 80,
        int queueCostDeveloped = 200,
        int queueCostTranscendent = 400,
        int forgetReputationThreshold = -400)
    {
        return new ReciprocalGiftPolicy
        {
            DelaySeconds = delaySeconds,
            CooldownSeconds = cooldownSeconds,
            ForgetAfterSeconds = forgetAfterSeconds,
            MaxPendingPerRecipient = maxPending,
            MaxRecipients = maxRecipients,
            MaxHistoryPerRecipient = maxHistory,
            MaxCollectionEntries = maxCollection,
            QueueCostPrimitive = queueCostPrimitive,
            QueueCostDeveloping = queueCostDeveloping,
            QueueCostDeveloped = queueCostDeveloped,
            QueueCostTranscendent = queueCostTranscendent,
            ForgetReputationThreshold = forgetReputationThreshold,
        };
    }

    public static string FormatGift(ReciprocalGift gift)
    {
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{gift.Id}|{gift.RecipientId}|{gift.Kind}|{gift.Rarity}|{gift.Name}|{gift.Description}|{gift.Story}|{gift.PropertyText}|{gift.Payload}|{gift.ItemId}|{gift.Quantity}|{gift.QualityPermille}|{gift.ValueCredits}|{gift.ReputationBonus}|{gift.IsCollectible}|{gift.Delivery}|{gift.CreatedAtSecond}|{gift.ReadyAtSecond}");
    }

    public static string FormatEvaluation(GiftEvaluation evaluation)
    {
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{evaluation.Outcome}|{evaluation.Reason}|{evaluation.AppropriatenessPermille}|{evaluation.EffectiveValueCredits}|{evaluation.ReputationDelta}|{evaluation.GratitudeDelta}|{evaluation.ReciprocityBudgetAdded}|{evaluation.Remembered}|{evaluation.ReciprocalQueued}|{evaluation.Reaction.SpeakerRole}|{evaluation.Reaction.Tone}|{evaluation.Reaction.Text}|{evaluation.DiaryEntry}|{evaluation.MediaHeadline}|{evaluation.DecisionHash}|{evaluation.NarrativeSeed}|{evaluation.Summary}");
    }

    public static List<ReciprocalGift> SampleRolls(
        GiftRecipient recipient,
        int count,
        int generosity = 600,
        int giftValue = 120,
        ulong worldSeed = WorldSeed)
    {
        var gifts = new List<ReciprocalGift>(count);
        for (int i = 0; i < count; i++)
        {
            gifts.Add(ReciprocalGiftGenerator.Roll(
                worldSeed,
                recipient,
                generosity,
                giftValue,
                i,
                StartSecond + i));
        }

        return gifts;
    }
}
