using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Alchemy;

/// <summary>
/// Каталог базовых алхимических рецептов Phase 0 (10 рецептов, фиксированный порядок).
/// </summary>
/// <remarks>
/// Рецепты покрывают все шесть школ: редукцию, очистку, разложение, синтез, трансмутацию и резонанс.
/// Ссылки на правила проверяются тестами; при изменении каталога правил нужно синхронно обновить
/// рецепты и повысить <see cref="AlchemySeeds.ContentVersion"/>.
/// </remarks>
public static class AlchemyRecipeCatalog
{
    private static readonly AlchemyRecipe[] Recipes =
    [
        new AlchemyRecipe
        {
            Id = "recipe-reduction-ember",
            DisplayName = "Редукция углей",
            Description = "Свести пламя и лёд к чистой воде: огонь уходит, остаётся то, что он освободил.",
            School = AlchemySchool.Reduction,
            RuleId = "fire-ice-steam",
            Ingredients = [new AlchemyIngredient(AlchemyElement.Fire, 3), new AlchemyIngredient(AlchemyElement.Ice, 1)],
            MinTemperatureK = 300.0,
            MaxTemperatureK = 520.0,
            MinPressureKPa = 101.325,
            MinEnergy01 = 0.30,
            MinPurity01 = 0.40,
            Difficulty01 = 0.20,
            OutputQuantity = 2,
        },
        new AlchemyRecipe
        {
            Id = "recipe-purify-halo",
            DisplayName = "Очистка ореола",
            Description = "Собрать свет из разреженного воздуха и тонкой материи, отбросив всё лишнее.",
            School = AlchemySchool.Purification,
            RuleId = "air-aether-halo",
            Ingredients = [new AlchemyIngredient(AlchemyElement.Air, 2), new AlchemyIngredient(AlchemyElement.Aether, 1)],
            CatalystId = "prism-array",
            MinTemperatureK = 600.0,
            MaxTemperatureK = 1_200.0,
            MinPressureKPa = 101.325,
            MinEnergy01 = 0.60,
            MinPurity01 = 0.80,
            Difficulty01 = 0.45,
            OutputQuantity = 1,
        },
        new AlchemyRecipe
        {
            Id = "recipe-decompose-wood",
            DisplayName = "Разложение волокна",
            Description = "Разобрать древесину до земли и пепла — самый честный способ переработки.",
            School = AlchemySchool.Decomposition,
            RuleId = "fire-wood-ash",
            Ingredients = [new AlchemyIngredient(AlchemyElement.Wood, 3), new AlchemyIngredient(AlchemyElement.Fire, 1)],
            MinTemperatureK = 500.0,
            MaxTemperatureK = 900.0,
            MinPressureKPa = 90.0,
            MinEnergy01 = 0.20,
            MinPurity01 = 0.30,
            Difficulty01 = 0.15,
            OutputQuantity = 3,
        },
        new AlchemyRecipe
        {
            Id = "recipe-transmute-void",
            DisplayName = "Трансмутация пустоты",
            Description = "Заставить свет и пустоту дать эхо времени. Опаснее, чем звучит, и звучит нехорошо.",
            School = AlchemySchool.Transmutation,
            RuleId = "light-void-echo",
            Ingredients = [new AlchemyIngredient(AlchemyElement.Light, 1), new AlchemyIngredient(AlchemyElement.Void, 2)],
            CatalystId = "void-lens",
            MinTemperatureK = 1_500.0,
            MaxTemperatureK = 3_000.0,
            MinPressureKPa = 200.0,
            MinEnergy01 = 0.95,
            MinPurity01 = 0.85,
            Difficulty01 = 0.85,
            OutputQuantity = 1,
            OutputRarityShift = 1,
        },
        new AlchemyRecipe
        {
            Id = "recipe-synthesize-ice",
            DisplayName = "Синтез инея",
            Description = "Сгустить холод из воздуха и воды: лёд, который помнит, что был облаком.",
            School = AlchemySchool.Synthesis,
            RuleId = "air-water-frost",
            Ingredients = [new AlchemyIngredient(AlchemyElement.Air, 2), new AlchemyIngredient(AlchemyElement.Water, 2)],
            MinTemperatureK = 120.0,
            MaxTemperatureK = 260.0,
            MinPressureKPa = 70.0,
            MinEnergy01 = 0.15,
            MinPurity01 = 0.50,
            Difficulty01 = 0.10,
            OutputQuantity = 3,
        },
        new AlchemyRecipe
        {
            Id = "recipe-transmute-metal",
            DisplayName = "Трансмутация руды",
            Description = "Переплавить землю с огнём в металл, пригодный для инструментов и плохих идей.",
            School = AlchemySchool.Transmutation,
            RuleId = "earth-fire-forge",
            Ingredients = [new AlchemyIngredient(AlchemyElement.Earth, 2), new AlchemyIngredient(AlchemyElement.Fire, 2)],
            MinTemperatureK = 1_200.0,
            MaxTemperatureK = 2_000.0,
            MinPressureKPa = 110.0,
            MinEnergy01 = 0.60,
            MinPurity01 = 0.60,
            Difficulty01 = 0.35,
            OutputQuantity = 2,
        },
        new AlchemyRecipe
        {
            Id = "recipe-purify-aether",
            DisplayName = "Очистка блика",
            Description = "Отделить от воды свет и получить эфир: дорого, мокро, но результат того стоит.",
            School = AlchemySchool.Purification,
            RuleId = "water-light-glow",
            Ingredients = [new AlchemyIngredient(AlchemyElement.Water, 3), new AlchemyIngredient(AlchemyElement.Light, 1)],
            CatalystId = "prism-array",
            MinTemperatureK = 400.0,
            MaxTemperatureK = 800.0,
            MinPressureKPa = 101.325,
            MinEnergy01 = 0.55,
            MinPurity01 = 0.75,
            Difficulty01 = 0.50,
            OutputQuantity = 1,
            OutputRarityShift = 1,
        },
        new AlchemyRecipe
        {
            Id = "recipe-resonance-time",
            DisplayName = "Резонанс времени",
            Description = "Сжечь пустоту в огне и поймать эхо. Лабораторию после опыта лучше проветрить и пересчитать.",
            School = AlchemySchool.Resonance,
            RuleId = "fire-void-glimpse",
            Ingredients = [new AlchemyIngredient(AlchemyElement.Fire, 2), new AlchemyIngredient(AlchemyElement.Void, 2)],
            CatalystId = "void-lens",
            MinTemperatureK = 2_500.0,
            MaxTemperatureK = 5_000.0,
            MinPressureKPa = 250.0,
            MinEnergy01 = 0.95,
            MinPurity01 = 0.85,
            Difficulty01 = 0.90,
            OutputQuantity = 1,
            OutputRarityShift = 2,
        },
        new AlchemyRecipe
        {
            Id = "recipe-decompose-air",
            DisplayName = "Разложение вспышкой",
            Description = "Разряд по воде даёт воздух и счёт за испорченное оборудование.",
            School = AlchemySchool.Decomposition,
            RuleId = "water-lightning-split",
            Ingredients =
            [
                new AlchemyIngredient(AlchemyElement.Water, 2),
                new AlchemyIngredient(AlchemyElement.Lightning, 1),
            ],
            CatalystId = "copper-coil",
            MinTemperatureK = 600.0,
            MaxTemperatureK = 1_200.0,
            MinPressureKPa = 101.325,
            MinEnergy01 = 0.70,
            MinPurity01 = 0.50,
            Difficulty01 = 0.40,
            OutputQuantity = 2,
        },
        new AlchemyRecipe
        {
            Id = "recipe-synthesis-spark",
            DisplayName = "Синтез искры",
            Description = "Соединить воздух с огнём в управляемый разряд. Управляемый — оптимистичное слово.",
            School = AlchemySchool.Synthesis,
            RuleId = "air-fire-spark",
            Ingredients = [new AlchemyIngredient(AlchemyElement.Air, 2), new AlchemyIngredient(AlchemyElement.Fire, 1)],
            CatalystId = "quartz-focus",
            MinTemperatureK = 800.0,
            MaxTemperatureK = 1_800.0,
            MinPressureKPa = 101.325,
            MinEnergy01 = 0.50,
            MinPurity01 = 0.55,
            Difficulty01 = 0.30,
            OutputQuantity = 1,
        },
    ];

    /// <summary>Все рецепты в фиксированном порядке каталога.</summary>
    public static IReadOnlyList<AlchemyRecipe> All => Recipes;

    /// <summary>Ищет рецепт по идентификатору (точное совпадение).</summary>
    /// <param name="id">Идентификатор рецепта.</param>
    /// <returns>Рецепт или <see langword="null"/>.</returns>
    public static AlchemyRecipe? FindById(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        for (int i = 0; i < Recipes.Length; i++)
        {
            if (string.Equals(Recipes[i].Id, id, StringComparison.Ordinal))
            {
                return Recipes[i];
            }
        }

        return null;
    }

    /// <summary>Возвращает рецепты выбранной школы в порядке каталога.</summary>
    /// <param name="school">Алхимическая школа.</param>
    public static IReadOnlyList<AlchemyRecipe> BySchool(AlchemySchool school)
    {
        var result = new List<AlchemyRecipe>();
        for (int i = 0; i < Recipes.Length; i++)
        {
            if (Recipes[i].School == school)
            {
                result.Add(Recipes[i]);
            }
        }

        return result;
    }
}