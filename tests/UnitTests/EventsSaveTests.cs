using System;
using System.Collections.Generic;
using System.IO;
using DarkSpace.Core.Events;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты сохранения/восстановления EventDirectorSaveState и защиты от битых данных.</summary>
public sealed class EventsSaveTests
{
    [Fact]
    public void SaveLoad_RoundTrip_PreservesStateAndContinuesIdentically()
    {
        EventDirectorConfig config = EventsTestKit.OpenConfig(maxEvents: 64, maxActive: 1, minGap: 45, heavySilence: 90);
        EventContext context = EventsTestKit.Context(EventLocation.Flight);
        EventDirector original = EventDirector.Create(EventsTestKit.Seed, runIndex: 5, startTickSeconds: 300, config);
        for (int i = 0; i < 3; i++)
        {
            Assert.True(original.TryDrawNext(context, out EventInstance? resolved));
            Assert.NotNull(resolved);
            original.ResolveChoice(resolved!, i % resolved!.Choices.Count);
            original.AdvanceTo(original.NowSeconds + 500);
        }

        Assert.True(original.TryDrawNext(context, out EventInstance? active));
        Assert.NotNull(active);
        Assert.Single(original.ActiveInstances);

        string json = original.WriteState();
        EventDirector restored = EventDirector.ReadState(json, config);
        Assert.Equal(json, restored.WriteState());
        Assert.Equal(EventsTestKit.Seed, restored.WorldSeed);
        Assert.Equal(5, restored.RunIndex);
        Assert.Equal(300, restored.StartTickSeconds);
        Assert.Equal(original.EventSeed, restored.EventSeed);
        Assert.Equal(original.NowSeconds, restored.NowSeconds);
        Assert.Equal(original.DrawCount, restored.DrawCount);
        Assert.Equal(original.OutcomeCount, restored.OutcomeCount);
        Assert.Equal(original.ReshuffleCount, restored.ReshuffleCount);
        Assert.Equal(original.LastDrawnCardId, restored.LastDrawnCardId);
        Assert.Equal(original.NextDrawAllowedSecond, restored.NextDrawAllowedSecond);
        Assert.Equal(original.DeckRemaining, restored.DeckRemaining);
        Assert.Equal(original.GetDeck(), restored.GetDeck());
        Assert.Equal(original.GetPlayedCardIds(), restored.GetPlayedCardIds());
        Assert.Single(restored.ActiveInstances);
        EventInstance restoredActive = restored.ActiveInstances[0];
        Assert.Equal(active!.InstanceId, restoredActive.InstanceId);
        Assert.Equal(active.CardId, restoredActive.CardId);
        Assert.Equal(active.Title, restoredActive.Title);
        Assert.Equal(active.Category, restoredActive.Category);
        Assert.Equal(active.Rarity, restoredActive.Rarity);
        Assert.Equal(active.Severity, restoredActive.Severity);
        Assert.Equal(active.Location, restoredActive.Location);
        Assert.Equal(active.DrawnAtSecond, restoredActive.DrawnAtSecond);
        Assert.Equal(active.ExpiresAtSecond, restoredActive.ExpiresAtSecond);
        Assert.Equal(active.TelegraphText, restoredActive.TelegraphText);
        Assert.Equal(active.Choices.Count, restoredActive.Choices.Count);
        Assert.Equal(active.Choices[0].Id, restoredActive.Choices[0].Id);

        EventOutcome originalOutcome = original.ResolveChoice(original.ActiveInstances[0], 1);
        EventOutcome restoredOutcome = restored.ResolveChoice(restored.ActiveInstances[0], 1);
        Assert.Equal(originalOutcome.ToInvariantString(), restoredOutcome.ToInvariantString());

        for (int i = 0; i < 12; i++)
        {
            original.AdvanceTo(original.NowSeconds + 500);
            restored.AdvanceTo(restored.NowSeconds + 500);
            bool originalDrew = original.TryDrawNext(context, out EventInstance? oi);
            bool restoredDrew = restored.TryDrawNext(context, out EventInstance? ri);
            Assert.Equal(originalDrew, restoredDrew);
            if (!originalDrew)
            {
                Assert.Null(oi);
                Assert.Null(ri);
                continue;
            }

            Assert.NotNull(oi);
            Assert.NotNull(ri);
            Assert.Equal(oi!.InstanceId, ri!.InstanceId);
            Assert.Equal(oi.CardId, ri.CardId);
            Assert.Equal(oi.DrawnAtSecond, ri.DrawnAtSecond);
            int choice = i % oi.Choices.Count;
            EventOutcome a = original.ResolveChoice(oi, choice);
            EventOutcome b = restored.ResolveChoice(ri, choice);
            Assert.Equal(a.ToInvariantString(), b.ToInvariantString());
        }

        Assert.Equal(original.WriteState(), restored.WriteState());
        Assert.Equal(original.GetHistory().Count, restored.GetHistory().Count);

        EventDirector replay = EventDirector.Create(EventsTestKit.Seed, 5, 300, config);
        for (int i = 0; i < 3; i++)
        {
            Assert.True(replay.TryDrawNext(context, out EventInstance? resolved));
            replay.ResolveChoice(resolved!, i % resolved!.Choices.Count);
            replay.AdvanceTo(replay.NowSeconds + 500);
        }

        Assert.True(replay.TryDrawNext(context, out _));
        Assert.Equal(json, replay.WriteState());
    }

