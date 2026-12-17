using System;
using System.IO;
using DarkSpace.Core.Atmosphere;
using DarkSpace.Core.Biosphere;
using DarkSpace.Core.Data;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты детерминизма, сводного генератора, сидов и запретов (API/приватные темы) модуля биосферы.</summary>
public sealed class BiosphereDeterminismTests
{
    [Fact]
    public void FullPlanet_IsDeterministic_AndSeedDependent()
    {
        BiospherePlanet first = BiosphereGenerator.Generate(101, 202, PlanetType.Oceanic);
        BiospherePlanet second = BiosphereGenerator.Generate(101, 202, PlanetType.Oceanic);
        string firstJson = BiosphereState.ToJson(BiosphereState.FromPlanet(first));
        string secondJson = BiosphereState.ToJson(BiosphereState.FromPlanet(second));
        Assert.Equal(firstJson, secondJson);
        Assert.Equal(first.Flora.TreeCount, second.Flora.TreeCount);
        Assert.Equal(first.Flora.UnderstoryCount, second.Flora.UnderstoryCount);
        Assert.Equal(first.Flora.Season, second.Flora.Season);
        Assert.Equal(first.Flora.SeasonPalette, second.Flora.SeasonPalette);
        Assert.Equal(first.MassProfile, second.MassProfile);
        Assert.Equal(first.HyperRules, second.HyperRules);

        string otherPlanet = BiosphereState.ToJson(BiosphereState.FromPlanet(BiosphereGenerator.Generate(101, 203, PlanetType.Oceanic)));
        string otherWorld = BiosphereState.ToJson(BiosphereState.FromPlanet(BiosphereGenerator.Generate(102, 202, PlanetType.Oceanic)));
        Assert.NotEqual(firstJson, otherPlanet);
        Assert.NotEqual(firstJson, otherWorld);

        BiospherePlanet spring = BiosphereGenerator.Generate(101, 202, PlanetType.Oceanic, season: FloraSeason.Spring);
        BiospherePlanet winter = BiosphereGenerator.Generate(101, 202, PlanetType.Oceanic, season: FloraSeason.Winter);
        Assert.Equal(FloraSeason.Spring, spring.Flora.Season);
        Assert.Equal(FloraSeason.Winter, winter.Flora.Season);
        Assert.NotEqual(spring.Flora.SeasonPalette, winter.Flora.SeasonPalette);
        Assert.NotEqual(
            BiosphereState.ToJson(BiosphereState.FromPlanet(spring)),
            BiosphereState.ToJson(BiosphereState.FromPlanet(winter)));
    }

