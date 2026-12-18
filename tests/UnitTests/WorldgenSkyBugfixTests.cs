using System;
using DarkSpace.Core.Attractors;
using DarkSpace.Core.Data;
using DarkSpace.Core.Generation;
using DarkSpace.Core.MapUx;
using DarkSpace.Core.SkyEvents;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Регрессии багов волны «генерация мира / небо / Аттракторы»: физический минимум температуры
/// планеты, счётчик очищенных Аттракторов и предел окна планировщика событий неба.
/// </summary>
public sealed class WorldgenSkyBugfixTests
{
    private const ulong TemperatureWorldSeed = 0x5EED2026UL;

    // До фикса: galaxy 13 / system 12 / planet 0 (Ice) давала −295,8 °C — ниже абсолютного нуля.
    private const int TemperatureOffenderGalaxy = 13;
    private const int TemperatureOffenderSystem = 12;

    [Fact]
    public void PlanetGenerator_ClampsSurfaceTemperatureAboveAbsoluteZero()
    {
        GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(TemperatureWorldSeed, TemperatureOffenderGalaxy);
        StarSystemData system = StarSystemGenerator.GenerateSystem(galaxy, TemperatureOffenderSystem);
        PlanetData offender = PlanetGenerator.GeneratePlanet(system, 0);

        Assert.Equal(PlanetType.Ice, offender.Type);
        Assert.True(
            offender.TemperatureCelsius >= PlanetGenerator.AbsoluteZeroCelsius,
            $"Температура {offender.TemperatureCelsius} °C ниже абсолютного нуля.");
        Assert.Equal(PlanetGenerator.AbsoluteZeroCelsius, offender.TemperatureCelsius, 6);
    }

    [Fact]
    public void PlanetGenerator_NeverGeneratesTemperatureBelowAbsoluteZero()
    {
        // Диапазон галактик включает ту, где исторически встречалась невозможная температура.
        for (int galaxyIndex = TemperatureOffenderGalaxy - 1; galaxyIndex <= TemperatureOffenderGalaxy + 3; galaxyIndex++)
        {
            GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(TemperatureWorldSeed, galaxyIndex);
            for (int systemIndex = 0; systemIndex < galaxy.StarCount; systemIndex++)
            {
                StarSystemData system = StarSystemGenerator.GenerateSystem(galaxy, systemIndex);
                for (int planetIndex = 0; planetIndex < system.PlanetCount; planetIndex++)
                {
                    PlanetData planet = PlanetGenerator.GeneratePlanet(system, planetIndex);
                    Assert.True(
                        planet.TemperatureCelsius >= PlanetGenerator.AbsoluteZeroCelsius,
                        $"g={galaxyIndex} s={systemIndex} p={planetIndex} ({planet.Type}): {planet.TemperatureCelsius} °C.");
                }
            }
        }
    }

    [Fact]
    public void SubmitRun_CountsClearedAttractorsNotEveryRun()
    {
        var state = new AttractorSaveState { WorldSeed = 0x51EEUL };
        state.SetArchitectProgress(new ArchitectProgress
        {
            DevelopmentLevel = ArchitectProgress.MaxLevel,
            HasArchitectLicense = true,
            ResearchPoints = 100_000,
        });

        AttractorRunSubmitResult firstClear = state.SubmitRun(new AttractorRunResult
        {
            SignedIndex = -100,
            ElapsedSeconds = 90.0,
            Deaths = 0,
            DepthReached = -100,
            IsCompleted = true,
        });
        Assert.True(firstClear.Outcome.Accepted);
        Assert.True(firstClear.NewBestNoDeath);
        Assert.Equal(1, state.ClearedAttractors);

        // Заход со смертями тот же Аттрактор не «очищает» повторно.
        AttractorRunSubmitResult deathRun = state.SubmitRun(new AttractorRunResult
        {
            SignedIndex = -100,
            ElapsedSeconds = 120.0,
            Deaths = 2,
            DepthReached = -99,
            IsCompleted = true,
        });
        Assert.True(deathRun.Outcome.Accepted);
        Assert.False(deathRun.NewBestNoDeath);
        Assert.Equal(1, state.ClearedAttractors);

        // Повторный чистый заход того же Аттрактора — тоже не новый очищенный Аттрактор.
        AttractorRunSubmitResult repeatClear = state.SubmitRun(new AttractorRunResult
        {
            SignedIndex = -100,
            ElapsedSeconds = 80.0,
            Deaths = 0,
            DepthReached = -100,
            IsCompleted = true,
        });
        Assert.True(repeatClear.NewBestNoDeath);
        Assert.Equal(1, state.ClearedAttractors);
        Assert.Equal(3, repeatClear.Record!.Attempts);

        // Новый Аттрактор без смертей увеличивает счётчик ровно на единицу.
        state.SubmitRun(new AttractorRunResult
        {
            SignedIndex = -50,
            ElapsedSeconds = 70.0,
            Deaths = 0,
            DepthReached = -50,
            IsCompleted = true,
        });
        Assert.Equal(2, state.ClearedAttractors);
    }

