using System;
using System.Collections.Generic;
using System.IO;
using DarkSpace.Core.ShipMarket;
using DarkSpace.Core.Shipyard;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Unit-тесты сохранения/восстановления счёта верфи и гаража (JSON и файловый стор).</summary>
public sealed class ShipMarketPersistenceTests
{
    private static readonly ulong WorldSeed = 0x4F4459414C555441UL;

    [Fact]
    public void Json_RoundTrip_PreservesCreditsGarageAndSelection()
    {
        ShipMarketCatalog catalog = ShipMarketGenerator.Generate(ShipMarketKey.Create(WorldSeed, 1, 555UL, 0));
        var ledger = new ShipMarketLedger(credits: 300000.0);
        PurchasedShip first = ledger.TryPurchase(catalog, catalog.Offers[0].OfferIndex, "Станция «А»").Ship!;
        PurchasedShip second = ledger.TryPurchase(catalog, catalog.Offers[1].OfferIndex, "Станция «А»").Ship!;
        Assert.True(ledger.TrySelect(second.ShipId).Accepted);
        ShipBuild custom = ShipMarketBuildHelper.CreateScratchBuild();
        Assert.True(ShipyardSystem.Rename(custom, "Своя сборка").Accepted);
        Assert.True(ShipyardSystem.SetCondition(custom, 63.5).Accepted);
        PurchasedShip third = ledger.TryCommission(custom, "Станция «Б»").Ship!;

        string json = ledger.ToJson();
        ShipMarketLedger restored = ShipMarketLedger.ReadJson(json);

        Assert.Equal(ledger.Credits, restored.Credits, 6);
        Assert.Equal(ledger.Garage.Capacity, restored.Garage.Capacity);
        Assert.Equal(ledger.Garage.Count, restored.Garage.Count);
        Assert.Equal(ledger.Garage.SelectedShipId, restored.Garage.SelectedShipId);
        Assert.Equal(ledger.NextCustomNumber, restored.NextCustomNumber);
        Assert.Equal(json, restored.ToJson());
        for (int i = 0; i < ledger.Garage.Count; i++)
        {
            PurchasedShip a = ledger.Garage.Ships[i];
            PurchasedShip b = restored.Garage.Ships[i];
            Assert.Equal(a.ShipId, b.ShipId);
            Assert.Equal(a.Name, b.Name);
            Assert.Equal(a.Rarity, b.Rarity);
            Assert.Equal(a.PurchasePriceCredits, b.PurchasePriceCredits, 6);
            Assert.Equal(a.StationName, b.StationName);
            Assert.Equal(a.OfferIndex, b.OfferIndex);
            Assert.Equal(a.RefreshIndex, b.RefreshIndex);
            Assert.Equal(a.ConditionPercent, b.ConditionPercent, 6);
            Assert.Equal(ShipyardSystem.ToJson(a.ToBuild()), ShipyardSystem.ToJson(b.ToBuild()));
            Assert.Equal(a.ComputeStats(), b.ComputeStats());
        }

        Assert.Equal(first.ShipId, restored.Garage.Ships[0].ShipId);
        Assert.Equal(third.ShipId, restored.Garage.Ships[2].ShipId);
        Assert.Equal(63.5, restored.Garage.Find(third.ShipId)!.ConditionPercent, 6);
    }

    [Fact]
    public void Json_UsesCamelCaseAndSchemaMetadata()
    {
        var ledger = new ShipMarketLedger(credits: 100.0);
        string json = ledger.ToJson();
        Assert.Contains("\"schemaVersion\":1", json, StringComparison.Ordinal);
        Assert.Contains("\"catalogVersion\":", json, StringComparison.Ordinal);
        Assert.Contains("\"credits\":100", json, StringComparison.Ordinal);
        Assert.Contains("\"garageCapacity\":", json, StringComparison.Ordinal);
        Assert.Contains("\"ships\":[]", json, StringComparison.Ordinal);
        Assert.DoesNotContain("SchemaVersion", json, StringComparison.Ordinal);
    }

