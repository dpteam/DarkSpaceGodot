using System;
using System.Collections.Generic;
using DarkSpace.Core.ShipMarket;
using DarkSpace.Core.Shipyard;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Unit-тесты счёта верфи и гаража: покупка, сборка, продажа, выбор, ремонт.</summary>
public sealed class ShipMarketLedgerTests
{
    private static readonly ulong WorldSeed = 0x4F4459414C555441UL;

    private static ShipMarketCatalog Catalog(ulong stationSeed = 1234UL, int refresh = 0)
        => ShipMarketGenerator.Generate(ShipMarketKey.Create(WorldSeed, 2, stationSeed, refresh));

    [Fact]
    public void NewLedger_HasStartingCreditsAndEmptyGarage()
    {
        var ledger = new ShipMarketLedger();
        Assert.Equal(ShipMarketLedger.StartingCredits, ledger.Credits);
        Assert.Equal(0, ledger.Garage.Count);
        Assert.True(ledger.Garage.HasSpace);
        Assert.Null(ledger.Garage.Selected);
        Assert.Null(ledger.Garage.SelectedShipId);
        Assert.Equal(ShipMarketGarage.DefaultCapacity, ledger.Garage.Capacity);
    }

    [Fact]
    public void Constructor_ClampsNegativeAndNonFiniteValues()
    {
        Assert.Equal(0.0, new ShipMarketLedger(-100.0).Credits);
        Assert.Equal(0.0, new ShipMarketLedger(double.NaN).Credits);
        Assert.Equal(1, new ShipMarketLedger(10.0, -5).Garage.Capacity);
        Assert.Equal(ShipMarketGarage.MaxCapacity, new ShipMarketLedger(10.0, 9999).Garage.Capacity);
    }

    [Fact]
    public void Purchase_SpendsCredits_AddsToGarage_SelectsFirstShip()
    {
        ShipMarketCatalog catalog = Catalog();
        ShipOffer offer = catalog.Offers[0];
        var ledger = new ShipMarketLedger(credits: 500000.0);

        ShipMarketResult result = ledger.TryPurchase(catalog, offer.OfferIndex, "Станция «Тест»");

        Assert.True(result.Accepted);
        Assert.Equal(ShipMarketIssueCode.None, result.Code);
        Assert.NotNull(result.Ship);
        Assert.Equal(500000.0 - offer.PriceCredits, ledger.Credits, 6);
        Assert.Equal(1, ledger.Garage.Count);
        Assert.True(ledger.IsOfferOwned(offer.ShipId));
        Assert.NotNull(ledger.Garage.Selected);
        Assert.Equal(offer.ShipId, ledger.Garage.SelectedShipId);
        Assert.Equal(offer.ShipId, result.Ship!.ShipId);
        Assert.Equal(offer.Name, result.Ship.Name);
        Assert.Equal(offer.PriceCredits, result.Ship.PurchasePriceCredits, 6);
        Assert.Equal(offer.Rarity, result.Ship.Rarity);
        Assert.Equal("Станция «Тест»", result.Ship.StationName);
        Assert.Equal(offer.OfferIndex, result.Ship.OfferIndex);
        Assert.Equal(0, result.Ship.RefreshIndex);
        Assert.Equal(offer.ConditionPercent, result.Ship.ConditionPercent, 6);
        Assert.Equal(offer.Stats, result.Ship.ComputeStats());
        Assert.Equal(offer.HullId, result.Ship.Build.HullId);
        Assert.Equal(offer.CabinId, result.Ship.Build.CabinId);
        Assert.Equal(offer.Paint.PaletteId, result.Ship.Build.PaletteId);
    }

