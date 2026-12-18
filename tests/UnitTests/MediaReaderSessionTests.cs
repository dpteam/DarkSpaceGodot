using System;
using DarkSpace.Core.Media;
using DarkSpace.Core.Media.Reader;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Сессия терминала инопланетных СМИ: открытие/закрытие модального состояния, привязка живого
/// состояния мира и загрузка/сохранение закладок игрока.
/// </summary>
public sealed class MediaReaderSessionTests
{
    [Fact]
    public void OpenClose_TogglesModalStateAndRaisesEventsOnce()
    {
        MediaState state = MediaReaderTestKit.Scene(out _, out _, out _, out _, out _);
        var session = new MediaReaderSession(state);
        int opened = 0;
        int closed = 0;
        session.Opened += () => opened++;
        session.Closed += () => closed++;

        Assert.False(session.IsOpen);
        Assert.False(session.IsModal);

        Assert.True(session.Open());
        Assert.True(session.IsOpen);
        Assert.True(session.IsModal);
        Assert.Equal(1, opened);

        Assert.False(session.Open());
        Assert.Equal(1, opened);

        Assert.True(session.Close());
        Assert.False(session.IsOpen);
        Assert.False(session.IsModal);
        Assert.Equal(1, closed);

        Assert.False(session.Close());
        Assert.True(session.Toggle());
        Assert.True(session.IsOpen);
        Assert.Equal(2, opened);
        Assert.Equal(1, closed);
    }

    [Fact]
    public void Bind_KeepsBookmarksAndModesForTheSameWorld()
    {
        MediaState first = MediaReaderTestKit.Scene(out _, out _, out MediaArticle cosmic, out _, out _);
        var session = new MediaReaderSession(first);
        session.Model.CycleTitleMode();
        session.Preferences.AddBookmark(cosmic.Id);
        int bound = 0;
        session.StateBound += _ => bound++;

        var second = new MediaState(first.WorldSeed, first.ClockSecond + 600L);
        second.AddOutlets(first.Outlets);
        second.Feed.AddRange(first.Feed.CaptureArticles());
        session.Bind(second);

        Assert.Equal(1, bound);
        Assert.Same(second, session.State);
        Assert.Equal(first.WorldSeed, session.Model.State.WorldSeed);
        Assert.Equal(MediaReaderTitleMode.Alien, session.Model.TitleMode);
        Assert.True(session.Model.Preferences.IsBookmarked(cosmic.Id));
        Assert.Equal(1, session.Model.BookmarkCount);
    }

    [Fact]
    public void Bind_RejectsStateFromAnotherWorld()
    {
        MediaState state = MediaReaderTestKit.Scene(out _, out _, out _, out _, out _);
        var session = new MediaReaderSession(state);
        var foreign = new MediaState(state.WorldSeed ^ 0xDEADUL, 0L);

        Assert.Throws<ArgumentException>(() => session.Bind(foreign));
        Assert.Same(state, session.State);
    }

    [Fact]
    public void Preferences_SaveAndLoadRoundTripThroughStore()
    {
        MediaState state = MediaReaderTestKit.Scene(out _, out _, out MediaArticle cosmic, out _, out _);
        var store = new MemoryStore();
        var session = new MediaReaderSession(state);
        session.Preferences.AddBookmark(cosmic.Id);
        session.Preferences.SetTab(MediaReaderTab.Bookmarks);
        session.Preferences.SetSort(MediaReaderSort.Importance);
        session.Preferences.SetIncludeExpired(false);

        Assert.True(session.SavePreferences(store));
        Assert.Equal(1, store.Writes);
        Assert.False(string.IsNullOrWhiteSpace(store.Json));

        var restored = new MediaReaderSession(state);
        MediaStateLoadStatus status = restored.LoadPreferences(store);

        Assert.Equal(MediaStateLoadStatus.Ok, status);
        Assert.True(restored.Preferences.IsBookmarked(cosmic.Id));
        Assert.Equal(MediaReaderTab.Bookmarks, restored.Preferences.Tab);
        Assert.Equal(MediaReaderSort.Importance, restored.Preferences.Sort);
        Assert.False(restored.Preferences.IncludeExpired);
    }

    [Fact]
    public void LoadPreferences_EmptyOrBrokenJsonFallsBackToFreshAndKeepsTerminalUsable()
    {
        MediaState state = MediaReaderTestKit.Scene(out _, out _, out _, out _, out _);

        var fromEmpty = new MediaReaderSession(state);
        Assert.Equal(MediaStateLoadStatus.Empty, fromEmpty.LoadPreferences((string?)null));
        Assert.Equal(0, fromEmpty.Preferences.BookmarkCount);
        Assert.True(fromEmpty.Open());
        Assert.NotEmpty(fromEmpty.Model.Rows);

        var fromBroken = new MediaReaderSession(state);
        Assert.Equal(MediaStateLoadStatus.Corrupt, fromBroken.LoadPreferences("{ это не json"));
        Assert.Equal(0, fromBroken.Preferences.BookmarkCount);
        Assert.NotNull(fromBroken.Model.Detail);
    }

    [Fact]
    public void LoadPreferences_IgnoresBookmarksFromAnotherWorld()
    {
        MediaState state = MediaReaderTestKit.Scene(out _, out _, out MediaArticle cosmic, out _, out _);
        var foreign = new MediaReaderPreferences(state.WorldSeed ^ 0xA11EUL);
        foreign.AddBookmark(cosmic.Id);
        string json = MediaReaderPreferences.ToJson(foreign);

        var session = new MediaReaderSession(state);
        MediaStateLoadStatus status = session.LoadPreferences(json);

        Assert.Equal(MediaStateLoadStatus.Corrupt, status);
        Assert.Equal(0, session.Preferences.BookmarkCount);
        Assert.Equal(state.WorldSeed, session.Preferences.WorldSeed);
    }

    [Fact]
    public void SyncClock_AdvancesModelAndIgnoresBackwardsTime()
    {
        MediaState state = MediaReaderTestKit.Scene(out _, out _, out _, out _, out _);
        var session = new MediaReaderSession(state);
        long start = session.Model.NowSecond;

        session.SyncClock(start + 900L);
        Assert.Equal(start + 900L, session.Model.NowSecond);
        Assert.Equal(start + 900L, state.ClockSecond);

        session.SyncClock(start - 5_000L);
        Assert.Equal(start + 900L, session.Model.NowSecond);
    }

    private sealed class MemoryStore : IMediaReaderPreferencesStore
    {
        public string? Json { get; private set; }

        public int Writes { get; private set; }

        public string? Read() => Json;

        public bool Write(string json)
        {
            Json = json;
            Writes++;
            return true;
        }
    }
}