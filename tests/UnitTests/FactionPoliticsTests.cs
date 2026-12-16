using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using DarkSpace.Core.Factions;
using Xunit;

namespace DarkSpace.Tests.Unit;

internal static class FactionTestKit
{
    public const ulong DefaultSeed = 0x51A7UL;

    public static readonly FactionSystemKey SystemA = new(0, 12);

    public static readonly FactionSystemKey SystemB = new(1, 7);

    public static FactionConfig OpenConfig(
        int maxActiveEvents = 8,
        int maxEventsPerWindow = 32,
        int budgetWindowSeconds = 3600,
        int eventChancePermille = 1000,
        int maxEventChecksPerAdvance = 4096,
        int eventCheckIntervalSeconds = 60)
        => new()
        {
            MaxActiveEvents = maxActiveEvents,
            MaxEventsPerWindow = maxEventsPerWindow,
            BudgetWindowSeconds = budgetWindowSeconds,
            EventChancePermille = eventChancePermille,
            MaxEventChecksPerAdvance = maxEventChecksPerAdvance,
            EventCheckIntervalSeconds = eventCheckIntervalSeconds,
        };

    public static int FindChoiceIndex(FactionEventInstance instance, string choiceId)
    {
        for (int i = 0; i < instance.Choices.Count; i++)
        {
            if (string.Equals(instance.Choices[i].Id, choiceId, StringComparison.Ordinal))
            {
                return i;
            }
        }

        throw new InvalidOperationException($"У события {instance.Type} нет варианта {choiceId}.");
    }

    public static (FactionSystem System, FactionEventInstance Event) CreateWithEvent(
        FactionEventType type,
        FactionId? requiredFaction = null,
        FactionSystemKey? systemKey = null,
        ulong worldSeed = DefaultSeed,
        FactionConfig? config = null,
        int maxAttempts = 4096)
    {
        FactionConfig effective = (config ?? OpenConfig()).Normalize();
        FactionSystemKey key = systemKey ?? SystemA;
        for (int attempt = 0; attempt < maxAttempts; attempt++)
        {
            ulong seed = unchecked(worldSeed + ((ulong)attempt * 0x9E3779B97F4A7C15UL));
            FactionSystem system = FactionSystem.Create(seed, effective);
            if (system.TryGenerateEvent(0, key, out FactionEventInstance? instance)
                && instance is not null
                && instance.Type == type
                && (requiredFaction is null || instance.Faction == requiredFaction.Value))
            {
                return (system, instance);
            }
        }

        throw new InvalidOperationException($"Не удалось найти событие {type} за {maxAttempts} попыток.");
    }

    public static List<string> RunPoliticsScript(ulong seed, FactionConfig config, FactionSystemKey systemKey, int steps = 8)
    {
        var system = FactionSystem.Create(seed, config);
        var log = new List<string>();
        long[] chunks = { 60, 75, 45, 120, 90 };
        for (int i = 0; i < steps; i++)
        {
            FactionAdvanceResult result = system.AdvanceTo(system.CurrentSecond + chunks[i % chunks.Length], systemKey);
            log.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"adv:{system.CurrentSecond}|{result.ChecksPerformed}|{result.BudgetExhausted}|{result.GeneratedEvents.Count}|{result.ResolvedOutcomes.Count}"));
            foreach (FactionEventInstance generated in result.GeneratedEvents)
            {
                log.Add("gen:" + generated.ToInvariantString());
            }

            IReadOnlyList<FactionEventInstance> active = system.State.ActiveEvents;
            for (int a = 0; a < active.Count; a++)
            {
                FactionEventInstance instance = active[a];
                int choiceIndex = (int)(instance.EventId % (ulong)instance.Choices.Count);
                FactionEventOutcome outcome = system.ResolveEventChoice(
                    instance,
                    choiceIndex,
                    a % 2 == 0 ? null : "clan:script");
                log.Add("out:" + outcome.ToInvariantString());
            }

