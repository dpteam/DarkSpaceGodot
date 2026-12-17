using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using DarkSpace.Core.Ranks;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты JSON schema 1: round-trip, миграция v0, повреждения, нормализация и лимиты.</summary>
public sealed class RankSaveTests
{
    private static RankService PopulatedService()
    {
        RankService service = RankService.Create(4242UL);
        service.RecordEvent(RankEventKind.WarDeclared, 30, 100);
        service.RecordEvent(RankEventKind.AllianceFormed, 4, 110);
        service.RecordEvent(RankEventKind.TradeDealClosed, 5, 120);
        service.RecordEvent(RankEventKind.AttractorGalaxyVisited, 2, 130);
        service.RecordEvent(RankEventKind.CaptainPromoted, 1, 140);
        Assert.True(service.SetActiveTitle("rank_warlord_title"));
        return service;
    }

    private static JsonObject ValidNode() => JsonNode.Parse(PopulatedService().ToJson())!.AsObject();

    private static void AssertInvalidJson(Action<JsonObject> mutate)
    {
        JsonObject node = ValidNode();
        mutate(node);
        string json = node.ToJsonString();
        Assert.Throws<InvalidDataException>(() => RankSaveState.FromJson(json));
        Assert.False(RankSaveState.TryFromJson(json, out RankSaveState? state));
        Assert.Null(state);
        Assert.Throws<InvalidDataException>(() => RankService.FromJson(json));
        Assert.False(RankService.TryFromJson(json, out RankService? service));
        Assert.Null(service);
    }

    [Fact]
    public void RoundTrip_PreservesCountersDegreesRankTitlesAndJsonShape()
    {
        RankService service = PopulatedService();
        string json = service.ToJson();
        JsonObject root = JsonNode.Parse(json)!.AsObject();

        Assert.Equal(1, root["schemaVersion"]!.GetValue<int>());
        Assert.Equal(RankBadgeCatalog.ContentVersion, root["contentVersion"]!.GetValue<int>());
        Assert.Equal(4242UL, root["worldSeed"]!.GetValue<ulong>());
        Assert.False(root["sandboxIsolated"]!.GetValue<bool>());
        Assert.Equal(140L, root["currentSecond"]!.GetValue<long>());
        Assert.Equal("rank_warlord_title", root["activeTitleId"]!.GetValue<string>());

        JsonArray counters = root["counters"]!.AsArray();
        Assert.Equal(5, counters.Count);
        string[] expectedEvents = { "warDeclared", "allianceFormed", "tradeDealClosed", "attractorGalaxyVisited", "captainPromoted" };
        long[] expectedValues = { 30L, 4L, 5L, 2L, 1L };
        for (int i = 0; i < expectedEvents.Length; i++)
        {
            Assert.Equal(expectedEvents[i], counters[i]!["event"]!.GetValue<string>());
            Assert.Equal(expectedValues[i], counters[i]!["value"]!.GetValue<long>());
        }

        JsonArray badges = root["badges"]!.AsArray();
        Assert.Equal(5, badges.Count);
        string[] expectedBadges = { "rank_warlord", "rank_peacemaker", "rank_merchant", "rank_attractor_walker", "rank_captain" };
        int[] expectedDegrees = { 5, 3, 2, 1, 1 };
        for (int i = 0; i < expectedBadges.Length; i++)
        {
            Assert.Equal(expectedBadges[i], badges[i]!["badgeId"]!.GetValue<string>());
            Assert.Equal(expectedDegrees[i], badges[i]!["degree"]!.GetValue<int>());
        }

        Assert.Equal(100L, badges[0]!["unlockedAtSecond"]!.GetValue<long>());
        Assert.Contains("\"warDeclared\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"event\": 1", json, StringComparison.Ordinal);

        Assert.True(RankSaveState.TryFromJson(json, out RankSaveState? parsedState));
        Assert.NotNull(parsedState);
        Assert.Equal(json, parsedState!.ToJson());

        RankService restored = RankService.FromJson(json);
        Assert.Equal(service.WorldSeed, restored.WorldSeed);
        Assert.Equal(service.SeedRoot, restored.SeedRoot);
        Assert.Equal(service.CurrentSecond, restored.CurrentSecond);
        Assert.Equal(service.TotalPoints, restored.TotalPoints);
        Assert.Equal(355, restored.TotalPoints);
        Assert.Equal(service.Rank.Rank, restored.Rank.Rank);
        Assert.Equal(4, restored.Rank.Rank);
        Assert.Equal("Офицер", restored.RankTitle);
        Assert.Equal(service.ActiveTitleId, restored.ActiveTitleId);
        Assert.Equal("Разжигатель войны", restored.ActiveTitle!.Title);
        Assert.False(restored.IsSandboxIsolated);

        foreach (RankBadgeDefinition def in RankBadgeCatalog.All)
        {
            Assert.Equal(service.GetDegree(def.Id), restored.GetDegree(def.Id));
        }

        foreach (RankEventKind kind in RankBadgeCatalog.EventOrder)
        {
            Assert.Equal(service.GetCounter(kind), restored.GetCounter(kind));
        }

        Assert.Equal(json, restored.ToJson());

        restored.RecordEvent(RankEventKind.AllianceFormed, 4, 200);
        Assert.Equal(4, restored.GetDegree("rank_peacemaker"));
        Assert.Equal(410, restored.TotalPoints);
    }

