using System;
using System.Collections.Generic;
using DarkSpace.Core.Horror;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты стадийной эскалации встречи и директора хоррора: слоты, лимиты, кулдауны, детерминизм.</summary>
public sealed class HorrorEncounterTests
{
    [Fact]
    public void Encounter_EscalatesThroughEveryStage()
    {
        HorrorEncounter encounter = HorrorTestKit.Spawn(12UL, out _);
        long cursor = encounter.SpawnedAtSecond;
        Assert.Equal(HorrorEncounterStage.Tracks, encounter.StageAt(cursor));

        for (int stage = 0; stage < (int)HorrorEncounterStage.Captivity; stage++)
        {
            cursor += encounter.StageDurationSeconds((HorrorEncounterStage)stage);
            Assert.Equal((HorrorEncounterStage)(stage + 1), encounter.StageAt(cursor));
        }

        Assert.Equal(HorrorEncounterStage.Captivity, encounter.StageAt(cursor + 1000));
    }

    [Fact]
    public void Encounter_StageAtIsPure()
    {
        HorrorEncounter encounter = HorrorTestKit.Spawn(13UL, out _);
        Assert.Equal(HorrorEncounterStage.Tracks, encounter.StageAt(encounter.SpawnedAtSecond));
        Assert.Equal(HorrorEncounterStage.Captivity, encounter.StageAt(encounter.ExpiresAtSecond + 5000));
        Assert.Equal(HorrorEncounterStage.Tracks, encounter.Stage);
        Assert.Equal(0, encounter.WarningsShown);
    }

    [Fact]
    public void Encounter_AdvanceToUpdatesStageAndWarnings()
    {
        HorrorEncounter encounter = HorrorTestKit.Spawn(14UL, out _);
        int transitions = encounter.AdvanceTo(encounter.ExpiresAtSecond);
        Assert.Equal(4, transitions);
        Assert.Equal(HorrorEncounterStage.Captivity, encounter.Stage);
        Assert.Equal(4, encounter.WarningsShown);
        Assert.Equal(0, encounter.AdvanceTo(encounter.ExpiresAtSecond + 10));
    }

    [Fact]
    public void Encounter_StageDurationsArePositiveAndSoftModeIsSlower()
    {
        HorrorRuntimePair pair = CreatePair(15UL);
        foreach (HorrorEncounterStage stage in new[]
                 {
                     HorrorEncounterStage.Tracks,
                     HorrorEncounterStage.Whisper,
                     HorrorEncounterStage.Ambush,
                     HorrorEncounterStage.Chase,
                 })
        {
            int full = pair.Full.StageDurationSeconds(stage);
            int soft = pair.Soft.StageDurationSeconds(stage);
            Assert.InRange(full, 1, HorrorConfig.MaxSecondsLimit);
            Assert.True(soft >= full, $"Мягкий режим обязан не ускорять стадию {stage}.");
        }
    }

    [Fact]
    public void Encounter_NextStageAndExpiryAreConsistent()
    {
        HorrorEncounter encounter = HorrorTestKit.Spawn(16UL, out _);
        Assert.Equal(
            encounter.SpawnedAtSecond + encounter.StageDurationSeconds(HorrorEncounterStage.Tracks),
            encounter.NextStageAtSecond);

        long expectedExpiry = encounter.SpawnedAtSecond;
        for (int stage = 0; stage < (int)HorrorEncounterStage.Captivity; stage++)
        {
            expectedExpiry += encounter.StageDurationSeconds((HorrorEncounterStage)stage);
        }

        Assert.Equal(expectedExpiry + encounter.Config.LingerSeconds, encounter.ExpiresAtSecond);
        Assert.False(encounter.IsExpiredAt(encounter.ExpiresAtSecond));
        Assert.True(encounter.IsExpiredAt(encounter.ExpiresAtSecond + 1));
    }

    [Fact]
    public void Encounter_CaptureChanceGrowsWithStage()
    {
        HorrorEncounter encounter = HorrorTestKit.Spawn(17UL, out _);
        long tracks = encounter.SpawnedAtSecond;
        long whisper = tracks + encounter.StageDurationSeconds(HorrorEncounterStage.Tracks);
        long ambush = whisper + encounter.StageDurationSeconds(HorrorEncounterStage.Whisper);
        long chase = ambush + encounter.StageDurationSeconds(HorrorEncounterStage.Ambush);

        int atTracks = encounter.CaptureChancePermille(tracks);
        int atAmbush = encounter.CaptureChancePermille(ambush);
        int atChase = encounter.CaptureChancePermille(chase);

        Assert.Equal(0, atTracks);
        Assert.True(atAmbush >= atTracks);
        Assert.True(atChase >= atAmbush);
        Assert.Equal(encounter.Race.CaptureChancePermille, atChase);
    }

    [Fact]
    public void Encounter_PackSizeAndSnapshotMatchRaceData()
    {
        HorrorEncounter encounter = HorrorTestKit.Spawn(18UL, out _);
        Assert.InRange(encounter.PackSize, encounter.Race.PackMin, encounter.Race.PackMax);

        long now = encounter.SpawnedAtSecond + 1;
        HorrorEncounterSnapshot snapshot = encounter.ToSnapshot(now);
        Assert.Equal(encounter.Id, snapshot.Id);
        Assert.Equal(encounter.RaceId, snapshot.RaceId);
        Assert.Equal(encounter.Race.Name, snapshot.RaceName);
        Assert.Equal(HorrorEncounterStage.Tracks, snapshot.Stage);
        Assert.Equal(encounter.Race.Warnings[0], snapshot.Warning);
        Assert.False(snapshot.Expired);
        Assert.Equal(encounter.SiteKey, snapshot.SiteKey);
        Assert.Contains(encounter.Race.Name, encounter.Describe());
    }

