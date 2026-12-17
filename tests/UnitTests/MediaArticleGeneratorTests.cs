using System;
using System.Collections.Generic;
using DarkSpace.Core.CosmicEvents;
using DarkSpace.Core.Media;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Генерация статей: детерминизм, версии изданий, координаты, достоверность и задержки.</summary>
public sealed class MediaArticleGeneratorTests
{
    [Fact]
    public void Generate_IsDeterministic()
    {
        MediaOutlet outlet = MediaTestKit.Outlet(MediaOutletKind.NewsAgency);
        MediaEventSignal signal = MediaTestKit.Signal();
        MediaArticle first = MediaTestKit.ArticleGenerator.Generate(outlet, signal, MediaTestKit.Observer);
        MediaArticle second = MediaTestKit.ArticleGenerator.Generate(outlet, signal, MediaTestKit.Observer);
        Assert.Equal(first.Id, second.Id);
        Assert.Equal(first.Title, second.Title);
        Assert.Equal(first.Lead, second.Lead);
        Assert.Equal(first.Paragraphs, second.Paragraphs);
        Assert.Equal(first.Verification, second.Verification);
        Assert.Equal(first.PublishedSecond, second.PublishedSecond);
    }

    [Fact]
    public void Generate_ProducesTwoToFiveParagraphs()
    {
        for (int i = 0; i < 24; i++)
        {
            MediaArticle article = MediaTestKit.Article(
                MediaTestKit.Outlet((MediaOutletKind)(i % MediaOutletCatalog.Count)),
                MediaEventKind.Supernova,
                (ulong)(i + 1));
            Assert.InRange(article.Paragraphs.Count, MediaArticle.MinParagraphs, MediaArticle.MaxParagraphs);
            Assert.All(article.Paragraphs, paragraph => Assert.False(string.IsNullOrWhiteSpace(paragraph)));
        }
    }

    [Fact]
    public void Generate_CoordinatesContainAllLevelsDistanceDirectionAndDate()
    {
        MediaArticle article = MediaTestKit.Article(MediaTestKit.Outlet(), MediaEventKind.Supernova);
        Assert.Contains("Вселенная", article.CoordinatesFull, StringComparison.Ordinal);
        Assert.Contains("Скопление 0", article.CoordinatesFull, StringComparison.Ordinal);
        Assert.Contains("Группа 0", article.CoordinatesFull, StringComparison.Ordinal);
        Assert.Contains("Галактика 1", article.CoordinatesFull, StringComparison.Ordinal);
        Assert.Contains("Сектор 2", article.CoordinatesFull, StringComparison.Ordinal);
        Assert.Contains("Система KX-7", article.CoordinatesFull, StringComparison.Ordinal);
        Assert.Contains("Тело KX-7 III", article.CoordinatesFull, StringComparison.Ordinal);
        Assert.Contains("u/c0/g0/x1/sec2/s7/b3", article.CoordinatesFull, StringComparison.Ordinal);
        Assert.Contains("дистанция", article.CoordinatesFull, StringComparison.Ordinal);
        Assert.Contains("направление", article.CoordinatesFull, StringComparison.Ordinal);
        Assert.Contains("дата", article.CoordinatesFull, StringComparison.Ordinal);
    }

    [Fact]
    public void Generate_LeadContainsFullCoordinatesAndGameDate()
    {
        MediaArticle article = MediaTestKit.Article(MediaTestKit.Outlet(), MediaEventKind.Supernova);
        Assert.Contains(article.CoordinatesFull, article.Lead, StringComparison.Ordinal);
        Assert.Contains(MediaAddressFormatter.FormatDate(article.EventSecond), article.Lead, StringComparison.Ordinal);
        Assert.False(string.IsNullOrWhiteSpace(article.CoordinatesShort));
        Assert.Contains("Галактика", article.CoordinatesShort, StringComparison.Ordinal);
    }

    [Fact]
    public void Generate_StylesProduceDifferentVersions()
    {
        MediaEventSignal signal = MediaTestKit.Signal(MediaEventKind.Supernova);
        MediaArticle tabloid = MediaTestKit.ArticleGenerator.Generate(MediaTestKit.Outlet(MediaOutletKind.Tabloid), signal, MediaTestKit.Observer);
        MediaArticle science = MediaTestKit.ArticleGenerator.Generate(MediaTestKit.Outlet(MediaOutletKind.ScienceJournal), signal, MediaTestKit.Observer);
        MediaArticle religious = MediaTestKit.ArticleGenerator.Generate(MediaTestKit.Outlet(MediaOutletKind.ReligiousChannel), signal, MediaTestKit.Observer);
        Assert.NotEqual(tabloid.Title, science.Title);
        Assert.NotEqual(tabloid.Title, religious.Title);
        Assert.NotEqual(science.Title, religious.Title);
        Assert.Equal(MediaBias.Sensational, tabloid.Bias);
        Assert.Equal(MediaTone.Academic, science.Tone);
        Assert.Equal(MediaTone.Religious, religious.Tone);
    }

