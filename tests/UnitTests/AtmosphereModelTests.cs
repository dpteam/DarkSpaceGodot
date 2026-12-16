using System;
using System.Collections.Generic;
using DarkSpace.Core.Atmosphere;
using DarkSpace.Core.Data;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Общие вспомогательные функции тестов модуля атмосферы.</summary>
internal static class AtmosphereTestKit
{
    public static PlanetData Planet(PlanetType type, double temperatureCelsius = 15.0, double gravity = 1.0, ulong seed = 12345UL)
        => new(
            "Тестовая",
            type,
            gravity,
            "азот и кислород",
            temperatureCelsius,
            false,
            false,
            false,
            Array.Empty<string>(),
            string.Empty,
            seed);

    public static void AssertClose(double expected, double actual, double tolerance = 1e-9)
    {
        double scale = Math.Max(1.0, Math.Max(Math.Abs(expected), Math.Abs(actual)));
        Assert.True(
            Math.Abs(expected - actual) <= tolerance * scale,
            $"Ожидалось {expected}, получено {actual} (допуск {tolerance}).");
    }

    public static IEnumerable<PlanetType> AllTypes => (PlanetType[])Enum.GetValues(typeof(PlanetType));
}

/// <summary>Тесты профилей атмосферы, слоёв, плотности/давления/температуры и клампов.</summary>
public sealed class AtmosphereModelTests
{
    [Fact]
    public void AllPlanetTypes_HaveConsistentValidProfiles()
    {
        foreach (PlanetType type in AtmosphereTestKit.AllTypes)
        {
            AtmosphereProfile profile = AtmosphereProfile.DefaultFor(type);
            Assert.Equal(type, profile.PlanetType);
            Assert.True(double.IsFinite(profile.SurfaceGravityMps2));
            Assert.InRange(profile.SurfaceGravityMps2, AtmosphereProfile.MinSurfaceGravityMps2, AtmosphereProfile.MaxSurfaceGravityMps2);
            Assert.InRange(profile.SurfaceTemperatureK, AtmosphereProfile.MinSurfaceTemperatureK, AtmosphereProfile.MaxSurfaceTemperatureK);
            Assert.True(profile.SurfacePressureKPa >= 0.0);
            Assert.True(profile.SurfaceDensityKgM3 >= 0.0);
            Assert.True(profile.TopAltitudeKm >= 0.0);
            Assert.True(profile.TroposphereTopKm >= 0.0);
            Assert.True(profile.TroposphereTopKm <= profile.StratosphereTopKm);
            Assert.True(profile.StratosphereTopKm <= profile.MesosphereTopKm);
            Assert.True(profile.MesosphereTopKm <= profile.TopAltitudeKm);
            Assert.False(string.IsNullOrWhiteSpace(profile.CompositionCode));
            Assert.False(string.IsNullOrWhiteSpace(profile.CompositionDescription));
            Assert.Equal(profile, profile.Clamped());
            AtmosphereSample surface = AtmosphereModel.Sample(profile, 0.0);
            Assert.Equal(0.0, surface.AltitudeKm);
            Assert.True(double.IsFinite(surface.DensityKgM3));
            Assert.True(double.IsFinite(surface.PressureKPa));
            Assert.True(double.IsFinite(surface.TemperatureK));
            if (profile.HasAtmosphere)
            {
                double expectedScale = profile.SpecificGasConstantJPerKgK * profile.SurfaceTemperatureK
                    / (profile.SurfaceGravityMps2 * 1000.0);
                AtmosphereTestKit.AssertClose(expectedScale, profile.ScaleHeightKm, 1e-12);
                double expectedDensity = profile.SurfacePressureKPa * 1000.0
                    / (profile.SpecificGasConstantJPerKgK * profile.SurfaceTemperatureK);
                AtmosphereTestKit.AssertClose(expectedDensity, profile.SurfaceDensityKgM3, 1e-12);
                Assert.True(surface.DensityKgM3 > 0.0);
                Assert.True(surface.PressureKPa > 0.0);
            }
            else
            {
                Assert.True(profile.IsAirless);
                Assert.Equal(0.0, profile.SurfacePressureKPa);
                Assert.Equal(0.0, profile.SurfaceDensityKgM3);
                Assert.Equal(0.0, profile.TopAltitudeKm);
                Assert.Equal(0.0, surface.DensityKgM3);
                Assert.Equal(0.0, surface.PressureKPa);
            }
        }
    }

