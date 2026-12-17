using System;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DarkSpace.Core.Sandbox;

/// <summary>
/// Общие детерминированные границы и JSON-настройки модуля песочницы.
/// </summary>
/// <remarks>
/// Значения не зависят от культуры и часов: весь модуль получает игровое время явным
/// параметром. JSON сериализуется в camelCase с инвариантной культурой.
/// </remarks>
public static class SandboxJson
{
    /// <summary>Текущая версия схемы данных песочницы (сессия, сейв-метка, журнал, политика).</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Максимальная длина причины операции.</summary>
    public const int MaxReasonLength = 200;

    /// <summary>Минимальная длина причины операции.</summary>
    public const int MinReasonLength = 3;

    /// <summary>Максимальная длина идентификатора/имени игрока в данных песочницы.</summary>
    public const int MaxActorLength = 64;

    /// <summary>Максимальная длина строки деталей операции.</summary>
    public const int MaxDetailLength = 240;

    /// <summary>Максимальная длина идентификатора сессии/комнаты.</summary>
    public const int MaxSessionLength = 64;

    /// <summary>Готовые настройки сериализации: camelCase, отступы, инвариантная культура.</summary>
    public static JsonSerializerOptions Options { get; } = CreateOptions();

    /// <summary>Создаёт новые настройки сериализации модуля песочницы.</summary>
    public static JsonSerializerOptions CreateOptions() => new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>Обрезает и нормализует строку до заданной длины.</summary>
    /// <param name="value">Исходная строка (может быть <see langword="null"/>).</param>
    /// <param name="maxLength">Максимальная длина результата.</param>
    public static string NormalizeText(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        string trimmed = value.Trim();
        if (maxLength <= 0 || trimmed.Length <= maxLength)
        {
            return trimmed;
        }

        return trimmed[..maxLength];
    }

    /// <summary>Проверяет, что причина операции задана и укладывается в границы.</summary>
    /// <param name="reason">Причина операции.</param>
    public static bool HasReason(string? reason)
    {
        string normalized = NormalizeText(reason, MaxReasonLength);
        return normalized.Length >= MinReasonLength;
    }

    /// <summary>Кламп целого значения в диапазон.</summary>
    /// <param name="value">Исходное значение.</param>
    /// <param name="min">Нижняя граница.</param>
    /// <param name="max">Верхняя граница.</param>
    public static int Clamp(int value, int min, int max)
    {
        if (min > max)
        {
            (min, max) = (max, min);
        }

        return value < min ? min : value > max ? max : value;
    }

    /// <summary>Кламп длинного целого значения в диапазон.</summary>
    /// <param name="value">Исходное значение.</param>
    /// <param name="min">Нижняя граница.</param>
    /// <param name="max">Верхняя граница.</param>
    public static long Clamp(long value, long min, long max)
    {
        if (min > max)
        {
            (min, max) = (max, min);
        }

        return value < min ? min : value > max ? max : value;
    }

    /// <summary>Кламп вещественного значения; NaN и бесконечность заменяются нижней границей.</summary>
    /// <param name="value">Исходное значение.</param>
    /// <param name="min">Нижняя граница.</param>
    /// <param name="max">Верхняя граница.</param>
    public static double Clamp(double value, double min, double max)
    {
        if (min > max)
        {
            (min, max) = (max, min);
        }

        if (!double.IsFinite(value))
        {
            return min;
        }

        return value < min ? min : value > max ? max : value;
    }

    /// <summary>Проверяет, что роль игрока определена.</summary>
    /// <param name="role">Роль.</param>
    public static bool IsValidRole(PlayerRole role) => Enum.IsDefined(typeof(PlayerRole), role);

    /// <summary>Проверяет, что режим песочницы определён.</summary>
    /// <param name="mode">Режим.</param>
    public static bool IsValidMode(SandboxMode mode) => mode is SandboxMode.Off or SandboxMode.On;

    /// <summary>Форматирует неотрицательное 64-битное значение как 16 hex-символов.</summary>
    /// <param name="value">Значение.</param>
    public static string Hex16(ulong value) => value.ToString("x16", CultureInfo.InvariantCulture);

    /// <summary>Проверяет, что строка состоит ровно из 32 hex-символов.</summary>
    /// <param name="value">Проверяемая строка.</param>
    public static bool IsHex32(string? value)
    {
        if (value is null || value.Length != 32)
        {
            return false;
        }

        for (int i = 0; i < value.Length; i++)
        {
            char c = value[i];
            bool hex = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
            if (!hex)
            {
                return false;
            }
        }

        return true;
    }
}