using System;

namespace DarkSpace.Core.Replication;

/// <summary>
/// Поле <c>Int8</c>: знаковый байт, кламп −128..127 (как в прототипе DarkSpaceCpp).
/// </summary>
public sealed class Int8Field : StateField
{
    /// <summary>Минимальное значение поля.</summary>
    public const int MinValue = -128;

    /// <summary>Максимальное значение поля.</summary>
    public const int MaxValue = 127;

    private sbyte _value;

    /// <summary>Создаёт поле.</summary>
    /// <param name="name">Имя поля.</param>
    public Int8Field(string name)
        : base(name)
    {
    }

    /// <summary>Текущее значение.</summary>
    public sbyte Value => _value;

    /// <summary>Устанавливает значение с клампом −128..127; dirty — только при реальном изменении.</summary>
    /// <param name="value">Новое значение (может выходить за диапазон — будет зажато).</param>
    public void Set(int value)
    {
        sbyte clamped = (sbyte)Math.Clamp(value, MinValue, MaxValue);
        if (clamped == _value)
        {
            return;
        }

        _value = clamped;
        MarkChanged();
    }

    /// <inheritdoc />
    protected override string SchemaTag => "i8";

    /// <inheritdoc />
    internal override void WriteValue(StateWriter writer) => writer.WriteInt8(_value);

    /// <inheritdoc />
    internal override void ReadValue(ref StateReader reader) => _value = reader.ReadInt8();

    /// <inheritdoc />
    internal override void CopyValueFrom(StateField source) => _value = ((Int8Field)source)._value;

    /// <inheritdoc />
    internal override void ResetValue()
    {
        _value = 0;
        ClearDirty();
    }
}

/// <summary>
/// Поле <c>Int16</c>: знаковое 16-битное, кламп −32768..32767.
/// </summary>
public sealed class Int16Field : StateField
{
    /// <summary>Минимальное значение поля.</summary>
    public const int MinValue = -32768;

    /// <summary>Максимальное значение поля.</summary>
    public const int MaxValue = 32767;

    private short _value;

    /// <summary>Создаёт поле.</summary>
    /// <param name="name">Имя поля.</param>
    public Int16Field(string name)
        : base(name)
    {
    }

    /// <summary>Текущее значение.</summary>
    public short Value => _value;

    /// <summary>Устанавливает значение с клампом −32768..32767.</summary>
    /// <param name="value">Новое значение (может выходить за диапазон — будет зажато).</param>
    public void Set(int value)
    {
        short clamped = (short)Math.Clamp(value, MinValue, MaxValue);
        if (clamped == _value)
        {
            return;
        }

        _value = clamped;
        MarkChanged();
    }

    /// <inheritdoc />
    protected override string SchemaTag => "i16";

    /// <inheritdoc />
    internal override void WriteValue(StateWriter writer) => writer.WriteInt16(_value);

    /// <inheritdoc />
    internal override void ReadValue(ref StateReader reader) => _value = reader.ReadInt16();

    /// <inheritdoc />
    internal override void CopyValueFrom(StateField source) => _value = ((Int16Field)source)._value;

    /// <inheritdoc />
    internal override void ResetValue()
    {
        _value = 0;
        ClearDirty();
    }
}

/// <summary>
/// Поле <c>VarInt</c>: знаковое 32-битное, ZigZag-VLQ, без клампа.
/// </summary>
public sealed class VarIntField : StateField
{
    private int _value;

    /// <summary>Создаёт поле.</summary>
    /// <param name="name">Имя поля.</param>
    public VarIntField(string name)
        : base(name)
    {
    }

    /// <summary>Текущее значение.</summary>
    public int Value => _value;

    /// <summary>Устанавливает значение без клампа.</summary>
    /// <param name="value">Новое значение.</param>
    public void Set(int value)
    {
        if (value == _value)
        {
            return;
        }

        _value = value;
        MarkChanged();
    }

    /// <inheritdoc />
    protected override string SchemaTag => "vari";

    /// <inheritdoc />
    internal override void WriteValue(StateWriter writer) => writer.WriteVarInt(_value);

    /// <inheritdoc />
    internal override void ReadValue(ref StateReader reader) => _value = reader.ReadVarInt();

    /// <inheritdoc />
    internal override void CopyValueFrom(StateField source) => _value = ((VarIntField)source)._value;

    /// <inheritdoc />
    internal override void ResetValue()
    {
        _value = 0;
        ClearDirty();
    }
}

/// <summary>
/// Поле <c>UInt8</c>: беззнаковый байт, кламп 0..255.
/// </summary>
public sealed class UInt8Field : StateField
{
    /// <summary>Минимальное значение поля.</summary>
    public const int MinValue = 0;

    /// <summary>Максимальное значение поля.</summary>
    public const int MaxValue = 255;

    private byte _value;

    /// <summary>Создаёт поле.</summary>
    /// <param name="name">Имя поля.</param>
    public UInt8Field(string name)
        : base(name)
    {
    }

    /// <summary>Текущее значение.</summary>
    public byte Value => _value;

    /// <summary>Устанавливает значение с клампом 0..255.</summary>
    /// <param name="value">Новое значение (может выходить за диапазон — будет зажато).</param>
    public void Set(int value)
    {
        byte clamped = (byte)Math.Clamp(value, MinValue, MaxValue);
        if (clamped == _value)
        {
            return;
        }

        _value = clamped;
        MarkChanged();
    }

