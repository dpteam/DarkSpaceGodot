using System;
using System.Collections.Generic;
using DarkSpace.Core.Horror;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты модели страха: стадии, драйверы, модификаторы, спад, безопасные зоны, настройки.</summary>
public sealed class FearBricksFearModelTests
{
    [Fact]
    public void Fear_OffStaysCalmAndSpawnsNothing()
    {
        FearBrickDirector director = FearBricksTestKit.RestoreAtFear(
            99.0,
            new FearBrickSettings { Intensity = HorrorIntensity.Off });
        FearBrickTickResult result = director.Update(FearBricksTestKit.PanicInput(1));

        Assert.Equal(0.0, result.FearValue);
        Assert.Equal(FearLevel.Calm, result.Level);
        Assert.Empty(result.SpawnedBricks);
        Assert.Null(result.Narrative);
        Assert.Equal(0, result.TremorPercent);
        Assert.Equal(FearBrickRules.CalmBreathPerMinute, result.BreathPerMinute);
        Assert.Equal(0.0, result.AttentionNoise01);
        Assert.False(result.AttractsAttention);
    }

    [Fact]
    public void Fear_CalmBaselineHasNormalBreathAndNoNoise()
    {
        FearBrickDirector director = FearBrickDirector.Create(FearBricksTestKit.WorldSeed);
        FearBrickTickResult result = director.Update(new FearBrickInput
        {
            Tick = 1,
            DeltaSeconds = 1.0,
            PlayerId = FearBricksTestKit.PlayerId,
            AllyCount = 1,
        });

        Assert.Equal(FearLevel.Calm, result.Level);
        Assert.Equal(0.0, result.FearValue);
        Assert.Equal(0, result.TremorPercent);
        Assert.Equal(12, result.BreathPerMinute);
        Assert.Equal(0.0, result.AttentionNoise01);
        Assert.False(result.AttractsAttention);
        Assert.Equal(FearDriverKind.None, result.Drivers);
        Assert.Equal(FearModifierKind.AllyPresence, result.Modifiers);
    }

    [Fact]
    public void Fear_LevelsFollowConfiguredThresholds()
    {
        Assert.Equal(FearLevel.Calm, FearBrickRules.LevelFor(0.0));
        Assert.Equal(FearLevel.Calm, FearBrickRules.LevelFor(19.999));
        Assert.Equal(FearLevel.Uneasy, FearBrickRules.LevelFor(20.0));
        Assert.Equal(FearLevel.Uneasy, FearBrickRules.LevelFor(44.999));
        Assert.Equal(FearLevel.Scared, FearBrickRules.LevelFor(45.0));
        Assert.Equal(FearLevel.Scared, FearBrickRules.LevelFor(69.999));
        Assert.Equal(FearLevel.Terrified, FearBrickRules.LevelFor(70.0));
        Assert.Equal(FearLevel.Terrified, FearBrickRules.LevelFor(89.999));
        Assert.Equal(FearLevel.Panic, FearBrickRules.LevelFor(90.0));
        Assert.Equal(FearLevel.Panic, FearBrickRules.LevelFor(100.0));
        Assert.Equal(FearLevel.Calm, FearBrickRules.LevelFor(double.NaN));
        Assert.Equal(FearLevel.Calm, FearBrickRules.LevelFor(-10.0));

        var custom = new FearBrickSettings
        {
            UneasyThreshold = 10,
            ScaredThreshold = 30,
            TerrifiedThreshold = 50,
            PanicThreshold = 80,
        };
        Assert.Equal(FearLevel.Scared, FearBrickRules.LevelFor(35, custom));
        Assert.Equal(FearLevel.Terrified, FearBrickRules.LevelFor(60, custom));
        Assert.Equal(FearLevel.Panic, FearBrickRules.LevelFor(80, custom));
    }

    [Fact]
    public void Fear_DarknessAndStormRaiseFear()
    {
        FearBrickDirector dark = FearBrickDirector.Create(FearBricksTestKit.WorldSeed);
        FearBrickDirector storm = FearBrickDirector.Create(FearBricksTestKit.WorldSeed);
        for (int i = 1; i <= 20; i++)
        {
            dark.Update(new FearBrickInput
            {
                Tick = i,
                PlayerId = FearBricksTestKit.PlayerId,
                Darkness01 = 1.0,
                AllyCount = 0,
            });
            storm.Update(new FearBrickInput
            {
                Tick = i,
                PlayerId = FearBricksTestKit.PlayerId,
                Darkness01 = 1.0,
                Storm = true,
                AllyCount = 0,
            });
        }

        Assert.True(dark.FearValue > 0.0);
        Assert.True(storm.FearValue > dark.FearValue);
        Assert.True(storm.Level >= FearLevel.Uneasy);
    }

