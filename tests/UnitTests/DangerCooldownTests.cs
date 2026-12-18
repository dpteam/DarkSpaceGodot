using DarkSpace.Core.UI;
using Xunit;

namespace DarkSpace.Tests.Unit;

public class DangerCooldownTests
{
    [Fact]
    public void DefaultDuration_IsInTenToFifteenSecondsRange()
    {
        Assert.InRange(DangerCooldown.DefaultDurationSeconds, 10.0, 15.0);
        var cooldown = new DangerCooldown();
        Assert.True(cooldown.Begin());
        Assert.Equal(DangerCooldown.DefaultDurationSeconds, cooldown.DurationSeconds);
    }

    [Fact]
    public void HoldTiers_SeparateDestructiveAndStandardDurations()
    {
        Assert.Equal(10.0, DangerCooldown.DestructiveDurationSeconds);
        Assert.Equal(3.0, DangerCooldown.StandardDurationSeconds);
        Assert.Equal(2.0, DangerCooldown.MenuExitHoldSeconds);
        Assert.Equal(DangerCooldown.DestructiveDurationSeconds, DangerCooldown.DefaultDurationSeconds);
        Assert.True(DangerCooldown.DestructiveDurationSeconds > DangerCooldown.StandardDurationSeconds);
        Assert.True(DangerCooldown.StandardDurationSeconds > DangerCooldown.MenuExitHoldSeconds);

        var standard = new DangerCooldown();
        Assert.True(standard.Begin(DangerCooldown.StandardDurationSeconds));
        int fired = 0;
        for (int i = 0; i < 300; i++)
        {
            if (standard.Advance(1.0 / 60.0, held: true))
            {
                fired++;
            }
        }

        Assert.Equal(1, fired);
        Assert.False(standard.IsActive);
    }

    [Fact]
    public void Begin_StartsInactiveProgressZero()
    {
        var cooldown = new DangerCooldown();

        Assert.False(cooldown.IsActive);
        Assert.Equal(0f, cooldown.Progress01);
        Assert.Equal(0, cooldown.Percent);
        Assert.Equal(0.0, cooldown.RemainingSeconds);

        Assert.True(cooldown.Begin(2.0));
        Assert.True(cooldown.IsActive);
        Assert.Equal(2.0, cooldown.DurationSeconds);
        Assert.Equal(0.0, cooldown.ElapsedSeconds);
        Assert.Equal(0f, cooldown.Progress01);
        Assert.Equal(2.0, cooldown.RemainingSeconds);
    }

    [Fact]
    public void Advance_WhileHeld_ProgressesAndCompletesExactlyOnce()
    {
        var cooldown = new DangerCooldown();
        cooldown.Begin(1.0);

        Assert.False(cooldown.Advance(0.25, held: true));
        Assert.True(cooldown.IsActive);
        Assert.Equal(0.25f, cooldown.Progress01, 4);
        Assert.Equal(25, cooldown.Percent);
        Assert.Equal(0.75, cooldown.RemainingSeconds, 6);

        Assert.False(cooldown.Advance(0.5, held: true));
        Assert.Equal(75, cooldown.Percent);

        Assert.True(cooldown.Advance(0.25, held: true));
        Assert.False(cooldown.IsActive);
        Assert.Equal(0f, cooldown.Progress01);
        Assert.Equal(0, cooldown.Percent);

        // Повторное продвижение после завершения ничего не делает.
        Assert.False(cooldown.Advance(10.0, held: true));
    }

    [Fact]
    public void Advance_Released_CancelsAndResetsProgress()
    {
        var cooldown = new DangerCooldown();
        cooldown.Begin(12.0);

        Assert.False(cooldown.Advance(5.0, held: true));
        Assert.True(cooldown.IsActive);
        Assert.True(cooldown.Progress01 > 0.4f);

        // Отпустили кнопку — мгновенная отмена, прогресс обнулён.
        Assert.False(cooldown.Advance(0.1, held: false));
        Assert.False(cooldown.IsActive);
        Assert.Equal(0f, cooldown.Progress01);
        Assert.Equal(0.0, cooldown.ElapsedSeconds);

        // Повторное нажатие начинает удержание с нуля.
        Assert.True(cooldown.Begin(12.0));
        Assert.Equal(0f, cooldown.Progress01);
        Assert.False(cooldown.Advance(5.0, held: true));
        Assert.True(cooldown.Progress01 < 0.45f);
    }

    [Fact]
    public void Advance_OvershootCompletesOnceAndClamps()
    {
        var cooldown = new DangerCooldown();
        cooldown.Begin(0.5);

        Assert.True(cooldown.Advance(5.0, held: true));
        Assert.False(cooldown.IsActive);
        Assert.False(cooldown.Advance(0.1, held: true));
    }

