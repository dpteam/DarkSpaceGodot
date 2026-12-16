using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using DarkSpace.Core.Atmosphere;
using DarkSpace.Core.Atmosphere.Storms;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Data;
using DarkSpace.Core.Landing;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Грозы и штормовые облака поверхности (чистое ядро): детерминизм профиля и расписания ударов от
/// сида/времени, частота и редкость по химии облаков, отсутствие ударов в вакууме и ясную погоду,
/// совместимость с биомами/пресетами, «ударило рядом» как данные, HUD-строки, JSON/клампы,
/// процедурный гром и запрещённые API. Снимок мира/digest/golden не участвуют.
/// </summary>
public sealed class StormSurfaceTests
{
    private const ulong Seed = 0x5EED1234ABCDEF01UL;

    private static readonly LandingAtmosphereLook ClearSky = LandingAtmosphereLook.FromEnvironment(
        AtmosphereCompositionAnalyzer.AnalyzePreset(AtmospherePresetKind.Earthlike)) with
        {
            CloudKind = AtmosphereCloudType.None,
            CloudCoverage01 = 0.0f,
            CloudDensity01 = 0.0f,
            Lightning01 = 0.0f,
            Storm01 = 0.0f,
        };

    private static readonly LandingAtmosphereLook ThinClouds = LandingAtmosphereLook.FromPreset(AtmospherePresetKind.Earthlike) with
    {
        CloudCoverage01 = 0.06f,
        Lightning01 = 0.9f,
        Storm01 = 0.9f,
    };

    [Fact]
    public void Derive_IsDeterministicFromAtmosphereAndSeed()
    {
        foreach (AtmospherePresetKind preset in Enum.GetValues<AtmospherePresetKind>())
        {
            if (preset == AtmospherePresetKind.Custom)
            {
                continue;
            }

            LandingAtmosphereLook look = LandingAtmosphereLook.FromPreset(preset);
            StormProfile a = StormModel.Derive(look, Seed);
            StormProfile b = StormModel.Derive(look, Seed);
            Assert.Equal(a, b);
            Assert.Equal(a.Kind, b.Kind);
            Assert.Equal(a.FlashColor, b.FlashColor);
            Assert.Equal(a.WindX, b.WindX);
            Assert.Equal(a.WindZ, b.WindZ);
            Assert.InRange(a.Intensity01, 0.0f, 1.0f);
            Assert.InRange(a.Lightning01, 0.0f, 1.0f);
            Assert.True(float.IsFinite(a.CloudBaseMeters) && float.IsFinite(a.CloudLayerMeters));
            Assert.True(a.CloudLayerMeters >= 160.0f);
            if (a.IsActive)
            {
                Assert.True(a.CloudTopMeters > a.CloudBaseMeters);
                Assert.NotEqual(StormKind.None, a.Kind);
            }
        }

        LandingAtmosphereLook earth = LandingAtmosphereLook.FromPreset(AtmospherePresetKind.Earthlike);
        StormProfile seedA = StormModel.Derive(earth, 1UL);
        StormProfile seedB = StormModel.Derive(earth, 2UL);
        Assert.NotEqual((seedA.WindX, seedA.WindZ), (seedB.WindX, seedB.WindZ));
        Assert.Equal(seedA.Kind, seedB.Kind);
    }

    [Fact]
    public void Presets_MapCloudChemistryToStormKindsAndRarity()
    {
        StormProfile earth = StormModel.Derive(LandingAtmosphereLook.FromPreset(AtmospherePresetKind.Earthlike), Seed);
        StormProfile venus = StormModel.Derive(LandingAtmosphereLook.FromPreset(AtmospherePresetKind.VenusianAcid), Seed);
        StormProfile titan = StormModel.Derive(LandingAtmosphereLook.FromPreset(AtmospherePresetKind.TitanMethane), Seed);
        StormProfile volcanic = StormModel.Derive(LandingAtmosphereLook.FromPreset(AtmospherePresetKind.Volcanic), Seed);
        StormProfile icy = StormModel.Derive(LandingAtmosphereLook.FromPreset(AtmospherePresetKind.Icy), Seed);

        Assert.Equal(StormKind.Thunderstorm, earth.Kind);
        Assert.Equal(StormKind.AcidStorm, venus.Kind);
        Assert.Equal(StormKind.MethaneStorm, titan.Kind);
        Assert.Equal(StormKind.AshStorm, volcanic.Kind);
        Assert.Equal(StormKind.None, icy.Kind);
        Assert.Equal(StormModel.ReferenceDensityMultiplier, earth.DensityMultiplier);
        Assert.Equal(StormModel.ReferenceBoltColor, earth.FlashColor);
        Assert.NotEqual(StormModel.ReferenceBoltColor, venus.FlashColor);

        // Гроза прежде всего на облачных водных мирах: при равной активности молний водная гроза
        // чаще кислотной и пылевой (потолок частоты задаёт химия облаков).
        Assert.True(earth.HasLightning);
        Assert.True(venus.HasLightning);
        LandingAtmosphereLook loudEarth = LandingAtmosphereLook.FromPreset(AtmospherePresetKind.Earthlike) with { Lightning01 = 0.5f };
        LandingAtmosphereLook loudVenus = LandingAtmosphereLook.FromPreset(AtmospherePresetKind.VenusianAcid) with { Lightning01 = 0.5f };
        Assert.True(StormModel.Derive(loudEarth, Seed).StrikeRatePerMinute > StormModel.Derive(loudVenus, Seed).StrikeRatePerMinute);
        Assert.InRange(earth.MeanStrikeIntervalSeconds, 8.0, 120.0);
        Assert.InRange(venus.MeanStrikeIntervalSeconds, 20.0, 240.0);

        LandingAtmosphereLook dust = LandingAtmosphereLook.FromPreset(AtmospherePresetKind.ThinMartian);
        StormProfile mars = StormModel.Derive(dust, Seed);
        if (mars.IsActive)
        {
            Assert.True(mars.Kind is StormKind.DustStorm or StormKind.Blizzard or StormKind.None);
            Assert.True(mars.StrikeRatePerMinute <= 0.30f + 1e-4f);
            Assert.True(mars.StrikeRatePerMinute < earth.StrikeRatePerMinute);
        }
    }

