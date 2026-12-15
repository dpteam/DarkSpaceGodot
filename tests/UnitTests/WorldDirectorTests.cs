using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using DarkSpace.Core.ALife;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Economy;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты директора Phase 2a: сигналы дефицита, новости с задержкой, бюджеты, LOD, сохранение, мост.</summary>
public sealed class WorldDirectorTests
{
    [Fact]
    public void Disabled_IsNoOp_AndRoundTrips()
    {
        var director = new WorldDirector(new ALifeConfig(), Phase2TestKit.WorldSeed);
        Assert.False(director.Enabled);
        Assert.False(director.RegisterSystem(Phase2TestKit.A, EconomyType.Agricultural, FactionType.FreeClans));
        WorldDirectorAdvanceResult result = director.AdvanceTo(1000);
        Assert.False(result.Enabled);
        Assert.Equal(0, result.ToSecond);
        Assert.Equal(0, result.LedgerSystemSteps);
        Assert.Empty(director.GetDeficitSignals());
        WorldDirectorSnapshot snapshot = director.CaptureSnapshot(Phase2TestKit.A);
        Assert.False(snapshot.Enabled);
        Assert.Empty(snapshot.Signals);
        Assert.Empty(snapshot.ObservedSystems);
        Assert.Empty(snapshot.Traffic.Systems);
        Assert.Null(snapshot.NewsBoard);
        Assert.Equal(0, director.ObservedSystemCount);

        string json = director.WriteState();
        WorldDirector restored = WorldDirector.ReadState(json, new ALifeConfig());
        Assert.False(restored.Enabled);
        Assert.Equal(json, restored.WriteState());
    }

    [Fact]
    public void TwoIdenticalRuns_ProduceSameStateAndSnapshot()
    {
        WorldDirector first = CreateThreeSystemDirector();
        WorldDirector second = CreateThreeSystemDirector();
        long[] chunks = { 60, 180, 360, 900 };
        foreach (WorldDirector director in new[] { first, second })
        {
            foreach (long target in chunks)
            {
                director.AdvanceTo(target);
            }
        }

        Assert.Equal(first.WriteState(), second.WriteState());
        Assert.Equal(
            Phase2TestKit.Fingerprint(first.CaptureSnapshot(Phase2TestKit.A, 0)),
            Phase2TestKit.Fingerprint(second.CaptureSnapshot(Phase2TestKit.A, 0)));
        Assert.NotEmpty(first.GetDeficitSignals());
        Assert.True(first.CaptureSnapshot().Traffic.ConservationResidual == 0);
    }

    [Fact]
    public void Signals_ExposeCommodityStationVolumeRewardAndUrgency()
    {
        WorldDirector director = CreateThreeSystemDirector();
        director.AdvanceTo(60);
        IReadOnlyList<DeficitSignal> signals = director.GetDeficitSignals();
        Assert.NotEmpty(signals);
        Assert.True(signals.Count <= director.Config.MaxDeficitSignals);
        bool foundIndustrialFood = false;
        foreach (DeficitSignal signal in signals)
        {
            Assert.NotEqual(0UL, signal.SignalId);
            Assert.Equal(0, signal.StationIndex);
            Assert.False(string.IsNullOrWhiteSpace(signal.SystemName));
            Assert.InRange(signal.CommodityId, 0, CommodityCatalog.Count - 1);
            Assert.Equal(CommodityCatalog.GetById(signal.CommodityId).Name, signal.CommodityName);
            Assert.True(signal.GapUnits > 0);
            Assert.True(signal.TargetStock > signal.Stock);
            Assert.InRange(signal.RequestedVolumeUnits, 1, director.Config.SignalMaxVolumeUnits);
            Assert.InRange(signal.DeviationPermille, 0, EconomyModel.MaxDeviationPermille);
            Assert.InRange(signal.UrgencyPermille, 0, DeficitSignalModel.MaxPermille);
            Assert.InRange(signal.RiskPermille, 0, DeficitSignalModel.MaxPermille);
            Assert.InRange(signal.RewardCredits, DeficitSignalModel.MinRewardCredits, DeficitSignalModel.MaxRewardCredits);
            Assert.Equal(
                DeficitSignalModel.ComputeRewardCredits(signal.CommodityId, signal.RequestedVolumeUnits, signal.UrgencyPermille, signal.RiskPermille),
                signal.RewardCredits);
            Assert.Equal(60, signal.CreatedSecond);
            Assert.Equal(60, signal.UpdatedSecond);
            Assert.True(signal.ExpiresSecond > signal.UpdatedSecond);
            if (signal.System == Phase2TestKit.B && signal.CommodityId == 0)
            {
                foundIndustrialFood = true;
            }
        }

        Assert.True(foundIndustrialFood, "Индустриальная система должна испытывать дефицит продовольствия.");

        DeficitSignal? before = director.GetDeficitSignal(Phase2TestKit.B, 0);
        Assert.NotNull(before);
        director.AdvanceTo(120);
        DeficitSignal? after = director.GetDeficitSignal(Phase2TestKit.B, 0);
        Assert.NotNull(after);
        Assert.Equal(before!.SignalId, after!.SignalId);
        Assert.Equal(60, after.CreatedSecond);
        Assert.True(after.UpdatedSecond >= after.CreatedSecond);

        for (int i = 1; i < signals.Count; i++)
        {
            Assert.True(signals[i - 1].UrgencyPermille >= signals[i].UrgencyPermille);
        }
    }

