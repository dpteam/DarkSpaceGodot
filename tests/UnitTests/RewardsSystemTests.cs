using System;
using System.Collections.Generic;
using DarkSpace.Core.Rewards;
using DarkSpace.Core.Simulation.Run;
using DarkSpace.Core.Systems.Economy;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты системы наград: пороги, прогресс, идемпотентность, рейсы, титулы, слияние.</summary>
public sealed class RewardsSystemTests
{
    [Fact]
    public void Evaluate_UnlocksAtExactThreshold_AndReportsMultiStepProgress()
    {
        var system = new RewardsSystem();
        RewardsContext atFour = RewardsTestKit.Context(s => s.MissionsCompleted = 4, gameSecond: 30);
        RewardsEvaluationResult first = system.Evaluate(atFour);

        Assert.True(first.HasNewUnlocks);
        Assert.Contains(first.NewlyUnlocked, d => d.Id == "contract_first");
        Assert.DoesNotContain(first.NewlyUnlocked, d => d.Id == "contract_five");
        Assert.Equal(1, first.TotalUnlocked);
        Assert.True(system.IsUnlocked("contract_first"));
        Assert.False(system.IsUnlocked("contract_five"));
        Assert.Equal(30, system.GetUnlockedAtSecond("contract_first"));

        AchievementProgress progress = system.GetProgress("contract_five", atFour);
        Assert.False(progress.IsCompleted);
        Assert.Equal(4, progress.Current);
        Assert.Equal(5, progress.Target);
        Assert.Equal(0.8, progress.Ratio, 6);
        Assert.Equal(1, progress.Remaining);

        RewardsContext atFive = RewardsTestKit.Context(s => s.MissionsCompleted = 5, gameSecond: 40);
        RewardsEvaluationResult second = system.Evaluate(atFive);
        Assert.Contains(second.NewlyUnlocked, d => d.Id == "contract_five");
        Assert.Equal(2, second.TotalUnlocked);
        Assert.Equal(40, system.GetUnlockedAtSecond("contract_five"));
        Assert.True(system.IsUnlocked("contract_five"));

        AchievementProgress done = system.GetProgress("contract_five", atFive);
        Assert.True(done.IsCompleted);
        Assert.Equal(5, done.Current);
        Assert.Equal(1.0, done.Ratio);
        Assert.Equal(0, done.Remaining);
    }

    [Fact]
    public void Evaluate_UnlockedAchievements_AreNeverDowngraded_AndProgressIsClamped()
    {
        var system = new RewardsSystem();
        system.Evaluate(RewardsTestKit.Context(s => s.MissionsCompleted = 5, gameSecond: 10));
        Assert.True(system.IsUnlocked("contract_five"));

        RewardsEvaluationResult lower = system.Evaluate(RewardsTestKit.Context());
        Assert.Empty(lower.NewlyUnlocked);
        Assert.True(system.IsUnlocked("contract_first"));
        Assert.True(system.IsUnlocked("contract_five"));
        Assert.Equal(2, system.UnlockedCount);

        AchievementProgress progress = system.GetProgress("contract_five", RewardsTestKit.Context());
        Assert.True(progress.IsUnlocked);
        Assert.True(progress.IsCompleted);
        Assert.Equal(progress.Target, progress.Current);
        Assert.Equal(1.0, progress.Ratio);

        AchievementProgress huge = system.GetProgress(
            "contract_hundred",
            RewardsTestKit.Context(s => s.MissionsCompleted = 100000));
        Assert.Equal(100, huge.Current);
        Assert.Equal(100, huge.Target);
        Assert.Equal(1.0, huge.Ratio);
        Assert.True(huge.IsSatisfied);
    }

