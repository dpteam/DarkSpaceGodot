using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using DarkSpace.Core.Atmosphere;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Lighting;

/// <summary>
/// Сохраняемое состояние сцены освещения (звёзды, отражающие тела, локальные источники, окклюдеры,
/// атмосфера, настройки) с детерминированным JSON round-trip.
/// </summary>
/// <remarks>
/// <para>
/// JSON — camelCase, <c>System.Text.Json</c>, без дат, ГПСЧ и платформенно-зависимых значений.
/// Схема версионируется отдельно от <c>SimulationSnapshot</c>/<c>SaveGame</c> и в Phase 0 никуда
/// не интегрирована.
/// </para>
/// <para>
/// Профиль атмосферы (если задан) хранится вложенной строкой <see cref="DarkSpace.Core.Atmosphere.AtmosphereJson"/> в формате
/// <see cref="DarkSpace.Core.Atmosphere.AtmosphereJson"/> модуля <c>DarkSpace.Core.Atmosphere</c> (только чтение/запись данных,
/// без изменения профиля).
/// </para>
/// <para>
/// При чтении выполняется строгая проверка: версия схемы, наличие обязательных полей, конечность
/// чисел, диапазоны (альбедо 0..1, прозрачность 0..1, радиусы &gt; 0, температуру 0..10⁹ К и т. д.),
/// известность перечислений, лимиты размеров списков. Повреждённые данные дают
/// <see cref="InvalidDataException"/>; для мягкой нормализации предназначен <see cref="Clamped"/>.
/// </para>
/// </remarks>
public sealed class LightingSaveState
{
    /// <summary>Текущая версия схемы JSON модуля освещения.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Максимальное число звёзд в сцене.</summary>
    public const int MaxStars = 16;

    /// <summary>Максимальное число отражающих тел в сцене.</summary>
    public const int MaxReflectors = 256;

    /// <summary>Максимальное число локальных источников в сцене.</summary>
    public const int MaxLocalLights = 256;

    /// <summary>Максимальное число окклюдеров в сцене.</summary>
    public const int MaxOccluders = 256;

