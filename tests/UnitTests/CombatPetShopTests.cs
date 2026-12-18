using System;
using System.Collections.Generic;
using System.Linq;
using DarkSpace.Core.Pets;
using Xunit;

namespace DarkSpace.Tests.Unit;

public sealed class CombatPetShopTests
{
    private const ulong WorldSeed = 0x51504F5448554C4UL;

    [Fact]
    public void Offers_AreDeterministic_ForSameStationAndSeed()
    {
        IReadOnlyList<PetShopOffer> first = PetShop.BuildOffers(WorldSeed, "station:anchor", 3UL);
        IReadOnlyList<PetShopOffer> second = PetShop.BuildOffers(WorldSeed, "station:anchor", 3UL);
        Assert.Equal(first, second);

        PetShopModel modelA = PetShopModel.For(WorldSeed, "station:anchor", 500.0, collection: null, 3UL);
        PetShopModel modelB = PetShopModel.For(WorldSeed, "station:anchor", 500.0, collection: null, 3UL);
        Assert.Equal(modelA.Offers, modelB.Offers);
        Assert.Equal(modelA.StationKey, modelB.StationKey);
    }

    [Fact]
    public void Offers_CountTwoOrThree_UniqueBaseSpecies_WithPrices()
    {
        for (ulong worldSeed = 1; worldSeed <= 24; worldSeed++)
        {
            for (ulong refresh = 0; refresh < 4; refresh++)
            {
                IReadOnlyList<PetShopOffer> offers = PetShop.BuildOffers(worldSeed, "station:" + refresh, refresh);
                Assert.InRange(offers.Count, PetShop.MinOffers, PetShop.MaxOffers);

                var keys = new HashSet<string>(StringComparer.Ordinal);
                var seeds = new HashSet<ulong>();
                for (int i = 0; i < offers.Count; i++)
                {
                    PetShopOffer offer = offers[i];
                    Assert.Equal(i, offer.Index);
                    Assert.True(keys.Add(offer.DefinitionKey), "виды на витрине должны быть уникальны");
                    Assert.True(seeds.Add(offer.InstanceSeed), "сиды экземпляров должны быть уникальны");
                    Assert.NotEqual(0UL, offer.InstanceSeed);
                    Assert.True(offer.PriceCredits > 0);

                    PetDefinition definition = PetCatalog.Get(offer.DefinitionKey);
                    Assert.False(definition.IsEvolutionForm);
                    Assert.Equal(definition.Rarity, offer.Rarity);
                    Assert.Equal(definition.Title, offer.Title);
                    Assert.Contains(offer.PetName, PetCatalog.PetNames);
                    Assert.Contains(offer.PetName, offer.FlavorText, StringComparison.Ordinal);
                }

                // Стартовое предложение — обычный вид: у нового игрока всегда есть доступная покупка.
                Assert.Equal(PetRarity.Common, offers[0].Rarity);
            }
        }
    }

    [Fact]
    public void Offers_ChangeByStationAndRefreshSeed()
    {
        var signatures = new HashSet<string>(StringComparer.Ordinal);
        for (int station = 0; station < 12; station++)
        {
            IReadOnlyList<PetShopOffer> offers = PetShop.BuildOffers(WorldSeed, "station-" + station);
            signatures.Add(Signature(offers));
        }

        Assert.True(signatures.Count > 1, "разные станции должны давать разные витрины");

        IReadOnlyList<PetShopOffer> baseline = PetShop.BuildOffers(WorldSeed, "station:anchor");
        IReadOnlyList<PetShopOffer> refreshed = PetShop.BuildOffers(WorldSeed, "station:anchor", 7UL);
        Assert.NotEqual(Signature(baseline), Signature(refreshed));

        // Пустой/слишком длинный ключ станции нормализуется и не ломает генерацию.
        Assert.Equal("unknown", PetAcquisitionGenerator.NormalizeLocation(string.Empty));
        IReadOnlyList<PetShopOffer> unknown = PetShop.BuildOffers(WorldSeed, null);
        Assert.InRange(unknown.Count, PetShop.MinOffers, PetShop.MaxOffers);
        Assert.Equal(unknown, PetShop.BuildOffers(WorldSeed, "   "));
    }

