using DarkSpace.Core.Data;
using DarkSpace.Core.Generation;
using DarkSpace.Core.Lighting;
using DarkSpace.Core.Systems.Orbital;
using Xunit;

namespace DarkSpace.Tests.Integration;

/// <summary>
/// Интеграционные тесты орбит и вращения на выборке систем галактики: детерминизм, границы,
/// терминатор/день-ночь и иерархические возмущения в связке с реальной генерацией мира.
/// </summary>
public sealed class OrbitsRotationIntegrationTests
{
    private const ulong WorldSeed = 0x0B17A1UL; // "ORBITA"

    [Fact]
    public void SampledSystems_ProduceDeterministicRotationAndIllumination()
    {
        GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(WorldSeed, 0);
        int sample = Math.Min(galaxy.StarCount, 6);

        for (int s = 0; s < sample; s++)
        {
            var model = StarSystemModel.Create(galaxy, s);
            PlanetRotationSet first = PlanetRotationGenerator.GenerateAll(model);
            PlanetRotationSet second = PlanetRotationGenerator.GenerateAll(model);
            Assert.Equal(model.BodyCount, first.Count);

            var perturbations = new HierarchicalPerturbationModel(model);
            for (int i = 0; i < model.BodyCount; i++)
            {
                PlanetRotationData a = first.Body(i);
                PlanetRotationData b = second.Body(i);
                Assert.Equal(a.ObliquityDegrees, b.ObliquityDegrees);
                Assert.Equal(a.RotationPeriodSeconds, b.RotationPeriodSeconds);
                Assert.Equal(a.SolarDaySeconds, b.SolarDaySeconds);
                Assert.InRange(a.ObliquityDegrees, 0.0, 180.0);
                Assert.InRange(a.SpinAxis.Length, 1.0 - 1e-12, 1.0 + 1e-12);

                Vector3D position = model.BodyPosition(i, 123.0);
                double elevation = PlanetIllumination.SolarElevationDegrees(a, position, 123.0, 17.0, 41.0);
                double dayFactor = PlanetIllumination.DayFactorAt(a, position, 123.0, 17.0, 41.0);
                double subsolar = PlanetIllumination.SubsolarLatitudeDegrees(a, position);
                PlanetSeason season = PlanetIllumination.NorthernSeason(a, position);
                double inclinationDegrees = model.Body(i).Orbit.Inclination * (180.0 / Math.PI);
                double maxSubsolar = Math.Abs(a.ObliquityDegrees) + Math.Abs(inclinationDegrees) + 1e-6;
                Assert.InRange(elevation, -90.0, 90.0);
                Assert.InRange(dayFactor, 0.0, 1.0);
                Assert.InRange(subsolar, -maxSubsolar, maxSubsolar);
                Assert.True(Enum.IsDefined(season));

                Vector3D perturbation = perturbations.HeliocentricPerturbation(i, 123.0);
                Assert.True(double.IsFinite(perturbation.Length));
            }
        }
    }

    [Fact]
    public void SampledSystems_RealisticOrbitsAreDeterministicAndPhysical()
    {
        GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(WorldSeed, 0);
        int sample = Math.Min(galaxy.StarCount, 6);

        for (int s = 0; s < sample; s++)
        {
            StarSystemData system = StarSystemGenerator.GenerateSystem(galaxy, s);
            double mu = ScaleModelV2.StarMu(system.Star);
            IReadOnlyList<OrbitData> first = OrbitRealismGenerator.GenerateOrbits(system, mu);
            IReadOnlyList<OrbitData> second = OrbitRealismGenerator.GenerateOrbits(system, mu);
            Assert.Equal(first, second);
            Assert.Equal(system.PlanetCount, first.Count);

            for (int i = 0; i < first.Count; i++)
            {
                OrbitData orbit = first[i];
                Assert.InRange(orbit.Eccentricity, 0.0, OrbitRealismGenerator.MaxEccentricity);
                Assert.True(orbit.SemiMajorAxis * (1.0 - orbit.Eccentricity) > 10.0 * ScaleModelV2.StarRadius(system.Star) - 1e-9);
                Assert.True(orbit.PeriodSeconds > 0.0);
                double ratio = orbit.PeriodSeconds * orbit.PeriodSeconds
                    / (orbit.SemiMajorAxis * orbit.SemiMajorAxis * orbit.SemiMajorAxis);
                double expected = 4.0 * Math.PI * Math.PI / mu;
                Assert.True(Math.Abs(expected - ratio) <= expected * 1e-10, $"T²/a³: {ratio:R} != {expected:R}");
            }
        }
    }
}