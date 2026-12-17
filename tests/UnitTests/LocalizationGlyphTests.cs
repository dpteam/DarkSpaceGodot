using System.Collections.Generic;
using System.Linq;
using System.Text;
using DarkSpace.Core.Localization;
using Xunit;

namespace DarkSpace.Tests.Unit;

public sealed class LocalizationGlyphTests
{
    [Fact]
    public void Alphabets_ContainRequiredCyrillicAndDiacritics()
    {
        string ru = LocalizationGlyphs.GetAlphabet(GameLanguage.Ru);
        foreach (char symbol in "АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯабвгдеёжзийклмнопрстуфхцчшщъыьэюя")
        {
            Assert.Contains(symbol, ru);
        }

        Assert.Equal(33, ru.Length / 2);

        string lt = LocalizationGlyphs.GetAlphabet(GameLanguage.Lt);
        foreach (char symbol in "ĄąČčĘęĖėĮįŠšŲųŪūŽž")
        {
            Assert.Contains(symbol, lt);
        }

        string pl = LocalizationGlyphs.GetAlphabet(GameLanguage.Pl);
        foreach (char symbol in "ĄąĆćĘęŁłŃńÓóŚśŹźŻż")
        {
            Assert.Contains(symbol, pl);
        }

        string en = LocalizationGlyphs.GetAlphabet(GameLanguage.En);
        Assert.Equal(52, en.Length);
        Assert.Contains("Z", en);
        Assert.Contains("a", en);
    }

    [Fact]
    public void RequiredCodepoints_AreSortedUnique_AndCoveredByBlocks()
    {
        IReadOnlyList<int> all = LocalizationGlyphs.GetAllRequiredCodepoints();
        Assert.Equal(all.OrderBy(value => value).Distinct(), all);
        foreach (GameLanguage language in LocalizationLanguages.All)
        {
            IReadOnlyList<int> required = LocalizationGlyphs.GetRequiredCodepoints(language);
            Assert.NotEmpty(required);
            Assert.Equal(required.OrderBy(value => value).Distinct(), required);
            Assert.Subset(new HashSet<int>(all), new HashSet<int>(required));

            IReadOnlyList<GlyphBlock> blocks = LocalizationGlyphs.GetRequiredBlocks(language);
            foreach (int codepoint in required)
            {
                Assert.Contains(blocks, block => block.Contains(codepoint));
            }
        }
    }

    [Fact]
    public void RequiredBlocks_ReflectLanguageScripts()
    {
        IReadOnlyList<GlyphBlock> ruBlocks = LocalizationGlyphs.GetRequiredBlocks(GameLanguage.Ru);
        Assert.Contains(ruBlocks, block => block.Name == "Cyrillic");
        Assert.DoesNotContain(ruBlocks, block => block.Name == "Latin Extended-A");

        IReadOnlyList<GlyphBlock> ltBlocks = LocalizationGlyphs.GetRequiredBlocks(GameLanguage.Lt);
        IReadOnlyList<GlyphBlock> plBlocks = LocalizationGlyphs.GetRequiredBlocks(GameLanguage.Pl);
        Assert.Contains(ltBlocks, block => block.Name == "Latin Extended-A");
        Assert.Contains(plBlocks, block => block.Name == "Latin Extended-A");
        Assert.DoesNotContain(ltBlocks, block => block.Name == "Cyrillic");

        IReadOnlyList<GlyphBlock> enBlocks = LocalizationGlyphs.GetRequiredBlocks(GameLanguage.En);
        Assert.DoesNotContain(enBlocks, block => block.Name == "Cyrillic");
        Assert.DoesNotContain(enBlocks, block => block.Name == "Latin Extended-A");
        Assert.All(LocalizationLanguages.All, language =>
        {
            IReadOnlyList<GlyphBlock> blocks = LocalizationGlyphs.GetRequiredBlocks(language);
            GlyphBlock basic = Assert.Single(blocks, block => block.Name == "Basic Latin");
            Assert.True(basic.Length > 90);
            Assert.True(basic.Contains(' '));
            Assert.True(basic.Contains('~'));
            Assert.False(basic.Contains('Ж'));
        });
    }

    [Fact]
    public void CompleteFontProfile_CoversAllLanguagesAndProbes()
    {
        FontGlyphCoverage complete = FontGlyphCoverage.CreateComplete("DeclaredFallback");
        Assert.Equal(LocalizationGlyphs.GetAllRequiredCodepoints().Count, complete.GlyphCount);
        foreach (GameLanguage language in LocalizationLanguages.All)
        {
            GlyphCoverageReport report = complete.Analyze(language);
            Assert.True(report.Complete, report.MissingCharacters);
            Assert.Equal(0, report.MissingCount);
            Assert.Equal(string.Empty, report.MissingCharacters);
            Assert.Equal(LocalizationGlyphs.GetRequiredCodepoints(language).Count, report.RequiredCount);
            Assert.Empty(complete.GetMissingInText(LocalizationGlyphs.GetProbeText(language)));
        }

        Assert.True(complete.HasGlyph('Ё'));
        Assert.True(complete.HasGlyph('Ž'));
        Assert.True(complete.HasGlyph('Ł'));
    }

