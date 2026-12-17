using System;
using System.Collections.Generic;
using DarkSpace.Core.Inventory;

namespace DarkSpace.Core.Cooking;

/// <summary>Определение ингредиента: категория, свежесть, риск отравления и ценность.</summary>
/// <param name="Id">Стабильный идентификатор.</param>
/// <param name="DisplayName">Русское название.</param>
/// <param name="Category">Категория.</param>
/// <param name="ItemId">Идентификатор предмета инвентаря.</param>
/// <param name="BaseQuality01">Базовое качество 0..1.</param>
/// <param name="ShelfLifeHours">Срок хранения в обычной кладовой, часы.</param>
/// <param name="PoisonRisk01">Риск отравления 0..1.</param>
/// <param name="Nutrition">Питательность 0..100.</param>
/// <param name="Tags">Теги ингредиента.</param>
/// <param name="UnitValueCredits">Ценность единицы, кредиты.</param>
/// <param name="FlavorText">Лорная шутка.</param>
public sealed record IngredientDefinition(
    string Id,
    string DisplayName,
    IngredientCategory Category,
    int ItemId,
    double BaseQuality01,
    double ShelfLifeHours,
    double PoisonRisk01,
    int Nutrition,
    IngredientTag Tags,
    double UnitValueCredits,
    string FlavorText)
{
    /// <summary>Ядовит ли ингредиент по тегу или риску.</summary>
    public bool IsPoisonous => (Tags & IngredientTag.Poisonous) != 0 || PoisonRisk01 >= 0.5;

    /// <summary>Можно ли есть ингредиент без обработки.</summary>
    public bool IsEdible => (Tags & IngredientTag.Edible) != 0 && !IsPoisonous;
}

/// <summary>Конкретная порция ингредиента в сессии готовки.</summary>
/// <param name="IngredientId">Идентификатор ингредиента.</param>
/// <param name="Quantity">Количество единиц (больше нуля).</param>
/// <param name="Freshness01">Свежесть 0..1.</param>
/// <param name="Quality01">Качество 0..1.</param>
public sealed record CookingIngredient(string IngredientId, int Quantity, double Freshness01, double Quality01)
{
    /// <summary>Порог, ниже которого ингредиент считается испорченным.</summary>
    public const double SpoiledFreshness01 = 0.10;

    /// <summary>Испорчен ли ингредиент.</summary>
    public bool IsSpoiled => !double.IsFinite(Freshness01) || Freshness01 <= SpoiledFreshness01;

    /// <summary>Эффективное качество с учётом свежести (0..1).</summary>
    public double EffectiveQuality01
    {
        get
        {
            double quality = double.IsFinite(Quality01) ? Math.Clamp(Quality01, 0.0, 1.0) : 0.0;
            double freshness = double.IsFinite(Freshness01) ? Math.Clamp(Freshness01, 0.0, 1.0) : 0.0;
            return Math.Clamp(quality * (0.5 + (0.5 * freshness)), 0.0, 1.0);
        }
    }

    /// <summary>Проверяет корректность порции.</summary>
    public bool IsValid => !string.IsNullOrWhiteSpace(IngredientId) && Quantity > 0;

    /// <summary>Создаёт копию с другим количеством.</summary>
    /// <param name="quantity">Новое количество.</param>
    public CookingIngredient WithQuantity(int quantity)
        => this with { Quantity = Math.Max(0, quantity) };

    /// <summary>Создаёт копию с другой свежестью (кламп 0..1).</summary>
    /// <param name="freshness01">Новая свежесть.</param>
    public CookingIngredient WithFreshness(double freshness01)
        => this with
        {
            Freshness01 = double.IsFinite(freshness01) ? Math.Clamp(freshness01, 0.0, 1.0) : 0.0,
        };

