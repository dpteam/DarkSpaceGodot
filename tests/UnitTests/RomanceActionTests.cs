using System;
using System.Linq;
using DarkSpace.Core.Romance;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты действий, подарков, свиданий, писем и поручений.</summary>
public sealed class RomanceActionTests
{
    [Fact]
    public void Catalog_ContainsAllTwelveActions()
    {
        Assert.Equal(12, RomanceActionCatalog.All.Count);
        Assert.Equal(RomanceActionKind.Compliment, RomanceActionCatalog.All[0].Kind);
        Assert.Equal(RomanceActionKind.Cohabit, RomanceActionCatalog.All[11].Kind);
        Assert.All(RomanceActionCatalog.All, a => Assert.False(string.IsNullOrWhiteSpace(a.Title)));
    }

    [Fact]
    public void Flirt_RequiresAcquaintance()
    {
        RomanceRelationship relationship = RomanceTestKit.Relationship(RomanceStage.Stranger);
        RomanceActionResult result = RomanceActionEvaluator.Evaluate(new RomanceActionRequest
        {
            Relationship = relationship,
            Target = RomanceTestKit.Profile(),
            Action = RomanceActionKind.Flirt,
            Second = 1000L,
        });
        Assert.Equal(RomanceOutcome.RequirementFailed, result.Outcome);
    }

    [Fact]
    public void Compliment_IsDeterministicAndRecordsAction()
    {
        RomanceActionRequest Build() => new()
        {
            Relationship = RomanceTestKit.Relationship(RomanceStage.Acquaintance),
            Target = RomanceTestKit.Profile(),
            Action = RomanceActionKind.Compliment,
            Second = 1200L,
        };

        RomanceRelationship first = RomanceTestKit.Relationship(RomanceStage.Acquaintance);
        RomanceRelationship second = RomanceTestKit.Relationship(RomanceStage.Acquaintance);
        var firstRequest = Build();
        var secondRequest = Build();
        firstRequest = new RomanceActionRequest
        {
            Relationship = first,
            Target = firstRequest.Target,
            Action = firstRequest.Action,
            Second = firstRequest.Second,
        };
        secondRequest = new RomanceActionRequest
        {
            Relationship = second,
            Target = secondRequest.Target,
            Action = secondRequest.Action,
            Second = secondRequest.Second,
        };
        RomanceActionResult a = RomanceActionEvaluator.Evaluate(firstRequest);
        RomanceActionResult b = RomanceActionEvaluator.Evaluate(secondRequest);
        Assert.Equal(a.Outcome, b.Outcome);
        Assert.Equal(a.RollPermille, b.RollPermille);
        Assert.Equal(a.Deltas.Affection, b.Deltas.Affection);
        Assert.Equal(1, first.InteractionCount);
        Assert.Contains(first.History, h => h.Action == RomanceActionKind.Compliment);
    }

    [Fact]
    public void Compliment_OnCooldownReturnsRemaining()
    {
        RomanceRelationship relationship = RomanceTestKit.Relationship(RomanceStage.Acquaintance);
        relationship.MarkAction(RomanceActionKind.Compliment, 2000L);
        RomanceActionResult result = RomanceActionEvaluator.Evaluate(new RomanceActionRequest
        {
            Relationship = relationship,
            Target = RomanceTestKit.Profile(),
            Action = RomanceActionKind.Compliment,
            Second = 2050L,
        });
        Assert.Equal(RomanceOutcome.OnCooldown, result.Outcome);
        Assert.True(result.CooldownRemaining > 0L);
    }

    [Fact]
    public void Gift_LovedItemRaisesAffection()
    {
        RomanceRelationship relationship = RomanceTestKit.Relationship(RomanceStage.Acquaintance);
        RomanceActionResult result = RomanceActionEvaluator.Evaluate(new RomanceActionRequest
        {
            Relationship = relationship,
            Target = RomanceTestKit.Profile(gift: RomanceGiftKind.Flowers),
            Action = RomanceActionKind.Gift,
            Gift = RomanceTestKit.Item(RomanceGiftKind.Flowers, value: 100, quality: 80),
            Second = 1000L,
        });
        Assert.Equal(RomanceOutcome.Success, result.Outcome);
        Assert.NotNull(result.Gift);
        Assert.Equal(RomanceGiftTaste.Loves, result.Gift!.Taste);
        Assert.True(relationship.Stats.Affection > 100);
        Assert.Equal(1, relationship.GiftCount);
    }

