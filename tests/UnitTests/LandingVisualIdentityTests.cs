using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Landing;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Surface;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Physics;
using DarkSpace.Core.Systems.Planets;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты единого визуального паспорта посадки: тип, палитра, биом, канонические сиды и сторона дня
/// одинаковы на снижении, касании, поверхности и взлёте; 2D-пейзаж касания не подменяется чужой планетой.
/// </summary>
public sealed class LandingVisualIdentityTests
{
    private static PlanetData Planet(PlanetType type, ulong seed = 0x5EED1234UL) => new(
        "Test",
        type,
        1.0,
        "a",
        12.0,
        false,
        false,
        false,
        Array.Empty<string>(),
        "d",
        seed);

    private static SystemBody Body(PlanetData planet) => new(
        0,
        new OrbitData(0, 1.0, 0.05, 0.0, 0.0, 0.0, 0.0, 600.0, 1UL),
        planet,
        ScaleModelV2.PlanetRadiusAu(planet.Type));

    private static LandingSnapshot Snapshot(
        PlanetType type,
        LandingPhase phase,
        double progress,
        ulong siteSeed = 0xABCDEFUL,
        LandingSiteKind kind = LandingSiteKind.OpenGround)
        => new(
            phase,
            0,
            progress,
            0.0,
            0.0,
            12.5,
            -45.25,
            90.0,
            kind,
            siteSeed,
            Planet(type).Gravity);

    private static SurfaceAnchor Anchor(PlanetData planet, LandingSnapshot landing)
    {
        Vector3D direction = SurfaceAnchor.DirectionFromDegrees(landing.SiteLatitudeDeg, landing.SiteLongitudeDeg);
        SystemBody body = Body(planet);
        LandingSite site = LandingSiteGenerator.Resolve(body, direction);
        return SurfaceAnchor.Create(site, body.Radius, new Vector3D(0.8, 0.1, -0.2), 0);
    }

    [Fact]
    public void LandingVisualIdentity_IsIdenticalAcrossDescentTouchdownSurfaceAndTakeoff()
    {
        PlanetData planet = Planet(PlanetType.Ice);
        LandingSnapshot descent = Snapshot(PlanetType.Ice, LandingPhase.Descent, 0.35);
        LandingSnapshot touchdown = Snapshot(PlanetType.Ice, LandingPhase.Descent, 0.94);
        LandingSnapshot landed = Snapshot(PlanetType.Ice, LandingPhase.Landed, 1.0);
        LandingSnapshot takeoff = Snapshot(PlanetType.Ice, LandingPhase.Takeoff, 0.4);
        SurfaceAnchor anchor = Anchor(planet, landed);
        Vector3D worldToSun = new Vector3D(0.3, 0.7, -0.2);

        LandingVisualIdentity a = LandingVisualIdentity.Create(planet, descent, worldToSun, anchor);
        LandingVisualIdentity b = LandingVisualIdentity.Create(planet, touchdown, worldToSun, anchor);
        LandingVisualIdentity c = LandingVisualIdentity.Create(planet, landed, worldToSun, anchor);
        LandingVisualIdentity d = LandingVisualIdentity.Create(planet, takeoff, worldToSun, anchor);

        // Фаза/прогресс не влияют на визуал: одна и та же планета/площадка/сторона дня.
        Assert.Equal(a, b);
        Assert.Equal(a, c);
        Assert.Equal(a, d);
        Assert.Equal(0, a.BodyIndex);
        Assert.Equal(PlanetType.Ice, a.Type);
        Assert.Equal(LandingBiome.Ice, a.Biome);
        Assert.Equal(LandingTerrainVisual.IceMoon, a.TerrainVisual);
        Assert.Equal(0xABCDEFUL, a.SiteSeed);
        Assert.Equal(PlanetPalettes.For(PlanetType.Ice), a.Palette);
        Assert.Equal(a.VisualSeed, c.VisualSeed);
        Assert.Equal(a.OverlaySeed, c.OverlaySeed);
        Assert.Equal(a.SkySeed01, c.SkySeed01, 15);
        Assert.Equal(a.TerrainSeed01, c.TerrainSeed01, 15);
        Assert.Equal(a.Sun, c.Sun);
        Assert.Equal(a.Look, c.Look);
    }

