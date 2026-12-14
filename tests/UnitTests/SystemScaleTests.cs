using DarkSpace.Core.Data;
using DarkSpace.Core.Generation;
using DarkSpace.Core.Systems.Orbital;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты масштаба системы V2: модель использует реалистичные AU-радиусы, μ из массы звезды,
/// плотности/массы планет и кеплерову орбиту станции.
/// </summary>
public sealed class SystemScaleTests
{
    private static readonly SpectralClass[] CompactObjects = { SpectralClass.NeutronStar, SpectralClass.BlackHole };

    [Fact]
    public void StarIsLargerThanEveryPlanet_ExceptCompactObjects()
    {
        foreach (SpectralClass star in Enum.GetValues<SpectralClass>())
        {
            if (CompactObjects.Contains(star))
            {
                continue;
            }

            double starRadius = ScaleModelV2.StarRadius(star);
            foreach (PlanetType type in Enum.GetValues<PlanetType>())
            {
                Assert.True(starRadius > ScaleModelV2.PlanetRadiusAu(type),
                    $"Звезда ({star}, r={starRadius}) должна быть больше планеты ({type}).");
            }
        }
    }

    [Fact]
    public void StarIsLargerThanLargestPlanet_ByRealisticRatio()
    {
        // Красный карлик M (0.35 R☉ ≈ 243 500 км) больше Юпитера (71 492 км) в ~3.4 раза — как в реальности.
        double smallestStar = Enum.GetValues<SpectralClass>()
            .Where(s => !CompactObjects.Contains(s))
            .Min(ScaleModelV2.StarRadius);
        double largestPlanet = Enum.GetValues<PlanetType>().Max(ScaleModelV2.PlanetRadiusAu);
        Assert.True(smallestStar >= largestPlanet * 3.0,
            $"Соотношение звезда/планета слишком мало ({smallestStar} vs {largestPlanet}).");
        V2TestKit.Close(3.405, smallestStar / largestPlanet, 0.01);
    }

    [Fact]
    public void PlanetOrbits_AreManyPlanetRadii()
    {
        StarSystemData system = StarSystemGenerator.GenerateSystem(GalaxyGenerator.GenerateGalaxy(7, 0), 0);
        var model = new StarSystemModel(system);

        for (int i = 0; i < model.BodyCount; i++)
        {
            double orbitRadius = model.Body(i).Orbit.SemiMajorAxis;
            Assert.True(orbitRadius > model.Body(i).Radius * 20.0,
                $"Орбита планеты {i} ({orbitRadius:E3}) должна быть много больше её радиуса ({model.Body(i).Radius:E3}).");
            Assert.True(orbitRadius >= ScaleModelV2.MinOrbitAu(system.Star) - 1e-9);
            Assert.True(orbitRadius <= ScaleModelV2.MaxOrbit + 1e-9);
        }
    }

    [Fact]
    public void Model_UsesScaleModelV2ForStarPlanetsAndStation()
    {
        StarSystemData system = StarSystemGenerator.GenerateSystem(GalaxyGenerator.GenerateGalaxy(9, 0), 0);
        var model = new StarSystemModel(system);

        Assert.Equal(ScaleModelV2.StarRadius(system.Star), model.StarRadius);
        Assert.Equal(ScaleModelV2.StarMu(system.Star), model.Mu);
        Assert.Equal(ScaleModelV2.StarMassSolar(system.Star), model.StarMassSolar);
        for (int i = 0; i < model.BodyCount; i++)
        {
            SystemBody body = model.Body(i);
            Assert.Equal(ScaleModelV2.PlanetRadiusAu(body.Planet.Type), body.Radius);
            Assert.Equal(ScaleModelV2.PlanetMu(body.Planet.Type), body.Mu);
            Assert.Equal(ScaleModelV2.PlanetMassSolar(body.Planet.Type), body.MassSolar);
            V2TestKit.Close(model.BodySurfaceGravityG(i), body.Planet.Gravity, 0.005,
                "PlanetData.Gravity должен следовать из μ/R²");
        }

        if (model.Station is { } station)
        {
            V2TestKit.Close(station.HostMu, model.BodyMu(station.HostBodyIndex), 1e-18);
            V2TestKit.Close(ScaleModelV2.StationRadiusAu, model.StationRadius, 1e-18);
            V2TestKit.Close(ScaleModelV2.StationDockRadiusAu, model.StationDockRadius, 1e-18);
        }
    }

    [Fact]
    public void DockRadius_IsSurfacePlusHullClearance_AndApproachRadiusIs40R()
    {
        StarSystemData system = StarSystemGenerator.GenerateSystem(GalaxyGenerator.GenerateGalaxy(11, 0), 0);
        var model = new StarSystemModel(system);
        for (int i = 0; i < model.BodyCount; i++)
        {
            V2TestKit.Close(model.BodyRadius(i) + ScaleModelV2.HullClearanceAu, model.DockRadius(i), 1e-18);
            V2TestKit.Close(model.BodyRadius(i) + ScaleModelV2.HullClearanceAu, model.ContactRadius(i), 1e-18);
            V2TestKit.Close(40.0 * model.BodyRadius(i), model.LandingApproachRadius(i), 1e-18);
        }
    }

