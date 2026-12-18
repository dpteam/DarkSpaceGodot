using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;

namespace DarkSpace.Core.Replication;

/// <summary>
/// Набор полей состояния: общий фундамент для <see cref="StepStateSet"/> и <see cref="SyncStateSet"/>.
/// </summary>
/// <remarks>
/// <para>
/// Состояние — это упорядоченный список типизированных полей. Порядок добавления задаёт индекс
/// поля в дельта-пакете, поэтому мастер и слейв обязаны добавлять поля в одном порядке; расхождение
/// схемы отлавливается digest'ом в <see cref="ReadFull"/>.
/// </para>
/// <para>
/// Полный пакет: <c>digest (uint32 LE) + значения всех полей по порядку</c>.
/// Дельта-пакет: <c>пары «индекс+1 (VLQ), значение»</c>, в потоковом виде — с терминатором 0.
/// Формат описан в <c>docs/replication-core.md</c>.
/// </para>
/// <para>
/// Чистое ядро: ни Godot, ни сети, ни времени. Репликация — это «сериализуй то, что изменилось»,
/// а когда и кому — решает вызывающий слой.
/// </para>
/// </remarks>
public abstract class StateSet
{
    private readonly List<StateField> _fields = new();
    private readonly Dictionary<string, StateField> _byName = new(StringComparer.Ordinal);
    private uint _digest;
    private bool _digestValid;

    /// <summary>Поля в порядке добавления (порядок = индексы на проводе).</summary>
    public IReadOnlyList<StateField> Fields => _fields;

    /// <summary>Количество полей.</summary>
    public int FieldCount => _fields.Count;

    /// <summary>Текущий шаг состояния.</summary>
    public uint Step { get; protected set; }

    /// <summary>Агрегированный digest схемы состояния (FNV-1a 32 по digest'ам полей).</summary>
    public uint Digest
    {
        get
        {
            if (!_digestValid)
            {
                _digest = ComputeDigest();
                _digestValid = true;
            }

            return _digest;
        }
    }

    /// <summary>Добавляет поле любого типа.</summary>
    /// <typeparam name="TField">Тип поля.</typeparam>
    /// <param name="field">Экземпляр поля.</param>
    /// <returns>Тот же экземпляр (для цепочек).</returns>
    /// <exception cref="ArgumentNullException">Поле не задано.</exception>
    /// <exception cref="ArgumentException">Поле с таким именем уже есть.</exception>
    /// <exception cref="InvalidOperationException">Поле уже добавлено в другое состояние.</exception>
    public TField Add<TField>(TField field)
        where TField : StateField
    {
        ArgumentNullException.ThrowIfNull(field);
        if (field.Owner is not null)
        {
            throw new InvalidOperationException($"Поле '{field.Name}' уже принадлежит другому состоянию.");
        }

        if (_byName.ContainsKey(field.Name))
        {
            throw new ArgumentException($"Поле '{field.Name}' уже добавлено в состояние.", nameof(field));
        }

        field.Index = _fields.Count;
        field.Owner = this;
        _fields.Add(field);
        _byName.Add(field.Name, field);
        _digestValid = false;
        return field;
    }

    /// <summary>Добавляет поле <see cref="Int8Field"/>.</summary>
    /// <param name="name">Имя поля.</param>
    /// <returns>Созданное поле.</returns>
    public Int8Field AddInt8(string name) => Add(new Int8Field(name));

    /// <summary>Добавляет поле <see cref="Int16Field"/>.</summary>
    /// <param name="name">Имя поля.</param>
    /// <returns>Созданное поле.</returns>
    public Int16Field AddInt16(string name) => Add(new Int16Field(name));

    /// <summary>Добавляет поле <see cref="VarIntField"/>.</summary>
    /// <param name="name">Имя поля.</param>
    /// <returns>Созданное поле.</returns>
    public VarIntField AddVarInt(string name) => Add(new VarIntField(name));

    /// <summary>Добавляет поле <see cref="UInt8Field"/>.</summary>
    /// <param name="name">Имя поля.</param>
    /// <returns>Созданное поле.</returns>
    public UInt8Field AddUInt8(string name) => Add(new UInt8Field(name));

    /// <summary>Добавляет поле <see cref="UInt16Field"/>.</summary>
    /// <param name="name">Имя поля.</param>
    /// <returns>Созданное поле.</returns>
    public UInt16Field AddUInt16(string name) => Add(new UInt16Field(name));

