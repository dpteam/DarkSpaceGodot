using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Newtonsoft.Json;

namespace DarkSpace.Core.Seamless;

/// <summary>Уровень качества/производительности бесшовного мира (только числовой профиль, не UI).</summary>
public enum SeamlessQualityLevel
{
    /// <summary>Слабое железо: минимальные дистанции, бюджеты и скорость генерации.</summary>
    LowSpec = 0,

    /// <summary>Низкий профиль.</summary>
    Low = 1,

    /// <summary>Средний профиль.</summary>
    Medium = 2,

    /// <summary>Высокий профиль.</summary>
    High = 3,

    /// <summary>Максимальный профиль.</summary>
    Ultra = 4,
}

/// <summary>
/// Профиль качества бесшовного мира: именованный набор числовых параметров и бюджетов стриминга.
/// </summary>
/// <remarks>
/// <para>
/// Профиль не является UI-настройкой: он лишь хранит и нормализует числа, которые UI/сеть могут
/// выбрать или сериализовать. Все значения клампятся в <see cref="Clamped"/> и
/// <see cref="ToBudget"/>. JSON round-trip детерминирован (<see cref="ToJson"/> / <see cref="FromJson"/>):
/// фиксированный порядок полей, инвариантная культура, без <c>TypeNameHandling</c>.
/// </para>
/// <para>
/// <see cref="FromJson"/> отклоняет структурно битые данные (невалидный JSON, null, отсутствующие поля,
/// неизвестная версия схемы или уровень, неконечные числа) через <see cref="InvalidDataException"/>;
/// корректные, но выходящие за диапазоны числа приводятся к допустимым пределам.
/// </para>
/// </remarks>
public sealed record SeamlessQualityProfile
{
    /// <summary>Текущая версия схемы JSON.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Минимальный масштаб детализации/дистанций.</summary>
    public const double MinScale = 0.25;

    /// <summary>Максимальный масштаб детализации/дистанций.</summary>
    public const double MaxScale = 4.0;

    /// <summary>Минимальное число одновременных задач генерации.</summary>
    public const int MinConcurrentGenerationsCap = 1;

    /// <summary>Максимальное число одновременных задач генерации.</summary>
    public const int MaxConcurrentGenerationsCap = 8;

    private static readonly JsonSerializerSettings SerializerSettings = new()
    {
        Formatting = Formatting.None,
        Culture = CultureInfo.InvariantCulture,
        TypeNameHandling = TypeNameHandling.None,
        NullValueHandling = NullValueHandling.Include,
        MissingMemberHandling = MissingMemberHandling.Ignore,
        DateParseHandling = DateParseHandling.None,
        FloatParseHandling = FloatParseHandling.Double,
    };

    /// <summary>Версия схемы профиля.</summary>
    public int SchemaVersion { get; init; } = CurrentSchemaVersion;

    /// <summary>Уровень качества.</summary>
    public SeamlessQualityLevel Level { get; init; } = SeamlessQualityLevel.Medium;

    /// <summary>Масштаб дистанций LOD (больше — детальнее вдаль).</summary>
    public double LodDetailScale { get; init; } = 1.0;

    /// <summary>Масштаб дальности отрисовки/стриминга.</summary>
    public double DrawDistanceScale { get; init; } = 1.0;

    /// <summary>Множитель скорости генерации.</summary>
    public double GenerationSpeedMultiplier { get; init; } = 1.0;

    /// <summary>Множитель дальности полос LOD террейна (Land LOD).</summary>
    public double TerrainLodBias { get; init; } = 1.0;

    /// <summary>Максимум объектов, генерируемых за кадр.</summary>
    public int MaxObjectsPerFrame { get; init; } = 4;

    /// <summary>Максимум чанков, генерируемых за кадр.</summary>
    public int MaxChunksPerFrame { get; init; } = 6;

    /// <summary>Максимум треугольников, генерируемых за кадр.</summary>
    public int MaxTrianglesPerFrame { get; init; } = 16_000;

    /// <summary>Максимум памяти (байт), генерируемой за кадр.</summary>
    public long MaxMemoryBytesPerFrame { get; init; } = 8L * 1024L * 1024L;

    /// <summary>Максимум резидентных объектов в кеше.</summary>
    public int MaxCachedObjects { get; init; } = 128;

    /// <summary>Максимум резидентных чанков в кеше.</summary>
    public int MaxCachedChunks { get; init; } = 128;

    /// <summary>Максимум резидентных треугольников в кеше.</summary>
    public int MaxCachedTriangles { get; init; } = 320_000;

    /// <summary>Максимум памяти кеша (байт).</summary>
    public long MaxCachedMemoryBytes { get; init; } = 128L * 1024L * 1024L;

    /// <summary>Максимум одновременных задач генерации [1, 8].</summary>
    public int MaxConcurrentGenerations { get; init; } = 2;

