using System;
using System.Collections.Generic;
using DarkSpace.Core.Religion;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты веры NPC и поселений: набожность, ересь, реакции и эффекты.</summary>
public sealed class ReligionFaithTests
{
    [Fact]
    public void Stance_ReflectsEffectiveDevotion_AndHeresyOverrides()
    {
        Assert.Equal(FaithStance.Zealot, Profile(900, 0).Stance);
        Assert.Equal(FaithStance.Devout, Profile(700, 100).Stance);
        Assert.Equal(FaithStance.Observant, Profile(500, 100).Stance);
        Assert.Equal(FaithStance.Lukewarm, Profile(300, 100).Stance);
        Assert.Equal(FaithStance.Doubting, Profile(100, 0).Stance);
        Assert.Equal(450, Profile(500, 100).EffectiveDevotion);
        Assert.Equal(0, Profile(100, 1000).EffectiveDevotion);
        Assert.Equal(1000, Profile(1000, 0).EffectiveDevotion);

        FaithProfile heretic = Profile(900, 0);
        heretic.Heresy = HeresyKind.Open;
        Assert.Equal(FaithStance.Heretical, heretic.Stance);
        Assert.True(heretic.IsHeretic);
        FaithProfile secret = Profile(900, 0);
        secret.Heresy = HeresyKind.Secret;
        Assert.Equal(FaithStance.Zealot, secret.Stance);
    }

    [Fact]
    public void Normalize_ClampsFixesAndClearsSeverity()
    {
        var profile = new FaithProfile
        {
            ProfileId = 0UL,
            Seed = 0UL,
            Heresy = (HeresyKind)99,
            Devotion = 5000,
            Doubt = -100,
            HeresySeverity = 5000,
            RaceIndex = -4,
            Tolerance = 9000,
            Pilgrimages = -3,
            TithePaidCredits = -50,
            RitualsAttended = -1,
            ReligionName = "  ",
        };
        profile.Normalize();
        Assert.Equal(HeresyKind.None, profile.Heresy);
        Assert.Equal(0, profile.HeresySeverity);
        Assert.Equal(1000, profile.Devotion);
        Assert.Equal(0, profile.Doubt);
        Assert.Equal(0, profile.RaceIndex);
        Assert.Equal(1000, profile.Tolerance);
        Assert.Equal(0, profile.Pilgrimages);
        Assert.Equal(0, profile.TithePaidCredits);
        Assert.Equal(0, profile.RitualsAttended);
        Assert.Equal("без веры", profile.ReligionName);
        Assert.Equal(1UL, profile.ProfileId);

        var seeded = new FaithProfile { ProfileId = 0UL, Seed = 555UL, Heresy = HeresyKind.None, HeresySeverity = 500 };
        seeded.Normalize();
        Assert.Equal(555UL, seeded.ProfileId);
        Assert.Equal(0, seeded.HeresySeverity);
    }

    [Fact]
    public void DenunciationRisk_GrowsWithHeresyKindAndSeverity()
    {
        var profile = new FaithProfile { ProfileId = 1UL, Heresy = HeresyKind.None, HeresySeverity = 900 };
        Assert.Equal(0, profile.DenunciationRisk);

        profile.Heresy = HeresyKind.Secret;
        profile.HeresySeverity = 400;
        Assert.Equal(200, profile.DenunciationRisk);

        profile.Heresy = HeresyKind.Open;
        Assert.Equal(500, profile.DenunciationRisk);

        profile.Heresy = HeresyKind.Schismatic;
        Assert.Equal(700, profile.DenunciationRisk);

        profile.HeresySeverity = 1000;
        Assert.InRange(profile.DenunciationRisk, 500, 1000);
    }

