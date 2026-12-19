using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using DarkSpace.Core.Factions;

namespace DarkSpace.Core.Media.Reader;

/// <summary>
/// View-model газеты/ленты инопланетных СМИ: вкладки, фильтры, поиск, подписки, закладки,
/// версии события, режим заголовка и сценарий озвучки.
/// </summary>
/// <remarks>
/// <para>
/// Модель не зависит от Godot и не трогает мир: она читает <see cref="MediaState"/> (лента и
/// издания), хранит пользовательские настройки в <see cref="MediaReaderPreferences"/> и отдаёт
/// готовые строки. Панель чтения в UI только рисует их и переводит ввод в вызовы
/// методов модели — никаких правил отбора и форматирования в UI.
/// </para>
/// <para>
/// Детерминизм: никаких системных часов, ГПСЧ, <c>Guid</c>, строковых хешей и культуры. Порядок
/// строк задаётся явными компараторами, которые всегда заканчиваются сравнением идентификатора.
/// Время берётся из часов ленты (<see cref="MediaState.ClockSecond"/>) или из
/// <see cref="AdvanceClock"/> — UI передаёт игровое время, а не реальное.
/// </para>
/// <para>
/// Бесшовный мир: это presentation-слой поверх существующего мира. Панель можно открыть над
/// любой сценой/хабом без загрузки и телепортов; данные (издания, статьи, подписки) приходят из
/// ядра, поэтому фича живёт в общей сцене и в кооперативе без отдельного уровня.
/// </para>
/// </remarks>
public sealed class MediaReaderModel
{
    /// <summary>Лимит строк выдачи по умолчанию.</summary>
    public const int DefaultRowLimit = 64;

    /// <summary>Максимальная длина поискового запроса.</summary>
    public const int MaxSearchLength = 32;

    /// <summary>Шаг перелистывания списка, строк.</summary>
    public const int PageRows = 8;

    private readonly List<MediaReaderRow> _rows = new(DefaultRowLimit);
    private readonly List<MediaReaderOutletRow> _outletRows = new(MediaState.MaxOutlets);
    private readonly List<MediaReaderVersion> _versions = new(MediaState.MaxOutlets);
    private int _feedSelected;
    private int _outletSelected;
    private int _bookmarkSelected;
    private long _nowSecond;
    private MediaArticle? _preview;
    private MediaReaderDetail? _detail;

    /// <summary>Создаёт модель чтения поверх состояния СМИ.</summary>
    /// <param name="state">Состояние СМИ (лента и издания).</param>
    /// <param name="preferences">Настройки игрока или <see langword="null"/> для новых.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Если настройки относятся к другому миру.</exception>
    public MediaReaderModel(MediaState state, MediaReaderPreferences? preferences = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        State = state;
        Preferences = preferences ?? new MediaReaderPreferences(state.WorldSeed);
        if (Preferences.WorldSeed != state.WorldSeed)
        {
            throw new ArgumentException("Настройки читателя относятся к другому миру.", nameof(preferences));
        }

        _nowSecond = state.ClockSecond;
        Tab = Preferences.Tab;
        Sort = Preferences.Sort;
        Filter = new MediaReaderFilter { IncludeExpired = Preferences.IncludeExpired };
        Refresh();
    }

    /// <summary>Состояние СМИ, которое читает модель.</summary>
    public MediaState State { get; }

    /// <summary>Настройки игрока (закладки и режимы показа).</summary>
    public MediaReaderPreferences Preferences { get; }

    /// <summary>Активная вкладка.</summary>
    public MediaReaderTab Tab { get; private set; }

    /// <summary>Порядок сортировки ленты.</summary>
    public MediaReaderSort Sort { get; private set; }

    /// <summary>Текущий фильтр выдачи.</summary>
    public MediaReaderFilter Filter { get; private set; }

    /// <summary>Режим заголовка.</summary>
    public MediaReaderTitleMode TitleMode => Preferences.TitleMode;

    /// <summary>Текущий поисковый запрос.</summary>
    public string SearchText => Filter.SearchText;

    /// <summary>Момент выдачи: игровые секунды (не меньше часов ленты).</summary>
    public long NowSecond => Math.Max(_nowSecond, State.ClockSecond);

    /// <summary>Строки текущей вкладки.</summary>
    public IReadOnlyList<MediaReaderRow> Rows => _rows;

    /// <summary>Строки вкладки изданий (счётчики и подписки).</summary>
    public IReadOnlyList<MediaReaderOutletRow> OutletRows => _outletRows;

    /// <summary>Развёрнутая статья или <see langword="null"/>, если выдача пуста.</summary>
    public MediaReaderDetail? Detail => _detail;

