using System;
using System.IO;
using DarkSpace.Core.CosmicEvents;
using DarkSpace.Core.Factions;
using DarkSpace.Core.Media;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>JSON-сохранение СМИ: round-trip, статусы загрузки, клампы и битые записи.</summary>
public sealed class MediaPersistenceTests
{
    [Fact]
    public void State_RoundTrip_PreservesOutletsFeedSubscriptionsAndRead()
    {
        var state = new MediaState(MediaTestKit.WorldSeed, 1_000L);
        IReadOnlyList<MediaOutlet> outlets = state.GenerateOutlets(MediaTestKit.OwnerSeed, 4, FactionId.VoidSyndicate);
        Assert.NotEmpty(outlets);
        MediaOutlet outlet = outlets[0];
        MediaEventSignal signal = MediaTestKit.Signal(MediaEventKind.Supernova, eventId: 501, importance: 800);
        MediaArticle article = state.ArticleGenerator.Generate(outlet, signal, MediaTestKit.Observer);
        state.Feed.Add(article);
        state.Feed.Subscribe(outlet.Id, 2);
        state.Feed.MarkRead(article.Id);
        state.AdvanceTo(5_000L);

        string json = MediaState.ToJson(state);
        MediaState restored = MediaState.FromJson(json);

        Assert.Equal(state.WorldSeed, restored.WorldSeed);
        Assert.Equal(state.Outlets.Count, restored.Outlets.Count);
        Assert.Equal(outlet.Id, restored.Outlets[0].Id);
        Assert.Equal(outlet.Name, restored.Outlets[0].Name);
        Assert.Equal(1, restored.Feed.ArticleCount);
        Assert.Equal(article.Id, restored.Feed.CaptureArticles()[0].Id);
        Assert.Equal(article.CoordinatesFull, restored.Feed.CaptureArticles()[0].CoordinatesFull);
        Assert.True(restored.Feed.IsSubscribed(outlet.Id));
        Assert.True(restored.Feed.IsRead(article.Id));
        Assert.Equal(5_000L, restored.ClockSecond);
    }

    [Fact]
    public void TryLoad_EmptyJsonReturnsEmptyState()
    {
        MediaStateLoadStatus status = MediaState.TryLoad(null, MediaTestKit.WorldSeed, out MediaState state);
        Assert.Equal(MediaStateLoadStatus.Empty, status);
        Assert.Equal(MediaTestKit.WorldSeed, state.WorldSeed);
        Assert.Empty(state.Outlets);
        Assert.Equal(0, state.Feed.ArticleCount);
    }

    [Fact]
    public void TryLoad_CorruptJsonReturnsEmptyState()
    {
        MediaStateLoadStatus status = MediaState.TryLoad("{not-json", MediaTestKit.WorldSeed, out MediaState state);
        Assert.Equal(MediaStateLoadStatus.Corrupt, status);
        Assert.Equal(MediaTestKit.WorldSeed, state.WorldSeed);
    }

    [Fact]
    public void TryLoad_RepairedClampsNegativeFields()
    {
        var data = new MediaSaveState
        {
            WorldSeed = MediaTestKit.WorldSeed,
            Feed = new MediaFeedSaveData
            {
                ClockSecond = -10L,
                AddedTotal = -4L,
                DroppedTotal = -3L,
                ReadTotal = -2L,
            },
        };
        string json = MediaSaveState.ToJson(data);
        MediaStateLoadStatus status = MediaSaveState.TryLoad(json, out MediaSaveState loaded);
        Assert.Equal(MediaStateLoadStatus.Repaired, status);
        Assert.Equal(0L, loaded.Feed.ClockSecond);
        Assert.Equal(0L, loaded.Feed.AddedTotal);
        Assert.Equal(0L, loaded.Feed.DroppedTotal);
        Assert.Equal(0L, loaded.Feed.ReadTotal);
    }

    [Fact]
    public void Clamped_DropsBrokenOutletAndArticle()
    {
        var data = new MediaSaveState
        {
            WorldSeed = MediaTestKit.WorldSeed,
            Outlets =
            {
                new MediaOutletSaveData { Id = 1UL, Name = string.Empty },
            },
            Feed = new MediaFeedSaveData
            {
                Articles =
                {
                    new MediaArticleSaveData { Id = 2UL, Address = null },
                },
            },
        };
        MediaSaveState clamped = data.Clamped();
        Assert.Empty(clamped.Outlets);
        Assert.Empty(clamped.Feed.Articles);
    }

    [Fact]
    public void Clamped_DeduplicatesArticlesAndOutlets()
    {
        MediaOutlet outlet = MediaTestKit.Outlet();
        MediaArticle article = MediaTestKit.Article(outlet, MediaEventKind.Supernova, 601);
        MediaOutletSaveData outletData = MediaOutletSaveData.FromOutlet(outlet);
        MediaArticleSaveData articleData = MediaArticleSaveData.FromArticle(article);
        var data = new MediaSaveState
        {
            WorldSeed = MediaTestKit.WorldSeed,
            Outlets = { outletData, outletData },
            Feed = new MediaFeedSaveData { Articles = { articleData, articleData } },
        };
        MediaSaveState clamped = data.Clamped();
        Assert.Single(clamped.Outlets);
        Assert.Single(clamped.Feed.Articles);
    }

    [Fact]
    public void Clamped_ClampsSubscriptionPriority()
    {
        MediaOutlet outlet = MediaTestKit.Outlet();
        var data = new MediaSaveState
        {
            WorldSeed = MediaTestKit.WorldSeed,
            Outlets = { MediaOutletSaveData.FromOutlet(outlet) },
            Feed = new MediaFeedSaveData
            {
                Subscriptions =
                {
                    new MediaSubscriptionSaveData { OutletId = outlet.Id, Enabled = true, Priority = 99 },
                },
            },
        };
        MediaSaveState clamped = data.Clamped();
        Assert.Single(clamped.Feed.Subscriptions);
        Assert.Equal(3, clamped.Feed.Subscriptions[0].Priority);
    }

    [Fact]
    public void Clamped_DropsReadIdsForMissingArticles()
    {
        MediaOutlet outlet = MediaTestKit.Outlet();
        var data = new MediaSaveState
        {
            WorldSeed = MediaTestKit.WorldSeed,
            Outlets = { MediaOutletSaveData.FromOutlet(outlet) },
            Feed = new MediaFeedSaveData { ReadArticleIds = { 999UL } },
        };
        MediaSaveState clamped = data.Clamped();
        Assert.Empty(clamped.Feed.ReadArticleIds);
    }

    [Fact]
    public void FromJson_WrongSchemaThrows()
    {
        string json = "{\"SchemaVersion\":99,\"WorldSeed\":1,\"Outlets\":[],\"Feed\":{\"Articles\":[],\"Subscriptions\":[],\"ReadArticleIds\":[]}}";
        Assert.Throws<InvalidDataException>(() => MediaState.FromJson(json));
    }

    [Fact]
    public void TryLoad_WrongWorldSeedReturnsCorrupt()
    {
        var state = new MediaState(MediaTestKit.WorldSeed);
        string json = MediaState.ToJson(state);
        MediaStateLoadStatus status = MediaState.TryLoad(json, MediaTestKit.WorldSeed + 1UL, out MediaState loaded);
        Assert.Equal(MediaStateLoadStatus.Corrupt, status);
        Assert.Equal(MediaTestKit.WorldSeed + 1UL, loaded.WorldSeed);
        Assert.Empty(loaded.Outlets);
    }

    }