    [Fact]
    public void SaveLoad_AfterExpiry_TimeoutOutcomeMatches()
    {
        EventDirectorConfig config = EventsTestKit.OpenConfig();
        EventDirector original = EventDirector.Create(EventsTestKit.Seed, 0, 0, config);
        Assert.True(original.TryDrawNext(EventsTestKit.Context(EventLocation.Dock), out EventInstance? active));
        string json = original.WriteState();
        EventDirector restored = EventDirector.ReadState(json, config);
        Assert.Equal(original.ActiveInstances[0].ExpiresAtSecond, restored.ActiveInstances[0].ExpiresAtSecond);

        original.AdvanceTo(original.ActiveInstances[0].ExpiresAtSecond + 1);
        restored.AdvanceTo(restored.ActiveInstances[0].ExpiresAtSecond + 1);
        EventOutcome a = original.ResolveTimeout(original.ActiveInstances[0]);
        EventOutcome b = restored.ResolveTimeout(restored.ActiveInstances[0]);
        Assert.Equal(a.ToInvariantString(), b.ToInvariantString());
        Assert.True(a.TimedOut);
        Assert.True(b.TimedOut);
        Assert.Equal(a.ChoiceIndex, b.ChoiceIndex);
        Assert.Equal(active!.CardId, b.CardId);
    }

    [Fact]
    public void SaveLoad_WithInjectedClock_ContinuesFromExternalTime()
    {
        EventDirectorConfig config = EventsTestKit.OpenConfig();
        EventDirector original = EventDirector.Create(EventsTestKit.Seed, 0, 100, config);
        Assert.True(original.TryDrawNext(EventsTestKit.Context(EventLocation.Dock), out EventInstance? first));
        original.ResolveChoice(first!, 0);
        string json = original.WriteState();
        Assert.Equal(100, original.CaptureSave().ClockSeconds);

        long now = 900;
        EventDirector restored = EventDirector.ReadState(json, config, () => now);
        Assert.Equal(900, restored.NowSeconds);
        Assert.True(restored.TryDrawNext(EventsTestKit.Context(EventLocation.Dock), out EventInstance? second));
        Assert.NotNull(second);
        Assert.Equal(900, second!.DrawnAtSecond);

        EventDirector withoutClock = EventDirector.ReadState(json, config);
        Assert.Equal(100, withoutClock.NowSeconds);
    }

    [Fact]
    public void SaveLoad_QuietShiftWithZeroLimit_RoundTrips()
    {
        EventDirectorConfig config = EventsTestKit.OpenConfig(maxEvents: 0);
        EventDirector director = EventDirector.Create(EventsTestKit.Seed, 0, 0, config);
        Assert.False(director.TryDrawNext(EventsTestKit.Context(EventLocation.Flight), out _));
        string json = director.WriteState();
        EventDirector restored = EventDirector.ReadState(json, config);
        Assert.Equal(0, restored.Config.MaxEventsPerShift);
        Assert.Equal(EventCatalog.Count, restored.DeckRemaining);
        Assert.False(restored.TryDrawNext(EventsTestKit.Context(EventLocation.Flight), out _));
        Assert.Equal(json, restored.WriteState());
    }

    [Fact]
    public void SaveLoad_DefaultConfig_WorksWithoutExplicitConfig()
    {
        EventDirector director = EventDirector.Create(EventsTestKit.Seed);
        director.AdvanceTo(100);
        Assert.True(director.TryDrawNext(EventsTestKit.Context(EventLocation.Dock), out EventInstance? instance));
        string json = director.WriteState();
        EventDirector restored = EventDirector.ReadState(json);
        Assert.Equal(json, restored.WriteState());
        EventOutcome outcome = restored.ResolveChoice(restored.ActiveInstances[0], 0);
        Assert.Equal(instance!.CardId, outcome.CardId);
    }

