using System;
using DarkSpace.Core.MarkovReasoning;
using DarkSpace.Core.Npc;
using DarkSpace.Core.Romance;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты реакций NPC по вере, характеру, настроению и марковским репликам.</summary>
public sealed class RomanceNpcTests
{
    [Fact]
    public void Orthodox_PublicKissAtTempleIsReligiousOffense()
    {
        RomanceProfile profile = RomanceTestKit.Profile(
            faith: RomanceFaithKind.ArchitectOrthodox,
            reservedness: 60);
        RomanceNpcReaction reaction = RomanceNpcReactions.Evaluate(
            RomanceTestKit.Context(profile, temple: true, witnesses: 4),
            RomanceActionKind.Kiss,
            RomanceTestKit.Relationship(RomanceStage.Dating));
        Assert.Contains(RomanceRiskKind.ReligiousOffense, reaction.Risks);
        Assert.True(reaction.AcceptanceBonus < 0);
        Assert.True(reaction.Kind is RomanceReactionKind.Offended or RomanceReactionKind.Refused);
        Assert.True(reaction.Consequence.FaithStandingDelta < 0);
    }

    [Fact]
    public void Orthodox_ProposalAtTempleIsBlessed()
    {
        RomanceProfile profile = RomanceTestKit.Profile(faith: RomanceFaithKind.ArchitectOrthodox);
        RomanceNpcReaction reaction = RomanceNpcReactions.Evaluate(
            RomanceTestKit.Context(profile, temple: true),
            RomanceActionKind.Propose,
            RomanceTestKit.Relationship(RomanceStage.Couple));
        Assert.True(reaction.AcceptanceBonus > 100);
        Assert.True(reaction.Kind is RomanceReactionKind.Pleased or RomanceReactionKind.Delighted);
        Assert.True(reaction.Consequence.FaithStandingDelta > 0);
        Assert.True(reaction.Consequence.DiaryNote.Length > 0);
    }

    [Fact]
    public void Sectant_OutsiderIsRefusedButReputationHelps()
    {
        RomanceProfile profile = RomanceTestKit.Profile(faith: RomanceFaithKind.Sectant);
        RomanceNpcContext poor = RomanceTestKit.Context(profile, reputation: 0);
        RomanceNpcContext trusted = RomanceTestKit.Context(profile, reputation: 800);
        RomanceNpcReaction low = RomanceNpcReactions.Evaluate(
            poor,
            RomanceActionKind.Flirt,
            RomanceTestKit.Relationship(RomanceStage.Dating));
        RomanceNpcReaction high = RomanceNpcReactions.Evaluate(
            trusted,
            RomanceActionKind.Flirt,
            RomanceTestKit.Relationship(RomanceStage.Dating));
        Assert.Equal(RomanceReactionKind.Refused, low.Kind);
        Assert.True(high.AcceptanceBonus > low.AcceptanceBonus);
    }

    [Fact]
    public void Sectant_SecretWithWitnessesIsExposed()
    {
        RomanceProfile profile = RomanceTestKit.Profile(faith: RomanceFaithKind.Sectant);
        RomanceNpcReaction reaction = RomanceNpcReactions.Evaluate(
            RomanceTestKit.Context(profile, witnesses: 2, hasSecret: true, secretKnown: true),
            RomanceActionKind.Letter,
            RomanceTestKit.Relationship(RomanceStage.Flirting));
        Assert.True(reaction.SecretRevealed);
        Assert.Contains(RomanceRiskKind.SecretExposure, reaction.Risks);
        Assert.True(reaction.Consequence.SecretRevealed);
    }

    [Fact]
    public void Tribal_DanceIsCelebrated()
    {
        RomanceProfile profile = RomanceTestKit.Profile(faith: RomanceFaithKind.Tribal);
        RomanceNpcReaction reaction = RomanceNpcReactions.Evaluate(
            RomanceTestKit.Context(profile, crowd: 6),
            RomanceActionKind.Dance,
            RomanceTestKit.Relationship(RomanceStage.Flirting));
        Assert.True(reaction.AcceptanceBonus >= 180);
        Assert.Equal(RomanceReactionKind.Delighted, reaction.Kind);
    }

    [Fact]
    public void Keeper_LettersArePreferredOverDance()
    {
        RomanceProfile profile = RomanceTestKit.Profile(faith: RomanceFaithKind.Keeper);
        RomanceNpcReaction letter = RomanceNpcReactions.Evaluate(
            RomanceTestKit.Context(profile),
            RomanceActionKind.Letter,
            RomanceTestKit.Relationship(RomanceStage.Flirting));
        RomanceNpcReaction dance = RomanceNpcReactions.Evaluate(
            RomanceTestKit.Context(profile),
            RomanceActionKind.Dance,
            RomanceTestKit.Relationship(RomanceStage.Flirting));
        Assert.True(letter.AcceptanceBonus > dance.AcceptanceBonus);
    }