            foreach (FactionId faction in Enum.GetValues<FactionId>())
            {
                FactionDefinition definition = FactionCatalog.GetById(faction);
                int commodityId = definition.FavoriteCommodities[0];
                FactionTradeModifiers modifiers = system.GetTradeModifiers(
                    faction,
                    commodityId,
                    "clan:script",
                    systemKey);
                log.Add(string.Create(
                    CultureInfo.InvariantCulture,
                    $"mod:{faction}:{modifiers.Available}:{modifiers.BuyPricePermille}:{modifiers.SellPricePermille}:{modifiers.TariffPermille}:{modifiers.MissionRewardPermille}:{modifiers.ActivePriceBiasPermille}:{modifiers.ActiveMissionBiasPermille}:{modifiers.ForbiddenUnlocked}"));
            }
        }

        log.Add("json:" + system.ToJson());
        return log;
    }
}

/// <summary>Тесты детерминированного генератора политических событий, выборов, бюджета и снимков.</summary>
public sealed class FactionPoliticsTests
{
    [Fact]
    public void TwoIdenticalRuns_ProduceSameEventsOutcomesModifiersAndJson()
    {
        FactionConfig config = FactionTestKit.OpenConfig(
            maxActiveEvents: 4,
            maxEventsPerWindow: 32,
            budgetWindowSeconds: 900,
            eventChancePermille: 1000,
            maxEventChecksPerAdvance: 64,
            eventCheckIntervalSeconds: 30);
        List<string> first = FactionTestKit.RunPoliticsScript(FactionTestKit.DefaultSeed, config, FactionTestKit.SystemA);
        List<string> second = FactionTestKit.RunPoliticsScript(FactionTestKit.DefaultSeed, config, FactionTestKit.SystemA);
        Assert.Equal(first.Count, second.Count);
        for (int i = 0; i < first.Count; i++)
        {
            Assert.Equal(first[i], second[i]);
        }

        Assert.Contains(first, line => line.StartsWith("gen:", StringComparison.Ordinal));
        Assert.Contains(first, line => line.StartsWith("out:", StringComparison.Ordinal));

        List<string> otherSeed = FactionTestKit.RunPoliticsScript(
            FactionTestKit.DefaultSeed + 1UL,
            config,
            FactionTestKit.SystemA);
        Assert.NotEqual(first, otherSeed);

        List<string> otherSystem = FactionTestKit.RunPoliticsScript(
            FactionTestKit.DefaultSeed,
            config,
            FactionTestKit.SystemB);
        Assert.NotEqual(first, otherSystem);
    }

    [Fact]
    public void TryGenerateEvent_ReachesAllSevenEventTypesAcrossSeeds()
    {
        FactionConfig config = FactionTestKit.OpenConfig(
            maxActiveEvents: 8,
            maxEventsPerWindow: 32,
            budgetWindowSeconds: 86400,
            eventChancePermille: 1000,
            maxEventChecksPerAdvance: 256,
            eventCheckIntervalSeconds: 30);
        var seen = new HashSet<FactionEventType>();
        for (int attempt = 0; attempt < 4096 && seen.Count < 7; attempt++)
        {
            ulong seed = unchecked(FactionTestKit.DefaultSeed + ((ulong)attempt * 0x9E3779B97F4A7C15UL));
            FactionSystem system = FactionSystem.Create(seed, config);
            if (system.TryGenerateEvent(0, FactionTestKit.SystemA, out FactionEventInstance? instance)
                && instance is not null)
            {
                seen.Add(instance.Type);
                Assert.Contains(FactionCatalog.GetById(instance.Faction).Name, instance.Title, StringComparison.Ordinal);
                Assert.NotEmpty(instance.TelegraphText);
                Assert.NotEmpty(instance.Choices);
                Assert.InRange(instance.DefaultChoiceIndex, 0, instance.Choices.Count - 1);
                Assert.NotEqual(0UL, instance.EventId);
                Assert.Equal(FactionTestKit.SystemA, instance.System);
                Assert.Equal(FactionCatalog.GetEventDefinition(instance.Type).ChoiceWindowSeconds,
                    instance.ChoiceExpiresSecond - instance.CreatedSecond);
            }
        }

        Assert.Equal(7, seen.Count);
        Assert.Contains(FactionEventType.Strike, seen);
        Assert.Contains(FactionEventType.Election, seen);
        Assert.Contains(FactionEventType.Schism, seen);
        Assert.Contains(FactionEventType.PirateRaid, seen);
        Assert.Contains(FactionEventType.Blockade, seen);
        Assert.Contains(FactionEventType.Tariff, seen);
        Assert.Contains(FactionEventType.GoldRush, seen);
    }

