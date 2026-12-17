using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkSpace.Core.Ranks;
using DarkSpace.Core.Sandbox;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты сервиса рангов: степени, пороги, пререквизиты, события, титулы, песочница и детерминизм.</summary>
public sealed class RankServiceTests
{
    private static readonly int[] StandardPoints = { 10, 20, 35, 55, 80 };

    [Fact]
    public void RecordEvent_FirstDegree_PromotesAndAwardsPoints()
    {
        RankService service = RankService.Create(42UL);
        Assert.Equal(1, service.Rank.Rank);
        Assert.Equal(0, service.TotalPoints);
        Assert.Equal("Новичок", service.RankTitle);
        RankBadgeProgress before = service.GetProgress("rank_warlord");
        Assert.Equal(0, before.Degree);
        Assert.Equal(0, before.Counter);
        Assert.Equal(0L, before.CurrentThreshold);
        Assert.Equal(1L, before.NextThreshold);
        Assert.Equal(0.0, before.Ratio, 6);
        Assert.False(before.IsComplete);
        Assert.False(before.IsLocked);

        RankEvaluationResult result = service.RecordEvent(RankEventKind.WarDeclared, 1, 100);

        Assert.True(result.Changed);
        Assert.False(result.SuppressedBySandbox);
        Assert.Single(result.Promotions);
        RankPromotion promotion = result.Promotions[0];
        Assert.Equal("rank_warlord", promotion.BadgeId);
        Assert.Equal("Разжигатель войны", promotion.BadgeName);
        Assert.Equal(RankBadgeCategory.Wars, promotion.Category);
        Assert.Equal(0, promotion.PreviousDegree);
        Assert.Equal(1, promotion.NewDegree);
        Assert.Equal(5, promotion.MaxDegree);
        Assert.Equal(10, promotion.PointsAwarded);
        Assert.Equal(1L, promotion.Threshold);
        Assert.Equal(100L, promotion.GameSecond);
        Assert.False(promotion.UnlockedTitle);
        Assert.Equal(string.Empty, promotion.TitleId);
        Assert.False(promotion.IsComplete);
        Assert.Equal(RankSeeds.PromotionFlourish(service.SeedRoot, "rank_warlord", 1, 100), promotion.FlourishSeed);
        Assert.InRange(promotion.AccentIndex, 0, RankLimits.AccentPaletteSize - 1);
        Assert.Equal(0, result.PreviousPoints);
        Assert.Equal(10, result.TotalPoints);
        Assert.Equal(1, result.PreviousRank.Rank);
        Assert.Equal(1, result.Rank.Rank);
        Assert.False(result.RankUp);
        Assert.Empty(result.RewardsUnlocked);
        Assert.Equal(1L, result.EventCounter);
        Assert.Equal(100L, result.GameSecond);

        Assert.Equal(10, service.TotalPoints);
        Assert.Equal(1, service.GetDegree("rank_warlord"));
        Assert.Equal(1L, service.GetCounter(RankEventKind.WarDeclared));
        Assert.Equal(100L, service.CurrentSecond);
        Assert.Equal(1, service.Rank.Rank);
    }

    [Fact]
    public void RecordEvent_BelowNextThreshold_KeepsDegreeAndUpdatesRatio()
    {
        RankService service = RankService.Create(42UL);
        service.RecordEvent(new RankEvent(RankEventKind.WarDeclared, 1, 10));

        RankEvaluationResult second = service.RecordEvent(RankEventKind.WarDeclared, 1, 12);

        Assert.False(second.Changed);
        Assert.Empty(second.Promotions);
        Assert.Equal(2L, second.EventCounter);
        Assert.Equal(10, second.TotalPoints);
        RankBadgeProgress progress = service.GetProgress("rank_warlord");
        Assert.Equal(1, progress.Degree);
        Assert.Equal(2L, progress.Counter);
        Assert.Equal(1L, progress.CurrentThreshold);
        Assert.Equal(3L, progress.NextThreshold);
        Assert.Equal(0.5, progress.Ratio, 6);
        Assert.Equal(20, progress.NextPoints);
        Assert.Equal(10, progress.Points);
        Assert.Equal(12L, service.CurrentSecond);

        RankEvaluationResult third = service.RecordEvent(RankEventKind.WarDeclared, 1, 15);

        Assert.True(third.Changed);
        Assert.Single(third.Promotions);
        Assert.Equal(1, third.Promotions[0].PreviousDegree);
        Assert.Equal(2, third.Promotions[0].NewDegree);
        Assert.Equal(20, third.Promotions[0].PointsAwarded);
        Assert.Equal(30, service.TotalPoints);
        Assert.Equal(2, service.GetDegree("rank_warlord"));
        RankBadgeProgress afterThird = service.GetProgress("rank_warlord");
        Assert.Equal(3L, afterThird.CurrentThreshold);
        Assert.Equal(7L, afterThird.NextThreshold);
        Assert.Equal(3L, afterThird.Counter);
        Assert.Equal(0.0, afterThird.Ratio, 6);
    }