    [Fact]
    public void Generator_IsDeterministic_AndVariesWithSeed()
    {
        ReligionDef religion = ReligionTestKit.SampleReligion(ReligionArchetype.ArchitectCult);
        FaithProfile first = Generate(religion, 1UL);
        FaithProfile second = Generate(religion, 1UL);
        Assert.Equal(Describe(first), Describe(second));
        Assert.True(first.ProfileId != 0UL);
        Assert.Equal(religion.Id, first.ReligionId);
        Assert.Equal(religion.Name, first.ReligionName);
        Assert.InRange(first.Devotion, 0, 1000);
        Assert.InRange(first.Doubt, 0, 1000);
        Assert.InRange(first.Tolerance, 0, 1000);

        FaithProfile other = Generate(religion, 2UL);
        Assert.NotEqual(Describe(first), Describe(other));
    }

    [Fact]
    public void Generator_WithoutReligion_ProducesUnaffiliatedProfile()
    {
        var request = new FaithGenerationRequest
        {
            WorldSeed = ReligionTestKit.WorldSeed,
            FaithSeed = 99UL,
            Religion = null,
            RaceIndex = 2,
        };
        FaithProfile profile = FaithProfileGenerator.Generate(request);
        Assert.Equal(0UL, profile.ReligionId);
        Assert.Equal("без веры", profile.ReligionName);
        Assert.True(profile.ProfileId != 0UL);
        Assert.Equal(2, profile.RaceIndex);
    }

    [Fact]
    public void Generator_CanProduceSecretOpenAndSchismaticHeresy()
    {
        var kinds = new HashSet<HeresyKind>();
        for (ulong seed = 1; seed <= 200; seed++)
        {
            ReligionDef religion = ReligionTestKit.SampleReligion(
                ReligionArchetype.ScientificAtheism,
                religionSeed: seed);
            FaithProfile profile = Generate(religion, seed);
            if (profile.Heresy != HeresyKind.None)
            {
                kinds.Add(profile.Heresy);
                Assert.True(profile.Doubt >= 450);
                Assert.True(profile.HeresySeverity > 0);
                Assert.True(profile.DenunciationRisk > 0);
            }
        }

        Assert.NotEmpty(kinds);
        foreach (HeresyKind kind in kinds)
        {
            Assert.True(Enum.IsDefined(kind));
        }
    }

    [Fact]
    public void SettlementFaith_IsDeterministic_AndBounded()
    {
        ReligionDef religion = ReligionTestKit.SampleReligion(ReligionArchetype.Monotheism);
        SettlementFaith first = FaithProfileGenerator.GenerateSettlementFaith(ReligionTestKit.WorldSeed, religion, 77UL, 2);
        SettlementFaith second = FaithProfileGenerator.GenerateSettlementFaith(ReligionTestKit.WorldSeed, religion, 77UL, 2);
        Assert.Equal(first.Followers, second.Followers);
        Assert.Equal(first.DominantSharePermille, second.DominantSharePermille);
        Assert.Equal(first.Tension, second.Tension);
        Assert.Equal(religion.Id, first.ReligionId);
        Assert.Equal(religion.Name, first.ReligionName);
        Assert.InRange(first.Followers, 0, 100_000);
        Assert.InRange(first.DominantSharePermille, 200, 990);
        Assert.Equal(1000 - first.DominantSharePermille, first.MinoritySharePermille);
        Assert.InRange(first.Tension, 0, 1000);
        Assert.True(Enum.IsDefined(first.AttitudeToPlayer));

        SettlementFaith alone = FaithProfileGenerator.GenerateSettlementFaith(ReligionTestKit.WorldSeed, religion, 77UL, 0);
        Assert.Equal(0, alone.MinoritySharePermille);
        Assert.True(alone.Tension <= first.Tension);
        Assert.Throws<ArgumentNullException>(() => FaithProfileGenerator.GenerateSettlementFaith(1UL, null!, 1UL, 1));
    }

