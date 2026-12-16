using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Alchemy;

/// <summary>Ингредиент алхимического рецепта: стихия и её количество.</summary>
/// <param name="Element">Стихия-реагент.</param>
/// <param name="Count">Количество единиц на один опыт (больше нуля).</param>
public sealed record AlchemyIngredient(AlchemyElement Element, int Count);

/// <summary>
/// Алхимический рецепт: именованная операция над стихиями с расходом, условиями и сложностью.
/// </summary>
/// <remarks>
/// Рецепт ссылается на правило <see cref="RuleId"/> и может ужесточать его условия. Значения
/// <see langword="null"/> означают «взять из правила»: так каталог не дублирует температуры и
/// давления. <see cref="Difficulty01"/> уменьшает шанс успеха, но не отменяет правило.
/// </remarks>
public sealed record AlchemyRecipe
{
    /// <summary>Стабильный строковый идентификатор рецепта.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>Русское название рецепта.</summary>
    public string DisplayName { get; init; } = string.Empty;

    /// <summary>Короткое лорное описание операции.</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>Алхимическая школа рецепта.</summary>
    public AlchemySchool School { get; init; }

    /// <summary>Идентификатор базового правила из <see cref="AlchemyRuleCatalog"/>.</summary>
    public string RuleId { get; init; } = string.Empty;

    /// <summary>Ингредиенты рецепта (стихии и количества).</summary>
    public IReadOnlyList<AlchemyIngredient> Ingredients { get; init; } = Array.Empty<AlchemyIngredient>();

    /// <summary>Катализатор рецепта; <see langword="null"/> — наследовать катализатор правила.</summary>
    public string? CatalystId { get; init; }

    /// <summary>Минимальная температура, К; <see langword="null"/> — из правила.</summary>
    public double? MinTemperatureK { get; init; }

    /// <summary>Максимальная температура, К; <see langword="null"/> — из правила.</summary>
    public double? MaxTemperatureK { get; init; }

    /// <summary>Минимальное давление, кПа; <see langword="null"/> — из правила.</summary>
    public double? MinPressureKPa { get; init; }

    /// <summary>Минимальная энергия 0..1; <see langword="null"/> — из правила.</summary>
    public double? MinEnergy01 { get; init; }

    /// <summary>Минимальная чистота 0..1; <see langword="null"/> — из правила.</summary>
    public double? MinPurity01 { get; init; }

    /// <summary>Сложность рецепта 0..1.</summary>
    public double Difficulty01 { get; init; }

    /// <summary>Количество единиц результата при полном успехе.</summary>
    public int OutputQuantity { get; init; } = 1;

    /// <summary>Дополнительный сдвиг редкости результата.</summary>
    public int OutputRarityShift { get; init; }
}