    [Fact]
    public void Fear_EncounterStagesEscalateMonotonically()
    {
        HorrorEncounterStage[] stages =
        {
            HorrorEncounterStage.Tracks,
            HorrorEncounterStage.Whisper,
            HorrorEncounterStage.Ambush,
            HorrorEncounterStage.Chase,
            HorrorEncounterStage.Captivity,
        };
        double[] values = new double[stages.Length];
        for (int i = 0; i < stages.Length; i++)
        {
            FearBrickDirector director = FearBricksTestKit.RestoreAtFear(0.0);
            FearBrickTickResult result = director.Update(new FearBrickInput
            {
                Tick = 1,
                PlayerId = FearBricksTestKit.PlayerId,
                EncounterStage = stages[i],
                EncounterDistance01 = 0.0,
                Threat = HorrorThreat.Severe,
                AllyCount = 0,
            });
            values[i] = result.FearValue;
        }

        for (int i = 1; i < values.Length; i++)
        {
            Assert.True(values[i] > values[i - 1], $"Стадия {stages[i]} должна быть страшнее {stages[i - 1]}.");
        }

        Assert.True(FearBrickRules.StageGainPerSecond(HorrorEncounterStage.Captivity)
            > FearBrickRules.StageGainPerSecond(HorrorEncounterStage.Tracks));
    }

    [Fact]
    public void Fear_ChaseMonsterAndLowSanityAreStrongDrivers()
    {
        FearBrickTickResult baseline = FearBricksTestKit.SingleTick(new FearBrickInput
        {
            Tick = 1,
            PlayerId = FearBricksTestKit.PlayerId,
            AllyCount = 1,
        });
        FearBrickTickResult chase = FearBricksTestKit.SingleTick(new FearBrickInput
        {
            Tick = 1,
            PlayerId = FearBricksTestKit.PlayerId,
            InChase = true,
            AllyCount = 1,
        });
        FearBrickTickResult monster = FearBricksTestKit.SingleTick(new FearBrickInput
        {
            Tick = 1,
            PlayerId = FearBricksTestKit.PlayerId,
            MonsterSeen = true,
            AllyCount = 1,
        });
        FearBrickTickResult sanity = FearBricksTestKit.SingleTick(new FearBrickInput
        {
            Tick = 1,
            PlayerId = FearBricksTestKit.PlayerId,
            LowSanity = true,
            AllyCount = 1,
        });

        Assert.True(chase.FearValue > baseline.FearValue);
        Assert.True(monster.FearValue > baseline.FearValue);
        Assert.True(sanity.FearValue > baseline.FearValue);
        Assert.True(chase.FearValue > monster.FearValue);
    }

    [Fact]
    public void Fear_SharpSoundAndLightningAreInstantSpikes()
    {
        FearBrickTickResult plain = FearBricksTestKit.SingleTickAt(30.0, new FearBrickInput
        {
            Tick = 1,
            PlayerId = FearBricksTestKit.PlayerId,
            AllyCount = 1,
        });
        FearBrickTickResult creak = FearBricksTestKit.SingleTickAt(30.0, new FearBrickInput
        {
            Tick = 1,
            PlayerId = FearBricksTestKit.PlayerId,
            SharpSound = true,
            AllyCount = 1,
        });
        FearBrickTickResult lightning = FearBricksTestKit.SingleTickAt(30.0, new FearBrickInput
        {
            Tick = 1,
            PlayerId = FearBricksTestKit.PlayerId,
            LightningFlash = true,
            AllyCount = 1,
        });
        FearBrickTickResult both = FearBricksTestKit.SingleTickAt(30.0, new FearBrickInput
        {
            Tick = 1,
            PlayerId = FearBricksTestKit.PlayerId,
            SharpSound = true,
            LightningFlash = true,
            AllyCount = 1,
        });

        Assert.True(creak.FearValue > plain.FearValue);
        Assert.True(lightning.FearValue > creak.FearValue);
        Assert.True(both.FearValue > lightning.FearValue);
        Assert.True(creak.Drivers.HasFlag(FearDriverKind.SharpSound));
        Assert.True(lightning.Drivers.HasFlag(FearDriverKind.LightningFlash));
    }

