using System;
using System.Collections.Generic;
using DarkSpace.Core.Npc;
using DarkSpace.Core.Npc.Sleep;
using Xunit;

namespace DarkSpace.Tests.Unit;

public class NpcSleepTests
{
    private const ulong WorldSeed = 0x1234567890ABCDEFUL;
    private const ulong PlaceSeed = 0x0FEDCBA098765432UL;

    private static NpcSleepSimulation CreateSim(long startSecond = 12 * 3600)
        => new(WorldSeed, PlaceSeed, "Тихая Пристань", startSecond);

    private static NpcSleepRecord MakeSleepingRecord(
        SleepRole role = SleepRole.Passenger,
        float energy = 0.7f,
        float grumpiness = 0.0f,
        long slot = 0,
        long second = 100,
        string id = "sleeper")
    {
        var record = new NpcSleepRecord
        {
            NpcId = id,
            DisplayName = "Спящий",
            Role = role,
            Location = NpcSleepSchedule.ProfileFor(role).DefaultLocation,
            Slot = slot,
            State = NpcSleepStateKind.Sleeping,
            Energy01 = energy,
            Grumpiness01 = grumpiness,
            SleepStartedAt = second,
            PlannedWakeAt = second + 3600,
            LastUpdatedSecond = second,
            LastWokenAt = -1,
            LastWakeSecond = -1,
            WakeDayIndex = NpcSleepSchedule.DayIndex(second),
        };
        return record;
    }

    [Fact]
    public void Seeds_SameInputs_ProduceSameHash()
    {
        ulong a = SleepSeeds.For(SleepSeeds.Root(WorldSeed), SleepSeedPurpose.WakeLine, 42, PlaceSeed, 3, 123456);
        ulong b = SleepSeeds.For(SleepSeeds.Root(WorldSeed), SleepSeedPurpose.WakeLine, 42, PlaceSeed, 3, 123456);
        Assert.Equal(a, b);
    }

    [Fact]
    public void Seeds_DifferentComponents_ChangeHash()
    {
        ulong root = SleepSeeds.Root(WorldSeed);
        ulong baseline = SleepSeeds.For(root, SleepSeedPurpose.WakeLine, 42, PlaceSeed, 3, 123456);
        Assert.NotEqual(baseline, SleepSeeds.For(root, SleepSeedPurpose.DiaryPick, 42, PlaceSeed, 3, 123456));
        Assert.NotEqual(baseline, SleepSeeds.For(root, SleepSeedPurpose.WakeLine, 43, PlaceSeed, 3, 123456));
        Assert.NotEqual(baseline, SleepSeeds.For(root, SleepSeedPurpose.WakeLine, 42, PlaceSeed + 1, 3, 123456));
        Assert.NotEqual(baseline, SleepSeeds.For(root, SleepSeedPurpose.WakeLine, 42, PlaceSeed, 4, 123456));
        Assert.NotEqual(baseline, SleepSeeds.For(root, SleepSeedPurpose.WakeLine, 42, PlaceSeed, 3, 123457));
        Assert.NotEqual(baseline, SleepSeeds.For(SleepSeeds.Root(WorldSeed + 1), SleepSeedPurpose.WakeLine, 42, PlaceSeed, 3, 123456));
    }

    [Fact]
    public void NpcKey_IsDeterministicAndDistinct()
    {
        Assert.Equal(SleepSeeds.NpcKey("sleeper"), SleepSeeds.NpcKey("  sleeper  "));
        Assert.NotEqual(SleepSeeds.NpcKey("sleeper"), SleepSeeds.NpcKey("passenger"));
        Assert.Equal(0UL, SleepSeeds.NpcKey(null));
        Assert.Equal(0UL, SleepSeeds.NpcKey("   "));
    }

    [Fact]
    public void Schedule_AllRolesHaveValidProfiles()
    {
        foreach (SleepRole role in Enum.GetValues<SleepRole>())
        {
            SleepRoleProfile profile = NpcSleepSchedule.ProfileFor(role);
            Assert.Equal(role, profile.Role);
            Assert.InRange(profile.WindowStartSecond, 0, 86399);
            Assert.InRange(profile.WindowEndSecond, 0, 86399);
            Assert.InRange(profile.BaseDurationSeconds, 1800, 12 * 3600);
            Assert.InRange(profile.GrumpinessSensitivity01, 0.5f, 1.5f);
            Assert.InRange(profile.RefusalChancePermille, 0, 500);
        }

        Assert.Equal(SleepRole.Worker, NpcSleepSchedule.NormalizeRole((SleepRole)999));
        Assert.Equal(SleepLocationKind.Quarters, NpcSleepSchedule.NormalizeLocation((SleepLocationKind)999));
    }

    [Fact]
    public void Schedule_NightWindow_WrapsMidnight()
    {
        Assert.True(NpcSleepSchedule.IsInWindow(SleepRole.Passenger, 23 * 3600 + 10));
        Assert.True(NpcSleepSchedule.IsInWindow(SleepRole.Passenger, 3 * 3600));
        Assert.False(NpcSleepSchedule.IsInWindow(SleepRole.Passenger, 12 * 3600));
        Assert.True(NpcSleepSchedule.IsInWindow(SleepRole.Guard, 9 * 3600));
        Assert.False(NpcSleepSchedule.IsInWindow(SleepRole.Guard, 2 * 3600));
        Assert.False(NpcSleepSchedule.IsInWindow(100, 100, 100));
    }

    [Fact]
    public void Schedule_LocalSecondAndDay_HandleNegativeTime()
    {
        Assert.Equal(0, NpcSleepSchedule.LocalSecondOfDay(0));
        Assert.Equal(82800, NpcSleepSchedule.LocalSecondOfDay(-3600));
        Assert.Equal(-1, NpcSleepSchedule.DayIndex(-1));
        Assert.Equal(-1, NpcSleepSchedule.DayIndex(-86400));
        Assert.Equal(0, NpcSleepSchedule.DayIndex(0));
        Assert.Equal(2, NpcSleepSchedule.DayIndex(2 * 86400 + 5));
    }