    [Fact]
    public void Evaluate_RunScopedAchievement_RequiresClosedRun_AndShowsRunProgress()
    {
        var system = new RewardsSystem();
        RunSummary active = RewardsTestKit.Run(status: RunStatus.Active, completed: 2, failed: 0);
        Assert.Empty(system.Evaluate(RewardsTestKit.Context(run: active)).NewlyUnlocked);
        Assert.Empty(system.Evaluate(RewardsTestKit.Context()).NewlyUnlocked);

        RunSummary oneContract = RewardsTestKit.Run(status: RunStatus.QuotaMet, completed: 1, failed: 0);
        RewardsContext oneCtx = RewardsTestKit.Context(run: oneContract, gameSecond: 20);
        Assert.DoesNotContain(system.Evaluate(oneCtx).NewlyUnlocked, d => d.Id == "contract_flawless_run");
        AchievementProgress partial = system.GetProgress("contract_flawless_run", oneCtx);
        Assert.False(partial.IsCompleted);
        Assert.Equal(1, partial.Current);
        Assert.Equal(2, partial.Target);
        Assert.Equal(0.5, partial.Ratio, 6);

        RunSummary failed = RewardsTestKit.Run(status: RunStatus.QuotaMet, completed: 2, failed: 1);
        Assert.Empty(system.Evaluate(RewardsTestKit.Context(run: failed)).NewlyUnlocked);

        RunSummary clean = RewardsTestKit.Run(status: RunStatus.QuotaMet, completed: 2, failed: 0);
        RewardsEvaluationResult result = system.Evaluate(RewardsTestKit.Context(run: clean, gameSecond: 90));
        Assert.Contains(result.NewlyUnlocked, d => d.Id == "contract_flawless_run");
        Assert.Single(result.NewRecords, r => r.RecordId == "record_flawless_run");
        Assert.Equal(90, result.NewRecords[0].UnlockedAtSecond);
        Assert.Equal(90, system.GetUnlockedAtSecond("contract_flawless_run"));
    }

    [Fact]
    public void Evaluate_MultiClauseProgressNeverReachesTargetWhileUnsatisfied()
    {
        var system = new RewardsSystem();
        RunSummary dirtyRun = RewardsTestKit.Run(
            status: RunStatus.QuotaMet,
            elapsed: 900.0,
            completed: 10,
            failed: 1);
        AchievementProgress sweep = system.GetProgress(
            "hc_clean_sweep_10",
            RewardsTestKit.Context(run: dirtyRun));

        // 10 контрактов есть, но один провал не выполняет AtMost-условие: прогресс не 10/10.
        Assert.False(sweep.IsSatisfied);
        Assert.Equal(9, sweep.Current);
        Assert.Equal(10, sweep.Target);
        Assert.True(sweep.Ratio < 1.0);
        Assert.Equal(1, sweep.Remaining);

        RunSummary slowRun = RewardsTestKit.Run(
            status: RunStatus.QuotaMet,
            elapsed: 900.0,
            completed: 1,
            failed: 0);
        AchievementProgress sprint = system.GetProgress(
            "hc_sprint_quota_300",
            RewardsTestKit.Context(run: slowRun));

        // Квота выполнена, но смена длилась дольше 300 с: условие AtMost нарушено.
        Assert.False(sprint.IsSatisfied);
        Assert.Equal(0, sprint.Current);
        Assert.Equal(1, sprint.Target);
        Assert.Equal(0.0, sprint.Ratio);
    }

    [Fact]
    public void Evaluate_RunThresholdsAndNonFiniteValues_AreSafe()
    {
        var below = new RewardsSystem();
        RewardsEvaluationResult belowResult = below.Evaluate(RewardsTestKit.Context(
            run: RewardsTestKit.Run(profit: 499.99, completed: 1)));
        Assert.DoesNotContain(belowResult.NewlyUnlocked, d => d.Id == "trade_profit_run_500");

        var fresh = new RewardsSystem();
        RewardsEvaluationResult unlocked = fresh.Evaluate(RewardsTestKit.Context(
            run: RewardsTestKit.Run(profit: 500.0, completed: 1),
            gameSecond: 5));
        Assert.Contains(unlocked.NewlyUnlocked, d => d.Id == "trade_profit_run_500");

        var unsafeSystem = new RewardsSystem();
        RunSummary broken = RewardsTestKit.Run(
            status: RunStatus.TimeExpired,
            completed: -5,
            failed: -2,
            earned: double.NaN,
            reward: double.PositiveInfinity,
            profit: double.NegativeInfinity,
            elapsed: double.NaN,
            tips: double.PositiveInfinity);
        RewardsEvaluationResult result = unsafeSystem.Evaluate(RewardsTestKit.Context(run: broken));
        Assert.Empty(result.NewlyUnlocked);
        Assert.Equal(0, unsafeSystem.Stats.TotalTradeProfitCredits);
        Assert.Equal(0, unsafeSystem.Stats.LongHaulRuns);
        Assert.Equal(0, unsafeSystem.Stats.TipsLeft);

        RunSummary threshold = RewardsTestKit.Run(profit: double.NaN, completed: 1);
        Assert.False(AchievementEvaluator.IsSatisfied(
            RewardCatalog.Get("trade_profit_run_500")!,
            RewardsTestKit.Context(run: threshold)));
    }

