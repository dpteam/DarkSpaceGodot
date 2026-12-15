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
/// Оценка серверного времени ведётся через сглаженное смещение <c>SimTime − Arrival</c>, а не
/// через жёсткий пересчёт от последнего снимка: при сетевом джиттеле (пакеты пришли пачкой или
/// с опозданием) время рендера не прыгает назад/вперёд, а плавно догоняет оценку. Время рендера
/// монотонно не убывает внутри эпохи, поэтому движение и камера не дёргаются на каждом снимке.
/// </para>
/// <para>
/// Разрывом считаются смена мира/системы/смены (NextRun), телепорт при стыковке (переход
/// <c>DockedStation false → true</c> или аномальный скачок позиции), регресс тика и слишком
/// большой скачок времени: буфер сбрасывается, следующий снимок применяется мгновенно.
/// Разница тиков <c>&gt; 1</c> (20 Гц = 3 тика) и обычная отстыковка разрывом не являются.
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

    /// <summary>Допуск на скачок позиции при поиске телепорта (без учёта скорости), единицы позиции.</summary>
    public const double TeleportPositionAllowance = 5.0;

    /// <summary>Множитель скорости при допуске на скачок позиции.</summary>
    public const double TeleportVelocityFactor = 2.0;

    /// <summary>Скорость плавной подстройки смещения часов, 1/с.</summary>
    public const double ClockResyncRate = 4.0;

    /// <summary>Порог, после которого смещение часов перебрасывается мгновенно, секунды.</summary>
    public const double ClockResyncThresholdSeconds = 0.5;

    private readonly List<Entry> _buffer;
    private readonly int _capacity;
    private bool _hasClockOffset;
    private double _clockOffsetSeconds;
    private bool _hasLastSample;
    private double _lastSampleNowSeconds;
    private bool _hasLastRenderTime;
    private double _lastRenderTimeSeconds;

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

    /// <summary>Очищает буфер (смена сцены/мир, разрыв соединения).</summary>
    public void Reset()
    {
        _buffer.Clear();
        ResetClockState();
    }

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
                ResetClockState();
            }
            else if (snapshot.Tick <= last.Snapshot.Tick
                || snapshot.SimTime <= last.Snapshot.SimTime
                || snapshot.SimTime - last.Snapshot.SimTime > 2.0)
            {
                // Устаревший/дублированный кадр или слишком длинный провал связи — буфер не трогаем.
                return;
            }
            else if (IsTeleport(last.Snapshot, snapshot))
            {
                // Стыковка/телепорт: не интерполируем сквозь разрыв — начинаем новую эпоху с нового снимка.
                _buffer.Clear();
                ResetClockState();
            }
        }

        _buffer.Add(new Entry(snapshot, receivedAtSeconds));
        while (_buffer.Count > _capacity)
        {
            _buffer.RemoveAt(0);
        }
    }

    /// <summary>
    /// Определяет, является ли переход между соседними снимками телепортом (стыковка или
    /// аномальный скачок позиции). Обычная отстыковка телепортом не считается.
    /// </summary>
    /// <param name="previous">Предыдущий снимок.</param>
    /// <param name="current">Следующий снимок.</param>
    /// <returns><see langword="true"/>, если интерполировать переход нельзя.</returns>
    public static bool IsTeleport(SimulationSnapshot previous, SimulationSnapshot current)
    {
        if (IsNewEpoch(previous, current))
        {
            return true;
        }

        if (!previous.DockedStation && current.DockedStation)
        {
            return true;
        }

        double dt = current.SimTime - previous.SimTime;
        if (!double.IsFinite(dt) || dt <= 0.0)
        {
            return false;
        }

        double jump = (current.Position - previous.Position).Length;
        double speed = Math.Max(previous.Velocity.Length, current.Velocity.Length);
        double maxStep = TeleportPositionAllowance + (TeleportVelocityFactor * speed * dt);
        return jump > maxStep;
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

        double targetOffset = last.Snapshot.SimTime - last.ArrivalSeconds;
        if (!_hasClockOffset)
        {
            _clockOffsetSeconds = targetOffset;
            _hasClockOffset = true;
            _lastSampleNowSeconds = nowSeconds;
            _hasLastSample = true;
            _hasLastRenderTime = false;
        }
        else
        {
            double elapsedSample = _hasLastSample ? Math.Max(0.0, nowSeconds - _lastSampleNowSeconds) : 0.0;
            _lastSampleNowSeconds = nowSeconds;
            _hasLastSample = true;
            double error = targetOffset - _clockOffsetSeconds;
            if (!double.IsFinite(error) || Math.Abs(error) > ClockResyncThresholdSeconds)
            {
                // Долгий простой/смена задержки сети: перебрасываем часы без плавного догона.
                _clockOffsetSeconds = targetOffset;
                _hasLastRenderTime = false;
            }
            else if (elapsedSample > 0.0)
            {
                _clockOffsetSeconds += error * (1.0 - Math.Exp(-ClockResyncRate * elapsedSample));
            }
        }

        double delay = Math.Max(0.0, InterpolationDelaySeconds);
        double renderTime = nowSeconds + _clockOffsetSeconds - delay;
        renderTime = Math.Min(renderTime, last.Snapshot.SimTime + MaxExtrapolationSeconds);
        if (_hasLastRenderTime && renderTime < _lastRenderTimeSeconds)
        {
            // Джиттер прихода не должен откатывать время рендера назад.
            renderTime = _lastRenderTimeSeconds;
        }

        _lastRenderTimeSeconds = renderTime;
        _hasLastRenderTime = true;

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

    private void ResetClockState()
    {
        _hasClockOffset = false;
        _clockOffsetSeconds = 0.0;
        _hasLastSample = false;
        _lastSampleNowSeconds = 0.0;
        _hasLastRenderTime = false;
        _lastRenderTimeSeconds = 0.0;
    }

    private static bool IsNewEpoch(SimulationSnapshot previous, SimulationSnapshot current)
        => previous.WorldSeed != current.WorldSeed
            || previous.GalaxyIndex != current.GalaxyIndex
            || previous.SystemIndex != current.SystemIndex
            || previous.Run.RunIndex != current.Run.RunIndex;

    private readonly record struct Entry(SimulationSnapshot Snapshot, double ArrivalSeconds);
}
