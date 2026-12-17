using System;
using System.Collections.Generic;
using System.IO;
using DarkSpace.Core.Horror;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты сохранения хоррора: JSON schema 1, round-trip, детерминизм и битые данные.</summary>
public sealed class HorrorStateTests
{
    [Fact]
    public void State_RoundTripPreservesDirector()
    {
        HorrorEncounter encounter = HorrorTestKit.Spawn(101UL, out HorrorDirector director);
        director.AdvanceTo(encounter.SpawnedAtSecond + 10000);
        HorrorCaptivity? captivity = director.Capture(encounter);
        Assert.NotNull(captivity);
        director.ResolveCaptivity(captivity!, HorrorCaptivityAction.Observe);

        string json = director.WriteState();
        HorrorDirector restored = HorrorDirector.ReadState(json, HorrorTestKit.ForcedConfig());
        Assert.Equal(json, restored.WriteState());
        Assert.Equal(director.NowSeconds, restored.NowSeconds);
        Assert.Equal(director.LastProcessedSlot, restored.LastProcessedSlot);
        Assert.Equal(director.SpawnCount, restored.SpawnCount);
        Assert.Equal(director.ResolvedCount, restored.ResolvedCount);
        Assert.Equal(director.Stress, restored.Stress);
        Assert.Single(restored.Captivities);
        Assert.Equal(captivity!.Id, restored.Captivities[0].Id);
        Assert.Equal(captivity.TormentCount, restored.Captivities[0].TormentCount);
    }

    [Fact]
    public void State_RoundTripKeepsActiveEncountersAndCooldowns()
    {
        HorrorEncounter encounter = HorrorTestKit.Spawn(102UL, out HorrorDirector director);
        string json = director.WriteState();
        HorrorDirector restored = HorrorDirector.ReadState(json, HorrorTestKit.ForcedConfig());

        Assert.Single(restored.ActiveEncounters);
        Assert.Equal(encounter.Id, restored.ActiveEncounters[0].Id);
        Assert.Equal(encounter.RaceId, restored.ActiveEncounters[0].RaceId);
        Assert.False(restored.TrySpawn(HorrorTestKit.Site(), out _));

        restored.AdvanceTo(4200);
        Assert.True(restored.TrySpawn(HorrorTestKit.Site(), out _));
    }

    [Fact]
    public void State_FromJsonRejectsBrokenInput()
    {
        Assert.Throws<ArgumentNullException>(() => HorrorState.FromJson(null!));
        foreach (string json in new[] { string.Empty, "   ", "{not-json", "\"null\"", "[]" })
        {
            Assert.Throws<InvalidDataException>(() => HorrorState.FromJson(json));
        }

        HorrorState empty = HorrorState.FromJson("{}");
        Assert.Equal(HorrorState.CurrentSchemaVersion, empty.SchemaVersion);
        Assert.Throws<InvalidDataException>(() => HorrorDirector.Restore(empty));
    }

    [Fact]
    public void State_RestoreRejectsSchemaAndVersionMismatch()
    {
        HorrorState state = ValidState();
        state.SchemaVersion = 2;
        Assert.Throws<InvalidDataException>(() => HorrorDirector.Restore(state));

        HorrorState content = ValidState();
        content.ContentVersion = 2;
        Assert.Throws<InvalidDataException>(() => HorrorDirector.Restore(content));

        HorrorState rules = ValidState();
        rules.RulesetVersion = 2;
        Assert.Throws<InvalidDataException>(() => HorrorDirector.Restore(rules));

        HorrorState zero = ValidState();
        zero.ContentVersion = 0;
        Assert.Throws<InvalidDataException>(() => HorrorDirector.Restore(zero));
    }

    [Fact]
    public void State_RestoreRejectsNegativeTimesCountersAndStress()
    {
        var mutations = new List<Action<HorrorState>>
        {
            state => state.ClockSeconds = -1,
            state => state.LastProcessedSlot = -2,
            state => state.NextSpawnAllowedSecond = -1,
            state => state.SpawnCount = -1,
            state => state.ResolvedCount = -1,
            state => state.Stress = 101,
            state => state.Stress = -1,
        };

        foreach (Action<HorrorState> mutate in mutations)
        {
            HorrorState state = ValidState();
            mutate(state);
            Assert.Throws<InvalidDataException>(() => HorrorDirector.Restore(state));
        }
    }

    [Fact]
    public void State_RestoreRejectsNullLists()
    {
        var mutations = new List<Action<HorrorState>>
        {
            state => state.SiteCooldowns = null!,
            state => state.RaceCooldowns = null!,
            state => state.ActiveEncounters = null!,
            state => state.Captivities = null!,
            state => state.KnownLore = null!,
        };

        foreach (Action<HorrorState> mutate in mutations)
        {
            HorrorState state = ValidState();
            mutate(state);
            Assert.Throws<InvalidDataException>(() => HorrorDirector.Restore(state));
        }
    }