    [Fact]
    public void Begin_WhileActive_IsIgnored()
    {
        var cooldown = new DangerCooldown();
        cooldown.Begin(1.0);
        cooldown.Advance(0.4, held: true);

        Assert.False(cooldown.Begin(5.0));
        Assert.Equal(1.0, cooldown.DurationSeconds);
        Assert.Equal(0.4, cooldown.ElapsedSeconds, 6);
        Assert.Equal(40, cooldown.Percent);
    }

    [Fact]
    public void Cancel_ResetsStateAndAllowsNewBegin()
    {
        var cooldown = new DangerCooldown();
        cooldown.Begin(1.0);
        cooldown.Advance(0.6, held: true);
        cooldown.Cancel();

        Assert.False(cooldown.IsActive);
        Assert.Equal(0f, cooldown.Progress01);
        Assert.Equal(0.0, cooldown.ElapsedSeconds);
        Assert.False(cooldown.Advance(0.5, held: true));

        Assert.True(cooldown.Begin(0.8));
        Assert.Equal(0.8, cooldown.DurationSeconds);
        Assert.False(cooldown.Advance(0.79, held: true));
        Assert.True(cooldown.Advance(0.01, held: true));
    }

    [Fact]
    public void Begin_InvalidDuration_UsesDefault()
    {
        var cooldown = new DangerCooldown();

        Assert.True(cooldown.Begin(0.0));
        Assert.Equal(DangerCooldown.DefaultDurationSeconds, cooldown.DurationSeconds);

        cooldown.Cancel();
        Assert.True(cooldown.Begin(-3.0));
        Assert.Equal(DangerCooldown.DefaultDurationSeconds, cooldown.DurationSeconds);

        cooldown.Cancel();
        Assert.True(cooldown.Begin(double.NaN));
        Assert.Equal(DangerCooldown.DefaultDurationSeconds, cooldown.DurationSeconds);

        cooldown.Cancel();
        Assert.True(cooldown.Begin(double.PositiveInfinity));
        Assert.Equal(DangerCooldown.DefaultDurationSeconds, cooldown.DurationSeconds);
    }

    [Fact]
    public void Advance_InvalidDelta_KeepsProgressWhileHeld()
    {
        var cooldown = new DangerCooldown();
        cooldown.Begin(1.0);

        Assert.False(cooldown.Advance(0.0, held: true));
        Assert.False(cooldown.Advance(-1.0, held: true));
        Assert.False(cooldown.Advance(double.NaN, held: true));
        Assert.False(cooldown.Advance(double.PositiveInfinity, held: true));
        Assert.Equal(0.0, cooldown.ElapsedSeconds);
        Assert.Equal(0f, cooldown.Progress01);

        Assert.False(cooldown.Advance(0.5, held: true));
        Assert.Equal(50, cooldown.Percent);
    }

    [Fact]
    public void Advance_ManySmallFrames_CompletesAtDurationWhileHeld()
    {
        var cooldown = new DangerCooldown();
        cooldown.Begin(0.6);

        int fired = 0;
        for (int i = 0; i < 600; i++)
        {
            if (cooldown.Advance(1.0 / 60.0, held: true))
            {
                fired++;
            }
        }

        Assert.Equal(1, fired);
        Assert.False(cooldown.IsActive);
    }

    [Fact]
    public void Advance_TwelveSecondsHold_CompletesAtDefaultDuration()
    {
        var cooldown = new DangerCooldown();
        cooldown.Begin();

        int fired = 0;
        for (int i = 0; i < 720; i++)
        {
            if (cooldown.Advance(1.0 / 60.0, held: true))
            {
                fired++;
            }
        }

        Assert.Equal(1, fired);
        Assert.False(cooldown.IsActive);
    }

    [Fact]
    public void Percent_RoundsAwayFromZeroAndClamps()
    {
        var cooldown = new DangerCooldown();
        cooldown.Begin(1.0);

        cooldown.Advance(0.004, held: true);
        Assert.Equal(0, cooldown.Percent);

        cooldown.Cancel();
        cooldown.Begin(1.0);
        cooldown.Advance(0.005, held: true);
        Assert.Equal(1, cooldown.Percent);

        cooldown.Cancel();
        cooldown.Begin(1.0);
        cooldown.Advance(0.995, held: true);
        Assert.Equal(100, cooldown.Percent);
        Assert.True(cooldown.Advance(0.005, held: true));
    }

    [Fact]
    public void Progress_IsDeterministicAcrossSameInputs()
    {
        var a = new DangerCooldown();
        var b = new DangerCooldown();
        a.Begin(1.5);
        b.Begin(1.5);

        for (int i = 0; i < 40; i++)
        {
            a.Advance(0.025, held: true);
            b.Advance(0.025, held: true);
            Assert.Equal(a.Progress01, b.Progress01);
            Assert.Equal(a.ElapsedSeconds, b.ElapsedSeconds);
            Assert.Equal(a.IsActive, b.IsActive);
        }
    }
}
