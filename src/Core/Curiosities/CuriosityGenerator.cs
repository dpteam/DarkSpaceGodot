using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Data;
using DarkSpace.Core.Generation;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Physics;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Curiosities;

/// <summary>
/// Детерминированный генератор диковинок космоса по сиду мира, галактике и системе.
/// </summary>
/// <remarks>
/// <para>
/// Генерация полностью stateless и зависит только от <c>(worldSeed, galaxyIndex, systemIndex, bodyIndex)</c>,
/// настроек <see cref="CuriosityGenerationConfig"/> и каталога <see cref="CuriosityCatalog"/>.
/// Она не использует системный ГПСЧ, часы реального времени, <c>Guid</c>, строковые хеши .NET
/// и не меняет порядок вызовов RNG legacy-генераторов: для чтения спектрального класса звезды,
/// числа планет и типа планеты вызываются чистые <see cref="GalaxyGenerator"/>/<see cref="StarSystemGenerator"/>/
/// <see cref="PlanetGenerator"/> без записи состояния.
/// </para>
/// <para>
/// Порядок вывода <see cref="GenerateSystem"/>: сначала космические объекты по слотам 0..N,
/// затем аномальные планеты по возрастанию индекса тела. Идентификаторы стабильны и не зависят
/// от порядка вызовов.
/// </para>
/// </remarks>
public static class CuriosityGenerator
{
    /// <summary>Верхняя граница большой полуоси орбиты диковинки, AU.</summary>
    public const double MaxGeneratedOrbitAu = 48.0;

    /// <summary>Максимальный наклон орбиты диковинки, радианы (около ±10,3°).</summary>
    public const double MaxInclinationRadians = 0.18;

    private const string DesignationLetters = "АБВГДЕЖЗИКЛМНОПРСТУФХЦЧШЭЮЯ";
    private const int DesignationMin = 100;
    private const int DesignationMaxExclusive = 1000;

    /// <summary>
    /// Генерирует все диковинки системы: космические объекты и аномальные планеты.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="galaxyIndex">Индекс галактики (0–255).</param>
    /// <param name="systemIndex">Индекс системы внутри галактики.</param>
    /// <param name="config">Настройки редкости/лимитов; <see langword="null"/> — <see cref="CuriosityGenerationConfig.Default"/>.</param>
    /// <returns>Упорядоченный список диковинок (может быть пустым).</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если индексы галактики/системы вне диапазона или конфигурация некорректна.</exception>
    public static IReadOnlyList<CuriosityInstance> GenerateSystem(
        ulong worldSeed,
        int galaxyIndex,
        int systemIndex,
        CuriosityGenerationConfig? config = null)
    {
        CuriosityGenerationConfig effective = config ?? CuriosityGenerationConfig.Default;
        effective.Validate();
        StarSystemData system = ResolveSystem(worldSeed, galaxyIndex, systemIndex);
        ulong root = CuriositySeeds.Root(worldSeed);
        ulong key = CuriositySeeds.PackSystem(galaxyIndex, systemIndex);
        return GenerateSystemFor(system, root, key, effective);
    }

    /// <summary>
    /// Генерирует только космические аномальные объекты системы (без аномальных планет).
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="galaxyIndex">Индекс галактики (0–255).</param>
    /// <param name="systemIndex">Индекс системы внутри галактики.</param>
    /// <param name="config">Настройки редкости/лимитов; <see langword="null"/> — значения по умолчанию.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если индексы вне диапазона или конфигурация некорректна.</exception>
    public static IReadOnlyList<CuriosityInstance> GenerateSpaceCuriosities(
        ulong worldSeed,
        int galaxyIndex,
        int systemIndex,
        CuriosityGenerationConfig? config = null)
    {
        CuriosityGenerationConfig effective = config ?? CuriosityGenerationConfig.Default;
        effective.Validate();
        StarSystemData system = ResolveSystem(worldSeed, galaxyIndex, systemIndex);
        ulong root = CuriositySeeds.Root(worldSeed);
        ulong key = CuriositySeeds.PackSystem(galaxyIndex, systemIndex);
        var result = new List<CuriosityInstance>();
        AddSpaceObjects(result, system, root, key, effective);
        return result;
    }

