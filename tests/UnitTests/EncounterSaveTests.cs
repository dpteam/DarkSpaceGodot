using System;
using System.Collections.Generic;
using System.IO;
using DarkSpace.Core.Data;
using DarkSpace.Core.Encounters;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты сохранения/восстановления директора встреч: JSON round-trip и битые данные.</summary>
public sealed class EncounterSaveTests
{
    private const ulong WorldSeed = 0x51A7D0FFEE1234UL;

    private static EncounterDirectorConfig SaveConfig(int maxActive = 2) => new()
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
    public void SaveRestore_RoundTrip_PreservesActiveEncounterAndContinuation()
    {
        EncounterDirectorConfig config = SaveConfig(8);
        EncounterDirector director = EncounterDirector.Create(WorldSeed, 0, 0, config: config);
        bool resolvedAny = false;
        for (long slot = 0; slot < 30; slot++)
        {
            director.AdvanceTo(slot * 10);
            if (director.ActiveEncounters.Count >= 2)
            {
                continue;
            }

            if (director.TrySpawn(out EncounterInstance? spawned) && spawned is not null && !resolvedAny)
            {
                Vector3D spawnedPos = director.Snapshot(spawned, Vector3D.Zero).PositionAu;
                EncounterOutcome firstOutcome =
                    director.ResolveChoice(spawned, FindChoiceIndex(spawned, EncounterChoiceKind.Retreat), spawnedPos);
                Assert.False(firstOutcome.TimedOut);
                resolvedAny = true;
            }
        }

        Assert.True(resolvedAny, "За 30 слотов должна появиться и разрешиться хотя бы одна встреча.");
        Assert.Equal(2, director.ActiveEncounters.Count);

        director.AdvanceTo(350);
        director.TrySpawn(out _);

        EncounterSaveState state = director.CaptureSave();
        string json = director.WriteState();
        Assert.Equal(json, EncounterSaveState.ToJson(state));
        Assert.Equal(json, director.WriteState());
        Assert.True(state.SpawnCount >= 1);
        Assert.True(state.OutcomeCount >= 1);
        Assert.NotEmpty(state.Cooldowns);
        Assert.NotEmpty(state.ActiveEncounters);

        var cooldownTypes = new List<string>();
        foreach (EncounterSaveState.CooldownData cooldown in state.Cooldowns)
        {
            cooldownTypes.Add(cooldown.TypeId);
        }

        int catalogOrderIndex = -1;
        foreach (string typeId in cooldownTypes)
        {
            int currentOrder = IndexInCatalog(typeId);
            Assert.True(currentOrder > catalogOrderIndex, "Кулдауны должны сериализоваться в порядке каталога.");
            catalogOrderIndex = currentOrder;
        }

        EncounterDirector restored = EncounterDirector.ReadState(json, config);
        Assert.Equal(json, restored.WriteState());
        Assert.Equal(director.SpawnCount, restored.SpawnCount);
        Assert.Equal(director.OutcomeCount, restored.OutcomeCount);
        Assert.Equal(director.LastProcessedSlot, restored.LastProcessedSlot);
        Assert.Equal(director.NextSpawnAllowedSecond, restored.NextSpawnAllowedSecond);
        Assert.Equal(director.ActiveEncounters.Count, restored.ActiveEncounters.Count);
        for (int i = 0; i < director.ActiveEncounters.Count; i++)
        {
            EncounterInstance expected = director.ActiveEncounters[i];
            EncounterInstance actual = restored.ActiveEncounters[i];
            Assert.Equal(expected.ToInvariantString(), actual.ToInvariantString());
            Assert.Equal(expected.Choices.Count, actual.Choices.Count);
            for (int c = 0; c < expected.Choices.Count; c++)
            {
                Assert.Equal(expected.Choices[c], actual.Choices[c]);
            }
        }

        for (long slot = 36; slot < 70; slot++)
        {
            long tick = slot * 10;
            director.AdvanceTo(tick);
            restored.AdvanceTo(tick);
            bool a = director.TrySpawn(out EncounterInstance? firstNew);
            bool b = restored.TrySpawn(out EncounterInstance? secondNew);
            Assert.Equal(a, b);
            Assert.Equal(firstNew?.ToInvariantString(), secondNew?.ToInvariantString());
            if (!a || firstNew is null || secondNew is null)
            {
                continue;
            }

            int indexA = FindChoiceIndex(firstNew, EncounterChoiceKind.Retreat);
            int indexB = FindChoiceIndex(secondNew, EncounterChoiceKind.Retreat);
            Vector3D posA = director.Snapshot(firstNew, Vector3D.Zero).PositionAu;
            Vector3D posB = restored.Snapshot(secondNew, Vector3D.Zero).PositionAu;
            EncounterOutcome outcomeA = director.ResolveChoice(firstNew, indexA, posA);
            EncounterOutcome outcomeB = restored.ResolveChoice(secondNew, indexB, posB);
            Assert.Equal(outcomeA.ToInvariantString(), outcomeB.ToInvariantString());
        }

        Assert.Equal(director.WriteState(), restored.WriteState());
    }

