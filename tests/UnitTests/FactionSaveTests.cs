using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using DarkSpace.Core.Factions;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты JSON-сохранения фракций, валидации повреждённых данных и запрещённых API.</summary>
public sealed class FactionSaveTests
{
    [Fact]
    public void Save_RoundTrip_IsByteIdentical_AndRestoresAllState()
    {
        FactionSystem source = CreateRichSystem();
        FactionSaveState captured = source.CaptureSave();
        string json = source.ToJson();
        Assert.Equal(json, source.WriteState());
        Assert.Equal(json, FactionSaveState.ToJson(captured));

        FactionSystem restored = FactionSystem.Restore(captured, FactionTestKit.OpenConfig());
        Assert.Equal(json, restored.ToJson());
        FactionSystem fromJson = FactionSystem.ReadJson(json, FactionTestKit.OpenConfig());
        Assert.Equal(json, fromJson.ToJson());
        Assert.Equal(json, FactionSystem.ReadJson(fromJson.ToJson(), FactionTestKit.OpenConfig()).ToJson());

        Assert.Equal(source.WorldSeed, restored.WorldSeed);
        Assert.Equal(source.CurrentSecond, restored.CurrentSecond);
        Assert.Equal(source.NextCheckSecond, restored.NextCheckSecond);
        Assert.Equal(source.EventSequence, restored.EventSequence);
        Assert.Equal(source.EventsInWindow, restored.EventsInWindow);
        Assert.Equal(source.State.GetActorIds(), restored.State.GetActorIds());
        Assert.Equal(source.State.ActiveEvents.Select(item => item.ToInvariantString()),
            restored.State.ActiveEvents.Select(item => item.ToInvariantString()));
        Assert.Equal(source.State.ActiveEffects.Select(item => item.ToInvariantString()),
            restored.State.ActiveEffects.Select(item => item.ToInvariantString()));
        Assert.NotEmpty(restored.State.ActiveEvents);
        Assert.NotEmpty(restored.State.ActiveEffects);
        Assert.Empty(restored.State.RecentOutcomes);

        foreach (FactionId faction in Enum.GetValues<FactionId>())
        {
            Assert.Equal(source.GetReputation(faction), restored.GetReputation(faction));
            Assert.Equal(source.GetReputation(faction, "clan:ash"), restored.GetReputation(faction, "clan:ash"));
            Assert.Equal(source.GetLeaderIndex(faction), restored.GetLeaderIndex(faction));
            Assert.Equal(source.GetLeaderName(faction), restored.GetLeaderName(faction));
            Assert.Equal(source.State.GetLastLeaderChangeSecond(faction), restored.State.GetLastLeaderChangeSecond(faction));
            foreach (FactionId other in Enum.GetValues<FactionId>())
            {
                Assert.Equal(source.GetRelation(faction, other), restored.GetRelation(faction, other));
            }

            foreach (FactionEventType eventType in Enum.GetValues<FactionEventType>())
            {
                Assert.Equal(
                    source.State.GetLastTriggeredSecond(eventType),
                    restored.State.GetLastTriggeredSecond(eventType));
            }
        }

    }

    [Fact]
    public void Save_FreshState_RoundTrips()
    {
        FactionSystem fresh = FactionSystem.Create(FactionTestKit.DefaultSeed);
        string json = fresh.ToJson();
        FactionSystem restored = FactionSystem.ReadJson(json);
        Assert.Equal(json, restored.ToJson());
        Assert.Equal(6, restored.CaptureSnapshot().Factions.Count);
        Assert.Single(restored.State.GetActorIds());
        Assert.Empty(restored.State.ActiveEvents);
        Assert.Empty(restored.State.ActiveEffects);
    }

