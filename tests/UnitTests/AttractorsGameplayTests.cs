using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using DarkSpace.Core.Attractors;
using DarkSpace.Core.Rewards;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты гейта Архитектора, спидраннерского контура, креатива, состояния/JSON и необязательных ачивок.</summary>
public sealed class AttractorsGameplayTests
{
    private const ulong Seed = 0x51A7UL;

    private static ArchitectProgress Licensed(int level, long points = 100000) => new()
    {
        DevelopmentLevel = level,
        HasArchitectLicense = true,
        ResearchPoints = points,
    };

    [Theory]
    [InlineData(-1, 1)]
    [InlineData(-16, 1)]
    [InlineData(-17, 3)]
    [InlineData(-64, 3)]
    [InlineData(-65, 5)]
    [InlineData(-128, 5)]
    [InlineData(-129, 7)]
    [InlineData(-192, 7)]
    [InlineData(-193, 10)]
    [InlineData(-256, 10)]
    public void Gate_RequiredLevel_MatchesDepthBands(int signedIndex, int expectedLevel)
    {
        Assert.Equal(expectedLevel, ArchitectGate.RequiredLevel(signedIndex));
        Assert.Equal(expectedLevel, ArchitectGenerator(signedIndex).MinArchitectLevel);
        Assert.False(string.IsNullOrWhiteSpace(ArchitectGate.RequiredTech(signedIndex)));
    }

    [Fact]
    public void Gate_EntryCostGrowsWithDepth()
    {
        Assert.Equal(110, ArchitectGate.EntryCostCredits(-1));
        Assert.Equal(2660, ArchitectGate.EntryCostCredits(-256));
        Assert.True(ArchitectGate.EntryCostCredits(-10) > ArchitectGate.EntryCostCredits(-1));
    }

    [Fact]
    public void Gate_MaxDepth_ByArchitectLevel()
    {
        Assert.Equal(0, ArchitectGate.MaxDepthSigned(0));
        Assert.Equal(-16, ArchitectGate.MaxDepthSigned(1));
        Assert.Equal(-16, ArchitectGate.MaxDepthSigned(2));
        Assert.Equal(-64, ArchitectGate.MaxDepthSigned(3));
        Assert.Equal(-128, ArchitectGate.MaxDepthSigned(5));
        Assert.Equal(-192, ArchitectGate.MaxDepthSigned(7));
        Assert.Equal(-256, ArchitectGate.MaxDepthSigned(10));
        Assert.Equal(-256, ArchitectGate.MaxDepthSigned(99));
        Assert.Equal(0, ArchitectGate.MaxDepthSigned(-5));
    }

    [Fact]
    public void Gate_DeniesWithoutLicense()
    {
        ArchitectGateResult result = ArchitectGate.Evaluate(new ArchitectProgress { DevelopmentLevel = 10, ResearchPoints = 999999 }, -1);
        Assert.False(result.Allowed);
        Assert.Equal(AttractorGateDenialReason.ArchitectLicenseMissing, result.Reason);
        Assert.Contains("ОТКАЗ", result.Message);
        Assert.False(result.IsCreativeOverride);
        Assert.Equal(1, result.RequiredLevel);
        Assert.Equal(110, result.EntryCostCredits);
    }

    [Fact]
    public void Gate_DeniesAtZeroDevelopmentLevel()
    {
        ArchitectGateResult result = ArchitectGate.Evaluate(Licensed(0), -1);
        Assert.False(result.Allowed);
        Assert.Equal(AttractorGateDenialReason.ArchitectLevelTooLow, result.Reason);
        Assert.Contains("ОТКАЗ", result.Message);
    }

    [Fact]
    public void Gate_DeniesWhenDepthLocked()
    {
        ArchitectGateResult result = ArchitectGate.Evaluate(Licensed(1), -17);
        Assert.False(result.Allowed);
        Assert.Equal(AttractorGateDenialReason.DepthLocked, result.Reason);
        Assert.Equal(3, result.RequiredLevel);
        Assert.Equal(-16, result.MaxDepthSigned);
        Assert.Contains("глубина -17", result.Message);
    }

    [Fact]
    public void Gate_DeniesWhenResearchPointsInsufficient()
    {
        ArchitectGateResult result = ArchitectGate.Evaluate(Licensed(1, 109), -1);
        Assert.False(result.Allowed);
        Assert.Equal(AttractorGateDenialReason.ResearchPointsInsufficient, result.Reason);
        Assert.Equal(110, result.EntryCostCredits);
        Assert.Contains("110", result.Message);
    }