    [Fact]
    public void Fear_AvoidingEyeContactReducesMonsterAndStageFear()
    {
        FearBrickTickResult monsterLook = FearBricksTestKit.SingleTick(new FearBrickInput
        {
            Tick = 1,
            PlayerId = FearBricksTestKit.PlayerId,
            MonsterSeen = true,
            AllyCount = 1,
        });
        FearBrickTickResult monsterAvoid = FearBricksTestKit.SingleTick(new FearBrickInput
        {
            Tick = 1,
            PlayerId = FearBricksTestKit.PlayerId,
            MonsterSeen = true,
            AvoidsEyeContact = true,
            AllyCount = 1,
        });
        FearBrickTickResult stageLook = FearBricksTestKit.SingleTick(new FearBrickInput
        {
            Tick = 1,
            PlayerId = FearBricksTestKit.PlayerId,
            EncounterStage = HorrorEncounterStage.Ambush,
            Threat = HorrorThreat.Severe,
            EncounterDistance01 = 0.0,
            AllyCount = 1,
        });
        FearBrickTickResult stageAvoid = FearBricksTestKit.SingleTick(new FearBrickInput
        {
            Tick = 1,
            PlayerId = FearBricksTestKit.PlayerId,
            EncounterStage = HorrorEncounterStage.Ambush,
            Threat = HorrorThreat.Severe,
            EncounterDistance01 = 0.0,
            AvoidsEyeContact = true,
            AllyCount = 1,
        });

        Assert.True(monsterAvoid.FearValue < monsterLook.FearValue);
        Assert.True(stageAvoid.FearValue < stageLook.FearValue);
        Assert.True(monsterAvoid.Modifiers.HasFlag(FearModifierKind.EyeContactAvoided));
    }

    [Fact]
    public void Fear_LightReducesDarknessGainAndRelieves()
    {
        FearBrickTickResult dark = FearBricksTestKit.SingleTickAt(30.0, new FearBrickInput
        {
            Tick = 1,
            PlayerId = FearBricksTestKit.PlayerId,
            Darkness01 = 1.0,
            AllyCount = 1,
        });
        FearBrickTickResult lit = FearBricksTestKit.SingleTickAt(30.0, new FearBrickInput
        {
            Tick = 1,
            PlayerId = FearBricksTestKit.PlayerId,
            Darkness01 = 1.0,
            HasLight = true,
            AllyCount = 1,
        });

        Assert.True(lit.FearValue < dark.FearValue);
        Assert.True(lit.Modifiers.HasFlag(FearModifierKind.Light));
    }

    [Fact]
    public void Fear_SedativeRelievesAndHalvesGain()
    {
        FearBrickTickResult plain = FearBricksTestKit.SingleTickAt(40.0, FearBricksTestKit.PanicInput(1));
        FearBrickTickResult sedated = FearBricksTestKit.SingleTickAt(40.0, new FearBrickInput
        {
            Tick = 1,
            PlayerId = FearBricksTestKit.PlayerId,
            EncounterStage = HorrorEncounterStage.Captivity,
            EncounterDistance01 = 0.0,
            Threat = HorrorThreat.Apocalyptic,
            Darkness01 = 1.0,
            Storm = true,
            MonsterSeen = true,
            InChase = true,
            LowSanity = true,
            AllyCount = 0,
            SedativeActive = true,
        });

        Assert.True(sedated.FearValue < plain.FearValue);
        Assert.True(sedated.Modifiers.HasFlag(FearModifierKind.Sedative));

        FearBrickTickResult spikePlain = FearBricksTestKit.SingleTickAt(20.0, new FearBrickInput
        {
            Tick = 1,
            PlayerId = FearBricksTestKit.PlayerId,
            SharpSound = true,
            AllyCount = 1,
        });
        FearBrickTickResult spikeSedated = FearBricksTestKit.SingleTickAt(20.0, new FearBrickInput
        {
            Tick = 1,
            PlayerId = FearBricksTestKit.PlayerId,
            SharpSound = true,
            SedativeActive = true,
            AllyCount = 1,
        });
        Assert.True(spikeSedated.FearValue < spikePlain.FearValue);
    }

    [Fact]
    public void Fear_CoopSupportAndAlliesReduceFear()
    {
        FearBrickInput lonely = new()
        {
            Tick = 1,
            PlayerId = FearBricksTestKit.PlayerId,
            Darkness01 = 1.0,
            Storm = true,
            MonsterSeen = true,
            LowSanity = true,
            AllyCount = 0,
        };
        FearBrickInput withAllies = new()
        {
            Tick = 1,
            PlayerId = FearBricksTestKit.PlayerId,
            Darkness01 = 1.0,
            Storm = true,
            MonsterSeen = true,
            LowSanity = true,
            AllyCount = 2,
        };
        FearBrickInput coop = new()
        {
            Tick = 1,
            PlayerId = FearBricksTestKit.PlayerId,
            Darkness01 = 1.0,
            Storm = true,
            MonsterSeen = true,
            LowSanity = true,
            AllyCount = 2,
            CoopSupport = true,
        };

        FearBrickTickResult lonelyResult = FearBricksTestKit.SingleTickAt(40.0, lonely);
        FearBrickTickResult alliesResult = FearBricksTestKit.SingleTickAt(40.0, withAllies);
        FearBrickTickResult coopResult = FearBricksTestKit.SingleTickAt(40.0, coop);

        Assert.True(lonelyResult.FearValue > alliesResult.FearValue);
        Assert.True(alliesResult.FearValue > coopResult.FearValue);
        Assert.True(lonelyResult.Drivers.HasFlag(FearDriverKind.Isolation));
        Assert.True(alliesResult.Modifiers.HasFlag(FearModifierKind.AllyPresence));
        Assert.True(coopResult.Modifiers.HasFlag(FearModifierKind.CoopSupport));
    }

