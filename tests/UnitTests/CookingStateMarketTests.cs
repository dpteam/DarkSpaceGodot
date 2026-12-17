using System;
using System.Collections.Generic;
using System.IO;
using DarkSpace.Core.Cooking;
using Xunit;

namespace DarkSpace.Tests.Unit;

public sealed class CookingStateMarketTests
{
    [Fact]
    public void State_LearnsRecipesAndExperiments()
    {
        CookingState state = CookingState.CreateEmpty();
        Assert.True(state.LearnRecipe("recipe-field-stew"));
        Assert.False(state.LearnRecipe("recipe-field-stew"));
        Assert.False(state.LearnRecipe("recipe-nope"));
        Assert.True(state.KnowsRecipe("recipe-field-stew"));

        Assert.True(state.DiscoverExperiment("experiment-blind-pot"));
        Assert.False(state.DiscoverExperiment("experiment-blind-pot"));
        Assert.False(state.DiscoverExperiment("experiment-nope"));
        Assert.True(state.KnowsExperiment("experiment-blind-pot"));
    }

    [Fact]
    public void State_RecordResultUpdatesStatsAndAchievements()
    {
        CookingState state = CookingState.CreateEmpty();
        for (int i = 0; i < 10; i++)
        {
            state.RecordResult(
                MakeResult(CookingQuality.Masterpiece, quantity: 1, poisoned: false),
                "recipe-field-stew");
        }

        state.RecordResult(
            MakeResult(CookingQuality.Disaster, quantity: 1, poisoned: true),
            "recipe-field-stew");

        Assert.Equal(10, state.Stats.Masterpieces);
        Assert.Equal(1, state.Stats.Disasters);
        Assert.Equal(1, state.Stats.Poisonings);
        Assert.Equal(11, state.Stats.CookedMeals);
        Assert.Contains("ach-first-meal", state.Achievements);
        Assert.Contains("ach-ten-meals", state.Achievements);
        Assert.Contains("ach-first-masterpiece", state.Achievements);
        Assert.Contains("ach-three-masterpieces", state.Achievements);
        Assert.Contains("ach-first-disaster", state.Achievements);
        Assert.Contains("ach-first-poison", state.Achievements);
    }

    [Fact]
    public void State_StoreAdvanceAndPrune()
    {
        CookingState state = CookingState.CreateEmpty();
        CookingResult result = MakeResult(CookingQuality.Normal, quantity: 2, poisoned: false);
        Assert.True(state.Store(result, "recipe-field-stew", StorageKind.Pantry, 0));
        Assert.Single(state.Goods);
        Assert.Equal(2, state.Goods[0].Quantity);

        state.AdvanceTime(30.0);
        Assert.True(state.Goods[0].IsSpoiled);
        Assert.Equal(1, state.PruneSpoiled());
        Assert.Empty(state.Goods);

        Assert.True(state.Store(result, "recipe-field-stew", StorageKind.Freezer, 0));
        state.AdvanceTime(30.0);
        Assert.False(state.Goods[0].IsSpoiled);
        Assert.True(state.Goods[0].Freshness01 > 0.8);
    }

    [Fact]
    public void State_SalesAndContractsUnlockAchievements()
    {
        CookingState state = CookingState.CreateEmpty();
        state.RecordSale(10);
        state.RecordContract();
        Assert.Equal(10, state.Stats.MealsSold);
        Assert.Equal(1, state.Stats.ContractsCompleted);
        Assert.Contains("ach-seller", state.Achievements);
        Assert.Contains("ach-contractor", state.Achievements);
    }

    [Fact]
    public void CookingJson_RoundTripsAndIsDeterministic()
    {
        CookingState state = CookingState.CreateEmpty();
        state.LearnRecipe("recipe-field-stew");
        state.DiscoverExperiment("experiment-blind-pot");
        state.RecordResult(MakeResult(CookingQuality.Masterpiece, 2, false), "recipe-field-stew");
        state.Store(MakeResult(CookingQuality.Normal, 3, false), "recipe-field-stew", StorageKind.Fridge, 7);
        state.RecordSale(4);

        string first = CookingJson.StateToJson(state);
        string second = CookingJson.StateToJson(state);
        Assert.Equal(first, second);

        CookingState restored = CookingJson.StateFromJson(first);
        Assert.True(restored.KnowsRecipe("recipe-field-stew"));
        Assert.True(restored.KnowsExperiment("experiment-blind-pot"));
        Assert.Equal(state.Stats.CookedMeals, restored.Stats.CookedMeals);
        Assert.Equal(state.Stats.Masterpieces, restored.Stats.Masterpieces);
        Assert.Equal(state.Goods.Count, restored.Goods.Count);
        Assert.Contains("ach-first-meal", restored.Achievements);
    }

