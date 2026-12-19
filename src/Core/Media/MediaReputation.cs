using System;
using System.Collections.Generic;
using System.Globalization;

namespace DarkSpace.Core.Media;

/// <summary>
/// Наблюдаемая репутация издания: сколько материалов, как часто подтверждается и насколько
/// можно верить ленте.
/// </summary>
/// <param name="OutletId">Идентификатор издания.</param>
/// <param name="Articles">Число статей в ленте.</param>
/// <param name="Confirmed">Подтверждённые статьи.</param>
/// <param name="Unconfirmed">Неподтверждённые статьи.</param>
/// <param name="Rumors">Слухи.</param>
/// <param name="Disputed">Оспоренные статьи.</param>
/// <param name="Retracted">Отозванные статьи.</param>
/// <param name="Accuracy01">Наблюдаемая надёжность 0..1 с учётом доверия издания.</param>
/// <param name="Label">Русская подпись уровня.</param>
public sealed record MediaOutletStanding(
    ulong OutletId,
    int Articles,
    int Confirmed,
    int Unconfirmed,
    int Rumors,
    int Disputed,
    int Retracted,
    double Accuracy01,
    string Label)
{
    /// <summary>Надёжность в процентах 0..100.</summary>
    public int AccuracyPercent => (int)Math.Round(Accuracy01 * 100.0, MidpointRounding.AwayFromZero);
}

/// <summary>
/// Считает наблюдаемую репутацию изданий по ленте: подтверждения, слухи и опровержения.
/// </summary>
/// <remarks>
/// Это презентационная метрика, а не изменение мира: она не пишет в сейв, не меняет доверие
/// издания и не влияет на экономику. Доверие издания учитывается как базовая половина оценки,
/// чтобы новое издание без статей не выглядело ни идеальным, ни провальным.
/// </remarks>
public static class MediaReputation
{
    /// <summary>Считает репутацию издания по статьям ленты.</summary>
    /// <param name="outlet">Издание.</param>
    /// <param name="articles">Статьи ленты.</param>
    /// <exception cref="ArgumentNullException">Если аргумент равен <see langword="null"/>.</exception>
    public static MediaOutletStanding Compute(MediaOutlet outlet, IReadOnlyList<MediaArticle> articles)
    {
        ArgumentNullException.ThrowIfNull(outlet);
        ArgumentNullException.ThrowIfNull(articles);
        int count = 0;
        int confirmed = 0;
        int unconfirmed = 0;
        int rumors = 0;
        int disputed = 0;
        int retracted = 0;
        double weighted = 0.0;
        for (int i = 0; i < articles.Count; i++)
        {
            MediaArticle article = articles[i];
            if (article == null || article.OutletId != outlet.Id)
            {
                continue;
            }

            count++;
            switch (article.Verification)
            {
                case MediaVerification.Confirmed:
                    confirmed++;
                    weighted += 1.0;
                    break;
                case MediaVerification.Unconfirmed:
                    unconfirmed++;
                    weighted += 0.55;
                    break;
                case MediaVerification.Rumor:
                    rumors++;
                    weighted += 0.25;
                    break;
                case MediaVerification.Disputed:
                    disputed++;
                    weighted += 0.35;
                    break;
                default:
                    retracted++;
                    weighted += 0.05;
                    break;
            }
        }

        double observed = count == 0 ? outlet.Trust / 100.0 : weighted / count;
        double accuracy = Math.Clamp((observed + (outlet.Trust / 100.0)) * 0.5, 0.0, 1.0);
        return new MediaOutletStanding(
            outlet.Id,
            count,
            confirmed,
            unconfirmed,
            rumors,
            disputed,
            retracted,
            accuracy,
            TierLabel(accuracy));
    }

    /// <summary>Считает репутацию по всем изданиям состояния.</summary>
    /// <param name="state">Состояние СМИ.</param>
    /// <exception cref="ArgumentNullException">Если состояние равно <see langword="null"/>.</exception>
    public static MediaOutletStanding[] ComputeAll(MediaState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        MediaArticle[] articles = state.Feed.CaptureArticles();
        var result = new MediaOutletStanding[state.Outlets.Count];
        for (int i = 0; i < result.Length; i++)
        {
            result[i] = Compute(state.Outlets[i], articles);
        }

        return result;
    }

    /// <summary>Русская подпись уровня надёжности.</summary>
    /// <param name="accuracy01">Надёжность 0..1.</param>
    public static string TierLabel(double accuracy01)
    {
        double safe = double.IsFinite(accuracy01) ? Math.Clamp(accuracy01, 0.0, 1.0) : 0.0;
        return safe switch
        {
            >= 0.80 => "надёжное",
            >= 0.60 => "уверенное",
            >= 0.40 => "смешанное",
            >= 0.25 => "сомнительное",
            _ => "жёлтое",
        };
    }

