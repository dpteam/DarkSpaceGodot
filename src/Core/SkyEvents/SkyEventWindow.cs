using System;

namespace DarkSpace.Core.SkyEvents;

/// <summary>
/// Полуоткрытое окно игрового времени <c>[Start; End)</c>, для которого строится расписание неба.
/// </summary>
/// <remarks>
/// Окна удобно выравнивать по глобальной сетке (<see cref="Aligned"/>): тогда расписание,
/// построенное для перекрывающихся окон, совпадает на общем участке.
/// </remarks>
public readonly record struct SkyEventWindow
{
    /// <summary>Создаёт окно с проверкой границ.</summary>
    /// <param name="startSeconds">Начало окна, игровые секунды.</param>
    /// <param name="endSeconds">Конец окна, игровые секунды.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если границы не конечны или конец не позже начала.</exception>
    public SkyEventWindow(double startSeconds, double endSeconds)
    {
        if (!double.IsFinite(startSeconds) || !double.IsFinite(endSeconds))
        {
            throw new ArgumentOutOfRangeException(nameof(startSeconds), startSeconds, "Границы окна должны быть конечными.");
        }

        if (endSeconds <= startSeconds)
        {
            throw new ArgumentOutOfRangeException(nameof(endSeconds), endSeconds, "Конец окна должен быть позже начала.");
        }

        StartSeconds = startSeconds;
        EndSeconds = endSeconds;
    }

    /// <summary>Начало окна, игровые секунды.</summary>
    public double StartSeconds { get; }

    /// <summary>Конец окна (не включается), игровые секунды.</summary>
    public double EndSeconds { get; }

    /// <summary>Длительность окна, секунды.</summary>
    public double DurationSeconds => EndSeconds - StartSeconds;

    /// <summary>Попадает ли момент времени в окно.</summary>
    /// <param name="timeSeconds">Игровое время, секунды.</param>
    public bool Contains(double timeSeconds)
        => double.IsFinite(timeSeconds) && timeSeconds >= StartSeconds && timeSeconds < EndSeconds;

    /// <summary>Окно длиной <paramref name="windowSeconds"/>, выровненное по абсолютной сетке.</summary>
    /// <param name="timeSeconds">Момент, который окно должно содержать.</param>
    /// <param name="windowSeconds">Длительность окна (положительная и конечная).</param>
    /// <exception cref="ArgumentOutOfRangeException">Если аргументы некорректны.</exception>
    public static SkyEventWindow Aligned(double timeSeconds, double windowSeconds)
    {
        if (!double.IsFinite(timeSeconds))
        {
            throw new ArgumentOutOfRangeException(nameof(timeSeconds), timeSeconds, "Время должно быть конечным.");
        }

        if (!double.IsFinite(windowSeconds) || windowSeconds <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(windowSeconds), windowSeconds, "Длительность окна должна быть положительной.");
        }

        double start = Math.Floor(timeSeconds / windowSeconds) * windowSeconds;
        return new SkyEventWindow(start, start + windowSeconds);
    }

    /// <inheritdoc />
    public override string ToString() => $"[{StartSeconds:0.###}; {EndSeconds:0.###})";
}