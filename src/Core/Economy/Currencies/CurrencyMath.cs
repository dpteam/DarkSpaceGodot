using System;
using System.Globalization;

namespace DarkSpace.Core.Economy.Currencies;

/// <summary>Детерминированная арифметика сумм и курсов валютного модуля.</summary>
/// <remarks>
/// Суммы кошельков хранятся в целых минорных единицах (<see cref="long"/>), курсы — в
/// <see cref="decimal"/>. Все округления явные (<see cref="MidpointRounding.AwayFromZero"/>),
/// промежуточные произведения больших сумм считаются через <see cref="Int128"/>, чтобы
/// результат не зависел от переполнения 64-битных типов.
/// </remarks>
public static class CurrencyMath
{
    /// <summary>Возвращает 10 в степени <paramref name="decimals"/> (0..8).</summary>
    /// <param name="decimals">Число знаков после запятой.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если <paramref name="decimals"/> вне 0..8.</exception>
    public static decimal Pow10(int decimals)
    {
        if (decimals < 0 || decimals > CurrencyLimits.MaxDecimals)
        {
            throw new ArgumentOutOfRangeException(nameof(decimals), decimals, "Недопустимое число знаков валюты.");
        }

        decimal value = 1m;
        for (int i = 0; i < decimals; i++)
        {
            value *= 10m;
        }

        return value;
    }

    /// <summary>Переводит минорные единицы в крупные единицы валюты.</summary>
    /// <param name="amountMinor">Сумма в минорных единицах.</param>
    /// <param name="decimals">Число знаков после запятой.</param>
    public static decimal MinorToMajor(long amountMinor, int decimals)
        => amountMinor / Pow10(decimals);

    /// <summary>
    /// Переводит крупные единицы в минорные с явным округлением.
    /// </summary>
    /// <param name="major">Сумма в крупных единицах.</param>
    /// <param name="decimals">Число знаков после запятой.</param>
    /// <exception cref="OverflowException">Если результат не помещается в <see cref="long"/>.</exception>
    public static long MajorToMinor(decimal major, int decimals)
    {
        decimal scaled = major * Pow10(decimals);
        decimal rounded = Math.Round(scaled, 0, MidpointRounding.AwayFromZero);
        if (rounded > long.MaxValue || rounded < long.MinValue)
        {
            throw new OverflowException("Сумма в минорных единицах не помещается в 64-битное целое.");
        }

        return (long)rounded;
    }

    /// <summary>Безопасно складывает два 64-битных числа с контролем переполнения.</summary>
    /// <param name="left">Первое слагаемое.</param>
    /// <param name="right">Второе слагаемое.</param>
    /// <param name="result">Сумма или 0 при переполнении.</param>
    /// <returns><see langword="true"/>, если сложение не переполнило <see cref="long"/>.</returns>
    public static bool TryAdd(long left, long right, out long result)
    {
        if ((right > 0 && left > long.MaxValue - right) || (right < 0 && left < long.MinValue - right))
        {
            result = 0;
            return false;
        }

        result = left + right;
        return true;
    }

    /// <summary>Вычисляет <c>a * b / divisor</c> через <see cref="Int128"/> с отбрасыванием дробной части.</summary>
    /// <param name="a">Множимое.</param>
    /// <param name="b">Множитель.</param>
    /// <param name="divisor">Делитель (больше нуля).</param>
    /// <exception cref="ArgumentOutOfRangeException">Если <paramref name="divisor"/> не положителен.</exception>
    /// <exception cref="OverflowException">Если результат не помещается в <see cref="long"/>.</exception>
    public static long MulDiv(long a, long b, long divisor)
    {
        if (divisor <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(divisor), divisor, "Делитель должен быть положительным.");
        }

        Int128 value = ((Int128)a * b) / divisor;
        if (value > long.MaxValue || value < long.MinValue)
        {
            throw new OverflowException("Результат MulDiv не помещается в 64-битное целое.");
        }

        return (long)value;
    }

    /// <summary>Вычисляет <c>a * b / divisor</c> с округлением вверх (для комиссий).</summary>
    /// <param name="a">Множимое.</param>
    /// <param name="b">Множитель.</param>
    /// <param name="divisor">Делитель (больше нуля).</param>
    /// <exception cref="ArgumentOutOfRangeException">Если <paramref name="divisor"/> не положителен.</exception>
    /// <exception cref="OverflowException">Если результат не помещается в <see cref="long"/>.</exception>
    public static long MulDivCeiling(long a, long b, long divisor)
    {
        if (divisor <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(divisor), divisor, "Делитель должен быть положительным.");
        }

        if (a <= 0 || b <= 0)
        {
            return 0;
        }

        Int128 product = (Int128)a * b;
        Int128 value = (product + divisor - 1) / divisor;
        if (value > long.MaxValue)
        {
            throw new OverflowException("Результат MulDivCeiling не помещается в 64-битное целое.");
        }

        return (long)value;
    }

    /// <summary>Округляет курс до 10 знаков детерминированно (от нуля).</summary>
    /// <param name="value">Курс.</param>
    public static decimal RoundRate(decimal value)
        => Math.Round(value, 10, MidpointRounding.AwayFromZero);

    /// <summary>Форматирует курс инвариантно (без экспоненты и культуры) для хеширования.</summary>
    /// <param name="value">Курс.</param>
    public static string FormatRate(decimal value)
        => value.ToString("0.############################", CultureInfo.InvariantCulture);
}
