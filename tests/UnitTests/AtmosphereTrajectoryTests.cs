using System;
using System.Collections.Generic;
using DarkSpace.Core.Atmosphere;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Planets;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты бесшовной траектории снижения, рельефа, ухода на второй круг и непрерывности.</summary>
public sealed class AtmosphereTrajectoryTests
{
    private static LandingSite ResolveSite(PlanetData planet, Vector3D direction)
    {
        double radiusAu = ScaleModelV2.PlanetRadiusAu(planet.Type);
        var body = new SystemBody(0, null!, planet, radiusAu);
        return LandingSiteGenerator.Resolve(body, direction);
    }

    private static PlanetData EarthPlanet()
        => AtmosphereTestKit.Planet(PlanetType.Oceanic, 15.0, 1.0, 12345UL);

    private static LandingSite EarthSite(PlanetData planet)
        => ResolveSite(planet, SurfaceGeometry.DirectionFromLatLon(40.0, 30.0));

    [Fact]
    public void SurfaceGeometry_UsesTerrainSeedAndComputesCoordinatesAndAltitude()
    {
        PlanetData planet = EarthPlanet();
        const double radiusKm = 6371.0;
        Vector3D direction = new(0.3, 0.4, 0.86);

        SurfacePoint surface = SurfaceGeometry.Resolve(planet, radiusKm, direction);
        double expectedElevation = PlanetTerrain.ElevationKm(planet, direction);
        AtmosphereTestKit.AssertClose(1.0, surface.Direction.Length, 1e-12);
        AtmosphereTestKit.AssertClose(expectedElevation, surface.TerrainElevationKm, 1e-12);
        AtmosphereTestKit.AssertClose(radiusKm + expectedElevation, surface.SurfaceRadiusKm, 1e-12);
        AtmosphereTestKit.AssertClose(surface.SurfaceRadiusKm, surface.PositionKm.Length, 1e-12);
        Assert.InRange(surface.LatitudeDeg, -90.0, 90.0);
        Assert.InRange(surface.LongitudeDeg, -180.0, 180.0);
        AtmosphereTestKit.AssertClose(Math.Asin(Math.Clamp(surface.Direction.Z, -1.0, 1.0)) * 180.0 / Math.PI, surface.LatitudeDeg, 1e-12);

        double centerDistance = surface.SurfaceRadiusKm + 12.5;
        AtmosphereTestKit.AssertClose(12.5, SurfaceGeometry.AltitudeAboveTerrainKm(planet, radiusKm, direction, centerDistance), 1e-12);
        Vector3D above = SurfaceGeometry.PositionAboveTerrainKm(planet, radiusKm, direction, 12.5);
        AtmosphereTestKit.AssertClose(surface.SurfaceRadiusKm + 12.5, above.Length, 1e-12);
        AtmosphereTestKit.AssertClose(0.0, SurfaceGeometry.AltitudeAboveTerrainKm(planet, radiusKm, direction, surface.SurfaceRadiusKm), 1e-12);

        SurfacePoint fallback = SurfaceGeometry.Resolve(planet, radiusKm, Vector3D.Zero);
        AtmosphereTestKit.AssertClose(1.0, fallback.Direction.Length, 1e-12);
        AtmosphereTestKit.AssertClose(1.0, fallback.Direction.Z, 1e-12);

        Vector3D fromLatLon = SurfaceGeometry.DirectionFromLatLon(40.0, 30.0);
        AtmosphereTestKit.AssertClose(1.0, fromLatLon.Length, 1e-12);
        SurfacePoint atSite = SurfaceGeometry.Resolve(planet, radiusKm, fromLatLon);
        AtmosphereTestKit.AssertClose(40.0, atSite.LatitudeDeg, 1e-9);
        AtmosphereTestKit.AssertClose(30.0, atSite.LongitudeDeg, 1e-9);

        Assert.Throws<ArgumentOutOfRangeException>(() => SurfaceGeometry.Resolve(planet, 0.0, direction));
        Assert.Throws<ArgumentOutOfRangeException>(() => SurfaceGeometry.Resolve(planet, -5.0, direction));
        Assert.Throws<ArgumentOutOfRangeException>(() => SurfaceGeometry.Resolve(planet, double.NaN, direction));
        Assert.Throws<ArgumentNullException>(() => SurfaceGeometry.Resolve(null!, radiusKm, direction));
    }

