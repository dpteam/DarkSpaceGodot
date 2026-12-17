using System;
using System.Collections.Generic;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Cooking;

/// <summary>Контекст приготовления: сид, навык, инструмент и бонус профессии.</summary>
/// <param name="Seed">Корневой сид броска (детерминизм).</param>
/// <param name="CookingSkillLevel">Уровень кулинарии 0..10.</param>
/// <param name="ToolId">Идентификатор инструмента или <see langword="null"/>.</param>
/// <param name="ToolQuality01">Качество инструмента 0..1.</param>
/// <param name="ProfessionBonus01">Бонус профессии повара 0..0.25.</param>
public readonly record struct CookingContext(
    ulong Seed,
    int CookingSkillLevel,
    string? ToolId = null,
    double ToolQuality01 = 1.0,
    double ProfessionBonus01 = 0.0);

/// <summary>
/// Детерминированный движок готовки: проверка условий, бросок качества и эффекты.
/// </summary>
/// <remarks>
/// <para>
/// Бросок использует только <see cref="DeterministicRandom"/> и <see cref="SeedHelper"/>:
/// одинаковые сессия, контекст и рецепт всегда дают одинаковый результат. Системные часы,
/// стандартный ГПСЧ, случайные идентификаторы и хеш-коды не используются.
/// </para>
/// <para>
/// Итоговый балл: <c>0.35·навык + 0.20·свежесть + 0.15·качество + 0.10·(1−сложность) +
/// бонус станции + бонус инструмента + командный бонус + бонус профессии + дрожание</c>.
/// Границы: <see cref="MasterpieceScore01"/> — шедевр, <see cref="NormalScore01"/> — нормально,
/// ниже — полная срань. Отравление бросается отдельно и зависит от риска ингредиентов/рецепта.
/// </para>
/// </remarks>
public static class CookingEngine
{
    /// <summary>Порог шедевра.</summary>
    public const double MasterpieceScore01 = 0.80;

    /// <summary>Порог нормального блюда.</summary>
    public const double NormalScore01 = 0.42;

    /// <summary>Бонус подходящей станции.</summary>
    private const double StationBonus = 0.04;

    /// <summary>Бонус обязательного инструмента.</summary>
    private const double ToolBonus = 0.03;

    /// <summary>Максимальный командный бонус.</summary>
    private const double TeamBonus = 0.03;

    /// <summary>Амплитуда детерминированного дрожания.</summary>
    private const double JitterAmplitude = 0.10;

    /// <summary>Проверяет условия приготовления рецепта.</summary>
    /// <param name="session">Сессия.</param>
    /// <param name="recipe">Рецепт.</param>
    /// <param name="context">Контекст.</param>
    /// <returns><see cref="CookingFailureCode.None"/>, если готовить можно.</returns>
    public static CookingFailureCode Validate(CookingSession? session, CookingRecipe? recipe, CookingContext context)
    {
        if (session is null)
        {
            return CookingFailureCode.InvalidSession;
        }

        if (recipe is null)
        {
            return CookingFailureCode.UnknownRecipe;
        }

        if (!string.IsNullOrEmpty(session.RecipeId)
            && !string.Equals(session.RecipeId, recipe.Id, StringComparison.OrdinalIgnoreCase))
        {
            return CookingFailureCode.InvalidSession;
        }

        if (session.Participants.Count > CookingSession.MaxParticipants)
        {
            return CookingFailureCode.TooManyParticipants;
        }

        if (session.RequireParticipants && session.Participants.Count == 0)
        {
            return CookingFailureCode.NoParticipants;
        }

        if (!recipe.AllowsStation(session.Station))
        {
            return CookingFailureCode.StationMissing;
        }

        if (context.CookingSkillLevel < recipe.MinCookingSkill)
        {
            return CookingFailureCode.SkillTooLow;
        }

        if (!string.IsNullOrEmpty(recipe.RequiredToolId)
            && !string.Equals(context.ToolId, recipe.RequiredToolId, StringComparison.OrdinalIgnoreCase))
        {
            return CookingFailureCode.ToolMissing;
        }

        if (!double.IsFinite(session.FuelUnits) || session.FuelUnits < recipe.FuelUnits)
        {
            return CookingFailureCode.FuelNotEnough;
        }

        if (!double.IsFinite(session.ElapsedSeconds) || session.ElapsedSeconds < recipe.BaseTimeSeconds)
        {
            return CookingFailureCode.NotReady;
        }

        if (session.Ingredients.Count == 0)
        {
            return CookingFailureCode.MissingIngredients;
        }

        int quantity = 0;
        int spoiled = 0;
        for (int i = 0; i < session.Ingredients.Count; i++)
        {
            CookingIngredient ingredient = session.Ingredients[i];
            quantity += Math.Max(0, ingredient.Quantity);
            if (ingredient.IsSpoiled)
            {
                spoiled += Math.Max(0, ingredient.Quantity);
            }
        }

        if (quantity <= 0)
        {
            return CookingFailureCode.MissingIngredients;
        }

        if (spoiled >= quantity)
        {
            return CookingFailureCode.SpoiledIngredients;
        }

        for (int i = 0; i < recipe.Requirements.Count; i++)
        {
            CookingRequirement requirement = recipe.Requirements[i];
            int available = 0;
            for (int j = 0; j < session.Ingredients.Count; j++)
            {
                CookingIngredient ingredient = session.Ingredients[j];
                IngredientDefinition? definition = CookingIngredientCatalog.Find(ingredient.IngredientId);
                if (requirement.Matches(definition))
                {
                    available += Math.Max(0, ingredient.Quantity);
                }
            }

            if (available < requirement.MinQuantity)
            {
                return CookingFailureCode.MissingIngredients;
            }
        }

        return CookingFailureCode.None;
    }