    [Fact]
    public void RoundTrip_EmptyService_Works()
    {
        RankService service = RankService.Create(7UL);
        string json = service.ToJson();
        JsonObject root = JsonNode.Parse(json)!.AsObject();
        Assert.Equal(1, root["schemaVersion"]!.GetValue<int>());
        Assert.Equal(7UL, root["worldSeed"]!.GetValue<ulong>());
        Assert.Empty(root["counters"]!.AsArray());
        Assert.Empty(root["badges"]!.AsArray());
        Assert.Equal(string.Empty, root["activeTitleId"]!.GetValue<string>());
        Assert.False(root["sandboxIsolated"]!.GetValue<bool>());

        RankService restored = RankService.FromJson(json);
        Assert.Equal(0, restored.TotalPoints);
        Assert.Equal(1, restored.Rank.Rank);
        Assert.Equal(json, restored.ToJson());
        Assert.Empty(RankSaveState.FromJson(json).Counters!);
        Assert.Empty(RankSaveState.FromJson(json).Badges!);
    }

    [Fact]
    public void Migration_FromV0_PreservesDegreesAndUpgradesToSchemaOne()
    {
        string legacy = """
            {
              "schemaVersion": 0,
              "worldSeed": 777,
              "distinctionPoints": 9999,
              "badges": [
                { "badgeId": "rank_warlord", "degree": 5 },
                { "badgeId": "rank_captain", "degree": 1 }
              ],
              "activeTitleId": "rank_warlord_title"
            }
            """;

        RankSaveState state = RankSaveState.FromJson(legacy);

        Assert.Equal(1, state.SchemaVersion);
        Assert.Equal(RankBadgeCatalog.ContentVersion, state.ContentVersion);
        Assert.Equal(777UL, state.WorldSeed);
        Assert.False(state.SandboxIsolated);
        Assert.Equal(0L, state.CurrentSecond);
        Assert.NotNull(state.Counters);
        Assert.Empty(state.Counters!);
        Assert.NotNull(state.Badges);
        Assert.Equal(2, state.Badges!.Count);
        Assert.Equal("rank_warlord", state.Badges[0].BadgeId);
        Assert.Equal(5, state.Badges[0].Degree);
        Assert.Equal("rank_captain", state.Badges[1].BadgeId);
        Assert.Equal(1, state.Badges[1].Degree);
        Assert.Equal("rank_warlord_title", state.ActiveTitleId);
        string upgraded = state.ToJson();
        Assert.Contains("\"schemaVersion\": 1", upgraded, StringComparison.Ordinal);
        Assert.Contains("\"counters\": []", upgraded, StringComparison.Ordinal);

        RankService service = RankService.FromJson(legacy);
        Assert.Equal(777UL, service.WorldSeed);
        Assert.Equal(5, service.GetDegree("rank_warlord"));
        Assert.Equal(1, service.GetDegree("rank_captain"));
        Assert.Equal(250, service.TotalPoints);
        Assert.Equal(3, service.Rank.Rank);
        Assert.Equal("rank_warlord_title", service.ActiveTitleId);
        Assert.Equal(0L, service.GetCounter(RankEventKind.WarDeclared));

        // Счётчики в v0 отсутствуют: новое событие двигает прогресс как обычно.
        RankEvaluationResult next = service.RecordEvent(RankEventKind.AllianceFormed, 1, 10);
        Assert.True(next.Changed);
        Assert.Equal(1, service.GetDegree("rank_peacemaker"));
        Assert.Equal(260, service.TotalPoints);
    }

