using System;
using System.IO;
using DarkSpace.Core.Media;
using DarkSpace.Core.Media.Reader;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Версии события у разных изданий, бейджи слухов/опровержений/приоритета и JSON настроек.
/// </summary>
public sealed class MediaReaderVersionAndJsonTests
{
    [Fact]
    public void Detail_ListsAllVersionsOfSameEventInOutletOrder()
    {
        MediaState state = MediaReaderTestKit.VersionScene(
            out MediaOutlet agency,
            out MediaOutlet tabloid,
            out MediaArticle agencyArticle,
            out MediaArticle tabloidArticle);
        var model = new MediaReaderModel(state);
        model.SetOutletFilter(agency.Id);
        MediaReaderDetail detail = model.Detail!;
        Assert.Equal(agencyArticle.Id, detail.Article.Id);
        Assert.Equal(2, detail.VersionCount);
        Assert.True(detail.HasVersions);
        Assert.Equal(2, detail.Versions.Count);
        Assert.True(detail.Versions[0].OutletId < detail.Versions[1].OutletId);
        int current = 0;
        for (int i = 0; i < detail.Versions.Count; i++)
        {
            if (detail.Versions[i].IsCurrent)
            {
                current++;
                Assert.Equal(agency.Id, detail.Versions[i].OutletId);
            }
        }

        Assert.Equal(1, current);
        Assert.Equal(agency.Id, detail.Versions[detail.VersionIndex].OutletId);
        Assert.Equal(agencyArticle.Id, detail.Article.Id);

        model.SetOutletFilter(tabloid.Id);
        Assert.Equal(tabloidArticle.Id, model.Detail!.Article.Id);
        Assert.Equal(tabloid.Id, model.Detail!.Versions[model.Detail!.VersionIndex].OutletId);
        Assert.NotEqual(detail.VersionIndex, model.Detail!.VersionIndex);
    }

    [Fact]
    public void Rows_CarryVersionBadgeWhenEventHasSeveralVersions()
    {
        MediaState state = MediaReaderTestKit.VersionScene(out _, out _, out _, out _);
        var model = new MediaReaderModel(state);
        Assert.Equal(2, model.Rows.Count);
        Assert.All(model.Rows, row => Assert.Contains(
            row.Badges,
            badge => badge.Kind == MediaReaderBadgeKind.Version && badge.Label.Contains("/2", StringComparison.Ordinal)));
        Assert.Contains("ВЕРСИЯ", model.Rows[0].BadgeLine, StringComparison.Ordinal);
    }

    [Fact]
    public void RumorAndRetraction_BadgesAreExplicit()
    {
        MediaState scene = MediaReaderTestKit.Scene(
            out MediaOutlet tabloid,
            out MediaOutlet science,
            out MediaArticle cosmic,
            out MediaArticle crime,
            out MediaArticle war);
        MediaArticle rumor = MediaReaderTestKit.WithVerification(cosmic, MediaVerification.Rumor);
        MediaArticle retracted = MediaReaderTestKit.WithVerification(crime, MediaVerification.Retracted);
        var state = new MediaState(scene.WorldSeed, scene.ClockSecond);
        state.AddOutlets(new[] { tabloid, science });
        state.Feed.AddRange(new[] { rumor, retracted, war });
        state.AdvanceTo(MediaReaderTestKit.LatestPublished(state) + 1L);

        var model = new MediaReaderModel(state);
        MediaReaderRow rumorRow = FindRow(model, rumor.Id);
        MediaReaderRow retractedRow = FindRow(model, retracted.Id);
        Assert.Contains(rumorRow.Badges, badge => badge.Kind == MediaReaderBadgeKind.Rumor && badge.Label == "СЛУХ");
        Assert.Contains(retractedRow.Badges, badge => badge.Kind == MediaReaderBadgeKind.Retraction && badge.Label == "ОПРОВЕРГНУТО");
        Assert.DoesNotContain(rumorRow.Badges, badge => badge.Kind == MediaReaderBadgeKind.Verification);

        model.SelectRow(rumorRow.Index);
        Assert.Equal(MediaVerification.Rumor, model.Detail!.Article.Verification);
        Assert.Equal("СЛУХ", MediaReaderBadgeFactory.LabelOf(model.Detail!.Badges, MediaReaderBadgeKind.Rumor));
    }

    [Fact]
    public void PriorityBadge_AppearsForBreakingNews()
    {
        MediaState state = MediaReaderTestKit.Scene(out _, out _, out _, out _, out MediaArticle war);
        var model = new MediaReaderModel(state);
        Assert.Equal(MediaPriority.Breaking, war.Priority);
        MediaReaderRow row = FindRow(model, war.Id);
        Assert.Contains(
            row.Badges,
            badge => badge.Kind == MediaReaderBadgeKind.Priority && badge.Label == "СРОЧНЫЙ");
    }

    [Fact]
    public void FreshnessBadge_ShowsArchiveAfterExpiration()
    {
        MediaState state = MediaReaderTestKit.Scene(out _, out _, out MediaArticle cosmic, out _, out _);
        var model = new MediaReaderModel(state);
        model.AdvanceClock(cosmic.ExpireSecond + 120L);
        MediaReaderRow row = FindRow(model, cosmic.Id);
        Assert.Contains(
            row.Badges,
            badge => badge.Kind == MediaReaderBadgeKind.Freshness && badge.Label == "УСТАРЕЛО");
        Assert.True(model.Filter.IncludeExpired);

        model.ToggleArchive();
        Assert.DoesNotContain(model.Rows, candidate => candidate.ArticleId == cosmic.Id);
    }

