using System;
using System.Reflection;
using DarkSpace.Core.Rewards;
using DarkSpace.Core.Simulation.Run;

namespace DarkSpace.Tests.Unit;

/// <summary>Общие фабрики контекстов и рейсов для тестов наград/достижений.</summary>
internal static class RewardsTestKit
{
    public static RewardsContext Context(
        Action<PlayerStats>? configure = null,
        RunSummary? run = null,
        long gameSecond = 50)
    {
        var stats = new PlayerStats();
        configure?.Invoke(stats);
        return new RewardsContext(stats, run, gameSecond);
    }

    public static RunSummary Run(
        int runIndex = 0,
        ulong runSeed = 123UL,
        RunStatus status = RunStatus.QuotaMet,
        double elapsed = 300.0,
        double earned = 0.0,
        double reward = 0.0,
        double profit = 0.0,
        double volume = 0.0,
        double refuel = 0.0,
        int trades = 0,
        uint mask = 0,
        int completed = 0,
        int failed = 0,
        int expired = 0,
        int abandoned = 0,
        int reputationDelta = 0,
        int rare = 0,
        int curiosities = 0,
        int planets = 0,
        int jumps = 0,
        int dockings = 0,
        int landings = 0,
        int combatWins = 0,
        int disasters = 0,
        int evacuations = 0,
        int coopPlayers = 1,
        int coopPings = 0,
        int coopAssists = 0,
        bool gatheringPlayed = false,
        int recognitionSeals = 0,
        double tips = 0.0,
        int buffetVisits = 0,
        int arcadeGamesPlayed = 0,
        int arcadeWins = 0,
        int guideArticlesRead = 0,
        int photosTaken = 0,
        int storyMilestones = 0,
        int quietSignals = 0)
        => new()
        {
            RunIndex = runIndex,
            RunSeed = runSeed,
            Status = status,
            ElapsedSeconds = elapsed,
            EarnedCredits = earned,
            MissionRewardCredits = reward,
            TradeProfitCredits = profit,
            TradeVolumeCredits = volume,
            RefuelSpentCredits = refuel,
            TradesCount = trades,
            TradedCommodityMask = mask,
            MissionsCompleted = completed,
            MissionsFailed = failed,
            MissionsExpired = expired,
            MissionsAbandoned = abandoned,
            ReputationDelta = reputationDelta,
            RareContractsCompleted = rare,
            CuriositiesDiscovered = curiosities,
            PlanetsDiscovered = planets,
            JumpsMade = jumps,
            Dockings = dockings,
            Landings = landings,
            CombatWins = combatWins,
            DisastersSurvived = disasters,
            Evacuations = evacuations,
            CoopPlayers = coopPlayers,
            CoopPings = coopPings,
            CoopAssists = coopAssists,
            GatheringPlayed = gatheringPlayed,
            RecognitionSeals = recognitionSeals,
            TipsLeft = tips,
            BuffetVisits = buffetVisits,
            ArcadeGamesPlayed = arcadeGamesPlayed,
            ArcadeWins = arcadeWins,
            GuideArticlesRead = guideArticlesRead,
            PhotosTaken = photosTaken,
            StoryMilestones = storyMilestones,
            QuietSignalsFound = quietSignals,
        };

    public static RunSnapshot Snapshot(
        RunStatus status = RunStatus.QuotaMet,
        int completed = 1,
        int failed = 0,
        double earned = 500.0,
        double profit = 0.0,
        double elapsed = 300.0)
        => new(
            RunIndex: 2,
            RunSeed: 777UL,
            Status: status,
            TimeLimitSeconds: 900.0,
            TimeRemainingSeconds: Math.Max(0.0, 900.0 - elapsed),
            ElapsedSeconds: elapsed,
            QuotaCredits: 2500.0,
            EarnedCredits: earned,
            MissionRewardCredits: earned,
            TradeProfitCredits: profit,
            RefuelSpentCredits: 0.0,
            MissionsCompleted: completed,
            MissionsFailed: failed,
            MissionsExpired: failed,
            MissionsAbandoned: 0,
            ReputationDelta: 1,
            Faction: DarkSpace.Core.Data.FactionType.OrderOfKeepers,
            FactionName: "Орден",
            RankTitle: "Курьер");

