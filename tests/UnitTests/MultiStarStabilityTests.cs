using System;
using DarkSpace.Core.Systems.MultiStar;
using Xunit;

namespace DarkSpace.Tests.Unit;

public sealed class MultiStarStabilityTests
{
    [Fact]
    public void GeneratedSystems_AreDynamicallyStable_ForAllHierarchies()
    {
        foreach (MultiStarHierarchyKind kind in Enum.GetValues<MultiStarHierarchyKind>())
        {
            for (int index = 0; index < 25; index++)
            {
                MultiStarSystem system = MultiStarGenerator.Generate(new MultiStarConfig
                {
                    WorldSeed = 13579UL,
                    SystemIndex = index,
                    ForcedHierarchy = kind,
                });
                MultiStarStabilityReport report = MultiStarStability.Validate(system);
                Assert.True(report.IsStable, $"{kind} #{index}: Warning={report.WarningCount}, Error={report.ErrorCount}, code={(report.Warnings.Count > 0 ? report.Warnings[0].Code.ToString() : "none")}");
                Assert.False(report.HasWarnings);
                Assert.False(report.HasErrors);
                Assert.Equal(0, report.ErrorCount);
                Assert.Equal(0, report.WarningCount);
            }
        }
    }

    [Fact]
    public void PerturbedOuterOrbit_ProducesHierarchyTooTightAndCrossingWarnings()
    {
        MultiStarSystem system = MultiStarGenerator.Generate(new MultiStarConfig
        {
            WorldSeed = 42UL,
            SystemIndex = 5,
            ForcedHierarchy = MultiStarHierarchyKind.TrinaryChain,
        });
        Assert.Equal(2, system.Orbits.Count);
        MultiStarOrbit inner = system.Orbits[0];
        MultiStarOrbit root = system.Orbits[1];
        root.SemiMajorAxisAu = inner.SemiMajorAxisAu * 0.5;
        root.PeriodYears = KeplerMechanics.PeriodYears(root.SemiMajorAxisAu, root.TotalMassSolar);

        MultiStarStabilityReport report = MultiStarStability.Validate(system);
        Assert.False(report.IsStable);
        Assert.True(report.Has(MultiStarStabilityCode.HierarchyTooTight));
        Assert.True(report.Has(MultiStarStabilityCode.OrbitCrossing));
        Assert.Contains(report.Warnings, w => w.Code == MultiStarStabilityCode.HierarchyTooTight && w.Scope == inner.Id);
    }

    [Fact]
    public void PerturbedElement_ProducesExtremeEccentricityAndCollisionWarnings()
    {
        MultiStarSystem system = MultiStarGenerator.Generate(42UL, 5, forcedStarCount: 2);
        MultiStarOrbit orbit = system.Orbits[0];
        orbit.Eccentricity = 0.95;
        MultiStarStabilityReport extreme = MultiStarStability.Validate(system);
        Assert.True(extreme.Has(MultiStarStabilityCode.ExtremeEccentricity));
        Assert.False(extreme.IsStable);

        MultiStarSystem collisionSystem = MultiStarGenerator.Generate(42UL, 5, forcedStarCount: 2);
        MultiStarOrbit collisionOrbit = collisionSystem.Orbits[0];
        double radiusSumAu = collisionSystem.Stars[collisionOrbit.PrimaryIndex].RadiusAu + collisionSystem.Stars[collisionOrbit.SecondaryIndex].RadiusAu;
        collisionOrbit.Eccentricity = 0.0;
        collisionOrbit.SemiMajorAxisAu = radiusSumAu * 0.5;
        collisionOrbit.PeriodYears = KeplerMechanics.PeriodYears(collisionOrbit.SemiMajorAxisAu, collisionOrbit.TotalMassSolar);
        MultiStarStabilityReport collision = MultiStarStability.Validate(collisionSystem);
        Assert.True(collision.Has(MultiStarStabilityCode.StellarCollision));
        Assert.False(collision.IsStable);
    }

    [Fact]
    public void ContactBinary_IsInfoOnly_AndDoesNotMakeSystemUnstable()
    {
        MultiStarSystem system = MultiStarGenerator.Generate(42UL, 5, forcedStarCount: 2);
        MultiStarOrbit orbit = system.Orbits[0];
        double radiusSumAu = system.Stars[orbit.PrimaryIndex].RadiusAu + system.Stars[orbit.SecondaryIndex].RadiusAu;
        orbit.Eccentricity = 0.0;
        orbit.SemiMajorAxisAu = radiusSumAu * 1.1;
        orbit.PeriodYears = KeplerMechanics.PeriodYears(orbit.SemiMajorAxisAu, orbit.TotalMassSolar);
        MultiStarStabilityReport report = MultiStarStability.Validate(system);
        Assert.True(report.Has(MultiStarStabilityCode.ContactBinary));
        Assert.True(report.InfoCount >= 1);
        Assert.False(report.HasWarnings);
        Assert.True(report.IsStable);
    }

