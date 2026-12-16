using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json.Nodes;
using DarkSpace.Core.Atmosphere;
using DarkSpace.Core.Data;
using DarkSpace.Core.Lighting;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты JSON round-trip, строгой валидации и клампов состояния освещения.</summary>
public sealed class CosmicLightingJsonTests
{
    private static LightingContext RichContext() => new()
    {
        Stars = new[]
        {
            new StarLightSource
            {
                Name = "Primary",
                Profile = StarLightProfile.FromSpectralClass(SpectralClass.G) with { Activity = StellarActivityProfile.ActiveStar },
                PositionAu = Vector3D.Zero,
            },
            new StarLightSource
            {
                Name = "Companion",
                Profile = StarLightProfile.FromSpectralClass(SpectralClass.K),
                PositionAu = new Vector3D(12.0, 0.0, 0.0),
            },
        },
        Reflectors = new[]
        {
            new ReflectedLightSource
            {
                Name = "Planet",
                PositionAu = new Vector3D(1.0, 0.0, 0.0),
                RadiusAu = 4.2587505e-5,
                Albedo = 0.3,
            },
            new ReflectedLightSource
            {
                Name = "Rings",
                PositionAu = new Vector3D(5.2, 0.0, 0.0),
                RadiusAu = 4.778945e-4,
                Albedo = 0.5,
                IsRing = true,
                RingInnerRadiusAu = 7.0e-4,
                RingOuterRadiusAu = 1.1e-3,
                RingOpacity01 = 0.55,
            },
        },
        LocalLights = new[]
        {
            new LocalLightSource
            {
                Name = "Station",
                Kind = LocalLightKind.Station,
                PositionAu = new Vector3D(1.0, 0.001, 0.0),
                LuminousIntensityCandela = 2.5e5,
                Color = new LightingRgb(0.9, 0.95, 1.0),
                RangeAu = 0.01,
            },
            new LocalLightSource
            {
                Name = "Engine",
                Kind = LocalLightKind.Engine,
                PositionAu = new Vector3D(0.999, 0.0001, 0.0),
                LuminousIntensityCandela = 1.0e6,
                Color = new LightingRgb(1.0, 0.4, 0.2),
            },
        },
        Occluders = new[]
        {
            new LightOccluder { Name = "Moon", PositionAu = new Vector3D(0.5, 0.0, 0.0), RadiusAu = 0.002 },
        },
        Atmosphere = AtmosphereProfile.DefaultFor(PlanetType.Oceanic),
        SurfaceAltitudeKm = 0.25,
        AmbientBaseColor = new LightingRgb(0.08, 0.09, 0.13),
        Settings = new LightingSettings
        {
            TwilightWidthDegrees = 8.0,
            NightAmbientScale01 = 0.75,
            ExposureBiasEv = -0.5,
            MaxContributions = 12,
            EnableAtmosphericScattering = true,
            EnableEclipses = true,
            EnableReflectedLight = true,
        },
    };

    [Fact]
    public void SaveState_RoundTrip_PreservesSceneAndSamples()
    {
        LightingContext context = RichContext();
        LightingSaveState state = LightingSaveState.FromContext(context);
        string json = state.ToJson();
        Assert.False(string.IsNullOrWhiteSpace(json));

        LightingSaveState loaded = LightingSaveState.FromJson(json);
        Assert.True(json == LightingSaveState.ToJson(loaded), "Повторная сериализация должна быть побайтно идентичной.");
        Assert.Equal(LightingSaveState.CurrentSchemaVersion, loaded.SchemaVersion);
        Assert.Equal(2, loaded.Stars!.Count);
        Assert.Equal(2, loaded.Reflectors!.Count);
        Assert.Equal(2, loaded.LocalLights!.Count);
        Assert.Single(loaded.Occluders!);
        Assert.NotNull(loaded.AtmosphereProfileJson);

        LightingContext restored = loaded.ToContext();
        Assert.NotNull(restored.Atmosphere);
        Assert.Equal(PlanetType.Oceanic, restored.Atmosphere!.PlanetType);
        Assert.Equal(context.Atmosphere!.SurfacePressureKPa, restored.Atmosphere.SurfacePressureKPa);
        Assert.Equal(context.SurfaceAltitudeKm, restored.SurfaceAltitudeKm);
        Assert.Equal(2, restored.Stars.Count);
        Assert.Equal(2, restored.Reflectors.Count);
        Assert.Equal(2, restored.LocalLights.Count);
        Assert.Single(restored.Occluders);

        // Выборки до и после round-trip совпадают.
        var normal = new Vector3D(-0.98, 0.2, 0.0);
        var position = new Vector3D(0.99996, 0.00001, 0.0);
        LightingSample before = new CosmicLightingModel(context).Sample(position, normal, 4321.0);
        LightingSample after = new CosmicLightingModel(restored).Sample(position, normal, 4321.0);
        Assert.Equal(before.IlluminanceLux, after.IlluminanceLux);
        Assert.Equal(before.Intensity, after.Intensity);
        Assert.Equal(before.AmbientColor, after.AmbientColor);
        Assert.Equal(before.Phase, after.Phase);
        Assert.Equal(before.Contributions.Count, after.Contributions.Count);
        for (int i = 0; i < before.Contributions.Count; i++)
        {
            Assert.Equal(before.Contributions[i].Name, after.Contributions[i].Name);
            Assert.Equal(before.Contributions[i].IlluminanceLux, after.Contributions[i].IlluminanceLux);
        }
    }