    [Fact]
    public void Gate_AllowsWithSufficientLevelLicenseAndPoints()
    {
        ArchitectGateResult result = ArchitectGate.Evaluate(Licensed(10, 2660), -256);
        Assert.True(result.Allowed);
        Assert.Equal(AttractorGateDenialReason.None, result.Reason);
        Assert.Equal(10, result.RequiredLevel);
        Assert.Equal(2660, result.EntryCostCredits);
        Assert.Equal(-256, result.MaxDepthSigned);
        Assert.Contains("ДОПУСК", result.Message);
        Assert.Equal(ArchitectGate.HardcoreWarning, result.Warning);
        Assert.True(result.IsHardcoreOnly);
        Assert.False(result.IsCreativeOverride);
    }

    [Fact]
    public void Gate_CreativeBypassesGateWithChaosWarning()
    {
        ArchitectGateResult result = ArchitectGate.Evaluate(new ArchitectProgress(), -256, creativeMode: true);
        Assert.True(result.Allowed);
        Assert.Equal(AttractorGateDenialReason.None, result.Reason);
        Assert.True(result.IsCreativeOverride);
        Assert.False(result.IsHardcoreOnly);
        Assert.Equal(ArchitectGate.CreativeWarning, result.Warning);
        Assert.Contains("креатив", result.Message);
        Assert.True(AttractorCreativePolicy.SaveSafe);
        Assert.False(AttractorCreativePolicy.CountsForRecords);
        Assert.False(AttractorCreativePolicy.CountsForAchievements);
        Assert.True(AttractorCreativePolicy.BypassesArchitectGate);
    }

    [Fact]
    public void Gate_InvalidIndexDenied()
    {
        ArchitectGateResult zero = ArchitectGate.Evaluate(Licensed(10), 0);
        Assert.False(zero.Allowed);
        Assert.Equal(AttractorGateDenialReason.InvalidIndex, zero.Reason);
        Assert.Contains("ОТКАЗ", zero.Message);
        ArchitectGateResult below = ArchitectGate.Evaluate(Licensed(10), -257);
        Assert.False(below.Allowed);
        Assert.Equal(AttractorGateDenialReason.InvalidIndex, below.Reason);
    }

    [Fact]
    public void Gate_CreativeStillRejectsInvalidIndex()
    {
        ArchitectGateResult result = ArchitectGate.Evaluate(new ArchitectProgress(), -999, creativeMode: true);
        Assert.False(result.Allowed);
        Assert.Equal(AttractorGateDenialReason.InvalidIndex, result.Reason);
    }

    [Fact]
    public void Progress_Clamped_LimitsAllFields()
    {
        ArchitectProgress progress = new()
        {
            DevelopmentLevel = 99,
            HasArchitectLicense = true,
            ResearchPoints = -50,
            ClearedAttractors = 999,
            DeepestDepth = -999,
        };
        ArchitectProgress clamped = progress.Clamped();
        Assert.Equal(10, clamped.DevelopmentLevel);
        Assert.True(clamped.HasArchitectLicense);
        Assert.Equal(0, clamped.ResearchPoints);
        Assert.Equal(256, clamped.ClearedAttractors);
        Assert.Equal(-256, clamped.DeepestDepth);

        var target = new ArchitectProgress();
        target.CopyFrom(new ArchitectProgress { DevelopmentLevel = -3, ResearchPoints = 12, ClearedAttractors = 2, DeepestDepth = 5 });
        Assert.Equal(0, target.DevelopmentLevel);
        Assert.Equal(12, target.ResearchPoints);
        Assert.Equal(0, target.DeepestDepth);
        Assert.Throws<ArgumentNullException>(() => target.CopyFrom(null!));
    }

    [Fact]
    public void RouteEstimate_ReflectsGateAndRisk()
    {
        AttractorNode node = AttractorGenerator.Generate(Seed, -200);
        AttractorTravelEstimate denied = AttractorRouteEstimator.Estimate(node, new ArchitectProgress());
        Assert.False(denied.Allowed);
        Assert.InRange(denied.Risk, 0.0, 0.99);
        Assert.True(denied.Jumps >= 1);
        Assert.True(denied.EtaSeconds > 0);
        Assert.Equal(ArchitectGate.HardcoreWarning, denied.Warning);

        AttractorTravelEstimate creative = AttractorRouteEstimator.Estimate(node, new ArchitectProgress(), creativeMode: true);
        Assert.True(creative.Allowed);
        Assert.Equal(ArchitectGate.CreativeWarning, creative.Warning);
        Assert.True(creative.Risk <= denied.Risk);
    }

