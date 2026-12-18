using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Generation;
using DarkSpace.Core.PlanetsExtra;
using DarkSpace.Core.Utils;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты пригодности планет и выбора старта: детерминизм, распределение по множеству сидов,
/// безопасный стартовый район, сводка для HUD и неизменность golden-генерации вне района.
/// </summary>
public sealed class PlanetHospitabilityStartTests
{
    private const int DistributionSeedCount = 200;
    private const ulong DistributionSalt = 0x51A7UL;

    private static readonly Lazy<Distribution> Sample = new(() => ComputeDistribution(DistributionSeedCount));

    [Fact]
    public void Select_IsDeterministic_ForSameSeed()
    {
        ulong[] seeds = { 0x4F4459414C555441UL, 0x0D41524B53504143UL, 42UL };

        foreach (ulong seed in seeds)
        {
            StartProfile first = StartingSystemSelector.Select(seed);
            StartProfile second = StartingSystemSelector.Select(seed);
            Assert.Equal(first, second);
            Assert.Equal(first.Summary, second.Summary);
        }
    }

    [Fact]
    public void Select_IsSensitiveToSeed()
    {
        // Разные сиды должны давать разные старты хотя бы иногда; проверяем на выборке.
        var systems = new HashSet<int>();
        for (int i = 0; i < 40; i++)
        {
            ulong seed = SeedHelper.Combine(DistributionSalt, "sensitivity", (ulong)i);
            systems.Add(StartingSystemSelector.Select(seed).SystemIndex);
        }

        Assert.True(systems.Count > 5, $"Ожидалось разнообразие стартовых систем, получено {systems.Count}.");
    }

    [Fact]
    public void Select_AlwaysInStarterNeighborhood_WithStation_AndMatchesWorldPlanet()
    {
        for (int i = 0; i < 60; i++)
        {
            ulong worldSeed = SeedHelper.Combine(DistributionSalt, "neighborhood", (ulong)i);
            StartProfile profile = StartingSystemSelector.Select(worldSeed);

            GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(worldSeed, 0);
            StarSystemData system = StarSystemGenerator.GenerateSystem(galaxy, profile.SystemIndex);
            Assert.True(system.HasStation, $"Стартовая система {profile.SystemIndex} без станции.");
            Assert.True(StarterNeighborhood.Contains(system), $"Стартовая система {profile.SystemIndex} вне района.");
            Assert.Equal(0, profile.GalaxyIndex);
            Assert.Equal(0, profile.PlanetIndex);

            PlanetData hubPlanet = PlanetGenerator.GeneratePlanet(system, 0);
            PlanetHospitabilityProfile expected = PlanetHospitability.Evaluate(hubPlanet);
            Assert.Equal(hubPlanet.Type, profile.Biome);
            Assert.Equal(expected.Hazard, profile.Hazard);
            Assert.Equal(expected.Habitability, profile.Habitability);
            Assert.Equal(expected.IsEarthLike, profile.IsEarthLike);
            Assert.Equal(system.Name, profile.SystemName);
            Assert.Equal(hubPlanet.Name, profile.PlanetName);
            Assert.Equal(worldSeed, profile.WorldSeed);
        }
    }

    [Fact]
    public void Select_OverManySeeds_PrefersEarthLikeAndMediumHighDevelopment()
    {
        Distribution sample = Sample.Value;

        Assert.True(sample.EarthLikeShare >= 0.55, $"Доля Earth-like стартов слишком мала: {sample.EarthLikeShare:P1}.");
        Assert.True(sample.MediumHighShare >= 0.60, $"Доля среднего/высокого развития мала: {sample.MediumHighShare:P1}.");
        Assert.True(sample.EarthLikeDevelopedShare >= 0.45, $"Доля Earth-like со средним/высоким развитием мала: {sample.EarthLikeDevelopedShare:P1}.");
    }

