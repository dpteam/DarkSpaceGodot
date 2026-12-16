using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DarkSpace.Core.Chemistry;

/// <summary>Сохраняемая запись порции вещества в ячейке (DTO JSON).</summary>
public sealed class MaterialStateSave
{
    /// <summary>Идентификатор субстанции.</summary>
    public string? SubstanceId { get; set; }

    /// <summary>Количество, моль.</summary>
    public double AmountMol { get; set; }

    /// <summary>Агрегатное состояние.</summary>
    public MaterialPhase Phase { get; set; }

    /// <summary>Температура порции, К (должна совпадать с температурой ячейки).</summary>
    public double TemperatureK { get; set; }
}

/// <summary>Сохраняемая ячейка химической сетки (DTO JSON).</summary>
public sealed class ChemicalCellSave
{
    /// <summary>Температура, К.</summary>
    public double TemperatureK { get; set; }

    /// <summary>Объём, л.</summary>
    public double VolumeLiters { get; set; }

    /// <summary>Освещённость 0..1.</summary>
    public double LightLevel01 { get; set; }

    /// <summary>Мощность дозы внешнего излучения, Зв/ч.</summary>
    public double RadiationLevelSvPerHour { get; set; }

    /// <summary>Состав ячейки.</summary>
    public List<MaterialStateSave>? Contents { get; set; }
}

/// <summary>Сохраняемое химическое состояние (DTO JSON, схема модуля).</summary>
public sealed class ChemicalStateSave
{
    /// <summary>Версия схемы модуля.</summary>
    public int SchemaVersion { get; set; }

    /// <summary>Ширина сетки.</summary>
    public int Width { get; set; }

    /// <summary>Высота сетки.</summary>
    public int Height { get; set; }

    /// <summary>Ячейки в построчном порядке.</summary>
    public List<ChemicalCellSave>? Cells { get; set; }
}

/// <summary>Сохраняемое состояние облучения (DTO JSON).</summary>
public sealed class RadiationExposureSave
{
    /// <summary>Версия схемы модуля.</summary>
    public int SchemaVersion { get; set; }

    /// <summary>Накопленная доза, Зв.</summary>
    public double AccumulatedDoseSv { get; set; }

    /// <summary>Заражённость, Бк.</summary>
    public double ContaminationBq { get; set; }

    /// <summary>Последняя мощность дозы, Зв/ч.</summary>
    public double LastDoseRateSvPerHour { get; set; }
}

/// <summary>Сохраняемое описание радиационного источника (DTO JSON).</summary>
public sealed class RadiationSourceSave
{
    /// <summary>Версия схемы модуля.</summary>
    public int SchemaVersion { get; set; }

    /// <summary>Идентификатор источника.</summary>
    public string? Id { get; set; }

    /// <summary>Вид(ы) излучения.</summary>
    public RadiationKind Kind { get; set; }

    /// <summary>Активность, Бк.</summary>
    public double ActivityBq { get; set; }

    /// <summary>Мощность дозы на 1 м, Зв/ч.</summary>
    public double DoseRateAtOneMeterSvPerHour { get; set; }

    /// <summary>Изотоп или материал-источник.</summary>
    public string? IsotopeOrMaterialId { get; set; }

    /// <summary>Идентификатор объекта-носителя.</summary>
    public string? ObjectId { get; set; }

    /// <summary>Период полураспада, с; null — без распада.</summary>
    public double? HalfLifeSeconds { get; set; }
}

