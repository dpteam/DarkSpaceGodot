using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Generation;
using DarkSpace.Core.Network;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Simulation.Missions;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Physics;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты редких контрактов-обёрток: выбор, редкость, последствия и полный цикл.</summary>
public sealed class RareContractWrappersTests
{
    private sealed record RareFinding(ulong WorldSeed, int SystemIndex, int RunIndex, MissionOffer Offer);

    private static readonly object CacheGate = new();
    private static Dictionary<(RareContractKind Kind, MissionType Type), RareFinding>? _findings;

    private static StarSystemModel StationModel(out ulong seed, out int systemIndex)
    {
        (seed, systemIndex) = M0TestKit.StationWorld();
        return StarSystemModel.Create(GalaxyGenerator.GenerateGalaxy(seed, 0), systemIndex);
    }

    private static Dictionary<(RareContractKind Kind, MissionType Type), RareFinding> ScanFindings()
    {
        var result = new Dictionary<(RareContractKind, MissionType), RareFinding>();
        for (ulong worldSeed = 0; worldSeed < 2048 && result.Count < 4; worldSeed++)
        {
            GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(worldSeed, 0);
            for (int systemIndex = 0; systemIndex < galaxy.StarCount && result.Count < 4; systemIndex++)
            {
                StarSystemModel model = StarSystemModel.Create(galaxy, systemIndex);
                if (!model.HasStation || model.BodyCount == 0)
                {
                    continue;
                }

                for (int runIndex = 0; runIndex < 4 && result.Count < 4; runIndex++)
                {
                    IReadOnlyList<MissionOffer> offers = MissionGenerator.GenerateOffers(
                        worldSeed,
                        0,
                        systemIndex,
                        runIndex,
                        0,
                        model);
                    foreach (MissionOffer offer in offers)
                    {
                        RareContractKind kind = RareContractWrappers.Classify(offer);
                        if (kind == RareContractKind.None)
                        {
                            continue;
                        }

                        var key = (kind, offer.Type);
                        if (!result.ContainsKey(key))
                        {
                            result[key] = new RareFinding(worldSeed, systemIndex, runIndex, offer);
                        }
                    }
                }
            }
        }

        return result;
    }

    private static RareFinding FindRare(RareContractKind kind, MissionType type)
    {
        lock (CacheGate)
        {
            _findings ??= ScanFindings();
            Assert.True(
                _findings.TryGetValue((kind, type), out RareFinding? finding),
                $"Не найдена доска с редкой обёрткой {kind} ({type}).");
            return finding!;
        }
    }

    private static WorldSimulation CreateSimulationFor(RareFinding finding)
    {
        var sim = new WorldSimulation(finding.WorldSeed, runIndex: finding.RunIndex);
        sim.SetCurrentSystem(0, finding.SystemIndex);
        return sim;
    }

    private static bool HasNotice(SimulationSnapshot snapshot, string code)
    {
        foreach (SimulationNotice notice in snapshot.Notices)
        {
            if (notice.Code == code)
            {
                return true;
            }
        }

        return false;
    }

    private static int NoticeCount(SimulationSnapshot snapshot, string code)
    {
        int count = 0;
        foreach (SimulationNotice notice in snapshot.Notices)
        {
            if (notice.Code == code)
            {
                count++;
            }
        }

        return count;
    }

    [Fact]
    public void ChooseKind_IsDeterministic_OnlyOnAnchorSlots_AndNeverReplacesSurvey()
    {
        ulong seed = 0x571A7104UL;
        for (ulong world = 0; world < 32; world++)
        {
            for (int run = 0; run < 4; run++)
            {
                for (int offerIndex = 0; offerIndex < 9; offerIndex++)
                {
                    foreach (MissionType type in new[] { MissionType.Delivery, MissionType.Survey, MissionType.Supply })
                    {
                        RareContractKind first = RareContractWrappers.ChooseKind(
                            seed + world,
                            0,
                            0,
                            run,
                            offerIndex,
                            type);
                        RareContractKind second = RareContractWrappers.ChooseKind(
                            seed + world,
                            0,
                            0,
                            run,
                            offerIndex,
                            type);
                        Assert.Equal(first, second);
                        if (offerIndex % RareContractWrappers.RareSlotPeriod != 0 || type == MissionType.Survey)
                        {
                            Assert.Equal(RareContractKind.None, first);
                        }
                    }
                }
            }
        }
    }

