using System;

namespace DarkSpace.Core.ALife;

/// <summary>Режим часов A-Life.</summary>
public enum ALifeClockMode
{
    /// <summary>Целые игровые секунды, продвигаемые хостом через AdvanceTo/Advance(seconds).</summary>
    GameSeconds = 0,

    /// <summary>Время берётся из инъецированного UTC-источника (Func&lt;DateTime&gt;) и квантуется в целые секунды.</summary>
    RealTime = 1,
}

/// <summary>
/// Детерминированные часы A-Life: хранят только целые игровые секунды.
/// </summary>
/// <remarks>
/// Внутри класса нет вызовов <c>DateTime.Now</c>/<c>DateTime.UtcNow</c>: реальное время
/// передаётся снаружи (параметром или инъецированным провайдером), а логика оперирует
/// целыми секундами. Дробные остатки реального времени учитываются через тики UTC-якоря.
/// </remarks>
public sealed class ALifeClock
{
    /// <summary>Эпсилон для устойчивого floor при переводе <c>double</c> секунд в целые.</summary>
    public const double SimTimeEpsilon = 1e-9;

    private long _anchorUtcTicks;
    private bool _hasAnchor;

    /// <summary>Текущее игровое время в целых секундах (неотрицательное).</summary>
    public long Seconds { get; private set; }

    /// <summary>Режим часов.</summary>
    public ALifeClockMode Mode { get; }

    /// <summary>UTC-тики якоря реального времени (0, если якорь ещё не установлен).</summary>
    public long AnchorUtcTicks => _anchorUtcTicks;

    /// <summary>Установлен ли якорь реального времени.</summary>
    public bool HasAnchor => _hasAnchor;

    /// <summary>Создаёт часы с заданным стартовым временем и режимом.</summary>
    /// <param name="startSeconds">Стартовое игровое время, целые секунды (≥ 0).</param>
    /// <param name="mode">Режим часов.</param>
    /// <param name="realTimeAnchorUtc">Необязательный начальный UTC-якорь (для восстановления/тестов).</param>
    /// <exception cref="ArgumentOutOfRangeException">Если стартовое время отрицательное.</exception>
    public ALifeClock(
        long startSeconds = 0,
        ALifeClockMode mode = ALifeClockMode.GameSeconds,
        DateTime? realTimeAnchorUtc = null)
    {
        if (startSeconds < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(startSeconds), startSeconds, "Время не может быть отрицательным.");
        }

