using DarkSpace.Core.Data;
using DarkSpace.Core.Generation;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Physics;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты генерации орбит V2, решателя Кеплера (Галлей) и скоростей VelocityAt.</summary>
public sealed class OrbitalMechanicsTests
{
    private static StarSystemData SampleSystem()
    {
        GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(0x0B170FFUL, 0);
        return StarSystemGenerator.GenerateSystem(galaxy, 0);
    }

    [Fact]
    public void GenerateOrbits_IsDeterministic()
    {
        StarSystemData system = SampleSystem();
        var a = OrbitGenerator.GenerateOrbits(system);
        var b = OrbitGenerator.GenerateOrbits(system);
        Assert.Equal(a, b);

        double mu = ScaleModelV2.StarMu(system.Star);
        Assert.Equal(OrbitGeneratorV2.GenerateOrbits(system, mu), a);
    }

    [Fact]
    public void GenerateOrbits_OnePerPlanet_SemiMajorAxisIncreasing()
    {
        StarSystemData system = SampleSystem();
        var orbits = OrbitGenerator.GenerateOrbits(system);

        Assert.Equal(system.PlanetCount, orbits.Count);
        for (int i = 1; i < orbits.Count; i++)
        {
            Assert.True(orbits[i].SemiMajorAxis > orbits[i - 1].SemiMajorAxis,
                "Большая полуось должна расти с индексом планеты.");
        }
    }

    [Fact]
    public void GenerateOrbits_EccentricityAndInclinationWithinV2Ranges()
    {
        StarSystemData system = SampleSystem();
        foreach (OrbitData orbit in OrbitGenerator.GenerateOrbits(system))
        {
            Assert.InRange(orbit.Eccentricity, 0.0, 0.2);
            Assert.InRange(orbit.Inclination, -0.06, 0.06);
            Assert.True(orbit.SemiMajorAxis >= ScaleModelV2.MinOrbitAu(system.Star) - 1e-9);
            Assert.True(orbit.SemiMajorAxis <= ScaleModelV2.MaxOrbit + 1e-9);
            Assert.True(orbit.PeriodSeconds > 0.0);
        }
    }