    [Fact]
    public void Save_ContinuesDeterministicallyAfterRestore()
    {
        FactionSystem source = CreateRichSystem();
        string initialJson = source.ToJson();
        FactionSystem restored = FactionSystem.ReadJson(initialJson, FactionTestKit.OpenConfig());

        for (int step = 0; step < 5; step++)
        {
            long target = source.CurrentSecond + 90;
            foreach (FactionSystem system in new[] { source, restored })
            {
                FactionAdvanceResult result = system.AdvanceTo(target, FactionTestKit.SystemA);
                IReadOnlyList<FactionEventInstance> active = system.State.ActiveEvents;
                for (int i = 0; i < active.Count; i++)
                {
                    int choiceIndex = (int)(active[i].EventId % (ulong)active[i].Choices.Count);
                    system.ResolveEventChoice(active[i], choiceIndex, step % 2 == 0 ? null : "clan:ash");
                }

                system.ApplyReputation(FactionId.FreeTradersGuild, 7, "clan:ash");
                Assert.Equal(result.CurrentSecond, system.CurrentSecond);
            }

            Assert.Equal(source.ToJson(), restored.ToJson());
            FactionSystemSnapshot sourceSnapshot = source.CaptureSnapshot("clan:ash");
            FactionSystemSnapshot restoredSnapshot = restored.CaptureSnapshot("clan:ash");
            Assert.Equal(sourceSnapshot.CurrentSecond, restoredSnapshot.CurrentSecond);
            Assert.Equal(
                sourceSnapshot.Factions.Select(f => f.Reputation),
                restoredSnapshot.Factions.Select(f => f.Reputation));
            Assert.Equal(
                sourceSnapshot.ActiveEffects.Select(e => e.EffectId),
                restoredSnapshot.ActiveEffects.Select(e => e.EffectId));
        }

        Assert.NotEqual(initialJson, source.ToJson());
    }

    [Fact]
    public void Save_BrokenJson_ThrowsInvalidDataException()
    {
        Assert.Throws<ArgumentNullException>(() => FactionSaveState.ToJson(null!));
        Assert.Throws<ArgumentNullException>(() => FactionSaveState.FromJson(null!));
        Assert.Throws<ArgumentNullException>(() => FactionSystem.Restore(null!));
        Assert.Throws<ArgumentNullException>(() => FactionSystem.ReadJson(null!));

        string[] broken = { string.Empty, "   ", "{", "null", "[]", "\"text\"", "{\"SchemaVersion\":1" };
        foreach (string json in broken)
        {
            Assert.Throws<InvalidDataException>(() => FactionSaveState.FromJson(json));
            Assert.Throws<InvalidDataException>(() => FactionSystem.ReadJson(json));
        }
    }

    [Fact]
    public void Save_InvalidSchemaVersionsAndCounters_ThrowInvalidDataException()
    {
        AssertInvalid(state => state.SchemaVersion = 2);
        AssertInvalid(state => state.SchemaVersion = 0);
        AssertInvalid(state => state.ContentVersion = 2);
        AssertInvalid(state => state.RulesetVersion = 2);
        AssertInvalid(state => state.CurrentSecond = -1);
        AssertInvalid(state => state.NextCheckSecond = -1);
        AssertInvalid(state => state.WindowStartSecond = -1);
        AssertInvalid(state => state.CurrentSecond = 119);
        AssertInvalid(state => state.WindowStartSecond = state.CurrentSecond + 1);
        AssertInvalid(state => state.NextCheckSecond = state.CurrentSecond - 1);
        AssertInvalid(state => state.EventsInWindow = -1);
        AssertInvalid(state => state.EventsInWindow = 999);
        AssertInvalid(state => state.EventsInWindow = state.EventSequence + 1);
        AssertInvalid(state => state.EventSequence = -1);
    }

    [Fact]
    public void Save_InvalidRelations_ThrowInvalidDataException()
    {
        AssertInvalid(state => state.Relations = null!);
        AssertInvalid(state => state.Relations = new int[35]);
        AssertInvalid(state => state.Relations = new int[37]);
        AssertInvalid(state => state.Relations[0] = 1);
        AssertInvalid(state => state.Relations[1] = 1001);
        AssertInvalid(state => state.Relations[1] = -1001);
        AssertInvalid(state => state.Relations[1] = 123);
        AssertInvalid(state => state.Relations[2] = 123);
        AssertInvalid(state => state.Relations[7] = 123);
    }