    [Fact]
    public void VacuumAndClearSky_HaveNoStormAndNoStrikes()
    {
        LandingAtmosphereLook vacuum = LandingAtmosphereLook.Generate(Seed, PlanetType.Rocky, LandingBiome.Rocky);
        Assert.False(vacuum.HasAtmosphere);
        StormProfile vacuumProfile = StormModel.Derive(vacuum, Seed);
        Assert.Equal(StormKind.None, vacuumProfile.Kind);
        Assert.False(vacuumProfile.IsActive);
        Assert.False(vacuumProfile.HasLightning);
        Assert.Equal(0.0f, vacuumProfile.StrikeRatePerMinute);
        Assert.Empty(LightningTimeline.Between(Seed, vacuumProfile, 0.0, 3600.0, 32));
        Assert.Null(LightningTimeline.Next(Seed, vacuumProfile, 0.0, 3600.0));
        Assert.Equal(StormProfile.None, vacuumProfile);
        Assert.Equal(StormProfile.None, vacuumProfile.Clamped());
        Assert.False(vacuumProfile.Clamped().IsActive);

        StormProfile clear = StormModel.Derive(ClearSky, Seed);
        Assert.False(clear.IsActive);
        Assert.Empty(LightningTimeline.Between(Seed, clear, 0.0, 3600.0, 32));
        var schedule = new StormSchedule(Seed, clear);
        Assert.Empty(schedule.Advance(1000.0));
        Assert.Equal(double.PositiveInfinity, schedule.NextStrikeTimeSeconds);

        // Малое покрытие неба (ясно с редкими облачками) — тоже без грозы, даже при «молниях 90 %».
        StormProfile thin = StormModel.Derive(ThinClouds, Seed);
        Assert.False(thin.IsActive);
        Assert.Empty(LightningTimeline.Between(Seed, thin, 0.0, 3600.0, 32));
    }

    [Fact]
    public void GeneratedWorlds_AreCompatibleWithBiomeAndNeverStormInVacuum()
    {
        int active = 0;
        foreach (PlanetType type in Enum.GetValues<PlanetType>())
        {
            LandingBiome biome = LandingVisualIdentity.BiomeFor(type);
            foreach (ulong planetSeed in new[] { Seed, 0x1234UL, 0xDEADBEEFUL })
            {
                LandingAtmosphereLook look = LandingAtmosphereLook.Generate(planetSeed, type, biome);
                StormProfile profile = StormModel.Derive(look, planetSeed);
                if (!look.HasAtmosphere || look.CloudKind == AtmosphereCloudType.None || look.CloudCoverage01 < StormProfile.MinCloudCoverage)
                {
                    Assert.False(profile.IsActive);
                    continue;
                }

                if (!profile.IsActive)
                {
                    continue;
                }

                active++;
                Assert.Equal(StormModel.KindFor(look.CloudKind), profile.Kind);
                Assert.Equal(look.CloudKind != AtmosphereCloudType.None, profile.IsActive);
                Assert.InRange(profile.CloudBaseMeters, 340.0f, 950.0f);
                Assert.InRange(profile.CloudLayerMeters, 160.0f, 620.0f);
                Assert.InRange(profile.ExtentMeters, 600.0f, 1600.0f);
                Assert.InRange(profile.Coverage01, StormProfile.MinCloudCoverage, 1.0f);
                Assert.InRange(profile.DangerRadiusMeters, 10.0f, 400.0f);
                Assert.Equal(profile, profile.Clamped());
            }
        }

        Assert.True(active > 0, "Ни одна сгенерированная планета не получила грозу.");
        Assert.Equal(StormKind.None, StormModel.KindFor(AtmosphereCloudType.None));
    }

