using System;
using System.Collections.Generic;
using DarkSpace.Core.Interaction.MicroInteractions;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// JSON-состояние микро-взаимодействий: канонический round-trip, статусы загрузки, починка
/// повреждённых полей, клампы и культуронезависимая сериализация.
/// </summary>
public sealed class MicroInteractionStateTests
{
    [Fact]
    public void RoundTrip_PreservesCanonicalStateAndReturnsOk()
    {
        var state = new MicroInteractionState
        {
            WorldSeed = 424242UL,
            ClockSecond = 125L,
            VisitIndex = 3,
            MoodPoints = 7,
        };
        MicroInteractionEntryData entry = state.GetOrCreateEntry("station.coffee_vendor");
        entry.Uses = 2;
        entry.FirstUsedSecond = 10L;
        entry.LastUsedSecond = 100L;
        entry.UsedVisitIndex = 2;
        Assert.True(state.AddCollectible("cosmetic:sticker-wall-autograph"));
        Assert.True(state.AddSocialFlag("social:cat-purr"));

        string json = MicroInteractionState.ToJson(state);

        MicroInteractionState loaded = MicroInteractionState.FromJson(json);
        Assert.Equal(json, MicroInteractionState.ToJson(loaded));
        Assert.Equal(424242UL, loaded.WorldSeed);
        Assert.Equal(125L, loaded.ClockSecond);
        Assert.Equal(3, loaded.VisitIndex);
        Assert.Equal(7, loaded.MoodPoints);
        Assert.Single(loaded.Entries);
        Assert.Equal("station.coffee_vendor", loaded.Entries[0].InteractionId);

        MicroInteractionStateLoadStatus status = MicroInteractionState.TryLoad(json, out MicroInteractionState restored);
        Assert.Equal(MicroInteractionStateLoadStatus.Ok, status);
        Assert.Equal(json, MicroInteractionState.ToJson(restored));
    }

    [Fact]
    public void TryLoad_TreatsEmptyAsNewAndGarbageAsCorrupt()
    {
        Assert.Equal(MicroInteractionStateLoadStatus.Empty, MicroInteractionState.TryLoad(null, out MicroInteractionState empty1));
        Assert.Equal(0, empty1.ClockSecond);

        Assert.Equal(MicroInteractionStateLoadStatus.Empty, MicroInteractionState.TryLoad(string.Empty, out MicroInteractionState empty2));
        Assert.Equal(MicroInteractionState.CurrentSchemaVersion, empty2.SchemaVersion);

        Assert.Equal(MicroInteractionStateLoadStatus.Empty, MicroInteractionState.TryLoad("   ", out MicroInteractionState empty3));
        Assert.Empty(empty3.Entries);

        Assert.Equal(MicroInteractionStateLoadStatus.Corrupt, MicroInteractionState.TryLoad("{not json", out MicroInteractionState corrupt1));
        Assert.NotNull(corrupt1);

        Assert.Equal(MicroInteractionStateLoadStatus.Corrupt, MicroInteractionState.TryLoad("null", out MicroInteractionState corrupt2));
        Assert.NotNull(corrupt2);

        Assert.Equal(MicroInteractionStateLoadStatus.Corrupt, MicroInteractionState.TryLoad("[]", out MicroInteractionState corrupt3));
        Assert.NotNull(corrupt3);
    }

    [Fact]
    public void TryLoad_RepairsOutOfRangeFieldsDuplicatesAndBadIds()
    {
        const string json = """
        {
          "schemaVersion": 99,
          "contentVersion": -1,
          "worldSeed": 7,
          "clockSecond": -5,
          "visitIndex": -2,
          "moodPoints": -10,
          "entries": [
            { "interactionId": "station.coffee_vendor", "uses": -3, "firstUsedSecond": -9, "lastUsedSecond": -9, "oneShotUsed": false, "usedVisitIndex": -8 },
            { "interactionId": "station.coffee_vendor", "uses": 2 },
            { "interactionId": "", "uses": 1 },
            { "interactionId": "   ", "uses": 1 },
            { "interactionId": "long.id.xxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxx", "uses": 1 },
            null
          ],
          "collectibles": ["x", "x", "", "   "],
          "socialFlags": ["y", "y", null]
        }
        """;

        MicroInteractionStateLoadStatus status = MicroInteractionState.TryLoad(json, out MicroInteractionState state);

        Assert.Equal(MicroInteractionStateLoadStatus.Repaired, status);
        Assert.Equal(MicroInteractionState.CurrentSchemaVersion, state.SchemaVersion);
        Assert.Equal(0, state.ContentVersion);
        Assert.Equal(0L, state.ClockSecond);
        Assert.Equal(0, state.VisitIndex);
        Assert.Equal(0, state.MoodPoints);
        Assert.Single(state.Entries);
        Assert.Equal("station.coffee_vendor", state.Entries[0].InteractionId);
        Assert.Equal(0, state.Entries[0].Uses);
        Assert.Equal(-1L, state.Entries[0].FirstUsedSecond);
        Assert.Equal(-1L, state.Entries[0].LastUsedSecond);
        Assert.Equal(-1, state.Entries[0].UsedVisitIndex);
        Assert.Single(state.Collectibles);
        Assert.Single(state.SocialFlags);
        Assert.Equal("x", state.Collectibles[0]);
        Assert.Equal("y", state.SocialFlags[0]);
    }