    [Fact]
    public void Save_InvalidActors_ThrowInvalidDataException()
    {
        AssertInvalid(state => state.Actors = null!);
        AssertInvalid(state => state.Actors.Clear());
        AssertInvalid(state => state.Actors.Add(null!));
        AssertInvalid(state => state.Actors.Add(new FactionSaveState.ActorSaveData
        {
            ActorId = "player",
            Reputation = new[] { 0, 0, 0, 0, 0, 0 },
        }));
        AssertInvalid(state => state.Actors.RemoveAll(actor => actor.ActorId == FactionState.PlayerActorId));
        AssertInvalid(state => state.Actors[0].ActorId = string.Empty);
        AssertInvalid(state => state.Actors[0].ActorId = "   ");
        AssertInvalid(state => state.Actors[0].ActorId = new string('a', FactionState.MaxActorIdLength + 1));
        AssertInvalid(state => state.Actors[0].Reputation = null!);
        AssertInvalid(state => state.Actors[0].Reputation = new int[5]);
        AssertInvalid(state => state.Actors[0].Reputation[0] = 1001);
        AssertInvalid(state => state.Actors[0].Reputation[1] = -1001);
        AssertInvalid(state => state.Actors.Add(new FactionSaveState.ActorSaveData
        {
            ActorId = "player",
            Reputation = new int[6],
        }));
    }

    [Fact]
    public void Save_InvalidPolitics_ThrowInvalidDataException()
    {
        AssertInvalid(state => state.Politics = null!);
        AssertInvalid(state => state.Politics.RemoveAt(0));
        AssertInvalid(state => state.Politics.Add(new FactionSaveState.FactionPoliticsSaveData
        {
            Faction = FactionId.OrderOfKeepers,
            LeaderIndex = 0,
            LeaderName = FactionCatalog.GetById(FactionId.OrderOfKeepers).LeaderCandidates[0],
            LastLeaderChangeSecond = 0,
        }));
        AssertInvalid(state => state.Politics[0] = null!);
        AssertInvalid(state => state.Politics[0].Faction = (FactionId)99);
        AssertInvalid(state => state.Politics[0].LeaderIndex = -1);
        AssertInvalid(state => state.Politics[0].LeaderIndex = 99);
        AssertInvalid(state => state.Politics[0].LeaderName = "Никто");
        AssertInvalid(state => state.Politics[0].LeaderName = null!);
        AssertInvalid(state => state.Politics[0].LastLeaderChangeSecond = -1);
        AssertInvalid(state => state.Politics[0].LastLeaderChangeSecond = state.CurrentSecond + 1);
    }

    [Fact]
    public void Save_InvalidCooldowns_ThrowInvalidDataException()
    {
        AssertInvalid(state => state.Cooldowns = null!);
        AssertInvalid(state => state.Cooldowns.Add(null!));
        AssertInvalid(state => state.Cooldowns.Add(new FactionSaveState.CooldownSaveData
        {
            EventType = (FactionEventType)99,
            LastTriggeredSecond = 0,
        }));
        AssertInvalid(state => state.Cooldowns.Add(new FactionSaveState.CooldownSaveData
        {
            EventType = state.Cooldowns[0].EventType,
            LastTriggeredSecond = 0,
        }));
        AssertInvalid(state => state.Cooldowns[0].LastTriggeredSecond = -1);
        AssertInvalid(state => state.Cooldowns[0].LastTriggeredSecond = state.CurrentSecond + 1);
    }

    [Fact]
    public void Save_InvalidActiveEvents_ThrowInvalidDataException()
    {
        AssertInvalid(state => state.ActiveEvents = null!);
        AssertInvalid(state => state.ActiveEvents.Add(null!));
        AssertInvalid(state => state.ActiveEvents[0].EventId = 0);
        AssertInvalid(state => state.ActiveEvents.Add(CloneEvent(state.ActiveEvents[0])));
        AssertInvalid(state => state.ActiveEvents[0].Type = (FactionEventType)99);
        AssertInvalid(state => state.ActiveEvents[0].Faction = (FactionId)99);
        AssertInvalid(state => state.ActiveEvents[0].RivalFaction = state.ActiveEvents[0].Faction);
        AssertInvalid(state => state.ActiveEvents[0].RivalFaction = (FactionId)99);
        AssertInvalid(state => state.ActiveEvents[0].GalaxyIndex = -1);
        AssertInvalid(state => state.ActiveEvents[0].SystemIndex = -1);
        AssertInvalid(state => state.ActiveEvents[0].CreatedSecond = -1);
        AssertInvalid(state => state.ActiveEvents[0].CreatedSecond = state.CurrentSecond + 1);
        AssertInvalid(state => state.ActiveEvents[0].ChoiceExpiresSecond += 1);
        AssertInvalid(state => state.ActiveEvents[0].ChoiceExpiresSecond = state.CurrentSecond - 1);
        AssertInvalid(state =>
        {
            FactionSaveState.ActiveEventSaveData item = state.ActiveEvents[0];
            item.Type = FactionEventType.Schism;
            item.Faction = FactionId.RustRaiders;
            item.RivalFaction = FactionId.OrderOfKeepers;
            item.CreatedSecond = state.CurrentSecond;
            item.ChoiceExpiresSecond = state.CurrentSecond + FactionCatalog.GetEventDefinition(FactionEventType.Schism).ChoiceWindowSeconds;
        });
    }

