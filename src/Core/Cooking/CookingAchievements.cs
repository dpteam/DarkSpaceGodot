using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Cooking;

/// <summary>Достижение кулинарии.</summary>
/// <param name="Id">Стабильный идентификатор.</param>
/// <param name="DisplayName">Название.</param>
/// <param name="Description">Условие с юмором.</param>
public sealed record CookingAchievement(string Id, string DisplayName, string Description);

/// <summary>Счётчики кулинарии для достижений и аналитики.</summary>
public sealed class CookingStats
{
    /// <summary>Максимальное значение счётчика.</summary>
    public const int MaxCounter = 1_000_000_000;

    /// <summary>Приготовлено порций.</summary>
    public int CookedMeals { get; set; }

    /// <summary>Порций-шедевров.</summary>
    public int Masterpieces { get; set; }

    /// <summary>Порций «полной срани».</summary>
    public int Disasters { get; set; }

    /// <summary>Случаев отравления.</summary>
    public int Poisonings { get; set; }

    /// <summary>Израсходовано порций ингредиентов.</summary>
    public int IngredientsUsed { get; set; }

    /// <summary>Продано порций.</summary>
    public int MealsSold { get; set; }

    /// <summary>Выполнено контрактов.</summary>
    public int ContractsCompleted { get; set; }

    /// <summary>Приводит счётчики к допустимым значениям.</summary>
    public void Clamp()
    {
        CookedMeals = Math.Clamp(CookedMeals, 0, MaxCounter);
        Masterpieces = Math.Clamp(Masterpieces, 0, MaxCounter);
        Disasters = Math.Clamp(Disasters, 0, MaxCounter);
        Poisonings = Math.Clamp(Poisonings, 0, MaxCounter);
        IngredientsUsed = Math.Clamp(IngredientsUsed, 0, MaxCounter);
        MealsSold = Math.Clamp(MealsSold, 0, MaxCounter);
        ContractsCompleted = Math.Clamp(ContractsCompleted, 0, MaxCounter);
    }
}

/// <summary>Каталог достижений кулинарии Phase 0.</summary>
public static class CookingAchievementCatalog
{
    private static readonly CookingAchievement[] Achievements =
    [
        new("ach-first-meal", "Первая порция", "Приготовить хоть что-то. Хоть это."),
        new("ach-ten-meals", "Кухня работает", "Приготовить 10 порций и не сжечь камбуз."),
        new("ach-first-masterpiece", "Вкусно, чёрт возьми", "Получить первый шедевр."),
        new("ach-three-masterpieces", "Шеф-повар", "Получить 3 шедевра. Даже «Архи-16» завидует."),
        new("ach-first-disaster", "Полная срань", "Приготовить блюдо, которое лучше не показывать."),
        new("ach-first-poison", "Дегустатор поневоле", "Отравиться собственной едой."),
        new("ach-recipe-collector", "Коллекционер рецептов", "Знать 5 рецептов."),
        new("ach-experimenter", "Наука требует жертв", "Открыть 2 экспериментальных рецепта."),
        new("ach-seller", "Еда как валюта", "Продать 10 порций."),
        new("ach-contractor", "Контракт на ужин", "Выполнить первый кулинарный контракт."),
    ];

    /// <summary>Все достижения.</summary>
    public static IReadOnlyList<CookingAchievement> All => Achievements;

    /// <summary>Ищет достижение по идентификатору.</summary>
    /// <param name="id">Идентификатор.</param>
    public static CookingAchievement? Find(string? id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return null;
        }

        for (int i = 0; i < Achievements.Length; i++)
        {
            if (string.Equals(Achievements[i].Id, id, StringComparison.OrdinalIgnoreCase))
            {
                return Achievements[i];
            }
        }

        return null;
    }

    /// <summary>Проверяет, выполнено ли условие достижения.</summary>
    /// <param name="achievementId">Идентификатор достижения.</param>
    /// <param name="stats">Счётчики.</param>
    /// <param name="knownRecipes">Количество известных рецептов.</param>
    /// <param name="discoveredExperiments">Количество открытых экспериментов.</param>
    public static bool IsUnlocked(
        string achievementId,
        CookingStats stats,
        int knownRecipes,
        int discoveredExperiments)
    {
        ArgumentNullException.ThrowIfNull(stats);
        return achievementId switch
        {
            "ach-first-meal" => stats.CookedMeals >= 1,
            "ach-ten-meals" => stats.CookedMeals >= 10,
            "ach-first-masterpiece" => stats.Masterpieces >= 1,
            "ach-three-masterpieces" => stats.Masterpieces >= 3,
            "ach-first-disaster" => stats.Disasters >= 1,
            "ach-first-poison" => stats.Poisonings >= 1,
            "ach-recipe-collector" => knownRecipes >= 5,
            "ach-experimenter" => discoveredExperiments >= 2,
            "ach-seller" => stats.MealsSold >= 10,
            "ach-contractor" => stats.ContractsCompleted >= 1,
            _ => false,
        };
    }

    /// <summary>Возвращает все выполненные достижения в порядке каталога.</summary>
    /// <param name="stats">Счётчики.</param>
    /// <param name="knownRecipes">Количество известных рецептов.</param>
    /// <param name="discoveredExperiments">Количество открытых экспериментов.</param>
    public static IReadOnlyList<string> Evaluate(
        CookingStats stats,
        int knownRecipes,
        int discoveredExperiments)
    {
        var result = new List<string>();
        for (int i = 0; i < Achievements.Length; i++)
        {
            if (IsUnlocked(Achievements[i].Id, stats, knownRecipes, discoveredExperiments))
            {
                result.Add(Achievements[i].Id);
            }
        }

        return result;
    }
}