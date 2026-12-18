using System;
using System.Buffers.Binary;
using System.IO;
using System.Text;

namespace DarkSpace.Core.Replication;

/// <summary>
/// Читающий бинарный кодек состояний: парная сторона <see cref="StateWriter"/>.
/// </summary>
/// <remarks>
/// <para>
/// Это <c>ref struct</c> поверх <see cref="ReadOnlySpan{T}"/>: читает прямо из принятого пакета
/// без копирования и без аллокаций. Любое чтение за границей буфера — <see cref="InvalidDataException"/>,
/// а не тихий ноль: повреждённый пакет не должен «применяться наполовину».
/// </para>
/// </remarks>
public ref struct StateReader
{
    private readonly ReadOnlySpan<byte> _buffer;
    private int _position;

    /// <summary>Создаёт читатель над буфером пакета.</summary>
    /// <param name="buffer">Байты пакета.</param>
    public StateReader(ReadOnlySpan<byte> buffer)
    {
        _buffer = buffer;
        _position = 0;
    }

    /// <summary>Создаёт читатель над массивом пакета.</summary>
    /// <param name="buffer">Байты пакета.</param>
    public StateReader(byte[] buffer)
        : this(buffer.AsSpan())
    {
    }

    /// <summary>Текущая позиция чтения.</summary>
    public int Position => _position;

    /// <summary>Сколько байт осталось.</summary>
    public int Remaining => _buffer.Length - _position;

    /// <summary>Достигнут ли конец пакета.</summary>
    public bool End => _position >= _buffer.Length;

    /// <summary>Читает один байт.</summary>
    /// <returns>Байт.</returns>
    /// <exception cref="InvalidDataException">Пакет закончился.</exception>
    public byte ReadByte()
    {
        if (_position >= _buffer.Length)
        {
            throw new InvalidDataException("Неожиданный конец пакета состояния.");
        }

        return _buffer[_position++];
    }

    /// <summary>Читает <paramref name="count"/> байт без префикса длины.</summary>
    /// <param name="count">Количество байт.</param>
    /// <returns>Срез буфера (валиден, пока жив исходный пакет).</returns>
    /// <exception cref="InvalidDataException">В пакете меньше байт, чем запрошено.</exception>
    public ReadOnlySpan<byte> ReadBytes(int count)
    {
        if (count < 0)
        {
            throw new InvalidDataException($"Отрицательная длина блока: {count}.");
        }

        if (count > Remaining)
        {
            throw new InvalidDataException($"Блок в {count} байт не помещается в пакет (осталось {Remaining}).");
        }

        ReadOnlySpan<byte> slice = _buffer.Slice(_position, count);
        _position += count;
        return slice;
    }

    /// <summary>Читает VLQ (старшая 7-битная группа первой, MSB-first).</summary>
    /// <returns>64-битное значение.</returns>
    /// <exception cref="InvalidDataException">VLQ длиннее 10 байт или переполняет 64 бита.</exception>
    public ulong ReadVLQ()
    {
        ulong result = 0;
        for (int index = 0; index < StateFormat.MaxVarULongBytes; index++)
        {
            byte current = ReadByte();
            if (result > (ulong.MaxValue >> 7))
            {
                throw new InvalidDataException("VLQ переполняет 64 бита.");
            }

            result = (result << 7) | (uint)(current & 0x7F);
            if ((current & 0x80) == 0)
            {
                return result;
            }
        }

        throw new InvalidDataException("VLQ длиннее 10 байт.");
    }

    /// <summary>Читает беззнаковое 32-битное число как VLQ.</summary>
    /// <returns>Значение.</returns>
    /// <exception cref="InvalidDataException">Значение не помещается в 32 бита.</exception>
    public uint ReadVarUInt()
    {
        ulong value = ReadVLQ();
        if (value > uint.MaxValue)
        {
            throw new InvalidDataException($"VLQ-значение {value} не помещается в uint.");
        }

        return (uint)value;
    }

    /// <summary>Читает знаковое 32-битное число из ZigZag-VLQ.</summary>
    /// <returns>Значение.</returns>
    /// <exception cref="InvalidDataException">Значение не помещается в 32 бита.</exception>
    public int ReadVarInt()
    {
        uint raw = ReadVarUInt();
        return unchecked((int)(raw >> 1) ^ -(int)(raw & 1));
    }

    /// <summary>Читает поле <c>Size</c>: 0 — это <see cref="StateFormat.NPos"/>, иначе значение − 1.</summary>
    /// <returns>Размер.</returns>
    /// <exception cref="InvalidDataException">Значение не помещается в uint.</exception>
    public uint ReadSize()
    {
        ulong raw = ReadVLQ();
        if (raw == 0)
        {
            return StateFormat.NPos;
        }

        ulong value = raw - 1UL;
        if (value > uint.MaxValue)
        {
            throw new InvalidDataException($"Size-значение {value} не помещается в uint.");
        }

        return (uint)value;
    }

    /// <summary>Читает знаковый байт.</summary>
    /// <returns>Значение.</returns>
    public sbyte ReadInt8() => unchecked((sbyte)ReadByte());

    /// <summary>Читает беззнаковый байт.</summary>
    /// <returns>Значение.</returns>
    public byte ReadUInt8() => ReadByte();

    /// <summary>Читает int16 little-endian.</summary>
    /// <returns>Значение.</returns>
    /// <exception cref="InvalidDataException">Пакет закончился.</exception>
    public short ReadInt16() => BinaryPrimitives.ReadInt16LittleEndian(ReadBytes(2));

    /// <summary>Читает uint16 little-endian.</summary>
    /// <returns>Значение.</returns>
    /// <exception cref="InvalidDataException">Пакет закончился.</exception>
    public ushort ReadUInt16() => BinaryPrimitives.ReadUInt16LittleEndian(ReadBytes(2));

    /// <summary>Читает int32 little-endian.</summary>
    /// <returns>Значение.</returns>
    /// <exception cref="InvalidDataException">Пакет закончился.</exception>
    public int ReadInt32() => BinaryPrimitives.ReadInt32LittleEndian(ReadBytes(4));

    /// <summary>Читает uint32 little-endian (используется и для digest).</summary>
    /// <returns>Значение.</returns>
    /// <exception cref="InvalidDataException">Пакет закончился.</exception>
    public uint ReadUInt32() => BinaryPrimitives.ReadUInt32LittleEndian(ReadBytes(4));

    /// <summary>Читает float32 IEEE-754 little-endian.</summary>
    /// <returns>Значение.</returns>
    /// <exception cref="InvalidDataException">Пакет закончился.</exception>
    public float ReadFloat32() => BitConverter.Int32BitsToSingle(ReadInt32());

    /// <summary>Читает double IEEE-754 little-endian.</summary>
    /// <returns>Значение.</returns>
    /// <exception cref="InvalidDataException">Пакет закончился.</exception>
    public double ReadDouble() => BitConverter.Int64BitsToDouble(BinaryPrimitives.ReadInt64LittleEndian(ReadBytes(8)));

    /// <summary>Читает <see langword="bool"/> из одного байта.</summary>
    /// <returns>Значение.</returns>
    /// <exception cref="InvalidDataException">Байт не 0 и не 1.</exception>
    public bool ReadBool()
    {
        byte value = ReadByte();
        return value switch
        {
            0 => false,
            1 => true,
            _ => throw new InvalidDataException($"Недопустимое значение bool: {value}."),
        };
    }

    /// <summary>Читает строку: длина в байтах (VLQ) + строгий UTF-8.</summary>
    /// <returns>Строка (пустая при нулевой длине).</returns>
    /// <exception cref="InvalidDataException">Длина выходит за пакет или байты не UTF-8.</exception>
    public string ReadString()
    {
        uint length = ReadVarUInt();
        if (length > (uint)Remaining)
        {
            throw new InvalidDataException($"Строка в {length} байт не помещается в пакет (осталось {Remaining}).");
        }

        ReadOnlySpan<byte> bytes = ReadBytes((int)length);
        try
        {
            return StateFormat.StrictUtf8.GetString(bytes);
        }
        catch (DecoderFallbackException ex)
        {
            throw new InvalidDataException("Строка не является корректным UTF-8.", ex);
        }
    }
}
