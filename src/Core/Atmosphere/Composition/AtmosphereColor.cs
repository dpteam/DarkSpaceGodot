using System;

namespace DarkSpace.Core.Atmosphere;

/// <summary>
/// Цвет в отображаемом (display-referred) пространстве RGB с компонентами в диапазоне 0..1.
/// </summary>
/// <remarks>
/// Чистые данные без зависимости от движка и шейдеров; используется выводами состава атмосферы
/// (цвет неба, дымки, облаков, осадков) для последующей передачи в представление.
/// Конструктор прижимает компоненты к [0, 1] и заменяет нефинитные значения нулём.
/// </remarks>
public readonly record struct AtmosphereColor
{
    /// <summary>Минимальное значение компоненты цвета.</summary>
    public const double MinChannel = 0.0;

    /// <summary>Максимальное значение компоненты цвета.</summary>
    public const double MaxChannel = 1.0;

    /// <summary>Создаёт цвет из компонент R, G, B (значения прижимаются к [0, 1]).</summary>
    /// <param name="red">Красная компонента.</param>
    /// <param name="green">Зелёная компонента.</param>
    /// <param name="blue">Синяя компонента.</param>
    public AtmosphereColor(double red, double green, double blue)
    {
        R = Clamp01(red);
        G = Clamp01(green);
        B = Clamp01(blue);
    }

    /// <summary>Красная компонента (0..1).</summary>
    public double R { get; }

    /// <summary>Зелёная компонента (0..1).</summary>
    public double G { get; }

    /// <summary>Синяя компонента (0..1).</summary>
    public double B { get; }

    /// <summary>Полностью чёрный цвет (отсутствие света/вакуум).</summary>
    public static AtmosphereColor Black => new(0.0, 0.0, 0.0);

    /// <summary>Белый цвет.</summary>
    public static AtmosphereColor White => new(1.0, 1.0, 1.0);

    /// <summary>Воспринимаемая яркость (яркость sRGB-канала: 0.2126·R + 0.7152·G + 0.0722·B).</summary>
    public double Luminance => (0.2126 * R) + (0.7152 * G) + (0.0722 * B);

    /// <summary>Линейно интерполирует цвета; параметр <paramref name="t"/> прижимается к [0, 1].</summary>
    /// <param name="other">Второй цвет.</param>
    /// <param name="t">Доля второго цвета (0 — текущий, 1 — <paramref name="other"/>).</param>
    /// <returns>Промежуточный цвет.</returns>
    public AtmosphereColor Lerp(AtmosphereColor other, double t)
    {
        double u = Clamp01(t);
        return new AtmosphereColor(
            R + ((other.R - R) * u),
            G + ((other.G - G) * u),
            B + ((other.B - B) * u));
    }

    /// <summary>Умножает все компоненты на скаляр (результат прижимается к [0, 1]).</summary>
    /// <param name="factor">Множитель яркости.</param>
    /// <returns>Затемнённый или усиленный цвет.</returns>
    public AtmosphereColor Scale(double factor) => new(R * factor, G * factor, B * factor);

    /// <summary>
    /// Нормирует тройку каналов по максимуму (сохраняет оттенок, максимальная компонента становится 1).
    /// Если все каналы неположительны или нефинитны, возвращает <see cref="Black"/>.
    /// </summary>
    /// <param name="red">Красный канал.</param>
    /// <param name="green">Зелёный канал.</param>
    /// <param name="blue">Синий канал.</param>
    /// <returns>Цвет с тем же оттенком и яркостью 1 по ведущему каналу.</returns>
    public static AtmosphereColor NormalizeChromaticity(double red, double green, double blue)
    {
        double r = Sanitize(red);
        double g = Sanitize(green);
        double b = Sanitize(blue);
        double max = Math.Max(r, Math.Max(g, b));
        if (max <= 0.0)
        {
            return Black;
        }

        return new AtmosphereColor(r / max, g / max, b / max);
    }

    /// <summary>Взвешенное смешение цветов; неположительные и нефинитные веса игнорируются.</summary>
    /// <param name="colors">Цвета слагаемых.</param>
    /// <param name="weights">Веса слагаемых той же длины.</param>
    /// <param name="fallback">Цвет, возвращаемый при нулевой сумме весов.</param>
    /// <returns>Смешанный цвет.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="colors"/> или <paramref name="weights"/> равны <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Если длины списков не совпадают.</exception>
    public static AtmosphereColor Mix(IReadOnlyList<AtmosphereColor> colors, IReadOnlyList<double> weights, AtmosphereColor fallback)
    {
        ArgumentNullException.ThrowIfNull(colors);
        ArgumentNullException.ThrowIfNull(weights);
        if (colors.Count != weights.Count)
        {
            throw new ArgumentException("Длины списков цветов и весов должны совпадать.", nameof(weights));
        }

        double r = 0.0;
        double g = 0.0;
        double b = 0.0;
        double total = 0.0;
        for (int i = 0; i < colors.Count; i++)
        {
            double w = weights[i];
            if (!double.IsFinite(w) || w <= 0.0)
            {
                continue;
            }

            r += colors[i].R * w;
            g += colors[i].G * w;
            b += colors[i].B * w;
            total += w;
        }

        if (total <= 0.0)
        {
            return fallback;
        }

        return new AtmosphereColor(r / total, g / total, b / total);
    }

    /// <summary>Прижимает число к [0, 1]; нефинитные значения превращает в 0.</summary>
    internal static double Clamp01(double value)
    {
        if (!double.IsFinite(value))
        {
            return 0.0;
        }

        return Math.Clamp(value, MinChannel, MaxChannel);
    }

    private static double Sanitize(double value) => double.IsFinite(value) && value > 0.0 ? value : 0.0;
}