    [Fact]
    public void Cooldowns_PreventRepeatingSameTypeBeforeCatalogCooldown()
    {
        FactionConfig config = FactionTestKit.OpenConfig(
            maxActiveEvents: 8,
            maxEventsPerWindow: 32,
            budgetWindowSeconds: 86400,
            eventChancePermille: 1000,
            maxEventChecksPerAdvance: 4096,
            eventCheckIntervalSeconds: 30);
        var system = FactionSystem.Create(FactionTestKit.DefaultSeed, config);
        var lastByType = new Dictionary<FactionEventType, long>();
        int total = 0;
        int repeats = 0;
        for (long target = 30; target <= 7200; target += 30)
        {
            FactionAdvanceResult result = system.AdvanceTo(target, FactionTestKit.SystemA);
            foreach (FactionEventInstance generated in result.GeneratedEvents)
            {
                total++;
                if (lastByType.TryGetValue(generated.Type, out long previous))
                {
                    int cooldown = FactionCatalog.GetEventDefinition(generated.Type).CooldownSeconds;
                    Assert.True(
                        generated.CreatedSecond - previous >= cooldown,
                        $"Тип {generated.Type} повторился через {generated.CreatedSecond - previous} с при кулдауне {cooldown} с.");
                    repeats++;
                }

                lastByType[generated.Type] = generated.CreatedSecond;
            }

            IReadOnlyList<FactionEventInstance> active = system.State.ActiveEvents;
            for (int i = 0; i < active.Count; i++)
            {
                system.ResolveEventChoice(active[i], 0);
            }
        }

        Assert.InRange(total, 20, 32);
        Assert.True(repeats > 0, "За длинный прогон должны быть повторы типов после кулдауна.");
        Assert.NotEmpty(lastByType);
    }

    [Fact]
    public void AdvanceBudget_LimitsChecksPerCall_AndResumesToSameState()
    {
        FactionConfig boundedConfig = FactionTestKit.OpenConfig(
            maxActiveEvents: 8,
            maxEventsPerWindow: 32,
            budgetWindowSeconds: 86400,
            eventChancePermille: 1000,
            maxEventChecksPerAdvance: 1,
            eventCheckIntervalSeconds: 30);
        FactionConfig unboundedConfig = FactionTestKit.OpenConfig(
            maxActiveEvents: 8,
            maxEventsPerWindow: 32,
            budgetWindowSeconds: 86400,
            eventChancePermille: 1000,
            maxEventChecksPerAdvance: 4096,
            eventCheckIntervalSeconds: 30);
        var bounded = FactionSystem.Create(FactionTestKit.DefaultSeed, boundedConfig);
        var unbounded = FactionSystem.Create(FactionTestKit.DefaultSeed, unboundedConfig);

        const long target = 1800;
        FactionAdvanceResult current = bounded.AdvanceTo(target, FactionTestKit.SystemA);
        Assert.True(current.BudgetExhausted);
        Assert.Equal(1, current.ChecksPerformed);
        Assert.True(current.CurrentSecond < target);
        var generatedStrings = new List<string>();
        var outcomeStrings = new List<string>();
        AddResult(current, generatedStrings, outcomeStrings);
        int totalChecks = current.ChecksPerformed;
        int guard = 0;
        while ((current.BudgetExhausted || current.CurrentSecond < target) && guard++ < 10000)
        {
            current = bounded.AdvanceTo(target, FactionTestKit.SystemA);
            Assert.InRange(current.ChecksPerformed, 0, 1);
            totalChecks += current.ChecksPerformed;
            AddResult(current, generatedStrings, outcomeStrings);
        }

        Assert.True(guard < 10000);
        Assert.False(current.BudgetExhausted);
        Assert.Equal(target, current.CurrentSecond);

        FactionAdvanceResult allAtOnce = unbounded.AdvanceTo(target, FactionTestKit.SystemA);
        Assert.False(allAtOnce.BudgetExhausted);
        Assert.Equal(allAtOnce.ChecksPerformed, totalChecks);
        var expectedGenerated = new List<string>();
        var expectedOutcomes = new List<string>();
        AddResult(allAtOnce, expectedGenerated, expectedOutcomes);
        Assert.Equal(expectedGenerated, generatedStrings);
        Assert.Equal(expectedOutcomes, outcomeStrings);
        Assert.Equal(unbounded.ToJson(), bounded.ToJson());
        Assert.Equal(unbounded.CaptureSnapshot().ActiveEffects.Count, bounded.CaptureSnapshot().ActiveEffects.Count);
    }