    [Fact]
    public void SaveRestore_PreservesActiveEncounterForEveryAnchor()
    {
        foreach (EncounterAnchor anchor in new[] { EncounterAnchor.StarOrbit, EncounterAnchor.FixedPoint, EncounterAnchor.PlanetBody })
        {
            (EncounterDirector director, EncounterInstance instance) = CreateWithAnchor(anchor);
            EncounterDirectorConfig config = director.Config;
            string json = director.WriteState();
            EncounterDirector restored = EncounterDirector.ReadState(json, config);
            Assert.Single(restored.ActiveEncounters);
            EncounterInstance actual = restored.ActiveEncounters[0];
            Assert.Equal(instance.ToInvariantString(), actual.ToInvariantString());
            Assert.Equal(anchor, actual.Anchor);
            Vector3D playerPos = new Vector3D(1.5, -2.5, 0.5);
            Assert.Equal(
                director.Snapshot(instance, playerPos).PositionAu,
                restored.Snapshot(actual, playerPos).PositionAu);
            Assert.Equal(
                EncounterLod.Detailed,
                director.GetLod(instance, director.Snapshot(instance, Vector3D.Zero).PositionAu));
            Assert.Equal(json, restored.WriteState());
        }
    }

    [Fact]
    public void Restore_UsesExternalClock_AndContinuesAfterRestore()
    {
        EncounterDirectorConfig config = SaveConfig(2);
        long now = 0;
        EncounterDirector director = EncounterDirector.Create(WorldSeed, 0, 0, config: config, clock: () => now);
        Assert.True(director.TrySpawn(out EncounterInstance? instance));
        Assert.NotNull(instance);
        string json = director.WriteState();
        Assert.Equal(0, EncounterSaveState.FromJson(json).ClockSeconds);

        now = 15;
        json = director.WriteState();
        EncounterDirector restored = EncounterDirector.ReadState(json, config, clock: () => now);
        Assert.Equal(15, restored.NowSeconds);
        Assert.Equal(15, restored.CaptureSave().ClockSeconds);
        Assert.Equal(0, restored.AdvanceTo(10));
        Assert.Equal(85, restored.AdvanceTo(100));
        Assert.Equal(15, restored.NowSeconds);
        now = 500;
        Assert.Equal(500, restored.NowSeconds);
        Assert.Equal(500, restored.CaptureSave().ClockSeconds);
        EncounterDirector again = EncounterDirector.ReadState(restored.WriteState(), config, clock: () => now);
        Assert.Equal(restored.WriteState(), again.WriteState());
    }

    [Fact]
    public void Restore_AfterExpiry_AllowsTimeout()
    {
        (EncounterDirector director, EncounterInstance instance) = CreateWithAnchor(EncounterAnchor.FixedPoint);
        EncounterDirectorConfig config = director.Config;
        EncounterDirector restored = EncounterDirector.ReadState(director.WriteState(), config);
        EncounterInstance active = restored.ActiveEncounters[0];
        Assert.True(restored.AdvanceTo(active.ExpiresAtSecond + 1) > 0);
        EncounterOutcome timeout = restored.ResolveTimeout(active);
        Assert.True(timeout.TimedOut);
        Assert.Equal(active.TimeoutChoiceIndex, timeout.ChoiceIndex);
        Assert.Empty(restored.ActiveEncounters);
        Assert.Equal(timeout.Code, restored.GetHistory()[^1].Code);
    }

