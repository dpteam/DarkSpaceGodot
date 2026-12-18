using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Replication;

/// <summary>
/// Точка потока шагов: шаг симуляции, номер передачи и значение.
/// </summary>
/// <typeparam name="T">Тип значения.</typeparam>
/// <remarks>
/// <see cref="Transmission"/> — монотонный номер передачи. Он нужен там, где поток собирается из
/// пакетов с разным временем прихода (ретрансляция, буфер), и интерполировать надо по порядку
/// передач, а не по шагам.
/// </remarks>
public readonly struct StepPoint<T>
{
    /// <summary>Создаёт точку потока.</summary>
    /// <param name="step">Шаг симуляции.</param>
    /// <param name="transmission">Номер передачи.</param>
    /// <param name="value">Значение.</param>
    public StepPoint(uint step, uint transmission, T value)
    {
        Step = step;
        Transmission = transmission;
        Value = value;
    }

    /// <summary>Шаг симуляции.</summary>
    public uint Step { get; }

    /// <summary>Монотонный номер передачи.</summary>
    public uint Transmission { get; }

    /// <summary>Значение на этом шаге.</summary>
    public T Value { get; }
}

/// <summary>
/// Поток точек с шагом и интерполяцией для сглаживания сетевого состояния.
/// </summary>
/// <typeparam name="T">Тип значения (float, double, угол, вектор — что задаст интерполятор).</typeparam>
/// <remarks>
/// <para>
/// Использование в бесшовном мире: сервер/хост присылает состояние на шаге N, клиент рисует на
/// шаге N − delay. Поток хранит последние точки и отдаёт интерполированное значение; при
/// опустошении буфера значение экстраполируется не дальше <see cref="MaxExtrapolationSteps"/>,
/// а при пропаже heartbeat — замирает на последней точке, чтобы корабль не улетал в бесконечность.
/// </para>
/// <para>
/// Класс чистый и детерминированный: ни времени, ни <c>Random</c>, ни Godot. Одинаковые вызовы
/// <see cref="Add(uint, T)"/> дают одинаковые <see cref="TrySample"/>.
/// </para>
/// </remarks>
public sealed class StepStream<T>
{
    /// <summary>Ёмкость буфера по умолчанию (8 точек при 20 Гц ≈ 0.4 с).</summary>
    public const int DefaultCapacity = 8;

    /// <summary>Горизонт экстраполяции по умолчанию, шаги (4 шага при 60 Гц ≈ 67 мс).</summary>
    public const int DefaultMaxExtrapolationSteps = 4;

    private readonly List<StepPoint<T>> _points;
    private readonly Func<T, T, double, T> _interpolate;
    private readonly int _capacity;
    private uint _transmissions;
    private uint _heartbeatStep;

