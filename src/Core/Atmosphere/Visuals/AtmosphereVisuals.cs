using System;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Atmosphere;

/// <summary>Визуальный архетип атмосферы (не физика, а «как это выглядит» на диске и у поверхности).</summary>
public enum AtmosphereVisualArchetype
{
    /// <summary>Вакуум/безвоздушный мир: чёрное небо, звёзды, нет облаков и дымки.</summary>
    Airless = 0,

    /// <summary>Землеподобный мир: голубое небо, водные облака, мягкий терминатор.</summary>
    Earthlike = 1,

    /// <summary>Кислотный мир (Венера): жёлто-белая пелена, сернокислотные облака.</summary>
    Acidic = 2,

    /// <summary>Метановый мир (Титан): оранжевая дымка, метановые облака.</summary>
    Methane = 3,

    /// <summary>Пылевой/марсианский мир: охристая дымка, пылевые бури.</summary>
    Dusty = 4,

    /// <summary>Ледяной мир: бледно-голубая дымка, ледяные перистые облака.</summary>
    Icy = 5,

    /// <summary>Вулканический мир: пепельное небо, тёмные облака, багровое зарево.</summary>
    Volcanic = 6,

    /// <summary>Газовый гигант: полосы, аммиачные/водные облака, плотная дымка.</summary>
    GasGiant = 7,

    /// <summary>Хлорный мир: жёлто-зелёная дымка, кислотные дожди.</summary>
    Chlorine = 8,

    /// <summary>Мир паров металлов и силикатов: тёмные горячие облака.</summary>
    MetalVapor = 9,

    /// <summary>Радиоактивный мир: тяжёлые газы, пыль, зеленоватая дымка.</summary>
    Radioactive = 10,

    /// <summary>Тонкая разрежённая атмосфера без ярко выраженного архетипа.</summary>
    Thin = 11,
}

/// <summary>Тир качества визуала атмосферы (LowSpec → High); влияет только на стоимость шейдера.</summary>
public enum AtmosphereVisualTier
{
    /// <summary>LowSpec/H700: минимум октав и частиц, тот же цвет и плотность.</summary>
    Low = 0,

    /// <summary>Средний тир: компромисс между детализацией и ценой.</summary>
    Medium = 1,

    /// <summary>Полный тир: максимум процедурной детализации.</summary>
    High = 2,
}

/// <summary>
/// Параметры шейдеров планет, облаков и неба поверхности, выведенные из состава атмосферы.
/// </summary>
/// <remarks>
/// <para>
/// Чистые данные без Godot: цвет неба/горизонта/терминатора, дымка, облака (цвет, покрытие,
/// плотность, тип, дрейф), осадки, видимость, затенение солнца и интенсивность ореола планеты.
/// Один и тот же объект годится и для <c>surface_sky.gdshader</c>, и для <c>seamless_planet/atmosphere</c>.
/// </para>
/// <para>
/// Это presentation/read-only вывод: снимок симуляции, digest и golden не затрагиваются.
/// Все значения детерминированы (только входной анализ/сид), без состояния и случайных чисел.
/// </para>
/// </remarks>
public sealed record AtmosphereShaderLook
{
    /// <summary>Визуальный архетип атмосферы.</summary>
    public AtmosphereVisualArchetype Archetype { get; init; } = AtmosphereVisualArchetype.Airless;

    /// <summary>Тир качества, для которого выведен облик.</summary>
    public AtmosphereVisualTier Tier { get; init; } = AtmosphereVisualTier.High;

    /// <summary>Цвет неба в зените (полный день, display-referred RGB).</summary>
    public AtmosphereColor SkyZenith { get; init; } = AtmosphereColor.Black;

    /// <summary>Цвет неба у горизонта (полный день).</summary>
    public AtmosphereColor SkyHorizon { get; init; } = AtmosphereColor.Black;

    /// <summary>Тёплый цвет терминатора/заката.</summary>
    public AtmosphereColor Terminator { get; init; } = AtmosphereColor.Black;

    /// <summary>Цвет дымки (газ + аэрозоль + облачная пелена).</summary>
    public AtmosphereColor Haze { get; init; } = AtmosphereColor.Black;

    /// <summary>Плотность дымки [0, 1] (1 − exp(−оптическая толща)).</summary>
    public float HazeDensity01 { get; init; }

    /// <summary>Затенение прямого солнечного света дымкой [0, 1].</summary>
    public float SunDimming01 { get; init; }

