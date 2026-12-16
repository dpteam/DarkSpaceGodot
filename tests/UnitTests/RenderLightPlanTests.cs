using System;
using System.Collections.Generic;
using DarkSpace.Core.Atmosphere;
using DarkSpace.Core.Atmosphere.Storms;
using DarkSpace.Core.Data;
using DarkSpace.Core.Lighting;
using DarkSpace.Core.Seamless;
using DarkSpace.Core.UI;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Маппинг чистого космического освещения (<see cref="StarLightProfile"/>,
/// <see cref="CosmicLightingModel"/>) в параметры рендера: цвет/температура/энергия звёзд,
/// бинарные пары, затухание, ночная сторона/сумерки, качественные тиры и детерминизм.
/// </summary>
public sealed class RenderLightPlanTests
{
    private static readonly Vector3D Origin = Vector3D.Zero;

    private static StarLightSource Star(StarLightProfile profile, Vector3D position, string name = "star")
        => new() { Name = name, Profile = profile, PositionAu = position };

    private static void AssertClose(double expected, double actual, double tolerance = 1e-9)
    {
        double scale = Math.Max(1.0, Math.Max(Math.Abs(expected), Math.Abs(actual)));
        Assert.True(
            Math.Abs(expected - actual) <= tolerance * scale,
            $"Ожидалось {expected}, получено {actual} (допуск {tolerance}).");
    }

    [Fact]
    public void SunAtOneAu_MapsColorTemperatureAndReferenceEnergy()
    {
        StarLightSource[] stars = { Star(StarLightProfile.Sun, Origin, "Sun") };
        RenderLightPlan plan = RenderLightPlan.ForObserver(stars, new Vector3D(1.0, 0.0, 0.0), 0.0, LightingRenderBudget.Default);

        Assert.True(plan.HasLight);
        Assert.False(plan.IsStarless);
        Assert.NotNull(plan.Primary);
        RenderStarLight primary = plan.Primary!.Value;
        AssertClose(5772.0, primary.ColorTemperatureK);
        AssertClose(1.0, primary.RelativeIntensity, 1e-9);
        AssertClose(RenderLightPlan.ReferenceStarEnergy, primary.Energy, 1e-9);
        Assert.Equal(StarLightProfile.Sun.Color.Normalized(), primary.Color);
        Assert.True(plan.AmbientEnergy > 0.0);
        AssertClose(-1.0, primary.Direction.X);
    }

    [Fact]
    public void InverseSquare_AtTwoAu_IsQuarterRelativeAndFourthRootEnergy()
    {
        StarLightSource[] stars = { Star(StarLightProfile.Sun, Origin) };
        IReadOnlyList<RenderStarLight> oneAu = RenderLightPlan.MapStars(
            stars,
            new Vector3D(1.0, 0.0, 0.0),
            0.0,
            LightingRenderBudget.Default);
        IReadOnlyList<RenderStarLight> twoAu = RenderLightPlan.MapStars(
            stars,
            new Vector3D(2.0, 0.0, 0.0),
            0.0,
            LightingRenderBudget.Default);
        Assert.Single(oneAu);
        Assert.Single(twoAu);
        RenderStarLight atOne = oneAu[0];
        RenderStarLight atTwo = twoAu[0];

        AssertClose(atOne.RelativeIntensity / atTwo.RelativeIntensity, 4.0, 1e-9);
        AssertClose(atOne.Energy / atTwo.Energy, Math.Sqrt(2.0), 1e-9);
        Assert.True(atOne.Energy > atTwo.Energy);
    }

    [Fact]
    public void StarClasses_ColorsAndEnergiesFollowTemperatureAndLuminosity()
    {
        StarLightSource[] stars =
        {
            Star(StarLightProfile.FromSpectralClass(SpectralClass.O), Origin, "O"),
            Star(StarLightProfile.FromSpectralClass(SpectralClass.G), Origin, "G"),
            Star(StarLightProfile.FromSpectralClass(SpectralClass.K), Origin, "K"),
            Star(StarLightProfile.FromSpectralClass(SpectralClass.M), Origin, "M"),
        };
        IReadOnlyList<RenderStarLight> mapped = RenderLightPlan.MapStars(
            stars,
            new Vector3D(1.0, 0.0, 0.0),
            0.0,
            LightingRenderBudget.Ultra);

        Assert.Equal(4, mapped.Count);
        Assert.Equal("O", mapped[0].Name);
        RenderStarLight o = mapped[0];
        RenderStarLight g = mapped[1];
        RenderStarLight k = mapped[2];
        RenderStarLight m = mapped[3];

        Assert.True(o.Color.B > o.Color.R);
        Assert.True(m.Color.R > m.Color.B);
        Assert.True(o.Energy > g.Energy);
        Assert.True(g.Energy > k.Energy);
        Assert.True(k.Energy > m.Energy);
        Assert.True(o.ColorTemperatureK > g.ColorTemperatureK);
        Assert.True(g.ColorTemperatureK > m.ColorTemperatureK);
    }

    [Fact]
    public void StarEnergyFor_IsMonotonicClampedAndFinite()
    {
        Assert.Equal(0.0, RenderLightPlan.StarEnergyFor(0.0));
        Assert.Equal(0.0, RenderLightPlan.StarEnergyFor(-1.0));
        Assert.Equal(0.0, RenderLightPlan.StarEnergyFor(double.NaN));
        AssertClose(RenderLightPlan.ReferenceStarEnergy, RenderLightPlan.StarEnergyFor(1.0));
        AssertClose(2.8284271247461903, RenderLightPlan.StarEnergyFor(4.0), 1e-9);
        Assert.Equal(RenderLightPlan.MaxStarEnergy, RenderLightPlan.StarEnergyFor(1.0e12));
        Assert.True(RenderLightPlan.StarEnergyFor(1.0e-12) >= RenderLightPlan.MinStarEnergy);
    }

    [Fact]
    public void BinaryPair_ProducesTwoSourcesAndLowSpecKeepsOne()
    {
        StarLightSource[] stars =
        {
            Star(StarLightProfile.FromSpectralClass(SpectralClass.K), new Vector3D(0.02, 0.0, 0.0), "K"),
            Star(StarLightProfile.FromSpectralClass(SpectralClass.M), new Vector3D(-0.02, 0.0, 0.0), "M"),
        };
        IReadOnlyList<RenderStarLight> high = RenderLightPlan.MapStars(
            stars,
            new Vector3D(0.3, 0.0, 0.1),
            0.0,
            LightingRenderBudget.Default);
        IReadOnlyList<RenderStarLight> low = RenderLightPlan.MapStars(
            stars,
            new Vector3D(0.3, 0.0, 0.1),
            0.0,
            LightingRenderBudget.LowSpec);

        Assert.Equal(2, high.Count);
        Assert.True(high[0].IsPrimary);
        Assert.False(high[1].IsPrimary);
        Assert.NotEqual(high[0].Direction, high[1].Direction);
        Assert.NotEqual(high[0].Color, high[1].Color);
        Assert.Single(low);
    }

    [Fact]
    public void Ternary_FoldsExtraSourcesIntoAdditionalFill()
    {
        StarLightSource[] stars =
        {
            Star(StarLightProfile.FromSpectralClass(SpectralClass.G), Origin, "A"),
            Star(StarLightProfile.FromSpectralClass(SpectralClass.K), Origin, "B"),
            Star(StarLightProfile.FromSpectralClass(SpectralClass.M), Origin, "C"),
        };
        RenderPlanetLighting plan = RenderLightPlan.ForPlanet(
            stars,
            new Vector3D(1.0, 0.0, 0.0),
            0.0,
            LightingRenderBudget.Default,
            AtmosphereProfile.DefaultFor(PlanetType.Oceanic));

        Assert.Equal(3, plan.Stars.Count);
        Assert.NotNull(plan.Primary);
        Assert.NotNull(plan.Secondary);
        Assert.True(plan.AdditionalFillEnergy > 0.0);
        Assert.True(plan.AdditionalFillColor.MaxChannel > 0.0);
    }

    [Fact]
    public void BlackHole_HasNoStarLight()
    {
        StarLightSource[] stars =
        {
            Star(StarLightProfile.FromSpectralClass(SpectralClass.BlackHole), Origin, "BH"),
        };
        RenderLightPlan plan = RenderLightPlan.ForObserver(stars, new Vector3D(1.0, 0.0, 0.0), 0.0, LightingRenderBudget.Default);

        Assert.True(plan.IsStarless);
        Assert.False(plan.HasLight);
        Assert.Null(plan.Primary);
        Assert.Empty(plan.Stars);
    }

    [Fact]
    public void LowSpecBudget_OneSourceSimplifiedTerminatorNoReflectionsOrEclipses()
    {
        LightingRenderBudget low = LightingRenderBudget.From(
            lowSpec: true,
            powerSaving: false,
            atmosphereQuality: 3,
            textureDetail: 3,
            shadows: 3);
        LightingRenderBudget high = LightingRenderBudget.From(
            lowSpec: false,
            powerSaving: false,
            atmosphereQuality: 2,
            textureDetail: 2,
            shadows: 2);

        Assert.Equal(LightingRenderTier.Low, low.Tier);
        Assert.Equal(1, low.MaxStarSources);
        Assert.False(low.SupportsSecondaryStar);
        Assert.False(low.ReflectedLightEnabled);
        Assert.False(low.EclipsesEnabled);
        Assert.True(low.SimplifiedTerminator);
        Assert.True(low.TerminatorSoftness > high.TerminatorSoftness);
        Assert.Equal(2, low.UniformUpdatePeriod);

        Assert.Equal(LightingRenderTier.High, high.Tier);
        Assert.Equal(3, high.MaxStarSources);
        Assert.True(high.SupportsSecondaryStar);
        Assert.True(high.ReflectedLightEnabled);
        Assert.True(high.EclipsesEnabled);
        Assert.False(high.SimplifiedTerminator);
        Assert.Equal(1, high.UniformUpdatePeriod);
    }

    [Fact]
    public void PowerSaving_ThrottlesUniformUpdates()
    {
        LightingRenderBudget normal = LightingRenderBudget.From(false, false, 2, 2, 2);
        LightingRenderBudget saving = LightingRenderBudget.From(false, true, 2, 2, 2);
        Assert.Equal(1, normal.UniformUpdatePeriod);
        Assert.Equal(2, saving.UniformUpdatePeriod);
        Assert.Equal(normal.MaxStarSources, saving.MaxStarSources);
    }

    [Fact]
    public void FlightRenderQualityPlan_MapsToMonotonicLightingBudget()
    {
        FlightQualitySettings potato = FlightRenderQualityPlan.FromPreset(WorldQualityPreset.PotatoPc, lowSpec: false);
        FlightQualitySettings high = FlightRenderQualityPlan.FromPreset(WorldQualityPreset.HighSchool, lowSpec: false);
        FlightQualitySettings ultra = FlightRenderQualityPlan.FromPreset(WorldQualityPreset.DptQuantumPc2, lowSpec: false);
        FlightQualitySettings lowSpec = FlightRenderQualityPlan.FromPreset(WorldQualityPreset.IlyaAnbernic, lowSpec: true);

        LightingRenderBudget potatoBudget = LightingRenderBudget.From(potato);
        LightingRenderBudget highBudget = LightingRenderBudget.From(high);
        LightingRenderBudget ultraBudget = LightingRenderBudget.From(ultra);
        LightingRenderBudget lowSpecBudget = LightingRenderBudget.From(lowSpec);

        Assert.True(potatoBudget.Tier <= highBudget.Tier);
        Assert.True(highBudget.Tier <= ultraBudget.Tier);
        Assert.True(potatoBudget.MaxStarSources <= highBudget.MaxStarSources);
        Assert.True(highBudget.MaxStarSources <= ultraBudget.MaxStarSources);
        Assert.Equal(LightingRenderTier.Low, lowSpecBudget.Tier);
        Assert.Equal(1, lowSpecBudget.MaxStarSources);
        Assert.Equal(2, lowSpecBudget.UniformUpdatePeriod);
    }

    [Fact]
    public void OrbitalStormQuality_DoesNotLowerLightingTier()
    {
        FlightQualitySettings high = FlightRenderQualityPlan.FromPreset(WorldQualityPreset.HighSchool, lowSpec: false);
        var storm = OrbitalStormQuality.From(
            atmosphereQuality: 3,
            textureDetail: 3,
            lowSpec: false,
            powerSaving: false);
        LightingRenderBudget budget = LightingRenderBudget.From(high, storm);
        Assert.True(budget.Tier >= LightingRenderTier.High);
        Assert.True(budget.MaxStarSources >= 3);
    }

    [Fact]
    public void PlanetDayNight_FromSurfaceNormal()
    {
        StarLightSource[] stars = { Star(StarLightProfile.Sun, Origin) };
        Vector3D body = new(1.0, 0.0, 0.0);
        AtmosphereProfile atmosphere = AtmosphereProfile.DefaultFor(PlanetType.Oceanic);
        RenderPlanetLighting day = RenderLightPlan.ForPlanet(
            stars, body, 0.0, LightingRenderBudget.Default, atmosphere, 0.0, null, -1, new Vector3D(-1.0, 0.0, 0.0));
        RenderPlanetLighting night = RenderLightPlan.ForPlanet(
            stars, body, 0.0, LightingRenderBudget.Default, atmosphere, 0.0, null, -1, new Vector3D(1.0, 0.0, 0.0));
        double oneDegree = 1.0 * Math.PI / 180.0;
        RenderPlanetLighting twilight = RenderLightPlan.ForPlanet(
            stars,
            body,
            0.0,
            LightingRenderBudget.Default,
            atmosphere,
            0.0,
            null,
            -1,
            new Vector3D(Math.Sin(oneDegree), Math.Cos(oneDegree), 0.0));

        AssertClose(90.0, day.SunElevationDegrees, 1e-6);
        AssertClose(1.0, day.DayFactor01, 1e-9);
        Assert.Equal(DayPhase.Day, day.Phase);
        AssertClose(-90.0, night.SunElevationDegrees, 1e-6);
        AssertClose(0.0, night.DayFactor01, 1e-9);
        Assert.Equal(DayPhase.Night, night.Phase);
        Assert.Equal(DayPhase.CivilTwilight, twilight.Phase);
        Assert.InRange(twilight.DayFactor01, 0.01, 0.99);
        Assert.True(twilight.Twilight01 > 0.5);
    }

    [Fact]
    public void PlanetEclipse_OtherBodyReducesVisibilityOnlyWhenEnabled()
    {
        StarLightSource[] stars = { Star(StarLightProfile.Sun, Origin) };
        Vector3D body = new(1.0, 0.0, 0.0);
        var moon = new ReflectedLightSource
        {
            Name = "Moon",
            PositionAu = new Vector3D(0.5, 0.005, 0.0),
            RadiusAu = 0.006,
            Albedo = 0.12,
        };
        var bodies = new[] { moon };
        RenderPlanetLighting eclipsed = RenderLightPlan.ForPlanet(
            stars,
            body,
            0.0,
            LightingRenderBudget.Default,
            atmosphere: null,
            surfaceAltitudeKm: 0.0,
            occludingBodies: bodies,
            selfReflectorIndex: -1,
            surfaceNormal: new Vector3D(-1.0, 0.0, 0.0));
        LightingRenderBudget noEclipses = LightingRenderBudget.From(false, false, 2, 2, 2) with
        {
            EclipsesEnabled = false,
        };
        RenderPlanetLighting clear = RenderLightPlan.ForPlanet(
            stars,
            body,
            0.0,
            noEclipses,
            atmosphere: null,
            surfaceAltitudeKm: 0.0,
            occludingBodies: bodies,
            selfReflectorIndex: -1,
            surfaceNormal: new Vector3D(-1.0, 0.0, 0.0));

        Assert.InRange(eclipsed.EclipseVisibility01, 0.001, 0.999);
        AssertClose(1.0, clear.EclipseVisibility01);
        Assert.True(eclipsed.Primary.HasValue);
    }

    [Fact]
    public void FromSample_MapsReflectedAndLocalContributions()
    {
        LightingRgb starColor = StarLightProfile.Sun.Color.Normalized();
        var sample = new LightingSample
        {
            HasLight = true,
            Direction = new Vector3D(-1.0, 0.0, 0.0),
            Color = starColor,
            Intensity = 1.0,
            IlluminanceLux = StarLightProfile.SolarIlluminanceLux,
            AmbientColor = LightingContext.DeepSpaceAmbient,
            AmbientIntensity = LightingContext.DeepSpaceAmbient.Luminance,
            Contributions = new List<LightContribution>
            {
                new()
                {
                    Kind = LightContributionKind.Star,
                    Name = "Sun",
                    Direction = new Vector3D(-1.0, 0.0, 0.0),
                    Color = starColor,
                    Intensity = 1.0,
                    IlluminanceLux = StarLightProfile.SolarIlluminanceLux,
                    Visibility01 = 1.0,
                },
                new()
                {
                    Kind = LightContributionKind.Reflected,
                    Name = "Moon",
                    Direction = new Vector3D(0.0, 1.0, 0.0),
                    Color = new LightingRgb(0.6, 0.7, 1.0),
                    Intensity = 0.002,
                    IlluminanceLux = 256.0,
                    Visibility01 = 1.0,
                },
                new()
                {
                    Kind = LightContributionKind.Local,
                    Name = "Station",
                    Direction = new Vector3D(0.0, 0.0, -1.0),
                    Color = new LightingRgb(1.0, 0.70, 0.40),
                    Intensity = 0.0005,
                    IlluminanceLux = 64.0,
                    Visibility01 = 1.0,
                },
            },
        };

        RenderLightPlan plan = RenderLightPlan.FromSample(sample, LightingRenderBudget.Default);
        AssertClose(0.002, plan.ReflectedIntensity);
        Assert.Equal(new LightingRgb(0.6, 0.7, 1.0), plan.ReflectedColor);
        Assert.Equal(1, plan.LocalSourceCount);
        AssertClose(0.0005, plan.LocalIntensity);
        Assert.True(plan.LocalEnergy > 0.0);
        Assert.True(plan.NightBounce > 0.0);
    }

    [Fact]
    public void PlanetAlbedo_ByTypeIsReasonableAndOrdered()
    {
        AssertClose(0.60, RenderLightPlan.PlanetAlbedo(PlanetType.Ice));
        AssertClose(0.45, RenderLightPlan.PlanetAlbedo(PlanetType.GasGiant));
        AssertClose(0.30, RenderLightPlan.PlanetAlbedo(PlanetType.Oceanic));
        AssertClose(0.12, RenderLightPlan.PlanetAlbedo(PlanetType.Rocky));
        AssertClose(0.08, RenderLightPlan.PlanetAlbedo(PlanetType.Volcanic));
        Assert.True(RenderLightPlan.PlanetAlbedo(PlanetType.Ice) > RenderLightPlan.PlanetAlbedo(PlanetType.Rocky));
        Assert.True(RenderLightPlan.PlanetAlbedo(PlanetType.GasGiant) > RenderLightPlan.PlanetAlbedo(PlanetType.Volcanic));
    }

    [Fact]
    public void SameInputs_ProduceSamePlan()
    {
        StarLightSource[] stars =
        {
            Star(StarLightProfile.FromSpectralClass(SpectralClass.G), Origin, "A"),
            Star(StarLightProfile.FromSpectralClass(SpectralClass.K), new Vector3D(0.0, 0.02, 0.0), "B"),
        };
        IReadOnlyList<RenderStarLight> first = RenderLightPlan.MapStars(
            stars, new Vector3D(1.0, 0.0, 0.0), 123.0, LightingRenderBudget.Default);
        IReadOnlyList<RenderStarLight> second = RenderLightPlan.MapStars(
            stars, new Vector3D(1.0, 0.0, 0.0), 123.0, LightingRenderBudget.Default);

        Assert.Equal(first.Count, second.Count);
        for (int i = 0; i < first.Count; i++)
        {
            Assert.Equal(first[i], second[i]);
        }
    }

    [Fact]
    public void NonFiniteInputs_DoNotThrowAndStayFinite()
    {
        StarLightSource[] stars = { Star(StarLightProfile.Sun, new Vector3D(double.NaN, 0.0, 0.0)) };
        IReadOnlyList<RenderStarLight> mapped = RenderLightPlan.MapStars(
            stars,
            new Vector3D(double.NaN, double.PositiveInfinity, 0.0),
            double.NaN,
            LightingRenderBudget.Default);
        Assert.Empty(mapped);

        RenderPlanetLighting planet = RenderLightPlan.ForPlanet(
            stars,
            new Vector3D(double.NaN, 0.0, 0.0),
            double.NaN,
            LightingRenderBudget.Default);
        Assert.False(planet.HasLight);
        Assert.True(double.IsFinite(planet.AmbientEnergy));
        Assert.True(double.IsFinite(planet.NightBounce));
        Assert.True(double.IsFinite(planet.Twilight01));
        Assert.True(double.IsFinite(planet.DayFactor01));
    }
}