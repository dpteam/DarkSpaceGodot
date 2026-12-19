using System;
using System.Collections.Generic;
using System.Globalization;

namespace DarkSpace.Core.Media;

/// <summary>Метка новости на карте мироздания.</summary>
public sealed record MediaMapMarker
{
    /// <summary>Идентификатор статьи-источника.</summary>
    public required ulong ArticleId { get; init; }

    /// <summary>Идентификатор издания.</summary>
    public required ulong OutletId { get; init; }

    /// <summary>Название издания.</summary>
    public required string OutletName { get; init; }

    /// <summary>Заголовок новости.</summary>
    public required string Title { get; init; }

    /// <summary>Адрес события.</summary>
    public required CosmicEvents.CosmicEventAddress Address { get; init; }

    /// <summary>Короткие координаты для карточки.</summary>
    public required string CoordinatesShort { get; init; }

    /// <summary>Игровая секунда публикации.</summary>
    public required long PublishedSecond { get; init; }

    /// <summary>Игровая секунда устаревания.</summary>
    public required long ExpireSecond { get; init; }

    /// <summary>Важность 0..1000.</summary>
    public required int Importance { get; init; }

    /// <summary>Приоритет публикации.</summary>
    public required MediaPriority Priority { get; init; }

    /// <summary>Достоверность.</summary>
    public required MediaVerification Verification { get; init; }

    /// <summary>Готовая подпись метки.</summary>
    public required string Label { get; init; }
}

/// <summary>Тип миссии, выведенной из новости.</summary>
public enum MediaMissionKind
{
    /// <summary>Награда за голову или поимку.</summary>
    Bounty = 0,

    /// <summary>Сопровождение конвоя.</summary>
    Escort = 1,

    /// <summary>Доставка груза или снабжение.</summary>
    Supply = 2,

    /// <summary>Разведка аномалии или маршрута.</summary>
    Survey = 3,

    /// <summary>Спасение и эвакуация.</summary>
    Rescue = 4,

    /// <summary>Следствие и расследование.</summary>
    Investigation = 5,
}

/// <summary>Наводка на миссию, выведенная из новости.</summary>
public sealed record MediaMissionLead
{
    /// <summary>Детерминированный идентификатор наводки.</summary>
    public required ulong LeadId { get; init; }

    /// <summary>Статья-источник.</summary>
    public required ulong SourceArticleId { get; init; }

    /// <summary>Издание-источник.</summary>
    public required ulong OutletId { get; init; }

    /// <summary>Тип миссии.</summary>
    public required MediaMissionKind Kind { get; init; }

    /// <summary>Готовая подпись типа миссии.</summary>
    public required string KindLabel { get; init; }

    /// <summary>Заголовок наводки.</summary>
    public required string Title { get; init; }

    /// <summary>Адрес цели.</summary>
    public required CosmicEvents.CosmicEventAddress Address { get; init; }

    /// <summary>Короткие координаты цели.</summary>
    public required string CoordinatesShort { get; init; }

    /// <summary>Полные координаты цели.</summary>
    public required string CoordinatesFull { get; init; }

    /// <summary>Оценка награды, кредиты.</summary>
    public required long RewardCredits { get; init; }

    /// <summary>Игровая секунда истечения наводки.</summary>
    public required long ExpireSecond { get; init; }

    /// <summary>Важность события.</summary>
    public required int Importance { get; init; }

    /// <summary>Опасность 0..5.</summary>
    public required int DangerLevel { get; init; }

    /// <summary>Строка источника: издание и дата.</summary>
    public required string SourceLabel { get; init; }

    /// <summary>Строка наводки для карточки новости.</summary>
    public string Line => string.Create(
        CultureInfo.InvariantCulture,
        $"{KindLabel}: награда {RewardCredits} кр. · {CoordinatesShort} · до {MediaAddressFormatter.FormatDateShort(ExpireSecond)}");
}

/// <summary>Секция утренней сводки Галнета по теме.</summary>
/// <param name="Topic">Тема.</param>
/// <param name="Title">Заголовок секции.</param>
/// <param name="Articles">Верхние статьи темы.</param>
public sealed record MediaGalnetSection(
    MediaTopic Topic,
    string Title,
    IReadOnlyList<MediaArticle> Articles);

/// <summary>Утренняя сводка Галнета: главная новость, секции, непрочитанное и подписки.</summary>
public sealed record MediaGalnetDigest
{
    /// <summary>Игровая секунда сборки.</summary>
    public required long GeneratedSecond { get; init; }

    /// <summary>Главная новость или <see langword="null"/>.</summary>
    public required MediaArticle? Lead { get; init; }

