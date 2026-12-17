using System;
using System.Collections.Generic;
using DarkSpace.Core.Horror;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты порогов, спавна кирпичей, физики, лимитов, кулдаунов, подбора и реплик.</summary>
public sealed class FearBricksSpawnTests
{
    [Fact]
    public void Spawn_NoBricksBelowTerrified()
    {
        FearBrickDirector director = FearBricksTestKit.RestoreAtFear(60.0);
        FearBrickTickResult result = director.Update(new FearBrickInput
        {
            Tick = 1,
            PlayerId = FearBricksTestKit.PlayerId,
            EncounterStage = HorrorEncounterStage.Whisper,
            EncounterDistance01 = 0.5,
            Threat = HorrorThreat.Severe,
            Darkness01 = 0.5,
            AllyCount = 1,
        });

        Assert.Equal(FearLevel.Scared, result.Level);
        Assert.Empty(result.SpawnedBricks);
        Assert.Null(result.Narrative);
        Assert.Equal(0UL, result.EpisodeId);
        Assert.Equal(0L, director.State.TotalBricksSpawned);
        Assert.Equal(0L, director.State.TotalEpisodes);
    }

    [Fact]
    public void Spawn_TerrifiedCrossingSpawnsBurst()
    {
        FearBrickDirector director = FearBricksTestKit.RestoreAtFear(69.9);
        FearBrickTickResult result = director.Update(new FearBrickInput
        {
            Tick = 1,
            PlayerId = FearBricksTestKit.PlayerId,
            EncounterStage = HorrorEncounterStage.Whisper,
            EncounterDistance01 = 0.0,
            Threat = HorrorThreat.Severe,
            Darkness01 = 1.0,
            Storm = true,
            AllyCount = 1,
        });

        Assert.Equal(FearLevel.Terrified, result.Level);
        Assert.True(result.LevelChanged);
        Assert.Equal(FearLevel.Scared, result.PreviousLevel);
        Assert.InRange(result.SpawnedBricks.Count, 1, 3);
        Assert.All(result.SpawnedBricks, spec => Assert.Equal(BrickSpawnCause.TerrifiedThreshold, spec.Cause));
        Assert.All(result.SpawnedBricks, spec => Assert.Equal(1UL, spec.EpisodeId));
        Assert.Equal(1UL, result.EpisodeId);
        Assert.Equal(1, result.EpisodeBurstCount);
        Assert.Equal(result.SpawnedBricks.Count, result.ActiveBrickCount);
        Assert.Equal(result.SpawnedBricks.Count, director.State.TotalBricksSpawned);
        Assert.Equal(1L, director.State.TotalEpisodes);
        Assert.NotNull(result.Narrative);
        Assert.Equal(FearBrickLines.AchievementFirstId, result.Narrative!.AchievementId);
        Assert.True(result.Narrative.Censored == false);
    }

    [Fact]
    public void Spawn_PanicCrossingSpawnsPanicBurst()
    {
        FearBrickDirector director = FearBricksTestKit.RestoreAtFear(89.9);
        FearBrickTickResult result = director.Update(FearBricksTestKit.PanicInput(1));

        Assert.Equal(FearLevel.Panic, result.Level);
        Assert.InRange(result.SpawnedBricks.Count, 2, 6);
        Assert.All(result.SpawnedBricks, spec => Assert.Equal(BrickSpawnCause.PanicBurst, spec.Cause));
        Assert.All(result.SpawnedBricks, spec => Assert.Equal(1UL, spec.EpisodeId));
        Assert.Equal(1L, director.State.TotalPanicBursts);
        Assert.NotNull(result.Narrative);
        Assert.Equal(FearBrickLines.AchievementFirstId, result.Narrative!.AchievementId);
    }

    [Fact]
    public void Spawn_ThreatScalesBrickCountAndHorizontalSpeed()
    {
        FearBrickDirector minorDirector = FearBricksTestKit.RestoreAtFear(89.9);
        FearBrickDirector apocalypseDirector = FearBricksTestKit.RestoreAtFear(89.9);
        var minor = new FearBrickInput
        {
            Tick = 1,
            PlayerId = FearBricksTestKit.PlayerId,
            Threat = HorrorThreat.Minor,
            Darkness01 = 1.0,
            Storm = true,
            MonsterSeen = true,
            InChase = true,
            LowSanity = true,
        };
        var apocalypse = new FearBrickInput
        {
            Tick = 1,
            PlayerId = FearBricksTestKit.PlayerId,
            Threat = HorrorThreat.Apocalyptic,
            Darkness01 = 1.0,
            Storm = true,
            MonsterSeen = true,
            InChase = true,
            LowSanity = true,
        };

        FearBrickTickResult minorResult = minorDirector.Update(minor);
        FearBrickTickResult apocalypseResult = apocalypseDirector.Update(apocalypse);

        Assert.Equal(FearLevel.Panic, minorResult.Level);
        Assert.Equal(FearLevel.Panic, apocalypseResult.Level);
        Assert.True(apocalypseResult.SpawnedBricks.Count > minorResult.SpawnedBricks.Count);
        double minorSpeed = Math.Sqrt(
            (minorResult.SpawnedBricks[0].VelocityX * minorResult.SpawnedBricks[0].VelocityX)
            + (minorResult.SpawnedBricks[0].VelocityZ * minorResult.SpawnedBricks[0].VelocityZ));
        double apocalypseSpeed = Math.Sqrt(
            (apocalypseResult.SpawnedBricks[0].VelocityX * apocalypseResult.SpawnedBricks[0].VelocityX)
            + (apocalypseResult.SpawnedBricks[0].VelocityZ * apocalypseResult.SpawnedBricks[0].VelocityZ));
        Assert.True(apocalypseSpeed > minorSpeed);
    }