    /// <summary>Видимость звёзд на дневном небе [0, 1] (1 — вакуум).</summary>
    public float StarVisibility01 { get; init; } = 1.0f;

    /// <summary>Химия основного облачного слоя.</summary>
    public AtmosphereCloudType CloudKind { get; init; } = AtmosphereCloudType.None;

    /// <summary>Цвет облаков (для None — цвет дымки).</summary>
    public AtmosphereColor CloudColor { get; init; } = AtmosphereColor.Black;

    /// <summary>Покрытие неба облаками [0, 1].</summary>
    public float CloudCoverage01 { get; init; }

    /// <summary>Плотность/непрозрачность основного облачного слоя [0, 1].</summary>
    public float CloudDensity01 { get; init; }

    /// <summary>Число октав процедурного шума облаков (зависит от тира качества).</summary>
    public int CloudOctaves { get; init; } = AtmosphereVisuals.HighCloudOctaves;

    /// <summary>Относительная скорость дрейфа облаков [0, 1] (пыль/пепел быстрее, метан/гиганты медленнее).</summary>
    public float CloudDrift01 { get; init; }

    /// <summary>Тип осадков.</summary>
    public AtmospherePrecipitationKind Precipitation { get; init; } = AtmospherePrecipitationKind.None;

    /// <summary>Цвет осадков (капли/хлопья/пепел).</summary>
    public AtmosphereColor PrecipitationColor { get; init; } = AtmosphereColor.Black;

    /// <summary>Интенсивность осадков [0, 1].</summary>
    public float PrecipitationIntensity01 { get; init; }

    /// <summary>Доля осадков, долетающих до поверхности [0, 1] (Венера — почти ноль).</summary>
    public float PrecipitationReachesSurface01 { get; init; }

    /// <summary>Интенсивность атмосферного ореола планеты [0.2, 1.3].</summary>
    public float PlanetRimIntensity01 { get; init; }

    /// <summary>Сила тёплой полосы терминатора [0, 1].</summary>
    public float TerminatorStrength01 { get; init; }

    /// <summary>Горизонтальная видимость у поверхности, км (500 — вакуум).</summary>
    public float VisibilityKm { get; init; } = AtmosphereVisuals.MaxVisibilityKm;

    /// <summary>Есть ли заметные облака.</summary>
    public bool HasClouds => CloudKind != AtmosphereCloudType.None && CloudCoverage01 > 0.01f;

    /// <summary>Есть ли заметные осадки.</summary>
    public bool HasPrecipitation
        => Precipitation != AtmospherePrecipitationKind.None && PrecipitationIntensity01 > 0.01f;

    /// <summary>Безвоздушный мир (нет ни неба, ни облаков, ни дымки).</summary>
    public bool IsAirless => Archetype == AtmosphereVisualArchetype.Airless;
}

/// <summary>
/// Детерминированный вывод визуального облика атмосферы для шейдеров из состава и колонки.
/// </summary>
/// <remarks>
/// <para>
/// Источник истины — <see cref="AtmosphereEnvironment"/> (оптика, облака, погода). Архетип
/// (<see cref="AtmosphereVisualArchetype"/>) определяется по химии, а не по типу планеты, поэтому
/// кислотный/метановый/пылевой мир читается и на нестандартном составе.
/// </para>
/// <para>
/// Тир качества меняет только стоимость (<see cref="AtmosphereShaderLook.CloudOctaves"/>), но не
/// цвет/плотность: LowSpec видит ту же планету, просто с меньшим числом октав шума.
/// </para>
/// </remarks>
public static class AtmosphereVisuals
{
    /// <summary>Число октав облаков на LowSpec.</summary>
    public const int LowCloudOctaves = 1;

    /// <summary>Число октав облаков на среднем тире.</summary>
    public const int MediumCloudOctaves = 2;

    /// <summary>Число октав облаков на полном тире.</summary>
    public const int HighCloudOctaves = 3;

    /// <summary>Максимальная видимость (вакуум), км.</summary>
    public const float MaxVisibilityKm = 500.0f;

    private const double ChlorineFraction = 0.02;
    private const double SulfurFraction = 0.05;
    private const double SulfurTemperatureK = 400.0;
    private const double NobleFraction = 0.30;
    private const double ColdWorldTemperatureK = 200.0;

