using System;
using System.Numerics;
using DarkSpace.Core.Simulation.Run;

namespace DarkSpace.Core.Rewards;

/// <summary>
/// Детерминированный оценщик условий достижений и прогресса по <see cref="RewardsContext"/>.
/// </summary>
/// <remarks>
/// Не использует системные часы, случайность или культуру. Рейсовые условия никогда не выполняются
/// на <see langword="null"/>-рейсе или активной смене, даже если сравнение «не больше нуля»
/// формально истинно.
/// </remarks>
public static class AchievementEvaluator
{
    /// <summary>Является ли метрика рейсовой (читается из <see cref="RunSummary"/>).</summary>
    /// <param name="metric">Метрика условия.</param>
    public static bool IsRunMetric(AchievementMetric metric)
        => (int)metric >= (int)AchievementMetric.RunMissionsCompleted;

    /// <summary>Проверяет, выполнены ли все условия достижения на контексте.</summary>
    /// <param name="definition">Описание достижения.</param>
    /// <param name="context">Контекст со статистикой и необязательным рейсом.</param>
    /// <exception cref="ArgumentNullException">Если аргумент равен <see langword="null"/>.</exception>
    public static bool IsSatisfied(AchievementDefinition definition, RewardsContext context)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(context);
        return Evaluate(definition, context, isUnlocked: false).IsSatisfied;
    }

    /// <summary>
    /// Вычисляет прогресс и выполнение достижения на контексте.
    /// </summary>
    /// <param name="definition">Описание достижения.</param>
    /// <param name="context">Контекст со статистикой и необязательным рейсом.</param>
    /// <param name="isUnlocked">Уже ли достижение разблокировано в системе.</param>
    /// <returns>Прогресс достижения.</returns>
    /// <exception cref="ArgumentNullException">Если аргумент равен <see langword="null"/>.</exception>
    public static AchievementProgress Evaluate(
        AchievementDefinition definition,
        RewardsContext context,
        bool isUnlocked = false)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(context);

        AchievementClause? primary = null;
        int atLeastCount = 0;
        bool requiresRun = false;
        for (int i = 0; i < definition.Clauses.Count; i++)
        {
            AchievementClause clause = definition.Clauses[i];
            if (clause.Comparison == AchievementComparison.AtLeast && primary is null)
            {
                primary = clause;
            }

            if (clause.Comparison == AchievementComparison.AtLeast)
            {
                atLeastCount++;
            }

            if (clause.Scope == AchievementScope.Run)
            {
                requiresRun = true;
            }
        }

        long target = primary is not null && primary.Threshold > 0 ? primary.Threshold : 1;
        if (isUnlocked)
        {
            return new AchievementProgress(
                definition.Id,
                definition.Tier,
                target,
                target,
                1.0,
                true,
                true,
                definition.IsSecret);
        }

        bool runAvailable = context.Run is not null && context.Run.IsClosed;
        if (requiresRun && !runAvailable)
        {
            return new AchievementProgress(
                definition.Id,
                definition.Tier,
                0,
                target,
                0.0,
                false,
                false,
                definition.IsSecret);
        }

        bool satisfied = true;
        long primaryCurrent = 0;
        double minScaled = double.PositiveInfinity;
        for (int i = 0; i < definition.Clauses.Count; i++)
        {
            AchievementClause clause = definition.Clauses[i];
            long value = ReadClauseValue(clause, context);
            if (!Compare(value, clause.Comparison, clause.Threshold))
            {
                satisfied = false;
            }

            if (clause.Comparison != AchievementComparison.AtLeast)
            {
                continue;
            }

            long threshold = clause.Threshold > 0 ? clause.Threshold : 1;
            long clamped = value <= 0 ? 0 : value >= threshold ? threshold : value;
            if (atLeastCount <= 1)
            {
                primaryCurrent = clamped;
            }
            else
            {
                double scaled = (double)clamped * target / threshold;
                if (scaled < minScaled)
                {
                    minScaled = scaled;
                }
            }
        }

        long current;
        if (satisfied)
        {
            current = target;
        }
        else if (atLeastCount <= 1)
        {
            current = primaryCurrent;
        }
        else if (double.IsFinite(minScaled) && minScaled > 0.0)
        {
            current = (long)Math.Floor(minScaled + 1e-9);
        }
        else
        {
            current = 0;
        }

        if (current < 0)
        {
            current = 0;
        }

        if (current > target)
        {
            current = target;
        }

        if (!satisfied && current >= target)
        {
            // Дополнительные условия (AtMost/Equal) не выполнены: нельзя показывать цель
            // достигнутой только по основному счётчику — прогресс не должен быть 100%.
            current = target > 1 ? target - 1 : 0;
        }

        double ratio = satisfied ? 1.0 : (target > 0 ? (double)current / target : 0.0);
        if (ratio < 0.0)
        {
            ratio = 0.0;
        }

        if (ratio > 1.0)
        {
            ratio = 1.0;
        }

        return new AchievementProgress(
            definition.Id,
            definition.Tier,
            current,
            target,
            ratio,
            satisfied,
            false,
            definition.IsSecret);
    }

    /// <summary>Читает значение рейсовой метрики из итогов рейса.</summary>
    /// <param name="run">Итоги рейса.</param>
    /// <param name="metric">Рейсовая метрика.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="run"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если метрика не является рейсовой.</exception>
    public static long ReadRunMetric(RunSummary run, AchievementMetric metric)
    {
        ArgumentNullException.ThrowIfNull(run);
        return metric switch
        {
            AchievementMetric.RunMissionsCompleted => PlayerStats.SanitizeInt(run.MissionsCompleted),
            AchievementMetric.RunMissionsFailed => PlayerStats.SanitizeInt(run.MissionsFailed),
            AchievementMetric.RunMissionsExpired => PlayerStats.SanitizeInt(run.MissionsExpired),
            AchievementMetric.RunMissionsAbandoned => PlayerStats.SanitizeInt(run.MissionsAbandoned),
            AchievementMetric.RunElapsedSeconds => PlayerStats.ToCounter(run.ElapsedSeconds),
            AchievementMetric.RunEarnedCredits => PlayerStats.ToCounter(run.EarnedCredits),
            AchievementMetric.RunMissionRewardCredits => PlayerStats.ToCounter(run.MissionRewardCredits),
            AchievementMetric.RunTradeProfitCredits => PlayerStats.ToCounter(run.TradeProfitCredits),
            AchievementMetric.RunTradeVolumeCredits => PlayerStats.ToCounter(run.TradeVolumeCredits),
            AchievementMetric.RunTradeDeals => PlayerStats.SanitizeInt(run.TradesCount),
            AchievementMetric.RunReputationDelta => PlayerStats.ClampSigned(run.ReputationDelta),
            AchievementMetric.RunRareContracts => PlayerStats.SanitizeInt(run.RareContractsCompleted),
            AchievementMetric.RunCuriositiesDiscovered => PlayerStats.SanitizeInt(run.CuriositiesDiscovered),
            AchievementMetric.RunPlanetsDiscovered => PlayerStats.SanitizeInt(run.PlanetsDiscovered),
            AchievementMetric.RunJumpsMade => PlayerStats.SanitizeInt(run.JumpsMade),
            AchievementMetric.RunDockings => PlayerStats.SanitizeInt(run.Dockings),
            AchievementMetric.RunLandings => PlayerStats.SanitizeInt(run.Landings),
            AchievementMetric.RunCombatWins => PlayerStats.SanitizeInt(run.CombatWins),
            AchievementMetric.RunDisastersSurvived => PlayerStats.SanitizeInt(run.DisastersSurvived),
            AchievementMetric.RunEvacuations => PlayerStats.SanitizeInt(run.Evacuations),
            AchievementMetric.RunCoopPlayers => PlayerStats.SanitizeInt(run.CoopPlayers),
            AchievementMetric.RunCoopPings => PlayerStats.SanitizeInt(run.CoopPings),
            AchievementMetric.RunCoopAssists => PlayerStats.SanitizeInt(run.CoopAssists),
            AchievementMetric.RunRecognitionSeals => PlayerStats.SanitizeInt(run.RecognitionSeals),
            AchievementMetric.RunTipsLeft => PlayerStats.ToCounter(run.TipsLeft),
            AchievementMetric.RunBuffetVisits => PlayerStats.SanitizeInt(run.BuffetVisits),
            AchievementMetric.RunArcadeWins => PlayerStats.SanitizeInt(run.ArcadeWins),
            AchievementMetric.RunGuideArticlesRead => PlayerStats.SanitizeInt(run.GuideArticlesRead),
            AchievementMetric.RunPhotosTaken => PlayerStats.SanitizeInt(run.PhotosTaken),
            AchievementMetric.RunStoryMilestones => PlayerStats.SanitizeInt(run.StoryMilestones),
            AchievementMetric.RunQuietSignalsFound => PlayerStats.SanitizeInt(run.QuietSignalsFound),
            AchievementMetric.RunClosed => run.IsClosed ? 1 : 0,
            AchievementMetric.RunQuotaMet => run.Status == RunStatus.QuotaMet ? 1 : 0,
            AchievementMetric.RunClean => IsCleanRun(run) ? 1 : 0,
            AchievementMetric.RunLongHaul => IsLongHaulRun(run) ? 1 : 0,
            AchievementMetric.RunZeroRefuel => IsZeroRefuelRun(run) ? 1 : 0,
            _ => throw new ArgumentOutOfRangeException(nameof(metric), metric, "Метрика не является рейсовой."),
        };
    }

    /// <summary>Читает значение накопительной метрики из статистики пилота.</summary>
    /// <param name="stats">Статистика пилота.</param>
    /// <param name="metric">Накопительная метрика.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="stats"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если метрика не является накопительной.</exception>
    public static long ReadStatMetric(PlayerStats stats, AchievementMetric metric)
    {
        ArgumentNullException.ThrowIfNull(stats);
        return metric switch
        {
            AchievementMetric.MissionsCompleted => PlayerStats.ClampCounter(stats.MissionsCompleted),
            AchievementMetric.MissionsFailed => PlayerStats.ClampCounter(stats.MissionsFailed),
            AchievementMetric.RunsPlayed => PlayerStats.ClampCounter(stats.RunsPlayed),
            AchievementMetric.RunsQuotaMet => PlayerStats.ClampCounter(stats.RunsQuotaMet),
            AchievementMetric.CleanRuns => PlayerStats.ClampCounter(stats.CleanRuns),
            AchievementMetric.CleanRunStreak => PlayerStats.ClampCounter(stats.CleanRunStreak),
            AchievementMetric.CleanRunStreakBest => PlayerStats.ClampCounter(stats.CleanRunStreakBest),
            AchievementMetric.TotalEarnedCredits => PlayerStats.ClampCounter(stats.TotalEarnedCredits),
            AchievementMetric.TotalMissionRewardCredits => PlayerStats.ClampCounter(stats.TotalMissionRewardCredits),
            AchievementMetric.TotalTradeProfitCredits => PlayerStats.ClampCounter(stats.TotalTradeProfitCredits),
            AchievementMetric.TotalTradeVolumeCredits => PlayerStats.ClampCounter(stats.TotalTradeVolumeCredits),
            AchievementMetric.TradeDeals => PlayerStats.ClampCounter(stats.TradeDeals),
            AchievementMetric.DistinctCommoditiesTraded => BitOperations.PopCount(
                stats.TradedCommodityMask & PlayerStats.MaxCommodityMask),
            AchievementMetric.BestRunEarnedCredits => PlayerStats.ClampCounter(stats.BestRunEarnedCredits),
            AchievementMetric.BestRunTradeProfitCredits => PlayerStats.ClampCounter(stats.BestRunTradeProfitCredits),
            AchievementMetric.BestRunMissionRewardCredits => PlayerStats.ClampCounter(stats.BestRunMissionRewardCredits),
            AchievementMetric.CuriositiesDiscovered => PlayerStats.ClampCounter(stats.CuriositiesDiscovered),
            AchievementMetric.PlanetsDiscovered => PlayerStats.ClampCounter(stats.PlanetsDiscovered),
            AchievementMetric.LongHaulRuns => PlayerStats.ClampCounter(stats.LongHaulRuns),
            AchievementMetric.LongestRunSeconds => PlayerStats.ClampCounter(stats.LongestRunSeconds),
            AchievementMetric.JumpsMade => PlayerStats.ClampCounter(stats.JumpsMade),
            AchievementMetric.Dockings => PlayerStats.ClampCounter(stats.Dockings),
            AchievementMetric.Landings => PlayerStats.ClampCounter(stats.Landings),
            AchievementMetric.RareContractsCompleted => PlayerStats.ClampCounter(stats.RareContractsCompleted),
            AchievementMetric.CombatWins => PlayerStats.ClampCounter(stats.CombatWins),
            AchievementMetric.DisastersSurvived => PlayerStats.ClampCounter(stats.DisastersSurvived),
            AchievementMetric.Evacuations => PlayerStats.ClampCounter(stats.Evacuations),
            AchievementMetric.CoopRuns => PlayerStats.ClampCounter(stats.CoopRuns),
            AchievementMetric.CoopPings => PlayerStats.ClampCounter(stats.CoopPings),
            AchievementMetric.CoopAssists => PlayerStats.ClampCounter(stats.CoopAssists),
            AchievementMetric.GatheringsPlayed => PlayerStats.ClampCounter(stats.GatheringsPlayed),
            AchievementMetric.RecognitionSealsEarned => PlayerStats.ClampCounter(stats.RecognitionSealsEarned),
            AchievementMetric.TipsLeft => PlayerStats.ClampCounter(stats.TipsLeft),
            AchievementMetric.BuffetVisits => PlayerStats.ClampCounter(stats.BuffetVisits),
            AchievementMetric.ArcadeGamesPlayed => PlayerStats.ClampCounter(stats.ArcadeGamesPlayed),
            AchievementMetric.ArcadeWins => PlayerStats.ClampCounter(stats.ArcadeWins),
            AchievementMetric.PhotosTaken => PlayerStats.ClampCounter(stats.PhotosTaken),
            AchievementMetric.GuideArticlesRead => PlayerStats.ClampCounter(stats.GuideArticlesRead),
            AchievementMetric.StoryMilestones => PlayerStats.ClampCounter(stats.StoryMilestones),
            AchievementMetric.QuietSignalsFound => PlayerStats.ClampCounter(stats.QuietSignalsFound),
            AchievementMetric.BlackHoleRamTricks => PlayerStats.ClampCounter(stats.BlackHoleRamTricks),
            AchievementMetric.Crashes => PlayerStats.ClampCounter(stats.Crashes),
            AchievementMetric.PetsPetted => PlayerStats.ClampCounter(stats.PetsPetted),
            AchievementMetric.ContractBoardsViewed => PlayerStats.ClampCounter(stats.ContractBoardsViewed),
            AchievementMetric.TtsLinesHeard => PlayerStats.ClampCounter(stats.TtsLinesHeard),
            AchievementMetric.AlienWordsLearned => PlayerStats.ClampCounter(stats.AlienWordsLearned),
            AchievementMetric.TotalReputationDelta => PlayerStats.ClampSigned(stats.TotalReputationDelta),
            _ => throw new ArgumentOutOfRangeException(nameof(metric), metric, "Метрика не является накопительной."),
        };
    }

    private static long ReadClauseValue(AchievementClause clause, RewardsContext context)
    {
        if (clause.Scope == AchievementScope.Run)
        {
            return context.Run is null ? 0 : ReadRunMetric(context.Run, clause.Metric);
        }

        return ReadStatMetric(context.Stats, clause.Metric);
    }

    private static bool Compare(long value, AchievementComparison comparison, long threshold)
    {
        return comparison switch
        {
            AchievementComparison.AtLeast => value >= threshold,
            AchievementComparison.AtMost => value <= threshold,
            AchievementComparison.Equal => value == threshold,
            _ => false,
        };
    }

    private static bool IsCleanRun(RunSummary run)
        => PlayerStats.SanitizeInt(run.MissionsCompleted) > 0
            && PlayerStats.SanitizeInt(run.MissionsFailed) == 0;

    private static bool IsLongHaulRun(RunSummary run)
    {
        if (!run.IsClosed)
        {
            return false;
        }

        bool elapsedEnough = double.IsFinite(run.ElapsedSeconds)
            && run.ElapsedSeconds >= PlayerStats.LongHaulMinSeconds;
        bool hasResult = PlayerStats.SanitizeInt(run.MissionsCompleted) > 0
            || PlayerStats.ToCounter(run.EarnedCredits) > 0;
        return elapsedEnough && hasResult;
    }

    private static bool IsZeroRefuelRun(RunSummary run)
    {
        if (!run.IsClosed)
        {
            return false;
        }

        bool noRefuel = PlayerStats.ToCounter(run.RefuelSpentCredits) == 0;
        bool hasResult = PlayerStats.SanitizeInt(run.MissionsCompleted) > 0
            || PlayerStats.ToCounter(run.EarnedCredits) > 0;
        return noRefuel && hasResult;
    }
}