    [Fact]
    public void Price_DependsOnSpeciesAndRarity_NotOnStation()
    {
        IReadOnlyList<PetShopOffer> first = PetShop.BuildOffers(WorldSeed, "station:one");
        foreach (PetShopOffer offer in first)
        {
            PetDefinition definition = PetCatalog.Get(offer.DefinitionKey);
            int expected = PetShop.PriceFor(definition);
            Assert.Equal(expected, offer.PriceCredits);
            int basePrice = PetAcquisitionGenerator.BasePriceCredits(definition.Rarity);
            int minPrice = ((basePrice * PetShop.MinSpeciesPermille) + 500) / 1000;
            int maxPrice = ((basePrice * (PetShop.MinSpeciesPermille + PetShop.SpeciesPermilleSpan)) + 500) / 1000;
            Assert.InRange(expected, minPrice, maxPrice);

            // Цена вида одинакова на всех станциях и всегда выводится из редкости.
            Assert.Equal(expected, PetShop.PriceFor(PetCatalog.Get(definition.Key)));
        }

        int common = PetShop.PriceFor(PetCatalog.Get(PetCatalog.DuckyDinoId));
        int uncommon = PetShop.PriceFor(PetCatalog.Get(PetCatalog.DecoyCatId));
        int rare = PetShop.PriceFor(PetCatalog.Get(PetCatalog.CrocoVileId));
        int legendary = PetShop.PriceFor(PetCatalog.Get(PetCatalog.EchoOwlId));
        Assert.True(common < uncommon, $"{common} < {uncommon}");
        Assert.True(uncommon < rare, $"{uncommon} < {rare}");
        Assert.True(rare < legendary, $"{rare} < {legendary}");
        Assert.Throws<ArgumentNullException>(() => PetShop.PriceFor(null!));
    }

    [Fact]
    public void Purchase_AddsToCollection_DeductsCredits_AndPersists()
    {
        IReadOnlyList<PetShopOffer> offers = PetShop.BuildOffers(WorldSeed, "station:anchor");
        PetShopOffer target = offers[0];
        var wallet = new LocalPetCreditsWallet(1000.0);
        var collection = new PetCollectionState();
        Assert.Equal(0, collection.Count);
        Assert.Null(collection.ActivePet);

        PetShopPurchaseResult result = PetShop.TryPurchase(offers, 0, collection, wallet);

        Assert.True(result.Succeeded);
        Assert.Equal(PetShopPurchaseOutcome.Purchased, result.Outcome);
        Assert.Equal(target.PriceCredits, result.PriceCredits);
        Assert.Equal(1000.0 - target.PriceCredits, wallet.BalanceCredits, 9);
        Assert.Equal(wallet.BalanceCredits, result.CreditsAfter, 9);
        Assert.Contains(target.PetName, result.Message, StringComparison.Ordinal);

        Assert.Equal(1, collection.Count);
        Assert.Equal(target.InstanceSeed, collection.ActiveInstanceSeed);
        OwnedPet pet = collection.ActivePet!;
        Assert.Equal(target.DefinitionKey, pet.DefinitionKey);
        Assert.Equal(target.PetName, pet.Name);
        Assert.False(collection.IsSummoned);

        PetCollectionState restored = PetCollectionState.FromJson(collection.ToJson());
        Assert.Equal(1, restored.Count);
        Assert.Equal(target.InstanceSeed, restored.ActiveInstanceSeed);
        Assert.Equal(target.DefinitionKey, restored.Pets[0].DefinitionKey);
        Assert.False(restored.IsSummoned);
    }

