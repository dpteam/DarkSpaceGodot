using System;
using System.Collections.Generic;
using DarkSpace.Core.Atmosphere;
using DarkSpace.Core.Data;
using DarkSpace.Core.Lighting;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Единая модель освещения интерьеров (корабль/станция): окно/ambient из того же космического
/// света, что орбита и поверхность, масштаб ламп по фазе суток, затмение, док и тиры LowSpec.
/// </summary>
public sealed class InteriorLightingPlanTests
{
    private static readonly Vector3D Origin = Vector3D.Zero;
    private static readonly Vector3D ShipAtOneAu = new(1.0, 0.0, 0.0);

    private static StarLightSource Star(StarLightProfile profile, Vector3D position, string name = "star")
        => new() { Name = name, Profile = profile, PositionAu = position };

    private static void AssertClose(double expected, double actual, double tolerance = 1e-9)
    {
        double scale = Math.Max(1.0, Math.Max(Math.Abs(expected), Math.Abs(actual)));
        Assert.True(
            Math.Abs(expected - actual) <= tolerance * scale,
            $"Ожидалось {expected}, получено {actual} (допуск {tolerance}).");
    }

    private static InteriorLightingPlan DeepSpacePlan(
        LightingRenderBudget budget,
        bool docked = false,
        IReadOnlyList<InteriorLightSource>? locals = null)
    {
        StarLightSource[] stars = { Star(StarLightProfile.Sun, Origin, "Sun") };
        RenderPlanetLighting outside = RenderLightPlan.ForPlanet(
            stars,
            ShipAtOneAu,
            0.0,
            budget);
        return InteriorLightingPlan.From(outside, budget, docked, locals);
    }

    [Fact]
    public void DeepSpaceSunAtOneAu_BrightWindowAndStarTintedAmbient()
    {
        InteriorLightingPlan plan = DeepSpacePlan(LightingRenderBudget.Default);

        Assert.True(plan.HasWindowLight);
        Assert.True(plan.HasOutsideLight);
        AssertClose(1.0, plan.EclipseVisibility01, 1e-9);
        Assert.InRange(plan.WindowEnergy, 1.0, InteriorLightingPlan.MaxWindowEnergy);
        Assert.InRange(plan.AmbientTintWeight01, InteriorLightingPlan.MinAmbientTintWeight, InteriorLightingPlan.MaxAmbientTintWeight);
        Assert.InRange(plan.AmbientScale01, 1.0, 1.20);
        AssertClose(StarLightProfile.Sun.Color.Normalized().R, plan.WindowColor.R, 1e-6);
        AssertClose(StarLightProfile.Sun.Color.Normalized().G, plan.WindowColor.G, 1e-6);
        Assert.True(plan.WindowLightEnabled);
        Assert.Equal(1, plan.UpdatePeriodFrames);
        Assert.Equal(0.0, plan.DockGlow01);
    }

    [Fact]
    public void Twilight_ThroughAtmosphereTurnsWindowWarm()
    {
        StarLightSource[] stars = { Star(StarLightProfile.Sun, Origin, "Sun") };
        AtmosphereProfile atmosphere = AtmosphereProfile.DefaultFor(PlanetType.Oceanic);
        Vector3D body = ShipAtOneAu;
        double oneDegree = Math.PI / 180.0;
        RenderPlanetLighting day = RenderLightPlan.ForPlanet(
            stars,
            body,
            0.0,
            LightingRenderBudget.Default,
            atmosphere,
            0.0,
            null,
            -1,
            new Vector3D(-1.0, 0.0, 0.0));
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

        InteriorLightingPlan dayPlan = InteriorLightingPlan.From(day, LightingRenderBudget.Default);
        InteriorLightingPlan twilightPlan = InteriorLightingPlan.From(twilight, LightingRenderBudget.Default);

        Assert.True(dayPlan.Twilight01 < 0.05);
        Assert.True(twilightPlan.Twilight01 > dayPlan.Twilight01);
        double dayRatio = dayPlan.WindowColor.R / Math.Max(1e-9, dayPlan.WindowColor.B);
        double twilightRatio = twilightPlan.WindowColor.R / Math.Max(1e-9, twilightPlan.WindowColor.B);
        Assert.True(twilightRatio > dayRatio, $"Ожидался тёплый закат: {twilightRatio} > {dayRatio}.");
        Assert.Equal(DayPhase.CivilTwilight, twilightPlan.Phase);
    }