    [Fact]
    public void Evaluate_IsDeterministic_AndIdempotent_WithSingleMemoryRecord()
    {
        RewardsContext context = RewardsTestKit.Context(
            s =>
            {
                s.MissionsCompleted = 5;
                s.JumpsMade = 50;
                s.TipsLeft = 100;
            },
            gameSecond: 75);

        var first = new RewardsSystem();
        var second = new RewardsSystem();
        RewardsEvaluationResult r1 = first.Evaluate(context);
        RewardsEvaluationResult r2 = second.Evaluate(context);

        Assert.Equal(JsonIds(r1.NewlyUnlocked), JsonIds(r2.NewlyUnlocked));
        Assert.Equal(first.ToJson(), second.ToJson());
        Assert.Equal(first.MemoryRecords, second.MemoryRecords);
        Assert.Equal(4, r1.NewRecords.Count);

        RewardsEvaluationResult repeated = first.Evaluate(context);
        Assert.Empty(repeated.NewlyUnlocked);
        Assert.Empty(repeated.NewRecords);
        Assert.Equal(r1.TotalUnlocked, repeated.TotalUnlocked);
        Assert.Equal(4, first.MemoryRecords.Count);
        Assert.Contains(first.MemoryRecords, r => r.RecordId == "record_fifty_jumps");
        Assert.Contains(first.MemoryRecords, r => r.RecordId == "record_generous_tips");
        Assert.Contains(first.MemoryRecords, r => r.RecordId == "record_first_tip");
        Assert.Contains(first.MemoryRecords, r => r.RecordId == "record_jump_13");
        Assert.All(first.MemoryRecords, r => Assert.Equal(75, r.UnlockedAtSecond));
        Assert.Equal(first.ToJson(), second.ToJson());
    }

    [Fact]
    public void Evaluate_DoesNotMutateInputContextStats()
    {
        var input = new PlayerStats { MissionsCompleted = -5, TipsLeft = -100 };
        var context = new RewardsContext(input);
        var system = new RewardsSystem();
        system.Evaluate(context);
        Assert.Equal(-5, input.MissionsCompleted);
        Assert.Equal(-100, input.TipsLeft);
        Assert.Equal(0, system.Stats.MissionsCompleted);
        Assert.Equal(0, system.Stats.TipsLeft);
        Assert.True(system.Stats.IsEmpty);
    }

