using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Rover.Planets;

/// <summary>
/// Сохраняемое состояние ровера на планете (DTO, camelCase, инвариантная культура).
/// </summary>
/// <remarks>
/// <para>
/// Схема модуля версионируется отдельно от <see cref="RoverSaveState"/> и <c>SaveGame</c>:
/// биомный слой может развиваться, не ломая сохранения Phase 0. Вложенный
/// <see cref="Rover"/> хранит базовое состояние (груз, апгрейды, батарею, бур).
/// </para>
/// <para>
/// Восстановление валидирует всё: неизвестная планета, отрицательные или
/// нечисловые значения, неизвестные навески и отсутствующий блок ровера отклоняются как
/// повреждённое сохранение, а не приводят к «тихому» мусору в мире.
/// </para>
/// </remarks>
public sealed class RoverPlanetSaveState
{
    /// <summary>Текущая версия схемы биомного модуля ровера.</summary>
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

    /// <summary>Тип планеты.</summary>
    public PlanetType PlanetType { get; set; }

    /// <summary>Выгружен ли ровер на поверхность.</summary>
    public bool Deployed { get; set; }

    /// <summary>Сид посадочной площадки.</summary>
    public ulong SiteSeed { get; set; }

    /// <summary>Запылённость 0..1.</summary>
    public double DustLoad01 { get; set; }

    /// <summary>Глубина бурения в текущей точке, метры.</summary>
    public double BurrowDepthMeters { get; set; }

    /// <summary>Число завершённых циклов бурения в текущей точке.</summary>
    public int BurrowCycles { get; set; }

    /// <summary>Суммарная экспозиция опасностям, секунды.</summary>
    public double HazardExposureSeconds { get; set; }

    /// <summary>Внутренние часы состояния, секунды.</summary>
    public double ElapsedSeconds { get; set; }

    /// <summary>Установленные биомные навески.</summary>
    public RoverPlanetKit Kits { get; set; }

    /// <summary>Базовое состояние ровера Phase 0.</summary>
    public RoverSaveState? Rover { get; set; }

    /// <summary>Сериализует состояние в JSON camelCase.</summary>
    /// <param name="state">Состояние модуля.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static string ToJson(RoverPlanetSaveState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return JsonSerializer.Serialize(state, JsonOptions);
    }

    /// <summary>Разбирает JSON состояния; при повреждении бросает <see cref="InvalidDataException"/>.</summary>
    /// <param name="json">JSON, созданный <see cref="ToJson"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст, повреждён или не содержит состояния.</exception>
    public static RoverPlanetSaveState FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустое сохранение ровера на планете.");
        }

        try
        {
            RoverPlanetSaveState? state = JsonSerializer.Deserialize<RoverPlanetSaveState>(json, JsonOptions);
            if (state is null)
            {
                throw new InvalidDataException("Сохранение ровера на планете не содержит состояния.");
            }

            return state;
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Сохранение ровера на планете повреждено.", ex);
        }
        catch (NotSupportedException ex)
        {
            throw new InvalidDataException("Сохранение ровера на планете имеет неподдерживаемый формат.", ex);
        }
    }

    /// <summary>Пытается разобрать JSON состояния без исключения.</summary>
    /// <param name="json">JSON состояния.</param>
    /// <param name="state">Результат или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если JSON успешно разобран.</returns>
    public static bool TryFromJson(string? json, out RoverPlanetSaveState? state)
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

/// <summary>
/// Сериализация и восстановление биомного состояния ровера с валидацией и клампами.
/// </summary>
public static class RoverPlanetSerialization
{
    private const double MaxExposureSeconds = 1_000_000_000.0;
    private const double MaxElapsedSeconds = 1_000_000_000.0;
    private const double MinCargoWeightRestore = 20.0;
    private const double MaxCargoWeightRestore = 2000.0;

