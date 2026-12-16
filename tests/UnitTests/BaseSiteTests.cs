using System;
using System.Collections.Generic;
using DarkSpace.Core.Bases;
using DarkSpace.Core.Data;
using DarkSpace.Core.Inventory;
using Xunit;

namespace DarkSpace.Tests.Unit;

public sealed class BaseSiteTests
{
    private const ulong Seed = 0x51A751A7UL;

    [Fact]
    public void GenerateOrbital_SameArguments_IsDeterministic()
    {
        for (ulong anchor = 0; anchor < 20; anchor++)
        {
            BaseSite first = BaseSiteGenerator.GenerateOrbital(Seed, 1, 2, 3, anchor);
            BaseSite second = BaseSiteGenerator.GenerateOrbital(Seed, 1, 2, 3, anchor);

            AssertSameSite(first, second);
        }
    }

    [Fact]
    public void GeneratePlanetary_SameArguments_IsDeterministic()
    {
        PlanetType[] types = Enum.GetValues<PlanetType>();
        foreach (PlanetType type in types)
        {
            for (ulong anchor = 0; anchor < 5; anchor++)
            {
                BaseSite first = BaseSiteGenerator.GeneratePlanetary(Seed, 2, 3, 4, type, anchor);
                BaseSite second = BaseSiteGenerator.GeneratePlanetary(Seed, 2, 3, 4, type, anchor);
                AssertSameSite(first, second);
            }
        }
    }

    [Fact]
    public void GenerateStar_IsDeterministicAndForbidden()
    {
        BaseSite first = BaseSiteGenerator.GenerateStar(Seed, 0, 1, 2);
        BaseSite second = BaseSiteGenerator.GenerateStar(Seed, 0, 1, 2);

        AssertSameSite(first, second);
        Assert.Equal(BaseSiteKind.Star, first.Kind);
        Assert.False(first.CanBuild);
        Assert.Empty(first.Slots);
        Assert.Empty(first.ResourceVeins);
        Assert.Empty(first.Hazards);
        Assert.Contains("Звёзды", first.RestrictionReason);
        Assert.Contains("не подходят", first.RestrictionReason);
    }

    [Fact]
    public void SiteSeed_DependsOnAllParameters()
    {
        ulong baseSeed = BaseSiteGenerator.DeriveSiteSeed(Seed, 0, 0, 0, 0);
        Assert.NotEqual(baseSeed, BaseSiteGenerator.DeriveSiteSeed(Seed + 1, 0, 0, 0, 0));
        Assert.NotEqual(baseSeed, BaseSiteGenerator.DeriveSiteSeed(Seed, 1, 0, 0, 0));
        Assert.NotEqual(baseSeed, BaseSiteGenerator.DeriveSiteSeed(Seed, 0, 1, 0, 0));
        Assert.NotEqual(baseSeed, BaseSiteGenerator.DeriveSiteSeed(Seed, 0, 0, 1, 0));
        Assert.NotEqual(baseSeed, BaseSiteGenerator.DeriveSiteSeed(Seed, 0, 0, 0, 1));

        BaseSite a = BaseSiteGenerator.GenerateOrbital(Seed, 0, 1, 2, 0);
        BaseSite b = BaseSiteGenerator.GenerateOrbital(Seed, 0, 1, 2, 1);
        Assert.NotEqual(a.SiteKey, b.SiteKey);
    }