    /// <summary>Текущая (предпросматриваемая) статья.</summary>
    public MediaArticle? SelectedArticle => _preview;

    /// <summary>Идентификатор выбранного издания или <see langword="null"/>.</summary>
    public ulong? SelectedOutletId
        => Tab == MediaReaderTab.Outlets && _outletSelected >= 0 && _outletSelected < _outletRows.Count
            ? _outletRows[_outletSelected].OutletId
            : _preview?.OutletId;

    /// <summary>Индекс выбранной строки текущей вкладки.</summary>
    public int SelectedRow => Tab switch
    {
        MediaReaderTab.Outlets => _outletSelected,
        MediaReaderTab.Bookmarks => _bookmarkSelected,
        _ => _feedSelected,
    };

    /// <summary>Число непрочитанных статей в ленте.</summary>
    public int UnreadCount => State.Feed.UnreadCount();

    /// <summary>Число изданий в состоянии.</summary>
    public int OutletCount => State.Outlets.Count;

    /// <summary>Число закладок.</summary>
    public int BookmarkCount => Preferences.BookmarkCount;

    /// <summary>Переключает вкладку.</summary>
    /// <param name="tab">Нужная вкладка (неизвестная игнорируется).</param>
    public void SetTab(MediaReaderTab tab)
    {
        if (Tab == tab || !Enum.IsDefined(typeof(MediaReaderTab), tab))
        {
            return;
        }

        Tab = tab;
        Preferences.SetTab(tab);
        Refresh();
    }

    /// <summary>Переключает вкладку на шаг с зацикливанием.</summary>
    /// <param name="step">Шаг (+1 / −1).</param>
    public void CycleTab(int step)
    {
        int count = Enum.GetValues<MediaReaderTab>().Length;
        int next = (((int)Tab + step) % count + count) % count;
        SetTab((MediaReaderTab)next);
    }

    /// <summary>Задаёт текст поиска (обрезается до <see cref="MaxSearchLength"/>).</summary>
    /// <param name="text">Текст поиска (может быть <see langword="null"/>).</param>
    public void SetSearchText(string? text)
    {
        string safe = text ?? string.Empty;
        if (safe.Length > MaxSearchLength)
        {
            safe = safe[..MaxSearchLength];
        }

        safe = safe.Trim();
        if (string.Equals(Filter.SearchText, safe, StringComparison.Ordinal))
        {
            return;
        }

        Filter = Filter with { SearchText = safe };
        Refresh();
    }

    /// <summary>Добавляет символ в конец поиска.</summary>
    /// <param name="symbol">Символ (управляющие игнорируются).</param>
    public void AppendSearch(char symbol)
    {
        if (char.IsControl(symbol) || Filter.SearchText.Length >= MaxSearchLength)
        {
            return;
        }

        // Не через SetSearchText: тот обрезает края, из-за чего пробел между словами
        // сразу исчезал и многословный запрос набрать было нельзя.
        Filter = Filter with { SearchText = Filter.SearchText + symbol };
        Refresh();
    }

    /// <summary>Удаляет последний символ поиска.</summary>
    public void BackspaceSearch()
    {
        if (Filter.SearchText.Length == 0)
        {
            return;
        }

        SetSearchText(Filter.SearchText[..^1]);
    }

    /// <summary>Очищает поиск.</summary>
    public void ClearSearch() => SetSearchText(string.Empty);

    /// <summary>Задаёт фильтр темы или <see langword="null"/> для всех тем.</summary>
    /// <param name="topic">Тема или <see langword="null"/>.</param>
    public void SetTopic(MediaTopic? topic)
    {
        Filter = Filter with { Topic = topic };
        Refresh();
    }

    /// <summary>Переключает тему по кругу: все → темы → все.</summary>
    /// <param name="step">Шаг (+1 / −1).</param>
    public void CycleTopic(int step)
    {
        int total = Enum.GetValues<MediaTopic>().Length + 1;
        int current = Filter.Topic.HasValue ? (int)Filter.Topic.Value + 1 : 0;
        int next = (((current + step) % total) + total) % total;
        SetTopic(next == 0 ? null : (MediaTopic)(next - 1));
    }

    /// <summary>Переключает статус достоверности по кругу: любой → статусы → любой.</summary>
    /// <param name="step">Шаг (+1 / −1).</param>
    public void CycleVerification(int step)
    {
        int total = Enum.GetValues<MediaVerification>().Length + 1;
        int current = Filter.Verification.HasValue ? (int)Filter.Verification.Value + 1 : 0;
        int next = (((current + step) % total) + total) % total;
        Filter = Filter with { Verification = next == 0 ? null : (MediaVerification)(next - 1) };
        Refresh();
    }

