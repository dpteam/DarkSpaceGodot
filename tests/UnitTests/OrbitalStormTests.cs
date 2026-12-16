using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using DarkSpace.Core.Atmosphere;
using DarkSpace.Core.Atmosphere.Storms;
using DarkSpace.Core.Data;
using DarkSpace.Core.Seamless;
using DarkSpace.Core.UI;
using Xunit;

namespace DarkSpace.UnitTests;

public class OrbitalStormTests
{
    private static readonly OrbitalStormQuality High = OrbitalStormQuality.From(2, 2, lowSpec: false, powerSaving: false);

    private static AtmosphereEnvironment Preset(AtmospherePresetKind kind)
        => AtmosphereCompositionAnalyzer.AnalyzePreset(kind);

    [Fact]
    public void Derive_IsDeterministic_BySeed()
    {
        AtmosphereEnvironment earth = Preset(AtmospherePresetKind.Earthlike);
        OrbitalStormProfile a = OrbitalStormModel.Derive(4242UL, earth);
        OrbitalStormProfile b = OrbitalStormModel.Derive(4242UL, earth);

        Assert.Equal(a.Seed, b.Seed);
        Assert.Equal(a.Kind, b.Kind);
        Assert.Equal(a.CloudStyle, b.CloudStyle);
        Assert.Equal(a.FlashesPerMinute, b.FlashesPerMinute);
        Assert.Equal(a.NaturalBoltCount, b.NaturalBoltCount);
        Assert.Equal(a.Cells.Count, b.Cells.Count);
        for (int i = 0; i < a.Cells.Count; i++)
        {
            Assert.Equal(a.Cells[i], b.Cells[i]);
        }

        // Профиль из окружения совпадает с профилем из облаков+погоды (нет скрытого состояния).
        OrbitalStormProfile c = OrbitalStormModel.Derive(4242UL, earth.Clouds, earth.Weather);
        Assert.Equal(a.Seed, c.Seed);
        Assert.Equal(a.FlashesPerMinute, c.FlashesPerMinute);
        Assert.Equal(a.CloudColor, c.CloudColor);

        // Другой сид — другой рисунок ячеек/расписания (проверяем хотя бы один из них).
        OrbitalStormProfile d = OrbitalStormModel.Derive(4243UL, earth);
        bool differs = d.Seed != a.Seed || d.Cells.Count != a.Cells.Count;
        for (int i = 0; !differs && i < Math.Min(a.Cells.Count, d.Cells.Count); i++)
        {
            differs = a.Cells[i] != d.Cells[i];
        }

        Assert.True(differs, "Профиль не зависит от сида.");
    }

    [Fact]
    public void VacuumAirlessAndClearWorlds_HaveNoCloudsOrLightning()
    {
        OrbitalStormProfile airless = OrbitalStormModel.Derive(1UL, Preset(AtmospherePresetKind.Airless));
        Assert.False(airless.HasClouds);
        Assert.False(airless.HasLightning);
        Assert.Equal(0.0, airless.FlashesPerMinute);
        Assert.False(airless.IsActive);
        Assert.Equal(OrbitalLightningFrame.None, OrbitalStormModel.SampleLightning(airless, 12.34, High));

        // Мир без облачного слоя (пустой профиль) — ноль вспышек за длинный интервал.
        for (int i = 0; i < 6000; i++)
        {
            OrbitalLightningFrame frame = OrbitalStormModel.SampleLightning(airless, i * 0.1, High);
            Assert.Equal(0, frame.BoltCount);
            Assert.Equal(0.0, frame.Sheet01);
        }

        // Облачный, но ясный мир: профиль без молний не даёт вспышек, даже если запросить SampleLightning.
        var clear = new OrbitalStormProfile
        {
            Seed = 77UL,
            Kind = OrbitalStormKind.Dust,
            CloudKind = AtmosphereCloudType.Dust,
            CloudCoverage01 = 0.6,
            CloudOpacity01 = 0.4,
            Storm01 = 0.3,
            Dust01 = 0.7,
            FlashesPerMinute = 0.0,
            NaturalBoltCount = 0,
        };
        Assert.False(clear.HasLightning);
        Assert.True(clear.IsActive);
        Assert.Equal(0, OrbitalStormModel.SampleLightning(clear, 3.3, High).BoltCount);
        Assert.Equal(0.0, OrbitalStormModel.SampleSheetGlow(clear, High, 3.3));
    }

