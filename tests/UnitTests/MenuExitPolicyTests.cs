using DarkSpace.Core.UI;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Политика выхода в главное меню: «да» держится 2 с вместо стандартных 3 с, а без незаписанной
/// смены (пре-ран/нет сессии) подтверждение пропускается вовсе.
/// </summary>
public class MenuExitPolicyTests
{
    [Fact]
    public void MenuExitHold_IsTwoSecondsAndSofterThanStandardTier()
    {
        Assert.Equal(2.0, DangerCooldown.MenuExitHoldSeconds);
        Assert.True(DangerCooldown.MenuExitHoldSeconds > 0.0);
        Assert.True(DangerCooldown.MenuExitHoldSeconds < DangerCooldown.StandardDurationSeconds);
        Assert.True(DangerCooldown.MenuExitHoldSeconds < DangerCooldown.DestructiveDurationSeconds);
    }

    [Fact]
    public void RequiresHold_ActiveRun_NeedsConfirmation()
    {
        Assert.True(MenuExitPolicy.RequiresHold(hasUnsavedRun: true));
        Assert.Equal(DangerCooldown.MenuExitHoldSeconds, MenuExitPolicy.EffectiveHoldSeconds(hasUnsavedRun: true));
    }

    [Fact]
    public void RequiresHold_NoUnsavedRun_SkipsConfirmation()
    {
        Assert.False(MenuExitPolicy.RequiresHold(hasUnsavedRun: false));
        Assert.Equal(0.0, MenuExitPolicy.EffectiveHoldSeconds(hasUnsavedRun: false));
    }

    [Fact]
    public void EffectiveHold_CompletesCooldownAtExactlyTwoSeconds()
    {
        var cooldown = new DangerCooldown();
        double duration = MenuExitPolicy.EffectiveHoldSeconds(hasUnsavedRun: true);
        Assert.True(cooldown.Begin(duration));

        int fired = 0;
        for (int i = 0; i < 119; i++)
        {
            fired += cooldown.Advance(1.0 / 60.0, held: true) ? 1 : 0;
        }

        // 119 кадров по 1/60 с ≈ 1.983 с — удержание ещё идёт.
        Assert.Equal(0, fired);
        Assert.True(cooldown.IsActive);
        Assert.True(cooldown.Progress01 > 0.99f);

        // 120-й кадр закрывает ровно 2 с и срабатывает один раз.
        fired += cooldown.Advance(1.0 / 60.0, held: true) ? 1 : 0;
        Assert.Equal(1, fired);
        Assert.False(cooldown.IsActive);
        Assert.False(cooldown.Advance(1.0 / 60.0, held: true));
    }

    [Fact]
    public void EffectiveHold_ReleaseStillCancelsMenuExit()
    {
        var cooldown = new DangerCooldown();
        Assert.True(cooldown.Begin(MenuExitPolicy.EffectiveHoldSeconds(hasUnsavedRun: true)));

        cooldown.Advance(1.0, held: true);
        Assert.True(cooldown.IsActive);

        // Отпустили «да» — подтверждение выхода в меню сбрасывается, как и раньше.
        Assert.False(cooldown.Advance(1.0 / 60.0, held: false));
        Assert.False(cooldown.IsActive);
        Assert.Equal(0.0, cooldown.ElapsedSeconds);
    }
}