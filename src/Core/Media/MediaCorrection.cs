using System;
using System.Collections.Generic;
using System.Globalization;

namespace DarkSpace.Core.Media;

/// <summary>Вид уточнения или опровержения.</summary>
public enum MediaCorrectionKind
{
    /// <summary>Уточнение деталей без смены вывода.</summary>
    Correction = 0,

    /// <summary>Издание отзывает собственную публикацию.</summary>
    Retraction = 1,

    /// <summary>Издание отказывается от версии другого источника.</summary>
    Denial = 2,

    /// <summary>Слух подтверждён официально.</summary>
    RumorConfirmed = 3,

    /// <summary>Слух признан ложным.</summary>
    RumorDebunked = 4,
}

/// <summary>
/// Уточнение, опровержение или подтверждение слуха, привязанное к исходной статье и событию.
/// </summary>
/// <remarks>
/// Уточнение — это не отдельная система: оно превращается в обычную <see cref="MediaArticle"/>
/// с тем же <see cref="MediaArticle.EventId"/>, поэтому лента, версии, бейджи и сохранение
/// работают без изменений схемы. Запись <see cref="MediaCorrection"/> удобна для UI и тестов.
/// </remarks>
public sealed record MediaCorrection
{
    /// <summary>Вид уточнения.</summary>
    public required MediaCorrectionKind Kind { get; init; }

    /// <summary>Идентификатор исходной статьи.</summary>
    public required ulong OriginalArticleId { get; init; }

    /// <summary>Идентификатор события.</summary>
    public required ulong EventId { get; init; }

    /// <summary>Идентификатор издания, выпустившего уточнение.</summary>
    public required ulong OutletId { get; init; }

    /// <summary>Название издания.</summary>
    public required string OutletName { get; init; }

    /// <summary>Заголовок уточнения.</summary>
    public required string Title { get; init; }

    /// <summary>Лид уточнения.</summary>
    public required string Lead { get; init; }

    /// <summary>Абзацы уточнения.</summary>
    public required IReadOnlyList<string> Paragraphs { get; init; }

    /// <summary>Статус достоверности после уточнения.</summary>
    public required MediaVerification Verification { get; init; }

    /// <summary>Игровая секунда публикации.</summary>
    public required long PublishedSecond { get; init; }

    /// <summary>Короткая причина уточнения.</summary>
    public required string ReasonLine { get; init; }

    /// <summary>Сид уточнения.</summary>
    public required ulong Seed { get; init; }

    /// <summary>Является ли уточнение отзывом публикации.</summary>
    public bool IsRetraction => Verification == MediaVerification.Retracted;
}

/// <summary>
/// Детерминированный генератор уточнений, опровержений и подтверждений слухов.
/// </summary>
/// <remarks>
/// <para>
/// Решение «выпускать ли уточнение» зависит только от исходной статьи и издания, поэтому
/// карточка статьи не мигает между обновлениями. Время публикации зависит от переданной
/// игровой секунды, но всегда позже исходной статьи.
/// </para>
/// <para>
/// Статья-уточнение проходит те же инварианты, что и обычная: 2–5 абзацев, длины строк,
/// согласованные флаги слуха/опровержения. Схема сохранения не меняется.
/// </para>
/// </remarks>
public sealed class MediaCorrectionGenerator
{
    /// <summary>Минимальная задержка уточнения после исходной статьи, секунды.</summary>
    public const long MinFollowUpSeconds = 900L;