    /// <summary>Задаёт фильтр конкретного издания или <see langword="null"/>.</summary>
    /// <param name="outletId">Идентификатор издания или <see langword="null"/>.</param>
    public void SetOutletFilter(ulong? outletId)
    {
        Filter = Filter with { OutletId = outletId };
        Refresh();
    }

    /// <summary>Задаёт фильтр языка изданий или <see langword="null"/> для всех языков.</summary>
    /// <param name="language">Язык или <see langword="null"/>.</param>
    public void SetLanguage(MediaLanguage? language)
    {
        Filter = Filter with { Language = language };
        Refresh();
    }

    /// <summary>Переключает язык по кругу: все → языки → все.</summary>
    /// <param name="step">Шаг (+1 / −1).</param>
    public void CycleLanguage(int step)
    {
        int total = Enum.GetValues<MediaLanguage>().Length + 1;
        int current = Filter.Language.HasValue ? (int)Filter.Language.Value + 1 : 0;
        int next = (((current + step) % total) + total) % total;
        SetLanguage(next == 0 ? null : (MediaLanguage)(next - 1));
    }

    /// <summary>Задаёт фильтр фракции-владельца или <see langword="null"/>.</summary>
    /// <param name="faction">Фракция или <see langword="null"/>.</param>
    public void SetOwnerFaction(FactionId? faction)
    {
        Filter = Filter with { OwnerFaction = faction };
        Refresh();
    }

    /// <summary>Переключает фракцию-владельца по кругу: все → фракции → все.</summary>
    /// <param name="step">Шаг (+1 / −1).</param>
    public void CycleOwnerFaction(int step)
    {
        int total = Enum.GetValues<FactionId>().Length + 1;
        int current = Filter.OwnerFaction.HasValue ? (int)Filter.OwnerFaction.Value + 1 : 0;
        int next = (((current + step) % total) + total) % total;
        SetOwnerFaction(next == 0 ? null : (FactionId)(next - 1));
    }

    /// <summary>Задаёт фильтр предвзятости изданий или <see langword="null"/>.</summary>
    /// <param name="bias">Предвзятость или <see langword="null"/>.</param>
    public void SetBias(MediaBias? bias)
    {
        Filter = Filter with { Bias = bias };
        Refresh();
    }

    /// <summary>Переключает предвзятость по кругу: все → bias → все.</summary>
    /// <param name="step">Шаг (+1 / −1).</param>
    public void CycleBias(int step)
    {
        int total = Enum.GetValues<MediaBias>().Length + 1;
        int current = Filter.Bias.HasValue ? (int)Filter.Bias.Value + 1 : 0;
        int next = (((current + step) % total) + total) % total;
        SetBias(next == 0 ? null : (MediaBias)(next - 1));
    }

    /// <summary>Переключает издание по кругу: все → издания по архетипу → все.</summary>
    /// <param name="step">Шаг (+1 / −1).</param>
    public void CycleOutlet(int step)
    {
        ulong[] ids = SortedOutletIds();
        int total = ids.Length + 1;
        int current = 0;
        if (Filter.OutletId.HasValue)
        {
            int found = Array.IndexOf(ids, Filter.OutletId.Value);
            current = found < 0 ? 0 : found + 1;
        }

        int next = (((current + step) % total) + total) % total;
        SetOutletFilter(next == 0 ? null : ids[next - 1]);
    }

    /// <summary>Включает или выключает режим «только непрочитанные».</summary>
    public void ToggleUnreadOnly()
    {
        Filter = Filter with { UnreadOnly = !Filter.UnreadOnly };
        Refresh();
    }

    /// <summary>Включает или выключает режим «только подписки».</summary>
    public void ToggleSubscribedOnly()
    {
        Filter = Filter with { OnlySubscribed = !Filter.OnlySubscribed };
        Refresh();
    }

    /// <summary>Включает или выключает режим «только закладки».</summary>
    public void ToggleBookmarksOnly()
    {
        Filter = Filter with { OnlyBookmarked = !Filter.OnlyBookmarked };
        Refresh();
    }

    /// <summary>Включает или выключает показ устаревших выпусков (архив).</summary>
    public void ToggleArchive()
    {
        Preferences.SetIncludeExpired(!Preferences.IncludeExpired);
        Filter = Filter with { IncludeExpired = Preferences.IncludeExpired };
        Refresh();
    }

    /// <summary>Включает или выключает слухи в выдаче.</summary>
    public void ToggleRumors()
    {
        Filter = Filter with { IncludeRumors = !Filter.IncludeRumors };
        Refresh();
    }

