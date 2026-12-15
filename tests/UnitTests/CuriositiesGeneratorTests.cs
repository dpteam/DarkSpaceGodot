using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Curiosities;
using DarkSpace.Core.Data;
using DarkSpace.Core.Generation;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Physics;
using Xunit;

namespace DarkSpace.Tests.Unit;

internal static class CuriosityTestKit
{
    public const ulong DefaultWorldSeed = 0x51A7UL;

    public static string Format(CuriosityInstance item)
    {
        string orbit = item.Orbit is { } o
            ? string.Create(
                CultureInfo.InvariantCulture,
                $"{o.BodyIndex},{o.SemiMajorAxis:R},{o.Eccentricity:R},{o.Inclination:R},{o.LongitudeOfAscendingNode:R},{o.ArgumentOfPeriapsis:R},{o.MeanAnomalyAtEpoch:R},{o.PeriodSeconds:R},{o.Seed}")
            : "-";
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{item.Id}|{item.Seed}|{item.TypeId}|{item.Kind}|{item.Rarity}|{item.Danger}|{item.Anchor}|{item.GalaxyIndex}|{item.SystemIndex}|{item.HostBodyIndex}|{item.BasePlanetType}|{item.ModifierCode}|{item.Name}|{item.Description}|{item.RadiusAu:R}|{item.RewardKind}|{item.RewardText}|{orbit}");
    }

    public static List<string> FormatAll(IReadOnlyList<CuriosityInstance> items)
    {
        var result = new List<string>(items.Count);
        foreach (CuriosityInstance item in items)
        {
            result.Add(Format(item));
        }

        return result;
    }

    public static (ulong WorldSeed, int GalaxyIndex, int SystemIndex) FindSystem(
        Func<IReadOnlyList<CuriosityInstance>, bool> predicate,
        CuriosityGenerationConfig? config = null,
        ulong worldSeed = DefaultWorldSeed,
        int maxGalaxies = 3)
    {
        for (int galaxyIndex = 0; galaxyIndex < maxGalaxies; galaxyIndex++)
        {
            GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(worldSeed, galaxyIndex);
            for (int systemIndex = 0; systemIndex < galaxy.StarCount; systemIndex++)
            {
                IReadOnlyList<CuriosityInstance> items = CuriosityGenerator.GenerateSystem(
                    worldSeed,
                    galaxyIndex,
                    systemIndex,
                    config);
                if (predicate(items))
                {
                    return (worldSeed, galaxyIndex, systemIndex);
                }
            }
        }

        throw new InvalidOperationException("Не найдена система, удовлетворяющая условию теста.");
    }

    public static CuriosityInstance FindAnySpaceInstance(ulong worldSeed = DefaultWorldSeed)
    {
        CuriosityGenerationConfig config = new()
        {
            SpaceObjectChanceBasisPoints = 10000,
            MaxSpaceObjectsPerSystem = 1,
            PlanetAnomalyChanceBasisPoints = 0,
            MaxPlanetAnomaliesPerSystem = 0,
            MaxTotalPerSystem = 1,
        };
        (ulong seed, int galaxyIndex, int systemIndex) = FindSystem(
            items => items.Count > 0,
            config,
            worldSeed,
            maxGalaxies: 1);
        IReadOnlyList<CuriosityInstance> result = CuriosityGenerator.GenerateSpaceCuriosities(
            seed,
            galaxyIndex,
            systemIndex,
            config);
        Assert.NotEmpty(result);
        return result[0];
    }

    public static CuriosityInstance FindAnyPlanetInstance(ulong worldSeed = DefaultWorldSeed)
    {
        CuriosityGenerationConfig config = new()
        {
            SpaceObjectChanceBasisPoints = 0,
            MaxSpaceObjectsPerSystem = 0,
            PlanetAnomalyChanceBasisPoints = 10000,
            MaxPlanetAnomaliesPerSystem = 1,
            MaxTotalPerSystem = 1,
        };
        (ulong seed, int galaxyIndex, int systemIndex) = FindSystem(
            items => items.Count > 0,
            config,
            worldSeed,
            maxGalaxies: 1);
        IReadOnlyList<CuriosityInstance> result = CuriosityGenerator.GenerateSystem(
            seed,
            galaxyIndex,
            systemIndex,
            config);
        foreach (CuriosityInstance item in result)
        {
            if (item.Kind == CuriosityKind.PlanetAnomaly)
            {
                return item;
            }
        }

        throw new InvalidOperationException("Не найдена аномальная планета.");
    }
}

