using System;
using System.Collections.Generic;
using System.Linq;
using DarkSpace.Core.Data;
using DarkSpace.Core.Rover;
using DarkSpace.Core.Rover.Planets;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты каталога профилей ровера: все сажаемые биомы, границы физики, HUD и рельеф.</summary>
public sealed class RoverPlanetCatalogTests
{
    public static IEnumerable<object[]> LandableTypes
        => RoverPlanetCatalog.LandableTypes.Select(type => new object[] { type });

    [Fact]
    public void Catalog_CoversEveryLandablePlanetType_AndRejectsGasGiant()
    {
        Assert.Equal(9, RoverPlanetCatalog.Count);
        Assert.Equal(9, RoverPlanetCatalog.LandableTypes.Count);
        Assert.Equal(9, RoverPlanetCatalog.LandableTypes.Distinct().Count());

        foreach (PlanetType type in Enum.GetValues<PlanetType>())
        {
            if (type == PlanetType.GasGiant)
            {
                Assert.False(RoverPlanetCatalog.IsLandable(type));
                Assert.False(RoverPlanetCatalog.TryGet(type, out RoverPlanetProfile? gas));
                Assert.Null(gas);
                Assert.Throws<ArgumentOutOfRangeException>(() => RoverPlanetCatalog.Get(type));
            }
            else
            {
                Assert.True(RoverPlanetCatalog.IsLandable(type), $"Нет профиля ровера для {type}.");
                Assert.Contains(type, RoverPlanetCatalog.LandableTypes);
            }
        }
    }

    [Theory]
    [MemberData(nameof(LandableTypes))]
    public void Profile_ValidatesAndKeepsIdentity(PlanetType type)
    {
        RoverPlanetProfile profile = RoverPlanetCatalog.Get(type);
        profile.Validate();

        Assert.Equal(type, profile.Type);
        Assert.False(string.IsNullOrWhiteSpace(profile.DisplayName));
        Assert.False(string.IsNullOrWhiteSpace(profile.Note));
        Assert.True(profile.BurrowMaxDepthMeters > 0.0);
        Assert.Equal(profile, RoverPlanetCatalog.Get(type));
        Assert.Same(profile, RoverPlanetCatalog.Get(type));
    }

    [Theory]
    [MemberData(nameof(LandableTypes))]
    public void EffectiveConfig_StaysInsidePhysicsBounds_ForCleanAndDustyRover(PlanetType type)
    {
        RoverPlanetProfile profile = RoverPlanetCatalog.Get(type);
        double[] dustLevels = { 0.0, 0.5, 1.0 };
        foreach (double dust in dustLevels)
        {
            RoverConfig effective = RoverPlanetRules.GetEffectiveConfig(profile, dust);
            effective.Validate();

            Assert.InRange(effective.BaseGrip, RoverPlanetRules.MinEffectiveGrip, RoverPlanetRules.MaxEffectiveGrip);
            Assert.InRange(
                effective.MaxForwardSpeedKmH,
                RoverPlanetRules.MinEffectiveForwardSpeedKmH,
                RoverPlanetRules.MaxEffectiveForwardSpeedKmH);
            Assert.InRange(
                effective.MaxReverseSpeedKmH,
                RoverPlanetRules.MinEffectiveReverseSpeedKmH,
                RoverPlanetRules.MaxEffectiveReverseSpeedKmH);
            Assert.InRange(
                effective.MaxSteerRateDegPerSecond,
                RoverPlanetRules.MinEffectiveSteerDegPerSecond,
                RoverPlanetRules.MaxEffectiveSteerDegPerSecond);
            Assert.InRange(
                effective.RolloverSlopeDeg,
                RoverPlanetRules.MinEffectiveRolloverDeg,
                RoverPlanetRules.MaxEffectiveRolloverDeg);
            Assert.True(effective.IdleBatteryPerSecond > 0.0);
            Assert.True(effective.DriveBatteryPerSecond > 0.0);
            Assert.True(effective.DrillBatteryPerSecond > 0.0);
            Assert.True(effective.RegenPerSecond > 0.0);

            double climb = RoverSystem.GetMaxClimbableSlopeDeg(type, RoverUpgrade.None, effective);
            Assert.InRange(climb, 1.0, 60.0);
            double slopeLimit = RoverSystem.GetSlopeSpeedLimitKmH(20.0, RoverUpgrade.None, effective);
            Assert.True(slopeLimit <= effective.MaxForwardSpeedKmH + 1e-9);
            Assert.True(slopeLimit > 0.0);
        }
    }

    [Theory]
    [MemberData(nameof(LandableTypes))]
    public void EffectiveConfig_DustReducesGripAndSpeed_WithoutBreakingBounds(PlanetType type)
    {
        RoverPlanetProfile profile = RoverPlanetCatalog.Get(type);
        RoverConfig clean = RoverPlanetRules.GetEffectiveConfig(profile, 0.0);
        RoverConfig dirty = RoverPlanetRules.GetEffectiveConfig(profile, 1.0);

        Assert.True(clean.BaseGrip >= dirty.BaseGrip);
        Assert.True(clean.MaxForwardSpeedKmH >= dirty.MaxForwardSpeedKmH);
        Assert.True(clean.IdleBatteryPerSecond <= dirty.IdleBatteryPerSecond);
        Assert.True(double.IsFinite(dirty.BaseGrip));
        Assert.True(double.IsFinite(dirty.MaxForwardSpeedKmH));
    }

