using System.Collections.Generic;

namespace DarkSpace.Core.Rewards;

/// <summary>Строка локальной доски почёта по одному достижению.</summary>
/// <param name="AchievementId">Идентификатор достижения.</param>
/// <param name="Title">Название достижения.</param>
/// <param name="Description">Описание достижения.</param>
/// <param name="Glyph">Символьный глиф-иконка.</param>
/// <param name="Tier">Тир достижения.</param>
/// <param name="Category">Раздел каталога.</param>
/// <param name="IsSecret">Секретная ли запись (UI может скрывать текст до разблокировки).</param>
/// <param name="IsUnlocked">Разблокировано ли достижение в системе.</param>
/// <param name="UnlockedAtSecond">Игровая секунда разблокировки (0, если не разблокировано).</param>
/// <param name="Current">Текущий прогресс основного условия.</param>
/// <param name="Target">Цель основного условия.</param>
/// <param name="Ratio">Доля выполнения от 0 до 1.</param>
public sealed record HonorBoardEntry(
    string AchievementId,
    string Title,
    string Description,
    string Glyph,
    AchievementTier Tier,
    AchievementCategory Category,
    bool IsSecret,
    bool IsUnlocked,
    long UnlockedAtSecond,
    long Current,
    long Target,
    double Ratio);

/// <summary>Локальная доска почёта: все достижения каталога с прогрессом и памятные записи.</summary>
/// <param name="Entries">Строки доски в порядке каталога.</param>
/// <param name="Records">Памятные записи разблокированных достижений в порядке каталога.</param>
public sealed record HonorBoard(
    IReadOnlyList<HonorBoardEntry> Entries,
    IReadOnlyList<MemoryRecord> Records)
{
    /// <summary>Сколько достижений разблокировано.</summary>
    public int UnlockedCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < Entries.Count; i++)
            {
                if (Entries[i].IsUnlocked)
                {
                    count++;
                }
            }

            return count;
        }
    }

    /// <summary>Сколько всего достижений на доске.</summary>
    public int TotalCount => Entries.Count;

    /// <summary>Количество разблокированных достижений указанного тира.</summary>
    /// <param name="tier">Тир достижения.</param>
    public int UnlockedByTier(AchievementTier tier)
    {
        int count = 0;
        for (int i = 0; i < Entries.Count; i++)
        {
            HonorBoardEntry entry = Entries[i];
            if (entry.IsUnlocked && entry.Tier == tier)
            {
                count++;
            }
        }

        return count;
    }
}
