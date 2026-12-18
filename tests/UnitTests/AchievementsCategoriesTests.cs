using System;
using System.Collections.Generic;
using System.Linq;
using DarkSpace.Core.Rewards;
using DarkSpace.Core.Simulation.Run;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты категорий достижений, групп вкладок, платины и миграции JSON v1→v2.</summary>
public sealed class AchievementsCategoriesTests
{
    private static readonly string[] CoreIds =
    {
        "contract_first",
        "trade_first_profit",
        "explore_first_curiosity",
        "survival_first_disaster",
        "coop_first_run",
        "station_tips_100",
        "story_quiet_signal",
    };

    [Fact]
    public void Catalog_HasMainJokesHardcoreAndSideCategories()
    {
        Assert.All(CoreIds, id => Assert.Equal(AchievementCategory.Main, RewardCatalog.Get(id)!.Category));

        int jokes = AchievementCatalog.All.Count(d => d.Category == AchievementCategory.Jokes);
        int hardcore = AchievementCatalog.All.Count(d => d.Category == AchievementCategory.Hardcore);
        int main = AchievementCatalog.All.Count(d => d.Category == AchievementCategory.Main);

        Assert.Equal(44, main);
        Assert.InRange(jokes, 20, 40);
        Assert.True(hardcore >= 8, $"Хардкорных достижений мало: {hardcore}.");
        Assert.True(AchievementCatalog.All.Count >= 80, $"Каталог слишком мал: {AchievementCatalog.All.Count}.");
        Assert.All(Enum.GetValues<AchievementCategory>(), category =>
            Assert.Contains(AchievementCatalog.All, d => d.Category == category));
        Assert.Empty(RewardCatalog.Validate());
    }

    [Fact]
    public void Platinum_RequiresOnlyMainAndExcludesJokesHardcoreAndSide()
    {
        Assert.Equal(AchievementCategory.Main, PlatinumCompletion.PlatinumDefinition.Category);

        IReadOnlyList<AchievementDefinition> required = PlatinumCompletion.RequiredDefinitions();
        Assert.Equal(AchievementCatalog.All.Count(d => d.Category == AchievementCategory.Main), required.Count);
        Assert.All(required, d => Assert.Equal(AchievementCategory.Main, d.Category));
        Assert.DoesNotContain(required, d => d.Category == AchievementCategory.Jokes);
        Assert.DoesNotContain(required, d => d.Category == AchievementCategory.Hardcore);
        Assert.DoesNotContain(required, d => d.Category is AchievementCategory.Trade or AchievementCategory.Exploration or AchievementCategory.Combat);

        string[] allMain = required.Select(d => d.Id).ToArray();
        PlatinumProgress complete = PlatinumCompletion.Evaluate(allMain);
        Assert.True(complete.IsUnlocked);
        Assert.Empty(complete.MissingIds);
        Assert.Equal(required.Count, complete.UnlockedRequiredCount);
        Assert.True(complete.OptionalIgnoredCount >= 40);

        string[] jokesAndHardcore = AchievementCatalog.All
            .Where(d => d.Category is AchievementCategory.Jokes or AchievementCategory.Hardcore)
            .Select(d => d.Id)
            .ToArray();
        string[] almost = allMain.Skip(1).Concat(jokesAndHardcore).ToArray();
        PlatinumProgress incomplete = PlatinumCompletion.Evaluate(almost);
        Assert.False(incomplete.IsUnlocked);
        Assert.Single(incomplete.MissingIds);
        Assert.Equal(allMain[0], incomplete.MissingIds[0]);

        Assert.Contains(PlatinumCompletion.PlatinumAchievementId, PlatinumCompletion.WithPlatinumIfComplete(allMain));
    }

