using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Atmosphere;

/// <summary>Сохранённая доля вида атмосферы (DTO для JSON).</summary>
public sealed class AtmosphereSpeciesShareSave
{
    /// <summary>Вид атмосферы.</summary>
    [JsonRequired]
    public AtmosphereSpecies Species { get; set; }

    /// <summary>Молярная доля вида (положительная, сумма по составу равна 1).</summary>
    [JsonRequired]
    public double MoleFraction { get; set; }
}

/// <summary>
/// Сохраняемое состояние колонки состава атмосферы (DTO для будущего сейва, версия схемы 1).
/// </summary>
/// <remarks>
/// <para>
/// JSON — camelCase, инвариантная культура, числовые enum, без дат и генераторов случайных чисел.
/// Все поля обязательны ([JsonRequired]); отсутствие поля, неверная версия, неизвестные enum, нефинитные
/// значения, ненормированная сумма долей и несогласованные данные отвергаются типизированным
/// <see cref="AtmosphereCompositionException"/>.
/// </para>
/// <para>
/// Мягкая нормализация внешних данных — <see cref="Clamped"/> (нормирует состав, прижимает величины,
/// упорядочивает слои, приводит безвоздушный мир к согласованному виду). Производные свойства (цвет неба,
/// облака, токсичность, парник и т. д.) не сохраняются и пересчитываются детерминированно из колонки.
/// </para>
/// </remarks>
public sealed class AtmosphereSaveState
{
    /// <summary>Текущая версия схемы JSON модуля состава атмосферы.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Допуск суммы долей при строгой проверке JSON.</summary>
    public const double FractionSumTolerance = 1.0e-6;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = false,
        ReadCommentHandling = JsonCommentHandling.Disallow,
        AllowTrailingCommas = false,
        NumberHandling = JsonNumberHandling.Strict,
    };

    /// <summary>Версия схемы структуры сохранения.</summary>
    [JsonRequired]
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Пресет-источник (Custom, если колонка произвольная).</summary>
    [JsonRequired]
    public AtmospherePresetKind Preset { get; set; }

    /// <summary>Тип планеты.</summary>
    [JsonRequired]
    public PlanetType PlanetType { get; set; }

    /// <summary>Биом/климатическая поправка.</summary>
    [JsonRequired]
    public AtmosphereBiome Biome { get; set; }

    /// <summary>Молярный состав атмосферы (пустой список для вакуума).</summary>
    [JsonRequired]
    public List<AtmosphereSpeciesShareSave>? Composition { get; set; } = new();

    /// <summary>Давление у поверхности, кПа.</summary>
    [JsonRequired]
    public double SurfacePressureKPa { get; set; }

    /// <summary>Температура у поверхности, К.</summary>
    [JsonRequired]
    public double TemperatureK { get; set; }

    /// <summary>Ускорение свободного падения, м/с².</summary>
    [JsonRequired]
    public double GravityMps2 { get; set; }

    /// <summary>Температурный градиент, К/км.</summary>
    [JsonRequired]
    public double LapseRateKPerKm { get; set; }

    /// <summary>Температурный пол, К.</summary>
    [JsonRequired]
    public double TemperatureFloorK { get; set; }

    /// <summary>Верхняя граница атмосферы, км.</summary>
    [JsonRequired]
    public double TopAltitudeKm { get; set; }

    /// <summary>Верх тропосферы, км.</summary>
    [JsonRequired]
    public double TroposphereTopKm { get; set; }

    /// <summary>Верх стратосферы, км.</summary>
    [JsonRequired]
    public double StratosphereTopKm { get; set; }

    /// <summary>Верх мезосферы, км.</summary>
    [JsonRequired]
    public double MesosphereTopKm { get; set; }

    /// <summary>Период вращения, ч.</summary>
    [JsonRequired]
    public double RotationPeriodHours { get; set; }

    /// <summary>Есть ли твёрдая поверхность.</summary>
    [JsonRequired]
    public bool HasSolidSurface { get; set; }

    /// <summary>Максимальная глубина для мира без твёрдой поверхности, км.</summary>
    [JsonRequired]
    public double MaxDepthKm { get; set; }

    /// <summary>Создаёт состояние из колонки атмосферы (колонка мягко нормализуется).</summary>
    /// <param name="column">Колонка атмосферы.</param>
    /// <param name="preset">Пресет-источник.</param>
    /// <param name="planetType">Тип планеты.</param>
    /// <param name="biome">Биом.</param>
    /// <returns>Состояние для сериализации.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="column"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если пресет, тип планеты или биом не определены.</exception>
    public static AtmosphereSaveState FromColumn(
        AtmosphereColumn column,
        AtmospherePresetKind preset = AtmospherePresetKind.Custom,
        PlanetType planetType = PlanetType.Rocky,
        AtmosphereBiome biome = AtmosphereBiome.Auto)
    {
        ArgumentNullException.ThrowIfNull(column);
        if (!Enum.IsDefined(typeof(AtmospherePresetKind), preset))
        {
            throw new ArgumentOutOfRangeException(nameof(preset), preset, "Неизвестный пресет атмосферы.");
        }

        if (!Enum.IsDefined(typeof(PlanetType), planetType))
        {
            throw new ArgumentOutOfRangeException(nameof(planetType), planetType, "Неизвестный тип планеты.");
        }

        if (!Enum.IsDefined(typeof(AtmosphereBiome), biome))
        {
            throw new ArgumentOutOfRangeException(nameof(biome), biome, "Неизвестный биом атмосферы.");
        }

        AtmosphereColumn c = column.Clamped();
        var shares = new List<AtmosphereSpeciesShareSave>(c.Composition.Shares.Count);
        for (int i = 0; i < c.Composition.Shares.Count; i++)
        {
            AtmosphereGasShare share = c.Composition.Shares[i];
            shares.Add(new AtmosphereSpeciesShareSave
            {
                Species = share.Species,
                MoleFraction = share.MoleFraction,
            });
        }

        return new AtmosphereSaveState
        {
            SchemaVersion = CurrentSchemaVersion,
            Preset = preset,
            PlanetType = planetType,
            Biome = biome,
            Composition = shares,
            SurfacePressureKPa = c.SurfacePressureKPa,
            TemperatureK = c.SurfaceTemperatureK,
            GravityMps2 = c.SurfaceGravityMps2,
            LapseRateKPerKm = c.LapseRateKPerKm,
            TemperatureFloorK = c.TemperatureFloorK,
            TopAltitudeKm = c.TopAltitudeKm,
            TroposphereTopKm = c.TroposphereTopKm,
            StratosphereTopKm = c.StratosphereTopKm,
            MesosphereTopKm = c.MesosphereTopKm,
            RotationPeriodHours = c.RotationPeriodHours,
            HasSolidSurface = c.HasSolidSurface,
            MaxDepthKm = c.MaxDepthKm,
        };
    }

    /// <summary>Восстанавливает колонку атмосферы; состояние строго проверяется.</summary>
    /// <returns>Колонка атмосферы.</returns>
    /// <exception cref="AtmosphereCompositionException">Если данные состояния некорректны.</exception>
    public AtmosphereColumn ToColumn()
    {
        Validate(this);
        AtmosphereComposition composition = Composition is { Count: > 0 }
            ? AtmosphereComposition.FromNormalizedShares(ToShares())
            : AtmosphereComposition.Empty;
        return new AtmosphereColumn
        {
            Composition = composition,
            SurfacePressureKPa = SurfacePressureKPa,
            SurfaceTemperatureK = TemperatureK,
            SurfaceGravityMps2 = GravityMps2,
            LapseRateKPerKm = LapseRateKPerKm,
            TemperatureFloorK = TemperatureFloorK,
            TopAltitudeKm = TopAltitudeKm,
            TroposphereTopKm = TroposphereTopKm,
            StratosphereTopKm = StratosphereTopKm,
            MesosphereTopKm = MesosphereTopKm,
            RotationPeriodHours = RotationPeriodHours,
            HasSolidSurface = HasSolidSurface,
            MaxDepthKm = MaxDepthKm,
        };
    }

    /// <summary>
    /// Мягко нормализует состояние: нормирует состав, отбрасывает нефинитные/отрицательные величины,
    /// прижимает их к допустимым диапазонам, упорядочивает слои, приводит безвоздушный мир к согласованному виду.
    /// </summary>
    /// <returns>Новое корректное состояние (исходное не изменяется).</returns>
    public AtmosphereSaveState Clamped()
    {
        AtmospherePresetKind preset = Enum.IsDefined(typeof(AtmospherePresetKind), Preset) ? Preset : AtmospherePresetKind.Custom;
        PlanetType planetType = Enum.IsDefined(typeof(PlanetType), PlanetType) ? PlanetType : PlanetType.Rocky;
        AtmosphereBiome biome = Enum.IsDefined(typeof(AtmosphereBiome), Biome) ? Biome : AtmosphereBiome.Auto;

        var validShares = new List<AtmosphereGasShare>();
        if (Composition is not null)
        {
            for (int i = 0; i < Composition.Count; i++)
            {
                AtmosphereSpeciesShareSave? item = Composition[i];
                if (item is null || !AtmosphereSpeciesTable.IsDefined(item.Species))
                {
                    continue;
                }

                if (double.IsFinite(item.MoleFraction) && item.MoleFraction > 0.0)
                {
                    validShares.Add(new AtmosphereGasShare(item.Species, item.MoleFraction));
                }
            }
        }

        AtmosphereComposition composition = AtmosphereComposition.Create(validShares);
        double temperature = ClampFinite(TemperatureK, AtmosphereColumn.MinTemperatureK, AtmosphereColumn.MaxTemperatureK, 288.15);
        double gravity = ClampFinite(GravityMps2, AtmosphereColumn.MinGravityMps2, AtmosphereColumn.MaxGravityMps2, AtmosphereColumn.StandardGravityMps2);
        double pressure = ClampFinite(SurfacePressureKPa, 0.0, AtmosphereColumn.MaxPressureKPa, 0.0);
        double rotation = ClampFinite(RotationPeriodHours, AtmosphereColumn.MinRotationPeriodHours, AtmosphereColumn.MaxRotationPeriodHours, 24.0);
        bool solid = planetType == PlanetType.GasGiant ? false : HasSolidSurface;
        double maxDepth = ClampFinite(MaxDepthKm, 0.0, AtmosphereColumn.MaxDepthLimitKm, 0.0);
        if (solid)
        {
            maxDepth = 0.0;
        }

        var result = new AtmosphereSaveState
        {
            SchemaVersion = CurrentSchemaVersion,
            Preset = preset,
            PlanetType = planetType,
            Biome = biome,
            Composition = new List<AtmosphereSpeciesShareSave>(),
            SurfacePressureKPa = pressure,
            TemperatureK = temperature,
            GravityMps2 = gravity,
            RotationPeriodHours = rotation,
            HasSolidSurface = solid,
            MaxDepthKm = maxDepth,
        };

        if (composition.IsEmpty || pressure <= 0.0)
        {
            result.SurfacePressureKPa = 0.0;
            result.LapseRateKPerKm = 0.0;
            result.TemperatureFloorK = temperature;
            result.TopAltitudeKm = 0.0;
            result.TroposphereTopKm = 0.0;
            result.StratosphereTopKm = 0.0;
            result.MesosphereTopKm = 0.0;
            return result;
        }

        for (int i = 0; i < composition.Shares.Count; i++)
        {
            AtmosphereGasShare share = composition.Shares[i];
            result.Composition.Add(new AtmosphereSpeciesShareSave
            {
                Species = share.Species,
                MoleFraction = share.MoleFraction,
            });
        }

        double lapse = ClampFinite(LapseRateKPerKm, 0.0, AtmosphereColumn.MaxLapseRateKPerKm, 0.0);
        double floor = ClampFinite(TemperatureFloorK, 1.0, temperature, temperature);
        double top = ClampFinite(TopAltitudeKm, 1.0, AtmosphereColumn.MaxTopAltitudeKm, 100.0);
        double troposphere = ClampFinite(TroposphereTopKm, 0.0, top, top);
        double stratosphere = ClampFinite(StratosphereTopKm, troposphere, top, top);
        double mesosphere = ClampFinite(MesosphereTopKm, stratosphere, top, top);
        result.LapseRateKPerKm = lapse;
        result.TemperatureFloorK = floor;
        result.TopAltitudeKm = top;
        result.TroposphereTopKm = troposphere;
        result.StratosphereTopKm = stratosphere;
        result.MesosphereTopKm = mesosphere;
        return result;
    }

    /// <summary>Сериализует состояние в детерминированный JSON (camelCase, инвариантная культура).</summary>
    /// <param name="state">Состояние.</param>
    /// <returns>JSON-строка.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static string ToJson(AtmosphereSaveState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return JsonSerializer.Serialize(state, JsonOptions);
    }

    /// <summary>Десериализует и строго проверяет состояние из JSON.</summary>
    /// <param name="json">JSON, полученный из <see cref="ToJson"/>.</param>
    /// <returns>Восстановленное состояние.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="AtmosphereCompositionException">Если JSON пуст, повреждён, неполон или содержит некорректные данные.</exception>
    public static AtmosphereSaveState FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new AtmosphereCompositionException(AtmosphereErrorCode.EmptyJson, "Пустой JSON сохранения атмосферы.", "json");
        }

        AtmosphereSaveState? state;
        try
        {
            state = JsonSerializer.Deserialize<AtmosphereSaveState>(json, JsonOptions);
        }
        catch (JsonException ex)
        {
            throw new AtmosphereCompositionException(AtmosphereErrorCode.CorruptedJson, "Повреждённый JSON сохранения атмосферы.", "json", ex);
        }
        catch (NotSupportedException ex)
        {
            throw new AtmosphereCompositionException(AtmosphereErrorCode.CorruptedJson, "Неподдерживаемый формат JSON сохранения атмосферы.", "json", ex);
        }

        if (state is null)
        {
            throw new AtmosphereCompositionException(AtmosphereErrorCode.CorruptedJson, "JSON не содержит состояния атмосферы.", "json");
        }

        Validate(state);
        return state;
    }

    /// <summary>Пытается разобрать и проверить JSON состояния без выбрасывания исключения.</summary>
    /// <param name="json">JSON состояния.</param>
    /// <param name="state">Восстановленное состояние или <see langword="null"/>.</param>
    /// <param name="error">Типизированная ошибка или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если JSON корректен.</returns>
    public static bool TryFromJson(string? json, out AtmosphereSaveState? state, out AtmosphereCompositionException? error)
    {
        state = null;
        error = null;
        if (json is null)
        {
            error = new AtmosphereCompositionException(AtmosphereErrorCode.EmptyJson, "JSON сохранения атмосферы равен null.", "json");
            return false;
        }

        try
        {
            state = FromJson(json);
            return true;
        }
        catch (AtmosphereCompositionException ex)
        {
            error = ex;
            return false;
        }
    }

    /// <summary>Строгая проверка состояния (используется <see cref="FromJson"/> и <see cref="ToColumn"/>).</summary>
    /// <param name="state">Проверяемое состояние.</param>
    /// <exception cref="AtmosphereCompositionException">Если данные некорректны.</exception>
    private static void Validate(AtmosphereSaveState state)
    {
        if (state.SchemaVersion != CurrentSchemaVersion)
        {
            throw new AtmosphereCompositionException(
                AtmosphereErrorCode.UnsupportedVersion,
                $"Неподдерживаемая версия схемы сохранения атмосферы: {state.SchemaVersion}.",
                "schemaVersion");
        }

        if (!Enum.IsDefined(typeof(AtmospherePresetKind), state.Preset))
        {
            throw new AtmosphereCompositionException(AtmosphereErrorCode.UnknownPreset, "Неизвестный пресет атмосферы.", "preset");
        }

        if (!Enum.IsDefined(typeof(PlanetType), state.PlanetType))
        {
            throw new AtmosphereCompositionException(AtmosphereErrorCode.UnknownPlanetType, "Неизвестный тип планеты.", "planetType");
        }

        if (!Enum.IsDefined(typeof(AtmosphereBiome), state.Biome))
        {
            throw new AtmosphereCompositionException(AtmosphereErrorCode.UnknownBiome, "Неизвестный биом атмосферы.", "biome");
        }

        RequireFinite(state.SurfacePressureKPa, "surfacePressureKPa");
        RequireFinite(state.TemperatureK, "temperatureK");
        RequireFinite(state.GravityMps2, "gravityMps2");
        RequireFinite(state.LapseRateKPerKm, "lapseRateKPerKm");
        RequireFinite(state.TemperatureFloorK, "temperatureFloorK");
        RequireFinite(state.TopAltitudeKm, "topAltitudeKm");
        RequireFinite(state.TroposphereTopKm, "troposphereTopKm");
        RequireFinite(state.StratosphereTopKm, "stratosphereTopKm");
        RequireFinite(state.MesosphereTopKm, "mesosphereTopKm");
        RequireFinite(state.RotationPeriodHours, "rotationPeriodHours");
        RequireFinite(state.MaxDepthKm, "maxDepthKm");

        if (state.Composition is null)
        {
            throw new AtmosphereCompositionException(AtmosphereErrorCode.InvalidFraction, "Список долей состава отсутствует.", "composition");
        }

        var seen = new bool[AtmosphereSpeciesTable.Count];
        double sum = 0.0;
        for (int i = 0; i < state.Composition.Count; i++)
        {
            AtmosphereSpeciesShareSave? item = state.Composition[i];
            if (item is null)
            {
                throw new AtmosphereCompositionException(AtmosphereErrorCode.InvalidFraction, "Нулевая запись доли состава.", "composition");
            }

            if (!AtmosphereSpeciesTable.IsDefined(item.Species))
            {
                throw new AtmosphereCompositionException(AtmosphereErrorCode.UnknownSpecies, $"Неизвестный вид атмосферы: {item.Species}.", "composition");
            }

            if (!double.IsFinite(item.MoleFraction) || item.MoleFraction <= 0.0 || item.MoleFraction > 1.0)
            {
                throw new AtmosphereCompositionException(
                    AtmosphereErrorCode.InvalidFraction,
                    $"Некорректная доля вида {item.Species}: {item.MoleFraction}.",
                    "composition");
            }

            if (seen[(int)item.Species])
            {
                throw new AtmosphereCompositionException(
                    AtmosphereErrorCode.InvalidFraction,
                    $"Дубликат вида атмосферы: {item.Species}.",
                    "composition");
            }

            seen[(int)item.Species] = true;
            sum += item.MoleFraction;
        }

        bool hasShares = state.Composition.Count > 0;
        if (hasShares && Math.Abs(sum - 1.0) > FractionSumTolerance)
        {
            throw new AtmosphereCompositionException(
                AtmosphereErrorCode.FractionsNotNormalized,
                $"Сумма долей состава должна быть равна 1 (получено {sum}).",
                "composition");
        }

        if (state.SurfacePressureKPa < 0.0 || state.SurfacePressureKPa > AtmosphereColumn.MaxPressureKPa)
        {
            throw new AtmosphereCompositionException(
                AtmosphereErrorCode.InvalidPressure,
                $"Давление вне допустимого диапазона: {state.SurfacePressureKPa}.",
                "surfacePressureKPa");
        }

        if (state.TemperatureK < AtmosphereColumn.MinTemperatureK || state.TemperatureK > AtmosphereColumn.MaxTemperatureK)
        {
            throw new AtmosphereCompositionException(
                AtmosphereErrorCode.InvalidTemperature,
                $"Температура вне допустимого диапазона: {state.TemperatureK}.",
                "temperatureK");
        }

        if (state.GravityMps2 < AtmosphereColumn.MinGravityMps2 || state.GravityMps2 > AtmosphereColumn.MaxGravityMps2)
        {
            throw new AtmosphereCompositionException(
                AtmosphereErrorCode.InvalidGravity,
                $"Гравитация вне допустимого диапазона: {state.GravityMps2}.",
                "gravityMps2");
        }

        if (state.RotationPeriodHours < AtmosphereColumn.MinRotationPeriodHours || state.RotationPeriodHours > AtmosphereColumn.MaxRotationPeriodHours)
        {
            throw new AtmosphereCompositionException(
                AtmosphereErrorCode.InvalidColumn,
                $"Период вращения вне допустимого диапазона: {state.RotationPeriodHours}.",
                "rotationPeriodHours");
        }

        if (state.MaxDepthKm < 0.0 || state.MaxDepthKm > AtmosphereColumn.MaxDepthLimitKm)
        {
            throw new AtmosphereCompositionException(
                AtmosphereErrorCode.InvalidColumn,
                $"Глубина атмосферы вне допустимого диапазона: {state.MaxDepthKm}.",
                "maxDepthKm");
        }

        bool airless = state.SurfacePressureKPa == 0.0;
        if (airless != !hasShares)
        {
            throw new AtmosphereCompositionException(
                AtmosphereErrorCode.InconsistentAirless,
                "Нулевое давление должно сопровождаться пустым составом и наоборот.",
                "composition");
        }

        if (state.PlanetType == PlanetType.GasGiant && state.HasSolidSurface)
        {
            throw new AtmosphereCompositionException(
                AtmosphereErrorCode.InvalidColumn,
                "Газовый гигант не может иметь твёрдую поверхность.",
                "hasSolidSurface");
        }

        if (state.HasSolidSurface && state.MaxDepthKm != 0.0)
        {
            throw new AtmosphereCompositionException(
                AtmosphereErrorCode.InvalidColumn,
                "У мира с твёрдой поверхностью не должно быть глубины ниже опорного уровня.",
                "maxDepthKm");
        }

        if (airless)
        {
            if (state.TopAltitudeKm != 0.0 || state.TroposphereTopKm != 0.0 || state.StratosphereTopKm != 0.0
                || state.MesosphereTopKm != 0.0 || state.LapseRateKPerKm != 0.0
                || Math.Abs(state.TemperatureFloorK - state.TemperatureK) > 1.0e-9)
            {
                throw new AtmosphereCompositionException(
                    AtmosphereErrorCode.InconsistentAirless,
                    "Безвоздушный мир должен иметь нулевые границы слоёв и градиент, а пол температуры равен температуре.",
                    "topAltitudeKm");
            }

            return;
        }

        if (state.LapseRateKPerKm < 0.0 || state.LapseRateKPerKm > AtmosphereColumn.MaxLapseRateKPerKm)
        {
            throw new AtmosphereCompositionException(
                AtmosphereErrorCode.InvalidColumn,
                $"Температурный градиент вне допустимого диапазона: {state.LapseRateKPerKm}.",
                "lapseRateKPerKm");
        }

        if (state.TemperatureFloorK < 1.0 || state.TemperatureFloorK > state.TemperatureK)
        {
            throw new AtmosphereCompositionException(
                AtmosphereErrorCode.InvalidColumn,
                "Температурный пол должен быть в [1, T поверхности].",
                "temperatureFloorK");
        }

        if (state.TopAltitudeKm <= 0.0 || state.TopAltitudeKm > AtmosphereColumn.MaxTopAltitudeKm)
        {
            throw new AtmosphereCompositionException(
                AtmosphereErrorCode.InvalidColumn,
                $"Верхняя граница атмосферы вне допустимого диапазона: {state.TopAltitudeKm}.",
                "topAltitudeKm");
        }

        if (state.TroposphereTopKm < 0.0 || state.TroposphereTopKm > state.StratosphereTopKm
            || state.StratosphereTopKm > state.MesosphereTopKm || state.MesosphereTopKm > state.TopAltitudeKm)
        {
            throw new AtmosphereCompositionException(
                AtmosphereErrorCode.InvalidColumn,
                "Границы атмосферных слоёв должны быть упорядочены: 0 ≤ тропосфера ≤ стратосфера ≤ мезосфера ≤ верх.",
                "troposphereTopKm");
        }
    }

    private static void RequireFinite(double value, string field)
    {
        if (!double.IsFinite(value))
        {
            throw new AtmosphereCompositionException(
                AtmosphereErrorCode.InvalidNumericValue,
                $"Нефинитное значение поля {field}.",
                field);
        }
    }

    private List<AtmosphereGasShare> ToShares()
    {
        // Метод вызывается только после Validate: список и элементы не null.
        var list = new List<AtmosphereGasShare>(Composition!.Count);
        for (int i = 0; i < Composition.Count; i++)
        {
            AtmosphereSpeciesShareSave item = Composition[i];
            list.Add(new AtmosphereGasShare(item.Species, item.MoleFraction));
        }

        return list;
    }

    private static double ClampFinite(double value, double min, double max, double fallback)
    {
        if (!double.IsFinite(value))
        {
            return Math.Clamp(fallback, min, max);
        }

        return Math.Clamp(value, min, max);
    }
}
