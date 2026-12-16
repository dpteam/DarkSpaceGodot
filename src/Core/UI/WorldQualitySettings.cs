using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DarkSpace.Core.UI;

/// <summary>
/// Пресет качества мира и графики (аналог настроек качества генерации в SpaceEngine).
/// <see cref="Auto"/> выбирает <see cref="IlyaAnbernic"/> на слабых портативках (LowSpec)
/// и <see cref="HighSchool"/> на остальных устройствах.
/// </summary>
/// <remarks>
/// Числовые значения 1..5 намеренно совпадают с прежними tier-значениями старой схемы
/// (<c>LowSpec→PotatoPc</c>, <c>Low→Easy</c>, <c>Medium→Gadalka</c>, <c>High→HighSchool</c>,
/// <c>Ultra→DptQuantumPc2</c>), чтобы старые <c>settings.json</c> читались без сброса выбора.
/// </remarks>
public enum WorldQualityPreset
{
    /// <summary>Автовыбор по профилю устройства (<c>PlatformProfile.LowSpec</c>).</summary>
    Auto = 0,

    /// <summary>Минимум для очень слабых ПК: всё на нижней границе, минимальный бюджет ОЗУ.</summary>
    PotatoPc = 1,

    /// <summary>Низкое качество: слабые ПК и встроенная графика.</summary>
    Easy = 2,

    /// <summary>Среднее качество: сбалансированный режим.</summary>
    Gadalka = 3,

    /// <summary>Высокое качество: обычный ПК (выбор <see cref="Auto"/> вне LowSpec).</summary>
    HighSchool = 4,

    /// <summary>Ультра/максимум детализации и бюджетов для мощного ПК.</summary>
    DptQuantumPc2 = 5,

    /// <summary>Ультра-качество с нюансами энергопотребления Linux/Steam Deck (лимит FPS, экономная генерация).</summary>
    SteamDeck = 6,

    /// <summary>Сбалансированный handheld-профиль для Anbernic H700 / Mali-G31 (LowSpec-поведение).</summary>
    IlyaAnbernic = 7,
}

/// <summary>
/// Настройки качества бесшовного мира, графики и процедурной генерации (скорость/бюджеты генерации
/// и стриминга, Land LOD, детализация объектов/атмосфер/террейна/текстур, лимиты активных объектов
/// и чанков, масштаб рендера, лимит FPS, тени, частицы, звёзды/пыль, бюджет ОЗУ и энергосбережение).
/// </summary>
/// <remarks>
/// Чистая модель без Godot: сериализуется вложенным свойством <c>worldQuality</c> в
/// <c>user://settings.json</c> (camelCase, инвариантная культура). Поле <see cref="Preset"/>
/// хранится в JSON под ключом <c>tier</c>, чтобы не путаться с пресетами громкости звука.
/// Все числовые поля — целые в фиксированных диапазонах; <see cref="Normalize"/> зажимает
/// выход за диапазон, чинит неизвестные enum/версию и мигрирует старую схему версии 1.
/// Ручки применяет UI-слой, а рендер/симуляция читают эффективные значения через
/// <see cref="Resolve"/> (учитывая <c>PlatformProfile.LowSpec</c>) или <see cref="WorldQualityPresets"/>.
/// </remarks>
public sealed class WorldQualitySettings
{
    /// <summary>Текущая версия схемы JSON (2 — добавлены графика/тени/частицы/ОЗУ/энергосбережение).</summary>
    public const int CurrentVersion = 2;

    /// <summary>Версия прежней схемы, для которой выполняется миграция новых полей по <c>tier</c>.</summary>
    public const int LegacyVersion = 1;

    /// <summary>Минимальная скорость генерации, %.</summary>
    public const int MinGenerationSpeed = 50;

    /// <summary>Максимальная скорость генерации, %.</summary>
    public const int MaxGenerationSpeed = 200;

    /// <summary>Скорость генерации по умолчанию (High School), %.</summary>
    public const int DefaultGenerationSpeed = 150;