    [Fact]
    public void Schedule_Evaluate_IsDeterministicAndRespectsEnergy()
    {
        SleepScheduleVerdict a = NpcSleepSchedule.Evaluate(SleepRole.Worker, 25 * 3600, 0.5f, 11, 22, 33, 4);
        SleepScheduleVerdict b = NpcSleepSchedule.Evaluate(SleepRole.Worker, 25 * 3600, 0.5f, 11, 22, 33, 4);
        Assert.Equal(a, b);
        Assert.True(a.ShouldSleep);
        Assert.True(a.InScheduledWindow);

        SleepScheduleVerdict rested = NpcSleepSchedule.Evaluate(SleepRole.Worker, 25 * 3600, 0.95f, 11, 22, 33, 4);
        Assert.False(rested.ShouldSleep);
    }

    [Fact]
    public void Schedule_FatigueForcesSleepOutsideWindow()
    {
        SleepScheduleVerdict verdict = NpcSleepSchedule.Evaluate(SleepRole.Worker, 12 * 3600, 0.1f, 11, 22, 33, 4);
        Assert.True(verdict.Fatigued);
        Assert.False(verdict.InScheduledWindow);
        Assert.True(verdict.ShouldSleep);
    }

    [Fact]
    public void Schedule_SleepDuration_IsDeterministicAndBounded()
    {
        int first = NpcSleepSchedule.SleepDurationSeconds(SleepRole.Worker, 1, 2, 3, 4, 5);
        int second = NpcSleepSchedule.SleepDurationSeconds(SleepRole.Worker, 1, 2, 3, 4, 5);
        Assert.Equal(first, second);
        Assert.InRange(first, 1800, NpcSleepSchedule.ProfileFor(SleepRole.Worker).BaseDurationSeconds + 5400);
    }

    [Fact]
    public void AdvanceEnergy_RecoversDrainsAndClamps()
    {
        Assert.True(NpcSleepSchedule.AdvanceEnergy(0.2f, 3600, true) > 0.2f);
        Assert.True(NpcSleepSchedule.AdvanceEnergy(0.8f, 3600, false) < 0.8f);
        Assert.Equal(1.0f, NpcSleepSchedule.AdvanceEnergy(0.99f, 100000, true));
        Assert.Equal(0.0f, NpcSleepSchedule.AdvanceEnergy(0.01f, 100000, false));
        Assert.Equal(0.5f, NpcSleepSchedule.AdvanceEnergy(0.5f, -5, true));
        Assert.Equal(0.0f, NpcSleepSchedule.AdvanceEnergy(float.NaN, 10, true));
    }

    [Fact]
    public void GrumpinessBand_RespectsThresholds()
    {
        Assert.Equal(GrumpinessBand.Calm, NpcSleepSchedule.BandFor(0.0f));
        Assert.Equal(GrumpinessBand.SlightlyGrumpy, NpcSleepSchedule.BandFor(0.2f));
        Assert.Equal(GrumpinessBand.Grumpy, NpcSleepSchedule.BandFor(0.4f));
        Assert.Equal(GrumpinessBand.VeryGrumpy, NpcSleepSchedule.BandFor(0.9f));
        Assert.Equal(GrumpinessBand.Calm, NpcSleepSchedule.BandFor(float.NaN));
    }

    [Fact]
    public void Simulation_Register_NormalizesFieldsAndLocation()
    {
        NpcSleepSimulation sim = CreateSim();
        NpcSleepRecord record = sim.Register(new NpcSleepRegistration
        {
            NpcId = "  a  ",
            DisplayName = "  Имя  ",
            Role = SleepRole.Clerk,
            InitialEnergy01 = 2.5f,
        });
        Assert.Equal("a", record.NpcId);
        Assert.Equal("Имя", record.DisplayName);
        Assert.Equal(0, record.Slot);
        Assert.Equal(SleepLocationKind.Cabin, record.Location);
        Assert.Equal(1.0f, record.Energy01);
        Assert.Equal(NpcSleepStateKind.Awake, record.State);
    }

    [Fact]
    public void Simulation_Register_RejectsEmptyId()
    {
        NpcSleepSimulation sim = CreateSim();
        Assert.Throws<ArgumentException>(() => sim.Register(new NpcSleepRegistration { NpcId = "   ", Role = SleepRole.Worker }));
    }

    [Fact]
    public void Simulation_Register_SameIdReturnsExisting()
    {
        NpcSleepSimulation sim = CreateSim();
        NpcSleepRecord first = sim.Register("a", "Первый", SleepRole.Worker, slot: 1);
        NpcSleepRecord second = sim.Register("a", "Второй", SleepRole.Clerk, slot: 2);
        Assert.Same(first, second);
        Assert.Equal(1, sim.Count);
        Assert.Equal("Первый", second.DisplayName);
    }

    [Fact]
    public void Simulation_ScheduledSleep_AndNaturalWake()
    {
        NpcSleepSimulation sim = new(WorldSeed, PlaceSeed, "station", 0);
        NpcSleepRecord worker = sim.Register("worker", "Работник", SleepRole.Worker, energy01: 0.5f);
        Assert.Equal(NpcSleepStateKind.Awake, worker.State);
        sim.AdvanceTo(1);
        Assert.Equal(NpcSleepStateKind.Sleeping, worker.State);
        Assert.True(worker.IsAsleep);
        Assert.True(worker.PlannedWakeAt > 1);

        sim.AdvanceTo(14 * 3600);
        Assert.Equal(NpcSleepStateKind.Awake, worker.State);
        Assert.True(worker.Energy01 > 0.9f);
    }

