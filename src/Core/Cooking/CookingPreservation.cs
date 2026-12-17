using System;

namespace DarkSpace.Core.Cooking;

/// <summary>Готовая порция на хранении (консервы, контейнер, холодильник).</summary>
/// <param name="RecipeId">Идентификатор рецепта или эксперимента.</param>
/// <param name="Quality">Качество блюда.</param>
/// <param name="Quantity">Количество порций.</param>
/// <param name="Freshness01">Свежесть 0..1.</param>
/// <param name="Storage">Место хранения.</param>
/// <param name="CreatedAtHour">Игровой час приготовления.</param>
/// <param name="ShelfLifeHours">Базовый срок хранения блюда, часы.</param>
public sealed record CookingPreservedGood(
    string RecipeId,
    CookingQuality Quality,
    int Quantity,
    double Freshness01,
    StorageKind Storage,
    int CreatedAtHour,
    double ShelfLifeHours)
{
    /// <summary>Порог, ниже которого блюдо считается испорченным.</summary>
    public const double SpoiledFreshness01 = 0.10;

    /// <summary>Испорчено ли блюдо.</summary>
    public bool IsSpoiled => !double.IsFinite(Freshness01) || Freshness01 <= SpoiledFreshness01;

    /// <summary>Уменьшает свежесть за время хранения с учётом места.</summary>
    /// <param name="hours">Прошедшие часы (отрицательные игнорируются).</param>
    public CookingPreservedGood AdvanceHours(double hours)
    {
        if (!double.IsFinite(hours) || hours <= 0.0)
        {
            return this;
        }

        double shelf = double.IsFinite(ShelfLifeHours) && ShelfLifeHours > 0.0 ? ShelfLifeHours : 24.0;
        double multiplier = CookingIngredientCatalog.StorageMultiplier(Storage);
        double loss = hours / Math.Max(1.0, shelf * multiplier);
        double freshness = double.IsFinite(Freshness01) ? Math.Clamp(Freshness01 - loss, 0.0, 1.0) : 0.0;
        return this with { Freshness01 = freshness };
    }

    /// <summary>Создаёт копию с другой свежестью.</summary>
    /// <param name="freshness01">Свежесть 0..1.</param>
    public CookingPreservedGood WithFreshness(double freshness01) => this with
    {
        Freshness01 = double.IsFinite(freshness01) ? Math.Clamp(freshness01, 0.0, 1.0) : 0.0,
    };
}

/// <summary>Правила хранения и консервации готовой еды.</summary>
public static class CookingPreservation
{
    /// <summary>Максимальное количество порций в одном контейнере.</summary>
    public const int MaxQuantityPerGood = 1_000;

    /// <summary>Создаёт порцию на хранении из результата готовки.</summary>
    /// <param name="result">Успешный результат готовки.</param>
    /// <param name="recipeId">Идентификатор рецепта или эксперимента.</param>
    /// <param name="storage">Место хранения.</param>
    /// <param name="gameHour">Игровой час приготовления.</param>
    /// <exception cref="ArgumentNullException">Результат равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Результат неуспешен или идентификатор пуст.</exception>
    public static CookingPreservedGood Create(
        CookingResult result,
        string recipeId,
        StorageKind storage,
        int gameHour)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (!result.Success)
        {
            throw new ArgumentException("Нельзя сохранить неуспешный результат готовки.", nameof(result));
        }

        if (string.IsNullOrWhiteSpace(recipeId))
        {
            throw new ArgumentException("Идентификатор рецепта обязателен.", nameof(recipeId));
        }

        return new CookingPreservedGood(
            recipeId,
            result.Quality,
            Math.Clamp(result.Quantity, 1, MaxQuantityPerGood),
            1.0,
            storage,
            Math.Max(0, gameHour),
            Math.Max(1.0, result.ShelfLifeHours));
    }

    /// <summary>Продвигает срок хранения всех порций.</summary>
    /// <param name="goods">Порции.</param>
    /// <param name="hours">Прошедшие часы.</param>
    /// <returns>Новый список с обновлённой свежестью.</returns>
    public static IReadOnlyList<CookingPreservedGood> Advance(
        IReadOnlyList<CookingPreservedGood>? goods,
        double hours)
    {
        if (goods is null || goods.Count == 0)
        {
            return Array.Empty<CookingPreservedGood>();
        }

        var result = new List<CookingPreservedGood>(goods.Count);
        for (int i = 0; i < goods.Count; i++)
        {
            result.Add(goods[i].AdvanceHours(hours));
        }

        return result;
    }
}