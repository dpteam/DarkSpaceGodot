using System;
using System.Collections.Generic;
using System.IO;
using DarkSpace.Core.Atmosphere;
using DarkSpace.Core.Data;
using DarkSpace.Core.Exotic;
using DarkSpace.Core.Lighting;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Общие вспомогательные функции тестов модуля космического освещения.</summary>
internal static class LightingTestKit
{
    /// <summary>Средний радиус Земли в AU (6371 км).</summary>
    public const double EarthRadiusAu = 4.2587505e-5;

    public static double Rad(double degrees) => degrees * Math.PI / 180.0;

    public static void AssertClose(double expected, double actual, double tolerance = 1e-9, string? because = null)
    {
        double scale = Math.Max(1.0, Math.Max(Math.Abs(expected), Math.Abs(actual)));
        Assert.True(
            Math.Abs(expected - actual) <= tolerance * scale,
            $"{because} Ожидалось {expected}, получено {actual} (допуск {tolerance}).");
    }

    public static StarLightSource SunAtOrigin()
        => new() { Name = "Sun", Profile = StarLightProfile.Sun, PositionAu = Vector3D.Zero };

    public static LightingContext SunOnly(AtmosphereProfile? atmosphere = null)
        => new() { Stars = new[] { SunAtOrigin() }, Atmosphere = atmosphere };

    public static LightContribution? Find(List<LightContribution> items, LightContributionKind kind)
    {
        for (int i = 0; i < items.Count; i++)
        {
            if (items[i].Kind == kind)
            {
                return items[i];
            }
        }

        return null;
    }
}

/// <summary>Тесты профилей звёзд, обратного квадрата, цвета/спектра, затмений, атмосферы, отражённого света и локальных источников.</summary>
public sealed class CosmicLightingTests
{
    [Fact]
    public void Sun_InverseSquareLaw_AndReferenceIlluminance()
    {
        StarLightProfile sun = StarLightProfile.Sun;

        LightingTestKit.AssertClose(1361.166, StarLightProfile.SolarConstantWPerM2, 0.001, "Солнечная постоянная на 1 AU.");
        LightingTestKit.AssertClose(StarLightProfile.SolarConstantWPerM2, sun.IrradianceAtAu(1.0), 1e-9, "Поток на 1 AU.");
        LightingTestKit.AssertClose(StarLightProfile.SolarConstantWPerM2 / 4.0, sun.IrradianceAtAu(2.0), 1e-9, "Обратный квадрат на 2 AU.");
        LightingTestKit.AssertClose(StarLightProfile.SolarConstantWPerM2 / 9.0, sun.IrradianceAtAu(3.0), 1e-9, "Обратный квадрат на 3 AU.");
        LightingTestKit.AssertClose(127_950.0, sun.IlluminanceAtAu(1.0), 0.01, "Солнечный полдень на 1 AU.");
        LightingTestKit.AssertClose(StarLightProfile.SolarIlluminanceLux, sun.IlluminanceAtAu(1.0), 1e-9, "Опорная освещённость.");
        LightingTestKit.AssertClose(1.0, sun.RelativeIntensityAtAu(1.0), 1e-9, "Относительная интенсивность 1 на 1 AU.");
        LightingTestKit.AssertClose(1.0, sun.LuminositySolar, 1e-12, "Светимость Солнца 1 L☉.");
    }

    [Fact]
    public void Irradiance_GuardsZeroNegativeAndNonFiniteDistances()
    {
        StarLightProfile sun = StarLightProfile.Sun;
        Assert.Equal(0.0, sun.IrradianceWPerM2(0.0));
        Assert.Equal(0.0, sun.IrradianceWPerM2(-5.0));
        Assert.Equal(0.0, sun.IrradianceWPerM2(double.NaN));
        Assert.Equal(0.0, sun.IrradianceWPerM2(double.PositiveInfinity));
        Assert.Equal(0.0, sun.IrradianceAtAu(0.0));
        Assert.Equal(0.0, sun.IlluminanceAtAu(double.NaN));
        Assert.True(double.IsFinite(sun.IrradianceWPerM2(1.0e-9)));
        Assert.True(sun.IrradianceWPerM2(1.0e-9) > 0.0);

        StarLightProfile blackHole = StarLightProfile.FromSpectralClass(SpectralClass.BlackHole);
        Assert.Equal(0.0, blackHole.LuminositySolar);
        Assert.Equal(0.0, blackHole.IrradianceAtAu(1.0));
        Assert.Equal(LightingRgb.Zero, blackHole.Color);
        Assert.False(new StarLightSource { Profile = blackHole }.IsEmitting);
    }

    [Fact]
    public void AngularSize_Disc_SolidAngle_And_LimbDarkening()
    {
        StarLightProfile sun = StarLightProfile.Sun;

        LightingTestKit.AssertClose(0.5329, sun.AngularDiameterDegrees(StarLightProfile.AuMeters), 1e-3, "Угловой диаметр Солнца с 1 AU.");
        LightingTestKit.AssertClose(6.794e-5, sun.SolidAngleSteradians(StarLightProfile.AuMeters), 0.01, "Телесный угол Солнца.");
        Assert.Equal(Math.PI * 0.5, sun.AngularRadiusRadians(StarLightProfile.Sun.RadiusMeters * 0.5));
        Assert.Equal(0.0, sun.AngularRadiusRadians(0.0));
        Assert.Equal(0.0, sun.AngularRadiusRadians(double.NaN));
        Assert.Equal(2.0 * Math.PI, sun.SolidAngleSteradians(StarLightProfile.Sun.RadiusMeters * 0.5));
        Assert.Equal(0.0, sun.SolidAngleSteradians(-1.0));

        StarLightProfile whiteDwarf = StarLightProfile.WhiteDwarf();
        Assert.True(whiteDwarf.AngularDiameterDegrees(StarLightProfile.AuMeters) < 0.01);
        Assert.True(whiteDwarf.AngularDiameterDegrees(StarLightProfile.AuMeters) > 0.0);

        // Лимб-затемнение: центр 1, край 1 − u, монотонно; при u = 0 диск равномерный.
        LightingTestKit.AssertClose(1.0, sun.LimbDarkeningIntensity01(1.0), 1e-12);
        LightingTestKit.AssertClose(1.0 - sun.LimbDarkeningCoefficient, sun.LimbDarkeningIntensity01(0.0), 1e-12);
        Assert.True(sun.LimbDarkeningIntensity01(0.5) > sun.LimbDarkeningIntensity01(0.2));
        StarLightProfile uniform = sun with { LimbDarkeningCoefficient = 0.0 };
        LightingTestKit.AssertClose(1.0, uniform.LimbDarkeningIntensity01(0.0), 1e-12);
        LightingTestKit.AssertClose(1.0, uniform.LimbDarkeningIntensity01(0.37), 1e-12);
        Assert.Equal(1.0, sun.LimbDarkeningIntensity01(double.NaN));
    }

    [Fact]
    public void StarColors_FollowTemperature_BlueHot_RedCool_WhiteSun()
    {
        StarLightProfile o = StarLightProfile.FromSpectralClass(SpectralClass.O);
        StarLightProfile b = StarLightProfile.FromSpectralClass(SpectralClass.B);
        StarLightProfile a = StarLightProfile.FromSpectralClass(SpectralClass.A);
        StarLightProfile f = StarLightProfile.FromSpectralClass(SpectralClass.F);
        StarLightProfile g = StarLightProfile.FromSpectralClass(SpectralClass.G);
        StarLightProfile k = StarLightProfile.FromSpectralClass(SpectralClass.K);
        StarLightProfile m = StarLightProfile.FromSpectralClass(SpectralClass.M);

        // Горячие звёзды голубые (B > R), холодные — красные (R > B).
        Assert.True(o.Color.B > o.Color.R * 2.0, "O-звезда должна быть голубой.");
        Assert.True(b.Color.B > b.Color.R * 2.0, "B-звезда должна быть бело-голубой.");
        Assert.True(m.Color.R > m.Color.B * 2.0, "M-звезда должна быть красной.");
        Assert.True(k.Color.R > k.Color.B * 1.5, "K-звезда должна быть оранжевой.");

        // Солнце — почти белое (G2V): разброс каналов невелик.
        Assert.True(g.Color.MaxChannel / g.Color.MinChannel < 1.35, "G-звезда должна быть близка к белой.");
        LightingTestKit.AssertClose(1.0, g.Color.MaxChannel, 1e-9, "Цвет нормирован по максимуму.");

        // Отношение R/B монотонно растёт от O к M.
        double ratioO = o.Color.R / o.Color.B;
        double ratioB = b.Color.R / b.Color.B;
        double ratioA = a.Color.R / a.Color.B;
        double ratioF = f.Color.R / f.Color.B;
        double ratioG = g.Color.R / g.Color.B;
        double ratioK = k.Color.R / k.Color.B;
        double ratioM = m.Color.R / m.Color.B;
        Assert.True(ratioO < ratioB && ratioB < ratioA && ratioA < ratioF && ratioF < ratioG && ratioG < ratioK && ratioK < ratioM,
            $"R/B должны монотонно расти от O к M: {ratioO}, {ratioB}, {ratioA}, {ratioF}, {ratioG}, {ratioK}, {ratioM}.");

        // Белый карлик горячее Солнца и голубее; гигант того же класса — тот же цвет.
        StarLightProfile wd = StarLightProfile.WhiteDwarf();
        Assert.True(wd.Color.B > wd.Color.R, "Белый карлик должен быть голубее Солнца.");
        Assert.Equal(StarLightProfile.FromSpectralClass(SpectralClass.K).Color, StarLightProfile.Giant(SpectralClass.K).Color);

        // Чернотельное приближение: T ≤ 0/NaN — чёрный.
        Assert.Equal(LightingRgb.Zero, LightingRgb.FromBlackbodyKelvin(0.0));
        Assert.Equal(LightingRgb.Zero, LightingRgb.FromBlackbodyKelvin(double.NaN));
        LightingRgb bluish = LightingRgb.FromBlackbodyKelvin(40_000.0);
        LightingRgb reddish = LightingRgb.FromBlackbodyKelvin(2_800.0);
        Assert.True(bluish.B > bluish.R);
        Assert.True(reddish.R > reddish.B);
    }