    /// <summary>Проверяет условия экспериментальной готовки.</summary>
    /// <param name="session">Сессия.</param>
    /// <param name="experiment">Эксперимент.</param>
    /// <param name="context">Контекст.</param>
    public static CookingFailureCode Validate(
        CookingSession? session,
        CookingExperiment? experiment,
        CookingContext context)
    {
        if (session is null)
        {
            return CookingFailureCode.InvalidSession;
        }

        if (experiment is null)
        {
            return CookingFailureCode.UnknownRecipe;
        }

        if (!string.IsNullOrEmpty(session.ExperimentId)
            && !string.Equals(session.ExperimentId, experiment.Id, StringComparison.OrdinalIgnoreCase))
        {
            return CookingFailureCode.InvalidSession;
        }

        if (session.Participants.Count > CookingSession.MaxParticipants)
        {
            return CookingFailureCode.TooManyParticipants;
        }

        if (session.RequireParticipants && session.Participants.Count == 0)
        {
            return CookingFailureCode.NoParticipants;
        }

        if (!experiment.AllowsStation(session.Station))
        {
            return CookingFailureCode.StationMissing;
        }

        if (context.CookingSkillLevel < experiment.MinCookingSkill)
        {
            return CookingFailureCode.SkillTooLow;
        }

        if (!string.IsNullOrEmpty(experiment.RequiredToolId)
            && !string.Equals(context.ToolId, experiment.RequiredToolId, StringComparison.OrdinalIgnoreCase))
        {
            return CookingFailureCode.ToolMissing;
        }

        if (!double.IsFinite(session.FuelUnits) || session.FuelUnits < experiment.FuelUnits)
        {
            return CookingFailureCode.FuelNotEnough;
        }

        if (!double.IsFinite(session.ElapsedSeconds) || session.ElapsedSeconds < experiment.BaseTimeSeconds)
        {
            return CookingFailureCode.NotReady;
        }

        int quantity = 0;
        int spoiled = 0;
        for (int i = 0; i < session.Ingredients.Count; i++)
        {
            CookingIngredient ingredient = session.Ingredients[i];
            int count = Math.Max(0, ingredient.Quantity);
            quantity += count;
            if (ingredient.IsSpoiled)
            {
                spoiled += count;
            }

            IngredientDefinition? definition = CookingIngredientCatalog.Find(ingredient.IngredientId);
            if (definition is null || !experiment.AllowsCategory(definition.Category))
            {
                return CookingFailureCode.WrongCategory;
            }
        }

        if (quantity < experiment.MinIngredients || quantity > experiment.MaxIngredients)
        {
            return CookingFailureCode.MissingIngredients;
        }

        if (quantity <= 0)
        {
            return CookingFailureCode.MissingIngredients;
        }

        if (spoiled >= quantity)
        {
            return CookingFailureCode.SpoiledIngredients;
        }

        return CookingFailureCode.None;
    }

    /// <summary>Готовит блюдо по рецепту.</summary>
    /// <param name="session">Сессия.</param>
    /// <param name="recipe">Рецепт.</param>
    /// <param name="context">Контекст и сид.</param>
    /// <returns>Результат; при отказе <see cref="CookingResult.Success"/> равен <see langword="false"/>.</returns>
    public static CookingResult Cook(CookingSession? session, CookingRecipe? recipe, CookingContext context)
    {
        CookingFailureCode failure = Validate(session, recipe, context);
        if (failure != CookingFailureCode.None || session is null || recipe is null)
        {
            return CookingResult.Failed(failure);
        }

        double score = ComputeScore(session, recipe.Id, recipe.Requirements.Count, recipe.Difficulty01, recipe.RequiredToolId, context);
        CookingQuality quality = RollQuality(score);
        double ingredientRisk = MaxPoisonRisk(session);
        double chance = PoisonChance01(recipe.PoisonRisk01, ingredientRisk, quality);
        ulong poisonSeed = SeedHelper.Combine(
            context.Seed,
            recipe.Id + ":poison",
            SeedHelper.FromString(session.SessionKey));
        bool poisoned = RollPoison01(chance, poisonSeed);
        return Finish(
            session,
            recipe.OutputQuantity,
            recipe.OutputItemId,
            recipe.ShelfLifeHours,
            quality,
            score,
            poisoned,
            ingredientRisk,
            recipe.ProfileFor(quality),
            recipe.FuelUnits);
    }

