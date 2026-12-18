using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace DarkSpace.Core.Animation;

/// <summary>
/// Режим работы драйвера анимации.
/// </summary>
public enum AnimationDriverMode
{
    /// <summary>
    /// Авторитетный режим: драйвер меняет последовательности по правилам и запрашивает дочерние
    /// анимации. Используется на сервере/в одиночной игре.
    /// </summary>
    Server,

    /// <summary>
    /// Реплика: драйвер проигрывает кадры (звук/графика/провода) и сообщает о готовом переходе,
    /// но не меняет последовательность сам — это решение сервера. Используется на клиенте в сети.
    /// </summary>
    Client,
}

/// <summary>
/// Вид события драйвера анимации (журнал для репликации и тестов).
/// </summary>
public enum AnimationDriverEventKind
{
    /// <summary>Начата последовательность.</summary>
    SequenceStarted,

    /// <summary>Войден кадр.</summary>
    FrameChanged,

    /// <summary>Последовательность доиграла до конца.</summary>
    SequenceCompleted,

    /// <summary>Применён переход (только <see cref="AnimationDriverMode.Server"/>).</summary>
    TransitionApplied,

    /// <summary>Переход готов, но отложен до решения сервера (только <see cref="AnimationDriverMode.Client"/>).</summary>
    TransitionDeferred,

    /// <summary>Применён запрошенный кадр.</summary>
    FrameRequested,

    /// <summary>Запрошена дочерняя анимация (только <see cref="AnimationDriverMode.Server"/>).</summary>
    ChildTransitionRequested,

    /// <summary>Дочерний переход отложен до решения сервера (только <see cref="AnimationDriverMode.Client"/>).</summary>
    ChildTransitionDeferred,
}

/// <summary>
/// Событие драйвера анимации.
/// </summary>
/// <param name="Kind">Вид события.</param>
/// <param name="SequenceName">Последовательность, в которой произошло событие.</param>
/// <param name="Frame">Кадр на момент события.</param>
/// <param name="Target">Цель события (звук, графика, провод, последовательность) или <see langword="null"/>.</param>
public readonly record struct AnimationDriverEvent(
    AnimationDriverEventKind Kind,
    string SequenceName,
    int Frame,
    string? Target);

/// <summary>
/// Результат одного шага драйвера.
/// </summary>
public readonly record struct AnimationStepResult
{
    /// <summary>Сколько раз драйвер перешёл в следующий кадр за шаг.</summary>
    public int FramesAdvanced { get; init; }

    /// <summary>Достигнут ли конец последовательности на этом шаге.</summary>
    public bool Completed { get; init; }

    /// <summary>Применённый переход (только сервер) или <see langword="null"/>.</summary>
    public string? TransitionApplied { get; init; }

    /// <summary>Переход, ожидающий решения сервера (только клиент) или <see langword="null"/>.</summary>
    public string? TransitionDeferred { get; init; }

    /// <summary>Был ли применён запрошенный кадр.</summary>
    public bool RequestApplied { get; init; }

    /// <summary>Пустой результат (шаг ничего не изменил).</summary>
    public static AnimationStepResult None => default;
}

/// <summary>
/// Детерминированный проигрыватель анимации: время, кадры, правила переходов и дочерние запросы.
/// </summary>
/// <remarks>
/// <para>
/// Драйвер не использует <see cref="System.Random"/>, время системы или хеш-коды: единственный вход —
/// <see cref="Step"/> с явным <c>timeStep</c>, поэтому одинаковые шаги на сервере и в реплее дают
/// одинаковые кадры, вызовы <see cref="IAnimationControl"/> и события.
/// </para>
/// <para>
/// Порядок обработки шага: сначала переходы по правилам (первый подходящий выигрывает и завершает
/// шаг — время в новую последовательность не переносится), затем запрошенный кадр, затем время
/// текущего кадра. Переходы ограничены <see cref="MaxIterationsPerStep"/> итерациями, чтобы
/// некорректный конфиг (нулевые длительности + цикл) не подвесил поток.
/// </para>
/// <para>
/// В режиме <see cref="AnimationDriverMode.Client"/> переходы не применяются и дочерние анимации
/// не запрашиваются: драйвер только сообщает о готовности через события и
/// <see cref="DeferredTransition"/>, а последовательность меняет вызванный сервером
/// <see cref="EnterSequence"/> (репликация). Звук, графика и уровни проводов проигрываются в обоих
/// режимах, чтобы представление бесшовного мира не зависело от сетевого режима.
/// </para>
/// </remarks>
public sealed class AnimationDriver : IAnimationState
{
    /// <summary>Максимум итераций обработки за один <see cref="Step"/> (защита от циклов с нулевыми длительностями).</summary>
    public const int MaxIterationsPerStep = 1024;

