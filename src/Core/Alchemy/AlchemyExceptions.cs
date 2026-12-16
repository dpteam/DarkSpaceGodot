using System;

namespace DarkSpace.Core.Alchemy;

/// <summary>
/// Типизированное исключение алхимического модуля.
/// </summary>
/// <remarks>
/// Используется только там, где вызывающий код обязан остановиться: при загрузке повреждённого
/// состояния и при нарушении контракта API. Игровые отказы (не хватает энергии, бросок не удался)
/// возвращаются как <see cref="AlchemyResult"/> с <see cref="AlchemyErrorCode"/>, без исключений.
/// </remarks>
public sealed class AlchemyException : Exception
{
    /// <summary>Типизированный код ошибки.</summary>
    public AlchemyErrorCode Code { get; }

    /// <summary>Создаёт исключение с кодом ошибки.</summary>
    /// <param name="code">Код ошибки.</param>
    /// <param name="message">Сообщение для лога.</param>
    public AlchemyException(AlchemyErrorCode code, string message)
        : base(message)
    {
        Code = code;
    }

    /// <summary>Создаёт исключение с кодом ошибки и внутренней причиной.</summary>
    /// <param name="code">Код ошибки.</param>
    /// <param name="message">Сообщение для лога.</param>
    /// <param name="innerException">Внутренняя причина.</param>
    public AlchemyException(AlchemyErrorCode code, string message, Exception innerException)
        : base(message, innerException)
    {
        Code = code;
    }
}