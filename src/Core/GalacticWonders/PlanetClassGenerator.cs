using System;
using System.Collections.Generic;
using DarkSpace.Core.Atmosphere;
using DarkSpace.Core.Data;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.GalacticWonders;

/// <summary>Детерминированный генератор категорий планет и их атмосфер.</summary>
/// <remarks>
/// <para>
/// Категория выбирается от сида <c>(worldSeed, galaxyIndex, systemIndex, bodyIndex)</c>:
/// сначала группа T0/T1/T2/T3/особая, затем взвешенный подтип. Никакие существующие планеты
/// не изменяются: <see cref="Classify"/> только читает <see cref="PlanetData"/> и возвращает
/// категорию-представление.
/// </para>
/// <para>
/// Атмосфера строится через <see cref="AtmosphereComposition.FromParts"/>: доли нормируются,
/// давление зависит от типа и детерминированного разброса. Пряность, посадочные правила и флаги
/// терраформирования берутся из <see cref="PlanetClassCatalog"/>.
/// </para>
/// </remarks>
public static class PlanetClassGenerator
{
    private const int TierTotalWeight = 10_000;

    /// <summary>Базовое давление тонкой атмосферы, кПа.</summary>
    public const double ThinPressureKPa = 8.0;

    /// <summary>Базовое давление пригодной атмосферы, кПа.</summary>
    public const double BreathablePressureKPa = 101.3;

    /// <summary>Базовое давление токсичной атмосферы, кПа.</summary>
    public const double ToxicPressureKPa = 240.0;

    /// <summary>Базовое давление плотной атмосферы газового гиганта, кПа.</summary>
    public const double DensePressureKPa = 100_000.0;

    /// <summary>Базовое давление паровой атмосферы, кПа.</summary>
    public const double SteamPressureKPa = 250.0;

    private static readonly (PlanetTier Tier, int Weight)[] TierWeights =
    {
        (PlanetTier.T0, 6000),
        (PlanetTier.T1, 1800),
        (PlanetTier.T2, 1200),
        (PlanetTier.T3, 700),
        (PlanetTier.Special, 300),
    };

    /// <summary>Генерирует категорию планеты по мировому сиду и индексам.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="galaxyIndex">Индекс галактики.</param>
    /// <param name="systemIndex">Индекс системы.</param>
    /// <param name="bodyIndex">Индекс тела в системе.</param>
    public static PlanetClass Generate(ulong worldSeed, int galaxyIndex, int systemIndex, int bodyIndex)
    {
        ulong root = GalacticWonderSeeds.Root(worldSeed);
        ulong key = GalacticWonderSeeds.PackBody(galaxyIndex, systemIndex, bodyIndex);
        var tierRandom = new DeterministicRandom(GalacticWonderSeeds.For(
            root,
            GalacticWonderDomain.PlanetClass,
            key,
            GalacticWonderSeeds.PurposePlanetTier,
            0));
        PlanetTier tier = PickTier(tierRandom);
        ulong seed = GalacticWonderSeeds.For(root, GalacticWonderDomain.PlanetClass, key, GalacticWonderSeeds.PurposePlanetInstanceSeed, 0);
        var random = new DeterministicRandom(seed);
        PlanetClassDefinition definition = PickDefinition(random, tier);
        return Build(definition, seed, random, bodyIndex);
    }

    /// <summary>
    /// Создаёт экземпляр категории по идентификатору и сиду (удобно для тестов, сейва и ручных сценариев).
    /// </summary>
    /// <param name="definitionId">Идентификатор категории из <see cref="PlanetClassCatalog"/>.</param>
    /// <param name="seed">Детерминированный сид.</param>
    /// <param name="bodyIndex">Индекс тела в системе (для спутников).</param>
    /// <exception cref="System.Collections.Generic.KeyNotFoundException">Если категория не найдена.</exception>
    public static PlanetClass Create(string definitionId, ulong seed, int bodyIndex = 0)
    {
        PlanetClassDefinition definition = PlanetClassCatalog.Get(definitionId);
        var random = new DeterministicRandom(seed);
        return Build(definition, seed, random, bodyIndex);
    }

    /// <summary>
    /// Сопоставляет существующую планету с категорией в духе Spore, не изменяя <see cref="PlanetData"/>.
    /// </summary>
    /// <param name="planet">Планета существующего мира.</param>
    /// <param name="worldSeed">Мировой сид (входит в производный сид категории).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="planet"/> равен <see langword="null"/>.</exception>
    public static PlanetClass Classify(PlanetData planet, ulong worldSeed)
    {
        ArgumentNullException.ThrowIfNull(planet);
        PlanetClassDefinition definition = SelectDefinitionFor(planet);
        ulong seed = SeedHelper.Combine(worldSeed, "galactic-wonders-class", planet.Seed);
        var random = new DeterministicRandom(seed);
        int bodyIndex = 0;
        PlanetClass result = Build(definition, seed, random, bodyIndex);
        return result with
        {
            TemperatureC = Math.Round(planet.TemperatureCelsius, 1),
            Biome = planet.Type,
            Id = (GalacticWonderSeeds.Mix(planet.Seed) | 1UL),
        };
    }

