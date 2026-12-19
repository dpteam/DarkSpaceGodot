using System;
using System.Collections.Generic;
using System.Text;

namespace DarkSpace.Core.UI;

/// <summary>
/// Чистые правила текстовой вёрстки HUD 640×480: перенос по словам, обрезка по словам и резерв
/// ширины под соседнюю колонку (например, под название комнаты в верхней строке хаба).
/// </summary>
/// <remarks>
/// <para>
/// Ширина в пикселях зависит от шрифта, поэтому измерение передаётся делегатом
/// <c>measure</c> (в виде это <c>font.GetStringSize</c>), а сама логика остаётся в ядре и
/// проверяется unit-тестами без запуска движка. Символьный вариант
/// (<see cref="WrapWords"/>/<see cref="FitWords"/>) нужен там, где ширина известна только в
/// символах: компактный чат и тесты.
/// </para>
/// <para>
/// Раньше длинные строки резались посередине слова бинарным поиском по символам
/// (<c>RunUiFormat.FitSingleLine</c>), а заголовок станции рисовался вообще без ограничения
/// ширины и наезжал на название комнаты. Здесь перенос идёт по словам: слово либо влезает
/// целиком, либо переносится на следующую строку, а в последней строке ставится многоточие.
/// </para>
/// </remarks>
public static class HudTextLayout
{
    /// <summary>Символ усечения, единый для всего интерфейса.</summary>
    public const string Ellipsis = "…";

    /// <summary>Минимальная вместимость строки в символах (иначе перенос бессмысленен).</summary>
    public const int MinimumCharsPerLine = 8;

    /// <summary>
    /// Средняя ширина кириллической литеры относительно кегля: оценка для случая, когда реальный
    /// шрифт недоступен (компактный чат, тесты раскладки).
    /// </summary>
    public const float DefaultCharWidthRatio = 0.58f;

    /// <summary>
    /// Сколько символов гарантированно помещается в пиксельную ширину при заданном кегле.
    /// </summary>
    /// <param name="pixelWidth">Доступная ширина, логические пиксели.</param>
    /// <param name="fontSize">Кегль шрифта.</param>
    /// <returns>
    /// Число символов (не меньше <see cref="MinimumCharsPerLine"/>); 0, если ширины нет.
    /// </returns>
    public static int CharsForWidth(float pixelWidth, int fontSize)
    {
        if (!float.IsFinite(pixelWidth) || pixelWidth <= 0f)
        {
            return 0;
        }

        float glyph = Math.Max(1f, fontSize) * DefaultCharWidthRatio;
        return Math.Max(MinimumCharsPerLine, (int)Math.Floor(pixelWidth / glyph));
    }

    /// <summary>
    /// Ширина, остающаяся левой колонке после отступов и правой колонки с зазором.
    /// </summary>
    /// <param name="totalWidth">Полная ширина строки.</param>
    /// <param name="leftInset">Отступ слева.</param>
    /// <param name="rightInset">Отступ справа.</param>
    /// <param name="rightWidth">Ширина правой колонки (0 — её нет).</param>
    /// <param name="gap">Зазор между колонками.</param>
    /// <returns>Неотрицательная доступная ширина.</returns>
    /// <remarks>
    /// Именно так заголовок станции перестаёт наезжать на название комнаты: правая колонка
    /// резервируется первой, а заголовок получает остаток и обрезается по словам.
    /// </remarks>
    public static float ReserveWidth(float totalWidth, float leftInset, float rightInset, float rightWidth, float gap)
    {
        if (!float.IsFinite(totalWidth) || totalWidth <= 0f)
        {
            return 0f;
        }

        float reserved = Math.Max(0f, Finite(leftInset)) + Math.Max(0f, Finite(rightInset));
        if (float.IsFinite(rightWidth) && rightWidth > 0f)
        {
            reserved += rightWidth + Math.Max(0f, Finite(gap));
        }

        return Math.Max(0f, totalWidth - reserved);
    }