    [Fact]
    public void FromJson_RejectsNullOrCorruptedJson()
    {
        Assert.Throws<ArgumentNullException>(() => EventDirectorSaveState.FromJson(null!));
        Assert.Throws<InvalidDataException>(() => EventDirectorSaveState.FromJson(string.Empty));
        Assert.Throws<InvalidDataException>(() => EventDirectorSaveState.FromJson("   "));
        Assert.Throws<InvalidDataException>(() => EventDirectorSaveState.FromJson("{not-json"));
        Assert.Throws<InvalidDataException>(() => EventDirectorSaveState.FromJson("null"));
        Assert.Throws<InvalidDataException>(() => EventDirectorSaveState.FromJson("[]"));
        Assert.Throws<InvalidDataException>(() => EventDirectorSaveState.FromJson("\"text\""));
        Assert.Throws<InvalidDataException>(() => EventDirector.ReadState("{}"));
        Assert.Throws<ArgumentNullException>(() => EventDirector.ReadState(null!));
        Assert.Throws<ArgumentNullException>(() => EventDirector.Restore(null!));
    }

    [Fact]
    public void Restore_RejectsCorruptedStateFields()
    {
        EventDirectorConfig config = EventsTestKit.OpenConfig(maxEvents: 64, maxActive: 2);
        EventDirector director = EventDirector.Create(EventsTestKit.Seed, 2, 100, config);
        EventContext context = EventsTestKit.Context(EventLocation.Dock);
        Assert.True(director.TryDrawNext(context, out EventInstance? first));
        director.ResolveChoice(first!, 0);
        director.AdvanceTo(200);
        Assert.True(director.TryDrawNext(context, out EventInstance? second));
        string json = director.WriteState();
        EventDirectorSaveState valid = EventDirectorSaveState.FromJson(json);
        Assert.Equal(json, EventDirectorSaveState.ToJson(valid));
        EventDirector.Restore(Clone(valid), config);

        AssertInvalid(Clone(valid), config, s => s.SchemaVersion = 99);
        AssertInvalid(Clone(valid), config, s => s.ContentVersion = 99);
        AssertInvalid(Clone(valid), config, s => s.RulesetVersion = 99);
        AssertInvalid(Clone(valid), config, s => s.RunIndex = -1);
        AssertInvalid(Clone(valid), config, s => s.StartTickSeconds = -1);
        AssertInvalid(Clone(valid), config, s => s.ClockSeconds = -1);
        AssertInvalid(Clone(valid), config, s => s.NextDrawAllowedSecond = -1);
        AssertInvalid(Clone(valid), config, s => s.ReshuffleCount = -1);
        AssertInvalid(Clone(valid), config, s => s.OutcomeCount = -1);
        AssertInvalid(Clone(valid), config, s => s.DrawCount += 1);
        AssertInvalid(Clone(valid), config, s => s.DrawCount = 999);
        AssertInvalid(Clone(valid), config, s => s.Deck = null!);
        AssertInvalid(Clone(valid), config, s => s.PlayedCardIds = null!);
        AssertInvalid(Clone(valid), config, s => s.Cooldowns = null!);
        AssertInvalid(Clone(valid), config, s => s.ActiveEvents = null!);
        AssertInvalid(Clone(valid), config, s => s.LastDrawnCardId = null!);
        AssertInvalid(Clone(valid), config, s => s.LastDrawnCardId = EventCatalog.InspectorId == s.LastDrawnCardId
            ? EventCatalog.FuelSweatId
            : EventCatalog.InspectorId);
        AssertInvalid(Clone(valid), config, s => s.Deck.Add("unknown.card"));
        AssertInvalid(Clone(valid), config, s => s.Deck.Add(s.Deck[0]));
        AssertInvalid(Clone(valid), config, s => s.PlayedCardIds[0] = "unknown.card");
        AssertInvalid(Clone(valid), config, s => s.PlayedCardIds.Add(s.PlayedCardIds[0]));
        AssertInvalid(Clone(valid), config, s => s.Cooldowns[0].CardId = "unknown.card");
        AssertInvalid(Clone(valid), config, s => s.Cooldowns[0].LastPlayedSecond = -1);
        AssertInvalid(Clone(valid), config, s => s.Cooldowns.Add(new EventDirectorSaveState.CardCooldownData
        {
            CardId = s.Cooldowns[0].CardId,
            LastPlayedSecond = 0,
        }));
        AssertInvalid(Clone(valid), config, s => s.ActiveEvents[0].CardId = "unknown.card");
        AssertInvalid(Clone(valid), config, s => s.ActiveEvents[0].InstanceId = 0);
        AssertInvalid(Clone(valid), config, s => s.ActiveEvents[0].InstanceId = s.DrawCount + 1);
        AssertInvalid(Clone(valid), config, s =>
        {
            EventCardDef card = EventCatalog.GetById(s.ActiveEvents[0].CardId);
            s.ActiveEvents[0].Location = FindDisallowedLocation(card);
        });
        AssertInvalid(Clone(valid), config, s => s.ActiveEvents[0].ExpiresAtSecond += 1);
        AssertInvalid(Clone(valid), config, s => s.ActiveEvents[0].DrawnAtSecond += 1);
        AssertInvalid(Clone(valid), config, s =>
        {
            EventDirectorSaveState.ActiveEventData copy = new()
            {
                InstanceId = s.ActiveEvents[0].InstanceId + 100,
                CardId = s.ActiveEvents[0].CardId,
                Location = s.ActiveEvents[0].Location,
                DrawnAtSecond = s.ActiveEvents[0].DrawnAtSecond,
                ExpiresAtSecond = s.ActiveEvents[0].ExpiresAtSecond,
            };
            s.ActiveEvents.Add(copy);
        });
        AssertInvalid(Clone(valid), config, s =>
        {
            string activeCardId = s.ActiveEvents[0].CardId;
            s.Cooldowns.RemoveAll(c => c.CardId == activeCardId);
        });
        AssertInvalid(Clone(valid), config, s => s.ActiveEvents[0] = null!);
        AssertInvalid(Clone(valid), config, s => s.Cooldowns.Clear());

        EventDirectorConfig tooSmall = EventsTestKit.OpenConfig(maxEvents: 1, maxActive: 1);
        Assert.Throws<InvalidDataException>(() => EventDirector.Restore(Clone(valid), tooSmall));

        EventDirectorConfig twoActiveConfig = EventsTestKit.OpenConfig(maxEvents: 64, maxActive: 2);
        EventDirector twoActiveDirector = EventDirector.Create(EventsTestKit.Seed, 2, 100, twoActiveConfig);
        Assert.True(twoActiveDirector.TryDrawNext(context, out _));
        Assert.True(twoActiveDirector.TryDrawNext(context, out _));
        Assert.Equal(2, twoActiveDirector.ActiveInstances.Count);
        EventDirectorSaveState twoActiveState = EventDirectorSaveState.FromJson(twoActiveDirector.WriteState());
        Assert.Throws<InvalidDataException>(() => EventDirector.Restore(
            twoActiveState,
            EventsTestKit.OpenConfig(maxEvents: 64, maxActive: 1)));

        EventDirector fresh = EventDirector.Create(EventsTestKit.Seed, 0, 0, config);
        EventDirectorSaveState freshState = EventDirectorSaveState.FromJson(fresh.WriteState());
        AssertInvalid(Clone(freshState), config, s => s.Deck.Clear());
        AssertInvalid(Clone(freshState), config, s => s.LastDrawnCardId = EventCatalog.InspectorId);
        AssertInvalid(Clone(freshState), config, s => s.ReshuffleCount = 1);
    }

