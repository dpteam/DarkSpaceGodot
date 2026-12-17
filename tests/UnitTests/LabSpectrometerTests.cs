using System;
using System.Collections.Generic;
using DarkSpace.Core.Labs;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты лаборатории «Спектрометр»: каталог линий, калибровка, определение элемента, таймаут, клампы.</summary>
public sealed class LabSpectrometerTests
{
    private static SpectrometerLab Create(ulong seed, int difficulty = 1, double timeLimit = 30.0, int variant = 0)
    {
        var config = new LabSessionConfig
        {
            Kind = LabKind.Spectrometer,
            Seed = seed,
            Difficulty = difficulty,
            TimeLimitSeconds = timeLimit,
            Variant = variant,
        };
        return Assert.IsType<SpectrometerLab>(LabSessionFactory.Create(config));
    }

    private static void SetCalibration(SpectrometerLab lab, double target)
    {
        double clamped = Math.Clamp(target, -SpectrometerLab.CalibrationRangeNm, SpectrometerLab.CalibrationRangeNm);
        int steps = (int)Math.Round((clamped - lab.CalibrationNm) / SpectrometerLab.CalibrationStepNm, MidpointRounding.AwayFromZero);
        LabAction action = steps >= 0 ? LabAction.Right : LabAction.Left;
        for (int i = 0; i < Math.Abs(steps); i++)
        {
            lab.ApplyAction(action);
        }
    }

    private static void SelectTargetElement(SpectrometerLab lab)
    {
        int count = lab.CandidateCount;
        int forward = (lab.TargetElementIndex() - lab.CandidateIndex + count) % count;
        for (int i = 0; i < forward; i++)
        {
            lab.ApplyAction(LabAction.Down);
        }

        Assert.Equal(lab.TargetElement.Id, lab.CandidateElement.Id);
    }

