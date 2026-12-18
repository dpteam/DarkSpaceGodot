using System;
using System.Collections.Generic;
using System.IO;

namespace DarkSpace.Core.Replication;

/// <summary>
/// Группа однотипных элементов (<c>NetStepElements</c> прототипа): добавление, удаление и обновление.
/// </summary>
/// <remarks>
/// <para>
/// Каждый элемент — это <see cref="StepStateSet"/> с одной и той же схемой (её задаёт фабрика).
/// Группа сериализует только изменения: добавленные элементы целиком, удалённые — идентификаторами,
/// изменённые — дельтой полей. Так корабли/болванки/NPC в бесшовном мире синхронизируются одним
/// пакетом, не пересылая весь список.
/// </para>
/// <para>
/// Формат пакета (порядок детерминирован — вставка для добавлений/обновлений, порядок удалений
/// для удалённых):
/// <code>
/// VLQ addCount    + ( VLQ id, значения всех полей ) × addCount
/// VLQ removeCount + ( VLQ id ) × removeCount
/// VLQ updateCount + ( VLQ id, пары (индекс+1, значение)…, 0 ) × updateCount
/// </code>
/// </para>
/// </remarks>
public sealed class StepElementGroup
{
    private readonly Func<StepStateSet> _factory;
    private readonly uint _elementDigest;
    private readonly List<Element> _elements = new();
    private readonly Dictionary<uint, Element> _byId = new();
    private readonly List<uint> _removed = new();

    /// <summary>Создаёт группу с фабрикой схемы элемента.</summary>
    /// <param name="factory">Фабрика нового элемента с уже добавленными полями.</param>
    /// <exception cref="ArgumentNullException">Фабрика не задана.</exception>
    /// <exception cref="ArgumentException">Фабрика вернула состояние без полей.</exception>
    public StepElementGroup(Func<StepStateSet> factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        _factory = factory;
        StepStateSet probe = factory();
        if (probe.FieldCount == 0)
        {
            throw new ArgumentException("Схема элемента группы не может быть пустой.", nameof(factory));
        }

        _elementDigest = probe.Digest;
    }

    /// <summary>Digest схемы элемента (общий для всех элементов группы).</summary>
    public uint ElementDigest => _elementDigest;

    /// <summary>Текущий шаг группы.</summary>
    public uint Step { get; private set; }

    /// <summary>Количество элементов.</summary>
    public int Count => _elements.Count;

    /// <summary>Идентификаторы элементов в порядке вставки.</summary>
    public IReadOnlyList<uint> Ids
    {
        get
        {
            var ids = new uint[_elements.Count];
            for (int index = 0; index < _elements.Count; index++)
            {
                ids[index] = _elements[index].Id;
            }

            return ids;
        }
    }

    /// <summary>Добавляет элемент с идентификатором.</summary>
    /// <param name="id">Идентификатор элемента.</param>
    /// <returns><see langword="false"/>, если элемент с таким id уже есть.</returns>
    public bool Add(uint id) => Add(id, null);

    /// <summary>Добавляет элемент и сразу заполняет его поля.</summary>
    /// <param name="id">Идентификатор элемента.</param>
    /// <param name="initialize">Инициализация полей (например, начальная позиция); может быть <see langword="null"/>.</param>
    /// <returns><see langword="false"/>, если элемент с таким id уже есть.</returns>
    /// <exception cref="InvalidOperationException">Фабрика вернула состояние с другой схемой.</exception>
    public bool Add(uint id, Action<StepStateSet>? initialize)
    {
        if (_byId.ContainsKey(id))
        {
            return false;
        }

        StepStateSet state = _factory();
        if (state.Digest != _elementDigest)
        {
            throw new InvalidOperationException(
                $"Фабрика вернула другую схему элемента: 0x{state.Digest:X8} вместо 0x{_elementDigest:X8}.");
        }

        state.UpdateStep(Step);
        initialize?.Invoke(state);
        state.ClearDirtyMarks();

        var element = new Element(id, state) { IsNew = true };
        _elements.Add(element);
        _byId.Add(id, element);
        return true;
    }

    /// <summary>Удаляет элемент.</summary>
    /// <param name="id">Идентификатор элемента.</param>
    /// <returns><see langword="false"/>, если такого элемента нет.</returns>
    public bool Remove(uint id)
    {
        if (!_byId.Remove(id, out Element? element))
        {
            return false;
        }

        _elements.Remove(element);
        _removed.Add(id);
        return true;
    }

    /// <summary>Проверяет наличие элемента.</summary>
    /// <param name="id">Идентификатор элемента.</param>
    /// <returns><see langword="true"/>, если элемент есть.</returns>
    public bool Contains(uint id) => _byId.ContainsKey(id);

    /// <summary>Пробует получить состояние элемента.</summary>
    /// <param name="id">Идентификатор элемента.</param>
    /// <param name="state">Состояние элемента или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если элемент найден.</returns>
    public bool TryGet(uint id, out StepStateSet? state)
    {
        if (_byId.TryGetValue(id, out Element? element))
        {
            state = element.State;
            return true;
        }

        state = null;
        return false;
    }

    /// <summary>Получает состояние элемента.</summary>
    /// <param name="id">Идентификатор элемента.</param>
    /// <returns>Состояние элемента.</returns>
    /// <exception cref="KeyNotFoundException">Элемента с таким id нет.</exception>
    public StepStateSet this[uint id]
        => _byId.TryGetValue(id, out Element? element)
            ? element.State
            : throw new KeyNotFoundException($"В группе нет элемента с id {id}.");

