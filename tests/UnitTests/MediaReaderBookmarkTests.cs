using System;
using DarkSpace.Core.Media;
using DarkSpace.Core.Media.Reader;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Закладки читателя СМИ: переключение, вкладка, фильтр и сохранение в JSON.
/// </summary>
public sealed class MediaReaderBookmarkTests
{
    [Fact]
    public void ToggleBookmark_AddsAndRemovesForSelectedArticle()
    {
        MediaState state = MediaReaderTestKit.Scene(out _, out _, out _, out _, out _);
        var model = new MediaReaderModel(state);
        ulong id = model.Rows[0].ArticleId;
        Assert.Equal(0, model.BookmarkCount);

        Assert.True(model.ToggleBookmark());
        Assert.Equal(1, model.BookmarkCount);
        Assert.True(model.Preferences.IsBookmarked(id));
        Assert.True(model.Detail!.IsBookmarked);
        Assert.Contains(model.Rows[0].Badges, badge => badge.Kind == MediaReaderBadgeKind.Bookmark);

        Assert.False(model.ToggleBookmark());
        Assert.Equal(0, model.BookmarkCount);
        Assert.False(model.Preferences.IsBookmarked(id));
        Assert.False(model.Detail!.IsBookmarked);
    }

    [Fact]
    public void BookmarksTab_ShowsOnlyBookmarkedArticles()
    {
        MediaState state = MediaReaderTestKit.Scene(out _, out _, out _, out _, out _);
        var model = new MediaReaderModel(state);
        ulong id = model.Rows[1].ArticleId;
        model.SelectRow(1);
        model.ToggleBookmark();
        model.SetTab(MediaReaderTab.Bookmarks);
        Assert.Single(model.Rows);
        Assert.Equal(id, model.Rows[0].ArticleId);
        Assert.True(model.Rows[0].IsBookmarked);

        model.ToggleBookmark();
        Assert.Empty(model.Rows);
        Assert.Null(model.Detail);
        Assert.Equal(0, model.BookmarkCount);
    }

    [Fact]
    public void BookmarksOnlyFilter_AppliesToFeedTab()
    {
        MediaState state = MediaReaderTestKit.Scene(out _, out _, out _, out _, out _);
        var model = new MediaReaderModel(state);
        model.ToggleBookmark();
        model.ToggleBookmarksOnly();
        Assert.True(model.Filter.OnlyBookmarked);
        Assert.Single(model.Rows);

        model.ToggleBookmarksOnly();
        Assert.Equal(3, model.Rows.Count);
    }

    [Fact]
    public void Preferences_KeepBookmarksSortedAndDeduplicated()
    {
        var preferences = new MediaReaderPreferences(1UL);
        Assert.True(preferences.AddBookmark(9UL));
        Assert.True(preferences.AddBookmark(3UL));
        Assert.True(preferences.AddBookmark(5UL));
        Assert.False(preferences.AddBookmark(5UL));
        Assert.Equal(new ulong[] { 3UL, 5UL, 9UL }, preferences.CaptureBookmarks());
        Assert.True(preferences.RemoveBookmark(5UL));
        Assert.False(preferences.RemoveBookmark(5UL));
        Assert.Equal(new ulong[] { 3UL, 9UL }, preferences.CaptureBookmarks());
        preferences.ClearBookmarks();
        Assert.Equal(0, preferences.BookmarkCount);
    }

    [Fact]
    public void Preferences_EnforceBookmarkLimit()
    {
        var preferences = new MediaReaderPreferences(1UL);
        for (int i = 0; i < MediaReaderPreferences.MaxBookmarks; i++)
        {
            Assert.True(preferences.AddBookmark((ulong)(i + 1)));
        }

        Assert.Equal(MediaReaderPreferences.MaxBookmarks, preferences.BookmarkCount);
        Assert.False(preferences.AddBookmark(MediaReaderPreferences.MaxBookmarks + 1UL));
        Assert.Equal(MediaReaderPreferences.MaxBookmarks, preferences.BookmarkCount);
    }

    [Fact]
    public void Bookmarks_SurviveJsonRoundTrip()
    {
        var preferences = new MediaReaderPreferences(MediaReaderTestKit.Scene(out _, out _, out _, out _, out _).WorldSeed);
        preferences.AddBookmark(42UL);
        preferences.AddBookmark(7UL);
        preferences.SetTitleMode(MediaReaderTitleMode.Alien);
        preferences.SetSort(MediaReaderSort.Newest);
        preferences.SetTab(MediaReaderTab.Bookmarks);
        preferences.SetIncludeExpired(false);

        string json = MediaReaderPreferences.ToJson(preferences);
        MediaReaderPreferences restored = MediaReaderPreferences.FromJson(json);
        Assert.Equal(preferences.WorldSeed, restored.WorldSeed);
        Assert.Equal(preferences.CaptureBookmarks(), restored.CaptureBookmarks());
        Assert.Equal(MediaReaderTitleMode.Alien, restored.TitleMode);
        Assert.Equal(MediaReaderSort.Newest, restored.Sort);
        Assert.Equal(MediaReaderTab.Bookmarks, restored.Tab);
        Assert.False(restored.IncludeExpired);
        Assert.Equal(json, MediaReaderPreferences.ToJson(restored));
    }

    [Fact]
    public void Bookmarks_RestoreIntoModelAndAffectRows()
    {
        MediaState state = MediaReaderTestKit.Scene(out _, out _, out _, out _, out _);
        ulong id = state.Feed.CaptureArticles()[0].Id;
        var preferences = new MediaReaderPreferences(state.WorldSeed);
        preferences.AddBookmark(id);
        var model = new MediaReaderModel(state, preferences);
        Assert.Equal(1, model.BookmarkCount);
        Assert.Contains(model.Rows, row => row.ArticleId == id && row.IsBookmarked);
    }

    [Fact]
    public void Preferences_RejectForeignWorldInModel()
    {
        MediaState state = MediaReaderTestKit.Scene(out _, out _, out _, out _, out _);
        var preferences = new MediaReaderPreferences(state.WorldSeed + 1UL);
        Assert.Throws<ArgumentException>(() => new MediaReaderModel(state, preferences));
    }
}
