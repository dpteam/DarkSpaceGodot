using System.Globalization;
using DarkSpace.Core.Network;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Simulation.Buffet;
using DarkSpace.Core.Simulation.Missions;
using DarkSpace.Core.Simulation.Run;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты буфета «Усталый штурман»: меню, правила, команда BarOrder, счётчики, запас «с собой», перенос из хаба.</summary>
public sealed class BuffetTests
{
    [Fact]
    public void Menu_HasFiveItemsWithExpectedNamesPricesAndTakeawayRules()
    {
        Assert.Equal(5, BarMenu.Count);
        Assert.Equal(5, BarMenu.Items.Count);
        Assert.Equal("Чай «Калибровка Души»", BarMenu.Items[BarMenu.TeaId].Name);
        Assert.Equal("Компот «Тёмный Разрыв»", BarMenu.Items[BarMenu.KompotId].Name);
        Assert.Equal("Кофе «Доп»", BarMenu.Items[BarMenu.CoffeeId].Name);
        Assert.Equal("Рационы «Валидол»", BarMenu.Items[BarMenu.RationsId].Name);
        Assert.Equal("Борщ «Орбита»", BarMenu.Items[BarMenu.BorschId].Name);
        Assert.Equal(new[] { 8, 6, 10, 12, 15 }, BarMenu.Items.Select(item => item.PriceCredits).ToArray());
        Assert.True(BarMenu.Find(BarMenu.TeaId)!.TakeawayAllowed);
        Assert.True(BarMenu.Find(BarMenu.KompotId)!.TakeawayAllowed);
        Assert.True(BarMenu.Find(BarMenu.CoffeeId)!.TakeawayAllowed);
        Assert.True(BarMenu.Find(BarMenu.RationsId)!.TakeawayAllowed);
        Assert.False(BarMenu.Find(BarMenu.BorschId)!.TakeawayAllowed);
        Assert.Null(BarMenu.Find(-1));
        Assert.Null(BarMenu.Find(5));
        Assert.Equal(0, BarMenu.PriceOf(99));
        Assert.All(BarMenu.Items, item =>
        {
            Assert.False(string.IsNullOrWhiteSpace(item.Name));
            Assert.False(string.IsNullOrWhiteSpace(item.ShortName));
            Assert.False(string.IsNullOrWhiteSpace(item.Description));
            Assert.False(string.IsNullOrWhiteSpace(item.HereLine));
            if (item.TakeawayAllowed)
            {
                Assert.False(string.IsNullOrWhiteSpace(item.TakeawayLine));
            }
        });
    }

    [Fact]
    public void Evaluate_ValidatesItemModeAndCredits_AndBuildsBartenderLines()
    {
        BarOrderOutcome here = BarOrderRules.Evaluate(BarMenu.TeaId, takeaway: false, credits: 1000.0);
        Assert.True(here.Success);
        Assert.Equal(BarOrderRules.HereCode, here.Code);
        Assert.Equal(8, here.PriceCredits);
        Assert.Contains("Чай «Калибровка Души»", here.Text);
        Assert.Contains("здесь", here.Text);
        Assert.Contains(here.Item!.HereLine, here.Text);

        BarOrderOutcome takeaway = BarOrderRules.Evaluate(BarMenu.KompotId, takeaway: true, credits: 6.0);
        Assert.True(takeaway.Success);
        Assert.Equal(BarOrderRules.TakeawayCode, takeaway.Code);
        Assert.Equal(6, takeaway.PriceCredits);
        Assert.Contains("с собой", takeaway.Text);
        Assert.Contains(takeaway.Item!.TakeawayLine, takeaway.Text);

        BarOrderOutcome borschTakeaway = BarOrderRules.Evaluate(BarMenu.BorschId, takeaway: true, credits: 1000.0);
        Assert.False(borschTakeaway.Success);
        Assert.Equal(BarOrderRules.DeniedCode, borschTakeaway.Code);
        Assert.Contains("только здесь", borschTakeaway.Text);

        BarOrderOutcome borschHere = BarOrderRules.Evaluate(BarMenu.BorschId, takeaway: false, credits: 15.0);
        Assert.True(borschHere.Success);
        Assert.Equal(BarOrderRules.HereCode, borschHere.Code);

        BarOrderOutcome invalid = BarOrderRules.Evaluate(42, takeaway: false, credits: 1000.0);
        Assert.False(invalid.Success);
        Assert.Equal(BarOrderRules.DeniedCode, invalid.Code);
        Assert.Null(invalid.Item);

        BarOrderOutcome poor = BarOrderRules.Evaluate(BarMenu.BorschId, takeaway: false, credits: 14.99);
        Assert.False(poor.Success);
        Assert.Equal(BarOrderRules.CreditsCode, poor.Code);
        Assert.Contains("15 кр", poor.Text);
        Assert.Contains("14.99", poor.Text);

        BarOrderOutcome nonFinite = BarOrderRules.Evaluate(BarMenu.TeaId, takeaway: false, credits: double.NaN);
        Assert.False(nonFinite.Success);
        Assert.Equal(BarOrderRules.CreditsCode, nonFinite.Code);

        BarOrderOutcome freeTea = BarOrderRules.Evaluate(BarMenu.TeaId, takeaway: false, credits: 7.0);
        Assert.False(freeTea.Success);
    }

