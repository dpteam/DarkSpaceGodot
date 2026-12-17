using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.GalacticWonders;

/// <summary>Редкие объекты одной звёздной системы (данные, без интеграции в снимок мира).</summary>
/// <param name="GalaxyIndex">Индекс галактики.</param>
/// <param name="SystemIndex">Индекс системы.</param>
/// <param name="Seed">Сид системы для модуля.</param>
/// <param name="Wonders">Список редких объектов.</param>
/// <param name="BinaryStar">Двойная звезда системы или <see langword="null"/>.</param>
public sealed record WonderSystem(
    int GalaxyIndex,
    int SystemIndex,
    ulong Seed,
    IReadOnlyList<WonderInstance> Wonders,
    BinaryStarOrbit? BinaryStar)
{
    /// <summary>Есть ли в системе двойная звезда.</summary>
    public bool HasBinaryStar => BinaryStar is not null;

    /// <summary>Число редких объектов в системе.</summary>
    public int WonderCount => Wonders.Count;
}

/// <summary>Редкие объекты галактики: центр и системы с диковинами.</summary>
/// <param name="GalaxyIndex">Индекс галактики.</param>
/// <param name="Seed">Корневой сид модуля для галактики.</param>
/// <param name="Center">Центр галактики.</param>
/// <param name="Systems">Системы с редкими объектами/двойными звёздами.</param>
public sealed record GalacticWonderGalaxy(
    int GalaxyIndex,
    ulong Seed,
    GalacticCenter Center,
    IReadOnlyList<WonderSystem> Systems)
{
    /// <summary>Суммарное число редких объектов во всех системах.</summary>
    public int WonderCount
    {
        get
        {
            int count = 0;
            foreach (WonderSystem system in Systems)
            {
                count += system.WonderCount;
            }

            return count;
        }
    }

    /// <summary>Число систем с двойной звездой.</summary>
    public int BinaryStarCount
    {
        get
        {
            int count = 0;
            foreach (WonderSystem system in Systems)
            {
                if (system.HasBinaryStar)
                {
                    count++;
                }
            }

            return count;
        }
    }
}

/// <summary>Детерминированный генератор редких объектов и двойных звёзд по сиду.</summary>
/// <remarks>
/// Генератор не читает и не изменяет существующие миры: он строит независимые данные по
/// <c>(worldSeed, galaxyIndex, systemIndex, слот)</c>. Для связи с текущей моделью
/// <see cref="SpectralClass.Binary"/> можно передать класс звезды в
/// <see cref="GenerateSystem(ulong, int, int, GalacticWonderConfig?, SpectralClass?)"/>.
/// </remarks>
public static class WonderGenerator
{
    private static readonly WonderColor BlackHoleTint = new(20, 16, 24);
    private static readonly WonderColor WormholeTint = new(120, 210, 255);
    private static readonly WonderColor DiskTint = new(255, 176, 110);
    private static readonly WonderColor CometTint = new(205, 240, 255);
    private static readonly WonderColor BeltTint = new(170, 150, 130);
    private static readonly WonderColor GalaxyTint = new(220, 210, 255);
    private static readonly WonderColor NebulaTint = new(140, 110, 220);

