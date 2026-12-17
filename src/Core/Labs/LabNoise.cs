using System;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Labs;

/// <summary>
/// Статический детерминированный шум для отображения измерений (не потребляет состояние
/// симуляционного <see cref="DeterministicRandom"/> и потому безопасен для восстановления сессий).
/// </summary>
public static class LabNoise
{
    private const double UInt64ToUnit = 1.0 / 18446744073709551616.0;

    /// <summary>Возвращает детерминированное равномерное число в [0; 1) по сиду, тегу и индексу.</summary>
    /// <param name="seed">Сид сессии.</param>
    /// <param name="tag">Тег источника шума.</param>
    /// <param name="index">Индекс (например, номер кадра или линии).</param>
    public static double Unit(ulong seed, string tag, int index)
    {
        ulong hash = SeedHelper.Combine(seed, tag, unchecked((ulong)(uint)index));
        hash = Mix(hash);
        return (hash >> 11) * UInt64ToUnit;
    }

    /// <summary>Возвращает детерминированное число в [-1; 1) по сиду, тегу и индексу.</summary>
    /// <param name="seed">Сид сессии.</param>
    /// <param name="tag">Тег источника шума.</param>
    /// <param name="index">Индекс.</param>
    public static double Signed(ulong seed, string tag, int index) => (Unit(seed, tag, index) * 2.0) - 1.0;

    /// <summary>
    /// Возвращает детерминированную нормально распределённую величину (μ = 0, σ = 1)
    /// методом Бокса — Мюллера на двух независимых хешах (без состояния).
    /// </summary>
    /// <param name="seed">Сид сессии.</param>
    /// <param name="tag">Тег источника шума.</param>
    /// <param name="index">Индекс.</param>
    public static double Gaussian(ulong seed, string tag, int index)
    {
        double u1 = 1.0 - Unit(seed, tag + ":a", index); // (0; 1], чтобы избежать log(0)
        double u2 = Unit(seed, tag + ":b", index);
        double magnitude = Math.Sqrt(-2.0 * Math.Log(u1));
        return magnitude * Math.Cos(2.0 * Math.PI * u2);
    }

    private static ulong Mix(ulong value)
    {
        value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
        value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
        return value ^ (value >> 31);
    }
}
