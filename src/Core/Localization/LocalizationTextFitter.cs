using System;
using System.Collections.Generic;
using System.Text;

namespace DarkSpace.Core.Localization;

/// <summary>
/// Детерминированная подгонка текста под область: перенос по словам, жёсткий разрыв
/// длинных слов и обрезка с многоточием.
/// </summary>
/// <remarks>
/// Ширина считается через <see cref="LocalizationTextMeasure"/> в milli-em, поэтому
/// результат не зависит от платформы, шрифтовых метрик и системной культуры. Метод
/// возвращает как итоговый текст для отрисовки, так и диагностику (<see cref="LocalizationTextFitResult.Fits"/>,
/// причина, ширина), пригодную для валидации каталога.
/// </remarks>
public static class LocalizationTextFitter
{
    /// <summary>Подгоняет текст под параметры области.</summary>
    /// <param name="text">Исходный текст (может содержать <c>\n</c>).</param>
    /// <param name="options">Параметры вёрстки.</param>
    /// <returns>Результат подгонки и диагностика.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> или <paramref name="options"/> равны <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Некорректные ширина, кегль или число строк.</exception>
    public static LocalizationTextFitResult Fit(string text, LocalizationTextFitOptions options)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(options);
        if (options.MaxWidthPx <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "MaxWidthPx must be positive.");
        }

        if (options.FontSize < LocalizationTextMeasure.MinFontSize
            || options.FontSize > LocalizationTextMeasure.MaxFontSize)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "FontSize is out of range.");
        }

        if (options.MaxLines < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "MaxLines must be at least 1.");
        }

        if (options.Ellipsis is null)
        {
            throw new ArgumentException("Ellipsis must not be null.", nameof(options));
        }

        string normalized = NormalizeNewlines(text);
        string[] paragraphs = normalized.Split('\n');
        var lines = new List<string>();
        bool wasWrapped = false;
        bool wasTruncated = false;
        string? failureReason = null;

        if (!options.AllowWordWrap)
        {
            for (int i = 0; i < paragraphs.Length; i++)
            {
                string line = paragraphs[i];
                if (MeasureMilliEm(line) > MaxMilliEm(options.MaxWidthPx, options.FontSize))
                {
                    line = TruncateToWidth(line, options.MaxWidthPx, options.FontSize, options.Ellipsis);
                    wasTruncated = true;
                    failureReason = LocalizationTextFitResult.TooWideReason;
                }

                lines.Add(line);
            }
        }
        else
        {
            for (int i = 0; i < paragraphs.Length; i++)
            {
                int before = lines.Count;
                WrapParagraph(paragraphs[i], options.MaxWidthPx, options.FontSize, lines);
                if (lines.Count - before > 1)
                {
                    wasWrapped = true;
                }
            }
        }

        if (lines.Count > options.MaxLines)
        {
            lines.RemoveRange(options.MaxLines, lines.Count - options.MaxLines);
            int lastIndex = options.MaxLines - 1;
            lines[lastIndex] = AppendEllipsisToFit(
                lines[lastIndex],
                options.MaxWidthPx,
                options.FontSize,
                options.Ellipsis);
            wasTruncated = true;
            failureReason = LocalizationTextFitResult.TooManyLinesReason;
        }

        // Даже после переноса одиночный символ может оказаться шире области — обрезаем.
        for (int i = 0; i < lines.Count; i++)
        {
            if (MeasureMilliEm(lines[i]) > MaxMilliEm(options.MaxWidthPx, options.FontSize))
            {
                lines[i] = TruncateToWidth(lines[i], options.MaxWidthPx, options.FontSize, options.Ellipsis);
                wasTruncated = true;
                if (failureReason is null)
                {
                    failureReason = LocalizationTextFitResult.TooWideReason;
                }
            }
        }

        float widest = 0f;
        for (int i = 0; i < lines.Count; i++)
        {
            float width = LocalizationTextMeasure.MeasureWidth(lines[i], options.FontSize);
            if (width > widest)
            {
                widest = width;
            }
        }

        string fittedText = string.Join("\n", lines);
        return new LocalizationTextFitResult(
            fittedText,
            lines.ToArray(),
            Fits: !wasTruncated,
            WasWrapped: wasWrapped,
            WasTruncated: wasTruncated,
            WidestLinePx: widest,
            FailureReason: failureReason);
    }

    private static void WrapParagraph(string paragraph, float maxWidthPx, int fontSize, List<string> lines)
    {
        if (MeasureMilliEm(paragraph) <= MaxMilliEm(maxWidthPx, fontSize))
        {
            lines.Add(paragraph);
            return;
        }

        string[] words = paragraph.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0)
        {
            lines.Add(string.Empty);
            return;
        }

        string current = string.Empty;
        for (int i = 0; i < words.Length; i++)
        {
            string word = words[i];
            if (MeasureMilliEm(word) <= MaxMilliEm(maxWidthPx, fontSize))
            {
                if (current.Length == 0)
                {
                    current = word;
                    continue;
                }

                string candidate = current + " " + word;
                if (MeasureMilliEm(candidate) <= MaxMilliEm(maxWidthPx, fontSize))
                {
                    current = candidate;
                }
                else
                {
                    lines.Add(current);
                    current = word;
                }

                continue;
            }

            if (current.Length > 0)
            {
                lines.Add(current);
                current = string.Empty;
            }

            string remainder = SplitOversizedWord(word, maxWidthPx, fontSize, lines);
            current = remainder;
        }

        if (current.Length > 0 || lines.Count == 0)
        {
            lines.Add(current);
        }
    }

    private static string SplitOversizedWord(string word, float maxWidthPx, int fontSize, List<string> lines)
    {
        int maxMilliEm = MaxMilliEm(maxWidthPx, fontSize);
        var chunk = new StringBuilder();
        int chunkWidth = 0;
        foreach (Rune rune in word.EnumerateRunes())
        {
            int runeWidth = LocalizationTextMeasure.GetRuneMilliEm(rune);
            if (chunk.Length > 0 && chunkWidth + runeWidth > maxMilliEm)
            {
                lines.Add(chunk.ToString());
                chunk.Clear();
                chunkWidth = 0;
            }

            chunk.Append(rune.ToString());
            chunkWidth += runeWidth;
        }

        return chunk.ToString();
    }

    private static string TruncateToWidth(string line, float maxWidthPx, int fontSize, string ellipsis)
    {
        int maxMilliEm = MaxMilliEm(maxWidthPx, fontSize);
        if (MeasureMilliEm(line) <= maxMilliEm)
        {
            return line;
        }

        int ellipsisWidth = MeasureMilliEm(ellipsis);
        if (ellipsisWidth > maxMilliEm)
        {
            return string.Empty;
        }

        var builder = new StringBuilder();
        int running = 0;
        foreach (Rune rune in line.EnumerateRunes())
        {
            int runeWidth = LocalizationTextMeasure.GetRuneMilliEm(rune);
            if (running + runeWidth + ellipsisWidth > maxMilliEm)
            {
                break;
            }

            builder.Append(rune.ToString());
            running += runeWidth;
        }

        return builder.ToString().TrimEnd(' ') + ellipsis;
    }

    private static string AppendEllipsisToFit(string line, float maxWidthPx, int fontSize, string ellipsis)
    {
        int maxMilliEm = MaxMilliEm(maxWidthPx, fontSize);
        int ellipsisWidth = MeasureMilliEm(ellipsis);
        if (ellipsisWidth > maxMilliEm)
        {
            return string.Empty;
        }

        if (MeasureMilliEm(line) + ellipsisWidth <= maxMilliEm)
        {
            return line + ellipsis;
        }

        var builder = new StringBuilder();
        int running = 0;
        foreach (Rune rune in line.EnumerateRunes())
        {
            int runeWidth = LocalizationTextMeasure.GetRuneMilliEm(rune);
            if (running + runeWidth + ellipsisWidth > maxMilliEm)
            {
                break;
            }

            builder.Append(rune.ToString());
            running += runeWidth;
        }

        return builder.ToString().TrimEnd(' ') + ellipsis;
    }

    private static string NormalizeNewlines(string text)
        => text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');

    private static int MeasureMilliEm(string text) => LocalizationTextMeasure.MeasureWidthMilliEm(text);

    private static int MaxMilliEm(float maxWidthPx, int fontSize)
        => (int)Math.Floor((maxWidthPx * 1000.0 / fontSize) + 1e-6);
}
