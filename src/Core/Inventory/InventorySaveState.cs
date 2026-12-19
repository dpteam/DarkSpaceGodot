using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DarkSpace.Core.Inventory;

/// <summary>
/// Сохраняемое состояние модуля инвентаря и выживания Phase 0 (DTO для будущего сейва).
/// </summary>
/// <remarks>
/// JSON сериализуется в camelCase, инвариантная культура обеспечивается System.Text.Json.
/// Схема модуля версионируется отдельно от <c>SimulationSnapshot</c> и <c>SaveGame</c>.
/// </remarks>
public sealed class InventorySaveState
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

    /// <summary>Версия каталога предметов на момент сохранения.</summary>
    public int CatalogVersion { get; set; }

    /// <summary>Личный инвентарь.</summary>
    public ContainerSaveData? Personal { get; set; } = new();

    /// <summary>Трюм корабля.</summary>
    public ContainerSaveData? ShipHold { get; set; } = new();

    /// <summary>Трюм ровера.</summary>
    public ContainerSaveData? Rover { get; set; } = new();

    /// <summary>Индексы слотов быстрых слотов 1–4.</summary>
    public int[]? QuickSlots { get; set; } = Array.Empty<int>();

    /// <summary>Индекс слота активного мультитула или −1.</summary>
    public int ActiveToolSlot { get; set; } = -1;

    /// <summary>Режим активного мультитула.</summary>
    public ToolMode ActiveToolMode { get; set; }

    /// <summary>Подарочные коробки в порядке возрастания id.</summary>
    public List<GiftBoxSaveData>? Gifts { get; set; } = new();

    /// <summary>Следующий свободный идентификатор подарка.</summary>
    public int NextGiftId { get; set; } = 1;

    /// <summary>Состояние скафандра и выживания.</summary>
    public SurvivalSaveData? Survival { get; set; } = new();

    /// <summary>Сериализует состояние в JSON camelCase.</summary>
    /// <param name="state">Состояние модуля.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static string ToJson(InventorySaveState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return JsonSerializer.Serialize(state, JsonOptions);
    }

    /// <summary>Разбирает JSON состояния; при повреждении бросает <see cref="InvalidDataException"/>.</summary>
    /// <param name="json">JSON, созданный <see cref="ToJson"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст, повреждён или не содержит состояния.</exception>
    public static InventorySaveState FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустое сохранение инвентаря.");
        }

        try
        {
            InventorySaveState? state = JsonSerializer.Deserialize<InventorySaveState>(json, JsonOptions);
            if (state is null)
            {
                throw new InvalidDataException("Сохранение инвентаря не содержит состояния.");
            }

            return state;
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Сохранение инвентаря повреждено.", ex);
        }
        catch (NotSupportedException ex)
        {
            throw new InvalidDataException("Сохранение инвентаря имеет неподдерживаемый формат.", ex);
        }
    }

    /// <summary>Пытается разобрать JSON состояния без исключения.</summary>
    /// <param name="json">JSON состояния.</param>
    /// <param name="state">Результат или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если JSON успешно разобран.</returns>
    public static bool TryFromJson(string? json, out InventorySaveState? state)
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

/// <summary>DTO контейнера предметов.</summary>
public sealed class ContainerSaveData
{
    /// <summary>Количество слотов.</summary>
    public int CapacitySlots { get; set; }

    /// <summary>Лимит веса, кг.</summary>
    public double MaxWeightKg { get; set; }

    /// <summary>Слоты фиксированной длины (null — пустой слот).</summary>
    public List<StackSaveData?>? Slots { get; set; } = new();
}

/// <summary>DTO стака предметов.</summary>
public sealed class StackSaveData
{
    /// <summary>Идентификатор предмета.</summary>
    public int ItemId { get; set; }

    /// <summary>Количество.</summary>
    public int Count { get; set; }

    /// <summary>Износ 0..100.</summary>
    public int DurabilityPercent { get; set; } = 100;

    /// <summary>Энергия инструмента.</summary>
    public int Energy { get; set; }

    /// <summary>Идентификатор содержимого подарочной коробки (0 — пустая).</summary>
    public int GiftId { get; set; }

    /// <summary>Дополнительный вес (содержимое коробки), кг.</summary>
    public double ExtraWeightKg { get; set; }
}

/// <summary>DTO подарочной коробки.</summary>
public sealed class GiftBoxSaveData
{
    /// <summary>Идентификатор подарка.</summary>
    public int GiftId { get; set; }

    /// <summary>Вид обёртки.</summary>
    public GiftWrapKind Wrap { get; set; }

    /// <summary>Записка.</summary>
    public string? Note { get; set; } = string.Empty;

    /// <summary>Содержимое коробки.</summary>
    public List<StackSaveData>? Contents { get; set; } = new();
}

/// <summary>DTO состояния скафандра и выживания.</summary>
public sealed class SurvivalSaveData
{
    /// <summary>Здоровье 0..100.</summary>
    public double Health { get; set; } = SurvivalState.MaxHealthValue;

    /// <summary>Кислород, секунды.</summary>
    public double OxygenSeconds { get; set; } = SurvivalState.DefaultMaxOxygenSeconds;

    /// <summary>Максимальный кислород, секунды.</summary>
    public double MaxOxygenSeconds { get; set; } = SurvivalState.DefaultMaxOxygenSeconds;

    /// <summary>Энергия скафандра.</summary>
    public double SuitEnergy { get; set; } = SurvivalState.DefaultMaxSuitEnergy;

    /// <summary>Максимальная энергия скафандра.</summary>
    public double MaxSuitEnergy { get; set; } = SurvivalState.DefaultMaxSuitEnergy;

    /// <summary>Доза радиации 0..100.</summary>
    public double RadiationDose { get; set; }

    /// <summary>Радиационная заражённость скафандра, Бк.</summary>
    public double ContaminationBq { get; set; }

    /// <summary>Температура тела, °C.</summary>
    public double BodyTemperatureC { get; set; } = SurvivalState.NormalBodyTemperatureC;

    /// <summary>Работает ли конвертер.</summary>
    public bool AirConverterActive { get; set; }

    /// <summary>Герметичен ли скафандр.</summary>
    public bool SuitSealed { get; set; } = true;

    /// <summary>Количество эвакуаций.</summary>
    public int EvacuationCount { get; set; }

    /// <summary>Причина последней смерти.</summary>
    public SurvivalDeathCause LastDeathCause { get; set; }
}