    [Fact]
    public void Select_OverManySeeds_ArchitectIsRarest_AndStartIsRarelyLethal()
    {
        Distribution sample = Sample.Value;

        Assert.True(sample.ArchitectShare <= 0.02, $"Архитектор на старте встречается слишком часто: {sample.ArchitectShare:P1}.");
        Assert.True(
            sample.ArchitectCount <= sample.PrimitiveCount,
            $"Архитектор ({sample.ArchitectCount}) должен быть реже примитивного развития ({sample.PrimitiveCount}).");
        Assert.True(sample.MediumHighShare > sample.ArchitectShare * 10, "Среднее/высокое развитие должно доминировать над Архитектором.");
        Assert.True(sample.LethalStartShare <= 0.05, $"Смертельный старт встречается слишком часто: {sample.LethalStartShare:P1}.");
        Assert.True(sample.MildStartShare >= 0.70, $"Мягких стартов слишком мало: {sample.MildStartShare:P1}.");
    }

    [Fact]
    public void StarterNeighborhood_Contains_OnlyGalaxyZeroCore()
    {
        StarSystemData origin = Synthetic(galaxyIndex: 0, x: 0.0, y: 0.0, z: 0.0);
        StarSystemData core = Synthetic(galaxyIndex: 0, x: 3.0, y: -4.0, z: 5.0);
        StarSystemData rim = Synthetic(galaxyIndex: 0, x: 20.0, y: 0.0, z: 0.0);
        StarSystemData otherGalaxy = Synthetic(galaxyIndex: 1, x: 3.0, y: 0.0, z: 0.0);

        Assert.False(StarterNeighborhood.Contains(origin));
        Assert.True(StarterNeighborhood.Contains(core));
        Assert.False(StarterNeighborhood.Contains(rim));
        Assert.False(StarterNeighborhood.Contains(otherGalaxy));
        Assert.True(StarterNeighborhood.Contains(0, 3.0, -4.0, 5.0));
        Assert.False(StarterNeighborhood.Contains(2, 3.0, -4.0, 5.0));
    }

    [Fact]
    public void StarterBand_SoftensExtremeBiomesComparedToOuterGalaxy()
    {
        int bandExtreme = 0;
        int bandTotal = 0;
        int outerExtreme = 0;
        int outerTotal = 0;

        for (int i = 0; i < 40; i++)
        {
            ulong worldSeed = SeedHelper.Combine(DistributionSalt, "band-extreme", (ulong)i);
            GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(worldSeed, 0);
            for (int s = 0; s < galaxy.StarCount; s++)
            {
                StarSystemData system = StarSystemGenerator.GenerateSystem(galaxy, s);
                bool inBand = StarterNeighborhood.Contains(system);
                for (int p = 0; p < system.PlanetCount; p++)
                {
                    PlanetType type = PlanetGenerator.GeneratePlanet(system, p).Type;
                    bool extreme = type is PlanetType.Volcanic or PlanetType.Toxic or PlanetType.Radioactive or PlanetType.Exotic;
                    if (inBand)
                    {
                        bandTotal++;
                        if (extreme)
                        {
                            bandExtreme++;
                        }
                    }
                    else
                    {
                        outerTotal++;
                        if (extreme)
                        {
                            outerExtreme++;
                        }
                    }
                }
            }
        }

        Assert.True(bandTotal > 1000 && outerTotal > 1000);
        double bandShare = (double)bandExtreme / bandTotal;
        double outerShare = (double)outerExtreme / outerTotal;
        Assert.True(bandShare <= 0.15, $"В стартовом районе слишком много экстремальных планет: {bandShare:P1}.");
        Assert.True(bandShare < outerShare * 0.6, $"Смягчение района не работает: район {bandShare:P1}, внешняя галактика {outerShare:P1}.");
    }

