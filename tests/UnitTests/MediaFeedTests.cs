using System;
using System.Collections.Generic;
using DarkSpace.Core.Factions;
using DarkSpace.Core.Media;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Лента СМИ: подписки, фильтры, поиск, непрочитанное, приоритеты и устаревание.</summary>
public sealed class MediaFeedTests
{
    [Fact]
    public void Add_DeduplicatesById()
    {
        MediaArticle article = MediaTestKit.Article(MediaTestKit.Outlet());
        var feed = new MediaFeed(30_000L);
        Assert.True(feed.Add(article));
        Assert.False(feed.Add(article));
        Assert.Equal(1, feed.ArticleCount);
        Assert.Equal(1L, feed.AddedTotal);
    }

    [Fact]
    public void Add_TrimsToMaximumRing()
    {
        MediaArticle article = MediaTestKit.Article(MediaTestKit.Outlet());
        var feed = new MediaFeed(30_000L);
        for (int i = 0; i < MediaFeed.MaxArticles + 1; i++)
        {
            MediaArticle copy = article with
            {
                Id = (ulong)(i + 1),
                Title = "Новость " + i,
                EventId = (ulong)(i + 1),
            };
            copy.Validate();
            feed.Add(copy);
        }

        Assert.Equal(MediaFeed.MaxArticles, feed.ArticleCount);
        Assert.Equal(1L, feed.DroppedTotal);
    }

    [Fact]
    public void SubscribeAndUnsubscribe_ToggleState()
    {
        var feed = new MediaFeed();
        feed.Subscribe(7UL, 2);
        Assert.True(feed.IsSubscribed(7UL));
        Assert.Equal(2, feed.GetSubscription(7UL)!.Priority);
        feed.Unsubscribe(7UL);
        Assert.False(feed.IsSubscribed(7UL));
        Assert.NotNull(feed.GetSubscription(7UL));
        feed.RemoveSubscription(7UL);
        Assert.Null(feed.GetSubscription(7UL));
    }

    [Fact]
    public void Query_FiltersByTopic()
    {
        MediaArticle cosmic = MediaTestKit.Article(MediaTestKit.Outlet(), MediaEventKind.Supernova, 1);
        MediaArticle crime = MediaTestKit.Article(MediaTestKit.Outlet(), MediaEventKind.PlayerWanted, 2);
        var feed = new MediaFeed(30_000L);
        feed.Add(cosmic);
        feed.Add(crime);
        MediaArticle[] result = feed.Query(new MediaFeedFilter { Topic = MediaTopic.Cosmic });
        Assert.Single(result);
        Assert.Equal(cosmic.Id, result[0].Id);
    }

    [Fact]
    public void Query_FiltersByOutletKindAndImportance()
    {
        MediaArticle tabloid = MediaTestKit.Article(MediaTestKit.Outlet(MediaOutletKind.Tabloid), MediaEventKind.Supernova, 3, importance: 700);
        MediaArticle science = MediaTestKit.Article(MediaTestKit.Outlet(MediaOutletKind.DataBroker), MediaEventKind.Supernova, 4, importance: 200);
        var feed = new MediaFeed(30_000L);
        feed.Add(tabloid);
        feed.Add(science);
        Assert.Single(feed.Query(new MediaFeedFilter { OutletKind = MediaOutletKind.Tabloid }));
        Assert.Single(feed.Query(new MediaFeedFilter { MinImportance = 500 }));
        Assert.Equal(2, feed.Query(new MediaFeedFilter { MinImportance = 0 }).Length);
    }

    [Fact]
    public void Query_FiltersByRegion()
    {
        MediaArticle article = MediaTestKit.Article(MediaTestKit.Outlet());
        var feed = new MediaFeed(30_000L);
        feed.Add(article);
        Assert.Empty(feed.Query(new MediaFeedFilter { GalaxyIndex = 9 }));
        Assert.Single(feed.Query(new MediaFeedFilter { GalaxyIndex = 1, SectorIndex = 2, SystemIndex = 7 }));
    }