    [Fact]
    public void WindowBudget_LimitsEventsPerWindow_AndResetsOnNextWindow()
    {
        FactionConfig config = FactionTestKit.OpenConfig(
            maxActiveEvents: 8,
            maxEventsPerWindow: 1,
            budgetWindowSeconds: 300,
            eventChancePermille: 1000,
            maxEventChecksPerAdvance: 4096,
            eventCheckIntervalSeconds: 30);
        var system = FactionSystem.Create(FactionTestKit.DefaultSeed, config);
        Assert.True(system.TryGenerateEvent(60, FactionTestKit.SystemA, out FactionEventInstance? first));
        Assert.NotNull(first);
        Assert.Equal(60, first!.CreatedSecond);
        Assert.Equal(1, system.EventsInWindow);
        Assert.False(system.TryGenerateEvent(120, FactionTestKit.SystemA, out FactionEventInstance? blocked));
        Assert.Null(blocked);
        Assert.Equal(1, system.EventSequence);

        Assert.True(system.TryGenerateEvent(300, FactionTestKit.SystemA, out FactionEventInstance? second));
        Assert.NotNull(second);
        Assert.Equal(300, second!.CreatedSecond);
        Assert.Equal(300, system.State.WindowStartSecond);
        Assert.Equal(1, system.EventsInWindow);
        Assert.Equal(2, system.EventSequence);
        Assert.False(system.TryGenerateEvent(301, FactionTestKit.SystemA, out FactionEventInstance? blockedAgain));
        Assert.Null(blockedAgain);
        Assert.NotEmpty(system.State.RecentOutcomes);
        Assert.True(system.State.RecentOutcomes[0].TimedOut);
    }

    [Fact]
    public void ActiveCap_LimitsPendingEvents_AndTimeoutAutoResolvesPassiveChoice()
    {
        FactionConfig config = FactionTestKit.OpenConfig(
            maxActiveEvents: 1,
            maxEventsPerWindow: 32,
            budgetWindowSeconds: 86400,
            eventChancePermille: 1000,
            maxEventChecksPerAdvance: 4096,
            eventCheckIntervalSeconds: 30);
        var system = FactionSystem.Create(FactionTestKit.DefaultSeed, config);
        Assert.True(system.TryGenerateEvent(0, FactionTestKit.SystemA, out FactionEventInstance? first));
        Assert.NotNull(first);
        Assert.False(system.TryGenerateEvent(1, FactionTestKit.SystemA, out FactionEventInstance? blocked));
        Assert.Null(blocked);
        Assert.Single(system.State.ActiveEvents);

        long expiryMoment = first!.ChoiceExpiresSecond + 1;
        FactionAdvanceResult result = system.AdvanceTo(expiryMoment);
        Assert.False(result.BudgetExhausted);
        Assert.Single(result.ResolvedOutcomes);
        FactionEventOutcome outcome = result.ResolvedOutcomes[0];
        Assert.True(outcome.TimedOut);
        Assert.Equal(first.DefaultChoiceIndex, outcome.ChoiceIndex);
        Assert.Equal(first.Choices[first.DefaultChoiceIndex].Id, outcome.ChoiceId);
        Assert.Equal(expiryMoment, outcome.ResolvedSecond);
        Assert.Equal(FactionState.PlayerActorId, outcome.ActorId);
        Assert.Empty(system.State.ActiveEvents);
        Assert.Single(system.State.RecentOutcomes);

        Assert.True(system.TryGenerateEvent(expiryMoment, FactionTestKit.SystemA, out FactionEventInstance? next));
        Assert.NotNull(next);
        Assert.NotEqual(first.EventId, next!.EventId);
    }