    [Fact]
    public void StarterBand_NotEveryPlanetIsLethal()
    {
        int systems = 0;
        int systemsWithoutSafePlanet = 0;
        int lethalPlanets = 0;
        int totalPlanets = 0;

        for (int i = 0; i < 30; i++)
        {
            ulong worldSeed = SeedHelper.Combine(DistributionSalt, "band-lethal", (ulong)i);
            GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(worldSeed, 0);
            for (int s = 0; s < galaxy.StarCount; s++)
            {
                StarSystemData system = StarSystemGenerator.GenerateSystem(galaxy, s);
                if (!StarterNeighborhood.Contains(system))
                {
                    continue;
                }

                systems++;
                bool hasSafePlanet = false;
                for (int p = 0; p < system.PlanetCount; p++)
                {
                    PlanetData planet = PlanetGenerator.GeneratePlanet(system, p);
                    totalPlanets++;
                    if (PlanetHospitability.Classify(planet) == PlanetHazardClass.Lethal)
                    {
                        lethalPlanets++;
                    }
                    else
                    {
                        hasSafePlanet = true;
                    }
                }

                if (!hasSafePlanet)
                {
                    systemsWithoutSafePlanet++;
                }
            }
        }

        Assert.True(systems > 200);
        Assert.True(
            (double)lethalPlanets / totalPlanets <= 0.25,
            $"В стартовом районе слишком много смертельных планет: {(double)lethalPlanets / totalPlanets:P1}.");
        Assert.True(
            (double)systemsWithoutSafePlanet / systems <= 0.05,
            $"Слишком много систем района без единой безопасной планеты: {(double)systemsWithoutSafePlanet / systems:P1}.");
    }

    [Fact]
    public void PlanetHospitability_ClassifiesBiomesAndTemperatures()
    {
        PlanetHospitabilityProfile ocean = PlanetHospitability.Evaluate(Planet(PlanetType.Oceanic, 15.0, hasLife: true));
        Assert.Equal(PlanetHazardClass.Mild, ocean.Hazard);
        Assert.True(ocean.IsTemperate);
        Assert.True(ocean.IsEarthLike);
        Assert.True(ocean.Habitability >= 70);

        PlanetHospitabilityProfile sterileOcean = PlanetHospitability.Evaluate(Planet(PlanetType.Oceanic, 15.0, hasLife: false));
        Assert.Equal(PlanetHazardClass.Hostile, sterileOcean.Hazard);
        Assert.False(sterileOcean.IsEarthLike);

        PlanetHospitabilityProfile hotJungle = PlanetHospitability.Evaluate(Planet(PlanetType.Jungle, 70.0, hasLife: true));
        Assert.Equal(PlanetHazardClass.Mild, hotJungle.Hazard);
        Assert.False(hotJungle.IsTemperate);
        Assert.False(hotJungle.IsEarthLike);

        PlanetHospitabilityProfile volcanic = PlanetHospitability.Evaluate(Planet(PlanetType.Volcanic, 420.0, hasLife: false));
        Assert.Equal(PlanetHazardClass.Lethal, volcanic.Hazard);
        Assert.True(volcanic.Habitability <= 10);

        PlanetHospitabilityProfile toxic = PlanetHospitability.Evaluate(Planet(PlanetType.Toxic, 120.0, hasLife: false));
        Assert.Equal(PlanetHazardClass.Lethal, toxic.Hazard);

        PlanetHospitabilityProfile radioactive = PlanetHospitability.Evaluate(Planet(PlanetType.Radioactive, 200.0, hasLife: false));
        Assert.Equal(PlanetHazardClass.Lethal, radioactive.Hazard);

        PlanetHospitabilityProfile exotic = PlanetHospitability.Evaluate(Planet(PlanetType.Exotic, 50.0, hasLife: false));
        Assert.Equal(PlanetHazardClass.Lethal, exotic.Hazard);

        PlanetHospitabilityProfile ice = PlanetHospitability.Evaluate(Planet(PlanetType.Ice, -160.0, hasLife: false));
        Assert.Equal(PlanetHazardClass.Hostile, ice.Hazard);
        Assert.False(ice.IsTemperate);

        PlanetHospitabilityProfile gas = PlanetHospitability.Evaluate(Planet(PlanetType.GasGiant, -120.0, hasLife: false));
        Assert.Equal(PlanetHazardClass.Lethal, gas.Hazard);
        Assert.False(gas.IsTemperate);
        Assert.False(gas.IsEarthLike);
    }