/// <summary>Тесты детерминированного генератора диковинок: детерминизм, редкость, лимиты, орбиты, сканер.</summary>
public sealed class CuriositiesGeneratorTests
{
    [Fact]
    public void GenerateSystem_SameInputs_IsDeterministic()
    {
        CuriosityGenerationConfig config = new()
        {
            SpaceObjectChanceBasisPoints = 10000,
            MaxSpaceObjectsPerSystem = 2,
            PlanetAnomalyChanceBasisPoints = 10000,
            MaxPlanetAnomaliesPerSystem = 2,
            MaxTotalPerSystem = 4,
        };
        (ulong seed, int galaxyIndex, int systemIndex) = CuriosityTestKit.FindSystem(
            items => items.Count >= 2,
            config,
            maxGalaxies: 1);

        IReadOnlyList<CuriosityInstance> first = CuriosityGenerator.GenerateSystem(
            seed,
            galaxyIndex,
            systemIndex,
            config);
        IReadOnlyList<CuriosityInstance> second = CuriosityGenerator.GenerateSystem(
            seed,
            galaxyIndex,
            systemIndex,
            config);

        Assert.Equal(first.Count, second.Count);
        Assert.NotEmpty(first);
        List<string> firstText = CuriosityTestKit.FormatAll(first);
        List<string> secondText = CuriosityTestKit.FormatAll(second);
        Assert.Equal(firstText, secondText);
    }

    [Fact]
    public void GenerateSystem_DifferentWorldSeeds_ProduceDifferentInstances()
    {
        CuriosityGenerationConfig config = new()
        {
            SpaceObjectChanceBasisPoints = 10000,
            MaxSpaceObjectsPerSystem = 1,
            PlanetAnomalyChanceBasisPoints = 0,
            MaxPlanetAnomaliesPerSystem = 0,
            MaxTotalPerSystem = 1,
        };
        IReadOnlyList<CuriosityInstance> first = CuriosityGenerator.GenerateSystem(
            0x51A7UL,
            0,
            0,
            config);
        IReadOnlyList<CuriosityInstance> second = CuriosityGenerator.GenerateSystem(
            0x7777UL,
            0,
            0,
            config);

        Assert.Single(first);
        Assert.Single(second);
        Assert.NotEqual(first[0].Id, second[0].Id);
        Assert.NotEqual(first[0].Seed, second[0].Seed);
        Assert.NotEqual(CuriosityTestKit.Format(first[0]), CuriosityTestKit.Format(second[0]));
    }

    [Fact]
    public void GenerateSystem_DifferentSystemsAndGalaxies_HaveUniqueDifferentIds()
    {
        CuriosityGenerationConfig config = new()
        {
            SpaceObjectChanceBasisPoints = 10000,
            MaxSpaceObjectsPerSystem = 1,
            PlanetAnomalyChanceBasisPoints = 0,
            MaxPlanetAnomaliesPerSystem = 0,
            MaxTotalPerSystem = 1,
        };
        GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(CuriosityTestKit.DefaultWorldSeed, 0);
        var ids = new HashSet<ulong>();
        var seeds = new HashSet<ulong>();
        int limit = Math.Min(galaxy.StarCount, 120);
        for (int systemIndex = 0; systemIndex < limit; systemIndex++)
        {
            IReadOnlyList<CuriosityInstance> items = CuriosityGenerator.GenerateSpaceCuriosities(
                CuriosityTestKit.DefaultWorldSeed,
                0,
                systemIndex,
                config);
            Assert.Single(items);
            Assert.True(ids.Add(items[0].Id), $"Повтор id в системе {systemIndex}");
            Assert.True(seeds.Add(items[0].Seed), $"Повтор seed в системе {systemIndex}");
        }

        CuriosityInstance systemZeroGalaxyZero = CuriosityGenerator.GenerateSpaceCuriosities(
            CuriosityTestKit.DefaultWorldSeed,
            0,
            0,
            config)[0];
        CuriosityInstance systemZeroGalaxyOne = CuriosityGenerator.GenerateSpaceCuriosities(
            CuriosityTestKit.DefaultWorldSeed,
            1,
            0,
            config)[0];
        Assert.NotEqual(systemZeroGalaxyZero.Id, systemZeroGalaxyOne.Id);
        Assert.NotEqual(systemZeroGalaxyZero.Seed, systemZeroGalaxyOne.Seed);
    }

    [Fact]
    public void GenerateSystem_DefaultRarity_IsRareButPresent()
    {
        ulong worldSeed = CuriosityTestKit.DefaultWorldSeed;
        GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(worldSeed, 0);
        int systemsWithAny = 0;
        int spaceCount = 0;
        int planetAnomalyCount = 0;
        int totalPlanets = 0;

        for (int systemIndex = 0; systemIndex < galaxy.StarCount; systemIndex++)
        {
            StarSystemData system = StarSystemGenerator.GenerateSystem(galaxy, systemIndex);
            totalPlanets += system.PlanetCount;
            IReadOnlyList<CuriosityInstance> items = CuriosityGenerator.GenerateSystem(
                worldSeed,
                0,
                systemIndex);
            if (items.Count > 0)
            {
                systemsWithAny++;
            }

            foreach (CuriosityInstance item in items)
            {
                if (item.Kind == CuriosityKind.SpaceObject)
                {
                    spaceCount++;
                }
                else
                {
                    planetAnomalyCount++;
                }
            }
        }

        Assert.InRange(systemsWithAny, 1, galaxy.StarCount - 1);
        Assert.True(spaceCount > 0, "За весь прогон не встретилось ни одного космического объекта.");
        Assert.True(planetAnomalyCount > 0, "За весь прогон не встретилось ни одной аномальной планеты.");
        Assert.True(planetAnomalyCount < totalPlanets, "Аномалия не должна быть у каждой планеты.");
        Assert.True(spaceCount < galaxy.StarCount, "Космический объект не должен быть в каждой системе.");
    }