    [Fact]
    public void Simulation_FatiguedNpcFallsAsleepOutsideWindow()
    {
        NpcSleepSimulation sim = new(WorldSeed, PlaceSeed, "station", 12 * 3600);
        NpcSleepRecord worker = sim.Register("worker", "Работник", SleepRole.Worker, energy01: 0.2f);
        sim.AdvanceTo(12 * 3600 + 10);
        Assert.True(worker.IsAsleep);
    }

    [Fact]
    public void Simulation_ForceSleep_AndWake_SetsWakingThenWoken()
    {
        NpcSleepSimulation sim = CreateSim();
        NpcSleepRecord record = sim.Register("p", "Пассажир", SleepRole.Passenger, energy01: 0.7f);
        Assert.True(sim.ForceSleep("p", 3600));
        Assert.Equal(NpcSleepStateKind.Sleeping, record.State);
        WakeResult result = sim.Wake(new WakeRequest { NpcId = "p", Method = WakeMethod.Interactive, GameSecond = sim.GameSecond });
        Assert.Equal(WakeOutcome.Woken, result.Outcome);
        Assert.Equal(NpcSleepStateKind.Waking, record.State);
        sim.AdvanceTo(sim.GameSecond + 3);
        Assert.Equal(NpcSleepStateKind.Woken, record.State);
        sim.AdvanceTo(sim.GameSecond + 25);
        Assert.Equal(NpcSleepStateKind.Awake, record.State);
    }

    [Fact]
    public void Simulation_WokenNpcStaysAwakeDuringGrace_ThenResleepsInWindow()
    {
        NpcSleepSimulation sim = new(WorldSeed, PlaceSeed, "station", 23 * 3600 + 20 * 60);
        NpcSleepRecord record = sim.Register("p", "Пассажир", SleepRole.Passenger, energy01: 0.7f);
        sim.ForceSleep("p", 3600);
        WakeResult result = sim.Wake(new WakeRequest { NpcId = "p", Method = WakeMethod.Interactive, GameSecond = sim.GameSecond });
        Assert.Equal(WakeOutcome.Woken, result.Outcome);
        Assert.False(record.IsAsleep);
        sim.AdvanceTo(sim.GameSecond + 60);
        Assert.False(record.IsAsleep);
        sim.AdvanceTo(sim.GameSecond + 300);
        Assert.True(record.IsAsleep);
    }

    [Fact]
    public void Simulation_WakeUnknownNpc_ReturnsNotSleeping()
    {
        NpcSleepSimulation sim = CreateSim();
        WakeResult result = sim.Wake(new WakeRequest { NpcId = "ghost", Method = WakeMethod.Interactive, GameSecond = sim.GameSecond });
        Assert.Equal(WakeOutcome.NotSleeping, result.Outcome);
    }

    [Fact]
    public void Simulation_WakeAwakeNpc_ReturnsNotSleeping()
    {
        NpcSleepSimulation sim = CreateSim();
        sim.Register("p", "Пассажир", SleepRole.Passenger, energy01: 0.8f);
        WakeResult result = sim.Wake(new WakeRequest { NpcId = "p", Method = WakeMethod.Interactive, GameSecond = sim.GameSecond });
        Assert.Equal(WakeOutcome.NotSleeping, result.Outcome);
    }

    [Fact]
    public void Simulation_GrumpyWake_HasConsequencesWithoutAggression()
    {
        NpcSleepSimulation sim = CreateSim();
        NpcSleepRecord record = sim.Register("sleeper", "Спящий", SleepRole.Passenger, energy01: 0.7f);
        sim.ForceSleep("sleeper", 3600);
        WakeResult result = sim.Wake(new WakeRequest
        {
            NpcId = "sleeper",
            Method = WakeMethod.MicrophoneShout,
            GameSecond = sim.GameSecond,
            Volume01 = 0.8f,
            DurationSeconds = 0.6f,
        });
        Assert.True(result.Outcome is WakeOutcome.Woken or WakeOutcome.GrumpyWoken);
        Assert.Equal(NpcMood.Wary, result.Mood);
        Assert.NotEqual(NpcMood.Angry, result.Mood);
        Assert.True(result.GrumpinessDelta01 > 0.0f);
        Assert.True(result.GrumpinessAfter01 > result.GrumpinessDelta01 - 0.001f);
        Assert.True(result.RelationDelta < 0);
        Assert.InRange(result.PricePenaltyPermille, 0, WakeService.MaxPricePenaltyPermille);
        Assert.InRange(result.ServiceQualityPenaltyPermille, 0, WakeService.MaxServicePenaltyPermille);
        Assert.True(result.PricePenaltyPermille > 0);
        Assert.True(result.ServiceQualityPenaltyPermille > 0);
        Assert.False(string.IsNullOrWhiteSpace(result.MainLine));
        Assert.NotNull(result.Tts);
        Assert.NotNull(result.Markov);
        Assert.NotNull(result.DiaryEntry);
        Assert.NotNull(result.Media);
        sim.AdvanceTo(sim.GameSecond + 3);
        Assert.Equal(NpcSleepStateKind.Grumpy, record.State);
    }

    [Fact]
    public void Simulation_ShoveAndSiren_AreMoreGrumpyThanInteractive()
    {
        NpcSleepRecord baseline = MakeSleepingRecord();
        WakeResult gentle = WakeService.Evaluate(baseline, new WakeRequest { NpcId = "sleeper", Method = WakeMethod.Interactive, GameSecond = 100 }, 1, 2);
        WakeResult shove = WakeService.Evaluate(baseline, new WakeRequest { NpcId = "sleeper", Method = WakeMethod.Shove, GameSecond = 100 }, 1, 2);
        WakeResult siren = WakeService.Evaluate(baseline, new WakeRequest { NpcId = "sleeper", Method = WakeMethod.Siren, GameSecond = 100 }, 1, 2);
        Assert.True(shove.GrumpinessDelta01 > gentle.GrumpinessDelta01);
        Assert.True(siren.GrumpinessDelta01 > shove.GrumpinessDelta01);
        Assert.Equal(WakeOutcome.GrumpyWoken, siren.Outcome);
    }