    [Fact]
    public void Director_RequiresNewSlotAndRespectsActiveLimit()
    {
        HorrorConfig config = HorrorTestKit.ForcedConfig();
        HorrorDirector director = HorrorDirector.Create(21UL, config);
        HorrorSiteDescriptor site = HorrorTestKit.Site();

        director.AdvanceTo(3600);
        Assert.True(director.TrySpawn(site, out _));
        Assert.False(director.TrySpawn(site, out _));

        director.AdvanceTo(4200);
        Assert.True(director.TrySpawn(site, out _));
        director.AdvanceTo(4800);
        Assert.True(director.TrySpawn(site, out _));
        director.AdvanceTo(5400);
        Assert.True(director.TrySpawn(site, out _));
        Assert.Equal(config.MaxActiveEncounters, director.ActiveEncounters.Count);

        director.AdvanceTo(6000);
        Assert.False(director.TrySpawn(site, out _));
        Assert.Equal(config.MaxActiveEncounters, director.ActiveEncounters.Count);
    }

    [Fact]
    public void Director_MinimumGapBlocksSpawn()
    {
        HorrorConfig config = new HorrorConfig
        {
            GraceSeconds = 0,
            BaseSpawnChancePermille = 1000,
            MaxSpawnChancePermille = 10000,
            MinSpawnGapSeconds = 600,
            SiteCooldownSeconds = 0,
            RaceCooldownSeconds = 0,
            MaxActiveEncounters = 4,
        };
        HorrorDirector director = HorrorDirector.Create(22UL, config);
        HorrorSiteDescriptor site = HorrorTestKit.Site();

        director.AdvanceTo(3600);
        Assert.True(director.TrySpawn(site, out _));
        director.AdvanceTo(3700);
        Assert.False(director.TrySpawn(site, out _));
        director.AdvanceTo(4200);
        Assert.True(director.TrySpawn(site, out _));
        Assert.Equal(4800, director.NextSpawnAllowedSecond);
    }

    [Fact]
    public void Director_AdvanceEncountersReportsTransitions()
    {
        HorrorEncounter encounter = HorrorTestKit.Spawn(23UL, out HorrorDirector director);
        director.AdvanceTo(encounter.ExpiresAtSecond);
        IReadOnlyList<HorrorStageChange> changes = director.AdvanceEncounters();
        Assert.Single(changes);
        Assert.Equal(encounter.Id, changes[0].EncounterId);
        Assert.Equal(HorrorEncounterStage.Tracks, changes[0].From);
        Assert.Equal(HorrorEncounterStage.Captivity, changes[0].To);
        Assert.False(string.IsNullOrWhiteSpace(changes[0].Warning));
    }

    [Fact]
    public void Director_ResolveExpiredRemovesEncounters()
    {
        HorrorEncounter encounter = HorrorTestKit.Spawn(24UL, out HorrorDirector director);
        Assert.Single(director.ActiveEncounters);
        director.AdvanceTo(encounter.ExpiresAtSecond + 1);
        IReadOnlyList<HorrorEncounter> expired = director.ResolveExpired();
        Assert.Single(expired);
        Assert.Empty(director.ActiveEncounters);
        Assert.True(director.ResolvedCount >= 1);
    }

    [Fact]
    public void Director_SequenceIsDeterministic()
    {
        string first = RunSequence(25UL);
        string second = RunSequence(25UL);
        Assert.Equal(first, second);
        Assert.NotEqual(first, RunSequence(26UL));
    }

    private static string RunSequence(ulong worldSeed)
    {
        HorrorDirector director = HorrorDirector.Create(worldSeed, HorrorTestKit.ForcedConfig());
        HorrorSiteDescriptor site = HorrorTestKit.Site();
        director.AdvanceTo(3600);
        director.TrySpawn(site, out _);
        director.AdvanceTo(4200);
        director.TrySpawn(site, out _);
        director.AdvanceTo(7200);
        director.AdvanceEncounters();
        return director.WriteState();
    }

    private static HorrorRuntimePair CreatePair(ulong worldSeed)
    {
        HorrorSiteDescriptor site = HorrorTestKit.Site();
        HorrorConfig full = HorrorTestKit.ForcedConfig(intensity: HorrorIntensity.Full);
        HorrorConfig soft = HorrorTestKit.ForcedConfig(intensity: HorrorIntensity.Soft);
        Assert.True(HorrorSpawner.TryPlan(worldSeed, site, 3600, full, out HorrorEncounter? fullEncounter));
        Assert.True(HorrorSpawner.TryPlan(worldSeed, site, 3600, soft, out HorrorEncounter? softEncounter));
        Assert.NotNull(fullEncounter);
        Assert.NotNull(softEncounter);
        Assert.Equal(fullEncounter!.RaceId, softEncounter!.RaceId);
        return new HorrorRuntimePair(fullEncounter, softEncounter);
    }

    private readonly record struct HorrorRuntimePair(HorrorEncounter Full, HorrorEncounter Soft);
}