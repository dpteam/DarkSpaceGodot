using System;

namespace DarkSpace.Core.Atmosphere;

/// <summary>Внутренние детерминированные математические помощники модуля атмосферы.</summary>
internal static class AtmosphereMath
{
    /// <summary>Универсальная газовая постоянная, Дж/(кмоль·К).</summary>
    public const double UniversalGasConstant = 8314.46261815324;

    /// <summary>Стандартное ускорение свободного падения, м/с².</summary>
    public const double StandardGravityMps2 = 9.80665;

    /// <summary>Кельвин в градусах Цельсия.</summary>
    public const double KelvinOffset = 273.15;

    /// <summary>Ограничивает значение конечным диапазоном (NaN → нижняя граница).</summary>
    public static double ClampFinite(double value, double min, double max, double fallback = 0.0)
    {
        if (!double.IsFinite(value))
        {
            return Math.Clamp(fallback, min, max);
        }

        return Math.Clamp(value, min, max);
    }

    /// <summary>Кубический smoothstep на отрезке [0, 1].</summary>
    public static double SmoothStep01(double value)
    {
        double x = Math.Clamp(value, 0.0, 1.0);
        return x * x * (3.0 - (2.0 * x));
    }

    /// <summary>Производная smoothstep по аргументу на отрезке [0, 1].</summary>
    public static double SmoothStep01Derivative(double value)
    {
        if (value <= 0.0 || value >= 1.0)
        {
            return 0.0;
        }

        return 6.0 * value * (1.0 - value);
    }

    /// <summary>
    /// Гладкий положительный излишек над порогом: строго 0 при значении ≤ порога, C¹-разгон на ширине
    /// <paramref name="softness"/> и линейный рост выше неё (без скачков значения и производной).
    /// </summary>
    public static double SmoothExcess(double value, double threshold, double softness)
    {
        if (!double.IsFinite(value) || !double.IsFinite(threshold))
        {
            return 0.0;
        }

        double x = value - threshold;
        if (x <= 0.0)
        {
            return 0.0;
        }

        if (softness <= 0.0)
        {
            return x;
        }

        if (x >= softness)
        {
            return x - (0.5 * softness);
        }

        return x * x / (2.0 * softness);
    }

    /// <summary>Кубическая интерполяция Эрмита между двумя значениями и производными на [0, 1].</summary>
    public static double Hermite(double p0, double m0, double p1, double m1, double u)
    {
        double u2 = u * u;
        double u3 = u2 * u;
        double h00 = (2.0 * u3) - (3.0 * u2) + 1.0;
        double h10 = u3 - (2.0 * u2) + u;
        double h01 = (-2.0 * u3) + (3.0 * u2);
        double h11 = u3 - u2;
        return (h00 * p0) + (h10 * m0) + (h01 * p1) + (h11 * m1);
    }

    /// <summary>Производная кубической интерполяции Эрмита по параметру u на [0, 1].</summary>
    public static double HermiteDerivative(double p0, double m0, double p1, double m1, double u)
    {
        double u2 = u * u;
        double h00 = (6.0 * u2) - (6.0 * u);
        double h10 = (3.0 * u2) - (4.0 * u) + 1.0;
        double h01 = (-6.0 * u2) + (6.0 * u);
        double h11 = (3.0 * u2) - (2.0 * u);
        return (h00 * p0) + (h10 * m0) + (h01 * p1) + (h11 * m1);
    }

    /// <summary>Линейная интерполяция.</summary>
    public static double Lerp(double a, double b, double t) => a + ((b - a) * t);
}