    /// <summary>Генерирует двойную звезду и редкие объекты одной системы.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="galaxyIndex">Индекс галактики.</param>
    /// <param name="systemIndex">Индекс системы.</param>
    /// <param name="config">Настройки или <see langword="null"/> для значений по умолчанию.</param>
    /// <param name="existingStar">Текущий класс звезды для связи с существующей моделью (может быть <see langword="null"/>).</param>
    public static WonderSystem GenerateSystem(
        ulong worldSeed,
        int galaxyIndex,
        int systemIndex,
        GalacticWonderConfig? config = null,
        SpectralClass? existingStar = null)
    {
        GalacticWonderConfig effective = (config ?? GalacticWonderConfig.Default).Validate();
        ulong root = GalacticWonderSeeds.Root(worldSeed);
        ulong key = GalacticWonderSeeds.PackSystem(galaxyIndex, systemIndex);

        BinaryStarOrbit? binary = GenerateBinary(root, key, existingStar, effective);
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        var wonders = new List<WonderInstance>();
        for (int slot = 0; slot < effective.MaxWondersPerSystem; slot++)
        {
            ulong spawnHash = GalacticWonderSeeds.For(root, GalacticWonderDomain.Wonder, key, GalacticWonderSeeds.PurposeWonderSpawn, slot + 1);
            if (GalacticWonderSeeds.BasisPoints(spawnHash) >= effective.SystemWonderChanceBasisPoints)
            {
                continue;
            }

            WonderInstance? instance = CreateWonder(root, key, galaxyIndex, systemIndex, slot, counts, effective);
            if (instance is not null)
            {
                wonders.Add(instance);
            }
        }

        return new WonderSystem(
            galaxyIndex,
            systemIndex,
            root,
            new ReadOnlyCollection<WonderInstance>(wonders),
            binary);
    }

    /// <summary>Генерирует все системы галактики и её центр.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="galaxyIndex">Индекс галактики.</param>
    /// <param name="systemCount">Число систем (0..4096).</param>
    /// <param name="config">Настройки или <see langword="null"/> для значений по умолчанию.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если число систем вне диапазона 0..4096.</exception>
    public static GalacticWonderGalaxy GenerateGalaxy(
        ulong worldSeed,
        int galaxyIndex,
        int systemCount,
        GalacticWonderConfig? config = null)
    {
        if (systemCount is < 0 or > 4096)
        {
            throw new ArgumentOutOfRangeException(nameof(systemCount), systemCount, "Число систем должно быть в диапазоне 0..4096.");
        }

        var systems = new List<WonderSystem>(systemCount);
        for (int system = 0; system < systemCount; system++)
        {
            systems.Add(GenerateSystem(worldSeed, galaxyIndex, system, config));
        }

        GalacticCenter center = GalacticCenterGenerator.Generate(worldSeed, galaxyIndex);
        return new GalacticWonderGalaxy(
            galaxyIndex,
            GalacticWonderSeeds.Root(worldSeed),
            center,
            new ReadOnlyCollection<WonderSystem>(systems));
    }

    private static BinaryStarOrbit? GenerateBinary(
        ulong root,
        ulong key,
        SpectralClass? existingStar,
        GalacticWonderConfig config)
    {
        ulong binaryHash = GalacticWonderSeeds.For(root, GalacticWonderDomain.BinaryStar, key, GalacticWonderSeeds.PurposeBinaryType, 0);
        bool forced = existingStar == SpectralClass.Binary;
        if (!forced && GalacticWonderSeeds.BasisPoints(binaryHash) >= config.BinaryStarChanceBasisPoints)
        {
            return null;
        }

        ulong seed = GalacticWonderSeeds.For(root, GalacticWonderDomain.BinaryStar, key, GalacticWonderSeeds.PurposeBinaryOrbit, 0);
        return existingStar is { } star
            ? BinaryStarGenerator.ForSpectralClass(star, seed)
            : BinaryStarGenerator.Generate(seed);
    }