    [Fact]
    public void PlanConfig_RejectsWindowLongerThanPlannerLimit()
    {
        // До фикса такая конфигурация проходила Validate и роняла директор на первом шаге.
        var tooLong = new SkyEventPlanConfig
        {
            SlotSeconds = 20.0,
            WindowSeconds = SkyEventPlanConfig.MaxWindowSeconds + 20.0,
        };
        Assert.Throws<ArgumentOutOfRangeException>(tooLong.Validate);

        var atLimit = new SkyEventPlanConfig
        {
            SlotSeconds = 20.0,
            WindowSeconds = SkyEventPlanConfig.MaxWindowSeconds,
        };
        atLimit.Validate();

        var director = new SkyEventDirector(Context(), atLimit, simTime: 0.0);
        SkyEventStepResult step = director.Step(0.0);
        Assert.True(director.Plan.Count > 0);
        Assert.Equal(0.0, step.SimTime);
        Assert.Equal(0.0, director.Clock);

        Assert.Throws<ArgumentOutOfRangeException>(() => director.Step(double.NaN));
    }

    [Fact]
    public void AttractorCard_ToleratesNodeWithoutAnomalies()
    {
        // Публичный узел можно собрать без аномалий (битые/будущие данные): карточка не должна
        // падать на node.Anomalies[0], а обязана показать пустые секции.
        var node = new AttractorNode(
            AttractorIndex.FromSigned(-7),
            "Тестовый Аттрактор",
            "Лор.",
            AttractorHyperclusterKind.Funnel,
            3,
            AttractorDangerBand.Perilous,
            Array.Empty<AttractorAnomalyKind>(),
            X: 0.0,
            Y: 0.0,
            Z: 0.0,
            Sector: "A-07",
            ColorHex: "#102030",
            AccentHex: "#405060",
            ArmCount: 2,
            VortexStrength: 0.5,
            RiftSeverity: 0.2,
            Seed: 0x1234UL,
            MinArchitectLevel: 1);

        var state = new AttractorSaveState { WorldSeed = 0x51EEUL };
        MapUxCard card = AttractorCardBuilder.Build(node, state);

        Assert.Equal(node.Name, card.Title);
        Assert.Contains(card.Sections, static section => section.Title == "АНОМАЛИИ" && section.Lines.Count > 0);
        Assert.Contains(card.Sections, static section => section.Title == "НАГРАДЫ" && section.Lines.Count > 0);
    }

    private static SkyEventPlanetContext Context() => new()
    {
        WorldSeed = 0x5B1E7AUL,
        GalaxyIndex = 0,
        SystemIndex = 3,
        BodyIndex = 1,
        PlanetSeed = 0x9E3779B9UL,
        PlanetType = PlanetType.Ice,
        StarClass = SpectralClass.G,
        Site = SkyEventSite.Ground,
        Daylight01 = 0.2,
        HasStation = true,
        HasAsteroidBelt = true,
        HasSurfaceLiquid = true,
        GravityG = 1.0,
    };
}