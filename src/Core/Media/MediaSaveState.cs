using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using DarkSpace.Core.CosmicEvents;
using DarkSpace.Core.Factions;
using Newtonsoft.Json;

namespace DarkSpace.Core.Media;

/// <summary>Сохраняемое представление издания.</summary>
public sealed class MediaOutletSaveData
{
    /// <summary>Идентификатор.</summary>
    public ulong Id { get; set; }

    /// <summary>Архетип.</summary>
    public MediaOutletKind Kind { get; set; }

    /// <summary>Название.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Логотип.</summary>
    public string Logo { get; set; } = string.Empty;

    /// <summary>Девиз.</summary>
    public string Motto { get; set; } = string.Empty;

    /// <summary>Фракция-владелец.</summary>
    public FactionId OwnerFaction { get; set; }

    /// <summary>Имя владельца.</summary>
    public string OwnerName { get; set; } = string.Empty;

    /// <summary>Язык.</summary>
    public MediaLanguage Language { get; set; }

    /// <summary>Предвзятость.</summary>
    public MediaBias Bias { get; set; }

    /// <summary>Тон.</summary>
    public MediaTone Tone { get; set; }

    /// <summary>Аудитория.</summary>
    public MediaAudience Audience { get; set; }

    /// <summary>Дальность.</summary>
    public MediaReach Reach { get; set; }

    /// <summary>Политика проверки.</summary>
    public MediaVerificationPolicy VerificationPolicy { get; set; }

    /// <summary>Регион-якорь.</summary>
    public CosmicEventAddressData? Region { get; set; }

    /// <summary>Репутация.</summary>
    public int Reputation { get; set; }

    /// <summary>Доверие.</summary>
    public int Trust { get; set; }

    /// <summary>Сенсационность.</summary>
    public int Sensationalism { get; set; }

    /// <summary>Частота выпусков.</summary>
    public long PublicationIntervalSeconds { get; set; }

    /// <summary>Порог важности.</summary>
    public int MinimumImportance { get; set; }

    /// <summary>Сид издания.</summary>
    public ulong Seed { get; set; }

    /// <summary>Создаёт DTO из издания.</summary>
    /// <param name="outlet">Издание.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="outlet"/> равен <see langword="null"/>.</exception>
    public static MediaOutletSaveData FromOutlet(MediaOutlet outlet)
    {
        ArgumentNullException.ThrowIfNull(outlet);
        return new MediaOutletSaveData
        {
            Id = outlet.Id,
            Kind = outlet.Kind,
            Name = outlet.Name,
            Logo = outlet.Logo,
            Motto = outlet.Motto,
            OwnerFaction = outlet.OwnerFaction,
            OwnerName = outlet.OwnerName,
            Language = outlet.Language,
            Bias = outlet.Bias,
            Tone = outlet.Tone,
            Audience = outlet.Audience,
            Reach = outlet.Reach,
            VerificationPolicy = outlet.VerificationPolicy,
            Region = outlet.Region == null ? null : CosmicEventAddressData.FromAddress(outlet.Region),
            Reputation = outlet.Reputation,
            Trust = outlet.Trust,
            Sensationalism = outlet.Sensationalism,
            PublicationIntervalSeconds = outlet.PublicationIntervalSeconds,
            MinimumImportance = outlet.MinimumImportance,
            Seed = outlet.Seed,
        };
    }

    /// <summary>Пытается восстановить издание, отклоняя битые данные.</summary>
    /// <param name="outlet">Восстановленное издание или <see langword="null"/>.</param>
    public bool TryToOutlet(out MediaOutlet? outlet)
    {
        outlet = null;
        CosmicEventAddress? region = null;
        if (Region != null && (!Region.TryToAddress(out region) || region == null))
        {
            return false;
        }

        try
        {
            var restored = new MediaOutlet
            {
                Id = Id,
                Kind = Kind,
                Name = Name ?? string.Empty,
                Logo = Logo ?? string.Empty,
                Motto = Motto ?? string.Empty,
                OwnerFaction = OwnerFaction,
                OwnerName = string.IsNullOrWhiteSpace(OwnerName) ? MediaText.FactionLabel(OwnerFaction) : OwnerName,
                Language = Language,
                Bias = Bias,
                Tone = Tone,
                Audience = Audience,
                Reach = Reach,
                VerificationPolicy = VerificationPolicy,
                Region = region,
                Reputation = Math.Clamp(Reputation, 0, 100),
                Trust = Math.Clamp(Trust, 0, 100),
                Sensationalism = Math.Clamp(Sensationalism, 0, 100),
                PublicationIntervalSeconds = Math.Clamp(
                    PublicationIntervalSeconds,
                    MediaOutlet.MinIntervalSeconds,
                    MediaOutlet.MaxIntervalSeconds),
                MinimumImportance = Math.Clamp(MinimumImportance, 0, 1000),
                Seed = Seed,
            };
            restored.Validate();
            outlet = restored;
            return true;
        }
        catch (ArgumentException)
        {
            outlet = null;
            return false;
        }
    }
}