    [Fact]
    public void SaveState_JsonIsCompact_WithoutDerivedFields()
    {
        string json = LightingSaveState.FromContext(RichContext()).ToJson();

        Assert.Contains("\"schemaVersion\":1", json, StringComparison.Ordinal);
        Assert.Contains("\"atmosphereProfileJson\":\"{", json, StringComparison.Ordinal);
        Assert.Contains("\"positionAu\":{\"x\":0,\"y\":0,\"z\":0}", json, StringComparison.Ordinal);
        Assert.Contains("\"color\":{\"r\":", json, StringComparison.Ordinal);
        Assert.Contains("\"activity\":{\"flickerAmplitude01\":", json, StringComparison.Ordinal);

        string[] derived =
        {
            "\"length\":",
            "\"luminance\":",
            "\"maxChannel\":",
            "\"minChannel\":",
            "\"isFinite\":",
            "\"isEmitting\":",
            "\"isQuiet\":",
            "\"luminositySolar\":",
            "\"luminosityWatts\":",
            "\"radiusMeters\":",
            "\"colorTemperatureK\":",
            "\"spectralPower\":",
            "\"luminousEfficacyLmPerW\":",
            "\"hasLight\":",
            "\"contributions\":",
        };
        foreach (string token in derived)
        {
            Assert.DoesNotContain(token, json, StringComparison.Ordinal);
        }

        // Детерминизм: два независимых построения дают одинаковый JSON.
        string again = LightingSaveState.ToJson(LightingSaveState.FromContext(RichContext()));
        Assert.Equal(json, again);
    }

    [Fact]
    public void SaveState_IsCultureInvariant()
    {
        CultureInfo previous = CultureInfo.CurrentCulture;
        CultureInfo previousUi = CultureInfo.CurrentUICulture;
        try
        {
            LightingSaveState state = LightingSaveState.FromContext(RichContext());
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
            string invariant = state.ToJson();

            var german = new CultureInfo("de-DE");
            CultureInfo.CurrentCulture = german;
            CultureInfo.CurrentUICulture = german;
            string local = state.ToJson();

            Assert.Equal(invariant, local);
            Assert.Equal(invariant, LightingSaveState.FromJson(local).ToJson());
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
            CultureInfo.CurrentUICulture = previousUi;
        }
    }

    [Fact]
    public void SaveState_VersionMismatch_AndBrokenJson_AreRejected()
    {
        string json = LightingSaveState.FromContext(RichContext()).ToJson();

        JsonObject root = JsonNode.Parse(json)!.AsObject();
        root["schemaVersion"] = LightingSaveState.CurrentSchemaVersion + 1;
        Assert.Throws<InvalidDataException>(() => LightingSaveState.FromJson(root.ToJsonString()));

        root["schemaVersion"] = 0;
        Assert.Throws<InvalidDataException>(() => LightingSaveState.FromJson(root.ToJsonString()));

        string[] broken =
        {
            string.Empty,
            "   ",
            "{",
            "null",
            "[]",
            "not json",
            "{\"schemaVersion\":1,",
            json.Substring(0, json.Length / 2),
            "{\"schemaVersion\":1,\"stars\":[],\"reflectors\":[],\"localLights\":[],\"occluders\":[],\"surfaceAltitudeKm\":\"NaN\",\"ambientBaseColor\":{\"r\":0,\"g\":0,\"b\":0},\"settings\":{}}",
        };
        foreach (string bad in broken)
        {
            Assert.Throws<InvalidDataException>(() => LightingSaveState.FromJson(bad));
        }

        Assert.Throws<ArgumentNullException>(() => LightingSaveState.FromJson(null!));
        Assert.Throws<ArgumentNullException>(() => LightingSaveState.ToJson(null!));
        Assert.Throws<ArgumentNullException>(() => LightingSaveState.FromContext(null!));
    }