    [Fact]
    public void SpeedrunRules_AcceptOnlyCompletedHardcoreRuns()
    {
        var run = new AttractorRunResult { SignedIndex = -10, ElapsedSeconds = 42.5, Deaths = 0, DepthReached = -10, LootCredits = 100, IsCompleted = true };
        AttractorRunOutcome outcome = AttractorSpeedrunRules.Evaluate(run);
        Assert.True(outcome.Accepted);
        Assert.True(outcome.CountsForRecords);
        Assert.True(outcome.CountsForAchievements);
        Assert.Contains("ХАРДКОР-ЗАХОД ПРИНЯТ", outcome.Message);
        Assert.Contains("без смертей", outcome.Message);
        Assert.NotEmpty(AttractorSpeedrunRules.Modifiers);
    }

    [Fact]
    public void SpeedrunRules_RejectIncompleteInvalidAndCreativeForRecords()
    {
        AttractorRunOutcome incomplete = AttractorSpeedrunRules.Evaluate(new AttractorRunResult { SignedIndex = -1, ElapsedSeconds = 10, IsCompleted = false });
        Assert.False(incomplete.Accepted);
        Assert.False(incomplete.CountsForRecords);

        AttractorRunOutcome badIndex = AttractorSpeedrunRules.Evaluate(new AttractorRunResult { SignedIndex = 0, ElapsedSeconds = 10, IsCompleted = true });
        Assert.False(badIndex.Accepted);
        Assert.Contains("индекс", badIndex.Message);

        AttractorRunOutcome badTime = AttractorSpeedrunRules.Evaluate(new AttractorRunResult { SignedIndex = -1, ElapsedSeconds = 0, IsCompleted = true });
        Assert.False(badTime.Accepted);

        AttractorRunOutcome nanTime = AttractorSpeedrunRules.Evaluate(new AttractorRunResult { SignedIndex = -1, ElapsedSeconds = double.NaN, IsCompleted = true });
        Assert.False(nanTime.Accepted);

        AttractorRunOutcome negativeDeaths = AttractorSpeedrunRules.Evaluate(new AttractorRunResult { SignedIndex = -1, ElapsedSeconds = 10, Deaths = -1, IsCompleted = true });
        Assert.False(negativeDeaths.Accepted);

        AttractorRunOutcome creative = AttractorSpeedrunRules.Evaluate(new AttractorRunResult
        {
            SignedIndex = -1,
            ElapsedSeconds = 10,
            IsCompleted = true,
            Mode = AttractorMode.Creative,
        });
        Assert.True(creative.Accepted);
        Assert.False(creative.CountsForRecords);
        Assert.False(creative.CountsForAchievements);
        Assert.Contains("КРЕАТИВ", creative.Message);
    }

    [Fact]
    public void RunResult_Clamped_NormalizesFields()
    {
        AttractorRunResult clamped = new AttractorRunResult
        {
            SignedIndex = -900,
            ElapsedSeconds = double.PositiveInfinity,
            Deaths = -7,
            DepthReached = -999,
            LootCredits = -100,
            AnomaliesCleared = -2,
            Mode = (AttractorMode)55,
            IsCompleted = true,
        }.Clamped();
        Assert.Equal(-256, clamped.SignedIndex);
        Assert.Equal(0.0, clamped.ElapsedSeconds);
        Assert.Equal(0, clamped.Deaths);
        Assert.Equal(-256, clamped.DepthReached);
        Assert.Equal(0, clamped.LootCredits);
        Assert.Equal(0, clamped.AnomaliesCleared);
        Assert.Equal(AttractorMode.Hardcore, clamped.Mode);
        Assert.True(clamped.IsNoDeath);
    }

    [Fact]
    public void CreativeChaos_IsDeterministicAndReportsSaveSafety()
    {
        CreativeChaosSample a = AttractorCreativeChaos.Sample(Seed, -42, 3);
        CreativeChaosSample b = AttractorCreativeChaos.Sample(Seed, -42, 3);
        Assert.Equal(a, b);
        Assert.True(a.IsSafeForSaves);
        Assert.InRange(a.Severity, 0, 3);
        Assert.InRange(a.GlitchCode, 0, 99999);
        Assert.False(string.IsNullOrWhiteSpace(a.Title));
        Assert.False(string.IsNullOrWhiteSpace(a.Description));
        Assert.False(string.IsNullOrWhiteSpace(a.Effect));
        Assert.False(string.IsNullOrWhiteSpace(a.Warning));

        CreativeChaosSample otherStep = AttractorCreativeChaos.Sample(Seed, -42, 4);
        Assert.NotEqual(a, otherStep);
        CreativeChaosSample otherNode = AttractorCreativeChaos.Sample(Seed, -43, 3);
        Assert.NotEqual(a, otherNode);
    }

