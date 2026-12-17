using System;
using System.Collections.Generic;
using System.IO;

namespace DarkSpace.Core.Cooking;

/// <summary>
/// Рантайм-состояние кулинарии: рецепты, эксперименты, достижения, запасы и счётчики.
/// </summary>
/// <remarks>
/// <para>
/// Состояние не зависит от движка, сети и системных часов: игровое время передаётся явно.
/// Списки при сохранении сортируются, поэтому JSON воспроизводим.
/// </para>
/// <para>
/// Повреждённые данные (неизвестный рецепт, дубликат достижения, отрицательные счётчики)
/// отвергаются <see cref="InvalidDataException"/>; частично применённое состояние не создаётся.
/// </para>
/// </remarks>
public sealed class CookingState
{
    private const int MaxGameHour = 1_000_000_000;

    private readonly List<string> _knownRecipes = [];
    private readonly List<string> _discoveredExperiments = [];
    private readonly List<string> _achievements = [];
    private readonly List<CookingPreservedGood> _goods = [];

    /// <summary>Счётчики кулинарии.</summary>
    public CookingStats Stats { get; } = new();

    /// <summary>Известные рецепты в порядке изучения.</summary>
    public IReadOnlyList<string> KnownRecipes => _knownRecipes;

    /// <summary>Открытые эксперименты в порядке открытия.</summary>
    public IReadOnlyList<string> DiscoveredExperiments => _discoveredExperiments;

    /// <summary>Полученные достижения.</summary>
    public IReadOnlyList<string> Achievements => _achievements;

    /// <summary>Запасы готовой еды.</summary>
    public IReadOnlyList<CookingPreservedGood> Goods => _goods;

    /// <summary>Создаёт пустое состояние.</summary>
    public static CookingState CreateEmpty() => new();

    /// <summary>Проверяет, известен ли рецепт.</summary>
    /// <param name="recipeId">Идентификатор рецепта.</param>
    public bool KnowsRecipe(string? recipeId) => Contains(_knownRecipes, recipeId);

    /// <summary>Проверяет, открыт ли эксперимент.</summary>
    /// <param name="experimentId">Идентификатор эксперимента.</param>
    public bool KnowsExperiment(string? experimentId) => Contains(_discoveredExperiments, experimentId);

    /// <summary>Проверяет, получено ли достижение.</summary>
    /// <param name="achievementId">Идентификатор достижения.</param>
    public bool HasAchievement(string? achievementId) => Contains(_achievements, achievementId);

    /// <summary>Изучает рецепт из каталога.</summary>
    /// <param name="recipeId">Идентификатор рецепта.</param>
    /// <returns><see langword="true"/>, если рецепт новый и изучен.</returns>
    public bool LearnRecipe(string? recipeId)
    {
        CookingRecipe? recipe = CookingRecipeCatalog.Find(recipeId);
        if (recipe is null || KnowsRecipe(recipe.Id))
        {
            return false;
        }

        _knownRecipes.Add(recipe.Id);
        _ = UnlockAchievements();
        return true;
    }

    /// <summary>Открывает эксперимент из каталога.</summary>
    /// <param name="experimentId">Идентификатор эксперимента.</param>
    /// <returns><see langword="true"/>, если эксперимент новый и открыт.</returns>
    public bool DiscoverExperiment(string? experimentId)
    {
        CookingExperiment? experiment = CookingExperimentCatalog.Find(experimentId);
        if (experiment is null || KnowsExperiment(experiment.Id))
        {
            return false;
        }

        _discoveredExperiments.Add(experiment.Id);
        _ = UnlockAchievements();
        return true;
    }

    /// <summary>Учитывает результат готовки и возвращает новые достижения.</summary>
    /// <param name="result">Результат готовки.</param>
    /// <param name="recipeId">Идентификатор рецепта или эксперимента.</param>
    /// <returns>Список новых достижений в порядке каталога.</returns>
    public IReadOnlyList<string> RecordResult(CookingResult? result, string? recipeId)
    {
        if (result is null || !result.Success)
        {
            return Array.Empty<string>();
        }

        int quantity = Math.Max(1, result.Quantity);
        Stats.CookedMeals = ClampAdd(Stats.CookedMeals, quantity);
        if (result.Quality == CookingQuality.Masterpiece)
        {
            Stats.Masterpieces = ClampAdd(Stats.Masterpieces, quantity);
        }
        else if (result.Quality == CookingQuality.Disaster)
        {
            Stats.Disasters = ClampAdd(Stats.Disasters, quantity);
        }

        if (result.Poisoned)
        {
            Stats.Poisonings = ClampAdd(Stats.Poisonings, 1);
        }

        int ingredients = 0;
        for (int i = 0; i < result.Consumed.Count; i++)
        {
            ingredients += Math.Max(0, result.Consumed[i].Quantity);
        }

        Stats.IngredientsUsed = ClampAdd(Stats.IngredientsUsed, ingredients);

        if (!string.IsNullOrEmpty(recipeId))
        {
            if (CookingRecipeCatalog.Find(recipeId) is not null)
            {
                LearnRecipe(recipeId);
            }
            else if (CookingExperimentCatalog.Find(recipeId) is not null)
            {
                DiscoverExperiment(recipeId);
            }
        }

        return UnlockAchievements();
    }