    [Fact]
    public void SaveState_MissingRequiredFields_AreRejected()
    {
        string json = LightingSaveState.FromContext(RichContext()).ToJson();
        string[] required =
        {
            "schemaVersion",
            "stars",
            "reflectors",
            "localLights",
            "occluders",
            "surfaceAltitudeKm",
            "ambientBaseColor",
            "settings",
        };
        foreach (string field in required)
        {
            JsonObject root = JsonNode.Parse(json)!.AsObject();
            Assert.True(root.Remove(field), $"Поле {field} должно присутствовать в JSON.");
            Assert.Throws<InvalidDataException>(() => LightingSaveState.FromJson(root.ToJsonString()));
        }

        // Отсутствующий профиль звезды/тела/источника/окклюдера — тоже ошибка.
        JsonObject noProfile = JsonNode.Parse(json)!.AsObject();
        noProfile["stars"]![0]!.AsObject().Remove("profile");
        Assert.Throws<InvalidDataException>(() => LightingSaveState.FromJson(noProfile.ToJsonString()));

        JsonObject nullStar = JsonNode.Parse(json)!.AsObject();
        nullStar["stars"]![0] = null;
        Assert.Throws<InvalidDataException>(() => LightingSaveState.FromJson(nullStar.ToJsonString()));

        JsonObject nullList = JsonNode.Parse(json)!.AsObject();
        nullList["localLights"] = null;
        Assert.Throws<InvalidDataException>(() => LightingSaveState.FromJson(nullList.ToJsonString()));
    }

    [Fact]
    public void SaveState_InvalidValues_AreRejected()
    {
        string json = LightingSaveState.FromContext(RichContext()).ToJson();

        void ExpectRejected(Action<JsonObject> mutate)
        {
            JsonObject root = JsonNode.Parse(json)!.AsObject();
            mutate(root);
            Assert.Throws<InvalidDataException>(() => LightingSaveState.FromJson(root.ToJsonString()));
        }

        ExpectRejected(root => root["stars"]![0]!["profile"]!["surfaceTemperatureK"] = -1.0);
        ExpectRejected(root => root["stars"]![0]!["profile"]!["surfaceTemperatureK"] = 2.0e9);
        ExpectRejected(root => root["stars"]![0]!["profile"]!["surfaceTemperatureK"] = "NaN");
        ExpectRejected(root => root["stars"]![0]!["profile"]!["spectralClass"] = 999);
        ExpectRejected(root => root["stars"]![0]!["profile"]!["luminosityClass"] = 42);
        ExpectRejected(root => root["stars"]![0]!["profile"]!["limbDarkeningCoefficient"] = 1.5);
        ExpectRejected(root => root["stars"]![0]!["profile"]!["radiusSolar"] = -2.0);
        ExpectRejected(root => root["stars"]![0]!["profile"]!["activity"]!["flareDuty01"] = 3.0);
        ExpectRejected(root => root["stars"]![0]!["positionAu"]!["x"] = "NaN");
        ExpectRejected(root => root["stars"]![0]!["positionAu"]!["w"] = 1.0);
        ExpectRejected(root => root["stars"]![0]!["name"] = new string('x', LightingSaveState.MaxNameLength + 1));
        ExpectRejected(root => root["stars"]![0]!["name"] = "   ");

        ExpectRejected(root => root["reflectors"]![0]!["albedo"] = 1.5);
        ExpectRejected(root => root["reflectors"]![0]!["radiusAu"] = 0.0);
        ExpectRejected(root => root["reflectors"]![0]!["radiusAu"] = -1.0e-4);
        ExpectRejected(root => root["reflectors"]![1]!["ringOuterRadiusAu"] = 1.0e-4);
        ExpectRejected(root => root["reflectors"]![1]!["ringOpacity01"] = 1.5);

        ExpectRejected(root => root["localLights"]![0]!["kind"] = 77);
        ExpectRejected(root => root["localLights"]![0]!["luminousIntensityCandela"] = -1.0);
        ExpectRejected(root => root["localLights"]![0]!["color"]!["r"] = -0.5);
        ExpectRejected(root => root["localLights"]![0]!["rangeAu"] = -1.0);

        ExpectRejected(root => root["occluders"]![0]!["radiusAu"] = -1.0);
        ExpectRejected(root => root["occluders"]![0]!["transparency01"] = 2.0);

        ExpectRejected(root => root["ambientBaseColor"]!["g"] = -1.0);
        ExpectRejected(root => root["surfaceAltitudeKm"] = -5.0);
        ExpectRejected(root => root["settings"]!["twilightWidthDegrees"] = 0.0);
        ExpectRejected(root => root["settings"]!["nightAmbientScale01"] = -1.0);
        ExpectRejected(root => root["settings"]!["maxContributions"] = 0);
        ExpectRejected(root => root["settings"]!["exposureBiasEv"] = 100.0);
        ExpectRejected(root => root["atmosphereProfileJson"] = "{broken");
        ExpectRejected(root => root["atmosphereProfileJson"] = "{}");
    }

