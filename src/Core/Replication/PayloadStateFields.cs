using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Replication;

/// <summary>
/// Поле <c>Event</c>: счётчик событий с семантикой «сколько раз случилось с последней передачи».
/// </summary>
/// <remarks>
/// <para>
/// Событие — это не значение, а счётчик: <see cref="Trigger()"/> копит occurrences, а в дельта-пакет
/// уходит только прирост с прошлой передачи (<c>occurrences − transmitted</c>). Получатель прибавляет
/// прирост к своему счётчику, поэтому каждый дельта-пакет переносит ровно свои события.
/// </para>
/// <para>
/// <see cref="Pull"/> забирает накопленное и обнуляет счётчик (так игровая логика узнаёт,
/// сколько раз событие случилось), <see cref="Ignore"/> выбрасывает накопленное без обработки.
/// </para>
/// <para>
/// Счётчик не дедуплицирует повторы пакета: доставку без дублей обеспечивает транспорт
/// (шаг/секвенс дельт), это не задача поля.
/// </para>
/// </remarks>
public sealed class EventField : StateField
{
    private uint _occurrences;
    private uint _transmitted;

    /// <summary>Создаёт поле события.</summary>
    /// <param name="name">Имя поля.</param>
    public EventField(string name)
        : base(name)
    {
    }

    /// <summary>Накопленное число occurrences (ещё не забранное через <see cref="Pull"/>).</summary>
    public uint Occurrences => _occurrences;

    /// <summary>Сколько occurrences уже ушло в провод.</summary>
    public uint TransmittedOccurrences => _transmitted;

    /// <summary>Регистрирует одно событие (счётчик насыщается на <see cref="uint.MaxValue"/>).</summary>
    public void Trigger()
    {
        if (_occurrences == uint.MaxValue)
        {
            return;
        }

        _occurrences++;
        MarkChanged();
    }

    /// <summary>Регистрирует несколько событий сразу.</summary>
    /// <param name="count">Сколько occurrences добавить.</param>
    public void Trigger(uint count)
    {
        if (count == 0 || _occurrences == uint.MaxValue)
        {
            return;
        }

        _occurrences = count >= uint.MaxValue - _occurrences ? uint.MaxValue : _occurrences + count;
        MarkChanged();
    }

    /// <summary>Забирает накопленные occurrences и обнуляет счётчик.</summary>
    /// <returns>Сколько событий накопилось с прошлого <see cref="Pull"/>.</returns>
    public uint Pull()
    {
        uint occurrences = _occurrences;
        _occurrences = 0;
        _transmitted = 0;
        ClearDirty();
        return occurrences;
    }

    /// <summary>Выбрасывает накопленные occurrences без обработки.</summary>
    public void Ignore()
    {
        _occurrences = 0;
        _transmitted = 0;
        ClearDirty();
    }

    /// <inheritdoc />
    protected override string SchemaTag => "event";

    /// <inheritdoc />
    internal override void WriteValue(StateWriter writer)
    {
        uint pending = _occurrences - _transmitted;
        writer.WriteVarUInt(pending);
        _transmitted = _occurrences;
    }

    /// <inheritdoc />
    internal override void ReadValue(ref StateReader reader)
    {
        uint received = reader.ReadVarUInt();
        _occurrences = received >= uint.MaxValue - _occurrences ? uint.MaxValue : _occurrences + received;
    }

    /// <inheritdoc />
    internal override void CopyValueFrom(StateField source)
    {
        EventField eventSource = (EventField)source;
        _occurrences = eventSource._occurrences;
        _transmitted = 0;
    }

    /// <inheritdoc />
    internal override void ResetValue()
    {
        _occurrences = 0;
        _transmitted = 0;
        ClearDirty();
    }
}

/// <summary>
/// Поле <c>String</c>: длина в байтах (VLQ) + строгий UTF-8 без BOM.
/// </summary>
/// <remarks>
/// Строка в протоколе допустима, но для горячих состояний (позиции/скорости) она лишняя:
/// это поле для имён, статусов и редких изменений, а не для покадровой синхронизации.
/// </remarks>
public sealed class StringField : StateField
{
    private string _value = string.Empty;

    /// <summary>Создаёт поле.</summary>
    /// <param name="name">Имя поля.</param>
    public StringField(string name)
        : base(name)
    {
    }

    /// <summary>Текущее значение (никогда не <see langword="null"/>; <c>null</c> приводится к пустой строке).</summary>
    public string Value => _value;

    /// <summary>Устанавливает строку.</summary>
    /// <param name="value">Новое значение; <see langword="null"/> → пустая строка.</param>
    public void Set(string? value)
    {
        string text = value ?? string.Empty;
        if (string.Equals(text, _value, StringComparison.Ordinal))
        {
            return;
        }

        _value = text;
        MarkChanged();
    }

    /// <inheritdoc />
    protected override string SchemaTag => "str";

    /// <inheritdoc />
    internal override void WriteValue(StateWriter writer) => writer.WriteString(_value);

    /// <inheritdoc />
    internal override void ReadValue(ref StateReader reader) => _value = reader.ReadString();

    /// <inheritdoc />
    internal override void CopyValueFrom(StateField source) => _value = ((StringField)source)._value;

    /// <inheritdoc />
    internal override void ResetValue()
    {
        _value = string.Empty;
        ClearDirty();
    }
}

