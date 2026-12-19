using System;
using System.Collections.Generic;
using DarkSpace.Core.CosmicEvents;

namespace DarkSpace.Core.ALife;

/// <summary>
/// Результат одного шага производного A-Life слоя космических событий.
/// </summary>
/// <param name="Enabled">Был ли слой включён.</param>
/// <param name="FromSecond">Секунда слоя до шага.</param>
/// <param name="ToSecond">Секунда слоя после шага.</param>
/// <param name="Started">Новые объявления, свет о которых дошёл на этом шаге.</param>
/// <param name="Ended">Идентификаторы событий, закончившихся на шаге.</param>
/// <param name="Active">События, активные на конец шага.</param>
/// <param name="NewsEnqueued">Сколько новых новостей поставлено в очередь.</param>
/// <param name="BudgetExhausted">Был ли сдвиг часов урезан лимитом слоя.</param>
public sealed record CosmicEventAlifeStepResult(
    bool Enabled,
    long FromSecond,
    long ToSecond,
    IReadOnlyList<CosmicEventAlifeAnnouncement> Started,
    IReadOnlyList<ulong> Ended,
    IReadOnlyList<CosmicEventInstance> Active,
    int NewsEnqueued,
    bool BudgetExhausted)
{
    /// <summary>Пустой результат для выключенного слоя.</summary>
    /// <param name="second">Текущая секунда слоя.</param>
    public static CosmicEventAlifeStepResult Disabled(long second)
        => new(
            false,
            second,
            second,
            Array.Empty<CosmicEventAlifeAnnouncement>(),
            Array.Empty<ulong>(),
            Array.Empty<CosmicEventInstance>(),
            0,
            false);
}