    [Fact]
    public void OrbitalGeneration_CoversAllSpaceKinds_WithValidLayout()
    {
        var kinds = new HashSet<BaseSiteKind>();
        for (int body = 0; body < 10; body++)
        {
            for (ulong anchor = 0; anchor < 30; anchor++)
            {
                BaseSite site = BaseSiteGenerator.GenerateOrbital(Seed, 0, 1, body, anchor);
                kinds.Add(site.Kind);
                Assert.True(site.CanBuild);
                Assert.Equal(string.Empty, site.RestrictionReason);
                Assert.Null(site.PlanetType);
                Assert.True(site.Kind is BaseSiteKind.Orbital or BaseSiteKind.Asteroid or BaseSiteKind.Lagrange);
                AssertLayout(site);
                Assert.NotEmpty(site.Hazards);
                Assert.All(site.Hazards, hazard =>
                {
                    Assert.NotEqual(BaseHazardKind.None, hazard.Kind);
                    Assert.InRange(hazard.Severity, 15, 65);
                });
                Assert.True(site.MaxHazardSeverity >= 15);

                if (site.Kind == BaseSiteKind.Asteroid)
                {
                    Assert.NotEmpty(site.ResourceVeins);
                    Assert.Equal(BaseOrbitMode.AsteroidFixed, site.Orbit.Mode);
                    Assert.Contains("asteroid-", site.Orbit.AnchorTag);
                    Assert.All(site.ResourceVeins, vein =>
                    {
                        Assert.True(ItemDefs.TryGet(vein.ItemId, out _));
                        Assert.InRange(vein.Richness, 30, 95);
                        Assert.True((int)vein.RequiredTier >= 1);
                    });
                }
                else
                {
                    Assert.Empty(site.ResourceVeins);
                }

                if (site.Kind == BaseSiteKind.Orbital)
                {
                    Assert.Equal(BaseOrbitMode.Kepler, site.Orbit.Mode);
                    Assert.InRange(site.Orbit.SemiMajorAxisAu, 0.4, 35.0);
                    Assert.InRange(site.Orbit.Eccentricity, 0.0, 0.35);
                    Assert.InRange(site.Orbit.InclinationDeg, 0.0, 25.0);
                    double expectedPeriod = BaseSiteGenerator.KeplerPeriodSeconds(site.Orbit.SemiMajorAxisAu);
                    Assert.True(Math.Abs(expectedPeriod - site.Orbit.OrbitalPeriodSeconds) <= 0.51);
                }

                if (site.Kind == BaseSiteKind.Lagrange)
                {
                    Assert.Equal(BaseOrbitMode.LagrangePoint, site.Orbit.Mode);
                    Assert.Contains(site.Orbit.AnchorTag, new[] { "L1", "L2", "L3", "L4", "L5" });
                    Assert.InRange(site.Orbit.SemiMajorAxisAu, 0.5, 10.5);
                }
            }
        }

        Assert.Contains(BaseSiteKind.Orbital, kinds);
        Assert.Contains(BaseSiteKind.Asteroid, kinds);
        Assert.Contains(BaseSiteKind.Lagrange, kinds);
    }

    [Fact]
    public void PlanetaryGeneration_AllLandableTypes_HaveBiomeVeinsAndSurfaceOrbit()
    {
        PlanetType[] types =
        {
            PlanetType.Rocky,
            PlanetType.Desert,
            PlanetType.Oceanic,
            PlanetType.Jungle,
            PlanetType.Ice,
            PlanetType.Volcanic,
            PlanetType.Toxic,
            PlanetType.Radioactive,
            PlanetType.Exotic,
        };

        foreach (PlanetType type in types)
        {
            IReadOnlyList<int> allowedIds = BiomeResourceTable.GetResourceIds(type);
            for (int body = 0; body < 6; body++)
            {
                BaseSite site = BaseSiteGenerator.GeneratePlanetary(Seed, 1, 2, body, type, (ulong)body);
                Assert.True(site.CanBuild);
                Assert.Equal(BaseSiteKind.Planetary, site.Kind);
                Assert.Equal(type, site.PlanetType);
                Assert.Equal(string.Empty, site.RestrictionReason);
                AssertLayout(site);
                Assert.NotEmpty(site.ResourceVeins);
                Assert.All(site.ResourceVeins, vein =>
                {
                    Assert.Contains(vein.ItemId, allowedIds);
                    Assert.InRange(vein.Richness, 30, 95);
                });
                Assert.NotEmpty(site.Hazards);
                Assert.Equal(BaseOrbitMode.PlanetarySurface, site.Orbit.Mode);
                Assert.InRange(site.Orbit.LatitudeDeg, -70.0, 70.0);
                Assert.InRange(site.Orbit.LongitudeDeg, -180.0, 180.0);
                Assert.Contains("lat=", site.Orbit.AnchorTag);
                Assert.Contains("lon=", site.Orbit.AnchorTag);
            }
        }
    }