    /// <summary>Обрезает однострочный текст по границе слова с многоточием.</summary>
    /// <param name="text">Исходный текст (переводы строк схлопываются в пробелы).</param>
    /// <param name="maxChars">Максимум символов в строке; 0 и меньше — пустая строка.</param>
    /// <returns>Строка не длиннее <paramref name="maxChars"/> символов.</returns>
    public static string FitWords(string? text, int maxChars)
    {
        if (maxChars <= 0 || string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        IReadOnlyList<string> lines = WrapWords(text, maxChars, 1);
        return lines.Count == 0 ? string.Empty : lines[0];
    }

    /// <summary>Переносит текст по словам на строки не шире <paramref name="maxChars"/> символов.</summary>
    /// <param name="text">Исходный текст.</param>
    /// <param name="maxChars">Максимум символов в строке; 0 и меньше — пустой список.</param>
    /// <param name="maxLines">Максимум строк; 0 и меньше — пустой список.</param>
    /// <returns>Строки без хвостовых пробелов; в последней — многоточие, если текст не влез.</returns>
    public static IReadOnlyList<string> WrapWords(string? text, int maxChars, int maxLines)
    {
        if (maxChars <= 0 || maxLines <= 0 || string.IsNullOrWhiteSpace(text))
        {
            return Array.Empty<string>();
        }

        int limit = Math.Max(4, maxChars);
        string[] words = SplitWords(text);
        if (words.Length == 0)
        {
            return Array.Empty<string>();
        }

        var lines = new List<string>(Math.Min(maxLines, words.Length));
        var current = new StringBuilder(limit);
        int index = 0;
        bool truncated = false;
        while (index < words.Length)
        {
            if (lines.Count == maxLines)
            {
                truncated = true;
                break;
            }

            string word = words[index];
            int room = limit - (current.Length == 0 ? 0 : current.Length + 1);
            if (word.Length <= room)
            {
                AppendWord(current, word);
                index++;
                continue;
            }

            if (current.Length > 0)
            {
                lines.Add(current.ToString());
                current.Clear();
                continue;
            }

            // Слово шире строки: режем принудительно, иначе оно вылезет за карточку.
            lines.Add(word[..limit]);
            string rest = word[limit..];
            if (rest.Length == 0)
            {
                index++;
            }
            else
            {
                words[index] = rest;
            }
        }

        if (current.Length > 0 && lines.Count < maxLines)
        {
            lines.Add(current.ToString());
        }
        else if (current.Length > 0)
        {
            truncated = true;
        }

        if (index < words.Length && !truncated)
        {
            truncated = true;
        }

        if (truncated)
        {
            if (lines.Count == 0)
            {
                lines.Add(Ellipsis);
            }
            else
            {
                lines[^1] = AppendEllipsis(lines[^1], limit);
            }
        }

        return lines;
    }

    /// <summary>
    /// Обрезает однострочный текст по границе слова, измеряя реальную ширину шрифтом.
    /// </summary>
    /// <param name="text">Исходный текст.</param>
    /// <param name="measure">Измерение ширины строки в пикселях.</param>
    /// <param name="maxWidth">Доступная ширина, логические пиксели.</param>
    /// <returns>Текст с многоточием, если он не помещался целиком.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="measure"/> равен <see langword="null"/>.</exception>
    public static string FitWordsMeasured(string? text, Func<string, float> measure, float maxWidth)
    {
        ArgumentNullException.ThrowIfNull(measure);
        if (string.IsNullOrWhiteSpace(text) || maxWidth <= 0f)
        {
            return string.Empty;
        }

        IReadOnlyList<string> lines = WrapWordsMeasured(text, measure, maxWidth, 1);
        return lines.Count == 0 ? string.Empty : lines[0];
    }

    /// <summary>
    /// Переносит текст по словам на строки, измеряя ширину шрифтом вызывающей стороны.
    /// </summary>
    /// <param name="text">Исходный текст.</param>
    /// <param name="measure">Измерение ширины строки в пикселях.</param>
    /// <param name="maxWidth">Доступная ширина, логические пиксели.</param>
    /// <param name="maxLines">Максимум строк.</param>
    /// <returns>
    /// Готовые строки без хвостовых пробелов; если текст не влез, последняя строка оканчивается
    /// многоточием и не выходит за <paramref name="maxWidth"/>.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="measure"/> равен <see langword="null"/>.</exception>
    public static IReadOnlyList<string> WrapWordsMeasured(
        string? text,
        Func<string, float> measure,
        float maxWidth,
        int maxLines)
    {
        ArgumentNullException.ThrowIfNull(measure);
        if (string.IsNullOrWhiteSpace(text) || maxWidth <= 0f || maxLines <= 0)
        {
            return Array.Empty<string>();
        }

        // Слишком узкая ширина (меньше одного знака) — не пытаемся «сложить столбиком».
        if (!float.IsFinite(maxWidth) || maxWidth < HudTextFit.MinimumGlyphWidth)
        {
            return Array.Empty<string>();
        }

        string[] words = SplitWords(text);
        if (words.Length == 0)
        {
            return Array.Empty<string>();
        }

        var lines = new List<string>(Math.Min(maxLines, words.Length));
        var current = new StringBuilder();
        int index = 0;
        bool truncated = false;
        while (index < words.Length)
        {
            if (lines.Count == maxLines)
            {
                truncated = true;
                break;
            }

            string word = words[index];
            string candidate = current.Length == 0 ? word : current + " " + word;
            if (measure(candidate) <= maxWidth)
            {
                current.Clear();
                current.Append(candidate);
                index++;
                continue;
            }

            if (current.Length > 0)
            {
                lines.Add(current.ToString());
                current.Clear();
                continue;
            }

            // Слово шире строки (URL, длинный ник): режем по границе, помещающейся целиком.
            if (lines.Count == maxLines - 1)
            {
                lines.Add(EllipsizeMeasured(word, measure, maxWidth));
                truncated = true;
                index = words.Length;
                break;
            }

            string chunk = TakePrefix(word, measure, maxWidth);
            if (chunk.Length == 0)
            {
                // Даже один символ не влезает — строка пустая, чтобы не рисовать за границей.
                lines.Add(Ellipsis);
                truncated = false;
                index = words.Length;
                break;
            }

            lines.Add(chunk);
            words[index] = word[chunk.Length..];
            if (words[index].Length == 0)
            {
                index++;
            }
        }

        if (current.Length > 0)
        {
            if (lines.Count < maxLines)
            {
                lines.Add(current.ToString());
            }
            else
            {
                truncated = true;
            }
        }

        if (index < words.Length)
        {
            truncated = true;
        }

        if (truncated)
        {
            if (lines.Count == 0)
            {
                lines.Add(Ellipsis);
            }
            else
            {
                lines[^1] = AppendEllipsis(lines[^1], measure, maxWidth);
            }
        }

        return lines;
    }

    private static string[] SplitWords(string text)
    {
        return text.Split(
            new[] { ' ', '\t', '\r', '\n' },
            StringSplitOptions.RemoveEmptyEntries);
    }

    private static void AppendWord(StringBuilder builder, string word)
    {
        if (builder.Length > 0)
        {
            builder.Append(' ');
        }

        builder.Append(word);
    }

    private static string AppendEllipsis(string line, int maxChars)
    {
        string trimmed = line.TrimEnd();
        if (trimmed.Length < maxChars)
        {
            return trimmed + Ellipsis;
        }

        // Убираем слова с конца, пока «…» не влезет: так текст обрывается по границе слова,
        // а не посреди слова, как раньше при тупом обрезании по символам.
        string candidate = trimmed;
        while (true)
        {
            int space = candidate.LastIndexOf(' ');
            if (space <= 0)
            {
                break;
            }

            candidate = candidate[..space].TrimEnd();
            if (candidate.Length == 0)
            {
                break;
            }

            if (candidate.Length + Ellipsis.Length <= maxChars)
            {
                return candidate + Ellipsis;
            }
        }

        return trimmed[..Math.Max(0, maxChars - 1)] + Ellipsis;
    }

    private static string AppendEllipsis(string line, Func<string, float> measure, float maxWidth)
    {
        string trimmed = line.TrimEnd();
        if (measure(trimmed + Ellipsis) <= maxWidth)
        {
            return trimmed + Ellipsis;
        }

        // Аналогично измеряемому варианту: сначала пробуем отбросить целое слово, а не резать
        // его посередине. Серединная обрезка остаётся лишь для одного слова шире строки.
        string candidate = trimmed;
        while (true)
        {
            int space = candidate.LastIndexOf(' ');
            if (space <= 0)
            {
                break;
            }

            candidate = candidate[..space].TrimEnd();
            if (candidate.Length == 0)
            {
                break;
            }

            if (measure(candidate + Ellipsis) <= maxWidth)
            {
                return candidate + Ellipsis;
            }
        }

        return EllipsizeMeasured(trimmed, measure, maxWidth);
    }

    private static string EllipsizeMeasured(string text, Func<string, float> measure, float maxWidth)
    {
        string trimmed = text.TrimEnd();
        if (trimmed.Length == 0)
        {
            return Ellipsis;
        }

        if (measure(trimmed) <= maxWidth)
        {
            return trimmed;
        }

        if (measure(Ellipsis) > maxWidth)
        {
            return string.Empty;
        }

        int low = 0;
        int high = trimmed.Length;
        while (low < high)
        {
            int mid = (low + high + 1) / 2;
            if (measure(trimmed[..mid].TrimEnd() + Ellipsis) <= maxWidth)
            {
                low = mid;
            }
            else
            {
                high = mid - 1;
            }
        }

        return low <= 0 ? Ellipsis : trimmed[..low].TrimEnd() + Ellipsis;
    }

    private static string TakePrefix(string word, Func<string, float> measure, float maxWidth)
    {
        int low = 0;
        int high = word.Length;
        while (low < high)
        {
            int mid = (low + high + 1) / 2;
            if (measure(word[..mid]) <= maxWidth)
            {
                low = mid;
            }
            else
            {
                high = mid - 1;
            }
        }

        return low <= 0 ? string.Empty : word[..low];
    }

    private static float Finite(float value) => float.IsFinite(value) ? value : 0f;
}