    /// <summary>Возвращает профиль-пресет для уровня качества.</summary>
    /// <param name="level">Уровень качества.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если уровень неизвестен.</exception>
    public static SeamlessQualityProfile ForLevel(SeamlessQualityLevel level) => level switch
    {
        SeamlessQualityLevel.LowSpec => new SeamlessQualityProfile
        {
            Level = level,
            LodDetailScale = 0.5,
            DrawDistanceScale = 0.5,
            GenerationSpeedMultiplier = 0.5,
            TerrainLodBias = 0.5,
            MaxObjectsPerFrame = 2,
            MaxChunksPerFrame = 2,
            MaxTrianglesPerFrame = 4_000,
            MaxMemoryBytesPerFrame = 2L * 1024L * 1024L,
            MaxCachedObjects = 32,
            MaxCachedChunks = 32,
            MaxCachedTriangles = 80_000,
            MaxCachedMemoryBytes = 32L * 1024L * 1024L,
            MaxConcurrentGenerations = 1,
        },
        SeamlessQualityLevel.Low => new SeamlessQualityProfile
        {
            Level = level,
            LodDetailScale = 0.7,
            DrawDistanceScale = 0.7,
            GenerationSpeedMultiplier = 0.75,
            TerrainLodBias = 0.75,
            MaxObjectsPerFrame = 3,
            MaxChunksPerFrame = 4,
            MaxTrianglesPerFrame = 8_000,
            MaxMemoryBytesPerFrame = 4L * 1024L * 1024L,
            MaxCachedObjects = 64,
            MaxCachedChunks = 64,
            MaxCachedTriangles = 160_000,
            MaxCachedMemoryBytes = 64L * 1024L * 1024L,
            MaxConcurrentGenerations = 2,
        },
        SeamlessQualityLevel.Medium => new SeamlessQualityProfile
        {
            Level = level,
            LodDetailScale = 1.0,
            DrawDistanceScale = 1.0,
            GenerationSpeedMultiplier = 1.0,
            TerrainLodBias = 1.0,
            MaxObjectsPerFrame = 4,
            MaxChunksPerFrame = 6,
            MaxTrianglesPerFrame = 16_000,
            MaxMemoryBytesPerFrame = 8L * 1024L * 1024L,
            MaxCachedObjects = 128,
            MaxCachedChunks = 128,
            MaxCachedTriangles = 320_000,
            MaxCachedMemoryBytes = 128L * 1024L * 1024L,
            MaxConcurrentGenerations = 2,
        },
        SeamlessQualityLevel.High => new SeamlessQualityProfile
        {
            Level = level,
            LodDetailScale = 1.25,
            DrawDistanceScale = 1.25,
            GenerationSpeedMultiplier = 1.5,
            TerrainLodBias = 1.25,
            MaxObjectsPerFrame = 6,
            MaxChunksPerFrame = 8,
            MaxTrianglesPerFrame = 32_000,
            MaxMemoryBytesPerFrame = 16L * 1024L * 1024L,
            MaxCachedObjects = 256,
            MaxCachedChunks = 256,
            MaxCachedTriangles = 640_000,
            MaxCachedMemoryBytes = 256L * 1024L * 1024L,
            MaxConcurrentGenerations = 4,
        },
        SeamlessQualityLevel.Ultra => new SeamlessQualityProfile
        {
            Level = level,
            LodDetailScale = 1.5,
            DrawDistanceScale = 1.6,
            GenerationSpeedMultiplier = 2.0,
            TerrainLodBias = 1.5,
            MaxObjectsPerFrame = 8,
            MaxChunksPerFrame = 12,
            MaxTrianglesPerFrame = 64_000,
            MaxMemoryBytesPerFrame = 32L * 1024L * 1024L,
            MaxCachedObjects = 512,
            MaxCachedChunks = 512,
            MaxCachedTriangles = 1_280_000,
            MaxCachedMemoryBytes = 512L * 1024L * 1024L,
            MaxConcurrentGenerations = 4,
        },
        _ => throw new ArgumentOutOfRangeException(nameof(level), level, "Неизвестный уровень качества."),
    };

    /// <summary>Все пять профилей-пресетов в порядке уровней LowSpec…Ultra.</summary>
    public static IReadOnlyList<SeamlessQualityProfile> AllPresets { get; } = new[]
    {
        ForLevel(SeamlessQualityLevel.LowSpec),
        ForLevel(SeamlessQualityLevel.Low),
        ForLevel(SeamlessQualityLevel.Medium),
        ForLevel(SeamlessQualityLevel.High),
        ForLevel(SeamlessQualityLevel.Ultra),
    };

