using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DarkSpace.Core.Professions;

/// <summary>Сохраняемый опыт навыка (DTO JSON).</summary>
public sealed class ProfessionSkillSave
{
    /// <summary>Навык.</summary>
    public ProfessionSkillKind Skill { get; set; }

    /// <summary>Накопленный опыт навыка.</summary>
    public long Experience { get; set; }
}

/// <summary>Сохраняемое состояние профессии (DTO JSON, схема 1).</summary>
/// <remarks>
/// Уровень не хранится: он вычисляется из <see cref="Experience"/>, поэтому рассинхронизация
/// уровня и опыта невозможна. Список навыков отсортирован по имени, JSON воспроизводим.
/// </remarks>
public sealed class ProfessionSaveState
{
    /// <summary>Версия схемы модуля.</summary>
    public int SchemaVersion { get; set; }

    /// <summary>Выбранная профессия или <see langword="null"/>.</summary>
    public ProfessionKind? Profession { get; set; }

    /// <summary>Накопленный опыт профессии.</summary>
    public long Experience { get; set; }

    /// <summary>Игровая секунда выбора профессии.</summary>
    public int SelectedAtSecond { get; set; }

    /// <summary>Количество сбросов прогрессии.</summary>
    public int Resets { get; set; }

    /// <summary>Количество смен профессии.</summary>
    public int ProfessionChanges { get; set; }

    /// <summary>Опыт навыков.</summary>
    public List<ProfessionSkillSave>? Skills { get; set; }
}

/// <summary>
/// JSON-сериализация состояния профессии (camelCase, инвариантная культура, схема 1).
/// </summary>
/// <remarks>
/// Чтение строгое: версия схемы, перечисления, повторяющиеся навыки и навыки чужой профессии
/// отвергаются <see cref="InvalidDataException"/>; <c>Try*</c> возвращает <see langword="false"/>.
/// Числа клампятся только там, где значение не противоречит данным (опыт, время, счётчики).
/// </remarks>
public static class ProfessionJson
{
    /// <summary>Текущая версия схемы модуля профессий.</summary>
    public const int CurrentSchemaVersion = 1;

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

    /// <summary>Сериализует состояние профессии в JSON.</summary>
    /// <param name="state">Состояние.</param>
    /// <exception cref="ArgumentNullException">Состояние равно <see langword="null"/>.</exception>
    public static string StateToJson(ProfessionState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return JsonSerializer.Serialize(state.ToSaveState(), Options);
    }

    /// <summary>Разбирает состояние профессии из JSON со строгой проверкой.</summary>
    /// <param name="json">JSON, созданный <see cref="StateToJson"/>.</param>
    /// <exception cref="ArgumentNullException">JSON равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">JSON пуст, повреждён или нарушает инварианты.</exception>
    public static ProfessionState StateFromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустой JSON состояния профессии.");
        }

        try
        {
            ProfessionSaveState? save = JsonSerializer.Deserialize<ProfessionSaveState>(json, Options);
            if (save is null)
            {
                throw new InvalidDataException("JSON состояния профессии не содержит объекта.");
            }

            return ProfessionState.FromSaveState(save);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Повреждённый JSON состояния профессии.", ex);
        }
        catch (NotSupportedException ex)
        {
            throw new InvalidDataException("Неподдерживаемый JSON состояния профессии.", ex);
        }
    }

    /// <summary>Пытается разобрать состояние профессии без исключения.</summary>
    /// <param name="json">JSON состояния.</param>
    /// <param name="state">Результат или <see langword="null"/>.</param>
    public static bool TryStateFromJson(string? json, out ProfessionState? state)
    {
        state = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            state = StateFromJson(json);
            return true;
        }
        catch (InvalidDataException)
        {
            return false;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}