    /// <summary>Архетип по типу пресета (для уже посчитанного атмосферного паспорта поверхности).</summary>
    /// <param name="preset">Пресет, из которого получен состав.</param>
    /// <param name="cloudKind">Тип основного облачного слоя.</param>
    /// <returns>Визуальный архетип.</returns>
    public static AtmosphereVisualArchetype ArchetypeFor(AtmospherePresetKind preset, AtmosphereCloudType cloudKind)
        => preset switch
        {
            AtmospherePresetKind.Airless => AtmosphereVisualArchetype.Airless,
            AtmospherePresetKind.VenusianAcid => AtmosphereVisualArchetype.Acidic,
            AtmospherePresetKind.Earthlike => AtmosphereVisualArchetype.Earthlike,
            AtmospherePresetKind.ThinMartian => AtmosphereVisualArchetype.Dusty,
            AtmospherePresetKind.TitanMethane => AtmosphereVisualArchetype.Methane,
            AtmospherePresetKind.Icy => AtmosphereVisualArchetype.Icy,
            AtmospherePresetKind.Volcanic => AtmosphereVisualArchetype.Volcanic,
            AtmospherePresetKind.GasGiant => AtmosphereVisualArchetype.GasGiant,
            AtmospherePresetKind.ExoticChlorine => AtmosphereVisualArchetype.Chlorine,
            AtmospherePresetKind.ExoticMetalVapor => AtmosphereVisualArchetype.MetalVapor,
            AtmospherePresetKind.Radioactive => AtmosphereVisualArchetype.Radioactive,
            _ => ArchetypeForClouds(cloudKind),
        };

    /// <summary>Архетип только по типу основного облачного слоя (без химии).</summary>
    /// <param name="cloudKind">Тип облачного слоя.</param>
    /// <returns>Визуальный архетип; <see cref="AtmosphereVisualArchetype.Thin"/> для неизвестного.</returns>
    public static AtmosphereVisualArchetype ArchetypeForClouds(AtmosphereCloudType cloudKind) => cloudKind switch
    {
        AtmosphereCloudType.SulfuricAcid => AtmosphereVisualArchetype.Acidic,
        AtmosphereCloudType.Methane => AtmosphereVisualArchetype.Methane,
        AtmosphereCloudType.Dust => AtmosphereVisualArchetype.Dusty,
        AtmosphereCloudType.VolcanicAsh => AtmosphereVisualArchetype.Volcanic,
        AtmosphereCloudType.MetalSilicate => AtmosphereVisualArchetype.MetalVapor,
        AtmosphereCloudType.IceCirrus => AtmosphereVisualArchetype.Icy,
        AtmosphereCloudType.Ammonia => AtmosphereVisualArchetype.GasGiant,
        AtmosphereCloudType.Water => AtmosphereVisualArchetype.Earthlike,
        AtmosphereCloudType.PhotochemicalHaze => AtmosphereVisualArchetype.Dusty,
        _ => AtmosphereVisualArchetype.Thin,
    };

    /// <summary>Тир качества по настройке <c>AtmosphereQuality</c> (0…3).</summary>
    /// <param name="atmosphereQuality">Качество атмосферы из настроек мира.</param>
    /// <returns>Тир визуала.</returns>
    public static AtmosphereVisualTier TierFromAtmosphereQuality(int atmosphereQuality) => atmosphereQuality switch
    {
        <= 1 => AtmosphereVisualTier.Low,
        2 => AtmosphereVisualTier.Medium,
        _ => AtmosphereVisualTier.High,
    };

    /// <summary>Число октав облаков для тира.</summary>
    /// <param name="tier">Тир качества.</param>
    /// <returns>1/2/3 октавы.</returns>
    public static int CloudOctavesFor(AtmosphereVisualTier tier) => tier switch
    {
        AtmosphereVisualTier.Low => LowCloudOctaves,
        AtmosphereVisualTier.Medium => MediumCloudOctaves,
        _ => HighCloudOctaves,
    };

