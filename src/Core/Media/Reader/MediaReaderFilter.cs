using System;
using DarkSpace.Core.Factions;

namespace DarkSpace.Core.Media.Reader;

/// <summary>
/// Фильтр панели чтения: тема, статус, издание, регион, важность, поиск, подписки,
/// закладки и устаревшие статьи.
/// </summary>
/// <remarks>
/// <para>
/// Фильтр — чистая запись без состояния: он не знает о ленте и не сортирует. Отбор выполняется
/// через <see cref="MediaFeedFilter.Match"/>, чтобы правила темы/региона/достоверности не
/// дублировались между лентой и читателем. Дополнительно читатель умеет отбирать только закладки
/// и (по умолчанию) показывает устаревшие выпуски как архив газеты.
/// </para>
/// <para>
/// Поиск сравнивает строки порядковым сравнением без учёта регистра
/// (<see cref="StringComparison.OrdinalIgnoreCase"/>): культура ОС не влияет на выдачу.
/// </para>
/// </remarks>
public sealed record MediaReaderFilter
{
    /// <summary>Значение по умолчанию: весь архив, включая устаревшие статьи.</summary>
    public static MediaReaderFilter Default { get; } = new();

    /// <summary>Минимальная важность 0..1000.</summary>
    public int MinImportance { get; init; }

    /// <summary>Тема или <see langword="null"/>.</summary>
    public MediaTopic? Topic { get; init; }

    /// <summary>Статус достоверности или <see langword="null"/>.</summary>
    public MediaVerification? Verification { get; init; }

    /// <summary>Архетип издания или <see langword="null"/>.</summary>
    public MediaOutletKind? OutletKind { get; init; }

    /// <summary>Конкретное издание или <see langword="null"/>.</summary>
    public ulong? OutletId { get; init; }

    /// <summary>Индекс галактики для фильтра региона.</summary>
    public int? GalaxyIndex { get; init; }

    /// <summary>Индекс сектора для фильтра региона.</summary>
    public int? SectorIndex { get; init; }

    /// <summary>Индекс системы для фильтра региона.</summary>
    public int? SystemIndex { get; init; }

    /// <summary>Язык изданий или <see langword="null"/> для всех языков.</summary>
    public MediaLanguage? Language { get; init; }

    /// <summary>Фракция-владелец изданий или <see langword="null"/>.</summary>
    public FactionId? OwnerFaction { get; init; }

    /// <summary>Предвзятость изданий или <see langword="null"/>.</summary>
    public MediaBias? Bias { get; init; }

    /// <summary>Текст поиска по заголовку, лиду, телу, теме и изданию.</summary>
    public string SearchText { get; init; } = string.Empty;

    /// <summary>Только непрочитанные статьи.</summary>
    public bool UnreadOnly { get; init; }

    /// <summary>Только издания с активной подпиской.</summary>
    public bool OnlySubscribed { get; init; }

    /// <summary>Только статьи в закладках.</summary>
    public bool OnlyBookmarked { get; init; }

    /// <summary>Включать слухи (по умолчанию да).</summary>
    public bool IncludeRumors { get; init; } = true;

    /// <summary>Включать опровержения (по умолчанию да).</summary>
    public bool IncludeRetractions { get; init; } = true;

    /// <summary>Включать устаревшие статьи (по умолчанию да — архив газеты).</summary>
    public bool IncludeExpired { get; init; } = true;

    /// <summary>Максимум строк выдачи; 0 или отрицательное — <see cref="MediaReaderModel.DefaultRowLimit"/>.</summary>
    public int MaxCount { get; init; }

    /// <summary>Есть ли активный поиск.</summary>
    public bool HasSearch => !string.IsNullOrWhiteSpace(SearchText);

    /// <summary>Есть ли фильтр по языку, владельцу или предвзятости издания.</summary>
    public bool HasOutletProfileFilter => Language.HasValue || OwnerFaction.HasValue || Bias.HasValue;

    /// <summary>Переводит фильтр читателя в фильтр ленты (без закладок).</summary>
    public MediaFeedFilter ToFeedFilter() => new()
    {
        MinImportance = MinImportance,
        Topic = Topic,
        Verification = Verification,
        OutletKind = OutletKind,
        OutletId = OutletId,
        GalaxyIndex = GalaxyIndex,
        SectorIndex = SectorIndex,
        SystemIndex = SystemIndex,
        SearchText = HasSearch ? SearchText : null,
        UnreadOnly = UnreadOnly,
        OnlySubscribed = OnlySubscribed,
        IncludeRumors = IncludeRumors,
        IncludeRetractions = IncludeRetractions,
        IncludeExpired = IncludeExpired,
        MaxCount = MaxCount,
    };

    /// <summary>Подходит ли статья под фильтр читателя.</summary>
    /// <param name="article">Статья.</param>
    /// <param name="asOfSecond">Момент выдачи, игровые секунды.</param>
    /// <param name="isRead">Прочитана ли статья.</param>
    /// <param name="isSubscribed">Есть ли подписка на издание.</param>
    /// <param name="isBookmarked">Статья в закладках.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="article"/> равен <see langword="null"/>.</exception>
    public bool Match(
        MediaArticle article,
        long asOfSecond,
        bool isRead,
        bool isSubscribed,
        bool isBookmarked)
        => Match(article, asOfSecond, isRead, isSubscribed, isBookmarked, ToFeedFilter());

    /// <summary>Подходит ли статья под фильтр с заранее построенным фильтром ленты.</summary>
    /// <param name="article">Статья.</param>
    /// <param name="asOfSecond">Момент выдачи, игровые секунды.</param>
    /// <param name="isRead">Прочитана ли статья.</param>
    /// <param name="isSubscribed">Есть ли подписка на издание.</param>
    /// <param name="isBookmarked">Статья в закладках.</param>
    /// <param name="feedFilter">Готовый фильтр <see cref="ToFeedFilter"/>.</param>
    /// <exception cref="ArgumentNullException">Если статья или фильтр равны <see langword="null"/>.</exception>
    public bool Match(
        MediaArticle article,
        long asOfSecond,
        bool isRead,
        bool isSubscribed,
        bool isBookmarked,
        MediaFeedFilter feedFilter)
    {
        ArgumentNullException.ThrowIfNull(article);
        ArgumentNullException.ThrowIfNull(feedFilter);
        if (OnlyBookmarked && !isBookmarked)
        {
            return false;
        }

        return feedFilter.Match(article, asOfSecond, isRead, isSubscribed);
    }
}