    [Fact]
    public void Spawn_SoftModeSpawnsFewerAndCensorsNarrative()
    {
        FearBrickDirector full = FearBricksTestKit.RestoreAtFear(89.9, new FearBrickSettings());
        FearBrickDirector soft = FearBricksTestKit.RestoreAtFear(
            89.9,
            new FearBrickSettings { Intensity = HorrorIntensity.Soft });

        FearBrickTickResult fullResult = full.Update(FearBricksTestKit.PanicInput(1));
        FearBrickTickResult softResult = soft.Update(FearBricksTestKit.PanicInput(1));

        Assert.Equal(4, fullResult.SpawnedBricks.Count);
        Assert.Equal(2, softResult.SpawnedBricks.Count);
        Assert.True(softResult.SpawnedBricks.Count < fullResult.SpawnedBricks.Count);
        Assert.NotNull(fullResult.Narrative);
        Assert.NotNull(softResult.Narrative);
        Assert.False(fullResult.Narrative!.Censored);
        Assert.True(softResult.Narrative!.Censored);
        Assert.All(softResult.SpawnedBricks, spec => Assert.Equal(BrickSpawnCause.PanicBurst, spec.Cause));
    }

    [Fact]
    public void Spawn_ActiveBrickLimitStopsBursts()
    {
        var settings = new FearBrickSettings { MaxActiveBricks = 2 };
        FearBrickDirector director = FearBricksTestKit.RestoreAtFear(89.9, settings);
        FearBrickTickResult first = director.Update(FearBricksTestKit.PanicInput(1));
        Assert.Equal(2, first.SpawnedBricks.Count);
        Assert.Equal(2, first.ActiveBrickCount);

        FearBrickTickResult second = director.Update(FearBricksTestKit.PanicInput(2));
        Assert.Empty(second.SpawnedBricks);
        Assert.Equal(2, second.ActiveBrickCount);
        Assert.Equal(2L, director.State.TotalBricksSpawned);

        FearBrickTickResult third = director.Update(FearBricksTestKit.PanicInput(3));
        Assert.Empty(third.SpawnedBricks);
        Assert.Equal(2, third.ActiveBrickCount);
    }

    [Fact]
    public void Spawn_PanicSeriesRespectsCooldownAndLimit()
    {
        var settings = new FearBrickSettings
        {
            PanicBurstCooldownSeconds = 5,
            MaxBurstsPerEpisode = 3,
            MaxActiveBricks = 64,
        };
        FearBrickDirector director = FearBricksTestKit.RestoreAtFear(99.9, settings);
        var burstTicks = new List<long>();
        var causes = new List<BrickSpawnCause>();
        FearBrickNarrative? seriesNarrative = null;

        for (int tick = 1; tick <= 40; tick++)
        {
            FearBrickTickResult result = director.Update(FearBricksTestKit.PanicInput(tick));
            if (result.SpawnedBricks.Count == 0)
            {
                Assert.Null(result.Narrative);
                continue;
            }

            burstTicks.Add(tick);
            causes.Add(result.SpawnedBricks[0].Cause);
            if (result.SpawnedBricks[0].Cause == BrickSpawnCause.PanicSeries)
            {
                seriesNarrative ??= result.Narrative;
            }

            Assert.NotNull(result.Narrative);
            Assert.All(result.SpawnedBricks, spec => Assert.Equal(result.SpawnedBricks[0].Cause, spec.Cause));
        }

        Assert.Equal(new long[] { 1, 6, 11 }, burstTicks.ToArray());
        Assert.Equal(BrickSpawnCause.PanicBurst, causes[0]);
        Assert.Equal(BrickSpawnCause.PanicSeries, causes[1]);
        Assert.Equal(BrickSpawnCause.PanicSeries, causes[2]);
        Assert.Equal(3L, director.State.TotalPanicBursts);
        Assert.InRange(director.State.TotalBricksSpawned, 6L, 12L);
        Assert.Equal(3, director.State.EpisodeBurstCount);
        Assert.NotNull(seriesNarrative);
        Assert.Equal(FearBrickLines.AchievementPanicMasonryId, seriesNarrative!.AchievementId);
    }

