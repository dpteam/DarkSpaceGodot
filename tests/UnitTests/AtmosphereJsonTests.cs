using System;
using System.Globalization;
using System.IO;
using DarkSpace.Core.Atmosphere;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Planets;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты JSON round-trip (версия/клампы/битые данные), культуры и запрещённых API.</summary>
public sealed class AtmosphereJsonTests
{
    private static LandingSite ResolveSite(PlanetData planet, Vector3D direction)
    {
        double radiusAu = ScaleModelV2.PlanetRadiusAu(planet.Type);
        var body = new SystemBody(0, null!, planet, radiusAu);
        return LandingSiteGenerator.Resolve(body, direction);
    }

    [Fact]
    public void ProfileJson_RoundTripsAllPlanetTypes_Deterministically()
    {
        foreach (PlanetType type in AtmosphereTestKit.AllTypes)
        {
            AtmosphereProfile profile = AtmosphereProfile.DefaultFor(type);
            string json = AtmosphereJson.ProfileToJson(profile);
            Assert.False(string.IsNullOrWhiteSpace(json));
            Assert.Contains("\"SchemaVersion\":1", json);

            AtmosphereProfile restored = AtmosphereJson.ProfileFromJson(json);
            Assert.Equal(profile, restored);
            Assert.Equal(json, AtmosphereJson.ProfileToJson(restored));
            Assert.Equal(json, AtmosphereJson.ProfileToJson(restored.Clamped()));

            AtmosphereProfile fromPlanet = AtmosphereProfile.FromPlanet(
                AtmosphereTestKit.Planet(type, type == PlanetType.Ice ? -160.0 : 20.0, 1.0, 99UL));
            string planetJson = AtmosphereJson.ProfileToJson(fromPlanet);
            AtmosphereProfile restoredPlanet = AtmosphereJson.ProfileFromJson(planetJson);
            Assert.Equal(fromPlanet, restoredPlanet);
            Assert.Equal(planetJson, AtmosphereJson.ProfileToJson(restoredPlanet));
        }

        Assert.Throws<ArgumentNullException>(() => AtmosphereJson.ProfileToJson(null!));
        Assert.Throws<ArgumentNullException>(() => AtmosphereJson.ProfileFromJson(null!));
    }

    [Fact]
    public void ShipProfileJson_RoundTrips_AndIsUsedByTrajectory()
    {
        ShipAtmosphereProfile ship = ShipAtmosphereProfile.Default;
        string json = AtmosphereJson.ShipProfileToJson(ship);
        ShipAtmosphereProfile restored = AtmosphereJson.ShipProfileFromJson(json);
        Assert.Equal(ship, restored);
        Assert.Equal(json, AtmosphereJson.ShipProfileToJson(restored));

        ShipAtmosphereProfile custom = ship with
        {
            HullMassKg = 12345.5,
            ActiveCoolingPowerW = 7_500_000.0,
            MaxPressureKPa = 2500.0,
            Absorptivity = 0.8,
        };
        string customJson = AtmosphereJson.ShipProfileToJson(custom);
        Assert.Equal(custom, AtmosphereJson.ShipProfileFromJson(customJson));
        Assert.Equal(customJson, AtmosphereJson.ShipProfileToJson(AtmosphereJson.ShipProfileFromJson(customJson)));

        Assert.Throws<ArgumentNullException>(() => AtmosphereJson.ShipProfileToJson(null!));
        Assert.Throws<ArgumentNullException>(() => AtmosphereJson.ShipProfileFromJson(null!));
    }

