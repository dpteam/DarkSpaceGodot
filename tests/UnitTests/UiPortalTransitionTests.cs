using System;
using DarkSpace.Core.UI;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Юнит-тесты чистой временной шкалы лёгкого in-place портального перехода UI:
/// длительности профилей, кривая absorb/progress, пик ровно один раз, зажим/NaN,
/// повторный запуск, реверс из раскрытия и отмена.
/// </summary>
public sealed class UiPortalTransitionTests
{
    private const float Tolerance = 1e-4f;

    [Fact]
    public void NormalProfile_TotalDuration_IsWithinShortUiWindow()
    {
        UiPortalDurations normal = UiPortalDurations.ForProfile(lowSpec: false);

        Assert.Equal(UiPortalDurations.NormalAbsorbSeconds, normal.AbsorbSeconds, 4);
        Assert.Equal(UiPortalDurations.NormalHoldSeconds, normal.HoldSeconds, 4);
        Assert.Equal(UiPortalDurations.NormalReleaseSeconds, normal.ReleaseSeconds, 4);
        Assert.InRange(normal.TotalSeconds, 0.12f, 0.22f);
        Assert.True(normal.IsValid);
    }

    [Fact]
    public void LowSpecProfile_IsShorterAndCheaper()
    {
        UiPortalDurations normal = UiPortalDurations.ForProfile(lowSpec: false);
        UiPortalDurations lowSpec = UiPortalDurations.ForProfile(lowSpec: true);

        Assert.Equal(UiPortalDurations.LowSpec, lowSpec);
        Assert.True(lowSpec.TotalSeconds < normal.TotalSeconds);
        Assert.True(lowSpec.TotalSeconds <= 0.12f);
        Assert.True(lowSpec.AbsorbSeconds < normal.AbsorbSeconds);
        Assert.True(lowSpec.ReleaseSeconds < normal.ReleaseSeconds);
        Assert.True(lowSpec.IsValid);
    }

    [Fact]
    public void Sanitize_ClampsInvalidAndNonPositiveDurations()
    {
        UiPortalDurations sanitized = UiPortalDurations.Sanitize(
            new UiPortalDurations(float.NaN, -5.0f, 0.0f));
        Assert.True(sanitized.IsValid);
        // NaN заменяется значением профиля по умолчанию, неположительные фазы зажимаются.
        Assert.Equal(UiPortalDurations.NormalAbsorbSeconds, sanitized.AbsorbSeconds, 4);
        Assert.Equal(0.0f, sanitized.HoldSeconds, 4);
        Assert.Equal(UiPortalDurations.MinPhaseSeconds, sanitized.ReleaseSeconds, 4);

        UiPortalDurations positiveInfinity = UiPortalDurations.Sanitize(
            new UiPortalDurations(float.PositiveInfinity, float.NegativeInfinity, float.PositiveInfinity),
            lowSpec: true);
        Assert.Equal(UiPortalDurations.LowSpec, positiveInfinity);
    }

    [Fact]
    public void Timeline_StartsIdle_WithZeroAbsorbAndProgress()
    {
        var timeline = new UiPortalTimeline();

        Assert.False(timeline.IsActive);
        Assert.Equal(UiPortalPhase.Idle, timeline.Phase);
        Assert.Equal(0.0f, timeline.Absorb, 4);
        Assert.Equal(0.0f, timeline.Progress, 4);
        Assert.False(timeline.IsOpaque);
    }

