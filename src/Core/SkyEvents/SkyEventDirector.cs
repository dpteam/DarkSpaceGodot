using System;
using System.Collections.Generic;

namespace DarkSpace.Core.SkyEvents;

/// <summary>
/// Покадровый директор событий неба: держит текущее расписание, двигает его окнами и сообщает,
/// что началось/закончилось/видно сейчас.
/// </summary>
/// <remarks>
/// <para>
/// Директор не меняет мир и не пишет в снимок: это презентационный слой над
/// <see cref="SkyEventPlanner"/>. Расписание пересобирается детерминированно от глобальной сетки
/// окон, поэтому два директора с одним контекстом в один и тот же момент дают одинаковый результат
/// независимо от истории вызовов.
/// </para>
/// <para>
/// Смена планеты/системы/места наблюдения — новый директор (или <see cref="Reset"/>): контекст
/// фиксируется на высадку, а не пересчитывается каждый кадр.
/// </para>
/// </remarks>
public sealed class SkyEventDirector
{
    private SkyEventPlanetContext _context;
    private SkyEventPlanConfig _config;
    private SkyEventPlan _plan;
    private IReadOnlyList<SkyEventInstance> _active = Array.Empty<SkyEventInstance>();
    private double _clock;

    /// <summary>
    /// Создаёт директор для контекста планеты и строит первое расписание.
    /// </summary>
    /// <param name="context">Контекст планеты.</param>
    /// <param name="config">Настройки планировщика; <see langword="null"/> — по умолчанию.</param>
    /// <param name="simTime">Начальное игровое время, секунды.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="context"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если контекст/настройки/время некорректны.</exception>
    public SkyEventDirector(
        SkyEventPlanetContext context,
        SkyEventPlanConfig? config = null,
        double simTime = 0.0)
    {
        ArgumentNullException.ThrowIfNull(context);
        _config = config ?? SkyEventPlanConfig.Default;
        _context = context;
        _plan = BuildPlan(context, _config, simTime);
        _active = _plan.ActiveAt(simTime);
        _clock = simTime;
    }

    /// <summary>Текущий контекст планеты.</summary>
    public SkyEventPlanetContext Context => _context;

    /// <summary>Настройки планировщика.</summary>
    public SkyEventPlanConfig Config => _config;

    /// <summary>Текущее расписание.</summary>
    public SkyEventPlan Plan => _plan;

    /// <summary>Активные события на последний шаг.</summary>
    public IReadOnlyList<SkyEventInstance> Active => _active;

    /// <summary>Время последнего шага, секунды.</summary>
    public double Clock => _clock;

    /// <summary>Самое заметное активное событие на последний шаг.</summary>
    public SkyEventInstance? Primary => _plan.PrimaryAt(_clock);

    /// <summary>Ближайшее будущее событие относительно последнего шага.</summary>
    public SkyEventInstance? Next => _plan.NextAfter(_clock);

    /// <summary>Пересоздаёт директор для нового контекста (смена планеты/системы/места).</summary>
    /// <param name="context">Новый контекст планеты.</param>
    /// <param name="simTime">Текущее игровое время, секунды.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="context"/> равен <see langword="null"/>.</exception>
    public void Reset(SkyEventPlanetContext context, double simTime)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
        _plan = BuildPlan(context, _config, simTime);
        _active = _plan.ActiveAt(simTime);
        _clock = simTime;
    }

    /// <summary>Меняет настройки и пересобирает расписание на текущем времени.</summary>
    /// <param name="config">Новые настройки.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="config"/> равен <see langword="null"/>.</exception>
    public void Reconfigure(SkyEventPlanConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        config.Validate();
        _config = config;
        _plan = BuildPlan(_context, _config, _clock);
        _active = _plan.ActiveAt(_clock);
    }

    /// <summary>
    /// Продвигает директор на заданный момент времени и возвращает дельту состояния.
    /// </summary>
    /// <param name="simTime">Игровое время, секунды.</param>
    /// <returns>Начавшиеся/закончившиеся/активные события шага.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если время не конечно.</exception>
    public SkyEventStepResult Step(double simTime)
    {
        if (!double.IsFinite(simTime))
        {
            throw new ArgumentOutOfRangeException(nameof(simTime), simTime, "Время должно быть конечным.");
        }

        bool replanned = false;
        if (simTime < _plan.Window.StartSeconds || simTime >= _plan.Window.StartSeconds + _config.WindowSeconds)
        {
            _plan = BuildPlan(_context, _config, simTime);
            replanned = true;
        }

        IReadOnlyList<SkyEventInstance> active = _plan.ActiveAt(simTime);
        IReadOnlyList<SkyEventInstance> started = Difference(active, _active);
        IReadOnlyList<SkyEventInstance> ended = Difference(_active, active);
        _active = active;
        _clock = simTime;
        return new SkyEventStepResult(simTime, started, ended, active, _plan.PrimaryAt(simTime), replanned);
    }

    /// <summary>Снимок самого заметного активного события для HUD (или <see langword="null"/>).</summary>
    /// <param name="simTime">Игровое время, секунды.</param>
    public SkyEventSnapshot? PrimarySnapshot(double simTime)
        => _plan.PrimaryAt(simTime)?.ToSnapshot(simTime);

    /// <summary>Первый активный/будущий снимок события для HUD: сначала активные, затем ближайшее.</summary>
    /// <param name="simTime">Игровое время, секунды.</param>
    public SkyEventSnapshot? UpcomingSnapshot(double simTime)
    {
        SkyEventInstance? primary = _plan.PrimaryAt(simTime);
        SkyEventInstance? target = primary ?? _plan.NextAfter(simTime);
        return target?.ToSnapshot(simTime);
    }

    private static SkyEventPlan BuildPlan(SkyEventPlanetContext context, SkyEventPlanConfig config, double simTime)
    {
        if (!double.IsFinite(simTime))
        {
            throw new ArgumentOutOfRangeException(nameof(simTime), simTime, "Время должно быть конечным.");
        }

        // Окно в две длины: одна полная «текущая» и запас вперёд, чтобы подсказка «дальше»
        // не пропадала в конце окна. Начало выровнено по сетке окон — план не зависит от истории.
        SkyEventWindow aligned = SkyEventWindow.Aligned(simTime, config.WindowSeconds);
        var window = new SkyEventWindow(aligned.StartSeconds, aligned.EndSeconds + config.WindowSeconds);
        return SkyEventPlanner.Plan(context, window, config);
    }

    private static IReadOnlyList<SkyEventInstance> Difference(
        IReadOnlyList<SkyEventInstance> left,
        IReadOnlyList<SkyEventInstance> right)
    {
        if (left.Count == 0)
        {
            return Array.Empty<SkyEventInstance>();
        }

        var result = new List<SkyEventInstance>(left.Count);
        for (int i = 0; i < left.Count; i++)
        {
            SkyEventInstance candidate = left[i];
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