    [Fact]
    public void ApplyRun_UpdatesStatsUnlocksActiveAndDuplicateIgnored()
    {
        var system = new RewardsSystem();
        RunSummary run = RewardsTestKit.Run(
            runIndex: 0,
            runSeed: 42UL,
            elapsed: 650.0,
            earned: 1200.0,
            reward: 1200.0,
            profit: 300.0,
            volume: 1000.0,
            trades: 4,
            mask: (1u << 0) | (1u << 2),
            completed: 2,
            failed: 0,
            reputationDelta: 3,
            rare: 1,
            curiosities: 1,
            planets: 2,
            jumps: 4,
            dockings: 2,
            landings: 1,
            combatWins: 1,
            disasters: 1,
            evacuations: 1,
            coopPlayers: 2,
            coopPings: 3,
            coopAssists: 1,
            gatheringPlayed: true,
            recognitionSeals: 1,
            tips: 50.0,
            buffetVisits: 2,
            arcadeGamesPlayed: 2,
            arcadeWins: 1,
            guideArticlesRead: 3,
            photosTaken: 2,
            storyMilestones: 1);

        RewardsEvaluationResult result = system.ApplyRun(run, 100);
        Assert.True(result.HasNewUnlocks);
        Assert.True(system.IsRunRecorded(42UL, 0));

        PlayerStats stats = system.Stats;
        Assert.Equal(1, stats.RunsPlayed);
        Assert.Equal(1, stats.RunsQuotaMet);
        Assert.Equal(2, stats.MissionsCompleted);
        Assert.Equal(1, stats.CleanRuns);
        Assert.Equal(1, stats.CleanRunStreak);
        Assert.Equal(1, stats.CleanRunStreakBest);
        Assert.Equal(1200, stats.TotalEarnedCredits);
        Assert.Equal(1200, stats.TotalMissionRewardCredits);
        Assert.Equal(300, stats.TotalTradeProfitCredits);
        Assert.Equal(1000, stats.TotalTradeVolumeCredits);
        Assert.Equal(4, stats.TradeDeals);
        Assert.Equal(2, stats.DistinctCommoditiesTraded);
        Assert.Equal(1200, stats.BestRunEarnedCredits);
        Assert.Equal(300, stats.BestRunTradeProfitCredits);
        Assert.Equal(1200, stats.BestRunMissionRewardCredits);
        Assert.Equal(1, stats.CuriositiesDiscovered);
        Assert.Equal(2, stats.PlanetsDiscovered);
        Assert.Equal(1, stats.LongHaulRuns);
        Assert.Equal(650, stats.LongestRunSeconds);
        Assert.Equal(4, stats.JumpsMade);
        Assert.Equal(2, stats.Dockings);
        Assert.Equal(1, stats.Landings);
        Assert.Equal(1, stats.RareContractsCompleted);
        Assert.Equal(1, stats.CombatWins);
        Assert.Equal(1, stats.DisastersSurvived);
        Assert.Equal(1, stats.Evacuations);
        Assert.Equal(1, stats.CoopRuns);
        Assert.Equal(3, stats.CoopPings);
        Assert.Equal(1, stats.CoopAssists);
        Assert.Equal(1, stats.GatheringsPlayed);
        Assert.Equal(1, stats.RecognitionSealsEarned);
        Assert.Equal(50, stats.TipsLeft);
        Assert.Equal(2, stats.BuffetVisits);
        Assert.Equal(2, stats.ArcadeGamesPlayed);
        Assert.Equal(1, stats.ArcadeWins);
        Assert.Equal(3, stats.GuideArticlesRead);
        Assert.Equal(2, stats.PhotosTaken);
        Assert.Equal(1, stats.StoryMilestones);
        Assert.Equal(3, stats.TotalReputationDelta);

        Assert.True(system.IsUnlocked("contract_first"));
        Assert.True(system.IsUnlocked("contract_flawless_run"));
        Assert.True(system.IsUnlocked("contract_rare_first"));
        Assert.True(system.IsUnlocked("trade_first_profit"));
        Assert.True(system.IsUnlocked("explore_first_curiosity"));
        Assert.True(system.IsUnlocked("explore_longhaul_first"));
        Assert.True(system.IsUnlocked("survival_first_disaster"));
        Assert.True(system.IsUnlocked("survival_evacuation"));
        Assert.True(system.IsUnlocked("combat_first_win"));
        Assert.True(system.IsUnlocked("coop_first_run"));
        Assert.True(system.IsUnlocked("coop_pings_25") == false);
        Assert.True(system.IsUnlocked("gathering_first"));
        Assert.True(system.IsUnlocked("station_arcade_win"));
        Assert.True(system.IsUnlocked("station_photos_5") == false);

        string beforeJson = system.ToJson();
        RewardsEvaluationResult duplicate = system.ApplyRun(run, 999);
        Assert.Empty(duplicate.NewlyUnlocked);
        Assert.Empty(duplicate.NewRecords);
        Assert.Equal(beforeJson, system.ToJson());
        Assert.Equal(100, system.GetUnlockedAtSecond("contract_first"));

        RunSummary active = RewardsTestKit.Run(
            runIndex: 1,
            runSeed: 42UL,
            status: RunStatus.Active,
            completed: 5,
            earned: 5000.0);
        Assert.Empty(system.ApplyRun(active, 500).NewlyUnlocked);
        Assert.False(system.IsRunRecorded(42UL, 1));
        Assert.Equal(1, system.Stats.RunsPlayed);

        RunSummary next = RewardsTestKit.Run(
            runIndex: 1,
            runSeed: 42UL,
            completed: 1,
            failed: 0,
            earned: 100.0,
            profit: 500.0,
            tips: 100.0,
            mask: (1u << 2) | (1u << 5));
        RewardsEvaluationResult second = system.ApplyRun(next, 600);
        Assert.True(second.HasNewUnlocks);
        Assert.Contains(second.NewlyUnlocked, d => d.Id == "trade_profit_run_500");
        Assert.Contains(second.NewlyUnlocked, d => d.Id == "station_tips_100");
        Assert.True(system.IsRunRecorded(42UL, 1));
        Assert.Equal(2, system.Stats.RunsPlayed);
        Assert.Equal(3, system.Stats.MissionsCompleted);
        Assert.Equal(2, system.Stats.CleanRunStreak);
        Assert.Equal(2, system.Stats.CleanRunStreakBest);
        Assert.Equal(3, system.Stats.DistinctCommoditiesTraded);
        Assert.Equal(1, system.Stats.GatheringsPlayed);
        Assert.Equal(150, system.Stats.TipsLeft);
        Assert.Equal(800, system.Stats.TotalTradeProfitCredits);
        Assert.Equal(500, system.Stats.BestRunTradeProfitCredits);
        Assert.Equal(1200, system.Stats.BestRunEarnedCredits);
    }

