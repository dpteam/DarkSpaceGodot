namespace DarkSpace.Core.Animation;

/// <summary>
/// Вид кадра анимации.
/// </summary>
public enum AnimationFrameKind
{
    /// <summary>Запустить звук.</summary>
    PlaySound,

    /// <summary>Остановить звук.</summary>
    StopSound,

    /// <summary>Подменить графику.</summary>
    Graphic,

    /// <summary>Выставить уровень провода (логического сигнала).</summary>
    Wire,

    /// <summary>Запросить переход в дочернюю последовательность.</summary>
    ChildTransition,
}

/// <summary>
/// Один кадр анимации: что сделать при входе в кадр и сколько он длится.
/// </summary>
/// <remarks>
/// <para>
/// Кадр — чистое описание эффекта, без ссылок на Godot. Длительность кадра берётся из
/// <see cref="AnimationSequence.Durations"/> (список), а если список короче — из
/// <see cref="AnimationSequence.FrameDuration"/>. Поэтому у кадра нет собственного поля времени.
/// </para>
/// <para>
/// <see cref="Value"/> имеет смысл, зависящий от <see cref="Kind"/>: громкость для
/// <see cref="AnimationFrameKind.PlaySound"/> и уровень сигнала для
/// <see cref="AnimationFrameKind.Wire"/>. Для звука неположительное значение трактуется как
/// <see cref="DefaultSoundVolume"/> — так терпимо читается JSON без явной громкости.
/// </para>
/// </remarks>
public sealed record AnimationFrame
{
    /// <summary>Громкость звука по умолчанию, если в конфиге она не задана.</summary>
    public const double DefaultSoundVolume = 1.0;

    /// <summary>Что делает кадр.</summary>
    public AnimationFrameKind Kind { get; init; }

    /// <summary>Идентификатор цели: звук, графика, провод или дочерняя последовательность.</summary>
    public string Target { get; init; } = string.Empty;

    /// <summary>Громкость (для звука) или уровень сигнала (для провода).</summary>
    public double Value { get; init; }

    /// <summary>Зацикливать ли звук до остановки.</summary>
    public bool Loop { get; init; }

    /// <summary>Стартовый кадр дочерней последовательности.</summary>
    public int StartFrame { get; init; }

    /// <summary>Громкость звука с учётом терпимого значения по умолчанию.</summary>
    public double EffectiveValue => Kind == AnimationFrameKind.PlaySound && Value <= 0.0
        ? DefaultSoundVolume
        : Value;

    /// <summary>Создаёт кадр запуска звука.</summary>
    /// <param name="soundId">Идентификатор звука.</param>
    /// <param name="volume">Громкость [0, 1].</param>
    /// <param name="loop">Зациклить звук.</param>
    /// <returns>Кадр <see cref="AnimationFrameKind.PlaySound"/>.</returns>
    public static AnimationFrame PlaySound(string soundId, double volume = DefaultSoundVolume, bool loop = false)
    {
        return new AnimationFrame
        {
            Kind = AnimationFrameKind.PlaySound,
            Target = soundId,
            Value = volume,
            Loop = loop,
        };
    }

    /// <summary>Создаёт кадр остановки звука.</summary>
    /// <param name="soundId">Идентификатор звука.</param>
    /// <returns>Кадр <see cref="AnimationFrameKind.StopSound"/>.</returns>
    public static AnimationFrame StopSound(string soundId)
    {
        return new AnimationFrame { Kind = AnimationFrameKind.StopSound, Target = soundId };
    }

    /// <summary>Создаёт кадр подмены графики.</summary>
    /// <param name="graphicId">Идентификатор графики.</param>
    /// <returns>Кадр <see cref="AnimationFrameKind.Graphic"/>.</returns>
    public static AnimationFrame Graphic(string graphicId)
    {
        return new AnimationFrame { Kind = AnimationFrameKind.Graphic, Target = graphicId };
    }

    /// <summary>Создаёт кадр установки уровня провода.</summary>
    /// <param name="wireId">Идентификатор провода.</param>
    /// <param name="level">Уровень сигнала.</param>
    /// <returns>Кадр <see cref="AnimationFrameKind.Wire"/>.</returns>
    public static AnimationFrame Wire(string wireId, double level)
    {
        return new AnimationFrame { Kind = AnimationFrameKind.Wire, Target = wireId, Value = level };
    }

    /// <summary>Создаёт кадр запроса дочерней анимации.</summary>
    /// <param name="sequenceName">Имя дочерней последовательности в том же определении.</param>
    /// <param name="startFrame">Стартовый кадр дочерней последовательности.</param>
    /// <returns>Кадр <see cref="AnimationFrameKind.ChildTransition"/>.</returns>
    public static AnimationFrame ChildTransition(string sequenceName, int startFrame = 0)
    {
        return new AnimationFrame
        {
            Kind = AnimationFrameKind.ChildTransition,
            Target = sequenceName,
            StartFrame = startFrame,
        };
    }
}