    /// <summary>Пустой (безвоздушный) облик: чёрное небо, звёзды, нет облаков и дымки.</summary>
    /// <param name="tier">Тир качества.</param>
    /// <returns>Облик вакуума.</returns>
    public static AtmosphereShaderLook Airless(AtmosphereVisualTier tier = AtmosphereVisualTier.High) => new()
    {
        Archetype = AtmosphereVisualArchetype.Airless,
        Tier = tier,
        SkyZenith = AtmosphereColor.Black,
        SkyHorizon = AtmosphereColor.Black,
        Terminator = AtmosphereColor.Black,
        Haze = AtmosphereColor.Black,
        HazeDensity01 = 0.0f,
        SunDimming01 = 0.0f,
        StarVisibility01 = 1.0f,
        CloudKind = AtmosphereCloudType.None,
        CloudColor = AtmosphereColor.Black,
        CloudCoverage01 = 0.0f,
        CloudDensity01 = 0.0f,
        CloudOctaves = CloudOctavesFor(tier),
        CloudDrift01 = 0.0f,
        Precipitation = AtmospherePrecipitationKind.None,
        PrecipitationColor = AtmosphereColor.Black,
        PrecipitationIntensity01 = 0.0f,
        PrecipitationReachesSurface01 = 0.0f,
        PlanetRimIntensity01 = 0.0f,
        TerminatorStrength01 = 0.0f,
        VisibilityKm = MaxVisibilityKm,
    };

    /// <summary>
    /// Выводит параметры шейдеров из полного анализа состава атмосферы.
    /// </summary>
    /// <param name="environment">Анализ колонки (оптика, облака, погода).</param>
    /// <param name="tier">Тир качества визуала.</param>
    /// <returns>Детерминированный облик для шейдеров.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="environment"/> равен <see langword="null"/>.</exception>
    public static AtmosphereShaderLook Derive(
        AtmosphereEnvironment environment,
        AtmosphereVisualTier tier = AtmosphereVisualTier.High)
    {
        ArgumentNullException.ThrowIfNull(environment);
        if (!environment.HasAtmosphere)
        {
            return Airless(tier);
        }

        AtmosphereOpticalProperties optics = environment.Optics;
        AtmosphereCloudProfile clouds = environment.Clouds;
        AtmosphereWeather weather = environment.Weather;
        AtmosphereVisualArchetype archetype = Classify(environment);

        AtmosphereCloudLayer? primary = clouds.Primary;
        AtmosphereColor cloudColor = primary?.Color ?? optics.CloudSkyColor;
        if (cloudColor.Luminance <= 0.0)
        {
            cloudColor = optics.HazeColor;
        }

        double opticalDepth = optics.GasHazeOpticalDepth + optics.CloudSkyOpticalDepth;
        float hazeDensity = Clamp01(1.0 - Math.Exp(-Math.Max(0.0, optics.HazeOpticalDepth)));
        float rim = Clamp(
            (float)(0.30 + (0.85 * (1.0 - Math.Exp(-0.6 * Math.Max(0.0, opticalDepth))))),
            0.2f,
            1.3f);

        float stars = Clamp01(1.0f - (1.9f * (float)optics.SkyLuminance01));
        if (archetype is AtmosphereVisualArchetype.Dusty
            or AtmosphereVisualArchetype.Volcanic
            or AtmosphereVisualArchetype.Acidic
            or AtmosphereVisualArchetype.MetalVapor)
        {
            // Пыль/пепел/плотная пелена прячут звёзды даже на ночной стороне.
            stars *= 0.35f;
        }

        AtmosphereColor terminator = optics.SunsetColor;
        if (primary is not null && AtmosphereCloudModel.IsParticulate(primary.Kind))
        {
            // У пылевых/пепельных миров терминатор окрашен аэрозолем, а не чистым закатом.
            terminator = terminator.Lerp(cloudColor, 0.35);
        }

        return new AtmosphereShaderLook
        {
            Archetype = archetype,
            Tier = tier,
            SkyZenith = optics.SkyColorZenith,
            SkyHorizon = optics.SkyColorHorizon,
            Terminator = terminator,
            Haze = optics.HazeColor,
            HazeDensity01 = hazeDensity,
            SunDimming01 = Clamp01(optics.SunDimming01),
            StarVisibility01 = stars,
            CloudKind = clouds.PrimaryKind,
            CloudColor = cloudColor,
            CloudCoverage01 = Clamp01(clouds.PrimaryCoverage01),
            CloudDensity01 = Clamp01(clouds.PrimaryDensity01),
            CloudOctaves = CloudOctavesFor(tier),
            CloudDrift01 = DriftFor(archetype),
            Precipitation = weather.Precipitation,
            PrecipitationColor = PrecipitationColor(weather.Precipitation, cloudColor),
            PrecipitationIntensity01 = Clamp01(weather.PrecipitationIntensity01),
            PrecipitationReachesSurface01 = weather.PrecipitationReachesSurface ? 1.0f : 0.3f,
            PlanetRimIntensity01 = rim,
            TerminatorStrength01 = Clamp((float)(0.45 + (0.55 * optics.SunDimming01)), 0.2f, 1.0f),
            VisibilityKm = Clamp((float)optics.VisibilityKm, 0.05f, MaxVisibilityKm),
        };
    }

