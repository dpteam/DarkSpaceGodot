using System.Collections.Generic;

namespace DarkSpace.Core.Rendering.ShaderPresets;

/// <summary>
/// Результат <see cref="ShaderPresetCatalog.Validate"/>: список проблем и их текстовая сводка.
/// </summary>
public sealed class ShaderPresetValidationResult
{
    /// <summary>Создаёт результат с фиксированным списком проблем.</summary>
    /// <param name="issues">Найденные проблемы (пустой список — каталог корректен).</param>
    public ShaderPresetValidationResult(IReadOnlyList<ShaderPresetIssue> issues)
    {
        Issues = issues;
    }

    /// <summary>Найденные проблемы в порядке проверки.</summary>
    public IReadOnlyList<ShaderPresetIssue> Issues { get; }

    /// <summary>Каталог корректен (проблем нет).</summary>
    public bool IsValid => Issues.Count == 0;

    /// <summary>Собирает проблемы в одну строку через перевод строки.</summary>
    /// <returns>Текст проблем; пустая строка, если проблем нет.</returns>
    public override string ToString()
    {
        var builder = new System.Text.StringBuilder();
        foreach (ShaderPresetIssue issue in Issues)
        {
            if (builder.Length > 0)
            {
                builder.Append('\n');
            }

            builder.Append(issue);
        }

        return builder.ToString();
    }
}