    [Fact]
    public void ApplyRun_CleanStreak_UnlocksOnThirdAndResetsOnFailure()
    {
        var system = new RewardsSystem();
        for (int i = 0; i < 2; i++)
        {
            system.ApplyRun(RewardsTestKit.Run(runIndex: i, completed: 1, failed: 0));
            Assert.False(system.IsUnlocked("contract_clean_streak"));
        }

        RewardsEvaluationResult third = system.ApplyRun(
            RewardsTestKit.Run(runIndex: 2, completed: 1, failed: 0),
            300);
        Assert.Contains(third.NewlyUnlocked, d => d.Id == "contract_clean_streak");
        Assert.Equal(3, system.Stats.CleanRunStreak);
        Assert.Equal(3, system.Stats.CleanRunStreakBest);
        Assert.Equal(3, system.Stats.CleanRuns);

        system.ApplyRun(RewardsTestKit.Run(runIndex: 3, completed: 1, failed: 1), 400);
        Assert.Equal(0, system.Stats.CleanRunStreak);
        Assert.Equal(3, system.Stats.CleanRunStreakBest);
        Assert.True(system.IsUnlocked("contract_clean_streak"));

        system.ApplyRun(RewardsTestKit.Run(runIndex: 4, completed: 1, failed: 0), 500);
        Assert.Equal(1, system.Stats.CleanRunStreak);
        Assert.Equal(3, system.Stats.CleanRunStreakBest);
        Assert.True(system.IsUnlocked("contract_clean_streak"));
    }

    [Fact]
    public void ApplyRun_TradeMask_UnionsAndClampsToCommodityCatalog()
    {
        var system = new RewardsSystem();
        system.ApplyRun(RewardsTestKit.Run(runIndex: 0, mask: (1u << 0) | (1u << 1)), 10);
        Assert.Equal(2, system.Stats.DistinctCommoditiesTraded);
        Assert.False(system.IsUnlocked("trade_commodities_8"));

        system.ApplyRun(RewardsTestKit.Run(runIndex: 1, mask: (1u << 1) | (1u << 2)), 20);
        Assert.Equal(3, system.Stats.DistinctCommoditiesTraded);

        system.ApplyRun(RewardsTestKit.Run(runIndex: 2, mask: uint.MaxValue), 30);
        Assert.Equal(CommodityCatalog.Count, system.Stats.DistinctCommoditiesTraded);
        Assert.Equal(PlayerStats.MaxCommodityMask, system.Stats.TradedCommodityMask);
        Assert.True(system.IsUnlocked("trade_commodities_8"));
    }

    [Fact]
    public void ApplyRun_LongHaulBoundary_AndFromSnapshotMapping()
    {
        var system = new RewardsSystem();
        system.ApplyRun(
            RewardsTestKit.Run(runIndex: 0, elapsed: 599.99, completed: 1, earned: 100.0),
            10);
        Assert.Equal(0, system.Stats.LongHaulRuns);
        Assert.False(system.IsUnlocked("explore_longhaul_first"));

        system.ApplyRun(
            RewardsTestKit.Run(runIndex: 1, elapsed: 600.0, completed: 1, earned: 100.0),
            20);
        Assert.Equal(1, system.Stats.LongHaulRuns);
        Assert.True(system.IsUnlocked("explore_longhaul_first"));

        RunSnapshot snapshot = RewardsTestKit.Snapshot(
            status: RunStatus.QuotaMet,
            completed: 2,
            failed: 0,
            earned: 500.0,
            profit: 250.0,
            elapsed: 300.0);
        RunSummary summary = RunSummary.FromSnapshot(snapshot);
        Assert.Equal(snapshot.RunIndex, summary.RunIndex);
        Assert.Equal(snapshot.RunSeed, summary.RunSeed);
        Assert.Equal(snapshot.Status, summary.Status);
        Assert.Equal(snapshot.ElapsedSeconds, summary.ElapsedSeconds);
        Assert.Equal(snapshot.EarnedCredits, summary.EarnedCredits);
        Assert.Equal(snapshot.MissionRewardCredits, summary.MissionRewardCredits);
        Assert.Equal(snapshot.TradeProfitCredits, summary.TradeProfitCredits);
        Assert.Equal(snapshot.MissionsCompleted, summary.MissionsCompleted);
        Assert.Equal(snapshot.MissionsFailed, summary.MissionsFailed);
        Assert.True(summary.IsClosed);

        var fromSnapshot = new RewardsSystem();
        RewardsEvaluationResult result = fromSnapshot.ApplyRun(summary, 50);
        Assert.Contains(result.NewlyUnlocked, d => d.Id == "contract_first");
        Assert.Contains(result.NewlyUnlocked, d => d.Id == "contract_flawless_run");
        Assert.Equal(2, fromSnapshot.Stats.MissionsCompleted);
        Assert.Equal(500, fromSnapshot.Stats.TotalEarnedCredits);
        Assert.Equal(250, fromSnapshot.Stats.TotalTradeProfitCredits);
        Assert.True(fromSnapshot.IsRunRecorded(777UL, 2));

        RunSnapshot activeSnapshot = RewardsTestKit.Snapshot(status: RunStatus.Active, completed: 2);
        RunSummary activeSummary = RunSummary.FromSnapshot(activeSnapshot);
        Assert.False(activeSummary.IsClosed);
        Assert.Empty(fromSnapshot.ApplyRun(activeSummary, 60).NewlyUnlocked);
        Assert.Equal(2, fromSnapshot.Stats.MissionsCompleted);
    }

