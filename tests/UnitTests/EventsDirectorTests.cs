using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Events;
using Xunit;

namespace DarkSpace.Tests.Unit;

internal static class EventsTestKit
{
    public const ulong Seed = 0x51A7UL;

    public static EventDirectorConfig OpenConfig(
        int maxEvents = 64,
        int maxActive = 1,
        int minGap = 0,
        int heavySilence = 0,
        int commonWeight = 1000,
        int uncommonWeight = 420,
        int rareWeight = 140)
        => new()
        {
            MaxEventsPerShift = maxEvents,
            MaxActiveEvents = maxActive,
            MinGapSeconds = minGap,
            HeavySilenceSeconds = heavySilence,
            RarityWeightCommon = commonWeight,
            RarityWeightUncommon = uncommonWeight,
            RarityWeightRare = rareWeight,
        };

    public static EventContext Context(EventLocation location, bool hasCargo = true)
        => EventContext.At(location, hasCargo, hasCargo ? 10 : 0);

    public static EventLocation FirstLocation(EventCardDef card)
    {
        foreach (EventLocation location in Enum.GetValues<EventLocation>())
        {
            if ((card.Locations & EventCatalog.ToMask(location)) != 0)
            {
                return location;
            }
        }

        throw new InvalidOperationException($"У карты {card.Id} нет локаций.");
    }

    public static (EventDirector Director, EventInstance Instance) FindFirstDraw(
        string cardId,
        EventLocation location,
        EventDirectorConfig config,
        int maxSeeds = 512)
    {
        for (ulong seed = 0; seed < (ulong)maxSeeds; seed++)
        {
            EventDirector director = EventDirector.Create(seed, 0, 0, config);
            if (director.TryDrawNext(Context(location, hasCargo: true), out EventInstance? instance)
                && instance is not null
                && instance.CardId == cardId)
            {
                return (director, instance);
            }
        }

        throw new InvalidOperationException($"Не удалось разыграть карту {cardId} за {maxSeeds} сидов.");
    }

    public static List<string> RunScript(
        ulong seed,
        int runIndex,
        long startTick,
        EventDirectorConfig config,
        int steps = 14)
    {
        var director = EventDirector.Create(seed, runIndex, startTick, config);
        var log = new List<string>();
        EventLocation[] locations =
        {
            EventLocation.Dock,
            EventLocation.Flight,
            EventLocation.Planet,
            EventLocation.Station,
        };
        for (int i = 0; i < steps; i++)
        {
            EventContext context = Context(locations[i % locations.Length], hasCargo: (i & 1) == 0);
            if (director.TryDrawNext(context, out EventInstance? instance) && instance is not null)
            {
                EventOutcome outcome = director.ResolveChoice(instance, i % instance.Choices.Count);
                log.Add(string.Create(
                    CultureInfo.InvariantCulture,
                    $"draw:{instance.InstanceId}|{instance.CardId}|{instance.Location}|{instance.DrawnAtSecond}|{instance.ExpiresAtSecond}|{instance.TelegraphText}"));
                log.Add("out:" + outcome.ToInvariantString());
            }
            else
            {
                log.Add(string.Create(
                    CultureInfo.InvariantCulture,
                    $"quiet:{director.DrawCount}|{director.DeckRemaining}|{director.NowSeconds}"));
            }

            director.AdvanceSeconds(311.0);
        }

        log.Add("json:" + director.WriteState());
        return log;
    }
}

/// <summary>Тесты детерминизма, контекста, колоды, редкости, кулдаунов, лимитов и выборов.</summary>
public sealed class EventsDirectorTests
{
    [Fact]
    public void Create_SetsSeedAndDefaults()
    {
        EventDirector director = EventDirector.Create(EventsTestKit.Seed);
        Assert.Equal(EventsTestKit.Seed, director.WorldSeed);
        Assert.Equal(0, director.RunIndex);
        Assert.Equal(0, director.StartTickSeconds);
        Assert.Equal(EventCatalog.Count, director.DeckRemaining);
        Assert.Equal(0, director.DrawCount);
        Assert.Equal(0L, director.OutcomeCount);
        Assert.Equal(0L, director.ReshuffleCount);
        Assert.Equal(string.Empty, director.LastDrawnCardId);
        Assert.Empty(director.ActiveInstances);
        Assert.Equal(45, director.Config.MinGapSeconds);
        Assert.Equal(6, director.Config.MaxEventsPerShift);
        Assert.Equal(director.EventSeed, EventSeeds.Root(EventsTestKit.Seed, 1, 1));
        Assert.Equal(EventSeeds.Root(EventsTestKit.Seed, 1, 1), EventSeeds.Root(EventsTestKit.Seed, 0, -5));
        Assert.NotEqual(
            EventSeeds.Root(EventsTestKit.Seed, 1, 1),
            EventSeeds.Root(EventsTestKit.Seed, 1, 2));
    }

