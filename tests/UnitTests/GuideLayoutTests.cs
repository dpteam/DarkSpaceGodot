using DarkSpace.Core.Guide;
using DarkSpace.Core.UI;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты чистой вёрстки «Путеводителя»: перенос по словам, высоты, прокрутка и сетка 640×480.
/// </summary>
/// <remarks>
/// Ни один тест не требует Godot: ширина строки задаётся детерминированной функцией
/// (<see cref="AverageMeasure"/> и «широкий» <see cref="WideMeasure"/>), поэтому проверяются
/// именно формулы раскладки, а не движок.
/// </remarks>
public sealed class GuideLayoutTests
{
    private static readonly float[] CanvasWidths = { 320f, 480f, 640f, 853f, 1280f };

    /// <summary>Средняя ширина кириллицы: 0.55 кегля на символ.</summary>
    private static float AverageMeasure(string text, int fontSize) => text.Length * fontSize * 0.55f;

    /// <summary>Пессимистичный замер: широкие буквы и пробелы считаются по максимуму.</summary>
    private static float WideMeasure(string text, int fontSize)
    {
        float width = 0f;
        foreach (char symbol in text)
        {
            width += CharWidth(symbol, fontSize);
        }

        return width;
    }

    private static float CharWidth(char symbol, int fontSize)
    {
        if (symbol == ' ')
        {
            return fontSize * 0.32f;
        }

        if ("жшщмюыфэЖШЩМЮЫФЭ№«»".Contains(symbol))
        {
            return fontSize * 0.9f;
        }

        return char.IsUpper(symbol) ? fontSize * 0.72f : fontSize * 0.6f;
    }

    private static IEnumerable<float[]> CanvasSizes()
        => CanvasWidths.Select(width => new[] { width, width * 0.75f });

    private static IEnumerable<GuideEntry> AllEntries()
        => GuideCatalog.Default.Sections.SelectMany(section => section.Entries);

    // ---------------------------------------------------------------------
    // Перенос и обрезка текста
    // ---------------------------------------------------------------------

    [Fact]
    public void Wrap_SplitsByWordsAndKeepsEveryLineInsideColumn()
    {
        const string Text = "Правило нуля простое: не паникуй и не беги, сначала стабилизируй, потом улучшай.";
        const int FontSize = 12;
        const float Width = 160f;

        IReadOnlyList<string> lines = GuideTextLayout.Wrap(Text, FontSize, Width, AverageMeasure);

        Assert.True(lines.Count > 1, "Длинный текст должен переноситься на несколько строк.");
        Assert.All(lines, line => Assert.True(
            GuideTextLayout.Measure(line, FontSize, AverageMeasure) <= Width + 0.001f,
            $"Строка шире колонки: «{line}»"));
        Assert.Equal(Normalize(Text), Normalize(string.Join(' ', lines)));
    }

    [Fact]
    public void Wrap_HardBreaksLongToken()
    {
        string token = new('x', 120);
        const float Width = 60f;

        IReadOnlyList<string> lines = GuideTextLayout.Wrap(token, 12, Width, AverageMeasure);

        Assert.True(lines.Count > 1, "Слишком длинное слово должно резаться по символам.");
        Assert.All(lines, line => Assert.True(
            GuideTextLayout.Measure(line, 12, AverageMeasure) <= Width + 0.001f,
            "Кусок длинного слова вылез за колонку."));
        Assert.Equal(token, string.Concat(lines));
    }