    /// <summary>Секции по темам в порядке перечисления.</summary>
    public required IReadOnlyList<MediaGalnetSection> Sections { get; init; }

    /// <summary>Непрочитанных статей в ленте.</summary>
    public required int UnreadCount { get; init; }

    /// <summary>Активных подписок.</summary>
    public required int SubscribedCount { get; init; }

    /// <summary>Изданий в состоянии.</summary>
    public required int OutletCount { get; init; }

    /// <summary>Готовая шапка сводки.</summary>
    public required string HeaderLine { get; init; }
}

/// <summary>
/// Мосты между СМИ и остальным миром: метки карты, наводки на миссии и сводка Галнета.
/// </summary>
/// <remarks>
/// <para>
/// Все построения идут поверх уже существующей ленты и не меняют ни статью, ни мир. Карта
/// получает метки с каноническим адресом, миссии — детерминированную наводку с наградой,
/// Галнет — утреннюю сводку. Это presentation-контракты: их можно подключать к карте, доске
/// контрактов и терминалу без новой сцены и без записи в golden-снимок.
/// </para>
/// <para>
/// Порядок всегда детерминирован: важность, время публикации, идентификатор. Никаких системных
/// часов, ГПСЧ и текущей культуры.
/// </para>
/// </remarks>
public static class MediaIntegration
{
    /// <summary>Лимит меток карты по умолчанию.</summary>
    public const int DefaultMarkerLimit = 32;

    /// <summary>Лимит наводок на миссии по умолчанию.</summary>
    public const int DefaultMissionLimit = 8;

    /// <summary>Срок наводки на миссию, игровые секунды (7 суток).</summary>
    public const long MissionLeadLifetimeSeconds = 604_800L;

    /// <summary>Строит метки карты из ленты.</summary>
    /// <param name="state">Состояние СМИ.</param>
    /// <param name="asOfSecond">Момент выдачи.</param>
    /// <param name="filter">Фильтр ленты или <see langword="null"/>.</param>
    /// <param name="maxCount">Максимум меток (0 — по умолчанию).</param>
    /// <exception cref="ArgumentNullException">Если состояние равно <see langword="null"/>.</exception>
    public static MediaMapMarker[] BuildMapMarkers(
        MediaState state,
        long asOfSecond,
        MediaFeedFilter? filter = null,
        int maxCount = DefaultMarkerLimit)
    {
        ArgumentNullException.ThrowIfNull(state);
        int limit = maxCount <= 0 ? DefaultMarkerLimit : maxCount;
        MediaFeedFilter effective = filter ?? new MediaFeedFilter();
        MediaArticle[] articles = state.Feed.Query(effective with { MaxCount = Math.Max(limit, 64) }, asOfSecond);
        var markers = new List<MediaMapMarker>(Math.Min(articles.Length, limit));
        for (int i = 0; i < articles.Length; i++)
        {
            markers.Add(BuildMarker(articles[i]));
        }

        markers.Sort(static (left, right) =>
        {
            if (left.Importance != right.Importance)
            {
                return right.Importance.CompareTo(left.Importance);
            }

            if (left.PublishedSecond != right.PublishedSecond)
            {
                return right.PublishedSecond.CompareTo(left.PublishedSecond);
            }

            return left.ArticleId.CompareTo(right.ArticleId);
        });
        if (markers.Count > limit)
        {
            markers.RemoveRange(limit, markers.Count - limit);
        }

        return markers.ToArray();
    }

    /// <summary>Строит метку карты из статьи.</summary>
    /// <param name="article">Статья.</param>
    /// <exception cref="ArgumentNullException">Если статья равна <see langword="null"/>.</exception>
    public static MediaMapMarker BuildMarker(MediaArticle article)
    {
        ArgumentNullException.ThrowIfNull(article);
        return new MediaMapMarker
        {
            ArticleId = article.Id,
            OutletId = article.OutletId,
            OutletName = article.OutletName,
            Title = article.Title,
            Address = article.Address,
            CoordinatesShort = article.CoordinatesShort,
            PublishedSecond = article.PublishedSecond,
            ExpireSecond = article.ExpireSecond,
            Importance = article.Importance,
            Priority = article.Priority,
            Verification = article.Verification,
            Label = string.Create(
                CultureInfo.InvariantCulture,
                $"{article.OutletName}: {article.Subject} · {article.CoordinatesShort}"),
        };
    }