    [Fact]
    public void Lightning_OnlyForConvectiveCloudChemistry()
    {
        foreach (AtmospherePresetKind kind in Enum.GetValues<AtmospherePresetKind>())
        {
            if (kind == AtmospherePresetKind.Custom)
            {
                continue;
            }

            OrbitalStormProfile profile = OrbitalStormModel.Derive(5UL, Preset(kind));
            if (!profile.HasClouds)
            {
                Assert.Equal(0.0, profile.FlashesPerMinute);
                continue;
            }

            bool convective = profile.Kind is OrbitalStormKind.Electric or OrbitalStormKind.Acid
                or OrbitalStormKind.Methane or OrbitalStormKind.Ammonia;
            if (!convective)
            {
                Assert.Equal(0.0, profile.FlashesPerMinute);
                Assert.False(profile.HasLightning);
            }
            else if (profile.Lightning01 <= 0.0)
            {
                Assert.Equal(0.0, profile.FlashesPerMinute);
            }
            else
            {
                Assert.True(profile.FlashesPerMinute > 0.0);
                Assert.InRange(profile.FlashesPerMinute, 1.0, OrbitalStormProfile.MaxFlashesPerMinute);
            }
        }

        // Пылевые/пепельные/дымка не дают молний (проверка таблицы типов).
        Assert.False(OrbitalStormModel.KindFor(AtmosphereCloudType.Dust) is OrbitalStormKind.Electric or OrbitalStormKind.Acid);
        Assert.Equal(OrbitalStormKind.Dust, OrbitalStormModel.KindFor(AtmosphereCloudType.Dust));
        Assert.Equal(OrbitalStormKind.Ash, OrbitalStormModel.KindFor(AtmosphereCloudType.VolcanicAsh));
        Assert.Equal(OrbitalStormKind.Haze, OrbitalStormModel.KindFor(AtmosphereCloudType.PhotochemicalHaze));
        Assert.Equal(OrbitalStormKind.None, OrbitalStormModel.KindFor(AtmosphereCloudType.None));
    }

    [Fact]
    public void CloudChemistry_MapsToStyleAndColors()
    {
        Assert.Equal(0, OrbitalStormModel.CloudStyleFor(AtmosphereCloudType.Water));
        Assert.Equal(1, OrbitalStormModel.CloudStyleFor(AtmosphereCloudType.SulfuricAcid));
        Assert.Equal(2, OrbitalStormModel.CloudStyleFor(AtmosphereCloudType.Methane));
        Assert.Equal(3, OrbitalStormModel.CloudStyleFor(AtmosphereCloudType.Ammonia));
        Assert.Equal(4, OrbitalStormModel.CloudStyleFor(AtmosphereCloudType.Dust));
        Assert.Equal(5, OrbitalStormModel.CloudStyleFor(AtmosphereCloudType.VolcanicAsh));

        // Кислотные облака Венеры — жёлто-белые, водные — белые, пыль — охристая.
        OrbitalStormProfile venus = OrbitalStormModel.Derive(3UL, Preset(AtmospherePresetKind.VenusianAcid));
        Assert.Equal(OrbitalStormKind.Acid, venus.Kind);
        Assert.Equal(1, venus.CloudStyle);
        Assert.True(venus.CloudColor.R >= 0.9 && venus.CloudColor.B < venus.CloudColor.R, "Кислотные облака не жёлто-белые.");
        Assert.True(venus.CloudColor.Luminance > venus.CloudBaseColor.Luminance);

        OrbitalStormProfile earth = OrbitalStormModel.Derive(3UL, Preset(AtmospherePresetKind.Earthlike));
        Assert.Equal(OrbitalStormKind.Electric, earth.Kind);
        Assert.Equal(0, earth.CloudStyle);
        Assert.True(earth.CloudColor.B >= 0.9 && earth.CloudColor.G >= 0.9);

        OrbitalStormProfile dust = OrbitalStormModel.Derive(3UL, Preset(AtmospherePresetKind.ThinMartian));
        Assert.Equal(OrbitalStormKind.Dust, dust.Kind);
        Assert.Equal(4, dust.CloudStyle);
        Assert.True(dust.CloudColor.R > dust.CloudColor.B, "Пыль не охристая.");

        OrbitalStormProfile giant = OrbitalStormModel.Derive(3UL, Preset(AtmospherePresetKind.GasGiant));
        Assert.Equal(OrbitalStormKind.Ammonia, giant.Kind);
        Assert.Equal(3, giant.CloudStyle);

        // Цвет разряда голубой у водных гроз, тёплый у пепла.
        Assert.True(OrbitalStormModel.BoltColorFor(OrbitalStormKind.Electric).B > OrbitalStormModel.BoltColorFor(OrbitalStormKind.Electric).R);
        Assert.True(OrbitalStormModel.BoltColorFor(OrbitalStormKind.Ash).R > OrbitalStormModel.BoltColorFor(OrbitalStormKind.Ash).B);
    }