    [Fact]
    public void Restore_CustomVersions_MustMatchConfiguration()
    {
        var customConfig = new EncounterDirectorConfig
        {
            ContentVersion = 2,
            RulesetVersion = 3,
            SpawnChanceBasisPoints = 10000,
            SpawnSlotSeconds = 10,
            MinSpawnGapSeconds = 0,
            MaxActiveEncounters = 2,
            RarityWeightCommon = 1000,
            RarityWeightUncommon = 1000,
            RarityWeightRare = 1000,
            RarityWeightLegendary = 1000,
        };
        EncounterDirector director = EncounterDirector.Create(WorldSeed, 0, 0, config: customConfig);
        Assert.True(director.TrySpawn(out _));
        string json = director.WriteState();
        EncounterDirector restored = EncounterDirector.ReadState(json, customConfig);
        Assert.Equal(json, restored.WriteState());
        Assert.Throws<InvalidDataException>(() => EncounterDirector.ReadState(json, SaveConfig(2)));
        Assert.Throws<InvalidDataException>(() => EncounterDirector.ReadState(json));
    }

    [Fact]
    public void ReadState_BrokenJson_ThrowsInvalidData()
    {
        Assert.Throws<ArgumentNullException>(() => EncounterDirector.ReadState(null!));
        Assert.Throws<ArgumentNullException>(() => EncounterSaveState.FromJson(null!));
        foreach (string broken in new[] { "", "   ", "{not-json", "null", "[]", "{}" })
        {
            Assert.Throws<InvalidDataException>(() => EncounterDirector.ReadState(broken));
        }
    }

    [Fact]
    public void Restore_RejectsMutatedState_GenericFields()
    {
        AssertInvalid(state => state.SchemaVersion = 2);
        AssertInvalid(state => state.ContentVersion = 99);
        AssertInvalid(state => state.RulesetVersion = 99);
        AssertInvalid(state => state.GalaxyIndex = -1);
        AssertInvalid(state => state.GalaxyIndex = 256);
        AssertInvalid(state => state.SystemIndex = -1);
        AssertInvalid(state => state.SystemIndex = 100000);
        AssertInvalid(state => state.ClockSeconds = -1);
        AssertInvalid(state => state.LastProcessedSlot = -2);
        AssertInvalid(state => state.LastProcessedSlot = 9999);
        AssertInvalid(state => state.LastProcessedSlot = -1);
        AssertInvalid(state => state.NextSpawnAllowedSecond = -1);
        AssertInvalid(state => state.SpawnCount = -1);
        AssertInvalid(state => state.OutcomeCount = -1);
        AssertInvalid(state => state.OutcomeCount = 0);
        AssertInvalid(state => state.Cooldowns = null!);
        AssertInvalid(state => state.ActiveEncounters = null!);
        AssertInvalid(state => state.Cooldowns.Add(null!));
        AssertInvalid(state => state.Cooldowns[0].TypeId = "unknown_type");
        AssertInvalid(state => state.Cooldowns[0].TypeId = null!);
        AssertInvalid(state => state.Cooldowns[0].LastResolvedSecond = -1);
        AssertInvalid(state => state.Cooldowns[0].LastResolvedSecond = state.ClockSeconds + 5);
        AssertInvalid(state => state.Cooldowns.Add(new EncounterSaveState.CooldownData
        {
            TypeId = state.Cooldowns[0].TypeId,
            LastResolvedSecond = state.Cooldowns[0].LastResolvedSecond,
        }));
        AssertInvalid(state => state.ActiveEncounters.Add(null!));
        AssertInvalid(state => state.ActiveEncounters[0].TypeId = "unknown_type");
        AssertInvalid(state => state.ActiveEncounters[0].TypeId = null!);
        AssertInvalid(state => state.ActiveEncounters[0].Id = 0);
        AssertInvalid(state => state.ActiveEncounters.Add(CloneActive(state.ActiveEncounters[0])), SaveConfig(1));
        AssertInvalid(state => state.SpawnCount = 0);
        AssertInvalid(state => state.ActiveEncounters[0].Anchor = FlipAnchor(state.ActiveEncounters[0].Anchor));
        AssertInvalid(state => state.ActiveEncounters[0].RadiusAu = 0.0);
        AssertInvalid(state => state.ActiveEncounters[0].RadiusAu = double.NaN);
        AssertInvalid(state => state.ActiveEncounters[0].RadiusAu = double.PositiveInfinity);
        AssertInvalid(state => state.ActiveEncounters[0].SignalRadiusAu = 0.0);
        AssertInvalid(state => state.ActiveEncounters[0].InteractionRadiusAu = -1.0);
        AssertInvalid(state => state.ActiveEncounters[0].InteractionRadiusAu = state.ActiveEncounters[0].SignalRadiusAu + 10.0);
        AssertInvalid(state => state.ActiveEncounters[0].Signature = 101);
        AssertInvalid(state => state.ActiveEncounters[0].Signature = -1);
        AssertInvalid(state => state.ActiveEncounters[0].SpawnedAtSecond = -1);
        AssertInvalid(state => state.ActiveEncounters[0].SpawnedAtSecond = state.ClockSeconds + 1);
        AssertInvalid(state => state.ActiveEncounters[0].ExpiresAtSecond += 1);
        AssertInvalid(state =>
        {
            state.ActiveEncounters[0].FixedHeadingX = 0.0;
            state.ActiveEncounters[0].FixedHeadingY = 0.0;
            state.ActiveEncounters[0].FixedHeadingZ = 0.0;
        });
        AssertInvalid(state => state.ActiveEncounters[0].FixedPositionX = double.NaN);
        AssertInvalid(state => state.ActiveEncounters[0].LocalOffsetZ = double.PositiveInfinity);
    }

