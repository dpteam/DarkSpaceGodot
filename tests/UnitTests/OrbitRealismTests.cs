using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Physics;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты опционального реалистичного профиля орбит: детерминизм, разнообразие e/i,
/// сохранение архитектуры V2, непересечение соседних орбит и третий закон Кеплера.
/// </summary>
public sealed class OrbitRealismTests
{
    [Theory]
    [InlineData(SpectralClass.G, 5)]
    [InlineData(SpectralClass.G, 12)]
    [InlineData(SpectralClass.M, 7)]
    [InlineData(SpectralClass.O, 6)]
    [InlineData(SpectralClass.K, 9)]
    public void GenerateOrbits_IsDeterministic_AndKeepsV2Architecture(SpectralClass star, int planetCount)
    {
        StarSystemData system = V2TestKit.System(star, planetCount, seed: 0x0B17A1UL);
        double mu = ScaleModelV2.StarMu(star);
        IReadOnlyList<OrbitData> realistic = OrbitRealismGenerator.GenerateOrbits(system, mu);
        IReadOnlyList<OrbitData> again = OrbitRealismGenerator.GenerateOrbits(system, mu);
        IReadOnlyList<OrbitData> baseOrbits = OrbitGeneratorV2.GenerateOrbits(system, mu);

        Assert.Equal(planetCount, realistic.Count);
        Assert.Equal(realistic, again);
        for (int i = 0; i < planetCount; i++)
        {
            OrbitData orbit = realistic[i];
            OrbitData baseOrbit = baseOrbits[i];
            Assert.Equal(baseOrbit.SemiMajorAxis, orbit.SemiMajorAxis);
            Assert.Equal(baseOrbit.PeriodSeconds, orbit.PeriodSeconds);
            Assert.Equal(baseOrbit.BodyIndex, orbit.BodyIndex);

            Assert.InRange(orbit.Eccentricity, 0.0, OrbitRealismGenerator.MaxEccentricity);
            double maxInclination = orbit.SemiMajorAxis < OrbitRealismGenerator.InnerOrbitLimitAu
                ? OrbitRealismGenerator.InnerMaxInclinationRadians
                : OrbitRealismGenerator.OuterMaxInclinationRadians;
            Assert.InRange(orbit.Inclination, -maxInclination, maxInclination);
            Assert.InRange(orbit.LongitudeOfAscendingNode, 0.0, Math.Tau);
            Assert.InRange(orbit.ArgumentOfPeriapsis, 0.0, Math.Tau);
            Assert.InRange(orbit.MeanAnomalyAtEpoch, 0.0, Math.Tau);

            // Перицентр не заходит внутрь звезды/внутренней границы.
            double perihelion = orbit.SemiMajorAxis * (1.0 - orbit.Eccentricity);
            Assert.True(perihelion > 10.0 * ScaleModelV2.StarRadius(star) - 1e-9);
            Assert.True(perihelion > ScaleModelV2.MinOrbitAu(star) * 0.8 - 1e-9);

            double ratio = orbit.PeriodSeconds * orbit.PeriodSeconds
                / (orbit.SemiMajorAxis * orbit.SemiMajorAxis * orbit.SemiMajorAxis);
            V2TestKit.Relative(4.0 * Math.PI * Math.PI / mu, ratio, 1e-11);
        }
    }

    [Fact]
    public void NeighbourOrbits_DoNotCross()
    {
        foreach (ulong seed in new[] { 1UL, 42UL, 0x51A7UL, 0x0B17A1UL })
        {
            StarSystemData system = V2TestKit.System(SpectralClass.G, 8, seed: seed);
            IReadOnlyList<OrbitData> orbits = OrbitRealismGenerator.GenerateOrbits(system, ScaleModelV2.MuSun);
            for (int i = 1; i < orbits.Count; i++)
            {
                double innerApoapsis = orbits[i - 1].SemiMajorAxis * (1.0 + orbits[i - 1].Eccentricity);
                double outerPeriapsis = orbits[i].SemiMajorAxis * (1.0 - orbits[i].Eccentricity);
                Assert.True(
                    outerPeriapsis > innerApoapsis - 1e-6,
                    $"seed={seed}, пара {i - 1}/{i}: перицентр {outerPeriapsis:F4} ≤ апоцентра {innerApoapsis:F4}.");
            }
        }
    }

