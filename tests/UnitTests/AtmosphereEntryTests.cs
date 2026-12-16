using System;
using DarkSpace.Core.Atmosphere;
using DarkSpace.Core.Data;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты непрерывной модели входа в атмосферу: нагрев, напор, абляция, урон и безвоздушные миры.</summary>
public sealed class AtmosphereEntryTests
{
    [Fact]
    public void Heating_IsMonotonicInSpeed_DensityAndAngle()
    {
        AtmosphereProfile earth = AtmosphereProfile.DefaultFor(PlanetType.Oceanic);
        double altitude = 30.0;
        double angle = 60.0;

        double previous = -1.0;
        foreach (double speed in new[] { 0.5, 1.0, 2.0, 4.0, 8.0, 12.0 })
        {
            AtmosphericEntrySample sample = AtmosphericEntryModel.Sample(earth, altitude, speed, angle);
            Assert.True(sample.HeatFluxWPerM2 > previous, $"Нагрев не вырос при скорости {speed}");
            Assert.True(sample.DynamicPressureKPa > 0.0);
            Assert.True(sample.DecelerationMps2 > 0.0);
            previous = sample.HeatFluxWPerM2;
        }

        previous = -1.0;
        foreach (double h in new[] { 100.0, 60.0, 40.0, 20.0, 5.0, 0.0 })
        {
            AtmosphericEntrySample sample = AtmosphericEntryModel.Sample(earth, h, 3.0, angle);
            Assert.True(sample.DensityKgM3 >= 0.0);
            Assert.True(sample.HeatFluxWPerM2 >= previous, $"Нагрев не вырос при снижении к {h} км");
            previous = sample.HeatFluxWPerM2;
        }

        previous = -1.0;
        for (double gamma = -90.0; gamma <= 90.0; gamma += 15.0)
        {
            AtmosphericEntrySample sample = AtmosphericEntryModel.Sample(earth, 30.0, 4.0, gamma);
            Assert.True(sample.HeatFluxWPerM2 >= previous, $"Нагрев не вырос при угле {gamma}");
            Assert.InRange(sample.AngleFactor, AtmosphericEntryModel.AngleFloor, 1.0);
            previous = sample.HeatFluxWPerM2;
        }

        AtmosphereTestKit.AssertClose(AtmosphericEntryModel.AngleFloor, AtmosphericEntryModel.AngleFactor(-90.0), 1e-12);
        AtmosphereTestKit.AssertClose(1.0, AtmosphericEntryModel.AngleFactor(90.0), 1e-12);
        AtmosphereTestKit.AssertClose(0.575, AtmosphericEntryModel.AngleFactor(0.0), 1e-12);
    }

    [Fact]
    public void DynamicPressure_AndHeatFlux_FollowSquareAndCubeLaws()
    {
        AtmosphereProfile earth = AtmosphereProfile.DefaultFor(PlanetType.Oceanic);
        AtmosphericEntrySample slow = AtmosphericEntryModel.Sample(earth, 25.0, 2.0, 45.0);
        AtmosphericEntrySample fast = AtmosphericEntryModel.Sample(earth, 25.0, 4.0, 45.0);

        AtmosphereTestKit.AssertClose(4.0, fast.DynamicPressureKPa / slow.DynamicPressureKPa, 1e-9);
        AtmosphereTestKit.AssertClose(8.0, fast.HeatFluxWPerM2 / slow.HeatFluxWPerM2, 1e-9);
        AtmosphereTestKit.AssertClose(4.0, fast.DecelerationMps2 / slow.DecelerationMps2, 1e-9);
        AtmosphereTestKit.AssertClose(fast.DecelerationMps2 / 9.80665, fast.GForce, 1e-9);

        double expectedHeat = earth.EntryHeatCoefficient
            * AtmosphereModel.DensityAt(earth, 25.0)
            * Math.Pow(4000.0, 3.0)
            * AtmosphericEntryModel.AngleFactor(45.0);
        AtmosphereTestKit.AssertClose(expectedHeat, fast.HeatFluxWPerM2, 1e-9);

        AtmosphereProfile doubledCoefficient = earth with { EntryHeatCoefficient = earth.EntryHeatCoefficient * 2.0 };
        AtmosphericEntrySample doubled = AtmosphericEntryModel.Sample(doubledCoefficient, 25.0, 4.0, 45.0);
        AtmosphereTestKit.AssertClose(fast.HeatFluxWPerM2 * 2.0, doubled.HeatFluxWPerM2, 1e-9);

        double expectedQ = 0.5 * AtmosphereModel.DensityAt(earth, 25.0) * Math.Pow(4000.0, 2.0) / 1000.0;
        AtmosphereTestKit.AssertClose(expectedQ, fast.DynamicPressureKPa, 1e-9);
    }

