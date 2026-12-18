namespace DarkSpace.Core.Interaction.MicroInteractions;

/// <summary>
/// Готовая подсказка «одно контекстное действие»: что нажать, что произойдёт и почему сейчас
/// нельзя (если нельзя).
/// </summary>
/// <param name="InteractionId">Стабильный id взаимодействия.</param>
/// <param name="Context">Контекст подсказки.</param>
/// <param name="Trigger">Способ активации.</param>
/// <param name="Title">Название объекта.</param>
/// <param name="ActionLine">Строка действия для игрока.</param>
/// <param name="FlavorLine">Детерминированная атмосферная строка.</param>
/// <param name="KeyHint">Глиф клавиши/кнопки без скобок (например, «E»).</param>
/// <param name="DistanceMeters">Расстояние до объекта в метрах.</param>
/// <param name="CooldownRemainingSeconds">Сколько секунд ещё ждать (0 — готово).</param>
/// <param name="Availability">Доступность действия.</param>
public sealed record MicroInteractionHint(
    string InteractionId,
    MicroInteractionContext Context,
    MicroInteractionTriggerKind Trigger,
    string Title,
    string ActionLine,
    string FlavorLine,
    string KeyHint,
    double DistanceMeters,
    long CooldownRemainingSeconds,
    MicroInteractionHintAvailability Availability)
{
    /// <summary>Действие доступно прямо сейчас.</summary>
    public bool Available => Availability == MicroInteractionHintAvailability.Ready;
}

/// <summary>
/// Результат попытки выполнить микро-взаимодействие. Отказ всегда содержит причину и текст —
/// молчаливых отказов нет.
/// </summary>
/// <param name="Accepted">Выполнено ли действие.</param>
/// <param name="Reason">Причина отказа (None при успехе).</param>
/// <param name="InteractionId">Стабильный id взаимодействия.</param>
/// <param name="Title">Название объекта.</param>
/// <param name="ResultText">Текст результата или объяснение отказа.</param>
/// <param name="FlavorLine">Атмосферная строка, выбранная детерминированно.</param>
/// <param name="RewardLine">Готовая строка награды (пустая, если награды нет).</param>
/// <param name="Reward">Данные награды для слоя-владельца.</param>
/// <param name="CooldownRemainingSeconds">Остаток кулдауна после попытки.</param>
public sealed record MicroInteractionOutcome(
    bool Accepted,
    MicroInteractionDenialReason Reason,
    string InteractionId,
    string Title,
    string ResultText,
    string FlavorLine,
    string RewardLine,
    MicroInteractionReward Reward,
    long CooldownRemainingSeconds);