using System;
using DarkSpace.Core.Navigation;
using DarkSpace.Core.UI;
using DarkSpace.Core.UniverseMap;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Юнит-тесты формулы длительности гиперпрыжка: минута крейсера на 1000 св. лет для обычного
/// привода, ускорение апгрейдами, креативный ~1 с, зажимы, щадящий профиль и санитизация.
/// </summary>
public sealed class HyperjumpDurationTests
{
    private const double Tolerance = 1e-6;

    [Fact]
    public void StandardDrive_ThousandLightYears_IsAboutOneMinuteCruise()
    {
        HyperjumpDuration duration = HyperjumpDuration.For(1000.0, JumpTech.Standard, creative: false);

        Assert.Equal(1000.0, duration.DistanceLy, 6);
        Assert.Equal(60.0f, duration.CruiseSeconds, 3);
        // Полная длительность = крейсер плюс короткие фазы раскрутки/разгона/торможения/вспышки.
        Assert.InRange(duration.TotalSeconds, 63.0f, 66.0f);
        Assert.Equal(16.0, duration.CruiseLyPerSecond, 6);
        Assert.True(duration.IsValid);
    }

    [Fact]
    public void CruiseDuration_ScalesLinearlyWithDistance()
    {
        HyperjumpDuration near = HyperjumpDuration.For(1000.0, JumpTech.Standard, creative: false);
        HyperjumpDuration far = HyperjumpDuration.For(2000.0, JumpTech.Standard, creative: false);

        Assert.Equal(2.0 * near.CruiseSeconds, far.CruiseSeconds, 3);
        Assert.Equal(2.0 * near.TotalSeconds - (near.SpoolSeconds + near.AccelSeconds + near.DecelSeconds
            + near.FlashSeconds), far.TotalSeconds, 3);
    }

    [Fact]
    public void BetterDrive_ShortensCruiseForSameDistance()
    {
        HyperjumpDuration standard = HyperjumpDuration.For(1000.0, JumpTech.Standard, creative: false);
        HyperjumpDuration lightCheat = HyperjumpDuration.For(1000.0, JumpTech.PartialLightCheat, creative: false);
        HyperjumpDuration physicsHack = HyperjumpDuration.For(1000.0, JumpTech.PhysicsHack, creative: false);

        Assert.True(standard.CruiseSeconds > lightCheat.CruiseSeconds);
        Assert.True(lightCheat.CruiseSeconds > physicsHack.CruiseSeconds);
        Assert.Equal(24.0f, lightCheat.CruiseSeconds, 3);
        Assert.Equal(1.2f, physicsHack.CruiseSeconds, 3);
        Assert.True(standard.TotalSeconds > lightCheat.TotalSeconds);
        Assert.True(lightCheat.TotalSeconds > physicsHack.TotalSeconds);
    }

    [Fact]
    public void DriveRate_MatchesDocumentedMultipliers()
    {
        Assert.Equal(1.0, HyperjumpDuration.DriveMultiplier(JumpTech.Standard), 9);
        Assert.Equal(HyperjumpDuration.LightCheatDriveMultiplier,
            HyperjumpDuration.DriveMultiplier(JumpTech.PartialLightCheat), 9);
        Assert.Equal(HyperjumpDuration.PhysicsHackDriveMultiplier,
            HyperjumpDuration.DriveMultiplier(JumpTech.PhysicsHack), 9);
        Assert.Equal(1000.0 / 60.0, HyperjumpDuration.RateLyPerSecond(JumpTech.Standard), 9);
        Assert.Equal(50.0,
            HyperjumpDuration.RateLyPerSecond(JumpTech.PhysicsHack)
                / HyperjumpDuration.RateLyPerSecond(JumpTech.Standard),
            9);
        // Неизвестный/неопределённый привод безопасно трактуется как обычный.
        Assert.Equal(1.0, HyperjumpDuration.DriveMultiplier((JumpTech)999), 9);
    }

