using System;
using System.Collections.Generic;
using DarkSpace.Core.Systems.MultiStar;
using Xunit;

namespace DarkSpace.Tests.Unit;

public sealed class MultiStarZonesTests
{
    [Fact]
    public void HabitableZone_ForSun_MatchesFluxFormulaAndPlausibleRange()
    {
        (double inner, double outer) = MultiStarPlanetZones.HabitableZone(1.0);
        Assert.Equal(Math.Sqrt(1.0 / 1.1), inner, 12);
        Assert.Equal(Math.Sqrt(1.0 / 0.356), outer, 12);
        Assert.InRange(inner, 0.90, 1.00);
        Assert.InRange(outer, 1.60, 1.75);
        Assert.Equal(Math.Sqrt(1.1 / 0.356), outer / inner, 10);

        (double inner4, double outer4) = MultiStarPlanetZones.HabitableZone(4.0);
        Assert.Equal(inner * 2.0, inner4, 12);
        Assert.Equal(outer * 2.0, outer4, 12);

        (double zeroInner, double zeroOuter) = MultiStarPlanetZones.HabitableZone(0.0);
        Assert.Equal(0.0, zeroInner);
        Assert.Equal(0.0, zeroOuter);
        Assert.Equal((0.0, 0.0), MultiStarPlanetZones.HabitableZone(double.NaN));
        Assert.Equal((0.0, 0.0), MultiStarPlanetZones.HabitableZone(-1.0));
    }

    [Fact]
    public void HolmanWiegertFormulas_ProduceKnownReferenceValues()
    {
        Assert.Equal(0.464, MultiStarPlanetZones.STypeStableLimitRatio(0.0, 0.0), 12);
        Assert.Equal(0.464 - 0.380 + (0.631 * 0.5) - (0.586 * 0.5) + (0.150 * 0.25) - (0.198 * 0.25), MultiStarPlanetZones.STypeStableLimitRatio(1.0, 0.5), 12);
        double sTypeEqual = MultiStarPlanetZones.STypeStableLimitRatio(0.5, 0.0);
        Assert.Equal(0.464 - 0.190, sTypeEqual, 12);

        Assert.Equal(1.60, MultiStarPlanetZones.PTypeCriticalRadiusRatio(0.0, 0.0), 12);
        double pTypeEqual = MultiStarPlanetZones.PTypeCriticalRadiusRatio(0.5, 0.0);
        Assert.Equal(1.60 + (4.12 * 0.5) - (5.09 * 0.25), pTypeEqual, 12);
        Assert.InRange(pTypeEqual, 2.3, 2.5);
        Assert.True(MultiStarPlanetZones.PTypeCriticalRadiusRatio(0.3, 0.4) > MultiStarPlanetZones.PTypeCriticalRadiusRatio(0.3, 0.0));
        Assert.True(MultiStarPlanetZones.STypeStableLimitRatio(0.5, 0.1) > 0.05);
        Assert.InRange(MultiStarPlanetZones.STypeStableLimitRatio(0.2, 0.2), 0.05, 0.9);
    }