    /// <summary>Минимальный базовый темп генерации, чанков/с.</summary>
    public const int MinGenerationRate = 1;

    /// <summary>Максимальный базовый темп генерации, чанков/с.</summary>
    public const int MaxGenerationRate = 32;

    /// <summary>Базовый темп генерации по умолчанию (High School), чанков/с.</summary>
    public const int DefaultGenerationRate = 10;

    /// <summary>Минимальный бюджет стриминга, условных единиц на тик.</summary>
    public const int MinStreamingBudget = 8;

    /// <summary>Максимальный бюджет стриминга, условных единиц на тик.</summary>
    public const int MaxStreamingBudget = 256;

    /// <summary>Бюджет стриминга по умолчанию (High School).</summary>
    public const int DefaultStreamingBudget = 96;

    /// <summary>Минимальный Land LOD (самый грубый рельеф).</summary>
    public const int MinLandLod = 0;

    /// <summary>Максимальный Land LOD (самый детальный рельеф).</summary>
    public const int MaxLandLod = 4;

    /// <summary>Land LOD по умолчанию (High School).</summary>
    public const int DefaultLandLod = 3;

    /// <summary>Минимальная детализация объектов.</summary>
    public const int MinObjectDetail = 0;

    /// <summary>Максимальная детализация объектов.</summary>
    public const int MaxObjectDetail = 3;

    /// <summary>Детализация объектов по умолчанию (High School).</summary>
    public const int DefaultObjectDetail = 3;

    /// <summary>Минимальная дальность отрисовки объектов, %.</summary>
    public const int MinObjectDistance = 25;

    /// <summary>Максимальная дальность отрисовки объектов, %.</summary>
    public const int MaxObjectDistance = 200;

    /// <summary>Дальность объектов по умолчанию (High School), %.</summary>
    public const int DefaultObjectDistance = 150;

    /// <summary>Минимальное качество атмосферы.</summary>
    public const int MinAtmosphereQuality = 0;

    /// <summary>Максимальное качество атмосферы.</summary>
    public const int MaxAtmosphereQuality = 3;

    /// <summary>Качество атмосферы по умолчанию (High School).</summary>
    public const int DefaultAtmosphereQuality = 2;

    /// <summary>Минимальная детализация террейна.</summary>
    public const int MinTerrainDetail = 0;

    /// <summary>Максимальная детализация террейна.</summary>
    public const int MaxTerrainDetail = 3;

    /// <summary>Детализация террейна по умолчанию (High School).</summary>
    public const int DefaultTerrainDetail = 2;

    /// <summary>Минимальный лимит активных объектов мира.</summary>
    public const int MinMaxActiveObjects = 16;

    /// <summary>Максимальный лимит активных объектов мира.</summary>
    public const int MaxMaxActiveObjects = 2048;

    /// <summary>Лимит активных объектов по умолчанию (High School).</summary>
    public const int DefaultMaxActiveObjects = 256;

    /// <summary>Минимальный лимит одновременно генерируемых чанков.</summary>
    public const int MinChunkBudget = 1;

    /// <summary>Максимальный лимит одновременно генерируемых чанков.</summary>
    public const int MaxChunkBudget = 32;

    /// <summary>Лимит чанков по умолчанию (High School).</summary>
    public const int DefaultChunkBudget = 16;

    /// <summary>Минимальный масштаб рендера, %.</summary>
    public const int MinRenderScale = 50;

    /// <summary>Максимальный масштаб рендера, %.</summary>
    public const int MaxRenderScale = 100;

    /// <summary>Масштаб рендера по умолчанию (High School), %.</summary>
    public const int DefaultRenderScale = 100;

    /// <summary>Минимальный лимит FPS (0 — без ограничения).</summary>
    public const int MinFpsLimit = 0;

    /// <summary>Максимальный лимит FPS.</summary>
    public const int MaxFpsLimit = 240;

    /// <summary>Лимит FPS по умолчанию (High School).</summary>
    public const int DefaultFpsLimit = 120;

    /// <summary>Минимальный уровень теней (0 — выключены).</summary>
    public const int MinShadows = 0;

