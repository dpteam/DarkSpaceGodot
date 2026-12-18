using System;
using System.IO;

namespace DarkSpace.Core.Replication;

/// <summary>
/// Синхронное состояние (<c>NetSyncStates</c> прототипа): дельта «всё, что изменилось с прошлой отправки».
/// </summary>
/// <remarks>
/// <para>
/// Отличие от <see cref="StepStateSet"/> в том, что здесь не нужно знать базу получателя: каждая
/// запись/чтение дельты автоматически увеличивает локальный шаг (счётчик порядка пакетов), а в
/// пакет попадают все «грязные» поля. Это удобно для объектов, которые синхронизируются по факту
/// изменения (двери, тумблеры, инвентарь), но не для покадрового движения — для него есть
/// <see cref="StepStateSet"/> с интерполяцией.
/// </para>
/// <para>
/// Digest схемы всё равно обязателен для полных пакетов, а форвардинг проверяет его до чтения,
/// чтобы ретранслятор не разослал чужие байты в чужую схему.
/// </para>
/// </remarks>
public sealed class SyncStateSet : StateSet
{
    /// <summary>Создаёт пустое синхронное состояние с шагом 0.</summary>
    public SyncStateSet()
    {
        Step = 0;
    }

    /// <summary>Есть ли незатранслированные изменения.</summary>
    /// <returns><see langword="true"/>, если есть что отправлять.</returns>
    public bool HasDelta() => AnyDirty(0);

    /// <summary>Увеличивает шаг на 1 (переполнение заворачивается; на 60 Гц это ~2.3 года).</summary>
    /// <returns>Новый шаг.</returns>
    public uint AdvanceStep()
    {
        Step = unchecked(Step + 1u);
        return Step;
    }

    /// <summary>Пишет дельту в поток: пары «индекс+1, значение» и терминатор 0.</summary>
    /// <param name="writer">Писатель пакета.</param>
    /// <exception cref="StatePacketOverflowException">Пакет переполнен.</exception>
    public void WriteDelta(StateWriter writer)
    {
        AdvanceStep();
        WriteDeltaEntries(writer, 0u);
        writer.WriteVarUInt(0);
        ClearAllDirty();
    }

    /// <summary>Собирает дельта-пакет без терминатора (длина пакета — граница).</summary>
    /// <returns>Байты пакета.</returns>
    /// <exception cref="StatePacketOverflowException">Пакет переполнен.</exception>
    public byte[] WriteDeltaPacket()
    {
        AdvanceStep();
        var writer = new StateWriter();
        WriteDeltaEntries(writer, 0u);
        ClearAllDirty();
        return writer.ToArray();
    }

    /// <summary>Читает дельту из потока до терминатора 0 и увеличивает шаг.</summary>
    /// <param name="reader">Читатель пакета.</param>
    /// <exception cref="InvalidDataException">Обрыв пакета, отсутствие терминатора или неизвестный индекс.</exception>
    public void ReadDelta(ref StateReader reader)
    {
        AdvanceStep();
        ReadDeltaEntries(ref reader);
    }

    /// <summary>Читает дельта-пакет без терминатора и увеличивает шаг.</summary>
    /// <param name="packet">Байты пакета.</param>
    /// <exception cref="InvalidDataException">Обрыв пакета или неизвестный индекс.</exception>
    public void ReadDeltaPacket(ReadOnlySpan<byte> packet)
    {
        AdvanceStep();
        var reader = new StateReader(packet);
        ReadDeltaEntriesToEnd(ref reader);
    }

    /// <summary>
    /// Читает дельту в себя и одновременно перекладывает её в другое состояние с той же схемой.
    /// </summary>
    /// <param name="reader">Читатель пакета.</param>
    /// <param name="target">Состояние-приёмник (тот же digest).</param>
    /// <remarks>
    /// Поток заканчивается терминатором 0 либо концом буфера (packet-форма), поэтому ретранслятор
    /// может форвардить как поток, так и готовый пакет. Шаг источника увеличивается: чтение дельты
    /// и здесь двигает локальный счётчик.
    /// </remarks>
    /// <exception cref="ArgumentNullException">Приёмник не задан.</exception>
    /// <exception cref="ArgumentException">Приёмник — это же состояние.</exception>
    /// <exception cref="InvalidOperationException">Digest схем не совпадает.</exception>
    /// <exception cref="InvalidDataException">Пакет повреждён или ссылается на неизвестный индекс.</exception>
    public void ForwardDelta(ref StateReader reader, SyncStateSet target)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (ReferenceEquals(target, this))
        {
            throw new ArgumentException("Нельзя форвардить дельту в то же самое состояние.", nameof(target));
        }

        if (target.Digest != Digest)
        {
            throw new InvalidOperationException(
                $"Форвардинг невозможен: digest схем не совпадает (0x{Digest:X8} ≠ 0x{target.Digest:X8}).");
        }

        AdvanceStep();
        while (!reader.End)
        {
            uint code = reader.ReadVarUInt();
            if (code == 0)
            {
                return;
            }

            int index = (int)code - 1;
            if (index < 0 || index >= FieldCount)
            {
                throw new InvalidDataException(
                    $"Дельта ссылается на поле с индексом {index}, а в схеме {FieldCount} полей.");
            }

            StateField source = Fields[index];
            source.ReadValue(ref reader);
            StateField mirror = target.Fields[index];
            mirror.CopyValueFrom(source);
            target.MarkDirty(mirror);
        }
    }

    /// <summary>Сбрасывает значения полей, отметки изменений и шаг.</summary>
    public void Reset()
    {
        ResetValues();
        Step = 0;
    }
}
