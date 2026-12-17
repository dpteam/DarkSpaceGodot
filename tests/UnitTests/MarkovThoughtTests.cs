using System;
using System.Collections.Generic;
using DarkSpace.Core.MarkovReasoning;
using DarkSpace.Core.Npc;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты генератора мыслей: контекст, детерминизм, память, качество и пары фраз.</summary>
public sealed class MarkovThoughtTests
{
    private static MarkovThoughtRequest Request(
        MarkovThoughtKind? kind,
        ulong seed,
        int relation = 0,
        int maxWords = 14)
        => new()
        {
            Speaker = MarkovTestKit.Context(archetype: NpcArchetype.Trader),
            Kind = kind,
            Seed = seed,
            Second = 120,
            RelationToListener = relation,
            MaxWords = maxWords,
        };

    [Fact]
    public void Think_IsDeterministicForSameSeed()
    {
        MarkovCorpusLibrary library = MarkovTestKit.Library(archetype: NpcArchetype.Trader);
        var first = new ThoughtGenerator(library);
        var second = new ThoughtGenerator(MarkovTestKit.Library(archetype: NpcArchetype.Trader));
        MarkovThought left = first.Think(Request(MarkovThoughtKind.Trade, 1234UL));
        MarkovThought right = second.Think(Request(MarkovThoughtKind.Trade, 1234UL));
        Assert.Equal(left.Text, right.Text);
        Assert.Equal(left.Kind, right.Kind);
    }

    [Fact]
    public void Think_DifferentSeedsProduceVariety()
    {
        MarkovCorpusLibrary library = MarkovTestKit.Library(archetype: NpcArchetype.Dockworker);
        var texts = new HashSet<string>(StringComparer.Ordinal);
        for (ulong seed = 1; seed <= 8; seed++)
        {
            var generator = new ThoughtGenerator(library);
            texts.Add(generator.Think(Request(MarkovThoughtKind.Work, seed)).Text);
        }

        Assert.True(texts.Count >= 3, $"Слишком мало вариантов: {texts.Count}.");
    }

    [Fact]
    public void Think_RespectsRequestedKindAndProducesQualityText()
    {
        MarkovCorpusLibrary library = MarkovTestKit.Library(archetype: NpcArchetype.Trader, greed: 80);
        var generator = new ThoughtGenerator(library);
        MarkovThought thought = generator.Think(Request(MarkovThoughtKind.Trade, 55UL));
        Assert.Equal(MarkovThoughtKind.Trade, thought.Kind);
        Assert.True(thought.Quality >= 600, $"Качество {thought.Quality}: {thought.Text}");
        Assert.True(MarkovText.HasLetters(thought.Text));
        char last = thought.Text[^1];
        Assert.True(last is '.' or '!' or '?' or '…');
    }

    [Fact]
    public void Think_RespectsMaxWords()
    {
        MarkovCorpusLibrary library = MarkovTestKit.Library();
        var rules = new MarkovGenerationRules { MinQuality = 0, PairChancePermille = 0 };
        var generator = new ThoughtGenerator(library, null, rules);
        MarkovThought thought = generator.Think(Request(MarkovThoughtKind.Work, 9UL, maxWords: 6));
        Assert.True(thought.WordCount <= 6, $"Слишком длинно ({thought.WordCount}): {thought.Text}");
    }

    [Fact]
    public void Think_RecordsMemoryAndAvoidsRepeating()
    {
        MarkovCorpusLibrary library = MarkovTestKit.Library();
        var rules = new MarkovGenerationRules { MinQuality = 0, PairChancePermille = 0 };
        var generator = new ThoughtGenerator(library, null, rules);
        MarkovThought first = generator.Think(Request(MarkovThoughtKind.Work, 77UL));
        Assert.Equal(1, generator.Memory.Count);
        Assert.True(generator.Memory.IsRecent(first.Text));

        MarkovThought second = generator.Think(Request(MarkovThoughtKind.Work, 77UL));
        Assert.NotEqual(MarkovText.Key(first.Text), MarkovText.Key(second.Text));
    }

