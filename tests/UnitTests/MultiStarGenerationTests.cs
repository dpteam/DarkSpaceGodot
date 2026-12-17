using System;
using System.Collections.Generic;
using DarkSpace.Core.Systems.MultiStar;
using DarkSpace.Core.Utils;
using Xunit;

namespace DarkSpace.Tests.Unit;

public sealed class MultiStarGenerationTests
{
    [Fact]
    public void Determinism_SameSeedAndIndex_ProducesIdenticalSystemAndJson()
    {
        var config = new MultiStarConfig { WorldSeed = 12345UL, SystemIndex = 7 };
        MultiStarSystem first = MultiStarGenerator.Generate(config);
        MultiStarSystem second = MultiStarGenerator.Generate(config);
        Assert.Equal(MultiStarJson.SerializeSystem(first), MultiStarJson.SerializeSystem(second));
        Assert.Equal(first.Stars.Count, second.Stars.Count);
        Assert.Equal(first.Orbits.Count, second.Orbits.Count);
        Assert.Equal(first.Zones.Count, second.Zones.Count);
        Assert.Equal(first.HierarchyNotation, second.HierarchyNotation);
        for (int i = 0; i < first.Stars.Count; i++)
        {
            Assert.Equal(first.Stars[i].MassSolar, second.Stars[i].MassSolar);
            Assert.Equal(first.Stars[i].LuminositySolar, second.Stars[i].LuminositySolar);
            Assert.Equal(first.Stars[i].ColorRgb, second.Stars[i].ColorRgb);
        }

        for (int i = 0; i < first.Orbits.Count; i++)
        {
            Assert.Equal(first.Orbits[i].SemiMajorAxisAu, second.Orbits[i].SemiMajorAxisAu);
            Assert.Equal(first.Orbits[i].Eccentricity, second.Orbits[i].Eccentricity);
            Assert.Equal(first.Orbits[i].InclinationRadians, second.Orbits[i].InclinationRadians);
            Assert.Equal(first.Orbits[i].MeanAnomalyEpochRadians, second.Orbits[i].MeanAnomalyEpochRadians);
        }
    }

    [Fact]
    public void Seeds_ArePureDeterministicAndSeparatedFromGoldenSystemTag()
    {
        ulong multistar = MultiStarSeeds.ForSystem(99UL, 4);
        Assert.Equal(SeedHelper.Combine(99UL, "multistar", 4UL), multistar);
        Assert.NotEqual(SeedHelper.Combine(99UL, "system", 4UL), multistar);
        Assert.Equal(multistar, MultiStarSeeds.ForSystem(99UL, 4));
        Assert.NotEqual(multistar, MultiStarSeeds.ForSystem(99UL, 5));
        Assert.NotEqual(multistar, MultiStarSeeds.ForSystem(100UL, 4));
        Assert.Equal(MultiStarSeeds.ForSystem(99UL, 4), MultiStarGenerator.Generate(new MultiStarConfig { WorldSeed = 99UL, SystemIndex = 4 }).Seed);
        Assert.Throws<ArgumentOutOfRangeException>(() => MultiStarSeeds.ForSystem(1UL, -1));
    }

    [Fact]
    public void ForcedHierarchies_ProduceExpectedStarCountsAndNotations()
    {
        var expected = new Dictionary<MultiStarHierarchyKind, (int Count, string Notation)>
        {
            [MultiStarHierarchyKind.Binary] = (2, "(AB)"),
            [MultiStarHierarchyKind.TrinaryChain] = (3, "((AB)C)"),
            [MultiStarHierarchyKind.QuadrupleDoublePair] = (4, "((AB)(CD))"),
            [MultiStarHierarchyKind.QuadrupleChain] = (4, "(((AB)C)D)"),
            [MultiStarHierarchyKind.QuintuplePairPlusTrinary] = (5, "((AB)((CD)E))"),
            [MultiStarHierarchyKind.QuintupleChain] = (5, "((((AB)C)D)E)"),
        };

        foreach ((MultiStarHierarchyKind kind, (int count, string notation)) in expected)
        {
            Assert.Equal(count, MultiStarGenerator.StarCountFor(kind));
            for (int index = 0; index < 8; index++)
            {
                MultiStarSystem system = MultiStarGenerator.Generate(
                    new MultiStarConfig { WorldSeed = 77UL, SystemIndex = index, ForcedHierarchy = kind });
                Assert.Equal(count, system.StarCount);
                Assert.Equal(kind, system.HierarchyKind);
                Assert.Equal(notation, system.HierarchyNotation);
                Assert.Equal(count - 1, system.Orbits.Count);
                MultiStarOrbit? root = system.RootOrbit;
                Assert.NotNull(root);
                Assert.Equal(system.Orbits.Count - 1, root!.Index);
                Assert.Equal(-1, root.ParentOrbitIndex);
                for (int orbitIndex = 0; orbitIndex < system.Orbits.Count - 1; orbitIndex++)
                {
                    Assert.Equal(system.Orbits[orbitIndex].Index, orbitIndex);
                    Assert.True(system.Orbits[orbitIndex].ParentOrbitIndex > orbitIndex);
                    Assert.True(system.Orbits[orbitIndex].ParentOrbitIndex < system.Orbits.Count);
                }

                Assert.Equal("ABCDE".Substring(0, count), string.Concat(system.Stars.ConvertAll(s => s.Id)));
            }
        }
    }

