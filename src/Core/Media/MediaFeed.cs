using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Media;

/// <summary>Подписка на издание с приоритетом в ленте.</summary>
/// <param name="OutletId">Идентификатор издания.</param>
/// <param name="Enabled">Включена ли подписка.</param>
/// <param name="Priority">Приоритет 0..3 (выше — важнее в сортировке).</param>
public sealed record MediaSubscription(ulong OutletId, bool Enabled, int Priority)
{
    /// <summary>Проверяет инварианты подписки.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Если приоритет вне 0..3.</exception>
    public void Validate()
    {
        if (Priority is < 0 or > 3)
        {
            throw new ArgumentOutOfRangeException(nameof(Priority), Priority, "Приоритет подписки должен быть 0..3.");
        }
    }
}

/// <summary>
/// Фильтр ленты: регион, тема, издание, важность, достоверность, поиск и непрочитанное.
/// </summary>
/// <remarks>
/// Все поля необязательны. <see cref="MaxCount"/> ограничивает выдачу; отрицательное значение
/// трактуется как пустая выдача, ноль — как значение по умолчанию <see cref="MediaFeed.DefaultMaxCount"/>.
/// </remarks>
public sealed record MediaFeedFilter
{
    /// <summary>Минимальная важность 0..1000.</summary>
    public int MinImportance { get; init; }

    /// <summary>Тема или <see langword="null"/>.</summary>
    public MediaTopic? Topic { get; init; }

    /// <summary>Статус достоверности или <see langword="null"/>.</summary>
    public MediaVerification? Verification { get; init; }

    /// <summary>Архетип издания или <see langword="null"/>.</summary>
    public MediaOutletKind? OutletKind { get; init; }

    /// <summary>Идентификатор конкретного издания.</summary>
    public ulong? OutletId { get; init; }

    /// <summary>Индекс галактики для фильтра региона.</summary>
    public int? GalaxyIndex { get; init; }

    /// <summary>Индекс сектора для фильтра региона.</summary>
    public int? SectorIndex { get; init; }

    /// <summary>Индекс системы для фильтра региона.</summary>
    public int? SystemIndex { get; init; }

    /// <summary>Текст поиска по заголовку, лиду, телу и изданию.</summary>
    public string? SearchText { get; init; }

    /// <summary>Только непрочитанные статьи.</summary>
    public bool UnreadOnly { get; init; }

    /// <summary>Только подписки.</summary>
    public bool OnlySubscribed { get; init; }

    /// <summary>Включать слухи (по умолчанию да).</summary>
    public bool IncludeRumors { get; init; } = true;

    /// <summary>Включать опровержения (по умолчанию да).</summary>
    public bool IncludeRetractions { get; init; } = true;

    /// <summary>Включать устаревшие статьи (по умолчанию нет).</summary>
    public bool IncludeExpired { get; init; }

    /// <summary>Максимум статей; 0 — <see cref="MediaFeed.DefaultMaxCount"/>.</summary>
    public int MaxCount { get; init; }

    /// <summary>Проверяет, подходит ли статья под фильтр.</summary>
    /// <param name="article">Статья.</param>
    /// <param name="asOfSecond">Момент выдачи, игровые секунды.</param>
    /// <param name="isRead">Прочитана ли статья.</param>
    /// <param name="isSubscribed">Есть ли подписка на издание.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="article"/> равен <see langword="null"/>.</exception>
    public bool Match(MediaArticle article, long asOfSecond, bool isRead, bool isSubscribed)
    {
        ArgumentNullException.ThrowIfNull(article);
        if (article.PublishedSecond > asOfSecond)
        {
            return false;
        }

        if (!IncludeExpired && !article.IsFreshAt(asOfSecond))
        {
            return false;
        }

        if (article.Importance < MinImportance)
        {
            return false;
        }

        if (Topic.HasValue && article.Topic != Topic.Value)
        {
            return false;
        }

        if (Verification.HasValue && article.Verification != Verification.Value)
        {
            return false;
        }

        if (OutletKind.HasValue && article.OutletKind != OutletKind.Value)
        {
            return false;
        }

        if (OutletId.HasValue && article.OutletId != OutletId.Value)
        {
            return false;
        }

        if (GalaxyIndex.HasValue && article.Address.GalaxyIndex != GalaxyIndex.Value)
        {
            return false;
        }

        if (SectorIndex.HasValue && article.Address.SectorIndex != SectorIndex.Value)
        {
            return false;
        }

        if (SystemIndex.HasValue && article.Address.SystemIndex != SystemIndex.Value)
        {
            return false;
        }

        if (UnreadOnly && isRead)
        {
            return false;
        }

        if (OnlySubscribed && !isSubscribed)
        {
            return false;
        }

        if (!IncludeRumors && article.IsRumor)
        {
            return false;
        }

        if (!IncludeRetractions && article.IsRetraction)
        {
            return false;
        }

        return string.IsNullOrWhiteSpace(SearchText)
            || ContainsIgnoreCase(article.Title, SearchText)
            || ContainsIgnoreCase(article.Lead, SearchText)
            || ContainsIgnoreCase(article.Subject, SearchText)
            || ContainsIgnoreCase(article.OutletName, SearchText)
            || ContainsParagraph(article.Paragraphs, SearchText);
    }