    [Fact]
    public void Eclipse_DimsWindowAndKeepsInteriorFinite()
    {
        StarLightSource[] stars = { Star(StarLightProfile.Sun, Origin, "Sun") };
        var moon = new ReflectedLightSource
        {
            Name = "Moon",
            PositionAu = new Vector3D(0.5, 0.005, 0.0),
            RadiusAu = 0.012,
            Albedo = 0.12,
        };
        var bodies = new[] { moon };
        RenderPlanetLighting eclipsed = RenderLightPlan.ForPlanet(
            stars,
            ShipAtOneAu,
            0.0,
            LightingRenderBudget.Default,
            atmosphere: null,
            surfaceAltitudeKm: 0.0,
            occludingBodies: bodies,
            selfReflectorIndex: -1);
        LightingRenderBudget noEclipses = LightingRenderBudget.Default with { EclipsesEnabled = false };
        RenderPlanetLighting clear = RenderLightPlan.ForPlanet(
            stars,
            ShipAtOneAu,
            0.0,
            noEclipses,
            atmosphere: null,
            surfaceAltitudeKm: 0.0,
            occludingBodies: bodies,
            selfReflectorIndex: -1);

        InteriorLightingPlan eclipsedPlan = InteriorLightingPlan.From(eclipsed, LightingRenderBudget.Default);
        InteriorLightingPlan clearPlan = InteriorLightingPlan.From(clear, noEclipses);

        Assert.True(clearPlan.EclipseVisibility01 > 0.99);
        Assert.True(eclipsedPlan.EclipseVisibility01 < 0.05);
        Assert.True(eclipsedPlan.WindowEnergy < clearPlan.WindowEnergy);
        Assert.InRange(eclipsedPlan.WindowEnergy, InteriorLightingPlan.MinWindowEnergy, 0.2);
        // Ночью лампы отсека «добирают» читаемость, эмиссия почти не меняется.
        Assert.True(eclipsedPlan.CabinScale01 >= clearPlan.CabinScale01);
        Assert.InRange(eclipsedPlan.EmissiveScale01, 0.95, 1.05);
        Assert.True(double.IsFinite(eclipsedPlan.AmbientScale01));
        Assert.True(double.IsFinite(eclipsedPlan.WindowGlow01));
    }

    [Fact]
    public void BlackHole_DarkWindowWithoutDock_ButDockGlowLightsIt()
    {
        StarLightSource[] stars = { Star(StarLightProfile.FromSpectralClass(SpectralClass.BlackHole), Origin, "BH") };
        RenderPlanetLighting outside = RenderLightPlan.ForPlanet(stars, ShipAtOneAu, 0.0, LightingRenderBudget.Default);
        InteriorLightingPlan dark = InteriorLightingPlan.From(outside, LightingRenderBudget.Default);
        InteriorLightingPlan docked = InteriorLightingPlan.From(outside, LightingRenderBudget.Default, docked: true);

        Assert.False(dark.HasOutsideLight);
        AssertClose(InteriorLightingPlan.MinWindowEnergy, dark.WindowEnergy, 1e-9);
        Assert.Equal(0.0, dark.DockGlow01);
        AssertClose(1.0, docked.DockGlow01, 1e-9);
        Assert.True(docked.WindowEnergy > dark.WindowEnergy);
        Assert.True(docked.WindowEnergy >= InteriorLightingPlan.MinWindowEnergy + InteriorLightingPlan.DockWindowBonus);
        // Свет дока тёплый: красный канал не меньше синего.
        Assert.True(docked.WindowColor.R >= docked.WindowColor.B);
    }

    [Fact]
    public void Docking_RaisesAmbientAndAirlockScale()
    {
        InteriorLightingPlan space = DeepSpacePlan(LightingRenderBudget.Default);
        InteriorLightingPlan docked = DeepSpacePlan(LightingRenderBudget.Default, docked: true);

        Assert.True(docked.AmbientScale01 > space.AmbientScale01);
        Assert.True(docked.AmbientTintWeight01 > space.AmbientTintWeight01);
        Assert.True(docked.WindowEnergy > space.WindowEnergy);
        Assert.True(docked.AirlockScale01 > space.AirlockScale01);
        Assert.Equal(docked.AirlockScale01, docked.ScaleFor(InteriorLightKind.Airlock));
        Assert.Equal(docked.CabinScale01, docked.ScaleFor(InteriorLightKind.Cabin));
        Assert.Equal(docked.ConsoleScale01, docked.ScaleFor(InteriorLightKind.Console));
        Assert.Equal(docked.EmissiveScale01, docked.ScaleFor(InteriorLightKind.Reactor));
        Assert.Equal(1.0, docked.ScaleFor(InteriorLightKind.Window));
    }