    [Fact]
    public void Save_InvalidActiveEffects_ThrowInvalidDataException()
    {
        AssertInvalid(state => state.ActiveEffects = null!);
        AssertInvalid(state => state.ActiveEffects.Add(null!));
        AssertInvalid(state => state.ActiveEffects[0].EffectId = 0);
        AssertInvalid(state => state.ActiveEffects.Add(CloneEffect(state.ActiveEffects[0])));
        AssertInvalid(state => state.ActiveEffects[0].SourceEventId = 0);
        AssertInvalid(state => state.ActiveEffects[0].EventType = (FactionEventType)99);
        AssertInvalid(state => state.ActiveEffects[0].EventType = FactionEventType.Election);
        AssertInvalid(state => state.ActiveEffects[0].Faction = (FactionId)99);
        AssertInvalid(state => state.ActiveEffects[0].GalaxyIndex = -1);
        AssertInvalid(state => state.ActiveEffects[0].SystemIndex = -1);
        AssertInvalid(state => state.ActiveEffects[0].CommodityId = -2);
        AssertInvalid(state => state.ActiveEffects[0].CommodityId = 17);
        AssertInvalid(state => state.ActiveEffects[0].CreatedSecond = -1);
        AssertInvalid(state => state.ActiveEffects[0].CreatedSecond = state.CurrentSecond + 1);
        AssertInvalid(state => state.ActiveEffects[0].ExpiresSecond = state.ActiveEffects[0].CreatedSecond);
        AssertInvalid(state => state.ActiveEffects[0].ExpiresSecond = state.CurrentSecond);
        AssertInvalid(state => state.ActiveEffects[0].PriceBiasPermille = 2001);
        AssertInvalid(state => state.ActiveEffects[0].PriceBiasPermille = -2001);
        AssertInvalid(state => state.ActiveEffects[0].TariffPermille = -1);
        AssertInvalid(state => state.ActiveEffects[0].TariffPermille = 1001);
        AssertInvalid(state => state.ActiveEffects[0].MissionRewardBiasPermille = 2001);
        AssertInvalid(state => state.ActiveEffects[0].MissionRewardBiasPermille = -2001);
        AssertInvalid(state => state.ActiveEffects[0].Label = string.Empty);
        AssertInvalid(state => state.ActiveEffects[0].Label = null!);
        AssertInvalid(state => state.ActiveEffects[0].Label = new string('x', 257));
        AssertInvalid(state =>
        {
            while (state.ActiveEffects.Count <= 256)
            {
                FactionSaveState.ActiveEffectSaveData clone = CloneEffect(state.ActiveEffects[0]);
                clone.EffectId = (ulong)(state.ActiveEffects.Count + 1000);
                state.ActiveEffects.Add(clone);
            }
        });
    }

    [Fact]
    public void Save_JsonIsCultureIndependent()
    {
        CultureInfo originalCulture = CultureInfo.CurrentCulture;
        CultureInfo originalUiCulture = CultureInfo.CurrentUICulture;
        try
        {
            string russian = RunCultureScenario(CultureInfo.GetCultureInfo("ru-RU"));
            string english = RunCultureScenario(CultureInfo.GetCultureInfo("en-US"));
            string invariant = RunCultureScenario(CultureInfo.InvariantCulture);
            Assert.Equal(russian, english);
            Assert.Equal(russian, invariant);
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
            CultureInfo.CurrentUICulture = originalUiCulture;
        }
    }

