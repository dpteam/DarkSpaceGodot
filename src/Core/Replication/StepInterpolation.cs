using System;

namespace DarkSpace.Core.Replication;

/// <summary>
/// Функции интерполяции для <see cref="StepStream{T}"/>: точная, линейная и угловая.
/// </summary>
/// <remarks>
/// <para>
/// Все функции принимают аргумент доли интервала (<c>alpha</c>) без клампа: значение &gt; 1 — это экстраполяция
/// (продолжение последнего отрезка), значение &lt; 0 не используется и трактуется как «до первой точки».
/// Кламп по допустимому горизонту делает сам поток, чтобы у интерполятора не было двух источников
/// правды.
/// </para>
/// <para>
/// Угловая интерполяция идёт по кратчайшей дуге: 350° → 10° при 0.5 даёт 0°, а не 180°.
/// </para>
/// </remarks>
public static class StepInterpolation
{
    /// <summary>Точное значение: текущая известная точка (на конце отрезка — следующая).</summary>
    /// <typeparam name="T">Тип значения.</typeparam>
    /// <param name="from">Предыдущее значение.</param>
    /// <param name="to">Следующее значение.</param>
    /// <param name="alpha">Доля интервала: при α ≥ 1 берётся <paramref name="to"/>.</param>
    /// <returns>Значение без смешивания.</returns>
    public static T Exact<T>(T from, T to, double alpha) => alpha >= 1.0 ? to : from;

    /// <summary>Линейная интерполяция <see cref="float"/> (без клампа <paramref name="alpha"/>).</summary>
    /// <param name="from">Начало отрезка.</param>
    /// <param name="to">Конец отрезка.</param>
    /// <param name="alpha">Доля интервала.</param>
    /// <returns>Интерполированное значение.</returns>
    public static float Lerp(float from, float to, double alpha)
        => (float)(from + ((to - from) * alpha));

    /// <summary>Линейная интерполяция <see cref="double"/> (без клампа <paramref name="alpha"/>).</summary>
    /// <param name="from">Начало отрезка.</param>
    /// <param name="to">Конец отрезка.</param>
    /// <param name="alpha">Доля интервала.</param>
    /// <returns>Интерполированное значение.</returns>
    public static double LerpDouble(double from, double to, double alpha)
        => from + ((to - from) * alpha);

    /// <summary>Угловая интерполяция в градусах по кратчайшей дуге (результат — 0..360).</summary>
    /// <param name="from">Начальный угол, градусы.</param>
    /// <param name="to">Конечный угол, градусы.</param>
    /// <param name="alpha">Доля интервала.</param>
    /// <returns>Интерполированный угол в диапазоне 0..360.</returns>
    public static float AngleLerpDegrees(float from, float to, double alpha)
    {
        double delta = NormalizeSignedDegrees(to - from, 360.0);
        return (float)NormalizeDegrees(from + (delta * alpha), 360.0);
    }

    /// <summary>Угловая интерполяция в радианах по кратчайшей дуге (результат — 0..2π).</summary>
    /// <param name="from">Начальный угол, радианы.</param>
    /// <param name="to">Конечный угол, радианы.</param>
    /// <param name="alpha">Доля интервала.</param>
    /// <returns>Интерполированный угол в диапазоне 0..2π.</returns>
    public static float AngleLerpRadians(float from, float to, double alpha)
    {
        double full = Math.PI * 2.0;
        double delta = NormalizeSignedDegrees(to - from, full);
        return (float)NormalizeDegrees(from + (delta * alpha), full);
    }

    /// <summary>Приводит угол к диапазону [0, period).</summary>
    /// <param name="value">Угол.</param>
    /// <param name="period">Полный оборот (360 для градусов, 2π для радиан).</param>
    /// <returns>Угол в [0, period).</returns>
    public static double NormalizeDegrees(double value, double period)
    {
        double wrapped = value % period;
        if (wrapped < 0.0)
        {
            wrapped += period;
        }

        return wrapped == period ? 0.0 : wrapped;
    }

    /// <summary>Приводит приращение угла к кратчайшей дуге (−period/2, period/2].</summary>
    /// <param name="delta">Приращение.</param>
    /// <param name="period">Полный оборот.</param>
    /// <returns>Кратчайшее приращение.</returns>
    private static double NormalizeSignedDegrees(double delta, double period)
    {
        double half = period * 0.5;
        double wrapped = delta % period;
        if (wrapped > half)
        {
            wrapped -= period;
        }
        else if (wrapped <= -half)
        {
            wrapped += period;
        }

        return wrapped;
    }
}
