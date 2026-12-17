using System;
using System.Collections.Generic;
using DarkSpace.Core.MarkovReasoning;
using DarkSpace.Core.Npc;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты генерации, эволюции и нормализации корпусов мыслей.</summary>
public sealed class MarkovCorpusTests
{
    [Fact]
    public void Build_IsDeterministicForSameContext()
    {
        MarkovCorpusLibrary first = MarkovTestKit.Library(cultureId: 2, archetype: NpcArchetype.Trader);
        MarkovCorpusLibrary second = MarkovTestKit.Library(cultureId: 2, archetype: NpcArchetype.Trader);
        Assert.Equal(MarkovTestKit.Dump(first), MarkovTestKit.Dump(second));
        Assert.True(first.TotalPhrases > 10);
    }

    [Fact]
    public void Build_ChangesWithRaceCultureAndPersonality()
    {
        string human = MarkovTestKit.Dump(MarkovTestKit.Library(raceIndex: 0, cultureId: 0));
        string alien = MarkovTestKit.Dump(MarkovTestKit.Library(raceIndex: 7, cultureId: 3));
        string angry = MarkovTestKit.Dump(MarkovTestKit.Library(aggression: 90, piety: 95));
        Assert.NotEqual(human, alien);
        Assert.NotEqual(human, angry);
    }

    [Fact]
    public void Build_ProducesUniqueQualityPhrasesForEveryKind()
    {
        MarkovCorpusLibrary library = MarkovTestKit.Library(curiosity: 80, piety: 80, aggression: 70);
        Assert.NotEmpty(library.Corpora);
        foreach (MarkovCorpus corpus in library.Corpora)
        {
            Assert.True(corpus.Count >= 4, $"Корпус {corpus.Kind} слишком мал: {corpus.Count}.");
            var keys = new HashSet<string>(StringComparer.Ordinal);
            foreach (MarkovPhrase phrase in corpus.Phrases)
            {
                Assert.True(MarkovText.HasLetters(phrase.Text), $"Фраза без букв: {phrase.Text}");
                Assert.True(
                    phrase.Text.EndsWith('.') || phrase.Text.EndsWith('!') || phrase.Text.EndsWith('?') || phrase.Text.EndsWith('…'),
                    $"Фраза без конца: {phrase.Text}");
                MarkovTextQuality quality = MarkovText.Evaluate(phrase.Text);
                Assert.True(quality.Score >= 600, $"Слабая фраза ({quality.Score}): {phrase.Text}");
                Assert.True(keys.Add(MarkovText.Key(phrase.Text)), $"Дубликат: {phrase.Text}");
            }
        }
    }

    [Fact]
    public void Build_RespectsKindAndPhraseLimits()
    {
        var limits = new MarkovCorpusLimits { MaxKinds = 3, MaxPhrasesPerKind = 6, MinPhrasesPerKind = 3 };
        MarkovCorpusLibrary library = MarkovTestKit.Library(limits: limits);
        Assert.True(library.Corpora.Count <= 3);
        foreach (MarkovCorpus corpus in library.Corpora)
        {
            Assert.True(corpus.Count <= 6);
        }
    }

    [Fact]
    public void Build_StyleMatchesArchetypeAndForcedStyle()
    {
        var expectations = new (NpcArchetype Archetype, MarkovCorpusStyle Style)[]
        {
            (NpcArchetype.Priest, MarkovCorpusStyle.Prophetic),
            (NpcArchetype.Guard, MarkovCorpusStyle.Military),
            (NpcArchetype.Engineer, MarkovCorpusStyle.Technical),
            (NpcArchetype.Pirate, MarkovCorpusStyle.Slangy),
            (NpcArchetype.Trader, MarkovCorpusStyle.Formal),
        };
        foreach ((NpcArchetype archetype, MarkovCorpusStyle expected) in expectations)
        {
            MarkovCorpusLibrary library = MarkovTestKit.Library(archetype: archetype);
            Assert.Equal(expected, library.DefaultStyle);
            Assert.All(library.Corpora, corpus => Assert.Equal(expected, corpus.Style));
        }

        MarkovSpeakerContext forced = MarkovTestKit.Context(
            archetype: NpcArchetype.Priest,
            forcedStyle: MarkovCorpusStyle.Plain);
        Assert.Equal(MarkovCorpusStyle.Plain, MarkovCorpusLibrary.Build(forced).DefaultStyle);
    }

    [Fact]
    public void PreferredKinds_KeepBaseKindsAndHaveNoDuplicates()
    {
        IReadOnlyList<MarkovThoughtKind> kinds = MarkovTestKit.Context().PreferredKinds();
        Assert.Contains(MarkovThoughtKind.Everyday, kinds);
        Assert.Contains(MarkovThoughtKind.Work, kinds);
        Assert.Contains(MarkovThoughtKind.Rumor, kinds);
        var seen = new HashSet<MarkovThoughtKind>();
        foreach (MarkovThoughtKind kind in kinds)
        {
            Assert.True(seen.Add(kind), $"Дубликат типа мысли: {kind}");
        }
    }