    [Fact]
    public void RealisticProfile_ProducesMoreDiverseElementsThanDefault()
    {
        StarSystemData system = FindSparseSystem();
        IReadOnlyList<OrbitData> baseOrbits = OrbitGeneratorV2.GenerateOrbits(system, ScaleModelV2.MuSun);
        IReadOnlyList<OrbitData> realistic = OrbitRealismGenerator.GenerateOrbits(system, ScaleModelV2.MuSun);

        Assert.All(baseOrbits, orbit => Assert.InRange(orbit.Eccentricity, 0.0, 0.2));
        Assert.All(baseOrbits, orbit => Assert.InRange(orbit.Inclination, -0.06, 0.06));

        bool hasLargerEccentricity = false;
        bool hasLargerInclination = false;
        for (int i = 0; i < realistic.Count; i++)
        {
            hasLargerEccentricity |= realistic[i].Eccentricity > 0.2;
            hasLargerInclination |= Math.Abs(realistic[i].Inclination) > 0.06;
        }

        Assert.True(hasLargerEccentricity, "Реалистичный профиль должен давать e > 0.2 хотя бы на одной орбите.");
        Assert.True(hasLargerInclination, "Реалистичный профиль должен давать |i| > 3.4° хотя бы на одной орбите.");
        Assert.NotEqual(baseOrbits[0].Eccentricity, realistic[0].Eccentricity);
    }

    private static StarSystemData FindSparseSystem()
    {
        for (ulong seed = 1; seed < 2048; seed++)
        {
            StarSystemData candidate = V2TestKit.System(SpectralClass.G, 2, seed: seed);
            IReadOnlyList<OrbitData> orbits = OrbitGeneratorV2.GenerateOrbits(candidate, ScaleModelV2.MuSun);
            if (orbits.Count != 2 || orbits[1].SemiMajorAxis / orbits[0].SemiMajorAxis <= 1.9)
            {
                continue;
            }

            IReadOnlyList<OrbitData> realistic = OrbitRealismGenerator.GenerateOrbits(candidate, ScaleModelV2.MuSun);
            if (realistic.Any(orbit => orbit.Eccentricity > 0.2)
                && realistic.Any(orbit => Math.Abs(orbit.Inclination) > 0.06))
            {
                return candidate;
            }
        }

        throw new Xunit.Sdk.XunitException("Не найдена разреженная система для проверки разнообразия орбит.");
    }

    [Fact]
    public void GenerateOrbit_OutOfRange_AndInvalidMu_Throw()
    {
        StarSystemData system = V2TestKit.System(SpectralClass.G, 4);
        Assert.Throws<ArgumentOutOfRangeException>(() => OrbitRealismGenerator.GenerateOrbit(system, 4, ScaleModelV2.MuSun));
        Assert.Throws<ArgumentOutOfRangeException>(() => OrbitRealismGenerator.GenerateOrbit(system, -1, ScaleModelV2.MuSun));
        Assert.Throws<ArgumentOutOfRangeException>(() => OrbitRealismGenerator.GenerateOrbits(system, 0.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => OrbitRealismGenerator.GenerateOrbits(system, double.NaN));
        Assert.Throws<ArgumentNullException>(() => OrbitRealismGenerator.GenerateOrbits(null!, ScaleModelV2.MuSun));
        Assert.Equal(4, OrbitRealismGenerator.GenerateOrbits(system, ScaleModelV2.MuSun).Count);
    }

    [Fact]
    public void EmptySystem_ReturnsEmptyList()
    {
        StarSystemData system = V2TestKit.System(SpectralClass.G, 0);
        Assert.Empty(OrbitRealismGenerator.GenerateOrbits(system, ScaleModelV2.MuSun));
    }

    [Fact]
    public void StarSystemModel_DefaultStaysV2_AndRealisticOptInIsDeterministic()
    {
        StarSystemData system = V2TestKit.System(SpectralClass.G, 8, hasStation: true, seed: 0x0B17A1UL);
        var standard = new StarSystemModel(system);
        var realistic = new StarSystemModel(system, realisticOrbits: true);

        Assert.False(standard.UsesRealisticOrbits);
        Assert.True(realistic.UsesRealisticOrbits);
        Assert.Equal(standard.BodyCount, realistic.BodyCount);

        IReadOnlyList<OrbitData> expectedStandard = OrbitGeneratorV2.GenerateOrbits(system, standard.Mu);
        IReadOnlyList<OrbitData> expectedRealistic = OrbitRealismGenerator.GenerateOrbits(system, standard.Mu);
        for (int i = 0; i < standard.BodyCount; i++)
        {
            Assert.Equal(expectedStandard[i], standard.Body(i).Orbit);
            Assert.Equal(expectedRealistic[i], realistic.Body(i).Orbit);
            Assert.True(double.IsFinite(realistic.BodyPosition(i, 50.0).Length));
            Assert.True(double.IsFinite(realistic.BodyVelocity(i, 50.0).Length));
        }

        var again = new StarSystemModel(system, realisticOrbits: true);
        for (int i = 0; i < again.BodyCount; i++)
        {
            Assert.Equal(realistic.Body(i).Orbit, again.Body(i).Orbit);
            Assert.Equal(realistic.BodyPosition(i, 50.0), again.BodyPosition(i, 50.0));
        }

        Assert.Equal(standard.HasStation, realistic.HasStation);
        if (realistic.Station is { } station)
        {
            Assert.InRange(station.HostBodyIndex, 0, realistic.BodyCount - 1);
        }
    }
}