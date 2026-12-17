using System;
using DarkSpace.Core.Labs;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты лаборатории «Ускоритель частиц»: физика, детерминизм, победа/частичный/провал, клампы.</summary>
public sealed class LabParticleAcceleratorTests
{
    private static ParticleAcceleratorLab Create(ulong seed, int difficulty = 1, double timeLimit = 30.0, int variant = 0)
    {
        var config = new LabSessionConfig
        {
            Kind = LabKind.ParticleAccelerator,
            Seed = seed,
            Difficulty = difficulty,
            TimeLimitSeconds = timeLimit,
            Variant = variant,
        };
        return Assert.IsType<ParticleAcceleratorLab>(LabSessionFactory.Create(config));
    }

    [Fact]
    public void CoulombForce_FollowsInverseSquareLawAndSign()
    {
        double q = AcceleratorPhysics.ElementaryChargeCoulombs;
        double f1 = AcceleratorPhysics.CoulombForce(q, q, 1.0);
        double f2 = AcceleratorPhysics.CoulombForce(q, q, 2.0);
        Assert.True(f1 > 0.0);
        Assert.Equal(f1 / 4.0, f2, 12);
        Assert.True(AcceleratorPhysics.CoulombForce(q, -q, 1.0) < 0.0);
        Assert.True(AcceleratorPhysics.CoulombForce(2.0 * q, q, 1.0) > AcceleratorPhysics.CoulombForce(q, q, 1.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => AcceleratorPhysics.CoulombForce(q, q, 0.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => AcceleratorPhysics.CoulombForce(q, q, double.NaN));
    }

    [Fact]
    public void RelativisticRelations_Hold()
    {
        const double mass = 0.938272;
        const double energy = 5.0;
        double momentum = AcceleratorPhysics.MomentumGeV(energy, mass);
        Assert.Equal(energy * energy, (momentum * momentum) + (mass * mass), 6);
        Assert.Equal(0.0, AcceleratorPhysics.MomentumGeV(mass * 0.5, mass));
        Assert.Equal(energy / mass, AcceleratorPhysics.RelativisticGamma(energy, mass), 10);

        double b1 = AcceleratorPhysics.MagneticFieldTesla(momentum, 30.0);
        double b2 = AcceleratorPhysics.MagneticFieldTesla(momentum, 60.0);
        Assert.True(b1 > 0.0);
        Assert.Equal(b1 / 2.0, b2, 10);
        Assert.Throws<ArgumentOutOfRangeException>(() => AcceleratorPhysics.MagneticFieldTesla(momentum, 0.0));
    }

    [Fact]
    public void Setup_IsDeterministicAndSeedDependent()
    {
        ParticleAcceleratorLab a = Create(12345UL, difficulty: 2);
        ParticleAcceleratorLab b = Create(12345UL, difficulty: 2);
        Assert.Equal(a.TargetEnergyGeV, b.TargetEnergyGeV);
        Assert.Equal(a.RingRadiusMeters, b.RingRadiusMeters);
        Assert.Equal(a.BeamCurrent, b.BeamCurrent);
        Assert.Equal(a.Species.Id, b.Species.Id);
        Assert.Equal(a.EnergyGeV, b.EnergyGeV);
        Assert.Equal(a.BeamSpread, b.BeamSpread);

        bool anyDifferent = false;
        for (ulong seed = 1; seed <= 8 && !anyDifferent; seed++)
        {
            ParticleAcceleratorLab other = Create(seed, difficulty: 2);
            anyDifferent = other.TargetEnergyGeV != a.TargetEnergyGeV
                || other.RingRadiusMeters != a.RingRadiusMeters
                || other.BeamCurrent != a.BeamCurrent
                || other.Species.Id != a.Species.Id;
        }

        Assert.True(anyDifferent);
        Assert.InRange(a.TargetEnergyGeV, 2.5, 7.5);
        Assert.InRange(a.RingRadiusMeters, 25.0, 60.0);
        Assert.InRange(a.BeamCurrent, 0.9, 2.1);
        Assert.InRange(a.EnergyToleranceRelative, 0.03, 0.08);
        Assert.InRange(a.CollisionSpreadLimit, 0.15, 0.23);
    }

    [Fact]
    public void Config_ClampsInvalidValues()
    {
        var config = new LabSessionConfig
        {
            Kind = LabKind.ParticleAccelerator,
            Seed = 7UL,
            Difficulty = 99,
            TimeLimitSeconds = 5000.0,
            Variant = -12,
        };
        config.Normalize();
        Assert.Equal(3, config.Difficulty);
        Assert.Equal(120.0, config.TimeLimitSeconds);
        Assert.Equal(0, config.Variant);
        Assert.Equal(LabConstants.MaxFrames, config.MaxFrames);

        config.Difficulty = -4;
        config.TimeLimitSeconds = double.NaN;
        config.Variant = 5000;
        config.Normalize();
        Assert.Equal(1, config.Difficulty);
        Assert.Equal(30.0, config.TimeLimitSeconds);
        Assert.Equal(999, config.Variant);
        Assert.Equal(900, config.MaxFrames);

        config.TimeLimitSeconds = 1.0;
        config.Normalize();
        Assert.Equal(5.0, config.TimeLimitSeconds);
        Assert.Equal(150, config.MaxFrames);

        config.Kind = (LabKind)77;
        config.Normalize();
        Assert.Equal(LabKind.ParticleAccelerator, config.Kind);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void AutoPilot_ReachesSuccessOnAllDifficulties(int difficulty)
    {
        for (ulong seed = 1; seed <= 5; seed++)
        {
            ParticleAcceleratorLab lab = RunAutoPilot(seed, difficulty);
            Assert.True(lab.IsFinished, $"Сессия seed={seed} d={difficulty} не завершилась.");
            Assert.True(
                lab.Outcome == LabOutcome.Success,
                $"seed={seed} d={difficulty}: {lab.Outcome}, score={lab.Score}, frame={lab.Frame}, E={lab.EnergyGeV:F3}/{lab.TargetEnergyGeV:F3}, spread={lab.BeamSpread:F3}/{lab.CollisionSpreadLimit:F2}, focus={lab.FocusStrength:F2}, rf={lab.RfGainGeVPerSecond:F1}; {lab.Summary}");
            Assert.InRange(lab.Score, 700, LabConstants.MaxScore);
            Assert.Single(lab.Discoveries);
            Assert.True(LabDiscoveryCatalog.TryGet(lab.Discoveries[0], out LabDiscovery? discovery));
            Assert.NotNull(discovery);
            Assert.Equal(LabKind.ParticleAccelerator, discovery!.Kind);
            Assert.True(lab.ActionLog.Count > 0);
        }
    }

    [Fact]
    public void IdenticalSeedAndScript_ProducesIdenticalResult()
    {
        for (ulong seed = 1; seed <= 6; seed++)
        {
            ParticleAcceleratorLab a = RunAutoPilot(seed, 2);
            ParticleAcceleratorLab b = RunAutoPilot(seed, 2);
            Assert.Equal(a.Outcome, b.Outcome);
            Assert.Equal(a.Score, b.Score);
            Assert.Equal(a.Frame, b.Frame);
            Assert.Equal(a.Summary, b.Summary);
            Assert.Equal(a.Discoveries, b.Discoveries);
            Assert.Equal(a.EnergyGeV, b.EnergyGeV);
            Assert.Equal(a.BeamSpread, b.BeamSpread);
            Assert.Equal(a.ActionLog.Count, b.ActionLog.Count);
        }
    }

    [Fact]
    public void FiringAtStart_IsFailWithLowScore()
    {
        ParticleAcceleratorLab lab = Create(42UL);
        Assert.True(lab.ApplyAction(LabAction.Primary));
        Assert.True(lab.IsFinished);
        Assert.Equal(LabOutcome.Fail, lab.Outcome);
        Assert.InRange(lab.Score, 0, 150);
        Assert.Empty(lab.Discoveries);
        Assert.False(lab.ApplyAction(LabAction.Up));
        int frame = lab.Frame;
        lab.StepFrame();
        Assert.Equal(frame, lab.Frame);
    }

    [Fact]
    public void UnfocusedBeam_IsLostAndFails()
    {
        ParticleAcceleratorLab lab = Create(42UL);
        for (int i = 0; i < 15; i++)
        {
            lab.ApplyAction(LabAction.Left);
        }

        Assert.Equal(0.0, lab.FocusStrength, 6);
        for (int i = 0; i < 300 && !lab.IsFinished; i++)
        {
            lab.StepFrame();
        }

        Assert.True(lab.IsFinished);
        Assert.Equal(LabOutcome.Fail, lab.Outcome);
        Assert.Contains("потерян", lab.Summary, StringComparison.OrdinalIgnoreCase);
        Assert.InRange(lab.Score, 0, 140);
    }

    [Fact]
    public void OverEnergy_QuenchesBeamAndFails()
    {
        ParticleAcceleratorLab lab = Create(9UL, timeLimit: 60.0);
        for (int i = 0; i < 10; i++)
        {
            lab.ApplyAction(LabAction.Up);
        }

        Assert.Equal(ParticleAcceleratorLab.MaxRfGain, lab.RfGainGeVPerSecond, 6);
        for (int i = 0; i < 600 && !lab.IsFinished; i++)
        {
            lab.StepFrame();
        }

        Assert.True(lab.IsFinished);
        Assert.Equal(LabOutcome.Fail, lab.Outcome);
        Assert.Contains("потолок", lab.Summary, StringComparison.OrdinalIgnoreCase);
        Assert.InRange(lab.Score, 0, 150);
    }

    [Fact]
    public void TimeoutWithoutCollision_IsFail()
    {
        ParticleAcceleratorLab lab = Create(5UL, timeLimit: 5.0);
        Assert.Equal(150, lab.MaxFrames);
        for (int i = 0; i < 149; i++)
        {
            lab.StepFrame();
        }

        Assert.False(lab.IsFinished);
        Assert.Equal(LabOutcome.InProgress, lab.Outcome);
        Assert.Equal(0, lab.Score);

        lab.StepFrame();
        Assert.True(lab.IsFinished);
        Assert.Equal(LabOutcome.Fail, lab.Outcome);
        Assert.InRange(lab.Score, 0, 100);
        Assert.Contains("Время вышло", lab.Summary);
        Assert.Equal(150, lab.Frame);

        int score = lab.Score;
        lab.StepFrame();
        Assert.Equal(150, lab.Frame);
        Assert.Equal(score, lab.Score);
    }

    [Fact]
    public void TimeoutWithBeamNearTarget_IsPartial()
    {
        ParticleAcceleratorLab lab = Create(21UL, timeLimit: 5.0);
        lab.ApplyAction(LabAction.Right); // фокус 0.70
        for (int i = 0; i < 7; i++)
        {
            lab.ApplyAction(LabAction.Up); // ВЧ 1.4
        }

        // Разгоняемся до цели и переводим ВЧ на удержание, чтобы дождаться таймаута рядом с целью.
        double holdRf = 0.35 + (0.05 * (lab.Difficulty - 1));
        bool ramping = true;
        while (!lab.IsFinished)
        {
            if (ramping && lab.EnergyGeV >= lab.TargetEnergyGeV)
            {
                ramping = false;
                while (lab.RfGainGeVPerSecond > holdRf + 1e-9)
                {
                    lab.ApplyAction(LabAction.Down);
                }
            }

            if (lab.BeamSpread > lab.CollisionSpreadLimit * 0.75 && lab.FocusStrength < 0.80)
            {
                lab.ApplyAction(LabAction.Right);
            }

            lab.StepFrame();
        }

        Assert.True(lab.IsFinished);
        Assert.Equal(LabOutcome.Partial, lab.Outcome);
        Assert.InRange(lab.Score, 200, 400);
        Assert.Empty(lab.Discoveries);
    }

    [Fact]
    public void Actions_RespectClampsAndIgnoreInvalid()
    {
        ParticleAcceleratorLab lab = Create(3UL);
        Assert.False(lab.ApplyAction(new LabAction((LabActionKind)999)));
        Assert.Empty(lab.ActionLog);

        for (int i = 0; i < 20; i++)
        {
            lab.ApplyAction(LabAction.Right);
        }

        Assert.Equal(1.0, lab.FocusStrength, 6);
        Assert.False(lab.ApplyAction(LabAction.Right));
        Assert.True(lab.ApplyAction(LabAction.Primary)); // Primary завершает сессию
        Assert.True(lab.IsFinished);
    }

    [Fact]
    public void PartialShot_AndFailShot_ScoreAndOutcomes()
    {
        bool sawPartial = false;
        for (ulong seed = 1; seed <= 10 && !sawPartial; seed++)
        {
            ParticleAcceleratorLab lab = Create(seed, difficulty: 1);
            lab.ApplyAction(LabAction.Right);
            for (int i = 0; i < 7; i++)
            {
                lab.ApplyAction(LabAction.Up);
            }

            double tolerance = lab.EnergyToleranceRelative;
            bool fired = false;
            for (int frame = 0; frame < 900 && !lab.IsFinished && !fired; frame++)
            {
                if (lab.EnergyGeV >= lab.TargetEnergyGeV * (1.0 + (1.6 * tolerance)))
                {
                    lab.ApplyAction(LabAction.Secondary);
                }

                double error = lab.EnergyErrorRelative;
                if (error >= tolerance * 1.2 && error <= tolerance * 1.6 && lab.BeamSpread <= lab.CollisionSpreadLimit)
                {
                    fired = lab.ApplyAction(LabAction.Primary);
                }

                if (!lab.IsFinished)
                {
                    lab.StepFrame();
                }
            }

            if (lab.IsFinished && lab.Outcome == LabOutcome.Partial)
            {
                sawPartial = true;
                Assert.InRange(lab.Score, 250, 550);
                Assert.Empty(lab.Discoveries);
            }
        }

        Assert.True(sawPartial, "Не удалось получить частичный результат при выстреле мимо допуска.");
    }

    private static ParticleAcceleratorLab RunAutoPilot(ulong seed, int difficulty)
    {
        ParticleAcceleratorLab lab = Create(seed, difficulty);
        double focusTarget = difficulty >= 3 ? 0.75 : 0.70;
        while (lab.FocusStrength < focusTarget - 1e-9)
        {
            lab.ApplyAction(LabAction.Right);
        }

        double holdRf = Math.Round((0.35 + (0.05 * (difficulty - 1))) / ParticleAcceleratorLab.RfGainStep, MidpointRounding.AwayFromZero)
            * ParticleAcceleratorLab.RfGainStep;
        for (int i = 0; i < 7; i++)
        {
            lab.ApplyAction(LabAction.Up); // ВЧ 1.4
        }

        bool ramping = true;
        for (int frame = 0; frame < lab.MaxFrames && !lab.IsFinished; frame++)
        {
            if (ramping && lab.EnergyGeV >= lab.TargetEnergyGeV)
            {
                ramping = false;
                lab.ApplyAction(LabAction.Secondary); // ВЧ в 0 — энергия падает на излучении
            }

            if (!ramping && lab.EnergyGeV <= lab.TargetEnergyGeV * (1.0 + (0.2 * lab.EnergyToleranceRelative)))
            {
                double current = lab.RfGainGeVPerSecond;
                if (current < holdRf - 1e-9)
                {
                    lab.ApplyAction(LabAction.Up);
                }
                else if (current > holdRf + 1e-9)
                {
                    lab.ApplyAction(LabAction.Down);
                }
            }

            if (lab.BeamSpread > lab.CollisionSpreadLimit * 0.75 && lab.FocusStrength < 0.80)
            {
                lab.ApplyAction(LabAction.Right);
            }

            if (!ramping
                && lab.EnergyErrorRelative <= lab.EnergyToleranceRelative * 0.5
                && lab.BeamSpread <= lab.CollisionSpreadLimit * 0.7)
            {
                lab.ApplyAction(LabAction.Primary);
                break;
            }

            lab.StepFrame();
        }

        return lab;
    }
}
