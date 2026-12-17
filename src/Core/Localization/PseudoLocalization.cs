using System;
using System.Collections.Generic;
using System.Text;

namespace DarkSpace.Core.Localization;

/// <summary>
/// Настройки псевдолокализации для проверки вёрстки и поиска незахардкоженных строк.
/// </summary>
public sealed record PseudoLocalizationOptions
{
    /// <summary>Оборачивать результат в квадратные скобки (по умолчанию включено).</summary>
    public bool AddBrackets { get; init; } = true;

    /// <summary>Дублировать гласные для имитации удлинения перевода (по умолчанию включено).</summary>
    public bool ExpandVowels { get; init; } = true;

    /// <summary>Преобразовывать латинские согласные в диакритические варианты (по умолчанию включено).</summary>
    public bool AccentConsonants { get; init; } = true;
}

/// <summary>
/// Детерминированная псевдолокализация: заменяет ASCII-буквы акцентированными,
/// удлиняет гласные и оборачивает текст в скобки, не трогая плейсхолдеры <c>{0}</c>.
/// </summary>
/// <remarks>
/// Используется для визуальной проверки вёрстки 640×480 и обнаружения строк, которые
/// обошли каталог: любой незатронутый латинский текст на экране означает хардкод.
/// Преобразование чистое, без случайности и системной культуры.
/// </remarks>
public static class PseudoLocalization
{
    /// <summary>Открывающая скобка псевдолокализации.</summary>
    public const char OpenBracket = '[';

    /// <summary>Закрывающая скобка псевдолокализации.</summary>
    public const char CloseBracket = ']';

    private static readonly IReadOnlyDictionary<char, char> VowelMap = new Dictionary<char, char>
    {
        ['a'] = 'á', ['e'] = 'é', ['i'] = 'í', ['o'] = 'ó', ['u'] = 'ú', ['y'] = 'ý',
        ['A'] = 'Á', ['E'] = 'É', ['I'] = 'Í', ['O'] = 'Ó', ['U'] = 'Ú', ['Y'] = 'Ý',
    };

    private static readonly IReadOnlyDictionary<char, char> ConsonantMap = new Dictionary<char, char>
    {
        ['c'] = 'ç', ['n'] = 'ñ', ['s'] = 'š', ['z'] = 'ž',
        ['C'] = 'Ç', ['N'] = 'Ñ', ['S'] = 'Š', ['Z'] = 'Ž',
    };

    /// <summary>Преобразует строку в псевдолокализованный вид.</summary>
    /// <param name="text">Исходный текст (обычно английский).</param>
    /// <param name="options">Настройки; <see langword="null"/> — значения по умолчанию.</param>
    /// <returns>Псевдолокализованная строка.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> равен <see langword="null"/>.</exception>
    public static string Transform(string text, PseudoLocalizationOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        PseudoLocalizationOptions active = options ?? new PseudoLocalizationOptions();
        var builder = new StringBuilder(text.Length + 8);
        if (active.AddBrackets)
        {
            builder.Append(OpenBracket);
        }

        bool inPlaceholder = false;
        int placeholderDepth = 0;
        for (int i = 0; i < text.Length; i++)
        {
            char symbol = text[i];
            if (!inPlaceholder && symbol == '{')
            {
                // Двойные фигурные скобки — литеральные символы форматирования, их не трогаем.
                if (i + 1 < text.Length && text[i + 1] == '{')
                {
                    builder.Append("{{");
                    i++;
                    continue;
                }

                inPlaceholder = true;
                placeholderDepth = 1;
                builder.Append(symbol);
                continue;
            }

            if (inPlaceholder)
            {
                builder.Append(symbol);
                if (symbol == '{')
                {
                    placeholderDepth++;
                }
                else if (symbol == '}')
                {
                    placeholderDepth--;
                    if (placeholderDepth == 0)
                    {
                        inPlaceholder = false;
                    }
                }

                continue;
            }

            if (VowelMap.TryGetValue(symbol, out char accentedVowel))
            {
                builder.Append(accentedVowel);
                if (active.ExpandVowels)
                {
                    builder.Append(accentedVowel);
                }

                continue;
            }

            if (active.AccentConsonants && ConsonantMap.TryGetValue(symbol, out char accentedConsonant))
            {
                builder.Append(accentedConsonant);
                continue;
            }

            builder.Append(symbol);
        }

        if (active.AddBrackets)
        {
            builder.Append(CloseBracket);
        }

        return builder.ToString();
    }
}
