using System;
using System.Collections.Generic;
using System.Text;

namespace DarkSpace.Core.Audio.Tts;

/// <summary>Готовые строки субтитра и признак усечения.</summary>
/// <param name="Lines">Строки без перевода строки внутри.</param>
/// <param name="Truncated">Текст не поместился в лимит строк/символов.</param>
public sealed record TtsSubtitle(string[] Lines, bool Truncated)
{
    /// <summary>Пустой субтитр.</summary>
    public static TtsSubtitle Empty { get; } = new(Array.Empty<string>(), false);

    /// <summary>Есть ли что рисовать.</summary>
    public bool HasText => Lines.Length > 0;
}

/// <summary>
/// Детерминированное форматирование субтитров под сетку 640×480: нормализация пробелов,
/// перенос по словам, жёсткая резка длинных слов и усечение с многоточием.
/// </summary>
/// <remarks>
/// Формат не зависит от шрифта и языка: ширина строки задаётся числом символов, поэтому
/// unit-тесты проверяют ровно тот текст, который увидит игрок. Переводы строк исходного
/// сообщения схлопываются в пробел — субтитр всегда занимает фиксированную полосу внизу.
/// </remarks>
public static class TtsSubtitleFormatter
{
    /// <summary>Символов в строке по умолчанию (обычный размер).</summary>
    public const int DefaultMaxCharsPerLine = 42;

    /// <summary>Строк по умолчанию.</summary>
    public const int DefaultMaxLines = 2;

    /// <summary>Жёсткий предел символов в строке: защита от случайно огромного параметра.</summary>
    public const int MaxCharsPerLine = 512;

    /// <summary>Жёсткий предел числа строк: субтитр всегда помещается в полосу 640×480.</summary>
    public const int MaxLines = 8;

    private const char Ellipsis = '…';

    /// <summary>Форматирует текст в строки субтитра.</summary>
    /// <param name="text">Исходный текст (может быть <see langword="null"/>).</param>
    /// <param name="maxCharsPerLine">Максимум символов в строке (не меньше 8; больше <see cref="MaxCharsPerLine"/> клампится).</param>
    /// <param name="maxLines">Максимум строк (не меньше 1; больше <see cref="MaxLines"/> клампится).</param>
    public static TtsSubtitle Format(
        string? text,
        int maxCharsPerLine = DefaultMaxCharsPerLine,
        int maxLines = DefaultMaxLines)
    {
        int width = Math.Clamp(maxCharsPerLine, 8, MaxCharsPerLine);
        int height = Math.Clamp(maxLines, 1, MaxLines);
        string normalized = Normalize(text);
        if (normalized.Length == 0)
        {
            return TtsSubtitle.Empty;
        }

        var lines = new List<string>(height);
        var current = new StringBuilder(width);
        bool truncated = false;
        int index = 0;
        while (index < normalized.Length)
        {
            int space = normalized.IndexOf(' ', index);
            string word = space < 0 ? normalized.Substring(index) : normalized.Substring(index, space - index);
            index = space < 0 ? normalized.Length : space + 1;

            if (word.Length == 0)
            {
                continue;
            }

            if (current.Length > 0 && current.Length + 1 + word.Length > width)
            {
                lines.Add(current.ToString());
                current.Clear();
                if (lines.Count == height)
                {
                    truncated = true;
                    break;
                }
            }

            if (word.Length > width)
            {
                if (current.Length > 0)
                {
                    lines.Add(current.ToString());
                    current.Clear();
                    if (lines.Count == height)
                    {
                        truncated = true;
                        break;
                    }
                }

                int offset = 0;
                while (offset < word.Length)
                {
                    if (lines.Count >= height)
                    {
                        truncated = true;
                        break;
                    }

                    int take = Math.Min(width, word.Length - offset);
                    bool last = offset + take >= word.Length;
                    if (!last && lines.Count == height - 1)
                    {
                        // Последняя доступная строка: кладём срез целиком, многоточие добавит финал.
                        lines.Add(word.Substring(offset, take));
                        truncated = true;
                        break;
                    }

                    lines.Add(word.Substring(offset, take));
                    offset += take;
                    if (offset < word.Length && lines.Count == height)
                    {
                        truncated = true;
                        break;
                    }
                }

                if (truncated)
                {
                    break;
                }

                continue;
            }

            if (current.Length > 0)
            {
                current.Append(' ');
            }

            current.Append(word);
        }

        if (!truncated && current.Length > 0)
        {
            if (lines.Count < height)
            {
                lines.Add(current.ToString());
            }
            else
            {
                truncated = true;
            }
        }

        if (lines.Count == 0)
        {
            return TtsSubtitle.Empty;
        }

        if (truncated)
        {
            lines[^1] = TrimToEllipsis(lines[^1], width);
        }

        return new TtsSubtitle(lines.ToArray(), truncated);
    }

    /// <summary>Нормализует пробелы и убирает управляющие символы.</summary>
    /// <param name="text">Исходный текст.</param>
    public static string Normalize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(text.Length);
        bool pendingSpace = false;
        foreach (char c in text)
        {
            if (char.IsWhiteSpace(c) || char.IsControl(c))
            {
                pendingSpace = builder.Length > 0;
                continue;
            }

            if (pendingSpace && builder.Length > 0)
            {
                builder.Append(' ');
                pendingSpace = false;
            }

            builder.Append(c);
        }

        return builder.ToString();
    }

    private static string TrimToEllipsis(string line, int width)
    {
        string trimmed = line.TrimEnd();
        if (trimmed.Length >= width)
        {
            return trimmed.Substring(0, Math.Max(0, width - 1)) + Ellipsis;
        }

        return trimmed + Ellipsis;
    }
}
