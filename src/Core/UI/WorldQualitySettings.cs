using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DarkSpace.Core.UI;

/// <summary>
/// Пресет качества мира (аналог настроек качества генерации в SpaceEngine).
/// <see cref="Auto"/> выбирает <see cref="LowSpec"/> на слабых устройствах и <see cref="High"/> на остальных.
/// </summary>
public enum WorldQualityPreset
{
    /// <summary>Автовыбор по профилю устройства (<c>PlatformProfile.LowSpec</c>).</summary>
    Auto = 0,

    /// <summary>Минимум для слабых ПК и Anbernic H700 / Mali-G31 (LowSpec).</summary>
    LowSpec = 1,

    /// <summary>Низкое качество: слабые ПК и встроенная графика.</summary>
    Low = 2,

    /// <summary>Среднее качество: сбалансированный режим.</summary>
    Medium = 3,

    /// <summary>Высокое качество: обычный ПК (выбор <see cref="Auto"/> вне LowSpec).</summary>
    High = 4,

    /// <summary>Ультра: максимум детализации и бюджетов.</summary>
    Ultra = 5,
}

/// <summary>
/// Настройки качества бесшовного мира и процедурной генерации (скорость/бюджеты генерации и стриминга,
/// Land LOD, детализация объектов/атмосфер/террейна, лимиты активных объектов и чанков).
/// </summary>
/// <remarks>
/// Чистая модель без Godot: сериализуется вложенным свойством <c>worldQuality</c> в
/// <c>user://settings.json</c> (camelCase, инвариантная культура). Поле <see cref="Preset"/>
/// хранится в JSON под ключом <c>tier</c>, чтобы не путаться с пресетами громкости звука.
/// Все числовые поля — целые в фиксированных диапазонах; <see cref="Normalize"/> зажимает
/// выход за диапазон, чинит неизвестные enum/версию. Ручки применяет UI-слой, а рендер/симуляция
/// читают эффективные значения через <see cref="Resolve"/> (учитывая <c>PlatformProfile.LowSpec</c>)
/// или <see cref="WorldQualityPresets"/>.
/// </remarks>
public sealed class WorldQualitySettings
{
    /// <summary>Текущая версия схемы JSON.</summary>
    public const int CurrentVersion = 1;

    /// <summary>Минимальная скорость генерации, %.</summary>
    public const int MinGenerationSpeed = 50;

    /// <summary>Максимальная скорость генерации, %.</summary>
    public const int MaxGenerationSpeed = 200;

    /// <summary>Скорость генерации по умолчанию (High), %.</summary>
    public const int DefaultGenerationSpeed = 150;

    /// <summary>Минимальный базовый темп генерации, чанков/с.</summary>
    public const int MinGenerationRate = 1;

    /// <summary>Максимальный базовый темп генерации, чанков/с.</summary>
    public const int MaxGenerationRate = 32;

    /// <summary>Базовый темп генерации по умолчанию (High), чанков/с.</summary>
    public const int DefaultGenerationRate = 10;

    /// <summary>Минимальный бюджет стриминга, условных единиц на тик.</summary>
    public const int MinStreamingBudget = 8;

    /// <summary>Максимальный бюджет стриминга, условных единиц на тик.</summary>
    public const int MaxStreamingBudget = 256;

    /// <summary>Бюджет стриминга по умолчанию (High).</summary>
    public const int DefaultStreamingBudget = 96;

    /// <summary>Минимальный Land LOD (самый грубый рельеф).</summary>
    public const int MinLandLod = 0;

    /// <summary>Максимальный Land LOD (самый детальный рельеф).</summary>
    public const int MaxLandLod = 4;

    /// <summary>Land LOD по умолчанию (High).</summary>
    public const int DefaultLandLod = 3;

    /// <summary>Минимальная детализация объектов.</summary>
    public const int MinObjectDetail = 0;

    /// <summary>Максимальная детализация объектов.</summary>
    public const int MaxObjectDetail = 3;

    /// <summary>Детализация объектов по умолчанию (High).</summary>
    public const int DefaultObjectDetail = 3;

    /// <summary>Минимальная дальность отрисовки объектов, %.</summary>
    public const int MinObjectDistance = 25;

    /// <summary>Максимальная дальность отрисовки объектов, %.</summary>
    public const int MaxObjectDistance = 200;