/// <summary>
/// Поле <c>Bytes</c>: длина (VLQ) + сырые байты.
/// </summary>
public sealed class BytesField : StateField
{
    private byte[] _value = Array.Empty<byte>();

    /// <summary>Создаёт поле.</summary>
    /// <param name="name">Имя поля.</param>
    public BytesField(string name)
        : base(name)
    {
    }

    /// <summary>Текущее значение (пустой массив, если ничего не задано).</summary>
    public ReadOnlySpan<byte> Value => _value;

    /// <summary>Длина значения в байтах.</summary>
    public int Length => _value.Length;

    /// <summary>Устанавливает байты (копирует входящий буфер).</summary>
    /// <param name="value">Новое значение.</param>
    public void Set(ReadOnlySpan<byte> value)
    {
        if (value.SequenceEqual(_value))
        {
            return;
        }

        _value = value.ToArray();
        MarkChanged();
    }

    /// <summary>Устанавливает байты; <see langword="null"/> — пустое значение.</summary>
    /// <param name="value">Новое значение.</param>
    public void Set(byte[]? value) => Set(value is null ? ReadOnlySpan<byte>.Empty : value.AsSpan());

    /// <inheritdoc />
    protected override string SchemaTag => "bytes";

    /// <inheritdoc />
    internal override void WriteValue(StateWriter writer)
    {
        writer.WriteVarUInt((uint)_value.Length);
        writer.WriteBytes(_value);
    }

    /// <inheritdoc />
    internal override void ReadValue(ref StateReader reader)
    {
        uint length = reader.ReadVarUInt();
        if (length > (uint)reader.Remaining)
        {
            throw new System.IO.InvalidDataException($"Блок байт в {length} байт не помещается в пакет.");
        }

        _value = reader.ReadBytes((int)length).ToArray();
    }

    /// <inheritdoc />
    internal override void CopyValueFrom(StateField source) => _value = ((BytesField)source)._value;

    /// <inheritdoc />
    internal override void ResetValue()
    {
        _value = Array.Empty<byte>();
        ClearDirty();
    }
}

/// <summary>
/// Сериализатор пользовательского значения для поля <c>Data&lt;T&gt;</c>.
/// </summary>
/// <typeparam name="T">Тип значения.</typeparam>
/// <remarks>
/// <see cref="SchemaId"/> обязан меняться при изменении формата: он входит в digest поля,
/// поэтому старая и новая версии протокола не смогут молча прочитать данные друг друга.
/// </remarks>
public interface IStateDataSerializer<T>
{
    /// <summary>Идентификатор формата (версия схемы), участвует в digest.</summary>
    string SchemaId { get; }

    /// <summary>Пишет значение.</summary>
    /// <param name="writer">Писатель пакета.</param>
    /// <param name="value">Значение.</param>
    void Write(StateWriter writer, T value);

    /// <summary>Читает значение.</summary>
    /// <param name="reader">Читатель пакета.</param>
    /// <returns>Прочитанное значение.</returns>
    T Read(ref StateReader reader);
}

/// <summary>
/// Поле <c>Data&lt;T&gt;</c>: произвольное значение с явным сериализатором.
/// </summary>
/// <typeparam name="T">Тип значения.</typeparam>
public sealed class DataField<T> : StateField
{
    private readonly IStateDataSerializer<T> _serializer;
    private T _value;

    /// <summary>Создаёт поле с сериализатором.</summary>
    /// <param name="name">Имя поля.</param>
    /// <param name="serializer">Сериализатор значения.</param>
    /// <exception cref="ArgumentNullException">Сериализатор не задан.</exception>
    /// <exception cref="ArgumentException">Сериализатор без <see cref="IStateDataSerializer{T}.SchemaId"/>.</exception>
    public DataField(string name, IStateDataSerializer<T> serializer)
        : base(name)
    {
        ArgumentNullException.ThrowIfNull(serializer);
        if (string.IsNullOrWhiteSpace(serializer.SchemaId))
        {
            throw new ArgumentException("Сериализатор обязан иметь непустой SchemaId.", nameof(serializer));
        }

        _serializer = serializer;
        _value = default!;
    }

    /// <summary>Текущее значение.</summary>
    public T Value => _value;

    /// <summary>Сериализатор значения.</summary>
    public IStateDataSerializer<T> Serializer => _serializer;

    /// <summary>Устанавливает значение (сравнение — через <see cref="EqualityComparer{T}.Default"/>).</summary>
    /// <param name="value">Новое значение.</param>
    public void Set(T value)
    {
        if (EqualityComparer<T>.Default.Equals(_value, value))
        {
            return;
        }

        _value = value;
        MarkChanged();
    }

    /// <inheritdoc />
    protected override string SchemaTag => "data";

    /// <inheritdoc />
    protected override string SchemaExtra => $"{typeof(T).FullName ?? typeof(T).Name}:{_serializer.SchemaId}";

    /// <inheritdoc />
    internal override void WriteValue(StateWriter writer) => _serializer.Write(writer, _value);

    /// <inheritdoc />
    internal override void ReadValue(ref StateReader reader) => _value = _serializer.Read(ref reader);

    /// <inheritdoc />
    internal override void CopyValueFrom(StateField source) => _value = ((DataField<T>)source)._value;

    /// <inheritdoc />
    internal override void ResetValue()
    {
        _value = default!;
        ClearDirty();
    }
}
