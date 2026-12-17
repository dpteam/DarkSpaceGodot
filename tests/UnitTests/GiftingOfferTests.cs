using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Gifting;
using DarkSpace.Core.PlanetsExtra;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты оценки подарков: категории, уместность, культуры, религии, биомы, отношения и история.</summary>
public sealed class GiftingOfferTests
{
    [Fact]
    public void Offer_DoesNotMutate_GiveMutates_AndNarrativesMatch()
    {
        var service = new GiftService(GiftingTestKit.WorldSeed, policy: GiftingTestKit.FastPolicy(delaySeconds: 100));
        GiftOffer offer = GiftingTestKit.Offer(GiftingTestKit.Tribal(), GiftingTestKit.Water());

        GiftEvaluation preview = service.Offer(offer);
        Assert.Equal(GiftOutcome.Delighted, preview.Outcome);
        Assert.False(preview.ReciprocalQueued);
        Assert.True(preview.Remembered);
        Assert.Equal(0, service.State.Ledger.Count);
        Assert.Equal(0, service.State.Stats.GiftsOffered);
        Assert.False(string.IsNullOrWhiteSpace(preview.Reaction.Text));
        Assert.DoesNotContain("{0}", preview.Reaction.Text, System.StringComparison.Ordinal);
        Assert.False(string.IsNullOrWhiteSpace(preview.DiaryEntry));
        Assert.False(string.IsNullOrWhiteSpace(preview.MediaHeadline));
        Assert.NotEqual(0UL, preview.NarrativeSeed);

        GiftEvaluation given = service.Give(offer);
        Assert.Equal(preview.Outcome, given.Outcome);
        Assert.Equal(preview.Reason, given.Reason);
        Assert.Equal(preview.AppropriatenessPermille, given.AppropriatenessPermille);
        Assert.Equal(preview.DecisionHash, given.DecisionHash);
        Assert.Equal(preview.Reaction, given.Reaction);
        Assert.Equal(preview.DiaryEntry, given.DiaryEntry);
        Assert.Equal(preview.MediaHeadline, given.MediaHeadline);
        Assert.True(given.ReciprocalQueued);
        Assert.Equal(1, service.State.Ledger.Count);
        Assert.Equal(1, service.State.Stats.GiftsOffered);
        Assert.Equal(1, service.State.Stats.GiftsDelighted);
    }

    [Fact]
    public void Tribal_WaterAndFruit_AreDelightedAndQueueReciprocal()
    {
        foreach (GiftItem gift in new[] { GiftingTestKit.Water(), GiftingTestKit.Fruit() })
        {
            var service = new GiftService(GiftingTestKit.WorldSeed, policy: GiftingTestKit.FastPolicy(delaySeconds: 100));
            GiftEvaluation result = service.Give(GiftingTestKit.Offer(GiftingTestKit.Tribal(), gift));
            Assert.Equal(GiftOutcome.Delighted, result.Outcome);
            Assert.Equal(GiftRefusalReason.None, result.Reason);
            Assert.True(result.Remembered);
            Assert.True(result.ReciprocalQueued);
            Assert.True(result.GratitudeDelta > 0);
            Assert.True(result.ReputationDelta > 0);
            Assert.True(result.AppropriatenessPermille >= 720);
            Assert.True(service.State.Ledger.TryGet(1001UL, out GiftLedgerEntry? entry));
            Assert.NotNull(entry);
            Assert.Single(entry!.Pending);
            Assert.True(entry.GratitudePermille > 0);
            Assert.True(entry.ReciprocityBudgetCredits >= 0);
        }
    }