    /// <summary>Дальность объектов по умолчанию (High), %.</summary>
    public const int DefaultObjectDistance = 150;

    /// <summary>Минимальное качество атмосферы.</summary>
    public const int MinAtmosphereQuality = 0;

    /// <summary>Максимальное качество атмосферы.</summary>
    public const int MaxAtmosphereQuality = 3;

    /// <summary>Качество атмосферы по умолчанию (High).</summary>
    public const int DefaultAtmosphereQuality = 2;

    /// <summary>Минимальная детализация террейна.</summary>
    public const int MinTerrainDetail = 0;

    /// <summary>Максимальная детализация террейна.</summary>
    public const int MaxTerrainDetail = 3;

    /// <summary>Детализация террейна по умолчанию (High).</summary>
    public const int DefaultTerrainDetail = 2;

    /// <summary>Минимальный лимит активных объектов мира.</summary>
    public const int MinMaxActiveObjects = 16;

    /// <summary>Максимальный лимит активных объектов мира.</summary>
    public const int MaxMaxActiveObjects = 2048;

    /// <summary>Лимит активных объектов по умолчанию (High).</summary>
    public const int DefaultMaxActiveObjects = 256;

    /// <summary>Минимальный лимит одновременно генерируемых чанков.</summary>
    public const int MinChunkBudget = 1;

    /// <summary>Максимальный лимит одновременно генерируемых чанков.</summary>
    public const int MaxChunkBudget = 32;

