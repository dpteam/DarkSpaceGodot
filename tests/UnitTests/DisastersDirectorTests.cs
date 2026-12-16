using System;
using System.Collections.Generic;
using DarkSpace.Core.Disasters;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты детерминированного директора бедствий, лимитов, кулдаунов и ручного запуска.</summary>
public sealed class DisastersDirectorTests
{
    private const ulong Seed = 0xD15A57E2UL;

    [Fact]
    public void RollAt_IsDeterministicFromSeedRunTick_AndVaries()
    {
        DisasterRoll a = DisasterDirector.RollAt(Seed, 2, 100);
        DisasterRoll b = DisasterDirector.RollAt(Seed, 2, 100);
        Assert.Equal(a, b);
        Assert.Equal(a.RollHash, DisasterSeeds.Spawn(DisasterSeeds.Root(Seed, 1, 1), 2, 100));
        Assert.True(DisasterCatalog.Get(a.Kind).MinSeverity <= a.Severity);
        Assert.True(a.Severity <= DisasterCatalog.Get(a.Kind).MaxSeverity);
        Assert.NotEqual(ShipCompartmentMask.None, DisasterCatalog.ToMask(a.Compartment) & DisasterCatalog.Get(a.Kind).Compartments);

        Assert.NotEqual(a, DisasterDirector.RollAt(Seed + 1, 2, 100));
        Assert.NotEqual(a, DisasterDirector.RollAt(Seed, 3, 100));
        Assert.NotEqual(a, DisasterDirector.RollAt(Seed, 2, 101));

        Assert.Equal(DisasterDirector.RollAt(Seed, -5, -10), DisasterDirector.RollAt(Seed, 0, 0));
    }

    [Fact]
    public void RollAt_AllTypesSeveritiesAndCompartmentsReachable_AndRarityWeighted()
    {
        var kindCounts = new Dictionary<DisasterKind, int>();
        var rarityCounts = new Dictionary<DisasterRarity, int>();
        var severitySeen = new HashSet<DisasterSeverity>();
        foreach (DisasterKind kind in Enum.GetValues<DisasterKind>())
        {
            kindCounts[kind] = 0;
        }

        foreach (DisasterRarity rarity in Enum.GetValues<DisasterRarity>())
        {
            rarityCounts[rarity] = 0;
        }

        var compartments = new HashSet<ShipCompartmentKind>();
        for (long tick = 0; tick < 4000; tick++)
        {
            DisasterRoll roll = DisasterDirector.RollAt(Seed, 1, tick);
            kindCounts[roll.Kind]++;
            rarityCounts[DisasterCatalog.Get(roll.Kind).Rarity]++;
            severitySeen.Add(roll.Severity);
            compartments.Add(roll.Compartment);

            DisasterDefinition def = DisasterCatalog.Get(roll.Kind);
            Assert.InRange(roll.Severity, def.MinSeverity, def.MaxSeverity);
            Assert.NotEqual(ShipCompartmentMask.None, DisasterCatalog.ToMask(roll.Compartment) & def.Compartments);
        }

        foreach (DisasterKind kind in Enum.GetValues<DisasterKind>())
        {
            Assert.True(kindCounts[kind] > 0, $"Тип {kind} не выпал ни разу.");
        }

        foreach (DisasterSeverity severity in Enum.GetValues<DisasterSeverity>())
        {
            Assert.Contains(severity, severitySeen);
        }

        foreach (ShipCompartmentKind compartment in Enum.GetValues<ShipCompartmentKind>())
        {
            Assert.Contains(compartment, compartments);
        }

        Assert.True(rarityCounts[DisasterRarity.Common] > rarityCounts[DisasterRarity.Uncommon]);
        Assert.True(rarityCounts[DisasterRarity.Uncommon] > rarityCounts[DisasterRarity.Rare]);
        Assert.True(rarityCounts[DisasterRarity.Rare] > 0);
    }