    [Fact]
    public void ResolveChoice_AppliesReputationRelationAndPolicyEffectData()
    {
        (FactionSystem system, FactionEventInstance instance) = FactionTestKit.CreateWithEvent(FactionEventType.Strike);
        int beforeReputation = system.GetReputation(instance.Faction);
        int beforeRelation = system.GetRelation(instance.Faction, instance.RivalFaction);
        int supportIndex = FactionTestKit.FindChoiceIndex(instance, "support");
        FactionEventChoiceDef choice = instance.Choices[supportIndex];

        FactionEventOutcome outcome = system.ResolveEventChoice(instance, supportIndex);
        int expectedReputation = Math.Clamp(
            beforeReputation + choice.ReputationDelta,
            FactionState.MinReputation,
            FactionState.MaxReputation);
        int expectedRelation = Math.Clamp(
            beforeRelation + choice.RelationDelta,
            FactionState.MinRelation,
            FactionState.MaxRelation);

        Assert.False(outcome.TimedOut);
        Assert.Equal(instance.EventId, outcome.EventId);
        Assert.Equal(instance.Type, outcome.EventType);
        Assert.Equal(instance.Faction, outcome.Faction);
        Assert.Equal(instance.RivalFaction, outcome.RivalFaction);
        Assert.Equal(instance.System, outcome.System);
        Assert.Equal(supportIndex, outcome.ChoiceIndex);
        Assert.Equal(choice.Id, outcome.ChoiceId);
        Assert.Equal(choice.Text, outcome.ChoiceText);
        Assert.Equal(choice.SummaryText, outcome.SummaryText);
        Assert.Equal(choice.CreditHint, outcome.CreditHint);
        Assert.Equal(expectedReputation, outcome.NewReputation);
        Assert.Equal(expectedReputation - beforeReputation, outcome.ReputationDelta);
        Assert.Equal(expectedRelation, outcome.NewRelation);
        Assert.Equal(expectedRelation - beforeRelation, outcome.RelationDelta);
        Assert.Equal(FactionState.PlayerActorId, outcome.ActorId);
        Assert.Equal(expectedReputation, system.GetReputation(instance.Faction));
        Assert.Equal(expectedRelation, system.GetRelation(instance.Faction, instance.RivalFaction));
        Assert.Equal(expectedRelation, system.GetRelation(instance.RivalFaction, instance.Faction));
        Assert.Null(outcome.NewLeaderName);
        Assert.Equal(-1, outcome.NewLeaderIndex);
        Assert.NotEqual(0UL, outcome.PolicyEffectId);
        Assert.Equal(system.CurrentSecond + choice.EffectDurationSeconds, outcome.PolicyEffectExpiresSecond);
        Assert.Single(system.State.ActiveEffects);
        FactionPolicyEffect effect = system.State.ActiveEffects[0];
        Assert.Equal(outcome.PolicyEffectId, effect.EffectId);
        Assert.Equal(instance.EventId, effect.SourceEventId);
        Assert.Equal(FactionEventType.Strike, effect.EventType);
        Assert.Equal(instance.Faction, effect.Faction);
        Assert.Equal(instance.System, effect.System);
        Assert.Equal(choice.PriceBiasPermille, effect.PriceBiasPermille);
        Assert.Equal(choice.TariffPermille, effect.TariffPermille);
        Assert.Equal(choice.MissionRewardBiasPermille, effect.MissionRewardBiasPermille);
        Assert.Equal(choice.BlocksTrade, effect.BlocksTrade);
        Assert.Equal(choice.UnlocksForbidden, effect.UnlocksForbidden);
        Assert.Single(system.State.RecentOutcomes);
        Assert.Equal(outcome.EventId, system.State.RecentOutcomes[0].EventId);
    }