    /// <summary>Максимум хранимых событий; старые вытесняются, если журнал не забирают.</summary>
    public const int MaxPendingEvents = 512;

    private readonly AnimationDefinition _definition;
    private readonly IAnimationControl _control;
    private readonly Dictionary<string, double> _childStates = new(StringComparer.Ordinal);
    private readonly ReadOnlyDictionary<string, double> _childStatesView;
    private readonly List<AnimationDriverEvent> _events = new();

    private AnimationSequence _sequence;
    private int _frame;
    private double _frameTime;
    private double _elapsed;
    private bool _completed;
    private int? _requestedFrame;
    private string? _deferredTransition;

    /// <summary>Создаёт драйвер и сразу применяет первый кадр стартовой последовательности.</summary>
    /// <param name="definition">Проверенное или проверяемое определение анимации.</param>
    /// <param name="sequenceName">Стартовая последовательность.</param>
    /// <param name="control">Канал вывода (звук, графика, провода, дочерние переходы).</param>
    /// <param name="mode">Режим: сервер (авторитетный) или клиент (реплика).</param>
    /// <exception cref="ArgumentNullException">Аргумент равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Имя стартовой последовательности пусто.</exception>
    /// <exception cref="System.IO.InvalidDataException">Определение или стартовая последовательность некорректны.</exception>
    public AnimationDriver(
        AnimationDefinition definition,
        string sequenceName,
        IAnimationControl control,
        AnimationDriverMode mode = AnimationDriverMode.Server)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(control);
        if (string.IsNullOrWhiteSpace(sequenceName))
        {
            throw new ArgumentException("Не задано имя стартовой последовательности.", nameof(sequenceName));
        }

