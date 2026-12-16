using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Rewards;

/// <summary>Памятная запись, выданная за достижение с наградой <see cref="RewardKind.Record"/>.</summary>
/// <param name="RecordId">Идентификатор записи (совпадает с id награды).</param>
/// <param name="AchievementId">Идентификатор достижения-источника.</param>
/// <param name="Title">Название записи.</param>
/// <param name="Text">Текст записи в лоре Dark Space.</param>
/// <param name="UnlockedAtSecond">Игровая секунда разблокировки.</param>
public sealed record MemoryRecord(
    string RecordId,
    string AchievementId,
    string Title,
    string Text,
    long UnlockedAtSecond);

/// <summary>Результат одного вызова оценки достижений.</summary>
public sealed class RewardsEvaluationResult
{
    /// <summary>Результат без новых разблокировок.</summary>
    public static RewardsEvaluationResult Empty { get; } = new(
        Array.Empty<AchievementDefinition>(),
        Array.Empty<MemoryRecord>(),
        0,
        0);

    private RewardsEvaluationResult(
        IReadOnlyList<AchievementDefinition> newlyUnlocked,
        IReadOnlyList<MemoryRecord> newRecords,
        int totalUnlocked,
        long gameSecond)
    {
        NewlyUnlocked = newlyUnlocked;
        NewRecords = newRecords;
        TotalUnlocked = totalUnlocked;
        GameSecond = gameSecond;
    }

    /// <summary>Новые разблокированные достижения в порядке каталога.</summary>
    public IReadOnlyList<AchievementDefinition> NewlyUnlocked { get; }

    /// <summary>Новые памятные записи, выданные этими достижениями.</summary>
    public IReadOnlyList<MemoryRecord> NewRecords { get; }

    /// <summary>Всего разблокировано достижений в системе после оценки.</summary>
    public int TotalUnlocked { get; }

    /// <summary>Игровая секунда события.</summary>
    public long GameSecond { get; }

    /// <summary>Есть ли новые разблокировки в этом вызове.</summary>
    public bool HasNewUnlocks => NewlyUnlocked.Count > 0;

    internal static RewardsEvaluationResult Create(
        IReadOnlyList<AchievementDefinition> newlyUnlocked,
        int totalUnlocked,
        long gameSecond)
    {
        if (newlyUnlocked.Count == 0)
        {
            return new RewardsEvaluationResult(
                Array.Empty<AchievementDefinition>(),
                Array.Empty<MemoryRecord>(),
                totalUnlocked,
                gameSecond);
        }

        var records = new List<MemoryRecord>();
        for (int i = 0; i < newlyUnlocked.Count; i++)
        {
            AchievementDefinition definition = newlyUnlocked[i];
            if (definition.Reward.Kind == RewardKind.Record)
            {
                records.Add(new MemoryRecord(
                    definition.Reward.Id,
                    definition.Id,
                    definition.Reward.Title,
                    definition.Reward.Description,
                    gameSecond));
            }
        }

        return new RewardsEvaluationResult(newlyUnlocked, records, totalUnlocked, gameSecond);
    }
}
