using System;
using System.Collections.Generic;

namespace DarkSpace.Core.PhysicsTheory;

/// <summary>Детерминированная оценка научных мини-игр.</summary>
/// <remarks>
/// Качество прохождения (0..1) превращается в оценку 0..5, награда масштабируется от
/// минимальной успешной оценки к максимальной, авария при провале определяется хешем от
/// идентификатора активности и номера попытки. Никакой случайности, времени или культуры.
/// </remarks>
public static class TheoryLabScoring
{
    /// <summary>Максимальная оценка мини-игры.</summary>
    public const int MaximumGrade = 5;

    /// <summary>Прижимает качество прохождения к диапазону [0; 1].</summary>
    /// <param name="performance">Исходное качество; неконечное значение считается нулём.</param>
    /// <returns>Безопасное качество.</returns>
    public static double ClampPerformance(double performance)
        => double.IsFinite(performance) ? Math.Clamp(performance, 0.0, 1.0) : 0.0;

    /// <summary>Превращает качество прохождения в оценку 0..5.</summary>
    /// <param name="performance">Качество прохождения.</param>
    /// <returns>Оценка; 1.0 даёт 5, 0.999 — 4.</returns>
    public static int GradeFor(double performance)
    {
        double clamped = ClampPerformance(performance);
        if (clamped >= 1.0)
        {
            return MaximumGrade;
        }

        return Math.Clamp((int)(clamped * MaximumGrade), 0, MaximumGrade - 1);
    }

    /// <summary>Оценивает прохождение мини-игры и считает награду или штраф.</summary>
    /// <param name="activity">Описание активности.</param>
    /// <param name="performance">Качество прохождения 0..1.</param>
    /// <param name="attemptIndex">Номер попытки для детерминированной аварии.</param>
    /// <returns>Результат с оценкой, наградой и возможной аварией.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="activity"/> равен <see langword="null"/>.</exception>
    public static TheoryLabOutcome Evaluate(
        TheoryLabActivity activity,
        double performance,
        int attemptIndex = 0)
    {
        ArgumentNullException.ThrowIfNull(activity);
        double clamped = ClampPerformance(performance);
        int grade = GradeFor(clamped);
        int minimum = Math.Clamp(activity.MinimumGrade, 0, MaximumGrade);
        bool success = grade >= minimum && minimum > 0;
        double factor = success ? (grade - minimum + 1) / (double)(MaximumGrade - minimum + 1) : 0.0;

        double credits = success ? Round(activity.Reward.Credits * factor) : 0.0;
        double data = success ? Round(activity.Reward.DataPoints * factor) : 0.0;
        int understanding = success && activity.Reward.UnderstandingGain > 0
            ? Math.Max(
                1,
                (int)Math.Round(activity.Reward.UnderstandingGain * factor, MidpointRounding.AwayFromZero))
            : 0;
        int artifacts = success && grade == MaximumGrade ? Math.Max(0, activity.Reward.Artifacts) : 0;
        IReadOnlyList<string> blueprints = success && grade == MaximumGrade
            ? activity.Reward.Blueprints
            : Array.Empty<string>();

        bool accident = !success
            && TheoryHash.Roll(activity.Id + ":fail", attemptIndex, activity.FailureChance);
        TheoryLabPenalty? penalty = accident ? activity.Penalty : null;
        TheoryRiskLevel risk = accident ? activity.Penalty.Severity : TheoryRiskLevel.None;

        return new TheoryLabOutcome(
            activity.Id,
            success,
            grade,
            clamped,
            credits,
            data,
            artifacts,
            understanding,
            blueprints,
            accident,
            risk,
            penalty);
    }

    /// <summary>Начисляет понимание первой связанной теории активности.</summary>
    /// <param name="activity">Описание активности.</param>
    /// <param name="outcome">Результат прохождения.</param>
    /// <param name="progress">Прогресс, который будет изменён.</param>
    /// <returns>Новый уровень понимания или текущий, если начислять нечего.</returns>
    /// <exception cref="ArgumentNullException">Если любой аргумент равен <see langword="null"/>.</exception>
    public static int ApplyUnderstanding(
        TheoryLabActivity activity,
        TheoryLabOutcome outcome,
        TheoryProgress progress)
    {
        ArgumentNullException.ThrowIfNull(activity);
        ArgumentNullException.ThrowIfNull(outcome);
        ArgumentNullException.ThrowIfNull(progress);
        if (outcome.UnderstandingGain <= 0 || activity.RelatedTheoryIds.Count == 0)
        {
            return 0;
        }

        return progress.Study(activity.RelatedTheoryIds[0], outcome.UnderstandingGain);
    }

    private static double Round(double value)
        => double.IsFinite(value) ? Math.Round(value, 2, MidpointRounding.AwayFromZero) : 0.0;
}