    [Fact]
    public void DeficitNews_ReachesSourceImmediately_AndRemoteSystemWithDelay()
    {
        var director = new WorldDirector(ALifeConfig.Phase0Enabled, Phase2TestKit.WorldSeed);
        Assert.True(director.RegisterSystem(Phase2TestKit.A, EconomyType.Industrial, FactionType.EmpireOfDawn, true, "Alpha"));
        Assert.True(director.RegisterSystem(Phase2TestKit.B, EconomyType.Agricultural, FactionType.FreeClans, false, "Beta"));

        director.AdvanceTo(60);
        NewsBoardSnapshot sourceBoard = director.CaptureNewsBoard(Phase2TestKit.A, 0, 8);
        Assert.NotEmpty(sourceBoard.Items);
        Assert.Contains(sourceBoard.Items, item => item.Code == "deficit-signal");
        NewsBoardSnapshot remoteBoard = director.CaptureNewsBoard(Phase2TestKit.B, 0, 8);
        Assert.Empty(remoteBoard.Items);
        Assert.True(director.News.GetPendingCountForSystem(Phase2TestKit.B, -1) > 0);
        Assert.Equal(60, remoteBoard.AsOfSecond);

        director.AdvanceTo(500);
        NewsBoardSnapshot remoteAfter = director.CaptureNewsBoard(Phase2TestKit.B, 0, 8);
        Assert.NotEmpty(remoteAfter.Items);
        foreach (DelayedNewsItem item in remoteAfter.Items)
        {
            Assert.Equal(Phase2TestKit.A, item.SourceSystem);
            Assert.Equal(Phase2TestKit.B, item.DestinationSystem);
            Assert.Equal(NewsDeliveryChannel.Regional, item.Channel);
            Assert.Equal("deficit-signal", item.Code);
            Assert.True(item.DeliverSecond > item.CreatedSecond);
            Assert.True(item.DeliveredSecond == item.DeliverSecond);
            Assert.True(item.DeliveredSecond <= 500);
        }

        Assert.True(director.News.DeliveredTotal > 0);
    }

    [Fact]
    public void Budgets_LimitWorkPerCall_AndResumeToSameState()
    {
        var boundedConfig = new WorldDirectorConfig
        {
            MaxLedgerSystemStepsPerAdvance = 1,
            MaxLedgerShipmentStepsPerAdvance = 1,
            MaxNewsDeliveriesPerAdvance = 1,
            MaxDirectorStepsPerAdvance = 1,
        };
        WorldDirector bounded = CreateTwoSystemDirector(boundedConfig);
        WorldDirector unbounded = CreateTwoSystemDirector();

        WorldDirectorAdvanceResult result = bounded.AdvanceTo(900);
        Assert.True(result.BudgetExhausted);
        Assert.InRange(result.LedgerSystemSteps, 0, 1);
        Assert.InRange(result.LedgerShipmentDeliveries, 0, 1);
        Assert.InRange(result.NewsDelivered, 0, 1);
        Assert.InRange(result.DirectorSteps, 0, 1);
        int guard = 0;
        while ((result.BudgetExhausted || result.LedgerSecond < 900 || result.LastDirectorStepSecond < 900)
               && guard++ < 20_000)
        {
            result = bounded.AdvanceTo(900);
            Assert.InRange(result.LedgerSystemSteps, 0, 1);
            Assert.InRange(result.LedgerShipmentDeliveries, 0, 1);
            Assert.InRange(result.NewsDelivered, 0, 1);
            Assert.InRange(result.DirectorSteps, 0, 1);
        }

        Assert.True(guard < 20_000, "Бюджетный директор не успел догнать цель.");
        Assert.False(bounded.AdvanceTo(900).BudgetExhausted);
        unbounded.AdvanceTo(900);
        Assert.Equal(unbounded.WriteState(), bounded.WriteState());
        Assert.Equal(
            Phase2TestKit.Fingerprint(unbounded.CaptureSnapshot(Phase2TestKit.A, 0)),
            Phase2TestKit.Fingerprint(bounded.CaptureSnapshot(Phase2TestKit.A, 0)));
    }