    [Fact]
    public void ReadJson_RejectsEmptyCorruptAndUnsupportedData()
    {
        Assert.Throws<ArgumentNullException>(() => ShipMarketLedger.ReadJson(null!));
        Assert.False(ShipMarketLedger.TryReadJson(null, out _));
        Assert.False(ShipMarketLedger.TryReadJson(string.Empty, out _));
        Assert.False(ShipMarketLedger.TryReadJson("   ", out _));
        Assert.False(ShipMarketLedger.TryReadJson("{not json", out _));
        Assert.False(ShipMarketLedger.TryReadJson("null", out _));
        Assert.False(ShipMarketLedger.TryReadJson("{\"schemaVersion\":99,\"credits\":10}", out _));
        Assert.Throws<InvalidDataException>(() => ShipMarketLedger.ReadJson("{\"schemaVersion\":2}"));
        Assert.False(ShipMarketLedger.TryFromSave(null, out _));
        Assert.False(ShipMarketLedger.TryFromSave(new ShipMarketSaveState { SchemaVersion = 0 }, out _));
    }

    [Fact]
    public void FromSave_NormalizesBrokenEntries()
    {
        ShipMarketCatalog catalog = ShipMarketGenerator.Generate(ShipMarketKey.Create(WorldSeed, 2, 77UL, 0));
        PurchasedShip good = new ShipMarketLedger(credits: 500000.0).TryPurchase(catalog, catalog.Offers[0].OfferIndex).Ship!;
        ShipBuild goodBuild = good.ToBuild();
        ShipBuild brokenBuild = good.ToBuild();
        brokenBuild.Name = "  Очень длинное название корабля из гаража верфи  ";

        var state = new ShipMarketSaveState
        {
            SchemaVersion = ShipMarketSaveState.CurrentSchemaVersion,
            Credits = double.NaN,
            GarageCapacity = 500,
            NextCustomNumber = -7,
            SelectedShipId = "missing-ship",
            Ships = new List<ShipMarketShipState>
            {
                null!,
                new() { ShipId = "no-build", Name = "Без сборки", BuildJson = "not-json" },
                new()
                {
                    ShipId = " ",
                    Name = "  ",
                    Rarity = "unknown-rarity",
                    PurchasePriceCredits = -50.0,
                    StationName = "  Станция  ",
                    OfferIndex = -1,
                    RefreshIndex = -1,
                    BuildJson = ShipyardSystem.ToJson(brokenBuild),
                },
                new()
                {
                    ShipId = "dup",
                    Name = "Первый",
                    Rarity = "rare",
                    PurchasePriceCredits = 5000.0,
                    StationName = "А",
                    BuildJson = ShipyardSystem.ToJson(goodBuild),
                },
                new()
                {
                    ShipId = "dup",
                    Name = "Второй",
                    Rarity = "EXOTIC",
                    PurchasePriceCredits = 7000.0,
                    BuildJson = ShipyardSystem.ToJson(goodBuild),
                },
            },
        };

        ShipMarketLedger ledger = ShipMarketLedger.FromSave(state);

        Assert.Equal(0.0, ledger.Credits);
        Assert.Equal(ShipMarketGarage.MaxCapacity, ledger.Garage.Capacity);
        Assert.Equal(1, ledger.NextCustomNumber);
        Assert.Null(ledger.Garage.SelectedShipId);
        Assert.Equal(3, ledger.Garage.Count);
        Assert.False(ledger.Garage.Contains("no-build"));
        PurchasedShip first = ledger.Garage.Ships[0];
        Assert.Equal("restored-3", first.ShipId);
        Assert.Equal(ShipOfferRarity.Common, first.Rarity);
        Assert.Equal(0.0, first.PurchasePriceCredits);
        Assert.Equal("Станция", first.StationName);
        Assert.True(first.Name.Length <= ShipyardRules.MaxNameLength);
        Assert.Equal("Очень длинное название корабля и", first.Name);
        Assert.Equal(ShipOfferRarity.Rare, ledger.Garage.Ships[1].Rarity);
        Assert.Equal("dup", ledger.Garage.Ships[1].ShipId);
        Assert.Equal("dup-5", ledger.Garage.Ships[2].ShipId);
        Assert.Equal(ShipOfferRarity.Exotic, ledger.Garage.Ships[2].Rarity);
        Assert.Equal(goodBuild.HullId, ledger.Garage.Ships[1].Build.HullId);
    }