    [Fact]
    public void Timeline_IsDeterministicAndRowsAreSerializableData()
    {
        StormProfile earth = StormModel.Derive(LandingAtmosphereLook.FromPreset(AtmospherePresetKind.Earthlike), Seed);
        IReadOnlyList<LightningStrike> first = LightningTimeline.Between(Seed, earth, 0.0, 600.0, 8);
        IReadOnlyList<LightningStrike> second = LightningTimeline.Between(Seed, earth, 0.0, 600.0, 8);
        Assert.Equal(first, second);
        Assert.NotEmpty(first);

        // Другой сид — другое расписание (время/позиции).
        IReadOnlyList<LightningStrike> otherSeed = LightningTimeline.Between(Seed + 1, earth, 0.0, 600.0, 8);
        Assert.NotEqual(first[0], otherSeed[0]);

        for (int i = 0; i < first.Count; i++)
        {
            LightningStrike strike = first[i];
            Assert.Equal(i, strike.Index);
            Assert.True(strike.TimeSeconds > 0.0);
            if (i > 0)
            {
                Assert.True(strike.TimeSeconds > first[i - 1].TimeSeconds);
            }

            Assert.True(strike.JitterSeed != 0UL);
            Assert.InRange(strike.Intensity01, 0.25, 1.0);
            Assert.InRange(strike.Danger01, 0.0, 1.0);
            Assert.InRange(strike.BranchCount, 0, 3);
            Assert.True(strike.BoltLengthMeters >= strike.CloudBaseMeters);
            Assert.Equal(strike.DistanceMeters, Math.Sqrt((strike.Position.X * strike.Position.X) + (strike.Position.Z * strike.Position.Z)), 6);
            Assert.True(strike.DistanceMeters <= earth.ExtentMeters + 1e-3f);
            Assert.Equal(strike.DistanceMeters / LightningTimeline.SoundSpeedMps, strike.ThunderDelaySeconds, 9);
            Assert.InRange(strike.AzimuthRad, -Math.PI - 1e-9, Math.PI + 1e-9);
            if (strike.Kind == LightningStrikeKind.CloudToGround)
            {
                Assert.True(strike.HitsGround);
                Assert.Equal(0.0, strike.Position.Y);
                Assert.Equal(Math.Clamp(1.0 - (strike.DistanceMeters / earth.DangerRadiusMeters), 0.0, 1.0), strike.Danger01, 9);
            }
            else
            {
                Assert.False(strike.HitsGround);
                Assert.Equal(0.0, strike.Danger01);
            }

            LightningStrike byIndex = LightningTimeline.StrikeAt(Seed, earth, strike.Index);
            Assert.Equal(strike, byIndex);
        }
    }

    [Fact]
    public void StrikeKindDistribution_MatchesGroundChance_AndNearHitsOccur()
    {
        StormProfile earth = StormModel.Derive(LandingAtmosphereLook.FromPreset(AtmospherePresetKind.Earthlike), Seed);
        var strikes = new List<LightningStrike>();
        for (int i = 0; i < 160; i++)
        {
            strikes.Add(LightningTimeline.StrikeAt(Seed, earth, i));
        }

        Assert.Equal(160, strikes.Count);
        int ground = strikes.Count(s => s.Kind == LightningStrikeKind.CloudToGround);
        int sheet = strikes.Count(s => s.Kind == LightningStrikeKind.Sheet);
        int cloud = strikes.Count(s => s.Kind == LightningStrikeKind.CloudToCloud);
        Assert.True(ground > 0);
        Assert.True(sheet + cloud > 0);
        double groundShare = ground / (double)strikes.Count;
        Assert.InRange(groundShare, earth.GroundStrikeChance01 - 0.18, earth.GroundStrikeChance01 + 0.18);

        // «Ударило рядом»: близкие удары к площадке случаются, но не каждый.
        Assert.Contains(strikes, s => s.IsNear(earth.DangerRadiusMeters) && s.Danger01 > 0.0);
        Assert.Contains(strikes, s => s.Danger01 < 0.2);

        // Средний интервал согласован с частотой профиля (в пределах множителя 0.8…1.35).
        double span = strikes[^1].TimeSeconds - strikes[0].TimeSeconds;
        double meanObserved = span / (strikes.Count - 1);
        Assert.InRange(meanObserved, earth.MeanStrikeIntervalSeconds * 0.8, earth.MeanStrikeIntervalSeconds * 1.35);
    }

