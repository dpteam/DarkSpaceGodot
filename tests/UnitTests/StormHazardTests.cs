using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using DarkSpace.Core.Atmosphere;
using DarkSpace.Core.Atmosphere.Storms;
using DarkSpace.Core.Landing;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Влияние грозы на игру (чистое ядро): видимость, болтанка, ослепление, урон разрядов,
/// предупреждения, укрытие, риск посадки и детерминизм расписания. Снимок мира/digest/golden
/// не участвуют — это presentation-данные.
/// </summary>
public sealed class StormHazardTests
{
    private const ulong Seed = 0x5EED1234ABCDEF01UL;

    private static StormProfile Earth()
        => StormModel.Derive(LandingAtmosphereLook.FromPreset(AtmospherePresetKind.Earthlike), Seed);

    private static StormProfile Dust()
        => StormModel.Derive(LandingAtmosphereLook.FromPreset(AtmospherePresetKind.ThinMartian), Seed) with
        {
            Kind = StormKind.DustStorm,
            Intensity01 = 0.8f,
            Coverage01 = 0.9f,
            Density01 = 0.9f,
            Lightning01 = 0.4f,
            StrikeRatePerMinute = 0.2f,
        };

    [Fact]
    public void VacuumAndClearSky_HaveNoHazard()
    {
        LandingAtmosphereLook vacuum = LandingAtmosphereLook.Generate(Seed, DarkSpace.Core.Data.PlanetType.Rocky, LandingBiome.Rocky);
        StormProfile vacuumProfile = StormModel.Derive(vacuum, Seed);
        Assert.False(vacuumProfile.IsActive);

        var context = new StormHazardContext(AltitudeMeters: 120.0, AirspeedMps: 90.0);
        StormHazardSample sample = StormHazardModel.Sample(vacuumProfile, Seed, 42.0, context, null, double.PositiveInfinity, lowSpec: true);
        Assert.False(sample.IsActive);
        Assert.Equal(1.0, sample.Visibility01);
        Assert.Equal(0.0, sample.Turbulence01);
        Assert.Equal(0.0, sample.LandingRisk01);
        Assert.Equal(StormWarningLevel.None, sample.Warning);
        Assert.False(sample.GoAroundRecommended);
        Assert.Equal(0.0, sample.GustMps2);
        Assert.Equal(string.Empty, StormHazardHud.SituationLine(sample, vacuumProfile));

        var tracker = new StormHazardTracker(Seed, vacuumProfile, lowSpec: false);
        tracker.Advance(1000.0);
        Assert.Empty(tracker.RecentStrikes);
        Assert.Equal(double.PositiveInfinity, tracker.NextStrikeTimeSeconds);
        Assert.False(tracker.Sample(context).IsActive);
    }

    [Fact]
    public void Turbulence_IsDeterministicBounded_AndGrowsWithStormAndSpeed()
    {
        StormProfile earth = Earth();
        Assert.True(earth.IsActive);
        var context = new StormHazardContext(AltitudeMeters: earth.CloudBaseMeters + 40.0, AirspeedMps: 110.0, HeadingRad: 0.3);

        StormHazardSample a = StormHazardModel.Sample(earth, Seed, 17.25, context, null, double.PositiveInfinity, lowSpec: false);
        StormHazardSample b = StormHazardModel.Sample(earth, Seed, 17.25, context, null, double.PositiveInfinity, lowSpec: false);
        StormHazardSample later = StormHazardModel.Sample(earth, Seed, 19.25, context, null, double.PositiveInfinity, lowSpec: false);
        Assert.Equal(a, b);
        Assert.NotEqual(a.GustX_Mps2, later.GustX_Mps2);
        Assert.InRange(a.Turbulence01, 0.0, 1.0);
        Assert.True(a.GustMps2 <= StormHazardModel.MaxGustMps2 + 1e-9);
        Assert.True(double.IsFinite(a.GustX_Mps2) && double.IsFinite(a.GustY_Mps2) && double.IsFinite(a.GustZ_Mps2));

        StormHazardSample weak = StormHazardModel.Sample(
            earth with { Intensity01 = 0.05f },
            Seed,
            17.25,
            context,
            null,
            double.PositiveInfinity,
            lowSpec: false);
        Assert.True(weak.Turbulence01 < a.Turbulence01);

        StormHazardSample slow = StormHazardModel.Sample(
            earth,
            Seed,
            17.25,
            context with { AirspeedMps = 0.0 },
            null,
            double.PositiveInfinity,
            lowSpec: false);
        Assert.True(slow.Turbulence01 < a.Turbulence01);

        StormHazardSample high = StormHazardModel.Sample(
            earth,
            Seed,
            17.25,
            context with { AltitudeMeters = earth.CloudTopMeters + 2500.0 },
            null,
            double.PositiveInfinity,
            lowSpec: false);
        Assert.True(high.Turbulence01 < a.Turbulence01);

        StormHazardSample sheltered = StormHazardModel.Sample(
            earth,
            Seed,
            17.25,
            context with { Shelter = StormShelterKind.Cave },
            null,
            double.PositiveInfinity,
            lowSpec: false);
        Assert.True(sheltered.Turbulence01 < a.Turbulence01);
        Assert.Equal(0.82, sheltered.Shelter01, 9);
        Assert.Equal(0.18, sheltered.Exposure01, 9);

        // LowSpec — одна октава: амплитуда та же (не больше максимума), болтанка та же.
        StormHazardSample low = StormHazardModel.Sample(earth, Seed, 17.25, context, null, double.PositiveInfinity, lowSpec: true);
        Assert.Equal(a.Turbulence01, low.Turbulence01);
        Assert.True(low.GustMps2 <= StormHazardModel.MaxGustMps2 + 1e-9);
        Assert.True(low.GustMps2 > 0.0);
    }

