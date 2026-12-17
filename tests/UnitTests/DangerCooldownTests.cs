using DarkSpace.Core.UI;
using Xunit;

namespace DarkSpace.Tests.Unit;

public class DangerCooldownTests
{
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
    public void Advance_ProgressesAndCompletesExactlyOnce()
    {
        var cooldown = new DangerCooldown();
        cooldown.Begin(1.0);

        Assert.False(cooldown.Advance(0.25));
        Assert.True(cooldown.IsActive);
        Assert.Equal(0.25f, cooldown.Progress01, 4);
        Assert.Equal(25, cooldown.Percent);
        Assert.Equal(0.75, cooldown.RemainingSeconds, 6);

        Assert.False(cooldown.Advance(0.5));
        Assert.Equal(75, cooldown.Percent);

        Assert.True(cooldown.Advance(0.25));
        Assert.False(cooldown.IsActive);
        Assert.Equal(0f, cooldown.Progress01);
        Assert.Equal(0, cooldown.Percent);

        // Повторное продвижение после завершения ничего не делает.
        Assert.False(cooldown.Advance(10.0));
    }

    [Fact]
    public void Advance_OvershootCompletesOnceAndClamps()
    {
        var cooldown = new DangerCooldown();
        cooldown.Begin(0.5);

        Assert.True(cooldown.Advance(5.0));
        Assert.False(cooldown.IsActive);
        Assert.False(cooldown.Advance(0.1));
    }

    [Fact]
    public void Begin_WhileActive_IsIgnored()
    {
        var cooldown = new DangerCooldown();
        cooldown.Begin(1.0);
        cooldown.Advance(0.4);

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
        cooldown.Advance(0.6);
        cooldown.Cancel();

        Assert.False(cooldown.IsActive);
        Assert.Equal(0f, cooldown.Progress01);
        Assert.Equal(0.0, cooldown.ElapsedSeconds);
        Assert.False(cooldown.Advance(0.5));

        Assert.True(cooldown.Begin(0.8));
        Assert.Equal(0.8, cooldown.DurationSeconds);
        Assert.False(cooldown.Advance(0.79));
        Assert.True(cooldown.Advance(0.01));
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
    public void Advance_InvalidDelta_DoesNotBreakProgress()
    {
        var cooldown = new DangerCooldown();
        cooldown.Begin(1.0);

        Assert.False(cooldown.Advance(0.0));
        Assert.False(cooldown.Advance(-1.0));
        Assert.False(cooldown.Advance(double.NaN));
        Assert.False(cooldown.Advance(double.PositiveInfinity));
        Assert.Equal(0.0, cooldown.ElapsedSeconds);
        Assert.Equal(0f, cooldown.Progress01);

        Assert.False(cooldown.Advance(0.5));
        Assert.Equal(50, cooldown.Percent);
    }

    [Fact]
    public void Advance_ManySmallFrames_CompletesAtDuration()
    {
        var cooldown = new DangerCooldown();
        cooldown.Begin(0.6);

        int fired = 0;
        for (int i = 0; i < 600; i++)
        {
            if (cooldown.Advance(1.0 / 60.0))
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

        cooldown.Advance(0.004);
        Assert.Equal(0, cooldown.Percent);

        cooldown.Cancel();
        cooldown.Begin(1.0);
        cooldown.Advance(0.005);
        Assert.Equal(1, cooldown.Percent);

        cooldown.Cancel();
        cooldown.Begin(1.0);
        cooldown.Advance(0.995);
        Assert.Equal(100, cooldown.Percent);
        Assert.True(cooldown.Advance(0.005));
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
            a.Advance(0.025);
            b.Advance(0.025);
            Assert.Equal(a.Progress01, b.Progress01);
            Assert.Equal(a.ElapsedSeconds, b.ElapsedSeconds);
            Assert.Equal(a.IsActive, b.IsActive);
        }
    }
}