/// <summary>Сохраняемое представление статьи.</summary>
public sealed class MediaArticleSaveData
{
    /// <summary>Идентификатор статьи.</summary>
    public ulong Id { get; set; }

    /// <summary>Идентификатор издания.</summary>
    public ulong OutletId { get; set; }

    /// <summary>Название издания.</summary>
    public string OutletName { get; set; } = string.Empty;

    /// <summary>Архетип издания.</summary>
    public MediaOutletKind OutletKind { get; set; }

    /// <summary>Предвзятость.</summary>
    public MediaBias Bias { get; set; }

    /// <summary>Тон.</summary>
    public MediaTone Tone { get; set; }

    /// <summary>Тема.</summary>
    public MediaTopic Topic { get; set; }

    /// <summary>Тип события.</summary>
    public MediaEventKind EventKind { get; set; }

    /// <summary>Идентификатор события.</summary>
    public ulong EventId { get; set; }

    /// <summary>Тема события.</summary>
    public string Subject { get; set; } = string.Empty;

    /// <summary>Адрес события.</summary>
    public CosmicEventAddressData? Address { get; set; }

    /// <summary>Полные координаты.</summary>
    public string CoordinatesFull { get; set; } = string.Empty;

    /// <summary>Короткие координаты.</summary>
    public string CoordinatesShort { get; set; } = string.Empty;

    /// <summary>Заголовок.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Лид.</summary>
    public string Lead { get; set; } = string.Empty;

    /// <summary>Абзацы.</summary>
    public List<string> Paragraphs { get; set; } = new();

    /// <summary>Источник.</summary>
    public string SourceLine { get; set; } = string.Empty;

    /// <summary>Цитата.</summary>
    public string Quote { get; set; } = string.Empty;

    /// <summary>Мнение.</summary>
    public string Opinion { get; set; } = string.Empty;

    /// <summary>Статус достоверности.</summary>
    public MediaVerification Verification { get; set; }

    /// <summary>Важность.</summary>
    public int Importance { get; set; }

    /// <summary>Опасность.</summary>
    public int DangerLevel { get; set; }

    /// <summary>Секунда события.</summary>
    public long EventSecond { get; set; }

    /// <summary>Секунда публикации.</summary>
    public long PublishedSecond { get; set; }

    /// <summary>Задержка.</summary>
    public long DelaySeconds { get; set; }

    /// <summary>Секунда устаревания.</summary>
    public long ExpireSecond { get; set; }

    /// <summary>Флаг опровержения.</summary>
    public bool IsRetraction { get; set; }

    /// <summary>Флаг слуха.</summary>
    public bool IsRumor { get; set; }

    /// <summary>Теги.</summary>
    public List<string> Tags { get; set; } = new();

    /// <summary>Уверенность 0..1.</summary>
    public double Confidence01 { get; set; }

    /// <summary>Сид статьи.</summary>
    public ulong Seed { get; set; }

    /// <summary>Создаёт DTO из статьи.</summary>
    /// <param name="article">Статья.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="article"/> равен <see langword="null"/>.</exception>
    public static MediaArticleSaveData FromArticle(MediaArticle article)
    {
        ArgumentNullException.ThrowIfNull(article);
        return new MediaArticleSaveData
        {
            Id = article.Id,
            OutletId = article.OutletId,
            OutletName = article.OutletName,
            OutletKind = article.OutletKind,
            Bias = article.Bias,
            Tone = article.Tone,
            Topic = article.Topic,
            EventKind = article.EventKind,
            EventId = article.EventId,
            Subject = article.Subject,
            Address = CosmicEventAddressData.FromAddress(article.Address),
            CoordinatesFull = article.CoordinatesFull,
            CoordinatesShort = article.CoordinatesShort,
            Title = article.Title,
            Lead = article.Lead,
            Paragraphs = new List<string>(article.Paragraphs),
            SourceLine = article.SourceLine,
            Quote = article.Quote,
            Opinion = article.Opinion,
            Verification = article.Verification,
            Importance = article.Importance,
            DangerLevel = article.DangerLevel,
            EventSecond = article.EventSecond,
            PublishedSecond = article.PublishedSecond,
            DelaySeconds = article.DelaySeconds,
            ExpireSecond = article.ExpireSecond,
            IsRetraction = article.IsRetraction,
            IsRumor = article.IsRumor,
            Tags = new List<string>(article.Tags),
            Confidence01 = article.Confidence01,
            Seed = article.Seed,
        };
    }