    /// <summary>
    /// Уменьшает свежесть за время хранения с учётом места.
    /// </summary>
    /// <param name="hours">Прошедшие часы (отрицательные игнорируются).</param>
    /// <param name="storage">Место хранения.</param>
    /// <remarks>
    /// Потеря свежести = <c>часы / (срок хранения · множитель места)</c>. Неизвестный
    /// ингредиент считается имеющим срок 24 часа. Метод детерминирован и не использует часы системы.
    /// </remarks>
    public CookingIngredient AdvanceHours(double hours, StorageKind storage)
    {
        if (!double.IsFinite(hours) || hours <= 0.0)
        {
            return this;
        }

        IngredientDefinition? definition = CookingIngredientCatalog.Find(IngredientId);
        double shelfLife = definition?.ShelfLifeHours ?? 24.0;
        double multiplier = CookingIngredientCatalog.StorageMultiplier(storage);
        double loss = hours / Math.Max(1.0, shelfLife * multiplier);
        return WithFreshness(Freshness01 - loss);
    }
}

/// <summary>
/// Детерминированный каталог ингредиентов Phase 0 (18 наименований, фиксированный порядок).
/// </summary>
/// <remarks>
/// Ингредиенты ссылаются на предметы инвентаря, но не меняют его. Срок хранения задан для
/// обычной кладовой; холодильник и морозильник продлевают его множителем.
/// </remarks>
public static class CookingIngredientCatalog
{
    /// <summary>Версия каталога ингредиентов.</summary>
    public const int ContentVersion = 1;

