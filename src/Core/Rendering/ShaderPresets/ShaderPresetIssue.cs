namespace DarkSpace.Core.Rendering.ShaderPresets;

/// <summary>
/// Одна проблема валидации каталога пресетов.
/// </summary>
/// <param name="PresetKey">Ключ пресета (или <c>null</c> для проблем уровня каталога).</param>
/// <param name="Message">Текст проблемы на русском.</param>
public sealed record ShaderPresetIssue(string? PresetKey, string Message)
{
    /// <summary>Форматирует проблему в строку для логов и тестов.</summary>
    /// <returns>Строка вида «base: нет файла шейдера».</returns>
    public override string ToString()
    {
        return string.IsNullOrEmpty(PresetKey) ? Message : $"{PresetKey}: {Message}";
    }
}