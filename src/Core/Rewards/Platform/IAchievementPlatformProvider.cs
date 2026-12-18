namespace DarkSpace.Core.Rewards.Platform;

/// <summary>
/// Провайдер достижений внешней платформы (Xbox/Steam-подобной).
/// </summary>
/// <remarks>
/// <para>
/// Контракт неблокирующий и вызывается из игрового потока: <see cref="BeginAward"/> только
/// регистрирует заявку, а <see cref="PollAward"/> опрашивает её состояние. Провайдер может
/// бросать исключения и возвращать отказ — <see cref="AchievementSubmissionQueue"/> изолирует
/// ошибки, освобождает слот и продолжает обслуживать остальные заявки.
/// </para>
/// <para>
/// Реализация не должна использовать системные часы и случайность для решений: порядок и
/// результат определяются вызовами очереди, а не рантаймом.
/// </para>
/// </remarks>
public interface IAchievementPlatformProvider
{
    /// <summary>
    /// Начинает отправку достижения на платформу.
    /// </summary>
    /// <param name="award">Заявка с индексом и стабильным идентификатором.</param>
    /// <returns><see langword="true"/>, если платформа приняла заявку; иначе — отказ.</returns>
    bool BeginAward(AchievementAward award);

    /// <summary>
    /// Опрашивает состояние ранее принятой заявки.
    /// </summary>
    /// <param name="award">Заявка, которую вернула очередь.</param>
    /// <returns>Текущий статус обработки.</returns>
    AchievementAwardStatus PollAward(AchievementAward award);
}