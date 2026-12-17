using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using DarkSpace.Core.PlayerEditor;

namespace DarkSpace.Core.CharacterCreation;

/// <summary>
/// JSON-сериализация <see cref="NewGameSetup"/> (schema 1, camelCase, инвариантная культура).
/// </summary>
/// <remarks>
/// <para>
/// Чтение строгое к повреждённому JSON и будущим версиям схемы: пустой/битый JSON и
/// <c>schemaVersion</c> вне <c>0..1</c> отвергаются <see cref="InvalidDataException"/>.
/// Схема 0 считается legacy-записью и мигрирует в 1 с дефолтами. Неизвестные поля
/// игнорируются, значения перечислений читаются строками camelCase.
/// </para>
/// <para>
/// Старый профиль пилота (<c>player_profile.json</c> только с внешностью) не ломает загрузку:
/// <see cref="FromLegacyProfileJson"/> возвращает настройки по умолчанию, а если в профиле уже
/// есть аддитивный блок <see cref="SetupPropertyName"/> — читает его.
/// </para>
/// </remarks>
public static class CharacterCreationJson
{
    /// <summary>Текущая версия схемы JSON настроек.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Аддитивное поле профиля пилота для блока настроек новой игры.</summary>
    public const string SetupPropertyName = "characterSetup";

    private static readonly JsonSerializerOptions Options = new()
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

    /// <summary>Сериализует настройки в детерминированный JSON camelCase.</summary>
    /// <param name="setup">Настройки.</param>
    /// <exception cref="ArgumentNullException">Настройки равны <see langword="null"/>.</exception>
    public static string ToJson(NewGameSetup setup)
    {
        ArgumentNullException.ThrowIfNull(setup);
        NewGameSetup copy = setup.Clone();
        copy.Normalize();
        return JsonSerializer.Serialize(copy, Options);
    }

    /// <summary>Разбирает и нормализует JSON настроек.</summary>
    /// <param name="json">JSON, созданный <see cref="ToJson"/> (или схема 0).</param>
    /// <exception cref="ArgumentNullException">JSON равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">JSON пуст, повреждён, содержит неверные значения или будущую схему.</exception>
    public static NewGameSetup FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустой JSON настроек новой игры.");
        }

        try
        {
            NewGameSetup? setup = JsonSerializer.Deserialize<NewGameSetup>(json, Options);
            if (setup is null)
            {
                throw new InvalidDataException("JSON настроек новой игры не содержит объекта.");
            }

            if (setup.SchemaVersion < 0 || setup.SchemaVersion > CurrentSchemaVersion)
            {
                throw new InvalidDataException(
                    $"Несовместимая версия схемы настроек новой игры: {setup.SchemaVersion}.");
            }

            if (!Enum.IsDefined(setup.Profession) || !Enum.IsDefined(setup.Mode) || !Enum.IsDefined(setup.Difficulty))
            {
                throw new InvalidDataException("Настройки новой игры содержат неизвестное значение перечисления.");
            }

            if (setup.SchemaVersion == 0)
            {
                MigrateFromV0(setup);
            }

            if (setup.Nickname is null)
            {
                throw new InvalidDataException("Настройки новой игры содержат пустой ник.");
            }

            setup.Normalize();
            return setup;
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Повреждённый JSON настроек новой игры.", ex);
        }
        catch (NotSupportedException ex)
        {
            throw new InvalidDataException("Неподдерживаемый формат настроек новой игры.", ex);
        }
    }

    /// <summary>Пытается разобрать JSON настроек без исключения.</summary>
    /// <param name="json">JSON настроек (может быть <see langword="null"/>).</param>
    /// <param name="setup">Нормализованные настройки или <see langword="null"/> при ошибке.</param>
    public static bool TryFromJson(string? json, out NewGameSetup? setup)
    {
        setup = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            setup = FromJson(json);
            return true;
        }
        catch (InvalidDataException)
        {
            return false;
        }
        catch (ArgumentNullException)
        {
            return false;
        }
    }

    /// <summary>
    /// Достаёт настройки новой игры из старого или нового JSON профиля пилота. Старый профиль
    /// без блока <see cref="SetupPropertyName"/> и повреждённый JSON дают настройки по умолчанию.
    /// </summary>
    /// <param name="profileJson">JSON профиля пилота (может быть <see langword="null"/>).</param>
    public static NewGameSetup FromLegacyProfileJson(string? profileJson)
    {
        if (string.IsNullOrWhiteSpace(profileJson))
        {
            return NewGameSetup.CreateDefault();
        }

        string? block = PlayerProfileJson.ExtractProperty(profileJson, SetupPropertyName);
        if (block is not null && TryFromJson(block, out NewGameSetup? setup) && setup is not null)
        {
            return setup;
        }

        return NewGameSetup.CreateDefault();
    }

    private static void MigrateFromV0(NewGameSetup setup)
    {
        setup.SchemaVersion = CurrentSchemaVersion;
        if (!Enum.IsDefined(setup.Profession))
        {
            setup.Profession = DarkSpace.Core.Professions.ProfessionKind.Pilot;
        }

        if (!Enum.IsDefined(setup.Mode))
        {
            setup.Mode = NewGameMode.Default;
        }

        if (!Enum.IsDefined(setup.Difficulty))
        {
            setup.Difficulty = DifficultyCatalog.Default;
        }
    }
}
