using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Alchemy;

/// <summary>
/// Детерминированный движок алхимических опытов: проверка условий, бросок, качество, побочные эффекты.
/// </summary>
/// <remarks>
/// <para>
/// Опыт зависит только от правила/рецепта, окружения и явного сида. Системный ГПСЧ, часы и
/// строковые хеши не используются: одинаковый сид всегда даёт одинаковый
/// <see cref="AlchemyResult"/>. Порядок проверок условий фиксирован:
/// температура → давление → катализатор → энергия → чистота.
/// </para>
/// <para>
/// Формулы Phase 0 (документированы в <c>docs/alchemy-phase0.md</c>):
/// <c>chance = clamp(Base · (0.65 + 0.20·purityFactor + 0.15·energyFactor) + 0.10·tempFit − 0.05, 0.02, 0.99)</c>,
/// <c>quality = clamp(0.20 + 0.35·purity + 0.25·energy + 0.20·tempFit + QualityBonus, 0.05, 1)</c>.
/// Бросок успеха всегда потребляет три значения ГПСЧ (успех, побочный эффект, взрыв), поэтому
/// добавление новых проверок не сдвигает последовательность.
/// </para>
/// </remarks>
public static class AlchemyEngine
{
    /// <summary>Проверяет условия правила без броска и без расхода реагентов.</summary>
    /// <param name="rule">Правило.</param>
    /// <param name="environment">Окружение опыта.</param>
    /// <returns><see cref="AlchemyErrorCode.None"/>, если опыт возможен, иначе первый код отказа.</returns>
    /// <exception cref="ArgumentNullException">Правило или окружение равно <see langword="null"/>.</exception>
    public static AlchemyErrorCode CheckConditions(AlchemyRule rule, AlchemyEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentNullException.ThrowIfNull(environment);

        AlchemyEnvironment env = environment.Clamped();
        if (env.TemperatureK < rule.MinTemperatureK || env.TemperatureK > rule.MaxTemperatureK)
        {
            return AlchemyErrorCode.TemperatureOutOfRange;
        }

        if (env.PressureKPa < rule.MinPressureKPa)
        {
            return AlchemyErrorCode.PressureTooLow;
        }

        if (!env.MatchesCatalyst(rule.CatalystId))
        {
            return AlchemyErrorCode.CatalystMismatch;
        }

        if (env.Energy01 < rule.MinEnergy01)
        {
            return AlchemyErrorCode.NotEnoughEnergy;
        }

        if (env.Purity01 < rule.MinPurity01)
        {
            return AlchemyErrorCode.InsufficientPurity;
        }

        return AlchemyErrorCode.None;
    }

