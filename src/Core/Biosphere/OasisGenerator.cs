using System;
using System.Collections.Generic;
using DarkSpace.Core.Atmosphere;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Biosphere;

/// <summary>
/// Детерминированный генератор оазисов на дюнных планетах (<see cref="PlanetType.Desert"/>):
/// оценка экстремальности условий (температура/давление/атмосфера/радиация), редкие природные
/// оазисы (зависят от влажности/воды/атмосферы) и рукотворные купольные оазисы (основной тип).
/// </summary>
/// <remarks>
/// <para>
/// Условия: смертельная/токсичная атмосфера (<see cref="AtmosphereToxicityClass"/> выше
/// <see cref="AtmosphereToxicityClass.Irritant"/>), отсутствие твёрдой поверхности/атмосферы или
/// экстремальность выше порога <see cref="OasisConfig.ExtremityCutoff01"/> дают 0 оазисов.
/// Природный оазис дополнительно требует жидкой воды (температура −5…60 °C, давление ≥ 25 кПа,
/// пары воды ≥ 1000 ppm, низкие токсичность/коррозивность).
/// </para>
/// <para>
/// Сиды выводятся из <c>(worldSeed, planetSeed, planetType)</c> через <see cref="BiosphereSeeds"/>
/// и <see cref="DeterministicRandom"/>; лимиты (<see cref="OasisConfig.MaxSites"/>,
/// <see cref="OasisConfig.MaxDomed"/>, <see cref="OasisConfig.MaxNatural"/>) соблюдаются строго.
/// </para>
/// </remarks>
public static class OasisGenerator
{
    /// <summary>Соль/тег производного сида оазисов.</summary>
    public const string SeedSalt = "biosphere-oasis";

    /// <summary>Полуразмер области размещения оазисов на карте, м.</summary>
    public const double PlacementHalfExtentMeters = 480.0;

    /// <summary>Минимальное расстояние между оазисами, м.</summary>
    public const double MinSiteSpacingMeters = 65.0;

    private static readonly string[] DomedEpithets =
    {
        "Жажда",
        "Тихий сад",
        "Последний колодец",
        "Стеклянный оазис",
        "Северный приют",
        "Соляной форт",
        "Медный купол",
        "Тихая заводь",
    };

    private static readonly string[] NaturalEpithets =
    {
        "Первый источник",
        "Пальмовая тень",
        "Тёплый ключ",
        "Песчаная чаша",
        "Зелёный глаз",
        "Медовый колодец",
    };

    /// <summary>Является ли планета дюнной (пустынной) для целей оазисов.</summary>
    /// <param name="planetType">Тип планеты.</param>
    public static bool IsDuneWorld(PlanetType planetType) => planetType == PlanetType.Desert;

