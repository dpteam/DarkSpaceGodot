using System;
using System.Collections.Generic;
using DarkSpace.Core.Factions;
using DarkSpace.Core.MarkovReasoning;
using DarkSpace.Core.Npc;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты совместимости NPC, разговоров, тем и эффектов.</summary>
public sealed class MarkovConversationTests
{
    private static ConversationRequest Request(params ConversationParticipant[] participants)
        => new()
        {
            WorldSeed = MarkovTestKit.WorldSeed,
            Second = 300,
            Participants = new List<ConversationParticipant>(participants),
            MaxTurns = 6,
        };

    private static List<MarkovCorpusLibrary> LibrariesFor(ConversationRequest request)
    {
        var libraries = new List<MarkovCorpusLibrary>(request.Participants.Count);
        foreach (ConversationParticipant participant in request.Participants)
        {
            libraries.Add(MarkovCorpusLibrary.Build(participant.Context));
        }

        return libraries;
    }

    [Fact]
    public void Compatibility_PrefersSameFactionRaceAndLanguage()
    {
        ConversationParticipant a = MarkovTestKit.Participant(1UL, speakerSeed: 11UL);
        ConversationParticipant b = MarkovTestKit.Participant(2UL, speakerSeed: 12UL);
        CompatibilityResult result = ConversationCompatibility.Compute(a, b);
        Assert.True(result.Understood);
        Assert.True(result.Score >= 700, $"Счёт {result.Score} слишком низок.");
        Assert.True(result.IsCompatible);
        Assert.NotEmpty(result.Factors);
    }

    [Fact]
    public void Compatibility_WithoutCommonLanguageIsLower()
    {
        ConversationParticipant a = MarkovTestKit.Participant(1UL, languageId: 0, languageTag: "ru");
        ConversationParticipant b = MarkovTestKit.Participant(2UL, languageId: 9, languageTag: "xeno-9");
        CompatibilityResult result = ConversationCompatibility.Compute(a, b);
        Assert.False(result.Understood);
        Assert.True(result.Score < 500);
    }

    [Fact]
    public void Compatibility_TranslatorRestoresUnderstandingWithoutFullScore()
    {
        ConversationParticipant a = MarkovTestKit.Participant(1UL, languageId: 0, languageTag: "ru");
        ConversationParticipant b = MarkovTestKit.Participant(2UL, languageId: 9, languageTag: "xeno-9", translator: true);
        CompatibilityResult translated = ConversationCompatibility.Compute(a, b);
        Assert.False(translated.Understood);
        Assert.True(translated.Score > 420);
        Assert.True(translated.Score < 700);
    }

    [Fact]
    public void Compatibility_ClampsScoreAndIncludesFactors()
    {
        ConversationParticipant a = MarkovTestKit.Participant(
            1UL,
            archetype: NpcArchetype.Guard,
            faction: FactionId.EmpireOfDawn,
            raceIndex: 1,
            xenophobia: 100,
            relation: -1000);
        ConversationParticipant b = MarkovTestKit.Participant(
            2UL,
            archetype: NpcArchetype.Pirate,
            faction: FactionId.RustRaiders,
            raceIndex: 2,
            xenophobia: 100,
            relation: -1000);
        CompatibilityResult result = ConversationCompatibility.Compute(a, b);
        Assert.InRange(result.Score, 0, 1000);
        Assert.NotEmpty(result.Factors);
        Assert.True(result.IsConflict);
    }

    [Fact]
    public void Compatibility_MoodPairsBehaveAsExpected()
    {
        Assert.True(
            ConversationCompatibility.MoodDelta(NpcMood.Cheerful, NpcMood.Cheerful)
            > ConversationCompatibility.MoodDelta(NpcMood.Cheerful, NpcMood.Grieving));
        Assert.True(
            ConversationCompatibility.MoodDelta(NpcMood.Angry, NpcMood.Afraid)
            < ConversationCompatibility.MoodDelta(NpcMood.Calm, NpcMood.Calm));
        Assert.True(ConversationCompatibility.ArchetypeDelta(NpcArchetype.Guard, NpcArchetype.Pirate) < 0);
    }

