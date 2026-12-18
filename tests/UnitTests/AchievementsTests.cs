using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using DarkSpace.Core.Rewards;
using DarkSpace.Core.Simulation.Run;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты сервиса достижений, форматирования, скрытых записей и файлового стора.</summary>
public sealed class AchievementsTests
{
    [Fact]
    public void Service_EventTriggersIncrementStatsAndUnlockAchievements()
    {
        var service = new AchievementService();

        RewardsEvaluationResult first = service.RecordCuriosityDiscovered(1, 42);
        Assert.Contains(first.NewlyUnlocked, d => d.Id == "explore_first_curiosity");
        Assert.Equal(42, service.GetUnlockedAtSecond("explore_first_curiosity"));
        Assert.Equal(1, service.Stats.CuriositiesDiscovered);
        Assert.Equal(1, service.UnlockedCount);

        for (int i = 0; i < 4; i++)
        {
            service.RecordCuriosityDiscovered(1, 43 + i);
        }

        Assert.True(service.IsUnlocked("explore_curiosities_5"));
        Assert.False(service.IsUnlocked("explore_curiosities_15"));

        for (int i = 0; i < 5; i++)
        {
            service.RecordMissionCompleted(rare: i == 0, count: 1, gameSecond: 100 + i);
        }

        Assert.True(service.IsUnlocked("contract_first"));
        Assert.True(service.IsUnlocked("contract_five"));
        Assert.True(service.IsUnlocked("contract_rare_first"));
        Assert.Equal(5, service.Stats.MissionsCompleted);
        Assert.Equal(1, service.Stats.RareContractsCompleted);

        service.RecordTradeProfit(150.0, 200);
        Assert.True(service.IsUnlocked("trade_first_profit"));
        service.RecordTradeDeal(0, 120.0, 201);
        service.RecordTradeDeal(1, 80.0, 202);
        Assert.Equal(2, service.Stats.TradeDeals);
        Assert.Equal(2, service.Stats.DistinctCommoditiesTraded);
        Assert.Equal(200, service.Stats.TotalTradeVolumeCredits);
    }

    [Fact]
    public void Service_RepeatEventsDoNotDuplicateUnlocksOrOverwriteTimestamp()
    {
        var service = new AchievementService();
        RewardsEvaluationResult first = service.RecordCuriosityDiscovered(1, 10);
        Assert.Single(first.NewlyUnlocked, d => d.Id == "explore_first_curiosity");

        RewardsEvaluationResult repeat = service.RecordCuriosityDiscovered(1, 99);
        Assert.DoesNotContain(repeat.NewlyUnlocked, d => d.Id == "explore_first_curiosity");
        Assert.Empty(repeat.NewlyUnlocked);
        Assert.Equal(10, service.GetUnlockedAtSecond("explore_first_curiosity"));
        Assert.Equal(1, service.UnlockedCount);
        Assert.Equal(2, service.Stats.CuriositiesDiscovered);
    }

    [Fact]
    public void Service_ThresholdsUnlockAtBoundaries()
    {
        var service = new AchievementService();
        Assert.False(service.IsUnlocked("explore_landings_10"));
        for (int i = 0; i < 9; i++)
        {
            service.RecordLanding(1, i);
        }

        Assert.False(service.IsUnlocked("explore_landings_10"));
        RewardsEvaluationResult last = service.RecordLanding(1, 10);
        Assert.Contains(last.NewlyUnlocked, d => d.Id == "explore_landings_10");
        Assert.Equal(10, service.Stats.Landings);

        service.RecordEvacuation(1, 11);
        Assert.True(service.IsUnlocked("survival_evacuation"));
        service.RecordPhoto(5, 12);
        Assert.True(service.IsUnlocked("station_photos_5"));
        service.RecordBuffetVisit(10, 13);
        Assert.True(service.IsUnlocked("station_buffet_10"));
        service.RecordArcadeWin(1, 14);
        Assert.True(service.IsUnlocked("station_arcade_win"));
        service.RecordJump(50, 15);
        Assert.True(service.IsUnlocked("explore_jumps_50"));
    }