    /// <summary>
    /// Оценивает условия планеты для оазисов (без генерации площадок).
    /// </summary>
    /// <param name="atmosphere">Анализ атмосферы.</param>
    /// <param name="planetType">Тип планеты.</param>
    /// <param name="biome">Климатический биом (метаданные).</param>
    /// <param name="config">Настройки (при null — по умолчанию).</param>
    /// <returns>Оценка экстремальности и шансов.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="atmosphere"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если тип планеты или биом не определены.</exception>
    public static OasisClimateEvaluation Evaluate(
        AtmosphereEnvironment atmosphere,
        PlanetType planetType,
        AtmosphereBiome biome = AtmosphereBiome.Auto,
        OasisConfig? config = null)
    {
        ArgumentNullException.ThrowIfNull(atmosphere);
        EnsureDefined(planetType, biome);
        OasisConfig cfg = (config ?? OasisConfig.Default).Clamped();
        AtmosphereColumn column = atmosphere.Column;
        bool isDune = IsDuneWorld(planetType);
        double temperatureC = column.SurfaceTemperatureCelsius;
        double pressure = column.SurfacePressureKPa;
        bool hasAtmosphere = column.HasAtmosphere;
        bool hasSolidSurface = column.HasSolidSurface && planetType != PlanetType.GasGiant;
        double h2o = hasAtmosphere ? column.Composition.GetFraction(AtmosphereSpecies.H2O) : 0.0;

        double cold = Math.Clamp((-30.0 - temperatureC) / 80.0, 0.0, 1.0);
        double heat = Math.Clamp((temperatureC - 55.0) / 250.0, 0.0, 1.0);
        double temperatureStress = Math.Max(cold, heat);
        double lowPressure = Math.Clamp((12.0 - pressure) / 12.0, 0.0, 1.0);
        double highPressure = Math.Clamp((pressure - 320.0) / 300.0, 0.0, 1.0);
        double pressureStress = Math.Max(lowPressure, highPressure);
        double toxicityStress = Math.Clamp(
            Math.Max(atmosphere.Toxicity.ToxicityIndex01, Math.Max(atmosphere.Toxicity.Corrosivity01, atmosphere.Toxicity.RespiratoryBurn01 * 0.5)),
            0.0,
            1.0);
        double radiationStress = Math.Clamp(atmosphere.Radiation.SurfaceRadiationTransmission01, 0.0, 1.0);
        double habitabilityGap = Math.Clamp(1.0 - atmosphere.Habitability.HabitabilityScore01, 0.0, 1.0);
        double extremity = Math.Clamp(
            (0.34 * temperatureStress) + (0.22 * pressureStress) + (0.26 * toxicityStress)
            + (0.08 * radiationStress) + (0.10 * habitabilityGap),
            0.0,
            1.0);
        double suitability = Math.Clamp(1.0 - extremity, 0.0, 1.0);
        double humidity = Math.Clamp(h2o / 0.012, 0.0, 1.0);

        bool atmosphereAllowed = isDune
            && hasSolidSurface
            && hasAtmosphere
            && atmosphere.Toxicity.ToxicityClass <= AtmosphereToxicityClass.Irritant
            && toxicityStress < 0.5;
        bool naturalWaterAllowed = atmosphereAllowed
            && temperatureC >= -5.0
            && temperatureC <= 60.0
            && pressure >= 25.0
            && toxicityStress <= 0.25
            && atmosphere.Toxicity.Corrosivity01 <= 0.2
            && h2o >= 0.001
            && suitability > 0.25;
        bool notTooExtreme = atmosphereAllowed && extremity <= cfg.ExtremityCutoff01;

        double domedChance = notTooExtreme
            ? Math.Clamp(cfg.BaseDomedChance01 * cfg.DomedChanceScale01 * Math.Pow(suitability, 1.35), 0.0, 0.95)
            : 0.0;
        double naturalChance = notTooExtreme && naturalWaterAllowed
            ? Math.Clamp(
                cfg.BaseNaturalChance01 * cfg.NaturalChanceScale01 * suitability * (0.35 + (0.65 * humidity)),
                0.0,
                0.5)
            : 0.0;

        string blockReason = string.Empty;
        if (!isDune)
        {
            blockReason = "не дюнная планета";
        }
        else if (!hasSolidSurface)
        {
            blockReason = "нет твёрдой поверхности";
        }
        else if (!hasAtmosphere)
        {
            blockReason = "нет атмосферы";
        }
        else if (!atmosphereAllowed)
        {
            blockReason = "токсичная или смертельная атмосфера";
        }
        else if (!notTooExtreme)
        {
            blockReason = "слишком экстремальные температура/давление/радиация";
        }

        return new OasisClimateEvaluation
        {
            IsDuneWorld = isDune,
            TemperatureStress01 = Math.Round(temperatureStress, 4, MidpointRounding.AwayFromZero),
            PressureStress01 = Math.Round(pressureStress, 4, MidpointRounding.AwayFromZero),
            ToxicityStress01 = Math.Round(toxicityStress, 4, MidpointRounding.AwayFromZero),
            RadiationStress01 = Math.Round(radiationStress, 4, MidpointRounding.AwayFromZero),
            HabitabilityGap01 = Math.Round(habitabilityGap, 4, MidpointRounding.AwayFromZero),
            Extremity01 = Math.Round(extremity, 4, MidpointRounding.AwayFromZero),
            Suitability01 = Math.Round(suitability, 4, MidpointRounding.AwayFromZero),
            Humidity01 = Math.Round(humidity, 4, MidpointRounding.AwayFromZero),
            DomedChance01 = Math.Round(domedChance, 4, MidpointRounding.AwayFromZero),
            NaturalChance01 = Math.Round(naturalChance, 4, MidpointRounding.AwayFromZero),
            IsAtmosphereAllowed = atmosphereAllowed,
            IsNaturalWaterAllowed = naturalWaterAllowed,
            BlockReason = blockReason,
        };
    }