    [Fact]
    public void RecordEvent_LargeJump_PromotesAllReachedDegreesWithTitleAndRankUp()
    {
        RankService service = RankService.Create(777UL);

        RankEvaluationResult result = service.RecordEvent(RankEventKind.WarDeclared, 30, 500);

        Assert.True(result.Changed);
        Assert.Equal(5, result.Promotions.Count);
        for (int i = 0; i < 5; i++)
        {
            RankPromotion promotion = result.Promotions[i];
            Assert.Equal("rank_warlord", promotion.BadgeId);
            Assert.Equal(i, promotion.PreviousDegree);
            Assert.Equal(i + 1, promotion.NewDegree);
            Assert.Equal(StandardPoints[i], promotion.PointsAwarded);
            Assert.Equal(i == 4, promotion.UnlockedTitle);
            Assert.Equal(i == 4, promotion.IsComplete);
            Assert.Equal(i == 4 ? "rank_warlord_title" : string.Empty, promotion.TitleId);
            Assert.Equal(i == 4 ? "Разжигатель войны" : string.Empty, promotion.Title);
            Assert.Equal(500L, promotion.GameSecond);
            Assert.Equal(
                RankSeeds.PromotionFlourish(service.SeedRoot, "rank_warlord", i + 1, 500),
                promotion.FlourishSeed);
        }

        Assert.Equal(0, result.PreviousPoints);
        Assert.Equal(200, result.TotalPoints);
        Assert.Equal(1, result.PreviousRank.Rank);
        Assert.Equal(3, result.Rank.Rank);
        Assert.Equal("Ветеран", result.Rank.Name);
        Assert.True(result.RankUp);
        Assert.Equal(3, result.RewardsUnlocked.Count);
        Assert.Equal("rank_warlord_title", result.RewardsUnlocked[0].Id);
        Assert.Equal(RankRewardKind.BadgeTitle, result.RewardsUnlocked[0].Kind);
        Assert.Equal("Разжигатель войны", result.RewardsUnlocked[0].Title);
        Assert.True(result.RewardsUnlocked[0].IsUnlocked);
        Assert.Equal("rank_tier_2_title", result.RewardsUnlocked[1].Id);
        Assert.Equal(RankRewardKind.RankTitle, result.RewardsUnlocked[1].Kind);
        Assert.Equal("Искатель", result.RewardsUnlocked[1].Title);
        Assert.Equal("rank_tier_3_title", result.RewardsUnlocked[2].Id);
        Assert.Equal("Ветеран", result.RewardsUnlocked[2].Title);
        Assert.Equal(30L, result.EventCounter);

        Assert.Equal(200, service.TotalPoints);
        Assert.Equal(5, service.GetDegree("rank_warlord"));
        Assert.Equal(3, service.Rank.Rank);
        RankBadgeProgress progress = service.GetProgress("rank_warlord");
        Assert.True(progress.IsComplete);
        Assert.Equal(1.0, progress.Ratio, 6);
        Assert.Equal(200, progress.Points);
        Assert.Equal(0, progress.NextPoints);
        Assert.True(progress.TitleUnlocked);
        Assert.Equal(200, service.GetAllProgress().Sum(p => p.Points));
        Assert.Equal(31, service.GetAllProgress().Count);
    }

    [Fact]
    public void RecordEvent_AtMax_DoesNotDuplicatePointsOrPromotions()
    {
        RankService service = RankService.Create(42UL);
        service.RecordEvent(RankEventKind.WarDeclared, 30, 100);

        RankEvaluationResult overflow = service.RecordEvent(RankEventKind.WarDeclared, 100, 200);

        Assert.False(overflow.Changed);
        Assert.Empty(overflow.Promotions);
        Assert.Empty(overflow.RewardsUnlocked);
        Assert.False(overflow.RankUp);
        Assert.Equal(200, overflow.PreviousPoints);
        Assert.Equal(200, overflow.TotalPoints);
        Assert.Equal(130L, overflow.EventCounter);
        Assert.Equal(5, service.GetDegree("rank_warlord"));
        Assert.Equal(200, service.TotalPoints);
        Assert.Equal(130L, service.GetCounter(RankEventKind.WarDeclared));
        Assert.Equal(200L, service.CurrentSecond);
    }

