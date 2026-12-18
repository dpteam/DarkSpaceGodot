using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using DarkSpace.Core.Localization;
using Xunit;

namespace DarkSpace.Tests.Unit;

public sealed class LocalizationCatalogTests
{
    [Fact]
    public void Languages_MetadataAndFallbackChain_AreCanonical()
    {
        Assert.Equal(new[] { GameLanguage.Ru, GameLanguage.En, GameLanguage.Lt, GameLanguage.Pl },
            LocalizationLanguages.All);
        Assert.Equal("ru", LocalizationLanguages.GetCode(GameLanguage.Ru));
        Assert.Equal("en", LocalizationLanguages.GetCode(GameLanguage.En));
        Assert.Equal("lt", LocalizationLanguages.GetCode(GameLanguage.Lt));
        Assert.Equal("pl", LocalizationLanguages.GetCode(GameLanguage.Pl));
        Assert.Equal(GameLanguage.En, LocalizationLanguages.DefaultLanguage);

        Assert.Equal(new[] { GameLanguage.Ru, GameLanguage.En },
            LocalizationLanguages.GetFallbackChain(GameLanguage.Ru));
        Assert.Equal(new[] { GameLanguage.Lt, GameLanguage.En },
            LocalizationLanguages.GetFallbackChain(GameLanguage.Lt));
        Assert.Equal(new[] { GameLanguage.Pl, GameLanguage.En },
            LocalizationLanguages.GetFallbackChain(GameLanguage.Pl));
        Assert.Equal(new[] { GameLanguage.En },
            LocalizationLanguages.GetFallbackChain(GameLanguage.En));

        Assert.True(LocalizationLanguages.TryParseCode(" PL ", out GameLanguage parsed));
        Assert.Equal(GameLanguage.Pl, parsed);
        Assert.False(LocalizationLanguages.TryParseCode("de", out _));
        Assert.Equal(GameLanguage.Ru, LocalizationLanguages.ParseCode("RU"));
    }

    [Fact]
    public void CatalogBuilder_SortsKeysOrdinal_AndValidatesInput()
    {
        var builder = new LocalizationCatalogBuilder();
        builder.AddText("menu.zeta", GameLanguage.En, "Zeta");
        builder.AddText("menu.alpha", GameLanguage.En, "Alpha");
        builder.AddText("hud.fuel", GameLanguage.En, "Fuel");
        LocalizationCatalog catalog = builder.Build();

        Assert.Equal(new[] { "hud.fuel", "menu.alpha", "menu.zeta" }, catalog.Keys);
        Assert.Equal(3, catalog.Count);
        Assert.True(catalog.ContainsKey("menu.alpha"));
        Assert.False(catalog.ContainsKey("menu.missing"));
        Assert.NotNull(catalog.GetEntry("hud.fuel"));

        Assert.Throws<ArgumentException>(() => builder.AddText("bad key", GameLanguage.En, "x"));
        Assert.Throws<ArgumentException>(() => builder.AddText("..bad", GameLanguage.En, "x"));
        Assert.Throws<ArgumentException>(() => builder.AddText("menu.ok", GameLanguage.En, " "));
        builder.AddText("menu.ok", GameLanguage.En, "x");
        Assert.Throws<ArgumentException>(() => builder.AddText("menu.ok", GameLanguage.En, "duplicate"));
        Assert.Throws<ArgumentException>(() =>
            builder.AddText("menu.ok", (GameLanguage)99, "x"));
        Assert.Throws<ArgumentException>(() =>
            builder.AddPlural("menu.ok", GameLanguage.En, PluralCategory.Few, "{0}"));
        Assert.Throws<ArgumentException>(() =>
            builder.AddText("menu.alpha", GameLanguage.En, "duplicate"));
        Assert.NotNull(catalog.GetEntry("menu.alpha"));
        Assert.Equal("Alpha", catalog.GetEntry("menu.alpha")!.GetText(GameLanguage.En));
    }