    /// <summary>Лимит чанков по умолчанию (High).</summary>
    public const int DefaultChunkBudget = 16;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
    };

    /// <summary>Версия схемы настроек качества мира (1 — текущая).</summary>
    public int Version { get; set; } = CurrentVersion;

    /// <summary>
    /// Выбранный пресет качества. В JSON хранится под ключом <c>tier</c> (число 0..5).
    /// </summary>
    [JsonPropertyName("tier")]
    public WorldQualityPreset Preset { get; set; } = WorldQualityPreset.Auto;

    /// <summary>Скорость/бюджет генерации, % (50..200). Множитель к темпу и бюджету стриминга.</summary>
    public int GenerationSpeed { get; set; } = DefaultGenerationSpeed;

    /// <summary>Базовый темп генерации, чанков/с (1..32).</summary>
    public int GenerationRate { get; set; } = DefaultGenerationRate;

    /// <summary>Бюджет стриминга на тик, условных единиц (8..256).</summary>
    public int StreamingBudget { get; set; } = DefaultStreamingBudget;

    /// <summary>Land LOD: детализация поверхности/рельефа (0..4).</summary>
    public int LandLod { get; set; } = DefaultLandLod;

    /// <summary>Детализация объектов (0..3).</summary>
    public int ObjectDetail { get; set; } = DefaultObjectDetail;

    /// <summary>Дальность отрисовки объектов, % (25..200).</summary>
    public int ObjectDistance { get; set; } = DefaultObjectDistance;

    /// <summary>Качество атмосферы (0..3): число шагов/слоёв расчёта.</summary>
    public int AtmosphereQuality { get; set; } = DefaultAtmosphereQuality;

    /// <summary>Детализация террейна (0..3): число октав/слоёв рельефа.</summary>
    public int TerrainDetail { get; set; } = DefaultTerrainDetail;

    /// <summary>Лимит активных объектов мира (16..2048).</summary>
    public int MaxActiveObjects { get; set; } = DefaultMaxActiveObjects;

    /// <summary>Лимит чанков в работе/очереди (1..32).</summary>
    public int ChunkBudget { get; set; } = DefaultChunkBudget;

    /// <summary>Множитель детализации рельефа: 0→0.25, 1→0.5, 2→1.0, 3→1.5, 4→2.0.</summary>
    [JsonIgnore]
    public double LandLodFactor => LandLod switch
    {
        0 => 0.25,
        1 => 0.5,
        2 => 1.0,
        3 => 1.5,
        _ => 2.0,
    };

    /// <summary>Множитель дальности объектов (0.25..2.0), то есть <see cref="ObjectDistance"/> / 100.</summary>
    [JsonIgnore]
    public double ObjectDistanceScale => Clamp(ObjectDistance, MinObjectDistance, MaxObjectDistance) / 100.0;

    /// <summary>Эффективный темп генерации, чанков/с: <c>GenerationRate × GenerationSpeed / 100</c>.</summary>
    [JsonIgnore]
    public double EffectiveGenerationRate =>
        Clamp(GenerationRate, MinGenerationRate, MaxGenerationRate)
        * (Clamp(GenerationSpeed, MinGenerationSpeed, MaxGenerationSpeed) / 100.0);

    /// <summary>Эффективный бюджет стриминга на тик: <c>StreamingBudget × GenerationSpeed / 100</c>.</summary>
    [JsonIgnore]
    public double EffectiveStreamingBudget =>
        Clamp(StreamingBudget, MinStreamingBudget, MaxStreamingBudget)
        * (Clamp(GenerationSpeed, MinGenerationSpeed, MaxGenerationSpeed) / 100.0);

    /// <summary>Рекомендуемое число октав террейна: <c>TerrainDetail + 2</c> (2..5).</summary>
    [JsonIgnore]
    public int TerrainOctaves => Clamp(TerrainDetail, MinTerrainDetail, MaxTerrainDetail) + 2;

    /// <summary>Рекомендуемое число шагов атмосферы: 0→8, 1→12, 2→16, 3→24.</summary>
    [JsonIgnore]
    public int AtmosphereSteps => AtmoSteps(Clamp(AtmosphereQuality, MinAtmosphereQuality, MaxAtmosphereQuality));

    /// <summary>Возвращает глубокую копию настроек качества мира.</summary>
    public WorldQualitySettings Clone() => new()
    {
        Version = Version,
        Preset = Preset,
        GenerationSpeed = GenerationSpeed,
        GenerationRate = GenerationRate,
        StreamingBudget = StreamingBudget,
        LandLod = LandLod,
        ObjectDetail = ObjectDetail,
        ObjectDistance = ObjectDistance,
        AtmosphereQuality = AtmosphereQuality,
        TerrainDetail = TerrainDetail,
        MaxActiveObjects = MaxActiveObjects,
        ChunkBudget = ChunkBudget,
    };

    /// <summary>Копирует все поля (включая пресет и версию) из других настроек.</summary>
    /// <param name="other">Источник копирования.</param>
    public void CopyFrom(WorldQualitySettings other)
    {
        ArgumentNullException.ThrowIfNull(other);
        Version = other.Version;
        Preset = other.Preset;
        GenerationSpeed = other.GenerationSpeed;
        GenerationRate = other.GenerationRate;
        StreamingBudget = other.StreamingBudget;
        LandLod = other.LandLod;
        ObjectDetail = other.ObjectDetail;
        ObjectDistance = other.ObjectDistance;
        AtmosphereQuality = other.AtmosphereQuality;
        TerrainDetail = other.TerrainDetail;
        MaxActiveObjects = other.MaxActiveObjects;
        ChunkBudget = other.ChunkBudget;
    }

    /// <summary>
    /// Приводит значения к допустимым диапазонам: неизвестная версия/пресет сбрасываются,
    /// целые поля зажимаются в свои диапазоны (битые значения из JSON не роняют игру).
    /// </summary>
    public void Normalize()
    {
        if (Version < 1 || Version > CurrentVersion)
        {
            Version = CurrentVersion;
        }

        if (!Enum.IsDefined(Preset))
        {
            Preset = WorldQualityPreset.Auto;
        }

        GenerationSpeed = Clamp(GenerationSpeed, MinGenerationSpeed, MaxGenerationSpeed);
        GenerationRate = Clamp(GenerationRate, MinGenerationRate, MaxGenerationRate);
        StreamingBudget = Clamp(StreamingBudget, MinStreamingBudget, MaxStreamingBudget);
        LandLod = Clamp(LandLod, MinLandLod, MaxLandLod);
        ObjectDetail = Clamp(ObjectDetail, MinObjectDetail, MaxObjectDetail);
        ObjectDistance = Clamp(ObjectDistance, MinObjectDistance, MaxObjectDistance);
        AtmosphereQuality = Clamp(AtmosphereQuality, MinAtmosphereQuality, MaxAtmosphereQuality);
        TerrainDetail = Clamp(TerrainDetail, MinTerrainDetail, MaxTerrainDetail);
        MaxActiveObjects = Clamp(MaxActiveObjects, MinMaxActiveObjects, MaxMaxActiveObjects);
        ChunkBudget = Clamp(ChunkBudget, MinChunkBudget, MaxChunkBudget);
    }

    /// <summary>
    /// Применяет пресет: заполняет все числовые поля каноническими значениями.
    /// Для <see cref="WorldQualityPreset.Auto"/> поля получают значения авто-выбора для устройства
    /// (<paramref name="lowSpec"/>), а выбранный пресет остаётся <see cref="WorldQualityPreset.Auto"/>.
    /// </summary>
    /// <param name="preset">Пресет (неизвестное значение трактуется как Auto).</param>
    /// <param name="lowSpec">true — профиль слабого устройства (<c>PlatformProfile.LowSpec</c>).</param>
    public void ApplyPreset(WorldQualityPreset preset, bool lowSpec = false)
    {
        WorldQualityPreset requested = Enum.IsDefined(preset) ? preset : WorldQualityPreset.Auto;
        WorldQualityPreset concrete = WorldQualityPresets.ResolvePreset(requested, lowSpec);
        WorldQualitySettings values = WorldQualityPresets.Get(concrete).Values;
        CopyFrom(values);
        Preset = requested;
        Version = CurrentVersion;
        Normalize();
    }

    /// <summary>
    /// Определяет пресет по текущим числовым значениям (без учёта поля <see cref="Preset"/>).
    /// </summary>
    /// <returns>Совпавший конкретный пресет либо <see langword="null"/>, если значения изменены вручную.</returns>
    public WorldQualityPreset? DetectPreset()
    {
        foreach (WorldQualityPreset preset in WorldQualityPresets.ConcretePresets)
        {
            if (WorldQualityPresets.Matches(this, WorldQualityPresets.Get(preset).Values))
            {
                return preset;
            }
        }

        return null;
    }

    /// <summary>
    /// Возвращает эффективные настройки для устройства: нормализованная копия, в которой
    /// <see cref="WorldQualityPreset.Auto"/> с каноническими значениями превращается в
    /// <see cref="WorldQualityPreset.LowSpec"/> при <paramref name="lowSpec"/> = true
    /// и в <see cref="WorldQualityPreset.High"/> иначе (с соответствующим конкретным <see cref="Preset"/>).
    /// Ручные значения при Auto сохраняются.
    /// </summary>
    /// <param name="lowSpec">true — профиль слабого устройства (<c>PlatformProfile.LowSpec</c>).</param>
    public WorldQualitySettings Resolve(bool lowSpec)
    {
        WorldQualitySettings result = Clone();
        result.Normalize();
        if (result.Preset == WorldQualityPreset.Auto && result.DetectPreset() is not null)
        {
            WorldQualityPreset concrete = WorldQualityPresets.ResolvePreset(WorldQualityPreset.Auto, lowSpec);
            result.CopyFrom(WorldQualityPresets.Get(concrete).Values);
            result.Preset = concrete;
            result.Normalize();
        }

        return result;
    }

    /// <summary>Сериализует настройки качества мира в отформатированный JSON (camelCase, инвариантная культура).</summary>
    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);

    /// <summary>Разбирает JSON качества мира; при ошибке возвращает false и настройки по умолчанию.</summary>
    /// <param name="json">Текст JSON.</param>
    /// <param name="settings">Результат (нормализованный) либо новые настройки по умолчанию при ошибке.</param>
    /// <returns><see langword="true"/>, если JSON успешно разобран.</returns>
    public static bool TryFromJson(string? json, out WorldQualitySettings settings)
    {
        settings = new WorldQualitySettings();
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            WorldQualitySettings? parsed = JsonSerializer.Deserialize<WorldQualitySettings>(json, JsonOptions);
            if (parsed == null)
            {
                return false;
            }

            parsed.Normalize();
            settings = parsed;
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
        catch (NotSupportedException)
        {
            return false;
        }
    }

    private static int Clamp(int value, int min, int max) => Math.Clamp(value, min, max);

    private static int AtmoSteps(int quality) => quality switch
    {
        0 => 8,
        1 => 12,
        2 => 16,
        _ => 24,
    };
}

