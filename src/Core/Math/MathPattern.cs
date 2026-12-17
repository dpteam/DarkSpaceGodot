using DarkSpace.Core.Utils;
using SysMath = System.Math;

namespace DarkSpace.Core.MathCore;

/// <summary>Полярная точка паттерна (радиус и угол в радианах).</summary>
/// <param name="Radius">Радиус (в тех же единицах, что задал вызывающий код).</param>
/// <param name="AngleRadians">Угол в радианах [0; 2π).</param>
public readonly record struct MathPolarPoint(double Radius, double AngleRadians);

/// <summary>
/// Детерминированные паттерны: геометрические шаги, орбитальные радиусы, ритмы и фазы.
/// </summary>
/// <remarks>
/// <para>
/// Целочисленные паттерны (<see cref="RhythmSteps"/>, <see cref="LatticePattern"/>,
/// <see cref="Fibonacci"/>) побитово стабильны между платформами. Паттерны на
/// <see cref="double"/> используют только базовые операции IEEE 754; <see cref="OctaveFrequency"/>
/// дополнительно вызывает <c>Math.Pow</c>, который может отличаться в последнем бите на разных
/// платформах — для ветвления по сиду его использовать нельзя, только для звука/визуала с допуском.
/// </para>
/// <para>
/// Ни один метод не использует <c>Math.Sin</c>/<c>Math.Cos</c>: фазы возвращаются как числа,
/// а тригонометрия остаётся делом представления.
/// </para>
/// </remarks>
public static class MathPattern
{
    /// <summary>Минимальная частота звука, Гц (нижняя граница защиты от нуля).</summary>
    public const double MinFrequencyHz = 1.0e-3;

    /// <summary>Максимальная частота звука, Гц (верхняя граница защиты от переполнения).</summary>
    public const double MaxFrequencyHz = 1.0e6;

    /// <summary>Строит геометрическую последовательность из <paramref name="count"/> шагов.</summary>
    /// <param name="count">Число шагов (0 даёт пустой массив).</param>
    /// <param name="start">Первый член; должен быть конечным.</param>
    /// <param name="ratio">Знаменатель; должен быть конечным и положительным.</param>
    /// <returns>Массив значений; нефинитные произведения заменяются на 0.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если <paramref name="count"/> отрицателен.</exception>
    /// <exception cref="ArgumentException">Если <paramref name="start"/> или <paramref name="ratio"/> некорректны.</exception>
    public static double[] GeometricSteps(int count, double start, double ratio)
    {
        if (count < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(count), "Число шагов не может быть отрицательным.");
        }

        if (!double.IsFinite(start))
        {
            throw new ArgumentException("Начальное значение должно быть конечным.", nameof(start));
        }

        if (!double.IsFinite(ratio) || ratio <= 0.0)
        {
            throw new ArgumentException("Знаменатель должен быть конечным и положительным.", nameof(ratio));
        }

        var result = new double[count];
        double value = start;
        for (int i = 0; i < count; i++)
        {
            result[i] = double.IsFinite(value) ? value : 0.0;
            value *= ratio;
        }