    private static WonderInstance? CreateWonder(
        ulong root,
        ulong systemKey,
        int galaxyIndex,
        int systemIndex,
        int slot,
        Dictionary<string, int> counts,
        GalacticWonderConfig config)
    {
        ulong pickHash = GalacticWonderSeeds.For(root, GalacticWonderDomain.Wonder, systemKey, GalacticWonderSeeds.PurposeWonderPick, slot);
        WonderDefinition? definition = PickDefinition(pickHash, counts, config);
        if (definition is null)
        {
            return null;
        }

        counts[definition.Id] = counts.TryGetValue(definition.Id, out int count) ? count + 1 : 1;
        ulong instanceSeed = GalacticWonderSeeds.For(
            root,
            GalacticWonderDomain.Wonder,
            systemKey,
            GalacticWonderSeeds.PurposeWonderInstanceSeed,
            slot);
        var random = new DeterministicRandom(instanceSeed);
        Vector3D position = WonderGeometry.PositionAtDistance(random, definition.MinDistanceAu, definition.MaxDistanceAu);
        double radius = WonderGeometry.Lerp(definition.RadiusMinAu, definition.RadiusMaxAu, random.NextDouble());
        double rotation = definition.Kind is WonderKind.AsteroidBelt or WonderKind.DistantGalaxy or WonderKind.Nebula
            ? 0.0
            : random.NextDouble(0.5, 60.0);
        WonderColor tint = WonderGeometry.Tint(BaseTint(definition.Kind), instanceSeed);

        ProtoplanetaryDisk? disk = null;
        double beltInner = 0.0;
        double beltOuter = 0.0;
        double tail = 0.0;
        int bodyCount = 0;
        double collisionRisk = 0.0;
        OrbitData? orbit = null;

        if (definition.Kind == WonderKind.ProtoplanetaryDisk)
        {
            bool blackHole = definition.Id == WonderCatalog.BlackHoleDiskId;
            disk = ProtoplanetaryDiskGenerator.Generate(instanceSeed, blackHole);
        }
        else if (definition.Kind == WonderKind.AsteroidBelt)
        {
            beltInner = random.NextDouble(definition.MinDistanceAu, definition.MaxDistanceAu);
            beltOuter = beltInner + random.NextDouble(0.5, 3.0);
            bodyCount = random.NextInt(1_000, 500_000);
            collisionRisk = Math.Round(random.NextDouble(0.001, 0.080), 4);
        }
        else if (definition.Kind == WonderKind.Comet)
        {
            tail = Math.Round(random.NextDouble(0.001, 0.050), 4);
            collisionRisk = Math.Round(random.NextDouble(0.010, 0.250), 4);
            orbit = CometOrbit(position.Length, instanceSeed, random);
        }

        ulong id = GalacticWonderSeeds.For(
            root,
            GalacticWonderDomain.Wonder,
            systemKey,
            GalacticWonderSeeds.PurposeWonderIdentity,
            slot) | 1UL;

        return new WonderInstance
        {
            Id = id,
            Seed = instanceSeed,
            DefinitionId = definition.Id,
            GalaxyIndex = galaxyIndex,
            SystemIndex = systemIndex,
            LocalPositionAu = position,
            Orbit = orbit,
            VisualRadiusAu = radius,
            RotationPeriodSeconds = rotation,
            Disk = disk,
            BeltInnerAu = beltInner,
            BeltOuterAu = beltOuter,
            TailLengthAu = tail,
            BodyCount = bodyCount,
            CollisionRiskPerCrossing = collisionRisk,
            Tint = tint,
        };
    }

    private static WonderDefinition? PickDefinition(ulong pickHash, Dictionary<string, int> counts, GalacticWonderConfig config)
    {
        int total = 0;
        foreach (WonderDefinition definition in WonderCatalog.All)
        {
            if (!IsEligible(definition, counts, config))
            {
                continue;
            }

            total += Math.Max(0, definition.SpawnWeight);
        }

        if (total <= 0)
        {
            return null;
        }

        int roll = (int)(pickHash % (ulong)total);
        int cumulative = 0;
        foreach (WonderDefinition definition in WonderCatalog.All)
        {
            if (!IsEligible(definition, counts, config))
            {
                continue;
            }

            cumulative += Math.Max(0, definition.SpawnWeight);
            if (roll < cumulative)
            {
                return definition;
            }
        }

        return null;
    }

    private static bool IsEligible(WonderDefinition definition, Dictionary<string, int> counts, GalacticWonderConfig config)
    {
        if (definition.IsUnique || definition.SpawnWeight <= 0)
        {
            return false;
        }

        int count = counts.TryGetValue(definition.Id, out int value) ? value : 0;
        if (count >= definition.MaxPerSystem)
        {
            return false;
        }

        if (definition.Kind == WonderKind.Comet && count >= config.MaxCometsPerSystem)
        {
            return false;
        }

        if (definition.Kind == WonderKind.AsteroidBelt && count >= config.MaxBeltsPerSystem)
        {
            return false;
        }

        return true;
    }