    [Fact]
    public void SpectralPowerFractions_HotMoreUltraviolet_CoolMoreInfrared()
    {
        SpectralPowerFractions o = SpectralPowerFractions.FromTemperature(40_000.0);
        SpectralPowerFractions g = SpectralPowerFractions.FromTemperature(5772.0);
        SpectralPowerFractions m = SpectralPowerFractions.FromTemperature(3200.0);

        Assert.True(o.Ultraviolet > g.Ultraviolet && g.Ultraviolet > m.Ultraviolet);
        Assert.True(m.Infrared > g.Infrared && g.Infrared > o.Infrared);
        LightingTestKit.AssertClose(1.0, o.Total, 1e-9);
        LightingTestKit.AssertClose(1.0, g.Total, 1e-9);
        LightingTestKit.AssertClose(1.0, m.Total, 1e-9);
        Assert.InRange(g.Visible, 0.34, 0.40);
        Assert.True(g.Infrared > 0.45 && g.Infrared < 0.58);

        Assert.Equal(SpectralPowerFractions.Zero, SpectralPowerFractions.FromTemperature(0.0));
        Assert.Equal(SpectralPowerFractions.Zero, SpectralPowerFractions.FromTemperature(double.NaN));
        Assert.Equal(SpectralPowerFractions.Zero, SpectralPowerFractions.FromTemperature(-100.0));
    }

    [Fact]
    public void Luminosity_StefanBoltzmann_AndHierarchy()
    {
        StarLightProfile g = StarLightProfile.FromSpectralClass(SpectralClass.G);
        LightingTestKit.AssertClose(1.0, g.LuminositySolar, 1e-9);
        LightingTestKit.AssertClose(StarLightProfile.SolarSurfaceTemperatureK, g.SurfaceTemperatureK, 1e-12);

        StarLightProfile m = StarLightProfile.FromSpectralClass(SpectralClass.M);
        StarLightProfile o = StarLightProfile.FromSpectralClass(SpectralClass.O);
        Assert.True(o.LuminositySolar > 1.0e5, "O-звезда должна быть ярче 10⁵ L☉.");
        Assert.True(m.LuminositySolar < 0.1, "M-карлик должен быть тусклее 0.1 L☉.");
        Assert.True(o.LuminositySolar > g.LuminositySolar * 1000.0);
        Assert.True(g.LuminositySolar > m.LuminositySolar * 20.0);

        StarLightProfile whiteDwarf = StarLightProfile.WhiteDwarf();
        Assert.True(whiteDwarf.LuminositySolar < 0.01, "Белый карлик тусклее 0.01 L☉.");
        Assert.True(whiteDwarf.LuminositySolar > 0.0);

        StarLightProfile giant = StarLightProfile.Giant(SpectralClass.K);
        StarLightProfile supergiant = StarLightProfile.Supergiant(SpectralClass.K);
        Assert.True(giant.LuminositySolar > StarLightProfile.FromSpectralClass(SpectralClass.K).LuminositySolar * 100.0);
        Assert.True(supergiant.LuminositySolar > giant.LuminositySolar * 100.0);

        // Объединение бинарной пары: суммарная светимость и эффективная температура.
        StarLightProfile combined = StarLightProfile.Combine(new[] { StarLightProfile.Sun, StarLightProfile.Sun });
        LightingTestKit.AssertClose(2.0, combined.LuminositySolar, 1e-9);
        LightingTestKit.AssertClose(5772.0, combined.SurfaceTemperatureK, 1e-9);
        Assert.Equal(SpectralClass.Binary, combined.SpectralClass);

        StarLightProfile mixed = StarLightProfile.Combine(new[] { StarLightProfile.Sun, m });
        LightingTestKit.AssertClose(1.0 + m.LuminositySolar, mixed.LuminositySolar, 1e-9, "Суммарная светимость пары.");
        Assert.True(mixed.SurfaceTemperatureK < 5772.0 && mixed.SurfaceTemperatureK > 5000.0);

        Assert.Throws<ArgumentNullException>(() => StarLightProfile.Combine(null!));
        Assert.Throws<ArgumentException>(() => StarLightProfile.Combine(Array.Empty<StarLightProfile>()));
    }

    [Fact]
    public void Activity_IsPeriodicBounded_AndLinkedToExoticData()
    {
        StellarActivityProfile quiet = StellarActivityProfile.Quiet;
        Assert.True(quiet.IsQuiet);
        LightingTestKit.AssertClose(1.0, quiet.ModulationFactor(123.0), 1e-12);

        StellarActivityProfile active = StellarActivityProfile.ActiveStar;
        Assert.False(active.IsQuiet);
        double min = double.MaxValue;
        double max = 0.0;
        for (int i = 0; i < 600; i++)
        {
            double t = i * 10.0;
            double factor = active.ModulationFactor(t);
            Assert.True(factor >= StellarActivityProfile.MinimumFactor && factor <= 1.0 + StellarActivityProfile.MaxAmplitude01);
            min = Math.Min(min, factor);
            max = Math.Max(max, factor);
        }

        Assert.True(max > 1.2, "За полный цикл должна наблюдаться вспышка.");
        Assert.True(min < 1.0, "Должно наблюдаться мерцание/спад.");
        LightingTestKit.AssertClose(active.ModulationFactor(321.0), active.ModulationFactor(321.0 + 5400.0), 1e-9, "Периодичность вспышек.");

        StellarActivityProfile pulsar = StellarActivityProfile.Pulsar(0.5);
        LightingTestKit.AssertClose(pulsar.ModulationFactor(0.13), pulsar.ModulationFactor(0.13 + 0.5), 1e-9, "Периодичность пульсара.");
        Assert.False(pulsar.IsQuiet);

        StellarActivityProfile exoticActive = StellarActivityProfile.FromExoticKind(ExoticObjectKind.ActiveStar);
        Assert.False(exoticActive.IsQuiet);
        Assert.True(exoticActive.FlareAmplitude01 > 0.0);
        Assert.True(StellarActivityProfile.FromExoticKind(ExoticObjectKind.Pulsar).FlickerPeriodSeconds > 0.0);
        Assert.False(StellarActivityProfile.FromExoticKind(ExoticObjectKind.Magnetar).IsQuiet);
        Assert.True(StellarActivityProfile.FromExoticKind(ExoticObjectKind.GasGiant).IsQuiet);
        Assert.True(StellarActivityProfile.FromExoticKind(ExoticObjectKind.BlackHole).IsQuiet);

        Assert.True(double.IsFinite(active.ModulationFactor(double.NaN)));
        StellarActivityProfile clamped = new StellarActivityProfile { FlickerAmplitude01 = double.NaN, FlareDuty01 = 5.0, FlareAmplitude01 = 99.0 }.Clamped();
        Assert.Equal(0.0, clamped.FlickerAmplitude01);
        Assert.Equal(1.0, clamped.FlareDuty01);
        Assert.Equal(StellarActivityProfile.MaxAmplitude01, clamped.FlareAmplitude01);
    }