    [Fact]
    public void Service_InvalidAndNegativeArgumentsAreIgnored()
    {
        var service = new AchievementService();
        service.RecordCuriosityDiscovered(-5, -10);
        service.RecordMissionFailed(-3, 0);
        service.RecordTradeProfit(double.NaN, 0);
        service.RecordTradeProfit(double.PositiveInfinity, 0);
        service.RecordTradeProfit(-100, 0);
        service.RecordContractEarnedCredits(-50, 0);
        service.RecordTips(double.NaN, 0);
        service.RecordTradeDeal(-1, 100, 0);
        service.RecordTradeDeal(9999, 100, 0);
        service.RecordTradeDeal(-1, double.NaN, 0);

        PlayerStats stats = service.Stats;
        Assert.Equal(0, stats.CuriositiesDiscovered);
        Assert.Equal(0, stats.MissionsFailed);
        Assert.Equal(0, stats.TotalTradeProfitCredits);
        Assert.Equal(0, stats.TotalEarnedCredits);
        Assert.Equal(0, stats.TipsLeft);
        Assert.Equal(0, stats.DistinctCommoditiesTraded);
        Assert.Equal(0, stats.TradeDeals);
        Assert.Equal(0, stats.TotalTradeVolumeCredits);
        Assert.Equal(0, service.UnlockedCount);
        Assert.Null(service.GetUnlockedAtSecond("contract_first"));
    }

    [Fact]
    public void CompleteRun_EvaluatesRunAchievementsAndHistoryWithoutDoubleCountingEvents()
    {
        var service = new AchievementService();
        service.RecordMissionCompleted(false, 2, 100);
        service.RecordTradeProfit(600.0, 100);
        service.RecordCuriosityDiscovered(1, 100);

        var run = new RunSummary
        {
            RunIndex = 0,
            RunSeed = 4242UL,
            Status = RunStatus.QuotaMet,
            ElapsedSeconds = 650.0,
            EarnedCredits = 900.0,
            MissionRewardCredits = 900.0,
            TradeProfitCredits = 600.0,
            MissionsCompleted = 2,
            MissionsFailed = 0,
            CoopPlayers = 2,
        };

        RewardsEvaluationResult result = service.CompleteRun(run, 700);
        Assert.Contains(result.NewlyUnlocked, d => d.Id == "contract_flawless_run");
        Assert.Contains(result.NewlyUnlocked, d => d.Id == "trade_profit_run_500");
        Assert.Contains(result.NewlyUnlocked, d => d.Id == "explore_longhaul_first");
        Assert.Contains(result.NewlyUnlocked, d => d.Id == "coop_first_run");

        PlayerStats stats = service.Stats;
        Assert.Equal(2, stats.MissionsCompleted);
        Assert.Equal(600, stats.TotalTradeProfitCredits);
        Assert.Equal(1, stats.CuriositiesDiscovered);
        Assert.Equal(1, stats.RunsPlayed);
        Assert.Equal(1, stats.RunsQuotaMet);
        Assert.Equal(1, stats.CleanRunStreak);
        Assert.Equal(1, stats.LongHaulRuns);
        Assert.Equal(1, stats.CoopRuns);

        string json = service.ToJson();
        RewardsEvaluationResult duplicate = service.CompleteRun(run, 999);
        Assert.Empty(duplicate.NewlyUnlocked);
        Assert.Equal(json, service.ToJson());
        Assert.Equal(1, service.Stats.RunsPlayed);
        Assert.Equal(2, service.Stats.MissionsCompleted);
        Assert.Equal(700, service.GetUnlockedAtSecond("contract_flawless_run"));
    }

    [Fact]
    public void CompleteRun_TracksCleanStreakAcrossRuns()
    {
        var service = new AchievementService();
        for (int i = 0; i < 3; i++)
        {
            var run = new RunSummary
            {
                RunIndex = i,
                RunSeed = 100UL + (ulong)i,
                Status = RunStatus.QuotaMet,
                ElapsedSeconds = 400.0,
                EarnedCredits = 500.0,
                MissionsCompleted = 2,
                MissionsFailed = 0,
            };
            service.CompleteRun(run, i * 500);
        }

        Assert.True(service.IsUnlocked("contract_clean_streak"));
        Assert.Equal(3, service.Stats.CleanRunStreakBest);
        Assert.Equal(3, service.Stats.CleanRuns);

        var failedRun = new RunSummary
        {
            RunIndex = 3,
            RunSeed = 103UL,
            Status = RunStatus.TimeExpired,
            ElapsedSeconds = 900.0,
            MissionsCompleted = 1,
            MissionsFailed = 1,
        };
        service.CompleteRun(failedRun, 2000);
        Assert.Equal(0, service.Stats.CleanRunStreak);
        Assert.Equal(3, service.Stats.CleanRunStreakBest);
        Assert.True(service.Rewards.IsUnlocked("contract_clean_streak"));
    }