    [Fact]
    public void Tribal_SpoiledWater_IsRefusedAndNotRemembered()
    {
        var service = new GiftService(GiftingTestKit.WorldSeed, policy: GiftingTestKit.FastPolicy());
        GiftEvaluation result = service.Give(
            GiftingTestKit.Offer(GiftingTestKit.Tribal(), GiftingTestKit.Water(freshness: 149)));
        Assert.Equal(GiftOutcome.Refused, result.Outcome);
        Assert.Equal(GiftRefusalReason.Spoiled, result.Reason);
        Assert.False(result.Remembered);
        Assert.False(result.ReciprocalQueued);
        Assert.Equal(0, result.ReputationDelta);
        Assert.Equal(0, service.State.Ledger.Count);
        Assert.Equal(1, service.State.Stats.GiftsRefused);
    }

    [Fact]
    public void Ruins_AreRefused_NoInhabitants()
    {
        var service = new GiftService(GiftingTestKit.WorldSeed, policy: GiftingTestKit.FastPolicy());
        GiftEvaluation result = service.Give(
            GiftingTestKit.Offer(GiftingTestKit.Ruined(), GiftingTestKit.Artifact()));
        Assert.Equal(GiftOutcome.Refused, result.Outcome);
        Assert.Equal(GiftRefusalReason.NoInhabitants, result.Reason);
        Assert.False(result.Remembered);
        Assert.Equal(0, service.State.Ledger.Count);
        Assert.DoesNotContain("{", result.Reaction.Text + result.DiaryEntry + result.MediaHeadline, System.StringComparison.Ordinal);
    }

    [Fact]
    public void HostileAndLowReputation_AreRefused()
    {
        var service = new GiftService(GiftingTestKit.WorldSeed, policy: GiftingTestKit.FastPolicy());
        GiftEvaluation hostile = service.Offer(
            GiftingTestKit.Offer(GiftingTestKit.Tribal(reputation: -650), GiftingTestKit.Water()));
        Assert.Equal(GiftOutcome.Refused, hostile.Outcome);
        Assert.Equal(GiftRefusalReason.Hostile, hostile.Reason);
        Assert.False(hostile.Remembered);

        GiftEvaluation low = service.Offer(
            GiftingTestKit.Offer(GiftingTestKit.Tribal(reputation: -400), GiftingTestKit.Water()));
        Assert.Equal(GiftOutcome.Refused, low.Outcome);
        Assert.Equal(GiftRefusalReason.LowReputation, low.Reason);
        Assert.False(low.Remembered);
    }

    [Fact]
    public void InvalidGift_IsRefusedInvalidGift()
    {
        var service = new GiftService(GiftingTestKit.WorldSeed, policy: GiftingTestKit.FastPolicy());
        GiftItem empty = GiftItem.Custom("Пустая фляга", GiftCategory.Water, 6, 600, 1000, 0);
        GiftEvaluation result = service.Give(GiftingTestKit.Offer(GiftingTestKit.Tribal(), empty));
        Assert.Equal(GiftOutcome.Refused, result.Outcome);
        Assert.Equal(GiftRefusalReason.InvalidGift, result.Reason);
        Assert.Equal(0, service.State.Ledger.Count);

        GiftItem unnamed = GiftItem.Custom("   ", GiftCategory.Food, 10, 600, 1000, 1);
        GiftEvaluation blank = service.Offer(GiftingTestKit.Offer(GiftingTestKit.Tribal(), unnamed));
        Assert.Equal(GiftOutcome.Refused, blank.Outcome);
        Assert.Equal(GiftRefusalReason.InvalidGift, blank.Reason);
    }

    [Fact]
    public void Primitive_BooksAndStrange_AreAwkward()
    {
        foreach (GiftItem gift in new[] { GiftingTestKit.Books(), GiftingTestKit.Strange() })
        {
            var service = new GiftService(GiftingTestKit.WorldSeed, policy: GiftingTestKit.FastPolicy());
            GiftEvaluation result = service.Give(GiftingTestKit.Offer(GiftingTestKit.Tribal(), gift));
            Assert.Equal(GiftOutcome.Awkward, result.Outcome);
            Assert.Equal(GiftRefusalReason.None, result.Reason);
            Assert.True(result.Remembered);
            Assert.False(result.ReciprocalQueued);
            Assert.InRange(result.ReputationDelta, 1, 10);
            Assert.True(result.AppropriatenessPermille >= 200 && result.AppropriatenessPermille < 620);
            Assert.True(service.State.Ledger.Contains(1001UL));
        }
    }