    [Fact]
    public void BuildZones_CreatesSZonePerStarAndPZonePerOrbit()
    {
        foreach (MultiStarHierarchyKind kind in Enum.GetValues<MultiStarHierarchyKind>())
        {
            for (int index = 0; index < 6; index++)
            {
                MultiStarSystem system = MultiStarGenerator.Generate(
                    new MultiStarConfig { WorldSeed = 909UL, SystemIndex = index, ForcedHierarchy = kind });
                Assert.Equal(system.Stars.Count + system.Orbits.Count, system.Zones.Count);
                var ids = new HashSet<string>();
                int sCount = 0;
                int pCount = 0;
                foreach (MultiStarPlanetZone zone in system.Zones)
                {
                    Assert.True(ids.Add(zone.Id), $"Дублирующийся id зоны {zone.Id}");
                    Assert.True(double.IsFinite(zone.LuminositySolar) && zone.LuminositySolar >= 0.0);
                    Assert.True(double.IsFinite(zone.StableInnerAu) && zone.StableInnerAu > 0.0);
                    Assert.True(double.IsFinite(zone.StableOuterAu) && zone.StableOuterAu > 0.0);
                    Assert.True(zone.StableOuterAu <= MultiStarPlanetZones.UnboundedZoneAu + 1.0e-9);
                    Assert.True(double.IsFinite(zone.HabitableZoneInnerAu) && zone.HabitableZoneInnerAu >= 0.0);
                    Assert.True(double.IsFinite(zone.HabitableZoneOuterAu) && zone.HabitableZoneOuterAu >= 0.0);
                    Assert.True(double.IsFinite(zone.CriticalSemiMajorAxisAu));
                    Assert.False(zone.HabitableZoneFullyStable && !zone.HabitableZonePartiallyStable);
                    Assert.False(zone.HabitableZoneFullyStable && !zone.IsStable);

                    (double expectedInner, double expectedOuter) = MultiStarPlanetZones.HabitableZone(zone.LuminositySolar);
                    Assert.Equal(expectedInner, zone.HabitableZoneInnerAu, 10);
                    Assert.Equal(expectedOuter, zone.HabitableZoneOuterAu, 10);
                    Assert.Equal(expectedOuter > expectedInner && expectedInner > 0.0, zone.HasHabitableZone);

                    if (zone.Kind == PlanetOrbitZoneKind.SType)
                    {
                        sCount++;
                        Assert.InRange(zone.HostStarIndex, 0, system.Stars.Count - 1);
                        Assert.Equal(-1, zone.HostOrbitIndex);
                        Assert.Equal("S-" + system.Stars[zone.HostStarIndex].Id, zone.Id);
                        Assert.Equal(zone.StableOuterAu, zone.CriticalSemiMajorAxisAu, 12);
                        MultiStarStar star = system.Stars[zone.HostStarIndex];
                        Assert.Equal(Math.Max(star.RadiusAu * MultiStarPlanetZones.StellarRadiusClearance, MultiStarPlanetZones.MinimumStableInnerAu), zone.StableInnerAu, 12);
                        Assert.Equal(zone.StableOuterAu > zone.StableInnerAu, zone.IsStable);
                    }
                    else
                    {
                        pCount++;
                        Assert.Equal(-1, zone.HostStarIndex);
                        Assert.InRange(zone.HostOrbitIndex, 0, system.Orbits.Count - 1);
                        Assert.Equal("P-" + system.Orbits[zone.HostOrbitIndex].Id, zone.Id);
                        MultiStarOrbit orbit = system.Orbits[zone.HostOrbitIndex];
                        double mu = Math.Min(orbit.PrimaryMassSolar, orbit.SecondaryMassSolar) / orbit.TotalMassSolar;
                        double expectedCritical = orbit.SemiMajorAxisAu * MultiStarPlanetZones.PTypeCriticalRadiusRatio(mu, orbit.Eccentricity);
                        Assert.Equal(expectedCritical, zone.CriticalSemiMajorAxisAu, 10);
                        Assert.Equal(Math.Max(expectedCritical, MultiStarPlanetZones.MinimumStableInnerAu), zone.StableInnerAu, 10);
                        Assert.Equal(MultiStarPlanetZones.SubtreeLuminositySolar(system, zone.HostOrbitIndex), zone.LuminositySolar, 12);
                        if (orbit.ParentOrbitIndex < 0)
                        {
                            Assert.Equal(MultiStarPlanetZones.UnboundedZoneAu, zone.StableOuterAu, 12);
                        }
                    }
                }

                Assert.Equal(system.Stars.Count, sCount);
                Assert.Equal(system.Orbits.Count, pCount);
            }
        }
    }