    [Fact]
    public void Fear_CoverReducesFear()
    {
        FearBrickTickResult open = FearBricksTestKit.SingleTickAt(40.0, new FearBrickInput
        {
            Tick = 1,
            PlayerId = FearBricksTestKit.PlayerId,
            InChase = true,
            MonsterSeen = true,
            AllyCount = 1,
        });
        FearBrickTickResult cover = FearBricksTestKit.SingleTickAt(40.0, new FearBrickInput
        {
            Tick = 1,
            PlayerId = FearBricksTestKit.PlayerId,
            InChase = true,
            MonsterSeen = true,
            InCover = true,
            AllyCount = 1,
        });

        Assert.True(cover.FearValue < open.FearValue);
        Assert.True(cover.Modifiers.HasFlag(FearModifierKind.Cover));
    }

    [Fact]
    public void Fear_DecaysWhenThreatGoneAndLevelDrops()
    {
        FearBrickDirector director = FearBricksTestKit.RestoreAtFear(60.0);
        double previous = director.FearValue;
        FearBrickTickResult first = director.Update(FearBricksTestKit.ReliefInput(1));
        Assert.True(first.FearValue < previous);
        Assert.Equal(FearLevel.Scared, first.Level);
        Assert.False(first.LevelChanged);

        for (int tick = 2; tick <= 20; tick++)
        {
            FearBrickTickResult result = director.Update(FearBricksTestKit.ReliefInput(tick));
            Assert.True(result.FearValue <= previous);
            previous = result.FearValue;
        }

        Assert.Equal(0.0, director.FearValue);
        Assert.Equal(FearLevel.Calm, director.Level);
    }

    [Fact]
    public void Fear_SafeZoneDecaysFastAndBlocksSpawns()
    {
        FearBrickDirector director = FearBricksTestKit.RestoreAtFear(69.9);
        var input = new FearBrickInput
        {
            Tick = 1,
            PlayerId = FearBricksTestKit.PlayerId,
            EncounterStage = HorrorEncounterStage.Captivity,
            EncounterDistance01 = 0.0,
            Threat = HorrorThreat.Apocalyptic,
            Darkness01 = 1.0,
            Storm = true,
            MonsterSeen = true,
            InChase = true,
            LowSanity = true,
            InSafeZone = true,
        };
        FearBrickTickResult result = director.Update(input);

        Assert.True(result.InSafeZone);
        Assert.True(result.Modifiers.HasFlag(FearModifierKind.SafeZone));
        Assert.True(result.FearValue <= 56.0);
        Assert.Equal(FearLevel.Scared, result.Level);
        Assert.Empty(result.SpawnedBricks);
        Assert.Null(result.Narrative);
        Assert.Equal(0UL, result.EpisodeId);

        for (int tick = 2; tick <= 10; tick++)
        {
            director.Update(new FearBrickInput
            {
                Tick = tick,
                PlayerId = FearBricksTestKit.PlayerId,
                EncounterStage = HorrorEncounterStage.Captivity,
                Threat = HorrorThreat.Apocalyptic,
                InSafeZone = true,
            });
        }

        Assert.Equal(0.0, director.FearValue);
        Assert.Empty(director.ActiveBricks);
    }

    [Fact]
    public void Fear_SoftModeIsWeakerAndCensorsNarrative()
    {
        FearBrickDirector full = FearBricksTestKit.RestoreAtFear(89.9, new FearBrickSettings());
        FearBrickDirector soft = FearBricksTestKit.RestoreAtFear(
            89.9,
            new FearBrickSettings { Intensity = HorrorIntensity.Soft });
        FearBrickTickResult fullResult = full.Update(FearBricksTestKit.PanicInput(1));
        FearBrickTickResult softResult = soft.Update(FearBricksTestKit.PanicInput(1));

        Assert.True(softResult.FearValue < fullResult.FearValue);
        Assert.True(softResult.TremorPercent <= fullResult.TremorPercent);
        Assert.True(softResult.BreathPerMinute <= fullResult.BreathPerMinute);
        Assert.True(softResult.AttentionNoise01 <= fullResult.AttentionNoise01);
        Assert.NotNull(softResult.Narrative);
        Assert.True(softResult.Narrative!.Censored);
        Assert.False(fullResult.Narrative!.Censored);
    }