    [Fact]
    public void GenerateSystem_AllRaritiesAndCatalogTypes_CanAppear()
    {
        CuriosityGenerationConfig spaceConfig = new()
        {
            SpaceObjectChanceBasisPoints = 10000,
            MaxSpaceObjectsPerSystem = 1,
            PlanetAnomalyChanceBasisPoints = 0,
            MaxPlanetAnomaliesPerSystem = 0,
            MaxTotalPerSystem = 1,
        };
        var spaceRarities = new HashSet<CuriosityRarity>();
        var spaceTypes = new HashSet<string>(StringComparer.Ordinal);
        int spaceCommon = 0;
        int spaceRare = 0;
        int spaceLegendary = 0;
        int spaceSamples = 0;

        for (int galaxyIndex = 0; galaxyIndex < 2 && spaceSamples < 450; galaxyIndex++)
        {
            GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(CuriosityTestKit.DefaultWorldSeed, galaxyIndex);
            for (int systemIndex = 0; systemIndex < galaxy.StarCount && spaceSamples < 450; systemIndex++)
            {
                IReadOnlyList<CuriosityInstance> items = CuriosityGenerator.GenerateSpaceCuriosities(
                    CuriosityTestKit.DefaultWorldSeed,
                    galaxyIndex,
                    systemIndex,
                    spaceConfig);
                foreach (CuriosityInstance item in items)
                {
                    spaceSamples++;
                    spaceRarities.Add(item.Rarity);
                    spaceTypes.Add(item.TypeId);
                    if (item.Rarity == CuriosityRarity.Common)
                    {
                        spaceCommon++;
                    }
                    else if (item.Rarity == CuriosityRarity.Rare)
                    {
                        spaceRare++;
                    }
                    else if (item.Rarity == CuriosityRarity.Legendary)
                    {
                        spaceLegendary++;
                    }
                }
            }
        }

        Assert.Contains(CuriosityRarity.Common, spaceRarities);
        Assert.Contains(CuriosityRarity.Rare, spaceRarities);
        Assert.Contains(CuriosityRarity.Legendary, spaceRarities);
        Assert.True(spaceCommon > spaceRare);
        Assert.True(spaceRare > spaceLegendary);
        Assert.True(spaceTypes.Count >= 10, $"Встретилось слишком мало типов космических объектов: {spaceTypes.Count}");

        CuriosityGenerationConfig planetConfig = new()
        {
            SpaceObjectChanceBasisPoints = 0,
            MaxSpaceObjectsPerSystem = 0,
            PlanetAnomalyChanceBasisPoints = 10000,
            MaxPlanetAnomaliesPerSystem = 4,
            MaxTotalPerSystem = 4,
        };
        var planetRarities = new HashSet<CuriosityRarity>();
        var planetTypes = new HashSet<string>(StringComparer.Ordinal);
        int planetSamples = 0;
        for (int galaxyIndex = 0; galaxyIndex < 2 && planetSamples < 300; galaxyIndex++)
        {
            GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(CuriosityTestKit.DefaultWorldSeed, galaxyIndex);
            for (int systemIndex = 0; systemIndex < Math.Min(galaxy.StarCount, 80) && planetSamples < 300; systemIndex++)
            {
                IReadOnlyList<CuriosityInstance> items = CuriosityGenerator.GenerateSystem(
                    CuriosityTestKit.DefaultWorldSeed,
                    galaxyIndex,
                    systemIndex,
                    planetConfig);
                foreach (CuriosityInstance item in items)
                {
                    if (item.Kind != CuriosityKind.PlanetAnomaly)
                    {
                        continue;
                    }

                    planetSamples++;
                    planetRarities.Add(item.Rarity);
                    planetTypes.Add(item.TypeId);
                }
            }
        }

        Assert.Contains(CuriosityRarity.Common, planetRarities);
        Assert.Contains(CuriosityRarity.Rare, planetRarities);
        Assert.Contains(CuriosityRarity.Legendary, planetRarities);
        Assert.True(planetTypes.Count >= 6, $"Встретилось слишком мало типов аномальных планет: {planetTypes.Count}");
    }