    [Fact]
    public void HazardChannels_CoverAllFlags_AndHaveStableOrder()
    {
        RoverBiomeHazard combined = RoverBiomeHazard.None;
        foreach (RoverBiomeHazard channel in RoverPlanetRules.HazardChannels)
        {
            combined |= channel;
        }

        Assert.Equal(RoverBiomeHazard.All, combined);
        Assert.Equal(10, RoverPlanetRules.HazardChannels.Count);
        Assert.Equal(RoverBiomeHazard.Dust, RoverPlanetRules.HazardChannels[0]);
        Assert.Equal(RoverBiomeHazard.Anomaly, RoverPlanetRules.HazardChannels[^1]);
    }

    [Fact]
    public void Kits_AllCoversEveryKitFlag()
    {
        RoverPlanetKit combined = RoverPlanetKit.None;
        foreach (RoverPlanetKit kit in new[]
                 {
                     RoverPlanetKit.DustFilter,
                     RoverPlanetKit.ThermalShell,
                     RoverPlanetKit.RadiationLiner,
                     RoverPlanetKit.AcidCoating,
                     RoverPlanetKit.DeepAuger,
                 })
        {
            combined |= kit;
        }

        Assert.Equal(RoverPlanetKit.All, combined);
    }

    [Theory]
    [MemberData(nameof(LandableTypes))]
    public void HudPreview_ForEveryBiome_IsDeterministic(PlanetType type)
    {
        RoverPlanetHudData first = RoverPlanetHud.BuildPreview(type);
        RoverPlanetHudData second = RoverPlanetHud.BuildPreview(type);

        Assert.Equal(first.ToLines(), second.ToLines());
        Assert.Contains("РОВЕР", first.Title);
        Assert.False(first.Deployed);
        Assert.Equal(type, first.PlanetType);
        Assert.InRange(first.BatteryPercent, 0.0, 100.0);
        Assert.InRange(first.GripPercent, 1.0, 100.0);
        Assert.InRange(first.BurrowProgress01, 0.0, 1.0);

        IReadOnlyList<string> hazardNames = RoverPlanetHud.HazardNames(RoverPlanetCatalog.Get(type).Hazards);
        Assert.NotEmpty(hazardNames);
        Assert.Contains(hazardNames[0], first.HazardLine);
    }

    [Theory]
    [MemberData(nameof(LandableTypes))]
    public void TerrainLink_ForEveryBiome_RoundTripsLocalToWorldAndBack(PlanetType type)
    {
        RoverContext context = RoverTestKit.CreateContext(type);
        RoverPlanetTerrainLink link = RoverPlanetTerrainLink.Create(
            context.Planet,
            context.Site,
            new Vector3D(0.7, -0.5, 0.25),
            RoverPlanetTerrainLink.DefaultChunkSizeKm);

        Assert.Equal(type, link.PlanetType);
        Assert.Equal(context.Site.Seed, link.SiteSeed);
        Assert.Equal(RoverPlanetTerrainLink.DefaultLodRingKm.Count, link.LodRingKm.Count);
        Assert.True(link.ChunkSizeKm > 0.0);

        const double xKm = 0.3;
        const double zKm = -0.45;
        const double yKm = 0.012;
        Vector3D world = link.LocalToWorldAu(xKm, yKm, zKm);
        Vector3D local = link.WorldToLocalKm(world);

        RoverTestKit.Close(xKm, local.X, 1e-6);
        RoverTestKit.Close(yKm, local.Y, 1e-6);
        RoverTestKit.Close(zKm, local.Z, 1e-6);

        RoverTerrainSample sample = link.Sample(0.0, 0.0, 90.0);
        Assert.True(double.IsFinite(sample.HeightKm));
        Assert.InRange(sample.SlopeDeg, 0.0, 90.0);
        Assert.Equal(0, link.GetLodRing(0.0, 0.0));
        Assert.Equal(1, link.GetLodRing(0.3, 0.0));
        Assert.Equal(2, link.GetLodRing(0.0, 1.4));
        Assert.Equal(-1, link.GetLodRing(0.0, 5.0));
        Assert.Equal(-1, link.GetLodRing(double.NaN, 0.0));
        Assert.True(link.ToSurfaceAnchor().UpDirection.Length > 0.9);
    }

    [Fact]
    public void TerrainLink_RejectsGasGiantAndInvalidInput()
    {
        RoverContext gas = RoverTestKit.CreateContext(PlanetType.GasGiant);
        Assert.Throws<ArgumentOutOfRangeException>(() => RoverPlanetTerrainLink.Create(
            gas.Planet,
            gas.Site,
            new Vector3D(0.0, 0.0, 0.0)));

        RoverContext rocky = RoverTestKit.CreateContext(PlanetType.Rocky);
        RoverPlanetTerrainLink link = RoverPlanetTerrainLink.Create(rocky.Planet, rocky.Site, default);
        Assert.Throws<ArgumentOutOfRangeException>(() => link.LocalToWorldAu(double.NaN, 0.0, 0.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => link.WorldToLocalKm(new Vector3D(double.NaN, 0.0, 0.0)));
        Assert.Throws<ArgumentOutOfRangeException>(() => link.Sample(double.NaN, 0.0, 0.0));
        Assert.Equal(RoverPlanetTerrainLink.DefaultChunkSizeKm, link.ChunkSizeKm);
    }
}