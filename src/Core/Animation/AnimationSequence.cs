using System;
using System.IO;

namespace DarkSpace.Core.Animation;

/// <summary>
/// Именованная последовательность кадров с длительностями и переходами.
/// </summary>
/// <remarks>
/// <para>
/// Длительность кадра берётся из <see cref="Durations"/> по индексу; если список короче набора
/// кадров, остаток живёт по <see cref="FrameDuration"/>. Список может быть пустым — тогда все
/// кадры идут с общей длительностью. Список длиннее набора кадров считается ошибкой конфига.
/// </para>
/// <para>
/// Общая длительность (<see cref="TotalDuration"/>) считается по фактическим длительностям,
/// поэтому её можно использовать для предварительной оценки бюджета анимации, не запуская драйвер.
/// </para>
/// </remarks>
public sealed record AnimationSequence
{
    /// <summary>Длительность кадра по умолчанию, секунды (4 кадра в секунду — читаемо на 640×480).</summary>
    public const double DefaultFrameDuration = 0.25;

    /// <summary>Имя последовательности (уникально внутри определения).</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Кадры последовательности в порядке проигрывания.</summary>
    public IReadOnlyList<AnimationFrame> Frames { get; init; } = Array.Empty<AnimationFrame>();

    /// <summary>Длительности кадров по индексу (может быть короче <see cref="Frames"/>).</summary>
    public IReadOnlyList<double> Durations { get; init; } = Array.Empty<double>();

    /// <summary>Переходы в другие последовательности (первый подходящий выигрывает).</summary>
    public IReadOnlyList<AnimationTransition> Transitions { get; init; } = Array.Empty<AnimationTransition>();

    /// <summary>Длительность кадра, если в <see cref="Durations"/> нет значения для индекса.</summary>
    public double FrameDuration { get; init; } = DefaultFrameDuration;

    /// <summary>Число кадров последовательности.</summary>
    public int FrameCount => Frames.Count;

    /// <summary>Длительность кадра по индексу, секунды.</summary>
    /// <param name="frame">Индекс кадра.</param>
    /// <returns>Длительность из списка или <see cref="FrameDuration"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Индекс вне диапазона кадров.</exception>
    public double DurationOf(int frame)
    {
        if (frame < 0 || frame >= Frames.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(frame), frame, "Кадр вне диапазона последовательности.");
        }

