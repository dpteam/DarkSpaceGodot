using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Rewards;

/// <summary>
/// Индексы и проверка каталога достижений и косметических наград.
/// </summary>
/// <remarks>
/// Каталог только косметический: награды не дают игровой силы, не имеют срока действия
/// и не привязаны к ежедневным сериям или платежам.
/// </remarks>
public static class RewardCatalog
{
    /// <summary>Награды каталога не дают игровых преимуществ (всегда <see langword="false"/>).</summary>
    public const bool GrantsGameplayPower = false;

    /// <summary>В каталоге нет механик упущенной выгоды (всегда <see langword="false"/>).</summary>
    public const bool HasFomoMechanics = false;

    private static readonly Dictionary<string, AchievementDefinition> ById = BuildIndex();

    private static readonly List<AchievementReward> TitleList = BuildRewards(RewardKind.Title);

    private static readonly List<AchievementReward> FrameList = BuildRewards(RewardKind.Frame);

    private static readonly List<AchievementReward> RecordList = BuildRewards(RewardKind.Record);

    private static readonly Dictionary<string, AchievementReward> RewardById = BuildRewardIndex();

    private static readonly Dictionary<string, string> OwnerByRewardId = BuildOwnerIndex();

    /// <summary>Все достижения каталога в порядке объявления.</summary>
    public static IReadOnlyList<AchievementDefinition> All => AchievementCatalog.All;

    /// <summary>Количество достижений в каталоге.</summary>
    public static int Count => AchievementCatalog.All.Count;

    /// <summary>Все титулы каталога в порядке достижений.</summary>
    public static IReadOnlyList<AchievementReward> Titles => TitleList;

    /// <summary>Все рамки профиля каталога в порядке достижений.</summary>
    public static IReadOnlyList<AchievementReward> Frames => FrameList;

    /// <summary>Все памятные записи каталога в порядке достижений.</summary>
    public static IReadOnlyList<AchievementReward> Records => RecordList;

    /// <summary>Возвращает достижение по идентификатору или <see langword="null"/>.</summary>
    /// <param name="id">Идентификатор достижения.</param>
    public static AchievementDefinition? Get(string? id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return null;
        }

        return ById.TryGetValue(id, out AchievementDefinition? definition) ? definition : null;
    }

    /// <summary>Возвращает награду по идентификатору или <see langword="null"/>.</summary>
    /// <param name="rewardId">Идентификатор награды.</param>
    public static AchievementReward? GetReward(string? rewardId)
    {
        if (string.IsNullOrEmpty(rewardId))
        {
            return null;
        }

        return RewardById.TryGetValue(rewardId, out AchievementReward? reward) ? reward : null;
    }

    /// <summary>Возвращает титул по идентификатору или <see langword="null"/>.</summary>
    /// <param name="titleId">Идентификатор титула.</param>
    public static AchievementReward? GetTitle(string? titleId)
    {
        AchievementReward? reward = GetReward(titleId);
        return reward is not null && reward.Kind == RewardKind.Title ? reward : null;
    }

    /// <summary>Возвращает рамку по идентификатору или <see langword="null"/>.</summary>
    /// <param name="frameId">Идентификатор рамки.</param>
    public static AchievementReward? GetFrame(string? frameId)
    {
        AchievementReward? reward = GetReward(frameId);
        return reward is not null && reward.Kind == RewardKind.Frame ? reward : null;
    }

    /// <summary>Возвращает памятную запись по идентификатору или <see langword="null"/>.</summary>
    /// <param name="recordId">Идентификатор записи.</param>
    public static AchievementReward? GetRecord(string? recordId)
    {
        AchievementReward? reward = GetReward(recordId);
        return reward is not null && reward.Kind == RewardKind.Record ? reward : null;
    }

    /// <summary>
    /// Возвращает идентификатор достижения-владельца награды или <see langword="null"/>.
    /// </summary>
    /// <param name="rewardId">Идентификатор награды.</param>
    public static string? GetOwnerAchievementId(string? rewardId)
    {
        if (string.IsNullOrEmpty(rewardId))
        {
            return null;
        }

        return OwnerByRewardId.TryGetValue(rewardId, out string? owner) ? owner : null;
    }

    /// <summary>Возвращает русское название тира для UI.</summary>
    /// <param name="tier">Тир достижения.</param>
    public static string TierName(AchievementTier tier) => tier switch
    {
        AchievementTier.Bronze => "Бронза",
        AchievementTier.Silver => "Серебро",
        AchievementTier.Gold => "Золото",
        AchievementTier.Legendary => "Легендарка",
        _ => "—",
    };

    /// <summary>
    /// Проверяет весь каталог: уникальность идентификаторов, корректность условий и наград.
    /// </summary>
    /// <returns>Список ошибок; пустой список означает, что каталог валиден.</returns>
    public static IReadOnlyList<string> Validate()
    {
        var errors = new List<string>();
        var achievementIds = new HashSet<string>(StringComparer.Ordinal);
        var rewardIds = new HashSet<string>(StringComparer.Ordinal);
        IReadOnlyList<AchievementDefinition> all = AchievementCatalog.All;
        if (all.Count < 30)
        {
            errors.Add($"Каталог слишком мал: {all.Count} достижений (нужно минимум 30).");
        }

        for (int i = 0; i < all.Count; i++)
        {
            AchievementDefinition definition = all[i];
            if (definition is null)
            {
                errors.Add($"Достижение #{i} равно null.");
                continue;
            }

            definition.Validate(errors);
            if (!string.IsNullOrWhiteSpace(definition.Id) && !achievementIds.Add(definition.Id))
            {
                errors.Add($"Дубликат идентификатора достижения: {definition.Id}.");
            }

            if (definition.Reward is not null && !string.IsNullOrWhiteSpace(definition.Reward.Id)
                && !rewardIds.Add(definition.Reward.Id))
            {
                errors.Add($"Дубликат идентификатора награды: {definition.Reward.Id}.");
            }
        }

        return errors;
    }

    private static Dictionary<string, AchievementDefinition> BuildIndex()
    {
        var index = new Dictionary<string, AchievementDefinition>(StringComparer.Ordinal);
        foreach (AchievementDefinition definition in AchievementCatalog.All)
        {
            index[definition.Id] = definition;
        }

        return index;
    }

    private static List<AchievementReward> BuildRewards(RewardKind kind)
    {
        var rewards = new List<AchievementReward>();
        foreach (AchievementDefinition definition in AchievementCatalog.All)
        {
            if (definition.Reward.Kind == kind)
            {
                rewards.Add(definition.Reward);
            }
        }

        return rewards;
    }

    private static Dictionary<string, AchievementReward> BuildRewardIndex()
    {
        var index = new Dictionary<string, AchievementReward>(StringComparer.Ordinal);
        foreach (AchievementDefinition definition in AchievementCatalog.All)
        {
            index[definition.Reward.Id] = definition.Reward;
        }

        return index;
    }

    private static Dictionary<string, string> BuildOwnerIndex()
    {
        var index = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (AchievementDefinition definition in AchievementCatalog.All)
        {
            index[definition.Reward.Id] = definition.Id;
        }

        return index;
    }
}