    [Fact]
    public void GenerateOrbit_OutOfRange_Throws()
    {
        StarSystemData system = SampleSystem();
        Assert.Throws<ArgumentOutOfRangeException>(() => OrbitGenerator.GenerateOrbit(system, system.PlanetCount));
        Assert.Throws<ArgumentOutOfRangeException>(() => OrbitGenerator.GenerateOrbit(system, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => OrbitGeneratorV2.GenerateOrbits(system, 0.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => OrbitGeneratorV2.GenerateOrbits(system, double.NaN));
        Assert.Throws<ArgumentNullException>(() => OrbitGeneratorV2.GenerateOrbits(null!, 1.0));
    }

    [Theory]
    [InlineData(0.4, 151.7893276880822, 0.016557647109660168)]
    [InlineData(1.0, 600.0, 0.010471975511965976)]
    [InlineData(5.2, 7114.694652618621, 0.004592265050378296)]
    [InlineData(30.0, 98590.0603509299, 0.0019119124031818254)]
    [InlineData(40.0, 151789.3276880822, 0.0016557647109660169)]
    public void KeplerTable_GStarPeriodsAndSpeeds(double semiMajorAxis, double expectedPeriod, double expectedCircularSpeed)
    {
        double mu = ScaleModelV2.MuSun;
        V2TestKit.Relative(expectedPeriod, Astro.OrbitalPeriod(mu, semiMajorAxis), 1e-12);
        V2TestKit.Relative(expectedCircularSpeed, Astro.CircularSpeed(mu, semiMajorAxis), 1e-12);
        V2TestKit.Close(151.7893276880822, Astro.OrbitalPeriod(mu, 0.4), 1e-6);
        V2TestKit.Close(600.0, Astro.OrbitalPeriod(mu, 1.0), 1e-9);
        V2TestKit.Close(7114.6946526, Astro.OrbitalPeriod(mu, 5.2), 1e-4);
        V2TestKit.Close(98590.06035, Astro.OrbitalPeriod(mu, 30.0), 1e-3);
    }

    [Fact]
    public void KeplersThirdLaw_PeriodSquaredOverCubeIsConstant()
    {
        double reference = 0.0;
        for (double a = 0.4; a <= 40.0; a += 1.2)
        {
            double period = OrbitGenerator.ComputePeriod(a);
            double ratio = period * period / (a * a * a);
            if (reference == 0.0)
            {
                reference = ratio;
            }

            V2TestKit.Relative(reference, ratio, 1e-12);
        }

        V2TestKit.Relative(4.0 * Math.PI * Math.PI / ScaleModelV2.MuSun, reference, 1e-12);
    }

    [Fact]
    public void ComputePeriod_InvalidAxisOrMu_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => OrbitGenerator.ComputePeriod(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => OrbitGenerator.ComputePeriod(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => OrbitGenerator.ComputePeriod(1.0, 0.0));
    }

    [Fact]
    public void SolveKepler_GoldenReference_E03_M1()
    {
        // Эталон: e=0.3, M=1.0 → E=1.28809131321184, r=0.916313709295495.
        const double e = 0.3;
        double E = OrbitalMechanics.SolveKepler(1.0, e);
        V2TestKit.Close(1.28809131321184, E, 1e-13, "E(e=0.3, M=1)");
        V2TestKit.Close(0.0, E - (e * Math.Sin(E)) - 1.0, 1e-14, "невязка уравнения Кеплера");

        // Безразмерная орбита a=1, μ=1 (n=1, T=2π), M0=1: в t=0 аномалия M=1.
        var orbit = new OrbitData(0, 1.0, e, 0.0, 0.0, 0.0, 1.0, 2.0 * Math.PI, 1UL);
        Vector3D position = OrbitalMechanics.PositionAt(orbit, 0.0);
        Vector3D velocity = OrbitalMechanics.VelocityAt(orbit, 0.0);
        V2TestKit.Close(0.916313709295495, OrbitalMechanics.RadiusAt(orbit, 0.0), 1e-13);
        V2TestKit.Close(-0.0210456976516518, position.X, 1e-12);
        V2TestKit.Close(0.916071990868199, position.Y, 1e-12);
        V2TestKit.Close(0.0, position.Z, 1e-15);
        V2TestKit.Close(-1.04800830504994, velocity.X, 1e-11);
        V2TestKit.Close(0.290408668684657, velocity.Y, 1e-11);
        V2TestKit.Close(0.0, velocity.Z, 1e-15);
        V2TestKit.Close(1.08750108151709, velocity.Length, 1e-11);
        V2TestKit.Close(0.953939201416946, Math.Abs((position.X * velocity.Y) - (position.Y * velocity.X)), 1e-11);
        V2TestKit.Close(-0.5, (velocity.Length * velocity.Length * 0.5) - (1.0 / position.Length), 1e-12);
    }

    [Fact]
    public void SolveKepler_HalleyGrid_HasMachineResidual_ForAllEccentricities()
    {
        double[] eccentricities = { 0.0, 0.1, 0.3, 0.4, 0.8, 0.9, 0.95, 0.99, 0.999 };
        foreach (double e in eccentricities)
        {
            for (int step = 0; step < 400; step++)
            {
                double m = (Math.Tau * step) / 400.0;
                double E = OrbitalMechanics.SolveKepler(m, e);
                double wrapped = m <= Math.PI ? m : m - Math.Tau;
                double residual = Math.Abs(E - (e * Math.Sin(E)) - wrapped);
                Assert.True(residual <= 1e-13, $"e={e}, M={m}: |f|={residual:E3}");
            }

            // Малые M и окрестность 2π (включая отрицательные значения).
            foreach (double m in new[] { -6.283185307, -1e-3, -1e-6, 0.0, 1e-6, 1e-3, Math.Tau - 1e-3, Math.Tau - 1e-6 })
            {
                double E = OrbitalMechanics.SolveKepler(m, e);
                double wrapped = m % Math.Tau;
                if (wrapped > Math.PI)
                {
                    wrapped -= Math.Tau;
                }
                else if (wrapped < -Math.PI)
                {
                    wrapped += Math.Tau;
                }

                double residual = Math.Abs(E - (e * Math.Sin(E)) - wrapped);
                Assert.True(residual <= 1e-13, $"e={e}, M={m}: |f|={residual:E3}");
            }
        }
    }

    [Fact]
    public void SolveKepler_HighEccentricity_IsNotClampedTo095()
    {
        // Раньше e молча ограничивался 0.95: для e=0.99 при M=1 корень был ~1.8992 (для 0.95).
        const double e = 0.99;
        double E = OrbitalMechanics.SolveKepler(1.0, e);
        double residual = Math.Abs(E - (e * Math.Sin(E)) - 1.0);
        Assert.True(residual <= 1e-13, $"e=0.99: |f|={residual:E3}");
        Assert.NotEqual(1.8992233429975551, E, 6);
        double oldClamped = 1.8992233429975551;
        Assert.True(Math.Abs(E - (0.95 * Math.Sin(E)) - 1.0) > 1e-3, "Корень не должен быть корнем для e=0.95.");
        Assert.True(Math.Abs(E - oldClamped) > 0.01);
    }

    [Fact]
    public void SolveKepler_InvalidEccentricity_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => OrbitalMechanics.SolveKepler(1.0, 1.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => OrbitalMechanics.SolveKepler(1.0, 1.5));
        Assert.Throws<ArgumentOutOfRangeException>(() => OrbitalMechanics.SolveKepler(1.0, -0.1));
        Assert.Throws<ArgumentOutOfRangeException>(() => OrbitalMechanics.SolveKepler(1.0, double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => OrbitalMechanics.SolveKepler(double.NaN, 0.1));
        Assert.Throws<ArgumentOutOfRangeException>(() => OrbitalMechanics.SolveKepler(double.PositiveInfinity, 0.1));
    }

    [Fact]
    public void PositionAt_ReturnsToStartAfterOnePeriod()
    {
        StarSystemData system = SampleSystem();
        OrbitData orbit = OrbitGenerator.GenerateOrbit(system, 0);

        Vector3D start = OrbitalMechanics.PositionAt(orbit, 0.0);
        Vector3D afterPeriod = OrbitalMechanics.PositionAt(orbit, orbit.PeriodSeconds);

        V2TestKit.Close(start.X, afterPeriod.X, 1e-11);
        V2TestKit.Close(start.Y, afterPeriod.Y, 1e-11);
        V2TestKit.Close(start.Z, afterPeriod.Z, 1e-11);

        // Отрицательное время: обратимость.
        Vector3D before = OrbitalMechanics.PositionAt(orbit, -orbit.PeriodSeconds);
        V2TestKit.Close(start.X, before.X, 1e-11);
        V2TestKit.Close(start.Y, before.Y, 1e-11);
        V2TestKit.Close(start.Z, before.Z, 1e-11);
    }

    [Fact]
    public void RadiusAt_StaysWithinPeriapsisAndApoapsis()
    {
        StarSystemData system = SampleSystem();
        foreach (OrbitData orbit in OrbitGenerator.GenerateOrbits(system))
        {
            double periapsis = orbit.SemiMajorAxis * (1.0 - orbit.Eccentricity);
            double apoapsis = orbit.SemiMajorAxis * (1.0 + orbit.Eccentricity);

            for (double t = 0.0; t < orbit.PeriodSeconds; t += orbit.PeriodSeconds / 20.0)
            {
                double r = OrbitalMechanics.RadiusAt(orbit, t);
                Assert.InRange(r, periapsis - 1e-12, apoapsis + 1e-12);
            }
        }
    }

    [Fact]
    public void PositionAt_IsDeterministic_AndMatchesStateAt()
    {
        StarSystemData system = SampleSystem();
        OrbitData orbit = OrbitGenerator.GenerateOrbit(system, 2);
        Assert.Equal(OrbitalMechanics.PositionAt(orbit, 123.456), OrbitalMechanics.PositionAt(orbit, 123.456));
        (Vector3D p, Vector3D v) = OrbitalMechanics.StateAt(orbit, 123.456);
        Assert.Equal(OrbitalMechanics.PositionAt(orbit, 123.456), p);
        Assert.Equal(OrbitalMechanics.VelocityAt(orbit, 123.456), v);
    }

    [Fact]
    public void NullOrbit_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => OrbitalMechanics.PositionAt(null!, 0));
        Assert.Throws<ArgumentNullException>(() => OrbitalMechanics.RadiusAt(null!, 0));
        Assert.Throws<ArgumentNullException>(() => OrbitalMechanics.VelocityAt(null!, 0));
        Assert.Throws<ArgumentNullException>(() => OrbitalMechanics.StateAt(null!, 0));
    }