    [Fact]
    public void RollAt_SeverityWeightsAffectDistribution_AndConfigNormalized()
    {
        var config = new DisasterConfig
        {
            SeverityWeightMinor = 1,
            SeverityWeightModerate = 1,
            SeverityWeightSevere = 10000,
            SeverityWeightCritical = 1,
        }.Normalize();
        int severe = 0;
        for (long tick = 0; tick < 1000; tick++)
        {
            DisasterRoll roll = DisasterDirector.RollAt(Seed, 1, tick, config);
            DisasterDefinition def = DisasterCatalog.Get(roll.Kind);
            if (def.MaxSeverity >= DisasterSeverity.Severe && roll.Severity == DisasterSeverity.Severe)
            {
                severe++;
            }
        }

        Assert.True(severe > 500);
    }

    [Fact]
    public void TrySpawn_DeterministicAndRespectsActiveLimitAndCooldowns()
    {
        var config = new DisasterConfig
        {
            MaxActiveDisasters = 2,
            MinGapBetweenDisastersSeconds = 0.0,
        }.Normalize();
        DisasterContext ctx = DisasterContext.Create(Seed, 4, 0.0);
        DisasterDirector directorA = DisasterDirector.Create(Seed, 4);
        DisasterDirector directorB = DisasterDirector.Create(Seed, 4);
        ShipSystemsState stateA = DisasterSystem.CreateState(config);
        ShipSystemsState stateB = DisasterSystem.CreateState(config);

        Assert.True(directorA.TrySpawn(stateA, out DisasterInstance? firstA));
        Assert.True(directorB.TrySpawn(stateB, out DisasterInstance? firstB));
        Assert.NotNull(firstA);
        Assert.NotNull(firstB);
        Assert.Equal(firstA!.Kind, firstB!.Kind);
        Assert.Equal(firstA.Compartment, firstB.Compartment);
        Assert.Equal(firstA.Severity, firstB.Severity);
        Assert.Equal(DisasterPhase.Telegraphing, firstA.Phase);
        Assert.Equal(DisasterSource.Director, firstA.Source);
        Assert.Equal(1, stateA.SpawnCount);
        Assert.Equal(2, stateA.NextInstanceId);
        Assert.Equal(firstA.Kind, stateA.LastSpawnedKind);
        DisasterDefinition def = DisasterCatalog.Get(firstA.Kind);
        Assert.Equal(stateA.ElapsedSeconds + def.CooldownSeconds, stateA.CooldownUntilSecond(firstA.Kind));

        Assert.True(directorA.TrySpawn(stateA, out DisasterInstance? secondA));
        Assert.True(directorB.TrySpawn(stateB, out DisasterInstance? secondB));
        Assert.NotNull(secondA);
        Assert.NotNull(secondB);
        Assert.NotEqual(firstA.Kind, secondA!.Kind);
        Assert.Equal(secondA.Kind, secondB!.Kind);
        Assert.Equal(secondA.Compartment, secondB.Compartment);
        Assert.Equal(2, stateA.ActiveDisasters.Count);
        Assert.False(directorA.TrySpawn(stateA, out DisasterInstance? third));
        Assert.Null(third);
        Assert.Null(directorA.Roll(stateA));
        Assert.Equal(2, stateA.SpawnCount);

        DisasterSystem.Step(stateA, null, 0.5, ctx);
        DisasterSystem.Step(stateB, null, 0.5, ctx);
        Assert.Equal(DisasterSystem.ToJson(stateA), DisasterSystem.ToJson(stateB));
    }

    [Fact]
    public void TrySpawn_RespectsGapBetweenDisasters()
    {
        var config = new DisasterConfig
        {
            MaxActiveDisasters = 3,
            MinGapBetweenDisastersSeconds = 45.0,
        }.Normalize();
        DisasterDirector director = DisasterDirector.Create(Seed, 0);
        ShipSystemsState state = DisasterSystem.CreateState(config);
        DisasterContext ctx = DisasterContext.Create(Seed, 0, 0.0);

        Assert.True(director.TrySpawn(state, out _));
        Assert.Equal(45.0, state.NextSpawnAllowedSecond);
        Assert.False(director.TrySpawn(state, out _));

        DisasterSystem.Step(state, null, 10.0, ctx);
        Assert.False(director.TrySpawn(state, out _));

        DisasterSystem.Step(state, null, 34.0, ctx);
        Assert.False(director.TrySpawn(state, out _));

        DisasterSystem.Step(state, null, 1.0, ctx);
        Assert.True(director.TrySpawn(state, out _));
        Assert.Equal(90.0, state.NextSpawnAllowedSecond);
    }