        Seconds = startSeconds;
        Mode = mode;
        if (realTimeAnchorUtc.HasValue)
        {
            _anchorUtcTicks = realTimeAnchorUtc.Value.Ticks;
            _hasAnchor = true;
        }
    }

    /// <summary>Переводит игровое время <c>SimTime</c> (double) в целые секунды: <c>floor(SimTime + ε)</c>.</summary>
    /// <param name="simTime">Время симуляции в секундах; NaN/отрицательные значения дают 0.</param>
    public static long FromSimTime(double simTime)
    {
        if (double.IsNaN(simTime) || simTime <= 0.0 || double.IsInfinity(simTime))
        {
            return 0;
        }

        double floored = Math.Floor(simTime + SimTimeEpsilon);
        return floored >= long.MaxValue ? long.MaxValue : (long)floored;
    }

    /// <summary>
    /// Вычисляет ограниченное офлайн-время между двумя UTC-моментами (инъецированными снаружи).
    /// </summary>
    /// <param name="savedUtc">Момент сохранения (UTC).</param>
    /// <param name="nowUtc">Текущий момент (UTC).</param>
    /// <param name="maxOfflineSeconds">Верхний предел, секунды (≥ 0).</param>
    /// <exception cref="ArgumentOutOfRangeException">Если <paramref name="maxOfflineSeconds"/> отрицателен.</exception>
    public static long ComputeOfflineSeconds(DateTime savedUtc, DateTime nowUtc, long maxOfflineSeconds)
    {
        if (maxOfflineSeconds < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxOfflineSeconds), maxOfflineSeconds, "Лимит не может быть отрицательным.");
        }

        long delta = (nowUtc.Ticks - savedUtc.Ticks) / TimeSpan.TicksPerSecond;
        if (delta <= 0)
        {
            return 0;
        }

        return Math.Min(delta, maxOfflineSeconds);
    }

    /// <summary>Продвигает часы вперёд до <paramref name="targetSecond"/> (назад не двигает).</summary>
    /// <returns>Сколько целых секунд добавлено.</returns>
    public long AdvanceTo(long targetSecond)
    {
        if (targetSecond <= Seconds)
        {
            return 0;
        }

        long delta = targetSecond - Seconds;
        Seconds = targetSecond;
        ShiftAnchorBySeconds(delta);
        return delta;
    }

    /// <summary>Продвигает игровые часы на целое число секунд из дробного значения (<c>floor(seconds + ε)</c>).</summary>
    /// <returns>Сколько целых секунд добавлено.</returns>
    public long AdvanceSeconds(double seconds)
    {
        if (double.IsNaN(seconds) || seconds <= 0.0 || double.IsInfinity(seconds))
        {
            return 0;
        }

        long whole = FromSimTime(seconds);
        if (whole <= 0)
        {
            return 0;
        }

        long target = Seconds > long.MaxValue - whole ? long.MaxValue : Seconds + whole;
        return AdvanceTo(target);
    }

    /// <summary>
    /// Продвигает часы по инъецированному UTC-моменту (режим <see cref="ALifeClockMode.RealTime"/>).
    /// Первый вызов только устанавливает якорь и возвращает 0. Дробные секунды накапливаются в якоре.
    /// </summary>
    /// <param name="utcNow">Текущий момент UTC (передаётся снаружи, не берётся из DateTime.Now).</param>
    /// <param name="maxSeconds">Максимальный шаг за вызов (при превышении якорь переносится на utcNow).</param>
    /// <returns>Сколько целых секунд добавлено.</returns>
    /// <exception cref="InvalidOperationException">Если часы не в режиме <see cref="ALifeClockMode.RealTime"/>.</exception>
    public long AdvanceRealTime(DateTime utcNow, long maxSeconds = long.MaxValue)
    {
        if (Mode != ALifeClockMode.RealTime)
        {
            throw new InvalidOperationException("AdvanceRealTime доступен только в режиме ALifeClockMode.RealTime.");
        }

        if (maxSeconds <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxSeconds), maxSeconds, "Максимальный шаг должен быть положительным.");
        }

        long ticks = utcNow.Ticks;
        if (!_hasAnchor)
        {
            _anchorUtcTicks = ticks;
            _hasAnchor = true;
            return 0;
        }

        long diffTicks = ticks - _anchorUtcTicks;
        if (diffTicks < TimeSpan.TicksPerSecond)
        {
            if (diffTicks < 0)
            {
                _anchorUtcTicks = ticks;
            }

            return 0;
        }

        long seconds = diffTicks / TimeSpan.TicksPerSecond;
        bool clamped = seconds > maxSeconds;
        if (clamped)
        {
            seconds = maxSeconds;
        }

        Seconds = Seconds > long.MaxValue - seconds ? long.MaxValue : Seconds + seconds;
        _anchorUtcTicks = clamped
            ? ticks
            : _anchorUtcTicks + (seconds * TimeSpan.TicksPerSecond);
        return seconds;
    }

    /// <summary>Восстанавливает состояние часов из сохранения (для DTO/миграций).</summary>
    /// <param name="seconds">Игровые секунды.</param>
    /// <param name="anchorUtcTicks">UTC-тики якоря.</param>
    /// <param name="hasAnchor">Был ли установлен якорь.</param>
    public void Restore(long seconds, long anchorUtcTicks, bool hasAnchor)
    {
        if (seconds < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(seconds), seconds, "Время не может быть отрицательным.");
        }

        Seconds = seconds;
        _anchorUtcTicks = anchorUtcTicks;
        _hasAnchor = hasAnchor;
    }

    private void ShiftAnchorBySeconds(long deltaSeconds)
    {
        if (!_hasAnchor || deltaSeconds == 0)
        {
            return;
        }

        _anchorUtcTicks += deltaSeconds * TimeSpan.TicksPerSecond;
    }
}