    [Fact]
    public void Wake_MicrophoneTooQuiet_ReturnsTooQuietAndKeepsSleeping()
    {
        NpcSleepRecord record = MakeSleepingRecord();
        WakeResult quiet = WakeService.Evaluate(record, new WakeRequest { NpcId = "sleeper", Method = WakeMethod.MicrophoneShout, GameSecond = 100, Volume01 = 0.2f, DurationSeconds = 1.0f }, 1, 2);
        WakeResult shortShout = WakeService.Evaluate(record, new WakeRequest { NpcId = "sleeper", Method = WakeMethod.MicrophoneShout, GameSecond = 100, Volume01 = 0.8f, DurationSeconds = 0.1f }, 1, 2);
        Assert.Equal(WakeOutcome.TooQuiet, quiet.Outcome);
        Assert.Equal(WakeOutcome.TooQuiet, shortShout.Outcome);
        Assert.Equal(0.0f, quiet.GrumpinessDelta01);
        WakeService.Apply(record, quiet);
        Assert.Equal(NpcSleepStateKind.Sleeping, record.State);
        Assert.Equal(0.0f, record.Grumpiness01);
    }

    [Fact]
    public void Wake_InvalidMethod_ReturnsInvalid()
    {
        NpcSleepRecord record = MakeSleepingRecord();
        WakeResult result = WakeService.Evaluate(record, new WakeRequest { NpcId = "sleeper", Method = (WakeMethod)99, GameSecond = 100 }, 1, 2);
        Assert.Equal(WakeOutcome.Invalid, result.Outcome);
    }

    [Fact]
    public void Wake_Cooldown_PreventsImmediateSecondWake()
    {
        NpcSleepSimulation sim = CreateSim();
        sim.Register("p", "Пассажир", SleepRole.Passenger, energy01: 0.7f);
        sim.ForceSleep("p", 3600);
        WakeResult first = sim.Wake(new WakeRequest { NpcId = "p", Method = WakeMethod.Interactive, GameSecond = sim.GameSecond });
        Assert.Equal(WakeOutcome.Woken, first.Outcome);
        Assert.Equal(WakeService.WakeCooldownSeconds, first.CooldownSeconds);
        sim.ForceSleep("p", 3600);
        WakeResult second = sim.Wake(new WakeRequest { NpcId = "p", Method = WakeMethod.Interactive, GameSecond = sim.GameSecond });
        Assert.Equal(WakeOutcome.Cooldown, second.Outcome);
        Assert.InRange(second.CooldownSeconds, 1, WakeService.WakeCooldownSeconds);
    }

    [Fact]
    public void Wake_Refused_IsDeterministicAndSetsRefusalCooldown()
    {
        bool found = false;
        for (long slot = 0; slot < 400 && !found; slot++)
        {
            NpcSleepRecord record = MakeSleepingRecord(energy: 0.1f, slot: slot);
            WakeResult result = WakeService.Evaluate(record, new WakeRequest { NpcId = "sleeper", Method = WakeMethod.Interactive, GameSecond = 100 }, 777, 888);
            if (result.Outcome == WakeOutcome.Refused)
            {
                found = true;
                Assert.Equal(WakeService.RefusalCooldownSeconds, result.CooldownSeconds);
                Assert.False(string.IsNullOrWhiteSpace(result.MainLine));
                WakeService.Apply(record, result);
                Assert.Equal(1, record.RefusalCount);
                Assert.Equal(112, record.CooldownUntilSecond);
                Assert.Equal(NpcSleepStateKind.Sleeping, record.State);
            }
        }

        Assert.True(found);
    }

    [Fact]
    public void Wake_LimitReached_ReturnsLimitReached()
    {
        NpcSleepSimulation sim = CreateSim();
        NpcSleepRecord record = sim.Register("p", "Пассажир", SleepRole.Passenger, energy01: 0.7f);
        record.WakeDayIndex = NpcSleepSchedule.DayIndex(sim.GameSecond);
        record.WakesToday = WakeService.MaxWakesPerDay;
        sim.ForceSleep("p", 3600);
        WakeResult result = sim.Wake(new WakeRequest { NpcId = "p", Method = WakeMethod.Interactive, GameSecond = sim.GameSecond });
        Assert.Equal(WakeOutcome.LimitReached, result.Outcome);
        Assert.True(record.IsAsleep);
    }

    [Fact]
    public void Wake_RepeatWithinWindow_AddsGrumpiness()
    {
        NpcSleepRecord fresh = MakeSleepingRecord();
        NpcSleepRecord recent = MakeSleepingRecord();
        recent.LastWakeSecond = 50;
        WakeResult first = WakeService.Evaluate(fresh, new WakeRequest { NpcId = "sleeper", Method = WakeMethod.LoudNoise, GameSecond = 100 }, 1, 2);
        WakeResult repeat = WakeService.Evaluate(recent, new WakeRequest { NpcId = "sleeper", Method = WakeMethod.LoudNoise, GameSecond = 100 }, 1, 2);
        Assert.True(repeat.GrumpinessDelta01 > first.GrumpinessDelta01);
    }

