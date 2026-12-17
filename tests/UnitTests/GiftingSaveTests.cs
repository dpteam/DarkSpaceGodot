using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json.Nodes;
using DarkSpace.Core.Gifting;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты JSON schema 1: round-trip, camelCase, клампы, лимиты и битые данные.</summary>
public sealed class GiftingSaveTests
{
    private static GiftService PopulatedService()
    {
        var policy = GiftingTestKit.FastPolicy(
            delaySeconds: 0,
            cooldownSeconds: 0,
            maxPending: 4);
        var service = new GiftService(GiftingTestKit.WorldSeed, policy: policy);
        service.Give(GiftingTestKit.Offer(GiftingTestKit.Tribal(), GiftingTestKit.Water(), 1_000L));
        service.Collect(1001UL, 1_000L);
        service.Give(GiftingTestKit.Offer(GiftingTestKit.Tribal(), GiftingTestKit.Fruit(), 1_010L));
        service.Give(GiftingTestKit.Offer(GiftingTestKit.Megacity(), GiftingTestKit.Artifact(), 1_020L));
        return service;
    }

    private static JsonObject ValidNode()
    {
        GiftService service = PopulatedService();
        string json = GiftSaveState.ToJson(service.State);
        return JsonNode.Parse(json)!.AsObject();
    }

    private static void AssertInvalidJson(Action<JsonObject> mutate)
    {
        JsonObject node = ValidNode();
        mutate(node);
        string json = node.ToJsonString();
        Assert.Throws<InvalidDataException>(() => GiftSaveState.FromJson(json));
        Assert.False(GiftSaveState.TryFromJson(json, out GiftSaveState? state));
        Assert.Null(state);
    }

    [Fact]
    public void RoundTrip_State_PreservesLedgerQueueCollectionAndStats()
    {
        var policy = GiftingTestKit.FastPolicy(delaySeconds: 0, cooldownSeconds: 0, maxPending: 4);
        GiftService service = PopulatedService();
        string json = GiftSaveState.ToJson(service.State);
        Assert.Contains("\"schemaVersion\":1", json, StringComparison.Ordinal);
        Assert.Contains("\"recipients\":", json, StringComparison.Ordinal);

        GiftSaveState parsed = GiftSaveState.FromJson(json);
        GiftState restored = parsed.ToState(policy);
        string restoredJson = GiftSaveState.ToJson(restored);
        Assert.Equal(json, restoredJson);

        Assert.Equal(service.State.WorldSeed, restored.WorldSeed);
        Assert.Equal(service.State.CurrentSecond, restored.CurrentSecond);
        Assert.Equal(service.State.Ledger.Count, restored.Ledger.Count);
        Assert.Equal(service.State.Collection.Count, restored.Collection.Count);
        Assert.Equal(service.State.Stats.GiftsOffered, restored.Stats.GiftsOffered);
        Assert.Equal(service.State.Stats.ReciprocalQueued, restored.Stats.ReciprocalQueued);
        Assert.Equal(service.State.Stats.ReciprocalCollected, restored.Stats.ReciprocalCollected);
        Assert.Equal(service.State.Stats.ReputationEarned, restored.Stats.ReputationEarned);

        foreach (GiftLedgerEntry entry in service.State.Ledger.Entries)
        {
            Assert.True(restored.Ledger.TryGet(entry.RecipientId, out GiftLedgerEntry? copy));
            Assert.NotNull(copy);
            Assert.Equal(entry.RecipientName, copy!.RecipientName);
            Assert.Equal(entry.Kind, copy.Kind);
            Assert.Equal(entry.TechLevel, copy.TechLevel);
            Assert.Equal(entry.Culture, copy.Culture);
            Assert.Equal(entry.Biome, copy.Biome);
            Assert.Equal(entry.Atmosphere, copy.Atmosphere);
            Assert.Equal(entry.Religion, copy.Religion);
            Assert.Equal(entry.GratitudePermille, copy.GratitudePermille);
            Assert.Equal(entry.GiftsGiven, copy.GiftsGiven);
            Assert.Equal(entry.ReciprocalsQueued, copy.ReciprocalsQueued);
            Assert.Equal(entry.LastGiftCategory, copy.LastGiftCategory);
            Assert.Equal(entry.Pending.Count, copy.Pending.Count);
            Assert.Equal(entry.History.Count, copy.History.Count);
            for (int i = 0; i < entry.Pending.Count; i++)
            {
                Assert.Equal(GiftingTestKit.FormatGift(entry.Pending[i]), GiftingTestKit.FormatGift(copy.Pending[i]));
            }
        }

        Assert.Equal(
            GiftingTestKit.FormatGift(service.State.Collection.Gifts[0]),
            GiftingTestKit.FormatGift(restored.Collection.Gifts[0]));
    }