    [Fact]
    public void Purchase_DeniesWithoutCredits_WithoutMutation()
    {
        IReadOnlyList<PetShopOffer> offers = PetShop.BuildOffers(WorldSeed, "station:anchor");
        var wallet = new LocalPetCreditsWallet(1.0);
        var collection = new PetCollectionState();

        PetShopPurchaseResult result = PetShop.TryPurchase(offers, 0, collection, wallet);

        Assert.Equal(PetShopPurchaseOutcome.InsufficientCredits, result.Outcome);
        Assert.Contains("Не хватает", result.Message, StringComparison.Ordinal);
        Assert.Equal(0, collection.Count);
        Assert.Equal(1.0, wallet.BalanceCredits, 9);

        var rich = new LocalPetCreditsWallet(5000.0);
        PetShopPurchaseResult unknownLow = PetShop.TryPurchase(offers, -1, collection, rich);
        PetShopPurchaseResult unknownHigh = PetShop.TryPurchase(offers, offers.Count, collection, rich);
        Assert.Equal(PetShopPurchaseOutcome.UnknownOffer, unknownLow.Outcome);
        Assert.Equal(PetShopPurchaseOutcome.UnknownOffer, unknownHigh.Outcome);
        Assert.Equal(5000.0, rich.BalanceCredits, 9);
        Assert.Equal(0, collection.Count);

        Assert.Throws<ArgumentNullException>(() => PetShop.TryPurchase(null!, 0, collection, rich));
        Assert.Throws<ArgumentNullException>(() => PetShop.TryPurchase(offers, 0, null!, rich));
        Assert.Throws<ArgumentNullException>(() => PetShop.TryPurchase(offers, 0, collection, null!));
    }

    [Fact]
    public void Purchase_DeniesRosterFull_AndDuplicateSpecies()
    {
        IReadOnlyList<PetShopOffer> offers = PetShop.BuildOffers(WorldSeed, "station:anchor");
        var wallet = new LocalPetCreditsWallet(5000.0);
        var collection = new PetCollectionState();

        Assert.True(PetShop.TryPurchase(offers, 0, collection, wallet).Succeeded);
        Assert.Equal(PetShopPurchaseOutcome.AlreadyOwned, PetShop.TryPurchase(offers, 0, collection, wallet).Outcome);
        Assert.Equal(1, collection.Count);
        Assert.True(PetShop.OwnsSpecies(collection, offers[0].DefinitionKey));

        // Добираем коллекцию до предела видами, которых нет на витрине.
        var offersKeys = new HashSet<string>(offers.Select(offer => offer.DefinitionKey), StringComparer.Ordinal);
        ulong seed = 1000UL;
        foreach (PetDefinition definition in PetCatalog.BaseDefinitions)
        {
            if (collection.IsFull || offersKeys.Contains(definition.Key))
            {
                continue;
            }

            Assert.Equal(
                PetAcquireOutcome.Acquired,
                collection.Acquire(new PetAcquisitionOffer(definition.Key, definition.Title, seed++)));
        }

        Assert.True(collection.IsFull);
        PetShopOffer affordable = offers.First(offer => !PetShop.OwnsSpecies(collection, offer.DefinitionKey));
        PetShopPurchaseResult full = PetShop.TryPurchase(offers, affordable.Index, collection, wallet);
        Assert.Equal(PetShopPurchaseOutcome.RosterFull, full.Outcome);
        Assert.Equal(0, full.PriceCredits);
        Assert.Equal(PetCollectionState.MaxRosterCount, collection.Count);
    }

    [Fact]
    public void Purchase_SecondPet_GoesToKennel_AndKeepsActive()
    {
        IReadOnlyList<PetShopOffer> offers = PetShop.BuildOffers(WorldSeed, "station:anchor");
        var wallet = new LocalPetCreditsWallet(3000.0);
        var collection = new PetCollectionState();

        PetShopPurchaseResult first = PetShop.TryPurchase(offers, 0, collection, wallet);
        PetShopPurchaseResult second = PetShop.TryPurchase(offers, 1, collection, wallet);

        Assert.True(first.Succeeded);
        Assert.True(second.Succeeded);
        Assert.Equal(2, collection.Count);
        Assert.Equal(offers[0].InstanceSeed, collection.ActiveInstanceSeed);
        Assert.Equal(1, collection.ActiveCount);
        Assert.Equal(1, collection.KennelCount);
        Assert.Equal(3000.0 - offers[0].PriceCredits - offers[1].PriceCredits, wallet.BalanceCredits, 9);

        // Повторная покупка того же вида не создаёт дубликат ни в коллекции, ни в JSON.
        Assert.Equal(PetShopPurchaseOutcome.AlreadyOwned, PetShop.TryPurchase(offers, 1, collection, wallet).Outcome);
        Assert.Equal(2, collection.Count);
        string json = collection.ToJson();
        Assert.Equal(1, CountOccurrences(json, offers[1].DefinitionKey));
        Assert.Equal(2, PetCollectionState.FromJson(json).Count);
    }

