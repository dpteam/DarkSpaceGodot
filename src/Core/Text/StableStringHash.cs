using System.Globalization;
using System.Text;

namespace DarkSpace.Core.Text;

/// <summary>
/// Детерминированный хеш строк: FNV-1a 32/64 по байтам UTF-8.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="string.GetHashCode()"/> не подходит для сохранений, digest'ов и имён: в .NET он
/// рандомизирован между процессами. Здесь хеш считается по байтам UTF-8 фиксированными
/// константами FNV-1a, поэтому одинаков на любой машине, в любом процессе и при любой культуре.
/// </para>
/// <para>
/// Используется для digest'ов состояния и стабильных имён (например, «chunk-1a2b3c4d»).
/// Криптостойкость не обеспечивается — это не замена SHA-256.
/// </para>
/// <para>
/// Нормализация Unicode не выполняется: строки сравниваются по кодпоинтам как есть,
/// поэтому «ё» в NFC и NFD дадут разные хеши.
/// </para>
/// </remarks>
public static class StableStringHash
{
    /// <summary>Базовое значение FNV-1a для 32 бит.</summary>
    public const uint OffsetBasis32 = 2166136261u;

    /// <summary>Множитель FNV-1a для 32 бит.</summary>
    public const uint Prime32 = 16777619u;

    /// <summary>Базовое значение FNV-1a для 64 бит.</summary>
    public const ulong OffsetBasis64 = 14695981039346656037UL;

    /// <summary>Множитель FNV-1a для 64 бит.</summary>
    public const ulong Prime64 = 1099511628211UL;

    /// <summary>Максимум байтов UTF-8 на один кодпоинт.</summary>
    private const int MaxBytesPerRune = 4;

    /// <summary>Возвращает 32-битный хеш FNV-1a строки по её байтам UTF-8.</summary>
    /// <param name="text">Текст; пустая строка даёт <see cref="OffsetBasis32"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="text"/> — <see langword="null"/>.</exception>
    public static uint Compute32(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        uint hash = OffsetBasis32;
        Span<byte> buffer = stackalloc byte[MaxBytesPerRune];
        foreach (Rune rune in text.EnumerateRunes())
        {
            int length = rune.EncodeToUtf8(buffer);
            for (int i = 0; i < length; i++)
            {
                hash ^= buffer[i];
                hash *= Prime32;
            }
        }

        return hash;
    }

    /// <summary>Возвращает 64-битный хеш FNV-1a строки по её байтам UTF-8.</summary>
    /// <param name="text">Текст; пустая строка даёт <see cref="OffsetBasis64"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="text"/> — <see langword="null"/>.</exception>
    public static ulong Compute64(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        ulong hash = OffsetBasis64;
        Span<byte> buffer = stackalloc byte[MaxBytesPerRune];
        foreach (Rune rune in text.EnumerateRunes())
        {
            int length = rune.EncodeToUtf8(buffer);
            for (int i = 0; i < length; i++)
            {
                hash ^= buffer[i];
                hash *= Prime64;
            }
        }

        return hash;
    }

    /// <summary>Продолжает 32-битный хеш по готовым байтам UTF-8.</summary>
    /// <param name="utf8">Байты в кодировке UTF-8.</param>
    public static uint Compute32(ReadOnlySpan<byte> utf8)
        => Continue32(OffsetBasis32, utf8);

    /// <summary>Продолжает 64-битный хеш по готовым байтам UTF-8.</summary>
    /// <param name="utf8">Байты в кодировке UTF-8.</param>
    public static ulong Compute64(ReadOnlySpan<byte> utf8)
        => Continue64(OffsetBasis64, utf8);

    /// <summary>Возвращает 32-битный хеш в виде 8 шестнадцатеричных символов в нижнем регистре.</summary>
    /// <param name="text">Текст.</param>
    public static string ComputeHex32(string text)
        => Compute32(text).ToString("x8", CultureInfo.InvariantCulture);

    /// <summary>Возвращает 64-битный хеш в виде 16 шестнадцатеричных символов в нижнем регистре.</summary>
    /// <param name="text">Текст.</param>
    public static string ComputeHex64(string text)
        => Compute64(text).ToString("x16", CultureInfo.InvariantCulture);

    /// <summary>Продолжает 32-битный хеш по байтам (для склейки нескольких фрагментов).</summary>
    /// <param name="hash">Текущее значение хеша.</param>
    /// <param name="bytes">Очередные байты.</param>
    public static uint Continue32(uint hash, ReadOnlySpan<byte> bytes)
    {
        foreach (byte value in bytes)
        {
            hash ^= value;
            hash *= Prime32;
        }

        return hash;
    }

    /// <summary>Продолжает 64-битный хеш по байтам (для склейки нескольких фрагментов).</summary>
    /// <param name="hash">Текущее значение хеша.</param>
    /// <param name="bytes">Очередные байты.</param>
    public static ulong Continue64(ulong hash, ReadOnlySpan<byte> bytes)
    {
        foreach (byte value in bytes)
        {
            hash ^= value;
            hash *= Prime64;
        }

        return hash;
    }
}