    [Fact]
    public void MarkovLoveAndTenderToneRaiseAcceptance()
    {
        RomanceProfile profile = RomanceTestKit.Profile();
        RomanceNpcReaction neutral = RomanceNpcReactions.Evaluate(
            RomanceTestKit.Context(profile),
            RomanceActionKind.Compliment,
            RomanceTestKit.Relationship(RomanceStage.Acquaintance));
        RomanceNpcReaction loving = RomanceNpcReactions.Evaluate(
            RomanceTestKit.Context(
                profile,
                thought: MarkovThoughtKind.Love,
                tone: MarkovTone.Tender),
            RomanceActionKind.Compliment,
            RomanceTestKit.Relationship(RomanceStage.Acquaintance));
        Assert.True(loving.AcceptanceBonus > neutral.AcceptanceBonus);
    }

    [Fact]
    public void GriefAndAngerLowerAcceptance()
    {
        RomanceProfile profile = RomanceTestKit.Profile();
        RomanceNpcReaction calm = RomanceNpcReactions.Evaluate(
            RomanceTestKit.Context(profile),
            RomanceActionKind.Compliment,
            RomanceTestKit.Relationship(RomanceStage.Acquaintance));
        RomanceNpcReaction grieving = RomanceNpcReactions.Evaluate(
            RomanceTestKit.Context(
                profile,
                mood: NpcMood.Grieving,
                thought: MarkovThoughtKind.Grief),
            RomanceActionKind.Compliment,
            RomanceTestKit.Relationship(RomanceStage.Acquaintance));
        Assert.True(grieving.AcceptanceBonus < calm.AcceptanceBonus);
    }

    [Fact]
    public void ReservedProfileDislikesPublicWitnesses()
    {
        RomanceProfile profile = RomanceTestKit.Profile(reservedness: 90);
        RomanceNpcReaction alone = RomanceNpcReactions.Evaluate(
            RomanceTestKit.Context(profile),
            RomanceActionKind.Flirt,
            RomanceTestKit.Relationship(RomanceStage.Flirting));
        RomanceNpcReaction crowd = RomanceNpcReactions.Evaluate(
            RomanceTestKit.Context(profile, witnesses: 8, crowd: 20, camera: true),
            RomanceActionKind.Flirt,
            RomanceTestKit.Relationship(RomanceStage.Flirting));
        Assert.True(crowd.AcceptanceBonus < alone.AcceptanceBonus);
        Assert.Contains(RomanceRiskKind.Scandal, crowd.Risks);
    }

    [Fact]
    public void WantedPlayerIsRefusedIntimacy()
    {
        RomanceProfile profile = RomanceTestKit.Profile();
        RomanceNpcReaction reaction = RomanceNpcReactions.Evaluate(
            RomanceTestKit.Context(profile, wanted: 5),
            RomanceActionKind.Kiss,
            RomanceTestKit.Relationship(RomanceStage.Dating));
        Assert.True(reaction.RefuseHard);
        Assert.Equal(RomanceReactionKind.Refused, reaction.Kind);
    }

    [Fact]
    public void NegativeRaceRelationLowersAcceptance()
    {
        RomanceProfile profile = RomanceTestKit.Profile(raceIndex: 2);
        RomanceNpcReaction neutral = RomanceNpcReactions.Evaluate(
            RomanceTestKit.Context(profile, raceRelation: 0),
            RomanceActionKind.Help,
            RomanceTestKit.Relationship(RomanceStage.Acquaintance));
        RomanceNpcReaction hostile = RomanceNpcReactions.Evaluate(
            RomanceTestKit.Context(profile, raceRelation: -900),
            RomanceActionKind.Help,
            RomanceTestKit.Relationship(RomanceStage.Acquaintance));
        Assert.True(hostile.AcceptanceBonus < neutral.AcceptanceBonus);
    }

    [Fact]
    public void ConsequenceMergeAndClamp()
    {
        var first = new RomanceConsequence
        {
            TradeDiscountPermille = 900,
            MissionRewardPermille = 2000,
            FactionStandingDelta = 80,
            WantedDelta = 5,
            DiaryNote = "первая",
        };
        var second = new RomanceConsequence
        {
            TradeDiscountPermille = 100,
            MissionRewardPermille = 900,
            FactionStandingDelta = 80,
            WantedDelta = 5,
            DiaryNote = "вторая",
            SpreadsRumor = true,
        };
        first.Merge(second);
        Assert.Equal(500, first.TradeDiscountPermille);
        Assert.Equal(1800, first.MissionRewardPermille);
        Assert.Equal(100, first.FactionStandingDelta);
        Assert.Equal(6, first.WantedDelta);
        Assert.True(first.SpreadsRumor);
        Assert.Equal("вторая", first.DiaryNote);
    }

}
