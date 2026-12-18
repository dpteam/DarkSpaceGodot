using System;
using DarkSpace.Core.Onboarding;
using DarkSpace.Core.UI;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты времени жизни кратких подсказок HUD: показ 4–6 секунд, отсутствие «вечно висящих»
/// подсказок и повтор только в новой ситуации после паузы. Правила чистые (без Godot),
/// поэтому проверяются без запуска движка.
/// </summary>
public sealed class HudHintLifetimeTests
{
    [Theory]
    [InlineData(0.0, 5.0)]
    [InlineData(-3.0, 5.0)]
    [InlineData(1.0, 4.0)]
    [InlineData(3.9, 4.0)]
    [InlineData(4.5, 4.5)]
    [InlineData(6.0, 6.0)]
    [InlineData(30.0, 6.0)]
    public void ResolveVisibleSeconds_KeepsHintOnScreenOnlyFourToSixSeconds(double requested, double expected)
    {
        Assert.Equal(expected, HudHintLifetime.ResolveVisibleSeconds(requested), 6);
    }

    [Fact]
    public void ResolveVisibleSeconds_NonFiniteFallsBackToDefault()
    {
        Assert.Equal(
            HudHintLifetime.DefaultVisibleSeconds,
            HudHintLifetime.ResolveVisibleSeconds(double.NaN),
            6);
        Assert.Equal(
            HudHintLifetime.DefaultVisibleSeconds,
            HudHintLifetime.ResolveVisibleSeconds(double.PositiveInfinity),
            6);
        Assert.Equal(
            HudHintLifetime.DefaultVisibleSeconds,
            HudHintLifetime.ResolveVisibleSeconds(double.NegativeInfinity),
            6);
    }

    [Theory]
    [InlineData(0.0, 45.0)]
    [InlineData(-5.0, 45.0)]
    [InlineData(1.0, 20.0)]
    [InlineData(45.0, 45.0)]
    [InlineData(5000.0, 600.0)]
    public void ResolveRepeatCooldownSeconds_NeverLetsHintsRepeatFasterThanTwentySeconds(
        double requested,
        double expected)
    {
        Assert.Equal(expected, HudHintLifetime.ResolveRepeatCooldownSeconds(requested), 6);
    }

    [Fact]
    public void AssistProfiles_NeverAskForTipsLongerThanSixSeconds()
    {
        // Даже «Новичок» с QuickTipDurationSeconds = 10 не оставляет совет на экране дольше 6 с.
        foreach (AssistProfile profile in AssistProfiles.All)
        {
            double visible = HudHintLifetime.ResolveVisibleSeconds(profile.QuickTipDurationSeconds);
            Assert.InRange(visible, HudHintLifetime.MinVisibleSeconds, HudHintLifetime.MaxVisibleSeconds);
        }
    }

    [Fact]
    public void Present_ShowsHintThenHidesItByItself_AndDoesNotRepeatInSameContext()
    {
        var schedule = new HudHintSchedule();

        Assert.True(schedule.Present("flight.prompt", "dock", 0.0));
        Assert.True(schedule.IsVisible("flight.prompt", "dock", 3.0));
        Assert.True(schedule.Present("flight.prompt", "dock", 3.0));

        // Окно показа истекло — подсказка исчезает сама, без действий игрока.
        Assert.False(schedule.Present("flight.prompt", "dock", 5.1));
        Assert.False(schedule.IsVisible("flight.prompt", "dock", 5.1));

        // Та же ситуация больше не возвращает подсказку (никакого «вечно висящего» текста).
        Assert.False(schedule.Present("flight.prompt", "dock", 60.0));
        Assert.False(schedule.Present("flight.prompt", "dock", 3600.0));
    }

    [Fact]
    public void Present_NewContextRepeatsOnlyAfterCooldown()
    {
        var schedule = new HudHintSchedule();

        Assert.True(schedule.Present("flight.prompt", "dock", 0.0));

        // Новая ситуация сразу после смены — ещё нельзя (защита от мигания каждый кадр).
        Assert.False(schedule.Present("flight.prompt", "land", 1.0));
        Assert.False(schedule.Present("flight.prompt", "land", 1.0));

        // Через паузу новая ситуация показывает подсказку заново.
        Assert.True(schedule.Present("flight.prompt", "land", 2.0));
        Assert.True(schedule.Present("flight.prompt", "land", 2.5));
        Assert.True(schedule.IsVisible("flight.prompt", "land", 6.9));
        Assert.False(schedule.IsVisible("flight.prompt", "land", 7.0));
    }