    [Fact]
    public void Fear_DeltaComesFromTickDifferenceAndSameTickIsNoOp()
    {
        FearBrickDirector director = FearBrickDirector.Create(FearBricksTestKit.WorldSeed);
        FearBrickInput input = new()
        {
            Tick = 10,
            DeltaSeconds = 1.0,
            PlayerId = FearBricksTestKit.PlayerId,
            Darkness01 = 1.0,
            Storm = true,
            AllyCount = 1,
        };
        FearBrickTickResult first = director.Update(input);
        Assert.Equal(1.0, first.DeltaSeconds);

        FearBrickTickResult sameTick = director.Update(input);
        Assert.Equal(0.0, sameTick.DeltaSeconds);
        Assert.Equal(first.FearValue, sameTick.FearValue);

        FearBrickTickResult later = director.Update(new FearBrickInput
        {
            Tick = 13,
            DeltaSeconds = 1.0,
            PlayerId = FearBricksTestKit.PlayerId,
            Darkness01 = 1.0,
            Storm = true,
            AllyCount = 1,
        });
        Assert.Equal(3.0, later.DeltaSeconds);
        Assert.True(later.FearValue > sameTick.FearValue);

        FearBrickTickResult past = director.Update(new FearBrickInput
        {
            Tick = 5,
            PlayerId = FearBricksTestKit.PlayerId,
            AllyCount = 1,
        });
        Assert.Equal(0.0, past.DeltaSeconds);
        Assert.Equal(13, past.Tick);
        Assert.Equal(later.FearValue, past.FearValue);
    }

    [Fact]
    public void Fear_InvalidInputsAreClampedSafely()
    {
        FearBrickDirector director = FearBrickDirector.Create(FearBricksTestKit.WorldSeed);
        FearBrickTickResult result = director.Update(new FearBrickInput
        {
            Tick = -50,
            DeltaSeconds = 999.0,
            PlayerId = FearBricksTestKit.PlayerId,
            EncounterStage = (HorrorEncounterStage)99,
            EncounterDistance01 = double.PositiveInfinity,
            Threat = (HorrorThreat)77,
            Darkness01 = double.NaN,
            AllyCount = -10,
            Storm = true,
            LowSanity = true,
        });

        Assert.Equal(0, result.Tick);
        Assert.True(result.DeltaSeconds <= 10.0);
        Assert.True(double.IsFinite(result.FearValue));
        Assert.InRange(result.FearValue, 0.0, 100.0);
        Assert.InRange(result.TremorPercent, 0, 100);
        Assert.InRange(result.BreathPerMinute, 12, 40);
        Assert.InRange(result.AttentionNoise01, 0.0, 1.0);
        Assert.False(result.Drivers.HasFlag(FearDriverKind.EncounterStage));
        Assert.True(result.Drivers.HasFlag(FearDriverKind.Darkness) == false);
        Assert.True(result.Drivers.HasFlag(FearDriverKind.Isolation));
    }

    [Fact]
    public void Fear_TremorBreathAndNoiseRiseWithFearAndAttractAttention()
    {
        var settings = new FearBrickSettings();
        int calmTremor = FearBrickRules.TremorPercent(0.0, settings, false);
        int panicTremor = FearBrickRules.TremorPercent(95.0, settings, false);
        int calmBreath = FearBrickRules.BreathPerMinute(0.0, settings, false);
        int panicBreath = FearBrickRules.BreathPerMinute(95.0, settings, false);
        double calmNoise = FearBrickRules.AttentionNoise01(0.0, calmTremor, calmBreath, settings, false, false);
        double panicNoise = FearBrickRules.AttentionNoise01(95.0, panicTremor, panicBreath, settings, false, false);

        Assert.Equal(0, calmTremor);
        Assert.True(panicTremor is >= 60 and <= 100);
        Assert.Equal(12, calmBreath);
        Assert.True(panicBreath is >= 30 and <= 40);
        Assert.True(panicNoise > calmNoise);
        Assert.True(panicNoise >= FearBrickRules.AttentionNoiseThreshold);

        double sedatedNoise = FearBrickRules.AttentionNoise01(95.0, panicTremor, panicBreath, settings, true, false);
        Assert.True(sedatedNoise < panicNoise);
        Assert.True(FearBrickRules.TremorPercent(95.0, settings, true) < panicTremor);
        Assert.True(FearBrickRules.BreathPerMinute(95.0, settings, true) < panicBreath);

        FearBrickDirector director = FearBricksTestKit.RestoreAtFear(85.0);
        FearBrickTickResult result = director.Update(new FearBrickInput
        {
            Tick = 1,
            PlayerId = FearBricksTestKit.PlayerId,
            Darkness01 = 1.0,
            Storm = true,
            AllyCount = 1,
        });
        Assert.True(result.AttractsAttention);
        Assert.True(result.AttentionNoise01 >= FearBrickRules.AttentionNoiseThreshold);
    }

