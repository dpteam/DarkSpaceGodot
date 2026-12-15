using System;

namespace DarkSpace.Core.UI;

/// <summary>Фаза in-place портального перехода интерфейса.</summary>
public enum UiPortalPhase
{
    /// <summary>Переход не идёт.</summary>
    Idle,

    /// <summary>Старый кадр втягивается в портал (absorb 0 → 1).</summary>
    Absorbing,

    /// <summary>Портал непрозрачен (absorb = 1); под ним можно менять панель.</summary>
    Holding,

    /// <summary>Новый кадр раскрывается из портала (absorb 1 → 0).</summary>
    Releasing,
}

/// <summary>
/// Чистая детерминированная временная шкала лёгкого UI-перехода: absorb/progress по времени,
/// фазы, пик и завершение. Без Godot-типов, случайности и системного времени — пригодна для
/// unit-тестов и переиспользования в любом оверлее.
/// </summary>
/// <remarks>
/// <para>
/// Таймлайн поддерживает повторный запуск (<see cref="Start"/> из любого состояния — restart),
/// отмену (<see cref="Cancel"/>) и реверс из фазы раскрытия: если передать текущие
/// <see cref="Absorb"/> и <see cref="Progress"/> как стартовые, переход плавно разворачивается
/// обратно к непрозрачному порталу без скачка.
/// </para>
/// <para>
/// Метод <see cref="Advance"/> корректно обрабатывает большие дельты (переход через несколько фаз
/// за один вызов) и вызывает <c>onPeak</c> ровно один раз, когда портал впервые становится
/// непрозрачным, ДО продолжения раскрытия. Это позволяет вызывающему коду подменить содержимое
/// под непрозрачным порталом.
/// </para>
/// </remarks>
public sealed class UiPortalTimeline
{
    private UiPortalDurations _durations = UiPortalDurations.Normal;
    private float _phaseElapsed;
    private float _absorbDuration;
    private float _holdDuration;
    private float _releaseDuration;
    private float _startAbsorb;
    private float _startProgress;
    private float _peakProgress;
    private float _releaseStartAbsorb;
    private bool _peakNotified;

    /// <summary>Текущая фаза перехода.</summary>
    public UiPortalPhase Phase { get; private set; } = UiPortalPhase.Idle;

    /// <summary>Санитизированные длительности текущего (или последнего) перехода.</summary>
    public UiPortalDurations Durations => _durations;

    /// <summary>Время, прошедшее в текущей фазе, секунды.</summary>
    public float PhaseElapsed => _phaseElapsed;

    /// <summary>Полное время с момента <see cref="Start"/>, секунды (не превышает <see cref="Durations"/>).</summary>
    public float TotalElapsed { get; private set; }

    /// <summary>Идёт ли переход сейчас (любая активная фаза).</summary>
    public bool IsActive => Phase != UiPortalPhase.Idle;

    /// <summary>Портал сейчас полностью непрозрачен (удержание или absorb ≥ 0.999).</summary>
    public bool IsOpaque => IsActive && Absorb >= 0.999f;

    /// <summary>Текущее значение absorb (0 — исходный кадр, 1 — чистый портал).</summary>
    public float Absorb { get; private set; }

    /// <summary>Текущий прогресс перехода (0 → 1), монотонный на всём переходе.</summary>
    public float Progress { get; private set; }

    /// <summary>Полная (расчётная) длительность текущего перехода, секунды.</summary>
    public float TotalSeconds => _absorbDuration + _holdDuration + _releaseDuration;

    /// <summary>
    /// Запускает переход (или перезапускает/разворачивает уже идущий). Сбрасывает состояние пика.
    /// </summary>
    /// <param name="durations">Длительности фаз.</param>
    /// <param name="startAbsorb">Стартовый absorb (0 для обычного запуска, текущий absorb для реверса).</param>
    /// <param name="startProgress">Стартовый progress (0 для обычного запуска, текущий progress для реверса).</param>
    public void Start(UiPortalDurations durations, float startAbsorb = 0.0f, float startProgress = 0.0f)
    {
        _durations = UiPortalDurations.Sanitize(durations);
        _startAbsorb = float.IsFinite(startAbsorb) ? Math.Clamp(startAbsorb, 0.0f, 1.0f) : 0.0f;
        _startProgress = float.IsFinite(startProgress) ? Math.Clamp(startProgress, 0.0f, 0.99f) : 0.0f;
        _peakProgress = MathF.Max(_startProgress, 0.5f);

        // Если стартуем из частично раскрытого состояния, оставшийся путь до портала короче.
        _absorbDuration = MathF.Max(
            UiPortalDurations.MinPhaseSeconds,
            _durations.AbsorbSeconds * (1.0f - _startAbsorb));
        _holdDuration = _durations.HoldSeconds;
        _releaseDuration = _durations.ReleaseSeconds;
        _releaseStartAbsorb = 1.0f;

        Phase = UiPortalPhase.Absorbing;
        _phaseElapsed = 0.0f;
        TotalElapsed = 0.0f;
        Absorb = _startAbsorb;
        Progress = _startProgress;
        _peakNotified = false;
    }

    /// <summary>Отменяет переход: состояние сбрасывается в <see cref="UiPortalPhase.Idle"/> без вызова callback-ов.</summary>
    public void Cancel()
    {
        Phase = UiPortalPhase.Idle;
        _phaseElapsed = 0.0f;
        TotalElapsed = 0.0f;
        Absorb = 0.0f;
        Progress = 0.0f;
        _peakNotified = false;
    }