    [Fact]
    public void GenerateForPlanet_UsesPlanetSeedGravityAndValidatesArguments()
    {
        PlanetData hyperPlanet = BiosphereTestKit.Planet(PlanetType.Jungle, 1.9, 4242UL);
        BiospherePlanet hyper = BiosphereGenerator.GenerateForPlanet(hyperPlanet, 55);
        Assert.True(hyper.IsHyperEarth);
        Assert.True(hyper.MassProfile.IsHyperEarth);
        Assert.NotEmpty(hyper.HyperTrees.Trees);
        Assert.NotEmpty(hyper.GiantFauna.Herds);
        Assert.Equal(4242UL, hyper.PlanetSeed);
        Assert.Equal(55UL, hyper.WorldSeed);
        Assert.True(hyper.Flora.IsVegetated);
        Assert.False(hyper.Oases.IsDuneWorld);
        Assert.Empty(hyper.Oases.Sites);

        BiospherePlanet same = BiosphereGenerator.GenerateForPlanet(hyperPlanet, 55);
        Assert.Equal(
            BiosphereState.ToJson(BiosphereState.FromPlanet(hyper)),
            BiosphereState.ToJson(BiosphereState.FromPlanet(same)));

        PlanetData lightPlanet = BiosphereTestKit.Planet(PlanetType.Jungle, 1.1, 4242UL);
        BiospherePlanet light = BiosphereGenerator.GenerateForPlanet(lightPlanet, 55);
        Assert.False(light.IsHyperEarth);
        Assert.Empty(light.HyperTrees.Trees);
        Assert.Empty(light.GiantFauna.Herds);
        Assert.NotEqual(hyper.GiantFauna.Herds.Count, light.GiantFauna.Herds.Count);
        Assert.True(hyper.Flora.Density01 > 0.0 && light.Flora.Density01 > 0.0);

        Assert.Throws<ArgumentNullException>(() => BiosphereGenerator.GenerateForPlanet(null!, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => BiosphereGenerator.GenerateForPlanet(BiosphereTestKit.Planet((PlanetType)999, 1.9), 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => BiosphereGenerator.GenerateForPlanet(hyperPlanet, 1, (AtmosphereBiome)999));
        Assert.Throws<ArgumentOutOfRangeException>(() => BiosphereGenerator.GenerateForPlanet(hyperPlanet, 1, season: (FloraSeason)999));
    }

    [Fact]
    public void HyperEarth_IsSeparateRulesBudgetsAndRisks_WithoutFloraRegression()
    {
        BiospherePlanet normal = BiosphereGenerator.Generate(
            300,
            400,
            PlanetType.Jungle,
            AtmosphereBiome.Jungle,
            BiosphereTestKit.Earthlike(PlanetType.Jungle, 298.15),
            gravityG: 1.05);
        BiospherePlanet hyper = BiosphereGenerator.Generate(
            300,
            400,
            PlanetType.Jungle,
            AtmosphereBiome.Jungle,
            BiosphereTestKit.Earthlike(PlanetType.Jungle, 298.15),
            gravityG: 2.0);
        Assert.False(normal.IsHyperEarth);
        Assert.True(hyper.IsHyperEarth);
        Assert.True(hyper.HyperRules.Applies);
        Assert.False(normal.HyperRules.Applies);
        Assert.Empty(normal.HyperTrees.Trees);
        Assert.Empty(normal.GiantFauna.Herds);
        Assert.NotEmpty(hyper.HyperTrees.Trees);
        Assert.NotEmpty(hyper.GiantFauna.Herds);
        Assert.True(hyper.HyperRules.HyperTreeHeightMultiplier > normal.HyperRules.HyperTreeHeightMultiplier);
        Assert.True(hyper.HyperRules.FaunaSizeMultiplier > normal.HyperRules.FaunaSizeMultiplier);
        Assert.NotEqual(HyperEarthRiskLevel.None, hyper.HyperRules.RiskLevel);
        Assert.True(hyper.Flora.IsVegetated);
        Assert.True(normal.Flora.IsVegetated);
        Assert.True(hyper.Flora.TreeCount > 0);

        HyperEarthEcosystem ecosystem = hyper.HyperEcosystem;
        Assert.True(ecosystem.IsHyperEarth);
        Assert.Same(hyper.HyperTrees, ecosystem.Trees);
        Assert.Same(hyper.GiantFauna, ecosystem.Fauna);
        Assert.Equal(FloraQualityTier.LowSpec, ecosystem.LowSpecBudget.Tier);
        Assert.Equal(FloraQualityTier.High, ecosystem.HighBudget.Tier);
        Assert.True(ecosystem.LowSpecBudget.MaxTreesRendered < ecosystem.HighBudget.MaxTreesRendered);
        Assert.True(ecosystem.LowSpecBudget.BudgetCostPerFrame < ecosystem.HighBudget.BudgetCostPerFrame);
        Assert.Empty(hyper.Oases.Sites);
        Assert.False(hyper.Oases.IsDuneWorld);
    }

    [Fact]
    public void AllPlanetTypes_GenerateValidStrictSerializableStates()
    {
        Array types = Enum.GetValues(typeof(PlanetType));
        Assert.NotEmpty(types);
        foreach (PlanetType type in Enum.GetValues<PlanetType>())
        {
            for (int seed = 1; seed <= 2; seed++)
            {
                BiospherePlanet planet = BiosphereGenerator.Generate(
                    10UL + (ulong)seed,
                    (ulong)(100 * ((int)type + 1) + seed),
                    type,
                    season: FloraSeason.Summer);
                BiosphereState state = BiosphereState.FromPlanet(planet);
                string json = BiosphereState.ToJson(state);
                BiosphereState parsed = BiosphereState.FromJson(json);
                Assert.Equal(json, BiosphereState.ToJson(parsed));
                string clamped = BiosphereState.ToJson(state.Clamped());
                Assert.Equal(json, clamped);
                if (type == PlanetType.GasGiant || type is PlanetType.Ice or PlanetType.Rocky or PlanetType.Volcanic or PlanetType.Toxic)
                {
                    Assert.False(planet.Flora.IsVegetated, $"{type} не должен иметь леса по умолчанию.");
                }

                if (type is PlanetType.Oceanic or PlanetType.Jungle)
                {
                    Assert.True(planet.Flora.IsVegetated, $"{type} должен иметь леса по умолчанию.");
                }

                if (type != PlanetType.Desert)
                {
                    Assert.Empty(planet.Oases.Sites);
                }
            }
        }
    }

    [Fact]
    public void Seeds_AreDeterministic_AndSeparatedByDomainKeyPurposeIndex()
    {
        ulong root = BiosphereSeeds.Root(12345UL);
        Assert.Equal(root, BiosphereSeeds.Root(12345UL));
        Assert.NotEqual(root, BiosphereSeeds.Root(12346UL));
        Assert.Equal(BiosphereSeeds.PackPlanet(42UL, 3), BiosphereSeeds.PackPlanet(42UL, 3));
        Assert.NotEqual(BiosphereSeeds.PackPlanet(42UL, 3), BiosphereSeeds.PackPlanet(42UL, 4));
        Assert.NotEqual(BiosphereSeeds.PackPlanet(42UL, 3), BiosphereSeeds.PackPlanet(43UL, 3));

        ulong key = BiosphereSeeds.PackPlanet(42UL, 3);
        ulong baseline = BiosphereSeeds.For(root, BiosphereDomain.Flora, key, BiosphereSeeds.PurposeFloraPatches, 0);
        Assert.Equal(baseline, BiosphereSeeds.For(root, BiosphereDomain.Flora, key, BiosphereSeeds.PurposeFloraPatches, 0));
        Assert.NotEqual(baseline, BiosphereSeeds.For(root, BiosphereDomain.Flora, key, BiosphereSeeds.PurposeFloraPatches, 1));
        Assert.NotEqual(baseline, BiosphereSeeds.For(root, BiosphereDomain.Flora, key, BiosphereSeeds.PurposeFloraTrees, 0));
        Assert.NotEqual(baseline, BiosphereSeeds.For(root, BiosphereDomain.Oasis, key, BiosphereSeeds.PurposeFloraPatches, 0));
        Assert.NotEqual(baseline, BiosphereSeeds.For(root, BiosphereDomain.Flora, key + 1, BiosphereSeeds.PurposeFloraPatches, 0));
        Assert.NotEqual(baseline, BiosphereSeeds.For(BiosphereSeeds.Root(1), BiosphereDomain.Flora, key, BiosphereSeeds.PurposeFloraPatches, 0));
        Assert.InRange(BiosphereSeeds.BasisPoints(baseline), 0, 9999);
        Assert.Equal(BiosphereSeeds.BasisPoints(baseline), BiosphereSeeds.BasisPoints(BiosphereSeedsForAgain(root, key)));
        Assert.Equal(BiosphereSeeds.Mix(99UL), BiosphereSeeds.Mix(99UL));
        Assert.NotEqual(BiosphereSeeds.Mix(99UL), BiosphereSeeds.Mix(100UL));
    }

    [Fact]
    public void CoreBiosphereSources_DoNotUseForbiddenApis()
    {
        string? root = FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root), "Не найден корень репозитория (DarkSpace.sln).");
        string biosphereDir = Path.Combine(root!, "src", "Core", "Biosphere");
        string[] files = Directory.GetFiles(biosphereDir, "*.cs", SearchOption.AllDirectories);
        Assert.NotEmpty(files);
        Assert.True(files.Length >= 10, $"Файлов модуля: {files.Length}");

        string[] forbidden =
        {
            "DateTime.Now",
            "DateTime.UtcNow",
            "DateTimeOffset.Now",
            "DateTimeOffset.UtcNow",
            "DateTime",
            "System.Random",
            "new Random(",
            "Random.Shared",
            "Guid.NewGuid",
            "Guid",
            "GetHashCode",
            "Godot",
            "Console.WriteLine",
            "Thread.Sleep",
            "Stopwatch",
            "Environment.TickCount",
        };
        foreach (string file in files)
        {
            string text = File.ReadAllText(file);
            foreach (string token in forbidden)
            {
                Assert.DoesNotContain(token, text, StringComparison.Ordinal);
            }
        }
    }

