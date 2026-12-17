using SysMath = System.Math;

namespace DarkSpace.Core.MathCore;

/// <summary>
/// Детерминированные операции с диапазонами: клампы, нормировки, безопасное деление.
/// </summary>
/// <remarks>
/// Все методы работают только с <see cref="double"/> и не используют культуру, системные часы
/// или генераторы случайных чисел. Для некорректных (<see cref="double.NaN"/>,
/// <see cref="double.PositiveInfinity"/>, <see cref="double.NegativeInfinity"/>) значений
/// возвращается явно заданное значение по умолчанию.
/// </remarks>
public static class MathRanges
{
    /// <summary>Ограничивает значение диапазоном [0; 1].</summary>
    /// <param name="value">Исходное значение.</param>
    /// <returns>Значение в [0; 1]; для нефинитного входа — 0.</returns>
    public static double Clamp01(double value)
    {
        if (!double.IsFinite(value))
        {
            return 0.0;
        }

        return value < 0.0 ? 0.0 : value > 1.0 ? 1.0 : value;
    }

    /// <summary>Ограничивает значение диапазоном [<paramref name="min"/>; <paramref name="max"/>].</summary>
    /// <param name="value">Исходное значение.</param>
    /// <param name="min">Нижняя граница.</param>
    /// <param name="max">Верхняя граница.</param>
    /// <returns>Значение в диапазоне; границы нормализуются, если заданы в обратном порядке.</returns>
    public static double Clamp(double value, double min, double max)
    {
        if (!double.IsFinite(value))
        {
            return 0.0;
        }

        if (!double.IsFinite(min) || !double.IsFinite(max))
        {
            return value;
        }

        double lower = SysMath.Min(min, max);
        double upper = SysMath.Max(min, max);
        return value < lower ? lower : value > upper ? upper : value;
    }

    /// <summary>
    /// Ограничивает значение диапазоном, подставляя <paramref name="fallback"/> для
    /// нефинитного входа и нефинитных границ.
    /// </summary>
    /// <param name="value">Исходное значение.</param>
    /// <param name="min">Нижняя граница.</param>
    /// <param name="max">Верхняя граница.</param>
    /// <param name="fallback">Значение при некорректных данных.</param>
    /// <returns>Безопасное значение в диапазоне.</returns>
    public static double ClampFinite(double value, double min, double max, double fallback)
    {
        if (!double.IsFinite(value) || !double.IsFinite(min) || !double.IsFinite(max))
        {
            return fallback;
        }

        double lower = SysMath.Min(min, max);
        double upper = SysMath.Max(min, max);
        return value < lower ? lower : value > upper ? upper : value;
    }

    /// <summary>Приводит значение к дробной части [0; 1) (периодическая обёртка).</summary>
    /// <param name="value">Исходное значение.</param>
    /// <returns>Дробная часть; для нефинитного входа — 0.</returns>
    public static double Wrap01(double value)
    {
        if (!double.IsFinite(value))
        {
            return 0.0;
        }

        double wrapped = value - SysMath.Floor(value);
        return wrapped >= 1.0 ? 0.0 : wrapped;
    }

    /// <summary>Линейно интерполирует между <paramref name="from"/> и <paramref name="to"/>.</summary>
    /// <param name="from">Начальное значение.</param>
    /// <param name="to">Конечное значение.</param>
    /// <param name="t">Доля 0..1 (не клампится).</param>
    /// <returns>Интерполированное значение.</returns>
    public static double Lerp(double from, double to, double t)
    {
        if (!double.IsFinite(from) || !double.IsFinite(to) || !double.IsFinite(t))
        {
            return 0.0;
        }

        return from + ((to - from) * t);
    }

    /// <summary>Нормирует значение из [<paramref name="min"/>; <paramref name="max"/>] в [0; 1].</summary>
    /// <param name="value">Значение.</param>
    /// <param name="min">Нижняя граница.</param>
    /// <param name="max">Верхняя граница.</param>
    /// <param name="fallback">Значение при вырожденном диапазоне.</param>
    /// <returns>Доля 0..1.</returns>
    public static double InverseLerp(double value, double min, double max, double fallback = 0.0)
    {
        if (!double.IsFinite(value) || !double.IsFinite(min) || !double.IsFinite(max) || min == max)
        {
            return Clamp01(fallback);
        }

        return Clamp01((value - min) / (max - min));
    }

    /// <summary>Делит числа, возвращая <paramref name="fallback"/> при нулевом/нефинитном знаменателе.</summary>
    /// <param name="numerator">Числитель.</param>
    /// <param name="denominator">Знаменатель.</param>
    /// <param name="fallback">Значение при ошибке.</param>
    /// <returns>Частное или <paramref name="fallback"/>.</returns>
    public static double SafeDivide(double numerator, double denominator, double fallback = 0.0)
    {
        if (!double.IsFinite(numerator) || !double.IsFinite(denominator) || denominator == 0.0)
        {
            return fallback;
        }

        double result = numerator / denominator;
        return double.IsFinite(result) ? result : fallback;
    }
}