    [Fact]
    public void Intervals_StayWithinClampedBounds_ForAllRates()
    {
        StormProfile earth = StormModel.Derive(LandingAtmosphereLook.FromPreset(AtmospherePresetKind.Earthlike), Seed);
        StormProfile max = earth with { Lightning01 = 1.0f, StrikeRatePerMinute = 6.0f };
        StormProfile min = earth with { Lightning01 = 0.2f, StrikeRatePerMinute = 0.05f };
        for (int i = 0; i < 64; i++)
        {
            double fast = LightningTimeline.IntervalSeconds(Seed, max, i);
            double slow = LightningTimeline.IntervalSeconds(Seed, min, i);
            Assert.InRange(fast, LightningTimeline.MinIntervalSeconds, LightningTimeline.MaxIntervalSeconds);
            Assert.InRange(slow, LightningTimeline.MinIntervalSeconds, LightningTimeline.MaxIntervalSeconds);
        }

        Assert.Equal(0.0, LightningTimeline.MeanIntervalSeconds(StormProfile.None));
        Assert.Equal(LightningTimeline.MaxIntervalSeconds, LightningTimeline.IntervalSeconds(Seed, StormProfile.None, 0));
        Assert.Empty(LightningTimeline.Between(Seed, StormProfile.None, -10.0, 100.0));
        Assert.Empty(LightningTimeline.Between(Seed, earth, 100.0, 100.0));
        Assert.Empty(LightningTimeline.Between(Seed, earth, 200.0, 100.0));
    }

    [Fact]
    public void Schedule_AdvanceMatchesPureTimeline_AndCapsJumps()
    {
        StormProfile volcanic = StormModel.Derive(LandingAtmosphereLook.FromPreset(AtmospherePresetKind.Volcanic), Seed);
        Assert.True(volcanic.HasLightning);
        IReadOnlyList<LightningStrike> pure = LightningTimeline.Between(Seed, volcanic, 0.0, 300.0, 32);
        Assert.NotEmpty(pure);

        var schedule = new StormSchedule(Seed, volcanic);
        var played = new List<LightningStrike>();
        for (double t = 0.0; t <= 300.0; t += 0.25)
        {
            played.AddRange(schedule.Advance(t, 4.0, 2));
        }

        // Всё, что случилось до 290 с, курсор отдаёт в том же порядке и с теми же данными.
        IReadOnlyList<LightningStrike> expected = LightningTimeline.Between(Seed, volcanic, 0.0, 290.0, 32);
        Assert.NotEmpty(expected);
        Assert.True(played.Count >= expected.Count);
        for (int i = 0; i < expected.Count; i++)
        {
            Assert.Equal(expected[i], played[i]);
        }

        Assert.Equal(played.Count, schedule.StrikeCount);
        Assert.True(schedule.NextStrikeTimeSeconds > schedule.LastTimeSeconds);

        // Большой скачок времени (пауза/загрузка) не выдаёт пачку ударов.
        var jump = new StormSchedule(Seed, volcanic);
        IReadOnlyList<LightningStrike> burst = jump.Advance(100000.0, 4.0, 2);
        Assert.True(burst.Count <= 2);
        Assert.All(burst, s => Assert.True(s.TimeSeconds >= 99996.0 && s.TimeSeconds <= 100000.0 + 1e-6));

        // Время назад (новая смена) — сброс без исключений и ударов.
        Assert.Empty(jump.Advance(1.0, 4.0, 2));
        Assert.Equal(1.0, jump.LastTimeSeconds);
        Assert.Empty(jump.Advance(1.0, double.NaN, 2));

        // Детерминизм курсора: две одинаковые последовательности дают одинаковые удары.
        var first = new StormSchedule(Seed, volatileWithEarth());
        var second = new StormSchedule(Seed, volatileWithEarth());
        List<LightningStrike> a = first.Advance(60.0, 60.0, 4).ToList();
        List<LightningStrike> b = second.Advance(60.0, 60.0, 4).ToList();
        Assert.Equal(a, b);
    }

    private static StormProfile volatileWithEarth()
        => StormModel.Derive(LandingAtmosphereLook.FromPreset(AtmospherePresetKind.Earthlike), Seed);