    [Fact]
    public void VelocityAt_MatchesVisViva_AngularMomentum_Energy_AndFiniteDifference()
    {
        double mu = ScaleModelV2.MuSun;
        var orbit = new OrbitData(0, 1.4, 0.25, 0.4, 1.1, 0.7, 2.3, Astro.OrbitalPeriod(mu, 1.4), 9UL);
        double hExpected = Math.Sqrt(mu * orbit.SemiMajorAxis * (1.0 - (orbit.Eccentricity * orbit.Eccentricity)));

        for (int step = 0; step < 16; step++)
        {
            double t = step * orbit.PeriodSeconds / 16.0 + 3.7;
            (Vector3D r, Vector3D v) = OrbitalMechanics.StateAt(orbit, t);
            double radius = r.Length;
            double speed = v.Length;

            // Vis-viva: v² = μ(2/r − 1/a).
            double visViva = Astro.VisVivaSpeed(mu, radius, orbit.SemiMajorAxis);
            V2TestKit.Relative(visViva, speed, 1e-11);
            // Удельная энергия ε = −μ/(2a).
            V2TestKit.Relative(-mu / (2.0 * orbit.SemiMajorAxis), (speed * speed * 0.5) - (mu / radius), 1e-10);
            // Удельный момент h = |r×v| = √(μ a (1−e²)).
            V2TestKit.Relative(hExpected, Vector3D.Cross(r, v).Length, 1e-11);
            // r·v = 0 в перицентре/апоцентре не проверяем, но производная позиции совпадает со скоростью.
            const double h = 1e-4;
            Vector3D numeric = (OrbitalMechanics.PositionAt(orbit, t + h) - OrbitalMechanics.PositionAt(orbit, t - h)) * (1.0 / (2.0 * h));
            V2TestKit.Close(v.X, numeric.X, 1e-7);
            V2TestKit.Close(v.Y, numeric.Y, 1e-7);
            V2TestKit.Close(v.Z, numeric.Z, 1e-7);
        }
    }