/// <summary>Канонические значения одного пресета качества мира.</summary>
/// <param name="Id">Идентификатор пресета.</param>
/// <param name="Title">Короткое название для интерфейса.</param>
/// <param name="Hint">Пояснение для подсказки.</param>
/// <param name="Values">Эталонные значения полей.</param>
public sealed record WorldQualityPresetInfo(
    WorldQualityPreset Id,
    string Title,
    string Hint,
    WorldQualitySettings Values);

/// <summary>
/// Чистый каталог пресетов качества мира и формулы авто-выбора.
/// </summary>
public static class WorldQualityPresets
{
    /// <summary>Конкретные пресеты (без <see cref="WorldQualityPreset.Auto"/>) в порядке возрастания качества.</summary>
    public static readonly IReadOnlyList<WorldQualityPreset> ConcretePresets = new[]
    {
        WorldQualityPreset.LowSpec,
        WorldQualityPreset.Low,
        WorldQualityPreset.Medium,
        WorldQualityPreset.High,
        WorldQualityPreset.Ultra,
    };

    private static readonly WorldQualityPreset[] CycleOrder =
    {
        WorldQualityPreset.Auto,
        WorldQualityPreset.LowSpec,
        WorldQualityPreset.Low,
        WorldQualityPreset.Medium,
        WorldQualityPreset.High,
        WorldQualityPreset.Ultra,
    };