    /// <summary>Максимальный уровень теней.</summary>
    public const int MaxShadows = 3;

    /// <summary>Уровень теней по умолчанию (High School).</summary>
    public const int DefaultShadows = 2;

    /// <summary>Минимальная плотность частиц/пыли (0 — выключены).</summary>
    public const int MinParticles = 0;

    /// <summary>Максимальная плотность частиц/пыли.</summary>
    public const int MaxParticles = 3;

    /// <summary>Плотность частиц по умолчанию (High School).</summary>
    public const int DefaultParticles = 2;

    /// <summary>Минимальный бюджет ОЗУ под кэши/стриминг, МБ.</summary>
    public const int MinRamBudgetMb = 32;

    /// <summary>Максимальный бюджет ОЗУ под кэши/стриминг, МБ.</summary>
    public const int MaxRamBudgetMb = 4096;

    /// <summary>Бюджет ОЗУ по умолчанию (High School), МБ.</summary>
    public const int DefaultRamBudgetMb = 512;

    /// <summary>Минимальное число звёзд неба.</summary>
    public const int MinStarCount = 100;

    /// <summary>Максимальное число звёзд неба.</summary>
    public const int MaxStarCount = 2000;

    /// <summary>Число звёзд неба по умолчанию (High School).</summary>
    public const int DefaultStarCount = 800;

    /// <summary>Минимальная плотность космической пыли (0 — выключена).</summary>
    public const int MinDustDensity = 0;

    /// <summary>Максимальная плотность космической пыли.</summary>
    public const int MaxDustDensity = 3;

    /// <summary>Плотность пыли по умолчанию (High School).</summary>
    public const int DefaultDustDensity = 2;

    /// <summary>Минимальная детализация текстур.</summary>
    public const int MinTextureDetail = 0;

    /// <summary>Максимальная детализация текстур.</summary>
    public const int MaxTextureDetail = 3;

    /// <summary>Детализация текстур по умолчанию (High School).</summary>
    public const int DefaultTextureDetail = 2;

