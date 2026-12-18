using System;
using DarkSpace.Core.Media;
using DarkSpace.Core.Media.Reader;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Панель чтения СМИ: вкладки, фильтры, поиск, сортировка, подписки, выбор и деталь статьи.
/// </summary>
public sealed class MediaReaderModelTests
{
    [Fact]
    public void FeedTab_ShowsAllArticlesAndSelectsFirst()
    {
        MediaState state = MediaReaderTestKit.Scene(out _, out _, out _, out _, out _);
        var model = new MediaReaderModel(state);
        Assert.Equal(MediaReaderTab.Feed, model.Tab);
        Assert.Equal(3, model.Rows.Count);
        Assert.Equal(0, model.SelectedRow);
        Assert.True(model.Rows[0].IsSelected);
        Assert.False(model.Rows[1].IsSelected);
        Assert.NotNull(model.Detail);
        Assert.Equal(model.Rows[0].ArticleId, model.Detail!.Article.Id);
        Assert.Equal(3, model.UnreadCount);
    }

    [Fact]
    public void MoveSelection_ClampsAtBothEnds()
    {
        MediaState state = MediaReaderTestKit.Scene(out _, out _, out _, out _, out _);
        var model = new MediaReaderModel(state);
        model.MoveSelection(-5);
        Assert.Equal(0, model.SelectedRow);
        model.MoveSelection(99);
        Assert.Equal(model.Rows.Count - 1, model.SelectedRow);
        Assert.True(model.Rows[^1].IsSelected);
    }

    [Fact]
    public void TopicFilter_AndCycleWrapAroundToAll()
    {
        MediaState state = MediaReaderTestKit.Scene(out _, out _, out _, out _, out _);
        var model = new MediaReaderModel(state);
        model.SetTopic(MediaTopic.Cosmic);
        Assert.Single(model.Rows);
        Assert.All(model.Rows, row => Assert.Equal(MediaTopic.Cosmic, row.Topic));

        model.SetTopic(null);
        model.CycleTopic(1);
        Assert.Equal(MediaTopic.Cosmic, model.Filter.Topic);
        model.CycleTopic(-1);
        Assert.Null(model.Filter.Topic);
        Assert.Equal(3, model.Rows.Count);
    }

    [Fact]
    public void VerificationCycle_StartsFromConfirmedAndReturnsToAny()
    {
        MediaState state = MediaReaderTestKit.Scene(out _, out _, out _, out _, out _);
        var model = new MediaReaderModel(state);
        model.CycleVerification(1);
        Assert.Equal(MediaVerification.Confirmed, model.Filter.Verification);
        model.CycleVerification(-1);
        Assert.Null(model.Filter.Verification);
    }

    [Fact]
    public void Search_FindsByOutletNameCaseInsensitive_AndEmptyHidesDetail()
    {
        MediaState state = MediaReaderTestKit.Scene(out MediaOutlet tabloid, out _, out _, out _, out _);
        var model = new MediaReaderModel(state);
        model.SetSearchText(tabloid.Name.ToUpperInvariant());
        Assert.NotEmpty(model.Rows);
        Assert.All(model.Rows, row => Assert.Equal(tabloid.Name, row.OutletName));

        model.SetSearchText("нет-такой-новости-42");
        Assert.Empty(model.Rows);
        Assert.Null(model.Detail);
        Assert.Null(model.SelectedArticle);

        model.ClearSearch();
        Assert.Equal(3, model.Rows.Count);
        Assert.NotNull(model.Detail);
    }

    [Fact]
    public void SearchBuffer_AppendsBackspacesAndClampsLength()
    {
        MediaState state = MediaReaderTestKit.Scene(out _, out _, out _, out _, out _);
        var model = new MediaReaderModel(state);
        model.AppendSearch('a');
        model.AppendSearch('b');
        Assert.Equal("ab", model.SearchText);
        model.BackspaceSearch();
        Assert.Equal("a", model.SearchText);
        for (int i = 0; i < MediaReaderModel.MaxSearchLength + 8; i++)
        {
            model.AppendSearch('z');
        }

        Assert.Equal(MediaReaderModel.MaxSearchLength, model.SearchText.Length);
        model.AppendSearch('\t');
        Assert.Equal(MediaReaderModel.MaxSearchLength, model.SearchText.Length);
        model.ClearSearch();
        Assert.False(model.Filter.HasSearch);
    }

    [Fact]
    public void OutletFilter_LimitsRowsToSingleOutlet()
    {
        MediaState state = MediaReaderTestKit.Scene(out MediaOutlet tabloid, out _, out _, out _, out _);
        var model = new MediaReaderModel(state);
        model.SetOutletFilter(tabloid.Id);
        Assert.All(model.Rows, row => Assert.Equal(tabloid.Id, row.OutletId));
        Assert.Equal(2, model.Rows.Count);

        model.SetOutletFilter(null);
        model.CycleOutlet(1);
        Assert.NotNull(model.Filter.OutletId);
        Assert.NotEmpty(model.Rows);
    }