    /// <summary>
    /// Генерирует оазисы для планеты (детерминированно от сидов и настроек).
    /// </summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="planetSeed">Сид планеты.</param>
    /// <param name="planetType">Тип планеты.</param>
    /// <param name="biome">Климатический биом (Auto — по типу планеты).</param>
    /// <param name="atmosphere">Готовый анализ атмосферы; при null генерируется <see cref="AtmosphereGenerator"/>.</param>
    /// <param name="config">Настройки/лимиты (при null — по умолчанию).</param>
    /// <returns>План оазисов.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если тип планеты или биом не определены.</exception>
    public static OasisPlan Generate(
        ulong worldSeed,
        ulong planetSeed,
        PlanetType planetType,
        AtmosphereBiome biome = AtmosphereBiome.Auto,
        AtmosphereEnvironment? atmosphere = null,
        OasisConfig? config = null)
    {
        EnsureDefined(planetType, biome);
        OasisConfig cfg = (config ?? OasisConfig.Default).Clamped();
        AtmosphereEnvironment environment = atmosphere
            ?? AtmosphereGenerator.Generate(worldSeed, planetSeed, planetType, biome);
        OasisClimateEvaluation evaluation = Evaluate(environment, planetType, biome, cfg);
        var emptyPlan = new OasisPlan
        {
            WorldSeed = worldSeed,
            PlanetSeed = planetSeed,
            PlanetType = planetType,
            Biome = biome,
            IsDuneWorld = evaluation.IsDuneWorld,
            Evaluation = evaluation,
            Sites = Array.Empty<OasisSite>(),
        };

        if (cfg.MaxSites <= 0 || (evaluation.DomedChance01 <= 0.0 && evaluation.NaturalChance01 <= 0.0))
        {
            return emptyPlan;
        }

        double totalChance = evaluation.DomedChance01 + evaluation.NaturalChance01;
        if (totalChance <= 0.0)
        {
            return emptyPlan;
        }

        double naturalShare = evaluation.NaturalChance01 / totalChance;
        ulong root = BiosphereSeeds.Root(worldSeed);
        ulong key = BiosphereSeeds.PackPlanet(planetSeed, (int)planetType);
        var rollRng = new DeterministicRandom(BiosphereSeeds.For(root, BiosphereDomain.Oasis, key, BiosphereSeeds.PurposeOasisRoll, 0));

        var sites = new List<OasisSite>(cfg.MaxSites);
        int domedCount = 0;
        int naturalCount = 0;
        for (int slot = 0; slot < cfg.MaxSites; slot++)
        {
            if (domedCount >= cfg.MaxDomed && naturalCount >= cfg.MaxNatural)
            {
                break;
            }

            double slotChance = Math.Clamp(totalChance * Math.Pow(cfg.SlotDecay, slot), 0.0, 0.98);
            if (slotChance <= 0.0 || !rollRng.NextBool(slotChance))
            {
                continue;
            }

            double kindRoll = rollRng.NextDouble();
            bool preferNatural = kindRoll < naturalShare;
            bool domedAvailable = domedCount < cfg.MaxDomed;
            bool naturalAvailable = naturalCount < cfg.MaxNatural;
            if (!domedAvailable && !naturalAvailable)
            {
                break;
            }

            OasisKind kind;
            if (preferNatural)
            {
                kind = naturalAvailable ? OasisKind.Natural : OasisKind.Domed;
            }
            else
            {
                kind = domedAvailable ? OasisKind.Domed : OasisKind.Natural;
            }

            ulong siteSeed = BiosphereSeeds.For(root, BiosphereDomain.Oasis, key, BiosphereSeeds.PurposeOasisInstance, slot);
            var siteRng = new DeterministicRandom(siteSeed);
            var placementRng = new DeterministicRandom(
                BiosphereSeeds.For(root, BiosphereDomain.Oasis, key, BiosphereSeeds.PurposeOasisPlacement, slot) ^ rollRng.NextUInt64());
            (double x, double z) = PlaceSite(placementRng, sites, kind == OasisKind.Domed ? 55.0 : 28.0);
            OasisSite site = BuildSite(kind, $"oasis-{(kind == OasisKind.Domed ? "domed" : "natural")}-{slot}", x, z, planetType, siteSeed, siteRng, cfg);
            sites.Add(site);
            if (kind == OasisKind.Domed)
            {
                domedCount++;
            }
            else
            {
                naturalCount++;
            }
        }

        return new OasisPlan
        {
            WorldSeed = worldSeed,
            PlanetSeed = planetSeed,
            PlanetType = planetType,
            Biome = biome,
            IsDuneWorld = evaluation.IsDuneWorld,
            Evaluation = evaluation,
            Sites = sites,
        };
    }