    [Fact]
    public void Simulation_NeighborChain_WakesSleepingNeighbor()
    {
        NpcSleepSimulation sim = new(WorldSeed, PlaceSeed, "station", 12 * 3600);
        NpcSleepRecord a = sim.Register("a", "Первый", SleepRole.Passenger, slot: 0, energy01: 0.7f, location: SleepLocationKind.Bench);
        NpcSleepRecord b = sim.Register("b", "Второй", SleepRole.Passenger, slot: 1, energy01: 0.7f, location: SleepLocationKind.Bench);
        sim.ForceSleep("a", 3600);
        sim.ForceSleep("b", 3600);
        WakeResult result = sim.Wake(new WakeRequest
        {
            NpcId = "a",
            Method = WakeMethod.MicrophoneShout,
            GameSecond = sim.GameSecond,
            Volume01 = 0.75f,
            DurationSeconds = 0.5f,
        });
        Assert.Single(result.NeighborsWoken);
        Assert.Equal("b", result.NeighborsWoken[0]);
        Assert.Single(result.NeighborLines);
        Assert.False(string.IsNullOrWhiteSpace(result.NeighborLines[0]));
        Assert.Equal(NpcSleepStateKind.Waking, b.State);
        Assert.NotNull(result.Achievement);
        Assert.Equal(NpcSleepContent.NeighborChainAchievementId, result.Achievement!.Id);
        _ = a;
    }

    [Fact]
    public void Simulation_InteractiveWake_DoesNotChain()
    {
        NpcSleepSimulation sim = new(WorldSeed, PlaceSeed, "station", 12 * 3600);
        sim.Register("a", "Первый", SleepRole.Passenger, slot: 0, energy01: 0.7f, location: SleepLocationKind.Bench);
        NpcSleepRecord b = sim.Register("b", "Второй", SleepRole.Passenger, slot: 1, energy01: 0.7f, location: SleepLocationKind.Bench);
        sim.ForceSleep("a", 3600);
        sim.ForceSleep("b", 3600);
        WakeResult result = sim.Wake(new WakeRequest { NpcId = "a", Method = WakeMethod.Interactive, GameSecond = sim.GameSecond });
        Assert.Empty(result.NeighborsWoken);
        Assert.True(b.IsAsleep);
    }

    [Fact]
    public void Simulation_SirenWakesGuardAndPet_AsData()
    {
        NpcSleepSimulation sim = new(WorldSeed, PlaceSeed, "station", 12 * 3600);
        sim.Register("worker", "Работник", SleepRole.Worker, slot: 0, energy01: 0.7f, location: SleepLocationKind.Post);
        sim.Register("guard", "Охранник", SleepRole.Guard, slot: 1, energy01: 0.7f, location: SleepLocationKind.Post);
        NpcSleepRecord pet = sim.Register("cat", "Кот", SleepRole.Pet, slot: 2, energy01: 0.7f, location: SleepLocationKind.Post);
        NpcSleepRecord guard = sim.GetSleepers().Count == 0 ? sim.Records[1] : sim.Records[1];
        sim.ForceSleep("worker", 3600);
        sim.ForceSleep("guard", 3600);
        sim.ForceSleep("cat", 3600);
        WakeResult result = sim.Wake(new WakeRequest { NpcId = "worker", Method = WakeMethod.Siren, GameSecond = sim.GameSecond });
        Assert.True(result.GuardNotified);
        Assert.True(result.PetReacted);
        Assert.Contains("guard", result.NeighborsWoken);
        Assert.Contains("cat", result.NeighborsWoken);
        Assert.Equal(2, result.NeighborLines.Count);
        Assert.False(pet.IsAsleep);
        Assert.False(guard.IsAsleep);
    }

    [Fact]
    public void Simulation_GrumpinessDecaysOverTime()
    {
        NpcSleepSimulation sim = CreateSim();
        NpcSleepRecord record = sim.Register("w", "Работник", SleepRole.Worker, energy01: 0.85f);
        sim.ForceSleep("w", 3600);
        WakeResult result = sim.Wake(new WakeRequest { NpcId = "w", Method = WakeMethod.Shove, GameSecond = sim.GameSecond });
        Assert.Equal(WakeOutcome.GrumpyWoken, result.Outcome);
        float before = record.Grumpiness01;
        sim.AdvanceTo(sim.GameSecond + 3600);
        Assert.True(record.Grumpiness01 < before);
        sim.AdvanceTo(sim.GameSecond + 8 * 3600);
        Assert.True(record.Grumpiness01 < before - 0.1f);
        Assert.Equal(GrumpinessBand.Calm, record.Band);
    }

    [Fact]
    public void Social_ApologyAndTreat_ReduceGrumpiness()
    {
        NpcSleepSimulation sim = CreateSim();
        NpcSleepRecord record = sim.Register("w", "Работник", SleepRole.Worker, energy01: 0.85f);
        sim.ForceSleep("w", 3600);
        sim.Wake(new WakeRequest { NpcId = "w", Method = WakeMethod.Shove, GameSecond = sim.GameSecond });
        sim.AdvanceTo(sim.GameSecond + 30);
        float before = record.Grumpiness01;
        SleepSocialResult apology = sim.Social("w", SleepSocialAction.Apology, sim.GameSecond);
        Assert.True(apology.Accepted);
        Assert.True(apology.GrumpinessAfter01 < before);
        Assert.True(apology.RelationDelta > 0);
        Assert.Equal(NpcSleepContent.ApologyAchievementId, apology.Achievement?.Id);
        Assert.False(string.IsNullOrWhiteSpace(apology.Line));

        // Угощение сильнее извинения при одинаковом стартовом недовольстве.
        NpcSleepRecord fresh = MakeSleepingRecord(grumpiness: 0.6f, second: 200);
        fresh.State = NpcSleepStateKind.Grumpy;
        SleepSocialResult ap = WakeService.EvaluateSocial(fresh, SleepSocialAction.Apology, 200, 1, 2);
        SleepSocialResult tr = WakeService.EvaluateSocial(fresh, SleepSocialAction.Treat, 200, 1, 2);
        Assert.True(ap.Accepted);
        Assert.True(tr.Accepted);
        Assert.True(tr.GrumpinessAfter01 < ap.GrumpinessAfter01);
    }