    [Fact]
    public void Think_FallsBackWhenCorpusKindIsMissing()
    {
        var limits = new MarkovCorpusLimits { MaxKinds = 3, MaxPhrasesPerKind = 6 };
        MarkovCorpusLibrary library = MarkovTestKit.Library(limits: limits);
        Assert.Null(library.Find(MarkovThoughtKind.Machine));
        var generator = new ThoughtGenerator(library);
        MarkovThought thought = generator.Think(Request(MarkovThoughtKind.Machine, 5UL));
        Assert.True(thought.FromFallback);
        Assert.True(MarkovText.HasLetters(thought.Text));
        Assert.True(thought.Quality > 0);
    }

    [Fact]
    public void Think_MoodInfluencesChosenKind()
    {
        MarkovSpeakerContext context = MarkovTestKit.Context(mood: NpcMood.Afraid, moodIntensity: 100);
        MarkovCorpusLibrary library = MarkovCorpusLibrary.Build(context);
        int fearCount = 0;
        for (ulong seed = 1; seed <= 12; seed++)
        {
            var generator = new ThoughtGenerator(library);
            MarkovThought thought = generator.Think(new MarkovThoughtRequest
            {
                Speaker = context,
                Seed = seed,
                Second = 200,
            });
            if (thought.Kind == MarkovThoughtKind.Fear)
            {
                fearCount++;
            }
        }

        Assert.True(fearCount >= 5, $"Страх выбран только {fearCount} раз из 12.");
    }

    [Fact]
    public void Think_CanProducePairedThought()
    {
        MarkovCorpusLibrary library = MarkovTestKit.Library(curiosity: 80);
        var rules = new MarkovGenerationRules { PairChancePermille = 1000, MinQuality = 0, MaxWords = 10 };
        int paired = 0;
        for (ulong seed = 1; seed <= 10; seed++)
        {
            var generator = new ThoughtGenerator(library, null, rules);
            MarkovThought thought = generator.Think(Request(MarkovThoughtKind.Philosophy, seed, maxWords: 10));
            if (thought.IsPaired)
            {
                paired++;
                Assert.True(thought.WordCount >= 4);
            }
        }

        Assert.True(paired > 0, "Ни одна мысль не оказалась парой фраз.");
    }

    [Fact]
    public void Think_RelationChangesTone()
    {
        MarkovCorpusLibrary library = MarkovTestKit.Library();
        var rules = new MarkovGenerationRules { PairChancePermille = 0 };
        var hostile = new ThoughtGenerator(library, null, rules);
        var friendly = new ThoughtGenerator(MarkovTestKit.Library(), null, rules);
        MarkovThought cold = hostile.Think(Request(MarkovThoughtKind.Everyday, 31UL, relation: -800));
        MarkovThought warm = friendly.Think(Request(MarkovThoughtKind.Everyday, 31UL, relation: 800));
        Assert.Equal(MarkovTone.Aggressive, cold.Tone);
        Assert.Equal(MarkovTone.Warm, warm.Tone);
    }

    [Fact]
    public void Memory_MovesDuplicatesAndEnforcesCapacity()
    {
        var memory = new ThoughtMemory { Capacity = 2 };
        Assert.True(memory.Record("Первая фраза про смену.", MarkovThoughtKind.Everyday, 1));
        Assert.True(memory.Record("Вторая фраза про паёк.", MarkovThoughtKind.Work, 2));
        Assert.True(memory.Record("Первая фраза про смену.", MarkovThoughtKind.Everyday, 3));
        Assert.Equal(2, memory.Count);
        Assert.Equal("Первая фраза про смену.", memory.Entries[1].Text);
        Assert.Equal(3, memory.Entries[1].Second);
        Assert.False(memory.Record("!!!", MarkovThoughtKind.Work, 4));

        memory.Record("Третья фраза про очередь.", MarkovThoughtKind.Work, 5);
        memory.Record("Четвёртая фраза про шлюз.", MarkovThoughtKind.Work, 6);
        memory.Normalize();
        Assert.True(memory.Count <= 2);
    }

    [Fact]
    public void Rules_NormalizeClampsValues()
    {
        var rules = new MarkovGenerationRules
        {
            MaxAttempts = 0,
            MinWords = 20,
            MaxWords = 2,
            PairChancePermille = 5000,
            MinQuality = 9000,
        };
        rules.Normalize();
        Assert.Equal(1, rules.MaxAttempts);
        Assert.Equal(20, rules.MinWords);
        Assert.Equal(20, rules.MaxWords);
        Assert.Equal(1000, rules.PairChancePermille);
        Assert.Equal(1000, rules.MinQuality);
    }
}