    [Fact]
    public void CoreBiosphereSources_DoNotMentionPrivateTopics()
    {
        string? root = FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root), "Не найден корень репозитория (DarkSpace.sln).");
        string biosphereDir = Path.Combine(root!, "src", "Core", "Biosphere");
        string[] files = Directory.GetFiles(biosphereDir, "*.cs", SearchOption.AllDirectories);
        string[] forbiddenCaseInsensitive =
        {
            "1 апреля",
            "1 апр",
            "пасхал",
            "праздничн",
            "праздник",
            "holiday",
            "april fool",
        };
        foreach (string file in files)
        {
            string text = File.ReadAllText(file);
            foreach (string token in forbiddenCaseInsensitive)
            {
                Assert.DoesNotContain(token, text, StringComparison.OrdinalIgnoreCase);
            }
        }
    }

    [Fact]
    public void CatalogsAndEnums_CoverRequiredSurfaceFeatures()
    {
        foreach (FloraKind kind in new[]
                 {
                     FloraKind.Conifer, FloraKind.Broadleaf, FloraKind.Palm, FloraKind.GiantFern,
                     FloraKind.Fungal, FloraKind.Flowering, FloraKind.Shrub, FloraKind.Grass,
                 })
        {
            Assert.NotEmpty(FloraCatalog.ForKind(kind));
        }

        Assert.NotEmpty(HyperTreeCatalog.All);
        Assert.NotEmpty(GiantFaunaCatalog.All);
        Assert.Equal(6, Enum.GetValues<FloraPatchKind>().Length);
        Assert.Equal(4, Enum.GetValues<FloraLodLevel>().Length);
        Assert.Equal(4, Enum.GetValues<FloraSeason>().Length);
        Assert.Equal(3, Enum.GetValues<FloraQualityTier>().Length);
        Assert.Contains(OasisKind.Natural, Enum.GetValues<OasisKind>());
        Assert.Contains(OasisKind.Domed, Enum.GetValues<OasisKind>());
        Assert.NotNull(FloraBudgetCatalog.GetForDevice(true));
        Assert.NotNull(FloraBudgetCatalog.GetForDevice(false));
        Assert.NotNull(HyperEarthBudgetCatalog.GetForDevice(true));
        Assert.NotNull(HyperEarthBudgetCatalog.GetForDevice(false));

        BiospherePlanet dune = BiosphereGenerator.Generate(
            1,
            2,
            PlanetType.Desert,
            AtmosphereBiome.Temperate,
            BiosphereTestKit.HumidDune(0.02),
            oasisConfig: new OasisConfig { DomedChanceScale01 = 2.0, NaturalChanceScale01 = 2.0 });
        Assert.True(dune.Oases.IsDuneWorld);
        Assert.NotNull(dune.MassProfile);
        Assert.NotNull(dune.Flora.Climate);
        Assert.NotNull(dune.HyperRules);
        Assert.NotNull(dune.HyperTrees);
        Assert.NotNull(dune.GiantFauna);
    }

    private static ulong BiosphereSeedsForAgain(ulong root, ulong key)
    {
        _ = root;
        return BiosphereSeeds.For(BiosphereSeeds.Root(12345UL), BiosphereDomain.Flora, key, BiosphereSeeds.PurposeFloraPatches, 0);
    }

    private static string? FindRepoRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "DarkSpace.sln")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        return null;
    }
}
