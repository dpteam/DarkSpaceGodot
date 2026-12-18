using System;

namespace DarkSpace.Core.Replication;

/// <summary>
/// Поле <c>Float32</c>: IEEE-754 одинарной точности, 4 байта little-endian, без клампа.
/// </summary>
/// <remarks>
/// Сравнение «изменилось ли» идёт по битам, а не по <c>==</c>: иначе <c>NaN</c> всегда считался бы
/// изменением, а <c>+0</c> и <c>-0</c> — одним значением.
/// </remarks>
public sealed class Float32Field : StateField
{
    private float _value;

    /// <summary>Создаёт поле.</summary>
    /// <param name="name">Имя поля.</param>
    public Float32Field(string name)
        : base(name)
    {
    }

    /// <summary>Текущее значение.</summary>
    public float Value => _value;

    /// <summary>Устанавливает значение без клампа.</summary>
    /// <param name="value">Новое значение.</param>
    public void Set(float value)
    {
        if (BitConverter.SingleToInt32Bits(value) == BitConverter.SingleToInt32Bits(_value))
        {
            return;
        }

        _value = value;
        MarkChanged();
    }

    /// <inheritdoc />
    protected override string SchemaTag => "f32";

    /// <inheritdoc />
    internal override void WriteValue(StateWriter writer) => writer.WriteFloat32(_value);

    /// <inheritdoc />
    internal override void ReadValue(ref StateReader reader) => _value = reader.ReadFloat32();

    /// <inheritdoc />
    internal override void CopyValueFrom(StateField source) => _value = ((Float32Field)source)._value;

    /// <inheritdoc />
    internal override void ResetValue()
    {
        _value = 0f;
        ClearDirty();
    }
}

/// <summary>
/// Поле <c>Double</c>: IEEE-754 двойной точности, 8 байт little-endian, без клампа.
/// </summary>
public sealed class DoubleField : StateField
{
    private double _value;

    /// <summary>Создаёт поле.</summary>
    /// <param name="name">Имя поля.</param>
    public DoubleField(string name)
        : base(name)
    {
    }

    /// <summary>Текущее значение.</summary>
    public double Value => _value;

    /// <summary>Устанавливает значение без клампа.</summary>
    /// <param name="value">Новое значение.</param>
    public void Set(double value)
    {
        if (BitConverter.DoubleToInt64Bits(value) == BitConverter.DoubleToInt64Bits(_value))
        {
            return;
        }

        _value = value;
        MarkChanged();
    }

    /// <inheritdoc />
    protected override string SchemaTag => "f64";

    /// <inheritdoc />
    internal override void WriteValue(StateWriter writer) => writer.WriteDouble(_value);

    /// <inheritdoc />
    internal override void ReadValue(ref StateReader reader) => _value = reader.ReadDouble();

    /// <inheritdoc />
    internal override void CopyValueFrom(StateField source) => _value = ((DoubleField)source)._value;

    /// <inheritdoc />
    internal override void ResetValue()
    {
        _value = 0.0;
        ClearDirty();
    }
}

/// <summary>
/// Поле <c>Normalized8</c>: значение 0..1 упаковывается в байт (0..255).
/// </summary>
public sealed class Normalized8Field : StateField
{
    /// <summary>Максимальное квантованное значение (255).</summary>
    public const int RawMaxValue = 255;

    private byte _raw;

    /// <summary>Создаёт поле.</summary>
    /// <param name="name">Имя поля.</param>
    public Normalized8Field(string name)
        : base(name)
    {
    }

    /// <summary>Текущее значение в долях единицы (сырое / 255).</summary>
    public float Value => _raw / (float)RawMaxValue;

    /// <summary>Сырое квантованное значение 0..255.</summary>
    public byte RawValue => _raw;

    /// <summary>Устанавливает значение с клампом 0..1 и округлением к ближайшему байту.</summary>
    /// <param name="value">Новое значение (зажимается в 0..1; <c>NaN</c> → 0).</param>
    public void Set(float value)
    {
        float finite = float.IsNaN(value) ? 0f : value;
        byte raw = (byte)Math.Clamp(
            (int)Math.Round(Math.Clamp(finite, 0f, 1f) * RawMaxValue, MidpointRounding.AwayFromZero),
            0,
            RawMaxValue);
        if (raw == _raw)
        {
            return;
        }

        _raw = raw;
        MarkChanged();
    }

    /// <inheritdoc />
    protected override string SchemaTag => "n8";

    /// <inheritdoc />
    internal override void WriteValue(StateWriter writer) => writer.WriteUInt8(_raw);

    /// <inheritdoc />
    internal override void ReadValue(ref StateReader reader) => _raw = reader.ReadUInt8();