    [Fact]
    public void Migration_FromV0_WithMissingFieldsOrNullLists_ProducesValidEmptyState()
    {
        string minimal = "{\"schemaVersion\":0,\"worldSeed\":5}";
        RankSaveState minimalState = RankSaveState.FromJson(minimal);
        Assert.Equal(1, minimalState.SchemaVersion);
        Assert.Equal(5UL, minimalState.WorldSeed);
        Assert.True(minimalState.ContentVersion == 1);
        Assert.Empty(minimalState.Counters!);
        Assert.Empty(minimalState.Badges!);
        Assert.Equal(string.Empty, minimalState.ActiveTitleId);
        Assert.True(RankSaveState.TryFromJson(minimal, out _));

        string nulls = "{\"schemaVersion\":0,\"worldSeed\":6,\"counters\":null,\"badges\":null,\"activeTitleId\":null,\"currentSecond\":-15}";
        RankSaveState nullState = RankSaveState.FromJson(nulls);
        Assert.Empty(nullState.Counters!);
        Assert.Empty(nullState.Badges!);
        Assert.Equal(string.Empty, nullState.ActiveTitleId);
        Assert.Equal(0L, nullState.CurrentSecond);
        RankService service = RankService.FromJson(nulls);
        Assert.Equal(6UL, service.WorldSeed);
        Assert.Equal(1, service.Rank.Rank);

        string invalidLegacy = "{\"schemaVersion\":0,\"worldSeed\":8,\"badges\":[{\"badgeId\":\"rank_unknown\",\"degree\":1}]}";
        Assert.Throws<InvalidDataException>(() => RankSaveState.FromJson(invalidLegacy));
        Assert.False(RankSaveState.TryFromJson(invalidLegacy, out _));
    }

