using System;
using System.Globalization;
using System.Text;
using DarkSpace.Core.Seamless;
using DarkSpace.Core.UI;

namespace DarkSpace.Core.Landing;

/// <summary>
/// План качества 3D-сцены поверхности: пресеты качества мира (<see cref="WorldQualitySettings"/>)
/// превращаются в конкретные числа участка — сетка рельефа (Land LOD/детализация террейна),
/// число облаков и осадков (частицы/атмосфера), тени и энергосбережение.
/// </summary>
/// <remarks>
/// <para>
/// Чистое ядро без Godot: значения только читаются адаптером <c>SurfaceWorldView</c>.
/// До появления плана поверхность использовала жёстко зашитые константы
/// (60/34 сегмента, 26/11 облаков, 96/30 осадков, ортогональные тени 140 м) — High School
/// воспроизводит их один в один, поэтому обычный ПК видит прежнюю картинку.
/// </para>
/// <para>
/// Детерминизм: целые числа, зависят только от полей настроек и <c>lowSpec</c>;
/// равенство записей сравнивает все поля по значению. Настройки не мутируются.
/// </para>
/// </remarks>
public sealed record SurfaceQualityPlan
{
    /// <summary>Минимальное число сегментов сетки рельефа на обычном устройстве.</summary>
    public const int MinTerrainSegments = 24;

    /// <summary>Максимальное число сегментов сетки рельефа.</summary>
    public const int MaxTerrainSegments = 96;

    /// <summary>Сегменты рельефа High School (прежняя константа поверхности).</summary>
    public const int DefaultTerrainSegments = 60;

    /// <summary>Сегменты рельефа на LowSpec (прежняя константа поверхности).</summary>
    public const int LowSpecTerrainSegments = 34;

    /// <summary>Минимальное число облаков на обычном устройстве.</summary>
    public const int MinCloudCount = 6;

    /// <summary>Максимальное число облаков.</summary>
    public const int MaxCloudCount = 32;

    /// <summary>Облака High School (прежняя константа поверхности).</summary>
    public const int DefaultCloudCount = 26;

    /// <summary>Облака на LowSpec (прежняя константа поверхности).</summary>
    public const int LowSpecCloudCount = 11;

    /// <summary>Минимальное число частиц осадков на обычном устройстве.</summary>
    public const int MinPrecipitationCount = 24;

    /// <summary>Максимальное число частиц осадков.</summary>
    public const int MaxPrecipitationCount = 96;

    /// <summary>Осадки High School (прежняя константа поверхности).</summary>
    public const int DefaultPrecipitationCount = 96;

    /// <summary>Осадки на LowSpec (прежняя константа поверхности).</summary>
    public const int LowSpecPrecipitationCount = 30;

    /// <summary>Шаг сетки рельефа за одну ступень Land LOD.</summary>
    public const int SegmentsPerLandLod = 6;

    /// <summary>Шаг сетки рельефа за одну ступень детализации террейна.</summary>
    public const int SegmentsPerTerrainDetail = 5;

    /// <summary>Прибавка облаков за одну ступень плотности частиц.</summary>
    public const int CloudsPerParticleStep = 4;

    /// <summary>Прибавка облаков за одну ступень качества атмосферы.</summary>
    public const int CloudsPerAtmosphereStep = 3;

    /// <summary>Прибавка частиц осадков за одну ступень плотности частиц.</summary>
    public const int PrecipitationPerParticleStep = 16;

    /// <summary>Дальность теней одного каскада (уровень теней 1), метры.</summary>
    public const float ShadowDistanceStep = 70.0f;

    /// <summary>Пресет, из которого выведен план (после разрешения <c>Auto</c>).</summary>
    public WorldQualityPreset Preset { get; init; } = WorldQualityPreset.HighSchool;

    /// <summary>Заголовок пресета для журнала (например, «High School»).</summary>
    public string PresetTitle { get; init; } = "High School";

    /// <summary>Профиль слабого устройства (<c>PlatformProfile.LowSpec</c>), учтённый при разрешении.</summary>
    public bool LowSpec { get; init; }