    [Fact]
    public void LowSpecTier_DropsWindowLightAndThrottlesUpdates()
    {
        InteriorLightingPlan low = DeepSpacePlan(LightingRenderBudget.LowSpec);
        InteriorLightingPlan high = DeepSpacePlan(LightingRenderBudget.Default);

        Assert.False(low.WindowLightEnabled);
        Assert.True(high.WindowLightEnabled);
        Assert.Equal(LightingRenderBudget.MaxUniformUpdatePeriod, low.UpdatePeriodFrames);
        Assert.Equal(LightingRenderBudget.MinUniformUpdatePeriod, high.UpdatePeriodFrames);
        Assert.True(low.AmbientTintWeight01 < high.AmbientTintWeight01);
        Assert.Equal(LightingRenderTier.Low, low.Budget.Tier);
        // Упрощённый терминатор не раздувает сумерки за окном.
        Assert.True(low.Twilight01 <= high.Twilight01);
    }

    [Fact]
    public void LocalLights_AreSummarizedDeterministically()
    {
        var locals = new List<InteriorLightSource>
        {
            new() { Name = "Cabin", Kind = InteriorLightKind.Cabin, Color = new LightingRgb(1.0, 0.8, 0.5), Energy = 1.25 },
            new() { Name = "Console", Kind = InteriorLightKind.Console, Color = new LightingRgb(0.3, 0.9, 1.0), Energy = 0.75 },
            new() { Name = "Off", Kind = InteriorLightKind.Cabin, Energy = 0.0 },
            new() { Name = "Broken", Kind = (InteriorLightKind)99, Energy = 1.0 },
        };

        InteriorLightingPlan first = DeepSpacePlan(LightingRenderBudget.Default, locals: locals);
        InteriorLightingPlan second = DeepSpacePlan(LightingRenderBudget.Default, locals: locals);

        Assert.Equal(first, second);
        Assert.Equal(2, first.LocalLightCount);
        AssertClose(2.0, first.LocalLightEnergy, 1e-9);
        Assert.True(first.LocalLightColor.MaxChannel > 0.0);
        AssertClose(1.0, first.LocalLightColor.MaxChannel, 1e-9);
    }

    [Fact]
    public void NonFiniteInputs_AreSanitized()
    {
        var outside = new RenderPlanetLighting
        {
            Primary = new RenderStarLight
            {
                Color = new LightingRgb(double.NaN, 1.0, 0.0),
                RelativeIntensity = double.NaN,
                Visibility01 = double.PositiveInfinity,
            },
            Twilight01 = double.NaN,
            DayFactor01 = double.NaN,
            SunsetColor = new LightingRgb(double.PositiveInfinity, 0.0, 0.0),
        };

        InteriorLightingPlan plan = InteriorLightingPlan.From(outside, LightingRenderBudget.Default);

        Assert.True(double.IsFinite(plan.AmbientTintWeight01));
        Assert.True(double.IsFinite(plan.AmbientScale01));
        Assert.True(double.IsFinite(plan.WindowEnergy));
        Assert.True(double.IsFinite(plan.WindowGlow01));
        Assert.True(double.IsFinite(plan.CabinScale01));
        Assert.True(double.IsFinite(plan.Twilight01));
        Assert.True(plan.AmbientTint.IsFinite);
        Assert.True(plan.WindowColor.IsFinite);
        Assert.InRange(plan.WindowEnergy, InteriorLightingPlan.MinWindowEnergy, InteriorLightingPlan.MaxWindowEnergy);
    }

    [Fact]
    public void Describe_IsCultureInvariantAndReadable()
    {
        InteriorLightingPlan plan = DeepSpacePlan(LightingRenderBudget.Default);
        string text = plan.Describe();

        Assert.Contains("интерьер", text, StringComparison.Ordinal);
        Assert.Contains("обновление 1/1", text, StringComparison.Ordinal);
        Assert.Contains("лампы 0", text, StringComparison.Ordinal);
    }

    [Fact]
    public void EmissiveNightScale_IsBrighterAtNightAndMonotonic()
    {
        double night = RenderLightPlan.EmissiveNightScale(0.0);
        double noon = RenderLightPlan.EmissiveNightScale(1.0);
        double dusk = RenderLightPlan.EmissiveNightScale(0.5);

        AssertClose(1.15, night, 1e-9);
        AssertClose(0.85, noon, 1e-9);
        Assert.True(night > dusk && dusk > noon);
        AssertClose(night, RenderLightPlan.EmissiveNightScale(double.NaN), 1e-9);
        AssertClose(night, RenderLightPlan.EmissiveNightScale(double.PositiveInfinity), 1e-9);
        Assert.InRange(RenderLightPlan.EmissiveNightScale(-5.0), 0.85, 1.15);
    }
}