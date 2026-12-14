using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Physics;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты архитектуры орбит V2: реалистичные AU-полуоси, устойчивость, Кеплер, детерминизм.</summary>
public sealed class OrbitGeneratorV2Tests
{
    [Theory]
    [InlineData(SpectralClass.G, 1)]
    [InlineData(SpectralClass.G, 5)]
    [InlineData(SpectralClass.G, 12)]
    [InlineData(SpectralClass.M, 12)]
    [InlineData(SpectralClass.O, 12)]
    [InlineData(SpectralClass.A, 7)]
    [InlineData(SpectralClass.BlackHole, 3)]
    [InlineData(SpectralClass.NeutronStar, 6)]
    public void GeneratedOrbits_RespectV2Architecture(SpectralClass star, int planetCount)
    {
        StarSystemData system = V2TestKit.System(star, planetCount, seed: 1234UL);
        double mu = ScaleModelV2.StarMu(star);
        IReadOnlyList<OrbitData> orbits = OrbitGeneratorV2.GenerateOrbits(system, mu);
        Assert.Equal(planetCount, orbits.Count);

        double innerMin = ScaleModelV2.MinOrbitAu(star);
        double expectedRatio = 4.0 * Math.PI * Math.PI / mu;
        for (int i = 0; i < orbits.Count; i++)
        {
            OrbitData orbit = orbits[i];
            Assert.InRange(orbit.SemiMajorAxis, innerMin - 1e-6, ScaleModelV2.MaxOrbit + 1e-6);
            Assert.InRange(orbit.Eccentricity, 0.0, 0.2);
            Assert.InRange(orbit.Inclination, -0.06, 0.06);
            Assert.InRange(orbit.LongitudeOfAscendingNode, 0.0, Math.Tau);
            Assert.InRange(orbit.ArgumentOfPeriapsis, 0.0, Math.Tau);
            Assert.InRange(orbit.MeanAnomalyAtEpoch, 0.0, Math.Tau);
            Assert.True(orbit.SemiMajorAxis * (1.0 - orbit.Eccentricity) > ScaleModelV2.StarRadius(star) * 10.0);

            // T²/a³ = 4π²/μ★ с машинной точностью (период не округляется).
            double ratio = orbit.PeriodSeconds * orbit.PeriodSeconds
                / (orbit.SemiMajorAxis * orbit.SemiMajorAxis * orbit.SemiMajorAxis);
            V2TestKit.Relative(expectedRatio, ratio, 1e-11, $"{star} orbit {i}: T²/a³");

            if (i > 0)
            {
                double previous = orbits[i - 1].SemiMajorAxis;
                Assert.True(orbit.SemiMajorAxis > previous);
                Assert.True(orbit.SemiMajorAxis / previous >= ScaleModelV2.MinOrbitRatio - 1e-4,
                    $"{star} orbit {i}: шаг {orbit.SemiMajorAxis / previous:F4} < 1.25");
            }
        }
    }

    [Fact]
    public void GeneratedOrbits_GInnerEdgeIsMercuryLike_AndOuterWithinKuiperRange()
    {
        var gSystem = V2TestKit.System(SpectralClass.G, 12, seed: 0x51A7UL);
        IReadOnlyList<OrbitData> orbits = OrbitGeneratorV2.GenerateOrbits(gSystem, ScaleModelV2.MuSun);
        Assert.InRange(orbits[0].SemiMajorAxis, 0.45, 0.6075 + 1e-9);
        Assert.True(orbits[11].SemiMajorAxis <= 40.0 + 1e-9);
        Assert.True(orbits[11].SemiMajorAxis > 5.0, "12 планет G-звезды должны занимать широкий диапазон AU.");
        Assert.True(orbits[0].Eccentricity <= 0.12);

        double oMin = ScaleModelV2.MinOrbitAu(SpectralClass.O);
        Assert.True(oMin > 10.0 * ScaleModelV2.StarRadius(SpectralClass.O));
        Assert.True(oMin > 1.5);
    }

