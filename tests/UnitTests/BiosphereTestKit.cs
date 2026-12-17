using System;
using DarkSpace.Core.Atmosphere;
using DarkSpace.Core.Biosphere;
using DarkSpace.Core.Data;

namespace DarkSpace.Tests.Unit;

/// <summary>Общие хелперы unit-тестов биосферы (флора, гиперземли, оазисы).</summary>
internal static class BiosphereTestKit
{
    /// <summary>Землеподобная колонка с заданными типом планеты, температурой, давлением и составом.</summary>
    public static AtmosphereEnvironment Earthlike(
        PlanetType planetType = PlanetType.Desert,
        double temperatureK = 288.15,
        double pressureKPa = 101.325,
        AtmosphereComposition? composition = null,
        double gravityMps2 = 9.80665)
    {
        AtmosphereColumn baseColumn = AtmospherePresets.Get(AtmospherePresetKind.Earthlike).ToColumn();
        AtmosphereColumn column = baseColumn with
        {
            Composition = composition ?? baseColumn.Composition,
            SurfaceTemperatureK = temperatureK,
            SurfacePressureKPa = pressureKPa,
            SurfaceGravityMps2 = gravityMps2,
        };
        return AtmosphereCompositionAnalyzer.Analyze(column, planetType, AtmospherePresetKind.Custom, AtmosphereBiome.Temperate);
    }

    /// <summary>Анализ стандартного пресета для заданного типа планеты.</summary>
    public static AtmosphereEnvironment Preset(
        AtmospherePresetKind kind,
        PlanetType planetType,
        AtmosphereBiome biome = AtmosphereBiome.Auto)
        => AtmosphereCompositionAnalyzer.Analyze(AtmospherePresets.Get(kind).ToColumn(), planetType, kind, biome);

    /// <summary>Влажная землеподобная колонка для дюнной планеты.</summary>
    public static AtmosphereEnvironment HumidDune(double h2oFraction = 0.012, double temperatureK = 293.15, double pressureKPa = 101.325)
    {
        AtmosphereComposition composition = AtmosphereComposition.FromParts(
            (AtmosphereSpecies.N2, Math.Max(0.01, 0.78 - h2oFraction)),
            (AtmosphereSpecies.O2, 0.21),
            (AtmosphereSpecies.H2O, Math.Max(0.0001, h2oFraction)));
        return Earthlike(PlanetType.Desert, temperatureK, pressureKPa, composition);
    }

    /// <summary>Землеподобный анализ без паров воды и с малым CO₂ (сухой контроль).</summary>
    public static AtmosphereEnvironment DryEarthlike(PlanetType planetType = PlanetType.Jungle, double temperatureK = 295.15)
    {
        AtmosphereComposition composition = AtmosphereComposition.FromParts(
            (AtmosphereSpecies.N2, 0.79),
            (AtmosphereSpecies.O2, 0.21));
        return Earthlike(planetType, temperatureK, 101.325, composition);
    }

    /// <summary>Гиперземельный профиль (радиус суперземли 7008 км) с заданной гравитацией и биомом.</summary>
    public static PlanetMassProfile HyperProfile(double gravityG = 1.9, PlanetType biome = PlanetType.Jungle)
        => HyperEarthClassifier.ClassifyPhysical(7008.0, gravityG, biome);

    /// <summary>Тестовая планета <see cref="PlanetData"/>.</summary>
    public static PlanetData Planet(
        PlanetType type = PlanetType.Jungle,
        double gravityG = 1.9,
        ulong seed = 424242UL)
        => new(
            "Тестовая",
            type,
            gravityG,
            "N2/O2",
            20.0,
            true,
            true,
            true,
            Array.Empty<string>(),
            "Тестовая планета.",
            seed);

    /// <summary>Находит первый сид, у которого в плане оазисов есть площадка указанного типа.</summary>
    public static OasisPlan FindOasisPlanWithKind(OasisKind kind, AtmosphereEnvironment? atmosphere = null, int maxSeeds = 200)
    {
        for (int seed = 1; seed <= maxSeeds; seed++)
        {
            OasisPlan plan = OasisGenerator.Generate(
                1000UL + (ulong)seed,
                (ulong)seed * 7919UL,
                PlanetType.Desert,
                AtmosphereBiome.Temperate,
                atmosphere ?? Earthlike(PlanetType.Desert));
            for (int i = 0; i < plan.Sites.Count; i++)
            {
                if (plan.Sites[i].Kind == kind)
                {
                    return plan;
                }
            }
        }

        throw new InvalidOperationException($"Не найден сид с оазисом типа {kind}.");
    }
}