    [Fact]
    public void Primitive_Artifacts_AreAccepted()
    {
        var service = new GiftService(GiftingTestKit.WorldSeed, policy: GiftingTestKit.FastPolicy());
        GiftEvaluation result = service.Give(
            GiftingTestKit.Offer(GiftingTestKit.Tribal(), GiftingTestKit.Artifact()));
        Assert.Equal(GiftOutcome.Accepted, result.Outcome);
        Assert.True(result.Remembered);
        Assert.True(result.AppropriatenessPermille is >= 380 and < 720);
        Assert.True(result.ReputationDelta > 0);
    }

    [Fact]
    public void Warlike_ToyCharity_IsOffended()
    {
        var service = new GiftService(GiftingTestKit.WorldSeed, policy: GiftingTestKit.FastPolicy());
        GiftEvaluation result = service.Give(
            GiftingTestKit.Offer(GiftingTestKit.Warlike(), GiftingTestKit.Toys(quality: 300)));
        Assert.Equal(GiftOutcome.Offended, result.Outcome);
        Assert.Equal(GiftRefusalReason.WarlikeInsult, result.Reason);
        Assert.False(result.Remembered);
        Assert.False(result.ReciprocalQueued);
        Assert.True(result.ReputationDelta < 0);
        Assert.Equal(1, service.State.Stats.GiftsOffended);
        Assert.True(service.State.Ledger.TryGet(6001UL, out GiftLedgerEntry? entry));
        Assert.Equal(1, entry!.OffenseCount);
        Assert.True(entry.LastReputationPermille < 0);
    }

    [Fact]
    public void Warlike_Weapon_IsDelighted()
    {
        var service = new GiftService(GiftingTestKit.WorldSeed, policy: GiftingTestKit.FastPolicy());
        GiftEvaluation result = service.Offer(
            GiftingTestKit.Offer(GiftingTestKit.Warlike(), GiftingTestKit.Weapon()));
        Assert.Equal(GiftOutcome.Delighted, result.Outcome);
        Assert.True(result.AppropriatenessPermille >= 720);
        Assert.True(result.ReputationDelta > 0);
    }

    [Fact]
    public void Devout_Strange_IsOffendedTaboo()
    {
        var service = new GiftService(GiftingTestKit.WorldSeed, policy: GiftingTestKit.FastPolicy());
        GiftEvaluation result = service.Offer(
            GiftingTestKit.Offer(GiftingTestKit.Devout(), GiftingTestKit.Strange(quality: 200)));
        Assert.Equal(GiftOutcome.Offended, result.Outcome);
        Assert.Equal(GiftRefusalReason.Taboo, result.Reason);
        Assert.True(result.ReputationDelta < 0);
    }

    [Fact]
    public void Devout_Artifact_IsDelighted()
    {
        var service = new GiftService(GiftingTestKit.WorldSeed, policy: GiftingTestKit.FastPolicy());
        GiftEvaluation result = service.Offer(
            GiftingTestKit.Offer(GiftingTestKit.Devout(), GiftingTestKit.Artifact()));
        Assert.Equal(GiftOutcome.Delighted, result.Outcome);
        Assert.True(result.AppropriatenessPermille >= 720);
    }

    [Fact]
    public void Megacity_ArtifactDelighted_AndStrangeAccepted()
    {
        var service = new GiftService(GiftingTestKit.WorldSeed, policy: GiftingTestKit.FastPolicy());
        GiftEvaluation artifact = service.Offer(
            GiftingTestKit.Offer(GiftingTestKit.Megacity(), GiftingTestKit.Artifact()));
        Assert.Equal(GiftOutcome.Delighted, artifact.Outcome);

        GiftEvaluation strange = service.Offer(
            GiftingTestKit.Offer(GiftingTestKit.Megacity(), GiftingTestKit.Strange()));
        Assert.Equal(GiftOutcome.Accepted, strange.Outcome);
    }