    [Fact]
    public void Run_IsDeterministic()
    {
        ConversationRequest request = Request(
            MarkovTestKit.Participant(1UL, speakerSeed: 11UL, relation: 200),
            MarkovTestKit.Participant(2UL, speakerSeed: 12UL, relation: 200));
        List<MarkovCorpusLibrary> libraries = LibrariesFor(request);
        ConversationResult first = NpcConversation.Run(request, libraries);
        ConversationResult second = NpcConversation.Run(request, libraries);
        Assert.Equal(first.Compatibility, second.Compatibility);
        Assert.Equal(first.Outcome, second.Outcome);
        Assert.Equal(first.Topic, second.Topic);
        Assert.Equal(first.Turns.Count, second.Turns.Count);
        for (int i = 0; i < first.Turns.Count; i++)
        {
            Assert.Equal(first.Turns[i].SpeakerIndex, second.Turns[i].SpeakerIndex);
            Assert.Equal(first.Turns[i].Text, second.Turns[i].Text);
        }
    }

    [Fact]
    public void Run_RespectsTurnLimitsAlternationAndNoRepeats()
    {
        ConversationRequest request = Request(
            MarkovTestKit.Participant(1UL, speakerSeed: 11UL),
            MarkovTestKit.Participant(2UL, speakerSeed: 12UL));
        ConversationResult result = NpcConversation.Run(request, LibrariesFor(request));
        Assert.InRange(result.Turns.Count, 2, 6);
        for (int i = 0; i < result.Turns.Count; i++)
        {
            Assert.Equal(i % 2, result.Turns[i].SpeakerIndex);
            Assert.True(MarkovText.HasLetters(result.Turns[i].Text));
            char last = result.Turns[i].Text[^1];
            Assert.True(last is '.' or '!' or '?' or '…');
            if (i > 0)
            {
                Assert.NotEqual(
                    MarkovText.Key(result.Turns[i - 1].Text),
                    MarkovText.Key(result.Turns[i].Text));
            }
        }
    }

    [Fact]
    public void Run_RumorTopicProducesRumorAndNewsEffects()
    {
        ConversationRequest request = Request(
            MarkovTestKit.Participant(1UL, speakerSeed: 11UL, relation: 300),
            MarkovTestKit.Participant(2UL, speakerSeed: 12UL, relation: 300));
        request.Topic = ConversationTopic.Rumor;
        ConversationResult result = NpcConversation.Run(request, LibrariesFor(request));
        Assert.Equal(ConversationTopic.Rumor, result.Topic);
        Assert.Contains(result.Effects, effect => effect.Kind == ConversationEffectKind.RumorSpread);
        Assert.Contains(result.Effects, effect => effect.Kind == ConversationEffectKind.NewsShare);
        Assert.Contains(result.Effects, effect => effect.Kind == ConversationEffectKind.ALifeSignal);
    }

    [Fact]
    public void Run_TradeTopicProducesTradeIntentAndOutcome()
    {
        ConversationRequest request = Request(
            MarkovTestKit.Participant(1UL, speakerSeed: 11UL, relation: 300, archetype: NpcArchetype.Trader),
            MarkovTestKit.Participant(2UL, speakerSeed: 12UL, relation: 300, archetype: NpcArchetype.Trader));
        request.Topic = ConversationTopic.Trade;
        ConversationResult result = NpcConversation.Run(request, LibrariesFor(request));
        Assert.Equal(ConversationOutcome.TradeAgreed, result.Outcome);
        Assert.Contains(result.Effects, effect => effect.Kind == ConversationEffectKind.TradeIntent);
    }