    [Fact]
    public void NearStrikeEvent_IsDataOnly_AndDrivesHudWarningWindow()
    {
        LightningStrike near = new()
        {
            Index = 7,
            TimeSeconds = 42.0,
            Kind = LightningStrikeKind.CloudToGround,
            Position = new StormPoint3(30.0, 0.0, -20.0),
            CloudBaseMeters = 500.0,
            DistanceMeters = 36.0555,
            AzimuthRad = 0.98,
            Intensity01 = 0.9,
            BranchCount = 2,
            BoltLengthMeters = 620.0,
            ThunderDelaySeconds = 0.105,
            Danger01 = 0.9,
            JitterSeed = 12345UL,
        };
        StormProfile profile = StormModel.Derive(LandingAtmosphereLook.FromPreset(AtmospherePresetKind.Earthlike), Seed);
        var fresh = new StormHudState(profile, 0.8f, near, 1.0);
        Assert.True(fresh.HasStorm);
        Assert.True(fresh.IsNearStrike);
        string warning = StormHud.NearWarning(fresh);
        Assert.Contains("УДАР РЯДОМ", warning);
        Assert.Contains("36 м", warning);
        Assert.Contains("гром через", warning);
        Assert.Equal(0.8f, fresh.Flash01);
        Assert.Equal(near, fresh.LastStrike);

        var stale = new StormHudState(profile, 0.0f, near, StormHudState.NearWarningSeconds + 0.5);
        Assert.False(stale.IsNearStrike);
        Assert.Equal(string.Empty, StormHud.NearWarning(stale));

        // Удар в облако (не в землю) не «рядом» и опасности не несёт.
        LightningStrike cloudOnly = near with { Kind = LightningStrikeKind.CloudToCloud, Danger01 = 0.0 };
        Assert.False(new StormHudState(profile, 0.3f, cloudOnly, 0.2).IsNearStrike);
        Assert.Equal(string.Empty, StormHud.NearWarning(new StormHudState(profile, 0.3f, cloudOnly, 0.2)));
        Assert.False(near.IsNear(10.0));
        Assert.True(near.IsNear(50.0));
        Assert.False((near with { Kind = LightningStrikeKind.Sheet }).IsNear(500.0));

        // Состояние без грозы: пустые строки, вспышка клампится, NaN-возраст не ломает.
        var none = new StormHudState(StormProfile.None, 5.0f, null, double.NaN);
        Assert.False(none.HasStorm);
        Assert.False(none.HasLightning);
        Assert.Equal(1.0f, none.Flash01);
        Assert.Equal(0.0, none.LastStrikeAgeSeconds);
        Assert.Equal(string.Empty, StormHud.StormLine(StormProfile.None));
        Assert.Equal(string.Empty, StormHud.NearWarning(none));
    }

    [Fact]
    public void HudLines_AreReadableAndCultureInvariant()
    {
        CultureInfo previous = CultureInfo.CurrentCulture;
        try
        {
            StormProfile venus = StormModel.Derive(LandingAtmosphereLook.FromPreset(AtmospherePresetKind.VenusianAcid), Seed);
            StormProfile earth = StormModel.Derive(LandingAtmosphereLook.FromPreset(AtmospherePresetKind.Earthlike), Seed);

            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            string de = StormHud.StormLine(venus) + " | " + StormHud.DangerLabel(venus);
            CultureInfo.CurrentCulture = new CultureInfo("ru-RU");
            string ru = StormHud.StormLine(venus) + " | " + StormHud.DangerLabel(venus);
            Assert.Equal(de, ru);

            string line = StormHud.StormLine(earth);
            Assert.Contains("ГРОЗА", line);
            Assert.Contains("молнии", line);
            Assert.Contains("удар раз в", line);
            Assert.Contains("к земле", line);
            Assert.Contains("с", line);
            Assert.DoesNotContain(",", line.Replace("·", string.Empty));
            Assert.Contains("ОПАСНО", StormHud.DangerLabel(earth));
            Assert.True(StormHud.IsDangerous(earth));
            Assert.False(StormHud.IsDangerous(StormProfile.None));
            Assert.Equal("ясно", StormHud.DangerLabel(StormProfile.None));
            Assert.Equal("ясно", StormHud.KindLabel(StormKind.None));
            Assert.Equal("кислотная буря", StormHud.KindLabel(StormKind.AcidStorm));

            // Гроза без разрядов (молнии ниже порога) честно пишет «разрядов нет».
            StormProfile quiet = earth with { Lightning01 = StormProfile.LightningThreshold * 0.5f, StrikeRatePerMinute = 0.0f };
            Assert.False(quiet.HasLightning);
            Assert.Contains("разрядов нет", StormHud.StormLine(quiet));
            Assert.False(StormHud.IsDangerous(quiet));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
            Thread.CurrentThread.CurrentCulture = previous;
        }
    }

    [Fact]
    public void QualityTiers_RespectLowSpecAndHighBudgets()
    {
        StormProfile none = StormProfile.None;
        Assert.InRange(none.SuggestedRaymarchSteps(true), StormProfile.MinLowSpecSteps, StormProfile.MaxLowSpecSteps);
        Assert.InRange(none.SuggestedRaymarchSteps(false), 12, StormProfile.MaxRaymarchSteps);
        Assert.Equal(0, none.SuggestedLightSteps(true));
        Assert.True(none.SuggestedLightSteps(false) is 4 or 6);
        Assert.Equal(2, none.SuggestedOctaves(true));
        Assert.InRange(none.SuggestedOctaves(false), 3, 4);

        StormProfile soft = StormProfile.None with { Intensity01 = 0.2f };
        StormProfile hard = StormProfile.None with { Intensity01 = 1.0f };
        for (int i = 1; i <= 20; i++)
        {
            StormProfile p = StormProfile.None with { Intensity01 = i / 20.0f };
            Assert.InRange(p.SuggestedRaymarchSteps(true), StormProfile.MinLowSpecSteps, StormProfile.MaxLowSpecSteps);
            Assert.InRange(p.SuggestedRaymarchSteps(false), 12, StormProfile.MaxRaymarchSteps);
        }

        Assert.True(soft.SuggestedRaymarchSteps(false) < hard.SuggestedRaymarchSteps(false));
        Assert.True(soft.SuggestedRaymarchSteps(true) <= hard.SuggestedRaymarchSteps(true));
        Assert.Equal(6, hard.SuggestedLightSteps(false));
        Assert.Equal(4, soft.SuggestedLightSteps(false));
        Assert.Equal(4, hard.SuggestedOctaves(false));
        Assert.Equal(3, soft.SuggestedOctaves(false));
    }