    [Fact]
    public void Biome_ChangesWaterAppropriateness()
    {
        var service = new GiftService(GiftingTestKit.WorldSeed, policy: GiftingTestKit.FastPolicy());
        GiftRecipient desert = GiftingTestKit.Megacity(
            id: 9101UL,
            biome: PlanetType.Desert,
            atmosphere: GiftAtmosphere.Breathable) with
        {
            Culture = SettlementCulture.Collective,
            Religion = GiftReligion.None,
        };
        GiftRecipient ocean = desert with { Biome = PlanetType.Oceanic };
        GiftItem water = GiftingTestKit.Water(quality: 600);
        GiftEvaluation desertEval = service.Offer(GiftingTestKit.Offer(desert, water));
        GiftEvaluation oceanEval = service.Offer(GiftingTestKit.Offer(ocean, water));
        Assert.Equal(220, desertEval.AppropriatenessPermille - oceanEval.AppropriatenessPermille);
        Assert.Equal(GiftOutcome.Delighted, desertEval.Outcome);
        Assert.Equal(GiftOutcome.Accepted, oceanEval.Outcome);
    }

    [Fact]
    public void Biome_ChangesFoodAppropriateness()
    {
        var service = new GiftService(GiftingTestKit.WorldSeed, policy: GiftingTestKit.FastPolicy());
        GiftRecipient ice = GiftingTestKit.Megacity(
            id: 9102UL,
            biome: PlanetType.Ice,
            atmosphere: GiftAtmosphere.Thin);
        GiftRecipient jungle = ice with { Biome = PlanetType.Jungle };
        GiftItem food = GiftingTestKit.Food(freshness: 900);
        GiftEvaluation iceEval = service.Offer(GiftingTestKit.Offer(ice, food));
        GiftEvaluation jungleEval = service.Offer(GiftingTestKit.Offer(jungle, food));
        Assert.Equal(130, iceEval.AppropriatenessPermille - jungleEval.AppropriatenessPermille);
        Assert.True(iceEval.AppropriatenessPermille > jungleEval.AppropriatenessPermille);
    }

    [Fact]
    public void CultureAndReligion_ShiftAppropriateness()
    {
        var service = new GiftService(GiftingTestKit.WorldSeed, policy: GiftingTestKit.FastPolicy());
        GiftRecipient guild = GiftingTestKit.Megacity(id: 9201UL) with
        {
            Culture = SettlementCulture.Guild,
            Religion = GiftReligion.None,
        };
        GiftRecipient collective = guild with { Culture = SettlementCulture.Collective };
        GiftItem jewelry = GiftingTestKit.Jewelry();
        GiftEvaluation guildEval = service.Offer(GiftingTestKit.Offer(guild, jewelry));
        GiftEvaluation collectiveEval = service.Offer(GiftingTestKit.Offer(collective, jewelry));
        Assert.Equal(100, guildEval.AppropriatenessPermille - collectiveEval.AppropriatenessPermille);

        GiftRecipient baseRecipient = GiftingTestKit.Megacity(id: 9202UL) with
        {
            Culture = SettlementCulture.Guild,
            Religion = GiftReligion.Sun,
        };
        GiftRecipient machine = baseRecipient with { Religion = GiftReligion.Machine };
        GiftItem water = GiftingTestKit.Water();
        GiftEvaluation sunEval = service.Offer(GiftingTestKit.Offer(baseRecipient, water));
        GiftEvaluation machineEval = service.Offer(GiftingTestKit.Offer(machine, water));
        Assert.Equal(90, sunEval.AppropriatenessPermille - machineEval.AppropriatenessPermille);
    }