    /// <summary>Возвращает профиль с приведёнными к допустимым диапазонам значениями.</summary>
    public SeamlessQualityProfile Clamped()
    {
        SeamlessStreamingBudget budget = ToBudget();
        SeamlessQualityLevel level = Enum.IsDefined(typeof(SeamlessQualityLevel), Level)
            ? Level
            : SeamlessQualityLevel.LowSpec;
        return new SeamlessQualityProfile
        {
            SchemaVersion = CurrentSchemaVersion,
            Level = level,
            LodDetailScale = budget.LodDetailScale,
            DrawDistanceScale = SeamlessStreamingBudget.ClampDouble(DrawDistanceScale, MinScale, MaxScale, 1.0),
            GenerationSpeedMultiplier = budget.GenerationSpeedMultiplier,
            TerrainLodBias = SeamlessStreamingBudget.ClampDouble(TerrainLodBias, MinScale, MaxScale, 1.0),
            MaxObjectsPerFrame = budget.MaxObjectsPerFrame,
            MaxChunksPerFrame = budget.MaxChunksPerFrame,
            MaxTrianglesPerFrame = budget.MaxTrianglesPerFrame,
            MaxMemoryBytesPerFrame = budget.MaxMemoryBytesPerFrame,
            MaxCachedObjects = budget.MaxCachedObjects,
            MaxCachedChunks = budget.MaxCachedChunks,
            MaxCachedTriangles = budget.MaxCachedTriangles,
            MaxCachedMemoryBytes = budget.MaxCachedMemoryBytes,
            MaxConcurrentGenerations = Math.Clamp(
                MaxConcurrentGenerations,
                MinConcurrentGenerationsCap,
                MaxConcurrentGenerationsCap),
        };
    }

    /// <summary>Преобразует профиль в бюджет стриминга (с клампом значений).</summary>
    public SeamlessStreamingBudget ToBudget()
    {
        return new SeamlessStreamingBudget
        {
            MaxObjectsPerFrame = MaxObjectsPerFrame,
            MaxChunksPerFrame = MaxChunksPerFrame,
            MaxTrianglesPerFrame = MaxTrianglesPerFrame,
            MaxMemoryBytesPerFrame = MaxMemoryBytesPerFrame,
            MaxCachedObjects = MaxCachedObjects,
            MaxCachedChunks = MaxCachedChunks,
            MaxCachedTriangles = MaxCachedTriangles,
            MaxCachedMemoryBytes = MaxCachedMemoryBytes,
            GenerationSpeedMultiplier = GenerationSpeedMultiplier,
            LodDetailScale = LodDetailScale,
        }.Clamped();
    }

    /// <summary>Сериализует нормализованный профиль в детерминированный JSON.</summary>
    public string ToJson()
        => JsonConvert.SerializeObject(Clamped(), SerializerSettings);

