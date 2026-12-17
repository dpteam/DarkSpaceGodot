using System;
using System.Collections.Generic;
using System.IO;

namespace DarkSpace.Core.CosmicEvents;

/// <summary>
/// Директор случайных космических событий: держит текущее расписание, двигает его по игровым
/// часам, ведёт журнал и сохраняет состояние.
/// </summary>
/// <remarks>
/// <para>
/// Директор не меняет мир и не пишет в снимок: это автономный слой A-Life над
/// <see cref="CosmicEventPlanner"/>. Расписание пересобирается детерминированно от глобальной
/// сетки окон, поэтому два директора с одним сидом, регионом и моментом времени дают одинаковый
/// результат независимо от истории вызовов.
/// </para>
/// <para>
/// Смена региона/наблюдателя — новый план; глобальный поток событий при этом не меняется.
/// В сохранении лежат часы, привязка и журнал; активные и будущие события выводятся из сида.
/// </para>
/// </remarks>
public sealed class CosmicEventDirector
{
    private readonly ulong _worldSeed;
    private readonly CosmicEventLog _log = new();
    private CosmicEventPlanConfig _config;
    private CosmicEventRegion? _region;
    private CosmicEventAddress? _observer;
    private CosmicEventPlan _plan;
    private IReadOnlyList<CosmicEventInstance> _active = Array.Empty<CosmicEventInstance>();
    private long _clockSecond;
    private long _plannedTotal;
    private long _observedTotal;

    /// <summary>
    /// Создаёт директор и строит первое расписание.
    /// </summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="config">Настройки планировщика; <see langword="null"/> — по умолчанию.</param>
    /// <param name="startSecond">Стартовое игровое время (≥ 0).</param>
    /// <param name="region">Регион локальных событий или <see langword="null"/>.</param>
    /// <param name="observer">Адрес наблюдателя или <see langword="null"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если время или настройки некорректны.</exception>
    public CosmicEventDirector(
        ulong worldSeed,
        CosmicEventPlanConfig? config = null,
        long startSecond = 0,
        CosmicEventRegion? region = null,
        CosmicEventAddress? observer = null)
    {
        if (startSecond < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(startSecond), startSecond, "Стартовое время не может быть отрицательным.");
        }

