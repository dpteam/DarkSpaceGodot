using System;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Lighting;

/// <summary>Внутренние детерминированные математические помощники модуля освещения.</summary>
internal static class LightingMath
{
    /// <summary>Малый положительный порог для длин и нормировки направлений.</summary>
    public const double Epsilon = 1.0e-12;

    /// <summary>Ограничивает значение конечным диапазоном; нефинитное заменяется на <paramref name="fallback"/>.</summary>
    public static double ClampFinite(double value, double min, double max, double fallback = 0.0)
    {
        double safe = double.IsFinite(value) ? value : fallback;
        return Math.Clamp(safe, min, max);
    }

    /// <summary>Кубический smoothstep на отрезке [0, 1]; значения вне отрезка насыщаются.</summary>
    public static double SmoothStep01(double value)
    {
        if (!double.IsFinite(value) || value <= 0.0)
        {
            return 0.0;
        }

        if (value >= 1.0)
        {
            return 1.0;
        }

        return value * value * (3.0 - (2.0 * value));
    }

    /// <summary>Кубический smoothstep между <paramref name="edge0"/> и <paramref name="edge1"/>.</summary>
    public static double SmoothStep(double edge0, double edge1, double value)
    {
        if (!double.IsFinite(value))
        {
            return 0.0;
        }

        if (edge1 <= edge0)
        {
            return value >= edge1 ? 1.0 : 0.0;
        }

        return SmoothStep01((value - edge0) / (edge1 - edge0));
    }

    /// <summary>Дробная часть числа в диапазоне [0, 1) (корректна для отрицательных значений).</summary>
    public static double Fraction(double value)
    {
        if (!double.IsFinite(value))
        {
            return 0.0;
        }

        double floor = Math.Floor(value);
        double fraction = value - floor;
        return fraction < 0.0 ? 0.0 : (fraction >= 1.0 ? 0.0 : fraction);
    }

    /// <summary>Проверяет, что все координаты вектора конечны.</summary>
    public static bool IsFinite(Vector3D value)
        => double.IsFinite(value.X) && double.IsFinite(value.Y) && double.IsFinite(value.Z);

    /// <summary>Безопасная длина вектора: для нефинитных координат возвращает 0.</summary>
    public static double SafeLength(Vector3D value)
    {
        if (!IsFinite(value))
        {
            return 0.0;
        }

        double length = value.Length;
        return double.IsFinite(length) ? length : 0.0;
    }

    /// <summary>Нормирует вектор; для нулевого/нефинитного возвращает <paramref name="fallback"/>.</summary>
    public static Vector3D NormalizeOr(Vector3D value, Vector3D fallback)
    {
        if (!IsFinite(value))
        {
            return fallback;
        }

        double length = value.Length;
        if (!(length > Epsilon) || !double.IsFinite(length))
        {
            return fallback;
        }

        return new Vector3D(value.X / length, value.Y / length, value.Z / length);
    }

    /// <summary>Ограничивает скалярное произведение (косинус) диапазоном [−1, 1].</summary>
    public static double ClampCosine(double value)
        => double.IsFinite(value) ? Math.Clamp(value, -1.0, 1.0) : 0.0;

    /// <summary>Заменяет нефинитное значение нулём.</summary>
    public static double Safe(double value) => double.IsFinite(value) ? value : 0.0;

    /// <summary>Квадрат числа (для расчёта обратного квадрата без лишних вызовов).</summary>
    public static double Square(double value) => value * value;
}