    [Fact]
    public void Corruption_StructuralProblems_AreRejected()
    {
        AssertInvalidJson(node => node["schemaVersion"] = 2);
        AssertInvalidJson(node => node["schemaVersion"] = -1);
        AssertInvalidJson(node => node["schemaVersion"] = "one");
        AssertInvalidJson(node => node["contentVersion"] = 0);
        AssertInvalidJson(node => node["contentVersion"] = 2);
        AssertInvalidJson(node => node["counters"] = null);
        AssertInvalidJson(node => node["badges"] = null);
        AssertInvalidJson(node => node.Remove("counters"));
        AssertInvalidJson(node => node.Remove("badges"));
        AssertInvalidJson(node => node["counters"]!.AsArray().Add(null));
        AssertInvalidJson(node => node["badges"]!.AsArray().Add(null));
        AssertInvalidJson(node => node["counters"]!.AsArray()[0]!["event"] = "unknownEvent");
        AssertInvalidJson(node => node["counters"]!.AsArray()[0]!["event"] = "none");
        AssertInvalidJson(node => node["counters"]!.AsArray()[0]!["event"] = 1);
        AssertInvalidJson(node =>
        {
            JsonArray counters = node["counters"]!.AsArray();
            counters.Add(counters[0]!.DeepClone());
        });
        AssertInvalidJson(node => node["counters"]!.AsArray()[0]!["value"] = -1);
        AssertInvalidJson(node => node["counters"]!.AsArray()[0]!["value"] = "abc");
        AssertInvalidJson(node => node["badges"]!.AsArray()[0]!["badgeId"] = "rank_unknown");
        AssertInvalidJson(node => node["badges"]!.AsArray()[0]!["badgeId"] = string.Empty);
        AssertInvalidJson(node => node["badges"]!.AsArray()[0]!["badgeId"] = null);
        AssertInvalidJson(node =>
        {
            JsonArray badges = node["badges"]!.AsArray();
            badges.Add(badges[0]!.DeepClone());
        });
        AssertInvalidJson(node => node["badges"]!.AsArray()[0]!["degree"] = 0);
        AssertInvalidJson(node => node["badges"]!.AsArray()[0]!["degree"] = 6);
        AssertInvalidJson(node => node["badges"]!.AsArray()[0]!["degree"] = -2);
        AssertInvalidJson(node => node["badges"]!.AsArray()[0]!["unlockedAtSecond"] = -5);
        AssertInvalidJson(node =>
        {
            foreach (JsonNode? entry in node["badges"]!.AsArray())
            {
                if (entry is JsonObject badge && badge["badgeId"]!.GetValue<string>() == "rank_captain")
                {
                    badge["degree"] = 2;
                }
            }
        });
    }

    [Fact]
    public void Corruption_BrokenOrMissingJson_ReturnsFalseWithoutThrowing()
    {
        string?[] badInputs =
        {
            null,
            string.Empty,
            "   ",
            "{",
            "not json",
            "null",
            "[]",
            "\"text\"",
            "{}",
            "{\"schemaVersion\":1}",
            "{\"schemaVersion\":1,\"counters\":[],\"badges\":[],\"contentVersion\":99}",
            "{\"schemaVersion\":1,\"counters\":[{\"event\":\"warDeclared\",\"value\":1}],\"badges\":[]} trailing",
        };
        foreach (string? input in badInputs)
        {
            Assert.False(RankSaveState.TryFromJson(input, out RankSaveState? state), input ?? "<null>");
            Assert.Null(state);
            Assert.False(RankService.TryFromJson(input, out RankService? service), input ?? "<null>");
            Assert.Null(service);
        }

        Assert.Throws<ArgumentNullException>(() => RankSaveState.FromJson(null!));
        Assert.Throws<InvalidDataException>(() => RankSaveState.FromJson(string.Empty));
        Assert.Throws<InvalidDataException>(() => RankSaveState.FromJson("   "));
        Assert.Throws<InvalidDataException>(() => RankSaveState.FromJson("{"));
        Assert.Throws<ArgumentNullException>(() => RankService.FromJson(null!));
    }

