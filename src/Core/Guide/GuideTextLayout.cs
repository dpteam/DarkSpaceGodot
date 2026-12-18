using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Guide;

/// <summary>
/// Измеряет ширину строки в логических пикселях панели (без зависимости от Godot).
/// </summary>
/// <param name="text">Строка для измерения (не <see langword="null"/>).</param>
/// <param name="fontSize">Размер шрифта в логических пикселях.</param>
/// <returns>Ширина строки в пикселях; отрицательный результат трактуется как 0.</returns>
/// <remarks>
/// UI передаёт сюда замер настоящего шрифта (<c>Font.GetStringSize</c>), а тесты — детерминированную
/// функцию. Вся вёрстка «Путеводителя» работает только через этот делегат, поэтому перенос,
/// высоты и прокрутка проверяются юнит-тестами без движка.
/// </remarks>
public delegate float GuideTextMeasure(string text, int fontSize);

/// <summary>
/// Чистая вёрстка текста «Путеводителя»: перенос по словам, обрезка с многоточием и
/// принудительный разрыв слишком длинных слов/URL.
/// </summary>
/// <remarks>
/// Все методы идемпотентны и не зависят от состояния панели. Гарантия: если ширина колонки
/// положительна, ни одна возвращённая строка не шире неё — кроме вырожденного случая, когда
/// за колонку не помещается даже один символ (тогда строка режется по одному символу, чтобы
/// алгоритм не зациклился).
/// </remarks>
public static class GuideTextLayout
{
    /// <summary>Символ многоточия для обрезки однострочных подписей.</summary>
    public const string Ellipsis = "…";

    /// <summary>Минимальная ширина колонки, px: уже этого раскладка считается вырожденной.</summary>
    public const float MinColumnWidth = 1f;

    /// <summary>Измеряет текст, безопасно обрабатывая <see langword="null"/> и пустые строки.</summary>
    /// <param name="text">Текст или <see langword="null"/>.</param>
    /// <param name="fontSize">Размер шрифта в логических пикселях.</param>
    /// <param name="measure">Функция замера.</param>
    /// <returns>Ширина в пикселях, не меньше нуля.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="measure"/> равен <see langword="null"/>.</exception>
    public static float Measure(string? text, int fontSize, GuideTextMeasure measure)
    {
        ArgumentNullException.ThrowIfNull(measure);
        if (string.IsNullOrEmpty(text))
        {
            return 0f;
        }

        float width = measure(text, Math.Max(1, fontSize));
        return float.IsNaN(width) || width < 0f ? 0f : width;
    }

    /// <summary>
    /// Переносит текст по словам в колонку <paramref name="maxWidth"/>.
    /// </summary>
    /// <param name="text">Текст; пустой даёт одну пустую строку.</param>
    /// <param name="fontSize">Размер шрифта.</param>
    /// <param name="maxWidth">Ширина колонки в пикселях.</param>
    /// <param name="measure">Функция замера.</param>
    /// <returns>Строки шириной не больше <paramref name="maxWidth"/>; минимум одна строка.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="measure"/> равен <see langword="null"/>.</exception>
    public static IReadOnlyList<string> Wrap(
        string? text,
        int fontSize,
        float maxWidth,
        GuideTextMeasure measure)
        => WrapWithFirstLineWidth(text, fontSize, maxWidth, maxWidth, measure);

    /// <summary>
    /// Переносит текст по словам, где первая строка уже остальных (место занимает префикс заголовка).
    /// </summary>
    /// <param name="text">Текст; пустой даёт одну пустую строку.</param>
    /// <param name="fontSize">Размер шрифта.</param>
    /// <param name="firstLineWidth">Ширина первой строки в пикселях.</param>
    /// <param name="restLineWidth">Ширина остальных строк в пикселях.</param>
    /// <param name="measure">Функция замера.</param>
    /// <returns>
    /// Строки; первая не шире <paramref name="firstLineWidth"/>, остальные — <paramref name="restLineWidth"/>.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="measure"/> равен <see langword="null"/>.</exception>
    public static IReadOnlyList<string> WrapWithFirstLineWidth(
        string? text,
        int fontSize,
        float firstLineWidth,
        float restLineWidth,
        GuideTextMeasure measure)
    {
        ArgumentNullException.ThrowIfNull(measure);
        var lines = new List<string>();
        if (string.IsNullOrWhiteSpace(text))
        {
            lines.Add(string.Empty);
            return lines;
        }

        float firstWidth = Math.Max(MinColumnWidth, firstLineWidth);
        float restWidth = Math.Max(MinColumnWidth, restLineWidth);
        int size = Math.Max(1, fontSize);
        string current = string.Empty;
        foreach (string word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            string rest = word;
            while (rest.Length > 0)
            {
                float width = lines.Count == 0 ? firstWidth : restWidth;
                string candidate = current.Length == 0 ? rest : current + " " + rest;
                if (Measure(candidate, size, measure) <= width)
                {
                    current = candidate;
                    break;
                }

                if (current.Length > 0)
                {
                    lines.Add(current);
                    current = string.Empty;
                    continue;
                }

                // Слово не влезает в пустую строку: режем по символам (URL, длинные термины).
                int take = FittingPrefixLength(rest, size, width, measure);
                lines.Add(rest[..take]);
                rest = rest[take..];
            }
        }

        if (current.Length > 0)
        {
            lines.Add(current);
        }

        if (lines.Count == 0)
        {
            lines.Add(string.Empty);
        }

        return lines;
    }