/// <summary>
/// JSON-сериализация химического состояния, состояния облучения и радиационного источника.
/// Формат camelCase, инвариантная культура, строгая проверка версии схемы и данных.
/// </summary>
public static class ChemistryJson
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

    /// <summary>Сериализует химическое состояние в JSON camelCase.</summary>
    /// <param name="state">Химическое состояние.</param>
    public static string StateToJson(ChemicalState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        ChemicalSimulation.NormalizeState(state);
        var save = new ChemicalStateSave
        {
            SchemaVersion = CurrentSchemaVersion,
            Width = state.Width,
            Height = state.Height,
            Cells = new List<ChemicalCellSave>(state.Cells.Count),
        };
        for (int i = 0; i < state.Cells.Count; i++)
        {
            ChemicalCell cell = state.Cells[i];
            var cellSave = new ChemicalCellSave
            {
                TemperatureK = cell.TemperatureK,
                VolumeLiters = cell.VolumeLiters,
                LightLevel01 = cell.LightLevel01,
                RadiationLevelSvPerHour = cell.RadiationLevelSvPerHour,
                Contents = new List<MaterialStateSave>(cell.Contents.Count),
            };
            for (int j = 0; j < cell.Contents.Count; j++)
            {
                MaterialState material = cell.Contents[j];
                cellSave.Contents.Add(new MaterialStateSave
                {
                    SubstanceId = material.SubstanceId,
                    AmountMol = material.AmountMol,
                    Phase = material.Phase,
                    TemperatureK = material.TemperatureK,
                });
            }

            save.Cells.Add(cellSave);
        }

        return JsonSerializer.Serialize(save, JsonOptions);
    }

    /// <summary>Разбирает и строго проверяет химическое состояние из JSON.</summary>
    /// <param name="json">JSON, созданный <see cref="StateToJson"/>.</param>
    /// <exception cref="ArgumentNullException">JSON равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">JSON пустой, повреждён или нарушает инварианты.</exception>
    public static ChemicalState StateFromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустое сохранение химического состояния.");
        }

        ChemicalStateSave? save;
        try
        {
            save = JsonSerializer.Deserialize<ChemicalStateSave>(json, JsonOptions);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Сохранение химического состояния повреждено.", ex);
        }
        catch (NotSupportedException ex)
        {
            throw new InvalidDataException("Сохранение химического состояния имеет неподдерживаемый формат.", ex);
        }

        if (save is null)
        {
            throw new InvalidDataException("Сохранение химического состояния не содержит данных.");
        }

        if (save.SchemaVersion != CurrentSchemaVersion)
        {
            throw new InvalidDataException(
                string.Create(CultureInfo.InvariantCulture, $"Несовместимая версия схемы химического состояния: {save.SchemaVersion}."));
        }

        if (save.Width < 1 || save.Width > ChemicalLimits.MaxGridDimension
            || save.Height < 1 || save.Height > ChemicalLimits.MaxGridDimension
            || save.Width * save.Height > ChemicalLimits.MaxGridCells)
        {
            throw new InvalidDataException("Некорректные размеры химической сетки в сохранении.");
        }

        if (save.Cells is null || save.Cells.Count != save.Width * save.Height)
        {
            throw new InvalidDataException("Число ячеек не соответствует размерам химической сетки.");
        }

        ChemicalState state = ChemicalState.Create(save.Width, save.Height, ChemicalLimits.StandardTemperatureK, ChemicalLimits.DefaultVolumeLiters);
        for (int i = 0; i < save.Cells.Count; i++)
        {
            ChemicalCellSave? cellSave = save.Cells[i];
            if (cellSave is null)
            {
                throw new InvalidDataException("Пустая ячейка в сохранении химического состояния.");
            }

            RequireFinite(cellSave.TemperatureK, "TemperatureK");
            RequireFinite(cellSave.VolumeLiters, "VolumeLiters");
            RequireFinite(cellSave.LightLevel01, "LightLevel01");
            RequireFinite(cellSave.RadiationLevelSvPerHour, "RadiationLevelSvPerHour");
            if (cellSave.TemperatureK < ChemicalLimits.MinTemperatureK || cellSave.TemperatureK > ChemicalLimits.MaxTemperatureK)
            {
                throw new InvalidDataException("Температура ячейки вне допустимого диапазона.");
            }

            if (cellSave.VolumeLiters < ChemicalLimits.MinVolumeLiters || cellSave.VolumeLiters > ChemicalLimits.MaxVolumeLiters)
            {
                throw new InvalidDataException("Объём ячейки вне допустимого диапазона.");
            }

            if (cellSave.LightLevel01 < 0.0 || cellSave.LightLevel01 > 1.0)
            {
                throw new InvalidDataException("Освещённость ячейки вне диапазона 0..1.");
            }

            if (cellSave.RadiationLevelSvPerHour < 0.0)
            {
                throw new InvalidDataException("Отрицательная мощность дозы в ячейке.");
            }

            if (cellSave.Contents is null || cellSave.Contents.Count > ChemicalLimits.MaxSpeciesPerCell)
            {
                throw new InvalidDataException("Некорректный список веществ в ячейке.");
            }

            ChemicalCell cell = state.Cells[i];
            cell.TemperatureK = cellSave.TemperatureK;
            cell.VolumeLiters = cellSave.VolumeLiters;
            cell.LightLevel01 = cellSave.LightLevel01;
            cell.RadiationLevelSvPerHour = cellSave.RadiationLevelSvPerHour;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int j = 0; j < cellSave.Contents.Count; j++)
            {
                MaterialStateSave? material = cellSave.Contents[j];
                if (material is null)
                {
                    throw new InvalidDataException("Пустая порция вещества в ячейке.");
                }

                if (string.IsNullOrWhiteSpace(material.SubstanceId) || !SubstanceCatalog.Contains(material.SubstanceId))
                {
                    throw new InvalidDataException("Неизвестная субстанция в сохранении химического состояния.");
                }

                if (!seen.Add(material.SubstanceId))
                {
                    throw new InvalidDataException("Дублирующаяся субстанция в одной ячейке.");
                }

                RequireFinite(material.AmountMol, "AmountMol");
                RequireFinite(material.TemperatureK, "Material.TemperatureK");
                if (material.AmountMol <= 0.0 || material.AmountMol > ChemicalLimits.MaxAmountMol)
                {
                    throw new InvalidDataException("Некорректное количество вещества в ячейке.");
                }

                if (!Enum.IsDefined(material.Phase))
                {
                    throw new InvalidDataException("Неизвестное агрегатное состояние вещества.");
                }

                if (material.TemperatureK < ChemicalLimits.MinTemperatureK || material.TemperatureK > ChemicalLimits.MaxTemperatureK)
                {
                    throw new InvalidDataException("Температура порции вещества вне допустимого диапазона.");
                }

                if (Math.Abs(material.TemperatureK - cell.TemperatureK) > 1.0e-6)
                {
                    throw new InvalidDataException("Температура порции вещества не совпадает с температурой ячейки.");
                }

                cell.Contents.Add(new MaterialState(material.SubstanceId!, material.AmountMol, material.Phase, cell.TemperatureK));
            }

            cell.Contents.Sort((a, b) => string.CompareOrdinal(a.SubstanceId, b.SubstanceId));
        }

        return state;
    }

    /// <summary>Пытается разобрать химическое состояние без исключения.</summary>
    /// <param name="json">JSON состояния.</param>
    /// <param name="state">Результат или <see langword="null"/>.</param>
    public static bool TryStateFromJson(string? json, out ChemicalState? state)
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

    /// <summary>Сериализует состояние облучения в JSON camelCase.</summary>
    /// <param name="state">Состояние облучения.</param>
    public static string ExposureToJson(RadiationExposureState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        RadiationExposureState copy = CloneClamped(state);
        var save = new RadiationExposureSave
        {
            SchemaVersion = CurrentSchemaVersion,
            AccumulatedDoseSv = copy.AccumulatedDoseSv,
            ContaminationBq = copy.ContaminationBq,
            LastDoseRateSvPerHour = copy.LastDoseRateSvPerHour,
        };
        return JsonSerializer.Serialize(save, JsonOptions);
    }

    /// <summary>Разбирает и строго проверяет состояние облучения из JSON.</summary>
    /// <param name="json">JSON, созданный <see cref="ExposureToJson"/>.</param>
    public static RadiationExposureState ExposureFromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустое сохранение состояния облучения.");
        }

        RadiationExposureSave? save;
        try
        {
            save = JsonSerializer.Deserialize<RadiationExposureSave>(json, JsonOptions);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Сохранение состояния облучения повреждено.", ex);
        }
        catch (NotSupportedException ex)
        {
            throw new InvalidDataException("Сохранение состояния облучения имеет неподдерживаемый формат.", ex);
        }

        if (save is null)
        {
            throw new InvalidDataException("Сохранение состояния облучения не содержит данных.");
        }

        if (save.SchemaVersion != CurrentSchemaVersion)
        {
            throw new InvalidDataException(
                string.Create(CultureInfo.InvariantCulture, $"Несовместимая версия схемы состояния облучения: {save.SchemaVersion}."));
        }

        RequireFinite(save.AccumulatedDoseSv, "AccumulatedDoseSv");
        RequireFinite(save.ContaminationBq, "ContaminationBq");
        RequireFinite(save.LastDoseRateSvPerHour, "LastDoseRateSvPerHour");
        if (save.AccumulatedDoseSv < 0.0 || save.AccumulatedDoseSv > RadiationExposureState.MaxAccumulatedDoseSv)
        {
            throw new InvalidDataException("Накопленная доза вне допустимого диапазона.");
        }

        if (save.ContaminationBq < 0.0 || save.ContaminationBq > RadiationExposureState.MaxContaminationBq)
        {
            throw new InvalidDataException("Заражённость вне допустимого диапазона.");
        }

        if (save.LastDoseRateSvPerHour < 0.0)
        {
            throw new InvalidDataException("Отрицательная мощность дозы в состоянии облучения.");
        }

        return new RadiationExposureState
        {
            AccumulatedDoseSv = save.AccumulatedDoseSv,
            ContaminationBq = save.ContaminationBq,
            LastDoseRateSvPerHour = save.LastDoseRateSvPerHour,
        };
    }

    /// <summary>Пытается разобрать состояние облучения без исключения.</summary>
    /// <param name="json">JSON состояния облучения.</param>
    /// <param name="state">Результат или <see langword="null"/>.</param>
    public static bool TryExposureFromJson(string? json, out RadiationExposureState? state)
    {
        state = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            state = ExposureFromJson(json);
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

    /// <summary>Сериализует радиационный источник в JSON camelCase.</summary>
    /// <param name="source">Источник излучения.</param>
    public static string SourceToJson(RadiationSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        double? halfLife = double.IsFinite(source.HalfLifeSeconds) && source.HalfLifeSeconds > 0.0
            ? source.HalfLifeSeconds
            : null;
        var save = new RadiationSourceSave
        {
            SchemaVersion = CurrentSchemaVersion,
            Id = source.Id,
            Kind = source.Kind,
            ActivityBq = double.IsFinite(source.ActivityBq) && source.ActivityBq > 0.0 ? source.ActivityBq : 0.0,
            DoseRateAtOneMeterSvPerHour = double.IsFinite(source.DoseRateAtOneMeterSvPerHour) && source.DoseRateAtOneMeterSvPerHour > 0.0
                ? source.DoseRateAtOneMeterSvPerHour
                : 0.0,
            IsotopeOrMaterialId = source.IsotopeOrMaterialId,
            ObjectId = source.ObjectId,
            HalfLifeSeconds = halfLife,
        };
        return JsonSerializer.Serialize(save, JsonOptions);
    }

    /// <summary>Разбирает и строго проверяет радиационный источник из JSON.</summary>
    /// <param name="json">JSON, созданный <see cref="SourceToJson"/>.</param>
    public static RadiationSource SourceFromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустое сохранение радиационного источника.");
        }

        RadiationSourceSave? save;
        try
        {
            save = JsonSerializer.Deserialize<RadiationSourceSave>(json, JsonOptions);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Сохранение радиационного источника повреждено.", ex);
        }
        catch (NotSupportedException ex)
        {
            throw new InvalidDataException("Сохранение радиационного источника имеет неподдерживаемый формат.", ex);
        }

        if (save is null)
        {
            throw new InvalidDataException("Сохранение радиационного источника не содержит данных.");
        }

        if (save.SchemaVersion != CurrentSchemaVersion)
        {
            throw new InvalidDataException(
                string.Create(CultureInfo.InvariantCulture, $"Несовместимая версия схемы радиационного источника: {save.SchemaVersion}."));
        }

        if (string.IsNullOrWhiteSpace(save.Id))
        {
            throw new InvalidDataException("Радиационный источник без идентификатора.");
        }

        if ((save.Kind & ~RadiationKind.All) != 0)
        {
            throw new InvalidDataException("Некорректный вид излучения радиационного источника.");
        }

        RequireFinite(save.ActivityBq, "ActivityBq");
        RequireFinite(save.DoseRateAtOneMeterSvPerHour, "DoseRateAtOneMeterSvPerHour");
        if (save.ActivityBq < 0.0 || save.DoseRateAtOneMeterSvPerHour < 0.0)
        {
            throw new InvalidDataException("Отрицательная активность или мощность дозы источника.");
        }

        double halfLife = double.PositiveInfinity;
        if (save.HalfLifeSeconds.HasValue)
        {
            RequireFinite(save.HalfLifeSeconds.Value, "HalfLifeSeconds");
            if (save.HalfLifeSeconds.Value <= 0.0)
            {
                throw new InvalidDataException("Некорректный период полураспада источника.");
            }

            halfLife = save.HalfLifeSeconds.Value;
        }

        return new RadiationSource(
            save.Id!,
            save.Kind,
            save.ActivityBq,
            save.DoseRateAtOneMeterSvPerHour,
            save.IsotopeOrMaterialId,
            save.ObjectId,
            halfLife);
    }

    /// <summary>Пытается разобрать радиационный источник без исключения.</summary>
    /// <param name="json">JSON источника.</param>
    /// <param name="source">Результат или <see langword="null"/>.</param>
    public static bool TrySourceFromJson(string? json, out RadiationSource? source)
    {
        source = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            source = SourceFromJson(json);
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

    private static RadiationExposureState CloneClamped(RadiationExposureState state)
    {
        var copy = new RadiationExposureState
        {
            AccumulatedDoseSv = state.AccumulatedDoseSv,
            ContaminationBq = state.ContaminationBq,
            LastDoseRateSvPerHour = state.LastDoseRateSvPerHour,
        };
        copy.Clamp();
        return copy;
    }

    private static void RequireFinite(double value, string name)
    {
        if (!double.IsFinite(value))
        {
            throw new InvalidDataException(string.Create(CultureInfo.InvariantCulture, $"Неконечное значение поля {name} в сохранении."));
        }
    }
}