    [Fact]
    public void Spawn_EpisodeCooldownBlocksNewEpisode()
    {
        var settings = new FearBrickSettings
        {
            EpisodeCooldownSeconds = 20,
            PanicBurstCooldownSeconds = 5,
        };
        FearBrickDirector director = FearBricksTestKit.RestoreAtFear(89.9, settings);
        FearBrickTickResult first = director.Update(FearBricksTestKit.PanicInput(1));
        Assert.NotEmpty(first.SpawnedBricks);
        Assert.Equal(1UL, first.EpisodeId);

        for (int tick = 2; tick <= 5; tick++)
        {
            FearBrickTickResult calm = director.Update(FearBricksTestKit.ReliefInput(tick));
            Assert.Empty(calm.SpawnedBricks);
        }

        Assert.Equal(0UL, director.State.ActiveEpisodeId);

        for (int tick = 6; tick <= 20; tick++)
        {
            FearBrickTickResult blocked = director.Update(FearBricksTestKit.PanicInput(tick));
            Assert.Empty(blocked.SpawnedBricks);
            Assert.Null(blocked.Narrative);
            Assert.Equal(0UL, blocked.EpisodeId);
        }

        FearBrickTickResult unlocked = director.Update(FearBricksTestKit.PanicInput(21));
        Assert.NotEmpty(unlocked.SpawnedBricks);
        Assert.Equal(2UL, unlocked.EpisodeId);
        Assert.Equal(BrickSpawnCause.PanicBurst, unlocked.SpawnedBricks[0].Cause);
        Assert.Equal(2L, director.State.TotalEpisodes);
    }

    [Fact]
    public void Spawn_DespawnRemovesExpiredBricks()
    {
        FearBrickDirector director = FearBricksTestKit.RestoreAtFear(89.9);
        FearBrickTickResult burst = director.Update(FearBricksTestKit.PanicInput(1));
        Assert.NotEmpty(burst.SpawnedBricks);

        long maxDespawn = 0;
        var expectedIds = new HashSet<ulong>();
        foreach (BrickSpawnSpec spec in burst.SpawnedBricks)
        {
            expectedIds.Add(spec.BrickId);
            maxDespawn = Math.Max(maxDespawn, spec.DespawnTick);
        }

        var removed = new HashSet<ulong>();
        for (long tick = 2; tick <= maxDespawn + 2; tick++)
        {
            FearBrickTickResult result = director.Update(FearBricksTestKit.ReliefInput(tick));
            foreach (ulong id in result.DespawnedBrickIds)
            {
                removed.Add(id);
            }
        }

        Assert.Equal(expectedIds.Count, removed.Count);
        foreach (ulong id in expectedIds)
        {
            Assert.Contains(id, removed);
        }

        Assert.Empty(director.ActiveBricks);
    }

    [Fact]
    public void Spawn_BrickExpiresAtExactDespawnTick()
    {
        List<BrickSpawnSpec> specs = BrickSpawnGenerator.Generate(new BrickSpawnRequest
        {
            WorldSeed = FearBricksTestKit.WorldSeed,
            PlayerId = FearBricksTestKit.PlayerId,
            Tick = 10,
            EpisodeId = 1,
            Cause = BrickSpawnCause.PanicBurst,
            Level = FearLevel.Panic,
            Fear01 = 1.0,
            Threat01 = 0.5,
            RequestedCount = 1,
        });
        BrickSpawnSpec spec = specs[0];
        Assert.True(spec.DespawnTick >= 20);

        FearBrickDirector director = FearBrickDirector.Create(FearBricksTestKit.WorldSeed);
        director.Restore(new FearBrickState
        {
            WorldSeed = FearBricksTestKit.WorldSeed,
            CurrentTick = spec.DespawnTick - 2,
            HasProcessedTick = true,
            FearValue = 0.0,
            Level = FearLevel.Calm,
            LastTerrifiedTriggerTick = -1,
            LastPanicBurstTick = -1,
            ActiveBricks = new List<BrickSpawnSpec> { spec },
        });
        Assert.Single(director.ActiveBricks);

        FearBrickTickResult before = director.Update(FearBricksTestKit.ReliefInput(spec.DespawnTick - 1));
        Assert.Empty(before.DespawnedBrickIds);
        Assert.Single(director.ActiveBricks);

        FearBrickTickResult at = director.Update(FearBricksTestKit.ReliefInput(spec.DespawnTick));
        Assert.Contains(spec.BrickId, at.DespawnedBrickIds);
        Assert.Empty(director.ActiveBricks);
        Assert.Equal(0, at.ActiveBrickCount);
    }

