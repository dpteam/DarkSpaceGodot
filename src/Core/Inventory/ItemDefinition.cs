using System.Collections.Generic;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Inventory;

/// <summary>Эффект использования расходника или съедобного ресурса.</summary>
/// <param name="Kind">Вид эффекта.</param>
/// <param name="Amount">Величина эффекта (единицы здоровья, секунды O2, единицы энергии, доза антирада).</param>
public sealed record ConsumableEffect(ConsumableEffectKind Kind, int Amount);

/// <summary>Статическое определение предмета в каталоге инвентаря и выживания.</summary>
/// <param name="Id">Стабильный целочисленный идентификатор (0–23 совместимы с <c>ItemCatalog</c>, новые — ≥ 24).</param>
/// <param name="Name">Название предмета.</param>
/// <param name="Kind">Категория предмета.</param>
/// <param name="Rarity">Редкость.</param>
/// <param name="WeightKg">Вес одной единицы (кг); у подарочной коробки — вес упаковки.</param>
/// <param name="StackMax">Максимальное количество в одном стаке (1..50).</param>
/// <param name="BaseValue">Базовая стоимость в кредитах.</param>
/// <param name="Tier">Тир инструмента/оружия (у остальных <see cref="ToolTier.None"/>).</param>
/// <param name="ToolModes">Доступные режимы мультитула; пустой список для остальных предметов.</param>
/// <param name="Consumable">Эффект использования или <see langword="null"/>.</param>
/// <param name="Giftable">Можно ли упаковать предмет в подарочную коробку.</param>
/// <param name="MaxEnergy">Максимальная энергия инструмента (0 — не используется).</param>
/// <param name="Effect">Краткое описание эффекта.</param>
/// <param name="Description">Описание с элементами чёрного юмора.</param>
public sealed record ItemDef(
    int Id,
    string Name,
    InventoryItemKind Kind,
    ItemRarity Rarity,
    double WeightKg,
    int StackMax,
    double BaseValue,
    ToolTier Tier,
    IReadOnlyList<ToolMode> ToolModes,
    ConsumableEffect? Consumable,
    bool Giftable,
    int MaxEnergy,
    string Effect,
    string Description)
{
    /// <summary>Является ли предмет мультитулом.</summary>
    public bool IsMultitool => Kind == InventoryItemKind.Multitool;

    /// <summary>Является ли предмет квестовым (нельзя выбросить/подарить/упаковать).</summary>
    public bool IsQuestItem => Kind == InventoryItemKind.QuestItem;

    /// <summary>Проверяет, поддерживает ли мультитул указанный режим.</summary>
    /// <param name="mode">Проверяемый режим.</param>
    public bool SupportsToolMode(ToolMode mode)
    {
        for (int i = 0; i < ToolModes.Count; i++)
        {
            if (ToolModes[i] == mode)
            {
                return true;
            }
        }

        return false;
    }
}