    /// <summary>Максимальная длина имени источника/тела.</summary>
    public const int MaxNameLength = 64;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        NumberHandling = JsonNumberHandling.Strict,
        ReadCommentHandling = JsonCommentHandling.Disallow,
        AllowTrailingCommas = false,
        Converters = { new Vector3DJsonConverter(), new LightingRgbJsonConverter() },
    };

    /// <summary>Версия схемы состояния.</summary>
    [JsonRequired]
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Звёзды сцены.</summary>
    [JsonRequired]
    public List<StarLightSource>? Stars { get; set; } = new();

    /// <summary>Отражающие тела (планеты, луны, кольца).</summary>
    [JsonRequired]
    public List<ReflectedLightSource>? Reflectors { get; set; } = new();

    /// <summary>Локальные источники (станции, корабли, двигатели, эмиссия).</summary>
    [JsonRequired]
    public List<LocalLightSource>? LocalLights { get; set; } = new();

    /// <summary>Окклюдеры для затмений.</summary>
    [JsonRequired]
    public List<LightOccluder>? Occluders { get; set; } = new();

    /// <summary>JSON профиля атмосферы в формате <see cref="DarkSpace.Core.Atmosphere.AtmosphereJson"/> (или <see langword="null"/> — вакуум).</summary>
    public string? AtmosphereProfileJson { get; set; }

    /// <summary>Высота точки наблюдения над опорным уровнем атмосферы, км.</summary>
    [JsonRequired]
    public double SurfaceAltitudeKm { get; set; }

    /// <summary>Базовый ambient-цвет сцены (линейный RGB).</summary>
    [JsonRequired]
    public LightingRgb AmbientBaseColor { get; set; } = LightingContext.DeepSpaceAmbient;

    /// <summary>Настройки расчёта освещения.</summary>
    [JsonRequired]
    public LightingSettings? Settings { get; set; } = LightingSettings.Default;

    /// <summary>Создаёт состояние из контекста сцены (контекст предварительно нормализуется).</summary>
    /// <param name="context">Сцена освещения.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="context"/> равен <see langword="null"/>.</exception>
    public static LightingSaveState FromContext(LightingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        LightingContext clamped = context.Clamped();
        var state = new LightingSaveState
        {
            SchemaVersion = CurrentSchemaVersion,
            Stars = new List<StarLightSource>(clamped.Stars),
            Reflectors = new List<ReflectedLightSource>(clamped.Reflectors),
            LocalLights = new List<LocalLightSource>(clamped.LocalLights),
            Occluders = new List<LightOccluder>(clamped.Occluders),
            AtmosphereProfileJson = clamped.Atmosphere is null ? null : AtmosphereJson.ProfileToJson(clamped.Atmosphere),
            SurfaceAltitudeKm = clamped.SurfaceAltitudeKm,
            AmbientBaseColor = clamped.AmbientBaseColor,
            Settings = clamped.Settings,
        };
        // Повторная мягкая нормализация гарантирует, что состояние сериализуемо (лимиты списков, радиусы и т. д.).
        return state.Clamped();
    }

    /// <summary>Проверяет состояние и восстанавливает из него контекст сцены.</summary>
    /// <returns>Нормализованный контекст освещения.</returns>
    /// <exception cref="InvalidDataException">Если состояние повреждено или не прошло проверку.</exception>
    public LightingContext ToContext()
    {
        Validate();
        AtmosphereProfile? atmosphere = null;
        if (!string.IsNullOrWhiteSpace(AtmosphereProfileJson))
        {
            try
            {
                atmosphere = AtmosphereJson.ProfileFromJson(AtmosphereProfileJson!);
            }
            catch (InvalidDataException ex)
            {
                throw new InvalidDataException("Повреждённый профиль атмосферы в состоянии освещения.", ex);
            }
        }

        var context = new LightingContext
        {
            Stars = Stars!.ToArray(),
            Reflectors = Reflectors!.ToArray(),
            LocalLights = LocalLights!.ToArray(),
            Occluders = Occluders!.ToArray(),
            Atmosphere = atmosphere,
            SurfaceAltitudeKm = SurfaceAltitudeKm,
            AmbientBaseColor = AmbientBaseColor,
            Settings = Settings!,
        };
        return context.Clamped();
    }

    /// <summary>
    /// Мягко нормализует состояние: отбрасывает <see langword="null"/>-элементы, клампит числа,
    /// чинит неизвестные перечисления и лимиты списков; битый профиль атмосферы сбрасывается в вакуум.
    /// </summary>
    public LightingSaveState Clamped()
    {
        var result = new LightingSaveState
        {
            SchemaVersion = CurrentSchemaVersion,
            Stars = ClampStars(Stars),
            Reflectors = ClampReflectors(Reflectors),
            LocalLights = ClampLocalLights(LocalLights),
            Occluders = ClampOccluders(Occluders),
            AtmosphereProfileJson = ClampAtmosphere(AtmosphereProfileJson),
            SurfaceAltitudeKm = LightingMath.ClampFinite(SurfaceAltitudeKm, 0.0, 1.0e6, 0.0),
            AmbientBaseColor = ClampColor(AmbientBaseColor),
            Settings = (Settings ?? LightingSettings.Default).Clamped(),
        };
        return result;
    }

    /// <summary>Сериализует состояние в детерминированный JSON (camelCase).</summary>
    /// <param name="state">Состояние освещения.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static string ToJson(LightingSaveState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        state.Validate();
        return JsonSerializer.Serialize(state, JsonOptions);
    }

    /// <summary>Сериализует это состояние в детерминированный JSON (camelCase).</summary>
    public string ToJson() => ToJson(this);

    /// <summary>Разбирает JSON и строго проверяет состояние.</summary>
    /// <param name="json">JSON, созданный <see cref="ToJson(LightingSaveState)"/>.</param>
    /// <returns>Валидное состояние освещения.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст, повреждён или содержит недопустимые поля.</exception>
    public static LightingSaveState FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустой JSON состояния освещения.");
        }

        LightingSaveState? state;
        try
        {
            state = JsonSerializer.Deserialize<LightingSaveState>(json, JsonOptions);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Повреждённый JSON состояния освещения.", ex);
        }
        catch (NotSupportedException ex)
        {
            throw new InvalidDataException("Неподдерживаемая структура JSON состояния освещения.", ex);
        }

        if (state is null)
        {
            throw new InvalidDataException("JSON не содержит состояния освещения.");
        }

        state.Validate();
        return state;
    }

    private void Validate()
    {
        if (SchemaVersion != CurrentSchemaVersion)
        {
            throw new InvalidDataException($"Неподдерживаемая версия схемы состояния освещения: {SchemaVersion}.");
        }

        if (Stars is null || Reflectors is null || LocalLights is null || Occluders is null || Settings is null)
        {
            throw new InvalidDataException("В состоянии освещения отсутствуют обязательные списки или настройки.");
        }

        if (Stars.Count > MaxStars || Reflectors.Count > MaxReflectors
            || LocalLights.Count > MaxLocalLights || Occluders.Count > MaxOccluders)
        {
            throw new InvalidDataException("Превышен лимит числа элементов сцены освещения.");
        }

        for (int i = 0; i < Stars.Count; i++)
        {
            ValidateStar(Stars[i], i);
        }

        for (int i = 0; i < Reflectors.Count; i++)
        {
            ValidateReflector(Reflectors[i], i);
        }

        for (int i = 0; i < LocalLights.Count; i++)
        {
            ValidateLocalLight(LocalLights[i], i);
        }

        for (int i = 0; i < Occluders.Count; i++)
        {
            ValidateOccluder(Occluders[i], i);
        }

        if (!double.IsFinite(SurfaceAltitudeKm) || SurfaceAltitudeKm < 0.0 || SurfaceAltitudeKm > 1.0e6)
        {
            throw new InvalidDataException("Высота наблюдения вне допустимого диапазона.");
        }

        RequireColor(AmbientBaseColor, 0.0, 10.0, "AmbientBaseColor");
        RequireRange(Settings.TwilightWidthDegrees, LightingSettings.MinTwilightWidthDegrees, LightingSettings.MaxTwilightWidthDegrees, "TwilightWidthDegrees");
        RequireRange(Settings.NightAmbientScale01, 0.0, 10.0, "NightAmbientScale01");
        RequireRange(Settings.ExposureBiasEv, -30.0, 30.0, "ExposureBiasEv");
        if (Settings.MaxContributions < 1 || Settings.MaxContributions > LightingSettings.MaxContributionsLimit)
        {
            throw new InvalidDataException("MaxContributions вне допустимого диапазона.");
        }

        if (!string.IsNullOrWhiteSpace(AtmosphereProfileJson))
        {
            try
            {
                _ = AtmosphereJson.ProfileFromJson(AtmosphereProfileJson!);
            }
            catch (InvalidDataException ex)
            {
                throw new InvalidDataException("Повреждённый профиль атмосферы в состоянии освещения.", ex);
            }
        }
    }

    private static void ValidateStar(StarLightSource? star, int index)
    {
        if (star is null)
        {
            throw new InvalidDataException($"Звезда #{index} отсутствует.");
        }

        RequireName(star.Name, $"Stars[{index}].Name");
        RequireVector(star.PositionAu, $"Stars[{index}].PositionAu");
        StarLightProfile? profile = star.Profile;
        if (profile is null)
        {
            throw new InvalidDataException($"Звезда #{index} не имеет профиля.");
        }

        if (!Enum.IsDefined(typeof(SpectralClass), profile.SpectralClass))
        {
            throw new InvalidDataException($"Звезда #{index}: неизвестный спектральный класс.");
        }

        if (!Enum.IsDefined(typeof(StellarLuminosityClass), profile.LuminosityClass))
        {
            throw new InvalidDataException($"Звезда #{index}: неизвестный класс светимости.");
        }

        RequireRange(profile.SurfaceTemperatureK, StarLightProfile.MinTemperatureK, StarLightProfile.MaxTemperatureK, $"Stars[{index}].SurfaceTemperatureK");
        RequireRange(profile.RadiusSolar, 0.0, StarLightProfile.MaxRadiusSolar, $"Stars[{index}].RadiusSolar");
        RequireRange(profile.LuminosityScale, 0.0, 1.0e6, $"Stars[{index}].LuminosityScale");
        RequireRange(profile.LimbDarkeningCoefficient, 0.0, 1.0, $"Stars[{index}].LimbDarkeningCoefficient");
        StellarActivityProfile activity = profile.Activity;
        RequireRange(activity.FlickerAmplitude01, 0.0, StellarActivityProfile.MaxAmplitude01, $"Stars[{index}].Activity.FlickerAmplitude01");
        RequireRange(activity.FlickerPeriodSeconds, 0.0, 1.0e12, $"Stars[{index}].Activity.FlickerPeriodSeconds");
        RequireRange(activity.FlickerPhase01, 0.0, 1.0, $"Stars[{index}].Activity.FlickerPhase01");
        RequireRange(activity.FlareAmplitude01, 0.0, StellarActivityProfile.MaxAmplitude01, $"Stars[{index}].Activity.FlareAmplitude01");
        RequireRange(activity.FlarePeriodSeconds, 0.0, 1.0e12, $"Stars[{index}].Activity.FlarePeriodSeconds");
        RequireRange(activity.FlarePhase01, 0.0, 1.0, $"Stars[{index}].Activity.FlarePhase01");
        RequireRange(activity.FlareDuty01, 0.0, 1.0, $"Stars[{index}].Activity.FlareDuty01");
        if (!double.IsFinite(profile.LuminositySolar))
        {
            throw new InvalidDataException($"Звезда #{index}: нефинитная светимость.");
        }
    }

    private static void ValidateReflector(ReflectedLightSource? body, int index)
    {
        if (body is null)
        {
            throw new InvalidDataException($"Отражающее тело #{index} отсутствует.");
        }

        RequireName(body.Name, $"Reflectors[{index}].Name");
        RequireVector(body.PositionAu, $"Reflectors[{index}].PositionAu");
        RequireRange(body.RadiusAu, 1.0e-12, ReflectedLightSource.MaxRadiusAu, $"Reflectors[{index}].RadiusAu");
        RequireRange(body.Albedo, 0.0, ReflectedLightSource.MaxAlbedo, $"Reflectors[{index}].Albedo");
        RequireRange(body.RingOpacity01, 0.0, 1.0, $"Reflectors[{index}].RingOpacity01");
        if (body.IsRing)
        {
            RequireRange(body.RingInnerRadiusAu, 0.0, ReflectedLightSource.MaxRadiusAu, $"Reflectors[{index}].RingInnerRadiusAu");
            RequireRange(body.RingOuterRadiusAu, 0.0, ReflectedLightSource.MaxRadiusAu, $"Reflectors[{index}].RingOuterRadiusAu");
            if (!(body.RingOuterRadiusAu > body.RingInnerRadiusAu))
            {
                throw new InvalidDataException($"Кольцо #{index}: внешний радиус должен быть больше внутреннего.");
            }
        }
    }

    private static void ValidateLocalLight(LocalLightSource? light, int index)
    {
        if (light is null)
        {
            throw new InvalidDataException($"Локальный источник #{index} отсутствует.");
        }

        RequireName(light.Name, $"LocalLights[{index}].Name");
        if (!Enum.IsDefined(typeof(LocalLightKind), light.Kind))
        {
            throw new InvalidDataException($"Локальный источник #{index}: неизвестный тип.");
        }

        RequireVector(light.PositionAu, $"LocalLights[{index}].PositionAu");
        RequireRange(light.LuminousIntensityCandela, 0.0, LocalLightSource.MaxLuminousIntensityCandela, $"LocalLights[{index}].LuminousIntensityCandela");
        RequireColor(light.Color, 0.0, 100.0, $"LocalLights[{index}].Color");
        RequireRange(light.RangeAu, 0.0, 1.0e9, $"LocalLights[{index}].RangeAu");
    }

    private static void ValidateOccluder(LightOccluder? occluder, int index)
    {
        if (occluder is null)
        {
            throw new InvalidDataException($"Окклюдер #{index} отсутствует.");
        }

        RequireName(occluder.Name, $"Occluders[{index}].Name");
        RequireVector(occluder.PositionAu, $"Occluders[{index}].PositionAu");
        RequireRange(occluder.RadiusAu, 1.0e-12, LightOccluder.MaxRadiusAu, $"Occluders[{index}].RadiusAu");
        RequireRange(occluder.Transparency01, 0.0, 1.0, $"Occluders[{index}].Transparency01");
    }

    private static List<StarLightSource> ClampStars(List<StarLightSource>? source)
    {
        var result = new List<StarLightSource>();
        if (source is null)
        {
            return result;
        }

        int count = Math.Min(source.Count, MaxStars);
        for (int i = 0; i < count; i++)
        {
            StarLightSource? item = source[i];
            if (item is not null)
            {
                result.Add(item.Clamped());
            }
        }

        return result;
    }

    private static List<ReflectedLightSource> ClampReflectors(List<ReflectedLightSource>? source)
    {
        var result = new List<ReflectedLightSource>();
        if (source is null)
        {
            return result;
        }

        int count = Math.Min(source.Count, MaxReflectors);
        for (int i = 0; i < count; i++)
        {
            ReflectedLightSource? item = source[i];
            if (item is not null)
            {
                ReflectedLightSource clamped = item.Clamped();
                if (clamped.RadiusAu > 0.0 && (!clamped.IsRing || clamped.RingOuterRadiusAu > clamped.RingInnerRadiusAu))
                {
                    result.Add(clamped);
                }
            }
        }

        return result;
    }

    private static List<LocalLightSource> ClampLocalLights(List<LocalLightSource>? source)
    {
        var result = new List<LocalLightSource>();
        if (source is null)
        {
            return result;
        }

        int count = Math.Min(source.Count, MaxLocalLights);
        for (int i = 0; i < count; i++)
        {
            LocalLightSource? item = source[i];
            if (item is not null)
            {
                result.Add(item.Clamped());
            }
        }

        return result;
    }

    private static List<LightOccluder> ClampOccluders(List<LightOccluder>? source)
    {
        var result = new List<LightOccluder>();
        if (source is null)
        {
            return result;
        }

        int count = Math.Min(source.Count, MaxOccluders);
        for (int i = 0; i < count; i++)
        {
            LightOccluder? item = source[i];
            if (item is not null)
            {
                LightOccluder clamped = item.Clamped();
                if (clamped.RadiusAu > 0.0)
                {
                    result.Add(clamped);
                }
            }
        }

        return result;
    }

    private static string? ClampAtmosphere(string? atmosphereJson)
    {
        if (string.IsNullOrWhiteSpace(atmosphereJson))
        {
            return null;
        }

        try
        {
            AtmosphereProfile profile = AtmosphereJson.ProfileFromJson(atmosphereJson).Clamped();
            return AtmosphereJson.ProfileToJson(profile);
        }
        catch (InvalidDataException)
        {
            return null;
        }
    }

    private static LightingRgb ClampColor(LightingRgb color)
    {
        LightingRgb safe = color.Sanitized();
        return new LightingRgb(
            LightingMath.ClampFinite(safe.R, 0.0, 10.0, 0.0),
            LightingMath.ClampFinite(safe.G, 0.0, 10.0, 0.0),
            LightingMath.ClampFinite(safe.B, 0.0, 10.0, 0.0));
    }

    private static void RequireName(string? name, string field)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > MaxNameLength)
        {
            throw new InvalidDataException($"Некорректное имя поля {field}.");
        }
    }

    private static void RequireVector(Vector3D value, string field)
    {
        if (!double.IsFinite(value.X) || !double.IsFinite(value.Y) || !double.IsFinite(value.Z))
        {
            throw new InvalidDataException($"Нефинитные координаты поля {field}.");
        }
    }

    private static void RequireRange(double value, double min, double max, string field)
    {
        if (!double.IsFinite(value) || value < min || value > max)
        {
            throw new InvalidDataException($"Поле {field} вне допустимого диапазона.");
        }
    }

    private static void RequireColor(LightingRgb color, double min, double max, string field)
    {
        RequireRange(color.R, min, max, field + ".R");
        RequireRange(color.G, min, max, field + ".G");
        RequireRange(color.B, min, max, field + ".B");
    }

    /// <summary>Компактная строгая сериализация вектора: ровно поля x, y, z (без вычисляемой длины).</summary>
    private sealed class Vector3DJsonConverter : JsonConverter<Vector3D>
    {
        public override Vector3D Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType != JsonTokenType.StartObject)
            {
                throw new JsonException("Ожидался объект вектора.");
            }

            double x = 0.0;
            double y = 0.0;
            double z = 0.0;
            bool hasX = false;
            bool hasY = false;
            bool hasZ = false;
            while (reader.Read())
            {
                if (reader.TokenType == JsonTokenType.EndObject)
                {
                    break;
                }

                if (reader.TokenType != JsonTokenType.PropertyName)
                {
                    throw new JsonException("Ожидалось имя свойства вектора.");
                }

                string? name = reader.GetString();
                if (!reader.Read())
                {
                    throw new JsonException("Неожиданный конец объекта вектора.");
                }

                if (reader.TokenType != JsonTokenType.Number)
                {
                    throw new JsonException("Компонента вектора должна быть числом.");
                }

                double value = reader.GetDouble();
                switch (name?.ToLowerInvariant())
                {
                    case "x":
                        x = value;
                        hasX = true;
                        break;
                    case "y":
                        y = value;
                        hasY = true;
                        break;
                    case "z":
                        z = value;
                        hasZ = true;
                        break;
                    default:
                        throw new JsonException($"Неизвестное свойство вектора: {name}.");
                }
            }

            if (!hasX || !hasY || !hasZ)
            {
                throw new JsonException("Вектор должен содержать компоненты x, y и z.");
            }

            return new Vector3D(x, y, z);
        }

        public override void Write(Utf8JsonWriter writer, Vector3D value, JsonSerializerOptions options)
        {
            writer.WriteStartObject();
            writer.WriteNumber("x", value.X);
            writer.WriteNumber("y", value.Y);
            writer.WriteNumber("z", value.Z);
            writer.WriteEndObject();
        }
    }

    /// <summary>Компактная строгая сериализация линейного цвета: ровно поля r, g, b.</summary>
    private sealed class LightingRgbJsonConverter : JsonConverter<LightingRgb>
    {
        public override LightingRgb Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType != JsonTokenType.StartObject)
            {
                throw new JsonException("Ожидался объект цвета.");
            }

            double r = 0.0;
            double g = 0.0;
            double b = 0.0;
            bool hasR = false;
            bool hasG = false;
            bool hasB = false;
            while (reader.Read())
            {
                if (reader.TokenType == JsonTokenType.EndObject)
                {
                    break;
                }

                if (reader.TokenType != JsonTokenType.PropertyName)
                {
                    throw new JsonException("Ожидалось имя свойства цвета.");
                }

                string? name = reader.GetString();
                if (!reader.Read())
                {
                    throw new JsonException("Неожиданный конец объекта цвета.");
                }

                if (reader.TokenType != JsonTokenType.Number)
                {
                    throw new JsonException("Компонента цвета должна быть числом.");
                }

                double value = reader.GetDouble();
                switch (name?.ToLowerInvariant())
                {
                    case "r":
                        r = value;
                        hasR = true;
                        break;
                    case "g":
                        g = value;
                        hasG = true;
                        break;
                    case "b":
                        b = value;
                        hasB = true;
                        break;
                    default:
                        throw new JsonException($"Неизвестное свойство цвета: {name}.");
                }
            }

            if (!hasR || !hasG || !hasB)
            {
                throw new JsonException("Цвет должен содержать компоненты r, g и b.");
            }

            return new LightingRgb(r, g, b);
        }

        public override void Write(Utf8JsonWriter writer, LightingRgb value, JsonSerializerOptions options)
        {
            writer.WriteStartObject();
            writer.WriteNumber("r", value.R);
            writer.WriteNumber("g", value.G);
            writer.WriteNumber("b", value.B);
            writer.WriteEndObject();
        }
    }
}
