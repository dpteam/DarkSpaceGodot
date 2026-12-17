using System;
using System.Globalization;
using System.Text;

namespace DarkSpace.Core.Diary;

/// <summary>
/// Санитизация текстов дневника и защита от утечки личных данных.
/// </summary>
/// <remarks>
/// <para>
/// Тексты дневника попадают в файл профиля, поэтому на входе они очищаются от управляющих и
/// форматирующих символов, пробелы схлопываются, длина ограничивается, а личные пути,
/// адреса почты и значения токенов маскируются. Функции чистые, культурно-независимые и не
/// зависят от состояния мира.
/// </para>
/// <para>
/// Юмор дневника направлен на ситуации, фракции, лор и самого рассказчика; правила
/// безопасности не пропускают личные данные и служебные пометки, чтобы запись можно было
/// безопасно показать другому игроку в кооперативе.
/// </para>
/// </remarks>
public static class DiarySafety
{
    /// <summary>Абсолютный предел длины любого текста дневника.</summary>
    public const int MaxLength = DiaryEntry.MaxTextLength;

    private const string MaskMail = "<почта>";
    private const string MaskSecret = "<скрыто>";

    private static readonly string[] SecretMarkers =
    {
        "token", "password", "passwd", "secret", "apikey", "api_key",
        "пароль", "секрет", "токен", "код комнаты", "room code",
    };

    /// <summary>Очищает текст: управляющие символы, лишние пробелы, личные данные, длина.</summary>
    /// <param name="raw">Исходная строка (может быть <see langword="null"/>).</param>
    /// <param name="maxLength">Максимальная длина результата (1…<see cref="MaxLength"/>).</param>
    /// <returns>Очищенный текст (возможно, пустой).</returns>
    public static string Sanitize(string? raw, int maxLength)
    {
        if (string.IsNullOrEmpty(raw))
        {
            return string.Empty;
        }

        int limit = Math.Clamp(maxLength, 1, MaxLength);
        string collapsed = CollapseWhitespace(raw, limit + 256);
        string masked = MaskPrivate(collapsed);
        return TrimTo(masked, limit).Trim();
    }