    [Fact]
    public void Run_LanguageHandlingCoversNoLanguageAndTranslator()
    {
        ConversationRequest without = Request(
            MarkovTestKit.Participant(1UL, languageId: 0, languageTag: "ru"),
            MarkovTestKit.Participant(2UL, languageId: 9, languageTag: "xeno-9"));
        ConversationResult noLanguage = NpcConversation.Run(without, LibrariesFor(without));
        Assert.False(noLanguage.Understood);
        Assert.Equal(ConversationOutcome.Awkward, noLanguage.Outcome);
        Assert.All(noLanguage.Turns, turn =>
        {
            Assert.False(turn.Understood);
            Assert.Null(turn.Translation);
        });

        ConversationRequest translatedRequest = Request(
            MarkovTestKit.Participant(1UL, languageId: 0, languageTag: "ru"),
            MarkovTestKit.Participant(2UL, languageId: 9, languageTag: "xeno-9", translator: true));
        ConversationResult translated = NpcConversation.Run(translatedRequest, LibrariesFor(translatedRequest));
        Assert.False(translated.Understood);
        Assert.NotEqual(ConversationOutcome.Awkward, translated.Outcome);
        Assert.All(translated.Turns, turn =>
        {
            Assert.True(turn.Understood);
            Assert.False(string.IsNullOrWhiteSpace(turn.Translation));
        });
    }

    [Fact]
    public void Run_NoConflictFlagAvoidsHostileOutcome()
    {
        ConversationParticipant a = MarkovTestKit.Participant(
            1UL,
            archetype: NpcArchetype.Guard,
            faction: FactionId.EmpireOfDawn,
            raceIndex: 1,
            religionId: 1,
            xenophobia: 100,
            relation: -1000);
        ConversationParticipant b = MarkovTestKit.Participant(
            2UL,
            archetype: NpcArchetype.Pirate,
            faction: FactionId.RustRaiders,
            raceIndex: 2,
            religionId: 2,
            xenophobia: 100,
            relation: -1000);
        ConversationRequest hostileRequest = Request(a, b);
        ConversationResult hostile = NpcConversation.Run(hostileRequest, LibrariesFor(hostileRequest));
        Assert.Equal(ConversationOutcome.Hostile, hostile.Outcome);

        ConversationRequest calmRequest = Request(a.Clone(), b.Clone());
        calmRequest.ConflictAllowed = false;
        ConversationResult calm = NpcConversation.Run(calmRequest, LibrariesFor(calmRequest));
        Assert.NotEqual(ConversationOutcome.Hostile, calm.Outcome);
        Assert.True(calm.Compatibility >= ConversationCompatibility.ConflictThreshold);
    }

    [Fact]
    public void Run_SupportsThreeParticipants()
    {
        ConversationRequest request = Request(
            MarkovTestKit.Participant(1UL, speakerSeed: 11UL),
            MarkovTestKit.Participant(2UL, speakerSeed: 12UL),
            MarkovTestKit.Participant(3UL, speakerSeed: 13UL));
        ConversationResult result = NpcConversation.Run(request, LibrariesFor(request));
        Assert.True(result.Turns.Count >= 2);
        for (int i = 0; i < result.Turns.Count; i++)
        {
            Assert.InRange(result.Turns[i].SpeakerIndex, 0, 2);
            if (i > 0)
            {
                Assert.NotEqual(result.Turns[i - 1].SpeakerIndex, result.Turns[i].SpeakerIndex);
            }
        }
    }

    [Fact]
    public void Run_RejectsTooFewParticipantsAndMissingLibraries()
    {
        ConversationRequest single = Request(MarkovTestKit.Participant(1UL));
        Assert.Throws<ArgumentException>(() => NpcConversation.Run(single, LibrariesFor(single)));

        ConversationRequest pair = Request(
            MarkovTestKit.Participant(1UL),
            MarkovTestKit.Participant(2UL));
        var oneLibrary = new List<MarkovCorpusLibrary> { MarkovCorpusLibrary.Build(MarkovTestKit.Context()) };
        Assert.Throws<ArgumentException>(() => NpcConversation.Run(pair, oneLibrary));
    }
}