    [Fact]
    public void Spawn_IdleFearClosesEpisodeAndClearsBurstData()
    {
        FearBrickDirector director = FearBricksTestKit.RestoreAtFear(89.9);
        FearBrickTickResult burst = director.Update(FearBricksTestKit.PanicInput(1));
        Assert.Equal(1UL, burst.EpisodeId);

        FearBrickTickResult tick2 = director.Update(FearBricksTestKit.ReliefInput(2));
        Assert.Equal(1UL, tick2.EpisodeId);
        Assert.Equal(FearLevel.Panic, tick2.Level);

        director.Update(FearBricksTestKit.ReliefInput(3));
        director.Update(FearBricksTestKit.ReliefInput(4));
        FearBrickTickResult closed = director.Update(FearBricksTestKit.ReliefInput(5));

        Assert.True(closed.Level < FearLevel.Terrified);
        Assert.Equal(0UL, closed.EpisodeId);
        Assert.Equal(0, closed.EpisodeBurstCount);
        Assert.False(closed.PanicSeriesActive);
        Assert.Equal(1L, director.State.TotalEpisodes);
        Assert.Equal(0UL, director.State.ActiveEpisodeId);
    }

    [Fact]
    public void Spawn_DeterministicFromWorldSeedPlayerTickAndSalt()
    {
        FearBrickDirector first = RunPanicSequence(playerId: 42UL, seedSalt: 3UL, worldSeed: FearBricksTestKit.WorldSeed);
        FearBrickDirector second = RunPanicSequence(playerId: 42UL, seedSalt: 3UL, worldSeed: FearBricksTestKit.WorldSeed);
        Assert.Equal(first.WriteState(), second.WriteState());

        FearBrickDirector otherPlayer = RunPanicSequence(playerId: 43UL, seedSalt: 3UL, worldSeed: FearBricksTestKit.WorldSeed);
        FearBrickDirector otherSalt = RunPanicSequence(playerId: 42UL, seedSalt: 4UL, worldSeed: FearBricksTestKit.WorldSeed);
        FearBrickDirector otherWorld = RunPanicSequence(playerId: 42UL, seedSalt: 3UL, worldSeed: 999UL);

        Assert.NotEqual(first.ActiveBricks[0].BrickId, otherPlayer.ActiveBricks[0].BrickId);
        Assert.NotEqual(first.ActiveBricks[0].BrickId, otherSalt.ActiveBricks[0].BrickId);
        Assert.NotEqual(first.ActiveBricks[0].BrickId, otherWorld.ActiveBricks[0].BrickId);
        Assert.NotEqual(first.ActiveBricks[0].Seed, otherPlayer.ActiveBricks[0].Seed);
        Assert.NotEqual(first.ActiveBricks[0].Seed, otherSalt.ActiveBricks[0].Seed);
    }

    [Fact]
    public void Spawn_SeedsAreIsolatedFromHorrorAndStable()
    {
        Assert.Equal("fear-bricks", FearBrickSeeds.Tag);
        Assert.NotEqual(HorrorSeeds.Root(123UL), FearBrickSeeds.Root(123UL));

        ulong fearSeed = FearBrickSeeds.For(123UL, 7UL, 100L, 9UL);
        ulong horrorSeed = HorrorSeeds.For(HorrorSeeds.Root(123UL), HorrorDomain.Flavor, 7UL, 1UL, 100L);
        Assert.NotEqual(horrorSeed, fearSeed);
        Assert.NotEqual(HorrorSeeds.Root(123UL), fearSeed);

        Assert.Equal(FearBrickSeeds.For(123UL, 7UL, -5L, 9UL), FearBrickSeeds.For(123UL, 7UL, 0L, 9UL));
        Assert.NotEqual(fearSeed, FearBrickSeeds.For(123UL, 8UL, 100L, 9UL));
        Assert.NotEqual(fearSeed, FearBrickSeeds.For(123UL, 7UL, 101L, 9UL));
        Assert.NotEqual(fearSeed, FearBrickSeeds.For(123UL, 7UL, 100L, 10UL));

        var seeds = new HashSet<ulong>();
        for (ulong player = 1; player <= 10; player++)
        {
            for (long tick = 0; tick < 10; tick++)
            {
                seeds.Add(FearBrickSeeds.For(77UL, player, tick, 5UL));
            }
        }

        Assert.Equal(100, seeds.Count);
        ulong baseSeed = FearBrickSeeds.For(77UL, 1UL, 1L, 5UL);
        Assert.NotEqual(FearBrickSeeds.ForPurpose(baseSeed, 1UL), FearBrickSeeds.ForPurpose(baseSeed, 2UL));
        Assert.NotEqual(FearBrickSeeds.ForBrick(baseSeed, 0), FearBrickSeeds.ForBrick(baseSeed, 1));
        Assert.Equal(FearBrickSeeds.ForBrick(baseSeed, 0), FearBrickSeeds.ForBrick(baseSeed, -3));
        Assert.InRange(FearBrickSeeds.Permille(baseSeed), 0, 999);
        Assert.InRange(FearBrickSeeds.Unit01(baseSeed), 0.0, 1.0);
    }