    [Fact]
    public void Generate_SensationalOutletPublishesRumorOrUnconfirmed()
    {
        MediaArticle article = MediaTestKit.Article(MediaTestKit.Outlet(MediaOutletKind.Tabloid), MediaEventKind.Supernova);
        Assert.True(article.IsRumor || article.Verification == MediaVerification.Unconfirmed);
    }

    [Fact]
    public void Generate_OppositionDisputesOrRetractsPoliticalEvent()
    {
        MediaEventSignal signal = MediaTestKit.Signal(
            MediaEventKind.RulerChange,
            eventId: 77,
            importance: 700,
            subject: "Смена правителя");
        MediaArticle article = MediaTestKit.ArticleGenerator.Generate(
            MediaTestKit.Outlet(MediaOutletKind.OppositionLeaflet),
            signal,
            MediaTestKit.Observer);
        Assert.True(article.Verification is MediaVerification.Disputed or MediaVerification.Retracted);
        Assert.Equal(article.Verification == MediaVerification.Retracted, article.IsRetraction);
    }

    [Fact]
    public void Generate_StateAndScienceConfirmClearEvents()
    {
        MediaEventSignal signal = MediaTestKit.Signal(MediaEventKind.Supernova, importance: 700);
        MediaArticle state = MediaTestKit.ArticleGenerator.Generate(
            MediaTestKit.Outlet(MediaOutletKind.StateBroadcaster),
            signal,
            MediaTestKit.Observer);
        MediaArticle science = MediaTestKit.ArticleGenerator.Generate(
            MediaTestKit.Outlet(MediaOutletKind.ScienceJournal),
            signal,
            MediaTestKit.Observer);
        Assert.Equal(MediaVerification.Confirmed, state.Verification);
        Assert.Equal(MediaVerification.Confirmed, science.Verification);
    }

    [Fact]
    public void Generate_PublishedTimeMatchesDelayAndEvent()
    {
        for (int i = 0; i < 12; i++)
        {
            MediaArticle article = MediaTestKit.Article(
                MediaTestKit.Outlet((MediaOutletKind)(i % MediaOutletCatalog.Count)),
                MediaEventKind.Supernova,
                (ulong)(i + 10));
            Assert.Equal(article.EventSecond + article.DelaySeconds, article.PublishedSecond);
            Assert.True(article.ExpireSecond >= article.PublishedSecond);
            Assert.InRange(article.DelaySeconds, 0L, MediaArticleGenerator.MaxDelaySeconds);
        }
    }

    [Fact]
    public void ComputeDelay_LocalOutletIsFasterThanGalacticAgency()
    {
        MediaEventSignal signal = MediaTestKit.Signal(MediaEventKind.Supernova);
        long local = MediaTestKit.ArticleGenerator.ComputeDelaySeconds(
            MediaTestKit.Outlet(MediaOutletKind.LocalBulletin),
            signal);
        long galactic = MediaTestKit.ArticleGenerator.ComputeDelaySeconds(
            MediaTestKit.Outlet(MediaOutletKind.NewsAgency),
            signal);
        Assert.True(local < galactic, $"Локальная задержка {local} должна быть меньше галактической {galactic}.");
    }

    [Fact]
    public void Freshness_DecreasesFromOneToZero()
    {
        MediaArticle article = MediaTestKit.Article(MediaTestKit.Outlet());
        long published = article.PublishedSecond;
        long expire = article.ExpireSecond;
        Assert.Equal(1.0, article.Freshness01(published), 6);
        Assert.Equal(0.0, article.Freshness01(expire), 6);
        long middle = published + ((expire - published) / 2L);
        double freshness = article.Freshness01(middle);
        Assert.InRange(freshness, 0.0, 1.0);
        Assert.True(freshness > 0.0 && freshness < 1.0);
        Assert.True(article.IsFreshAt(published));
        Assert.False(article.IsFreshAt(expire));
    }

