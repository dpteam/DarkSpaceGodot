using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Inventory;

namespace DarkSpace.Core.Gifting;

/// <summary>
/// Предмет-подарок с ценностью, качеством и свежестью.
/// </summary>
/// <remarks>
/// <para>
/// Создаётся из каталога предметов (<see cref="ItemDefs"/>) через <see cref="FromItemDef"/>/<see cref="TryFromItemDef"/>
/// либо напрямую через <see cref="Custom"/> для процедурных предметов (украшения, книги, игрушки, странные вещи),
/// которых пока нет в инвентаре. Запись неизменяемая: клампы выполняет <see cref="Clamped"/>.
/// </para>
/// <para>
/// Эффективная ценность учитывает количество, качество (0.4…1.0) и свежесть (0.35…1.0 для скоропортящихся
/// категорий). Формула чистая и детерминированная, без культуры и системных часов.
/// </para>
/// </remarks>
public sealed record GiftItem
{
    /// <summary>Максимальная базовая ценность подарка, кредиты.</summary>
    public const int MaxBaseValueCredits = 10_000_000;

    /// <summary>Максимальное количество единиц в одном подарке.</summary>
    public const int MaxQuantity = 999;

    /// <summary>Идентификатор предмета в <see cref="ItemDefs"/>; 0 — процедурный предмет вне каталога инвентаря.</summary>
    public int ItemId { get; init; }

    /// <summary>Название подарка.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Описание подарка.</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>Категория подарка.</summary>
    public GiftCategory Category { get; init; }

    /// <summary>Редкость подарка.</summary>
    public ItemRarity Rarity { get; init; }

    /// <summary>Базовая ценность одной единицы, кредиты.</summary>
    public int BaseValueCredits { get; init; } = 1;

    /// <summary>Качество 0…1000 промилле (500 — обычное).</summary>
    public int QualityPermille { get; init; } = 600;

    /// <summary>Свежесть 0…1000 промилле (1000 — свежее; для нескоропортящихся не влияет).</summary>
    public int FreshnessPermille { get; init; } = 1000;

    /// <summary>Количество единиц, 1…<see cref="MaxQuantity"/>.</summary>
    public int Quantity { get; init; } = 1;

    /// <summary>Портится ли категория со временем.</summary>
    public bool IsPerishable => GiftCatalog.IsPerishableCategory(Category);

    /// <summary>Качество в долях 0…1.</summary>
    public double Quality01 => Math.Clamp(QualityPermille, 0, 1000) / 1000.0;

    /// <summary>Свежесть в долях 0…1.</summary>
    public double Freshness01 => Math.Clamp(FreshnessPermille, 0, 1000) / 1000.0;

    /// <summary>Эффективная ценность с учётом количества, качества и свежести, кредиты.</summary>
    public int EffectiveValueCredits
    {
        get
        {
            int quantity = Math.Clamp(Quantity, 0, MaxQuantity);
            int baseValue = Math.Clamp(BaseValueCredits, 0, MaxBaseValueCredits);
            double qualityFactor = 0.4 + (0.6 * Quality01);
            double freshnessFactor = IsPerishable ? 0.35 + (0.65 * Freshness01) : 1.0;
            double raw = baseValue * quantity * qualityFactor * freshnessFactor;
            if (!double.IsFinite(raw) || raw <= 0)
            {
                return 0;
            }

            double rounded = Math.Round(raw, MidpointRounding.AwayFromZero);
            if (rounded >= int.MaxValue)
            {
                return int.MaxValue;
            }

            return (int)rounded;
        }
    }

    /// <summary>Возвращает копию с прижатыми к допустимым пределам полями.</summary>
    public GiftItem Clamped()
    {
        return this with
        {
            Name = NormalizeText(Name, 120),
            Description = NormalizeText(Description, 400),
            BaseValueCredits = Math.Clamp(BaseValueCredits, 0, MaxBaseValueCredits),
            QualityPermille = Math.Clamp(QualityPermille, 0, 1000),
            FreshnessPermille = Math.Clamp(FreshnessPermille, 0, 1000),
            Quantity = Math.Clamp(Quantity, 0, MaxQuantity),
            ItemId = NormalizeItemId(ItemId),
            Category = Enum.IsDefined(Category) ? Category : GiftCategory.Resources,
            Rarity = Enum.IsDefined(Rarity) ? Rarity : ItemRarity.Common,
        };
    }