    [Fact]
    public void State_RestoreRejectsInvalidCooldowns()
    {
        HorrorState zeroKey = ValidState();
        zeroKey.SiteCooldowns.Add(new HorrorState.SiteCooldownData { SiteKey = 0, LastSpawnSecond = 1 });
        Assert.Throws<InvalidDataException>(() => HorrorDirector.Restore(zeroKey));

        HorrorState duplicate = ValidState();
        duplicate.SiteCooldowns.Add(new HorrorState.SiteCooldownData { SiteKey = 7, LastSpawnSecond = 10 });
        duplicate.SiteCooldowns.Add(new HorrorState.SiteCooldownData { SiteKey = 7, LastSpawnSecond = 20 });
        Assert.Throws<InvalidDataException>(() => HorrorDirector.Restore(duplicate));

        HorrorState unknownRace = ValidState();
        unknownRace.RaceCooldowns.Add(new HorrorState.RaceCooldownData { RaceId = "no_such_race", LastSpawnSecond = 1 });
        Assert.Throws<InvalidDataException>(() => HorrorDirector.Restore(unknownRace));

        HorrorState negative = ValidState();
        negative.SiteCooldowns.Add(new HorrorState.SiteCooldownData { SiteKey = 99, LastSpawnSecond = -5 });
        Assert.Throws<InvalidDataException>(() => HorrorDirector.Restore(negative));
    }

    [Fact]
    public void State_RestoreRejectsInvalidActiveEncounter()
    {
        var mutations = new List<Action<HorrorState>>
        {
            state => state.ActiveEncounters[0].Stage = HorrorEncounterStage.Captivity,
            state => state.ActiveEncounters[0].Stage = (HorrorEncounterStage)99,
            state => state.ActiveEncounters[0].SiteKey = 0,
            state => state.ActiveEncounters[0].RaceId = "no_such_race",
            state => state.ActiveEncounters[0].StageEnteredAtSecond = state.ActiveEncounters[0].SpawnedAtSecond - 1,
            state => state.ActiveEncounters[0].ExpiresAtSecond = state.ActiveEncounters[0].SpawnedAtSecond - 1,
            state => state.ActiveEncounters[0].WarningsShown = 6,
            state => state.ActiveEncounters[0].Id = 0,
            state => state.ActiveEncounters[0].Biome = (HorrorBiome)99,
        };

        foreach (Action<HorrorState> mutate in mutations)
        {
            HorrorState state = ValidState();
            mutate(state);
            Assert.Throws<InvalidDataException>(() => HorrorDirector.Restore(state));
        }

        HorrorState duplicate = ValidState();
        duplicate.ActiveEncounters.Add(CloneActive(duplicate.ActiveEncounters[0], duplicate.ActiveEncounters[0].Id));
        Assert.Throws<InvalidDataException>(() => HorrorDirector.Restore(duplicate));

        HorrorState tooMany = ValidState();
        tooMany.ActiveEncounters.Add(CloneActive(tooMany.ActiveEncounters[0], 1000));
        tooMany.ActiveEncounters.Add(CloneActive(tooMany.ActiveEncounters[0], 1001));
        HorrorConfig one = new()
        {
            Intensity = HorrorIntensity.Full,
            GraceSeconds = 0,
            BaseSpawnChancePermille = 1000,
            MaxSpawnChancePermille = 10000,
            MinSpawnGapSeconds = 0,
            SiteCooldownSeconds = 0,
            RaceCooldownSeconds = 0,
            MaxActiveEncounters = 1,
        };
        Assert.Throws<InvalidDataException>(() => HorrorDirector.Restore(tooMany, one));
    }

    [Fact]
    public void State_RestoreRejectsInvalidCaptivity()
    {
        var mutations = new List<Action<HorrorState>>
        {
            state => state.Captivities[0].SiteKey = 0,
            state => state.Captivities[0].EncounterId = 0,
            state => state.Captivities[0].RaceId = "no_such_race",
            state => state.Captivities[0].CapturedAtSecond = state.ClockSeconds + 1,
            state => state.Captivities[0].TormentCount = -1,
            state => state.Captivities[0].FailedAttempts = -1,
            state => state.Captivities[0].LostCredits = -1,
            state => state.Captivities[0].Injuries = (HorrorInjuries)(1 << 20),
        };

        foreach (Action<HorrorState> mutate in mutations)
        {
            HorrorState state = CaptivityState();
            mutate(state);
            Assert.Throws<InvalidDataException>(() => HorrorDirector.Restore(state));
        }
    }

    [Fact]
    public void State_RestoreRejectsBadLoreEntries()
    {
        HorrorState empty = ValidState();
        empty.KnownLore.Add(string.Empty);
        Assert.Throws<InvalidDataException>(() => HorrorDirector.Restore(empty));

        HorrorState longEntry = ValidState();
        longEntry.KnownLore.Add(new string('x', 81));
        Assert.Throws<InvalidDataException>(() => HorrorDirector.Restore(longEntry));

        HorrorState valid = ValidState();
        valid.KnownLore.Add("lore_whisper_kin");
        valid.KnownLore.Add("lore_whisper_kin");
        HorrorDirector restored = HorrorDirector.Restore(valid);
        Assert.Single(restored.KnownLore);
    }

    private static HorrorState ValidState()
    {
        HorrorTestKit.Spawn(201UL, out HorrorDirector director);
        return director.CaptureSave();
    }

    private static HorrorState CaptivityState()
    {
        HorrorTestKit.Capture(202UL, out HorrorDirector director);
        return director.CaptureSave();
    }

    private static HorrorState.ActiveHorrorData CloneActive(HorrorState.ActiveHorrorData source, ulong id = 1)
        => new()
        {
            Id = id,
            Seed = source.Seed,
            RaceId = source.RaceId,
            SiteKey = source.SiteKey,
            SiteKind = source.SiteKind,
            Biome = source.Biome,
            SpawnedAtSecond = source.SpawnedAtSecond,
            ExpiresAtSecond = source.ExpiresAtSecond,
            Stage = source.Stage,
            StageEnteredAtSecond = source.StageEnteredAtSecond,
            WarningsShown = source.WarningsShown,
        };
}