    [Fact]
    public void Wrap_UrlLikeTokenIsSplitWithoutLosingCharacters()
    {
        const string Url = "https://example.invalid/darkspace/guide/article-with-a-very-long-slug";

        IReadOnlyList<string> lines = GuideTextLayout.Wrap("Ссылка: " + Url, 11, 90f, WideMeasure);

        Assert.True(lines.Count > 2);
        Assert.All(lines, line => Assert.True(
            GuideTextLayout.Measure(line, 11, WideMeasure) <= 90f + 0.001f,
            $"Строка шире колонки: «{line}»"));
        Assert.Equal("Ссылка:", lines[0]);
        Assert.Equal(Url, string.Concat(lines.Skip(1)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Wrap_EmptyText_ReturnsSingleEmptyLine(string? text)
    {
        IReadOnlyList<string> lines = GuideTextLayout.Wrap(text, 12, 100f, AverageMeasure);

        Assert.Single(lines);
        Assert.Equal(string.Empty, lines[0]);
    }

    [Fact]
    public void WrapWithFirstLineWidth_UsesNarrowerFirstLine()
    {
        const float FirstWidth = 40f;
        const float RestWidth = 200f;

        IReadOnlyList<string> lines = GuideTextLayout.WrapWithFirstLineWidth(
            "Заголовок статьи для проверки первой строки",
            16,
            FirstWidth,
            RestWidth,
            AverageMeasure);

        Assert.True(lines.Count > 1);
        Assert.True(GuideTextLayout.Measure(lines[0], 16, AverageMeasure) <= FirstWidth + 0.001f);
        Assert.All(lines.Skip(1), line => Assert.True(
            GuideTextLayout.Measure(line, 16, AverageMeasure) <= RestWidth + 0.001f));
    }

    [Fact]
    public void Wrap_TinyColumnStillMakesProgress()
    {
        const string Text = "абв";

        IReadOnlyList<string> lines = GuideTextLayout.Wrap(Text, 12, 3f, AverageMeasure);

        Assert.Equal(Text.Length, lines.Count);
        Assert.Equal(Text, string.Concat(lines));
    }

    [Fact]
    public void Fit_TruncatesWithEllipsisAndKeepsWidth()
    {
        const string Text = "Архитектор-16 о себе и о том, как всё пошло не так";
        const float Width = 120f;

        string fitted = GuideTextLayout.Fit(Text, 12, Width, WideMeasure);

        Assert.EndsWith(GuideTextLayout.Ellipsis, fitted, StringComparison.Ordinal);
        Assert.True(GuideTextLayout.Measure(fitted, 12, WideMeasure) <= Width + 0.001f);
        Assert.True(Text.StartsWith(fitted[..^1], StringComparison.Ordinal), "Текст должен обрезаться только с конца.");
    }

    [Fact]
    public void Fit_ShortTextAndEmptyWidth()
    {
        Assert.Equal("Коротко", GuideTextLayout.Fit("Коротко", 12, 400f, AverageMeasure));
        Assert.Equal(string.Empty, GuideTextLayout.Fit("Текст", 12, 0f, AverageMeasure));
        Assert.Equal(string.Empty, GuideTextLayout.Fit(null, 12, 100f, AverageMeasure));
        Assert.Equal(string.Empty, GuideTextLayout.Fit("Текст", 12, 1f, WideMeasure));
    }

    [Fact]
    public void ClampLines_LimitsCountAndMarksTruncation()
    {
        var lines = new List<string> { "первая", "вторая", "третья", "четвёртая" };

        IReadOnlyList<string> clamped = GuideTextLayout.ClampLines(lines, 2, 12, 200f, AverageMeasure);

        Assert.Equal(2, clamped.Count);
        Assert.Equal("первая", clamped[0]);
        Assert.Contains("вторая", clamped[1], StringComparison.Ordinal);
        Assert.EndsWith(GuideTextLayout.Ellipsis, clamped[1], StringComparison.Ordinal);
    }

    [Fact]
    public void ClampLines_KeepsShortListUnchanged()
    {
        var lines = new List<string> { "раз", "два" };

        Assert.Same(lines, GuideTextLayout.ClampLines(lines, 4, 12, 200f, AverageMeasure));
    }

    [Fact]
    public void BuildBody_FlattensParagraphsInReadingOrder()
    {
        string[] paragraphs = { "Первый абзац.", "Второй абзац, который заметно длиннее первого и обязан перенестись." };

        IReadOnlyList<string> lines = GuideTextLayout.BuildBody(paragraphs, 12, 150f, WideMeasure);

        Assert.True(lines.Count >= 3);
        Assert.Equal(paragraphs[0], lines[0]);
        Assert.All(lines, line => Assert.True(GuideTextLayout.Measure(line, 12, WideMeasure) <= 150.001f));
        Assert.Empty(GuideTextLayout.BuildBody(null, 12, 150f, WideMeasure));
    }

    // ---------------------------------------------------------------------
    // Прокрутка
    // ---------------------------------------------------------------------

    [Fact]
    public void ScrollState_ClampsOffsetAndCountsHiddenLines()
    {
        GuideScrollState state = GuideScrollState.Create(totalLines: 30, visibleLines: 10);

        Assert.Equal(0, state.Offset);
        Assert.Equal(20, state.MaxOffset);
        Assert.Equal(0, state.LinesAbove);
        Assert.Equal(20, state.LinesBelow);
        Assert.False(state.HasAbove);
        Assert.True(state.HasBelow);

        state = state.ScrollBy(-5);
        Assert.Equal(0, state.Offset);

        state = state.ScrollBy(1000);
        Assert.Equal(20, state.Offset);
        Assert.True(state.IsAtEnd);
        Assert.Equal(0, state.LinesBelow);
        Assert.Equal(20, state.LinesAbove);

        Assert.Equal(0, GuideScrollState.Create(5, 10).MaxOffset);
    }

    [Fact]
    public void ScrollState_WithWindowKeepsReadingPosition()
    {
        GuideScrollState state = GuideScrollState.Create(30, 10).WithOffset(12);

        GuideScrollState shrunk = state.WithWindow(20);
        Assert.Equal(10, shrunk.Offset);
        Assert.Equal(10, shrunk.MaxOffset);

        GuideScrollState grown = state.WithWindow(5);
        Assert.Equal(12, grown.Offset);

        Assert.Equal(0, GuideScrollState.Create(0, 0).WithOffset(7).Offset);
    }

    [Fact]
    public void ScrollBar_ThumbIsProportionalAndInsideTrack()
    {
        var track = new HudRect(600f, 100f, 8f, 200f);
        GuideScrollState state = GuideScrollState.Create(100, 25);

        HudRect? startThumb = GuideScrollBar.Thumb(track, state, 12f);
        Assert.NotNull(startThumb);
        Assert.Equal(100f, startThumb.Value.Y, 3);
        Assert.Equal(50f, startThumb.Value.Height, 3);

        HudRect? endThumb = GuideScrollBar.Thumb(track, state.WithOffset(75), 12f);
        Assert.NotNull(endThumb);
        Assert.Equal(track.Bottom, endThumb.Value.Bottom, 3);
        Assert.True(endThumb.Value.Y >= track.Y);
        Assert.True(endThumb.Value.Bottom <= track.Bottom + 0.001f);
    }

    [Fact]
    public void ScrollBar_NoThumbWhenEverythingFitsOrTrackEmpty()
    {
        var track = new HudRect(0f, 0f, 4f, 100f);

        Assert.Null(GuideScrollBar.Thumb(track, GuideScrollState.Create(10, 10), 8f));
        Assert.Null(GuideScrollBar.Thumb(track, GuideScrollState.Create(0, 0), 8f));
        Assert.Null(GuideScrollBar.Thumb(new HudRect(0f, 0f, 0f, 0f), GuideScrollState.Create(10, 2), 8f));
        Assert.NotNull(GuideScrollBar.Thumb(track, GuideScrollState.Create(1000, 1), 8f));
    }

    [Fact]
    public void ListWindow_EnsureVisibleScrollsMinimally()
    {
        Assert.Equal(0, GuideListWindow.MaxScroll(9, 14));
        Assert.Equal(2, GuideListWindow.MaxScroll(16, 14));
        Assert.Equal(1, GuideListWindow.PageSize(0));
        Assert.Equal(14, GuideListWindow.PageSize(14));
        Assert.Equal(5, GuideListWindow.PageSize(5));
        Assert.Equal(4, GuideListWindow.VisibleRows(10f, 106f, 24f));
        Assert.Equal(0, GuideListWindow.VisibleRows(10f, 20f, 0f));

        Assert.Equal(0, GuideListWindow.EnsureVisible(3, 20, 5, 0));
        Assert.Equal(5, GuideListWindow.EnsureVisible(9, 20, 5, 0));
        Assert.Equal(9, GuideListWindow.EnsureVisible(9, 20, 5, 10));
        Assert.Equal(15, GuideListWindow.EnsureVisible(19, 20, 5, 0));
        Assert.Equal(0, GuideListWindow.EnsureVisible(0, 0, 5, 4));
    }

    // ---------------------------------------------------------------------
    // Сетка панели
    // ---------------------------------------------------------------------

    [Fact]
    public void Layout_AtDesignSize_MatchesThe640x480Grid()
    {
        GuideLayout layout = GuideLayout.Compute(640f, 480f);

        Assert.Equal(1f, layout.Scale, 3);
        Assert.Equal(14f, layout.Panel.X, 3);
        Assert.Equal(14f, layout.Panel.Y, 3);
        Assert.Equal(612f, layout.Panel.Width, 3);
        Assert.Equal(452f, layout.Panel.Height, 3);
        Assert.Equal(62f, layout.ContentTop, 3);
        Assert.Equal(426f, layout.FooterLineY, 3);
        Assert.Equal(42f, layout.TitleBaseline, 3);

        // Левый список: колонка разделов, разделитель, колонка статей.
        Assert.Equal(22f, layout.List.SectionsColumn.X, 3);
        Assert.Equal(170f, layout.List.SectionsColumn.Width, 3);
        Assert.Equal(198f, layout.List.DividerX, 3);
        Assert.Equal(208f, layout.List.EntriesColumn.X, 3);
        Assert.Equal(408f, layout.List.EntriesColumn.Width, 3);
        Assert.Equal(14, layout.List.SectionVisibleRows);
        Assert.Equal(14, layout.List.EntryVisibleRows);

        // Статья: колонка текста не заходит на дорожку прокрутки и на правый край панели.
        Assert.Equal(28f, layout.ArticleLeft, 3);
        Assert.Equal(568f, layout.ArticleWidth, 3);
        Assert.Equal(602f, layout.ArticleLeft + layout.ArticleWidth + layout.ArticleGutterGap, 3);
        Assert.Equal(
            layout.Panel.Right - 14f,
            layout.ArticleLeft + layout.ArticleWidth + layout.ArticleGutterGap + layout.ArticleGutterWidth,
            3);
    }

    [Fact]
    public void Layout_PlainArticle_ReservesOnlyFooterRow()
    {
        GuideArticleLayout article = GuideLayout.Compute(640f, 480f).Article(1, teaser: false, hasNote: false, reserveMessage: false);

        Assert.Equal(85f, article.SeparatorY, 3);
        Assert.Equal(93f, article.BodyTop, 3);
        Assert.Equal(400f, article.BodyBottom, 3);
        Assert.Equal(19, article.VisibleBodyLines);
        Assert.Equal(418f, article.Tray.FooterBaseline, 3);
        Assert.False(article.Tray.ShowPrompt);
        Assert.False(article.Tray.ShowStatus);
        Assert.Equal(0, article.Tray.NoteLines);
        Assert.True(article.Tray.Top >= article.BodyBottom);
    }

    [Fact]
    public void Layout_TeaserTrayPacksUpwardsWithoutOverlap()
    {
        GuideArticleLayout article = GuideLayout.Compute(640f, 480f).Article(1, teaser: true, hasNote: true, reserveMessage: true);
        GuideTrayLayout tray = article.Tray;

        Assert.True(tray.ShowPrompt);
        Assert.True(tray.ReserveMessage);
        Assert.Equal(2, tray.NoteLines);
        Assert.True(tray.ShowStatus);
        Assert.Equal(312f, article.BodyBottom, 3);
        Assert.Equal(13, article.VisibleBodyLines);

        Assert.True(tray.Top >= article.BodyBottom, "Нижняя зона не должна заходить в тело.");
        Assert.True(tray.StatusBaseline < tray.NoteBaseline);
        Assert.True(tray.NoteBaseline + ((tray.NoteLines - 1) * tray.NoteLineHeight) < tray.PromptTop);
        Assert.True(tray.PromptTop + tray.PromptHeight <= tray.MessageBaseline);
        Assert.True(tray.MessageBaseline < tray.FooterBaseline);
        Assert.True(tray.FooterBaseline < 426f);
    }

    [Fact]
    public void Layout_AllBoxesStayInsidePanelOnEveryCanvasSize()
    {
        foreach (float[] size in CanvasSizes())
        {
            foreach (bool teaser in new[] { false, true })
            {
                GuideLayout layout = GuideLayout.Compute(size[0], size[1]);
                string label = $"{size[0]}×{size[1]}, teaser={teaser}";

                Assert.True(layout.Panel.X >= 0f && layout.Panel.Y >= 0f, label);
                Assert.True(layout.Panel.Right <= layout.Width + 0.001f, label);
                Assert.True(layout.Panel.Bottom <= layout.Height + 0.001f, label);
                Assert.True(layout.ContentTop < layout.FooterLineY, label);
                Assert.True(layout.DisclaimerBaseline < layout.Panel.Bottom, label);
                Assert.True(layout.HintsBaseline < layout.Panel.Bottom, label);

                AssertBoxInside(layout.List.SectionsColumn, layout.Panel, label);
                AssertBoxInside(layout.List.EntriesColumn, layout.Panel, label);
                Assert.InRange(layout.List.DividerX, layout.Panel.X, layout.Panel.Right);
                Assert.True(layout.List.SectionsColumn.Y >= layout.ContentTop, label);
                Assert.True(layout.List.SectionsColumn.Bottom <= layout.FooterLineY, label);
                Assert.True(layout.List.EntryHintBaseline <= layout.FooterLineY, label);
                Assert.True(layout.List.EntryVisibleRows >= 0 && layout.List.SectionVisibleRows >= 0, label);

                GuideArticleLayout article = layout.Article(2, teaser, hasNote: true, reserveMessage: teaser);
                Assert.True(article.Left >= layout.Panel.X, label);
                Assert.True(article.Left + article.Width <= layout.Panel.Right + 0.001f, label);
                AssertBoxInside(article.ScrollGutter, layout.Panel, label);
                Assert.True(article.BodyTop >= article.TitleBaseline, label);
                Assert.True(article.BodyBottom >= article.BodyTop, label);
                Assert.True(article.VisibleBodyLines >= 0, label);
                Assert.True(article.Tray.Top >= article.BodyBottom - 0.001f, label);
                Assert.True(article.Tray.FooterBaseline <= layout.FooterLineY, label);
                Assert.True(article.Tray.FooterBaseline > article.BodyTop, label);

                if (article.Tray.ShowStatus)
                {
                    Assert.True(article.Tray.StatusBaseline < article.Tray.NoteBaseline, label);
                }

                if (article.Tray.ReserveMessage)
                {
                    Assert.True(article.Tray.MessageBaseline < article.Tray.FooterBaseline, label);
                }

                Assert.True(layout.Fonts.Body >= GuideLayout.MinFontSize, label);
                Assert.True(layout.Fonts.FinePrint >= GuideLayout.MinFontSize, label);
            }
        }
    }

    [Fact]
    public void Layout_ArticleFitsOnSmallestSupportedCanvas()
    {
        // Масштаб интерфейса 200 %: логический кадр вдвое меньше базового.
        GuideLayout layout = GuideLayout.Compute(320f, 240f);
        GuideArticleLayout article = layout.Article(4, teaser: true, hasNote: true, reserveMessage: true);

        Assert.Equal(GuideLayout.MinScale, layout.Scale, 3);
        Assert.True(article.VisibleBodyLines >= 4, $"На 320×240 должно оставаться хотя бы 4 строки тела, а их {article.VisibleBodyLines}.");
        Assert.True(article.Tray.ShowPrompt, "Кнопка предзаказа обязана оставаться доступной.");
        Assert.True(article.BodyBottom <= layout.FooterLineY);
    }

    [Fact]
    public void Layout_ShrinksOptionalTrayRowsOnSmallCanvas()
    {
        GuideLayout big = GuideLayout.Compute(640f, 480f);
        GuideLayout small = GuideLayout.Compute(320f, 240f);

        GuideTrayLayout bigTray = big.Article(1, teaser: true, hasNote: true, reserveMessage: true).Tray;
        GuideTrayLayout smallTray = small.Article(1, teaser: true, hasNote: true, reserveMessage: true).Tray;

        Assert.True(smallTray.NoteLines <= bigTray.NoteLines);
        Assert.True(smallTray.Top >= small.Article(1, true, true, true).BodyBottom - 0.001f);
        Assert.True(bigTray.ShowStatus && smallTray.ShowStatus);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(7)]
    public void Layout_TitleLinesChangeBodyTopButNeverOverlapTray(int titleLines)
    {
        GuideLayout layout = GuideLayout.Compute(640f, 480f);
        GuideArticleLayout article = layout.Article(titleLines, teaser: true, hasNote: true, reserveMessage: true);

        int effective = Math.Clamp(titleLines, 1, GuideLayout.MaxTitleLines);
        Assert.Equal(
            layout.ArticleTitleBaseline + ((effective - 1) * layout.ArticleTitleLineHeight) + layout.ArticleTitleSeparatorGap,
            article.SeparatorY,
            3);
        Assert.True(article.BodyBottom >= article.BodyTop);
        Assert.True(article.Tray.Top >= article.BodyBottom - 0.001f);
        Assert.True(article.VisibleBodyLines >= 1);
    }

    // ---------------------------------------------------------------------
    // Все разделы и статьи каталога
    // ---------------------------------------------------------------------

    [Fact]
    public void Catalog_EveryArticleFitsItsColumnAndTrayOnEveryCanvasSize()
    {
        GuideCatalog catalog = GuideCatalog.Default;
        Assert.Equal(9, catalog.Sections.Count);
        int total = 0;

        foreach (float[] size in CanvasSizes())
        {
            GuideLayout layout = GuideLayout.Compute(size[0], size[1]);
            string label = $"{size[0]}×{size[1]}";

            foreach (GuideEntry entry in AllEntries())
            {
                total++;
                bool teaser = entry.Kind == GuideEntryKind.Teaser;
                IReadOnlyList<string> titleLines = GuideTextLayout.Wrap(entry.Title, layout.Fonts.Title, layout.ArticleWidth, WideMeasure);
                Assert.NotEmpty(titleLines);

                GuideArticleLayout article = layout.Article(
                    Math.Min(titleLines.Count, GuideLayout.MaxTitleLines),
                    teaser,
                    !string.IsNullOrWhiteSpace(entry.DlcNote),
                    teaser);

                IReadOnlyList<string> body = GuideTextLayout.BuildBody(
                    entry.Body,
                    layout.Fonts.Body,
                    article.Width,
                    WideMeasure);

                Assert.NotEmpty(body);
                Assert.All(body, line => Assert.True(
                    GuideTextLayout.Measure(line, layout.Fonts.Body, WideMeasure) <= article.Width + 0.001f,
                    $"{label}/{entry.Id}: строка «{line}» шире колонки {article.Width:0.#}."));
                Assert.True(article.Tray.Top >= article.BodyBottom - 0.001f, $"{label}/{entry.Id}: нижняя зона зашла в тело.");
                Assert.True(article.Tray.FooterBaseline < layout.FooterLineY, $"{label}/{entry.Id}: подпись ниже футера.");
                Assert.True(article.SeparatorY < article.BodyTop, $"{label}/{entry.Id}: разделитель заголовка ниже тела.");

                if (body.Count > article.VisibleBodyLines)
                {
                    // Длинная статья обязана прокручиваться до последней строки без переполнения.
                    GuideScrollState scroll = GuideScrollState.Create(body.Count, article.VisibleBodyLines)
                        .WithOffset(int.MaxValue);
                    Assert.Equal(body.Count - article.VisibleBodyLines, scroll.Offset);
                    Assert.True(scroll.Offset + article.VisibleBodyLines <= body.Count);
                }

                if (entry.DlcNote is { Length: > 0 } note)
                {
                    Assert.All(
                        GuideTextLayout.Wrap(note, layout.Fonts.Meta, article.Width, WideMeasure),
                        line => Assert.True(
                            GuideTextLayout.Measure(line, layout.Fonts.Meta, WideMeasure) <= article.Width + 0.001f,
                            $"{label}/{entry.Id}: DlcNote шире колонки."));
                }
            }
        }

        Assert.InRange(total / CanvasWidths.Length, 60, 80);
    }

    [Fact]
    public void Catalog_EverySectionAndEntryRowIsReachableInTheList()
    {
        GuideCatalog catalog = GuideCatalog.Default;
        foreach (float[] size in CanvasSizes())
        {
            GuideLayout layout = GuideLayout.Compute(size[0], size[1]);
            string label = $"{size[0]}×{size[1]}";
            int sectionVisible = Math.Max(1, layout.List.SectionVisibleRows);
            int sectionScroll = GuideListWindow.EnsureVisible(
                catalog.Sections.Count - 1,
                catalog.Sections.Count,
                sectionVisible,
                scroll: 0);
            Assert.True(
                sectionScroll + sectionVisible >= catalog.Sections.Count,
                $"{label}: последний раздел не прокручивается в список.");

            foreach (GuideSection section in catalog.Sections)
            {
                Assert.NotEmpty(section.Entries);
                int entryVisible = Math.Max(1, layout.List.EntryVisibleRows);
                int entryScroll = GuideListWindow.EnsureVisible(
                    section.Entries.Length - 1,
                    section.Entries.Length,
                    entryVisible,
                    scroll: 0);
                Assert.True(
                    entryScroll + entryVisible >= section.Entries.Length,
                    $"{label}/{section.Id}: последняя статья не прокручивается в список.");

                Assert.All(section.Entries, entry => Assert.True(
                    GuideTextLayout.Measure(
                        GuideTextLayout.Fit(entry.Title, layout.Fonts.List, layout.List.EntriesColumn.Width, WideMeasure),
                        layout.Fonts.List,
                        WideMeasure) <= layout.List.EntriesColumn.Width + 0.001f,
                    $"{label}/{section.Id}: заголовок «{entry.Title}» вылезает из колонки статей."));
            }
        }
    }

    [Fact]
    public void Catalog_TitlesAndCaptionsFitTheirColumnsAtDesignSize()
    {
        GuideLayout layout = GuideLayout.Compute(640f, 480f);
        float sectionWidth = layout.List.SectionsColumn.Width - 14f;
        float entryWidth = layout.List.EntriesColumn.Width - 14f;
        Assert.True(sectionWidth > 0f && entryWidth > 0f);

        foreach (GuideSection section in GuideCatalog.Default.Sections)
        {
            Assert.True(
                GuideTextLayout.Measure(section.Title, layout.Fonts.List, AverageMeasure) <= sectionWidth,
                $"Название раздела «{section.Title}» не помещается в колонку разделов.");

            string caption = $"Раздел «{section.Title}» · статей: {section.Entries.Length}";
            Assert.True(
                GuideTextLayout.Measure(caption, layout.Fonts.ListCaption, AverageMeasure) <= layout.List.EntriesColumn.Width,
                $"Подпись «{caption}» не помещается в колонку статей.");

            foreach (GuideEntry entry in section.Entries)
            {
                string prefix = entry.Kind switch
                {
                    GuideEntryKind.Teaser => "[DLC] ",
                    GuideEntryKind.Redacted => "[ИЗЪЯТО] ",
                    _ => string.Empty,
                };
                float width = GuideTextLayout.Measure(prefix + entry.Title, layout.Fonts.List, AverageMeasure);
                Assert.True(
                    width <= entryWidth,
                    $"Заголовок «{prefix}{entry.Title}» не помещается в колонку статей ({width:0} > {entryWidth:0}).");
            }
        }
    }

    private static void AssertBoxInside(HudRect box, HudRect outer, string label)
    {
        Assert.True(box.Width >= 0f && box.Height >= 0f, $"{label}: отрицательный размер {box}.");
        Assert.True(box.X >= outer.X - 0.001f, $"{label}: {box} левее панели.");
        Assert.True(box.Y >= outer.Y - 0.001f, $"{label}: {box} выше панели.");
        Assert.True(box.Right <= outer.Right + 0.001f, $"{label}: {box} правее панели.");
        Assert.True(box.Bottom <= outer.Bottom + 0.001f, $"{label}: {box} ниже панели.");
    }

    private static string Normalize(string text)
        => string.Join(' ', text.Split(' ', StringSplitOptions.RemoveEmptyEntries));
}