    private static readonly WorldQualityPresetInfo[] Infos =
    {
        new(
            WorldQualityPreset.Auto,
            "Авто",
            "LowSpec на слабых ПК, Высокое на остальных",
            CreateValues(WorldQualityPreset.High)),
        new(
            WorldQualityPreset.LowSpec,
            "LowSpec",
            "Минимум для слабых ПК и H700/Mali-G31",
            CreateValues(WorldQualityPreset.LowSpec)),
        new(
            WorldQualityPreset.Low,
            "Низкое",
            "Слабые ПК и встроенная графика",
            CreateValues(WorldQualityPreset.Low)),
        new(
            WorldQualityPreset.Medium,
            "Среднее",
            "Сбалансированное качество",
            CreateValues(WorldQualityPreset.Medium)),
        new(
            WorldQualityPreset.High,
            "Высокое",
            "Обычный ПК: полная детализация",
            CreateValues(WorldQualityPreset.High)),
        new(
            WorldQualityPreset.Ultra,
            "Ультра",
            "Максимум детализации и бюджетов",
            CreateValues(WorldQualityPreset.Ultra)),
    };

    /// <summary>Все пресеты в порядке цикла интерфейса (включая <see cref="WorldQualityPreset.Auto"/>).</summary>
    public static IReadOnlyList<WorldQualityPresetInfo> All => Infos;

    /// <summary>Возвращает описание пресета (неизвестный id даёт «Авто»).</summary>
    /// <param name="preset">Идентификатор пресета.</param>
    public static WorldQualityPresetInfo Get(WorldQualityPreset preset)
    {
        foreach (WorldQualityPresetInfo info in Infos)
        {
            if (info.Id == preset)
            {
                return info;
            }
        }

        return Infos[0];
    }

    /// <summary>Разрешает <see cref="WorldQualityPreset.Auto"/> в конкретный пресет для устройства.</summary>
    /// <param name="preset">Выбранный пресет.</param>
    /// <param name="lowSpec">true — слабое устройство (<c>PlatformProfile.LowSpec</c>).</param>
    /// <returns>Конкретный пресет без Auto.</returns>
    public static WorldQualityPreset ResolvePreset(WorldQualityPreset preset, bool lowSpec)
    {
        if (preset == WorldQualityPreset.Auto || !Enum.IsDefined(preset))
        {
            return lowSpec ? WorldQualityPreset.LowSpec : WorldQualityPreset.High;
        }

        return preset;
    }

    /// <summary>Заголовок пресета для UI; для Auto добавляется разрешённый пресет в скобках.</summary>
    /// <param name="preset">Выбранный пресет.</param>
    /// <param name="lowSpec">true — слабое устройство.</param>
    public static string DisplayTitle(WorldQualityPreset preset, bool lowSpec)
    {
        if (preset == WorldQualityPreset.Auto)
        {
            return "Авто (" + Get(ResolvePreset(preset, lowSpec)).Title + ")";
        }

        return Get(preset).Title;
    }

    /// <summary>Следующий пресет по кругу (для кнопки-переключателя).</summary>
    /// <param name="current">Текущий пресет.</param>
    /// <param name="step">Шаг (+1/−1).</param>
    /// <returns>Пресет в порядке цикла.</returns>
    public static WorldQualityPreset NextPreset(WorldQualityPreset current, int step)
    {
        int index = 0;
        for (int i = 0; i < CycleOrder.Length; i++)
        {
            if (CycleOrder[i] == current)
            {
                index = i;
                break;
            }
        }

        int count = CycleOrder.Length;
        return CycleOrder[((index + step) % count + count) % count];
    }