    /// <summary>Анализ стандартного пресета и вывод облика шейдеров.</summary>
    /// <param name="kind">Идентификатор пресета (не <see cref="AtmospherePresetKind.Custom"/>).</param>
    /// <param name="tier">Тир качества.</param>
    /// <returns>Детерминированный облик.</returns>
    public static AtmosphereShaderLook ForPreset(
        AtmospherePresetKind kind,
        AtmosphereVisualTier tier = AtmosphereVisualTier.High)
        => Derive(AtmosphereCompositionAnalyzer.AnalyzePreset(kind), tier);

    /// <summary>
    /// Генерирует атмосферу планеты от сидов и сразу выводит облик шейдеров (детерминированно).
    /// </summary>
    /// <param name="worldSeed">Сид мира/планеты для генератора атмосферы.</param>
    /// <param name="planetSeed">Сид планеты.</param>
    /// <param name="planetType">Тип планеты.</param>
    /// <param name="biome">Климатический биом.</param>
    /// <param name="tier">Тир качества.</param>
    /// <returns>Детерминированный облик.</returns>
    public static AtmosphereShaderLook ForPlanet(
        ulong worldSeed,
        ulong planetSeed,
        PlanetType planetType,
        AtmosphereBiome biome,
        AtmosphereVisualTier tier = AtmosphereVisualTier.High)
        => Derive(AtmosphereGenerator.Generate(worldSeed, planetSeed, planetType, biome), tier);

    /// <summary>
    /// Классифицирует визуальный архетип по химии и облакам (не по типу планеты).
    /// </summary>
    /// <param name="environment">Анализ колонки атмосферы.</param>
    /// <returns>Визуальный архетип.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="environment"/> равен <see langword="null"/>.</exception>
    public static AtmosphereVisualArchetype Classify(AtmosphereEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(environment);
        if (!environment.HasAtmosphere)
        {
            return AtmosphereVisualArchetype.Airless;
        }

        AtmosphereCloudProfile clouds = environment.Clouds;
        AtmosphereComposition composition = environment.Column.Composition;
        if (environment.Preset != AtmospherePresetKind.Custom)
        {
            // Генератор/анализатор пресета уже знает архетип: не переопределяем его пылью/пеплом.
            return ArchetypeFor(environment.Preset, clouds.PrimaryKind);
        }

        switch (clouds.PrimaryKind)
        {
            case AtmosphereCloudType.SulfuricAcid:
                return AtmosphereVisualArchetype.Acidic;
            case AtmosphereCloudType.Methane:
                return AtmosphereVisualArchetype.Methane;
            case AtmosphereCloudType.Dust:
                return AtmosphereVisualArchetype.Dusty;
            case AtmosphereCloudType.VolcanicAsh:
                return AtmosphereVisualArchetype.Volcanic;
            case AtmosphereCloudType.MetalSilicate:
                return AtmosphereVisualArchetype.MetalVapor;
            case AtmosphereCloudType.IceCirrus:
                return AtmosphereVisualArchetype.Icy;
            case AtmosphereCloudType.Ammonia:
                return AtmosphereVisualArchetype.GasGiant;
            case AtmosphereCloudType.Water:
                return environment.PlanetType == PlanetType.Ice
                    ? AtmosphereVisualArchetype.Icy
                    : AtmosphereVisualArchetype.Earthlike;
            case AtmosphereCloudType.PhotochemicalHaze:
                return PhotochemicalArchetype(environment);
        }

        return FallbackArchetype(environment, composition);
    }

    /// <summary>Цвет осадков по типу (кислота жёлто-зелёная, вода голубоватая, пепел тёмно-серый).</summary>
    /// <param name="kind">Тип осадков.</param>
    /// <param name="cloudColor">Цвет облачного слоя (основа для пепла/дымки).</param>
    /// <returns>Цвет осадков.</returns>
    public static AtmosphereColor PrecipitationColor(AtmospherePrecipitationKind kind, AtmosphereColor cloudColor)
        => kind switch
        {
            AtmospherePrecipitationKind.AcidRain => new AtmosphereColor(0.82, 0.92, 0.34),
            AtmospherePrecipitationKind.WaterRain => new AtmosphereColor(0.72, 0.84, 0.98),
            AtmospherePrecipitationKind.MethaneRain => new AtmosphereColor(0.62, 0.80, 0.90),
            AtmospherePrecipitationKind.Snow => new AtmosphereColor(0.94, 0.97, 1.0),
            AtmospherePrecipitationKind.AshFall => cloudColor.Lerp(new AtmosphereColor(0.46, 0.39, 0.34), 0.55),
            _ => cloudColor,
        };