    /// <summary>Готовит экспериментальное блюдо.</summary>
    /// <param name="session">Сессия.</param>
    /// <param name="experiment">Эксперимент.</param>
    /// <param name="context">Контекст и сид.</param>
    public static CookingResult CookExperiment(
        CookingSession? session,
        CookingExperiment? experiment,
        CookingContext context)
    {
        CookingFailureCode failure = Validate(session, experiment, context);
        if (failure != CookingFailureCode.None || session is null || experiment is null)
        {
            return CookingResult.Failed(failure);
        }

        double score = ComputeScore(session, experiment.Id, 0, experiment.Difficulty01, experiment.RequiredToolId, context);
        CookingQuality quality = RollQuality(score);
        double ingredientRisk = MaxPoisonRisk(session);
        double chance = PoisonChance01(experiment.PoisonRisk01, ingredientRisk, quality);
        ulong poisonSeed = SeedHelper.Combine(
            context.Seed,
            experiment.Id + ":poison",
            SeedHelper.FromString(session.SessionKey));
        bool poisoned = RollPoison01(chance, poisonSeed);
        return Finish(
            session,
            experiment.OutputQuantity,
            experiment.OutputItemId,
            experiment.ShelfLifeHours,
            quality,
            score,
            poisoned,
            ingredientRisk,
            experiment.ProfileFor(quality),
            experiment.FuelUnits);
    }

    /// <summary>Определяет качество по итоговому баллу.</summary>
    /// <param name="score01">Балл 0..1.</param>
    public static CookingQuality RollQuality(double score01)
    {
        if (!double.IsFinite(score01))
        {
            return CookingQuality.Disaster;
        }

        if (score01 >= MasterpieceScore01)
        {
            return CookingQuality.Masterpiece;
        }

        return score01 >= NormalScore01 ? CookingQuality.Normal : CookingQuality.Disaster;
    }

    /// <summary>Вычисляет шанс отравления 0..1 с учётом качества.</summary>
    /// <param name="recipeRisk01">Риск рецепта/эксперимента 0..1.</param>
    /// <param name="ingredientRisk01">Максимальный риск ингредиента 0..1.</param>
    /// <param name="quality">Качество блюда.</param>
    public static double PoisonChance01(double recipeRisk01, double ingredientRisk01, CookingQuality quality)
    {
        double risk = Math.Clamp(Math.Max(Safe01(recipeRisk01), Safe01(ingredientRisk01)), 0.0, 1.0);
        return quality switch
        {
            CookingQuality.Masterpiece => risk * 0.10,
            CookingQuality.Normal => risk * 0.35,
            _ => Math.Min(1.0, 0.35 + risk),
        };
    }

    /// <summary>Детерминированно бросает отравление по шансу и сиду.</summary>
    /// <param name="chance01">Шанс 0..1.</param>
    /// <param name="seed">Сид броска.</param>
    public static bool RollPoison01(double chance01, ulong seed)
    {
        double chance = Safe01(chance01);
        if (chance <= 0.0)
        {
            return false;
        }

        if (chance >= 1.0)
        {
            return true;
        }

        return new DeterministicRandom(seed).NextDouble() < chance;
    }