    /// <inheritdoc />
    internal override void CopyValueFrom(StateField source) => _raw = ((Normalized8Field)source)._raw;

    /// <inheritdoc />
    internal override void ResetValue()
    {
        _raw = 0;
        ClearDirty();
    }
}

/// <summary>
/// Поле <c>Normalized16</c>: значение 0..1 упаковывается в uint16 (0..65535).
/// </summary>
public sealed class Normalized16Field : StateField
{
    /// <summary>Максимальное квантованное значение (65535).</summary>
    public const int RawMaxValue = 65535;

    private ushort _raw;

    /// <summary>Создаёт поле.</summary>
    /// <param name="name">Имя поля.</param>
    public Normalized16Field(string name)
        : base(name)
    {
    }

    /// <summary>Текущее значение в долях единицы (сырое / 65535).</summary>
    public float Value => _raw / (float)RawMaxValue;

    /// <summary>Сырое квантованное значение 0..65535.</summary>
    public ushort RawValue => _raw;

    /// <summary>Устанавливает значение с клампом 0..1 и округлением к ближайшему uint16.</summary>
    /// <param name="value">Новое значение (зажимается в 0..1; <c>NaN</c> → 0).</param>
    public void Set(float value)
    {
        float finite = float.IsNaN(value) ? 0f : value;
        ushort raw = (ushort)Math.Clamp(
            (int)Math.Round(Math.Clamp(finite, 0f, 1f) * RawMaxValue, MidpointRounding.AwayFromZero),
            0,
            RawMaxValue);
        if (raw == _raw)
        {
            return;
        }

        _raw = raw;
        MarkChanged();
    }

    /// <inheritdoc />
    protected override string SchemaTag => "n16";

    /// <inheritdoc />
    internal override void WriteValue(StateWriter writer) => writer.WriteUInt16(_raw);

    /// <inheritdoc />
    internal override void ReadValue(ref StateReader reader) => _raw = reader.ReadUInt16();

    /// <inheritdoc />
    internal override void CopyValueFrom(StateField source) => _raw = ((Normalized16Field)source)._raw;

    /// <inheritdoc />
    internal override void ResetValue()
    {
        _raw = 0;
        ClearDirty();
    }
}

/// <summary>
/// Поле <c>Fixed8</c>: 8 дробных бит (база 256), хранится как int16.
/// </summary>
/// <remarks>
/// Диапазон значений — <c>[−128; 127.99609375]</c> (границы int16/256), кламп по диапазону типа,
/// округление — <see cref="MidpointRounding.AwayFromZero"/> (детерминированно и без банковского
/// округления платформы).
/// </remarks>
public sealed class Fixed8Field : StateField
{
    /// <summary>Количество дробных бит.</summary>
    public const int FractionalBits = 8;

    /// <summary>База fixed-point (2^8 = 256).</summary>
    public const double Base = 256.0;

    /// <summary>Минимальное представимое значение (−128).</summary>
    public const double MinValue = -128.0;

    /// <summary>Максимальное представимое значение (32767/256).</summary>
    public const double MaxValue = 127.99609375;

    private const int RawMinValue = -32768;
    private const int RawMaxValue = 32767;

    private short _raw;

    /// <summary>Создаёт поле.</summary>
    /// <param name="name">Имя поля.</param>
    public Fixed8Field(string name)
        : base(name)
    {
    }

    /// <summary>Текущее значение (сырое / 256).</summary>
    public double Value => _raw / Base;

    /// <summary>Сырое значение int16.</summary>
    public short RawValue => _raw;

    /// <summary>Устанавливает значение с клампом в диапазон типа и округлением «от нуля».</summary>
    /// <param name="value">Новое значение (зажимается; <c>NaN</c> → 0).</param>
    public void Set(double value)
    {
        double finite = double.IsNaN(value) ? 0.0 : value;
        double clamped = Math.Clamp(finite, MinValue, MaxValue);
        int scaled = (int)Math.Round(clamped * Base, MidpointRounding.AwayFromZero);
        short raw = (short)Math.Clamp(scaled, RawMinValue, RawMaxValue);
        if (raw == _raw)
        {
            return;
        }

        _raw = raw;
        MarkChanged();
    }

    /// <inheritdoc />
    protected override string SchemaTag => "fix8";

    /// <inheritdoc />
    protected override bool HasSchemaBase => true;

    /// <inheritdoc />
    protected override ulong SchemaBaseBits => BitConverter.DoubleToUInt64Bits(Base);

    /// <inheritdoc />
    internal override void WriteValue(StateWriter writer) => writer.WriteInt16(_raw);

    /// <inheritdoc />
    internal override void ReadValue(ref StateReader reader) => _raw = reader.ReadInt16();

