using System;
using DarkSpace.Core.Systems.MultiStar;
using Xunit;

namespace DarkSpace.Tests.Unit;

public sealed class MultiStarMechanicsTests
{
    [Theory]
    [InlineData(0.0, 0.0)]
    [InlineData(0.1, 0.0)]
    [InlineData(1.5, 0.0)]
    [InlineData(0.3, 0.2)]
    [InlineData(2.4, 0.5)]
    [InlineData(5.9, 0.9)]
    [InlineData(-1.2, 0.75)]
    [InlineData(0.001, 0.99)]
    public void KeplerSolver_SatisfiesEquationAndInverseConversions(double meanAnomaly, double eccentricity)
    {
        double eccentricAnomaly = KeplerMechanics.SolveEccentricAnomaly(meanAnomaly, eccentricity);
        Assert.InRange(eccentricAnomaly, 0.0, 2.0 * Math.PI);
        double normalizedMean = KeplerMechanics.NormalizeTwoPi(meanAnomaly);
        double residual = eccentricAnomaly - (eccentricity * Math.Sin(eccentricAnomaly)) - normalizedMean;
        Assert.True(Math.Abs(residual) < 1.0e-10, $"Невязка {residual} при e={eccentricity}");

        double trueAnomaly = KeplerMechanics.TrueAnomalyFromEccentric(eccentricAnomaly, eccentricity);
        double backToEccentric = KeplerMechanics.EccentricAnomalyFromTrue(trueAnomaly, eccentricity);
        double deltaE = KeplerMechanics.NormalizePi(backToEccentric - eccentricAnomaly);
        Assert.True(Math.Abs(deltaE) < 1.0e-9, $"Обратное преобразование E дало расхождение {deltaE}");

        double meanFromTrue = KeplerMechanics.MeanAnomalyFromTrue(trueAnomaly, eccentricity);
        double deltaM = KeplerMechanics.NormalizePi(meanFromTrue - normalizedMean);
        Assert.True(Math.Abs(deltaM) < 1.0e-9, $"Обратное преобразование M дало расхождение {deltaM}");
    }

