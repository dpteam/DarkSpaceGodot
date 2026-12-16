using System;
using System.Collections.Generic;
using DarkSpace.Core.Seamless;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты непрерывных полос LOD по расстоянию/углу и Land LOD террейна.</summary>
public sealed class SeamlessLodTests
{
    [Fact]
    public void DefaultProfiles_CoverAllClasses_WithValidThresholds()
    {
        SeamlessLodPolicy policy = SeamlessLodPolicy.Default;
        foreach (SeamlessLodClass lodClass in Enum.GetValues<SeamlessLodClass>())
        {
            SeamlessLodProfile profile = policy.ProfileFor(lodClass);
            Assert.Equal(lodClass, profile.Class);
            Assert.NotEmpty(profile.DistanceThresholdsAu);
            Assert.True(profile.MaxDistanceAu > profile.DistanceThresholdsAu[^1]);
            double previous = 0.0;
            foreach (double threshold in profile.DistanceThresholdsAu)
            {
                Assert.True(threshold > previous);
                previous = threshold;
            }

            Assert.InRange(profile.MinAngularSizeRad, 0.0, Math.PI);
            Assert.True(profile.FullAngularSizeRad > profile.MinAngularSizeRad);
            Assert.True(profile.FullAngularSizeRad <= Math.PI);
            Assert.True(profile.DistanceWeight >= 0.0 && profile.AngularWeight >= 0.0);
            Assert.True(profile.DistanceWeight + profile.AngularWeight > 0.0);
            Assert.Equal(profile.DistanceThresholdsAu.Count + 1, profile.BandCount);
        }

        Assert.Equal(8, Enum.GetValues<SeamlessLodClass>().Length);
        Assert.Throws<KeyNotFoundException>(() => new SeamlessLodPolicy(new[] { policy.ProfileFor(SeamlessLodClass.Ship) }).ProfileFor(SeamlessLodClass.Planet));
        Assert.Throws<ArgumentException>(() => new SeamlessLodPolicy(Array.Empty<SeamlessLodProfile>()));
        Assert.Throws<ArgumentException>(() => new SeamlessLodPolicy(new[]
        {
            policy.ProfileFor(SeamlessLodClass.Ship),
            policy.ProfileFor(SeamlessLodClass.Ship),
        }));
    }

    [Fact]
    public void Evaluate_IsContinuousMonotonicAndCulledBeyondRange()
    {
        SeamlessLodPolicy policy = SeamlessLodPolicy.Default;
        foreach (SeamlessLodClass lodClass in Enum.GetValues<SeamlessLodClass>())
        {
            SeamlessLodProfile profile = policy.ProfileFor(lodClass);
            double radius = profile.MaxDistanceAu * 0.01;
            double max = profile.MaxDistanceAu;
            const int samples = 2000;
            double previousDetail = double.PositiveInfinity;
            bool previousVisible = true;

            for (int i = 0; i <= samples; i++)
            {
                double distance = max * 1.2 * i / samples;
                SeamlessLodDecision decision = policy.Evaluate(lodClass, distance, radius);
                Assert.Equal(lodClass, decision.Class);
                Assert.Equal(distance, decision.DistanceAu);
                Assert.True(double.IsFinite(decision.AngularSizeRad));
                Assert.InRange(decision.AngularSizeRad, 0.0, Math.PI);
                Assert.InRange(decision.DistanceDetail, 0.0, 1.0);
                Assert.InRange(decision.AngularDetail, 0.0, 1.0);
                Assert.InRange(decision.Detail, 0.0, 1.0);
                Assert.InRange(decision.BandIndex, 0, decision.BandCount - 1);
                Assert.Equal(profile.BandCount, decision.BandCount);
                Assert.InRange(decision.BandBlend, 0.0, 1.0);
                Assert.True(decision.Detail <= previousDetail + 1e-12, $"Детализация выросла с расстоянием у {lodClass}.");
                Assert.False(!previousVisible && decision.Visible, $"Видимость включилась с ростом расстояния у {lodClass}.");
                previousDetail = decision.Detail;
                previousVisible = decision.Visible;
            }

            SeamlessLodDecision atZero = policy.Evaluate(lodClass, 0.0, radius);
            Assert.Equal(1.0, atZero.Detail);
            Assert.True(atZero.Visible);
            Assert.Equal(0, atZero.BandIndex);

            SeamlessLodDecision beyond = policy.Evaluate(lodClass, max * 1.000001, radius);
            Assert.Equal(0.0, beyond.Detail);
            Assert.False(beyond.Visible);

            // Непрерывность на каждом пороге полосы и на границе максимальной дистанции.
            for (int i = 0; i < profile.DistanceThresholdsAu.Count; i++)
            {
                double threshold = profile.DistanceThresholdsAu[i];
                SeamlessLodDecision before = policy.Evaluate(lodClass, threshold * (1.0 - 1e-7), threshold);
                SeamlessLodDecision after = policy.Evaluate(lodClass, threshold * (1.0 + 1e-7), threshold);
                Assert.True(Math.Abs(before.Detail - after.Detail) < 1e-5, $"Скачок детализации у {lodClass} на пороге {threshold}.");
                Assert.Equal(i, before.BandIndex);
                Assert.Equal(i + 1, after.BandIndex);
            }

            SeamlessLodDecision nearMax = policy.Evaluate(lodClass, max * (1.0 - 1e-9), radius);
            SeamlessLodDecision pastMax = policy.Evaluate(lodClass, max * (1.0 + 1e-9), radius);
            Assert.True(Math.Abs(nearMax.Detail - pastMax.Detail) < 1e-4);
            Assert.Equal(0.0, pastMax.Detail);
            Assert.False(pastMax.Visible);
        }
    }