    [Fact]
    public void SameSeedRunAndTimeline_ProducesIdenticalDrawsOutcomesAndJson()
    {
        EventDirectorConfig config = EventsTestKit.OpenConfig(minGap: 45, heavySilence: 90);
        List<string> first = EventsTestKit.RunScript(EventsTestKit.Seed, runIndex: 3, startTick: 200, config);
        List<string> second = EventsTestKit.RunScript(EventsTestKit.Seed, runIndex: 3, startTick: 200, config);
        Assert.Equal(first.Count, second.Count);
        for (int i = 0; i < first.Count; i++)
        {
            Assert.Equal(first[i], second[i]);
        }

        Assert.Contains(first, line => line.StartsWith("draw:", StringComparison.Ordinal));
        Assert.Contains(first, line => line.StartsWith("out:", StringComparison.Ordinal));
    }

    [Fact]
    public void DifferentSeedOrRunIndexOrStartTick_ChangesDeckAndScript()
    {
        EventDirectorConfig config = EventsTestKit.OpenConfig();
        List<string> baseline = EventsTestKit.RunScript(EventsTestKit.Seed, 0, 0, config);
        Assert.NotEqual(baseline, EventsTestKit.RunScript(0x7777UL, 0, 0, config));
        Assert.NotEqual(baseline, EventsTestKit.RunScript(EventsTestKit.Seed, 1, 0, config));
        Assert.NotEqual(baseline, EventsTestKit.RunScript(EventsTestKit.Seed, 0, 120, config));
        Assert.NotEqual(
            EventDirector.Create(EventsTestKit.Seed, 0, 0, config).GetDeck(),
            EventDirector.Create(EventsTestKit.Seed, 0, 120, config).GetDeck());
    }

    [Fact]
    public void InternalClock_IsDeterministic_SanitizesNaNAndNegativeValues()
    {
        var director = EventDirector.Create(EventsTestKit.Seed, 0, 100, EventsTestKit.OpenConfig());
        Assert.Equal(100, director.NowSeconds);
        Assert.Equal(0, director.AdvanceTo(50));
        Assert.Equal(0, director.AdvanceTo(-10));
        Assert.Equal(100, director.NowSeconds);
        Assert.Equal(0, director.AdvanceSeconds(double.NaN));
        Assert.Equal(0, director.AdvanceSeconds(double.PositiveInfinity));
        Assert.Equal(0, director.AdvanceSeconds(double.NegativeInfinity));
        Assert.Equal(0, director.AdvanceSeconds(-25.0));
        Assert.Equal(0, director.AdvanceSeconds(0.0));
        Assert.Equal(0, director.AdvanceSeconds(0.4));
        Assert.Equal(100, director.NowSeconds);
        Assert.Equal(20, director.AdvanceSeconds(20.9));
        Assert.Equal(120, director.NowSeconds);
        Assert.Equal(30, director.AdvanceTo(150));
        Assert.Equal(150, director.NowSeconds);

        EventDirector viaTo = EventDirector.Create(EventsTestKit.Seed, 0, 100, EventsTestKit.OpenConfig());
        EventDirector viaSeconds = EventDirector.Create(EventsTestKit.Seed, 0, 100, EventsTestKit.OpenConfig());
        viaTo.AdvanceTo(150);
        viaSeconds.AdvanceSeconds(50.0);
        Assert.True(viaTo.TryDrawNext(EventsTestKit.Context(EventLocation.Dock), out EventInstance? a));
        Assert.True(viaSeconds.TryDrawNext(EventsTestKit.Context(EventLocation.Dock), out EventInstance? b));
        Assert.NotNull(a);
        Assert.NotNull(b);
        Assert.Equal(a!.DrawnAtSecond, b!.DrawnAtSecond);
        Assert.Equal(a.CardId, b.CardId);
        Assert.Equal(a.ExpiresAtSecond, b.ExpiresAtSecond);
        Assert.Equal(150, a.DrawnAtSecond);
        Assert.Equal(a.DrawnAtSecond + EventCatalog.GetById(a.CardId).DurationSeconds, a.ExpiresAtSecond);
    }

