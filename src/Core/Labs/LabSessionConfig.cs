using System;

namespace DarkSpace.Core.Labs;

/// <summary>
/// Параметры запуска сессии научной лаборатории (вид, сид, сложность, лимит времени, вариант).
/// </summary>
/// <remarks>
/// Все поля нормализуются <see cref="Normalize"/>: неизвестный вид заменяется ускорителем,
/// сложность — в [1; 3], лимит времени — в [5; 120] с (NaN/бесконечность → 30 с), вариант — в [0; 999].
/// </remarks>
public sealed class LabSessionConfig
{
    /// <summary>Вид лаборатории.</summary>
    public LabKind Kind { get; set; } = LabKind.ParticleAccelerator;

    /// <summary>Детерминированный сид сессии.</summary>
    public ulong Seed { get; set; }

    /// <summary>Сложность эксперимента (1..3).</summary>
    public int Difficulty { get; set; } = LabConstants.DefaultDifficulty;

    /// <summary>Лимит времени сессии в секундах (5..120).</summary>
    public double TimeLimitSeconds { get; set; } = LabConstants.DefaultTimeLimitSeconds;

    /// <summary>Номер варианта эксперимента (0..999).</summary>
    public int Variant { get; set; }

    /// <summary>Создаёт нормализованную копию конфигурации.</summary>
    public LabSessionConfig Clamped()
    {
        var copy = new LabSessionConfig
        {
            Kind = Kind,
            Seed = Seed,
            Difficulty = Difficulty,
            TimeLimitSeconds = TimeLimitSeconds,
            Variant = Variant,
        };
        copy.Normalize();
        return copy;
    }

    /// <summary>Возвращает копию конфигурации без нормализации.</summary>
    public LabSessionConfig Clone() => new()
    {
        Kind = Kind,
        Seed = Seed,
        Difficulty = Difficulty,
        TimeLimitSeconds = TimeLimitSeconds,
        Variant = Variant,
    };

    /// <summary>Нормализует поля конфигурации с клампом в допустимые диапазоны.</summary>
    public void Normalize()
    {
        if (!Enum.IsDefined(Kind))
        {
            Kind = LabKind.ParticleAccelerator;
        }

        Difficulty = LabConstants.ClampDifficulty(Difficulty);
        TimeLimitSeconds = NormalizeTimeLimit(TimeLimitSeconds);
        Variant = Math.Clamp(Variant, 0, LabConstants.MaxVariant);
    }

    /// <summary>Нормализует лимит времени: NaN/бесконечность → значение по умолчанию, кламп [5; 120] с, округление до миллисекунд.</summary>
    /// <param name="seconds">Исходное значение, секунды.</param>
    /// <returns>Нормализованный лимит времени.</returns>
    public static double NormalizeTimeLimit(double seconds)
    {
        if (double.IsNaN(seconds) || double.IsInfinity(seconds))
        {
            return LabConstants.DefaultTimeLimitSeconds;
        }

        double clamped = Math.Clamp(seconds, LabConstants.MinTimeLimitSeconds, LabConstants.MaxTimeLimitSeconds);
        return Math.Round(clamped, 3, MidpointRounding.AwayFromZero);
    }

    /// <summary>Число кадров симуляции для лимита времени конфигурации.</summary>
    public int MaxFrames => LabConstants.FramesForSeconds(TimeLimitSeconds);
}