    [Fact]
    public void CreativeChaos_WarningLine_IncludesNodeAndGlitch()
    {
        AttractorNode node = AttractorGenerator.Generate(Seed, -1);
        string line = AttractorCreativeChaos.WarningLine(Seed, node, 0);
        Assert.False(string.IsNullOrWhiteSpace(line));
        Assert.Contains(":", line);
        Assert.True(AttractorCreativePolicy.IsActive(AttractorMode.Creative));
        Assert.False(AttractorCreativePolicy.IsActive(AttractorMode.Hardcore));
        Assert.Throws<ArgumentOutOfRangeException>(() => AttractorCreativeChaos.Sample(Seed, 1, 0));
    }

    [Fact]
    public void State_RecordVisit_And_Anomaly_AreBoundedAndDeduplicated()
    {
        var state = new AttractorSaveState { WorldSeed = Seed };
        Assert.True(state.RecordVisit(-5));
        Assert.True(state.RecordVisit(-5));
        Assert.True(state.RecordVisit(-100));
        Assert.False(state.RecordVisit(0));
        Assert.False(state.RecordVisit(-999));
        Assert.Equal(new[] { -5, -100 }, state.VisitedIndices.ToArray());
        Assert.Equal(-100, state.DeepestDepth);

        Assert.True(state.RecordDiscoveredAnomaly(AttractorAnomalyKind.GravityWell));
        Assert.False(state.RecordDiscoveredAnomaly(AttractorAnomalyKind.GravityWell));
        Assert.Single(state.DiscoveredAnomalyIds);
        Assert.Equal("gravity_well", state.DiscoveredAnomalyIds[0]);
    }

    [Fact]
    public void State_Json_RoundTrip_IsCultureInvariant()
    {
        var state = new AttractorSaveState { WorldSeed = Seed };
        state.SetArchitectProgress(new ArchitectProgress
        {
            DevelopmentLevel = 6,
            HasArchitectLicense = true,
            ResearchPoints = 12345,
            ClearedAttractors = 2,
            DeepestDepth = -65,
        });
        state.RecordVisit(-1);
        state.RecordVisit(-65);
        state.RecordDiscoveredAnomaly(AttractorAnomalyKind.SpacetimeKnot);
        state.Records.Add(new AttractorRecordData
        {
            SignedIndex = -1,
            BestTimeSeconds = 42.5,
            BestNoDeathSeconds = 42.5,
            BestDepth = -1,
            Attempts = 3,
            DeathsTotal = 1,
            LootCredits = 500,
            LastElapsedSeconds = 50.25,
            LastDeaths = 0,
            LastMode = AttractorMode.Hardcore,
        });
        state.TotalLootCredits = 500;
        state.UnlockedAchievementIds.Add("attr_first_negative");

        CultureInfo previous = Thread.CurrentThread.CurrentCulture;
        try
        {
            Thread.CurrentThread.CurrentCulture = new CultureInfo("ru-RU");
            string json = state.ToJson();
            Assert.Contains("\"schemaVersion\":1", json);
            Assert.Contains("42.5", json);
            Assert.DoesNotContain("42,5", json);
            AttractorSaveState restored = AttractorSaveState.FromJson(json);
            AttractorSaveState normalized = restored.Normalize(Seed, out AttractorStateReport report);
            Assert.Equal(6, normalized.ArchitectLevel);
            Assert.Equal(12345, normalized.ResearchPoints);
            Assert.Equal(-65, normalized.DeepestDepth);
            Assert.Equal(new[] { -1, -65 }, normalized.VisitedIndices.ToArray());
            Assert.Single(normalized.Records);
            Assert.Equal(42.5, normalized.Records[0].BestTimeSeconds);
            Assert.Equal(500, normalized.TotalLootCredits);
            Assert.Equal(state.ToJson(), normalized.ToJson());
            Assert.False(report.SchemaClamped);
            Assert.False(report.SeedMismatch);
            Assert.False(report.CountersClamped);
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = previous;
        }
    }

    [Fact]
    public void State_FromJson_RejectsBrokenAndFutureSchemas()
    {
        Assert.Throws<ArgumentNullException>(() => AttractorSaveState.FromJson(null!));
        Assert.Throws<InvalidDataException>(() => AttractorSaveState.FromJson(""));
        Assert.Throws<InvalidDataException>(() => AttractorSaveState.FromJson("   "));
        Assert.Throws<InvalidDataException>(() => AttractorSaveState.FromJson("{not json"));
        Assert.Throws<InvalidDataException>(() => AttractorSaveState.FromJson("null"));
        Assert.Throws<InvalidDataException>(() => AttractorSaveState.FromJson("{\"schemaVersion\":2}"));
        Assert.Throws<InvalidDataException>(() => AttractorSaveState.FromJson("[]"));
    }