    /// <summary>
    /// Выполняет опыт по правилу: проверяет условия, бросает кости и возвращает результат.
    /// </summary>
    /// <param name="rule">Правило сочетания.</param>
    /// <param name="environment">Окружение опыта (клампы применяются внутри).</param>
    /// <param name="seed">Сид опыта; одинаковый сид даёт одинаковый результат.</param>
    /// <exception cref="ArgumentNullException">Правило или окружение равно <see langword="null"/>.</exception>
    /// <exception cref="AlchemyException">Данные правила некорректны (выход за 0..1 и т. п.).</exception>
    public static AlchemyResult Evaluate(AlchemyRule rule, AlchemyEnvironment environment, ulong seed)
    {
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentNullException.ThrowIfNull(environment);
        ValidateRule(rule);

        AlchemyEnvironment env = environment.Clamped();
        AlchemyErrorCode condition = CheckConditions(rule, env);
        if (condition != AlchemyErrorCode.None)
        {
            return AlchemyResult.Reject(condition, DescribeCondition(condition, rule, env), rule.Id);
        }

        var random = new DeterministicRandom(seed);
        double successRoll = random.NextDouble();
        double sideEffectRoll = random.NextDouble();
        double explosionRoll = random.NextDouble();

        double purityFactor = Normalize(env.Purity01, rule.MinPurity01);
        double energyFactor = Normalize(env.Energy01, rule.MinEnergy01);
        double temperatureFit = TemperatureFit(rule, env.TemperatureK);
        double chance = Math.Clamp(
            (rule.BaseSuccessChance01 * (0.65 + (0.20 * purityFactor) + (0.15 * energyFactor)))
            + (0.10 * temperatureFit)
            - 0.05,
            0.02,
            0.99);
        double quality = Math.Clamp(
            0.20 + (0.35 * env.Purity01) + (0.25 * env.Energy01) + (0.20 * temperatureFit) + rule.QualityBonus,
            0.05,
            1.0);
        int rollBasisPoints = Math.Clamp((int)Math.Round(successRoll * 10_000.0), 0, 9_999);

        bool exploding = explosionRoll < rule.ExplosionRisk01;
        bool sideEffects = sideEffectRoll < rule.Risk01;
        IReadOnlyList<string> effects = sideEffects ? BuildSideEffects(rule) : Array.Empty<string>();

        if (exploding)
        {
            double pressure = Math.Min(
                AlchemyLimits.MaxExplosionPressureKPa,
                AlchemyLimits.ExplosionPressureBaseKPa + (successRoll * 700.0));
            var blastEffects = new List<string>(effects.Count + 1);
            for (int i = 0; i < effects.Count; i++)
            {
                blastEffects.Add(effects[i]);
            }

            blastEffects.Add("blast");
            return new AlchemyResult
            {
                IsSuccess = false,
                Outcome = AlchemyOutcome.Explosion,
                ErrorCode = AlchemyErrorCode.Exploded,
                RuleId = rule.Id,
                OutputQuality01 = 0.0,
                OutputQuantity = 0,
                Risk01 = rule.Risk01,
                RollBasisPoints = rollBasisPoints,
                ExplosionPressureKPa = Math.Round(pressure, 1),
                SideEffectIds = blastEffects,
                Message = string.Create(
                    CultureInfo.InvariantCulture,
                    $"Взрыв при опыте «{rule.DisplayName}»: {pressure:0.0} кПа."),
            };
        }

        if (successRoll <= chance)
        {
            bool partial = effects.Count > 0;
            double resultQuality = partial ? quality * 0.6 : quality;
            return new AlchemyResult
            {
                IsSuccess = true,
                Outcome = partial ? AlchemyOutcome.PartialSuccess : AlchemyOutcome.Success,
                ErrorCode = AlchemyErrorCode.None,
                RuleId = rule.Id,
                OutputElement = rule.Output,
                OutputQuality01 = Math.Round(Math.Clamp(resultQuality, 0.0, 1.0), 3),
                OutputQuantity = 1,
                Risk01 = rule.Risk01,
                RollBasisPoints = rollBasisPoints,
                SideEffectIds = effects,
                Message = partial
                    ? string.Create(CultureInfo.InvariantCulture, $"Опыт «{rule.DisplayName}» удался с побочным эффектом.")
                    : string.Create(CultureInfo.InvariantCulture, $"Опыт «{rule.DisplayName}» удался."),
            };
        }

        if (effects.Count > 0)
        {
            return new AlchemyResult
            {
                IsSuccess = false,
                Outcome = AlchemyOutcome.SideEffect,
                ErrorCode = AlchemyErrorCode.FailedRoll,
                RuleId = rule.Id,
                OutputQuality01 = 0.0,
                OutputQuantity = 0,
                Risk01 = rule.Risk01,
                RollBasisPoints = rollBasisPoints,
                SideEffectIds = effects,
                Message = string.Create(
                    CultureInfo.InvariantCulture,
                    $"Опыт «{rule.DisplayName}» не удался и дал побочный эффект."),
            };
        }

        return new AlchemyResult
        {
            IsSuccess = false,
            Outcome = AlchemyOutcome.Failure,
            ErrorCode = AlchemyErrorCode.FailedRoll,
            RuleId = rule.Id,
            OutputQuality01 = 0.0,
            OutputQuantity = 0,
            Risk01 = rule.Risk01,
            RollBasisPoints = rollBasisPoints,
            Message = string.Create(CultureInfo.InvariantCulture, $"Опыт «{rule.DisplayName}» не удался."),
        };
    }

    /// <summary>
    /// Выполняет рецепт: проверяет ингредиенты, объединяет условия правила и рецепта, делает опыт.
    /// </summary>
    /// <param name="recipe">Рецепт.</param>
    /// <param name="available">Доступные количества стихий (ключ — стихия, значение — единицы).</param>
    /// <param name="environment">Окружение опыта.</param>
    /// <param name="seed">Сид опыта.</param>
    /// <exception cref="ArgumentNullException">Рецепт или словарь доступных стихий равен <see langword="null"/>.</exception>
    /// <exception cref="AlchemyException">Рецепт или правило содержат некорректные данные.</exception>
    public static AlchemyResult Craft(
        AlchemyRecipe recipe,
        IReadOnlyDictionary<AlchemyElement, int> available,
        AlchemyEnvironment environment,
        ulong seed)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        ArgumentNullException.ThrowIfNull(available);
        ArgumentNullException.ThrowIfNull(environment);
        ValidateRecipe(recipe);

