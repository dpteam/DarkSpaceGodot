using System;
using System.Buffers.Binary;

namespace DarkSpace.Core.Replication;

/// <summary>
/// Базовое поле состояния: имя, порядковый индекс, схема-хеш (digest) и отметка изменения.
/// </summary>
/// <remarks>
/// <para>
/// Поле не хранит шаг само по себе: о любом изменении оно сообщает владельцу
/// (<see cref="StateSet"/>), а тот ставит текущий шаг. Так у <c>StepStateSet</c> и
/// <c>SyncStateSet</c> одна и та же логика «грязности», но разное управление шагом.
/// </para>
/// <para>
/// Digest поля — FNV-1a 32 по канонической схеме: имя, тег типа и (для fixed-полей) база
/// в big-endian. Digest нужен, чтобы мастер и слейв обнаружили расхождение схем до применения
/// значений: молчаливое чтение «чужих» байт в чужой тип — это баг, а не деградация.
/// </para>
/// <para>
/// Для пользовательских типов наследование не предусмотрено: используйте
/// <c>AddData&lt;T&gt;</c> с явным сериализатором.
/// </para>
/// </remarks>
public abstract class StateField
{
    /// <summary>Разделитель частей схемы в digest-входе (unit separator).</summary>
    private const byte SchemaSeparator = 0x1F;

    private uint? _digest;

    /// <summary>Создаёт поле с именем.</summary>
    /// <param name="name">Уникальное в пределах состояния имя поля.</param>
    /// <exception cref="ArgumentException">Имя пустое или состоит из пробелов.</exception>
    protected StateField(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Имя поля не может быть пустым.", nameof(name));
        }

        Name = name;
    }

    /// <summary>Имя поля (уникально в состоянии, участвует в digest).</summary>
    public string Name { get; }

    /// <summary>Порядковый индекс поля в состоянии; задаётся при добавлении.</summary>
    public int Index { get; internal set; } = -1;

    /// <summary>Хеш схемы поля (FNV-1a 32 по типу, имени и базе fixed-поля).</summary>
    /// <remarks>Считается лениво: конструктор подкласса успевает задать базу и сериализатор.</remarks>
    public uint Digest => _digest ??= ComputeDigest();

    /// <summary>Есть ли незатранслированное изменение значения.</summary>
    public bool IsDirty { get; private set; }

    /// <summary>Шаг, на котором поле последний раз изменилось (0 — базовая линия).</summary>
    public uint DirtyStep { get; private set; }

    /// <summary>Владелец поля; <see langword="null"/>, пока поле не добавлено в состояние.</summary>
    internal StateSet? Owner { get; set; }

    /// <summary>Тег типа в схеме (например, <c>i8</c>, <c>f32</c>, <c>event</c>).</summary>
    protected abstract string SchemaTag { get; }

    /// <summary>Есть ли у схемы числовая база (fixed-поля).</summary>
    protected virtual bool HasSchemaBase => false;

    /// <summary>Биты базы для digest (big-endian double); значимо только при <see cref="HasSchemaBase"/>.</summary>
    protected virtual ulong SchemaBaseBits => 0UL;

    /// <summary>Дополнительная часть схемы (например, id сериализатора или тип enum).</summary>
    protected virtual string SchemaExtra => string.Empty;

    /// <summary>Помечает изменение: владелец проставит текущий шаг.</summary>
    internal void MarkChanged()
    {
        if (Owner is null)
        {
            IsDirty = true;
            DirtyStep = 0;
            return;
        }

        Owner.MarkDirty(this);
    }

    /// <summary>Помечает изменение на конкретном шаге (используется состоянием).</summary>
    /// <param name="step">Шаг изменения.</param>
    internal void SetDirty(uint step)
    {
        IsDirty = true;
        DirtyStep = step;
    }

    /// <summary>Снимает отметку изменения.</summary>
    internal void ClearDirty()
    {
        IsDirty = false;
        DirtyStep = 0;
    }

    /// <summary>Попадает ли изменение в дельту с базой <paramref name="fromStep"/>.</summary>
    /// <param name="fromStep">Шаг, который уже есть у получателя.</param>
    /// <returns><see langword="true"/>, если значение изменилось на шаге ≥ <paramref name="fromStep"/>.</returns>
    internal bool HasDeltaFrom(uint fromStep) => IsDirty && DirtyStep >= fromStep;

    /// <summary>Пишет только значение (без индекса и без digest).</summary>
    /// <param name="writer">Писатель пакета.</param>
    internal abstract void WriteValue(StateWriter writer);

    /// <summary>Читает только значение; отметка изменения не ставится (эхо запрещено).</summary>
    /// <param name="reader">Читатель пакета.</param>
    internal abstract void ReadValue(ref StateReader reader);

    /// <summary>Копирует значение из поля той же схемы (для форвардинга и полных снимков).</summary>
    /// <param name="source">Поле-источник с тем же digest.</param>
    internal abstract void CopyValueFrom(StateField source);

    /// <summary>Сбрасывает значение в значение по умолчанию и снимает отметку изменения.</summary>
    internal abstract void ResetValue();

    /// <summary>Считает digest схемы поля.</summary>
    /// <returns>32-битный хеш схемы.</returns>
    private uint ComputeDigest()
    {
        Span<byte> scratch = stackalloc byte[8];
        scratch[0] = SchemaSeparator;
        uint digest = StateFormat.Fnv1a(StateFormat.Fnv1aText(StateFormat.FnvOffsetBasis, Name), scratch[..1]);
        digest = StateFormat.Fnv1aText(digest, SchemaTag);
        if (HasSchemaBase)
        {
            BinaryPrimitives.WriteUInt64BigEndian(scratch, SchemaBaseBits);
            digest = StateFormat.Fnv1a(digest, scratch);
        }

        if (SchemaExtra.Length > 0)
        {
            digest = StateFormat.Fnv1a(digest, scratch[..1]);
            digest = StateFormat.Fnv1aText(digest, SchemaExtra);
        }

        return digest;
    }
}