    [Fact]
    public void LandingTrajectory_IsContinuous_MonotonicAndLandsOnSurface()
    {
        PlanetData planet = EarthPlanet();
        LandingSite site = EarthSite(planet);
        var trajectory = LandingTrajectory.ForPlanet(planet, site);

        Assert.False(trajectory.IsGoAround);
        Assert.Equal(90.0, trajectory.DurationSeconds);
        Assert.Equal(6371.0, trajectory.PlanetRadiusKm);
        Assert.True(trajectory.Atmosphere.HasAtmosphere);

        SeamlessLandingState start = trajectory.Sample(0.0);
        AtmosphereTestKit.AssertClose(100.0, start.AltitudeKm, 1e-12);
        Assert.Equal(SeamlessFlightPhase.Orbital, start.Phase);
        Assert.Equal(0.0, start.SpeedKmPerSec);
        AtmosphereTestKit.AssertClose(0.0, start.HorizontalSpeedKmPerSec, 1e-12);
        AtmosphereTestKit.AssertClose(site.LatitudeDeg, start.LatitudeDeg, 1e-9);
        AtmosphereTestKit.AssertClose(site.LongitudeDeg, start.LongitudeDeg, 1e-9);
        AtmosphereTestKit.AssertClose(site.ElevationKm, start.TerrainElevationKm, 1e-12);
        AtmosphereTestKit.AssertClose(start.SurfaceRadiusKm, 6371.0 + start.TerrainElevationKm, 1e-12);
        AtmosphereTestKit.AssertClose(start.SurfaceRadiusKm + start.AltitudeKm, start.CenterRadiusKm, 1e-12);
        AtmosphereTestKit.AssertClose(start.CenterRadiusKm, start.PositionKm.Length, 1e-12);
        Assert.False(start.IsDestroyed);

        SeamlessLandingState middle = trajectory.Sample(45.0);
        AtmosphereTestKit.AssertClose(50.0, middle.AltitudeKm, 1e-9);
        Assert.True(middle.SpeedKmPerSec > 1.0);
        Assert.True(middle.VerticalSpeedKmPerSec > 0.0);
        Assert.True(middle.FlightPathAngleDeg > 45.0);
        Assert.True(middle.HeatFluxWPerM2 > 0.0);
        Assert.True(middle.DynamicPressureKPa > 0.0);
        Assert.True(middle.GForce > 0.0);

        SeamlessLandingState landed = trajectory.Sample(90.0);
        Assert.Equal(SeamlessFlightPhase.Landed, landed.Phase);
        AtmosphereTestKit.AssertClose(0.0, landed.AltitudeKm, 1e-12);
        AtmosphereTestKit.AssertClose(0.0, landed.SpeedKmPerSec, 1e-12);
        AtmosphereTestKit.AssertClose(0.0, landed.VerticalSpeedKmPerSec, 1e-12);
        AtmosphereTestKit.AssertClose(0.0, landed.FlightPathAngleDeg, 1e-12);
        AtmosphereTestKit.AssertClose(landed.SurfaceRadiusKm, landed.CenterRadiusKm, 1e-12);
        AtmosphereTestKit.AssertClose(site.Direction.X, landed.Direction.X, 1e-9);
        AtmosphereTestKit.AssertClose(site.Direction.Y, landed.Direction.Y, 1e-9);
        AtmosphereTestKit.AssertClose(site.Direction.Z, landed.Direction.Z, 1e-9);
        Assert.False(landed.IsDestroyed);
        Assert.Equal(1.0, landed.HullIntegrity01);
        Assert.True(landed.HullTemperatureK < trajectory.Ship.MaxHullTemperatureK);
        Assert.True(landed.AblatorMassKg < trajectory.Ship.AblatorMassKg);
        Assert.True(landed.AblatorMassKg > 0.0);

        // Время клампится: после касания состояние то же, что в момент касания; отрицательное — старт.
        SeamlessLandingState later = trajectory.Sample(500.0);
        Assert.Equal(landed, later);
        SeamlessLandingState negative = trajectory.Sample(-25.0);
        Assert.Equal(start, negative);

        // Монотонная высота, непрерывность полей и монотонная последовательность фаз.
        const double dt = 0.05;
        SeamlessLandingState previous = trajectory.Sample(0.0);
        var phases = new List<SeamlessFlightPhase> { previous.Phase };
        double maxSpeed = 0.0;
        double maxAltitudeStep = 0.0;
        double maxTemperatureStep = 0.0;
        double maxHeat = 0.0;
        for (double t = dt; t <= trajectory.DurationSeconds + 1e-9; t += dt)
        {
            SeamlessLandingState current = trajectory.Sample(Math.Min(t, trajectory.DurationSeconds));
            Assert.True(current.AltitudeKm <= previous.AltitudeKm + 1e-9, $"Высота выросла на t={t}");
            Assert.True(double.IsFinite(current.HullTemperatureK));
            Assert.True(double.IsFinite(current.HeatFluxWPerM2));
            maxSpeed = Math.Max(maxSpeed, current.SpeedKmPerSec);
            maxAltitudeStep = Math.Max(maxAltitudeStep, Math.Abs(current.AltitudeKm - previous.AltitudeKm));
            maxTemperatureStep = Math.Max(maxTemperatureStep, Math.Abs(current.HullTemperatureK - previous.HullTemperatureK));
            maxHeat = Math.Max(maxHeat, current.HeatFluxWPerM2);
            if (current.Phase != phases[^1])
            {
                phases.Add(current.Phase);
                Assert.True((int)current.Phase > (int)phases[^2], $"Фаза откатилась: {phases[^2]} → {current.Phase}");
            }

            previous = current;
        }

        Assert.Contains(SeamlessFlightPhase.Entry, phases);
        Assert.Contains(SeamlessFlightPhase.Descent, phases);
        Assert.Contains(SeamlessFlightPhase.Approach, phases);
        Assert.Contains(SeamlessFlightPhase.Touchdown, phases);
        Assert.Contains(SeamlessFlightPhase.Landed, phases);
        Assert.True(maxAltitudeStep <= maxSpeed * dt * 1.5 + 1e-3, $"Скачок высоты {maxAltitudeStep} при maxSpeed {maxSpeed}");
        Assert.True(maxTemperatureStep < 5.0, $"Скачок температуры корпуса {maxTemperatureStep} К за {dt} с");
        Assert.True(maxHeat > trajectory.Ship.AblationThresholdWPerM2);
        Assert.True(maxHeat < trajectory.Ship.MaxHeatFluxWPerM2);
    }

