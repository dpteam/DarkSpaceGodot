using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.GalacticWonders;
using DarkSpace.Core.Systems.Orbital;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты каталога и модели двойных звёзд.</summary>
public sealed class GalacticWonderBinaryTests
{
    [Fact]
    public void Catalog_HasSixUniqueTypes()
    {
        Assert.Equal(6, BinaryStarCatalog.Count);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var types = new HashSet<BinaryStarType>();
        foreach (BinaryStarDefinition definition in BinaryStarCatalog.All)
        {
            Assert.True(ids.Add(definition.Id));
            Assert.True(types.Add(definition.Type));
            Assert.False(string.IsNullOrWhiteSpace(definition.Name));
            Assert.True(definition.Weight > 0);
        }
    }

    [Fact]
    public void Catalog_WeightsSumToTotalAndRareCombinationsAreFlagged()
    {
        int total = 0;
        foreach (BinaryStarDefinition definition in BinaryStarCatalog.All)
        {
            total += definition.Weight;
        }

        Assert.Equal(BinaryStarCatalog.TotalWeight, total);
        Assert.True(BinaryStarCatalog.GetByType(BinaryStarType.OO).IsRareCombination);
        Assert.True(BinaryStarCatalog.GetByType(BinaryStarType.GO).IsRareCombination);
        Assert.False(BinaryStarCatalog.GetByType(BinaryStarType.MM).IsRareCombination);
        Assert.True(BinaryStarCatalog.GetByType(BinaryStarType.OO).Weight < BinaryStarCatalog.GetByType(BinaryStarType.MM).Weight);
    }

    [Fact]
    public void Catalog_GetAndTryGet_Work()
    {
        Assert.Equal(BinaryStarType.MG, BinaryStarCatalog.Get(BinaryStarCatalog.MgId).Type);
        Assert.True(BinaryStarCatalog.TryGet(BinaryStarCatalog.GoId, out BinaryStarDefinition? definition));
        Assert.NotNull(definition);
        Assert.Null(BinaryStarCatalog.Find("nope"));
        Assert.False(BinaryStarCatalog.TryGet("nope", out _));
        Assert.Throws<KeyNotFoundException>(() => BinaryStarCatalog.Get("nope"));
    }

    [Fact]
    public void Generate_IsDeterministic_ForSameSeed()
    {
        BinaryStarOrbit first = BinaryStarGenerator.Generate(123456789UL);
        BinaryStarOrbit second = BinaryStarGenerator.Generate(123456789UL);
        Assert.Equal(GalacticWonderTestKit.FormatBinary(first), GalacticWonderTestKit.FormatBinary(second));
    }

    [Fact]
    public void Generate_DifferentSeeds_ProduceDifferentModels()
    {
        BinaryStarOrbit first = BinaryStarGenerator.Generate(1UL);
        BinaryStarOrbit second = BinaryStarGenerator.Generate(2UL);
        Assert.NotEqual(GalacticWonderTestKit.FormatBinary(first), GalacticWonderTestKit.FormatBinary(second));
    }

    [Theory]
    [InlineData(BinaryStarType.MM, SpectralClass.M, SpectralClass.M)]
    [InlineData(BinaryStarType.GG, SpectralClass.G, SpectralClass.G)]
    [InlineData(BinaryStarType.OO, SpectralClass.O, SpectralClass.O)]
    [InlineData(BinaryStarType.MG, SpectralClass.M, SpectralClass.G)]
    [InlineData(BinaryStarType.MO, SpectralClass.M, SpectralClass.O)]
    [InlineData(BinaryStarType.GO, SpectralClass.G, SpectralClass.O)]
    public void Generate_AllTypes_HaveExpectedClassesAndMasses(BinaryStarType type, SpectralClass primary, SpectralClass secondary)
    {
        BinaryStarOrbit orbit = BinaryStarGenerator.Generate(type, 777UL);
        Assert.Equal(primary, orbit.Primary);
        Assert.Equal(secondary, orbit.Secondary);
        Assert.True(orbit.PrimaryMassSolar > 0.0);
        Assert.True(orbit.SecondaryMassSolar > 0.0);
        Assert.True(orbit.SeparationAu > 0.0);
        Assert.True(orbit.PeriodSeconds > 0.0);
        Assert.InRange(orbit.Eccentricity, 0.0, 0.85);
        Assert.InRange(orbit.InclinationRadians, 0.0, Math.PI);
    }

