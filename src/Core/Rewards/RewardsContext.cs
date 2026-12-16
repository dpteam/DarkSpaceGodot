using System;

namespace DarkSpace.Core.Rewards;

/// <summary>
/// Входные данные для детерминированной оценки достижений: накопленная статистика,
/// необязательные итоги закрытого рейса и игровая секунда для отметки разблокировки.
/// </summary>
/// <remarks>
/// Контекст не читает системные часы, не использует случайность и не зависит от культуры.
/// Отрицательная игровая секунда нормализуется к нулю.
/// </remarks>
public sealed class RewardsContext
{
    /// <summary>Накопленная статистика пилота.</summary>
    public PlayerStats Stats { get; }

    /// <summary>Итоги рейса для рейсовых условий или <see langword="null"/>.</summary>
    public RunSummary? Run { get; }

    /// <summary>Игровая секунда события (не меньше нуля).</summary>
    public long GameSecond { get; }

    /// <summary>Создаёт контекст оценки достижений.</summary>
    /// <param name="stats">Накопленная статистика пилота.</param>
    /// <param name="run">Необязательные итоги рейса.</param>
    /// <param name="gameSecond">Игровая секунда события; отрицательные значения зажимаются к нулю.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="stats"/> равен <see langword="null"/>.</exception>
    public RewardsContext(PlayerStats stats, RunSummary? run = null, long gameSecond = 0)
    {
        ArgumentNullException.ThrowIfNull(stats);
        Stats = stats;
        Run = run;
        GameSecond = gameSecond < 0 ? 0 : gameSecond;
    }

    /// <summary>Создаёт контекст только по накопленной статистике.</summary>
    /// <param name="stats">Накопленная статистика пилота.</param>
    /// <param name="gameSecond">Игровая секунда события.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="stats"/> равен <see langword="null"/>.</exception>
    public static RewardsContext ForStats(PlayerStats stats, long gameSecond = 0)
        => new(stats, null, gameSecond);

    /// <summary>Создаёт контекст по статистике и итогам рейса.</summary>
    /// <param name="stats">Накопленная статистика пилота.</param>
    /// <param name="run">Итоги рейса.</param>
    /// <param name="gameSecond">Игровая секунда события.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="stats"/> или <paramref name="run"/> равны <see langword="null"/>.</exception>
    public static RewardsContext ForRun(PlayerStats stats, RunSummary run, long gameSecond = 0)
    {
        ArgumentNullException.ThrowIfNull(run);
        return new(stats, run, gameSecond);
    }
}