    [Fact]
    public void Social_LetSleep_ReturnsToSleepAfterDelay()
    {
        NpcSleepSimulation sim = CreateSim();
        NpcSleepRecord record = sim.Register("w", "Работник", SleepRole.Worker, energy01: 0.85f);
        sim.ForceSleep("w", 3600);
        sim.Wake(new WakeRequest { NpcId = "w", Method = WakeMethod.Shove, GameSecond = sim.GameSecond });
        sim.AdvanceTo(sim.GameSecond + 30);
        SleepSocialResult result = sim.Social("w", SleepSocialAction.LetSleep, sim.GameSecond);
        Assert.True(result.Accepted);
        Assert.Equal(NpcSleepStateKind.ReturningToSleep, record.State);
        sim.AdvanceTo(sim.GameSecond + NpcSleepSimulation.ReturningDelaySeconds);
        Assert.Equal(NpcSleepStateKind.Sleeping, record.State);
        Assert.True(record.PlannedWakeAt > sim.GameSecond + 600);
    }

    [Fact]
    public void Social_WhileAsleep_IsRejected()
    {
        NpcSleepSimulation sim = CreateSim();
        NpcSleepRecord record = sim.Register("w", "Работник", SleepRole.Worker, energy01: 0.7f);
        sim.ForceSleep("w", 3600);
        SleepSocialResult result = sim.Social("w", SleepSocialAction.Apology, sim.GameSecond);
        Assert.False(result.Accepted);
        Assert.Equal(NpcSleepStateKind.Sleeping, record.State);
        Assert.False(string.IsNullOrWhiteSpace(result.Line));
    }

    [Fact]
    public void Social_LetSleepDuringCooldown_IsRejected()
    {
        NpcSleepSimulation sim = CreateSim();
        sim.Register("w", "Работник", SleepRole.Worker, energy01: 0.85f);
        sim.ForceSleep("w", 3600);
        sim.Wake(new WakeRequest { NpcId = "w", Method = WakeMethod.Shove, GameSecond = sim.GameSecond });
        SleepSocialResult result = sim.Social("w", SleepSocialAction.LetSleep, sim.GameSecond);
        Assert.False(result.Accepted);
        Assert.InRange(result.CooldownSeconds, 1, int.MaxValue);
    }

    [Fact]
    public void Content_WakeLines_AreDeterministicAndNonEmpty()
    {
        foreach (WakeOutcome outcome in Enum.GetValues<WakeOutcome>())
        {
            string a = NpcSleepContent.WakeLine(SleepRole.Passenger, outcome, WakeMethod.Interactive, 1, 2, 3, 4, 500);
            string b = NpcSleepContent.WakeLine(SleepRole.Passenger, outcome, WakeMethod.Interactive, 1, 2, 3, 4, 500);
            Assert.Equal(a, b);
            Assert.False(string.IsNullOrWhiteSpace(a));
            Assert.False(string.IsNullOrWhiteSpace(NpcSleepContent.Toast(outcome, "Тест")));
        }
    }

    [Fact]
    public void Content_NeighborLines_RespectRole()
    {
        string pet = NpcSleepContent.NeighborLine(SleepRole.Pet, 1, 2, 3, 4, 5);
        string guard = NpcSleepContent.NeighborLine(SleepRole.Guard, 1, 2, 3, 4, 5);
        string worker = NpcSleepContent.NeighborLine(SleepRole.Worker, 1, 2, 3, 4, 5);
        Assert.False(string.IsNullOrWhiteSpace(pet));
        Assert.False(string.IsNullOrWhiteSpace(guard));
        Assert.False(string.IsNullOrWhiteSpace(worker));
        Assert.NotEqual(pet, guard);
    }

    [Fact]
    public void Content_Hooks_ContainToneAndAchievements()
    {
        SleepTtsHook sleepy = NpcSleepContent.TtsHookFor("npc", "М-м-м", grumpy: false, sleepy: true);
        SleepTtsHook grumpy = NpcSleepContent.TtsHookFor("npc", "Эй!", grumpy: true, sleepy: false);
        Assert.True(sleepy.PitchScale < 1.0f);
        Assert.True(sleepy.RateScale < 1.0f);
        Assert.True(grumpy.PitchScale > sleepy.PitchScale);
        Assert.Equal("npc_sleep", sleepy.Category);
        SleepMarkovHook markov = NpcSleepContent.MarkovHookFor(WakeOutcome.GrumpyWoken, WakeMethod.MicrophoneShout, 99);
        Assert.Equal("npc_sleep_wake", markov.ContextKey);
        Assert.Equal(1, markov.Tone);
        Assert.Equal(99UL, markov.Seed);
        Assert.Equal(4, NpcSleepContent.Achievements.Count);
        Assert.Equal(NpcSleepContent.ShoutWakeAchievementId, NpcSleepContent.AchievementFor(WakeOutcome.GrumpyWoken, WakeMethod.MicrophoneShout, false, 1)?.Id);
        Assert.Null(NpcSleepContent.AchievementFor(WakeOutcome.Refused, WakeMethod.Interactive, false, 1));
    }

    [Fact]
    public void Content_VisualState_CoversSleepAndWake()
    {
        NpcSleepSimulation sim = CreateSim();
        NpcSleepRecord record = sim.Register("p", "Пассажир", SleepRole.Passenger, slot: 2, energy01: 0.6f);
        sim.ForceSleep("p", 3600);
        SleepVisualState sleeping = NpcSleepContent.VisualFor(record, sim.Root, sim.PlaceSeed, sim.GameSecond);
        Assert.True(sleeping.IsLying);
        Assert.True(sleeping.ZzzVisible);
        Assert.Contains(sleeping.ZzzSymbol, new[] { "z", "Z", "Zz" });
        Assert.InRange(sleeping.ZzzPhase01, 0.0f, 1.0f);
        Assert.InRange(sleeping.SnoreAmplitude01, 0.0f, 1.0f);
        Assert.Equal("sleep_bench", sleeping.PoseId);

        record.State = NpcSleepStateKind.Grumpy;
        SleepVisualState grumpy = NpcSleepContent.VisualFor(record, sim.Root, sim.PlaceSeed, sim.GameSecond);
        Assert.False(grumpy.IsLying);
        Assert.False(grumpy.ZzzVisible);
        Assert.Equal(">_<", grumpy.MoodGlyph);
    }