    /// <summary>Проверяет, содержит ли текст личные данные или секреты.</summary>
    /// <param name="text">Текст (может быть <see langword="null"/>).</param>
    public static bool ContainsPrivateData(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        if (ContainsUserPath(text) || ContainsEmail(text))
        {
            return true;
        }

        string lower = text.ToLowerInvariant();
        for (int i = 0; i < SecretMarkers.Length; i++)
        {
            int index = lower.IndexOf(SecretMarkers[i], StringComparison.Ordinal);
            if (index < 0)
            {
                continue;
            }

            int separator = index + SecretMarkers[i].Length;
            while (separator < lower.Length && char.IsWhiteSpace(lower[separator]))
            {
                separator++;
            }

            if (separator < lower.Length && (lower[separator] == '=' || lower[separator] == ':'))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Маскирует личные пути, адреса почты и значения токенов.</summary>
    /// <param name="text">Текст (может быть <see langword="null"/>).</param>
    /// <returns>Текст без личных данных (возможно, пустой).</returns>
    public static string MaskPrivate(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        string result = MaskUserPaths(text);
        result = MaskEmails(result);
        result = MaskSecrets(result);
        return result;
    }

    private static string CollapseWhitespace(string raw, int hardLimit)
    {
        var builder = new StringBuilder(Math.Min(raw.Length, hardLimit));
        bool lastSpace = false;
        foreach (char c in raw)
        {
            if (builder.Length >= hardLimit)
            {
                break;
            }

            if (char.IsControl(c) || char.GetUnicodeCategory(c) == UnicodeCategory.Format)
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

            builder.Append(c);
            lastSpace = false;
        }

        return builder.ToString();
    }

    private static string TrimTo(string text, int limit)
    {
        if (text.Length <= limit)
        {
            return text;
        }

        string cut = text.Substring(0, limit);
        if (cut.Length > 0 && char.IsHighSurrogate(cut[^1]))
        {
            cut = cut.Substring(0, cut.Length - 1);
        }

        return cut.Trim();
    }

    private static bool ContainsUserPath(string text)
        => text.Contains("C:\\Users\\", StringComparison.OrdinalIgnoreCase)
            || text.Contains("/home/", StringComparison.OrdinalIgnoreCase)
            || text.Contains("/Users/", StringComparison.OrdinalIgnoreCase);

    private static bool ContainsEmail(string text)
    {
        int at = text.IndexOf('@');
        while (at >= 0)
        {
            if (LooksLikeEmail(text, at))
            {
                return true;
            }

            at = text.IndexOf('@', at + 1);
        }

        return false;
    }

    private static bool LooksLikeEmail(string text, int at)
    {
        int left = at - 1;
        while (left >= 0 && IsEmailChar(text[left]))
        {
            left--;
        }

        int right = at + 1;
        bool dot = false;
        while (right < text.Length && IsEmailChar(text[right]))
        {
            dot |= text[right] == '.';
            right++;
        }

        return at - left > 1 && right - at > 3 && dot;
    }

    private static bool IsEmailChar(char c)
        => char.IsLetterOrDigit(c) || c is '.' or '_' or '-' or '%' or '+';

    private static string MaskUserPaths(string text)
    {
        string result = MaskPathAfter(text, "C:\\Users\\", '\\');
        result = MaskPathAfter(result, "/home/", '/');
        result = MaskPathAfter(result, "/Users/", '/');
        return result;
    }

    private static string MaskPathAfter(string text, string prefix, char separator)
    {
        int start = text.IndexOf(prefix, StringComparison.OrdinalIgnoreCase);
        while (start >= 0)
        {
            int valueStart = start + prefix.Length;
            int valueEnd = valueStart;
            while (valueEnd < text.Length && text[valueEnd] != separator && !char.IsWhiteSpace(text[valueEnd]))
            {
                valueEnd++;
            }

            if (valueEnd <= valueStart)
            {
                start = text.IndexOf(prefix, valueStart, StringComparison.OrdinalIgnoreCase);
                continue;
            }

            text = string.Concat(text.AsSpan(0, start), "<путь>", text.AsSpan(valueEnd));
            start = text.IndexOf(prefix, start + 6, StringComparison.OrdinalIgnoreCase);
        }

        return text;
    }

    private static string MaskEmails(string text)
    {
        int at = text.IndexOf('@');
        while (at >= 0)
        {
            if (!LooksLikeEmail(text, at))
            {
                at = text.IndexOf('@', at + 1);
                continue;
            }

            int left = at - 1;
            while (left >= 0 && IsEmailChar(text[left]))
            {
                left--;
            }

            int right = at + 1;
            while (right < text.Length && IsEmailChar(text[right]))
            {
                right++;
            }

            int start = left + 1;
            text = string.Concat(text.AsSpan(0, start), MaskMail, text.AsSpan(right));
            at = text.IndexOf('@', start + MaskMail.Length);
        }

        return text;
    }

    private static string MaskSecrets(string text)
    {
        string lower = text.ToLowerInvariant();
        for (int markerIndex = 0; markerIndex < SecretMarkers.Length; markerIndex++)
        {
            string marker = SecretMarkers[markerIndex];
            int index = lower.IndexOf(marker, StringComparison.Ordinal);
            while (index >= 0)
            {
                int separator = index + marker.Length;
                while (separator < lower.Length && char.IsWhiteSpace(lower[separator]))
                {
                    separator++;
                }

                if (separator >= lower.Length || (lower[separator] != '=' && lower[separator] != ':'))
                {
                    index = lower.IndexOf(marker, index + marker.Length, StringComparison.Ordinal);
                    continue;
                }

                int valueStart = separator + 1;
                while (valueStart < lower.Length && char.IsWhiteSpace(lower[valueStart]))
                {
                    valueStart++;
                }

                int valueEnd = valueStart;
                while (valueEnd < lower.Length && !char.IsWhiteSpace(lower[valueEnd]))
                {
                    valueEnd++;
                }

                if (valueEnd <= valueStart)
                {
                    index = lower.IndexOf(marker, valueStart, StringComparison.Ordinal);
                    continue;
                }

                text = string.Concat(text.AsSpan(0, index), MaskSecret, text.AsSpan(valueEnd));
                lower = text.ToLowerInvariant();
                index = lower.IndexOf(marker, index + MaskSecret.Length, StringComparison.Ordinal);
            }
        }

        return text;
    }
}