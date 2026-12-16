using System;
using DarkSpace.Core.UI;

namespace DarkSpace.Core.Seamless;

/// <summary>
/// Чистый мост «настройки качества мира → числовой профиль бесшовного мира и параметры рендера полёта».
/// </summary>
/// <remarks>
/// <para>
/// Связывает пользовательские <see cref="WorldQualitySettings"/> (пресеты/ползунки из
/// <c>SettingsStore.Current.WorldQuality</c>) с <see cref="SeamlessQualityProfile"/>,
/// бюджетом стриминга <see cref="SeamlessStreamingBudget"/> и безопасными для внешнего вида
/// полётными ручками (пыль, плотность звёзд неба, дистанция отсечения объектов).
/// </para>
/// <para>
/// Класс не зависит от движка и детерминирован: одинаковые настройки и <c>lowSpec</c> дают
/// одинаковый результат. Если настройки недоступны (<see langword="null"/> или ошибка разбора),
/// используется <see cref="Fallback"/> — канонические значения авто-пресета для устройства.
/// </para>
/// <para>
/// <b>LowSpec не ухудшается.</b> Для <c>lowSpec = true</c> дистанционные множители LOD и
/// дальности объектов не опускаются ниже 1.0 (как в текущем полёте), число частиц пыли
/// фиксируется на прежнем значении 240, плотность звёзд неба остаётся 0.055.
/// </para>
/// <para>
/// <b>Что применяется в Phase 1A:</b> <see cref="Profile"/>/<see cref="Budget"/> (LOD-политика и
/// планировщик стриминга), <see cref="LodDetailScale"/>, <see cref="ObjectDistanceScale"/>
/// (отсечение далёких планет), <see cref="DustParticleCount"/>, <see cref="StarDensity"/>.
/// Остальные поля (<see cref="RenderScale"/>, <see cref="FpsLimit"/>, <see cref="Shadows"/>,
/// <see cref="Particles"/>, <see cref="AtmosphereQuality"/>, <see cref="TerrainDetail"/>,
/// <see cref="TextureDetail"/>, <see cref="RamBudgetMb"/>) только читаются и доступны
/// рендер-слою/настройкам (применение — Phase 1C, чтобы не менять картинку и окно в 1A).
/// </para>
/// </remarks>
public sealed class SeamlessQualityBinding
{
    /// <summary>Прежнее число частиц пыли полёта на обычных устройствах (плотность 2).</summary>
    public const int DefaultDustCount = 420;

    /// <summary>Число частиц пыли на слабых устройствах (LowSpec) — как в текущем полёте.</summary>
    public const int LowSpecDustCount = 240;

    /// <summary>Базовая плотность звёзд неба шейдера <c>space_sky</c> при 800 звёздах.</summary>
    public const float BaseStarDensity = 0.055f;

    /// <summary>Число звёзд неба, соответствующее <see cref="BaseStarDensity"/>.</summary>
    public const int BaseStarCount = 800;

    /// <summary>Число звёзд неба, сохраняемое на LowSpec (как в текущем полёте).</summary>
    public const int LowSpecStarCount = BaseStarCount;

    private const int DustDensityCount = 4;
    private const double LodScalePerDetailStep = 0.25;
    private const double LodScaleBase = 0.5;
    private const double MinObjectDistanceScale = 1.0;
    private const int MaxCachedChunksPerChunkBudget = 8;
    private const int StreamingBudgetDivisor = 16;
    private const int MemoryMbPerFrameDivisor = 16;
    private const long Megabyte = 1024L * 1024L;

    private static readonly int[] DustByDensity = { 0, 300, DefaultDustCount, 560 };