    /// <inheritdoc />
    protected override string SchemaTag => "u8";

    /// <inheritdoc />
    internal override void WriteValue(StateWriter writer) => writer.WriteUInt8(_value);

    /// <inheritdoc />
    internal override void ReadValue(ref StateReader reader) => _value = reader.ReadUInt8();

    /// <inheritdoc />
    internal override void CopyValueFrom(StateField source) => _value = ((UInt8Field)source)._value;

    /// <inheritdoc />
    internal override void ResetValue()
    {
        _value = 0;
        ClearDirty();
    }
}

/// <summary>
/// Поле <c>UInt16</c>: беззнаковое 16-битное, кламп 0..65535.
/// </summary>
public sealed class UInt16Field : StateField
{
    /// <summary>Минимальное значение поля.</summary>
    public const int MinValue = 0;

    /// <summary>Максимальное значение поля.</summary>
    public const int MaxValue = 65535;

    private ushort _value;

    /// <summary>Создаёт поле.</summary>
    /// <param name="name">Имя поля.</param>
    public UInt16Field(string name)
        : base(name)
    {
    }

    /// <summary>Текущее значение.</summary>
    public ushort Value => _value;

    /// <summary>Устанавливает значение с клампом 0..65535.</summary>
    /// <param name="value">Новое значение (может выходить за диапазон — будет зажато).</param>
    public void Set(int value)
    {
        ushort clamped = (ushort)Math.Clamp(value, MinValue, MaxValue);
        if (clamped == _value)
        {
            return;
        }

        _value = clamped;
        MarkChanged();
    }

    /// <inheritdoc />
    protected override string SchemaTag => "u16";

    /// <inheritdoc />
    internal override void WriteValue(StateWriter writer) => writer.WriteUInt16(_value);

    /// <inheritdoc />
    internal override void ReadValue(ref StateReader reader) => _value = reader.ReadUInt16();

    /// <inheritdoc />
    internal override void CopyValueFrom(StateField source) => _value = ((UInt16Field)source)._value;

    /// <inheritdoc />
    internal override void ResetValue()
    {
        _value = 0;
        ClearDirty();
    }
}

/// <summary>
/// Поле <c>VarUInt</c>: беззнаковое 32-битное, VLQ, без клампа.
/// </summary>
public sealed class VarUIntField : StateField
{
    private uint _value;

    /// <summary>Создаёт поле.</summary>
    /// <param name="name">Имя поля.</param>
    public VarUIntField(string name)
        : base(name)
    {
    }

    /// <summary>Текущее значение.</summary>
    public uint Value => _value;

    /// <summary>Устанавливает значение без клампа.</summary>
    /// <param name="value">Новое значение.</param>
    public void Set(uint value)
    {
        if (value == _value)
        {
            return;
        }

        _value = value;
        MarkChanged();
    }

    /// <inheritdoc />
    protected override string SchemaTag => "varu";

    /// <inheritdoc />
    internal override void WriteValue(StateWriter writer) => writer.WriteVarUInt(_value);

    /// <inheritdoc />
    internal override void ReadValue(ref StateReader reader) => _value = reader.ReadVarUInt();

    /// <inheritdoc />
    internal override void CopyValueFrom(StateField source) => _value = ((VarUIntField)source)._value;

    /// <inheritdoc />
    internal override void ResetValue()
    {
        _value = 0;
        ClearDirty();
    }
}

/// <summary>
/// Поле <c>Size</c>: размер с сентинелом <see cref="StateFormat.NPos"/>.
/// </summary>
/// <remarks>
/// <see cref="StateFormat.NPos"/> кодируется как 0 (самый частый случай «нет значения»),
/// любое реальное значение — как значение + 1. Так ноль байт уходит на «пусто», а не на «ноль».
/// </remarks>
public sealed class SizeField : StateField
{
    private uint _value;

    /// <summary>Создаёт поле размера со значением «нет размера».</summary>
    /// <param name="name">Имя поля.</param>
    public SizeField(string name)
        : base(name)
    {
        _value = StateFormat.NPos;
    }

    /// <summary>Текущее значение; <see cref="StateFormat.NPos"/> — «нет размера».</summary>
    public uint Value => _value;

    /// <summary>Есть ли реальный размер (не <see cref="StateFormat.NPos"/>).</summary>
    public bool HasValue => _value != StateFormat.NPos;

    /// <summary>Устанавливает размер без клампа (допустим любой uint, включая <see cref="StateFormat.NPos"/>).</summary>
    /// <param name="value">Новое значение.</param>
    public void Set(uint value)
    {
        if (value == _value)
        {
            return;
        }

        _value = value;
        MarkChanged();
    }

    /// <summary>Сбрасывает размер в «нет размера».</summary>
    public void Clear() => Set(StateFormat.NPos);

    /// <inheritdoc />
    protected override string SchemaTag => "size";

    /// <inheritdoc />
    internal override void WriteValue(StateWriter writer) => writer.WriteSize(_value);

    /// <inheritdoc />
    internal override void ReadValue(ref StateReader reader) => _value = reader.ReadSize();

    /// <inheritdoc />
    internal override void CopyValueFrom(StateField source) => _value = ((SizeField)source)._value;

    /// <inheritdoc />
    internal override void ResetValue()
    {
        _value = StateFormat.NPos;
        ClearDirty();
    }
}