    [Fact]
    public void Profile_ClampedSoftensExternalValues()
    {
        StormProfile wild = StormModel.Derive(LandingAtmosphereLook.FromPreset(AtmospherePresetKind.Earthlike), Seed) with
        {
            Intensity01 = 7.0f,
            Lightning01 = -3.0f,
            Coverage01 = 1.5f,
            Density01 = 5.0f,
            DensityMultiplier = 100.0f,
            CloudBaseMeters = -50.0f,
            CloudLayerMeters = 5000.0f,
            ExtentMeters = 99999.0f,
            StrikeRatePerMinute = 99.0f,
            GroundStrikeChance01 = 2.0f,
            DangerRadiusMeters = 0.0f,
            WindX = 900.0f,
            WindZ = float.NegativeInfinity,
            CloudColor = new RgbColor(2.0f, -1.0f, 0.5f),
        };
        StormProfile clamped = wild.Clamped();
        Assert.InRange(clamped.Intensity01, 0.0f, 1.0f);
        Assert.Equal(0.0f, clamped.StrikeRatePerMinute);
        Assert.Equal(1.0f, clamped.Coverage01);
        Assert.Equal(1.0f, clamped.Density01);
        Assert.InRange(clamped.DensityMultiplier, 1.0f, 12.0f);
        Assert.InRange(clamped.CloudBaseMeters, 340.0f, 950.0f);
        Assert.InRange(clamped.CloudLayerMeters, 160.0f, 620.0f);
        Assert.InRange(clamped.ExtentMeters, 600.0f, 1600.0f);
        Assert.InRange(clamped.GroundStrikeChance01, 0.0f, 1.0f);
        Assert.InRange(clamped.DangerRadiusMeters, 10.0f, 400.0f);
        Assert.InRange(clamped.WindX, -160.0f, 160.0f);
        Assert.Equal(-160.0f, clamped.WindZ);
        Assert.InRange(clamped.CloudColor.R, 0.0f, 1.0f);
        Assert.Equal(0.0f, clamped.CloudColor.G);
        Assert.Equal(clamped, clamped.Clamped());

        // Неизвестный тип грозы — это «нет грозы».
        StormProfile badKind = wild with { Kind = (StormKind)99 };
        Assert.Equal(StormProfile.None, badKind.Clamped());
    }

    [Fact]
    public void SaveState_JsonRoundTrip_IsExactAndIdempotent()
    {
        foreach (AtmospherePresetKind preset in new[]
                 {
                     AtmospherePresetKind.Earthlike, AtmospherePresetKind.VenusianAcid, AtmospherePresetKind.Volcanic,
                     AtmospherePresetKind.TitanMethane, AtmospherePresetKind.Icy,
                 })
        {
            StormProfile profile = StormModel.Derive(LandingAtmosphereLook.FromPreset(preset), Seed);
            StormSaveState state = StormSaveState.FromProfile(profile);
            string json = state.ToJson();
            Assert.DoesNotContain("\n", json);
            Assert.Contains("\"schemaVersion\":1", json);
            Assert.Contains("\"kind\":", json);

            StormSaveState parsed = StormSaveState.FromJson(json);
            Assert.Equal(json, parsed.ToJson());
            Assert.Equal(profile, parsed.ToProfile());
            Assert.Equal(state.Kind, parsed.Kind);
            Assert.Equal(state.FlashColor.B, parsed.FlashColor.B);
            Assert.True(StormSaveState.TryFromJson(json, out StormSaveState? state2, out StormException? error));
            Assert.Null(error);
            Assert.NotNull(state2);
            Assert.Equal(json, state2!.ToJson());
        }

        // Культура не влияет на JSON (инвариантная точка в JSON и одинаковые байты).
        CultureInfo previous = CultureInfo.CurrentCulture;
        try
        {
            StormProfile earth = StormModel.Derive(LandingAtmosphereLook.FromPreset(AtmospherePresetKind.Earthlike), Seed);
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            string de = StormSaveState.FromProfile(earth).ToJson();
            CultureInfo.CurrentCulture = new CultureInfo("ru-RU");
            string ru = StormSaveState.FromProfile(earth).ToJson();
            Assert.Equal(de, ru);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
            Thread.CurrentThread.CurrentCulture = previous;
        }
    }