    [Fact]
    public void Fear_FlagsReflectDriversAndModifiers()
    {
        var input = new FearBrickInput
        {
            Tick = 1,
            EncounterStage = HorrorEncounterStage.Chase,
            Darkness01 = 0.8,
            Storm = true,
            LightningFlash = true,
            SharpSound = true,
            MonsterSeen = true,
            InChase = true,
            LowSanity = true,
            AllyCount = 0,
            InSafeZone = true,
            HasLight = true,
            AvoidsEyeContact = true,
            SedativeActive = true,
            CoopSupport = true,
            InCover = true,
        };
        FearBrickRules.DescribeFlags(input, out FearDriverKind drivers, out FearModifierKind modifiers);

        Assert.True(drivers.HasFlag(FearDriverKind.EncounterStage));
        Assert.True(drivers.HasFlag(FearDriverKind.Darkness));
        Assert.True(drivers.HasFlag(FearDriverKind.Storm));
        Assert.True(drivers.HasFlag(FearDriverKind.LightningFlash));
        Assert.True(drivers.HasFlag(FearDriverKind.SharpSound));
        Assert.True(drivers.HasFlag(FearDriverKind.MonsterSight));
        Assert.True(drivers.HasFlag(FearDriverKind.Chase));
        Assert.True(drivers.HasFlag(FearDriverKind.LowSanity));
        Assert.True(drivers.HasFlag(FearDriverKind.Isolation));
        Assert.False(modifiers.HasFlag(FearModifierKind.AllyPresence));
        Assert.True(modifiers.HasFlag(FearModifierKind.SafeZone));
        Assert.True(modifiers.HasFlag(FearModifierKind.Light));
        Assert.True(modifiers.HasFlag(FearModifierKind.EyeContactAvoided));
        Assert.True(modifiers.HasFlag(FearModifierKind.Sedative));
        Assert.True(modifiers.HasFlag(FearModifierKind.CoopSupport));
        Assert.True(modifiers.HasFlag(FearModifierKind.Cover));
    }

    [Fact]
    public void Fear_LevelChangedReportedOnThresholdCrossing()
    {
        FearBrickDirector director = FearBricksTestKit.RestoreAtFear(19.5);
        FearBrickTickResult up = director.Update(new FearBrickInput
        {
            Tick = 1,
            PlayerId = FearBricksTestKit.PlayerId,
            Darkness01 = 1.0,
            AllyCount = 0,
        });
        Assert.True(up.LevelChanged);
        Assert.Equal(FearLevel.Calm, up.PreviousLevel);
        Assert.Equal(FearLevel.Uneasy, up.Level);

        FearBrickTickResult steady = director.Update(new FearBrickInput
        {
            Tick = 2,
            PlayerId = FearBricksTestKit.PlayerId,
            Darkness01 = 1.0,
            AllyCount = 0,
        });
        Assert.False(steady.LevelChanged);
        Assert.Equal(FearLevel.Uneasy, steady.PreviousLevel);
        Assert.Equal(FearLevel.Uneasy, steady.Level);
    }

    [Fact]
    public void Fear_SettingsNormalizeThresholdsLimitsAndIntensity()
    {
        var raw = new FearBrickSettings
        {
            Intensity = (HorrorIntensity)99,
            MaxActiveBricks = 999,
            MaxBricksPerBurst = 0,
            MaxBurstsPerEpisode = 99,
            EpisodeCooldownSeconds = -5,
            PanicBurstCooldownSeconds = 0,
            UneasyThreshold = 90,
            ScaredThreshold = 20,
            TerrifiedThreshold = 15,
            PanicThreshold = 5,
            DecayPerSecond = double.NaN,
            SafeZoneDecayPerSecond = 999,
            SoftGainPermille = 5000,
            SoftDecayPermille = 50,
            SedativeGainPermille = 0,
        };
        FearBrickSettings normalized = raw.Normalize();

        Assert.Equal(HorrorIntensity.Full, normalized.Intensity);
        Assert.Equal(FearBrickSettings.MaxActiveBricksLimit, normalized.MaxActiveBricks);
        Assert.Equal(1, normalized.MaxBricksPerBurst);
        Assert.Equal(FearBrickSettings.MaxBurstsPerEpisodeLimit, normalized.MaxBurstsPerEpisode);
        Assert.Equal(0, normalized.EpisodeCooldownSeconds);
        Assert.Equal(1, normalized.PanicBurstCooldownSeconds);
        Assert.True(normalized.UneasyThreshold < normalized.ScaredThreshold);
        Assert.True(normalized.ScaredThreshold < normalized.TerrifiedThreshold);
        Assert.True(normalized.TerrifiedThreshold < normalized.PanicThreshold);
        Assert.InRange(normalized.PanicThreshold, 1.0, 99.0);
        Assert.Equal(1.0, normalized.DecayPerSecond);
        Assert.Equal(100.0, normalized.SafeZoneDecayPerSecond);
        Assert.Equal(900, normalized.SoftGainPermille);
        Assert.Equal(1000, normalized.SoftDecayPermille);
        Assert.Equal(100, normalized.SedativeGainPermille);

        var soft = new FearBrickSettings
        {
            Intensity = HorrorIntensity.Soft,
            MaxActiveBricks = 32,
            MaxBurstsPerEpisode = 6,
        };
        Assert.Equal(500, soft.EffectiveGainPermille);
        Assert.Equal(1250, soft.EffectiveDecayPermille);
        Assert.Equal(8, soft.EffectiveActiveBrickLimit);
        Assert.Equal(2, soft.EffectiveBurstsPerEpisode);
        Assert.Equal(0, new FearBrickSettings { Intensity = HorrorIntensity.Off }.EffectiveGainPermille);
        Assert.Equal(0, new FearBrickSettings { Intensity = HorrorIntensity.Off }.EffectiveDecayPermille);
    }