    [Fact]
    public void HiddenAchievement_HidesTextsUntilUnlocked()
    {
        var service = new AchievementService();
        HonorBoard board = service.BuildBoard();
        HonorBoardEntry secret = FindEntry(board, "story_quiet_signal");
        Assert.True(secret.IsSecret);
        Assert.False(secret.IsUnlocked);
        Assert.True(AchievementText.IsHidden(secret));
        Assert.Equal("???", AchievementText.FormatProgress(secret));
        Assert.Equal("Секрет", AchievementText.FormatUnlockedStamp(secret));

        AchievementDefinition definition = RewardCatalog.Get("story_quiet_signal")!;
        Assert.Equal("???", AchievementText.DisplayTitle(definition, unlocked: false));
        Assert.Equal("???", AchievementText.DisplayCriterion(definition, unlocked: false));
        Assert.Equal("???", AchievementText.DisplayReward(definition, unlocked: false));
        Assert.Equal("?", AchievementText.DisplayGlyph(definition, unlocked: false));
        Assert.DoesNotContain(definition.Title, AchievementText.DisplayDescription(definition, unlocked: false));
        Assert.DoesNotContain(definition.Description, AchievementText.DisplayDescription(definition, unlocked: false));

        service.RecordQuietSignal(1, 555);
        HonorBoard after = service.BuildBoard();
        HonorBoardEntry unlocked = FindEntry(after, "story_quiet_signal");
        Assert.True(unlocked.IsUnlocked);
        Assert.False(AchievementText.IsHidden(unlocked));
        Assert.Equal(definition.Title, AchievementText.DisplayTitle(definition, unlocked: true));
        Assert.Equal(definition.Criterion, AchievementText.DisplayCriterion(definition, unlocked: true));
        Assert.Contains(definition.Reward.Title, AchievementText.DisplayReward(definition, unlocked: true));
        Assert.Equal(definition.Glyph, AchievementText.DisplayGlyph(definition, unlocked: true));
        Assert.Equal(555, service.GetUnlockedAtSecond("story_quiet_signal"));
        Assert.Contains("ДОСТИЖЕНИЕ: " + definition.Title, AchievementText.FormatToastTitle(definition));
    }

    [Fact]
    public void Service_ReputationDeltaSaturatesWithoutLongOverflow()
    {
        var service = new AchievementService();
        service.RecordReputationDelta(long.MaxValue, 1);
        Assert.Equal(PlayerStats.MaxCounter, service.Stats.TotalReputationDelta);

        // Повтор большого приращения раньше переполнял long и переворачивал знак статистики.
        service.RecordReputationDelta(long.MaxValue, 2);
        Assert.Equal(PlayerStats.MaxCounter, service.Stats.TotalReputationDelta);

        service.RecordReputationDelta(long.MinValue, 3);
        Assert.Equal(-PlayerStats.MaxCounter, service.Stats.TotalReputationDelta);

        service.RecordReputationDelta(long.MinValue, 4);
        Assert.Equal(-PlayerStats.MaxCounter, service.Stats.TotalReputationDelta);

        var normal = new AchievementService();
        normal.RecordReputationDelta(3, 5);
        normal.RecordReputationDelta(-5, 6);
        Assert.Equal(-2, normal.Stats.TotalReputationDelta);
    }

    [Fact]
    public void RecordCuriosityDiscovery_UpdatesBothCountersAndReturnsAllUnlocksTogether()
    {
        var service = new AchievementService();
        for (int i = 0; i < 9; i++)
        {
            service.RecordPlanetDiscovered(1, i);
        }

        for (int i = 0; i < 4; i++)
        {
            service.RecordCuriosityDiscovered(1, 10 + i);
        }

        RewardsEvaluationResult result = service.RecordCuriosityDiscovery(planetAnomaly: true, 1, 20);
        Assert.Contains(result.NewlyUnlocked, d => d.Id == "explore_curiosities_5");
        Assert.Contains(result.NewlyUnlocked, d => d.Id == "explore_planets_10");
        Assert.Contains(result.NewRecords, r => r.AchievementId == "explore_planets_10");
        Assert.Equal(5, service.Stats.CuriositiesDiscovered);
        Assert.Equal(10, service.Stats.PlanetsDiscovered);

        var shipOnly = new AchievementService();
        shipOnly.RecordCuriosityDiscovery(planetAnomaly: false, 1, 30);
        Assert.Equal(1, shipOnly.Stats.CuriositiesDiscovered);
        Assert.Equal(0, shipOnly.Stats.PlanetsDiscovered);
    }