    [Fact]
    public void Rotation_MatchesExplicitEulerAnglesFormula_AndPreservesRadius()
    {
        var orbit = new OrbitData(0, 2.0, 0.3, 0.5, 1.0, 0.5, 1.2, Astro.OrbitalPeriod(1.0, 2.0), 3UL);
        for (int step = 0; step < 8; step++)
        {
            double t = step * orbit.PeriodSeconds / 8.0;
            Vector3D position = OrbitalMechanics.PositionAt(orbit, t);
            double radius = position.Length;
            double E = OrbitalMechanics.SolveKepler(1.2 + (Math.Tau * t / orbit.PeriodSeconds), orbit.Eccentricity);
            double nu = 2.0 * Math.Atan2(
                Math.Sqrt(1.0 + orbit.Eccentricity) * Math.Sin(E / 2.0),
                Math.Sqrt(1.0 - orbit.Eccentricity) * Math.Cos(E / 2.0));
            double wPlusNu = orbit.ArgumentOfPeriapsis + nu;
            double x = radius * ((Math.Cos(orbit.LongitudeOfAscendingNode) * Math.Cos(wPlusNu))
                - (Math.Sin(orbit.LongitudeOfAscendingNode) * Math.Sin(wPlusNu) * Math.Cos(orbit.Inclination)));
            double y = radius * ((Math.Sin(orbit.LongitudeOfAscendingNode) * Math.Cos(wPlusNu))
                + (Math.Cos(orbit.LongitudeOfAscendingNode) * Math.Sin(wPlusNu) * Math.Cos(orbit.Inclination)));
            double z = radius * Math.Sin(wPlusNu) * Math.Sin(orbit.Inclination);
            V2TestKit.Close(x, position.X, 1e-12);
            V2TestKit.Close(y, position.Y, 1e-12);
            V2TestKit.Close(z, position.Z, 1e-12);
        }
    }

    [Theory]
    [InlineData(SpectralClass.G)]
    [InlineData(SpectralClass.O)]
    [InlineData(SpectralClass.M)]
    public void GeneratedOrbits_FollowKeplersThirdLaw_WithModelMu(SpectralClass star)
    {
        var system = new StarSystemData(
            0,
            0,
            "KeplerTest",
            star,
            12,
            false,
            false,
            EconomyType.Industrial,
            FactionType.EmpireOfDawn,
            0.0,
            0.0,
            0.0,
            1234UL);
        var model = new StarSystemModel(system);
        double expectedRatio = (4.0 * Math.PI * Math.PI) / model.Mu;

        Assert.Equal(12, model.BodyCount);
        for (int i = 0; i < model.BodyCount; i++)
        {
            OrbitData orbit = model.Body(i).Orbit;
            double ratio = (orbit.PeriodSeconds * orbit.PeriodSeconds)
                / (orbit.SemiMajorAxis * orbit.SemiMajorAxis * orbit.SemiMajorAxis);
            V2TestKit.Relative(expectedRatio, ratio, 1e-11, $"T²/a³ для {star} орбиты {i}");

            double circularFromOrbit = Math.Tau * orbit.SemiMajorAxis / orbit.PeriodSeconds;
            double circularFromModel = model.CircularSpeed(orbit.SemiMajorAxis);
            V2TestKit.Relative(circularFromModel, circularFromOrbit, 1e-11);
        }
    }

    [Fact]
    public void KeplerTable_GInnerOrbit_UsesV2Scale()
    {
        double mu = SystemScale.GravitationalParameter(SpectralClass.G);
        double period = Astro.OrbitalPeriod(mu, SystemScale.InnerOrbit);
        double speed = Astro.CircularSpeed(mu, SystemScale.InnerOrbit);
        V2TestKit.Close(0.45, SystemScale.InnerOrbit, 1e-12);
        V2TestKit.Relative(Astro.OrbitalPeriod(mu, 0.45), period, 1e-12);
        Assert.True(period > 150.0 && period < 240.0);
        Assert.True(speed > 0.012 && speed < 0.018);
    }
}
