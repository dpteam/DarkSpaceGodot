using System;
using System.Globalization;

namespace DarkSpace.Core.Unique;

/// <summary>Форматирование чисел срезов в инвариантной культуре (для детерминированных подписей).</summary>
public static class UniqueFormat
{
    /// <summary>Форматирует целое число без знаков после запятой.</summary>
    /// <param name="value">Значение.</param>
    public static string Int(double value)
        => Math.Round(value, MidpointRounding.AwayFromZero).ToString("0", CultureInfo.InvariantCulture);

    /// <summary>Форматирует число с одним знаком после запятой.</summary>
    /// <param name="value">Значение.</param>
    public static string Number1(double value) => value.ToString("0.0", CultureInfo.InvariantCulture);

    /// <summary>Форматирует число с двумя знаками после запятой.</summary>
    /// <param name="value">Значение.</param>
    public static string Number2(double value) => value.ToString("0.00", CultureInfo.InvariantCulture);

    /// <summary>Форматирует процент с одним знаком после запятой.</summary>
    /// <param name="value">Значение в процентах (например, 12.5).</param>
    public static string Percent1(double value)
        => value.ToString("0.0", CultureInfo.InvariantCulture) + "%";

    /// <summary>Округляет и ограничивает значение в целочисленном диапазоне.</summary>
    /// <param name="value">Исходное значение.</param>
    /// <param name="min">Минимум включительно.</param>
    /// <param name="max">Максимум включительно.</param>
    public static int RoundClamp(double value, int min, int max)
    {
        if (double.IsNaN(value) || double.IsInfinity(value))
        {
            return min;
        }

        return (int)Math.Clamp(Math.Round(value, MidpointRounding.AwayFromZero), min, max);
    }

    /// <summary>Кламп доли в [0; 1]; NaN и бесконечность дают 0.</summary>
    /// <param name="value">Доля.</param>
    public static double Fraction(double value)
    {
        if (double.IsNaN(value))
        {
            return 0.0;
        }

        if (double.IsPositiveInfinity(value))
        {
            return 1.0;
        }

        if (double.IsNegativeInfinity(value))
        {
            return 0.0;
        }

        return Math.Clamp(value, 0.0, 1.0);
    }

    /// <summary>Ограничивает строку длиной (без исключений, null → пустая строка).</summary>
    /// <param name="value">Строка.</param>
    /// <param name="maxLength">Максимальная длина.</param>
    public static string Truncate(string? value, int maxLength)
    {
        if (string.IsNullOrEmpty(value) || maxLength <= 0)
        {
            return string.Empty;
        }

        return value.Length <= maxLength ? value : value[..maxLength];
    }
}