    [Fact]
    public void Timeline_AbsorbHoldRelease_HasExpectedCurve()
    {
        var timeline = new UiPortalTimeline();
        UiPortalDurations d = UiPortalDurations.Normal;
        int peakCalls = 0;
        timeline.Start(d);
        Assert.True(timeline.IsActive);
        Assert.Equal(UiPortalPhase.Absorbing, timeline.Phase);

        // Половина поглощения: smooth(0.5) = 0.5, progress = 0.25.
        bool completed = timeline.Advance(d.AbsorbSeconds * 0.5f, () => peakCalls++);
        Assert.False(completed);
        Assert.Equal(UiPortalPhase.Absorbing, timeline.Phase);
        Assert.Equal(0.5f, timeline.Absorb, 3);
        Assert.Equal(0.25f, timeline.Progress, 3);
        Assert.Equal(0, peakCalls);

        // Конец поглощения: портал непрозрачен, пик объявлен ровно один раз.
        completed = timeline.Advance(d.AbsorbSeconds * 0.5f, () => peakCalls++);
        Assert.False(completed);
        Assert.Equal(1, peakCalls);
        Assert.Equal(1.0f, timeline.Absorb, 4);
        Assert.Equal(0.5f, timeline.Progress, 4);
        Assert.True(timeline.IsOpaque);
        Assert.Equal(UiPortalPhase.Holding, timeline.Phase);

        // Удержание.
        completed = timeline.Advance(d.HoldSeconds, () => peakCalls++);
        Assert.False(completed);
        Assert.Equal(1, peakCalls);
        Assert.Equal(1.0f, timeline.Absorb, 4);
        Assert.True(timeline.IsActive);

        // Половина раскрытия.
        completed = timeline.Advance(d.ReleaseSeconds * 0.5f, () => peakCalls++);
        Assert.False(completed);
        Assert.Equal(0.5f, timeline.Absorb, 3);
        Assert.Equal(0.75f, timeline.Progress, 3);
        Assert.Equal(1, peakCalls);

        // Конец раскрытия: Idle, absorb = 0, progress = 1, завершение true.
        completed = timeline.Advance(d.ReleaseSeconds * 0.5f + 0.001f, () => peakCalls++);
        Assert.True(completed);
        Assert.False(timeline.IsActive);
        Assert.Equal(UiPortalPhase.Idle, timeline.Phase);
        Assert.Equal(0.0f, timeline.Absorb, 4);
        Assert.Equal(1.0f, timeline.Progress, 4);
        Assert.Equal(1, peakCalls);

        // Повторный Advance после завершения безопасен и не вызывает пик во второй раз.
        Assert.False(timeline.Advance(1.0f, () => peakCalls++));
        Assert.Equal(1, peakCalls);
    }

    [Fact]
    public void Timeline_LowSpec_HasShorterZeroHoldTimeline()
    {
        var timeline = new UiPortalTimeline();
        UiPortalDurations lowSpec = UiPortalDurations.ForProfile(lowSpec: true);
        int peakCalls = 0;
        timeline.Start(lowSpec);

        bool completed = timeline.Advance(lowSpec.AbsorbSeconds, () => peakCalls++);
        Assert.False(completed);
        Assert.Equal(1, peakCalls);
        Assert.Equal(1.0f, timeline.Absorb, 4);

        // При hold = 0 раскрытие начинается сразу; к концу полной длительности переход завершён.
        completed = timeline.Advance(lowSpec.ReleaseSeconds, () => peakCalls++);
        Assert.True(completed);
        Assert.Equal(1, peakCalls);
        Assert.Equal(0.0f, timeline.Absorb, 4);
    }

    [Fact]
    public void Timeline_LargeDelta_CrossesAllPhasesAndNotifiesPeakBeforeRelease()
    {
        var timeline = new UiPortalTimeline();
        UiPortalDurations d = UiPortalDurations.Normal;
        var order = new System.Collections.Generic.List<string>();
        timeline.Start(d);

        bool completed = timeline.Advance(d.TotalSeconds * 2.0f, () => order.Add("peak"));

        Assert.True(completed);
        Assert.Equal(new[] { "peak" }, order);
        Assert.Equal(UiPortalPhase.Idle, timeline.Phase);
        Assert.Equal(0.0f, timeline.Absorb, 4);
        Assert.Equal(1.0f, timeline.Progress, 4);
    }

    [Fact]
    public void Timeline_ProgressIsMonotonicAndClamped_ForManySteps()
    {
        var timeline = new UiPortalTimeline();
        UiPortalDurations d = UiPortalDurations.Normal;
        timeline.Start(d);
        float previousProgress = 0.0f;
        float previousAbsorb = 0.0f;
        bool reachedPeak = false;
        bool seenAbsorbDown = false;
        for (int i = 0; i < 200 && timeline.IsActive; i++)
        {
            timeline.Advance(0.002f);
            Assert.InRange(timeline.Absorb, 0.0f, 1.0f);
            Assert.InRange(timeline.Progress, 0.0f, 1.0f);
            Assert.True(timeline.Progress + Tolerance >= previousProgress);
            if (timeline.IsOpaque)
            {
                reachedPeak = true;
            }

            if (timeline.Phase == UiPortalPhase.Releasing || timeline.Phase == UiPortalPhase.Idle)
            {
                if (timeline.Absorb < previousAbsorb - Tolerance)
                {
                    seenAbsorbDown = true;
                }
            }
            else
            {
                Assert.True(timeline.Absorb + Tolerance >= previousAbsorb);
            }

            previousProgress = timeline.Progress;
            previousAbsorb = timeline.Absorb;
        }

        Assert.False(timeline.IsActive);
        Assert.True(reachedPeak);
        Assert.True(seenAbsorbDown);
        Assert.Equal(1.0f, timeline.Progress, 4);
    }

