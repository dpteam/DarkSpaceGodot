using System;
using System.Collections.Generic;
using DarkSpace.Core.Alchemy;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты каталога рецептов и операции Craft (редукция, очистка, разложение, трансмутация).</summary>
public sealed class AlchemyRecipeTests
{
    [Fact]
    public void Recipes_CatalogHasTenUniqueRecipes()
    {
        Assert.Equal(10, AlchemyRecipeCatalog.All.Count);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (AlchemyRecipe recipe in AlchemyRecipeCatalog.All)
        {
            Assert.True(ids.Add(recipe.Id), $"Дублирующийся id рецепта: {recipe.Id}.");
            Assert.False(string.IsNullOrWhiteSpace(recipe.DisplayName));
            Assert.False(string.IsNullOrWhiteSpace(recipe.Description));
        }
    }

    [Fact]
    public void Recipes_FieldsAndRuleLinksAreValid()
    {
        foreach (AlchemyRecipe recipe in AlchemyRecipeCatalog.All)
        {
            AlchemyRule rule = AlchemyRuleCatalog.FindById(recipe.RuleId)
                ?? throw new InvalidOperationException($"Рецепт {recipe.Id} ссылается на неизвестное правило.");
            Assert.NotEmpty(recipe.Ingredients);
            Assert.InRange(recipe.Difficulty01, 0.0, 1.0);
            Assert.True(recipe.OutputQuantity > 0);
            Assert.InRange(recipe.OutputRarityShift, 0, 2);

            bool firstPresent = false;
            bool secondPresent = false;
            foreach (AlchemyIngredient ingredient in recipe.Ingredients)
            {
                Assert.True(ingredient.Count > 0);
                Assert.NotNull(ElementCatalog.Find(ingredient.Element));
                bool matchesPair = ingredient.Element == rule.First || ingredient.Element == rule.Second;
                Assert.True(matchesPair, $"Ингредиент {ingredient.Element} не входит в правило рецепта {recipe.Id}.");
                firstPresent |= ingredient.Element == rule.First;
                secondPresent |= ingredient.Element == rule.Second;
            }

            Assert.True(firstPresent && secondPresent, $"Рецепт {recipe.Id} не покрывает оба реагента правила.");
            if (recipe.CatalystId is not null)
            {
                Assert.False(string.IsNullOrWhiteSpace(recipe.CatalystId));
            }
        }
    }

    [Fact]
    public void Recipes_AllSixSchoolsAreRepresented()
    {
        foreach (AlchemySchool school in Enum.GetValues<AlchemySchool>())
        {
            Assert.NotEmpty(AlchemyRecipeCatalog.BySchool(school));
        }
    }

    [Fact]
    public void Recipes_FindByIdAndBySchool_HandleMissingAndNull()
    {
        AlchemyRecipe? recipe = AlchemyRecipeCatalog.FindById("recipe-synthesize-ice");
        Assert.NotNull(recipe);
        Assert.Equal(AlchemySchool.Synthesis, recipe!.School);
        Assert.Equal("air-water-frost", recipe.RuleId);
        Assert.Null(AlchemyRecipeCatalog.FindById("nope"));
        Assert.Null(AlchemyRecipeCatalog.FindById(null));
        Assert.Null(AlchemyRecipeCatalog.FindById(""));

        int total = 0;
        foreach (AlchemySchool school in Enum.GetValues<AlchemySchool>())
        {
            total += AlchemyRecipeCatalog.BySchool(school).Count;
        }

        Assert.Equal(AlchemyRecipeCatalog.All.Count, total);
    }

    [Fact]
    public void Craft_MissingIngredients_IsRejectedWithoutConsumption()
    {
        AlchemyRecipe recipe = AlchemyRecipeCatalog.FindById("recipe-synthesize-ice")!;
        var available = new Dictionary<AlchemyElement, int>
        {
            [AlchemyElement.Air] = 1,
        };
        AlchemyResult result = AlchemyEngine.Craft(
            recipe,
            available,
            AlchemyTestKit.OptimalEnvironment(recipe),
            42);
        Assert.False(result.IsSuccess);
        Assert.Equal(AlchemyErrorCode.MissingIngredients, result.ErrorCode);
        Assert.Equal(recipe.Id, result.RecipeId);
        Assert.Contains(AlchemyElement.Water, result.MissingElements);
        Assert.Empty(result.Consumed);
        Assert.Equal(0, result.OutputQuantity);
    }

