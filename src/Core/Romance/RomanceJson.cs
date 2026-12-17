using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DarkSpace.Core.Romance;

/// <summary>Границы и JSON-настройки модуля романтики.</summary>
/// <remarks>Все значения культуронезависимы; игровое время передаётся вызывающим слоем явно.</remarks>
public static class RomanceJson
{
    /// <summary>Текущая версия схемы состояния романтики.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Максимальная длина текста письма/заметки.</summary>
    public const int MaxTextLength = 320;

    /// <summary>Максимальная длина короткой реплики.</summary>
    public const int MaxLineLength = 160;

    /// <summary>Максимальная длина имени/идентификатора.</summary>
    public const int MaxNameLength = 64;

    /// <summary>Готовые настройки сериализации: camelCase, строковые enum, инвариантная культура.</summary>
    public static JsonSerializerOptions Options { get; } = CreateOptions();

    /// <summary>Создаёт новые настройки сериализации модуля.</summary>
    public static JsonSerializerOptions CreateOptions() => new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
        Converters = { new JsonStringEnumConverter() },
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

    /// <summary>Кламп целого значения в диапазон (границы можно передавать в любом порядке).</summary>
    /// <param name="value">Значение.</param>
    /// <param name="min">Граница.</param>
    /// <param name="max">Граница.</param>
    public static int Clamp(int value, int min, int max)
    {
        if (min > max)
        {
            (min, max) = (max, min);
        }

        return value < min ? min : value > max ? max : value;
    }

    /// <summary>Кламп вещественного значения; NaN и бесконечность заменяются нижней границей.</summary>
    /// <param name="value">Значение.</param>
    /// <param name="min">Граница.</param>
    /// <param name="max">Граница.</param>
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

    /// <summary>Проверяет, что значение перечисления определено.</summary>
    /// <typeparam name="TEnum">Тип перечисления.</typeparam>
    /// <param name="value">Значение.</param>
    public static bool IsDefined<TEnum>(TEnum value)
        where TEnum : struct, Enum => Enum.IsDefined(value);
}
