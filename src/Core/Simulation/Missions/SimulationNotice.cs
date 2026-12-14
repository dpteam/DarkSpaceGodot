namespace DarkSpace.Core.Simulation.Missions;

/// <summary>Важность/тон уведомления для ленты тостов UI.</summary>
public enum NoticeKind
{
    /// <summary>Нейтральная информация.</summary>
    Info = 0,

    /// <summary>Успешное действие или достижение.</summary>
    Success = 1,

    /// <summary>Предупреждение или отказ с причиной.</summary>
    Warning = 2,

    /// <summary>Опасность, провал, уничтожение.</summary>
    Danger = 3,
}

/// <summary>
/// Детерминированное уведомление ленты событий (data-only запись снимка).
/// </summary>
/// <param name="Id">Монотонный идентификатор уведомления в рамках симуляции (с 1).</param>
/// <param name="Kind">Важность/тон уведомления.</param>
/// <param name="Code">Стабильный машиночитаемый код события (например, <c>mission-accepted</c>).</param>
/// <param name="Text">Готовый текст на русском языке, не зависящий от текущей культуры.</param>
public sealed record SimulationNotice(
    long Id,
    NoticeKind Kind,
    string Code,
    string Text);