    [Fact]
    public void PlanetHospitability_AggressiveFaunaAndFloraAffectHabitability()
    {
        var peaceful = Planet(PlanetType.Jungle, 25.0, hasLife: true, flora: true, aggressiveFauna: false);
        var dangerous = Planet(PlanetType.Jungle, 25.0, hasLife: true, flora: true, aggressiveFauna: true);

        int peacefulScore = PlanetHospitability.Evaluate(peaceful).Habitability;
        int dangerousScore = PlanetHospitability.Evaluate(dangerous).Habitability;
        Assert.True(peacefulScore > dangerousScore);
        Assert.InRange(peacefulScore, 0, 100);
        Assert.InRange(dangerousScore, 0, 100);
    }

    [Fact]
    public void StartProfile_Summary_ContainsBiomeDevelopmentAndHazard()
    {
        StartProfile profile = StartingSystemSelector.Select(0x4F4459414C555441UL);

        Assert.Contains("Биом:", profile.Summary);
        Assert.Contains("развитие:", profile.Summary);
        Assert.Contains("опасность:", profile.Summary);
        Assert.Contains(PlanetHospitability.BiomeTitle(profile.Biome), profile.Summary);
        Assert.Contains(StartingSystemSelector.DevelopmentTitle(profile.Development), profile.Summary);
        Assert.Contains(PlanetHospitability.HazardTitle(profile.Hazard), profile.Summary);
    }

    [Fact]
    public void DevelopmentBandFor_MapsTechLevelsMonotonically()
    {
        Assert.Equal(StartDevelopmentBand.Primitive, StartingSystemSelector.DevelopmentBandFor(SettlementTechLevel.Stone));
        Assert.Equal(StartDevelopmentBand.Primitive, StartingSystemSelector.DevelopmentBandFor(SettlementTechLevel.Bronze));
        Assert.Equal(StartDevelopmentBand.Low, StartingSystemSelector.DevelopmentBandFor(SettlementTechLevel.Industrial));
        Assert.Equal(StartDevelopmentBand.Medium, StartingSystemSelector.DevelopmentBandFor(SettlementTechLevel.Information));
        Assert.Equal(StartDevelopmentBand.Medium, StartingSystemSelector.DevelopmentBandFor(SettlementTechLevel.Interplanetary));
        Assert.Equal(StartDevelopmentBand.High, StartingSystemSelector.DevelopmentBandFor(SettlementTechLevel.Stellar));
        Assert.Equal(StartDevelopmentBand.Architect, StartingSystemSelector.DevelopmentBandFor(SettlementTechLevel.Architect));
    }

    [Fact]
    public void GoldenSafety_UnbiasedPlanetGeneration_MatchesReviewedReference()
    {
        // Golden-референс снят ДО изменения генерации: галактика 1, система 0, мировой сид 0x5151.
        // Система вне стартового района, поэтому смягчение биомов её не касается.
        GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(0x5151, 1);
        StarSystemData system = StarSystemGenerator.GenerateSystem(galaxy, 0);
        Assert.False(StarterNeighborhood.Contains(system));

        (PlanetType Type, double Temperature, bool HasLife, ulong Seed)[] expected =
        {
            (PlanetType.Desert, 117.5, false, 0x8CA45878A8B51BE7UL),
            (PlanetType.GasGiant, -59.9, false, 0x4A5274DAD3529ACBUL),
            (PlanetType.Toxic, 115.3, false, 0x957D00F05A156D4FUL),
            (PlanetType.Rocky, 12.5, false, 0x81DC0C434E14BF36UL),
            (PlanetType.Toxic, 134.0, false, 0xD9B3188997EA293DUL),
            (PlanetType.Rocky, 23.2, false, 0x96FC05AC29324237UL),
        };

        Assert.Equal(expected.Length, system.PlanetCount);
        for (int i = 0; i < expected.Length; i++)
        {
            PlanetData planet = PlanetGenerator.GeneratePlanet(system, i);
            Assert.Equal(expected[i].Type, planet.Type);
            Assert.Equal(expected[i].Temperature, planet.TemperatureCelsius, 6);
            Assert.Equal(expected[i].HasLife, planet.HasLife);
            Assert.Equal(expected[i].Seed, planet.Seed);
        }
    }

