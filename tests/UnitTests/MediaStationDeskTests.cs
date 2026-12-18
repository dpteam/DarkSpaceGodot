using System;
using System.Collections.Generic;
using DarkSpace.Core.ALife;
using DarkSpace.Core.Factions;
using DarkSpace.Core.Media;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Живой стол СМИ станции: издания из сида, публикация новостей табло A-Life, идемпотентность,
/// монотонные часы и детерминизм.
/// </summary>
public sealed class MediaStationDeskTests
{
    private const ulong WorldSeed = 0x0AED1AUL;
    private const int SystemIndex = 7;
    private const string SystemName = "KX-7";
    private const string StationName = "ТИХАЯ ПРИСТАНЬ";

    [Fact]
    public void Desk_GeneratesOutletsFromWorldSeed()
    {
        MediaStationDesk desk = NewDesk();
        Assert.Equal(MediaStationDesk.OutletCount, desk.State.Outlets.Count);
        Assert.Equal(WorldSeed, desk.State.WorldSeed);
        Assert.Equal(SystemIndex, desk.Observer.SystemIndex);
        Assert.Equal(SystemName, desk.Observer.SystemName);
    }

    [Fact]
    public void PublishNews_FillsLiveFeedAndMovesClockForward()
    {
        MediaStationDesk desk = NewDesk(startSecond: 12_000L);
        bool published = desk.PublishNews(News());

        Assert.True(published);
        Assert.True(desk.PublishedArticles > 0, "Хотя бы одно издание должно опубликовать новость станции.");
        Assert.True(desk.State.Feed.CaptureArticles().Length > 0);
        Assert.True(desk.State.ClockSecond >= 12_000L);
        Assert.NotEmpty(desk.CaptureHeadlines());
    }

    [Fact]
    public void PublishNews_IsIdempotentForTheSameNews()
    {
        MediaStationDesk desk = NewDesk();
        LivingStationNews news = News();
        desk.PublishNews(news);
        int articles = desk.PublishedArticles;
        int editions = desk.PublishedEditions;

        Assert.False(desk.PublishNews(news));
        Assert.False(desk.PublishNews(news.Code, news.Category, news.Text, news.CreatedSecond, news.ImportancePermille));
        Assert.Equal(articles, desk.PublishedArticles);
        Assert.Equal(editions, desk.PublishedEditions);

        int batch = desk.PublishNews(new[] { news });
        Assert.Equal(0, batch);
    }

    [Fact]
    public void PublishNews_BatchCountsOnlyFirstTimeNews()
    {
        MediaStationDesk desk = NewDesk();
        var batch = new List<LivingStationNews>
        {
            News(),
            News(code: "shortage", category: NewsCategory.Shortage, text: "Дефицит фильтров в доках", second: 7_400L),
            News(code: "festival", category: NewsCategory.Culture, text: "Праздник Архитектора на нижней палубе", second: 7_500L),
        };

        Assert.Equal(3, desk.PublishNews(batch));
        Assert.Equal(0, desk.PublishNews(batch));
        Assert.Equal(3, desk.PublishedEditions);
    }

    [Fact]
    public void Desk_IsDeterministicForTheSameInputs()
    {
        MediaStationDesk first = NewDesk();
        MediaStationDesk second = NewDesk();
        var news = new List<LivingStationNews>
        {
            News(),
            News(code: "prihod", category: NewsCategory.Economy, text: "Караван с продовольствием ошвартован", second: 7_600L),
        };
        first.PublishNews(news);
        second.PublishNews(news);

        MediaArticle[] firstArticles = first.State.Feed.CaptureArticles();
        MediaArticle[] secondArticles = second.State.Feed.CaptureArticles();
        Assert.Equal(firstArticles.Length, secondArticles.Length);
        for (int i = 0; i < firstArticles.Length; i++)
        {
            Assert.Equal(firstArticles[i].Id, secondArticles[i].Id);
            Assert.Equal(firstArticles[i].Title, secondArticles[i].Title);
            Assert.Equal(firstArticles[i].PublishedSecond, secondArticles[i].PublishedSecond);
        }

        Assert.Equal(first.State.ClockSecond, second.State.ClockSecond);
        Assert.Equal(first.CaptureHeadlines(), second.CaptureHeadlines());
    }

    [Fact]
    public void AdvanceTo_IgnoresBackwardsTime()
    {
        MediaStationDesk desk = NewDesk(startSecond: 9_000L);
        desk.AdvanceTo(20_000L);
        Assert.Equal(20_000L, desk.State.ClockSecond);

        desk.AdvanceTo(1_000L);
        Assert.Equal(20_000L, desk.State.ClockSecond);
    }

    [Fact]
    public void CaptureHeadlines_LimitsLinesAndSkipsEmptyFeed()
    {
        MediaStationDesk empty = NewDesk();
        Assert.Empty(empty.CaptureHeadlines());

        empty.PublishNews(News());
        Assert.InRange(empty.CaptureHeadlines(MediaStationDesk.MaxHeadlineCount).Length, 1, MediaStationDesk.MaxHeadlineCount);
        Assert.InRange(empty.CaptureHeadlines(count: 1).Length, 1, 1);
    }

    private static MediaStationDesk NewDesk(long startSecond = 7_000L)
        => new(WorldSeed, 0, SystemIndex, SystemName, StationName, FactionId.VoidSyndicate, startSecond);

    private static LivingStationNews News(
        string code = "traffic",
        NewsCategory category = NewsCategory.Security,
        string text = "Патруль усилил досмотр в зале ожидания",
        long second = 7_200L)
        => new(code, category, text, ImportancePermille: 620, CreatedSecond: second);
}