    [Fact]
    public void Reaction_SharedFaith_IsPositiveAndWarm()
    {
        ReligionDef religion = ReligionTestKit.SampleReligion(ReligionArchetype.Monotheism, religionSeed: 55UL);
        FaithProfile believer = ReligionTestKit.BelieverFor(religion, devotion: 700, doubt: 0, tolerance: 500);
        FaithReaction reaction = FaithReactionRules.Evaluate(religion, believer, new FaithReactionContext
        {
            Event = FaithEventKind.SharedFaith,
            PlayerSharesFaith = true,
            PlayerName = "Иван",
        });
        Assert.True(reaction.ReputationDelta > 0);
        Assert.True(reaction.Kind is FaithReactionKind.Welcome or FaithReactionKind.Reverent);
        Assert.True(reaction.Tone is FaithTone.Warm or FaithTone.Reverent);
        Assert.False(string.IsNullOrWhiteSpace(reaction.Line));
        Assert.DoesNotContain("{", reaction.Line, StringComparison.Ordinal);
        Assert.DoesNotContain("}", reaction.Line, StringComparison.Ordinal);
    }

    [Fact]
    public void Reaction_Desecration_IsHostileWithSuspicion()
    {
        ReligionDef religion = ReligionTestKit.SampleReligion(ReligionArchetype.Monotheism, religionSeed: 55UL);
        FaithProfile believer = ReligionTestKit.BelieverFor(religion, devotion: 700, doubt: 0, tolerance: 500);
        FaithReaction reaction = FaithReactionRules.Evaluate(religion, believer, new FaithReactionContext
        {
            Event = FaithEventKind.PlayerDesecrated,
            PlayerSharesFaith = false,
        });
        Assert.True(reaction.ReputationDelta <= -400);
        Assert.Equal(FaithReactionKind.Hostile, reaction.Kind);
        Assert.Equal(FaithTone.Aggressive, reaction.Tone);
        Assert.Equal(250, reaction.SuspicionDelta);
        Assert.True(reaction.PietyDelta < 0);
    }

    [Fact]
    public void Reaction_WantedPenalty_GrowsWithReligionMilitancy()
    {
        ReligionDef militant = ReligionTestKit.SampleReligion(ReligionArchetype.VoidCult, religionSeed: 8UL);
        ReligionDef peaceful = ReligionTestKit.SampleReligion(ReligionArchetype.Syncretism, religionSeed: 8UL);
        FaithProfile believer = ReligionTestKit.BelieverFor(militant, devotion: 700, doubt: 0, tolerance: 500);
        believer.ReligionId = 0UL;

        FaithReaction way = FaithReactionRules.Evaluate(militant, believer, new FaithReactionContext
        {
            Event = FaithEventKind.PlayerWanted,
            PlayerWantedLevel = 3,
        });
        FaithReaction mercy = FaithReactionRules.Evaluate(peaceful, believer, new FaithReactionContext
        {
            Event = FaithEventKind.PlayerWanted,
            PlayerWantedLevel = 3,
        });
        Assert.True(way.ReputationDelta < mercy.ReputationDelta);
        Assert.True(way.SuspicionDelta > 0);
        Assert.True(mercy.SuspicionDelta > 0);
        Assert.True(way.ReputationDelta < 0);
    }

    [Fact]
    public void Reaction_ZealotAmplifies_LukewarmDampens()
    {
        ReligionDef religion = ReligionTestKit.SampleReligion(ReligionArchetype.Monotheism, religionSeed: 3UL);
        FaithProfile zealot = ReligionTestKit.BelieverFor(religion, devotion: 1000, doubt: 0, tolerance: 500);
        FaithProfile lukewarm = ReligionTestKit.BelieverFor(religion, devotion: 200, doubt: 0, tolerance: 500);
        Assert.Equal(FaithStance.Zealot, zealot.Stance);
        Assert.Equal(FaithStance.Lukewarm, lukewarm.Stance);

        FaithReactionContext context = new() { Event = FaithEventKind.SharedFaith, PlayerSharesFaith = true };
        FaithReaction zeal = FaithReactionRules.Evaluate(religion, zealot, context);
        FaithReaction calm = FaithReactionRules.Evaluate(religion, lukewarm, context);
        Assert.True(zeal.ReputationDelta > calm.ReputationDelta);
    }

