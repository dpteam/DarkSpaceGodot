using System;

namespace DarkSpace.Core.Interaction.MicroInteractions;

/// <summary>Образец близости: насколько далеко находится конкретное взаимодействие от игрока.</summary>
/// <param name="InteractionId">Стабильный id взаимодействия.</param>
/// <param name="DistanceMeters">Расстояние в метрах; отрицательное/NaN считаются некорректными.</param>
public sealed record MicroInteractionProximitySample(string InteractionId, double DistanceMeters);

/// <summary>
/// Чистая математика близости без типов движка: вызывающий слой передаёт мировые координаты,
/// ядро считает расстояние и проверяет радиус.
/// </summary>
public static class MicroInteractionProximity
{
    /// <summary>Евклидово расстояние между двумя точками в метрах.</summary>
    /// <param name="ax">X первой точки.</param>
    /// <param name="ay">Y первой точки.</param>
    /// <param name="az">Z первой точки.</param>
    /// <param name="bx">X второй точки.</param>
    /// <param name="by">Y второй точки.</param>
    /// <param name="bz">Z второй точки.</param>
    /// <returns>Расстояние или <see cref="double.PositiveInfinity"/>, если входные данные не конечны.</returns>
    public static double DistanceMeters(double ax, double ay, double az, double bx, double by, double bz)
    {
        if (!double.IsFinite(ax) || !double.IsFinite(ay) || !double.IsFinite(az)
            || !double.IsFinite(bx) || !double.IsFinite(by) || !double.IsFinite(bz))
        {
            return double.PositiveInfinity;
        }

        double dx = ax - bx;
        double dy = ay - by;
        double dz = az - bz;
        return Math.Sqrt((dx * dx) + (dy * dy) + (dz * dz));
    }

    /// <summary>Входит ли расстояние в радиус взаимодействия (включительно, с эпсилоном).</summary>
    /// <param name="distanceMeters">Расстояние в метрах.</param>
    /// <param name="radiusMeters">Радиус в метрах.</param>
    public static bool IsWithinRadius(double distanceMeters, double radiusMeters)
    {
        if (!double.IsFinite(distanceMeters) || distanceMeters < 0.0)
        {
            return false;
        }

        if (!double.IsFinite(radiusMeters) || radiusMeters <= 0.0)
        {
            return false;
        }

        return distanceMeters <= radiusMeters + RadiusEpsilon;
    }

    /// <summary>Погрешность сравнения радиусов: компенсирует шум вычислений позиции.</summary>
    public const double RadiusEpsilon = 1e-6;
}