    [Fact]
    public void Frequency_IsRare_AndGrowsWithLightningAndCoverage()
    {
        OrbitalStormProfile calm = OrbitalStormModel.Derive(11UL, Preset(AtmospherePresetKind.Earthlike));
        OrbitalStormProfile stormy = OrbitalStormModel.Derive(11UL, Preset(AtmospherePresetKind.GasGiant));

        // Пресет Земли — редкие грозы (не чаще ~1 вспышки в несколько секунд).
        Assert.InRange(calm.FlashesPerMinute, 0.5, 20.0);
        Assert.True(stormy.FlashesPerMinute > calm.FlashesPerMinute, "Буря газового гиганта не чаще земной грозы.");
        Assert.True(stormy.FlashesPerMinute <= OrbitalStormProfile.MaxFlashesPerMinute);

        // Меньше облачности — меньше молний: один и тот же состав, но искусственно урезанное покрытие.
        var denseClouds = new AtmosphereCloudProfile
        {
            Primary = new AtmosphereCloudLayer(
                AtmosphereCloudType.Water,
                AtmosphereCloudModel.BaseColor(AtmosphereCloudType.Water),
                0.8,
                0.8,
                1.0,
                8.0,
                10.0),
        };
        denseClouds = denseClouds with { Layers = new[] { denseClouds.Primary! } };
        var sparseClouds = denseClouds with
        {
            Primary = denseClouds.Primary! with { Coverage01 = 0.2 },
            Layers = new[] { denseClouds.Primary! with { Coverage01 = 0.2 } },
        };
        var weather = new AtmosphereWeather
        {
            LightningActivity01 = 0.5,
            StormIntensity01 = 0.6,
            CloudCoverage01 = 0.8,
        };
        OrbitalStormProfile dense = OrbitalStormModel.Derive(9UL, denseClouds, weather);
        OrbitalStormProfile sparse = OrbitalStormModel.Derive(9UL, sparseClouds, weather);
        Assert.True(dense.FlashesPerMinute > 0.0);
        Assert.True(dense.HasLightning);
        Assert.True(sparse.HasClouds);
        Assert.True(dense.Risk01 > sparse.Risk01 || dense.Storm01 == sparse.Storm01);

        // Грозы нет, если покрытие/непрозрачность ниже порога.
        var thinClouds = denseClouds with
        {
            Primary = denseClouds.Primary! with { Coverage01 = 0.05, Density01 = 0.1 },
            Layers = new[] { denseClouds.Primary! with { Coverage01 = 0.05, Density01 = 0.1 } },
        };
        OrbitalStormProfile thin = OrbitalStormModel.Derive(9UL, thinClouds, weather);
        Assert.False(thin.HasClouds);
        Assert.Equal(0.0, thin.FlashesPerMinute);
    }

    [Fact]
    public void Schedule_IsDeterministic_AndIndependentOfCallOrder()
    {
        OrbitalStormProfile profile = OrbitalStormModel.Derive(21UL, Preset(AtmospherePresetKind.GasGiant));
        double[] times = { 0.0, 0.35, 1.0, 2.7, 5.15, 13.9, 33.3, 120.4 };

        var first = new OrbitalLightningFrame[times.Length];
        for (int i = 0; i < times.Length; i++)
        {
            first[i] = OrbitalStormModel.SampleLightning(profile, times[i], High);
        }

        // Повторный проход в обратном порядке и «прыжки» по времени дают те же кадры.
        for (int i = times.Length - 1; i >= 0; i--)
        {
            OrbitalLightningFrame again = OrbitalStormModel.SampleLightning(profile, times[i], High);
            Assert.Equal(first[i], again);
        }

        // Отрицательное и нефинитное время не бросают и дают тот же нулевой кадр.
        Assert.Equal(OrbitalStormModel.SampleLightning(profile, 0.0, High), OrbitalStormModel.SampleLightning(profile, -5.0, High));
        Assert.Equal(0, OrbitalStormModel.SampleLightning(profile, double.NaN, High).BoltCount);
    }

