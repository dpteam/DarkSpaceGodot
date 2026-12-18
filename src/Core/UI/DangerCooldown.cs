using System;

namespace DarkSpace.Core.UI;

/// <summary>
/// Анимированное удержание опасной кнопки («загрузка» внутри кнопки): игрок должен
/// зажать кнопку и непрерывно удерживать её <see cref="DefaultDurationSeconds"/> секунд
/// (10 с, в диапазоне 10–15 с). Прогресс копится только пока кнопка удерживается;
/// отпускание или <see cref="Cancel"/> мгновенно сбрасывает прогресс. По завершении
/// удержания ровно один раз возвращается <see langword="true"/>.
/// Не зависит от FPS и внешних часов — только от переданных delta и флага удержания.
/// </summary>
public sealed class DangerCooldown
{
    /// <summary>Длительность удержания для самых опасных действий (сброс всех ачивок, удаление сохранения), с.</summary>
    public const double DestructiveDurationSeconds = 10.0;

    /// <summary>
    /// Длительность удержания для менее опасных подтверждений (перезапись сохранения, выход из игры), с.
    /// Выход в главное меню мягче — см. <see cref="MenuExitHoldSeconds"/>.
    /// </summary>
    public const double StandardDurationSeconds = 3.0;

    /// <summary>
    /// Длительность удержания для выхода в главное меню из паузы, с: самый частый и наименее
    /// разрушительный пункт, поэтому 2 с вместо стандартных 3 с. Политику «нужно ли удержание
    /// вообще» задаёт <see cref="MenuExitPolicy"/>.
    /// </summary>
    public const double MenuExitHoldSeconds = 2.0;

    /// <summary>Длительность удержания по умолчанию для самых опасных подтверждений, с.</summary>
    public const double DefaultDurationSeconds = DestructiveDurationSeconds;

    private double _duration;
    private double _elapsed;
    private bool _active;

    /// <summary>Идёт ли сейчас удержание.</summary>
    public bool IsActive => _active;

    /// <summary>Длительность текущего/последнего удержания, с.</summary>
    public double DurationSeconds => _duration;

    /// <summary>Сколько секунд уже накоплено удержанием, с.</summary>
    public double ElapsedSeconds => _elapsed;

    /// <summary>Сколько секунд осталось удерживать, с (0 вне удержания).</summary>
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
    /// Начинает удержание. Если удержание уже идёт, повторный запуск игнорируется.
    /// Некорректная длительность заменяется на <see cref="DefaultDurationSeconds"/>.
    /// </summary>
    /// <param name="durationSeconds">Длительность удержания, с.</param>
    /// <returns><see langword="true"/> — удержание начато этим вызовом.</returns>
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
    /// Продвигает удержание на кадр. Пока <paramref name="held"/> равен <see langword="true"/>,
    /// прогресс растёт; если кнопку отпустили — прогресс сбрасывается (отмена).
    /// Возвращает <see langword="true"/> ровно один раз, когда удержание достигает 100%.
    /// </summary>
    /// <param name="deltaSeconds">Кадровое время, с.</param>
    /// <param name="held">Удерживается ли кнопка в этом кадре.</param>
    public bool Advance(double deltaSeconds, bool held)
    {
        if (!_active)
        {
            return false;
        }

        if (!held)
        {
            Cancel();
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

    /// <summary>Отменяет удержание и сбрасывает прогресс.</summary>
    public void Cancel()
    {
        _active = false;
        _elapsed = 0.0;
        _duration = 0.0;
    }

    /// <summary>Синоним <see cref="Cancel"/> для сброса состояния при открытии/закрытии панели.</summary>
    public void Reset() => Cancel();
}
