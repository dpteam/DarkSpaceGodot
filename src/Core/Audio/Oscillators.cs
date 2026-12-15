using System;

namespace DarkSpace.Core.Audio;

/// <summary>
/// Таблично-независимые осцилляторы с фазой в долях цикла [0; 1) и PolyBLEP-сглаживанием.
/// </summary>
/// <remarks>
/// Все функции чистые и детерминированные; фазовый аккумулятор ведёт вызывающий код,
/// чтобы можно было интегрировать глиссандо и вибрато без разрывов фазы.
/// </remarks>
public static class Oscillators
{
    private const double TwoPi = Math.PI * 2.0;

    /// <summary>Синус по фазе в долях цикла [0; 1).</summary>
    /// <param name="phase">Нормированная фаза.</param>
    public static float Sine(double phase) => (float)Math.Sin(TwoPi * (phase - Math.Floor(phase)));

    /// <summary>Синус по фазе в радианах.</summary>
    /// <param name="phaseRadians">Фаза в радианах.</param>
    public static float SineRad(double phaseRadians) => (float)Math.Sin(phaseRadians);

    /// <summary>Треугольник по фазе в долях цикла [0; 1), диапазон [−1; 1].</summary>
    /// <param name="phase">Нормированная фаза.</param>
    public static float Triangle(double phase)
    {
        double p = phase - Math.Floor(phase);
        return (float)(4.0 * Math.Abs(p - 0.5) - 1.0);
    }

    /// <summary>Поправка PolyBLEP для разрыва в фазе <paramref name="phase"/>.</summary>
    /// <param name="phase">Нормированная фаза [0; 1).</param>
    /// <param name="dt">Приращение фазы за сэмпл (f / fs).</param>
    public static double PolyBlep(double phase, double dt)
    {
        if (dt <= 0.0)
        {
            return 0.0;
        }

        double p = phase - Math.Floor(phase);
        if (p < dt)
        {
            double t = p / dt;
            return (t + t) - (t * t) - 1.0;
        }

        if (p > 1.0 - dt)
        {
            double t = (p - 1.0) / dt;
            return (t * t) + (t + t) + 1.0;
        }

        return 0.0;
    }

    /// <summary>Пила (нарастающая) с PolyBLEP-сглаживанием, диапазон примерно [−1; 1].</summary>
    /// <param name="phase">Нормированная фаза [0; 1).</param>
    /// <param name="dt">Приращение фазы за сэмпл.</param>
    public static float Saw(double phase, double dt)
    {
        double p = phase - Math.Floor(phase);
        return (float)((2.0 * p) - 1.0 - PolyBlep(p, dt));
    }

    /// <summary>Меандр с PolyBLEP-сглаживанием и заданной скважностью.</summary>
    /// <param name="phase">Нормированная фаза [0; 1).</param>
    /// <param name="dt">Приращение фазы за сэмпл.</param>
    /// <param name="duty">Скважность (0; 1), по умолчанию 0.5.</param>
    public static float Square(double phase, double dt, double duty = 0.5)
    {
        double p = phase - Math.Floor(phase);
        double value = p < duty ? 1.0 : -1.0;
        value += PolyBlep(p, dt);
        double shifted = p - duty;
        if (shifted < 0.0)
        {
            shifted += 1.0;
        }

        value -= PolyBlep(shifted, dt);
        return (float)value;
    }

    /// <summary>FM/фазовая модуляция: <c>sin(2π·carrierPhase + index·sin(2π·modPhase))</c>.</summary>
    /// <param name="carrierPhase">Фаза несущей в долях цикла.</param>
    /// <param name="modPhase">Фаза модулятора в долях цикла.</param>
    /// <param name="index">Индекс модуляции в радианах.</param>
    public static float Fm(double carrierPhase, double modPhase, double index)
        => (float)Math.Sin(TwoPi * carrierPhase + (index * Math.Sin(TwoPi * modPhase)));

    /// <summary>Подбирает частоту так, чтобы за длительность лупа уложилось целое число циклов.</summary>
    /// <param name="frequencyHz">Желаемая частота, Гц.</param>
    /// <param name="loopSeconds">Длительность лупа, с.</param>
    /// <returns>Ближайшая частота с целым числом циклов за луп.</returns>
    public static double QuantizeToLoop(double frequencyHz, double loopSeconds)
    {
        if (loopSeconds <= 0.0)
        {
            return frequencyHz;
        }

        return Math.Max(1.0, Math.Round(frequencyHz * loopSeconds)) / loopSeconds;
    }
}