    [Fact]
    public void Schedule_ProducesRareShortFlashes_NotConstantLight()
    {
        // Землеподобный пресет: ~7 вспышек/мин; считаем вспышки по фронтам за 600 с.
        OrbitalStormProfile earth = OrbitalStormModel.Derive(31UL, Preset(AtmospherePresetKind.Earthlike));
        int flashes = CountFlashes(earth, High, seconds: 600.0, hz: 60.0);
        double expected = earth.FlashesPerMinute * 10.0;
        Assert.InRange(flashes, expected * 0.5, expected * 1.8);

        // Вспышка короткая: в кадре с разрядом яркость > 0, а через 0.5 с после пика — снова ноль.
        OrbitalLightningFrame? peakFrame = null;
        double peakTime = 0.0;
        for (int i = 0; i < 6000 && peakFrame is null; i++)
        {
            double t = i / 60.0;
            OrbitalLightningFrame frame = OrbitalStormModel.SampleLightning(earth, t, High);
            if (frame.HasBolt)
            {
                peakFrame = frame;
                peakTime = t;
            }
        }

        Assert.NotNull(peakFrame);
        Assert.InRange(peakFrame!.Value.PeakIntensity01, 0.02, 1.0);
        Assert.Equal(0, OrbitalStormModel.SampleLightning(earth, peakTime + 0.8, High).BoltCount);
        Assert.True(peakTime < 30.0, "Первая вспышка земной грозы не появилась за 30 с.");
    }

    [Fact]
    public void Bolts_StayInsideStormCells_AndAreBounded()
    {
        OrbitalStormProfile giant = OrbitalStormModel.Derive(55UL, Preset(AtmospherePresetKind.GasGiant));
        Assert.InRange(giant.Cells.Count, 1, OrbitalStormModel.MaxCells);
        foreach (OrbitalStormCell cell in giant.Cells)
        {
            Assert.InRange(cell.LatitudeDeg, -90.0, 90.0);
            Assert.InRange(cell.LongitudeDeg, -180.0, 180.0);
            Assert.InRange(cell.RadiusDeg, 4.0, 40.0);
            Assert.InRange(cell.Strength01, 0.0, 1.0);
            Assert.True(cell.SpinSign is -1.0 or 1.0);
        }

        int checkedBolts = 0;
        for (int i = 0; i < 4000; i++)
        {
            OrbitalLightningFrame frame = OrbitalStormModel.SampleLightning(giant, i * 0.05, High);
            for (int b = 0; b < frame.BoltCount; b++)
            {
                OrbitalLightningBolt bolt = frame.BoltAt(b);
                Assert.InRange(bolt.LatitudeDeg, -85.0, 85.0);
                Assert.InRange(bolt.LongitudeDeg, -180.0, 180.0);
                Assert.InRange(bolt.Intensity01, 0.0, 1.0);
                Assert.InRange(bolt.Seed01, 0.0, 1.0);
                Assert.True(IsNearAnyCell(bolt, giant.Cells), "Разряд вне ячеек бури.");
                checkedBolts++;
            }
        }

        Assert.True(checkedBolts > 100, $"Слишком мало разрядов для проверки: {checkedBolts}");
    }

    [Fact]
    public void Quality_OffGivesNothing_LowIsSingleAndRare_HighShowsSeries()
    {
        OrbitalStormProfile giant = OrbitalStormModel.Derive(88UL, Preset(AtmospherePresetKind.GasGiant));
        OrbitalStormQuality off = OrbitalStormQuality.OffMode;
        OrbitalStormQuality low = OrbitalStormQuality.From(0, 0, lowSpec: true, powerSaving: false);
        OrbitalStormQuality ultra = OrbitalStormQuality.From(3, 3, lowSpec: false, powerSaving: false);

        Assert.False(off.Enabled);
        Assert.Equal(OrbitalLightningFrame.None, OrbitalStormModel.SampleLightning(giant, 5.0, off));
        Assert.Equal(0.0, OrbitalStormModel.SampleSheetGlow(giant, off, 5.0));

        Assert.True(low.Enabled);
        Assert.Equal(1, low.MaxBolts);
        Assert.Equal(1, low.CloudLayers);
        Assert.Equal(2, low.CloudOctaves);
        Assert.False(low.CloudShadows);
        Assert.Equal(0, low.GlowQuality);
        Assert.False(low.SheetGlow);
        Assert.True(low.MaxFlashesPerMinute <= 5.0, "LowSpec-гроза должна быть редкой.");

        int maxBoltsLow = 0;
        int maxBoltsHigh = 0;
        for (int i = 0; i < 6000; i++)
        {
            double t = i * 0.05;
            maxBoltsLow = Math.Max(maxBoltsLow, OrbitalStormModel.SampleLightning(giant, t, low).BoltCount);
            maxBoltsHigh = Math.Max(maxBoltsHigh, OrbitalStormModel.SampleLightning(giant, t, ultra).BoltCount);
        }

        Assert.Equal(1, maxBoltsLow);
        Assert.True(maxBoltsHigh >= 2, "High/DPT не показал серию из 2–3 разрядов.");
        Assert.True(maxBoltsHigh <= OrbitalStormModel.MaxBoltsPerFrame);

        int flashesLow = CountFlashes(giant, low, seconds: 300.0, hz: 60.0);
        int flashesUltra = CountFlashes(giant, ultra, seconds: 300.0, hz: 60.0);
        Assert.True(flashesUltra > flashesLow * 2, $"High ({flashesUltra}) не чаще Low ({flashesLow}).");
    }