    [Fact]
    public void State_TryFromJson_ReturnsFalseSafely()
    {
        Assert.False(AttractorSaveState.TryFromJson(null, out AttractorSaveState? state));
        Assert.Null(state);
        Assert.False(AttractorSaveState.TryFromJson("", out _));
        Assert.False(AttractorSaveState.TryFromJson("garbage", out _));
        Assert.False(AttractorSaveState.TryFromJson("{\"schemaVersion\":99}", out _));
        Assert.True(AttractorSaveState.TryFromJson("{\"schemaVersion\":0,\"architectLevel\":-4}", out AttractorSaveState? normalized));
        Assert.NotNull(normalized);
        Assert.Equal(1, normalized!.SchemaVersion);
        Assert.Equal(0, normalized.ArchitectLevel);
    }

    [Fact]
    public void State_Normalize_DropsBadDataClampsAndReports()
    {
        var dirty = new AttractorSaveState
        {
            SchemaVersion = 0,
            WorldSeed = 12345UL,
            Mode = (AttractorMode)77,
            ArchitectLevel = 99,
            ResearchPoints = -10,
            ClearedAttractors = 500,
            DeepestDepth = -999,
            TotalLootCredits = -5,
            CreativeStep = -3,
            VisitedIndices = new List<int> { 0, -5, -5, 37, -999, -256, 5, 300 },
            DiscoveredAnomalyIds = new List<string> { "gravity_well", "gravity_well", "unknown", null!, "echo_rift" },
            Records = new List<AttractorRecordData>
            {
                null!,
                new AttractorRecordData { SignedIndex = 0, Attempts = -1 },
                new AttractorRecordData { SignedIndex = -2, BestTimeSeconds = -10, BestNoDeathSeconds = 100, Attempts = 3, LastMode = (AttractorMode)9 },
                new AttractorRecordData { SignedIndex = -2, BestTimeSeconds = 1 },
                new AttractorRecordData { SignedIndex = -3, BestTimeSeconds = 12.5, BestDepth = -999, DeathsTotal = -1 },
            },
            UnlockedAchievementIds = new List<string> { "attr_first_negative", "attr_first_negative", "unknown", null! },
        };

        AttractorSaveState normalized = dirty.Normalize(Seed, out AttractorStateReport report);
        Assert.Equal(1, normalized.SchemaVersion);
        Assert.Equal(Seed, normalized.WorldSeed);
        Assert.Equal(AttractorMode.Hardcore, normalized.Mode);
        Assert.Equal(10, normalized.ArchitectLevel);
        Assert.Equal(0, normalized.ResearchPoints);
        Assert.Equal(256, normalized.ClearedAttractors);
        Assert.Equal(-256, normalized.DeepestDepth);
        Assert.Equal(0, normalized.TotalLootCredits);
        Assert.Equal(0, normalized.CreativeStep);
        Assert.Equal(new[] { -5, -37, -256 }, normalized.VisitedIndices.ToArray());
        Assert.Equal(new[] { "gravity_well", "echo_rift" }, normalized.DiscoveredAnomalyIds.ToArray());
        Assert.Equal(2, normalized.Records.Count);
        Assert.Equal(12.5, normalized.Records[0].BestTimeSeconds);
        Assert.Equal(-256, normalized.Records[0].BestDepth);
        Assert.Equal(0, normalized.Records[0].DeathsTotal);
        Assert.Equal(AttractorMode.Hardcore, normalized.Records[1].LastMode);
        Assert.True(normalized.Records[1].BestNoDeathSeconds <= normalized.Records[1].BestTimeSeconds);
        Assert.Equal(new[] { "attr_first_negative" }, normalized.UnlockedAchievementIds.ToArray());
        Assert.True(report.SchemaClamped);
        Assert.True(report.SeedMismatch);
        Assert.True(report.ModeSanitized);
        Assert.True(report.CountersClamped);
        Assert.True(report.DroppedVisited >= 2);
        Assert.True(report.DroppedAnomalies >= 1);
        Assert.True(report.DroppedRecords >= 2);
        Assert.True(report.DuplicatesRemoved >= 3);
    }

