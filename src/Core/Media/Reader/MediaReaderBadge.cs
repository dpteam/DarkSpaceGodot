using System.Collections.Generic;
using System.Text;

namespace DarkSpace.Core.Media.Reader;

/// <summary>Готовый бейдж статьи или издания: вид для цвета и текст для отрисовки.</summary>
/// <param name="Kind">Вид бейджа.</param>
/// <param name="Label">Текст бейджа.</param>
public sealed record MediaReaderBadge(MediaReaderBadgeKind Kind, string Label);

/// <summary>
/// Строит бейджи версий, слухов, опровержений, подписок и закладок в детерминированном порядке.
/// </summary>
/// <remarks>
/// Порядок фиксирован: версия → приоритет → достоверность → свежесть → новое → подписка →
/// закладка → тема. Панель только раскрашивает бейджи по виду и не решает, что показывать.
/// </remarks>
public static class MediaReaderBadgeFactory
{
    /// <summary>Максимальное число бейджей статьи.</summary>
    public const int MaxBadges = 8;

    /// <summary>Строит бейджи статьи.</summary>
    /// <param name="article">Статья.</param>
    /// <param name="nowSecond">Текущая игровая секунда для оценки свежести.</param>
    /// <param name="isRead">Прочитана ли статья.</param>
    /// <param name="isSubscribed">Есть ли подписка на издание.</param>
    /// <param name="isBookmarked">Статья в закладках.</param>
    /// <param name="versionIndex">Номер версии события (с нуля) или −1, если версия одна.</param>
    /// <param name="versionCount">Число версий события.</param>
    public static List<MediaReaderBadge> Build(
        MediaArticle article,
        long nowSecond,
        bool isRead,
        bool isSubscribed,
        bool isBookmarked,
        int versionIndex = -1,
        int versionCount = 1)
    {
        var badges = new List<MediaReaderBadge>(MaxBadges);
        if (versionIndex >= 0 && versionCount > 1)
        {
            badges.Add(new MediaReaderBadge(
                MediaReaderBadgeKind.Version,
                "ВЕРСИЯ " + (versionIndex + 1) + "/" + versionCount));
        }

        if (article.Priority is MediaPriority.High or MediaPriority.Breaking)
        {
            badges.Add(new MediaReaderBadge(
                MediaReaderBadgeKind.Priority,
                MediaText.PriorityLabel(article.Priority).ToUpperInvariant()));
        }

        switch (article.Verification)
        {
            case MediaVerification.Rumor:
                badges.Add(new MediaReaderBadge(MediaReaderBadgeKind.Rumor, "СЛУХ"));
                break;
            case MediaVerification.Retracted:
                badges.Add(new MediaReaderBadge(MediaReaderBadgeKind.Retraction, "ОПРОВЕРГНУТО"));
                break;
            default:
                badges.Add(new MediaReaderBadge(
                    MediaReaderBadgeKind.Verification,
                    MediaText.VerificationLabel(article.Verification).ToUpperInvariant()));
                break;
        }

        badges.Add(new MediaReaderBadge(
            MediaReaderBadgeKind.Freshness,
            MediaText.FreshnessLabel(article.Freshness01(nowSecond)).ToUpperInvariant()));

        if (!isRead)
        {
            badges.Add(new MediaReaderBadge(MediaReaderBadgeKind.Unread, "НОВОЕ"));
        }

        if (isSubscribed)
        {
            badges.Add(new MediaReaderBadge(MediaReaderBadgeKind.Subscription, "ПОДПИСКА"));
        }

        if (isBookmarked)
        {
            badges.Add(new MediaReaderBadge(MediaReaderBadgeKind.Bookmark, "ЗАКЛАДКА"));
        }

        badges.Add(new MediaReaderBadge(
            MediaReaderBadgeKind.Topic,
            MediaText.TopicLabel(article.Topic).ToUpperInvariant()));

        if (badges.Count > MaxBadges)
        {
            badges.RemoveRange(MaxBadges, badges.Count - MaxBadges);
        }

        return badges;
    }

    /// <summary>Компактная строка бейджей для строки списка (без свежести и темы).</summary>
    /// <param name="badges">Бейджи.</param>
    public static string CompactLine(IReadOnlyList<MediaReaderBadge> badges)
    {
        var builder = new StringBuilder(48);
        for (int i = 0; i < badges.Count; i++)
        {
            MediaReaderBadge badge = badges[i];
            if (badge.Kind is MediaReaderBadgeKind.Freshness or MediaReaderBadgeKind.Topic)
            {
                continue;
            }

            if (builder.Length > 0)
            {
                builder.Append(" · ");
            }

            builder.Append(badge.Label);
        }

        return builder.ToString();
    }

    /// <summary>Текст бейджа для вида или пустая строка.</summary>
    /// <param name="badges">Бейджи.</param>
    /// <param name="kind">Нужный вид.</param>
    public static string LabelOf(IReadOnlyList<MediaReaderBadge> badges, MediaReaderBadgeKind kind)
    {
        for (int i = 0; i < badges.Count; i++)
        {
            if (badges[i].Kind == kind)
            {
                return badges[i].Label;
            }
        }

        return string.Empty;
    }
}