    [Fact]
    public void GenerateEdition_IsDeterministicAndSilencesHighThresholdOutlet()
    {
        MediaOutlet tabloid = MediaTestKit.Outlet(MediaOutletKind.Tabloid, index: 1);
        MediaOutlet opposition = MediaTestKit.Outlet(MediaOutletKind.OppositionLeaflet, index: 2);
        MediaOutlet silent = MediaTestKit.Outlet(MediaOutletKind.StateBroadcaster, index: 3, minimumImportance: 1000);
        var outlets = new[] { tabloid, opposition, silent };
        MediaEventSignal signal = MediaTestKit.Signal(MediaEventKind.War, eventId: 91, importance: 600, subject: "Война в секторе");
        MediaEdition first = MediaTestKit.ArticleGenerator.GenerateEdition(outlets, signal, MediaTestKit.Observer);
        MediaEdition second = MediaTestKit.ArticleGenerator.GenerateEdition(outlets, signal, MediaTestKit.Observer);
        Assert.Equal(outlets.Length, first.Articles.Count + first.SilentOutlets.Count);
        Assert.Contains(first.SilentOutlets, outlet => outlet.Id == silent.Id);
        Assert.Equal(first.Articles.Count, second.Articles.Count);
        for (int i = 0; i < first.Articles.Count; i++)
        {
            Assert.Equal(first.Articles[i].Id, second.Articles[i].Id);
            Assert.Equal(first.Articles[i].Title, second.Articles[i].Title);
            Assert.Equal(first.Articles[i].Paragraphs, second.Articles[i].Paragraphs);
            Assert.Equal(first.Articles[i].Verification, second.Articles[i].Verification);
        }
    }

    [Fact]
    public void Generate_TwoOutletsGiveDifferentVersionsOfOneEvent()
    {
        MediaEventSignal signal = MediaTestKit.Signal(MediaEventKind.Revolt, eventId: 123, importance: 650, subject: "Бунт на станции");
        MediaArticle tabloid = MediaTestKit.ArticleGenerator.Generate(MediaTestKit.Outlet(MediaOutletKind.Tabloid), signal, MediaTestKit.Observer);
        MediaArticle opposition = MediaTestKit.ArticleGenerator.Generate(
            MediaTestKit.Outlet(MediaOutletKind.OppositionLeaflet),
            signal,
            MediaTestKit.Observer);
        Assert.NotEqual(tabloid.Title, opposition.Title);
        Assert.NotEqual(tabloid.Lead, opposition.Lead);
        Assert.NotEqual(tabloid.Verification, opposition.Verification);
    }

    [Fact]
    public void FromCosmic_MapsKindAndImportance()
    {
        CosmicEventInstance instance = CosmicEventTestKit.Event("supernova");
        MediaEventSignal signal = MediaEventSignal.FromCosmic(instance);
        Assert.Equal(MediaEventKind.Supernova, signal.Kind);
        Assert.Equal(instance.Address, signal.Address);
        Assert.InRange(signal.Importance, 1, 1000);
        Assert.Equal(instance.DangerLevel, signal.DangerLevel);
    }

    [Fact]
    public void CustomKinds_ProduceValidArticles()
    {
        MediaOutlet outlet = MediaTestKit.Outlet(MediaOutletKind.NewsAgency);
        MediaEventKind[] kinds =
        {
            MediaEventKind.War,
            MediaEventKind.Contract,
            MediaEventKind.PlayerWanted,
            MediaEventKind.RulerChange,
            MediaEventKind.Riot,
            MediaEventKind.Disaster,
            MediaEventKind.Discovery,
        };
        for (int i = 0; i < kinds.Length; i++)
        {
            MediaEventSignal signal = MediaEventSignal.Create(
                kinds[i],
                "Событие " + i,
                MediaTestKit.Target,
                1_000L,
                (ulong)(i + 1),
                500,
                2,
                "Подробности.");
            MediaArticle article = MediaTestKit.ArticleGenerator.Generate(outlet, signal, MediaTestKit.Observer);
            Assert.InRange(article.Paragraphs.Count, 2, 5);
            Assert.Equal(kinds[i], article.EventKind);
            Assert.False(string.IsNullOrWhiteSpace(article.Quote));
            Assert.False(string.IsNullOrWhiteSpace(article.Opinion));
        }
    }

    [Fact]
    public void Generate_AllEventKindsAreSupported()
    {
        MediaOutlet outlet = MediaTestKit.Outlet(MediaOutletKind.FrontierChronicle);
        foreach (MediaEventKind kind in Enum.GetValues(typeof(MediaEventKind)))
        {
            MediaEventSignal signal = MediaEventSignal.Create(
                kind,
                "Событие",
                MediaTestKit.Target,
                1_000L,
                (ulong)((int)kind + 1),
                450,
                2);
            MediaArticle article = MediaTestKit.ArticleGenerator.Generate(outlet, signal, MediaTestKit.Observer);
            Assert.Equal(kind, article.EventKind);
            Assert.InRange(article.Paragraphs.Count, 2, 5);
        }
    }

    [Fact]
    public void Generate_EmptySubjectThrows()
    {
        MediaEventSignal signal = new()
        {
            EventId = 1UL,
            Kind = MediaEventKind.Generic,
            Subject = string.Empty,
            Address = MediaTestKit.Target,
            EventSecond = 1_000L,
            Importance = 500,
            DangerLevel = 1,
        };
        Assert.Throws<ArgumentException>(() =>
            MediaTestKit.ArticleGenerator.Generate(MediaTestKit.Outlet(), signal));
    }

    }