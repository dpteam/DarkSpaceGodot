using System;

namespace DarkSpace.Core.Replication;

/// <summary>
/// Исключение «пакет состояния не влез в лимит»: запись в <see cref="StateWriter"/>
/// превысила максимальный размер пакета.
/// </summary>
/// <remarks>
/// Отдельный тип нужен вызывающему коду, чтобы отличить переполнение пакета
/// (нужна фрагментация/полный снимок/меньше полей) от прочих ошибок записи.
/// </remarks>
public sealed class StatePacketOverflowException : InvalidOperationException
{
    /// <summary>Создаёт исключение с описанием переполнения.</summary>
    /// <param name="maxBytes">Лимит пакета в байтах.</param>
    /// <param name="requestedBytes">Сколько байт пытались записать в сумме.</param>
    public StatePacketOverflowException(int maxBytes, int requestedBytes)
        : base($"Пакет состояния переполнен: нужно {requestedBytes} байт, лимит {maxBytes} байт.")
    {
        MaxBytes = maxBytes;
        RequestedBytes = requestedBytes;
    }

    /// <summary>Лимит пакета в байтах.</summary>
    public int MaxBytes { get; }

    /// <summary>Требуемый размер пакета в байтах.</summary>
    public int RequestedBytes { get; }
}
