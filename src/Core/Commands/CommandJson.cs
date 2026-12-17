using System;
using System.Text.Json;
using DarkSpace.Core.Sandbox;

namespace DarkSpace.Core.Commands;

/// <summary>Числовые границы каталога команд и общие настройки JSON.</summary>
/// <remarks>
/// Границы согласованы с лимитами песочницы: выдача груза не превышает
/// <see cref="SandboxLimits.MaxGrantQuantity"/>, деньги — <see cref="SandboxLimits.MaxCreditsPerGrant"/>.
/// </remarks>
public static class CommandLimits
{
    /// <summary>Максимальное количество груза за одну команду.</summary>
    public const long MaxCargoCount = SandboxLimits.MaxGrantQuantity;

    /// <summary>Максимальная сумма кредитов за одну команду.</summary>
    public const double MaxMoney = SandboxLimits.MaxCreditsPerGrant;

    /// <summary>Максимальное абсолютное значение отношения.</summary>
    public const int MaxRelationship = 1000;

    /// <summary>Максимальное число союзников за одну команду.</summary>
    public const int MaxAllies = 64;

    /// <summary>Максимальный радиус отладочного запроса, м.</summary>
    public const int MaxRadius = 100_000;

    /// <summary>Максимальный размер прыжка для отладочного перелёта.</summary>
    public const int MaxJumpSize = 1_000;

    /// <summary>Максимальная длительность суток в секундах.</summary>
    public const long MaxDaySeconds = 10_000_000;

    /// <summary>Максимальная длительность года в секундах.</summary>
    public const long MaxYearSeconds = 1_000_000_000;

    /// <summary>Максимум подсказок автодополнения.</summary>
    public const int MaxSuggestions = 8;

    /// <summary>Максимум недавних команд в состоянии каталога.</summary>
    public const int MaxRecentCommands = 16;

    /// <summary>Максимум отключённых команд в состоянии каталога.</summary>
    public const int MaxDisabledCommands = 128;

    /// <summary>Максимум закреплённых команд в состоянии каталога.</summary>
    public const int MaxPinnedCommands = 32;
}

/// <summary>Детерминированные границы и JSON-настройки модуля команд.</summary>
/// <remarks>
/// Модуль не обращается к системным часам и генераторам случайных чисел: игровое время
/// и мировой сид передаются вызывающим слоем. JSON — camelCase, инвариантная культура.
/// </remarks>
public static class CommandJson
{
    /// <summary>Текущая версия схемы состояния каталога.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Максимальная длина ключа команды или аргумента.</summary>
    public const int MaxKeyLength = 64;

    /// <summary>Максимальная длина сообщения об ошибке.</summary>
    public const int MaxMessageLength = 240;

    /// <summary>Максимальная длина строки аргументов для аудита.</summary>
    public const int MaxArgumentsLength = 240;

    /// <summary>Готовые настройки сериализации модуля команд.</summary>
    public static JsonSerializerOptions Options => SandboxJson.Options;

    /// <summary>Обрезает и нормализует строку до заданной длины.</summary>
    /// <param name="value">Исходная строка.</param>
    /// <param name="maxLength">Максимальная длина.</param>
    public static string NormalizeText(string? value, int maxLength)
        => SandboxJson.NormalizeText(value, maxLength);

    /// <summary>Кламп целого значения в диапазон.</summary>
    /// <param name="value">Исходное значение.</param>
    /// <param name="min">Нижняя граница.</param>
    /// <param name="max">Верхняя граница.</param>
    public static int Clamp(int value, int min, int max) => SandboxJson.Clamp(value, min, max);

    /// <summary>Кламп длинного целого значения в диапазон.</summary>
    /// <param name="value">Исходное значение.</param>
    /// <param name="min">Нижняя граница.</param>
    /// <param name="max">Верхняя граница.</param>
    public static long Clamp(long value, long min, long max) => SandboxJson.Clamp(value, min, max);

    /// <summary>Кламп вещественного значения; NaN и бесконечность заменяются нижней границей.</summary>
    /// <param name="value">Исходное значение.</param>
    /// <param name="min">Нижняя граница.</param>
    /// <param name="max">Верхняя граница.</param>
    public static double Clamp(double value, double min, double max) => SandboxJson.Clamp(value, min, max);

    /// <summary>Проверяет, что роль игрока определена.</summary>
    /// <param name="role">Роль.</param>
    public static bool IsValidRole(PlayerRole role) => SandboxJson.IsValidRole(role);

    /// <summary>Проверяет, что строка похожа на ключ команды.</summary>
    /// <param name="value">Проверяемая строка.</param>
    public static bool IsValidKey(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        string trimmed = value.Trim();
        if (trimmed.Length > MaxKeyLength)
        {
            return false;
        }

        for (int i = 0; i < trimmed.Length; i++)
        {
            char c = trimmed[i];
            bool valid = char.IsLetterOrDigit(c) || c is '_' or '-' or '.';
            if (!valid)
            {
                return false;
            }
        }

        return true;
    }
}