    [Fact]
    public void HazardStateAndLandingStateJson_RoundTrip()
    {
        ShipAtmosphereProfile ship = ShipAtmosphereProfile.Default;
        PlanetHazardState initial = PlanetHazardState.Initial(ship);
        string initialJson = AtmosphereJson.HazardStateToJson(initial);
        Assert.Equal(initial, AtmosphereJson.HazardStateFromJson(initialJson));
        Assert.Equal(initialJson, AtmosphereJson.HazardStateToJson(AtmosphereJson.HazardStateFromJson(initialJson)));

        PlanetHazardState exposed = PlanetHazardModel.RunExposure(
            AtmosphereProfile.DefaultFor(PlanetType.Volcanic),
            ship,
            EnvironmentalControls.None,
            600.0,
            0.5);
        string exposedJson = AtmosphereJson.HazardStateToJson(exposed);
        PlanetHazardState exposedRestored = AtmosphereJson.HazardStateFromJson(exposedJson);
        Assert.Equal(exposed, exposedRestored);
        Assert.Equal(exposedJson, AtmosphereJson.HazardStateToJson(exposedRestored));

        PlanetData planet = AtmosphereTestKit.Planet(PlanetType.Oceanic, 15.0, 1.0, 12345UL);
        LandingSite site = ResolveSite(planet, SurfaceGeometry.DirectionFromLatLon(40.0, 30.0));
        var trajectory = LandingTrajectory.ForPlanet(planet, site);
        foreach (double t in new[] { 0.0, 33.3, 75.0, trajectory.DurationSeconds })
        {
            SeamlessLandingState state = trajectory.Sample(t);
            string json = AtmosphereJson.LandingStateToJson(state);
            Assert.Contains("\"SchemaVersion\":1", json);
            SeamlessLandingState restored = AtmosphereJson.LandingStateFromJson(json);
            Assert.Equal(json, AtmosphereJson.LandingStateToJson(restored));
            Assert.Equal(state.TimeSeconds, restored.TimeSeconds);
            Assert.Equal(state.Phase, restored.Phase);
            Assert.Equal(state.IsGoAround, restored.IsGoAround);
            Assert.Equal(state.AltitudeKm, restored.AltitudeKm);
            Assert.Equal(state.CenterRadiusKm, restored.CenterRadiusKm);
            Assert.Equal(state.TerrainElevationKm, restored.TerrainElevationKm);
            Assert.Equal(state.SurfaceRadiusKm, restored.SurfaceRadiusKm);
            Assert.Equal(state.Direction, restored.Direction);
            Assert.Equal(state.LatitudeDeg, restored.LatitudeDeg);
            Assert.Equal(state.LongitudeDeg, restored.LongitudeDeg);
            Assert.Equal(state.SpeedKmPerSec, restored.SpeedKmPerSec);
            Assert.Equal(state.VerticalSpeedKmPerSec, restored.VerticalSpeedKmPerSec);
            Assert.Equal(state.HorizontalSpeedKmPerSec, restored.HorizontalSpeedKmPerSec);
            Assert.Equal(state.FlightPathAngleDeg, restored.FlightPathAngleDeg);
            Assert.Equal(state.DensityKgM3, restored.DensityKgM3);
            Assert.Equal(state.PressureKPa, restored.PressureKPa);
            Assert.Equal(state.TemperatureK, restored.TemperatureK);
            Assert.Equal(state.Layer, restored.Layer);
            Assert.Equal(state.InAtmosphere, restored.InAtmosphere);
            Assert.Equal(state.DynamicPressureKPa, restored.DynamicPressureKPa);
            Assert.Equal(state.HeatFluxWPerM2, restored.HeatFluxWPerM2);
            Assert.Equal(state.DecelerationMps2, restored.DecelerationMps2);
            Assert.Equal(state.GForce, restored.GForce);
            Assert.Equal(state.Turbulence01, restored.Turbulence01);
            Assert.Equal(state.PlasmaGlow01, restored.PlasmaGlow01);
            Assert.Equal(state.HullTemperatureK, restored.HullTemperatureK);
            Assert.Equal(state.HullIntegrity01, restored.HullIntegrity01);
            Assert.Equal(state.AblatorMassKg, restored.AblatorMassKg);
            Assert.Equal(state.IsDestroyed, restored.IsDestroyed);
        }

        SeamlessLandingState goState = trajectory.CreateGoAround(40.0, 15.0, 115.0).Sample(48.0);
        string goJson = AtmosphereJson.LandingStateToJson(goState);
        SeamlessLandingState goRestored = AtmosphereJson.LandingStateFromJson(goJson);
        Assert.Equal(goState.Phase, goRestored.Phase);
        Assert.True(goRestored.IsGoAround);
        Assert.Equal(goJson, AtmosphereJson.LandingStateToJson(goRestored));

        Assert.Throws<ArgumentNullException>(() => AtmosphereJson.LandingStateToJson(null!));
        Assert.Throws<ArgumentNullException>(() => AtmosphereJson.LandingStateFromJson(null!));
        Assert.Throws<ArgumentNullException>(() => AtmosphereJson.HazardStateFromJson(null!));
    }