    [Fact]
    public void Restore_RejectsMutatedState_AnchorSpecificRules()
    {
        EncounterDirectorConfig orbitConfig = SaveConfig(2);
        EncounterSaveState orbitState = CreateWithAnchor(EncounterAnchor.StarOrbit).Director.CaptureSave();
        AssertInvalidOn(orbitState, orbitConfig, state => state.ActiveEncounters[0].Orbit = null);
        AssertInvalidOn(orbitState, orbitConfig, state => state.ActiveEncounters[0].HostBodyIndex = 0);
        AssertInvalidOn(orbitState, orbitConfig, state => state.ActiveEncounters[0].Orbit!.Eccentricity = 1.0);
        AssertInvalidOn(orbitState, orbitConfig, state => state.ActiveEncounters[0].Orbit!.Eccentricity = -0.1);
        AssertInvalidOn(orbitState, orbitConfig, state => state.ActiveEncounters[0].Orbit!.SemiMajorAxis = 0.0);
        AssertInvalidOn(orbitState, orbitConfig, state => state.ActiveEncounters[0].Orbit!.PeriodSeconds = 0.0);
        AssertInvalidOn(orbitState, orbitConfig, state => state.ActiveEncounters[0].Orbit!.Inclination = double.NaN);
        AssertInvalidOn(orbitState, orbitConfig, state => state.ActiveEncounters[0].Orbit!.MeanAnomalyAtEpoch = double.PositiveInfinity);

        EncounterDirectorConfig fixedConfig = SaveConfig(2);
        EncounterSaveState fixedState = CreateWithAnchor(EncounterAnchor.FixedPoint).Director.CaptureSave();
        AssertInvalidOn(fixedState, fixedConfig, state => state.ActiveEncounters[0].Orbit = new EncounterSaveState.OrbitFields
        {
            BodyIndex = -1,
            SemiMajorAxis = 1.0,
            Eccentricity = 0.0,
            PeriodSeconds = 600.0,
        });
        AssertInvalidOn(fixedState, fixedConfig, state => state.ActiveEncounters[0].HostBodyIndex = 0);

        EncounterDirectorConfig planetConfig = SaveConfig(2);
        EncounterSaveState planetState = CreateWithAnchor(EncounterAnchor.PlanetBody).Director.CaptureSave();
        AssertInvalidOn(planetState, planetConfig, state => state.ActiveEncounters[0].HostBodyIndex = -1);
        AssertInvalidOn(planetState, planetConfig, state => state.ActiveEncounters[0].HostBodyIndex = 999);
        AssertInvalidOn(planetState, planetConfig, state => state.ActiveEncounters[0].Orbit = new EncounterSaveState.OrbitFields
        {
            BodyIndex = -1,
            SemiMajorAxis = 1.0,
            Eccentricity = 0.0,
            PeriodSeconds = 600.0,
        });
    }

    private static void AssertInvalid(Action<EncounterSaveState> mutate, EncounterDirectorConfig? config = null)
    {
        EncounterSaveState state = BuildRichState();
        mutate(state);
        Assert.Throws<InvalidDataException>(() => EncounterDirector.Restore(state, config ?? SaveConfig(2)));
    }