    /// <summary>Сбрасывает фильтры к значениям по умолчанию, сохраняя режим архива.</summary>
    public void ResetFilters()
    {
        Filter = new MediaReaderFilter { IncludeExpired = Preferences.IncludeExpired };
        Refresh();
    }

    /// <summary>Переключает порядок сортировки по кругу.</summary>
    /// <param name="step">Шаг (+1 / −1).</param>
    public void CycleSort(int step)
    {
        int count = Enum.GetValues<MediaReaderSort>().Length;
        int next = (((int)Sort + step) % count + count) % count;
        Sort = (MediaReaderSort)next;
        Preferences.SetSort(Sort);
        Refresh();
    }

    /// <summary>Переключает режим заголовка: перевод ↔ инопланетный оригинал.</summary>
    public void CycleTitleMode()
    {
        Preferences.SetTitleMode(TitleMode == MediaReaderTitleMode.Translated
            ? MediaReaderTitleMode.Alien
            : MediaReaderTitleMode.Translated);
        Refresh();
    }

    /// <summary>Двигает выбор в текущей вкладке.</summary>
    /// <param name="delta">Шаг (+1 вниз / −1 вверх).</param>
    public void MoveSelection(int delta)
    {
        if (delta == 0)
        {
            return;
        }

        switch (Tab)
        {
            case MediaReaderTab.Outlets:
                _outletSelected = Clamp(_outletSelected + delta, _outletRows.Count);
                break;
            case MediaReaderTab.Bookmarks:
                _bookmarkSelected = Clamp(_bookmarkSelected + delta, _rows.Count);
                break;
            default:
                _feedSelected = Clamp(_feedSelected + delta, _rows.Count);
                break;
        }

        Refresh();
    }

    /// <summary>Перелистывает выбор на страницу.</summary>
    /// <param name="pages">Число страниц (+1 вниз / −1 вверх).</param>
    public void PageSelection(int pages) => MoveSelection(pages * PageRows);

    /// <summary>Выбирает строку по индексу в текущей вкладке.</summary>
    /// <param name="index">Индекс строки.</param>
    public void SelectRow(int index)
    {
        switch (Tab)
        {
            case MediaReaderTab.Outlets:
                _outletSelected = Clamp(index, _outletRows.Count);
                break;
            case MediaReaderTab.Bookmarks:
                _bookmarkSelected = Clamp(index, _rows.Count);
                break;
            default:
                _feedSelected = Clamp(index, _rows.Count);
                break;
        }

        Refresh();
    }

    /// <summary>
    /// Активирует выбранную строку: отмечает статью прочитанной или переключает подписку издания.
    /// </summary>
    /// <returns><see langword="true"/>, если действие выполнено.</returns>
    public bool ActivateSelection()
    {
        if (Tab == MediaReaderTab.Outlets)
        {
            return ToggleSubscription();
        }

        if (SelectedArticle is not { } article)
        {
            return false;
        }

        State.Feed.MarkRead(article.Id);
        Refresh();
        return true;
    }

    /// <summary>Переключает закладку текущей статьи.</summary>
    /// <returns>Новое состояние закладки; <see langword="false"/>, если статьи нет.</returns>
    public bool ToggleBookmark()
    {
        if (_preview is not { } article || !State.Feed.Contains(article.Id))
        {
            return false;
        }

        bool bookmarked = Preferences.ToggleBookmark(article.Id);
        Refresh();
        return bookmarked;
    }

    /// <summary>
    /// Переключает подписку на издание (выбранное в списке изданий или издание открытой статьи).
    /// </summary>
    /// <returns>Новое состояние подписки; <see langword="false"/>, если издание не найдено.</returns>
    public bool ToggleSubscription()
    {
        ulong? outletId = SelectedOutletId;
        if (!outletId.HasValue || State.FindOutlet(outletId.Value) == null)
        {
            return false;
        }

        if (State.Feed.IsSubscribed(outletId.Value))
        {
            State.Feed.Unsubscribe(outletId.Value);
            Refresh();
            return false;
        }

        int priority = State.Feed.GetSubscription(outletId.Value)?.Priority ?? 1;
        State.Feed.Subscribe(outletId.Value, priority);
        Refresh();
        return true;
    }