    internal static bool ContainsIgnoreCase(string? value, string query)
        => value != null && value.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;

    private static bool ContainsParagraph(IReadOnlyList<string> paragraphs, string query)
    {
        for (int i = 0; i < paragraphs.Count; i++)
        {
            if (ContainsIgnoreCase(paragraphs[i], query))
            {
                return true;
            }
        }

        return false;
    }
}

/// <summary>
/// Лента инопланетных СМИ: подписки, фильтры, поиск, непрочитанное и приоритеты.
/// </summary>
/// <remarks>
/// <para>
/// Лента хранит ограниченное кольцо статей (<see cref="MaxArticles"/>), дедуплицирует по
/// идентификатору и не хранит ссылок на состояние мира. Часы ленты монотонны: <see cref="AdvanceTo"/>
/// не откатывает время назад.
/// </para>
/// <para>
/// Сортировка детерминирована: приоритет подписки, важность, время публикации, идентификатор.
/// Никаких системных часов, случайности и сравнений строк через культуру.
/// </para>
/// </remarks>
public sealed class MediaFeed
{
    /// <summary>Максимальное число статей в ленте.</summary>
    public const int MaxArticles = 512;

    /// <summary>Число статей по умолчанию в фильтре.</summary>
    public const int DefaultMaxCount = 64;

    private readonly List<MediaArticle> _articles = new(MaxArticles);
    private readonly HashSet<ulong> _read = new();
    private readonly Dictionary<ulong, MediaSubscription> _subscriptions = new();
    private long _clockSecond;

    /// <summary>Создаёт пустую ленту.</summary>
    /// <param name="startSecond">Стартовая игровая секунда (≥ 0).</param>
    /// <exception cref="ArgumentOutOfRangeException">Если время отрицательно.</exception>
    public MediaFeed(long startSecond = 0L)
    {
        if (startSecond < 0L)
        {
            throw new ArgumentOutOfRangeException(nameof(startSecond), startSecond, "Время ленты не может быть отрицательным.");
        }

        _clockSecond = startSecond;
    }

    /// <summary>Текущая игровая секунда ленты.</summary>
    public long ClockSecond => _clockSecond;

    /// <summary>Число статей в кольце.</summary>
    public int ArticleCount => _articles.Count;

    /// <summary>Число подписок, включая отключённые.</summary>
    public int SubscriptionCount => _subscriptions.Count;

    /// <summary>Всего добавлено статей за всё время.</summary>
    public long AddedTotal { get; private set; }

    /// <summary>Всего отброшено статей при переполнении.</summary>
    public long DroppedTotal { get; private set; }

    /// <summary>Всего отмечено прочитанным за всё время.</summary>
    public long ReadTotal { get; private set; }

    /// <summary>Продвигает часы ленты вперёд.</summary>
    /// <param name="targetSecond">Целевая секунда; меньше текущей игнорируется.</param>
    public void AdvanceTo(long targetSecond)
    {
        if (targetSecond > _clockSecond)
        {
            _clockSecond = targetSecond;
        }
    }