    [Fact]
    public void Spawn_SpecsHaveReasonablePhysics()
    {
        List<BrickSpawnSpec> specs = BrickSpawnGenerator.Generate(new BrickSpawnRequest
        {
            WorldSeed = 12345UL,
            PlayerId = 7UL,
            Tick = 100,
            SeedSalt = 3UL,
            EpisodeId = 5UL,
            Cause = BrickSpawnCause.PanicBurst,
            Level = FearLevel.Panic,
            Fear01 = 1.0,
            Threat01 = 1.0,
            RequestedCount = 12,
        });

        Assert.Equal(12, specs.Count);
        var ids = new HashSet<ulong>();
        foreach (BrickSpawnSpec spec in specs)
        {
            Assert.True(ids.Add(spec.BrickId));
            Assert.NotEqual(0UL, spec.BrickId);
            Assert.NotEqual(0UL, spec.Seed);
            Assert.Equal(5UL, spec.EpisodeId);
            Assert.Equal(7UL, spec.PlayerId);
            Assert.Equal(100L, spec.SpawnTick);
            Assert.Equal(BrickSpawnCause.PanicBurst, spec.Cause);
            Assert.InRange(spec.LengthM, 0.15, 0.4);
            Assert.InRange(spec.WidthM, 0.08, 0.2);
            Assert.InRange(spec.HeightM, 0.04, 0.12);
            Assert.InRange(spec.VolumeM3, 0.0013, 0.0024);
            Assert.InRange(spec.DensityKgM3, 900.0, 2600.0);
            Assert.InRange(spec.MassKg, 1.0, 6.0);
            Assert.Equal(spec.VolumeM3 * spec.DensityKgM3, spec.MassKg, 9);
            Assert.InRange(spec.LocalY, 0.02, 0.18);
            double radius = Math.Sqrt((spec.LocalX * spec.LocalX) + (spec.LocalZ * spec.LocalZ));
            Assert.InRange(radius, 0.0, 0.36);
            Assert.InRange(spec.VelocityY, 0.8, 4.0);
            double horizontal = Math.Sqrt((spec.VelocityX * spec.VelocityX) + (spec.VelocityZ * spec.VelocityZ));
            Assert.InRange(horizontal, 0.15, 2.2);
            double angular = Math.Sqrt(
                (spec.AngularVelocityX * spec.AngularVelocityX)
                + (spec.AngularVelocityY * spec.AngularVelocityY)
                + (spec.AngularVelocityZ * spec.AngularVelocityZ));
            Assert.InRange(angular, 1.0, 12.0);
            double quatNorm = Math.Sqrt(
                (spec.OrientationX * spec.OrientationX)
                + (spec.OrientationY * spec.OrientationY)
                + (spec.OrientationZ * spec.OrientationZ)
                + (spec.OrientationW * spec.OrientationW));
            Assert.Equal(1.0, quatNorm, 9);
            Assert.InRange(spec.Friction, 0.55, 0.9);
            Assert.InRange(spec.Restitution, 0.08, 0.35);
            Assert.InRange(spec.LifetimeSeconds, 10.0, 45.0);
            Assert.Equal(spec.SpawnTick + (long)Math.Ceiling(spec.LifetimeSeconds), spec.DespawnTick);
        }
    }

    [Fact]
    public void Spawn_BrickCatalogHasValidDefinitions()
    {
        Assert.Equal(4, BrickCatalog.All.Count);
        var ids = new HashSet<string>();
        var kinds = new HashSet<BrickKind>();
        foreach (BrickKindDefinition def in BrickCatalog.All)
        {
            Assert.True(ids.Add(def.Id));
            Assert.True(kinds.Add(def.Kind));
            Assert.False(string.IsNullOrWhiteSpace(def.DisplayName));
            Assert.False(string.IsNullOrWhiteSpace(def.Description));
            Assert.False(string.IsNullOrWhiteSpace(def.MaterialTag));
            Assert.True(def.NominalMassKg is >= 1.5 and <= 5.5);
            Assert.True(def.MaterialUnits >= 1);
        }

        BrickKindDefinition standard = BrickCatalog.Get(BrickKind.Standard);
        Assert.Equal(0.25, standard.LengthM);
        Assert.Equal(0.12, standard.WidthM);
        Assert.Equal(0.065, standard.HeightM);
        Assert.Equal(0.00195, standard.VolumeM3, 12);
        Assert.Equal("standard", standard.Id);
        Assert.Same(BrickCatalog.Get((BrickKind)99), standard);
        Assert.Null(BrickCatalog.Find("nope"));
        Assert.Null(BrickCatalog.Find(null));
        Assert.NotNull(BrickCatalog.Find("clay"));
        Assert.Equal(BrickKind.Standard, BrickCatalog.Pick(0));
        Assert.Equal(BrickKind.Standard, BrickCatalog.Pick(699));
        Assert.Equal(BrickKind.Hollow, BrickCatalog.Pick(700));
        Assert.Equal(BrickKind.Hollow, BrickCatalog.Pick(819));
        Assert.Equal(BrickKind.Clay, BrickCatalog.Pick(820));
        Assert.Equal(BrickKind.Clay, BrickCatalog.Pick(939));
        Assert.Equal(BrickKind.Reinforced, BrickCatalog.Pick(940));
        Assert.Equal(BrickKind.Reinforced, BrickCatalog.Pick(999));
    }