    [Fact]
    public void Creative_UsesFixedShortVisual_RegardlessOfDistance()
    {
        HyperjumpDuration near = HyperjumpDuration.For(10.0, JumpTech.Standard, creative: true);
        HyperjumpDuration far = HyperjumpDuration.For(5_000_000.0, JumpTech.PhysicsHack, creative: true);

        Assert.True(near.Creative);
        Assert.True(far.Creative);
        Assert.Equal(HyperjumpDuration.CreativeTotalSeconds, near.TotalSeconds, 4);
        Assert.Equal(HyperjumpDuration.CreativeTotalSeconds, far.TotalSeconds, 4);
        Assert.InRange(near.TotalSeconds, 0.9f, 1.1f);
        Assert.Equal(10.0, near.DistanceLy, 6);
        Assert.Equal(5_000_000.0, far.DistanceLy, 3);
    }

    [Fact]
    public void ZeroAndInvalidDistance_StillProduceMinimalVisual()
    {
        HyperjumpDuration zero = HyperjumpDuration.For(0.0, JumpTech.Standard, creative: false);
        HyperjumpDuration negative = HyperjumpDuration.For(-500.0, JumpTech.Standard, creative: false);
        HyperjumpDuration notANumber = HyperjumpDuration.For(double.NaN, JumpTech.Standard, creative: false);
        HyperjumpDuration infinity = HyperjumpDuration.For(
            double.PositiveInfinity,
            JumpTech.PhysicsHack,
            creative: false);

        Assert.Equal(HyperjumpDuration.MinCruiseSeconds, zero.CruiseSeconds, 4);
        Assert.Equal(0.0, zero.DistanceLy, 9);
        Assert.Equal(zero.TotalSeconds, negative.TotalSeconds, 4);
        Assert.Equal(zero.TotalSeconds, notANumber.TotalSeconds, 4);
        Assert.Equal(zero.TotalSeconds, infinity.TotalSeconds, 4);
        Assert.True(zero.IsValid);
    }

    [Fact]
    public void VeryLongDistance_IsCappedAndSkippableByDesign()
    {
        HyperjumpDuration standard = HyperjumpDuration.For(10_000_000.0, JumpTech.Standard, creative: false);
        HyperjumpDuration physics = HyperjumpDuration.For(25_000_000.0, JumpTech.PhysicsHack, creative: false);

        Assert.Equal(HyperjumpDuration.MaxCruiseSeconds, standard.CruiseSeconds, 4);
        Assert.Equal(HyperjumpDuration.MaxCruiseSeconds, physics.CruiseSeconds, 4);
        Assert.InRange(standard.TotalSeconds, 150.0f, 160.0f);
    }

    [Fact]
    public void CruiseDuration_IsMonotonicInDistance()
    {
        double previous = -1.0;
        double[] distances = { 1.0, 10.0, 100.0, 1000.0, 10_000.0, 1_000_000.0 };
        foreach (double distance in distances)
        {
            HyperjumpDuration duration = HyperjumpDuration.For(distance, JumpTech.Standard, creative: false);
            Assert.True(duration.CruiseSeconds + Tolerance >= previous);
            previous = duration.CruiseSeconds;
        }
    }

    [Fact]
    public void LowSpecProfile_ShortensPhasesButKeepsCruiseDistance()
    {
        HyperjumpDuration normal = HyperjumpDuration.For(1000.0, JumpTech.Standard, creative: false);
        HyperjumpDuration lowSpec = HyperjumpDuration.For(1000.0, JumpTech.Standard, creative: false, lowSpec: true);

        Assert.True(lowSpec.LowSpec);
        Assert.Equal(normal.CruiseSeconds, lowSpec.CruiseSeconds, 4);
        Assert.True(lowSpec.TotalSeconds < normal.TotalSeconds);
        Assert.True(lowSpec.SpoolSeconds < normal.SpoolSeconds);
        Assert.True(lowSpec.AccelSeconds < normal.AccelSeconds);
        Assert.True(lowSpec.IsValid);
    }

