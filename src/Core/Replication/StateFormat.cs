using System;
using System.Buffers.Binary;
using System.Text;

namespace DarkSpace.Core.Replication;

/// <summary>
/// Константы и хеш-функции бинарного формата репликации состояний.
/// </summary>
/// <remarks>
/// <para>
/// Проводной формат (подробно — <c>docs/replication-core.md</c>):
/// </para>
/// <list type="bullet">
/// <item><description>VLQ — группы по 7 бит, старшая группа первой (MSB-first), бит 7 байта — «есть продолжение».</description></item>
/// <item><description>Fixed-width (int16/u16/int32/u32) и IEEE-754 (float32/double) — little-endian.</description></item>
/// <item><description>Digest — FNV-1a 32; вход канонизируется big-endian независимо от проводного порядка,
/// поэтому хеш не зависит от платформы и не совпадает с байтами значения на проводе.</description></item>
/// </list>
/// <para>
/// Формат не использует JSON: состояния реплицируются байтами, детерминированно и без
/// промежуточных аллокаций строк.
/// </para>
/// </remarks>
public static class StateFormat
{
    /// <summary>Сентинел «нет размера» (NPos) для полей <c>Size</c>.</summary>
    public const uint NPos = uint.MaxValue;

    /// <summary>Лимит пакета состояния по умолчанию, байты (укладывается в MTU без фрагментации).</summary>
    public const int DefaultMaxPacketBytes = 1200;

    /// <summary>Начальное значение FNV-1a 32.</summary>
    public const uint FnvOffsetBasis = 2166136261u;

    /// <summary>Простое множитель FNV-1a 32.</summary>
    public const uint FnvPrime = 16777619u;

    /// <summary>Максимум байт в VLQ для 32-битного значения (5 групп × 7 бит ≥ 32).</summary>
    public const int MaxVarUIntBytes = 5;

    /// <summary>Максимум байт в VLQ для 64-битного значения (10 групп × 7 бит ≥ 64).</summary>
    public const int MaxVarULongBytes = 10;

    /// <summary>Строгий UTF-8: невалидные последовательности — ошибка, а не замена символов.</summary>
    internal static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>Продолжает FNV-1a 32 по байтам.</summary>
    /// <param name="digest">Текущее значение хеша.</param>
    /// <param name="data">Байты, которые нужно добавить.</param>
    /// <returns>Новое значение хеша.</returns>
    public static uint Fnv1a(uint digest, ReadOnlySpan<byte> data)
    {
        foreach (byte value in data)
        {
            digest ^= value;
            digest *= FnvPrime;
        }

        return digest;
    }

    /// <summary>Считает FNV-1a 32 по байтам.</summary>
    /// <param name="data">Входные байты.</param>
    /// <returns>32-битный хеш.</returns>
    public static uint Fnv1a(ReadOnlySpan<byte> data) => Fnv1a(FnvOffsetBasis, data);

    /// <summary>Продолжает FNV-1a 32 по тексту в UTF-8 (культуронезависимо).</summary>
    /// <param name="digest">Текущее значение хеша.</param>
    /// <param name="text">Текст для добавления.</param>
    /// <returns>Новое значение хеша.</returns>
    public static uint Fnv1aText(uint digest, string text)
        => Fnv1a(digest, StrictUtf8.GetBytes(text));

    /// <summary>Считает FNV-1a 32 по тексту в UTF-8.</summary>
    /// <param name="text">Текст для хеширования.</param>
    /// <returns>32-битный хеш.</returns>
    public static uint Fnv1aText(string text) => Fnv1aText(FnvOffsetBasis, text);

    /// <summary>Записывает 32-битное значение в big-endian порядке (канонический вид для хеша).</summary>
    /// <param name="destination">Приёмник не короче 4 байт.</param>
    /// <param name="value">Значение.</param>
    public static void WriteUInt32BigEndian(Span<byte> destination, uint value)
        => BinaryPrimitives.WriteUInt32BigEndian(destination, value);
}
