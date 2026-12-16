using System;

namespace DarkSpace.Core.Rewards;

/// <summary>
/// Одно условие достижения: сравнение метрики выбранной области с порогом.
/// </summary>
/// <param name="Scope">Область чтения счётчика.</param>
/// <param name="Metric">Метрика счётчика.</param>
/// <param name="Comparison">Вид сравнения.</param>
/// <param name="Threshold">Порог сравнения.</param>
public sealed record AchievementClause(
    AchievementScope Scope,
    AchievementMetric Metric,
    AchievementComparison Comparison,
    long Threshold)
{
    /// <summary>
    /// Проверяет, совместимы ли область и метрика, а также корректен ли порог.
    /// </summary>
    /// <param name="error">Текст ошибки или пустая строка, если условие корректно.</param>
    /// <returns><see langword="true"/>, если условие валидно.</returns>
    public bool IsValid(out string error)
    {
        if (!Enum.IsDefined(Scope))
        {
            error = $"Неизвестная область условия: {Scope}.";
            return false;
        }

        if (!Enum.IsDefined(Metric))
        {
            error = $"Неизвестная метрика условия: {Metric}.";
            return false;
        }

        bool runMetric = AchievementEvaluator.IsRunMetric(Metric);
        if (Scope == AchievementScope.Run && !runMetric)
        {
            error = $"Метрика {Metric} не является рейсовой, но указана область Run.";
            return false;
        }

        if (Scope == AchievementScope.Lifetime && runMetric)
        {
            error = $"Метрика {Metric} является рейсовой, но указана область Lifetime.";
            return false;
        }

        if (!Enum.IsDefined(Comparison))
        {
            error = $"Неизвестное сравнение условия: {Comparison}.";
            return false;
        }

        if (Comparison == AchievementComparison.AtLeast && Threshold <= 0)
        {
            error = $"Порог AtLeast должен быть больше нуля: {Threshold}.";
            return false;
        }

        if (Comparison != AchievementComparison.AtLeast && Threshold < 0)
        {
            error = $"Порог {Comparison} не может быть отрицательным: {Threshold}.";
            return false;
        }

        error = string.Empty;
        return true;
    }
}