    [Fact]
    public void Visibility_DropsWithStorm_AndDependsOnCloudChemistry()
    {
        StormProfile earth = Earth();
        StormProfile dust = Dust();
        Assert.True(earth.IsActive && dust.IsActive);
        Assert.True(StormHazardModel.Visibility01(earth) < 1.0);
        Assert.True(StormHazardModel.Visibility01(dust) < StormHazardModel.Visibility01(earth));
        Assert.Equal(1.0, StormHazardModel.Visibility01(StormProfile.None));
        Assert.Equal(0.5, StormHazardModel.Visibility01(StormProfile.None, 0.5), 9);

        StormHazardSample half = StormHazardModel.Sample(
            earth,
            Seed,
            3.0,
            new StormHazardContext(VisibilityBaseline01: 0.5),
            null,
            double.PositiveInfinity,
            lowSpec: false);
        Assert.True(half.Visibility01 <= 0.5);
        Assert.InRange(half.Visibility01, 0.0, 1.0);
        Assert.True(half.Visibility01 < 0.5);
    }

    [Fact]
    public void StrikeImpact_DamagesOnlyGroundStrikes_AndShelterReducesIt()
    {
        var near = new LightningStrike
        {
            Index = 3,
            TimeSeconds = 10.0,
            Kind = LightningStrikeKind.CloudToGround,
            Position = new StormPoint3(12.0, 0.0, -9.0),
            CloudBaseMeters = 500.0,
            DistanceMeters = 15.0,
            AzimuthRad = 0.8,
            Intensity01 = 0.95,
            BranchCount = 2,
            BoltLengthMeters = 620.0,
            ThunderDelaySeconds = 0.044,
            Danger01 = 0.92,
            JitterSeed = 99UL,
        };
        StormStrikeImpact exposed = StormHazardModel.Impact(near, new StormHazardContext());
        StormStrikeImpact cave = StormHazardModel.Impact(near, new StormHazardContext(Shelter: StormShelterKind.Cave));
        StormStrikeImpact shielded = StormHazardModel.Impact(near, new StormHazardContext(HullShielding01: 1.0));
        Assert.True(exposed.HitsHull);
        Assert.InRange(exposed.Damage01, 0.0, 1.0);
        Assert.True(exposed.Damage01 > 0.0);
        Assert.True(cave.Damage01 < exposed.Damage01);
        Assert.True(shielded.Damage01 < exposed.Damage01);
        Assert.True(cave.Dazzle01 < exposed.Dazzle01);
        Assert.True(shielded.Danger01 < exposed.Danger01);

        LightningStrike cloud = near with { Kind = LightningStrikeKind.CloudToCloud, Danger01 = 0.0 };
        StormStrikeImpact cloudImpact = StormHazardModel.Impact(cloud, new StormHazardContext());
        Assert.False(cloudImpact.HitsHull);
        Assert.Equal(0.0, cloudImpact.Damage01);
        Assert.Equal(0.0, cloudImpact.Shock01);
        Assert.True(cloudImpact.Dazzle01 > 0.0);

        LightningStrike sheet = near with { Kind = LightningStrikeKind.Sheet, Danger01 = 0.0 };
        Assert.Equal(0.0, StormHazardModel.Impact(sheet, new StormHazardContext()).Damage01);
    }