    [Fact]
    public void TitlesAndFrames_CanOnlySelectUnlockedCosmetics_AndCanBeCleared()
    {
        var system = new RewardsSystem();
        Assert.False(system.TrySetActiveTitle("title_courier"));
        Assert.False(system.TrySetActiveFrame("frame_bronze_shift"));
        Assert.True(system.TrySetActiveTitle(null));
        Assert.True(system.TrySetActiveTitle(string.Empty));
        Assert.Null(system.ActiveTitle);
        Assert.Null(system.ActiveFrame);

        system.Evaluate(RewardsTestKit.Context(s => s.MissionsCompleted = 1));
        Assert.True(system.TrySetActiveTitle("title_courier"));
        Assert.Equal("title_courier", system.ActiveTitleId);
        Assert.Equal("title_courier", system.ActiveTitle!.Id);
        Assert.False(system.TrySetActiveTitle("frame_bronze_shift"));
        Assert.False(system.TrySetActiveTitle("title_unknown"));
        Assert.False(system.TrySetActiveFrame("frame_bronze_shift"));
        Assert.Equal("title_courier", system.ActiveTitleId);

        system.Evaluate(RewardsTestKit.Context(s => s.MissionsCompleted = 5));
        Assert.True(system.TrySetActiveFrame("frame_bronze_shift"));
        Assert.Equal("frame_bronze_shift", system.ActiveFrameId);
        Assert.Equal("frame_bronze_shift", system.ActiveFrame!.Id);
        Assert.Equal(new[] { "title_courier" }, Ids(system.UnlockedTitles));
        Assert.Equal(new[] { "frame_bronze_shift" }, Ids(system.UnlockedFrames));
        Assert.Equal(2, system.UnlockedAchievements.Count);

        Assert.True(system.TrySetActiveTitle(null));
        Assert.True(system.TrySetActiveFrame(string.Empty));
        Assert.Equal(string.Empty, system.ActiveTitleId);
        Assert.Equal(string.Empty, system.ActiveFrameId);
        Assert.Null(system.ActiveTitle);
        Assert.Null(system.ActiveFrame);
        Assert.False(system.TrySetActiveFrame("frame_unknown"));
        Assert.Equal(string.Empty, system.ActiveFrameId);
    }

