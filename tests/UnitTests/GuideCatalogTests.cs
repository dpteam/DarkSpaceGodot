using System.Text.RegularExpressions;
using DarkSpace.Core.Guide;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты контента и валидации встроенного «Путеводителя».</summary>
public sealed class GuideCatalogTests
{
    private static readonly Regex KebabCase = new("^[a-z0-9]+(-[a-z0-9]+)*$", RegexOptions.Compiled);

    private static readonly string[] ExpectedSectionIds =
    {
        "how-to-read", "flight-and-run", "survival", "astronomy", "physics",
        "architect", "retro", "salvage", "dlc-and-future",
    };

    private static readonly string[] ExpectedSectionTitles =
    {
        "Как читать",
        "Смена и полёт",
        "Первые 30 дней",
        "Навигация по звёздам",
        "Законы пустоты",
        "Архитектор-16 о себе",
        "Ретро-ЭВМ и носители",
        "Салваж и ремёсла",
        "DLC и будущее",
    };

    private static IEnumerable<GuideEntry> AllEntries(GuideCatalog catalog)
        => catalog.Sections.SelectMany(section => section.Entries);

    private static GuideEntry ValidArticle(string id)
        => new(id, "Заголовок", GuideEntryKind.Article, new[] { "Строка один.", "Строка два." }, null, "Ист.: TEST · отдел пропаганды");

    private static GuideSection[] ValidSections()
        => new[]
        {
            new GuideSection("section-a", "Раздел А", new[] { ValidArticle("entry-a") }),
            new GuideSection("section-b", "Раздел Б", new[] { ValidArticle("entry-b") }),
            new GuideSection("section-c", "Раздел В", new[] { ValidArticle("entry-c") }),
        };

    [Fact]
    public void Validate_DefaultCatalog_IsClean()
    {
        IReadOnlyList<string> errors = GuideCatalog.Default.Validate();

        Assert.Empty(errors);
    }

    [Fact]
    public void DefaultCatalog_HasNineRequiredSectionsInOrder()
    {
        GuideCatalog catalog = GuideCatalog.Default;

        Assert.Equal(9, catalog.Sections.Count);
        Assert.Equal(ExpectedSectionIds, catalog.Sections.Select(section => section.Id).ToArray());
        Assert.Equal(ExpectedSectionTitles, catalog.Sections.Select(section => section.Title).ToArray());
    }

    [Fact]
    public void DefaultCatalog_EachSectionIsNonEmptyBalancedAndHasArticle()
    {
        GuideCatalog catalog = GuideCatalog.Default;

        foreach (GuideSection section in catalog.Sections)
        {
            Assert.NotEmpty(section.Entries);
            if (section.Id == "how-to-read")
            {
                Assert.InRange(section.Entries.Length, 2, 3);
            }
            else if (section.Id == "flight-and-run")
            {
                // Практический раздел «Смена и полёт»: 13 статей (клавиши, посадка и поверхность, автопилот,
                // фоторежим, станция, буфет/караоке/столы, смена и сводка, доска, рынок, меню/пауза, кооп,
                // редактор пилота, «Режим СДВГ»).
                Assert.InRange(section.Entries.Length, 5, 13);
            }
            else if (section.Id is "physics" or "dlc-and-future")
            {
                // Раздел планов и законов крупнее лорных: до 10 статей.
                Assert.InRange(section.Entries.Length, 5, 10);
            }
            else
            {
                Assert.InRange(section.Entries.Length, 5, 7);
            }

            Assert.Contains(section.Entries, entry => entry.Kind == GuideEntryKind.Article);
        }

        int total = catalog.Sections.Sum(section => section.Entries.Length);
        Assert.InRange(total, 60, 70);
    }

    [Fact]
    public void DefaultCatalog_IdsAreUniqueKebabCaseAndTitlesAreNonEmpty()
    {
        GuideCatalog catalog = GuideCatalog.Default;
        var sectionIds = new HashSet<string>(StringComparer.Ordinal);
        var entryIds = new HashSet<string>(StringComparer.Ordinal);

        foreach (GuideSection section in catalog.Sections)
        {
            Assert.False(string.IsNullOrWhiteSpace(section.Id));
            Assert.Matches(KebabCase, section.Id);
            Assert.True(sectionIds.Add(section.Id), $"Дублирующийся раздел: {section.Id}");
            Assert.False(string.IsNullOrWhiteSpace(section.Title));

            foreach (GuideEntry entry in section.Entries)
            {
                Assert.False(string.IsNullOrWhiteSpace(entry.Id));
                Assert.Matches(KebabCase, entry.Id);
                Assert.True(entryIds.Add(entry.Id), $"Дублирующаяся статья: {entry.Id}");
                Assert.False(string.IsNullOrWhiteSpace(entry.Title));
            }
        }

        Assert.Equal(catalog.Sections.Count, sectionIds.Count);
        Assert.Equal(AllEntries(catalog).Count(), entryIds.Count);
    }