    [Fact]
    public void HazardSample_UsesRecentStrikesForDamageDazzleAndEmergency()
    {
        StormProfile earth = Earth();
        var strike = new LightningStrike
        {
            Index = 1,
            TimeSeconds = 9.6,
            Kind = LightningStrikeKind.CloudToGround,
            Position = new StormPoint3(5.0, 0.0, 2.0),
            CloudBaseMeters = 480.0,
            DistanceMeters = 5.4,
            AzimuthRad = 1.2,
            Intensity01 = 1.0,
            BranchCount = 1,
            BoltLengthMeters = 600.0,
            ThunderDelaySeconds = 0.016,
            Danger01 = 0.96,
            JitterSeed = 7UL,
        };
        var recent = new List<LightningStrike> { strike };
        StormHazardSample hit = StormHazardModel.Sample(
            earth,
            Seed,
            10.0,
            new StormHazardContext(AltitudeMeters: 0.0, Landed: true, Shelter: StormShelterKind.Exposed),
            recent,
            8.0,
            lowSpec: false);
        Assert.True(hit.DamagePerSecond01 > 0.0);
        Assert.True(hit.Dazzle01 > 0.0);
        Assert.True(hit.Shock01 > 0.0);
        Assert.Equal(StormWarningLevel.Emergency, hit.Warning);
        Assert.Equal(1, hit.RecentStrikeCount);
        Assert.NotNull(hit.LastStrike);
        Assert.Equal(0.4, hit.LastStrikeAgeSeconds, 9);
        Assert.True(hit.IsNearStrike);

        StormHazardSample old = StormHazardModel.Sample(
            earth,
            Seed,
            20.0,
            new StormHazardContext(),
            recent,
            8.0,
            lowSpec: false);
        Assert.Equal(0.0, old.DamagePerSecond01);
        Assert.Equal(0.0, old.Dazzle01);
        Assert.Equal(0, old.RecentStrikeCount);
        Assert.Null(old.LastStrike);

        StormHazardSample sheltered = StormHazardModel.Sample(
            earth,
            Seed,
            10.0,
            new StormHazardContext(Shelter: StormShelterKind.Deep, HullShielding01: 1.0),
            recent,
            8.0,
            lowSpec: false);
        Assert.True(sheltered.DamagePerSecond01 < hit.DamagePerSecond01);
        Assert.True(sheltered.Shock01 < hit.Shock01);
        Assert.InRange(sheltered.Shock01, 0.0, 0.25 + 1e-9);
    }

    [Fact]
    public void Tracker_IsDeterministic_MatchesTimeline_AndForecastsNextStrike()
    {
        StormProfile earth = Earth();
        Assert.True(earth.HasLightning);
        var first = new StormHazardTracker(Seed, earth, lowSpec: false);
        var second = new StormHazardTracker(Seed, earth, lowSpec: false);
        Assert.Equal(LightningTimeline.ScheduleSeed(Seed, earth), first.Seed);
        Assert.Equal(first.Seed, second.Seed);

        var played = new List<LightningStrike>();
        var samples = new List<StormHazardSample>();
        var context = new StormHazardContext(AltitudeMeters: 200.0, AirspeedMps: 85.0);
        for (double t = 0.0; t <= 300.0; t += 0.25)
        {
            first.Advance(t, 8.0, 4);
            second.Advance(t, 8.0, 4);
            played.AddRange(first.RecentStrikes.Where(s => !played.Contains(s)));
            if (t % 10.0 < 0.25)
            {
                samples.Add(first.Sample(context));
                Assert.Equal(first.Sample(context), second.Sample(context));
            }
        }

        IReadOnlyList<LightningStrike> expected = LightningTimeline.Between(first.Seed, earth, 0.0, 300.0, 32);
        Assert.NotEmpty(expected);
        Assert.Equal(expected.Count, played.Count);
        for (int i = 0; i < expected.Count; i++)
        {
            Assert.Equal(expected[i], played[i]);
        }

        Assert.All(samples, s =>
        {
            Assert.True(s.IsActive);
            Assert.True(double.IsFinite(s.SecondsToNextStrike));
            Assert.InRange(s.SecondsToNextStrike, 0.0, LightningTimeline.MaxIntervalSeconds);
            Assert.NotEqual(StormWarningLevel.None, s.Warning);
        });

        // Время назад — сброс окна без исключений и без чужих ударов.
        first.Advance(1.0);
        Assert.Equal(1.0, first.LastTimeSeconds);
        Assert.All(first.RecentStrikes, s => Assert.True(s.TimeSeconds <= first.NextStrikeTimeSeconds));
    }