    /// <summary>Энергосбережение по умолчанию (выключено).</summary>
    public const bool DefaultPowerSaving = false;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
    };

    /// <summary>Версия схемы настроек качества мира (2 — текущая).</summary>
    public int Version { get; set; } = CurrentVersion;

    /// <summary>
    /// Выбранный пресет качества. В JSON хранится под ключом <c>tier</c> (число 0..7).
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

    /// <summary>Масштаб рендера, % (50..100): разрешение 3D-кадра относительно окна.</summary>
    public int RenderScale { get; set; } = DefaultRenderScale;

    /// <summary>Лимит FPS (0..240); 0 — без ограничения.</summary>
    public int FpsLimit { get; set; } = DefaultFpsLimit;

    /// <summary>Уровень теней (0..3): 0 — выключены, 3 — максимум.</summary>
    public int Shadows { get; set; } = DefaultShadows;

    /// <summary>Плотность частиц/эффектов (0..3): 0 — выключены.</summary>
    public int Particles { get; set; } = DefaultParticles;

    /// <summary>Бюджет ОЗУ на кэши/стриминг, МБ (32..4096).</summary>
    public int RamBudgetMb { get; set; } = DefaultRamBudgetMb;

    /// <summary>Число звёзд неба (100..2000).</summary>
    public int StarCount { get; set; } = DefaultStarCount;

    /// <summary>Плотность космической пыли/эффектов (0..3).</summary>
    public int DustDensity { get; set; } = DefaultDustDensity;

    /// <summary>Детализация текстур/материалов (0..3).</summary>
    public int TextureDetail { get; set; } = DefaultTextureDetail;

    /// <summary>Энергосбережение для портативок/Steam Deck: экономные фоновые обновления.</summary>
    public bool PowerSaving { get; set; } = DefaultPowerSaving;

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

    /// <summary>Множитель масштаба рендера (0.5..1.0), то есть <see cref="RenderScale"/> / 100.</summary>
    [JsonIgnore]
    public double RenderScaleFactor => Clamp(RenderScale, MinRenderScale, MaxRenderScale) / 100.0;

    /// <summary>true, если лимит FPS задан (не 0 — без ограничения).</summary>
    [JsonIgnore]
    public bool HasFpsLimit => Clamp(FpsLimit, MinFpsLimit, MaxFpsLimit) > 0;

    /// <summary>Эффективный лимит FPS: 0 — без ограничения, иначе зажатое значение 1..240.</summary>
    [JsonIgnore]
    public int EffectiveFpsLimit => Clamp(FpsLimit, MinFpsLimit, MaxFpsLimit);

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

    /// <summary>Относительная плотность частиц: <c>Particles / 3.0</c> (0..1).</summary>
    [JsonIgnore]
    public double ParticleDensity => Clamp(Particles, MinParticles, MaxParticles) / 3.0;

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
        RenderScale = RenderScale,
        FpsLimit = FpsLimit,
        Shadows = Shadows,
        Particles = Particles,
        RamBudgetMb = RamBudgetMb,
        StarCount = StarCount,
        DustDensity = DustDensity,
        TextureDetail = TextureDetail,
        PowerSaving = PowerSaving,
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
        RenderScale = other.RenderScale;
        FpsLimit = other.FpsLimit;
        Shadows = other.Shadows;
        Particles = other.Particles;
        RamBudgetMb = other.RamBudgetMb;
        StarCount = other.StarCount;
        DustDensity = other.DustDensity;
        TextureDetail = other.TextureDetail;
        PowerSaving = other.PowerSaving;
    }

    /// <summary>
    /// Приводит значения к допустимым диапазонам: неизвестная версия/пресет сбрасываются,
    /// целые поля зажимаются в свои диапазоны (битые значения из JSON не роняют игру).
    /// Старая схема версии 1 мигрирует: новые поля заполняются по <c>tier</c>, старые сохраняются.
    /// </summary>
    public void Normalize()
    {
        bool legacy = false;
        if (Version < 1 || Version > CurrentVersion)
        {
            Version = CurrentVersion;
        }
        else if (Version == LegacyVersion && CurrentVersion > LegacyVersion)
        {
            Version = CurrentVersion;
            legacy = true;
        }
        else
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
        RenderScale = Clamp(RenderScale, MinRenderScale, MaxRenderScale);
        FpsLimit = Clamp(FpsLimit, MinFpsLimit, MaxFpsLimit);
        Shadows = Clamp(Shadows, MinShadows, MaxShadows);
        Particles = Clamp(Particles, MinParticles, MaxParticles);
        RamBudgetMb = Clamp(RamBudgetMb, MinRamBudgetMb, MaxRamBudgetMb);
        StarCount = Clamp(StarCount, MinStarCount, MaxStarCount);
        DustDensity = Clamp(DustDensity, MinDustDensity, MaxDustDensity);
        TextureDetail = Clamp(TextureDetail, MinTextureDetail, MaxTextureDetail);

        if (legacy)
        {
            ApplyLegacyDefaults();
        }
    }

    /// <summary>
    /// Применяет пресет: заполняет все поля каноническими значениями.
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
    /// Определяет пресет по текущим значениям всех полей (без учёта поля <see cref="Preset"/>).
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
    /// <see cref="WorldQualityPreset.IlyaAnbernic"/> при <paramref name="lowSpec"/> = true
    /// и в <see cref="WorldQualityPreset.HighSchool"/> иначе (с соответствующим конкретным <see cref="Preset"/>).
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

    /// <summary>
    /// Заполняет поля, появившиеся в схеме версии 2, каноническими значениями пресета из <c>tier</c>
    /// старой схемы (старые 10 числовых полей при этом не перезаписываются).
    /// </summary>
    private void ApplyLegacyDefaults()
    {
        WorldQualityPreset templatePreset = Preset == WorldQualityPreset.Auto
            ? WorldQualityPreset.HighSchool
            : Preset;
        WorldQualitySettings template = WorldQualityPresets.Get(templatePreset).Values;
        if (Preset != WorldQualityPreset.Auto && MatchesLegacyCanonical(Preset))
        {
            // Старый канонический пресет обновляем до нового эталона (LowSpec→Potato PC, Ultra→DPT Quantum PC2).
            CopyFrom(template);
            Version = CurrentVersion;
            return;
        }

        RenderScale = template.RenderScale;
        FpsLimit = template.FpsLimit;
        Shadows = template.Shadows;
        Particles = template.Particles;
        RamBudgetMb = template.RamBudgetMb;
        StarCount = template.StarCount;
        DustDensity = template.DustDensity;
        TextureDetail = template.TextureDetail;
        PowerSaving = template.PowerSaving;
    }

    private bool MatchesLegacyCanonical(WorldQualityPreset preset)
    {
        // Эталонные значения прежних пресетов схемы версии 1 (LowSpec..Ultra, tier 1..5).
        return preset switch
        {
            WorldQualityPreset.PotatoPc => MatchesLegacy(50, 1, 12, 0, 0, 25, 0, 0, 24, 1),
            WorldQualityPreset.Easy => MatchesLegacy(75, 3, 24, 1, 1, 50, 1, 1, 48, 4),
            WorldQualityPreset.Gadalka => MatchesLegacy(100, 6, 48, 2, 2, 100, 1, 2, 128, 8),
            WorldQualityPreset.HighSchool => MatchesLegacy(150, 10, 96, 3, 3, 150, 2, 2, 256, 16),
            WorldQualityPreset.DptQuantumPc2 => MatchesLegacy(200, 16, 192, 4, 3, 200, 3, 3, 512, 32),
            _ => false,
        };
    }

    private bool MatchesLegacy(
        int generationSpeed,
        int generationRate,
        int streamingBudget,
        int landLod,
        int objectDetail,
        int objectDistance,
        int atmosphereQuality,
        int terrainDetail,
        int maxActiveObjects,
        int chunkBudget)
    {
        return GenerationSpeed == generationSpeed
            && GenerationRate == generationRate
            && StreamingBudget == streamingBudget
            && LandLod == landLod
            && ObjectDetail == objectDetail
            && ObjectDistance == objectDistance
            && AtmosphereQuality == atmosphereQuality
            && TerrainDetail == terrainDetail
            && MaxActiveObjects == maxActiveObjects
            && ChunkBudget == chunkBudget;
    }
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
    /// <summary>Конкретные пресеты (без <see cref="WorldQualityPreset.Auto"/>) в порядке роста качества.</summary>
    /// <remarks>
    /// <see cref="WorldQualityPreset.SteamDeck"/> стоит перед <see cref="WorldQualityPreset.DptQuantumPc2"/>:
    /// у него ультра-детализация, но экономнее фоновая генерация и включён лимит FPS/энергосбережение.
    /// </remarks>
    public static readonly IReadOnlyList<WorldQualityPreset> ConcretePresets = new[]
    {
        WorldQualityPreset.PotatoPc,
        WorldQualityPreset.IlyaAnbernic,
        WorldQualityPreset.Easy,
        WorldQualityPreset.Gadalka,
        WorldQualityPreset.HighSchool,
        WorldQualityPreset.SteamDeck,
        WorldQualityPreset.DptQuantumPc2,
    };

    private static readonly WorldQualityPreset[] CycleOrder =
    {
        WorldQualityPreset.Auto,
        WorldQualityPreset.PotatoPc,
        WorldQualityPreset.IlyaAnbernic,
        WorldQualityPreset.Easy,
        WorldQualityPreset.Gadalka,
        WorldQualityPreset.HighSchool,
        WorldQualityPreset.SteamDeck,
        WorldQualityPreset.DptQuantumPc2,
    };

    private static readonly WorldQualityPresetInfo[] Infos =
    {
        new(
            WorldQualityPreset.Auto,
            "Авто",
            "Илья Anbernic на портативках (LowSpec), High School на ПК",
            CreateValues(WorldQualityPreset.HighSchool)),
        new(
            WorldQualityPreset.PotatoPc,
            "Potato PC",
            "Самый минимум: LOD 0, 1 чанк, без теней/частиц, ОЗУ 32 МБ",
            CreateValues(WorldQualityPreset.PotatoPc)),
        new(
            WorldQualityPreset.IlyaAnbernic,
            "Илья Anbernic",
            "Handheld Anbernic/H700: масштаб 50%, 30 FPS, LowSpec, ОЗУ 48 МБ",
            CreateValues(WorldQualityPreset.IlyaAnbernic)),
        new(
            WorldQualityPreset.Easy,
            "Easy",
            "Низкое качество: слабые ПК и встроенная графика",
            CreateValues(WorldQualityPreset.Easy)),
        new(
            WorldQualityPreset.Gadalka,
            "Гадалка",
            "Среднее качество: сбалансированный режим",
            CreateValues(WorldQualityPreset.Gadalka)),
        new(
            WorldQualityPreset.HighSchool,
            "High School",
            "Высокое качество: обычный ПК, полная детализация",
            CreateValues(WorldQualityPreset.HighSchool)),
        new(
            WorldQualityPreset.SteamDeck,
            "Steam Deck",
            "Ультра-качество с энергосбережением, лимитом 40 FPS и запасом ОЗУ 1 ГБ",
            CreateValues(WorldQualityPreset.SteamDeck)),
        new(
            WorldQualityPreset.DptQuantumPc2,
            "DPT Quantum PC2",
            "Ультра/максимум: все бюджеты и детализация по максимуму",
            CreateValues(WorldQualityPreset.DptQuantumPc2)),
    };

    /// <summary>Все пресеты в порядке цикла интерфейса (включая <see cref="WorldQualityPreset.Auto"/>).</summary>
    public static IReadOnlyList<WorldQualityPresetInfo> All => Infos;

    /// <summary>Максимальное числовое значение tier (для ползунка пресета в UI).</summary>
    public static int MaxTier
    {
        get
        {
            int max = 0;
            foreach (WorldQualityPresetInfo info in Infos)
            {
                int value = (int)info.Id;
                if (value > max)
                {
                    max = value;
                }
            }

            return max;
        }
    }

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
            return lowSpec ? WorldQualityPreset.IlyaAnbernic : WorldQualityPreset.HighSchool;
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

    /// <summary>Сравнивает все числовые поля и флаги двух настроек качества (без поля пресета).</summary>
    /// <param name="left">Первые настройки.</param>
    /// <param name="right">Вторые настройки.</param>
    /// <returns><see langword="true"/>, если все значения совпадают.</returns>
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
            && left.ChunkBudget == right.ChunkBudget
            && left.RenderScale == right.RenderScale
            && left.FpsLimit == right.FpsLimit
            && left.Shadows == right.Shadows
            && left.Particles == right.Particles
            && left.RamBudgetMb == right.RamBudgetMb
            && left.StarCount == right.StarCount
            && left.DustDensity == right.DustDensity
            && left.TextureDetail == right.TextureDetail
            && left.PowerSaving == right.PowerSaving;
    }

    private static WorldQualitySettings CreateValues(WorldQualityPreset preset) => preset switch
    {
        WorldQualityPreset.PotatoPc => new WorldQualitySettings
        {
            Version = WorldQualitySettings.CurrentVersion,
            Preset = WorldQualityPreset.PotatoPc,
            GenerationSpeed = 50,
            GenerationRate = 1,
            StreamingBudget = 8,
            LandLod = 0,
            ObjectDetail = 0,
            ObjectDistance = 25,
            AtmosphereQuality = 0,
            TerrainDetail = 0,
            MaxActiveObjects = 16,
            ChunkBudget = 1,
            RenderScale = 50,
            FpsLimit = 30,
            Shadows = 0,
            Particles = 0,
            RamBudgetMb = 32,
            StarCount = 100,
            DustDensity = 0,
            TextureDetail = 0,
            PowerSaving = false,
        },
        WorldQualityPreset.IlyaAnbernic => new WorldQualitySettings
        {
            Version = WorldQualitySettings.CurrentVersion,
            Preset = WorldQualityPreset.IlyaAnbernic,
            GenerationSpeed = 50,
            GenerationRate = 1,
            StreamingBudget = 16,
            LandLod = 0,
            ObjectDetail = 0,
            ObjectDistance = 35,
            AtmosphereQuality = 0,
            TerrainDetail = 0,
            MaxActiveObjects = 32,
            ChunkBudget = 2,
            RenderScale = 50,
            FpsLimit = 30,
            Shadows = 0,
            Particles = 0,
            RamBudgetMb = 48,
            StarCount = 150,
            DustDensity = 0,
            TextureDetail = 0,
            PowerSaving = true,
        },
        WorldQualityPreset.Easy => new WorldQualitySettings
        {
            Version = WorldQualitySettings.CurrentVersion,
            Preset = WorldQualityPreset.Easy,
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
            RenderScale = 70,
            FpsLimit = 60,
            Shadows = 1,
            Particles = 1,
            RamBudgetMb = 64,
            StarCount = 250,
            DustDensity = 1,
            TextureDetail = 1,
            PowerSaving = false,
        },
        WorldQualityPreset.Gadalka => new WorldQualitySettings
        {
            Version = WorldQualitySettings.CurrentVersion,
            Preset = WorldQualityPreset.Gadalka,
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
            RenderScale = 80,
            FpsLimit = 60,
            Shadows = 1,
            Particles = 1,
            RamBudgetMb = 128,
            StarCount = 400,
            DustDensity = 1,
            TextureDetail = 1,
            PowerSaving = false,
        },
        WorldQualityPreset.HighSchool => new WorldQualitySettings
        {
            Version = WorldQualitySettings.CurrentVersion,
            Preset = WorldQualityPreset.HighSchool,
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
            RenderScale = WorldQualitySettings.DefaultRenderScale,
            FpsLimit = WorldQualitySettings.DefaultFpsLimit,
            Shadows = WorldQualitySettings.DefaultShadows,
            Particles = WorldQualitySettings.DefaultParticles,
            RamBudgetMb = WorldQualitySettings.DefaultRamBudgetMb,
            StarCount = WorldQualitySettings.DefaultStarCount,
            DustDensity = WorldQualitySettings.DefaultDustDensity,
            TextureDetail = WorldQualitySettings.DefaultTextureDetail,
            PowerSaving = WorldQualitySettings.DefaultPowerSaving,
        },
        WorldQualityPreset.SteamDeck => new WorldQualitySettings
        {
            Version = WorldQualitySettings.CurrentVersion,
            Preset = WorldQualityPreset.SteamDeck,
            GenerationSpeed = 175,
            GenerationRate = 14,
            StreamingBudget = 160,
            LandLod = 4,
            ObjectDetail = 3,
            ObjectDistance = 180,
            AtmosphereQuality = 3,
            TerrainDetail = 3,
            MaxActiveObjects = 384,
            ChunkBudget = 24,
            RenderScale = 100,
            FpsLimit = 40,
            Shadows = 3,
            Particles = 2,
            RamBudgetMb = 1024,
            StarCount = 1500,
            DustDensity = 2,
            TextureDetail = 3,
            PowerSaving = true,
        },
        _ => new WorldQualitySettings
        {
            Version = WorldQualitySettings.CurrentVersion,
            Preset = WorldQualityPreset.DptQuantumPc2,
            GenerationSpeed = 200,
            GenerationRate = 32,
            StreamingBudget = 256,
            LandLod = 4,
            ObjectDetail = 3,
            ObjectDistance = 200,
            AtmosphereQuality = 3,
            TerrainDetail = 3,
            MaxActiveObjects = 2048,
            ChunkBudget = 32,
            RenderScale = 100,
            FpsLimit = 0,
            Shadows = 3,
            Particles = 3,
            RamBudgetMb = 4096,
            StarCount = 2000,
            DustDensity = 3,
            TextureDetail = 3,
            PowerSaving = false,
        },
    };
}