    [Fact]
    public void Reaction_Atheism_MocksPilgrims()
    {
        ReligionDef atheism = ReligionTestKit.SampleReligion(ReligionArchetype.ScientificAtheism, religionSeed: 4UL);
        FaithProfile believer = ReligionTestKit.BelieverFor(atheism, devotion: 600, doubt: 0, tolerance: 500);
        FaithReaction reaction = FaithReactionRules.Evaluate(atheism, believer, new FaithReactionContext
        {
            Event = FaithEventKind.PlayerPilgrim,
        });
        Assert.Equal(FaithReactionKind.Mocking, reaction.Kind);
        Assert.Equal(FaithTone.Wry, reaction.Tone);
    }

    [Fact]
    public void Reaction_Tolerance_MitigatesNegativeEvents()
    {
        ReligionDef religion = ReligionTestKit.SampleReligion(ReligionArchetype.Monotheism, religionSeed: 6UL);
        FaithProfile tolerant = ReligionTestKit.BelieverFor(religion, devotion: 700, doubt: 0, tolerance: 900);
        FaithProfile strict = ReligionTestKit.BelieverFor(religion, devotion: 700, doubt: 0, tolerance: 100);
        FaithReactionContext context = new() { Event = FaithEventKind.PlayerDesecrated };
        FaithReaction tolerantReaction = FaithReactionRules.Evaluate(religion, tolerant, context);
        FaithReaction strictReaction = FaithReactionRules.Evaluate(religion, strict, context);
        Assert.True(tolerantReaction.ReputationDelta > strictReaction.ReputationDelta);
        Assert.True(strictReaction.ReputationDelta <= -700);
    }

    [Fact]
    public void Reaction_ForEveryEventKind_ReturnsFilledNormalizedLine()
    {
        ReligionDef religion = ReligionTestKit.SampleReligion(ReligionArchetype.ArchitectCult, religionSeed: 11UL);
        FaithProfile believer = ReligionTestKit.BelieverFor(religion, devotion: 700, doubt: 0, tolerance: 500);
        foreach (FaithEventKind kind in Enum.GetValues<FaithEventKind>())
        {
            FaithReaction reaction = FaithReactionRules.Evaluate(religion, believer, new FaithReactionContext
            {
                Event = kind,
                PlayerWantedLevel = 3,
                PlayerTitheCredits = 250,
                PlayerSharesFaith = true,
                IsFestivalDay = true,
                PlayerName = "Иван",
            });
            Assert.True(Enum.IsDefined(reaction.Kind));
            Assert.True(Enum.IsDefined(reaction.Tone));
            Assert.False(string.IsNullOrWhiteSpace(reaction.Line));
            Assert.DoesNotContain("{", reaction.Line, StringComparison.Ordinal);
            Assert.DoesNotContain("}", reaction.Line, StringComparison.Ordinal);
            Assert.InRange(reaction.ReputationDelta, -1000, 1000);
            Assert.InRange(reaction.SuspicionDelta, 0, 1000);
        }
    }

