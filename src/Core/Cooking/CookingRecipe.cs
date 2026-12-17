using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Cooking;

/// <summary>Требование рецепта к ингредиентам.</summary>
/// <param name="Category">Нужная категория.</param>
/// <param name="MinQuantity">Минимальное суммарное количество.</param>
/// <param name="RequiredTag">Обязательный тег (по умолчанию нет).</param>
public sealed record CookingRequirement(
    IngredientCategory Category,
    int MinQuantity,
    IngredientTag RequiredTag = IngredientTag.None)
{
    /// <summary>Подходит ли ингредиент под требование.</summary>
    /// <param name="definition">Определение ингредиента.</param>
    public bool Matches(IngredientDefinition? definition)
    {
        if (definition is null || definition.Category != Category)
        {
            return false;
        }

        return RequiredTag == IngredientTag.None || (definition.Tags & RequiredTag) == RequiredTag;
    }
}

/// <summary>
/// Рецепт приготовления: требования, станция, навык, инструмент, время, топливо и профили качества.
/// </summary>
/// <remarks>
/// Рецепт — чистые данные. <see cref="Stations"/> задаёт допустимые кухни, <see cref="RequiredToolId"/>
/// — обязательный инструмент (например, <c>pressure-canner</c>), а <see cref="FuelUnits"/> — расход
/// топлива. <see cref="PoisonRisk01"/> повышает шанс отравления даже у нормального блюда.
/// </remarks>
public sealed record CookingRecipe
{
    /// <summary>Стабильный идентификатор рецепта.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>Базовое русское название.</summary>
    public string DisplayName { get; init; } = string.Empty;

    /// <summary>Лорное описание.</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>Тип блюда.</summary>
    public CookingCategory Category { get; init; }

    /// <summary>Допустимые станции (битовая маска).</summary>
    public CookingStation Stations { get; init; }

    /// <summary>Минимальный уровень кулинарии 1..10.</summary>
    public int MinCookingSkill { get; init; } = 1;

    /// <summary>Обязательный инструмент или <see langword="null"/>.</summary>
    public string? RequiredToolId { get; init; }

    /// <summary>Базовое время приготовления, секунды.</summary>
    public double BaseTimeSeconds { get; init; } = 60.0;

    /// <summary>Расход топлива, единицы.</summary>
    public double FuelUnits { get; init; }

    /// <summary>Сложность рецепта 0..1.</summary>
    public double Difficulty01 { get; init; }

    /// <summary>Количество порций на выходе.</summary>
    public int OutputQuantity { get; init; } = 1;

    /// <summary>Идентификатор предмета инвентаря для готового блюда.</summary>
    public int OutputItemId { get; init; }

    /// <summary>Базовая цена порции, кредиты.</summary>
    public double BaseValueCredits { get; init; }

    /// <summary>Срок хранения готового блюда в кладовой, часы.</summary>
    public double ShelfLifeHours { get; init; } = 24.0;

    /// <summary>Можно ли законсервировать блюдо.</summary>
    public bool CanPreserve { get; init; }

    /// <summary>Дополнительный риск отравления 0..1.</summary>
    public double PoisonRisk01 { get; init; }

    /// <summary>Требования к ингредиентам.</summary>
    public IReadOnlyList<CookingRequirement> Requirements { get; init; } = Array.Empty<CookingRequirement>();

    /// <summary>Профили качества.</summary>
    public CookingQualityProfiles QualityProfiles { get; init; } = EmptyProfiles;

    /// <summary>Проверяет, допускает ли рецепт станцию.</summary>
    /// <param name="station">Станция.</param>
    public bool AllowsStation(CookingStation station)
        => station != CookingStation.None && (Stations & station) != 0;

    /// <summary>Возвращает профиль качества.</summary>
    /// <param name="quality">Качество.</param>
    public CookingQualityProfile ProfileFor(CookingQuality quality) => QualityProfiles.For(quality);

    private static readonly CookingQualityProfiles EmptyProfiles = new(
        new CookingQualityProfile("Блюдо", "Пусто.", Array.Empty<CookingEffect>()),
        new CookingQualityProfile("Блюдо", "Пусто.", Array.Empty<CookingEffect>()),
        new CookingQualityProfile("Срань", "Пусто.", Array.Empty<CookingEffect>()));
}