using System.Collections.Generic;

namespace DarkSpace.Core.Shipyard;

/// <summary>Ошибка или предупреждение валидации сборки корабля.</summary>
/// <param name="Code">Код замечания.</param>
/// <param name="Message">Русское пояснение для игрока/журнала.</param>
/// <param name="ModuleId">Идентификатор связанного модуля, если есть.</param>
public sealed record ShipyardValidationIssue(
    ShipyardIssueCode Code,
    string Message,
    string? ModuleId = null);

/// <summary>Результат валидации сборки: ошибки (отказы) и предупреждения.</summary>
/// <param name="Errors">Ошибки, запрещающие сборку.</param>
/// <param name="Warnings">Некритичные предупреждения (перевес, дисбаланс и т.п.).</param>
public sealed record ShipyardValidationResult(
    IReadOnlyList<ShipyardValidationIssue> Errors,
    IReadOnlyList<ShipyardValidationIssue> Warnings)
{
    /// <summary>Истина, если ошибок нет.</summary>
    public bool IsValid => Errors.Count == 0;

    /// <summary>Истина, если есть хотя бы одно предупреждение.</summary>
    public bool HasWarnings => Warnings.Count > 0;
}

/// <summary>Результат операции сборки/замены/покраски над <see cref="ShipBuild"/>.</summary>
/// <param name="Accepted">Операция применена.</param>
/// <param name="Code">Код отказа или <see cref="ShipyardIssueCode.None"/> при успехе.</param>
/// <param name="Message">Русское сообщение (причина отказа или подтверждение).</param>
/// <param name="Warnings">Предупреждения итоговой сборки при успехе.</param>
public sealed record ShipyardOperationResult(
    bool Accepted,
    ShipyardIssueCode Code,
    string Message,
    IReadOnlyList<ShipyardValidationIssue> Warnings)
{
    /// <summary>Создаёт успешный результат операции.</summary>
    /// <param name="message">Подтверждение.</param>
    /// <param name="warnings">Предупреждения сборки.</param>
    public static ShipyardOperationResult Ok(string message, IReadOnlyList<ShipyardValidationIssue> warnings)
        => new(true, ShipyardIssueCode.None, message, warnings);

    /// <summary>Создаёт отказ операции без предупреждений.</summary>
    /// <param name="code">Код отказа.</param>
    /// <param name="message">Русская причина отказа.</param>
    public static ShipyardOperationResult Fail(ShipyardIssueCode code, string message)
        => new(false, code, message, System.Array.Empty<ShipyardValidationIssue>());
}

/// <summary>Полная оценка сборки: валидация и производные ТТХ (если сборка валидна).</summary>
/// <param name="Validation">Результат валидации с ошибками и предупреждениями.</param>
/// <param name="Stats">Производные характеристики или <see langword="null"/> при ошибках.</param>
public sealed record ShipyardEvaluation(
    ShipyardValidationResult Validation,
    ShipDerivedStats? Stats);