    [Fact]
    public void Quality_Tiers_AreMonotonic_AndRespectPowerSavingAndLowSpec()
    {
        OrbitalStormQuality[] tiers =
        {
            OrbitalStormQuality.From(0, 0, false, false),
            OrbitalStormQuality.From(1, 1, false, false),
            OrbitalStormQuality.From(2, 2, false, false),
            OrbitalStormQuality.From(3, 3, false, false),
        };

        for (int i = 1; i < tiers.Length; i++)
        {
            Assert.True(tiers[i].Tier > tiers[i - 1].Tier);
            Assert.True(tiers[i].CloudOctaves >= tiers[i - 1].CloudOctaves);
            Assert.True(tiers[i].CloudLayers >= tiers[i - 1].CloudLayers);
            Assert.True(tiers[i].MaxBolts >= tiers[i - 1].MaxBolts);
            Assert.True(tiers[i].MaxFlashesPerMinute >= tiers[i - 1].MaxFlashesPerMinute);
            Assert.True(tiers[i].GlowQuality >= tiers[i - 1].GlowQuality);
            if (tiers[i - 1].CloudShadows)
            {
                Assert.True(tiers[i].CloudShadows);
            }
        }

        Assert.False(tiers[0].CloudShadows);
        Assert.False(tiers[1].CloudShadows);
        Assert.True(tiers[2].CloudShadows);
        Assert.True(tiers[3].CloudShadows);
        Assert.True(tiers[2].ShadowStrength > 0.0);
        Assert.Equal(3, tiers[3].CloudLayers);

        // LowSpec всегда даёт Low-тир, даже при максимальных ползунках.
        OrbitalStormQuality lowSpec = OrbitalStormQuality.From(3, 3, lowSpec: true, powerSaving: false);
        Assert.Equal(OrbitalStormTier.Low, lowSpec.Tier);
        Assert.Equal(1, lowSpec.CloudLayers);
        Assert.Equal(1, lowSpec.MaxBolts);
        Assert.False(lowSpec.CloudShadows);
        Assert.True(lowSpec.MaxFlashesPerMinute <= tiers[0].MaxFlashesPerMinute);

        // Энергосбережение снижает нагрузку того же тира.
        foreach (int atmosphere in new[] { 0, 1, 2, 3 })
        {
            OrbitalStormQuality normal = OrbitalStormQuality.From(atmosphere, 2, false, false);
            OrbitalStormQuality saving = OrbitalStormQuality.From(atmosphere, 2, false, true);
            Assert.True(saving.MaxFlashesPerMinute <= normal.MaxFlashesPerMinute);
            Assert.True(saving.CloudLayers <= normal.CloudLayers);
            Assert.False(saving.CloudShadows);
            Assert.True(saving.GlowQuality <= normal.GlowQuality);
            Assert.Equal(normal.CloudOctaves, saving.CloudOctaves);
        }

        // Битые значения зажимаются, а не бросают.
        OrbitalStormQuality broken = OrbitalStormQuality.From(-5, 99, false, false);
        Assert.InRange(broken.CloudOctaves, OrbitalStormQuality.MinCloudOctaves, OrbitalStormQuality.MaxCloudOctaves);
        Assert.InRange(broken.MaxBolts, 0, OrbitalStormQuality.MaxBoltsPerFrame);
    }