    [Fact]
    public void SortModes_ReorderFeedDeterministically()
    {
        MediaState state = MediaReaderTestKit.Scene(out _, out _, out _, out _, out _);
        var model = new MediaReaderModel(state);
        model.CycleSort(2);
        Assert.Equal(MediaReaderSort.Importance, model.Sort);
        Assert.Equal(900, model.Detail!.Article.Importance);
        for (int i = 1; i < model.Rows.Count; i++)
        {
            Assert.True(model.Rows[i - 1].Importance >= model.Rows[i].Importance);
        }

        model.CycleSort(1);
        Assert.Equal(MediaReaderSort.Outlet, model.Sort);
        for (int i = 1; i < model.Rows.Count; i++)
        {
            Assert.True(string.CompareOrdinal(model.Rows[i - 1].OutletName, model.Rows[i].OutletName) <= 0);
        }

        model.CycleSort(1);
        Assert.Equal(MediaReaderSort.Feed, model.Sort);
        Assert.Equal(MediaReaderSort.Feed, model.Preferences.Sort);
        Assert.Equal(3, model.Rows.Count);
        Assert.True(model.Rows[0].IsSelected);
    }

    [Fact]
    public void Subscription_TogglesAndFiltersBySubscribed()
    {
        MediaState state = MediaReaderTestKit.Scene(out MediaOutlet tabloid, out _, out _, out _, out _);
        var model = new MediaReaderModel(state);
        Assert.False(state.Feed.IsSubscribed(tabloid.Id));
        bool subscribed = model.ToggleSubscription();
        Assert.True(subscribed);
        Assert.True(state.Feed.IsSubscribed(tabloid.Id));

        model.ToggleSubscribedOnly();
        Assert.True(model.Filter.OnlySubscribed);
        Assert.All(model.Rows, row => Assert.Equal(tabloid.Id, row.OutletId));

        model.ToggleSubscription();
        Assert.False(state.Feed.IsSubscribed(tabloid.Id));
        Assert.Empty(model.Rows);
        Assert.Null(model.Detail);
    }

    [Fact]
    public void OutletsTab_ListsOutletsAndCyclesSubscriptionPriority()
    {
        MediaState state = MediaReaderTestKit.Scene(out MediaOutlet tabloid, out _, out _, out _, out _);
        var model = new MediaReaderModel(state);
        model.SetTab(MediaReaderTab.Outlets);
        Assert.Equal(2, model.OutletRows.Count);
        Assert.All(model.OutletRows, row => Assert.True(row.Index >= 0));
        Assert.Equal(model.OutletRows[0].OutletId, model.SelectedOutletId);

        model.MoveSelection(1);
        Assert.Equal(1, model.SelectedRow);

        model.SelectRow(0);
        Assert.True(model.ActivateSelection());
        Assert.True(state.Feed.IsSubscribed(model.OutletRows[0].OutletId));
        Assert.Equal(2, model.CycleSubscriptionPriority(1));
        Assert.Equal(2, state.Feed.GetSubscription(model.OutletRows[0].OutletId)!.Priority);
        Assert.Equal(1, model.CycleSubscriptionPriority(-1));
        Assert.Equal(1, state.Feed.GetSubscription(model.OutletRows[0].OutletId)!.Priority);

        model.SetTab(MediaReaderTab.Feed);
        Assert.Equal(tabloid.Id, model.SelectedArticle!.OutletId);
    }

    [Fact]
    public void ActivateSelection_MarksArticleReadAndUnreadFilterHidesIt()
    {
        MediaState state = MediaReaderTestKit.Scene(out _, out _, out _, out _, out _);
        var model = new MediaReaderModel(state);
        ulong first = model.Rows[0].ArticleId;
        Assert.True(model.ActivateSelection());
        Assert.True(state.Feed.IsRead(first));
        Assert.False(model.Rows[0].IsUnread);
        Assert.Equal(2, model.UnreadCount);

        model.ToggleUnreadOnly();
        Assert.DoesNotContain(model.Rows, row => row.ArticleId == first);
        model.ToggleUnreadOnly();
        Assert.Contains(model.Rows, row => row.ArticleId == first);
    }

    [Fact]
    public void ArchiveToggle_UpdatesFilterAndPreferences()
    {
        MediaState state = MediaReaderTestKit.Scene(out _, out _, out _, out _, out _);
        var model = new MediaReaderModel(state);
        Assert.True(model.Filter.IncludeExpired);
        model.ToggleArchive();
        Assert.False(model.Filter.IncludeExpired);
        Assert.False(model.Preferences.IncludeExpired);
        model.ToggleArchive();
        Assert.True(model.Filter.IncludeExpired);
    }

