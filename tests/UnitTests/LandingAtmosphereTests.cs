using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using DarkSpace.Core.Atmosphere;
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
/// Интеграция состава атмосферы в посадку/поверхность: детерминизм от сида, цвет неба/облаков для
/// пресетов (Венера/Титан/Земля/лёд/вулкан), согласованность на всех стадиях, честные строки HUD
/// и отсутствие запрещённых API. Снимок/digest/golden не участвуют — это presentation/read-only данные.
/// </summary>
public sealed class LandingAtmosphereTests
{
    private static readonly SurfaceSun Day = new(new Vector3D(0.45, 0.55, -0.65).Normalized());
    private static readonly SurfaceSun Night = new(new Vector3D(0.45, -0.55, -0.65).Normalized());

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
        ulong siteSeed = 0xABCDEFUL)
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
    public void Generate_IsDeterministicFromSeedTypeAndBiome_AndPaletteKeepsColors()
    {
        foreach (PlanetType type in Enum.GetValues<PlanetType>())
        {
            LandingBiome biome = LandingVisualIdentity.BiomeFor(type);
            LandingAtmosphereLook a = LandingAtmosphereLook.Generate(0x5EED1234UL, type, biome);
            LandingAtmosphereLook b = LandingAtmosphereLook.Generate(0x5EED1234UL, type, biome);
            Assert.Equal(a, b);
            Assert.Equal(a.HasAtmosphere, b.HasAtmosphere);
            Assert.Equal(a.CompositionCode, b.CompositionCode);
            Assert.Equal(a.SkyHorizon, b.SkyHorizon);
            Assert.Equal(a.CloudKind, b.CloudKind);
            Assert.Equal(a.Precipitation, b.Precipitation);
            Assert.InRange(a.Toxicity01, 0.0f, 1.0f);
            Assert.InRange(a.RadiationTransmission01, 0.0f, 1.0f);
            Assert.True(float.IsFinite(a.SurfacePressureKPa));
            Assert.True(float.IsFinite(a.SurfaceTemperatureC));

            // Другой сид — другое давление/температура (или состав), но палитра цвета та же.
            LandingAtmosphereLook other = LandingAtmosphereLook.Generate(0x5EED1235UL, type, biome);
            PlanetPalette seeded = PlanetPalettes.WithAtmosphere(type, 0x5EED1234UL);
            PlanetPalette plain = PlanetPalettes.For(type);
            Assert.Equal(plain.Deep, seeded.Deep);
            Assert.Equal(plain.Land, seeded.Land);
            Assert.Equal(plain.Atmosphere, seeded.Atmosphere);
            Assert.Equal(plain.Clouds, seeded.Clouds);
            Assert.Equal(a, seeded.AtmosphereLook);
            Assert.Equal(plain, PlanetPalettes.For(type));
            if (type == PlanetType.Rocky)
            {
                // Вакуум не зависит от сида: давления нет, облаков/осадков нет (температура поверхности
                // в генераторе варьируется сидом, это не атмосферная химия).
                Assert.False(a.HasAtmosphere);
                Assert.False(other.HasAtmosphere);
                Assert.Equal(0.0f, a.SurfacePressureKPa);
                Assert.Equal(0.0f, other.SurfacePressureKPa);
                Assert.False(a.HasClouds);
                Assert.False(a.HasPrecipitation);
            }
        }

        Assert.NotEqual(
            LandingAtmosphereLook.Generate(1UL, PlanetType.Desert, LandingBiome.Desert),
            LandingAtmosphereLook.Generate(2UL, PlanetType.Desert, LandingBiome.Desert));
    }

    [Fact]
    public void VenusPreset_AcidYellowWhiteSkyAndOpaqueClouds()
    {
        LandingAtmosphereLook venus = LandingAtmosphereLook.FromPreset(AtmospherePresetKind.VenusianAcid);

        Assert.True(venus.HasAtmosphere);
        Assert.Equal(AtmospherePresetKind.VenusianAcid, venus.Preset);
        Assert.True(venus.SkyTop.R > 0.85f);
        Assert.True(venus.SkyTop.G > 0.72f);
        Assert.True(venus.SkyTop.R > venus.SkyTop.B * 1.35f);
        Assert.True(venus.SkyTop.G > venus.SkyTop.B * 1.15f);
        Assert.Equal(AtmosphereCloudType.SulfuricAcid, venus.CloudKind);
        Assert.True(venus.HasAcidClouds);
        Assert.True(venus.CloudOpacity01 >= AtmosphereCloudProfile.OpaqueThreshold);
        Assert.True(venus.CloudColor.R > 0.9f && venus.CloudColor.B < 0.85f);
        Assert.InRange(venus.VisibilityKm, 0.05f, 2.0f);
        Assert.Equal(AtmospherePrecipitationKind.AcidRain, venus.Precipitation);
        Assert.False(venus.PrecipitationReachesSurface);
        Assert.True(venus.PrecipitationCorrosive);
        Assert.Equal(AtmosphereToxicityClass.Lethal, venus.ToxicityClass);
        Assert.True(venus.RequiresAcidFilter);
        Assert.True(venus.RequiresCorrosionProtection);
        Assert.True(venus.RequiresAirConverter);
        Assert.True(venus.RequiresSealedSuit);
        Assert.True(venus.GreenhouseDeltaK > 400.0f);
        Assert.Equal(AtmosphereGreenhouseClass.Runaway, venus.GreenhouseClass);
    }

    [Fact]
    public void TitanPreset_OrangeMethaneSkyAndRain()
    {
        LandingAtmosphereLook titan = LandingAtmosphereLook.FromPreset(AtmospherePresetKind.TitanMethane);

        Assert.True(titan.SkyTop.R > titan.SkyTop.G && titan.SkyTop.G > titan.SkyTop.B);
        Assert.Equal(AtmosphereCloudType.Methane, titan.CloudKind);
        Assert.Equal(AtmospherePrecipitationKind.MethaneRain, titan.Precipitation);
        Assert.True(titan.PrecipitationReachesSurface);
        Assert.False(titan.PrecipitationCorrosive);
        Assert.False(titan.IsBreathable);
        Assert.True(titan.RequiresAirConverter);
        Assert.True(titan.RequiresParticulateFilter);
        Assert.InRange(titan.GreenhouseDeltaK, 4.0f, 30.0f);
        Assert.True(titan.WindSpeedMps > 0.0f);
    }

    [Fact]
    public void EarthPreset_BlueSkyBreathableWaterClouds()
    {
        LandingAtmosphereLook earth = LandingAtmosphereLook.FromPreset(AtmospherePresetKind.Earthlike);

        Assert.True(earth.SkyTop.B > earth.SkyTop.R * 1.5f);
        Assert.True(earth.SkyHorizon.B > earth.SkyHorizon.R);
        Assert.Equal(AtmosphereCloudType.Water, earth.CloudKind);
        Assert.True(earth.CloudColor.B > 0.9f);
        Assert.True(earth.IsBreathable);
        Assert.Equal(AtmosphereToxicityClass.Safe, earth.ToxicityClass);
        Assert.Equal(AtmosphereProtection.None, earth.RequiredProtection);
        Assert.Equal(AtmosphereGreenhouseClass.Moderate, earth.GreenhouseClass);
        Assert.InRange(earth.GreenhouseDeltaK, 25.0f, 40.0f);
        Assert.Equal(AtmospherePrecipitationKind.WaterRain, earth.Precipitation);
        Assert.True(earth.VisibilityKm > 20.0f);
        Assert.True(earth.UltravioletAbsorption01 > 0.9f);
    }

    [Fact]
    public void IcyPreset_ThinColdNoAcidClouds()
    {
        LandingAtmosphereLook icy = LandingAtmosphereLook.FromPreset(AtmospherePresetKind.Icy);

        Assert.False(icy.HasAcidClouds);
        Assert.NotEqual(AtmospherePrecipitationKind.AcidRain, icy.Precipitation);
        Assert.True(icy.SurfaceTemperatureC < -80.0f);
        Assert.True(icy.RequiresSealedSuit);
        Assert.True(icy.SkyTop.B > icy.SkyTop.R);
        Assert.True(icy.VisibilityKm > 50.0f);
        Assert.True(icy.RadiationTransmission01 > 0.5f);
        Assert.True(icy.GreenhouseDeltaK < 5.0f);
        Assert.True(icy.HasAtmosphere);
    }

    [Fact]
    public void VolcanicPreset_DarkAshSkyAndAshFall()
    {
        LandingAtmosphereLook volcanic = LandingAtmosphereLook.FromPreset(AtmospherePresetKind.Volcanic);
        LandingAtmosphereLook earth = LandingAtmosphereLook.FromPreset(AtmospherePresetKind.Earthlike);

        Assert.Equal(AtmosphereCloudType.VolcanicAsh, volcanic.CloudKind);
        Assert.Equal(AtmospherePrecipitationKind.AshFall, volcanic.Precipitation);
        Assert.True(volcanic.PrecipitationReachesSurface);
        Assert.True(volcanic.SkyLuminance01 < earth.SkyLuminance01);
        Assert.True(volcanic.Haze.R > volcanic.Haze.B * 1.2f);
        Assert.True(volcanic.GreenhouseDeltaK > 250.0f);
        Assert.Equal(AtmosphereProtection.ParticulateFilter | AtmosphereProtection.AcidFilter
            | AtmosphereProtection.CorrosionProtection | AtmosphereProtection.AirConverter
            | AtmosphereProtection.SealedSuit, volcanic.RequiredProtection);
        Assert.InRange(volcanic.VisibilityKm, 0.05f, 2.0f);

        LandingSurfaceLook volcanicLook = LandingSurfaceLook.From(
            PlanetPalettes.For(PlanetType.Volcanic), LandingBiome.Volcanic, Day, volcanic);
        LandingSurfaceLook earthLook = LandingSurfaceLook.From(
            PlanetPalettes.For(PlanetType.Oceanic), LandingBiome.Oceanic, Day, earth);
        Assert.True(volcanicLook.FogDensity > earthLook.FogDensity);
        Assert.True(LandingSurfaceLook.Luminance(volcanicLook.SkyTop)
            < LandingSurfaceLook.Luminance(earthLook.SkyTop));
    }

    [Fact]
    public void LandingVisualIdentity_AtmosphereIsIdenticalAcrossAllStagesAndSites()
    {
        const ulong planetSeed = 0x5EED1234UL;
        foreach (PlanetType type in Enum.GetValues<PlanetType>())
        {
            if (type == PlanetType.GasGiant)
            {
                continue;
            }

            PlanetData planet = Planet(type, planetSeed);
            LandingSnapshot landed = Snapshot(type, LandingPhase.Landed, 1.0);
            SurfaceAnchor anchor = Anchor(planet, landed);
            Vector3D worldToSun = new(0.3, 0.7, -0.2);
            LandingVisualIdentity reference = LandingVisualIdentity.Create(planet, landed, worldToSun, anchor);
            Assert.Equal(LandingAtmosphereLook.Generate(planetSeed, type, LandingVisualIdentity.BiomeFor(type)),
                reference.Atmosphere);
            Assert.Equal(reference.Atmosphere, reference.Look.Atmosphere);

            foreach (LandingPhase phase in new[] { LandingPhase.Descent, LandingPhase.Takeoff })
            {
                foreach (double progress in new[] { 0.0, 0.25, 0.5, 0.95, 1.0 })
                {
                    LandingVisualIdentity identity = LandingVisualIdentity.Create(
                        planet,
                        Snapshot(type, phase, progress),
                        worldToSun,
                        anchor);
                    Assert.Equal(reference, identity);
                    Assert.Equal(reference.Atmosphere, identity.Atmosphere);
                    Assert.Equal(reference.Look, identity.Look);
                }
            }

            // Другая площадка того же мира: визуал площадки другой, химия атмосферы — та же планета.
            LandingVisualIdentity otherSite = LandingVisualIdentity.Create(
                planet,
                Snapshot(type, LandingPhase.Landed, 1.0, 0xABCDE0UL),
                worldToSun,
                anchor);
            Assert.Equal(reference.Atmosphere, otherSite.Atmosphere);
            Assert.NotEqual(reference.VisualSeed, otherSite.VisualSeed);
        }
    }

    [Fact]
    public void SurfaceLook_UsesAtmosphereSkyHazeAndNight_ForEveryLandableType()
    {
        var skies = new HashSet<(float, float, float, float, float, float)>();
        foreach (PlanetType type in Enum.GetValues<PlanetType>())
        {
            if (type == PlanetType.GasGiant)
            {
                continue;
            }

            LandingBiome biome = LandingVisualIdentity.BiomeFor(type);
            PlanetPalette palette = PlanetPalettes.For(type);
            LandingAtmosphereLook atmosphere = LandingAtmosphereLook.Generate(0x5EED1234UL, type, biome);
            LandingSurfaceLook day = LandingSurfaceLook.From(palette, biome, Day, atmosphere);
            LandingSurfaceLook night = LandingSurfaceLook.From(palette, biome, Night, atmosphere);

            Assert.InRange(day.SkyTop.R, 0.0f, 1.0f);
            Assert.InRange(day.SkyHorizon.R, 0.0f, 1.0f);
            Assert.InRange(day.Haze.R, 0.0f, 1.0f);
            Assert.InRange(day.CloudAmount, 0.0f, 0.90f);
            Assert.True(day.FogDensity >= 0.0035f && day.FogDensity <= 0.035f);
            Assert.True(day.SunLightEnergy <= 1.35f);
            Assert.True(day.SunLightEnergy > 0.0f);

            // Ночью небо темнее дневного (в отличие от чисто палитрового облика).
            Assert.True(LandingSurfaceLook.Luminance(night.SkyTop)
                <= LandingSurfaceLook.Luminance(day.SkyTop) + 1e-4f);
            Assert.True(night.SunLightEnergy <= day.SunLightEnergy + 1e-4f);

            skies.Add((day.SkyTop.R, day.SkyTop.G, day.SkyTop.B,
                day.SkyHorizon.R, day.SkyHorizon.G, day.SkyHorizon.B));
        }

        // Небо различается по типам: нет «одной планеты» для всех миров.
        Assert.True(skies.Count >= 8, $"Разных обликов неба: {skies.Count}");

        LandingAtmosphereLook airless = LandingAtmosphereLook.Generate(1UL, PlanetType.Rocky, LandingBiome.Rocky);
        LandingSurfaceLook rockyDay = LandingSurfaceLook.From(
            PlanetPalettes.For(PlanetType.Rocky), LandingBiome.Rocky, Day, airless);
        Assert.False(airless.HasAtmosphere);
        Assert.Equal(0.0f, rockyDay.CloudAmount);
        Assert.True(rockyDay.StarDensity >= 0.85f);
        Assert.Equal(1.0f, airless.RadiationTransmission01);
    }

    [Fact]
    public void HudLines_AreHonestReadableAndCultureInvariant()
    {
        CultureInfo previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            string venus = string.Join(" | ",
                LandingAtmosphereHud.EnvironmentLine(LandingAtmosphereLook.FromPreset(AtmospherePresetKind.VenusianAcid)),
                LandingAtmosphereHud.HazardLine(LandingAtmosphereLook.FromPreset(AtmospherePresetKind.VenusianAcid)),
                LandingAtmosphereHud.RequirementsLine(LandingAtmosphereLook.FromPreset(AtmospherePresetKind.VenusianAcid)),
                LandingAtmosphereHud.ThermalLine(LandingAtmosphereLook.FromPreset(AtmospherePresetKind.VenusianAcid)),
                LandingAtmosphereHud.RadiationLine(LandingAtmosphereLook.FromPreset(AtmospherePresetKind.VenusianAcid)),
                LandingAtmosphereHud.WeatherLine(LandingAtmosphereLook.FromPreset(AtmospherePresetKind.VenusianAcid)));

            CultureInfo.CurrentCulture = new CultureInfo("ru-RU");
            string venusRu = string.Join(" | ",
                LandingAtmosphereHud.EnvironmentLine(LandingAtmosphereLook.FromPreset(AtmospherePresetKind.VenusianAcid)),
                LandingAtmosphereHud.HazardLine(LandingAtmosphereLook.FromPreset(AtmospherePresetKind.VenusianAcid)),
                LandingAtmosphereHud.RequirementsLine(LandingAtmosphereLook.FromPreset(AtmospherePresetKind.VenusianAcid)),
                LandingAtmosphereHud.ThermalLine(LandingAtmosphereLook.FromPreset(AtmospherePresetKind.VenusianAcid)),
                LandingAtmosphereHud.RadiationLine(LandingAtmosphereLook.FromPreset(AtmospherePresetKind.VenusianAcid)),
                LandingAtmosphereHud.WeatherLine(LandingAtmosphereLook.FromPreset(AtmospherePresetKind.VenusianAcid)));

            Assert.Equal(venus, venusRu);
            Assert.Contains("СРЕДА", venus);
            Assert.Contains("CO2", venus);
            Assert.Contains("атм", venus);
            Assert.Contains("°C", venus);
            Assert.Contains("СМЕРТЕЛЬНАЯ", venus);
            Assert.Contains("кислотостойкий фильтр", venus);
            Assert.Contains("конвертер воздуха", venus);
            Assert.Contains("герметичный скафандр", venus);
            Assert.Contains("парник", venus);
            Assert.Contains("неудержимый", venus);
            Assert.Contains("РАДИАЦИЯ", venus);
            Assert.Contains("кислотный дождь", venus);
            Assert.Contains("испаряется", venus);
            Assert.True(LandingAtmosphereHud.IsDangerous(LandingAtmosphereLook.FromPreset(AtmospherePresetKind.VenusianAcid)));

            LandingAtmosphereLook earth = LandingAtmosphereLook.FromPreset(AtmospherePresetKind.Earthlike);
            Assert.Contains("ПРИГОДЕН", LandingAtmosphereHud.HazardLine(earth));
            Assert.Contains("не требуется", LandingAtmosphereHud.RequirementsLine(earth));
            Assert.False(LandingAtmosphereHud.IsDangerous(earth));

            LandingAtmosphereLook rocky = LandingAtmosphereLook.Generate(1UL, PlanetType.Rocky, LandingBiome.Rocky);
            Assert.Contains("вакуум", LandingAtmosphereHud.EnvironmentLine(rocky));
            Assert.Contains("вакуум", LandingAtmosphereHud.HazardLine(rocky));
            Assert.Contains("герметичный скафандр", LandingAtmosphereHud.RequirementsLine(rocky));
            Assert.Contains("фон высокий", LandingAtmosphereHud.RadiationLine(rocky));
            Assert.Contains("скафандр", LandingAtmosphereHud.ShortWarning(rocky));
            Assert.True(LandingAtmosphereHud.IsDangerous(rocky));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
            Thread.CurrentThread.CurrentCulture = previous;
        }
    }

    [Fact]
    public void AtmosphereLook_DoesNotRequireSimulationSnapshot_AndStaysPresentationOnly()
    {
        // Атмосферный паспорт строится только из типа/сида/биома; снимок/дайджест не участвуют.
        LandingAtmosphereLook a = LandingAtmosphereLook.Generate(42UL, PlanetType.Toxic, LandingBiome.Toxic);
        LandingAtmosphereLook b = LandingAtmosphereLook.Generate(42UL, PlanetType.Toxic, LandingBiome.Toxic);
        Assert.Equal(a, b);
        Assert.True(typeof(LandingAtmosphereLook).IsValueType);
        foreach (var property in typeof(LandingAtmosphereLook).GetProperties())
        {
            string? ns = property.PropertyType.Namespace;
            Assert.DoesNotContain("Simulation", ns ?? string.Empty);
        }
    }

    [Fact]
    public void LandingAtmosphereFiles_DoNotUseForbiddenApis()
    {
        string root = FindRepositoryRoot();
        string[] files =
        {
            Path.Combine(root, "src", "Core", "Landing", "LandingAtmosphere.cs"),
            Path.Combine(root, "src", "Core", "Landing", "LandingAtmosphereHud.cs"),
            Path.Combine(root, "src", "Core", "Landing", "LandingVisualIdentity.cs"),
            Path.Combine(root, "src", "Core", "Landing", "PlanetPalette.cs"),
        };

        string[] forbidden = { "DateTime", "System.Random", "new Random", "Guid", "GetHashCode", "Godot", "Console.WriteLine", "HttpClient", "Environment.GetEnvironmentVariable" };
        foreach (string file in files)
        {
            Assert.True(File.Exists(file), file);
            foreach (string line in File.ReadLines(file))
            {
                string trimmed = line.TrimStart();
                if (trimmed.StartsWith("//", StringComparison.Ordinal))
                {
                    continue;
                }

                foreach (string token in forbidden)
                {
                    Assert.False(
                        line.Contains(token, StringComparison.Ordinal),
                        $"{Path.GetFileName(file)}: запрещённый API «{token}» в строке: {line.Trim()}");
                }
            }
        }
    }

    private static string FindRepositoryRoot()
    {
        string? directory = AppContext.BaseDirectory;
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory, "DarkSpace.sln")))
            {
                return directory;
            }

            directory = Directory.GetParent(directory)?.FullName;
        }

        throw new InvalidOperationException("Не найден корень репозитория (DarkSpace.sln).");
    }
}