    private static void AssertInvalidOn(
        EncounterSaveState source,
        EncounterDirectorConfig config,
        Action<EncounterSaveState> mutate)
    {
        string json = EncounterSaveState.ToJson(source);
        EncounterSaveState copy = EncounterSaveState.FromJson(json);
        mutate(copy);
        Assert.Throws<InvalidDataException>(() => EncounterDirector.Restore(copy, config));
    }

    private static EncounterSaveState BuildRichState()
    {
        EncounterDirectorConfig config = SaveConfig(2);
        EncounterDirector director = EncounterDirector.Create(WorldSeed, 0, 0, config: config);
        EncounterInstance? resolved = null;
        for (long slot = 0; slot < 40 && resolved is null; slot++)
        {
            director.AdvanceTo(slot * 10);
            if (director.TrySpawn(out EncounterInstance? candidate) && candidate is not null)
            {
                Vector3D pos = director.Snapshot(candidate, Vector3D.Zero).PositionAu;
                director.ResolveChoice(candidate, FindChoiceIndex(candidate, EncounterChoiceKind.Retreat), pos);
                resolved = candidate;
            }
        }

        Assert.NotNull(resolved);
        for (long slot = 41; slot < 80; slot++)
        {
            director.AdvanceTo(slot * 10);
            if (director.TrySpawn(out _))
            {
                break;
            }
        }

        EncounterSaveState state = director.CaptureSave();
        Assert.NotEmpty(state.Cooldowns);
        Assert.NotEmpty(state.ActiveEncounters);
        return state;
    }

    private static (EncounterDirector Director, EncounterInstance Instance) CreateWithAnchor(EncounterAnchor anchor)
    {
        EncounterDirectorConfig config = SaveConfig(1);
        for (ulong seedIndex = 1; seedIndex <= 12; seedIndex++)
        {
            ulong seed = WorldSeed + (seedIndex * 101UL);
            EncounterDirector director = EncounterDirector.Create(seed, 0, 0, config: config);
            for (long slot = 0; slot < 300; slot++)
            {
                director.AdvanceTo(slot * 10);
                if (!director.TrySpawn(out EncounterInstance? candidate) || candidate is null)
                {
                    continue;
                }

                if (candidate.Anchor == anchor)
                {
                    return (director, candidate);
                }

                Vector3D pos = director.Snapshot(candidate, Vector3D.Zero).PositionAu;
                director.ResolveChoice(candidate, FindChoiceIndex(candidate, EncounterChoiceKind.Retreat), pos);
            }
        }

        throw new InvalidOperationException($"Не удалось получить встречу с привязкой {anchor}.");
    }

    private static EncounterSaveState.ActiveEncounterData CloneActive(EncounterSaveState.ActiveEncounterData source)
        => new()
        {
            Id = source.Id,
            Seed = source.Seed,
            TypeId = source.TypeId,
            Anchor = source.Anchor,
            HostBodyIndex = source.HostBodyIndex,
            Orbit = source.Orbit,
            FixedPositionX = source.FixedPositionX,
            FixedPositionY = source.FixedPositionY,
            FixedPositionZ = source.FixedPositionZ,
            LocalOffsetX = source.LocalOffsetX,
            LocalOffsetY = source.LocalOffsetY,
            LocalOffsetZ = source.LocalOffsetZ,
            FixedHeadingX = source.FixedHeadingX,
            FixedHeadingY = source.FixedHeadingY,
            FixedHeadingZ = source.FixedHeadingZ,
            RadiusAu = source.RadiusAu,
            SignalRadiusAu = source.SignalRadiusAu,
            InteractionRadiusAu = source.InteractionRadiusAu,
            Signature = source.Signature,
            SpawnedAtSecond = source.SpawnedAtSecond,
            ExpiresAtSecond = source.ExpiresAtSecond,
        };

    private static EncounterAnchor FlipAnchor(EncounterAnchor anchor) => anchor switch
    {
        EncounterAnchor.StarOrbit => EncounterAnchor.FixedPoint,
        EncounterAnchor.FixedPoint => EncounterAnchor.StarOrbit,
        _ => EncounterAnchor.StarOrbit,
    };

    private static int IndexInCatalog(string typeId)
    {
        for (int i = 0; i < EncounterCatalog.All.Count; i++)
        {
            if (string.Equals(EncounterCatalog.All[i].Id, typeId, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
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

        throw new InvalidOperationException($"У типа {instance.TypeId} нет выбора {kind}.");
    }
}