    [Fact]
    public void LandingVisualIdentity_OneSeedAndPaletteDriveDescentAndSurface()
    {
        PlanetData planet = Planet(PlanetType.Desert, 0x1122334455UL);
        LandingSnapshot landing = Snapshot(PlanetType.Desert, LandingPhase.Landed, 1.0, 0x998877UL);
        SurfaceAnchor anchor = Anchor(planet, landing);
        Vector3D worldToSun = new Vector3D(-0.4, 0.2, 0.9);

        LandingVisualIdentity first = LandingVisualIdentity.Create(planet, landing, worldToSun, anchor);
        LandingVisualIdentity second = LandingVisualIdentity.Create(planet, landing, worldToSun, anchor);
        Assert.Equal(first, second);

        // Палитра, производные цвета и биом — строго из типа планеты (без «другой планеты»).
        PlanetPalette palette = PlanetPalettes.For(PlanetType.Desert);
        Assert.Equal(palette, first.Palette);
        Assert.Equal(palette.Deep, first.Look.Low);
        Assert.Equal(palette.Land, first.Look.Mid);
        Assert.Equal(palette.High, first.Look.High);
        Assert.Equal(LandingBiome.Desert, first.Biome);
        Assert.Equal(LandingTerrainVisual.Sand, first.TerrainVisual);
        Assert.InRange(first.OverlaySeed, 0.0, 4097.0);
        Assert.InRange(first.SkySeed01, 0.0, 1.0);
        Assert.InRange(first.TerrainSeed01, 0.0, 1.0);

        // Смена сида планеты/площадки/типа меняет канонические сиды и облик, но не оставляет старый.
        LandingVisualIdentity otherSite = LandingVisualIdentity.Create(
            planet,
            landing with { SiteSeed = 0x998878UL },
            worldToSun,
            anchor);
        Assert.NotEqual(first.OverlaySeed, otherSite.OverlaySeed);
        Assert.NotEqual(first.VisualSeed, otherSite.VisualSeed);

        LandingVisualIdentity otherPlanet = LandingVisualIdentity.Create(
            Planet(PlanetType.Desert, 0x1122334456UL),
            landing,
            worldToSun,
            anchor);
        Assert.NotEqual(first.VisualSeed, otherPlanet.VisualSeed);
        Assert.Equal(first.Biome, otherPlanet.Biome);
        Assert.Equal(first.Palette, otherPlanet.Palette);

        LandingVisualIdentity otherType = LandingVisualIdentity.Create(
            Planet(PlanetType.Volcanic, 0x1122334455UL),
            landing,
            worldToSun,
            anchor);
        Assert.NotEqual(first.Biome, otherType.Biome);
        Assert.NotEqual(first.Palette, otherType.Palette);
        Assert.NotEqual(first.VisualSeed, otherType.VisualSeed);
        Assert.Equal(LandingBiome.Volcanic, otherType.Biome);
        Assert.Equal(LandingTerrainVisual.Red, otherType.TerrainVisual);
        Assert.NotEqual(first.Look.High, otherType.Look.High);
        Assert.True(otherType.Look.EmissiveStrength > 0.0f);
    }

