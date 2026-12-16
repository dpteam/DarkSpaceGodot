using System;
using System.Collections.Generic;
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
/// Инварианты единого непрерывного мира посадки: палитра планеты — единственный источник неба,
/// дымки, света и свечения на всех стадиях; лавовый мир тёмный в целом и яркий у лавы, ледяной —
/// холодный и светлый, экзотический — со своим фиолетовым обликом; дымка перехода выводится из
/// палитры и не зависит от стороны дня.
/// </summary>
public sealed class LandingContinuityTests
{
    private static readonly SurfaceSun Day = new(new Vector3D(0.45, 0.55, -0.65).Normalized());
    private static readonly SurfaceSun Night = new(new Vector3D(0.45, -0.55, -0.65).Normalized());

    private static LandingSurfaceLook LookFor(PlanetType type, SurfaceSun sun)
        => LandingSurfaceLook.From(PlanetPalettes.For(type), LandingVisualIdentity.BiomeFor(type), sun);

    [Fact]
    public void Volcanic_DarkAshWorldWithBrightLavaGlow()
    {
        PlanetPalette palette = PlanetPalettes.For(PlanetType.Volcanic);
        LandingSurfaceLook day = LookFor(PlanetType.Volcanic, Day);
        LandingSurfaceLook night = LookFor(PlanetType.Volcanic, Night);
        LandingSurfaceLook ice = LookFor(PlanetType.Ice, Day);
        LandingSurfaceLook desert = LookFor(PlanetType.Desert, Day);

        // Рельеф и свечение — строго из палитры.
        Assert.Equal(palette.Deep, day.Low);
        Assert.Equal(palette.Land, day.Mid);
        Assert.Equal(palette.High, day.High);
        Assert.Equal(palette.EmissiveColor, day.Emissive);
        Assert.True(palette.Emissive >= 1.0f);
        Assert.True(palette.EmissiveColor.R > palette.EmissiveColor.B);

        // Мрачное пепельное небо: тёмный зенит, багровое зарево у горизонта, тёплый пепел в дымке.
        Assert.True(LandingSurfaceLook.Luminance(day.SkyTop) < 0.12f);
        Assert.True(LandingSurfaceLook.Luminance(day.SkyHorizon) > LandingSurfaceLook.Luminance(day.SkyTop));
        Assert.True(day.SkyHorizon.R > day.SkyHorizon.B * 3.0f);
        Assert.True(day.Fog.R > day.Fog.B * 2.0f);
        Assert.True(LandingSurfaceLook.Luminance(day.GroundColor) < LandingSurfaceLook.Luminance(day.Fog));

        // Общий свет тусклый (день не пересвечивает), но солнце тёплое и даёт длинные тени.
        Assert.True(day.AmbientEnergy < 0.4f);
        Assert.True(day.AmbientEnergy < ice.AmbientEnergy);
        Assert.True(day.AmbientEnergy < desert.AmbientEnergy);
        Assert.True(day.SunLightEnergy > night.SunLightEnergy);
        Assert.True(day.SunLightEnergy < ice.SunLightEnergy);
        Assert.True(day.AmbientEnergy > night.AmbientEnergy);
        Assert.True(day.SunLightColor.R > day.SunLightColor.B);
        Assert.True(day.SunColor.R > day.SunColor.B);

        // Скалы темнее свечения (тёмный базальт с тлеющими прожилками), свечение — от Emissive-цвета палитры.
        Assert.True(day.EmissiveStrength > 0.5f);
        Assert.True(day.EmissiveStrength < 1.5f);
        Assert.True(LandingSurfaceLook.Luminance(day.Accent) < LandingSurfaceLook.Luminance(day.Emissive));

        // Дымка перехода и тепловой тинт — из палитры, дымка не зависит от стороны дня; тинт светится.
        Assert.Equal(day.Haze, night.Haze);
        Assert.True(day.Haze.R > day.Haze.B * 2.0f);
        Assert.True(day.EntryHeatColor.R > day.EntryHeatColor.B * 2.0f);
        Assert.Equal(day.EmissiveStrength, night.EmissiveStrength);

        // Детерминизм.
        Assert.Equal(day, LookFor(PlanetType.Volcanic, Day));
    }

