using System;
using System.IO;
using DarkSpace.Core.Ranks;
using DarkSpace.Core.Sandbox;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Проверки интеграции знаков отличия: маппинг событий мира, файловое хранилище,
/// открытие/закрытие экрана, сохранение и надевание титула.
/// </summary>
public sealed class RankWiringTests
{
    private static string TempPath()
    {
        string dir = Path.Combine(Path.GetTempPath(), "darkspace-ranks-" + Path.GetRandomFileName());
        return Path.Combine(dir, "ranks.json");
    }

    private static string TempDirectoryOf(string path)
    {
        string? dir = Path.GetDirectoryName(path);
        Assert.False(string.IsNullOrEmpty(dir));
        return dir!;
    }

    // ---------------------------------------------------------------- маппинг событий

    [Fact]
    public void Mapper_TurnsLinkedAchievementsIntoRankEvents()
    {
        Assert.Equal(RankEventKind.TradeDealClosed, RankEventMapper.AchievementEventKind("trade_first_profit"));
        Assert.Equal(RankEventKind.DiscoveryMade, RankEventMapper.AchievementEventKind("explore_curiosities_5"));
        Assert.Equal(RankEventKind.PlanetCharted, RankEventMapper.AchievementEventKind("explore_planets_10"));
        Assert.Equal(RankEventKind.PirateDefeated, RankEventMapper.AchievementEventKind("combat_wins_10"));
        Assert.Null(RankEventMapper.AchievementEventKind("unknown_achievement"));
        Assert.Null(RankEventMapper.AchievementEventKind(string.Empty));
        Assert.Null(RankEventMapper.AchievementEventKind(null));

        RankEvent? mapped = RankEventMapper.Achievement("explore_curiosities_5", 42);
        Assert.NotNull(mapped);
        Assert.Equal(RankEventKind.DiscoveryMade, mapped!.Value.Kind);
        Assert.Equal(1, mapped.Value.Amount);
        Assert.Equal(42, mapped.Value.GameSecond);
        Assert.Null(RankEventMapper.Achievement("unknown_achievement", 42));
    }

    [Fact]
    public void Mapper_MapsWorldEventsAndClampsTradeProfit()
    {
        Assert.Equal(RankEventKind.TradeDealClosed, RankEventMapper.TradeDealClosed(7).Kind);
        Assert.Equal(1, RankEventMapper.TradeDealClosed(7).Amount);
        Assert.Equal(7, RankEventMapper.TradeDealClosed(7).GameSecond);
        Assert.Equal(RankEventKind.SystemVisited, RankEventMapper.SystemVisited(1).Kind);
        Assert.Equal(RankEventKind.PlanetLanded, RankEventMapper.PlanetLanded(1).Kind);
        Assert.Equal(RankEventKind.PlanetCharted, RankEventMapper.PlanetCharted(1).Kind);
        Assert.Equal(RankEventKind.CurioDiscovered, RankEventMapper.CurioDiscovered(1).Kind);
        Assert.Equal(RankEventKind.MegaStationDocked, RankEventMapper.MegaStationDocked(1).Kind);

        Assert.Equal(1_234L, RankEventMapper.ProfitUnits(1_234.9));
        Assert.Equal(0L, RankEventMapper.ProfitUnits(0.5));
        Assert.Equal(0L, RankEventMapper.ProfitUnits(-50.0));
        Assert.Equal(0L, RankEventMapper.ProfitUnits(double.NaN));
        Assert.Equal(0L, RankEventMapper.ProfitUnits(double.PositiveInfinity));
        Assert.Equal(RankLimits.MaxEventAmount, RankEventMapper.ProfitUnits(1e18));
        Assert.Equal(RankLimits.MaxEventAmount, RankEventMapper.TradeProfit(1e18, 3).Amount);
        Assert.Equal(3, RankEventMapper.TradeProfit(1e18, 3).GameSecond);
    }

    [Fact]
    public void Mapper_GuardsKindsAlreadyFedFromSnapshots()
    {
        Assert.True(RankEventMapper.IsObservedDirectly(RankEventKind.TradeDealClosed));
        Assert.True(RankEventMapper.IsObservedDirectly(RankEventKind.TradeProfitEarned));
        Assert.True(RankEventMapper.IsObservedDirectly(RankEventKind.SystemVisited));
        Assert.True(RankEventMapper.IsObservedDirectly(RankEventKind.PlanetLanded));
        Assert.True(RankEventMapper.IsObservedDirectly(RankEventKind.MegaStationDocked));
        Assert.True(RankEventMapper.IsObservedDirectly(RankEventKind.CurioDiscovered));
        Assert.True(RankEventMapper.IsObservedDirectly(RankEventKind.PlanetCharted));

        Assert.False(RankEventMapper.IsObservedDirectly(RankEventKind.DiscoveryMade));
        Assert.False(RankEventMapper.IsObservedDirectly(RankEventKind.PirateDefeated));
        Assert.False(RankEventMapper.IsObservedDirectly(RankEventKind.WarWon));
    }

