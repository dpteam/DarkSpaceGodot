using System;
using DarkSpace.Core.ShipMarket;
using DarkSpace.Core.Shipyard;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Unit-тесты общего кошелька верфи (<see cref="IShipyardWallet"/>): списание/начисление,
/// нехватка кредитов, атомарность транзакций и восстановление гаража поверх чужого баланса.
/// </summary>
public sealed class ShipMarketWalletTests
{
    private static readonly ulong WorldSeed = 0x4F4459414C555441UL;

    private static ShipMarketCatalog Catalog(ulong stationSeed = 1234UL, int refresh = 0)
        => ShipMarketGenerator.Generate(ShipMarketKey.Create(WorldSeed, 2, stationSeed, refresh));

    [Fact]
    public void Ledger_UsesSharedWallet_ForAllTransactions()
    {
        ShipMarketCatalog catalog = Catalog();
        ShipOffer offer = catalog.Offers[0];
        var wallet = new LocalShipyardWallet(500000.0);
        var ledger = new ShipMarketLedger(wallet);

        Assert.Equal(500000.0, ledger.Credits, 6);

        ShipMarketResult bought = ledger.TryPurchase(catalog, offer.OfferIndex, "Станция «Общий счёт»");
        Assert.True(bought.Accepted);
        Assert.Equal(500000.0 - offer.PriceCredits, wallet.BalanceCredits, 6);
        Assert.Equal(wallet.BalanceCredits, ledger.Credits, 6);

        // Внешнее пополнение кошелька сразу видно счёту верфи.
        wallet.Receive(1000.0);
        Assert.Equal(501000.0 - offer.PriceCredits, ledger.Credits, 6);

        PurchasedShip sold = ledger.TrySell(bought.Ship!.ShipId).Ship!;
        Assert.Equal(0, ledger.Garage.Count);
        Assert.Equal(501000.0 - offer.PriceCredits + sold.SaleValueCredits, wallet.BalanceCredits, 6);

        double beforeCommission = wallet.BalanceCredits;
        ShipBuild build = ShipMarketBuildHelper.CreateScratchBuild();
        ShipMarketResult made = ledger.TryCommission(build, "Станция «Общий счёт»");
        Assert.True(made.Accepted);
        double commission = ShipMarketPricing.ComputeCommissionPrice(ShipyardSystem.ComputeStats(build));
        Assert.Equal(beforeCommission - commission, wallet.BalanceCredits, 6);

        Assert.True(ShipyardSystem.SetCondition(build, 40.0).Accepted);
        Assert.True(ledger.TryUpdateBuild(made.Ship!.ShipId, build).Accepted);
        PurchasedShip damaged = ledger.Garage.Find(made.Ship.ShipId)!;
        double beforeRepair = wallet.BalanceCredits;
        ShipMarketResult repaired = ledger.TryRepair(damaged.ShipId);
        Assert.True(repaired.Accepted);
        Assert.Equal(beforeRepair - damaged.RepairPriceCredits, wallet.BalanceCredits, 6);
        Assert.Equal(100.0, ledger.Garage.Find(damaged.ShipId)!.ConditionPercent, 6);

        double beforeRefresh = wallet.BalanceCredits;
        Assert.True(ledger.TryPayRefreshFee().Accepted);
        Assert.Equal(beforeRefresh - ShipMarketLedger.RefreshFeeCredits, wallet.BalanceCredits, 6);
    }

    [Fact]
    public void Ledger_InsufficientSharedWallet_RejectsWithoutChanges()
    {
        ShipMarketCatalog catalog = Catalog();
        ShipOffer offer = catalog.Offers[0];
        var wallet = new LocalShipyardWallet(10.0);
        var ledger = new ShipMarketLedger(wallet);

        ShipMarketResult result = ledger.TryPurchase(catalog, offer.OfferIndex);

        Assert.False(result.Accepted);
        Assert.Equal(ShipMarketIssueCode.InsufficientCredits, result.Code);
        Assert.Contains("Не хватает", result.Message, StringComparison.Ordinal);
        Assert.Contains("кр.", result.Message, StringComparison.Ordinal);
        Assert.Equal(10.0, wallet.BalanceCredits, 6);
        Assert.Equal(0, ledger.Garage.Count);
        Assert.Null(ledger.Garage.SelectedShipId);
    }

