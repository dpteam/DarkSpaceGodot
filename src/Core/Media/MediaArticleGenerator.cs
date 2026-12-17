using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.CosmicEvents;

namespace DarkSpace.Core.Media;

/// <summary>Результат выпуска одного события несколькими изданиями.</summary>
/// <param name="Signal">Исходный сигнал события.</param>
/// <param name="Articles">Опубликованные версии.</param>
/// <param name="SilentOutlets">Издания, которые решили промолчать.</param>
public sealed record MediaEdition(
    MediaEventSignal Signal,
    IReadOnlyList<MediaArticle> Articles,
    IReadOnlyList<MediaOutlet> SilentOutlets)
{
    /// <summary>Находит версию конкретного издания.</summary>
    /// <param name="outletId">Идентификатор издания.</param>
    /// <returns>Статья или <see langword="null"/>.</returns>
    public MediaArticle? FindArticle(ulong outletId)
    {
        for (int i = 0; i < Articles.Count; i++)
        {
            if (Articles[i].OutletId == outletId)
            {
                return Articles[i];
            }
        }

        return null;
    }
}

/// <summary>
/// Детерминированный генератор новостей из A-Life: превращает космическое или социальное
/// событие в разные версии у разных изданий.
/// </summary>
/// <remarks>
/// <para>
/// Генератор не хранит состояния: статья полностью выводится из <c>(worldSeed, outlet, signal)</c>.
/// Он выбирает шаблон по семье события и тону издания, подставляет точные координаты,
/// дистанцию, направление и игровую дату, затем назначает достоверность и задержку публикации.
/// </para>
/// <para>
/// Разные издания видят одно событие по-разному: таблоид преувеличивает, государственный канал
/// подтверждает официальную линию, оппозиция оспаривает или отзывает версию, а издание с высоким
/// порогом важности может промолчать. Всё это воспроизводится по сиду и не зависит от
/// системных часов, ГПСЧ, глобальных идентификаторов, строковых хешей и текущей культуры.
/// </para>
/// </remarks>
public sealed class MediaArticleGenerator
{
    /// <summary>Максимальная задержка публикации, игровые секунды (30 суток).</summary>
    public const long MaxDelaySeconds = 2_592_000L;

    /// <summary>Минимальный срок жизни статьи, игровые секунды (1 час).</summary>
    public const long MinLifetimeSeconds = 3_600L;