    [Fact]
    public void Content_LodAndAnchor_FollowDistanceAndLowSpec()
    {
        SleepLodDecision near = NpcSleepContent.EvaluateLod(3.0f, lowSpec: false);
        SleepLodDecision mid = NpcSleepContent.EvaluateLod(32.0f, lowSpec: false);
        SleepLodDecision far = NpcSleepContent.EvaluateLod(100.0f, lowSpec: false);
        Assert.Equal(SleepLodLevel.Full, near.Level);
        Assert.True(near.ShouldStream);
        Assert.True(near.ShouldSimulate);
        Assert.Equal(SleepLodLevel.Cheap, mid.Level);
        Assert.True(mid.ShouldStream);
        Assert.False(mid.ShouldSimulate);
        Assert.Equal(SleepLodLevel.Culled, far.Level);
        Assert.False(far.ShouldStream);

        SleepLodDecision lowSpecNear = NpcSleepContent.EvaluateLod(6.0f, lowSpec: true);
        Assert.Equal(SleepLodLevel.Full, lowSpecNear.Level);
        SleepLodDecision lowSpecMid = NpcSleepContent.EvaluateLod(6.0f, lowSpec: false);
        Assert.Equal(SleepLodLevel.Full, lowSpecMid.Level);
        Assert.True(NpcSleepContent.EvaluateLod(30.0f, lowSpec: true).Level == SleepLodLevel.Culled);
        Assert.Equal(SleepLodLevel.Culled, NpcSleepContent.EvaluateLod(float.NaN, lowSpec: false).Level);
        Assert.Equal("station/s1/npc/sleeper/sleep", NpcSleepContent.AnchorPath("s1", "sleeper"));
        Assert.Equal("station/place/npc/npc/sleep", NpcSleepContent.AnchorPath("", ""));
    }

    [Fact]
    public void SaveState_RoundTrip_IsCamelCaseWithStringEnums()
    {
        NpcSleepSimulation sim = CreateSim();
        sim.Register("sleeper", "Спящий", SleepRole.Passenger, slot: 0, energy01: 0.5f, location: SleepLocationKind.Bench);
        sim.ForceSleep("sleeper", 3600);
        sim.Wake(new WakeRequest { NpcId = "sleeper", Method = WakeMethod.Shove, GameSecond = sim.GameSecond });
        NpcSleepSaveState snapshot = sim.Snapshot();
        string json = NpcSleepSaveState.ToJson(snapshot);
        Assert.Contains("\"schemaVersion\": 1", json);
        Assert.Contains("\"state\": \"Waking\"", json);
        Assert.Contains("\"role\": \"Passenger\"", json);
        NpcSleepSaveState parsed = NpcSleepSaveState.FromJson(json);
        Assert.Equal(snapshot.GameSecond, parsed.GameSecond);
        Assert.Single(parsed.Records);
        NpcSleepRecord restored = parsed.Records[0];
        Assert.Equal("sleeper", restored.NpcId);
        Assert.Equal(NpcSleepStateKind.Waking, restored.State);
        Assert.Equal(snapshot.Records[0].Grumpiness01, restored.Grumpiness01, 4);
        Assert.Equal(snapshot.Records[0].LastWokenAt, restored.LastWokenAt);
    }

    [Fact]
    public void SaveState_FromJson_RejectsBadDataAndSchema()
    {
        Assert.Throws<InvalidDataException>(() => NpcSleepSaveState.FromJson(""));
        Assert.Throws<InvalidDataException>(() => NpcSleepSaveState.FromJson("{broken"));
        Assert.Throws<InvalidDataException>(() => NpcSleepSaveState.FromJson("{\"schemaVersion\":2,\"records\":[]}"));
        Assert.False(NpcSleepSaveState.TryFromJson("not json", out _));
        Assert.False(NpcSleepSaveState.TryFromJson(null, out _));
        Assert.True(NpcSleepSaveState.TryFromJson("{\"schemaVersion\":1,\"gameSecond\":5,\"records\":[]}", out NpcSleepSaveState? state));
        Assert.NotNull(state);
        Assert.Equal(5, state!.GameSecond);
    }

    [Fact]
    public void SaveState_Normalize_FixesClampsDuplicatesAndLimits()
    {
        var state = new NpcSleepSaveState { GameSecond = 999999999999999999L };
        state.Records.Add(null!);
        state.Records.Add(new NpcSleepRecord { NpcId = "  ", Role = (SleepRole)77 });
        state.Records.Add(new NpcSleepRecord
        {
            NpcId = "b",
            DisplayName = "  Имя  ",
            Role = (SleepRole)77,
            Location = (SleepLocationKind)77,
            State = (NpcSleepStateKind)77,
            Energy01 = float.NaN,
            Grumpiness01 = 5.0f,
            WakeCount = -10,
            LastMethod = (WakeMethod)77,
            LastLine = new string('x', 500),
        });
        state.Records.Add(new NpcSleepRecord { NpcId = "b", DisplayName = "Дубль" });
        state.Records.Add(new NpcSleepRecord { NpcId = "a" });
        for (int i = 0; i < 300; i++)
        {
            state.Records.Add(new NpcSleepRecord { NpcId = "n" + i.ToString("000") });
        }

        state.Normalize();
        Assert.Equal(NpcSleepSaveState.CurrentSchemaVersion, state.SchemaVersion);
        Assert.InRange(state.GameSecond, -1_000_000_000_000L, 1_000_000_000_000L);
        Assert.Equal(NpcSleepSaveState.MaxRecords, state.Records.Count);
        Assert.Equal("a", state.Records[0].NpcId); // сортировка по id
        NpcSleepRecord b = state.Records.Find(r => r.NpcId == "b")!;
        Assert.Equal("Имя", b.DisplayName);
        Assert.Equal(SleepRole.Worker, b.Role);
        Assert.Equal(SleepLocationKind.Quarters, b.Location);
        Assert.Equal(NpcSleepStateKind.Awake, b.State);
        Assert.Equal(0.0f, b.Energy01);
        Assert.Equal(1.0f, b.Grumpiness01);
        Assert.Equal(0, b.WakeCount);
        Assert.Equal(WakeMethod.Interactive, b.LastMethod);
        Assert.Equal(NpcSleepRecord.MaxLineLength, b.LastLine.Length);
        Assert.Single(state.Records.FindAll(r => r.NpcId == "b"));
    }