    [Fact]
    public void Timeline_NonFiniteAndNegativeDelta_AreIgnored()
    {
        var timeline = new UiPortalTimeline();
        timeline.Start(UiPortalDurations.Normal);
        timeline.Advance(0.02f);
        float absorbBefore = timeline.Absorb;
        float elapsedBefore = timeline.TotalElapsed;

        timeline.Advance(float.NaN);
        timeline.Advance(float.PositiveInfinity);
        timeline.Advance(-0.5f);

        Assert.Equal(absorbBefore, timeline.Absorb, 5);
        Assert.Equal(elapsedBefore, timeline.TotalElapsed, 5);
    }

    [Fact]
    public void Timeline_Restart_ResetsStateAndFiresPeakAgain()
    {
        var timeline = new UiPortalTimeline();
        UiPortalDurations d = UiPortalDurations.Normal;
        timeline.Start(d);
        int firstPeaks = 0;
        timeline.Advance(d.AbsorbSeconds, () => firstPeaks++);
        Assert.Equal(1, firstPeaks);
        timeline.Advance(d.ReleaseSeconds * 0.4f);
        Assert.Equal(UiPortalPhase.Releasing, timeline.Phase);

        // Повторный запуск (restart) сбрасывает прогресс и снова допускает пик.
        int secondPeaks = 0;
        timeline.Start(UiPortalDurations.LowSpec);
        Assert.Equal(UiPortalPhase.Absorbing, timeline.Phase);
        Assert.Equal(0.0f, timeline.Absorb, 4);
        Assert.Equal(0.0f, timeline.Progress, 4);
        Assert.False(timeline.IsOpaque);
        timeline.Advance(UiPortalDurations.LowSpec.AbsorbSeconds, () => secondPeaks++);
        Assert.Equal(1, secondPeaks);
        Assert.Equal(1.0f, timeline.Absorb, 4);
    }

    [Fact]
    public void Timeline_ReverseFromRelease_StartsAtCurrentAbsorbAndProgress()
    {
        var timeline = new UiPortalTimeline();
        UiPortalDurations d = UiPortalDurations.Normal;
        timeline.Start(d);
        timeline.Advance(d.AbsorbSeconds + d.HoldSeconds + (d.ReleaseSeconds * 0.5f));
        Assert.Equal(UiPortalPhase.Releasing, timeline.Phase);
        float absorb = timeline.Absorb;
        float progress = timeline.Progress;
        Assert.InRange(absorb, 0.01f, 0.99f);
        Assert.True(progress > 0.5f);

        int peaks = 0;
        timeline.Start(d, absorb, progress);
        Assert.Equal(UiPortalPhase.Absorbing, timeline.Phase);
        Assert.Equal(absorb, timeline.Absorb, 4);
        Assert.Equal(progress, timeline.Progress, 4);
        Assert.True(timeline.TotalSeconds < d.TotalSeconds);
        Assert.True(timeline.TotalSeconds >= d.ReleaseSeconds + d.HoldSeconds);

        bool completed = timeline.Advance(d.TotalSeconds * 2.0f, () => peaks++);
        Assert.True(completed);
        Assert.Equal(1, peaks);
        Assert.Equal(0.0f, timeline.Absorb, 4);
        Assert.Equal(1.0f, timeline.Progress, 4);
    }

    [Fact]
    public void Timeline_Cancel_StopsWithoutCallbacks()
    {
        var timeline = new UiPortalTimeline();
        timeline.Start(UiPortalDurations.Normal);
        int peaks = 0;
        timeline.Advance(0.02f, () => peaks++);
        timeline.Cancel();

        Assert.False(timeline.IsActive);
        Assert.Equal(UiPortalPhase.Idle, timeline.Phase);
        Assert.Equal(0.0f, timeline.Absorb, 4);
        Assert.Equal(0.0f, timeline.Progress, 4);
        Assert.False(timeline.Advance(1.0f, () => peaks++));
        Assert.Equal(0, peaks);
    }

    [Fact]
    public void Smooth01_ClampsAndSmooths()
    {
        Assert.Equal(0.0f, UiPortalTimeline.Smooth01(-1.0f), 4);
        Assert.Equal(0.0f, UiPortalTimeline.Smooth01(float.NaN), 4);
        Assert.Equal(1.0f, UiPortalTimeline.Smooth01(2.0f), 4);
        Assert.Equal(0.5f, UiPortalTimeline.Smooth01(0.5f), 4);
        Assert.Equal(0.15625f, UiPortalTimeline.Smooth01(0.25f), 4);
    }
}