    [Fact]
    public void Craft_UnknownRule_IsRejected()
    {
        var recipe = new AlchemyRecipe
        {
            Id = "recipe-broken",
            DisplayName = "Сломанный рецепт",
            School = AlchemySchool.Synthesis,
            RuleId = "does-not-exist",
            Ingredients = [new AlchemyIngredient(AlchemyElement.Air, 1)],
            Difficulty01 = 0.1,
        };
        AlchemyResult result = AlchemyEngine.Craft(
            recipe,
            new Dictionary<AlchemyElement, int> { [AlchemyElement.Air] = 5 },
            AlchemyEnvironment.Neutral,
            1);
        Assert.False(result.IsSuccess);
        Assert.Equal(AlchemyErrorCode.UnknownRule, result.ErrorCode);
        Assert.Empty(result.Consumed);
    }

    [Fact]
    public void Craft_FailedConditions_DoNotConsumeIngredients()
    {
        AlchemyRecipe recipe = AlchemyRecipeCatalog.FindById("recipe-synthesize-ice")!;
        AlchemyEnvironment hot = AlchemyTestKit.OptimalEnvironment(recipe) with { TemperatureK = 500.0 };
        AlchemyResult result = AlchemyEngine.Craft(recipe, AlchemyTestKit.AvailableFor(recipe), hot, 7);
        Assert.False(result.IsSuccess);
        Assert.Equal(AlchemyErrorCode.TemperatureOutOfRange, result.ErrorCode);
        Assert.Empty(result.Consumed);
    }

    [Fact]
    public void Craft_SuccessConsumesIngredientsAndReturnsQuantity()
    {
        AlchemyRecipe recipe = AlchemyRecipeCatalog.FindById("recipe-synthesize-ice")!;
        AlchemyEnvironment environment = AlchemyTestKit.OptimalEnvironment(recipe);
        Dictionary<AlchemyElement, int> available = AlchemyTestKit.AvailableFor(recipe);
        int successes = 0;
        for (ulong seed = 0; seed < 80; seed++)
        {
            AlchemyResult result = AlchemyEngine.Craft(recipe, available, environment, seed);
            if (result.Outcome == AlchemyOutcome.Success)
            {
                successes++;
                Assert.Equal(recipe.OutputQuantity, result.OutputQuantity);
            }
            else if (result.Outcome == AlchemyOutcome.PartialSuccess)
            {
                Assert.Equal(Math.Max(1, recipe.OutputQuantity / 2), result.OutputQuantity);
            }
            else
            {
                Assert.Equal(0, result.OutputQuantity);
            }

            if (result.Outcome != AlchemyOutcome.Failure
                && result.ErrorCode != AlchemyErrorCode.TemperatureOutOfRange
                && result.ErrorCode != AlchemyErrorCode.MissingIngredients)
            {
                Assert.Equal(2, result.Consumed.Count);
                Assert.Equal(2, result.Consumed[AlchemyElement.Air]);
                Assert.Equal(2, result.Consumed[AlchemyElement.Water]);
            }
        }

        Assert.True(successes > 5, "Опыт с высоким шансом должен удаваться хотя бы иногда.");
    }

    [Fact]
    public void Craft_IsDeterministicForSameSeed()
    {
        foreach (AlchemyRecipe recipe in AlchemyRecipeCatalog.All)
        {
            AlchemyEnvironment environment = AlchemyTestKit.OptimalEnvironment(recipe);
            Dictionary<AlchemyElement, int> available = AlchemyTestKit.AvailableFor(recipe);
            for (ulong seed = 0; seed < 8; seed++)
            {
                AlchemyResult first = AlchemyEngine.Craft(recipe, available, environment, seed);
                AlchemyResult second = AlchemyEngine.Craft(recipe, available, environment, seed);
                Assert.Equal(AlchemyTestKit.FormatResult(first), AlchemyTestKit.FormatResult(second));
            }
        }
    }

    [Fact]
    public void Craft_DifficultyReducesSuccessRateComparedToRawRule()
    {
        AlchemyRule rule = AlchemyRuleCatalog.FindById("air-aether-halo")!;
        AlchemyRecipe recipe = AlchemyRecipeCatalog.FindById("recipe-purify-halo")!;
        AlchemyEnvironment environment = AlchemyTestKit.OptimalEnvironment(recipe);
        Dictionary<AlchemyElement, int> available = AlchemyTestKit.AvailableFor(recipe);
        int ruleSuccesses = 0;
        int recipeSuccesses = 0;
        for (ulong seed = 0; seed < 400; seed++)
        {
            if (AlchemyEngine.Evaluate(rule, environment, seed).IsSuccess)
            {
                ruleSuccesses++;
            }

            if (AlchemyEngine.Craft(recipe, available, environment, seed).IsSuccess)
            {
                recipeSuccesses++;
            }
        }

        Assert.True(ruleSuccesses > 0 && recipeSuccesses > 0);
        Assert.True(recipeSuccesses < ruleSuccesses, "Сложность рецепта должна снижать частоту успеха.");
    }

