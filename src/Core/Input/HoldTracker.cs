using System;

namespace DarkSpace.Core.Input;

/// <summary>
/// Учёт удержания кнопки для подтверждения опасного действия (расторжение контракта,
/// выход в меню с корня). Не зависит от FPS: копит delta только пока кнопка нажата,
/// срабатывает один раз до отпускания.
/// </summary>
public sealed class HoldTracker
{
    private double _elapsed;
    private bool _fired;

    /// <summary>Сколько секунд кнопка удерживается подряд.</summary>
    public double Elapsed => _elapsed;

    /// <summary>Сработало ли подтверждение в текущем удержании.</summary>
    public bool Fired => _fired;

    /// <summary>Сбросить прогресс (например, при отпускании или смене контекста).</summary>
    public void Reset()
    {
        _elapsed = 0.0;
        _fired = false;
    }

    /// <summary>Доля выполнения 0..1 для полоски прогресса.</summary>
    public double Progress01(double durationSeconds)
    {
        if (!double.IsFinite(durationSeconds) || durationSeconds <= 0.0)
        {
            return _fired ? 1.0 : 0.0;
        }

        return Math.Clamp(_elapsed / durationSeconds, 0.0, 1.0);
    }

    /// <summary>
    /// Продвигает удержание на кадр. Возвращает <see langword="true"/> ровно один раз,
    /// когда накопленное время достигает <paramref name="durationSeconds"/>.
    /// </summary>
    /// <param name="deltaSeconds">Кадровое время, с.</param>
    /// <param name="pressed">Нажата ли кнопка в этом кадре.</param>
    /// <param name="durationSeconds">Требуемая длительность удержания, с.</param>
    public bool Advance(double deltaSeconds, bool pressed, double durationSeconds)
    {
        if (!pressed)
        {
            Reset();
            return false;
        }

        double duration = double.IsFinite(durationSeconds) && durationSeconds > 0.0 ? durationSeconds : InputTuning.HoldSeconds;
        if (_fired)
        {
            _elapsed = duration;
            return false;
        }

        if (double.IsFinite(deltaSeconds) && deltaSeconds > 0.0)
        {
            _elapsed = Math.Min(duration, _elapsed + deltaSeconds);
        }

        if (_elapsed + 1e-9 >= duration)
        {
            _fired = true;
            return true;
        }

        return false;
    }
}