    private SeamlessQualityBinding(WorldQualitySettings settings, bool lowSpec, bool settingsAvailable)
    {
        SettingsAvailable = settingsAvailable;
        LowSpec = lowSpec;
        Preset = settings.Preset;

        GenerationSpeed = settings.GenerationSpeed;
        GenerationRate = settings.GenerationRate;
        StreamingBudget = settings.StreamingBudget;
        LandLod = settings.LandLod;
        ObjectDetail = settings.ObjectDetail;
        ObjectDistance = settings.ObjectDistance;
        AtmosphereQuality = settings.AtmosphereQuality;
        TerrainDetail = settings.TerrainDetail;
        MaxActiveObjects = settings.MaxActiveObjects;
        ChunkBudget = settings.ChunkBudget;
        RenderScale = settings.RenderScale;
        FpsLimit = settings.EffectiveFpsLimit;
        Shadows = settings.Shadows;
        Particles = settings.Particles;
        RamBudgetMb = settings.RamBudgetMb;
        StarCount = settings.StarCount;
        DustDensity = settings.DustDensity;
        TextureDetail = settings.TextureDetail;
        PowerSaving = settings.PowerSaving;

        double lodScale = Math.Clamp(
            LodScaleBase + (LodScalePerDetailStep * settings.ObjectDetail),
            SeamlessStreamingBudget.MinLodDetailScale,
            SeamlessStreamingBudget.MaxLodDetailScale);
        double objectDistanceScale = Math.Clamp(settings.ObjectDistanceScale, 0.25, 4.0);
        if (lowSpec)
        {
            // LowSpec не должен видеть меньше объектов/деталей, чем текущий полёт: не опускаем ниже 1.0.
            lodScale = Math.Max(1.0, lodScale);
            objectDistanceScale = Math.Max(MinObjectDistanceScale, objectDistanceScale);
        }

        LodDetailScale = lodScale;
        DrawDistanceScale = Math.Clamp(settings.ObjectDistanceScale, SeamlessQualityProfile.MinScale, SeamlessQualityProfile.MaxScale);
        ObjectDistanceScale = objectDistanceScale;
        GenerationSpeedMultiplier = Math.Clamp(settings.GenerationSpeed / 100.0, 0.0, SeamlessStreamingBudget.MaxSpeedMultiplier);
        TerrainLodBias = Math.Clamp(settings.LandLodFactor, SeamlessQualityProfile.MinScale, SeamlessQualityProfile.MaxScale);

        SeamlessQualityLevel level = MapLevel(settings.Preset, lowSpec);
        SeamlessQualityProfile baseProfile = SeamlessQualityProfile.ForLevel(level);
        long ramBytes = (long)Math.Clamp(settings.RamBudgetMb, WorldQualitySettings.MinRamBudgetMb, WorldQualitySettings.MaxRamBudgetMb) * Megabyte;
        Profile = (baseProfile with
        {
            Level = level,
            LodDetailScale = LodDetailScale,
            DrawDistanceScale = DrawDistanceScale,
            GenerationSpeedMultiplier = GenerationSpeedMultiplier,
            TerrainLodBias = TerrainLodBias,
            MaxObjectsPerFrame = Math.Clamp(
                settings.StreamingBudget / StreamingBudgetDivisor,
                1,
                SeamlessStreamingBudget.MaxObjectsPerFrameCap),
            MaxChunksPerFrame = Math.Clamp(settings.ChunkBudget, 1, SeamlessStreamingBudget.MaxChunksPerFrameCap),
            MaxCachedObjects = Math.Clamp(settings.MaxActiveObjects, 1, SeamlessStreamingBudget.MaxCachedObjectsCap),
            MaxCachedChunks = Math.Clamp(
                settings.ChunkBudget * MaxCachedChunksPerChunkBudget,
                1,
                SeamlessStreamingBudget.MaxCachedChunksCap),
            MaxMemoryBytesPerFrame = Math.Clamp(
                ramBytes / MemoryMbPerFrameDivisor,
                Megabyte,
                SeamlessStreamingBudget.MaxMemoryBytesPerFrameCap),
            MaxCachedMemoryBytes = Math.Clamp(ramBytes, 32L * Megabyte, SeamlessStreamingBudget.MaxCachedMemoryBytesCap),
        }).Clamped();
        Budget = Profile.ToBudget();
    }

