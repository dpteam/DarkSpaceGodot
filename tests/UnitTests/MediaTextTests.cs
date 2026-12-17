using System;
using DarkSpace.Core.Media;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Текстовые представления СМИ: подписи, HUD, терминал и «газета».</summary>
public sealed class MediaTextTests
{
    [Fact]
    public void Labels_AreNonEmptyForAllEnumValues()
    {
        foreach (MediaOutletKind kind in Enum.GetValues(typeof(MediaOutletKind)))
        {
            Assert.False(string.IsNullOrWhiteSpace(MediaText.OutletKindLabel(kind)));
        }

        foreach (MediaBias bias in Enum.GetValues(typeof(MediaBias)))
        {
            Assert.False(string.IsNullOrWhiteSpace(MediaText.BiasLabel(bias)));
        }

        foreach (MediaTone tone in Enum.GetValues(typeof(MediaTone)))
        {
            Assert.False(string.IsNullOrWhiteSpace(MediaText.ToneLabel(tone)));
        }

        foreach (MediaTopic topic in Enum.GetValues(typeof(MediaTopic)))
        {
            Assert.False(string.IsNullOrWhiteSpace(MediaText.TopicLabel(topic)));
        }

        foreach (MediaVerification verification in Enum.GetValues(typeof(MediaVerification)))
        {
            Assert.False(string.IsNullOrWhiteSpace(MediaText.VerificationLabel(verification)));
        }

        foreach (MediaEventKind eventKind in Enum.GetValues(typeof(MediaEventKind)))
        {
            Assert.False(string.IsNullOrWhiteSpace(MediaText.EventKindLabel(eventKind)));
        }
    }

    [Fact]
    public void ArticleTerminalText_ContainsFullContent()
    {
        MediaArticle article = MediaTestKit.Article(MediaTestKit.Outlet());
        string text = MediaText.ArticleTerminalText(article);
        Assert.Contains(article.Title, text, StringComparison.Ordinal);
        Assert.Contains(article.Lead, text, StringComparison.Ordinal);
        Assert.Contains(article.CoordinatesFull, text, StringComparison.Ordinal);
        Assert.Contains(article.SourceLine, text, StringComparison.Ordinal);
        Assert.Contains("Статус:", text, StringComparison.Ordinal);
    }

    [Fact]
    public void FrequencyAndFreshnessLabels_UseBoundaries()
    {
        Assert.Equal("каждые 10 мин", MediaText.FrequencyLabel(600L));
        Assert.Equal("каждые 1 ч", MediaText.FrequencyLabel(3_600L));
        Assert.Equal("каждые 1 сут", MediaText.FrequencyLabel(86_400L));
        Assert.Equal("свежая", MediaText.FreshnessLabel(0.9));
        Assert.Equal("остывает", MediaText.FreshnessLabel(0.5));
        Assert.Equal("старая", MediaText.FreshnessLabel(0.1));
        Assert.Equal("устарело", MediaText.FreshnessLabel(0.0));
    }

    [Fact]
    public void OutletLine_ContainsOwnerTrustAndCadence()
    {
        MediaOutlet outlet = MediaTestKit.Outlet(MediaOutletKind.ScienceJournal);
        string line = MediaText.OutletLine(outlet);
        Assert.Contains(outlet.Name, line, StringComparison.Ordinal);
        Assert.Contains(outlet.OwnerName, line, StringComparison.Ordinal);
        Assert.Contains("доверие", line, StringComparison.Ordinal);
        Assert.Contains("каждые", line, StringComparison.Ordinal);
    }
}