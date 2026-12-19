using System;
using DarkSpace.Core.Media;
using DarkSpace.Core.Media.Reader;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Переводчик инопланетных заголовков: словарь, начертание, уверенность и детерминизм.
/// </summary>
public sealed class MediaTranslationTests
{
    [Fact]
    public void Translate_KnownWordUsesLanguageLexicon()
    {
        MediaTranslationResult imperial = MediaReaderTranslation.Translate("Сверхновая", 42UL, MediaLanguage.Imperial);
        MediaTranslationResult choir = MediaReaderTranslation.Translate("Сверхновая", 42UL, MediaLanguage.AlienChoir);
        Assert.Equal("Supernova", imperial.AlienText);
        Assert.Equal("Oovah", choir.AlienText);
        Assert.NotEqual(imperial.AlienText, choir.AlienText);
        Assert.Single(imperial.Glossary);
        Assert.Equal("словарь", imperial.Glossary[0].Meaning);
    }

    [Fact]
    public void Translate_IsDeterministicAndPreservesPunctuation()
    {
        const string text = "Война в секторе KX-7: тишина в эфире!";
        MediaTranslationResult first = MediaReaderTranslation.Translate(text, 77UL, MediaLanguage.SyndicateCode);
        MediaTranslationResult second = MediaReaderTranslation.Translate(text, 77UL, MediaLanguage.SyndicateCode);
        Assert.Equal(first.AlienText, second.AlienText);
        Assert.Equal(first.Confidence01, second.Confidence01, 6);
        Assert.Contains("KX-7", first.AlienText, StringComparison.Ordinal);
        Assert.Contains(":", first.AlienText, StringComparison.Ordinal);
        Assert.Contains("!", first.AlienText, StringComparison.Ordinal);
        Assert.InRange(first.Glossary.Count, 1, MediaReaderTranslation.MaxGlossary);
    }

    [Fact]
    public void Translate_UnknownWordsAreTransliterated()
    {
        MediaTranslationResult result = MediaReaderTranslation.Translate("Ктулху", 5UL, MediaLanguage.ClanPidgin);
        Assert.False(string.IsNullOrWhiteSpace(result.AlienText));
        Assert.NotEqual("Ктулху", result.AlienText);
        Assert.Equal("транслитерация", result.Glossary[0].Meaning);
        Assert.Equal(0.0, result.Confidence01, 6);
    }

    [Fact]
    public void Translate_EmptyTextGivesEmptyResult()
    {
        MediaTranslationResult result = MediaReaderTranslation.Translate(null, 1UL, MediaLanguage.MachineBinary);
        Assert.Equal(string.Empty, result.SourceText);
        Assert.Equal(string.Empty, result.AlienText);
        Assert.Empty(result.Glossary);
        Assert.Equal(0.0, result.Confidence01);
        Assert.True(result.NeedsTranslator);
        Assert.Equal(MediaLanguageCatalog.TranslatorTierOf(MediaLanguage.MachineBinary), result.TranslatorTier);
        Assert.Equal(string.Empty, MediaReaderTranslation.TranslateText("  ", 1UL, MediaLanguage.Imperial));
    }

    [Fact]
    public void TranslationProfiles_CoverEveryLanguage()
    {
        foreach (MediaLanguage language in Enum.GetValues<MediaLanguage>())
        {
            MediaLanguageProfile profile = MediaLanguageCatalog.Find(language);
            profile.Validate();
            Assert.False(string.IsNullOrWhiteSpace(profile.ScriptName));
            Assert.False(string.IsNullOrWhiteSpace(profile.NativeName));
            Assert.InRange(profile.TranslatorTier, 1, 3);
            MediaTranslationResult result = MediaReaderTranslation.Translate("Свет", 9UL, language);
            Assert.False(string.IsNullOrWhiteSpace(result.SummaryLine));
            Assert.Equal(profile.ScriptName, result.ScriptName);
        }
    }

    [Fact]
    public void Glossary_IsCappedAndUnique()
    {
        string text = "война война сверхновая корабль станция система тишина эфир свет слух опровержение капитан звезда сектор флот цена";
        MediaTranslationResult result = MediaReaderTranslation.Translate(text, 3UL, MediaLanguage.TradePidgin);
        Assert.Equal(MediaReaderTranslation.MaxGlossary, result.Glossary.Count);
        var seen = new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < result.Glossary.Count; i++)
        {
            Assert.True(seen.Add(result.Glossary[i].Source));
        }
    }

    [Fact]
    public void Translation_IsDistinctFromRawAlienRendering()
    {
        const string text = "Сверхновая и война";
        string raw = MediaReaderAlienText.Render(text, 42UL, MediaLanguage.Imperial);
        string translated = MediaReaderTranslation.TranslateText(text, 42UL, MediaLanguage.Imperial);
        Assert.NotEqual(raw, translated);
        Assert.Contains("Supernova", translated, StringComparison.Ordinal);
    }
}