    [Fact]
    public void Evaluate_AngularSizeAndCulling_Rules()
    {
        SeamlessLodPolicy policy = SeamlessLodPolicy.Default;
        SeamlessLodDecision small = policy.Evaluate(SeamlessLodClass.Planet, 1.0, 1.0e-6);
        SeamlessLodDecision large = policy.Evaluate(SeamlessLodClass.Planet, 1.0, 1.0e-4);
        Assert.True(large.AngularSizeRad > small.AngularSizeRad);
        Assert.True(large.AngularDetail > small.AngularDetail);
        Assert.True(large.Detail > small.Detail);

        // Радиус 0 — объекта нет, видимость выключена.
        Assert.False(policy.Evaluate(SeamlessLodClass.Planet, 0.1, 0.0).Visible);
        Assert.False(policy.Evaluate(SeamlessLodClass.Interior, 1.0, 0.0).Visible);

        // Угловое отсечение: объект в пределах дистанции, но меньше минимального угла.
        var angularPolicy = new SeamlessLodPolicy(new[]
        {
            new SeamlessLodProfile(SeamlessLodClass.Ship, new[] { 0.1 }, 100.0, 0.01, 0.1, 0.5, 0.5),
        });
        SeamlessLodDecision culled = angularPolicy.Evaluate(SeamlessLodClass.Ship, 10.0, 1.0e-6);
        Assert.False(culled.Visible);
        SeamlessLodDecision angularVisible = angularPolicy.Evaluate(SeamlessLodClass.Ship, 10.0, 1.0);
        Assert.True(angularVisible.Visible);
        Assert.Equal(1.0, angularVisible.AngularDetail);

        // Детализация по дистанции падает монотонно; масштаб качества сдвигает пороги.
        SeamlessLodDecision normal = policy.Evaluate(SeamlessLodClass.Planet, 0.003, 4.258750455597227e-5);
        SeamlessLodDecision low = policy.Evaluate(SeamlessLodClass.Planet, 0.003, 4.258750455597227e-5, detailScale: 0.5);
        SeamlessLodDecision high = policy.Evaluate(SeamlessLodClass.Planet, 0.003, 4.258750455597227e-5, detailScale: 2.0);
        Assert.True(low.BandIndex >= normal.BandIndex);
        Assert.True(normal.BandIndex >= high.BandIndex);
        Assert.True(low.Detail < normal.Detail);
        Assert.True(high.Detail > normal.Detail);

        SeamlessLodPolicy scaledPolicy = policy.WithDistanceScale(2.0);
        SeamlessLodDecision scaled = scaledPolicy.Evaluate(SeamlessLodClass.Planet, 0.006, 0.01);
        SeamlessLodDecision doubled = policy.Evaluate(SeamlessLodClass.Planet, 0.003, 0.01);
        Assert.Equal(doubled.BandIndex, scaled.BandIndex);
        Assert.Equal(doubled.Detail, scaled.Detail, 12);
    }