    [Fact]
    public void AirlessAndThinWorlds_AreDistinguishedFromEarthLike()
    {
        AtmosphereProfile rocky = AtmosphereProfile.DefaultFor(PlanetType.Rocky);
        AtmosphereProfile ice = AtmosphereProfile.DefaultFor(PlanetType.Ice);
        AtmosphereProfile oceanic = AtmosphereProfile.DefaultFor(PlanetType.Oceanic);
        AtmosphereProfile gas = AtmosphereProfile.DefaultFor(PlanetType.GasGiant);

        Assert.False(rocky.HasAtmosphere);
        Assert.True(rocky.IsAirless);
        Assert.Equal(0.0, AtmosphereModel.DensityAt(rocky, 0.0));
        Assert.Equal(AtmosphereLayerKind.Space, AtmosphereModel.LayerAt(rocky, 0.0));
        Assert.Equal(AtmosphereLayerKind.Space, AtmosphereModel.LayerAt(rocky, 50.0));

        Assert.True(ice.HasAtmosphere);
        Assert.Equal(AtmosphereClass.Trace, ice.AtmosphereClass);
        Assert.True(ice.SurfacePressureKPa < 1.0);
        Assert.True(ice.SurfaceDensityKgM3 < 0.01);
        Assert.True(ice.TopAltitudeKm < oceanic.TopAltitudeKm);
        Assert.True(ice.ScaleHeightKm < oceanic.ScaleHeightKm);

        Assert.True(oceanic.HasSolidSurface);
        Assert.InRange(oceanic.SurfacePressureKPa, 100.0, 103.0);
        Assert.InRange(oceanic.SurfaceDensityKgM3, 1.20, 1.25);

        Assert.False(gas.HasSolidSurface);
        Assert.Equal(AtmosphereClass.GasGiant, gas.AtmosphereClass);
        Assert.True(gas.HasAtmosphere);
        Assert.True(gas.TopAltitudeKm >= 1000.0);
        Assert.True(gas.SurfaceDensityKgM3 > 0.1);
        Assert.True(gas.MaxDepthKm > 0.0);
        Assert.True(AtmosphereModel.DensityAt(gas, -40.0) > AtmosphereModel.DensityAt(gas, 0.0));
    }

    [Fact]
    public void EarthBenchmarks_ScaleHeightKarmanAndLayers()
    {
        AtmosphereProfile earth = AtmosphereProfile.DefaultFor(PlanetType.Oceanic);

        Assert.InRange(earth.ScaleHeightKm, 8.4, 8.6);
        AtmosphereTestKit.AssertClose(AtmosphereModel.EarthReferenceScaleHeightKm, earth.ScaleHeightKm, 0.005);
        Assert.Equal(AtmosphereModel.EarthReferenceTopAltitudeKm, earth.TopAltitudeKm);

        AtmosphereSample surface = AtmosphereModel.Sample(earth, 0.0);
        AtmosphereTestKit.AssertClose(101.325, surface.PressureKPa, 1e-9);
        AtmosphereTestKit.AssertClose(1.225, surface.DensityKgM3, 0.005);
        AtmosphereTestKit.AssertClose(288.15, surface.TemperatureK, 1e-9);
        Assert.Equal(AtmosphereLayerKind.Troposphere, surface.Layer);
        Assert.True(surface.InAtmosphere);

        AtmosphereSample tropopause = AtmosphereModel.Sample(earth, 11.0);
        AtmosphereTestKit.AssertClose(216.65, tropopause.TemperatureK, 0.01);
        Assert.Equal(AtmosphereLayerKind.Stratosphere, tropopause.Layer);

        AtmosphereSample at20 = AtmosphereModel.Sample(earth, 20.0);
        Assert.Equal(AtmosphereLayerKind.Stratosphere, at20.Layer);
        AtmosphereSample at60 = AtmosphereModel.Sample(earth, 60.0);
        Assert.Equal(AtmosphereLayerKind.Mesosphere, at60.Layer);
        AtmosphereSample at90 = AtmosphereModel.Sample(earth, 90.0);
        Assert.Equal(AtmosphereLayerKind.Thermosphere, at90.Layer);
        AtmosphereSample at100 = AtmosphereModel.Sample(earth, 100.0);
        Assert.Equal(AtmosphereLayerKind.Space, at100.Layer);
        Assert.False(at100.InAtmosphere);
        Assert.True(at100.DensityKgM3 > 0.0);
        Assert.True(at100.DensityKgM3 < 1e-5);
        Assert.True(at100.PressureKPa < 1e-3);

        // Температура падает в тропосфере и выходит на пол выше тропопаузы.
        Assert.True(AtmosphereModel.TemperatureAt(earth, 5.0) < surface.TemperatureK);
        AtmosphereTestKit.AssertClose(216.65, AtmosphereModel.TemperatureAt(earth, 50.0), 1e-9);
        AtmosphereTestKit.AssertClose(216.65, AtmosphereModel.TemperatureAt(earth, 200.0), 1e-9);
    }

