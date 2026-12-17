using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DarkSpace.Core.Systems.MultiStar;

/// <summary>
/// JSON-сериализация конфигурации, состояния и системы кратных звёзд (schema 1).
/// </summary>
/// <remarks>
/// Используется <see cref="System.Text.Json"/> с camelCase-именами и строковыми перечислениями;
/// форматирование и разбор детерминированы и не зависят от текущей культуры. Неподдерживаемая
/// версия схемы приводит к <see cref="InvalidDataException"/>, повреждённый JSON — к
/// <see cref="JsonException"/>.
/// </remarks>
public static class MultiStarJson
{
    /// <summary>Версия схемы JSON для конфигурации и состояния.</summary>
    public const int SchemaVersion = 1;

    private static readonly JsonSerializerOptions Options = CreateOptions();

    /// <summary>Сериализует конфигурацию (предварительно валидируя её).</summary>
    /// <param name="config">Конфигурация.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="config"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">Если версия схемы конфигурации не поддерживается.</exception>
    /// <exception cref="ArgumentException">Если конфигурация некорректна.</exception>
    public static string SerializeConfig(MultiStarConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        config.Validate();
        return JsonSerializer.Serialize(config, Options);
    }

    /// <summary>Разбирает и валидирует конфигурацию из JSON.</summary>
    /// <param name="json">JSON-строка.</param>
    /// <exception cref="JsonException">Если JSON пуст или повреждён.</exception>
    /// <exception cref="InvalidDataException">Если версия схемы не поддерживается.</exception>
    /// <exception cref="ArgumentException">Если конфигурация некорректна.</exception>
    public static MultiStarConfig DeserializeConfig(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new JsonException("Пустой JSON конфигурации MultiStar.");
        }

        MultiStarConfig? config;
        try
        {
            config = JsonSerializer.Deserialize<MultiStarConfig>(json, Options);
        }
        catch (JsonException)
        {
            throw;
        }

        if (config is null)
        {
            throw new JsonException("Не удалось разобрать конфигурацию MultiStar.");
        }

        if (config.SchemaVersion != SchemaVersion)
        {
            throw new InvalidDataException(
                $"Неподдерживаемая версия схемы конфигурации MultiStar: {config.SchemaVersion} (ожидается {SchemaVersion}).");
        }

        config.Validate();
        return config;
    }

    /// <summary>Сериализует состояние (с нормализацией полей).</summary>
    /// <param name="state">Состояние.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static string SerializeState(MultiStarState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        state.Normalize();
        return JsonSerializer.Serialize(state, Options);
    }

    /// <summary>Разбирает состояние, проверяет схему и нормализует поля.</summary>
    /// <param name="json">JSON-строка.</param>
    /// <exception cref="JsonException">Если JSON пуст или повреждён.</exception>
    /// <exception cref="InvalidDataException">Если версия схемы не поддерживается.</exception>
    public static MultiStarState DeserializeState(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new JsonException("Пустой JSON состояния MultiStar.");
        }

        MultiStarState? state = JsonSerializer.Deserialize<MultiStarState>(json, Options);
        if (state is null)
        {
            throw new JsonException("Не удалось разобрать состояние MultiStar.");
        }

        if (state.SchemaVersion != SchemaVersion)
        {
            throw new InvalidDataException(
                $"Неподдерживаемая версия схемы состояния MultiStar: {state.SchemaVersion} (ожидается {SchemaVersion}).");
        }

        state.Normalize();
        return state;
    }

    /// <summary>Сериализует систему целиком.</summary>
    /// <param name="system">Кратная система.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="system"/> равен <see langword="null"/>.</exception>
    public static string SerializeSystem(MultiStarSystem system)
    {
        ArgumentNullException.ThrowIfNull(system);
        return JsonSerializer.Serialize(system, Options);
    }

    /// <summary>Разбирает систему из JSON.</summary>
    /// <param name="json">JSON-строка.</param>
    /// <exception cref="JsonException">Если JSON пуст или повреждён.</exception>
    public static MultiStarSystem DeserializeSystem(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new JsonException("Пустой JSON системы MultiStar.");
        }

        MultiStarSystem? system = JsonSerializer.Deserialize<MultiStarSystem>(json, Options);
        return system ?? throw new JsonException("Не удалось разобрать систему MultiStar.");
    }

    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
            WriteIndented = false,
            DefaultIgnoreCondition = JsonIgnoreCondition.Never,
            NumberHandling = JsonNumberHandling.Strict,
            Converters = { new JsonStringEnumConverter() },
        };
        return options;
    }
}
