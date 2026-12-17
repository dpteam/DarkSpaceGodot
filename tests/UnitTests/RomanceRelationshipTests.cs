using System;
using System.Linq;
using DarkSpace.Core.Npc;
using DarkSpace.Core.Romance;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты стадий, совместимости, динамики и нормализации отношений.</summary>
public sealed class RomanceRelationshipTests
{
    [Fact]
    public void Stage_StrangerAtZero()
    {
        var stats = new RomanceStats();
        Assert.Equal(
            RomanceStage.Stranger,
            RomanceStageRules.Resolve(stats, false, false, false, false, 0, 0));
    }

    [Fact]
    public void Stage_CoupleRequiresThreeDates()
    {
        var stats = new RomanceStats
        {
            Affection = 700,
            Attraction = 560,
            Trust = 620,
            Attachment = 500,
        };
        Assert.Equal(
            RomanceStage.Dating,
            RomanceStageRules.Resolve(stats, false, false, false, false, 2, 5));
        Assert.Equal(
            RomanceStage.Couple,
            RomanceStageRules.Resolve(stats, false, false, false, false, 3, 5));
    }

    [Fact]
    public void Stage_MarriageAndWidowhoodOverrideStats()
    {
        var stats = new RomanceStats();
        Assert.Equal(
            RomanceStage.Married,
            RomanceStageRules.Resolve(stats, true, false, false, false, 0, 0));
        Assert.Equal(
            RomanceStage.Widowed,
            RomanceStageRules.Resolve(stats, false, false, true, false, 0, 0));
    }

    [Fact]
    public void Stage_HighGrievanceMeansEstranged()
    {
        var stats = new RomanceStats { Grievance = RomanceStageRules.EstrangedGrievance };
        Assert.Equal(
            RomanceStage.Estranged,
            RomanceStageRules.Resolve(stats, true, false, false, false, 3, 10));
    }

    [Fact]
    public void Stats_ApplyClampsAndReturnsEffectiveDelta()
    {
        var stats = new RomanceStats { Affection = 990 };
        RomanceStatDelta applied = stats.Apply(new RomanceStatDelta { Affection = 50, Grievance = -100 });
        Assert.Equal(1000, stats.Affection);
        Assert.Equal(10, applied.Affection);
        Assert.Equal(0, stats.Grievance);
        Assert.Equal(0, applied.Grievance);
    }

    [Fact]
    public void Normalize_ClampsStatsAndDropsBrokenCooldownsAndHistory()
    {
        var relationship = RomanceTestKit.Relationship();
        relationship.Stats.Affection = 9000;
        relationship.Stats.Grievance = -50;
        relationship.CompatibilityScore = 5000;
        relationship.Cooldowns.Add(new RomanceCooldownEntry { Action = (RomanceActionKind)77 });
        relationship.Cooldowns.Add(new RomanceCooldownEntry { Action = RomanceActionKind.Flirt });
        relationship.Cooldowns.Add(new RomanceCooldownEntry { Action = RomanceActionKind.Flirt });
        for (int i = 0; i < 50; i++)
        {
            relationship.History.Add(new RomanceHistoryEntry
            {
                Source = (RomanceSource)99,
                Stage = (RomanceStage)99,
                Note = "запись " + i,
            });
        }

        relationship.Normalize();
        Assert.Equal(1000, relationship.Stats.Affection);
        Assert.Equal(0, relationship.Stats.Grievance);
        Assert.Equal(1000, relationship.CompatibilityScore);
        Assert.True(relationship.Cooldowns.Count <= RomanceRelationship.MaxCooldowns);
        Assert.Single(relationship.Cooldowns, c => c.Action == RomanceActionKind.Flirt);
        Assert.True(relationship.History.Count <= RomanceRelationship.MaxHistory);
        Assert.All(relationship.History, h => Assert.Equal(RomanceSource.Action, h.Source));
    }