    [Fact]
    public void Simulation_Restore_ContinuesFromSnapshot()
    {
        NpcSleepSimulation original = CreateSim();
        original.Register("sleeper", "Спящий", SleepRole.Passenger, slot: 0, energy01: 0.7f);
        original.ForceSleep("sleeper", 3600);
        original.Wake(new WakeRequest { NpcId = "sleeper", Method = WakeMethod.Shove, GameSecond = original.GameSecond });
        original.AdvanceTo(original.GameSecond + 10);
        NpcSleepSaveState snapshot = NpcSleepSaveState.FromJson(NpcSleepSaveState.ToJson(original.Snapshot()));

        NpcSleepSimulation restored = new(WorldSeed, PlaceSeed, "Тихая Пристань");
        restored.Restore(snapshot);
        Assert.Equal(original.GameSecond, restored.GameSecond);
        Assert.True(restored.TryGet("sleeper", out NpcSleepRecord? record));
        Assert.Equal(original.Records[0].Grumpiness01, record!.Grumpiness01, 4);
        restored.AdvanceTo(restored.GameSecond + 3600);
        original.AdvanceTo(original.GameSecond + 3600);
        Assert.Equal(original.Records[0].State, restored.Records[0].State);
        Assert.Equal(original.Records[0].Grumpiness01, restored.Records[0].Grumpiness01, 4);
    }

    [Fact]
    public void Simulation_FullRun_IsDeterministic()
    {
        string Run()
        {
            NpcSleepSimulation sim = new(WorldSeed, PlaceSeed, "station", 23 * 3600 + 20 * 60);
            sim.Register("sleeper", "Спящий", SleepRole.Passenger, slot: 0, energy01: 0.35f, location: SleepLocationKind.Bench);
            sim.Register("guard", "Охранник", SleepRole.Guard, slot: 1, energy01: 0.5f, location: SleepLocationKind.Bench);
            sim.ForceSleep("sleeper", 3 * 3600);
            sim.ForceSleep("guard", 3 * 3600);
            sim.AdvanceTo(sim.GameSecond + 5);
            sim.Wake(new WakeRequest { NpcId = "sleeper", Method = WakeMethod.MicrophoneShout, GameSecond = sim.GameSecond, Volume01 = 0.8f, DurationSeconds = 0.5f });
            sim.AdvanceTo(sim.GameSecond + 30);
            sim.Social("sleeper", SleepSocialAction.Apology, sim.GameSecond);
            sim.AdvanceTo(sim.GameSecond + 600);
            return NpcSleepSaveState.ToJson(sim.Snapshot());
        }

        Assert.Equal(Run(), Run());
    }

    [Fact]
    public void Settings_DefaultsArePrivateByDefault()
    {
        var settings = new NpcSleepSettings();
        Assert.False(settings.MicrophoneEnabled);
        Assert.True(settings.FallbackShoutEnabled);
        Assert.Equal("Default", settings.MicrophoneDevice);
        Assert.Equal(NpcSleepSettings.CurrentSchemaVersion, settings.SchemaVersion);
        Assert.InRange(settings.Shout.MinShoutLevel01, 0.05f, 0.95f);
    }

    [Fact]
    public void Settings_JsonRoundTripAndInvalidData()
    {
        var settings = new NpcSleepSettings { MicrophoneEnabled = true, MicrophoneDevice = "  USB Mic  " };
        settings.Shout.MinShoutLevel01 = 0.42f;
        string json = settings.ToJson();
        Assert.Contains("\"microphoneEnabled\": true", json);
        Assert.Contains("\"minShoutLevel01\": 0.42", json);
        Assert.True(NpcSleepSettings.TryFromJson(json, out NpcSleepSettings? parsed));
        Assert.True(parsed!.MicrophoneEnabled);
        Assert.Equal("USB Mic", parsed.MicrophoneDevice);
        Assert.Equal(0.42f, parsed.Shout.MinShoutLevel01, 3);
        Assert.False(NpcSleepSettings.TryFromJson("{bad", out _));
        Assert.False(NpcSleepSettings.TryFromJson("{\"schemaVersion\":9}", out _));
        Assert.True(NpcSleepSettings.TryFromJson("{\"schemaVersion\":1,\"shout\":null,\"microphoneDevice\":\"\"}", out NpcSleepSettings? normalized));
        Assert.NotNull(normalized);
        Assert.NotNull(normalized!.Shout);
        Assert.Equal("Default", normalized.MicrophoneDevice);
        var fixedSettings = new NpcSleepSettings { Shout = null!, MicrophoneDevice = "  ", SchemaVersion = 99 };
        fixedSettings.Normalize();
        Assert.NotNull(fixedSettings.Shout);
        Assert.Equal("Default", fixedSettings.MicrophoneDevice);
        Assert.Equal(1, fixedSettings.SchemaVersion);
    }
}
