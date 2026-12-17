using System;
using System.Collections.Generic;
using DarkSpace.Core.Systems.MultiStar;
using Xunit;

namespace DarkSpace.Tests.Unit;

public sealed class MultiStarEclipseTests
{
    [Fact]
    public void CanEclipse_TrueForEdgeOnFalseForFaceOnOrWideTiltedOrbit()
    {
        MultiStarOrbit edgeOn = MakeBinary(0.2, 0.0, Math.PI * 0.5).Orbits[0];
        double radiusAu = MultiStarCatalog.SolarRadiusAu;
        Assert.True(MultiStarEclipses.CanEclipse(edgeOn, radiusAu, radiusAu));

        MultiStarOrbit faceOn = MakeBinary(0.2, 0.0, 0.0).Orbits[0];
        Assert.False(MultiStarEclipses.CanEclipse(faceOn, radiusAu, radiusAu));

        MultiStarOrbit tilted = MakeBinary(0.2, 0.0, 0.8).Orbits[0];
        Assert.False(MultiStarEclipses.CanEclipse(tilted, radiusAu, radiusAu));

        Assert.False(MultiStarEclipses.CanEclipse(edgeOn, 0.0, radiusAu));
        Assert.False(MultiStarEclipses.CanEclipse(edgeOn, radiusAu, double.NaN));
    }

    [Fact]
    public void CircularEdgeOnBinary_ScheduleIsOrderedPeriodicAndAlternatesEclipses()
    {
        MultiStarSystem system = MakeBinary(0.2, 0.0, Math.PI * 0.5);
        MultiStarOrbit orbit = system.Orbits[0];
        double period = orbit.PeriodSeconds;
        List<MultiStarEclipseEvent> events = MultiStarEclipses.ComputeSchedule(system, 0.0, 2.5 * period, 32);

        Assert.Equal(5, events.Count);
        for (int i = 0; i < events.Count; i++)
        {
            MultiStarEclipseEvent e = events[i];
            double expectedPeak = ((0.25 + (0.5 * i)) * period);
            Assert.Equal(expectedPeak, e.PeakSeconds, 3);
            Assert.True(e.StartSeconds < e.PeakSeconds && e.PeakSeconds < e.EndSeconds);
            Assert.Equal(e.EndSeconds - e.StartSeconds, e.DurationSeconds, 9);
            Assert.True(e.DurationSeconds > 0.0);
            Assert.InRange(e.DimmingFraction, 0.4999, 0.5001);
            Assert.Equal(0.0, e.ImpactParameterAu, 12);
            Assert.Equal(0.2, e.ConjunctionSeparationAu, 10);
            Assert.True(e.IsTotal);
            Assert.False(e.IsAnnular);
            Assert.Equal(0, e.OrbitIndex);
            Assert.Equal("AB", e.OrbitId);
            // Для равных звёзд фронт/бэк и тип зависят от соединения.
            if (i % 2 == 0)
            {
                Assert.Equal(1, e.FrontStarIndex);
                Assert.Equal(0, e.BackStarIndex);
                Assert.Equal(EclipseEventKind.Primary, e.Kind);
            }
            else
            {
                Assert.Equal(0, e.FrontStarIndex);
                Assert.Equal(1, e.BackStarIndex);
                Assert.Equal(EclipseEventKind.Secondary, e.Kind);
            }

            if (i > 0)
            {
                Assert.True(events[i - 1].PeakSeconds < e.PeakSeconds);
                Assert.Equal(period * 0.5, e.PeakSeconds - events[i - 1].PeakSeconds, 3);
                Assert.NotEqual(events[i - 1].Kind, e.Kind);
            }
        }
    }

    [Fact]
    public void EccentricBinary_PrimaryEclipseIsDeeperThanSecondary()
    {
        const double a = 0.2;
        const double e = 0.3;
        double radiusSum = 2.0 * MultiStarCatalog.SolarRadiusAu;
        double cosInclination = 0.2 * radiusSum / (a * (1.0 + e));
        double inclination = Math.Acos(cosInclination);
        MultiStarSystem system = MakeBinary(a, e, inclination, Math.PI * 0.5, 0.0, luminosity0: 5.0, luminosity1: 1.0);
        double period = system.Orbits[0].PeriodSeconds;
        List<MultiStarEclipseEvent> events = MultiStarEclipses.ComputeSchedule(system, 0.0, 1.2 * period, 32);
        Assert.Equal(3, events.Count);
        Assert.Equal(0.0, events[0].PeakSeconds, 3);
        Assert.Equal(period * 0.5, events[1].PeakSeconds, 3);
        Assert.Equal(period, events[2].PeakSeconds, 3);

        MultiStarEclipseEvent primary = events[0];
        MultiStarEclipseEvent secondary = events[1];
        Assert.Equal(EclipseEventKind.Primary, primary.Kind);
        Assert.Equal(EclipseEventKind.Secondary, secondary.Kind);
        Assert.Equal(1, primary.FrontStarIndex);
        Assert.Equal(0, primary.BackStarIndex);
        Assert.Equal(0, secondary.FrontStarIndex);
        Assert.Equal(1, secondary.BackStarIndex);

        Assert.Equal(a * (1.0 - e), primary.ConjunctionSeparationAu, 9);
        Assert.Equal(a * (1.0 + e), secondary.ConjunctionSeparationAu, 9);
        Assert.True(primary.ImpactParameterAu < secondary.ImpactParameterAu);
        Assert.InRange(secondary.ImpactParameterAu, 0.19 * radiusSum, 0.21 * radiusSum);
        Assert.True(primary.DimmingFraction > secondary.DimmingFraction * 2.0);
        Assert.InRange(primary.DimmingFraction, 0.0, 1.0);
        Assert.InRange(secondary.DimmingFraction, 0.0, 1.0);
        Assert.False(primary.IsAnnular);
        Assert.False(secondary.IsAnnular);
    }