    [Fact]
    public void LandingVisualIdentity_EveryLandableTypeUsesItsOwnBiomeAndPalette_RegressionNoSecondPlanet()
    {
        LandingPhase[] phases = { LandingPhase.Descent, LandingPhase.Landed, LandingPhase.Takeoff };
        foreach (PlanetType type in Enum.GetValues<PlanetType>())
        {
            if (type == PlanetType.GasGiant)
            {
                continue;
            }

            PlanetData planet = Planet(type, 0x1234UL);
            LandingSnapshot landing = Snapshot(type, LandingPhase.Landed, 1.0);
            SurfaceAnchor anchor = Anchor(planet, landing);
            LandingVisualIdentity identity = LandingVisualIdentity.Create(planet, landing, new Vector3D(0.5, 0.1, 0.2), anchor);

            Assert.Equal(type, identity.Type);
            Assert.Equal(LandingVisualIdentity.BiomeFor(type), identity.Biome);
            Assert.Equal(LandingVisualIdentity.TerrainVisualFor(type), identity.TerrainVisual);
            Assert.Equal(PlanetPalettes.For(type), identity.Palette);
            Assert.Equal(identity.Palette.Deep, identity.Look.Low);
            Assert.Equal(identity.Palette.Land, identity.Look.Mid);
            Assert.Equal(identity.Palette.High, identity.Look.High);
            Assert.Equal(identity.Palette.EmissiveColor, identity.Look.Emissive);
            Assert.False(double.IsNaN(identity.OverlaySeed));
            Assert.True(double.IsFinite(identity.OverlaySeed));

            // Все фазы дают одинаковый облик (descent → touchdown → surface → takeoff).
            foreach (LandingPhase phase in phases)
            {
                LandingVisualIdentity phaseIdentity = LandingVisualIdentity.Create(
                    planet,
                    Snapshot(type, phase, phase == LandingPhase.Landed ? 1.0 : 0.6),
                    new Vector3D(0.5, 0.1, 0.2),
                    anchor);
                Assert.Equal(identity.Look, phaseIdentity.Look);
                Assert.Equal(identity.OverlaySeed, phaseIdentity.OverlaySeed);
                Assert.Equal(identity.TerrainVisual, phaseIdentity.TerrainVisual);
            }
        }

        // Регрессия «другая планета»: ледяной мир на касании не подменяется серой Луной/бесплодным
        // шейдером, экзотика — горами, а токсичный/радиоактивный — дефолтным бесплодным без палитры.
        Assert.Equal(LandingTerrainVisual.IceMoon, LandingVisualIdentity.TerrainVisualFor(PlanetType.Ice));
        Assert.Equal(LandingBiome.Ice, LandingVisualIdentity.BiomeFor(PlanetType.Ice));
        Assert.Equal(LandingTerrainVisual.Mountain, LandingVisualIdentity.TerrainVisualFor(PlanetType.Exotic));
        Assert.Equal(LandingTerrainVisual.Barren, LandingVisualIdentity.TerrainVisualFor(PlanetType.Toxic));
        Assert.Equal(LandingTerrainVisual.Barren, LandingVisualIdentity.TerrainVisualFor(PlanetType.Radioactive));
        Assert.Equal(LandingTerrainVisual.Coast, LandingVisualIdentity.TerrainVisualFor(PlanetType.Oceanic));
        Assert.Equal(LandingTerrainVisual.Forest, LandingVisualIdentity.TerrainVisualFor(PlanetType.Jungle));
        Assert.Equal(LandingTerrainVisual.Red, LandingVisualIdentity.TerrainVisualFor(PlanetType.Volcanic));
        Assert.Equal(LandingTerrainVisual.Sand, LandingVisualIdentity.TerrainVisualFor(PlanetType.Desert));

        LandingVisualIdentity ice = LandingVisualIdentity.Create(
            PlanetType.Ice, 0x5EED1234UL, 2UL, LandingSiteKind.OpenGround, new Vector3D(0, 1, 0));
        LandingVisualIdentity rocky = LandingVisualIdentity.Create(
            PlanetType.Rocky, 0x5EED1234UL, 2UL, LandingSiteKind.OpenGround, new Vector3D(0, 1, 0));
        Assert.NotEqual(ice.Look.Mid, rocky.Look.Mid);
        Assert.NotEqual(ice.Look.SkyHorizon, rocky.Look.SkyHorizon);
        Assert.True(ice.Atmosphere.HasClouds);
        Assert.True(ice.Look.CloudAmount > rocky.Look.CloudAmount);
        Assert.True(rocky.Look.StarDensity > ice.Look.StarDensity);
    }

