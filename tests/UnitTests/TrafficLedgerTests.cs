using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using DarkSpace.Core.ALife;
using DarkSpace.Core.Data;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Общие ключи/конфигурации и текстовые отпечатки для тестов Phase 2a.</summary>
internal static class Phase2TestKit
{
    public const ulong WorldSeed = 0x51A7UL;

    public static SystemKey A => new(0, 0);

    public static SystemKey B => new(0, 1);

    public static SystemKey C => new(0, 2);

    public static SystemKey D => new(0, 3);

    public static TrafficLedger CreateLedger(WorldDirectorConfig? config = null)
    {
        var ledger = new TrafficLedger(WorldSeed, config);
        ledger.EnsureSystem(A, EconomyType.Agricultural, FactionType.FreeClans, true, "Alpha");
        ledger.EnsureSystem(B, EconomyType.Industrial, FactionType.EmpireOfDawn, true, "Beta");
        return ledger;
    }

    public static string Fingerprint(TrafficLedgerSnapshot snapshot)
    {
        var sb = new StringBuilder(4096);
        sb.Append(snapshot.WorldSeed).Append('|').Append(snapshot.ContentVersion).Append('|')
            .Append(snapshot.RulesetVersion).Append('|').Append(snapshot.LastSecond).Append('|')
            .Append(snapshot.ActiveSystemCount).Append('|').Append(snapshot.RouteCount).Append('|')
            .Append(snapshot.InitialStockUnits).Append('|').Append(snapshot.StoredUnits).Append('|')
            .Append(snapshot.InTransitUnits).Append('|').Append(snapshot.ProducedUnits).Append('|')
            .Append(snapshot.ConsumedUnits).Append('|').Append(snapshot.LostUnits).Append('|')
            .Append(snapshot.ShipsLost).Append('|').Append(snapshot.ShipsInTransit).Append('|')
            .Append(snapshot.TotalSystemSteps).Append('|').Append(snapshot.TotalShipmentDeliveries).Append('|')
            .Append(snapshot.TotalShipmentsDispatched).Append('|').Append(snapshot.BlockedDispatches).Append('|')
            .Append(snapshot.ConservationResidual).Append('\n');
        foreach (TrafficSystemSnapshot system in snapshot.Systems)
        {
            sb.Append(system.Key).Append('|').Append(system.SystemName).Append('|')
                .Append(system.HasStation).Append('|').Append((int)system.Economy).Append('|')
                .Append((int)system.Faction).Append('|').Append(system.SecurityPermille).Append('|')
                .Append(system.PirateHeatPermille).Append('|').Append(system.Active).Append('|')
                .Append(system.LastUpdatedSecond).Append('|').Append(system.LastVisitedSecond).Append('|')
                .Append(system.ShipmentsDeparted).Append('|').Append(system.ShipmentsArrived).Append('|')
                .Append(system.ShipsDeparted).Append('|').Append(system.ShipsArrived).Append('|');
            AppendInts(sb, system.Stock);
            sb.Append('|');
            AppendInts(sb, system.TargetStock);
            sb.Append('|');
            AppendInts(sb, system.DeviationPermille);
            sb.Append('\n');
        }

        foreach (TrafficFlow flow in snapshot.Flows)
        {
            sb.Append(flow.RouteId).Append('|').Append(flow.From).Append('|').Append(flow.To).Append('|')
                .Append(flow.CommodityId).Append('|').Append((int)flow.Kind).Append('|')
                .Append(flow.CapacityPerStep).Append('|').Append(flow.TransitSteps).Append('|')
                .Append(flow.TransitSeconds).Append('|').Append(flow.RiskPermille).Append('|')
                .Append(flow.EffectiveRiskPermille).Append('|').Append(flow.FlowPerStep).Append('|')
                .Append(flow.ShipsPerStep).Append('|').Append(flow.ShipsPerDay).Append('|')
                .Append(flow.Active).Append('|').Append(flow.LastUpdatedSecond).Append('|')
                .Append(flow.TotalDispatchedUnits).Append('|').Append(flow.TotalDeliveredUnits).Append('|')
                .Append(flow.TotalLostUnits).Append('|').Append(flow.TotalDispatchedShips).Append('|')
                .Append(flow.TotalDeliveredShips).Append('|').Append(flow.TotalLostShips).Append('\n');
        }

        foreach (TrafficShipment shipment in snapshot.Shipments)
        {
            sb.Append(shipment.ShipmentId).Append('|').Append(shipment.RouteId).Append('|')
                .Append(shipment.From).Append('|').Append(shipment.To).Append('|')
                .Append(shipment.CommodityId).Append('|').Append((int)shipment.Kind).Append('|')
                .Append(shipment.Units).Append('|').Append(shipment.Ships).Append('|')
                .Append(shipment.DispatchSecond).Append('|').Append(shipment.ArrivalSecond).Append('\n');
        }

        return sb.ToString();
    }