    [Fact]
    public void FromJson_RejectsCorruptedProfileAndShipData()
    {
        string validProfile = AtmosphereJson.ProfileToJson(AtmosphereProfile.DefaultFor(PlanetType.Oceanic));
        string rockyJson = AtmosphereJson.ProfileToJson(AtmosphereProfile.DefaultFor(PlanetType.Rocky));
        string gasJson = AtmosphereJson.ProfileToJson(AtmosphereProfile.DefaultFor(PlanetType.GasGiant));

        string[] badProfiles =
        {
            string.Empty,
            "   ",
            "{",
            "null",
            "[]",
            "{}",
            SetJsonProperty(validProfile, "SchemaVersion", "999"),
            SetJsonProperty(validProfile, "PlanetType", "999"),
            SetJsonProperty(validProfile, "AtmosphereClass", "99"),
            SetJsonProperty(validProfile, "SurfacePressureKPa", "-1.0"),
            SetJsonProperty(validProfile, "SurfaceDensityKgM3", "-2.0"),
            SetJsonProperty(validProfile, "SurfaceTemperatureK", "1.0"),
            SetJsonProperty(validProfile, "SurfaceGravityMps2", "0.0"),
            SetJsonProperty(validProfile, "TroposphereTopKm", "500.0"),
            SetJsonProperty(validProfile, "CompositionCode", "\"\""),
            SetJsonProperty(validProfile, "SurfaceTemperatureK", "\"NaN\""),
            RemoveJsonProperty(validProfile, "MeanMolarMassGPerMol"),
            RemoveJsonProperty(validProfile, "SurfaceDensityKgM3"),
            SetJsonProperty(rockyJson, "SurfacePressureKPa", "5.0"),
            SetJsonProperty(rockyJson, "HasAtmosphere", "true"),
            SetJsonProperty(gasJson, "HasSolidSurface", "true"),
            SetJsonProperty(gasJson, "MaxDepthKm", "-1.0"),
        };
        foreach (string json in badProfiles)
        {
            Assert.Throws<InvalidDataException>(() => AtmosphereJson.ProfileFromJson(json));
        }

        string validShip = AtmosphereJson.ShipProfileToJson(ShipAtmosphereProfile.Default);
        string[] badShips =
        {
            string.Empty,
            "null",
            "{}",
            "[]",
            SetJsonProperty(validShip, "SchemaVersion", "2"),
            SetJsonProperty(validShip, "HullMassKg", "0.0"),
            SetJsonProperty(validShip, "ActiveCoolingPowerW", "-1.0"),
            SetJsonProperty(validShip, "AblationThresholdWPerM2", "999999999.0"),
            SetJsonProperty(validShip, "MinHullTemperatureK", "1000.0"),
            SetJsonProperty(validShip, "Absorptivity", "1.5"),
            SetJsonProperty(validShip, "MaxPressureKPa", "\"Infinity\""),
            RemoveJsonProperty(validShip, "ThermalCapacityJPerK"),
        };
        foreach (string json in badShips)
        {
            Assert.Throws<InvalidDataException>(() => AtmosphereJson.ShipProfileFromJson(json));
        }
    }