    [Fact]
    public void State_Normalize_IsIdempotent_AndClampedAliasesNormalize()
    {
        AttractorSaveState dirty = new()
        {
            SchemaVersion = 99,
            ArchitectLevel = -5,
            DeepestDepth = 5,
            Records = null!,
            VisitedIndices = null!,
            DiscoveredAnomalyIds = null!,
            UnlockedAchievementIds = null!,
        };
        AttractorSaveState once = dirty.Clamped();
        AttractorSaveState twice = once.Normalize(once.WorldSeed, out AttractorStateReport report);
        Assert.Equal(once.ToJson(), twice.ToJson());
        Assert.False(report.SchemaClamped);
        Assert.False(report.CountersClamped);
        Assert.Empty(once.VisitedIndices);
        Assert.Empty(once.Records);
        Assert.Empty(once.DiscoveredAnomalyIds);
        Assert.Empty(once.UnlockedAchievementIds);
    }

    [Fact]
    public void State_SubmitRun_UpdatesRecordAndUnlocksOptionalAchievements()
    {
        var state = new AttractorSaveState { WorldSeed = Seed };
        state.SetArchitectProgress(Licensed(10, 100000));
        var run = new AttractorRunResult
        {
            SignedIndex = -100,
            ElapsedSeconds = 90.0,
            Deaths = 0,
            DepthReached = -100,
            LootCredits = 5000,
            AnomaliesCleared = 3,
            IsCompleted = true,
        };
        AttractorRunSubmitResult submit = state.SubmitRun(run);
        Assert.True(submit.Outcome.Accepted);
        Assert.True(submit.NewBestTime);
        Assert.True(submit.NewBestNoDeath);
        Assert.NotNull(submit.Record);
        Assert.Equal(90.0, submit.Record!.BestTimeSeconds);
        Assert.Equal(90.0, submit.Record.BestNoDeathSeconds);
        Assert.Equal(-100, submit.Record.BestDepth);
        Assert.Equal(1, submit.Record.Attempts);
        Assert.Equal(5000, state.TotalLootCredits);
        Assert.Equal(1, state.ClearedAttractors);
        Assert.Contains(-100, state.VisitedIndices);
        Assert.Contains("attr_first_negative", submit.NewlyUnlockedAchievements);
        Assert.Contains("attr_depth_100", submit.NewlyUnlockedAchievements);
        Assert.Contains("attr_no_death", submit.NewlyUnlockedAchievements);
        Assert.Contains("attr_speedrun", submit.NewlyUnlockedAchievements);
        Assert.Contains("attr_loot_5000", submit.NewlyUnlockedAchievements);
        Assert.DoesNotContain("attr_depth_256", submit.NewlyUnlockedAchievements);

        AttractorRunSubmitResult slower = state.SubmitRun(new AttractorRunResult
        {
            SignedIndex = -100,
            ElapsedSeconds = 120.0,
            Deaths = 2,
            DepthReached = -99,
            IsCompleted = true,
        });
        Assert.True(slower.Outcome.Accepted);
        Assert.False(slower.NewBestTime);
        Assert.False(slower.NewBestNoDeath);
        Assert.Equal(90.0, slower.Record!.BestTimeSeconds);
        Assert.Equal(2, slower.Record.Attempts);
        Assert.Equal(2, slower.Record.DeathsTotal);
    }

    [Fact]
    public void State_SubmitRun_CreativeDoesNotMutateRecordsOrAchievements()
    {
        var state = new AttractorSaveState { WorldSeed = Seed };
        state.SetCreativeMode(true);
        Assert.Equal(AttractorMode.Creative, state.Mode);
        AttractorRunSubmitResult result = state.SubmitRun(new AttractorRunResult
        {
            SignedIndex = -256,
            ElapsedSeconds = 1.0,
            Deaths = 0,
            DepthReached = -256,
            LootCredits = 99999,
            IsCompleted = true,
            Mode = AttractorMode.Creative,
        });
        Assert.True(result.Outcome.Accepted);
        Assert.False(result.Outcome.CountsForRecords);
        Assert.Null(result.Record);
        Assert.Empty(state.Records);
        Assert.Empty(state.UnlockedAchievementIds);
        Assert.Equal(0, state.TotalLootCredits);
        Assert.Equal(0, state.DeepestDepth);
        Assert.True(AttractorCreativePolicy.SaveSafe);
        string json = state.ToJson();
        AttractorSaveState restored = AttractorSaveState.FromJson(json).Normalize(Seed, out _);
        Assert.Equal(AttractorMode.Creative, restored.Mode);
        state.SetCreativeMode(false);
        Assert.Equal(AttractorMode.Hardcore, state.Mode);
    }

