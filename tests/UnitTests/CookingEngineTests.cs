using System;
using System.Collections.Generic;
using DarkSpace.Core.Cooking;
using Xunit;

namespace DarkSpace.Tests.Unit;

public sealed class CookingEngineTests
{
    private static readonly CookingContext StrongCook = new(12345UL, 10, null, 1.0, 0.25);
    private static readonly CookingContext WeakCook = new(9876UL, 0);

    [Theory]
    [InlineData(0.80, CookingQuality.Masterpiece)]
    [InlineData(0.7999, CookingQuality.Normal)]
    [InlineData(0.42, CookingQuality.Normal)]
    [InlineData(0.4199, CookingQuality.Disaster)]
    [InlineData(-1.0, CookingQuality.Disaster)]
    public void Engine_RollQualityBoundaries(double score, CookingQuality expected)
    {
        Assert.Equal(expected, CookingEngine.RollQuality(score));
    }

    [Fact]
    public void Engine_RollQualityHandlesNaN()
    {
        Assert.Equal(CookingQuality.Disaster, CookingEngine.RollQuality(double.NaN));
        Assert.Equal(CookingQuality.Disaster, CookingEngine.RollQuality(double.PositiveInfinity));
    }

    [Fact]
    public void Engine_ValidateRejectsStationSkillFuelAndTime()
    {
        CookingSession station = CookingSession.ForRecipe(CookingStation.StationKitchen, "recipe-charred-skewer");
        Assert.Equal(
            CookingFailureCode.StationMissing,
            CookingEngine.Validate(station, CookingRecipeCatalog.Find("recipe-charred-skewer"), StrongCook));

        CookingSession stew = StewSession();
        Assert.Equal(
            CookingFailureCode.SkillTooLow,
            CookingEngine.Validate(stew, CookingRecipeCatalog.Find("recipe-field-stew"), WeakCook));

        CookingSession noFuel = StewSession();
        noFuel.SetFuel(0);
        Assert.Equal(
            CookingFailureCode.FuelNotEnough,
            CookingEngine.Validate(noFuel, CookingRecipeCatalog.Find("recipe-field-stew"), StrongCook));

        CookingSession noTime = StewSession();
        noTime.ResetElapsed();
        Assert.Equal(
            CookingFailureCode.NotReady,
            CookingEngine.Validate(noTime, CookingRecipeCatalog.Find("recipe-field-stew"), StrongCook));
    }

    [Fact]
    public void Engine_ValidateRejectsMissingToolAndIngredients()
    {
        CookingRecipe tea = CookingRecipeCatalog.Find("recipe-herbal-tea")!;
        CookingSession teaSession = CookingSession.ForRecipe(CookingStation.Campfire, tea.Id);
        teaSession.AddIngredient(new CookingIngredient("ingredient-cryo-mint", 1, 1.0, 0.9));
        teaSession.AddIngredient(new CookingIngredient("ingredient-water", 1, 1.0, 0.9));
        teaSession.SetFuel(5);
        teaSession.Advance(500);
        Assert.Equal(
            CookingFailureCode.ToolMissing,
            CookingEngine.Validate(teaSession, tea, StrongCook));

        CookingSession empty = CookingSession.ForRecipe(CookingStation.Campfire, "recipe-field-stew");
        empty.SetFuel(10);
        empty.Advance(1_000);
        Assert.Equal(
            CookingFailureCode.MissingIngredients,
            CookingEngine.Validate(empty, CookingRecipeCatalog.Find("recipe-field-stew"), StrongCook));

        CookingSession spoiled = CookingSession.ForRecipe(CookingStation.Campfire, "recipe-field-stew");
        spoiled.AddIngredient(new CookingIngredient("ingredient-root", 2, 0.01, 0.5));
        spoiled.AddIngredient(new CookingIngredient("ingredient-water", 1, 0.01, 0.5));
        spoiled.AddIngredient(new CookingIngredient("ingredient-salt", 1, 0.01, 0.5));
        spoiled.SetFuel(10);
        spoiled.Advance(1_000);
        Assert.Equal(
            CookingFailureCode.SpoiledIngredients,
            CookingEngine.Validate(spoiled, CookingRecipeCatalog.Find("recipe-field-stew"), StrongCook));
    }

    [Fact]
    public void Engine_ValidateAcceptsValidSession()
    {
        Assert.Equal(
            CookingFailureCode.None,
            CookingEngine.Validate(StewSession(), CookingRecipeCatalog.Find("recipe-field-stew"), StrongCook));
    }

