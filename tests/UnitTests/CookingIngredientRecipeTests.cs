using System;
using System.Collections.Generic;
using DarkSpace.Core.Cooking;
using Xunit;

namespace DarkSpace.Tests.Unit;

public sealed class CookingIngredientRecipeTests
{
    [Fact]
    public void IngredientCatalog_CoversRequiredCategories()
    {
        Assert.True(CookingIngredientCatalog.Count >= 15);
        var categories = new HashSet<IngredientCategory>();
        foreach (IngredientDefinition definition in CookingIngredientCatalog.All)
        {
            categories.Add(definition.Category);
            Assert.False(string.IsNullOrWhiteSpace(definition.DisplayName));
            Assert.InRange(definition.BaseQuality01, 0.0, 1.0);
            Assert.InRange(definition.PoisonRisk01, 0.0, 1.0);
            Assert.True(definition.ShelfLifeHours > 0.0);
        }

        IngredientCategory[] required =
        [
            IngredientCategory.Plant,
            IngredientCategory.Meat,
            IngredientCategory.Fish,
            IngredientCategory.Mushroom,
            IngredientCategory.Spice,
            IngredientCategory.Water,
            IngredientCategory.Ice,
            IngredientCategory.Leftover,
        ];

        foreach (IngredientCategory category in required)
        {
            Assert.Contains(category, categories);
        }
    }

    [Fact]
    public void IngredientCatalog_FindAndPoisonFlags()
    {
        Assert.NotNull(CookingIngredientCatalog.Find("ingredient-water"));
        Assert.NotNull(CookingIngredientCatalog.Find("INGREDIENT-WATER"));
        Assert.Null(CookingIngredientCatalog.Find("ingredient-nope"));
        Assert.Null(CookingIngredientCatalog.Find(null));

        IngredientDefinition fungus = CookingIngredientCatalog.Find("ingredient-alien-fungus")!;
        IngredientDefinition water = CookingIngredientCatalog.Find("ingredient-water")!;
        Assert.True(fungus.IsPoisonous);
        Assert.False(water.IsPoisonous);
    }

    [Fact]
    public void Ingredient_EffectiveQualityAndSpoilage()
    {
        var ingredient = new CookingIngredient("ingredient-root", 2, 1.0, 0.8);
        Assert.Equal(0.8, ingredient.EffectiveQuality01, 3);
        Assert.False(ingredient.IsSpoiled);

        CookingIngredient stale = ingredient.WithFreshness(0.2);
        Assert.Equal(0.48, stale.EffectiveQuality01, 3);
        Assert.False(stale.IsSpoiled);
        Assert.True(stale.WithFreshness(0.05).IsSpoiled);
        Assert.True(stale.WithFreshness(double.NaN).IsSpoiled);
    }

    [Fact]
    public void Ingredient_AdvanceHoursDependsOnStorage()
    {
        var ingredient = new CookingIngredient("ingredient-root", 1, 1.0, 0.8);
        CookingIngredient pantry = ingredient.AdvanceHours(12, StorageKind.Pantry);
        CookingIngredient freezer = ingredient.AdvanceHours(12, StorageKind.Freezer);
        Assert.Equal(0.9, pantry.Freshness01, 3);
        Assert.Equal(0.99, freezer.Freshness01, 3);
        Assert.True(freezer.Freshness01 > pantry.Freshness01);
        Assert.Equal(ingredient, ingredient.AdvanceHours(0, StorageKind.Pantry));
        Assert.Equal(10.0, CookingIngredientCatalog.StorageMultiplier(StorageKind.Freezer));
    }

    [Fact]
    public void Ingredient_WithHelpersClampValues()
    {
        var ingredient = new CookingIngredient("ingredient-root", 3, 0.5, 0.5);
        Assert.Equal(0, ingredient.WithQuantity(-4).Quantity);
        Assert.Equal(1.0, ingredient.WithFreshness(5).Freshness01);
        Assert.Equal(0.0, ingredient.WithFreshness(-1).Freshness01);
    }

    [Fact]
    public void RecipeCatalog_IsValidAndComplete()
    {
        Assert.True(CookingRecipeCatalog.Count >= 12);
        Assert.Empty(CookingRecipeCatalog.Validate());
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (CookingRecipe recipe in CookingRecipeCatalog.All)
        {
            Assert.True(ids.Add(recipe.Id), $"Повторяющийся рецепт {recipe.Id}.");
            Assert.NotEmpty(recipe.Requirements);
            Assert.True(recipe.OutputQuantity > 0);
            Assert.True(recipe.ShelfLifeHours > 0.0);
            Assert.NotEmpty(recipe.QualityProfiles.Masterpiece.Name);
            Assert.NotEmpty(recipe.QualityProfiles.Normal.Name);
            Assert.NotEmpty(recipe.QualityProfiles.Disaster.Name);
            foreach (CookingEffect effect in recipe.QualityProfiles.Normal.Effects)
            {
                Assert.True(effect.IsValid);
            }
        }
    }

    [Fact]
    public void RecipeCatalog_FindAndStations()
    {
        CookingRecipe stew = CookingRecipeCatalog.Find("recipe-field-stew")!;
        Assert.NotNull(stew);
        Assert.True(stew.AllowsStation(CookingStation.Campfire));
        Assert.True(stew.AllowsStation(CookingStation.ShipGalley));

        CookingRecipe skewer = CookingRecipeCatalog.Find("recipe-charred-skewer")!;
        Assert.True(skewer.AllowsStation(CookingStation.Campfire));
        Assert.False(skewer.AllowsStation(CookingStation.StationKitchen));
        Assert.Null(CookingRecipeCatalog.Find("recipe-nope"));
    }

    [Fact]
    public void Recipe_RequirementMatchesCategoryAndTag()
    {
        IngredientDefinition mint = CookingIngredientCatalog.Find("ingredient-cryo-mint")!;
        IngredientDefinition root = CookingIngredientCatalog.Find("ingredient-root")!;
        var medicinal = new CookingRequirement(IngredientCategory.Plant, 1, IngredientTag.Medicinal);
        var plant = new CookingRequirement(IngredientCategory.Plant, 1);

        Assert.True(medicinal.Matches(mint));
        Assert.False(medicinal.Matches(root));
        Assert.True(plant.Matches(root));
        Assert.False(plant.Matches(null));
    }

    [Fact]
    public void ExperimentCatalog_IsUsable()
    {
        Assert.True(CookingExperimentCatalog.Count >= 2);
        CookingExperiment blind = CookingExperimentCatalog.Find("experiment-blind-pot")!;
        Assert.NotNull(blind);
        Assert.True(blind.AllowsStation(CookingStation.Campfire));
        Assert.True(blind.AllowsCategory(IngredientCategory.Plant));
        Assert.False(blind.AllowsCategory(IngredientCategory.Toxin));
        Assert.Equal("Котёл «Что у нас есть»", blind.DisplayName);
        Assert.Null(CookingExperimentCatalog.Find("experiment-nope"));
    }
}