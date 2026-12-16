using System;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Atmosphere;

/// <summary>Полный детерминированный вывод из состава атмосферы: оптика, облака, погода, опасности, жизнь, парник, радиация, вход.</summary>
public sealed record AtmosphereEnvironment
{
    /// <summary>Пресет, из которого получена колонка (Custom для произвольной колонки/генератора без пресета).</summary>
    public AtmospherePresetKind Preset { get; init; } = AtmospherePresetKind.Custom;

    /// <summary>Тип планеты.</summary>
    public PlanetType PlanetType { get; init; } = PlanetType.Rocky;

    /// <summary>Биом/климатическая поправка (Auto — по типу планеты).</summary>
    public AtmosphereBiome Biome { get; init; } = AtmosphereBiome.Auto;

    /// <summary>Исходная колонка атмосферы.</summary>
    public AtmosphereColumn Column { get; init; } = new();

    /// <summary>Оптические свойства (цвет неба, дымка, видимость).</summary>
    public AtmosphereOpticalProperties Optics { get; init; } = new();

    /// <summary>Облачный профиль (тип, цвет, плотность, покрытие, высота).</summary>
    public AtmosphereCloudProfile Clouds { get; init; } = AtmosphereCloudProfile.Empty;

    /// <summary>Погода (осадки, молнии, бури, ветер).</summary>
    public AtmosphereWeather Weather { get; init; } = new();

    /// <summary>Токсичность, коррозия, ожог дыхательных путей, требования к фильтрам/конвертеру.</summary>
    public AtmosphereToxicityAssessment Toxicity { get; init; } = new();

    /// <summary>Пригодность для жизни и дыхания.</summary>
    public AtmosphereHabitabilityAssessment Habitability { get; init; } = new();

    /// <summary>Парниковый эффект.</summary>
    public AtmosphereGreenhouseProfile Greenhouse { get; init; } = new();

    /// <summary>Радиационное экранирование.</summary>
    public AtmosphereRadiationProfile Radiation { get; init; } = new();

    /// <summary>Влияние на вход (плотность → нагрев/торможение).</summary>
    public AtmosphereEntryImpact Entry { get; init; } = new();

    /// <summary>Есть ли атмосфера.</summary>
    public bool HasAtmosphere => Column.HasAtmosphere;

    /// <summary>Пригодна ли атмосфера для прямого дыхания человека.</summary>
    public bool IsBreathable => Toxicity.IsBreathable;

    /// <summary>Машиночитаемый слаг состава (пусто для вакуума).</summary>
    public string CompositionCode => Column.Composition.CompositionCode;

    /// <summary>Краткое русское описание состава.</summary>
    public string CompositionDescription => Column.Composition.Description;
}

/// <summary>
/// Единая точка детерминированного анализа состава атмосферы: из <see cref="AtmosphereColumn"/>
/// последовательно выводятся оптика, облака, погода, опасности, пригодность, парник, радиация и вход.
/// </summary>
public static class AtmosphereCompositionAnalyzer
{
    /// <summary>
    /// Полный анализ колонки атмосферы.
    /// </summary>
    /// <param name="column">Колонка атмосферы (мягко нормализуется).</param>
    /// <param name="planetType">Тип планеты.</param>
    /// <param name="preset">Пресет-источник (метаданные; не влияет на расчёты).</param>
    /// <param name="biome">Биом (метаданные; не влияет на расчёты).</param>
    /// <returns>Детерминированный полный вывод.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="column"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если тип планеты, пресет или биом не определены.</exception>
    public static AtmosphereEnvironment Analyze(
        AtmosphereColumn column,
        PlanetType planetType = PlanetType.Rocky,
        AtmospherePresetKind preset = AtmospherePresetKind.Custom,
        AtmosphereBiome biome = AtmosphereBiome.Auto)
    {
        ArgumentNullException.ThrowIfNull(column);
        if (!Enum.IsDefined(typeof(PlanetType), planetType))
        {
            throw new ArgumentOutOfRangeException(nameof(planetType), planetType, "Неизвестный тип планеты.");
        }

        if (!Enum.IsDefined(typeof(AtmospherePresetKind), preset))
        {
            throw new ArgumentOutOfRangeException(nameof(preset), preset, "Неизвестный пресет атмосферы.");
        }

        if (!Enum.IsDefined(typeof(AtmosphereBiome), biome))
        {
            throw new ArgumentOutOfRangeException(nameof(biome), biome, "Неизвестный биом атмосферы.");
        }

        AtmosphereColumn clamped = column.Clamped();
        AtmosphereCloudProfile clouds = AtmosphereCloudModel.Derive(clamped);
        AtmosphereOpticalProperties optics = AtmosphereOptics.Derive(clamped, clouds);
        AtmosphereWeather weather = AtmosphereWeatherModel.Derive(clamped, clouds);
        AtmosphereToxicityAssessment toxicity = AtmosphereHazards.DeriveToxicity(clamped, clouds);
        AtmosphereHabitabilityAssessment habitability = AtmosphereHazards.DeriveHabitability(clamped, toxicity);
        AtmosphereGreenhouseProfile greenhouse = AtmosphereThermal.DeriveGreenhouse(clamped);
        AtmosphereRadiationProfile radiation = AtmosphereThermal.DeriveRadiation(clamped, clouds);
        AtmosphereEntryImpact entry = AtmosphereEntryModel.Derive(clamped);

        return new AtmosphereEnvironment
        {
            Preset = preset,
            PlanetType = planetType,
            Biome = biome,
            Column = clamped,
            Optics = optics,
            Clouds = clouds,
            Weather = weather,
            Toxicity = toxicity,
            Habitability = habitability,
            Greenhouse = greenhouse,
            Radiation = radiation,
            Entry = entry,
        };
    }

    /// <summary>
    /// Анализ стандартного пресета (с гравитацией, давлением и температурой пресета).
    /// </summary>
    /// <param name="kind">Идентификатор пресета (не <see cref="AtmospherePresetKind.Custom"/>).</param>
    /// <returns>Детерминированный полный вывод.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если пресет не определён.</exception>
    public static AtmosphereEnvironment AnalyzePreset(AtmospherePresetKind kind)
    {
        AtmospherePreset preset = AtmospherePresets.Get(kind);
        AtmosphereColumn column = preset.ToColumn();
        return Analyze(column, preset.PlanetType, preset.Kind, AtmosphereBiome.Auto);
    }
}