    [Fact]
    public void GasGiant_IsNotBuildable_WithRussianReason()
    {
        BaseSite site = BaseSiteGenerator.GeneratePlanetary(Seed, 0, 1, 2, PlanetType.GasGiant, 3);

        Assert.Equal(BaseSiteKind.Planetary, site.Kind);
        Assert.Equal(PlanetType.GasGiant, site.PlanetType);
        Assert.False(site.CanBuild);
        Assert.Contains("Газовые гиганты", site.RestrictionReason);
        Assert.Empty(site.ResourceVeins);
        Assert.Empty(site.Hazards);
        Assert.Equal(BaseOrbitMode.PlanetarySurface, site.Orbit.Mode);

        BaseResult validation = BaseSystem.ValidateSite(site);
        Assert.False(validation.Success);
        Assert.Equal(BaseErrorCode.SiteNotAllowed, validation.Code);
        Assert.Contains("Газовые гиганты", validation.Message);

        bool created = BaseSystem.TryCreateState(site, out BaseState? state, out BaseResult result);
        Assert.False(created);
        Assert.Null(state);
        Assert.Equal(BaseErrorCode.SiteNotAllowed, result.Code);
        Assert.Contains("Газовые гиганты", result.Message);

        ArgumentException ex = Assert.Throws<ArgumentException>(() => BaseSystem.CreateState(site));
        Assert.Contains("Газовые гиганты", ex.Message);
    }

    [Fact]
    public void Star_CannotBeUsedForBase()
    {
        BaseSite star = BaseSiteGenerator.GenerateStar(Seed, 0, 1, 0);
        BaseResult validation = BaseSystem.ValidateSite(star);

        Assert.False(validation.Success);
        Assert.Equal(BaseErrorCode.SiteNotAllowed, validation.Code);
        Assert.Contains("Звёзды", validation.Message);

        bool created = BaseSystem.TryCreateState(star, out BaseState? state, out BaseResult result);
        Assert.False(created);
        Assert.Null(state);
        Assert.Equal(BaseErrorCode.SiteNotAllowed, result.Code);
        Assert.Throws<ArgumentException>(() => BaseSystem.CreateState(star));
    }

    [Fact]
    public void Generate_DispatchesPlanetaryOrOrbital()
    {
        BaseSite space = BaseSiteGenerator.Generate(Seed, 0, 1, 2, 5);
        BaseSite orbital = BaseSiteGenerator.GenerateOrbital(Seed, 0, 1, 2, 5);
        AssertSameSite(orbital, space);

        BaseSite planet = BaseSiteGenerator.Generate(Seed, 0, 1, 2, 5, PlanetType.Ice);
        BaseSite planetary = BaseSiteGenerator.GeneratePlanetary(Seed, 0, 1, 2, PlanetType.Ice, 5);
        AssertSameSite(planetary, planet);
    }

