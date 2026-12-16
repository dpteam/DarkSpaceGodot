using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Inventory;

namespace DarkSpace.Core.Alchemy;

/// <summary>Эффект процедурного ресурса: вид и сила.</summary>
/// <param name="Kind">Вид эффекта.</param>
/// <param name="Magnitude01">Сила эффекта 0..1.</param>
/// <param name="Text">Короткое описание для UI.</param>
public sealed record AlchemyEffect(AlchemyEffectKind Kind, double Magnitude01, string Text);

/// <summary>
/// Процедурный алхимический ресурс, сгенерированный детерминированно от <c>(worldSeed, seed)</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ресурс не является настоящим химическим веществом: это игровой артефакт «рецепторного сценария»
/// (эссенции, соли, сплавы), который живёт поверх химии и не заменяет её. Поля
/// <see cref="CompatibleItemId"/>, <see cref="InventoryKind"/>, <see cref="UnitWeightKg"/> и
/// <see cref="StackLimit"/> — только данные совместимости для будущего крафта и инвентаря.
/// </para>
/// <para>
/// <see cref="Slug"/> — стабильный ASCII-идентификатор для сейва и сети; <see cref="Name"/> —
/// русское процедурное имя. Оба зависят только от сида, каталогов и версии контента.
/// </para>
/// </remarks>
public sealed record ProceduralResource
{
    /// <summary>Стабильный 64-битный идентификатор ресурса.</summary>
    public ulong Id { get; init; }

    /// <summary>Производный сид, из которого построены свойства.</summary>
    public ulong Seed { get; init; }

    /// <summary>Процедурное русское имя.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Стабильный машинный идентификатор (латиница, цифры, дефисы, нижний регистр).</summary>
    public string Slug { get; init; } = string.Empty;

    /// <summary>Стихии, входящие в состав ресурса (2–3 штуки).</summary>
    public IReadOnlyList<AlchemyElement> Elements { get; init; } = Array.Empty<AlchemyElement>();

    /// <summary>Стихия-результат сочетания первых двух стихий.</summary>
    public AlchemyElement ResultElement { get; init; }

    /// <summary>Алхимическая школа, к которой относится ресурс.</summary>
    public AlchemySchool School { get; init; }

    /// <summary>Редкость ресурса.</summary>
    public AlchemyRarity Rarity { get; init; }

    /// <summary>Агрегатное состояние.</summary>
    public AlchemyForm Form { get; init; }

    /// <summary>Теги свойств (объединение тегов стихий, школы и эффектов).</summary>
    public ElementTag Tags { get; init; }

    /// <summary>Эффекты ресурса (1–4 штуки).</summary>
    public IReadOnlyList<AlchemyEffect> Effects { get; init; } = Array.Empty<AlchemyEffect>();

    /// <summary>Базовая ценность единицы, кредиты.</summary>
    public double UnitValue { get; init; }

    /// <summary>Плотность, кг/м³.</summary>
    public double DensityKgPerM3 { get; init; }

    /// <summary>Стабильность 0..1: низкая означает риск побочных эффектов.</summary>
    public double Stability01 { get; init; }

    /// <summary>Потенция 0..1: сила эффектов и ценность.</summary>
    public double Potency01 { get; init; }

    /// <summary>Чистота 0..1.</summary>
    public double Purity01 { get; init; }

    /// <summary>Цвет ресурса в формате <c>#RRGGBB</c>.</summary>
    public string HexColor { get; init; } = "#FFFFFF";

    /// <summary>Происхождение ресурса.</summary>
    public AlchemyOrigin Origin { get; init; }

    /// <summary>Биом планеты (для происхождения «планета»/«биом»), иначе <see langword="null"/>.</summary>
    public PlanetType? Biome { get; init; }

    /// <summary>Лорное описание происхождения.</summary>
    public string OriginDetail { get; init; } = string.Empty;

    /// <summary>Идентификатор совместимого предмета инвентаря; 0 — прямого предмета нет.</summary>
    public int CompatibleItemId { get; init; }

    /// <summary>Категория инвентаря, к которой относится ресурс.</summary>
    public InventoryItemKind InventoryKind { get; init; } = InventoryItemKind.Resource;

    /// <summary>Оценка веса единицы, кг.</summary>
    public double UnitWeightKg { get; init; }

    /// <summary>Лимит стека в инвентаре.</summary>
    public int StackLimit { get; init; } = AlchemyLimits.DefaultStack;

    /// <summary>Лорное описание ресурса.</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>Первая (основная) стихия ресурса.</summary>
    public AlchemyElement PrimaryElement => Elements.Count > 0 ? Elements[0] : ResultElement;

    /// <summary>Вторая стихия ресурса.</summary>
    public AlchemyElement SecondaryElement => Elements.Count > 1 ? Elements[1] : ResultElement;

    /// <summary>Есть ли третья стихия.</summary>
    public bool HasTertiaryElement => Elements.Count > 2;

    /// <summary>Третья стихия или <see langword="null"/>.</summary>
    public AlchemyElement? TertiaryElement => Elements.Count > 2 ? Elements[2] : null;

    /// <summary>Возвращает суммарную силу эффекта заданного вида (0 — эффекта нет).</summary>
    /// <param name="kind">Вид эффекта.</param>
    public double EffectMagnitude(AlchemyEffectKind kind)
    {
        double sum = 0.0;
        for (int i = 0; i < Effects.Count; i++)
        {
            if (Effects[i].Kind == kind)
            {
                sum += Effects[i].Magnitude01;
            }
        }

        return Math.Clamp(sum, 0.0, 1.0);
    }

    /// <summary>Создаёт неизменяемый снимок ресурса для UI, сети и JSON.</summary>
    public AlchemyResourceSnapshot ToSnapshot()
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