    [Fact]
    public void DensityPressureTemperature_AreMonotonic_ForAllAtmosphericTypes()
    {
        foreach (PlanetType type in AtmosphereTestKit.AllTypes)
        {
            AtmosphereProfile profile = AtmosphereProfile.DefaultFor(type);
            if (!profile.HasAtmosphere)
            {
                continue;
            }

            double top = profile.TopAltitudeKm;
            double previousDensity = double.PositiveInfinity;
            double previousPressure = double.PositiveInfinity;
            double previousTemperature = double.PositiveInfinity;
            for (int i = 0; i <= 200; i++)
            {
                double altitude = top * i / 200.0;
                double density = AtmosphereModel.DensityAt(profile, altitude);
                double pressure = AtmosphereModel.PressureAt(profile, altitude);
                double temperature = AtmosphereModel.TemperatureAt(profile, altitude);
                Assert.True(double.IsFinite(density) && density >= 0.0);
                Assert.True(double.IsFinite(pressure) && pressure >= 0.0);
                Assert.True(double.IsFinite(temperature) && temperature > 0.0);
                Assert.True(density <= previousDensity * (1.0 + 1e-9), $"{type}: плотность выросла на {altitude} км");
                Assert.True(pressure <= previousPressure * (1.0 + 1e-9), $"{type}: давление выросло на {altitude} км");
                Assert.True(temperature <= previousTemperature * (1.0 + 1e-9), $"{type}: температура выросла на {altitude} км");
                previousDensity = density;
                previousPressure = pressure;
                previousTemperature = temperature;
            }
        }
    }

    [Fact]
    public void FieldsAreContinuous_AtLayerBoundariesAndTop()
    {
        foreach (PlanetType type in AtmosphereTestKit.AllTypes)
        {
            AtmosphereProfile profile = AtmosphereProfile.DefaultFor(type);
            if (!profile.HasAtmosphere)
            {
                continue;
            }

            double[] boundaries =
            {
                profile.TroposphereTopKm,
                profile.StratosphereTopKm,
                profile.MesosphereTopKm,
                profile.TopAltitudeKm,
            };
            for (int index = 0; index < boundaries.Length; index++)
            {
                double boundary = boundaries[index];
                const double eps = 1e-6;
                AtmosphereSample left = AtmosphereModel.Sample(profile, boundary - eps);
                AtmosphereSample right = AtmosphereModel.Sample(profile, boundary + eps);
                double densityScale = Math.Max(1e-30, Math.Max(left.DensityKgM3, right.DensityKgM3));
                double pressureScale = Math.Max(1e-30, Math.Max(left.PressureKPa, right.PressureKPa));
                Assert.True(Math.Abs(left.DensityKgM3 - right.DensityKgM3) / densityScale < 1e-3, $"{type}: скачок плотности на {boundary} км");
                Assert.True(Math.Abs(left.PressureKPa - right.PressureKPa) / pressureScale < 1e-3, $"{type}: скачок давления на {boundary} км");
                Assert.True(Math.Abs(left.TemperatureK - right.TemperatureK) < 1e-2, $"{type}: скачок температуры на {boundary} км");
                Assert.NotEqual(AtmosphereLayerKind.Space, AtmosphereModel.LayerAt(profile, Math.Max(0.0, boundary - eps)));
                if (index == boundaries.Length - 1)
                {
                    Assert.Equal(AtmosphereLayerKind.Space, AtmosphereModel.LayerAt(profile, boundary + eps));
                }
                else
                {
                    Assert.NotEqual(AtmosphereLayerKind.Space, AtmosphereModel.LayerAt(profile, boundary + eps));
                }
            }

            if (!profile.HasSolidSurface)
            {
                const double eps = 1e-6;
                AtmosphereSample below = AtmosphereModel.Sample(profile, -eps);
                AtmosphereSample at = AtmosphereModel.Sample(profile, 0.0);
                AtmosphereSample above = AtmosphereModel.Sample(profile, eps);
                Assert.True(Math.Abs(below.DensityKgM3 - at.DensityKgM3) / at.DensityKgM3 < 1e-5);
                Assert.True(Math.Abs(above.DensityKgM3 - at.DensityKgM3) / at.DensityKgM3 < 1e-5);
                Assert.True(Math.Abs(below.PressureKPa - at.PressureKPa) / at.PressureKPa < 1e-5);
                Assert.True(Math.Abs(above.PressureKPa - at.PressureKPa) / at.PressureKPa < 1e-5);
            }
        }
    }

