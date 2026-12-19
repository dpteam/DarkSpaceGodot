using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Orbital;

namespace DarkSpace.Core.PlanetsExtra;

/// <summary>Маршрут подлёта к планете-сироте: дистанция и оценка времени сближения.</summary>
/// <param name="DistanceAu">Текущая дистанция до объекта, AU.</param>
/// <param name="ClosingSpeedAuPerSecond">Скорость сближения по линии визирования, AU/с (&gt; 0 — сближаемся).</param>
/// <param name="EtaSeconds">Оценка времени прибытия, с; <see cref="double.PositiveInfinity"/>, если оценка невозможна.</param>
/// <param name="IsClosing">Сближаемся ли с объектом прямо сейчас.</param>
/// <param name="TargetSpeedAuPerSecond">Модуль скорости дрейфа цели, AU/с.</param>
public readonly record struct PlanemoRoutePlan(
    double DistanceAu,
    double ClosingSpeedAuPerSecond,
    double EtaSeconds,
    bool IsClosing,
    double TargetSpeedAuPerSecond)
{
    /// <summary>Есть ли конечная оценка времени прибытия.</summary>
    public bool HasEta => double.IsFinite(EtaSeconds) && EtaSeconds > 0.0;
}

/// <summary>
/// Чистый расчёт маршрута к планете-сироте для карты и карточки: дистанция, сближение и ETA.
/// </summary>
/// <remarks>
/// Расчёт использует только арифметику (без тригонометрии и времени системы) и свободный дрейф
/// <c>P(t) = P₀ + V₀·t</c> из <see cref="PlanemoInstance"/>. Оценка ETA — линейная: если корабль
/// сближается быстрее дрейфа цели, берётся скорость сближения; иначе — опорная скорость
/// (по умолчанию суперкруиз). Это подсказка для игрока, а не автопилот.
/// </remarks>
public static class PlanemoRoute
{
    /// <summary>Опорная скорость для ETA, если сближения нет: максимум суперкруиза, AU/с.</summary>
    public const double DefaultReferenceSpeedAuPerSecond = ScaleModelV2.SupercruiseMaxSpeed;

    /// <summary>Строит маршрут подлёта к планете-сироте.</summary>
    /// <param name="planemo">Целевая планета-сирота.</param>
    /// <param name="shipPosition">Позиция корабля, AU.</param>
    /// <param name="shipVelocity">Скорость корабля, AU/с.</param>
    /// <param name="timeSeconds">Игровое время, с (конечное).</param>
    /// <param name="referenceSpeedAuPerSecond">
    /// Опорная скорость для ETA, AU/с (положительная и конечная); <see langword="null"/> —
    /// <see cref="DefaultReferenceSpeedAuPerSecond"/>.
    /// </param>
    /// <exception cref="ArgumentNullException">Если <paramref name="planemo"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Если время конечно, но опорная скорость не положительна или не конечна.
    /// </exception>
    public static PlanemoRoutePlan Plan(
        PlanemoInstance planemo,
        Vector3D shipPosition,
        Vector3D shipVelocity,
        double timeSeconds,
        double? referenceSpeedAuPerSecond = null)
    {
        ArgumentNullException.ThrowIfNull(planemo);
        double reference = referenceSpeedAuPerSecond ?? DefaultReferenceSpeedAuPerSecond;
        if (!double.IsFinite(reference) || reference <= 0.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(referenceSpeedAuPerSecond),
                reference,
                "Опорная скорость должна быть положительной и конечной.");
        }

        Vector3D targetPosition = planemo.PositionAt(timeSeconds);
        Vector3D toTarget = targetPosition - shipPosition;
        double distance = toTarget.Length;
        Vector3D targetVelocity = planemo.VelocityAt(timeSeconds);
        Vector3D relativeVelocity = targetVelocity - shipVelocity;
        double closing = 0.0;
        if (distance > 1e-12)
        {
            closing = -Vector3D.Dot(toTarget * (1.0 / distance), relativeVelocity);
        }

        double eta;
        if (!double.IsFinite(distance))
        {
            eta = double.PositiveInfinity;
        }
        else if (closing > 1e-12)
        {
            eta = distance / closing;
        }
        else
        {
            eta = distance / reference;
        }

        return new PlanemoRoutePlan(
            distance,
            closing,
            eta,
            closing > 0.0,
            planemo.SpeedAuPerSecond);
    }
}