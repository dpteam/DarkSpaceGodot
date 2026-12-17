using System;
using DarkSpace.Core.Npc.Sleep;
using Xunit;

namespace DarkSpace.Tests.Unit;

public class MicrophoneShoutTests
{
    private static ShoutThresholds FastThresholds() => new()
    {
        MinShoutLevel01 = 0.35f,
        MinShoutDurationSeconds = 0.35f,
        LevelAboveNoise01 = 0.18f,
        CooldownSeconds = 0.75f,
        Hysteresis01 = 0.04f,
        TooQuietFloor01 = 0.05f,
    };

    private static ShoutDetectorStatus FeedFor(MicrophoneShoutDetector detector, float level, float totalSeconds, float step = 0.05f)
    {
        ShoutDetectorStatus last = ShoutDetectorStatus.Idle;
        int steps = Math.Max(1, (int)MathF.Round(totalSeconds / step));
        for (int i = 0; i < steps; i++)
        {
            last = detector.FeedLevel(level, step);
        }

        return last;
    }

    [Fact]
    public void Thresholds_NormalizeClampsBadValues()
    {
        var thresholds = new ShoutThresholds
        {
            MinShoutLevel01 = 5.0f,
            MinShoutDurationSeconds = -1.0f,
            LevelAboveNoise01 = 9.0f,
            CalibrationSeconds = 0.0f,
            MaxNoiseFloor01 = float.NaN,
            Hysteresis01 = 9.0f,
            TooQuietFloor01 = 0.9f,
            CooldownSeconds = -5.0f,
        };
        thresholds.Normalize();
        Assert.InRange(thresholds.MinShoutLevel01, 0.05f, 0.95f);
        Assert.InRange(thresholds.MinShoutDurationSeconds, 0.05f, 5.0f);
        Assert.InRange(thresholds.LevelAboveNoise01, 0.02f, 0.8f);
        Assert.InRange(thresholds.CalibrationSeconds, 0.2f, 10.0f);
        Assert.InRange(thresholds.MaxNoiseFloor01, 0.05f, 0.8f);
        Assert.InRange(thresholds.Hysteresis01, 0.0f, 0.3f);
        Assert.InRange(thresholds.CooldownSeconds, 0.0f, 10.0f);
        Assert.True(thresholds.TooQuietFloor01 < thresholds.MinShoutLevel01);
    }

    [Fact]
    public void Thresholds_Effective_UsesNoiseFloorWhenHigher()
    {
        ShoutThresholds t = FastThresholds();
        Assert.Equal(0.35f, t.EffectiveThreshold01(0.05f), 3);
        Assert.Equal(0.48f, t.EffectiveThreshold01(0.30f), 3);
        Assert.Equal(0.98f, t.EffectiveThreshold01(5.0f), 3);
        Assert.Equal(0.35f, t.EffectiveThreshold01(float.NaN), 3);
    }

    [Fact]
    public void Detector_Disabled_AlwaysIdle()
    {
        var detector = new MicrophoneShoutDetector(FastThresholds(), enabled: false);
        for (int i = 0; i < 40; i++)
        {
            Assert.Equal(ShoutDetectorStatus.Idle, detector.FeedLevel(0.9f, 0.05f));
        }

        Assert.Equal(0, detector.DetectionCount);
        Assert.Equal(ShoutDetectorStatus.Idle, detector.Status);
    }

    [Fact]
    public void Detector_ApplySettings_DisablesAndUpdatesThresholds()
    {
        var detector = new MicrophoneShoutDetector(FastThresholds(), enabled: true);
        var settings = new NpcSleepSettings { MicrophoneEnabled = false };
        detector.ApplySettings(settings);
        Assert.False(detector.Enabled);
        Assert.Equal(ShoutDetectorStatus.Idle, detector.FeedLevel(0.9f, 0.5f));
        settings.MicrophoneEnabled = true;
        settings.Shout.MinShoutLevel01 = 0.5f;
        settings.Shout.Normalize();
        detector.ApplySettings(settings);
        Assert.True(detector.Enabled);
        Assert.Equal(0.5f, detector.Thresholds.MinShoutLevel01, 3);
        detector.ApplySettings(null);
        Assert.False(detector.Enabled);
    }