    [Fact]
    public void NoEclipses_ForFaceOnOrWideTiltedSystem()
    {
        List<MultiStarEclipseEvent> faceOn = MultiStarEclipses.ComputeSchedule(MakeBinary(0.2, 0.0, 0.0), 0.0, 5.0 * 1.0e6, 32);
        Assert.Empty(faceOn);

        List<MultiStarEclipseEvent> tilted = MultiStarEclipses.ComputeSchedule(MakeBinary(10.0, 0.2, 0.8), 0.0, 5.0 * 1.0e8, 32);
        Assert.Empty(tilted);
    }

    [Fact]
    public void Schedule_RespectsWindowBoundsAndMaxEvents_AndValidatesArguments()
    {
        MultiStarSystem system = MakeBinary(0.2, 0.0, Math.PI * 0.5);
        double period = system.Orbits[0].PeriodSeconds;
        double start = 0.2 * period;
        double window = 2.3 * period;
        List<MultiStarEclipseEvent> events = MultiStarEclipses.ComputeSchedule(system, start, window, 32);
        Assert.NotEmpty(events);
        foreach (MultiStarEclipseEvent e in events)
        {
            Assert.InRange(e.PeakSeconds, start - 1.0e-3, start + window + 1.0e-3);
        }

        List<MultiStarEclipseEvent> limited = MultiStarEclipses.ComputeSchedule(system, 0.0, 100.0 * period, 3);
        Assert.Equal(3, limited.Count);
        Assert.True(limited[0].PeakSeconds <= limited[1].PeakSeconds);
        Assert.True(limited[1].PeakSeconds <= limited[2].PeakSeconds);

        Assert.Throws<ArgumentNullException>(() => MultiStarEclipses.ComputeSchedule(null!, 0.0, 1.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => MultiStarEclipses.ComputeSchedule(system, 0.0, -1.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => MultiStarEclipses.ComputeSchedule(system, double.NaN, 1.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => MultiStarEclipses.ComputeSchedule(system, 0.0, double.PositiveInfinity));
        Assert.Throws<ArgumentOutOfRangeException>(() => MultiStarEclipses.ComputeSchedule(system, 0.0, 1.0, 0));
    }

    [Fact]
    public void PlanetTransitSchedule_IsOrderedAndClassifiedAsTransit()
    {
        MultiStarSystem system = MakeBinary(0.2, 0.0, Math.PI * 0.5);
        const double planetOrbitAu = 0.05;
        const double planetRadiusAu = 0.0005;
        double period = KeplerMechanics.PeriodSeconds(planetOrbitAu, system.Stars[0].MassSolar);
        List<MultiStarEclipseEvent> events = MultiStarEclipses.ComputeTransitSchedule(
            system,
            hostStarIndex: 0,
            orbitRadiusAu: planetOrbitAu,
            planetRadiusAu: planetRadiusAu,
            eccentricity: 0.0,
            inclinationRadians: Math.PI * 0.5,
            argumentOfPeriastronRadians: 0.0,
            meanAnomalyEpochRadians: 0.0,
            startSeconds: 0.0,
            windowSeconds: 2.2 * period,
            maxEvents: 16);

        Assert.Equal(2, events.Count);
        for (int i = 0; i < events.Count; i++)
        {
            MultiStarEclipseEvent e = events[i];
            Assert.Equal(EclipseEventKind.PlanetTransit, e.Kind);
            Assert.Equal(-1, e.FrontStarIndex);
            Assert.Equal(0, e.BackStarIndex);
            Assert.Equal(-1, e.OrbitIndex);
            Assert.Equal(string.Empty, e.OrbitId);
            Assert.True(e.StartSeconds < e.PeakSeconds && e.PeakSeconds < e.EndSeconds);
            Assert.Equal(e.EndSeconds - e.StartSeconds, e.DurationSeconds, 9);
            Assert.Equal((0.25 + i) * period, e.PeakSeconds, 3);
            double expectedDimming = Math.Pow(planetRadiusAu / system.Stars[0].RadiusAu, 2.0);
            Assert.Equal(expectedDimming, e.DimmingFraction, 6);
            Assert.InRange(e.DimmingFraction, 0.001, 0.1);
            Assert.True(e.IsTotal);
            Assert.False(e.IsAnnular);
        }

        Assert.Throws<ArgumentOutOfRangeException>(() => MultiStarEclipses.ComputeTransitSchedule(
            system, 9, planetOrbitAu, planetRadiusAu, 0.0, Math.PI * 0.5, 0.0, 0.0, 0.0, period));
        Assert.Throws<ArgumentOutOfRangeException>(() => MultiStarEclipses.ComputeTransitSchedule(
            system, 0, 0.0, planetRadiusAu, 0.0, Math.PI * 0.5, 0.0, 0.0, 0.0, period));
        Assert.Throws<ArgumentOutOfRangeException>(() => MultiStarEclipses.ComputeTransitSchedule(
            system, 0, planetOrbitAu, -1.0, 0.0, Math.PI * 0.5, 0.0, 0.0, 0.0, period));
        Assert.Throws<ArgumentOutOfRangeException>(() => MultiStarEclipses.ComputeTransitSchedule(
            system, 0, planetOrbitAu, planetRadiusAu, 1.0, Math.PI * 0.5, 0.0, 0.0, 0.0, period));
    }

    [Fact]
    public void CircleOverlapArea_MatchesAnalyticCases()
    {
        Assert.Equal(Math.PI, MultiStarEclipses.CircleOverlapArea(0.0, 1.0, 1.0), 12);
        Assert.Equal(0.0, MultiStarEclipses.CircleOverlapArea(2.5, 1.0, 1.0), 12);
        double expected = (2.0 * Math.PI / 3.0) - (Math.Sqrt(3.0) * 0.5);
        Assert.Equal(expected, MultiStarEclipses.CircleOverlapArea(1.0, 1.0, 1.0), 12);
        Assert.Equal(Math.PI * 0.01, MultiStarEclipses.CircleOverlapArea(0.5, 0.1, 1.0), 12);
        Assert.Equal(0.0, MultiStarEclipses.CircleOverlapArea(1.0, 0.0, 1.0), 12);
        Assert.True(MultiStarEclipses.CircleOverlapArea(1.05, 0.1, 1.0) > 0.0);
    }

    private static MultiStarSystem MakeBinary(
        double semiMajorAxisAu,
        double eccentricity,
        double inclinationRadians,
        double argumentOfPeriastronRadians = 0.0,
        double meanAnomalyEpochRadians = 0.0,
        double luminosity0 = 1.0,
        double luminosity1 = 1.0,
        double radius0 = 1.0,
        double radius1 = 1.0)
    {
        var star0 = new MultiStarStar
        {
            Index = 0,
            Id = "A",
            SpectralType = MultiStarSpectralType.G,
            Kind = MultiStarStarKind.MainSequence,
            Subclass = 2,
            SpectralLabel = "G2V",
            MassSolar = 1.0,
            RadiusSolar = radius0,
            TemperatureK = MultiStarCatalog.SolarTemperatureK,
            LuminositySolar = luminosity0,
            ColorRgb = MultiStarCatalog.TemperatureToRgb(MultiStarCatalog.SolarTemperatureK),
        };
        var star1 = new MultiStarStar
        {
            Index = 1,
            Id = "B",
            SpectralType = MultiStarSpectralType.G,
            Kind = MultiStarStarKind.MainSequence,
            Subclass = 2,
            SpectralLabel = "G2V",
            MassSolar = 1.0,
            RadiusSolar = radius1,
            TemperatureK = MultiStarCatalog.SolarTemperatureK,
            LuminositySolar = luminosity1,
            ColorRgb = MultiStarCatalog.TemperatureToRgb(MultiStarCatalog.SolarTemperatureK),
        };
        double periodYears = KeplerMechanics.PeriodYears(semiMajorAxisAu, 2.0);
        var orbit = new MultiStarOrbit
        {
            Index = 0,
            Id = "AB",
            ParentOrbitIndex = -1,
            PrimaryIsStar = true,
            PrimaryIndex = 0,
            SecondaryIsStar = true,
            SecondaryIndex = 1,
            PrimaryMassSolar = 1.0,
            SecondaryMassSolar = 1.0,
            TotalMassSolar = 2.0,
            ReducedMassSolar = 0.5,
            SemiMajorAxisAu = semiMajorAxisAu,
            Eccentricity = eccentricity,
            PeriodYears = periodYears,
            MeanAnomalyEpochRadians = meanAnomalyEpochRadians,
            ArgumentOfPeriastronRadians = argumentOfPeriastronRadians,
            InclinationRadians = inclinationRadians,
            PrimaryBarycenterRadiusAu = semiMajorAxisAu * 0.5,
            SecondaryBarycenterRadiusAu = semiMajorAxisAu * 0.5,
        };
        return new MultiStarSystem
        {
            Seed = 1UL,
            SystemIndex = 0,
            HierarchyKind = MultiStarHierarchyKind.Binary,
            Stars = { star0, star1 },
            Orbits = { orbit },
        };
    }
}
