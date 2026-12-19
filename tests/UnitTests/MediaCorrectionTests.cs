using System;
using System.Collections.Generic;
using DarkSpace.Core.Factions;
using DarkSpace.Core.Media;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Уточнения, опровержения и подтверждения слухов: детерминизм, валидные статьи и лента.
/// </summary>
public sealed class MediaCorrectionTests
{
    [Fact]
    public void BuildRetraction_ProducesValidArticleAndFlags()
    {
        MediaOutlet outlet = MediaTestKit.Outlet(MediaOutletKind.NewsAgency, index: 0);
        MediaArticle original = MediaReaderTestKit.WithVerification(
            MediaTestKit.Article(outlet, MediaEventKind.PlayerWanted, 70UL, 650),
            MediaVerification.Rumor);
        var generator = new MediaCorrectionGenerator(MediaTestKit.WorldSeed);
        MediaCorrection correction = generator.Build(original, outlet, 50_000L, MediaCorrectionKind.RumorDebunked);
        MediaArticle article = generator.ToArticle(correction, original, outlet);

        article.Validate();
        Assert.Equal(original.EventId, article.EventId);
        Assert.Equal(original.Id, correction.OriginalArticleId);
        Assert.Equal(MediaVerification.Retracted, article.Verification);
        Assert.True(article.IsRetraction);
        Assert.False(article.IsRumor);
        Assert.True(article.PublishedSecond > original.PublishedSecond);
        Assert.InRange(article.Paragraphs.Count, MediaArticle.MinParagraphs, MediaArticle.MaxParagraphs);
        Assert.Contains("опровергнут", article.Title, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("слух", correction.ReasonLine, StringComparison.OrdinalIgnoreCase);
        Assert.False(string.IsNullOrWhiteSpace(article.CoordinatesFull));
    }

    [Fact]
    public void BuildCorrection_KeepsConfirmedStatus()
    {
        MediaOutlet outlet = MediaTestKit.Outlet(MediaOutletKind.ScienceJournal, index: 1);
        MediaArticle original = MediaTestKit.Article(outlet, MediaEventKind.Discovery, 71UL, 520);
        var generator = new MediaCorrectionGenerator(MediaTestKit.WorldSeed);
        MediaCorrection correction = generator.Build(original, outlet, 50_000L, MediaCorrectionKind.Correction);
        MediaArticle article = generator.ToArticle(correction, original, outlet);

        article.Validate();
        Assert.Equal(MediaVerification.Confirmed, article.Verification);
        Assert.False(article.IsRetraction);
        Assert.False(article.IsRumor);
        Assert.Contains("Уточнение", article.Title, StringComparison.Ordinal);
        Assert.Equal(original.Importance, article.Importance);
        Assert.Equal(original.DangerLevel, article.DangerLevel);
    }

    [Fact]
    public void TryGenerate_IsDeterministicForSameInputs()
    {
        MediaOutlet outlet = MediaTestKit.Outlet(MediaOutletKind.Tabloid, index: 2);
        MediaArticle original = MediaReaderTestKit.WithVerification(
            MediaTestKit.Article(outlet, MediaEventKind.War, 72UL, 800),
            MediaVerification.Rumor);
        var firstGenerator = new MediaCorrectionGenerator(MediaTestKit.WorldSeed);
        var secondGenerator = new MediaCorrectionGenerator(MediaTestKit.WorldSeed);
        MediaCorrection? first = firstGenerator.TryGenerate(original, outlet, 50_000L);
        MediaCorrection? second = secondGenerator.TryGenerate(original, outlet, 50_000L);
        Assert.Equal(first == null, second == null);
        if (first != null && second != null)
        {
            Assert.Equal(first.Seed, second.Seed);
            Assert.Equal(first.Title, second.Title);
            Assert.Equal(first.PublishedSecond, second.PublishedSecond);
        }
    }

    [Fact]
    public void TryGenerate_EventuallyProducesRumorCorrections()
    {
        MediaOutlet outlet = MediaTestKit.Outlet(MediaOutletKind.Tabloid, index: 3);
        var generator = new MediaCorrectionGenerator(MediaTestKit.WorldSeed);
        int produced = 0;
        for (int i = 0; i < 128; i++)
        {
            MediaArticle article = MediaReaderTestKit.WithVerification(
                MediaTestKit.Article(outlet, MediaEventKind.PlayerWanted, (ulong)(1000 + i), 600, 1_000L + i),
                MediaVerification.Rumor);
            if (generator.TryGenerate(article, outlet, 60_000L) != null)
            {
                produced++;
            }
        }

        Assert.True(produced > 0, "Хотя бы один слух должен получить уточнение.");
    }

    [Fact]
    public void PublishCorrection_AddsArticleToFeed()
    {
        MediaOutlet outlet = MediaTestKit.Outlet(MediaOutletKind.Tabloid, index: 4);
        var state = new MediaState(MediaTestKit.WorldSeed, 60_000L);
        state.AddOutlets(new[] { outlet });
        int added = 0;
        for (int i = 0; i < 64 && added == 0; i++)
        {
            MediaArticle article = MediaReaderTestKit.WithVerification(
                MediaTestKit.Article(outlet, MediaEventKind.Riot, (ulong)(2000 + i), 700, 1_000L + i),
                MediaVerification.Rumor);
            state.Feed.Add(article);
            if (state.PublishCorrection(article, outlet, 60_000L) != null)
            {
                added++;
            }
        }

        Assert.Equal(1, added);
        Assert.True(state.Feed.ArticleCount >= 2);
        MediaArticle[] articles = state.Feed.CaptureArticles();
        Assert.Contains(articles, article => article.IsRetraction);
    }

    [Fact]
    public void TryGenerateArticle_MatchesCorrection()
    {
        MediaOutlet outlet = MediaTestKit.Outlet(MediaOutletKind.OppositionLeaflet, index: 5);
        MediaArticle original = MediaReaderTestKit.WithVerification(
            MediaTestKit.Article(outlet, MediaEventKind.RulerChange, 73UL, 600),
            MediaVerification.Disputed);
        var generator = new MediaCorrectionGenerator(MediaTestKit.WorldSeed);
        MediaCorrection? correction = generator.TryGenerate(original, outlet, 70_000L);
        if (correction == null)
        {
            return;
        }

        MediaArticle? article = generator.TryGenerateArticle(original, outlet, 70_000L);
        Assert.NotNull(article);
        article!.Validate();
        Assert.Equal(correction.Seed, article.Id);
        Assert.Equal(correction.Verification, article.Verification);
    }

    [Fact]
    public void RetractedArticle_HasNoFurtherCorrection()
    {
        MediaOutlet outlet = MediaTestKit.Outlet(MediaOutletKind.NewsAgency, index: 6);
        MediaArticle original = MediaReaderTestKit.WithVerification(
            MediaTestKit.Article(outlet, MediaEventKind.Contract, 74UL, 500),
            MediaVerification.Retracted);
        var generator = new MediaCorrectionGenerator(MediaTestKit.WorldSeed);
        Assert.Null(generator.TryGenerate(original, outlet, 80_000L));
    }

    [Fact]
    public void CorrectionKinds_MapToExpectedVerification()
    {
        MediaOutlet outlet = MediaTestKit.Outlet(MediaOutletKind.NewsAgency, index: 7);
        MediaArticle original = MediaTestKit.Article(outlet, MediaEventKind.War, 75UL, 900);
        var generator = new MediaCorrectionGenerator(MediaTestKit.WorldSeed);
        var confirmed = new[]
        {
            MediaCorrectionKind.Correction,
            MediaCorrectionKind.RumorConfirmed,
        };
        for (int i = 0; i < confirmed.Length; i++)
        {
            MediaCorrection correction = generator.Build(original, outlet, 90_000L, confirmed[i]);
            Assert.Equal(MediaVerification.Confirmed, correction.Verification);
            Assert.False(correction.IsRetraction);
        }

        var retracted = new[]
        {
            MediaCorrectionKind.Retraction,
            MediaCorrectionKind.Denial,
            MediaCorrectionKind.RumorDebunked,
        };
        for (int i = 0; i < retracted.Length; i++)
        {
            MediaCorrection correction = generator.Build(original, outlet, 90_000L, retracted[i]);
            Assert.Equal(MediaVerification.Retracted, correction.Verification);
            Assert.True(correction.IsRetraction);
        }
    }
}