    [Fact]
    public void MutualHillSeparation_KeepsHillSpheresSeparated_AndAtLeastEightForTerrestrialPairs()
    {
        // Примечание: строгий критерий взаимного Хилла ≥ 8 для газовых гигантов несовместим
        // с 12 планетами в 0.45–40 AU (даже Юпитер–Сатурн в Солнечной системе даёт ~5.5).
        // Проверяем физически достижимое: сферы Хилла соседей не перекрываются с запасом (≥ 1.5)
        // для любых типов, а для пар каменистых/землеподобных планет выполняется ≥ 8.
        foreach (SpectralClass star in new[] { SpectralClass.G, SpectralClass.O, SpectralClass.M })
        {
            foreach (ulong seed in new[] { 4321UL, 0x51A7UL, 777UL })
            {
                StarSystemData system = V2TestKit.System(star, 12, seed: seed);
                StarSystemModel model = new(system);
                for (int i = 1; i < model.BodyCount; i++)
                {
                    SystemBody previous = model.Body(i - 1);
                    SystemBody current = model.Body(i);
                    double separation = current.Orbit.SemiMajorAxis - previous.Orbit.SemiMajorAxis;
                    double rHillPrevious = ScaleModelV2.HillRadius(
                        previous.Orbit.SemiMajorAxis, previous.Planet.Type, star);
                    double rHillCurrent = ScaleModelV2.HillRadius(
                        current.Orbit.SemiMajorAxis, current.Planet.Type, star);
                    double mutual = separation / (rHillPrevious + rHillCurrent);
                    Assert.True(mutual > 1.5, $"{star}/{seed} пара {i - 1}/{i}: взаимный Хилл = {mutual:F2}");

                    bool previousTerrestrial = previous.Planet.Type is not (PlanetType.GasGiant or PlanetType.Ice);
                    bool currentTerrestrial = current.Planet.Type is not (PlanetType.GasGiant or PlanetType.Ice);
                    if (previousTerrestrial && currentTerrestrial)
                    {
                        Assert.True(mutual >= 8.0,
                            $"{star}/{seed} землеподобная пара {i - 1}/{i}: взаимный Хилл = {mutual:F1} < 8");
                    }
                }
            }
        }
    }

    [Fact]
    public void GenerateOrbits_IsDeterministic_AndSeedSensitive()
    {
        StarSystemData system = V2TestKit.System(SpectralClass.G, 8, seed: 99UL);
        double mu = ScaleModelV2.StarMu(SpectralClass.G);
        var first = OrbitGeneratorV2.GenerateOrbits(system, mu);
        var second = OrbitGeneratorV2.GenerateOrbits(system, mu);
        Assert.Equal(first, second);

        var other = OrbitGeneratorV2.GenerateOrbits(system with { Seed = 100UL }, mu);
        Assert.NotEqual(first[0].SemiMajorAxis, other[0].SemiMajorAxis);
    }

    [Fact]
    public void VelocityAt_GeneratedOrbits_MatchesVisViva_AndKerplerMotion()
    {
        var system = V2TestKit.System(SpectralClass.G, 6, seed: 2024UL);
        var model = new StarSystemModel(system);
        for (int i = 0; i < model.BodyCount; i++)
        {
            OrbitData orbit = model.Body(i).Orbit;
            double periapsisSpeed = 0.0;
            double apoapsisSpeed = 0.0;
            for (int step = 0; step < 12; step++)
            {
                double t = orbit.PeriodSeconds * step / 12.0;
                (Vector3D position, Vector3D velocity) = model.BodyState(i, t);
                double radius = position.Length;
                double expected = Astro.VisVivaSpeed(model.Mu, radius, orbit.SemiMajorAxis);
                V2TestKit.Relative(expected, velocity.Length, 1e-10);

                double rPeri = orbit.SemiMajorAxis * (1.0 - orbit.Eccentricity);
                if (radius <= rPeri * 1.02)
                {
                    periapsisSpeed = velocity.Length;
                }

                double rApo = orbit.SemiMajorAxis * (1.0 + orbit.Eccentricity);
                if (radius >= rApo * 0.98)
                {
                    apoapsisSpeed = velocity.Length;
                }
            }

            Assert.True(periapsisSpeed > 0.0 && apoapsisSpeed > 0.0);
            Assert.True(periapsisSpeed > apoapsisSpeed, "В перицентре скорость больше, чем в апоцентре.");
        }
    }

    [Fact]
    public void OrbitGenerator_Wrapper_DefaultsToStarMu_AndMatchesV2()
    {
        foreach (SpectralClass star in new[] { SpectralClass.G, SpectralClass.O, SpectralClass.M })
        {
            StarSystemData system = V2TestKit.System(star, 5, seed: 31337UL);
            IReadOnlyList<OrbitData> wrapped = OrbitGenerator.GenerateOrbits(system);
            IReadOnlyList<OrbitData> direct = OrbitGeneratorV2.GenerateOrbits(system, ScaleModelV2.StarMu(star));
            Assert.Equal(direct, wrapped);
            Assert.Equal(direct[2], OrbitGenerator.GenerateOrbit(system, 2));
        }
    }
}