    [Fact]
    public void FromJson_RejectsCorruptedHazardAndLandingState()
    {
        PlanetHazardState state = PlanetHazardState.Initial(ShipAtmosphereProfile.Default);
        string validHazard = AtmosphereJson.HazardStateToJson(state);
        string[] badHazards =
        {
            string.Empty,
            "null",
            "{}",
            "[]",
            SetJsonProperty(validHazard, "SchemaVersion", "7"),
            SetJsonProperty(validHazard, "HullIntegrity01", "1.5"),
            SetJsonProperty(validHazard, "HullIntegrity01", "0.0"),
            SetJsonProperty(validHazard, "IsDestroyed", "true"),
            SetJsonProperty(validHazard, "ElapsedSeconds", "-1.0"),
            SetJsonProperty(validHazard, "HullTemperatureK", "\"NaN\""),
            SetJsonProperty(validHazard, "AblatorMassKg", "-5.0"),
            RemoveJsonProperty(validHazard, "HullTemperatureK"),
        };
        foreach (string json in badHazards)
        {
            Assert.Throws<InvalidDataException>(() => AtmosphereJson.HazardStateFromJson(json));
        }

        PlanetData planet = AtmosphereTestKit.Planet(PlanetType.Oceanic, 15.0, 1.0, 12345UL);
        LandingSite site = ResolveSite(planet, SurfaceGeometry.DirectionFromLatLon(40.0, 30.0));
        SeamlessLandingState landing = LandingTrajectory.ForPlanet(planet, site).Sample(45.0);
        string validLanding = AtmosphereJson.LandingStateToJson(landing);
        string[] badLanding =
        {
            string.Empty,
            "null",
            "{}",
            "[]",
            SetJsonProperty(validLanding, "SchemaVersion", "2"),
            SetJsonProperty(validLanding, "Phase", "999"),
            SetJsonProperty(validLanding, "Layer", "999"),
            SetJsonProperty(validLanding, "AltitudeKm", "-1.0"),
            SetJsonProperty(validLanding, "TimeSeconds", "-1.0"),
            SetJsonProperty(validLanding, "HullIntegrity01", "1.5"),
            SetJsonProperty(validLanding, "Turbulence01", "2.0"),
            SetJsonProperty(validLanding, "HullTemperatureK", "1.0"),
            SetJsonProperty(validLanding, "DirectionX", "2.0"),
            SetJsonProperty(validLanding, "IsDestroyed", "true"),
            SetJsonProperty(validLanding, "DensityKgM3", "-1.0"),
            SetJsonProperty(validLanding, "LatitudeDeg", "100.0"),
            RemoveJsonProperty(validLanding, "HeatFluxWPerM2"),
        };
        foreach (string json in badLanding)
        {
            Assert.Throws<InvalidDataException>(() => AtmosphereJson.LandingStateFromJson(json));
        }
    }