    [Fact]
    public void Query_FiltersUnreadAndSubscriptions()
    {
        MediaArticle first = MediaTestKit.Article(MediaTestKit.Outlet(index: 1), MediaEventKind.Supernova, 5, importance: 700);
        MediaArticle second = MediaTestKit.Article(MediaTestKit.Outlet(index: 2), MediaEventKind.Supernova, 6, importance: 300);
        var feed = new MediaFeed(30_000L);
        feed.Add(first);
        feed.Add(second);
        feed.Subscribe(first.OutletId, 3);
        Assert.Single(feed.Query(new MediaFeedFilter { OnlySubscribed = true }));
        feed.MarkRead(first.Id);
        Assert.Single(feed.Query(new MediaFeedFilter { UnreadOnly = true }));
        Assert.Equal(1, feed.UnreadCount());
    }

    [Fact]
    public void MarkAllRead_MarksEveryArticle()
    {
        var feed = new MediaFeed(30_000L);
        feed.Add(MediaTestKit.Article(MediaTestKit.Outlet(index: 1), MediaEventKind.Supernova, 7));
        feed.Add(MediaTestKit.Article(MediaTestKit.Outlet(index: 2), MediaEventKind.Supernova, 8));
        int marked = feed.MarkAllRead();
        Assert.Equal(2, marked);
        Assert.Equal(0, feed.UnreadCount());
    }

    [Fact]
    public void Search_IsCaseInsensitiveAndLooksIntoBody()
    {
        MediaArticle article = MediaTestKit.Article(MediaTestKit.Outlet(), MediaEventKind.Supernova, 9);
        var feed = new MediaFeed(30_000L);
        feed.Add(article);
        Assert.Single(feed.Search("сверхновая"));
        Assert.Single(feed.Search("ДИСТАНЦИЯ"));
        Assert.Empty(feed.Search("нет-такого-текста"));
    }

    [Fact]
    public void Query_HidesFutureAndExpiredArticles()
    {
        MediaArticle baseArticle = MediaTestKit.Article(MediaTestKit.Outlet(index: 1));
        var feed = new MediaFeed(100L);
        MediaArticle future = MediaTestKit.WithTimes(baseArticle, 20_000L, 20_000L, 30_000L);
        MediaArticle expired = MediaTestKit.WithTimes(
            MediaTestKit.Article(MediaTestKit.Outlet(index: 2), MediaEventKind.Supernova, 11),
            0L,
            0L,
            10L);
        MediaArticle fresh = MediaTestKit.WithTimes(
            MediaTestKit.Article(MediaTestKit.Outlet(index: 3), MediaEventKind.Supernova, 12),
            0L,
            0L,
            10_000L);
        feed.Add(future);
        feed.Add(expired);
        feed.Add(fresh);
        MediaArticle[] result = feed.Query();
        Assert.Single(result);
        Assert.Equal(fresh.Id, result[0].Id);
    }

    [Fact]
    public void Prune_RemovesExpiredArticles()
    {
        MediaArticle baseArticle = MediaTestKit.Article(MediaTestKit.Outlet());
        MediaArticle expired = MediaTestKit.WithTimes(baseArticle, 0L, 0L, 10L);
        var feed = new MediaFeed(100L);
        feed.Add(expired);
        Assert.Equal(1, feed.Prune(100L));
        Assert.Equal(0, feed.ArticleCount);
    }

    [Fact]
    public void CaptureTop_PrioritizesSubscribedOutlet()
    {
        MediaArticle important = MediaTestKit.Article(MediaTestKit.Outlet(index: 1), MediaEventKind.Supernova, 13, importance: 900);
        MediaArticle subscribed = MediaTestKit.Article(MediaTestKit.Outlet(index: 2), MediaEventKind.Supernova, 14, importance: 200);
        var feed = new MediaFeed(30_000L);
        feed.Add(important);
        feed.Add(subscribed);
        feed.Subscribe(subscribed.OutletId, 3);
        MediaArticle[] top = feed.CaptureTop(1);
        Assert.Single(top);
        Assert.Equal(subscribed.Id, top[0].Id);
    }

    [Fact]
    public void Filter_CanExcludeRumorsAndRetractions()
    {
        MediaArticle article = MediaTestKit.Article(MediaTestKit.Outlet(MediaOutletKind.Tabloid));
        MediaArticle rumor = article with
        {
            Verification = MediaVerification.Rumor,
            IsRumor = true,
            IsRetraction = false,
        };
        rumor.Validate();
        var feed = new MediaFeed(30_000L);
        feed.Add(rumor);
        MediaFeedFilter excludeRumors = new() { IncludeRumors = false };
        Assert.Empty(feed.Query(excludeRumors));
        Assert.Single(feed.Query(new MediaFeedFilter { IncludeRumors = true }));
    }

    }