    [Fact]
    public void Scene_SingleStar_Vacuum_MatchesProfileExactly()
    {
        var model = new CosmicLightingModel(LightingTestKit.SunOnly());
        LightingSample sample = model.Sample(new Vector3D(1.0, 0.0, 0.0), new Vector3D(-1.0, 0.0, 0.0), 0.0);

        LightingTestKit.AssertClose(StarLightProfile.Sun.IlluminanceAtAu(1.0), sample.IlluminanceLux, 1e-9);
        LightingTestKit.AssertClose(1.0, sample.Intensity, 1e-9);
        LightingTestKit.AssertClose(StarLightProfile.Sun.IrradianceAtAu(1.0), sample.IrradianceWPerM2, 1e-9);
        Assert.True(sample.HasLight);
        Assert.Equal(DayPhase.Day, sample.Phase);
        LightingTestKit.AssertClose(90.0, sample.SunElevationDegrees, 1e-9);
        LightingTestKit.AssertClose(1.0, sample.DayFactor01, 1e-12);
        LightingTestKit.AssertClose(1.0, sample.ShadowStrength01, 1e-12);
        LightingTestKit.AssertClose(-1.0, sample.Direction.X, 1e-12);
        LightingTestKit.AssertClose(1.0, sample.ShadowDirection.X, 1e-12);
        Assert.Single(sample.Contributions);
        Assert.Equal(LightContributionKind.Star, sample.Contributions[0].Kind);
        Assert.Equal(LightingRgb.White, sample.AtmosphericTransmission);
        Assert.Equal(0.0, sample.OpticalDepth);
        Assert.Equal(0.0, sample.SkyBrightness01);
        LightingTestKit.AssertClose(5772.0, sample.DominantColorTemperatureK, 1e-12);
    }

    [Fact]
    public void Scene_InverseSquareLaw_BetweenTwoDistances()
    {
        CosmicLightingModel model = new(LightingTestKit.SunOnly());
        LightingSample near = model.Sample(new Vector3D(1.0, 0.0, 0.0), new Vector3D(-1.0, 0.0, 0.0), 0.0);
        LightingSample far = model.Sample(new Vector3D(2.0, 0.0, 0.0), new Vector3D(-1.0, 0.0, 0.0), 0.0);
        LightingTestKit.AssertClose(0.25, far.IlluminanceLux / near.IlluminanceLux, 1e-9);
        LightingTestKit.AssertClose(0.25, far.Intensity / near.Intensity, 1e-9);
    }

    [Fact]
    public void Scene_BinaryStars_SumContributions_AndPickDominant()
    {
        var equal = new LightingContext
        {
            Stars = new[]
            {
                new StarLightSource { Name = "A", Profile = StarLightProfile.Sun, PositionAu = Vector3D.Zero },
                new StarLightSource { Name = "B", Profile = StarLightProfile.Sun, PositionAu = new Vector3D(2.0, 0.0, 0.0) },
            },
        };
        LightingSample both = new CosmicLightingModel(equal).Sample(new Vector3D(1.0, 0.0, 0.0), new Vector3D(-1.0, 0.0, 0.0), 0.0);
        Assert.Equal(2, both.Contributions.Count);
        LightingTestKit.AssertClose(2.0, both.Intensity, 1e-9, "Две одинаковые звезды дают удвоенную освещённость.");
        LightingTestKit.AssertClose(both.Contributions[0].Intensity, both.Contributions[1].Intensity, 1e-12);
        Assert.Equal("A", both.Contributions[0].Name);
        LightingTestKit.AssertClose(-1.0, both.Direction.X, 1e-12, "При равной яркости доминирует первый источник.");

        var mixed = new LightingContext
        {
            Stars = new[]
            {
                new StarLightSource { Name = "G", Profile = StarLightProfile.FromSpectralClass(SpectralClass.G), PositionAu = Vector3D.Zero },
                new StarLightSource { Name = "M", Profile = StarLightProfile.FromSpectralClass(SpectralClass.M), PositionAu = new Vector3D(2.0, 0.0, 0.0) },
            },
        };
        LightingSample dominant = new CosmicLightingModel(mixed).Sample(new Vector3D(1.0, 0.0, 0.0), new Vector3D(-1.0, 0.0, 0.0), 0.0);
        Assert.Equal(2, dominant.Contributions.Count);
        Assert.Equal("G", dominant.Contributions[0].Name);
        Assert.True(dominant.Contributions[0].Intensity > dominant.Contributions[1].Intensity * 10.0);
        LightingTestKit.AssertClose(5772.0, dominant.DominantColorTemperatureK, 1e-9);
        LightingTestKit.AssertClose(-1.0, dominant.Direction.X, 1e-12);
    }

    [Fact]
    public void Eclipses_DiscOverlap_TotalPartialTransparent()
    {
        // Геометрия пересечения кругов.
        LightingTestKit.AssertClose(1.0, CosmicLightingModel.DiscOverlapFraction(1.0, 1.0, 0.0), 1e-12);
        LightingTestKit.AssertClose(0.0, CosmicLightingModel.DiscOverlapFraction(1.0, 1.0, 2.0), 1e-12);
        LightingTestKit.AssertClose(0.0, CosmicLightingModel.DiscOverlapFraction(1.0, 1.0, 3.0), 1e-12);
        LightingTestKit.AssertClose(0.25, CosmicLightingModel.DiscOverlapFraction(1.0, 0.5, 0.0), 1e-12, "Малый диск полностью внутри большого.");
        double partial = CosmicLightingModel.DiscOverlapFraction(1.0, 1.0, 1.0);
        Assert.InRange(partial, 0.35, 0.45);
        LightingTestKit.AssertClose(partial, CosmicLightingModel.DiscOverlapFraction(1.0, 1.0, -1.0), 1e-12, "Симметрия по расстоянию.");
        Assert.Equal(0.0, CosmicLightingModel.DiscOverlapFraction(0.0, 1.0, 0.0));
        Assert.Equal(0.0, CosmicLightingModel.DiscOverlapFraction(double.NaN, 1.0, 0.0));

        var observer = new Vector3D(1.0, 0.0, 0.0);
        var normal = new Vector3D(-1.0, 0.0, 0.0);
        var baseContext = LightingTestKit.SunOnly();
        LightingSample clear = new CosmicLightingModel(baseContext).Sample(observer, normal, 0.0);

        // Полное затмение: диск Луны больше диска Солнца и точно по центру.
        var totalMoon = new LightOccluder { Name = "Moon", PositionAu = new Vector3D(0.5, 0.0, 0.0), RadiusAu = 0.003 };
        LightingSample total = new CosmicLightingModel(baseContext with { Occluders = new[] { totalMoon } }).Sample(observer, normal, 0.0);
        Assert.Empty(total.Contributions);
        Assert.False(total.HasLight);
        Assert.Equal(0.0, total.IlluminanceLux);
        Assert.Equal(0.0, total.ShadowStrength01);
        Assert.Equal(DayPhase.Day, total.Phase);
        Assert.True(total.IrradianceWPerM2 < 1e-12);

        // Частичное затмение: Луна сдвинута, диск Солнца перекрыт частично.
        var partialMoon = new LightOccluder { Name = "Moon", PositionAu = new Vector3D(0.5, 0.002, 0.0), RadiusAu = 0.003 };
        LightingSample partialSample = new CosmicLightingModel(baseContext with { Occluders = new[] { partialMoon } }).Sample(observer, normal, 0.0);
        LightContribution partialStar = LightingTestKit.Find(new List<LightContribution>(partialSample.Contributions), LightContributionKind.Star)!;
        Assert.InRange(partialStar.Visibility01, 0.05, 0.95);
        Assert.True(partialStar.IlluminanceLux < clear.IlluminanceLux);
        Assert.True(partialStar.IlluminanceLux > 0.0);
        LightingTestKit.AssertClose(partialStar.Visibility01, partialSample.ShadowStrength01, 1e-12);

        // Полупрозрачный окклюдер: видимость ровно 0.5 при полном покрытии.
        var glass = new LightOccluder { Name = "Glass", PositionAu = new Vector3D(0.5, 0.0, 0.0), RadiusAu = 0.004, Transparency01 = 0.5 };
        LightingSample translucent = new CosmicLightingModel(baseContext with { Occluders = new[] { glass } }).Sample(observer, normal, 0.0);
        LightingTestKit.AssertClose(0.5, translucent.Contributions[0].Visibility01, 1e-9);
        LightingTestKit.AssertClose(0.5, translucent.IlluminanceLux / clear.IlluminanceLux, 1e-9);

        // Затмения можно отключить настройками.
        LightingSample noEclipse = new CosmicLightingModel(baseContext with
        {
            Occluders = new[] { totalMoon },
            Settings = LightingSettings.Default with { EnableEclipses = false },
        }).Sample(observer, normal, 0.0);
        LightingTestKit.AssertClose(clear.IlluminanceLux, noEclipse.IlluminanceLux, 1e-9);
    }