    /// <inheritdoc />
    internal override void CopyValueFrom(StateField source) => _raw = ((Fixed8Field)source)._raw;

    /// <inheritdoc />
    internal override void ResetValue()
    {
        _raw = 0;
        ClearDirty();
    }
}

/// <summary>
/// Поле <c>Fixed16</c>: 16 дробных бит (база 65536), хранится как int32.
/// </summary>
/// <remarks>
/// Диапазон значений — <c>[−32768; 32767.9999847…]</c> (границы int32/65536).
/// </remarks>
public sealed class Fixed16Field : StateField
{
    /// <summary>Количество дробных бит.</summary>
    public const int FractionalBits = 16;

    /// <summary>База fixed-point (2^16 = 65536).</summary>
    public const double Base = 65536.0;

    /// <summary>Минимальное представимое значение (−32768).</summary>
    public const double MinValue = -32768.0;

    /// <summary>Максимальное представимое значение (int.MaxValue/65536).</summary>
    public const double MaxValue = 32767.999984741211;

    private int _raw;

    /// <summary>Создаёт поле.</summary>
    /// <param name="name">Имя поля.</param>
    public Fixed16Field(string name)
        : base(name)
    {
    }

    /// <summary>Текущее значение (сырое / 65536).</summary>
    public double Value => _raw / Base;

    /// <summary>Сырое значение int32.</summary>
    public int RawValue => _raw;

    /// <summary>Устанавливает значение с клампом в диапазон типа и округлением «от нуля».</summary>
    /// <param name="value">Новое значение (зажимается; <c>NaN</c> → 0).</param>
    public void Set(double value)
    {
        double finite = double.IsNaN(value) ? 0.0 : value;
        double clamped = Math.Clamp(finite, MinValue, MaxValue);
        int raw = (int)Math.Round(clamped * Base, MidpointRounding.AwayFromZero);
        if (raw == _raw)
        {
            return;
        }

        _raw = raw;
        MarkChanged();
    }

    /// <inheritdoc />
    protected override string SchemaTag => "fix16";

    /// <inheritdoc />
    protected override bool HasSchemaBase => true;

    /// <inheritdoc />
    protected override ulong SchemaBaseBits => BitConverter.DoubleToUInt64Bits(Base);

    /// <inheritdoc />
    internal override void WriteValue(StateWriter writer) => writer.WriteInt32(_raw);

    /// <inheritdoc />
    internal override void ReadValue(ref StateReader reader) => _raw = reader.ReadInt32();

    /// <inheritdoc />
    internal override void CopyValueFrom(StateField source) => _raw = ((Fixed16Field)source)._raw;

    /// <inheritdoc />
    internal override void ResetValue()
    {
        _raw = 0;
        ClearDirty();
    }
}

/// <summary>
/// Поле <c>VarFixed</c>: fixed-point с произвольной базой, ZigZag-VLQ, без клампа.
/// </summary>
/// <remarks>
/// Клампа по диапазону нет: значение насыщается только на границах int32 (переполнение
/// fixed-point недопустимо, поэтому лучше «упереться», чем молча завернуться).
/// База входит в digest схемы: сторона с другой базой получит исключение, а не мусор.
/// </remarks>
public sealed class VarFixedField : StateField
{
    /// <summary>База по умолчанию (2^8 = 256, те же 8 дробных бит, что у <c>Fixed8</c>).</summary>
    public const double DefaultBase = 256.0;

    private readonly double _base;
    private int _raw;

    /// <summary>Создаёт поле с базой.</summary>
    /// <param name="name">Имя поля.</param>
    /// <param name="baseValue">Положительная конечная база (по умолчанию 256).</param>
    /// <exception cref="ArgumentOutOfRangeException">База не положительная или не конечная.</exception>
    public VarFixedField(string name, double baseValue = DefaultBase)
        : base(name)
    {
        if (!double.IsFinite(baseValue) || baseValue <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(baseValue), baseValue, "База fixed-point должна быть положительной и конечной.");
        }