    /// <summary>Кладёт успешный результат на хранение.</summary>
    /// <param name="result">Результат готовки.</param>
    /// <param name="recipeId">Идентификатор рецепта или эксперимента.</param>
    /// <param name="storage">Место хранения.</param>
    /// <param name="gameHour">Игровой час приготовления.</param>
    /// <returns><see langword="true"/>, если порция добавлена.</returns>
    public bool Store(CookingResult? result, string? recipeId, StorageKind storage, int gameHour)
    {
        if (result is null || !result.Success || string.IsNullOrWhiteSpace(recipeId))
        {
            return false;
        }

        _goods.Add(CookingPreservation.Create(result, recipeId, storage, gameHour));
        return true;
    }

    /// <summary>Продвигает срок хранения всех запасов.</summary>
    /// <param name="hours">Прошедшие игровые часы.</param>
    public void AdvanceTime(double hours)
    {
        if (!double.IsFinite(hours) || hours <= 0.0)
        {
            return;
        }

        for (int i = 0; i < _goods.Count; i++)
        {
            _goods[i] = _goods[i].AdvanceHours(hours);
        }
    }

    /// <summary>Удаляет испорченные запасы.</summary>
    /// <returns>Количество удалённых записей.</returns>
    public int PruneSpoiled()
    {
        int removed = 0;
        for (int i = _goods.Count - 1; i >= 0; i--)
        {
            if (_goods[i].IsSpoiled)
            {
                _goods.RemoveAt(i);
                removed++;
            }
        }

        return removed;
    }

    /// <summary>Учитывает продажу порций.</summary>
    /// <param name="quantity">Количество (больше нуля).</param>
    public void RecordSale(int quantity)
    {
        if (quantity > 0)
        {
            Stats.MealsSold = ClampAdd(Stats.MealsSold, quantity);
            _ = UnlockAchievements();
        }
    }

    /// <summary>Учитывает выполненный контракт.</summary>
    public void RecordContract()
    {
        Stats.ContractsCompleted = ClampAdd(Stats.ContractsCompleted, 1);
        _ = UnlockAchievements();
    }

    /// <summary>Формирует DTO сохранения (списки отсортированы).</summary>
    public CookingStateSave ToSaveState()
    {
        var known = new List<string>(_knownRecipes);
        known.Sort(StringComparer.Ordinal);
        var experiments = new List<string>(_discoveredExperiments);
        experiments.Sort(StringComparer.Ordinal);
        var achievements = new List<string>(_achievements);
        achievements.Sort(StringComparer.Ordinal);

        var goods = new List<CookingGoodSave>(_goods.Count);
        for (int i = 0; i < _goods.Count; i++)
        {
            CookingPreservedGood good = _goods[i];
            goods.Add(new CookingGoodSave
            {
                RecipeId = good.RecipeId,
                Quality = good.Quality,
                Quantity = Math.Clamp(good.Quantity, 1, CookingPreservation.MaxQuantityPerGood),
                Freshness01 = double.IsFinite(good.Freshness01) ? Math.Clamp(good.Freshness01, 0.0, 1.0) : 0.0,
                Storage = good.Storage,
                CreatedAtHour = Math.Clamp(good.CreatedAtHour, 0, MaxGameHour),
                ShelfLifeHours = double.IsFinite(good.ShelfLifeHours) ? Math.Max(1.0, good.ShelfLifeHours) : 24.0,
            });
        }

        goods.Sort(static (left, right) =>
        {
            int byRecipe = string.CompareOrdinal(left.RecipeId, right.RecipeId);
            if (byRecipe != 0)
            {
                return byRecipe;
            }

            int byQuality = left.Quality.CompareTo(right.Quality);
            return byQuality != 0 ? byQuality : left.CreatedAtHour.CompareTo(right.CreatedAtHour);
        });

        return new CookingStateSave
        {
            SchemaVersion = CookingJson.CurrentSchemaVersion,
            KnownRecipes = known,
            DiscoveredExperiments = experiments,
            Achievements = achievements,
            Goods = goods,
            Stats = new CookingStatsSave
            {
                CookedMeals = Math.Clamp(Stats.CookedMeals, 0, CookingStats.MaxCounter),
                Masterpieces = Math.Clamp(Stats.Masterpieces, 0, CookingStats.MaxCounter),
                Disasters = Math.Clamp(Stats.Disasters, 0, CookingStats.MaxCounter),
                Poisonings = Math.Clamp(Stats.Poisonings, 0, CookingStats.MaxCounter),
                IngredientsUsed = Math.Clamp(Stats.IngredientsUsed, 0, CookingStats.MaxCounter),
                MealsSold = Math.Clamp(Stats.MealsSold, 0, CookingStats.MaxCounter),
                ContractsCompleted = Math.Clamp(Stats.ContractsCompleted, 0, CookingStats.MaxCounter),
            },
        };
    }

