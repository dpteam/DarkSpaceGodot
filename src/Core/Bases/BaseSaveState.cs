using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using DarkSpace.Core.Inventory;

namespace DarkSpace.Core.Bases;

/// <summary>
/// Сохраняемое состояние базы Phase 0 (DTO для будущего сейва).
/// </summary>
/// <remarks>
/// JSON сериализуется в camelCase с инвариантной культурой через System.Text.Json.
/// Схема модуля версионируется отдельно от общего снимка мира и сейва игры.
/// Склад использует DTO <see cref="ContainerSaveData"/> из модуля инвентаря.
/// </remarks>
public sealed class BaseSaveState
{
    /// <summary>Текущая версия схемы модуля баз.</summary>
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

    /// <summary>Название базы.</summary>
    public string? Name { get; set; } = string.Empty;

    /// <summary>Мировой сид площадки.</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Индекс галактики.</summary>
    public int GalaxyIndex { get; set; }

    /// <summary>Индекс звёздной системы.</summary>
    public int SystemIndex { get; set; }

    /// <summary>Индекс тела/опорного объекта.</summary>
    public int BodyIndex { get; set; }

    /// <summary>Дополнительный якорь площадки.</summary>
    public ulong Anchor { get; set; }

    /// <summary>Тип площадки (для космических и планетарных баз).</summary>
    public BaseSiteKind Kind { get; set; }

    /// <summary>Тип планеты (число <see cref="DarkSpace.Core.Data.PlanetType"/>); −1 — космическая база.</summary>
    public int PlanetType { get; set; } = -1;

    /// <summary>Число прошедших тиков.</summary>
    public int TickCount { get; set; }

    /// <summary>Население базы.</summary>
    public int Population { get; set; }

    /// <summary>Мораль 0..100.</summary>
    public double Morale { get; set; }

    /// <summary>Запас топлива в ангаре, ед.</summary>
    public double Fuel { get; set; }

    /// <summary>Текущий заряд щита, ед.</summary>
    public double ShieldCharge { get; set; }

    /// <summary>Накопленный прогресс роста населения, тики.</summary>
    public int GrowthProgressTicks { get; set; }

    /// <summary>Таймер цикла питания, тики.</summary>
    public int RationTimerTicks { get; set; }

    /// <summary>Модули базы (по слотам).</summary>
    public List<BaseModuleSaveData>? Modules { get; set; } = new();

    /// <summary>Очередь строительства/апгрейда.</summary>
    public List<BaseOrderSaveData>? Queue { get; set; } = new();

    /// <summary>Склад базы.</summary>
    public ContainerSaveData? Stockpile { get; set; } = new();

    /// <summary>Вклады участников совместной стройки.</summary>
    public List<BaseContributorSaveData>? Contributors { get; set; } = new();

    /// <summary>Сериализует состояние в JSON camelCase.</summary>
    /// <param name="state">Состояние модуля.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static string ToJson(BaseSaveState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return JsonSerializer.Serialize(state, JsonOptions);
    }

    /// <summary>Разбирает JSON состояния; при повреждении бросает <see cref="InvalidDataException"/>.</summary>
    /// <param name="json">JSON, созданный <see cref="ToJson"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст, повреждён или не содержит состояния.</exception>
    public static BaseSaveState FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустое сохранение базы.");
        }

        try
        {
            BaseSaveState? state = JsonSerializer.Deserialize<BaseSaveState>(json, JsonOptions);
            if (state is null)
            {
                throw new InvalidDataException("Сохранение базы не содержит состояния.");
            }

            return state;
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Сохранение базы повреждено.", ex);
        }
        catch (NotSupportedException ex)
        {
            throw new InvalidDataException("Сохранение базы имеет неподдерживаемый формат.", ex);
        }
    }

    /// <summary>Пытается разобрать JSON состояния без исключения.</summary>
    /// <param name="json">JSON состояния.</param>
    /// <param name="state">Результат или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если JSON успешно разобран.</returns>
    public static bool TryFromJson(string? json, out BaseSaveState? state)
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
        catch (ArgumentException)
        {
            return false;
        }
    }
}

/// <summary>DTO модуля базы для сохранения.</summary>
public sealed class BaseModuleSaveData
{
    /// <summary>Индекс слота.</summary>
    public int SlotIndex { get; set; }

    /// <summary>Тип модуля.</summary>
    public BaseModuleType Type { get; set; }

    /// <summary>Текущий тир 1..3.</summary>
    public int Tier { get; set; } = 1;

    /// <summary>Состояние модуля.</summary>
    public BaseModuleStatus Status { get; set; }

    /// <summary>Включён ли модуль.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Прочность 0..MaxDurability.</summary>
    public double Durability { get; set; }

    /// <summary>Прогресс постройки в тиках.</summary>
    public int BuildProgressTicks { get; set; }

    /// <summary>Требуемое время постройки в тиках.</summary>
    public int BuildTicksRequired { get; set; }

    /// <summary>Целевой тир апгрейда (0 — не идёт).</summary>
    public int UpgradeTier { get; set; }

    /// <summary>Прогресс апгрейда в тиках.</summary>
    public int UpgradeProgressTicks { get; set; }

    /// <summary>Рабочие тики текущего цикла.</summary>
    public int WorkTicks { get; set; }

    /// <summary>Число завершённых рабочих циклов.</summary>
    public int CycleCount { get; set; }
}

/// <summary>DTO задания очереди строительства для сохранения.</summary>
public sealed class BaseOrderSaveData
{
    /// <summary>Вид задания.</summary>
    public BaseWorkOrderKind Kind { get; set; }

    /// <summary>Индекс слота.</summary>
    public int SlotIndex { get; set; }

    /// <summary>Тип модуля.</summary>
    public BaseModuleType Type { get; set; }

    /// <summary>Целевой тир.</summary>
    public int TargetTier { get; set; }

    /// <summary>Прогресс в тиках.</summary>
    public int ProgressTicks { get; set; }

    /// <summary>Требуемое время в тиках.</summary>
    public int RequiredTicks { get; set; }
}

/// <summary>DTO вклада участника совместной стройки для сохранения.</summary>
public sealed class BaseContributorSaveData
{
    /// <summary>Идентификатор участника.</summary>
    public int ContributorId { get; set; }

    /// <summary>Внесено предметов.</summary>
    public int ItemsContributed { get; set; }

    /// <summary>Зачётная стоимость вклада.</summary>
    public double ValueCredited { get; set; }
}