    [Fact]
    public void ResolveChoice_CanTargetClanActor_WithoutChangingPlayerReputation()
    {
        (FactionSystem system, FactionEventInstance instance) = FactionTestKit.CreateWithEvent(FactionEventType.Tariff);
        FactionDefinition definition = FactionCatalog.GetById(instance.Faction);
        int playerBefore = system.GetReputation(instance.Faction);
        int lobbyIndex = FactionTestKit.FindChoiceIndex(instance, "lobby");
        FactionEventChoiceDef choice = instance.Choices[lobbyIndex];

        FactionEventOutcome outcome = system.ResolveEventChoice(instance, lobbyIndex, "clan:trade");
        Assert.Equal("clan:trade", outcome.ActorId);
        Assert.Equal(
            Math.Clamp(definition.StartingReputation + choice.ReputationDelta, FactionState.MinReputation, FactionState.MaxReputation),
            outcome.NewReputation);
        Assert.Equal(playerBefore, system.GetReputation(instance.Faction));
        Assert.Equal(outcome.NewReputation, system.GetReputation(instance.Faction, "clan:trade"));
    }

    [Fact]
    public void Election_ChangesLeaderAndReturnsLeaderOutcomeData()
    {
        (FactionSystem system, FactionEventInstance instance) = FactionTestKit.CreateWithEvent(FactionEventType.Election);
        FactionId faction = instance.Faction;
        Assert.Equal(3, instance.Choices.Count);
        Assert.Equal(3, instance.Choices.Select(choice => choice.LeaderCandidateIndex).Distinct().Count());
        foreach (FactionEventChoiceDef candidateChoice in instance.Choices)
        {
            Assert.InRange(candidateChoice.LeaderCandidateIndex, 0, FactionCatalog.GetById(faction).LeaderCandidates.Count - 1);
            Assert.Contains(
                FactionCatalog.GetById(faction).LeaderCandidates[candidateChoice.LeaderCandidateIndex],
                candidateChoice.Text,
                StringComparison.Ordinal);
        }

        FactionAdvanceResult advanced = system.AdvanceTo(10);
        Assert.Equal(10, advanced.CurrentSecond);
        int choiceIndex = 1;
        FactionEventChoiceDef choice = instance.Choices[choiceIndex];
        string expectedLeader = FactionCatalog.GetById(faction).LeaderCandidates[choice.LeaderCandidateIndex];
        FactionEventOutcome outcome = system.ResolveEventChoice(instance, choiceIndex);

        Assert.Equal(choice.LeaderCandidateIndex, outcome.NewLeaderIndex);
        Assert.Equal(expectedLeader, outcome.NewLeaderName);
        Assert.Equal(10, outcome.ResolvedSecond);
        Assert.Equal(expectedLeader, system.GetLeaderName(faction));
        Assert.Equal(choice.LeaderCandidateIndex, system.GetLeaderIndex(faction));
        Assert.Equal(10, system.State.GetLastLeaderChangeSecond(faction));
        Assert.Equal(0UL, outcome.PolicyEffectId);
        Assert.Equal(0, outcome.PolicyEffectExpiresSecond);
        Assert.Empty(system.State.ActiveEffects);
    }

    [Fact]
    public void Election_TimeoutPicksPassiveCandidateData()
    {
        (FactionSystem system, FactionEventInstance instance) = FactionTestKit.CreateWithEvent(FactionEventType.Election);
        long expiryMoment = instance.ChoiceExpiresSecond + 1;
        FactionAdvanceResult result = system.AdvanceTo(expiryMoment);
        Assert.Single(result.ResolvedOutcomes);
        FactionEventOutcome outcome = result.ResolvedOutcomes[0];
        Assert.True(outcome.TimedOut);
        Assert.Equal(instance.DefaultChoiceIndex, outcome.ChoiceIndex);
        Assert.Equal(
            instance.Choices[instance.DefaultChoiceIndex].LeaderCandidateIndex,
            outcome.NewLeaderIndex);
        Assert.Equal(outcome.NewLeaderName, system.GetLeaderName(instance.Faction));
        Assert.Equal(expiryMoment, outcome.ResolvedSecond);
        Assert.Equal(expiryMoment, system.State.GetLastLeaderChangeSecond(instance.Faction));
    }

