using System;
using System.Collections.Generic;
using DarkSpace.Core.Sectants;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты пряности как редкого ресурса-валюты: названия, цены, добыча, кража и контрабанда.</summary>
public sealed class SpiceCurrencyTests
{
    [Fact]
    public void Catalog_FiveAndValidate()
    {
        Assert.True(SpiceCatalog.Validate(out string? error), error);
        Assert.Equal(5, SpiceCatalog.Count);
        Assert.Equal(SpiceCatalog.Count, SpiceCatalog.All.Count);
        foreach (SpiceDefinition def in SpiceCatalog.All)
        {
            Assert.True(def.BasePrice > 0);
            Assert.NotEmpty(def.LocalNames);
        }
    }

    [Fact]
    public void Ids_AreSeparateFromCommodities()
    {
        foreach (SpiceDefinition def in SpiceCatalog.All)
        {
            Assert.StartsWith("spice_", def.Id, StringComparison.Ordinal);
        }

        Assert.True(SpiceCatalog.Get(SpiceCatalog.ContrabandSpiceId).IsContraband);
        Assert.True(SpiceSystem.IsContraband(SpiceCatalog.ContrabandSpiceId));
        Assert.False(SpiceSystem.IsContraband("spice_amber"));
        Assert.Null(SpiceCatalog.Find("16"));
        Assert.Throws<ArgumentOutOfRangeException>(() => SpiceCatalog.Get("spice_unknown"));
    }

    [Fact]
    public void LocalName_IsDeterministicAndVariesByRegion()
    {
        SpiceSystem first = SpiceSystem.Create(1UL);
        SpiceSystem second = SpiceSystem.Create(1UL);

        string name = first.GetLocalName("spice_amber", 3);
        Assert.False(string.IsNullOrWhiteSpace(name));
        Assert.Equal(name, second.GetLocalName("spice_amber", 3));

        bool varies = false;
        for (int region = 0; region < 8; region++)
        {
            if (!string.Equals(name, first.GetLocalName("spice_amber", region), StringComparison.Ordinal))
            {
                varies = true;
            }
        }

        Assert.True(varies);
    }

    [Fact]
    public void LocalPrice_IsDeterministicAndDemandAffects()
    {
        SpiceSystem first = SpiceSystem.Create(2UL);
        SpiceSystem second = SpiceSystem.Create(2UL);

        int price = first.GetLocalPrice("spice_sun", 4);
        Assert.True(price > 0);
        Assert.Equal(price, second.GetLocalPrice("spice_sun", 4));
        Assert.True(first.GetLocalPrice("spice_sun", 4, 2000) > price);
        Assert.True(first.GetLocalPrice("spice_sun", 4, 50) < price);
        Assert.Equal(
            first.GetLocalPrice("spice_sun", 4, 100),
            first.GetLocalPrice("spice_sun", 4, 50));
    }

    [Fact]
    public void Harvest_AddsStockAndCounts()
    {
        SpiceSystem spice = SpiceSystem.Create(3UL);

        SpiceTradeResult result = spice.Harvest("spice_amber", 10);

        Assert.True(result.Success);
        Assert.Equal(10, spice.GetStock("spice_amber"));
        Assert.Equal(1, spice.Harvests);
        Assert.False(spice.Harvest("spice_amber", 0).Success);
        Assert.False(spice.Harvest("spice_unknown", 5).Success);
    }

    [Fact]
    public void TradeSell_RequiresStockAndAddsCredits()
    {
        SpiceSystem spice = SpiceSystem.Create(4UL);
        spice.Harvest("spice_amber", 5);

        SpiceTradeResult sell = spice.TryTrade("spice_amber", 3, sell: true, regionIndex: 1);
        SpiceTradeResult tooMuch = spice.TryTrade("spice_amber", 10, sell: true);

        Assert.True(sell.Success);
        Assert.Equal(2, spice.GetStock("spice_amber"));
        Assert.True(sell.TotalCredits > 0);
        Assert.True(spice.CreditsEarned > 0);
        Assert.False(tooMuch.Success);
        Assert.Equal(2, spice.GetStock("spice_amber"));
    }

    [Fact]
    public void TradeBuy_AddsStockAndTraded()
    {
        SpiceSystem spice = SpiceSystem.Create(5UL);

        SpiceTradeResult buy = spice.TryTrade("spice_ember", 4, sell: false);

        Assert.True(buy.Success);
        Assert.Equal(4, spice.GetStock("spice_ember"));
        Assert.Equal(0L, spice.CreditsEarned);
        Assert.Equal(4, spice.CaptureState().Find("spice_ember")!.Traded);
    }

    [Fact]
    public void Steal_AddsStockAndStolen()
    {
        SpiceSystem spice = SpiceSystem.Create(6UL);

        SpiceTradeResult result = spice.Steal("spice_frost", 7);

        Assert.True(result.Success);
        Assert.Equal(7, spice.GetStock("spice_frost"));
        Assert.Equal(7, spice.CaptureState().Find("spice_frost")!.Stolen);
        Assert.False(spice.Steal("spice_frost", -1).Success);
    }

    [Fact]
    public void SeizeContraband_OnlyVoid()
    {
        SpiceSystem spice = SpiceSystem.Create(7UL);
        spice.Harvest(SpiceCatalog.ContrabandSpiceId, 5);
        spice.Harvest("spice_amber", 5);

        int seized = spice.SeizeContraband();

        Assert.Equal(5, seized);
        Assert.Equal(5, spice.SeizedUnits);
        Assert.Equal(0, spice.GetStock(SpiceCatalog.ContrabandSpiceId));
        Assert.Equal(5, spice.GetStock("spice_amber"));
        Assert.Equal(0, spice.SeizeContraband());
    }

    [Fact]
    public void Effects_AndSpiceToCredits()
    {
        Assert.Equal(120, SpiceSystem.GetEngineBoostPermille("spice_amber"));
        Assert.Equal(120, SpiceSystem.GetColonyBonusPermille("spice_ember"));
        Assert.Equal(100, SpiceSystem.GetMissionRewardPermille("spice_frost"));
        Assert.Equal(180, SpiceSystem.GetEngineBoostPermille("spice_sun"));

        SpiceSystem spice = SpiceSystem.Create(8UL);
        int price = spice.GetLocalPrice("spice_amber", 2);
        Assert.Equal(price * 2, spice.SpiceToCredits("spice_amber", 2, 2));
        Assert.Equal(0, spice.SpiceToCredits("spice_amber", 0, 2));
    }

    [Fact]
    public void StateNormalize_ClampsAndDropsUnknown()
    {
        var state = new SpiceState
        {
            CreditsEarned = -100,
            SeizedUnits = -5,
            Harvests = -2,
            Stock = new List<SpiceStockEntry>
            {
                new() { SpiceId = "spice_amber", Stock = -10, Stolen = -4, Traded = -1 },
                new() { SpiceId = "spice_amber", Stock = 999999999 },
                new() { SpiceId = "spice_unknown", Stock = 5 },
            },
        };

        state.Normalize();

        Assert.Equal(0L, state.CreditsEarned);
        Assert.Equal(0, state.SeizedUnits);
        Assert.Equal(0, state.Harvests);
        Assert.Single(state.Stock);
        Assert.Equal(0, state.Stock[0].Stock);
        Assert.Equal(0, state.Stock[0].Stolen);
        Assert.Equal(0, state.Stock[0].Traded);
    }
}