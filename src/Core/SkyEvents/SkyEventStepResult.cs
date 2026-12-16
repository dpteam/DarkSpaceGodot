using System;
using System.Collections.Generic;

namespace DarkSpace.Core.SkyEvents;

/// <summary>
/// Результат шага директора неба: что началось, что закончилось и что видно сейчас.
/// </summary>
/// <param name="SimTime">Игровое время шага, секунды.</param>
/// <param name="Started">События, начавшиеся на этом шаге.</param>
/// <param name="Ended">События, закончившиеся на этом шаге.</param>
/// <param name="Active">Все активные события (в порядке начала).</param>
/// <param name="Primary">Самое заметное активное событие или <see langword="null"/>.</param>
/// <param name="Replanned">Пересобиралось ли расписание на этом шаге.</param>
public readonly record struct SkyEventStepResult(
    double SimTime,
    IReadOnlyList<SkyEventInstance> Started,
    IReadOnlyList<SkyEventInstance> Ended,
    IReadOnlyList<SkyEventInstance> Active,
    SkyEventInstance? Primary,
    bool Replanned);