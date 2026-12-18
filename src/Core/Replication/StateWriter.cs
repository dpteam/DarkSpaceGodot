using System;
using System.Buffers.Binary;
using System.Text;

namespace DarkSpace.Core.Replication;

/// <summary>
/// Пишущий бинарный кодек состояний: VLQ, fixed-width little-endian, строки UTF-8.
/// </summary>
/// <remarks>
/// <para>
/// Формат описан в <c>docs/replication-core.md</c>. Ключевые решения:
/// </para>
/// <list type="bullet">
/// <item><description>VLQ пишет старшую 7-битную группу первой (MSB-first), как в прототипе DarkSpaceCpp.</description></item>
/// <item><description>Все fixed-width значения (int16/u16/int32/u32/float32/double) — little-endian,
/// чтобы на x86/x64 не было преобразований.</description></item>
/// <item><description>Буфер растёт динамически, но не выше <see cref="MaxBytes"/>: переполнение — это
/// <see cref="StatePacketOverflowException"/>, а не тихая обрезка пакета.</description></item>
/// </list>
/// <para>
/// Класс не потокобезопасен: на каждое состояние/пакет — свой экземпляр (их можно переиспользовать
/// через <see cref="Clear"/>).
/// </para>
/// </remarks>
public sealed class StateWriter
{
    private byte[] _buffer;
    private int _length;

    /// <summary>Создаёт писатель с лимитом пакета.</summary>
    /// <param name="maxBytes">Максимальный размер пакета в байтах (не меньше 16).</param>
    /// <exception cref="ArgumentOutOfRangeException">Лимит меньше 16 байт.</exception>
    public StateWriter(int maxBytes = StateFormat.DefaultMaxPacketBytes)
    {
        if (maxBytes < 16)
        {
            throw new ArgumentOutOfRangeException(nameof(maxBytes), maxBytes, "Лимит пакета должен быть не меньше 16 байт.");
        }

        MaxBytes = maxBytes;
        _buffer = new byte[Math.Min(maxBytes, 256)];
    }

    /// <summary>Лимит пакета в байтах.</summary>
    public int MaxBytes { get; }

    /// <summary>Сколько байт уже записано.</summary>
    public int Length => _length;

    /// <summary>Записанные байты без копирования.</summary>
    /// <remarks>Ссылка валидна до следующей записи: дальнейшая запись может пересоздать буфер.</remarks>
    public ReadOnlySpan<byte> WrittenSpan => _buffer.AsSpan(0, _length);

    /// <summary>Копия записанных байт.</summary>
    /// <returns>Новый массив ровно по длине записи.</returns>
    public byte[] ToArray() => WrittenSpan.ToArray();

    /// <summary>Сбрасывает длину записи (буфер остаётся выделенным).</summary>
    public void Clear() => _length = 0;

    /// <summary>Пишет один байт.</summary>
    /// <param name="value">Байт.</param>
    /// <exception cref="StatePacketOverflowException">Пакет переполнен.</exception>
    public void WriteByte(byte value)
    {
        Ensure(1);
        _buffer[_length++] = value;
    }

    /// <summary>Пишет последовательность байт без префикса длины.</summary>
    /// <param name="value">Байты.</param>
    /// <exception cref="StatePacketOverflowException">Пакет переполнен.</exception>
    public void WriteBytes(ReadOnlySpan<byte> value)
    {
        Ensure(value.Length);
        value.CopyTo(_buffer.AsSpan(_length));
        _length += value.Length;
    }

    /// <summary>Пишет беззнаковое 32-битное число как VLQ (без клампа).</summary>
    /// <param name="value">Значение.</param>
    /// <exception cref="StatePacketOverflowException">Пакет переполнен.</exception>
    public void WriteVarUInt(uint value) => WriteVLQ(value);

    /// <summary>Пишет знаковое 32-битное число как VLQ зигзагом (ZigZag, без клампа).</summary>
    /// <param name="value">Значение.</param>
    /// <exception cref="StatePacketOverflowException">Пакет переполнен.</exception>
    public void WriteVarInt(int value) => WriteVLQ(unchecked((uint)((value << 1) ^ (value >> 31))));

    /// <summary>Пишет 64-битное число как VLQ: старшая 7-битная группа первой, MSB-first.</summary>
    /// <param name="value">Значение.</param>
    /// <exception cref="StatePacketOverflowException">Пакет переполнен.</exception>
    public void WriteVLQ(ulong value)
    {
        int groups = 1;
        for (ulong probe = value >> 7; probe != 0; probe >>= 7)
        {
            groups++;
        }

        Ensure(groups);
        for (int shift = (groups - 1) * 7; shift > 0; shift -= 7)
        {
            _buffer[_length++] = (byte)(((value >> shift) & 0x7FUL) | 0x80UL);
        }

        _buffer[_length++] = (byte)(value & 0x7FUL);
    }