    [Fact]
    public void SaveState_RejectsCorruptDataAndClampsSoftly()
    {
        StormProfile earth = StormModel.Derive(LandingAtmosphereLook.FromPreset(AtmospherePresetKind.Earthlike), Seed);
        string valid = StormSaveState.FromProfile(earth).ToJson();

        Assert.Equal(StormErrorCode.EmptyJson, Assert.Throws<StormException>(() => StormSaveState.FromJson(string.Empty)).Code);
        Assert.Equal(StormErrorCode.EmptyJson, Assert.Throws<StormException>(() => StormSaveState.FromJson("   ")).Code);
        Assert.Equal(StormErrorCode.CorruptedJson, Assert.Throws<StormException>(() => StormSaveState.FromJson("{not json")).Code);
        Assert.Equal(StormErrorCode.CorruptedJson, Assert.Throws<StormException>(() => StormSaveState.FromJson("null")).Code);
        Assert.Equal(StormErrorCode.CorruptedJson, Assert.Throws<StormException>(() => StormSaveState.FromJson("{}")).Code);
        Assert.Equal(StormErrorCode.UnsupportedVersion, Assert.Throws<StormException>(() => StormSaveState.FromJson(valid.Replace("\"schemaVersion\":1", "\"schemaVersion\":2"))).Code);
        Assert.Equal(StormErrorCode.UnknownKind, Assert.Throws<StormException>(() => StormSaveState.FromJson(ReplaceNumber(valid, "kind", 42))).Code);
        Assert.Equal(StormErrorCode.InvalidNumericValue, Assert.Throws<StormException>(() => StormSaveState.FromJson(ReplaceNumber(valid, "intensity01", 1.5))).Code);
        Assert.Equal(StormErrorCode.InvalidNumericValue, Assert.Throws<StormException>(() => StormSaveState.FromJson(ReplaceNumber(valid, "lightning01", -0.1))).Code);
        Assert.Equal(StormErrorCode.InvalidNumericValue, Assert.Throws<StormException>(() => StormSaveState.FromJson(ReplaceNumber(valid, "densityMultiplier", 50.0))).Code);
        Assert.Equal(StormErrorCode.InvalidNumericValue, Assert.Throws<StormException>(() => StormSaveState.FromJson(ReplaceNumber(valid, "cloudBaseMeters", 10.0))).Code);
        Assert.Equal(StormErrorCode.InvalidNumericValue, Assert.Throws<StormException>(() => StormSaveState.FromJson(ReplaceNumber(valid, "strikeRatePerMinute", 99.0))).Code);
        Assert.Equal(StormErrorCode.InvalidNumericValue, Assert.Throws<StormException>(() => StormSaveState.FromJson(ReplaceNumber(valid, "cloudLayerMeters", 9000.0))).Code);
        Assert.Equal(StormErrorCode.InvalidNumericValue, Assert.Throws<StormException>(() => StormSaveState.FromJson(valid.Replace("\"b\":1}", "\"b\":1.5}"))).Code);
        Assert.Equal(StormErrorCode.CorruptedJson, Assert.Throws<StormException>(() => StormSaveState.FromJson(valid.Replace("\"cloudColor\":{", "\"cloudColor\":null,\"oldColor\":{"))).Code);

        Assert.False(StormSaveState.TryFromJson(null, out StormSaveState? state, out StormException? error));
        Assert.Null(state);
        Assert.NotNull(error);
        Assert.Equal(StormErrorCode.EmptyJson, error!.Code);
        Assert.False(StormSaveState.TryFromJson(ReplaceNumber(valid, "kind", 42), out _, out StormException? kindError));
        Assert.Equal(StormErrorCode.UnknownKind, kindError!.Code);
        Assert.Equal("kind", kindError.Field);

        // Мягкие клампы внешних данных: вне диапазонов — прижимается, а не падает.
        var wild = new StormSaveState
        {
            Kind = (StormKind)77,
            Intensity01 = 4.0,
            Lightning01 = 0.05,
            Coverage01 = 2.0,
            Density01 = -1.0,
            DensityMultiplier = 99.0,
            CloudBaseMeters = 5000.0,
            CloudLayerMeters = 10.0,
            ExtentMeters = 10.0,
            CloudColor = new StormColorSave { R = 2.0, G = -1.0, B = 0.4 },
            ShadowColor = new StormColorSave { R = 0.1, G = 0.2, B = 0.3 },
            FlashColor = new StormColorSave { R = 0.5, G = double.NaN, B = 1.0 },
            StrikeRatePerMinute = 4.0,
            GroundStrikeChance01 = 5.0,
            DangerRadiusMeters = -20.0,
            WindX = 999.0,
            WindZ = double.PositiveInfinity,
        };
        StormSaveState clamped = wild.Clamped();
        Assert.Equal(StormKind.None, clamped.Kind);
        Assert.Equal(1.0, clamped.Intensity01);
        Assert.Equal(0.05, clamped.Lightning01);
        Assert.Equal(1.0, clamped.Coverage01);
        Assert.Equal(0.0, clamped.Density01);
        Assert.Equal(12.0, clamped.DensityMultiplier);
        Assert.Equal(950.0, clamped.CloudBaseMeters);
        Assert.Equal(160.0, clamped.CloudLayerMeters);
        Assert.Equal(600.0, clamped.ExtentMeters);
        Assert.Equal(1.0, clamped.CloudColor.R);
        Assert.Equal(0.0, clamped.CloudColor.G);
        Assert.Equal(0.4, clamped.CloudColor.B);
        Assert.Equal(0.0, clamped.FlashColor.G);
        Assert.Equal(0.0, clamped.StrikeRatePerMinute);
        Assert.Equal(1.0, clamped.GroundStrikeChance01);
        Assert.Equal(10.0, clamped.DangerRadiusMeters);
        Assert.Equal(160.0, clamped.WindX);
        Assert.Equal(0.0, clamped.WindZ);
        Assert.Equal(StormProfile.None, clamped.ToProfile());
        Assert.Equal(clamped.ToJson(), StormSaveState.FromJson(clamped.ToJson()).ToJson());
    }

