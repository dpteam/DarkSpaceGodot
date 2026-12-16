using System;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Exotic;

public static partial class ExoticPhysics
{
    /// <summary>
    /// Фаза вращения компактного объекта 0..1: <c>frac(SpinPhaseAtEpoch + t/P)</c>.
    /// </summary>
    /// <returns>Фаза в диапазоне [0, 1); 0, если объект не вращается.</returns>
    /// <param name="definition">Определение объекта.</param>
    /// <param name="timeSeconds">Игровое время, с.</param>
    public static double PulsePhase(ExoticObjectDefinition definition, double timeSeconds)
    {
        RequireValidDefinition(definition);
        RequireFiniteTime(timeSeconds, nameof(timeSeconds));
        double period = definition.Parameters.SpinPeriodGameSeconds;
        if (!double.IsFinite(period) || period <= 0.0)
        {
            return 0.0;
        }

        return Fraction(definition.Parameters.SpinPhaseAtEpoch + (timeSeconds / period));
    }

    /// <summary>
    /// Направление магнитной оси (луча) в инерциальной системе объекта.
    /// </summary>
    /// <remarks>
    /// Ось вращения принята за +Z, магнитная ось наклонена на <c>MagneticAxisTiltRadians</c>
    /// и вращается вместе с фазой <see cref="PulsePhase"/>. Второй полюс/луч направлен противоположно.
    /// </remarks>
    /// <param name="definition">Определение объекта.</param>
    /// <param name="timeSeconds">Игровое время, с.</param>
    /// <param name="opposite">Вернуть направление противоположного полюса/луча.</param>
    public static Vector3D BeamAxis(
        ExoticObjectDefinition definition,
        double timeSeconds,
        bool opposite = false)
    {
        RequireValidDefinition(definition);
        RequireFiniteTime(timeSeconds, nameof(timeSeconds));
        double tilt = definition.Parameters.MagneticAxisTiltRadians;
        if (!double.IsFinite(tilt))
        {
            tilt = 0.0;
        }

        tilt = Math.Clamp(tilt, 0.0, Math.PI);
        double angle = Math.Tau * PulsePhase(definition, timeSeconds);
        double sinTilt = Math.Sin(tilt);
        var axis = new Vector3D(
            sinTilt * Math.Cos(angle),
            sinTilt * Math.Sin(angle),
            Math.Cos(tilt));
        return opposite ? axis * -1.0 : axis;
    }

    /// <summary>
    /// Видимость луча для наблюдателя в заданном направлении, 0..1.
    /// </summary>
    /// <remarks>
    /// Учитываются оба противоположных луча. Внутри конуса полуугла
    /// <c>BeamHalfAngleRadians</c> видимость спадает от 1 на оси до 0 на границе конуса;
    /// вне конусов — 0. Функция периодична по времени с периодом вращения.
    /// </remarks>
    /// <param name="definition">Определение объекта.</param>
    /// <param name="directionToObserver">Направление от объекта к наблюдателю (нормируется).</param>
    /// <param name="timeSeconds">Игровое время, с.</param>
    public static double BeamVisibility(
        ExoticObjectDefinition definition,
        Vector3D directionToObserver,
        double timeSeconds)
    {
        RequireValidDefinition(definition);
        RequireFiniteVector(directionToObserver, nameof(directionToObserver));
        RequireFiniteTime(timeSeconds, nameof(timeSeconds));
        double halfAngle = definition.Parameters.BeamHalfAngleRadians;
        if (!definition.IsRotating || !double.IsFinite(halfAngle) || halfAngle <= 0.0)
        {
            return 0.0;
        }

        double length = directionToObserver.Length;
        if (length <= 1.0e-12)
        {
            return 0.0;
        }

        Vector3D direction = directionToObserver * (1.0 / length);
        double clampedHalf = Math.Clamp(halfAngle, 0.0, Math.PI);
        if (clampedHalf >= Math.PI)
        {
            return 1.0;
        }

        double cosHalf = Math.Cos(clampedHalf);
        Vector3D axis = BeamAxis(definition, timeSeconds, opposite: false);
        double first = ConeFactor(axis, direction, cosHalf);
        double second = ConeFactor(axis * -1.0, direction, cosHalf);
        return Math.Max(first, second);
    }

    /// <summary>Видимость луча для наблюдателя в точке <paramref name="positionAu"/> относительно центра объекта.</summary>
    /// <param name="definition">Определение объекта.</param>
    /// <param name="positionAu">Положение наблюдателя относительно объекта, AU.</param>
    /// <param name="timeSeconds">Игровое время, с.</param>
    public static double BeamVisibilityAt(
        ExoticObjectDefinition definition,
        Vector3D positionAu,
        double timeSeconds)
    {
        RequireFiniteVector(positionAu, nameof(positionAu));
        return BeamVisibility(definition, positionAu, timeSeconds);
    }

    private static double ConeFactor(Vector3D axis, Vector3D direction, double cosHalf)
    {
        double cosAngle = Vector3D.Dot(axis, direction);
        if (cosAngle <= cosHalf)
        {
            return 0.0;
        }

        double denominator = 1.0 - cosHalf;
        if (denominator <= 0.0)
        {
            return 1.0;
        }

        double value = (cosAngle - cosHalf) / denominator;
        return Math.Clamp(value, 0.0, 1.0);
    }
}
