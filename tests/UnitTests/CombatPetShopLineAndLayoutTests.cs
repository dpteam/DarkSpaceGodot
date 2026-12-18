using System;
using System.Collections.Generic;
using DarkSpace.Core.Pets;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Регрессии витрины и коллекции питомцев: раскладка панели питомника (чипы не перекрываются),
/// «вид уже есть» с учётом линии эволюции и сохранение призыва при покупке второго питомца.
/// </summary>
public sealed class CombatPetShopLineAndLayoutTests
{
    [Fact]
    public void NurseryLayout_ChipsDoNotOverlap_AndStayInsideCard()
    {
        PetLayoutRect card = PetNurseryLayout.Card;
        PetLayoutRect activate = PetNurseryLayout.ActivateChip;
        PetLayoutRect summon = PetNurseryLayout.SummonChip;
        Assert.True(card.Width > 0.0f && card.Height > 0.0f);
        Assert.True(activate.IsInside(card));
        Assert.True(summon.IsInside(card));

        // Ряд «активный/призвать» стоит ниже блока потребностей, чипы в ряду не перекрываются.
        Assert.True(activate.Y >= PetNurseryLayout.NeedsBlockBottom);
        Assert.True(summon.Y >= PetNurseryLayout.NeedsBlockBottom);
        Assert.False(activate.Intersects(summon));

        for (int i = 0; i < PetNurseryLayout.ActionChipCount; i++)
        {
            PetLayoutRect action = PetNurseryLayout.ActionChip(i);
            Assert.True(action.IsInside(card), $"Чип команды {i} выходит за карточку.");
            Assert.True(action.Y >= PetNurseryLayout.NeedsBlockBottom);

            // Главный регресс: «призвать/убрать» не должен лежать поверх ряда команд
            // (иначе клик по «следовать/ждать/защита/возврат» уходил в призыв).
            Assert.False(action.Intersects(summon), $"Чип команды {i} перекрыт чипом «призвать/убрать».");
            Assert.False(action.Intersects(activate), $"Чип команды {i} перекрыт чипом «активный».");

            for (int j = i + 1; j < PetNurseryLayout.ActionChipCount; j++)
            {
                Assert.False(action.Intersects(PetNurseryLayout.ActionChip(j)), $"Чипы команд {i} и {j} перекрываются.");
            }
        }

        Assert.Throws<ArgumentOutOfRangeException>(() => PetNurseryLayout.ActionChip(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => PetNurseryLayout.ActionChip(PetNurseryLayout.ActionChipCount));
    }

    [Fact]
    public void PetShop_AfterEvolution_StillOwnsBaseSpecies()
    {
        var collection = new PetCollectionState();
        Assert.Equal(PetAcquireOutcome.Acquired, collection.Acquire(new PetAcquisitionOffer(PetCatalog.DuckyDinoId, "Кряк", 4242UL)));
        collection.AddExperience(4242UL, PetProgression.MaxExperience);
        Assert.Equal(PetEvolutionOutcome.Evolved, collection.TryEvolve(4242UL));
        Assert.Equal(PetCatalog.DuckyRexId, collection.Pets[0].DefinitionKey);

        // Линия эволюции — один вид: базовую форму покупать повторно нельзя.
        Assert.True(PetShop.OwnsSpecies(collection, PetCatalog.DuckyDinoId));
        Assert.True(PetShop.OwnsSpecies(collection, PetCatalog.DuckyRexId));
        Assert.True(PetShop.IsSameSpeciesLine(PetCatalog.DuckyDinoId, PetCatalog.DuckyRexId));
        Assert.False(PetShop.IsSameSpeciesLine(PetCatalog.DuckyDinoId, PetCatalog.DecoyCatId));

        PetDefinition dino = PetCatalog.Get(PetCatalog.DuckyDinoId);
        IReadOnlyList<PetShopOffer> offers = new[]
        {
            new PetShopOffer(0, dino.Key, dino.Title, "Кряк", dino.Rarity, dino.Archetype, 120, 777UL, "прилавок"),
        };
        var wallet = new LocalPetCreditsWallet(5000.0);
        PetShopPurchaseResult result = PetShop.TryPurchase(offers, 0, collection, wallet);
        Assert.Equal(PetShopPurchaseOutcome.AlreadyOwned, result.Outcome);
        Assert.Equal(5000.0, wallet.BalanceCredits, 9);
        Assert.Single(collection.Pets);

        PetShopModel model = PetShopModel.For(0x51504F5448554C4UL, "station:test", 5000.0, collection);
        Assert.NotNull(model.DenialReason(offers[0]));
    }

    [Fact]
    public void Acquire_SecondPetIntoKennel_KeepsActiveAndSummon()
    {
        var collection = new PetCollectionState();
        Assert.Equal(PetAcquireOutcome.Acquired, collection.Acquire(new PetAcquisitionOffer(PetCatalog.DuckyDinoId, "Кряк", 1UL)));
        Assert.True(collection.TrySetSummoned(true));
        Assert.Equal(1UL, collection.ActiveInstanceSeed);

        // Покупка второго питомца в питомник не должна снимать призыв активного питомца.
        Assert.Equal(PetAcquireOutcome.Acquired, collection.Acquire(new PetAcquisitionOffer(PetCatalog.DecoyCatId, "Тень", 2UL)));
        Assert.Equal(1UL, collection.ActiveInstanceSeed);
        Assert.True(collection.IsSummoned);
        Assert.Equal(1, collection.KennelCount);

        // Первый питомец в пустой коллекции не призывается автоматически.
        var fresh = new PetCollectionState();
        fresh.Acquire(new PetAcquisitionOffer(PetCatalog.DuckyDinoId, "Кряк", 3UL));
        Assert.False(fresh.IsSummoned);
        Assert.Equal(3UL, fresh.ActiveInstanceSeed);
    }
}