    [Fact]
    public void Eclipses_PlanetHorizon_DayNightTerminator()
    {
        var star = LightingTestKit.SunAtOrigin();
        var earth = new ReflectedLightSource
        {
            Name = "Earth",
            PositionAu = new Vector3D(1.0, 0.0, 0.0),
            RadiusAu = LightingTestKit.EarthRadiusAu,
            Albedo = 0.3,
        };
        var context = new LightingContext { Stars = new[] { star }, Reflectors = new[] { earth } };
        CosmicLightingModel model = new(context);

        // День: наблюдатель на подсолнечной точке, нормаль к звезде.
        var dayUp = new Vector3D(-1.0, 0.0, 0.0);
        var dayPosition = new Vector3D(1.0, 0.0, 0.0) + dayUp * (LightingTestKit.EarthRadiusAu + 1.0e-9);
        LightingSample day = model.Sample(dayPosition, dayUp, 0.0);
        Assert.Equal(DayPhase.Day, day.Phase);
        Assert.True(day.DayFactor01 > 0.999);
        Assert.True(day.ShadowStrength01 > 0.999);
        LightingTestKit.AssertClose(StarLightProfile.Sun.IlluminanceAtAu(1.0), day.IlluminanceLux, 0.01, "День на поверхности: прямой свет без ослабления.");
        Assert.Single(day.Contributions, c => c.Kind == LightContributionKind.Star);

        // Ночь: наблюдатель на антиподсолнечной стороне — планета сама заслоняет звезду.
        var nightUp = new Vector3D(1.0, 0.0, 0.0);
        var nightPosition = new Vector3D(1.0, 0.0, 0.0) + nightUp * (LightingTestKit.EarthRadiusAu + 1.0e-9);
        LightingSample night = model.Sample(nightPosition, nightUp, 0.0);
        Assert.Equal(DayPhase.Night, night.Phase);
        Assert.True(night.DayFactor01 < 1e-6);
        Assert.Equal(0.0, night.ShadowStrength01);
        Assert.True(night.SunElevationDegrees < -89.0);
        Assert.False(night.HasLight);
        Assert.True(night.IlluminanceLux < CosmicLightingModel.MinimumLightLux);
        Assert.DoesNotContain(night.Contributions, c => c.Kind == LightContributionKind.Star);

        // Терминатор: нормаль касательна к звезде — фактор дня ≈ 0.5.
        var terminatorUp = new Vector3D(0.0, 1.0, 0.0);
        var terminatorPosition = new Vector3D(1.0, 0.0, 0.0) + terminatorUp * (LightingTestKit.EarthRadiusAu + 1.0e-9);
        LightingSample terminator = model.Sample(terminatorPosition, terminatorUp, 0.0);
        Assert.InRange(terminator.SunElevationDegrees, -1.0, 1.0);
        Assert.InRange(terminator.DayFactor01, 0.35, 0.65);
        Assert.True(terminator.Phase is DayPhase.Day or DayPhase.CivilTwilight);
    }

    [Fact]
    public void Atmosphere_AirMass_Refraction_Twilight_PhaseBoundaries()
    {
        LightingTestKit.AssertClose(1.0, AtmosphericLighting.AirMass(90.0), 1e-12);
        LightingTestKit.AssertClose(1.994, AtmosphericLighting.AirMass(30.0), 0.01);
        Assert.InRange(AtmosphericLighting.AirMass(10.0), 5.0, 6.2);
        Assert.InRange(AtmosphericLighting.AirMass(0.0), 35.0, 40.0);
        Assert.Equal(AtmosphericLighting.MaxAirMass, AtmosphericLighting.AirMass(-5.0));
        Assert.Equal(AtmosphericLighting.MaxAirMass, AtmosphericLighting.AirMass(double.NaN));
        Assert.True(AtmosphericLighting.AirMass(0.0) > AtmosphericLighting.AirMass(10.0));

        LightingTestKit.AssertClose(0.0, AtmosphericLighting.RefractionDegrees(90.0), 1e-12);
        LightingTestKit.AssertClose(0.0169, AtmosphericLighting.RefractionDegrees(45.0), 0.05);
        Assert.InRange(AtmosphericLighting.RefractionDegrees(0.0), 0.4, 0.6);
        Assert.True(AtmosphericLighting.RefractionDegrees(10.0) > AtmosphericLighting.RefractionDegrees(45.0));
        Assert.True(AtmosphericLighting.RefractionDegrees(1.0) > AtmosphericLighting.RefractionDegrees(10.0));
        Assert.Equal(0.0, AtmosphericLighting.RefractionDegrees(-30.0));
        Assert.Equal(0.0, AtmosphericLighting.RefractionDegrees(double.NaN));

        Assert.Equal(0.0, AtmosphericLighting.Twilight01(10.0));
        Assert.Equal(0.0, AtmosphericLighting.Twilight01(-25.0));
        Assert.InRange(AtmosphericLighting.Twilight01(0.0), 0.9, 1.0);
        Assert.True(AtmosphericLighting.Twilight01(-6.0) > AtmosphericLighting.Twilight01(-12.0));
        Assert.True(AtmosphericLighting.Twilight01(-12.0) > AtmosphericLighting.Twilight01(-15.0));
        Assert.True(AtmosphericLighting.Twilight01(-1.0) >= AtmosphericLighting.Twilight01(-3.0));
        Assert.Equal(0.0, AtmosphericLighting.Twilight01(double.NaN));

        Assert.Equal(DayPhase.Day, AtmosphericLighting.PhaseForElevation(10.0));
        Assert.Equal(DayPhase.Day, AtmosphericLighting.PhaseForElevation(0.0));
        Assert.Equal(DayPhase.CivilTwilight, AtmosphericLighting.PhaseForElevation(-3.0));
        Assert.Equal(DayPhase.NauticalTwilight, AtmosphericLighting.PhaseForElevation(-8.0));
        Assert.Equal(DayPhase.AstronomicalTwilight, AtmosphericLighting.PhaseForElevation(-15.0));
        Assert.Equal(DayPhase.Night, AtmosphericLighting.PhaseForElevation(-25.0));
        Assert.Equal(DayPhase.Night, AtmosphericLighting.PhaseForElevation(double.NaN));

        LightingTestKit.AssertClose(0.5, AtmosphericLighting.SurfaceDayFactor01(0.0, 6.0), 1e-12);
        LightingTestKit.AssertClose(1.0, AtmosphericLighting.SurfaceDayFactor01(3.0, 6.0), 1e-12);
        LightingTestKit.AssertClose(0.0, AtmosphericLighting.SurfaceDayFactor01(-3.0, 6.0), 1e-12);
        Assert.True(AtmosphericLighting.SurfaceDayFactor01(2.0, 30.0) < AtmosphericLighting.SurfaceDayFactor01(2.0, 6.0), "Широкий терминатор мягче.");
        LightingTestKit.AssertClose(0.5, AtmosphericLighting.SurfaceDayFactor01(0.0, 97.0), 1e-12, "Ширина терминатора ограничена допустимым диапазоном.");
    }

    [Fact]
    public void Atmosphere_Transmission_BeerLambert_Rayleigh_AndAltitude()
    {
        AtmosphereProfile ocean = AtmosphereProfile.DefaultFor(PlanetType.Oceanic);
        LightingTestKit.AssertClose(0.12, AtmosphericLighting.VerticalOpticalDepth(ocean), 0.02);

        AtmosphericTransfer noon = AtmosphericLighting.Compute(ocean, 0.0, 30.0);
        Assert.True(noon.HasAtmosphere);
        Assert.True(noon.Transmission.B < noon.Transmission.G && noon.Transmission.G < noon.Transmission.R);
        Assert.InRange(noon.Transmission.R, 0.90, 0.98);
        Assert.InRange(noon.Transmission.B, 0.70, 0.85);
        Assert.True(noon.OpticalDepth > 0.0);
        LightingTestKit.AssertClose(1.0, noon.Transmission.MaxChannel / noon.Transmission.R, 1e-9);

        AtmosphericTransfer sunset = AtmosphericLighting.Compute(ocean, 0.0, 0.0);
        Assert.True(sunset.Transmission.B < 0.05, "На горизонте синий канал должен почти погаснуть.");
        Assert.True(sunset.Transmission.R > 0.25);
        Assert.True(sunset.Transmission.R > sunset.Transmission.B * 10.0);
        Assert.True(sunset.OpticalDepth > noon.OpticalDepth * 10.0);
        Assert.True(sunset.Twilight01 > 0.9);

        // С высотой атмосфера прозрачнее.
        AtmosphericTransfer high = AtmosphericLighting.Compute(ocean, 50.0, 30.0);
        Assert.True(high.Transmission.B > noon.Transmission.B);
        Assert.True(high.OpticalDepth < noon.OpticalDepth * 0.01);
        Assert.InRange(AtmosphericLighting.AltitudeFactor(ocean, 0.0), 0.999, 1.001);

        // Безвоздушный мир — вакуум.
        AtmosphereProfile rocky = AtmosphereProfile.DefaultFor(PlanetType.Rocky);
        AtmosphericTransfer vacuum = AtmosphericLighting.Compute(rocky, 0.0, 30.0);
        Assert.False(vacuum.HasAtmosphere);
        Assert.Equal(LightingRgb.White, vacuum.Transmission);
        Assert.Equal(0.0, vacuum.OpticalDepth);
        Assert.Equal(0.0, vacuum.Twilight01);
        Assert.Equal(LightingRgb.White, AtmosphericLighting.Compute(null, 0.0, 30.0).Transmission);

        // Плотная токсичная атмосфера ослабляет сильнее земной.
        AtmosphereProfile volcanic = AtmosphereProfile.DefaultFor(PlanetType.Volcanic);
        AtmosphericTransfer dense = AtmosphericLighting.Compute(volcanic, 0.0, 30.0);
        Assert.True(dense.OpticalDepth > noon.OpticalDepth);
        Assert.True(dense.Transmission.B < noon.Transmission.B);

        // Отключённое рассеяние: прямой свет не ослабляется, но геометрия сумерек остаётся.
        AtmosphericTransfer noScatter = AtmosphericLighting.Compute(ocean, 0.0, 0.0, enableScattering: false);
        Assert.Equal(LightingRgb.White, noScatter.Transmission);
        Assert.True(noScatter.Twilight01 > 0.9);
        Assert.True(noScatter.SkyBrightness01 > 0.0);
    }

