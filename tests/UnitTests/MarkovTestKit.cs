using System;
using System.Text;
using DarkSpace.Core.Factions;
using DarkSpace.Core.MarkovReasoning;
using DarkSpace.Core.Npc;

namespace DarkSpace.Tests.Unit;

/// <summary>Общие контексты, корпуса и участники для тестов мыслей и разговоров NPC.</summary>
internal static class MarkovTestKit
{
    public const ulong WorldSeed = 0x51A7B33DUL;

    public static MarkovSpeakerContext Context(
        ulong speakerSeed = 11UL,
        NpcArchetype archetype = NpcArchetype.Dockworker,
        FactionId faction = FactionId.FreeTradersGuild,
        int raceIndex = 0,
        int cultureId = 0,
        int religionId = 0,
        NpcMood mood = NpcMood.Calm,
        int moodIntensity = 50,
        int aggression = 50,
        int curiosity = 50,
        int greed = 50,
        int piety = 50,
        int discipline = 50,
        int humor = 50,
        int loyalty = 50,
        int caution = 50,
        int xenophobia = 50,
        int ambition = 50,
        int languageId = 0,
        string languageTag = "ru",
        SettlementKind settlement = SettlementKind.OrbitalStation,
        MarkovCorpusStyle? forcedStyle = null,
        ulong worldSeed = WorldSeed)
        => new()
        {
            WorldSeed = worldSeed,
            SpeakerSeed = speakerSeed,
            RaceIndex = raceIndex,
            RaceName = raceIndex == 0 ? "люди" : "чужие-" + raceIndex,
            Faction = faction,
            CultureId = cultureId,
            ReligionId = religionId,
            Archetype = archetype,
            Traits = new NpcTraits(new[]
            {
                aggression, curiosity, greed, piety, discipline, humor, loyalty, caution, xenophobia, ambition,
            }),
            Mood = mood,
            MoodIntensity = moodIntensity,
            Settlement = settlement,
            LanguageId = languageId,
            LanguageTag = languageTag,
            ForcedStyle = forcedStyle,
        };

    public static MarkovCorpusLibrary Library(
        ulong speakerSeed = 11UL,
        NpcArchetype archetype = NpcArchetype.Dockworker,
        int raceIndex = 0,
        int cultureId = 0,
        NpcMood mood = NpcMood.Calm,
        int aggression = 50,
        int piety = 50,
        int greed = 50,
        int humor = 50,
        int curiosity = 50,
        int caution = 50,
        int xenophobia = 50,
        MarkovCorpusLimits? limits = null,
        ulong worldSeed = WorldSeed)
        => MarkovCorpusLibrary.Build(
            Context(
                speakerSeed: speakerSeed,
                archetype: archetype,
                raceIndex: raceIndex,
                cultureId: cultureId,
                mood: mood,
                aggression: aggression,
                piety: piety,
                greed: greed,
                humor: humor,
                curiosity: curiosity,
                caution: caution,
                xenophobia: xenophobia,
                worldSeed: worldSeed),
            limits);

    public static ConversationParticipant Participant(
        ulong npcId,
        ulong speakerSeed = 11UL,
        NpcArchetype archetype = NpcArchetype.Dockworker,
        FactionId faction = FactionId.FreeTradersGuild,
        int raceIndex = 0,
        int religionId = 0,
        int languageId = 0,
        string languageTag = "ru",
        bool translator = false,
        int relation = 0,
        int talkativeness = 500,
        NpcMood mood = NpcMood.Calm,
        int xenophobia = 50)
        => new()
        {
            NpcId = npcId,
            Context = Context(
                speakerSeed: speakerSeed,
                archetype: archetype,
                faction: faction,
                raceIndex: raceIndex,
                religionId: religionId,
                languageId: languageId,
                languageTag: languageTag,
                mood: mood,
                xenophobia: xenophobia),
            Translator = translator,
            RelationToOthers = relation,
            Talkativeness = talkativeness,
        };

    public static string Dump(MarkovCorpusLibrary library)
    {
        var builder = new StringBuilder();
        for (int i = 0; i < library.Corpora.Count; i++)
        {
            MarkovCorpus corpus = library.Corpora[i];
            builder.Append((int)corpus.Kind).Append(':').Append((int)corpus.Style).Append('[');
            for (int p = 0; p < corpus.Phrases.Count; p++)
            {
                if (p > 0)
                {
                    builder.Append('|');
                }

                builder.Append(corpus.Phrases[p].Text);
            }

            builder.AppendLine("]");
        }

        return builder.ToString();
    }
}