        AlchemyRule? rule = AlchemyRuleCatalog.FindById(recipe.RuleId);
        if (rule is null)
        {
            return AlchemyResult.Reject(
                AlchemyErrorCode.UnknownRule,
                string.Create(CultureInfo.InvariantCulture, $"Неизвестное правило рецепта: {recipe.RuleId}."),
                recipeId: recipe.Id);
        }

        var missing = new List<AlchemyElement>();
        for (int i = 0; i < recipe.Ingredients.Count; i++)
        {
            AlchemyIngredient ingredient = recipe.Ingredients[i];
            int have = available.TryGetValue(ingredient.Element, out int count) ? count : 0;
            if (have < ingredient.Count)
            {
                missing.Add(ingredient.Element);
            }
        }

        if (missing.Count > 0)
        {
            return AlchemyResult.Reject(
                AlchemyErrorCode.MissingIngredients,
                string.Create(CultureInfo.InvariantCulture, $"Для рецепта «{recipe.DisplayName}» не хватает реагентов."),
                rule.Id,
                recipe.Id) with
            {
                MissingElements = missing,
            };
        }

        AlchemyRule effective = MergeConditions(rule, recipe);
        AlchemyResult result = Evaluate(effective, environment, seed);
        if (!IsAttempt(result))
        {
            // Условия не выполнены: опыт не состоялся, реагенты не тратятся.
            return result with
            {
                RecipeId = recipe.Id,
                Message = string.Create(CultureInfo.InvariantCulture, $"{recipe.DisplayName}: {result.Message}"),
            };
        }

        var consumed = new Dictionary<AlchemyElement, int>(recipe.Ingredients.Count);
        for (int i = 0; i < recipe.Ingredients.Count; i++)
        {
            AlchemyIngredient ingredient = recipe.Ingredients[i];
            consumed[ingredient.Element] = consumed.TryGetValue(ingredient.Element, out int current)
                ? current + ingredient.Count
                : ingredient.Count;
        }

        int quantity = result.Outcome switch
        {
            AlchemyOutcome.Success => recipe.OutputQuantity,
            AlchemyOutcome.PartialSuccess => Math.Max(1, recipe.OutputQuantity / 2),
            _ => 0,
        };

