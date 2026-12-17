using System;
using DarkSpace.Core.Labs;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты лаборатории «Телескоп: астрометрия»: Кеплер/транзит, детерминизм, измерения, таймаут, клампы.</summary>
public sealed class LabTelescopeAstrometryTests
{
    private static TelescopeAstrometryLab Create(ulong seed, int difficulty = 1, double timeLimit = 30.0, int variant = 0)
    {
        var config = new LabSessionConfig
        {
            Kind = LabKind.TelescopeAstrometry,
            Seed = seed,
            Difficulty = difficulty,
            TimeLimitSeconds = timeLimit,
            Variant = variant,
        };
        return Assert.IsType<TelescopeAstrometryLab>(LabSessionFactory.Create(config));
    }

    private static void SetPeriodEstimate(TelescopeAstrometryLab lab, double target)
    {
        double clamped = Math.Clamp(target, TelescopeAstrometryLab.MinPeriodDays, TelescopeAstrometryLab.MaxPeriodDays);
        int steps = (int)Math.Round((clamped - lab.PeriodEstimateDays) / TelescopeAstrometryLab.PeriodStepDays, MidpointRounding.AwayFromZero);
        LabAction action = steps >= 0 ? LabAction.Up : LabAction.Down;
        for (int i = 0; i < Math.Abs(steps); i++)
        {
            lab.ApplyAction(action);
        }
    }

    private static void SetDepthEstimate(TelescopeAstrometryLab lab, double target)
    {
        double clamped = Math.Clamp(target, TelescopeAstrometryLab.MinDepth, TelescopeAstrometryLab.MaxDepth);
        int steps = (int)Math.Round((clamped - lab.DepthEstimate) / TelescopeAstrometryLab.DepthStep, MidpointRounding.AwayFromZero);
        LabAction action = steps >= 0 ? LabAction.Right : LabAction.Left;
        for (int i = 0; i < Math.Abs(steps); i++)
        {
            lab.ApplyAction(action);
        }
    }

    [Fact]
    public void KeplerPeriod_FollowsThirdLaw()
    {
        Assert.Equal(365.25, AstrometryMath.KeplerPeriodDays(1.0, 1.0), 9);
        Assert.Equal(365.25 * 8.0, AstrometryMath.KeplerPeriodDays(4.0, 1.0), 6);
        Assert.Equal(365.25 / 2.0, AstrometryMath.KeplerPeriodDays(1.0, 4.0), 6);
        Assert.Equal(0.0, AstrometryMath.KeplerPeriodDays(0.0, 1.0));
        Assert.Equal(0.0, AstrometryMath.KeplerPeriodDays(1.0, -2.0));
    }

    [Fact]
    public void TransitDurationAndDepth_ScaleCorrectly()
    {
        double central = AstrometryMath.TransitDurationDays(3.0, 0.04, 1.0, 0.0);
        Assert.True(central > 0.05 && central < 0.2);
        Assert.Equal(central, AstrometryMath.TransitDurationDays(3.0, 0.04, 1.0, 0.0), 10);
        double inclined = AstrometryMath.TransitDurationDays(3.0, 0.04, 1.0, 0.5);
        Assert.Equal(central * Math.Sqrt(0.75), inclined, 10);
        Assert.Equal(0.0, AstrometryMath.TransitDurationDays(3.0, 0.04, 1.0, 1.0), 10);
        Assert.Equal(central * 2.0, AstrometryMath.TransitDurationDays(6.0, 0.04, 1.0, 0.0), 10);
        Assert.Equal(0.01, AstrometryMath.TransitDepth(0.1, 1.0), 10);
        Assert.Equal(10.91, AstrometryMath.PlanetRadiusEarth(0.1, 1.0), 9);
    }

    [Fact]
    public void TransitFlux_HasTrapezoidShapePeriodicityAndSymmetry()
    {
        const double period = 3.0;
        const double depth = 0.01;
        const double duration = 1.0;
        const double epoch = 2.0;
        const double ingress = 0.2;

        Assert.Equal(1.0, AstrometryMath.TransitFlux(0.0, period, depth, duration, epoch, ingress), 10);
        Assert.Equal(1.0 - depth, AstrometryMath.TransitFlux(epoch, period, depth, duration, epoch, ingress), 10);
        Assert.Equal(1.0 - depth, AstrometryMath.TransitFlux(epoch + period, period, depth, duration, epoch, ingress), 10);
        Assert.Equal(1.0 - depth, AstrometryMath.TransitFlux(epoch - period, period, depth, duration, epoch, ingress), 10);
        Assert.Equal(
            AstrometryMath.TransitFlux(epoch + 0.2, period, depth, duration, epoch, ingress),
            AstrometryMath.TransitFlux(epoch - 0.2, period, depth, duration, epoch, ingress),
            10);

        // Плоское дно: |t - epoch| <= 0.5 - 0.2 = 0.3.
        Assert.Equal(1.0 - depth, AstrometryMath.TransitFlux(epoch + 0.25, period, depth, duration, epoch, ingress), 10);
        // Середина входа/выхода: |t - epoch| = 0.4 → dip = depth * 0.5.
        Assert.Equal(1.0 - (depth * 0.5), AstrometryMath.TransitFlux(epoch + 0.4, period, depth, duration, epoch, ingress), 10);
        Assert.Equal(1.0, AstrometryMath.TransitFlux(epoch + 0.5, period, depth, duration, epoch, ingress), 10);
        Assert.Equal(1.0, AstrometryMath.TransitFlux(epoch + 1.5, period, 0.0, duration, epoch, ingress), 10);
    }