    [Theory]
    [InlineData(BinaryStarType.MM)]
    [InlineData(BinaryStarType.GG)]
    [InlineData(BinaryStarType.OO)]
    [InlineData(BinaryStarType.MG)]
    [InlineData(BinaryStarType.MO)]
    [InlineData(BinaryStarType.GO)]
    public void Period_FollowsKeplerThirdLaw(BinaryStarType type)
    {
        BinaryStarOrbit orbit = BinaryStarGenerator.Generate(type, 42UL);
        double expected = Math.Tau * Math.Sqrt(Math.Pow(orbit.SeparationAu, 3.0) / orbit.CombinedMu);
        Assert.Equal(expected, orbit.PeriodSeconds, 9);
    }

    [Theory]
    [InlineData(BinaryStarType.MM)]
    [InlineData(BinaryStarType.GG)]
    [InlineData(BinaryStarType.OO)]
    [InlineData(BinaryStarType.MG)]
    [InlineData(BinaryStarType.MO)]
    [InlineData(BinaryStarType.GO)]
    public void BarycenterWeightedPosition_IsZero(BinaryStarType type)
    {
        BinaryStarOrbit orbit = BinaryStarGenerator.Generate(type, 9001UL);
        for (int i = 0; i < 5; i++)
        {
            double time = i * orbit.PeriodSeconds / 7.0;
            Vector3D primary = orbit.PrimaryPositionAt(time);
            Vector3D secondary = orbit.SecondaryPositionAt(time);
            Vector3D weighted = (primary * orbit.PrimaryMassSolar) + (secondary * orbit.SecondaryMassSolar);
            Assert.Equal(0.0, weighted.Length, 10);
        }
    }

    [Fact]
    public void BarycenterRadii_ScaleWithMasses()
    {
        BinaryStarOrbit orbit = BinaryStarGenerator.Generate(BinaryStarType.MO, 11UL);
        Assert.Equal(orbit.SeparationAu, orbit.PrimaryBarycenterRadiusAu + orbit.SecondaryBarycenterRadiusAu, 12);
        Assert.True(orbit.PrimaryBarycenterRadiusAu / orbit.SecondaryBarycenterRadiusAu > 0.0);
        double ratio = orbit.PrimaryBarycenterRadiusAu / orbit.SecondaryBarycenterRadiusAu;
        Assert.Equal(orbit.SecondaryMassSolar / orbit.PrimaryMassSolar, ratio, 10);
    }

    [Theory]
    [InlineData(BinaryStarType.MM)]
    [InlineData(BinaryStarType.GG)]
    [InlineData(BinaryStarType.OO)]
    [InlineData(BinaryStarType.MG)]
    [InlineData(BinaryStarType.MO)]
    [InlineData(BinaryStarType.GO)]
    public void EclipseProperties_AreConsistent(BinaryStarType type)
    {
        BinaryStarOrbit orbit = BinaryStarGenerator.Generate(type, 321UL);
        if (orbit.Eclipses)
        {
            Assert.True(orbit.EclipseDepth > 0.0);
            Assert.True(orbit.EclipseDepth <= 0.98);
            Assert.True(orbit.EclipseDurationSeconds > 0.0);
            Assert.True(orbit.EclipseFraction > 0.0);
            Assert.True(orbit.EclipseFraction <= 0.5);
            Assert.Equal(orbit.PeriodSeconds * orbit.EclipseFraction, orbit.EclipseDurationSeconds, 6);
        }
        else
        {
            Assert.Equal(0.0, orbit.EclipseDepth);
            Assert.Equal(0.0, orbit.EclipseDurationSeconds);
            Assert.Equal(0.0, orbit.EclipseFraction);
        }
    }

    [Fact]
    public void EclipseFactor_IsBoundedAndPeriodic()
    {
        BinaryStarOrbit? eclipsing = null;
        for (ulong seed = 1; seed <= 500 && eclipsing is null; seed++)
        {
            BinaryStarOrbit candidate = BinaryStarGenerator.Generate(BinaryStarType.MM, seed);
            if (candidate.Eclipses)
            {
                eclipsing = candidate;
            }
        }

        Assert.NotNull(eclipsing);
        BinaryStarOrbit orbit = eclipsing!;
        double maximum = 0.0;
        for (int i = 0; i < 64; i++)
        {
            double time = orbit.PeriodSeconds * i / 63.0;
            double factor = orbit.EclipseFactorAt(time);
            Assert.InRange(factor, 0.0, orbit.EclipseDepth + 1e-12);
            maximum = Math.Max(maximum, factor);
            Assert.Equal(factor, orbit.EclipseFactorAt(time + orbit.PeriodSeconds), 8);
        }

        Assert.True(maximum > 0.0);
    }