    [Fact]
    public void Detector_Silence_IsIdle()
    {
        var detector = new MicrophoneShoutDetector(FastThresholds());
        Assert.Equal(ShoutDetectorStatus.Idle, detector.FeedLevel(0.0, 0.1f));
        Assert.Equal(ShoutDetectorStatus.Idle, detector.Status);
        for (int i = 0; i < 10; i++)
        {
            Assert.Equal(ShoutDetectorStatus.Idle, detector.FeedLevel(0.02f, 0.1f));
        }
    }

    [Fact]
    public void Detector_TooQuiet_WhenBelowThresholdAboveFloor()
    {
        var detector = new MicrophoneShoutDetector(FastThresholds());
        Assert.Equal(ShoutDetectorStatus.TooQuiet, detector.FeedLevel(0.15f, 0.1f));
        Assert.Equal(ShoutDetectorStatus.TooQuiet, detector.FeedLevel(0.25f, 0.1f));
        Assert.Equal(0, detector.DetectionCount);
    }

    [Fact]
    public void Detector_HysteresisZone_IsIdle()
    {
        var detector = new MicrophoneShoutDetector(FastThresholds());
        Assert.Equal(ShoutDetectorStatus.Idle, detector.FeedLevel(0.33f, 0.1f));
    }

    [Fact]
    public void Detector_ShortLoud_IsShoutingNotDetected()
    {
        var detector = new MicrophoneShoutDetector(FastThresholds());
        Assert.Equal(ShoutDetectorStatus.Shouting, detector.FeedLevel(0.8f, 0.1f));
        Assert.Equal(ShoutDetectorStatus.Shouting, detector.FeedLevel(0.8f, 0.1f));
        Assert.Equal(0, detector.DetectionCount);
        Assert.True(detector.ShoutSeconds > 0.0f);
    }

    [Fact]
    public void Detector_SustainedLoud_IsDetectedAtMinDuration()
    {
        var detector = new MicrophoneShoutDetector(FastThresholds());
        ShoutDetectorStatus status = ShoutDetectorStatus.Idle;
        for (int i = 0; i < 10 && status != ShoutDetectorStatus.Detected; i++)
        {
            status = detector.FeedLevel(0.8f, 0.05f);
        }

        Assert.Equal(ShoutDetectorStatus.Detected, status);
        Assert.Equal(1, detector.DetectionCount);
        Assert.Equal(0.8f, detector.LastPeak01, 3);
        Assert.True(detector.LastDetectedDurationSeconds >= 0.35f);
        Assert.Equal(detector.Thresholds.CooldownSeconds, detector.CooldownRemaining, 3);
    }

    [Fact]
    public void Detector_Cooldown_BlocksImmediateSecondDetect()
    {
        var detector = new MicrophoneShoutDetector(FastThresholds());
        FeedFor(detector, 0.8f, 0.4f);
        Assert.Equal(1, detector.DetectionCount);
        Assert.Equal(ShoutDetectorStatus.Idle, detector.FeedLevel(0.9f, 0.1f));
        Assert.Equal(ShoutDetectorStatus.Idle, detector.FeedLevel(0.9f, 0.1f));
        Assert.Equal(1, detector.DetectionCount);
    }

    [Fact]
    public void Detector_AfterCooldown_DetectsAgain()
    {
        var detector = new MicrophoneShoutDetector(FastThresholds());
        FeedFor(detector, 0.8f, 0.4f);
        Assert.Equal(1, detector.DetectionCount);
        FeedFor(detector, 0.0f, 0.8f);
        FeedFor(detector, 0.8f, 0.5f);
        Assert.Equal(2, detector.DetectionCount);
    }

    [Fact]
    public void Detector_BriefGapDecaysShoutProgress()
    {
        var detector = new MicrophoneShoutDetector(FastThresholds());
        Assert.Equal(ShoutDetectorStatus.Shouting, detector.FeedLevel(0.8f, 0.2f));
        Assert.Equal(ShoutDetectorStatus.Shouting, detector.FeedLevel(0.8f, 0.1f));
        float before = detector.ShoutSeconds;
        Assert.Equal(ShoutDetectorStatus.Shouting, detector.FeedLevel(0.0f, 0.03f));
        Assert.True(detector.ShoutSeconds < before);
        // Короткий провал не сбрасывает крик полностью.
        Assert.Equal(ShoutDetectorStatus.Shouting, detector.FeedLevel(0.8f, 0.1f));
        Assert.Equal(ShoutDetectorStatus.Detected, detector.FeedLevel(0.8f, 0.1f));
    }