    /// <summary>Число сегментов сетки рельефа (сторона без последнего узла).</summary>
    public int TerrainSegments { get; init; } = DefaultTerrainSegments;

    /// <summary>Целевое число облачных блобов (погода может уменьшить его пропорционально покрытию).</summary>
    public int CloudCount { get; init; } = DefaultCloudCount;

    /// <summary>Базовое число частиц осадков (погода может уменьшить его пропорционально интенсивности).</summary>
    public int PrecipitationCount { get; init; } = DefaultPrecipitationCount;

    /// <summary>Уровень теней (0..3): 0 — карта теней не считается.</summary>
    public int Shadows { get; init; } = 2;

    /// <summary>Дальность теней, метры (0 — тени выключены).</summary>
    public float ShadowMaxDistance { get; init; } = 140.0f;

    /// <summary>Энергосбережение: облака/осадки обновляются через кадр.</summary>
    public bool PowerSaving { get; init; }

    /// <summary>Щадящий режим шейдера поверхности (<c>low_spec</c>): меньше октав микродетали.</summary>
    public bool LowSpecShaders { get; init; }

    /// <summary>Эталон обычного ПК (High School): прежние константы поверхности без изменений.</summary>
    public static SurfaceQualityPlan Default => FromPreset(WorldQualityPreset.HighSchool, lowSpec: false);

    /// <summary>
    /// Строит план из пользовательских настроек качества мира; <see langword="null"/> или <c>Auto</c>
    /// разрешаются в авто-пресет устройства (High School на ПК, Илья Anbernic на LowSpec).
    /// </summary>
    /// <param name="settings">Настройки качества мира (может быть <see langword="null"/>).</param>
    /// <param name="lowSpec">Профиль слабого устройства (<c>PlatformProfile.LowSpec</c>).</param>
    public static SurfaceQualityPlan From(WorldQualitySettings? settings, bool lowSpec)
    {
        WorldQualitySettings source = settings ?? new WorldQualitySettings();
        WorldQualitySettings resolved = source.Resolve(lowSpec);
        return Create(resolved, lowSpec);
    }

    /// <summary>
    /// Строит план из уже нормализованной привязки бесшовного мира, чтобы поверхность, полёт и
    /// бесшовная сцена читали одни и те же значения (<c>Auto</c> уже разрешён).
    /// </summary>
    /// <param name="binding">Привязка качества (не может быть <see langword="null"/>).</param>
    public static SurfaceQualityPlan From(SeamlessQualityBinding binding)
    {
        ArgumentNullException.ThrowIfNull(binding);
        return Create(binding);
    }

    /// <summary>Строит план из канонического пресета (для тестов и стендов).</summary>
    /// <param name="preset">Пресет качества мира.</param>
    /// <param name="lowSpec">Профиль слабого устройства.</param>
    public static SurfaceQualityPlan FromPreset(WorldQualityPreset preset, bool lowSpec)
    {
        var settings = new WorldQualitySettings();
        settings.ApplyPreset(preset, lowSpec);
        return From(settings, lowSpec);
    }

    /// <summary>
    /// Короткая строка плана для журнала (инвариантная культура, стабильный формат).
    /// </summary>
    public string Describe()
    {
        var text = new StringBuilder();
        text.Append(PresetTitle);
        text.Append(" | рельеф ").Append(TerrainSegments.ToString(CultureInfo.InvariantCulture));
        text.Append(" | облака ").Append(CloudCount.ToString(CultureInfo.InvariantCulture));
        text.Append(" | осадки ").Append(PrecipitationCount.ToString(CultureInfo.InvariantCulture));
        text.Append(" | тени ").Append(Shadows.ToString(CultureInfo.InvariantCulture));
        if (Shadows > 0)
        {
            text.Append('/').Append(ShadowMaxDistance.ToString("0", CultureInfo.InvariantCulture)).Append(" м");
        }

        text.Append(" | энерго ").Append(PowerSaving ? "да" : "нет");
        text.Append(" | low_spec ").Append(LowSpecShaders ? "да" : "нет");
        return text.ToString();
    }