    [Fact]
    public void CookingJson_RejectsBrokenAndDuplicateData()
    {
        Assert.Throws<InvalidDataException>(() => CookingJson.StateFromJson("{"));
        Assert.Throws<InvalidDataException>(() => CookingJson.StateFromJson("{\"schemaVersion\":2}"));
        Assert.Throws<InvalidDataException>(() => CookingJson.StateFromJson(
            "{\"schemaVersion\":1,\"knownRecipes\":[\"recipe-nope\"]}"));
        Assert.Throws<InvalidDataException>(() => CookingJson.StateFromJson(
            "{\"schemaVersion\":1,\"achievements\":[\"ach-first-meal\",\"ach-first-meal\"]}"));
        Assert.Throws<InvalidDataException>(() => CookingJson.StateFromJson(
            "{\"schemaVersion\":1,\"goods\":[{\"recipeId\":\"recipe-field-stew\",\"quality\":\"legendary\"}]}"));
        Assert.False(CookingJson.TryStateFromJson("{", out _));
        Assert.False(CookingJson.TryStateFromJson(null, out CookingState? state));
        Assert.Null(state);
    }

    [Fact]
    public void CookingJson_ClampsCountersAndGoods()
    {
        CookingState state = CookingJson.StateFromJson(
            "{\"schemaVersion\":1,\"stats\":{\"cookedMeals\":-5,\"masterpieces\":2000000000},"
            + "\"goods\":[{\"recipeId\":\"recipe-field-stew\",\"quality\":\"normal\",\"quantity\":-5,"
            + "\"freshness01\":5,\"storage\":\"pantry\",\"createdAtHour\":-2,\"shelfLifeHours\":-1}]}");

        Assert.Equal(0, state.Stats.CookedMeals);
        Assert.Equal(CookingStats.MaxCounter, state.Stats.Masterpieces);
        Assert.Equal(1, state.Goods[0].Quantity);
        Assert.Equal(1.0, state.Goods[0].Freshness01);
        Assert.Equal(0, state.Goods[0].CreatedAtHour);
        Assert.Equal(24.0, state.Goods[0].ShelfLifeHours);
    }

    [Fact]
    public void Preservation_CreateAndAdvance()
    {
        CookingResult result = MakeResult(CookingQuality.Normal, 2, false);
        CookingPreservedGood pantry = CookingPreservation.Create(result, "recipe-field-stew", StorageKind.Pantry, 3);
        CookingPreservedGood freezer = CookingPreservation.Create(result, "recipe-field-stew", StorageKind.Freezer, 3);
        Assert.Equal(2, pantry.Quantity);
        Assert.Equal(1.0, pantry.Freshness01);
        Assert.True(freezer.AdvanceHours(24.0).Freshness01 > pantry.AdvanceHours(24.0).Freshness01);

        Assert.Throws<ArgumentNullException>(() => CookingPreservation.Create(null!, "x", StorageKind.Pantry, 0));
        Assert.Throws<ArgumentException>(() => CookingPreservation.Create(
            CookingResult.Failed(CookingFailureCode.MissingIngredients),
            "recipe-field-stew",
            StorageKind.Pantry,
            0));
        Assert.Empty(CookingPreservation.Advance(null, 5.0));
    }