    /// <summary>Переключает приоритет подписки выбранного издания по кругу 0..3.</summary>
    /// <param name="step">Шаг (+1 / −1).</param>
    /// <returns>
    /// Новый приоритет или −1, если издание не найдено/на него нет подписки. Приоритет меняется
    /// только у существующей подписки: клавиша «приоритет» не должна молча подписывать или
    /// повторно включать отключённое издание (для этого есть <see cref="ToggleSubscription"/>).
    /// </returns>
    public int CycleSubscriptionPriority(int step)
    {
        ulong? outletId = SelectedOutletId;
        if (!outletId.HasValue || State.FindOutlet(outletId.Value) == null)
        {
            return -1;
        }

        MediaSubscription? subscription = State.Feed.GetSubscription(outletId.Value);
        if (subscription is null)
        {
            return -1;
        }

        int next = ((subscription.Priority + step) % 4 + 4) % 4;
        State.Feed.SetSubscriptionPriority(outletId.Value, next);
        Refresh();
        return next;
    }

    /// <summary>Продвигает часы выдачи вперёд (игровое время мира).</summary>
    /// <param name="second">Текущая игровая секунда.</param>
    public void AdvanceClock(long second)
    {
        if (second <= _nowSecond)
        {
            return;
        }

        _nowSecond = second;
        Refresh();
    }

    /// <summary>Пересобирает строки и деталь статьи после внешних изменений мира.</summary>
    public void Refresh()
    {
        long asOf = NowSecond;
        MediaFeedFilter feedFilter = Filter.ToFeedFilter();
        MediaArticle[] articles = State.Feed.CaptureArticles();
        _rows.Clear();
        if (Tab != MediaReaderTab.Outlets)
        {
            bool bookmarksOnly = Tab == MediaReaderTab.Bookmarks;
            var matched = new List<MediaArticle>(articles.Length);
            for (int i = 0; i < articles.Length; i++)
            {
                MediaArticle article = articles[i];
                bool isBookmarked = Preferences.IsBookmarked(article.Id);
                if (bookmarksOnly && !isBookmarked)
                {
                    continue;
                }

                bool isRead = State.Feed.IsRead(article.Id);
                bool isSubscribed = State.Feed.IsSubscribed(article.OutletId);
                if (Filter.Match(article, asOf, isRead, isSubscribed, isBookmarked, feedFilter)
                    && MatchesOutletProfile(article))
                {
                    matched.Add(article);
                }
            }

            matched.Sort(CompareArticles);
            // Закладки — личный список игрока: показываем все (лимит хранения), а не окно ленты.
            int limit = Filter.MaxCount > 0
                ? Filter.MaxCount
                : Tab == MediaReaderTab.Bookmarks ? MediaReaderPreferences.MaxBookmarks : DefaultRowLimit;
            int count = Math.Min(limit, matched.Count);
            int selected = Tab == MediaReaderTab.Bookmarks ? _bookmarkSelected : _feedSelected;
            selected = Clamp(selected, count);
            if (Tab == MediaReaderTab.Bookmarks)
            {
                _bookmarkSelected = selected;
            }
            else
            {
                _feedSelected = selected;
            }

            for (int i = 0; i < count; i++)
            {
                _rows.Add(BuildRow(i, matched[i], asOf, i == selected));
            }

            _preview = count > 0 ? matched[selected] : null;
        }
        else if (_preview != null && !State.Feed.Contains(_preview.Id))
        {
            _preview = null;
        }

        _outletSelected = Clamp(_outletSelected, State.Outlets.Count);
        BuildOutletRows(articles);

        _detail = _preview == null ? null : BuildDetail(_preview, asOf);
    }

    private MediaReaderRow BuildRow(int index, MediaArticle article, long asOf, bool selected)
    {
        bool isRead = State.Feed.IsRead(article.Id);
        bool isSubscribed = State.Feed.IsSubscribed(article.OutletId);
        bool isBookmarked = Preferences.IsBookmarked(article.Id);
        CountVersions(article.EventId, out int versionIndex, out int versionCount, article.Id);
        List<MediaReaderBadge> badges = MediaReaderBadgeFactory.Build(
            article,
            asOf,
            isRead,
            isSubscribed,
            isBookmarked,
            versionCount > 1 ? versionIndex : -1,
            versionCount);
        string meta = string.Create(
            CultureInfo.InvariantCulture,
            $"{MediaAddressFormatter.FormatDateShort(article.PublishedSecond)} · {MediaText.TopicLabel(article.Topic)} · "
            + $"важность {article.Importance}");
        return new MediaReaderRow
        {
            Index = index,
            ArticleId = article.Id,
            OutletId = article.OutletId,
            OutletName = article.OutletName,
            Title = TitleOf(article),
            Meta = meta,
            BadgeLine = MediaReaderBadgeFactory.CompactLine(badges),
            IsSelected = selected,
            IsUnread = !isRead,
            IsSubscribed = isSubscribed,
            IsBookmarked = isBookmarked,
            Priority = article.Priority,
            Importance = article.Importance,
            Verification = article.Verification,
            Topic = article.Topic,
            PublishedSecond = article.PublishedSecond,
            Badges = badges,
        };
    }