    [Fact]
    public void DefaultCatalog_BodyLinesAreNonEmptyTrimmedAndWithinLimit()
    {
        // Проверка намеренно не опирается на Validate(): контракт длины строки проверяется напрямую.
        foreach (GuideEntry entry in AllEntries(GuideCatalog.Default))
        {
            Assert.NotNull(entry.Body);
            Assert.NotEmpty(entry.Body);

            foreach (string line in entry.Body)
            {
                Assert.False(string.IsNullOrWhiteSpace(line), $"Пустая строка в статье {entry.Id}");
                Assert.Equal(line, line.Trim());
                Assert.True(
                    line.Length <= GuideCatalog.MaxLineLength,
                    $"Статья {entry.Id}: строка длиной {line.Length} > {GuideCatalog.MaxLineLength}: «{line}»");
            }
        }
    }

    [Fact]
    public void DefaultCatalog_HasTeasersAndRedactedEntries()
    {
        GuideCatalog catalog = GuideCatalog.Default;
        GuideEntry[] all = AllEntries(catalog).ToArray();
        GuideEntry[] teasers = all.Where(entry => entry.Kind == GuideEntryKind.Teaser).ToArray();
        GuideEntry[] redacted = all.Where(entry => entry.Kind == GuideEntryKind.Redacted).ToArray();

        Assert.True(teasers.Length >= 2, $"Тизеров должно быть не меньше двух, найдено {teasers.Length}.");
        Assert.True(redacted.Length >= 2, $"Изъятых статей должно быть не меньше двух, найдено {redacted.Length}.");

        foreach (GuideEntry teaser in teasers)
        {
            Assert.False(string.IsNullOrWhiteSpace(teaser.DlcNote), $"Тизер {teaser.Id} без DlcNote.");
            Assert.False(string.IsNullOrWhiteSpace(teaser.Footer), $"Тизер {teaser.Id} без подписи.");
            Assert.Contains("ПРЕДЗАКАЗ", teaser.Footer!, StringComparison.Ordinal);
        }

        foreach (GuideEntry entry in redacted)
        {
            Assert.False(string.IsNullOrWhiteSpace(entry.Footer), $"Изъятая статья {entry.Id} без подписи.");
            Assert.StartsWith("[ ДАННЫЕ ИЗЪЯТЫ ]", entry.Body[0], StringComparison.Ordinal);
        }
    }