    /// <summary>Разбирает профиль из JSON с проверкой структуры и клампом чисел.</summary>
    /// <param name="json">JSON-строка профиля.</param>
    /// <returns>Нормализованный профиль.</returns>
    /// <exception cref="InvalidDataException">JSON пуст, битый, неполный или содержит недопустимые значения.</exception>
    public static SeamlessQualityProfile FromJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("JSON профиля качества пуст.");
        }

        ProfileDto? dto;
        try
        {
            dto = JsonConvert.DeserializeObject<ProfileDto>(json, SerializerSettings);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException("Не удалось разобрать JSON профиля качества.", exception);
        }
        catch (Exception exception) when (exception is ArgumentException or OverflowException or FormatException or InvalidCastException)
        {
            throw new InvalidDataException("Некорректные данные JSON профиля качества.", exception);
        }

        if (dto is null)
        {
            throw new InvalidDataException("JSON профиля качества не содержит объекта.");
        }

        if (dto.SchemaVersion is not int schemaVersion || schemaVersion != CurrentSchemaVersion)
        {
            throw new InvalidDataException($"Неподдерживаемая версия схемы профиля качества: {dto.SchemaVersion}.");
        }

        if (dto.Level is not int levelValue || !Enum.IsDefined(typeof(SeamlessQualityLevel), levelValue))
        {
            throw new InvalidDataException($"Неизвестный уровень качества: {dto.Level}.");
        }

        double lodDetailScale = RequireFinite(dto.LodDetailScale, nameof(LodDetailScale));
        double drawDistanceScale = RequireFinite(dto.DrawDistanceScale, nameof(DrawDistanceScale));
        double generationSpeed = RequireFinite(dto.GenerationSpeedMultiplier, nameof(GenerationSpeedMultiplier));
        double terrainLodBias = RequireFinite(dto.TerrainLodBias, nameof(TerrainLodBias));
        int maxObjects = RequireInt(dto.MaxObjectsPerFrame, nameof(MaxObjectsPerFrame));
        int maxChunks = RequireInt(dto.MaxChunksPerFrame, nameof(MaxChunksPerFrame));
        int maxTriangles = RequireInt(dto.MaxTrianglesPerFrame, nameof(MaxTrianglesPerFrame));
        long maxMemory = RequireLong(dto.MaxMemoryBytesPerFrame, nameof(MaxMemoryBytesPerFrame));
        int maxCachedObjects = RequireInt(dto.MaxCachedObjects, nameof(MaxCachedObjects));
        int maxCachedChunks = RequireInt(dto.MaxCachedChunks, nameof(MaxCachedChunks));
        int maxCachedTriangles = RequireInt(dto.MaxCachedTriangles, nameof(MaxCachedTriangles));
        long maxCachedMemory = RequireLong(dto.MaxCachedMemoryBytes, nameof(MaxCachedMemoryBytes));
        int maxConcurrent = RequireInt(dto.MaxConcurrentGenerations, nameof(MaxConcurrentGenerations));

        return new SeamlessQualityProfile
        {
            SchemaVersion = schemaVersion,
            Level = (SeamlessQualityLevel)levelValue,
            LodDetailScale = lodDetailScale,
            DrawDistanceScale = drawDistanceScale,
            GenerationSpeedMultiplier = generationSpeed,
            TerrainLodBias = terrainLodBias,
            MaxObjectsPerFrame = maxObjects,
            MaxChunksPerFrame = maxChunks,
            MaxTrianglesPerFrame = maxTriangles,
            MaxMemoryBytesPerFrame = maxMemory,
            MaxCachedObjects = maxCachedObjects,
            MaxCachedChunks = maxCachedChunks,
            MaxCachedTriangles = maxCachedTriangles,
            MaxCachedMemoryBytes = maxCachedMemory,
            MaxConcurrentGenerations = maxConcurrent,
        }.Clamped();
    }

    /// <summary>Пытается разобрать профиль из JSON, не выбрасывая исключений.</summary>
    /// <param name="json">JSON-строка или <see langword="null"/>.</param>
    /// <param name="profile">Разобранный профиль при успехе, иначе <see langword="null"/>.</param>
    public static bool TryFromJson(string? json, out SeamlessQualityProfile? profile)
    {
        try
        {
            profile = FromJson(json!);
            return true;
        }
        catch (InvalidDataException)
        {
            profile = null;
            return false;
        }
    }

    private static double RequireFinite(double? value, string field)
    {
        if (value is not double number || !double.IsFinite(number))
        {
            throw new InvalidDataException($"Поле '{field}' отсутствует или содержит неконечное число.");
        }

        return number;
    }

    private static int RequireInt(int? value, string field)
        => value ?? throw new InvalidDataException($"Поле '{field}' отсутствует.");

    private static long RequireLong(long? value, string field)
        => value ?? throw new InvalidDataException($"Поле '{field}' отсутствует.");

    private sealed class ProfileDto
    {
        [JsonProperty("SchemaVersion", Required = Required.Always)]
        public int? SchemaVersion { get; set; }

        [JsonProperty("Level", Required = Required.Always)]
        public int? Level { get; set; }

        [JsonProperty("LodDetailScale", Required = Required.Always)]
        public double? LodDetailScale { get; set; }

        [JsonProperty("DrawDistanceScale", Required = Required.Always)]
        public double? DrawDistanceScale { get; set; }

        [JsonProperty("GenerationSpeedMultiplier", Required = Required.Always)]
        public double? GenerationSpeedMultiplier { get; set; }

        [JsonProperty("TerrainLodBias", Required = Required.Always)]
        public double? TerrainLodBias { get; set; }

        [JsonProperty("MaxObjectsPerFrame", Required = Required.Always)]
        public int? MaxObjectsPerFrame { get; set; }

        [JsonProperty("MaxChunksPerFrame", Required = Required.Always)]
        public int? MaxChunksPerFrame { get; set; }

        [JsonProperty("MaxTrianglesPerFrame", Required = Required.Always)]
        public int? MaxTrianglesPerFrame { get; set; }

        [JsonProperty("MaxMemoryBytesPerFrame", Required = Required.Always)]
        public long? MaxMemoryBytesPerFrame { get; set; }

        [JsonProperty("MaxCachedObjects", Required = Required.Always)]
        public int? MaxCachedObjects { get; set; }

        [JsonProperty("MaxCachedChunks", Required = Required.Always)]
        public int? MaxCachedChunks { get; set; }

        [JsonProperty("MaxCachedTriangles", Required = Required.Always)]
        public int? MaxCachedTriangles { get; set; }

        [JsonProperty("MaxCachedMemoryBytes", Required = Required.Always)]
        public long? MaxCachedMemoryBytes { get; set; }

        [JsonProperty("MaxConcurrentGenerations", Required = Required.Always)]
        public int? MaxConcurrentGenerations { get; set; }
    }
}
