using System;
using DarkSpace.Core.Atmosphere;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Biosphere;

/// <summary>Сводный результат генерации биосферы планеты (флора, гиперэкосистема, оазисы).</summary>
public sealed record BiospherePlanet
{
    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; init; }

    /// <summary>Сид планеты.</summary>
    public ulong PlanetSeed { get; init; }

    /// <summary>Тип планеты.</summary>
    public PlanetType PlanetType { get; init; } = PlanetType.Rocky;

    /// <summary>Климатический биом.</summary>
    public AtmosphereBiome Biome { get; init; } = AtmosphereBiome.Auto;

    /// <summary>Анализ атмосферы, использованный для генерации.</summary>
    public AtmosphereEnvironment Atmosphere { get; init; } = new();

    /// <summary>Массовый профиль планеты (гиперземля/суперземля/гигант).</summary>
    public PlanetMassProfile MassProfile { get; init; } = new();

    /// <summary>Правила гиперземли.</summary>
    public HyperEarthRules HyperRules { get; init; } = new();

    /// <summary>Регион флоры/лесов.</summary>
    public FloraRegion Flora { get; init; } = new();

    /// <summary>Гипердеревья.</summary>
    public HyperTreeGrove HyperTrees { get; init; } = new();

    /// <summary>Гигантская фауна.</summary>
    public GiantFaunaPopulation GiantFauna { get; init; } = new();

    /// <summary>Оазисы на дюнной планете.</summary>
    public OasisPlan Oases { get; init; } = new();

    /// <summary>Является ли планета гиперземлёй.</summary>
    public bool IsHyperEarth => MassProfile.IsHyperEarth;

    /// <summary>Сводная гиперэкосистема с бюджетами LowSpec/High.</summary>
    public HyperEarthEcosystem HyperEcosystem => new()
    {
        Profile = MassProfile,
        Rules = HyperRules,
        Trees = HyperTrees,
        Fauna = GiantFauna,
        LowSpecBudget = HyperEarthBudgetCatalog.Get(FloraQualityTier.LowSpec),
        HighBudget = HyperEarthBudgetCatalog.Get(FloraQualityTier.High),
    };
}

/// <summary>
/// Сводный детерминированный генератор биосферы планеты: флора/леса, гипердеревья и
/// гигантская фауна (для гиперземель), оазисы (для дюнных планет).
/// </summary>
/// <remarks>
/// Модуль автономен: не изменяет <c>WorldSimulation</c>, снимок мира, golden-снимки, сеть, UI и сейв мира.
/// Все производные сиды отделены тегом <c>"biosphere"</c>; результат зависит только от входных сидов,
/// типа планеты, биома, атмосферы и необязательных настроек.
/// </remarks>
public static class BiosphereGenerator
{
    private const double StandardGravityMps2 = 9.80665;

    /// <summary>
    /// Генерирует биосферу по сидам, типу планеты, биому и атмосфере.
    /// </summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="planetSeed">Сид планеты.</param>
    /// <param name="planetType">Тип планеты.</param>
    /// <param name="biome">Климатический биом (Auto — по типу планеты).</param>
    /// <param name="atmosphere">Готовый анализ атмосферы; при null генерируется <see cref="AtmosphereGenerator"/>.</param>
    /// <param name="gravityG">Гравитация поверхности в земных g (при null — из колонки атмосферы).</param>
    /// <param name="season">Сезон флоры (при null — детерминированно от сидов).</param>
    /// <param name="oasisConfig">Настройки оазисов (при null — по умолчанию).</param>
    /// <param name="floraOptions">Настройки региона флоры (при null — по умолчанию).</param>
    /// <returns>Сводный результат биосферы.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если тип планеты или биом не определены.</exception>
    public static BiospherePlanet Generate(
        ulong worldSeed,
        ulong planetSeed,
        PlanetType planetType,
        AtmosphereBiome biome = AtmosphereBiome.Auto,
        AtmosphereEnvironment? atmosphere = null,
        double? gravityG = null,
        FloraSeason? season = null,
        OasisConfig? oasisConfig = null,
        FloraGenerationOptions? floraOptions = null)
    {
        if (!Enum.IsDefined(typeof(PlanetType), planetType))
        {
            throw new ArgumentOutOfRangeException(nameof(planetType), planetType, "Неизвестный тип планеты.");
        }

        if (!Enum.IsDefined(typeof(AtmosphereBiome), biome))
        {
            throw new ArgumentOutOfRangeException(nameof(biome), biome, "Неизвестный биом атмосферы.");
        }

        if (season.HasValue && !Enum.IsDefined(typeof(FloraSeason), season.Value))
        {
            throw new ArgumentOutOfRangeException(nameof(season), season.Value, "Неизвестный сезон.");
        }

        AtmosphereEnvironment environment = atmosphere
            ?? AtmosphereGenerator.Generate(worldSeed, planetSeed, planetType, biome);
        double gravity = gravityG ?? (environment.Column.SurfaceGravityMps2 / StandardGravityMps2);
        PlanetMassProfile profile = HyperEarthClassifier.Classify(planetType, gravity);
        return Build(worldSeed, planetSeed, planetType, biome, environment, profile, season, oasisConfig, floraOptions);
    }