    private static readonly IngredientDefinition[] Definitions =
    [
        new("ingredient-berry", "Кислая ягода", IngredientCategory.Plant, ItemDefs.PlantsId,
            0.55, 72.0, 0.02, 3, IngredientTag.Edible | IngredientTag.Sweet, 4.0,
            "На вкус как надежда, которая немного забродила."),
        new("ingredient-root", "Печёный корень", IngredientCategory.Plant, ItemDefs.PlantsId,
            0.50, 120.0, 0.00, 4, IngredientTag.Raw | IngredientTag.Edible, 3.0,
            "Твёрдый, честный и абсолютно не желает быть съеденным."),
        new("ingredient-grain", "Зерно", IngredientCategory.Grain, ItemDefs.PlantFoodId,
            0.60, 240.0, 0.00, 5, IngredientTag.Raw | IngredientTag.Edible, 5.0,
            "Основа цивилизации. В космосе — основа подозрительной каши."),
        new("ingredient-mushroom", "Тёмный гриб", IngredientCategory.Mushroom, ItemDefs.PlantsId,
            0.45, 48.0, 0.10, 3, IngredientTag.Raw | IngredientTag.Edible, 4.0,
            "Растёт там, где темно. Возможно, поэтому он такой задумчивый."),
        new("ingredient-meat", "Мясо", IngredientCategory.Meat, ItemDefs.PlantFoodId,
            0.65, 36.0, 0.03, 8, IngredientTag.Raw, 12.0,
            "Сначала было существом с планами. Теперь у него планы на ужин."),
        new("ingredient-fish", "Рыба", IngredientCategory.Fish, ItemDefs.PlantFoodId,
            0.60, 30.0, 0.04, 7, IngredientTag.Raw, 10.0,
            "Смотрит на вас даже после того, как её поймали."),
        new("ingredient-spice", "Жгучая специя", IngredientCategory.Spice, ItemDefs.SaltId,
            0.70, 720.0, 0.00, 0, IngredientTag.Spicy | IngredientTag.Edible, 8.0,
            "Добавляет вкус и уверенность, что вы умеете готовить."),
        new("ingredient-salt", "Соль", IngredientCategory.Spice, ItemDefs.SaltId,
            0.80, 2_000.0, 0.00, 0, IngredientTag.Salty | IngredientTag.Edible, 6.0,
            "Единственный минерал, который умеет извиняться за пересол."),
        new("ingredient-water", "Вода", IngredientCategory.Water, ItemDefs.WaterId,
            0.90, 24.0, 0.00, 1, IngredientTag.Edible, 2.0,
            "Мокрая, скучная и абсолютно необходимая. Как отчётность."),
        new("ingredient-ice", "Лёд", IngredientCategory.Ice, ItemDefs.IceId,
            0.85, 48.0, 0.00, 0, IngredientTag.Frozen | IngredientTag.Edible, 2.0,
            "Застывшая вода с амбициями."),
        new("ingredient-leftovers", "Вчерашние излишки", IngredientCategory.Leftover, ItemDefs.PlantFoodId,
            0.35, 12.0, 0.20, 3, IngredientTag.Edible | IngredientTag.Preserved, 2.0,
            "Кто-то уже это ел. Возможно, даже вы. Возможно, дважды."),
        new("ingredient-alien-fungus", "Чужой гриб", IngredientCategory.Mushroom, ItemDefs.BiotoxinsId,
            0.40, 96.0, 0.55, 2, IngredientTag.Raw | IngredientTag.Alien | IngredientTag.Poisonous, 18.0,
            "Пахнет жизнью, которая хочет вас переварить."),
        new("ingredient-acid-berry", "Кислотная ягода", IngredientCategory.Plant, ItemDefs.PlantsId,
            0.35, 72.0, 0.45, 2, IngredientTag.Raw | IngredientTag.Alien | IngredientTag.Poisonous, 9.0,
            "Кислит так, что зубы подают заявление на увольнение."),
        new("ingredient-sweet-sap", "Сладкий сироп", IngredientCategory.Sweetener, ItemDefs.FiberId,
            0.65, 500.0, 0.00, 2, IngredientTag.Sweet | IngredientTag.Edible, 11.0,
            "Липнет ко всему, включая ваши планы на вечер."),
        new("ingredient-cryo-mint", "Криомята", IngredientCategory.Plant, ItemDefs.IceId,
            0.75, 100.0, 0.00, 1, IngredientTag.Frozen | IngredientTag.Medicinal | IngredientTag.Edible, 7.0,
            "Освежает дыхание и отключает чувство юмора."),
        new("ingredient-ration", "Сухой рацион", IngredientCategory.Leftover, ItemDefs.PlantFoodId,
            0.50, 1_000.0, 0.00, 6, IngredientTag.Synthetic | IngredientTag.Preserved | IngredientTag.Edible, 5.0,
            "Срок хранения: до конца вселенной. Вкус: тоже."),
        new("ingredient-toxic-gland", "Токсичная железа", IngredientCategory.Toxin, ItemDefs.BiotoxinsId,
            0.20, 240.0, 0.90, 0, IngredientTag.Poisonous | IngredientTag.Alien, 25.0,
            "Не еда. Но кто-то же должен это проверить."),
        new("ingredient-protein-paste", "Белковая паста", IngredientCategory.Synthetic, ItemDefs.PlantFoodId,
            0.60, 800.0, 0.00, 7, IngredientTag.Synthetic | IngredientTag.Edible, 9.0,
            "Технически еда. Юридически — тоже, если не читать состав."),
    ];

    /// <summary>Все ингредиенты в фиксированном порядке.</summary>
    public static IReadOnlyList<IngredientDefinition> All => Definitions;

    /// <summary>Количество ингредиентов.</summary>
    public static int Count => Definitions.Length;

    /// <summary>Ищет ингредиент по идентификатору.</summary>
    /// <param name="id">Идентификатор.</param>
    public static IngredientDefinition? Find(string? id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return null;
        }

        for (int i = 0; i < Definitions.Length; i++)
        {
            if (string.Equals(Definitions[i].Id, id, StringComparison.OrdinalIgnoreCase))
            {
                return Definitions[i];
            }
        }

        return null;
    }

    /// <summary>Множитель срока хранения для места хранения (больше — дольше).</summary>
    /// <param name="storage">Место хранения.</param>
    public static double StorageMultiplier(StorageKind storage) => storage switch
    {
        StorageKind.Pantry => 1.0,
        StorageKind.ShipLocker => 1.2,
        StorageKind.Fridge => 3.0,
        StorageKind.Freezer => 10.0,
        _ => 1.0,
    };
}