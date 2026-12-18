using System;
using System.Collections.Generic;
using DarkSpace.Core.Rewards;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты каталога достижений: дубликаты, валидность условий, награды и покрытие.</summary>
public sealed class RewardsCatalogTests
{
    [Fact]
    public void Catalog_IsValid_HasAtLeastThirtyAchievements_AndUniqueIdsAndRewards()
    {
        IReadOnlyList<string> errors = RewardCatalog.Validate();
        Assert.Empty(errors);
        Assert.True(RewardCatalog.Count >= 30, $"Ожидалось 30+ достижений, а их {RewardCatalog.Count}.");
        Assert.Equal(AchievementCatalog.All.Count, RewardCatalog.Count);

        var ids = new HashSet<string>(StringComparer.Ordinal);
        var rewardIds = new HashSet<string>(StringComparer.Ordinal);
        var glyphs = new HashSet<string>(StringComparer.Ordinal);
        foreach (AchievementDefinition definition in RewardCatalog.All)
        {
            Assert.True(ids.Add(definition.Id), $"Дубликат id: {definition.Id}");
            Assert.True(rewardIds.Add(definition.Reward.Id), $"Дубликат награды: {definition.Reward.Id}");
            Assert.True(glyphs.Add(definition.Glyph), $"Дубликат глифа: {definition.Glyph}");
            Assert.False(string.IsNullOrWhiteSpace(definition.Title));
            Assert.False(string.IsNullOrWhiteSpace(definition.Description));
            Assert.False(string.IsNullOrWhiteSpace(definition.Criterion));
            Assert.Equal(definition, RewardCatalog.Get(definition.Id));
            Assert.Equal(definition.Reward, RewardCatalog.GetReward(definition.Reward.Id));
            Assert.Equal(definition.Id, RewardCatalog.GetOwnerAchievementId(definition.Reward.Id));
            Assert.NotEmpty(definition.Clauses);
            Assert.NotNull(definition.Reward);
        }

        Assert.Equal(RewardCatalog.Titles.Count + RewardCatalog.Frames.Count + RewardCatalog.Records.Count, RewardCatalog.Count);
        Assert.NotEmpty(RewardCatalog.Titles);
        Assert.NotEmpty(RewardCatalog.Frames);
        Assert.NotEmpty(RewardCatalog.Records);
    }

    [Fact]
    public void Catalog_CoversEveryCategoryAndTier_AndContainsSecretStoryRecord()
    {
        var categories = new HashSet<AchievementCategory>();
        var tiers = new HashSet<AchievementTier>();
        bool hasSecret = false;
        foreach (AchievementDefinition definition in AchievementCatalog.All)
        {
            categories.Add(definition.Category);
            tiers.Add(definition.Tier);
            if (definition.IsSecret)
            {
                hasSecret = true;
                Assert.True(
                    definition.Category is AchievementCategory.Main or AchievementCategory.Jokes or AchievementCategory.Hardcore,
                    $"{definition.Id}: секрет должен быть в основной, рофловой или хардкорной ветке.");
            }
        }

        foreach (AchievementCategory category in Enum.GetValues<AchievementCategory>())
        {
            Assert.Contains(category, categories);
        }

        foreach (AchievementTier tier in Enum.GetValues<AchievementTier>())
        {
            Assert.Contains(tier, tiers);
            Assert.NotEqual("—", RewardCatalog.TierName(tier));
        }

        Assert.True(hasSecret);
        Assert.Equal("—", RewardCatalog.TierName((AchievementTier)999));
        Assert.Equal(new[] { "Бронза", "Серебро", "Золото", "Легендарка" }, new[]
        {
            RewardCatalog.TierName(AchievementTier.Bronze),
            RewardCatalog.TierName(AchievementTier.Silver),
            RewardCatalog.TierName(AchievementTier.Gold),
            RewardCatalog.TierName(AchievementTier.Legendary),
        });
    }

