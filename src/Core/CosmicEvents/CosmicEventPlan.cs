using System;
using System.Collections.Generic;

namespace DarkSpace.Core.CosmicEvents;

/// <summary>
/// Готовое расписание космических событий для окна времени.
/// </summary>
/// <remarks>
/// План — неизменяемый снимок: список событий в порядке начала, настройки, регион и наблюдатель.
/// Он не хранится в <c>SimulationSnapshot</c> и не влияет на golden: это отдельный слой A-Life.
/// </remarks>
public sealed class CosmicEventPlan
{
    /// <summary>Создаёт план из подготовленного списка событий.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="window">Окно планирования.</param>
    /// <param name="config">Настройки.</param>
    /// <param name="region">Регион локальных событий или <see langword="null"/>.</param>
    /// <param name="observer">Адрес наблюдателя или <see langword="null"/>.</param>
    /// <param name="events">События в порядке начала.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="config"/> или <paramref name="events"/> равны <see langword="null"/>.</exception>
    public CosmicEventPlan(
        ulong worldSeed,
        CosmicEventWindow window,
        CosmicEventPlanConfig config,
        CosmicEventRegion? region,
        CosmicEventAddress? observer,
        IReadOnlyList<CosmicEventInstance> events)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(events);
        WorldSeed = worldSeed;
        Window = window;
        Config = config;
        Region = region;
        Observer = observer;
        Events = events;
    }

    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; }

    /// <summary>Окно планирования.</summary>
    public CosmicEventWindow Window { get; }

    /// <summary>Настройки планировщика.</summary>
    public CosmicEventPlanConfig Config { get; }

    /// <summary>Регион локальных событий или <see langword="null"/>.</summary>
    public CosmicEventRegion? Region { get; }

    /// <summary>Адрес наблюдателя или <see langword="null"/>.</summary>
    public CosmicEventAddress? Observer { get; }

    /// <summary>События в порядке начала.</summary>
    public IReadOnlyList<CosmicEventInstance> Events { get; }

    /// <summary>Число событий в плане.</summary>
    public int Count => Events.Count;

    /// <summary>Активные события в указанный момент.</summary>
    /// <param name="timeSecond">Игровое время, секунды.</param>
    public IReadOnlyList<CosmicEventInstance> ActiveAt(long timeSecond)
    {
        var result = new List<CosmicEventInstance>(Math.Min(Events.Count, 8));
        for (int i = 0; i < Events.Count; i++)
        {
            if (Events[i].IsActiveAt(timeSecond))
            {
                result.Add(Events[i]);
            }
        }

        return result.Count == 0 ? Array.Empty<CosmicEventInstance>() : result;
    }

    /// <summary>Самое заметное активное событие: по интенсивности, затем энергии и опасности.</summary>
    /// <param name="timeSecond">Игровое время, секунды.</param>
    public CosmicEventInstance? PrimaryAt(long timeSecond)
    {
        CosmicEventInstance? best = null;
        double bestIntensity = -1.0;
        for (int i = 0; i < Events.Count; i++)
        {
            CosmicEventInstance item = Events[i];
            if (!item.IsActiveAt(timeSecond))
            {
                continue;
            }

            double intensity = item.Intensity01(timeSecond);
            if (best == null
                || intensity > bestIntensity
                || (intensity == bestIntensity && item.EnergyMagnitude > best.EnergyMagnitude)
                || (intensity == bestIntensity && item.EnergyMagnitude == best.EnergyMagnitude && item.Id < best.Id))
            {
                best = item;
                bestIntensity = intensity;
            }
        }

        return best;
    }

    /// <summary>Ближайшее будущее событие после указанного момента.</summary>
    /// <param name="timeSecond">Игровое время, секунды.</param>
    public CosmicEventInstance? NextAfter(long timeSecond)
    {
        CosmicEventInstance? best = null;
        for (int i = 0; i < Events.Count; i++)
        {
            CosmicEventInstance item = Events[i];
            if (item.StartSecond <= timeSecond)
            {
                continue;
            }

            if (best == null
                || item.StartSecond < best.StartSecond
                || (item.StartSecond == best.StartSecond && item.Id < best.Id))
            {
                best = item;
            }
        }

        return best;
    }

    /// <summary>Найти событие по идентификатору.</summary>
    /// <param name="id">Идентификатор экземпляра.</param>
    public CosmicEventInstance? Find(ulong id)
    {
        for (int i = 0; i < Events.Count; i++)
        {
            if (Events[i].Id == id)
            {
                return Events[i];
            }
        }

        return null;
    }
}
