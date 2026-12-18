using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using DarkSpace.Core.Rewards;
using DarkSpace.Core.Simulation.Run;
using DarkSpace.Core.Systems.Economy;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты JSON round-trip, нормализации, битых данных и ограничений модуля наград.</summary>
public sealed class RewardsPersistenceTests
{
    [Fact]
    public void SaveState_JsonRoundTrip_IsCamelCaseInvariantAndDeterministic()
    {
        var system = new RewardsSystem();
        system.ApplyRun(
            RewardsTestKit.Run(
                runIndex: 0,
                runSeed: 99UL,
                completed: 2,
                failed: 0,
                earned: 1500.0,
                profit: 600.0,
                elapsed: 650.0),
            321);
        system.Evaluate(
            RewardsTestKit.Context(
                s =>
                {
                    s.MissionsCompleted = 5;
                    s.TipsLeft = 100;
                },
                gameSecond: 400));
        Assert.True(system.TrySetActiveTitle("title_courier"));
        Assert.True(system.TrySetActiveFrame("frame_bronze_shift"));

        string json = system.ToJson();
        Assert.Contains("\"schemaVersion\"", json, StringComparison.Ordinal);
        Assert.Contains("\"stats\"", json, StringComparison.Ordinal);
        Assert.Contains("\"missionsCompleted\"", json, StringComparison.Ordinal);
        Assert.Contains("\"unlocked\"", json, StringComparison.Ordinal);
        Assert.Contains("\"unlockedAtSecond\"", json, StringComparison.Ordinal);
        Assert.Contains("\"activeTitleId\"", json, StringComparison.Ordinal);
        Assert.Contains("\"activeFrameId\"", json, StringComparison.Ordinal);
        Assert.Contains("\"recordedRuns\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"MissionsCompleted\"", json, StringComparison.Ordinal);

        CultureInfo original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("tr-TR");
            Assert.True(RewardsSaveState.TryFromJson(json, out RewardsSaveState state));
            Assert.Equal(RewardsSaveState.CurrentSchemaVersion, state.SchemaVersion);
            Assert.Equal(json, state.ToJson());

            Assert.True(RewardsSystem.TryFromJson(json, out RewardsSystem restored));
            Assert.Equal(json, restored.ToJson());
            Assert.Equal(system.UnlockedCount, restored.UnlockedCount);
            Assert.Equal(321, restored.GetUnlockedAtSecond("contract_first"));
            Assert.Equal(400, restored.GetUnlockedAtSecond("contract_five"));
            Assert.Equal("title_courier", restored.ActiveTitleId);
            Assert.Equal("frame_bronze_shift", restored.ActiveFrameId);
            Assert.Equal("title_courier", restored.ActiveTitle!.Id);
            Assert.Equal("frame_bronze_shift", restored.ActiveFrame!.Id);
            Assert.True(restored.IsRunRecorded(99UL, 0));
            Assert.Equal(5, restored.Stats.MissionsCompleted);
            Assert.Equal(system.MemoryRecords.Count, restored.MemoryRecords.Count);

            RewardsEvaluationResult after = restored.Evaluate(
                RewardsTestKit.Context(
                    s =>
                    {
                        s.MissionsCompleted = 5;
                        s.TipsLeft = 100;
                    },
                    gameSecond: 500));
            Assert.Empty(after.NewlyUnlocked);
            Assert.Empty(after.NewRecords);
            Assert.Equal(json, restored.ToJson());

            RewardsSaveState parsed = RewardsSaveState.FromJson(json);
            Assert.Equal(json, parsed.ToJson());
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Fact]
    public void SaveState_BrokenOrEmptyJson_ReturnsFalseAndFreshSystem()
    {
        string?[] badInputs =
        {
            null,
            "",
            "   ",
            "{not json",
            "[]",
            "{\"schemaVersion\":0}",
            "{\"schemaVersion\":3}",
            "{\"schemaVersion\":1,\"stats\":\"oops\"}",
            "{\"schemaVersion\":\"abc\"}",
        };

        foreach (string? bad in badInputs)
        {
            Assert.False(RewardsSaveState.TryFromJson(bad, out RewardsSaveState state));
            Assert.NotNull(state);
            Assert.Empty(state.Unlocked);
            Assert.False(RewardsSystem.TryFromJson(bad, out RewardsSystem system));
            Assert.NotNull(system);
            Assert.Equal(0, system.UnlockedCount);
            Assert.True(system.Stats.IsEmpty);
            Assert.False(string.IsNullOrWhiteSpace(system.ToJson()));
        }

        Assert.Throws<InvalidDataException>(() => RewardsSaveState.FromJson("{bad"));
        Assert.Throws<InvalidDataException>(() => RewardsSystem.FromJson("{\"schemaVersion\":5}"));
        Assert.Throws<ArgumentNullException>(() => RewardsSaveState.FromJson(null!));
        Assert.Throws<ArgumentNullException>(() => RewardsSystem.FromJson(null!));
    }