    [Fact]
    public void Atmosphere_ChangesFoodAppropriateness()
    {
        var service = new GiftService(GiftingTestKit.WorldSeed, policy: GiftingTestKit.FastPolicy());
        GiftRecipient baseRecipient = GiftingTestKit.Megacity(id: 9301UL) with
        {
            Culture = SettlementCulture.Collective,
            Religion = GiftReligion.None,
            Biome = PlanetType.Rocky,
            Atmosphere = GiftAtmosphere.Thin,
        };
        GiftRecipient breathable = baseRecipient with { Atmosphere = GiftAtmosphere.Breathable };
        GiftItem food = GiftItem.Custom("Похлёбка", GiftCategory.Food, 30, 600, 900);
        GiftEvaluation thinEval = service.Offer(GiftingTestKit.Offer(baseRecipient, food));
        GiftEvaluation breathableEval = service.Offer(GiftingTestKit.Offer(breathable, food));
        Assert.Equal(70, thinEval.AppropriatenessPermille - breathableEval.AppropriatenessPermille);
    }

    [Fact]
    public void QualityAndFreshness_ChangeScoreAndValue()
    {
        var service = new GiftService(GiftingTestKit.WorldSeed, policy: GiftingTestKit.FastPolicy());
        GiftRecipient recipient = GiftingTestKit.Tribal(id: 9401UL);
        GiftItem low = GiftingTestKit.Water(quality: 300, freshness: 300);
        GiftItem high = GiftingTestKit.Water(quality: 900, freshness: 900);
        GiftEvaluation lowEval = service.Offer(GiftingTestKit.Offer(recipient, low));
        GiftEvaluation highEval = service.Offer(GiftingTestKit.Offer(recipient, high));
        Assert.Equal(300, highEval.AppropriatenessPermille - lowEval.AppropriatenessPermille);
        Assert.True(highEval.EffectiveValueCredits > lowEval.EffectiveValueCredits);
        Assert.Equal(GiftOutcome.Delighted, highEval.Outcome);
    }

    [Fact]
    public void NonPerishable_IgnoresFreshness()
    {
        var service = new GiftService(GiftingTestKit.WorldSeed, policy: GiftingTestKit.FastPolicy());
        GiftRecipient recipient = GiftingTestKit.Megacity(id: 9402UL);
        GiftItem stale = GiftItem.Custom("Бусы", GiftCategory.Jewelry, 100, 600, 100, 1);
        GiftItem fresh = GiftItem.Custom("Бусы", GiftCategory.Jewelry, 100, 600, 1000, 1);
        Assert.False(stale.IsPerishable);
        GiftEvaluation staleEval = service.Offer(GiftingTestKit.Offer(recipient, stale));
        GiftEvaluation freshEval = service.Offer(GiftingTestKit.Offer(recipient, fresh));
        Assert.Equal(staleEval.AppropriatenessPermille, freshEval.AppropriatenessPermille);
        Assert.Equal(staleEval.EffectiveValueCredits, freshEval.EffectiveValueCredits);
        Assert.Equal(staleEval.Outcome, freshEval.Outcome);
    }

    [Fact]
    public void RarityAndHighValue_ChangeAppropriateness()
    {
        var service = new GiftService(GiftingTestKit.WorldSeed, policy: GiftingTestKit.FastPolicy());
        GiftRecipient modern = GiftingTestKit.Modern(id: 9501UL) with
        {
            Culture = SettlementCulture.Collective,
            Religion = GiftReligion.None,
            Biome = PlanetType.Rocky,
            Atmosphere = GiftAtmosphere.Thin,
        };
        GiftItem common = GiftingTestKit.ArtifactCustom(100, 600, ItemRarity.Common);
        GiftItem legendary = GiftingTestKit.ArtifactCustom(100, 600, ItemRarity.Legendary);
        GiftEvaluation commonEval = service.Offer(GiftingTestKit.Offer(modern, common));
        GiftEvaluation legendaryEval = service.Offer(GiftingTestKit.Offer(modern, legendary));
        Assert.Equal(150, legendaryEval.AppropriatenessPermille - commonEval.AppropriatenessPermille);

        GiftRecipient tribal = GiftingTestKit.Tribal(id: 9502UL);
        GiftItem modest = GiftingTestKit.ArtifactCustom(200);
        GiftItem huge = GiftingTestKit.ArtifactCustom(5000);
        GiftEvaluation modestEval = service.Offer(GiftingTestKit.Offer(tribal, modest));
        GiftEvaluation hugeEval = service.Offer(GiftingTestKit.Offer(tribal, huge));
        Assert.Equal(140, modestEval.AppropriatenessPermille - hugeEval.AppropriatenessPermille);
        Assert.True(hugeEval.EffectiveValueCredits > 3000);
    }