    [Fact]
    public void Mood_AddsExpectedThoughtKind()
    {
        var expectations = new (NpcMood Mood, MarkovThoughtKind Kind)[]
        {
            (NpcMood.Angry, MarkovThoughtKind.Aggression),
            (NpcMood.Afraid, MarkovThoughtKind.Fear),
            (NpcMood.Grieving, MarkovThoughtKind.Grief),
            (NpcMood.Awed, MarkovThoughtKind.Faith),
        };
        foreach ((NpcMood mood, MarkovThoughtKind expected) in expectations)
        {
            MarkovSpeakerContext context = MarkovTestKit.Context(mood: mood, moodIntensity: 90);
            Assert.Equal(expected, context.MoodKind);
            Assert.Contains(expected, context.PreferredKinds());
        }
    }

    [Fact]
    public void Evolve_IsDeterministicAndAddsPhrases()
    {
        MarkovCorpusLibrary first = MarkovTestKit.Library();
        MarkovCorpusLibrary second = MarkovTestKit.Library();
        var request = new MarkovEvolutionRequest
        {
            WorldSeed = MarkovTestKit.WorldSeed,
            Second = 500,
            Source = MarkovOrigin.War,
            EventTag = "блокада",
            Intensity = 900,
        };
        int firstAdded = first.Evolve(request);
        int secondAdded = second.Evolve(request);
        Assert.True(firstAdded > 0);
        Assert.Equal(firstAdded, secondAdded);
        Assert.Equal(MarkovTestKit.Dump(first), MarkovTestKit.Dump(second));
    }

    [Fact]
    public void Evolve_RespectsLimitAndSanitizesEventTag()
    {
        var limits = new MarkovCorpusLimits
        {
            MaxKinds = 6,
            MaxPhrasesPerKind = 8,
            MinPhrasesPerKind = 3,
        };
        MarkovCorpusLibrary library = MarkovTestKit.Library(limits: limits);
        for (int i = 0; i < 12; i++)
        {
            library.Evolve(new MarkovEvolutionRequest
            {
                WorldSeed = MarkovTestKit.WorldSeed,
                Second = 100 + i,
                Source = MarkovOrigin.News,
                EventTag = "<script>война",
                Intensity = 1000,
                TargetKind = MarkovThoughtKind.News,
            }, limits);
        }

        MarkovCorpus? news = library.Find(MarkovThoughtKind.News);
        Assert.NotNull(news);
        Assert.True(news!.Count <= 8);
        Assert.Equal("scriptвойна", MarkovLexicon.SanitizeTag("<script>война"));
        Assert.Equal(string.Empty, MarkovLexicon.SanitizeTag("   "));
        foreach (MarkovPhrase phrase in news.Phrases)
        {
            Assert.DoesNotContain('<', phrase.Text);
            Assert.DoesNotContain('>', phrase.Text);
        }
    }

    [Fact]
    public void Learn_AddsDeduplicatesAndRejectsGarbage()
    {
        MarkovCorpusLibrary library = MarkovTestKit.Library();
        Assert.True(library.Learn("Новая фраза про блокаду у шлюза.", MarkovThoughtKind.News, 10));
        Assert.False(library.Learn("Новая фраза про блокаду у шлюза.", MarkovThoughtKind.News, 20));
        Assert.False(library.Learn("!!!", MarkovThoughtKind.News, 30));
        Assert.False(library.Learn(string.Empty, MarkovThoughtKind.News, 40));
        MarkovCorpus? news = library.Find(MarkovThoughtKind.News);
        Assert.NotNull(news);
        Assert.Contains(news!.Phrases, phrase => phrase.Text.Contains("блокаду", StringComparison.Ordinal));
    }

    [Fact]
    public void Corpus_TrimAndNormalizeDropBrokenData()
    {
        var corpus = new MarkovCorpus { Kind = MarkovThoughtKind.Everyday };
        corpus.AddPhrase("Слабая фраза про смену.", 1, MarkovOrigin.Seed, weight: 10);
        corpus.AddPhrase("Средняя фраза про паёк.", 2, MarkovOrigin.Seed, weight: 50);
        corpus.AddPhrase("Сильная фраза про очередь.", 3, MarkovOrigin.Seed, weight: 90);
        corpus.Trim(2, 1);
        Assert.Equal(2, corpus.Count);
        Assert.DoesNotContain(corpus.Phrases, phrase => phrase.Text.Contains("Слабая", StringComparison.Ordinal));

        corpus.Phrases.Add(new MarkovPhrase { Text = "!!!", Weight = 500 });
        corpus.Phrases.Add(new MarkovPhrase { Text = "Средняя фраза про паёк.", Weight = 500 });
        corpus.Normalize(3, 40);
        Assert.True(corpus.Count <= 3);
        Assert.All(corpus.Phrases, phrase => Assert.True(MarkovText.HasLetters(phrase.Text)));
    }

    [Fact]
    public void KindsFor_MapsEventOrigins()
    {
        Assert.Contains(MarkovThoughtKind.News, MarkovCorpusLibrary.KindsFor(MarkovOrigin.News));
        Assert.Contains(MarkovThoughtKind.War, MarkovCorpusLibrary.KindsFor(MarkovOrigin.War));
        Assert.Contains(MarkovThoughtKind.Faith, MarkovCorpusLibrary.KindsFor(MarkovOrigin.Religion));
        Assert.Contains(MarkovThoughtKind.Gossip, MarkovCorpusLibrary.KindsFor(MarkovOrigin.Conversation));
        Assert.Contains(MarkovThoughtKind.Trade, MarkovCorpusLibrary.KindsFor(MarkovOrigin.Market));
        Assert.Contains(MarkovThoughtKind.Joy, MarkovCorpusLibrary.KindsFor(MarkovOrigin.Festival));
    }
}