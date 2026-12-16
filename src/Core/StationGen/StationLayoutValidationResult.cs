using System.Collections.Generic;

namespace DarkSpace.Core.StationGen;

/// <summary>Результат проверки планировки станции валидатором <see cref="StationLayoutValidator"/>.</summary>
public sealed class StationLayoutValidationResult
{
    private readonly IReadOnlyList<string> _errors;

    /// <summary>Создаёт результат проверки с заданным списком ошибок.</summary>
    /// <param name="errors">Список ошибок; пустой список означает валидную планировку.</param>
    public StationLayoutValidationResult(IReadOnlyList<string> errors)
    {
        _errors = errors;
    }

    /// <summary>Истина, если ошибок нет.</summary>
    public bool IsValid => _errors.Count == 0;

    /// <summary>Список ошибок в порядке обнаружения (пустой для валидной планировки).</summary>
    public IReadOnlyList<string> Errors => _errors;

    /// <summary>Краткое текстовое представление результата.</summary>
    public override string ToString()
        => IsValid ? "OK" : $"Ошибок: {_errors.Count}: {string.Join("; ", _errors)}";
}