    [Fact]
    public void Ice_ColdBrightBluishWorld()
    {
        PlanetPalette palette = PlanetPalettes.For(PlanetType.Ice);
        LandingSurfaceLook day = LookFor(PlanetType.Ice, Day);
        LandingSurfaceLook night = LookFor(PlanetType.Ice, Night);
        LandingSurfaceLook rocky = LookFor(PlanetType.Rocky, Day);
        LandingSurfaceLook volcanic = LookFor(PlanetType.Volcanic, Day);

        Assert.Equal(palette.High, day.High);
        Assert.Equal(palette.EmissiveColor, day.Emissive);
        Assert.Equal(0.0f, day.EmissiveStrength);
        Assert.True(day.SkyTop.B > day.SkyTop.R);
        Assert.True(day.SkyHorizon.B > day.SkyHorizon.R);
        Assert.True(day.Fog.B > day.Fog.R);
        Assert.True(day.Haze.B > day.Haze.R);
        Assert.True(day.SunColor.B >= day.SunColor.R);
        Assert.True(day.AmbientEnergy > 0.5f);
        Assert.True(day.SunLightEnergy > 1.0f);
        Assert.True(day.AmbientEnergy > night.AmbientEnergy);
        Assert.True(day.SunLightEnergy > night.SunLightEnergy);
        Assert.True(LandingSurfaceLook.Luminance(day.SkyHorizon) > LandingSurfaceLook.Luminance(rocky.SkyHorizon));
        Assert.True(day.AmbientEnergy > rocky.AmbientEnergy);
        Assert.True(day.AmbientEnergy > volcanic.AmbientEnergy);
        Assert.Equal(day.Haze, night.Haze);
    }

    [Fact]
    public void Exotic_HasItsOwnPurpleCrystalLook()
    {
        LandingSurfaceLook exotic = LookFor(PlanetType.Exotic, Day);
        LandingSurfaceLook night = LookFor(PlanetType.Exotic, Night);

        Assert.True(exotic.SkyTop.R > exotic.SkyTop.G && exotic.SkyTop.B > exotic.SkyTop.G);
        Assert.True(exotic.SkyHorizon.R > exotic.SkyHorizon.G && exotic.SkyHorizon.B > exotic.SkyHorizon.G);
        Assert.True(exotic.EmissiveStrength > 0.0f);
        Assert.True(exotic.SunColor.R > exotic.SunColor.G && exotic.SunColor.B > exotic.SunColor.G);
        Assert.True(exotic.SunLightEnergy > night.SunLightEnergy);
        Assert.Equal(exotic.Haze, night.Haze);

        foreach (PlanetType other in Enum.GetValues<PlanetType>())
        {
            if (other == PlanetType.Exotic || other == PlanetType.GasGiant)
            {
                continue;
            }

            LandingSurfaceLook otherLook = LookFor(other, Day);
            Assert.NotEqual(exotic.SkyHorizon, otherLook.SkyHorizon);
            Assert.NotEqual(exotic.Haze, otherLook.Haze);
        }
    }

    [Fact]
    public void EveryLandableType_SkyFogAndHazeComeFromItsOwnPalette()
    {
        var horizons = new HashSet<LandingSurfaceLook>();
        foreach (PlanetType type in Enum.GetValues<PlanetType>())
        {
            if (type == PlanetType.GasGiant)
            {
                continue;
            }

            PlanetPalette palette = PlanetPalettes.For(type);
            LandingSurfaceLook day = LookFor(type, Day);
            LandingSurfaceLook night = LookFor(type, Night);
            Assert.Equal(palette.Deep, day.Low);
            Assert.Equal(palette.Land, day.Mid);
            Assert.Equal(palette.High, day.High);
            Assert.Equal(palette.EmissiveColor, day.Emissive);
            Assert.InRange(day.SkyTop.R, 0.0f, 1.0f);
            Assert.InRange(day.SkyHorizon.R, 0.0f, 1.0f);
            Assert.InRange(day.Haze.R, 0.0f, 1.0f);
            Assert.InRange(day.EntryHeatColor.R, 0.0f, 1.0f);
            Assert.True(day.StarDensity > 0.0f && day.StarDensity <= 1.0f);
            Assert.True(day.CloudAmount >= 0.0f && day.CloudAmount <= 0.85f);
            Assert.True(day.FogDensity > 0.0f);
            Assert.True(LandingSurfaceLook.Luminance(day.GroundColor) <= LandingSurfaceLook.Luminance(day.Fog));
            Assert.True(day.SunLightEnergy > night.SunLightEnergy);
            Assert.True(day.AmbientEnergy > night.AmbientEnergy);
            Assert.Equal(day.Haze, night.Haze);
            Assert.Equal(day, LookFor(type, Day));

            // Облик поверхности однозначно задаётся типом планеты (палитра → небо/дымка).
            horizons.Add(day);
        }

        // Все 10 сухопутных типов дают разные облики (нет «двух одинаковых планет»).
        Assert.Equal(horizons.Count, Enum.GetValues<PlanetType>().Length - 1);
    }