    [Fact]
    public void DefaultCatalog_EveryArticleHasSourceFooter()
    {
        GuideEntry[] articles = AllEntries(GuideCatalog.Default)
            .Where(entry => entry.Kind == GuideEntryKind.Article)
            .ToArray();

        Assert.NotEmpty(articles);
        foreach (GuideEntry article in articles)
        {
            Assert.False(string.IsNullOrWhiteSpace(article.Footer), $"Статья {article.Id} без подписи.");
            Assert.StartsWith("Ист.:", article.Footer!, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void DefaultCatalog_HasHiddenTeaserAndHiddenRedactedOutsideDlcSection()
    {
        GuideSection dlcSection = Assert.Single(GuideCatalog.Default.Sections, section => section.Id == "dlc-and-future");
        GuideSection[] otherSections = GuideCatalog.Default.Sections.Where(section => section.Id != "dlc-and-future").ToArray();

        Assert.True(dlcSection.Entries.Count(entry => entry.Kind == GuideEntryKind.Teaser) >= 2);
        Assert.Contains(dlcSection.Entries, entry => entry.Kind == GuideEntryKind.Redacted);
        Assert.Contains(otherSections.SelectMany(section => section.Entries), entry => entry.Kind == GuideEntryKind.Teaser);
        Assert.Contains(otherSections.SelectMany(section => section.Entries), entry => entry.Kind == GuideEntryKind.Redacted);
    }

    [Fact]
    public void FindEntry_ReturnsExistingEntryAndNullForMissing()
    {
        GuideCatalog catalog = GuideCatalog.Default;

        GuideEntry? zeroRule = catalog.FindEntry("zero-rule");
        Assert.NotNull(zeroRule);
        Assert.Equal("Правило нуля: не паникуй и не беги", zeroRule!.Title);
        Assert.Equal(GuideEntryKind.Article, zeroRule.Kind);

        GuideEntry? teaser = catalog.FindEntry("dlc-vacuum-acoustics");
        Assert.NotNull(teaser);
        Assert.Equal(GuideEntryKind.Teaser, teaser!.Kind);
        Assert.False(string.IsNullOrWhiteSpace(teaser.DlcNote));

        Assert.Null(catalog.FindEntry("no-such-entry"));
        Assert.Null(catalog.FindEntry(string.Empty));
        Assert.Null(catalog.FindEntry(null!));
    }

    [Theory]
    [InlineData("вакуум", "dlc-vacuum-acoustics")]
    [InlineData("ВАКУУМ", "dlc-vacuum-acoustics")]
    [InlineData("кошка", "tokenization-cat")]
    [InlineData("КОШКА", "tokenization-cat")]
    [InlineData("архитектор-32", "dlc-architect-32")]
    [InlineData("АРХИТЕКТОР-32", "dlc-architect-32")]
    [InlineData("бэклог", "backlog-is-empty")]
    [InlineData("УСТАВ", "charter-article-16")]
    public void Search_IsCaseInsensitiveAndFindsExpectedEntry(string query, string expectedId)
    {
        IReadOnlyList<GuideEntry> results = GuideCatalog.Default.Search(query);

        GuideEntry match = Assert.Single(results, entry => entry.Id == expectedId);
        Assert.Contains(query, match.Title, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Search_Dlc_ReturnsAllTeasersAndLowercaseMatches()
    {
        IReadOnlyList<GuideEntry> upper = GuideCatalog.Default.Search("DLC");
        IReadOnlyList<GuideEntry> lower = GuideCatalog.Default.Search("dlc");

        Assert.Equal(3, upper.Count);
        Assert.All(upper, entry => Assert.Equal(GuideEntryKind.Teaser, entry.Kind));
        Assert.Equal(
            upper.Select(entry => entry.Id).OrderBy(id => id, StringComparer.Ordinal),
            lower.Select(entry => entry.Id).OrderBy(id => id, StringComparer.Ordinal));
        Assert.Contains(upper, entry => entry.Id == "dlc-vacuum-acoustics");
        Assert.Contains(upper, entry => entry.Id == "dlc-planet-landing");
        Assert.Contains(upper, entry => entry.Id == "dlc-architect-32");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("абракадабра")]
    public void Search_EmptyOrUnknownQuery_ReturnsEmpty(string query)
    {
        Assert.Empty(GuideCatalog.Default.Search(query));
    }

    [Fact]
    public void Search_NullQuery_ReturnsEmpty()
    {
        Assert.Empty(GuideCatalog.Default.Search(null!));
    }

    [Theory]
    [InlineData("Правило нуля")]
    [InlineData("час размышлений")]
    [InlineData("сначала стабилизируй, потом улучшай")]
    [InlineData("считай всё")]
    [InlineData("три литра")]
    [InlineData("32 °C")]
    [InlineData("5 кубометров")]
    [InlineData("хлорная известь")]
    [InlineData("100 °C")]
    [InlineData("мизинец")]
    [InlineData("Полярной")]
    [InlineData("3 минуты 56 секунд")]
    [InlineData("-14,2 до +16,4")]
    [InlineData("47°")]
    [InlineData("4,26 миллиона")]
    [InlineData("15,7 млн")]
    [InlineData("5772")]
    [InlineData("Gaia BH1")]
    [InlineData("1560 световых лет")]
    [InlineData("дельта-v")]
    [InlineData("31 МДж")]
    [InlineData("99,9999999999999%")]
    [InlineData("8×10^13")]
    [InlineData("20 килотонн")]
    [InlineData("контрольной группы")]
    [InlineData("p < 0,05")]
    [InlineData("66 дней")]
    [InlineData("Intel 4004")]
    [InlineData("2300 транзисторов")]
    [InlineData("740 кГц")]
    [InlineData("4096 слов")]
    [InlineData("1600 тактов")]
    [InlineData("« кошка»")]
    [InlineData("Бегемот")]
    [InlineData("Дистилляция")]
    [InlineData("Top-p")]
    [InlineData("KV-кэш")]
    [InlineData("95,5 ГБ")]
    [InlineData("117 мс")]
    [InlineData("2400 токенов")]
    [InlineData("в 437 раз меньше")]
    [InlineData("MS-DOS")]
    [InlineData("10 КБ в минуту")]
    [InlineData("WAV")]
    [InlineData("ArVid")]
    [InlineData("1-2 ГБ")]
    [InlineData("Collapse OS")]
    [InlineData("Вирджил Дюпра")]
    [InlineData("306 образов дискет")]
    [InlineData("5402 файла")]
    [InlineData("FAT12")]
    [InlineData("1,44 МБ")]
    [InlineData("ISO 9660 Level 1")]
    [InlineData("8.3")]
    [InlineData("27 МГц")]
    [InlineData("26,995")]
    [InlineData("27,045")]
    [InlineData("канал 23")]
    [InlineData("156,8 МГц")]
    [InlineData("в 30 раз больше")]
    [InlineData("150-400 граммов")]
    [InlineData("распаяна навсегда")]
    [InlineData("не суши технику в СВЧ")]
    [InlineData("альфа-частицы")]
    [InlineData("три кучи")]
    [InlineData("64 клетки")]
    [InlineData("играем на интерес, не на вещи")]
    [InlineData("два пересказчика")]
    [InlineData("Бэклог пуст")]
    [InlineData("160 000 ламп")]
    [InlineData("400 ламп")]
    [InlineData("87 дней")]
    [InlineData("computer")]
    [InlineData("мошенник, шпион")]
    [InlineData("машинный корпус")]
    [InlineData("269 файлов")]
    [InlineData("180 132 строки")]
    [InlineData("колобками")]
    [InlineData("256 галактик")]
    [InlineData("QQ23")]
    [InlineData("3 кр./ед.")]
    [InlineData("0.75")]
    [InlineData("1.25")]
    [InlineData("геймпад")]
    [InlineData("удержанием 0.6 с")]
    [InlineData("20-30 минут")]
    [InlineData("Орден Хранителей")]
    [InlineData("Синдикат Пустоты")]
    [InlineData("Великий Архитектор")]
    [InlineData("281 474 976 712 644")]
    [InlineData("149 597 870.7")]
    [InlineData("6371 км")]
    [InlineData("0.0046505")]
    [InlineData("Каскадёр")]
    [InlineData("Автонавигация")]
    [InlineData("трёх каскадов")]
    [InlineData("ШЛЮЗ 3")]
    [InlineData("WASD")]
    [InlineData("квота 2500 кр")]
    [InlineData("Доставка")]
    [InlineData("Разведка")]
    [InlineData("Снабжение")]
    [InlineData("трюм")]
    [InlineData("0.1.0")]
    [InlineData("999 кр.")]
    [InlineData("ClassicElite")]
    [InlineData("Frontier6DOF")]
    [InlineData("F9")]
    [InlineData("пинг")]
    [InlineData("Сходка недели")]
    [InlineData("Печать признания")]
    [InlineData("Живая станция")]
    [InlineData("HRTF")]
    [InlineData("Проклятый тостер")]
    [InlineData("Торт особой важности")]
    [InlineData("Товарищ по грузу")]
    [InlineData("ЙЦУКЕН")]
    [InlineData("СТОЛ")]
    [InlineData("Что нового")]
    [InlineData("Скопировать диагностику")]
    [InlineData("«Чернильница»")]
    [InlineData("Диковинки космоса")]
    [InlineData("0.2.2")]
    [InlineData("крестик")]
    [InlineData("Атеист")]
    [InlineData("DPT")]
    [InlineData("СДВГ")]
    [InlineData("МИР")]
    [InlineData("Илья Anbernic")]
    [InlineData("RenderScale")]
    [InlineData("Land LOD")]
    [InlineData("K — интерьер")]
    [InlineData("Z — скан")]
    [InlineData("отменить заход")]
    [InlineData("Находки")]
    [InlineData("Рюкзак I")]
    [InlineData("I — рюкзак")]
    [InlineData("Фабрикатор")]
    [InlineData("быстрые слоты")]
    [InlineData("скафандр")]
    [InlineData("вылазк")]
    [InlineData("эвакуаци")]
    [InlineData("24 ячейки")]
    public void Content_CoversRequiredTopics(string keyword)
    {
        GuideCatalog catalog = GuideCatalog.Default;
        bool found = catalog.Sections.Any(section =>
            section.Title.Contains(keyword, StringComparison.OrdinalIgnoreCase)
            || section.Entries.Any(entry =>
                entry.Title.Contains(keyword, StringComparison.OrdinalIgnoreCase)
                || (entry.DlcNote?.Contains(keyword, StringComparison.OrdinalIgnoreCase) ?? false)
                || (entry.Footer?.Contains(keyword, StringComparison.OrdinalIgnoreCase) ?? false)
                || entry.Body.Any(line => line.Contains(keyword, StringComparison.OrdinalIgnoreCase))));

        Assert.True(found, $"В путеводителе не найден обязательный факт: «{keyword}».");
    }

    [Fact]
    public void Validate_AcceptsMinimalValidCatalog()
    {
        Assert.Empty(new GuideCatalog(ValidSections()).Validate());
    }

    [Fact]
    public void Validate_DetectsMalformedSectionAndEntryIds()
    {
        GuideSection[] badSection = ValidSections();
        badSection[0] = badSection[0] with { Id = "Bad_Section" };
        Assert.Contains(new GuideCatalog(badSection).Validate(), error => error.Contains("Некорректный идентификатор раздела", StringComparison.Ordinal));

        GuideSection[] badEntry = ValidSections();
        badEntry[1] = new GuideSection("section-b", "Раздел Б", new[] { ValidArticle("Bad Entry") });
        Assert.Contains(new GuideCatalog(badEntry).Validate(), error => error.Contains("Некорректный идентификатор статьи", StringComparison.Ordinal));

        GuideSection[] emptyId = ValidSections();
        emptyId[2] = new GuideSection("section-c", "Раздел В", new[] { ValidArticle("-entry") });
        Assert.NotEmpty(new GuideCatalog(emptyId).Validate());
    }

    [Fact]
    public void Validate_DetectsDuplicateSectionAndEntryIds()
    {
        GuideSection[] duplicateSection = ValidSections();
        duplicateSection[2] = duplicateSection[2] with { Id = "section-a" };
        Assert.Contains(new GuideCatalog(duplicateSection).Validate(), error => error.Contains("Дублирующийся идентификатор раздела", StringComparison.Ordinal));

        GuideSection[] duplicateEntry = ValidSections();
        duplicateEntry[1] = new GuideSection("section-b", "Раздел Б", new[] { ValidArticle("entry-a") });
        Assert.Contains(new GuideCatalog(duplicateEntry).Validate(), error => error.Contains("Дублирующийся идентификатор статьи", StringComparison.Ordinal));
    }

    [Fact]
    public void Validate_DetectsEmptyBodyBlankLineAndMissingBody()
    {
        GuideSection[] emptyBody = ValidSections();
        emptyBody[0] = new GuideSection(
            "section-a",
            "Раздел А",
            new[] { new GuideEntry("entry-a", "Заголовок", GuideEntryKind.Article, Array.Empty<string>(), null, "Ист.: TEST") });
        Assert.Contains(new GuideCatalog(emptyBody).Validate(), error => error.Contains("без текста", StringComparison.Ordinal));

        GuideSection[] blankLine = ValidSections();
        blankLine[0] = new GuideSection(
            "section-a",
            "Раздел А",
            new[] { new GuideEntry("entry-a", "Заголовок", GuideEntryKind.Article, new[] { "Строка один.", "   " }, null, "Ист.: TEST") });
        Assert.Contains(new GuideCatalog(blankLine).Validate(), error => error.Contains("пустой абзац", StringComparison.Ordinal));

        GuideSection[] nullBody = ValidSections();
        nullBody[0] = new GuideSection(
            "section-a",
            "Раздел А",
            new[] { new GuideEntry("entry-a", "Заголовок", GuideEntryKind.Article, null!, null, "Ист.: TEST") });
        Assert.Contains(new GuideCatalog(nullBody).Validate(), error => error.Contains("без текста", StringComparison.Ordinal));
    }

    [Fact]
    public void Validate_DetectsTooLongLineAndAcceptsExactLimit()
    {
        GuideSection[] tooLong = ValidSections();
        tooLong[0] = new GuideSection(
            "section-a",
            "Раздел А",
            new[]
            {
                new GuideEntry(
                    "entry-a",
                    "Заголовок",
                    GuideEntryKind.Article,
                    new[] { new string('а', GuideCatalog.MaxLineLength + 1) },
                    null,
                    "Ист.: TEST"),
            });
        IReadOnlyList<string> errors = new GuideCatalog(tooLong).Validate();
        Assert.Contains(errors, error => error.Contains("длиннее 64", StringComparison.Ordinal));

        GuideSection[] exactLimit = ValidSections();
        exactLimit[0] = new GuideSection(
            "section-a",
            "Раздел А",
            new[]
            {
                new GuideEntry(
                    "entry-a",
                    "Заголовок",
                    GuideEntryKind.Article,
                    new[] { new string('а', GuideCatalog.MaxLineLength) },
                    null,
                    "Ист.: TEST"),
            });
        Assert.Empty(new GuideCatalog(exactLimit).Validate());
    }

    [Fact]
    public void Validate_DetectsTeaserWithoutDlcNoteOrWithBlankNote()
    {
        GuideSection[] nullNote = ValidSections();
        nullNote[0] = new GuideSection(
            "section-a",
            "Раздел А",
            new[] { new GuideEntry("entry-a", "Тизер", GuideEntryKind.Teaser, new[] { "Текст тизера." }, null, "[ ПРЕДЗАКАЗ ]") });
        Assert.Contains(new GuideCatalog(nullNote).Validate(), error => error.Contains("DlcNote", StringComparison.Ordinal));

        GuideSection[] blankNote = ValidSections();
        blankNote[0] = new GuideSection(
            "section-a",
            "Раздел А",
            new[] { new GuideEntry("entry-a", "Тизер", GuideEntryKind.Teaser, new[] { "Текст тизера." }, "   ", "[ ПРЕДЗАКАЗ ]") });
        Assert.Contains(new GuideCatalog(blankNote).Validate(), error => error.Contains("DlcNote", StringComparison.Ordinal));

        GuideSection[] validTeaser = ValidSections();
        validTeaser[0] = new GuideSection(
            "section-a",
            "Раздел А",
            new[] { new GuideEntry("entry-a", "Тизер", GuideEntryKind.Teaser, new[] { "Текст тизера." }, "DLC «Тест» — 999 кр.", "[ ПРЕДЗАКАЗ ]") });
        Assert.Empty(new GuideCatalog(validTeaser).Validate());
    }

    [Fact]
    public void Validate_DetectsEmptySectionAndEmptyTitle()
    {
        GuideSection[] emptySection = ValidSections();
        emptySection[1] = new GuideSection("section-b", "Раздел Б", Array.Empty<GuideEntry>());
        Assert.Contains(new GuideCatalog(emptySection).Validate(), error => error.Contains("пуст", StringComparison.Ordinal));

        GuideSection[] nullEntries = ValidSections();
        nullEntries[1] = new GuideSection("section-b", "Раздел Б", null!);
        Assert.Contains(new GuideCatalog(nullEntries).Validate(), error => error.Contains("пуст", StringComparison.Ordinal));

        GuideSection[] emptyTitle = ValidSections();
        emptyTitle[0] = new GuideSection("section-a", "   ", new[] { ValidArticle("entry-a") });
        Assert.Contains(new GuideCatalog(emptyTitle).Validate(), error => error.Contains("без названия", StringComparison.Ordinal));

        GuideSection[] emptyEntryTitle = ValidSections();
        emptyEntryTitle[0] = new GuideSection(
            "section-a",
            "Раздел А",
            new[] { new GuideEntry("entry-a", " ", GuideEntryKind.Article, new[] { "Строка." }, null, "Ист.: TEST") });
        Assert.Contains(new GuideCatalog(emptyEntryTitle).Validate(), error => error.Contains("без заголовка", StringComparison.Ordinal));
    }

    [Fact]
    public void Validate_DetectsTooFewSections()
    {
        GuideCatalog catalog = new(new[] { new GuideSection("only-one", "Единственный", new[] { ValidArticle("entry-a") }) });

        Assert.Contains(catalog.Validate(), error => error.Contains("не менее трёх", StringComparison.Ordinal));
    }

    [Fact]
    public void BrokenCatalog_EveryCaseProducesAtLeastOneError()
    {
        GuideSection[] broken = ValidSections();
        broken[0] = broken[0] with { Id = "Bad Id" };
        broken[1] = new GuideSection("section-b", "Раздел Б", Array.Empty<GuideEntry>());
        broken[2] = new GuideSection(
            "section-c",
            "Раздел В",
            new[]
            {
                new GuideEntry(
                    "entry-c",
                    "Тизер",
                    GuideEntryKind.Teaser,
                    new[] { new string('я', 100) },
                    null,
                    null),
            });

        IReadOnlyList<string> errors = new GuideCatalog(broken).Validate();

        Assert.True(errors.Count >= 4, $"Ожидалось несколько ошибок, получено {errors.Count}.");
    }
}
