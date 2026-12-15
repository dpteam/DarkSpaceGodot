using System;
using DarkSpace.Core.ALife;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Economy;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты целочисленной экономики A-Life Phase 0: границы, mean reversion, профили, сделки.</summary>
public sealed class ALifeEconomyTests
{
    [Fact]
    public void InitialStation_MatchesLegacyStationMarket()
    {
        (SystemKey key, _, _) = ALifeTestKit.FindKeys();
        var universe = ALifeTestKit.CreateEnabled();
        Assert.True(universe.WakeSystem(key, 0));
        StationSnapshot snapshot = Assert.IsType<StationSnapshot>(universe.GetStationSnapshot(key));
        SystemStaticInfo info = ALifeSystemStatics.Describe(ALifeTestKit.WorldSeed, key);
        var legacy = new StationMarket(info.Economy, info.SystemSeed);

        Assert.Equal(CommodityCatalog.Count, snapshot.Stock.Length);
        Assert.Equal(CommodityCatalog.Count, snapshot.BuyPrice.Length);
        for (int id = 0; id < CommodityCatalog.Count; id++)
        {
            Assert.Equal(legacy.Stock(id), snapshot.Stock[id]);
            Assert.Equal(legacy.Stock(id), snapshot.BaseTarget[id]);
            Assert.Equal(legacy.BuyPrice(id), snapshot.BuyPrice[id]);
            Assert.Equal(1000, snapshot.DemandPermille[id]);
            Assert.Equal(1000, snapshot.PriceModifierPermille[id]);
            Assert.True(snapshot.SellPrice[id] <= snapshot.BuyPrice[id]);
            Assert.True(snapshot.SellPrice[id] >= 1);
        }
    }

    [Fact]
    public void DivRoundAwayFromZero_HandlesSignsAndZero()
    {
        Assert.Equal(3, EconomyModel.DivRoundAwayFromZero(5, 2));
        Assert.Equal(-3, EconomyModel.DivRoundAwayFromZero(-5, 2));
        Assert.Equal(2, EconomyModel.DivRoundAwayFromZero(4, 2));
        Assert.Equal(-2, EconomyModel.DivRoundAwayFromZero(-4, 2));
        Assert.Equal(1, EconomyModel.DivRoundAwayFromZero(6, 10));
        Assert.Equal(-1, EconomyModel.DivRoundAwayFromZero(-6, 10));
        Assert.Equal(0, EconomyModel.DivRoundAwayFromZero(1, 10));
        Assert.Equal(3, EconomyModel.DivRoundAwayFromZero(-5, -2));
        Assert.Throws<DivideByZeroException>(() => EconomyModel.DivRoundAwayFromZero(1, 0));
    }

    [Fact]
    public void DemandAndStock_MeanRevertToTarget_WithoutNoise()
    {
        int demand = 1000;
        for (int i = 0; i < 400; i++)
        {
            demand = EconomyModel.StepDemand(demand, 1080, 15, 300, 0, 250, 3000);
        }

        Assert.Equal(1080, demand);

        int down = 3000;
        for (int i = 0; i < 800; i++)
        {
            down = EconomyModel.StepDemand(down, 920, 15, 300, 0, 250, 3000);
        }

        Assert.Equal(920, down);

        int stock = 0;
        int restock = EconomyModel.RestockSeconds(4);
        for (int i = 0; i < 1000; i++)
        {
            stock = EconomyModel.StepStock(stock, 100, 15, restock, false, 9999);
        }

        Assert.Equal(100, stock);

        int over = 250;
        for (int i = 0; i < 1000; i++)
        {
            over = EconomyModel.StepStock(over, 100, 15, restock, false, 9999);
        }

        Assert.Equal(100, over);

        int frozen = EconomyModel.StepStock(37, 100, 15, restock, true, 9999);
        Assert.Equal(37, frozen);
        Assert.Equal(9999, EconomyModel.StepStock(9990, 12000, 15, restock, false, 9999));
        Assert.InRange(EconomyModel.RestockSeconds(0), 300, 660);
        Assert.Equal(300, EconomyModel.RestockSeconds(0));
        Assert.Equal(660, EconomyModel.RestockSeconds(6));
    }

