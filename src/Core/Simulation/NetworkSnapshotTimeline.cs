using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Simulation;

/// <summary>
/// Jitter-буфер сетевых снимков для клиента listen-server: хранит последние снимки хоста
/// (20 Гц) с локальным временем получения и выдаёт пару для интерполяции представления.
/// </summary>
/// <remarks>
/// <para>
/// Чистая логика без зависимости от Godot: используется сценой полёта
/// (<c>SystemFlightView</c>) и покрыта unit-тестами. Симуляция здесь не считается — только
/// выбор <c>prev/curr</c> и <c>alpha</c> по серверному времени.
/// </para>
/// <para>
/// Оценка серверного времени: <c>latest.SimTime + (now − latest.Arrival)</c>. Время рендера
/// отстаёт на <see cref="InterpolationDelaySeconds"/> (по умолчанию 120 мс — 2–3 интервала
/// 20 Гц), чтобы перекрывать джиттер сети. При недостатке данных сэмпл прижимается к последнему
/// снимку (без визуальной экстраполяции «сквозь планету»), но не дальше
/// <see cref="MaxExtrapolationSeconds"/>.
/// </para>
/// <para>
/// Разрывом считаются смена мира/системы/смены (NextRun), регресс тика и слишком большой скачок
/// времени: буфер сбрасывается, следующий снимок применяется мгновенно. Разница тиков
/// <c>&gt; 1</c> (20 Гц = 3 тика) разрывом не является.
/// </para>
/// </remarks>
public sealed class NetworkSnapshotTimeline
{
    /// <summary>Ёмкость буфера по умолчанию (16 снимков ≈ 0.8 с при 20 Гц).</summary>
    public const int DefaultCapacity = 16;

    /// <summary>Задержка интерполяции по умолчанию, секунды (2–3 интервала 20 Гц).</summary>
    public const double DefaultInterpolationDelaySeconds = 0.12;

    /// <summary>Максимальное отставание при опустошении буфера, секунды.</summary>
    public const double MaxExtrapolationSeconds = 0.25;

    private readonly List<Entry> _buffer;
    private readonly int _capacity;

    /// <summary>
    /// Создаёт буфер.
    /// </summary>
    /// <param name="capacity">Максимум хранимых снимков (не меньше 2).</param>
    /// <param name="interpolationDelaySeconds">Задержка интерполяции, секунды.</param>
    /// <exception cref="ArgumentOutOfRangeException">Некорректная ёмкость или задержка.</exception>
    public NetworkSnapshotTimeline(int capacity = DefaultCapacity, double interpolationDelaySeconds = DefaultInterpolationDelaySeconds)
    {
        if (capacity < 2)
        {
            throw new ArgumentOutOfRangeException(nameof(capacity), capacity, "Ёмкость буфера должна быть не меньше 2.");
        }

        if (!double.IsFinite(interpolationDelaySeconds) || interpolationDelaySeconds < 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(interpolationDelaySeconds), interpolationDelaySeconds, "Задержка должна быть конечной и неотрицательной.");
        }

