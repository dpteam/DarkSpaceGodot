using System.Collections.Generic;

namespace DarkSpace.Core.CosmicEvents;

/// <summary>
/// Дельта одного шага директора космических событий: что началось, что закончилось и что активно.
/// </summary>
/// <param name="FromSecond">Часы директора до шага, игровые секунды.</param>
/// <param name="ToSecond">Часы директора после шага, игровые секунды.</param>
/// <param name="Started">Начавшиеся события.</param>
/// <param name="Ended">Закончившиеся события.</param>
/// <param name="Active">Активные события после шага.</param>
/// <param name="Primary">Самое заметное активное событие.</param>
/// <param name="Next">Ближайшее будущее событие.</param>
/// <param name="Replanned">Было ли расписание пересобрано на этом шаге.</param>
public readonly record struct CosmicEventStepResult(
    long FromSecond,
    long ToSecond,
    IReadOnlyList<CosmicEventInstance> Started,
    IReadOnlyList<CosmicEventInstance> Ended,
    IReadOnlyList<CosmicEventInstance> Active,
    CosmicEventInstance? Primary,
    CosmicEventInstance? Next,
    bool Replanned);