    [Fact]
    public void Craft_ExplosionConsumesIngredientsAndReturnsNoOutput()
    {
        AlchemyRecipe recipe = AlchemyRecipeCatalog.FindById("recipe-resonance-time")!;
        AlchemyEnvironment environment = AlchemyTestKit.OptimalEnvironment(recipe);
        Dictionary<AlchemyElement, int> available = AlchemyTestKit.AvailableFor(recipe);
        int explosions = 0;
        for (ulong seed = 0; seed < 600; seed++)
        {
            AlchemyResult result = AlchemyEngine.Craft(recipe, available, environment, seed);
            if (result.Outcome != AlchemyOutcome.Explosion)
            {
                continue;
            }

            explosions++;
            Assert.Equal(AlchemyErrorCode.Exploded, result.ErrorCode);
            Assert.Equal(0, result.OutputQuantity);
            Assert.Equal(2, result.Consumed.Count);
            Assert.Contains("blast", result.SideEffectIds);
        }

        Assert.True(explosions > 5, $"Ожидались взрывы опасного рецепта, получено {explosions}.");
    }

    [Fact]
    public void Craft_MessageContainsRecipeNameAndRecipeId()
    {
        AlchemyRecipe recipe = AlchemyRecipeCatalog.FindById("recipe-decompose-wood")!;
        AlchemyResult result = AlchemyEngine.Craft(
            recipe,
            AlchemyTestKit.AvailableFor(recipe),
            AlchemyTestKit.OptimalEnvironment(recipe),
            123);
        Assert.Equal(recipe.Id, result.RecipeId);
        Assert.Contains(recipe.DisplayName, result.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Craft_InvalidRecipeData_ThrowsTypedError()
    {
        var noIngredients = new AlchemyRecipe
        {
            Id = "recipe-empty",
            School = AlchemySchool.Synthesis,
            RuleId = "air-water-frost",
            Difficulty01 = 0.1,
        };
        AlchemyException ex = Assert.Throws<AlchemyException>(() =>
            AlchemyEngine.Craft(noIngredients, new Dictionary<AlchemyElement, int>(), AlchemyEnvironment.Neutral, 0));
        Assert.Equal(AlchemyErrorCode.InvalidInput, ex.Code);

        var badCount = new AlchemyRecipe
        {
            Id = "recipe-bad-count",
            School = AlchemySchool.Synthesis,
            RuleId = "air-water-frost",
            Ingredients = [new AlchemyIngredient(AlchemyElement.Air, 0)],
            Difficulty01 = 0.1,
        };
        AlchemyException exCount = Assert.Throws<AlchemyException>(() =>
            AlchemyEngine.Craft(badCount, new Dictionary<AlchemyElement, int>(), AlchemyEnvironment.Neutral, 0));
        Assert.Equal(AlchemyErrorCode.InvalidAmount, exCount.Code);

        var badDifficulty = new AlchemyRecipe
        {
            Id = "recipe-bad-difficulty",
            School = AlchemySchool.Synthesis,
            RuleId = "air-water-frost",
            Ingredients = [new AlchemyIngredient(AlchemyElement.Air, 1)],
            Difficulty01 = 1.5,
        };
        Assert.Throws<AlchemyException>(() =>
            AlchemyEngine.Craft(badDifficulty, new Dictionary<AlchemyElement, int>(), AlchemyEnvironment.Neutral, 0));
    }

    [Fact]
    public void Craft_NullArgumentsThrowArgumentNull()
    {
        AlchemyRecipe recipe = AlchemyRecipeCatalog.All[0];
        Assert.Throws<ArgumentNullException>(() =>
            AlchemyEngine.Craft(null!, new Dictionary<AlchemyElement, int>(), AlchemyEnvironment.Neutral, 0));
        Assert.Throws<ArgumentNullException>(() =>
            AlchemyEngine.Craft(recipe, null!, AlchemyEnvironment.Neutral, 0));
        Assert.Throws<ArgumentNullException>(() =>
            AlchemyEngine.Craft(recipe, new Dictionary<AlchemyElement, int>(), null!, 0));
    }
}