    private static AtmosphereVisualArchetype PhotochemicalArchetype(AtmosphereEnvironment environment)
    {
        AtmosphereComposition composition = environment.Column.Composition;
        if (composition.GetFraction(AtmosphereSpecies.Cl2) >= ChlorineFraction)
        {
            return AtmosphereVisualArchetype.Chlorine;
        }

        if (composition.GetFraction(AtmosphereSpecies.SO2) >= SulfurFraction
            && environment.Column.SurfaceTemperatureK >= SulfurTemperatureK)
        {
            return AtmosphereVisualArchetype.Volcanic;
        }

        if (composition.GetFraction(AtmosphereSpecies.CH4) >= 0.01)
        {
            return AtmosphereVisualArchetype.Methane;
        }

        return AtmosphereVisualArchetype.Dusty;
    }

    private static AtmosphereVisualArchetype FallbackArchetype(
        AtmosphereEnvironment environment,
        AtmosphereComposition composition)
    {
        AtmosphereColumn column = environment.Column;
        double volatileGas = composition.GetFraction(AtmosphereSpecies.H2)
            + composition.GetFraction(AtmosphereSpecies.He);
        if (volatileGas >= 0.5)
        {
            return AtmosphereVisualArchetype.GasGiant;
        }

        if (composition.GetFraction(AtmosphereSpecies.CH4) >= 0.01)
        {
            return IsColdWorld(column) ? AtmosphereVisualArchetype.Methane : AtmosphereVisualArchetype.Thin;
        }

        double noble = composition.GetFraction(AtmosphereSpecies.Ar)
            + composition.GetFraction(AtmosphereSpecies.Xe)
            + composition.GetFraction(AtmosphereSpecies.Kr)
            + composition.GetFraction(AtmosphereSpecies.Rn);
        if (noble >= NobleFraction)
        {
            return AtmosphereVisualArchetype.Radioactive;
        }

        if (environment.PlanetType == PlanetType.Ice || IsColdWorld(column))
        {
            return AtmosphereVisualArchetype.Icy;
        }

        if (environment.PlanetType == PlanetType.Desert
            && composition.GetFraction(AtmosphereSpecies.CO2) >= 0.5)
        {
            return AtmosphereVisualArchetype.Dusty;
        }

        return environment.PlanetType switch
        {
            PlanetType.Oceanic or PlanetType.Jungle => AtmosphereVisualArchetype.Earthlike,
            PlanetType.Volcanic or PlanetType.Toxic => AtmosphereVisualArchetype.Acidic,
            PlanetType.Radioactive => AtmosphereVisualArchetype.Radioactive,
            PlanetType.GasGiant => AtmosphereVisualArchetype.GasGiant,
            _ => AtmosphereVisualArchetype.Thin,
        };
    }

    private static bool IsColdWorld(AtmosphereColumn column)
        => column.SurfaceTemperatureK <= ColdWorldTemperatureK;

    private static float DriftFor(AtmosphereVisualArchetype archetype) => archetype switch
    {
        AtmosphereVisualArchetype.Airless => 0.0f,
        AtmosphereVisualArchetype.Dusty => 1.0f,
        AtmosphereVisualArchetype.Volcanic => 0.8f,
        AtmosphereVisualArchetype.Earthlike => 0.6f,
        AtmosphereVisualArchetype.Icy => 0.5f,
        AtmosphereVisualArchetype.Acidic => 0.35f,
        AtmosphereVisualArchetype.Methane => 0.30f,
        AtmosphereVisualArchetype.GasGiant => 0.25f,
        AtmosphereVisualArchetype.Chlorine => 0.55f,
        AtmosphereVisualArchetype.MetalVapor => 0.7f,
        AtmosphereVisualArchetype.Radioactive => 0.65f,
        _ => 0.5f,
    };

    private static float Clamp01(double value)
        => double.IsFinite(value) ? (float)Math.Clamp(value, 0.0, 1.0) : 0.0f;

    private static float Clamp(float value, float min, float max)
        => float.IsFinite(value) ? Math.Clamp(value, min, max) : min;
}