    /// <summary>Удалось ли прочитать пользовательские настройки (false — использован фолбэк).</summary>
    public bool SettingsAvailable { get; }

    /// <summary>Использован ли профиль слабого устройства.</summary>
    public bool LowSpec { get; }

    /// <summary>Разрешённый (не <see cref="WorldQualityPreset.Auto"/>) пресет после <see cref="WorldQualitySettings.Resolve"/>.</summary>
    public WorldQualityPreset Preset { get; }

    /// <summary>Числовой профиль бесшовного мира (для LOD-политики и планировщика).</summary>
    public SeamlessQualityProfile Profile { get; }

    /// <summary>Бюджет стриминга/генерации на кадр (из <see cref="Profile"/>).</summary>
    public SeamlessStreamingBudget Budget { get; }

    /// <summary>Эффективный масштаб дистанций LOD (не ниже 1.0 на LowSpec).</summary>
    public double LodDetailScale { get; }

    /// <summary>Масштаб дальности отрисовки из настроек (без LowSpec-поправки).</summary>
    public double DrawDistanceScale { get; }

    /// <summary>Эффективный множитель дальности объектов (не ниже 1.0 на LowSpec).</summary>
    public double ObjectDistanceScale { get; }

    /// <summary>Множитель скорости генерации (0..4).</summary>
    public double GenerationSpeedMultiplier { get; }

    /// <summary>Множитель Land LOD (0.25..2.0).</summary>
    public double TerrainLodBias { get; }

    /// <summary>Скорость генерации, % (50..200).</summary>
    public int GenerationSpeed { get; }

    /// <summary>Базовый темп генерации, чанков/с.</summary>
    public int GenerationRate { get; }

    /// <summary>Бюджет стриминга на тик, условных единиц.</summary>
    public int StreamingBudget { get; }

    /// <summary>Land LOD (0..4).</summary>
    public int LandLod { get; }

    /// <summary>Детализация объектов (0..3).</summary>
    public int ObjectDetail { get; }

    /// <summary>Дальность отрисовки объектов, %.</summary>
    public int ObjectDistance { get; }

    /// <summary>Качество атмосферы (0..3).</summary>
    public int AtmosphereQuality { get; }

    /// <summary>Детализация террейна (0..3).</summary>
    public int TerrainDetail { get; }

    /// <summary>Лимит активных объектов мира.</summary>
    public int MaxActiveObjects { get; }

    /// <summary>Лимит чанков в работе/очереди.</summary>
    public int ChunkBudget { get; }

    /// <summary>Масштаб рендера, % (50..100).</summary>
    public int RenderScale { get; }

    /// <summary>Эффективный лимит FPS (0 — без ограничения).</summary>
    public int FpsLimit { get; }

    /// <summary>Уровень теней (0..3).</summary>
    public int Shadows { get; }

    /// <summary>Плотность частиц/эффектов (0..3).</summary>
    public int Particles { get; }

    /// <summary>Бюджет ОЗУ под кэши/стриминг, МБ.</summary>
    public int RamBudgetMb { get; }

    /// <summary>Число звёзд неба (100..2000).</summary>
    public int StarCount { get; }

    /// <summary>Плотность космической пыли (0..3).</summary>
    public int DustDensity { get; }

    /// <summary>Детализация текстур (0..3).</summary>
    public int TextureDetail { get; }

    /// <summary>Флаг энергосбережения.</summary>
    public bool PowerSaving { get; }