    [Fact]
    public void FromPlanet_UsesPlanetTemperatureGravityAndComposition_WithClamps()
    {
        PlanetData earth = AtmosphereTestKit.Planet(PlanetType.Oceanic, 15.0, 1.0);
        AtmosphereProfile fromEarth = AtmosphereProfile.FromPlanet(earth);
        AtmosphereTestKit.AssertClose(288.15, fromEarth.SurfaceTemperatureK, 1e-3);
        AtmosphereTestKit.AssertClose(9.80665, fromEarth.SurfaceGravityMps2, 1e-6);
        Assert.Equal(earth.Atmosphere, fromEarth.CompositionDescription);
        Assert.Equal(AtmosphereProfile.DefaultFor(PlanetType.Oceanic).CompositionCode, fromEarth.CompositionCode);
        Assert.Equal(fromEarth, fromEarth.Clamped());

        PlanetData extreme = AtmosphereTestKit.Planet(PlanetType.Volcanic, 1_000_000.0, 1_000_000.0);
        AtmosphereProfile hot = AtmosphereProfile.FromPlanet(extreme);
        Assert.Equal(AtmosphereProfile.MaxSurfaceTemperatureK, hot.SurfaceTemperatureK);
        Assert.Equal(AtmosphereProfile.MaxSurfaceGravityMps2, hot.SurfaceGravityMps2);
        Assert.True(double.IsFinite(hot.SurfaceDensityKgM3) && hot.SurfaceDensityKgM3 > 0.0);
        Assert.True(double.IsFinite(hot.ScaleHeightKm) && hot.ScaleHeightKm > 0.0);

        PlanetData cold = AtmosphereTestKit.Planet(PlanetType.Ice, -1_000_000.0, 0.001);
        AtmosphereProfile frozen = AtmosphereProfile.FromPlanet(cold);
        Assert.Equal(AtmosphereProfile.MinSurfaceTemperatureK, frozen.SurfaceTemperatureK);
        Assert.Equal(AtmosphereProfile.MinSurfaceGravityMps2, frozen.SurfaceGravityMps2);
        Assert.True(frozen.TemperatureFloorK <= frozen.SurfaceTemperatureK);

        PlanetData nan = AtmosphereTestKit.Planet(PlanetType.Rocky, double.NaN, double.NaN);
        AtmosphereProfile safe = AtmosphereProfile.FromPlanet(nan);
        Assert.True(double.IsFinite(safe.SurfaceTemperatureK));
        Assert.True(double.IsFinite(safe.SurfaceGravityMps2));
        Assert.True(safe.IsAirless);

        Assert.Throws<ArgumentNullException>(() => AtmosphereProfile.FromPlanet(null!));
    }