    [Fact]
    public void HighMutualInclination_ProducesWarning()
    {
        MultiStarSystem system = MultiStarGenerator.Generate(new MultiStarConfig
        {
            WorldSeed = 42UL,
            SystemIndex = 5,
            ForcedHierarchy = MultiStarHierarchyKind.TrinaryChain,
        });
        system.Orbits[0].InclinationRadians = Math.PI * 0.5;
        system.Orbits[1].InclinationRadians = 0.1;
        MultiStarStabilityReport report = MultiStarStability.Validate(system);
        Assert.True(report.Has(MultiStarStabilityCode.HighMutualInclination));
        Assert.False(report.IsStable);
    }

    [Fact]
    public void InvalidInputs_ProduceErrorsAndThrow()
    {
        Assert.Throws<ArgumentNullException>(() => MultiStarStability.Validate(null!));

        MultiStarSystem badStar = MultiStarGenerator.Generate(9UL, 1, forcedStarCount: 2);
        badStar.Stars[0].MassSolar = -1.0;
        MultiStarStabilityReport starReport = MultiStarStability.Validate(badStar);
        Assert.True(starReport.HasErrors);
        Assert.Contains(starReport.Warnings, w => w.Code == MultiStarStabilityCode.InvalidStar && w.Severity == MultiStarStabilitySeverity.Error);

        MultiStarSystem badOrbit = MultiStarGenerator.Generate(9UL, 1, forcedStarCount: 2);
        badOrbit.Orbits[0].SemiMajorAxisAu = -1.0;
        MultiStarStabilityReport orbitReport = MultiStarStability.Validate(badOrbit);
        Assert.True(orbitReport.HasErrors);
        Assert.Contains(orbitReport.Warnings, w => w.Code == MultiStarStabilityCode.InvalidOrbit && w.Severity == MultiStarStabilitySeverity.Error);

        MultiStarSystem badPeriod = MultiStarGenerator.Generate(9UL, 1, forcedStarCount: 2);
        badPeriod.Orbits[0].PeriodYears *= 1.5;
        MultiStarStabilityReport periodReport = MultiStarStability.Validate(badPeriod);
        Assert.True(periodReport.Has(MultiStarStabilityCode.KeplerMismatch));
        Assert.False(periodReport.IsStable);

        MultiStarSystem noRoot = MultiStarGenerator.Generate(9UL, 1, forcedStarCount: 2);
        noRoot.Orbits[0].ParentOrbitIndex = 0;
        MultiStarStabilityReport rootReport = MultiStarStability.Validate(noRoot);
        Assert.True(rootReport.HasErrors);
        Assert.Contains(rootReport.Warnings, w => w.Code == MultiStarStabilityCode.InvalidOrbit && w.Scope == "system");

        MultiStarSystem empty = new();
        MultiStarStabilityReport emptyReport = MultiStarStability.Validate(empty);
        Assert.True(emptyReport.HasErrors);
    }

    [Fact]
    public void Validation_IsDeterministicAndSortedByScope()
    {
        MultiStarSystem system = MultiStarGenerator.Generate(new MultiStarConfig
        {
            WorldSeed = 4242UL,
            SystemIndex = 3,
            ForcedHierarchy = MultiStarHierarchyKind.QuadrupleDoublePair,
        });
        system.Orbits[0].Eccentricity = 0.93;
        system.Orbits[1].Eccentricity = 0.91;
        system.Orbits[2].SemiMajorAxisAu = system.Orbits[0].SemiMajorAxisAu * 0.4;
        system.Orbits[2].PeriodYears = KeplerMechanics.PeriodYears(system.Orbits[2].SemiMajorAxisAu, system.Orbits[2].TotalMassSolar);

        MultiStarStabilityReport first = MultiStarStability.Validate(system);
        MultiStarStabilityReport second = MultiStarStability.Validate(system);
        Assert.Equal(first.Warnings.Count, second.Warnings.Count);
        Assert.True(first.Warnings.Count >= 3);
        for (int i = 0; i < first.Warnings.Count; i++)
        {
            Assert.Equal(first.Warnings[i].Code, second.Warnings[i].Code);
            Assert.Equal(first.Warnings[i].Scope, second.Warnings[i].Scope);
            Assert.Equal(first.Warnings[i].Severity, second.Warnings[i].Severity);
            Assert.Equal(first.Warnings[i].Measured, second.Warnings[i].Measured);
            if (i > 0)
            {
                Assert.True(string.CompareOrdinal(first.Warnings[i - 1].Scope, first.Warnings[i].Scope) <= 0);
            }
        }

        Assert.False(first.IsStable);
    }

    [Fact]
    public void HierarchyThreshold_IsPositiveAndGrowsWithMassRatioAndEccentricity()
    {
        double baseRatio = MultiStarStability.HierarchyThresholdRatio(1.0, 1.0, 0.0, 0.0);
        Assert.Equal(2.8 * Math.Pow(2.0, 0.4), baseRatio, 10);
        Assert.True(MultiStarStability.HierarchyThresholdRatio(2.0, 1.0, 0.0, 0.0) > baseRatio);
        Assert.True(MultiStarStability.HierarchyThresholdRatio(1.0, 1.0, 0.3, 0.0) > baseRatio);
        Assert.True(MultiStarStability.HierarchyThresholdRatio(1.0, 1.0, 0.0, 1.0) < baseRatio);
        Assert.True(double.IsPositiveInfinity(MultiStarStability.HierarchyThresholdRatio(0.0, 1.0, 0.0, 0.0)));
    }
}