    /// <summary>Добавляет поле <see cref="VarUIntField"/>.</summary>
    /// <param name="name">Имя поля.</param>
    /// <returns>Созданное поле.</returns>
    public VarUIntField AddVarUInt(string name) => Add(new VarUIntField(name));

    /// <summary>Добавляет поле <see cref="SizeField"/>.</summary>
    /// <param name="name">Имя поля.</param>
    /// <returns>Созданное поле.</returns>
    public SizeField AddSize(string name) => Add(new SizeField(name));

    /// <summary>Добавляет поле <see cref="Float32Field"/>.</summary>
    /// <param name="name">Имя поля.</param>
    /// <returns>Созданное поле.</returns>
    public Float32Field AddFloat32(string name) => Add(new Float32Field(name));

    /// <summary>Добавляет поле <see cref="DoubleField"/>.</summary>
    /// <param name="name">Имя поля.</param>
    /// <returns>Созданное поле.</returns>
    public DoubleField AddDouble(string name) => Add(new DoubleField(name));

    /// <summary>Добавляет поле <see cref="Normalized8Field"/>.</summary>
    /// <param name="name">Имя поля.</param>
    /// <returns>Созданное поле.</returns>
    public Normalized8Field AddNormalized8(string name) => Add(new Normalized8Field(name));

    /// <summary>Добавляет поле <see cref="Normalized16Field"/>.</summary>
    /// <param name="name">Имя поля.</param>
    /// <returns>Созданное поле.</returns>
    public Normalized16Field AddNormalized16(string name) => Add(new Normalized16Field(name));

    /// <summary>Добавляет поле <see cref="Fixed8Field"/>.</summary>
    /// <param name="name">Имя поля.</param>
    /// <returns>Созданное поле.</returns>
    public Fixed8Field AddFixed8(string name) => Add(new Fixed8Field(name));

    /// <summary>Добавляет поле <see cref="Fixed16Field"/>.</summary>
    /// <param name="name">Имя поля.</param>
    /// <returns>Созданное поле.</returns>
    public Fixed16Field AddFixed16(string name) => Add(new Fixed16Field(name));

    /// <summary>Добавляет поле <see cref="VarFixedField"/>.</summary>
    /// <param name="name">Имя поля.</param>
    /// <param name="baseValue">База fixed-point (по умолчанию 256).</param>
    /// <returns>Созданное поле.</returns>
    public VarFixedField AddVarFixed(string name, double baseValue = VarFixedField.DefaultBase)
        => Add(new VarFixedField(name, baseValue));

    /// <summary>Добавляет поле <see cref="BoolField"/>.</summary>
    /// <param name="name">Имя поля.</param>
    /// <returns>Созданное поле.</returns>
    public BoolField AddBool(string name) => Add(new BoolField(name));

    /// <summary>Добавляет поле <see cref="EventField"/>.</summary>
    /// <param name="name">Имя поля.</param>
    /// <returns>Созданное поле.</returns>
    public EventField AddEvent(string name) => Add(new EventField(name));

    /// <summary>Добавляет поле <see cref="StringField"/>.</summary>
    /// <param name="name">Имя поля.</param>
    /// <returns>Созданное поле.</returns>
    public StringField AddString(string name) => Add(new StringField(name));

    /// <summary>Добавляет поле <see cref="BytesField"/>.</summary>
    /// <param name="name">Имя поля.</param>
    /// <returns>Созданное поле.</returns>
    public BytesField AddBytes(string name) => Add(new BytesField(name));

    /// <summary>Добавляет поле <see cref="EnumField{TEnum}"/>.</summary>
    /// <typeparam name="TEnum">Тип перечисления.</typeparam>
    /// <param name="name">Имя поля.</param>
    /// <returns>Созданное поле.</returns>
    public EnumField<TEnum> AddEnum<TEnum>(string name)
        where TEnum : struct, Enum
        => Add(new EnumField<TEnum>(name));

    /// <summary>Добавляет поле <see cref="DataField{T}"/>.</summary>
    /// <typeparam name="T">Тип значения.</typeparam>
    /// <param name="name">Имя поля.</param>
    /// <param name="serializer">Сериализатор значения.</param>
    /// <returns>Созданное поле.</returns>
    public DataField<T> AddData<T>(string name, IStateDataSerializer<T> serializer)
        => Add(new DataField<T>(name, serializer));

