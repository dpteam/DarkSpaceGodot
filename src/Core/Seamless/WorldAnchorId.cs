using System;
using System.Globalization;
using System.Text;

namespace DarkSpace.Core.Seamless;

/// <summary>
/// Стабильный детерминированный идентификатор якоря мира (64-битное значение без <see cref="Guid"/>).
/// </summary>
/// <remarks>
/// <see cref="Value"/> = 0 зарезервировано под «нет якоря». Идентификаторы можно задавать явно
/// (например, из индексов системы/тела) или получать детерминированно из строкового ключа
/// через <see cref="FromStableKey"/>.
/// </remarks>
public readonly record struct WorldAnchorId(ulong Value) : IComparable<WorldAnchorId>
{
    /// <summary>Пустой (недействительный) идентификатор.</summary>
    public static WorldAnchorId None => new(0UL);

    /// <summary>Канонический идентификатор корневого системного якоря.</summary>
    public static WorldAnchorId SystemRoot => new(1UL);

    /// <summary>Признак пустого идентификатора.</summary>
    public bool IsNone => Value == 0UL;

    /// <summary>Сравнивает идентификаторы по числовому значению (детерминированный порядок).</summary>
    /// <param name="other">Другой идентификатор.</param>
    public int CompareTo(WorldAnchorId other) => Value.CompareTo(other.Value);

    /// <summary>Возвращает стабильную шестнадцатеричную строку вида <c>A0000000000000001</c>.</summary>
    public override string ToString()
        => "A" + Value.ToString("X16", CultureInfo.InvariantCulture);

    /// <summary>Разбирает строку, полученную из <see cref="ToString"/> (или голое hex-значение).</summary>
    /// <param name="text">Строка с идентификатором.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="text"/> равен <see langword="null"/>.</exception>
    /// <exception cref="FormatException">Если строка не является корректным идентификатором.</exception>
    public static WorldAnchorId Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (!TryParse(text, out WorldAnchorId id))
        {
            throw new FormatException($"Некорректный идентификатор якоря: '{text}'.");
        }

        return id;
    }

    /// <summary>Пытается разобрать идентификатор якоря.</summary>
    /// <param name="text">Строка с идентификатором.</param>
    /// <param name="id">Разобранный идентификатор или <see cref="None"/>.</param>
    public static bool TryParse(string? text, out WorldAnchorId id)
    {
        id = None;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        ReadOnlySpan<char> span = text.AsSpan().Trim();
        if (span.Length > 1 && (span[0] == 'A' || span[0] == 'a'))
        {
            span = span.Slice(1);
        }

        if (span.Length == 0)
        {
            return false;
        }

        if (!ulong.TryParse(span, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out ulong value))
        {
            return false;
        }

        id = new WorldAnchorId(value);
        return true;
    }

    /// <summary>
    /// Детерминированно получает идентификатор из строкового ключа (FNV-1a 64 + финализатор SplitMix64).
    /// </summary>
    /// <param name="stableKey">Стабильный ASCII/UTF-8 ключ (например, <c>system:0:planet:3</c>).</param>
    /// <remarks>
    /// Не использует рантайм-хеш строки и не зависит от платформы: одинаковый ключ
    /// всегда даёт одинаковый идентификатор. Нулевое значение заменяется на 1, чтобы не совпасть с <see cref="None"/>.
    /// </remarks>
    /// <exception cref="ArgumentNullException">Если <paramref name="stableKey"/> равен <see langword="null"/>.</exception>
    public static WorldAnchorId FromStableKey(string stableKey)
    {
        ArgumentNullException.ThrowIfNull(stableKey);
        byte[] bytes = Encoding.UTF8.GetBytes(stableKey);
        ulong hash = 14695981039346656037UL;
        const ulong prime = 1099511628211UL;
        for (int i = 0; i < bytes.Length; i++)
        {
            hash ^= bytes[i];
            hash *= prime;
        }

        hash = Mix(hash);
        return new WorldAnchorId(hash == 0UL ? 1UL : hash);
    }

    /// <summary>Финализатор SplitMix64 для детерминированного смешивания битов.</summary>
    /// <param name="value">Входное значение.</param>
    public static ulong Mix(ulong value)
    {
        value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
        value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
        return value ^ (value >> 31);
    }
}