    [Fact]
    public void SaveLoad_RoundTrip_PreservesStateAndContinuesIdentically()
    {
        ALifeConfig config = ALifeConfig.Phase0Enabled;
        WorldDirector original = CreateThreeSystemDirector();
        original.AdvanceTo(300);
        original.AdvanceTo(600);
        string json = original.WriteState();
        Assert.False(string.IsNullOrWhiteSpace(json));

        WorldDirector restored = WorldDirector.ReadState(json, config);
        Assert.Equal(json, restored.WriteState());
        Assert.Equal(
            Phase2TestKit.Fingerprint(original.CaptureSnapshot(Phase2TestKit.B, 0)),
            Phase2TestKit.Fingerprint(restored.CaptureSnapshot(Phase2TestKit.B, 0)));

        original.AdvanceTo(1200);
        restored.AdvanceTo(1200);
        Assert.Equal(original.WriteState(), restored.WriteState());
        Assert.Equal(
            Phase2TestKit.Fingerprint(original.CaptureSnapshot(Phase2TestKit.A, 0)),
            Phase2TestKit.Fingerprint(restored.CaptureSnapshot(Phase2TestKit.A, 0)));

        WorldDirectorSaveState state = WorldDirectorSaveState.FromJson(json);
        state.SchemaVersion = 99;
        Assert.Throws<InvalidDataException>(() => WorldDirector.ReadState(WorldDirectorSaveState.ToJson(state), config));
        Assert.Throws<InvalidDataException>(() => WorldDirector.ReadState("{not-json", config));
        Assert.Throws<InvalidDataException>(() => WorldDirector.ReadState("null", config));
        var wrongConfig = new ALifeConfig { Enabled = true, RulesetVersion = 77 };
        Assert.Throws<InvalidDataException>(() => WorldDirector.ReadState(json, wrongConfig));

        WorldDirectorSaveState badArray = WorldDirectorSaveState.FromJson(json);
        badArray.Ledger.Nodes[0].Stock = new int[2];
        Assert.Throws<InvalidDataException>(() => WorldDirector.ReadState(WorldDirectorSaveState.ToJson(badArray), config));

        WorldDirectorSaveState badBalance = WorldDirectorSaveState.FromJson(json);
        badBalance.Ledger.LostUnits += 1;
        Assert.Throws<InvalidDataException>(() => WorldDirector.ReadState(WorldDirectorSaveState.ToJson(badBalance), config));

        WorldDirectorSaveState badSignal = WorldDirectorSaveState.FromJson(json);
        Assert.NotEmpty(badSignal.Signals);
        badSignal.Signals[0].RewardCredits = -1;
        Assert.Throws<InvalidDataException>(() => WorldDirector.ReadState(WorldDirectorSaveState.ToJson(badSignal), config));

        WorldDirectorSaveState badNews = WorldDirectorSaveState.FromJson(json);
        badNews.News.ClockSeconds = -1;
        Assert.Throws<InvalidDataException>(() => WorldDirector.ReadState(WorldDirectorSaveState.ToJson(badNews), config));
    }