    /// <summary>Максимальный срок жизни статьи, игровые секунды (30 суток).</summary>
    public const long MaxLifetimeSeconds = 2_592_000L;

    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; }

    /// <summary>Корневой сид домена СМИ.</summary>
    public ulong RootSeed { get; }

    /// <summary>Создаёт генератор статей.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    public MediaArticleGenerator(ulong worldSeed)
    {
        WorldSeed = worldSeed;
        RootSeed = MediaSeeds.Root(worldSeed);
    }

    /// <summary>Задержка публикации события изданием, игровые секунды.</summary>
    /// <param name="outlet">Издание.</param>
    /// <param name="signal">Событие.</param>
    /// <exception cref="ArgumentNullException">Если аргумент равен <see langword="null"/>.</exception>
    public long ComputeDelaySeconds(MediaOutlet outlet, MediaEventSignal signal)
    {
        ArgumentNullException.ThrowIfNull(outlet);
        ArgumentNullException.ThrowIfNull(signal);
        long reachBase = outlet.Reach switch
        {
            MediaReach.Local => 0L,
            MediaReach.Regional => 1_800L,
            _ => 7_200L,
        };
        long levelLag = (long)(int)signal.Address.Level * 600L;
        long cadenceLag = outlet.PublicationIntervalSeconds / 6L;
        ulong hash = MediaSeeds.For(
            RootSeed,
            MediaSeedPurpose.ArticleDelay,
            outlet.Id ^ MediaSeeds.Mix(signal.EventId),
            signal.EventSecond,
            0);
        long jitter = MediaSeeds.RangeLong(hash, 0L, 900L);
        long delay = reachBase + levelLag + cadenceLag + jitter;
        return Math.Clamp(delay, 0L, MaxDelaySeconds);
    }

    /// <summary>Срок жизни статьи до устаревания, игровые секунды.</summary>
    /// <param name="outlet">Издание.</param>
    /// <param name="signal">Событие.</param>
    /// <exception cref="ArgumentNullException">Если аргумент равен <see langword="null"/>.</exception>
    public long ComputeLifetimeSeconds(MediaOutlet outlet, MediaEventSignal signal)
    {
        ArgumentNullException.ThrowIfNull(outlet);
        ArgumentNullException.ThrowIfNull(signal);
        long span = 21_600L + (outlet.PublicationIntervalSeconds * 2L) + (signal.Importance * 12L);
        return Math.Clamp(span, MinLifetimeSeconds, MaxLifetimeSeconds);
    }

    /// <summary>Определяет статус достоверности статьи по политике издания.</summary>
    /// <param name="outlet">Издание.</param>
    /// <param name="signal">Событие.</param>
    /// <exception cref="ArgumentNullException">Если аргумент равен <see langword="null"/>.</exception>
    public MediaVerification DetermineVerification(MediaOutlet outlet, MediaEventSignal signal)
    {
        ArgumentNullException.ThrowIfNull(outlet);
        ArgumentNullException.ThrowIfNull(signal);
        ulong hash = MediaSeeds.For(
            RootSeed,
            MediaSeedPurpose.ArticleVerification,
            outlet.Id ^ MediaSeeds.Mix(signal.EventId),
            signal.EventSecond,
            1);
        int roll = MediaSeeds.Permille(hash);
        bool political = signal.Topic is MediaTopic.Politics or MediaTopic.Crime or MediaTopic.War;
        return outlet.VerificationPolicy switch
        {
            MediaVerificationPolicy.VerifyFirst => signal.Importance >= 450 || signal.DangerLevel >= 3 || roll < 500
                ? MediaVerification.Confirmed
                : MediaVerification.Unconfirmed,
            MediaVerificationPolicy.PublishRumors => roll < 450
                ? MediaVerification.Rumor
                : signal.Importance >= 650 ? MediaVerification.Confirmed : MediaVerification.Unconfirmed,
            MediaVerificationPolicy.FollowLine => political && roll < 200
                ? MediaVerification.Disputed
                : signal.Kind is MediaEventKind.SignalSilence or MediaEventKind.Disappearance
                    ? MediaVerification.Unconfirmed
                    : MediaVerification.Confirmed,
            MediaVerificationPolicy.PeerReview => signal.Importance >= 400 || roll < 550
                ? MediaVerification.Confirmed
                : MediaVerification.Unconfirmed,
            MediaVerificationPolicy.DenyOpposition => political && roll < 220
                ? MediaVerification.Retracted
                : political ? MediaVerification.Disputed : MediaVerification.Unconfirmed,
            _ => roll < 520 ? MediaVerification.Rumor : MediaVerification.Unconfirmed,
        };
    }

    /// <summary>
    /// Решает, будет ли издание публиковать событие: порог важности и шанс промолчать.
    /// </summary>
    /// <param name="outlet">Издание.</param>
    /// <param name="signal">Событие.</param>
    /// <exception cref="ArgumentNullException">Если аргумент равен <see langword="null"/>.</exception>
    public bool ShouldPublish(MediaOutlet outlet, MediaEventSignal signal)
    {
        ArgumentNullException.ThrowIfNull(outlet);
        ArgumentNullException.ThrowIfNull(signal);
        if (signal.Importance < outlet.MinimumImportance)
        {
            return false;
        }

        MediaOutletDefinition? definition = MediaOutletCatalog.Find(outlet.Kind);
        int silencePermille = definition?.SilencePermille ?? 50;
        ulong hash = MediaSeeds.For(
            RootSeed,
            MediaSeedPurpose.ArticleSilence,
            outlet.Id ^ MediaSeeds.Mix(signal.EventId),
            signal.EventSecond,
            2);
        return MediaSeeds.Permille(hash) >= silencePermille;
    }

    /// <summary>Публикует событие от одного издания.</summary>
    /// <param name="outlet">Издание.</param>
    /// <param name="signal">Событие.</param>
    /// <param name="observer">Наблюдатель для дистанции и направления; по умолчанию — адрес события.</param>
    /// <exception cref="ArgumentNullException">Если издание или сигнал равны <see langword="null"/>.</exception>
    public MediaArticle Generate(
        MediaOutlet outlet,
        MediaEventSignal signal,
        CosmicEventAddress? observer = null)
    {
        ArgumentNullException.ThrowIfNull(outlet);
        ArgumentNullException.ThrowIfNull(signal);
        outlet.Validate();
        signal.Validate();
        CosmicEventAddress viewpoint = observer ?? signal.Address;
        long delay = ComputeDelaySeconds(outlet, signal);
        long published = SaturatingAdd(signal.EventSecond, delay);
        long expire = SaturatingAdd(published, ComputeLifetimeSeconds(outlet, signal));
        MediaVerification verification = DetermineVerification(outlet, signal);
        ulong identity = MediaSeeds.For(
            RootSeed,
            MediaSeedPurpose.ArticleId,
            outlet.Id ^ MediaSeeds.Mix(signal.EventId),
            published,
            0);
        ulong variantHash = MediaSeeds.For(
            RootSeed,
            MediaSeedPurpose.ArticleVariant,
            outlet.Id ^ MediaSeeds.Mix(signal.EventId),
            published,
            3);
        ulong voiceHash = MediaSeeds.For(
            RootSeed,
            MediaSeedPurpose.ArticleVoice,
            outlet.Id ^ MediaSeeds.Mix(signal.EventId),
            published,
            4);
        ulong numbersHash = MediaSeeds.For(
            RootSeed,
            MediaSeedPurpose.ArticleNumbers,
            outlet.Id ^ MediaSeeds.Mix(signal.EventId),
            published,
            5);

        string coordinatesFull = MediaAddressFormatter.FormatFull(signal.Address, viewpoint, signal.EventSecond);
        string coordinatesShort = MediaAddressFormatter.FormatShort(signal.Address, viewpoint, signal.EventSecond);
        var values = BuildValues(
            outlet,
            signal,
            viewpoint,
            verification,
            coordinatesFull,
            coordinatesShort,
            published,
            numbersHash);
        int titleVariant = MediaSeeds.Range(variantHash, 0, 3);
        int bodyVariant = MediaSeeds.Range(variantHash >> 11, 0, 2);
        int voiceVariant = MediaSeeds.Range(voiceHash, 0, 2);
        string title = Trim(Render(MediaTemplateLibrary.Title(outlet.Tone, titleVariant), values), MediaArticle.MaxTitleLength);
        string lead = Trim(Render(MediaTemplateLibrary.Lead(outlet.Tone, voiceVariant), values), MediaArticle.MaxLeadLength);
        string context = Render(MediaTemplateLibrary.Context(signal.Family, bodyVariant), values);
        string consequence = Render(MediaTemplateLibrary.Consequence(signal.Family, bodyVariant), values);
        string position = Render(MediaTemplateLibrary.Position(voiceVariant), values);
        string quote = Render(MediaTemplateLibrary.Quote(outlet.Tone, voiceVariant), values);
        string opinion = Render(MediaTemplateLibrary.Opinion(outlet.Bias, voiceVariant), values);
        string source = Render(MediaTemplateLibrary.Source(), values);
        string verificationNote = MediaTemplateLibrary.VerificationNote(verification) + " " + source;

        var optional = new List<string>(6) { consequence, position };
        if (!string.IsNullOrWhiteSpace(signal.Detail))
        {
            optional.Add(Render(MediaTemplateLibrary.Detail(voiceVariant), values));
        }

        if (!string.IsNullOrWhiteSpace(signal.ActorName))
        {
            optional.Add(Render(MediaTemplateLibrary.Actor(voiceVariant), values));
        }

        optional.Add(quote);
        optional.Add(opinion);
        if (outlet.Bias == MediaBias.Sensational)
        {
            optional.Add(Render(MediaTemplateLibrary.Exaggeration(bodyVariant), values));
        }

        int extraCount = MediaSeeds.Range(variantHash >> 23, 0, 4);
        int offset = MediaSeeds.Range(variantHash >> 31, 0, optional.Count);
        var paragraphs = new List<string>(MediaArticle.MaxParagraphs) { context };
        for (int i = 0; i < extraCount; i++)
        {
            paragraphs.Add(optional[(offset + i) % optional.Count]);
        }

        paragraphs.Add(verificationNote);

        var article = new MediaArticle
        {
            Id = identity,
            OutletId = outlet.Id,
            OutletName = outlet.Name,
            OutletKind = outlet.Kind,
            Bias = outlet.Bias,
            Tone = outlet.Tone,
            Topic = signal.Topic,
            EventKind = signal.Kind,
            EventId = signal.EventId,
            Subject = signal.Subject,
            Address = signal.Address,
            CoordinatesFull = coordinatesFull,
            CoordinatesShort = coordinatesShort,
            Title = title,
            Lead = lead,
            Paragraphs = paragraphs,
            SourceLine = source,
            Quote = quote,
            Opinion = opinion,
            Verification = verification,
            Importance = signal.Importance,
            DangerLevel = signal.DangerLevel,
            EventSecond = signal.EventSecond,
            PublishedSecond = published,
            DelaySeconds = delay,
            ExpireSecond = expire,
            IsRetraction = verification == MediaVerification.Retracted,
            IsRumor = verification == MediaVerification.Rumor,
            Tags = BuildTags(outlet, signal, verification),
            Confidence01 = ComputeConfidence(verification, numbersHash),
            Seed = identity,
        };
        article.Validate();
        return article;
    }

    /// <summary>Публикует событие от набора изданий; часть изданий может промолчать.</summary>
    /// <param name="outlets">Издания.</param>
    /// <param name="signal">Событие.</param>
    /// <param name="observer">Наблюдатель для дистанции и направления; по умолчанию — адрес события.</param>
    /// <exception cref="ArgumentNullException">Если набор или сигнал равны <see langword="null"/>.</exception>
    public MediaEdition GenerateEdition(
        IReadOnlyList<MediaOutlet> outlets,
        MediaEventSignal signal,
        CosmicEventAddress? observer = null)
    {
        ArgumentNullException.ThrowIfNull(outlets);
        ArgumentNullException.ThrowIfNull(signal);
        signal.Validate();
        CosmicEventAddress viewpoint = observer ?? signal.Address;
        var articles = new List<MediaArticle>(outlets.Count);
        var silent = new List<MediaOutlet>();
        var seen = new HashSet<ulong>();
        for (int i = 0; i < outlets.Count; i++)
        {
            MediaOutlet? outlet = outlets[i];
            if (outlet == null || !seen.Add(outlet.Id))
            {
                continue;
            }

            if (!ShouldPublish(outlet, signal))
            {
                silent.Add(outlet);
                continue;
            }

            articles.Add(Generate(outlet, signal, viewpoint));
        }

        return new MediaEdition(signal, articles, silent);
    }

    private static Dictionary<string, string> BuildValues(
        MediaOutlet outlet,
        MediaEventSignal signal,
        CosmicEventAddress viewpoint,
        MediaVerification verification,
        string coordinatesFull,
        string coordinatesShort,
        long published,
        ulong numbersHash)
    {
        int noise = MediaSeeds.Range(numbersHash, 10, 90);
        var values = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["subject"] = signal.Subject,
            ["address"] = coordinatesFull,
            ["short"] = coordinatesShort,
            ["place"] = signal.Address.FormatShort(),
            ["distance"] = MediaAddressFormatter.FormatDistance(viewpoint, signal.Address),
            ["direction"] = MediaAddressFormatter.FormatDirection(viewpoint, signal.Address),
            ["date"] = MediaAddressFormatter.FormatDate(signal.EventSecond),
            ["published"] = MediaAddressFormatter.FormatDate(published),
            ["outlet"] = outlet.Name,
            ["owner"] = outlet.OwnerName,
            ["verification"] = MediaText.VerificationLabel(verification),
            ["danger"] = signal.DangerLevel.ToString(CultureInfo.InvariantCulture),
            ["importance"] = signal.Importance.ToString(CultureInfo.InvariantCulture),
            ["noise"] = noise.ToString(CultureInfo.InvariantCulture),
            ["actor"] = string.IsNullOrWhiteSpace(signal.ActorName) ? "неназванный источник" : signal.ActorName,
            ["detail"] = string.IsNullOrWhiteSpace(signal.Detail) ? "Подробности уточняются." : signal.Detail,
            ["cluster"] = signal.Address.ClusterIndex.ToString(CultureInfo.InvariantCulture),
            ["group"] = signal.Address.GroupIndex.ToString(CultureInfo.InvariantCulture),
            ["galaxy"] = signal.Address.GalaxyIndex.ToString(CultureInfo.InvariantCulture),
            ["sector"] = signal.Address.SectorIndex.ToString(CultureInfo.InvariantCulture),
            ["system"] = signal.Address.SystemIndex.ToString(CultureInfo.InvariantCulture),
            ["body"] = signal.Address.BodyIndex.ToString(CultureInfo.InvariantCulture),
        };
        return values;
    }

    private static string Render(string template, IReadOnlyDictionary<string, string> values)
    {
        string result = template;
        foreach (KeyValuePair<string, string> pair in values)
        {
            result = result.Replace("{" + pair.Key + "}", pair.Value, StringComparison.Ordinal);
        }

        return result;
    }

    private static IReadOnlyList<string> BuildTags(
        MediaOutlet outlet,
        MediaEventSignal signal,
        MediaVerification verification)
    {
        var tags = new List<string>(7)
        {
            MediaText.TopicLabel(signal.Topic),
            MediaText.EventKindLabel(signal.Kind),
            MediaText.OutletKindLabel(outlet.Kind),
            MediaText.VerificationLabel(verification),
            "g" + signal.Address.GalaxyIndex.ToString(CultureInfo.InvariantCulture),
            "s" + signal.Address.SystemIndex.ToString(CultureInfo.InvariantCulture),
        };
        return tags;
    }

    private static double ComputeConfidence(MediaVerification verification, ulong hash)
    {
        double ratio = MediaSeeds.Ratio(MediaSeeds.Mix(hash));
        return verification switch
        {
            MediaVerification.Confirmed => 0.85 + (ratio * 0.14),
            MediaVerification.Unconfirmed => 0.35 + (ratio * 0.25),
            MediaVerification.Rumor => 0.10 + (ratio * 0.20),
            MediaVerification.Disputed => 0.40 + (ratio * 0.20),
            _ => ratio * 0.08,
        };
    }

    private static string Trim(string text, int maxLength)
    {
        if (text.Length <= maxLength)
        {
            return text;
        }

        return maxLength <= 1 ? text.Substring(0, maxLength) : text.Substring(0, maxLength - 1) + "…";
    }

    private static long SaturatingAdd(long left, long right)
    {
        if (right > 0 && left > long.MaxValue - right)
        {
            return long.MaxValue;
        }

        return left + right;
    }
}