    [Fact]
    public void GenerateOffers_WrappersAreRare_ReachableAllThree_AndAtMostOnePerBoard()
    {
        StarSystemModel model = StationModel(out ulong stationSeed, out int systemIndex);
        const int boardsPerRun = 4; // курсоры 0,1,2,3 — проверяют перекрывающиеся окна
        var kindsSeen = new HashSet<RareContractKind>();
        int totalBoards = 0;
        int rareBoards = 0;
        for (ulong offset = 0; offset < 160; offset++)
        {
            ulong worldSeed = stationSeed + offset;
            for (int runIndex = 0; runIndex < 3; runIndex++)
            {
                for (int cursor = 0; cursor < boardsPerRun; cursor++)
                {
                    IReadOnlyList<MissionOffer> board = MissionGenerator.GenerateOffers(
                        worldSeed,
                        0,
                        systemIndex,
                        runIndex,
                        cursor,
                        model);
                    totalBoards++;
                    int rareCount = 0;
                    RareContractKind boardKind = RareContractKind.None;
                    foreach (MissionOffer offer in board)
                    {
                        RareContractKind kind = RareContractWrappers.Classify(offer);
                        if (kind == RareContractKind.None)
                        {
                            continue;
                        }

                        rareCount++;
                        boardKind = kind;
                        kindsSeen.Add(kind);
                        Assert.NotEqual(RareContractKind.None, boardKind);
                        Assert.True(offer.Type is MissionType.Delivery or MissionType.Supply);
                        Assert.Contains(offer.TargetPlanetName, offer.Summary);
                        Assert.Contains(RareContractWrappers.Badge, offer.Summary);
                        Assert.Equal(offer, MissionGenerator.GenerateOffer(
                            worldSeed,
                            0,
                            systemIndex,
                            runIndex,
                            offer.OfferIndex,
                            model));
                    }

                    Assert.True(rareCount <= 1, "На доске допускается не более одной редкой обёртки.");
                    if (rareCount == 1)
                    {
                        rareBoards++;
                    }
                }
            }
        }

        Assert.True(rareBoards > 0, "Редкие обёртки должны достижимы.");
        Assert.Contains(RareContractKind.CursedToaster, kindsSeen);
        Assert.Contains(RareContractKind.SpecialCake, kindsSeen);
        Assert.Contains(RareContractKind.CargoCompanion, kindsSeen);

        // 1 из 6 на слоте-кандидате и 2/3 пригодных типов ≈ 1/9 досок; проверяем широкий детерминированный коридор.
        double rate = (double)rareBoards / totalBoards;
        Assert.InRange(rate, 0.04, 0.20);
    }

    [Fact]
    public void WrappedOffer_KeepsSchemaAndRoundTripsThroughMessageCodec()
    {
        RareFinding finding = FindRare(RareContractKind.SpecialCake, MissionType.Delivery);
        MissionOffer offer = finding.Offer;
        Assert.True(offer.DeadlineSeconds > 0.0);
        Assert.InRange(
            offer.DeadlineSeconds,
            MissionGenerator.DeliveryDeadlineMinSeconds,
            MissionGenerator.DeliveryDeadlineMaxSeconds);

        string json = MessageCodec.EncodePayload(offer);
        MissionOffer? decoded = MessageCodec.DecodePayload<MissionOffer>(json);
        Assert.NotNull(decoded);
        Assert.Equal(offer, decoded);
        Assert.Equal(RareContractKind.SpecialCake, RareContractWrappers.Classify(decoded!));
        Assert.Equal("«Торт особой важности»", RareContractWrappers.DisplayName(RareContractKind.SpecialCake));
    }

    [Fact]
    public void GoldenSeed_InitialBoardHasNoRareWrappers_AndDigestStaysV9()
    {
        SimulationSnapshot snapshot = new WorldSimulation(0x51A7UL).CaptureSnapshot();
        Assert.Equal("darkspace-snapshot-v9", SnapshotDigest.FormatVersion);
        Assert.Equal(3, snapshot.MissionOffers.Count);
        foreach (MissionOffer offer in snapshot.MissionOffers)
        {
            Assert.False(RareContractWrappers.IsRare(offer));
        }
    }