    /// <summary>Добавляет статью в ленту; дубликат по идентификатору игнорируется.</summary>
    /// <param name="article">Статья.</param>
    /// <returns><see langword="true"/>, если статья добавлена.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="article"/> равен <see langword="null"/>.</exception>
    public bool Add(MediaArticle article)
    {
        ArgumentNullException.ThrowIfNull(article);
        article.Validate();
        for (int i = 0; i < _articles.Count; i++)
        {
            if (_articles[i].Id == article.Id)
            {
                return false;
            }
        }

        _articles.Add(article);
        AddedTotal++;
        TrimOverflow();
        return true;
    }

    /// <summary>Добавляет набор статей; возвращает число добавленных.</summary>
    /// <param name="articles">Статьи.</param>
    /// <exception cref="ArgumentNullException">Если набор равен <see langword="null"/>.</exception>
    public int AddRange(IEnumerable<MediaArticle> articles)
    {
        ArgumentNullException.ThrowIfNull(articles);
        int added = 0;
        foreach (MediaArticle article in articles)
        {
            if (Add(article))
            {
                added++;
            }
        }

        return added;
    }

    /// <summary>Подписывается на издание или обновляет приоритет.</summary>
    /// <param name="outletId">Идентификатор издания.</param>
    /// <param name="priority">Приоритет 0..3.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если приоритет вне диапазона.</exception>
    public void Subscribe(ulong outletId, int priority = 1)
    {
        var subscription = new MediaSubscription(outletId, true, priority);
        subscription.Validate();
        _subscriptions[outletId] = subscription;
    }

    /// <summary>Отключает подписку, сохраняя её приоритет.</summary>
    /// <param name="outletId">Идентификатор издания.</param>
    public void Unsubscribe(ulong outletId)
    {
        if (_subscriptions.TryGetValue(outletId, out MediaSubscription? subscription))
        {
            _subscriptions[outletId] = subscription with { Enabled = false };
        }
    }

    /// <summary>Удаляет подписку полностью.</summary>
    /// <param name="outletId">Идентификатор издания.</param>
    public void RemoveSubscription(ulong outletId) => _subscriptions.Remove(outletId);

    /// <summary>
    /// Меняет приоритет существующей подписки, не включая и не создавая её: включённость
    /// управляется отдельно (<see cref="Subscribe"/>/<see cref="Unsubscribe"/>).
    /// </summary>
    /// <param name="outletId">Идентификатор издания.</param>
    /// <param name="priority">Приоритет 0..3.</param>
    /// <returns><see langword="false"/>, если подписки на издание нет.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если приоритет вне 0..3.</exception>
    public bool SetSubscriptionPriority(ulong outletId, int priority)
    {
        var candidate = new MediaSubscription(outletId, true, priority);
        candidate.Validate();
        if (!_subscriptions.TryGetValue(outletId, out MediaSubscription? subscription))
        {
            return false;
        }

        _subscriptions[outletId] = subscription with { Priority = priority };
        return true;
    }

    /// <summary>Есть ли активная подписка на издание.</summary>
    /// <param name="outletId">Идентификатор издания.</param>
    public bool IsSubscribed(ulong outletId)
        => _subscriptions.TryGetValue(outletId, out MediaSubscription? subscription) && subscription.Enabled;

    /// <summary>Возвращает подписку или <see langword="null"/>.</summary>
    /// <param name="outletId">Идентификатор издания.</param>
    public MediaSubscription? GetSubscription(ulong outletId)
        => _subscriptions.TryGetValue(outletId, out MediaSubscription? subscription) ? subscription : null;

    /// <summary>Копия всех подписок.</summary>
    public MediaSubscription[] CaptureSubscriptions()
    {
        var result = new MediaSubscription[_subscriptions.Count];
        _subscriptions.Values.CopyTo(result, 0);
        Array.Sort(result, static (left, right) => left.OutletId.CompareTo(right.OutletId));
        return result;
    }

    /// <summary>Отмечает статью прочитанной.</summary>
    /// <param name="articleId">Идентификатор статьи.</param>
    /// <returns><see langword="true"/>, если статья была непрочитанной и существует.</returns>
    public bool MarkRead(ulong articleId)
    {
        if (!Contains(articleId))
        {
            return false;
        }

        if (_read.Add(articleId))
        {
            ReadTotal++;
            return true;
        }

        return false;
    }