    [Fact]
    public void State_SubmitRun_IncompleteRunIsIgnored()
    {
        var state = new AttractorSaveState { WorldSeed = Seed };
        AttractorRunSubmitResult result = state.SubmitRun(new AttractorRunResult { SignedIndex = -1, ElapsedSeconds = 5, IsCompleted = false });
        Assert.False(result.Outcome.Accepted);
        Assert.Empty(state.Records);
        Assert.Empty(state.VisitedIndices);
        Assert.Throws<ArgumentNullException>(() => state.SubmitRun(null!));
    }

    [Fact]
    public void Achievements_AreAllOptional_Valid_AndSeparateFromMainCatalog()
    {
        IReadOnlyList<AchievementDefinition> all = AttractorAchievementCatalog.All;
        Assert.Equal(AttractorAchievementCatalog.Count, all.Count);
        Assert.True(all.Count >= 6);
        Assert.All(all, d => Assert.True(d.IsOptional));
        Assert.All(all, d => Assert.False(d.CountsTowardPlatinum));
        Assert.All(all, d => Assert.Equal(AchievementCategory.Exploration, d.Category));
        Assert.Empty(AttractorAchievementCatalog.Validate());
        Assert.Equal(AchievementCatalog.All.Count, RewardCatalog.Count);
        Assert.True(AchievementCatalog.All.Count >= 80);
        Assert.Empty(RewardCatalog.Validate());
        Assert.Equal(AchievementCategory.Exploration, AttractorAchievementCatalog.Find("attr_first_negative")!.Category);
        Assert.Null(AttractorAchievementCatalog.Find("nope"));
        Assert.Null(AttractorAchievementCatalog.Find(null));
        Assert.Equal(6, AchievementText.Categories.Count);
        Assert.Equal(6, Enum.GetValues<AchievementCategory>().Length);
    }

    [Fact]
    public void Achievements_Evaluate_AllConditions()
    {
        var state = new AttractorSaveState { WorldSeed = Seed };
        Assert.All(AttractorAchievementCatalog.Evaluate(state), s => Assert.False(s.Unlocked));

        for (int i = 1; i <= 16; i++)
        {
            state.RecordVisit(-i);
        }

        for (int k = 0; k < 10; k++)
        {
            state.RecordDiscoveredAnomaly((AttractorAnomalyKind)k);
        }

        state.Records.Add(new AttractorRecordData
        {
            SignedIndex = -16,
            BestTimeSeconds = 60.0,
            BestNoDeathSeconds = 60.0,
            BestDepth = -16,
            Attempts = 1,
        });
        state.TotalLootCredits = 5000;

        IReadOnlyList<AttractorAchievementState> evaluated = AttractorAchievementCatalog.Evaluate(state);
        Assert.Equal(AttractorAchievementCatalog.Count, evaluated.Count);
        bool Unlocked(string id) => evaluated.Single(s => s.Id == id).Unlocked;
        Assert.True(Unlocked("attr_first_negative"));
        Assert.True(Unlocked("attr_expedition_16"));
        Assert.True(Unlocked("attr_anomalies_10"));
        Assert.True(Unlocked("attr_loot_5000"));
        Assert.True(Unlocked("attr_no_death"));
        Assert.True(Unlocked("attr_speedrun"));
        Assert.False(Unlocked("attr_depth_100"));
        Assert.False(Unlocked("attr_depth_256"));

        state.RecordVisit(-256);
        evaluated = AttractorAchievementCatalog.Evaluate(state);
        Assert.True(evaluated.Single(s => s.Id == "attr_depth_100").Unlocked);
        Assert.True(evaluated.Single(s => s.Id == "attr_depth_256").Unlocked);
        Assert.Equal(AttractorAchievementCatalog.Count, AttractorAchievementCatalog.UnlockedIds(state).Count);
    }

    [Fact]
    public void Platinum_Definition_IsMainArchitectAchievement()
    {
        AchievementDefinition platinum = PlatinumCompletion.PlatinumDefinition;
        Assert.Equal("Архитектор — получить все основные ачивки", platinum.Title);
        Assert.Equal("Архитектор — получить все основные ачивки", PlatinumCompletion.PlatinumTitle);
        Assert.Equal("architect_platinum", platinum.Id);
        Assert.False(platinum.IsOptional);
        Assert.True(platinum.CountsTowardPlatinum);
        var errors = new List<string>();
        Assert.True(platinum.Validate(errors));
        Assert.Empty(errors);
        Assert.Equal(43, PlatinumCompletion.RequiredDefinitions().Count);
    }