    [Fact]
    public void Atmosphere_Scene_Attenuates_Warms_AndAddsSkyAmbient()
    {
        AtmosphereProfile ocean = AtmosphereProfile.DefaultFor(PlanetType.Oceanic);
        var observer = new Vector3D(1.0, 0.0, 0.0);
        double elevation = LightingTestKit.Rad(5.0);
        var normal = new Vector3D(-Math.Sin(elevation), Math.Cos(elevation), 0.0);
        var vacuumContext = LightingTestKit.SunOnly();
        var airContext = LightingTestKit.SunOnly(ocean);

        LightingSample vacuum = new CosmicLightingModel(vacuumContext).Sample(observer, normal, 0.0);
        LightingSample air = new CosmicLightingModel(airContext).Sample(observer, normal, 0.0);

        Assert.InRange(air.SunElevationDegrees, 4.9, 5.1);
        Assert.True(air.IlluminanceLux < vacuum.IlluminanceLux * 0.8, "Атмосфера должна ослаблять прямой свет у горизонта.");
        Assert.True(air.IlluminanceLux > 0.0);
        Assert.True(air.AtmosphericTransmission.B < air.AtmosphericTransmission.R);
        Assert.True(air.OpticalDepth > 0.0);
        Assert.True(air.AirMass > 1.0);
        Assert.True(air.Twilight01 > 0.0);
        Assert.True(air.SkyBrightness01 > 0.3);
        Assert.True(air.SkyColor.R > air.SkyColor.B, "У горизонта небо тёплое (закатный оттенок).");
        AtmosphericTransfer zenith = AtmosphericLighting.Compute(ocean, 0.0, 60.0);
        Assert.True(zenith.SkyColor.B > zenith.SkyColor.R, "В зените небо голубое.");
        Assert.True(air.AmbientIntensity > vacuum.AmbientIntensity, "Дневное небо добавляет ambient.");
        Assert.True(air.AmbientColor.Luminance > vacuum.AmbientColor.Luminance);
        Assert.Equal(DayPhase.Day, air.Phase);
        Assert.True(air.DayFactor01 > 0.99);

        // В высоком солнце (60°) небо голубое и дневной ambient синее красного.
        double highElevation = LightingTestKit.Rad(60.0);
        var highNormal = new Vector3D(-Math.Sin(highElevation), Math.Cos(highElevation), 0.0);
        LightingSample noonSample = new CosmicLightingModel(airContext).Sample(observer, highNormal, 0.0);
        Assert.True(noonSample.AmbientColor.B > noonSample.AmbientColor.R, "Дневной ambient должен быть голубым.");
        Assert.True(noonSample.SkyColor.B > noonSample.SkyColor.R, "Дневное небо голубое.");

        // На высоте 60 км ослабление меньше, чем у поверхности.
        LightingSample high = new CosmicLightingModel(airContext with { SurfaceAltitudeKm = 60.0 }).Sample(observer, normal, 0.0);
        Assert.True(high.IlluminanceLux > air.IlluminanceLux);
        Assert.True(high.OpticalDepth < air.OpticalDepth);
    }

    [Fact]
    public void ReflectedLight_LambertPhase_Albedo_And_NoSelfIlluminationAtSurface()
    {
        var star = LightingTestKit.SunAtOrigin();
        var body = new ReflectedLightSource
        {
            Name = "Earth",
            PositionAu = new Vector3D(1.0, 0.0, 0.0),
            RadiusAu = LightingTestKit.EarthRadiusAu,
            Albedo = 0.3,
        };
        var context = new LightingContext { Stars = new[] { star }, Reflectors = new[] { body } };
        CosmicLightingModel model = new(context);
        double sunLux = StarLightProfile.Sun.IlluminanceAtAu(1.0);

        // Полная фаза на расстоянии 2R от центра тела (наблюдатель со стороны звезды).
        var fullObserver = new Vector3D(1.0 - (2.0 * LightingTestKit.EarthRadiusAu), 0.0, 0.0);
        LightingSample full = model.Sample(fullObserver, new Vector3D(-1.0, 0.0, 0.0), 0.0);
        LightContribution fullReflected = LightingTestKit.Find(new List<LightContribution>(full.Contributions), LightContributionKind.Reflected)!;
        LightingTestKit.AssertClose(sunLux * 0.3 * 0.25, fullReflected.IlluminanceLux, 0.01, "Полная фаза: Ev·A·R²/d² = Ev·A/4.");
        LightingTestKit.AssertClose(1.0, fullReflected.Visibility01, 1e-12);
        LightingTestKit.AssertClose(1.0, fullReflected.Direction.X, 1e-12, "Направление на тело — +X.");
        LightingTestKit.AssertClose(-1.0, full.Direction.X, 1e-12, "Направление на доминирующий источник (Солнце) — −X.");

        // Фаза 90°: планетарная фазовая функция Ламберта даёт 1/π.
        var quarterObserver = new Vector3D(1.0, 2.0 * LightingTestKit.EarthRadiusAu, 0.0);
        LightingSample quarter = model.Sample(quarterObserver, new Vector3D(0.0, -1.0, 0.0), 0.0);
        LightContribution quarterReflected = LightingTestKit.Find(new List<LightContribution>(quarter.Contributions), LightContributionKind.Reflected)!;
        LightingTestKit.AssertClose(1.0 / Math.PI, quarterReflected.IlluminanceLux / fullReflected.IlluminanceLux, 1e-3, "Фаза 90°: Φ = (1 + 0)/π.");

        // Новолуние (фаза 180°): отражённый вклад исчезает.
        var newObserver = new Vector3D(1.0 + (2.0 * LightingTestKit.EarthRadiusAu), 0.0, 0.0);
        LightingSample newMoon = model.Sample(newObserver, new Vector3D(-1.0, 0.0, 0.0), 0.0);
        Assert.DoesNotContain(newMoon.Contributions, c => c.Kind == LightContributionKind.Reflected);

        // Альбедо линейно масштабирует отражённый свет.
        var brighterBody = body with { Albedo = 0.6 };
        LightingSample brighter = new CosmicLightingModel(context with { Reflectors = new[] { brighterBody } })
            .Sample(fullObserver, new Vector3D(-1.0, 0.0, 0.0), 0.0);
        LightContribution brighterReflected = LightingTestKit.Find(new List<LightContribution>(brighter.Contributions), LightContributionKind.Reflected)!;
        LightingTestKit.AssertClose(2.0, brighterReflected.IlluminanceLux / fullReflected.IlluminanceLux, 1e-9);

        // Нулевое альбедо — нет отражённого вклада.
        LightingSample dark = new CosmicLightingModel(context with { Reflectors = new[] { body with { Albedo = 0.0 } } })
            .Sample(fullObserver, new Vector3D(-1.0, 0.0, 0.0), 0.0);
        Assert.DoesNotContain(dark.Contributions, c => c.Kind == LightContributionKind.Reflected);

        // Точка на поверхности тела не освещается отражением самого тела (нет скачка на грунте).
        var surfaceObserver = new Vector3D(1.0 - LightingTestKit.EarthRadiusAu, 0.0, 0.0);
        LightingSample surface = model.Sample(surfaceObserver, new Vector3D(-1.0, 0.0, 0.0), 0.0);
        Assert.DoesNotContain(surface.Contributions, c => c.Kind == LightContributionKind.Reflected);

        // Фазовая функция Ламберта.
        LightingTestKit.AssertClose(1.0, CosmicLightingModel.LambertPhase(0.0), 1e-12);
        LightingTestKit.AssertClose(1.0 / Math.PI, CosmicLightingModel.LambertPhase(Math.PI * 0.5), 1e-12);
        LightingTestKit.AssertClose(0.0, CosmicLightingModel.LambertPhase(Math.PI), 1e-9);
        Assert.Equal(0.0, CosmicLightingModel.LambertPhase(double.NaN));
        LightingTestKit.AssertClose(1.0, CosmicLightingModel.LambertPhase(-1.0), 1e-12, "Отрицательный угол зажимается к полной фазе.");
    }

