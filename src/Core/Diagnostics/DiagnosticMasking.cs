using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace DarkSpace.Core.Diagnostics;

/// <summary>
/// Очистка строк диагностического журнала от приватного: имён пользователей в путях,
/// токенов/паролей/кодов комнат, управляющих символов и слишком длинных хвостов.
/// </summary>
/// <remarks>
/// Журнал может содержать тексты исключений и параметры сети, поэтому маскирование
/// выполняется на входе (в <see cref="DiagnosticJournal"/>) и повторно при экспорте.
/// Регулярные выражения ограничены таймаутом, чтобы «злая» строка не подвесила игру.
/// </remarks>
public static class DiagnosticMasking
{
    /// <summary>Максимальная длина одного поля после очистки.</summary>
    public const int DefaultMaxLength = 240;

    /// <summary>Замена скрытого значения.</summary>
    public const string HiddenValue = "[скрыто]";

    private static readonly Regex UserPathPattern = new(
        @"[A-Za-z]:\\Users\\[^\\\s]+|/home/[^/\s]+|/Users/[^/\s]+",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        TimeSpan.FromMilliseconds(100));

    private static readonly Regex SecretPattern = new(
        @"(?<key>token|password|passwd|secret|room\s*code|roomcode|код\s*комнаты)\s*[:=]\s*\S+",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        TimeSpan.FromMilliseconds(100));

    private static readonly Regex SecretKeyPattern = new(
        @"^(token|password|passwd|secret|room\s*code|roomcode|код\s*комнаты)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        TimeSpan.FromMilliseconds(100));

    /// <summary>
    /// Очищает значение: убирает управляющие символы, скрывает личные пути и секреты,
    /// обрезает длину. Пустое значение остаётся пустым.
    /// </summary>
    /// <param name="value">Сырое значение.</param>
    /// <param name="maxLength">Предел длины; значения меньше 16 поднимаются до 16.</param>
    /// <returns>Безопасная строка без переводов строк.</returns>
    public static string Mask(string? value, int maxLength = DefaultMaxLength)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        int limit = Math.Clamp(maxLength, 16, 4096);
        var builder = new StringBuilder(Math.Min(value.Length, limit + 8));
        foreach (char c in value)
        {
            builder.Append(char.IsControl(c) ? ' ' : c);
        }

        string text = builder.ToString().Trim();
        try
        {
            text = UserPathPattern.Replace(text, "…");
            text = SecretPattern.Replace(text, "${key}: " + HiddenValue);
        }
        catch (RegexMatchTimeoutException)
        {
            return HiddenValue;
        }

        text = text.Trim();
        if (text.Length > limit)
        {
            text = text[..limit] + "…";
        }

        return text;
    }

    /// <summary>
    /// Очищает список полей контекста, сохраняя порядок. Пустые ключи отбрасываются,
    /// значение очищается, ключ ограничен 48 символами.
    /// </summary>
    /// <param name="context">Поля key=value; допускается <see langword="null"/>.</param>
    /// <returns>Новый неизменяемый список.</returns>
    public static IReadOnlyList<KeyValuePair<string, string>> MaskContext(
        IEnumerable<KeyValuePair<string, string>>? context)
    {
        if (context is null)
        {
            return Array.Empty<KeyValuePair<string, string>>();
        }

        var result = new List<KeyValuePair<string, string>>();
        foreach (KeyValuePair<string, string> pair in context)
        {
            string key = Mask(pair.Key, 48);
            if (key.Length == 0)
            {
                continue;
            }

            string value = IsSecretKey(key) ? HiddenValue : Mask(pair.Value);
            result.Add(new KeyValuePair<string, string>(key, value));
        }

        return result;
    }

    private static bool IsSecretKey(string key)
    {
        try
        {
            return SecretKeyPattern.IsMatch(key);
        }
        catch (RegexMatchTimeoutException)
        {
            return true;
        }
    }
}