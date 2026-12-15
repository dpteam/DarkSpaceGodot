using System.Collections.Generic;

namespace DarkSpace.Core.Events;

/// <summary>
/// Активный экземпляр карты события, выданный директором в рамках смены.
/// </summary>
/// <param name="InstanceId">Монотонный номер экземпляра в смене (равен номеру розыгрыша).</param>
/// <param name="CardId">Идентификатор карты каталога.</param>
/// <param name="Title">Название карты.</param>
/// <param name="Category">Категория карты.</param>
/// <param name="Rarity">Редкость карты.</param>
/// <param name="Severity">Тяжесть карты.</param>
/// <param name="Location">Локация контекста, в которой карта была разыграна.</param>
/// <param name="DrawnAtSecond">Игровая секунда розыгрыша.</param>
/// <param name="ExpiresAtSecond">Секунда истечения окна выбора (включительно).</param>
/// <param name="TelegraphText">Текст телеги для HUD/ленты.</param>
/// <param name="Choices">Варианты выбора (из каталога).</param>
public sealed record EventInstance(
    long InstanceId,
    string CardId,
    string Title,
    EventCategory Category,
    EventRarity Rarity,
    EventSeverity Severity,
    EventLocation Location,
    long DrawnAtSecond,
    long ExpiresAtSecond,
    string TelegraphText,
    IReadOnlyList<EventChoiceDef> Choices)
{
    /// <summary>Длительность окна выбора в секундах.</summary>
    public int DurationSeconds => (int)(ExpiresAtSecond - DrawnAtSecond);
}