    [Fact]
    public void Spawn_GeneratorClampsCountAndRejectsNull()
    {
        Assert.Throws<ArgumentNullException>(() => BrickSpawnGenerator.Generate(null!));

        List<BrickSpawnSpec> zero = BrickSpawnGenerator.Generate(new BrickSpawnRequest
        {
            WorldSeed = 1UL,
            Tick = -10,
            RequestedCount = 0,
            Fear01 = double.NaN,
            Threat01 = double.PositiveInfinity,
            Level = (FearLevel)99,
            Cause = (BrickSpawnCause)88,
        });
        Assert.Single(zero);
        Assert.Equal(0L, zero[0].SpawnTick);
        Assert.Equal(BrickSpawnCause.TerrifiedThreshold, zero[0].Cause);
        Assert.True(double.IsFinite(zero[0].VelocityY));
        Assert.True(double.IsFinite(zero[0].LocalX));

        List<BrickSpawnSpec> many = BrickSpawnGenerator.Generate(new BrickSpawnRequest
        {
            WorldSeed = 1UL,
            Tick = 5,
            RequestedCount = 999,
        });
        Assert.Equal(BrickSpawnGenerator.MaxRequestedCount, many.Count);
    }

    [Fact]
    public void Pickup_RemovesBrickAndCreatesPickupData()
    {
        FearBrickDirector director = FearBricksTestKit.RestoreAtFear(89.9);
        FearBrickTickResult burst = director.Update(FearBricksTestKit.PanicInput(1));
        BrickSpawnSpec target = burst.SpawnedBricks[0];
        int before = director.ActiveBricks.Count;

        BrickPickup? pickup = director.TryPickup(target.BrickId, 99UL, 5);

        Assert.NotNull(pickup);
        Assert.Equal(target.BrickId, pickup!.BrickId);
        Assert.Equal(99UL, pickup.PlayerId);
        Assert.Equal(5L, pickup.PickedUpAtTick);
        Assert.Equal(target.Kind, pickup.Kind);
        Assert.Equal(target.MassKg, pickup.MassKg);
        BrickKindDefinition def = BrickCatalog.Get(target.Kind);
        Assert.Equal(def.MaterialTag, pickup.MaterialTag);
        Assert.Equal(def.MaterialUnits, pickup.MaterialUnits);
        Assert.True(pickup.CanThrow);
        Assert.InRange(pickup.ThrowSpeedMps, 3.5, 8.5);
        Assert.False(string.IsNullOrWhiteSpace(pickup.Description));
        Assert.Equal(before - 1, director.ActiveBricks.Count);
        Assert.Null(director.TryPickup(target.BrickId, 99UL, 5));
        Assert.Null(director.TryPickup(0UL, 99UL, 5));
        Assert.Throws<ArgumentNullException>(() => BrickPickupRules.CreatePickup(null!, 1UL, 1L));
    }

    [Fact]
    public void Pickup_UseAsThrowMaterialDecorationOrInvalid()
    {
        var spec = new BrickSpawnSpec
        {
            BrickId = 77UL,
            EpisodeId = 3UL,
            PlayerId = 1UL,
            SpawnTick = 10,
            DespawnTick = 50,
            Kind = BrickKind.Reinforced,
            Cause = BrickSpawnCause.PanicBurst,
            Seed = 1234UL,
            LengthM = 0.25,
            WidthM = 0.125,
            HeightM = 0.07,
            DensityKgM3 = 2200,
            MassKg = 4.8125,
            LocalY = 0.1,
            VelocityY = 2.0,
            OrientationW = 1.0,
            Friction = 0.82,
            Restitution = 0.12,
            LifetimeSeconds = 40,
        };
        BrickPickup pickup = BrickPickupRules.CreatePickup(spec, 1UL, 12);

        BrickUseResult thrown = BrickPickupRules.Use(pickup, BrickUseKind.Throw);
        Assert.True(thrown.Success);
        Assert.Equal(BrickUseKind.Throw, thrown.Use);
        Assert.Equal(pickup.ThrowSpeedMps, thrown.ThrowSpeedMps);
        Assert.Equal(pickup.ThrowSpeedMps * 0.35, thrown.ThrowUpSpeedMps, 9);
        Assert.False(string.IsNullOrWhiteSpace(thrown.Text));

        BrickUseResult material = BrickPickupRules.Use(pickup, BrickUseKind.Material);
        Assert.True(material.Success);
        Assert.Equal(pickup.MaterialUnits, material.MaterialUnits);
        Assert.Equal(pickup.MaterialTag, material.MaterialTag);
        Assert.Equal("brick_reinforced", material.MaterialTag);

        BrickUseResult decoration = BrickPickupRules.Use(pickup, BrickUseKind.Decoration);
        Assert.True(decoration.Success);
        Assert.Equal(BrickUseKind.Decoration, decoration.Use);

        BrickUseResult invalid = BrickPickupRules.Use(pickup, (BrickUseKind)99);
        Assert.False(invalid.Success);
        Assert.False(string.IsNullOrWhiteSpace(invalid.Text));
        Assert.Throws<ArgumentNullException>(() => BrickPickupRules.Use(null!, BrickUseKind.Throw));
    }