    [Fact]
    public void Gift_HatedCheapHandmadeCraftIsRefused()
    {
        var greedy = new DarkSpace.Core.Npc.NpcTraits(new[] { 50, 50, 90, 50, 50, 50, 50, 50, 50, 50 });
        RomanceRelationship relationship = RomanceTestKit.Relationship(RomanceStage.Acquaintance);
        RomanceGiftResult result = RomanceGifts.Evaluate(new RomanceGiftRequest
        {
            Relationship = relationship,
            Target = RomanceTestKit.Profile(
                culture: RomanceCultureKind.Corporate,
                gift: RomanceGiftKind.Flowers,
                traits: greedy),
            Item = RomanceTestKit.Item(RomanceGiftKind.Craft, value: 10, quality: 50),
            Second = 1000L,
        });
        Assert.Equal(RomanceGiftTaste.Hates, result.Taste);
        Assert.False(result.Accepted);
        Assert.True(result.Deltas.Grievance > 0);
    }

    [Fact]
    public void Gift_RepeatedItemDiminishes()
    {
        RomanceRelationship relationship = RomanceTestKit.Relationship(RomanceStage.Acquaintance);
        RomanceProfile target = RomanceTestKit.Profile();
        RomanceGiftResult first = RomanceGifts.Evaluate(new RomanceGiftRequest
        {
            Relationship = relationship,
            Target = target,
            Item = RomanceTestKit.Item(RomanceGiftKind.Flowers),
            Second = 1000L,
        });
        RomanceGiftResult second = RomanceGifts.Evaluate(new RomanceGiftRequest
        {
            Relationship = relationship,
            Target = target,
            Item = RomanceTestKit.Item(RomanceGiftKind.Flowers),
            Second = 1100L,
        });
        RomanceGiftResult third = RomanceGifts.Evaluate(new RomanceGiftRequest
        {
            Relationship = relationship,
            Target = target,
            Item = RomanceTestKit.Item(RomanceGiftKind.Flowers),
            Second = 1200L,
        });
        Assert.False(first.Diminished);
        Assert.True(third.Diminished);
        Assert.True(third.Deltas.Affection < first.Deltas.Affection);
        Assert.True(second.Deltas.Affection <= first.Deltas.Affection);
    }

    [Fact]
    public void Date_GoodVenueAndActivitySucceed()
    {
        RomanceRelationship relationship = RomanceTestKit.Relationship(RomanceStage.Flirting);
        RomanceProfile target = RomanceTestKit.Profile(
            venue: RomanceVenueKind.Planet,
            activity: RomanceActivityKind.Stargazing);
        RomanceDateResult result = RomanceDates.Evaluate(new RomanceDateRequest
        {
            Relationship = relationship,
            Target = target,
            Venue = RomanceVenueKind.Planet,
            Activity = RomanceActivityKind.Stargazing,
            Second = 5000L,
            Budget = 1000,
            Weather = RomanceWeather.Clear,
        });
        Assert.Equal(RomanceOutcome.Success, result.Outcome);
        Assert.True(result.Quality >= 650);
        Assert.Equal(1, relationship.DateCount);
        Assert.True(result.Deltas.Affection > 0);
    }

    [Fact]
    public void Date_BadFaithAndMismatchFails()
    {
        RomanceRelationship relationship = RomanceTestKit.Relationship(RomanceStage.Dating);
        RomanceDateResult result = RomanceDates.Evaluate(new RomanceDateRequest
        {
            Relationship = relationship,
            Target = RomanceTestKit.Profile(
                faith: RomanceFaithKind.Raider,
                venue: RomanceVenueKind.Bar,
                activity: RomanceActivityKind.Conversation),
            Venue = RomanceVenueKind.Temple,
            Activity = RomanceActivityKind.Dance,
            Second = 5000L,
            Budget = 0,
            Weather = RomanceWeather.Storm,
        });
        Assert.Equal(RomanceOutcome.Rejected, result.Outcome);
        Assert.True(result.Deltas.Grievance > 0);
        Assert.Contains(RomanceRiskKind.ReligiousOffense, result.Risks);
    }

