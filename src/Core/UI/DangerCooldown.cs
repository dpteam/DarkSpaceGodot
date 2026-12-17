using System;

namespace DarkSpace.Core.UI;

/// <summary>
/// Анимированный кулдаун опасной кнопки («загрузка» внутри кнопки): запускается нажатием,
/// копит время по кадрам и ровно один раз сообщает о завершении. Пока кулдаун активен,
/// повторные нажатия игнорируются; отмена (<see cref="Cancel"/>) сбрасывает прогресс.
/// Не зависит от FPS и внешних часов — только от переданных delta.
/// </summary>
public sealed class DangerCooldown
{
    /// <summary>Длительность по умолчанию для опасных подтверждений, с.</summary>
    public const double DefaultDurationSeconds = 1.15;

    private double _duration;
    private double _elapsed;
    private bool _active;

    /// <summary>Идёт ли сейчас анимированный кулдаун.</summary>
    public bool IsActive => _active;

    /// <summary>Длительность текущего/последнего кулдауна, с.</summary>
    public double DurationSeconds => _duration;

    /// <summary>Сколько секунд уже накоплено, с.</summary>
    public double ElapsedSeconds => _elapsed;

    /// <summary>Сколько секунд осталось до срабатывания, с (0 вне кулдауна).</summary>
    public double RemainingSeconds => _active ? Math.Max(0.0, _duration - _elapsed) : 0.0;

    /// <summary>Доля заполнения 0..1 для анимации кнопки.</summary>
    public float Progress01
    {
        get
        {
            if (!_active)
            {
                return 0f;
            }

            if (_duration <= 0.0)
            {
                return 1f;
            }

            return (float)Math.Clamp(_elapsed / _duration, 0.0, 1.0);
        }
    }

    /// <summary>Процент заполнения 0..100 (для подписи на кнопке).</summary>
    public int Percent => (int)Math.Round(Progress01 * 100f, MidpointRounding.AwayFromZero);

    /// <summary>
    /// Запускает кулдаун. Если он уже активен, повторный запуск игнорируется.
    /// Некорректная длительность заменяется на <see cref="DefaultDurationSeconds"/>.
    /// </summary>
    /// <param name="durationSeconds">Длительность, с.</param>
    /// <returns><see langword="true"/> — кулдаун запущен этим вызовом.</returns>
    public bool Begin(double durationSeconds = DefaultDurationSeconds)
    {
        if (_active)
        {
            return false;
        }

        _duration = double.IsFinite(durationSeconds) && durationSeconds > 0.0
            ? durationSeconds
            : DefaultDurationSeconds;
        _elapsed = 0.0;
        _active = true;
        return true;
    }

    /// <summary>
    /// Продвигает кулдаун на кадр. Возвращает <see langword="true"/> ровно один раз,
    /// когда прогресс достигает 100% (после этого кулдаун перестаёт быть активным).
    /// </summary>
    /// <param name="deltaSeconds">Кадровое время, с.</param>
    public bool Advance(double deltaSeconds)
    {
        if (!_active)
        {
            return false;
        }

        if (double.IsFinite(deltaSeconds) && deltaSeconds > 0.0)
        {
            _elapsed = Math.Min(_duration, _elapsed + deltaSeconds);
        }

        if (_elapsed + 1e-9 >= _duration)
        {
            _elapsed = _duration;
            _active = false;
            return true;
        }

        return false;
    }

    /// <summary>Отменяет кулдаун и сбрасывает прогресс.</summary>
    public void Cancel()
    {
        _active = false;
        _elapsed = 0.0;
        _duration = 0.0;
    }

    /// <summary>Синоним <see cref="Cancel"/> для сброса состояния при открытии/закрытии панели.</summary>
    public void Reset() => Cancel();
}
