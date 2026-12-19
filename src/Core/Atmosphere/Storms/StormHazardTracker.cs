using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Atmosphere.Storms;

/// <summary>
/// Курсор опасностей грозы: продвигает расписание разрядов и хранит окно недавних ударов,
/// чтобы HUD/камера получали урон, ослепление и предупреждения без пересчёта всей истории.
/// </summary>
/// <remarks>
/// Курсор детерминирован: та же последовательность <see cref="Advance"/> из того же сида даёт те же
/// разряды и те же <see cref="StormHazardSample"/>. Время назад (новая смена/площадка) сбрасывает
/// окно. Живёт в presentation-слое, снимок мира/digest/golden не затрагивает.
/// </remarks>
public sealed class StormHazardTracker
{
    private readonly StormProfile _profile;
    private readonly ulong _seed;
    private readonly bool _lowSpec;
    private readonly StormSchedule _schedule;
    private readonly List<LightningStrike> _recent = new(StormHazardModel.MaxStrikesInWindow);
    private double _lastTime;

    /// <summary>Создаёт курсор для профиля грозы и сида представления участка.</summary>
    /// <param name="visualSeed">Сид представления участка (планета + площадка).</param>
    /// <param name="profile">Профиль грозы (может быть <see cref="StormProfile.None"/>).</param>
    /// <param name="lowSpec">Щадящий режим: одна октава шума порывов.</param>
    public StormHazardTracker(ulong visualSeed, in StormProfile profile, bool lowSpec)
    {
        _profile = profile;
        _lowSpec = lowSpec;
        _seed = LightningTimeline.ScheduleSeed(visualSeed, profile);
        _schedule = new StormSchedule(_seed, profile);
    }

    /// <summary>Профиль грозы курсора.</summary>
    public StormProfile Profile => _profile;

    /// <summary>Сид расписания разрядов (совпадает с облачным слоем <c>StormSkyDeck</c>).</summary>
    public ulong Seed => _seed;

    /// <summary>Есть ли активная гроза.</summary>
    public bool Active => _profile.IsActive;

    /// <summary>Последнее обработанное модельное время, секунды.</summary>
    public double LastTimeSeconds => _lastTime;

    /// <summary>Время следующего разряда (∞ — не будет).</summary>
    public double NextStrikeTimeSeconds => _schedule.NextStrikeTimeSeconds;

    /// <summary>Окно недавних разрядов (по возрастанию времени).</summary>
    public IReadOnlyList<LightningStrike> RecentStrikes => _recent;

    /// <summary>Перезапускает курсор с заданного времени (новая смена/площадка).</summary>
    /// <param name="timeSeconds">Время старта, секунды.</param>
    public void Reset(double timeSeconds)
    {
        double start = double.IsFinite(timeSeconds) ? Math.Max(timeSeconds, 0.0) : 0.0;
        _lastTime = start;
        _recent.Clear();
        _schedule.Reset(start);
    }

    /// <summary>
    /// Продвигает расписание до <paramref name="timeSeconds"/> и запоминает выданные разряды.
    /// </summary>
    /// <param name="timeSeconds">Текущее модельное время, секунды.</param>
    /// <param name="maxWindowSeconds">Максимум обрабатываемого интервала (паузы обрезаются).</param>
    /// <param name="maxStrikes">Максимум разрядов за вызов.</param>
    public void Advance(double timeSeconds, double maxWindowSeconds = 8.0, int maxStrikes = 4)
    {
        if (!double.IsFinite(timeSeconds))
        {
            return;
        }

        double time = Math.Max(timeSeconds, 0.0);
        if (time < _lastTime)
        {
            Reset(time);
            return;
        }

        IReadOnlyList<LightningStrike> strikes = _schedule.Advance(time, maxWindowSeconds, maxStrikes);
        for (int i = 0; i < strikes.Count; i++)
        {
            _recent.Add(strikes[i]);
        }

        _lastTime = time;
        Prune(time);
    }

    /// <summary>Текущее воздействие грозы в заданном контексте.</summary>
    /// <param name="context">Высота/скорость/курс/укрытие/защита.</param>
    public StormHazardSample Sample(in StormHazardContext context)
    {
        double next = NextStrikeTimeSeconds;
        double secondsToNext = double.IsFinite(next)
            ? Math.Max(next - _lastTime, 0.0)
            : double.PositiveInfinity;
        return StormHazardModel.Sample(
            _profile,
            _seed,
            _lastTime,
            context,
            _recent,
            secondsToNext,
            _lowSpec);
    }

    private void Prune(double time)
    {
        while (_recent.Count > StormHazardModel.MaxStrikesInWindow)
        {
            _recent.RemoveAt(0);
        }

        while (_recent.Count > 0 && time - _recent[0].TimeSeconds > StormHazardModel.RecentStrikeMemorySeconds)
        {
            _recent.RemoveAt(0);
        }
    }
}