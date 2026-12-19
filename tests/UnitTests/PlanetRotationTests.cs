using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Orbital;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты детерминированного осевого вращения планет: наклон, сидерические/солнечные сутки,
/// приливный захват, обратное вращение и границы.
/// </summary>
public sealed class PlanetRotationTests
{
    [Fact]
    public void GenerateAll_IsDeterministic_AndCoversEveryBody()
    {
        StarSystemModel model = V2TestKit.Model(SpectralClass.G, 8, seed: 0x0B17A1UL);
        PlanetRotationSet first = PlanetRotationGenerator.GenerateAll(model);
        PlanetRotationSet second = PlanetRotationGenerator.GenerateAll(model);

        Assert.Equal(model.BodyCount, first.Count);
        for (int i = 0; i < model.BodyCount; i++)
        {
            PlanetRotationData a = first.Body(i);
            PlanetRotationData b = second.Body(i);
            Assert.Equal(a.BodyIndex, b.BodyIndex);
            Assert.Equal(a.Type, b.Type);
            Assert.Equal(a.ObliquityDegrees, b.ObliquityDegrees);
            Assert.Equal(a.RotationPeriodSeconds, b.RotationPeriodSeconds);
            Assert.Equal(a.EpochRotationRadians, b.EpochRotationRadians);
            Assert.Equal(a.AxisAzimuthRadians, b.AxisAzimuthRadians);
            Assert.Equal(a.SolarDaySeconds, b.SolarDaySeconds);
            Assert.Equal(a.TidallyLocked, b.TidallyLocked);
            Assert.Equal(a.Seed, b.Seed);
        }
    }

    [Fact]
    public void GeneratedRotations_RespectPhysicalRanges()
    {
        foreach (SpectralClass star in new[] { SpectralClass.G, SpectralClass.M, SpectralClass.O })
        {
            StarSystemModel model = V2TestKit.Model(star, 10, seed: 0x51A7UL);
            PlanetRotationSet rotations = PlanetRotationGenerator.GenerateAll(model);
            for (int i = 0; i < rotations.Count; i++)
            {
                PlanetRotationData rotation = rotations.Body(i);
                Assert.InRange(rotation.ObliquityDegrees, PlanetRotationGenerator.MinObliquityDegrees, PlanetRotationGenerator.MaxObliquityDegrees);
                Assert.True(rotation.RotationPeriodSeconds > 0.0);
                Assert.True(rotation.RotationPeriodPhysicalHours >= 4.0, $"{star} тело {i}: сутки {rotation.RotationPeriodPhysicalHours:F2} ч слишком быстрые.");
                Assert.True(rotation.RotationPeriodPhysicalHours <= 6000.0, $"{star} тело {i}: сутки {rotation.RotationPeriodPhysicalHours:F2} ч слишком медленные.");
                Assert.InRange(rotation.SpinAxis.Length, 1.0 - 1e-12, 1.0 + 1e-12);
                Assert.True(rotation.RotationRateRadiansPerSecond > 0.0);
                if (rotation.TidallyLocked)
                {
                    Assert.Equal(rotation.OrbitalPeriodSeconds, rotation.RotationPeriodSeconds, precision: 12);
                    Assert.Equal(double.PositiveInfinity, rotation.SolarDaySeconds);
                }
                else
                {
                    Assert.True(double.IsFinite(rotation.SolarDaySeconds) && rotation.SolarDaySeconds > 0.0);
                }
            }
        }
    }

    [Fact]
    public void RotationAngle_AdvancesByFullTurnPerSiderealPeriod_AndWraps()
    {
        var rotation = PlanetRotationGenerator.Generate(
            0,
            PlanetType.Oceanic,
            planetSeed: 12345UL,
            orbitalPeriodSeconds: 600.0,
            semiMajorAxisAu: 1.0);

        double atZero = rotation.RotationAngleAt(0.0);
        Assert.Equal(rotation.EpochRotationRadians, atZero, precision: 12);
        V2TestKit.Close(atZero, rotation.RotationAngleAt(rotation.RotationPeriodSeconds), 1e-9);
        V2TestKit.Close(atZero, rotation.RotationAngleAt(rotation.RotationPeriodSeconds * 1000.0), 1e-8);
        Assert.InRange(rotation.RotationAngleAt(-rotation.RotationPeriodSeconds * 3.25), 0.0, Math.Tau);
    }