        return result;
    }

    /// <summary>Строит радиальные коэффициенты орбит с шагом √φ: 1, r, r², …</summary>
    /// <param name="count">Число орбит.</param>
    /// <returns>Массив коэффициентов относительно первой орбиты.</returns>
    public static double[] OrbitRadiusFactors(int count)
        => OrbitRadiusFactors(count, MathCoefficients.OrbitRadiusStep);

    /// <summary>Строит радиальные коэффициенты орбит: 1, r, r², …</summary>
    /// <param name="count">Число орбит.</param>
    /// <param name="ratio">Радиальный шаг.</param>
    /// <returns>Массив коэффициентов относительно первой орбиты.</returns>
    public static double[] OrbitRadiusFactors(int count, double ratio)
        => GeometricSteps(count, 1.0, ratio);

    /// <summary>Строит радиусы орбит в астрономических единицах с шагом √φ.</summary>
    /// <param name="count">Число орбит.</param>
    /// <param name="firstRadiusAu">Радиус первой орбиты, а.е.; должен быть положительным.</param>
    /// <returns>Массив радиусов.</returns>
    public static double[] OrbitRadiiAu(int count, double firstRadiusAu)
        => OrbitRadiiAu(count, firstRadiusAu, MathCoefficients.OrbitRadiusStep);

    /// <summary>Строит радиусы орбит в астрономических единицах.</summary>
    /// <param name="count">Число орбит.</param>
    /// <param name="firstRadiusAu">Радиус первой орбиты, а.е.; должен быть положительным.</param>
    /// <param name="ratio">Радиальный шаг.</param>
    /// <returns>Массив радиусов.</returns>
    public static double[] OrbitRadiiAu(int count, double firstRadiusAu, double ratio)
        => GeometricSteps(count, firstRadiusAu, ratio);

    /// <summary>Возвращает первые числа Фибоначчи (F₀ = 0, F₁ = 1).</summary>
    /// <param name="count">Число членов; не больше 93 из-за переполнения <see cref="ulong"/>.</param>
    /// <returns>Массив чисел Фибоначчи.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если count отрицателен или больше 93.</exception>
    public static ulong[] Fibonacci(int count)
    {
        if (count < 0 || count > 93)
        {
            throw new ArgumentOutOfRangeException(nameof(count), "Число членов Фибоначчи должно быть в диапазоне 0..93.");
        }

        var result = new ulong[count];
        ulong previous = 0;
        ulong current = 1;
        for (int i = 0; i < count; i++)
        {
            result[i] = previous;
            ulong next = previous + current;
            previous = current;
            current = next;
        }

        return result;
    }

    /// <summary>Строит радиусы по числам Фибоначчи от базового радиуса.</summary>
    /// <param name="count">Число радиусов; не больше 93.</param>
    /// <param name="firstRadius">Радиус, соответствующий F₁ = 1; должен быть положительным.</param>
    /// <returns>Массив радиусов; переполнение заменяется на 0.</returns>
    public static double[] FibonacciRadii(int count, double firstRadius)
    {
        if (!double.IsFinite(firstRadius) || firstRadius < 0.0)
        {
            throw new ArgumentException("Базовый радиус должен быть конечным и неотрицательным.", nameof(firstRadius));
        }

        ulong[] fibonacci = Fibonacci(count);
        var result = new double[count];
        for (int i = 0; i < count; i++)
        {
            double value = fibonacci[i] * firstRadius;
            result[i] = double.IsFinite(value) ? value : 0.0;
        }

        return result;
    }

    /// <summary>Строит фазы [0; 1) с золотым шагом: i·(1 − 1/φ) по модулю 1.</summary>
    /// <param name="count">Число фаз.</param>
    /// <returns>Массив фаз в оборотах.</returns>
    public static double[] WavePhases(int count)
    {
        if (count < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(count), "Число фаз не может быть отрицательным.");
        }

        var result = new double[count];
        for (int i = 0; i < count; i++)
        {
            result[i] = MathRanges.Wrap01(i * MathConstants.GoldenAngleTurns);
        }

        return result;
    }

    /// <summary>
    /// Строит детерминированный ритм из <paramref name="count"/> шагов в диапазоне 1..<paramref name="modulus"/>.
    /// </summary>
    /// <param name="count">Число шагов.</param>
    /// <param name="modulus">Максимальный шаг; должен быть положительным.</param>
    /// <param name="seed">Сид ритма.</param>
    /// <returns>Массив шагов; одинаковые аргументы дают побитово одинаковый результат.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если count отрицателен или modulus меньше 1.</exception>
    public static int[] RhythmSteps(int count, int modulus, ulong seed)
    {
        if (count < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(count), "Число шагов не может быть отрицательным.");
        }

        if (modulus < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(modulus), "Модуль ритма должен быть положительным.");
        }

        var random = new DeterministicRandom(MathSeedMixer.Mix(seed, 0UL, "pattern.rhythm"));
        var result = new int[count];
        for (int i = 0; i < count; i++)
        {
            result[i] = random.NextInt(0, modulus) + 1;
        }

        return result;
    }

    /// <summary>Строит модулярную решётку шагов (узоры, тайлы, пазы).</summary>
    /// <param name="count">Число элементов.</param>
    /// <param name="modulus">Модуль; должен быть не меньше 2.</param>
    /// <param name="step">Шаг; должен быть не меньше 1.</param>
    /// <returns>Массив значений (i·step) mod modulus.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если параметры выходят за допустимые границы.</exception>
    public static int[] LatticePattern(int count, int modulus, int step)
    {
        if (count < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(count), "Число элементов не может быть отрицательным.");
        }

        if (modulus < 2)
        {
            throw new ArgumentOutOfRangeException(nameof(modulus), "Модуль решётки должен быть не меньше 2.");
        }

        if (step < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(step), "Шаг решётки должен быть положительным.");
        }

        var result = new int[count];
        for (int i = 0; i < count; i++)
        {
            result[i] = (int)(((long)i * step) % modulus);
        }

        return result;
    }

    /// <summary>Строит спираль Фогеля (радиус √((i+0.5)/n), угол — золотой).</summary>
    /// <param name="count">Число точек.</param>
    /// <returns>Массив полярных точек с радиусом 0..1 и углом [0; 2π).</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если count отрицателен.</exception>
    public static MathPolarPoint[] VogelSpiral(int count)
    {
        if (count < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(count), "Число точек не может быть отрицательным.");
        }

        var result = new MathPolarPoint[count];
        if (count == 0)
        {
            return result;
        }

        for (int i = 0; i < count; i++)
        {
            double radius = SysMath.Sqrt((i + 0.5) / count);
            double turns = MathRanges.Wrap01(i * MathConstants.GoldenAngleTurns);
            result[i] = new MathPolarPoint(radius, turns * 2.0 * MathConstants.Pi);
        }

        return result;
    }

    /// <summary>Сдвигает частоту на указанное число полутонов равномерной темперации.</summary>
    /// <param name="baseFrequencyHz">Базовая частота, Гц; должна быть конечной и положительной.</param>
    /// <param name="semitones">Сдвиг в полутонах (может быть отрицательным).</param>
    /// <returns>Частота в [MinFrequencyHz; MaxFrequencyHz].</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если базовая частота некорректна.</exception>
    /// <remarks>
    /// Использует <c>Math.Pow</c>; результат может отличаться в последнем бите между платформами,
    /// поэтому не применяйте его для выбора веток генерации — только для звука и визуала.
    /// </remarks>
    public static double OctaveFrequency(double baseFrequencyHz, int semitones)
    {
        if (!double.IsFinite(baseFrequencyHz) || baseFrequencyHz <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(baseFrequencyHz), "Частота должна быть конечной и положительной.");
        }

        double value = baseFrequencyHz * SysMath.Pow(2.0, semitones / 12.0);
        return MathRanges.ClampFinite(value, MinFrequencyHz, MaxFrequencyHz, MinFrequencyHz);
    }

    /// <summary>Строит ряд частот от базовой с шагом в полутонах.</summary>
    /// <param name="count">Число частот.</param>
    /// <param name="baseFrequencyHz">Базовая частота, Гц.</param>
    /// <param name="stepSemitones">Шаг в полутонах (по умолчанию 1).</param>
    /// <returns>Массив частот возрастающей/убывающей шкалы.</returns>
    public static double[] OctaveScale(int count, double baseFrequencyHz, int stepSemitones = 1)
    {
        if (count < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(count), "Число частот не может быть отрицательным.");
        }

        var result = new double[count];
        for (int i = 0; i < count; i++)
        {
            result[i] = OctaveFrequency(baseFrequencyHz, i * stepSemitones);
        }

        return result;
    }
}