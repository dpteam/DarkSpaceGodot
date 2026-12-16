using System;
using DarkSpace.Core.Data.Save;
using DarkSpace.Core.ShipMarket;
using DarkSpace.Core.Shipyard;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Unit-тесты сохранения гаража верфи в <see cref="SaveGame.Shipyard"/>: round-trip, старые
/// сохранения без блока, несовместимая схема, новая игра и legacy-импорт.
/// </summary>
public sealed class ShipyardSaveTests
{
    private static readonly ulong WorldSeed = 0x4F4459414C555441UL;

    private static ShipMarketCatalog Catalog()
        => ShipMarketGenerator.Generate(ShipMarketKey.Create(WorldSeed, 3, 77UL, 0));

    [Fact]
    public void SaveGame_Shipyard_RoundTripsGarageAndActiveShip()
    {
        ShipMarketCatalog catalog = Catalog();
        var ledger = new ShipMarketLedger(credits: 500000.0);
        PurchasedShip bought = ledger.TryPurchase(catalog, catalog.Offers[0].OfferIndex, "Станция «Сейв»").Ship!;
        PurchasedShip custom = ledger.TryCommission(ShipMarketBuildHelper.CreateScratchBuild(), "Станция «Сейв»").Ship!;
        Assert.True(ledger.TrySelect(custom.ShipId).Accepted);
        ShipBuild damaged = custom.ToBuild();
        Assert.True(ShipyardSystem.SetCondition(damaged, 55.0).Accepted);
        Assert.True(ledger.TryUpdateBuild(custom.ShipId, damaged).Accepted);

        SaveGame save = SaveGame.CreateNew("Пилот", WorldSeed);
        save.Player.Credits = 4242.0;
        save.Shipyard = ledger.CaptureSave();

        string json = SaveSerializer.ToJson(save);
        Assert.Contains("\"Shipyard\"", json, StringComparison.Ordinal);
        SaveGame? restored = SaveSerializer.FromJson(json);

        Assert.NotNull(restored);
        ShipMarketSaveState state = restored!.Shipyard!;
        Assert.NotNull(state);
        Assert.Equal(ShipMarketSaveState.CurrentSchemaVersion, state.SchemaVersion);
        Assert.Equal(2, state.Ships!.Count);
        Assert.Equal(custom.ShipId, state.SelectedShipId);

        // Кредиты игры — в Player.Credits; блок гаража хранит только снимок кошелька.
        Assert.Equal(4242.0, restored.Player.Credits, 6);
        Assert.Equal(ledger.Credits, state.Credits, 6);

        var wallet = new LocalShipyardWallet(4242.0);
        ShipMarketLedger reloaded = ShipyardSaveBridge.Restore(state, wallet);
        Assert.Equal(2, reloaded.Garage.Count);
        Assert.Equal(custom.ShipId, reloaded.Garage.SelectedShipId);
        Assert.Equal(bought.Name, reloaded.Garage.Ships[0].Name);
        Assert.Equal(ShipyardSystem.ToJson(bought.ToBuild()), ShipyardSystem.ToJson(reloaded.Garage.Ships[0].ToBuild()));
        Assert.Equal(custom.ShipId, reloaded.Garage.Ships[1].ShipId);
        Assert.Equal(4242.0, reloaded.Credits, 6);
    }

    [Fact]
    public void SaveGame_WithoutShipyard_ReadsAsNullAndRestoresEmptyGarage()
    {
        SaveGame save = SaveGame.CreateNew("Старый Пилот", 0xABCD);
        string json = SaveSerializer.ToJson(save);
        Assert.DoesNotContain("\"Shipyard\"", json, StringComparison.Ordinal);

        SaveGame? restored = SaveSerializer.FromJson(json);
        Assert.NotNull(restored);
        Assert.Null(restored!.Shipyard);

        var wallet = new LocalShipyardWallet(900.0);
        ShipMarketLedger ledger = ShipyardSaveBridge.Restore(restored.Shipyard, wallet);
        Assert.Equal(0, ledger.Garage.Count);
        Assert.Equal(900.0, ledger.Credits, 6);
    }

    [Fact]
    public void NewGame_HasNoGarage()
    {
        SaveGame save = SaveGame.CreateNew("Новая игра", 1UL);
        Assert.Null(save.Shipyard);
        Assert.Equal(0, new ShipMarketLedger(new LocalShipyardWallet(WorldSimulationCredits)).Garage.Count);
    }

    [Fact]
    public void Migrate_DropsIncompatibleShipyardBlock_ButKeepsCompatible()
    {
        var compatible = new SaveGame
        {
            Version = SaveGame.CurrentVersion,
            Shipyard = new ShipMarketSaveState { SchemaVersion = ShipMarketSaveState.CurrentSchemaVersion },
        };
        Assert.NotNull(SaveMigrations.Migrate(compatible).Shipyard);

        var incompatible = new SaveGame
        {
            Version = SaveGame.CurrentVersion,
            Shipyard = new ShipMarketSaveState { SchemaVersion = 999 },
        };
        Assert.Null(SaveMigrations.Migrate(incompatible).Shipyard);
    }

    [Fact]
    public void ShipyardBlock_DoesNotInterfereWithOtherSaveFields()
    {
        ShipMarketCatalog catalog = Catalog();
        var ledger = new ShipMarketLedger(credits: 100000.0);
        ledger.TryPurchase(catalog, catalog.Offers[0].OfferIndex);
        SaveGame save = SaveGame.CreateNew("Пилот", 7UL);
        save.Wanted = "{\"level\":2}";
        save.Player.Credits = 123.0;
        save.Shipyard = ledger.CaptureSave();

        SaveGame migrated = SaveMigrations.Migrate(save);
        SaveGame? restored = SaveSerializer.FromJson(SaveSerializer.ToJson(migrated));
        Assert.NotNull(restored);
        Assert.Equal("{\"level\":2}", restored!.Wanted);
        Assert.Equal(123.0, restored.Player.Credits, 6);
        Assert.NotNull(restored.Shipyard);
        Assert.Single(restored.Shipyard!.Ships!);
    }

    // Кредиты новой игры не важны тесту: проверяется пустой гараж, а не баланс.
    private const double WorldSimulationCredits = 1000.0;
}
