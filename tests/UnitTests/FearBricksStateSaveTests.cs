using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using DarkSpace.Core.Horror;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты JSON schema 1 «Страха и кирпичей»: round-trip, битые данные, клампы, нормализация.</summary>
public sealed class FearBricksStateSaveTests
{
    [Fact]
    public void Save_RoundTripPreservesDirectorAndJson()
    {
        FearBrickDirector director = FearBricksTestKit.RestoreAtFear(89.9);
        director.Update(FearBricksTestKit.PanicInput(1));
        director.Update(FearBricksTestKit.PanicInput(13));
        director.TryPickup(director.ActiveBricks[0].BrickId, 99UL, 14);

        string json = director.WriteState();
        FearBrickDirector restored = FearBrickDirector.ReadState(json);

        Assert.Equal(json, restored.WriteState());
        Assert.Equal(director.WorldSeed, restored.WorldSeed);
        Assert.Equal(director.CurrentTick, restored.CurrentTick);
        Assert.Equal(director.FearValue, restored.FearValue);
        Assert.Equal(director.Level, restored.Level);
        Assert.Equal(director.State.HasProcessedTick, restored.State.HasProcessedTick);
        Assert.Equal(director.State.ActiveEpisodeId, restored.State.ActiveEpisodeId);
        Assert.Equal(director.State.EpisodeStartedTick, restored.State.EpisodeStartedTick);
        Assert.Equal(director.State.EpisodeBurstCount, restored.State.EpisodeBurstCount);
        Assert.Equal(director.State.LastTerrifiedTriggerTick, restored.State.LastTerrifiedTriggerTick);
        Assert.Equal(director.State.LastPanicBurstTick, restored.State.LastPanicBurstTick);
        Assert.Equal(director.State.TotalEpisodes, restored.State.TotalEpisodes);
        Assert.Equal(director.State.TotalPanicBursts, restored.State.TotalPanicBursts);
        Assert.Equal(director.State.TotalBricksSpawned, restored.State.TotalBricksSpawned);
        Assert.Equal(director.ActiveBricks.Count, restored.ActiveBricks.Count);
    }

    [Fact]
    public void Save_RoundTripPreservesActiveBrickPhysics()
    {
        FearBrickDirector director = FearBricksTestKit.RestoreAtFear(89.9);
        director.Update(FearBricksTestKit.PanicInput(1));
        string json = director.WriteState();
        FearBrickDirector restored = FearBrickDirector.ReadState(json);

        Assert.NotEmpty(restored.ActiveBricks);
        for (int i = 0; i < director.ActiveBricks.Count; i++)
        {
            AssertBrickEqual(director.ActiveBricks[i], restored.ActiveBricks[i]);
        }
    }

    [Fact]
    public void Save_ToJsonIsDeterministicAndCultureIndependent()
    {
        var save = new FearBrickStateSave
        {
            WorldSeed = 5UL,
            CurrentTick = 10,
            HasProcessedTick = true,
            FearValue = 55.25,
            Level = FearLevel.Scared,
            TotalEpisodes = 1,
            ActiveBricks = new List<BrickSpawnSpec>(),
        };

        string first = save.ToJson();
        string second = save.ToJson();
        Assert.Equal(first, second);
        Assert.Contains("\"fearValue\":55.25", first, StringComparison.Ordinal);
        Assert.DoesNotContain("55,25", first, StringComparison.Ordinal);
        Assert.DoesNotContain("volumeM3", first, StringComparison.Ordinal);
    }