    /// <summary>
    /// Генерирует аномалию конкретной планеты системы (если она есть по сиду и лимитам).
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="galaxyIndex">Индекс галактики (0–255).</param>
    /// <param name="systemIndex">Индекс системы внутри галактики.</param>
    /// <param name="bodyIndex">Индекс планеты в системе (0..<c>PlanetCount − 1</c>).</param>
    /// <param name="config">Настройки редкости/лимитов; <see langword="null"/> — значения по умолчанию.</param>
    /// <returns>Аномалия планеты или <see langword="null"/>, если для неё аномалия не выпала или её отсекли лимиты.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если индексы галактики/системы/планеты вне диапазона или конфигурация некорректна.</exception>
    public static CuriosityInstance? GeneratePlanetCuriosity(
        ulong worldSeed,
        int galaxyIndex,
        int systemIndex,
        int bodyIndex,
        CuriosityGenerationConfig? config = null)
    {
        CuriosityGenerationConfig effective = config ?? CuriosityGenerationConfig.Default;
        effective.Validate();
        StarSystemData system = ResolveSystem(worldSeed, galaxyIndex, systemIndex);
        if (bodyIndex < 0 || bodyIndex >= system.PlanetCount)
        {
            throw new ArgumentOutOfRangeException(
                nameof(bodyIndex),
                bodyIndex,
                $"Индекс планеты должен быть в диапазоне 0–{system.PlanetCount - 1}.");
        }

        ulong root = CuriositySeeds.Root(worldSeed);
        ulong key = CuriositySeeds.PackSystem(galaxyIndex, systemIndex);
        IReadOnlyList<CuriosityInstance> all = GenerateSystemFor(system, root, key, effective);
        for (int i = 0; i < all.Count; i++)
        {
            CuriosityInstance item = all[i];
            if (item.Kind == CuriosityKind.PlanetAnomaly && item.HostBodyIndex == bodyIndex)
            {
                return item;
            }
        }

        return null;
    }

    private static StarSystemData ResolveSystem(ulong worldSeed, int galaxyIndex, int systemIndex)
    {
        GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(worldSeed, galaxyIndex);
        if (systemIndex < 0 || systemIndex >= galaxy.StarCount)
        {
            throw new ArgumentOutOfRangeException(
                nameof(systemIndex),
                systemIndex,
                $"Индекс системы должен быть в диапазоне 0–{galaxy.StarCount - 1}.");
        }

        return StarSystemGenerator.GenerateSystem(galaxy, systemIndex);
    }

    private static IReadOnlyList<CuriosityInstance> GenerateSystemFor(
        StarSystemData system,
        ulong root,
        ulong key,
        CuriosityGenerationConfig config)
    {
        var result = new List<CuriosityInstance>();
        AddSpaceObjects(result, system, root, key, config);
        AddPlanetAnomalies(result, system, root, key, config);
        return result;
    }

    private static void AddSpaceObjects(
        List<CuriosityInstance> result,
        StarSystemData system,
        ulong root,
        ulong key,
        CuriosityGenerationConfig config)
    {
        int maxSpace = Math.Min(
            config.MaxSpaceObjectsPerSystem,
            config.MaxTotalPerSystem);
        if (maxSpace <= 0 || config.SpaceObjectChanceBasisPoints <= 0)
        {
            return;
        }

        for (int slot = 0; slot < maxSpace; slot++)
        {
            // Первый слот использует полный шанс системы, последующие — дробный,
            // чтобы вторая находка в той же системе оставалась исключением.
            int chance = slot == 0
                ? config.SpaceObjectChanceBasisPoints
                : config.SpaceObjectChanceBasisPoints / (4 * slot);
            if (chance <= 0)
            {
                continue;
            }

            ulong spawnHash = CuriositySeeds.For(
                root,
                CuriosityDomain.SpaceObject,
                key,
                CuriositySeeds.PurposeSpaceSpawn,
                slot);
            if (CuriositySeeds.BasisPoints(spawnHash) >= chance)
            {
                continue;
            }

            ulong pickHash = CuriositySeeds.For(
                root,
                CuriosityDomain.SpaceObject,
                key,
                CuriositySeeds.PurposeSpacePick,
                slot);
            SpaceCuriosityDefinition? definition = PickWeightedSpace(pickHash, result);
            if (definition is null)
            {
                continue;
            }

            ulong seed = CuriositySeeds.For(
                root,
                CuriosityDomain.SpaceObject,
                key,
                CuriositySeeds.PurposeSpaceInstanceSeed,
                slot);
            ulong id = CuriositySeeds.For(
                root,
                CuriosityDomain.SpaceObject,
                key,
                CuriositySeeds.PurposeSpaceIdentity,
                slot);
            result.Add(CreateSpaceInstance(definition, system, slot, seed, id));
        }
    }

