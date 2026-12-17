using System;
using System.Collections.Generic;
using DarkSpace.Core.Systems.MultiStar;
using Xunit;

namespace DarkSpace.Tests.Unit;

public sealed class MultiStarLightingAndSummaryTests
{
    [Fact]
    public void Lighting_DescribesAllLuminousStars_WithFluxAndDirections()
    {
        MultiStarSystem system = MultiStarGenerator.Generate(321UL, 4, forcedStarCount: 3);
        MultiStarVec3 target = new(2.0, 0.0, 0.0);
        MultiStarLightingSummary summary = MultiStarLighting.Describe(system, 5000.0, target);
        MultiStarVec3[] positions = KeplerMechanics.ComputeStarPositionsAu(system, 5000.0);

        int luminous = 0;
        double fluxSum = 0.0;
        int maxIndex = -1;
        double maxFlux = -1.0;
        int dominantCount = 0;
        foreach (MultiStarStar star in system.Stars)
        {
            if (star.IsLuminous)
            {
                luminous++;
            }
        }

        Assert.Equal(luminous, summary.Descriptors.Count);
        Assert.Equal(5000.0, summary.TimeSeconds);
        Assert.Equal(target, summary.TargetAu);
        foreach (MultiStarLightDescriptor descriptor in summary.Descriptors)
        {
            MultiStarStar star = system.Stars[descriptor.StarIndex];
            Assert.True(star.IsLuminous);
            Assert.Equal(star.Id, descriptor.StarId);
            Assert.Equal(star.SpectralLabel, descriptor.SpectralLabel);
            Assert.Equal(star.LuminositySolar, descriptor.LuminositySolar);
            MultiStarVec3 delta = positions[descriptor.StarIndex] - target;
            Assert.Equal(delta.X, descriptor.DirectionX, 12);
            Assert.Equal(delta.Y, descriptor.DirectionY, 12);
            Assert.Equal(delta.Z, descriptor.DirectionZ, 12);
            Assert.Equal(delta.Length, descriptor.DistanceAu, 10);
            double expectedFlux = star.LuminositySolar / (descriptor.DistanceAu * descriptor.DistanceAu) * descriptor.EclipseFactor;
            Assert.Equal(expectedFlux, descriptor.RelativeFlux, 12);
            Assert.InRange(descriptor.EclipseFactor, 0.0, 1.0);
            Assert.True(descriptor.RelativeFlux >= 0.0);
            Assert.Equal(descriptor.StarIndex == summary.DominantStarIndex, descriptor.IsDominant);
            if (descriptor.IsDominant)
            {
                dominantCount++;
            }

            fluxSum += descriptor.RelativeFlux;
            if (descriptor.RelativeFlux > maxFlux)
            {
                maxFlux = descriptor.RelativeFlux;
                maxIndex = descriptor.StarIndex;
            }
        }

        Assert.Equal(1, dominantCount);
        Assert.Equal(maxIndex, summary.DominantStarIndex);
        Assert.Equal(fluxSum, summary.TotalRelativeFlux, 12);
        if (summary.TotalRelativeFlux > 0.0)
        {
            Assert.NotEqual(0u, summary.WeightedColorRgb);
        }
    }

    [Fact]
    public void Lighting_FluxFollowsInverseSquareLaw_AndDistanceScaling()
    {
        MultiStarSystem system = MakeEqualBinary(0.2, Math.PI * 0.5);
        MultiStarLightingSummary atBarycenter = MultiStarLighting.Describe(system, 0.0, 0.0, 0.0, 0.0);
        Assert.Equal(2, atBarycenter.Descriptors.Count);
        foreach (MultiStarLightDescriptor descriptor in atBarycenter.Descriptors)
        {
            Assert.Equal(0.1, descriptor.DistanceAu, 10);
            Assert.Equal(1.0 / 0.01, descriptor.RelativeFlux, 6);
            Assert.Equal(1.0, descriptor.EclipseFactor, 12);
        }

        Assert.Equal(200.0, atBarycenter.TotalRelativeFlux, 6);
        Assert.InRange(atBarycenter.DominantStarIndex, 0, 1);

        MultiStarLightingSummary far = MultiStarLighting.Describe(system, 0.0, 0.0, 0.0, 1000.0);
        Assert.Equal(2.0 / 1_000_000.0, far.TotalRelativeFlux, 12);
        foreach (MultiStarLightDescriptor descriptor in far.Descriptors)
        {
            Assert.Equal(1.0, descriptor.EclipseFactor, 12);
            Assert.InRange(descriptor.DistanceAu, 999.0, 1001.0);
        }
    }

