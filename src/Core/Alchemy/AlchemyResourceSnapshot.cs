using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Inventory;

namespace DarkSpace.Core.Alchemy;

/// <summary>
/// Неизменяемый снимок процедурного ресурса для отображения, сети и будущего сейва.
/// </summary>
/// <remarks>
/// Снимок содержит те же данные, что <see cref="ProceduralResource"/>: он пригоден для JSON,
/// сравнения версий и передачи между клиентом и сервером. JSON-схема и строгая проверка живут
/// в <see cref="AlchemyJson"/>; снимок от неё не зависит.
/// </remarks>
public sealed record AlchemyResourceSnapshot
{
    /// <summary>Стабильный 64-битный идентификатор ресурса.</summary>
    public ulong Id { get; init; }

    /// <summary>Производный сид ресурса.</summary>
    public ulong Seed { get; init; }

    /// <summary>Процедурное русское имя.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Стабильный машинный идентификатор.</summary>
    public string Slug { get; init; } = string.Empty;

    /// <summary>Стихии состава.</summary>
    public IReadOnlyList<AlchemyElement> Elements { get; init; } = Array.Empty<AlchemyElement>();

    /// <summary>Стихия-результат сочетания.</summary>
    public AlchemyElement ResultElement { get; init; }

    /// <summary>Алхимическая школа.</summary>
    public AlchemySchool School { get; init; }

    /// <summary>Редкость.</summary>
    public AlchemyRarity Rarity { get; init; }

    /// <summary>Агрегатное состояние.</summary>
    public AlchemyForm Form { get; init; }

    /// <summary>Теги свойств.</summary>
    public ElementTag Tags { get; init; }

    /// <summary>Эффекты ресурса.</summary>
    public IReadOnlyList<AlchemyEffect> Effects { get; init; } = Array.Empty<AlchemyEffect>();

    /// <summary>Ценность единицы, кредиты.</summary>
    public double UnitValue { get; init; }

    /// <summary>Плотность, кг/м³.</summary>
    public double DensityKgPerM3 { get; init; }

    /// <summary>Стабильность 0..1.</summary>
    public double Stability01 { get; init; }

    /// <summary>Потенция 0..1.</summary>
    public double Potency01 { get; init; }

    /// <summary>Чистота 0..1.</summary>
    public double Purity01 { get; init; }

    /// <summary>Цвет <c>#RRGGBB</c>.</summary>
    public string HexColor { get; init; } = "#FFFFFF";

    /// <summary>Происхождение.</summary>
    public AlchemyOrigin Origin { get; init; }

    /// <summary>Биом планеты или <see langword="null"/>.</summary>
    public PlanetType? Biome { get; init; }

    /// <summary>Лорное описание происхождения.</summary>
    public string OriginDetail { get; init; } = string.Empty;

    /// <summary>Совместимый предмет инвентаря; 0 — прямого предмета нет.</summary>
    public int CompatibleItemId { get; init; }

    /// <summary>Категория инвентаря.</summary>
    public InventoryItemKind InventoryKind { get; init; } = InventoryItemKind.Resource;

    /// <summary>Вес единицы, кг.</summary>
    public double UnitWeightKg { get; init; }

    /// <summary>Лимит стека.</summary>
    public int StackLimit { get; init; } = AlchemyLimits.DefaultStack;

    /// <summary>Лорное описание.</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>Создаёт снимок из ресурса.</summary>
    /// <param name="resource">Процедурный ресурс.</param>
    /// <exception cref="ArgumentNullException">Ресурс равен <see langword="null"/>.</exception>
    public static AlchemyResourceSnapshot FromResource(ProceduralResource resource)
    {
        ArgumentNullException.ThrowIfNull(resource);
        return resource.ToSnapshot();
    }

    /// <summary>Восстанавливает ресурс из снимка.</summary>
    public ProceduralResource ToResource()
        => new()
        {
            Id = Id,
            Seed = Seed,
            Name = Name,
            Slug = Slug,
            Elements = Elements,
            ResultElement = ResultElement,
            School = School,
            Rarity = Rarity,
            Form = Form,
            Tags = Tags,
            Effects = Effects,
            UnitValue = UnitValue,
            DensityKgPerM3 = DensityKgPerM3,
            Stability01 = Stability01,
            Potency01 = Potency01,
            Purity01 = Purity01,
            HexColor = HexColor,
            Origin = Origin,
            Biome = Biome,
            OriginDetail = OriginDetail,
            CompatibleItemId = CompatibleItemId,
            InventoryKind = InventoryKind,
            UnitWeightKg = UnitWeightKg,
            StackLimit = StackLimit,
            Description = Description,
        };
}