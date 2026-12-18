using System.Globalization;

namespace DarkSpace.Core.Text;

/// <summary>
/// Индекс среза в стиле Python: начало, конец (не включается) и шаг.
/// Отрицательные значения отсчитываются от конца последовательности, <see langword="null"/> —
/// «от края» (от начала при положительном шаге, от конца при отрицательном).
/// </summary>
/// <example>
/// <code>
/// new SliceIndex(-2)          // последние два элемента
/// new SliceIndex(0, -1)       // всё, кроме последнего
/// new SliceIndex(null, null, -1) // развёрнутый список
/// </code>
/// </example>
public readonly record struct SliceIndex
{
    /// <summary>Шаг среза по умолчанию: слева направо, каждый элемент.</summary>
    public const int DefaultStep = 1;

    /// <summary>
    /// Создаёт индекс среза.
    /// </summary>
    /// <param name="start">Начало среза; <see langword="null"/> — по умолчанию для направления шага.</param>
    /// <param name="end">Конец среза (не включается); <see langword="null"/> — по умолчанию.</param>
    /// <param name="step">Шаг среза, не равен нулю.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если <paramref name="step"/> равен нулю.</exception>
    public SliceIndex(int? start = null, int? end = null, int step = DefaultStep)
    {
        if (step == 0)
        {
            throw new ArgumentOutOfRangeException(nameof(step), step, "Шаг среза не может быть нулевым.");
        }

        Start = start;
        End = end;
        Step = step;
    }

    /// <summary>Начало среза; <see langword="null"/> — от начала (или от конца при отрицательном шаге).</summary>
    public int? Start { get; init; }

    /// <summary>Конец среза (не включается); <see langword="null"/> — до края в направлении шага.</summary>
    public int? End { get; init; }

    /// <summary>Шаг среза.</summary>
    public int Step { get; init; }

    /// <summary>Полный срез: все элементы в исходном порядке.</summary>
    public static SliceIndex All => new(null, null, DefaultStep);

    /// <summary>Срез от <paramref name="start"/> до конца последовательности.</summary>
    /// <param name="start">Начало среза (может быть отрицательным).</param>
    /// <param name="step">Шаг среза.</param>
    public static SliceIndex From(int start, int step = DefaultStep) => new(start, null, step);

    /// <summary>Срез от начала последовательности до <paramref name="end"/> (не включая).</summary>
    /// <param name="end">Конец среза (может быть отрицательным).</param>
    /// <param name="step">Шаг среза.</param>
    public static SliceIndex To(int end, int step = DefaultStep) => new(null, end, step);

    /// <summary>
    /// Шаг с учётом <see langword="default"/>-значения структуры: ноль трактуется как
    /// <see cref="DefaultStep"/>, чтобы неявно созданный <c>SliceIndex</c> означал полный срез.
    /// </summary>
    public int EffectiveStep => Step == 0 ? DefaultStep : Step;

    /// <summary>
    /// Переводит индекс среза в конкретные границы для последовательности указанной длины.
    /// Отрицательные значения отсчитываются от конца, выход за границы подрезается (как в Python).
    /// </summary>
    /// <param name="length">Длина последовательности.</param>
    /// <returns>Границы выборки; пустая выборка, если срез не содержит элементов.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если <paramref name="length"/> отрицательна.</exception>
    public SliceRange Resolve(int length)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(length);

        int step = EffectiveStep;
        if (step > 0)
        {
            int start = ResolveForward(Start, 0, length);
            int end = ResolveForward(End, length, length);
            if (end <= start)
            {
                return new SliceRange(start, 0, step);
            }

            // Число элементов как у range(start, end, step) в Python.
            long count = ((long)end - start + step - 1) / step;
            return new SliceRange(start, (int)count, step);
        }

        int reverseStart = ResolveBackward(Start, length - 1, length);
        int reverseEnd = ResolveBackward(End, -1, length);
        if (reverseEnd >= reverseStart)
        {
            return new SliceRange(reverseStart, 0, step);
        }

        long distance = (long)reverseStart - reverseEnd;
        long reverseStep = -(long)step;
        long reverseCount = (distance + reverseStep - 1) / reverseStep;
        return new SliceRange(reverseStart, (int)reverseCount, step);
    }

    /// <summary>Форматирует срез в виде <c>[start:end:step]</c> для логов и тестов.</summary>
    public override string ToString()
    {
        string start = Start?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
        string end = End?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
        string step = Step.ToString(CultureInfo.InvariantCulture);
        return $"[{start}:{end}:{step}]";
    }

    /// <summary>Разбор границы для положительного шага: отрицательные значения идут от конца.</summary>
    private static int ResolveForward(int? value, int fallback, int length)
    {
        int index = value ?? fallback;
        if (index < 0)
        {
            index += length;
        }

        return Math.Clamp(index, 0, length);
    }

    /// <summary>
    /// Разбор границы для отрицательного шага: отрицательные значения идут от конца,
    /// допустимый диапазон — от -1 (перед первым элементом) до последнего индекса.
    /// </summary>
    private static int ResolveBackward(int? value, int fallback, int length)
    {
        int index = value ?? fallback;
        if (value.HasValue && index < 0)
        {
            index += length;
        }

        return Math.Clamp(index, -1, length - 1);
    }
}