    [Fact]
    public void Sanitize_ReplacesNonFinitePhasesAndKeepsDurationPositive()
    {
        var broken = new HyperjumpDuration
        {
            DistanceLy = double.NaN,
            Drive = JumpTech.Standard,
            SpoolSeconds = float.NaN,
            AccelSeconds = -5.0f,
            CruiseSeconds = float.PositiveInfinity,
            DecelSeconds = 0.0f,
            FlashSeconds = 0.0f,
        };

        HyperjumpDuration sanitized = HyperjumpDuration.Sanitize(broken);

        Assert.True(sanitized.IsValid);
        Assert.Equal(0.0, sanitized.DistanceLy, 9);
        Assert.Equal(HyperjumpDuration.NormalSpoolSeconds, sanitized.SpoolSeconds, 4);
        Assert.Equal(HyperjumpDuration.MinCruiseSeconds, sanitized.CruiseSeconds, 4);
        Assert.Equal(0.0f, sanitized.AccelSeconds, 4);
        Assert.True(sanitized.TotalSeconds > 0.0f);
    }

    [Fact]
    public void Sanitize_EmptyDurationFallsBackToCreativeProfile()
    {
        HyperjumpDuration sanitized = HyperjumpDuration.Sanitize(default);

        Assert.True(sanitized.IsValid);
        Assert.Equal(HyperjumpDuration.CreativeTotalSeconds, sanitized.TotalSeconds, 4);
    }

    [Fact]
    public void HyperjumpDistance_SameSystemIsZero_AndDifferentSystemsAreDeterministic()
    {
        const ulong seed = 0x5EED_1234_ABCDUL;

        Assert.Equal(0.0, HyperjumpDistance.Between(seed, 0, 0, 0, 0), 9);
        double first = HyperjumpDistance.Between(seed, 0, 0, 0, 1);
        double second = HyperjumpDistance.Between(seed, 0, 0, 0, 1);
        Assert.True(first > 0.0);
        Assert.Equal(first, second, 9);
        Assert.True(HyperjumpDistance.TrySystemPosition(seed, 0, 1, out var position));
        Assert.True(double.IsFinite(position.X) && double.IsFinite(position.Y) && double.IsFinite(position.Z));
    }

    [Fact]
    public void HyperjumpDistance_InvalidIndicesReturnZero()
    {
        const ulong seed = 0x5EED_1234_ABCDUL;

        Assert.Equal(0.0, HyperjumpDistance.Between(seed, -1, 0, 0, 1), 9);
        Assert.Equal(0.0, HyperjumpDistance.Between(seed, 0, 0, UniverseMapConfig.GalaxyCount, 1), 9);
        Assert.Equal(0.0, HyperjumpDistance.Between(seed, 0, 0, 0, int.MaxValue), 9);
        Assert.False(HyperjumpDistance.TrySystemPosition(seed, -1, 0, out _));
        Assert.False(HyperjumpDistance.TrySystemPosition(seed, 0, -1, out _));
    }

    [Fact]
    public void HyperjumpText_FormatsCounterClockAndPhase()
    {
        Assert.Equal("12 345 св. лет", HyperjumpText.Distance(12_345.0));
        Assert.Equal("500 / 1 000 св. лет", HyperjumpText.Counter(500.0, 1000.0));
        Assert.Equal("0 / 1 000 св. лет", HyperjumpText.Counter(-50.0, 1000.0));
        Assert.Equal("12.3 св. лет", HyperjumpText.Distance(12.34));
        Assert.Equal("1:04", HyperjumpText.Clock(64.0));
        Assert.Equal("1:01:01", HyperjumpText.Clock(3661.0));
        Assert.Equal("0:00", HyperjumpText.Clock(double.NaN));
        Assert.Equal("СВЕРХСВЕТОВОЙ КОРИДОР", HyperjumpText.PhaseLabel(HyperjumpPhase.Cruising));
        Assert.Equal("ГОТОВ", HyperjumpText.PhaseLabel(HyperjumpPhase.Idle));
        Assert.Equal("ПРИВОД ×2.5", HyperjumpText.DriveLabel(2.5));
        Assert.Equal("ПРИВОД ×50", HyperjumpText.DriveLabel(50.0));
    }
}