    /// <summary>Строит нормированный состав атмосферы и давление для типа атмосферы.</summary>
    /// <param name="kind">Тип атмосферы.</param>
    /// <param name="seed">Сид разброса давления и примесей.</param>
    public static (AtmosphereComposition Composition, double PressureKPa) BuildAtmosphere(PlanetAtmosphereKind kind, ulong seed)
    {
        var random = new DeterministicRandom(GalacticWonderSeeds.Mix(seed ^ 0x9E3779B97F4A7C15UL));
        double pressure = kind switch
        {
            PlanetAtmosphereKind.None => 0.0,
            PlanetAtmosphereKind.Thin => ThinPressureKPa * random.NextDouble(0.5, 1.8),
            PlanetAtmosphereKind.Breathable => BreathablePressureKPa * random.NextDouble(0.8, 1.2),
            PlanetAtmosphereKind.Toxic => ToxicPressureKPa * random.NextDouble(0.7, 1.6),
            PlanetAtmosphereKind.Dense => DensePressureKPa * random.NextDouble(0.9, 1.1),
            PlanetAtmosphereKind.Steam => SteamPressureKPa * random.NextDouble(0.6, 1.4),
            _ => 0.0,
        };

        AtmosphereComposition composition = kind switch
        {
            PlanetAtmosphereKind.None => AtmosphereComposition.Empty,
            PlanetAtmosphereKind.Thin => AtmosphereComposition.FromParts(
                (AtmosphereSpecies.N2, 0.92),
                (AtmosphereSpecies.CO2, 0.05),
                (AtmosphereSpecies.Ar, 0.03)),
            PlanetAtmosphereKind.Breathable => AtmosphereComposition.FromParts(
                (AtmosphereSpecies.N2, 0.78),
                (AtmosphereSpecies.O2, 0.21),
                (AtmosphereSpecies.Ar, 0.01)),
            PlanetAtmosphereKind.Toxic => AtmosphereComposition.FromParts(
                (AtmosphereSpecies.CO2, 0.55),
                (AtmosphereSpecies.SO2, 0.25),
                (AtmosphereSpecies.H2S, 0.15),
                (AtmosphereSpecies.N2, 0.05)),
            PlanetAtmosphereKind.Dense => AtmosphereComposition.FromParts(
                (AtmosphereSpecies.H2, 0.82),
                (AtmosphereSpecies.He, 0.14),
                (AtmosphereSpecies.CH4, 0.04)),
            PlanetAtmosphereKind.Steam => AtmosphereComposition.FromParts(
                (AtmosphereSpecies.H2O, 0.70),
                (AtmosphereSpecies.CO2, 0.20),
                (AtmosphereSpecies.SO2, 0.10)),
            _ => AtmosphereComposition.Empty,
        };

        return (composition, Math.Round(pressure, 2));
    }

    /// <summary>Пригодна ли атмосфера для дыхания при заданном давлении.</summary>
    /// <param name="kind">Тип атмосферы.</param>
    /// <param name="pressureKPa">Давление, кПа.</param>
    public static bool IsBreathable(PlanetAtmosphereKind kind, double pressureKPa)
        => kind == PlanetAtmosphereKind.Breathable && pressureKPa is >= 50.0 and <= 150.0;

    /// <summary>
    /// Находит ближайшую неисследованную T0-планету, которую заменит планета-приключение.
    /// </summary>
    /// <param name="planets">Список планет системы в порядке орбит.</param>
    /// <param name="adventureIndex">Индекс планеты-приключения.</param>
    /// <returns>Индекс заменяемой планеты или -1, если замены нет.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="planets"/> равен <see langword="null"/>.</exception>
    public static int FindAdventureReplacement(IReadOnlyList<PlanetClass> planets, int adventureIndex)
    {
        ArgumentNullException.ThrowIfNull(planets);
        if (adventureIndex < 0 || adventureIndex >= planets.Count)
        {
            return -1;
        }

        int best = -1;
        int bestDistance = int.MaxValue;
        for (int i = 0; i < planets.Count; i++)
        {
            if (i == adventureIndex)
            {
                continue;
            }

            PlanetClass planet = planets[i];
            if (planet.Tier != PlanetTier.T0 || planet.Discovered)
            {
                continue;
            }

            int distance = Math.Abs(i - adventureIndex);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = i;
            }
        }