    [Fact]
    public void Ledger_WalletRejectionIsAtomic_NoGarageChange()
    {
        ShipMarketCatalog catalog = Catalog();
        var wallet = new RefusingWallet(500000.0);
        var ledger = new ShipMarketLedger(wallet);

        ShipMarketResult result = ledger.TryPurchase(catalog, catalog.Offers[0].OfferIndex);

        Assert.False(result.Accepted);
        Assert.Equal(ShipMarketIssueCode.InsufficientCredits, result.Code);
        Assert.Equal(0, ledger.Garage.Count);
        Assert.Equal(500000.0, wallet.BalanceCredits, 6);
    }

    [Fact]
    public void Ledger_FullGarage_DoesNotSpendSharedWallet()
    {
        ShipMarketCatalog catalog = Catalog();
        var wallet = new LocalShipyardWallet(500000.0);
        var ledger = new ShipMarketLedger(wallet, garageCapacity: 1);
        Assert.True(ledger.TryPurchase(catalog, catalog.Offers[0].OfferIndex).Accepted);
        double afterFirst = wallet.BalanceCredits;

        ShipMarketResult second = ledger.TryPurchase(catalog, catalog.Offers[1].OfferIndex);

        Assert.False(second.Accepted);
        Assert.Equal(ShipMarketIssueCode.GarageFull, second.Code);
        Assert.Equal(afterFirst, wallet.BalanceCredits, 6);
        Assert.Equal(1, ledger.Garage.Count);
    }

    [Fact]
    public void Ledger_CommissionInsufficient_DoesNotSpend()
    {
        var wallet = new LocalShipyardWallet(0.0);
        var ledger = new ShipMarketLedger(wallet);
        ShipBuild build = ShipMarketBuildHelper.CreateScratchBuild();

        ShipMarketResult result = ledger.TryCommission(build);

        Assert.False(result.Accepted);
        Assert.Equal(ShipMarketIssueCode.InsufficientCredits, result.Code);
        Assert.Equal(0, ledger.Garage.Count);
        Assert.Equal(0.0, wallet.BalanceCredits, 6);
    }

    [Fact]
    public void LocalWallet_GuardsInvalidAndOversizedAmounts()
    {
        var wallet = new LocalShipyardWallet(100.0);

        Assert.False(wallet.TrySpend(-1.0));
        Assert.False(wallet.TrySpend(double.NaN));
        Assert.False(wallet.TrySpend(double.PositiveInfinity));
        Assert.False(wallet.TrySpend(100.5));
        Assert.Equal(100.0, wallet.BalanceCredits, 6);
        Assert.True(wallet.TrySpend(100.0));
        Assert.Equal(0.0, wallet.BalanceCredits, 6);

        wallet.Receive(-5.0);
        wallet.Receive(double.NaN);
        Assert.Equal(0.0, wallet.BalanceCredits, 6);
        wallet.Receive(12.5);
        Assert.Equal(12.5, wallet.BalanceCredits, 6);
        Assert.Equal(0.0, new LocalShipyardWallet(double.NaN).BalanceCredits);
        Assert.Equal(0.0, new LocalShipyardWallet(-50.0).BalanceCredits);
    }

    [Fact]
    public void AdapterWallet_RejectsInvalidDelegatesAndAmounts()
    {
        Assert.Throws<ArgumentNullException>(() => new ShipyardWallet(null!, _ => true, _ => { }));
        Assert.Throws<ArgumentNullException>(() => new ShipyardWallet(() => 1.0, null!, _ => { }));

        double balance = 50.0;
        var wallet = new ShipyardWallet(
            () => balance,
            amount =>
            {
                balance -= amount;
                return true;
            },
            amount => balance += amount);

        Assert.False(wallet.TrySpend(-5.0));
        Assert.False(wallet.TrySpend(double.NaN));
        Assert.False(wallet.TrySpend(60.0));
        Assert.Equal(50.0, wallet.BalanceCredits, 6);
        Assert.True(wallet.TrySpend(20.0));
        Assert.Equal(30.0, wallet.BalanceCredits, 6);
        wallet.Receive(-1.0);
        Assert.Equal(30.0, wallet.BalanceCredits, 6);
        wallet.Receive(5.0);
        Assert.Equal(35.0, wallet.BalanceCredits, 6);
    }