    // ---------------------------------------------------------------- хранилище

    [Fact]
    public void Store_LoadsEmptyStateThenRoundTripsProgress()
    {
        string path = TempPath();
        try
        {
            var store = new RankFileStore(path, 0xABCDUL);
            store.Load();
            Assert.True(store.Loaded);
            Assert.False(store.Dirty);
            Assert.Equal(0, store.CorruptedLoadCount);
            Assert.Equal(0, store.Service.TotalPoints);
            Assert.False(File.Exists(path));

            store.Service.RecordEvent(RankEventKind.TradeDealClosed, 15, 10);
            store.Service.RecordEvent(RankEventKind.SystemVisited, 3, 20);
            store.MarkDirty();
            Assert.True(store.Dirty);
            Assert.True(store.SaveNow());
            Assert.False(store.Dirty);
            Assert.Equal(1, store.SavedCount);
            Assert.True(File.Exists(path));

            var restored = new RankFileStore(path, 0xABCDUL);
            restored.Load();
            Assert.Equal(0, restored.CorruptedLoadCount);
            Assert.Equal(15L, restored.Service.GetCounter(RankEventKind.TradeDealClosed));
            Assert.Equal(3L, restored.Service.GetCounter(RankEventKind.SystemVisited));
            Assert.Equal(store.Service.GetDegree("rank_merchant"), restored.Service.GetDegree("rank_merchant"));
            Assert.Equal(store.Service.TotalPoints, restored.Service.TotalPoints);
        }
        finally
        {
            string dir = TempDirectoryOf(path);
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, recursive: true);
            }
        }
    }

    [Fact]
    public void Store_SurvivesCorruptedFileAndKeepsPreviousProgressUntouched()
    {
        string path = TempPath();
        try
        {
            Directory.CreateDirectory(TempDirectoryOf(path));
            File.WriteAllText(path, "{ not json at all");

            var store = new RankFileStore(path, 1UL);
            store.Load();
            Assert.Equal(1, store.CorruptedLoadCount);
            Assert.Equal(0, store.Service.TotalPoints);

            store.Service.RecordEvent(RankEventKind.TradeDealClosed, 1, 0);
            store.MarkDirty();
            Assert.True(store.SaveNow());

            var restored = new RankFileStore(path, 1UL);
            restored.Load();
            Assert.Equal(0, restored.CorruptedLoadCount);
            Assert.Equal(1L, restored.Service.GetCounter(RankEventKind.TradeDealClosed));
        }
        finally
        {
            string dir = TempDirectoryOf(path);
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, recursive: true);
            }
        }
    }

    [Fact]
    public void Store_IsolatesSandboxAndNormalSaves()
    {
        string path = TempPath();
        try
        {
            var normal = new RankFileStore(path, 42UL);
            normal.Load();
            normal.Service.RecordEvent(RankEventKind.CurioDiscovered, 4, 5);
            normal.MarkDirty();
            Assert.True(normal.SaveNow());

            SandboxConfig sandbox = SandboxConfig.CreateEnabled(42UL, SandboxRules.CreateDefault(), "ranks-test");
            var sandboxStore = new RankFileStore(path, 42UL, sandbox);
            sandboxStore.Load();
            Assert.Equal(1, sandboxStore.CorruptedLoadCount);
            Assert.Equal(0L, sandboxStore.Service.GetCounter(RankEventKind.CurioDiscovered));
            Assert.True(sandboxStore.Service.IsSandboxIsolated);

            sandboxStore.Service.RecordEvent(RankEventKind.CurioDiscovered, 4, 5);
            sandboxStore.MarkDirty();
            Assert.True(sandboxStore.SaveNow());

            var normalAgain = new RankFileStore(path, 42UL);
            normalAgain.Load();
            Assert.Equal(1, normalAgain.CorruptedLoadCount);
            Assert.Equal(0L, normalAgain.Service.GetCounter(RankEventKind.CurioDiscovered));
        }
        finally
        {
            string dir = TempDirectoryOf(path);
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, recursive: true);
            }
        }
    }

    // ---------------------------------------------------------------- экран

    [Fact]
    public void Session_OpensClosesAndBuildsModel()
    {
        string path = TempPath();
        try
        {
            var session = new RankPanelSession(new RankFileStore(path, 777UL));
            Assert.False(session.IsOpen);
            Assert.Equal(RankBadgeCatalog.Count, session.Model.Cards.Count);
            Assert.Equal(1, session.Model.RankNumber);
            Assert.Equal(RankTiers.MaxRank, session.Model.MaxRank);
            Assert.False(session.Model.SandboxIsolated);

            session.Open();
            Assert.True(session.IsOpen);
            Assert.Equal(session.Service.TotalPoints, session.Model.TotalPoints);

            Assert.True(session.Close());
            Assert.False(session.IsOpen);
            Assert.False(session.Close());

            Assert.True(session.Toggle());
            Assert.True(session.IsOpen);
            Assert.False(session.Toggle());
            Assert.False(session.IsOpen);
        }
        finally
        {
            string dir = TempDirectoryOf(path);
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, recursive: true);
            }
        }
    }

    [Fact]
    public void Session_AppliesEventPromotesAndSavesImmediately()
    {
        string path = TempPath();
        try
        {
            var session = new RankPanelSession(new RankFileStore(path, 555UL));
            session.Open();

            RankEvaluationResult result = session.ApplyEvent(RankEventMapper.TradeDealClosed(30));
            Assert.True(result.Changed);
            Assert.Same(result, session.LastResult);
            Assert.NotNull(session.LastPromotion);
            Assert.Equal("rank_merchant", session.LastPromotion!.BadgeId);
            Assert.Equal(1, session.Service.GetDegree("rank_merchant"));
            Assert.True(session.Revision > 0);
            Assert.False(session.IsDirty);
            Assert.True(File.Exists(path));

            var restored = new RankPanelSession(new RankFileStore(path, 555UL));
            Assert.Equal(1, restored.Service.GetDegree("rank_merchant"));
            Assert.Equal(result.TotalPoints, restored.Service.TotalPoints);
        }
        finally
        {
            string dir = TempDirectoryOf(path);
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, recursive: true);
            }
        }
    }

    [Fact]
    public void Session_AppliesAchievementsButSkipsDirectlyObservedKinds()
    {
        string path = TempPath();
        try
        {
            var session = new RankPanelSession(new RankFileStore(path, 9UL));
            Assert.True(session.ApplyAchievement("explore_curiosities_5", 12));
            Assert.Equal(1L, session.Service.GetCounter(RankEventKind.DiscoveryMade));

            // trade_first_profit связан с TradeDealClosed, а этот вид полёт пишет из снимков напрямую.
            Assert.False(session.ApplyAchievement("trade_first_profit", 13));
            Assert.Equal(0L, session.Service.GetCounter(RankEventKind.TradeDealClosed));

            Assert.False(session.ApplyAchievement("unknown_achievement", 14));
            Assert.False(session.ApplyAchievement(null, 14));
        }
        finally
        {
            string dir = TempDirectoryOf(path);
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, recursive: true);
            }
        }
    }

    [Fact]
    public void Session_WearsUnlockedTitleTogglesItAndPersists()
    {
        string path = TempPath();
        try
        {
            var session = new RankPanelSession(new RankFileStore(path, 2026UL));
            session.Open();
            session.ApplyEvent(new RankEvent(RankEventKind.TradeDealClosed, 100, 5));
            Assert.Equal(5, session.Service.GetDegree("rank_merchant"));

            string titleId = RankRewardCatalog.BadgeTitleId("rank_merchant");
            Assert.True(session.SetActiveTitle(titleId));
            Assert.Equal(titleId, session.Service.ActiveTitleId);
            Assert.Equal(titleId, session.Model.ActiveTitleId);
            Assert.False(session.IsDirty);

            var restored = new RankPanelSession(new RankFileStore(path, 2026UL));
            Assert.Equal(titleId, restored.Service.ActiveTitleId);

            Assert.False(session.SetActiveTitle("reward_missing_title"));
            Assert.True(session.SetActiveTitle(string.Empty));
            Assert.Equal(string.Empty, session.Service.ActiveTitleId);
            Assert.True(session.SetActiveTitle(titleId));
            Assert.Equal(titleId, session.Service.ActiveTitleId);
        }
        finally
        {
            string dir = TempDirectoryOf(path);
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, recursive: true);
            }
        }
    }

    [Fact]
    public void Session_SandboxAcceptsEventsWithoutChangingProgress()
    {
        string path = TempPath();
        try
        {
            SandboxConfig sandbox = SandboxConfig.CreateEnabled(5UL, SandboxRules.CreateDefault(), "ranks-session");
            var session = new RankPanelSession(new RankFileStore(path, 5UL, sandbox));
            session.Open();

            RankEvaluationResult result = session.ApplyEvent(new RankEvent(RankEventKind.TradeDealClosed, 100, 1));
            Assert.True(result.SuppressedBySandbox);
            Assert.False(result.Changed);
            Assert.Equal(0, session.Service.GetDegree("rank_merchant"));
            Assert.Equal(0L, session.Service.GetCounter(RankEventKind.TradeDealClosed));
            Assert.True(session.Model.SandboxIsolated);
            Assert.False(session.IsDirty);
        }
        finally
        {
            string dir = TempDirectoryOf(path);
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, recursive: true);
            }
        }
    }
}