    [Fact]
    public void Bridge_CollectsSignalsReadOnly_WithoutMutatingUniverse()
    {
        (SystemKey station, _, _) = ALifeTestKit.FindKeys();
        LivingUniverse universe = ALifeTestKit.CreateEnabled();
        universe.WakeSystem(station, 0);
        StationSnapshot beforeTrade = Assert.IsType<StationSnapshot>(universe.GetStationSnapshot(station));
        int commodity = 4;
        int quantity = Math.Max(10, beforeTrade.Stock[commodity]);
        Assert.True(universe.RecordTrade(new StationKey(station), commodity, quantity, ALifeTradeSide.Buy));
        StationSnapshot afterTrade = Assert.IsType<StationSnapshot>(universe.GetStationSnapshot(station));
        string digestBefore = universe.ComputeMetaDigest();

        IReadOnlyList<DeficitSignal> signals = ALifePhase2Bridge.CollectDeficitSignals(universe, maxCount: 16);
        Assert.NotEmpty(signals);
        Assert.Contains(signals, signal => signal.System == station && signal.CommodityId == commodity);
        foreach (DeficitSignal signal in signals)
        {
            Assert.Equal(station, signal.System);
            Assert.Equal(0, signal.StationIndex);
            Assert.True(signal.GapUnits > 0);
            Assert.InRange(signal.RewardCredits, DeficitSignalModel.MinRewardCredits, DeficitSignalModel.MaxRewardCredits);
            Assert.Equal(DeficitSignalModel.ComputeRewardCredits(signal.CommodityId, signal.RequestedVolumeUnits, signal.UrgencyPermille, signal.RiskPermille), signal.RewardCredits);
        }

        Assert.Equal(digestBefore, universe.ComputeMetaDigest());
        StationSnapshot afterBridge = Assert.IsType<StationSnapshot>(universe.GetStationSnapshot(station));
        Assert.Equal(afterTrade.Stock[commodity], afterBridge.Stock[commodity]);

        IReadOnlyList<DeficitSignal> none = ALifePhase2Bridge.CollectDeficitSignals(new LivingUniverse(new ALifeConfig(), Phase2TestKit.WorldSeed));
        Assert.Empty(none);
    }

    [Fact]
    public void Culture_DoesNotAffectDirectorStateOrNewsText()
    {
        CultureInfo originalCulture = CultureInfo.CurrentCulture;
        CultureInfo originalUiCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("ru-RU");
            CultureInfo.CurrentUICulture = new CultureInfo("ru-RU");
            string ru = RunCultureScenario();

            CultureInfo.CurrentCulture = new CultureInfo("en-US");
            CultureInfo.CurrentUICulture = new CultureInfo("en-US");
            string us = RunCultureScenario();

            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
            string invariant = RunCultureScenario();

            Assert.Equal(ru, us);
            Assert.Equal(ru, invariant);
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
            CultureInfo.CurrentUICulture = originalUiCulture;
        }
    }

    [Fact]
    public void CorePhase2aSources_DoNotUseSystemClockOrRandom()
    {
        string? root = Phase2TestKit.FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root), "Не найден корень репозитория (DarkSpace.sln).");
        string alifeDir = Path.Combine(root!, "src", "Core", "ALife");
        string[] names =
        {
            "TrafficLedger.cs",
            "NewsQueue.cs",
            "WorldDirector.cs",
            "WorldDirectorConfig.cs",
            "DeficitSignal.cs",
            "WorldDirectorSaveState.cs",
            "ALifePhase2Bridge.cs",
        };
        string[] forbidden =
        {
            "DateTime.Now",
            "DateTime.UtcNow",
            "DateTimeOffset.Now",
            "DateTimeOffset.UtcNow",
            "System.Random",
            "new Random(",
            "Random.Shared",
            "Guid.NewGuid",
        };
        foreach (string name in names)
        {
            string file = Path.Combine(alifeDir, name);
            Assert.True(File.Exists(file), $"Не найден исходник Phase 2a: {name}");
            string text = File.ReadAllText(file);
            foreach (string token in forbidden)
            {
                Assert.DoesNotContain(token, text, StringComparison.Ordinal);
            }
        }
    }

    private static WorldDirector CreateThreeSystemDirector(WorldDirectorConfig? config = null)
    {
        var director = new WorldDirector(ALifeConfig.Phase0Enabled, Phase2TestKit.WorldSeed, config);
        Assert.True(director.RegisterSystem(Phase2TestKit.A, EconomyType.Agricultural, FactionType.FreeClans, true, "Alpha"));
        Assert.True(director.RegisterSystem(Phase2TestKit.B, EconomyType.Industrial, FactionType.EmpireOfDawn, true, "Beta"));
        Assert.True(director.RegisterSystem(Phase2TestKit.C, EconomyType.Military, FactionType.OrderOfKeepers, true, "Gamma"));
        return director;
    }

    private static WorldDirector CreateTwoSystemDirector(WorldDirectorConfig? config = null)
    {
        var director = new WorldDirector(ALifeConfig.Phase0Enabled, Phase2TestKit.WorldSeed, config);
        Assert.True(director.RegisterSystem(Phase2TestKit.A, EconomyType.Agricultural, FactionType.FreeClans, true, "Alpha"));
        Assert.True(director.RegisterSystem(Phase2TestKit.B, EconomyType.Industrial, FactionType.EmpireOfDawn, true, "Beta"));
        return director;
    }

    private static string RunCultureScenario()
    {
        WorldDirector director = CreateThreeSystemDirector();
        director.AdvanceTo(600);
        return director.WriteState();
    }
}