    [Fact]
    public void SummonFlag_IsLockedWithoutPet_AndPersistsInSave()
    {
        var empty = new PetCollectionState();
        Assert.False(empty.IsSummoned);
        Assert.False(empty.TrySetSummoned(true));
        Assert.False(empty.IsSummoned);

        var collection = new PetCollectionState();
        collection.Acquire(new PetAcquisitionOffer(PetCatalog.StaticMothId, "Шмель", 77UL));
        Assert.NotNull(collection.CreateActiveState());
        Assert.False(collection.IsSummoned);
        Assert.True(collection.TrySetSummoned(true));
        Assert.True(collection.IsSummoned);
        Assert.False(collection.TrySetSummoned(true));

        string json = collection.ToJson();
        Assert.Contains("\"summoned\": true", json, StringComparison.Ordinal);
        PetCollectionState restored = PetCollectionState.FromJson(json);
        Assert.True(restored.IsSummoned);
        Assert.Equal(json, restored.ToJson());

        Assert.True(restored.TrySetSummoned(false));
        Assert.Contains("\"summoned\": false", restored.ToJson(), StringComparison.Ordinal);

        Assert.True(restored.ClearActive());
        Assert.False(restored.IsSummoned);
        Assert.True(PetCollectionState.TryFromJson("{\"schemaVersion\":1,\"summoned\":true}", out PetCollectionState noPets));
        Assert.False(noPets.IsSummoned);
    }

    [Fact]
    public void ShopModel_ReportsDenialReasons_AndKeepsSelection()
    {
        IReadOnlyList<PetShopOffer> offers = PetShop.BuildOffers(WorldSeed, "station:anchor");
        var collection = new PetCollectionState();
        collection.Acquire(new PetAcquisitionOffer(offers[0].DefinitionKey, "Свой", 4242UL));

        PetShopModel poor = PetShopModel.For(WorldSeed, "station:anchor", 1.0, collection);
        Assert.Equal(offers.Count, poor.Offers.Count);
        Assert.Equal(offers[0].DefinitionKey, poor.Selected!.DefinitionKey);
        Assert.Contains("уже есть", poor.DenialReason(poor.Selected), StringComparison.Ordinal);

        PetShopOffer second = offers[1];
        Assert.Contains("Не хватает", poor.DenialReason(second), StringComparison.Ordinal);
        Assert.True(poor.Select(1));
        Assert.Equal(second.DefinitionKey, poor.Selected!.DefinitionKey);
        Assert.False(poor.Select(offers.Count));
        Assert.True(poor.SelectNext());
        Assert.Equal(2 % offers.Count, poor.SelectedIndex);
        Assert.True(poor.Select(1));

        PetShopModel rich = poor.WithCredits(10_000.0);
        Assert.Equal(1, rich.SelectedIndex);
        Assert.Equal(10_000.0, rich.Credits, 9);
        Assert.Null(rich.DenialReason(second));

        PetShopModel local = PetShopModel.For(WorldSeed, "station:anchor", 5000.0);
        Assert.Null(local.SelectedDenialReason());
        Assert.False(local.IsRosterFull);
        Assert.Equal(0, local.RosterCount);
        Assert.Contains("кр.", PetShopModel.CreditsLabel(500.7), StringComparison.Ordinal);

        // Покупка через модель использует тот же кошелёк и коллекцию.
        var wallet = new LocalPetCreditsWallet(5000.0);
        Assert.True(local.Select(1));
        PetShopPurchaseResult bought = local.Purchase(collection, wallet);
        Assert.True(bought.Succeeded);
        Assert.Equal(2, collection.Count);
        Assert.Equal(1, collection.KennelCount);
        Assert.NotNull(collection.ActivePet);
    }

    private static string Signature(IReadOnlyList<PetShopOffer> offers)
        => string.Join('|', offers.Select(offer => offer.DefinitionKey + ":" + offer.PriceCredits + ":" + offer.InstanceSeed));

    private static int CountOccurrences(string text, string value)
    {
        int count = 0;
        int index = 0;
        while ((index = text.IndexOf(value, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += value.Length;
        }

        return count;
    }
}