    [Fact]
    public void Purchase_InsufficientCredits_DoesNotChangeState()
    {
        ShipMarketCatalog catalog = Catalog();
        ShipOffer offer = catalog.Offers[0];
        var ledger = new ShipMarketLedger(credits: offer.PriceCredits - 10.0);

        ShipMarketResult result = ledger.TryPurchase(catalog, offer.OfferIndex);

        Assert.False(result.Accepted);
        Assert.Equal(ShipMarketIssueCode.InsufficientCredits, result.Code);
        Assert.Contains("Не хватает", result.Message);
        Assert.Equal(offer.PriceCredits - 10.0, ledger.Credits, 6);
        Assert.Equal(0, ledger.Garage.Count);
    }

    [Fact]
    public void Purchase_UnknownOffer_FailsWithoutChanges()
    {
        ShipMarketCatalog catalog = Catalog();
        var ledger = new ShipMarketLedger(credits: 500000.0);
        ShipMarketResult result = ledger.TryPurchase(catalog, 99);
        Assert.False(result.Accepted);
        Assert.Equal(ShipMarketIssueCode.UnknownOffer, result.Code);
        Assert.Equal(500000.0, ledger.Credits, 6);
    }

    [Fact]
    public void Purchase_NullCatalog_Throws()
    {
        var ledger = new ShipMarketLedger();
        Assert.Throws<ArgumentNullException>(() => ledger.TryPurchase(null!, 0));
    }

    [Fact]
    public void Purchase_SameOfferTwice_FailsAsAlreadyOwned()
    {
        ShipMarketCatalog catalog = Catalog();
        ShipOffer offer = catalog.Offers[0];
        var ledger = new ShipMarketLedger(credits: 500000.0);
        Assert.True(ledger.TryPurchase(catalog, offer.OfferIndex).Accepted);

        ShipMarketResult second = ledger.TryPurchase(catalog, offer.OfferIndex);

        Assert.False(second.Accepted);
        Assert.Equal(ShipMarketIssueCode.AlreadyOwned, second.Code);
        Assert.Equal(1, ledger.Garage.Count);
        Assert.Equal(500000.0 - offer.PriceCredits, ledger.Credits, 6);
    }

    [Fact]
    public void Purchase_GarageFull_FailsWithoutSpending()
    {
        ShipMarketCatalog catalog = Catalog();
        var ledger = new ShipMarketLedger(credits: 500000.0, garageCapacity: 2);
        Assert.True(ledger.TryPurchase(catalog, catalog.Offers[0].OfferIndex).Accepted);
        Assert.True(ledger.TryPurchase(catalog, catalog.Offers[1].OfferIndex).Accepted);
        double creditsBefore = ledger.Credits;

        ShipMarketResult third = ledger.TryPurchase(catalog, catalog.Offers[2].OfferIndex);

        Assert.False(third.Accepted);
        Assert.Equal(ShipMarketIssueCode.GarageFull, third.Code);
        Assert.Equal(2, ledger.Garage.Count);
        Assert.Equal(creditsBefore, ledger.Credits, 6);
    }

    [Fact]
    public void Select_ChangesActiveShip_AndRejectsUnknownOrCurrent()
    {
        ShipMarketCatalog catalog = Catalog();
        var ledger = new ShipMarketLedger(credits: 500000.0);
        ShipMarketResult first = ledger.TryPurchase(catalog, catalog.Offers[0].OfferIndex);
        ShipMarketResult second = ledger.TryPurchase(catalog, catalog.Offers[1].OfferIndex);
        Assert.Equal(first.Ship!.ShipId, ledger.Garage.SelectedShipId);

        ShipMarketResult same = ledger.TrySelect(first.Ship.ShipId);
        Assert.False(same.Accepted);
        Assert.Equal(ShipMarketIssueCode.AlreadySelected, same.Code);

        ShipMarketResult selected = ledger.TrySelect(second.Ship!.ShipId);
        Assert.True(selected.Accepted);
        Assert.Equal(second.Ship.ShipId, ledger.Garage.SelectedShipId);
        Assert.Equal(second.Ship.ShipId, ledger.Garage.Selected!.ShipId);

        ShipMarketResult unknown = ledger.TrySelect("no-such-ship");
        Assert.False(unknown.Accepted);
        Assert.Equal(ShipMarketIssueCode.UnknownShip, unknown.Code);
        Assert.Equal(second.Ship.ShipId, ledger.Garage.SelectedShipId);
    }