    [Fact]
    public void GenerateSystem_RespectsConfiguredLimits()
    {
        CuriosityGenerationConfig limited = new()
        {
            SpaceObjectChanceBasisPoints = 10000,
            MaxSpaceObjectsPerSystem = 3,
            PlanetAnomalyChanceBasisPoints = 10000,
            MaxPlanetAnomaliesPerSystem = 2,
            MaxTotalPerSystem = 4,
        };
        for (int systemIndex = 0; systemIndex < 40; systemIndex++)
        {
            IReadOnlyList<CuriosityInstance> items = CuriosityGenerator.GenerateSystem(
                CuriosityTestKit.DefaultWorldSeed,
                0,
                systemIndex,
                limited);
            Assert.InRange(items.Count, 0, 4);
            int spaces = 0;
            int planets = 0;
            var usedTypes = new HashSet<string>(StringComparer.Ordinal);
            int lastBody = -1;
            foreach (CuriosityInstance item in items)
            {
                if (item.Kind == CuriosityKind.SpaceObject)
                {
                    spaces++;
                    Assert.True(item.HostBodyIndex == -1);
                }
                else
                {
                    planets++;
                    Assert.True(item.HostBodyIndex > lastBody, "Аномальные планеты должны идти по возрастанию индекса тела.");
                    lastBody = item.HostBodyIndex;
                }

                Assert.True(usedTypes.Add(item.TypeId), $"Дубликат типа {item.TypeId} в одной системе.");
            }

            Assert.True(spaces <= 3);
            Assert.True(planets <= 2);
        }

        CuriosityGenerationConfig totalOne = new()
        {
            SpaceObjectChanceBasisPoints = 10000,
            MaxSpaceObjectsPerSystem = 3,
            PlanetAnomalyChanceBasisPoints = 10000,
            MaxPlanetAnomaliesPerSystem = 3,
            MaxTotalPerSystem = 1,
        };
        for (int systemIndex = 0; systemIndex < 20; systemIndex++)
        {
            IReadOnlyList<CuriosityInstance> items = CuriosityGenerator.GenerateSystem(
                CuriosityTestKit.DefaultWorldSeed,
                0,
                systemIndex,
                totalOne);
            Assert.InRange(items.Count, 1, 1);
        }

        CuriosityGenerationConfig disabled = new()
        {
            SpaceObjectChanceBasisPoints = 10000,
            MaxSpaceObjectsPerSystem = 0,
            PlanetAnomalyChanceBasisPoints = 10000,
            MaxPlanetAnomaliesPerSystem = 0,
            MaxTotalPerSystem = 0,
        };
        Assert.Empty(CuriosityGenerator.GenerateSystem(
            CuriosityTestKit.DefaultWorldSeed,
            0,
            0,
            disabled));
    }

    [Fact]
    public void GenerateSystem_EmptyWhenChancesAreZero()
    {
        CuriosityGenerationConfig zeroChance = new()
        {
            SpaceObjectChanceBasisPoints = 0,
            PlanetAnomalyChanceBasisPoints = 0,
        };
        for (int systemIndex = 0; systemIndex < 20; systemIndex++)
        {
            Assert.Empty(CuriosityGenerator.GenerateSystem(
                CuriosityTestKit.DefaultWorldSeed,
                0,
                systemIndex,
                zeroChance));
        }
    }

    [Fact]
    public void SpaceCuriosities_MatchSpacePrefixOfGenerateSystem()
    {
        CuriosityGenerationConfig config = new()
        {
            SpaceObjectChanceBasisPoints = 10000,
            MaxSpaceObjectsPerSystem = 2,
            PlanetAnomalyChanceBasisPoints = 10000,
            MaxPlanetAnomaliesPerSystem = 2,
            MaxTotalPerSystem = 4,
        };
        (ulong seed, int galaxyIndex, int systemIndex) = CuriosityTestKit.FindSystem(
            items => items.Count >= 2,
            config,
            maxGalaxies: 1);
        IReadOnlyList<CuriosityInstance> all = CuriosityGenerator.GenerateSystem(
            seed,
            galaxyIndex,
            systemIndex,
            config);
        IReadOnlyList<CuriosityInstance> space = CuriosityGenerator.GenerateSpaceCuriosities(
            seed,
            galaxyIndex,
            systemIndex,
            config);
        Assert.True(space.Count >= 1);
        for (int i = 0; i < space.Count; i++)
        {
            Assert.Equal(CuriosityKind.SpaceObject, all[i].Kind);
            Assert.Equal(CuriosityTestKit.Format(space[i]), CuriosityTestKit.Format(all[i]));
        }

        for (int i = space.Count; i < all.Count; i++)
        {
            Assert.Equal(CuriosityKind.PlanetAnomaly, all[i].Kind);
        }
    }

