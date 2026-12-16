using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DarkSpace.Core.ShipMarket;

/// <summary>
/// Сохраняемое состояние счёта верфи и гаража (JSON DTO).
/// </summary>
/// <remarks>
/// Сериализуется в camelCase с инвариантной культурой через System.Text.Json. Схема версионируется
/// отдельно от <c>SimulationSnapshot</c> и <c>SaveGame</c>; сборка каждого корабля хранится
/// строкой JSON модуля <see cref="DarkSpace.Core.Shipyard.ShipyardSaveState"/>, поэтому
/// нормализация битых сборок делегирована редактору кораблей.
/// </remarks>
public sealed class ShipMarketSaveState
{
    /// <summary>Текущая версия схемы сохранения гаража.</summary>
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

    /// <summary>Кредиты на счёте верфи.</summary>
    public double Credits { get; set; }

    /// <summary>Вместимость гаража, мест.</summary>
    public int GarageCapacity { get; set; } = ShipMarketGarage.DefaultCapacity;

    /// <summary>Следующий номер собранного корабля (<c>custom-N</c>).</summary>
    public int NextCustomNumber { get; set; } = 1;

    /// <summary>Идентификатор активного корабля или <see langword="null"/>.</summary>
    public string? SelectedShipId { get; set; }

    /// <summary>Корабли гаража.</summary>
    public List<ShipMarketShipState>? Ships { get; set; } = new();

    /// <summary>Сериализует состояние в JSON camelCase.</summary>
    /// <param name="state">Состояние гаража.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static string ToJson(ShipMarketSaveState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return JsonSerializer.Serialize(state, JsonOptions);
    }

    /// <summary>Разбирает JSON состояния; при повреждении бросает <see cref="InvalidDataException"/>.</summary>
    /// <param name="json">JSON, созданный <see cref="ToJson"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст, повреждён или не содержит состояния.</exception>
    public static ShipMarketSaveState FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустое сохранение гаража верфи.");
        }

        try
        {
            ShipMarketSaveState? state = JsonSerializer.Deserialize<ShipMarketSaveState>(json, JsonOptions);
            if (state is null)
            {
                throw new InvalidDataException("Сохранение гаража верфи не содержит состояния.");
            }

            return state;
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Сохранение гаража верфи повреждено.", ex);
        }
        catch (NotSupportedException ex)
        {
            throw new InvalidDataException("Сохранение гаража верфи имеет неподдерживаемый формат.", ex);
        }
    }

    /// <summary>Пытается разобрать JSON состояния без исключения.</summary>
    /// <param name="json">JSON состояния.</param>
    /// <param name="state">Результат или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если JSON успешно разобран.</returns>
    public static bool TryFromJson(string? json, out ShipMarketSaveState? state)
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
    }
}

/// <summary>Сохраняемая запись одного корабля гаража.</summary>
public sealed class ShipMarketShipState
{
    /// <summary>Идентификатор корабля.</summary>
    public string? ShipId { get; set; }

    /// <summary>Название корабля.</summary>
    public string? Name { get; set; }

    /// <summary>Редкость (имя значения <see cref="ShipOfferRarity"/>, без учёта регистра).</summary>
    public string? Rarity { get; set; }

    /// <summary>Цена приобретения, кредиты.</summary>
    public double PurchasePriceCredits { get; set; }

    /// <summary>Название станции приобретения.</summary>
    public string? StationName { get; set; }

    /// <summary>Индекс предложения витрины (−1 для сборки).</summary>
    public int OfferIndex { get; set; } = -1;

    /// <summary>Номер обновления витрины (−1 для сборки).</summary>
    public int RefreshIndex { get; set; } = -1;

    /// <summary>Прочность корпуса 0..100.</summary>
    public double ConditionPercent { get; set; } = 100.0;

    /// <summary>JSON сборки (<see cref="DarkSpace.Core.Shipyard.ShipyardSystem.ToJson"/>).</summary>
    public string? BuildJson { get; set; }
}
