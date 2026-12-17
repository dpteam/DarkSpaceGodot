using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.GalacticWonders;
using DarkSpace.Core.Systems.Orbital;

namespace DarkSpace.Core.Biosphere;

/// <summary>
/// Детекция класса «гиперземля/суперземля» по радиусу, массе и гравитации
/// (<see cref="PlanetData"/>, <see cref="ScaleModelV2"/> и явные физические параметры),
/// а также правила и бюджеты гиперэкосистем.
/// </summary>
/// <remarks>
/// Масса оценивается из наблюдаемой гравитации и радиуса: <c>M/M⊕ = (g/g⊕)·(R/R⊕)²</c>.
/// Гиперземля — твёрдая планета с радиусом суперземли (6500…16000 км), массой не ниже
/// <see cref="MinHyperEarthMassEarth"/> и гравитацией не ниже <see cref="MinHyperEarthGravityG"/>.
/// Все методы чистые и детерминированные.
/// </remarks>
public static class HyperEarthClassifier
{
    /// <summary>Радиус Земли, км.</summary>
    public const double EarthRadiusKm = 6371.0;

    /// <summary>Гравитация Земли в земных g.</summary>
    public const double EarthGravityG = 1.0;

    /// <summary>Нижняя граница радиуса суперземли, км (согласовано с <see cref="CosmicScale"/>).</summary>
    public const double MinSuperEarthRadiusKm = 6500.0;

    /// <summary>Верхняя граница радиуса суперземли/гиперземли (исключительно), км.</summary>
    public const double MaxSuperEarthRadiusKm = 16000.0;

    /// <summary>Верхняя граница радиуса карликовой/малой планеты, км.</summary>
    public const double MaxSubTerrestrialRadiusKm = 4000.0;

    /// <summary>Нижняя граница радиуса ледяного гиганта, км.</summary>
    public const double MinIceGiantRadiusKm = 16000.0;

    /// <summary>Нижняя граница радиуса газового гиганта, км.</summary>
    public const double MinGasGiantRadiusKm = 50000.0;

    /// <summary>Минимальная масса гиперземли в массах Земли.</summary>
    public const double MinHyperEarthMassEarth = 1.8;

    /// <summary>Минимальная гравитация гиперземли в земных g.</summary>
    public const double MinHyperEarthGravityG = 1.5;

    /// <summary>Классифицирует существующую планету (<see cref="PlanetData"/>) без её изменения.</summary>
    /// <param name="planet">Планета.</param>
    /// <returns>Массовый профиль.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="planet"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если тип планеты не определён.</exception>
    public static PlanetMassProfile Classify(PlanetData planet)
    {
        ArgumentNullException.ThrowIfNull(planet);
        if (!Enum.IsDefined(typeof(PlanetType), planet.Type))
        {
            throw new ArgumentOutOfRangeException(nameof(planet), planet.Type, "Неизвестный тип планеты.");
        }

        (double radiusKm, _) = ScaleModelV2.Planet(planet.Type);
        double baseGravity = ScaleModelV2.PlanetSurfaceGravityG(planet.Type);
        double gravity = double.IsFinite(planet.Gravity) && planet.Gravity > 0.0 ? planet.Gravity : baseGravity;
        PlanetMassProfile profile = ClassifyPhysical(radiusKm, gravity, planet.Type);
        return profile with { Biome = planet.Type };
    }

    /// <summary>
    /// Классифицирует категорию планеты из <see cref="PlanetClass"/> (GalacticWonders) без её изменения:
    /// радиус и базовая гравитация берутся из биома/модели масштаба.
    /// </summary>
    /// <param name="planetClass">Категория планеты.</param>
    /// <returns>Массовый профиль.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="planetClass"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если биом категории не определён.</exception>
    public static PlanetMassProfile Classify(PlanetClass planetClass)
    {
        ArgumentNullException.ThrowIfNull(planetClass);
        if (!Enum.IsDefined(typeof(PlanetType), planetClass.Biome))
        {
            throw new ArgumentOutOfRangeException(nameof(planetClass), planetClass.Biome, "Неизвестный биом категории планеты.");
        }

        double gravity = ScaleModelV2.PlanetSurfaceGravityG(planetClass.Biome);
        return Classify(planetClass.Biome, gravity);
    }