    [Fact]
    public void LandingRisk_IsHighInCrosswind_AndLowWhenLandedOrSheltered()
    {
        StormProfile storm = Earth() with
        {
            Kind = StormKind.Thunderstorm,
            Intensity01 = 1.0f,
            Coverage01 = 1.0f,
            Density01 = 1.0f,
            Lightning01 = 1.0f,
            StrikeRatePerMinute = 5.0f,
            DangerRadiusMeters = 300.0f,
            WindX = 0.0f,
            WindZ = 120.0f,
            ExtentMeters = 900.0f,
        };
        var flying = new StormHazardContext(
            AltitudeMeters: 300.0,
            AirspeedMps: 120.0,
            HeadingRad: Math.PI * 0.5,
            Shelter: StormShelterKind.Cockpit,
            HullShielding01: 0.4);
        StormHazardSample inFlight = StormHazardModel.Sample(storm, Seed, 11.0, flying, null, 3.0, lowSpec: true);
        Assert.True(inFlight.LandingRisk01 >= StormHazardModel.GoAroundRiskThreshold);
        Assert.True(inFlight.GoAroundRecommended);
        Assert.True(inFlight.CrosswindMps > 100.0);
        Assert.True(inFlight.Warning >= StormWarningLevel.Warning);

        StormHazardSample landed = StormHazardModel.Sample(storm, Seed, 11.0, flying with { Landed = true, AltitudeMeters = 0.0 }, null, 3.0, lowSpec: true);
        Assert.True(landed.LandingRisk01 < inFlight.LandingRisk01);
        Assert.False(landed.GoAroundRecommended);
        Assert.True(landed.DamagePerSecond01 <= inFlight.DamagePerSecond01 + 1e-9);

        StormHazardSample deep = StormHazardModel.Sample(
            storm,
            Seed,
            11.0,
            flying with { Shelter = StormShelterKind.Deep, HullShielding01 = 1.0 },
            null,
            3.0,
            lowSpec: true);
        Assert.True(deep.ElectricalRisk01 < inFlight.ElectricalRisk01);

        // Без грозы риска нет даже при «штормовом» контексте.
        Assert.Equal(
            0.0,
            StormHazardModel.LandingRisk(StormProfile.None, 0.1, 200.0, 50.0, 1.0, 1.0, false));
    }

    [Fact]
    public void HudLines_AreReadableAndCultureInvariant()
    {
        StormProfile earth = Earth();
        var context = new StormHazardContext(AltitudeMeters: 0.0, Landed: true, Shelter: StormShelterKind.Canopy);
        StormHazardSample sample = StormHazardModel.Sample(earth, Seed, 5.0, context, null, 4.0, lowSpec: false);

        string line = StormHazardHud.SituationLine(sample, earth);
        Assert.Contains("ГРОЗА", line);
        Assert.Contains("видимость", line);
        Assert.Contains("болтанка", line);
        Assert.Contains("удар через", line);
        Assert.Contains("УКРЫТИЕ", StormHazardHud.ShelterLine(sample, StormShelterKind.Canopy));
        Assert.Contains("навес", StormHazardHud.ShelterLine(sample, StormShelterKind.Canopy));
        Assert.Equal("ясно", StormHazardHud.WarningWord(StormWarningLevel.None));
        Assert.Equal("нет", StormHazardHud.TurbulenceWord(0.0));
        Assert.Equal("жестокая", StormHazardHud.TurbulenceWord(1.0));

        CultureInfo previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            string de = line + "|" + StormHazardHud.LandingLine(sample, earth) + "|" + StormHazardHud.WarningLine(sample);
            CultureInfo.CurrentCulture = new CultureInfo("ru-RU");
            string ru = StormHazardHud.SituationLine(sample, earth)
                + "|" + StormHazardHud.LandingLine(sample, earth)
                + "|" + StormHazardHud.WarningLine(sample);
            Assert.Equal(de, ru);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
            Thread.CurrentThread.CurrentCulture = previous;
        }

        // Пустые строки без грозы.
        StormHazardSample none = StormHazardModel.Sample(StormProfile.None, 0UL, 0.0, default, null, double.PositiveInfinity, false);
        Assert.Equal(string.Empty, StormHazardHud.SituationLine(none, StormProfile.None));
        Assert.Equal(string.Empty, StormHazardHud.LandingLine(none, StormProfile.None));
        Assert.Equal(string.Empty, StormHazardHud.WarningLine(none));
        Assert.Equal(string.Empty, StormHazardHud.ShelterLine(none, StormShelterKind.Exposed));
    }
}