    [Fact]
    public void Effects_AreBounded_AndRespondToReactionAndPolicy()
    {
        ReligionDef religion = ReligionTestKit.SampleReligion(ReligionArchetype.Monotheism, religionSeed: 12UL);
        ReligionOrg org = ReligionTestKit.SampleOrg(religion);
        FaithProfile believer = ReligionTestKit.BelieverFor(religion, devotion: 700, doubt: 0, tolerance: 500);

        FaithReaction positive = FaithReactionRules.Evaluate(religion, believer, new FaithReactionContext
        {
            Event = FaithEventKind.PlayerHelpedClergy,
        });
        FaithReaction negative = FaithReactionRules.Evaluate(religion, believer, new FaithReactionContext
        {
            Event = FaithEventKind.PlayerDesecrated,
        });

        FaithEffects positiveEffects = FaithRules.BuildEffects(religion, org, believer, positive);
        FaithEffects negativeEffects = FaithRules.BuildEffects(religion, org, believer, negative);
        Assert.InRange(positiveEffects.MarketModifierPermille, -300, 300);
        Assert.InRange(positiveEffects.MissionModifierPermille, -300, 300);
        Assert.InRange(positiveEffects.WantedSensitivityPermille, 0, 1000);
        Assert.InRange(positiveEffects.TitheExpectationCredits, 0, 1000);
        Assert.True(positiveEffects.MarketModifierPermille > negativeEffects.MarketModifierPermille);
        Assert.Equal(0, negativeEffects.ShelterChancePermille);
        Assert.Equal(negative.Tone, negativeEffects.Tone);

        ReligionOrg shelter = org.Clone();
        shelter.WantedPolicy = WantedFaithPolicy.Shelter;
        FaithEffects shelterEffects = FaithRules.BuildEffects(religion, shelter, believer, positive);
        Assert.True(shelterEffects.ShelterChancePermille >= positiveEffects.ShelterChancePermille);

        FaithEffects withoutOrg = FaithRules.BuildEffects(religion, null, believer, positive);
        Assert.InRange(withoutOrg.WantedSensitivityPermille, 0, 1000);
        Assert.Throws<ArgumentNullException>(() => FaithRules.BuildEffects(religion, org, null!, positive));
        Assert.Throws<ArgumentNullException>(() => FaithRules.BuildEffects(religion, org, believer, null!));
        Assert.Throws<ArgumentNullException>(() => FaithReactionRules.Evaluate(religion, null!, new FaithReactionContext()));
        Assert.Throws<ArgumentNullException>(() => FaithReactionRules.Evaluate(religion, believer, null!));
    }

    [Fact]
    public void SettlementFaith_CloneAndNormalize_FixBrokenData()
    {
        var broken = new SettlementFaith
        {
            ReligionName = "  ",
            Followers = -10,
            DominantSharePermille = 5000,
            MinoritySharePermille = -5,
            Tension = 9000,
            AttitudeToPlayer = (FaithReactionKind)77,
        };
        broken.Normalize();
        Assert.Equal("без веры", broken.ReligionName);
        Assert.Equal(0, broken.Followers);
        Assert.Equal(1000, broken.DominantSharePermille);
        Assert.Equal(0, broken.MinoritySharePermille);
        Assert.Equal(1000, broken.Tension);
        Assert.Equal(FaithReactionKind.Neutral, broken.AttitudeToPlayer);

        broken.AttitudeToPlayer = FaithReactionKind.Welcome;
        SettlementFaith copy = broken.Clone();
        copy.Tension = 10;
        Assert.Equal(1000, broken.Tension);
    }

    private static FaithProfile Profile(int devotion, int doubt)
    {
        var profile = new FaithProfile { ProfileId = 1UL, Devotion = devotion, Doubt = doubt };
        profile.Normalize();
        return profile;
    }

    private static FaithProfile Generate(ReligionDef religion, ulong seed)
        => FaithProfileGenerator.Generate(new FaithGenerationRequest
        {
            WorldSeed = ReligionTestKit.WorldSeed,
            FaithSeed = seed,
            Religion = religion,
            RaceIndex = religion.RaceIndex,
        });

    private static string Describe(FaithProfile profile)
        => string.Join('|', new[]
        {
            profile.ProfileId.ToString(System.Globalization.CultureInfo.InvariantCulture),
            profile.ReligionId.ToString(System.Globalization.CultureInfo.InvariantCulture),
            profile.Devotion.ToString(System.Globalization.CultureInfo.InvariantCulture),
            profile.Doubt.ToString(System.Globalization.CultureInfo.InvariantCulture),
            profile.Tolerance.ToString(System.Globalization.CultureInfo.InvariantCulture),
            profile.Heresy.ToString(),
            profile.HeresySeverity.ToString(System.Globalization.CultureInfo.InvariantCulture),
        });
}
