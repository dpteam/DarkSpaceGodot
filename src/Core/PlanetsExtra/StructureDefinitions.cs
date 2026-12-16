using System.Collections.Generic;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.PlanetsExtra;

/// <summary>Описание процедурной структуры/руины из каталога.</summary>
/// <remarks>
/// Запись задаёт, на каких биомах (<see cref="PlanetType"/>) структура может появиться, типичные состояния,
/// опасности, лут, размеры и исследовательскую ценность. Конкретные значения экземпляра выбираются
/// детерминированно по сиду экземпляра.
/// </remarks>
public sealed record StructureDefinition
{
    /// <summary>Стабильный идентификатор (латиница, snake_case).</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>Отображаемое имя типа.</summary>
    public string DisplayName { get; init; } = string.Empty;

    /// <summary>Тип структуры.</summary>
    public StructureKind Kind { get; init; }

    /// <summary>Совместимые биомы (типы планет, на которых структура может появиться).</summary>
    public IReadOnlyList<PlanetType> CompatibleBiomes { get; init; } = [];

    /// <summary>Допустимые состояния.</summary>
    public IReadOnlyList<StructureCondition> Conditions { get; init; } = [];

    /// <summary>Базовые опасности структуры.</summary>
    public StructureHazard Hazards { get; init; }

    /// <summary>Тип лута.</summary>
    public StructureLootKind LootKind { get; init; }

    /// <summary>Минимальный радиус пятна застройки/зоны, м.</summary>
    public double MinFootprintMeters { get; init; }

    /// <summary>Максимальный радиус пятна застройки/зоны, м.</summary>
    public double MaxFootprintMeters { get; init; }

    /// <summary>Минимальная высота (или глубина) структуры, м.</summary>
    public double MinHeightMeters { get; init; }

    /// <summary>Максимальная высота (или глубина) структуры, м.</summary>
    public double MaxHeightMeters { get; init; }

    /// <summary>Минимальная исследовательская ценность (0..100).</summary>
    public int MinResearchValue { get; init; }

    /// <summary>Максимальная исследовательская ценность (0..100).</summary>
    public int MaxResearchValue { get; init; }

    /// <summary>Относительный вес при выборе среди совместимых типов.</summary>
    public int Weight { get; init; } = 1;

    /// <summary>Шаблоны имени; <c>{0}</c> заменяется процедурным обозначением.</summary>
    public IReadOnlyList<string> NamePatterns { get; init; } = [];

    /// <summary>Описания внешнего вида.</summary>
    public IReadOnlyList<string> Descriptions { get; init; } = [];

    /// <summary>Короткие локальные истории (что здесь произошло).</summary>
    public IReadOnlyList<string> Stories { get; init; } = [];
}