    /// <summary>Ищет поле по имени.</summary>
    /// <param name="name">Имя поля.</param>
    /// <returns>Поле.</returns>
    /// <exception cref="KeyNotFoundException">Поля с таким именем нет.</exception>
    public StateField GetField(string name)
    {
        if (!_byName.TryGetValue(name, out StateField? field))
        {
            throw new KeyNotFoundException($"В состоянии нет поля с именем '{name}'.");
        }

        return field;
    }

    /// <summary>Пробует найти поле по имени.</summary>
    /// <param name="name">Имя поля.</param>
    /// <param name="field">Найденное поле или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если поле найдено.</returns>
    public bool TryGetField(string name, out StateField? field) => _byName.TryGetValue(name, out field);

    /// <summary>Возвращает поле с проверкой типа.</summary>
    /// <typeparam name="TField">Ожидаемый тип поля.</typeparam>
    /// <param name="name">Имя поля.</param>
    /// <returns>Поле нужного типа.</returns>
    /// <exception cref="KeyNotFoundException">Поля нет.</exception>
    /// <exception cref="InvalidOperationException">Поле другого типа.</exception>
    public TField Field<TField>(string name)
        where TField : StateField
    {
        StateField field = GetField(name);
        if (field is not TField typed)
        {
            throw new InvalidOperationException(
                $"Поле '{name}' имеет тип {field.GetType().Name}, а запрошен {typeof(TField).Name}.");
        }

        return typed;
    }

    /// <summary>Удаляет все поля (схема состояния обнуляется).</summary>
    /// <remarks>Используется при смене сцены/мира: старая схема не должна пережить сброс.</remarks>
    public void ClearFields()
    {
        foreach (StateField field in _fields)
        {
            field.Owner = null;
            field.Index = -1;
            field.ClearDirty();
        }

        _fields.Clear();
        _byName.Clear();
        _digestValid = false;
    }

    /// <summary>Пишет полный пакет: digest схемы + все значения по порядку.</summary>
    /// <param name="writer">Писатель пакета.</param>
    public void WriteFull(StateWriter writer)
    {
        writer.WriteUInt32(Digest);
        WriteValues(writer);
    }

    /// <summary>Читает полный пакет и проверяет digest схемы.</summary>
    /// <param name="reader">Читатель пакета.</param>
    /// <exception cref="InvalidDataException">Digest не совпал или пакет оборван.</exception>
    public void ReadFull(ref StateReader reader)
    {
        uint remoteDigest = reader.ReadUInt32();
        if (remoteDigest != Digest)
        {
            throw new InvalidDataException(
                $"Digest схемы состояния не совпал: локальный 0x{Digest:X8}, удалённый 0x{remoteDigest:X8}.");
        }

        ReadValues(ref reader);
    }

    /// <summary>Пишет значения всех полей по порядку (без digest).</summary>
    /// <param name="writer">Писатель пакета.</param>
    public void WriteValues(StateWriter writer)
    {
        foreach (StateField field in _fields)
        {
            field.WriteValue(writer);
        }
    }

    /// <summary>Читает значения всех полей по порядку (без digest).</summary>
    /// <param name="reader">Читатель пакета.</param>
    public void ReadValues(ref StateReader reader)
    {
        foreach (StateField field in _fields)
        {
            field.ReadValue(ref reader);
        }
    }

    /// <summary>Собирает полный пакет в массив.</summary>
    /// <returns>Байты пакета.</returns>
    public byte[] WriteFullPacket()
    {
        var writer = new StateWriter();
        WriteFull(writer);
        return writer.ToArray();
    }

    /// <summary>Читает полный пакет из массива байт.</summary>
    /// <param name="packet">Байты пакета.</param>
    /// <exception cref="InvalidDataException">Digest не совпал, пакет оборван или есть лишние байты.</exception>
    public void ReadFullPacket(ReadOnlySpan<byte> packet)
    {
        var reader = new StateReader(packet);
        ReadFull(ref reader);
        if (!reader.End)
        {
            throw new InvalidDataException($"В полном пакете остались лишние байты: {reader.Remaining}.");
        }
    }

