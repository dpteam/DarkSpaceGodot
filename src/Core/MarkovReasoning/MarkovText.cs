using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace DarkSpace.Core.MarkovReasoning;

/// <summary>Оценка качества сгенерированной фразы: 0…1000 и список проблем.</summary>
/// <param name="Score">Итоговая оценка (0 — мусор, 1000 — чистая фраза).</param>
/// <param name="Issues">Найденные проблемы (флаги).</param>
/// <param name="WordCount">Число слов в фразе.</param>
public readonly record struct MarkovTextQuality(int Score, MarkovTextIssue Issues, int WordCount)
{
    /// <summary><see langword="true"/>, если проблем не найдено.</summary>
    public bool IsClean => Issues == MarkovTextIssue.None;
}

/// <summary>
/// Культуронезависимые операции над текстом мыслей: нормализация, токенизация,
/// завершение фразы и оценка качества (контроль бессмыслицы и повторов).
/// </summary>
/// <remarks>
/// Все методы — чистые функции без ГПСЧ и системных часов. Регистр меняется только
/// инвариантными методами, поэтому результат не зависит от текущей культуры.
/// </remarks>
public static class MarkovText
{
    /// <summary>Максимальная длина одной фразы корпуса, символов.</summary>
    public const int MaxPhraseLength = 160;

    /// <summary>Максимальная длина токена, символов (более длинное считается мусором).</summary>
    public const int MaxTokenLength = 24;

    private const char Ellipsis = '…';

    /// <summary>Нормализует текст: trim, схлопывание пробелов и переводов строк.</summary>
    /// <param name="text">Исходный текст (может быть <see langword="null"/>).</param>
    public static string Normalize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(text.Length);
        bool previousSpace = false;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            bool isSpace = char.IsWhiteSpace(c);
            if (isSpace)
            {
                if (!previousSpace && builder.Length > 0)
                {
                    builder.Append(' ');
                }
            }
            else
            {
                builder.Append(c);
            }