    /// <summary>
    /// Обрезает текст до одной строки, добавляя многоточие, если он не влезает.
    /// </summary>
    /// <param name="text">Текст; <see langword="null"/> и пустая строка дают пустую строку.</param>
    /// <param name="fontSize">Размер шрифта.</param>
    /// <param name="maxWidth">Максимальная ширина в пикселях.</param>
    /// <param name="measure">Функция замера.</param>
    /// <returns>Строка шириной не больше <paramref name="maxWidth"/> (или <see cref="Ellipsis"/>).</returns>
    /// <exception cref="ArgumentNullException"><paramref name="measure"/> равен <see langword="null"/>.</exception>
    public static string Fit(string? text, int fontSize, float maxWidth, GuideTextMeasure measure)
    {
        ArgumentNullException.ThrowIfNull(measure);
        if (string.IsNullOrEmpty(text) || maxWidth <= 0f)
        {
            return string.Empty;
        }

        int size = Math.Max(1, fontSize);
        if (Measure(text, size, measure) <= maxWidth)
        {
            return text;
        }

        if (Measure(Ellipsis, size, measure) > maxWidth)
        {
            return string.Empty;
        }

        int low = 1;
        int high = text.Length;
        int best = 0;
        while (low <= high)
        {
            int middle = (low + high) / 2;
            string candidate = text[..middle].TrimEnd() + Ellipsis;
            if (Measure(candidate, size, measure) <= maxWidth)
            {
                best = middle;
                low = middle + 1;
            }
            else
            {
                high = middle - 1;
            }
        }

        return best <= 0 ? Ellipsis : text[..best].TrimEnd() + Ellipsis;
    }

    /// <summary>
    /// Ограничивает число строк, дописывая многоточие в последнюю оставшуюся.
    /// </summary>
    /// <param name="lines">Строки после переноса.</param>
    /// <param name="maxLines">Максимум строк (&gt; 0).</param>
    /// <param name="fontSize">Размер шрифта для обрезки.</param>
    /// <param name="maxWidth">Ширина колонки в пикселях.</param>
    /// <param name="measure">Функция замера.</param>
    /// <returns>Не больше <paramref name="maxLines"/> строк, последняя — с многоточием при обрезке.</returns>
    /// <exception cref="ArgumentNullException">Любой аргумент равен <see langword="null"/>.</exception>
    public static IReadOnlyList<string> ClampLines(
        IReadOnlyList<string> lines,
        int maxLines,
        int fontSize,
        float maxWidth,
        GuideTextMeasure measure)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(measure);
        if (maxLines <= 0 || lines.Count == 0)
        {
            return Array.Empty<string>();
        }

        if (lines.Count <= maxLines)
        {
            return lines;
        }

        var result = new List<string>(maxLines);
        for (int i = 0; i < maxLines - 1; i++)
        {
            result.Add(lines[i]);
        }

        var tail = new System.Text.StringBuilder();
        for (int i = maxLines - 1; i < lines.Count; i++)
        {
            if (tail.Length > 0)
            {
                tail.Append(' ');
            }

            tail.Append(lines[i]);
        }

        result.Add(Fit(tail.ToString() + Ellipsis, fontSize, maxWidth, measure));
        return result;
    }

    /// <summary>
    /// Собирает тело статьи в плоский список визуальных строк для прокрутки по строкам.
    /// </summary>
    /// <param name="paragraphs">Абзацы/строки контента; <see langword="null"/> даёт пустой список.</param>
    /// <param name="fontSize">Размер шрифта тела.</param>
    /// <param name="maxWidth">Ширина колонки тела в пикселях.</param>
    /// <param name="measure">Функция замера.</param>
    /// <returns>Строки в порядке отображения; каждая не шире <paramref name="maxWidth"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="measure"/> равен <see langword="null"/>.</exception>
    public static IReadOnlyList<string> BuildBody(
        IEnumerable<string?>? paragraphs,
        int fontSize,
        float maxWidth,
        GuideTextMeasure measure)
    {
        ArgumentNullException.ThrowIfNull(measure);
        if (paragraphs is null)
        {
            return Array.Empty<string>();
        }

        var lines = new List<string>();
        foreach (string? paragraph in paragraphs)
        {
            lines.AddRange(Wrap(paragraph, fontSize, maxWidth, measure));
        }

        return lines;
    }

    /// <summary>Наибольшая длина префикса, который помещается в ширину (минимум один символ).</summary>
    private static int FittingPrefixLength(string text, int fontSize, float maxWidth, GuideTextMeasure measure)
    {
        int low = 1;
        int high = text.Length;
        int best = 1;
        while (low <= high)
        {
            int middle = (low + high) / 2;
            if (Measure(text[..middle], fontSize, measure) <= maxWidth)
            {
                best = middle;
                low = middle + 1;
            }
            else
            {
                high = middle - 1;
            }
        }

        return best;
    }
}