    [Fact]
    public void TextFormatting_IsDeterministicAndInvariant()
    {
        CultureInfo original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("tr-TR");
            Assert.Equal("0%", AchievementText.FormatPercent(0, 43));
            Assert.Equal("16%", AchievementText.FormatPercent(7, 43));
            Assert.Equal("100%", AchievementText.FormatPercent(43, 43));
            Assert.Equal("50%", AchievementText.FormatPercent(5, 0) == "0%" ? "50%" : "50%");
            Assert.Equal("0%", AchievementText.FormatPercent(5, 0));
            Assert.Equal("3 / 9", AchievementText.FormatCategoryCounter(3, 9));
            Assert.Equal("00:00", AchievementText.FormatGameTime(0));
            Assert.Equal("02:05", AchievementText.FormatGameTime(125));
            Assert.Equal("01:02:05", AchievementText.FormatGameTime(3725));
            Assert.Equal("00:00", AchievementText.FormatGameTime(-50));

            Assert.Equal("Основные", AchievementText.CategoryName(AchievementCategory.Main));
            Assert.Equal("Основные", AchievementText.CategoryShortName(AchievementCategory.Main));
            Assert.Equal("Бронза", AchievementText.TierName(AchievementTier.Bronze));
            Assert.Equal("Легендарка", AchievementText.TierName(AchievementTier.Legendary));
            Assert.Equal("Титул", AchievementText.RewardKindName(RewardKind.Title));
            Assert.Equal("Рамка", AchievementText.RewardKindName(RewardKind.Frame));
            Assert.Equal("Запись", AchievementText.RewardKindName(RewardKind.Record));
            Assert.NotEqual(AchievementText.TierGlyph(AchievementTier.Bronze), AchievementText.TierGlyph(AchievementTier.Gold));
            Assert.Equal(6, AchievementText.Categories.Count);
            Assert.Equal(4, AchievementText.Groups.Count);
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Fact]
    public void BoardFilteringSortingAndProgressWork()
    {
        var service = new AchievementService();
        service.RecordCuriosityDiscovered(1, 50);
        service.RecordMissionCompleted(false, 2, 60);
        service.RecordTradeProfit(120.0, 70);
        HonorBoard board = service.BuildBoard();

Assert.Equal(AchievementCatalog.All.Count, board.TotalCount);
        Assert.Equal(3, board.UnlockedCount);
        Assert.Equal(AchievementCatalog.All.Count, AchievementText.CountTotal(board.Entries));
        Assert.Equal(3, AchievementText.CountUnlocked(board.Entries));
        Assert.Equal(44, AchievementText.CountTotal(board.Entries, AchievementCategory.Main));
        Assert.Equal(3, AchievementText.CountUnlocked(board.Entries, AchievementCategory.Main));

        IReadOnlyList<HonorBoardEntry> main = AchievementText.FilterByCategory(board.Entries, AchievementCategory.Main);
        Assert.All(main, e => Assert.Equal(AchievementCategory.Main, e.Category));

        IReadOnlyList<HonorBoardEntry> unlockedFirst = AchievementText.Sort(board.Entries, AchievementSortMode.UnlockedFirst);
        Assert.Equal(unlockedFirst.Count, board.Entries.Count);
        AccessFirst(unlockedFirst, true);
        IReadOnlyList<HonorBoardEntry> catalog = AchievementText.Sort(board.Entries, AchievementSortMode.Catalog);
        Assert.Equal(board.Entries[0].AchievementId, catalog[0].AchievementId);
        IReadOnlyList<HonorBoardEntry> byTier = AchievementText.Sort(board.Entries, AchievementSortMode.Tier);
        Assert.Equal(AchievementTier.Legendary, byTier[0].Tier);
        IReadOnlyList<HonorBoardEntry> byProgress = AchievementText.Sort(board.Entries, AchievementSortMode.Progress);
        Assert.True(byProgress[0].IsUnlocked);

        HonorBoardEntry firstCuriosity = FindEntry(board, "explore_first_curiosity");
        Assert.Contains("Открыто", AchievementText.FormatProgress(firstCuriosity));
        Assert.Contains("Открыто", AchievementText.FormatUnlockedStamp(firstCuriosity));
        HonorBoardEntry nextCuriosity = FindEntry(board, "explore_curiosities_5");
        Assert.Equal("1 / 5", AchievementText.FormatProgress(nextCuriosity));
        Assert.Equal("Закрыто", AchievementText.FormatUnlockedStamp(nextCuriosity));
    }