    private static void AddPlanetAnomalies(
        List<CuriosityInstance> result,
        StarSystemData system,
        ulong root,
        ulong key,
        CuriosityGenerationConfig config)
    {
        int remainingTotal = config.MaxTotalPerSystem - result.Count;
        int maxPlanets = Math.Min(config.MaxPlanetAnomaliesPerSystem, remainingTotal);
        if (maxPlanets <= 0 || config.PlanetAnomalyChanceBasisPoints <= 0)
        {
            return;
        }

        int added = 0;
        for (int bodyIndex = 0; bodyIndex < system.PlanetCount && added < maxPlanets; bodyIndex++)
        {
            ulong spawnHash = CuriositySeeds.For(
                root,
                CuriosityDomain.PlanetAnomaly,
                key,
                CuriositySeeds.PurposePlanetSpawn,
                bodyIndex);
            if (CuriositySeeds.BasisPoints(spawnHash) >= config.PlanetAnomalyChanceBasisPoints)
            {
                continue;
            }

            PlanetData planet = PlanetGenerator.GeneratePlanet(system, bodyIndex);
            ulong pickHash = CuriositySeeds.For(
                root,
                CuriosityDomain.PlanetAnomaly,
                key,
                CuriositySeeds.PurposePlanetPick,
                bodyIndex);
            PlanetCuriosityDefinition? definition = PickWeightedPlanet(pickHash, planet.Type, result);
            if (definition is null)
            {
                continue;
            }

            ulong seed = CuriositySeeds.For(
                root,
                CuriosityDomain.PlanetAnomaly,
                key,
                CuriositySeeds.PurposePlanetInstanceSeed,
                bodyIndex);
            ulong id = CuriositySeeds.For(
                root,
                CuriosityDomain.PlanetAnomaly,
                key,
                CuriositySeeds.PurposePlanetIdentity,
                bodyIndex);
            result.Add(CreatePlanetInstance(definition, system, planet, bodyIndex, seed, id));
            added++;
        }
    }

    private static SpaceCuriosityDefinition? PickWeightedSpace(
        ulong hash,
        IReadOnlyList<CuriosityInstance> existing)
    {
        int totalWeight = 0;
        for (int i = 0; i < CuriosityCatalog.SpaceObjects.Count; i++)
        {
            SpaceCuriosityDefinition definition = CuriosityCatalog.SpaceObjects[i];
            if (!ContainsSpaceType(existing, definition.Id))
            {
                totalWeight += CuriosityCatalog.WeightOf(definition.Rarity);
            }
        }

        if (totalWeight <= 0)
        {
            return null;
        }

        int roll = (int)(hash % (ulong)totalWeight);
        for (int i = 0; i < CuriosityCatalog.SpaceObjects.Count; i++)
        {
            SpaceCuriosityDefinition definition = CuriosityCatalog.SpaceObjects[i];
            if (ContainsSpaceType(existing, definition.Id))
            {
                continue;
            }

            roll -= CuriosityCatalog.WeightOf(definition.Rarity);
            if (roll < 0)
            {
                return definition;
            }
        }

        return null;
    }

    private static PlanetCuriosityDefinition? PickWeightedPlanet(
        ulong hash,
        PlanetType planetType,
        IReadOnlyList<CuriosityInstance> existing)
    {
        int totalWeight = 0;
        for (int i = 0; i < CuriosityCatalog.PlanetAnomalies.Count; i++)
        {
            PlanetCuriosityDefinition definition = CuriosityCatalog.PlanetAnomalies[i];
            if (SupportsPlanetType(definition, planetType) && !ContainsPlanetType(existing, definition.Id))
            {
                totalWeight += CuriosityCatalog.WeightOf(definition.Rarity);
            }
        }

        if (totalWeight <= 0)
        {
            return null;
        }

        int roll = (int)(hash % (ulong)totalWeight);
        for (int i = 0; i < CuriosityCatalog.PlanetAnomalies.Count; i++)
        {
            PlanetCuriosityDefinition definition = CuriosityCatalog.PlanetAnomalies[i];
            if (!SupportsPlanetType(definition, planetType) || ContainsPlanetType(existing, definition.Id))
            {
                continue;
            }

            roll -= CuriosityCatalog.WeightOf(definition.Rarity);
            if (roll < 0)
            {
                return definition;
            }
        }

        return null;
    }

    private static bool SupportsPlanetType(PlanetCuriosityDefinition definition, PlanetType planetType)
    {
        for (int i = 0; i < definition.CompatiblePlanetTypes.Count; i++)
        {
            if (definition.CompatiblePlanetTypes[i] == planetType)
            {
                return true;
            }
        }

        return false;
    }

