namespace DarkSpace.Core.Rewards;

/// <summary>Прогресс достижения на заданном контексте статистики/рейса.</summary>
/// <param name="AchievementId">Идентификатор достижения.</param>
/// <param name="Tier">Тир достижения.</param>
/// <param name="Current">Текущее значение основного счётчика (в пределах <see cref="Target"/>).</param>
/// <param name="Target">Целевое значение основного счётчика.</param>
/// <param name="Ratio">Доля выполнения от 0 до 1.</param>
/// <param name="IsSatisfied">Выполнены ли все условия на этом контексте.</param>
/// <param name="IsUnlocked">Уже разблокировано ли достижение в системе.</param>
/// <param name="IsSecret">Является ли запись секретной.</param>
public sealed record AchievementProgress(
    string AchievementId,
    AchievementTier Tier,
    long Current,
    long Target,
    double Ratio,
    bool IsSatisfied,
    bool IsUnlocked,
    bool IsSecret)
{
    /// <summary>Показывать ли достижение завершённым (разблокировано или условия выполнены).</summary>
    public bool IsCompleted => IsUnlocked || IsSatisfied;

    /// <summary>Сколько шагов осталось до цели (ноль для завершённого).</summary>
    public long Remaining => IsCompleted ? 0 : (Target > Current ? Target - Current : 0);
}