        return frame < Durations.Count ? Durations[frame] : FrameDuration;
    }

    /// <summary>Суммарная длительность последовательности, секунды.</summary>
    public double TotalDuration
    {
        get
        {
            double total = 0.0;
            for (int i = 0; i < Frames.Count; i++)
            {
                total += DurationOf(i);
            }

            return total;
        }
    }

    /// <summary>Ищет первый переход, все правила которого выполнены.</summary>
    /// <param name="state">Снимок состояния анимации.</param>
    /// <returns>Подходящий переход или <see langword="null"/>.</returns>
    public AnimationTransition? FindTransition(IAnimationState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        for (int i = 0; i < Transitions.Count; i++)
        {
            if (Transitions[i].IsSatisfiedBy(state))
            {
                return Transitions[i];
            }
        }

        return null;
    }

    /// <summary>Проверяет структуру последовательности (без проверки имён последовательностей-целей).</summary>
    /// <param name="context">Префикс сообщения об ошибке (например, имя последовательности).</param>
    /// <exception cref="InvalidDataException">Структура некорректна.</exception>
    internal void Validate(string context)
    {
        if (string.IsNullOrWhiteSpace(Name))
        {
            throw new InvalidDataException($"{context}: пустое имя последовательности.");
        }

        if (Frames.Count == 0)
        {
            throw new InvalidDataException($"{context}: последовательность «{Name}» без кадров.");
        }

        if (!IsFinitePositive(FrameDuration))
        {
            throw new InvalidDataException(
                $"{context}: длительность кадра по умолчанию должна быть конечным положительным числом, " +
                $"а не {FrameDuration}.");
        }

        if (Durations.Count > Frames.Count)
        {
            throw new InvalidDataException(
                $"{context}: длительностей ({Durations.Count}) больше, чем кадров ({Frames.Count}).");
        }

        for (int i = 0; i < Durations.Count; i++)
        {
            if (!IsFiniteNonNegative(Durations[i]))
            {
                throw new InvalidDataException(
                    $"{context}: длительность кадра {i} должна быть конечным неотрицательным числом, " +
                    $"а не {Durations[i]}.");
            }
        }

        for (int i = 0; i < Frames.Count; i++)
        {
            ValidateFrame(Frames[i], i, context);
        }

        for (int i = 0; i < Transitions.Count; i++)
        {
            ValidateTransition(Transitions[i], i, context);
        }
    }

    private void ValidateFrame(AnimationFrame frame, int index, string context)
    {
        string frameContext = $"{context}, кадр {index}";

        if (frame is null)
        {
            throw new InvalidDataException($"{frameContext}: кадр отсутствует.");
        }

        if (!Enum.IsDefined(frame.Kind))
        {
            throw new InvalidDataException($"{frameContext}: неизвестный вид кадра {(int)frame.Kind}.");
        }

        if (string.IsNullOrWhiteSpace(frame.Target))
        {
            throw new InvalidDataException($"{frameContext}: не задана цель для кадра {frame.Kind}.");
        }

        if (!double.IsFinite(frame.Value))
        {
            throw new InvalidDataException($"{frameContext}: значение должно быть конечным числом.");
        }

        if (frame.Kind == AnimationFrameKind.PlaySound && frame.Value < 0.0)
        {
            throw new InvalidDataException($"{frameContext}: громкость звука не может быть отрицательной.");
        }

        if (frame.StartFrame < 0)
        {
            throw new InvalidDataException($"{frameContext}: стартовый кадр дочерней анимации не может быть отрицательным.");
        }
    }

    private void ValidateTransition(AnimationTransition transition, int index, string context)
    {
        string transitionContext = $"{context}, переход {index}";

        if (transition is null)
        {
            throw new InvalidDataException($"{transitionContext}: переход отсутствует.");
        }

        if (string.IsNullOrWhiteSpace(transition.Target))
        {
            throw new InvalidDataException($"{transitionContext}: не задана целевая последовательность.");
        }

        if (transition.StartFrame < 0)
        {
            throw new InvalidDataException($"{transitionContext}: стартовый кадр не может быть отрицательным.");
        }

        if (transition.Rules.Count == 0)
        {
            throw new InvalidDataException(
                $"{transitionContext}: переход «{transition.Target}» без правил сработать не может.");
        }

        for (int ruleIndex = 0; ruleIndex < transition.Rules.Count; ruleIndex++)
        {
            ValidateRule(transition.Rules[ruleIndex], ruleIndex, transitionContext);
        }
    }

    private void ValidateRule(AnimationRule rule, int index, string context)
    {
        string ruleContext = $"{context}, правило {index}";

        if (rule is null)
        {
            throw new InvalidDataException($"{ruleContext}: правило отсутствует.");
        }

        if (!Enum.IsDefined(rule.Kind))
        {
            throw new InvalidDataException($"{ruleContext}: неизвестный вид правила {(int)rule.Kind}.");
        }

        switch (rule.Kind)
        {
            case AnimationRuleKind.Requested:
                if (rule.Frame < 0 || rule.Frame >= Frames.Count)
                {
                    throw new InvalidDataException(
                        $"{ruleContext}: запрошенный кадр {rule.Frame} вне диапазона 0..{Frames.Count - 1}.");
                }

                break;
            case AnimationRuleKind.ChildState:
                if (string.IsNullOrWhiteSpace(rule.Child))
                {
                    throw new InvalidDataException($"{ruleContext}: не задано имя дочерней анимации.");
                }

                if (!double.IsFinite(rule.Value))
                {
                    throw new InvalidDataException($"{ruleContext}: порог состояния должен быть конечным числом.");
                }

                break;
        }
    }

    private static bool IsFinitePositive(double value) => double.IsFinite(value) && value > 0.0;

    private static bool IsFiniteNonNegative(double value) => double.IsFinite(value) && value >= 0.0;
}