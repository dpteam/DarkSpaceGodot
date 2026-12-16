using System;
using System.Text.Json;
using System.Text.Json.Serialization;
using DarkSpace.Core.Landing;

namespace DarkSpace.Core.Atmosphere.Storms;

/// <summary>Типизированные ошибки чтения/проверки JSON профиля грозы.</summary>
public enum StormErrorCode
{
    /// <summary>Пустая строка вместо JSON.</summary>
    EmptyJson = 0,

    /// <summary>Битый JSON или неожиданная структура.</summary>
    CorruptedJson = 1,

    /// <summary>Неподдерживаемая версия схемы.</summary>
    UnsupportedVersion = 2,

    /// <summary>Неизвестный тип грозы (вне диапазона <see cref="StormKind"/>).</summary>
    UnknownKind = 3,

    /// <summary>Нефинитное, отрицательное или выходящее за диапазон число.</summary>
    InvalidNumericValue = 4,
}

/// <summary>Исключение модуля гроз: типизированный код и имя поля.</summary>
public sealed class StormException : Exception
{
    /// <summary>Создаёт исключение с кодом, сообщением и полем.</summary>
    /// <param name="code">Код ошибки.</param>
    /// <param name="message">Сообщение (русское, для логов/тестов).</param>
    /// <param name="field">Имя поля/секции JSON.</param>
    /// <param name="inner">Внутреннее исключение (если есть).</param>
    public StormException(StormErrorCode code, string message, string field, Exception? inner = null)
        : base(message, inner)
    {
        Code = code;
        Field = field;
    }

    /// <summary>Код ошибки.</summary>
    public StormErrorCode Code { get; }

    /// <summary>Имя поля/секции, где обнаружена ошибка.</summary>
    public string Field { get; }
}

/// <summary>Цвет штормового профиля в JSON (три канала 0..1).</summary>
public sealed class StormColorSave
{
    /// <summary>Красный канал 0..1.</summary>
    [JsonRequired]
    public double R { get; set; }

    /// <summary>Зелёный канал 0..1.</summary>
    [JsonRequired]
    public double G { get; set; }

    /// <summary>Синий канал 0..1.</summary>
    [JsonRequired]
    public double B { get; set; }

    /// <summary>Создаёт DTO цвета из чистого цвета представления.</summary>
    /// <param name="color">Цвет 0..1.</param>
    public static StormColorSave From(RgbColor color) => new() { R = color.R, G = color.G, B = color.B };

    /// <summary>Возвращает чистый цвет представления.</summary>
    public RgbColor ToRgb() => new((float)R, (float)G, (float)B);
}

/// <summary>
/// Сохраняемое состояние профиля грозы (DTO, версия схемы 1): тип, интенсивность, объёмный слой,
/// частота и цвет разрядов. Используется для диагностики/обмена и QA-стендов, сейв мира не меняет.
/// </summary>
/// <remarks>
/// JSON — camelCase, инвариантная культура, числовые enum, без дат и генераторов случайных чисел.
/// Все поля обязательны ([JsonRequired]); отсутствие поля, неверная версия, неизвестный тип грозы и
/// нефинитные/выходящие за диапазон числа отвергаются типизированным <see cref="StormException"/>.
/// Мягкая нормализация внешних данных — <see cref="Clamped"/>.
/// </remarks>
public sealed class StormSaveState
{
    /// <summary>Текущая версия схемы JSON модуля гроз.</summary>
    public const int CurrentSchemaVersion = 1;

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

    /// <summary>Тип грозы.</summary>
    [JsonRequired]
    public StormKind Kind { get; set; }

    /// <summary>Интенсивность бури 0..1.</summary>
    [JsonRequired]
    public double Intensity01 { get; set; }

    /// <summary>Активность молний 0..1.</summary>
    [JsonRequired]
    public double Lightning01 { get; set; }

    /// <summary>Покрытие неба штормовым слоем 0..1.</summary>
    [JsonRequired]
    public double Coverage01 { get; set; }

    /// <summary>Плотность штормового слоя 0..1.</summary>
    [JsonRequired]
    public double Density01 { get; set; }

    /// <summary>Множитель плотности луч-марша.</summary>
    [JsonRequired]
    public double DensityMultiplier { get; set; }

    /// <summary>Нижняя граница слоя, метры сцены.</summary>
    [JsonRequired]
    public double CloudBaseMeters { get; set; }

    /// <summary>Толщина слоя, метры сцены.</summary>
    [JsonRequired]
    public double CloudLayerMeters { get; set; }

    /// <summary>Полуразмер слоя по X/Z, метры сцены.</summary>
    [JsonRequired]
    public double ExtentMeters { get; set; }

    /// <summary>Цвет облаков штормового слоя.</summary>
    [JsonRequired]
    public StormColorSave CloudColor { get; set; } = new();

    /// <summary>Цвет затенённой части облака.</summary>
    [JsonRequired]
    public StormColorSave ShadowColor { get; set; } = new();

