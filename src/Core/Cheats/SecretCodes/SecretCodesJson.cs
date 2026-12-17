using System;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DarkSpace.Core.Cheats.SecretCodes;

/// <summary>
/// Общие детерминированные границы и JSON-настройки модуля секретных кодов.
/// </summary>
/// <remarks>
/// <para>
/// Модуль не читает системные часы, не использует системный ГПСЧ и не зависит от культуры:
/// игровое время передаётся вызывающим слоем явным параметром (в секундах, <see cref="double"/>).
/// </para>
/// <para>
/// JSON сериализуется в camelCase с отступами и инвариантной культурой.
/// </para>
/// </remarks>
public static class SecretCodesJson
{
    /// <summary>Текущая версия схемы состояния секретных кодов и журнала аудита.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Максимальная длина идентификатора кода/эффекта.</summary>
    public const int MaxCodeIdLength = 64;

    /// <summary>Максимальная длина строки деталей операции в журнале аудита.</summary>
    public const int MaxDetailLength = 240;

    /// <summary>Максимальная длина идентификатора актора в журнале аудита.</summary>
    public const int MaxActorLength = 64;

    /// <summary>Готовые настройки сериализации: camelCase, отступы, инвариантная культура.</summary>
    public static JsonSerializerOptions Options { get; } = CreateOptions();

    /// <summary>Создаёт новые настройки сериализации модуля секретных кодов.</summary>
    /// <returns>Настройки <see cref="JsonSerializer"/> для состояния и журнала аудита.</returns>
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
    /// <returns>Обрезанная строка без пробелов по краям.</returns>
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

    /// <summary>Проверяет, что значение времени корректно: конечное и неотрицательное.</summary>
    /// <param name="seconds">Игровое время в секундах.</param>
    /// <returns><see langword="true"/>, если значение можно использовать в логике.</returns>
    public static bool IsValidSeconds(double seconds) => double.IsFinite(seconds) && seconds >= 0.0;

    /// <summary>Приводит игровое время к неотрицательному конечному значению.</summary>
    /// <param name="seconds">Исходное значение.</param>
    /// <returns>0 для NaN/бесконечности/отрицательных значений, иначе исходное значение.</returns>
    public static double SanitizeSeconds(double seconds)
        => IsValidSeconds(seconds) ? seconds : 0.0;

    /// <summary>Форматирует игровое время инвариантно к культуре.</summary>
    /// <param name="seconds">Игровое время в секундах.</param>
    /// <returns>Строка с точностью до тысячных долей секунды.</returns>
    public static string FormatSeconds(double seconds)
        => SanitizeSeconds(seconds).ToString("0.###", CultureInfo.InvariantCulture);
}