    [Fact]
    public void ResetFilters_ClearsSearchAndTopicButKeepsArchive()
    {
        MediaState state = MediaReaderTestKit.Scene(out _, out _, out _, out _, out _);
        var model = new MediaReaderModel(state);
        model.SetSearchText("abc");
        model.SetTopic(MediaTopic.War);
        model.ToggleUnreadOnly();
        model.ToggleArchive();
        model.ResetFilters();
        Assert.Equal(string.Empty, model.SearchText);
        Assert.Null(model.Filter.Topic);
        Assert.False(model.Filter.UnreadOnly);
        Assert.False(model.Filter.IncludeExpired);
        Assert.Equal(3, model.Rows.Count);
    }

    [Fact]
    public void Detail_CarriesCoordinatesDateStatusAndReadAlong()
    {
        MediaState state = MediaReaderTestKit.Scene(out MediaOutlet tabloid, out _, out _, out _, out _);
        var model = new MediaReaderModel(state);
        MediaReaderDetail detail = model.Detail!;
        MediaArticle article = detail.Article;
        Assert.Equal(article.CoordinatesFull, detail.CoordinatesLine);
        Assert.Equal(article.CoordinatesShort, detail.CoordinatesShortLine);
        Assert.Contains("Публикация:", detail.DateLine, StringComparison.Ordinal);
        Assert.Contains("Достоверность:", detail.StatusLine, StringComparison.Ordinal);
        Assert.Contains(tabloid.Name, detail.OutletLine, StringComparison.Ordinal);
        Assert.Equal(article.Paragraphs.Count, detail.Paragraphs.Count);
        Assert.True(detail.ReadAlong.Segments.Count >= 4);
        Assert.Equal(article.Id, detail.ReadAlong.ArticleId);
        Assert.False(detail.IsRead);
        Assert.False(detail.IsBookmarked);
    }

    [Fact]
    public void TitleMode_TogglesBetweenTranslationAndAlienOriginal()
    {
        MediaState state = MediaReaderTestKit.Scene(out _, out _, out _, out _, out _);
        var model = new MediaReaderModel(state);
        MediaArticle article = model.Detail!.Article;
        model.CycleTitleMode();
        Assert.Equal(MediaReaderTitleMode.Alien, model.TitleMode);
        Assert.Equal(MediaReaderTitleMode.Alien, model.Preferences.TitleMode);
        Assert.Equal(model.Detail!.AlienTitle, model.Detail!.Title);
        Assert.Equal(model.Detail!.AlienTitle, model.Rows[0].Title);
        Assert.StartsWith("перевод:", model.Detail!.SubtitleLine, StringComparison.Ordinal);

        model.CycleTitleMode();
        Assert.Equal(MediaReaderTitleMode.Translated, model.TitleMode);
        Assert.Equal(article.Title, model.Detail!.Title);
        Assert.Equal(article.Title, model.Rows[0].Title);
        Assert.Contains("оригинал:", model.Detail!.SubtitleLine, StringComparison.Ordinal);
    }

    [Fact]
    public void AdvanceClock_MovesFreshnessForward()
    {
        MediaState state = MediaReaderTestKit.Scene(out _, out _, out _, out _, out _);
        var model = new MediaReaderModel(state);
        double before = model.Detail!.Freshness01;
        long now = model.NowSecond;
        model.AdvanceClock(now + 600L);
        Assert.True(model.NowSecond > now);
        Assert.True(model.Detail!.Freshness01 <= before);
        model.AdvanceClock(now - 100L);
        Assert.Equal(now + 600L, model.NowSecond);
    }

    [Fact]
    public void TabCycle_WrapsThroughAllTabs()
    {
        MediaState state = MediaReaderTestKit.Scene(out _, out _, out _, out _, out _);
        var model = new MediaReaderModel(state);
        model.CycleTab(1);
        Assert.Equal(MediaReaderTab.Outlets, model.Tab);
        model.CycleTab(1);
        Assert.Equal(MediaReaderTab.Bookmarks, model.Tab);
        Assert.Empty(model.Rows);
        model.CycleTab(1);
        Assert.Equal(MediaReaderTab.Feed, model.Tab);
        model.CycleTab(-1);
        Assert.Equal(MediaReaderTab.Bookmarks, model.Tab);
    }

    [Fact]
    public void PageSelection_MovesByPageRows()
    {
        MediaState state = MediaReaderTestKit.Scene(out _, out _, out _, out _, out _);
        var model = new MediaReaderModel(state);
        model.PageSelection(1);
        Assert.Equal(model.Rows.Count - 1, model.SelectedRow);
        model.PageSelection(-1);
        Assert.Equal(0, model.SelectedRow);
    }
}