    [Fact]
    public void NewEventCountersUnlockJokeAchievements()
    {
        var service = new AchievementService();

        Assert.Contains(
            service.RecordPetPetted(1, 10).NewlyUnlocked,
            d => d.Id == "joke_pet_petted_1");
        Assert.Contains(
            service.RecordContractBoardViewed(1, 11).NewlyUnlocked,
            d => d.Id == "joke_board_viewed_1");
        Assert.Contains(
            service.RecordTtsLineHeard(1, 12).NewlyUnlocked,
            d => d.Id == "joke_tts_1");
        Assert.Contains(
            service.RecordAlienWordLearned(1, 13).NewlyUnlocked,
            d => d.Id == "joke_language_1");

        RewardsEvaluationResult crashed = service.CompleteRun(new RunSummary
        {
            RunIndex = 0,
            RunSeed = 77UL,
            Status = RunStatus.ShipDestroyed,
            ElapsedSeconds = 120.0,
            MissionsCompleted = 0,
            MissionsFailed = 1,
        }, 20);
        Assert.Contains(crashed.NewlyUnlocked, d => d.Id == "joke_first_crash");
        Assert.Equal(1, service.Stats.Crashes);
    }

    [Fact]
    public void HardcoreSpeedrunAchievementUnlocksOnFastQuota()
    {
        var service = new AchievementService();
        RewardsEvaluationResult result = service.CompleteRun(new RunSummary
        {
            RunIndex = 3,
            RunSeed = 314UL,
            Status = RunStatus.QuotaMet,
            ElapsedSeconds = 250.0,
            EarnedCredits = 2500.0,
            MissionsCompleted = 5,
            MissionsFailed = 0,
        }, 300);

        Assert.Contains(result.NewlyUnlocked, d => d.Id == "hc_sprint_quota_300");
        Assert.Contains(result.NewlyUnlocked, d => d.Id == "hc_no_fail_5");
        Assert.True(service.IsUnlocked("hc_sprint_quota_300"));
        Assert.False(RewardCatalog.Get("hc_sprint_quota_300")!.CountsTowardPlatinum);
    }

    [Fact]
    public void TextGroups_FilterAndCountCategories()
    {
        HonorBoard board = new AchievementService().BuildBoard();
        Assert.Equal(4, AchievementText.Groups.Count);

        int groupedTotal = 0;
        foreach (AchievementCategoryGroup group in AchievementText.Groups)
        {
            IReadOnlyList<HonorBoardEntry> filtered = AchievementText.FilterByGroup(board.Entries, group);
            Assert.All(filtered, e => Assert.True(group.Contains(e.Category)));
            Assert.Equal(filtered.Count, AchievementText.CountTotal(board.Entries, group));
            groupedTotal += filtered.Count;
        }

        Assert.Equal(board.TotalCount, groupedTotal);
        AchievementCategoryGroup jokes = AchievementText.Groups.Single(g => g.Id == "jokes");
        Assert.Equal("Рофлы", jokes.Name);
        Assert.Equal(
            AchievementCatalog.All.Count(d => d.Category == AchievementCategory.Jokes),
            AchievementText.CountTotal(board.Entries, jokes));
        Assert.Equal("314ZD3C", AchievementText.Groups.Single(g => g.Id == "hardcore").Name);
        Assert.NotNull(AchievementText.FilterByGroup(board.Entries, null));
    }

    [Fact]
    public void JsonV1_MigratesToV2AndKeepsUnlocksStatsAndCosmetics()
    {
        const string v1 = """
        {
          "schemaVersion": 1,
          "stats": { "curiositiesDiscovered": 2, "missionsCompleted": 1 },
          "unlocked": [
            { "id": "contract_first", "unlockedAtSecond": 10 },
            { "id": "story_quiet_signal", "unlockedAtSecond": 20 }
          ],
          "activeTitleId": "title_courier",
          "activeFrameId": "",
          "recordedRuns": []
        }
        """;

        Assert.True(AchievementService.TryFromJson(v1, out AchievementService service));
        Assert.True(service.IsUnlocked("contract_first"));
        Assert.True(service.IsUnlocked("story_quiet_signal"));
        Assert.Equal(10, service.GetUnlockedAtSecond("contract_first"));
        Assert.Equal(2, service.Stats.CuriositiesDiscovered);
        Assert.Equal("title_courier", service.Rewards.ActiveTitleId);

        string migrated = service.ToJson();
        Assert.Contains("\"schemaVersion\": 2", migrated, StringComparison.Ordinal);
        Assert.True(AchievementService.TryFromJson(migrated, out AchievementService restored));
        Assert.True(restored.IsUnlocked("contract_first"));
        Assert.Equal(2, restored.Stats.CuriositiesDiscovered);
        Assert.Equal("title_courier", restored.Rewards.ActiveTitleId);
    }
}