    [Fact]
    public void InjectedClock_ControlsNowAndDrawTimestamps()
    {
        long now = 500;
        EventDirector director = EventDirector.Create(
            EventsTestKit.Seed,
            runIndex: 0,
            startTickSeconds: 100,
            EventsTestKit.OpenConfig(),
            clock: () => now);
        Assert.Equal(500, director.NowSeconds);
        Assert.True(director.TryDrawNext(EventsTestKit.Context(EventLocation.Dock), out EventInstance? instance));
        Assert.NotNull(instance);
        Assert.Equal(500, instance!.DrawnAtSecond);
        Assert.Equal(500, director.CaptureSave().ClockSeconds);

        now = -50;
        Assert.Equal(0, director.NowSeconds);
        Assert.False(director.TryDrawNext(EventsTestKit.Context(EventLocation.Dock), out _));

        now = 1000;
        Assert.Equal(1000, director.NowSeconds);
        now = 600;
        Assert.Equal(600, director.NowSeconds);
    }

    [Fact]
    public void Create_NormalizesNegativeSeedInputsAndConfig()
    {
        var config = new EventDirectorConfig
        {
            ContentVersion = -3,
            RulesetVersion = 0,
            MaxEventsPerShift = -10,
            MaxActiveEvents = -1,
            MinGapSeconds = -50,
            HeavySilenceSeconds = -1,
            RarityWeightCommon = 0,
            RarityWeightUncommon = -100,
            RarityWeightRare = 9999999,
        };
        var options = new EventDirectorOptions
        {
            WorldSeed = EventsTestKit.Seed,
            RunIndex = -7,
            StartTickSeconds = -50,
            Config = config,
            Clock = () => -5,
        };
        EventDirector director = EventDirector.Configure(options);
        Assert.Equal(0, director.RunIndex);
        Assert.Equal(0, director.StartTickSeconds);
        Assert.Equal(0, director.NowSeconds);
        Assert.Equal(1, director.Config.ContentVersion);
        Assert.Equal(1, director.Config.RulesetVersion);
        Assert.Equal(0, director.Config.MaxEventsPerShift);
        Assert.Equal(1, director.Config.MaxActiveEvents);
        Assert.Equal(0, director.Config.MinGapSeconds);
        Assert.Equal(0, director.Config.HeavySilenceSeconds);
        Assert.Equal(1, director.Config.RarityWeightCommon);
        Assert.Equal(1, director.Config.RarityWeightUncommon);
        Assert.Equal(EventDirectorConfig.MaxRarityWeight, director.Config.RarityWeightRare);
        Assert.Equal(1, director.Config.GetRarityWeight((EventRarity)99));

        Assert.False(director.TryDrawNext(EventsTestKit.Context(EventLocation.Dock), out EventInstance? instance));
        Assert.Null(instance);
        Assert.Throws<ArgumentNullException>(() => EventDirector.Configure(null!));
    }

    [Fact]
    public void Context_FiltersByLocationAndCargo_AndAllCardsAreReachableAcrossSeeds()
    {
        EventDirectorConfig config = EventsTestKit.OpenConfig();
        EventLocation[] locations =
        {
            EventLocation.Dock,
            EventLocation.Flight,
            EventLocation.Planet,
            EventLocation.Station,
        };
        var found = new Dictionary<string, int>(StringComparer.Ordinal);
        var foundWithoutCargo = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < EventCatalog.Count; i++)
        {
            found[EventCatalog.All[i].Id] = 0;
        }

        for (ulong seed = 0; seed < 32; seed++)
        {
            foreach (EventLocation location in locations)
            {
                foreach (bool hasCargo in new[] { true, false })
                {
                    EventDirector director = EventDirector.Create(seed, 0, 0, config);
                    EventContext context = EventsTestKit.Context(location, hasCargo);
                    for (int step = 0; step < 14; step++)
                    {
                        if (director.TryDrawNext(context, out EventInstance? instance) && instance is not null)
                        {
                            EventCardDef card = EventCatalog.GetById(instance.CardId);
                            Assert.Equal(location, instance.Location);
                            Assert.NotEqual(EventLocationMask.None, card.Locations & EventCatalog.ToMask(location));
                            if (card.RequiresCargo)
                            {
                                Assert.True(hasCargo, "Карта с RequiresCargo не должна выпадать без груза.");
                            }

                            if (hasCargo)
                            {
                                found[card.Id]++;
                            }
                            else
                            {
                                Assert.False(card.RequiresCargo);
                                foundWithoutCargo.Add(card.Id);
                            }

                            EventOutcome outcome = director.ResolveChoice(instance, 0);
                            Assert.Equal(instance.CardId, outcome.CardId);
                        }

                        director.AdvanceTo(director.NowSeconds + 500);
                    }
                }
            }
        }