    [Fact]
    public void AblationAndHullDamage_UseSmoothThresholds()
    {
        ShipAtmosphereProfile ship = ShipAtmosphereProfile.Default;
        AtmosphereProfile earth = AtmosphereProfile.DefaultFor(PlanetType.Oceanic);

        // Подберём скорость так, чтобы тепловой поток был около порога абляции.
        double heatAt3 = AtmosphericEntryModel.Sample(earth, 25.0, 3.0, 90.0).HeatFluxWPerM2;
        double scale = Math.Cbrt(ship.AblationThresholdWPerM2 / heatAt3);
        double thresholdSpeed = 3.0 * scale * 0.9;
        AtmosphericEntrySample below = AtmosphericEntryModel.Sample(earth, 25.0, thresholdSpeed, 90.0);
        Assert.False(below.IsAblating);
        Assert.Equal(0.0, below.AblationRateKgPerS);
        Assert.Equal(0.0, below.HullDamagePerSec);
        Assert.False(below.IsOverheating);

        AtmosphericEntrySample above = AtmosphericEntryModel.Sample(earth, 25.0, thresholdSpeed * 1.2, 90.0);
        Assert.True(above.IsAblating);
        Assert.True(above.AblationRateKgPerS > 0.0);

        AtmosphericEntrySample high = AtmosphericEntryModel.Sample(earth, 20.0, 10.0, 90.0);
        Assert.True(high.IsAblating);
        Assert.True(high.IsOverheating);
        Assert.True(high.HullDamagePerSec > 0.0);
        Assert.True(high.AblationRateKgPerS > above.AblationRateKgPerS);
        Assert.True(high.PlasmaGlow01 > 0.5);

        // Абляция пропорциональна площади и обратно пропорциональна энергии абляции.
        ShipAtmosphereProfile bigArea = ship with { HullAreaM2 = ship.HullAreaM2 * 2.0 };
        AtmosphericEntrySample bigAreaSample = AtmosphericEntryModel.Sample(earth, bigArea, 20.0, 10.0, 90.0);
        AtmosphereTestKit.AssertClose(high.AblationRateKgPerS * 2.0, bigAreaSample.AblationRateKgPerS, 1e-9);

        ShipAtmosphereProfile strongAblator = ship with { AblationEnergyJPerKg = ship.AblationEnergyJPerKg * 2.0 };
        AtmosphericEntrySample strongSample = AtmosphericEntryModel.Sample(earth, strongAblator, 20.0, 10.0, 90.0);
        AtmosphereProfile plain = earth;
        AtmosphericEntrySample plainHigh = AtmosphericEntryModel.Sample(plain, 20.0, 10.0, 90.0);
        AtmosphereTestKit.AssertClose(high.AblationRateKgPerS * 0.5, strongSample.AblationRateKgPerS, 1e-9);
        Assert.True(plainHigh.AblationRateKgPerS > 0.0);

        // Непрерывность на пороге: малое превышение — малая скорость абляции (нет ступеньки).
        double minus = 3.0 * Math.Cbrt((ship.AblationThresholdWPerM2 - 1.0) / heatAt3);
        double plus = 3.0 * Math.Cbrt((ship.AblationThresholdWPerM2 + 1.0) / heatAt3);
        AtmosphericEntrySample justBelow = AtmosphericEntryModel.Sample(earth, 25.0, minus, 90.0);
        AtmosphericEntrySample justAbove = AtmosphericEntryModel.Sample(earth, 25.0, plus, 90.0);
        Assert.False(justBelow.IsAblating);
        Assert.True(justAbove.IsAblating);
        Assert.True(justAbove.AblationRateKgPerS < 1e-6);
    }

