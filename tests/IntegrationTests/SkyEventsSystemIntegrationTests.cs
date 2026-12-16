using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Generation;
using DarkSpace.Core.SkyEvents;
using DarkSpace.Core.Systems.Orbital;
using Xunit;

namespace DarkSpace.Tests.Integration;

/// <summary>
/// Интеграционный тест событий неба на реальных системах: контекст берётся из генерации
/// (галактика → система → планета), расписание детерминировано, совместимо с биомом/условиями
/// и не зависит от порядка обхода систем.
/// </summary>
public sealed class SkyEventsSystemIntegrationTests
{
    private const ulong WorldSeed = 0x0B17A1UL; // "ORBITA"

    [Fact]
    public void RealPlanets_ProduceDeterministicCompatibleSchedules()
    {
        GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(WorldSeed, 0);
        int sample = Math.Min(galaxy.StarCount, 6);
        var kinds = new HashSet<SkyEventKind>();
        int totalEvents = 0;

        var firstPass = new List<string>();
        for (int s = 0; s < sample; s++)
        {
            StarSystemData system = StarSystemGenerator.GenerateSystem(galaxy, s);
            var model = new StarSystemModel(system);
            for (int p = 0; p < model.BodyCount; p++)
            {
                PlanetData planet = model.Body(p).Planet;
                SkyEventPlanetContext ground = SkyEventPlanetContext.Ground(
                    WorldSeed,
                    system.GalaxyIndex,
                    system.Index,
                    p,
                    planet,
                    system.Star,
                    daylight01: 0.15,
                    hasStation: system.HasStation,
                    hasAsteroidBelt: system.HasAsteroidBelt,
                    hasSurfaceLiquid: planet.Type is PlanetType.Oceanic or PlanetType.Jungle,
                    gravityG: Math.Max(0.05, planet.Gravity));

                SkyEventPlan first = SkyEventPlanner.Plan(ground, new SkyEventWindow(0.0, 4800.0));
                SkyEventPlan second = SkyEventPlanner.Plan(ground, new SkyEventWindow(0.0, 4800.0));

                Assert.Equal(first.Count, second.Count);
                for (int i = 0; i < first.Count; i++)
                {
                    Assert.Equal(first.Events[i].Id, second.Events[i].Id);
                    Assert.Equal(first.Events[i].StartSeconds, second.Events[i].StartSeconds);
                    SkyEventDefinition definition = SkyEventCatalog.ById(first.Events[i].TypeId)!;
                    Assert.True(SkyEventPlanner.IsCompatible(definition, ground));
                    Assert.NotEqual(SkyEventSite.None, definition.Sites & ground.Site);
                    Assert.NotEqual(SkyBiomeMask.None, definition.Biomes & ground.Biome);
                    kinds.Add(first.Events[i].Kind);
                }

                totalEvents += first.Count;
                firstPass.Add($"{system.Index}:{p}:{first.Count}:{ground.Signature}");

                // Орбитальная полоса у той же планеты: наземных явлений быть не должно.
                SkyEventPlanetContext orbit = SkyEventPlanetContext.Orbit(
                    WorldSeed,
                    system.GalaxyIndex,
                    system.Index,
                    p,
                    planet,
                    system.Star,
                    system.HasStation,
                    system.HasAsteroidBelt,
                    Math.Max(0.05, planet.Gravity));
                SkyEventPlan orbitPlan = SkyEventPlanner.Plan(orbit, new SkyEventWindow(0.0, 4800.0));
                Assert.DoesNotContain(orbitPlan.Events, static e => e.Kind == SkyEventKind.DustStorm);
                Assert.DoesNotContain(orbitPlan.Events, static e => e.Kind == SkyEventKind.AcidStorm);
                Assert.DoesNotContain(orbitPlan.Events, static e => e.Kind == SkyEventKind.Aurora);
            }
        }

        Assert.True(totalEvents > 10, $"На выборке систем событий слишком мало: {totalEvents}.");
        Assert.True(kinds.Count >= 5, $"Слишком однообразное небо: {kinds.Count} типов.");

        // Второй проход по тем же системам — то же расписание (нет скрытого состояния).
        var secondPass = new List<string>();
        for (int s = 0; s < sample; s++)
        {
            StarSystemData system = StarSystemGenerator.GenerateSystem(galaxy, s);
            var model = new StarSystemModel(system);
            for (int p = 0; p < model.BodyCount; p++)
            {
                PlanetData planet = model.Body(p).Planet;
                SkyEventPlanetContext ground = SkyEventPlanetContext.Ground(
                    WorldSeed,
                    system.GalaxyIndex,
                    system.Index,
                    p,
                    planet,
                    system.Star,
                    daylight01: 0.15,
                    hasStation: system.HasStation,
                    hasAsteroidBelt: system.HasAsteroidBelt,
                    hasSurfaceLiquid: planet.Type is PlanetType.Oceanic or PlanetType.Jungle,
                    gravityG: Math.Max(0.05, planet.Gravity));
                SkyEventPlan plan = SkyEventPlanner.Plan(ground, new SkyEventWindow(0.0, 4800.0));
                secondPass.Add($"{system.Index}:{p}:{plan.Count}:{ground.Signature}");
            }
        }

        Assert.Equal(firstPass, secondPass);
    }

    [Fact]
    public void DirectorOnRealPlanet_SurvivesLongSession()
    {
        GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(WorldSeed, 1);
        StarSystemData system = StarSystemGenerator.GenerateSystem(galaxy, 0);
        var model = new StarSystemModel(system);
        PlanetData planet = model.Body(0).Planet;
        SkyEventPlanetContext context = SkyEventPlanetContext.Ground(
            WorldSeed,
            system.GalaxyIndex,
            system.Index,
            0,
            planet,
            system.Star,
            daylight01: 0.1,
            hasStation: system.HasStation,
            hasAsteroidBelt: system.HasAsteroidBelt,
            hasSurfaceLiquid: true,
            gravityG: Math.Max(0.05, planet.Gravity));

        var director = new SkyEventDirector(context, simTime: 0.0);
        var state = SkyEventState.Create(context);
        int started = 0;
        for (double t = 0.0; t <= 3600.0; t += 0.5)
        {
            SkyEventStepResult result = director.Step(t);
            foreach (SkyEventInstance item in result.Started)
            {
                started++;
                state.Record(item);
            }
        }

        Assert.True(started > 0, "За час на поверхности не началось ни одного события.");
        Assert.Equal(started, state.ObservedCount);
        string json = SkyEventState.ToJson(state);
        Assert.Equal(SkyEventStateLoadStatus.Ok, SkyEventState.TryLoad(json, out SkyEventState restored));
        Assert.Equal(state.ObservedCount, restored.ObservedCount);
    }
}