    public static string Fingerprint(WorldDirectorSnapshot snapshot)
    {
        var sb = new StringBuilder(4096);
        sb.Append(snapshot.Version).Append('|').Append(snapshot.Enabled).Append('|')
            .Append(snapshot.WorldSeed).Append('|').Append(snapshot.ContentVersion).Append('|')
            .Append(snapshot.RulesetVersion).Append('|').Append(snapshot.ClockSeconds).Append('|')
            .Append(snapshot.LedgerSecond).Append('|').Append(snapshot.LastDirectorStepSecond).Append('|')
            .Append(snapshot.DirectorStepsTotal).Append('|').Append(snapshot.SignalsCreatedTotal).Append('|')
            .Append(snapshot.SignalsResolvedTotal).Append('\n');
        foreach (SystemKey key in snapshot.ObservedSystems)
        {
            sb.Append("O:").Append(key).Append(';');
        }

        sb.Append('\n');
        foreach (DeficitSignal signal in snapshot.Signals)
        {
            sb.Append(signal.SignalId).Append('|').Append(signal.System).Append('|')
                .Append(signal.StationIndex).Append('|').Append(signal.SystemName).Append('|')
                .Append(signal.CommodityId).Append('|').Append(signal.CommodityName).Append('|')
                .Append(signal.TargetStock).Append('|').Append(signal.Stock).Append('|')
                .Append(signal.DeviationPermille).Append('|').Append(signal.GapUnits).Append('|')
                .Append(signal.RequestedVolumeUnits).Append('|').Append(signal.UrgencyPermille).Append('|')
                .Append(signal.RiskPermille).Append('|').Append(signal.RewardCredits).Append('|')
                .Append(signal.CreatedSecond).Append('|').Append(signal.UpdatedSecond).Append('|')
                .Append(signal.ExpiresSecond).Append('\n');
        }

        sb.Append(Fingerprint(snapshot.Traffic));
        if (snapshot.NewsBoard != null)
        {
            sb.Append("B:").Append(snapshot.NewsBoard.DestinationSystem).Append('|')
                .Append(snapshot.NewsBoard.StationIndex).Append('|').Append(snapshot.NewsBoard.AsOfSecond).Append('|')
                .Append(snapshot.NewsBoard.PendingCount).Append('|').Append(snapshot.NewsBoard.Headline).Append('|');
            foreach (DelayedNewsItem item in snapshot.NewsBoard.Items)
            {
                sb.Append(item.DeliveryId).Append(':').Append(item.DeliverSecond).Append(':').Append(item.Text).Append(';');
            }
        }

        return sb.ToString();
    }

    public static void AppendInts(StringBuilder sb, IReadOnlyList<int> values)
    {
        for (int i = 0; i < values.Count; i++)
        {
            sb.Append(values[i]);
            if (i + 1 < values.Count)
            {
                sb.Append(',');
            }
        }
    }

    public static string? FindRepoRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "DarkSpace.sln")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        return null;
    }
}

/// <summary>Тесты детерминированного трафик-леджера Phase 2a: потоки, баланс, LOD и бюджеты.</summary>
public sealed class TrafficLedgerTests
{
    [Fact]
    public void TwoIdenticalRuns_ProduceSameSnapshot()
    {
        TrafficLedger first = Phase2TestKit.CreateLedger();
        TrafficLedger second = Phase2TestKit.CreateLedger();
        foreach (TrafficLedger ledger in new[] { first, second })
        {
            Assert.NotEqual(0UL, ledger.RegisterRoute(Phase2TestKit.A, Phase2TestKit.B, 0, TrafficFlowKind.Goods, 8, 2, 100));
            Assert.NotEqual(0UL, ledger.RegisterRoute(Phase2TestKit.A, Phase2TestKit.B, 1, TrafficFlowKind.Courier, 4, 1, 50));
            ledger.AdvanceTo(600);
            ledger.AdvanceTo(1200);
        }

        Assert.Equal(Phase2TestKit.Fingerprint(first.CaptureSnapshot()), Phase2TestKit.Fingerprint(second.CaptureSnapshot()));
        Assert.Equal(first.AsSpanFingerprint(), second.AsSpanFingerprint());
    }