    [Fact]
    public void Kiss_RequiresDatingStage()
    {
        RomanceRelationship relationship = RomanceTestKit.Relationship(RomanceStage.Flirting);
        RomanceActionResult result = RomanceActionEvaluator.Evaluate(new RomanceActionRequest
        {
            Relationship = relationship,
            Target = RomanceTestKit.Profile(),
            Action = RomanceActionKind.Kiss,
            Second = 1000L,
        });
        Assert.Equal(RomanceOutcome.RequirementFailed, result.Outcome);
    }

    [Fact]
    public void Propose_RequiresCoupleStage()
    {
        RomanceRelationship relationship = RomanceTestKit.Relationship(RomanceStage.Dating);
        RomanceActionResult result = RomanceActionEvaluator.Evaluate(new RomanceActionRequest
        {
            Relationship = relationship,
            Target = RomanceTestKit.Profile(),
            Action = RomanceActionKind.Propose,
            Second = 1000L,
        });
        Assert.Equal(RomanceOutcome.RequirementFailed, result.Outcome);
    }

    [Fact]
    public void Propose_SuccessLeadsToBetrothal()
    {
        RomanceActionResult? success = null;
        RomanceRelationship? accepted = null;
        for (long second = 1000L; second < 1500L; second++)
        {
            RomanceRelationship relationship = RomanceTestKit.Relationship(
                RomanceStage.Couple,
                compatibility: 1000,
                lastTick: 1000L);
            RomanceActionResult result = RomanceActionEvaluator.Evaluate(new RomanceActionRequest
            {
                Relationship = relationship,
                Target = RomanceTestKit.Profile(),
                Action = RomanceActionKind.Propose,
                Second = second,
            });
            if (result.Outcome == RomanceOutcome.Success)
            {
                success = result;
                accepted = relationship;
                break;
            }
        }

        Assert.NotNull(success);
        Assert.NotNull(accepted);
        Assert.True(accepted!.IsBetrothed);
        Assert.Equal(RomanceStage.Betrothed, accepted.Stage);
    }

    [Fact]
    public void Propose_RefusalRaisesGrievance()
    {
        RomanceActionResult? refusal = null;
        RomanceRelationship? rejected = null;
        for (long second = 1000L; second < 2000L; second++)
        {
            RomanceRelationship relationship = RomanceTestKit.Relationship(
                RomanceStage.Couple,
                compatibility: 0,
                lastTick: 1000L);
            RomanceActionResult result = RomanceActionEvaluator.Evaluate(new RomanceActionRequest
            {
                Relationship = relationship,
                Target = RomanceTestKit.Profile(),
                Action = RomanceActionKind.Propose,
                Second = second,
                HasOtherPartner = true,
            });
            if (result.Outcome == RomanceOutcome.Rejected)
            {
                refusal = result;
                rejected = relationship;
                break;
            }
        }

        Assert.NotNull(refusal);
        Assert.NotNull(rejected);
        Assert.False(rejected!.IsBetrothed);
        Assert.True(rejected.Stats.Grievance > 0);
    }

    [Fact]
    public void Breakup_AlwaysSucceedsAndEndsRelationship()
    {
        RomanceRelationship relationship = RomanceTestKit.Relationship(RomanceStage.Couple);
        RomanceActionResult result = RomanceActionEvaluator.Evaluate(new RomanceActionRequest
        {
            Relationship = relationship,
            Target = RomanceTestKit.Profile(),
            Action = RomanceActionKind.Breakup,
            Second = 9000L,
        });
        Assert.Equal(RomanceOutcome.Success, result.Outcome);
        Assert.True(relationship.IsBrokenUp);
        Assert.Equal(RomanceStage.Estranged, relationship.Stage);
    }