    [Fact]
    public void GoldenSafety_SimulationGoldenSeed_PlanetZero_TypeIsStableAndDeterministic()
    {
        // Сид golden-сценария симуляции (0x51A7): планеты не входят в снимок, но генерация
        // должна оставаться воспроизводимой и не зависеть от порядка вызовов.
        GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(DistributionSalt, 0);
        StarSystemData system = StarSystemGenerator.GenerateSystem(galaxy, 0);
        PlanetData first = PlanetGenerator.GeneratePlanet(system, 0);
        PlanetData second = PlanetGenerator.GeneratePlanet(system, 0);
        Assert.Equal(first.Type, second.Type);
        Assert.Equal(first.TemperatureCelsius, second.TemperatureCelsius);
        Assert.Equal(first.Seed, second.Seed);
        Assert.Equal(first.Description, second.Description);
    }

    private static Distribution ComputeDistribution(int seedCount)
    {
        int earthLike = 0;
        int mediumHigh = 0;
        int earthLikeDeveloped = 0;
        int architect = 0;
        int primitive = 0;
        int mild = 0;
        int lethal = 0;

        for (int i = 0; i < seedCount; i++)
        {
            ulong worldSeed = SeedHelper.Combine(DistributionSalt, "dist", (ulong)i);
            StartProfile profile = StartingSystemSelector.Select(worldSeed);
            bool developed = profile.Development is StartDevelopmentBand.Medium or StartDevelopmentBand.High;
            if (profile.IsEarthLike)
            {
                earthLike++;
            }

            if (developed)
            {
                mediumHigh++;
            }

            if (developed && profile.IsEarthLike)
            {
                earthLikeDeveloped++;
            }

            if (profile.Development == StartDevelopmentBand.Architect)
            {
                architect++;
            }

            if (profile.Development == StartDevelopmentBand.Primitive)
            {
                primitive++;
            }

            if (profile.Hazard == PlanetHazardClass.Mild)
            {
                mild++;
            }
            else if (profile.Hazard == PlanetHazardClass.Lethal)
            {
                lethal++;
            }
        }

        return new Distribution(
            seedCount,
            earthLike,
            mediumHigh,
            earthLikeDeveloped,
            architect,
            primitive,
            mild,
            lethal);
    }

    private static StarSystemData Synthetic(int galaxyIndex, double x, double y, double z)
        => new(
            galaxyIndex,
            0,
            "Synthetic",
            SpectralClass.G,
            3,
            false,
            true,
            EconomyType.Industrial,
            FactionType.EmpireOfDawn,
            x,
            y,
            z,
            12345UL);

    private static PlanetData Planet(
        PlanetType type,
        double temperature,
        bool hasLife,
        bool flora = false,
        bool aggressiveFauna = false)
        => new(
            "Test",
            type,
            1.0,
            "test",
            temperature,
            hasLife,
            aggressiveFauna,
            flora,
            new[] { "Железо" },
            string.Empty,
            7UL);

    private sealed record Distribution(
        int Seeds,
        int EarthLikeCount,
        int MediumHighCount,
        int EarthLikeDevelopedCount,
        int ArchitectCount,
        int PrimitiveCount,
        int MildCount,
        int LethalCount)
    {
        public double EarthLikeShare => (double)EarthLikeCount / Seeds;

        public double MediumHighShare => (double)MediumHighCount / Seeds;

        public double EarthLikeDevelopedShare => (double)EarthLikeDevelopedCount / Seeds;

        public double ArchitectShare => (double)ArchitectCount / Seeds;

        public double MildStartShare => (double)MildCount / Seeds;

        public double LethalStartShare => (double)LethalCount / Seeds;
    }
}