    /// <summary>
    /// Строит контекст, удовлетворяющий всем условиям достижения (для проверки выполнимости).
    /// </summary>
    public static RewardsContext SatisfyingContext(AchievementDefinition definition)
    {
        var stats = new PlayerStats();
        var run = new RunSummary
        {
            Status = RunStatus.QuotaMet,
            ElapsedSeconds = 600.0,
            EarnedCredits = 1000.0,
            MissionsCompleted = 2,
            MissionsFailed = 0,
            CoopPlayers = 2,
        };

        foreach (AchievementClause clause in definition.Clauses)
        {
            long value = clause.Comparison == AchievementComparison.AtMost ? 0 : clause.Threshold;
            if (clause.Scope == AchievementScope.Lifetime)
            {
                if (clause.Metric == AchievementMetric.DistinctCommoditiesTraded)
                {
                    stats.TradedCommodityMask = PlayerStats.MaxCommodityMask;
                }
                else
                {
                    PropertyInfo property = typeof(PlayerStats).GetProperty(clause.Metric.ToString())
                        ?? throw new InvalidOperationException($"Нет свойства статистики для {clause.Metric}.");
                    property.SetValue(stats, value);
                }
            }
            else
            {
                run = SetRunMetric(run, clause.Metric, value);
            }
        }

        return new RewardsContext(stats, run, 10);
    }

    private static RunSummary SetRunMetric(RunSummary run, AchievementMetric metric, long value)
    {
        int i = value > int.MaxValue ? int.MaxValue : (int)Math.Max(0, value);
        double d = value < 0 ? 0.0 : value;
        return metric switch
        {
            AchievementMetric.RunMissionsCompleted => run with { MissionsCompleted = i },
            AchievementMetric.RunMissionsFailed => run with { MissionsFailed = i },
            AchievementMetric.RunMissionsExpired => run with { MissionsExpired = i },
            AchievementMetric.RunMissionsAbandoned => run with { MissionsAbandoned = i },
            AchievementMetric.RunElapsedSeconds => run with { ElapsedSeconds = d },
            AchievementMetric.RunEarnedCredits => run with { EarnedCredits = d },
            AchievementMetric.RunMissionRewardCredits => run with { MissionRewardCredits = d },
            AchievementMetric.RunTradeProfitCredits => run with { TradeProfitCredits = d },
            AchievementMetric.RunTradeVolumeCredits => run with { TradeVolumeCredits = d },
            AchievementMetric.RunTradeDeals => run with { TradesCount = i },
            AchievementMetric.RunReputationDelta => run with { ReputationDelta = i },
            AchievementMetric.RunRareContracts => run with { RareContractsCompleted = i },
            AchievementMetric.RunCuriositiesDiscovered => run with { CuriositiesDiscovered = i },
            AchievementMetric.RunPlanetsDiscovered => run with { PlanetsDiscovered = i },
            AchievementMetric.RunJumpsMade => run with { JumpsMade = i },
            AchievementMetric.RunDockings => run with { Dockings = i },
            AchievementMetric.RunLandings => run with { Landings = i },
            AchievementMetric.RunCombatWins => run with { CombatWins = i },
            AchievementMetric.RunDisastersSurvived => run with { DisastersSurvived = i },
            AchievementMetric.RunEvacuations => run with { Evacuations = i },
            AchievementMetric.RunCoopPlayers => run with { CoopPlayers = i },
            AchievementMetric.RunCoopPings => run with { CoopPings = i },
            AchievementMetric.RunCoopAssists => run with { CoopAssists = i },
            AchievementMetric.RunRecognitionSeals => run with { RecognitionSeals = i },
            AchievementMetric.RunTipsLeft => run with { TipsLeft = d },
            AchievementMetric.RunBuffetVisits => run with { BuffetVisits = i },
            AchievementMetric.RunArcadeWins => run with { ArcadeWins = i },
            AchievementMetric.RunGuideArticlesRead => run with { GuideArticlesRead = i },
            AchievementMetric.RunPhotosTaken => run with { PhotosTaken = i },
            AchievementMetric.RunStoryMilestones => run with { StoryMilestones = i },
            AchievementMetric.RunQuietSignalsFound => run with { QuietSignalsFound = i },
            AchievementMetric.RunClosed => run with { Status = value != 0 ? RunStatus.QuotaMet : RunStatus.TimeExpired },
            AchievementMetric.RunQuotaMet => run with { Status = value != 0 ? RunStatus.QuotaMet : RunStatus.TimeExpired },
            AchievementMetric.RunClean => run with
            {
                MissionsCompleted = value > 0 ? Math.Max(2, i) : 0,
                MissionsFailed = 0,
            },
            AchievementMetric.RunLongHaul => run with
            {
                ElapsedSeconds = value > 0 ? 600.0 : 0.0,
                MissionsCompleted = Math.Max(2, run.MissionsCompleted),
                EarnedCredits = Math.Max(1000.0, run.EarnedCredits),
                Status = RunStatus.QuotaMet,
            },
            AchievementMetric.RunZeroRefuel => run with
            {
                RefuelSpentCredits = value > 0 ? 0.0 : 100.0,
                MissionsCompleted = Math.Max(2, run.MissionsCompleted),
                EarnedCredits = Math.Max(1000.0, run.EarnedCredits),
                Status = RunStatus.QuotaMet,
            },
            _ => throw new InvalidOperationException($"Нет обработчика рейсовой метрики {metric}."),
        };
    }
}