        definition.Validate();
        _definition = definition;
        _control = control;
        Mode = mode;
        _childStatesView = new ReadOnlyDictionary<string, double>(_childStates);
        _sequence = definition.RequireSequence(sequenceName);
        EnterSequence(sequenceName, 0);
    }

    /// <summary>Режим драйвера.</summary>
    public AnimationDriverMode Mode { get; }

    /// <summary>Определение, по которому работает драйвер.</summary>
    public AnimationDefinition Definition => _definition;

    /// <summary>Текущая последовательность.</summary>
    public AnimationSequence Sequence => _sequence;

    /// <summary>Имя текущей последовательности.</summary>
    public string SequenceName => _sequence.Name;

    /// <summary>Индекс текущего кадра.</summary>
    public int CurrentFrame => _frame;

    /// <summary>Число кадров текущей последовательности.</summary>
    public int FrameCount => _sequence.FrameCount;

    /// <summary>Время, проведённое в текущем кадре, секунды.</summary>
    public double FrameTime => _frameTime;

    /// <summary>Суммарное время анимации, секунды (не сбрасывается переходами).</summary>
    public double Elapsed => _elapsed;

    /// <summary>Достигнут ли конец последовательности.</summary>
    public bool SequenceCompleted => _completed;

    /// <summary>Запрошенный кадр, ожидающий применения.</summary>
    public int? RequestedFrame => _requestedFrame;

    /// <summary>Состояния дочерних анимаций, сообщённые извне.</summary>
    public IReadOnlyDictionary<string, double> ChildStates => _childStatesView;

    /// <summary>Переход, ожидающий решения сервера (только клиентский режим).</summary>
    public string? DeferredTransition => _deferredTransition;

    /// <summary>Накопленные события (не очищаются до <see cref="DrainEvents"/>).</summary>
    public IReadOnlyList<AnimationDriverEvent> PendingEvents => _events;

    /// <summary>Забирает накопленные события и очищает журнал.</summary>
    /// <returns>События в порядке возникновения.</returns>
    public IReadOnlyList<AnimationDriverEvent> DrainEvents()
    {
        if (_events.Count == 0)
        {
            return Array.Empty<AnimationDriverEvent>();
        }

        // Копия, а не живой список: иначе очистка испортила бы уже отданный результат.
        var drained = new AnimationDriverEvent[_events.Count];
        _events.CopyTo(drained);
        _events.Clear();
        return drained;
    }

    /// <summary>Запрашивает переход на кадр текущей последовательности.</summary>
    /// <param name="frame">Индекс кадра в текущей последовательности.</param>
    /// <exception cref="ArgumentOutOfRangeException">Кадр вне диапазона последовательности.</exception>
    public void RequestFrame(int frame)
    {
        if (frame < 0 || frame >= _sequence.FrameCount)
        {
            throw new ArgumentOutOfRangeException(
                nameof(frame),
                frame,
                $"Кадр вне диапазона последовательности «{_sequence.Name}» (0..{_sequence.FrameCount - 1}).");
        }

        _requestedFrame = frame;
    }

    /// <summary>Снимает отложенный запрос кадра.</summary>
    public void ClearRequestedFrame() => _requestedFrame = null;

    /// <summary>Сообщает состояние дочерней анимации (результат её собственного драйвера).</summary>
    /// <param name="child">Имя дочерней анимации.</param>
    /// <param name="value">Значение состояния, например прогресс 0..1.</param>
    /// <exception cref="ArgumentException">Имя пусто.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Значение не конечное число.</exception>
    public void ReportChildState(string child, double value)
    {
        if (string.IsNullOrWhiteSpace(child))
        {
            throw new ArgumentException("Не задано имя дочерней анимации.", nameof(child));
        }

        if (!double.IsFinite(value))
        {
            throw new ArgumentOutOfRangeException(nameof(value), value, "Состояние ребёнка должно быть конечным числом.");
        }

        _childStates[child] = value;
    }

    /// <summary>Убирает состояние дочерней анимации.</summary>
    /// <param name="child">Имя дочерней анимации.</param>
    /// <returns><see langword="true"/>, если состояние было.</returns>
    public bool ClearChildState(string child)
    {
        return !string.IsNullOrWhiteSpace(child) && _childStates.Remove(child);
    }

    /// <summary>Возвращает состояние дочерней анимации или 0, если оно не сообщалось.</summary>
    /// <param name="child">Имя дочерней анимации.</param>
    /// <returns>Значение состояния.</returns>
    public double GetChildState(string child)
    {
        return _childStates.TryGetValue(child, out double value) ? value : 0.0;
    }

    /// <summary>Пытается получить состояние дочерней анимации.</summary>
    /// <param name="child">Имя дочерней анимации.</param>
    /// <param name="value">Значение при успехе.</param>
    /// <returns><see langword="true"/>, если состояние сообщалось.</returns>
    public bool TryGetChildState(string child, out double value)
    {
        if (child is null)
        {
            value = 0.0;
            return false;
        }

        return _childStates.TryGetValue(child, out value);
    }

    /// <summary>Меняет последовательность вручную (репликация серверного решения или старт ребёнка).</summary>
    /// <param name="sequenceName">Имя последовательности в том же определении.</param>
    /// <param name="startFrame">Стартовый кадр.</param>
    /// <exception cref="System.IO.InvalidDataException">Последовательности нет в определении.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Стартовый кадр вне диапазона.</exception>
    public void EnterSequence(string sequenceName, int startFrame = 0)
    {
        AnimationSequence sequence = _definition.RequireSequence(sequenceName);
        if (startFrame < 0 || startFrame >= sequence.FrameCount)
        {
            throw new ArgumentOutOfRangeException(
                nameof(startFrame),
                startFrame,
                $"Кадр вне диапазона последовательности «{sequence.Name}» (0..{sequence.FrameCount - 1}).");
        }

        _sequence = sequence;
        _completed = false;
        _frameTime = 0.0;
        _requestedFrame = null;
        _deferredTransition = null;
        Log(AnimationDriverEventKind.SequenceStarted, null);
        EnterFrame(startFrame);
    }

    /// <summary>Продвигает анимацию на заданный интервал.</summary>
    /// <param name="timeStep">Интервал в секундах; 0 обрабатывает только переходы и запросы.</param>
    /// <returns>Что изменилось за шаг.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Интервал отрицательный, NaN или бесконечный.</exception>
    public AnimationStepResult Step(double timeStep)
    {
        if (!double.IsFinite(timeStep) || timeStep < 0.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(timeStep),
                timeStep,
                "Шаг времени должен быть конечным неотрицательным числом.");
        }

        bool completedNow = false;
        bool requestApplied = false;
        int framesAdvanced = 0;
        string? applied = null;
        string? deferred = null;
        double remaining = timeStep;

        for (int iteration = 0; iteration < MaxIterationsPerStep; iteration++)
        {
            AnimationTransition? transition = _sequence.FindTransition(this);
            if (transition is not null)
            {
                if (Mode == AnimationDriverMode.Client)
                {
                    if (!string.Equals(_deferredTransition, transition.Target, StringComparison.Ordinal))
                    {
                        _deferredTransition = transition.Target;
                        Log(AnimationDriverEventKind.TransitionDeferred, transition.Target);
                    }

                    deferred = transition.Target;
                    break;
                }

                Log(AnimationDriverEventKind.TransitionApplied, transition.Target);
                EnterSequence(transition.Target, transition.StartFrame);
                applied = transition.Target;
                // Переход — точка во времени: остаток шага не переносим, иначе кадры целевой
                // последовательности «съедали» бы время предыдущей непредсказуемо для реплея.
                remaining = 0.0;
                break;
            }

            if (_requestedFrame is int requested)
            {
                _requestedFrame = null;
                requestApplied = true;
                // Диапазон проверяется в RequestFrame, но защищаемся и здесь: последовательность
                // могла смениться через EnterSequence до обработки запроса.
                int target = Math.Clamp(requested, 0, _sequence.FrameCount - 1);
                Log(AnimationDriverEventKind.FrameRequested, _sequence.Frames[target].Target);
                EnterFrame(target);
                continue;
            }

            if (_completed || remaining <= 0.0)
            {
                break;
            }

            double duration = _sequence.DurationOf(_frame);
            if (duration <= 0.0)
            {
                // Нулевой кадр проигрывается мгновенно, время не потребляет.
                if (AdvanceFrame())
                {
                    framesAdvanced++;
                }
                else
                {
                    Complete();
                    completedNow = true;
                }

                continue;
            }

            double needed = duration - _frameTime;
            if (remaining < needed)
            {
                _frameTime += remaining;
                _elapsed += remaining;
                remaining = 0.0;
                break;
            }

            _elapsed += needed;
            remaining -= needed;
            _frameTime = 0.0;

            if (AdvanceFrame())
            {
                framesAdvanced++;
            }
            else
            {
                Complete();
                completedNow = true;
            }
        }

        return new AnimationStepResult
        {
            FramesAdvanced = framesAdvanced,
            Completed = completedNow,
            TransitionApplied = applied,
            TransitionDeferred = deferred ?? _deferredTransition,
            RequestApplied = requestApplied,
        };
    }

    private bool AdvanceFrame()
    {
        if (_frame + 1 >= _sequence.FrameCount)
        {
            return false;
        }

        EnterFrame(_frame + 1);
        return true;
    }

    private void Complete()
    {
        if (_completed)
        {
            return;
        }

        _completed = true;
        Log(AnimationDriverEventKind.SequenceCompleted, null);
    }

    private void EnterFrame(int frame)
    {
        _frame = frame;
        _frameTime = 0.0;
        _completed = false;

        AnimationFrame definition = _sequence.Frames[frame];
        Log(AnimationDriverEventKind.FrameChanged, definition.Target);
        Apply(definition);
    }

    private void Apply(AnimationFrame frame)
    {
        switch (frame.Kind)
        {
            case AnimationFrameKind.PlaySound:
                _control.PlaySound(frame.Target, Math.Max(0.0, frame.EffectiveValue), frame.Loop);
                break;
            case AnimationFrameKind.StopSound:
                _control.StopSound(frame.Target);
                break;
            case AnimationFrameKind.Graphic:
                _control.SetGraphic(frame.Target);
                break;
            case AnimationFrameKind.Wire:
                _control.SetWireLevel(frame.Target, frame.Value);
                break;
            case AnimationFrameKind.ChildTransition:
                if (Mode == AnimationDriverMode.Server)
                {
                    _control.RequestChildTransition(frame.Target, frame.StartFrame);
                    Log(AnimationDriverEventKind.ChildTransitionRequested, frame.Target);
                }
                else
                {
                    // Клиент не запускает симуляцию сам: решение придёт с сервера.
                    Log(AnimationDriverEventKind.ChildTransitionDeferred, frame.Target);
                }

                break;
        }
    }

    private void Log(AnimationDriverEventKind kind, string? target)
    {
        if (_events.Count >= MaxPendingEvents)
        {
            _events.RemoveAt(0);
        }

        _events.Add(new AnimationDriverEvent(kind, _sequence.Name, _frame, target));
    }
}