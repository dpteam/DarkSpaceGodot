using System;
using DarkSpace.Core.Factions;
using DarkSpace.Core.Media;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Розыскные бюллетени: координаты, награда, миссия и публикация в ленту.
/// </summary>
public sealed class MediaWantedTests
{
    [Fact]
    public void Create_BuildsCoordinatesRewardAndMission()
    {
        MediaWantedBulletin bulletin = MediaWantedBuilder.Create(
            MediaTestKit.WorldSeed,
            "Капитан Тень",
            "контрабанда оружия",
            MediaTestKit.Target,
            12_000L,
            FactionId.VoidSyndicate,
            MediaTestKit.Observer,
            dangerLevel: 4);
        bulletin.Validate();

        Assert.NotEqual(0UL, bulletin.NoticeId);
        Assert.NotEqual(0UL, bulletin.MissionId);
        Assert.Equal(FactionId.VoidSyndicate, bulletin.IssuerFaction);
        Assert.Equal("Синдикат Пустоты", bulletin.IssuerName);
        Assert.Contains(MediaTestKit.Target.CanonicalId, bulletin.CoordinatesFull, StringComparison.Ordinal);
        Assert.Contains("KX-7", bulletin.CoordinatesShort, StringComparison.Ordinal);
        Assert.InRange(bulletin.RewardCredits, MediaWantedBuilder.MinRewardCredits, MediaWantedBuilder.MaxRewardCredits);
        Assert.True(bulletin.ExpireSecond > bulletin.IssuedSecond);
        Assert.InRange(bulletin.Importance, 0, 1000);
    }

    [Fact]
    public void ToSignal_ProducesPlayerWantedEvent()
    {
        MediaWantedBulletin bulletin = MediaWantedBuilder.Create(
            MediaTestKit.WorldSeed,
            "Беглец",
            "подделка допуска",
            MediaTestKit.Target,
            5_000L,
            FactionId.EmpireOfDawn,
            MediaTestKit.Observer);
        MediaEventSignal signal = bulletin.ToSignal();

        Assert.Equal(MediaEventKind.PlayerWanted, signal.Kind);
        Assert.Equal(bulletin.NoticeId, signal.EventId);
        Assert.Equal(MediaTopic.Crime, signal.Topic);
        Assert.Equal(FactionId.EmpireOfDawn, signal.ActorFaction);
        Assert.Equal(MediaTestKit.Target, signal.Address);
        Assert.Contains("Награда:", signal.Detail, StringComparison.Ordinal);
        Assert.Contains(bulletin.RewardCredits.ToString(System.Globalization.CultureInfo.InvariantCulture), signal.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public void Create_IsDeterministicAndSeedSensitive()
    {
        MediaWantedBulletin first = MediaWantedBuilder.Create(
            MediaTestKit.WorldSeed, "Цель", "пиратство", MediaTestKit.Target, 1_000L, FactionId.RustRaiders);
        MediaWantedBulletin second = MediaWantedBuilder.Create(
            MediaTestKit.WorldSeed, "Цель", "пиратство", MediaTestKit.Target, 1_000L, FactionId.RustRaiders);
        MediaWantedBulletin other = MediaWantedBuilder.Create(
            MediaTestKit.WorldSeed + 1UL, "Цель", "пиратство", MediaTestKit.Target, 1_000L, FactionId.RustRaiders);

        Assert.Equal(first.NoticeId, second.NoticeId);
        Assert.Equal(first.RewardCredits, second.RewardCredits);
        Assert.Equal(first.MissionId, second.MissionId);
        Assert.NotEqual(first.NoticeId, other.NoticeId);
    }

    [Fact]
    public void ExplicitReward_IsClampedAndValidated()
    {
        MediaWantedBulletin low = MediaWantedBuilder.Create(
            MediaTestKit.WorldSeed,
            "Цель",
            "долг",
            MediaTestKit.Target,
            1_000L,
            FactionId.FreeTradersGuild,
            rewardCredits: 1L,
            durationSeconds: 60L);
        Assert.Equal(MediaWantedBuilder.MinRewardCredits, low.RewardCredits);
        Assert.True(low.ExpireSecond - low.IssuedSecond >= MediaCorrectionGenerator.MinFollowUpSeconds);

        MediaWantedBulletin high = MediaWantedBuilder.Create(
            MediaTestKit.WorldSeed,
            "Цель",
            "долг",
            MediaTestKit.Target,
            1_000L,
            FactionId.FreeTradersGuild,
            rewardCredits: long.MaxValue);
        Assert.Equal(MediaWantedBuilder.MaxRewardCredits, high.RewardCredits);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            (low with { RewardCredits = 1L }).Validate());
        Assert.Throws<ArgumentException>(() => (low with { ActorName = " " }).Validate());
    }

    [Fact]
    public void PublishWanted_AddsCrimeNews()
    {
        MediaOutlet outlet = MediaTestKit.Outlet(MediaOutletKind.NewsAgency, index: 0, minimumImportance: 0);
        var state = new MediaState(MediaTestKit.WorldSeed, 20_000L);
        state.GenerateOutlets(MediaTestKit.OwnerSeed, MediaOutletCatalog.Count, FactionId.VoidSyndicate);
        MediaWantedBulletin bulletin = MediaWantedBuilder.Create(
            MediaTestKit.WorldSeed,
            "Капитан Тень",
            "контрабанда",
            MediaTestKit.Target,
            20_500L,
            FactionId.VoidSyndicate,
            MediaTestKit.Observer);
        MediaEdition edition = state.PublishWanted(bulletin, null, MediaTestKit.Observer);
        Assert.NotEmpty(edition.Articles);
        Assert.Contains(edition.Articles, article => article.OutletId != 0UL);
        _ = outlet;

        MediaArticle[] articles = state.Feed.CaptureArticles();
        Assert.Contains(articles, article => article.EventId == bulletin.NoticeId);
        Assert.Contains(articles, article => article.EventKind == MediaEventKind.PlayerWanted);
    }

    [Fact]
    public void EstimateReward_IsBoundedAndStable()
    {
        long first = MediaWantedBuilder.EstimateReward(MediaTestKit.WorldSeed, 42UL, 5);
        long second = MediaWantedBuilder.EstimateReward(MediaTestKit.WorldSeed, 42UL, 5);
        Assert.Equal(first, second);
        Assert.InRange(first, MediaWantedBuilder.MinRewardCredits, MediaWantedBuilder.MaxRewardCredits);
        Assert.True(MediaWantedBuilder.EstimateReward(MediaTestKit.WorldSeed, 42UL, 5)
            > MediaWantedBuilder.EstimateReward(MediaTestKit.WorldSeed, 42UL, 0));
    }
}