    [Fact]
    public void Engine_CookIsDeterministic()
    {
        CookingSession first = StewSession("alpha");
        CookingSession second = StewSession("alpha");
        CookingRecipe recipe = CookingRecipeCatalog.Find("recipe-field-stew")!;

        CookingResult a = CookingEngine.Cook(first, recipe, StrongCook);
        CookingResult b = CookingEngine.Cook(second, recipe, StrongCook);
        Assert.True(a.Success);
        Assert.Equal(a.Quality, b.Quality);
        Assert.Equal(a.Score01, b.Score01, 6);
        Assert.Equal(a.Name, b.Name);
        Assert.Equal(a.Poisoned, b.Poisoned);
    }

    [Fact]
    public void Engine_HighSkillProducesMasterpiece()
    {
        CookingSession session = StewSession("master");
        CookingResult result = CookingEngine.Cook(
            session,
            CookingRecipeCatalog.Find("recipe-field-stew"),
            StrongCook);
        Assert.True(result.Success);
        Assert.Equal(CookingQuality.Masterpiece, result.Quality);
        Assert.Contains("Шедевр", result.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Engine_LowSkillProducesDisaster()
    {
        CookingSession session = CookingSession.ForRecipe(CookingStation.Campfire, "recipe-field-stew");
        session.AddIngredient(new CookingIngredient("ingredient-root", 2, 0.12, 0.0));
        session.AddIngredient(new CookingIngredient("ingredient-water", 1, 0.12, 0.0));
        session.AddIngredient(new CookingIngredient("ingredient-salt", 1, 0.12, 0.0));
        session.SetFuel(10);
        session.Advance(1_000);

        CookingResult result = CookingEngine.Cook(
            session,
            CookingRecipeCatalog.Find("recipe-field-stew"),
            new CookingContext(9876UL, 1));
        Assert.True(result.Success);
        Assert.Equal(CookingQuality.Disaster, result.Quality);
        Assert.Contains("срань", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Engine_CookReturnsConsumedWithoutMutatingSession()
    {
        CookingSession session = StewSession();
        int before = session.Ingredients.Count;
        CookingResult result = CookingEngine.Cook(
            session,
            CookingRecipeCatalog.Find("recipe-field-stew"),
            StrongCook);
        Assert.Equal(before, session.Ingredients.Count);
        Assert.Equal(before, result.Consumed.Count);
        Assert.Equal(0, result.SpoiledIngredients);
        Assert.True(result.FuelSpent > 0.0);
        Assert.True(result.ElapsedSeconds > 0.0);
    }

    [Fact]
    public void Engine_PoisonChanceAndRollBoundaries()
    {
        Assert.Equal(0.0, CookingEngine.PoisonChance01(0.0, 0.0, CookingQuality.Normal));
        Assert.Equal(0.175, CookingEngine.PoisonChance01(0.5, 0.0, CookingQuality.Normal), 3);
        Assert.Equal(0.05, CookingEngine.PoisonChance01(0.5, 0.0, CookingQuality.Masterpiece), 3);
        Assert.Equal(0.85, CookingEngine.PoisonChance01(0.5, 0.0, CookingQuality.Disaster), 3);
        Assert.False(CookingEngine.RollPoison01(0.0, 1UL));
        Assert.True(CookingEngine.RollPoison01(1.0, 1UL));
        Assert.Equal(
            CookingEngine.RollPoison01(0.37, 777UL),
            CookingEngine.RollPoison01(0.37, 777UL));
    }

    [Fact]
    public void Engine_DisasterToxicBrewIsPoisoned()
    {
        CookingSession session = CookingSession.ForRecipe(CookingStation.Campfire, "recipe-toxic-brew");
        session.AddIngredient(new CookingIngredient("ingredient-toxic-gland", 1, 0.12, 0.0));
        session.AddIngredient(new CookingIngredient("ingredient-water", 1, 0.12, 0.0));
        session.AddIngredient(new CookingIngredient("ingredient-spice", 1, 0.12, 0.0));
        session.SetFuel(10);
        session.Advance(1_000);

        CookingResult result = CookingEngine.Cook(
            session,
            CookingRecipeCatalog.Find("recipe-toxic-brew"),
            new CookingContext(5UL, 6));
        Assert.True(result.Success);
        Assert.Equal(CookingQuality.Disaster, result.Quality);
        Assert.True(result.Poisoned);
        Assert.Contains(result.Effects, effect => effect.Kind == CookingEffectKind.Poison);
    }

    [Fact]
    public void Engine_ExperimentWorksAndIsDeterministic()
    {
        CookingExperiment experiment = CookingExperimentCatalog.Find("experiment-blind-pot")!;
        CookingSession first = ExperimentSession("exp");
        CookingSession second = ExperimentSession("exp");

        CookingResult a = CookingEngine.CookExperiment(first, experiment, StrongCook);
        CookingResult b = CookingEngine.CookExperiment(second, experiment, StrongCook);
        Assert.True(a.Success);
        Assert.Equal(a.Quality, b.Quality);
        Assert.Equal(a.Score01, b.Score01, 6);
        Assert.NotEmpty(a.Name);
    }

    [Fact]
    public void Engine_ExperimentRejectsWrongCategoryAndCount()
    {
        CookingExperiment experiment = CookingExperimentCatalog.Find("experiment-blind-pot")!;
        CookingSession wrong = CookingSession.ForExperiment(CookingStation.Campfire, experiment.Id);
        wrong.AddIngredient(new CookingIngredient("ingredient-water", 1, 1.0, 1.0));
        wrong.SetFuel(5);
        wrong.Advance(1_000);
        Assert.Equal(
            CookingFailureCode.WrongCategory,
            CookingEngine.Validate(wrong, experiment, StrongCook));

        CookingSession tooMany = CookingSession.ForExperiment(CookingStation.Campfire, experiment.Id);
        tooMany.AddIngredient(new CookingIngredient("ingredient-root", 6, 1.0, 0.8));
        tooMany.SetFuel(5);
        tooMany.Advance(1_000);
        Assert.Equal(
            CookingFailureCode.MissingIngredients,
            CookingEngine.Validate(tooMany, experiment, StrongCook));
    }

    [Fact]
    public void Engine_CoopSynergyAndParticipantLimits()
    {
        var headChef = new CookingParticipant("p1", "Шеф", CookingRole.HeadChef, 1.0);
        var prep = new CookingParticipant("p2", "Помощник", CookingRole.Prep, 0.7);
        var washer = new CookingParticipant("p3", "Посудомой", CookingRole.Dishwasher, 0.5);
        Assert.True(CookingCoopRules.Synergy01([headChef]) == 0.0);
        Assert.True(CookingCoopRules.Synergy01([headChef, prep]) > 0.0);
        Assert.True(CookingCoopRules.Synergy01([headChef, prep, washer]) > CookingCoopRules.Synergy01([headChef, prep]));
        Assert.True(CookingCoopRules.CanAddParticipant([headChef], prep));
        Assert.False(CookingCoopRules.CanAddParticipant([headChef], headChef));
        Assert.False(CookingCoopRules.CanAddParticipant(
            [headChef, prep, washer, new CookingParticipant("p4", "Ещё", CookingRole.Prep, 0.5)],
            new CookingParticipant("p5", "Пятый", CookingRole.Prep, 0.5)));
    }

    [Fact]
    public void Engine_SessionLimitsAndHelpers()
    {
        CookingSession session = CookingSession.ForRecipe(CookingStation.Campfire, "recipe-field-stew");
        for (int i = 0; i < CookingSession.MaxIngredients; i++)
        {
            Assert.True(session.TryAddIngredient(
                new CookingIngredient("ingredient-root", 1, 1.0, 0.8),
                out _));
        }

        Assert.False(session.TryAddIngredient(
            new CookingIngredient("ingredient-root", 1, 1.0, 0.8),
            out CookingFailureCode failure));
        Assert.Equal(CookingFailureCode.IngredientLimit, failure);

        session.SetFuel(-10);
        Assert.Equal(0.0, session.FuelUnits);
        session.Advance(-5);
        Assert.Equal(0.0, session.ElapsedSeconds);
        Assert.True(session.TryAddParticipant(
            new CookingParticipant("p1", "Повар", CookingRole.HeadChef, 1.0),
            out _));
        Assert.False(session.TryAddParticipant(
            new CookingParticipant("p1", "Другой", CookingRole.Prep, 1.0),
            out _));
    }

    private static CookingSession StewSession(string key = "session-1")
    {
        CookingSession session = CookingSession.ForRecipe(CookingStation.Campfire, "recipe-field-stew", key);
        session.AddIngredient(new CookingIngredient("ingredient-root", 2, 1.0, 1.0));
        session.AddIngredient(new CookingIngredient("ingredient-water", 1, 1.0, 1.0));
        session.AddIngredient(new CookingIngredient("ingredient-salt", 1, 1.0, 1.0));
        session.SetFuel(10);
        session.Advance(1_000);
        return session;
    }

    private static CookingSession ExperimentSession(string key)
    {
        CookingSession session = CookingSession.ForExperiment(
            CookingStation.Campfire,
            "experiment-blind-pot",
            key);
        session.AddIngredient(new CookingIngredient("ingredient-root", 1, 0.9, 0.7));
        session.AddIngredient(new CookingIngredient("ingredient-berry", 1, 0.9, 0.7));
        session.SetFuel(5);
        session.Advance(1_000);
        return session;
    }
}