        _capacity = capacity;
        _buffer = new List<Entry>(capacity);
        InterpolationDelaySeconds = interpolationDelaySeconds;
    }

    /// <summary>Задержка интерполяции, секунды.</summary>
    public double InterpolationDelaySeconds { get; set; }

    /// <summary>Количество снимков в буфере.</summary>
    public int Count => _buffer.Count;

    /// <summary>Последний принятый снимок или <see langword="null"/>.</summary>
    public SimulationSnapshot? Latest => _buffer.Count > 0 ? _buffer[^1].Snapshot : null;

    /// <summary>Локальное время получения последнего снимка (секунды монотонного таймера).</summary>
    public double LatestArrivalSeconds => _buffer.Count > 0 ? _buffer[^1].ArrivalSeconds : 0.0;

    /// <summary>Очищает буфер (смена сцены/мира, разрыв соединения).</summary>
    public void Reset() => _buffer.Clear();

    /// <summary>
    /// Добавляет снимок с локальным временем получения.
    /// </summary>
    /// <param name="snapshot">Снимок хоста.</param>
    /// <param name="receivedAtSeconds">Монотонное локальное время получения (секунды).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="snapshot"/> равен <see langword="null"/>.</exception>
    public void Add(SimulationSnapshot snapshot, double receivedAtSeconds)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        if (!double.IsFinite(receivedAtSeconds))
        {
            receivedAtSeconds = LatestArrivalSeconds;
        }

        if (_buffer.Count > 0)
        {
            Entry last = _buffer[^1];
            if (IsNewEpoch(last.Snapshot, snapshot))
            {
                _buffer.Clear();
            }
            else if (snapshot.Tick <= last.Snapshot.Tick
                || snapshot.SimTime <= last.Snapshot.SimTime
                || snapshot.SimTime - last.Snapshot.SimTime > 2.0)
            {
                // Устаревший/дублированный кадр или слишком длинный провал связи — буфер не трогаем.
                return;
            }
        }

        _buffer.Add(new Entry(snapshot, receivedAtSeconds));
        while (_buffer.Count > _capacity)
        {
            _buffer.RemoveAt(0);
        }
    }

    /// <summary>
    /// Выбирает пару снимков и долю интерполяции для отрисовки на момент <paramref name="nowSeconds"/>.
    /// </summary>
    /// <param name="nowSeconds">Текущее монотонное локальное время (секунды).</param>
    /// <param name="previous">Предыдущий снимок пары.</param>
    /// <param name="current">Текущий снимок пары.</param>
    /// <param name="alpha">Доля интервала [0, 1].</param>
    /// <returns><see langword="false"/>, если данных ещё нет.</returns>
    public bool TrySample(
        double nowSeconds,
        out SimulationSnapshot previous,
        out SimulationSnapshot current,
        out double alpha)
    {
        previous = null!;
        current = null!;
        alpha = 1.0;
        if (_buffer.Count == 0)
        {
            return false;
        }

        Entry first = _buffer[0];
        Entry last = _buffer[^1];
        if (!double.IsFinite(nowSeconds))
        {
            nowSeconds = last.ArrivalSeconds;
        }

        double elapsed = Math.Clamp(nowSeconds - last.ArrivalSeconds, 0.0, MaxExtrapolationSeconds);
        double renderTime = last.Snapshot.SimTime + elapsed - Math.Max(0.0, InterpolationDelaySeconds);

        if (renderTime <= first.Snapshot.SimTime || _buffer.Count == 1)
        {
            previous = first.Snapshot;
            current = _buffer.Count > 1 ? _buffer[1].Snapshot : first.Snapshot;
            alpha = 0.0;
            return true;
        }

        if (renderTime >= last.Snapshot.SimTime)
        {
            previous = last.Snapshot;
            current = last.Snapshot;
            alpha = 1.0;
            return true;
        }

        for (int i = _buffer.Count - 1; i > 0; i--)
        {
            Entry a = _buffer[i - 1];
            Entry b = _buffer[i];
            if (renderTime < a.Snapshot.SimTime)
            {
                continue;
            }

            previous = a.Snapshot;
            current = b.Snapshot;
            double span = b.Snapshot.SimTime - a.Snapshot.SimTime;
            alpha = span > 1e-9 ? Math.Clamp((renderTime - a.Snapshot.SimTime) / span, 0.0, 1.0) : 1.0;
            return true;
        }

        previous = first.Snapshot;
        current = _buffer.Count > 1 ? _buffer[1].Snapshot : first.Snapshot;
        alpha = 0.0;
        return true;
    }

    /// <summary>
    /// Возвращает время с последнего полученного снимка (секунды) — индикатор «связь с хостом…».
    /// </summary>
    /// <param name="nowSeconds">Текущее монотонное локальное время.</param>
    /// <returns>Возраст последнего снимка; <see cref="double.PositiveInfinity"/> при пустом буфере.</returns>
    public double SnapshotAgeSeconds(double nowSeconds)
    {
        if (_buffer.Count == 0 || !double.IsFinite(nowSeconds))
        {
            return double.PositiveInfinity;
        }

        return Math.Max(0.0, nowSeconds - _buffer[^1].ArrivalSeconds);
    }

    private static bool IsNewEpoch(SimulationSnapshot previous, SimulationSnapshot current)
        => previous.WorldSeed != current.WorldSeed
            || previous.GalaxyIndex != current.GalaxyIndex
            || previous.SystemIndex != current.SystemIndex
            || previous.Run.RunIndex != current.Run.RunIndex;

    private readonly record struct Entry(SimulationSnapshot Snapshot, double ArrivalSeconds);
}