    /// <summary>Строка репутации для карточки издания.</summary>
    /// <param name="standing">Репутация.</param>
    /// <exception cref="ArgumentNullException">Если репутация равна <see langword="null"/>.</exception>
    public static string Line(MediaOutletStanding standing)
    {
        ArgumentNullException.ThrowIfNull(standing);
        return string.Create(
            CultureInfo.InvariantCulture,
            $"Надёжность {standing.AccuracyPercent}% ({standing.Label}) · материалов {standing.Articles} · "
            + $"слухов {standing.Rumors} · опровергнуто {standing.Retracted}");
    }
}

/// <summary>Уровень доступа к изданию.</summary>
public enum MediaAccessKind
{
    /// <summary>Свободный доступ.</summary>
    Open = 0,

    /// <summary>Доступ по подписке.</summary>
    Subscription = 1,

    /// <summary>Доступ по репутации у фракции-владельца.</summary>
    Credential = 2,
}

/// <summary>Условия доступа к изданию.</summary>
/// <param name="Kind">Уровень доступа.</param>
/// <param name="Label">Готовая подпись для UI.</param>
/// <param name="PriceCredits">Цена подписки в кредитах (0 — бесплатно).</param>
/// <param name="RequiredStanding">Нужная репутация у фракции (−1000..1000).</param>
public sealed record MediaAccess(MediaAccessKind Kind, string Label, long PriceCredits, int RequiredStanding);

/// <summary>
/// Политика доступа к изданиям: бесплатные каналы, платные аналитические и закрытые каналы
/// по репутации у фракции.
/// </summary>
/// <remarks>
/// Политика не скрывает статьи и не ломает чтение: она лишь сообщает UI, что материал идёт
/// «по подписке» или «по допуску». Сама подписка живёт в <see cref="MediaFeed"/>, а репутация
/// игрока приходит извне, поэтому золотой снимок и симуляция не меняются.
/// </remarks>
public static class MediaAccessPolicy
{
    /// <summary>Порог репутации для закрытых каналов.</summary>
    public const int CredentialStanding = 200;

    /// <summary>Оценивает доступ к изданию.</summary>
    /// <param name="outlet">Издание.</param>
    /// <param name="subscribed">Есть ли активная подписка.</param>
    /// <param name="playerStanding">Репутация игрока у фракции-владельца (−1000..1000).</param>
    /// <exception cref="ArgumentNullException">Если издание равно <see langword="null"/>.</exception>
    public static MediaAccess Evaluate(MediaOutlet outlet, bool subscribed, int playerStanding = 0)
    {
        ArgumentNullException.ThrowIfNull(outlet);
        int standing = Math.Clamp(playerStanding, -1_000, 1_000);
        if (subscribed)
        {
            return new MediaAccess(MediaAccessKind.Open, "по подписке", 0L, 0);
        }

        bool closed = outlet.Kind is MediaOutletKind.DataBroker or MediaOutletKind.CorporateWire
            && outlet.Bias == MediaBias.Propaganda;
        if (closed)
        {
            return standing >= CredentialStanding
                ? new MediaAccess(MediaAccessKind.Open, "по допуску", 0L, CredentialStanding)
                : new MediaAccess(MediaAccessKind.Credential, "нужен допуск", 0L, CredentialStanding);
        }

        bool paid = outlet.Reach == MediaReach.Galactic
            || outlet.Kind is MediaOutletKind.DataBroker or MediaOutletKind.CorporateWire or MediaOutletKind.ScienceJournal;
        if (paid)
        {
            long price = PriceOf(outlet);
            return new MediaAccess(MediaAccessKind.Subscription, "подписка " + price.ToString(CultureInfo.InvariantCulture) + " кр.", price, 0);
        }

        return new MediaAccess(MediaAccessKind.Open, "свободный доступ", 0L, 0);
    }

    /// <summary>Цена подписки для издания.</summary>
    /// <param name="outlet">Издание.</param>
    /// <exception cref="ArgumentNullException">Если издание равно <see langword="null"/>.</exception>
    public static long PriceOf(MediaOutlet outlet)
    {
        ArgumentNullException.ThrowIfNull(outlet);
        long price = 80L + (outlet.Trust * 6L) + (outlet.Reputation * 2L);
        if (outlet.Reach == MediaReach.Galactic)
        {
            price += 400L;
        }

        if (outlet.Kind == MediaOutletKind.DataBroker)
        {
            price += 500L;
        }

        return Math.Clamp(price, 60L, 5_000L);
    }
}