    [Fact]
    public void Detector_InvalidInputs_AreIgnored()
    {
        var detector = new MicrophoneShoutDetector(FastThresholds());
        Assert.Equal(ShoutDetectorStatus.Idle, detector.FeedLevel(float.NaN, 0.1f));
        Assert.Equal(ShoutDetectorStatus.Idle, detector.FeedLevel(float.PositiveInfinity, 0.1f));
        detector.FeedLevel(0.8f, 0.1f);
        float progress = detector.ShoutSeconds;
        detector.FeedLevel(0.8f, double.NaN);
        detector.FeedLevel(0.8f, 0.0);
        detector.FeedLevel(0.8f, -1.0);
        Assert.Equal(progress, detector.ShoutSeconds);
        Assert.Equal(0, detector.DetectionCount);
    }

    [Fact]
    public void Detector_Calibration_LowersOrRaisesNoiseFloor()
    {
        ShoutThresholds thresholds = FastThresholds();
        thresholds.CalibrationSeconds = 1.0f;
        var detector = new MicrophoneShoutDetector(thresholds);
        detector.BeginCalibration();
        Assert.True(detector.IsCalibrating);
        Assert.Equal(ShoutDetectorStatus.Idle, detector.FeedLevel(0.1f, 0.5f));
        Assert.True(detector.IsCalibrating);
        Assert.Equal(ShoutDetectorStatus.Idle, detector.FeedLevel(0.1f, 0.5f));
        Assert.True(detector.IsCalibrated);
        Assert.False(detector.IsCalibrating);
        Assert.InRange(detector.NoiseFloor01, 0.05f, 0.35f);
        Assert.True(detector.DynamicThreshold01 >= detector.Thresholds.MinShoutLevel01);
    }

    [Fact]
    public void Detector_CalibrationRaisedThreshold_BlocksModerateShout()
    {
        ShoutThresholds thresholds = FastThresholds();
        thresholds.CalibrationSeconds = 0.5f;
        var detector = new MicrophoneShoutDetector(thresholds);
        detector.BeginCalibration();
        detector.FeedLevel(0.32f, 0.25f);
        detector.FeedLevel(0.32f, 0.25f);
        Assert.True(detector.IsCalibrated);
        Assert.True(detector.NoiseFloor01 > 0.2f);
        Assert.True(detector.DynamicThreshold01 > 0.45f);
        Assert.Equal(ShoutDetectorStatus.TooQuiet, FeedFor(detector, 0.42f, 0.5f));
        Assert.Equal(0, detector.DetectionCount);
        FeedFor(detector, 0.7f, 0.5f);
        Assert.Equal(1, detector.DetectionCount);
    }

    [Fact]
    public void Detector_Recalibration_ReplacesOldFloor()
    {
        ShoutThresholds thresholds = FastThresholds();
        thresholds.CalibrationSeconds = 0.4f;
        var detector = new MicrophoneShoutDetector(thresholds);
        detector.BeginCalibration();
        detector.FeedLevel(0.3f, 0.2f);
        detector.FeedLevel(0.3f, 0.2f);
        float loud = detector.NoiseFloor01;
        detector.BeginCalibration();
        detector.FeedLevel(0.02f, 0.2f);
        detector.FeedLevel(0.02f, 0.2f);
        Assert.True(detector.NoiseFloor01 < loud);
    }

    [Fact]
    public void Detector_ComputeRmsLevel_HandlesSignalsAndBadInputs()
    {
        Assert.Equal(0.0f, MicrophoneShoutDetector.ComputeRmsLevel(ReadOnlySpan<float>.Empty));
        Assert.Equal(0.5f, MicrophoneShoutDetector.ComputeRmsLevel(new[] { 0.5f, 0.5f, 0.5f }), 3);
        Assert.Equal(0.0f, MicrophoneShoutDetector.ComputeRmsLevel(new[] { float.NaN, 0.0f }), 3);
        float[] sine = new float[200];
        for (int i = 0; i < sine.Length; i++)
        {
            sine[i] = MathF.Sin(i * 0.1f);
        }

        Assert.InRange(MicrophoneShoutDetector.ComputeRmsLevel(sine), 0.65f, 0.76f);
        Assert.Equal(1.0f, MicrophoneShoutDetector.ComputeRmsLevel(new[] { 5.0f, -5.0f }), 3);
    }