    /// <summary>
    /// Генерирует биосферу для существующей планеты (<see cref="PlanetData"/>) без её изменения.
    /// </summary>
    /// <param name="planet">Планета существующего мира (используются Seed, Type, Gravity).</param>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="biome">Климатический биом (Auto — по типу планеты).</param>
    /// <param name="atmosphere">Готовый анализ атмосферы; при null генерируется <see cref="AtmosphereGenerator"/>.</param>
    /// <param name="season">Сезон флоры (при null — детерминированно от сидов).</param>
    /// <param name="oasisConfig">Настройки оазисов (при null — по умолчанию).</param>
    /// <param name="floraOptions">Настройки региона флоры (при null — по умолчанию).</param>
    /// <returns>Сводный результат биосферы.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="planet"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если тип планеты или биом не определены.</exception>
    public static BiospherePlanet GenerateForPlanet(
        PlanetData planet,
        ulong worldSeed,
        AtmosphereBiome biome = AtmosphereBiome.Auto,
        AtmosphereEnvironment? atmosphere = null,
        FloraSeason? season = null,
        OasisConfig? oasisConfig = null,
        FloraGenerationOptions? floraOptions = null)
    {
        ArgumentNullException.ThrowIfNull(planet);
        if (!Enum.IsDefined(typeof(PlanetType), planet.Type))
        {
            throw new ArgumentOutOfRangeException(nameof(planet), planet.Type, "Неизвестный тип планеты.");
        }

        if (!Enum.IsDefined(typeof(AtmosphereBiome), biome))
        {
            throw new ArgumentOutOfRangeException(nameof(biome), biome, "Неизвестный биом атмосферы.");
        }

        if (season.HasValue && !Enum.IsDefined(typeof(FloraSeason), season.Value))
        {
            throw new ArgumentOutOfRangeException(nameof(season), season.Value, "Неизвестный сезон.");
        }

        AtmosphereEnvironment environment = atmosphere
            ?? AtmosphereGenerator.Generate(worldSeed, planet.Seed, planet.Type, biome);
        PlanetMassProfile profile = HyperEarthClassifier.Classify(planet);
        return Build(worldSeed, planet.Seed, planet.Type, biome, environment, profile, season, oasisConfig, floraOptions);
    }

    private static BiospherePlanet Build(
        ulong worldSeed,
        ulong planetSeed,
        PlanetType planetType,
        AtmosphereBiome biome,
        AtmosphereEnvironment environment,
        PlanetMassProfile profile,
        FloraSeason? season,
        OasisConfig? oasisConfig,
        FloraGenerationOptions? floraOptions)
    {
        HyperEarthRules rules = HyperEarthClassifier.RulesFor(profile);
        FloraRegion flora = FloraGenerator.Generate(worldSeed, planetSeed, planetType, biome, environment, season, floraOptions);
        HyperTreeGrove trees = HyperTreeGenerator.Generate(worldSeed, planetSeed, profile);
        GiantFaunaPopulation fauna = GiantFaunaGenerator.Generate(worldSeed, planetSeed, profile);
        OasisPlan oases = OasisGenerator.Generate(worldSeed, planetSeed, planetType, biome, environment, oasisConfig);
        return new BiospherePlanet
        {
            WorldSeed = worldSeed,
            PlanetSeed = planetSeed,
            PlanetType = planetType,
            Biome = biome,
            Atmosphere = environment,
            MassProfile = profile,
            HyperRules = rules,
            Flora = flora,
            HyperTrees = trees,
            GiantFauna = fauna,
            Oases = oases,
        };
    }
}
