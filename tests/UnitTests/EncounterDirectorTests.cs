using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using DarkSpace.Core.Data;
using DarkSpace.Core.Encounters;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты директора встреч: детерминизм, лимиты, кулдауны, выборы, исходы, LOD и культура.</summary>
public sealed class EncounterDirectorTests
{
    private const ulong WorldSeed = 0x51A7D0FFEE1234UL;

    private static EncounterDirectorConfig DenseConfig(int maxActive = 8) => new()
    {
        SpawnChanceBasisPoints = 10000,
        SpawnSlotSeconds = 10,
        MinSpawnGapSeconds = 0,
        MaxActiveEncounters = maxActive,
        MaxEncountersPerSlot = 1,
        RarityWeightCommon = 1000,
        RarityWeightUncommon = 1000,
        RarityWeightRare = 1000,
        RarityWeightLegendary = 1000,
    };

    [Fact]
    public void Create_AndConfigure_ValidateArgumentsAndStartTick()
    {
        EncounterDirector director = EncounterDirector.Create(WorldSeed, 0, 0, startTickSeconds: -100);
        Assert.Equal(0, director.NowSeconds);
        Assert.Equal(WorldSeed, director.WorldSeed);
        Assert.Equal(0, director.GalaxyIndex);
        Assert.Equal(0, director.SystemIndex);
        Assert.Equal(EncounterSeeds.Root(WorldSeed), director.EncounterSeed);
        Assert.Equal(-1, director.LastProcessedSlot);
        Assert.Equal(0, director.SpawnCount);
        Assert.Equal(0, director.OutcomeCount);
        Assert.Equal(0, director.SpawnCount);
        Assert.Empty(director.ActiveEncounters);
        Assert.Empty(director.GetHistory());
        Assert.Equal(0, director.AdvanceTo(0));

        Assert.Throws<ArgumentNullException>(() => EncounterDirector.Configure(null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => EncounterDirector.Create(WorldSeed, -1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => EncounterDirector.Create(WorldSeed, 256, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => EncounterDirector.Create(WorldSeed, 0, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => EncounterDirector.Create(WorldSeed, 0, 100000));
    }

    [Fact]
    public void Clock_AdvanceToAndAdvanceSeconds_AreMonotonicAndSafe()
    {
        EncounterDirector director = EncounterDirector.Create(WorldSeed, 0, 0, startTickSeconds: 10);
        Assert.Equal(10, director.NowSeconds);
        Assert.Equal(0, director.AdvanceTo(5));
        Assert.Equal(10, director.NowSeconds);
        Assert.Equal(90, director.AdvanceTo(100));
        Assert.Equal(100, director.NowSeconds);
        Assert.Equal(0, director.AdvanceTo(100));

        Assert.Equal(0, director.AdvanceSeconds(double.NaN));
        Assert.Equal(0, director.AdvanceSeconds(double.PositiveInfinity));
        Assert.Equal(0, director.AdvanceSeconds(double.NegativeInfinity));
        Assert.Equal(0, director.AdvanceSeconds(-5));
        Assert.Equal(0, director.AdvanceSeconds(0.5));
        Assert.Equal(100, director.NowSeconds);
        Assert.Equal(10, director.AdvanceSeconds(10.9));
        Assert.Equal(110, director.NowSeconds);

        EncounterDirector overflow = EncounterDirector.Create(WorldSeed, 0, 0, startTickSeconds: 0);
        Assert.Equal(long.MaxValue, overflow.AdvanceSeconds(1e30));
        Assert.Equal(long.MaxValue, overflow.NowSeconds);
        Assert.Equal(0, overflow.AdvanceSeconds(10));

        long externalNow = -10;
        EncounterDirector withClock = EncounterDirector.Create(WorldSeed, 0, 0, config: null, clock: () => externalNow);
        Assert.Equal(0, withClock.NowSeconds);
        externalNow = 42;
        Assert.Equal(42, withClock.NowSeconds);
        withClock.AdvanceTo(500);
        Assert.Equal(42, withClock.NowSeconds);

        var config = new EncounterDirectorConfig { ContentVersion = 0, RulesetVersion = -3 };
        EncounterDirector normalized = EncounterDirector.Create(WorldSeed, 0, 0, config: config);
        Assert.Equal(1, normalized.Config.ContentVersion);
        Assert.Equal(1, normalized.Config.RulesetVersion);
        Assert.Equal(EncounterSeeds.Root(WorldSeed), normalized.EncounterSeed);
    }

    [Fact]
    public void SpawnAndResolve_SameInputs_AreDeterministic()
    {
        EncounterDirector first = EncounterDirector.Create(WorldSeed, 1, 0, config: DenseConfig(maxActive: 2));
        EncounterDirector second = EncounterDirector.Create(WorldSeed, 1, 0, config: DenseConfig(maxActive: 2));
        int outcomes = 0;
        for (long slot = 0; slot < 80; slot++)
        {
            long tick = slot * 10;
            first.AdvanceTo(tick);
            second.AdvanceTo(tick);
            bool firstSpawned = first.TrySpawn(out EncounterInstance? firstInstance);
            bool secondSpawned = second.TrySpawn(out EncounterInstance? secondInstance);
            Assert.Equal(firstSpawned, secondSpawned);
            Assert.Equal(firstInstance?.ToInvariantString(), secondInstance?.ToInvariantString());
            if (!firstSpawned || firstInstance is null || secondInstance is null)
            {
                continue;
            }

            int retreatA = FindChoiceIndex(firstInstance, EncounterChoiceKind.Retreat);
            int retreatB = FindChoiceIndex(secondInstance, EncounterChoiceKind.Retreat);
            Assert.Equal(retreatA, retreatB);
            Vector3D posA = first.Snapshot(firstInstance, Vector3D.Zero).PositionAu;
            Vector3D posB = second.Snapshot(secondInstance, Vector3D.Zero).PositionAu;
            Assert.Equal(posA, posB);
            EncounterOutcome outcomeA = first.ResolveChoice(firstInstance, retreatA, posA);
            EncounterOutcome outcomeB = second.ResolveChoice(secondInstance, retreatB, posB);
            Assert.Equal(outcomeA.ToInvariantString(), outcomeB.ToInvariantString());
            outcomes++;
        }

        Assert.True(outcomes >= 20, $"Ожидалось не менее 20 исходов, получено {outcomes}.");
        Assert.Equal(first.WriteState(), second.WriteState());
        Assert.Equal(first.ActiveEncounters.Count, second.ActiveEncounters.Count);
    }

    [Fact]
    public void Spawn_DifferentSeedsOrTicks_Differ()
    {
        var first = new List<string>();
        var second = new List<string>();
        EncounterDirector directorA = EncounterDirector.Create(WorldSeed, 0, 0, config: DenseConfig(maxActive: 1));
        EncounterDirector directorB = EncounterDirector.Create(WorldSeed + 1, 0, 0, config: DenseConfig(maxActive: 1));
        for (long slot = 0; slot < 40; slot++)
        {
            directorA.AdvanceTo(slot * 10);
            directorB.AdvanceTo(slot * 10);
            if (directorA.TrySpawn(out EncounterInstance? a) && a is not null)
            {
                first.Add(a.ToInvariantString());
                Vector3D posA = directorA.Snapshot(a, Vector3D.Zero).PositionAu;
                directorA.ResolveChoice(a, FindChoiceIndex(a, EncounterChoiceKind.Retreat), posA);
            }

            if (directorB.TrySpawn(out EncounterInstance? b) && b is not null)
            {
                second.Add(b.ToInvariantString());
                Vector3D posB = directorB.Snapshot(b, Vector3D.Zero).PositionAu;
                directorB.ResolveChoice(b, FindChoiceIndex(b, EncounterChoiceKind.Retreat), posB);
            }
        }

        Assert.NotEmpty(first);
        Assert.NotEqual(first, second);
    }

    [Fact]
    public void TrySpawn_RespectsSlotPacingActiveLimitAndGap()
    {
        EncounterDirector director = EncounterDirector.Create(WorldSeed, 0, 0, config: DenseConfig(maxActive: 1));
        Assert.True(director.TrySpawn(out EncounterInstance? first));
        Assert.NotNull(first);
        Assert.False(director.TrySpawn(out _));
        Assert.Single(director.ActiveEncounters);
        Assert.Equal(1, director.SpawnCount);
        Assert.Equal(0, director.LastProcessedSlot);
        Assert.Equal(0, director.NextSpawnAllowedSecond);

        for (long tick = 10; tick <= 90; tick += 10)
        {
            director.AdvanceTo(tick);
            Assert.False(director.TrySpawn(out _));
            Assert.Single(director.ActiveEncounters);
        }

        EncounterInstance active = director.ActiveEncounters[0];
        Vector3D pos = director.Snapshot(active, Vector3D.Zero).PositionAu;
        director.ResolveChoice(active, FindChoiceIndex(active, EncounterChoiceKind.Retreat), pos);
        Assert.Empty(director.ActiveEncounters);

        Assert.True(director.TrySpawn(out EncounterInstance? second));
        Assert.NotNull(second);
        Assert.Equal(2, director.SpawnCount);
        Assert.False(director.TrySpawn(out _));

        var gapConfig = new EncounterDirectorConfig
        {
            SpawnChanceBasisPoints = 10000,
            SpawnSlotSeconds = 10,
            MinSpawnGapSeconds = 100,
            MaxActiveEncounters = 4,
            RarityWeightCommon = 1000,
            RarityWeightUncommon = 1000,
            RarityWeightRare = 1000,
            RarityWeightLegendary = 1000,
        };
        EncounterDirector gapped = EncounterDirector.Create(WorldSeed, 0, 0, config: gapConfig);
        Assert.True(gapped.TrySpawn(out _));
        Assert.Equal(100, gapped.NextSpawnAllowedSecond);
        for (long tick = 10; tick < 100; tick += 10)
        {
            gapped.AdvanceTo(tick);
            Assert.False(gapped.TrySpawn(out _));
        }

        gapped.AdvanceTo(100);
        Assert.True(gapped.TrySpawn(out _));
    }

    [Fact]
    public void Cooldowns_PreventRepeatedTypeSpawnUntilElapsed()
    {
        EncounterDirector director = EncounterDirector.Create(
            WorldSeed,
            0,
            0,
            config: DenseConfig(maxActive: 1));
        var lastSpawned = new Dictionary<string, long>(StringComparer.Ordinal);
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        int spawns = 0;
        for (long slot = 0; slot < 260; slot++)
        {
            long tick = slot * 10;
            director.AdvanceTo(tick);
            if (!director.TrySpawn(out EncounterInstance? instance) || instance is null)
            {
                continue;
            }

            spawns++;
            EncounterDefinition definition = EncounterCatalog.GetById(instance.TypeId);
            if (lastSpawned.TryGetValue(instance.TypeId, out long previous))
            {
                Assert.True(
                    tick - previous >= definition.CooldownSeconds,
                    $"Тип {instance.TypeId} появился повторно через {tick - previous} с при кулдауне {definition.CooldownSeconds} с.");
            }

            lastSpawned[instance.TypeId] = tick;
            counts[instance.TypeId] = counts.TryGetValue(instance.TypeId, out int count) ? count + 1 : 1;
            Vector3D pos = director.Snapshot(instance, Vector3D.Zero).PositionAu;
            director.ResolveChoice(instance, FindChoiceIndex(instance, EncounterChoiceKind.Retreat), pos);
        }

        Assert.True(spawns >= 20, $"Ожидалось не менее 20 появлений, получено {spawns}.");
        bool hasRepeatedType = false;
        foreach (int count in counts.Values)
        {
            if (count >= 2)
            {
                hasRepeatedType = true;
            }
        }

        Assert.True(hasRepeatedType, "На длинном интервале хотя бы один тип должен появиться повторно.");
    }

    [Fact]
    public void AllTypesReachable_ThroughDirector_OnSeedSet()
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        EncounterDirectorConfig config = DenseConfig(maxActive: 1);
        for (ulong seedIndex = 1; seedIndex <= 8 && seen.Count < EncounterCatalog.Count; seedIndex++)
        {
            ulong seed = WorldSeed * seedIndex + 0x9E3779B9UL;
            EncounterDirector director = EncounterDirector.Create(seed, 0, 0, config: config);
            for (long slot = 0; slot < 160 && seen.Count < EncounterCatalog.Count; slot++)
            {
                director.AdvanceTo(slot * 10);
                if (!director.TrySpawn(out EncounterInstance? instance) || instance is null)
                {
                    continue;
                }

                seen.Add(instance.TypeId);
                Vector3D pos = director.Snapshot(instance, Vector3D.Zero).PositionAu;
                director.ResolveChoice(instance, FindChoiceIndex(instance, EncounterChoiceKind.Retreat), pos);
            }
        }

        foreach (EncounterDefinition definition in EncounterCatalog.All)
        {
            Assert.True(seen.Contains(definition.Id), $"Тип не появился у директора: {definition.Id}");
        }
    }

    [Fact]
    public void Choices_OutcomesAndAggregates_MatchCatalog()
    {
        EncounterDirector director = EncounterDirector.Create(WorldSeed, 0, 2, config: DenseConfig(maxActive: 1));
        int checkedOutcomes = 0;
        for (long slot = 0; slot < 220; slot++)
        {
            director.AdvanceTo(slot * 10);
            if (!director.TrySpawn(out EncounterInstance? instance) || instance is null)
            {
                continue;
            }

            EncounterDefinition definition = EncounterCatalog.GetById(instance.TypeId);
            int choiceIndex = (int)(slot % instance.Choices.Count);
            EncounterChoice choice = instance.Choices[choiceIndex];
            Vector3D pos = director.Snapshot(instance, Vector3D.Zero).PositionAu;
            EncounterOutcome outcome = director.ResolveChoice(instance, choiceIndex, pos);
            EncounterChoiceDef choiceDef = definition.Choices[choiceIndex];

            Assert.Equal(instance.Id, outcome.InstanceId);
            Assert.Equal(instance.TypeId, outcome.TypeId);
            Assert.Equal(choiceIndex, outcome.ChoiceIndex);
            Assert.Equal(choiceDef.Id, outcome.ChoiceId);
            Assert.Equal(choiceDef.Kind, outcome.ChoiceKind);
            Assert.Equal(choiceDef.Text, outcome.ChoiceText);
            Assert.False(outcome.TimedOut);
            Assert.Equal(instance.SpawnedAtSecond, outcome.SpawnedAtSecond);
            Assert.Equal(slot * 10, outcome.ResolvedAtSecond);
            Assert.Equal($"{instance.TypeId}.{choiceDef.Id}.{outcome.OutcomeId}", outcome.Code);
            Assert.Contains(".", outcome.Code, StringComparison.Ordinal);

            EncounterOutcomeDef? matched = null;
            foreach (EncounterOutcomeDef candidate in choiceDef.Outcomes)
            {
                if (string.Equals(candidate.Id, outcome.OutcomeId, StringComparison.Ordinal))
                {
                    matched = candidate;
                    break;
                }
            }

            Assert.NotNull(matched);
            Assert.Equal(matched!.SummaryText, outcome.SummaryText);
            Assert.Equal(matched.JokeText, outcome.JokeText);
            Assert.Equal(matched.DiscoveryCode, outcome.DiscoveryCode);
            Assert.Equal(matched.Effects.Count, outcome.Effects.Count);
            for (int e = 0; e < matched.Effects.Count; e++)
            {
                EncounterEffect expected = matched.Effects[e];
                EncounterEffect actual = outcome.Effects[e];
                Assert.Equal(expected.Kind, actual.Kind);
                Assert.Equal(expected.Value, actual.Value);
                Assert.Equal(expected.Text, actual.Text);
                Assert.Equal(expected.Faction, actual.Faction);
                Assert.Equal(expected.Code, actual.Code);
            }

            Assert.Equal(Sum(outcome, EncounterEffectKind.CreditsDelta), outcome.CreditsDelta);
            Assert.Equal(Sum(outcome, EncounterEffectKind.FuelDelta), outcome.FuelDelta);
            Assert.Equal(Sum(outcome, EncounterEffectKind.CargoDelta), outcome.CargoDeltaUnits);
            Assert.Equal(Sum(outcome, EncounterEffectKind.ReputationDelta), outcome.ReputationDelta);
            Assert.Equal(Sum(outcome, EncounterEffectKind.HullDamage), outcome.HullDamage);
            Assert.Equal(outcome.DiscoveryCode.Length > 0, outcome.HasDiscovery);
            Assert.Equal(outcome.JokeText.Length > 0, outcome.HasJoke);
            Assert.NotEqual(string.Empty, outcome.ToInvariantString());
            checkedOutcomes++;
        }

        Assert.True(checkedOutcomes >= 20, $"Ожидалось не менее 20 исходов, получено {checkedOutcomes}.");
    }

    [Fact]
    public void Outcome_Selection_IsDeterministicFromInstanceSeed()
    {
        string first = RunOutcomeScenario();
        string second = RunOutcomeScenario();
        string third = RunOutcomeScenario();
        Assert.Equal(first, second);
        Assert.Equal(first, third);
    }

    [Fact]
    public void ResolveChoice_RequiresRangeByChoiceKind_AndValidState()
    {
        EncounterDirector director = EncounterDirector.Create(WorldSeed, 0, 0, config: DenseConfig(maxActive: 1));
        EncounterInstance instance = SpawnWithChoice(director, EncounterChoiceKind.Scan);
        Vector3D pos = director.Snapshot(instance, Vector3D.Zero).PositionAu;

        Assert.Throws<ArgumentNullException>(() => director.ResolveChoice(null!, 0, pos));
        Assert.Throws<ArgumentOutOfRangeException>(() => director.ResolveChoice(instance, -1, pos));
        Assert.Throws<ArgumentOutOfRangeException>(() => director.ResolveChoice(instance, 99, pos));
        Assert.Throws<ArgumentOutOfRangeException>(() => director.ResolveChoice(instance, 0, new Vector3D(double.NaN, 0, 0)));

        int scanIndex = FindChoiceIndex(instance, EncounterChoiceKind.Scan);
        int retreatIndex = FindChoiceIndex(instance, EncounterChoiceKind.Retreat);
        int closeIndex = FindChoiceIndexNot(instance, EncounterChoiceKind.Scan, EncounterChoiceKind.Retreat);
        Assert.True(scanIndex >= 0);
        Assert.True(retreatIndex >= 0);
        Assert.True(closeIndex >= 0);

        Assert.True(director.CanInteract(instance, scanIndex, pos));
        Assert.True(director.CanInteract(instance, retreatIndex, pos));
        Assert.True(director.CanInteract(instance, closeIndex, pos));
        Assert.Throws<ArgumentOutOfRangeException>(() => director.CanInteract(instance, -1, pos));
        Assert.Throws<ArgumentOutOfRangeException>(() => director.CanInteract(instance, 99, pos));
        Assert.Throws<ArgumentNullException>(() => director.CanInteract(null!, 0, pos));

        double midDistance = (instance.InteractionRadiusAu + instance.SignalRadiusAu) / 2.0;
        Vector3D midPlayer = pos + new Vector3D(midDistance, 0.0, 0.0);
        Assert.True(director.CanInteract(instance, scanIndex, midPlayer));
        Assert.True(director.CanInteract(instance, retreatIndex, midPlayer));
        Assert.False(director.CanInteract(instance, closeIndex, midPlayer));
        Assert.Throws<InvalidOperationException>(() => director.ResolveChoice(instance, closeIndex, midPlayer));

        double farDistance = instance.SignalRadiusAu + 0.5;
        Vector3D farPlayer = pos + new Vector3D(farDistance, 0.0, 0.0);
        Assert.False(director.CanInteract(instance, scanIndex, farPlayer));
        Assert.False(director.CanInteract(instance, retreatIndex, farPlayer));
        Assert.Throws<InvalidOperationException>(() => director.ResolveChoice(instance, scanIndex, farPlayer));
        Assert.Throws<InvalidOperationException>(() => director.ResolveChoice(instance, retreatIndex, farPlayer));

        EncounterOutcome outcome = director.ResolveChoice(instance, scanIndex, midPlayer);
        Assert.Equal(scanIndex, outcome.ChoiceIndex);
        Assert.False(director.CanInteract(instance, scanIndex, pos));
        Assert.Throws<InvalidOperationException>(() => director.ResolveChoice(instance, scanIndex, pos));
        Assert.Throws<InvalidOperationException>(() => director.ResolveTimeout(instance));
        Assert.Equal(EncounterLod.Detailed, director.GetLod(instance, pos));
    }

    [Fact]
    public void Timeout_ExpiryAndResolveExpired_AreInclusiveAndFailForward()
    {
        EncounterDirector director = EncounterDirector.Create(WorldSeed, 0, 0, config: DenseConfig(maxActive: 2));
        Assert.True(director.TrySpawn(out EncounterInstance? first));
        Assert.NotNull(first);
        EncounterInstance a = first!;
        Vector3D pos = director.Snapshot(a, Vector3D.Zero).PositionAu;
        director.AdvanceTo(a.ExpiresAtSecond);
        Assert.Throws<InvalidOperationException>(() => director.ResolveTimeout(a));
        EncounterOutcome lastMoment = director.ResolveChoice(a, FindChoiceIndex(a, EncounterChoiceKind.Retreat), pos);
        Assert.False(lastMoment.TimedOut);

        EncounterInstance b = SpawnNext(director);
        director.AdvanceTo(b.ExpiresAtSecond + 1);
        Assert.Throws<InvalidOperationException>(() => director.ResolveChoice(b, 0, director.Snapshot(b, Vector3D.Zero).PositionAu));
        EncounterOutcome timeout = director.ResolveTimeout(b);
        Assert.True(timeout.TimedOut);
        Assert.Equal(b.TimeoutChoiceIndex, timeout.ChoiceIndex);
        Assert.Equal(EncounterCatalog.GetById(b.TypeId).Id, timeout.TypeId);
        Assert.Equal(b.ExpiresAtSecond + 1, timeout.ResolvedAtSecond);
        Assert.Equal(timeout.Code, director.GetHistory()[^1].Code);

        EncounterInstance c = SpawnNext(director);
        director.AdvanceTo(c.ExpiresAtSecond + 5);
        IReadOnlyList<EncounterOutcome> expired = director.ResolveExpired();
        Assert.Single(expired);
        Assert.True(expired[0].TimedOut);
        Assert.Equal(c.Id, expired[0].InstanceId);
        Assert.Empty(director.ActiveEncounters);
        Assert.Empty(director.ResolveExpired());
    }

    [Fact]
    public void QueryVisible_And_Lod_WorkForAllAnchors()
    {
        EncounterDirector director = EncounterDirector.Create(WorldSeed, 0, 0, config: DenseConfig(maxActive: 1));
        Assert.True(director.TrySpawn(out EncounterInstance? instance));
        Assert.NotNull(instance);
        EncounterInstance active = instance!;
        Vector3D pos = director.Snapshot(active, Vector3D.Zero).PositionAu;
        Assert.Equal(0.0, director.DistanceTo(active, pos), 12);
        Assert.Equal(EncounterLod.Detailed, director.GetLod(active, pos));

        double midDistance = (active.InteractionRadiusAu + active.SignalRadiusAu) / 2.0;
        Vector3D mid = pos + new Vector3D(midDistance, 0.0, 0.0);
        Assert.Equal(EncounterLod.Signal, director.GetLod(active, mid));

        Vector3D far = pos + new Vector3D(1000.0, 0.0, 0.0);
        Assert.Equal(EncounterLod.Dormant, director.GetLod(active, far));

        IReadOnlyList<EncounterSnapshot> visibleAtPosition = director.QueryVisible(pos);
        Assert.Contains(visibleAtPosition, s => s.Id == active.Id);
        Assert.Empty(director.QueryVisible(far));
        Assert.Contains(director.QueryVisible(far, scannerRadiusAu: 5000.0), s => s.Id == active.Id);
        Assert.Throws<ArgumentOutOfRangeException>(() => director.QueryVisible(pos, -1.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => director.QueryVisible(pos, double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => director.QueryVisible(new Vector3D(double.NaN, 0, 0)));
        Assert.Throws<ArgumentOutOfRangeException>(() => director.GetLod(active, new Vector3D(0, double.NaN, 0)));
        Assert.Throws<ArgumentNullException>(() => director.Snapshot(null!, pos));
        Assert.Throws<ArgumentNullException>(() => director.DistanceTo(null!, pos));
        Assert.Throws<ArgumentNullException>(() => director.GetLod(null!, pos));

        EncounterSnapshot expired = director.Snapshot(active, far);
        Assert.False(expired.Expired);
        director.AdvanceTo(active.ExpiresAtSecond + 1);
        Assert.True(director.Snapshot(active, far).Expired);
        Assert.Empty(director.QueryVisible(pos));
    }

    [Fact]
    public void Snapshot_And_GetLod_RejectForeignSystemInstance()
    {
        EncounterDirector a = EncounterDirector.Create(WorldSeed, 0, 0, config: DenseConfig());
        EncounterDirector b = EncounterDirector.Create(WorldSeed, 0, 1, config: DenseConfig());
        Assert.True(a.TrySpawn(out EncounterInstance? instance));
        Assert.NotNull(instance);
        Assert.Throws<InvalidOperationException>(() => b.Snapshot(instance!, Vector3D.Zero));
        Assert.Throws<InvalidOperationException>(() => b.GetLod(instance!, Vector3D.Zero));
        Assert.Throws<InvalidOperationException>(() => b.DistanceTo(instance!, Vector3D.Zero));
    }

    [Fact]
    public void History_IsLimitedToSixteenEntries_AndCountersGrow()
    {
        EncounterDirector director = EncounterDirector.Create(WorldSeed, 0, 0, config: DenseConfig(maxActive: 1));
        int resolved = 0;
        for (long slot = 0; slot < 240 && resolved < 22; slot++)
        {
            director.AdvanceTo(slot * 10);
            if (!director.TrySpawn(out EncounterInstance? instance) || instance is null)
            {
                continue;
            }

            Vector3D pos = director.Snapshot(instance, Vector3D.Zero).PositionAu;
            director.ResolveChoice(instance, FindChoiceIndex(instance, EncounterChoiceKind.Retreat), pos);
            resolved++;
        }

        Assert.Equal(22, resolved);
        Assert.Equal(22, director.SpawnCount);
        Assert.Equal(22, director.OutcomeCount);
        Assert.Equal(16, director.GetHistory().Count);
        Assert.Equal(22, director.CaptureSave().OutcomeCount);
    }

    [Fact]
    public void Culture_DoesNotAffectOutcomeStringsOrStateJson()
    {
        string ru = RunUnderCulture("ru-RU");
        string en = RunUnderCulture("en-US");
        string invariant = RunUnderCulture(string.Empty);
        Assert.Equal(invariant, ru);
        Assert.Equal(invariant, en);
    }

    private static string RunUnderCulture(string cultureName)
    {
        CultureInfo originalCulture = CultureInfo.CurrentCulture;
        CultureInfo originalUiCulture = CultureInfo.CurrentUICulture;
        try
        {
            var culture = cultureName.Length == 0 ? CultureInfo.InvariantCulture : CultureInfo.GetCultureInfo(cultureName);
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = culture;
            return RunOutcomeScenario();
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
            CultureInfo.CurrentUICulture = originalUiCulture;
        }
    }

    private static string RunOutcomeScenario()
    {
        EncounterDirector director = EncounterDirector.Create(WorldSeed, 0, 1, config: DenseConfig(maxActive: 2));
        var builder = new StringBuilder();
        for (long slot = 0; slot < 40; slot++)
        {
            director.AdvanceTo(slot * 10);
            if (!director.TrySpawn(out EncounterInstance? instance) || instance is null)
            {
                continue;
            }

            Vector3D pos = director.Snapshot(instance, Vector3D.Zero).PositionAu;
            int choiceIndex = (int)(slot % instance.Choices.Count);
            EncounterOutcome outcome = director.ResolveChoice(instance, choiceIndex, pos);
            builder.Append(outcome.ToInvariantString()).Append('\n');
        }

        builder.Append(director.WriteState());
        return builder.ToString();
    }

    private static EncounterInstance SpawnNext(EncounterDirector director)
    {
        for (int attempt = 0; attempt < 200; attempt++)
        {
            long nextSlotTick =
                ((director.NowSeconds / director.Config.SpawnSlotSeconds) + 1) * director.Config.SpawnSlotSeconds;
            director.AdvanceTo(nextSlotTick);
            if (director.TrySpawn(out EncounterInstance? instance) && instance is not null)
            {
                return instance;
            }
        }

        throw new InvalidOperationException("Не удалось породить встречу.");
    }

    private static EncounterInstance SpawnWithChoice(EncounterDirector director, EncounterChoiceKind requiredKind)
    {
        EncounterInstance? found = null;
        long tick = 0;
        director.AdvanceTo(0);
        for (int slot = 0; slot < 200 && found is null; slot++)
        {
            tick = slot * 10;
            director.AdvanceTo(tick);
            if (director.TrySpawn(out EncounterInstance? instance) && instance is not null)
            {
                if (FindChoiceIndex(instance, requiredKind) >= 0)
                {
                    found = instance;
                    break;
                }

                Vector3D pos = director.Snapshot(instance, Vector3D.Zero).PositionAu;
                director.ResolveChoice(instance, FindChoiceIndex(instance, EncounterChoiceKind.Retreat), pos);
            }
        }

        Assert.NotNull(found);
        return found!;
    }

    private static int FindChoiceIndex(EncounterInstance instance, EncounterChoiceKind kind)
    {
        for (int i = 0; i < instance.Choices.Count; i++)
        {
            if (instance.Choices[i].Kind == kind)
            {
                return i;
            }
        }

        return -1;
    }

    private static int FindChoiceIndexNot(EncounterInstance instance, EncounterChoiceKind first, EncounterChoiceKind second)
    {
        for (int i = 0; i < instance.Choices.Count; i++)
        {
            EncounterChoiceKind kind = instance.Choices[i].Kind;
            if (kind != first && kind != second)
            {
                return i;
            }
        }

        return -1;
    }

    private static int Sum(EncounterOutcome outcome, EncounterEffectKind kind)
    {
        int total = 0;
        foreach (EncounterEffect effect in outcome.Effects)
        {
            if (effect.Kind == kind)
            {
                total += effect.Value;
            }
        }

        return total;
    }
}