    /// <summary>Строит наводки на миссии из ленты.</summary>
    /// <param name="state">Состояние СМИ.</param>
    /// <param name="asOfSecond">Момент выдачи.</param>
    /// <param name="maxCount">Максимум наводок (0 — по умолчанию).</param>
    /// <exception cref="ArgumentNullException">Если состояние равно <see langword="null"/>.</exception>
    public static MediaMissionLead[] BuildMissionLeads(
        MediaState state,
        long asOfSecond,
        int maxCount = DefaultMissionLimit)
    {
        ArgumentNullException.ThrowIfNull(state);
        int limit = maxCount <= 0 ? DefaultMissionLimit : maxCount;
        MediaArticle[] articles = state.Feed.CaptureArticles();
        var candidates = new List<MediaMissionLead>(articles.Length);
        for (int i = 0; i < articles.Length; i++)
        {
            MediaMissionLead? lead = TryBuildMissionLead(state, articles[i], asOfSecond);
            if (lead != null)
            {
                candidates.Add(lead);
            }
        }

        candidates.Sort(static (left, right) =>
        {
            if (left.Importance != right.Importance)
            {
                return right.Importance.CompareTo(left.Importance);
            }

            if (left.ExpireSecond != right.ExpireSecond)
            {
                return left.ExpireSecond.CompareTo(right.ExpireSecond);
            }

            return left.SourceArticleId.CompareTo(right.SourceArticleId);
        });
        var result = new List<MediaMissionLead>(limit);
        var seen = new HashSet<ulong>();
        for (int i = 0; i < candidates.Count && result.Count < limit; i++)
        {
            MediaMissionLead lead = candidates[i];
            MediaArticle? source = FindArticle(state, lead.SourceArticleId);
            ulong key = source?.EventId ?? lead.SourceArticleId;
            if (seen.Add(key))
            {
                result.Add(lead);
            }
        }

        return result.ToArray();
    }

    /// <summary>Пытается построить наводку на миссию из конкретной статьи.</summary>
    /// <param name="state">Состояние СМИ.</param>
    /// <param name="article">Статья.</param>
    /// <param name="asOfSecond">Момент выдачи.</param>
    /// <exception cref="ArgumentNullException">Если аргумент равен <see langword="null"/>.</exception>
    public static MediaMissionLead? TryBuildMissionLead(MediaState state, MediaArticle article, long asOfSecond)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(article);
        if (article.ExpireSecond <= asOfSecond || article.Importance < 400)
        {
            return null;
        }

        MediaMissionKind? kind = MissionKindOf(article.EventKind);
        if (!kind.HasValue)
        {
            return null;
        }

        ulong root = MediaSeeds.Root(state.WorldSeed);
        ulong leadId = MediaSeeds.For(root, MediaSeedPurpose.MissionLead, article.Id, article.PublishedSecond, 0);
        if (leadId == 0UL)
        {
            leadId = 1UL;
        }