    /// <summary>Цвет разряда/вспышки.</summary>
    [JsonRequired]
    public StormColorSave FlashColor { get; set; } = new();

    /// <summary>Средняя частота ударов, штук в минуту.</summary>
    [JsonRequired]
    public double StrikeRatePerMinute { get; set; }

    /// <summary>Доля ударов «облако → земля» 0..1.</summary>
    [JsonRequired]
    public double GroundStrikeChance01 { get; set; }

    /// <summary>Радиус опасности удара, метры.</summary>
    [JsonRequired]
    public double DangerRadiusMeters { get; set; }

    /// <summary>Скорость ветра по X, м/с.</summary>
    [JsonRequired]
    public double WindX { get; set; }

    /// <summary>Скорость ветра по Z, м/с.</summary>
    [JsonRequired]
    public double WindZ { get; set; }

    /// <summary>Создаёт состояние из готового профиля (для диагностики/QA).</summary>
    /// <param name="profile">Профиль грозы.</param>
    public static StormSaveState FromProfile(in StormProfile profile) => new()
    {
        SchemaVersion = CurrentSchemaVersion,
        Kind = profile.Kind,
        Intensity01 = profile.Intensity01,
        Lightning01 = profile.Lightning01,
        Coverage01 = profile.Coverage01,
        Density01 = profile.Density01,
        DensityMultiplier = profile.DensityMultiplier,
        CloudBaseMeters = profile.CloudBaseMeters,
        CloudLayerMeters = profile.CloudLayerMeters,
        ExtentMeters = profile.ExtentMeters,
        CloudColor = StormColorSave.From(profile.CloudColor),
        ShadowColor = StormColorSave.From(profile.ShadowColor),
        FlashColor = StormColorSave.From(profile.FlashColor),
        StrikeRatePerMinute = profile.StrikeRatePerMinute,
        GroundStrikeChance01 = profile.GroundStrikeChance01,
        DangerRadiusMeters = profile.DangerRadiusMeters,
        WindX = profile.WindX,
        WindZ = profile.WindZ,
    };

    /// <summary>Восстанавливает чистый профиль грозы (с мягким ограничением полей; None для пустого).</summary>
    public StormProfile ToProfile()
    {
        StormSaveState clamped = Clamped();
        if (clamped.Kind == StormKind.None)
        {
            return StormProfile.None;
        }

        return clamped.ToProfileUnchecked().Clamped();
    }

    /// <summary>Мягко нормализует внешние данные: диапазоны, согласованность частоты и покрытия.</summary>
    public StormSaveState Clamped() => new()
    {
        SchemaVersion = CurrentSchemaVersion,
        Kind = Kind is >= StormKind.None and <= StormKind.HazeStorm ? Kind : StormKind.None,
        Intensity01 = Clamp01(Intensity01),
        Lightning01 = Clamp01(Lightning01),
        Coverage01 = Clamp01(Coverage01),
        Density01 = Clamp01(Density01),
        DensityMultiplier = ClampRange(DensityMultiplier, 1.0, 12.0, StormModel.ReferenceDensityMultiplier),
        CloudBaseMeters = ClampRange(CloudBaseMeters, 340.0, 950.0, 340.0),
        CloudLayerMeters = ClampRange(CloudLayerMeters, 160.0, 620.0, 220.0),
        ExtentMeters = ClampRange(ExtentMeters, 600.0, 1600.0, 900.0),
        CloudColor = ClampColor(CloudColor),
        ShadowColor = ClampColor(ShadowColor),
        FlashColor = ClampColor(FlashColor),
        StrikeRatePerMinute = Lightning01 < StormProfile.LightningThreshold
            ? 0.0
            : ClampRange(StrikeRatePerMinute, 0.0, 6.0, 0.0),
        GroundStrikeChance01 = Clamp01(GroundStrikeChance01),
        DangerRadiusMeters = ClampRange(DangerRadiusMeters, 10.0, 400.0, 60.0),
        WindX = ClampRange(WindX, -160.0, 160.0, 0.0),
        WindZ = ClampRange(WindZ, -160.0, 160.0, 0.0),
    };

    /// <summary>Сериализует состояние в компактный JSON (camelCase, инвариантная культура).</summary>
    public string ToJson() => JsonSerializer.Serialize(this.Clamped(), JsonOptions);

