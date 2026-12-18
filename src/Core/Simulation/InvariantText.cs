using System;
using System.Globalization;

namespace DarkSpace.Core.Simulation;

/// <summary>Культурно-независимое форматирование чисел и времени для текстов ядра.</summary>
internal static class InvariantText
{
    /// <summary>Число с точностью до двух знаков (кредиты, топливо, количество).</summary>
    public static string Number(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    /// <summary>Целое число без разделителей групп.</summary>
    public static string Int(long value) => value.ToString(CultureInfo.InvariantCulture);

    /// <summary>Расстояние в AU с точностью до трёх знаков.</summary>
    public static string Distance(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);

    /// <summary>Малое расстояние в AU (радиус коридора) с точностью до пяти знаков.</summary>
    public static string SmallDistance(double value) => value.ToString("0.#####", CultureInfo.InvariantCulture);

    /// <summary>Скорость в AU/с с точностью до пяти знаков (коридор подхода).</summary>
    public static string Speed(double auPerSecond) => auPerSecond.ToString("0.#####", CultureInfo.InvariantCulture);

    /// <summary>Время в формате мм:сс (округление вверх до секунды).</summary>
    public static string Time(double seconds)
    {
        int total = Math.Max(0, (int)Math.Ceiling(seconds - 1e-9));
        int minutes = total / 60;
        int remainder = total % 60;
        return minutes.ToString("00", CultureInfo.InvariantCulture)
            + ":"
            + remainder.ToString("00", CultureInfo.InvariantCulture);
    }
}
