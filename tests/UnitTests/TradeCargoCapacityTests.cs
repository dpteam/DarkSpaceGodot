using DarkSpace.Core.Simulation;
using DarkSpace.Core.Simulation.Missions;
using DarkSpace.Core.Systems.Economy;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты лимита торгового трюма 50 ед., частичных покупок, причин отказа и торговой прибыли.</summary>
public sealed class TradeCargoCapacityTests
{
    [Fact]
    public void TradeCargo_IsLimitedTo50_PartialPurchaseAndFullRefusal()
    {
        WorldSimulation sim = M0TestKit.NewInCheapCargoSystem(out int commodityId);
        M0TestKit.DockAtStation(sim);
        StationMarket market = sim.SystemModel.Market;
        int price = market.BuyPrice(commodityId);
        int stockBefore = market.Stock(commodityId);
        double creditsBefore = sim.Credits;

        sim.Enqueue(new BuyCommodityCommand(1, 0, commodityId, 100));
        sim.Advance(M0TestKit.Dt);
        SimulationSnapshot first = sim.CaptureSnapshot();

        Assert.Equal(WorldSimulation.TradeCargoCapacity, first.TradeCargoCapacity);
        Assert.Equal(50, first.TradeCargo[commodityId]);
        Assert.Equal(50, sim.TradeCargoUsed);
        Assert.Equal(stockBefore - 50, market.Stock(commodityId));
        Assert.Equal(creditsBefore - (50L * price), first.Credits, precision: 6);
        Assert.Equal(-50L * price, first.Run.TradeProfitCredits, precision: 6);
        Assert.Contains(first.Notices, n => n.Code == "trade-buy-partial" && n.Text.Contains("50 / 50"));
        Assert.Contains(first.Notices, n => n.Text.Contains("Трюм заполнен: 50 / 50"));

        double creditsAtFull = first.Credits;
        sim.Enqueue(new BuyCommodityCommand(1, 1, commodityId, 1));
        sim.Advance(M0TestKit.Dt);
        SimulationSnapshot second = sim.CaptureSnapshot();
        Assert.Equal(creditsAtFull, second.Credits, precision: 6);
        Assert.Equal(50, second.TradeCargo[commodityId]);
        Assert.Equal(50, sim.TradeCargoUsed);
        Assert.Equal(stockBefore - 50, market.Stock(commodityId));
        SimulationNotice fullNotice = second.Notices[second.Notices.Count - 1];
        Assert.Equal("trade-cargo-full", fullNotice.Code);
        Assert.Equal(NoticeKind.Warning, fullNotice.Kind);
        Assert.Contains("Трюм заполнен: 50 / 50", fullNotice.Text);
    }

    [Fact]
    public void SellFreesCapacity_ThenBuyClampsToRemainingSpace()
    {
        WorldSimulation sim = M0TestKit.NewInCheapCargoSystem(out int commodityId);
        M0TestKit.DockAtStation(sim);
        StationMarket market = sim.SystemModel.Market;
        int buyPrice = market.BuyPrice(commodityId);
        double creditsBefore = sim.Credits;

        sim.Enqueue(new BuyCommodityCommand(1, 0, commodityId, 48));
        sim.Advance(M0TestKit.Dt);
        Assert.Equal(48, sim.TradeCargoUsed);

        sim.Enqueue(new SellCommodityCommand(1, 1, commodityId, 10));
        sim.Advance(M0TestKit.Dt);
        SimulationSnapshot afterSell = sim.CaptureSnapshot();
        Assert.Equal(38, sim.TradeCargoUsed);
        int sellPrice = market.SellPrice(commodityId);
        double creditsAfterSell = creditsBefore - (48L * buyPrice) + (10L * sellPrice);
        Assert.Equal(creditsAfterSell, afterSell.Credits, precision: 6);
        Assert.Contains(afterSell.Notices, n => n.Code == "trade-sell");

        // Свободно 12 мест из 50: запрос 20 урезается до 12.
        sim.Enqueue(new BuyCommodityCommand(1, 2, commodityId, 20));
        sim.Advance(M0TestKit.Dt);
        SimulationSnapshot afterSecondBuy = sim.CaptureSnapshot();
        Assert.Equal(50, sim.TradeCargo[commodityId]);
        Assert.Equal(50, sim.TradeCargoUsed);
        Assert.Equal(creditsAfterSell - (12L * buyPrice), afterSecondBuy.Credits, precision: 6);
        Assert.Contains(afterSecondBuy.Notices, n => n.Code == "trade-buy-partial" && n.Text.Contains("×12 из 20"));
        Assert.Contains(afterSecondBuy.Notices, n => n.Text.Contains("Трюм заполнен: 50 / 50"));
    }

