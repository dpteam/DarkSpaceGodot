using System;
using System.Collections.Generic;
using System.Globalization;

namespace DarkSpace.Core.Ranks;

/// <summary>Определение косметической награды (титула) за знак или ранг.</summary>
public sealed class RankRewardDefinition
{
    /// <summary>Стабильный идентификатор награды.</summary>
    public required string Id { get; init; }

    /// <summary>Вид награды: титул знака или титул ранга.</summary>
    public RankRewardKind Kind { get; init; }

    /// <summary>Название титула.</summary>
    public required string Title { get; init; }

    /// <summary>Пояснение для профиля и списка наград.</summary>
    public required string Description { get; init; }

    /// <summary>Идентификатор источника: знак или <c>rank:N</c>.</summary>
    public required string SourceId { get; init; }

    /// <summary>Требуемая степень знака (0 — для титула ранга).</summary>
    public int RequiredDegree { get; init; }

    /// <summary>Требуемый ранг (0 — для титула знака).</summary>
    public int RequiredRank { get; init; }
}

/// <summary>Состояние косметической награды для профиля/UI.</summary>
/// <param name="Id">Идентификатор награды.</param>
/// <param name="Kind">Вид награды.</param>
/// <param name="Title">Название титула.</param>
/// <param name="Description">Пояснение.</param>
/// <param name="SourceId">Идентификатор источника.</param>
/// <param name="IsUnlocked">Награда открыта.</param>
/// <param name="IsActive">Титул надет сейчас.</param>
public readonly record struct RankRewardInfo(
    string Id,
    RankRewardKind Kind,
    string Title,
    string Description,
    string SourceId,
    bool IsUnlocked,
    bool IsActive);

/// <summary>
/// Каталог косметических наград модуля: титулы за максимальную степень каждого знака и
/// титулы за каждый ранг 1…10.
/// </summary>
/// <remarks>
/// Награды только косметические: титулы отображаются в профиле, паузе и на доске почёта,
/// не дают игровых преимуществ, не продаются и не имеют срока действия.
/// </remarks>
public static class RankRewardCatalog
{
    private static readonly RankRewardDefinition[] RewardList = BuildRewards();
    private static readonly Dictionary<string, RankRewardDefinition> ById = BuildIndex();

    /// <summary>Все косметические награды в детерминированном порядке: титулы знаков, затем рангов.</summary>
    public static IReadOnlyList<RankRewardDefinition> All { get; } = Array.AsReadOnly(RewardList);

    /// <summary>Число косметических наград.</summary>
    public static int Count => RewardList.Length;

    /// <summary>Находит награду по идентификатору или возвращает <see langword="null"/>.</summary>
    /// <param name="rewardId">Идентификатор награды.</param>
    public static RankRewardDefinition? Find(string? rewardId)
        => string.IsNullOrEmpty(rewardId)
            ? null
            : ById.TryGetValue(rewardId, out RankRewardDefinition? definition) ? definition : null;

    /// <summary>Возвращает награду за знак (титул при максимальной степени).</summary>
    /// <param name="badge">Определение знака.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="badge"/> равен <see langword="null"/>.</exception>
    public static RankRewardDefinition ForBadge(RankBadgeDefinition badge)
    {
        ArgumentNullException.ThrowIfNull(badge);
        return ById[BadgeTitleId(badge.Id)];
    }

    /// <summary>Возвращает награду за ранг.</summary>
    /// <param name="tier">Описание ранга.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="tier"/> равен <see langword="null"/>.</exception>
    public static RankRewardDefinition ForRank(RankTierInfo tier)
    {
        ArgumentNullException.ThrowIfNull(tier);
        return ById[tier.RewardId];
    }

    /// <summary>Идентификатор титула знака.</summary>
    /// <param name="badgeId">Идентификатор знака.</param>
    public static string BadgeTitleId(string badgeId)
    {
        ArgumentNullException.ThrowIfNull(badgeId);
        return badgeId + "_title";
    }

    /// <summary>Проверяет каталог наград на уникальность и корректность ссылок.</summary>
    /// <param name="error">Описание первой проблемы или <see langword="null"/>.</param>
    public static bool Validate(out string? error)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var titles = new HashSet<string>(StringComparer.Ordinal);
        int badgeRewards = 0;
        int rankRewards = 0;
        for (int i = 0; i < RewardList.Length; i++)
        {
            RankRewardDefinition reward = RewardList[i];
            if (string.IsNullOrWhiteSpace(reward.Id) || !ids.Add(reward.Id))
            {
                error = "Пустой или повторный идентификатор награды.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(reward.Title) || !titles.Add(reward.Title))
            {
                error = "Пустое или повторный титул награды: " + reward.Id + ".";
                return false;
            }

            if (!Enum.IsDefined(reward.Kind) || string.IsNullOrWhiteSpace(reward.SourceId))
            {
                error = "Некорректный вид или источник награды: " + reward.Id + ".";
                return false;
            }

            if (reward.Kind == RankRewardKind.BadgeTitle)
            {
                badgeRewards++;
                RankBadgeDefinition? badge = RankBadgeCatalog.Find(reward.SourceId);
                if (badge is null || reward.RequiredDegree != badge.MaxDegree || reward.RequiredRank != 0)
                {
                    error = "Титул знака не совпадает с определением знака: " + reward.Id + ".";
                    return false;
                }
            }
            else if (reward.Kind == RankRewardKind.RankTitle)
            {
                rankRewards++;
                if (reward.RequiredRank < RankTiers.MinRank
                    || reward.RequiredRank > RankTiers.MaxRank
                    || reward.RequiredDegree != 0)
                {
                    error = "Титул ранга вне диапазона 1…10: " + reward.Id + ".";
                    return false;
                }
            }
            else
            {
                error = "Неизвестный вид награды: " + reward.Id + ".";
                return false;
            }
        }

        if (badgeRewards != RankBadgeCatalog.Count)
        {
            error = "Число титулов знаков не совпадает с числом знаков.";
            return false;
        }

        if (rankRewards != RankTiers.Count)
        {
            error = "Число титулов рангов не совпадает с числом рангов.";
            return false;
        }

        error = null;
        return true;
    }

    private static RankRewardDefinition[] BuildRewards()
    {
        var rewards = new List<RankRewardDefinition>(RankBadgeCatalog.Count + RankTiers.Count);
        foreach (RankBadgeDefinition badge in RankBadgeCatalog.All)
        {
            rewards.Add(new RankRewardDefinition
            {
                Id = BadgeTitleId(badge.Id),
                Kind = RankRewardKind.BadgeTitle,
                Title = badge.Name,
                Description = badge.RewardText,
                SourceId = badge.Id,
                RequiredDegree = badge.MaxDegree,
            });
        }

        foreach (RankTierInfo tier in RankTiers.All)
        {
            rewards.Add(new RankRewardDefinition
            {
                Id = tier.RewardId,
                Kind = RankRewardKind.RankTitle,
                Title = tier.Name,
                Description = tier.RewardText,
                SourceId = string.Create(CultureInfo.InvariantCulture, $"rank:{tier.Rank}"),
                RequiredRank = tier.Rank,
            });
        }

        return rewards.ToArray();
    }

    private static Dictionary<string, RankRewardDefinition> BuildIndex()
    {
        var index = new Dictionary<string, RankRewardDefinition>(RewardList.Length, StringComparer.Ordinal);
        for (int i = 0; i < RewardList.Length; i++)
        {
            index[RewardList[i].Id] = RewardList[i];
        }

        return index;
    }
}