    [Fact]
    public void Catalog_RewardsAreCosmeticOnly_WithLookupHelpers()
    {
        Assert.False(RewardCatalog.GrantsGameplayPower);
        Assert.False(RewardCatalog.HasFomoMechanics);
        Assert.Equal(
            new[] { RewardKind.Title, RewardKind.Frame, RewardKind.Record },
            Enum.GetValues<RewardKind>());

        foreach (AchievementDefinition definition in AchievementCatalog.All)
        {
            AchievementReward reward = definition.Reward;
            switch (reward.Kind)
            {
                case RewardKind.Title:
                    Assert.Equal(reward, RewardCatalog.GetTitle(reward.Id));
                    Assert.Null(RewardCatalog.GetFrame(reward.Id));
                    Assert.Null(RewardCatalog.GetRecord(reward.Id));
                    break;
                case RewardKind.Frame:
                    Assert.Equal(reward, RewardCatalog.GetFrame(reward.Id));
                    Assert.Null(RewardCatalog.GetTitle(reward.Id));
                    Assert.Null(RewardCatalog.GetRecord(reward.Id));
                    break;
                case RewardKind.Record:
                    Assert.Equal(reward, RewardCatalog.GetRecord(reward.Id));
                    Assert.Null(RewardCatalog.GetTitle(reward.Id));
                    Assert.Null(RewardCatalog.GetFrame(reward.Id));
                    break;
                default:
                    Assert.Fail($"Неожиданный вид награды: {reward.Kind}");
                    break;
            }
        }

        Assert.Null(RewardCatalog.Get(null));
        Assert.Null(RewardCatalog.Get(""));
        Assert.Null(RewardCatalog.Get("missing"));
        Assert.Null(RewardCatalog.GetReward(null));
        Assert.Null(RewardCatalog.GetTitle(null));
        Assert.Null(RewardCatalog.GetFrame("nope"));
        Assert.Null(RewardCatalog.GetRecord("nope"));
        Assert.Null(RewardCatalog.GetOwnerAchievementId(null));
        Assert.Null(RewardCatalog.GetOwnerAchievementId("missing"));
    }

    [Fact]
    public void EveryDefinition_HasValidSatisfiableConditions_AndFailsOnEmptyContext()
    {
        RewardsContext empty = RewardsTestKit.Context();
        foreach (AchievementDefinition definition in AchievementCatalog.All)
        {
            var errors = new List<string>();
            Assert.True(definition.Validate(errors), $"{definition.Id}: {string.Join("; ", errors)}");
            Assert.False(
                AchievementEvaluator.IsSatisfied(definition, empty),
                $"{definition.Id} не должно выполняться на пустом контексте.");

            AchievementProgress progress = AchievementEvaluator.Evaluate(definition, empty);
            Assert.False(progress.IsSatisfied);
            Assert.Equal(0, progress.Current);
            Assert.Equal(0, progress.Ratio);
            Assert.Equal(progress.Target, progress.Remaining);

            RewardsContext satisfying = RewardsTestKit.SatisfyingContext(definition);
            AchievementProgress done = AchievementEvaluator.Evaluate(definition, satisfying);
            Assert.True(done.IsSatisfied, $"{definition.Id} должно быть выполнимо.");
            Assert.True(done.IsCompleted);
            Assert.Equal(done.Target, done.Current);
            Assert.Equal(1.0, done.Ratio);
            Assert.Equal(0, done.Remaining);

            AchievementProgress unlocked = AchievementEvaluator.Evaluate(definition, empty, isUnlocked: true);
            Assert.True(unlocked.IsCompleted);
            Assert.Equal(unlocked.Target, unlocked.Current);
            Assert.Equal(1.0, unlocked.Ratio);
        }
    }