    [Fact]
    public void FromSave_RestoresSelection_WhenShipExists_AndDropsExtraShips()
    {
        ShipMarketCatalog catalog = ShipMarketGenerator.Generate(ShipMarketKey.Create(WorldSeed, 2, 78UL, 0));
        var original = new ShipMarketLedger(credits: 500000.0, garageCapacity: 3);
        PurchasedShip first = original.TryPurchase(catalog, catalog.Offers[0].OfferIndex).Ship!;
        PurchasedShip second = original.TryPurchase(catalog, catalog.Offers[1].OfferIndex).Ship!;
        Assert.True(original.TrySelect(second.ShipId).Accepted);

        ShipMarketSaveState state = original.CaptureSave();
        state.Ships!.Add(new ShipMarketShipState
        {
            ShipId = "extra",
            Name = "Лишний",
            Rarity = "Common",
            PurchasePriceCredits = 1.0,
            BuildJson = ShipyardSystem.ToJson(first.ToBuild()),
        });
        state.Ships.Add(new ShipMarketShipState
        {
            ShipId = "extra-2",
            Name = "Ещё лишний",
            Rarity = "Common",
            PurchasePriceCredits = 1.0,
            BuildJson = ShipyardSystem.ToJson(first.ToBuild()),
        });

        ShipMarketLedger restored = ShipMarketLedger.FromSave(state);

        Assert.Equal(3, restored.Garage.Count);
        Assert.Equal(second.ShipId, restored.Garage.SelectedShipId);
        Assert.Equal(first.ShipId, restored.Garage.Ships[0].ShipId);
    }

    [Fact]
    public void FileStore_SavesLoadsAndRecoversFromCorruption()
    {
        string directory = Path.Combine(Path.GetTempPath(), "darkspace-shipmarket-" + System.Guid.NewGuid().ToString("N"));
        string path = Path.Combine(directory, "garage.json");
        try
        {
            var store = new ShipMarketLedgerFileStore(path);
            store.Load();
            Assert.True(store.Loaded);
            Assert.Equal(ShipMarketLedger.StartingCredits, store.Current.Credits);
            Assert.Equal(0, store.Current.Garage.Count);

            ShipMarketCatalog catalog = ShipMarketGenerator.Generate(ShipMarketKey.Create(WorldSeed, 0, 9UL, 0));
            ShipOffer offer = catalog.Offers[0];
            var ledger = new ShipMarketLedger(credits: 100000.0);
            Assert.True(ledger.TryPurchase(catalog, offer.OfferIndex).Accepted);
            store.Replace(ledger);
            Assert.True(store.SaveNow());
            Assert.Equal(1, store.SavedCount);
            Assert.True(File.Exists(path));
            Assert.False(File.Exists(path + ".tmp"));

            var reloaded = new ShipMarketLedgerFileStore(path);
            reloaded.Load();
            Assert.Equal(ledger.Credits, reloaded.Current.Credits, 6);
            Assert.Equal(1, reloaded.Current.Garage.Count);
            Assert.Equal(offer.ShipId, reloaded.Current.Garage.SelectedShipId);
            Assert.Equal(offer.Stats, reloaded.Current.Garage.Selected!.ComputeStats());

            File.WriteAllText(path, "{broken");
            var corrupted = new ShipMarketLedgerFileStore(path);
            corrupted.Load();
            Assert.Equal(ShipMarketLedger.StartingCredits, corrupted.Current.Credits);
            Assert.Equal(0, corrupted.Current.Garage.Count);

            corrupted.Replace(new ShipMarketLedger(credits: 42.0));
            Assert.True(corrupted.SaveNow());
            Assert.True(ShipMarketLedger.TryReadJson(File.ReadAllText(path), out ShipMarketLedger? parsed));
            Assert.Equal(42.0, parsed!.Credits, 6);
        }
        finally
        {
            try
            {
                if (Directory.Exists(directory))
                {
                    Directory.Delete(directory, recursive: true);
                }
            }
            catch (IOException)
            {
                // Временный каталог мог остаться занятым — тест не должен падать из-за очистки.
            }
        }
    }

    [Fact]
    public void FileStore_InvalidPathArguments_Throw()
    {
        Assert.Throws<ArgumentException>(() => new ShipMarketLedgerFileStore("  "));
        Assert.Throws<ArgumentException>(() => new ShipMarketLedgerFileStore(string.Empty));
    }
}
