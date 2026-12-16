using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace DarkSpace.Core.Chat;

/// <summary>
/// Санитизация и цензура пользовательского текста чата (чистые, культурно-независимые функции).
/// </summary>
/// <remarks>
/// Управляющие и форматирующие символы (переводы строк, bidi-марки, zero-width) удаляются,
/// пробелы схлопываются, длина ограничивается <see cref="MaxLength"/>. Мат маскируется
/// звёздочками по границам слов/токенов, чтобы не ломать пунктуацию и протоколы чат-активностей
/// (<c>~A~</c>, <c>|</c>, <c>=</c>).
/// </remarks>
public static class ChatTextSanitizer
{
    /// <summary>Максимальная длина сообщения чата (совпадает с <c>NetDefaults.MaxChatLength</c>).</summary>
    public const int MaxLength = 200;

    private static readonly string[] ProfanityRoots =
    {
        "бляд", "блят", "хуй", "хуя", "хуе", "хуё", "пизд", "пизж",
        "ебат", "ебал", "ебан", "ебу", "ёб", "заеб", "наеб", "уеб",
        "мудак", "мудил", "гандон", "долбое", "долбоё", "пидор", "пидар",
        "сука", "суки", "суке", "суку", "сукой", "сучк", "сучий", "сучья", "сукин",
        "fuck", "shit", "bitch", "cunt", "asshole", "dick", "pussy",
    };

    /// <summary>Очищает текст: удаляет управляющие/форматирующие символы, схлопывает пробелы, режет длину.</summary>
    /// <param name="raw">Исходная строка (может быть <see langword="null"/>).</param>
    /// <param name="maxLength">Максимальная длина результата (1..<see cref="MaxLength"/>).</param>
    /// <returns>Очищенный текст (возможно, пустой).</returns>
    public static string Sanitize(string? raw, int maxLength = MaxLength)
    {
        if (string.IsNullOrEmpty(raw))
        {
            return string.Empty;
        }

        int limit = Math.Clamp(maxLength, 1, MaxLength);
        var builder = new StringBuilder(Math.Min(raw.Length, limit));
        bool lastSpace = false;
        foreach (char c in raw)
        {
            if (char.IsControl(c) || IsFormatCharacter(c))
            {
                if (builder.Length > 0 && !lastSpace)
                {
                    builder.Append(' ');
                    lastSpace = true;
                }

                continue;
            }

            if (char.IsWhiteSpace(c))
            {
                if (builder.Length > 0 && !lastSpace)
                {
                    builder.Append(' ');
                    lastSpace = true;
                }

                continue;
            }

            if (builder.Length >= limit)
            {
                break;
            }

            builder.Append(c);
            lastSpace = false;
        }

        string result = builder.ToString().Trim();
        if (result.Length > limit)
        {
            result = result[..limit].Trim();
        }

        // Не оставляем висячий старший суррогат на границе обрезки.
        if (result.Length > 0 && char.IsHighSurrogate(result[^1]))
        {
            result = result[..^1];
        }

        return result;
    }

    /// <summary>Проверяет, содержит ли текст известный корень мата (без учёта регистра).</summary>
    /// <param name="text">Текст (может быть <see langword="null"/>).</param>
    public static bool ContainsProfanity(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        return Censor(text, out bool filtered) != text && filtered;
    }

    /// <summary>
    /// Маскирует нецензурные токены звёздочками (длина текста и пробелы сохраняются).
    /// </summary>
    /// <param name="text">Текст (может быть <see langword="null"/>).</param>
    /// <param name="filtered">Была ли применена хотя бы одна замена.</param>
    /// <returns>Отцензурированный текст.</returns>
    public static string Censor(string? text, out bool filtered)
    {
        filtered = false;
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        string lower = text.ToLowerInvariant();
        var builder = new StringBuilder(text.Length);
        int index = 0;
        while (index < text.Length)
        {
            char c = text[index];
            if (!IsTokenChar(c))
            {
                builder.Append(c);
                index++;
                continue;
            }

            int start = index;
            while (index < text.Length && IsTokenChar(text[index]))
            {
                index++;
            }

            string token = lower[start..index];
            if (ContainsRoot(token))
            {
                filtered = true;
                for (int i = start; i < index; i++)
                {
                    char original = text[i];
                    builder.Append(char.IsLetter(original) ? '*' : original);
                }
            }
            else
            {
                builder.Append(text, start, index - start);
            }
        }

        return builder.ToString();
    }

    private static bool ContainsRoot(string lowerToken)
    {
        for (int i = 0; i < ProfanityRoots.Length; i++)
        {
            if (lowerToken.Contains(ProfanityRoots[i], StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsTokenChar(char c) => char.IsLetterOrDigit(c);

    private static bool IsFormatCharacter(char c)
    {
        UnicodeCategory category = char.GetUnicodeCategory(c);
        return category == UnicodeCategory.Format;
    }
}