    [Fact]
    public void ReflectedLight_RingsAndGasGiants_ReflectMore()
    {
        var star = LightingTestKit.SunAtOrigin();
        double r = LightingTestKit.EarthRadiusAu;
        var observer = new Vector3D(1.0 - (2.0 * r), 0.0, 0.0);
        var normal = new Vector3D(-1.0, 0.0, 0.0);

        double ReflectedLux(ReflectedLightSource source)
        {
            var ctx = new LightingContext { Stars = new[] { star }, Reflectors = new[] { source } };
            LightingSample sample = new CosmicLightingModel(ctx).Sample(observer, normal, 0.0);
            LightContribution? c = LightingTestKit.Find(new List<LightContribution>(sample.Contributions), LightContributionKind.Reflected);
            return c?.IlluminanceLux ?? 0.0;
        }

        var sphere = new ReflectedLightSource { Name = "Sphere", PositionAu = new Vector3D(1.0, 0.0, 0.0), RadiusAu = r, Albedo = 0.6 };
        var ring = sphere with
        {
            Name = "Ring",
            IsRing = true,
            RingInnerRadiusAu = 1.3 * r,
            RingOuterRadiusAu = 2.0 * r,
            RingOpacity01 = 0.6,
        };

        LightingTestKit.AssertClose(r * r, sphere.EffectiveReflectingRadiusSquared(), 1e-12);
        LightingTestKit.AssertClose((4.0 - 1.69) * r * r * 0.6, ring.EffectiveReflectingRadiusSquared(), 1e-12);
        Assert.Equal(0.0, (sphere with { IsRing = true, RingInnerRadiusAu = 2.0 * r, RingOuterRadiusAu = 1.0 * r }).EffectiveReflectingRadiusSquared());
        Assert.Equal(0.0, (sphere with { RadiusAu = 0.0 }).EffectiveReflectingRadiusSquared());

        double sphereLux = ReflectedLux(sphere);
        double ringLux = ReflectedLux(ring);
        Assert.True(sphereLux > 0.0);
        Assert.True(ringLux > sphereLux, "Кольцо с большей отражающей площадью ярче сферы того же радиуса.");

        // Газовый гигант в 10 раз больше — отражает в 100 раз больше (R²); наблюдатель снаружи обоих тел.
        var farObserver = new Vector3D(1.0 - (25.0 * r), 0.0, 0.0);
        double ReflectedLuxAt(ReflectedLightSource source, Vector3D observerPosition)
        {
            var farContext = new LightingContext { Stars = new[] { star }, Reflectors = new[] { source } };
            LightingSample sample = new CosmicLightingModel(farContext).Sample(observerPosition, normal, 0.0);
            return LightingTestKit.Find(new List<LightContribution>(sample.Contributions), LightContributionKind.Reflected)?.IlluminanceLux ?? 0.0;
        }

        var earthSized = new ReflectedLightSource { Name = "Small", PositionAu = new Vector3D(1.0, 0.0, 0.0), RadiusAu = r, Albedo = 0.2 };
        var giant = earthSized with { Name = "Giant", RadiusAu = 10.0 * r };
        double smallLux = ReflectedLuxAt(earthSized, farObserver);
        double giantLux = ReflectedLuxAt(giant, farObserver);
        Assert.True(smallLux > 0.0 && giantLux > 0.0);
        LightingTestKit.AssertClose(100.0, giantLux / smallLux, 1e-6, "Отражённый поток ∝ R².");
    }

    [Fact]
    public void LocalLights_InverseSquare_RangeFalloff_AndTint()
    {
        double auMeters = StarLightProfile.AuMeters;
        var engine = new LocalLightSource
        {
            Name = "Engine",
            Kind = LocalLightKind.Engine,
            PositionAu = new Vector3D(0.0, 100.0 / auMeters, 0.0),
            LuminousIntensityCandela = 1.0e6,
            Color = new LightingRgb(1.0, 0.35, 0.15),
        };
        CosmicLightingModel model = new(new LightingContext { LocalLights = new[] { engine } });

        LightingSample at100 = model.Sample(Vector3D.Zero, new Vector3D(0.0, 1.0, 0.0), 0.0);
        LightingTestKit.AssertClose(100.0, at100.IlluminanceLux, 1e-9, "Ev = I/d² = 10⁶/100².");
        Assert.True(at100.HasLight);
        Assert.Equal(DayPhase.Night, at100.Phase);
        Assert.Equal(0.0, at100.DayFactor01);
        Assert.True(at100.SunElevationDegrees <= -89.0);
        LightingTestKit.AssertClose(0.35, at100.Color.G, 1e-9, "Тёплый оттенок двигателя сохраняется.");
        LightingTestKit.AssertClose(0.15, at100.Color.B, 1e-9);
        LightingTestKit.AssertClose(1.0, at100.Direction.Y, 1e-12);
        LightingTestKit.AssertClose(0.0, at100.DominantColorTemperatureK, 1e-12);
        Assert.Single(at100.Contributions);
        Assert.Equal(LightContributionKind.Local, at100.Contributions[0].Kind);

        // Вдвое дальше — вчетверо слабее.
        var engineFar = engine with { PositionAu = new Vector3D(0.0, 200.0 / auMeters, 0.0) };
        LightingSample at200 = new CosmicLightingModel(new LightingContext { LocalLights = new[] { engineFar } })
            .Sample(Vector3D.Zero, new Vector3D(0.0, 1.0, 0.0), 0.0);
        LightingTestKit.AssertClose(25.0, at200.IlluminanceLux, 1e-9);
        LightingTestKit.AssertClose(0.25, at200.IlluminanceLux / at100.IlluminanceLux, 1e-9);

        // Плавное затухание к границе радиуса действия.
        var ranged = engine with { PositionAu = new Vector3D(0.0, 150.0 / auMeters, 0.0), RangeAu = 200.0 / auMeters };
        LightingSample inRange = new CosmicLightingModel(new LightingContext { LocalLights = new[] { ranged } })
            .Sample(Vector3D.Zero, new Vector3D(0.0, 1.0, 0.0), 0.0);
        LightingTestKit.AssertClose(1.0e6 / (150.0 * 150.0) * 0.19140625, inRange.IlluminanceLux, 1e-6, "fade = (1 − (d/r)²)².");

        var outOfRange = engine with { PositionAu = new Vector3D(0.0, 200.0 / auMeters, 0.0), RangeAu = 200.0 / auMeters };
        LightingSample beyond = new CosmicLightingModel(new LightingContext { LocalLights = new[] { outOfRange } })
            .Sample(Vector3D.Zero, new Vector3D(0.0, 1.0, 0.0), 0.0);
        Assert.False(beyond.HasLight);
        Assert.Equal(0.0, beyond.IlluminanceLux);
        Assert.Empty(beyond.Contributions);
    }