    [Fact]
    public void SubscriptionAndUnreadBadges_TrackState()
    {
        MediaState state = MediaReaderTestKit.Scene(out MediaOutlet tabloid, out _, out _, out _, out _);
        var model = new MediaReaderModel(state);
        model.ToggleSubscription();
        Assert.Contains(model.Rows, row => row.Badges.Any(badge => badge.Kind == MediaReaderBadgeKind.Subscription));
        Assert.Equal(tabloid.Id, model.SelectedArticle!.OutletId);

        Assert.True(model.ActivateSelection());
        Assert.DoesNotContain(model.Rows[0].Badges, badge => badge.Kind == MediaReaderBadgeKind.Unread);
    }

    [Fact]
    public void VersionTitles_FollowTitleMode()
    {
        MediaState state = MediaReaderTestKit.VersionScene(out _, out _, out _, out _);
        var model = new MediaReaderModel(state);
        string translated = model.Detail!.Versions[0].Title;
        Assert.Equal(model.Detail!.Article.Title, translated);
        model.CycleTitleMode();
        Assert.NotEqual(translated, model.Detail!.Versions[0].Title);
        Assert.Equal(model.Detail!.AlienTitle, model.Detail!.Versions[model.Detail!.VersionIndex].Title);
    }

    [Fact]
    public void LocalEventWithoutId_IsNotGroupedIntoVersions()
    {
        MediaOutlet outlet = MediaTestKit.Outlet(MediaOutletKind.NewsAgency, index: 8);
        var state = new MediaState(MediaTestKit.WorldSeed, 30_000L);
        state.AddOutlet(outlet);
        MediaArticle first = MediaTestKit.Article(outlet, MediaEventKind.Generic, 0UL);
        MediaArticle second = MediaTestKit.Article(outlet, MediaEventKind.Discovery, 0UL, eventSecond: 2_000L);
        state.Feed.AddRange(new[] { first, second });
        state.AdvanceTo(MediaReaderTestKit.LatestPublished(state) + 1L);

        var model = new MediaReaderModel(state);
        Assert.Equal(2, model.Rows.Count);
        Assert.NotNull(model.Detail);
        Assert.Equal(1, model.Detail!.VersionCount);
        Assert.Single(model.Detail!.Versions);
        Assert.True(model.Detail!.Versions[0].IsCurrent);
        Assert.False(model.Detail!.HasVersions);
    }

    [Fact]
    public void PreferencesJson_IsExactAndInvariant()
    {
        var preferences = new MediaReaderPreferences(7UL);
        preferences.AddBookmark(2UL);
        preferences.AddBookmark(1UL);
        string json = MediaReaderPreferences.ToJson(preferences);
        Assert.Equal(
            "{\"SchemaVersion\":1,\"WorldSeed\":7,\"TitleMode\":0,\"Sort\":0,\"Tab\":0,\"IncludeExpired\":true,\"Bookmarks\":[1,2]}",
            json);
        Assert.Equal(json, MediaReaderPreferences.ToJson(MediaReaderPreferences.FromJson(json)));
    }

    [Fact]
    public void PreferencesJson_ReportsEmptyCorruptAndRepaired()
    {
        Assert.Equal(MediaStateLoadStatus.Empty, MediaReaderPreferences.TryLoad(null, out MediaReaderPreferences empty));
        Assert.Equal(0, empty.BookmarkCount);
        Assert.Equal(MediaStateLoadStatus.Empty, MediaReaderPreferences.TryLoad("   ", out _));
        Assert.Equal(MediaStateLoadStatus.Corrupt, MediaReaderPreferences.TryLoad("{oops", out MediaReaderPreferences corrupt));
        Assert.Equal(0, corrupt.BookmarkCount);

        string repairedJson =
            "{\"SchemaVersion\":9,\"WorldSeed\":3,\"TitleMode\":9,\"Sort\":99,\"Tab\":99,"
            + "\"IncludeExpired\":false,\"Bookmarks\":[5,5,2],\"Legacy\":true}";
        Assert.Equal(
            MediaStateLoadStatus.Repaired,
            MediaReaderPreferences.TryLoad(repairedJson, out MediaReaderPreferences repaired));
        Assert.Equal(MediaReaderSaveState.CurrentSchemaVersion, repaired.CaptureSave().SchemaVersion);
        Assert.Equal(MediaReaderTitleMode.Translated, repaired.TitleMode);
        Assert.Equal(MediaReaderSort.Feed, repaired.Sort);
        Assert.Equal(MediaReaderTab.Feed, repaired.Tab);
        Assert.False(repaired.IncludeExpired);
        Assert.Equal(new ulong[] { 2UL, 5UL }, repaired.CaptureBookmarks());

        Assert.Equal(MediaStateLoadStatus.Ok, MediaReaderPreferences.TryLoad("{}", out MediaReaderPreferences ok));
        Assert.Equal(1, ok.CaptureSave().SchemaVersion);
    }

    [Fact]
    public void PreferencesJson_RejectsEmptyInput()
    {
        Assert.Throws<ArgumentNullException>(() => MediaReaderPreferences.FromJson(null!));
        Assert.Throws<InvalidDataException>(() => MediaReaderPreferences.FromJson(string.Empty));
        Assert.Throws<InvalidDataException>(() => MediaReaderPreferences.FromJson("[]"));
    }

    private static MediaReaderRow FindRow(MediaReaderModel model, ulong articleId)
    {
        for (int i = 0; i < model.Rows.Count; i++)
        {
            if (model.Rows[i].ArticleId == articleId)
            {
                return model.Rows[i];
            }
        }

        throw new InvalidOperationException("Статья не найдена в выдаче читателя.");
    }
}