    [Fact]
    public void SurfaceSun_ProjectsOrbitalStarIntoSurfaceFrame_AndDaySideMatchesPlanet()
    {
        PlanetData planet = Planet(PlanetType.Oceanic);
        LandingSnapshot landing = Snapshot(PlanetType.Oceanic, LandingPhase.Landed, 1.0);
        SurfaceAnchor anchor = Anchor(planet, landing);

        // Светило над площадкой → локальный +Y, полный день.
        SurfaceSun noon = SurfaceSun.Resolve(anchor.UpDirection, anchor);
        V3Close(new Vector3D(0.0, 1.0, 0.0), noon.LocalDirection, 1e-9);
        Assert.True(noon.IsDaySide);
        Assert.Equal(1.0, noon.Daylight01, 12);
        Assert.Equal(1.0, noon.Elevation, 12);

        // Светило под горизонтом → ночная сторона, свет и тени не «дневные».
        SurfaceSun night = SurfaceSun.Resolve(anchor.UpDirection * -1.0, anchor);
        V3Close(new Vector3D(0.0, -1.0, 0.0), night.LocalDirection, 1e-9);
        Assert.False(night.IsDaySide);
        Assert.Equal(0.0, night.Daylight01, 12);
        LandingVisualIdentity dayId = LandingVisualIdentity.Create(
            PlanetType.Oceanic, 10UL, 20UL, LandingSiteKind.OpenGround, anchor.UpDirection, anchor);
        LandingVisualIdentity nightId = LandingVisualIdentity.Create(
            PlanetType.Oceanic, 10UL, 20UL, LandingSiteKind.OpenGround, anchor.UpDirection * -1.0, anchor);
        Assert.True(dayId.Look.SunLightEnergy > nightId.Look.SunLightEnergy);
        Assert.True(dayId.Look.AmbientEnergy > nightId.Look.AmbientEnergy);

        // Локальные оси: X — вправо, Z — назад (нос смотрит в −Forward).
        SurfaceSun right = SurfaceSun.Resolve(anchor.RightDirection, anchor);
        V3Close(new Vector3D(1.0, 0.0, 0.0), right.LocalDirection, 1e-9);
        SurfaceSun forward = SurfaceSun.Resolve(anchor.ForwardDirection, anchor);
        V3Close(new Vector3D(0.0, 0.0, -1.0), forward.LocalDirection, 1e-9);
        SurfaceSun back = SurfaceSun.Resolve(anchor.ForwardDirection * -1.0, anchor);
        V3Close(new Vector3D(0.0, 0.0, 1.0), back.LocalDirection, 1e-9);

        // Нулевое направление/отсутствие якоря — детерминированный запасной вариант.
        Assert.Equal(SurfaceSun.Default, SurfaceSun.Resolve(Vector3D.Zero, anchor));
        Assert.Equal(SurfaceSun.Default, SurfaceSun.Resolve(anchor.UpDirection, null));
    }

    [Fact]
    public void PlanetPalettes_CoverAllTypesDeterministically_AndKeepKeyColors()
    {
        foreach (PlanetType type in Enum.GetValues<PlanetType>())
        {
            PlanetPalette a = PlanetPalettes.For(type);
            PlanetPalette b = PlanetPalettes.For(type);
            Assert.Equal(a, b);
        }

        Assert.True(PlanetPalettes.For(PlanetType.Oceanic).HasWater);
        Assert.True(PlanetPalettes.For(PlanetType.Jungle).HasWater);
        Assert.True(PlanetPalettes.For(PlanetType.GasGiant).GasBands);
        Assert.Equal(1.0f, PlanetPalettes.For(PlanetType.Volcanic).Emissive);
        Assert.True(PlanetPalettes.For(PlanetType.Radioactive).Emissive > 0.0f);
        Assert.Equal(0.0f, PlanetPalettes.For(PlanetType.Ice).Emissive);
    }

    private static void V3Close(Vector3D expected, Vector3D actual, double tolerance)
    {
        V2TestKit.Close(expected.X, actual.X, tolerance);
        V2TestKit.Close(expected.Y, actual.Y, tolerance);
        V2TestKit.Close(expected.Z, actual.Z, tolerance);
    }
}