    [Fact]
    public void Cooldown_BlocksKindUntillExpiry_AndThenAllowsAgain()
    {
        var config = new DisasterConfig
        {
            MaxActiveDisasters = 4,
            MinGapBetweenDisastersSeconds = 0.0,
        }.Normalize();
        DisasterContext ctx = DisasterContext.Create(Seed, 0, 0.0);
        DisasterDirector director = DisasterDirector.Create(Seed, 0);
        ShipSystemsState state = DisasterSystem.CreateState(config);
        DisasterInstance gravity = DisasterSystem.Trigger(
            state,
            DisasterKind.GravityFailure,
            DisasterSeverity.Moderate,
            ShipCompartmentKind.Bridge);
        Assert.Equal(210.0, state.CooldownUntilSecond(DisasterKind.GravityFailure));

        DisasterSystem.Step(state, null, 205.0, ctx);
        Assert.Equal(205.0, state.ElapsedSeconds);
        for (int i = 0; i < 400; i++)
        {
            DisasterRoll? roll = director.Roll(state);
            Assert.NotNull(roll);
            Assert.NotEqual(DisasterKind.GravityFailure, roll!.Kind);
            DisasterSystem.Step(state, null, 0.0, ctx);
        }

        DisasterSystem.Step(state, null, 10.0, ctx);
        Assert.Equal(215.0, state.ElapsedSeconds);
        bool sawGravity = false;
        for (int i = 0; i < 2000 && !sawGravity; i++)
        {
            DisasterRoll? roll = director.Roll(state);
            Assert.NotNull(roll);
            if (roll!.Kind == DisasterKind.GravityFailure)
            {
                Assert.NotEqual(gravity.Compartment, roll.Compartment);
                sawGravity = true;
            }

            DisasterSystem.Step(state, null, 0.0, ctx);
        }

        Assert.True(sawGravity);
    }

    [Fact]
    public void Roll_ReturnsNullWhenEvacuated_AndTrySpawnBlocked()
    {
        var config = new DisasterConfig
        {
            MaxActiveDisasters = 4,
            MinGapBetweenDisastersSeconds = 0.0,
            DamagedHullThreshold = 99.0,
            CriticalHullThreshold = 90.0,
            EvacuationHullThreshold = 80.0,
            MeteorBreachChancePermille = 0,
        }.Normalize();
        DisasterContext ctx = DisasterContext.Create(Seed, 0, 0.0);
        DisasterDirector director = DisasterDirector.Create(Seed, 0);
        ShipSystemsState state = DisasterSystem.CreateState(config);

        DisasterSystem.Trigger(state, DisasterKind.MeteorBarrage, DisasterSeverity.Critical, ShipCompartmentKind.Hold);
        DisasterSystem.Trigger(state, DisasterKind.MeteorBarrage, DisasterSeverity.Critical, ShipCompartmentKind.Bridge);
        DisasterSystem.Trigger(state, DisasterKind.MeteorBarrage, DisasterSeverity.Critical, ShipCompartmentKind.Engine);
        DisasterSystem.Trigger(state, DisasterKind.MeteorBarrage, DisasterSeverity.Critical, ShipCompartmentKind.Airlock);

        for (int i = 0; i < 60 && !state.IsEvacuated; i++)
        {
            DisasterSystem.Step(state, null, 0.5, ctx);
        }

        Assert.True(state.IsEvacuated, $"Статус не дошёл до эвакуации: hull={state.OverallHullIntegrity:0.0}, status={state.Status}");
        Assert.True(state.EvacuationsOrdered >= 1);
        Assert.Null(director.Roll(state));
        Assert.False(director.TrySpawn(state, out DisasterInstance? spawned));
        Assert.Null(spawned);
    }