    [Fact]
    public void Clamped_CapsEntriesMoodAndFutureVisitIndex()
    {
        var state = new MicroInteractionState
        {
            ClockSecond = 999L,
            VisitIndex = 2,
            MoodPoints = 5000,
        };
        for (int i = 0; i < 200; i++)
        {
            state.Entries.Add(new MicroInteractionEntryData
            {
                InteractionId = "test.entry." + i.ToString(System.Globalization.CultureInfo.InvariantCulture),
                Uses = 1,
                FirstUsedSecond = 1L,
                LastUsedSecond = 1L,
                UsedVisitIndex = 99,
            });
        }

        MicroInteractionState clamped = state.Clamped();

        Assert.Equal(MicroInteractionLimits.MaxMoodPoints, clamped.MoodPoints);
        Assert.Equal(MicroInteractionLimits.MaxEntries, clamped.Entries.Count);
        Assert.All(clamped.Entries, entry => Assert.Equal(2, entry.UsedVisitIndex));
        Assert.Equal(999L, clamped.ClockSecond);
    }

    [Fact]
    public void EntryHelpers_DedupeClampAndValidateIds()
    {
        var state = new MicroInteractionState();

        MicroInteractionEntryData first = state.GetOrCreateEntry("station.coffee_vendor");
        MicroInteractionEntryData second = state.GetOrCreateEntry("station.coffee_vendor");
        Assert.Same(first, second);
        Assert.Single(state.Entries);

        Assert.True(state.AddCollectible("cosmetic:a"));
        Assert.False(state.AddCollectible("cosmetic:a"));
        Assert.True(state.AddSocialFlag("social:a"));
        Assert.False(state.AddSocialFlag("social:a"));

        state.AddMood(-50);
        Assert.Equal(0, state.MoodPoints);
        state.AddMood(5000);
        Assert.Equal(MicroInteractionLimits.MaxMoodPoints, state.MoodPoints);

        Assert.Throws<ArgumentException>(() => state.AddCollectible(string.Empty));
        Assert.Throws<ArgumentException>(() => state.AddSocialFlag("   "));
        Assert.Throws<ArgumentException>(() => state.GetOrCreateEntry(string.Empty));
        Assert.Throws<ArgumentException>(() => state.GetOrCreateEntry(new string('x', MicroInteractionLimits.MaxIdLength + 1)));
        Assert.Null(state.FindEntry(null));
        Assert.Null(state.FindEntry("missing"));
    }

    [Fact]
    public void Json_IsCompactCamelCaseAndPreservesUnknownFutureEntries()
    {
        var state = new MicroInteractionState { WorldSeed = 1UL };
        state.GetOrCreateEntry("future.unknown_interaction").Uses = 1;

        string json = MicroInteractionState.ToJson(state);

        Assert.Contains("\"schemaVersion\":", json, StringComparison.Ordinal);
        Assert.Contains("\"contentVersion\":", json, StringComparison.Ordinal);
        Assert.Contains("\"worldSeed\":", json, StringComparison.Ordinal);
        Assert.Contains("\"clockSecond\":", json, StringComparison.Ordinal);
        Assert.Contains("\"visitIndex\":", json, StringComparison.Ordinal);
        Assert.Contains("\"moodPoints\":", json, StringComparison.Ordinal);
        Assert.Contains("\"interactionId\":\"future.unknown_interaction\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("\n", json, StringComparison.Ordinal);

        MicroInteractionState loaded = MicroInteractionState.FromJson(json);
        Assert.NotNull(loaded.FindEntry("future.unknown_interaction"));
    }

    [Fact]
    public void CorruptEntriesAreDroppedButStateStillLoads()
    {
        var state = new MicroInteractionState();
        state.Entries.Add(new MicroInteractionEntryData { InteractionId = string.Empty, Uses = 5 });
        state.Entries.Add(new MicroInteractionEntryData { InteractionId = "valid", Uses = 2, FirstUsedSecond = 5L, LastUsedSecond = 6L });
        state.Collectibles.AddRange(new List<string> { "a", "a", "b" });

        MicroInteractionState clamped = state.Clamped();

        Assert.Single(clamped.Entries);
        Assert.Equal("valid", clamped.Entries[0].InteractionId);
        Assert.Equal(2, clamped.Collectibles.Count);
    }
}