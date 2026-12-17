using System;
using System.Collections.Generic;
using DarkSpace.Core.MathCore;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты каталога констант, точности значений, допусков и производных коэффициентов.</summary>
public sealed class MathCoreConstantsTests
{
    [Fact]
    public void Catalog_ContainsAtLeastTwentyConstants()
    {
        Assert.True(MathConstantCatalog.Count >= 20);
        Assert.NotEmpty(MathConstantCatalog.All);
    }

    [Fact]
    public void Catalog_HasUniqueIds()
    {
        Assert.True(MathConstantCatalog.HasUniqueIds());
    }

    [Fact]
    public void Catalog_ValuesAreFiniteAndTolerancesNonNegative()
    {
        foreach (MathConstantDefinition definition in MathConstantCatalog.All)
        {
            Assert.True(double.IsFinite(definition.Value), definition.Id);
            Assert.True(definition.Tolerance >= 0.0, definition.Id);
            Assert.True(double.IsFinite(definition.Tolerance), definition.Id);
        }
    }

    [Fact]
    public void Catalog_TextFieldsAreFilled()
    {
        foreach (MathConstantDefinition definition in MathConstantCatalog.All)
        {
            Assert.False(string.IsNullOrWhiteSpace(definition.Id));
            Assert.False(string.IsNullOrWhiteSpace(definition.Symbol));
            Assert.False(string.IsNullOrWhiteSpace(definition.Name));
            Assert.False(string.IsNullOrWhiteSpace(definition.Origin));
            Assert.NotEmpty(definition.Aliases);
        }
    }

    [Fact]
    public void Pi_HasExpectedValue()
    {
        Assert.Equal(3.141592653589793, MathConstants.Pi, 15);
        Assert.True(MathConstantCatalog.Get("pi").IsClose(Math.PI));
    }

    [Fact]
    public void E_HasExpectedValue()
    {
        Assert.Equal(2.718281828459045, MathConstants.E, 15);
        Assert.True(MathConstantCatalog.Get("e").IsClose(Math.E));
    }

    [Fact]
    public void Phi_SatisfiesGoldenEquation()
    {
        MathConstantDefinition phi = MathConstantCatalog.Get("phi");
        Assert.Equal(phi.Value * phi.Value, phi.Value + 1.0, 12);
        Assert.Equal(1.618033988749895, phi.Value, 15);
    }

    [Fact]
    public void SuperGolden_SatisfiesCubicEquation()
    {
        double value = MathConstantCatalog.Get("supergolden").Value;
        Assert.Equal(value * value * value, (value * value) + 1.0, 12);
        Assert.Equal(1.465571231876768, value, 15);
    }

    [Fact]
    public void Plastic_SatisfiesCubicEquation()
    {
        double value = MathConstantCatalog.Get("plastic").Value;
        Assert.Equal(value * value * value, value + 1.0, 12);
        Assert.Equal(1.324717957244746, value, 15);
    }

    [Fact]
    public void FeigenbaumConstants_HaveExpectedValues()
    {
        Assert.Equal(4.669201609102990, MathConstantCatalog.Get("feigenbaum-delta").Value, 15);
        Assert.Equal(2.502907875095892, MathConstantCatalog.Get("feigenbaum-alpha").Value, 15);
        Assert.Equal(3.569945671870944, MathConstantCatalog.Get("feigenbaum-point").Value, 14);
    }

    [Fact]
    public void AperyAndGelfond_HaveExpectedValues()
    {
        Assert.Equal(1.202056903159594, MathConstantCatalog.Get("apery").Value, 15);
        Assert.Equal(23.140692632779269, MathConstantCatalog.Get("gelfond").Value, 13);
    }

    [Fact]
    public void SquareRoots_HaveExpectedValues()
    {
        Assert.Equal(1.414213562373095, MathConstantCatalog.Get("sqrt2").Value, 15);
        Assert.Equal(1.732050807568877, MathConstantCatalog.Get("sqrt3").Value, 15);
        Assert.Equal(2.236067977499790, MathConstantCatalog.Get("sqrt5").Value, 15);
    }

    [Fact]
    public void LogarithmsAndCatalan_HaveExpectedValues()
    {
        Assert.Equal(0.693147180559945, MathConstantCatalog.Get("ln2").Value, 15);
        Assert.Equal(2.302585092994046, MathConstantCatalog.Get("ln10").Value, 15);
        Assert.Equal(0.915965594177219, MathConstantCatalog.Get("catalan").Value, 15);
    }

    [Fact]
    public void PhysicalConstants_AreExact()
    {
        Assert.Equal(299_792_458.0, MathConstantCatalog.Get("speed-of-light").Value);
        Assert.Equal(149_597_870_700.0, MathConstantCatalog.Get("astronomical-unit").Value);
        Assert.Equal(6.67430e-11, MathConstantCatalog.Get("gravitational-constant").Value);
    }