    [Fact]
    public void CoreFactionSources_DoNotUseSystemClockRandomGuidOrStringHash()
    {
        string? root = Phase2TestKit.FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root), "Не найден корень репозитория (DarkSpace.sln).");
        string factionDirectory = Path.Combine(root!, "src", "Core", "Factions");
        Assert.True(Directory.Exists(factionDirectory), "Не найдена папка src/Core/Factions.");
        string[] files = Directory.GetFiles(factionDirectory, "*.cs", SearchOption.TopDirectoryOnly);
        Assert.NotEmpty(files);
        string[] forbidden =
        {
            "DateTime.Now",
            "DateTime.UtcNow",
            "DateTimeOffset.Now",
            "DateTimeOffset.UtcNow",
            "System.Random",
            "new Random(",
            "Random.Shared",
            "Guid.NewGuid",
            "GetHashCode",
        };
        foreach (string file in files)
        {
            string text = File.ReadAllText(file);
            foreach (string token in forbidden)
            {
                Assert.DoesNotContain(token, text, StringComparison.Ordinal);
            }
        }
    }

    private static string RunCultureScenario(CultureInfo culture)
    {
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
        FactionSystem system = CreateRichSystem();
        system.AdvanceTo(system.CurrentSecond + 120, FactionTestKit.SystemA);
        IReadOnlyList<FactionEventInstance> active = system.State.ActiveEvents;
        for (int i = 0; i < active.Count; i++)
        {
            system.ResolveEventChoice(active[i], 0);
        }

        return system.ToJson();
    }

    private static FactionSystem CreateRichSystem()
    {
        FactionConfig config = FactionTestKit.OpenConfig();
        (FactionSystem system, FactionEventInstance election) = FactionTestKit.CreateWithEvent(
            FactionEventType.Election,
            config: config);
        system.AdvanceTo(10);
        system.ResolveEventChoice(election, 1);
        system.ApplyReputation(FactionId.OrderOfKeepers, 250);
        system.ApplyReputation(FactionId.OrderOfKeepers, -700, "clan:ash");
        system.ApplyRelationChange(FactionId.OrderOfKeepers, FactionId.VoidSyndicate, 200);
        Assert.True(system.TryGenerateEvent(60, FactionTestKit.SystemA, out FactionEventInstance? firstPending));
        Assert.NotNull(firstPending);
        Assert.True(system.TryGenerateEvent(120, FactionTestKit.SystemA, out FactionEventInstance? secondPending));
        Assert.NotNull(secondPending);
        Assert.NotEmpty(system.State.ActiveEvents);
        Assert.NotEmpty(system.State.ActiveEffects);
        return system;
    }

    private static void AssertInvalid(Action<FactionSaveState> mutate)
    {
        FactionConfig config = FactionTestKit.OpenConfig();
        FactionSystem source = CreateRichSystem();
        FactionSaveState state = FactionSaveState.FromJson(source.ToJson());
        mutate(state);
        Assert.Throws<InvalidDataException>(() => FactionSystem.Restore(state, config));
    }

    private static FactionSaveState.ActiveEventSaveData CloneEvent(FactionSaveState.ActiveEventSaveData source)
        => new()
        {
            EventId = source.EventId,
            Type = source.Type,
            Faction = source.Faction,
            RivalFaction = source.RivalFaction,
            GalaxyIndex = source.GalaxyIndex,
            SystemIndex = source.SystemIndex,
            CreatedSecond = source.CreatedSecond,
            ChoiceExpiresSecond = source.ChoiceExpiresSecond,
        };

    private static FactionSaveState.ActiveEffectSaveData CloneEffect(FactionSaveState.ActiveEffectSaveData source)
        => new()
        {
            EffectId = source.EffectId,
            SourceEventId = source.SourceEventId,
            EventType = source.EventType,
            Faction = source.Faction,
            GalaxyIndex = source.GalaxyIndex,
            SystemIndex = source.SystemIndex,
            CommodityId = source.CommodityId,
            CreatedSecond = source.CreatedSecond,
            ExpiresSecond = source.ExpiresSecond,
            PriceBiasPermille = source.PriceBiasPermille,
            TariffPermille = source.TariffPermille,
            MissionRewardBiasPermille = source.MissionRewardBiasPermille,
            BlocksTrade = source.BlocksTrade,
            UnlocksForbidden = source.UnlocksForbidden,
            Label = source.Label,
        };
}
