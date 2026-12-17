using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using DarkSpace.Core.MarkovReasoning;
using DarkSpace.Core.Npc;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты JSON-схемы мыслей/разговоров, клампов и устойчивости к битым данным.</summary>
public sealed class MarkovStateTests
{
    private static MarkovState CreateState()
    {
        var state = new MarkovState
        {
            WorldSeed = MarkovTestKit.WorldSeed,
            CurrentSecond = 1200,
            TotalThoughts = 7,
            TotalConversations = 2,
            TotalMutations = 3,
        };
        MarkovCorpusLibrary library = MarkovTestKit.Library(archetype: NpcArchetype.Trader, greed: 80);
        foreach (MarkovCorpus corpus in library.Corpora)
        {
            state.Corpora.Add(corpus.Clone());
        }

        state.GetOrCreateMemory(42UL, 8).Record("Смена тянется с утра.", MarkovThoughtKind.Everyday, 1200);
        state.Cooldowns.Add(new ConversationCooldown { NpcId = 42UL, LastTalkSecond = 1000 });
        return state;
    }

    [Fact]
    public void Json_RoundTripPreservesCorporaMemoryAndCooldowns()
    {
        MarkovState state = CreateState();
        string json = MarkovState.ToJson(state);
        Assert.Contains("\"schemaVersion\": 1", json, StringComparison.Ordinal);
        Assert.Contains("\"corpora\"", json, StringComparison.Ordinal);
        Assert.Contains("\"memories\"", json, StringComparison.Ordinal);

        MarkovState restored = MarkovState.FromJson(json);
        Assert.Equal(json, MarkovState.ToJson(restored));
        Assert.Equal(state.Corpora.Count, restored.Corpora.Count);
        Assert.Equal(state.Corpora[0].Phrases.Count, restored.Corpora[0].Phrases.Count);
        Assert.Equal(state.Memories.Count, restored.Memories.Count);
        Assert.Equal(state.Cooldowns.Count, restored.Cooldowns.Count);
        Assert.Equal(state.TotalThoughts, restored.TotalThoughts);
        Assert.Equal(state.WorldSeed, restored.WorldSeed);
    }

    [Fact]
    public void Json_IsCultureIndependent()
    {
        CultureInfo previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("ru-RU");
            string russian = MarkovState.ToJson(CreateState());
            CultureInfo.CurrentCulture = new CultureInfo("en-US");
            string english = MarkovState.ToJson(CreateState());
            Assert.Equal(russian, english);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void Json_RejectsWrongSchemaVersion()
    {
        string json = MarkovState.ToJson(CreateState());
        string broken = json.Replace("\"schemaVersion\": 1", "\"schemaVersion\": 2", StringComparison.Ordinal);
        Assert.Throws<InvalidDataException>(() => MarkovState.FromJson(broken));
    }

    [Fact]
    public void Json_RejectsCorruptData()
    {
        Assert.Throws<InvalidDataException>(() => MarkovState.FromJson(string.Empty));
        Assert.Throws<InvalidDataException>(() => MarkovState.FromJson("   "));
        Assert.Throws<InvalidDataException>(() => MarkovState.FromJson("{"));
        Assert.Throws<InvalidDataException>(() => MarkovState.FromJson("null"));
        Assert.Throws<InvalidDataException>(() => MarkovState.FromJson("[]"));
    }

    [Fact]
    public void TryFromJson_ReturnsFalseForGarbageAndTrueForValidState()
    {
        Assert.False(MarkovState.TryFromJson(null, out MarkovState? broken));
        Assert.Null(broken);
        Assert.False(MarkovState.TryFromJson("not json", out _));
        Assert.True(MarkovState.TryFromJson(MarkovState.ToJson(CreateState()), out MarkovState? restored));
        Assert.NotNull(restored);
    }

    [Fact]
    public void Normalize_DropsDuplicateKindsAndEmptyCorpora()
    {
        var state = new MarkovState();
        MarkovCorpus first = new() { Kind = MarkovThoughtKind.Everyday };
        first.AddPhrase("Первая фраза про смену.", 1, MarkovOrigin.Seed);
        MarkovCorpus duplicate = new() { Kind = MarkovThoughtKind.Everyday };
        duplicate.AddPhrase("Вторая фраза про паёк.", 2, MarkovOrigin.Seed);
        MarkovCorpus empty = new() { Kind = MarkovThoughtKind.Work };
        state.Corpora.Add(first);
        state.Corpora.Add(duplicate);
        state.Corpora.Add(empty);
        state.Normalize();
        MarkovCorpus corpus = Assert.Single(state.Corpora);
        Assert.Equal(MarkovThoughtKind.Everyday, corpus.Kind);
        Assert.Equal(1, corpus.Count);
    }

    [Fact]
    public void Normalize_ClampsCountersCapsMemoryAndHandlesNullCollections()
    {
        var state = new MarkovState
        {
            CurrentSecond = -5,
            TotalThoughts = -1,
            TotalConversations = -2,
            TotalMutations = -3,
        };
        state.GetOrCreateMemory(1UL, 999);
        for (int i = 0; i < 50; i++)
        {
            state.Memories[0].Entries.Add(new MarkovMemoryEntry
            {
                Text = "Фраза номер " + i,
                Kind = MarkovThoughtKind.Everyday,
                Second = i,
            });
        }

        state.Cooldowns.Add(new ConversationCooldown { NpcId = 1UL, LastTalkSecond = -10 });
        state.Normalize();
        Assert.Equal(0L, state.CurrentSecond);
        Assert.Equal(0L, state.TotalThoughts);
        Assert.Equal(0L, state.TotalConversations);
        Assert.Equal(0L, state.TotalMutations);
        Assert.True(state.Memories[0].Capacity <= MarkovState.MaxMemoryEntries);
        Assert.True(state.Memories[0].Count <= MarkovState.MaxMemoryEntries);
        Assert.True(state.Cooldowns[0].LastTalkSecond >= 0L);

        const string json = "{\"schemaVersion\":1,\"corpora\":null,\"memories\":null,\"cooldowns\":null}";
        MarkovState restored = MarkovState.FromJson(json);
        Assert.Empty(restored.Corpora);
        Assert.Empty(restored.Memories);
        Assert.Empty(restored.Cooldowns);
    }

    [Fact]
    public void GetOrCreateMemory_ReusesMemoryByOwner()
    {
        var state = new MarkovState();
        ThoughtMemory first = state.GetOrCreateMemory(7UL, 4);
        first.Record("Фраза про очередь.", MarkovThoughtKind.Everyday, 10);
        ThoughtMemory second = state.GetOrCreateMemory(7UL, 4);
        Assert.Same(first, second);
        Assert.True(second.IsRecent("Фраза про очередь."));
        Assert.Single(state.Memories);
    }

    [Fact]
    public void SchedulerCooldowns_SurviveStateConversion()
    {
        var state = new MarkovState { CurrentSecond = 500, TotalConversations = 3 };
        state.Cooldowns.Add(new ConversationCooldown { NpcId = 1UL, LastTalkSecond = 400 });
        ConversationSchedulerState scheduler = state.ToSchedulerState();
        Assert.Equal(400L, scheduler.LastTalkSecond(1UL));
        Assert.Equal(3L, scheduler.TotalScheduled);

        scheduler.SetLastTalk(2UL, 450);
        state.ApplySchedulerState(scheduler);
        Assert.Equal(2, state.Cooldowns.Count);
        Assert.Equal(450L, state.Cooldowns[1].LastTalkSecond);
        Assert.True(state.TotalConversations >= 3L);
    }
}