    [Fact]
    public void SolarDay_UsesSpinProjection_AndHandlesProgradeRetrogradeAndLock()
    {
        const double orbitalPeriod = 600.0;
        double prograde = PlanetRotationGenerator.ComputeSolarDaySeconds(0.0, 1.0, orbitalPeriod);
        Assert.True(prograde > 1.0, "Для прямого вращения солнечные сутки длиннее сидерических.");
        V2TestKit.Close(1.0 / ((1.0 / 1.0) - (1.0 / orbitalPeriod)), prograde, 1e-9);

        double retrograde = PlanetRotationGenerator.ComputeSolarDaySeconds(180.0, 1.0, orbitalPeriod);
        Assert.True(retrograde < 1.0, "Для обратного вращения солнечные сутки короче сидерических.");
        V2TestKit.Close(1.0 / ((1.0 / 1.0) + (1.0 / orbitalPeriod)), retrograde, 1e-9);

        Assert.Equal(double.PositiveInfinity, PlanetRotationGenerator.ComputeSolarDaySeconds(0.0, orbitalPeriod, orbitalPeriod));
        V2TestKit.Close(orbitalPeriod * 0.5, PlanetRotationGenerator.ComputeSolarDaySeconds(180.0, orbitalPeriod, orbitalPeriod), 1e-9);
    }

    [Fact]
    public void ClosePlanet_IsTidallyLocked_WithZeroTiltAndInfiniteSolarDay()
    {
        PlanetRotationData rotation = PlanetRotationGenerator.Generate(
            2,
            PlanetType.Rocky,
            planetSeed: 98765UL,
            orbitalPeriodSeconds: 42.0,
            semiMajorAxisAu: 0.2,
            meanAnomalyAtEpoch: 1.234);

        Assert.True(rotation.TidallyLocked);
        Assert.Equal(0.0, rotation.ObliquityDegrees);
        Assert.Equal(42.0, rotation.RotationPeriodSeconds, precision: 12);
        Assert.Equal(double.PositiveInfinity, rotation.SolarDaySeconds);
        Assert.Equal(1.234, rotation.EpochRotationRadians, precision: 12);
    }

    [Fact]
    public void ExtremeObliquity_IsReportedAsRetrograde()
    {
        var rotation = new PlanetRotationData(
            0,
            PlanetType.Rocky,
            177.4,
            100.0,
            0.0,
            0.0,
            600.0,
            PlanetRotationGenerator.ComputeSolarDaySeconds(177.4, 100.0, 600.0),
            false,
            1UL);

        Assert.True(rotation.IsRetrograde);
        Assert.True(rotation.SpinAxis.Z < 0.0);

        var upright = rotation with { ObliquityDegrees = 23.4 };
        Assert.False(upright.IsRetrograde);
        Assert.True(upright.SpinAxis.Z > 0.0);
    }

    [Fact]
    public void Generate_InvalidArguments_Throw()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => PlanetRotationGenerator.Generate(-1, PlanetType.Rocky, 1UL, 600.0, 1.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => PlanetRotationGenerator.Generate(0, PlanetType.Rocky, 1UL, 0.0, 1.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => PlanetRotationGenerator.Generate(0, PlanetType.Rocky, 1UL, double.NaN, 1.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => PlanetRotationGenerator.Generate(0, PlanetType.Rocky, 1UL, 600.0, 0.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => PlanetRotationGenerator.Generate(0, PlanetType.Rocky, 1UL, 600.0, 1.0, double.NaN));
        Assert.Throws<ArgumentNullException>(() => PlanetRotationGenerator.Generate(null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => PlanetRotationGenerator.ComputeSolarDaySeconds(0.0, 0.0, 600.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => PlanetRotationGenerator.ComputeSolarDaySeconds(0.0, 1.0, 0.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => PlanetRotationGenerator.ComputeSolarDaySeconds(double.NaN, 1.0, 600.0));
    }

    [Fact]
    public void RotationSet_OutOfRange_Throws()
    {
        PlanetRotationSet set = PlanetRotationGenerator.GenerateAll(V2TestKit.Model(SpectralClass.G, 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => set.Body(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => set.Body(set.Count));
        Assert.Throws<ArgumentNullException>(() => new PlanetRotationSet(null!));
    }
}