    [Fact]
    public void ReputationAndMood_ChangeAppropriateness()
    {
        var service = new GiftService(GiftingTestKit.WorldSeed, policy: GiftingTestKit.FastPolicy());
        GiftRecipient neutral = GiftingTestKit.Megacity(id: 9601UL);
        GiftRecipient high = neutral with { ReputationPermille = 600 };
        GiftRecipient low = neutral with { ReputationPermille = -250 };
        GiftItem water = GiftingTestKit.Water();
        GiftEvaluation highEval = service.Offer(GiftingTestKit.Offer(high, water));
        GiftEvaluation neutralEval = service.Offer(GiftingTestKit.Offer(neutral, water));
        GiftEvaluation lowEval = service.Offer(GiftingTestKit.Offer(low, water));
        Assert.Equal(150, highEval.AppropriatenessPermille - neutralEval.AppropriatenessPermille);
        Assert.Equal(62, neutralEval.AppropriatenessPermille - lowEval.AppropriatenessPermille);

        GiftRecipient happy = neutral with { MoodPermille = 500 };
        GiftRecipient sad = neutral with { MoodPermille = -500 };
        GiftEvaluation happyEval = service.Offer(GiftingTestKit.Offer(happy, water));
        GiftEvaluation sadEval = service.Offer(GiftingTestKit.Offer(sad, water));
        Assert.Equal(200, happyEval.AppropriatenessPermille - sadEval.AppropriatenessPermille);
    }

    [Fact]
    public void History_GratitudeRaisesScore_AndOffenseLowersScore()
    {
        var gratitudeService = new GiftService(
            GiftingTestKit.WorldSeed,
            policy: GiftingTestKit.FastPolicy(delaySeconds: 100_000));
        GiftRecipient tribal = GiftingTestKit.Tribal(id: 9701UL);
        GiftOffer waterOffer = GiftingTestKit.Offer(tribal, GiftingTestKit.Water());
        GiftEvaluation before = gratitudeService.Offer(waterOffer);
        GiftEvaluation given = gratitudeService.Give(waterOffer);
        Assert.True(given.Remembered);
        Assert.True(gratitudeService.State.Ledger.TryGet(9701UL, out GiftLedgerEntry? entry));
        GiftEvaluation after = gratitudeService.Offer(waterOffer);
        Assert.Equal(entry!.GratitudePermille / 10, after.AppropriatenessPermille - before.AppropriatenessPermille);

        var offenseService = new GiftService(
            GiftingTestKit.WorldSeed,
            policy: GiftingTestKit.FastPolicy(delaySeconds: 100_000));
        GiftRecipient devout = GiftingTestKit.Devout(id: 9702UL);
        GiftOffer strangeOffer = GiftingTestKit.Offer(devout, GiftingTestKit.Strange(quality: 900));
        GiftEvaluation fresh = offenseService.Offer(strangeOffer);
        Assert.Equal(GiftOutcome.Offended, fresh.Outcome);
        GiftEvaluation offended = offenseService.Give(strangeOffer);
        Assert.Equal(GiftOutcome.Offended, offended.Outcome);
        GiftEvaluation afterOffense = offenseService.Offer(strangeOffer);
        Assert.Equal(80, fresh.AppropriatenessPermille - afterOffense.AppropriatenessPermille);
    }