    [Fact]
    public void Sell_ReturnsSaleValue_RemovesShip_AndMovesSelection()
    {
        ShipMarketCatalog catalog = Catalog();
        var ledger = new ShipMarketLedger(credits: 500000.0);
        PurchasedShip first = ledger.TryPurchase(catalog, catalog.Offers[0].OfferIndex).Ship!;
        PurchasedShip second = ledger.TryPurchase(catalog, catalog.Offers[1].OfferIndex).Ship!;
        double creditsBefore = ledger.Credits;
        double expectedRefund = ShipMarketPricing.ComputeSaleValue(second.PurchasePriceCredits);

        ShipMarketResult sold = ledger.TrySell(second.ShipId);

        Assert.True(sold.Accepted);
        Assert.Equal(creditsBefore + expectedRefund, ledger.Credits, 6);
        Assert.Equal(1, ledger.Garage.Count);
        Assert.Equal(first.ShipId, ledger.Garage.SelectedShipId);

        ShipMarketResult missing = ledger.TrySell(second.ShipId);
        Assert.False(missing.Accepted);
        Assert.Equal(ShipMarketIssueCode.UnknownShip, missing.Code);
    }

    [Fact]
    public void Sell_LastShip_ClearsSelection_AndAllowsRebuyingOffer()
    {
        ShipMarketCatalog catalog = Catalog();
        var ledger = new ShipMarketLedger(credits: 500000.0);
        PurchasedShip ship = ledger.TryPurchase(catalog, catalog.Offers[0].OfferIndex).Ship!;
        Assert.True(ledger.TrySell(ship.ShipId).Accepted);
        Assert.Null(ledger.Garage.SelectedShipId);
        Assert.Null(ledger.Garage.Selected);
        Assert.False(ledger.IsOfferOwned(ship.ShipId));
        Assert.True(ledger.TryPurchase(catalog, catalog.Offers[0].OfferIndex).Accepted);
    }

    [Fact]
    public void Repair_RestoresConditionToHundred_AndChargesRepairPrice()
    {
        ShipMarketCatalog catalog = Catalog();
        var ledger = new ShipMarketLedger(credits: 500000.0);
        PurchasedShip ship = ledger.TryPurchase(catalog, catalog.Offers[0].OfferIndex).Ship!;
        if (ship.ConditionPercent >= 100.0)
        {
            Assert.False(ledger.TryRepair(ship.ShipId).Accepted);
            return;
        }

        double expectedPrice = ship.RepairPriceCredits;
        double creditsBefore = ledger.Credits;

        ShipMarketResult repaired = ledger.TryRepair(ship.ShipId);

        Assert.True(repaired.Accepted);
        Assert.NotNull(repaired.Ship);
        Assert.Equal(100.0, repaired.Ship!.ConditionPercent, 6);
        Assert.Equal(100.0, repaired.Ship.Build.HullConditionPercent, 6);
        Assert.Equal(100.0, repaired.Ship.ToBuild().HullConditionPercent, 6);
        Assert.Equal(creditsBefore - expectedPrice, ledger.Credits, 6);
        Assert.Equal(repaired.Ship.Build.HullConditionPercent, ledger.Garage.Find(ship.ShipId)!.ConditionPercent, 6);

        ShipMarketResult again = ledger.TryRepair(ship.ShipId);
        Assert.False(again.Accepted);
        Assert.Equal(ShipMarketIssueCode.AlreadyPristine, again.Code);
        Assert.Equal(creditsBefore - expectedPrice, ledger.Credits, 6);
    }