    [Fact]
    public void ProbeTexts_UseOnlyDeclaredGlyphsOfTheirLanguage()
    {
        foreach (GameLanguage language in LocalizationLanguages.All)
        {
            var required = new HashSet<int>(LocalizationGlyphs.GetRequiredCodepoints(language));
            string probe = LocalizationGlyphs.GetProbeText(language);
            Assert.False(string.IsNullOrWhiteSpace(probe));
            foreach (Rune rune in probe.EnumerateRunes())
            {
                Assert.True(required.Contains(rune.Value),
                    $"{language} probe contains undeclared U+{rune.Value:X4}");
            }
        }
    }

    [Fact]
    public void LatinOnlyBaseline_MissesCyrillicAndLithuanianPolishDiacritics()
    {
        FontGlyphCoverage baseline = FontGlyphCoverage.CreateLatinOnlyBaseline("LatinOnly");
        Assert.True(baseline.CoversLanguage(GameLanguage.En));
        Assert.False(baseline.CoversLanguage(GameLanguage.Ru));
        Assert.False(baseline.CoversLanguage(GameLanguage.Lt));
        Assert.False(baseline.CoversLanguage(GameLanguage.Pl));

        GlyphCoverageReport ru = baseline.Analyze(GameLanguage.Ru);
        Assert.False(ru.Complete);
        Assert.Contains((int)'Ё', ru.MissingCodepoints);
        Assert.Contains((int)'Я', ru.MissingCodepoints);
        Assert.Contains('Ё', ru.MissingCharacters);

        IReadOnlyList<int> ltMissing = baseline.GetMissingGlyphs(GameLanguage.Lt);
        Assert.Contains((int)'Ą', ltMissing);
        Assert.Contains((int)'ė', ltMissing);
        Assert.Contains((int)'ų', ltMissing);
        Assert.Contains((int)'Š', ltMissing);

        IReadOnlyList<int> plMissing = baseline.GetMissingGlyphs(GameLanguage.Pl);
        Assert.Contains((int)'Ł', plMissing);
        Assert.Contains((int)'ż', plMissing);
        Assert.Contains((int)'ć', plMissing);
        Assert.Contains((int)'Ń', plMissing);

        Assert.NotEmpty(baseline.GetMissingInText(LocalizationGlyphs.GetProbeText(GameLanguage.Ru)));
        Assert.NotEmpty(baseline.GetMissingInText(LocalizationGlyphs.GetProbeText(GameLanguage.Lt)));
        Assert.NotEmpty(baseline.GetMissingInText(LocalizationGlyphs.GetProbeText(GameLanguage.Pl)));
        Assert.Empty(baseline.GetMissingInText(LocalizationGlyphs.GetProbeText(GameLanguage.En)));
    }

    [Fact]
    public void MissingGlyphsInText_IgnoreControlCharacters_AndReportSortedCodepoints()
    {
        FontGlyphCoverage baseline = FontGlyphCoverage.CreateLatinOnlyBaseline("LatinOnly");
        Assert.Empty(baseline.GetMissingInText("Hello\nworld\r\n\t!"));
        IReadOnlyList<int> missing = baseline.GetMissingInText("Жук Ąžuolas Łódź\nЖук");
        Assert.Equal(missing.OrderBy(value => value).Distinct(), missing);
        Assert.Contains((int)'Ж', missing);
        Assert.Contains((int)'Ą', missing);
        Assert.Contains((int)'ž', missing);
        Assert.Contains((int)'Ł', missing);
        Assert.Contains((int)'ó', missing);
        Assert.Contains((int)'ź', missing);
        Assert.DoesNotContain((int)'\n', missing);
    }

    [Fact]
    public void FontProfile_FromSelectedLanguages_AndCharacterString()
    {
        FontGlyphCoverage partially = FontGlyphCoverage.FromLanguages(
            "EnRu",
            new[] { GameLanguage.En, GameLanguage.Ru });
        Assert.True(partially.CoversLanguage(GameLanguage.En));
        Assert.True(partially.CoversLanguage(GameLanguage.Ru));
        Assert.False(partially.CoversLanguage(GameLanguage.Lt));
        Assert.False(partially.CoversLanguage(GameLanguage.Pl));

        var manual = new FontGlyphCoverage("Manual", "ABCабв");
        Assert.True(manual.HasGlyph('A'));
        Assert.True(manual.HasGlyph('б'));
        Assert.False(manual.HasGlyph('Я'));
        Assert.Equal(6, manual.GlyphCount);
        Assert.Throws<System.ArgumentException>(() => new FontGlyphCoverage(" ", "A"));
    }
}
