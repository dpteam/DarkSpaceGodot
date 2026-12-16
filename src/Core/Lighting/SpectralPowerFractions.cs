using System;

namespace DarkSpace.Core.Lighting;

/// <summary>
/// Доли мощности излучения абсолютно чёрного тела в ультрафиолетовом, видимом и инфракрасном диапазонах.
/// </summary>
/// <remarks>
/// <para>
/// Интеграл спектральной плотности Планка <c>B_λ(T)</c> по диапазонам: УФ (λ &lt; 400 нм),
/// видимый (400–700 нм), ИК (λ &gt; 700 нм). Доли нормированы так, что их сумма равна 1
/// (с точностью численного интегрирования). Служит спектральным весом: горячие звёзды излучают
/// больше в УФ, холодные — в ИК, что влияет на световую отдачу (люмен на ватт).
/// </para>
/// <para>Интегрирование детерминированное (Симпсон в логарифмической шкале длин волн).</para>
/// </remarks>
/// <param name="Ultraviolet">Доля мощности в УФ (λ &lt; 400 нм), 0..1.</param>
/// <param name="Visible">Доля мощности в видимом диапазоне (400–700 нм), 0..1.</param>
/// <param name="Infrared">Доля мощности в ИК (λ &gt; 700 нм), 0..1.</param>
public readonly record struct SpectralPowerFractions(double Ultraviolet, double Visible, double Infrared)
{
    /// <summary>Граница УФ/видимого, м.</summary>
    public const double UltravioletEdgeMeters = 4.0e-7;

    /// <summary>Граница видимого/ИК, м.</summary>
    public const double InfraredEdgeMeters = 7.0e-7;

    /// <summary>Безразмерный нулевой набор (нефизичен; для безопасного значения по умолчанию).</summary>
    public static SpectralPowerFractions Zero => new(0.0, 0.0, 0.0);

    /// <summary>Суммарная доля (должна быть близка к 1).</summary>
    public double Total => Ultraviolet + Visible + Infrared;

    /// <summary>
    /// Вычисляет доли мощности УФ/видимого/ИК для температуры <paramref name="kelvin"/>.
    /// </summary>
    /// <param name="kelvin">Температура, К (нефинитная или ≤ 0 даёт нулевые доли).</param>
    public static SpectralPowerFractions FromTemperature(double kelvin)
    {
        if (!double.IsFinite(kelvin) || kelvin <= 0.0)
        {
            return Zero;
        }

        double t = Math.Clamp(kelvin, 50.0, 1.0e9);
        double ultraviolet = IntegrateBand(1.0e-9, UltravioletEdgeMeters, t, 400);
        double visible = IntegrateBand(UltravioletEdgeMeters, InfraredEdgeMeters, t, 400);
        double infrared = IntegrateBand(InfraredEdgeMeters, 1.0e-3, t, 800);
        double total = ultraviolet + visible + infrared;
        if (!(total > 0.0) || !double.IsFinite(total))
        {
            return Zero;
        }

        return new SpectralPowerFractions(ultraviolet / total, visible / total, infrared / total);
    }

    /// <summary>
    /// Интеграл спектральной плотности Планка по длинам волн [<paramref name="minMeters"/>,
    /// <paramref name="maxMeters"/>] методом Симпсона в логарифмической шкале.
    /// </summary>
    private static double IntegrateBand(double minMeters, double maxMeters, double kelvin, int intervals)
    {
        int n = intervals % 2 == 0 ? intervals : intervals + 1;
        double lnMin = Math.Log(minMeters);
        double lnMax = Math.Log(maxMeters);
        double step = (lnMax - lnMin) / n;
        double sum = 0.0;
        for (int i = 0; i <= n; i++)
        {
            double lnLambda = lnMin + (step * i);
            double lambda = Math.Exp(lnLambda);
            // ∫ B_λ dλ = ∫ B_λ · λ d(ln λ)
            double value = PlanckRadiance(lambda, kelvin) * lambda;
            double weight = i == 0 || i == n ? 1.0 : (i % 2 == 0 ? 2.0 : 4.0);
            sum += weight * value;
        }

        return sum * step / 3.0;
    }

    /// <summary>Спектральная плотность энергетической яркости Планка B_λ(T), Вт/(ср·м³).</summary>
    private static double PlanckRadiance(double lambdaMeters, double kelvin)
    {
        const double h = 6.62607015e-34;
        const double c = 2.99792458e8;
        const double kB = 1.380649e-23;

        double exponent = (h * c) / (lambdaMeters * kB * kelvin);
        if (exponent > 700.0)
        {
            return 0.0;
        }

        double numerator = 2.0 * h * c * c / Math.Pow(lambdaMeters, 5);
        double denominator = Math.Exp(exponent) - 1.0;
        if (!(denominator > 0.0) || !double.IsFinite(denominator))
        {
            return 0.0;
        }

        double result = numerator / denominator;
        return double.IsFinite(result) ? result : 0.0;
    }
}