    [Fact]
    public void RepeatedGifts_DiminishReputation()
    {
        var service = new GiftService(
            GiftingTestKit.WorldSeed,
            policy: GiftingTestKit.FastPolicy(delaySeconds: 100_000));
        GiftOffer offer = GiftingTestKit.Offer(GiftingTestKit.Tribal(id: 9801UL), GiftingTestKit.Water());
        GiftEvaluation first = service.Give(offer);
        GiftEvaluation second = service.Give(offer);
        Assert.True(first.ReputationDelta > second.ReputationDelta);
        Assert.True(second.ReputationDelta >= 1);
        Assert.True(service.State.Ledger.TryGet(9801UL, out GiftLedgerEntry? entry));
        Assert.Equal(2, entry!.GiftsGiven);
        Assert.Equal(2 * GiftingTestKit.Water().EffectiveValueCredits, entry.TotalOfferedValue);
        Assert.True(entry.GratitudePermille > 0);
    }

    [Fact]
    public void TechBands_PreferDifferentGifts()
    {
        var service = new GiftService(GiftingTestKit.WorldSeed, policy: GiftingTestKit.FastPolicy());
        GiftEvaluation tribalWater = service.Offer(
            GiftingTestKit.Offer(GiftingTestKit.Tribal(), GiftingTestKit.Water()));
        GiftEvaluation floatingWater = service.Offer(
            GiftingTestKit.Offer(GiftingTestKit.Floating(), GiftingTestKit.Water()));
        Assert.Equal(GiftOutcome.Delighted, tribalWater.Outcome);
        Assert.Equal(GiftOutcome.Accepted, floatingWater.Outcome);
        Assert.True(tribalWater.AppropriatenessPermille > floatingWater.AppropriatenessPermille);

        GiftEvaluation tribalArtifact = service.Offer(
            GiftingTestKit.Offer(GiftingTestKit.Tribal(), GiftingTestKit.Artifact()));
        GiftEvaluation megacityArtifact = service.Offer(
            GiftingTestKit.Offer(GiftingTestKit.Megacity(), GiftingTestKit.Artifact()));
        Assert.Equal(GiftOutcome.Accepted, tribalArtifact.Outcome);
        Assert.Equal(GiftOutcome.Delighted, megacityArtifact.Outcome);

        GiftEvaluation domeWater = service.Offer(
            GiftingTestKit.Offer(GiftingTestKit.Dome(), GiftingTestKit.Water()));
        Assert.Equal(GiftOutcome.Delighted, domeWater.Outcome);
    }

    [Fact]
    public void AllRecipientKinds_ProduceValidEvaluation()
    {
        var service = new GiftService(GiftingTestKit.WorldSeed, policy: GiftingTestKit.FastPolicy());
        GiftRecipient[] recipients =
        [
            GiftingTestKit.Tribal(),
            GiftingTestKit.Modern(),
            GiftingTestKit.Megacity(),
            GiftingTestKit.Dome(),
            GiftingTestKit.Floating(),
            GiftingTestKit.Orbital(),
            GiftingTestKit.Asteroid(),
            GiftingTestKit.Warlike(),
            GiftingTestKit.Devout(),
        ];
        foreach (GiftRecipient recipient in recipients)
        {
            GiftEvaluation result = service.Offer(GiftingTestKit.Offer(recipient, GiftingTestKit.Books()));
            Assert.True(System.Enum.IsDefined(result.Outcome));
            Assert.InRange(result.AppropriatenessPermille, 0, 1000);
            Assert.False(string.IsNullOrWhiteSpace(result.Reaction.Text));
            Assert.False(string.IsNullOrWhiteSpace(result.DiaryEntry));
            Assert.False(string.IsNullOrWhiteSpace(result.MediaHeadline));
            Assert.DoesNotContain("{", result.Summary, System.StringComparison.Ordinal);
            Assert.True(recipient.ReactionStyle == GiftCatalog.ReactionStyleFor(recipient));
        }
    }
}