    [Fact]
    public void PlanetCuriosity_MatchesGenerateSystem_ForEveryBody()
    {
        CuriosityGenerationConfig config = new()
        {
            SpaceObjectChanceBasisPoints = 0,
            MaxSpaceObjectsPerSystem = 0,
            PlanetAnomalyChanceBasisPoints = 10000,
            MaxPlanetAnomaliesPerSystem = 2,
            MaxTotalPerSystem = 2,
        };
        (ulong seed, int galaxyIndex, int systemIndex) = CuriosityTestKit.FindSystem(
            items => items.Count >= 1,
            config,
            maxGalaxies: 1);
        GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(seed, galaxyIndex);
        StarSystemData system = StarSystemGenerator.GenerateSystem(galaxy, systemIndex);
        IReadOnlyList<CuriosityInstance> all = CuriosityGenerator.GenerateSystem(
            seed,
            galaxyIndex,
            systemIndex,
            config);
        int fromSystem = 0;
        foreach (CuriosityInstance item in all)
        {
            if (item.Kind == CuriosityKind.PlanetAnomaly)
            {
                fromSystem++;
            }
        }

        int fromPlanet = 0;
        for (int bodyIndex = 0; bodyIndex < system.PlanetCount; bodyIndex++)
        {
            CuriosityInstance? anomaly = CuriosityGenerator.GeneratePlanetCuriosity(
                seed,
                galaxyIndex,
                systemIndex,
                bodyIndex,
                config);
            if (anomaly is null)
            {
                continue;
            }

            fromPlanet++;
            Assert.Equal(CuriosityKind.PlanetAnomaly, anomaly.Kind);
            Assert.Equal(bodyIndex, anomaly.HostBodyIndex);
            CuriosityInstance? inSystem = null;
            foreach (CuriosityInstance item in all)
            {
                if (item.Kind == CuriosityKind.PlanetAnomaly && item.HostBodyIndex == bodyIndex)
                {
                    inSystem = item;
                    break;
                }
            }

            Assert.NotNull(inSystem);
            Assert.Equal(CuriosityTestKit.Format(inSystem!), CuriosityTestKit.Format(anomaly));
        }

        Assert.Equal(fromSystem, fromPlanet);
        Assert.Throws<ArgumentOutOfRangeException>(
            () => CuriosityGenerator.GeneratePlanetCuriosity(seed, galaxyIndex, systemIndex, -1, config));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => CuriosityGenerator.GeneratePlanetCuriosity(seed, galaxyIndex, systemIndex, system.PlanetCount, config));
    }

    [Fact]
    public void PlanetCuriosity_IsCompatibleWithHostPlanetType_AndHasNoStarOrbit()
    {
        CuriosityGenerationConfig config = new()
        {
            SpaceObjectChanceBasisPoints = 0,
            MaxSpaceObjectsPerSystem = 0,
            PlanetAnomalyChanceBasisPoints = 10000,
            MaxPlanetAnomaliesPerSystem = 4,
            MaxTotalPerSystem = 4,
        };
        int checkedCount = 0;
        for (int systemIndex = 0; systemIndex < 60 && checkedCount < 40; systemIndex++)
        {
            GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(CuriosityTestKit.DefaultWorldSeed, 0);
            StarSystemData system = StarSystemGenerator.GenerateSystem(galaxy, systemIndex);
            IReadOnlyList<CuriosityInstance> items = CuriosityGenerator.GenerateSystem(
                CuriosityTestKit.DefaultWorldSeed,
                0,
                systemIndex,
                config);
            foreach (CuriosityInstance item in items)
            {
                if (item.Kind != CuriosityKind.PlanetAnomaly)
                {
                    continue;
                }

                checkedCount++;
                PlanetCuriosityDefinition? definition = CuriosityCatalog.FindPlanet(item.TypeId);
                Assert.NotNull(definition);
                Assert.InRange(item.HostBodyIndex, 0, system.PlanetCount - 1);
                PlanetData planet = PlanetGenerator.GeneratePlanet(system, item.HostBodyIndex);
                Assert.Equal(planet.Type, item.BasePlanetType);
                Assert.Contains(planet.Type, definition!.CompatiblePlanetTypes);
                Assert.Equal(definition.ModifierCode, item.ModifierCode);
                Assert.Equal(definition.Rarity, item.Rarity);
                Assert.Equal(definition.Danger, item.Danger);
                Assert.Equal(definition.RewardKind, item.RewardKind);
                Assert.Equal(CuriosityAnchor.PlanetBody, item.Anchor);
                Assert.Null(item.Orbit);
                Assert.False(item.HasStarOrbit);
                Assert.Equal(ScaleModelV2.PlanetRadiusAu(planet.Type), item.RadiusAu, 10);
                Assert.Contains(planet.Name, item.Name, StringComparison.Ordinal);
                Assert.True(double.IsFinite(item.RadiusAu) && item.RadiusAu > 0.0 && item.RadiusAu < 0.01);
                Assert.Throws<InvalidOperationException>(() => item.PositionAt(0.0));
                Assert.Throws<InvalidOperationException>(() => item.VelocityAt(0.0));
                Vector3D host = new(1.25, -0.5, 3.75);
                Assert.Equal(host, item.PositionAt(123.0, host));
                Assert.Equal(host, item.ToSnapshot().PositionAt(123.0, host));
                Assert.Equal(0.0, item.DistanceTo(host, 123.0, host), 12);
                Assert.True(item.IsWithinScannerRadius(host, 123.0, 0.01, host));
                Assert.False(item.IsWithinScannerRadius(new Vector3D(50.0, 0.0, 0.0), 123.0, 0.01, host));
            }
        }

        Assert.True(checkedCount >= 10, $"Проверено слишком мало аномальных планет: {checkedCount}");
    }

    [Fact]
    public void SpaceCuriosity_OrbitAndPositions_AreFiniteAndKeplerian()
    {
        CuriosityGenerationConfig config = new()
        {
            SpaceObjectChanceBasisPoints = 10000,
            MaxSpaceObjectsPerSystem = 2,
            PlanetAnomalyChanceBasisPoints = 0,
            MaxPlanetAnomaliesPerSystem = 0,
            MaxTotalPerSystem = 2,
        };
        int checkedCount = 0;
        for (int systemIndex = 0; systemIndex < 30 && checkedCount < 40; systemIndex++)
        {
            ulong worldSeed = CuriosityTestKit.DefaultWorldSeed;
            GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(worldSeed, 0);
            StarSystemData system = StarSystemGenerator.GenerateSystem(galaxy, systemIndex);
            double mu = ScaleModelV2.StarMu(system.Star);
            IReadOnlyList<CuriosityInstance> items = CuriosityGenerator.GenerateSpaceCuriosities(
                worldSeed,
                0,
                systemIndex,
                config);
            foreach (CuriosityInstance item in items)
            {
                checkedCount++;
                SpaceCuriosityDefinition? definition = CuriosityCatalog.FindSpace(item.TypeId);
                Assert.NotNull(definition);
                Assert.Equal(CuriosityKind.SpaceObject, item.Kind);
                Assert.Equal(CuriosityAnchor.StarOrbit, item.Anchor);
                Assert.Equal(-1, item.HostBodyIndex);
                Assert.Null(item.BasePlanetType);
                Assert.Equal(string.Empty, item.ModifierCode);
                Assert.True(item.HasStarOrbit);
                Assert.NotNull(item.Orbit);
                OrbitData orbit = item.Orbit!;

                Assert.True(double.IsFinite(item.RadiusAu));
                Assert.True(item.RadiusAu >= definition!.MinRadiusAu - 1e-8);
                Assert.True(item.RadiusAu <= definition.MaxRadiusAu + 1e-8);
                Assert.True(item.RadiusAu > 0.0 && item.RadiusAu < 0.5);

                Assert.True(double.IsFinite(orbit.SemiMajorAxis));
                Assert.InRange(orbit.SemiMajorAxis, 0.1, CuriosityGenerator.MaxGeneratedOrbitAu + 1.0);
                Assert.True(orbit.SemiMajorAxis >= definition.MinOrbitAu - 1e-6);
                Assert.True(orbit.SemiMajorAxis <= definition.MaxOrbitAu + 1e-6);
                Assert.InRange(orbit.Eccentricity, 0.0, 0.8);
                Assert.True(orbit.Eccentricity >= definition.MinEccentricity - 1e-6);
                Assert.True(orbit.Eccentricity <= definition.MaxEccentricity + 1e-6);
                Assert.True(Math.Abs(orbit.Inclination) <= CuriosityGenerator.MaxInclinationRadians + 1e-6);
                Assert.True(double.IsFinite(orbit.PeriodSeconds) && orbit.PeriodSeconds > 0.0);
                Assert.True(double.IsFinite(orbit.LongitudeOfAscendingNode));
                Assert.True(double.IsFinite(orbit.ArgumentOfPeriapsis));
                Assert.True(double.IsFinite(orbit.MeanAnomalyAtEpoch));

                double expectedPeriod = Astro.OrbitalPeriod(mu, orbit.SemiMajorAxis);
                Assert.InRange(Math.Abs(orbit.PeriodSeconds - expectedPeriod), 0.0, expectedPeriod * 1e-9);

                double periapsis = orbit.SemiMajorAxis * (1.0 - orbit.Eccentricity);
                double apoapsis = orbit.SemiMajorAxis * (1.0 + orbit.Eccentricity);
                foreach (double time in new[] { 0.0, 333.3, 12345.6, orbit.PeriodSeconds * 0.5 })
                {
                    Vector3D position = item.PositionAt(time);
                    AssertFinite(position);
                    double radius = position.Length;
                    Assert.InRange(radius, periapsis * (1.0 - 1e-9), apoapsis * (1.0 + 1e-9));

                    Vector3D velocity = item.VelocityAt(time);
                    AssertFinite(velocity);
                    double visViva = Astro.VisVivaSpeed(mu, radius, orbit.SemiMajorAxis);
                    Assert.InRange(Math.Abs(velocity.Length - visViva), 0.0, Math.Max(1e-9, visViva * 1e-6));
                }

                Vector3D atZero = item.PositionAt(0.0);
                Vector3D atPeriod = item.PositionAt(orbit.PeriodSeconds);
                Assert.True((atZero - atPeriod).Length < 1e-6, "Орбита должна быть периодичной.");
                Vector3D atQuarter = item.PositionAt(orbit.PeriodSeconds * 0.25);
                Assert.True((atZero - atQuarter).Length > 1e-9, "Позиция должна меняться со временем.");
            }
        }

        Assert.True(checkedCount >= 20, $"Проверено слишком мало космических объектов: {checkedCount}");
    }

    [Fact]
    public void ScannerRange_WorksForSpaceAndPlanetAnomalies()
    {
        CuriosityInstance space = CuriosityTestKit.FindAnySpaceInstance();
        double time = 777.0;
        Vector3D position = space.PositionAt(time);
        Assert.True(space.IsWithinScannerRadius(position, time, 0.001));
        Assert.False(space.IsWithinScannerRadius(position + new Vector3D(1.0, 0.0, 0.0), time, 0.001));

        Vector3D offset = position + new Vector3D(0.01, 0.0, 0.0);
        Assert.True(space.IsWithinScannerRadius(offset, time, 0.010001));
        Assert.False(space.IsWithinScannerRadius(offset, time, 0.009999));
        Assert.Equal(space.DistanceTo(offset, time), space.DistanceTo(offset, time, Vector3D.Zero), 10);

        CuriositySnapshot snapshot = space.ToSnapshot();
        Assert.True(snapshot.IsWithinScannerRadius(position, time, 0.001));
        Assert.False(snapshot.IsWithinScannerRadius(offset, time, 0.009999));

        CuriosityInstance planet = CuriosityTestKit.FindAnyPlanetInstance();
        Assert.Throws<InvalidOperationException>(
            () => planet.IsWithinScannerRadius(position, time, 0.001));
        Assert.False(planet.IsWithinScannerRadius(position, time, 0.001, Vector3D.Zero));
        foreach (double badRadius in new[] { 0.0, -1.0, double.NaN, double.PositiveInfinity })
        {
            Assert.Throws<ArgumentOutOfRangeException>(
                () => space.IsWithinScannerRadius(position, time, badRadius));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => space.ToSnapshot().IsWithinScannerRadius(position, time, badRadius));
        }
    }

    [Fact]
    public void GenerateMethods_InvalidIndicesAndConfig_Throw()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => CuriosityGenerator.GenerateSystem(1UL, -1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => CuriosityGenerator.GenerateSystem(1UL, GalaxyGenerator.MaxGalaxyCount, 0));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => CuriosityGenerator.GenerateSystem(1UL, 0, -1));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => CuriosityGenerator.GenerateSystem(1UL, 0, 999_999));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => CuriosityGenerator.GenerateSpaceCuriosities(1UL, 0, 999_999));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => CuriosityGenerator.GeneratePlanetCuriosity(1UL, 0, 0, -1));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => CuriosityGenerator.GeneratePlanetCuriosity(1UL, 0, 0, 999));

        CuriosityGenerationConfig[] badConfigs =
        {
            new() { SpaceObjectChanceBasisPoints = -1 },
            new() { SpaceObjectChanceBasisPoints = 10001 },
            new() { PlanetAnomalyChanceBasisPoints = -1 },
            new() { PlanetAnomalyChanceBasisPoints = 10001 },
            new() { MaxSpaceObjectsPerSystem = -1 },
            new() { MaxSpaceObjectsPerSystem = CuriosityGenerationConfig.MaxSupportedPerSystem + 1 },
            new() { MaxPlanetAnomaliesPerSystem = -1 },
            new() { MaxTotalPerSystem = -1 },
            new() { MaxTotalPerSystem = CuriosityGenerationConfig.MaxSupportedPerSystem + 1 },
        };
        foreach (CuriosityGenerationConfig config in badConfigs)
        {
            Assert.Throws<ArgumentOutOfRangeException>(
                () => CuriosityGenerator.GenerateSystem(CuriosityTestKit.DefaultWorldSeed, 0, 0, config));
        }
    }

    [Fact]
    public void GeneratedNamesAndLoreTexts_AreNonEmptyAndSane()
    {
        CuriosityGenerationConfig config = new()
        {
            SpaceObjectChanceBasisPoints = 10000,
            MaxSpaceObjectsPerSystem = 2,
            PlanetAnomalyChanceBasisPoints = 10000,
            MaxPlanetAnomaliesPerSystem = 2,
            MaxTotalPerSystem = 4,
        };
        int checkedCount = 0;
        for (int systemIndex = 0; systemIndex < 15; systemIndex++)
        {
            IReadOnlyList<CuriosityInstance> items = CuriosityGenerator.GenerateSystem(
                CuriosityTestKit.DefaultWorldSeed,
                0,
                systemIndex,
                config);
            foreach (CuriosityInstance item in items)
            {
                checkedCount++;
                Assert.False(string.IsNullOrWhiteSpace(item.Name));
                Assert.InRange(item.Name.Length, 4, 120);
                Assert.DoesNotContain("{", item.Name, StringComparison.Ordinal);
                Assert.DoesNotContain("}", item.Name, StringComparison.Ordinal);
                Assert.False(string.IsNullOrWhiteSpace(item.Description));
                Assert.InRange(item.Description.Length, 30, 400);
                Assert.False(string.IsNullOrWhiteSpace(item.RewardText));
                Assert.InRange(item.RewardText.Length, 20, 400);
                Assert.Equal(item.Description, item.Description!.Trim());
                Assert.Equal(item.RewardText, item.RewardText!.Trim());
                Assert.True(item.Id != 0UL || item.Seed != 0UL);
            }
        }

        Assert.True(checkedCount >= 20, $"Проверено слишком мало экземпляров: {checkedCount}");
    }

    [Fact]
    public void Generator_IsCultureInvariant()
    {
        CuriosityGenerationConfig config = new()
        {
            SpaceObjectChanceBasisPoints = 10000,
            MaxSpaceObjectsPerSystem = 1,
            PlanetAnomalyChanceBasisPoints = 10000,
            MaxPlanetAnomaliesPerSystem = 1,
            MaxTotalPerSystem = 2,
        };
        (ulong seed, int galaxyIndex, int systemIndex) = CuriosityTestKit.FindSystem(
            items => items.Count == 2,
            config,
            maxGalaxies: 1);
        CultureInfo originalCulture = CultureInfo.CurrentCulture;
        CultureInfo originalUiCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("ru-RU");
            CultureInfo.CurrentUICulture = new CultureInfo("ru-RU");
            List<string> ru = CuriosityTestKit.FormatAll(
                CuriosityGenerator.GenerateSystem(seed, galaxyIndex, systemIndex, config));

            CultureInfo.CurrentCulture = new CultureInfo("en-US");
            CultureInfo.CurrentUICulture = new CultureInfo("en-US");
            List<string> en = CuriosityTestKit.FormatAll(
                CuriosityGenerator.GenerateSystem(seed, galaxyIndex, systemIndex, config));

            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
            List<string> invariant = CuriosityTestKit.FormatAll(
                CuriosityGenerator.GenerateSystem(seed, galaxyIndex, systemIndex, config));

            Assert.Equal(ru, en);
            Assert.Equal(ru, invariant);
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
            CultureInfo.CurrentUICulture = originalUiCulture;
        }
    }

    [Fact]
    public void Generator_DoesNotAffectLegacyWorldGeneration()
    {
        ulong worldSeed = CuriosityTestKit.DefaultWorldSeed;
        GalaxyData galaxyBefore = GalaxyGenerator.GenerateGalaxy(worldSeed, 0);
        StarSystemData systemBefore = StarSystemGenerator.GenerateSystem(galaxyBefore, 0);
        PlanetData planetBefore = PlanetGenerator.GeneratePlanet(systemBefore, 0);

        for (int systemIndex = 0; systemIndex < 10; systemIndex++)
        {
            CuriosityGenerator.GenerateSystem(worldSeed, 0, systemIndex);
        }

        GalaxyData galaxyAfter = GalaxyGenerator.GenerateGalaxy(worldSeed, 0);
        StarSystemData systemAfter = StarSystemGenerator.GenerateSystem(galaxyAfter, 0);
        PlanetData planetAfter = PlanetGenerator.GeneratePlanet(systemAfter, 0);

        Assert.Equal(galaxyBefore, galaxyAfter);
        Assert.Equal(systemBefore, systemAfter);
        Assert.Equal(planetBefore.Name, planetAfter.Name);
        Assert.Equal(planetBefore.Type, planetAfter.Type);
        Assert.Equal(planetBefore.Gravity, planetAfter.Gravity);
        Assert.Equal(planetBefore.TemperatureCelsius, planetAfter.TemperatureCelsius);
        Assert.Equal(planetBefore.Description, planetAfter.Description);
        Assert.Equal(planetBefore.Seed, planetAfter.Seed);
    }

    [Fact]
    public void CuriositySeeds_AreDeterministicAndSensitiveToInputs()
    {
        ulong root = CuriositySeeds.Root(0x51A7UL);
        Assert.Equal(0xF86FD26DBE3E3DD6UL, root);
        Assert.Equal(root, CuriositySeeds.Root(0x51A7UL));
        Assert.NotEqual(root, CuriositySeeds.Root(0x7777UL));

        ulong keyA = CuriositySeeds.PackSystem(0, 1);
        ulong keyB = CuriositySeeds.PackSystem(1, 0);
        Assert.NotEqual(keyA, keyB);
        Assert.Equal((1UL << 32), CuriositySeeds.PackSystem(1, 0));

        ulong baseline = CuriositySeeds.For(
            root,
            CuriosityDomain.SpaceObject,
            keyA,
            CuriositySeeds.PurposeSpaceSpawn,
            0);
        Assert.Equal(0xF2231F18B2B37569UL, baseline);
        Assert.Equal(
            0xB098A5D2C6FA55C9UL,
            CuriositySeeds.For(root, CuriosityDomain.PlanetAnomaly, CuriositySeeds.PackSystem(1, 0), CuriositySeeds.PurposePlanetSpawn, 3));
        Assert.Equal(
            baseline,
            CuriositySeeds.For(root, CuriosityDomain.SpaceObject, keyA, CuriositySeeds.PurposeSpaceSpawn, 0));
        Assert.NotEqual(
            baseline,
            CuriositySeeds.For(root, CuriosityDomain.PlanetAnomaly, keyA, CuriositySeeds.PurposeSpaceSpawn, 0));
        Assert.NotEqual(
            baseline,
            CuriositySeeds.For(root, CuriosityDomain.SpaceObject, keyB, CuriositySeeds.PurposeSpaceSpawn, 0));
        Assert.NotEqual(
            baseline,
            CuriositySeeds.For(root, CuriosityDomain.SpaceObject, keyA, CuriositySeeds.PurposeSpacePick, 0));
        Assert.NotEqual(
            baseline,
            CuriositySeeds.For(root, CuriosityDomain.SpaceObject, keyA, CuriositySeeds.PurposeSpaceSpawn, 1));

        foreach (ulong hash in new[] { 0UL, 1UL, ulong.MaxValue, baseline })
        {
            Assert.InRange(CuriositySeeds.BasisPoints(hash), 0, 9999);
        }
    }

    private static void AssertFinite(Vector3D value)
    {
        Assert.True(double.IsFinite(value.X));
        Assert.True(double.IsFinite(value.Y));
        Assert.True(double.IsFinite(value.Z));
    }
}