    private void BuildOutletRows(MediaArticle[] articles)
    {
        _outletRows.Clear();
        MediaOutlet[] outlets = SortedOutlets();
        for (int i = 0; i < outlets.Length; i++)
        {
            MediaOutlet outlet = outlets[i];
            MediaSubscription? subscription = State.Feed.GetSubscription(outlet.Id);
            int articleCount = 0;
            int unreadCount = 0;
            for (int a = 0; a < articles.Length; a++)
            {
                if (articles[a].OutletId != outlet.Id)
                {
                    continue;
                }

                articleCount++;
                if (!State.Feed.IsRead(articles[a].Id))
                {
                    unreadCount++;
                }
            }

            string frequency = MediaText.FrequencyLabel(outlet.PublicationIntervalSeconds);
            MediaOutletStanding standing = MediaReputation.Compute(outlet, articles);
            MediaAccess access = MediaAccessPolicy.Evaluate(outlet, subscription is { Enabled: true });
            string meta = string.Create(
                CultureInfo.InvariantCulture,
                $"{outlet.OwnerName} · доверие {outlet.Trust}/100 · {frequency} · "
                + $"{standing.Label} {standing.AccuracyPercent}% · {access.Label}");
            _outletRows.Add(new MediaReaderOutletRow
            {
                Index = i,
                OutletId = outlet.Id,
                Name = outlet.Name,
                Kind = outlet.Kind,
                KindLabel = MediaText.OutletKindLabel(outlet.Kind),
                Meta = meta,
                IsSelected = i == _outletSelected,
                IsSubscribed = subscription is { Enabled: true },
                SubscriptionPriority = subscription?.Priority ?? 0,
                ArticleCount = articleCount,
                UnreadCount = unreadCount,
                Accuracy01 = standing.Accuracy01,
                AccuracyLabel = standing.Label,
                AccessLabel = access.Label,
            });
        }
    }

    private MediaReaderDetail BuildDetail(MediaArticle article, long asOf)
    {
        bool isRead = State.Feed.IsRead(article.Id);
        bool isSubscribed = State.Feed.IsSubscribed(article.OutletId);
        bool isBookmarked = Preferences.IsBookmarked(article.Id);
        CollectVersions(article);
        int versionIndex = -1;
        for (int i = 0; i < _versions.Count; i++)
        {
            if (_versions[i].IsCurrent)
            {
                versionIndex = i;
                break;
            }
        }

        List<MediaReaderBadge> badges = MediaReaderBadgeFactory.Build(
            article,
            asOf,
            isRead,
            isSubscribed,
            isBookmarked,
            versionIndex,
            _versions.Count);
        MediaOutlet? outlet = State.FindOutlet(article.OutletId);
        MediaLanguage language = outlet?.Language ?? MediaLanguage.Imperial;
        MediaTranslationResult translation = MediaReaderTranslation.Translate(article.Title, article.Seed, language);
        string alienTitle = translation.AlienText;
        string title = TitleMode == MediaReaderTitleMode.Alien ? alienTitle : article.Title;
        string subtitle = TitleMode == MediaReaderTitleMode.Alien
            ? "перевод: " + article.Title + " · " + translation.ScriptName
            : "оригинал: " + alienTitle + " · " + MediaReaderAlienText.LanguageLabel(language)
                + (translation.NeedsTranslator
                    ? " · нужен переводчик ур. " + translation.TranslatorTier.ToString(CultureInfo.InvariantCulture)
                    : string.Empty);
        string outletLine = string.Create(
            CultureInfo.InvariantCulture,
            $"{(outlet?.Logo ?? "◉")} {article.OutletName} · {MediaText.OutletKindLabel(article.OutletKind)} · "
            + $"{MediaText.BiasLabel(article.Bias)} · {(outlet?.OwnerName ?? "источник не указан")}");
        string dateLine = string.Create(
            CultureInfo.InvariantCulture,
            $"Публикация: {MediaAddressFormatter.FormatDate(article.PublishedSecond)} · "
            + $"событие: {MediaAddressFormatter.FormatDate(article.EventSecond)} · {DelayLabel(article.DelaySeconds)}");
        string statusLine = string.Create(
            CultureInfo.InvariantCulture,
            $"Достоверность: {MediaText.VerificationLabel(article.Verification)} · "
            + $"уверенность {(int)Math.Round(article.Confidence01 * 100.0, MidpointRounding.AwayFromZero)}% · "
            + $"опасность {article.DangerLevel}/5 · важность {article.Importance}");
        string editorialLine = outlet == null
            ? "Линия: " + MediaText.BiasLabel(article.Bias)
            : MediaEditorialLine.Describe(outlet, article).Line;
        string standingLine;
        string accessLine;
        if (outlet == null)
        {
            standingLine = "Надёжность: нет данных";
            accessLine = "Доступ: неизвестен";
        }
        else
        {
            MediaOutletStanding standing = MediaReputation.Compute(outlet, State.Feed.CaptureArticles());
            standingLine = MediaReputation.Line(standing);
            MediaAccess access = MediaAccessPolicy.Evaluate(outlet, isSubscribed);
            accessLine = access.Kind == MediaAccessKind.Credential
                ? "Доступ: " + access.Label
                    + " · нужна репутация " + access.RequiredStanding.ToString(CultureInfo.InvariantCulture)
                : "Доступ: " + access.Label;
        }

        string correctionLine = BuildCorrectionLine(article);
        MediaMissionLead? missionLead = MediaIntegration.TryBuildMissionLead(State, article, asOf);
        string missionLine = missionLead == null ? string.Empty : "Наводка: " + missionLead.Line;
        string speechTitle = TitleMode == MediaReaderTitleMode.Alien ? alienTitle : string.Empty;
        return new MediaReaderDetail
        {
            Article = article,
            Title = title,
            AlienTitle = alienTitle,
            SubtitleLine = subtitle,
            OutletLine = outletLine,
            DateLine = dateLine,
            CoordinatesLine = article.CoordinatesFull,
            CoordinatesShortLine = article.CoordinatesShort,
            StatusLine = statusLine,
            Badges = badges,
            Lead = article.Lead,
            Paragraphs = article.Paragraphs,
            Quote = article.Quote,
            Opinion = article.Opinion,
            SourceLine = article.SourceLine,
            Freshness01 = article.Freshness01(asOf),
            IsRead = isRead,
            IsSubscribed = isSubscribed,
            IsBookmarked = isBookmarked,
            VersionIndex = versionIndex,
            VersionCount = _versions.Count,
            Versions = _versions.ToArray(),
            ReadAlong = MediaReadAlongBuilder.Build(article, speechTitle),
            Translation = translation,
            EditorialLine = editorialLine,
            StandingLine = standingLine,
            AccessLine = accessLine,
            CorrectionLine = correctionLine,
            MissionLine = missionLine,
        };
    }

