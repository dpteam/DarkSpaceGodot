using System;
using System.Collections.Generic;
using System.Globalization;

namespace DarkSpace.Core.Inventory;

/// <summary>Ингредиент рецепта крафта.</summary>
/// <param name="ItemId">Идентификатор предмета.</param>
/// <param name="Count">Количество на один повтор рецепта.</param>
public sealed record RecipeIngredient(int ItemId, int Count);

/// <summary>Детерминированный рецепт крафта.</summary>
/// <param name="Id">Стабильный строковый идентификатор рецепта.</param>
/// <param name="Name">Русское название рецепта.</param>
/// <param name="Ingredients">Ингредиенты.</param>
/// <param name="OutputItemId">Идентификатор результата.</param>
/// <param name="OutputCount">Количество результата за один повтор.</param>
public sealed record RecipeDef(
    string Id,
    string Name,
    IReadOnlyList<RecipeIngredient> Ingredients,
    int OutputItemId,
    int OutputCount = 1);

/// <summary>Каталог детерминированных рецептов крафта Phase 0.</summary>
public static class RecipeCatalog
{
    /// <summary>Рецепт кислородного картриджа.</summary>
    public const string OxygenCartridge = "oxygen-cartridge";

    /// <summary>Рецепт батареи скафандра.</summary>
    public const string SuitBattery = "suit-battery";

    /// <summary>Рецепт аптечки.</summary>
    public const string Medkit = "medkit";

    /// <summary>Рецепт фильтра скафандра.</summary>
    public const string Filter = "filter";

    /// <summary>Рецепт подарочной коробки.</summary>
    public const string GiftBox = "gift-box";

    /// <summary>Рецепт мультитула Mk-II.</summary>
    public const string MultitoolMkII = "multitool-mk2";

    /// <summary>Рецепт мультитула Mk-III.</summary>
    public const string MultitoolMkIII = "multitool-mk3";

    /// <summary>Рецепт дозиметра скафандра.</summary>
    public const string Dosimeter = "dosimeter";

    /// <summary>Рецепт радиационной защиты скафандра.</summary>
    public const string RadiationShield = "radiation-shield";

    private static readonly RecipeDef[] Recipes =
    {
        new(OxygenCartridge, "Кислородный картридж",
            new[] { new RecipeIngredient(ItemDefs.IceId, 1), new RecipeIngredient(ItemDefs.WaterId, 1), new RecipeIngredient(ItemDefs.SuitBatteryId, 1) },
            ItemDefs.OxygenCartridgeId, 1),
        new(SuitBattery, "Батарея скафандра",
            new[] { new RecipeIngredient(ItemDefs.CopperId, 1), new RecipeIngredient(ItemDefs.NickelId, 1), new RecipeIngredient(ItemDefs.AcidReagentsId, 1) },
            ItemDefs.SuitBatteryId, 1),
        new(Medkit, "Аптечка «Не умирай»",
            new[] { new RecipeIngredient(ItemDefs.FiberId, 2), new RecipeIngredient(ItemDefs.PlantsId, 2), new RecipeIngredient(ItemDefs.AcidReagentsId, 1) },
            12, 1),
        new(Filter, "Фильтр скафандра",
            new[] { new RecipeIngredient(ItemDefs.IronOreId, 2), new RecipeIngredient(ItemDefs.RareEarthMetalsId, 1), new RecipeIngredient(ItemDefs.FiberId, 1) },
            ItemDefs.FilterId, 1),
        new(GiftBox, "Подарочная коробка",
            new[] { new RecipeIngredient(ItemDefs.FiberId, 2), new RecipeIngredient(ItemDefs.WoodId, 1), new RecipeIngredient(ItemDefs.PlantsId, 1) },
            ItemDefs.GiftBoxId, 1),
        new(MultitoolMkII, "Мультитул Mk-II",
            new[] { new RecipeIngredient(ItemDefs.MultitoolMkIId, 1), new RecipeIngredient(ItemDefs.IronOreId, 2), new RecipeIngredient(ItemDefs.RareEarthMetalsId, 1) },
            ItemDefs.MultitoolMkIIId, 1),
        new(MultitoolMkIII, "Мультитул Mk-III",
            new[] { new RecipeIngredient(ItemDefs.MultitoolMkIIId, 1), new RecipeIngredient(ItemDefs.RareEarthMetalsId, 2), new RecipeIngredient(ItemDefs.CrystalsId, 1) },
            ItemDefs.MultitoolMkIIIId, 1),
        new(Dosimeter, "Дозиметр скафандра",
            new[] { new RecipeIngredient(ItemDefs.QuartzId, 2), new RecipeIngredient(ItemDefs.CopperId, 1), new RecipeIngredient(ItemDefs.RareEarthMetalsId, 1) },
            ItemDefs.DosimeterId, 1),
        new(RadiationShield, "Радиационная защита скафандра",
            new[] { new RecipeIngredient(ItemDefs.IronOreId, 3), new RecipeIngredient(ItemDefs.UraniumId, 1), new RecipeIngredient(ItemDefs.CryoSaltsId, 1) },
            ItemDefs.RadiationShieldId, 1),
    };

    /// <summary>Все рецепты в фиксированном порядке.</summary>
    public static IReadOnlyList<RecipeDef> All => Recipes;