    [Fact]
    public void Restore_RejectsVersionMismatch_ButAcceptsMatchingCustomVersions()
    {
        EventDirectorConfig v2 = new()
        {
            ContentVersion = 2,
            RulesetVersion = 3,
            MaxEventsPerShift = 32,
            MaxActiveEvents = 2,
            MinGapSeconds = 0,
            HeavySilenceSeconds = 0,
        };
        EventDirector director = EventDirector.Create(EventsTestKit.Seed, 0, 0, v2);
        Assert.True(director.TryDrawNext(EventsTestKit.Context(EventLocation.Flight), out EventInstance? instance));
        director.ResolveChoice(instance!, 0);
        string json = director.WriteState();

        Assert.Throws<InvalidDataException>(() => EventDirector.ReadState(json));
        Assert.Throws<InvalidDataException>(() => EventDirector.ReadState(json, EventsTestKit.OpenConfig()));
        Assert.Throws<InvalidDataException>(() => EventDirector.ReadState(
            json,
            new EventDirectorConfig { ContentVersion = 2, RulesetVersion = 4 }));
        EventDirector restored = EventDirector.ReadState(json, v2);
        Assert.Equal(json, restored.WriteState());
        Assert.Equal(2, restored.Config.ContentVersion);
        Assert.Equal(3, restored.Config.RulesetVersion);
    }

    private static EventDirectorSaveState Clone(EventDirectorSaveState state)
        => EventDirectorSaveState.FromJson(EventDirectorSaveState.ToJson(state));

    private static void AssertInvalid(
        EventDirectorSaveState state,
        EventDirectorConfig config,
        Action<EventDirectorSaveState> mutate)
    {
        mutate(state);
        Assert.Throws<InvalidDataException>(() => EventDirector.Restore(state, config));
    }

    private static EventLocation FindDisallowedLocation(EventCardDef card)
    {
        foreach (EventLocation location in Enum.GetValues<EventLocation>())
        {
            if ((card.Locations & EventCatalog.ToMask(location)) == 0)
            {
                return location;
            }
        }

        throw new InvalidOperationException($"У карты {card.Id} нет запрещённой локации.");
    }
}
