using System.Collections.Generic;

namespace DarkSpace.Core.Station.Mega;

/// <summary>Результат валидации мега-плана станции.</summary>
public sealed class MegaStationValidationResult
{
    /// <summary>Создаёт результат с перечнем ошибок.</summary>
    /// <param name="errors">Ошибки; пустой список — валидно.</param>
    public MegaStationValidationResult(IReadOnlyList<string> errors)
    {
        Errors = errors;
    }

    /// <summary>Истина, если ошибок нет.</summary>
    public bool IsValid => Errors.Count == 0;

    /// <summary>Список ошибок (пустой, если валидно).</summary>
    public IReadOnlyList<string> Errors { get; }
}