    [Fact]
    public void NonEmissiveWorlds_HazeAndHeatAreDeterministicFunctionsOfPaletteAndSun()
    {
        foreach (PlanetType type in new[] { PlanetType.Desert, PlanetType.Rocky, PlanetType.Oceanic, PlanetType.Jungle })
        {
            PlanetPalette palette = PlanetPalettes.For(type);
            LandingSurfaceLook day = LookFor(type, Day);
            Assert.Equal(day.SkyHorizon.Lerp(palette.Atmosphere, 0.30f), day.Haze);
            Assert.True(day.EntryHeatColor.R > day.EntryHeatColor.B);
            RgbColor expectedHeat = day.SunColor.Lerp(new RgbColor(1.0f, 0.50f, 0.18f), 0.55f);
            Assert.Equal(expectedHeat, day.EntryHeatColor);
        }

        // Эмиссивные миры: тепловой тинт берёт цвет свечения палитры.
        foreach (PlanetType type in new[] { PlanetType.Volcanic, PlanetType.Exotic, PlanetType.Toxic, PlanetType.Radioactive })
        {
            PlanetPalette palette = PlanetPalettes.For(type);
            LandingSurfaceLook day = LookFor(type, Day);
            RgbColor expected = palette.EmissiveColor.Lerp(new RgbColor(1.0f, 0.55f, 0.22f), 0.40f);
            Assert.Equal(expected, day.EntryHeatColor);
        }
    }

    [Fact]
    public void LandingVisualIdentity_KeepsHazeHeatAndHorizonConstantAcrossAllStages()
    {
        const ulong seed = 0x5EED1234UL;
        foreach (PlanetType type in Enum.GetValues<PlanetType>())
        {
            if (type == PlanetType.GasGiant)
            {
                continue;
            }

            var planet = new PlanetData("P", type, 1.0, "a", 12.0, false, false, false, Array.Empty<string>(), "d", seed);
            LandingSnapshot landed = Snapshot(type, LandingPhase.Landed, 1.0);
            SurfaceAnchor anchor = AnchorFor(planet, landed);
            Vector3D worldToSun = new(0.3, 0.7, -0.2);
            LandingVisualIdentity reference = LandingVisualIdentity.Create(planet, landed, worldToSun, anchor);

            double[] progresses = { 0.0, 0.1, 0.2, 0.249, 0.25, 0.3, 0.5, 0.8, 0.95, 1.0 };
            foreach (LandingPhase phase in new[] { LandingPhase.Descent, LandingPhase.Takeoff })
            {
                foreach (double progress in progresses)
                {
                    LandingSnapshot snapshot = Snapshot(type, phase, progress);
                    LandingVisualIdentity identity = LandingVisualIdentity.Create(planet, snapshot, worldToSun, anchor);
                    Assert.Equal(reference, identity);
                    Assert.Equal(reference.Palette, identity.Palette);
                    Assert.Equal(reference.Look.SkyHorizon, identity.Look.SkyHorizon);
                    Assert.Equal(reference.Look.SkyTop, identity.Look.SkyTop);
                    Assert.Equal(reference.Look.Haze, identity.Look.Haze);
                    Assert.Equal(reference.Look.EntryHeatColor, identity.Look.EntryHeatColor);
                    Assert.Equal(reference.Look.CloudAmount, identity.Look.CloudAmount);
                    Assert.Equal(reference.Sun, identity.Sun);
                    Assert.Equal(reference.OverlaySeed, identity.OverlaySeed);
                    Assert.Equal(reference.TerrainSeed01, identity.TerrainSeed01);
                }
            }
        }
    }

    private static LandingSnapshot Snapshot(PlanetType type, LandingPhase phase, double progress)
        => new(
            phase,
            0,
            progress,
            0.0,
            0.0,
            12.5,
            -45.25,
            90.0,
            LandingSiteKind.OpenGround,
            0xABCDEFUL,
            PlanetPalettes.For(type).HasWater ? 1.0 : 0.8);

    private static SurfaceAnchor AnchorFor(PlanetData planet, LandingSnapshot landing)
    {
        Vector3D direction = SurfaceAnchor.DirectionFromDegrees(landing.SiteLatitudeDeg, landing.SiteLongitudeDeg);
        var body = new SystemBody(
            0,
            new OrbitData(0, 1.0, 0.05, 0.0, 0.0, 0.0, 0.0, 600.0, 1UL),
            planet,
            ScaleModelV2.PlanetRadiusAu(planet.Type));
        LandingSite site = LandingSiteGenerator.Resolve(body, direction);
        return SurfaceAnchor.Create(site, body.Radius, new Vector3D(0.8, 0.1, -0.2), 0);
    }
}