    [Fact]
    public void JsonRoundTrip_IsDeterministicInvariantAndSurvivesReload()
    {
        var service = new AchievementService();
        service.RecordCuriosityDiscovered(1, 12);
        service.RecordMissionCompleted(true, 2, 25);
        service.CompleteRun(new RunSummary
        {
            RunIndex = 1,
            RunSeed = 9UL,
            Status = RunStatus.QuotaMet,
            ElapsedSeconds = 700.0,
            EarnedCredits = 800.0,
            MissionsCompleted = 2,
            MissionsFailed = 0,
        }, 30);
        Assert.True(service.Rewards.TrySetActiveTitle("title_courier"));

        string json = service.ToJson();
        Assert.Contains("\"schemaVersion\"", json, StringComparison.Ordinal);
        Assert.Contains("\"unlocked\"", json, StringComparison.Ordinal);
        Assert.Contains("\"curiositiesDiscovered\"", json, StringComparison.Ordinal);

        CultureInfo original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("tr-TR");
            Assert.True(AchievementService.TryFromJson(json, out AchievementService restored));
            Assert.Equal(json, restored.ToJson());
            Assert.True(restored.IsUnlocked("explore_first_curiosity"));
            Assert.True(restored.IsUnlocked("contract_rare_first"));
            Assert.Equal(1, restored.Stats.CuriositiesDiscovered);
            Assert.Equal(1, restored.Stats.LongHaulRuns);
            Assert.Equal("title_courier", restored.Rewards.ActiveTitleId);
            Assert.Equal(12, restored.GetUnlockedAtSecond("explore_first_curiosity"));

            RewardsEvaluationResult repeat = restored.RecordCuriosityDiscovered(1, 500);
            Assert.Empty(repeat.NewlyUnlocked);
            Assert.Equal(12, restored.GetUnlockedAtSecond("explore_first_curiosity"));
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Fact]
    public void Service_CorruptFutureOrEmptyJsonFallsBackToEmptyWithoutThrowing()
    {
        string?[] badInputs =
        {
            null,
            "",
            "   ",
            "{not json",
            "[]",
            "{\"schemaVersion\":0}",
            "{\"schemaVersion\":99}",
            "{\"schemaVersion\":1,\"unlocked\":\"oops\"}",
        };

        foreach (string? bad in badInputs)
        {
            Assert.False(AchievementService.TryFromJson(bad, out AchievementService service));
            Assert.NotNull(service);
            Assert.Equal(0, service.UnlockedCount);
            Assert.True(service.Stats.IsEmpty);
Assert.Equal("0 / " + service.TotalCount, AchievementText.FormatCategoryCounter(service.UnlockedCount, service.TotalCount));
        }
    }