    [Fact]
    public void InvalidArguments_Throw()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => BaseSiteGenerator.GenerateOrbital(Seed, -1, 0, 0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => BaseSiteGenerator.GenerateOrbital(Seed, 0, -1, 0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => BaseSiteGenerator.GenerateOrbital(Seed, 0, 0, -1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => BaseSiteGenerator.GeneratePlanetary(Seed, 0, 0, 0, (PlanetType)999, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => BaseSiteGenerator.GenerateStar(Seed, 0, 0, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => BaseSiteGenerator.KeplerPeriodSeconds(0.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => BaseSiteGenerator.KeplerPeriodSeconds(double.NaN));
    }

    [Fact]
    public void KeplerPeriod_FollowsThirdLaw()
    {
        Assert.Equal(BaseSiteGenerator.SecondsPerJulianYear, BaseSiteGenerator.KeplerPeriodSeconds(1.0), 6);
        Assert.Equal(BaseSiteGenerator.SecondsPerJulianYear * 8.0, BaseSiteGenerator.KeplerPeriodSeconds(4.0), 3);
        Assert.Equal(BaseSiteGenerator.SecondsPerJulianYear / 8.0, BaseSiteGenerator.KeplerPeriodSeconds(0.25), 3);
    }

    private static void AssertLayout(BaseSite site)
    {
        Assert.Equal(BaseSiteGenerator.GetSlotCount(site.Size), site.SlotCount);
        Assert.InRange(site.SlotCount, 4, BaseSiteGenerator.MaxSiteSlots);
        Assert.Equal(site.SlotCount, site.Restrictions.MaxModules);
        Assert.InRange(site.Restrictions.BuildSpeedPercent, 50, 150);
        Assert.InRange(site.Restrictions.PowerEfficiencyPercent, 50, 150);
        Assert.InRange(site.Restrictions.DefenseBonusPercent, 0, 50);
        Assert.Equal(site.Size switch
        {
            BaseSiteSize.Small => BaseSiteClass.Outpost,
            BaseSiteSize.Medium => BaseSiteClass.Station,
            _ => BaseSiteClass.Fortress,
        }, site.SiteClass);
        Assert.NotEqual(0UL, site.SiteSeed);
        Assert.NotEqual(0UL, site.SiteKey);

        int primaryCount = 0;
        for (int i = 0; i < site.Slots.Count; i++)
        {
            BaseSlot slot = site.Slots[i];
            Assert.Equal(i, slot.Index);
            Assert.Equal(slot.Section, slot.GridY);
            Assert.Equal(slot.Column, slot.GridX);
            Assert.InRange(slot.Column, 0, 2);
            Assert.InRange(slot.Section, 0, 2);
            if (slot.IsPrimary)
            {
                primaryCount++;
                Assert.Equal(0, slot.Index);
            }
        }

        Assert.Equal(1, primaryCount);
    }

    private static void AssertSameSite(BaseSite first, BaseSite second)
    {
        Assert.Equal(first.WorldSeed, second.WorldSeed);
        Assert.Equal(first.GalaxyIndex, second.GalaxyIndex);
        Assert.Equal(first.SystemIndex, second.SystemIndex);
        Assert.Equal(first.BodyIndex, second.BodyIndex);
        Assert.Equal(first.Anchor, second.Anchor);
        Assert.Equal(first.SiteSeed, second.SiteSeed);
        Assert.Equal(first.SiteKey, second.SiteKey);
        Assert.Equal(first.Kind, second.Kind);
        Assert.Equal(first.Size, second.Size);
        Assert.Equal(first.SiteClass, second.SiteClass);
        Assert.Equal(first.PlanetType, second.PlanetType);
        Assert.Equal(first.CanBuild, second.CanBuild);
        Assert.Equal(first.RestrictionReason, second.RestrictionReason);
        Assert.Equal(first.Restrictions, second.Restrictions);
        Assert.Equal(first.Orbit, second.Orbit);

        Assert.Equal(first.Slots.Count, second.Slots.Count);
        for (int i = 0; i < first.Slots.Count; i++)
        {
            Assert.Equal(first.Slots[i], second.Slots[i]);
        }

        Assert.Equal(first.ResourceVeins.Count, second.ResourceVeins.Count);
        for (int i = 0; i < first.ResourceVeins.Count; i++)
        {
            Assert.Equal(first.ResourceVeins[i], second.ResourceVeins[i]);
        }

        Assert.Equal(first.Hazards.Count, second.Hazards.Count);
        for (int i = 0; i < first.Hazards.Count; i++)
        {
            Assert.Equal(first.Hazards[i], second.Hazards[i]);
        }

        Assert.Equal(first.HasHazard(BaseHazardKind.PirateRaid), second.HasHazard(BaseHazardKind.PirateRaid));
        Assert.Equal(first.MaxHazardSeverity, second.MaxHazardSeverity);
    }
}