    [Fact]
    public void ExposureRecommendation_MatchesPhotographicEv_AndFollowsSceneBrightness()
    {
        LightingTestKit.AssertClose(Math.Log2(StarLightProfile.SolarIlluminanceLux / 2.5), CosmicLightingModel.SunNoonExposureEv, 1e-12);
        Assert.InRange(CosmicLightingModel.SunNoonExposureEv, 15.0, 16.5);
        LightingTestKit.AssertClose(15.643, CosmicLightingModel.ExposureEvFor(127_950.0), 0.01);

        LightingSample noon = new CosmicLightingModel(LightingTestKit.SunOnly()).Sample(new Vector3D(1.0, 0.0, 0.0), new Vector3D(-1.0, 0.0, 0.0), 0.0);
        LightingTestKit.AssertClose(15.64, noon.RecommendedExposureEv, 0.02);
        Assert.InRange(noon.ExposureCompensationEv, -0.2, 0.2);

        var engine = new LocalLightSource
        {
            Name = "Engine",
            PositionAu = new Vector3D(0.0, 100.0 / StarLightProfile.AuMeters, 0.0),
            LuminousIntensityCandela = 1.0e6,
        };
        LightingSample dim = new CosmicLightingModel(new LightingContext { LocalLights = new[] { engine } })
            .Sample(Vector3D.Zero, new Vector3D(0.0, 1.0, 0.0), 0.0);
        Assert.True(dim.RecommendedExposureEv < noon.RecommendedExposureEv);
        Assert.True(dim.ExposureCompensationEv > 5.0, "Тёмная сцена требует положительной поправки экспозиции.");

        LightingSample empty = CosmicLightingModel.Sample(LightingContext.Empty, Vector3D.Zero, new Vector3D(0.0, 1.0, 0.0), 0.0);
        Assert.False(empty.HasLight);
        Assert.True(double.IsFinite(empty.RecommendedExposureEv));
        Assert.True(double.IsFinite(empty.ExposureCompensationEv));
        Assert.True(empty.ExposureCompensationEv > 15.0);

        Assert.InRange(CosmicLightingModel.ExposureEvFor(double.NaN), CosmicLightingModel.MinExposureEv, CosmicLightingModel.MaxExposureEv);
        Assert.InRange(CosmicLightingModel.ExposureEvFor(0.0), CosmicLightingModel.MinExposureEv, CosmicLightingModel.MaxExposureEv);
        Assert.Equal(CosmicLightingModel.MaxExposureEv, CosmicLightingModel.ExposureEvFor(1.0e300));

        // Творческая поправка сдвигает рекомендацию.
        LightingSample biased = new CosmicLightingModel(LightingTestKit.SunOnly() with
        {
            Settings = LightingSettings.Default with { ExposureBiasEv = 2.0 },
        }).Sample(new Vector3D(1.0, 0.0, 0.0), new Vector3D(-1.0, 0.0, 0.0), 0.0);
        LightingTestKit.AssertClose(noon.ExposureCompensationEv + 2.0, biased.ExposureCompensationEv, 1e-9);
    }

    [Fact]
    public void Sample_IsDeterministic_ForSameInputs()
    {
        var context = new LightingContext
        {
            Stars = new[]
            {
                new StarLightSource
                {
                    Name = "Sun",
                    Profile = StarLightProfile.Sun,
                    PositionAu = Vector3D.Zero,
                },
                new StarLightSource
                {
                    Name = "FlareStar",
                    Profile = StarLightProfile.FromSpectralClass(SpectralClass.M) with { Activity = StellarActivityProfile.ActiveStar },
                    PositionAu = new Vector3D(50.0, 3.0, -2.0),
                },
            },
            Reflectors = new[]
            {
                new ReflectedLightSource { Name = "Ocean", PositionAu = new Vector3D(1.0, 0.0, 0.0), RadiusAu = LightingTestKit.EarthRadiusAu, Albedo = 0.3 },
            },
            LocalLights = new[]
            {
                new LocalLightSource { Name = "Station", PositionAu = new Vector3D(0.999, 0.0001, 0.0001), LuminousIntensityCandela = 5.0e5, Kind = LocalLightKind.Station },
            },
            Occluders = new[]
            {
                new LightOccluder { Name = "Moon", PositionAu = new Vector3D(0.5, 0.0, 0.0), RadiusAu = 0.0015 },
            },
            Atmosphere = AtmosphereProfile.DefaultFor(PlanetType.Oceanic),
        };
        var normal = new Vector3D(-0.98, 0.2, 0.0);
        var position = new Vector3D(0.99996, 0.00001, 0.0);

        LightingSample first = new CosmicLightingModel(context).Sample(position, normal, 1234.5);
        LightingSample second = new CosmicLightingModel(context).Sample(position, normal, 1234.5);
        LightingSample staticCall = CosmicLightingModel.Sample(context, position, normal, 1234.5);

        Assert.Equal(first.IlluminanceLux, second.IlluminanceLux);
        Assert.Equal(first.Intensity, second.Intensity);
        Assert.Equal(first.Color, second.Color);
        Assert.Equal(first.Direction, second.Direction);
        Assert.Equal(first.AmbientColor, second.AmbientColor);
        Assert.Equal(first.Phase, second.Phase);
        Assert.Equal(first.RecommendedExposureEv, second.RecommendedExposureEv);
        Assert.Equal(first.RecommendedExposureEv, staticCall.RecommendedExposureEv);
        Assert.Equal(first.IlluminanceLux, staticCall.IlluminanceLux);
        Assert.Equal(first.Contributions.Count, second.Contributions.Count);
        for (int i = 0; i < first.Contributions.Count; i++)
        {
            Assert.Equal(first.Contributions[i].Name, second.Contributions[i].Name);
            Assert.Equal(first.Contributions[i].IlluminanceLux, second.Contributions[i].IlluminanceLux);
            Assert.Equal(first.Contributions[i].Visibility01, second.Contributions[i].Visibility01);
        }

        // Вклады отсортированы по убыванию интенсивности.
        for (int i = 1; i < first.Contributions.Count; i++)
        {
            Assert.True(first.Contributions[i - 1].Intensity >= first.Contributions[i].Intensity);
        }
    }

    [Fact]
    public void Sample_Boundaries_NaN_Null_Zero_Clamped()
    {
        // Полностью невалидные входы не дают NaN/исключений.
        LightingSample broken = CosmicLightingModel.Sample(null, new Vector3D(double.NaN, double.PositiveInfinity, 0.0), new Vector3D(double.NaN, 0.0, 0.0), double.NaN);
        AssertFinite(broken);
        Assert.False(broken.HasLight);
        Assert.Equal(DayPhase.Night, broken.Phase);
        Assert.Equal(LightingContext.DeepSpaceAmbient, broken.AmbientColor);
        Assert.Empty(broken.Contributions);

        // Пустая сцена — только фоновый ambient.
        LightingSample empty = new CosmicLightingModel(LightingContext.Empty).Sample(Vector3D.Zero, Vector3D.Zero, 0.0);
        AssertFinite(empty);
        Assert.False(empty.HasLight);
        Assert.Equal(0.0, empty.Intensity);
        LightingTestKit.AssertClose(LightingContext.DeepSpaceAmbient.Luminance, empty.AmbientIntensity, 1e-12);

        // Нулевая нормаль выводится автоматически: от ближайшего тела, иначе от начала координат.
        var star = LightingTestKit.SunAtOrigin();
        var body = new ReflectedLightSource { Name = "Earth", PositionAu = new Vector3D(1.0, 0.0, 0.0), RadiusAu = LightingTestKit.EarthRadiusAu };
        LightingSample auto = new CosmicLightingModel(new LightingContext { Stars = new[] { star }, Reflectors = new[] { body } })
            .Sample(new Vector3D(1.0, LightingTestKit.EarthRadiusAu * 2.0, 0.0), Vector3D.Zero, 0.0);
        AssertFinite(auto);
        LightingTestKit.AssertClose(0.0, auto.SunElevationDegrees, 1.0, "Нормаль от тела направлена по радиусу — солнце у горизонта.");

        // Список с null-элементами и битыми числами нормализуется контекстом.
        var dirty = new LightingContext
        {
            Stars = new StarLightSource[] { null!, new() { Name = "  ", Profile = null!, PositionAu = new Vector3D(double.NaN, 0.0, 0.0) } },
            Reflectors = new ReflectedLightSource[] { null!, new() { RadiusAu = -1.0, Albedo = double.NaN, PositionAu = new Vector3D(1.0, 0.0, 0.0) } },
            LocalLights = new LocalLightSource[] { null!, new() { Name = null!, LuminousIntensityCandela = double.NaN, Color = new LightingRgb(double.NaN, -1.0, 2.0) } },
            Occluders = new LightOccluder[] { null!, new() { RadiusAu = double.PositiveInfinity } },
            AmbientBaseColor = new LightingRgb(double.NaN, -5.0, 99.0),
            Settings = null!,
            SurfaceAltitudeKm = double.NaN,
        };
        LightingContext clean = dirty.Clamped();
        Assert.Single(clean.Stars);
        Assert.Single(clean.Reflectors);
        Assert.Single(clean.LocalLights);
        Assert.Single(clean.Occluders);
        Assert.NotNull(clean.Settings);
        Assert.Equal(0.0, clean.SurfaceAltitudeKm);
        Assert.True(clean.AmbientBaseColor.IsFinite);
        LightingSample sample = new CosmicLightingModel(dirty).Sample(Vector3D.Zero, Vector3D.Zero, 0.0);
        AssertFinite(sample);

        // Профиль и цвет: NaN/отрицательные значения не выживают после Clamped.
        StarLightProfile hostile = new StarLightProfile
        {
            SurfaceTemperatureK = double.NaN,
            RadiusSolar = double.PositiveInfinity,
            LuminosityScale = -3.0,
            LimbDarkeningCoefficient = 7.0,
            Activity = new StellarActivityProfile { FlickerAmplitude01 = double.NaN, FlarePeriodSeconds = -1.0 },
        }.Clamped();
        Assert.True(double.IsFinite(hostile.SurfaceTemperatureK));
        Assert.True(double.IsFinite(hostile.RadiusSolar));
        Assert.InRange(hostile.LuminosityScale, 0.0, 1.0e6);
        Assert.InRange(hostile.LimbDarkeningCoefficient, 0.0, 1.0);
        Assert.True(double.IsFinite(hostile.LuminositySolar));
        Assert.True(double.IsFinite(hostile.Color.R));
        Assert.True(double.IsFinite(hostile.LimbDarkeningIntensity01(double.NaN)));

        Assert.Equal(LightingRgb.Zero, new LightingRgb(double.NaN, 1.0, 2.0).Normalized());
        Assert.Equal(LightingRgb.Zero, new LightingRgb(0.0, 0.0, 0.0).Normalized());
        Assert.Equal(LightingRgb.Zero, new LightingRgb(-1.0, -2.0, -3.0).ScaledToLuminance(1.0));
        Assert.Equal(LightingRgb.Zero, LightingRgb.Zero * 5.0);
        Assert.Equal(new LightingRgb(0.0, 0.0, 1.0), new LightingRgb(double.NaN, -1.0, 2.0).Clamped01());
    }