        return best;
    }

    private static PlanetClass Build(PlanetClassDefinition definition, ulong seed, DeterministicRandom random, int bodyIndex)
    {
        (AtmosphereComposition composition, double pressure) = BuildAtmosphere(definition.AtmosphereKind, seed);
        double temperature = Math.Round(
            random.NextDouble(definition.MinTemperatureC, definition.MaxTemperatureC),
            1,
            MidpointRounding.AwayFromZero);
        int habitability = Math.Clamp(
            definition.Habitability + random.NextInt(-5, 6),
            0,
            100);
        FairyTaleKind? fairy = definition.IsFairyTale ? (FairyTaleKind)random.NextInt(10) : null;
        GasGiantPalette? palette = definition.IsGasGiant ? (GasGiantPalette)random.NextInt(4) : null;
        int host = definition.RequiresHost ? Math.Max(0, bodyIndex - 1) : -1;
        ulong id = GalacticWonderSeeds.For(
            GalacticWonderSeeds.Root(seed),
            GalacticWonderDomain.PlanetClass,
            seed,
            GalacticWonderSeeds.PurposePlanetIdentity,
            0) | 1UL;

        return new PlanetClass
        {
            Id = id,
            Seed = seed,
            DefinitionId = definition.Id,
            Tier = definition.Tier,
            Subtype = definition.Subtype,
            Biome = definition.Biome,
            AtmosphereKind = definition.AtmosphereKind,
            Atmosphere = composition,
            PressureKPa = pressure,
            TemperatureC = temperature,
            Habitability = habitability,
            FairyKind = fairy,
            GiantPalette = palette,
            HostBodyIndex = host,
        };
    }

    private static PlanetTier PickTier(DeterministicRandom random)
    {
        int roll = random.NextInt(TierTotalWeight);
        int cumulative = 0;
        foreach ((PlanetTier tier, int weight) in TierWeights)
        {
            cumulative += weight;
            if (roll < cumulative)
            {
                return tier;
            }
        }

        return PlanetTier.T0;
    }

    private static PlanetClassDefinition PickDefinition(DeterministicRandom random, PlanetTier tier)
    {
        IReadOnlyList<PlanetClassDefinition> candidates = PlanetClassCatalog.ForTier(tier);
        int total = 0;
        foreach (PlanetClassDefinition candidate in candidates)
        {
            total += Math.Max(1, candidate.Weight);
        }

        int roll = random.NextInt(Math.Max(1, total));
        int cumulative = 0;
        foreach (PlanetClassDefinition candidate in candidates)
        {
            cumulative += Math.Max(1, candidate.Weight);
            if (roll < cumulative)
            {
                return candidate;
            }
        }

        return candidates[candidates.Count - 1];
    }

    private static PlanetClassDefinition SelectDefinitionFor(PlanetData planet)
    {
        if (planet.Type == PlanetType.GasGiant)
        {
            return PlanetClassCatalog.Get(PlanetClassCatalog.GasGiantId);
        }

        if (planet.HasLife)
        {
            if (planet.HasFlora && planet.HasAggressiveFauna)
            {
                return PlanetClassCatalog.Get(PlanetClassCatalog.CivilizedId);
            }

            return PlanetClassCatalog.Get(PlanetClassCatalog.BiosphereId);
        }

        return planet.Type switch
        {
            PlanetType.Ice => PlanetClassCatalog.Get(PlanetClassCatalog.IceId),
            PlanetType.Volcanic => planet.TemperatureCelsius >= 600.0
                ? PlanetClassCatalog.Get(PlanetClassCatalog.MeltingId)
                : PlanetClassCatalog.Get(PlanetClassCatalog.LavaId),
            PlanetType.Rocky => PlanetClassCatalog.Get(PlanetClassCatalog.RockyId),
            PlanetType.Oceanic => PlanetClassCatalog.Get(PlanetClassCatalog.WaterId),
            PlanetType.Desert => PlanetClassCatalog.Get(PlanetClassCatalog.AridId),
            PlanetType.Toxic => PlanetClassCatalog.Get(PlanetClassCatalog.BoilingId),
            PlanetType.Radioactive => PlanetClassCatalog.Get(PlanetClassCatalog.PlutonianId),
            PlanetType.Exotic => PlanetClassCatalog.Get(PlanetClassCatalog.CubeId),
            PlanetType.Jungle => PlanetClassCatalog.Get(PlanetClassCatalog.WaterId),
            _ => PlanetClassCatalog.Get(PlanetClassCatalog.RockyId),
        };
    }
}