    [Fact]
    public void ForcedStarCounts_2To5_GeneratePhysicallyConsistentStableSystems()
    {
        for (int count = 2; count <= 5; count++)
        {
            for (int index = 0; index < 30; index++)
            {
                MultiStarSystem system = MultiStarGenerator.Generate(new MultiStarConfig
                {
                    WorldSeed = 2026UL,
                    SystemIndex = index,
                    ForcedStarCount = count,
                });
                Assert.Equal(count, system.StarCount);
                Assert.StartsWith("(", system.HierarchyNotation, StringComparison.Ordinal);
                Assert.InRange(system.TotalMassSolar, 0.3, 200.0);
                Assert.True(system.TotalLuminositySolar >= 0.0);
                MultiStarStabilityReport report = MultiStarStability.Validate(system);
                Assert.True(report.IsStable, $"Система {index} ({system.HierarchyNotation}) нестабильна: {report.WarningCount} предупреждений");
                Assert.Equal(0, report.ErrorCount);
                Assert.NotNull(system.RootOrbit);

                foreach (MultiStarOrbit orbit in system.Orbits)
                {
                    Assert.True(orbit.SemiMajorAxisAu > 0.0 && double.IsFinite(orbit.SemiMajorAxisAu));
                    Assert.InRange(orbit.Eccentricity, 0.0, 0.95);
                    Assert.InRange(orbit.InclinationRadians, 0.0, Math.PI);
                    Assert.True(double.IsFinite(orbit.MeanAnomalyEpochRadians));
                    Assert.True(double.IsFinite(orbit.ArgumentOfPeriastronRadians));
                    Assert.Equal(orbit.PrimaryMassSolar + orbit.SecondaryMassSolar, orbit.TotalMassSolar, 10);
                    Assert.Equal(orbit.PrimaryMassSolar * orbit.SecondaryMassSolar / orbit.TotalMassSolar, orbit.ReducedMassSolar, 10);
                    Assert.Equal(KeplerMechanics.PeriodYears(orbit.SemiMajorAxisAu, orbit.TotalMassSolar), orbit.PeriodYears, 10);
                    double expectedPrimaryRadius = orbit.SemiMajorAxisAu * orbit.SecondaryMassSolar / orbit.TotalMassSolar;
                    double expectedSecondaryRadius = orbit.SemiMajorAxisAu * orbit.PrimaryMassSolar / orbit.TotalMassSolar;
                    Assert.Equal(expectedPrimaryRadius, orbit.PrimaryBarycenterRadiusAu, 10);
                    Assert.Equal(expectedSecondaryRadius, orbit.SecondaryBarycenterRadiusAu, 10);
                    Assert.Equal(orbit.SemiMajorAxisAu, orbit.PrimaryBarycenterRadiusAu + orbit.SecondaryBarycenterRadiusAu, 10);
                    Assert.Equal(orbit.PrimaryMassSolar * orbit.PrimaryBarycenterRadiusAu, orbit.SecondaryMassSolar * orbit.SecondaryBarycenterRadiusAu, 10);
                }
            }
        }
    }

