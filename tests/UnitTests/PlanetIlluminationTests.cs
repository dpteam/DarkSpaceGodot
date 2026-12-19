using DarkSpace.Core.Data;
using DarkSpace.Core.Lighting;
using DarkSpace.Core.Systems.Orbital;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты геометрии день/ночь: подсолнечная точка, высота светила, терминатор, местное время,
/// сезоны и низкодетальная карта освещения.
/// </summary>
public sealed class PlanetIlluminationTests
{
    private static PlanetRotationData Upright(double obliquityDegrees = 0.0, double azimuth = 0.0, double period = 600.0)
        => new(
            0,
            PlanetType.Rocky,
            obliquityDegrees,
            1.0,
            0.0,
            azimuth,
            period,
            PlanetRotationGenerator.ComputeSolarDaySeconds(obliquityDegrees, 1.0, period),
            false,
            1UL);

    [Fact]
    public void ZeroTilt_SubsolarPointHasNoonAndAntipodeHasMidnight()
    {
        PlanetRotationData rotation = Upright();
        Vector3D planet = new(1.0, 0.0, 0.0);

        Assert.Equal(0.0, PlanetIllumination.SubsolarLatitudeDegrees(rotation, planet), precision: 10);
        V2TestKit.Close(180.0, PlanetIllumination.SubsolarLongitudeDegrees(rotation, planet, 0.0), 1e-9);
        V2TestKit.Close(90.0, PlanetIllumination.SolarElevationDegrees(rotation, planet, 0.0, 0.0, 180.0), 1e-9);
        V2TestKit.Close(-90.0, PlanetIllumination.SolarElevationDegrees(rotation, planet, 0.0, 0.0, 0.0), 1e-9);
        Assert.Equal(1.0, PlanetIllumination.DayFactorAt(rotation, planet, 0.0, 0.0, 180.0), precision: 9);
        Assert.Equal(0.0, PlanetIllumination.DayFactorAt(rotation, planet, 0.0, 0.0, 0.0), precision: 9);
        Assert.Equal(DayPhase.Day, PlanetIllumination.PhaseAt(rotation, planet, 0.0, 0.0, 180.0));
        Assert.Equal(DayPhase.Night, PlanetIllumination.PhaseAt(rotation, planet, 0.0, 0.0, 0.0));
    }

    [Fact]
    public void LocalSolarTime_IsNoonAtSubsolarLongitude_AndWraps()
    {
        PlanetRotationData rotation = Upright();
        Vector3D planet = new(1.0, 0.0, 0.0);

        V2TestKit.Close(12.0, PlanetIllumination.LocalSolarTimeHours(rotation, planet, 0.0, 180.0), 1e-9);
        V2TestKit.Close(0.0, PlanetIllumination.LocalSolarTimeHours(rotation, planet, 0.0, 0.0), 1e-9);
        V2TestKit.Close(6.0, PlanetIllumination.LocalSolarTimeHours(rotation, planet, 0.0, 90.0), 1e-9);

        for (int i = 0; i < 36; i++)
        {
            double hours = PlanetIllumination.LocalSolarTimeHours(rotation, planet, i * 13.7, i * 11.0);
            Assert.InRange(hours, 0.0, 24.0);
        }
    }

    [Fact]
    public void TiltedAxis_MovesSubsolarLatitudeToObliquity_AndProducesSeasons()
    {
        const double obliquity = 23.4;
        PlanetRotationData rotation = Upright(obliquity);
        Vector3D northSummer = new(-1.0, 0.0, 0.0);
        Vector3D northWinter = new(1.0, 0.0, 0.0);
        Vector3D spring = new(0.0, 1.0, 0.0);
        Vector3D autumn = new(0.0, -1.0, 0.0);

        V2TestKit.Close(obliquity, PlanetIllumination.SubsolarLatitudeDegrees(rotation, northSummer), 1e-9);
        V2TestKit.Close(-obliquity, PlanetIllumination.SubsolarLatitudeDegrees(rotation, northWinter), 1e-9);
        Assert.Equal(PlanetSeason.Summer, PlanetIllumination.NorthernSeason(rotation, northSummer));
        Assert.Equal(PlanetSeason.Winter, PlanetIllumination.NorthernSeason(rotation, northWinter));
        Assert.Equal(PlanetSeason.Spring, PlanetIllumination.NorthernSeason(rotation, spring));
        Assert.Equal(PlanetSeason.Autumn, PlanetIllumination.NorthernSeason(rotation, autumn));

        // Полярный день: при подсолнечной широте +23.4° на широте +66.6° Солнце не заходит.
        double polarNoon = PlanetIllumination.SolarElevationDegrees(rotation, northSummer, 0.0, 66.6, 180.0);
        Assert.True(polarNoon > 0.0, $"Полярный день: высота {polarNoon:F3}° должна быть > 0.");
        Assert.Equal(1.0, PlanetIllumination.DayFactorAt(rotation, northSummer, 0.0, 90.0, 0.0), precision: 6);
        Assert.Equal(0.0, PlanetIllumination.DayFactorAt(rotation, northSummer, 0.0, -90.0, 0.0), precision: 6);
    }