    [Fact]
    public void Fear_StageDistanceAndThreatScaleFear()
    {
        FearBrickTickResult close = FearBricksTestKit.SingleTick(new FearBrickInput
        {
            Tick = 1,
            PlayerId = FearBricksTestKit.PlayerId,
            EncounterStage = HorrorEncounterStage.Ambush,
            EncounterDistance01 = 0.0,
            Threat = HorrorThreat.Severe,
            AllyCount = 1,
        });
        FearBrickTickResult far = FearBricksTestKit.SingleTick(new FearBrickInput
        {
            Tick = 1,
            PlayerId = FearBricksTestKit.PlayerId,
            EncounterStage = HorrorEncounterStage.Ambush,
            EncounterDistance01 = 1.0,
            Threat = HorrorThreat.Severe,
            AllyCount = 1,
        });
        Assert.True(close.FearValue > far.FearValue);

        FearBrickTickResult minor = FearBricksTestKit.SingleTick(new FearBrickInput
        {
            Tick = 1,
            PlayerId = FearBricksTestKit.PlayerId,
            EncounterStage = HorrorEncounterStage.Ambush,
            EncounterDistance01 = 0.0,
            Threat = HorrorThreat.Minor,
            AllyCount = 1,
        });
        FearBrickTickResult apocalyptic = FearBricksTestKit.SingleTick(new FearBrickInput
        {
            Tick = 1,
            PlayerId = FearBricksTestKit.PlayerId,
            EncounterStage = HorrorEncounterStage.Ambush,
            EncounterDistance01 = 0.0,
            Threat = HorrorThreat.Apocalyptic,
            AllyCount = 1,
        });
        Assert.True(apocalyptic.FearValue > close.FearValue);
        Assert.True(close.FearValue > minor.FearValue);
        Assert.True(FearBrickRules.Threat01(HorrorThreat.Apocalyptic) > FearBrickRules.Threat01(HorrorThreat.Minor));
        Assert.Equal(0.85, FearBrickRules.ThreatFactor(null));
        Assert.Equal(0.5, FearBrickRules.Threat01(null));
    }

    [Fact]
    public void Fear_ResetReturnsToCalmAndPreservesSettings()
    {
        FearBrickDirector director = FearBricksTestKit.RestoreAtFear(89.9);
        FearBrickTickResult burst = director.Update(FearBricksTestKit.PanicInput(1));
        Assert.NotEmpty(burst.SpawnedBricks);

        director.Reset();
        Assert.Equal(0.0, director.FearValue);
        Assert.Equal(FearLevel.Calm, director.Level);
        Assert.Empty(director.ActiveBricks);
        Assert.Equal(0L, director.State.TotalEpisodes);
        Assert.Equal(FearBricksTestKit.WorldSeed, director.WorldSeed);
        Assert.Equal(FearBrickSettings.Default.Intensity, director.Settings.Intensity);

        FearBrickTickResult afterReset = director.Update(new FearBrickInput
        {
            Tick = 100,
            DeltaSeconds = 1.0,
            PlayerId = FearBricksTestKit.PlayerId,
            Darkness01 = 1.0,
            AllyCount = 1,
        });
        Assert.Equal(1.0, afterReset.DeltaSeconds);
        Assert.True(afterReset.FearValue > 0.0);
    }

