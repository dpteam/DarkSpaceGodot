using System;
using System.Collections.Generic;

namespace DarkSpace.Core.SkyEvents;

/// <summary>
/// Расписание событий неба для окна времени: только чтение, сортировка по началу.
/// </summary>
/// <remarks>
/// План — чистая функция от контекста планеты, настроек и окна. Он не хранит состояние и не
/// меняет мир: представление само решает, как показать уже начавшееся событие.
/// </remarks>
public sealed class SkyEventPlan
{
    /// <summary>Создаёт план из готового списка событий (список копируется и сортируется).</summary>
    /// <param name="context">Контекст планеты.</param>
    /// <param name="config">Настройки планировщика.</param>
    /// <param name="window">Окно планирования.</param>
    /// <param name="events">События плана (могут быть пустыми).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="events"/> равен <see langword="null"/>.</exception>
    public SkyEventPlan(
        SkyEventPlanetContext context,
        SkyEventPlanConfig config,
        SkyEventWindow window,
        IReadOnlyList<SkyEventInstance> events)
    {
        ArgumentNullException.ThrowIfNull(events);
        Context = context;
        Config = config;
        Window = window;
        var ordered = new List<SkyEventInstance>(events);
        ordered.Sort(static (left, right) =>
        {
            int byStart = left.StartSeconds.CompareTo(right.StartSeconds);
            return byStart != 0 ? byStart : left.Id.CompareTo(right.Id);
        });
        Events = ordered;
    }

    /// <summary>Контекст планеты, для которого построен план.</summary>
    public SkyEventPlanetContext Context { get; }

    /// <summary>Настройки, с которыми построен план.</summary>
    public SkyEventPlanConfig Config { get; }

    /// <summary>Окно планирования.</summary>
    public SkyEventWindow Window { get; }

    /// <summary>События плана в порядке начала.</summary>
    public IReadOnlyList<SkyEventInstance> Events { get; }

    /// <summary>Количество событий в плане.</summary>
    public int Count => Events.Count;

    /// <summary>Содержит ли окно плана заданный момент.</summary>
    /// <param name="timeSeconds">Игровое время, секунды.</param>
    public bool Covers(double timeSeconds) => Window.Contains(timeSeconds);

    /// <summary>Пустой план для окна (когда событие невозможно в принципе).</summary>
    /// <param name="context">Контекст планеты.</param>
    /// <param name="config">Настройки.</param>
    /// <param name="window">Окно.</param>
    public static SkyEventPlan Empty(SkyEventPlanetContext context, SkyEventPlanConfig config, SkyEventWindow window)
        => new(context, config, window, Array.Empty<SkyEventInstance>());

    /// <summary>Возвращает активные в заданный момент события (в порядке начала).</summary>
    /// <param name="timeSeconds">Игровое время, секунды.</param>
    public IReadOnlyList<SkyEventInstance> ActiveAt(double timeSeconds)
    {
        if (!double.IsFinite(timeSeconds) || Events.Count == 0)
        {
            return Array.Empty<SkyEventInstance>();
        }

        var active = new List<SkyEventInstance>(2);
        for (int i = 0; i < Events.Count; i++)
        {
            SkyEventInstance item = Events[i];
            if (item.StartSeconds > timeSeconds)
            {
                break;
            }

            if (item.IsActiveAt(timeSeconds))
            {
                active.Add(item);
            }
        }

        return active;
    }

    /// <summary>
    /// Самое заметное активное событие: сначала опасность, затем редкость, затем интенсивность.
    /// </summary>
    /// <param name="timeSeconds">Игровое время, секунды.</param>
    public SkyEventInstance? PrimaryAt(double timeSeconds)
    {
        IReadOnlyList<SkyEventInstance> active = ActiveAt(timeSeconds);
        SkyEventInstance? best = null;
        double bestScore = double.NegativeInfinity;
        for (int i = 0; i < active.Count; i++)
        {
            SkyEventInstance item = active[i];
            double score = (item.DangerLevel * 1000.0)
                + ((int)item.Rarity * 100.0)
                + (item.IntensityAt(timeSeconds) * 10.0)
                + item.Brightness;
            if (score > bestScore)
            {
                bestScore = score;
                best = item;
            }
        }

        return best;
    }

    /// <summary>Ближайшее событие, которое начнётся строго позже заданного момента.</summary>
    /// <param name="timeSeconds">Игровое время, секунды.</param>
    public SkyEventInstance? NextAfter(double timeSeconds)
    {
        if (!double.IsFinite(timeSeconds))
        {
            return null;
        }

        for (int i = 0; i < Events.Count; i++)
        {
            if (Events[i].StartSeconds > timeSeconds)
            {
                return Events[i];
            }
        }

        return null;
    }
}