    private static (double X, double Z) PlaceSite(DeterministicRandom rng, List<OasisSite> sites, double radius)
    {
        double limit = Math.Max(radius, PlacementHalfExtentMeters - radius);
        for (int attempt = 0; attempt < 32; attempt++)
        {
            double x = rng.NextDouble(-limit, limit);
            double z = rng.NextDouble(-limit, limit);
            bool ok = true;
            for (int i = 0; i < sites.Count; i++)
            {
                double dx = x - sites[i].X;
                double dz = z - sites[i].Z;
                double need = MinSiteSpacingMeters + sites[i].RadiusMeters + radius;
                if ((dx * dx) + (dz * dz) < need * need)
                {
                    ok = false;
                    break;
                }
            }

            if (ok)
            {
                return (Math.Round(x, 1, MidpointRounding.AwayFromZero), Math.Round(z, 1, MidpointRounding.AwayFromZero));
            }
        }

        double fallbackX = rng.NextDouble(-limit, limit);
        double fallbackZ = rng.NextDouble(-limit, limit);
        return (Math.Round(fallbackX, 1, MidpointRounding.AwayFromZero), Math.Round(fallbackZ, 1, MidpointRounding.AwayFromZero));
    }

    private static OasisSite BuildSite(
        OasisKind kind,
        string id,
        double x,
        double z,
        PlanetType planetType,
        ulong seed,
        DeterministicRandom rng,
        OasisConfig cfg)
    {
        (double lat, double lon) = ToLatLon(x, z, planetType);
        return kind == OasisKind.Domed
            ? BuildDomedSite(id, x, z, lat, lon, seed, rng, cfg)
            : BuildNaturalSite(id, x, z, lat, lon, seed, rng);
    }

