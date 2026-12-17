using System;
using System.Collections.Generic;
using System.IO;
using DarkSpace.Core.MathCore;
using DarkSpace.Core.Utils;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты детерминированного миксера, пропорций и паттернов математического ядра.</summary>
public sealed class MathCorePatternTests
{
    [Fact]
    public void Mix_SameInputGivesSameSeed()
    {
        ulong first = MathSeedMixer.Mix(0x1234UL, 7UL, "phi");
        ulong second = MathSeedMixer.Mix(0x1234UL, 7UL, "phi");
        Assert.Equal(first, second);
    }

    [Fact]
    public void Mix_DifferentInputsGiveDifferentSeeds()
    {
        ulong baseline = MathSeedMixer.Mix(1UL, 2UL, "phi");
        Assert.NotEqual(baseline, MathSeedMixer.Mix(3UL, 2UL, "phi"));
        Assert.NotEqual(baseline, MathSeedMixer.Mix(1UL, 4UL, "phi"));
        Assert.NotEqual(baseline, MathSeedMixer.Mix(1UL, 2UL, "pi"));
    }

    [Fact]
    public void Mix_StringMatchesDefinition()
    {
        MathConstantDefinition phi = MathConstantCatalog.Get("phi");
        Assert.Equal(
            MathSeedMixer.Mix(11UL, 22UL, "phi"),
            MathSeedMixer.Mix(11UL, 22UL, phi));
    }

    [Fact]
    public void Mix_StringNullThrows()
    {
        Assert.Throws<ArgumentNullException>(() => MathSeedMixer.Mix(1UL, 2UL, (string)null!));
        Assert.Throws<ArgumentException>(() => MathSeedMixer.Mix(1UL, 2UL, "  "));
    }

    [Fact]
    public void CreateRandom_IsDeterministic()
    {
        DeterministicRandom first = MathSeedMixer.CreateRandom(10UL, 20UL, "apery");
        DeterministicRandom second = MathSeedMixer.CreateRandom(10UL, 20UL, "apery");
        for (int i = 0; i < 16; i++)
        {
            Assert.Equal(first.NextUInt64(), second.NextUInt64());
        }
    }

    [Fact]
    public void Derive_IsDeterministicAndTagSensitive()
    {
        ulong first = MathSeedMixer.Derive(99UL, "puzzle.deck");
        Assert.Equal(first, MathSeedMixer.Derive(99UL, "puzzle.deck"));
        Assert.NotEqual(first, MathSeedMixer.Derive(99UL, "orbit.deck"));
        Assert.Throws<ArgumentException>(() => MathSeedMixer.Derive(1UL, " "));
    }

    [Fact]
    public void GeometricSteps_BuildsPowers()
    {
        double[] steps = MathPattern.GeometricSteps(4, 1.0, 2.0);
        Assert.Equal(new[] { 1.0, 2.0, 4.0, 8.0 }, steps);
    }