    [Fact]
    public void GoAround_MatchesBaseUntilAbort_ThenClimbsContinuously()
    {
        PlanetData planet = EarthPlanet();
        LandingSite site = EarthSite(planet);
        var baseTrajectory = LandingTrajectory.ForPlanet(planet, site);
        const double abort = 40.0;
        const double climb = 20.0;
        const double targetAltitude = 120.0;
        LandingTrajectory goAround = baseTrajectory.CreateGoAround(abort, climb, targetAltitude);

        Assert.True(goAround.IsGoAround);
        Assert.Equal(abort, goAround.AbortTimeSeconds);
        Assert.Equal(abort + climb, goAround.DurationSeconds);

        SeamlessLandingState baseAtAbort = baseTrajectory.Sample(abort);
        SeamlessLandingState goAtAbort = goAround.Sample(abort);
        Assert.Equal(SeamlessFlightPhase.GoAround, goAtAbort.Phase);
        Assert.True(goAtAbort.IsGoAround);
        AtmosphereTestKit.AssertClose(baseAtAbort.AltitudeKm, goAtAbort.AltitudeKm, 1e-12);
        AtmosphereTestKit.AssertClose(baseAtAbort.SpeedKmPerSec, goAtAbort.SpeedKmPerSec, 1e-9);
        AtmosphereTestKit.AssertClose(baseAtAbort.HeatFluxWPerM2, goAtAbort.HeatFluxWPerM2, 1e-9);
        AtmosphereTestKit.AssertClose(baseAtAbort.Direction.X, goAtAbort.Direction.X, 1e-12);
        Assert.True(Math.Abs(baseAtAbort.HullTemperatureK - goAtAbort.HullTemperatureK) < 0.1);

        SeamlessLandingState beforeAbort = goAround.Sample(abort - 0.001);
        SeamlessLandingState afterAbort = goAround.Sample(abort + 0.001);
        Assert.Equal(SeamlessFlightPhase.GoAround, afterAbort.Phase);
        Assert.True(Math.Abs(beforeAbort.AltitudeKm - afterAbort.AltitudeKm) < 0.01);
        Assert.True(Math.Abs(beforeAbort.SpeedKmPerSec - afterAbort.SpeedKmPerSec) < 0.02);

        // До точки прерывания траектория совпадает с базовой.
        foreach (double t in new[] { 10.0, 25.0, 39.5 })
        {
            SeamlessLandingState baseState = baseTrajectory.Sample(t);
            SeamlessLandingState goState = goAround.Sample(t);
            AtmosphereTestKit.AssertClose(baseState.AltitudeKm, goState.AltitudeKm, 1e-12);
            AtmosphereTestKit.AssertClose(baseState.SpeedKmPerSec, goState.SpeedKmPerSec, 1e-9);
            Assert.True(Math.Abs(baseState.HullTemperatureK - goState.HullTemperatureK) < 1e-6);
        }

        SeamlessLandingState climbing = goAround.Sample(abort + climb * 0.5);
        Assert.True(climbing.AltitudeKm > goAtAbort.AltitudeKm);
        Assert.Equal(SeamlessFlightPhase.GoAround, climbing.Phase);
        Assert.True(climbing.VerticalSpeedKmPerSec < 0.0);

        SeamlessLandingState end = goAround.Sample(goAround.DurationSeconds);
        AtmosphereTestKit.AssertClose(targetAltitude, end.AltitudeKm, 1e-9);
        AtmosphereTestKit.AssertClose(0.0, end.SpeedKmPerSec, 1e-9);
        Assert.Equal(SeamlessFlightPhase.Orbital, end.Phase);
        Assert.False(end.IsDestroyed);
        Assert.Equal(1.0, end.HullIntegrity01);
        Assert.True(end.HeatFluxWPerM2 < baseTrajectory.Sample(goAround.DurationSeconds).HeatFluxWPerM2);
        Assert.Equal(end, goAround.Sample(goAround.DurationSeconds + 100.0));

        Assert.Throws<InvalidOperationException>(() => goAround.CreateGoAround(5.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => baseTrajectory.CreateGoAround(-1.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => baseTrajectory.CreateGoAround(90.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => baseTrajectory.CreateGoAround(double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => baseTrajectory.CreateGoAround(10.0, 0.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => baseTrajectory.CreateGoAround(10.0, -5.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => baseTrajectory.CreateGoAround(10.0, 10.0, -1.0));
    }

    [Fact]
    public void Trajectory_Deterministic_ControlsAffectHullTemperature_AndOptionsAreValidated()
    {
        PlanetData volcano = AtmosphereTestKit.Planet(PlanetType.Volcanic, 400.0, 0.66, 777UL);
        LandingSite site = ResolveSite(volcano, SurfaceGeometry.DirectionFromLatLon(10.0, 20.0));
        var optionsNone = new LandingTrajectoryOptions
        {
            StartAltitudeKm = 10.0,
            DurationSeconds = 30.0,
            Controls = EnvironmentalControls.None,
        };
        var optionsCooling = optionsNone with { Controls = new EnvironmentalControls(CoolingActive: true, ThermalInsulation: true) };

        var first = LandingTrajectory.ForPlanet(volcano, site, options: optionsNone);
        var second = LandingTrajectory.ForPlanet(volcano, site, options: optionsNone);
        foreach (double t in new[] { 0.0, 5.0, 15.0, 25.0, 30.0 })
        {
            Assert.Equal(first.Sample(t), second.Sample(t));
        }

        var cooled = LandingTrajectory.ForPlanet(volcano, site, options: optionsCooling);
        SeamlessLandingState hotState = first.Sample(30.0);
        SeamlessLandingState coolState = cooled.Sample(30.0);
        Assert.False(hotState.IsDestroyed);
        Assert.False(coolState.IsDestroyed);
        Assert.True(coolState.HullTemperatureK < hotState.HullTemperatureK);
        Assert.True(hotState.HullTemperatureK > 293.15);

        // Ненулевое стартовое направление плавно доворачивается к площадке.
        LandingSite earthSite = EarthSite(EarthPlanet());
        Vector3D startDirection = new Vector3D(
            earthSite.Direction.X + 0.0005,
            earthSite.Direction.Y - 0.0005,
            earthSite.Direction.Z).Normalized();
        var rotating = LandingTrajectory.ForPlanet(
            EarthPlanet(),
            earthSite,
            options: new LandingTrajectoryOptions
            {
                StartDirection = startDirection,
                ApproachFraction = 1.0,
                DurationSeconds = 30.0,
                StartAltitudeKm = 50.0,
            });
        SeamlessLandingState rotateStart = rotating.Sample(0.0);
        SeamlessLandingState rotateEnd = rotating.Sample(rotating.DurationSeconds);
        Assert.True(Vector3D.Dot(rotateStart.Direction, startDirection) > 0.9999);
        Assert.True(Vector3D.Dot(rotateEnd.Direction, earthSite.Direction) > 0.9999);
        Assert.True(rotating.Sample(5.0).HorizontalSpeedKmPerSec > 0.0);
        Assert.True(rotating.Sample(5.0).HorizontalSpeedKmPerSec < rotating.Sample(5.0).SpeedKmPerSec);

        Assert.Throws<ArgumentOutOfRangeException>(() => LandingTrajectory.ForPlanet(
            EarthPlanet(),
            EarthSite(EarthPlanet()),
            options: new LandingTrajectoryOptions { DurationSeconds = 0.0 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => LandingTrajectory.ForPlanet(
            EarthPlanet(),
            EarthSite(EarthPlanet()),
            options: new LandingTrajectoryOptions { DurationSeconds = -3.0 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new LandingTrajectory(EarthPlanet(), 0.0, EarthSite(EarthPlanet())));
        Assert.Throws<ArgumentNullException>(() => new LandingTrajectory(null!, 6371.0, EarthSite(EarthPlanet())));
    }
}
