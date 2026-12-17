namespace DarkSpace.Core.PhysicsTheory;

/// <summary>Результат проверки или попытки разблокировки узла древа.</summary>
/// <remarks>
/// Результат неизменяем и детерминирован. При отказе <see cref="RemainingBudget"/> равен
/// переданному бюджету; при успехе — бюджету после списания стоимости узла.
/// </remarks>
public readonly record struct TheoryUnlockResult
{
    private TheoryUnlockResult(
        bool success,
        TheoryUnlockFailure failure,
        string nodeId,
        TheoryEffectFlags effects,
        TheoryBudget remainingBudget,
        bool accidentTriggered,
        TheoryRiskLevel risk)
    {
        Success = success;
        Failure = failure;
        NodeId = nodeId;
        Effects = effects;
        RemainingBudget = remainingBudget;
        AccidentTriggered = accidentTriggered;
        Risk = risk;
    }

    /// <summary>Узел разблокирован (или может быть разблокирован при проверке).</summary>
    public bool Success { get; }

    /// <summary>Причина отказа; <see cref="TheoryUnlockFailure.None"/> при успехе.</summary>
    public TheoryUnlockFailure Failure { get; }

    /// <summary>Идентификатор проверяемого узла.</summary>
    public string NodeId { get; }

    /// <summary>Суммарные эффекты прогресса после успешной разблокировки.</summary>
    public TheoryEffectFlags Effects { get; }

    /// <summary>Остаток бюджета после разблокировки.</summary>
    public TheoryBudget RemainingBudget { get; }

    /// <summary>Сработала ли детерминированная авария исследования.</summary>
    public bool AccidentTriggered { get; }

    /// <summary>Уровень риска узла.</summary>
    public TheoryRiskLevel Risk { get; }

    /// <summary>Создаёт успешный результат.</summary>
    /// <param name="nodeId">Идентификатор узла.</param>
    /// <param name="effects">Эффекты после разблокировки.</param>
    /// <param name="remainingBudget">Остаток бюджета.</param>
    /// <param name="accidentTriggered">Сработала ли авария.</param>
    /// <param name="risk">Уровень риска.</param>
    /// <exception cref="System.ArgumentNullException">Если <paramref name="nodeId"/> равен <see langword="null"/>.</exception>
    public static TheoryUnlockResult Unlocked(
        string nodeId,
        TheoryEffectFlags effects,
        TheoryBudget remainingBudget,
        bool accidentTriggered,
        TheoryRiskLevel risk)
    {
        System.ArgumentNullException.ThrowIfNull(nodeId);
        return new TheoryUnlockResult(
            true,
            TheoryUnlockFailure.None,
            nodeId,
            effects,
            remainingBudget,
            accidentTriggered,
            risk);
    }

    /// <summary>Создаёт результат отказа.</summary>
    /// <param name="failure">Причина отказа, отличная от <see cref="TheoryUnlockFailure.None"/>.</param>
    /// <param name="nodeId">Идентификатор узла.</param>
    /// <param name="remainingBudget">Бюджет без изменений.</param>
    /// <param name="risk">Уровень риска узла, если он известен.</param>
    /// <exception cref="System.ArgumentNullException">Если <paramref name="nodeId"/> равен <see langword="null"/>.</exception>
    /// <exception cref="System.ArgumentOutOfRangeException">Если причина равна <see cref="TheoryUnlockFailure.None"/>.</exception>
    public static TheoryUnlockResult Denied(
        TheoryUnlockFailure failure,
        string nodeId,
        TheoryBudget remainingBudget,
        TheoryRiskLevel risk = TheoryRiskLevel.None)
    {
        System.ArgumentNullException.ThrowIfNull(nodeId);
        if (failure == TheoryUnlockFailure.None)
        {
            throw new System.ArgumentOutOfRangeException(nameof(failure), failure, "Отказ должен иметь причину.");
        }

        return new TheoryUnlockResult(
            false,
            failure,
            nodeId,
            TheoryEffectFlags.None,
            remainingBudget,
            false,
            risk);
    }
}