using System.Collections.Generic;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.PlanetsExtra;

/// <summary>Описание архетипа планеты-сироты из каталога.</summary>
/// <remarks>
/// Архетип определяет биом (совместимый с <see cref="PlanetType"/>), атмосферу, набор опасностей
/// и диапазоны физических величин. Конкретные значения экземпляра выбираются детерминированно
/// в этих диапазонах по сиду экземпляра.
/// </remarks>
public sealed record PlanemoDefinition
{
    /// <summary>Стабильный идентификатор архетипа (латиница, snake_case).</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>Отображаемое имя архетипа.</summary>
    public string DisplayName { get; init; } = string.Empty;

    /// <summary>Редкость архетипа.</summary>
    public PlanemoRarity Rarity { get; init; }

    /// <summary>Биом для посадки и лута (совместим с <see cref="PlanetType"/>).</summary>
    public PlanetType Biome { get; init; }

    /// <summary>Тип атмосферы.</summary>
    public PlanemoAtmosphereKind Atmosphere { get; init; }

    /// <summary>Базовые опасности архетипа.</summary>
    public PlanemoHazard Hazards { get; init; }

    /// <summary>Минимальный радиус, км.</summary>
    public double MinRadiusKm { get; init; }

    /// <summary>Максимальный радиус, км.</summary>
    public double MaxRadiusKm { get; init; }

    /// <summary>Минимальная температура поверхности, K.</summary>
    public double MinTemperatureKelvin { get; init; }

    /// <summary>Максимальная температура поверхности, K.</summary>
    public double MaxTemperatureKelvin { get; init; }

    /// <summary>Минимальная поверхностная гравитация, g.</summary>
    public double MinGravityG { get; init; }

    /// <summary>Максимальная поверхностная гравитация, g.</summary>
    public double MaxGravityG { get; init; }

    /// <summary>Есть ли остаточное тепло (молодое тело или распад ядра).</summary>
    public bool HasResidualHeat { get; init; }

    /// <summary>Можно ли садиться на поверхность (у субкоричневого карлика поверхности нет).</summary>
    public bool IsLandable { get; init; }

    /// <summary>Допустим ли архетип на окраине звёздной системы.</summary>
    public bool AllowsOutskirts { get; init; }

    /// <summary>Допустим ли архетип в межзвёздном дрейфе.</summary>
    public bool AllowsInterstellar { get; init; }

    /// <summary>Шаблоны имени; <c>{0}</c> заменяется процедурным обозначением.</summary>
    public IReadOnlyList<string> NamePatterns { get; init; } = [];

    /// <summary>Лорные описания экземпляра.</summary>
    public IReadOnlyList<string> Descriptions { get; init; } = [];
}

/// <summary>Описание награды (или пустышки) с планеты-сироты.</summary>
public sealed record PlanemoRewardDefinition
{
    /// <summary>Стабильный идентификатор записи каталога.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>Тип награды; <see cref="PlanemoRewardKind.None"/> для пустышки.</summary>
    public PlanemoRewardKind Kind { get; init; }

    /// <summary>Относительный вес при выборе.</summary>
    public int Weight { get; init; }

    /// <summary>Минимальная редкость планеты, при которой запись доступна.</summary>
    public PlanemoRarity MinRarity { get; init; }

    /// <summary>Минимальное количество единиц лута (0 для пустышки).</summary>
    public int MinQuantity { get; init; }

    /// <summary>Максимальное количество единиц лута (0 для пустышки).</summary>
    public int MaxQuantity { get; init; }

    /// <summary>Идентификатор предмета из <c>ItemDefs</c>; 0 — прямого предмета нет.</summary>
    public int LootItemId { get; init; }

    /// <summary>Дополнительные опасности, которые пустышка/ловушка навязывает планете.</summary>
    public PlanemoHazard AddedHazards { get; init; }

    /// <summary>Шаблоны текста награды; <c>{0}</c> заменяется именем планеты.</summary>
    public IReadOnlyList<string> TextPatterns { get; init; } = [];
}