    [Theory]
    [InlineData(BinaryStarType.MM)]
    [InlineData(BinaryStarType.GG)]
    [InlineData(BinaryStarType.OO)]
    [InlineData(BinaryStarType.MG)]
    [InlineData(BinaryStarType.MO)]
    [InlineData(BinaryStarType.GO)]
    public void RocheStable_AndTidesPositive(BinaryStarType type)
    {
        BinaryStarOrbit orbit = BinaryStarGenerator.Generate(type, 55UL);
        Assert.True(orbit.RocheStable);
        Assert.True(orbit.RocheLimitAu > 0.0);
        Assert.True(orbit.TidalAccelerationPrimaryG > 0.0);
        Assert.True(orbit.TidalAccelerationSecondaryG > 0.0);
    }

    [Fact]
    public void TidalAcceleration_DecreasesWithSeparation_ForSameType()
    {
        BinaryStarOrbit tight = BinaryStarGenerator.Generate(BinaryStarType.MM, 100UL);
        BinaryStarOrbit wide = BinaryStarGenerator.Generate(BinaryStarType.MM, 101UL);
        if (tight.SeparationAu > wide.SeparationAu)
        {
            (tight, wide) = (wide, tight);
        }

        Assert.True(tight.TidalAccelerationPrimaryG > wide.TidalAccelerationPrimaryG);
    }

    [Fact]
    public void ForSpectralClass_Binary_MatchesWeightedGenerate()
    {
        BinaryStarOrbit direct = BinaryStarGenerator.Generate(4242UL);
        BinaryStarOrbit mapped = BinaryStarGenerator.ForSpectralClass(SpectralClass.Binary, 4242UL);
        Assert.Equal(GalacticWonderTestKit.FormatBinary(direct), GalacticWonderTestKit.FormatBinary(mapped));
    }

    [Fact]
    public void ForSpectralClass_RespectsPrimaryClass()
    {
        for (ulong seed = 1; seed <= 32; seed++)
        {
            BinaryStarOrbit m = BinaryStarGenerator.ForSpectralClass(SpectralClass.M, seed);
            Assert.Contains(m.Type, new[] { BinaryStarType.MM, BinaryStarType.MG, BinaryStarType.MO });
            Assert.Equal(SpectralClass.M, m.Primary);

            BinaryStarOrbit g = BinaryStarGenerator.ForSpectralClass(SpectralClass.G, seed);
            Assert.Contains(g.Type, new[] { BinaryStarType.GG, BinaryStarType.GO });
            Assert.Equal(SpectralClass.G, g.Primary);

            BinaryStarOrbit o = BinaryStarGenerator.ForSpectralClass(SpectralClass.O, seed);
            Assert.Equal(BinaryStarType.OO, o.Type);
            Assert.Equal(SpectralClass.O, o.Primary);
        }
    }

    [Theory]
    [InlineData(SpectralClass.M, SpectralClass.M, BinaryStarType.MM)]
    [InlineData(SpectralClass.G, SpectralClass.G, BinaryStarType.GG)]
    [InlineData(SpectralClass.O, SpectralClass.O, BinaryStarType.OO)]
    [InlineData(SpectralClass.M, SpectralClass.G, BinaryStarType.MG)]
    [InlineData(SpectralClass.M, SpectralClass.O, BinaryStarType.MO)]
    [InlineData(SpectralClass.G, SpectralClass.O, BinaryStarType.GO)]
    public void TryGetType_RecognizesCanonicalCombinations(SpectralClass primary, SpectralClass secondary, BinaryStarType expected)
    {
        Assert.True(BinaryStarCatalog.TryGetType(primary, secondary, out BinaryStarType type));
        Assert.Equal(expected, type);
        if (primary != secondary)
        {
            Assert.False(BinaryStarCatalog.TryGetType(secondary, primary, out _));
        }
    }

    [Fact]
    public void VisualContrast_IsWithinRange()
    {
        BinaryStarOrbit same = BinaryStarGenerator.Generate(BinaryStarType.MM, 3UL);
        Assert.Equal(0, same.VisualContrast);
        BinaryStarOrbit contrast = BinaryStarGenerator.Generate(BinaryStarType.GO, 3UL);
        Assert.InRange(contrast.VisualContrast, 1, 100);
    }

    [Fact]
    public void RelativeOrbit_IsAcceptedByOrbitalMechanics()
    {
        BinaryStarOrbit orbit = BinaryStarGenerator.Generate(BinaryStarType.GG, 8UL);
        Vector3D position = OrbitalMechanics.PositionAt(orbit.RelativeOrbit(), 10.0);
        Vector3D velocity = OrbitalMechanics.VelocityAt(orbit.RelativeOrbit(), 10.0);
        Assert.True(position.Length > 0.0);
        Assert.True(velocity.Length > 0.0);
    }
}