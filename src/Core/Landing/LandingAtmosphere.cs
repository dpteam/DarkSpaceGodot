using System;
using System.Text;
using DarkSpace.Core.Atmosphere;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Landing;

/// <summary>
/// Атмосферный «паспорт» планеты для посадки/поверхности: цвет неба/горизонта/заката и дымки из
/// <see cref="AtmosphereOptics"/>, облачный слой из <see cref="AtmosphereCloudProfile"/>, осадки и ветер
/// из <see cref="AtmosphereWeather"/>, опасности/защита из <see cref="AtmosphereToxicityAssessment"/>,
/// парник/радиация из <see cref="AtmosphereGreenhouseProfile"/>/<see cref="AtmosphereRadiationProfile"/>.
/// </summary>
/// <remarks>
/// <para>
/// Чистые данные без Godot, времени и состояния: одно и то же значение получается на снижении, касании,
/// поверхности и взлёте, потому что генерируется от <c>(planetSeed, type, biome)</c> детерминированно
/// через <see cref="AtmosphereGenerator"/> (сид = сид планеты, биом — из <see cref="LandingBiome"/>).
/// Это представление/read-only данные: <c>SimulationSnapshot</c>, digest и golden не затрагиваются.
/// </para>
/// <para>
/// Цвета хранятся в display-referred диапазоне 0..1 и являются исходными «полным днём»: методы
/// <see cref="SkyTopFor"/>/<see cref="SkyHorizonFor"/>/<see cref="HazeFor"/> применяют сторону дня,
/// затемнение ночью и тёплый закат у горизонта, не меняя сами данные.
/// </para>
/// </remarks>
public readonly record struct LandingAtmosphereLook
{
    /// <summary>Создаёт пустой атмосферный паспорт (все поля по умолчанию, нет атмосферы).</summary>
    public LandingAtmosphereLook()
    {
    }

    /// <summary>Пустое значение (нет данных/нет атмосферы): используется до генерации и для вакуума.</summary>
    public static LandingAtmosphereLook Empty => new();

    /// <summary>Есть ли у планеты атмосфера (давление &gt; 0 и непустой состав).</summary>
    public bool HasAtmosphere { get; init; }

    /// <summary>Пресет-архетип состава (Венера/Земля/Титан/лёд/вулкан и т. д.).</summary>
    public AtmospherePresetKind Preset { get; init; }

    /// <summary>Эффективный климатический биом генератора атмосферы.</summary>
    public AtmosphereBiome Biome { get; init; }

    /// <summary>Машиночитаемый слаг состава (пусто для вакуума).</summary>
    public string CompositionCode { get; init; } = string.Empty;

    /// <summary>Цвет неба в зените при полном дне (из <see cref="AtmosphereOpticalProperties.SkyColorZenith"/>).</summary>
    public RgbColor SkyTop { get; init; }

    /// <summary>Цвет неба у горизонта при полном дне.</summary>
    public RgbColor SkyHorizon { get; init; }

    /// <summary>Цвет заката/терминатора.</summary>
    public RgbColor Sunset { get; init; }

    /// <summary>Цвет атмосферной дымки (газ + облака).</summary>
    public RgbColor Haze { get; init; }

    /// <summary>Цвет основного облачного слоя (или дымки, если слоёв нет).</summary>
    public RgbColor CloudColor { get; init; }

    /// <summary>Химия основного облачного слоя.</summary>
    public AtmosphereCloudType CloudKind { get; init; }

    /// <summary>Плотность основного облачного слоя [0, 1].</summary>
    public float CloudDensity01 { get; init; }

    /// <summary>Покрытие неба основным слоем [0, 1].</summary>
    public float CloudCoverage01 { get; init; }

    /// <summary>Непрозрачность основного слоя (плотность × покрытие) [0, 1].</summary>
    public float CloudOpacity01 { get; init; }

    /// <summary>Нижняя граница основного слоя, км.</summary>
    public float CloudBaseKm { get; init; }

    /// <summary>Верхняя граница основного слоя, км.</summary>
    public float CloudTopKm { get; init; }

    /// <summary>Есть ли сернокислотные облака (жёлто-белая пелена Венеры).</summary>
    public bool HasAcidClouds { get; init; }

    /// <summary>Есть ли пыль/пепел/фотохимическая дымка/пары металлов (нужен фильтр частиц).</summary>
    public bool HasParticulateClouds { get; init; }

    /// <summary>Тип осадков.</summary>
    public AtmospherePrecipitationKind Precipitation { get; init; }

    /// <summary>Цвет осадков (линии/капли/хлопья/пепел).</summary>
    public RgbColor PrecipitationColor { get; init; }

    /// <summary>Интенсивность осадков [0, 1].</summary>
    public float PrecipitationIntensity01 { get; init; }

    /// <summary>Долетают ли осадки до поверхности (на Венере кислотный дождь испаряется).</summary>
    public bool PrecipitationReachesSurface { get; init; }

    /// <summary>Коррозионны ли осадки.</summary>
    public bool PrecipitationCorrosive { get; init; }

    /// <summary>Активность молний [0, 1] (для вспышек неба).</summary>
    public float Lightning01 { get; init; }

    /// <summary>Интенсивность бурь [0, 1].</summary>
    public float Storm01 { get; init; }

    /// <summary>Риск пылевых/пепельных бурь [0, 1].</summary>
    public float DustStormRisk01 { get; init; }

    /// <summary>Скорость ветра у поверхности, м/с.</summary>
    public float WindSpeedMps { get; init; }

    /// <summary>Горизонтальная видимость у поверхности, км.</summary>
    public float VisibilityKm { get; init; }

    /// <summary>Оптическая толща дымки и облаков (безразмерная).</summary>
    public float HazeOpticalDepth { get; init; }

    /// <summary>Затенение прямого солнечного света дымкой [0, 1].</summary>
    public float SunDimming01 { get; init; }

    /// <summary>Яркость неба в зените [0, 1].</summary>
    public float SkyLuminance01 { get; init; }

    /// <summary>Давление у поверхности, кПа.</summary>
    public float SurfacePressureKPa { get; init; }

    /// <summary>Температура у поверхности, °C.</summary>
    public float SurfaceTemperatureC { get; init; }

    /// <summary>Парниковый разогрев, K.</summary>
    public float GreenhouseDeltaK { get; init; }

    /// <summary>Класс парникового эффекта.</summary>
    public AtmosphereGreenhouseClass GreenhouseClass { get; init; }

    /// <summary>Экранирование ионизирующей радиации атмосферой [0, 1].</summary>
    public float RadiationShielding01 { get; init; }

    /// <summary>Доля внешней радиации, доходящая до поверхности [0, 1] (1 — открытый космос).</summary>
    public float RadiationTransmission01 { get; init; }

    /// <summary>Поглощение ультрафиолета атмосферой [0, 1].</summary>
    public float UltravioletAbsorption01 { get; init; }

    /// <summary>Индекс токсичности [0, 1].</summary>
    public float Toxicity01 { get; init; }

    /// <summary>Индекс коррозионности [0, 1].</summary>
    public float Corrosivity01 { get; init; }

    /// <summary>Индекс ожога/раздражения дыхательных путей [0, 1].</summary>
    public float RespiratoryBurn01 { get; init; }

    /// <summary>Индекс аэрозольной нагрузки [0, 1].</summary>
    public float ParticulateLoad01 { get; init; }

    /// <summary>Класс токсичности.</summary>
    public AtmosphereToxicityClass ToxicityClass { get; init; }

    /// <summary>Пригодна ли атмосфера для прямого дыхания человека.</summary>
    public bool IsBreathable { get; init; }

    /// <summary>Можно ли применять «Конвертер воздуха».</summary>
    public bool SupportsAirConverter { get; init; }

    /// <summary>Требуемые меры защиты (фильтры/конвертер/герметичность).</summary>
    public AtmosphereProtection RequiredProtection { get; init; }

    /// <summary>Класс пригодности для жизни.</summary>
    public AtmosphereHabitabilityClass HabitabilityClass { get; init; }

    /// <summary>Оценка пригодности для известной жизни [0, 1].</summary>
    public float HabitabilityScore01 { get; init; }

    /// <summary>Есть ли облачный слой с заметным покрытием.</summary>
    public bool HasClouds => CloudKind != AtmosphereCloudType.None && CloudCoverage01 > 0.01f;

    /// <summary>Есть ли заметные осадки.</summary>
    public bool HasPrecipitation => Precipitation != AtmospherePrecipitationKind.None && PrecipitationIntensity01 > 0.01f;

    /// <summary>Является ли мир безвоздушным (вакуум).</summary>
    public bool IsAirless => !HasAtmosphere;

    /// <summary>Нужен ли любой фильтр (частиц или кислотостойкий).</summary>
    public bool RequiresFilter
        => (RequiredProtection & (AtmosphereProtection.ParticulateFilter | AtmosphereProtection.AcidFilter)) != 0;

    /// <summary>Нужен ли фильтр частиц.</summary>
    public bool RequiresParticulateFilter => (RequiredProtection & AtmosphereProtection.ParticulateFilter) != 0;

    /// <summary>Нужен ли кислотостойкий/химический фильтр.</summary>
    public bool RequiresAcidFilter => (RequiredProtection & AtmosphereProtection.AcidFilter) != 0;

    /// <summary>Нужна ли антикоррозийная защита.</summary>
    public bool RequiresCorrosionProtection => (RequiredProtection & AtmosphereProtection.CorrosionProtection) != 0;

    /// <summary>Нужен ли «Конвертер воздуха».</summary>
    public bool RequiresAirConverter => (RequiredProtection & AtmosphereProtection.AirConverter) != 0;

    /// <summary>Нужен ли герметичный скафандр.</summary>
    public bool RequiresSealedSuit => (RequiredProtection & AtmosphereProtection.SealedSuit) != 0;

    /// <summary>Есть ли жара/ожог (лава, горячая плотная атмосфера).</summary>
    public bool IsHot => SurfaceTemperatureC >= 80.0f;

    /// <summary>Высокий ли радиационный фон у поверхности (вакуум/тонкая атмосфера).</summary>
    public bool IsRadiationHigh => RadiationTransmission01 >= 0.60f;

    /// <summary>
    /// Визуальная высота облачного слоя в метрах сцены поверхности (данные 30–60 км масштабируются
    /// в читаемый низкополигональный слой; LowSpec использует ту же высоту, но меньше облаков).
    /// </summary>
    public float CloudVisualBaseMeters
        => Math.Clamp(340.0f + (CloudBaseKm * 8.0f), 340.0f, 950.0f);

    /// <summary>Цвет зенита с учётом стороны дня (ночью небо темнеет, днём — полный цвет оптики).</summary>
    /// <param name="sun">Сторона дня в локальном кадре поверхности.</param>
    public RgbColor SkyTopFor(SurfaceSun sun) => SkyTop.Scaled(NightScale(sun));

    /// <summary>
    /// Цвет горизонта с учётом стороны дня и заката: у низкого солнца горизонт теплеет к
    /// <see cref="Sunset"/> (кислотный/марсианский/ледяной оттенки сохраняются).
    /// </summary>
    /// <param name="sun">Сторона дня в локальном кадре поверхности.</param>
    public RgbColor SkyHorizonFor(SurfaceSun sun)
    {
        float night = NightScale(sun);
        float twilight = 1.0f - SmoothStep(0.02f, 0.35f, (float)Math.Abs(sun.Elevation));
        return SkyHorizon.Scaled(night).Lerp(Sunset.Scaled(night), twilight * 0.55f);
    }

    /// <summary>Цвет дымки с учётом стороны дня (ночью дымка почти не светится).</summary>
    /// <param name="sun">Сторона дня в локальном кадре поверхности.</param>
    public RgbColor HazeFor(SurfaceSun sun) => Haze.Scaled(0.16f + (0.84f * NightScale(sun)));

    /// <summary>
    /// Строит атмосферный паспорт планеты от сида/типа/биома через <see cref="AtmosphereGenerator"/>.
    /// </summary>
    /// <param name="planetSeed">Сид планеты (он же сид мира для генератора — детерминированно).</param>
    /// <param name="type">Тип планеты.</param>
    /// <param name="biome">Биом посадочной площадки.</param>
    /// <returns>Детерминированный атмосферный паспорт.</returns>
    public static LandingAtmosphereLook Generate(ulong planetSeed, PlanetType type, LandingBiome biome)
    {
        AtmosphereEnvironment environment = AtmosphereGenerator.Generate(
            planetSeed,
            planetSeed,
            type,
            AtmosphereBiomeFor(biome));
        return FromEnvironment(environment);
    }

    /// <summary>Строит атмосферный паспорт из готового пресета (для тестов/экранов состава).</summary>
    /// <param name="kind">Идентификатор пресета (не <see cref="AtmospherePresetKind.Custom"/>).</param>
    /// <returns>Детерминированный атмосферный паспорт.</returns>
    public static LandingAtmosphereLook FromPreset(AtmospherePresetKind kind)
        => FromEnvironment(AtmosphereCompositionAnalyzer.AnalyzePreset(kind));

    /// <summary>Переносит все выводы <see cref="AtmosphereEnvironment"/> в чистые визуальные данные посадки.</summary>
    /// <param name="environment">Полный анализ состава атмосферы.</param>
    /// <returns>Атмосферный паспорт.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="environment"/> равен <see langword="null"/>.</exception>
    public static LandingAtmosphereLook FromEnvironment(AtmosphereEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(environment);
        AtmosphereOpticalProperties optics = environment.Optics;
        AtmosphereCloudProfile clouds = environment.Clouds;
        AtmosphereCloudLayer? primary = clouds.Primary;
        AtmosphereWeather weather = environment.Weather;
        AtmosphereToxicityAssessment toxicity = environment.Toxicity;
        AtmosphereHabitabilityAssessment habitability = environment.Habitability;
        AtmosphereGreenhouseProfile greenhouse = environment.Greenhouse;
        AtmosphereRadiationProfile radiation = environment.Radiation;
        AtmosphereColumn column = environment.Column;

        AtmosphereColor cloudColor = primary?.Color ?? optics.HazeColor;
        return new LandingAtmosphereLook
        {
            HasAtmosphere = environment.HasAtmosphere,
            Preset = environment.Preset,
            Biome = environment.Biome,
            CompositionCode = BuildCompositionCode(column.Composition),
            SkyTop = ToRgb(optics.SkyColorZenith),
            SkyHorizon = ToRgb(optics.SkyColorHorizon),
            Sunset = ToRgb(optics.SunsetColor),
            Haze = ToRgb(optics.HazeColor),
            CloudColor = ToRgb(cloudColor),
            CloudKind = clouds.PrimaryKind,
            CloudDensity01 = Clamp01(clouds.PrimaryDensity01),
            CloudCoverage01 = Clamp01(clouds.PrimaryCoverage01),
            CloudOpacity01 = Clamp01(primary?.Opacity01 ?? 0.0),
            CloudBaseKm = ClampRange(clouds.PrimaryBaseAltitudeKm, 0.0, 2000.0),
            CloudTopKm = ClampRange(clouds.PrimaryTopAltitudeKm, 0.0, 2000.0),
            HasAcidClouds = clouds.HasAcidClouds,
            HasParticulateClouds = clouds.HasParticulateClouds,
            Precipitation = weather.Precipitation,
            PrecipitationColor = ToRgb(PrecipitationColorFor(weather.Precipitation, cloudColor)),
            PrecipitationIntensity01 = Clamp01(weather.PrecipitationIntensity01),
            PrecipitationReachesSurface = weather.PrecipitationReachesSurface,
            PrecipitationCorrosive = weather.PrecipitationCorrosive,
            Lightning01 = Clamp01(weather.LightningActivity01),
            Storm01 = Clamp01(weather.StormIntensity01),
            DustStormRisk01 = Clamp01(weather.DustStormRisk01),
            WindSpeedMps = ClampRange(weather.WindSpeedMps, 0.0, 500.0),
            VisibilityKm = ClampRange(optics.VisibilityKm, 0.0, 1000.0),
            HazeOpticalDepth = ClampRange(optics.HazeOpticalDepth, 0.0, 10000.0),
            SunDimming01 = Clamp01(optics.SunDimming01),
            SkyLuminance01 = Clamp01(optics.SkyLuminance01),
            SurfacePressureKPa = ClampRange(column.SurfacePressureKPa, 0.0, 1.0e7),
            SurfaceTemperatureC = ClampRange(column.SurfaceTemperatureCelsius, -300.0, 3000.0),
            GreenhouseDeltaK = ClampRange(greenhouse.GreenhouseDeltaTK, 0.0, 3000.0),
            GreenhouseClass = greenhouse.GreenhouseClass,
            RadiationShielding01 = Clamp01(radiation.ShieldingIndex01),
            RadiationTransmission01 = Clamp01(radiation.SurfaceRadiationTransmission01),
            UltravioletAbsorption01 = Clamp01(radiation.UltravioletAbsorption01),
            Toxicity01 = Clamp01(toxicity.ToxicityIndex01),
            Corrosivity01 = Clamp01(toxicity.Corrosivity01),
            RespiratoryBurn01 = Clamp01(toxicity.RespiratoryBurn01),
            ParticulateLoad01 = Clamp01(toxicity.ParticulateLoad01),
            ToxicityClass = toxicity.ToxicityClass,
            IsBreathable = toxicity.IsBreathable,
            SupportsAirConverter = toxicity.SupportsAirConverter,
            RequiredProtection = toxicity.RequiredProtection,
            HabitabilityClass = habitability.Class,
            HabitabilityScore01 = Clamp01(habitability.HabitabilityScore01),
        };
    }

    /// <summary>Климатический биом генератора по биому посадочной площадки.</summary>
    /// <param name="biome">Биом площадки.</param>
    public static AtmosphereBiome AtmosphereBiomeFor(LandingBiome biome) => biome switch
    {
        LandingBiome.Oceanic => AtmosphereBiome.Ocean,
        LandingBiome.Jungle => AtmosphereBiome.Jungle,
        LandingBiome.Volcanic => AtmosphereBiome.Lava,
        LandingBiome.Desert => AtmosphereBiome.Desert,
        LandingBiome.Ice => AtmosphereBiome.Ice,
        LandingBiome.Exotic => AtmosphereBiome.Exotic,
        LandingBiome.Toxic => AtmosphereBiome.Acid,
        LandingBiome.Radioactive => AtmosphereBiome.Desert,
        _ => AtmosphereBiome.Barren,
    };

    /// <summary>Цвет осадков по их типу (кислота жёлто-зелёная, вода голубоватая, пепел тёмно-серый).</summary>
    /// <param name="kind">Тип осадков.</param>
    /// <param name="cloudColor">Цвет облачного слоя (основа для пепла/дымки).</param>
    public static AtmosphereColor PrecipitationColorFor(AtmospherePrecipitationKind kind, AtmosphereColor cloudColor)
        => kind switch
        {
            AtmospherePrecipitationKind.AcidRain => new AtmosphereColor(0.82, 0.92, 0.34),
            AtmospherePrecipitationKind.WaterRain => new AtmosphereColor(0.72, 0.84, 0.98),
            AtmospherePrecipitationKind.MethaneRain => new AtmosphereColor(0.62, 0.80, 0.90),
            AtmospherePrecipitationKind.Snow => new AtmosphereColor(0.94, 0.97, 1.0),
            AtmospherePrecipitationKind.AshFall => cloudColor.Lerp(new AtmosphereColor(0.46, 0.39, 0.34), 0.55),
            _ => cloudColor,
        };

    private static float NightScale(SurfaceSun sun)
    {
        float day = (float)sun.Daylight01;
        return 0.12f + (0.88f * day);
    }

    /// <summary>
    /// Компактный код состава для HUD: три главных вида по молярной доле (CO2+N2+SO2),
    /// а не полный список микропримесей. Формулы — ASCII (латиница), как в ядре.
    /// </summary>
    private static string BuildCompositionCode(AtmosphereComposition composition)
    {
        if (composition.IsEmpty)
        {
            return string.Empty;
        }

        var fractions = new double[composition.Count];
        var formulas = new string[composition.Count];
        for (int i = 0; i < composition.Count; i++)
        {
            AtmosphereGasShare share = composition.Shares[i];
            fractions[i] = share.MoleFraction;
            formulas[i] = AtmosphereSpeciesTable.Get(share.Species).Formula;
        }

        const int maxMajor = 3;
        var builder = new StringBuilder();
        var used = new bool[fractions.Length];
        for (int rank = 0; rank < maxMajor; rank++)
        {
            int best = -1;
            for (int i = 0; i < fractions.Length; i++)
            {
                if (used[i])
                {
                    continue;
                }

                if (best < 0 || fractions[i] > fractions[best])
                {
                    best = i;
                }
            }

            if (best < 0 || fractions[best] < 0.004)
            {
                break;
            }

            if (builder.Length > 0)
            {
                builder.Append('+');
            }

            builder.Append(formulas[best]);
            used[best] = true;
        }

        return builder.Length > 0 ? builder.ToString() : string.Empty;
    }

    private static RgbColor ToRgb(AtmosphereColor color) => new((float)color.R, (float)color.G, (float)color.B);

    private static float Clamp01(double value) => double.IsFinite(value) ? Math.Clamp((float)value, 0.0f, 1.0f) : 0.0f;

    private static float ClampRange(double value, double min, double max)
        => double.IsFinite(value) ? Math.Clamp((float)value, (float)min, (float)max) : (float)min;

    private static float SmoothStep(float edge0, float edge1, float value)
    {
        if (edge1 <= edge0)
        {
            return value >= edge1 ? 1.0f : 0.0f;
        }

        float t = Math.Clamp((value - edge0) / (edge1 - edge0), 0.0f, 1.0f);
        return t * t * (3.0f - (2.0f * t));
    }
}