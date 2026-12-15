using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using DarkSpace.Core.Inventory;

namespace DarkSpace.Core.Rover;

/// <summary>
/// Сохраняемое состояние ровера Phase 0 (DTO для будущего сейва).
/// </summary>
/// <remarks>
/// JSON сериализуется в camelCase с инвариантной культурой через System.Text.Json.
/// Схема модуля версионируется отдельно от <c>SimulationSnapshot</c> и <c>SaveGame</c>.
/// Грузовой отсек использует DTO <see cref="ContainerSaveData"/> из модуля инвентаря.
/// </remarks>
public sealed class RoverSaveState
{
    /// <summary>Текущая версия схемы модуля ровера.</summary>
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

    /// <summary>Локальная координата X, км.</summary>
    public double X { get; set; }

    /// <summary>Локальная координата Z, км.</summary>
    public double Z { get; set; }

    /// <summary>Высота над уровнем сайта, км.</summary>
    public double Y { get; set; }

    /// <summary>Курс 0..360°.</summary>
    public double HeadingDeg { get; set; }

    /// <summary>Продольная скорость, км/ч.</summary>
    public double SpeedKmH { get; set; }

    /// <summary>Продольный наклон, градусы.</summary>
    public double PitchDeg { get; set; }

    /// <summary>Поперечный крен, градусы.</summary>
    public double RollDeg { get; set; }

    /// <summary>Заряд батареи, ед.</summary>
    public double BatteryCharge { get; set; }

    /// <summary>Ёмкость батареи, ед.</summary>
    public double BatteryCapacity { get; set; }

    /// <summary>Прочность корпуса 0..100, проценты.</summary>
    public double HullPercent { get; set; } = RoverState.MaxDurabilityPercent;

    /// <summary>Прочность буровой навески 0..100, проценты.</summary>
    public double DrillDurabilityPercent { get; set; } = RoverState.MaxDurabilityPercent;

    /// <summary>Заряд буфера энергии инструмента, ед.</summary>
    public double ToolEnergy { get; set; }

    /// <summary>Максимальный заряд буфера инструмента, ед.</summary>
    public double ToolEnergyMax { get; set; }

    /// <summary>Установленные апгрейды (битовая маска).</summary>
    public RoverUpgrade Upgrades { get; set; }

    /// <summary>Состояние/режим ровера.</summary>
    public RoverCondition Condition { get; set; }

    /// <summary>Накопленный прогресс цикла добычи, секунды.</summary>
    public double DrillProgressSeconds { get; set; }

    /// <summary>Число завершённых циклов добычи.</summary>
    public int DrillCycleCount { get; set; }

    /// <summary>Время непрерывного буксования, секунды.</summary>
    public double StuckTimerSeconds { get; set; }

    /// <summary>Горели ли фары в последнем тике.</summary>
    public bool HeadlightsOn { get; set; }

    /// <summary>Грузовой отсек ровера.</summary>
    public ContainerSaveData? Cargo { get; set; } = new();

    /// <summary>Сериализует состояние в JSON camelCase.</summary>
    /// <param name="state">Состояние модуля.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static string ToJson(RoverSaveState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return JsonSerializer.Serialize(state, JsonOptions);
    }

    /// <summary>Разбирает JSON состояния; при повреждении бросает <see cref="InvalidDataException"/>.</summary>
    /// <param name="json">JSON, созданный <see cref="ToJson"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст, повреждён или не содержит состояния.</exception>
    public static RoverSaveState FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустое сохранение ровера.");
        }

        try
        {
            RoverSaveState? state = JsonSerializer.Deserialize<RoverSaveState>(json, JsonOptions);
            if (state is null)
            {
                throw new InvalidDataException("Сохранение ровера не содержит состояния.");
            }

            return state;
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Сохранение ровера повреждено.", ex);
        }
        catch (NotSupportedException ex)
        {
            throw new InvalidDataException("Сохранение ровера имеет неподдерживаемый формат.", ex);
        }
    }

    /// <summary>Пытается разобрать JSON состояния без исключения.</summary>
    /// <param name="json">JSON состояния.</param>
    /// <param name="state">Результат или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если JSON успешно разобран.</returns>
    public static bool TryFromJson(string? json, out RoverSaveState? state)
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