    [Fact]
    public void Normalization_SortsClampsAndResetsLockedTitle()
    {
        RankService service = PopulatedService();
        string canonical = service.ToJson();
        JsonObject node = ValidNode();
        JsonArray counters = node["counters"]!.AsArray();
        JsonArray badges = node["badges"]!.AsArray();
        JsonNode?[] reversedCounters = counters.Reverse().Select(item => item!.DeepClone()).ToArray();
        JsonNode?[] reversedBadges = badges.Reverse().Select(item => item!.DeepClone()).ToArray();
        counters.Clear();
        foreach (JsonNode? item in reversedCounters)
        {
            counters.Add(item);
        }

        badges.Clear();
        foreach (JsonNode? item in reversedBadges)
        {
            badges.Add(item);
        }

        node["currentSecond"] = -50;
        node["activeTitleId"] = "rank_tier_10_title";
        counters[0]!["value"] = 9_999_999_999_999L;

        RankSaveState parsed = RankSaveState.FromJson(node.ToJsonString());
        Assert.Equal(0L, parsed.CurrentSecond);
        Assert.Equal(string.Empty, parsed.ActiveTitleId);
        List<RankCounterEntry> parsedCounters = parsed.Counters!;
        List<RankBadgeEntry> parsedBadges = parsed.Badges!;
        Assert.Equal(5, parsedCounters.Count);
        Assert.Equal(RankLimits.MaxCounter, parsedCounters.Max(entry => entry.Value));
        for (int i = 1; i < parsedCounters.Count; i++)
        {
            Assert.True((int)parsedCounters[i].Event > (int)parsedCounters[i - 1].Event);
        }

        var expectedBadgeOrder = RankBadgeCatalog.All
            .Select(def => def.Id)
            .Where(id => parsedBadges.Any(entry => entry.BadgeId == id))
            .ToArray();
        Assert.Equal(expectedBadgeOrder, parsedBadges.Select(entry => entry.BadgeId).ToArray());
        Assert.Equal("rank_warlord", parsedBadges[0].BadgeId);
        Assert.True(parsedBadges[0].Degree >= 5);

        string normalizedOnce = parsed.ToJson();
        Assert.Equal(normalizedOnce, RankSaveState.FromJson(normalizedOnce).ToJson());
        Assert.Equal(normalizedOnce, RankService.FromJson(normalizedOnce).ToJson());

        // Титул сбрасывается при снижении степени знака ниже максимальной.
        JsonObject lockedTitle = ValidNode();
        foreach (JsonNode? entry in lockedTitle["badges"]!.AsArray())
        {
            if (entry is JsonObject badge && badge["badgeId"]!.GetValue<string>() == "rank_warlord")
            {
                badge["degree"] = 4;
            }
        }

        RankSaveState cleared = RankSaveState.FromJson(lockedTitle.ToJsonString());
        Assert.Equal(string.Empty, cleared.ActiveTitleId);
        Assert.NotEqual(canonical, cleared.ToJson());
        RankService clearedService = RankService.FromJson(lockedTitle.ToJsonString());
        Assert.Equal(string.Empty, clearedService.ActiveTitleId);
        Assert.Null(clearedService.ActiveTitle);
    }

    [Fact]
    public void Normalize_DirectState_DropsInvalidDedupesAndClamps()
    {
        var raw = new RankSaveState
        {
            SchemaVersion = 99,
            ContentVersion = 0,
            WorldSeed = 9UL,
            SandboxIsolated = true,
            CurrentSecond = -5L,
            ActiveTitleId = "locked_title",
            Counters = new List<RankCounterEntry>
            {
                new() { Event = (RankEventKind)999, Value = 50L },
                new() { Event = RankEventKind.WarWon, Value = -3L },
                new() { Event = RankEventKind.WarDeclared, Value = long.MaxValue },
                new() { Event = RankEventKind.WarDeclared, Value = 5L },
                new() { Event = RankEventKind.AllianceFormed, Value = 0L },
                null!,
            },
            Badges = new List<RankBadgeEntry>
            {
                null!,
                new() { BadgeId = "rank_unknown", Degree = 5 },
                new() { BadgeId = "rank_warlord", Degree = 99, UnlockedAtSecond = -7L },
                new() { BadgeId = "rank_warlord", Degree = 2, UnlockedAtSecond = 10L },
                new() { BadgeId = "rank_captain", Degree = 0 },
                new() { BadgeId = string.Empty, Degree = 1 },
            },
        };

        raw.Normalize();

        Assert.Equal(RankSaveState.CurrentSchemaVersion, raw.SchemaVersion);
        Assert.Equal(RankBadgeCatalog.ContentVersion, raw.ContentVersion);
        Assert.Equal(0L, raw.CurrentSecond);
        Assert.Equal(string.Empty, raw.ActiveTitleId);
        Assert.True(raw.SandboxIsolated);
        Assert.Single(raw.Counters!);
        Assert.Equal(RankEventKind.WarDeclared, raw.Counters![0].Event);
        Assert.Equal(RankLimits.MaxCounter, raw.Counters[0].Value);
        Assert.Single(raw.Badges!);
        Assert.Equal("rank_warlord", raw.Badges![0].BadgeId);
        Assert.Equal(5, raw.Badges[0].Degree);
        Assert.Equal(0L, raw.Badges[0].UnlockedAtSecond);

        string json = raw.ToJson();
        Assert.Contains("\"sandboxIsolated\": true", json, StringComparison.Ordinal);
        RankSaveState reloaded = RankSaveState.FromJson(json);
        Assert.Equal(5, reloaded.Badges![0].Degree);
        Assert.Equal(RankEventKind.WarDeclared, reloaded.Counters![0].Event);

        var nullLists = new RankSaveState { SchemaVersion = 1, ContentVersion = 1, WorldSeed = 1 };
        nullLists.Normalize();
        Assert.Empty(nullLists.Counters!);
        Assert.Empty(nullLists.Badges!);
        Assert.Equal(string.Empty, nullLists.ActiveTitleId);
        Assert.Equal(nullLists.ToJson(), RankSaveState.FromJson(nullLists.ToJson()).ToJson());
    }

