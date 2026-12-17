using System;
using DarkSpace.Core.CosmicEvents;
using DarkSpace.Core.Factions;
using DarkSpace.Core.Media;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Общий набор данных для тестов инопланетных СМИ: мировой сид, адреса, генераторы и
/// быстрые фабрики изданий/сигналов/статей.
/// </summary>
internal static class MediaTestKit
{
    /// <summary>Мировой сид тестов.</summary>
    public const ulong WorldSeed = 0x0AED1AUL;

    /// <summary>Сид владельца изданий.</summary>
    public const ulong OwnerSeed = 0xA11E4UL;

    /// <summary>Генератор изданий.</summary>
    public static MediaOutletGenerator OutletGenerator { get; } = new(WorldSeed);

    /// <summary>Генератор статей.</summary>
    public static MediaArticleGenerator ArticleGenerator { get; } = new(WorldSeed);

    /// <summary>Наблюдатель: система KX-7.</summary>
    public static CosmicEventAddress Observer => CosmicEventAddress.System(0, 0, 1, 2, 7, "KX-7");

    /// <summary>Адрес тела KX-7 III.</summary>
    public static CosmicEventAddress Target => CosmicEventAddress.Body(0, 0, 1, 2, 7, 3, "KX-7", "KX-7 III");

    /// <summary>Создаёт издание заданного архетипа.</summary>
    /// <param name="kind">Архетип.</param>
    /// <param name="faction">Фракция.</param>
    /// <param name="index">Номер издания.</param>
    /// <param name="minimumImportance">Порог важности или −1 — оставить сгенерированный.</param>
    public static MediaOutlet Outlet(
        MediaOutletKind kind = MediaOutletKind.NewsAgency,
        FactionId faction = FactionId.VoidSyndicate,
        int index = 0,
        int minimumImportance = -1)
    {
        MediaOutlet outlet = OutletGenerator.Generate(OwnerSeed, index, faction, kind);
        if (minimumImportance >= 0)
        {
            outlet = outlet with { MinimumImportance = minimumImportance };
            outlet.Validate();
        }

        return outlet;
    }

    /// <summary>Создаёт сигнал события.</summary>
    public static MediaEventSignal Signal(
        MediaEventKind kind = MediaEventKind.Supernova,
        ulong eventId = 42UL,
        int importance = 600,
        int dangerLevel = 4,
        long eventSecond = 1_000L,
        string subject = "Сверхновая",
        string detail = "Ударная волна идёт по системе.",
        string actorName = "")
        => MediaEventSignal.Create(
            kind,
            subject,
            Target,
            eventSecond,
            eventId,
            importance,
            dangerLevel,
            detail,
            actorName);

    /// <summary>Публикует событие от издания для наблюдателя тестов.</summary>
    public static MediaArticle Article(
        MediaOutlet outlet,
        MediaEventKind kind = MediaEventKind.Supernova,
        ulong eventId = 42UL,
        int importance = 600,
        long eventSecond = 1_000L)
        => ArticleGenerator.Generate(outlet, Signal(kind, eventId, importance, eventSecond: eventSecond), Observer);

    /// <summary>Меняет времена статьи и проверяет инварианты.</summary>
    public static MediaArticle WithTimes(MediaArticle article, long eventSecond, long publishedSecond, long expireSecond)
    {
        MediaArticle shifted = article with
        {
            EventSecond = eventSecond,
            PublishedSecond = publishedSecond,
            DelaySeconds = publishedSecond - eventSecond,
            ExpireSecond = expireSecond,
        };
        shifted.Validate();
        return shifted;
    }
}