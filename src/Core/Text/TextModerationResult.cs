namespace DarkSpace.Core.Text;

/// <summary>
/// Вердикт модерации одного текста. Результат приходит в callback проверяющего и применяется
/// моделью <see cref="UserText"/>.
/// </summary>
/// <param name="Verified">Текст допустим и больше не требует проверки.</param>
/// <param name="Censored">Текст недопустим: он скрывается и не сохраняется.</param>
public readonly record struct TextModerationResult(bool Verified, bool Censored)
{
    /// <summary>Текст прошёл проверку.</summary>
    public static TextModerationResult Approved { get; } = new(true, false);

    /// <summary>Текст отклонён: показывается заглушка, сам текст стирается.</summary>
    public static TextModerationResult Rejected { get; } = new(false, true);

    /// <summary>Проверка не дала вердикта (сеть недоступна, сервис ответил ошибкой).</summary>
    public static TextModerationResult Undecided { get; } = new(false, false);
}