    private static double ComputeScore(
        CookingSession session,
        string planId,
        int requirementCount,
        double difficulty01,
        string? requiredToolId,
        CookingContext context)
    {
        double totalQuantity = 0.0;
        double freshnessSum = 0.0;
        double qualitySum = 0.0;
        for (int i = 0; i < session.Ingredients.Count; i++)
        {
            CookingIngredient ingredient = session.Ingredients[i];
            double quantity = Math.Max(0, ingredient.Quantity);
            if (quantity <= 0.0)
            {
                continue;
            }

            totalQuantity += quantity;
            freshnessSum += Safe01(ingredient.Freshness01) * quantity;
            qualitySum += ingredient.EffectiveQuality01 * quantity;
        }

        double freshness = totalQuantity > 0.0 ? freshnessSum / totalQuantity : 0.0;
        double quality = totalQuantity > 0.0 ? qualitySum / totalQuantity : 0.0;
        double skill = Math.Clamp(context.CookingSkillLevel, 0, 10) / 10.0;
        double difficulty = Safe01(difficulty01);
        double profession = Math.Clamp(Safe01(context.ProfessionBonus01), 0.0, 0.25) * 0.40;
        double tool = string.IsNullOrEmpty(requiredToolId)
            ? 0.01
            : ToolBonus * Math.Clamp(Safe01(context.ToolQuality01), 0.0, 1.0);
        double team = (AverageContribution(session) + CookingCoopRules.Synergy01(session.Participants)) * TeamBonus;
        double jitter = Jitter(context, session, planId, requirementCount);

        double score = (0.35 * skill)
            + (0.20 * freshness)
            + (0.15 * quality)
            + (0.10 * (1.0 - difficulty))
            + StationBonus
            + tool
            + team
            + profession
            + jitter;
        return Math.Clamp(score, 0.0, 1.0);
    }

    private static double AverageContribution(CookingSession session)
    {
        if (session.Participants.Count == 0)
        {
            return 0.0;
        }

        double sum = 0.0;
        for (int i = 0; i < session.Participants.Count; i++)
        {
            sum += Math.Clamp(Safe01(session.Participants[i].Contribution01), 0.0, 1.0);
        }

        return sum / session.Participants.Count;
    }

    private static double Jitter(CookingContext context, CookingSession session, string planId, int requirementCount)
    {
        ulong seed = SeedHelper.Combine(
            context.Seed,
            session.SessionKey + ":" + planId,
            (ulong)requirementCount + 1UL);
        return new DeterministicRandom(seed).NextDouble(-JitterAmplitude, JitterAmplitude);
    }

    private static double MaxPoisonRisk(CookingSession session)
    {
        double risk = 0.0;
        for (int i = 0; i < session.Ingredients.Count; i++)
        {
            IngredientDefinition? definition = CookingIngredientCatalog.Find(session.Ingredients[i].IngredientId);
            if (definition is not null)
            {
                risk = Math.Max(risk, Safe01(definition.PoisonRisk01));
            }
        }

        return risk;
    }

    private static CookingResult Finish(
        CookingSession session,
        int outputQuantity,
        int outputItemId,
        double shelfLifeHours,
        CookingQuality quality,
        double score,
        bool poisoned,
        double ingredientRisk,
        CookingQualityProfile profile,
        double fuel)
    {
        var effects = new List<CookingEffect>(profile.Effects.Count + 1);
        for (int i = 0; i < profile.Effects.Count; i++)
        {
            effects.Add(profile.Effects[i]);
        }

        bool alreadyPoison = false;
        for (int i = 0; i < effects.Count; i++)
        {
            if (effects[i].Kind == CookingEffectKind.Poison)
            {
                alreadyPoison = true;
                break;
            }
        }

        if (poisoned && !alreadyPoison)
        {
            double magnitude = 8.0 + (20.0 * Safe01(ingredientRisk));
            effects.Add(new CookingEffect(
                CookingEffectKind.Poison,
                Math.Round(magnitude, 1),
                2.0,
                "Отравление. Следующий раз мойте ингредиенты. И руки."));
        }

        int spoiled = 0;
        var consumed = new List<CookingIngredient>(session.Ingredients.Count);
        for (int i = 0; i < session.Ingredients.Count; i++)
        {
            CookingIngredient ingredient = session.Ingredients[i];
            consumed.Add(ingredient);
            if (ingredient.IsSpoiled)
            {
                spoiled += Math.Max(0, ingredient.Quantity);
            }
        }

        string message = CompletionMessage(quality, poisoned) + profile.Description;
        return new CookingResult(
            true,
            CookingFailureCode.None,
            quality,
            Math.Round(score, 4),
            profile.Name,
            profile.Description,
            Math.Max(1, outputQuantity),
            outputItemId,
            effects,
            poisoned || alreadyPoison,
            consumed,
            spoiled,
            Math.Max(0.0, fuel),
            Math.Max(0.0, session.ElapsedSeconds),
            Math.Max(0.0, shelfLifeHours),
            message);
    }

    private static string CompletionMessage(CookingQuality quality, bool poisoned)
    {
        string baseMessage = quality switch
        {
            CookingQuality.Masterpiece => "Шедевр. Даже «Архи-16» завидует. ",
            CookingQuality.Normal => "Нормально. Съедобно. Живы. ",
            _ => "Полная срань. Но калории всё равно есть. ",
        };

        return poisoned ? baseMessage + "И это ещё и отравлено. " : baseMessage;
    }

    private static double Safe01(double value) => double.IsFinite(value) ? Math.Clamp(value, 0.0, 1.0) : 0.0;
}