    /// <summary>Отмечает все статьи прочитанными.</summary>
    /// <returns>Число статей, которые были непрочитанными.</returns>
    public int MarkAllRead()
    {
        int added = 0;
        for (int i = 0; i < _articles.Count; i++)
        {
            if (_read.Add(_articles[i].Id))
            {
                added++;
            }
        }

        ReadTotal += added;
        return added;
    }

    /// <summary>Прочитана ли статья.</summary>
    /// <param name="articleId">Идентификатор статьи.</param>
    public bool IsRead(ulong articleId) => _read.Contains(articleId);

    /// <summary>Есть ли статья в ленте.</summary>
    /// <param name="articleId">Идентификатор статьи.</param>
    public bool Contains(ulong articleId)
    {
        for (int i = 0; i < _articles.Count; i++)
        {
            if (_articles[i].Id == articleId)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Число непрочитанных статей.</summary>
    public int UnreadCount()
    {
        int count = 0;
        for (int i = 0; i < _articles.Count; i++)
        {
            if (!_read.Contains(_articles[i].Id))
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>Копия статей ленты в порядке добавления.</summary>
    public MediaArticle[] CaptureArticles() => _articles.ToArray();

    /// <summary>Копия прочитанных идентификаторов.</summary>
    public ulong[] CaptureReadIds()
    {
        var result = new ulong[_read.Count];
        _read.CopyTo(result);
        Array.Sort(result);
        return result;
    }

    /// <summary>
    /// Выбирает статьи по фильтру и времени, сортирует по приоритету, важности и свежести.
    /// </summary>
    /// <param name="filter">Фильтр или <see langword="null"/> для значений по умолчанию.</param>
    /// <param name="asOfSecond">Момент выдачи; отрицательное значение — текущие часы ленты.</param>
    /// <returns>Статьи в детерминированном порядке.</returns>
    public MediaArticle[] Query(MediaFeedFilter? filter = null, long asOfSecond = -1L)
    {
        long asOf = asOfSecond < 0L ? _clockSecond : asOfSecond;
        MediaFeedFilter effective = filter ?? new MediaFeedFilter();
        int maxCount = effective.MaxCount < 0 ? 0 : effective.MaxCount == 0 ? DefaultMaxCount : effective.MaxCount;
        if (maxCount == 0)
        {
            return Array.Empty<MediaArticle>();
        }

        var matched = new List<MediaArticle>(_articles.Count);
        for (int i = 0; i < _articles.Count; i++)
        {
            MediaArticle article = _articles[i];
            bool subscribed = IsSubscribed(article.OutletId);
            if (effective.Match(article, asOf, _read.Contains(article.Id), subscribed))
            {
                matched.Add(article);
            }
        }

        matched.Sort(Compare);
        if (matched.Count > maxCount)
        {
            matched.RemoveRange(maxCount, matched.Count - maxCount);
        }

        return matched.ToArray();
    }

    /// <summary>Ищет статьи по тексту без учёта регистра.</summary>
    /// <param name="query">Поисковый запрос.</param>
    /// <param name="maxCount">Максимум результатов (0 — по умолчанию).</param>
    /// <param name="asOfSecond">Момент выдачи; отрицательное — текущие часы.</param>
    public MediaArticle[] Search(string query, int maxCount = 0, long asOfSecond = -1L)
        => Query(new MediaFeedFilter { SearchText = query ?? string.Empty, MaxCount = maxCount }, asOfSecond);

    /// <summary>Возвращает верхние статьи по приоритету и важности.</summary>
    /// <param name="count">Желаемое число статей.</param>
    /// <param name="asOfSecond">Момент выдачи; отрицательное — текущие часы.</param>
    public MediaArticle[] CaptureTop(int count, long asOfSecond = -1L)
        => Query(new MediaFeedFilter { MaxCount = count }, asOfSecond);

    /// <summary>
    /// Восстанавливает ленту из сохранения: статьи, подписки, прочитанное, часы и счётчики.
    /// </summary>
    /// <param name="articles">Статьи (старые → новые).</param>
    /// <param name="subscriptions">Подписки.</param>
    /// <param name="readIds">Прочитанные идентификаторы.</param>
    /// <param name="clockSecond">Игровая секунда ленты (≥ 0).</param>
    /// <param name="addedTotal">Всего добавлено (≥ 0).</param>
    /// <param name="droppedTotal">Всего отброшено (≥ 0).</param>
    /// <param name="readTotal">Всего прочитано (≥ 0).</param>
    /// <exception cref="ArgumentNullException">Если наборы равны <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если время или счётчики отрицательны.</exception>
    public void Restore(
        IReadOnlyList<MediaArticle> articles,
        IReadOnlyList<MediaSubscription> subscriptions,
        IReadOnlyList<ulong> readIds,
        long clockSecond,
        long addedTotal,
        long droppedTotal,
        long readTotal)
    {
        ArgumentNullException.ThrowIfNull(articles);
        ArgumentNullException.ThrowIfNull(subscriptions);
        ArgumentNullException.ThrowIfNull(readIds);
        if (clockSecond < 0L || addedTotal < 0L || droppedTotal < 0L || readTotal < 0L)
        {
            throw new ArgumentOutOfRangeException(nameof(clockSecond), clockSecond, "Время и счётчики ленты не могут быть отрицательными.");
        }

        _articles.Clear();
        _read.Clear();
        _subscriptions.Clear();
        _clockSecond = clockSecond;
        AddedTotal = addedTotal;
        DroppedTotal = droppedTotal;
        ReadTotal = readTotal;
        for (int i = 0; i < subscriptions.Count; i++)
        {
            MediaSubscription subscription = subscriptions[i];
            subscription.Validate();
            _subscriptions[subscription.OutletId] = subscription;
        }

        for (int i = 0; i < articles.Count; i++)
        {
            MediaArticle article = articles[i];
            article.Validate();
            if (Contains(article.Id))
            {
                continue;
            }

            _articles.Add(article);
        }

        TrimOverflow();
        for (int i = 0; i < readIds.Count; i++)
        {
            if (Contains(readIds[i]))
            {
                _read.Add(readIds[i]);
            }
        }
    }

    /// <summary>Удаляет устаревшие статьи.</summary>
    /// <param name="nowSecond">Текущая игровая секунда.</param>
    /// <returns>Число удалённых статей.</returns>
    public int Prune(long nowSecond)
    {
        int removed = 0;
        for (int i = _articles.Count - 1; i >= 0; i--)
        {
            if (_articles[i].ExpireSecond <= nowSecond)
            {
                _read.Remove(_articles[i].Id);
                _articles.RemoveAt(i);
                removed++;
            }
        }

        return removed;
    }

    private void TrimOverflow()
    {
        while (_articles.Count > MaxArticles)
        {
            int oldest = 0;
            for (int i = 1; i < _articles.Count; i++)
            {
                MediaArticle candidate = _articles[i];
                MediaArticle current = _articles[oldest];
                if (candidate.PublishedSecond < current.PublishedSecond
                    || (candidate.PublishedSecond == current.PublishedSecond && candidate.Id < current.Id))
                {
                    oldest = i;
                }
            }

            _read.Remove(_articles[oldest].Id);
            _articles.RemoveAt(oldest);
            DroppedTotal++;
        }
    }

    private int Compare(MediaArticle left, MediaArticle right)
    {
        int leftPriority = GetPriority(left);
        int rightPriority = GetPriority(right);
        if (leftPriority != rightPriority)
        {
            return rightPriority.CompareTo(leftPriority);
        }

        if (left.Importance != right.Importance)
        {
            return right.Importance.CompareTo(left.Importance);
        }

        if (left.PublishedSecond != right.PublishedSecond)
        {
            return right.PublishedSecond.CompareTo(left.PublishedSecond);
        }

        return left.Id.CompareTo(right.Id);
    }

    private int GetPriority(MediaArticle article)
    {
        MediaSubscription? subscription = GetSubscription(article.OutletId);
        int priority = subscription is { Enabled: true } ? subscription.Priority : 0;
        return (priority * 4) + (int)article.Priority;
    }
}