    /// <summary>Классифицирует планету по типу (радиус из <see cref="ScaleModelV2"/>) и гравитации в g.</summary>
    /// <param name="biome">Тип планеты.</param>
    /// <param name="gravityG">Гравитация поверхности в земных g (нефинитная/неположительная — базовая для типа).</param>
    /// <returns>Массовый профиль.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если тип планеты не определён.</exception>
    public static PlanetMassProfile Classify(PlanetType biome, double gravityG)
    {
        if (!Enum.IsDefined(typeof(PlanetType), biome))
        {
            throw new ArgumentOutOfRangeException(nameof(biome), biome, "Неизвестный тип планеты.");
        }

        (double radiusKm, _) = ScaleModelV2.Planet(biome);
        double baseGravity = ScaleModelV2.PlanetSurfaceGravityG(biome);
        double gravity = double.IsFinite(gravityG) && gravityG > 0.0 ? gravityG : baseGravity;
        return ClassifyPhysical(radiusKm, gravity, biome);
    }

    /// <summary>Классифицирует планету по явным радиусу (км) и гравитации (g).</summary>
    /// <param name="radiusKm">Радиус планеты, км.</param>
    /// <param name="gravityG">Гравитация поверхности в земных g.</param>
    /// <param name="biome">Тип планеты (метаданные/биом).</param>
    /// <returns>Массовый профиль.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если тип планеты не определён.</exception>
    public static PlanetMassProfile ClassifyPhysical(double radiusKm, double gravityG, PlanetType biome = PlanetType.Jungle)
    {
        if (!Enum.IsDefined(typeof(PlanetType), biome))
        {
            throw new ArgumentOutOfRangeException(nameof(biome), biome, "Неизвестный тип планеты.");
        }

        (double baseRadius, _) = ScaleModelV2.Planet(biome);
        double baseGravity = ScaleModelV2.PlanetSurfaceGravityG(biome);
        double radius = double.IsFinite(radiusKm) && radiusKm > 0.0 ? radiusKm : baseRadius;
        double gravity = double.IsFinite(gravityG) && gravityG > 0.0 ? gravityG : baseGravity;
        double radiusRatio = radius / EarthRadiusKm;
        double massEarth = Math.Clamp(gravity * radiusRatio * radiusRatio, 0.0001, 1.0e6);

        PlanetMassClass massClass;
        bool solid;
        if (biome == PlanetType.GasGiant || radius >= MinGasGiantRadiusKm)
        {
            massClass = PlanetMassClass.GasGiant;
            solid = false;
        }
        else if (radius >= MinIceGiantRadiusKm)
        {
            massClass = PlanetMassClass.IceGiant;
            solid = false;
        }
        else if (radius < MaxSubTerrestrialRadiusKm)
        {
            massClass = PlanetMassClass.SubTerrestrial;
            solid = true;
        }
        else if (radius < MinSuperEarthRadiusKm)
        {
            massClass = PlanetMassClass.Terrestrial;
            solid = true;
        }
        else if (massEarth >= MinHyperEarthMassEarth && gravity >= MinHyperEarthGravityG)
        {
            massClass = PlanetMassClass.HyperEarth;
            solid = true;
        }
        else
        {
            massClass = PlanetMassClass.SuperEarth;
            solid = true;
        }

        return new PlanetMassProfile
        {
            Biome = biome,
            MassClass = massClass,
            RadiusKm = Math.Round(radius, 1, MidpointRounding.AwayFromZero),
            MassEarth = Math.Round(massEarth, 3, MidpointRounding.AwayFromZero),
            GravityG = Math.Round(gravity, 3, MidpointRounding.AwayFromZero),
            HasSolidSurface = solid,
        };
    }