    [Fact]
    public void SharedWallet_CaptureAndRestore_IgnoreSavedCredits()
    {
        ShipMarketCatalog catalog = Catalog();
        var sourceWallet = new LocalShipyardWallet(500000.0);
        var source = new ShipMarketLedger(sourceWallet);
        PurchasedShip ship = source.TryPurchase(catalog, catalog.Offers[0].OfferIndex, "Станция «Сейв»").Ship!;
        ShipMarketSaveState state = source.CaptureSave();
        Assert.Equal(sourceWallet.BalanceCredits, state.Credits, 6);

        var targetWallet = new LocalShipyardWallet(1234.0);
        ShipMarketLedger restored = ShipyardSaveBridge.Restore(state, targetWallet);

        Assert.Equal(1234.0, restored.Credits, 6);
        Assert.Equal(targetWallet.BalanceCredits, restored.Credits, 6);
        Assert.Equal(1, restored.Garage.Count);
        Assert.Equal(ship.ShipId, restored.Garage.SelectedShipId);
        Assert.Equal(ship.Name, restored.Garage.Ships[0].Name);
        Assert.Equal(ship.PurchasePriceCredits, restored.Garage.Ships[0].PurchasePriceCredits, 6);
    }

    [Fact]
    public void Restore_FallsBackToEmptyGarage_OnMissingOrBrokenState()
    {
        var wallet = new LocalShipyardWallet(777.0);

        ShipMarketLedger empty = ShipyardSaveBridge.Restore(null, wallet);
        Assert.Equal(0, empty.Garage.Count);
        Assert.Equal(777.0, empty.Credits, 6);

        var broken = new ShipMarketSaveState { SchemaVersion = 99 };
        ShipMarketLedger fallback = ShipyardSaveBridge.Restore(broken, wallet);
        Assert.Equal(0, fallback.Garage.Count);
        Assert.Equal(777.0, fallback.Credits, 6);

        Assert.Throws<ArgumentNullException>(() => ShipyardSaveBridge.Restore(null, null!));
        Assert.Throws<ArgumentNullException>(() => ShipyardSaveBridge.RestoreLegacy(null, null!));
    }

    [Fact]
    public void RestoreLegacy_ImportsGarageButKeepsGameWallet()
    {
        ShipMarketCatalog catalog = Catalog();
        var legacyLedger = new ShipMarketLedger(credits: 26000.0);
        PurchasedShip ship = legacyLedger.TryPurchase(catalog, catalog.Offers[0].OfferIndex, "Старый файл").Ship!;
        string json = legacyLedger.ToJson();

        var wallet = new LocalShipyardWallet(4321.0);
        ShipMarketLedger restored = ShipyardSaveBridge.RestoreLegacy(json, wallet);

        Assert.Equal(4321.0, restored.Credits, 6);
        Assert.Equal(1, restored.Garage.Count);
        Assert.Equal(ship.ShipId, restored.Garage.SelectedShipId);

        Assert.False(ShipMarketLedger.TryReadJson("{not json", wallet, out _));
        ShipMarketLedger corrupt = ShipyardSaveBridge.RestoreLegacy("{not json", wallet);
        Assert.Equal(0, corrupt.Garage.Count);
        Assert.Equal(4321.0, corrupt.Credits, 6);
    }

    /// <summary>Кошелёк с ненулевым балансом, который отказывает в списании (имитация блокировки).</summary>
    private sealed class RefusingWallet : IShipyardWallet
    {
        public RefusingWallet(double balance) => BalanceCredits = balance;

        public double BalanceCredits { get; private set; }

        public bool TrySpend(double amountCredits) => false;

        public void Receive(double amountCredits)
        {
            if (double.IsFinite(amountCredits) && amountCredits > 0.0)
            {
                BalanceCredits += amountCredits;
            }
        }
    }
}