    [Fact]
    public void Get_IsCaseInsensitive()
    {
        Assert.Equal("phi", MathConstantCatalog.Get("PHI").Id);
        Assert.Equal("pi", MathConstantCatalog.Get(" Pi ").Id);
    }

    [Fact]
    public void TryGet_ReturnsFalseForUnknown()
    {
        Assert.False(MathConstantCatalog.TryGet("not-a-constant", out MathConstantDefinition? definition));
        Assert.Null(definition);
        Assert.False(MathConstantCatalog.TryGet(null, out _));
        Assert.False(MathConstantCatalog.TryGet("   ", out _));
    }

    [Fact]
    public void Get_ThrowsForUnknown()
    {
        Assert.Throws<KeyNotFoundException>(() => MathConstantCatalog.Get("missing"));
    }

    [Fact]
    public void FindByName_FindsGoldenRatio()
    {
        IReadOnlyList<MathConstantDefinition> found = MathConstantCatalog.FindByName("золот");
        Assert.Contains(found, item => item.Id == "phi");
        Assert.Contains(found, item => item.Id == "supergolden");
    }

    [Fact]
    public void FindBySymbol_FindsPhi()
    {
        IReadOnlyList<MathConstantDefinition> found = MathConstantCatalog.Find("φ");
        Assert.Contains(found, item => item.Id == "phi");
    }

    [Fact]
    public void FindByTag_ChaosReturnsFeigenbaumFamily()
    {
        IReadOnlyList<MathConstantDefinition> found = MathConstantCatalog.FindByTag(MathConstantTag.Chaos);
        Assert.Contains(found, item => item.Id == "feigenbaum-delta");
        Assert.Contains(found, item => item.Id == "feigenbaum-alpha");
        Assert.Contains(found, item => item.Id == "feigenbaum-point");
        Assert.DoesNotContain(found, item => item.Id == "pi");
    }

    [Fact]
    public void FindByTag_NoneReturnsEmpty()
    {
        Assert.Empty(MathConstantCatalog.FindByTag(MathConstantTag.None));
    }

    [Fact]
    public void IsClose_RespectsTolerance()
    {
        MathConstantDefinition pi = MathConstantCatalog.Get("pi");
        Assert.True(pi.IsClose(pi.Value + (pi.Tolerance * 0.5)));
        Assert.False(pi.IsClose(pi.Value + 1.0e-3));
        Assert.False(pi.IsClose(double.NaN));
    }

    [Fact]
    public void Coefficients_HaveUniqueIdsAndFiniteValues()
    {
        Assert.True(MathCoefficientCatalog.HasUniqueIds());
        foreach (MathCoefficientDefinition definition in MathCoefficientCatalog.All)
        {
            Assert.True(double.IsFinite(definition.Value), definition.Id);
            Assert.True(definition.Contains(definition.Value), definition.Id);
        }
    }

    [Fact]
    public void RatioCoefficients_HaveKnownValues()
    {
        Assert.Equal(0.5150362148004839, MathCoefficients.PhiOverPi, 15);
        Assert.Equal(1.1557273497909217, MathCoefficients.PiOverE, 15);
        Assert.Equal(0.3826265960311703, MathCoefficients.AperyOverPi, 15);
    }

    [Fact]
    public void ChaosAndGelfondCoefficients_HaveKnownValues()
    {
        Assert.Equal(1.5468821375190380, MathCoefficients.FeigenbaumAlphaOverPhi, 14);
        Assert.Equal(8.5129850740669490, MathCoefficients.GelfondOverE, 14);
    }

    [Fact]
    public void AngleAndAudioCoefficients_HaveKnownValues()
    {
        Assert.Equal(2.399963229728653, MathCoefficients.GoldenAngleRadians, 14);
        Assert.Equal(0.381966011250105, MathCoefficients.GoldenAngleTurns, 13);
        Assert.Equal(1.059463094359295, MathCoefficients.AudioSemitoneRatio, 14);
        Assert.Equal(1.498307076876681, MathCoefficients.AudioFifthRatio, 14);
    }

    [Fact]
    public void GenerationAndUiCoefficients_HaveKnownValues()
    {
        Assert.Equal(1.272019649514069, MathCoefficients.OrbitRadiusStep, 15);
        Assert.Equal(0.618033988749895, MathCoefficients.TerrainRidgeRatio, 15);
        Assert.Equal(1.618033988749895, MathCoefficients.UiSpacingRatio, 15);
        Assert.Equal(1.189207115002721, MathCoefficients.UiTypeScale, 15);
    }

    [Fact]
    public void CoefficientsByDomain_AudioContainsIntervals()
    {
        IReadOnlyList<MathCoefficientDefinition> audio = MathCoefficientCatalog.ByDomain(MathCoefficientDomain.Audio);
        Assert.Contains(audio, item => item.Id == "audio-octave-ratio");
        Assert.Contains(audio, item => item.Id == "audio-semitone-ratio");
        Assert.All(audio, item => Assert.Equal(MathCoefficientDomain.Audio, item.Domain));
    }
}