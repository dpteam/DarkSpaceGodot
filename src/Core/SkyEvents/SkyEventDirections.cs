using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Physics;

namespace DarkSpace.Core.SkyEvents;

/// <summary>
/// Направления событий неба в мире: азимут отсчитывается от носа корабля (0 — по курсу,
/// 90 — справа), высота — над плоскостью горизонта. Чистая математика ядра, чтобы поверхность и
/// полёт считали положение объекта одинаково.
/// </summary>
/// <remarks>
/// Возвращается вектор в координатах ядра; представление переводит его в оси рендера и умножает на
/// дистанцию показа. Никаких обращений к движку, времени и генераторам случайных чисел.
/// </remarks>
public static class SkyEventDirections
{
    /// <summary>Локальное направление события в осях корабля (X — вправо, Y — вперёд, Z — вверх).</summary>
    /// <param name="azimuthDeg">Азимут, градусы (0 — по носу, 90 — справа).</param>
    /// <param name="altitudeDeg">Высота над горизонтом, градусы (−89..89).</param>
    public static Vector3D Local(double azimuthDeg, double altitudeDeg)
    {
        double azimuth = (double.IsFinite(azimuthDeg) ? azimuthDeg : 0.0) * Math.PI / 180.0;
        double altitude = Math.Clamp(double.IsFinite(altitudeDeg) ? altitudeDeg : 0.0, -89.0, 89.0)
            * Math.PI / 180.0;
        double horizontal = Math.Cos(altitude);
        return (ShipAxes.Forward * (Math.Cos(azimuth) * horizontal))
            + (ShipAxes.Right * (Math.Sin(azimuth) * horizontal))
            + (ShipAxes.Up * Math.Sin(altitude));
    }

    /// <summary>Мировое направление события по ориентации корабля (единичный вектор).</summary>
    /// <param name="orientation">Ориентация корабля.</param>
    /// <param name="azimuthDeg">Азимут, градусы (0 — по носу, 90 — справа).</param>
    /// <param name="altitudeDeg">Высота над горизонтом, градусы.</param>
    public static Vector3D World(Quaternion orientation, double azimuthDeg, double altitudeDeg)
        => orientation.Rotate(Local(azimuthDeg, altitudeDeg));
}