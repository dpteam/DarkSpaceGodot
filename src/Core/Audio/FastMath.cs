using System;

namespace DarkSpace.Core.Audio;

/// <summary>
/// Быстрая детерминированная синусоида по таблице 4096 отсчётов с линейной интерполяцией.
/// </summary>
/// <remarks>
/// Ошибка относительно <see cref="Math.Sin(double)"/> &lt; 1e-6, что на порядки ниже 16-битного
/// квантования (−96 дБ). Используется в тяжёлых рецептах (меню/шиммер/FM-пинги), где важна
/// скорость фонового бейка в Debug-сборке; таблица строится один раз из <see cref="Math.Sin(double)"/>.
/// </remarks>
public static class FastMath
{
    private const int TableSize = 4096;
    private const int TableMask = TableSize - 1;
    private const double TwoPi = Math.PI * 2.0;

    private static readonly float[] SineTable = BuildSineTable();

    /// <summary>Синус по фазе в долях цикла (1.0 = 2π).</summary>
    /// <param name="cycles">Фаза в циклах (любое конечное значение, приводится по модулю 1).</param>
    public static float SinCycles(double cycles)
    {
        double c = cycles - Math.Floor(cycles);
        double pos = c * TableSize;
        int index = (int)pos;
        float frac = (float)(pos - index);
        float a = SineTable[index & TableMask];
        float b = SineTable[(index + 1) & TableMask];
        return a + ((b - a) * frac);
    }

    /// <summary>Синус по фазе в радианах.</summary>
    /// <param name="radians">Фаза в радианах.</param>
    public static float SinRadians(double radians) => SinCycles(radians / TwoPi);

    private static float[] BuildSineTable()
    {
        var table = new float[TableSize];
        for (int i = 0; i < TableSize; i++)
        {
            table[i] = (float)Math.Sin(TwoPi * i / TableSize);
        }

        return table;
    }
}