    [Fact]
    public void ModifierFunctions_AreDeterministic_AndProduceDistinctOutcomes()
    {
        var toasterValues = new HashSet<int>();
        var companionValues = new HashSet<int>();
        for (ulong seed = 0; seed < 128; seed++)
        {
            int t1 = RareContractWrappers.ToasterAdjustment(seed, 0);
            int t2 = RareContractWrappers.ToasterAdjustment(seed, 0);
            Assert.Equal(t1, t2);
            toasterValues.Add(t1);

            int c1 = RareContractWrappers.CompanionAdjustment(seed, 3);
            int c2 = RareContractWrappers.CompanionAdjustment(seed, 3);
            Assert.Equal(c1, c2);
            companionValues.Add(c1);
        }

        Assert.Contains(RareContractWrappers.ToasterBonusCredits, toasterValues);
        Assert.Contains(RareContractWrappers.ToasterSmallBonusCredits, toasterValues);
        Assert.Contains(-RareContractWrappers.ToasterPenaltyCredits, toasterValues);
        Assert.Contains(RareContractWrappers.CompanionTipCredits, companionValues);
        Assert.Contains(-RareContractWrappers.CompanionDeductionCredits, companionValues);

        // Торт: градации по доле срока.
        Assert.Equal(RareContractWrappers.CakeFastBonusCredits, RareContractWrappers.CakeAdjustment(25.0, 100.0));
        Assert.Equal(RareContractWrappers.CakeFastBonusCredits, RareContractWrappers.CakeAdjustment(50.0, 100.0));
        Assert.Equal(RareContractWrappers.CakeSteadyBonusCredits, RareContractWrappers.CakeAdjustment(60.0, 100.0));
        Assert.Equal(0, RareContractWrappers.CakeAdjustment(80.0, 100.0));
        Assert.Equal(-RareContractWrappers.CakeMeltedPenaltyCredits, RareContractWrappers.CakeAdjustment(95.0, 100.0));
        Assert.Equal(0, RareContractWrappers.CakeAdjustment(10.0, 0.0));

        // Дедлайн торта сокращается, но остаётся в границах доставки.
        Assert.Equal(170.0, RareContractWrappers.ApplyCakeDeadline(200.0, 150.0, 300.0));
        Assert.Equal(150.0, RareContractWrappers.ApplyCakeDeadline(160.0, 150.0, 300.0));
        // На новых границах доставки «торт» от дальней планеты всё ещё выполним (не ниже минимума).
        Assert.Equal(
            425.0,
            RareContractWrappers.ApplyCakeDeadline(
                500.0,
                MissionGenerator.DeliveryDeadlineMinSeconds,
                MissionGenerator.DeliveryDeadlineMaxSeconds));
        Assert.Equal(
            MissionGenerator.DeliveryDeadlineMinSeconds,
            RareContractWrappers.ApplyCakeDeadline(
                MissionGenerator.DeliveryDeadlineMinSeconds,
                MissionGenerator.DeliveryDeadlineMinSeconds,
                MissionGenerator.DeliveryDeadlineMaxSeconds));
    }

