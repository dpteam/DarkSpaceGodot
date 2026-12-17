using System;
using System.Text;

namespace DarkSpace.Core.Localization;

/// <summary>
/// Результат проверки длины текста в Unicode-символах.
/// </summary>
/// <param name="CharacterCount">Фактическое число Unicode-скаляров.</param>
/// <param name="MaxCharacters">Допустимый максимум.</param>
/// <param name="WithinLimit">Укладывается ли текст в лимит.</param>
/// <param name="Excess">Сколько символов сверх лимита (0, если укладывается).</param>
public sealed record LocalizationTextLengthResult(
    int CharacterCount,
    int MaxCharacters,
    bool WithinLimit,
    int Excess);

/// <summary>
/// Подсчёт и валидация длины локализованного текста в Unicode-символах (не UTF-16 code units).
/// </summary>
public static class LocalizationTextLength
{
    /// <summary>Считает число Unicode-скаляров в строке (суррогатные пары = один символ).</summary>
    /// <param name="text">Строка.</param>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> равен <see langword="null"/>.</exception>
    public static int CountCharacters(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        int count = 0;
        foreach (Rune _ in text.EnumerateRunes())
        {
            count++;
        }

        return count;
    }

    /// <summary>Проверяет, укладывается ли текст в лимит символов.</summary>
    /// <param name="text">Строка.</param>
    /// <param name="maxCharacters">Максимальная длина (&gt;= 0).</param>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxCharacters"/> отрицателен.</exception>
    public static LocalizationTextLengthResult Validate(string text, int maxCharacters)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (maxCharacters < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxCharacters), maxCharacters, "Limit must not be negative.");
        }

        int count = CountCharacters(text);
        int excess = Math.Max(0, count - maxCharacters);
        return new LocalizationTextLengthResult(count, maxCharacters, WithinLimit: excess == 0, Excess: excess);
    }
}