    /// <summary>
    /// Создаёт подарок из предмета инвентаря; бросает исключение, если предмет неизвестен или не дарится.
    /// </summary>
    /// <param name="itemId">Идентификатор предмета в <see cref="ItemDefs"/>.</param>
    /// <param name="qualityPermille">Качество 0…1000.</param>
    /// <param name="freshnessPermille">Свежесть 0…1000.</param>
    /// <param name="quantity">Количество единиц.</param>
    /// <param name="customName">Необязательное своё название.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если предмета нет или он не дарится.</exception>
    public static GiftItem FromItemDef(
        int itemId,
        int qualityPermille = 600,
        int freshnessPermille = 1000,
        int quantity = 1,
        string? customName = null)
    {
        if (!TryFromItemDef(itemId, out GiftItem? item, qualityPermille, freshnessPermille, quantity, customName)
            || item is null)
        {
            throw new ArgumentOutOfRangeException(
                nameof(itemId),
                itemId,
                "Предмет не найден в каталоге инвентаря или не может быть подарком.");
        }

        return item;
    }

    /// <summary>Пытается создать подарок из предмета инвентаря без исключения.</summary>
    /// <param name="itemId">Идентификатор предмета в <see cref="ItemDefs"/>.</param>
    /// <param name="item">Созданный подарок или <see langword="null"/>.</param>
    /// <param name="qualityPermille">Качество 0…1000.</param>
    /// <param name="freshnessPermille">Свежесть 0…1000.</param>
    /// <param name="quantity">Количество единиц.</param>
    /// <param name="customName">Необязательное своё название.</param>
    /// <returns><see langword="true"/>, если предмет существует и его можно подарить.</returns>
    public static bool TryFromItemDef(
        int itemId,
        out GiftItem? item,
        int qualityPermille = 600,
        int freshnessPermille = 1000,
        int quantity = 1,
        string? customName = null)
    {
        item = null;
        if (!ItemDefs.TryGet(itemId, out ItemDef? definition) || definition is null)
        {
            return false;
        }

        if (!GiftCatalog.IsGiftableItem(itemId))
        {
            return false;
        }

        int baseValue = (int)Math.Round(
            Math.Clamp(definition.BaseValue, 1.0, MaxBaseValueCredits),
            MidpointRounding.AwayFromZero);
        string name = string.IsNullOrWhiteSpace(customName) ? definition.Name : customName;
        item = new GiftItem
        {
            ItemId = itemId,
            Name = NormalizeText(name, 120),
            Description = NormalizeText(definition.Description, 400),
            Category = GiftCatalog.CategorizeItem(itemId),
            Rarity = definition.Rarity,
            BaseValueCredits = Math.Clamp(baseValue, 1, MaxBaseValueCredits),
            QualityPermille = Math.Clamp(qualityPermille, 0, 1000),
            FreshnessPermille = Math.Clamp(freshnessPermille, 0, 1000),
            Quantity = Math.Clamp(quantity, 0, MaxQuantity),
        };
        return true;
    }

    /// <summary>Создаёт процедурный подарок вне каталога инвентаря.</summary>
    /// <param name="name">Название подарка.</param>
    /// <param name="category">Категория подарка.</param>
    /// <param name="baseValueCredits">Базовая ценность, кредиты.</param>
    /// <param name="qualityPermille">Качество 0…1000.</param>
    /// <param name="freshnessPermille">Свежесть 0…1000.</param>
    /// <param name="quantity">Количество единиц.</param>
    /// <param name="rarity">Редкость.</param>
    /// <param name="description">Описание.</param>
    /// <param name="itemId">Необязательный идентификатор предмета в <see cref="ItemDefs"/>.</param>
    public static GiftItem Custom(
        string name,
        GiftCategory category,
        int baseValueCredits,
        int qualityPermille = 600,
        int freshnessPermille = 1000,
        int quantity = 1,
        ItemRarity rarity = ItemRarity.Common,
        string? description = null,
        int itemId = 0)
    {
        return new GiftItem
        {
            ItemId = NormalizeItemId(itemId),
            Name = NormalizeText(name, 120),
            Description = NormalizeText(description ?? string.Empty, 400),
            Category = Enum.IsDefined(category) ? category : GiftCategory.Resources,
            Rarity = Enum.IsDefined(rarity) ? rarity : ItemRarity.Common,
            BaseValueCredits = Math.Clamp(baseValueCredits, 0, MaxBaseValueCredits),
            QualityPermille = Math.Clamp(qualityPermille, 0, 1000),
            FreshnessPermille = Math.Clamp(freshnessPermille, 0, 1000),
            Quantity = Math.Clamp(quantity, 0, MaxQuantity),
        };
    }

    internal static string NormalizeText(string? text, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        string trimmed = text.Trim();
        if (trimmed.Length <= maxLength)
        {
            return trimmed;
        }

        return trimmed.Substring(0, maxLength);
    }

    internal static int NormalizeItemId(int itemId)
    {
        if (itemId <= 0)
        {
            return 0;
        }

        return ItemDefs.TryGet(itemId, out _) ? itemId : 0;
    }
}