    [Fact]
    public void Lighting_EclipseFactorDarkensStarBehindCompanion()
    {
        MultiStarSystem system = MakeEqualBinary(0.2, Math.PI * 0.5);
        double period = system.Orbits[0].PeriodSeconds;
        MultiStarVec3 observer = new(0.0, 0.0, 100.0);

        double factorAtConjunction1 = MultiStarLighting.EclipseFactorForStar(system, period * 0.25, observer, 0);
        double factorPrimaryAtConjunction2 = MultiStarLighting.EclipseFactorForStar(system, period * 0.75, observer, 0);
        double factorSecondaryAtConjunction2 = MultiStarLighting.EclipseFactorForStar(system, period * 0.75, observer, 1);
        double factorOutOfEclipse = MultiStarLighting.EclipseFactorForStar(system, 0.0, observer, 0);

        Assert.InRange(factorAtConjunction1, 0.0, 0.01);
        Assert.InRange(factorPrimaryAtConjunction2, 0.999, 1.0);
        Assert.InRange(factorSecondaryAtConjunction2, 0.0, 0.01);
        Assert.InRange(factorOutOfEclipse, 0.999, 1.0);

        MultiStarLightingSummary eclipsed = MultiStarLighting.Describe(system, period * 0.25, observer);
        MultiStarLightDescriptor star0 = eclipsed.Descriptors.Find(d => d.StarIndex == 0)!;
        MultiStarLightDescriptor star1 = eclipsed.Descriptors.Find(d => d.StarIndex == 1)!;
        Assert.NotNull(star0);
        Assert.NotNull(star1);
        Assert.Equal(0.0, star0.RelativeFlux, 12);
        Assert.True(star1.RelativeFlux > 0.0);
        Assert.Equal(1, eclipsed.DominantStarIndex);

        MultiStarLightingSummary baseline = MultiStarLighting.Describe(system, 0.0, observer);
        MultiStarLightDescriptor baseline0 = baseline.Descriptors.Find(d => d.StarIndex == 0)!;
        Assert.True(baseline0.RelativeFlux > 0.0);
        Assert.True(baseline.TotalRelativeFlux > eclipsed.TotalRelativeFlux);
    }