    [Fact]
    public void DifferentSeed_ChangesNodeBaselineAndIds()
    {
        var first = new TrafficLedger(0x51A7UL);
        var second = new TrafficLedger(0x7777UL);
        first.EnsureSystem(Phase2TestKit.A, EconomyType.Agricultural, FactionType.FreeClans, true, "Alpha");
        second.EnsureSystem(Phase2TestKit.A, EconomyType.Agricultural, FactionType.FreeClans, true, "Alpha");
        Assert.NotEqual(Phase2TestKit.Fingerprint(first.CaptureSnapshot()), Phase2TestKit.Fingerprint(second.CaptureSnapshot()));
        ulong firstRoute = first.RegisterRoute(Phase2TestKit.A, Phase2TestKit.B, 0, TrafficFlowKind.Goods, 6, 1, 50);
        ulong secondRoute = second.RegisterRoute(Phase2TestKit.A, Phase2TestKit.B, 0, TrafficFlowKind.Goods, 6, 1, 50);
        Assert.NotEqual(firstRoute, secondRoute);
    }

    [Fact]
    public void GoodsFlow_ConservesTotalAndClampsStock()
    {
        var ledger = Phase2TestKit.CreateLedger();
        Assert.NotEqual(0UL, ledger.RegisterRoute(Phase2TestKit.A, Phase2TestKit.B, 0, TrafficFlowKind.Goods, 12, 2, 0));
        Assert.NotEqual(0UL, ledger.RegisterRoute(Phase2TestKit.A, Phase2TestKit.B, 4, TrafficFlowKind.Goods, 6, 1, 0));

        for (int second = 15; second <= 1800; second += 15)
        {
            ledger.AdvanceTo(second);
        }

        TrafficLedgerSnapshot snapshot = ledger.CaptureSnapshot();
        Assert.True(snapshot.InitialStockUnits > 0);
        Assert.True(snapshot.ProducedUnits > 0);
        Assert.True(snapshot.ConsumedUnits > 0);
        Assert.True(snapshot.StoredUnits > 0);
        Assert.True(snapshot.InTransitUnits >= 0);
        Assert.Equal(0, snapshot.ConservationResidual);
        Assert.True(snapshot.TotalSystemSteps > 0);
        Assert.NotEmpty(snapshot.Flows);
        Assert.Contains(snapshot.Flows, flow => flow.TotalDispatchedUnits > 0);
        foreach (TrafficSystemSnapshot system in snapshot.Systems)
        {
            Assert.Equal(DarkSpace.Core.Systems.Economy.CommodityCatalog.Count, system.Stock.Length);
            foreach (int value in system.Stock)
            {
                Assert.InRange(value, 0, ledger.Config.StockCap);
            }
        }

        foreach (TrafficFlow flow in snapshot.Flows)
        {
            Assert.InRange(flow.FlowPerStep, 0, flow.CapacityPerStep);
            Assert.True(flow.TotalDeliveredUnits + flow.TotalLostUnits <= flow.TotalDispatchedUnits);
        }
    }

    [Fact]
    public void Budgets_LimitUpdatesAndResumeToSameState()
    {
        var boundedConfig = new WorldDirectorConfig
        {
            MaxLedgerSystemStepsPerAdvance = 1,
            MaxLedgerShipmentStepsPerAdvance = 1,
        };
        var unboundedConfig = new WorldDirectorConfig();
        TrafficLedger bounded = Phase2TestKit.CreateLedger(boundedConfig);
        TrafficLedger unbounded = Phase2TestKit.CreateLedger(unboundedConfig);
        foreach (TrafficLedger ledger in new[] { bounded, unbounded })
        {
            Assert.NotEqual(0UL, ledger.RegisterRoute(Phase2TestKit.A, Phase2TestKit.B, 0, TrafficFlowKind.Goods, 10, 2, 120));
        }

        TrafficLedgerAdvanceResult result = bounded.AdvanceTo(900);
        Assert.True(result.BudgetExhausted);
        Assert.InRange(result.SystemSteps, 0, 1);
        Assert.InRange(result.ShipmentDeliveries, 0, 1);
        int guard = 0;
        while ((result.BudgetExhausted || bounded.LastSecond < 900) && guard++ < 5000)
        {
            result = bounded.AdvanceTo(900);
            Assert.InRange(result.SystemSteps, 0, 1);
            Assert.InRange(result.ShipmentDeliveries, 0, 1);
        }

        Assert.True(guard < 5000, "Бюджетный леджер не успел догнать цель.");
        unbounded.AdvanceTo(900);
        Assert.Equal(Phase2TestKit.Fingerprint(unbounded.CaptureSnapshot()), Phase2TestKit.Fingerprint(bounded.CaptureSnapshot()));
    }

