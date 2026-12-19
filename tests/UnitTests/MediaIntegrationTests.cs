using System;
using System.Collections.Generic;
using DarkSpace.Core.Media;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Мосты СМИ с картой, миссиями и Галнетом: метки, наводки и утренняя сводка.
/// </summary>
public sealed class MediaIntegrationTests
{
    [Fact]
    public void MapMarkers_CarryCoordinatesAndLimitDeterministically()
    {
        MediaState state = Scene(out MediaArticle crime, out _, out _);
        MediaMapMarker[] all = MediaIntegration.BuildMapMarkers(state, state.ClockSecond);
        Assert.Equal(state.Feed.ArticleCount, all.Length);
        Assert.Contains(all, marker => marker.ArticleId == crime.Id);
        for (int i = 0; i < all.Length; i++)
        {
            Assert.Equal(MediaIntegration.BuildMarker(all[i].ArticleId == crime.Id ? crime : Find(state, all[i].ArticleId)!).CoordinatesShort, all[i].CoordinatesShort);
            Assert.False(string.IsNullOrWhiteSpace(all[i].Label));
            Assert.False(string.IsNullOrWhiteSpace(all[i].CoordinatesShort));
        }

        MediaMapMarker[] limited = MediaIntegration.BuildMapMarkers(state, state.ClockSecond, maxCount: 2);
        Assert.Equal(2, limited.Length);
        Assert.True(limited[0].Importance >= limited[1].Importance);
    }

    [Fact]
    public void MissionLeads_FollowEventKindsAndDeduplicate()
    {
        MediaState state = Scene(out MediaArticle crime, out MediaArticle war, out MediaArticle discovery);
        MediaMissionLead[] leads = MediaIntegration.BuildMissionLeads(state, state.ClockSecond);
        Assert.Contains(leads, lead => lead.Kind == MediaMissionKind.Bounty && lead.SourceArticleId == crime.Id);
        Assert.Contains(leads, lead => lead.Kind == MediaMissionKind.Escort && lead.SourceArticleId == war.Id);
        Assert.Contains(leads, lead => lead.Kind == MediaMissionKind.Survey && lead.SourceArticleId == discovery.Id);
        for (int i = 0; i < leads.Length; i++)
        {
            Assert.NotEqual(0UL, leads[i].LeadId);
            Assert.True(leads[i].RewardCredits > 0L);
            Assert.True(leads[i].ExpireSecond > state.ClockSecond);
            Assert.False(string.IsNullOrWhiteSpace(leads[i].Line));
            Assert.False(string.IsNullOrWhiteSpace(leads[i].CoordinatesFull));
        }

        Assert.Single(MediaIntegration.BuildMissionLeads(state, state.ClockSecond, maxCount: 1));
    }

    [Fact]
    public void MissionLead_IsNullForLowImportanceAndWrongEvent()
    {
        MediaOutlet outlet = MediaTestKit.Outlet(MediaOutletKind.NewsAgency, index: 0);
        MediaArticle low = MediaTestKit.Article(outlet, MediaEventKind.PlayerWanted, 500UL, 100);
        MediaArticle supernova = MediaTestKit.Article(outlet, MediaEventKind.Supernova, 501UL, 900);
        var state = new MediaState(MediaTestKit.WorldSeed, 50_000L);
        state.AddOutlets(new[] { outlet });
        Assert.Null(MediaIntegration.TryBuildMissionLead(state, low, state.ClockSecond));
        Assert.Null(MediaIntegration.TryBuildMissionLead(state, supernova, state.ClockSecond));
    }

    [Fact]
    public void Digest_GroupsByTopicAndReportsSubscriptions()
    {
        MediaState state = Scene(out _, out _, out _);
        MediaOutlet first = state.Outlets[0];
        state.Feed.Subscribe(first.Id, 2);
        MediaGalnetDigest digest = MediaIntegration.BuildDigest(state, state.ClockSecond);
        Assert.NotNull(digest.Lead);
        Assert.NotEmpty(digest.Sections);
        Assert.Contains("ГАЛНЕТ", digest.HeaderLine, StringComparison.Ordinal);
        Assert.Equal(1, digest.SubscribedCount);
        Assert.Equal(state.Outlets.Count, digest.OutletCount);
        for (int i = 0; i < digest.Sections.Count; i++)
        {
            Assert.NotEmpty(digest.Sections[i].Articles);
            Assert.InRange(digest.Sections[i].Articles.Count, 1, 3);
        }
    }

    private static MediaState Scene(
        out MediaArticle crime,
        out MediaArticle war,
        out MediaArticle discovery)
    {
        MediaOutlet tabloid = MediaTestKit.Outlet(MediaOutletKind.Tabloid, index: 0, minimumImportance: 0);
        MediaOutlet science = MediaTestKit.Outlet(MediaOutletKind.ScienceJournal, index: 1, minimumImportance: 0);
        var state = new MediaState(MediaTestKit.WorldSeed, 30_000L);
        state.AddOutlets(new[] { tabloid, science });
        crime = MediaTestKit.Article(tabloid, MediaEventKind.PlayerWanted, 21UL, 700);
        war = MediaTestKit.Article(tabloid, MediaEventKind.War, 22UL, 900);
        discovery = MediaTestKit.Article(science, MediaEventKind.Discovery, 23UL, 600);
        MediaArticle low = MediaTestKit.Article(science, MediaEventKind.Supernova, 24UL, 100);
        state.Feed.AddRange(new[] { crime, war, discovery, low });
        state.AdvanceTo(MediaReaderTestKit.LatestPublished(state) + 1L);
        return state;
    }

    private static MediaArticle? Find(MediaState state, ulong articleId)
    {
        MediaArticle[] articles = state.Feed.CaptureArticles();
        for (int i = 0; i < articles.Length; i++)
        {
            if (articles[i].Id == articleId)
            {
                return articles[i];
            }
        }

        return null;
    }
}