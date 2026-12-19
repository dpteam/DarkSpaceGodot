using System;
using DarkSpace.Core.ALife;
using DarkSpace.Core.Factions;
using DarkSpace.Core.Media;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Стол СМИ станции: готовые события, розыск, сводка Галнета, метки карты и наводки.
/// </summary>
public sealed class MediaStationDeskExpansionTests
{
    private const ulong WorldSeed = 0x0AED1AUL;

    [Fact]
    public void PublishSignal_PublishesWantedAndIgnoresRepeats()
    {
        var desk = new MediaStationDesk(WorldSeed, 0, 7, "KX-7", "ТИХАЯ ПРИСТАНЬ", FactionId.VoidSyndicate, 7_000L);
        MediaWantedBulletin bulletin = MediaWantedBuilder.Create(
            WorldSeed,
            "Капитан Тень",
            "контрабанда",
            MediaTestKit.Target,
            7_200L,
            FactionId.VoidSyndicate,
            desk.Observer);
        Assert.True(desk.PublishSignal(bulletin.ToSignal()));
        int articles = desk.PublishedArticles;
        Assert.False(desk.PublishSignal(bulletin.ToSignal()));
        Assert.Equal(articles, desk.PublishedArticles);
        Assert.Contains(desk.State.Feed.CaptureArticles(), article => article.EventId == bulletin.NoticeId);
    }

    [Fact]
    public void PublishSignal_DerivesEventIdForZero()
    {
        var desk = new MediaStationDesk(WorldSeed, 0, 7, "KX-7", "ТИХАЯ ПРИСТАНЬ", FactionId.VoidSyndicate, 7_000L);
        MediaEventSignal signal = MediaEventSignal.Create(
            MediaEventKind.Discovery,
            "Находка у разлома",
            MediaTestKit.Target,
            7_300L,
            0UL,
            700,
            2,
            "Приборы фиксируют сигнал.");
        Assert.True(desk.PublishSignal(signal));
        Assert.False(desk.PublishSignal(signal));
    }

    [Fact]
    public void CaptureDigestAndIntegration_FollowStationNews()
    {
        var desk = new MediaStationDesk(WorldSeed, 0, 7, "KX-7", "ТИХАЯ ПРИСТАНЬ", FactionId.VoidSyndicate, 7_000L);
        var news = new LivingStationNews(
            "wanted",
            NewsCategory.Security,
            "Розыск подозреваемого у доков",
            ImportancePermille: 800,
            CreatedSecond: 7_400L);
        Assert.True(desk.PublishNews(news));

        MediaGalnetDigest digest = desk.CaptureDigest();
        Assert.Contains("ГАЛНЕТ", digest.HeaderLine, StringComparison.Ordinal);
        Assert.NotEmpty(digest.Sections);
        Assert.NotNull(digest.Lead);

        MediaMapMarker[] markers = desk.CaptureMapMarkers();
        Assert.NotEmpty(markers);
        Assert.All(markers, marker => Assert.False(string.IsNullOrWhiteSpace(marker.CoordinatesShort)));

        MediaMissionLead[] leads = desk.CaptureMissionLeads();
        Assert.NotEmpty(leads);
        Assert.Contains(leads, lead => lead.Kind == MediaMissionKind.Investigation);
    }
}