    /// <summary>Возвращает правила и риски для профиля планеты.</summary>
    /// <param name="profile">Массовый профиль.</param>
    /// <returns>Правила (для не-гиперземли <see cref="HyperEarthRules.Applies"/> = false).</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="profile"/> равен <see langword="null"/>.</exception>
    public static HyperEarthRules RulesFor(PlanetMassProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (!profile.IsHyperEarth)
        {
            return new HyperEarthRules
            {
                Applies = false,
                HyperTreeHeightMultiplier = 1.0,
                FaunaSizeMultiplier = 1.0,
                MaxTiers = 0,
                MaxCavitiesPerTree = 0,
                FallRiskMultiplier = 1.0,
                StaminaDrainMultiplier = 1.0,
                RiskLevel = HyperEarthRiskLevel.None,
                SettlementPressure01 = 0.0,
                Summary = "Обычная планета: правила гиперземли не применяются.",
            };
        }

        double gravity = profile.GravityG;
        double excess = Math.Clamp(gravity - 1.0, 0.0, 3.0);
        double heightMultiplier = Math.Clamp(1.15 + (0.3 * excess), 1.15, 2.4);
        double faunaMultiplier = Math.Clamp(1.15 + (0.45 * excess), 1.15, 2.8);
        int maxTiers = gravity >= 2.4 ? 6 : gravity >= 1.9 ? 5 : 4;
        int maxCavities = gravity >= 2.4 ? 4 : gravity >= 1.9 ? 3 : 2;
        double fallRisk = Math.Clamp(gravity, 1.0, 4.0);
        double stamina = Math.Clamp(1.0 + (0.35 * excess), 1.0, 2.5);
        HyperEarthRiskLevel risk = gravity >= 2.5 || profile.Biome is PlanetType.Volcanic or PlanetType.Toxic or PlanetType.Radioactive
            ? HyperEarthRiskLevel.Extreme
            : gravity >= 1.9 ? HyperEarthRiskLevel.High : HyperEarthRiskLevel.Moderate;
        double pressure = Math.Clamp(
            0.35 + (0.25 * excess) + (profile.Biome is PlanetType.Jungle or PlanetType.Oceanic ? 0.1 : 0.0),
            0.0,
            1.0);

        return new HyperEarthRules
        {
            Applies = true,
            HyperTreeHeightMultiplier = Math.Round(heightMultiplier, 3, MidpointRounding.AwayFromZero),
            FaunaSizeMultiplier = Math.Round(faunaMultiplier, 3, MidpointRounding.AwayFromZero),
            MaxTiers = maxTiers,
            MaxCavitiesPerTree = maxCavities,
            FallRiskMultiplier = Math.Round(fallRisk, 3, MidpointRounding.AwayFromZero),
            StaminaDrainMultiplier = Math.Round(stamina, 3, MidpointRounding.AwayFromZero),
            RiskLevel = risk,
            SettlementPressure01 = Math.Round(pressure, 3, MidpointRounding.AwayFromZero),
            Summary = "Гиперземля: исполинская флора, гигантская фауна, тяжёлая гравитация и повышенный риск падений.",
        };
    }
}

/// <summary>Каталог бюджетов отрисовки гиперэкосистем (LowSpec/Medium/High).</summary>
public static class HyperEarthBudgetCatalog
{
    private static readonly HyperEarthBudget LowSpecBudget = new(
        FloraQualityTier.LowSpec,
        MaxTreesRendered: 2,
        MaxTiersRendered: 2,
        RenderCavities: false,
        MaxHerdsRendered: 1,
        MaxFaunaIndividualsRendered: 12,
        ShadowsEnabled: false,
        CostPerTree: 2,
        CostPerHerd: 2,
        BudgetCostPerFrame: 24);

    private static readonly HyperEarthBudget MediumBudget = new(
        FloraQualityTier.Medium,
        MaxTreesRendered: 4,
        MaxTiersRendered: 4,
        RenderCavities: true,
        MaxHerdsRendered: 2,
        MaxFaunaIndividualsRendered: 30,
        ShadowsEnabled: true,
        CostPerTree: 3,
        CostPerHerd: 3,
        BudgetCostPerFrame: 60);

    private static readonly HyperEarthBudget HighBudget = new(
        FloraQualityTier.High,
        MaxTreesRendered: 8,
        MaxTiersRendered: 8,
        RenderCavities: true,
        MaxHerdsRendered: 4,
        MaxFaunaIndividualsRendered: 80,
        ShadowsEnabled: true,
        CostPerTree: 4,
        CostPerHerd: 4,
        BudgetCostPerFrame: 160);

    private static readonly IReadOnlyList<HyperEarthBudget> AllValue = new[]
    {
        LowSpecBudget,
        MediumBudget,
        HighBudget,
    };

    /// <summary>Все бюджеты в порядке роста качества.</summary>
    public static IReadOnlyList<HyperEarthBudget> All => AllValue;

    /// <summary>Возвращает бюджет для тира качества.</summary>
    /// <param name="tier">Тир качества.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если тир не определён.</exception>
    public static HyperEarthBudget Get(FloraQualityTier tier) => tier switch
    {
        FloraQualityTier.LowSpec => LowSpecBudget,
        FloraQualityTier.Medium => MediumBudget,
        FloraQualityTier.High => HighBudget,
        _ => throw new ArgumentOutOfRangeException(nameof(tier), tier, "Неизвестный тир качества гиперэкосистемы."),
    };

    /// <summary>Бюджет по флагу слабого устройства: LowSpec или High.</summary>
    /// <param name="lowSpec">true — слабое устройство.</param>
    public static HyperEarthBudget GetForDevice(bool lowSpec)
        => lowSpec ? LowSpecBudget : HighBudget;
}