    /// <summary>Сравнивает числовые поля двух настроек качества (без поля пресета).</summary>
    /// <param name="left">Первые настройки.</param>
    /// <param name="right">Вторые настройки.</param>
    /// <returns><see langword="true"/>, если все числовые поля совпадают.</returns>
    public static bool Matches(WorldQualitySettings left, WorldQualitySettings right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        return left.GenerationSpeed == right.GenerationSpeed
            && left.GenerationRate == right.GenerationRate
            && left.StreamingBudget == right.StreamingBudget
            && left.LandLod == right.LandLod
            && left.ObjectDetail == right.ObjectDetail
            && left.ObjectDistance == right.ObjectDistance
            && left.AtmosphereQuality == right.AtmosphereQuality
            && left.TerrainDetail == right.TerrainDetail
            && left.MaxActiveObjects == right.MaxActiveObjects
            && left.ChunkBudget == right.ChunkBudget;
    }

    private static WorldQualitySettings CreateValues(WorldQualityPreset preset) => preset switch
    {
        WorldQualityPreset.LowSpec => new WorldQualitySettings
        {
            Version = WorldQualitySettings.CurrentVersion,
            Preset = WorldQualityPreset.LowSpec,
            GenerationSpeed = 50,
            GenerationRate = 1,
            StreamingBudget = 12,
            LandLod = 0,
            ObjectDetail = 0,
            ObjectDistance = 25,
            AtmosphereQuality = 0,
            TerrainDetail = 0,
            MaxActiveObjects = 24,
            ChunkBudget = 1,
        },
        WorldQualityPreset.Low => new WorldQualitySettings
        {
            Version = WorldQualitySettings.CurrentVersion,
            Preset = WorldQualityPreset.Low,
            GenerationSpeed = 75,
            GenerationRate = 3,
            StreamingBudget = 24,
            LandLod = 1,
            ObjectDetail = 1,
            ObjectDistance = 50,
            AtmosphereQuality = 1,
            TerrainDetail = 1,
            MaxActiveObjects = 48,
            ChunkBudget = 4,
        },
        WorldQualityPreset.Medium => new WorldQualitySettings
        {
            Version = WorldQualitySettings.CurrentVersion,
            Preset = WorldQualityPreset.Medium,
            GenerationSpeed = 100,
            GenerationRate = 6,
            StreamingBudget = 48,
            LandLod = 2,
            ObjectDetail = 2,
            ObjectDistance = 100,
            AtmosphereQuality = 1,
            TerrainDetail = 2,
            MaxActiveObjects = 128,
            ChunkBudget = 8,
        },
        WorldQualityPreset.High => new WorldQualitySettings
        {
            Version = WorldQualitySettings.CurrentVersion,
            Preset = WorldQualityPreset.High,
            GenerationSpeed = WorldQualitySettings.DefaultGenerationSpeed,
            GenerationRate = WorldQualitySettings.DefaultGenerationRate,
            StreamingBudget = WorldQualitySettings.DefaultStreamingBudget,
            LandLod = WorldQualitySettings.DefaultLandLod,
            ObjectDetail = WorldQualitySettings.DefaultObjectDetail,
            ObjectDistance = WorldQualitySettings.DefaultObjectDistance,
            AtmosphereQuality = WorldQualitySettings.DefaultAtmosphereQuality,
            TerrainDetail = WorldQualitySettings.DefaultTerrainDetail,
            MaxActiveObjects = WorldQualitySettings.DefaultMaxActiveObjects,
            ChunkBudget = WorldQualitySettings.DefaultChunkBudget,
        },
        _ => new WorldQualitySettings
        {
            Version = WorldQualitySettings.CurrentVersion,
            Preset = WorldQualityPreset.Ultra,
            GenerationSpeed = 200,
            GenerationRate = 16,
            StreamingBudget = 192,
            LandLod = 4,
            ObjectDetail = 3,
            ObjectDistance = 200,
            AtmosphereQuality = 3,
            TerrainDetail = 3,
            MaxActiveObjects = 512,
            ChunkBudget = 32,
        },
    };
}