    [Fact]
    public void MemoryRecords_AndHonorBoard_ReflectUnlocksProgressAndTiers()
    {
        var system = new RewardsSystem();
        RewardsContext context = RewardsTestKit.Context(
            s =>
            {
                s.JumpsMade = 50;
                s.TipsLeft = 100;
                s.QuietSignalsFound = 1;
            },
            gameSecond: 123);
        RewardsEvaluationResult result = system.Evaluate(context);

        Assert.Contains(result.NewlyUnlocked, d => d.Id == "explore_jumps_50");
        Assert.Contains(result.NewlyUnlocked, d => d.Id == "station_tips_100");
        Assert.Contains(result.NewlyUnlocked, d => d.Id == "story_quiet_signal");
        Assert.Equal(4, result.NewRecords.Count);

        IReadOnlyList<MemoryRecord> records = system.MemoryRecords;
        Assert.Equal(4, records.Count);
        Assert.Contains(records, r => r.RecordId == "record_fifty_jumps" && r.AchievementId == "explore_jumps_50");
        Assert.Contains(records, r => r.RecordId == "record_generous_tips");
        Assert.Contains(records, r => r.RecordId == "record_first_tip");
        Assert.Contains(records, r => r.RecordId == "record_jump_13");
        Assert.All(records, r =>
        {
            Assert.False(string.IsNullOrWhiteSpace(r.Title));
            Assert.False(string.IsNullOrWhiteSpace(r.Text));
            Assert.Equal(123, r.UnlockedAtSecond);
        });
        Assert.Equal(string.Empty, system.ActiveTitleId);
        Assert.Contains(system.UnlockedTitles, r => r.Id == "title_keeper");

        HonorBoard board = system.BuildHonorBoard(context);
        Assert.Equal(RewardCatalog.Count, board.TotalCount);
        Assert.Equal(5, board.UnlockedCount);
        Assert.Equal(2, board.UnlockedByTier(AchievementTier.Bronze));
        Assert.Equal(2, board.UnlockedByTier(AchievementTier.Silver));
        Assert.Equal(0, board.UnlockedByTier(AchievementTier.Gold));
        Assert.Equal(1, board.UnlockedByTier(AchievementTier.Legendary));
        Assert.Equal(4, board.Records.Count);

        HonorBoardEntry jumps = FindEntry(board, "explore_jumps_50");
        Assert.True(jumps.IsUnlocked);
        Assert.Equal(123, jumps.UnlockedAtSecond);
        Assert.Equal(50, jumps.Current);
        Assert.Equal(50, jumps.Target);
        Assert.Equal(1.0, jumps.Ratio);

        HonorBoardEntry contractFive = FindEntry(board, "contract_five");
        Assert.False(contractFive.IsUnlocked);
        Assert.Equal(0, contractFive.Current);
        Assert.Equal(5, contractFive.Target);

        HonorBoardEntry secret = FindEntry(board, "story_quiet_signal");
        Assert.True(secret.IsSecret);
        Assert.True(secret.IsUnlocked);

        HonorBoard freshBoard = new RewardsSystem().BuildHonorBoard(RewardsTestKit.Context());
        Assert.False(FindEntry(freshBoard, "story_quiet_signal").IsUnlocked);
        Assert.Equal(0, freshBoard.UnlockedCount);
    }

    [Fact]
    public void Merge_IsIdempotent_UnionsUnlocksAndKeepsHighestStats()
    {
        var first = new RewardsSystem();
        first.Evaluate(RewardsTestKit.Context(s => s.MissionsCompleted = 1, gameSecond: 10));
        Assert.True(first.TrySetActiveTitle("title_courier"));

        var second = new RewardsSystem();
        second.Evaluate(RewardsTestKit.Context(
            s =>
            {
                s.MissionsCompleted = 5;
                s.TipsLeft = 100;
            },
            gameSecond: 20));
        Assert.True(second.TrySetActiveFrame("frame_bronze_shift"));

        first.Merge(second.CaptureSaveState());
        Assert.True(first.IsUnlocked("contract_first"));
        Assert.True(first.IsUnlocked("contract_five"));
        Assert.True(first.IsUnlocked("station_tips_100"));
        Assert.Equal(5, first.Stats.MissionsCompleted);
        Assert.Equal(100, first.Stats.TipsLeft);
        Assert.Equal("title_courier", first.ActiveTitleId);
        Assert.Equal("frame_bronze_shift", first.ActiveFrameId);
        Assert.Equal(10, first.GetUnlockedAtSecond("contract_first"));
        Assert.Equal(20, first.GetUnlockedAtSecond("contract_five"));
        Assert.Equal(2, first.MemoryRecords.Count);
        Assert.Contains(first.MemoryRecords, r => r.RecordId == "record_generous_tips");
        Assert.Contains(first.MemoryRecords, r => r.RecordId == "record_first_tip");

        string merged = first.ToJson();
        first.Merge(second.CaptureSaveState());
        Assert.Equal(merged, first.ToJson());

        var third = new RewardsSystem();
        third.Evaluate(RewardsTestKit.Context(s => s.MissionsCompleted = 2, gameSecond: 1));
        first.Merge(third.CaptureSaveState());
        Assert.Equal(5, first.Stats.MissionsCompleted);
        Assert.True(first.IsUnlocked("contract_first"));
        Assert.Equal(1, first.GetUnlockedAtSecond("contract_first"));
        string afterThird = first.ToJson();
        first.Merge(third.CaptureSaveState());
        Assert.Equal(afterThird, first.ToJson());

        var restored = RewardsSystem.FromSaveState(second.CaptureSaveState());
        restored.Merge(first.CaptureSaveState());
        Assert.Equal(5, restored.Stats.MissionsCompleted);
        Assert.True(restored.IsUnlocked("contract_first"));
        Assert.Equal("title_courier", restored.ActiveTitleId);
    }