    [Fact]
    public void SaveState_Clamped_FixesBrokenState_AndRespectsLimits()
    {
        var dirty = new LightingSaveState
        {
            SchemaVersion = 99,
            Stars = new List<StarLightSource>
            {
                null!,
                new()
                {
                    Name = "   ",
                    Profile = new StarLightProfile
                    {
                        SurfaceTemperatureK = double.NaN,
                        RadiusSolar = -1.0,
                        LuminosityScale = double.PositiveInfinity,
                        LimbDarkeningCoefficient = 7.0,
                        SpectralClass = (SpectralClass)999,
                        Activity = new StellarActivityProfile { FlickerAmplitude01 = double.NaN, FlareDuty01 = -3.0 },
                    },
                    PositionAu = new Vector3D(double.NaN, 1.0, 2.0),
                },
            },
            Reflectors = new List<ReflectedLightSource>
            {
                null!,
                new() { RadiusAu = -5.0, Albedo = 2.0 },
                new() { Name = "BrokenRing", RadiusAu = 1.0e-5, Albedo = 0.5, IsRing = true, RingInnerRadiusAu = 5.0e-5, RingOuterRadiusAu = 1.0e-5 },
            },
            LocalLights = new List<LocalLightSource>
            {
                null!,
                new()
                {
                    Name = null!,
                    Kind = (LocalLightKind)77,
                    LuminousIntensityCandela = -100.0,
                    Color = new LightingRgb(5.0, -1.0, double.NaN),
                    RangeAu = -1.0,
                },
            },
            Occluders = new List<LightOccluder>
            {
                null!,
                new() { RadiusAu = 0.0, Transparency01 = 3.0 },
            },
            AtmosphereProfileJson = "{broken",
            SurfaceAltitudeKm = double.NaN,
            AmbientBaseColor = new LightingRgb(double.NaN, -1.0, 5.0),
            Settings = new LightingSettings
            {
                TwilightWidthDegrees = double.NaN,
                NightAmbientScale01 = -1.0,
                ExposureBiasEv = 100.0,
                MaxContributions = 999,
            },
        };

        // Сырое битое состояние нельзя сериализовать без нормализации.
        Assert.Throws<InvalidDataException>(() => LightingSaveState.ToJson(dirty));

        LightingSaveState clamped = dirty.Clamped();
        Assert.Equal(LightingSaveState.CurrentSchemaVersion, clamped.SchemaVersion);
        Assert.Single(clamped.Stars!);
        StarLightSource star = clamped.Stars![0];
        Assert.Equal("star", star.Name);
        Assert.True(double.IsFinite(star.Profile.SurfaceTemperatureK));
        Assert.True(double.IsFinite(star.Profile.LuminositySolar));
        Assert.InRange(star.Profile.RadiusSolar, 0.0, StarLightProfile.MaxRadiusSolar);
        Assert.InRange(star.Profile.LimbDarkeningCoefficient, 0.0, 1.0);
        Assert.Equal(SpectralClass.G, star.Profile.SpectralClass);
        Assert.True(double.IsFinite(star.PositionAu.X));
        Assert.True(double.IsFinite(star.Profile.Activity.FlickerAmplitude01));
        Assert.Equal(0.0, star.Profile.Activity.FlareDuty01);

        // Битое кольцо с R_out < R_in и тело с неположительным радиусом отбрасываются.
        Assert.Empty(clamped.Reflectors!);

        Assert.Single(clamped.LocalLights!);
        Assert.Equal(LocalLightKind.Station, clamped.LocalLights![0].Kind);
        Assert.Equal(0.0, clamped.LocalLights[0].LuminousIntensityCandela);
        Assert.True(clamped.LocalLights[0].Color.IsFinite);
        Assert.Equal(0.0, clamped.LocalLights[0].RangeAu);

        Assert.Empty(clamped.Occluders!);
        Assert.Null(clamped.AtmosphereProfileJson);
        Assert.Equal(0.0, clamped.SurfaceAltitudeKm);
        Assert.True(clamped.AmbientBaseColor.IsFinite);
        Assert.InRange(clamped.Settings!.TwilightWidthDegrees, LightingSettings.MinTwilightWidthDegrees, LightingSettings.MaxTwilightWidthDegrees);
        Assert.Equal(0.0, clamped.Settings.NightAmbientScale01);
        Assert.Equal(30.0, clamped.Settings.ExposureBiasEv);
        Assert.Equal(LightingSettings.MaxContributionsLimit, clamped.Settings.MaxContributions);

        string json = LightingSaveState.ToJson(clamped);
        LightingSaveState loaded = LightingSaveState.FromJson(json);
        Assert.Equal(json, loaded.ToJson());
        LightingContext context = loaded.ToContext();
        Assert.Null(context.Atmosphere);
        Assert.Single(context.Stars);
    }