    [Fact]
    public void MultipleCommodities_ShareTotalCapacityOf50()
    {
        WorldSimulation sim = M0TestKit.NewInCheapCargoSystem(out int firstCommodity);
        M0TestKit.DockAtStation(sim);
        StationMarket market = sim.SystemModel.Market;

        sim.Enqueue(new BuyCommodityCommand(1, 0, firstCommodity, 30));
        sim.Advance(M0TestKit.Dt);
        Assert.Equal(30, sim.TradeCargoUsed);

        int secondCommodity = -1;
        for (int id = 0; id < CommodityCatalog.Count; id++)
        {
            if (id != firstCommodity && market.Stock(id) >= 20 && (long)market.BuyPrice(id) * 20 <= sim.Credits)
            {
                secondCommodity = id;
                break;
            }
        }

        Assert.True(secondCommodity >= 0, "Должен найтись второй доступный товар.");
        sim.Enqueue(new BuyCommodityCommand(1, 1, secondCommodity, 30));
        sim.Advance(M0TestKit.Dt);
        SimulationSnapshot snapshot = sim.CaptureSnapshot();
        Assert.Equal(20, snapshot.TradeCargo[secondCommodity]);
        Assert.Equal(30, snapshot.TradeCargo[firstCommodity]);
        Assert.Equal(50, sim.TradeCargoUsed);
        Assert.True(sim.TradeCargoUsed <= snapshot.TradeCargoCapacity);
    }

    [Fact]
    public void WithinStationTrade_IsLossMaking_AndSummaryTradeProfitTracksIt()
    {
        WorldSimulation sim = M0TestKit.NewInCheapCargoSystem(out int commodityId);
        M0TestKit.DockAtStation(sim);
        StationMarket market = sim.SystemModel.Market;
        int buyPrice = market.BuyPrice(commodityId);
        int sellPrice = market.SellPrice(commodityId);
        Assert.True(sellPrice < buyPrice, "Спред внутри станции должен быть убыточным (0.82).");

        sim.Enqueue(new BuyCommodityCommand(1, 0, commodityId, 10));
        sim.Advance(M0TestKit.Dt);
        sim.Enqueue(new SellCommodityCommand(1, 1, commodityId, 10));
        sim.Advance(M0TestKit.Dt);

        SimulationSnapshot snapshot = sim.CaptureSnapshot();
        long expectedProfit = (10L * sellPrice) - (10L * buyPrice);
        Assert.True(expectedProfit < 0);
        Assert.Equal(expectedProfit, snapshot.Run.TradeProfitCredits, precision: 6);
        Assert.Equal(WorldSimulation.StartingCredits + expectedProfit, snapshot.Credits, precision: 6);
        Assert.Empty(snapshot.TradeCargo);
        Assert.Equal(0, sim.TradeCargoUsed);
        Assert.Contains(snapshot.Notices, n => n.Code == "trade-buy");
        Assert.Contains(snapshot.Notices, n => n.Code == "trade-sell");
    }

    [Fact]
    public void BuyCommodity_NoCreditsOrNoStockOrNoDock_ReportsReasonAndDoesNothing()
    {
        WorldSimulation sim = M0TestKit.NewInCheapCargoSystem(out int commodityId);
        sim.Enqueue(new BuyCommodityCommand(1, 0, commodityId, 1));
        sim.Advance(M0TestKit.Dt);
        Assert.Empty(sim.CaptureSnapshot().TradeCargo);
        Assert.Contains(sim.CaptureSnapshot().Notices, n => n.Code == "trade-denied");

        M0TestKit.DockAtStation(sim);
        StationMarket market = sim.SystemModel.Market;

        // Опустошаем кредиты покупкой предметов (предметы не входят в TradeCargo и не бьют по лимиту 50).
        int maxPrice = 0;
        int maxPriceCommodity = -1;
        for (int guard = 0; guard < 30; guard++)
        {
            maxPrice = 0;
            maxPriceCommodity = -1;
            for (int id = 0; id < CommodityCatalog.Count; id++)
            {
                if (market.Stock(id) > 0 && market.BuyPrice(id) > maxPrice)
                {
                    maxPrice = market.BuyPrice(id);
                    maxPriceCommodity = id;
                }
            }

            if (sim.Credits < maxPrice)
            {
                break;
            }

            sim.Enqueue(new BuyItemCommand(1, 100 + guard, 14, 1));
            sim.Advance(M0TestKit.Dt);
        }

        Assert.True(maxPriceCommodity >= 0);
        Assert.True(sim.Credits < maxPrice);
        double creditsBefore = sim.Credits;
        sim.Enqueue(new BuyCommodityCommand(1, 50, maxPriceCommodity, 1));
        sim.Advance(M0TestKit.Dt);
        SimulationSnapshot noCredits = sim.CaptureSnapshot();
        Assert.Equal(creditsBefore, noCredits.Credits, precision: 6);
        Assert.Empty(noCredits.TradeCargo);
        SimulationNotice last = noCredits.Notices[noCredits.Notices.Count - 1];
        Assert.Equal("trade-no-credits", last.Code);
        Assert.Contains("Не хватает кредитов", last.Text);
    }

    [Fact]
    public void SellCommodity_NotOwned_ReportsAndDoesNothing()
    {
        WorldSimulation sim = M0TestKit.NewInCheapCargoSystem(out int commodityId);
        M0TestKit.DockAtStation(sim);
        double creditsBefore = sim.Credits;
        sim.Enqueue(new SellCommodityCommand(1, 0, commodityId, 3));
        sim.Advance(M0TestKit.Dt);
        SimulationSnapshot snapshot = sim.CaptureSnapshot();
        Assert.Equal(creditsBefore, snapshot.Credits, precision: 6);
        Assert.Empty(snapshot.TradeCargo);
        SimulationNotice last = snapshot.Notices[snapshot.Notices.Count - 1];
        Assert.Equal("trade-sell-none", last.Code);
        Assert.Contains("В трюме нет", last.Text);
    }
}