    [Fact]
    public void Repair_InsufficientCredits_OrUnknownShip_Fails()
    {
        ShipMarketCatalog catalog = Catalog();
        var ledger = new ShipMarketLedger(credits: 500000.0);
        PurchasedShip ship = ledger.TryPurchase(catalog, catalog.Offers[0].OfferIndex).Ship!;
        var poor = new ShipMarketLedger(credits: 0.0);
        Assert.False(poor.TryRepair(ship.ShipId).Accepted);
        Assert.Equal(ShipMarketIssueCode.UnknownShip, poor.TryRepair(ship.ShipId).Code);
        Assert.False(ledger.TryRepair("nope").Accepted);
        Assert.Equal(ShipMarketIssueCode.UnknownShip, ledger.TryRepair("nope").Code);

        // Переносим корабль в бедный счёт вручную через сохранение.
        ShipMarketLedger snapshot = ShipMarketLedger.ReadJson(ledger.ToJson());
        ShipMarketLedger broke = ShipMarketLedger.FromSave(new ShipMarketSaveState
        {
            SchemaVersion = ShipMarketSaveState.CurrentSchemaVersion,
            Credits = 0.0,
            GarageCapacity = 6,
            SelectedShipId = snapshot.Garage.SelectedShipId,
            Ships = snapshot.CaptureSave().Ships,
        });
        ShipMarketResult result = broke.TryRepair(snapshot.Garage.Selected!.ShipId);
        if (snapshot.Garage.Selected.ConditionPercent < 100.0)
        {
            Assert.False(result.Accepted);
            Assert.Equal(ShipMarketIssueCode.InsufficientCredits, result.Code);
            Assert.Equal(0.0, broke.Credits);
        }
    }

    [Fact]
    public void Commission_ValidBuild_ChargesCatalogCost_AndCreatesUniqueIds()
    {
        var ledger = new ShipMarketLedger(credits: 200000.0);
        ShipBuild build = ShipMarketBuildHelper.CreateScratchBuild();
        ShipDerivedStats stats = ShipyardSystem.ComputeStats(build);
        double expectedPrice = ShipMarketPricing.ComputeCommissionPrice(stats);

        ShipMarketResult first = ledger.TryCommission(build, "Станция «Тест»");
        ShipMarketResult second = ledger.TryCommission(build);

        Assert.True(first.Accepted);
        Assert.True(second.Accepted);
        Assert.Equal(2, ledger.Garage.Count);
        Assert.NotEqual(first.Ship!.ShipId, second.Ship!.ShipId);
        Assert.StartsWith("custom-", first.Ship.ShipId, StringComparison.Ordinal);
        Assert.StartsWith("custom-", second.Ship.ShipId, StringComparison.Ordinal);
        Assert.Equal(3, ledger.NextCustomNumber);
        Assert.Equal(-1, first.Ship.OfferIndex);
        Assert.Equal(-1, first.Ship.RefreshIndex);
        Assert.Equal(expectedPrice, first.Ship.PurchasePriceCredits, 6);
        Assert.Equal(200000.0 - (2.0 * expectedPrice), ledger.Credits, 6);
        Assert.Equal(stats, first.Ship.ComputeStats());
        Assert.Equal("Станция «Тест»", first.Ship.StationName);
    }