    [Fact]
    public void Quality_FromRenderPlan_MatchesTierTables()
    {
        SeamlessRenderSettings high = QualityRenderPlan.FromPreset(WorldQualityPreset.HighSchool, lowSpec: false);
        SeamlessRenderSettings ultra = QualityRenderPlan.FromPreset(WorldQualityPreset.DptQuantumPc2, lowSpec: false);
        SeamlessRenderSettings potato = QualityRenderPlan.FromPreset(WorldQualityPreset.PotatoPc, lowSpec: true);

        OrbitalStormQuality fromHigh = OrbitalStormQuality.From(high);
        OrbitalStormQuality fromUltra = OrbitalStormQuality.From(ultra);
        OrbitalStormQuality fromPotato = OrbitalStormQuality.From(potato);

        Assert.Equal(
            OrbitalStormQuality.From(high.AtmosphereQuality, high.TextureDetail, high.LowSpec, high.PowerSaving),
            fromHigh);
        Assert.True(fromUltra.MaxFlashesPerMinute >= fromHigh.MaxFlashesPerMinute);
        Assert.True(fromUltra.CloudOctaves >= fromHigh.CloudOctaves);
        Assert.True(fromHigh.Enabled);
        Assert.True(fromPotato.Enabled);
        Assert.Equal(OrbitalStormTier.Low, fromPotato.Tier);
        Assert.Equal(1, fromPotato.MaxBolts);
        Assert.False(fromPotato.CloudShadows);
        Assert.True(fromPotato.MaxFlashesPerMinute <= 5.0);
        Assert.Contains("окт", fromHigh.Describe());
    }

    [Fact]
    public void NightContrast_MakesDayFlashesSubtleAndNightBright()
    {
        Assert.Equal(0.24, OrbitalStormModel.NightContrast(1.0), 3);
        Assert.Equal(1.0, OrbitalStormModel.NightContrast(0.0), 3);

        double previous = 2.0;
        for (int i = 0; i <= 10; i++)
        {
            double value = OrbitalStormModel.NightContrast(i / 10.0);
            Assert.InRange(value, 0.24, 1.0);
            Assert.True(value <= previous + 1e-9, "Дневная сторона не должна усиливать разряд.");
            previous = value;
        }

        Assert.True(OrbitalStormModel.NightContrast(0.0) > 3.0 * OrbitalStormModel.NightContrast(1.0));
    }

    [Fact]
    public void SheetGlow_AppearsOnlyWithLightningAndQuality()
    {
        OrbitalStormProfile giant = OrbitalStormModel.Derive(4UL, Preset(AtmospherePresetKind.GasGiant));
        OrbitalStormQuality low = OrbitalStormQuality.From(0, 0, false, false);
        Assert.False(low.SheetGlow);
        Assert.Equal(0.0, OrbitalStormModel.SampleSheetGlow(giant, low, 1.5));

        double maxGlow = 0.0;
        for (int i = 0; i < 300; i++)
        {
            maxGlow = Math.Max(maxGlow, OrbitalStormModel.SampleSheetGlow(giant, High, i * 0.1));
        }

        Assert.InRange(maxGlow, 0.05, 1.0);

        OrbitalStormProfile airless = OrbitalStormModel.Derive(4UL, Preset(AtmospherePresetKind.Airless));
        Assert.Equal(0.0, OrbitalStormModel.SampleSheetGlow(airless, High, 1.5));
    }

    [Fact]
    public void HudLines_AreHonestAndCultureInvariant()
    {
        CultureInfo previous = CultureInfo.CurrentCulture;
        try
        {
            OrbitalStormProfile venus = OrbitalStormModel.Derive(7UL, Preset(AtmospherePresetKind.VenusianAcid));
            OrbitalStormProfile earth = OrbitalStormModel.Derive(7UL, Preset(AtmospherePresetKind.Earthlike));
            OrbitalStormProfile airless = OrbitalStormModel.Derive(7UL, Preset(AtmospherePresetKind.Airless));
            OrbitalStormProfile dust = OrbitalStormModel.Derive(7UL, Preset(AtmospherePresetKind.ThinMartian));

            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            string venusLine = OrbitalStormHud.Line(venus);
            string venusBadge = OrbitalStormHud.Badge(venus);
            string airlessLine = OrbitalStormHud.Line(airless);
            string dustBadge = OrbitalStormHud.Badge(dust);

            CultureInfo.CurrentCulture = new CultureInfo("ru-RU");
            Assert.Equal(venusLine, OrbitalStormHud.Line(venus));
            Assert.Equal(venusBadge, OrbitalStormHud.Badge(venus));
            Assert.Equal(airlessLine, OrbitalStormHud.Line(airless));
            Assert.Equal(dustBadge, OrbitalStormHud.Badge(dust));

            Assert.Contains("кислотная гроза", venusLine);
            Assert.Contains("разряды 26/мин", venusLine);
            Assert.Equal("гроза 26/мин", venusBadge);
            Assert.True(OrbitalStormHud.IsDangerous(venus));
            Assert.Contains("гроз нет", airlessLine);
            Assert.Equal(string.Empty, OrbitalStormHud.Badge(airless));
            Assert.False(OrbitalStormHud.IsDangerous(airless));
            Assert.Contains("пылевая буря", dustBadge);
            Assert.Contains("гроза", OrbitalStormHud.Badge(earth));
            Assert.NotEqual("нет", OrbitalStormHud.StrengthWord(earth.Risk01));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
            Thread.CurrentThread.CurrentCulture = previous;
        }
    }