    [Fact]
    public void SpectralCatalog_IsValidAndDistinct()
    {
        IReadOnlyList<SpectralElement> all = SpectralCatalog.All;
        Assert.Equal(8, all.Count);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < all.Count; i++)
        {
            SpectralElement element = all[i];
            Assert.True(ids.Add(element.Id));
            Assert.False(string.IsNullOrWhiteSpace(element.Symbol));
            Assert.False(string.IsNullOrWhiteSpace(element.Title));
            Assert.True(element.LinesNm.Count >= 4);
            for (int j = 0; j < element.LinesNm.Count; j++)
            {
                Assert.InRange(element.LinesNm[j], 380.0, 780.0);
                if (j > 0)
                {
                    Assert.True(element.LinesNm[j] > element.LinesNm[j - 1], "Линии должны быть строго отсортированы.");
                }
            }

            for (int k = i + 1; k < all.Count; k++)
            {
                Assert.NotEqual(string.Join(',', element.LinesNm), string.Join(',', all[k].LinesNm));
            }
        }
    }

    [Fact]
    public void MeanResidual_IsZeroForExactMatchAndGrowsWithShift()
    {
        SpectralElement hydrogen = SpectralCatalog.All[0];
        Assert.Equal(0.0, SpectralCatalog.MeanResidualNm(hydrogen, hydrogen.LinesNm), 10);
        var shifted = new double[hydrogen.LinesNm.Count];
        for (int i = 0; i < shifted.Length; i++)
        {
            shifted[i] = hydrogen.LinesNm[i] + 3.0;
        }

        Assert.Equal(3.0, SpectralCatalog.MeanResidualNm(hydrogen, shifted), 10);
        Assert.Equal(hydrogen.LinesNm[2], SpectralCatalog.NearestLineNm(hydrogen, hydrogen.LinesNm[2] + 0.1), 10);
        Assert.Equal(0.0, SpectralCatalog.MeanResidualNm(hydrogen, Array.Empty<double>()), 10);
    }

    [Fact]
    public void Setup_IsDeterministicAndSeedDependent()
    {
        SpectrometerLab a = Create(100UL, difficulty: 2);
        SpectrometerLab b = Create(100UL, difficulty: 2);
        Assert.Equal(a.TargetElement.Id, b.TargetElement.Id);
        Assert.Equal(a.DriftNm, b.DriftNm);
        Assert.Equal(a.LampTrueWavelengthNm, b.LampTrueWavelengthNm);
        Assert.Equal(a.CandidateIndex, b.CandidateIndex);
        Assert.Equal(a.CalibrationToleranceNm, b.CalibrationToleranceNm);
        Assert.InRange(a.DriftNm, -8.0, 8.0);
        Assert.True(Math.Abs(a.DriftNm) >= 1.5);
        Assert.InRange(a.LampTrueWavelengthNm, 480.0, 670.0);
        Assert.Equal(1.5, a.CalibrationToleranceNm, 10);

        bool anyDifferent = false;
        for (ulong seed = 1; seed <= 10 && !anyDifferent; seed++)
        {
            SpectrometerLab other = Create(seed, difficulty: 2);
            anyDifferent = other.TargetElement.Id != a.TargetElement.Id
                || other.DriftNm != a.DriftNm
                || other.LampTrueWavelengthNm != a.LampTrueWavelengthNm;
        }

        Assert.True(anyDifferent);
    }

    [Fact]
    public void Setup_CandidateNeverEqualsTargetInitially()
    {
        for (ulong seed = 1; seed <= 30; seed++)
        {
            SpectrometerLab lab = Create(seed);
            Assert.NotEqual(lab.TargetElement.Id, lab.CandidateElement.Id);
        }
    }

    [Fact]
    public void Determinism_SameSeedAndActionsGiveSameSpectrumFrameByFrame()
    {
        SpectrometerLab a = Create(77UL, difficulty: 2);
        SpectrometerLab b = Create(77UL, difficulty: 2);
        for (int frame = 0; frame < 12; frame++)
        {
            Assert.Equal(a.ObservedRawLinesNm, b.ObservedRawLinesNm);
            Assert.Equal(a.CorrectedLinesNm, b.CorrectedLinesNm);
            Assert.Equal(a.LampObservedRawNm, b.LampObservedRawNm);
            Assert.Equal(a.StatusText, b.StatusText);
            if (frame == 6)
            {
                a.ApplyAction(LabAction.Right);
                b.ApplyAction(LabAction.Right);
                a.ApplyAction(LabAction.Secondary);
                b.ApplyAction(LabAction.Secondary);
            }

            a.StepFrame();
            b.StepFrame();
        }

        Assert.Equal(a.CalibrationNm, b.CalibrationNm);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void CorrectElementAndCalibration_GivesSuccess(int difficulty)
    {
        for (ulong seed = 1; seed <= 5; seed++)
        {
            SpectrometerLab lab = Create(seed, difficulty);
            SetCalibration(lab, lab.DriftNm);
            SelectTargetElement(lab);
            Assert.True(lab.CalibrationErrorNm <= lab.CalibrationToleranceNm + 1e-9);
            Assert.True(lab.ApplyAction(LabAction.Primary));
            Assert.True(lab.IsFinished);
            Assert.Equal(LabOutcome.Success, lab.Outcome);
            Assert.InRange(lab.Score, 600, LabConstants.MaxScore);
            Assert.Single(lab.Discoveries);
            Assert.Equal("spec_" + lab.TargetElement.Id, lab.Discoveries[0]);
            Assert.True(lab.Score > 900, $"Ожидался высокий счёт при почти точной калибровке, получено {lab.Score}.");
        }
    }

    [Fact]
    public void CorrectElement_RoughCalibration_IsPartial()
    {
        SpectrometerLab lab = Create(11UL, difficulty: 1);
        double tolerance = lab.CalibrationToleranceNm;
        double target = FindReachableCalibration(lab, error => error > tolerance * 1.2 && error <= tolerance * 2.2);
        SetCalibration(lab, target);
        SelectTargetElement(lab);
        Assert.True(lab.ApplyAction(LabAction.Primary));
        Assert.Equal(LabOutcome.Partial, lab.Outcome);
        Assert.InRange(lab.Score, 250, 500);
        Assert.Empty(lab.Discoveries);
    }

    [Fact]
    public void CorrectElement_FarCalibration_IsFail()
    {
        SpectrometerLab lab = Create(12UL, difficulty: 2);
        double tolerance = lab.CalibrationToleranceNm;
        double opposite = -Math.Sign(lab.DriftNm) * SpectrometerLab.CalibrationRangeNm;
        SetCalibration(lab, opposite);
        SelectTargetElement(lab);
        Assert.True(lab.CalibrationErrorNm > tolerance * 2.5);
        Assert.True(lab.ApplyAction(LabAction.Primary));
        Assert.Equal(LabOutcome.Fail, lab.Outcome);
        Assert.InRange(lab.Score, 0, 100);
        Assert.Empty(lab.Discoveries);
    }

    [Fact]
    public void WrongElement_WithPerfectCalibration_IsFail()
    {
        SpectrometerLab lab = Create(13UL, difficulty: 1);
        SetCalibration(lab, lab.DriftNm);
        Assert.NotEqual(lab.TargetElement.Id, lab.CandidateElement.Id);
        Assert.True(lab.ApplyAction(LabAction.Primary));
        Assert.Equal(LabOutcome.Fail, lab.Outcome);
        Assert.InRange(lab.Score, 0, 150);
        Assert.Contains(lab.TargetElement.Symbol, lab.Summary);
    }

    [Fact]
    public void Scans_ReduceNoiseUpToThree()
    {
        SpectrometerLab lab = Create(17UL, difficulty: 2);
        double baseNoise = lab.NoiseAmplitudeNm;
        Assert.InRange(baseNoise, 0.3, 0.5);
        Assert.True(lab.ApplyAction(LabAction.Secondary));
        Assert.Equal(1, lab.ScanCount);
        Assert.Equal(baseNoise / 2.0, lab.NoiseAmplitudeNm, 10);
        Assert.True(lab.ApplyAction(LabAction.Secondary));
        Assert.True(lab.ApplyAction(LabAction.Secondary));
        Assert.Equal(SpectrometerLab.MaxScans, lab.ScanCount);
        Assert.Equal(baseNoise / 4.0, lab.NoiseAmplitudeNm, 10);
        Assert.False(lab.ApplyAction(LabAction.Secondary));
        Assert.Equal(3, lab.ActionLog.Count);

        IReadOnlyList<double> raw = lab.ObservedRawLinesNm;
        IReadOnlyList<double> lines = lab.TargetElement.LinesNm;
        double amplitude = lab.NoiseAmplitudeNm;
        for (int i = 0; i < raw.Count; i++)
        {
            double expected = lines[i] + lab.DriftNm;
            Assert.InRange(raw[i], expected - amplitude - 1e-9, expected + amplitude + 1e-9);
        }

        Assert.InRange(lab.LampObservedRawNm, lab.LampTrueWavelengthNm + lab.DriftNm - amplitude - 1e-9, lab.LampTrueWavelengthNm + lab.DriftNm + amplitude + 1e-9);
    }

    [Fact]
    public void CalibrationAndCandidate_RespectClampsAndWrap()
    {
        SpectrometerLab lab = Create(19UL, difficulty: 1);
        for (int i = 0; i < 100; i++)
        {
            lab.ApplyAction(LabAction.Left);
        }

        Assert.Equal(-SpectrometerLab.CalibrationRangeNm, lab.CalibrationNm, 9);
        Assert.False(lab.ApplyAction(LabAction.Left));
        for (int i = 0; i < 200; i++)
        {
            lab.ApplyAction(LabAction.Right);
        }

        Assert.Equal(SpectrometerLab.CalibrationRangeNm, lab.CalibrationNm, 9);
        Assert.False(lab.ApplyAction(LabAction.Right));

        int start = lab.CandidateIndex;
        lab.ApplyAction(LabAction.Up);
        Assert.Equal((start - 1 + lab.CandidateCount) % lab.CandidateCount, lab.CandidateIndex);
        lab.ApplyAction(LabAction.Down);
        Assert.Equal(start, lab.CandidateIndex);

        int logged = lab.ActionLog.Count;
        Assert.False(lab.ApplyAction(new LabAction((LabActionKind)42)));
        Assert.Equal(logged, lab.ActionLog.Count);
    }

    [Fact]
    public void Timeout_WithGoodCalibration_IsPartial_WithoutIt_IsFail()
    {
        SpectrometerLab good = Create(23UL, difficulty: 1, timeLimit: 5.0);
        SetCalibration(good, good.DriftNm);
        Assert.Equal(150, good.MaxFrames);
        for (int i = 0; i < 150; i++)
        {
            good.StepFrame();
        }

        Assert.True(good.IsFinished);
        Assert.Equal(LabOutcome.Partial, good.Outcome);
        Assert.InRange(good.Score, 200, 400);
        Assert.Empty(good.Discoveries);

        SpectrometerLab bad = Create(23UL, difficulty: 3, timeLimit: 5.0);
        double opposite = -Math.Sign(bad.DriftNm) * SpectrometerLab.CalibrationRangeNm;
        SetCalibration(bad, opposite);
        Assert.True(bad.CalibrationErrorNm > bad.CalibrationToleranceNm * 2.5);
        for (int i = 0; i < 150; i++)
        {
            bad.StepFrame();
        }

        Assert.True(bad.IsFinished);
        Assert.Equal(LabOutcome.Fail, bad.Outcome);
        Assert.InRange(bad.Score, 0, 100);
    }

    private static double FindReachableCalibration(SpectrometerLab lab, Func<double, bool> predicate)
    {
        for (int k = -48; k <= 48; k++)
        {
            double calibration = k * SpectrometerLab.CalibrationStepNm;
            double error = Math.Abs(lab.DriftNm - calibration);
            if (predicate(error))
            {
                return calibration;
            }
        }

        throw new InvalidOperationException("Не найдено достижимое значение калибровки.");
    }
}

internal static class SpectrometerTestExtensions
{
    public static int TargetElementIndex(this SpectrometerLab lab)
    {
        IReadOnlyList<SpectralElement> all = SpectralCatalog.All;
        for (int i = 0; i < all.Count; i++)
        {
            if (string.Equals(all[i].Id, lab.TargetElement.Id, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }
}