    [Fact]
    public void Commission_InvalidBuild_InsufficientCredits_OrFullGarage_Fail()
    {
        var ledger = new ShipMarketLedger(credits: 200000.0, garageCapacity: 1);
        ShipBuild invalid = ShipyardSystem.CreateDefault();
        ShipyardOperationResult incompatible = ShipyardSystem.SetEngine(invalid, ShipyardCatalog.HeavyEngineId);
        Assert.False(incompatible.Accepted);
        invalid.HullId = "no-such-hull";
        ShipMarketResult invalidResult = ledger.TryCommission(invalid);
        Assert.False(invalidResult.Accepted);
        Assert.Equal(ShipMarketIssueCode.InvalidBuild, invalidResult.Code);
        Assert.Equal(200000.0, ledger.Credits, 6);

        Assert.Throws<ArgumentNullException>(() => ledger.TryCommission(null!));

        ShipMarketResult poor = new ShipMarketLedger(credits: 100.0).TryCommission(ShipMarketBuildHelper.CreateScratchBuild());
        Assert.False(poor.Accepted);
        Assert.Equal(ShipMarketIssueCode.InsufficientCredits, poor.Code);

        ShipBuild build = ShipMarketBuildHelper.CreateScratchBuild();
        Assert.True(ledger.TryCommission(build).Accepted);
        ShipMarketResult full = ledger.TryCommission(build);
        Assert.False(full.Accepted);
        Assert.Equal(ShipMarketIssueCode.GarageFull, full.Code);
    }

    [Fact]
    public void UpdateBuild_ReplacesBuildButKeepsIdentity_AndRejectsInvalid()
    {
        ShipMarketCatalog catalog = Catalog();
        var ledger = new ShipMarketLedger(credits: 500000.0);
        PurchasedShip ship = ledger.TryPurchase(catalog, catalog.Offers[0].OfferIndex).Ship!;

        ShipBuild updated = ship.ToBuild();
        Assert.True(ShipyardSystem.Rename(updated, "Доработанный").Accepted);
        Assert.True(ShipyardSystem.SetPaint(
            updated,
            ShipyardCatalog.IcePaletteId,
            2,
            0,
            1,
            ShipyardCatalog.OrderEmblemId).Accepted);
        ShipMarketResult result = ledger.TryUpdateBuild(ship.ShipId, updated);

        Assert.True(result.Accepted);
        PurchasedShip stored = ledger.Garage.Find(ship.ShipId)!;
        Assert.Equal("Доработанный", stored.Name);
        Assert.Equal(ShipyardCatalog.IcePaletteId, stored.Build.PaletteId);
        Assert.Equal(ship.PurchasePriceCredits, stored.PurchasePriceCredits, 6);
        Assert.Equal(ship.Rarity, stored.Rarity);
        Assert.Equal(ship.ShipId, stored.ShipId);

        ShipBuild broken = ship.ToBuild();
        broken.HullId = "missing";
        ShipMarketResult rejected = ledger.TryUpdateBuild(ship.ShipId, broken);
        Assert.False(rejected.Accepted);
        Assert.Equal(ShipMarketIssueCode.InvalidBuild, rejected.Code);
        Assert.Equal(ShipMarketIssueCode.UnknownShip, ledger.TryUpdateBuild("nope", updated).Code);
        Assert.Throws<ArgumentNullException>(() => ledger.TryUpdateBuild(ship.ShipId, null!));
    }

    [Fact]
    public void Garage_HandlesDuplicatesAndCapacity()
    {
        ShipMarketCatalog catalog = Catalog();
        PurchasedShip ship = new ShipMarketLedger(credits: 500000.0).TryPurchase(catalog, catalog.Offers[0].OfferIndex).Ship!;
        var garage = new ShipMarketGarage(1);
        Assert.True(garage.TryAdd(ship));
        Assert.False(garage.TryAdd(ship));
        Assert.False(garage.TryAdd(ship with { ShipId = "other" }));
        Assert.Equal("1 / 1", garage.ToString());
        Assert.Equal(0, garage.IndexOf(ship.ShipId));
        Assert.Equal(-1, garage.IndexOf("nope"));
        Assert.False(garage.Select("nope"));
        Assert.True(garage.Replace(ship with { Name = "Новое имя" }));
        Assert.Equal("Новое имя", garage.Find(ship.ShipId)!.Name);
        Assert.True(garage.Select(null));
        Assert.Null(garage.SelectedShipId);
        Assert.False(garage.Remove("nope"));
        Assert.True(garage.Remove(ship.ShipId));
        Assert.Equal(0, garage.Count);
    }
}