    [Fact]
    public void RealisticProportions_V2_InvariantsHold()
    {
        // G-звезда на 1 AU: угловой радиус 0.266° (диаметр 0.53°), Земля на 0.45–0.61 AU.
        V2TestKit.Close(0.532906, 2.0 * Math.Atan(ScaleModelV2.StarRadius(SpectralClass.G) / 1.0) * 180.0 / Math.PI, 0.001);
        foreach (SpectralClass star in Enum.GetValues<SpectralClass>())
        {
            double inner = ScaleModelV2.MinOrbitAu(star);
            Assert.True(inner >= 10.0 * ScaleModelV2.StarRadius(star) - 1e-12);
            Assert.True(inner >= 0.009);
        }

        foreach (PlanetType type in Enum.GetValues<PlanetType>())
        {
            Assert.True(ScaleModelV2.StationRadiusAu < ScaleModelV2.PlanetRadiusAu(type),
                "Станция (2 км) должна быть меньше любой планеты.");
        }
    }

    [Fact]
    public void StationOrbit_IsKeplerAroundHostPlanet()
    {
        var system = new StarSystemData(
            0,
            0,
            "StationTest",
            SpectralClass.G,
            1,
            false,
            true,
            EconomyType.Industrial,
            FactionType.EmpireOfDawn,
            0.0,
            0.0,
            0.0,
            777UL);
        var model = new StarSystemModel(system);
        Assert.NotNull(model.Station);
        StationData station = model.Station!;
        SystemBody host = model.Body(0);

        double hill = model.HillRadius(0);
        Assert.InRange(station.OrbitRadius, 1.25 * host.Radius - 1e-15, 0.5 * hill + 1e-15);
        V2TestKit.Close(station.HostMu, host.Mu, 1e-18);

        // T = 2π√(a³/μ_host) — не кинематическая скорость.
        double expectedPeriod = 2.0 * Math.PI * Math.Sqrt(Math.Pow(station.OrbitRadius, 3) / host.Mu);
        V2TestKit.Relative(expectedPeriod, station.PeriodSeconds, 1e-12);
        // Для близких к звезде планет 0.5·R_Hill ограничивает орбиту станции, поэтому фактический
        // период может быть меньше целевых 100–180 с (но всегда следует из T = 2π√(a³/μ_host)).
        Assert.InRange(station.PeriodSeconds, 20.0, 185.0);

        // Кеплеров период: T²/a³ = 4π²/μ_host.
        double ratio = station.PeriodSeconds * station.PeriodSeconds / Math.Pow(station.OrbitRadius, 3);
        V2TestKit.Relative(4.0 * Math.PI * Math.PI / host.Mu, ratio, 1e-12);

        // Относительная скорость станции на орбите вокруг хозяина — круговая √(μ_host/a).
        double expectedSpeed = Math.Sqrt(host.Mu / station.OrbitRadius);
        Vector3D relativeStationVelocity = model.StationVelocity(0.0) - model.BodyVelocity(station.HostBodyIndex, 0.0);
        V2TestKit.Relative(expectedSpeed, relativeStationVelocity.Length, 1e-3);
        Assert.True(model.LocalFrameRadius(0) > station.OrbitRadius);
        Assert.InRange(model.LocalFrameRadius(0), 2.5 * station.OrbitRadius - 1e-15, 2.5 * station.OrbitRadius + 1e-15);
    }

    [Fact]
    public void StationlessSystem_HasNoStation_AndLocalFrameIsEightRadii()
    {
        StarSystemModel model = V2TestKit.Model(SpectralClass.G, 2, hasStation: false, seed: 555UL);
        Assert.Null(model.Station);
        Assert.False(model.HasStation);
        Assert.Equal(Vector3D.Zero, model.StationPosition(0.0));
        Assert.Equal(Vector3D.Zero, model.StationVelocity(0.0));
        V2TestKit.Close(8.0 * model.BodyRadius(0), model.LocalFrameRadius(0), 1e-18);
    }

    [Fact]
    public void Model_IsDeterministic()
    {
        StarSystemData system = StarSystemGenerator.GenerateSystem(GalaxyGenerator.GenerateGalaxy(9, 0), 0);
        var first = new StarSystemModel(system);
        var second = new StarSystemModel(system);
        Assert.Equal(first.Mu, second.Mu);
        Assert.Equal(first.StarRadius, second.StarRadius);
        for (int i = 0; i < first.BodyCount; i++)
        {
            Assert.Equal(first.Body(i).Orbit, second.Body(i).Orbit);
            Assert.Equal(first.Body(i).Radius, second.Body(i).Radius);
            Assert.Equal(first.Body(i).Mu, second.Body(i).Mu);
        }

        Assert.Equal(first.Station, second.Station);
    }
}