    [Fact]
    public void Profile_DoesNotDependOnSimulationSnapshot()
    {
        OrbitalStormProfile profile = OrbitalStormModel.Derive(15UL, Preset(AtmospherePresetKind.GasGiant));
        Assert.NotEqual(OrbitalStormKind.None, profile.Kind);
        OrbitalStormQuality quality = High;
        Assert.True(profile is not null);
        Assert.True(quality.Enabled);

        // Типы модуля — чистые ядровые (без Godot и без Simulation в сигнатурах).
        Type[] types =
        {
            typeof(OrbitalStormProfile),
            typeof(OrbitalStormQuality),
            typeof(OrbitalLightningFrame),
            typeof(OrbitalLightningBolt),
            typeof(OrbitalStormCell),
            typeof(OrbitalStormHud),
            typeof(OrbitalStormModel),
        };
        foreach (Type type in types)
        {
            Assert.DoesNotContain("Godot", type.Namespace ?? string.Empty);
            foreach (var property in type.GetProperties())
            {
                Assert.DoesNotContain("Simulation", property.PropertyType.Namespace ?? string.Empty);
                foreach (Type argument in property.PropertyType.GetGenericArguments())
                {
                    Assert.DoesNotContain("Simulation", argument.Namespace ?? string.Empty);
                }
            }
        }
    }