    /// <summary>Восстанавливает состояние из DTO сохранения со строгой проверкой.</summary>
    /// <param name="save">DTO сохранения.</param>
    /// <exception cref="ArgumentNullException">DTO равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Данные повреждены или противоречивы.</exception>
    public static CookingState FromSaveState(CookingStateSave save)
    {
        ArgumentNullException.ThrowIfNull(save);
        if (save.SchemaVersion != CookingJson.CurrentSchemaVersion)
        {
            throw new InvalidDataException(
                $"Неподдерживаемая версия схемы кулинарии: {save.SchemaVersion}.");
        }

        CookingState state = new();
        if (save.KnownRecipes is { } known)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (string? id in known)
            {
                CookingRecipe? recipe = CookingRecipeCatalog.Find(id);
                if (string.IsNullOrWhiteSpace(id) || recipe is null || !seen.Add(recipe.Id))
                {
                    throw new InvalidDataException($"Некорректный или повторяющийся рецепт: {id}.");
                }

                state._knownRecipes.Add(recipe.Id);
            }
        }

        if (save.DiscoveredExperiments is { } experiments)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (string? id in experiments)
            {
                CookingExperiment? experiment = CookingExperimentCatalog.Find(id);
                if (string.IsNullOrWhiteSpace(id) || experiment is null || !seen.Add(experiment.Id))
                {
                    throw new InvalidDataException($"Некорректный или повторяющийся эксперимент: {id}.");
                }

                state._discoveredExperiments.Add(experiment.Id);
            }
        }

        if (save.Achievements is { } achievements)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (string? id in achievements)
            {
                CookingAchievement? achievement = CookingAchievementCatalog.Find(id);
                if (string.IsNullOrWhiteSpace(id) || achievement is null || !seen.Add(achievement.Id))
                {
                    throw new InvalidDataException($"Некорректное или повторяющееся достижение: {id}.");
                }

                state._achievements.Add(achievement.Id);
            }
        }

        if (save.Goods is { } goods)
        {
            foreach (CookingGoodSave good in goods)
            {
                CookingRecipe? recipe = CookingRecipeCatalog.Find(good.RecipeId);
                CookingExperiment? experiment = recipe is null
                    ? CookingExperimentCatalog.Find(good.RecipeId)
                    : null;
                if (string.IsNullOrWhiteSpace(good.RecipeId) || (recipe is null && experiment is null))
                {
                    throw new InvalidDataException($"Запас ссылается на неизвестный рецепт: {good.RecipeId}.");
                }

                state._goods.Add(new CookingPreservedGood(
                    recipe?.Id ?? experiment!.Id,
                    good.Quality,
                    Math.Clamp(good.Quantity, 1, CookingPreservation.MaxQuantityPerGood),
                    double.IsFinite(good.Freshness01) ? Math.Clamp(good.Freshness01, 0.0, 1.0) : 0.0,
                    good.Storage,
                    Math.Clamp(good.CreatedAtHour, 0, MaxGameHour),
                    double.IsFinite(good.ShelfLifeHours) && good.ShelfLifeHours > 0.0
                        ? Math.Max(1.0, good.ShelfLifeHours)
                        : 24.0));
            }
        }

        if (save.Stats is { } stats)
        {
            state.Stats.CookedMeals = Math.Clamp(stats.CookedMeals, 0, CookingStats.MaxCounter);
            state.Stats.Masterpieces = Math.Clamp(stats.Masterpieces, 0, CookingStats.MaxCounter);
            state.Stats.Disasters = Math.Clamp(stats.Disasters, 0, CookingStats.MaxCounter);
            state.Stats.Poisonings = Math.Clamp(stats.Poisonings, 0, CookingStats.MaxCounter);
            state.Stats.IngredientsUsed = Math.Clamp(stats.IngredientsUsed, 0, CookingStats.MaxCounter);
            state.Stats.MealsSold = Math.Clamp(stats.MealsSold, 0, CookingStats.MaxCounter);
            state.Stats.ContractsCompleted = Math.Clamp(stats.ContractsCompleted, 0, CookingStats.MaxCounter);
        }

        return state;
    }

    private IReadOnlyList<string> UnlockAchievements()
    {
        IReadOnlyList<string> unlocked = CookingAchievementCatalog.Evaluate(
            Stats,
            _knownRecipes.Count,
            _discoveredExperiments.Count);
        var added = new List<string>();
        for (int i = 0; i < unlocked.Count; i++)
        {
            if (!_achievements.Contains(unlocked[i]))
            {
                _achievements.Add(unlocked[i]);
                added.Add(unlocked[i]);
            }
        }

        return added;
    }

    private static bool Contains(IReadOnlyList<string> list, string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return false;
        }

        for (int i = 0; i < list.Count; i++)
        {
            if (string.Equals(list[i], value, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static int ClampAdd(int current, int delta)
        => (int)Math.Clamp((long)current + delta, 0, CookingStats.MaxCounter);
}