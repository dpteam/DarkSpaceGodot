using System;
using System.Globalization;
using System.IO;
using DarkSpace.Core.Data.Save;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Simulation.Run;
using DarkSpace.Core.Social;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты локальной доски почёта: записи, лимиты, JSON, атомарное сохранение, дебаунс и ошибки.</summary>
public sealed class WeeklyBoardTests : IDisposable
{
    private readonly string _directory;

    public WeeklyBoardTests()
    {
        _directory = Path.Combine(Path.GetTempPath(), "darkspace-weekly-" + Guid.NewGuid().ToString("N"));
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    private static int WeekOf(DateOnly date) => WeeklyGatheringCalendar.FromDate(date).WeekNumber;

    private static int Week2026W51 => WeekOf(new DateOnly(2026, 12, 15));

    private static WeeklyRunRecord MakeRun(
        int runIndex = 0,
        double earned = 1000.0,
        double profit = 0.0,
        RecognitionSealKind seal = RecognitionSealKind.Contract,
        int? weekNumber = null,
        ulong worldSeed = 42UL,
        RunStatus status = RunStatus.QuotaMet)
    {
        int week = weekNumber ?? Week2026W51;
        WeeklyGathering gathering = WeeklyGatheringGenerator.Generate(week, worldSeed);
        return new WeeklyRunRecord
        {
            WorldSeed = worldSeed,
            RunSeed = (ulong)(1000 + runIndex),
            RunIndex = runIndex,
            WeekNumber = gathering.WeekNumber,
            WeekCode = gathering.Code,
            GatheringSeed = gathering.Seed,
            Status = status,
            EarnedCredits = earned,
            QuotaCredits = 2500.0,
            MissionRewardCredits = earned,
            TradeProfitCredits = profit,
            MissionsCompleted = 2,
            MissionsFailed = 0,
            ElapsedSeconds = 400.0,
            RankTitle = "Штатный логист Прихода",
            SealKind = seal,
        };
    }

    [Fact]
    public void RecordRun_AddsNewestFirst_Deduplicates_AndUpdatesGathering()
    {
        var board = new WeeklyBoardState();
        WeeklyRunRecord first = MakeRun(earned: 1200.0, profit: 50.0, seal: RecognitionSealKind.Contract);

        Assert.True(board.RecordRun(first));
        Assert.False(board.RecordRun(MakeRun(earned: 1200.0, profit: 50.0, seal: RecognitionSealKind.Contract)));
        Assert.Single(board.Runs);
        Assert.Single(board.Gatherings);
        Assert.Equal(1, board.Gatherings[0].RunsCount);
        Assert.Equal(1200.0, board.Gatherings[0].BestEarnedCredits);
        Assert.Equal(RecognitionSealKind.Contract, board.Gatherings[0].BestSealKind);

        WeeklyRunRecord second = MakeRun(runIndex: 1, earned: 2600.0, profit: 300.0, seal: RecognitionSealKind.Profit);
        Assert.True(board.RecordRun(second));

        Assert.Equal(2, board.Runs.Count);
        Assert.Equal(second, board.Runs[0]);
        Assert.Equal(first, board.Runs[1]);
        Assert.Single(board.Gatherings);
        Assert.Equal(2, board.Gatherings[0].RunsCount);
        Assert.Equal(2600.0, board.Gatherings[0].BestEarnedCredits);
        Assert.Equal(300.0, board.Gatherings[0].BestTradeProfitCredits);
        Assert.Equal(RecognitionSealKind.Profit, board.Gatherings[0].BestSealKind);
        Assert.Equal(second, board.BestByEarned);
        Assert.Equal(second, board.BestByTradeProfit);
    }

    [Fact]
    public void RecordRun_RejectsActiveRun_AndBoardStaysEmpty()
    {
        var board = new WeeklyBoardState();
        WeeklyRunRecord record = MakeRun(status: RunStatus.Active);

        Assert.False(board.RecordRun(record));
        Assert.True(board.IsEmpty);
        Assert.Null(board.BestByEarned);
        Assert.Null(board.BestByTradeProfit);
    }

    [Fact]
    public void RecordRun_TrimsRunsAndGatheringsToLimits()
    {
        var board = new WeeklyBoardState();
        int baseWeek = Week2026W51;

        for (int i = 0; i < 20; i++)
        {
            Assert.True(board.RecordRun(MakeRun(runIndex: i, earned: 100.0 + i, weekNumber: baseWeek + i)));
        }

        Assert.Equal(20, board.Runs.Count);
        Assert.Equal(WeeklyBoardState.MaxGatherings, board.Gatherings.Count);

        for (int i = 20; i < WeeklyBoardState.MaxRuns + 5; i++)
        {
            Assert.True(board.RecordRun(MakeRun(runIndex: i, earned: 100.0 + i, weekNumber: baseWeek)));
        }

        Assert.Equal(WeeklyBoardState.MaxRuns, board.Runs.Count);
        Assert.Equal(WeeklyBoardState.MaxGatherings, board.Gatherings.Count);
        Assert.Equal(WeeklyBoardState.MaxRuns + 4, board.Runs[0].RunIndex);
    }

    [Fact]
    public void RecordRun_KeepsOldWeeks_NoPenaltyForMissing()
    {
        var board = new WeeklyBoardState();
        int oldWeek = WeekOf(new DateOnly(2025, 1, 6));
        int newWeek = Week2026W51;

        Assert.True(board.RecordRun(MakeRun(runIndex: 0, earned: 500.0, weekNumber: oldWeek)));
        Assert.True(board.RecordRun(MakeRun(runIndex: 1, earned: 2500.0, weekNumber: newWeek)));

        Assert.Equal(2, board.Gatherings.Count);
        WeeklyGatheringRecord oldRecord = board.Gatherings[1];
        Assert.Equal(oldWeek, oldRecord.WeekNumber);
        Assert.Equal("СХ-2025-W02", oldRecord.WeekCode);
        Assert.Equal(1, oldRecord.RunsCount);
        Assert.Equal(500.0, oldRecord.BestEarnedCredits);
        Assert.False(WeeklyGathering.PenaltyForMissedWeek);
    }

    [Fact]
    public void Json_RoundTripsState_AndIgnoresComputedProperties()
    {
        var board = new WeeklyBoardState();
        board.RecordRun(MakeRun(runIndex: 0, earned: 1200.0, profit: 40.0, seal: RecognitionSealKind.Contract));
        board.RecordRun(MakeRun(runIndex: 1, earned: 2700.0, profit: 320.0, seal: RecognitionSealKind.Profit));

        CultureInfo originalCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("tr-TR");
            string json = board.ToJson();
            Assert.True(WeeklyBoardState.TryFromJson(json, out WeeklyBoardState parsed));

            Assert.Equal(WeeklyBoardState.CurrentSchemaVersion, parsed.SchemaVersion);
            Assert.Equal(2, parsed.Runs.Count);
            Assert.Single(parsed.Gatherings);
            Assert.Equal(2, parsed.Gatherings[0].RunsCount);
            Assert.Equal(2700.0, parsed.Gatherings[0].BestEarnedCredits);
            Assert.Equal(320.0, parsed.Gatherings[0].BestTradeProfitCredits);
            Assert.Equal(RecognitionSealKind.Profit, parsed.Gatherings[0].BestSealKind);
            Assert.Equal("СХ-2026-W51", parsed.Runs[0].WeekCode);
            Assert.Equal(2700.0, parsed.Runs[0].EarnedCredits);
            Assert.Equal(RecognitionSealKind.Profit, parsed.Runs[0].SealKind);
            Assert.Equal(2700.0, parsed.BestByEarned!.EarnedCredits);
            Assert.DoesNotContain("\"bestByEarned\"", json, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }
    }

    [Fact]
    public void Json_CorruptOrUnsupported_ReturnsFalseAndEmptyState()
    {
        string[] invalid =
        {
            null!,
            string.Empty,
            "   ",
            "{ not json",
            "null",
            "[]",
            "{\"schemaVersion\":0,\"runs\":[]}",
            "{\"schemaVersion\":999,\"runs\":[]}",
        };

        foreach (string json in invalid)
        {
            Assert.False(WeeklyBoardState.TryFromJson(json, out WeeklyBoardState state));
            Assert.NotNull(state);
            Assert.True(state.IsEmpty);
            Assert.Equal(WeeklyBoardState.CurrentSchemaVersion, state.SchemaVersion);
        }

        Assert.True(WeeklyBoardState.TryFromJson("{\"schemaVersion\":1,\"runs\":null,\"gatherings\":null}", out WeeklyBoardState partial));
        Assert.True(partial.IsEmpty);

        Assert.True(WeeklyBoardState.TryFromJson("{}", out WeeklyBoardState emptyObject));
        Assert.True(emptyObject.IsEmpty);
    }

    [Fact]
    public void Json_Normalize_SanitizesGarbageFields()
    {
        const string json = "{\"schemaVersion\":1,\"runs\":[{" +
            "\"worldSeed\":1,\"runSeed\":2,\"runIndex\":0,\"weekNumber\":1,\"weekCode\":null," +
            "\"rankTitle\":null,\"status\":1,\"earnedCredits\":-5,\"quotaCredits\":-1," +
            "\"missionRewardCredits\":-2,\"tradeProfitCredits\":-3,\"missionsCompleted\":-4," +
            "\"missionsFailed\":-1,\"elapsedSeconds\":-9,\"sealKind\":2}]," +
            "\"gatherings\":[{\"weekNumber\":1,\"weekCode\":null,\"title\":null,\"runsCount\":-3," +
            "\"bestEarnedCredits\":-7,\"bestTradeProfitCredits\":-8}]}";

        Assert.True(WeeklyBoardState.TryFromJson(json, out WeeklyBoardState state));
        WeeklyRunRecord run = Assert.Single(state.Runs);
        Assert.Equal(string.Empty, run.WeekCode);
        Assert.Equal(string.Empty, run.RankTitle);
        Assert.Equal(0.0, run.EarnedCredits);
        Assert.Equal(0.0, run.QuotaCredits);
        Assert.Equal(0.0, run.MissionRewardCredits);
        Assert.Equal(0.0, run.TradeProfitCredits);
        Assert.Equal(0, run.MissionsCompleted);
        Assert.Equal(0, run.MissionsFailed);
        Assert.Equal(0.0, run.ElapsedSeconds);
        Assert.Equal(RecognitionSealKind.Profit, run.SealKind);

        WeeklyGatheringRecord gathering = Assert.Single(state.Gatherings);
        Assert.Equal(string.Empty, gathering.WeekCode);
        Assert.Equal(string.Empty, gathering.Title);
        Assert.Equal(0, gathering.RunsCount);
        Assert.Equal(0.0, gathering.BestEarnedCredits);
        Assert.Equal(0.0, gathering.BestTradeProfitCredits);
    }

    [Fact]
    public void Store_LoadsMissingFile_ThenSavesAtomicallyAfterDebounce()
    {
        string path = Path.Combine(_directory, "weekly.json");
        var store = new WeeklyBoardStore(path);

        store.Load();
        Assert.True(store.Loaded);
        Assert.True(store.State.IsEmpty);
        Assert.False(store.Dirty);
        Assert.Equal(0, store.SavedCount);

        Assert.True(store.RecordRun(MakeRun()));
        Assert.True(store.Dirty);
        Assert.False(File.Exists(path));

        store.Tick(0.1);
        Assert.True(store.Dirty);
        Assert.False(File.Exists(path));

        store.Tick(0.3);
        Assert.False(store.Dirty);
        Assert.True(File.Exists(path));
        Assert.False(File.Exists(path + ".tmp"));
        Assert.Equal(1, store.SavedCount);

        var reopened = new WeeklyBoardStore(path);
        reopened.Load();
        Assert.True(reopened.Loaded);
        Assert.Single(reopened.State.Runs);
        Assert.Equal("СХ-2026-W51", reopened.State.Runs[0].WeekCode);
        Assert.Equal(1, reopened.State.Gatherings[0].RunsCount);
    }

    [Fact]
    public void Store_CorruptFile_LoadsEmpty_ThenOverwritesWithValidJson()
    {
        string path = Path.Combine(_directory, "weekly.json");
        Directory.CreateDirectory(_directory);
        File.WriteAllText(path, "{ broken json");

        var store = new WeeklyBoardStore(path);
        store.Load();

        Assert.True(store.Loaded);
        Assert.True(store.State.IsEmpty);
        Assert.False(store.Dirty);

        Assert.True(store.RecordRun(MakeRun()));
        Assert.True(store.SaveNow());
        Assert.False(store.Dirty);

        var reopened = new WeeklyBoardStore(path);
        reopened.Load();
        Assert.Single(reopened.State.Runs);
    }

    [Fact]
    public void Store_SaveFailure_ReturnsFalse_WithoutThrowing()
    {
        Directory.CreateDirectory(_directory);
        string blockedPath = Path.Combine(_directory, "blocked.json");
        Directory.CreateDirectory(blockedPath);

        var store = new WeeklyBoardStore(blockedPath);
        store.Load();
        Assert.True(store.RecordRun(MakeRun()));

        Assert.False(store.SaveNow());
        Assert.True(store.Dirty);
        Assert.Equal(0, store.SavedCount);
        Assert.False(File.Exists(blockedPath + ".tmp"));
    }

    [Fact]
    public void Factory_RejectsActiveAndNullSnapshot_AndMapsClosedRun()
    {
        int week = Week2026W51;
        WorldSimulation activeSim = M0TestKit.NewInStationSystem();
        SimulationSnapshot active = activeSim.CaptureSnapshot();
        Assert.Equal(RunStatus.Active, active.Run.Status);
        Assert.Null(WeeklyRunRecordFactory.CreateFromSnapshot(null, week));
        Assert.Null(WeeklyRunRecordFactory.CreateFromSnapshot(active, week));

        WorldSimulation sim = M0TestKit.NewInStationSystem();
        M0TestKit.DockAtStation(sim);
        sim.Enqueue(new AbandonRunCommand(1, 1));
        sim.Advance(M0TestKit.Dt);
        SimulationSnapshot closed = sim.CaptureSnapshot();
        Assert.Equal(RunStatus.Abandoned, closed.Run.Status);

        WeeklyRunRecord? record = WeeklyRunRecordFactory.CreateFromSnapshot(closed, week);
        WeeklyGathering gathering = WeeklyGatheringGenerator.Generate(week, closed.WorldSeed);
        Assert.NotNull(record);
        Assert.Equal(closed.WorldSeed, record!.WorldSeed);
        Assert.Equal(closed.Run.RunSeed, record.RunSeed);
        Assert.Equal(closed.Run.RunIndex, record.RunIndex);
        Assert.Equal(week, record.WeekNumber);
        Assert.Equal(gathering.Code, record.WeekCode);
        Assert.Equal(gathering.Seed, record.GatheringSeed);
        Assert.Equal(closed.Run.Status, record.Status);
        Assert.Equal(closed.Run.EarnedCredits, record.EarnedCredits);
        Assert.Equal(closed.Run.QuotaCredits, record.QuotaCredits);
        Assert.Equal(closed.Run.TradeProfitCredits, record.TradeProfitCredits);
        Assert.Equal(closed.Run.ElapsedSeconds, record.ElapsedSeconds);
        Assert.Equal(closed.Run.RankTitle, record.RankTitle);
        Assert.Equal(RecognitionSealCatalog.Evaluate(closed.Run).Kind, record.SealKind);
    }
}