    [Fact]
    public void StormFiles_DoNotUseForbiddenApis()
    {
        string root = FindRepositoryRoot();
        string[] files = Directory.GetFiles(Path.Combine(root, "src", "Core", "Atmosphere", "Storms"), "*.cs");
        Assert.True(files.Length >= 3, "Не найдены файлы модуля гроз.");

        string[] forbidden =
        {
            "DateTime", "System.Random", "new Random", "Guid", "GetHashCode", "Godot",
            "Console.WriteLine", "HttpClient", "Environment.GetEnvironmentVariable", "SimulationSnapshot",
        };
        foreach (string file in files)
        {
            foreach (string line in File.ReadLines(file))
            {
                string trimmed = line.TrimStart();
                if (trimmed.StartsWith("//", StringComparison.Ordinal) || trimmed.StartsWith("///", StringComparison.Ordinal))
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

    [Fact]
    public void PlanetPresets_ProduceExpectedStormCharacter()
    {
        // Венера-кислота: плотный слой, кислотная гроза, несколько ячеек.
        OrbitalStormProfile venus = OrbitalStormModel.Derive(17UL, Preset(AtmospherePresetKind.VenusianAcid));
        Assert.Equal(OrbitalStormKind.Acid, venus.Kind);
        Assert.True(venus.CloudOpacity01 >= 0.85, "Кислотный слой не непрозрачный.");
        Assert.True(venus.Cells.Count >= 2);

        // Газовый гигант: аммиачные полосы, максимум ячеек и частые разряды.
        OrbitalStormProfile giant = OrbitalStormModel.Derive(17UL, Preset(AtmospherePresetKind.GasGiant));
        Assert.Equal(OrbitalStormKind.Ammonia, giant.Kind);
        Assert.True(giant.Cells.Count >= 3);
        Assert.True(giant.FlashesPerMinute > 30.0);

        // Титан: метановая гроза, оранжево-кремовые облака.
        OrbitalStormProfile titan = OrbitalStormModel.Derive(17UL, Preset(AtmospherePresetKind.TitanMethane));
        Assert.Equal(OrbitalStormKind.Methane, titan.Kind);
        Assert.True(titan.CloudColor.R > titan.CloudColor.B);

        // Вулканический пепел: тёмные клубы, буря есть, молний нет.
        OrbitalStormProfile volcano = OrbitalStormModel.Derive(17UL, Preset(AtmospherePresetKind.Volcanic));
        Assert.Equal(OrbitalStormKind.Ash, volcano.Kind);
        Assert.Equal(0.0, volcano.FlashesPerMinute);
        Assert.True(volcano.IsActive);
        Assert.True(volcano.CloudColor.Luminance < 0.5);

        // Пустыня: пылевая буря без молний.
        OrbitalStormProfile desert = OrbitalStormModel.Derive(17UL, Preset(AtmospherePresetKind.ThinMartian));
        Assert.Equal(OrbitalStormKind.Dust, desert.Kind);
        Assert.Equal(0.0, desert.FlashesPerMinute);
        Assert.True(desert.IsActive);
    }

    [Fact]
    public void ThinIceCirrus_ShowsCloudsButNeverLightning()
    {
        OrbitalStormProfile icy = OrbitalStormModel.Derive(7UL, Preset(AtmospherePresetKind.Icy));
        Assert.True(icy.HasClouds, "Тонкие ледяные перистые облака не должны исчезать.");
        Assert.Equal(OrbitalStormKind.Haze, icy.Kind);
        Assert.Equal(2, icy.CloudStyle);
        Assert.False(icy.HasLightning);
        Assert.Equal(0.0, icy.FlashesPerMinute);
        Assert.False(icy.IsActive);
        Assert.Equal(OrbitalLightningFrame.None, OrbitalStormModel.SampleLightning(icy, 42.0, High));

        // При этом облачный слой всё равно что-то занимает на сфере (его видно из космоса).
        Assert.True(icy.CloudCoverage01 > 0.1 && icy.CloudOpacity01 >= OrbitalStormProfile.MinCloudOpacity01);
    }

    [Fact]
    public void GeneratedPlanets_VaryBySeed_AndVacuumTypesStaySilent()
    {
        int lightningWorlds = 0;
        var signatures = new HashSet<string>(StringComparer.Ordinal);
        for (ulong seed = 1; seed <= 12; seed++)
        {
            AtmosphereEnvironment env = AtmosphereGenerator.Generate(seed, seed, PlanetType.Oceanic);
            OrbitalStormProfile profile = OrbitalStormModel.Derive(seed, env);
            if (profile.FlashesPerMinute > 0.0)
            {
                lightningWorlds++;
            }

            signatures.Add($"{profile.Kind}|{profile.Cells.Count}|{profile.FlashesPerMinute:0.0}|{profile.Cells[0].LongitudeDeg:0.0}");
        }

        Assert.True(lightningWorlds >= 6, $"Океанические миры почти без гроз: {lightningWorlds}/12.");
        Assert.True(signatures.Count >= 4, "Грозы не различаются между сидами.");

        // Каменистые/ледяные миры без облаков — тишина (и без падения на любом сиде).
        for (ulong seed = 1; seed <= 4; seed++)
        {
            OrbitalStormProfile rocky = OrbitalStormModel.Derive(seed, AtmosphereGenerator.Generate(seed, seed, PlanetType.Rocky));
            Assert.False(rocky.HasClouds);
            Assert.Equal(0.0, rocky.FlashesPerMinute);
            Assert.Equal(OrbitalLightningFrame.None, OrbitalStormModel.SampleLightning(rocky, seed, High));
        }
    }

    private static int CountFlashes(OrbitalStormProfile profile, OrbitalStormQuality quality, double seconds, double hz)
    {
        int flashes = 0;
        bool inFlash = false;
        int steps = (int)Math.Round(seconds * hz);
        for (int i = 0; i < steps; i++)
        {
            OrbitalLightningFrame frame = OrbitalStormModel.SampleLightning(profile, i / hz, quality);
            bool active = frame.PeakIntensity01 > 0.25;
            if (active && !inFlash)
            {
                flashes++;
            }

            inFlash = active;
        }

        return flashes;
    }

    private static bool IsNearAnyCell(OrbitalLightningBolt bolt, IReadOnlyList<OrbitalStormCell> cells)
    {
        foreach (OrbitalStormCell cell in cells)
        {
            double dLat = bolt.LatitudeDeg - cell.LatitudeDeg;
            double dLon = bolt.LongitudeDeg - cell.LongitudeDeg;
            if (dLon > 180.0)
            {
                dLon -= 360.0;
            }
            else if (dLon < -180.0)
            {
                dLon += 360.0;
            }

            double cosLat = Math.Cos(cell.LatitudeDeg * Math.PI / 180.0);
            double dist = Math.Sqrt((dLat * dLat) + (dLon * cosLat * dLon * cosLat));
            if (dist <= cell.RadiusDeg + 1e-6)
            {
                return true;
            }
        }

        return false;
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
