using System;

namespace DarkSpace.Core.PhysicsTheory;

/// <summary>Стоимость узла древа исследований: кредиты, данные, артефакты и игровое время.</summary>
/// <remarks>
/// Значения прижимаются к неотрицательным и конечным при создании. Стоимость — только
/// данные: модуль не списывает кредиты из экономики мира, а принимает бюджет вызывающей стороны.
/// </remarks>
public readonly record struct TheoryCost
{
    /// <summary>Создаёт стоимость с клампом отрицательных и неконечных значений.</summary>
    /// <param name="credits">Стоимость в кредитах.</param>
    /// <param name="dataPoints">Стоимость в научных данных.</param>
    /// <param name="artifacts">Стоимость в артефактах.</param>
    /// <param name="gameSeconds">Стоимость в игровых секундах исследования.</param>
    public TheoryCost(double credits, double dataPoints, int artifacts, double gameSeconds)
    {
        Credits = Sanitize(credits);
        DataPoints = Sanitize(dataPoints);
        Artifacts = Math.Max(0, artifacts);
        GameSeconds = Sanitize(gameSeconds);
    }

    /// <summary>Стоимость в кредитах.</summary>
    public double Credits { get; }

    /// <summary>Стоимость в научных данных.</summary>
    public double DataPoints { get; }

    /// <summary>Стоимость в артефактах.</summary>
    public int Artifacts { get; }

    /// <summary>Стоимость в игровых секундах исследования.</summary>
    public double GameSeconds { get; }

    /// <summary>Бесплатный узел.</summary>
    public static TheoryCost Free => new(0.0, 0.0, 0, 0.0);

    /// <summary>Стоимость равна нулю по всем статьям.</summary>
    public bool IsFree => Credits == 0.0 && DataPoints == 0.0 && Artifacts == 0 && GameSeconds == 0.0;

    /// <summary>Прижимает значение к неотрицательному конечному диапазону.</summary>
    /// <param name="value">Исходное значение.</param>
    /// <returns>Безопасное значение.</returns>
    public static double Sanitize(double value) => double.IsFinite(value) ? Math.Max(0.0, value) : 0.0;
}

/// <summary>Доступный бюджет исследования, который передаёт вызывающая сторона.</summary>
/// <remarks>
/// Бюджет отделён от экономики мира: Phase 0 не знает о кредитах игрока, складах и времени
/// симуляции. Разблокировка узла списывает стоимость из переданного бюджета и возвращает остаток.
/// </remarks>
public readonly record struct TheoryBudget
{
    /// <summary>Создаёт бюджет с клампом отрицательных и неконечных значений.</summary>
    /// <param name="credits">Доступные кредиты.</param>
    /// <param name="dataPoints">Доступные научные данные.</param>
    /// <param name="artifacts">Доступные артефакты.</param>
    /// <param name="gameSeconds">Доступное игровое время.</param>
    public TheoryBudget(double credits, double dataPoints, int artifacts, double gameSeconds)
    {
        Credits = TheoryCost.Sanitize(credits);
        DataPoints = TheoryCost.Sanitize(dataPoints);
        Artifacts = Math.Max(0, artifacts);
        GameSeconds = TheoryCost.Sanitize(gameSeconds);
    }

    /// <summary>Доступные кредиты.</summary>
    public double Credits { get; }

    /// <summary>Доступные научные данные.</summary>
    public double DataPoints { get; }

    /// <summary>Доступные артефакты.</summary>
    public int Artifacts { get; }

    /// <summary>Доступное игровое время.</summary>
    public double GameSeconds { get; }

    /// <summary>Пустой бюджет.</summary>
    public static TheoryBudget Zero => new(0.0, 0.0, 0, 0.0);

    /// <summary>Хватает ли бюджета на указанную стоимость.</summary>
    /// <param name="cost">Проверяемая стоимость.</param>
    /// <returns><see langword="true"/>, если всех статей достаточно.</returns>
    public bool Covers(TheoryCost cost)
        => Credits >= cost.Credits
            && DataPoints >= cost.DataPoints
            && Artifacts >= cost.Artifacts
            && GameSeconds >= cost.GameSeconds;

    /// <summary>Списывает стоимость и возвращает остаток.</summary>
    /// <param name="cost">Списываемая стоимость.</param>
    /// <returns>Новый бюджет без списанных статей.</returns>
    /// <exception cref="InvalidOperationException">Если бюджета недостаточно.</exception>
    public TheoryBudget Spend(TheoryCost cost)
    {
        if (!Covers(cost))
        {
            throw new InvalidOperationException("Бюджета недостаточно для списания стоимости исследования.");
        }

        return new TheoryBudget(
            Credits - cost.Credits,
            DataPoints - cost.DataPoints,
            Artifacts - cost.Artifacts,
            GameSeconds - cost.GameSeconds);
    }
}