    /// <summary>Создаёт DTO сохраняемого состояния ровера на планете.</summary>
    /// <param name="state">Состояние ровера на планете.</param>
    /// <param name="config">Параметры ровера; <see langword="null"/> — значения по умолчанию.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static RoverPlanetSaveState Capture(RoverPlanetState state, RoverConfig? config = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        return new RoverPlanetSaveState
        {
            SchemaVersion = RoverPlanetSaveState.CurrentSchemaVersion,
            PlanetType = state.PlanetType,
            Deployed = state.Deployed,
            SiteSeed = state.SiteSeed,
            DustLoad01 = state.DustLoad01,
            BurrowDepthMeters = state.BurrowDepthMeters,
            BurrowCycles = state.BurrowCycles,
            HazardExposureSeconds = state.HazardExposureSeconds,
            ElapsedSeconds = state.ElapsedSeconds,
            Kits = state.Kits,
            Rover = RoverSystem.CaptureSave(state.Rover, config),
        };
    }

    /// <summary>Сериализует состояние ровера на планете в JSON camelCase.</summary>
    /// <param name="state">Состояние ровера на планете.</param>
    /// <param name="config">Параметры ровера; <see langword="null"/> — значения по умолчанию.</param>
    public static string ToJson(RoverPlanetState state, RoverConfig? config = null)
        => RoverPlanetSaveState.ToJson(Capture(state, config));

    /// <summary>Восстанавливает состояние из DTO с валидацией и клампами.</summary>
    /// <param name="save">Сохранённое состояние модуля.</param>
    /// <param name="config">Параметры ровера; <see langword="null"/> — значения по умолчанию.</param>
    /// <returns>Восстановленное состояние с проверенными инвариантами.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="save"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если версия схемы, планета или блок ровера некорректны.</exception>
    public static RoverPlanetState FromSave(RoverPlanetSaveState save, RoverConfig? config = null)
    {
        ArgumentNullException.ThrowIfNull(save);
        RoverConfig cfg = config ?? RoverConfig.Default;
        cfg.Validate();

        if (save.SchemaVersion != RoverPlanetSaveState.CurrentSchemaVersion)
        {
            throw new InvalidDataException(
                $"Несовместимая версия схемы ровера на планете: {save.SchemaVersion}.");
        }

        if (!RoverPlanetCatalog.TryGet(save.PlanetType, out RoverPlanetProfile? profile) || profile is null)
        {
            throw new InvalidDataException(
                $"Недопустимый тип планеты для ровера: {save.PlanetType}.");
        }

        if (save.Rover is null)
        {
            throw new InvalidDataException("Сохранение ровера на планете не содержит базового состояния ровера.");
        }

        // Отсек на планете мог быть расширен профилем биома: восстанавливаем его из DTO,
        // иначе предметы из «лишних» слотов потерялись бы при загрузке.
        RoverConfig restoreConfig = cfg;
        if (save.Rover.Cargo is { } cargo)
        {
            int slots = Math.Clamp(cargo.CapacitySlots, 1, 64);
            double weight = double.IsFinite(cargo.MaxWeightKg) && cargo.MaxWeightKg > 0.0
                ? Math.Clamp(cargo.MaxWeightKg, MinCargoWeightRestore, MaxCargoWeightRestore)
                : cfg.BaseCargoMaxWeightKg;
            restoreConfig = cfg with
            {
                BaseCargoSlots = slots,
                BaseCargoMaxWeightKg = weight,
                CargoRackExtraSlots = 0,
                CargoRackExtraWeightKg = 0.0,
            };
        }

        RoverState rover = RoverSystem.FromSave(save.Rover, restoreConfig);
        RoverPlanetState state = RoverPlanetState.Create(save.PlanetType, save.SiteSeed, cfg, rover);
        state.Deployed = save.Deployed;
        state.Kits = save.Kits & RoverPlanetKit.All;
        state.DustLoad01 = Math.Clamp(FiniteOr(save.DustLoad01, 0.0), 0.0, RoverPlanetState.MaxDustLoad01);
        double limit = profile.BurrowMaxDepthMeters * RoverPlanetRules.DeepAugerDepthMultiplier;
        state.BurrowDepthMeters = Math.Clamp(FiniteOr(save.BurrowDepthMeters, 0.0), 0.0, limit);
        state.BurrowCycles = Math.Clamp(save.BurrowCycles, 0, RoverPlanetState.MaxBurrowCycles);
        state.HazardExposureSeconds = Math.Clamp(
            FiniteOr(save.HazardExposureSeconds, 0.0),
            0.0,
            MaxExposureSeconds);
        state.ElapsedSeconds = Math.Clamp(FiniteOr(save.ElapsedSeconds, 0.0), 0.0, MaxElapsedSeconds);
        return state;
    }

    /// <summary>Разбирает JSON и восстанавливает состояние ровера на планете.</summary>
    /// <param name="json">JSON, созданный <see cref="ToJson"/>.</param>
    /// <param name="config">Параметры ровера; <see langword="null"/> — значения по умолчанию.</param>
    /// <exception cref="InvalidDataException">Если JSON повреждён или версия схемы несовместима.</exception>
    public static RoverPlanetState ReadJson(string json, RoverConfig? config = null)
        => FromSave(RoverPlanetSaveState.FromJson(json), config);

    /// <summary>Пытается разобрать JSON без исключения.</summary>
    /// <param name="json">JSON состояния.</param>
    /// <param name="state">Восстановленное состояние или <see langword="null"/>.</param>
    /// <param name="config">Параметры ровера; <see langword="null"/> — значения по умолчанию.</param>
    /// <returns><see langword="true"/>, если JSON корректен и состояние восстановлено.</returns>
    public static bool TryReadJson(string? json, out RoverPlanetState? state, RoverConfig? config = null)
    {
        state = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            state = ReadJson(json, config);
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

    private static double FiniteOr(double value, double fallback)
        => double.IsFinite(value) ? value : fallback;
}