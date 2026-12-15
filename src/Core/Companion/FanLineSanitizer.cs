using System;
using System.Collections.Generic;
using System.Text;

namespace DarkSpace.Core.Companion;

/// <summary>
/// Очистка и проверка реплик фаната: пробелы, управляющие символы, длина и безопасный
/// словарь (грубые ругательства не попадают в чат даже из пользовательской корпи).
/// </summary>
/// <remarks>
/// Все операции культурно-независимы (ordinal-сравнения, инвариантные регистры).
/// </remarks>
public static class FanLineSanitizer
{
    /// <summary>Максимальная длина реплики по умолчанию (символы).</summary>
    public const int DefaultMaxLength = 160;

    // Основы грубых ругательств: проверяем вхождение в слово без учёта регистра (ordinal),
    // чтобы отсечь и точные формы, и производные. Список короткий и без неоднозначных основ.
    // Основы-префиксы проверяются только в начале слова, чтобы «бля» не ловила «корабля».
    private static readonly string[] BannedPrefixStems =
    {
        "бля",
    };

    private static readonly string[] BannedSubstringStems =
    {
        "хуй",
        "хуё",
        "хуе",
        "пизд",
        "еба",
        "ёба",
        "ебал",
        "наеб",
        "заеб",
        "уеб",
        "мудак",
        "мудач",
        "сука",
        "сучк",
        "гандон",
        "долбоеб",
        "говн",
    };

    private static readonly string[] AllBannedStems = BuildAllBannedStems();

    /// <summary>Основы запрещённых слов (для проверок и тестов).</summary>
    public static IReadOnlyList<string> BannedStems => AllBannedStems;

    /// <summary>
    /// Проверяет, содержит ли строка запрещённое слово (по основам, без учёта регистра).
    /// </summary>
    /// <param name="text">Проверяемый текст; <see langword="null"/> и пустая строка безопасны.</param>
    /// <returns><see langword="true"/>, если найдена запрещённая основа.</returns>
    public static bool ContainsBannedWord(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        int tokenStart = -1;
        for (int i = 0; i <= text.Length; i++)
        {
            bool isLetter = i < text.Length && char.IsLetter(text[i]);
            if (isLetter)
            {
                if (tokenStart < 0)
                {
                    tokenStart = i;
                }

                continue;
            }

            if (tokenStart >= 0)
            {
                string token = text.Substring(tokenStart, i - tokenStart);
                if (WordHasBannedStem(token))
                {
                    return true;
                }

                tokenStart = -1;
            }
        }

        return false;
    }

    /// <summary>
    /// Очищает готовую строку для показа в чате: убирает управляющие символы, схлопывает
    /// пробелы, обрезает по границе слова до <paramref name="maxLength"/> и возвращает пустую
    /// строку, если после очистки не осталось текста или найдено запрещённое слово.
    /// </summary>
    /// <param name="text">Исходный текст (может быть <see langword="null"/>).</param>
    /// <param name="maxLength">Максимальная длина результата (7..400).</param>
    /// <returns>Очищенная строка или <see cref="string.Empty"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если <paramref name="maxLength"/> вне диапазона 7..400.</exception>
    public static string Clean(string? text, int maxLength = DefaultMaxLength)
    {
        if (maxLength < 7 || maxLength > 400)
        {
            throw new ArgumentOutOfRangeException(nameof(maxLength), maxLength, "Длина должна быть в диапазоне 7..400.");
        }

        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        StringBuilder builder = new(Math.Min(text.Length, maxLength + 8));
        bool pendingSpace = false;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (char.IsControl(c) || c == '\u00A0')
            {
                if (c == '\n' || c == '\r' || c == '\t' || c == '\u00A0')
                {
                    pendingSpace = builder.Length > 0;
                }

                continue;
            }

            if (char.IsWhiteSpace(c))
            {
                pendingSpace = builder.Length > 0;
                continue;
            }

            if (pendingSpace)
            {
                builder.Append(' ');
                pendingSpace = false;
            }

            builder.Append(c);
        }

        string trimmed = builder.ToString();
        if (trimmed.Length == 0 || ContainsBannedWord(trimmed))
        {
            return string.Empty;
        }

        if (trimmed.Length <= maxLength)
        {
            return trimmed;
        }

        int cut = maxLength - 1; // место под многоточие
        if (cut > 0 && cut < trimmed.Length && !char.IsWhiteSpace(trimmed[cut]) && !char.IsWhiteSpace(trimmed[cut - 1]))
        {
            int lastSpace = trimmed.LastIndexOf(' ', cut);
            if (lastSpace > 0)
            {
                cut = lastSpace;
            }
        }

        string result = trimmed.Substring(0, cut).TrimEnd(' ', ',', ':', ';', '—', '-');
        if (result.Length == 0)
        {
            return string.Empty;
        }

        // Если обрезка попала на запрещённую основу (маловероятно) — не показываем строку.
        if (ContainsBannedWord(result))
        {
            return string.Empty;
        }

        result += "…";
        if (result.Length > maxLength)
        {
            result = result.Substring(0, maxLength - 1).TrimEnd() + "…";
        }

        return result;
    }

    private static bool WordHasBannedStem(string word)
    {
        for (int i = 0; i < BannedPrefixStems.Length; i++)
        {
            if (word.StartsWith(BannedPrefixStems[i], StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        for (int i = 0; i < BannedSubstringStems.Length; i++)
        {
            if (word.IndexOf(BannedSubstringStems[i], StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }
        }

        return false;
    }

    private static string[] BuildAllBannedStems()
    {
        var result = new string[BannedPrefixStems.Length + BannedSubstringStems.Length];
        Array.Copy(BannedPrefixStems, result, BannedPrefixStems.Length);
        Array.Copy(BannedSubstringStems, 0, result, BannedPrefixStems.Length, BannedSubstringStems.Length);
        return result;
    }
}
