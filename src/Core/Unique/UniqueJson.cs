using System.Text.Json;
using System.Text.Json.Serialization;

namespace DarkSpace.Core.Unique;

/// <summary>Общие настройки JSON-сериализации срезов необычных механик (схема 1).</summary>
public static class UniqueJson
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

    /// <summary>Сериализует значение в JSON с настройками срезов.</summary>
    /// <typeparam name="T">Тип значения.</typeparam>
    /// <param name="value">Значение.</param>
    public static string Serialize<T>(T value) => JsonSerializer.Serialize(value, Options);

    /// <summary>Разбирает JSON с настройками срезов (исключения System.Text.Json не преобразуются).</summary>
    /// <typeparam name="T">Тип значения.</typeparam>
    /// <param name="json">JSON-строка.</param>
    public static T? Deserialize<T>(string json) => JsonSerializer.Deserialize<T>(json, Options);
}
