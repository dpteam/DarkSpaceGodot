using System.Text;

namespace DarkSpace.Core.Text;

/// <summary>
/// Расширения для списков строк: соединение, обрезка, поиск и срезы в стиле Python.
/// </summary>
/// <remarks>
/// Все сравнения строк — <see cref="StringComparison.Ordinal"/> или
/// <see cref="StringComparison.OrdinalIgnoreCase"/>, чтобы результат не зависел от текущей культуры.
/// Методы срезов обобщены: они одинаково работают и для <see cref="IReadOnlyList{T}"/> строк,
/// и для списков любых других элементов.
/// </remarks>
public static class StringListExtensions
{
    /// <summary>
    /// Соединяет элементы списка через разделитель. Элементы <see langword="null"/>
    /// считаются пустыми строками.
    /// </summary>
    /// <param name="list">Список строк.</param>
    /// <param name="separator">Разделитель; пустая строка — склейка без разделителя.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="list"/> или <paramref name="separator"/> — <see langword="null"/>.</exception>
    public static string Join(this IReadOnlyList<string> list, string separator)
    {
        ArgumentNullException.ThrowIfNull(list);
        ArgumentNullException.ThrowIfNull(separator);

        return list.Count switch
        {
            0 => string.Empty,
            1 => list[0] ?? string.Empty,
            _ => JoinSlow(list, separator),
        };
    }

    /// <summary>
    /// Срезает символы с обоих концов каждого элемента списка и возвращает новый список.
    /// Исходный список не меняется.
    /// </summary>
    /// <param name="list">Список строк.</param>
    /// <param name="pattern">
    /// Набор символов, которые срезаются с концов каждого элемента; <see langword="null"/> или
    /// пустая строка — срезаются пробельные символы (в том числе неразрывный пробел).
    /// </param>
    /// <exception cref="ArgumentNullException">Если <paramref name="list"/> — <see langword="null"/>.</exception>
    public static IReadOnlyList<string> TrimAll(this IReadOnlyList<string> list, string? pattern = null)
    {
        ArgumentNullException.ThrowIfNull(list);

        ReadOnlySpan<char> trimChars = pattern is null ? default : pattern.AsSpan();
        if (list.Count == 0)
        {
            return Array.Empty<string>();
        }

        var result = new string[list.Count];
        for (int i = 0; i < result.Length; i++)
        {
            string element = list[i] ?? string.Empty;
            result[i] = trimChars.IsEmpty
                ? element.Trim()
                : element.AsSpan().Trim(trimChars).ToString();
        }

        return result;
    }

    /// <summary>
    /// Проверяет, есть ли в списке строка с указанным значением.
    /// </summary>
    /// <param name="list">Список строк.</param>
    /// <param name="value">Искомая строка.</param>
    /// <param name="caseSensitive">
    /// <see langword="true"/> — сравнение <see cref="StringComparison.Ordinal"/>,
    /// <see langword="false"/> — <see cref="StringComparison.OrdinalIgnoreCase"/>.
    /// </param>
    /// <exception cref="ArgumentNullException">Если <paramref name="list"/> или <paramref name="value"/> — <see langword="null"/>.</exception>
    public static bool Contains(this IReadOnlyList<string> list, string value, bool caseSensitive = true)
    {
        ArgumentNullException.ThrowIfNull(list);
        ArgumentNullException.ThrowIfNull(value);

        StringComparison comparison = caseSensitive
            ? StringComparison.Ordinal
            : StringComparison.OrdinalIgnoreCase;
        for (int i = 0; i < list.Count; i++)
        {
            if (string.Equals(list[i], value, comparison))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Возвращает новый список из элементов выбранного среза.</summary>
    /// <param name="list">Исходный список.</param>
    /// <param name="index">Индекс среза в стиле Python.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="list"/> — <see langword="null"/>.</exception>
    public static IReadOnlyList<T> Slice<T>(this IReadOnlyList<T> list, SliceIndex index)
    {
        ArgumentNullException.ThrowIfNull(list);

        SliceRange range = index.Resolve(list.Count);
        if (range.IsEmpty)
        {
            return Array.Empty<T>();
        }

        var result = new T[range.Count];
        for (int i = 0; i < result.Length; i++)
        {
            result[i] = list[range.IndexAt(i)];
        }

        return result;
    }

    /// <summary>Возвращает новый список из среза <c>[start:end:step]</c>.</summary>
    /// <param name="list">Исходный список.</param>
    /// <param name="start">Начало среза (может быть отрицательным).</param>
    /// <param name="end">Конец среза, не включается (может быть отрицательным).</param>
    /// <param name="step">Шаг среза, не равен нулю.</param>
    public static IReadOnlyList<T> Slice<T>(
        this IReadOnlyList<T> list,
        int start,
        int end,
        int step = SliceIndex.DefaultStep)
        => Slice(list, new SliceIndex(start, end, step));

    /// <summary>Возвращает новый список от <paramref name="start"/> до конца.</summary>
    /// <param name="list">Исходный список.</param>
    /// <param name="start">Начало среза (может быть отрицательным).</param>
    /// <param name="step">Шаг среза, не равен нулю.</param>
    public static IReadOnlyList<T> From<T>(this IReadOnlyList<T> list, int start, int step = SliceIndex.DefaultStep)
        => Slice(list, SliceIndex.From(start, step));

    /// <summary>Возвращает новый список от начала до <paramref name="end"/> (не включая).</summary>
    /// <param name="list">Исходный список.</param>
    /// <param name="end">Конец среза (может быть отрицательным).</param>
    /// <param name="step">Шаг среза, не равен нулю.</param>
    public static IReadOnlyList<T> To<T>(this IReadOnlyList<T> list, int end, int step = SliceIndex.DefaultStep)
        => Slice(list, SliceIndex.To(end, step));

    /// <summary>Склейка списка из двух и более элементов: заранее известный размер буфера.</summary>
    private static string JoinSlow(IReadOnlyList<string> list, string separator)
    {
        int length = separator.Length * (list.Count - 1);
        for (int i = 0; i < list.Count; i++)
        {
            length += list[i]?.Length ?? 0;
        }

        var builder = new StringBuilder(length);
        for (int i = 0; i < list.Count; i++)
        {
            if (i > 0)
            {
                builder.Append(separator);
            }

            builder.Append(list[i]);
        }

        return builder.ToString();
    }
}