    [Theory]
    [InlineData(RareContractKind.CursedToaster, MissionType.Delivery)]
    [InlineData(RareContractKind.SpecialCake, MissionType.Delivery)]
    [InlineData(RareContractKind.CargoCompanion, MissionType.Delivery)]
    [InlineData(RareContractKind.CargoCompanion, MissionType.Supply)]
    public void RareWrapper_FullCycle_AddsNoticesAndAppliesPayoutModifier(
        RareContractKind kind,
        MissionType type)
    {
        RareFinding finding = FindRare(kind, type);
        string stage = kind switch
        {
            RareContractKind.CursedToaster => "toaster",
            RareContractKind.SpecialCake => "cake",
            _ => "companion",
        };

        WorldSimulation sim = CreateSimulationFor(finding);
        M0TestKit.DockAtStation(sim);

        SimulationSnapshot board = sim.CaptureSnapshot();
        MissionOffer offer = null!;
        foreach (MissionOffer candidate in board.MissionOffers)
        {
            if (candidate.OfferIndex == finding.Offer.OfferIndex)
            {
                offer = candidate;
                break;
            }
        }

        Assert.NotNull(offer);
        Assert.Equal(kind, RareContractWrappers.Classify(offer));
        double creditsBefore = sim.Credits;
        double creditsBeforePayout = creditsBefore;
        int reputationBefore = sim.ReputationFor(offer.Faction);

        MissionState accepted = M0TestKit.Accept(sim, offer);
        SimulationSnapshot afterAccept = sim.CaptureSnapshot();
        Assert.Contains(afterAccept.Notices, n => n.Code == "mission-accepted");
        Assert.True(HasNotice(afterAccept, $"rare-{stage}-accepted"), $"Нет уведомления rare-{stage}-accepted.");
        Assert.Equal(1, NoticeCount(afterAccept, $"rare-{stage}-accepted"));

        // Уходим со станции: статус InTransit и реплика в полёте (ровно один раз).
        sim.InitializeShip(WorldSimulation.ShipSpawn, Vector3D.Zero);
        sim.Advance(M0TestKit.Dt);
        SimulationSnapshot inTransit = sim.CaptureSnapshot();
        Assert.Equal(MissionStatus.InTransit, inTransit.Mission!.Status);
        Assert.Equal(1, NoticeCount(inTransit, $"rare-{stage}-flight"));
        M0TestKit.Advance(sim, 5);
        Assert.Equal(1, NoticeCount(sim.CaptureSnapshot(), $"rare-{stage}-flight"));

        if (offer.Type == MissionType.Supply)
        {
            // Возвращаемся на станцию за товаром (контракт принят, доска уже сдвинута).
            M0TestKit.DockAtStation(sim);
            M0TestKit.BuySupplyCargo(sim, offer);
            creditsBeforePayout = sim.Credits;
            sim.InitializeShip(WorldSimulation.ShipSpawn, Vector3D.Zero);
            sim.Advance(M0TestKit.Dt);
        }

        M0TestKit.LandOnBody(sim, offer.TargetBodyIndex);
        SimulationSnapshot landed = sim.CaptureSnapshot();
        Assert.Equal(MissionStatus.ReadyToReport, landed.Mission!.Status);
        Assert.Contains(landed.Notices, n => n.Code == "mission-ready");
        Assert.Equal(1, NoticeCount(landed, $"rare-{stage}-landed"));

        M0TestKit.DockAtStation(sim);
        SimulationSnapshot completed = sim.CaptureSnapshot();
        Assert.Null(completed.Mission);
        Assert.Equal(1, completed.Run.MissionsCompleted);

        double elapsed = Math.Max(0.0, completed.SimTime - accepted.AcceptedAtSimTime);
        int expectedAdjustment = RareContractWrappers.CompletionAdjustment(
            kind,
            sim.WorldSeed,
            offer.OfferIndex,
            elapsed,
            offer.DeadlineSeconds);
        int expectedPayout = offer.RewardCredits + expectedAdjustment;
        Assert.True(expectedPayout > 0);
        Assert.Equal(creditsBeforePayout + expectedPayout, completed.Credits, precision: 9);
        Assert.Equal(expectedPayout, completed.Run.EarnedCredits, precision: 9);
        Assert.Equal(expectedPayout, completed.Run.MissionRewardCredits, precision: 9);
        Assert.Equal(reputationBefore + offer.RewardReputation, sim.ReputationFor(offer.Faction));
        Assert.Contains(completed.Notices, n => n.Code == "mission-completed" && n.Text.Contains("+" + expectedPayout + " кр"));
        Assert.True(HasNotice(completed, $"rare-{stage}-completed"), $"Нет уведомления rare-{stage}-completed.");
        Assert.Equal(1, NoticeCount(completed, $"rare-{stage}-completed"));

        if (kind == RareContractKind.SpecialCake)
        {
            // Быстрая посадка через тестовый помощник укладывается в половину срока: бонус за скорость.
            Assert.Equal(RareContractWrappers.CakeFastBonusCredits, expectedAdjustment);
        }
    }

    [Fact]
    public void CakeHurry_AndShakeNotices_FireOncePerContract()
    {
        RareFinding finding = FindRare(RareContractKind.SpecialCake, MissionType.Delivery);
        string stage = "cake";
        WorldSimulation sim = CreateSimulationFor(finding);
        M0TestKit.DockAtStation(sim);
        MissionOffer offer = finding.Offer;
        M0TestKit.Accept(sim, offer);

        // Ждём, пока останется меньше 25 % срока: должно прийти одно предупреждение о спешке.
        double untilHurry = offer.DeadlineSeconds * 0.80;
        int steps = (int)Math.Ceiling(untilHurry);
        for (int i = 0; i < steps; i++)
        {
            sim.Advance(1.0);
        }

        SimulationSnapshot snapshot = sim.CaptureSnapshot();
        Assert.NotNull(snapshot.Mission);
        Assert.Equal(1, NoticeCount(snapshot, $"rare-{stage}-hurry"));
        sim.Advance(1.0);
        Assert.Equal(1, NoticeCount(sim.CaptureSnapshot(), $"rare-{stage}-hurry"));
    }
}