    [Fact]
    public void PriceModifier_AndPrices_StayBounded_OverLongRun()
    {
        (SystemKey a, SystemKey b, _) = ALifeTestKit.FindKeys();
        var universe = ALifeTestKit.CreateEnabled();
        universe.WakeSystem(a, 0);
        universe.WakeSystem(b, 0);

        for (int day = 1; day <= 60; day++)
        {
            universe.AdvanceTo(day * 300L);
            if (day % 10 == 0)
            {
                Assert.True(universe.RecordTrade(new StationKey(a), 4, 20, ALifeTradeSide.Buy));
                Assert.True(universe.RecordTrade(new StationKey(a), 4, 15, ALifeTradeSide.Sell));
            }

            foreach (SystemKey key in new[] { a, b })
            {
                StationSnapshot snap = Assert.IsType<StationSnapshot>(universe.GetStationSnapshot(key));
                for (int id = 0; id < CommodityCatalog.Count; id++)
                {
                    Assert.InRange(snap.Stock[id], 0, 9999);
                    Assert.InRange(snap.DemandPermille[id], 250, 3000);
                    Assert.InRange(snap.PriceModifierPermille[id], 800, 1200);
                    Assert.True(snap.BuyPrice[id] >= 1);
                    Assert.True(snap.SellPrice[id] >= 1);
                    Assert.True(snap.SellPrice[id] <= snap.BuyPrice[id]);
                    Assert.True(snap.TargetStock[id] >= 0);
                    Assert.InRange(snap.TradeBiasPermille[id], -250, 250);
                    Assert.InRange(snap.EventBiasPermille[id], -250, 250);
                }
            }
        }
    }

    [Fact]
    public void StationProfiles_AreBoundedAndDifferByEconomy()
    {
        for (int e = 0; e < 6; e++)
        {
            EconomyType economy = (EconomyType)e;
            int produced = 0;
            int consumed = 0;
            for (int id = 0; id < CommodityCatalog.Count; id++)
            {
                int bias = StationEconomyProfiles.GetDemandBiasPermille(economy, id);
                Assert.InRange(bias, StationEconomyProfiles.ProducedDemandBiasPermille, StationEconomyProfiles.ConsumedDemandBiasPermille);
                Assert.Equal(1000 + bias, StationEconomyProfiles.GetEquilibriumDemandPermille(economy, id));
                if (StationEconomyProfiles.IsProduced(economy, id))
                {
                    produced++;
                }

                if (StationEconomyProfiles.IsConsumed(economy, id))
                {
                    consumed++;
                }
            }

            Assert.True(produced > 0);
            Assert.True(consumed > 0);
        }

        Assert.True(StationEconomyProfiles.IsProduced(EconomyType.Agricultural, 0));
        Assert.True(StationEconomyProfiles.IsConsumed(EconomyType.Industrial, 0));
        Assert.True(StationEconomyProfiles.IsProduced(EconomyType.Technocratic, 7));
        Assert.True(StationEconomyProfiles.IsProduced(EconomyType.Religious, 16));
        Assert.True(StationEconomyProfiles.GetFlagDemandBiasPermille(StationFlags.Festival, 4) > 0);
        Assert.Equal(0, StationEconomyProfiles.GetFlagDemandBiasPermille(StationFlags.None, 4));
        Assert.Equal(0, StationEconomyProfiles.GetFlagDemandBiasPermille(StationFlags.Festival, 10));
    }

    [Fact]
    public void AgriculturalProfile_LongRunDemandDriftsAroundEquilibrium()
    {
        SystemKey key = ALifeTestKit.FindKeyWithEconomy(EconomyType.Agricultural);
        var universe = ALifeTestKit.CreateEnabled();
        universe.WakeSystem(key, 0);
        StationSnapshot before = Assert.IsType<StationSnapshot>(universe.GetStationSnapshot(key));
        for (int id = 0; id < CommodityCatalog.Count; id++)
        {
            Assert.Equal(1000, before.DemandPermille[id]);
        }

        long producedSum = 0;
        int producedCount = 0;
        long consumedSum = 0;
        int consumedCount = 0;
        for (int day = 1; day <= 90; day++)
        {
            universe.AdvanceTo(day * 300L);
            StationSnapshot after = Assert.IsType<StationSnapshot>(universe.GetStationSnapshot(key));
            for (int id = 0; id < CommodityCatalog.Count; id++)
            {
                if (StationEconomyProfiles.IsProduced(EconomyType.Agricultural, id))
                {
                    producedSum += after.DemandPermille[id];
                    producedCount++;
                }
                else if (StationEconomyProfiles.IsConsumed(EconomyType.Agricultural, id))
                {
                    consumedSum += after.DemandPermille[id];
                    consumedCount++;
                }
            }
        }

        Assert.True(producedCount > 0 && consumedCount > 0);
        Assert.True(producedSum / producedCount < 1000);
        Assert.True(consumedSum / consumedCount > 1000);
    }

