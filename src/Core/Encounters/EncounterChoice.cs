namespace DarkSpace.Core.Encounters;

/// <summary>
/// Вариант выбора игрока для конкретного экземпляра встречи (данные для UI/сети).
/// </summary>
/// <param name="Index">Порядковый индекс варианта в списке выборов экземпляра.</param>
/// <param name="Id">Стабильный идентификатор варианта внутри типа встречи.</param>
/// <param name="Kind">Тип действия (сканировать, помочь, отступить, атаковать, торговать и т. д.).</param>
/// <param name="Text">Текст варианта для отображения.</param>
/// <param name="RiskBasisPoints">Оценка риска неблагоприятного исхода, базисные пункты 0..10000.</param>
public sealed record EncounterChoice(
    int Index,
    string Id,
    EncounterChoiceKind Kind,
    string Text,
    int RiskBasisPoints);
