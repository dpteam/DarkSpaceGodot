namespace DarkSpace.Core.Text;

/// <summary>
/// Проверяющий для одиночной игры и офлайн-режима: сервис всегда недоступен, проверка не
/// запускается, текст остаётся редактируемым. Никакой сети и никаких таймеров.
/// </summary>
public sealed class OfflineModerationChecker : ITextModerationChecker
{
    /// <summary>Единственный экземпляр: состояние у проверяющего отсутствует.</summary>
    public static OfflineModerationChecker Instance { get; } = new();

    /// <inheritdoc />
    public bool IsOnline => false;

    /// <inheritdoc />
    /// <remarks>Офлайн-проверка ничего не делает и callback не вызывает.</remarks>
    public void BeginCheck(UserText target, Action<TextModerationResult> completed)
    {
        // Намеренно пусто: офлайн-режим не имеет вердикта, модель остаётся неверифицированной.
    }

    /// <inheritdoc />
    public void EndCheck(UserText target)
    {
        // Отменять нечего.
    }
}
