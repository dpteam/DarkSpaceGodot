using System;

namespace DarkSpace.Core.UI;

/// <summary>
/// Длительности облегчённого in-place портального перехода интерфейса (не смены сцены).
/// </summary>
/// <remarks>
/// <para>
/// Обычный профиль укладывается в 0.12–0.22 с, чтобы панели и пауза переключались без
/// ощущения «зависшего» ввода: поглощение 0.08 с, удержание 0.015 с, раскрытие 0.085 с
/// (итого 0.18 с). На слабых устройствах (<c>PlatformProfile.LowSpec</c>) переход короче
/// (0.10 с) и в WarpOverlay дополнительно идёт с <c>quality = 1</c>.
/// </para>
/// <para>
/// Структура чистая и детерминированная: никаких Godot-типов, случайности или времени внутри.
/// </para>
/// </remarks>
public readonly record struct UiPortalDurations
{
    /// <summary>Длительность поглощения обычного перехода, секунды.</summary>
    public const float NormalAbsorbSeconds = 0.08f;

    /// <summary>Длительность удержания непрозрачного портала обычного перехода, секунды.</summary>
    public const float NormalHoldSeconds = 0.015f;

    /// <summary>Длительность раскрытия нового кадра обычного перехода, секунды.</summary>
    public const float NormalReleaseSeconds = 0.085f;

    /// <summary>Длительность поглощения в щадящем профиле, секунды.</summary>
    public const float LowSpecAbsorbSeconds = 0.045f;

    /// <summary>Длительность раскрытия в щадящем профиле, секунды.</summary>
    public const float LowSpecReleaseSeconds = 0.055f;

    /// <summary>Минимально допустимая ненулевая фаза перехода, секунды.</summary>
    public const float MinPhaseSeconds = 0.01f;

    /// <summary>Создаёт набор длительностей; используйте <see cref="Normal"/>, <see cref="LowSpec"/> или <see cref="ForProfile"/>.</summary>
    /// <param name="absorbSeconds">Поглощение старого кадра, секунды.</param>
    /// <param name="holdSeconds">Удержание непрозрачного портала, секунды (может быть 0).</param>
    /// <param name="releaseSeconds">Раскрытие нового кадра, секунды.</param>
    public UiPortalDurations(float absorbSeconds, float holdSeconds, float releaseSeconds)
    {
        AbsorbSeconds = absorbSeconds;
        HoldSeconds = holdSeconds;
        ReleaseSeconds = releaseSeconds;
    }

    /// <summary>Длительность поглощения, секунды.</summary>
    public float AbsorbSeconds { get; init; }

    /// <summary>Длительность удержания непрозрачного портала, секунды.</summary>
    public float HoldSeconds { get; init; }

    /// <summary>Длительность раскрытия, секунды.</summary>
    public float ReleaseSeconds { get; init; }

    /// <summary>Полная длительность перехода (поглощение + удержание + раскрытие), секунды.</summary>
    public float TotalSeconds => AbsorbSeconds + HoldSeconds + ReleaseSeconds;

    /// <summary>Обычный профиль: 0.08 + 0.015 + 0.085 = 0.18 с.</summary>
    public static UiPortalDurations Normal => new(NormalAbsorbSeconds, NormalHoldSeconds, NormalReleaseSeconds);

    /// <summary>Щадящий профиль: 0.045 + 0 + 0.055 = 0.10 с (короче и с меньшим качеством портала).</summary>
    public static UiPortalDurations LowSpec => new(LowSpecAbsorbSeconds, 0.0f, LowSpecReleaseSeconds);

    /// <summary>Возвращает длительности для профиля устройства.</summary>
    /// <param name="lowSpec">true — щадящий режим (<c>PlatformProfile.LowSpec</c>).</param>
    /// <returns>Санитизированные длительности перехода.</returns>
    public static UiPortalDurations ForProfile(bool lowSpec)
        => Sanitize(lowSpec ? LowSpec : Normal);

    /// <summary>Проверяет, что все длительности конечны и неотрицательны, а фазы поглощения/раскрытия ненулевые.</summary>
    public bool IsValid
        => float.IsFinite(AbsorbSeconds) && float.IsFinite(HoldSeconds) && float.IsFinite(ReleaseSeconds)
            && AbsorbSeconds >= MinPhaseSeconds && HoldSeconds >= 0.0f && ReleaseSeconds >= MinPhaseSeconds;

    /// <summary>
    /// Приводит длительности к безопасному виду: NaN/бесконечность заменяются профилем по умолчанию,
    /// поглощение и раскрытие не меньше <see cref="MinPhaseSeconds"/>, удержание не меньше нуля.
    /// </summary>
    /// <param name="value">Исходные длительности.</param>
    /// <param name="lowSpec">Какой профиль использовать при невалидных числах.</param>
    /// <returns>Санитизированные длительности.</returns>
    public static UiPortalDurations Sanitize(UiPortalDurations value, bool lowSpec = false)
    {
        UiPortalDurations fallback = lowSpec ? LowSpec : Normal;
        float absorb = float.IsFinite(value.AbsorbSeconds)
            ? MathF.Max(value.AbsorbSeconds, MinPhaseSeconds)
            : fallback.AbsorbSeconds;
        float hold = float.IsFinite(value.HoldSeconds)
            ? MathF.Max(value.HoldSeconds, 0.0f)
            : fallback.HoldSeconds;
        float release = float.IsFinite(value.ReleaseSeconds)
            ? MathF.Max(value.ReleaseSeconds, MinPhaseSeconds)
            : fallback.ReleaseSeconds;
        return new UiPortalDurations(absorb, hold, release);
    }
}