    [Fact]
    public void Platinum_RequiresAllMainAchievements_AndIgnoresAttractors()
    {
        string[] allMain = AchievementCatalog.All.Select(d => d.Id).ToArray();
        string[] allAttractors = AttractorAchievementCatalog.All.Select(d => d.Id).ToArray();

        PlatinumProgress withAllMain = PlatinumCompletion.Evaluate(allMain, AttractorAchievementCatalog.All);
        Assert.True(withAllMain.IsUnlocked);
        Assert.Equal(43, withAllMain.RequiredCount);
        Assert.Equal(43, withAllMain.UnlockedRequiredCount);
        Assert.Empty(withAllMain.MissingIds);
        Assert.Equal(
            AchievementCatalog.All.Count(d => !d.CountsTowardPlatinum) + AttractorAchievementCatalog.Count,
            withAllMain.OptionalIgnoredCount);
        Assert.True(PlatinumCompletion.IsComplete(allMain, AttractorAchievementCatalog.All));

        IReadOnlyList<string> withPlatinum = PlatinumCompletion.WithPlatinumIfComplete(allMain, AttractorAchievementCatalog.All);
        Assert.Contains(PlatinumCompletion.PlatinumAchievementId, withPlatinum);

        string[] missingOne = allMain.Where(id => id != "contract_first").ToArray();
        PlatinumProgress withoutOne = PlatinumCompletion.Evaluate(missingOne, AttractorAchievementCatalog.All);
        Assert.False(withoutOne.IsUnlocked);
        Assert.Equal(42, withoutOne.UnlockedRequiredCount);
        Assert.Contains("contract_first", withoutOne.MissingIds);
        Assert.DoesNotContain(PlatinumCompletion.PlatinumAchievementId, PlatinumCompletion.WithPlatinumIfComplete(missingOne, AttractorAchievementCatalog.All));
    }

    [Fact]
    public void Platinum_AttractorAchievementsAlone_DoNotGrantPlatinum()
    {
        string[] onlyAttractors = AttractorAchievementCatalog.All.Select(d => d.Id).ToArray();
        PlatinumProgress progress = PlatinumCompletion.Evaluate(onlyAttractors, AttractorAchievementCatalog.All);
        Assert.False(progress.IsUnlocked);
        Assert.Equal(0, progress.UnlockedRequiredCount);
        Assert.Equal(43, progress.MissingIds.Count);
        Assert.DoesNotContain(AttractorAchievementCatalog.All[0].Id, progress.MissingIds);
    }

    [Fact]
    public void Platinum_AllMainPlusAttractors_AndEmptyInput_Behave()
    {
        string[] allMain = AchievementCatalog.All.Select(d => d.Id).ToArray();
        string[] everything = allMain.Concat(AttractorAchievementCatalog.All.Select(d => d.Id)).ToArray();
        Assert.True(PlatinumCompletion.Evaluate(everything).IsUnlocked);
        Assert.True(PlatinumCompletion.Evaluate(allMain).IsUnlocked);

        PlatinumProgress empty = PlatinumCompletion.Evaluate(null);
        Assert.False(empty.IsUnlocked);
        Assert.Equal(43, empty.MissingIds.Count);
        Assert.False(PlatinumCompletion.IsComplete(Array.Empty<string>()));
        Assert.False(PlatinumCompletion.IsRequired(null));
        Assert.True(PlatinumCompletion.IsRequired(PlatinumCompletion.PlatinumDefinition));
        Assert.False(PlatinumCompletion.IsRequired(AttractorAchievementCatalog.All[0]));

        IReadOnlyList<string> deduped = PlatinumCompletion.WithPlatinumIfComplete(allMain.Concat(allMain), AttractorAchievementCatalog.All);
        Assert.Equal(allMain.Length + 1, deduped.Count);
        Assert.Single(deduped, id => id == PlatinumCompletion.PlatinumAchievementId);
    }

    [Fact]
    public void AchievementDefinition_OptionalDefaultsFalse_AndCountsTowardPlatinum()
    {
        AchievementDefinition main = AchievementCatalog.All[0];
        Assert.False(main.IsOptional);
        Assert.True(main.CountsTowardPlatinum);
        AchievementDefinition optional = main with { IsOptional = true };
        Assert.True(optional.IsOptional);
        Assert.False(optional.CountsTowardPlatinum);
        var errors = new List<string>();
        Assert.True(optional.Validate(errors));
        Assert.Empty(errors);
    }

    private static AttractorNode ArchitectGenerator(int signedIndex) => AttractorGenerator.Generate(Seed, signedIndex);
}