    /// <summary>Пытается восстановить статью, отклоняя битые данные.</summary>
    /// <param name="article">Восстановленная статья или <see langword="null"/>.</param>
    public bool TryToArticle(out MediaArticle? article)
    {
        article = null;
        if (Address == null || !Address.TryToAddress(out CosmicEventAddress? address) || address == null)
        {
            return false;
        }

        try
        {
            var restored = new MediaArticle
            {
                Id = Id,
                OutletId = OutletId,
                OutletName = OutletName ?? string.Empty,
                OutletKind = OutletKind,
                Bias = Bias,
                Tone = Tone,
                Topic = Topic,
                EventKind = EventKind,
                EventId = EventId,
                Subject = Subject ?? string.Empty,
                Address = address,
                CoordinatesFull = CoordinatesFull ?? string.Empty,
                CoordinatesShort = CoordinatesShort ?? string.Empty,
                Title = Title ?? string.Empty,
                Lead = Lead ?? string.Empty,
                Paragraphs = Paragraphs == null ? Array.Empty<string>() : Paragraphs.ToArray(),
                SourceLine = SourceLine ?? string.Empty,
                Quote = Quote ?? string.Empty,
                Opinion = Opinion ?? string.Empty,
                Verification = Verification,
                Importance = Math.Clamp(Importance, 0, 1000),
                DangerLevel = Math.Clamp(DangerLevel, 0, 5),
                EventSecond = Math.Max(0L, EventSecond),
                PublishedSecond = Math.Max(0L, PublishedSecond),
                DelaySeconds = Math.Max(0L, DelaySeconds),
                ExpireSecond = Math.Max(0L, ExpireSecond),
                IsRetraction = Verification == MediaVerification.Retracted,
                IsRumor = Verification == MediaVerification.Rumor,
                Tags = Tags == null ? Array.Empty<string>() : Tags.ToArray(),
                Confidence01 = double.IsFinite(Confidence01) ? Math.Clamp(Confidence01, 0.0, 1.0) : 0.0,
                Seed = Seed,
            };
            restored.Validate();
            article = restored;
            return true;
        }
        catch (ArgumentException)
        {
            article = null;
            return false;
        }
    }
}

/// <summary>Сохраняемая подписка.</summary>
public sealed class MediaSubscriptionSaveData
{
    /// <summary>Идентификатор издания.</summary>
    public ulong OutletId { get; set; }

    /// <summary>Включена ли подписка.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Приоритет 0..3.</summary>
    public int Priority { get; set; }
}

/// <summary>Сохраняемое состояние ленты.</summary>
public sealed class MediaFeedSaveData
{
    /// <summary>Игровая секунда ленты.</summary>
    public long ClockSecond { get; set; }

    /// <summary>Всего добавлено.</summary>
    public long AddedTotal { get; set; }

    /// <summary>Всего отброшено.</summary>
    public long DroppedTotal { get; set; }

    /// <summary>Всего прочитано.</summary>
    public long ReadTotal { get; set; }

    /// <summary>Статьи (старые → новые).</summary>
    public List<MediaArticleSaveData> Articles { get; set; } = new();

    /// <summary>Подписки.</summary>
    public List<MediaSubscriptionSaveData> Subscriptions { get; set; } = new();

    /// <summary>Прочитанные идентификаторы.</summary>
    public List<ulong> ReadArticleIds { get; set; } = new();
}

/// <summary>
/// Сохраняемое состояние инопланетных СМИ (schema 1): издания, лента, подписки и прочитанное.
/// </summary>
/// <remarks>
/// Состояние не входит в <c>SimulationSnapshot</c> и не меняет golden-снимки: это отдельный
/// презентационный слой, который можно потерять без последствий для физики и экономики.
/// </remarks>
public sealed class MediaSaveState
{
    /// <summary>Текущая версия схемы.</summary>
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerSettings JsonSettings = new()
    {
        Formatting = Formatting.None,
        Culture = CultureInfo.InvariantCulture,
        TypeNameHandling = TypeNameHandling.None,
        NullValueHandling = NullValueHandling.Include,
    };

