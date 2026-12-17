using System;

namespace DarkSpace.Core.CosmicEvents;

/// <summary>
/// Полуоткрытое окно игрового времени <c>[StartSecond; EndSecond)</c>, для которого строится
/// расписание космических событий.
/// </summary>
/// <remarks>
/// Окна удобно выравнивать по глобальной сетке (<see cref="Aligned"/>): тогда расписание,
/// построенное для перекрывающихся окон, совпадает на общем участке.
/// </remarks>
public readonly record struct CosmicEventWindow
{
    /// <summary>Создаёт окно с проверкой границ.</summary>
    /// <param name="startSecond">Начало окна, игровые секунды (≥ 0).</param>
    /// <param name="endSecond">Конец окна (не включается), игровые секунды.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если границы отрицательны или конец не позже начала.</exception>
    public CosmicEventWindow(long startSecond, long endSecond)
    {
        if (startSecond < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(startSecond), startSecond, "Начало окна не может быть отрицательным.");
        }

        if (endSecond <= startSecond)
        {
            throw new ArgumentOutOfRangeException(nameof(endSecond), endSecond, "Конец окна должен быть позже начала.");
        }

        StartSecond = startSecond;
        EndSecond = endSecond;
    }

    /// <summary>Начало окна, игровые секунды.</summary>
    public long StartSecond { get; }

    /// <summary>Конец окна (не включается), игровые секунды.</summary>
    public long EndSecond { get; }

    /// <summary>Длительность окна, секунды.</summary>
    public long DurationSeconds => EndSecond - StartSecond;

    /// <summary>Попадает ли момент времени в окно.</summary>
    /// <param name="timeSecond">Игровое время, секунды.</param>
    public bool Contains(long timeSecond)
        => timeSecond >= StartSecond && timeSecond < EndSecond;

    /// <summary>Окно длиной <paramref name="windowSeconds"/>, выровненное по абсолютной сетке.</summary>
    /// <param name="timeSecond">Момент, который окно должно содержать (≥ 0).</param>
    /// <param name="windowSeconds">Длительность окна (положительная).</param>
    /// <exception cref="ArgumentOutOfRangeException">Если аргументы некорректны.</exception>
    public static CosmicEventWindow Aligned(long timeSecond, long windowSeconds)
    {
        if (timeSecond < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(timeSecond), timeSecond, "Время не может быть отрицательным.");
        }

        if (windowSeconds <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(windowSeconds), windowSeconds, "Длительность окна должна быть положительной.");
        }

        long start = timeSecond / windowSeconds * windowSeconds;
        return new CosmicEventWindow(start, start + windowSeconds);
    }

    /// <inheritdoc />
    public override string ToString() => $"[{StartSecond}; {EndSecond})";
}