    [Fact]
    public void Save_FromJsonRejectsBrokenInput()
    {
        Assert.Throws<ArgumentNullException>(() => FearBrickStateSave.FromJson(null!));
        string[] broken =
        {
            string.Empty,
            "   ",
            "{not-json",
            "\"null\"",
            "[]",
            "{}",
        };
        foreach (string json in broken)
        {
            Assert.Throws<InvalidDataException>(() => FearBrickStateSave.FromJson(json));
        }

        string valid = MinimalJson("[]");
        Assert.NotNull(FearBrickStateSave.FromJson(valid));

        Assert.Throws<InvalidDataException>(() => FearBrickStateSave.FromJson(
            "{\"schemaVersion\":2,\"activeBricks\":[]}"));
        Assert.Throws<InvalidDataException>(() => FearBrickStateSave.FromJson(
            "{\"schemaVersion\":1,\"activeBricks\":null}"));
        Assert.Throws<InvalidDataException>(() => FearBrickStateSave.FromJson(
            "{\"schemaVersion\":1,\"activeBricks\":[null]}"));
        Assert.Throws<InvalidDataException>(() => FearBrickStateSave.FromJson(
            "{\"schemaVersion\":1,\"activeBricks\":[{\"brickId\":0}]}"));
        Assert.Throws<InvalidDataException>(() => FearBrickStateSave.FromJson(
            "{\"schemaVersion\":1,\"activeBricks\":[{\"brickId\":1},{\"brickId\":1}]}"));
        Assert.Throws<InvalidDataException>(() => FearBrickStateSave.FromJson(
            "{\"schemaVersion\":1,\"activeBricks\":[{\"brickId\":1,\"kind\":\"adamantium\"}]}"));
        Assert.Throws<InvalidDataException>(() => FearBrickStateSave.FromJson(
            "{\"schemaVersion\":1,\"activeBricks\":[{\"brickId\":1,\"cause\":\"bogus\"}]}"));
        Assert.Throws<InvalidDataException>(() => FearBrickStateSave.FromJson(
            "{\"schemaVersion\":1,\"level\":2,\"activeBricks\":[]}"));
        Assert.Throws<InvalidDataException>(() => FearBrickStateSave.FromJson(
            "{\"schemaVersion\":1,\"level\":\"unknown\",\"activeBricks\":[]}"));
    }

    [Fact]
    public void Save_TryFromJsonReturnsFalseWithoutThrow()
    {
        Assert.False(FearBrickStateSave.TryFromJson(null, out FearBrickStateSave? none));
        Assert.Null(none);
        Assert.False(FearBrickStateSave.TryFromJson(string.Empty, out _));
        Assert.False(FearBrickStateSave.TryFromJson("{bad", out _));
        Assert.False(FearBrickStateSave.TryFromJson("{\"schemaVersion\":2,\"activeBricks\":[]}", out _));

        Assert.True(FearBrickStateSave.TryFromJson(MinimalJson("[]"), out FearBrickStateSave? parsed));
        Assert.NotNull(parsed);
        Assert.Equal(1, parsed!.SchemaVersion);
        Assert.NotNull(parsed.ActiveBricks);
        Assert.Empty(parsed.ActiveBricks!);
    }

    [Fact]
    public void Save_UnknownFieldsIgnoredAndMinimalAccepted()
    {
        string json = "{\"schemaVersion\":1,\"activeBricks\":[],\"extraField\":123,\"future\":{\"a\":true}}";
        FearBrickStateSave save = FearBrickStateSave.FromJson(json);
        Assert.Equal(1, save.SchemaVersion);
        Assert.Empty(save.ActiveBricks!);
    }