    [Fact]
    public void Clamped_RepairsOutOfRangeProfile()
    {
        AtmosphereProfile broken = AtmosphereProfile.DefaultFor(PlanetType.Oceanic) with
        {
            SurfaceGravityMps2 = double.NaN,
            SurfaceTemperatureK = 999_999.0,
            TemperatureFloorK = 888_888.0,
            LapseRateKPerKm = -50.0,
            TopAltitudeKm = 1_000_000.0,
            TroposphereTopKm = 500.0,
            StratosphereTopKm = 10.0,
            MesosphereTopKm = 900_000.0,
            SurfaceHeatFluxWPerM2 = -10.0,
            SurfaceHeatTransferWPerM2K = double.PositiveInfinity,
            SurfaceRadiationSvPerHour = -5.0,
            SurfaceToxicity = 99.0,
            TurbulenceFactor = 5.0,
            EntryHeatCoefficient = -3.0,
            CompositionCode = "  ",
        };

        AtmosphereProfile fixedProfile = broken.Clamped();
        Assert.InRange(fixedProfile.SurfaceGravityMps2, AtmosphereProfile.MinSurfaceGravityMps2, AtmosphereProfile.MaxSurfaceGravityMps2);
        Assert.InRange(fixedProfile.SurfaceTemperatureK, AtmosphereProfile.MinSurfaceTemperatureK, AtmosphereProfile.MaxSurfaceTemperatureK);
        Assert.InRange(fixedProfile.TopAltitudeKm, 0.0, AtmosphereProfile.MaxTopAltitudeKm);
        Assert.True(fixedProfile.TroposphereTopKm <= fixedProfile.StratosphereTopKm);
        Assert.True(fixedProfile.StratosphereTopKm <= fixedProfile.MesosphereTopKm);
        Assert.True(fixedProfile.MesosphereTopKm <= fixedProfile.TopAltitudeKm);
        Assert.True(fixedProfile.SurfaceHeatFluxWPerM2 >= 0.0);
        Assert.True(double.IsFinite(fixedProfile.SurfaceHeatTransferWPerM2K));
        Assert.True(fixedProfile.SurfaceRadiationSvPerHour >= 0.0);
        Assert.InRange(fixedProfile.SurfaceToxicity, 0.0, 10.0);
        Assert.InRange(fixedProfile.TurbulenceFactor, 0.0, 1.0);
        Assert.InRange(fixedProfile.EntryHeatCoefficient, 0.0, 1.0);
        Assert.False(string.IsNullOrWhiteSpace(fixedProfile.CompositionCode));
        Assert.Equal(fixedProfile, fixedProfile.Clamped());

        AtmosphereProfile brokenGiant = AtmosphereProfile.DefaultFor(PlanetType.GasGiant) with
        {
            MaxDepthKm = 999_999.0,
            TurbulenceFactor = -1.0,
        };
        AtmosphereProfile fixedGiant = brokenGiant.Clamped();
        Assert.InRange(fixedGiant.MaxDepthKm, 0.0, AtmosphereProfile.MaxDepthLimitKm);
        Assert.Equal(0.0, fixedGiant.TurbulenceFactor);
    }

    [Fact]
    public void AltitudeForDensity_IsInverseAndHandlesEdges()
    {
        AtmosphereProfile earth = AtmosphereProfile.DefaultFor(PlanetType.Oceanic);
        foreach (double target in new[] { 0.5, 0.1, 0.01, 1e-4 })
        {
            double altitude = AtmosphereModel.AltitudeForDensity(earth, target);
            Assert.InRange(altitude, 0.0, earth.TopAltitudeKm);
            AtmosphereTestKit.AssertClose(target, AtmosphereModel.DensityAt(earth, altitude), 1e-4);
        }

        Assert.Equal(0.0, AtmosphereModel.AltitudeForDensity(earth, 5.0));
        Assert.Equal(earth.TopAltitudeKm, AtmosphereModel.AltitudeForDensity(earth, 0.0));
        Assert.Equal(earth.TopAltitudeKm, AtmosphereModel.AltitudeForDensity(earth, -1.0));
        Assert.Equal(0.0, AtmosphereModel.AltitudeForDensity(AtmosphereProfile.DefaultFor(PlanetType.Rocky), 0.01));
    }