    [Fact]
    public void ActiveSystems_AreLimitedAndSleepingSystemsDoNotStep()
    {
        var config = new WorldDirectorConfig { MaxActiveSystems = 2, MaxSystems = 8 };
        var ledger = new TrafficLedger(Phase2TestKit.WorldSeed, config);
        Assert.True(ledger.EnsureSystem(Phase2TestKit.A, EconomyType.Agricultural, FactionType.FreeClans, true, "Alpha"));
        Assert.True(ledger.EnsureSystem(Phase2TestKit.B, EconomyType.Industrial, FactionType.EmpireOfDawn, true, "Beta"));
        Assert.True(ledger.EnsureSystem(Phase2TestKit.C, EconomyType.Military, FactionType.OrderOfKeepers, true, "Gamma"));
        Assert.True(ledger.EnsureSystem(Phase2TestKit.D, EconomyType.Pirate, FactionType.VoidSyndicate, true, "Delta"));
        Assert.True(ledger.ActiveSystemCount <= config.MaxActiveSystems);
        Assert.True(ledger.SleepSystem(Phase2TestKit.C));
        TrafficSystemSnapshot? sleeping = ledger.GetSystemSnapshot(Phase2TestKit.C);
        Assert.NotNull(sleeping);
        long before = sleeping!.LastUpdatedSecond;
        ledger.AdvanceTo(300);
        TrafficSystemSnapshot? after = ledger.GetSystemSnapshot(Phase2TestKit.C);
        Assert.NotNull(after);
        Assert.False(after!.Active);
        Assert.Equal(before, after.LastUpdatedSecond);
        Assert.True(ledger.WakeSystem(Phase2TestKit.C, 300));
        ledger.AdvanceTo(600);
        TrafficSystemSnapshot? woken = ledger.GetSystemSnapshot(Phase2TestKit.C);
        Assert.NotNull(woken);
        Assert.True(woken!.Active);
        Assert.True(woken.LastUpdatedSecond > before);
    }

    [Fact]
    public void Snapshot_IsIndependentCopy_AndSaveRoundTrips()
    {
        TrafficLedger ledger = Phase2TestKit.CreateLedger();
        Assert.NotEqual(0UL, ledger.RegisterRoute(Phase2TestKit.A, Phase2TestKit.B, 0, TrafficFlowKind.Goods, 8, 2, 100));
        ledger.AdvanceTo(600);
        TrafficLedgerSnapshot snapshot = ledger.CaptureSnapshot();
        int original = snapshot.Systems[0].Stock[0];
        snapshot.Systems[0].Stock[0] = original + 777;
        TrafficLedgerSnapshot after = ledger.CaptureSnapshot();
        Assert.Equal(original, after.Systems[0].Stock[0]);

        TrafficLedgerSaveData save = ledger.CaptureSave();
        var restored = new TrafficLedger(Phase2TestKit.WorldSeed);
        restored.RestoreFromSave(save);
        Assert.Equal(Phase2TestKit.Fingerprint(ledger.CaptureSnapshot()), Phase2TestKit.Fingerprint(restored.CaptureSnapshot()));

        save.Nodes[0].Stock = new int[1];
        Assert.Throws<InvalidDataException>(() => new TrafficLedger(Phase2TestKit.WorldSeed).RestoreFromSave(save));
    }

    [Fact]
    public void InvalidRouteArguments_AreRejected()
    {
        TrafficLedger ledger = Phase2TestKit.CreateLedger();
        Assert.Throws<ArgumentException>(() => ledger.RegisterRoute(Phase2TestKit.A, Phase2TestKit.A, 0, TrafficFlowKind.Goods, 5, 1, 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => ledger.RegisterRoute(Phase2TestKit.A, Phase2TestKit.B, -1, TrafficFlowKind.Goods, 5, 1, 10));
        Assert.Throws<ArgumentException>(() => ledger.RegisterRoute(Phase2TestKit.A, Phase2TestKit.B, 0, TrafficFlowKind.Patrol, 5, 1, 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => ledger.RegisterRoute(Phase2TestKit.A, Phase2TestKit.B, 0, TrafficFlowKind.Goods, 0, 1, 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => ledger.RegisterRoute(Phase2TestKit.A, Phase2TestKit.B, 0, TrafficFlowKind.Goods, 5, 0, 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => ledger.RegisterRoute(Phase2TestKit.A, Phase2TestKit.B, 0, TrafficFlowKind.Goods, 5, 1, 1001));
    }
}

/// <summary>Вспомогательные строковые отпечатки для тестов.</summary>
internal static class TrafficLedgerTestExtensions
{
    public static string AsSpanFingerprint(this TrafficLedger ledger)
    {
        TrafficLedgerSnapshot snapshot = ledger.CaptureSnapshot();
        return snapshot.LastSecond + "|" + snapshot.StoredUnits + "|" + snapshot.InTransitUnits + "|"
            + snapshot.ProducedUnits + "|" + snapshot.ConsumedUnits + "|" + snapshot.LostUnits;
    }
}