    [Fact]
    public void Merge_CanRestoreActiveCosmetic_FromOtherAndClearsLocked()
    {
        var source = new RewardsSystem();
        source.Evaluate(RewardsTestKit.Context(s => s.MissionsCompleted = 1, gameSecond: 10));
        Assert.True(source.TrySetActiveTitle("title_courier"));

        var target = new RewardsSystem();
        target.Merge(source.CaptureSaveState());
        Assert.Equal("title_courier", target.ActiveTitleId);
        Assert.True(target.IsUnlocked("contract_first"));

        var tampered = source.CaptureSaveState();
        tampered.ActiveTitleId = "title_legend";
        target.Merge(tampered);
        Assert.Equal("title_courier", target.ActiveTitleId);
    }

    [Fact]
    public void InvalidArguments_ThrowExpectedExceptions()
    {
        var system = new RewardsSystem();
        RewardsContext context = RewardsTestKit.Context();
        Assert.Throws<ArgumentNullException>(() => new RewardsContext(null!));
        Assert.Throws<ArgumentNullException>(() => RewardsContext.ForStats(null!));
        Assert.Throws<ArgumentNullException>(() => RewardsContext.ForRun(new PlayerStats(), null!));
        Assert.Throws<ArgumentNullException>(() => system.Evaluate(null!));
        Assert.Throws<ArgumentNullException>(() => system.ApplyRun(null!));
        Assert.Throws<ArgumentNullException>(() => system.GetProgress("contract_first", null!));
        Assert.Throws<ArgumentException>(() => system.GetProgress("missing", context));
        Assert.Throws<ArgumentNullException>(() => system.GetAllProgress(null!));
        Assert.Throws<ArgumentNullException>(() => system.BuildHonorBoard(null!));
        Assert.Throws<ArgumentNullException>(() => system.Merge(null!));
        Assert.Throws<ArgumentNullException>(() => RewardsSystem.FromSaveState(null!));
        Assert.Throws<ArgumentNullException>(() => RunSummary.FromSnapshot(null!));
        Assert.Throws<ArgumentNullException>(() => new PlayerStats().ApplyRun(null!));
        Assert.Throws<ArgumentNullException>(() => new PlayerStats().MergeMax(null!));
    }

    [Fact]
    public void GetAllProgress_ReturnsCatalogOrder_AndUnknownRunMetricThrows()
    {
        var system = new RewardsSystem();
        RewardsContext context = RewardsTestKit.Context(s => s.MissionsCompleted = 3);
        IReadOnlyList<AchievementProgress> all = system.GetAllProgress(context);
        Assert.Equal(AchievementCatalog.All.Count, all.Count);
        for (int i = 0; i < all.Count; i++)
        {
            Assert.Equal(AchievementCatalog.All[i].Id, all[i].AchievementId);
            Assert.Equal(AchievementCatalog.All[i].Tier, all[i].Tier);
        }

        Assert.Throws<ArgumentOutOfRangeException>(
            () => AchievementEvaluator.ReadRunMetric(RewardsTestKit.Run(), AchievementMetric.MissionsCompleted));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => AchievementEvaluator.ReadStatMetric(new PlayerStats(), AchievementMetric.RunMissionsCompleted));
    }

    private static string[] JsonIds(IReadOnlyList<AchievementDefinition> definitions)
    {
        var ids = new string[definitions.Count];
        for (int i = 0; i < definitions.Count; i++)
        {
            ids[i] = definitions[i].Id;
        }

        return ids;
    }

    private static string[] Ids(IReadOnlyList<AchievementReward> rewards)
    {
        var ids = new string[rewards.Count];
        for (int i = 0; i < rewards.Count; i++)
        {
            ids[i] = rewards[i].Id;
        }

        return ids;
    }

    private static HonorBoardEntry FindEntry(HonorBoard board, string id)
    {
        foreach (HonorBoardEntry entry in board.Entries)
        {
            if (entry.AchievementId == id)
            {
                return entry;
            }
        }

        throw new InvalidOperationException($"Нет строки доски для {id}.");
    }
}