    [Fact]
    public void SmallTilt_HasNoExpressedSeasons()
    {
        PlanetRotationData rotation = Upright(0.5);
        Assert.Equal(PlanetSeason.None, PlanetIllumination.NorthernSeason(rotation, new Vector3D(-1.0, 0.0, 0.0)));
    }

    [Fact]
    public void SurfaceNormal_IsUnitAndRotatesWithSiderealPeriod()
    {
        PlanetRotationData rotation = Upright();
        Vector3D start = PlanetIllumination.SurfaceNormal(rotation, 0.0, 12.0, 34.0);
        Vector3D after = PlanetIllumination.SurfaceNormal(rotation, rotation.RotationPeriodSeconds, 12.0, 34.0);

        Assert.InRange(start.Length, 1.0 - 1e-12, 1.0 + 1e-12);
        V2TestKit.Close(start.X, after.X, 1e-9);
        V2TestKit.Close(start.Y, after.Y, 1e-9);
        V2TestKit.Close(start.Z, after.Z, 1e-9);

        // Через половину сидерических суток та же точка смотрит в противоположную сторону.
        Vector3D half = PlanetIllumination.SurfaceNormal(rotation, rotation.RotationPeriodSeconds * 0.5, 12.0, 34.0);
        V2TestKit.Close(-start.X, half.X, 2e-3);
        V2TestKit.Close(-start.Y, half.Y, 2e-3);
    }

    [Fact]
    public void DayNightGrid_IsDeterministic_AndHalfLitForUprightPlanet()
    {
        PlanetRotationData rotation = Upright();
        Vector3D planet = new(1.0, 0.0, 0.0);
        PlanetDayNightGrid first = PlanetIllumination.BuildDayNightGrid(rotation, planet, 0.0, 36, 18);
        PlanetDayNightGrid second = PlanetIllumination.BuildDayNightGrid(rotation, planet, 0.0, 36, 18);

        Assert.Equal(36, first.Width);
        Assert.Equal(18, first.Height);
        Assert.InRange(first.IlluminatedFraction01, 0.45, 0.55);
        V2TestKit.Close(0.0, first.SubsolarLatitudeDegrees, 1e-9);
        for (int row = 0; row < first.Height; row++)
        {
            for (int column = 0; column < first.Width; column++)
            {
                Assert.Equal(first.Cell(row, column), second.Cell(row, column));
                Assert.InRange(first.Cell(row, column), 0.0, 1.0);
            }
        }

        // Долгота 180° — подсолнечная сторона, 0° — ночная.
        Assert.True(first.Cell(8, 18) > 0.9);
        Assert.True(first.Cell(8, 0) < 0.1);
        Assert.Throws<ArgumentOutOfRangeException>(() => first.Cell(-1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => first.Cell(0, first.Width));
    }

    [Fact]
    public void MapSunDirection_IsUnitAndPointsAtStarInMapPlane()
    {
        Vector2D direction = PlanetIllumination.MapSunDirection(new Vector3D(0.0, 2.0, 0.3));
        V2TestKit.Close(0.0, direction.X, 1e-12);
        V2TestKit.Close(-1.0, direction.Y, 1e-12);

        Vector2D origin = PlanetIllumination.MapSunDirection(Vector3D.Zero);
        V2TestKit.Close(1.0, origin.Length, 1e-12);
    }

    [Fact]
    public void InvalidArguments_Throw()
    {
        Assert.Throws<ArgumentNullException>(() => PlanetIllumination.SurfaceNormal(null!, 0.0, 0.0, 0.0));
        Assert.Throws<ArgumentNullException>(() => PlanetIllumination.SubsolarLatitudeDegrees(null!, Vector3D.Zero));
        Assert.Throws<ArgumentNullException>(() => PlanetIllumination.NorthernSeason(null!, Vector3D.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => PlanetIllumination.BuildDayNightGrid(Upright(), new Vector3D(1, 0, 0), 0.0, 0, 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => PlanetIllumination.BuildDayNightGrid(Upright(), new Vector3D(1, 0, 0), 0.0, 10, 0));
        Assert.Throws<ArgumentException>(() => new PlanetDayNightGrid(2, 2, new double[3], 0, 0, 0.5));
        Assert.Throws<ArgumentNullException>(() => new PlanetDayNightGrid(2, 2, null!, 0, 0, 0.5));
    }
}