    [Fact]
    public void SaveState_MinimalJson_AndNullCollections_NormalizeToDefaults()
    {
        Assert.True(RewardsSaveState.TryFromJson("{\"schemaVersion\":1}", out RewardsSaveState minimal));
        Assert.NotNull(minimal.Stats);
        Assert.True(minimal.Stats.IsEmpty);
        Assert.Empty(minimal.Unlocked);
        Assert.Equal(string.Empty, minimal.ActiveTitleId);
        Assert.Equal(string.Empty, minimal.ActiveFrameId);
        Assert.Empty(minimal.RecordedRuns);

        const string withNulls = """
        {
          "schemaVersion": 1,
          "stats": null,
          "unlocked": null,
          "activeTitleId": null,
          "activeFrameId": null,
          "recordedRuns": null
        }
        """;
        Assert.True(RewardsSaveState.TryFromJson(withNulls, out RewardsSaveState state));
        Assert.NotNull(state.Stats);
        Assert.True(state.Stats.IsEmpty);
        Assert.Empty(state.Unlocked);
        Assert.Equal(string.Empty, state.ActiveTitleId);
        Assert.Equal(string.Empty, state.ActiveFrameId);
        Assert.Empty(state.RecordedRuns);
        Assert.Equal(state.ToJson(), RewardsSaveState.FromJson(state.ToJson()).ToJson());
    }

    [Fact]
    public void SaveState_NormalizesClampsDuplicatesUnknownIdsAndRuns()
    {
        const string dirty = """
        {
          "schemaVersion": 1,
          "stats": {
            "missionsCompleted": -10,
            "missionsFailed": -7,
            "totalTradeProfitCredits": 5000000000000,
            "cleanRunStreak": 10,
            "cleanRunStreakBest": 2,
            "tradedCommodityMask": 4294967295
          },
          "unlocked": [
            { "id": "contract_five", "unlockedAtSecond": -5 },
            { "id": "contract_five", "unlockedAtSecond": 7 },
            { "id": "unknown_achievement", "unlockedAtSecond": 1 },
            { "id": "contract_first", "unlockedAtSecond": 3 },
            { "id": null, "unlockedAtSecond": 1 },
            null
          ],
          "activeTitleId": "title_legend",
          "activeFrameId": "frame_bronze_shift",
          "recordedRuns": [
            { "runIndex": 1, "runSeed": 10, "status": 1 },
            { "runIndex": 1, "runSeed": 10, "status": 1 },
            { "runIndex": -3, "runSeed": 11, "status": 4 },
            { "runIndex": 2, "runSeed": 12, "status": 0 },
            { "runIndex": 3, "runSeed": 13, "status": 999 },
            null
          ]
        }
        """;

        Assert.True(RewardsSaveState.TryFromJson(dirty, out RewardsSaveState state));
        Assert.Equal(0, state.Stats.MissionsCompleted);
        Assert.Equal(0, state.Stats.MissionsFailed);
        Assert.Equal(PlayerStats.MaxCounter, state.Stats.TotalTradeProfitCredits);
        Assert.Equal(10, state.Stats.CleanRunStreak);
        Assert.Equal(10, state.Stats.CleanRunStreakBest);
        Assert.Equal(PlayerStats.MaxCommodityMask, state.Stats.TradedCommodityMask);
        Assert.Equal(CommodityCatalog.Count, state.Stats.DistinctCommoditiesTraded);

        Assert.Equal(2, state.Unlocked.Count);
        Assert.Equal("contract_first", state.Unlocked[0].Id);
        Assert.Equal(3, state.Unlocked[0].UnlockedAtSecond);
        Assert.Equal("contract_five", state.Unlocked[1].Id);
        Assert.Equal(0, state.Unlocked[1].UnlockedAtSecond);
        Assert.Equal(string.Empty, state.ActiveTitleId);
        Assert.Equal("frame_bronze_shift", state.ActiveFrameId);

        Assert.Equal(2, state.RecordedRuns.Count);
        Assert.Equal(1, state.RecordedRuns[0].RunIndex);
        Assert.Equal(10UL, state.RecordedRuns[0].RunSeed);
        Assert.Equal(RunStatus.QuotaMet, state.RecordedRuns[0].Status);
        Assert.Equal(0, state.RecordedRuns[1].RunIndex);
        Assert.Equal(11UL, state.RecordedRuns[1].RunSeed);
        Assert.Equal(RunStatus.Abandoned, state.RecordedRuns[1].Status);

        string normalized = state.ToJson();
        Assert.True(RewardsSaveState.TryFromJson(normalized, out RewardsSaveState again));
        Assert.Equal(normalized, again.ToJson());
        Assert.True(RewardsSystem.TryFromJson(normalized, out RewardsSystem system));
        Assert.Equal("frame_bronze_shift", system.ActiveFrameId);
        Assert.Null(system.ActiveTitle);
        Assert.True(system.IsUnlocked("contract_first"));
        Assert.True(system.IsUnlocked("contract_five"));
        Assert.True(system.IsRunRecorded(10UL, 1));
        Assert.True(system.IsRunRecorded(11UL, 0));
        Assert.False(system.IsRunRecorded(12UL, 2));
    }

