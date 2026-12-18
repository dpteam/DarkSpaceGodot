using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Rendering.ShaderPresets;

/// <summary>
/// Результат импорта JSON-каталога пресетов.
/// </summary>
public sealed class ShaderPresetImportResult
{
    /// <summary>Создаёт результат импорта.</summary>
    /// <param name="schema">Прочитанная версия схемы (для отсутствующей — <c>1</c>).</param>
    /// <param name="presets">Успешно прочитанные пресеты в порядке документа.</param>
    /// <param name="warnings">Предупреждения о терпимых правках и пропусках.</param>
    /// <param name="succeeded">Документ разобран и дал хотя бы один пресет.</param>
    public ShaderPresetImportResult(
        int schema,
        IReadOnlyList<ShaderPresetDefinition> presets,
        IReadOnlyList<string> warnings,
        bool succeeded)
    {
        Schema = schema;
        Presets = presets;
        Warnings = warnings;
        Succeeded = succeeded;
    }

    /// <summary>Прочитанная версия схемы.</summary>
    public int Schema { get; }

    /// <summary>Прочитанные пресеты.</summary>
    public IReadOnlyList<ShaderPresetDefinition> Presets { get; }

    /// <summary>Предупреждения импорта (неизвестные поля/пресеты, зажатые диапазоны).</summary>
    public IReadOnlyList<string> Warnings { get; }

    /// <summary>Импорт дал пригодный каталог.</summary>
    public bool Succeeded { get; }
}