using System;
using System.Linq;
using DarkSpace.Core.Localization;
using Xunit;

namespace DarkSpace.Tests.Unit;

public sealed class LocalizationLayoutTests
{
    [Fact]
    public void TextMeasure_IsDeterministic_AndClassifiesGlyphs()
    {
        Assert.Equal(0, LocalizationTextMeasure.MeasureWidth("", 12));
        Assert.Equal(12f, LocalizationTextMeasure.MeasureWidth("Ab", 10), 3);
        Assert.Equal(24f, LocalizationTextMeasure.MeasureWidth("Ab", 20), 3);
        Assert.Equal(
            LocalizationTextMeasure.MeasureWidthMilliEm("Привет"),
            LocalizationTextMeasure.MeasureWidthMilliEm("Привет"));

        Assert.True(
            LocalizationTextMeasure.MeasureWidth("WWW", 10)
            > LocalizationTextMeasure.MeasureWidth("iii", 10));
        Assert.True(
            LocalizationTextMeasure.MeasureWidth("Ж", 10)
            > LocalizationTextMeasure.MeasureWidth("а", 10));
        Assert.Equal(
            LocalizationTextMeasure.MeasureWidth("a", 10),
            LocalizationTextMeasure.MeasureWidth("ą", 10));
        Assert.Equal(
            LocalizationTextMeasure.MeasureWidth(" ", 10),
            LocalizationTextMeasure.MeasureWidth("\u00A0", 10));
        Assert.Equal(
            LocalizationTextMeasure.MeasureWidth("a", 10),
            LocalizationTextMeasure.MeasureWidth("a\u0301", 10));

        Assert.Throws<ArgumentOutOfRangeException>(() => LocalizationTextMeasure.MeasureWidth("x", 0));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            LocalizationTextMeasure.MeasureWidth("x", LocalizationTextMeasure.MaxFontSize + 1));
        Assert.Throws<ArgumentNullException>(() => LocalizationTextMeasure.MeasureWidth(null!, 10));
    }

    [Fact]
    public void Fit_SingleLine_FitsWithoutChanges()
    {
        var options = new LocalizationTextFitOptions(220f, 12, MaxLines: 1, AllowWordWrap: false);
        LocalizationTextFitResult result = LocalizationTextFitter.Fit("Start", options);

        Assert.True(result.Fits);
        Assert.False(result.WasWrapped);
        Assert.False(result.WasTruncated);
        Assert.Null(result.FailureReason);
        Assert.Equal("Start", result.FittedText);
        Assert.Equal(1, result.LineCount);
        Assert.Equal(36f, result.WidestLinePx, 3);
        Assert.Equal(new[] { "Start" }, result.Lines);
    }

    [Fact]
    public void Fit_LongSingleLine_IsTruncatedWithEllipsis()
    {
        var options = new LocalizationTextFitOptions(100f, 10, MaxLines: 1, AllowWordWrap: false);
        LocalizationTextFitResult result = LocalizationTextFitter.Fit(new string('W', 20), options);

        Assert.False(result.Fits);
        Assert.True(result.WasTruncated);
        Assert.Equal(LocalizationTextFitResult.TooWideReason, result.FailureReason);
        Assert.Equal("WWWWWWWWWW…", result.FittedText);
        Assert.Equal(1, result.LineCount);
        Assert.True(result.WidestLinePx <= 100f);
        Assert.Equal(97.8f, result.WidestLinePx, 3);
    }

    [Fact]
    public void Fit_WordWrap_BreaksAtSpaces()
    {
        var options = new LocalizationTextFitOptions(100f, 10, MaxLines: 5, AllowWordWrap: true);
        LocalizationTextFitResult result = LocalizationTextFitter.Fit("one two three four", options);

        Assert.True(result.Fits);
        Assert.True(result.WasWrapped);
        Assert.False(result.WasTruncated);
        Assert.Equal(2, result.LineCount);
        Assert.Equal(new[] { "one two three", "four" }, result.Lines);
        Assert.Equal("one two three\nfour", result.FittedText);
        Assert.Equal(79.4f, result.WidestLinePx, 3);
    }

    [Fact]
    public void Fit_TooManyLines_TruncatesLastLine_WithReason()
    {
        var options = new LocalizationTextFitOptions(100f, 10, MaxLines: 1, AllowWordWrap: true);
        LocalizationTextFitResult result = LocalizationTextFitter.Fit("one two three four", options);

        Assert.False(result.Fits);
        Assert.True(result.WasTruncated);
        Assert.Equal(LocalizationTextFitResult.TooManyLinesReason, result.FailureReason);
        Assert.Equal("one two three…", result.FittedText);
        Assert.Equal(1, result.LineCount);
    }

    [Fact]
    public void Fit_ExplicitNewlines_RespectMaxLines_AndNormalizeCrLf()
    {
        var threeLines = new LocalizationTextFitOptions(1000f, 10, MaxLines: 3, AllowWordWrap: false);
        LocalizationTextFitResult fits = LocalizationTextFitter.Fit("A\r\nB\rC", threeLines);
        Assert.True(fits.Fits);
        Assert.Equal(new[] { "A", "B", "C" }, fits.Lines);
        Assert.Equal("A\nB\nC", fits.FittedText);

        var twoLines = new LocalizationTextFitOptions(1000f, 10, MaxLines: 2, AllowWordWrap: false);
        LocalizationTextFitResult truncated = LocalizationTextFitter.Fit("A\nB\nC", twoLines);
        Assert.False(truncated.Fits);
        Assert.True(truncated.WasTruncated);
        Assert.Equal(LocalizationTextFitResult.TooManyLinesReason, truncated.FailureReason);
        Assert.Equal("A\nB…", truncated.FittedText);
    }

    [Fact]
    public void Fit_OversizedWord_IsSplitByRunes()
    {
        var options = new LocalizationTextFitOptions(25f, 10, MaxLines: 5, AllowWordWrap: true);
        LocalizationTextFitResult result = LocalizationTextFitter.Fit("ABCDEFGHIJ", options);

        Assert.True(result.Fits);
        Assert.True(result.WasWrapped);
        Assert.False(result.WasTruncated);
        Assert.Equal(new[] { "ABCD", "EFGH", "IJ" }, result.Lines);
        Assert.Equal(3, result.LineCount);
    }

    [Fact]
    public void Fit_ImpossiblyNarrowArea_ReportsTooWide()
    {
        var options = new LocalizationTextFitOptions(5f, 10, MaxLines: 2, AllowWordWrap: false);
        LocalizationTextFitResult result = LocalizationTextFitter.Fit("A", options);
        Assert.False(result.Fits);
        Assert.True(result.WasTruncated);
        Assert.Equal(LocalizationTextFitResult.TooWideReason, result.FailureReason);
        Assert.Equal(string.Empty, result.FittedText);
    }

    [Fact]
    public void Fit_ValidatesOptions()
    {
        var text = "x";
        Assert.Throws<ArgumentNullException>(() => LocalizationTextFitter.Fit(null!, new LocalizationTextFitOptions(10f, 10)));
        Assert.Throws<ArgumentNullException>(() => LocalizationTextFitter.Fit(text, null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => LocalizationTextFitter.Fit(text, new LocalizationTextFitOptions(0f, 10)));
        Assert.Throws<ArgumentOutOfRangeException>(() => LocalizationTextFitter.Fit(text, new LocalizationTextFitOptions(10f, 0)));
        Assert.Throws<ArgumentOutOfRangeException>(() => LocalizationTextFitter.Fit(text, new LocalizationTextFitOptions(10f, 10, MaxLines: 0)));
        Assert.Throws<ArgumentException>(() => LocalizationTextFitter.Fit(text, new LocalizationTextFitOptions(10f, 10, Ellipsis: null!)));
    }

    [Fact]
    public void TextLength_CountsUnicodeScalars()
    {
        Assert.Equal(6, LocalizationTextLength.CountCharacters("Привет"));
        Assert.Equal(7, LocalizationTextLength.CountCharacters("Ąžuolas"));
        Assert.Equal(9, LocalizationTextLength.CountCharacters("Łódź żółć"));
        Assert.Equal(1, LocalizationTextLength.CountCharacters("😀"));
        Assert.Equal(0, LocalizationTextLength.CountCharacters(string.Empty));

        LocalizationTextLengthResult over = LocalizationTextLength.Validate("abc", 2);
        Assert.Equal(3, over.CharacterCount);
        Assert.Equal(2, over.MaxCharacters);
        Assert.False(over.WithinLimit);
        Assert.Equal(1, over.Excess);

        LocalizationTextLengthResult exact = LocalizationTextLength.Validate("abc", 3);
        Assert.True(exact.WithinLimit);
        Assert.Equal(0, exact.Excess);
        Assert.Throws<ArgumentOutOfRangeException>(() => LocalizationTextLength.Validate("a", -1));
        Assert.Throws<ArgumentNullException>(() => LocalizationTextLength.CountCharacters(null!));
    }

    [Fact]
    public void PrepareSample_ReplacesPlaceholdersAndUnescapesBraces()
    {
        Assert.Equal("2222 — 2222", LocalizationLayoutValidator.PrepareSample("{0} — {1}"));
        Assert.Equal("2222 items", LocalizationLayoutValidator.PrepareSample("{0} items"));
        Assert.Equal("{x}", LocalizationLayoutValidator.PrepareSample("{{x}}"));
        Assert.Equal("plain", LocalizationLayoutValidator.PrepareSample("plain"));
        Assert.Equal("{not-a-placeholder}", LocalizationLayoutValidator.PrepareSample("{not-a-placeholder}"));
    }

    [Fact]
    public void LayoutPresets_ForKey_SelectDeterministicBudgets()
    {
        Assert.Equal(LocalizationTextLayout.MenuButton, LocalizationTextLayout.ForKey("menu.start"));
        Assert.Equal(LocalizationTextLayout.HudLine, LocalizationTextLayout.ForKey("hud.fuel"));
        Assert.Equal(LocalizationTextLayout.TradeRow, LocalizationTextLayout.ForKey("trade.buy"));
        Assert.Equal(LocalizationTextLayout.HeaderTitle, LocalizationTextLayout.ForKey("title.main"));
        Assert.Equal(LocalizationTextLayout.DialogLine, LocalizationTextLayout.ForKey("dialog.greeting"));
        Assert.Equal(LocalizationTextLayout.PanelBody, LocalizationTextLayout.ForKey("guide.body"));
        Assert.Equal(LocalizationTextLayout.MenuButton, LocalizationTextLayout.GetPreset("MenuButton"));
        Assert.Null(LocalizationTextLayout.GetPreset("missing"));
        Assert.Equal(640, LocalizationTextLayout.ScreenWidth);
        Assert.Equal(480, LocalizationTextLayout.ScreenHeight);
        Assert.Equal(608, LocalizationTextLayout.ContentWidth);
        Assert.All(LocalizationTextLayout.Presets, preset =>
        {
            Assert.True(preset.MaxWidthPx <= LocalizationTextLayout.ContentWidth);
            Assert.True(preset.MaxCharacters > 0);
            Assert.True(preset.MaxLines >= 1);
        });
    }

    [Fact]
    public void LayoutValidator_DetectsLengthAndWidthIssues()
    {
        LocalizationLayoutReport tooLong = LocalizationLayoutValidator.ValidateText(
            "menu.very_long",
            null,
            GameLanguage.Ru,
            new string('Ж', 30));
        Assert.False(tooLong.IsClean);
        Assert.Equal(1, tooLong.CheckedCount);
        Assert.Contains(tooLong.Issues, issue => issue.Reason == LocalizationLayoutValidator.LengthReason);
        Assert.Contains(tooLong.Issues, issue => issue.Reason == LocalizationTextFitResult.TooWideReason);
        Assert.All(tooLong.Issues, issue => Assert.Equal("MenuButton", issue.PresetName));

        LocalizationLayoutReport wrapped = LocalizationLayoutValidator.ValidateText(
            "dialog.long",
            null,
            GameLanguage.En,
            "one two three four five six seven eight nine ten eleven twelve thirteen fourteen fifteen sixteen");
        Assert.True(wrapped.IsClean, string.Join("; ", wrapped.Issues.Select(issue => issue.Reason)));
        Assert.Equal(1, wrapped.CheckedCount);
    }

    [Fact]
    public void SampleCatalog_AuditIsClean_IncludingLayoutAndMissingKeys()
    {
        LocalizationCatalog catalog = SampleLocalizationCatalog.Create();
        Assert.True(catalog.Count >= 40);
        Assert.Equal(catalog.Count, SampleLocalizationCatalog.KeyCount);
        LocalizationAuditReport audit = LocalizationDiagnostics.Audit(catalog);

        Assert.Equal(catalog.Count, audit.KeyCount);
        Assert.Empty(audit.MissingTranslations);
        Assert.True(audit.Layout.IsClean,
            string.Join("; ", audit.Layout.Issues.Select(issue =>
                $"{issue.Language}/{issue.Key}/{issue.Variant}:{issue.Reason}")));
        Assert.True(audit.IsClean);
        Assert.Equal(0, audit.LayoutIssueCount);
        Assert.True(audit.Layout.CheckedCount > catalog.Count);
    }

    [Fact]
    public void Diagnostics_FindMissingTranslations_AndRespectLanguageFilter()
    {
        var builder = new LocalizationCatalogBuilder();
        builder.AddText("menu.start", GameLanguage.En, "Start");
        builder.AddText("menu.start", GameLanguage.Ru, "Начать");
        builder.AddText("menu.long", GameLanguage.En, new string('W', 40));
        LocalizationCatalog catalog = builder.Build();

        LocalizationAuditReport audit = LocalizationDiagnostics.Audit(catalog);
        Assert.Equal(new[]
        {
            new MissingTranslation(GameLanguage.Ru, "menu.long"),
            new MissingTranslation(GameLanguage.Lt, "menu.long"),
            new MissingTranslation(GameLanguage.Pl, "menu.long"),
            new MissingTranslation(GameLanguage.Lt, "menu.start"),
            new MissingTranslation(GameLanguage.Pl, "menu.start"),
        }, audit.MissingTranslations);
        Assert.NotEmpty(audit.LayoutIssues);
        Assert.False(audit.IsClean);

        LocalizationAuditReport englishOnly = LocalizationDiagnostics.Audit(
            catalog,
            new[] { GameLanguage.En });
        Assert.Empty(englishOnly.MissingTranslations);
        Assert.Equal(2, englishOnly.LayoutIssueCount);
        Assert.Contains(englishOnly.LayoutIssues, issue => issue.Key == "menu.long"
            && issue.Reason == LocalizationLayoutValidator.LengthReason);
        Assert.Contains(englishOnly.LayoutIssues, issue => issue.Key == "menu.long"
            && issue.Reason == LocalizationTextFitResult.TooWideReason);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            LocalizationDiagnostics.Audit(catalog, new[] { (GameLanguage)99 }));
    }
}