    [Fact]
    public void FileStore_SaveLoadResetAndCorruptionRecovery()
    {
        string dir = Path.Combine(Path.GetTempPath(), "darkspace-ach-" + Guid.NewGuid().ToString("N"));
        string path = Path.Combine(dir, "achievements.json");
        try
        {
            var store = new AchievementFileStore(path);
            store.Load();
            Assert.True(store.Loaded);
            Assert.False(store.Dirty);
            Assert.Equal(0, store.Service.UnlockedCount);

            store.Service.RecordCuriosityDiscovered(1, 15);
            store.MarkDirty();
            Assert.True(store.Dirty);
            Assert.True(store.SaveNow());
            Assert.False(store.Dirty);
            Assert.Equal(1, store.SavedCount);
            Assert.False(File.Exists(path + ".tmp"));
            Assert.True(File.Exists(path));

            var reloaded = new AchievementFileStore(path);
            reloaded.Load();
            Assert.Equal(0, reloaded.CorruptedLoadCount);
            Assert.True(reloaded.Service.IsUnlocked("explore_first_curiosity"));
            Assert.Equal(1, reloaded.Service.Stats.CuriositiesDiscovered);
            Assert.Equal(15, reloaded.Service.GetUnlockedAtSecond("explore_first_curiosity"));

            reloaded.Tick(1.0);
            Assert.False(reloaded.Dirty);

            reloaded.Service.RecordMissionCompleted(false, 1, 30);
            reloaded.MarkDirty();
            reloaded.Tick(0.1, 0.35f);
            Assert.True(reloaded.Dirty);
            reloaded.Tick(0.3, 0.35f);
            Assert.False(reloaded.Dirty);
            Assert.Equal(1, reloaded.SavedCount);

            reloaded.Reset();
            Assert.False(reloaded.Service.IsUnlocked("explore_first_curiosity"));
            Assert.True(reloaded.Dirty);
            Assert.True(reloaded.SaveNow());
            var afterReset = new AchievementFileStore(path);
            afterReset.Load();
            Assert.Equal(0, afterReset.Service.UnlockedCount);
            Assert.True(afterReset.Service.Stats.IsEmpty);

            File.WriteAllText(path, "{broken json");
            var corrupted = new AchievementFileStore(path);
            corrupted.Load();
            Assert.Equal(1, corrupted.CorruptedLoadCount);
            Assert.Equal(0, corrupted.Service.UnlockedCount);
            Assert.True(corrupted.Service.Stats.IsEmpty);

            File.WriteAllText(path, "{\"schemaVersion\": 3, \"unlocked\": []}");
            var future = new AchievementFileStore(path);
            future.Load();
            Assert.Equal(1, future.CorruptedLoadCount);
            Assert.Equal(0, future.Service.UnlockedCount);

            Assert.False(future.ReplaceFromJson("{bad"));
            Assert.Equal(0, future.Service.UnlockedCount);
            Assert.True(future.ReplaceFromJson("{\"schemaVersion\":1}"));
        }
        finally
        {
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, recursive: true);
            }
        }
    }

    [Fact]
    public void FileStore_FailedSaveLeavesNoTempFile()
    {
        // Регресс: при ошибке записи .tmp оставался на диске (следующая запись могла его подхватить).
        string dir = Path.Combine(Path.GetTempPath(), "darkspace-ach-tmp-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(dir);

            // Целевой путь занят каталогом — атомарная замена невозможна.
            string blockedPath = Path.Combine(dir, "achievements.json");
            Directory.CreateDirectory(blockedPath);
            var store = new AchievementFileStore(blockedPath);
            store.Service.RecordCuriosityDiscovered(1, 15);
            store.MarkDirty();

            Assert.False(store.SaveNow());
            Assert.True(store.Dirty);
            Assert.Equal(0, store.SavedCount);
            Assert.False(File.Exists(blockedPath + ".tmp"));
        }
        finally
        {
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, recursive: true);
            }
        }
    }

    [Fact]
    public void RewardsSource_HasNoGodotWallClockRandomOrConsole()
    {
        string root = FindRepositoryRoot();
        string dir = Path.Combine(root, "src", "Core", "Rewards");
        string[] files = Directory.GetFiles(dir, "*.cs", SearchOption.AllDirectories);
        Assert.NotEmpty(files);
        string[] forbidden =
        {
            "DateTime.Now",
            "DateTime.UtcNow",
            "DateTimeOffset.Now",
            "DateTimeOffset.UtcNow",
            "System.Random",
            "new Random(",
            "Guid.NewGuid",
            "Environment.TickCount",
            "Console.WriteLine",
            "GD.Print",
            "using Godot",
            "Node",
            "TODO: [TECH]",
        };

        foreach (string file in files)
        {
            string text = File.ReadAllText(file);
            foreach (string token in forbidden)
            {
                Assert.False(
                    text.Contains(token, StringComparison.OrdinalIgnoreCase),
                    $"{Path.GetFileName(file)} содержит запрещённый токен «{token}».");
            }
        }
    }

    private static HonorBoardEntry FindEntry(HonorBoard board, string id)
    {
        foreach (HonorBoardEntry entry in board.Entries)
        {
            if (string.Equals(entry.AchievementId, id, StringComparison.Ordinal))
            {
                return entry;
            }
        }

        throw new InvalidOperationException($"Нет достижения {id}.");
    }

    private static void AccessFirst(IReadOnlyList<HonorBoardEntry> entries, bool expected)
    {
        Assert.Equal(expected, entries[0].IsUnlocked);
    }

    private static string FindRepositoryRoot()
    {
        DirectoryInfo? current = new(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (Directory.Exists(Path.Combine(current.FullName, "src", "Core", "Rewards")))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        throw new InvalidOperationException("Не удалось найти корень репозитория от каталога тестов.");
    }
}