    [Fact]
    public void EveryDefinition_HasProgressClause_AndClauseMatchesScope()
    {
        foreach (AchievementDefinition definition in AchievementCatalog.All)
        {
            int atLeast = 0;
            foreach (AchievementClause clause in definition.Clauses)
            {
                Assert.True(clause.IsValid(out string error), $"{definition.Id}: {error}");
                bool run = AchievementEvaluator.IsRunMetric(clause.Metric);
                Assert.Equal(run, clause.Scope == AchievementScope.Run);
                if (clause.Comparison == AchievementComparison.AtLeast)
                {
                    atLeast++;
                    Assert.True(clause.Threshold > 0);
                }
                else
                {
                    Assert.True(clause.Threshold >= 0);
                }
            }

            Assert.True(atLeast >= 1, $"{definition.Id}: нет AtLeast-условия.");
        }

        Assert.Contains(AchievementCatalog.All, d => d.Id == "contract_first");
        Assert.Contains(AchievementCatalog.All, d => d.Id == "trade_profit_1000");
        Assert.Contains(AchievementCatalog.All, d => d.Id == "explore_curiosities_15");
        Assert.Contains(AchievementCatalog.All, d => d.Id == "survival_disasters_10");
        Assert.Contains(AchievementCatalog.All, d => d.Id == "coop_first_run");
        Assert.Contains(AchievementCatalog.All, d => d.Id == "station_tips_1000");
        Assert.Contains(AchievementCatalog.All, d => d.Id == "story_quiet_signal");
    }

    [Fact]
    public void ClauseValidation_RejectsBadScopeMetricThresholdAndUnknownValues()
    {
        var okRun = new AchievementClause(
            AchievementScope.Run,
            AchievementMetric.RunMissionsCompleted,
            AchievementComparison.AtLeast,
            2);
        Assert.True(okRun.IsValid(out string okError));
        Assert.Equal(string.Empty, okError);

        var badScope1 = new AchievementClause(
            AchievementScope.Lifetime,
            AchievementMetric.RunMissionsCompleted,
            AchievementComparison.AtLeast,
            1);
        Assert.False(badScope1.IsValid(out _));

        var badScope2 = new AchievementClause(
            AchievementScope.Run,
            AchievementMetric.MissionsCompleted,
            AchievementComparison.AtLeast,
            1);
        Assert.False(badScope2.IsValid(out _));

        var zeroAtLeast = new AchievementClause(
            AchievementScope.Lifetime,
            AchievementMetric.MissionsCompleted,
            AchievementComparison.AtLeast,
            0);
        Assert.False(zeroAtLeast.IsValid(out _));

        var negativeAtMost = new AchievementClause(
            AchievementScope.Run,
            AchievementMetric.RunMissionsFailed,
            AchievementComparison.AtMost,
            -1);
        Assert.False(negativeAtMost.IsValid(out _));

        var badMetric = new AchievementClause(
            AchievementScope.Lifetime,
            (AchievementMetric)9999,
            AchievementComparison.AtLeast,
            1);
        Assert.False(badMetric.IsValid(out _));

        var badComparison = new AchievementClause(
            AchievementScope.Lifetime,
            AchievementMetric.MissionsCompleted,
            (AchievementComparison)99,
            1);
        Assert.False(badComparison.IsValid(out _));

        var definition = new AchievementDefinition(
            "bad",
            "Плохое",
            "Описание",
            AchievementTier.Bronze,
            "★",
            AchievementCategory.Main,
            false,
            new[] { zeroAtLeast },
            new AchievementReward(RewardKind.Record, "r", "r", "r"),
            "критерий");
        var errors = new List<string>();
        Assert.False(definition.Validate(errors));
        Assert.NotEmpty(errors);
    }

    [Fact]
    public void Evaluate_EmptyStats_UnlocksNothing()
    {
        var system = new RewardsSystem();
        RewardsEvaluationResult result = system.Evaluate(RewardsTestKit.Context());
        Assert.Empty(result.NewlyUnlocked);
        Assert.Empty(result.NewRecords);
        Assert.False(result.HasNewUnlocks);
        Assert.Equal(0, result.TotalUnlocked);
        Assert.Equal(0, system.UnlockedCount);
        Assert.Empty(system.MemoryRecords);
    }
}
