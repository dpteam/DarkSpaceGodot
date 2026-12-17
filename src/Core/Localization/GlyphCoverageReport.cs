using System;
using System.Collections.Generic;
using System.Text;

namespace DarkSpace.Core.Localization;

/// <summary>
/// Результат проверки покрытия шрифта для одного языка.
/// </summary>
public sealed class GlyphCoverageReport
{
    /// <summary>Создаёт отчёт о покрытии.</summary>
    /// <param name="fontName">Имя проверяемого шрифта/профиля.</param>
    /// <param name="language">Язык.</param>
    /// <param name="requiredCodepoints">Число обязательных кодпоинтов языка.</param>
    /// <param name="missingCodepoints">Отсутствующие кодпоинты в возрастающем порядке.</param>
    public GlyphCoverageReport(
        string fontName,
        GameLanguage language,
        int requiredCodepoints,
        IReadOnlyList<int> missingCodepoints)
    {
        FontName = fontName;
        Language = language;
        RequiredCount = requiredCodepoints;
        MissingCodepoints = missingCodepoints;
    }

    /// <summary>Имя шрифта/профиля.</summary>
    public string FontName { get; }

    /// <summary>Проверенный язык.</summary>
    public GameLanguage Language { get; }

    /// <summary>Сколько кодпоинтов требуется языку.</summary>
    public int RequiredCount { get; }

    /// <summary>Отсутствующие кодпоинты (отсортированы по возрастанию).</summary>
    public IReadOnlyList<int> MissingCodepoints { get; }

    /// <summary>Полностью ли шрифт покрывает язык.</summary>
    public bool Complete => MissingCodepoints.Count == 0;

    /// <summary>Число отсутствующих глифов.</summary>
    public int MissingCount => MissingCodepoints.Count;

    /// <summary>Отсутствующие символы одной строкой (для диагностики и UI).</summary>
    public string MissingCharacters
    {
        get
        {
            if (MissingCodepoints.Count == 0)
            {
                return string.Empty;
            }

            var builder = new StringBuilder();
            for (int i = 0; i < MissingCodepoints.Count; i++)
            {
                if (i > 0)
                {
                    builder.Append(' ');
                }

                builder.Append(char.ConvertFromUtf32(MissingCodepoints[i]));
            }

            return builder.ToString();
        }
    }
}