    /// <summary>Строго читает JSON профиля грозы.</summary>
    /// <param name="json">Строка JSON.</param>
    /// <exception cref="StormException">Пустой, битый JSON, неверная версия, тип или числа.</exception>
    public static StormSaveState FromJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new StormException(StormErrorCode.EmptyJson, "Пустой JSON грозы.", "json");
        }

        StormSaveState? state;
        try
        {
            state = JsonSerializer.Deserialize<StormSaveState>(json, JsonOptions);
        }
        catch (JsonException ex)
        {
            throw new StormException(StormErrorCode.CorruptedJson, "Повреждённый JSON грозы.", "json", ex);
        }
        catch (NotSupportedException ex)
        {
            throw new StormException(StormErrorCode.CorruptedJson, "Неизвестная структура JSON грозы.", "json", ex);
        }

        if (state is null)
        {
            throw new StormException(StormErrorCode.CorruptedJson, "JSON грозы не содержит объект.", "json");
        }

        Validate(state);
        return state;
    }

    /// <summary>Пытается прочитать JSON без исключений.</summary>
    /// <param name="json">Строка JSON (может быть <see langword="null"/>).</param>
    /// <param name="state">Прочитанное состояние или <see langword="null"/>.</param>
    /// <param name="error">Ошибка или <see langword="null"/>.</param>
    public static bool TryFromJson(string? json, out StormSaveState? state, out StormException? error)
    {
        try
        {
            state = FromJson(json ?? string.Empty);
            error = null;
            return true;
        }
        catch (StormException ex)
        {
            state = null;
            error = ex;
            return false;
        }
    }

    private StormProfile ToProfileUnchecked() => new()
    {
        Kind = Kind,
        Intensity01 = (float)Intensity01,
        Lightning01 = (float)Lightning01,
        Coverage01 = (float)Coverage01,
        Density01 = (float)Density01,
        DensityMultiplier = (float)DensityMultiplier,
        CloudBaseMeters = (float)CloudBaseMeters,
        CloudLayerMeters = (float)CloudLayerMeters,
        ExtentMeters = (float)ExtentMeters,
        CloudColor = CloudColor.ToRgb(),
        ShadowColor = ShadowColor.ToRgb(),
        FlashColor = FlashColor.ToRgb(),
        StrikeRatePerMinute = (float)StrikeRatePerMinute,
        GroundStrikeChance01 = (float)GroundStrikeChance01,
        DangerRadiusMeters = (float)DangerRadiusMeters,
        WindX = (float)WindX,
        WindZ = (float)WindZ,
    };

    private static void Validate(StormSaveState state)
    {
        if (state.SchemaVersion != CurrentSchemaVersion)
        {
            throw new StormException(
                StormErrorCode.UnsupportedVersion,
                $"Версия схемы гроз {state.SchemaVersion} не поддерживается.",
                "schemaVersion");
        }

        if (state.Kind is < StormKind.None or > StormKind.HazeStorm)
        {
            throw new StormException(StormErrorCode.UnknownKind, $"Неизвестный тип грозы: {(int)state.Kind}.", "kind");
        }

        RequireUnit(state.Intensity01, "intensity01");
        RequireUnit(state.Lightning01, "lightning01");
        RequireUnit(state.Coverage01, "coverage01");
        RequireUnit(state.Density01, "density01");
        RequireUnit(state.GroundStrikeChance01, "groundStrikeChance01");
        RequireRange(state.DensityMultiplier, 1.0, 12.0, "densityMultiplier");
        RequireRange(state.CloudBaseMeters, 340.0, 950.0, "cloudBaseMeters");
        RequireRange(state.CloudLayerMeters, 160.0, 620.0, "cloudLayerMeters");
        RequireRange(state.ExtentMeters, 600.0, 1600.0, "extentMeters");
        RequireRange(state.StrikeRatePerMinute, 0.0, 6.0, "strikeRatePerMinute");
        RequireRange(state.DangerRadiusMeters, 10.0, 400.0, "dangerRadiusMeters");
        RequireRange(state.WindX, -160.0, 160.0, "windX");
        RequireRange(state.WindZ, -160.0, 160.0, "windZ");
        ValidateColor(state.CloudColor, "cloudColor");
        ValidateColor(state.ShadowColor, "shadowColor");
        ValidateColor(state.FlashColor, "flashColor");
    }

    private static void ValidateColor(StormColorSave? color, string field)
    {
        if (color is null)
        {
            throw new StormException(StormErrorCode.CorruptedJson, $"Цвет «{field}» отсутствует.", field);
        }

        RequireUnit(color.R, field + ".r");
        RequireUnit(color.G, field + ".g");
        RequireUnit(color.B, field + ".b");
    }

    private static void RequireUnit(double value, string field)
    {
        if (!double.IsFinite(value) || value < 0.0 || value > 1.0)
        {
            throw new StormException(StormErrorCode.InvalidNumericValue, $"Значение «{field}» вне [0, 1].", field);
        }
    }

    private static void RequireRange(double value, double min, double max, string field)
    {
        if (!double.IsFinite(value) || value < min || value > max)
        {
            throw new StormException(
                StormErrorCode.InvalidNumericValue,
                $"Значение «{field}» вне [{min}; {max}].",
                field);
        }
    }

    private static StormColorSave ClampColor(StormColorSave? color)
        => color is null
            ? new StormColorSave()
            : new StormColorSave
            {
                R = Clamp01(color.R),
                G = Clamp01(color.G),
                B = Clamp01(color.B),
            };

    private static double Clamp01(double value) => double.IsFinite(value) ? Math.Clamp(value, 0.0, 1.0) : 0.0;

    private static double ClampRange(double value, double min, double max, double fallback)
        => double.IsFinite(value) ? Math.Clamp(value, min, max) : fallback;
}