    [Fact]
    public void Compatibility_SameFaithAndRaceScoresHigher()
    {
        RomanceProfile first = RomanceTestKit.Profile(faith: RomanceFaithKind.Secular);
        RomanceProfile second = RomanceTestKit.Profile(faith: RomanceFaithKind.Secular);
        RomanceProfile outsider = RomanceTestKit.Profile(faith: RomanceFaithKind.Sectant);
        int same = RomanceCompatibility.Evaluate(first, second).Score;
        int mixed = RomanceCompatibility.Evaluate(first, outsider).Score;
        Assert.True(same > mixed);
        Assert.True(same >= 500);
    }

    [Fact]
    public void Compatibility_SectantOutsiderHasLowFaithFactor()
    {
        RomanceCompatibilityResult result = RomanceCompatibility.Evaluate(
            RomanceTestKit.Profile(faith: RomanceFaithKind.Sectant),
            RomanceTestKit.Profile(faith: RomanceFaithKind.Secular));
        RomanceCompatibilityFactor faith = Assert.Single(
            result.Factors, f => f.Kind == RomanceCompatibilityKind.Faith);
        RomanceCompatibilityResult same = RomanceCompatibility.Evaluate(
            RomanceTestKit.Profile(faith: RomanceFaithKind.Sectant),
            RomanceTestKit.Profile(faith: RomanceFaithKind.Sectant));
        Assert.True(faith.Score <= -600);
        Assert.True(result.Score < same.Score);
    }

    [Fact]
    public void Compatibility_XenophobiaPunishesMixedRace()
    {
        var tolerant = new NpcTraits(new[] { 50, 50, 50, 50, 50, 50, 50, 50, 10, 50 });
        var hostile = new NpcTraits(new[] { 50, 50, 50, 50, 50, 50, 50, 50, 90, 50 });
        RomanceProfile human = RomanceTestKit.Profile(raceIndex: 0, traits: tolerant);
        RomanceProfile alien = RomanceTestKit.Profile(raceIndex: 3, traits: tolerant);
        RomanceProfile alienHostile = RomanceTestKit.Profile(raceIndex: 3, traits: hostile);
        int open = RomanceCompatibility.Evaluate(human, alien).Score;
        int closed = RomanceCompatibility.Evaluate(human, alienHostile).Score;
        Assert.True(open > closed);
    }

    [Fact]
    public void Compatibility_ProfessionPairAddsFactor()
    {
        RomanceProfile pilot = RomanceTestKit.Profile(profession: RomanceProfessionKind.Pilot);
        RomanceProfile mechanic = RomanceTestKit.Profile(profession: RomanceProfessionKind.Mechanic);
        RomanceProfile soldier = RomanceTestKit.Profile(profession: RomanceProfessionKind.Soldier);
        RomanceCompatibilityFactor synergy = Assert.Single(
            RomanceCompatibility.Evaluate(pilot, mechanic).Factors,
            f => f.Kind == RomanceCompatibilityKind.Profession);
        RomanceCompatibilityFactor neutral = Assert.Single(
            RomanceCompatibility.Evaluate(pilot, soldier).Factors,
            f => f.Kind == RomanceCompatibilityKind.Profession);
        Assert.True(synergy.Score > neutral.Score);
    }

    [Fact]
    public void Compatibility_ReputationFactorReflectsStanding()
    {
        RomanceCompatibilityFactor high = Assert.Single(
            RomanceCompatibility.Evaluate(
                RomanceTestKit.Profile(reputation: 900),
                RomanceTestKit.Profile(reputation: 900)).Factors,
            f => f.Kind == RomanceCompatibilityKind.Reputation);
        RomanceCompatibilityFactor low = Assert.Single(
            RomanceCompatibility.Evaluate(
                RomanceTestKit.Profile(reputation: -900),
                RomanceTestKit.Profile(reputation: -900)).Factors,
            f => f.Kind == RomanceCompatibilityKind.Reputation);
        Assert.True(high.Score > low.Score);
    }