    [Fact]
    public void Lines_CatalogCoversEveryKind()
    {
        foreach (FearBrickLineKind kind in Enum.GetValues<FearBrickLineKind>())
        {
            List<FearBrickLineTemplate> templates = FearBrickLines.ForKind(kind);
            Assert.NotEmpty(templates);
            bool hasSoftSafe = false;
            foreach (FearBrickLineTemplate template in templates)
            {
                Assert.Equal(kind, template.Kind);
                Assert.False(string.IsNullOrWhiteSpace(template.Slug));
                Assert.False(string.IsNullOrWhiteSpace(template.Text));
                hasSoftSafe |= template.SoftSafe;
            }

            Assert.True(hasSoftSafe, $"Для {kind} нет мягкого шаблона.");
        }

        Assert.NotEmpty(FearBrickLines.All);
        Assert.Contains("Футурам", FearBrickLines.FuturamaLoreHook, StringComparison.Ordinal);
    }

    [Fact]
    public void Lines_PickIsDeterministicAndSoftSafe()
    {
        foreach (FearBrickLineKind kind in Enum.GetValues<FearBrickLineKind>())
        {
            var softTexts = new HashSet<string>();
            foreach (FearBrickLineTemplate template in FearBrickLines.ForKind(kind))
            {
                if (template.SoftSafe)
                {
                    softTexts.Add(template.Text);
                }
            }

            string first = FearBrickLines.PickTemplate(kind, FearLevel.Panic, soft: false, seed: 12345UL);
            string second = FearBrickLines.PickTemplate(kind, FearLevel.Panic, soft: false, seed: 12345UL);
            Assert.Equal(first, second);
            Assert.NotEmpty(first);

            for (ulong seed = 0; seed < 60; seed++)
            {
                string softPick = FearBrickLines.PickTemplate(kind, FearLevel.Panic, soft: true, seed);
                Assert.Contains(softPick, softTexts);
            }
        }

        var distinct = new HashSet<string>();
        for (ulong seed = 0; seed < 100; seed++)
        {
            distinct.Add(FearBrickLines.PickTemplate(FearBrickLineKind.Subtitle, FearLevel.Panic, false, seed));
        }

        Assert.True(distinct.Count >= 2);
    }

    [Fact]
    public void Lines_ComposeReplacesCountAndSelectsAchievements()
    {
        FearBrickNarrative first = FearBrickLines.Compose(
            FearLevel.Panic,
            BrickSpawnCause.PanicBurst,
            soft: false,
            seed: 777UL,
            brickCount: 7,
            firstEpisode: true,
            panicSeries: false);
        Assert.False(first.Censored);
        Assert.Equal(FearBrickLines.AchievementFirstId, first.AchievementId);
        Assert.False(string.IsNullOrWhiteSpace(first.AchievementText));
        Assert.False(string.IsNullOrWhiteSpace(first.Subtitle));
        Assert.False(string.IsNullOrWhiteSpace(first.TtsText));
        Assert.False(string.IsNullOrWhiteSpace(first.Toast));
        Assert.False(string.IsNullOrWhiteSpace(first.DiaryEntry));
        Assert.False(string.IsNullOrWhiteSpace(first.MediaHeadline));
        Assert.False(string.IsNullOrWhiteSpace(first.PetReaction));
        Assert.False(string.IsNullOrWhiteSpace(first.CoopReaction));
        Assert.False(string.IsNullOrWhiteSpace(first.SoundCue));
        Assert.False(string.IsNullOrWhiteSpace(first.VisualCue));
        Assert.Contains("Футурам", first.LoreHook, StringComparison.Ordinal);

        string allText = first.Subtitle + first.TtsText + first.Toast + first.DiaryEntry + first.MediaHeadline;
        Assert.DoesNotContain("{count}", allText, StringComparison.Ordinal);
        Assert.Contains("7", first.Toast, StringComparison.Ordinal);

        FearBrickNarrative series = FearBrickLines.Compose(
            FearLevel.Panic,
            BrickSpawnCause.PanicSeries,
            soft: false,
            seed: 777UL,
            brickCount: 3,
            firstEpisode: false,
            panicSeries: true);
        Assert.Equal(FearBrickLines.AchievementPanicMasonryId, series.AchievementId);
        Assert.False(string.IsNullOrWhiteSpace(series.AchievementText));

        FearBrickNarrative plain = FearBrickLines.Compose(
            FearLevel.Terrified,
            BrickSpawnCause.TerrifiedThreshold,
            soft: true,
            seed: 777UL,
            brickCount: 1,
            firstEpisode: false,
            panicSeries: false);
        Assert.True(plain.Censored);
        Assert.Equal(string.Empty, plain.AchievementId);
        Assert.Equal(string.Empty, plain.AchievementText);
    }