    private static SurfaceQualityPlan Create(WorldQualitySettings settings, bool lowSpec)
        => Create(
            settings.Preset,
            WorldQualityPresets.Get(settings.Preset).Title,
            lowSpec,
            settings.LandLod,
            settings.TerrainDetail,
            settings.Particles,
            settings.AtmosphereQuality,
            settings.Shadows,
            settings.PowerSaving);

    private static SurfaceQualityPlan Create(SeamlessQualityBinding binding)
        => Create(
            binding.Preset,
            WorldQualityPresets.Get(binding.Preset).Title,
            binding.LowSpec,
            binding.LandLod,
            binding.TerrainDetail,
            binding.Particles,
            binding.AtmosphereQuality,
            binding.Shadows,
            binding.PowerSaving);

    /// <summary>Единая формула плана: оба входа (настройки и привязка) дают одинаковые числа.</summary>
    private static SurfaceQualityPlan Create(
        WorldQualityPreset preset,
        string presetTitle,
        bool lowSpec,
        int landLod,
        int terrainDetail,
        int particles,
        int atmosphere,
        int shadows,
        bool powerSaving)
    {
        landLod = Math.Clamp(landLod, WorldQualitySettings.MinLandLod, WorldQualitySettings.MaxLandLod);
        terrainDetail = Math.Clamp(
            terrainDetail,
            WorldQualitySettings.MinTerrainDetail,
            WorldQualitySettings.MaxTerrainDetail);
        particles = Math.Clamp(particles, WorldQualitySettings.MinParticles, WorldQualitySettings.MaxParticles);
        atmosphere = Math.Clamp(
            atmosphere,
            WorldQualitySettings.MinAtmosphereQuality,
            WorldQualitySettings.MaxAtmosphereQuality);
        shadows = Math.Clamp(shadows, WorldQualitySettings.MinShadows, WorldQualitySettings.MaxShadows);

        // LowSpec сохраняет прежние 34 сегмента/11 облаков/30 капель как нижнюю границу:
        // пресет может только улучшить картинку, но не ухудшить её относительно старого LowSpec.
        int baseSegments = lowSpec ? LowSpecTerrainSegments : DefaultTerrainSegments;
        int minSegments = lowSpec ? LowSpecTerrainSegments : MinTerrainSegments;
        int terrainSegments = Math.Clamp(
            baseSegments
                + ((landLod - WorldQualitySettings.DefaultLandLod) * SegmentsPerLandLod)
                + ((terrainDetail - WorldQualitySettings.DefaultTerrainDetail) * SegmentsPerTerrainDetail),
            minSegments,
            MaxTerrainSegments);

        int baseClouds = lowSpec ? LowSpecCloudCount : DefaultCloudCount;
        int minClouds = lowSpec ? LowSpecCloudCount : MinCloudCount;
        int clouds = Math.Clamp(
            baseClouds
                + ((particles - WorldQualitySettings.DefaultParticles) * CloudsPerParticleStep)
                + ((atmosphere - WorldQualitySettings.DefaultAtmosphereQuality) * CloudsPerAtmosphereStep),
            minClouds,
            MaxCloudCount);

        int basePrecipitation = lowSpec ? LowSpecPrecipitationCount : DefaultPrecipitationCount;
        int minPrecipitation = lowSpec ? LowSpecPrecipitationCount : MinPrecipitationCount;
        int precipitation = Math.Clamp(
            basePrecipitation + ((particles - WorldQualitySettings.DefaultParticles) * PrecipitationPerParticleStep),
            minPrecipitation,
            MaxPrecipitationCount);

        return new SurfaceQualityPlan
        {
            Preset = preset,
            PresetTitle = presetTitle,
            LowSpec = lowSpec,
            TerrainSegments = terrainSegments,
            CloudCount = clouds,
            PrecipitationCount = precipitation,
            Shadows = shadows,
            ShadowMaxDistance = shadows == 0 ? 0.0f : ShadowDistanceStep * shadows,
            PowerSaving = powerSaving,
            LowSpecShaders = lowSpec,
        };
    }
}