    [Fact]
    public void RoundTrip_EmptyState_Works()
    {
        var state = new GiftState { WorldSeed = 777UL, CurrentSecond = 42L };
        string json = GiftSaveState.ToJson(state);
        Assert.Contains("\"recipients\":[]", json, StringComparison.Ordinal);
        Assert.Contains("\"collection\":[]", json, StringComparison.Ordinal);
        GiftSaveState parsed = GiftSaveState.FromJson(json);
        GiftState restored = parsed.ToState();
        Assert.Equal(777UL, restored.WorldSeed);
        Assert.Equal(42L, restored.CurrentSecond);
        Assert.Empty(restored.Ledger.Entries);
        Assert.Empty(restored.Collection.Gifts);
        Assert.Equal(0, restored.Stats.GiftsOffered);
    }

    [Fact]
    public void Json_UsesCamelCaseAndStringEnums()
    {
        GiftService service = PopulatedService();
        string json = GiftSaveState.ToJson(service.State);
        Assert.Contains("\"schemaVersion\":1", json, StringComparison.Ordinal);
        Assert.Contains("\"worldSeed\":", json, StringComparison.Ordinal);
        Assert.Contains("\"recipients\":", json, StringComparison.Ordinal);
        Assert.Contains("\"collection\":", json, StringComparison.Ordinal);
        Assert.Contains("\"stats\":", json, StringComparison.Ordinal);
        Assert.Contains("\"kind\":\"tribal\"", json, StringComparison.Ordinal);
        Assert.Contains("\"biome\":\"oceanic\"", json, StringComparison.Ordinal);
        Assert.Contains("\"religion\":\"ancestors\"", json, StringComparison.Ordinal);
        Assert.Contains("\"category\":\"water\"", json, StringComparison.Ordinal);
        Assert.Contains("\"delivery\":\"", json, StringComparison.Ordinal);
        Assert.Contains("\"reciprocityBudgetCredits\":", json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"kind\":0", json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"category\":0", json, StringComparison.Ordinal);
    }

    [Fact]
    public void ToState_ClampsNumbersAndTrimsLimits()
    {
        JsonObject root = ValidNode();
        JsonObject recipient = root["recipients"]!.AsArray()[0]!.AsObject();
        ulong recipientId = recipient["recipientId"]!.GetValue<ulong>();
        recipient["gratitudePermille"] = 9999;
        recipient["lastReputationPermille"] = -9999;
        recipient["reciprocityBudgetCredits"] = 9_999_999;
        recipient["giftsGiven"] = -5;
        recipient["offenseCount"] = -2;
        recipient["recipientName"] = new string('Я', 300);
        JsonObject pending = recipient["pending"]!.AsArray()[0]!.AsObject();
        pending["quantity"] = 0;
        pending["qualityPermille"] = 9999;
        pending["valueCredits"] = -100;
        pending["itemId"] = 9999;
        pending["name"] = new string('П', 300);

        JsonArray collection = root["collection"]!.AsArray();
        JsonObject first = collection[0]!.AsObject();
        for (int i = 1; i <= 3; i++)
        {
            var copy = (JsonObject)first.DeepClone();
            copy["id"] = 9000 + i;
            collection.Add(copy);
        }

        JsonObject stats = root["stats"]!.AsObject();
        stats["giftsAccepted"] = -7;
        stats["reputationEarned"] = -9_999_999_999_999L;

        var policy = GiftingTestKit.FastPolicy(
            maxPending: 1,
            maxHistory: 2,
            maxCollection: 2);
        GiftSaveState parsed = GiftSaveState.FromJson(root.ToJsonString());
        GiftState restored = parsed.ToState(policy);

        Assert.True(restored.Ledger.TryGet(recipientId, out GiftLedgerEntry? entry));
        Assert.NotNull(entry);
        Assert.Equal(1000, entry!.GratitudePermille);
        Assert.Equal(-1000, entry.LastReputationPermille);
        Assert.Equal(policy.MaxBudgetCredits, entry.ReciprocityBudgetCredits);
        Assert.Equal(0, entry.GiftsGiven);
        Assert.Equal(0, entry.OffenseCount);
        Assert.Equal(120, entry.RecipientName.Length);
        Assert.Single(entry.Pending);
        Assert.Equal(1, entry.Pending[0].Quantity);
        Assert.Equal(1000, entry.Pending[0].QualityPermille);
        Assert.Equal(0, entry.Pending[0].ValueCredits);
        Assert.Equal(0, entry.Pending[0].ItemId);
        Assert.Equal(120, entry.Pending[0].Name.Length);
        Assert.Equal(2, entry.History.Count);
        Assert.Equal(2, restored.Collection.Count);
        Assert.Equal(0, restored.Stats.GiftsAccepted);
        Assert.Equal(-1_000_000_000_000L, restored.Stats.ReputationEarned);
    }

