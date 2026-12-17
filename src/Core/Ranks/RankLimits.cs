namespace DarkSpace.Core.Ranks;

/// <summary>Числовые лимиты и границы модуля знаков отличия и рангов.</summary>
public static class RankLimits
{
    /// <summary>Минимальное число обычных знаков с пятью степенями (требование Phase 1).</summary>
    public const int MinimumStandardBadges = 20;

    /// <summary>Число степеней обычного знака.</summary>
    public const int StandardDegrees = 5;

    /// <summary>Число степеней особого знака.</summary>
    public const int ExceptionalDegrees = 1;

    /// <summary>Минимальный ранг отличия.</summary>
    public const int MinRank = 1;

    /// <summary>Максимальный ранг отличия.</summary>
    public const int MaxRank = 10;

    /// <summary>Максимальная величина одного события (защита от переполнения счётчиков).</summary>
    public const long MaxEventAmount = 1_000_000_000L;

    /// <summary>Максимальное накопленное значение счётчика события.</summary>
    public const long MaxCounter = 1_000_000_000L;

    /// <summary>Размер палитры детерминированных акцентов карточек.</summary>
    public const int AccentPaletteSize = 4;
}