    /// <summary>Максимальный дополнительный разброс публикации, секунды (1 час).</summary>
    public const long MaxJitterSeconds = 3_600L;

    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; }

    /// <summary>Корневой сид домена СМИ.</summary>
    public ulong RootSeed { get; }

    /// <summary>Создаёт генератор уточнений.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    public MediaCorrectionGenerator(ulong worldSeed)
    {
        WorldSeed = worldSeed;
        RootSeed = MediaSeeds.Root(worldSeed);
    }

    /// <summary>
    /// Пытается выпустить уточнение по статье: слухи подтверждаются или разоблачаются,
    /// спорные версии получают отказ, подтверждённые — редкое уточнение деталей.
    /// </summary>
    /// <param name="original">Исходная статья.</param>
    /// <param name="outlet">Издание, выпускающее уточнение.</param>
    /// <param name="nowSecond">Текущая игровая секунда.</param>
    /// <param name="rival">Версия другого издания или <see langword="null"/>.</param>
    /// <returns>Уточнение или <see langword="null"/>, если издание решило не выпускать его.</returns>
    /// <exception cref="ArgumentNullException">Если статья или издание равны <see langword="null"/>.</exception>
    public MediaCorrection? TryGenerate(
        MediaArticle original,
        MediaOutlet outlet,
        long nowSecond,
        MediaArticle? rival = null)
    {
        ArgumentNullException.ThrowIfNull(original);
        ArgumentNullException.ThrowIfNull(outlet);
        if (original.Verification == MediaVerification.Retracted)
        {
            return null;
        }

        ulong hash = MediaSeeds.For(
            RootSeed,
            MediaSeedPurpose.ArticleCorrection,
            outlet.Id ^ MediaSeeds.Mix(original.Id),
            original.PublishedSecond,
            0);
        int roll = MediaSeeds.Permille(hash);
        int chance = original.Verification switch
        {
            MediaVerification.Rumor => 750,
            MediaVerification.Unconfirmed => 450,
            MediaVerification.Disputed => 550,
            _ => 100,
        };
        if (rival != null && rival.Verification == MediaVerification.Confirmed && original.Verification != MediaVerification.Confirmed)
        {
            chance += 200;
        }

        if (roll >= chance)
        {
            return null;
        }

        MediaCorrectionKind kind = original.Verification switch
        {
            MediaVerification.Rumor => (roll & 1) == 0 ? MediaCorrectionKind.RumorConfirmed : MediaCorrectionKind.RumorDebunked,
            MediaVerification.Disputed => MediaCorrectionKind.Denial,
            _ => MediaCorrectionKind.Correction,
        };
        return Build(original, outlet, nowSecond, kind);
    }

    /// <summary>Создаёт статью-уточнение для ленты или <see langword="null"/>.</summary>
    /// <param name="original">Исходная статья.</param>
    /// <param name="outlet">Издание.</param>
    /// <param name="nowSecond">Текущая игровая секунда.</param>
    /// <param name="rival">Версия другого издания или <see langword="null"/>.</param>
    public MediaArticle? TryGenerateArticle(
        MediaArticle original,
        MediaOutlet outlet,
        long nowSecond,
        MediaArticle? rival = null)
    {
        MediaCorrection? correction = TryGenerate(original, outlet, nowSecond, rival);
        return correction == null ? null : ToArticle(correction, original, outlet);
    }

    /// <summary>
    /// Строит уточнение заданного вида без вероятностного решения (например, ручной отзыв).
    /// </summary>
    /// <param name="original">Исходная статья.</param>
    /// <param name="outlet">Издание.</param>
    /// <param name="nowSecond">Текущая игровая секунда.</param>
    /// <param name="kind">Вид уточнения.</param>
    /// <exception cref="ArgumentNullException">Если статья или издание равны <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если вид уточнения неизвестен.</exception>
    public MediaCorrection Build(
        MediaArticle original,
        MediaOutlet outlet,
        long nowSecond,
        MediaCorrectionKind kind)
    {
        ArgumentNullException.ThrowIfNull(original);
        ArgumentNullException.ThrowIfNull(outlet);
        if (!Enum.IsDefined(typeof(MediaCorrectionKind), kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Неизвестный вид уточнения.");
        }

        original.Validate();
        outlet.Validate();
        ulong key = outlet.Id ^ MediaSeeds.Mix(original.Id);
        long baseSecond = Math.Max(Math.Max(0L, nowSecond), original.PublishedSecond + MinFollowUpSeconds);
        ulong timing = MediaSeeds.For(RootSeed, MediaSeedPurpose.CorrectionId, key, baseSecond, 1);
        long published = baseSecond + MediaSeeds.RangeLong(timing, 0L, MaxJitterSeconds + 1L);
        MediaVerification verification = VerificationOf(kind);
        string reason = ReasonOf(kind);
        string title = BuildTitle(kind, original.Subject);
        string lead = BuildLead(kind, original, outlet, reason);
        IReadOnlyList<string> paragraphs = BuildParagraphs(kind, original, outlet, reason);
        string quote = Trim("«Запись должна соответствовать фактам», — редакция «" + outlet.Name + "».", 320);
        string opinion = Trim(OpinionOf(kind, outlet), 320);
        ulong identity = MediaSeeds.For(RootSeed, MediaSeedPurpose.CorrectionId, key, published, 2);
        if (identity == 0UL || identity == original.Id)
        {
            identity = MediaSeeds.Mix(identity ^ 0xC0AD_1E57_0000_0001UL);
            if (identity == 0UL || identity == original.Id)
            {
                identity = original.Id == ulong.MaxValue ? 1UL : original.Id + 1UL;
            }
        }

        return new MediaCorrection
        {
            Kind = kind,
            OriginalArticleId = original.Id,
            EventId = original.EventId,
            OutletId = outlet.Id,
            OutletName = outlet.Name,
            Title = title,
            Lead = lead,
            Paragraphs = paragraphs,
            Verification = verification,
            PublishedSecond = published,
            ReasonLine = reason,
            Seed = identity,
        };
    }

    /// <summary>Превращает уточнение в полноценную статью ленты.</summary>
    /// <param name="correction">Уточнение.</param>
    /// <param name="original">Исходная статья.</param>
    /// <param name="outlet">Издание.</param>
    /// <exception cref="ArgumentNullException">Если аргумент равен <see langword="null"/>.</exception>
    public MediaArticle ToArticle(MediaCorrection correction, MediaArticle original, MediaOutlet outlet)
    {
        ArgumentNullException.ThrowIfNull(correction);
        ArgumentNullException.ThrowIfNull(original);
        ArgumentNullException.ThrowIfNull(outlet);
        long published = correction.PublishedSecond;
        long eventSecond = original.EventSecond;
        long expire = Math.Max(original.ExpireSecond, published + 21_600L);
        var tags = new List<string>(7)
        {
            MediaText.TopicLabel(original.Topic),
            MediaText.EventKindLabel(original.EventKind),
            MediaText.OutletKindLabel(outlet.Kind),
            MediaText.VerificationLabel(correction.Verification),
            KindTag(correction.Kind),
            "g" + original.Address.GalaxyIndex.ToString(CultureInfo.InvariantCulture),
        };
        var article = new MediaArticle
        {
            Id = correction.Seed,
            OutletId = outlet.Id,
            OutletName = outlet.Name,
            OutletKind = outlet.Kind,
            Bias = outlet.Bias,
            Tone = outlet.Tone,
            Topic = original.Topic,
            EventKind = original.EventKind,
            EventId = original.EventId,
            Subject = original.Subject,
            Address = original.Address,
            CoordinatesFull = original.CoordinatesFull,
            CoordinatesShort = original.CoordinatesShort,
            Title = correction.Title,
            Lead = correction.Lead,
            Paragraphs = correction.Paragraphs,
            SourceLine = Trim($"Источник: «{outlet.Name}»; уточнение к материалу «{original.OutletName}».", 240),
            Quote = Trim("«Запись должна соответствовать фактам», — редакция «" + outlet.Name + "».", 320),
            Opinion = Trim(OpinionOf(correction.Kind, outlet), 320),
            Verification = correction.Verification,
            Importance = original.Importance,
            DangerLevel = original.DangerLevel,
            EventSecond = eventSecond,
            PublishedSecond = published,
            DelaySeconds = published - eventSecond,
            ExpireSecond = expire,
            IsRetraction = correction.Verification == MediaVerification.Retracted,
            IsRumor = false,
            Tags = tags,
            Confidence01 = correction.Verification == MediaVerification.Confirmed ? 0.94 : 0.05,
            Seed = correction.Seed,
        };
        article.Validate();
        return article;
    }

    private static MediaVerification VerificationOf(MediaCorrectionKind kind) => kind switch
    {
        MediaCorrectionKind.Correction => MediaVerification.Confirmed,
        MediaCorrectionKind.RumorConfirmed => MediaVerification.Confirmed,
        _ => MediaVerification.Retracted,
    };

    private static string KindTag(MediaCorrectionKind kind) => kind switch
    {
        MediaCorrectionKind.Correction => "уточнение",
        MediaCorrectionKind.Retraction => "отзыв",
        MediaCorrectionKind.Denial => "отказ от версии",
        MediaCorrectionKind.RumorConfirmed => "слух подтверждён",
        _ => "слух опровергнут",
    };

    private static string ReasonOf(MediaCorrectionKind kind) => kind switch
    {
        MediaCorrectionKind.Correction => "Уточнены детали и координаты материала.",
        MediaCorrectionKind.Retraction => "Публикация отозвана редакцией.",
        MediaCorrectionKind.Denial => "Версия источника не подтвердилась.",
        MediaCorrectionKind.RumorConfirmed => "Слух подтверждён официальными данными.",
        _ => "Слух признан ложным.",
    };

    private static string BuildTitle(MediaCorrectionKind kind, string subject)
    {
        string prefix = kind switch
        {
            MediaCorrectionKind.Correction => "Уточнение: ",
            MediaCorrectionKind.Retraction => "Опровержение: ",
            MediaCorrectionKind.Denial => "Отказ от версии: ",
            MediaCorrectionKind.RumorConfirmed => "Подтверждено: ",
            _ => "Слух опровергнут: ",
        };
        return Trim(prefix + subject, MediaArticle.MaxTitleLength);
    }

    private static string BuildLead(MediaCorrectionKind kind, MediaArticle original, MediaOutlet outlet, string reason)
    {
        string text = kind switch
        {
            MediaCorrectionKind.Correction =>
                $"Редакция «{outlet.Name}» уточняет материал «{original.Title}»: {reason} Адрес события: {original.CoordinatesShort}.",
            MediaCorrectionKind.Retraction =>
                $"Редакция «{outlet.Name}» отзывает материал «{original.Title}»: {reason} Приносим извинения читателям.",
            MediaCorrectionKind.Denial =>
                $"«{outlet.Name}» не подтверждает версию «{original.OutletName}» о событии «{original.Subject}»: {reason}",
            MediaCorrectionKind.RumorConfirmed =>
                $"Слух о событии «{original.Subject}» подтверждён: {reason} Издание «{outlet.Name}» приносит благодарность источникам.",
            _ =>
                $"Слух о событии «{original.Subject}» не подтвердился: {reason} Издание «{outlet.Name}» снимает прежнюю формулировку.",
        };
        return Trim(text, MediaArticle.MaxLeadLength);
    }

    private static IReadOnlyList<string> BuildParagraphs(
        MediaCorrectionKind kind,
        MediaArticle original,
        MediaOutlet outlet,
        string reason)
    {
        var paragraphs = new List<string>(3)
        {
            Trim(
                $"Исходный материал «{original.Title}» вышел в издании «{original.OutletName}» с отметкой «{MediaText.VerificationLabel(original.Verification)}». "
                + $"Новая проверка «{outlet.Name}» изменила статус публикации на «{MediaText.VerificationLabel(VerificationOf(kind))}».",
                MediaArticle.MaxParagraphLength),
            Trim(
                $"{reason} Координаты события не изменились: {original.CoordinatesFull}.",
                MediaArticle.MaxParagraphLength),
        };
        if (kind is MediaCorrectionKind.Retraction or MediaCorrectionKind.RumorDebunked)
        {
            paragraphs.Add(Trim(
                "Редакция напоминает: слухи и непроверенные версии не являются приглашением к опасным манёврам. "
                + "Проверяйте источник и статус публикации перед вылетом.",
                MediaArticle.MaxParagraphLength));
        }

        return paragraphs;
    }

    private static string OpinionOf(MediaCorrectionKind kind, MediaOutlet outlet) => kind switch
    {
        MediaCorrectionKind.Correction => $"По мнению редакции «{outlet.Name}», точность важнее скорости.",
        MediaCorrectionKind.Retraction => $"Редакция «{outlet.Name}» считает отзыв честнее упрямства.",
        MediaCorrectionKind.Denial => $"Редакция «{outlet.Name}» советует сверять версии разных источников.",
        MediaCorrectionKind.RumorConfirmed => $"Редакция «{outlet.Name}» отмечает редкий случай подтверждённого слуха.",
        _ => $"Редакция «{outlet.Name}» обещает проверять сенсации до публикации.",
    };

    private static string Trim(string text, int maxLength)
    {
        if (text.Length <= maxLength)
        {
            return text;
        }

        return maxLength <= 1 ? text[..maxLength] : text[..(maxLength - 1)] + "…";
    }
}