    [Fact]
    public void Setup_IsDeterministicValidAndSeedDependent()
    {
        TelescopeAstrometryLab a = Create(2024UL, difficulty: 2);
        TelescopeAstrometryLab b = Create(2024UL, difficulty: 2);
        Assert.Equal(a.StarMassSolar, b.StarMassSolar);
        Assert.Equal(a.SemiMajorAxisAu, b.SemiMajorAxisAu);
        Assert.Equal(a.StarRadiusSolar, b.StarRadiusSolar);
        Assert.Equal(a.ImpactParameter, b.ImpactParameter);
        Assert.Equal(a.TruePeriodDays, b.TruePeriodDays);
        Assert.Equal(a.TrueTransitDepth, b.TrueTransitDepth);
        Assert.Equal(a.TrueTransitDurationDays, b.TrueTransitDurationDays);
        Assert.Equal(a.EpochDays, b.EpochDays);
        Assert.Equal(a.PeriodEstimateDays, b.PeriodEstimateDays);
        Assert.Equal(a.DepthEstimate, b.DepthEstimate);

        Assert.InRange(a.StarMassSolar, 0.8, 1.3);
        Assert.InRange(a.SemiMajorAxisAu, 0.028, 0.048);
        Assert.InRange(a.ImpactParameter, 0.0, 0.55);
        Assert.InRange(a.TruePeriodDays, 1.4, 4.4);
        Assert.InRange(a.TrueTransitDepth, 0.0025, 0.018);
        Assert.InRange(a.TrueTransitDurationDays, 0.03, 0.25);
        Assert.Equal(AstrometryMath.KeplerPeriodDays(a.SemiMajorAxisAu, a.StarMassSolar), a.TruePeriodDays, 3);
        Assert.Equal(a.RadiusRatio * a.RadiusRatio, a.TrueTransitDepth, 4);
        Assert.InRange(a.EpochDays, 0.6, 1.8);
        Assert.Equal(1.0, a.Warp, 10);
        Assert.Single(a.Samples);
        Assert.Equal(a.TrueFluxAt(0.0), a.TrueFlux, 12);
        Assert.Equal(0.0, a.Samples[0].TimeDays, 12);
        Assert.Equal(a.TrueFluxAt(0.0), a.TrueFluxAt(a.TruePeriodDays), 10);
    }

