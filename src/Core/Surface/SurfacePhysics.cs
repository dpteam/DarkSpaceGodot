using System;
using DarkSpace.Core.Systems.Orbital;

namespace DarkSpace.Core.Surface;

/// <summary>
/// Физика прогулки по поверхности: гравитация типа планеты и импульс прыжка.
/// </summary>
public static class SurfacePhysics
{
    /// <summary>Начальная вертикальная скорость прыжка колобка, м/с (на 1g даёт подъём ~1.08 м).</summary>
    public const double JumpSpeedMetersPerSecond = 4.6;

    /// <summary>Минимальная гравитация для прогулки, земные g (защита от бесконечного прыжка).</summary>
    public const double MinGravityG = 0.08;

    /// <summary>Максимальная гравитация для прогулки, земные g (защита от мгновенного падения).</summary>
    public const double MaxGravityG = 5.0;

    /// <summary>
    /// Ускорение свободного падения на поверхности в м/с², согласованное со шкалой V2:
    /// <c>PhysicalMetersPerSecondSquared(gravityG · StandardGravity)</c>. Для 1g ≈ 9.82 м/с².
    /// </summary>
    /// <param name="gravityInEarthG">Гравитация планеты в земных g (конечное значение).</param>
    public static double GravityMetersPerSecondSquared(double gravityInEarthG)
    {
        double g = double.IsFinite(gravityInEarthG)
            ? Math.Clamp(gravityInEarthG, MinGravityG, MaxGravityG)
            : 1.0;
        return Math.Max(0.25, ScaleModelV2.PhysicalMetersPerSecondSquared(g * ScaleModelV2.StandardGravity));
    }

    /// <summary>Высота прыжка при фиксированном импульсе и заданной гравитации: v²/(2g), метры.</summary>
    /// <param name="gravityInEarthG">Гравитация планеты в земных g.</param>
    public static double JumpHeightMeters(double gravityInEarthG)
    {
        double g = GravityMetersPerSecondSquared(gravityInEarthG);
        return (JumpSpeedMetersPerSecond * JumpSpeedMetersPerSecond) / (2.0 * g);
    }
}