    [Fact]
    public void Compatibility_IsDeterministicWithStableFactorOrder()
    {
        RomanceProfile first = RomanceTestKit.Profile();
        RomanceProfile second = RomanceTestKit.Profile(name: "Тейн", seed: 88UL);
        RomanceCompatibilityResult a = RomanceCompatibility.Evaluate(first, second);
        RomanceCompatibilityResult b = RomanceCompatibility.Evaluate(first, second);
        Assert.Equal(a.Score, b.Score);
        Assert.Equal(a.Summary, b.Summary);
        Assert.Equal(
            a.Factors.Select(f => f.Kind).ToArray(),
            b.Factors.Select(f => f.Kind).ToArray());
        Assert.Equal(8, a.Factors.Count);
    }

    [Fact]
    public void Dynamics_TickBuildsAttachmentAndDecaysPassion()
    {
        RomanceRelationship relationship = RomanceTestKit.Relationship(lastTick: 1000L);
        RomanceStatDelta first = RomanceDynamics.Tick(relationship, RomanceTestKit.Profile(), 1000L);
        Assert.True(first.IsEmpty);
        int attachmentBefore = relationship.Stats.Attachment;
        int passionBefore = relationship.Stats.Passion;
        RomanceDynamics.Tick(relationship, RomanceTestKit.Profile(), 1000L + 36000L);
        Assert.True(relationship.Stats.Attachment > attachmentBefore);
        Assert.True(relationship.Stats.Passion < passionBefore);
    }

    [Fact]
    public void Dynamics_TickRaisesJealousyAfterNeglect()
    {
        RomanceRelationship relationship = RomanceTestKit.Relationship(
            stage: RomanceStage.Couple,
            jealousy: 0,
            lastTick: 1000L);
        RomanceDynamics.Tick(relationship, RomanceTestKit.Profile(jealousy: 80), 1000L + (4L * 86400L));
        Assert.True(relationship.Stats.Jealousy > 0);
    }

    [Fact]
    public void Dynamics_ConflictRaisesGrievanceAndRecordsHistory()
    {
        RomanceRelationship relationship = RomanceTestKit.Relationship(grievance: 0);
        int before = relationship.Stats.Grievance;
        RomanceDynamics.ApplyConflict(relationship, RomanceConflictKind.BrokenPromise, 80, 5000L);
        Assert.True(relationship.Stats.Grievance > before);
        Assert.Equal(1, relationship.ConflictCount);
        Assert.Contains(relationship.History, h => h.Source == RomanceSource.Conflict);
    }

    [Fact]
    public void Dynamics_BreakupSetsEstrangedAndKeepsMemory()
    {
        RomanceRelationship relationship = RomanceTestKit.Relationship(stage: RomanceStage.Couple);
        RomanceDynamics.Breakup(relationship, RomanceBreakupReason.Jealousy, 7000L);
        Assert.True(relationship.IsBrokenUp);
        Assert.False(relationship.IsMarried);
        Assert.Equal(RomanceStage.Estranged, relationship.Stage);
        Assert.Equal(7000L, relationship.BrokenUpSecond);
    }

    [Fact]
    public void Dynamics_WidowhoodSetsStageAndClearsMarriage()
    {
        RomanceRelationship relationship = RomanceTestKit.Relationship(stage: RomanceStage.Married, married: true);
        RomanceDynamics.MarkWidowed(relationship, 8000L, "память о партнёре");
        Assert.True(relationship.IsWidowed);
        Assert.False(relationship.IsMarried);
        Assert.Equal(RomanceStage.Widowed, relationship.Stage);
    }

    [Fact]
    public void Generator_IsDeterministicForSameRequest()
    {
        var request = new RomanceGenerationRequest
        {
            WorldSeed = RomanceTestKit.WorldSeed,
            ProfileSeed = 123UL,
            TargetKind = RomanceTargetKind.Npc,
        };
        RomanceProfile first = RomanceProfileGenerator.Create(request);
        RomanceProfile second = RomanceProfileGenerator.Create(request);
        Assert.Equal(first.ProfileId, second.ProfileId);
        Assert.Equal(first.Name, second.Name);
        Assert.Equal(first.Faith, second.Faith);
        Assert.Equal(first.PreferredGift, second.PreferredGift);
        Assert.Equal(first.Traits.Values, second.Traits.Values);
    }

}
