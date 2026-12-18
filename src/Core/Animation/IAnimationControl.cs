namespace DarkSpace.Core.Animation;

/// <summary>
/// Канал вывода анимации: звук, подмена графики, уровни проводов и запросы дочерних переходов.
/// </summary>
/// <remarks>
/// <para>
/// Драйвер анимации не знает о Godot: адаптер представления (сцена/хаб, следующая фаза)
/// реализует этот интерфейс и превращает вызовы в операции узлов. Уровни проводов и дочерние
/// переходы — часть состояния мира, поэтому адаптер обязан отправлять их через команды
/// (<c>IGameCommand</c>), а не менять узлы напрямую.
/// </para>
/// <para>
/// Все реализации должны быть синхронными и без побочных эффектов, влияющих на детерминизм:
/// один и тот же порядок вызовов обязан давать одно и то же состояние мира.
/// </para>
/// </remarks>
public interface IAnimationControl
{
    /// <summary>Запускает звук.</summary>
    /// <param name="soundId">Идентификатор звука (процедурный паттерн, не файл-ассет).</param>
    /// <param name="volume">Громкость в диапазоне [0, 1]; меньше 0 трактуется как 0.</param>
    /// <param name="loop">Нужно ли зацикливать звук до <see cref="StopSound"/>.</param>
    void PlaySound(string soundId, double volume, bool loop);

    /// <summary>Останавливает ранее запущенный звук.</summary>
    /// <param name="soundId">Идентификатор звука.</param>
    void StopSound(string soundId);

    /// <summary>Подменяет графику (спрайт/слой/состояние материала).</summary>
    /// <param name="graphicId">Идентификатор графики.</param>
    void SetGraphic(string graphicId);

    /// <summary>Задаёт уровень «провода» (логического сигнала) для связанных механизмов.</summary>
    /// <param name="wireId">Идентификатор провода.</param>
    /// <param name="level">Новый уровень сигнала.</param>
    void SetWireLevel(string wireId, double level);

    /// <summary>Запрашивает запуск дочерней анимации (дверь, лифт, шлюз, орудие).</summary>
    /// <param name="sequenceName">Имя последовательности внутри того же определения.</param>
    /// <param name="startFrame">Кадр, с которого нужно начать дочернюю последовательность.</param>
    void RequestChildTransition(string sequenceName, int startFrame);
}

/// <summary>
/// Снимок состояния анимации, по которому вычисляются правила переходов.
/// </summary>
/// <remarks>
/// Интерфейс реализует <see cref="AnimationDriver"/>, но правила не зависят от драйвера:
/// в тестах и в сети можно подставить любой снимок (в том числе реплику серверного состояния).
/// </remarks>
public interface IAnimationState
{
    /// <summary>Имя текущей последовательности.</summary>
    string SequenceName { get; }

    /// <summary>Индекс текущего кадра (с нуля).</summary>
    int CurrentFrame { get; }

    /// <summary>Число кадров текущей последовательности.</summary>
    int FrameCount { get; }

    /// <summary>Время, уже проведённое в текущем кадре, в секундах.</summary>
    double FrameTime { get; }

    /// <summary>Суммарное время анимации с момента создания драйвера, в секундах.</summary>
    double Elapsed { get; }

    /// <summary>Достигнут ли конец последовательности.</summary>
    bool SequenceCompleted { get; }

    /// <summary>Запрошенный извне кадр, ещё не применённый драйвером.</summary>
    int? RequestedFrame { get; }

    /// <summary>
    /// Сообщённые состояния дочерних анимаций (имя → значение), например прогресс двери 0..1.
    /// </summary>
    IReadOnlyDictionary<string, double> ChildStates { get; }

    /// <summary>Пытается получить состояние дочерней анимации.</summary>
    /// <param name="child">Имя дочерней анимации.</param>
    /// <param name="value">Значение состояния при успехе.</param>
    /// <returns><see langword="true"/>, если состояние сообщено.</returns>
    bool TryGetChildState(string child, out double value);
}