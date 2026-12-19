using System;
using DarkSpace.Core.Factions;
using DarkSpace.Core.Media;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Репутация изданий по ленте и политика доступа: подписка, допуск и свободное чтение.
/// </summary>
public sealed class MediaReputationTests
{
    [Fact]
    public void EmptyFeed_FallsBackToOutletTrust()
    {
        MediaOutlet outlet = MediaTestKit.Outlet(MediaOutletKind.NewsAgency, index: 0);
        MediaOutletStanding standing = MediaReputation.Compute(outlet, Array.Empty<MediaArticle>());
        Assert.Equal(0, standing.Articles);
        Assert.Equal(outlet.Trust / 100.0, standing.Accuracy01, 6);
        Assert.False(string.IsNullOrWhiteSpace(standing.Label));
        Assert.Equal(standing.AccuracyPercent, (int)Math.Round(standing.Accuracy01 * 100.0, MidpointRounding.AwayFromZero));
    }

    [Fact]
    public void ConfirmedOutlets_RankHigherThanRumorOutlets()
    {
        MediaOutlet outlet = MediaTestKit.Outlet(MediaOutletKind.NewsAgency, index: 1);
        MediaArticle confirmed = MediaTestKit.Article(outlet, MediaEventKind.War, 10UL, 700);
        MediaArticle rumor = MediaReaderTestKit.WithVerification(
            MediaTestKit.Article(outlet, MediaEventKind.War, 11UL, 700),
            MediaVerification.Rumor);
        MediaArticle retracted = MediaReaderTestKit.WithVerification(
            MediaTestKit.Article(outlet, MediaEventKind.War, 12UL, 700),
            MediaVerification.Retracted);

        MediaOutletStanding good = MediaReputation.Compute(outlet, new[] { confirmed });
        MediaOutletStanding mixed = MediaReputation.Compute(outlet, new[] { confirmed, rumor, retracted });
        Assert.Equal(1, good.Confirmed);
        Assert.Equal(1, mixed.Rumors);
        Assert.Equal(1, mixed.Retracted);
        Assert.True(good.Accuracy01 > mixed.Accuracy01);
        Assert.Contains("Надёжность", MediaReputation.Line(mixed), StringComparison.Ordinal);
    }

    [Fact]
    public void ComputeAll_ReturnsOneStandingPerOutlet()
    {
        MediaState state = MediaReaderTestKit.Scene(out _, out _, out _, out _, out _);
        MediaOutletStanding[] standings = MediaReputation.ComputeAll(state);
        Assert.Equal(state.Outlets.Count, standings.Length);
        for (int i = 0; i < standings.Length; i++)
        {
            Assert.Equal(state.Outlets[i].Id, standings[i].OutletId);
        }
    }

    [Fact]
    public void TierLabels_CoverWholeRange()
    {
        Assert.Equal("надёжное", MediaReputation.TierLabel(0.95));
        Assert.Equal("уверенное", MediaReputation.TierLabel(0.7));
        Assert.Equal("смешанное", MediaReputation.TierLabel(0.5));
        Assert.Equal("сомнительное", MediaReputation.TierLabel(0.3));
        Assert.Equal("жёлтое", MediaReputation.TierLabel(0.1));
        Assert.Equal("жёлтое", MediaReputation.TierLabel(double.NaN));
    }

    [Fact]
    public void AccessPolicy_CoversFreePaidAndCredential()
    {
        MediaAccess local = MediaAccessPolicy.Evaluate(
            MediaTestKit.Outlet(MediaOutletKind.LocalBulletin, index: 2),
            subscribed: false);
        Assert.Equal(MediaAccessKind.Open, local.Kind);

        MediaAccess science = MediaAccessPolicy.Evaluate(
            MediaTestKit.Outlet(MediaOutletKind.ScienceJournal, index: 3),
            subscribed: false);
        Assert.Equal(MediaAccessKind.Subscription, science.Kind);
        Assert.InRange(science.PriceCredits, 60L, 5_000L);

        MediaOutlet broker = MediaTestKit.Outlet(MediaOutletKind.DataBroker, index: 4) with { Bias = MediaBias.Propaganda };
        broker.Validate();
        MediaAccess credential = MediaAccessPolicy.Evaluate(broker, subscribed: false);
        Assert.Equal(MediaAccessKind.Credential, credential.Kind);
        Assert.Equal(MediaAccessPolicy.CredentialStanding, credential.RequiredStanding);

        MediaAccess byStanding = MediaAccessPolicy.Evaluate(broker, subscribed: false, playerStanding: 500);
        Assert.Equal(MediaAccessKind.Open, byStanding.Kind);
        Assert.Equal("по допуску", byStanding.Label);

        MediaAccess bySubscription = MediaAccessPolicy.Evaluate(broker, subscribed: true);
        Assert.Equal(MediaAccessKind.Open, bySubscription.Kind);
        Assert.Equal("по подписке", bySubscription.Label);
    }

    [Fact]
    public void PriceOf_IsDeterministicAndBounded()
    {
        MediaOutlet outlet = MediaTestKit.Outlet(MediaOutletKind.DataBroker, index: 5);
        long first = MediaAccessPolicy.PriceOf(outlet);
        long second = MediaAccessPolicy.PriceOf(outlet);
        Assert.Equal(first, second);
        Assert.InRange(first, 60L, 5_000L);
    }
}