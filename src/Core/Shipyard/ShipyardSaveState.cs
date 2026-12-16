using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DarkSpace.Core.Shipyard;

/// <summary>
/// Сохраняемое состояние редактора кораблей Phase 0 (DTO для будущего сейва/сети).
/// </summary>
/// <remarks>
/// JSON сериализуется в camelCase с инвариантной культурой через System.Text.Json.
/// Схема модуля версионируется отдельно от <c>SimulationSnapshot</c> и <c>SaveGame</c>.
/// </remarks>
public sealed class ShipyardSaveState
{
    /// <summary>Текущая версия схемы модуля.</summary>
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
    };

    /// <summary>Версия схемы структуры сохранения.</summary>
    public int SchemaVersion { get; set; }

    /// <summary>Версия каталога модулей на момент сохранения.</summary>
    public int CatalogVersion { get; set; }

    /// <summary>Название сборки.</summary>
    public string? Name { get; set; } = string.Empty;

    /// <summary>Идентификатор корпуса.</summary>
    public string? HullId { get; set; }

    /// <summary>Идентификатор кабины.</summary>
    public string? CabinId { get; set; }

    /// <summary>Идентификатор двигателя.</summary>
    public string? EngineId { get; set; }

    /// <summary>Идентификатор крыльев.</summary>
    public string? WingsId { get; set; }

    /// <summary>Идентификаторы навесных модулей в порядке слотов.</summary>
    public List<string>? UtilityIds { get; set; } = new();

    /// <summary>Идентификатор палитры окраски.</summary>
    public string? PaletteId { get; set; }

    /// <summary>Индекс основного цвета.</summary>
    public int PrimaryColorIndex { get; set; }

    /// <summary>Индекс вторичного цвета.</summary>
    public int SecondaryColorIndex { get; set; } = 1;

    /// <summary>Индекс акцентного цвета.</summary>
    public int AccentColorIndex { get; set; } = 2;

    /// <summary>Идентификатор эмблемы-глифа.</summary>
    public string? EmblemId { get; set; }

    /// <summary>Прочность корпуса 0..100, проценты.</summary>
    public double HullConditionPercent { get; set; } = 100.0;

    /// <summary>Сериализует состояние в JSON camelCase.</summary>
    /// <param name="state">Состояние модуля.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static string ToJson(ShipyardSaveState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return JsonSerializer.Serialize(state, JsonOptions);
    }

    /// <summary>Разбирает JSON состояния; при повреждении бросает <see cref="InvalidDataException"/>.</summary>
    /// <param name="json">JSON, созданный <see cref="ToJson"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст, повреждён или не содержит состояния.</exception>
    public static ShipyardSaveState FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустое сохранение редактора кораблей.");
        }

        try
        {
            ShipyardSaveState? state = JsonSerializer.Deserialize<ShipyardSaveState>(json, JsonOptions);
            if (state is null)
            {
                throw new InvalidDataException("Сохранение редактора кораблей не содержит состояния.");
            }

            return state;
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Сохранение редактора кораблей повреждено.", ex);
        }
        catch (NotSupportedException ex)
        {
            throw new InvalidDataException("Сохранение редактора кораблей имеет неподдерживаемый формат.", ex);
        }
    }

    /// <summary>Пытается разобрать JSON состояния без исключения.</summary>
    /// <param name="json">JSON состояния.</param>
    /// <param name="state">Результат или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если JSON успешно разобран.</returns>
    public static bool TryFromJson(string? json, out ShipyardSaveState? state)
    {
        state = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            state = FromJson(json);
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
}