    /// <summary>Пытается найти рецепт по идентификатору (точное совпадение).</summary>
    /// <param name="recipeId">Идентификатор рецепта.</param>
    /// <param name="recipe">Найденный рецепт или <see langword="null"/>.</param>
    public static bool TryGet(string? recipeId, out RecipeDef? recipe)
    {
        if (!string.IsNullOrEmpty(recipeId))
        {
            for (int i = 0; i < Recipes.Length; i++)
            {
                if (string.Equals(Recipes[i].Id, recipeId, StringComparison.Ordinal))
                {
                    recipe = Recipes[i];
                    return true;
                }
            }
        }

        recipe = null;
        return false;
    }
}

/// <summary>Детерминированные правила крафта (без вероятности провала).</summary>
public static class CraftingRules
{
    /// <summary>
    /// Атомарно выполняет крафт: проверяет ингредиенты, списывает их и добавляет результат.
    /// При нехватке ресурсов или места состояние инвентаря не меняется.
    /// </summary>
    /// <param name="system">Система инвентаря игрока.</param>
    /// <param name="recipeId">Идентификатор рецепта.</param>
    /// <param name="count">Количество повторов (больше 0).</param>
    public static InventoryResult TryCraft(InventorySystem system, string recipeId, int count = 1)
    {
        ArgumentNullException.ThrowIfNull(system);

        if (count <= 0)
        {
            return InventoryResult.Fail(InventoryErrorCode.InvalidCount, InventoryMessages.InvalidCount);
        }

        if (!RecipeCatalog.TryGet(recipeId, out RecipeDef? recipe) || recipe is null)
        {
            return InventoryResult.Fail(InventoryErrorCode.UnknownRecipe, InventoryMessages.UnknownRecipe(recipeId ?? string.Empty));
        }

        var required = new int[recipe.Ingredients.Count];
        for (int i = 0; i < recipe.Ingredients.Count; i++)
        {
            long total = (long)recipe.Ingredients[i].Count * count;
            if (total <= 0 || total > int.MaxValue)
            {
                return InventoryResult.Fail(InventoryErrorCode.InvalidCount, InventoryMessages.InvalidCount);
            }

            required[i] = (int)total;
        }

        long outputTotalLong = (long)recipe.OutputCount * count;
        if (outputTotalLong <= 0 || outputTotalLong > int.MaxValue)
        {
            return InventoryResult.Fail(InventoryErrorCode.InvalidCount, InventoryMessages.InvalidCount);
        }

        var missing = new List<string>();
        for (int i = 0; i < recipe.Ingredients.Count; i++)
        {
            RecipeIngredient ingredient = recipe.Ingredients[i];
            int have = system.Personal.Container.CountOf(ingredient.ItemId);
            if (have < required[i])
            {
                string name = ItemDefs.TryGet(ingredient.ItemId, out ItemDef? def) && def is not null
                    ? def.Name
                    : string.Create(CultureInfo.InvariantCulture, $"id={ingredient.ItemId}");
                string detail = string.Create(
                    CultureInfo.InvariantCulture,
                    $"{name} ×{required[i] - have}");
                missing.Add(detail);
            }
        }

        if (missing.Count > 0)
        {
            return InventoryResult.Fail(
                InventoryErrorCode.MissingIngredients,
                InventoryMessages.MissingIngredients(recipe.Name, string.Join("; ", missing)));
        }

        ItemStack?[] snapshot = system.Personal.Container.CloneSlots();
        int[] quickSnapshot = new int[PlayerInventory.QuickSlotCount];
        for (int i = 0; i < quickSnapshot.Length; i++)
        {
            quickSnapshot[i] = system.Personal.QuickSlots[i];
        }

        int activeSlotSnapshot = system.Personal.ActiveToolSlot;
        ToolMode activeModeSnapshot = system.Personal.ActiveToolMode;

        for (int i = 0; i < recipe.Ingredients.Count; i++)
        {
            int itemId = recipe.Ingredients[i].ItemId;
            int remaining = required[i];
            for (int slot = 0; slot < system.Personal.CapacitySlots && remaining > 0; slot++)
            {
                ItemStack? stack = system.Personal.Container.GetSlot(slot);
                if (stack is null || stack.ItemId != itemId)
                {
                    continue;
                }

                int take = Math.Min(remaining, stack.Count);
                if (take == stack.Count)
                {
                    system.Personal.Container.LoadSlot(slot, null);
                }
                else
                {
                    system.Personal.Container.LoadSlot(slot, stack with { Count = stack.Count - take });
                }

                remaining -= take;
            }
        }

        InventoryResult addResult = system.Personal.Container.TryAdd(recipe.OutputItemId, (int)outputTotalLong);
        if (!addResult.Success)
        {
            system.Personal.Container.RestoreSlots(snapshot);
            system.Personal.RestoreQuickState(quickSnapshot, activeSlotSnapshot, activeModeSnapshot);
            return InventoryResult.Fail(
                InventoryErrorCode.CraftOutputNoRoom,
                InventoryMessages.CraftOutputNoRoom(recipe.Name, addResult.Message));
        }

        system.Personal.RefreshQuickSlots();
        return InventoryResult.Ok(recipe.OutputItemId, (int)outputTotalLong);
    }
}