    [Fact]
    public void Timeout_AppliesPassiveChoiceReputationRelationAndEffect()
    {
        (FactionSystem system, FactionEventInstance instance) = FactionTestKit.CreateWithEvent(FactionEventType.Strike);
        FactionEventChoiceDef passive = instance.Choices[instance.DefaultChoiceIndex];
        int beforeReputation = system.GetReputation(instance.Faction);
        int beforeRelation = system.GetRelation(instance.Faction, instance.RivalFaction);
        long expiryMoment = instance.ChoiceExpiresSecond + 1;

        FactionAdvanceResult result = system.AdvanceTo(expiryMoment);
        Assert.Single(result.ResolvedOutcomes);
        FactionEventOutcome outcome = result.ResolvedOutcomes[0];
        Assert.True(outcome.TimedOut);
        Assert.Equal(instance.DefaultChoiceIndex, outcome.ChoiceIndex);
        Assert.Equal(passive.Id, outcome.ChoiceId);
        Assert.Equal(expiryMoment, outcome.ResolvedSecond);
        Assert.Equal(
            Math.Clamp(beforeReputation + passive.ReputationDelta, FactionState.MinReputation, FactionState.MaxReputation),
            outcome.NewReputation);
        Assert.Equal(
            Math.Clamp(beforeRelation + passive.RelationDelta, FactionState.MinRelation, FactionState.MaxRelation),
            outcome.NewRelation);
        Assert.NotEqual(0UL, outcome.PolicyEffectId);
        Assert.Single(system.State.ActiveEffects);
        Assert.Equal(expiryMoment, system.State.ActiveEffects[0].CreatedSecond);
        Assert.Equal(expiryMoment + passive.EffectDurationSeconds, outcome.PolicyEffectExpiresSecond);
        Assert.Empty(system.State.ActiveEvents);
    }

    [Fact]
    public void Snapshot_IsIndependentCopyWithFactionsRelationsEventsAndEffects()
    {
        (FactionSystem system, FactionEventInstance instance) = FactionTestKit.CreateWithEvent(FactionEventType.Strike);
        FactionSystemSnapshot pendingSnapshot = system.CaptureSnapshot();
        Assert.Equal(system.WorldSeed, pendingSnapshot.WorldSeed);
        Assert.Equal(system.CurrentSecond, pendingSnapshot.CurrentSecond);
        Assert.Equal(FactionState.PlayerActorId, pendingSnapshot.ActorId);
        Assert.Equal(6, pendingSnapshot.Factions.Count);
        Assert.Equal(15, pendingSnapshot.Relations.Count);
        Assert.Single(pendingSnapshot.ActiveEvents);
        Assert.Equal(instance.EventId, pendingSnapshot.ActiveEvents[0].EventId);
        Assert.Equal(instance.Choices.Count, pendingSnapshot.ActiveEvents[0].Choices.Count);
        Assert.Equal(instance.ChoiceExpiresSecond - system.CurrentSecond, pendingSnapshot.ActiveEvents[0].RemainingSeconds);
        Assert.Empty(pendingSnapshot.ActiveEffects);

        int supportIndex = FactionTestKit.FindChoiceIndex(instance, "support");
        system.ResolveEventChoice(instance, supportIndex);
        system.ApplyReputation(FactionId.FreeTradersGuild, 50, "clan:x");

        FactionSystemSnapshot snapshot = system.CaptureSnapshot("clan:x");
        Assert.Equal("clan:x", snapshot.ActorId);
        Assert.Empty(snapshot.ActiveEvents);
        Assert.Single(snapshot.ActiveEffects);
        Assert.Single(snapshot.RecentOutcomes);
        FactionView guild = snapshot.Factions[(int)FactionId.FreeTradersGuild];
        Assert.Equal(170, guild.Reputation);
        Assert.Equal(ReputationTier.Neutral, guild.Tier);
        Assert.Equal("Вольный торговец", guild.RankTitle);
        Assert.Equal(system.GetLeaderName(FactionId.FreeTradersGuild), guild.LeaderName);
        Assert.NotEmpty(guild.FavoriteCommodities);
        Assert.NotEmpty(guild.ForbiddenCommodities);
        Assert.NotEmpty(guild.Campaigns);
        Assert.False(guild.IsSchismActive);
        FactionView order = snapshot.Factions[(int)FactionId.OrderOfKeepers];
        Assert.Equal(system.GetReputation(FactionId.OrderOfKeepers, "clan:x"), order.Reputation);
        Assert.Equal(ReputationTier.Neutral, order.Tier);
        FactionPolicyEffectView effectView = snapshot.ActiveEffects[0];
        Assert.Equal(FactionEventType.Strike, effectView.EventType);
        Assert.Equal(instance.Faction, effectView.Faction);
        Assert.Equal(instance.System, effectView.System);
        Assert.True(effectView.RemainingSeconds > 0);
        Assert.NotEmpty(effectView.Label);
        FactionRelationView firstPair = snapshot.Relations[0];
        Assert.True((int)firstPair.Faction < (int)firstPair.Other);
        Assert.Equal(system.GetRelation(firstPair.Faction, firstPair.Other), firstPair.Value);
        Assert.Equal(FactionCatalog.GetStance(firstPair.Value), firstPair.Stance);

        int guildReputationInSnapshot = guild.Reputation;
        system.ApplyReputation(FactionId.FreeTradersGuild, 500, "clan:x");
        Assert.Equal(guildReputationInSnapshot, snapshot.Factions[(int)FactionId.FreeTradersGuild].Reputation);
    }