    [Fact]
    public void SaveState_Limits_AreEnforced()
    {
        var stars = new List<StarLightSource>();
        for (int i = 0; i < LightingSaveState.MaxStars + 5; i++)
        {
            stars.Add(new StarLightSource { Name = $"S{i}", Profile = StarLightProfile.Sun, PositionAu = new Vector3D(i, 0.0, 0.0) });
        }

        var state = new LightingSaveState
        {
            SchemaVersion = LightingSaveState.CurrentSchemaVersion,
            Stars = stars,
            Reflectors = new List<ReflectedLightSource>(),
            LocalLights = new List<LocalLightSource>(),
            Occluders = new List<LightOccluder>(),
            SurfaceAltitudeKm = 0.0,
            AmbientBaseColor = LightingContext.DeepSpaceAmbient,
            Settings = LightingSettings.Default,
        };
        Assert.Throws<InvalidDataException>(() => LightingSaveState.ToJson(state));
        LightingSaveState clamped = state.Clamped();
        Assert.Equal(LightingSaveState.MaxStars, clamped.Stars!.Count);
        Assert.Equal(LightingSaveState.MaxStars, LightingSaveState.FromJson(clamped.ToJson()).Stars!.Count);
    }

    [Fact]
    public void SaveState_Atmosphere_OptionalAndStrict()
    {
        LightingContext noAtmosphere = RichContext() with { Atmosphere = null };
        LightingSaveState state = LightingSaveState.FromContext(noAtmosphere);
        Assert.Null(state.AtmosphereProfileJson);
        string json = state.ToJson();
        LightingSaveState loaded = LightingSaveState.FromJson(json);
        Assert.Null(loaded.ToContext().Atmosphere);

        foreach (PlanetType type in new[] { PlanetType.Rocky, PlanetType.Oceanic, PlanetType.GasGiant, PlanetType.Volcanic })
        {
            LightingContext context = RichContext() with { Atmosphere = AtmosphereProfile.DefaultFor(type) };
            string encoded = LightingSaveState.FromContext(context).ToJson();
            LightingContext restored = LightingSaveState.FromJson(encoded).ToContext();
            Assert.NotNull(restored.Atmosphere);
            Assert.Equal(type, restored.Atmosphere!.PlanetType);
            Assert.Equal(context.Atmosphere!.HasAtmosphere, restored.Atmosphere.HasAtmosphere);
            Assert.Equal(context.Atmosphere.TopAltitudeKm, restored.Atmosphere.TopAltitudeKm);
            Assert.Equal(context.Atmosphere.ScaleHeightKm, restored.Atmosphere.ScaleHeightKm);
        }
    }

    [Fact]
    public void SaveState_OutOfRangeNumericValues_InState_AreRejectedOnSerialize()
    {
        var state = new LightingSaveState
        {
            SchemaVersion = LightingSaveState.CurrentSchemaVersion,
            Stars = new List<StarLightSource>
            {
                new() { Name = "S", Profile = StarLightProfile.Sun with { SurfaceTemperatureK = double.PositiveInfinity } },
            },
            Reflectors = new List<ReflectedLightSource>(),
            LocalLights = new List<LocalLightSource>(),
            Occluders = new List<LightOccluder>(),
            SurfaceAltitudeKm = 0.0,
            AmbientBaseColor = LightingContext.DeepSpaceAmbient,
            Settings = LightingSettings.Default,
        };
        Assert.Throws<InvalidDataException>(() => LightingSaveState.ToJson(state));
    }
}