    [Fact]
    public void Trigger_ValidatesArgumentsClampsSeverityAndRespectsLimit()
    {
        var config = new DisasterConfig { MaxActiveDisasters = 1 }.Normalize();
        ShipSystemsState state = DisasterSystem.CreateState(config);
        Assert.Throws<ArgumentNullException>(() => DisasterSystem.Trigger(null!, DisasterKind.Fire, DisasterSeverity.Minor, ShipCompartmentKind.Hold));
        Assert.Throws<ArgumentOutOfRangeException>(() => DisasterSystem.Trigger(state, (DisasterKind)99, DisasterSeverity.Minor, ShipCompartmentKind.Hold));
        Assert.Throws<ArgumentOutOfRangeException>(() => DisasterSystem.Trigger(state, DisasterKind.Fire, (DisasterSeverity)99, ShipCompartmentKind.Hold));
        Assert.Throws<ArgumentOutOfRangeException>(() => DisasterSystem.Trigger(state, DisasterKind.Fire, DisasterSeverity.Minor, (ShipCompartmentKind)99));
        Assert.Throws<ArgumentException>(() => DisasterSystem.Trigger(state, DisasterKind.ReactorOverheat, DisasterSeverity.Minor, ShipCompartmentKind.Hold));

        DisasterInstance gravity = DisasterSystem.Trigger(
            state,
            DisasterKind.GravityFailure,
            DisasterSeverity.Critical,
            ShipCompartmentKind.Quarters);
        Assert.Equal(DisasterSeverity.Severe, gravity.Severity);
        Assert.Single(state.ActiveDisasters);

        Assert.Throws<InvalidOperationException>(() => DisasterSystem.Trigger(state, DisasterKind.Fire, DisasterSeverity.Minor, ShipCompartmentKind.Hold));
        Assert.False(DisasterSystem.TryTrigger(state, DisasterKind.Fire, DisasterSeverity.Minor, ShipCompartmentKind.Hold, out DisasterInstance? none));
        Assert.Null(none);
        Assert.Throws<ArgumentException>(() => DisasterSystem.TryTrigger(
            state,
            DisasterKind.ReactorOverheat,
            DisasterSeverity.Minor,
            ShipCompartmentKind.Hold,
            out _));
    }

    [Fact]
    public void Director_DifferentSeedsProduceDifferentSpawnSequences()
    {
        var config = new DisasterConfig
        {
            MaxActiveDisasters = 4,
            MinGapBetweenDisastersSeconds = 0.0,
        }.Normalize();
        DisasterDirector a = DisasterDirector.Create(Seed, 0);
        DisasterDirector b = DisasterDirector.Create(Seed + 77UL, 0);
        ShipSystemsState stateA = DisasterSystem.CreateState(config);
        ShipSystemsState stateB = DisasterSystem.CreateState(config);
        DisasterContext ctxA = DisasterContext.Create(Seed, 0, 0.0);
        DisasterContext ctxB = DisasterContext.Create(Seed + 77UL, 0, 0.0);
        var seqA = new List<string>();
        var seqB = new List<string>();
        for (int i = 0; i < 20; i++)
        {
            DisasterSystem.Step(stateA, null, 0.0, ctxA);
            DisasterSystem.Step(stateB, null, 0.0, ctxB);
            DisasterRoll? ra = a.Roll(stateA);
            DisasterRoll? rb = b.Roll(stateB);
            if (ra is not null)
            {
                seqA.Add($"{ra.Kind}:{ra.Compartment}:{ra.Severity}");
            }

            if (rb is not null)
            {
                seqB.Add($"{rb.Kind}:{rb.Compartment}:{rb.Severity}");
            }
        }

        Assert.NotEmpty(seqA);
        Assert.NotEmpty(seqB);
        Assert.NotEqual(seqA, seqB);
    }
}