    [Fact]
    public void Settings_LimitsContributions_And_RespectsSwitches()
    {
        var context = new LightingContext
        {
            Stars = new[]
            {
                new StarLightSource { Name = "A", Profile = StarLightProfile.Sun, PositionAu = Vector3D.Zero },
                new StarLightSource { Name = "B", Profile = StarLightProfile.Sun with { LuminosityScale = 0.5 }, PositionAu = new Vector3D(2.0, 0.0, 0.0) },
                new StarLightSource { Name = "C", Profile = StarLightProfile.Sun with { LuminosityScale = 0.1 }, PositionAu = new Vector3D(2.0, 1.0, 0.0) },
            },
            Settings = LightingSettings.Default with { MaxContributions = 1 },
        };
        LightingSample limited = new CosmicLightingModel(context).Sample(new Vector3D(1.0, 0.0, 0.0), new Vector3D(-1.0, 0.0, 0.0), 0.0);
        Assert.Single(limited.Contributions);
        Assert.Equal("A", limited.Contributions[0].Name);

        // Отражённый свет можно выключить настройками.
        var reflectContext = new LightingContext
        {
            Stars = new[] { LightingTestKit.SunAtOrigin() },
            Reflectors = new[] { new ReflectedLightSource { Name = "Earth", PositionAu = new Vector3D(1.0, 0.0, 0.0), RadiusAu = LightingTestKit.EarthRadiusAu, Albedo = 0.5 } },
            Settings = LightingSettings.Default with { EnableReflectedLight = false },
        };
        LightingSample noReflect = new CosmicLightingModel(reflectContext).Sample(new Vector3D(1.0 - (2.0 * LightingTestKit.EarthRadiusAu), 0.0, 0.0), new Vector3D(-1.0, 0.0, 0.0), 0.0);
        Assert.DoesNotContain(noReflect.Contributions, c => c.Kind == LightContributionKind.Reflected);

        // Clamped настроек и контекста.
        LightingSettings clamped = new LightingSettings
        {
            TwilightWidthDegrees = double.NaN,
            NightAmbientScale01 = -1.0,
            ExposureBiasEv = 100.0,
            MaxContributions = 0,
        }.Clamped();
        Assert.InRange(clamped.TwilightWidthDegrees, LightingSettings.MinTwilightWidthDegrees, LightingSettings.MaxTwilightWidthDegrees);
        Assert.Equal(0.0, clamped.NightAmbientScale01);
        Assert.Equal(30.0, clamped.ExposureBiasEv);
        Assert.Equal(1, clamped.MaxContributions);
    }

    [Fact]
    public void LightingRgb_SrgbRoundTrip_And_Operators()
    {
        (byte R, byte G, byte B) bytes = new LightingRgb(1.0, 0.0, 0.25).ToSrgbBytes();
        Assert.Equal(255, bytes.R);
        Assert.Equal(0, bytes.G);
        Assert.InRange(bytes.B, 120, 140);

        LightingRgb fromBytes = LightingRgb.FromSrgbBytes(255, 242, 230);
        (byte backR, byte backG, byte backB) = fromBytes.ToSrgbBytes();
        Assert.Equal(255, backR);
        Assert.InRange(backG, 241, 243);
        Assert.InRange(backB, 229, 231);

        LightingRgb white = LightingRgb.White;
        LightingTestKit.AssertClose(1.0, white.Luminance, 1e-12);
        LightingTestKit.AssertClose(0.2126, new LightingRgb(1.0, 0.0, 0.0).Luminance, 1e-12);
        LightingRgb sum = new LightingRgb(0.2, 0.1, 0.0) + new LightingRgb(0.3, 0.4, 0.5);
        Assert.Equal(new LightingRgb(0.5, 0.5, 0.5), sum);
        Assert.Equal(new LightingRgb(0.4, 0.2, 0.0), new LightingRgb(0.2, 0.1, 0.0) * 2.0);
        LightingTestKit.AssertClose(0.5, LightingRgb.Lerp(LightingRgb.Zero, LightingRgb.White, 0.5).R, 1e-12);
        Assert.Equal(new LightingRgb(1.0, 0.0, 0.5), new LightingRgb(2.0, 0.0, 1.0).Normalized());
        LightingTestKit.AssertClose(0.5, new LightingRgb(0.2, 0.4, 0.2).ScaledToLuminance(0.5).Luminance, 1e-9);
    }

    [Fact]
    public void CoreLightingSources_DoNotUseForbiddenApis()
    {
        string? root = FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root), "Не найден корень репозитория (DarkSpace.sln).");
        string lightingDir = Path.Combine(root!, "src", "Core", "Lighting");
        string[] files = Directory.GetFiles(lightingDir, "*.cs");
        Assert.NotEmpty(files);

        string[] forbidden =
        {
            "DateTime",
            "System.Random",
            "new Random(",
            "Random.Shared",
            "Guid",
            "GetHashCode",
            "Godot",
            "Console.WriteLine",
            "Thread.Sleep",
            "Stopwatch",
            "Environment.TickCount",
            "DllImport",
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

    private static void AssertFinite(LightingSample sample)
    {
        Assert.True(double.IsFinite(sample.Intensity), "Intensity не финитна.");
        Assert.True(double.IsFinite(sample.IlluminanceLux), "IlluminanceLux не финитна.");
        Assert.True(double.IsFinite(sample.IrradianceWPerM2), "IrradianceWPerM2 не финитна.");
        Assert.True(double.IsFinite(sample.AmbientIntensity), "AmbientIntensity не финитна.");
        Assert.True(double.IsFinite(sample.SunElevationDegrees), "SunElevationDegrees не финитна.");
        Assert.True(double.IsFinite(sample.DayFactor01), "DayFactor01 не финитна.");
        Assert.True(double.IsFinite(sample.ShadowStrength01), "ShadowStrength01 не финитна.");
        Assert.True(double.IsFinite(sample.OpticalDepth), "OpticalDepth не финитна.");
        Assert.True(double.IsFinite(sample.AirMass), "AirMass не финитна.");
        Assert.True(double.IsFinite(sample.RecommendedExposureEv), "RecommendedExposureEv не финитна.");
        Assert.True(double.IsFinite(sample.ExposureCompensationEv), "ExposureCompensationEv не финитна.");
        Assert.True(sample.Color.IsFinite, "Color не финитен.");
        Assert.True(sample.AmbientColor.IsFinite, "AmbientColor не финитен.");
        Assert.True(sample.SkyColor.IsFinite, "SkyColor не финитен.");
        Assert.True(sample.AtmosphericTransmission.IsFinite, "AtmosphericTransmission не финитна.");
        Assert.True(double.IsFinite(sample.Direction.X) && double.IsFinite(sample.Direction.Y) && double.IsFinite(sample.Direction.Z), "Direction не финитен.");
        Assert.True(double.IsFinite(sample.ShadowDirection.X) && double.IsFinite(sample.ShadowDirection.Y) && double.IsFinite(sample.ShadowDirection.Z), "ShadowDirection не финитен.");
        foreach (LightContribution contribution in sample.Contributions)
        {
            Assert.True(double.IsFinite(contribution.Intensity));
            Assert.True(double.IsFinite(contribution.IlluminanceLux));
            Assert.True(double.IsFinite(contribution.Visibility01));
            Assert.True(contribution.Color.IsFinite);
        }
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