    [Fact]
    public void Market_QuoteUsesQualityFreshnessAndTrade()
    {
        CookingRecipe stew = CookingRecipeCatalog.Find("recipe-field-stew")!;
        CookingSaleQuote normal = CookingMarket.Quote(stew, CookingQuality.Normal, 1.0, 0);
        Assert.Equal(18.0, normal.UnitPrice, 2);
        Assert.Equal(36.0, normal.TotalPrice, 2);

        CookingSaleQuote masterpiece = CookingMarket.Quote(stew, CookingQuality.Masterpiece, 1.0, 0);
        Assert.Equal(45.0, masterpiece.UnitPrice, 2);

        CookingSaleQuote disaster = CookingMarket.Quote(stew, CookingQuality.Disaster, 1.0, 0);
        Assert.Equal(4.5, disaster.UnitPrice, 2);

        CookingSaleQuote stale = CookingMarket.Quote(stew, CookingQuality.Normal, 0.0, 0);
        Assert.Equal(9.0, stale.UnitPrice, 2);

        CookingSaleQuote trader = CookingMarket.Quote(stew, CookingQuality.Normal, 1.0, 10);
        Assert.Equal(23.4, trader.UnitPrice, 2);
        Assert.Throws<ArgumentNullException>(() => CookingMarket.Quote(null!, CookingQuality.Normal, 1.0, 0));
    }

    [Fact]
    public void Market_ContractStatuses()
    {
        var contract = new CookingContract(
            "contract-1",
            "recipe-field-stew",
            CookingQuality.Normal,
            2,
            100.0,
            10,
            25.0);

        CookingContractEvaluation delivered = CookingMarket.Evaluate(
            contract, "recipe-field-stew", CookingQuality.Normal, 2, 10);
        Assert.Equal(CookingContractStatus.Delivered, delivered.Status);
        Assert.Equal(100.0, delivered.RewardCredits);
        Assert.Equal(0.0, delivered.PenaltyCredits);

        CookingContractEvaluation expired = CookingMarket.Evaluate(
            contract, "recipe-field-stew", CookingQuality.Masterpiece, 5, 11);
        Assert.Equal(CookingContractStatus.Expired, expired.Status);
        Assert.Equal(25.0, expired.PenaltyCredits);

        CookingContractEvaluation wrongRecipe = CookingMarket.Evaluate(
            contract, "recipe-fish-stew", CookingQuality.Masterpiece, 5, 5);
        Assert.Equal(CookingContractStatus.Failed, wrongRecipe.Status);

        CookingContractEvaluation lowQuality = CookingMarket.Evaluate(
            contract, "recipe-field-stew", CookingQuality.Disaster, 5, 5);
        Assert.Equal(CookingContractStatus.Failed, lowQuality.Status);
        Assert.Throws<ArgumentNullException>(() => CookingMarket.Evaluate(
            null!, "recipe-field-stew", CookingQuality.Normal, 2, 0));
    }

    [Fact]
    public void Market_ContestIsDeterministic()
    {
        CookingContestEntry[] entries =
        [
            new("p1", "recipe-field-stew", CookingQuality.Masterpiece, 0.8),
            new("p2", "recipe-fish-stew", CookingQuality.Disaster, 1.0),
            new("p3", "recipe-sweet-bun", CookingQuality.Normal, 0.5),
        ];

        CookingContestResult first = CookingMarket.Judge(entries, 4242UL);
        CookingContestResult second = CookingMarket.Judge(entries, 4242UL);
        Assert.Equal("p1", first.WinnerParticipantId);
        Assert.Equal(first.WinnerParticipantId, second.WinnerParticipantId);
        Assert.Equal(first.Scores.Count, second.Scores.Count);
        for (int i = 0; i < first.Scores.Count; i++)
        {
            Assert.Equal(first.Scores[i].Score01, second.Scores[i].Score01, 4);
        }

        CookingContestResult empty = CookingMarket.Judge(null, 1UL);
        Assert.Equal(string.Empty, empty.WinnerParticipantId);
        Assert.Empty(empty.Scores);
    }

    private static CookingResult MakeResult(CookingQuality quality, int quantity, bool poisoned)
    {
        return new CookingResult(
            true,
            CookingFailureCode.None,
            quality,
            0.75,
            "Тестовое блюдо",
            "Просто тест. Вкус не гарантирован.",
            quantity,
            36,
            [new CookingEffect(CookingEffectKind.Heal, 10.0, 0.0, "Здоровье +10.")],
            poisoned,
            [new CookingIngredient("ingredient-root", 2, 1.0, 0.8)],
            0,
            1.0,
            600.0,
            24.0,
            "Готово.");
    }
}