    /// <summary>Версия схемы.</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Версия контента каталога.</summary>
    public int ContentVersion { get; set; } = MediaSeeds.ContentVersion;

    /// <summary>Версия правил генерации.</summary>
    public int RulesetVersion { get; set; } = MediaSeeds.RulesetVersion;

    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Издания.</summary>
    public List<MediaOutletSaveData> Outlets { get; set; } = new();

    /// <summary>Лента.</summary>
    public MediaFeedSaveData Feed { get; set; } = new();

    /// <summary>Создаёт снимок из состояния.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="outlets">Издания.</param>
    /// <param name="feed">Лента.</param>
    /// <exception cref="ArgumentNullException">Если набор или лента равны <see langword="null"/>.</exception>
    public static MediaSaveState Create(ulong worldSeed, IReadOnlyList<MediaOutlet> outlets, MediaFeed feed)
    {
        ArgumentNullException.ThrowIfNull(outlets);
        ArgumentNullException.ThrowIfNull(feed);
        var state = new MediaSaveState
        {
            WorldSeed = worldSeed,
            SchemaVersion = CurrentSchemaVersion,
            ContentVersion = MediaSeeds.ContentVersion,
            RulesetVersion = MediaSeeds.RulesetVersion,
            Feed = new MediaFeedSaveData
            {
                ClockSecond = feed.ClockSecond,
                AddedTotal = feed.AddedTotal,
                DroppedTotal = feed.DroppedTotal,
                ReadTotal = feed.ReadTotal,
            },
        };
        for (int i = 0; i < outlets.Count; i++)
        {
            state.Outlets.Add(MediaOutletSaveData.FromOutlet(outlets[i]));
        }

        MediaArticle[] articles = feed.CaptureArticles();
        for (int i = 0; i < articles.Length; i++)
        {
            state.Feed.Articles.Add(MediaArticleSaveData.FromArticle(articles[i]));
        }

        MediaSubscription[] subscriptions = feed.CaptureSubscriptions();
        for (int i = 0; i < subscriptions.Length; i++)
        {
            MediaSubscription subscription = subscriptions[i];
            state.Feed.Subscriptions.Add(new MediaSubscriptionSaveData
            {
                OutletId = subscription.OutletId,
                Enabled = subscription.Enabled,
                Priority = subscription.Priority,
            });
        }

        ulong[] readIds = feed.CaptureReadIds();
        state.Feed.ReadArticleIds.AddRange(readIds);
        return state;
    }

