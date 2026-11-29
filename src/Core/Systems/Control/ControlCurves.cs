using System;

namespace DarkSpace.Core.Systems.Control;

/// <summary>
/// Кривые обработки ввода: мёртвая зона, экспонента и нелинейность тяги.
/// </summary>
/// <remarks>
/// <para>
/// Чистая математика без зависимости от Godot, поэтому одинаково работает для клавиатуры,
/// мыши и стика и проверяется unit-тестами.
/// </para>
/// <para>
/// Зачем это нужно: «сырой» ввод −1..1 даёт резкий, дёрганый полёт. Мёртвая зона убирает
/// дребезг стика, экспонента делает малые отклонения точными, а кубическая кривая тяги
/// даёт ощущение тяжёлого двигателя вместо мгновенного включения.
/// </para>
/// </remarks>
public static class ControlCurves
{
    /// <summary>
    /// Применяет мёртвую зону и экспоненту к оси управления.
    /// </summary>
    /// <param name="value">Сырое значение оси, ожидается −1..1 (значения вне диапазона обрезаются).</param>
    /// <param name="deadZone">Радиус мёртвой зоны 0..1; внутри неё результат 0.</param>
    /// <param name="exponent">Показатель кривой &gt; 0. 1 — линейно, 2 — мягче у центра.</param>
    /// <returns>Обработанное значение −1..1 с сохранением знака.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если <paramref name="deadZone"/> или <paramref name="exponent"/> недопустимы.</exception>
    public static double Apply(double value, double deadZone = 0.12, double exponent = 2.0)
    {
        if (deadZone is < 0.0 or >= 1.0)
        {
            throw new ArgumentOutOfRangeException(nameof(deadZone), deadZone, "Мёртвая зона должна быть в диапазоне [0; 1).");
        }

        if (!double.IsFinite(exponent) || exponent <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(exponent), exponent, "Показатель кривой должен быть положительным.");
        }

        double clamped = Math.Clamp(value, -1.0, 1.0);
        double magnitude = Math.Abs(clamped);
        if (magnitude <= deadZone)
        {
            return 0.0;
        }

        // Перенормировка оставшегося диапазона, чтобы после мёртвой зоны ось снова доходила до 1.
        double normalized = (magnitude - deadZone) / (1.0 - deadZone);
        double shaped = Math.Pow(normalized, exponent);
        return Math.CopySign(shaped, clamped);
    }

    /// <summary>
    /// Нелинейная кривая тяги: кубическая по умолчанию, чтобы двигатель «раскручивался».
    /// </summary>
    /// <param name="throttle">Команда тяги 0..1 (отрицательные значения обрезаются в 0).</param>
    /// <param name="exponent">Показатель кривой; 1 — линейно, 3 — выраженный «разгон».</param>
    public static double Throttle(double throttle, double exponent = 3.0)
    {
        if (!double.IsFinite(exponent) || exponent <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(exponent), exponent, "Показатель кривой должен быть положительным.");
        }

        double clamped = Math.Clamp(throttle, 0.0, 1.0);
        return Math.Pow(clamped, exponent);
    }

    /// <summary>
    /// Сглаживает значение к цели с экспоненциальным откликом, независимым от частоты кадров.
    /// </summary>
    /// <param name="current">Текущее значение.</param>
    /// <param name="target">Целевое значение.</param>
    /// <param name="responsePerSecond">Скорость отклика (1/с); больше — быстрее.</param>
    /// <param name="deltaSeconds">Шаг времени.</param>
    public static double Approach(double current, double target, double responsePerSecond, double deltaSeconds)
    {
        if (!double.IsFinite(deltaSeconds) || deltaSeconds <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(deltaSeconds), deltaSeconds, "Шаг времени должен быть конечным и положительным.");
        }

        if (!double.IsFinite(responsePerSecond) || responsePerSecond <= 0.0)
        {
            return target;
        }

        double blend = 1.0 - Math.Exp(-responsePerSecond * deltaSeconds);
        return current + ((target - current) * blend);
    }
}
