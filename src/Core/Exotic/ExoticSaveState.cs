using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Orbital;

namespace DarkSpace.Core.Exotic;

/// <summary>
/// Сохраняемое состояние экзотических объектов Phase 0 (DTO для будущего сейва).
/// </summary>
/// <remarks>
/// <para>
/// JSON сериализуется в camelCase, инвариантная культура обеспечивается System.Text.Json.
/// Схема модуля версионируется отдельно от <c>SimulationSnapshot</c> и <c>SaveGame</c>.
/// </para>
/// <para>
/// При чтении выполняется полная валидация: версия схемы, непустые и известные каталогу
/// идентификаторы, уникальность id, конечные числа, корректные элементы орбиты (0 ≤ e &lt; 1,
/// положительные a и период). Повреждённые данные дают <see cref="InvalidDataException"/>.
/// </para>
/// </remarks>
public sealed class ExoticSaveState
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

    /// <summary>Список сохраняемых экземпляров экзотических объектов (обязателен в JSON).</summary>
    public List<ExoticInstanceSaveEntry>? Instances { get; set; }

    /// <summary>Создаёт состояние из набора экземпляров.</summary>
    /// <param name="instances">Экземпляры для сохранения.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="instances"/> равен <see langword="null"/>.</exception>
    public static ExoticSaveState FromInstances(IEnumerable<ExoticObjectInstance> instances)
    {
        ArgumentNullException.ThrowIfNull(instances);
        var state = new ExoticSaveState
        {
            SchemaVersion = CurrentSchemaVersion,
            Instances = new List<ExoticInstanceSaveEntry>(),
        };
        var seenIds = new HashSet<ulong>();
        foreach (ExoticObjectInstance instance in instances)
        {
            ArgumentNullException.ThrowIfNull(instance);
            if (!seenIds.Add(instance.Id))
            {
                throw new InvalidDataException($"Дублирующийся идентификатор экземпляра: {instance.Id}.");
            }

            ExoticInstanceSaveEntry entry = ToEntry(instance);
            ValidateEntry(entry);
            state.Instances.Add(entry);
        }

        return state;
    }

    /// <summary>Восстанавливает экземпляры из состояния с валидацией.</summary>
    /// <returns>Список неизменяемых экземпляров.</returns>
    /// <exception cref="InvalidDataException">Если состояние повреждено или не прошло валидацию.</exception>
    public IReadOnlyList<ExoticObjectInstance> ToInstances()
    {
        ValidateState();
        var result = new List<ExoticObjectInstance>(Instances!.Count);
        foreach (ExoticInstanceSaveEntry entry in Instances)
        {
            result.Add(FromEntry(entry));
        }

        return result;
    }

    /// <summary>Сериализует состояние в JSON camelCase.</summary>
    /// <param name="state">Состояние модуля.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static string ToJson(ExoticSaveState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return JsonSerializer.Serialize(state, JsonOptions);
    }

    /// <summary>Сериализует это состояние в JSON camelCase.</summary>
    public string ToJson() => ToJson(this);

    /// <summary>Разбирает JSON состояния; при повреждении бросает <see cref="InvalidDataException"/>.</summary>
    /// <param name="json">JSON, созданный <see cref="ToJson(ExoticSaveState)"/>.</param>
    public static ExoticSaveState FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустое сохранение экзотических объектов.");
        }

        ExoticSaveState? state;
        try
        {
            state = JsonSerializer.Deserialize<ExoticSaveState>(json, JsonOptions);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Сохранение экзотических объектов повреждено.", ex);
        }
        catch (NotSupportedException ex)
        {
            throw new InvalidDataException("Сохранение экзотических объектов имеет неподдерживаемый формат.", ex);
        }

        if (state == null)
        {
            throw new InvalidDataException("Сохранение экзотических объектов не содержит состояния.");
        }

        state.ValidateState();
        return state;
    }

    /// <summary>Пытается разобрать JSON состояния без исключения.</summary>
    /// <param name="json">JSON состояния.</param>
    /// <param name="state">Результат или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если JSON успешно разобран и валиден.</returns>
    public static bool TryFromJson(string? json, out ExoticSaveState? state)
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

    /// <summary>Валидирует состояние и бросает <see cref="InvalidDataException"/> при ошибке.</summary>
    public void Validate()
    {
        ValidateState();
    }

    private void ValidateState()
    {
        if (SchemaVersion != CurrentSchemaVersion)
        {
            throw new InvalidDataException(
                $"Несовместимая версия схемы сохранения экзотических объектов: {SchemaVersion}.");
        }

        if (Instances == null)
        {
            throw new InvalidDataException("Сохранение не содержит списка экземпляров.");
        }

        var seenIds = new HashSet<ulong>();
        foreach (ExoticInstanceSaveEntry? entry in Instances)
        {
            if (entry == null)
            {
                throw new InvalidDataException("Пустая запись экземпляра в сохранении.");
            }

            ValidateEntry(entry);
            if (!seenIds.Add(entry.Id))
            {
                throw new InvalidDataException($"Дублирующийся идентификатор экземпляра в сохранении: {entry.Id}.");
            }
        }
    }

    private static ExoticInstanceSaveEntry ToEntry(ExoticObjectInstance instance)
    {
        if (instance.Orbit == null)
        {
            return new ExoticInstanceSaveEntry
            {
                Id = instance.Id,
                Seed = instance.Seed,
                DefinitionId = instance.DefinitionId,
                GalaxyIndex = instance.GalaxyIndex,
                SystemIndex = instance.SystemIndex,
                PositionX = instance.LocalPositionAu.X,
                PositionY = instance.LocalPositionAu.Y,
                PositionZ = instance.LocalPositionAu.Z,
                TimeOffsetSeconds = instance.TimeOffsetSeconds,
                Orbit = null,
            };
        }

        OrbitData orbit = instance.Orbit;
        return new ExoticInstanceSaveEntry
        {
            Id = instance.Id,
            Seed = instance.Seed,
            DefinitionId = instance.DefinitionId,
            GalaxyIndex = instance.GalaxyIndex,
            SystemIndex = instance.SystemIndex,
            PositionX = instance.LocalPositionAu.X,
            PositionY = instance.LocalPositionAu.Y,
            PositionZ = instance.LocalPositionAu.Z,
            TimeOffsetSeconds = instance.TimeOffsetSeconds,
            Orbit = new ExoticOrbitSaveData
            {
                BodyIndex = orbit.BodyIndex,
                SemiMajorAxisAu = orbit.SemiMajorAxis,
                Eccentricity = orbit.Eccentricity,
                Inclination = orbit.Inclination,
                LongitudeOfAscendingNode = orbit.LongitudeOfAscendingNode,
                ArgumentOfPeriapsis = orbit.ArgumentOfPeriapsis,
                MeanAnomalyAtEpoch = orbit.MeanAnomalyAtEpoch,
                PeriodSeconds = orbit.PeriodSeconds,
                Seed = orbit.Seed,
            },
        };
    }

    private static ExoticObjectInstance FromEntry(ExoticInstanceSaveEntry entry)
    {
        OrbitData? orbit = entry.Orbit == null
            ? null
            : new OrbitData(
                entry.Orbit.BodyIndex,
                entry.Orbit.SemiMajorAxisAu,
                entry.Orbit.Eccentricity,
                entry.Orbit.Inclination,
                entry.Orbit.LongitudeOfAscendingNode,
                entry.Orbit.ArgumentOfPeriapsis,
                entry.Orbit.MeanAnomalyAtEpoch,
                entry.Orbit.PeriodSeconds,
                entry.Orbit.Seed);
        return new ExoticObjectInstance
        {
            Id = entry.Id,
            Seed = entry.Seed,
            DefinitionId = entry.DefinitionId!,
            GalaxyIndex = entry.GalaxyIndex,
            SystemIndex = entry.SystemIndex,
            LocalPositionAu = new Vector3D(entry.PositionX, entry.PositionY, entry.PositionZ),
            Orbit = orbit,
            TimeOffsetSeconds = entry.TimeOffsetSeconds,
        };
    }

    private static void ValidateEntry(ExoticInstanceSaveEntry entry)
    {
        if (entry.Id == 0)
        {
            throw new InvalidDataException("Идентификатор экземпляра должен быть больше нуля.");
        }

        if (string.IsNullOrWhiteSpace(entry.DefinitionId) || !ExoticCatalog.TryGet(entry.DefinitionId, out _))
        {
            throw new InvalidDataException($"Неизвестное определение экзотического объекта: '{entry.DefinitionId}'.");
        }

        if (entry.GalaxyIndex < 0 || entry.SystemIndex < 0)
        {
            throw new InvalidDataException("Отрицательный индекс галактики или системы в сохранении.");
        }

        RequireFinite(entry.PositionX, "PositionX");
        RequireFinite(entry.PositionY, "PositionY");
        RequireFinite(entry.PositionZ, "PositionZ");
        RequireFinite(entry.TimeOffsetSeconds, "TimeOffsetSeconds");

        if (entry.Orbit == null)
        {
            return;
        }

        ExoticOrbitSaveData orbit = entry.Orbit;
        if (orbit.BodyIndex < -1)
        {
            throw new InvalidDataException("Некорректный индекс тела орбиты в сохранении.");
        }

        RequireFinite(orbit.SemiMajorAxisAu, "Orbit.SemiMajorAxisAu");
        RequireFinite(orbit.Eccentricity, "Orbit.Eccentricity");
        RequireFinite(orbit.Inclination, "Orbit.Inclination");
        RequireFinite(orbit.LongitudeOfAscendingNode, "Orbit.LongitudeOfAscendingNode");
        RequireFinite(orbit.ArgumentOfPeriapsis, "Orbit.ArgumentOfPeriapsis");
        RequireFinite(orbit.MeanAnomalyAtEpoch, "Orbit.MeanAnomalyAtEpoch");
        RequireFinite(orbit.PeriodSeconds, "Orbit.PeriodSeconds");

        if (orbit.SemiMajorAxisAu <= 0.0)
        {
            throw new InvalidDataException("Большая полуось орбиты должна быть положительной.");
        }

        if (orbit.Eccentricity < 0.0 || orbit.Eccentricity >= 1.0)
        {
            throw new InvalidDataException("Эксцентриситет орбиты должен быть в диапазоне [0, 1).");
        }

        if (orbit.PeriodSeconds <= 0.0)
        {
            throw new InvalidDataException("Период орбиты должен быть положительным.");
        }
    }

    private static void RequireFinite(double value, string name)
    {
        if (!double.IsFinite(value))
        {
            throw new InvalidDataException($"Неконечное значение поля {name} в сохранении.");
        }
    }
}

