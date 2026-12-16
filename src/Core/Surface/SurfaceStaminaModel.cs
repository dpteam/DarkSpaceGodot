using System;

namespace DarkSpace.Core.Surface;

/// <summary>
/// Чистая модель выносливости прогулки: бег тратит силы, шаг и отдых их восстанавливают.
/// Из неё выводится тяжесть дыхания скафандра (звук и лёгкий «пульс» HUD): <see cref="Breath01"/>
/// и интервал вдохов. Значения не влияют на симуляцию и сохранения — только представление.
/// </summary>
/// <remarks>
/// Зависит только от скорости/опоры/режима и шага времени: одинаковая последовательность кадров
/// даёт одинаковое дыхание (детерминизм для тестов и повторов QA).
/// </remarks>
public sealed class SurfaceStaminaModel
{
    /// <summary>Максимальный запас выносливости, условные единицы.</summary>
    public const double MaxStamina = 100.0;

    /// <summary>Расход на бегу, единиц в секунду.</summary>
    public const double SprintDrainPerSecond = 14.0;

    /// <summary>Восстановление при обычной ходьбе, единиц в секунду.</summary>
    public const double WalkRegenPerSecond = 9.0;

    /// <summary>Восстановление в покое и в приседе, единиц в секунду.</summary>
    public const double IdleRegenPerSecond = 13.0;

    /// <summary>Порог тяжести дыхания, с которого слышен вдох, 0..1.</summary>
    public const double AudibleBreathThreshold = 0.35;

    /// <summary>Интервал вдохов при спокойном дыхании, секунды.</summary>
    public const double CalmBreathIntervalSeconds = 1.9;

    /// <summary>Интервал вдохов при сильной усталости, секунды.</summary>
    public const double WindedBreathIntervalSeconds = 0.85;

    private double _stamina = MaxStamina;

    /// <summary>Запас выносливости 0..<see cref="MaxStamina"/>.</summary>
    public double Stamina => _stamina;

    /// <summary>Запас выносливости 0..1.</summary>
    public double Stamina01 => _stamina / MaxStamina;

    /// <summary>Тяжесть дыхания 0..1 (0 — дышит ровно, 1 — выдохся).</summary>
    public double Breath01 => 1.0 - Stamina01;

    /// <summary>Слышно ли сейчас дыхание скафандра.</summary>
    public bool IsWinded => Breath01 >= AudibleBreathThreshold;

    /// <summary>Интервал между вдохами при текущей усталости, секунды.</summary>
    public double BreathIntervalSeconds
        => CalmBreathIntervalSeconds
            - ((CalmBreathIntervalSeconds - WindedBreathIntervalSeconds) * Math.Clamp(Breath01, 0.0, 1.0));

    /// <summary>Сбрасывает выносливость (вход в прогулку/выход из корабля).</summary>
    public void Reset() => _stamina = MaxStamina;

    /// <summary>Продвигает выносливость на шаг времени.</summary>
    /// <param name="deltaSeconds">Шаг времени, секунды.</param>
    /// <param name="horizontalSpeed">Горизонтальная скорость, м/с.</param>
    /// <param name="grounded">Стоит ли колобок на поверхности.</param>
    /// <param name="sneaking">Крадётся ли игрок (присед не утомляет).</param>
    public void Advance(double deltaSeconds, double horizontalSpeed, bool grounded, bool sneaking)
    {
        if (!double.IsFinite(deltaSeconds) || deltaSeconds <= 0.0)
        {
            return;
        }

        double dt = Math.Min(deltaSeconds, SurfaceWalker.MaxStepSeconds);
        double speed = double.IsFinite(horizontalSpeed) ? Math.Max(0.0, horizontalSpeed) : 0.0;
        bool sprinting = grounded && !sneaking && speed > SurfaceWalker.WalkSpeed + 0.15;
        double rate;
        if (sprinting)
        {
            rate = -SprintDrainPerSecond * Math.Clamp(speed / SurfaceWalker.SprintSpeed, 0.5, 1.0);
        }
        else if (speed >= SurfaceFootstepTracker.MinMoveSpeed)
        {
            rate = sneaking ? IdleRegenPerSecond * 0.6 : WalkRegenPerSecond;
        }
        else
        {
            rate = IdleRegenPerSecond;
        }

        _stamina = Math.Clamp(_stamina + (rate * dt), 0.0, MaxStamina);
    }
}