    private static OasisSite BuildDomedSite(
        string id,
        double x,
        double z,
        double lat,
        double lon,
        ulong seed,
        DeterministicRandom rng,
        OasisConfig cfg)
    {
        double radius = rng.NextDouble(38.0, 75.0);
        string epithet = DomedEpithets[rng.NextInt(DomedEpithets.Length)];
        string name = $"Купол «{epithet}»";
        OasisWaterSource source = rng.NextBool(0.55) ? OasisWaterSource.Condenser : OasisWaterSource.ArtesianWell;
        OasisFeature features = OasisFeature.Water | OasisFeature.Garden | OasisFeature.Shade | OasisFeature.Trade
            | OasisFeature.Contracts | OasisFeature.Shelter | OasisFeature.LandingPad | OasisFeature.FactionHub
            | OasisFeature.CaravanStop;
        if (rng.NextBool(0.55))
        {
            features |= OasisFeature.Clinic;
        }

        var resources = new List<string> { "water", "food", "garden-produce", "spare-parts" };
        if (rng.NextBool(0.6))
        {
            resources.Add("fuel");
        }

        if (rng.NextBool(0.5))
        {
            resources.Add("medicine");
        }

        var events = new List<OasisEventKind>
        {
            OasisEventKind.WaterTrade,
            OasisEventKind.CaravanRest,
            OasisEventKind.ResearchContract,
        };
        OasisEventKind extraEvent = (OasisEventKind)(3 + rng.NextInt(4));
        if (!events.Contains(extraEvent))
        {
            events.Add(extraEvent);
        }

        var tradeGoods = new List<string> { "water", "food", "garden-produce" };
        string[] extraGoods = { "medicine", "fuel", "spare-parts" };
        int extraGoodCount = 1 + rng.NextInt(2);
        for (int i = 0; i < extraGoodCount; i++)
        {
            string good = extraGoods[rng.NextInt(extraGoods.Length)];
            if (!tradeGoods.Contains(good))
            {
                tradeGoods.Add(good);
            }
        }

        var contracts = new List<string> { "water-delivery", "garden-survey" };
        if (rng.NextBool(0.6))
        {
            contracts.Add("caravan-escort");
        }

        if (rng.NextBool(0.4))
        {
            contracts.Add("dome-repair");
        }

        var flora = new List<string> { "palm_dune", "blossom_crown", "meadow_grass" };
        if (rng.NextBool(0.4))
        {
            flora.Add("berry_shrub");
        }

        double padRadius = rng.NextDouble(cfg.MinLandingPadRadiusMeters, cfg.MaxLandingPadRadiusMeters);
        return new OasisSite
        {
            Id = id,
            Kind = OasisKind.Domed,
            Name = name,
            X = x,
            Z = z,
            RadiusMeters = Math.Round(radius, 1, MidpointRounding.AwayFromZero),
            WaterSource = source,
            HasOpenWater = false,
            Features = features,
            Resources = resources,
            Events = events,
            TradeGoods = tradeGoods,
            ContractIds = contracts,
            FloraSpeciesIds = flora,
            FactionAttraction01 = Math.Round(rng.NextDouble(0.65, 0.95), 3, MidpointRounding.AwayFromZero),
            CaravanAttraction01 = Math.Round(rng.NextDouble(0.70, 0.95), 3, MidpointRounding.AwayFromZero),
            Danger01 = Math.Round(rng.NextDouble(0.05, 0.25), 3, MidpointRounding.AwayFromZero),
            PopulationEstimate = rng.NextInt(40, 601),
            LandingPadRadiusMeters = Math.Round(padRadius, 1, MidpointRounding.AwayFromZero),
            ScannerSignal01 = Math.Round(rng.NextDouble(0.75, 0.95), 3, MidpointRounding.AwayFromZero),
            LatitudeDegrees = lat,
            LongitudeDegrees = lon,
            Seed = seed,
            Description = $"{name}: купольное поселение с водой, садами, торговлей и контрактами.",
        };
    }