    private static OrbitData CometOrbit(double distanceAu, ulong seed, DeterministicRandom random)
    {
        double semiMajor = Math.Max(0.1, distanceAu);
        double eccentricity = random.NextDouble(0.35, 0.92);
        double inclination = random.NextDouble(0.0, 0.35);
        double node = random.NextDouble(0.0, Math.Tau);
        double periapsis = random.NextDouble(0.0, Math.Tau);
        double anomaly = random.NextDouble(0.0, Math.Tau);
        double period = Math.Tau * Math.Sqrt(Math.Pow(semiMajor, 3.0) / ScaleModelV2.MuSun);
        return new OrbitData(-1, semiMajor, eccentricity, inclination, node, periapsis, anomaly, period, seed);
    }

    private static WonderColor BaseTint(WonderKind kind) => kind switch
    {
        WonderKind.BlackHole => BlackHoleTint,
        WonderKind.Wormhole => WormholeTint,
        WonderKind.ProtoplanetaryDisk => DiskTint,
        WonderKind.Comet => CometTint,
        WonderKind.AsteroidBelt => BeltTint,
        WonderKind.DistantGalaxy => GalaxyTint,
        WonderKind.Nebula => NebulaTint,
        _ => new WonderColor(255, 96, 64),
    };
}

/// <summary>Аналитические оценки распределения редких объектов (без бросков).</summary>
public static class WonderDistribution
{
    /// <summary>Суммарный вес всех не-уникальных объектов каталога.</summary>
    public static int TotalSpawnWeight
    {
        get
        {
            int total = 0;
            foreach (WonderDefinition definition in WonderCatalog.All)
            {
                if (!definition.IsUnique)
                {
                    total += Math.Max(0, definition.SpawnWeight);
                }
            }

            return total;
        }
    }

    /// <summary>Доля вида среди всех не-уникальных объектов, 0..1.</summary>
    /// <param name="definition">Определение вида.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="definition"/> равен <see langword="null"/>.</exception>
    public static double Share(WonderDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        int total = TotalSpawnWeight;
        return total <= 0 ? 0.0 : Math.Max(0, definition.SpawnWeight) / (double)total;
    }

    /// <summary>Ожидаемое число объектов вида в системе.</summary>
    /// <param name="definition">Определение вида.</param>
    /// <param name="config">Настройки.</param>
    /// <exception cref="ArgumentNullException">Если аргумент равен <see langword="null"/>.</exception>
    public static double ExpectedPerSystem(WonderDefinition definition, GalacticWonderConfig config)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(config);
        GalacticWonderConfig effective = config.Clamped();
        return effective.SystemWonderChanceBasisPoints / 10_000.0
            * effective.MaxWondersPerSystem
            * Share(definition);
    }

    /// <summary>Ожидаемое число объектов вида в галактике из <paramref name="systemCount"/> систем.</summary>
    /// <param name="definition">Определение вида.</param>
    /// <param name="config">Настройки.</param>
    /// <param name="systemCount">Число систем.</param>
    /// <exception cref="ArgumentNullException">Если аргумент равен <see langword="null"/>.</exception>
    public static double ExpectedPerGalaxy(WonderDefinition definition, GalacticWonderConfig config, int systemCount)
    {
        if (systemCount <= 0)
        {
            return 0.0;
        }

        return ExpectedPerSystem(definition, config) * systemCount;
    }

    /// <summary>Вероятность появления двойной звезды у системы, 0..1.</summary>
    /// <param name="config">Настройки.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="config"/> равен <see langword="null"/>.</exception>
    public static double BinaryStarProbability(GalacticWonderConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        return config.Clamped().BinaryStarChanceBasisPoints / 10_000.0;
    }
}