    [Fact]
    public void FromJson_RejectsSchemaAndArrays()
    {
        AssertInvalidJson(node => node["schemaVersion"] = 2);
        AssertInvalidJson(node => node["recipients"] = null);
        AssertInvalidJson(node => node.Remove("recipients"));
        AssertInvalidJson(node => node["collection"] = null);
        AssertInvalidJson(node => node["stats"] = null);
        AssertInvalidJson(node => node["schemaVersion"] = 0);

        Assert.Throws<InvalidDataException>(() => GiftSaveState.FromJson(string.Empty));
        Assert.Throws<InvalidDataException>(() => GiftSaveState.FromJson("   "));
        Assert.Throws<InvalidDataException>(() => GiftSaveState.FromJson("{broken"));
        Assert.Throws<InvalidDataException>(() => GiftSaveState.FromJson("null"));
        Assert.Throws<InvalidDataException>(() => GiftSaveState.FromJson("[]"));
        Assert.Throws<ArgumentNullException>(() => GiftSaveState.FromJson(null!));
    }

    [Fact]
    public void FromJson_RejectsBrokenEntries()
    {
        AssertInvalidJson(node => node["recipients"]!.AsArray().Add(null));
        AssertInvalidJson(node => node["recipients"]!.AsArray()[0]!.AsObject()["recipientId"] = 0);
        AssertInvalidJson(node =>
        {
            JsonArray array = node["recipients"]!.AsArray();
            array.Add(array[0]!.DeepClone());
        });
        AssertInvalidJson(node => node["recipients"]!.AsArray()[0]!.AsObject()["pending"] = null);
        AssertInvalidJson(node => node["recipients"]!.AsArray()[0]!.AsObject()["history"] = null);
        AssertInvalidJson(node =>
        {
            JsonObject recipient = node["recipients"]!.AsArray()[0]!.AsObject();
            recipient["pending"]!.AsArray().Add(null);
        });
        AssertInvalidJson(node =>
        {
            JsonObject recipient = node["recipients"]!.AsArray()[0]!.AsObject();
            JsonArray pending = recipient["pending"]!.AsArray();
            pending.Add(pending[0]!.DeepClone());
        });
        AssertInvalidJson(node =>
        {
            JsonObject recipient = node["recipients"]!.AsArray()[0]!.AsObject();
            recipient["pending"]!.AsArray()[0]!.AsObject()["id"] = 0;
        });
        AssertInvalidJson(node =>
        {
            JsonObject recipient = node["recipients"]!.AsArray()[0]!.AsObject();
            recipient["pending"]!.AsArray()[0]!.AsObject()["kind"] = 0;
        });
        AssertInvalidJson(node =>
        {
            JsonObject recipient = node["recipients"]!.AsArray()[0]!.AsObject();
            recipient["pending"]!.AsArray()[0]!.AsObject()["kind"] = "nope";
        });
        AssertInvalidJson(node => node["recipients"]!.AsArray()[0]!.AsObject()["kind"] = 0);
        AssertInvalidJson(node => node["collection"]!.AsArray().Add(null));
        AssertInvalidJson(node =>
        {
            JsonArray collection = node["collection"]!.AsArray();
            collection.Add(collection[0]!.DeepClone());
        });
        AssertInvalidJson(node => node["collection"]!.AsArray()[0]!.AsObject()["id"] = 0);
        AssertInvalidJson(node =>
        {
            JsonObject recipient = node["recipients"]!.AsArray()[0]!.AsObject();
            recipient["history"]!.AsArray().Add(null);
        });
        AssertInvalidJson(node =>
        {
            JsonObject recipient = node["recipients"]!.AsArray()[0]!.AsObject();
            recipient["history"]!.AsArray()[0]!.AsObject()["kind"] = "nope";
        });
    }

    [Fact]
    public void TryFromJson_NeverThrows()
    {
        Assert.False(GiftSaveState.TryFromJson(null, out GiftSaveState? state));
        Assert.Null(state);
        Assert.False(GiftSaveState.TryFromJson("", out state));
        Assert.False(GiftSaveState.TryFromJson("   ", out state));
        Assert.False(GiftSaveState.TryFromJson("{broken", out state));
        Assert.False(GiftSaveState.TryFromJson("null", out state));
        Assert.False(GiftSaveState.TryFromJson("[]", out state));
        Assert.False(GiftSaveState.TryFromJson("{}", out state));
        Assert.False(GiftSaveState.TryFromJson("{\"schemaVersion\":99}", out state));

        string valid = GiftSaveState.ToJson(PopulatedService().State);
        Assert.True(GiftSaveState.TryFromJson(valid, out state));
        Assert.NotNull(state);
        Assert.Equal(2, state!.Recipients!.Count);
    }