        _base = baseValue;
    }

    /// <summary>База fixed-point.</summary>
    public double Base => _base;

    /// <summary>Текущее значение (сырое / база).</summary>
    public double Value => _raw / _base;

    /// <summary>Сырое значение int32.</summary>
    public int RawValue => _raw;

    /// <summary>Устанавливает значение без клампа по диапазону (насыщение только на границах int32).</summary>
    /// <param name="value">Новое значение (<c>NaN</c> → 0).</param>
    public void Set(double value)
    {
        double finite = double.IsNaN(value) ? 0.0 : value;
        double scaled = finite * _base;
        int raw;
        if (scaled >= int.MaxValue)
        {
            raw = int.MaxValue;
        }
        else if (scaled <= int.MinValue)
        {
            raw = int.MinValue;
        }
        else
        {
            raw = (int)Math.Round(scaled, MidpointRounding.AwayFromZero);
        }

        if (raw == _raw)
        {
            return;
        }

        _raw = raw;
        MarkChanged();
    }

    /// <inheritdoc />
    protected override string SchemaTag => "varfix";

    /// <inheritdoc />
    protected override bool HasSchemaBase => true;

    /// <inheritdoc />
    protected override ulong SchemaBaseBits => BitConverter.DoubleToUInt64Bits(_base);

    /// <inheritdoc />
    internal override void WriteValue(StateWriter writer) => writer.WriteVarInt(_raw);

    /// <inheritdoc />
    internal override void ReadValue(ref StateReader reader) => _raw = reader.ReadVarInt();

    /// <inheritdoc />
    internal override void CopyValueFrom(StateField source) => _raw = ((VarFixedField)source)._raw;

    /// <inheritdoc />
    internal override void ResetValue()
    {
        _raw = 0;
        ClearDirty();
    }
}

/// <summary>
/// Поле <c>Bool</c>: один байт (0/1).
/// </summary>
public sealed class BoolField : StateField
{
    private bool _value;

    /// <summary>Создаёт поле.</summary>
    /// <param name="name">Имя поля.</param>
    public BoolField(string name)
        : base(name)
    {
    }

    /// <summary>Текущее значение.</summary>
    public bool Value => _value;

    /// <summary>Устанавливает значение.</summary>
    /// <param name="value">Новое значение.</param>
    public void Set(bool value)
    {
        if (value == _value)
        {
            return;
        }

        _value = value;
        MarkChanged();
    }

    /// <inheritdoc />
    protected override string SchemaTag => "bool";

    /// <inheritdoc />
    internal override void WriteValue(StateWriter writer) => writer.WriteBool(_value);

    /// <inheritdoc />
    internal override void ReadValue(ref StateReader reader) => _value = reader.ReadBool();

    /// <inheritdoc />
    internal override void CopyValueFrom(StateField source) => _value = ((BoolField)source)._value;

    /// <inheritdoc />
    internal override void ResetValue()
    {
        _value = false;
        ClearDirty();
    }
}

/// <summary>
/// Поле <c>Enum&lt;T&gt;</c>: значение перечисления кодируется как ZigZag-VLQ (до 32 бит).
/// </summary>
/// <typeparam name="TEnum">Тип перечисления с базовым типом до 32 бит включительно.</typeparam>
/// <exception cref="NotSupportedException">Базовый тип перечисления шире 32 бит (long/ulong/uint).</exception>
public sealed class EnumField<TEnum> : StateField
    where TEnum : struct, Enum
{
    private TEnum _value;

    /// <summary>Создаёт поле перечисления.</summary>
    /// <param name="name">Имя поля.</param>
    /// <exception cref="NotSupportedException">Базовый тип перечисления шире 32 бит.</exception>
    public EnumField(string name)
        : base(name)
    {
        Type underlying = Enum.GetUnderlyingType(typeof(TEnum));
        if (underlying != typeof(sbyte) && underlying != typeof(byte)
            && underlying != typeof(short) && underlying != typeof(ushort)
            && underlying != typeof(int))
        {
            throw new NotSupportedException(
                $"Перечисление {typeof(TEnum).Name} имеет базовый тип {underlying.Name}: поддерживаются типы до 32 бит (int и уже).");
        }
    }

    /// <summary>Текущее значение.</summary>
    public TEnum Value => _value;

    /// <summary>Устанавливает значение.</summary>
    /// <param name="value">Новое значение.</param>
    public void Set(TEnum value)
    {
        if (Convert.ToInt32(value).Equals(Convert.ToInt32(_value)))
        {
            return;
        }

        _value = value;
        MarkChanged();
    }

    /// <inheritdoc />
    protected override string SchemaTag => "enum";

    /// <inheritdoc />
    protected override string SchemaExtra => typeof(TEnum).FullName ?? typeof(TEnum).Name;

    /// <inheritdoc />
    internal override void WriteValue(StateWriter writer) => writer.WriteVarInt(Convert.ToInt32(_value));

    /// <inheritdoc />
    internal override void ReadValue(ref StateReader reader)
        => _value = (TEnum)Enum.ToObject(typeof(TEnum), reader.ReadVarInt());

    /// <inheritdoc />
    internal override void CopyValueFrom(StateField source) => _value = ((EnumField<TEnum>)source)._value;

    /// <inheritdoc />
    internal override void ResetValue()
    {
        _value = default;
        ClearDirty();
    }
}