    private string BuildCorrectionLine(MediaArticle article)
    {
        if (article.EventId == 0UL)
        {
            return string.Empty;
        }

        MediaArticle[] articles = State.Feed.CaptureArticles();
        var parts = new List<string>(4);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < articles.Length && parts.Count < 4; i++)
        {
            MediaArticle other = articles[i];
            if (other.Id == article.Id || other.EventId != article.EventId)
            {
                continue;
            }

            string? kind = other.IsRetraction
                ? "опровержение"
                : other.Verification == MediaVerification.Disputed
                    ? "оспаривание"
                    : other.IsRumor ? "слух" : null;
            if (kind == null)
            {
                continue;
            }

            string label = kind + " — «" + other.OutletName + "»";
            if (seen.Add(label))
            {
                parts.Add(label);
            }
        }

        return parts.Count == 0 ? string.Empty : "Версии: " + string.Join(", ", parts);
    }

    private void CollectVersions(MediaArticle article)
    {
        _versions.Clear();
        List<MediaArticle> sameEvent = SortedEventVersions(article.EventId);
        if (sameEvent.Count == 0)
        {
            sameEvent.Add(article);
        }

        for (int i = 0; i < sameEvent.Count; i++)
        {
            MediaArticle version = sameEvent[i];
            _versions.Add(new MediaReaderVersion(
                version.OutletId,
                version.OutletName,
                version.Verification,
                TitleOf(version),
                version.Id == article.Id));
        }
    }

    private void CountVersions(ulong eventId, out int versionIndex, out int versionCount, ulong articleId)
    {
        List<MediaArticle> sameEvent = SortedEventVersions(eventId);
        if (sameEvent.Count == 0)
        {
            versionCount = 1;
            versionIndex = 0;
            return;
        }

        versionCount = sameEvent.Count;
        versionIndex = 0;
        for (int i = 0; i < sameEvent.Count; i++)
        {
            if (sameEvent[i].Id == articleId)
            {
                versionIndex = i;
                break;
            }
        }
    }

    private List<MediaArticle> SortedEventVersions(ulong eventId)
    {
        var sameEvent = new List<MediaArticle>(MediaState.MaxOutlets);
        if (eventId == 0UL)
        {
            // Нулевой идентификатор — локальное событие без группировки версий.
            return sameEvent;
        }

        MediaArticle[] articles = State.Feed.CaptureArticles();
        for (int i = 0; i < articles.Length; i++)
        {
            if (articles[i].EventId == eventId)
            {
                sameEvent.Add(articles[i]);
            }
        }

        sameEvent.Sort(static (left, right) => left.OutletId.CompareTo(right.OutletId));
        return sameEvent;
    }

    private int CompareArticles(MediaArticle left, MediaArticle right)
    {
        switch (Sort)
        {
            case MediaReaderSort.Newest:
                if (left.PublishedSecond != right.PublishedSecond)
                {
                    return right.PublishedSecond.CompareTo(left.PublishedSecond);
                }

                break;
            case MediaReaderSort.Importance:
                if (left.Importance != right.Importance)
                {
                    return right.Importance.CompareTo(left.Importance);
                }

                if (left.PublishedSecond != right.PublishedSecond)
                {
                    return right.PublishedSecond.CompareTo(left.PublishedSecond);
                }

                break;
            case MediaReaderSort.Outlet:
                int byName = string.CompareOrdinal(left.OutletName, right.OutletName);
                if (byName != 0)
                {
                    return byName;
                }

                if (left.PublishedSecond != right.PublishedSecond)
                {
                    return right.PublishedSecond.CompareTo(left.PublishedSecond);
                }

                break;
            default:
                int leftPriority = FeedPriority(left);
                int rightPriority = FeedPriority(right);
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

                break;
        }

        return left.Id.CompareTo(right.Id);
    }

    private int FeedPriority(MediaArticle article)
    {
        MediaSubscription? subscription = State.Feed.GetSubscription(article.OutletId);
        int priority = subscription is { Enabled: true } ? subscription.Priority : 0;
        return (priority * 4) + (int)article.Priority;
    }

    private string TitleOf(MediaArticle article)
    {
        if (TitleMode != MediaReaderTitleMode.Alien)
        {
            return article.Title;
        }

        return AlienTitleOf(article);
    }

    private string AlienTitleOf(MediaArticle article)
    {
        MediaOutlet? outlet = State.FindOutlet(article.OutletId);
        MediaLanguage language = outlet?.Language ?? MediaLanguage.Imperial;
        return MediaReaderTranslation.TranslateText(article.Title, article.Seed, language);
    }

    private bool MatchesOutletProfile(MediaArticle article)
    {
        if (!Filter.HasOutletProfileFilter)
        {
            return true;
        }

        MediaOutlet? outlet = State.FindOutlet(article.OutletId);
        if (outlet == null)
        {
            return false;
        }

        if (Filter.Language.HasValue && outlet.Language != Filter.Language.Value)
        {
            return false;
        }

        if (Filter.OwnerFaction.HasValue && outlet.OwnerFaction != Filter.OwnerFaction.Value)
        {
            return false;
        }

        if (Filter.Bias.HasValue && outlet.Bias != Filter.Bias.Value)
        {
            return false;
        }

        return true;
    }

    private MediaOutlet[] SortedOutlets()
    {
        var outlets = new List<MediaOutlet>(State.Outlets);
        outlets.Sort(static (left, right) =>
        {
            int byKind = left.Kind.CompareTo(right.Kind);
            return byKind != 0 ? byKind : left.Id.CompareTo(right.Id);
        });
        return outlets.ToArray();
    }

    private ulong[] SortedOutletIds()
    {
        MediaOutlet[] outlets = SortedOutlets();
        var ids = new ulong[outlets.Length];
        for (int i = 0; i < outlets.Length; i++)
        {
            ids[i] = outlets[i].Id;
        }

        return ids;
    }

    private static string DelayLabel(long delaySeconds)
    {
        long seconds = Math.Max(0L, delaySeconds);
        if (seconds < 3_600L)
        {
            long minutes = Math.Max(0L, (seconds + 59L) / 60L);
            return "задержка " + minutes.ToString(CultureInfo.InvariantCulture) + " мин";
        }

        long hours = seconds / 3_600L;
        long restMinutes = seconds % 3_600L / 60L;
        var builder = new StringBuilder(24);
        builder.Append("задержка ");
        builder.Append(hours.ToString(CultureInfo.InvariantCulture));
        builder.Append(" ч ");
        if (restMinutes < 10L)
        {
            builder.Append('0');
        }

        builder.Append(restMinutes.ToString(CultureInfo.InvariantCulture));
        builder.Append(" мин");
        return builder.ToString();
    }

    private static int Clamp(int index, int count)
        => count <= 0 ? 0 : Math.Clamp(index, 0, count - 1);
}