    [Fact]
    public void KeplerSolver_InvalidInputsThrow()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => KeplerMechanics.SolveEccentricAnomaly(0.5, -0.1));
        Assert.Throws<ArgumentOutOfRangeException>(() => KeplerMechanics.SolveEccentricAnomaly(0.5, 1.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => KeplerMechanics.SolveEccentricAnomaly(0.5, 1.5));
        Assert.Throws<ArgumentOutOfRangeException>(() => KeplerMechanics.SolveEccentricAnomaly(double.NaN, 0.2));
        Assert.Throws<ArgumentOutOfRangeException>(() => KeplerMechanics.SolveEccentricAnomaly(double.PositiveInfinity, 0.2));
        Assert.Throws<ArgumentOutOfRangeException>(() => KeplerMechanics.NormalizeTwoPi(double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => KeplerMechanics.PeriodYears(0.0, 1.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => KeplerMechanics.PeriodYears(1.0, 0.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => KeplerMechanics.RadiusAu(1.0, 1.0, 0.0));
    }

    [Fact]
    public void PeriodYears_FollowsKeplerThirdLaw()
    {
        Assert.Equal(1.0, KeplerMechanics.PeriodYears(1.0, 1.0), 12);
        Assert.Equal(1.0, KeplerMechanics.PeriodYears(2.0, 8.0), 12);
        Assert.Equal(Math.Sqrt(2.0), KeplerMechanics.PeriodYears(2.0, 4.0), 12);
        Assert.Equal(8.0, KeplerMechanics.PeriodYears(4.0, 1.0), 12);
        for (double a = 0.05; a <= 50.0; a *= 3.0)
        {
            for (double mass = 0.2; mass <= 40.0; mass *= 4.0)
            {
                double period = KeplerMechanics.PeriodYears(a, mass);
                Assert.Equal(period * period, a * a * a / mass, 9);
                Assert.Equal(period * MultiStarCatalog.JulianYearSeconds, KeplerMechanics.PeriodSeconds(a, mass), 6);
            }
        }
    }

    [Fact]
    public void RelativePosition_StaysWithinPeriapsisAndApoapsis_AndMatchesPhaseConvention()
    {
        for (int index = 0; index < 24; index++)
        {
            MultiStarSystem system = MultiStarGenerator.Generate(808UL, index, forcedStarCount: index % 4 + 2);
            foreach (MultiStarOrbit orbit in system.Orbits)
            {
                double periastron = orbit.SemiMajorAxisAu * (1.0 - orbit.Eccentricity);
                double apoastron = orbit.SemiMajorAxisAu * (1.0 + orbit.Eccentricity);
                for (int sample = 0; sample < 64; sample++)
                {
                    double time = sample * orbit.PeriodSeconds / 64.0;
                    MultiStarVec3 position = KeplerMechanics.RelativePositionAu(orbit, time);
                    double radius = position.Length;
                    Assert.InRange(radius, periastron * (1.0 - 1.0e-9), apoastron * (1.0 + 1.0e-9));
                }

                // Проверка фазы: в t=0 средняя аномалия равна M0; перицентр/апоцентр достигаются в рассчитанные моменты.
                double meanAtPeriapsis = KeplerMechanics.MeanAnomalyFromTrue(0.0, orbit.Eccentricity);
                double timeToPeriapsis = KeplerMechanics.NormalizeTwoPi(meanAtPeriapsis - orbit.MeanAnomalyEpochRadians)
                    / (2.0 * Math.PI) * orbit.PeriodSeconds;
                double radiusAtPeriapsis = KeplerMechanics.RelativePositionAu(orbit, timeToPeriapsis).Length;
                Assert.True(Math.Abs(radiusAtPeriapsis - periastron) < 1.0e-8 + 1.0e-8 * orbit.SemiMajorAxisAu);

                double meanAtApoapsis = KeplerMechanics.MeanAnomalyFromTrue(Math.PI, orbit.Eccentricity);
                double timeToApoapsis = KeplerMechanics.NormalizeTwoPi(meanAtApoapsis - orbit.MeanAnomalyEpochRadians)
                    / (2.0 * Math.PI) * orbit.PeriodSeconds;
                double radiusAtApoapsis = KeplerMechanics.RelativePositionAu(orbit, timeToApoapsis).Length;
                Assert.True(Math.Abs(radiusAtApoapsis - apoastron) < 1.0e-8 + 1.0e-8 * orbit.SemiMajorAxisAu);
            }
        }
    }

    [Fact]
    public void CircularOrbit_KeepsConstantRadiusAndCorrectInclinationProjection()
    {
        var orbit = new MultiStarOrbit
        {
            Index = 0,
            Id = "AB",
            SemiMajorAxisAu = 1.0,
            Eccentricity = 0.0,
            PeriodYears = 1.0,
            MeanAnomalyEpochRadians = Math.PI * 0.5,
            ArgumentOfPeriastronRadians = 0.0,
            InclinationRadians = Math.PI * 0.5,
        };
        for (int sample = 0; sample < 32; sample++)
        {
            double time = sample * orbit.PeriodSeconds / 32.0;
            MultiStarVec3 position = KeplerMechanics.RelativePositionAu(orbit, time);
            Assert.Equal(1.0, position.Length, 10);
            Assert.Equal(0.0, position.Y, 10);
        }

        MultiStarVec3 atEpoch = KeplerMechanics.RelativePositionAu(orbit, 0.0);
        Assert.Equal(0.0, atEpoch.X, 10);
        Assert.Equal(0.0, atEpoch.Y, 10);
        Assert.Equal(1.0, atEpoch.Z, 10);
    }

    [Fact]
    public void Barycenter_IsZeroForAllGeneratedSystems()
    {
        double[] times = { 0.0, 4321.5, -98765.0, 12_345_678.0, -987_654_321.0 };
        foreach (MultiStarHierarchyKind kind in Enum.GetValues<MultiStarHierarchyKind>())
        {
            for (int index = 0; index < 5; index++)
            {
                MultiStarSystem system = MultiStarGenerator.Generate(
                    new MultiStarConfig { WorldSeed = 4242UL, SystemIndex = index, ForcedHierarchy = kind });
                foreach (double time in times)
                {
                    MultiStarVec3[] positions = KeplerMechanics.ComputeStarPositionsAu(system, time);
                    Assert.Equal(system.StarCount, positions.Length);
                    MultiStarVec3 barycenter = KeplerMechanics.ComputeBarycenterAu(system, time);
                    double scale = 1.0;
                    double weightedX = 0.0;
                    double weightedY = 0.0;
                    double weightedZ = 0.0;
                    for (int i = 0; i < system.Stars.Count; i++)
                    {
                        Assert.True(double.IsFinite(positions[i].X) && double.IsFinite(positions[i].Y) && double.IsFinite(positions[i].Z));
                        scale = Math.Max(scale, positions[i].Length);
                        weightedX += system.Stars[i].MassSolar * positions[i].X;
                        weightedY += system.Stars[i].MassSolar * positions[i].Y;
                        weightedZ += system.Stars[i].MassSolar * positions[i].Z;
                    }

                    double tolerance = 1.0e-9 * scale * system.TotalMassSolar;
                    Assert.True(barycenter.Length < tolerance, $"Барицентр {barycenter.Length} > {tolerance} для {kind}, t={time}");
                    Assert.True(Math.Abs(weightedX) < tolerance && Math.Abs(weightedY) < tolerance && Math.Abs(weightedZ) < tolerance);
                }
            }
        }
    }

    [Fact]
    public void ComputeStarPositions_InvalidHierarchyReferencesThrow()
    {
        MultiStarSystem system = MultiStarGenerator.Generate(11UL, 0, forcedStarCount: 2);
        system.Orbits[0].PrimaryIndex = 99;
        Assert.Throws<ArgumentException>(() => KeplerMechanics.ComputeStarPositionsAu(system, 0.0));
        Assert.Throws<ArgumentNullException>(() => KeplerMechanics.ComputeStarPositionsAu(null!, 0.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => KeplerMechanics.ComputeStarPositionsAu(MultiStarGenerator.Generate(11UL, 0, forcedStarCount: 2), double.NaN));
    }
}