    [Fact]
    public void SurfaceInfluence_DecaysContinuously_AndHandlesVacuumAndGiant()
    {
        AtmosphereProfile earth = AtmosphereProfile.DefaultFor(PlanetType.Oceanic);
        AtmosphereTestKit.AssertClose(1.0, AtmosphereModel.SurfaceInfluence01(earth, 0.0), 1e-12);
        double previous = double.PositiveInfinity;
        for (int i = 0; i <= 100; i++)
        {
            double value = AtmosphereModel.SurfaceInfluence01(earth, i * 1.5);
            Assert.True(value <= previous * (1.0 + 1e-9));
            Assert.InRange(value, 0.0, AtmosphereModel.MaxSurfaceInfluence);
            previous = value;
        }

        double boundaryLeft = AtmosphereModel.SurfaceInfluence01(earth, 100.0 - 1e-6);
        double boundaryRight = AtmosphereModel.SurfaceInfluence01(earth, 100.0 + 1e-6);
        Assert.True(Math.Abs(boundaryLeft - boundaryRight) < 1e-6);

        AtmosphereProfile rocky = AtmosphereProfile.DefaultFor(PlanetType.Rocky);
        AtmosphereTestKit.AssertClose(1.0, AtmosphereModel.SurfaceInfluence01(rocky, 0.0), 1e-12);
        AtmosphereTestKit.AssertClose(Math.Exp(-1.0), AtmosphereModel.SurfaceInfluence01(rocky, AtmosphereModel.AirlessInfluenceScaleKm), 1e-9);
        Assert.True(AtmosphereModel.SurfaceInfluence01(rocky, 1000.0) < 1e-6);

        AtmosphereProfile gas = AtmosphereProfile.DefaultFor(PlanetType.GasGiant);
        Assert.True(AtmosphereModel.SurfaceInfluence01(gas, -40.0) > 1.0);
        Assert.True(AtmosphereModel.SurfaceInfluence01(gas, -40.0) <= AtmosphereModel.MaxSurfaceInfluence);
    }

    [Fact]
    public void Sampling_ClampsBadInputsAndNeverProducesNonFinite()
    {
        AtmosphereProfile earth = AtmosphereProfile.DefaultFor(PlanetType.Oceanic);
        AtmosphereSample negative = AtmosphereModel.Sample(earth, -100.0);
        AtmosphereSample zero = AtmosphereModel.Sample(earth, 0.0);
        Assert.Equal(zero.DensityKgM3, negative.DensityKgM3);
        Assert.Equal(zero.PressureKPa, negative.PressureKPa);
        Assert.Equal(zero.TemperatureK, negative.TemperatureK);
        Assert.Equal(AtmosphereLayerKind.Troposphere, negative.Layer);

        AtmosphereSample huge = AtmosphereModel.Sample(earth, 1e9);
        Assert.True(double.IsFinite(huge.DensityKgM3));
        Assert.True(huge.DensityKgM3 <= 0.0 || huge.DensityKgM3 < 1e-300);
        Assert.Equal(0.0, huge.DensityKgM3);
        Assert.Equal(0.0, huge.PressureKPa);
        Assert.Equal(AtmosphereLayerKind.Space, huge.Layer);

        AtmosphereSample nan = AtmosphereModel.Sample(earth, double.NaN);
        Assert.True(double.IsFinite(nan.DensityKgM3));
        Assert.True(double.IsFinite(nan.PressureKPa));
        Assert.True(double.IsFinite(nan.TemperatureK));

        AtmosphereProfile gas = AtmosphereProfile.DefaultFor(PlanetType.GasGiant);
        AtmosphereSample deep = AtmosphereModel.Sample(gas, -1e9);
        Assert.True(double.IsFinite(deep.DensityKgM3));
        Assert.True(double.IsFinite(deep.PressureKPa));
        Assert.True(deep.DensityKgM3 > 0.0);
        Assert.Throws<ArgumentNullException>(() => AtmosphereModel.Sample(null!, 0.0));
        Assert.Throws<ArgumentNullException>(() => AtmosphereModel.TemperatureAt(null!, 0.0));
        Assert.Throws<ArgumentNullException>(() => AtmosphereModel.PressureAt(null!, 0.0));
        Assert.Throws<ArgumentNullException>(() => AtmosphereModel.DensityAt(null!, 0.0));
        Assert.Throws<ArgumentNullException>(() => AtmosphereModel.LayerAt(null!, 0.0));
        Assert.Throws<ArgumentNullException>(() => AtmosphereModel.SurfaceInfluence01(null!, 0.0));
    }
}