            previousSpace = isSpace;
        }

        return builder.ToString().Trim();
    }

    /// <summary>Обрезает текст до максимальной длины с добавлением «…».</summary>
    /// <param name="text">Исходный текст.</param>
    /// <param name="maxLength">Максимальная длина; значения меньше 2 приводятся к 2.</param>
    public static string Limit(string? text, int maxLength)
    {
        string normalized = Normalize(text);
        int limit = Math.Max(2, maxLength);
        if (normalized.Length <= limit)
        {
            return normalized;
        }

        return normalized[..(limit - 1)] + Ellipsis;
    }

    /// <summary>
    /// Сокращает текст до лимита символов по границе слова (для LOD облачков).
    /// </summary>
    /// <param name="text">Исходный текст.</param>
    /// <param name="maxLength">Максимальная длина; значения меньше 4 приводятся к 4.</param>
    public static string Shorten(string? text, int maxLength)
    {
        string normalized = Normalize(text);
        int limit = Math.Max(4, maxLength);
        if (normalized.Length <= limit)
        {
            return normalized;
        }

        int cut = normalized.LastIndexOf(' ', Math.Min(limit - 1, normalized.Length - 1));
        if (cut < limit / 2)
        {
            cut = limit - 1;
        }

        return normalized[..cut].TrimEnd(',', ';', ':', ' ') + Ellipsis;
    }

    /// <summary>Разбивает текст на слова (буквы/цифры/дефис), в нижнем инвариантном регистре.</summary>
    /// <param name="text">Исходный текст.</param>
    public static string[] Tokenize(string? text)
    {
        string normalized = Normalize(text);
        if (normalized.Length == 0)
        {
            return Array.Empty<string>();
        }

        var tokens = new List<string>(16);
        var builder = new StringBuilder(16);
        for (int i = 0; i < normalized.Length; i++)
        {
            char c = normalized[i];
            if (char.IsLetterOrDigit(c) || c == '-' || c == '\'')
            {
                builder.Append(c);
            }
            else if (builder.Length > 0)
            {
                tokens.Add(builder.ToString().ToLowerInvariant());
                builder.Clear();
            }
        }

        if (builder.Length > 0)
        {
            tokens.Add(builder.ToString().ToLowerInvariant());
        }

        return tokens.ToArray();
    }

    /// <summary>Подсчитывает слова во фразе.</summary>
    /// <param name="text">Исходный текст.</param>
    public static int WordCount(string? text) => Tokenize(text).Length;

    /// <summary>Делает первую букву заглавной (инвариантно).</summary>
    /// <param name="text">Исходный текст.</param>
    public static string Capitalize(string? text)
    {
        string normalized = Normalize(text);
        if (normalized.Length == 0)
        {
            return string.Empty;
        }

        return char.ToUpperInvariant(normalized[0]) + normalized[1..];
    }

    /// <summary>
    /// Приводит фразу к читаемому виду: заглавная буква и завершающая пунктуация.
    /// </summary>
    /// <param name="text">Исходный текст.</param>
    /// <param name="punctuation">Желаемый знак конца: <c>.</c>, <c>?</c>, <c>!</c> или <c>…</c>.</param>
    public static string Finish(string? text, char punctuation = '.')
    {
        string capitalized = Capitalize(text);
        if (capitalized.Length == 0)
        {
            return string.Empty;
        }

        char last = capitalized[^1];
        if (last is '.' or '!' or '?' or Ellipsis)
        {
            return capitalized;
        }

        char end = punctuation is '.' or '!' or '?' ? punctuation : '.';
        return capitalized + end;
    }

    /// <summary>Ключ сравнения фраз (нижний регистр, слова через пробел, без пунктуации).</summary>
    /// <param name="text">Исходный текст.</param>
    public static string Key(string? text) => string.Join(' ', Tokenize(text));

    /// <summary>Проверяет, что фраза состоит только из мусора (нет ни одной буквы).</summary>
    /// <param name="text">Исходный текст.</param>
    public static bool HasLetters(string? text)
    {
        string normalized = Normalize(text);
        for (int i = 0; i < normalized.Length; i++)
        {
            if (char.IsLetter(normalized[i]))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Оценивает качество фразы по длине, буквам, повторам и завершённости.
    /// </summary>
    /// <param name="text">Проверяемый текст.</param>
    /// <param name="minWords">Минимум слов (по умолчанию 2).</param>
    /// <param name="maxWords">Максимум слов (по умолчанию 28).</param>
    public static MarkovTextQuality Evaluate(string? text, int minWords = 2, int maxWords = 28)
    {
        string normalized = Normalize(text);
        if (normalized.Length == 0)
        {
            return new MarkovTextQuality(0, MarkovTextIssue.TooShort | MarkovTextIssue.NoLetters, 0);
        }

        string[] tokens = Tokenize(normalized);
        MarkovTextIssue issues = MarkovTextIssue.None;
        int score = 1000;

        if (tokens.Length < Math.Max(1, minWords))
        {
            issues |= MarkovTextIssue.TooShort;
            score -= 300;
        }

        if (tokens.Length > Math.Max(minWords, maxWords))
        {
            issues |= MarkovTextIssue.TooLong;
            score -= 220;
        }

        int letterCount = 0;
        int gibberishTokens = 0;
        for (int i = 0; i < tokens.Length; i++)
        {
            string token = tokens[i];
            if (token.Length > MaxTokenLength)
            {
                gibberishTokens++;
            }

            bool hasLetter = false;
            for (int c = 0; c < token.Length; c++)
            {
                if (char.IsLetter(token[c]))
                {
                    hasLetter = true;
                    letterCount++;
                }
            }

            if (!hasLetter || (token.Length >= 4 && !HasVowel(token)))
            {
                gibberishTokens++;
            }
        }

        if (letterCount < tokens.Length * 2)
        {
            issues |= MarkovTextIssue.NoLetters;
            score -= 420;
        }

        if (gibberishTokens > 0)
        {
            issues |= MarkovTextIssue.Gibberish;
            score -= Math.Min(300, gibberishTokens * 90);
        }

        int adjacentRepeats = 0;
        for (int i = 1; i < tokens.Length; i++)
        {
            if (string.Equals(tokens[i], tokens[i - 1], StringComparison.Ordinal))
            {
                adjacentRepeats++;
            }
        }

        int repeatedTrigrams = CountRepeatedTrigrams(tokens);
        if (adjacentRepeats > 0 || repeatedTrigrams > 0 || IsLowVariety(tokens))
        {
            issues |= MarkovTextIssue.RepeatedWords;
            score -= Math.Min(260, (adjacentRepeats * 110) + (repeatedTrigrams * 130) + 60);
        }

        char last = normalized[^1];
        if (last is not ('.' or '!' or '?' or Ellipsis))
        {
            issues |= MarkovTextIssue.MissingEnd;
            score -= 60;
        }

        return new MarkovTextQuality(Math.Clamp(score, 0, 1000), issues, tokens.Length);
    }

    /// <summary>Проверяет, что фраза проходит порог качества и не содержит критичных проблем.</summary>
    /// <param name="text">Проверяемый текст.</param>
    /// <param name="minScore">Минимальная оценка (0…1000).</param>
    /// <param name="minWords">Минимум слов.</param>
    /// <param name="maxWords">Максимум слов.</param>
    public static bool IsAcceptable(string? text, int minScore = 650, int minWords = 2, int maxWords = 28)
    {
        MarkovTextQuality quality = Evaluate(text, minWords, maxWords);
        if (quality.Score < minScore)
        {
            return false;
        }

        MarkovTextIssue fatal = MarkovTextIssue.NoLetters | MarkovTextIssue.Gibberish | MarkovTextIssue.TooShort;
        return (quality.Issues & fatal) == 0;
    }

    private static bool HasVowel(string token)
    {
        const string vowels = "аеёиоуыэюяaeiouy";
        for (int i = 0; i < token.Length; i++)
        {
            if (vowels.IndexOf(token[i]) >= 0)
            {
                return true;
            }
        }

        return false;
    }

    private static int CountRepeatedTrigrams(string[] tokens)
    {
        if (tokens.Length < 6)
        {
            return 0;
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        int repeats = 0;
        for (int i = 0; i + 2 < tokens.Length; i++)
        {
            string trigram = string.Create(
                CultureInfo.InvariantCulture,
                $"{tokens[i]} {tokens[i + 1]} {tokens[i + 2]}");
            if (!seen.Add(trigram))
            {
                repeats++;
            }
        }

        return repeats;
    }

    private static bool IsLowVariety(string[] tokens)
    {
        if (tokens.Length < 8)
        {
            return false;
        }

        var unique = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < tokens.Length; i++)
        {
            unique.Add(tokens[i]);
        }

        return unique.Count * 100 < tokens.Length * 45;
    }
}