    [Fact]
    public void Detector_FeedFrame_UsesRmsLevel()
    {
        var detector = new MicrophoneShoutDetector(FastThresholds());
        float[] quiet = new float[64];
        Array.Fill(quiet, 0.03f);
        Assert.Equal(ShoutDetectorStatus.Idle, detector.FeedFrame(quiet, 0.1f));
        float[] loud = new float[64];
        Array.Fill(loud, 0.6f);
        ShoutDetectorStatus status = ShoutDetectorStatus.Idle;
        for (int i = 0; i < 10 && status != ShoutDetectorStatus.Detected; i++)
        {
            status = detector.FeedFrame(loud, 0.05f);
        }

        Assert.Equal(ShoutDetectorStatus.Detected, status);
        Assert.Equal(1, detector.DetectionCount);
    }

    [Fact]
    public void Detector_FallbackShout_AlwaysPassesThresholds()
    {
        ShoutThresholds thresholds = FastThresholds();
        (float peak, float duration) = MicrophoneShoutDetector.FallbackShout(thresholds);
        Assert.True(peak >= thresholds.MinShoutLevel01);
        Assert.True(duration >= thresholds.MinShoutDurationSeconds);
        WakeResult result = WakeService.Evaluate(
            new NpcSleepRecord { NpcId = "sleeper", State = NpcSleepStateKind.Sleeping, Role = SleepRole.Passenger, LastUpdatedSecond = 10 },
            new WakeRequest { NpcId = "sleeper", Method = WakeMethod.MicrophoneShout, GameSecond = 10, Volume01 = peak, DurationSeconds = duration },
            1,
            2,
            thresholds);
        Assert.True(result.Outcome is WakeOutcome.Woken or WakeOutcome.GrumpyWoken);
    }

    [Fact]
    public void Detector_TriggerFallbackShout_WorksEvenWhenDisabled()
    {
        var detector = new MicrophoneShoutDetector(FastThresholds(), enabled: false);
        Assert.Equal(ShoutDetectorStatus.Detected, detector.TriggerFallbackShout());
        Assert.Equal(1, detector.DetectionCount);
        Assert.True(detector.LastPeak01 > 0.3f);
        Assert.True(detector.CooldownRemaining > 0.0f);
        Assert.Equal(ShoutDetectorStatus.Idle, FeedFor(detector, 0.9f, 0.3f)); // disabled → Idle
        Assert.Equal(1, detector.DetectionCount);
    }

    [Fact]
    public void Detector_Reset_ClearsRuntimeState()
    {
        var detector = new MicrophoneShoutDetector(FastThresholds());
        detector.BeginCalibration();
        detector.FeedLevel(0.1f, 0.5f);
        detector.FeedLevel(0.1f, 0.5f);
        FeedFor(detector, 0.8f, 0.4f, 0.05f);
        detector.Reset();
        Assert.Equal(ShoutDetectorStatus.Idle, detector.Status);
        Assert.False(detector.IsCalibrated);
        Assert.False(detector.IsCalibrating);
        Assert.Equal(0, detector.DetectionCount);
        Assert.Equal(0.0f, detector.CooldownRemaining);
        Assert.Equal(0.0f, detector.ShoutSeconds);
        Assert.True(detector.Enabled);
    }

    [Fact]
    public void Detector_ExactThreshold_CountsAsLoud()
    {
        var detector = new MicrophoneShoutDetector(FastThresholds());
        Assert.Equal(ShoutDetectorStatus.Shouting, detector.FeedLevel(0.35f, 0.1f));
        Assert.Equal(ShoutDetectorStatus.Detected, FeedFor(detector, 0.35f, 0.3f, 0.1f));
        Assert.Equal(1, detector.DetectionCount);
    }
}