    private static OasisSite BuildNaturalSite(
        string id,
        double x,
        double z,
        double lat,
        double lon,
        ulong seed,
        DeterministicRandom rng)
    {
        double radius = rng.NextDouble(16.0, 34.0);
        string epithet = NaturalEpithets[rng.NextInt(NaturalEpithets.Length)];
        string name = $"Оазис «{epithet}»";
        OasisWaterSource source = rng.NextBool(0.65) ? OasisWaterSource.Spring : OasisWaterSource.Aquifer;
        OasisFeature features = OasisFeature.Water | OasisFeature.Garden | OasisFeature.Shade;
        if (rng.NextBool(0.6))
        {
            features |= OasisFeature.CaravanStop;
        }

        if (rng.NextBool(0.3))
        {
            features |= OasisFeature.Shelter;
        }

        var resources = new List<string> { "water", "dates", "herbs" };
        if (rng.NextBool(0.5))
        {
            resources.Add("fruit");
        }

        var events = new List<OasisEventKind>
        {
            OasisEventKind.CaravanRest,
            OasisEventKind.Pilgrimage,
        };
        if (rng.NextBool(0.35))
        {
            events.Add(OasisEventKind.HarvestFestival);
        }

        var flora = new List<string> { "palm_dune", "meadow_grass", "thorn_bush" };
        if (rng.NextBool(0.45))
        {
            flora.Add("berry_shrub");
        }

        return new OasisSite
        {
            Id = id,
            Kind = OasisKind.Natural,
            Name = name,
            X = x,
            Z = z,
            RadiusMeters = Math.Round(radius, 1, MidpointRounding.AwayFromZero),
            WaterSource = source,
            HasOpenWater = true,
            Features = features,
            Resources = resources,
            Events = events,
            TradeGoods = new List<string> { "water", "dates", "herbs" },
            ContractIds = Array.Empty<string>(),
            FloraSpeciesIds = flora,
            FactionAttraction01 = Math.Round(rng.NextDouble(0.25, 0.50), 3, MidpointRounding.AwayFromZero),
            CaravanAttraction01 = Math.Round(rng.NextDouble(0.50, 0.75), 3, MidpointRounding.AwayFromZero),
            Danger01 = Math.Round(rng.NextDouble(0.15, 0.40), 3, MidpointRounding.AwayFromZero),
            PopulationEstimate = rng.NextInt(0, 41),
            LandingPadRadiusMeters = 0.0,
            ScannerSignal01 = Math.Round(rng.NextDouble(0.45, 0.70), 3, MidpointRounding.AwayFromZero),
            LatitudeDegrees = lat,
            LongitudeDegrees = lon,
            Seed = seed,
            Description = $"{name}: природный водоём, пальмы, тень и травы среди дюн.",
        };
    }

    private static (double Latitude, double Longitude) ToLatLon(double x, double z, PlanetType planetType)
    {
        (double radiusKm, _) = ScaleModelV2.Planet(planetType);
        double radiusMeters = Math.Max(1000.0, radiusKm * 1000.0);
        double lat = (z / radiusMeters) * (180.0 / Math.PI);
        double cos = Math.Max(0.01, Math.Cos(lat * Math.PI / 180.0));
        double lon = (x / (radiusMeters * cos)) * (180.0 / Math.PI);
        return (
            Math.Round(Math.Clamp(lat, -90.0, 90.0), 4, MidpointRounding.AwayFromZero),
            Math.Round(Math.Clamp(lon, -180.0, 180.0), 4, MidpointRounding.AwayFromZero));
    }

    private static void EnsureDefined(PlanetType planetType, AtmosphereBiome biome)
    {
        if (!Enum.IsDefined(typeof(PlanetType), planetType))
        {
            throw new ArgumentOutOfRangeException(nameof(planetType), planetType, "Неизвестный тип планеты.");
        }

        if (!Enum.IsDefined(typeof(AtmosphereBiome), biome))
        {
            throw new ArgumentOutOfRangeException(nameof(biome), biome, "Неизвестный биом атмосферы.");
        }
    }
}