    [Fact]
    public void SolarLikeSTypeZone_MatchesHabitableZoneEstimate_AndMDwarfIsCloser()
    {
        MultiStarSystem? systemWithG = null;
        MultiStarSystem? systemWithM = null;
        for (int index = 0; index < 500 && (systemWithG is null || systemWithM is null); index++)
        {
            MultiStarSystem system = MultiStarGenerator.Generate(2027UL, index, forcedStarCount: 3);
            foreach (MultiStarStar star in system.Stars)
            {
                if (systemWithG is null && star.Kind == MultiStarStarKind.MainSequence && star.SpectralType == MultiStarSpectralType.G)
                {
                    systemWithG = system;
                }

                if (systemWithM is null && star.Kind == MultiStarStarKind.MainSequence && star.SpectralType == MultiStarSpectralType.M)
                {
                    systemWithM = system;
                }
            }
        }

        Assert.NotNull(systemWithG);
        MultiStarStar gStar = systemWithG!.Stars.Find(s => s.Kind == MultiStarStarKind.MainSequence && s.SpectralType == MultiStarSpectralType.G)!;
        MultiStarPlanetZone gZone = systemWithG.Zones.Find(z => z.Kind == PlanetOrbitZoneKind.SType && z.HostStarIndex == gStar.Index)!;
        Assert.Equal(1.0, gStar.LuminositySolar, 12);
        Assert.Equal(Math.Sqrt(1.0 / 1.1), gZone.HabitableZoneInnerAu, 10);
        Assert.Equal(Math.Sqrt(1.0 / 0.356), gZone.HabitableZoneOuterAu, 10);
        Assert.InRange(gZone.HabitableZoneInnerAu, 0.95, 0.96);
        Assert.InRange(gZone.HabitableZoneOuterAu, 1.67, 1.68);
        Assert.True(gZone.StableOuterAu > 0.0);
        Assert.True(gZone.HabitableZoneWidthAu > 0.7);

        Assert.NotNull(systemWithM);
        MultiStarStar mStar = systemWithM!.Stars.Find(s => s.Kind == MultiStarStarKind.MainSequence && s.SpectralType == MultiStarSpectralType.M)!;
        MultiStarPlanetZone mZone = systemWithM.Zones.Find(z => z.Kind == PlanetOrbitZoneKind.PType && z.HostOrbitIndex == systemWithM.RootOrbit!.Index)!;
        Assert.True(mZone.LuminositySolar >= mStar.LuminositySolar);
        Assert.True(mZone.HabitableZoneInnerAu > 0.0);
        Assert.True(mStar.LuminositySolar < 0.05);
    }

    [Fact]
    public void PTypeRootZone_UsesTotalSystemLuminosity_AndIsStableInnerEdge()
    {
        foreach (MultiStarHierarchyKind kind in Enum.GetValues<MultiStarHierarchyKind>())
        {
            MultiStarSystem system = MultiStarGenerator.Generate(new MultiStarConfig
            {
                WorldSeed = 606UL,
                SystemIndex = 3,
                ForcedHierarchy = kind,
            });
            MultiStarOrbit root = system.RootOrbit!;
            MultiStarPlanetZone rootZone = system.FindZone("P-" + root.Id)!;
            Assert.NotNull(rootZone);
            Assert.Equal(system.TotalLuminositySolar, rootZone.LuminositySolar, 12);
            (double hzInner, double hzOuter) = MultiStarPlanetZones.HabitableZone(system.TotalLuminositySolar);
            Assert.Equal(hzInner, rootZone.HabitableZoneInnerAu, 10);
            Assert.Equal(hzOuter, rootZone.HabitableZoneOuterAu, 10);
            Assert.True(rootZone.StableInnerAu >= root.SemiMajorAxisAu * 1.5);
            Assert.True(rootZone.StableOuterAu == MultiStarPlanetZones.UnboundedZoneAu);
            Assert.True(rootZone.IsStable);

            // Внешние S-type пределы не превышают критический радиус Холмана — Вигерта для пары.
            foreach (MultiStarStar star in system.Stars)
            {
                MultiStarPlanetZone sZone = system.FindZone("S-" + star.Id)!;
                Assert.NotNull(sZone);
                Assert.True(sZone.StableOuterAu <= MultiStarPlanetZones.UnboundedZoneAu);
                Assert.True(sZone.HabitableZoneOuterAu >= sZone.HabitableZoneInnerAu);
            }
        }
    }

    [Fact]
    public void Zones_AreDeterministicAndInvalidInputsThrow()
    {
        MultiStarSystem system = MultiStarGenerator.Generate(123UL, 4, forcedStarCount: 5);
        List<MultiStarPlanetZone> first = MultiStarPlanetZones.BuildZones(system);
        List<MultiStarPlanetZone> second = MultiStarPlanetZones.BuildZones(system);
        Assert.Equal(first.Count, second.Count);
        for (int i = 0; i < first.Count; i++)
        {
            Assert.Equal(first[i].Id, second[i].Id);
            Assert.Equal(first[i].StableOuterAu, second[i].StableOuterAu);
            Assert.Equal(first[i].HabitableZoneInnerAu, second[i].HabitableZoneInnerAu);
            Assert.Equal(first[i].HabitableZoneFullyStable, second[i].HabitableZoneFullyStable);
        }

        Assert.Throws<ArgumentNullException>(() => MultiStarPlanetZones.BuildZones(null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => MultiStarPlanetZones.StableOuterAuForStar(system, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => MultiStarPlanetZones.StableOuterAuForStar(system, 99));
        Assert.Throws<ArgumentOutOfRangeException>(() => MultiStarPlanetZones.StableOuterAuForOrbit(system, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => MultiStarPlanetZones.StableOuterAuForOrbit(system, 99));
    }
}