        return result with
        {
            RecipeId = recipe.Id,
            Consumed = consumed,
            OutputQuantity = quantity,
            Message = string.Create(CultureInfo.InvariantCulture, $"{recipe.DisplayName}: {result.Message}"),
        };
    }

    private static bool IsAttempt(AlchemyResult result)
        => result.ErrorCode is AlchemyErrorCode.None or AlchemyErrorCode.FailedRoll or AlchemyErrorCode.Exploded;

    private static AlchemyRule MergeConditions(AlchemyRule rule, AlchemyRecipe recipe)
        => rule with
        {
            School = recipe.School,
            MinTemperatureK = recipe.MinTemperatureK ?? rule.MinTemperatureK,
            MaxTemperatureK = recipe.MaxTemperatureK ?? rule.MaxTemperatureK,
            MinPressureKPa = recipe.MinPressureKPa is { } pressure
                ? Math.Max(rule.MinPressureKPa, pressure)
                : rule.MinPressureKPa,
            CatalystId = string.IsNullOrWhiteSpace(recipe.CatalystId) ? rule.CatalystId : recipe.CatalystId,
            MinEnergy01 = recipe.MinEnergy01 is { } energy ? Math.Max(rule.MinEnergy01, energy) : rule.MinEnergy01,
            MinPurity01 = recipe.MinPurity01 is { } purity ? Math.Max(rule.MinPurity01, purity) : rule.MinPurity01,
            BaseSuccessChance01 = Math.Clamp(
                rule.BaseSuccessChance01 * (1.0 - (0.5 * AlchemyLimits.Clamp01(recipe.Difficulty01))),
                0.02,
                0.99),
            RarityShift = rule.RarityShift + recipe.OutputRarityShift,
        };

    private static double Normalize(double value, double minimum)
    {
        double span = 1.0 - minimum;
        if (span <= 1.0e-9)
        {
            return 1.0;
        }

        return Math.Clamp((value - minimum) / span, 0.0, 1.0);
    }

    private static double TemperatureFit(AlchemyRule rule, double temperatureK)
    {
        double center;
        double halfRange;
        if (rule.HasFiniteTemperatureRange)
        {
            center = (rule.MinTemperatureK + rule.MaxTemperatureK) * 0.5;
            halfRange = Math.Max(1.0, (rule.MaxTemperatureK - rule.MinTemperatureK) * 0.5);
        }
        else
        {
            center = rule.MinTemperatureK;
            halfRange = Math.Max(1.0, rule.MinTemperatureK * 0.5);
        }

        return 1.0 - Math.Min(1.0, Math.Abs(temperatureK - center) / halfRange);
    }

    private static IReadOnlyList<string> BuildSideEffects(AlchemyRule rule)
    {
        if (rule.SideEffectIds.Count > 0)
        {
            return rule.SideEffectIds;
        }

        return ["alchemical-residue"];
    }

    private static string DescribeCondition(
        AlchemyErrorCode code,
        AlchemyRule rule,
        AlchemyEnvironment environment)
        => code switch
        {
            AlchemyErrorCode.TemperatureOutOfRange => string.Create(
                CultureInfo.InvariantCulture,
                $"Температура {environment.TemperatureK:0.##} К вне диапазона правила «{rule.DisplayName}»."),
            AlchemyErrorCode.PressureTooLow => string.Create(
                CultureInfo.InvariantCulture,
                $"Давление {environment.PressureKPa:0.##} кПа ниже требуемого для «{rule.DisplayName}»."),
            AlchemyErrorCode.CatalystMismatch => string.Create(
                CultureInfo.InvariantCulture,
                $"Для «{rule.DisplayName}» нужен катализатор «{rule.CatalystId}»."),
            AlchemyErrorCode.NotEnoughEnergy => string.Create(
                CultureInfo.InvariantCulture,
                $"Недостаточно энергии для «{rule.DisplayName}»."),
            AlchemyErrorCode.InsufficientPurity => string.Create(
                CultureInfo.InvariantCulture,
                $"Недостаточная чистота реагентов для «{rule.DisplayName}»."),
            _ => $"Опыт «{rule.DisplayName}» невозможен.",
        };

    private static void ValidateRule(AlchemyRule rule)
    {
        if (string.IsNullOrWhiteSpace(rule.Id))
        {
            throw new AlchemyException(AlchemyErrorCode.InvalidInput, "Правило без идентификатора.");
        }

        if (!double.IsFinite(rule.MinTemperatureK)
            || rule.MinTemperatureK < AlchemyLimits.MinTemperatureK
            || (rule.HasFiniteTemperatureRange && rule.MaxTemperatureK < rule.MinTemperatureK))
        {
            throw new AlchemyException(
                AlchemyErrorCode.InvalidInput,
                string.Create(CultureInfo.InvariantCulture, $"Некорректный температурный диапазон правила {rule.Id}."));
        }

        if (!IsFraction(rule.BaseSuccessChance01)
            || !IsFraction(rule.Risk01)
            || !IsFraction(rule.ExplosionRisk01)
            || !IsFraction(rule.MinEnergy01)
            || !IsFraction(rule.MinPurity01))
        {
            throw new AlchemyException(
                AlchemyErrorCode.InvalidInput,
                string.Create(CultureInfo.InvariantCulture, $"Доли правила {rule.Id} должны быть в диапазоне 0..1."));
        }
    }

    private static void ValidateRecipe(AlchemyRecipe recipe)
    {
        if (string.IsNullOrWhiteSpace(recipe.Id))
        {
            throw new AlchemyException(AlchemyErrorCode.InvalidInput, "Рецепт без идентификатора.");
        }

        if (recipe.Ingredients.Count == 0)
        {
            throw new AlchemyException(
                AlchemyErrorCode.InvalidInput,
                string.Create(CultureInfo.InvariantCulture, $"У рецепта {recipe.Id} нет ингредиентов."));
        }

        for (int i = 0; i < recipe.Ingredients.Count; i++)
        {
            if (recipe.Ingredients[i].Count <= 0)
            {
                throw new AlchemyException(
                    AlchemyErrorCode.InvalidAmount,
                    string.Create(CultureInfo.InvariantCulture, $"У рецепта {recipe.Id} некорректное количество."));
            }
        }

        if (!IsFraction(recipe.Difficulty01) || recipe.OutputQuantity <= 0)
        {
            throw new AlchemyException(
                AlchemyErrorCode.InvalidInput,
                string.Create(CultureInfo.InvariantCulture, $"У рецепта {recipe.Id} некорректные сложность или выход."));
        }
    }

    private static bool IsFraction(double value) => double.IsFinite(value) && value >= 0.0 && value <= 1.0;
}