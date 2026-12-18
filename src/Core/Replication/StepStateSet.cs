using System;
using System.IO;

namespace DarkSpace.Core.Replication;

/// <summary>
/// Пошаговое состояние (<c>NetStepStates</c> прототипа): дельта-пакеты привязаны к шагам симуляции.
/// </summary>
/// <remarks>
/// <para>
/// Мастер помечает изменения на текущем шаге, слейв держит свою базу шагов и запрашивает дельту
/// «с шага N». Шаг может только расти: попытка уменьшить шаг — ошибка, а не тихий откат
/// (иначе клиент, отставший на 200 мс, мог бы «вернуть» мир назад).
/// </para>
/// <para>
/// Дельты идемпотентны: значение поля пишется целиком, повторное применение того же пакета
/// не меняет результат, только помечает поля как изменённые.
/// </para>
/// </remarks>
public class StepStateSet : StateSet
{
    /// <summary>Создаёт пустое пошаговое состояние с шагом 0.</summary>
    public StepStateSet()
    {
        Step = 0;
    }

    /// <summary>Есть ли изменения, которые нужно отправить клиенту с базой <paramref name="fromStep"/>.</summary>
    /// <param name="fromStep">Шаг, который уже есть у получателя.</param>
    /// <returns><see langword="true"/>, если есть что отправлять.</returns>
    public bool HasDelta(uint fromStep) => AnyDirty(fromStep);

    /// <summary>Продвигает шаг состояния (шаг не может уменьшаться).</summary>
    /// <param name="step">Новый шаг.</param>
    /// <exception cref="ArgumentOutOfRangeException">Новый шаг меньше текущего.</exception>
    public void UpdateStep(uint step)
    {
        if (step < Step)
        {
            throw new ArgumentOutOfRangeException(
                nameof(step),
                step,
                $"Шаг состояния не может уменьшаться: текущий {Step}, запрошен {step}.");
        }

        Step = step;
    }

    /// <summary>Пишет дельту в поток: пары «индекс+1, значение» и терминатор 0.</summary>
    /// <param name="writer">Писатель пакета.</param>
    /// <param name="fromStep">База получателя (зажимается текущим шагом).</param>
    /// <exception cref="StatePacketOverflowException">Пакет переполнен.</exception>
    public void WriteDelta(StateWriter writer, uint fromStep)
    {
        WriteDeltaEntries(writer, NormalizeBaseline(fromStep));
        writer.WriteVarUInt(0);
        ClearAllDirty();
    }

    /// <summary>Собирает дельта-пакет без терминатора (длина пакета — граница).</summary>
    /// <param name="fromStep">База получателя (зажимается текущим шагом).</param>
    /// <returns>Байты пакета.</returns>
    /// <exception cref="StatePacketOverflowException">Пакет переполнен.</exception>
    public byte[] WriteDeltaPacket(uint fromStep)
    {
        var writer = new StateWriter();
        WriteDeltaEntries(writer, NormalizeBaseline(fromStep));
        ClearAllDirty();
        return writer.ToArray();
    }

    /// <summary>Читает дельту из потока до терминатора 0.</summary>
    /// <param name="reader">Читатель пакета.</param>
    /// <exception cref="InvalidDataException">Обрыв пакета, отсутствие терминатора или неизвестный индекс.</exception>
    public void ReadDelta(ref StateReader reader) => ReadDeltaEntries(ref reader);

    /// <summary>Читает дельта-пакет без терминатора (до конца буфера).</summary>
    /// <param name="packet">Байты пакета.</param>
    /// <exception cref="InvalidDataException">Обрыв пакета или неизвестный индекс.</exception>
    public void ReadDeltaPacket(ReadOnlySpan<byte> packet)
    {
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
    /// может форвардить как поток, так и готовый пакет.
    /// </remarks>
    /// <exception cref="ArgumentNullException">Приёмник не задан.</exception>
    /// <exception cref="ArgumentException">Приёмник — это же состояние.</exception>
    /// <exception cref="InvalidOperationException">Digest схем не совпадает.</exception>
    /// <exception cref="InvalidDataException">Пакет повреждён или ссылается на неизвестный индекс.</exception>
    public void ForwardDelta(ref StateReader reader, StepStateSet target)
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

    /// <summary>
    /// Сбрасывает шаг в 0 и помечает все поля изменёнными: следующая дельта отправит всё заново.
    /// </summary>
    /// <remarks>Так делается пересинхронизация после разрыва связи — без «полного» пакета.</remarks>
    public void ResetStep()
    {
        Step = 0;
        MarkAllDirty();
    }

    /// <summary>Сбрасывает значения полей, отметки изменений и шаг.</summary>
    public void Reset()
    {
        ResetValues();
        Step = 0;
    }

    /// <summary>Зажимает базу дельты текущим шагом (база не может быть в будущем).</summary>
    /// <param name="fromStep">Запрошенная база.</param>
    /// <returns>Эффективная база.</returns>
    private uint NormalizeBaseline(uint fromStep) => fromStep > Step ? Step : fromStep;
}