    [Fact]
    public void RecordEvent_NonPositiveAmount_IsIgnoredAndUpdatesSecondSafely()
    {
        RankService service = RankService.Create(42UL);

        RankEvaluationResult zero = service.RecordEvent(RankEventKind.WarDeclared, 0, -50);
        RankEvaluationResult negative = service.RecordEvent(RankEventKind.WarDeclared, -5, -10);

        Assert.False(zero.Changed);
        Assert.False(negative.Changed);
        Assert.False(zero.SuppressedBySandbox);
        Assert.Equal(0L, zero.EventCounter);
        Assert.Equal(0, service.TotalPoints);
        Assert.Equal(0, service.GetDegree("rank_warlord"));
        Assert.Equal(0L, service.GetCounter(RankEventKind.WarDeclared));
        Assert.Equal(0L, service.CurrentSecond);

        RankEvaluationResult promoted = service.RecordEvent(RankEventKind.WarDeclared, 1, -99);

        Assert.True(promoted.Changed);
        Assert.Equal(0L, promoted.GameSecond);
        Assert.Equal(0L, promoted.Promotions[0].GameSecond);
        Assert.Equal(0L, service.CurrentSecond);
    }

    [Fact]
    public void RecordEvent_HugeAmount_ClampsToLimitsWithoutOverflow()
    {
        RankService service = RankService.Create(42UL);

        RankEvaluationResult first = service.RecordEvent(RankEventKind.TradeDealClosed, long.MaxValue, 10);
        Assert.Equal(RankLimits.MaxEventAmount, first.EventCounter);
        Assert.Equal(RankLimits.MaxEventAmount, service.GetCounter(RankEventKind.TradeDealClosed));
        Assert.Equal(5, service.GetDegree("rank_merchant"));
        Assert.Equal(200, service.TotalPoints);

        RankEvaluationResult second = service.RecordEvent(RankEventKind.TradeDealClosed, long.MaxValue, 20);
        Assert.Equal(RankLimits.MaxCounter, second.EventCounter);
        Assert.Equal(RankLimits.MaxCounter, service.GetCounter(RankEventKind.TradeDealClosed));
        Assert.False(second.Changed);
        Assert.Equal(200, service.TotalPoints);
        Assert.Equal(5, service.GetDegree("rank_merchant"));
    }

