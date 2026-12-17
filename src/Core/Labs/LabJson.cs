using System.Text.Json;
using System.Text.Json.Serialization;

namespace DarkSpace.Core.Labs;

/// <summary>Общие настройки JSON-сериализации лабораторий (camelCase, строковые перечисления, комментарии/запятые).</summary>
public static class LabJson
{
    private static readonly JsonSerializerOptions Options = CreateOptions();

    /// <summary>Создаёт новые настройки сериализации схемы 1.</summary>
    public static JsonSerializerOptions CreateOptions() => new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    /// <summary>Сериализует значение в JSON с настройками лабораторий.</summary>
    /// <typeparam name="T">Тип значения.</typeparam>
    /// <param name="value">Значение.</param>
    public static string Serialize<T>(T value) => JsonSerializer.Serialize(value, Options);

    /// <summary>Разбирает JSON с настройками лабораторий (исключения System.Text.Json не преобразуются).</summary>
    /// <typeparam name="T">Тип значения.</typeparam>
    /// <param name="json">JSON-строка.</param>
    public static T? Deserialize<T>(string json) => JsonSerializer.Deserialize<T>(json, Options);
}
