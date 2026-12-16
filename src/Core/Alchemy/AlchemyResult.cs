using System.Collections.Generic;

namespace DarkSpace.Core.Alchemy;

/// <summary>
/// Результат алхимического опыта: успех/неудача, качество, побочные эффекты и расход реагентов.
/// </summary>
/// <remarks>
/// Отказ по условиям (температура, давление, катализатор, энергия, чистота) возвращается с
/// <see cref="AlchemyErrorCode"/> и пустыми <see cref="Consumed"/>: реагенты не тратятся.
/// Провал броска, побочный эффект и взрыв тратят реагенты, потому что опыт уже состоялся.
/// </remarks>
public sealed record AlchemyResult
{
    private static readonly IReadOnlyDictionary<AlchemyElement, int> NoConsumption =
        new Dictionary<AlchemyElement, int>(0);

    /// <summary>Опыт завершился успешно (полностью или частично).</summary>
    public bool IsSuccess { get; init; }

    /// <summary>Итог опыта.</summary>
    public AlchemyOutcome Outcome { get; init; }

    /// <summary>Типизированный код ошибки отказа или предупреждения.</summary>
    public AlchemyErrorCode ErrorCode { get; init; }

    /// <summary>Идентификатор сработавшего правила.</summary>
    public string? RuleId { get; init; }

    /// <summary>Идентификатор рецепта (для <see cref="AlchemyEngine.Craft"/>).</summary>
    public string? RecipeId { get; init; }

    /// <summary>Стихия-результат (для отказа — <see langword="null"/>).</summary>
    public AlchemyElement? OutputElement { get; init; }

    /// <summary>Качество результата 0..1.</summary>
    public double OutputQuality01 { get; init; }

    /// <summary>Количество единиц результата (0 при неудаче).</summary>
    public int OutputQuantity { get; init; }

    /// <summary>Риск побочного эффекта правила 0..1.</summary>
    public double Risk01 { get; init; }

    /// <summary>Бросок шанса успеха в базисных пунктах 0..9999.</summary>
    public int RollBasisPoints { get; init; }

    /// <summary>Давление взрыва, кПа (0 — взрыва не было).</summary>
    public double ExplosionPressureKPa { get; init; }

    /// <summary>Сработавшие побочные эффекты.</summary>
    public IReadOnlyList<string> SideEffectIds { get; init; } = System.Array.Empty<string>();

    /// <summary>Израсходованные реагенты.</summary>
    public IReadOnlyDictionary<AlchemyElement, int> Consumed { get; init; } = NoConsumption;

    /// <summary>Недостающие реагенты рецепта.</summary>
    public IReadOnlyList<AlchemyElement> MissingElements { get; init; } = System.Array.Empty<AlchemyElement>();

    /// <summary>Человекочитаемое сообщение для лога и UI.</summary>
    public string Message { get; init; } = string.Empty;

    /// <summary>Создаёт результат отказа по условиям, не расходующий реагенты.</summary>
    /// <param name="code">Код ошибки.</param>
    /// <param name="message">Сообщение.</param>
    /// <param name="ruleId">Идентификатор правила.</param>
    /// <param name="recipeId">Идентификатор рецепта.</param>
    public static AlchemyResult Reject(
        AlchemyErrorCode code,
        string message,
        string? ruleId = null,
        string? recipeId = null)
        => new()
        {
            IsSuccess = false,
            Outcome = AlchemyOutcome.Failure,
            ErrorCode = code,
            RuleId = ruleId,
            RecipeId = recipeId,
            Message = message,
        };
}