    [Fact]
    public void AirlessWorld_HasZeroEntryHeat_WhileThinIceHeatsFarLessThanEarth()
    {
        AtmosphereProfile rocky = AtmosphereProfile.DefaultFor(PlanetType.Rocky);
        foreach (double altitude in new[] { 0.0, 10.0, 50.0 })
        {
            foreach (double speed in new[] { 0.0, 3.0, 12.0 })
            {
                foreach (double angle in new[] { -45.0, 0.0, 45.0, 90.0 })
                {
                    AtmosphericEntrySample sample = AtmosphericEntryModel.Sample(rocky, altitude, speed, angle);
                    Assert.Equal(0.0, sample.DensityKgM3);
                    Assert.Equal(0.0, sample.PressureKPa);
                    Assert.Equal(0.0, sample.HeatFluxWPerM2);
                    Assert.Equal(0.0, sample.DynamicPressureKPa);
                    Assert.Equal(0.0, sample.AblationRateKgPerS);
                    Assert.Equal(0.0, sample.HullDamagePerSec);
                    Assert.Equal(0.0, sample.DecelerationMps2);
                    Assert.Equal(0.0, sample.Turbulence01);
                    Assert.Equal(0.0, sample.PlasmaGlow01);
                    Assert.False(sample.InAtmosphere);
                    Assert.Equal(AtmosphereLayerKind.Space, sample.Layer);
                    Assert.False(sample.IsAblating);
                    Assert.False(sample.IsOverheating);
                }
            }
        }

        AtmosphereProfile ice = AtmosphereProfile.DefaultFor(PlanetType.Ice);
        AtmosphereProfile earth = AtmosphereProfile.DefaultFor(PlanetType.Oceanic);
        AtmosphericEntrySample iceSample = AtmosphericEntryModel.Sample(ice, 0.0, 3.0, 60.0);
        AtmosphericEntrySample earthSample = AtmosphericEntryModel.Sample(earth, 30.0, 3.0, 60.0);
        Assert.True(iceSample.HeatFluxWPerM2 > 0.0);
        Assert.True(iceSample.HeatFluxWPerM2 < earthSample.HeatFluxWPerM2 * 0.1);
        Assert.Equal(0.0, iceSample.HullDamagePerSec);
        Assert.Equal(0.0, iceSample.AblationRateKgPerS);
    }

    [Fact]
    public void Overloads_ByTypePlanetAndRadius_AreConsistent()
    {
        PlanetData planet = AtmosphereTestKit.Planet(PlanetType.Oceanic, 15.0, 1.0);
        AtmosphereProfile profile = AtmosphereProfile.DefaultFor(PlanetType.Oceanic);
        AtmosphericEntrySample byProfile = AtmosphericEntryModel.Sample(profile, 35.0, 4.0, 50.0);
        AtmosphericEntrySample byType = AtmosphericEntryModel.Sample(PlanetType.Oceanic, 35.0, 4.0, 50.0);
        Assert.Equal(byProfile, byType);

        AtmosphericEntrySample byPlanet = AtmosphericEntryModel.Sample(planet, 35.0, 4.0, 50.0);
        AtmosphereProfile fromPlanet = AtmosphereProfile.FromPlanet(planet);
        AtmosphericEntrySample fromPlanetSample = AtmosphericEntryModel.Sample(fromPlanet, 35.0, 4.0, 50.0);
        Assert.Equal(fromPlanetSample, byPlanet);
        Assert.Equal(fromPlanetSample.HeatFluxWPerM2, AtmosphericEntryModel.Sample(planet, ShipAtmosphereProfile.Default, 35.0, 4.0, 50.0).HeatFluxWPerM2);

        AtmosphericEntrySample atRadius = AtmosphericEntryModel.SampleAtRadius(profile, 35.0 + 6371.0, 6371.0, 4.0, 50.0);
        Assert.Equal(byProfile, atRadius);
        AtmosphericEntrySample atRadiusWithShip = AtmosphericEntryModel.SampleAtRadius(profile, ShipAtmosphereProfile.Default, 35.0 + 6371.0, 6371.0, 4.0, 50.0);
        Assert.Equal(byProfile, atRadiusWithShip);

        Assert.Throws<ArgumentNullException>(() => AtmosphericEntryModel.Sample((AtmosphereProfile)null!, 0.0, 1.0, 0.0));
        Assert.Throws<ArgumentNullException>(() => AtmosphericEntryModel.Sample(profile, null!, 0.0, 1.0, 0.0));
        Assert.Throws<ArgumentNullException>(() => AtmosphericEntryModel.Sample((PlanetData)null!, 0.0, 1.0, 0.0));
        Assert.Throws<ArgumentNullException>(() => AtmosphericEntryModel.Sample(planet, null!, 0.0, 1.0, 0.0));
    }