    /// <summary>
    /// Строит привязку из пользовательских настроек качества мира с фолбэком при ошибке.
    /// </summary>
    /// <param name="settings">Настройки качества мира (может быть <see langword="null"/>).</param>
    /// <param name="lowSpec">Профиль слабого устройства (<c>PlatformProfile.LowSpec</c>).</param>
    /// <returns>Нормализованная привязка; при <see langword="null"/> — <see cref="Fallback"/>.</returns>
    public static SeamlessQualityBinding Get(WorldQualitySettings? settings, bool lowSpec)
    {
        if (settings is null)
        {
            return Fallback(lowSpec);
        }

        try
        {
            WorldQualitySettings resolved = settings.Resolve(lowSpec);
            return new SeamlessQualityBinding(resolved, lowSpec, settingsAvailable: true);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or NotSupportedException)
        {
            return Fallback(lowSpec);
        }
    }

    /// <summary>
    /// Безопасный фолбэк: канонические значения пресета <see cref="WorldQualityPreset.Auto"/>
    /// для устройства (Ilya Anbernic на LowSpec, High School иначе).
    /// </summary>
    /// <param name="lowSpec">Профиль слабого устройства.</param>
    /// <returns>Привязка с <see cref="SettingsAvailable"/> = false.</returns>
    public static SeamlessQualityBinding Fallback(bool lowSpec)
    {
        var settings = new WorldQualitySettings();
        settings.ApplyPreset(WorldQualityPreset.Auto, lowSpec);
        WorldQualitySettings resolved = settings.Resolve(lowSpec);
        return new SeamlessQualityBinding(resolved, lowSpec, settingsAvailable: false);
    }

    /// <summary>Число частиц пыли полёта: LowSpec — прежние 240, иначе по <see cref="DustDensity"/> (2 → 420).</summary>
    /// <param name="lowSpec">Профиль слабого устройства.</param>
    public int DustParticleCount(bool lowSpec)
    {
        if (lowSpec)
        {
            return LowSpecDustCount;
        }

        int density = Math.Clamp(DustDensity, 0, DustDensityCount - 1);
        return DustByDensity[density];
    }

    /// <summary>
    /// Плотность звёзд неба для шейдера <c>space_sky</c>: LowSpec — прежние 0.055,
    /// иначе линейно от <see cref="StarCount"/> относительно 800 звёзд (800 → 0.055).
    /// </summary>
    /// <param name="lowSpec">Профиль слабого устройства.</param>
    public float StarDensity(bool lowSpec)
    {
        if (lowSpec)
        {
            return BaseStarDensity;
        }

        int count = Math.Clamp(StarCount, WorldQualitySettings.MinStarCount, WorldQualitySettings.MaxStarCount);
        return BaseStarDensity * (count / (float)BaseStarCount);
    }

    /// <summary>
    /// Дистанция отсечения далёких объектов (а.е.) относительно опорной дальности полосы:
    /// <c>baseDistanceAu · ObjectDistanceScale</c>. На LowSpec множитель не ниже 1.0.
    /// </summary>
    /// <param name="baseDistanceAu">Опорная дальность (например, дальняя плоскость орбитальной полосы), а.е.</param>
    public double ObjectCullDistanceAu(double baseDistanceAu)
    {
        if (!double.IsFinite(baseDistanceAu) || baseDistanceAu <= 0.0)
        {
            return 0.0;
        }

        return baseDistanceAu * ObjectDistanceScale;
    }

    private static SeamlessQualityLevel MapLevel(WorldQualityPreset preset, bool lowSpec)
    {
        WorldQualityPreset concrete = WorldQualityPresets.ResolvePreset(preset, lowSpec);
        return concrete switch
        {
            WorldQualityPreset.PotatoPc or WorldQualityPreset.IlyaAnbernic => SeamlessQualityLevel.LowSpec,
            WorldQualityPreset.Easy => SeamlessQualityLevel.Low,
            WorldQualityPreset.Gadalka => SeamlessQualityLevel.Medium,
            WorldQualityPreset.HighSchool or WorldQualityPreset.SteamDeck => SeamlessQualityLevel.High,
            WorldQualityPreset.DptQuantumPc2 => SeamlessQualityLevel.Ultra,
            _ => lowSpec ? SeamlessQualityLevel.LowSpec : SeamlessQualityLevel.High,
        };
    }
}