    [Fact]
    public void Apology_RestoresFromMinorGrievance()
    {
        RomanceRelationship? restored = null;
        for (long second = 1000L; second < 1800L; second++)
        {
            RomanceRelationship relationship = RomanceTestKit.Relationship(
                RomanceStage.Estranged,
                grievance: 300,
                broken: true,
                compatibility: 900);
            RomanceActionResult result = RomanceActionEvaluator.Evaluate(new RomanceActionRequest
            {
                Relationship = relationship,
                Target = RomanceTestKit.Profile(),
                Action = RomanceActionKind.Apology,
                Second = second,
            });
            if (result.Outcome == RomanceOutcome.Success)
            {
                restored = relationship;
                break;
            }
        }

        Assert.NotNull(restored);
        Assert.False(restored!.IsBrokenUp);
        Assert.NotEqual(RomanceStage.Estranged, restored.Stage);
        Assert.True(restored.Stats.Grievance <= 100);
    }

    [Fact]
    public void Letter_IsSafeDeterministicAndMarked()
    {
        RomanceRelationship relationship = RomanceTestKit.Relationship(RomanceStage.Flirting);
        RomanceLetter letter = RomanceLetterWriter.Write(new RomanceLetterRequest
        {
            Relationship = relationship,
            Target = RomanceTestKit.Profile(faith: RomanceFaithKind.Keeper),
            Kind = RomanceLetterKind.LoveLetter,
            SenderName = "Иван",
            Second = 1500L,
        });
        Assert.False(string.IsNullOrWhiteSpace(letter.Body));
        Assert.True(letter.Body.Length <= RomanceJson.MaxTextLength);
        Assert.Contains("Иван", letter.Body, StringComparison.Ordinal);
        Assert.Equal(RomanceLetterTone.Formal, letter.Tone);
        Assert.Contains(relationship.History, h => h.Action == RomanceActionKind.Letter);
    }

    [Fact]
    public void Quest_IsDeterministicAndCompletesWithReward()
    {
        RomanceProfile target = RomanceTestKit.Profile(faith: RomanceFaithKind.ArchitectOrthodox);
        RomanceRelationship relationship = RomanceTestKit.Relationship(RomanceStage.Couple);
        RomanceQuest first = RomanceQuestService.Create(target, relationship, 2000L);
        RomanceQuest second = RomanceQuestService.Create(target, relationship, 2000L);
        Assert.Equal(first.Kind, second.Kind);
        Assert.Equal(first.Seed, second.Seed);
        Assert.Equal(RomanceQuestKind.Blessing, first.Kind);
        Assert.True(RomanceQuestService.Advance(first, 100));
        Assert.True(first.IsComplete);
        int before = relationship.Stats.Trust;
        RomanceQuestResult result = RomanceQuestService.Complete(first, relationship, 2100L);
        Assert.True(result.Completed);
        Assert.True(relationship.Stats.Trust >= before);
    }

    [Fact]
    public void DateAction_UsesSameRelationshipAndIncrementsDates()
    {
        RomanceRelationship relationship = RomanceTestKit.Relationship(RomanceStage.Flirting);
        RomanceProfile target = RomanceTestKit.Profile(
            venue: RomanceVenueKind.Planet,
            activity: RomanceActivityKind.Stargazing);
        RomanceActionResult result = RomanceActionEvaluator.Evaluate(new RomanceActionRequest
        {
            Relationship = relationship,
            Target = target,
            Action = RomanceActionKind.Date,
            Second = 3000L,
            Date = new RomanceDateRequest
            {
                Target = target,
                Venue = RomanceVenueKind.Planet,
                Activity = RomanceActivityKind.Stargazing,
                Second = 3000L,
                Budget = 800,
                Weather = RomanceWeather.Clear,
            },
        });
        Assert.Equal(RomanceOutcome.Success, result.Outcome);
        Assert.NotNull(result.Date);
        Assert.Equal(1, relationship.DateCount);
        Assert.Equal(RomanceActionKind.Date, relationship.History[^1].Action);
    }
}