    /// <summary>Возвращает исправленную копию состояния (клампы, отброшенные записи).</summary>
    public MediaSaveState Clamped()
    {
        var result = new MediaSaveState
        {
            SchemaVersion = Math.Clamp(SchemaVersion, 1, CurrentSchemaVersion),
            ContentVersion = Math.Max(0, ContentVersion),
            RulesetVersion = Math.Max(0, RulesetVersion),
            WorldSeed = WorldSeed,
        };

        var outletIds = new HashSet<ulong>();
        IReadOnlyList<MediaOutletSaveData> outletSource = Outlets
            ?? (IReadOnlyList<MediaOutletSaveData>)Array.Empty<MediaOutletSaveData>();
        for (int i = 0; i < outletSource.Count && result.Outlets.Count < MediaState.MaxOutlets; i++)
        {
            MediaOutletSaveData? data = outletSource[i];
            if (data == null || !data.TryToOutlet(out MediaOutlet? outlet) || outlet == null || !outletIds.Add(outlet.Id))
            {
                continue;
            }

            result.Outlets.Add(MediaOutletSaveData.FromOutlet(outlet));
        }

        MediaFeedSaveData source = Feed ?? new MediaFeedSaveData();
        var feed = new MediaFeedSaveData
        {
            ClockSecond = Math.Max(0L, source.ClockSecond),
            AddedTotal = Math.Max(0L, source.AddedTotal),
            DroppedTotal = Math.Max(0L, source.DroppedTotal),
            ReadTotal = Math.Max(0L, source.ReadTotal),
        };
        var articleIds = new HashSet<ulong>();
        IReadOnlyList<MediaArticleSaveData> articleSource = source.Articles
            ?? (IReadOnlyList<MediaArticleSaveData>)Array.Empty<MediaArticleSaveData>();
        for (int i = 0; i < articleSource.Count; i++)
        {
            MediaArticleSaveData? data = articleSource[i];
            if (data == null || !data.TryToArticle(out MediaArticle? article) || article == null || !articleIds.Add(article.Id))
            {
                continue;
            }

            feed.Articles.Add(MediaArticleSaveData.FromArticle(article));
        }

        TrimFeed(feed);
        articleIds.Clear();
        foreach (MediaArticleSaveData article in feed.Articles)
        {
            articleIds.Add(article.Id);
        }

        var subscriptionIds = new HashSet<ulong>();
        IReadOnlyList<MediaSubscriptionSaveData> subscriptionSource = source.Subscriptions
            ?? (IReadOnlyList<MediaSubscriptionSaveData>)Array.Empty<MediaSubscriptionSaveData>();
        for (int i = 0; i < subscriptionSource.Count; i++)
        {
            MediaSubscriptionSaveData? data = subscriptionSource[i];
            if (data == null || !outletIds.Contains(data.OutletId) || !subscriptionIds.Add(data.OutletId))
            {
                continue;
            }

            feed.Subscriptions.Add(new MediaSubscriptionSaveData
            {
                OutletId = data.OutletId,
                Enabled = data.Enabled,
                Priority = Math.Clamp(data.Priority, 0, 3),
            });
        }

        var readIds = new HashSet<ulong>();
        IReadOnlyList<ulong> readSource = source.ReadArticleIds
            ?? (IReadOnlyList<ulong>)Array.Empty<ulong>();
        for (int i = 0; i < readSource.Count; i++)
        {
            if (articleIds.Contains(readSource[i]) && readIds.Add(readSource[i]))
            {
                feed.ReadArticleIds.Add(readSource[i]);
            }
        }

        result.Feed = feed;
        return result;
    }

    /// <summary>Сериализует состояние в детерминированную JSON-строку.</summary>
    /// <param name="state">Состояние.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static string ToJson(MediaSaveState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return JsonConvert.SerializeObject(state, JsonSettings);
    }

    /// <summary>Десериализует состояние из JSON-строки без исправлений.</summary>
    /// <param name="json">JSON.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст или повреждён.</exception>
    public static MediaSaveState FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустое состояние СМИ.");
        }

        try
        {
            MediaSaveState? state = JsonConvert.DeserializeObject<MediaSaveState>(json, JsonSettings);
            if (state == null)
            {
                throw new InvalidDataException("Состояние СМИ не содержит данных.");
            }

            return state;
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Состояние СМИ повреждено.", ex);
        }
    }

    /// <summary>
    /// Пытается загрузить состояние: пустой/битый JSON даёт пустое состояние и статус,
    /// а частично испорченные поля — <see cref="MediaStateLoadStatus.Repaired"/>.
    /// </summary>
    /// <param name="json">JSON (может быть <see langword="null"/>).</param>
    /// <param name="state">Загруженное состояние; никогда не <see langword="null"/>.</param>
    public static MediaStateLoadStatus TryLoad(string? json, out MediaSaveState state)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            state = new MediaSaveState();
            return MediaStateLoadStatus.Empty;
        }

        MediaSaveState loaded;
        try
        {
            loaded = FromJson(json);
        }
        catch (InvalidDataException)
        {
            state = new MediaSaveState();
            return MediaStateLoadStatus.Corrupt;
        }

        MediaSaveState clamped = loaded.Clamped();
        state = clamped;
        return string.Equals(ToJson(loaded), ToJson(clamped), StringComparison.Ordinal)
            ? MediaStateLoadStatus.Ok
            : MediaStateLoadStatus.Repaired;
    }

    private static void TrimFeed(MediaFeedSaveData feed)
    {
        while (feed.Articles.Count > MediaFeed.MaxArticles)
        {
            int oldest = 0;
            for (int i = 1; i < feed.Articles.Count; i++)
            {
                MediaArticleSaveData candidate = feed.Articles[i];
                MediaArticleSaveData current = feed.Articles[oldest];
                if (candidate.PublishedSecond < current.PublishedSecond
                    || (candidate.PublishedSecond == current.PublishedSecond && candidate.Id < current.Id))
                {
                    oldest = i;
                }
            }

            feed.Articles.RemoveAt(oldest);
        }
    }
}