    /// <summary>
    /// Продвигает переход на <paramref name="delta"/> секунд. Отрицательные/NaN/∞ значения
    /// игнорируются (как 0). Вызывает <paramref name="onPeak"/> один раз при достижении
    /// непрозрачного портала.
    /// </summary>
    /// <param name="delta">Шаг времени, секунды.</param>
    /// <param name="onPeak">Callback пика (под непрозрачным порталом); может быть null.</param>
    /// <returns><see langword="true"/>, если переход полностью завершён этим вызовом.</returns>
    public bool Advance(float delta, Action? onPeak = null)
    {
        if (Phase == UiPortalPhase.Idle)
        {
            return false;
        }

        if (!float.IsFinite(delta) || delta < 0.0f)
        {
            delta = 0.0f;
        }

        float remaining = delta;
        bool completed = false;

        // Ограничение витков защищает от зависания на экстремально большом delta.
        int guard = 0;
        while (Phase != UiPortalPhase.Idle && guard++ < 8)
        {
            float consumed;
            switch (Phase)
            {
                case UiPortalPhase.Absorbing:
                {
                    float need = MathF.Max(0.0f, _absorbDuration - _phaseElapsed);
                    consumed = MathF.Min(remaining, need);
                    // Даже при нулевом remaining не крутимся: переход завершится на следующем шаге.
                    _phaseElapsed += consumed;
                    remaining -= consumed;
                    TotalElapsed = MathF.Min(TotalSeconds, TotalElapsed + consumed);
                    if (_phaseElapsed >= _absorbDuration - 1e-6f)
                    {
                        _phaseElapsed = _absorbDuration;
                        Absorb = 1.0f;
                        Progress = _peakProgress;
                        // Пик всегда объявляется в фазе Holding (даже при hold = 0), чтобы
                        // callback пика видел непрозрачный портал и мог менять UI под ним.
                        Phase = UiPortalPhase.Holding;
                        _phaseElapsed = 0.0f;
                        _releaseStartAbsorb = 1.0f;
                        UpdateValues();
                        NotifyPeak(onPeak);
                        continue;
                    }

                    UpdateValues();
                    break;
                }

                case UiPortalPhase.Holding:
                {
                    float need = MathF.Max(0.0f, _holdDuration - _phaseElapsed);
                    consumed = MathF.Min(remaining, need);
                    _phaseElapsed += consumed;
                    remaining -= consumed;
                    TotalElapsed = MathF.Min(TotalSeconds, TotalElapsed + consumed);
                    if (_phaseElapsed >= _holdDuration - 1e-6f)
                    {
                        _phaseElapsed = 0.0f;
                        _releaseStartAbsorb = 1.0f;
                        Phase = UiPortalPhase.Releasing;
                        UpdateValues();
                        continue;
                    }

                    UpdateValues();
                    break;
                }

                case UiPortalPhase.Releasing:
                {
                    float need = MathF.Max(0.0f, _releaseDuration - _phaseElapsed);
                    consumed = MathF.Min(remaining, need);
                    _phaseElapsed += consumed;
                    remaining -= consumed;
                    TotalElapsed = MathF.Min(TotalSeconds, TotalElapsed + consumed);
                    if (_phaseElapsed >= _releaseDuration - 1e-6f)
                    {
                        _phaseElapsed = _releaseDuration;
                        Phase = UiPortalPhase.Idle;
                        Absorb = 0.0f;
                        Progress = 1.0f;
                        TotalElapsed = TotalSeconds;
                        completed = true;
                        remaining = 0.0f;
                        break;
                    }

                    UpdateValues();
                    break;
                }
            }

            if (remaining <= 0.0f)
            {
                break;
            }
        }

        return completed;
    }

    private void NotifyPeak(Action? onPeak)
    {
        if (_peakNotified)
        {
            return;
        }

        _peakNotified = true;
        onPeak?.Invoke();
    }

    private void UpdateValues()
    {
        switch (Phase)
        {
            case UiPortalPhase.Absorbing:
            {
                float t = _absorbDuration > 0.0f ? Math.Clamp(_phaseElapsed / _absorbDuration, 0.0f, 1.0f) : 1.0f;
                float smooth = Smooth01(t);
                Absorb = _startAbsorb + ((1.0f - _startAbsorb) * smooth);
                Progress = _startProgress + ((_peakProgress - _startProgress) * smooth);
                break;
            }

            case UiPortalPhase.Holding:
                Absorb = 1.0f;
                Progress = _peakProgress;
                break;

            case UiPortalPhase.Releasing:
            {
                float t = _releaseDuration > 0.0f ? Math.Clamp(_phaseElapsed / _releaseDuration, 0.0f, 1.0f) : 1.0f;
                float smooth = Smooth01(t);
                Absorb = _releaseStartAbsorb * (1.0f - smooth);
                Progress = _peakProgress + ((1.0f - _peakProgress) * smooth);
                break;
            }
        }
    }

    /// <summary>Сглаживание smoothstep на отрезке [0, 1] с зажимом входа.</summary>
    /// <param name="value">Входное значение.</param>
    /// <returns>Значение в [0, 1].</returns>
    public static float Smooth01(float value)
    {
        if (!float.IsFinite(value))
        {
            return 0.0f;
        }

        float x = Math.Clamp(value, 0.0f, 1.0f);
        return x * x * (3.0f - (2.0f * x));
    }
}