    [Fact]
    public void RecordTrade_ChangesStockAndPriceBias_AndDecays()
    {
        (SystemKey key, _, SystemKey noStation) = ALifeTestKit.FindKeys();
        var universe = ALifeTestKit.CreateEnabled();
        universe.WakeSystem(key, 0);
        universe.WakeSystem(noStation, 0);
        Assert.Null(universe.GetStationSnapshot(noStation));
        Assert.False(universe.RecordTrade(new StationKey(noStation), 0, 1, ALifeTradeSide.Buy));

        StationSnapshot before = Assert.IsType<StationSnapshot>(universe.GetStationSnapshot(key));
        int commodity = 4;
        Assert.True(before.Stock[commodity] > 10);
        int buyPriceBefore = before.BuyPrice[commodity];
        Assert.True(universe.RecordTrade(new StationKey(key), commodity, 10, ALifeTradeSide.Buy));
        StationSnapshot afterBuy = Assert.IsType<StationSnapshot>(universe.GetStationSnapshot(key));
        Assert.Equal(before.Stock[commodity] - 10, afterBuy.Stock[commodity]);
        Assert.True(afterBuy.TradeBiasPermille[commodity] > 0);
        Assert.True(afterBuy.BuyPrice[commodity] >= buyPriceBefore);
        Assert.True(afterBuy.SellPrice[commodity] <= afterBuy.BuyPrice[commodity]);
        Assert.True(afterBuy.PriceModifierPermille[commodity] > before.PriceModifierPermille[commodity]);

        int biasAfterBuy = afterBuy.TradeBiasPermille[commodity];
        Assert.True(universe.RecordTrade(new StationKey(key), commodity, 10_000, ALifeTradeSide.Sell));
        StationSnapshot afterSell = Assert.IsType<StationSnapshot>(universe.GetStationSnapshot(key));
        Assert.Equal(9999, afterSell.Stock[commodity]);
        Assert.True(afterSell.TradeBiasPermille[commodity] < 0);
        Assert.True(afterSell.PriceModifierPermille[commodity] <= before.PriceModifierPermille[commodity]);
        Assert.True(afterSell.SellPrice[commodity] <= afterSell.BuyPrice[commodity]);

        universe.AdvanceTo(15);
        StationSnapshot afterStep = Assert.IsType<StationSnapshot>(universe.GetStationSnapshot(key));
        Assert.True(Math.Abs(afterStep.TradeBiasPermille[commodity]) < Math.Abs(afterSell.TradeBiasPermille[commodity]));
        Assert.True(afterSell.TradeBiasPermille[commodity] <= biasAfterBuy);

        Assert.False(universe.RecordTrade(new StationKey(key), commodity, 0, ALifeTradeSide.Buy));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => universe.RecordTrade(new StationKey(key), CommodityCatalog.Count, 1, ALifeTradeSide.Buy));
    }

    [Fact]
    public void SeedStability_SameSeedSameEconomy_DifferentSeedDifferent()
    {
        (SystemKey key, _, _) = ALifeTestKit.FindKeys();
        var first = ALifeTestKit.CreateEnabled(0x51A7UL);
        var second = ALifeTestKit.CreateEnabled(0x51A7UL);
        var other = ALifeTestKit.CreateEnabled(0x1234UL);
        foreach (LivingUniverse universe in new[] { first, second, other })
        {
            universe.WakeSystem(key, 0);
            universe.AdvanceTo(20 * 300L);
        }

        StationSnapshot a = Assert.IsType<StationSnapshot>(first.GetStationSnapshot(key));
        StationSnapshot b = Assert.IsType<StationSnapshot>(second.GetStationSnapshot(key));
        Assert.Equal(a.Stock, b.Stock);
        Assert.Equal(a.DemandPermille, b.DemandPermille);
        Assert.Equal(a.BuyPrice, b.BuyPrice);
        Assert.Equal(a.PriceModifierPermille, b.PriceModifierPermille);
        Assert.NotEqual(first.ComputeMetaDigest(), other.ComputeMetaDigest());
    }
}
