using System;
using System.Collections.Generic;
using System.Linq;
using DarkSpace.Core.Data;
using DarkSpace.Core.PlanetsExtra;
using DarkSpace.Core.Simulation;
using Xunit;
using Xunit.Sdk;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты сессии планет-сирот: скан, заявка, журнал, фильтры и golden-нейтральность.</summary>
public sealed class PlanetsExtraPlanemoSessionTests
{
    [Fact]
    public void Session_LoadSystem_MatchesGeneratorAndRepeats()
    {
        var first = new PlanemoSession();
        first.LoadSystem(PlanetsExtraTestKit.DefaultWorldSeed, 3, 7, PlanetsExtraTestKit.ForcedConfig());
        var second = new PlanemoSession();
        second.LoadSystem(PlanetsExtraTestKit.DefaultWorldSeed, 3, 7, PlanetsExtraTestKit.ForcedConfig());

        IReadOnlyList<PlanemoInstance> expected = PlanemoGenerator.GenerateSystem(
            PlanetsExtraTestKit.DefaultWorldSeed,
            3,
            7,
            PlanetsExtraTestKit.ForcedConfig());
        Assert.Equal(expected.Count, first.Count);
        Assert.Equal(
            PlanetsExtraTestKit.FormatPlanemos(expected),
            PlanetsExtraTestKit.FormatPlanemos(first.Planemos));
        Assert.Equal(
            PlanetsExtraTestKit.FormatPlanemos(first.Planemos),
            PlanetsExtraTestKit.FormatPlanemos(second.Planemos));
        Assert.Equal(3, first.GalaxyIndex);
        Assert.Equal(7, first.SystemIndex);
        Assert.True(first.HasWorld);
    }

    [Fact]
    public void Session_Scan_OpensObjectAndRevealsOnlySignal()
    {
        (PlanemoSession session, PlanemoInstance item) = FindSession(_ => true);
        Vector3D position = item.PositionAt(100.0);

        PlanemoScanOutcome scan = session.TryScanNearest(position, 100.0);
        Assert.Equal(PlanemoScanOutcomeKind.Discovered, scan.Kind);
        Assert.True(scan.IsNewDiscovery);
        Assert.Equal(item.Id, scan.Instance!.Id);
        Assert.Equal(item.HasPayload, scan.HasSignal);
        Assert.Equal(1, scan.Entry!.ScanCount);
        Assert.Equal(100L, scan.Entry.FirstSeenGameSecond);
        Assert.True(session.IsDiscovered(item.Id));

        // Скан не раскрывает конкретную награду: только сигнал 50/50.
        Assert.False(scan.Entry.ResearchRecorded);
        Assert.False(scan.Entry.Claimed);

        PlanemoScanOutcome again = session.TryScanNearest(position, 140.0);
        Assert.Equal(PlanemoScanOutcomeKind.Rescanned, again.Kind);
        Assert.Equal(2, again.Entry!.ScanCount);
        Assert.Equal(140L, again.Entry.LastScanGameSecond);
    }