    [Fact]
    public void SaveState_TrimsRecordedRuns_AndApplyRunIsIdempotentAfterReload()
    {
        var state = new RewardsSaveState();
        for (int i = 0; i < 300; i++)
        {
            state.RecordedRuns.Add(new RecordedRunData { RunIndex = i, RunSeed = 7UL, Status = RunStatus.QuotaMet });
        }

        state.RecordedRuns.Add(new RecordedRunData { RunIndex = 299, RunSeed = 7UL, Status = RunStatus.QuotaMet });
        state.Normalize();
        Assert.Equal(RewardsSaveState.MaxRecordedRuns, state.RecordedRuns.Count);
        Assert.Equal(44, state.RecordedRuns[0].RunIndex);
        Assert.Equal(299, state.RecordedRuns[state.RecordedRuns.Count - 1].RunIndex);

        var system = new RewardsSystem();
        var run = RewardsTestKit.Run(runIndex: 0, runSeed: 55UL, completed: 1, earned: 200.0, tips: 100.0);
        system.ApplyRun(run, 10);
        string json = system.ToJson();

        Assert.True(RewardsSystem.TryFromJson(json, out RewardsSystem restored));
        Assert.True(restored.IsRunRecorded(55UL, 0));
        RewardsEvaluationResult duplicate = restored.ApplyRun(run, 999);
        Assert.Empty(duplicate.NewlyUnlocked);
        Assert.Empty(duplicate.NewRecords);
        Assert.Equal(json, restored.ToJson());
        Assert.Equal(10, restored.GetUnlockedAtSecond("contract_first"));
        Assert.Equal(1, restored.Stats.MissionsCompleted);
        Assert.Equal(100, restored.Stats.TipsLeft);

        var many = new RewardsSystem();
        for (int i = 0; i < 270; i++)
        {
            many.ApplyRun(
                RewardsTestKit.Run(runIndex: i, runSeed: 88UL, status: RunStatus.TimeExpired),
                1000 + i);
        }

        RewardsSaveState saved = many.CaptureSaveState();
        Assert.Equal(RewardsSaveState.MaxRecordedRuns, saved.RecordedRuns.Count);
        Assert.False(many.IsRunRecorded(88UL, 0));
        Assert.True(many.IsRunRecorded(88UL, 269));
    }

    [Fact]
    public void Source_HasNoWallClockRandomConsoleOrForbiddenThemeTokens()
    {
        string root = FindRepositoryRoot();
        string rewardsDir = Path.Combine(root, "src", "Core", "Rewards");
        Assert.True(Directory.Exists(rewardsDir), $"Нет каталога {rewardsDir}");
        string[] files = Directory.GetFiles(rewardsDir, "*.cs", SearchOption.AllDirectories);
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

    [Fact]
    public void SaveAndPublicDtos_HaveNoFomoDailyOrMonetizationFields()
    {
        Type[] types =
        {
            typeof(RewardsSaveState),
            typeof(PlayerStats),
            typeof(RunSummary),
            typeof(UnlockedAchievementData),
            typeof(RecordedRunData),
            typeof(AchievementDefinition),
            typeof(AchievementClause),
            typeof(AchievementReward),
            typeof(AchievementProgress),
            typeof(HonorBoard),
            typeof(HonorBoardEntry),
            typeof(MemoryRecord),
        };
        string[] forbiddenParts =
        {
            "daily",
            "fomo",
            "season",
            "premium",
            "battlepass",
            "shop",
            "login",
            "missedday",
            "streakdate",
            "paytowin",
            "wallet",
            "timer",
            "expiry",
            "countdown",
            "lootbox",
        };

        foreach (Type type in types)
        {
            PropertyInfo[] properties = type.GetProperties(BindingFlags.Public | BindingFlags.Instance);
            foreach (PropertyInfo property in properties)
            {
                string name = property.Name.ToLowerInvariant();
                foreach (string part in forbiddenParts)
                {
                    Assert.False(
                        name.Contains(part, StringComparison.Ordinal),
                        $"{type.Name}.{property.Name} содержит запрещённую часть имени «{part}».");
                }
            }

            FieldInfo[] fields = type.GetFields(BindingFlags.Public | BindingFlags.Instance);
            foreach (FieldInfo field in fields)
            {
                string name = field.Name.ToLowerInvariant();
                foreach (string part in forbiddenParts)
                {
                    Assert.False(
                        name.Contains(part, StringComparison.Ordinal),
                        $"{type.Name}.{field.Name} содержит запрещённую часть имени «{part}».");
                }
            }
        }

        Assert.False(RewardCatalog.GrantsGameplayPower);
        Assert.False(RewardCatalog.HasFomoMechanics);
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