    [Fact]
    public void Present_TracksDifferentHintsIndependently()
    {
        var schedule = new HudHintSchedule();

        Assert.True(schedule.Present("flight.prompt", "dock", 0.0));
        Assert.True(schedule.Present("flight.guide", "flight-start", 0.0));

        // Обе подсказки живут своим окном: продолжение показа не считается повтором.
        Assert.True(schedule.Present("flight.guide", "flight-start", 3.0));
        Assert.False(schedule.Present("flight.guide", "flight-start", 6.0));
        Assert.True(schedule.Present("flight.prompt", "dock", 2.0));
        Assert.Equal(2, schedule.Count);
    }

    [Fact]
    public void Present_IgnoresEmptyIdAndNonFiniteClock()
    {
        var schedule = new HudHintSchedule();

        Assert.False(schedule.Present(string.Empty, "dock", 0.0));
        Assert.False(schedule.Present("   ", "dock", 0.0));

        // Нечисловое время не бросает исключение и не создаёт «вечный» показ.
        Assert.True(schedule.Present("hint", "ctx", double.NaN));
        Assert.True(schedule.IsVisible("hint", "ctx", 0.0));
        Assert.False(schedule.IsVisible("hint", "ctx", 10.0));
        Assert.Equal(1, schedule.Count);
    }

    [Fact]
    public void Hide_StopsCurrentWindowButKeepsCooldownRule()
    {
        var schedule = new HudHintSchedule();

        Assert.True(schedule.Present("flight.prompt", "dock", 0.0));
        Assert.True(schedule.Hide("flight.prompt"));
        Assert.False(schedule.IsVisible("flight.prompt", "dock", 1.0));
        Assert.False(schedule.Present("flight.prompt", "dock", 1.0));
        Assert.False(schedule.Hide("unknown-hint"));
    }

    [Fact]
    public void RemainingSeconds_ReportsOnlyTheCurrentWindow()
    {
        var schedule = new HudHintSchedule(new HudHintLifetimeOptions(4.0, 2.0));

        Assert.Equal(0.0, schedule.RemainingSeconds("flight.prompt", "dock", 0.0), 6);
        Assert.True(schedule.Present("flight.prompt", "dock", 0.0));
        Assert.Equal(4.0, schedule.RemainingSeconds("flight.prompt", "dock", 0.0), 6);
        Assert.Equal(1.5, schedule.RemainingSeconds("flight.prompt", "dock", 2.5), 6);

        // Другая ситуация — уже не показ, остаток не считается.
        Assert.Equal(0.0, schedule.RemainingSeconds("flight.prompt", "land", 2.5), 6);
    }

    [Fact]
    public void Options_NormalizeOutOfRangeValues()
    {
        var tooShort = new HudHintLifetimeOptions(0.0, -10.0);
        Assert.Equal(HudHintLifetime.DefaultVisibleSeconds, tooShort.VisibleSeconds, 6);
        Assert.Equal(0.0, tooShort.ContextChangeCooldownSeconds, 6);

        var tooLong = new HudHintLifetimeOptions(100.0, 100.0);
        Assert.Equal(HudHintLifetime.MaxVisibleSeconds, tooLong.VisibleSeconds, 6);
        Assert.Equal(HudHintLifetime.MaxContextChangeCooldownSeconds, tooLong.ContextChangeCooldownSeconds, 6);

        var nan = new HudHintLifetimeOptions(double.NaN, double.NaN);
        Assert.Equal(HudHintLifetime.DefaultVisibleSeconds, nan.VisibleSeconds, 6);
        Assert.Equal(HudHintLifetime.DefaultContextChangeCooldownSeconds, nan.ContextChangeCooldownSeconds, 6);
    }

    [Fact]
    public void ComposeContext_JoinsTrimmedNonEmptyParts()
    {
        Assert.Equal("flight|dock|station-3", HudHintLifetime.ComposeContext(" flight ", null, "dock", "", "station-3"));
        Assert.Equal(string.Empty, HudHintLifetime.ComposeContext());
        Assert.Equal(string.Empty, HudHintLifetime.ComposeContext(null, "  "));
    }
}