        _worldSeed = worldSeed;
        _config = config ?? CosmicEventPlanConfig.Default;
        _config.Validate();
        _region = region;
        _observer = observer;
        _clockSecond = startSecond;
        _plan = BuildPlan(startSecond);
        _plannedTotal = _plan.Count;
        _active = _plan.ActiveAt(startSecond);
    }

    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed => _worldSeed;

    /// <summary>Настройки планировщика.</summary>
    public CosmicEventPlanConfig Config => _config;

    /// <summary>Регион локальных событий или <see langword="null"/>.</summary>
    public CosmicEventRegion? Region => _region;

    /// <summary>Адрес наблюдателя или <see langword="null"/>.</summary>
    public CosmicEventAddress? Observer => _observer;

    /// <summary>Текущее расписание.</summary>
    public CosmicEventPlan Plan => _plan;

    /// <summary>Активные события на последний шаг.</summary>
    public IReadOnlyList<CosmicEventInstance> Active => _active;

    /// <summary>Время последнего шага, игровые секунды.</summary>
    public long ClockSecond => _clockSecond;

    /// <summary>Самое заметное активное событие на последний шаг.</summary>
    public CosmicEventInstance? Primary => _plan.PrimaryAt(_clockSecond);

    /// <summary>Ближайшее будущее событие относительно последнего шага.</summary>
    public CosmicEventInstance? Next => _plan.NextAfter(_clockSecond);

    /// <summary>Журнал наблюдений.</summary>
    public CosmicEventLog Log => _log;

    /// <summary>Сколько событий было запланировано за всё время (с пересборками).</summary>
    public long PlannedTotal => _plannedTotal;

    /// <summary>Сколько событий наблюдалось за всё время.</summary>
    public long ObservedTotal => _observedTotal;

    /// <summary>Будущие события плана после текущего часа (в порядке начала).</summary>
    public IReadOnlyList<CosmicEventInstance> Queue
    {
        get
        {
            var result = new List<CosmicEventInstance>(Math.Min(_plan.Count, 16));
            for (int i = 0; i < _plan.Events.Count; i++)
            {
                CosmicEventInstance item = _plan.Events[i];
                if (item.StartSecond > _clockSecond)
                {
                    result.Add(item);
                }
            }

            return result;
        }
    }

    /// <summary>
    /// Строит расписание для произвольного окна с текущими регионом и наблюдателем.
    /// </summary>
    /// <param name="window">Окно времени.</param>
    public CosmicEventPlan PlanWindow(CosmicEventWindow window)
        => CosmicEventPlanner.Plan(_worldSeed, window, _config, _region, _observer);

    /// <summary>Меняет адрес наблюдателя и пересобирает расписание на текущем времени.</summary>
    /// <param name="observer">Новый наблюдатель или <see langword="null"/>.</param>
    public void SetObserver(CosmicEventAddress? observer)
    {
        _observer = observer;
        Rebuild(_clockSecond);
    }

    /// <summary>Меняет регион локальных событий и пересобирает расписание на текущем времени.</summary>
    /// <param name="region">Новый регион или <see langword="null"/>.</param>
    public void SetRegion(CosmicEventRegion? region)
    {
        _region = region;
        Rebuild(_clockSecond);
    }

    /// <summary>Меняет настройки и пересобирает расписание на текущем времени.</summary>
    /// <param name="config">Новые настройки.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="config"/> равен <see langword="null"/>.</exception>
    public void Reconfigure(CosmicEventPlanConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        config.Validate();
        _config = config;
        Rebuild(_clockSecond);
    }

    /// <summary>
    /// Продвигает директор на заданный момент времени и возвращает дельту состояния.
    /// </summary>
    /// <param name="second">Новое игровое время (≥ 0).</param>
    /// <returns>Начавшиеся/закончившиеся/активные события шага.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если время отрицательно.</exception>
    public CosmicEventStepResult Step(long second)
    {
        if (second < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(second), second, "Время не может быть отрицательным.");
        }

        bool replanned = false;
        if (second < _plan.Window.StartSecond
            || second >= _plan.Window.StartSecond + _plan.Window.DurationSeconds)
        {
            Rebuild(second);
            replanned = true;
        }

        IReadOnlyList<CosmicEventInstance> newActive = _plan.ActiveAt(second);
        IReadOnlyList<CosmicEventInstance> started = Difference(newActive, _active);
        IReadOnlyList<CosmicEventInstance> ended = Difference(_active, newActive);
        long from = _clockSecond;
        _active = newActive;
        _clockSecond = second;
        return new CosmicEventStepResult(
            from,
            second,
            started,
            ended,
            newActive,
            _plan.PrimaryAt(second),
            _plan.NextAfter(second),
            replanned);
    }

    /// <summary>
    /// Строит наблюдение события из текущего адреса наблюдателя и записывает его в журнал.
    /// </summary>
    /// <param name="instance">Событие.</param>
    /// <param name="second">Момент наблюдения, игровые секунды.</param>
    /// <returns>Наблюдение или <see langword="null"/>, если наблюдатель не задан или каналов нет.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="instance"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если время отрицательно.</exception>
    public CosmicEventObservation? Observe(CosmicEventInstance instance, long second)
    {
        ArgumentNullException.ThrowIfNull(instance);
        if (second < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(second), second, "Время не может быть отрицательным.");
        }

        if (_observer == null)
        {
            return null;
        }

        CosmicEventObservation observation = CosmicEventObservation.Build(
            instance,
            _observer,
            second,
            _config.InstrumentRangeLy,
            _config.SkyRangeLy);
        if (!observation.HasAnyChannel)
        {
            return null;
        }

        if (_log.Record(instance, observation, second))
        {
            _observedTotal++;
        }

        return observation;
    }

    /// <summary>Записывает наблюдение в журнал (для внешних источников/новостей).</summary>
    /// <param name="instance">Событие.</param>
    /// <param name="observation">Наблюдение.</param>
    /// <param name="second">Момент записи, игровые секунды.</param>
    /// <returns><see langword="true"/>, если запись добавлена впервые.</returns>
    /// <exception cref="ArgumentNullException">Если аргументы равны <see langword="null"/>.</exception>
    public bool RecordObservation(
        CosmicEventInstance instance,
        CosmicEventObservation observation,
        long second)
    {
        ArgumentNullException.ThrowIfNull(instance);
        ArgumentNullException.ThrowIfNull(observation);
        if (_log.Record(instance, observation, second))
        {
            _observedTotal++;
            return true;
        }

        return false;
    }

    /// <summary>Захватывает сохраняемое состояние директора.</summary>
    public CosmicEventState CaptureSave()
        => CosmicEventState.Create(
            _worldSeed,
            _clockSecond,
            _region,
            _observer,
            _log,
            _plannedTotal,
            _observedTotal);

    /// <summary>Сериализует состояние директора в детерминированный JSON.</summary>
    public string WriteState() => CosmicEventState.ToJson(CaptureSave());

    /// <summary>Восстанавливает состояние директора из DTO с полной валидацией.</summary>
    /// <param name="state">Состояние.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если состояние повреждено или несовместимо.</exception>
    public void RestoreFromSave(CosmicEventState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (state.SchemaVersion != CosmicEventState.CurrentSchemaVersion)
        {
            throw new InvalidDataException($"Неподдерживаемая версия схемы космических событий: {state.SchemaVersion}.");
        }

        if (state.ContentVersion != CosmicEventSeeds.ContentVersion
            || state.RulesetVersion != CosmicEventSeeds.RulesetVersion)
        {
            throw new InvalidDataException("Версии контента/правил космических событий не совпадают.");
        }

        if (state.WorldSeed != _worldSeed)
        {
            throw new InvalidDataException("Мировой сид сохранения космических событий не совпадает.");
        }

        if (state.ClockSecond < 0 || state.PlannedTotal < 0 || state.ObservedTotal < 0)
        {
            throw new InvalidDataException("Некорректные часы/счётчики космических событий в сохранении.");
        }

        if (state.Log == null || state.Log.Count > CosmicEventState.MaxLogEntries)
        {
            throw new InvalidDataException("Журнал космических событий превышает лимит или отсутствует.");
        }

        CosmicEventRegion? region = null;
        if (state.Region != null && (!state.Region.TryToRegion(out region) || region == null))
        {
            throw new InvalidDataException("Некорректный регион в сохранении космических событий.");
        }

        CosmicEventAddress? observer = null;
        if (state.Observer != null && (!state.Observer.TryToAddress(out observer) || observer == null))
        {
            throw new InvalidDataException("Некорректный наблюдатель в сохранении космических событий.");
        }

        var entries = new List<CosmicEventLogEntry>(state.Log.Count);
        foreach (CosmicEventLogEntryData? data in state.Log)
        {
            if (data == null || !data.TryToEntry(out CosmicEventLogEntry? entry) || entry == null)
            {
                throw new InvalidDataException("Некорректная запись журнала космических событий.");
            }

            entries.Add(entry);
        }

        _region = region;
        _observer = observer;
        _clockSecond = state.ClockSecond;
        _plannedTotal = state.PlannedTotal;
        _observedTotal = state.ObservedTotal;
        _log.Restore(entries);
        Rebuild(_clockSecond, countPlan: false);
    }

    /// <summary>Восстанавливает директора из JSON, созданного <see cref="WriteState"/>.</summary>
    /// <param name="json">JSON состояния.</param>
    /// <param name="config">Настройки планировщика; <see langword="null"/> — по умолчанию.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON повреждён или состояние несовместимо.</exception>
    public static CosmicEventDirector ReadState(string json, CosmicEventPlanConfig? config = null)
    {
        ArgumentNullException.ThrowIfNull(json);
        CosmicEventState state = CosmicEventState.FromJson(json);
        var director = new CosmicEventDirector(state.WorldSeed, config, Math.Max(0L, state.ClockSecond));
        director.RestoreFromSave(state);
        return director;
    }

    private void Rebuild(long atSecond, bool countPlan = true)
    {
        _plan = BuildPlan(atSecond);
        _active = _plan.ActiveAt(atSecond);
        if (countPlan)
        {
            _plannedTotal += _plan.Count;
        }
    }

    private CosmicEventPlan BuildPlan(long atSecond)
    {
        long planWindow = Math.Min(_config.WindowSeconds * 2L, CosmicEventPlanConfig.MaxWindowSeconds);
        CosmicEventWindow aligned = CosmicEventWindow.Aligned(atSecond, planWindow);
        return CosmicEventPlanner.Plan(_worldSeed, aligned, _config, _region, _observer);
    }

    private static IReadOnlyList<CosmicEventInstance> Difference(
        IReadOnlyList<CosmicEventInstance> left,
        IReadOnlyList<CosmicEventInstance> right)
    {
        if (left.Count == 0)
        {
            return Array.Empty<CosmicEventInstance>();
        }

        var result = new List<CosmicEventInstance>(left.Count);
        for (int i = 0; i < left.Count; i++)
        {
            CosmicEventInstance candidate = left[i];
            bool found = false;
            for (int j = 0; j < right.Count; j++)
            {
                if (right[j].Id == candidate.Id)
                {
                    found = true;
                    break;
                }
            }

            if (!found)
            {
                result.Add(candidate);
            }
        }

        return result;
    }
}
