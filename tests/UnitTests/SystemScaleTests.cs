using DarkSpace.Core.Data;
using DarkSpace.Core.Generation;
using DarkSpace.Core.Systems.Orbital;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты масштаба системы: пропорции размеров и расстояний должны быть «реалистичными» —
/// звезда заметно крупнее планет, орбиты многократно превышают радиусы тел.
/// </summary>
public sealed class SystemScaleTests
{
    /// <summary>Компактные объекты, для которых «звезда крупнее планеты» не выполняется по физике.</summary>
    private static readonly SpectralClass[] CompactObjects = { SpectralClass.NeutronStar, SpectralClass.BlackHole };

    [Fact]
    public void StarIsLargerThanEveryPlanet()
    {
        foreach (SpectralClass star in Enum.GetValues<SpectralClass>())
        {
            if (CompactObjects.Contains(star))
            {
                continue; // У нейтронной звезды радиус физически меньше газового гиганта.
            }

            double starRadius = SystemScale.StarRadius(star);
            foreach (PlanetType type in Enum.GetValues<PlanetType>())
            {
                Assert.True(starRadius > SystemScale.PlanetRadius(type),
                    $"Звезда ({star}, r={starRadius}) должна быть больше планеты ({type}).");
            }
        }
    }

    [Fact]
    public void StarIsAtLeastTwiceLargestPlanet()
    {
        // Даже для самой маленькой «обычной» звезды и крупнейшей планеты — заметная разница.
        double smallestStar = Enum.GetValues<SpectralClass>()
            .Where(s => !CompactObjects.Contains(s))
            .Min(SystemScale.StarRadius);
        double largestPlanet = Enum.GetValues<PlanetType>().Max(SystemScale.PlanetRadius);
        Assert.True(smallestStar >= largestPlanet * 2.0,
            $"Соотношение звезда/планета слишком мало ({smallestStar} vs {largestPlanet}).");
    }

    [Fact]
    public void InnerOrbit_MuchLargerThanStarRadius()
    {
        foreach (SpectralClass star in Enum.GetValues<SpectralClass>())
        {
            Assert.True(SystemScale.InnerOrbit > SystemScale.StarRadius(star) * 1.5,
                $"Внутренняя орбита должна быть заметно дальше поверхности звезды ({star}).");
        }
    }

    [Fact]
    public void PlanetOrbits_GrowGeometrically()
    {
        for (int i = 1; i < 8; i++)
        {
            double prev = SystemScale.OrbitSemiMajorAxis(i - 1);
            double current = SystemScale.OrbitSemiMajorAxis(i);
            Assert.True(current > prev * 1.3, "Орбиты должны заметно расходиться (геометрический шаг).");
        }
    }

    [Fact]
    public void Orbit_IsManyPlanetRadii()
    {
        // Расстояние до планеты многократно превышает её радиус (как в реальной системе).
        StarSystemData system = StarSystemGenerator.GenerateSystem(GalaxyGenerator.GenerateGalaxy(7, 0), 0);
        var model = new StarSystemModel(system);

        for (int i = 0; i < model.BodyCount; i++)
        {
            double orbitRadius = model.Body(i).Orbit.SemiMajorAxis;
            Assert.True(orbitRadius > model.Body(i).Radius * 20.0,
                $"Орбита планеты {i} ({orbitRadius:0}) должна быть много больше её радиуса ({model.Body(i).Radius:0}).");
        }
    }

    [Fact]
    public void Model_UsesScaleForStarAndPlanets()
    {
        StarSystemData system = StarSystemGenerator.GenerateSystem(GalaxyGenerator.GenerateGalaxy(9, 0), 0);
        var model = new StarSystemModel(system);

        Assert.Equal(SystemScale.StarRadius(system.Star), model.StarRadius);
        Assert.Equal(SystemScale.GravitationalParameter(system.Star), model.Mu);
        for (int i = 0; i < model.BodyCount; i++)
        {
            Assert.Equal(SystemScale.PlanetRadius(model.Body(i).Planet.Type), model.Body(i).Radius);
        }
    }

    [Fact]
    public void DockRadius_IsSurfacePlusMargin()
    {
        StarSystemData system = StarSystemGenerator.GenerateSystem(GalaxyGenerator.GenerateGalaxy(11, 0), 0);
        var model = new StarSystemModel(system);
        Assert.Equal(model.Body(0).Radius + SystemScale.DockingMargin, model.DockRadius(0));
    }

    [Fact]
    public void RealisticProportions_VariantC_InvariantsHold()
    {
        foreach (SpectralClass star in Enum.GetValues<SpectralClass>())
        {
            if (CompactObjects.Contains(star))
            {
                continue;
            }

            Assert.True(SystemScale.StarRadius(star) <= 0.015 * SystemScale.InnerOrbit,
                $"Звезда {star} должна занимать не более 1.5% внутренней орбиты.");
        }

        foreach (PlanetType type in Enum.GetValues<PlanetType>())
        {
            Assert.True(SystemScale.PlanetRadius(type) <= 0.0015 * SystemScale.InnerOrbit,
                $"Планета {type} должна занимать не более 0.15% внутренней орбиты.");
            Assert.True(SystemScale.StationRadius < SystemScale.PlanetRadius(type),
                "Станция должна быть меньше любой планеты.");
        }

        double largestPlanet = Enum.GetValues<PlanetType>().Max(SystemScale.PlanetRadius);
        Assert.True(SystemScale.InnerOrbit >= 50.0 * largestPlanet);
        Assert.True(SystemScale.OrbitSemiMajorAxis(11) * 1.08 < SystemScale.MaxOrbit);

        for (int i = 1; i <= 11; i++)
        {
            Assert.True(SystemScale.OrbitSemiMajorAxis(i) > SystemScale.OrbitSemiMajorAxis(i - 1),
                "Большие полуоси орбит должны строго возрастать без плато на MaxOrbit.");
        }
    }

    [Fact]
    public void StationOrbitAndSpeed_FollowNewScale()
    {
        Assert.Equal(0.068, SystemScale.StationOrbitRadius(0.012), precision: 12);
        Assert.Equal(0.41, SystemScale.StationOrbitRadius(0.24), precision: 12);

        foreach (PlanetType type in Enum.GetValues<PlanetType>())
        {
            double radius = SystemScale.PlanetRadius(type);
            Assert.True(SystemScale.LocalFrameRadius(radius) > SystemScale.StationOrbitRadius(radius),
                "Зона локального фрейма должна включать орбиту станции.");
        }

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

        double expectedOrbit = SystemScale.StationOrbitRadius(model.Body(0).Radius);
        Assert.InRange(model.Station!.OrbitRadius, expectedOrbit - 1e-4, expectedOrbit + 1e-4);
        double speed = Math.Tau * model.Station.OrbitRadius / model.Station.PeriodSeconds;
        Assert.InRange(
            speed,
            SystemScale.StationOrbitSpeedMin - 1e-4,
            SystemScale.StationOrbitSpeedMax + 1e-4);
    }
}