    [Fact]
    public void Save_ClampedClampsOutOfRangeFieldsAndBricks()
    {
        var save = new FearBrickStateSave
        {
            SchemaVersion = 1,
            WorldSeed = 5UL,
            CurrentTick = -10,
            HasProcessedTick = true,
            FearValue = 999.0,
            Level = (FearLevel)77,
            ActiveEpisodeId = 1UL,
            EpisodeStartedTick = -5,
            EpisodeBurstCount = 999,
            LastTerrifiedTriggerTick = -99,
            LastPanicBurstTick = 999,
            TotalEpisodes = -3,
            TotalPanicBursts = -1,
            TotalBricksSpawned = -7,
            ActiveBricks = new List<BrickSpawnSpec>
            {
                new()
                {
                    BrickId = 9UL,
                    SpawnTick = -5,
                    DespawnTick = -10,
                    Kind = (BrickKind)99,
                    Cause = (BrickSpawnCause)88,
                    LengthM = 99.0,
                    WidthM = -1.0,
                    HeightM = 0.0,
                    DensityKgM3 = double.NaN,
                    MassKg = -5.0,
                    LocalX = 999.0,
                    LocalY = -5.0,
                    LocalZ = double.NaN,
                    VelocityX = 999.0,
                    VelocityY = double.NaN,
                    VelocityZ = -999.0,
                    AngularVelocityX = 999.0,
                    AngularVelocityY = -999.0,
                    AngularVelocityZ = double.NaN,
                    OrientationX = 0.0,
                    OrientationY = 0.0,
                    OrientationZ = 0.0,
                    OrientationW = 0.0,
                    Friction = 99.0,
                    Restitution = -1.0,
                    LifetimeSeconds = 999.0,
                },
            },
        };

        FearBrickStateSave clamped = save.Clamped();

        Assert.Equal(1, clamped.SchemaVersion);
        Assert.Equal(0L, clamped.CurrentTick);
        Assert.True(clamped.HasProcessedTick);
        Assert.Equal(100.0, clamped.FearValue);
        Assert.Equal(FearLevel.Panic, clamped.Level);
        Assert.Equal(1UL, clamped.ActiveEpisodeId);
        Assert.Equal(0L, clamped.EpisodeStartedTick);
        Assert.Equal(6, clamped.EpisodeBurstCount);
        Assert.Equal(-1L, clamped.LastTerrifiedTriggerTick);
        Assert.Equal(0L, clamped.LastPanicBurstTick);
        Assert.Equal(0L, clamped.TotalEpisodes);
        Assert.Equal(0L, clamped.TotalPanicBursts);
        Assert.Equal(0L, clamped.TotalBricksSpawned);
        Assert.Single(clamped.ActiveBricks!);
        BrickSpawnSpec brick = clamped.ActiveBricks![0];
        Assert.Equal(0L, brick.SpawnTick);
        Assert.Equal(45L, brick.DespawnTick);
        Assert.Equal(45.0, brick.LifetimeSeconds);
        Assert.Equal(0.4, brick.LengthM);
        Assert.Equal(0.08, brick.WidthM);
        Assert.Equal(0.04, brick.HeightM);
        Assert.Equal(1800.0, brick.DensityKgM3);
        Assert.Equal(1.0, brick.MassKg);
        Assert.Equal(2.0, brick.LocalX);
        Assert.Equal(0.0, brick.LocalY);
        Assert.Equal(0.0, brick.LocalZ);
        Assert.Equal(25.0, brick.VelocityX);
        Assert.Equal(1.5, brick.VelocityY);
        Assert.Equal(-25.0, brick.VelocityZ);
        Assert.Equal(40.0, brick.AngularVelocityX);
        Assert.Equal(-40.0, brick.AngularVelocityY);
        Assert.Equal(0.0, brick.AngularVelocityZ);
        Assert.Equal(0.0, brick.OrientationX);
        Assert.Equal(0.0, brick.OrientationY);
        Assert.Equal(0.0, brick.OrientationZ);
        Assert.Equal(1.0, brick.OrientationW);
        Assert.Equal(0.9, brick.Friction);
        Assert.Equal(0.08, brick.Restitution);
        Assert.Equal(BrickKind.Standard, brick.Kind);
        Assert.Equal(BrickSpawnCause.TerrifiedThreshold, brick.Cause);
        clamped.Validate();
        Assert.Equal(clamped.ToJson(), save.Clamped().ToJson());
    }

    [Fact]
    public void Save_NormalizeComputesLevelAndMatchesClamped()
    {
        var save = new FearBrickStateSave
        {
            SchemaVersion = 1,
            WorldSeed = 11UL,
            CurrentTick = 20,
            HasProcessedTick = true,
            FearValue = 50.0,
            Level = FearLevel.Calm,
            ActiveBricks = new List<BrickSpawnSpec>(),
        };

        FearBrickState state = save.Normalize();
        Assert.Equal(FearLevel.Scared, state.Level);
        Assert.Equal(50.0, state.FearValue);
        Assert.Equal(20L, state.CurrentTick);
        Assert.Equal(11UL, state.WorldSeed);
        Assert.Equal(save.Clamped().ToJson(), FearBrickStateSave.Capture(state).ToJson());
    }