    /// <summary>Пишет поле <c>Size</c>: <see cref="StateFormat.NPos"/> кодируется как 0, иначе значение + 1.</summary>
    /// <param name="size">Размер.</param>
    /// <exception cref="StatePacketOverflowException">Пакет переполнен.</exception>
    public void WriteSize(uint size)
        => WriteVLQ(size == StateFormat.NPos ? 0UL : (ulong)size + 1UL);

    /// <summary>Пишет знаковый байт.</summary>
    /// <param name="value">Значение.</param>
    public void WriteInt8(sbyte value) => WriteByte(unchecked((byte)value));

    /// <summary>Пишет беззнаковый байт.</summary>
    /// <param name="value">Значение.</param>
    public void WriteUInt8(byte value) => WriteByte(value);

    /// <summary>Пишет int16 little-endian.</summary>
    /// <param name="value">Значение.</param>
    public void WriteInt16(short value)
    {
        Ensure(2);
        BinaryPrimitives.WriteInt16LittleEndian(_buffer.AsSpan(_length), value);
        _length += 2;
    }

    /// <summary>Пишет uint16 little-endian.</summary>
    /// <param name="value">Значение.</param>
    public void WriteUInt16(ushort value)
    {
        Ensure(2);
        BinaryPrimitives.WriteUInt16LittleEndian(_buffer.AsSpan(_length), value);
        _length += 2;
    }

    /// <summary>Пишет int32 little-endian.</summary>
    /// <param name="value">Значение.</param>
    public void WriteInt32(int value)
    {
        Ensure(4);
        BinaryPrimitives.WriteInt32LittleEndian(_buffer.AsSpan(_length), value);
        _length += 4;
    }

    /// <summary>Пишет uint32 little-endian (используется и для digest).</summary>
    /// <param name="value">Значение.</param>
    public void WriteUInt32(uint value)
    {
        Ensure(4);
        BinaryPrimitives.WriteUInt32LittleEndian(_buffer.AsSpan(_length), value);
        _length += 4;
    }

    /// <summary>Пишет float32 IEEE-754 little-endian.</summary>
    /// <param name="value">Значение.</param>
    public void WriteFloat32(float value) => WriteInt32(BitConverter.SingleToInt32Bits(value));

    /// <summary>Пишет double IEEE-754 little-endian.</summary>
    /// <param name="value">Значение.</param>
    public void WriteDouble(double value)
    {
        Ensure(8);
        BinaryPrimitives.WriteInt64LittleEndian(_buffer.AsSpan(_length), BitConverter.DoubleToInt64Bits(value));
        _length += 8;
    }

    /// <summary>Пишет <see langword="bool"/> одним байтом (0/1).</summary>
    /// <param name="value">Значение.</param>
    public void WriteBool(bool value) => WriteByte(value ? (byte)1 : (byte)0);

    /// <summary>Пишет строку: длина в байтах (VLQ) + строгий UTF-8.</summary>
    /// <param name="value">Строка; <see langword="null"/> кодируется как пустая.</param>
    /// <exception cref="ArgumentException">Строка не кодируется в UTF-8 (непарный суррогат).</exception>
    /// <exception cref="StatePacketOverflowException">Пакет переполнен.</exception>
    public void WriteString(string? value)
    {
        string text = value ?? string.Empty;
        byte[] bytes;
        try
        {
            bytes = StateFormat.StrictUtf8.GetBytes(text);
        }
        catch (EncoderFallbackException ex)
        {
            throw new ArgumentException("Строка не кодируется в UTF-8 (непарный суррогат).", nameof(value), ex);
        }

        WriteVLQ((ulong)bytes.Length);
        WriteBytes(bytes);
    }

    /// <summary>Гарантирует место под ещё <paramref name="extra"/> байт.</summary>
    /// <param name="extra">Сколько байт будет записано.</param>
    /// <exception cref="StatePacketOverflowException">Запись вышла бы за <see cref="MaxBytes"/>.</exception>
    private void Ensure(int extra)
    {
        int required = _length + extra;
        if (required > MaxBytes)
        {
            throw new StatePacketOverflowException(MaxBytes, required);
        }

        if (required <= _buffer.Length)
        {
            return;
        }

        Array.Resize(ref _buffer, Math.Min(MaxBytes, Math.Max(_buffer.Length * 2, required)));
    }
}