    [Fact]
    public void Json_IsCultureInvariant_AndDeterministic()
    {
        CultureInfo originalCulture = CultureInfo.CurrentCulture;
        CultureInfo originalUiCulture = CultureInfo.CurrentUICulture;
        try
        {
            AtmosphereProfile profile = AtmosphereProfile.DefaultFor(PlanetType.Oceanic);
            ShipAtmosphereProfile ship = ShipAtmosphereProfile.Default;
            PlanetHazardState state = PlanetHazardState.Initial(ship);
            PlanetData planet = AtmosphereTestKit.Planet(PlanetType.Oceanic, 15.0, 1.0, 12345UL);
            LandingSite site = ResolveSite(planet, SurfaceGeometry.DirectionFromLatLon(40.0, 30.0));
            SeamlessLandingState landing = LandingTrajectory.ForPlanet(planet, site).Sample(25.5);

            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
            string profileInvariant = AtmosphereJson.ProfileToJson(profile);
            string shipInvariant = AtmosphereJson.ShipProfileToJson(ship);
            string hazardInvariant = AtmosphereJson.HazardStateToJson(state);
            string landingInvariant = AtmosphereJson.LandingStateToJson(landing);

            foreach (string cultureName in new[] { "ru-RU", "de-DE", "en-US" })
            {
                CultureInfo culture = CultureInfo.GetCultureInfo(cultureName);
                CultureInfo.CurrentCulture = culture;
                CultureInfo.CurrentUICulture = culture;
                Assert.Equal(profileInvariant, AtmosphereJson.ProfileToJson(profile));
                Assert.Equal(shipInvariant, AtmosphereJson.ShipProfileToJson(ship));
                Assert.Equal(hazardInvariant, AtmosphereJson.HazardStateToJson(state));
                Assert.Equal(landingInvariant, AtmosphereJson.LandingStateToJson(landing));
                Assert.Equal(profile, AtmosphereJson.ProfileFromJson(profileInvariant));
                Assert.Equal(landing.AltitudeKm, AtmosphereJson.LandingStateFromJson(landingInvariant).AltitudeKm);
            }

            Assert.Contains("\"SurfacePressureKPa\":101.325", profileInvariant);
            Assert.Contains("\"SurfaceDensityKgM3\":1.225", profileInvariant);
            Assert.DoesNotContain("101,325", profileInvariant);
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
            CultureInfo.CurrentUICulture = originalUiCulture;
        }

        // Повторная сериализация/десериализация не накапливает дрейф.
        AtmosphereProfile earth = AtmosphereProfile.DefaultFor(PlanetType.Oceanic);
        string first = AtmosphereJson.ProfileToJson(earth);
        string second = AtmosphereJson.ProfileToJson(AtmosphereJson.ProfileFromJson(first));
        string third = AtmosphereJson.ProfileToJson(AtmosphereJson.ProfileFromJson(second));
        Assert.Equal(first, second);
        Assert.Equal(second, third);
    }

    [Fact]
    public void CoreAtmosphereSources_DoNotUseForbiddenApis()
    {
        string? root = FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root), "Не найден корень репозитория (DarkSpace.sln).");
        string atmosphereDir = Path.Combine(root!, "src", "Core", "Atmosphere");
        string[] files = Directory.GetFiles(atmosphereDir, "*.cs");
        Assert.NotEmpty(files);

        string[] forbidden =
        {
            "DateTime.Now",
            "DateTime.UtcNow",
            "DateTimeOffset.Now",
            "DateTimeOffset.UtcNow",
            "DateTime",
            "System.Random",
            "new Random(",
            "Random.Shared",
            "Guid.NewGuid",
            "Guid",
            "GetHashCode",
            "Godot",
            "Console.WriteLine",
            "Thread.Sleep",
            "Stopwatch",
            "Environment.TickCount",
        };
        foreach (string file in files)
        {
            string text = File.ReadAllText(file);
            foreach (string token in forbidden)
            {
                Assert.DoesNotContain(token, text, StringComparison.Ordinal);
            }
        }
    }

    private static string RemoveJsonProperty(string json, string propertyName)
    {
        string token = "\"" + propertyName + "\":";
        int start = json.IndexOf(token, StringComparison.Ordinal);
        Assert.True(start >= 0, $"Свойство {propertyName} не найдено в JSON.");
        int end = start + token.Length;
        while (end < json.Length && json[end] != ',' && json[end] != '}')
        {
            end++;
        }

        if (end < json.Length && json[end] == ',')
        {
            end++;
        }

        return json.Remove(start, end - start);
    }

    private static string SetJsonProperty(string json, string propertyName, string rawValue)
    {
        string token = "\"" + propertyName + "\":";
        int start = json.IndexOf(token, StringComparison.Ordinal);
        Assert.True(start >= 0, $"Свойство {propertyName} не найдено в JSON.");
        int valueStart = start + token.Length;
        int end = valueStart;
        while (end < json.Length && json[end] != ',' && json[end] != '}')
        {
            end++;
        }

        return json.Remove(valueStart, end - valueStart).Insert(valueStart, rawValue);
    }

    private static string? FindRepoRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "DarkSpace.sln")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        return null;
    }
}