    [Fact]
    public void Lighting_InvalidInputsThrow()
    {
        MultiStarSystem system = MakeEqualBinary(0.2, Math.PI * 0.5);
        Assert.Throws<ArgumentNullException>(() => MultiStarLighting.Describe(null!, 0.0, MultiStarVec3.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => MultiStarLighting.Describe(system, double.NaN, MultiStarVec3.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => MultiStarLighting.Describe(system, 0.0, double.NaN, 0.0, 0.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => MultiStarLighting.EclipseFactorForStar(system, 0.0, MultiStarVec3.Zero, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => MultiStarLighting.EclipseFactorForStar(system, 0.0, MultiStarVec3.Zero, 5));
    }

    [Fact]
    public void Summary_BuildsPs1FriendlyDisplayWithHierarchyStarsOrbitsZonesAndStability()
    {
        MultiStarSystem system = MultiStarGenerator.Generate(new MultiStarConfig
        {
            WorldSeed = 55UL,
            SystemIndex = 9,
            ForcedHierarchy = MultiStarHierarchyKind.QuintuplePairPlusTrinary,
        });
        MultiStarStabilityReport report = MultiStarStability.Validate(system);
        var events = new List<MultiStarEclipseEvent>
        {
            new()
            {
                OrbitIndex = 0,
                OrbitId = "AB",
                Kind = EclipseEventKind.Primary,
                FrontStarIndex = 1,
                BackStarIndex = 0,
                PeakSeconds = 86_400.0,
                DurationSeconds = 3_600.0,
                DimmingFraction = 0.25,
                StartSeconds = 86_400.0 - 1_800.0,
                EndSeconds = 86_400.0 + 1_800.0,
            },
        };
        MultiStarLightingSummary lighting = MultiStarLighting.Describe(system, 0.0, MultiStarVec3.Zero);
        MultiStarDisplaySummary summary = MultiStarSummary.Build(system, report, events, lighting);

        Assert.Contains(system.HierarchyNotation, summary.Title, StringComparison.Ordinal);
        Assert.Equal(system.HierarchyNotation, summary.HierarchyNotation);
        Assert.Equal(5, summary.StarCount);
        Assert.Contains("5 СВЕТИЛ", summary.Subtitle, StringComparison.Ordinal);
        Assert.Contains(MultiStarSummary.ConfigurationLabel(MultiStarHierarchyKind.QuintuplePairPlusTrinary), summary.Subtitle, StringComparison.Ordinal);
        Assert.True(summary.Lines.Count >= 1 + system.Stars.Count + system.Orbits.Count + 3);
        Assert.Contains(summary.Lines, line => line.Text.Contains("ИЕРАРХИЯ", StringComparison.Ordinal) && line.Text.Contains(system.HierarchyNotation, StringComparison.Ordinal));
        Assert.Contains(summary.Lines, line => line.Text.Contains(system.Stars[0].SpectralLabel, StringComparison.Ordinal));
        foreach (MultiStarOrbit orbit in system.Orbits)
        {
            Assert.Contains(summary.Lines, line => line.Text.Contains("ОРБИТА " + orbit.Id, StringComparison.Ordinal));
        }

        Assert.Contains(summary.Lines, line => line.Text.Contains("ГАБИТАЛЬНЫЕ ЗОНЫ", StringComparison.Ordinal));
        Assert.Contains(summary.Lines, line => line.Text.Contains("ЗАТМЕНИЯ", StringComparison.Ordinal));
        Assert.Contains(summary.Lines, line => line.Text.Contains("СВЕТ", StringComparison.Ordinal));
        Assert.Contains(summary.Lines, line => line.Text.Contains("УСТОЙЧИВОСТЬ", StringComparison.Ordinal));
        foreach (MultiStarSummaryLine line in summary.Lines)
        {
            Assert.False(string.IsNullOrWhiteSpace(line.Text));
            Assert.True(MultiStarPalette.IsDefined(line.Color));
        }

        Assert.False(string.IsNullOrWhiteSpace(summary.HabitableZoneText));
        Assert.Contains("УСТОЙЧИВА", summary.StabilityText, StringComparison.Ordinal);
        Assert.Contains("ОСНОВНОЕ ЗАТМЕНИЕ", summary.NextEclipseText, StringComparison.Ordinal);
        Assert.Contains("1.0 сут", summary.NextEclipseText, StringComparison.Ordinal);
        Assert.Contains("25.0%", summary.NextEclipseText, StringComparison.Ordinal);
        Assert.Equal(MultiStarPaletteColor.Cyan, summary.AccentColor);

        MultiStarDisplaySummary again = MultiStarSummary.Build(system, report, events, lighting);
        Assert.Equal(summary.Lines.Count, again.Lines.Count);
        for (int i = 0; i < summary.Lines.Count; i++)
        {
            Assert.Equal(summary.Lines[i].Text, again.Lines[i].Text);
            Assert.Equal(summary.Lines[i].Color, again.Lines[i].Color);
        }
    }

    [Fact]
    public void Summary_WithoutEventsAndWithUnstableReport_FormatsAppropriately()
    {
        MultiStarSystem system = MultiStarGenerator.Generate(55UL, 9, forcedStarCount: 2);
        var emptyEvents = new List<MultiStarEclipseEvent>();
        MultiStarDisplaySummary noEclipse = MultiStarSummary.Build(system, MultiStarStability.Validate(system), emptyEvents);
        Assert.Contains("нет", noEclipse.NextEclipseText, StringComparison.Ordinal);
        Assert.Equal(MultiStarPaletteColor.Cyan, noEclipse.AccentColor);

        MultiStarSystem perturbed = MultiStarGenerator.Generate(new MultiStarConfig
        {
            WorldSeed = 42UL,
            SystemIndex = 5,
            ForcedHierarchy = MultiStarHierarchyKind.TrinaryChain,
        });
        perturbed.Orbits[1].SemiMajorAxisAu *= 0.4;
        perturbed.Orbits[1].PeriodYears = KeplerMechanics.PeriodYears(perturbed.Orbits[1].SemiMajorAxisAu, perturbed.Orbits[1].TotalMassSolar);
        MultiStarStabilityReport report = MultiStarStability.Validate(perturbed);
        MultiStarDisplaySummary unstable = MultiStarSummary.Build(perturbed, report, new List<MultiStarEclipseEvent>());
        Assert.Contains("НЕУСТОЙЧИВА", unstable.StabilityText, StringComparison.Ordinal);
        Assert.Equal(MultiStarPaletteColor.Red, unstable.AccentColor);
        Assert.False(report.IsStable);
    }

    [Fact]
    public void FindNextEvent_ReturnsFirstEventAtOrAfterTime_OrNull()
    {
        var events = new List<MultiStarEclipseEvent>
        {
            new() { PeakSeconds = 100.0 },
            new() { PeakSeconds = 200.0 },
            new() { PeakSeconds = 300.0 },
        };
        Assert.Same(events[0], MultiStarSummary.FindNextEvent(events, -5.0));
        Assert.Same(events[1], MultiStarSummary.FindNextEvent(events, 100.5));
        Assert.Same(events[2], MultiStarSummary.FindNextEvent(events, 300.0));
        Assert.Null(MultiStarSummary.FindNextEvent(events, 301.0));
        Assert.Null(MultiStarSummary.FindNextEvent(new List<MultiStarEclipseEvent>(), 0.0));
        Assert.Throws<ArgumentNullException>(() => MultiStarSummary.FindNextEvent(null!, 0.0));
    }

    [Fact]
    public void Palette_Has16Ps1ColorsAndQuantizesNearest()
    {
        Assert.Equal(16, MultiStarPalette.Count);
        for (int i = 0; i < MultiStarPalette.Count; i++)
        {
            MultiStarPaletteColor color = MultiStarPalette.FromIndex(i);
            Assert.True(MultiStarPalette.IsDefined(color));
            uint rgb = MultiStarPalette.ToRgb(color);
            (byte r, byte g, byte b) = MultiStarPalette.Unpack(rgb);
            Assert.Equal(rgb, MultiStarPalette.Pack(r, g, b));
        }

        Assert.Equal(MultiStarPaletteColor.White, MultiStarPalette.Nearest(0xFFFFFF));
        Assert.Equal(MultiStarPaletteColor.Black, MultiStarPalette.Nearest(0x000000));
        Assert.Equal(MultiStarPaletteColor.Red, MultiStarPalette.Nearest(0xE63946));
        Assert.Equal(MultiStarPaletteColor.Cyan, MultiStarPalette.Nearest(0x38E8E8));
        Assert.Equal(MultiStarPaletteColor.DarkRed, MultiStarPalette.FromIndex(9999));
        Assert.Equal(MultiStarPaletteColor.Black, MultiStarPalette.FromIndex(-5));
    }

    private static MultiStarSystem MakeEqualBinary(double semiMajorAxisAu, double inclinationRadians)
    {
        uint color = MultiStarCatalog.TemperatureToRgb(MultiStarCatalog.SolarTemperatureK);
        var star0 = new MultiStarStar
        {
            Index = 0,
            Id = "A",
            SpectralType = MultiStarSpectralType.G,
            Kind = MultiStarStarKind.MainSequence,
            SpectralLabel = "G2V",
            MassSolar = 1.0,
            RadiusSolar = 1.0,
            TemperatureK = MultiStarCatalog.SolarTemperatureK,
            LuminositySolar = 1.0,
            ColorRgb = color,
        };
        var star1 = new MultiStarStar
        {
            Index = 1,
            Id = "B",
            SpectralType = MultiStarSpectralType.G,
            Kind = MultiStarStarKind.MainSequence,
            SpectralLabel = "G2V",
            MassSolar = 1.0,
            RadiusSolar = 1.0,
            TemperatureK = MultiStarCatalog.SolarTemperatureK,
            LuminositySolar = 1.0,
            ColorRgb = color,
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
            Eccentricity = 0.0,
            PeriodYears = periodYears,
            MeanAnomalyEpochRadians = 0.0,
            ArgumentOfPeriastronRadians = 0.0,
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