    [Fact]
    public void Evaluate_TextIsIndependentOfCurrentCulture()
    {
        CultureInfo previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ru-RU");
            BarOrderOutcome russian = BarOrderRules.Evaluate(BarMenu.KompotId, takeaway: false, credits: 5.5);
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
            BarOrderOutcome english = BarOrderRules.Evaluate(BarMenu.KompotId, takeaway: false, credits: 5.5);
            Assert.Equal(russian.Code, english.Code);
            Assert.Equal(russian.Text, english.Text);
            Assert.Contains("5.5", russian.Text);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void BarOrder_RequiresDockedStationActiveRunAndValidItem()
    {
        WorldSimulation sim = M0TestKit.NewInStationSystem();
        double startCredits = sim.Credits;

        // Не в доке — отказ, кредиты и счётчики не меняются.
        sim.Enqueue(new BarOrderCommand(1, 0, BarMenu.TeaId, false));
        sim.Advance(M0TestKit.Dt);
        Assert.False(sim.DockedStation);
        Assert.Equal(startCredits, sim.Credits);
        Assert.Equal(BarOrderRules.DeniedCode, LastNotice(sim).Code);
        Assert.Equal(NoticeKind.Warning, LastNotice(sim).Kind);
        Assert.Equal(0, sim.Buffet.OrdersHere);

        M0TestKit.DockAtStation(sim);

        // Неизвестная позиция.
        sim.Enqueue(new BarOrderCommand(1, 1, 99, false));
        sim.Advance(M0TestKit.Dt);
        Assert.Equal(BarOrderRules.DeniedCode, LastNotice(sim).Code);
        Assert.Equal(startCredits, sim.Credits);

        // Борщ навынос — отказ.
        sim.Enqueue(new BarOrderCommand(1, 2, BarMenu.BorschId, true));
        sim.Advance(M0TestKit.Dt);
        Assert.Equal(BarOrderRules.DeniedCode, LastNotice(sim).Code);
        Assert.Equal(startCredits, sim.Credits);
        Assert.Equal(0, sim.Buffet.TakeawayItems[BarMenu.BorschId]);

        // Закрытая смена — отказ.
        sim.Enqueue(new AbandonRunCommand(1, 3));
        sim.Advance(M0TestKit.Dt);
        Assert.Equal(RunStatus.Abandoned, sim.RunStatus);
        sim.Enqueue(new BarOrderCommand(1, 4, BarMenu.TeaId, false));
        sim.Advance(M0TestKit.Dt);
        Assert.Equal(BarOrderRules.DeniedCode, LastNotice(sim).Code);
        Assert.Equal(startCredits, sim.Credits);
        Assert.Equal(0, sim.Buffet.OrdersHere);
    }

    [Fact]
    public void BarOrder_HereAndTakeaway_DeductCreditsTrackCountersAndNotices()
    {
        WorldSimulation sim = M0TestKit.NewInStationSystem();
        M0TestKit.DockAtStation(sim);
        double startCredits = sim.Credits;

        // Чай здесь (8 кр.).
        sim.Enqueue(new BarOrderCommand(1, 1, BarMenu.TeaId, false));
        sim.Advance(M0TestKit.Dt);
        SimulationSnapshot snapshot = sim.CaptureSnapshot();
        Assert.Equal(startCredits - 8, snapshot.Credits, 9);
        Assert.Equal(8.0, snapshot.Buffet.SpentCredits, 9);
        Assert.Equal(1, snapshot.Buffet.OrdersHere);
        Assert.Equal(0, snapshot.Buffet.OrdersTakeaway);
        Assert.Equal(1, snapshot.Buffet.OrdersByItem[BarMenu.TeaId]);
        Assert.Equal(0, snapshot.Buffet.TakeawayItems[BarMenu.TeaId]);
        SimulationNotice teaNotice = LastNotice(sim);
        Assert.Equal(BarOrderRules.HereCode, teaNotice.Code);
        Assert.Equal(NoticeKind.Success, teaNotice.Kind);
        Assert.Contains("Чай «Калибровка Души»", teaNotice.Text);
        Assert.Contains("здесь", teaNotice.Text);

        // Компот с собой ×2 (6 кр. каждый).
        sim.Enqueue(new BarOrderCommand(1, 2, BarMenu.KompotId, true));
        sim.Enqueue(new BarOrderCommand(1, 3, BarMenu.KompotId, true));
        sim.Advance(M0TestKit.Dt);
        snapshot = sim.CaptureSnapshot();
        Assert.Equal(startCredits - 8 - 12, snapshot.Credits, 9);
        Assert.Equal(20.0, snapshot.Buffet.SpentCredits, 9);
        Assert.Equal(1, snapshot.Buffet.OrdersHere);
        Assert.Equal(2, snapshot.Buffet.OrdersTakeaway);
        Assert.Equal(2, snapshot.Buffet.OrdersByItem[BarMenu.KompotId]);
        Assert.Equal(2, snapshot.Buffet.TakeawayItems[BarMenu.KompotId]);
        Assert.Equal(0, snapshot.Buffet.TakeawayItems[BarMenu.TeaId]);
        Assert.Equal(BarOrderRules.TakeawayCode, LastNotice(sim).Code);
        Assert.Contains("с собой", LastNotice(sim).Text);

        // Борщ здесь (15 кр.) и рационы здесь (12 кр.) — разные позиции, счётчики по id.
        sim.Enqueue(new BarOrderCommand(1, 4, BarMenu.BorschId, false));
        sim.Enqueue(new BarOrderCommand(1, 5, BarMenu.RationsId, false));
        sim.Advance(M0TestKit.Dt);
        snapshot = sim.CaptureSnapshot();
        Assert.Equal(startCredits - 8 - 12 - 15 - 12, snapshot.Credits, 9);
        Assert.Equal(47.0, snapshot.Buffet.SpentCredits, 9);
        Assert.Equal(3, snapshot.Buffet.OrdersHere);
        Assert.Equal(2, snapshot.Buffet.OrdersTakeaway);
        Assert.Equal(1, snapshot.Buffet.OrdersByItem[BarMenu.BorschId]);
        Assert.Equal(1, snapshot.Buffet.OrdersByItem[BarMenu.RationsId]);
        Assert.Equal(0, snapshot.Buffet.TakeawayItems[BarMenu.BorschId]);

        // Запас «с собой» отражён в свойстве симуляции.
        Assert.Equal(2, sim.Buffet.TakeawayItems[BarMenu.KompotId]);
    }

    [Fact]
    public void BarOrder_InsufficientCredits_IsDeniedAndNothingChanges()
    {
        (ulong seed, int systemIndex) = M0TestKit.StationWorld();
        var poor = new WorldSimulation(seed, startingCredits: 5.0);
        poor.SetCurrentSystem(0, systemIndex);
        M0TestKit.DockAtStation(poor);
        Assert.Equal(5.0, poor.Credits, 9);

        poor.Enqueue(new BarOrderCommand(1, 1, BarMenu.TeaId, false));
        poor.Advance(M0TestKit.Dt);
        Assert.Equal(5.0, poor.Credits, 9);
        Assert.Equal(BarOrderRules.CreditsCode, LastNotice(poor).Code);
        Assert.Equal(NoticeKind.Warning, LastNotice(poor).Kind);
        Assert.Equal(0, poor.Buffet.OrdersHere);
        Assert.Equal(0.0, poor.Buffet.SpentCredits, 9);
        Assert.Equal(0, poor.Buffet.TakeawayItems[BarMenu.TeaId]);
    }

    [Fact]
    public void BarOrder_FifthHereOrder_AddsBartenderCallbackOnce()
    {
        WorldSimulation sim = M0TestKit.NewInStationSystem();
        M0TestKit.DockAtStation(sim);
        for (int i = 0; i < 5; i++)
        {
            sim.Enqueue(new BarOrderCommand(1, i + 1, BarMenu.TeaId, false));
            sim.Advance(M0TestKit.Dt);
            if (i < 4)
            {
                Assert.DoesNotContain(sim.CaptureSnapshot().Notices, notice => notice.Code == BarOrderRules.FifthOrderCode);
            }
        }

        SimulationSnapshot snapshot = sim.CaptureSnapshot();
        Assert.Equal(5, snapshot.Buffet.OrdersHere);
        Assert.Contains(snapshot.Notices, notice => notice.Code == BarOrderRules.FifthOrderCode);
        Assert.Equal(BarOrderRules.FifthOrderLine, snapshot.Notices.Last(notice => notice.Code == BarOrderRules.FifthOrderCode).Text);
        int fifthCount = snapshot.Notices.Count(notice => notice.Code == BarOrderRules.FifthOrderCode);
        Assert.Equal(1, fifthCount);

        // Шестой заказ «здесь» не повторяет реплику про пятую кружку.
        sim.Enqueue(new BarOrderCommand(1, 6, BarMenu.KompotId, false));
        sim.Advance(M0TestKit.Dt);
        Assert.Equal(1, sim.CaptureSnapshot().Notices.Count(notice => notice.Code == BarOrderRules.FifthOrderCode));
    }

    [Fact]
    public void NextRun_ResetsBuffetRunCountersButKeepsTakeawayStock()
    {
        WorldSimulation sim = M0TestKit.NewInStationSystem();
        M0TestKit.DockAtStation(sim);
        sim.Enqueue(new BarOrderCommand(1, 1, BarMenu.TeaId, true));
        sim.Enqueue(new BarOrderCommand(1, 2, BarMenu.TeaId, false));
        sim.Advance(M0TestKit.Dt);
        Assert.Equal(16.0, sim.Buffet.SpentCredits, 9);
        Assert.Equal(1, sim.Buffet.TakeawayItems[BarMenu.TeaId]);
        Assert.Equal(1, sim.Buffet.OrdersHere);

        sim.Enqueue(new AbandonRunCommand(1, 3));
        sim.Advance(M0TestKit.Dt);
        Assert.Equal(RunStatus.Abandoned, sim.RunStatus);
        sim.Enqueue(new NextRunCommand(1, 4));
        sim.Advance(M0TestKit.Dt);

        SimulationSnapshot snapshot = sim.CaptureSnapshot();
        Assert.Equal(1, snapshot.Run.RunIndex);
        Assert.Equal(RunStatus.Active, snapshot.Run.Status);
        Assert.Equal(WorldSimulation.StartingCredits, snapshot.Credits, 9);
        Assert.Equal(0.0, snapshot.Buffet.SpentCredits, 9);
        Assert.Equal(0, snapshot.Buffet.OrdersHere);
        Assert.Equal(0, snapshot.Buffet.OrdersTakeaway);
        Assert.All(snapshot.Buffet.OrdersByItem.Values, count => Assert.Equal(0, count));
        Assert.Equal(1, snapshot.Buffet.TakeawayItems[BarMenu.TeaId]);
    }

    [Fact]
    public void Constructor_StartingCreditsAndInitialBuffet_CarryPreRunPurchasesIntoSnapshot()
    {
        var ledger = new BarLedger();
        BarOrderOutcome tea = BarOrderRules.Evaluate(BarMenu.TeaId, false, 1000.0);
        Assert.True(tea.Success);
        ledger.Record(tea.Item!, false);
        BarOrderOutcome kompot = BarOrderRules.Evaluate(BarMenu.KompotId, true, 1000.0);
        Assert.True(kompot.Success);
        ledger.Record(kompot.Item!, true);
        BuffetSnapshot preRun = ledger.Capture();

        var sim = new WorldSimulation(
            0x51A7UL,
            runIndex: 0,
            initialMissionOfferIndex: null,
            startingCredits: 1000.0 - preRun.SpentCredits,
            initialBuffet: preRun);
        SimulationSnapshot snapshot = sim.CaptureSnapshot();

        Assert.Equal(986.0, snapshot.Credits, 9);
        Assert.Equal(14.0, snapshot.Buffet.SpentCredits, 9);
        Assert.Equal(1, snapshot.Buffet.OrdersHere);
        Assert.Equal(1, snapshot.Buffet.OrdersTakeaway);
        Assert.Equal(1, snapshot.Buffet.OrdersByItem[BarMenu.TeaId]);
        Assert.Equal(1, snapshot.Buffet.OrdersByItem[BarMenu.KompotId]);
        Assert.Equal(0, snapshot.Buffet.OrdersByItem[BarMenu.BorschId]);
        Assert.Equal(1, snapshot.Buffet.TakeawayItems[BarMenu.KompotId]);
        Assert.Equal(0, snapshot.Buffet.TakeawayItems[BarMenu.TeaId]);
        Assert.Single(snapshot.Notices);
        Assert.Equal("run-started", snapshot.Notices[0].Code);

        // Дефолтные аргументы не меняют поведение и снимок.
        SimulationSnapshot plain = new WorldSimulation(0x51A7UL).CaptureSnapshot();
        SimulationSnapshot explicitNulls = new WorldSimulation(
            0x51A7UL,
            runIndex: 0,
            initialMissionOfferIndex: null,
            startingCredits: null,
            initialBuffet: null).CaptureSnapshot();
        Assert.Equal(SnapshotDigest.Compute(plain), SnapshotDigest.Compute(explicitNulls));
        Assert.Equal(MessageCodec.EncodePayload(plain), MessageCodec.EncodePayload(explicitNulls));
    }

    [Fact]
    public void Constructor_RejectsInvalidStartingCreditsAndBuffet()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new WorldSimulation(0x51A7UL, startingCredits: -1.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new WorldSimulation(0x51A7UL, startingCredits: double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => new WorldSimulation(0x51A7UL, startingCredits: double.PositiveInfinity));

        Assert.Throws<ArgumentException>(() => new WorldSimulation(
            0x51A7UL,
            initialBuffet: BuffetSnapshot.Empty with { SpentCredits = -1.0 }));
        Assert.Throws<ArgumentException>(() => new WorldSimulation(
            0x51A7UL,
            initialBuffet: BuffetSnapshot.Empty with { OrdersHere = -1 }));
        Assert.Throws<ArgumentException>(() => new WorldSimulation(
            0x51A7UL,
            initialBuffet: BuffetSnapshot.Empty with
            {
                OrdersByItem = new Dictionary<int, int> { [0] = 1, [99] = 1 },
            }));
        Assert.Throws<ArgumentException>(() => new WorldSimulation(
            0x51A7UL,
            initialBuffet: BuffetSnapshot.Empty with
            {
                TakeawayItems = new Dictionary<int, int> { [BarMenu.BorschId] = 1 },
            }));
    }

    [Fact]
    public void BarLedger_RecordRejectsTakeawayForBorsch_AndKeepsDeterministicKeyOrder()
    {
        var ledger = new BarLedger();
        BarMenuItem borsch = BarMenu.Items[BarMenu.BorschId];
        Assert.Throws<InvalidOperationException>(() => ledger.Record(borsch, takeaway: true));
        Assert.Throws<ArgumentNullException>(() => ledger.Record(null!, takeaway: false));

        ledger.Record(BarMenu.Items[BarMenu.TeaId], takeaway: true);
        ledger.Record(BarMenu.Items[BarMenu.TeaId], takeaway: false);
        BuffetSnapshot snapshot = ledger.Capture();
        Assert.Equal(new[] { 0, 1, 2, 3, 4 }, snapshot.TakeawayItems.Keys.ToArray());
        Assert.Equal(1, snapshot.TakeawayItems[BarMenu.TeaId]);
        Assert.Equal(2, snapshot.OrdersByItem[BarMenu.TeaId]);
        Assert.Equal(16.0, snapshot.SpentCredits, 9);
    }

    [Fact]
    public void GameServer_CarriesStartingCreditsAndBuffetSnapshot()
    {
        var ledger = new BarLedger();
        ledger.Record(BarMenu.Items[BarMenu.CoffeeId], takeaway: true);
        BuffetSnapshot buffet = ledger.Capture();
        var server = new GameServer(0x51A7UL, runIndex: 0, initialMissionOfferIndex: null, startingCredits: 990.0, initialBuffet: buffet);
        SimulationSnapshot snapshot = server.CurrentSnapshot;
        Assert.Equal(990.0, snapshot.Credits, 9);
        Assert.Equal(10.0, snapshot.Buffet.SpentCredits, 9);
        Assert.Equal(1, snapshot.Buffet.TakeawayItems[BarMenu.CoffeeId]);
    }

    private static SimulationNotice LastNotice(WorldSimulation sim)
    {
        IReadOnlyList<SimulationNotice> notices = sim.CaptureSnapshot().Notices;
        Assert.NotEmpty(notices);
        return notices[^1];
    }
}