    [Fact]
    public void Session_Scan_PrioritizesUndiscoveredAndRespectsRadius()
    {
        (PlanemoSession session, PlanemoInstance item) = FindSession(_ => true);
        Vector3D position = item.PositionAt(0.0);

        Assert.Null(session.FindScanCandidate(position + new Vector3D(1.0, 0.0, 0.0), 0.0));
        Assert.NotNull(session.FindScanCandidate(position, 0.0));

        session.TryScanNearest(position, 0.0);
        PlanemoDistance? candidate = session.FindScanCandidate(position, 0.0);
        // После открытия объект остаётся кандидатом для повторного скана.
        Assert.NotNull(candidate);
        Assert.True(candidate!.Value.Discovered);

        Assert.Throws<ArgumentOutOfRangeException>(
            () => session.TryScanNearest(position, 0.0, scanRadiusAu: 0.0));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => session.FindClaimCandidate(position, 0.0, claimRadiusAu: double.NaN));
    }

    [Fact]
    public void Session_Claim_RequiresScanFirst()
    {
        (PlanemoSession session, PlanemoInstance item) = FindSession(x => x.IsLandable);
        Vector3D position = item.PositionAt(500.0);

        PlanemoClaimOutcome outcome = session.TryClaimNearest(position, 500.0);
        Assert.Equal(PlanemoClaimOutcomeKind.NotDiscovered, outcome.Kind);
        Assert.Null(outcome.Claim);
        Assert.Contains("Z", outcome.Reason);
        Assert.False(session.IsClaimed(item.Id));
    }

    [Fact]
    public void Session_Claim_NonLandableIsRefused()
    {
        (PlanemoSession session, PlanemoInstance item) = FindSession(x => !x.IsLandable);
        Vector3D position = item.PositionAt(0.0);
        session.TryScanNearest(position, 0.0);

        PlanemoClaimOutcome outcome = session.TryClaimNearest(position, 0.0);
        Assert.Equal(PlanemoClaimOutcomeKind.NotLandable, outcome.Kind);
        Assert.NotNull(outcome.Instance);
        Assert.Null(outcome.Claim);
        Assert.False(session.IsClaimed(item.Id));
    }

    [Fact]
    public void Session_Claim_PayloadAwardsLootResearchContractAndBase()
    {
        (PlanemoSession session, PlanemoInstance item) = FindSession(x => x.HasPayload && x.IsLandable);
        Vector3D position = item.PositionAt(250.0);
        session.TryScanNearest(position, 250.0);

        PlanemoClaimOutcome outcome = session.TryClaimNearest(position, 260.0);
        Assert.Equal(PlanemoClaimOutcomeKind.Claimed, outcome.Kind);
        PlanemoClaim claim = Assert.IsType<PlanemoClaim>(outcome.Claim);
        Assert.True(claim.HasPayload);
        Assert.Equal(item.RewardKind, claim.RewardKind);
        Assert.Equal(item.RewardQuantity, claim.RewardQuantity);
        Assert.Equal(item.RewardItemId, claim.RewardItemId);
        Assert.Equal(item.RewardText, claim.RewardText);
        Assert.InRange(claim.Research.Value, PlanemoSurvey.MinResearchValue, PlanemoSurvey.MaxResearchValue);
        Assert.NotNull(claim.Contract);
        Assert.NotNull(claim.BaseSite);
        Assert.InRange(claim.Contract!.PayoutCredits, PlanemoSurvey.MinContractPayout, PlanemoSurvey.MaxContractPayout * 2.4);
        Assert.InRange(claim.Contract.DeadlineHours, 12, 72);
        Assert.True(claim.Contract.RequiredQuantity >= 1);

        PlanemoJournalEntry entry = Assert.IsType<PlanemoJournalEntry>(outcome.Entry);
        Assert.True(entry.Claimed);
        Assert.Equal(260L, entry.ClaimedGameSecond);
        Assert.True(entry.ContractRecorded);
        Assert.True(entry.BaseRecorded);
        Assert.Equal(claim.Research.IsWorthPublishing, entry.ResearchRecorded);

        PlanemoClaimOutcome again = session.TryClaimNearest(position, 300.0);
        Assert.Equal(PlanemoClaimOutcomeKind.AlreadyClaimed, again.Kind);
        Assert.Null(again.Claim);
    }

    [Fact]
    public void Session_Claim_EmptyAwardsNoRewardAndNoContract()
    {
        (PlanemoSession session, PlanemoInstance item) = FindSession(x => !x.HasPayload && x.IsLandable);
        Vector3D position = item.PositionAt(10.0);
        session.TryScanNearest(position, 10.0);

        PlanemoClaimOutcome outcome = session.TryClaimNearest(position, 12.0);
        Assert.Equal(PlanemoClaimOutcomeKind.Claimed, outcome.Kind);
        PlanemoClaim claim = Assert.IsType<PlanemoClaim>(outcome.Claim);
        Assert.False(claim.HasPayload);
        Assert.Equal(PlanemoOutcome.Empty, claim.Outcome);
        Assert.Equal(PlanemoRewardKind.None, claim.RewardKind);
        Assert.Equal(0, claim.RewardQuantity);
        Assert.Equal(0, claim.RewardItemId);
        Assert.Null(claim.Contract);
        Assert.Null(claim.BaseSite);

        PlanemoJournalEntry entry = Assert.IsType<PlanemoJournalEntry>(outcome.Entry);
        Assert.True(entry.Claimed);
        Assert.False(entry.ResearchRecorded);
        Assert.False(entry.ContractRecorded);
        Assert.False(entry.BaseRecorded);
    }

    [Fact]
    public void Session_Journal_SurvivesSystemChangeAndResetsOnNewWorld()
    {
        (PlanemoSession session, PlanemoInstance item) = FindSession(_ => true);
        session.TryScanNearest(item.PositionAt(0.0), 0.0);
        Assert.True(session.IsDiscovered(item.Id));

        session.LoadSystem(PlanetsExtraTestKit.DefaultWorldSeed, session.GalaxyIndex, session.SystemIndex + 1, PlanetsExtraTestKit.ForcedConfig());
        Assert.True(session.IsDiscovered(item.Id), "Журнал должен переживать смену системы.");

        session.LoadSystem(PlanetsExtraTestKit.DefaultWorldSeed ^ 0xABCDUL, 0, 0, PlanetsExtraTestKit.ForcedConfig());
        Assert.False(session.IsDiscovered(item.Id));
        Assert.Equal(0, session.Journal.Count);
    }

    [Fact]
    public void Session_RankByDistance_SortsAndFilters()
    {
        (PlanemoSession session, PlanemoInstance item) = FindSession(_ => true);
        Vector3D position = item.PositionAt(42.0);
        session.TryScanNearest(position, 42.0);

        IReadOnlyList<PlanemoDistance> all = session.RankByDistance(position, 42.0);
        Assert.Equal(session.Count, all.Count);
        for (int i = 1; i < all.Count; i++)
        {
            Assert.True(all[i - 1].DistanceAu <= all[i].DistanceAu);
        }

        Assert.Equal(0.0, all[0].DistanceAu, 6);
        Assert.Contains(all, x => x.Discovered);

        IReadOnlyList<PlanemoInstance> outskirts = PlanemoSession.ApplyFilter(
            session.Planemos,
            session.Journal,
            PlanemoMapFilter.Outskirts);
        Assert.All(outskirts, x => Assert.Equal(PlanemoAnchor.SystemOutskirts, x.Anchor));

        IReadOnlyList<PlanemoInstance> drift = PlanemoSession.ApplyFilter(
            session.Planemos,
            session.Journal,
            PlanemoMapFilter.Drift);
        Assert.All(drift, x => Assert.Equal(PlanemoAnchor.InterstellarDrift, x.Anchor));

        IReadOnlyList<PlanemoInstance> undiscovered = PlanemoSession.ApplyFilter(
            session.Planemos,
            session.Journal,
            PlanemoMapFilter.Undiscovered);
        Assert.DoesNotContain(undiscovered, x => x.Id == item.Id);

        Assert.Empty(PlanemoSession.ApplyFilter(session.Planemos, session.Journal, PlanemoMapFilter.Claimed));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => PlanemoSession.ApplyFilter(session.Planemos, session.Journal, (PlanemoMapFilter)99));
    }

    [Fact]
    public void Session_ToSnapshots_ReflectsJournalFlags()
    {
        (PlanemoSession session, PlanemoInstance item) = FindSession(x => x.IsLandable);
        session.TryScanNearest(item.PositionAt(0.0), 77.0);
        session.TryClaimNearest(item.PositionAt(0.0), 88.0);

        PlanemoSnapshot snapshot = session.ToSnapshots().Single(x => x.Id == item.Id);
        Assert.True(snapshot.Discovered);
        Assert.True(snapshot.Claimed);
        Assert.Equal(77L, snapshot.FirstSeenGameSecond);
    }

    [Fact]
    public void Journal_RoundTrip_PreservesEntriesAndFlags()
    {
        (PlanemoSession session, PlanemoInstance item) = FindSession(x => x.IsLandable);
        session.TryScanNearest(item.PositionAt(0.0), 12.0);
        session.TryClaimNearest(item.PositionAt(0.0), 15.0);

        string json = session.ExportJson();
        PlanemoJournal restored = PlanemoJournal.FromJson(json);
        Assert.Equal(session.Journal.Count, restored.Count);
        PlanemoJournalEntry entry = Assert.IsType<PlanemoJournalEntry>(restored.GetEntry(item.Id));
        Assert.True(restored.IsDiscovered(item.Id));
        Assert.True(entry.Claimed);
        Assert.Equal(15L, entry.ClaimedGameSecond);
        Assert.Equal(session.Journal.ToJson(), restored.ToJson());

        PlanemoSession fromJson = PlanemoSession.FromJson(
            PlanetsExtraTestKit.DefaultWorldSeed,
            item.GalaxyIndex,
            item.SystemIndex,
            json,
            PlanetsExtraTestKit.ForcedConfig());
        Assert.True(fromJson.IsClaimed(item.Id));
        Assert.Equal(item.Name, fromJson.FindById(item.Id)!.Name);
    }

    [Fact]
    public void Journal_RejectsBrokenData()
    {
        Assert.Throws<System.IO.InvalidDataException>(() => PlanemoJournal.FromJson(string.Empty));
        Assert.Throws<System.IO.InvalidDataException>(() => PlanemoJournal.FromJson("{broken"));
        Assert.Throws<System.IO.InvalidDataException>(() => PlanemoJournal.FromJson("{\"schemaVersion\":99,\"entries\":[]}"));
        Assert.Throws<System.IO.InvalidDataException>(() => PlanemoJournal.FromJson("{\"schemaVersion\":1,\"entries\":null}"));
        Assert.Throws<System.IO.InvalidDataException>(() => PlanemoJournal.FromJson(
            "{\"schemaVersion\":1,\"entries\":[{\"id\":1,\"scanCount\":0}]}"));
        Assert.Throws<System.IO.InvalidDataException>(() => PlanemoJournal.FromJson(
            "{\"schemaVersion\":1,\"entries\":[{\"id\":1,\"scanCount\":1,\"firstSeenGameSecond\":10,\"lastScanGameSecond\":5}]}"));
        Assert.Throws<System.IO.InvalidDataException>(() => PlanemoJournal.FromJson(
            "{\"schemaVersion\":1,\"entries\":[{\"id\":1,\"scanCount\":1,\"claimed\":true,\"claimedGameSecond\":5,\"firstSeenGameSecond\":10}]}"));
        Assert.Throws<System.IO.InvalidDataException>(() => PlanemoJournal.FromJson(
            "{\"schemaVersion\":1,\"entries\":[{\"id\":1,\"scanCount\":1,\"researchRecorded\":true}]}"));
        Assert.Throws<System.IO.InvalidDataException>(() => PlanemoJournal.FromJson(
            "{\"schemaVersion\":1,\"entries\":[{\"id\":1,\"scanCount\":1},{\"id\":1,\"scanCount\":1}]}"));

        Assert.False(PlanemoJournal.TryFromJson(null, out _));
        Assert.False(PlanemoJournal.TryFromJson("{oops", out _));
        Assert.True(PlanemoJournal.TryFromJson("{\"schemaVersion\":1,\"entries\":[]}", out PlanemoJournal? empty));
        Assert.Equal(0, empty!.Count);
    }

    [Fact]
    public void Journal_RecordClaim_RequiresDiscovery()
    {
        PlanemoInstance item = FindSession(_ => true).Item;
        var journal = new PlanemoJournal();
        Assert.Throws<InvalidOperationException>(
            () => journal.RecordClaim(item, 5, researchRecorded: false, contractRecorded: false, baseRecorded: false));
        Assert.Throws<ArgumentOutOfRangeException>(() => journal.RecordScan(item, -1));

        journal.RecordScan(item, 5);
        PlanemoJournalEntry entry = journal.RecordClaim(item, 9, researchRecorded: true, contractRecorded: false, baseRecorded: false);
        Assert.True(entry.Claimed);
        Assert.True(entry.ResearchRecorded);

        // Повторная заявка идемпотентна: флаги только добавляются, время не откатывается.
        PlanemoJournalEntry again = journal.RecordClaim(item, 4, researchRecorded: false, contractRecorded: true, baseRecorded: true);
        Assert.Equal(9L, again.ClaimedGameSecond);
        Assert.True(again.ResearchRecorded);
        Assert.True(again.ContractRecorded);
        Assert.True(again.BaseRecorded);
    }

    [Fact]
    public void Session_Rarity_CommonMoreLikelyThanLegendary()
    {
        int common = 0;
        int rare = 0;
        int legendary = 0;
        for (int system = 0; system < 240; system++)
        {
            IReadOnlyList<PlanemoInstance> items = PlanemoGenerator.GenerateSystem(
                PlanetsExtraTestKit.DefaultWorldSeed,
                1,
                system,
                PlanetsExtraTestKit.ForcedConfig());
            foreach (PlanemoInstance item in items)
            {
                switch (item.Rarity)
                {
                    case PlanemoRarity.Common:
                        common++;
                        break;
                    case PlanemoRarity.Rare:
                        rare++;
                        break;
                    default:
                        legendary++;
                        break;
                }
            }
        }

        Assert.True(common > rare, $"Обычные ({common}) должны встречаться чаще редких ({rare}).");
        Assert.True(rare > legendary, $"Редкие ({rare}) должны встречаться чаще легендарных ({legendary}).");
        Assert.True(common + rare + legendary > 300);
    }

    [Fact]
    public void PlanemoSurveyDomain_DoesNotChangeGeneratedPlanemos()
    {
        IReadOnlyList<PlanemoInstance> before = PlanemoGenerator.GenerateSystem(
            PlanetsExtraTestKit.DefaultWorldSeed,
            0,
            4,
            PlanetsExtraTestKit.ForcedConfig());
        var formatted = PlanetsExtraTestKit.FormatPlanemos(before);
        foreach (PlanemoInstance item in before)
        {
            _ = PlanemoSurvey.Research(PlanetsExtraTestKit.DefaultWorldSeed, item);
            _ = PlanemoSurvey.Contract(PlanetsExtraTestKit.DefaultWorldSeed, item);
            _ = PlanemoSurvey.BaseSite(PlanetsExtraTestKit.DefaultWorldSeed, item);
            _ = PlanemoSurvey.LandingSite(item);
        }

        IReadOnlyList<PlanemoInstance> after = PlanemoGenerator.GenerateSystem(
            PlanetsExtraTestKit.DefaultWorldSeed,
            0,
            4,
            PlanetsExtraTestKit.ForcedConfig());
        Assert.Equal(formatted, PlanetsExtraTestKit.FormatPlanemos(after));
    }

    [Fact]
    public void GoldenSnapshot_IsNotAffectedByPlanemoModule()
    {
        // Модуль планет-сирот не входит в SimulationSnapshot: формат снимка и digest-версия
        // остаются прежними, а сами открытия живут в PlanemoJournal (сессионный слой).
        SimulationSnapshot snapshot = new WorldSimulation(PlanetsExtraTestKit.DefaultWorldSeed).CaptureSnapshot();
        Assert.Equal("darkspace-snapshot-v9", SnapshotDigest.FormatVersion);
        Assert.Equal(12, SnapshotDigest.DecimalPlaces);
        Assert.False(string.IsNullOrEmpty(SnapshotDigest.Compute(snapshot)));
        Assert.DoesNotContain(
            typeof(SimulationSnapshot).GetProperties(),
            property => property.Name.Contains("Planemo", StringComparison.Ordinal));
    }

    private static (PlanemoSession Session, PlanemoInstance Item) FindSession(
        Func<PlanemoInstance, bool> predicate)
    {
        for (int system = 0; system < 800; system++)
        {
            var session = new PlanemoSession();
            session.LoadSystem(PlanetsExtraTestKit.DefaultWorldSeed, 2, system, PlanetsExtraTestKit.ForcedConfig());
            for (int i = 0; i < session.Count; i++)
            {
                if (predicate(session.Planemos[i]))
                {
                    return (session, session.Planemos[i]);
                }
            }
        }

        throw new XunitException("Не нашлось подходящей планеты-сироты за 800 систем.");
    }
}