    [Fact]
    public void Service_FallbackChain_ResolvesMissingLanguageToEnglish()
    {
        var builder = new LocalizationCatalogBuilder();
        builder.AddText("menu.start", GameLanguage.En, "Start");
        builder.AddText("menu.start", GameLanguage.Ru, "Начать");
        builder.AddText("only.en", GameLanguage.En, "Only English");
        LocalizationCatalog catalog = builder.Build();

        var service = new LocalizationService(catalog, GameLanguage.Lt);
        Assert.Equal("Start", service.Get("menu.start"));
        Assert.Equal("Only English", service.Get("only.en"));
        Assert.Equal(0, service.MissingKeys.Count);

        service.SetLanguage(GameLanguage.Ru);
        Assert.Equal("Начать", service.Get("menu.start"));
        Assert.Equal("Only English", service.Get("only.en"));

        service.SetLanguage(GameLanguage.Pl);
        Assert.Equal("Start", service.Get("menu.start"));
        Assert.Equal("Only English", service.Get("only.en"));
    }

    [Fact]
    public void Service_MissingKey_ReturnsMarker_AndIsTrackedDeterministically()
    {
        var service = new LocalizationService(SampleLocalizationCatalog.Create(), GameLanguage.Ru);
        Assert.Equal("[?no.such.key]", service.Get("no.such.key"));
        Assert.Equal("[?no.such.key]", service.Get("no.such.key"));
        Assert.Equal("[?no.plural.key]", service.GetPlural("no.plural.key", 3));

        IReadOnlyList<MissingKeyRecord> missing = service.GetMissingKeys();
        Assert.Equal(2, missing.Count);
        Assert.Equal(new MissingKeyRecord(GameLanguage.Ru, "no.plural.key", true), missing[0]);
        Assert.Equal(new MissingKeyRecord(GameLanguage.Ru, "no.such.key", false), missing[1]);
        Assert.Equal(new MissingKeyRecord(GameLanguage.Ru, "no.such.key", false),
            service.MissingKeys.GetSnapshot()[1]);

        service.ClearMissingKeys();
        Assert.Empty(service.GetMissingKeys());
        Assert.Equal(0, service.MissingKeys.Count);
    }

    [Fact]
    public void Service_DoesNotFallbackToNonEnglishLanguage_WhenEnglishMissing()
    {
        var builder = new LocalizationCatalogBuilder();
        builder.AddText("only.ru", GameLanguage.Ru, "Только русский");
        var service = new LocalizationService(builder.Build(), GameLanguage.En);

        Assert.Equal("[?only.ru]", service.Get("only.ru"));
        Assert.Equal(new MissingKeyRecord(GameLanguage.En, "only.ru", false), Assert.Single(service.GetMissingKeys()));
    }

    [Fact]
    public void Service_TryMethods_DoNotRecordMissingKeys()
    {
        var service = new LocalizationService(SampleLocalizationCatalog.Create(), GameLanguage.Lt);
        Assert.True(service.TryGet("menu.start", out string value));
        Assert.Equal("Pradėti", value);
        Assert.True(service.TryGetPlural("hud.ships_count", 2, out string plural));
        Assert.Equal("{0} laivai", plural);
        Assert.False(service.TryGet("missing.key", out _));
        Assert.False(service.TryGetPlural("missing.key", 1, out _));
        Assert.Equal(0, service.MissingKeys.Count);
        Assert.Throws<ArgumentException>(() => service.Get(""));
        Assert.Throws<ArgumentNullException>(() => service.Get(null!));
    }

    [Fact]
    public void Service_GetFormatsArguments_WithInvariantCulture()
    {
        var service = new LocalizationService(SampleLocalizationCatalog.Create(), GameLanguage.Ru);
        Assert.Equal("Система Sol — Alpha", service.Get("system.arrived", "Sol", "Alpha"));
        Assert.Equal("Прибытие через 42 с.", service.Get("travel.eta", 42));

        service.SetLanguage(GameLanguage.Lt);
        Assert.Equal("Sistema Sol — Alpha", service.Get("system.arrived", "Sol", "Alpha"));
        Assert.Equal("Laivas: Keliautojas", service.Get("ship.name", "Keliautojas"));
    }