    [Fact]
    public void UnknownEvents_ThrowArgumentOutOfRange()
    {
        RankService service = RankService.Create(42UL);

        Assert.Throws<ArgumentOutOfRangeException>(() => service.RecordEvent((RankEventKind)0));
        Assert.Throws<ArgumentOutOfRangeException>(() => service.RecordEvent((RankEventKind)999));
        Assert.Throws<ArgumentOutOfRangeException>(() => service.RecordEvent(new RankEvent((RankEventKind)0, 1, 0)));
        Assert.Throws<ArgumentOutOfRangeException>(() => service.GetCounter((RankEventKind)0));
        Assert.Throws<ArgumentOutOfRangeException>(() => service.GetCounter((RankEventKind)999));
        Assert.Throws<ArgumentOutOfRangeException>(() => service.GetProgress("missing"));
        Assert.Throws<ArgumentNullException>(() => service.GetProgress(null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => service.IsPrerequisiteMet("missing"));
        Assert.Equal(0, service.GetDegree("missing"));
        Assert.Equal(0, service.GetDegree(null));
        Assert.Equal(0, service.GetDegree(string.Empty));
        Assert.Equal(42UL, service.WorldSeed);
    }

    [Fact]
    public void Prerequisites_LockAndThenRetroactivelyPromoteAcrossPasses()
    {
        RankService service = RankService.Create(42UL);
        RankBadgeProgress tycoon = service.GetProgress("rank_tycoon");
        Assert.True(tycoon.IsLocked);
        Assert.False(tycoon.PrerequisiteMet);
        Assert.Equal("rank_merchant", tycoon.PrerequisiteBadgeId);
        Assert.Equal("Купец", tycoon.PrerequisiteName);
        Assert.Equal(2, tycoon.PrerequisiteMinDegree);
        Assert.Equal(0, tycoon.PrerequisiteCurrentDegree);
        Assert.False(service.IsPrerequisiteMet("rank_tycoon"));
        Assert.True(service.IsPrerequisiteMet("rank_merchant"));

        // Порог прибыли достигнут, но без 2-й степени «Купца» знак закрыт.
        RankEvaluationResult locked = service.RecordEvent(RankEventKind.TradeProfitEarned, 1_000, 10);
        Assert.False(locked.Changed);
        Assert.Equal(0, service.GetDegree("rank_tycoon"));
        Assert.Equal(1_000L, service.GetCounter(RankEventKind.TradeProfitEarned));
        RankBadgeProgress blocked = service.GetProgress("rank_tycoon");
        Assert.True(blocked.IsLocked);
        Assert.Equal(1.0, blocked.Ratio, 6);
        Assert.Equal(0, service.TotalPoints);

        // 1-я степень «Купца» ещё не открывает «Магната».
        RankEvaluationResult oneMerchant = service.RecordEvent(RankEventKind.TradeDealClosed, 1, 20);
        Assert.True(oneMerchant.Changed);
        Assert.Equal(1, service.GetDegree("rank_merchant"));
        Assert.Equal(0, service.GetDegree("rank_tycoon"));
        Assert.False(service.IsPrerequisiteMet("rank_tycoon"));
        Assert.Equal(10, service.TotalPoints);

        // 2-я степень «Купца» открывает «Магната»; накопленный счётчик прибыли сразу даёт 1-ю степень.
        RankEvaluationResult chained = service.RecordEvent(RankEventKind.TradeDealClosed, 4, 30);
        Assert.True(chained.Changed);
        Assert.Equal(2, chained.Promotions.Count);
        Assert.Equal(("rank_merchant", 2), (chained.Promotions[0].BadgeId, chained.Promotions[0].NewDegree));
        Assert.Equal(("rank_tycoon", 1), (chained.Promotions[1].BadgeId, chained.Promotions[1].NewDegree));
        Assert.Equal(2, service.GetDegree("rank_merchant"));
        Assert.Equal(1, service.GetDegree("rank_tycoon"));
        Assert.Equal(40, service.TotalPoints);
        Assert.True(service.IsPrerequisiteMet("rank_tycoon"));
        RankBadgeProgress unlocked = service.GetProgress("rank_tycoon");
        Assert.False(unlocked.IsLocked);
        Assert.Equal(2, unlocked.PrerequisiteCurrentDegree);
        Assert.Equal(1_000L, unlocked.CurrentThreshold);
        Assert.Equal(10_000L, unlocked.NextThreshold);
    }

    [Fact]
    public void Prerequisites_ChainUnlocksAllReachedDegreesInOneEvent()
    {
        RankService service = RankService.Create(99UL);

        RankEvaluationResult locked = service.RecordEvent(RankEventKind.WarWon, 20, 10);
        Assert.False(locked.Changed);
        Assert.Equal(0, service.GetDegree("rank_war_hero"));
        Assert.True(service.GetProgress("rank_war_hero").IsLocked);

        RankEvaluationResult cascade = service.RecordEvent(RankEventKind.WarDeclared, 1, 20);
        Assert.True(cascade.Changed);
        Assert.Equal(6, cascade.Promotions.Count);
        Assert.Equal("rank_warlord", cascade.Promotions[0].BadgeId);
        Assert.Equal(1, cascade.Promotions[0].NewDegree);
        for (int i = 1; i < cascade.Promotions.Count; i++)
        {
            Assert.Equal("rank_war_hero", cascade.Promotions[i].BadgeId);
            Assert.Equal(i, cascade.Promotions[i].NewDegree);
        }

        Assert.Equal(5, service.GetDegree("rank_war_hero"));
        Assert.Equal(210, service.TotalPoints);
        Assert.Equal(3, service.Rank.Rank);
        Assert.True(service.GetProgress("rank_war_hero").IsComplete);
        Assert.True(service.GetProgress("rank_war_hero").TitleUnlocked);

        // «Ныряльщик бездны» требует 2-й степени «Ходока по Аттракторам».
        RankService attractor = RankService.Create(99UL);
        Assert.False(attractor.RecordEvent(RankEventKind.AttractorDeepCleared, 1, 1).Changed);
        RankEvaluationResult walker = attractor.RecordEvent(RankEventKind.AttractorGalaxyVisited, 3, 2);
        Assert.True(walker.Changed);
        Assert.Equal(3, walker.Promotions.Count);
        Assert.Equal("rank_attractor_walker", walker.Promotions[0].BadgeId);
        Assert.Equal(1, walker.Promotions[0].NewDegree);
        Assert.Equal("rank_attractor_walker", walker.Promotions[1].BadgeId);
        Assert.Equal(2, walker.Promotions[1].NewDegree);
        Assert.Equal("rank_abyss_diver", walker.Promotions[2].BadgeId);
        Assert.Equal(1, walker.Promotions[2].NewDegree);
    }

    [Fact]
    public void Evaluate_RepairsDegreesFromCountersAndIsIdempotent()
    {
        var state = new RankSaveState
        {
            SchemaVersion = RankSaveState.CurrentSchemaVersion,
            ContentVersion = RankBadgeCatalog.ContentVersion,
            WorldSeed = 42UL,
            SandboxIsolated = false,
            CurrentSecond = 100L,
            ActiveTitleId = string.Empty,
            Counters = new List<RankCounterEntry>
            {
                new() { Event = RankEventKind.WarDeclared, Value = 7L },
            },
            Badges = new List<RankBadgeEntry>
            {
                new() { BadgeId = "rank_warlord", Degree = 1, UnlockedAtSecond = 5L },
            },
        };
        RankService service = RankService.FromState(state);
        Assert.Equal(1, service.GetDegree("rank_warlord"));
        Assert.Equal(10, service.TotalPoints);

        RankEvaluationResult repaired = service.Evaluate(200);

        Assert.True(repaired.Changed);
        Assert.Equal(2, repaired.Promotions.Count);
        Assert.Equal(2, repaired.Promotions[0].NewDegree);
        Assert.Equal(3, repaired.Promotions[1].NewDegree);
        Assert.Equal(200L, repaired.Promotions[0].GameSecond);
        Assert.Equal(65, service.TotalPoints);
        Assert.Equal(3, service.GetDegree("rank_warlord"));
        Assert.Equal(200L, service.CurrentSecond);

        RankEvaluationResult again = service.Evaluate(300);
        Assert.False(again.Changed);
        Assert.Equal(65, again.TotalPoints);
        Assert.Equal(300L, service.CurrentSecond);
    }

    [Fact]
    public void SpecialBadges_AreSingleDegreeAndCapAtOne()
    {
        RankService service = RankService.Create(42UL);
        string[] exceptional =
        {
            RankBadgeCatalog.SharperBadgeId,
            RankBadgeCatalog.PlayingWithFireBadgeId,
            RankBadgeCatalog.EradicationBadgeId,
            RankBadgeCatalog.CaptainBadgeId,
        };

        foreach (string id in exceptional)
        {
            RankBadgeDefinition def = RankBadgeCatalog.Get(id);
            RankEvaluationResult first = service.RecordEvent(def.EventKind, 5, 10);
            Assert.True(first.Changed);
            Assert.Single(first.Promotions);
            Assert.True(first.Promotions[0].UnlockedTitle);
            Assert.Equal(1, first.Promotions[0].NewDegree);
            Assert.Equal(50, first.Promotions[0].PointsAwarded);
            Assert.Equal(1, service.GetDegree(id));
            RankBadgeProgress progress = service.GetProgress(id);
            Assert.True(progress.IsExceptional);
            Assert.Equal(1, progress.MaxDegree);
            Assert.True(progress.IsComplete);
            Assert.Equal(1.0, progress.Ratio, 6);
            Assert.True(progress.TitleUnlocked);

            int pointsBefore = service.TotalPoints;
            RankEvaluationResult second = service.RecordEvent(def.EventKind, 5, 20);
            Assert.False(second.Changed);
            Assert.Equal(1, service.GetDegree(id));
            Assert.Equal(pointsBefore, service.TotalPoints);
        }

        Assert.Equal(200, service.TotalPoints);
    }

    [Fact]
    public void Titles_UnlockByBadgeMaxDegreeAndRank_AndCanBeEquipped()
    {
        RankService service = RankService.Create(42UL);
        Assert.Equal(RankBadgeCatalog.Count + RankTiers.Count, service.GetRewards().Count);
        Assert.True(service.IsRewardUnlocked("rank_tier_1_title"));
        Assert.False(service.IsRewardUnlocked("rank_tier_2_title"));
        Assert.False(service.IsRewardUnlocked("rank_warlord_title"));
        Assert.False(service.IsRewardUnlocked("missing"));
        Assert.False(service.IsRewardUnlocked(null));
        Assert.Single(service.GetUnlockedRewards());
        Assert.Equal("rank_tier_1_title", service.GetUnlockedRewards()[0].Id);

        Assert.False(service.SetActiveTitle("rank_warlord_title"));
        Assert.False(service.SetActiveTitle("missing"));
        Assert.Equal(string.Empty, service.ActiveTitleId);
        Assert.Null(service.ActiveTitle);

        Assert.True(service.SetActiveTitle("rank_tier_1_title"));
        Assert.Equal("rank_tier_1_title", service.ActiveTitleId);
        Assert.NotNull(service.ActiveTitle);
        Assert.Equal("Новичок", service.ActiveTitle!.Title);
        Assert.True(service.GetRewards().Single(r => r.Id == "rank_tier_1_title").IsActive);
        Assert.False(service.GetRewards().Single(r => r.Id == "rank_tier_2_title").IsActive);

        Assert.True(service.SetActiveTitle(null));
        Assert.Equal(string.Empty, service.ActiveTitleId);
        Assert.Null(service.ActiveTitle);
        Assert.True(service.SetActiveTitle("rank_tier_1_title"));
        Assert.True(service.SetActiveTitle(string.Empty));
        Assert.Equal(string.Empty, service.ActiveTitleId);

        service.RecordEvent(RankEventKind.WarDeclared, 30, 50);
        Assert.True(service.IsRewardUnlocked("rank_warlord_title"));
        Assert.True(service.IsRewardUnlocked("rank_tier_2_title"));
        Assert.True(service.IsRewardUnlocked("rank_tier_3_title"));
        Assert.False(service.IsRewardUnlocked("rank_tier_4_title"));
        Assert.Equal(4, service.GetUnlockedRewards().Count);
        Assert.True(service.SetActiveTitle("rank_warlord_title"));
        Assert.Equal("rank_warlord_title", service.ActiveTitleId);
        Assert.Equal("Разжигатель войны", service.ActiveTitle!.Title);
        Assert.True(service.GetRewards().Single(r => r.Id == "rank_warlord_title").IsActive);
        Assert.False(service.GetRewards().Single(r => r.Id == "rank_tier_3_title").IsActive);
    }

    [Fact]
    public void Sandbox_SuppressesProgressAndIsolatesSaves()
    {
        SandboxConfig sandbox = SandboxConfig.CreateEnabled(42UL, SandboxRules.CreateDefault(), "test");
        RankService sandboxService = RankService.Create(42UL, sandbox);
        Assert.True(sandboxService.IsSandboxIsolated);

        RankEvaluationResult suppressed = sandboxService.RecordEvent(RankEventKind.WarDeclared, 100, 10);
        Assert.True(suppressed.SuppressedBySandbox);
        Assert.False(suppressed.Changed);
        Assert.Empty(suppressed.Promotions);
        Assert.Empty(suppressed.RewardsUnlocked);
        Assert.Equal(0, suppressed.TotalPoints);
        Assert.Equal(0L, suppressed.EventCounter);
        Assert.Equal(0, sandboxService.GetDegree("rank_warlord"));
        Assert.Equal(0L, sandboxService.GetCounter(RankEventKind.WarDeclared));
        Assert.Equal(0, sandboxService.TotalPoints);
        Assert.Equal(1, sandboxService.Rank.Rank);
        Assert.Equal(0L, sandboxService.CurrentSecond);

        RankEvaluationResult evaluate = sandboxService.Evaluate(20);
        Assert.True(evaluate.SuppressedBySandbox);
        Assert.False(evaluate.Changed);
        Assert.Equal(0, sandboxService.TotalPoints);

        RankSaveState captured = sandboxService.CaptureState();
        Assert.True(captured.SandboxIsolated);
        Assert.Empty(captured.Counters!);
        Assert.Empty(captured.Badges!);
        string sandboxJson = sandboxService.ToJson();
        Assert.Contains("\"sandboxIsolated\": true", sandboxJson, StringComparison.Ordinal);

        Assert.Throws<InvalidDataException>(() => RankService.FromJson(sandboxJson));
        Assert.False(RankService.TryFromJson(sandboxJson, out RankService? leaked));
        Assert.Null(leaked);
        Assert.Throws<InvalidDataException>(() => RankService.FromState(captured));

        RankService restoredSandbox = RankService.FromJson(sandboxJson, sandbox);
        Assert.True(restoredSandbox.IsSandboxIsolated);
        Assert.True(restoredSandbox.RecordEvent(RankEventKind.WarDeclared).SuppressedBySandbox);
        Assert.Equal(0, restoredSandbox.GetDegree("rank_warlord"));

        RankService normal = RankService.Create(42UL);
        RankEvaluationResult normalResult = normal.RecordEvent(RankEventKind.WarDeclared, 1, 5);
        Assert.False(normalResult.SuppressedBySandbox);
        Assert.True(normalResult.Changed);
        string normalJson = normal.ToJson();
        Assert.Contains("\"sandboxIsolated\": false", normalJson, StringComparison.Ordinal);

        Assert.Throws<InvalidDataException>(() => RankService.FromJson(normalJson, sandbox));
        Assert.False(RankService.TryFromJson(normalJson, out RankService? blocked, sandbox));
        Assert.Null(blocked);

        SandboxConfig disabled = SandboxConfig.CreateDisabled(42UL);
        RankService normalRestored = RankService.FromJson(normalJson, disabled);
        Assert.False(normalRestored.IsSandboxIsolated);
        Assert.Equal(10, normalRestored.TotalPoints);
        Assert.Equal(1, normalRestored.GetDegree("rank_warlord"));

        RankService nullSandbox = RankService.Create(42UL, null);
        Assert.False(nullSandbox.IsSandboxIsolated);
        Assert.True(nullSandbox.RecordEvent(RankEventKind.WarDeclared).Changed);
    }

    [Fact]
    public void Determinism_SameSeedAndEvents_ProduceIdenticalStateAndFlourish()
    {
        RankService first = RankService.Create(2026UL);
        RankService second = RankService.Create(2026UL);
        RankEventKind[] sequence =
        {
            RankEventKind.WarDeclared,
            RankEventKind.AllianceFormed,
            RankEventKind.TradeDealClosed,
            RankEventKind.WarWon,
            RankEventKind.TradeProfitEarned,
            RankEventKind.CaptainPromoted,
        };
        long[] amounts = { 15, 4, 20, 3, 50_000, 1 };
        long secondClock = 100;
        for (int i = 0; i < sequence.Length; i++)
        {
            RankEvaluationResult a = first.RecordEvent(sequence[i], amounts[i], secondClock);
            RankEvaluationResult b = second.RecordEvent(sequence[i], amounts[i], secondClock);
            Assert.Equal(a.Changed, b.Changed);
            Assert.Equal(a.TotalPoints, b.TotalPoints);
            Assert.Equal(a.Rank.Rank, b.Rank.Rank);
            Assert.Equal(a.Promotions.Count, b.Promotions.Count);
            for (int p = 0; p < a.Promotions.Count; p++)
            {
                Assert.Equal(a.Promotions[p].BadgeId, b.Promotions[p].BadgeId);
                Assert.Equal(a.Promotions[p].NewDegree, b.Promotions[p].NewDegree);
                Assert.Equal(a.Promotions[p].FlourishSeed, b.Promotions[p].FlourishSeed);
                Assert.Equal(a.Promotions[p].AccentIndex, b.Promotions[p].AccentIndex);
            }

            secondClock += 17;
        }

        Assert.Equal(first.ToJson(), second.ToJson());
        Assert.Equal(first.TotalPoints, second.TotalPoints);
        Assert.Equal(first.Rank.Rank, second.Rank.Rank);
        Assert.Equal(first.SeedRoot, second.SeedRoot);

        RankService otherWorld = RankService.Create(2027UL);
        Assert.NotEqual(first.SeedRoot, otherWorld.SeedRoot);
        Assert.True(otherWorld.RecordEvent(RankEventKind.WarDeclared, 1, 100).Changed);
        Assert.NotEqual(
            RankSeeds.PromotionFlourish(first.SeedRoot, "rank_warlord", 1, 100),
            RankSeeds.PromotionFlourish(otherWorld.SeedRoot, "rank_warlord", 1, 100));
    }

    [Fact]
    public void UiModel_ReflectsProgressRankLockAndTitles()
    {
        RankService service = RankService.Create(42UL);
        RankBadgesUiModel empty = RankBadgesUiModel.From(service);
        Assert.Equal(42UL, empty.WorldSeed);
        Assert.Equal(0, empty.TotalPoints);
        Assert.Equal(1, empty.RankNumber);
        Assert.Equal(10, empty.MaxRank);
        Assert.Equal("Новичок", empty.RankTitle);
        Assert.Equal(string.Empty, empty.ActiveTitle);
        Assert.False(empty.SandboxIsolated);
        Assert.Equal(0, empty.RankProgressPermille);
        Assert.Equal(60, empty.PointsToNextRank);
        Assert.Contains("60", empty.RankProgressText, StringComparison.Ordinal);
        Assert.Equal(RankBadgeCatalog.Count, empty.Cards.Count);
        foreach (RankBadgeCardUi card in empty.Cards)
        {
            Assert.False(string.IsNullOrWhiteSpace(card.BadgeId));
            Assert.False(string.IsNullOrWhiteSpace(card.Name));
            Assert.False(string.IsNullOrWhiteSpace(card.Glyph));
            Assert.False(string.IsNullOrWhiteSpace(card.CategoryTitle));
            Assert.False(string.IsNullOrWhiteSpace(card.CriteriaText));
            Assert.False(string.IsNullOrWhiteSpace(card.PrerequisiteText));
            Assert.False(string.IsNullOrWhiteSpace(card.RewardText));
            Assert.False(string.IsNullOrWhiteSpace(card.ProgressText));
            Assert.Equal(0, card.Degree);
            Assert.False(card.IsComplete);
            Assert.InRange(card.AccentIndex, 0, RankLimits.AccentPaletteSize - 1);
        }

        RankBadgeCardUi tycoon = empty.Cards.Single(c => c.BadgeId == "rank_tycoon");
        Assert.True(tycoon.IsLocked);
        Assert.Contains("Купец", tycoon.PrerequisiteText, StringComparison.Ordinal);
        Assert.Contains("2-й степени", tycoon.PrerequisiteText, StringComparison.Ordinal);
        Assert.False(empty.Cards.Single(c => c.BadgeId == "rank_warlord").IsLocked);

        service.RecordEvent(RankEventKind.WarDeclared, 1, 10);
        service.RecordEvent(RankEventKind.WarDeclared, 1, 12);
        RankBadgesUiModel model = RankBadgesUiModel.From(service);
        Assert.Equal(10, model.TotalPoints);
        Assert.Equal(1, model.RankNumber);
        Assert.Equal(50, model.PointsToNextRank);
        Assert.InRange(model.RankProgressPermille, 165, 170);
        RankBadgeCardUi warlord = model.Cards.Single(c => c.BadgeId == "rank_warlord");
        Assert.Equal(1, warlord.Degree);
        Assert.Equal(5, warlord.MaxDegree);
        Assert.Equal(2L, warlord.Counter);
        Assert.Equal(3L, warlord.NextThreshold);
        Assert.Equal(500, warlord.ProgressPermille);
        Assert.Equal("1 / 5 · 2 / 3", warlord.ProgressText);
        Assert.Contains("объявленные войны: 2 / 3", warlord.CriteriaText, StringComparison.Ordinal);
        Assert.Equal(10, warlord.Points);
        Assert.Equal(20, warlord.NextPoints);
        Assert.False(warlord.TitleUnlocked);

        service.RecordEvent(RankEventKind.WarDeclared, 30, 50);
        Assert.True(service.SetActiveTitle("rank_warlord_title"));
        RankBadgesUiModel maxed = RankBadgesUiModel.From(service);
        Assert.Equal(200, maxed.TotalPoints);
        Assert.Equal(3, maxed.RankNumber);
        Assert.Equal("Ветеран", maxed.RankTitle);
        Assert.Equal("rank_warlord_title", maxed.ActiveTitleId);
        Assert.Equal("Разжигатель войны", maxed.ActiveTitle);
        RankBadgeCardUi complete = maxed.Cards.Single(c => c.BadgeId == "rank_warlord");
        Assert.True(complete.IsComplete);
        Assert.True(complete.TitleUnlocked);
        Assert.Equal(1000, complete.ProgressPermille);
        Assert.Equal("5 / 5 · максимум", complete.ProgressText);
        Assert.Equal(0, complete.NextPoints);

        SandboxConfig sandbox = SandboxConfig.CreateEnabled(42UL, SandboxRules.CreateDefault(), "test");
        RankBadgesUiModel sandboxModel = RankBadgesUiModel.From(RankService.Create(42UL, sandbox));
        Assert.True(sandboxModel.SandboxIsolated);
        Assert.Equal(0, sandboxModel.TotalPoints);
    }
}