    [Fact]
    public void AdvanceAndTick_HandleEdgeCasesAndDoNotMoveBackwards()
    {
        var system = FactionSystem.Create(FactionTestKit.DefaultSeed);
        Assert.Throws<ArgumentOutOfRangeException>(() => system.AdvanceTo(-1));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => system.AdvanceTo(10, new FactionSystemKey(-1, 0)));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => system.TryGenerateEvent(-1, FactionTestKit.SystemA, out _));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => system.TryGenerateEvent(0, new FactionSystemKey(0, -1), out _));

        FactionAdvanceResult noOpTick = system.Tick(0);
        Assert.Equal(0, noOpTick.CurrentSecond);
        Assert.Equal(0, noOpTick.ChecksPerformed);
        Assert.Empty(noOpTick.GeneratedEvents);
        FactionAdvanceResult noOpAdvance = system.Advance(-5.0);
        Assert.Equal(0, noOpAdvance.CurrentSecond);
        FactionAdvanceResult nanAdvance = system.Advance(double.NaN);
        Assert.Equal(0, nanAdvance.CurrentSecond);
        FactionAdvanceResult infinityAdvance = system.Advance(double.PositiveInfinity);
        Assert.Equal(0, infinityAdvance.CurrentSecond);
        FactionAdvanceResult tinyAdvance = system.Advance(0.5);
        Assert.Equal(0, tinyAdvance.CurrentSecond);

        FactionAdvanceResult advanced = system.Advance(60.5);
        Assert.Equal(60, advanced.CurrentSecond);
        Assert.Equal(0, advanced.ChecksPerformed);
        Assert.Equal(120, system.Tick(60).CurrentSecond);
        Assert.Equal(120, system.AdvanceTo(60).CurrentSecond);
        Assert.Equal(60, system.AdvanceTo(60).TargetSecond);
        Assert.Equal(120, system.CurrentSecond);
    }

    private static void AddResult(FactionAdvanceResult result, List<string> generated, List<string> outcomes)
    {
        foreach (FactionEventInstance item in result.GeneratedEvents)
        {
            generated.Add(item.ToInvariantString());
        }

        foreach (FactionEventOutcome item in result.ResolvedOutcomes)
        {
            outcomes.Add(item.ToInvariantString());
        }
    }
}
