using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Inventory;

namespace DarkSpace.Core.Alchemy;

/// <summary>Сохраняемый эффект процедурного ресурса (DTO JSON).</summary>
public sealed class AlchemyEffectSave
{
    /// <summary>Вид эффекта.</summary>
    public AlchemyEffectKind Kind { get; set; }

    /// <summary>Сила эффекта 0..1.</summary>
    public double Magnitude01 { get; set; }

    /// <summary>Короткое описание.</summary>
    public string? Text { get; set; }
}

/// <summary>Сохраняемый процедурный ресурс (DTO JSON).</summary>
public sealed class AlchemyResourceSave
{
    /// <summary>Идентификатор в hex-виде (16 символов).</summary>
    public string? Id { get; set; }

    /// <summary>Сид в hex-виде (16 символов).</summary>
    public string? Seed { get; set; }

    /// <summary>Процедурное имя.</summary>
    public string? Name { get; set; }

    /// <summary>Машинный идентификатор.</summary>
    public string? Slug { get; set; }

    /// <summary>Идентификаторы стихий в порядке состава.</summary>
    public List<string>? Elements { get; set; }

    /// <summary>Стихия-результат сочетания.</summary>
    public string? ResultElement { get; set; }

    /// <summary>Алхимическая школа.</summary>
    public AlchemySchool School { get; set; }

    /// <summary>Редкость.</summary>
    public AlchemyRarity Rarity { get; set; }

    /// <summary>Агрегатное состояние.</summary>
    public AlchemyForm Form { get; set; }

    /// <summary>Битовая маска тегов.</summary>
    public int Tags { get; set; }

    /// <summary>Эффекты ресурса.</summary>
    public List<AlchemyEffectSave>? Effects { get; set; }

    /// <summary>Ценность единицы, кредиты.</summary>
    public double UnitValue { get; set; }

    /// <summary>Плотность, кг/м³.</summary>
    public double DensityKgPerM3 { get; set; }

    /// <summary>Стабильность 0..1.</summary>
    public double Stability01 { get; set; }

    /// <summary>Потенция 0..1.</summary>
    public double Potency01 { get; set; }

    /// <summary>Чистота 0..1.</summary>
    public double Purity01 { get; set; }

    /// <summary>Цвет <c>#RRGGBB</c>.</summary>
    public string? HexColor { get; set; }

    /// <summary>Происхождение.</summary>
    public AlchemyOrigin Origin { get; set; }

    /// <summary>Биом планеты или <see langword="null"/>.</summary>
    public PlanetType? Biome { get; set; }

    /// <summary>Лорное описание происхождения.</summary>
    public string? OriginDetail { get; set; }

    /// <summary>Совместимый предмет инвентаря; 0 — прямого предмета нет.</summary>
    public int CompatibleItemId { get; set; }

    /// <summary>Категория инвентаря.</summary>
    public InventoryItemKind InventoryKind { get; set; }

    /// <summary>Вес единицы, кг.</summary>
    public double UnitWeightKg { get; set; }

    /// <summary>Лимит стека.</summary>
    public int StackLimit { get; set; }

    /// <summary>Лорное описание.</summary>
    public string? Description { get; set; }
}

/// <summary>Сохраняемый стек ресурса (DTO JSON).</summary>
public sealed class AlchemyStackSave
{
    /// <summary>Машинный идентификатор ресурса.</summary>
    public string? Slug { get; set; }

    /// <summary>Количество единиц в стеке.</summary>
    public int Count { get; set; }
}

/// <summary>
/// Сохраняемое состояние алхимии (DTO JSON, схема модуля).
/// </summary>
/// <remarks>
/// Схема версионирована (<see cref="SchemaVersion"/>), а версии контента и правил входят в
/// корневой сид: при их изменении старые ресурсы перестают совпадать, и состояние нужно
/// мигрировать или отклонить. Списки ресурсов, стеков и рецептов отсортированы по строке,
/// поэтому JSON воспроизводим.
/// </remarks>
public sealed class AlchemySaveState
{
    /// <summary>Версия схемы модуля.</summary>
    public int SchemaVersion { get; set; }

    /// <summary>Версия контента каталогов.</summary>
    public int ContentVersion { get; set; }

    /// <summary>Версия правил генерации и опытов.</summary>
    public int RulesetVersion { get; set; }

    /// <summary>Известные процедурные ресурсы.</summary>
    public List<AlchemyResourceSave>? Resources { get; set; }

    /// <summary>Стеки ресурсов.</summary>
    public List<AlchemyStackSave>? Stacks { get; set; }

    /// <summary>Известные рецепты.</summary>
    public List<string>? KnownRecipes { get; set; }
}