    [Fact]
    public void Service_BrokenTemplate_DoesNotThrowDuringRendering()
    {
        // Регрессия: каталог переводится сообществом и грузится из JSON — опечатка в скобках
        // или {1} без аргумента роняла UI FormatException прямо во время отрисовки.
        var builder = new LocalizationCatalogBuilder();
        builder.AddText("bad.index", GameLanguage.En, "{1} ships in {0}");
        builder.AddText("bad.brace", GameLanguage.En, "{0} ships }");
        var service = new LocalizationService(builder.Build(), GameLanguage.En);

        Assert.Equal("{1} ships in {0}", service.Get("bad.index", "hold"));
        Assert.Equal("{0} ships }", service.Get("bad.brace", 2));
    }

    [Fact]
    public void Service_ThreadSafeConcurrentLookup_AndCatalogSwap()
    {
        LocalizationCatalog sample = SampleLocalizationCatalog.Create();
        var service = new LocalizationService(sample, GameLanguage.Ru);

        Parallel.For(0, 2000, i =>
        {
            switch (i % 4)
            {
                case 0:
                    Assert.Equal("Начать", service.Get("menu.start"));
                    break;
                case 1:
                    Assert.Equal("2 корабля", service.GetPlural("hud.ships_count", 2));
                    break;
                case 2:
                    Assert.Equal("Система A — B", service.Get("system.arrived", "A", "B"));
                    break;
                default:
                    Assert.True(service.TryGet("guide.title", out string title));
                    Assert.Equal("Путеводитель", title);
                    break;
            }
        });

        Assert.Equal(0, service.MissingKeys.Count);

        var replacementBuilder = new LocalizationCatalogBuilder();
        replacementBuilder.AddText("menu.start", GameLanguage.Ru, "Старт");
        replacementBuilder.AddText("menu.start", GameLanguage.En, "Launch");
        service.SetCatalog(replacementBuilder.Build());
        Assert.Equal("Старт", service.Get("menu.start"));
        Assert.Same(service.Catalog, service.Catalog);
    }

    [Fact]
    public void MissingKeyTracker_IsThreadSafe_AndSortedDeterministically()
    {
        var tracker = new LocalizationMissingKeyTracker();
        Parallel.For(0, 1000, i =>
        {
            GameLanguage language = LocalizationLanguages.All[i % 4];
            tracker.Record(new MissingKeyRecord(language, "missing." + (i % 10), i % 2 == 0));
        });

        IReadOnlyList<MissingKeyRecord> snapshot = tracker.GetSnapshot();
        Assert.Equal(snapshot.Count, tracker.Count);
        Assert.True(tracker.Count > 0);
        List<MissingKeyRecord> expected = snapshot
            .OrderBy(record => (int)record.Language)
            .ThenBy(record => record.Key, StringComparer.Ordinal)
            .ThenBy(record => record.IsPlural)
            .ToList();
        Assert.Equal(expected, snapshot);
        Assert.Equal(snapshot.Count, snapshot.Distinct().Count());

        tracker.Clear();
        Assert.Equal(0, tracker.Count);
    }

    [Fact]
    public void Service_PseudoLocalization_TransformsWithoutBreakingPlaceholders()
    {
        var service = new LocalizationService(SampleLocalizationCatalog.Create(), GameLanguage.En);
        service.SetPseudoLocalized(true);
        Assert.True(service.PseudoLocalized);
        Assert.Equal("[Štáárt]", service.Get("menu.start"));
        Assert.Equal("[Šýýštéém Sol — Alpha]", service.Get("system.arrived", "Sol", "Alpha"));

        service.SetPseudoLocalized(false);
        Assert.False(service.PseudoLocalized);
        Assert.Equal("Start", service.Get("menu.start"));
    }
}