    [Fact]
    public void UnforcedGeneration_CoversAllStarCounts2To5_Deterministically()
    {
        var counts = new HashSet<int>();
        var kinds = new HashSet<MultiStarHierarchyKind>();
        for (int index = 0; index < 250; index++)
        {
            MultiStarSystem system = MultiStarGenerator.Generate(500UL, index);
            counts.Add(system.StarCount);
            kinds.Add(system.HierarchyKind);
            Assert.InRange(system.StarCount, 2, 5);
            Assert.Equal(system.StarCount - 1, system.Orbits.Count);
            Assert.Equal(system.StarCount + system.Orbits.Count, system.Zones.Count);
            MultiStarSystem again = MultiStarGenerator.Generate(500UL, index);
            Assert.Equal(MultiStarJson.SerializeSystem(system), MultiStarJson.SerializeSystem(again));
        }

        Assert.Contains(2, counts);
        Assert.Contains(3, counts);
        Assert.Contains(4, counts);
        Assert.Contains(5, counts);
        Assert.Contains(MultiStarHierarchyKind.Binary, kinds);
        Assert.Contains(MultiStarHierarchyKind.TrinaryChain, kinds);
    }

    [Fact]
    public void Stars_HavePhysicallyPlausibleMassesRadiiTemperaturesAndLuminosities()
    {
        bool sawBlackHole = false;
        bool sawGiant = false;
        for (int index = 0; index < 300; index++)
        {
            MultiStarSystem system = MultiStarGenerator.Generate(31337UL, index, forcedStarCount: 5);
            foreach (MultiStarStar star in system.Stars)
            {
                Assert.False(string.IsNullOrWhiteSpace(star.Id));
                Assert.False(string.IsNullOrWhiteSpace(star.SpectralLabel));
                Assert.True(double.IsFinite(star.MassSolar) && star.MassSolar > 0.0);
                Assert.True(double.IsFinite(star.RadiusSolar) && star.RadiusSolar > 0.0);
                Assert.True(double.IsFinite(star.TemperatureK) && star.TemperatureK >= 0.0);
                Assert.True(double.IsFinite(star.LuminositySolar) && star.LuminositySolar >= 0.0);
                Assert.InRange(star.Subclass, 0, 9);
                double expected = MultiStarCatalog.LuminosityFromRadiusTemperature(star.RadiusSolar, star.TemperatureK);
                Assert.Equal(expected, star.LuminositySolar, 12);
                if (star.Kind == MultiStarStarKind.BlackHole)
                {
                    sawBlackHole = true;
                    Assert.Equal(0.0, star.LuminositySolar);
                    Assert.Equal(0.0, star.TemperatureK);
                    Assert.False(star.IsLuminous);
                    Assert.Equal("BH", star.SpectralLabel);
                }
                else
                {
                    Assert.True(star.TemperatureK > 0.0);
                }

                if (star.Kind == MultiStarStarKind.WhiteDwarf)
                {
                    Assert.InRange(star.RadiusSolar, 0.005, 0.02);
                }

                if (star.Kind == MultiStarStarKind.NeutronStar)
                {
                    Assert.True(star.RadiusSolar < 0.001);
                }

                if (star.Kind == MultiStarStarKind.Giant)
                {
                    sawGiant = true;
                    Assert.InRange(star.SpectralType, MultiStarSpectralType.F, MultiStarSpectralType.M);
                    Assert.True(star.RadiusSolar > 1.0);
                }

                Assert.NotEqual(0x000000u, star.ColorRgb == 0u && star.Kind == MultiStarStarKind.BlackHole ? 0x000001u : star.ColorRgb);
            }
        }

        Assert.True(sawBlackHole, "Ожидалась хотя бы одна чёрная дыра среди компактных компаньонов.");
        Assert.True(sawGiant, "Ожидался хотя бы один гигант.");
    }

    [Fact]
    public void DifferentSeedsAndIndices_ProduceDifferentSystems()
    {
        string a = MultiStarJson.SerializeSystem(MultiStarGenerator.Generate(1UL, 0, forcedStarCount: 2));
        string b = MultiStarJson.SerializeSystem(MultiStarGenerator.Generate(2UL, 0, forcedStarCount: 2));
        string c = MultiStarJson.SerializeSystem(MultiStarGenerator.Generate(1UL, 1, forcedStarCount: 2));
        Assert.NotEqual(a, b);
        Assert.NotEqual(a, c);
    }
}