/// <summary>Сохраняемая запись одного экземпляра экзотического объекта.</summary>
public sealed class ExoticInstanceSaveEntry
{
    /// <summary>Идентификатор экземпляра (> 0, уникальный).</summary>
    public ulong Id { get; set; }

    /// <summary>Сид экземпляра.</summary>
    public ulong Seed { get; set; }

    /// <summary>Идентификатор определения из каталога.</summary>
    public string? DefinitionId { get; set; }

    /// <summary>Индекс галактики.</summary>
    public int GalaxyIndex { get; set; }

    /// <summary>Индекс системы.</summary>
    public int SystemIndex { get; set; }

    /// <summary>Компонента X локальной позиции, AU.</summary>
    public double PositionX { get; set; }

    /// <summary>Компонента Y локальной позиции, AU.</summary>
    public double PositionY { get; set; }

    /// <summary>Компонента Z локальной позиции, AU.</summary>
    public double PositionZ { get; set; }

    /// <summary>Сдвиг времени фазы, игровые секунды.</summary>
    public double TimeOffsetSeconds { get; set; }

    /// <summary>Кеплерова орбита или <see langword="null"/> для фиксированной позиции.</summary>
    public ExoticOrbitSaveData? Orbit { get; set; }
}

/// <summary>Сохраняемые элементы кеплеровой орбиты экзотического объекта.</summary>
public sealed class ExoticOrbitSaveData
{
    /// <summary>Индекс планеты-отсчёта/тела (−1 — вокруг звезды).</summary>
    public int BodyIndex { get; set; }

    /// <summary>Большая полуось, AU.</summary>
    public double SemiMajorAxisAu { get; set; }

    /// <summary>Эксцентриситет [0, 1).</summary>
    public double Eccentricity { get; set; }

    /// <summary>Наклонение, радианы.</summary>
    public double Inclination { get; set; }

    /// <summary>Долгота восходящего узла, радианы.</summary>
    public double LongitudeOfAscendingNode { get; set; }

    /// <summary>Аргумент перицентра, радианы.</summary>
    public double ArgumentOfPeriapsis { get; set; }

    /// <summary>Средняя аномалия на эпоху, радианы.</summary>
    public double MeanAnomalyAtEpoch { get; set; }

    /// <summary>Период обращения, игровые секунды.</summary>
    public double PeriodSeconds { get; set; }

    /// <summary>Сид орбиты.</summary>
    public ulong Seed { get; set; }
}