    [Fact]
    public void Spawn_WorldSeedChangesBricksButNotFear()
    {
        FearBrickDirector first = FearBricksTestKit.RestoreAtFear(89.9, worldSeed: 111UL);
        FearBrickDirector second = FearBricksTestKit.RestoreAtFear(89.9, worldSeed: 222UL);
        FearBrickTickResult firstResult = first.Update(FearBricksTestKit.PanicInput(1));
        FearBrickTickResult secondResult = second.Update(FearBricksTestKit.PanicInput(1));

        Assert.Equal(firstResult.FearValue, secondResult.FearValue);
        Assert.Equal(firstResult.Level, secondResult.Level);
        Assert.Equal(firstResult.SpawnedBricks.Count, secondResult.SpawnedBricks.Count);
        Assert.NotEqual(firstResult.SpawnedBricks[0].BrickId, secondResult.SpawnedBricks[0].BrickId);
        Assert.NotEqual(firstResult.SpawnedBricks[0].Seed, secondResult.SpawnedBricks[0].Seed);
        Assert.Equal(firstResult.SpawnedBricks[0].DespawnTick, secondResult.SpawnedBricks[0].DespawnTick);
    }

    [Fact]
    public void Spawn_NullThreatDefaultsToSerious()
    {
        FearBrickDirector nullThreat = FearBricksTestKit.RestoreAtFear(89.9);
        FearBrickDirector serious = FearBricksTestKit.RestoreAtFear(89.9);
        FearBrickTickResult a = nullThreat.Update(new FearBrickInput
        {
            Tick = 1,
            PlayerId = FearBricksTestKit.PlayerId,
            Threat = null,
            Darkness01 = 1.0,
            Storm = true,
            MonsterSeen = true,
            InChase = true,
            LowSanity = true,
        });
        FearBrickTickResult b = serious.Update(new FearBrickInput
        {
            Tick = 1,
            PlayerId = FearBricksTestKit.PlayerId,
            Threat = HorrorThreat.Serious,
            Darkness01 = 1.0,
            Storm = true,
            MonsterSeen = true,
            InChase = true,
            LowSanity = true,
        });

        Assert.Equal(a.FearValue, b.FearValue);
        Assert.Equal(a.Level, b.Level);
        Assert.Equal(a.SpawnedBricks.Count, b.SpawnedBricks.Count);
        Assert.Equal(nullThreat.WriteState(), serious.WriteState());
    }

    [Fact]
    public void Spawn_MaxBricksPerBurstSettingCapsPanicBurst()
    {
        var settings = new FearBrickSettings { MaxBricksPerBurst = 1 };
        FearBrickDirector director = FearBricksTestKit.RestoreAtFear(89.9, settings);
        FearBrickTickResult result = director.Update(FearBricksTestKit.PanicInput(1));
        Assert.Single(result.SpawnedBricks);
        Assert.Equal(BrickSpawnCause.PanicBurst, result.SpawnedBricks[0].Cause);
    }

    [Fact]
    public void Spawn_DifferentEpisodesProduceDifferentBrickIds()
    {
        var settings = new FearBrickSettings
        {
            EpisodeCooldownSeconds = 1,
            PanicBurstCooldownSeconds = 1,
            MaxActiveBricks = 64,
        };
        FearBrickDirector director = FearBricksTestKit.RestoreAtFear(89.9, settings);
        FearBrickTickResult first = director.Update(FearBricksTestKit.PanicInput(1));
        director.Update(FearBricksTestKit.ReliefInput(2));
        director.Update(FearBricksTestKit.ReliefInput(3));
        director.Update(FearBricksTestKit.ReliefInput(4));
        director.Update(FearBricksTestKit.ReliefInput(5));
        Assert.Equal(0UL, director.State.ActiveEpisodeId);
        FearBrickTickResult later = director.Update(FearBricksTestKit.PanicInput(10));
        if (later.SpawnedBricks.Count == 0)
        {
            later = director.Update(FearBricksTestKit.PanicInput(11));
        }

        Assert.NotEmpty(later.SpawnedBricks);
        var firstIds = new HashSet<ulong>();
        foreach (BrickSpawnSpec spec in first.SpawnedBricks)
        {
            firstIds.Add(spec.BrickId);
        }

        foreach (BrickSpawnSpec spec in later.SpawnedBricks)
        {
            Assert.DoesNotContain(spec.BrickId, firstIds);
        }
    }

    private static FearBrickDirector RunPanicSequence(ulong playerId, ulong seedSalt, ulong worldSeed)
    {
        FearBrickDirector director = FearBricksTestKit.RestoreAtFear(89.9, worldSeed: worldSeed);
        for (int tick = 1; tick <= 4; tick++)
        {
            director.Update(FearBricksTestKit.PanicInput(tick, playerId, seedSalt));
        }

        return director;
    }

}