    /// <summary>Продвигает шаг группы и всех её элементов (шаг не может уменьшаться).</summary>
    /// <param name="step">Новый шаг.</param>
    /// <exception cref="ArgumentOutOfRangeException">Шаг меньше текущего.</exception>
    public void UpdateStep(uint step)
    {
        if (step < Step)
        {
            throw new ArgumentOutOfRangeException(
                nameof(step),
                step,
                $"Шаг группы не может уменьшаться: текущий {Step}, запрошен {step}.");
        }

        Step = step;
        foreach (Element element in _elements)
        {
            element.State.UpdateStep(step);
        }
    }

    /// <summary>Есть ли что отправлять: добавления, удаления или изменения полей.</summary>
    /// <returns><see langword="true"/>, если пакет не пуст.</returns>
    public bool HasDelta()
    {
        if (_removed.Count > 0)
        {
            return true;
        }

        foreach (Element element in _elements)
        {
            if (element.IsNew || element.State.HasDelta(0))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Пишет дельту группы (без терминатора: границы известны из счётчиков).</summary>
    /// <param name="writer">Писатель пакета.</param>
    /// <exception cref="StatePacketOverflowException">Пакет переполнен.</exception>
    public void WriteDelta(StateWriter writer)
    {
        var added = new List<Element>();
        var updated = new List<Element>();
        foreach (Element element in _elements)
        {
            if (element.IsNew)
            {
                added.Add(element);
            }
            else if (element.State.HasDelta(0))
            {
                updated.Add(element);
            }
        }

        writer.WriteVarUInt((uint)added.Count);
        foreach (Element element in added)
        {
            writer.WriteVarUInt(element.Id);
            element.State.WriteValues(writer);
        }

        writer.WriteVarUInt((uint)_removed.Count);
        foreach (uint id in _removed)
        {
            writer.WriteVarUInt(id);
        }

        writer.WriteVarUInt((uint)updated.Count);
        foreach (Element element in updated)
        {
            writer.WriteVarUInt(element.Id);
            element.State.WriteDelta(writer, 0u);
        }

        foreach (Element element in added)
        {
            element.State.ClearDirtyMarks();
            element.IsNew = false;
        }

        _removed.Clear();
    }

    /// <summary>Собирает дельта-пакет группы в массив.</summary>
    /// <returns>Байты пакета.</returns>
    /// <exception cref="StatePacketOverflowException">Пакет переполнен.</exception>
    public byte[] WriteDeltaPacket()
    {
        var writer = new StateWriter();
        WriteDelta(writer);
        return writer.ToArray();
    }

    /// <summary>Читает дельту группы из потока.</summary>
    /// <param name="reader">Читатель пакета.</param>
    /// <exception cref="InvalidDataException">Пакет повреждён или ссылается на неизвестный элемент.</exception>
    public void ReadDelta(ref StateReader reader)
    {
        uint addCount = reader.ReadVarUInt();
        for (uint index = 0; index < addCount; index++)
        {
            uint id = reader.ReadVarUInt();
            StepStateSet state = GetOrCreate(id);
            state.ReadValues(ref reader);
        }

        uint removeCount = reader.ReadVarUInt();
        for (uint index = 0; index < removeCount; index++)
        {
            uint id = reader.ReadVarUInt();
            if (_byId.Remove(id, out Element? element))
            {
                _elements.Remove(element);
            }
        }

        uint updateCount = reader.ReadVarUInt();
        for (uint index = 0; index < updateCount; index++)
        {
            uint id = reader.ReadVarUInt();
            if (!_byId.TryGetValue(id, out Element? element))
            {
                throw new InvalidDataException($"Дельта обновляет неизвестный элемент id {id}.");
            }

            element.State.ReadDelta(ref reader);
        }
    }

    /// <summary>Читает дельта-пакет группы из массива байт.</summary>
    /// <param name="packet">Байты пакета.</param>
    /// <exception cref="InvalidDataException">Пакет повреждён.</exception>
    public void ReadDeltaPacket(ReadOnlySpan<byte> packet)
    {
        var reader = new StateReader(packet);
        ReadDelta(ref reader);
    }

    /// <summary>Очищает группу (смена мира/соединения).</summary>
    public void Reset()
    {
        _elements.Clear();
        _byId.Clear();
        _removed.Clear();
        Step = 0;
    }

    /// <summary>Возвращает существующий элемент или создаёт новый на текущем шаге.</summary>
    /// <param name="id">Идентификатор элемента.</param>
    /// <returns>Состояние элемента.</returns>
    private StepStateSet GetOrCreate(uint id)
    {
        if (_byId.TryGetValue(id, out Element? existing))
        {
            return existing.State;
        }

        StepStateSet state = _factory();
        state.UpdateStep(Step);
        var element = new Element(id, state) { IsNew = false };
        _elements.Add(element);
        _byId.Add(id, element);
        return state;
    }

    /// <summary>Элемент группы: идентификатор и его состояние.</summary>
    private sealed class Element
    {
        /// <summary>Создаёт элемент.</summary>
        /// <param name="id">Идентификатор.</param>
        /// <param name="state">Состояние полей.</param>
        public Element(uint id, StepStateSet state)
        {
            Id = id;
            State = state;
        }

        /// <summary>Идентификатор элемента.</summary>
        public uint Id { get; }

        /// <summary>Состояние полей элемента.</summary>
        public StepStateSet State { get; }

        /// <summary>Элемент добавлен локально и ещё не уходил в провод (нужен полный набор значений).</summary>
        public bool IsNew { get; set; }
    }
}