    [Fact]
    public void Fear_ClampNormalizesMutatedState()
    {
        FearBrickDirector director = FearBrickDirector.Create(FearBricksTestKit.WorldSeed);
        FearBrickState state = director.State;
        state.CurrentTick = -10;
        state.FearValue = double.NaN;
        state.Level = (FearLevel)99;
        state.TotalEpisodes = -5;
        state.TotalBricksSpawned = -1;
        state.LastTerrifiedTriggerTick = 500;
        state.ActiveEpisodeId = 3;
        state.EpisodeBurstCount = 999;
        state.ActiveBricks.Add(null!);
        state.ActiveBricks.Add(new BrickSpawnSpec { BrickId = 0 });
        state.ActiveBricks.Add(new BrickSpawnSpec
        {
            BrickId = 7,
            SpawnTick = 0,
            DespawnTick = 5,
            Kind = (BrickKind)55,
            Cause = (BrickSpawnCause)77,
            VelocityX = double.PositiveInfinity,
        });

        director.Clamp();

        Assert.Equal(0L, director.State.CurrentTick);
        Assert.Equal(0.0, director.State.FearValue);
        Assert.Equal(FearLevel.Calm, director.State.Level);
        Assert.Equal(0L, director.State.TotalEpisodes);
        Assert.Equal(0L, director.State.TotalBricksSpawned);
        Assert.Equal(0L, director.State.LastTerrifiedTriggerTick);
        Assert.Single(director.ActiveBricks);
        Assert.Equal(BrickKind.Standard, director.ActiveBricks[0].Kind);
        Assert.Equal(BrickSpawnCause.TerrifiedThreshold, director.ActiveBricks[0].Cause);
        Assert.True(double.IsFinite(director.ActiveBricks[0].VelocityX));
        Assert.Equal(FearBricksTestKit.WorldSeed, director.State.WorldSeed);
    }

    [Fact]
    public void Fear_NullInputThrows()
    {
        FearBrickDirector director = FearBrickDirector.Create(FearBricksTestKit.WorldSeed);
        Assert.Throws<ArgumentNullException>(() => director.Update(null!));
        Assert.Throws<ArgumentNullException>(() => director.Restore(null!));
        Assert.Throws<ArgumentNullException>(() => FearBricksTestKit.SingleTick(null!));
    }

    [Fact]
    public void Fear_PanicSeriesActiveFlagTracksPanicLevel()
    {
        FearBrickDirector director = FearBricksTestKit.RestoreAtFear(99.9);
        FearBrickTickResult result = director.Update(FearBricksTestKit.PanicInput(1));
        Assert.Equal(FearLevel.Panic, result.Level);
        Assert.True(result.PanicSeriesActive);
        Assert.Equal(1, result.EpisodeBurstCount);
        Assert.NotNull(result.Narrative);
    }
}

/// <summary>Общий набор хелперов для тестов «Страха и кирпичей».</summary>
internal static class FearBricksTestKit
{
    public const ulong WorldSeed = 0xD42C0DE1234UL;
    public const ulong PlayerId = 42UL;

    public static FearBrickInput PanicInput(
        long tick,
        ulong playerId = PlayerId,
        ulong seedSalt = 0,
        bool inSafeZone = false)
        => new()
        {
            Tick = tick,
            DeltaSeconds = 1.0,
            PlayerId = playerId,
            SeedSalt = seedSalt,
            EncounterStage = HorrorEncounterStage.Captivity,
            EncounterDistance01 = 0.0,
            Threat = HorrorThreat.Apocalyptic,
            Darkness01 = 1.0,
            Storm = true,
            MonsterSeen = true,
            InChase = true,
            LowSanity = true,
            AllyCount = 0,
            InSafeZone = inSafeZone,
        };

    public static FearBrickInput ReliefInput(long tick, ulong playerId = PlayerId, ulong seedSalt = 0)
        => new()
        {
            Tick = tick,
            DeltaSeconds = 1.0,
            PlayerId = playerId,
            SeedSalt = seedSalt,
            AllyCount = 3,
            CoopSupport = true,
            HasLight = true,
            InCover = true,
            SedativeActive = true,
        };

    public static FearBrickDirector RestoreAtFear(
        double fear,
        FearBrickSettings? settings = null,
        ulong worldSeed = WorldSeed,
        long tick = 0)
    {
        FearBrickSettings effective = (settings ?? FearBrickSettings.Default).Normalize();
        FearBrickDirector director = FearBrickDirector.Create(worldSeed, effective);
        var state = new FearBrickState
        {
            WorldSeed = worldSeed,
            CurrentTick = tick,
            HasProcessedTick = true,
            FearValue = fear,
            Level = FearBrickRules.LevelFor(fear, effective),
            LastTerrifiedTriggerTick = -1,
            LastPanicBurstTick = -1,
        };
        director.Restore(state);
        return director;
    }

    public static FearBrickTickResult SingleTick(FearBrickInput input)
    {
        FearBrickDirector director = FearBrickDirector.Create(WorldSeed);
        return director.Update(input);
    }

    public static FearBrickTickResult SingleTickAt(double fear, FearBrickInput input)
    {
        FearBrickDirector director = RestoreAtFear(fear);
        return director.Update(input);
    }
}