    /// <summary>Помечает поле изменённым на текущем шаге (вызывается полем).</summary>
    /// <param name="field">Изменённое поле.</param>
    internal void MarkDirty(StateField field) => field.SetDirty(Step);

    /// <summary>Есть ли изменения, попадающие в дельту с базой <paramref name="fromStep"/>.</summary>
    /// <param name="fromStep">База получателя.</param>
    /// <returns><see langword="true"/>, если хотя бы одно поле изменилось.</returns>
    protected bool AnyDirty(uint fromStep)
    {
        foreach (StateField field in _fields)
        {
            if (field.HasDeltaFrom(fromStep))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Помечает все поля изменёнными на текущем шаге (новая базовая линия).</summary>
    protected void MarkAllDirty()
    {
        foreach (StateField field in _fields)
        {
            field.SetDirty(Step);
        }
    }

    /// <summary>Снимает отметки изменения со всех полей.</summary>
    protected void ClearAllDirty()
    {
        foreach (StateField field in _fields)
        {
            field.ClearDirty();
        }
    }

    /// <summary>Сбрасывает значения всех полей в значения по умолчанию.</summary>
    protected void ResetValues()
    {
        foreach (StateField field in _fields)
        {
            field.ResetValue();
        }
    }

    /// <summary>Снимает отметки изменения со всех полей (например, после ручной сериализации).</summary>
    public void ClearDirtyMarks() => ClearAllDirty();

    /// <summary>Пишет пары «индекс+1, значение» без терминатора.</summary>
    /// <param name="writer">Писатель пакета.</param>
    /// <param name="fromStep">База получателя.</param>
    protected void WriteDeltaEntries(StateWriter writer, uint fromStep)
    {
        foreach (StateField field in _fields)
        {
            if (!field.HasDeltaFrom(fromStep))
            {
                continue;
            }

            writer.WriteVarUInt((uint)field.Index + 1u);
            field.WriteValue(writer);
        }
    }

    /// <summary>Читает пары «индекс+1, значение» до терминатора 0 включительно.</summary>
    /// <param name="reader">Читатель пакета.</param>
    /// <exception cref="InvalidDataException">Неизвестный индекс, обрыв пакета или отсутствие терминатора.</exception>
    protected void ReadDeltaEntries(ref StateReader reader)
    {
        while (true)
        {
            if (reader.End)
            {
                throw new InvalidDataException("Дельта-поток закончился без терминатора 0.");
            }

            uint code = reader.ReadVarUInt();
            if (code == 0)
            {
                return;
            }

            ReadDeltaEntry(code, ref reader);
        }
    }

    /// <summary>Читает пары «индекс+1, значение» до конца пакета (packet-форма без терминатора).</summary>
    /// <param name="reader">Читатель пакета.</param>
    /// <exception cref="InvalidDataException">Неизвестный индекс или обрыв пакета.</exception>
    protected void ReadDeltaEntriesToEnd(ref StateReader reader)
    {
        while (!reader.End)
        {
            uint code = reader.ReadVarUInt();
            if (code == 0)
            {
                throw new InvalidDataException("В packet-форме дельты недопустим индекс 0 (терминатор).");
            }

            ReadDeltaEntry(code, ref reader);
        }
    }

    /// <summary>Применяет одну пару «индекс+1, значение».</summary>
    /// <param name="code">Код индекса (индекс + 1).</param>
    /// <param name="reader">Читатель пакета.</param>
    /// <exception cref="InvalidDataException">Индекс вне схемы.</exception>
    private void ReadDeltaEntry(uint code, ref StateReader reader)
    {
        int index = (int)code - 1;
        if (index < 0 || index >= _fields.Count)
        {
            throw new InvalidDataException(
                $"Дельта ссылается на поле с индексом {index}, а в схеме {_fields.Count} полей.");
        }

        _fields[index].ReadValue(ref reader);
    }

    /// <summary>Считает агрегированный digest схемы.</summary>
    /// <returns>32-битный хеш схемы.</returns>
    private uint ComputeDigest()
    {
        Span<byte> scratch = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(scratch, (uint)_fields.Count);
        uint digest = StateFormat.Fnv1a(StateFormat.FnvOffsetBasis, scratch);
        foreach (StateField field in _fields)
        {
            BinaryPrimitives.WriteUInt32BigEndian(scratch, field.Digest);
            digest = StateFormat.Fnv1a(digest, scratch);
        }

        return digest;
    }
}