    [Fact]
    public void Limits_CompleteAllBadges_ReachMaxRankTenAndCapPoints()
    {
        RankService service = RankService.Create(555UL);
        foreach (RankBadgeDefinition def in RankBadgeCatalog.All)
        {
            long amount = def.ThresholdForDegree(def.MaxDegree);
            Assert.InRange(amount, 1, RankLimits.MaxEventAmount);
            RankEvaluationResult result = service.RecordEvent(def.EventKind, amount, 1000);
            Assert.True(result.Changed, def.Id);
        }

        Assert.Equal(RankBadgeCatalog.Count, service.GetAllProgress().Count(p => p.IsComplete));
        int expectedMax = (RankBadgeCatalog.StandardCount * 200) + (RankBadgeCatalog.ExceptionalCount * 50);
        Assert.Equal(expectedMax, service.TotalPoints);
        Assert.Equal(5600, expectedMax);
        Assert.Equal(10, service.Rank.Rank);
        Assert.Equal(RankTiers.HighestRankName, service.RankTitle);
        Assert.Equal(RankBadgeCatalog.Count + RankTiers.Count, service.GetUnlockedRewards().Count);
        Assert.True(service.SetActiveTitle("rank_warlord_title"));

        RankEvaluationResult extra = service.RecordEvent(RankEventKind.WarDeclared, 1_000_000, 2000);
        Assert.False(extra.Changed);
        Assert.Equal(expectedMax, extra.TotalPoints);
        Assert.Equal(10, service.Rank.Rank);
        Assert.Equal(1_000_030L, service.GetCounter(RankEventKind.WarDeclared));
        Assert.Equal(expectedMax, service.TotalPoints);

        RankEvaluationResult saturated = service.RecordEvent(RankEventKind.WarDeclared, long.MaxValue, 3000);
        Assert.False(saturated.Changed);
        Assert.Equal(RankLimits.MaxCounter, saturated.EventCounter);
        Assert.Equal(RankLimits.MaxCounter, service.GetCounter(RankEventKind.WarDeclared));
        Assert.Equal(expectedMax, service.TotalPoints);

        RankSaveState state = service.CaptureState();
        Assert.Equal(RankBadgeCatalog.Count, state.Badges!.Count);
        Assert.All(state.Badges!, entry => Assert.Equal(RankBadgeCatalog.Get(entry.BadgeId).MaxDegree, entry.Degree));
        string json = service.ToJson();
        RankService restored = RankService.FromJson(json);
        Assert.Equal(expectedMax, restored.TotalPoints);
        Assert.Equal(10, restored.Rank.Rank);
        Assert.Equal(json, restored.ToJson());

        // Огромный счётчик в JSON прижимается к лимиту, а не переполняет его.
        JsonObject root = JsonNode.Parse(json)!.AsObject();
        root["counters"]![0]!["value"] = 9_000_000_000_000_000_000L;
        RankSaveState clamped = RankSaveState.FromJson(root.ToJsonString());
        Assert.Equal(RankLimits.MaxCounter, clamped.Counters![0].Value);
    }
}