    /// <summary>Создаёт поток.</summary>
    /// <param name="interpolate">Функция интерполяции (например, <see cref="StepInterpolation.Lerp"/>).</param>
    /// <param name="capacity">Ёмкость буфера (не меньше 2).</param>
    /// <param name="maxExtrapolationSteps">Горизонт экстраполяции в шагах (0 — без экстраполяции).</param>
    /// <exception cref="ArgumentNullException">Интерполятор не задан.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Некорректная ёмкость или горизонт.</exception>
    public StepStream(
        Func<T, T, double, T> interpolate,
        int capacity = DefaultCapacity,
        int maxExtrapolationSteps = DefaultMaxExtrapolationSteps)
    {
        ArgumentNullException.ThrowIfNull(interpolate);
        if (capacity < 2)
        {
            throw new ArgumentOutOfRangeException(nameof(capacity), capacity, "Ёмкость потока должна быть не меньше 2.");
        }

        if (maxExtrapolationSteps < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxExtrapolationSteps), maxExtrapolationSteps, "Горизонт экстраполяции не может быть отрицательным.");
        }

        _interpolate = interpolate;
        _capacity = capacity;
        _points = new List<StepPoint<T>>(capacity);
        MaxExtrapolationSteps = maxExtrapolationSteps;
    }

    /// <summary>Ёмкость буфера.</summary>
    public int Capacity => _capacity;

    /// <summary>Горизонт экстраполяции в шагах; 0 — держать последнее значение.</summary>
    public int MaxExtrapolationSteps { get; set; }

    /// <summary>
    /// Таймаут heartbeat в шагах; 0 — heartbeat не проверяется (экстраполяция всегда в пределах горизонта).
    /// </summary>
    public int HeartbeatTimeoutSteps { get; set; }

    /// <summary>Точки в порядке добавления.</summary>
    public IReadOnlyList<StepPoint<T>> Points => _points;

    /// <summary>Количество точек.</summary>
    public int Count => _points.Count;

    /// <summary>Шаг первой (самой старой) точки; 0 при пустом потоке.</summary>
    public uint FirstStep => _points.Count > 0 ? _points[0].Step : 0;

    /// <summary>Шаг последней (самой свежей) точки; 0 при пустом потоке.</summary>
    public uint LastStep => _points.Count > 0 ? _points[^1].Step : 0;

    /// <summary>Последний подтверждённый heartbeat-шаг.</summary>
    public uint LastHeartbeatStep => _heartbeatStep;

    /// <summary>Значение последней точки или <c>default</c> при пустом потоке.</summary>
    public T LatestValue => _points.Count > 0 ? _points[^1].Value : default!;

    /// <summary>Добавляет точку; номер передачи выдаётся автоматически.</summary>
    /// <param name="step">Шаг симуляции (строго больше шага предыдущей точки).</param>
    /// <param name="value">Значение.</param>
    /// <returns><see langword="false"/>, если точка устаревшая/дублирующая и была отброшена.</returns>
    public bool Add(uint step, T value)
    {
        if (IsStale(step))
        {
            return false;
        }

        _transmissions = unchecked(_transmissions + 1u);
        Append(new StepPoint<T>(step, _transmissions, value));
        return true;
    }

    /// <summary>Добавляет точку с явным номером передачи (ретрансляция/форвардинг).</summary>
    /// <param name="step">Шаг симуляции (строго больше шага предыдущей точки).</param>
    /// <param name="transmission">Номер передачи из пакета.</param>
    /// <param name="value">Значение.</param>
    /// <returns><see langword="false"/>, если точка устаревшая/дублирующая и была отброшена.</returns>
    public bool Add(uint step, uint transmission, T value)
    {
        if (IsStale(step))
        {
            return false;
        }

        // Номер передачи обязан строго расти, иначе поиск отрезка по передачам станет неоднозначным.
        uint minimum = _points.Count > 0 ? unchecked(_points[^1].Transmission + 1u) : 1u;
        uint effective = transmission > minimum ? transmission : minimum;
        _transmissions = effective;
        Append(new StepPoint<T>(step, effective, value));
        return true;
    }

    /// <summary>Отмечает, что связь жива на шаге <paramref name="step"/> (значение не меняется).</summary>
    /// <param name="step">Шаг heartbeat.</param>
    public void Heartbeat(uint step)
    {
        if (step > _heartbeatStep)
        {
            _heartbeatStep = step;
        }
    }

    /// <summary>Жива ли связь на шаге (по таймауту heartbeat; при нулевом таймауте — всегда жива).</summary>
    /// <param name="step">Проверяемый шаг.</param>
    /// <returns><see langword="true"/>, если поток не считается мёртвым.</returns>
    public bool IsAlive(uint step)
    {
        if (HeartbeatTimeoutSteps <= 0)
        {
            return true;
        }

        return (ulong)step <= (ulong)_heartbeatStep + (ulong)HeartbeatTimeoutSteps;
    }

    /// <summary>Выбирает интерполированное значение на шаге <paramref name="step"/>.</summary>
    /// <param name="step">Целевой (дробный) шаг рендера.</param>
    /// <param name="value">Значение.</param>
    /// <returns><see langword="false"/>, если точек ещё нет.</returns>
    public bool TrySample(double step, out T value)
    {
        value = default!;
        if (_points.Count == 0)
        {
            return false;
        }

        if (!double.IsFinite(step))
        {
            step = _points[^1].Step;
        }

        StepPoint<T> first = _points[0];
        if (step <= first.Step)
        {
            value = first.Value;
            return true;
        }

        StepPoint<T> last = _points[^1];
        if (step >= last.Step)
        {
            value = SamplePastEnd(step, first, last);
            return true;
        }

        for (int index = _points.Count - 1; index > 0; index--)
        {
            StepPoint<T> right = _points[index];
            if (step >= right.Step)
            {
                continue;
            }

            StepPoint<T> left = _points[index - 1];
            if (step < left.Step)
            {
                continue;
            }

            double span = right.Step - left.Step;
            double alpha = span > 0.0 ? (step - left.Step) / span : 1.0;
            value = _interpolate(left.Value, right.Value, alpha);
            return true;
        }

        value = first.Value;
        return true;
    }

    /// <summary>Выбирает значение на шаге по номеру передачи (взвешивание по приходам).</summary>
    /// <param name="transmission">Номер передачи.</param>
    /// <param name="value">Значение.</param>
    /// <returns><see langword="false"/>, если точек ещё нет.</returns>
    /// <remarks>
    /// Экстраполяции здесь нет: за пределами известных передач отдаётся крайнее значение.
    /// Так ретранслятор восстанавливает состояние по порядку передач, даже если шаги шли неровно.
    /// </remarks>
    public bool TrySampleByTransmission(uint transmission, out T value)
    {
        value = default!;
        if (_points.Count == 0)
        {
            return false;
        }

        StepPoint<T> first = _points[0];
        if (transmission <= first.Transmission)
        {
            value = first.Value;
            return true;
        }

        StepPoint<T> last = _points[^1];
        if (transmission >= last.Transmission)
        {
            value = last.Value;
            return true;
        }

        for (int index = _points.Count - 1; index > 0; index--)
        {
            StepPoint<T> right = _points[index];
            if (transmission >= right.Transmission)
            {
                continue;
            }

            StepPoint<T> left = _points[index - 1];
            if (transmission < left.Transmission)
            {
                continue;
            }

            double span = right.Transmission - left.Transmission;
            double alpha = span > 0.0 ? (transmission - left.Transmission) / span : 1.0;
            value = _interpolate(left.Value, right.Value, alpha);
            return true;
        }

        value = first.Value;
        return true;
    }

    /// <summary>Выбирает значение или запасное, если поток пуст.</summary>
    /// <param name="step">Целевой шаг.</param>
    /// <param name="fallback">Значение на случай пустого потока.</param>
    /// <returns>Интерполированное значение или <paramref name="fallback"/>.</returns>
    public T Sample(double step, T fallback) => TrySample(step, out T value) ? value : fallback;

    /// <summary>Очищает поток и heartbeat (смена мира/соединения).</summary>
    public void Clear()
    {
        _points.Clear();
        _transmissions = 0;
        _heartbeatStep = 0;
    }

    /// <summary>Проверяет, устарела ли точка с таким шагом.</summary>
    /// <param name="step">Шаг новой точки.</param>
    /// <returns><see langword="true"/>, если шаг не больше последнего известного.</returns>
    private bool IsStale(uint step) => _points.Count > 0 && step <= _points[^1].Step;

    /// <summary>Добавляет точку с обрезкой по ёмкости.</summary>
    /// <param name="point">Точка.</param>
    private void Append(StepPoint<T> point)
    {
        _points.Add(point);
        if (_points.Count > _capacity)
        {
            _points.RemoveAt(0);
        }
    }

    /// <summary>Считает значение за последней точкой: экстраполяция в пределах горизонта.</summary>
    /// <param name="step">Целевой шаг.</param>
    /// <param name="first">Первая точка.</param>
    /// <param name="last">Последняя точка.</param>
    /// <returns>Значение.</returns>
    private T SamplePastEnd(double step, StepPoint<T> first, StepPoint<T> last)
    {
        if (_points.Count < 2)
        {
            return last.Value;
        }

        StepPoint<T> previous = _points[^2];
        double limit = last.Step + Math.Max(0, MaxExtrapolationSteps);
        if (IsHeartbeatExpired(step))
        {
            // Связь пропала: не продолжаем траекторию, иначе объект уедет за горизонт мира.
            limit = last.Step;
        }

        double target = Math.Min(step, limit);
        double span = last.Step - previous.Step;
        double alpha = span > 0.0 ? (target - previous.Step) / span : 1.0;
        return _interpolate(previous.Value, last.Value, alpha);
    }

    /// <summary>Истёк ли heartbeat для целевого шага.</summary>
    /// <param name="step">Целевой шаг.</param>
    /// <returns><see langword="true"/>, если данные считаются устаревшими.</returns>
    private bool IsHeartbeatExpired(double step)
        => HeartbeatTimeoutSteps > 0 && step > (double)_heartbeatStep + HeartbeatTimeoutSteps;
}