    [Fact]
    public void Save_NormalizeTrimsActiveBricksToLimitKeepingNewest()
    {
        var bricks = new List<BrickSpawnSpec>();
        for (ulong i = 1; i <= 40; i++)
        {
            bricks.Add(ValidBrick(i, despawnTick: 100));
        }

        var save = new FearBrickStateSave
        {
            SchemaVersion = 1,
            CurrentTick = 0,
            HasProcessedTick = true,
            ActiveBricks = bricks,
        };
        var settings = new FearBrickSettings { MaxActiveBricks = 8 };

        FearBrickState state = save.Normalize(settings);
        Assert.Equal(8, state.ActiveBricks.Count);
        for (int i = 0; i < 8; i++)
        {
            Assert.Equal((ulong)(33 + i), state.ActiveBricks[i].BrickId);
        }

        FearBrickStateSave clamped = save.Clamped(settings);
        Assert.Equal(8, clamped.ActiveBricks!.Count);
        Assert.Equal(33UL, clamped.ActiveBricks[0].BrickId);
        Assert.Equal(40UL, clamped.ActiveBricks[7].BrickId);

        FearBrickState softState = save.Normalize(new FearBrickSettings
        {
            Intensity = HorrorIntensity.Soft,
            MaxActiveBricks = 32,
        });
        Assert.Equal(8, softState.ActiveBricks.Count);
    }

    [Fact]
    public void Save_NormalizeDropsNullZeroDuplicateAndExpiredBricks()
    {
        var save = new FearBrickStateSave
        {
            SchemaVersion = 1,
            CurrentTick = 50,
            HasProcessedTick = true,
            ActiveBricks = new List<BrickSpawnSpec>
            {
                ValidBrick(1UL, despawnTick: 100),
                ValidBrick(1UL, despawnTick: 100),
                ValidBrick(0UL, despawnTick: 100),
                ValidBrick(2UL, despawnTick: 50),
                ValidBrick(3UL, despawnTick: 51),
                null!,
            },
        };

        FearBrickState state = save.Normalize();
        Assert.Equal(2, state.ActiveBricks.Count);
        Assert.Equal(1UL, state.ActiveBricks[0].BrickId);
        Assert.Equal(3UL, state.ActiveBricks[1].BrickId);

        FearBrickStateSave clamped = save.Clamped();
        Assert.Equal(2, clamped.ActiveBricks!.Count);
        Assert.Equal(1UL, clamped.ActiveBricks[0].BrickId);
        Assert.Equal(3UL, clamped.ActiveBricks[1].BrickId);
    }

    [Fact]
    public void Save_SchemaVersionMismatchRejectedOnSerializeAndParse()
    {
        var bad = new FearBrickStateSave
        {
            SchemaVersion = 2,
            ActiveBricks = new List<BrickSpawnSpec>(),
        };
        Assert.Throws<InvalidDataException>(() => bad.ToJson());
        Assert.Throws<InvalidDataException>(() => FearBrickStateSave.FromJson(
            "{\"schemaVersion\":0,\"activeBricks\":[]}"));
        Assert.Throws<InvalidDataException>(() => FearBrickStateSave.FromJson(
            bad.ToJsonSafeForTest()));
    }