    [Fact]
    public void ToJson_ValidatesState()
    {
        GiftService service = PopulatedService();
        string json = GiftSaveState.ToJson(service.State);

        GiftSaveState parsed = GiftSaveState.FromJson(json);
        parsed.Recipients![0].RecipientId = 0;
        Assert.Throws<InvalidDataException>(() => parsed.ToJson());

        GiftSaveState duplicate = GiftSaveState.FromJson(json);
        duplicate.Recipients!.Add(duplicate.Recipients[0]);
        Assert.Throws<InvalidDataException>(() => duplicate.ToJson());

        GiftSaveState badSchema = GiftSaveState.FromJson(json);
        badSchema.SchemaVersion = 2;
        Assert.Throws<InvalidDataException>(() => badSchema.ToJson());

        GiftSaveState badCollection = GiftSaveState.FromJson(json);
        badCollection.Collection![0].Id = 0;
        Assert.Throws<InvalidDataException>(() => badCollection.ToJson());
    }

    [Fact]
    public void ToState_NormalizesNullStringsAndLongText()
    {
        JsonObject root = ValidNode();
        JsonObject recipient = root["recipients"]!.AsArray()[0]!.AsObject();
        ulong recipientId = recipient["recipientId"]!.GetValue<ulong>();
        recipient["recipientName"] = null;
        recipient["socialNetworkName"] = null;
        JsonObject pending = recipient["pending"]!.AsArray()[0]!.AsObject();
        pending["name"] = null;
        pending["description"] = new string('D', 600);
        pending["story"] = new string('S', 800);
        pending["propertyText"] = new string('P', 700);
        pending["payload"] = new string('L', 800);
        JsonArray history = recipient["history"]!.AsArray();
        history[0]!.AsObject()["text"] = null;
        history[1]!.AsObject()["text"] = new string('T', 700);
        JsonObject collection = root["collection"]!.AsArray()[0]!.AsObject();
        collection["name"] = null;
        collection["description"] = new string('C', 700);

        GiftSaveState parsed = GiftSaveState.FromJson(root.ToJsonString());
        GiftState restored = parsed.ToState(GiftingTestKit.FastPolicy());
        Assert.True(restored.Ledger.TryGet(recipientId, out GiftLedgerEntry? entry));
        Assert.NotNull(entry);
        Assert.Equal(string.Empty, entry!.RecipientName);
        Assert.Equal(string.Empty, entry.SocialNetworkName);
        Assert.Equal(string.Empty, entry.Pending[0].Name);
        Assert.Equal(400, entry.Pending[0].Description.Length);
        Assert.Equal(500, entry.Pending[0].Story.Length);
        Assert.Equal(300, entry.Pending[0].PropertyText.Length);
        Assert.Equal(400, entry.Pending[0].Payload.Length);
        Assert.Equal(string.Empty, entry.History[0].Text);
        Assert.Equal(300, entry.History[1].Text.Length);
        Assert.Equal(string.Empty, restored.Collection.Gifts[0].Name);
        Assert.Equal(400, restored.Collection.Gifts[0].Description.Length);
    }

    [Fact]
    public void Save_PreservesPendingQueue_AndCollectsAfterRestore()
    {
        var policy = GiftingTestKit.FastPolicy(
            delaySeconds: 100,
            cooldownSeconds: 0,
            forgetAfterSeconds: 10_000);
        var service = new GiftService(GiftingTestKit.WorldSeed, policy: policy);
        service.Give(GiftingTestKit.Offer(GiftingTestKit.Tribal(), GiftingTestKit.Water(), 1_000L));
        string json = GiftSaveState.ToJson(service.State);

        GiftState restoredState = GiftSaveState.FromJson(json).ToState(policy);
        var restored = new GiftService(GiftingTestKit.WorldSeed, restoredState, policy);
        GiftCollectResult early = restored.Collect(1001UL, 1_099L);
        Assert.False(early.Any);

        GiftCollectResult collected = restored.Collect(1001UL, 1_100L);
        Assert.True(collected.Any);
        Assert.Single(collected.Gifts);
        ulong collectedId = collected.Gifts[0].Gift.Id;
        Assert.Single(restored.State.Collection.Gifts);
        Assert.Equal(1, restored.State.Stats.ReciprocalQueued);
        Assert.Equal(1, restored.State.Stats.ReciprocalCollected);

        GiftEvaluation second = restored.Give(
            GiftingTestKit.Offer(GiftingTestKit.Tribal(), GiftingTestKit.Water(), 1_110L));
        Assert.True(second.ReciprocalQueued);
        Assert.True(restored.State.Ledger.TryGet(1001UL, out GiftLedgerEntry? entry));
        Assert.Single(entry!.Pending);
        Assert.NotEqual(collectedId, entry.Pending[0].Id);
        Assert.Equal(2, entry.ReciprocalsQueued);
    }
}
