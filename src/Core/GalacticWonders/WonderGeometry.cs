using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.GalacticWonders;

/// <summary>Геометрические помощники модуля без тригонометрии.</summary>
/// <remarks>
/// Направления получаются отбором в кубе и нормализацией, что сохраняет детерминизм и
/// кросс-платформенную повторяемость лучше, чем <c>sin/cos</c> от случайных углов.
/// </remarks>
public static class WonderGeometry
{
    /// <summary>Максимальное число попыток отбора единичного вектора.</summary>
    public const int MaxUnitVectorAttempts = 64;

    /// <summary>Возвращает детерминированный единичный вектор из генератора.</summary>
    /// <param name="random">Детерминированный генератор.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="random"/> равен <see langword="null"/>.</exception>
    public static Vector3D UnitVector(DeterministicRandom random)
    {
        ArgumentNullException.ThrowIfNull(random);
        for (int attempt = 0; attempt < MaxUnitVectorAttempts; attempt++)
        {
            double x = random.NextDouble(-1.0, 1.0);
            double y = random.NextDouble(-1.0, 1.0);
            double z = random.NextDouble(-1.0, 1.0);
            double lengthSquared = (x * x) + (y * y) + (z * z);
            if (lengthSquared is > 0.01 and <= 1.0)
            {
                double inverse = 1.0 / Math.Sqrt(lengthSquared);
                return new Vector3D(x * inverse, y * inverse, z * inverse);
            }
        }

        return new Vector3D(1.0, 0.0, 0.0);
    }

    /// <summary>Возвращает точку на расстоянии из диапазона в случайном направлении.</summary>
    /// <param name="random">Детерминированный генератор.</param>
    /// <param name="minDistanceAu">Минимальное расстояние, AU.</param>
    /// <param name="maxDistanceAu">Максимальное расстояние, AU.</param>
    public static Vector3D PositionAtDistance(DeterministicRandom random, double minDistanceAu, double maxDistanceAu)
    {
        ArgumentNullException.ThrowIfNull(random);
        double min = Math.Max(0.0, Math.Min(minDistanceAu, maxDistanceAu));
        double max = Math.Max(min, Math.Max(minDistanceAu, maxDistanceAu));
        double distance = random.NextDouble(min, max);
        return UnitVector(random) * distance;
    }

    /// <summary>Линейная интерполяция между значениями.</summary>
    /// <param name="a">Начало.</param>
    /// <param name="b">Конец.</param>
    /// <param name="t">Доля; прижимается к [0,1].</param>
    public static double Lerp(double a, double b, double t)
    {
        double clamped = Math.Clamp(t, 0.0, 1.0);
        return a + ((b - a) * clamped);
    }

    /// <summary>Слегка смещает базовый цвет по сиду, сохраняя детерминизм.</summary>
    /// <param name="baseColor">Базовый цвет.</param>
    /// <param name="seed">Сид оттенка.</param>
    /// <param name="amplitude">Амплитуда смещения 0..64.</param>
    public static WonderColor Tint(WonderColor baseColor, ulong seed, int amplitude = 18)
    {
        int safeAmplitude = Math.Clamp(amplitude, 0, 64);
        int r = ShiftChannel(baseColor.R, seed, 0, safeAmplitude);
        int g = ShiftChannel(baseColor.G, seed, 1, safeAmplitude);
        int b = ShiftChannel(baseColor.B, seed, 2, safeAmplitude);
        return new WonderColor((byte)r, (byte)g, (byte)b);
    }

    private static int ShiftChannel(byte value, ulong seed, int channel, int amplitude)
    {
        ulong mixed = GalacticWonderSeeds.Mix(seed + ((ulong)channel * 0x9E3779B97F4A7C15UL));
        int delta = (int)(mixed % (ulong)((amplitude * 2) + 1)) - amplitude;
        return Math.Clamp(value + delta, 0, 255);
    }
}