    [Fact]
    public void Evaluate_InvalidArguments_Throw()
    {
        SeamlessLodPolicy policy = SeamlessLodPolicy.Default;
        Assert.Throws<ArgumentOutOfRangeException>(() => policy.Evaluate(SeamlessLodClass.Planet, -1.0, 1.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => policy.Evaluate(SeamlessLodClass.Planet, double.NaN, 1.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => policy.Evaluate(SeamlessLodClass.Planet, 1.0, -1.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => policy.Evaluate(SeamlessLodClass.Planet, 1.0, 1.0, 0.0));
        Assert.Throws<KeyNotFoundException>(() => policy.Evaluate((SeamlessLodClass)999, 1.0, 1.0));

        Assert.Throws<ArgumentOutOfRangeException>(() => new SeamlessLodProfile(
            SeamlessLodClass.Planet,
            new[] { 0.5, 0.1 },
            1.0,
            0.0,
            0.1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SeamlessLodProfile(
            SeamlessLodClass.Planet,
            new[] { 0.1 },
            0.1,
            0.0,
            0.1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SeamlessLodProfile(
            SeamlessLodClass.Planet,
            new[] { 0.1 },
            1.0,
            0.2,
            0.1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SeamlessLodProfile(
            SeamlessLodClass.Planet,
            new[] { 0.1 },
            1.0,
            0.0,
            0.1,
            0.0,
            0.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => policy.WithDistanceScale(0.0));
    }

    [Fact]
    public void TerrainLod_DefaultProfile_ContinuousMonotonicAndScalable()
    {
        SeamlessTerrainLodPolicy policy = SeamlessTerrainLodPolicy.Default;
        Assert.Equal(6, policy.BandCount);
        Assert.Equal(2000.0, policy.MaxDistanceKm);

        int previousTriangles = int.MaxValue;
        for (int i = 0; i < policy.BandCount; i++)
        {
            SeamlessTerrainLodBand band = policy.BandAt(i);
            Assert.True(band.MaxDistanceKm > 0.0);
            Assert.True(band.GridQuadsPerSide >= 1);
            Assert.True(band.ChunkCount >= 1);
            Assert.Equal(2 * band.GridQuadsPerSide * band.GridQuadsPerSide, band.TrianglesPerChunk);
            Assert.True(band.TotalTriangles <= previousTriangles, "Треугольники полос должны не возрастать.");
            previousTriangles = band.TotalTriangles;
        }

        SeamlessTerrainLodSample zero = policy.Evaluate(0.0);
        Assert.True(zero.Visible);
        Assert.Equal(0, zero.BandIndex);
        Assert.Equal(1.0, zero.Detail);
        Assert.Equal(0.0, zero.BandBlend);

        double previousDetail = double.PositiveInfinity;
        int previousBand = 0;
        int previousSampleTriangles = int.MaxValue;
        bool previousVisible = true;
        const int samples = 4000;
        for (int i = 0; i <= samples; i++)
        {
            double distance = 2500.0 * i / samples;
            SeamlessTerrainLodSample sample = policy.Evaluate(distance);
            Assert.InRange(sample.Detail, 0.0, 1.0);
            Assert.InRange(sample.BandBlend, 0.0, 1.0);
            Assert.InRange(sample.BandIndex, 0, policy.BandCount - 1);
            Assert.True(sample.Detail <= previousDetail + 1e-12);
            Assert.True(sample.BandIndex >= previousBand);
            Assert.False(!previousVisible && sample.Visible);
            Assert.True(sample.TotalTriangles <= previousSampleTriangles);
            previousDetail = sample.Detail;
            previousBand = sample.BandIndex;
            previousSampleTriangles = sample.TotalTriangles;
            previousVisible = sample.Visible;
        }

        SeamlessTerrainLodSample beyond = policy.Evaluate(2000.0);
        Assert.False(beyond.Visible);
        Assert.Equal(0.0, beyond.Detail);
        SeamlessTerrainLodSample far = policy.Evaluate(2500.0);
        Assert.False(far.Visible);
        Assert.Equal(0.0, far.Detail);

        foreach (int index in new[] { 0, 1, 2, 3, 4 })
        {
            double boundary = policy.BandAt(index).MaxDistanceKm;
            SeamlessTerrainLodSample before = policy.Evaluate(boundary * (1.0 - 1e-7));
            SeamlessTerrainLodSample after = policy.Evaluate(boundary * (1.0 + 1e-7));
            Assert.True(Math.Abs(before.Detail - after.Detail) < 1e-5, $"Скачок LOD террейна на {boundary} км.");
            Assert.Equal(index, before.BandIndex);
            Assert.Equal(index + 1, after.BandIndex);
        }

        // Масштаб дальности: d при scale=s эквивалентно d/s при scale=1.
        SeamlessTerrainLodSample scaled = policy.Evaluate(50.0, 2.0);
        SeamlessTerrainLodSample baseSample = policy.Evaluate(25.0, 1.0);
        Assert.Equal(baseSample.BandIndex, scaled.BandIndex);
        Assert.Equal(baseSample.Detail, scaled.Detail, 12);
        Assert.False(policy.Evaluate(4000.0, 2.0).Visible);
    }

    [Fact]
    public void TerrainLod_InvalidArguments_Throw()
    {
        Assert.Throws<ArgumentException>(() => new SeamlessTerrainLodPolicy(Array.Empty<SeamlessTerrainLodBand>()));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SeamlessTerrainLodPolicy(new[]
        {
            new SeamlessTerrainLodBand(5.0, 4, 1),
            new SeamlessTerrainLodBand(5.0, 4, 1),
        }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SeamlessTerrainLodPolicy(new[]
        {
            new SeamlessTerrainLodBand(5.0, 0, 1),
        }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SeamlessTerrainLodPolicy(new[]
        {
            new SeamlessTerrainLodBand(5.0, 4, 0),
        }));

        SeamlessTerrainLodPolicy policy = SeamlessTerrainLodPolicy.Default;
        Assert.Throws<ArgumentOutOfRangeException>(() => policy.Evaluate(-1.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => policy.Evaluate(double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => policy.Evaluate(1.0, 0.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => policy.WithDistanceScale(-1.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => policy.BandAt(100));
    }
}
