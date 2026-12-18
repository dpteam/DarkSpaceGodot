namespace DarkSpace.Core.Text;

/// <summary>
/// Разобранный для конкретной длины списка <see cref="SliceIndex"/>: с какого индекса начинать,
/// сколько элементов взять и с каким шагом (шаг может быть отрицательным).
/// </summary>
/// <param name="Start">Индекс первого элемента выборки.</param>
/// <param name="Count">Количество элементов выборки (0 — пустая выборка).</param>
/// <param name="Step">Шаг выборки; ноль не допускается.</param>
public readonly record struct SliceRange(int Start, int Count, int Step)
{
    /// <summary>Признак пустой выборки.</summary>
    public bool IsEmpty => Count == 0;

    /// <summary>Индекс последнего элемента выборки; для пустой выборки совпадает с <see cref="Start"/>.</summary>
    public int LastIndex => Count == 0 ? Start : Start + (Step * (Count - 1));

    /// <summary>
    /// Возвращает индекс элемента выборки по его порядковому номеру.
    /// </summary>
    /// <param name="position">Порядковый номер элемента в выборке (0 — первый).</param>
    /// <exception cref="ArgumentOutOfRangeException">Если номер вне выборки.</exception>
    public int IndexAt(int position)
    {
        if ((uint)position >= (uint)Count)
        {
            throw new ArgumentOutOfRangeException(
                nameof(position), position, $"Номер элемента должен быть в диапазоне 0..{Count - 1}.");
        }

        return Start + (Step * position);
    }
}