    private static bool ContainsSpaceType(IReadOnlyList<CuriosityInstance> existing, string typeId)
    {
        for (int i = 0; i < existing.Count; i++)
        {
            CuriosityInstance item = existing[i];
            if (item.Kind == CuriosityKind.SpaceObject && string.Equals(item.TypeId, typeId, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static bool ContainsPlanetType(IReadOnlyList<CuriosityInstance> existing, string typeId)
    {
        for (int i = 0; i < existing.Count; i++)
        {
            CuriosityInstance item = existing[i];
            if (item.Kind == CuriosityKind.PlanetAnomaly && string.Equals(item.TypeId, typeId, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static CuriosityInstance CreateSpaceInstance(
        SpaceCuriosityDefinition definition,
        StarSystemData system,
        int slot,
        ulong seed,
        ulong id)
    {
        var random = new DeterministicRandom(seed);
        string designation = CreateDesignation(random);
        string namePattern = definition.NamePatterns[random.NextInt(definition.NamePatterns.Count)];
        string name = string.Format(CultureInfo.InvariantCulture, namePattern, designation);
        string description = definition.Descriptions[random.NextInt(definition.Descriptions.Count)];
        string rewardText = definition.RewardTexts[random.NextInt(definition.RewardTexts.Count)];

        double radius = Math.Round(random.NextDouble(definition.MinRadiusAu, definition.MaxRadiusAu), 8);

        double innerOrbit = Math.Max(definition.MinOrbitAu, ScaleModelV2.MinOrbitAu(system.Star) * 1.05);
        double outerOrbit = Math.Min(definition.MaxOrbitAu, MaxGeneratedOrbitAu);
        if (outerOrbit <= innerOrbit)
        {
            outerOrbit = innerOrbit + 0.25;
        }

        double semiMajorAxis = Math.Round(random.NextDouble(innerOrbit, outerOrbit), 6);
        double eccentricity = Math.Round(
            random.NextDouble(definition.MinEccentricity, definition.MaxEccentricity),
            4);
        double inclination = Math.Round(random.NextDouble(-MaxInclinationRadians, MaxInclinationRadians), 4);
        double node = Math.Round(random.NextDouble(0.0, Math.Tau), 4);
        double periapsis = Math.Round(random.NextDouble(0.0, Math.Tau), 4);
        double meanAnomaly = Math.Round(random.NextDouble(0.0, Math.Tau), 4);

        double mu = ScaleModelV2.StarMu(system.Star);
        double period = Astro.OrbitalPeriod(mu, semiMajorAxis);
        var orbit = new OrbitData(
            slot,
            semiMajorAxis,
            eccentricity,
            inclination,
            node,
            periapsis,
            meanAnomaly,
            period,
            seed);

        return new CuriosityInstance
        {
            Id = id,
            Seed = seed,
            TypeId = definition.Id,
            Kind = CuriosityKind.SpaceObject,
            Rarity = definition.Rarity,
            Danger = definition.Danger,
            Anchor = CuriosityAnchor.StarOrbit,
            GalaxyIndex = system.GalaxyIndex,
            SystemIndex = system.Index,
            HostBodyIndex = -1,
            BasePlanetType = null,
            ModifierCode = string.Empty,
            Name = name,
            Description = description,
            RadiusAu = radius,
            RewardKind = definition.RewardKind,
            RewardText = rewardText,
            Orbit = orbit,
        };
    }

    private static CuriosityInstance CreatePlanetInstance(
        PlanetCuriosityDefinition definition,
        StarSystemData system,
        PlanetData planet,
        int bodyIndex,
        ulong seed,
        ulong id)
    {
        var random = new DeterministicRandom(seed);
        string namePattern = definition.NamePatterns[random.NextInt(definition.NamePatterns.Count)];
        string name = string.Format(CultureInfo.InvariantCulture, namePattern, planet.Name);
        string description = definition.Descriptions[random.NextInt(definition.Descriptions.Count)];
        string rewardText = definition.RewardTexts[random.NextInt(definition.RewardTexts.Count)];
        double radius = ScaleModelV2.PlanetRadiusAu(planet.Type);

        return new CuriosityInstance
        {
            Id = id,
            Seed = seed,
            TypeId = definition.Id,
            Kind = CuriosityKind.PlanetAnomaly,
            Rarity = definition.Rarity,
            Danger = definition.Danger,
            Anchor = CuriosityAnchor.PlanetBody,
            GalaxyIndex = system.GalaxyIndex,
            SystemIndex = system.Index,
            HostBodyIndex = bodyIndex,
            BasePlanetType = planet.Type,
            ModifierCode = definition.ModifierCode,
            Name = name,
            Description = description,
            RadiusAu = radius,
            RewardKind = definition.RewardKind,
            RewardText = rewardText,
            Orbit = null,
        };
    }

    private static string CreateDesignation(DeterministicRandom random)
    {
        char letter = DesignationLetters[random.NextInt(DesignationLetters.Length)];
        int number = random.NextInt(DesignationMin, DesignationMaxExclusive);
        return string.Create(CultureInfo.InvariantCulture, $"{letter}-{number:000}");
    }
}