        foreach (KeyValuePair<string, int> pair in found)
        {
            Assert.True(pair.Value > 0, $"Карта {pair.Key} недостижима на наборе сидов.");
        }

        Assert.DoesNotContain(EventCatalog.CargoShiftId, foundWithoutCargo);
        Assert.Contains(EventCatalog.InspectorId, foundWithoutCargo);
    }

    [Fact]
    public void InvalidLocationOrNegativeContextValues_AreSafe()
    {
        EventDirector director = EventDirector.Create(EventsTestKit.Seed, 0, 0, EventsTestKit.OpenConfig());
        var invalid = new EventContext { Location = (EventLocation)42, HasCargo = true, CargoUnits = -5 };
        Assert.Equal(0, invalid.Normalize().CargoUnits);
        Assert.Equal(EventLocationMask.None, invalid.LocationMask);
        Assert.False(director.TryDrawNext(invalid, out EventInstance? instance));
        Assert.Null(instance);
        Assert.Equal(0, director.DrawCount);
        Assert.Equal(EventCatalog.Count, director.DeckRemaining);
        Assert.False(director.TryDrawNext(new EventContext { Location = (EventLocation)(-1) }, out _));
    }

    [Fact]
    public void DeckCycle_DrawsEachEligibleCardOnce_ThenReshufflesDeterministicallyWithoutImmediateRepeat()
    {
        EventDirectorConfig config = EventsTestKit.OpenConfig();
        EventDirector director = EventDirector.Create(EventsTestKit.Seed, 0, 0, config);
        EventContext context = EventsTestKit.Context(EventLocation.Flight);
        var firstCycle = new List<string>();
        var deckBefore = director.GetDeck();
        Assert.Equal(EventCatalog.Count, deckBefore.Count);

        for (int i = 0; i < 5; i++)
        {
            Assert.True(director.TryDrawNext(context, out EventInstance? instance));
            Assert.NotNull(instance);
            EventCardDef card = EventCatalog.GetById(instance!.CardId);
            Assert.NotEqual(EventLocationMask.None, card.Locations & EventLocationMask.Flight);
            Assert.DoesNotContain(instance.CardId, firstCycle);
            firstCycle.Add(instance.CardId);
            director.ResolveChoice(instance, 0);
            Assert.Equal(0L, director.ReshuffleCount);
            director.AdvanceTo(director.NowSeconds + 500);
        }

        Assert.Equal(5, firstCycle.Count);
        Assert.Contains(EventCatalog.FuelSweatId, firstCycle);
        Assert.Contains(EventCatalog.CargoShiftId, firstCycle);
        Assert.Contains(EventCatalog.BloodlessTollId, firstCycle);
        Assert.Contains(EventCatalog.MeteorQueueId, firstCycle);
        Assert.Contains(EventCatalog.QuietPassengerId, firstCycle);

        string lastOfFirstCycle = firstCycle[4];
        Assert.True(director.TryDrawNext(context, out EventInstance? next));
        Assert.NotNull(next);
        Assert.Equal(1L, director.ReshuffleCount);
        Assert.NotEqual(lastOfFirstCycle, next!.CardId);
        Assert.NotEqual(deckBefore, director.GetDeck());
        var deckAfterReshuffle = director.GetDeck();
        string sixthCardId = next.CardId;

        EventDirector repeat = EventDirector.Create(EventsTestKit.Seed, 0, 0, config);
        EventContext repeatContext = EventsTestKit.Context(EventLocation.Flight);
        for (int i = 0; i < 5; i++)
        {
            Assert.True(repeat.TryDrawNext(repeatContext, out EventInstance? instance));
            repeat.ResolveChoice(instance!, 0);
            repeat.AdvanceTo(repeat.NowSeconds + 500);
        }

        Assert.True(repeat.TryDrawNext(repeatContext, out EventInstance? repeatNext));
        Assert.NotNull(repeatNext);
        Assert.Equal(1L, repeat.ReshuffleCount);
        Assert.Equal(sixthCardId, repeatNext!.CardId);
        Assert.Equal(deckAfterReshuffle, repeat.GetDeck());

        EventDirector otherSeed = EventDirector.Create(0x7777UL, 0, 0, config);
        Assert.NotEqual(deckBefore, otherSeed.GetDeck());
    }

    [Fact]
    public void Cooldowns_BlockEarlyRepeat_AndUnblockExactlyAfterCooldown()
    {
        EventDirectorConfig config = EventsTestKit.OpenConfig();
        EventDirector director = EventDirector.Create(EventsTestKit.Seed, 0, 0, config);
        EventContext context = EventsTestKit.Context(EventLocation.Flight);
        var drawnAtZero = new HashSet<string>(StringComparer.Ordinal);

        for (int i = 0; i < 5; i++)
        {
            Assert.True(director.TryDrawNext(context, out EventInstance? instance));
            Assert.NotNull(instance);
            Assert.True(drawnAtZero.Add(instance!.CardId));
            Assert.Equal(0, instance.DrawnAtSecond);
            director.ResolveChoice(instance, 0);
        }

        Assert.Equal(5, drawnAtZero.Count);
        Assert.False(director.TryDrawNext(context, out EventInstance? blocked));
        Assert.Null(blocked);
        Assert.Equal(0L, director.ReshuffleCount);
        Assert.Equal(5, director.DrawCount);

        director.AdvanceTo(119);
        Assert.False(director.TryDrawNext(context, out _));
        director.AdvanceTo(120);
        Assert.True(director.TryDrawNext(context, out EventInstance? unlocked));
        Assert.NotNull(unlocked);
        Assert.Equal(1L, director.ReshuffleCount);
        Assert.True(
            unlocked!.CardId == EventCatalog.FuelSweatId || unlocked.CardId == EventCatalog.CargoShiftId,
            $"На 120-й секунде ожидались карты с кулдауном 120, а выпала {unlocked.CardId}.");
        Assert.Equal(120, unlocked.DrawnAtSecond);
    }

    [Fact]
    public void CooldownInvariant_HoldsAcrossManySeedsAndReshuffles()
    {
        EventDirectorConfig config = EventsTestKit.OpenConfig();
        for (ulong seed = 0; seed < 16; seed++)
        {
            EventDirector director = EventDirector.Create(seed, 0, 0, config);
            EventContext context = EventsTestKit.Context(seed % 2 == 0 ? EventLocation.Flight : EventLocation.Dock);
            var lastPlayed = new Dictionary<string, long>(StringComparer.Ordinal);
            for (int step = 0; step < 48; step++)
            {
                if (director.TryDrawNext(context, out EventInstance? instance) && instance is not null)
                {
                    EventCardDef card = EventCatalog.GetById(instance.CardId);
                    if (lastPlayed.TryGetValue(card.Id, out long last))
                    {
                        Assert.True(
                            instance.DrawnAtSecond - last >= card.CooldownSeconds,
                            $"Кулдаун {card.Id} нарушен: {last} -> {instance.DrawnAtSecond}.");
                    }

                    lastPlayed[card.Id] = instance.DrawnAtSecond;
                    director.ResolveChoice(instance, 0);
                }

                director.AdvanceSeconds(30.0);
            }

            Assert.True(director.DrawCount > 0);
            Assert.True(director.ReshuffleCount > 0);
        }
    }

    [Fact]
    public void ShiftLimit_StopsDrawingAfterConfiguredCount()
    {
        EventDirectorConfig config = EventsTestKit.OpenConfig(maxEvents: 3);
        EventDirector director = EventDirector.Create(EventsTestKit.Seed, 0, 0, config);
        EventContext context = EventsTestKit.Context(EventLocation.Flight);
        for (int i = 0; i < 3; i++)
        {
            Assert.True(director.TryDrawNext(context, out EventInstance? instance));
            Assert.NotNull(instance);
            director.ResolveChoice(instance!, 0);
            director.AdvanceTo(director.NowSeconds + 500);
        }

        Assert.Equal(3, director.DrawCount);
        Assert.Equal(3L, director.OutcomeCount);
        Assert.False(director.TryDrawNext(context, out EventInstance? beyond));
        Assert.Null(beyond);
        Assert.Equal(3, director.DrawCount);
        Assert.Equal(3, director.GetPlayedCardIds().Count);
    }

    [Fact]
    public void ActiveLimit_AndGap_HoldBetweenDraws()
    {
        EventDirectorConfig config = EventsTestKit.OpenConfig(maxEvents: 10, minGap: 45, heavySilence: 120);
        EventDirector director = EventDirector.Create(EventsTestKit.Seed, 0, 0, config);
        EventContext context = EventsTestKit.Context(EventLocation.Dock);
        director.AdvanceTo(100);
        Assert.True(director.TryDrawNext(context, out EventInstance? first));
        Assert.NotNull(first);
        Assert.Equal(100 + 45, director.NextDrawAllowedSecond);
        Assert.Equal(100, first!.DrawnAtSecond);

        director.AdvanceTo(110);
        Assert.False(director.TryDrawNext(context, out _));
        Assert.Single(director.ActiveInstances);

        EventOutcome outcome = director.ResolveChoice(first, 0);
        Assert.Equal(110, outcome.ResolvedAtSecond);
        Assert.Empty(director.ActiveInstances);
        director.AdvanceTo(144);
        Assert.False(director.TryDrawNext(context, out _));
        director.AdvanceTo(145);
        Assert.True(director.TryDrawNext(context, out EventInstance? second));
        Assert.NotNull(second);
        Assert.Equal(145, second!.DrawnAtSecond);
    }

    [Fact]
    public void HeavyCard_AppliesHeavySilence_AndBlocksAnotherHeavyWhileActive()
    {
        EventDirectorConfig silenceConfig = EventsTestKit.OpenConfig(
            maxEvents: 10,
            maxActive: 2,
            minGap: 10,
            heavySilence: 120);
        (EventDirector heavyDirector, EventInstance heavyInstance) = EventsTestKit.FindFirstDraw(
            EventCatalog.MeteorQueueId,
            EventLocation.Flight,
            silenceConfig);
        Assert.Equal(EventSeverity.Heavy, heavyInstance.Severity);
        Assert.Equal(120, heavyDirector.Config.HeavySilenceSeconds);
        Assert.Equal(heavyInstance.DrawnAtSecond + 120, heavyDirector.NextDrawAllowedSecond);
        heavyDirector.ResolveChoice(heavyInstance, 0);
        heavyDirector.AdvanceTo(heavyInstance.DrawnAtSecond + 119);
        Assert.False(heavyDirector.TryDrawNext(EventsTestKit.Context(EventLocation.Flight), out _));
        heavyDirector.AdvanceTo(heavyInstance.DrawnAtSecond + 120);
        Assert.True(heavyDirector.TryDrawNext(EventsTestKit.Context(EventLocation.Flight), out EventInstance? afterSilence));
        Assert.NotNull(afterSilence);
        Assert.NotEqual(EventSeverity.Heavy, afterSilence!.Severity);

        EventDirectorConfig blockConfig = EventsTestKit.OpenConfig(maxEvents: 10, maxActive: 2);
        (EventDirector blockDirector, EventInstance activeHeavy) = EventsTestKit.FindFirstDraw(
            EventCatalog.MeteorQueueId,
            EventLocation.Flight,
            blockConfig);
        blockDirector.AdvanceTo(1000);
        Assert.True(blockDirector.TryDrawNext(EventsTestKit.Context(EventLocation.Flight), out EventInstance? second));
        Assert.NotNull(second);
        Assert.Equal(2, blockDirector.ActiveInstances.Count);
        Assert.Equal(activeHeavy.InstanceId, blockDirector.ActiveInstances[0].InstanceId);
        Assert.NotEqual(EventSeverity.Heavy, second!.Severity);
    }

    [Fact]
    public void RarityWeights_BiasDeckOrder_AndAreConfigurable()
    {
        EventDirectorConfig defaults = EventsTestKit.OpenConfig();
        int commonFirst = 0;
        int uncommonFirst = 0;
        int rareFirst = 0;
        int boostedRareFirst = 0;
        EventDirectorConfig rareBoost = EventsTestKit.OpenConfig(commonWeight: 1, uncommonWeight: 1, rareWeight: 100000);
        for (ulong seed = 0; seed < 128; seed++)
        {
            EventCardDef first = EventCatalog.GetById(EventDirector.Create(seed, 0, 0, defaults).GetDeck()[0]);
            switch (first.Rarity)
            {
                case EventRarity.Common:
                    commonFirst++;
                    break;
                case EventRarity.Uncommon:
                    uncommonFirst++;
                    break;
                case EventRarity.Rare:
                    rareFirst++;
                    break;
            }

            EventCardDef boosted = EventCatalog.GetById(EventDirector.Create(seed, 0, 0, rareBoost).GetDeck()[0]);
            if (boosted.Rarity == EventRarity.Rare)
            {
                boostedRareFirst++;
            }
        }

        Assert.True(commonFirst > uncommonFirst, $"common={commonFirst}, uncommon={uncommonFirst}");
        Assert.True(uncommonFirst > rareFirst, $"uncommon={uncommonFirst}, rare={rareFirst}");
        Assert.True(rareFirst > 0, "Редкие карты должны иногда оказываться первыми.");
        Assert.True(boostedRareFirst > rareFirst, $"boosted={boostedRareFirst}, default={rareFirst}");
        Assert.True(boostedRareFirst > 64, $"boosted={boostedRareFirst}");

        EventDirectorConfig commonBoost = EventsTestKit.OpenConfig(commonWeight: 100000, uncommonWeight: 1, rareWeight: 1);
        int boostedCommonFirst = 0;
        for (ulong seed = 0; seed < 64; seed++)
        {
            EventCardDef boostedCommon = EventCatalog.GetById(
                EventDirector.Create(seed, 0, 0, commonBoost).GetDeck()[0]);
            if (boostedCommon.Rarity == EventRarity.Common)
            {
                boostedCommonFirst++;
            }
        }

        Assert.Equal(64, boostedCommonFirst);
        Assert.NotEqual(
            EventDirector.Create(EventsTestKit.Seed, 0, 0, defaults).GetDeck(),
            EventDirector.Create(EventsTestKit.Seed, 0, 0, rareBoost).GetDeck());
    }

    [Fact]
    public void ResolveChoice_ReturnsCatalogEffects_AndRejectsInvalidOrRepeatedChoice()
    {
        EventDirectorConfig config = EventsTestKit.OpenConfig();
        EventCardDef toll = EventCatalog.GetById(EventCatalog.BloodlessTollId);
        (EventDirector Director, EventInstance Instance) found = EventsTestKit.FindFirstDraw(
            toll.Id,
            EventLocation.Flight,
            config);

        Assert.Throws<ArgumentNullException>(() => found.Director.ResolveChoice(null!, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => found.Director.ResolveChoice(found.Instance, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => found.Director.ResolveChoice(found.Instance, toll.Choices.Count));
        Assert.Single(found.Director.ActiveInstances);

        for (int choiceIndex = 0; choiceIndex < toll.Choices.Count; choiceIndex++)
        {
            (EventDirector director, EventInstance instance) = EventsTestKit.FindFirstDraw(
                toll.Id,
                EventLocation.Flight,
                config);
            EventChoiceDef choice = toll.Choices[choiceIndex];
            EventOutcome outcome = director.ResolveChoice(instance, choiceIndex);
            Assert.Equal(instance.InstanceId, outcome.InstanceId);
            Assert.Equal(toll.Id, outcome.CardId);
            Assert.Equal(choiceIndex, outcome.ChoiceIndex);
            Assert.Equal(choice.Id, outcome.ChoiceId);
            Assert.Equal(choice.Text, outcome.ChoiceText);
            Assert.False(outcome.TimedOut);
            Assert.Equal(instance.DrawnAtSecond, outcome.DrawnAtSecond);
            Assert.Equal(instance.DrawnAtSecond, outcome.ResolvedAtSecond);
            Assert.Equal(choice.SummaryText, outcome.SummaryText);
            Assert.Equal($"{toll.Id}.{choice.Id}", outcome.Code);
            Assert.Equal(choice.Effects.Count, outcome.Effects.Count);
            Assert.Same(choice.Effects, outcome.Effects);
            Assert.Equal(director.NowSeconds, outcome.ResolvedAtSecond);
            Assert.Equal(SumChoice(choice, EventEffectKind.CreditsDelta), outcome.CreditsDelta);
            Assert.Equal(SumChoice(choice, EventEffectKind.FuelDelta), outcome.FuelDelta);
            Assert.Equal(SumChoice(choice, EventEffectKind.CargoShift), outcome.CargoShiftUnits);
            Assert.Equal(SumChoice(choice, EventEffectKind.DelaySeconds), outcome.DelaySeconds);
            Assert.Empty(director.ActiveInstances);
            Assert.Equal(1L, director.OutcomeCount);
            Assert.Single(director.GetHistory());
            Assert.Throws<InvalidOperationException>(() => director.ResolveChoice(instance, 0));
            Assert.Throws<InvalidOperationException>(() => director.ResolveTimeout(instance));
        }

        (EventDirector payDirector, EventInstance payInstance) = EventsTestKit.FindFirstDraw(
            toll.Id,
            EventLocation.Flight,
            config);
        EventOutcome pay = payDirector.ResolveChoice(payInstance, 0);
        Assert.Equal(-80, pay.CreditsDelta);
        Assert.Equal(0, pay.FuelDelta);
        Assert.Equal(0, pay.CargoShiftUnits);
        Assert.Equal(0, pay.DelaySeconds);
        Assert.Equal(EventEffectKind.Notice, pay.Effects[0].Kind);
        Assert.Equal(pay.SummaryText, pay.Effects[0].Text);

        (EventDirector cargoDirector, EventInstance cargoInstance) = EventsTestKit.FindFirstDraw(
            toll.Id,
            EventLocation.Flight,
            config);
        EventOutcome giveCargo = cargoDirector.ResolveChoice(cargoInstance, 1);
        Assert.Equal(2, giveCargo.CargoShiftUnits);
    }

    [Fact]
    public void ResolveTimeout_UsesPassiveChoiceForAllCards_AndEnforcesWindow()
    {
        EventDirectorConfig config = EventsTestKit.OpenConfig();
        for (int i = 0; i < EventCatalog.Count; i++)
        {
            EventCardDef card = EventCatalog.GetById(EventCatalog.All[i].Id);
            EventLocation location = EventsTestKit.FirstLocation(card);
            (EventDirector director, EventInstance instance) = EventsTestKit.FindFirstDraw(card.Id, location, config);
            Assert.Throws<InvalidOperationException>(() => director.ResolveTimeout(instance));
            Assert.Throws<ArgumentNullException>(() => director.ResolveTimeout(null!));

            EventOutcome early = director.ResolveChoice(instance, 0);
            Assert.Equal(0, early.ChoiceIndex);

            (EventDirector lateDirector, EventInstance lateInstance) = EventsTestKit.FindFirstDraw(card.Id, location, config);
            lateDirector.AdvanceTo(lateInstance.ExpiresAtSecond);
            Assert.Throws<InvalidOperationException>(() => lateDirector.ResolveTimeout(lateInstance));
            EventOutcome atEdge = lateDirector.ResolveChoice(lateInstance, 0);
            Assert.False(atEdge.TimedOut);

            (EventDirector timeoutDirector, EventInstance timeoutInstance) = EventsTestKit.FindFirstDraw(card.Id, location, config);
            timeoutDirector.AdvanceTo(timeoutInstance.ExpiresAtSecond + 1);
            Assert.Throws<InvalidOperationException>(() => timeoutDirector.ResolveChoice(timeoutInstance, 0));
            EventOutcome timeout = timeoutDirector.ResolveTimeout(timeoutInstance);
            EventChoiceDef passive = card.Choices[card.TimeoutChoiceIndex];
            Assert.True(timeout.TimedOut);
            Assert.Equal(card.TimeoutChoiceIndex, timeout.ChoiceIndex);
            Assert.Equal(passive.Id, timeout.ChoiceId);
            Assert.Equal(passive.SummaryText, timeout.SummaryText);
            Assert.Equal($"{card.Id}.{passive.Id}", timeout.Code);
            Assert.Equal(timeoutInstance.ExpiresAtSecond + 1, timeout.ResolvedAtSecond);
            Assert.Throws<InvalidOperationException>(() => timeoutDirector.ResolveTimeout(timeoutInstance));
            Assert.Throws<InvalidOperationException>(() => timeoutDirector.ResolveChoice(timeoutInstance, 0));
        }
    }

    [Fact]
    public void OutcomesAndJson_AreCultureInvariant_AndHistoryIsBounded()
    {
        CultureInfo originalCulture = CultureInfo.CurrentCulture;
        CultureInfo originalUiCulture = CultureInfo.CurrentUICulture;
        try
        {
            EventDirectorConfig config = EventsTestKit.OpenConfig(minGap: 45, heavySilence: 90);
            CultureInfo.CurrentCulture = new CultureInfo("ru-RU");
            CultureInfo.CurrentUICulture = new CultureInfo("ru-RU");
            List<string> ru = EventsTestKit.RunScript(EventsTestKit.Seed, 2, 50, config);

            CultureInfo.CurrentCulture = new CultureInfo("en-US");
            CultureInfo.CurrentUICulture = new CultureInfo("en-US");
            List<string> us = EventsTestKit.RunScript(EventsTestKit.Seed, 2, 50, config);

            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
            List<string> invariant = EventsTestKit.RunScript(EventsTestKit.Seed, 2, 50, config);

            Assert.Equal(ru, us);
            Assert.Equal(ru, invariant);
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
            CultureInfo.CurrentUICulture = originalUiCulture;
        }

        EventDirector director = EventDirector.Create(EventsTestKit.Seed, 0, 0, EventsTestKit.OpenConfig());
        EventContext context = EventsTestKit.Context(EventLocation.Flight);
        for (int i = 0; i < 12; i++)
        {
            Assert.True(director.TryDrawNext(context, out EventInstance? instance));
            director.ResolveChoice(instance!, 0);
            director.AdvanceTo(director.NowSeconds + 500);
        }

        Assert.Equal(8, director.GetHistory().Count);
        Assert.Equal(12L, director.OutcomeCount);
        EventOutcome last = director.GetHistory()[7];
        Assert.Equal(12, last.InstanceId);
    }

    private static int SumChoice(EventChoiceDef choice, EventEffectKind kind)
    {
        int total = 0;
        for (int i = 0; i < choice.Effects.Count; i++)
        {
            if (choice.Effects[i].Kind == kind)
            {
                total += choice.Effects[i].Value;
            }
        }

        return total;
    }
}