    [Fact]
    public void ThunderSynth_IsDeterministicFiniteAndRespectsLowSpec()
    {
        PcmBuffer nearA = StormThunder.Render(0, near01: 1.0f, intensity01: 0.9f);
        PcmBuffer nearB = StormThunder.Render(0, near01: 1.0f, intensity01: 0.9f);
        PcmBuffer far = StormThunder.Render(0, near01: 0.0f, intensity01: 0.6f);
        PcmBuffer otherVariant = StormThunder.Render(1, near01: 1.0f, intensity01: 0.9f);
        PcmBuffer low = StormThunder.Render(0, near01: 1.0f, intensity01: 0.9f, lowSpec: true);

        Assert.Equal(StormThunder.SampleRate, nearA.SampleRate);
        Assert.False(nearA.IsStereo);
        Assert.True(nearA.Frames > StormThunder.SampleRate);
        Assert.Equal(nearA.Frames, nearB.Frames);
        Assert.All(nearA.Left, v => Assert.True(float.IsFinite(v)));
        Assert.True(nearA.Peak() > 0.1f);
        Assert.True(nearA.Rms() > 0.002f);
        Assert.Equal(nearA.Peak(), nearB.Peak());
        for (int i = 0; i < nearA.Frames; i += 97)
        {
            Assert.Equal(nearA.Left[i], nearB.Left[i]);
        }

        // Далёкий раскат длиннее и тише близкого; другой вариант — другой сигнал; LowSpec короче.
        Assert.True(far.Frames > nearA.Frames);
        Assert.True(far.Peak() < nearA.Peak());
        Assert.True(otherVariant.Frames > 0);
        bool differs = false;
        int compare = Math.Min(nearA.Frames, otherVariant.Frames);
        for (int i = 0; i < compare; i += 31)
        {
            if (Math.Abs(nearA.Left[i] - otherVariant.Left[i]) > 1e-4f)
            {
                differs = true;
                break;
            }
        }

        Assert.True(differs);
        Assert.True(low.Frames < far.Frames);
        Assert.All(low.Left, v => Assert.True(float.IsFinite(v)));
        Assert.True(low.Peak() <= 0.98f);
        Assert.True(nearA.Peak() <= 0.98f);
        Assert.True(nearA.DcOffset() is > -0.05f and < 0.05f);
    }

    [Fact]
    public void StormCore_UsesNoForbiddenApisOrSimulationState()
    {
        string root = FindRepositoryRoot();
        string directory = Path.Combine(root, "src", "Core", "Atmosphere", "Storms");
        string[] files = Directory.GetFiles(directory, "*.cs");
        Assert.True(files.Length >= 4, $"Файлов в Storms: {files.Length}");
        string[] forbidden =
        {
            "DateTime", "System.Random", "new Random", "Guid", "GetHashCode", "Godot", "Console.WriteLine",
            "HttpClient", "Environment.GetEnvironmentVariable", "Thread.Sleep", "Task.Run", "SimulationSnapshot",
            "WorldSimulation",
        };
        foreach (string file in files)
        {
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

        // Профиль и удар — значимые типы без ссылок на снимок/движок.
        Assert.True(typeof(StormProfile).IsValueType);
        Assert.True(typeof(LightningStrike).IsValueType);
        Assert.True(typeof(StormHudState).IsValueType);
        foreach (var property in typeof(LightningStrike).GetProperties())
        {
            string? ns = property.PropertyType.Namespace;
            Assert.DoesNotContain("Simulation", ns ?? string.Empty);
            Assert.DoesNotContain("Godot", ns ?? string.Empty);
        }
    }

    private static string ReplaceNumber(string json, string property, double value)
    {
        int index = json.IndexOf($"\"{property}\":", StringComparison.Ordinal);
        Assert.True(index >= 0, $"В JSON нет поля {property}");
        int start = index + property.Length + 3;
        int end = start;
        while (end < json.Length && json[end] is not (',' or '}'))
        {
            end++;
        }

        return json[..start] + value.ToString("0.###", CultureInfo.InvariantCulture) + json[end..];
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