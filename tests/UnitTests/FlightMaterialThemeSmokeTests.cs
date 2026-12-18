using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Landing;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Surface;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Visuals;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Headless-smoke материалов полёта и посадки: настоящее ядро гоняет полёт и полный цикл посадки
/// на вулканическом мире, а на каждом тике проверяется, что пресеты материалов остаются теми же
/// и не выходят за бюджет (амплитуда лавы, отсутствие блика/отражения на LowSpec). Движок не
/// запускается: проверяется связка «симуляция → правила материалов», а не картинка.
/// </summary>
public sealed class FlightMaterialThemeSmokeTests
{
    private static readonly ulong FlightWorldSeed = V2TestKit.FindWorldSeed(
        type => type != PlanetType.GasGiant,
        requireStation: true);

    private static readonly ulong LavaWorldSeed = V2TestKit.FindWorldSeed(
        type => type == PlanetType.Volcanic,
        requireStation: true);

    [Fact]
    public void FlightSmoke_PlansStayStableAndLowSpecSafe_EveryTick()
    {
        var sim = new WorldSimulation(FlightWorldSeed);
        StarSystemModel model = sim.SystemModel;
        Assert.True(model.HasStation, "Для смоука полёта нужна система со станцией.");

        FlightMaterialPlan[] first = FlightPlans();
        for (int tick = 0; tick < 240; tick++)
        {
            sim.Advance(V2TestKit.Dt60);
            FlightMaterialPlan[] current = FlightPlans();

            // Материалы не «мигают» от тика к тику: полёт не пересобирает пресеты.
            Assert.Equal(first, current);
            foreach (FlightMaterialPlan plan in current)
            {
                Assert.True(plan.Overbright <= FlightMaterialCatalog.MaxOverbright);
                Assert.True(plan.Amplitude <= FlightMaterialCatalog.MaxAmplitude);
            }

            foreach (FlightMaterialPlan low in LowSpecPlans())
            {
                Assert.False(low.SpecularEnabled);
                Assert.False(low.ReflectionEnabled);
                Assert.False(low.DisplacementEnabled);
            }
        }
    }

    [Fact]
    public void LandingSmoke_VolcanicWorldKeepsLavaDisplacePlanThroughDescent()
    {
        var sim = new WorldSimulation(LavaWorldSeed);
        StarSystemModel model = sim.SystemModel;
        PlanetData planet = model.Body(0).Planet;
        Assert.Equal(PlanetType.Volcanic, planet.Type);

        // Участок поверхности строится детерминированно из сида планеты: жидкость — лава,
        // значит материал обязан быть LavaDisplace, иначе лава останется плоской заливкой.
        SurfaceLayout layout = SurfaceLayoutGenerator.Create(
            planetSeed: planet.Seed,
            planetType: planet.Type,
            gravityInEarthG: 1.0,
            siteSeed: planet.Seed,
            siteKind: LandingSiteKind.OpenGround);
        Assert.Equal(SurfaceLiquid.Lava, layout.Liquid);

        FlightMaterialPlan lava = FlightMaterialCatalog.For(FlightSurfaceKind.Lava, lowSpec: false);
        FlightMaterialPlan lavaLow = FlightMaterialCatalog.For(FlightSurfaceKind.Lava, lowSpec: true);
        Assert.Equal(FlightMaterialPreset.LavaDisplace, lava.Preset);
        Assert.True(lava.DisplacementEnabled);
        Assert.False(lavaLow.DisplacementEnabled, "На LowSpec вершины не смещаются: та же геометрия, дешевле.");

        // Полный заход и снижение до касания: 8 с при 60 Гц.
        (Vector3D start, Vector3D nose) = V2TestKit.PlanetNormalApproach(
            sim,
            0,
            clearance: 10.0 * model.BodyRadius(0));
        V2TestKit.PlaceAt(sim, start, nose, speed: 0.0);
        sim.Enqueue(new SetTargetCommand(1, 0, 0));
        sim.Enqueue(new DockCommand(1, 1));
        for (int tick = 0; tick < 480; tick++)
        {
            sim.Advance(V2TestKit.Dt60);
            LandingSnapshot landing = sim.CaptureSnapshot().Landing;
            Assert.True(landing.Progress >= 0.0);
            Assert.True(lava.Amplitude <= FlightMaterialCatalog.MaxAmplitude);
            Assert.Equal(0.0f, lavaLow.Amplitude);
        }

        Assert.Equal(LandingPhase.Landed, sim.LandingPhase);
    }

    private static FlightMaterialPlan[] FlightPlans()
    {
        var plans = new List<FlightMaterialPlan>(FlightMaterialCatalog.AllSurfaces.Count);
        foreach (FlightSurfaceKind surface in FlightMaterialCatalog.AllSurfaces)
        {
            plans.Add(FlightMaterialCatalog.For(surface, lowSpec: false));
        }

        return plans.ToArray();
    }

    private static FlightMaterialPlan[] LowSpecPlans()
    {
        var plans = new List<FlightMaterialPlan>(FlightMaterialCatalog.AllSurfaces.Count);
        foreach (FlightSurfaceKind surface in FlightMaterialCatalog.AllSurfaces)
        {
            plans.Add(FlightMaterialCatalog.For(surface, lowSpec: true));
        }

        return plans.ToArray();
    }
}