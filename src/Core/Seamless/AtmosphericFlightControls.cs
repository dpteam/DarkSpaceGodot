using System;

namespace DarkSpace.Core.Seamless;

/// <summary>
/// Непрерывные органы управления атмосферным полётом (Phase 1B): тангаж, рыскание, крен, тяга и
/// тормозные щитки. Значения нормированы в [−1, 1] (оси) и [0, 1] (тяга/щитки).
/// </summary>
/// <param name="Pitch">Тангаж: +1 — нос вверх, −1 — нос вниз.</param>
/// <param name="Yaw">Рыскание: +1 — влево, −1 — вправо.</param>
/// <param name="Roll">Крен: +1 — вправо, −1 — влево (как в <c>RotateCommand</c> симуляции).</param>
/// <param name="Throttle">Тяга маршевого двигателя [0, 1].</param>
/// <param name="Airbrake">Тормозные щитки/аэродинамический тормоз [0, 1].</param>
public readonly record struct AtmosphericFlightControls(
    double Pitch,
    double Yaw,
    double Roll,
    double Throttle,
    double Airbrake)
{
    /// <summary>Нейтральные органы: полёт без ввода (автопилот выключен, корабль баллистический).</summary>
    public static AtmosphericFlightControls Neutral => default;

    /// <summary>Только тяга, без вращения (взлёт «с места»).</summary>
    /// <param name="throttle">Тяга [0, 1].</param>
    public static AtmosphericFlightControls WithThrottle(double throttle)
        => new(0.0, 0.0, 0.0, throttle, 0.0);

    /// <summary>Возвращает копию с клампами всех осей (неконечные значения считаются нулём).</summary>
    public AtmosphericFlightControls Clamped()
        => new(
            ClampAxis(Pitch),
            ClampAxis(Yaw),
            ClampAxis(Roll),
            Clamp01(Throttle),
            Clamp01(Airbrake));

    private static double ClampAxis(double value)
        => double.IsFinite(value) ? Math.Clamp(value, -1.0, 1.0) : 0.0;

    private static double Clamp01(double value)
        => double.IsFinite(value) ? Math.Clamp(value, 0.0, 1.0) : 0.0;
}