    [Fact]
    public void Save_StaticToJsonClampsRuntimeState()
    {
        var state = new FearBrickState
        {
            WorldSeed = 5UL,
            CurrentTick = -5,
            HasProcessedTick = true,
            FearValue = double.NaN,
            Level = (FearLevel)42,
            TotalEpisodes = -2,
            TotalBricksSpawned = -1,
            ActiveBricks = null!,
        };

        string json = FearBrickStateSave.ToJson(state);
        FearBrickStateSave parsed = FearBrickStateSave.FromJson(json);
        Assert.Equal(0L, parsed.CurrentTick);
        Assert.Equal(0.0, parsed.FearValue);
        Assert.Equal(FearLevel.Calm, parsed.Level);
        Assert.Equal(0L, parsed.TotalEpisodes);
        Assert.Equal(0L, parsed.TotalBricksSpawned);
        Assert.NotNull(parsed.ActiveBricks);
        Assert.Empty(parsed.ActiveBricks!);
        Assert.Throws<ArgumentNullException>(() => FearBrickStateSave.ToJson(null!));
        Assert.Throws<ArgumentNullException>(() => FearBrickStateSave.Capture(null!));
    }

    [Fact]
    public void Save_JsonUsesCamelCaseEnumStringsAndNoComputedFields()
    {
        var save = new FearBrickStateSave
        {
            WorldSeed = 5UL,
            CurrentTick = 3,
            HasProcessedTick = true,
            FearValue = 80.0,
            Level = FearLevel.Terrified,
            TotalEpisodes = 1,
            ActiveBricks = new List<BrickSpawnSpec>
            {
                ValidBrick(7UL, despawnTick: 20, kind: BrickKind.Clay, cause: BrickSpawnCause.PanicSeries),
            },
        };
        string json = save.ToJson();
        Assert.Contains("\"schemaVersion\":1", json, StringComparison.Ordinal);
        Assert.Contains("\"activeBricks\"", json, StringComparison.Ordinal);
        Assert.Contains("\"kind\":\"clay\"", json, StringComparison.Ordinal);
        Assert.Contains("\"cause\":\"panicSeries\"", json, StringComparison.Ordinal);
        Assert.Contains("\"level\":\"terrified\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"SchemaVersion\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("volumeM3", json, StringComparison.Ordinal);
        Assert.DoesNotContain("VolumeM3", json, StringComparison.Ordinal);
    }

    [Fact]
    public void Save_RestoreDirectorContinuesDeterministically()
    {
        FearBrickDirector original = FearBricksTestKit.RestoreAtFear(89.9);
        original.Update(FearBricksTestKit.PanicInput(1));
        string json = original.WriteState();

        FearBrickDirector restored = FearBrickDirector.ReadState(json);
        Assert.Equal(original.WriteState(), restored.WriteState());

        for (int tick = 2; tick <= 20; tick++)
        {
            FearBrickTickResult a = original.Update(FearBricksTestKit.PanicInput(tick));
            FearBrickTickResult b = restored.Update(FearBricksTestKit.PanicInput(tick));
            Assert.Equal(a.FearValue, b.FearValue);
            Assert.Equal(a.Level, b.Level);
            Assert.Equal(a.SpawnedBricks.Count, b.SpawnedBricks.Count);
            Assert.Equal(a.EpisodeId, b.EpisodeId);
            Assert.Equal(a.ActiveBrickCount, b.ActiveBrickCount);
            Assert.Equal(original.WriteState(), restored.WriteState());
        }
    }

    [Fact]
    public void Save_ReadStateRejectsBrokenJson()
    {
        Assert.Throws<ArgumentNullException>(() => FearBrickDirector.ReadState(null!));
        Assert.Throws<InvalidDataException>(() => FearBrickDirector.ReadState("{bad"));
        Assert.Throws<InvalidDataException>(() => FearBrickDirector.ReadState("{}"));
        Assert.Throws<InvalidDataException>(() => FearBrickDirector.ReadState(
            "{\"schemaVersion\":3,\"activeBricks\":[]}"));
    }

    [Fact]
    public void Save_StateClampedNormalizesCountersEpisodeAndSentinel()
    {
        var state = new FearBrickState
        {
            WorldSeed = 9UL,
            CurrentTick = 100,
            HasProcessedTick = true,
            FearValue = -10.0,
            Level = (FearLevel)99,
            ActiveEpisodeId = 5UL,
            EpisodeStartedTick = 500,
            EpisodeBurstCount = 999,
            LastTerrifiedTriggerTick = 5000,
            LastPanicBurstTick = -50,
            TotalEpisodes = -2,
            TotalPanicBursts = -3,
            TotalBricksSpawned = -4,
            ActiveBricks = new List<BrickSpawnSpec>
            {
                ValidBrick(0UL, despawnTick: 200),
                ValidBrick(8UL, despawnTick: 100),
                ValidBrick(9UL, despawnTick: 150),
            },
        };

        FearBrickState clamped = state.Clamped();
        Assert.Equal(9UL, clamped.WorldSeed);
        Assert.Equal(100L, clamped.CurrentTick);
        Assert.True(clamped.HasProcessedTick);
        Assert.Equal(0.0, clamped.FearValue);
        Assert.Equal(FearLevel.Calm, clamped.Level);
        Assert.Equal(5UL, clamped.ActiveEpisodeId);
        Assert.Equal(100L, clamped.EpisodeStartedTick);
        Assert.Equal(6, clamped.EpisodeBurstCount);
        Assert.Equal(100L, clamped.LastTerrifiedTriggerTick);
        Assert.Equal(-1L, clamped.LastPanicBurstTick);
        Assert.Equal(0L, clamped.TotalEpisodes);
        Assert.Equal(0L, clamped.TotalPanicBursts);
        Assert.Equal(0L, clamped.TotalBricksSpawned);
        Assert.Single(clamped.ActiveBricks);
        Assert.Equal(9UL, clamped.ActiveBricks[0].BrickId);

        FearBrickState normalized = state.Normalize();
        Assert.Same(state, normalized);
        Assert.Equal(0.0, state.FearValue);
        Assert.Equal(FearLevel.Calm, state.Level);
        Assert.Single(state.ActiveBricks);
        Assert.Equal(9UL, state.ActiveBricks[0].BrickId);
        Assert.Equal(100L, state.LastTerrifiedTriggerTick);
    }

    [Fact]
    public void Save_FreshStateRoundTripKeepsFirstTickSemantics()
    {
        FearBrickDirector director = FearBrickDirector.Create(FearBricksTestKit.WorldSeed);
        string json = director.WriteState();
        FearBrickDirector restored = FearBrickDirector.ReadState(json);

        Assert.Equal(json, restored.WriteState());
        FearBrickTickResult result = restored.Update(new FearBrickInput
        {
            Tick = 50,
            DeltaSeconds = 1.0,
            PlayerId = FearBricksTestKit.PlayerId,
            Darkness01 = 1.0,
            Storm = true,
            AllyCount = 1,
        });
        Assert.Equal(1.0, result.DeltaSeconds);
        Assert.True(result.FearValue > 0.0);
    }

    [Fact]
    public void Save_ValidateRejectsNonFiniteValuesInMemory()
    {
        var badFear = new FearBrickStateSave
        {
            FearValue = double.NaN,
            ActiveBricks = new List<BrickSpawnSpec>(),
        };
        Assert.Throws<InvalidDataException>(() => badFear.ToJson());
        Assert.Throws<InvalidDataException>(() => badFear.Validate());

        BrickSpawnSpec brick = ValidBrick(1UL, despawnTick: 50);
        brick.VelocityX = double.PositiveInfinity;
        var badBrick = new FearBrickStateSave
        {
            ActiveBricks = new List<BrickSpawnSpec> { brick },
        };
        Assert.Throws<InvalidDataException>(() => badBrick.ToJson());

        var badLevel = new FearBrickStateSave
        {
            Level = (FearLevel)99,
            ActiveBricks = new List<BrickSpawnSpec>(),
        };
        Assert.Throws<InvalidDataException>(() => badLevel.Validate());

        var nullList = new FearBrickStateSave { ActiveBricks = null };
        Assert.Throws<InvalidDataException>(() => nullList.Validate());
    }

    private static string MinimalJson(string activeBricksArray)
        => "{\"schemaVersion\":1,\"activeBricks\":" + activeBricksArray + "}";

    private static BrickSpawnSpec ValidBrick(
        ulong id,
        long despawnTick,
        BrickKind kind = BrickKind.Standard,
        BrickSpawnCause cause = BrickSpawnCause.PanicBurst)
        => new()
        {
            BrickId = id,
            EpisodeId = 1UL,
            PlayerId = 1UL,
            SpawnTick = 0,
            DespawnTick = despawnTick,
            Kind = kind,
            Cause = cause,
            Seed = id * 17UL + 3UL,
            LengthM = 0.25,
            WidthM = 0.12,
            HeightM = 0.065,
            DensityKgM3 = 1800.0,
            MassKg = 3.51,
            LocalX = 0.1,
            LocalY = 0.08,
            LocalZ = -0.05,
            VelocityX = 0.5,
            VelocityY = 2.1,
            VelocityZ = -0.4,
            AngularVelocityX = 1.0,
            AngularVelocityY = 2.0,
            AngularVelocityZ = -3.0,
            OrientationX = 0.0,
            OrientationY = 0.0,
            OrientationZ = 0.0,
            OrientationW = 1.0,
            Friction = 0.72,
            Restitution = 0.18,
            LifetimeSeconds = 30.0,
        };

    private static void AssertBrickEqual(BrickSpawnSpec expected, BrickSpawnSpec actual)
    {
        Assert.Equal(expected.BrickId, actual.BrickId);
        Assert.Equal(expected.EpisodeId, actual.EpisodeId);
        Assert.Equal(expected.PlayerId, actual.PlayerId);
        Assert.Equal(expected.SpawnTick, actual.SpawnTick);
        Assert.Equal(expected.DespawnTick, actual.DespawnTick);
        Assert.Equal(expected.Kind, actual.Kind);
        Assert.Equal(expected.Cause, actual.Cause);
        Assert.Equal(expected.Seed, actual.Seed);
        Assert.Equal(expected.LengthM, actual.LengthM);
        Assert.Equal(expected.WidthM, actual.WidthM);
        Assert.Equal(expected.HeightM, actual.HeightM);
        Assert.Equal(expected.DensityKgM3, actual.DensityKgM3);
        Assert.Equal(expected.MassKg, actual.MassKg);
        Assert.Equal(expected.LocalX, actual.LocalX);
        Assert.Equal(expected.LocalY, actual.LocalY);
        Assert.Equal(expected.LocalZ, actual.LocalZ);
        Assert.Equal(expected.VelocityX, actual.VelocityX);
        Assert.Equal(expected.VelocityY, actual.VelocityY);
        Assert.Equal(expected.VelocityZ, actual.VelocityZ);
        Assert.Equal(expected.AngularVelocityX, actual.AngularVelocityX);
        Assert.Equal(expected.AngularVelocityY, actual.AngularVelocityY);
        Assert.Equal(expected.AngularVelocityZ, actual.AngularVelocityZ);
        Assert.Equal(expected.OrientationX, actual.OrientationX);
        Assert.Equal(expected.OrientationY, actual.OrientationY);
        Assert.Equal(expected.OrientationZ, actual.OrientationZ);
        Assert.Equal(expected.OrientationW, actual.OrientationW);
        Assert.Equal(expected.Friction, actual.Friction);
        Assert.Equal(expected.Restitution, actual.Restitution);
        Assert.Equal(expected.LifetimeSeconds, actual.LifetimeSeconds);
    }
}

/// <summary>Расширение только для теста: сериализация повреждённой схемы без проверки.</summary>
internal static class FearBrickSaveTestExtensions
{
    public static string ToJsonSafeForTest(this FearBrickStateSave save)
    {
        var copy = new FearBrickStateSave
        {
            SchemaVersion = save.SchemaVersion,
            ActiveBricks = save.ActiveBricks,
        };
        return System.Text.Json.JsonSerializer.Serialize(copy,
            new System.Text.Json.JsonSerializerOptions
            {
                PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase,
            });
    }
}