    [Fact]
    public void GasGiantHeating_GrowsWithDepth_AndInputsAreSanitized()
    {
        AtmosphereProfile gas = AtmosphereProfile.DefaultFor(PlanetType.GasGiant);
        AtmosphericEntrySample high = AtmosphericEntryModel.Sample(gas, 200.0, 5.0, 60.0);
        AtmosphericEntrySample surface = AtmosphericEntryModel.Sample(gas, 0.0, 5.0, 60.0);
        AtmosphericEntrySample deep = AtmosphericEntryModel.Sample(gas, -40.0, 5.0, 60.0);
        Assert.True(surface.DensityKgM3 > high.DensityKgM3);
        Assert.True(deep.DensityKgM3 > surface.DensityKgM3);
        Assert.True(surface.HeatFluxWPerM2 > high.HeatFluxWPerM2);
        Assert.True(deep.HeatFluxWPerM2 > surface.HeatFluxWPerM2);
        Assert.True(deep.DynamicPressureKPa > surface.DynamicPressureKPa);

        AtmosphereProfile earth = AtmosphereProfile.DefaultFor(PlanetType.Oceanic);
        AtmosphericEntrySample clamped = AtmosphericEntryModel.Sample(earth, double.NaN, -50.0, 500.0);
        Assert.Equal(0.0, clamped.RelativeSpeedKmPerSec);
        Assert.Equal(0.0, clamped.HeatFluxWPerM2);
        Assert.Equal(90.0, clamped.FlightPathAngleDeg);
        Assert.True(double.IsFinite(clamped.DensityKgM3));

        AtmosphericEntrySample turbulent = AtmosphericEntryModel.Sample(earth, 10.0, 5.0, 90.0);
        Assert.InRange(turbulent.Turbulence01, 0.0, 1.0);
        Assert.True(turbulent.Turbulence01 > 0.0);
    }

    [Fact]
    public void StepWithDeltaTime_IntegratesEntryDamageAndIgnoresZeroDelta()
    {
        AtmosphereProfile earth = AtmosphereProfile.DefaultFor(PlanetType.Oceanic);
        PlanetHazardState initial = PlanetHazardState.Initial(ShipAtmosphereProfile.Default);
        PlanetHazardStep zero = AtmosphericEntryModel.Step(earth, ShipAtmosphereProfile.Default, initial, 20.0, 10.0, 90.0, 0.0);
        Assert.Equal(initial, zero.State);

        PlanetHazardStep gentle = AtmosphericEntryModel.Step(earth, ShipAtmosphereProfile.Default, initial, 45.0, 2.0, 30.0, 1.0);
        Assert.False(gentle.State.IsDestroyed);
        Assert.Equal(1.0, gentle.State.HullIntegrity01);
        Assert.True(gentle.State.ElapsedSeconds > 0.0);

        PlanetHazardStep harsh = AtmosphericEntryModel.Step(earth, ShipAtmosphereProfile.Default, initial, 20.0, 12.0, 90.0, 1.0);
        Assert.True(harsh.State.IsDestroyed || harsh.State.HullIntegrity01 < 1.0);
        Assert.True(harsh.State.AblatorMassKg < initial.AblatorMassKg);

        AtmosphericEntrySample sample = AtmosphericEntryModel.Sample(earth, 20.0, 12.0, 90.0);
        PlanetHazardStep byOverload = AtmosphericEntryModel.Step(
            AtmosphereTestKit.Planet(PlanetType.Oceanic, 15.0, 1.0),
            ShipAtmosphereProfile.Default,
            initial,
            20.0,
            12.0,
            90.0,
            1.0);
        Assert.True(sample.IsOverheating);
        Assert.True(byOverload.State.AblatorMassKg < initial.AblatorMassKg);
        Assert.True(byOverload.State.HullIntegrity01 < 1.0);
    }
}