    [Fact]
    public void GeometricSteps_NegativeCountThrows()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => MathPattern.GeometricSteps(-1, 1.0, 2.0));
        Assert.Throws<ArgumentException>(() => MathPattern.GeometricSteps(1, 1.0, 0.0));
    }

    [Fact]
    public void OrbitFactorsAndRadii_UseGoldenStep()
    {
        double[] factors = MathPattern.OrbitRadiusFactors(3);
        Assert.Equal(1.0, factors[0]);
        Assert.Equal(MathCoefficients.OrbitRadiusStep, factors[1], 15);
        Assert.Equal(MathCoefficients.OrbitRadiusStep * MathCoefficients.OrbitRadiusStep, factors[2], 14);

        double[] radii = MathPattern.OrbitRadiiAu(3, 1.0);
        Assert.Equal(1.0, radii[0]);
        Assert.Equal(MathCoefficients.OrbitRadiusStep, radii[1], 15);
    }

    [Fact]
    public void Fibonacci_BuildsSequence()
    {
        ulong[] values = MathPattern.Fibonacci(10);
        Assert.Equal(new ulong[] { 0, 1, 1, 2, 3, 5, 8, 13, 21, 34 }, values);
    }

    [Fact]
    public void Fibonacci_TooManyThrows()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => MathPattern.Fibonacci(94));
        Assert.Throws<ArgumentOutOfRangeException>(() => MathPattern.Fibonacci(-1));
    }

    [Fact]
    public void FibonacciRadii_ScaleSequence()
    {
        double[] radii = MathPattern.FibonacciRadii(5, 2.0);
        Assert.Equal(new[] { 0.0, 2.0, 2.0, 4.0, 6.0 }, radii);
    }

    [Fact]
    public void WavePhases_AreInUnitRangeAndDeterministic()
    {
        double[] first = MathPattern.WavePhases(32);
        double[] second = MathPattern.WavePhases(32);
        Assert.Equal(first, second);
        foreach (double phase in first)
        {
            Assert.InRange(phase, 0.0, 0.9999999999999999);
        }
    }

    [Fact]
    public void RhythmSteps_AreDeterministicAndInRange()
    {
        int[] first = MathPattern.RhythmSteps(64, 7, 42UL);
        int[] second = MathPattern.RhythmSteps(64, 7, 42UL);
        Assert.Equal(first, second);
        foreach (int step in first)
        {
            Assert.InRange(step, 1, 7);
        }
    }

    [Fact]
    public void RhythmSteps_DifferentSeedsDiffer()
    {
        int[] first = MathPattern.RhythmSteps(32, 11, 1UL);
        int[] second = MathPattern.RhythmSteps(32, 11, 2UL);
        Assert.NotEqual(string.Join(",", first), string.Join(",", second));
    }

    [Fact]
    public void LatticePattern_IsModular()
    {
        int[] values = MathPattern.LatticePattern(8, 5, 2);
        Assert.Equal(new[] { 0, 2, 4, 1, 3, 0, 2, 4 }, values);
    }

    [Fact]
    public void VogelSpiral_IsOrderedAndBounded()
    {
        MathPolarPoint[] points = MathPattern.VogelSpiral(64);
        Assert.Equal(64, points.Length);
        Assert.True(points[0].Radius < points[^1].Radius);
        foreach (MathPolarPoint point in points)
        {
            Assert.InRange(point.Radius, 0.0, 1.0);
            Assert.InRange(point.AngleRadians, 0.0, 2.0 * Math.PI);
        }
    }

    [Fact]
    public void OctaveFrequency_MatchesOctaveAndBase()
    {
        Assert.Equal(880.0, MathPattern.OctaveFrequency(440.0, 12), 9);
        Assert.Equal(440.0, MathPattern.OctaveFrequency(440.0, 0), 9);
        Assert.Equal(220.0, MathPattern.OctaveFrequency(440.0, -12), 9);
    }

    [Fact]
    public void OctaveFrequency_InvalidBaseThrows()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => MathPattern.OctaveFrequency(0.0, 12));
        Assert.Throws<ArgumentOutOfRangeException>(() => MathPattern.OctaveFrequency(double.NaN, 12));
    }

    [Fact]
    public void OctaveScale_BuildsOctaves()
    {
        double[] scale = MathPattern.OctaveScale(4, 100.0, 12);
        Assert.Equal(100.0, scale[0], 9);
        Assert.Equal(200.0, scale[1], 9);
        Assert.Equal(400.0, scale[2], 9);
        Assert.Equal(800.0, scale[3], 9);
    }

    [Fact]
    public void Ranges_ClampWrapAndDivide()
    {
        Assert.Equal(0.0, MathRanges.Clamp01(-2.0));
        Assert.Equal(1.0, MathRanges.Clamp01(3.0));
        Assert.Equal(0.0, MathRanges.Clamp01(double.NaN));
        Assert.Equal(0.25, MathRanges.Wrap01(1.25), 15);
        Assert.Equal(0.75, MathRanges.Wrap01(-0.25), 15);
        Assert.Equal(9.0, MathRanges.SafeDivide(1.0, 0.0, 9.0));
        Assert.Equal(0.5, MathRanges.SafeDivide(1.0, 2.0));
    }

    [Fact]
    public void Ratio_GoldenSplitAndNormalization()
    {
        Assert.Equal(100.0, MathRatio.GoldenMajor(100.0) + MathRatio.GoldenMinor(100.0), 12);
        Assert.Equal(61.80339887498948, MathRatio.GoldenMajor(100.0), 12);
        Assert.Equal(0.25, MathRatio.Normalize01(5.0, 0.0, 20.0), 15);
        Assert.Equal(10.0, MathRatio.Denormalize(0.5, 0.0, 20.0), 15);
        Assert.Equal(5.0, MathRatio.Blend(0.0, 10.0, 0.5), 15);
    }

    [Fact]
    public void Patterns_ZeroCountReturnEmpty()
    {
        Assert.Empty(MathPattern.GeometricSteps(0, 1.0, 2.0));
        Assert.Empty(MathPattern.OrbitRadiusFactors(0));
        Assert.Empty(MathPattern.Fibonacci(0));
        Assert.Empty(MathPattern.WavePhases(0));
        Assert.Empty(MathPattern.RhythmSteps(0, 5, 1UL));
        Assert.Empty(MathPattern.LatticePattern(0, 5, 2));
        Assert.Empty(MathPattern.VogelSpiral(0));
    }

    [Fact]
    public void Sources_DoNotUseForbiddenApis()
    {
        string? root = FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root), "Не найден корень репозитория (DarkSpace.sln).");
        string directory = Path.Combine(root!, "src", "Core", "Math");
        string[] files = Directory.GetFiles(directory, "*.cs", SearchOption.AllDirectories);
        Assert.NotEmpty(files);
        string[] forbidden =
        {
            "System.Random",
            "new Random(",
            "Random.Shared",
            "RNGCryptoServiceProvider",
            "DateTime.Now",
            "DateTime.UtcNow",
            "DateTimeOffset.Now",
            "DateTimeOffset.UtcNow",
            "Guid.NewGuid",
            "GetHashCode",
            "Godot",
            "Console.WriteLine",
            "Thread.Sleep",
            "Stopwatch",
            "Environment.TickCount",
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

    private static string? FindRepoRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "DarkSpace.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        return null;
    }
}