        long reward = EstimateMissionReward(root, article);
        long expire = Math.Min(article.ExpireSecond, SaturatingAdd(asOfSecond, MissionLeadLifetimeSeconds));
        return new MediaMissionLead
        {
            LeadId = leadId,
            SourceArticleId = article.Id,
            OutletId = article.OutletId,
            Kind = kind.Value,
            KindLabel = MissionKindLabel(kind.Value),
            Title = BuildMissionTitle(kind.Value, article),
            Address = article.Address,
            CoordinatesShort = article.CoordinatesShort,
            CoordinatesFull = article.CoordinatesFull,
            RewardCredits = reward,
            ExpireSecond = expire,
            Importance = article.Importance,
            DangerLevel = article.DangerLevel,
            SourceLabel = string.Create(
                CultureInfo.InvariantCulture,
                $"{article.OutletName} · {MediaAddressFormatter.FormatDateShort(article.PublishedSecond)}"),
        };
    }

    /// <summary>Строит утреннюю сводку Галнета.</summary>
    /// <param name="state">Состояние СМИ.</param>
    /// <param name="asOfSecond">Момент выдачи.</param>
    /// <exception cref="ArgumentNullException">Если состояние равно <see langword="null"/>.</exception>
    public static MediaGalnetDigest BuildDigest(MediaState state, long asOfSecond)
    {
        ArgumentNullException.ThrowIfNull(state);
        MediaArticle[] articles = state.Feed.Query(new MediaFeedFilter { MaxCount = 64 }, asOfSecond);
        int topicCount = Enum.GetValues<MediaTopic>().Length;
        var buckets = new List<MediaArticle>[topicCount];
        for (int i = 0; i < articles.Length; i++)
        {
            int index = (int)articles[i].Topic;
            if (index < 0 || index >= topicCount)
            {
                continue;
            }

            buckets[index] ??= new List<MediaArticle>(3);
            if (buckets[index].Count < 3)
            {
                buckets[index].Add(articles[i]);
            }
        }

        var sections = new List<MediaGalnetSection>(topicCount);
        for (int i = 0; i < topicCount; i++)
        {
            List<MediaArticle>? bucket = buckets[i];
            if (bucket == null || bucket.Count == 0)
            {
                continue;
            }

            var topic = (MediaTopic)i;
            sections.Add(new MediaGalnetSection(
                topic,
                MediaText.TopicLabel(topic) + " · " + bucket.Count.ToString(CultureInfo.InvariantCulture),
                bucket.ToArray()));
        }

        int subscribed = 0;
        for (int i = 0; i < state.Outlets.Count; i++)
        {
            if (state.Feed.IsSubscribed(state.Outlets[i].Id))
            {
                subscribed++;
            }
        }

        return new MediaGalnetDigest
        {
            GeneratedSecond = asOfSecond,
            Lead = articles.Length > 0 ? articles[0] : null,
            Sections = sections,
            UnreadCount = state.Feed.UnreadCount(),
            SubscribedCount = subscribed,
            OutletCount = state.Outlets.Count,
            HeaderLine = string.Create(
                CultureInfo.InvariantCulture,
                $"ГАЛНЕТ · {MediaAddressFormatter.FormatDate(asOfSecond)} · изданий {state.Outlets.Count} · "
                + $"подписок {subscribed} · непрочитано {state.Feed.UnreadCount()}"),
        };
    }

    /// <summary>Русская подпись типа миссии.</summary>
    /// <param name="kind">Тип миссии.</param>
    public static string MissionKindLabel(MediaMissionKind kind) => kind switch
    {
        MediaMissionKind.Bounty => "Награда за поимку",
        MediaMissionKind.Escort => "Сопровождение",
        MediaMissionKind.Supply => "Снабжение",
        MediaMissionKind.Survey => "Разведка",
        MediaMissionKind.Rescue => "Спасение",
        _ => "Расследование",
    };

    private static MediaMissionKind? MissionKindOf(MediaEventKind kind) => kind switch
    {
        MediaEventKind.PlayerWanted => MediaMissionKind.Bounty,
        MediaEventKind.Contract => MediaMissionKind.Supply,
        MediaEventKind.War or MediaEventKind.Blockade => MediaMissionKind.Escort,
        MediaEventKind.Riot or MediaEventKind.Revolt or MediaEventKind.RulerChange => MediaMissionKind.Investigation,
        MediaEventKind.Epidemic
            or MediaEventKind.Disaster
            or MediaEventKind.StationDestroyed
            or MediaEventKind.SettlementDestroyed => MediaMissionKind.Rescue,
        MediaEventKind.Discovery
            or MediaEventKind.Wormhole
            or MediaEventKind.GravityAnomaly
            or MediaEventKind.GravitationalLens
            or MediaEventKind.SpaceRift
            or MediaEventKind.SignalSilence
            or MediaEventKind.Disappearance => MediaMissionKind.Survey,
        _ => null,
    };

    private static string BuildMissionTitle(MediaMissionKind kind, MediaArticle article) => kind switch
    {
        MediaMissionKind.Bounty => "Розыск: " + article.Subject,
        MediaMissionKind.Escort => "Конвой: " + article.Subject,
        MediaMissionKind.Supply => "Поставка: " + article.Subject,
        MediaMissionKind.Survey => "Разведка: " + article.Subject,
        MediaMissionKind.Rescue => "Спасение: " + article.Subject,
        _ => "Следствие: " + article.Subject,
    };

    private static long EstimateMissionReward(ulong root, MediaArticle article)
    {
        ulong hash = MediaSeeds.For(
            root,
            MediaSeedPurpose.MissionReward,
            article.Id,
            article.PublishedSecond,
            0);
        long reward = 300L + (article.Importance * 9L) + (article.DangerLevel * 2_200L) + (long)(hash % 750UL);
        return Math.Clamp(reward, 300L, 2_000_000L);
    }

    private static MediaArticle? FindArticle(MediaState state, ulong articleId)
    {
        MediaArticle[] articles = state.Feed.CaptureArticles();
        for (int i = 0; i < articles.Length; i++)
        {
            if (articles[i].Id == articleId)
            {
                return articles[i];
            }
        }

        return null;
    }

    private static long SaturatingAdd(long left, long right)
    {
        if (right > 0L && left > long.MaxValue - right)
        {
            return long.MaxValue;
        }

        return left + right;
    }
}