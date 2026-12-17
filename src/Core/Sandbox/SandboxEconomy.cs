using System;

namespace DarkSpace.Core.Sandbox;

/// <summary>
/// Применение правил песочницы к ценам, крафту, контенту и опасностям без запуска симуляции.
/// </summary>
/// <remarks>
/// Все методы — чистые функции над <see cref="SandboxRules"/>. Они не читают мир, сейв или UI
/// и предназначены для проверок в тестах и для будущих вызовов из панели/консоли.
/// </remarks>
public static class SandboxEconomy
{
    /// <summary>Возвращает цену с учётом бесплатных покупок песочницы.</summary>
    /// <param name="originalPrice">Исходная цена (конечная и неотрицательная).</param>
    /// <param name="rules">Правила песочницы.</param>
    /// <param name="kind">Категория цены.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="rules"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если цена отрицательна/не конечна или категория неизвестна.</exception>
    public static double EffectivePrice(double originalPrice, SandboxRules rules, SandboxPriceKind kind)
    {
        ArgumentNullException.ThrowIfNull(rules);
        if (!double.IsFinite(originalPrice) || originalPrice < 0.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(originalPrice),
                originalPrice,
                "Цена должна быть конечной и неотрицательной.");
        }

        if (!Enum.IsDefined(typeof(SandboxPriceKind), kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Неизвестная категория цены.");
        }

        return rules.Allows(SandboxFeature.FreePurchases) ? 0.0 : originalPrice;
    }

    /// <summary>Бесплатна ли покупка данной категории в песочнице.</summary>
    /// <param name="rules">Правила песочницы.</param>
    /// <param name="kind">Категория цены.</param>
    public static bool IsPurchaseFree(SandboxRules rules, SandboxPriceKind kind)
    {
        ArgumentNullException.ThrowIfNull(rules);
        _ = kind;
        return rules.Allows(SandboxFeature.FreePurchases);
    }

    /// <summary>Открыт ли рецепт: обычно открытый или все рецепты в песочнице.</summary>
    /// <param name="rules">Правила песочницы.</param>
    /// <param name="unlockedNormally">Открыт ли рецепт в обычной игре.</param>
    public static bool IsRecipeUnlocked(SandboxRules rules, bool unlockedNormally)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return unlockedNormally || rules.Allows(SandboxFeature.AllRecipes);
    }

    /// <summary>Открыт ли чертёж: обычно открытый или все чертежи в песочнице.</summary>
    /// <param name="rules">Правила песочницы.</param>
    /// <param name="unlockedNormally">Открыт ли чертёж в обычной игре.</param>
    public static bool IsBlueprintUnlocked(SandboxRules rules, bool unlockedNormally)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return unlockedNormally || rules.Allows(SandboxFeature.AllBlueprints);
    }

    /// <summary>Можно ли крафтить без ресурсов и ингредиентов.</summary>
    /// <param name="rules">Правила песочницы.</param>
    public static bool CanCraftWithoutResources(SandboxRules rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return rules.Allows(SandboxFeature.FreeCrafting);
    }

    /// <summary>Доступен ли корабль без обычных условий прогресса.</summary>
    /// <param name="rules">Правила песочницы.</param>
    /// <param name="availableNormally">Доступен ли корабль в обычной игре.</param>
    public static bool IsShipAvailable(SandboxRules rules, bool availableNormally)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return availableNormally || rules.Allows(SandboxFeature.AllShipsAndModules);
    }

    /// <summary>Доступен ли модуль без обычных условий прогресса.</summary>
    /// <param name="rules">Правила песочницы.</param>
    /// <param name="availableNormally">Доступен ли модуль в обычной игре.</param>
    public static bool IsModuleAvailable(SandboxRules rules, bool availableNormally)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return availableNormally || rules.Allows(SandboxFeature.AllShipsAndModules);
    }

    /// <summary>Доступно ли улучшение без обычных условий прогресса.</summary>
    /// <param name="rules">Правила песочницы.</param>
    /// <param name="availableNormally">Доступно ли улучшение в обычной игре.</param>
    public static bool IsUpgradeAvailable(SandboxRules rules, bool availableNormally)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return availableNormally || rules.Allows(SandboxFeature.AllShipsAndModules);
    }

    /// <summary>Доступна ли любая сюжетная миссия/контракт.</summary>
    /// <param name="rules">Правила песочницы.</param>
    /// <param name="availableNormally">Доступна ли миссия в обычной игре.</param>
    public static bool IsMissionAvailable(SandboxRules rules, bool availableNormally)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return availableNormally || rules.Allows(SandboxFeature.AnyMission);
    }

    /// <summary>Активны ли опасности среды (при выключенном флаге песочницы — да).</summary>
    /// <param name="rules">Правила песочницы.</param>
    public static bool AreHazardsActive(SandboxRules rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return !rules.Allows(SandboxFeature.DisableHazards);
    }

    /// <summary>Активен ли розыск (при выключенном флаге песочницы — да).</summary>
    /// <param name="rules">Правила песочницы.</param>
    public static bool IsWantedActive(SandboxRules rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return !rules.Allows(SandboxFeature.DisableWanted);
    }

    /// <summary>Активен ли голод/жажда (при выключенном флаге песочницы — да).</summary>
    /// <param name="rules">Правила песочницы.</param>
    public static bool IsHungerActive(SandboxRules rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return !rules.Allows(SandboxFeature.DisableHunger);
    }

    /// <summary>Вычисляет допустимое ускорение времени по правилам песочницы.</summary>
    /// <param name="rules">Правила песочницы.</param>
    /// <param name="requested">Запрошенное ускорение (1 — обычное время).</param>
    public static double EffectiveTimeScale(SandboxRules rules, double requested)
    {
        ArgumentNullException.ThrowIfNull(rules);
        if (!rules.Allows(SandboxFeature.TimeAcceleration))
        {
            return 1.0;
        }

        return SandboxJson.Clamp(requested, 1.0, rules.MaxTimeScale);
    }

    /// <summary>Разрешён ли спавн указанного вида по правилам.</summary>
    /// <param name="rules">Правила песочницы.</param>
    /// <param name="kind">Вид спавна.</param>
    public static bool IsSpawnAllowed(SandboxRules rules, SandboxSpawnKind kind)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return kind switch
        {
            SandboxSpawnKind.Item => rules.Allows(SandboxFeature.SpawnItems),
            SandboxSpawnKind.Ship => rules.Allows(SandboxFeature.SpawnShips),
            SandboxSpawnKind.Npc => rules.Allows(SandboxFeature.SpawnNpc),
            _ => false,
        };
    }
}