    [Fact]
    public void WarpCycle_AdvancesSimTimeAndSamplesDeterministically()
    {
        TelescopeAstrometryLab lab = Create(31UL);
        for (int i = 0; i < 30; i++)
        {
            lab.StepFrame();
        }

        Assert.Equal(0.075, lab.SimTimeDays, 6);
        Assert.True(lab.ApplyAction(LabAction.Secondary));
        Assert.Equal(4.0, lab.Warp, 10);
        for (int i = 0; i < 30; i++)
        {
            lab.StepFrame();
        }

        Assert.Equal(0.375, lab.SimTimeDays, 6);
        Assert.True(lab.ApplyAction(LabAction.Secondary));
        Assert.Equal(10.0, lab.Warp, 10);
        for (int i = 0; i < 30; i++)
        {
            lab.StepFrame();
        }

        Assert.Equal(1.125, lab.SimTimeDays, 6);
        Assert.Equal(91, lab.Samples.Count);
        Assert.True(lab.ApplyAction(LabAction.Secondary));
        Assert.Equal(1.0, lab.Warp, 10);

        TelescopeAstrometryLab other = Create(31UL);
        for (int i = 0; i < 3; i++)
        {
            other.ApplyAction(LabAction.Secondary);
        }

        for (int i = 0; i < 30; i++)
        {
            other.StepFrame();
        }

        Assert.Equal(0.075, other.SimTimeDays, 6);
        Assert.Equal(lab.TruePeriodDays, other.TruePeriodDays);
        TelescopeAstrometryLab reference = Create(31UL);
        for (int i = 0; i < 30; i++)
        {
            reference.StepFrame();
        }

        Assert.Equal(31, other.Samples.Count);
        Assert.Equal(reference.Samples.Count, other.Samples.Count);
        for (int i = 0; i < other.Samples.Count; i++)
        {
            Assert.Equal(reference.Samples[i].TimeDays, other.Samples[i].TimeDays, 6);
            Assert.Equal(reference.Samples[i].Flux, other.Samples[i].Flux, 6);
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void FittedEstimates_AfterObservation_AreSuccess(int difficulty)
    {
        for (ulong seed = 1; seed <= 4; seed++)
        {
            TelescopeAstrometryLab lab = Create(seed, difficulty);
            lab.ApplyAction(LabAction.Secondary);
            lab.ApplyAction(LabAction.Secondary); // 10× — накопить несколько транзитов
            for (int i = 0; i < 120; i++)
            {
                lab.StepFrame();
            }

            Assert.Equal(3.0, lab.SimTimeDays, 6);
            bool sawDip = false;
            for (int i = 0; i < lab.Samples.Count; i++)
            {
                if (lab.Samples[i].Flux < 1.0 - (lab.TrueTransitDepth * 0.5))
                {
                    sawDip = true;
                    break;
                }
            }

            Assert.True(sawDip, $"Кривая блеска seed={seed} не содержит транзита.");
            SetPeriodEstimate(lab, lab.TruePeriodDays);
            SetDepthEstimate(lab, lab.TrueTransitDepth);
            Assert.True(Math.Abs(lab.PeriodEstimateDays - lab.TruePeriodDays) / lab.TruePeriodDays <= lab.PeriodToleranceRelative + 1e-9);
            Assert.True(Math.Abs(lab.DepthEstimate - lab.TrueTransitDepth) / lab.TrueTransitDepth <= lab.DepthToleranceRelative + 1e-9);
            Assert.True(lab.ApplyAction(LabAction.Primary));
            Assert.True(lab.IsFinished);
            Assert.Equal(LabOutcome.Success, lab.Outcome);
            Assert.InRange(lab.Score, 720, LabConstants.MaxScore);
            Assert.Single(lab.Discoveries);
            Assert.Equal(lab.PlanetClassId, lab.Discoveries[0]);
            Assert.Contains(lab.Discoveries[0], new[] { "astro_super_earth", "astro_warm_neptune", "astro_hot_jupiter" });
        }
    }

    [Fact]
    public void EstimatesOutsideTolerance_ArePartial()
    {
        for (ulong seed = 1; seed <= 6; seed++)
        {
            TelescopeAstrometryLab lab = Create(seed, difficulty: 2);
            SetPeriodEstimate(lab, lab.TruePeriodDays * (1.0 + (2.0 * lab.PeriodToleranceRelative)));
            SetDepthEstimate(lab, lab.TrueTransitDepth);
            double periodError = Math.Abs(lab.PeriodEstimateDays - lab.TruePeriodDays) / lab.TruePeriodDays;
            double depthError = Math.Abs(lab.DepthEstimate - lab.TrueTransitDepth) / lab.TrueTransitDepth;
            Assert.True(periodError > lab.PeriodToleranceRelative);
            Assert.True(periodError <= lab.PeriodToleranceRelative * 3.0);
            Assert.True(depthError <= lab.DepthToleranceRelative);
            lab.ApplyAction(LabAction.Primary);
            Assert.Equal(LabOutcome.Partial, lab.Outcome);
            Assert.InRange(lab.Score, 250, 500);
            Assert.Empty(lab.Discoveries);
        }
    }

    [Fact]
    public void DepthOutsideTolerance_IsPartial()
    {
        TelescopeAstrometryLab lab = Create(4UL, difficulty: 1);
        SetPeriodEstimate(lab, lab.TruePeriodDays);
        SetDepthEstimate(lab, lab.TrueTransitDepth * (1.0 + (2.0 * lab.DepthToleranceRelative)));
        double depthError = Math.Abs(lab.DepthEstimate - lab.TrueTransitDepth) / lab.TrueTransitDepth;
        Assert.True(depthError > lab.DepthToleranceRelative);
        Assert.True(depthError <= lab.DepthToleranceRelative * 3.0);
        lab.ApplyAction(LabAction.Primary);
        Assert.Equal(LabOutcome.Partial, lab.Outcome);
        Assert.InRange(lab.Score, 250, 500);
    }

    [Fact]
    public void WildlyWrongEstimates_AreFailWithLowScore()
    {
        TelescopeAstrometryLab lab = Create(7UL, difficulty: 1);
        for (int i = 0; i < 400; i++)
        {
            lab.ApplyAction(LabAction.Down);
            lab.ApplyAction(LabAction.Left);
        }

        Assert.Equal(TelescopeAstrometryLab.MinPeriodDays, lab.PeriodEstimateDays, 9);
        Assert.Equal(TelescopeAstrometryLab.MinDepth, lab.DepthEstimate, 9);
        Assert.True(lab.ApplyAction(LabAction.Primary));
        Assert.Equal(LabOutcome.Fail, lab.Outcome);
        Assert.InRange(lab.Score, 0, 150);
        Assert.Empty(lab.Discoveries);
    }

    [Fact]
    public void Timeout_WithGoodEstimates_IsPartial_OtherwiseFail()
    {
        TelescopeAstrometryLab good = Create(18UL, difficulty: 2, timeLimit: 5.0);
        SetPeriodEstimate(good, good.TruePeriodDays);
        SetDepthEstimate(good, good.TrueTransitDepth);
        Assert.Equal(150, good.MaxFrames);
        for (int i = 0; i < 150; i++)
        {
            good.StepFrame();
        }

        Assert.True(good.IsFinished);
        Assert.Equal(LabOutcome.Partial, good.Outcome);
        Assert.InRange(good.Score, 280, 560);
        Assert.Empty(good.Discoveries);

        TelescopeAstrometryLab bad = Create(18UL, difficulty: 1, timeLimit: 5.0);
        for (int i = 0; i < 400; i++)
        {
            bad.ApplyAction(LabAction.Down);
            bad.ApplyAction(LabAction.Left);
        }

        for (int i = 0; i < 150; i++)
        {
            bad.StepFrame();
        }

        Assert.True(bad.IsFinished);
        Assert.Equal(LabOutcome.Fail, bad.Outcome);
        Assert.InRange(bad.Score, 0, 150);
        int frame = bad.Frame;
        bad.StepFrame();
        Assert.Equal(frame, bad.Frame);
    }

    [Fact]
    public void Samples_AreWithinNoiseBoundsAndDeterministic()
    {
        TelescopeAstrometryLab a = Create(99UL, difficulty: 3);
        a.ApplyAction(LabAction.Secondary);
        for (int i = 0; i < 80; i++)
        {
            a.StepFrame();
        }

        bool sawNoise = false;
        for (int i = 0; i < a.Samples.Count; i++)
        {
            LabFluxSample sample = a.Samples[i];
            double model = a.TrueFluxAt(sample.TimeDays);
            Assert.InRange(sample.Flux, model - (a.NoiseSigma * 6.0) - 1e-9, model + (a.NoiseSigma * 6.0) + 1e-9);
            if (Math.Abs(sample.Flux - model) > 1e-9)
            {
                sawNoise = true;
            }
        }

        Assert.True(sawNoise);
        Assert.Equal(0.0005, a.NoiseSigma, 10);

        TelescopeAstrometryLab b = Create(99UL, difficulty: 3);
        b.ApplyAction(LabAction.Secondary);
        for (int i = 0; i < 80; i++)
        {
            b.StepFrame();
        }

        Assert.Equal(a.Samples.Count, b.Samples.Count);
        for (int i = 0; i < a.Samples.Count; i++)
        {
            Assert.Equal(a.Samples[i], b.Samples[i]);
        }
    }

    [Fact]
    public void EstimateDials_RespectClampsAndIgnoreInvalidActions()
    {
        TelescopeAstrometryLab lab = Create(6UL);
        for (int i = 0; i < 500; i++)
        {
            lab.ApplyAction(LabAction.Up);
            lab.ApplyAction(LabAction.Right);
        }

        Assert.Equal(TelescopeAstrometryLab.MaxPeriodDays, lab.PeriodEstimateDays, 9);
        Assert.Equal(TelescopeAstrometryLab.MaxDepth, lab.DepthEstimate, 9);
        Assert.False(lab.ApplyAction(LabAction.Up));
        Assert.False(lab.ApplyAction(LabAction.Right));
        for (int i = 0; i < 1000; i++)
        {
            lab.ApplyAction(LabAction.Down);
            lab.ApplyAction(LabAction.Left);
        }

        Assert.Equal(TelescopeAstrometryLab.MinPeriodDays, lab.PeriodEstimateDays, 9);
        Assert.Equal(TelescopeAstrometryLab.MinDepth, lab.DepthEstimate, 9);
        Assert.False(lab.ApplyAction(LabAction.Down));
        Assert.False(lab.ApplyAction(LabAction.Left));
        int logged = lab.ActionLog.Count;
        Assert.False(lab.ApplyAction(new LabAction((LabActionKind)123)));
        Assert.Equal(logged, lab.ActionLog.Count);
    }
}
