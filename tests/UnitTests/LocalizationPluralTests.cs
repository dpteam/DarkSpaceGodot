using System;
using DarkSpace.Core.Localization;
using Xunit;

namespace DarkSpace.Tests.Unit;

public sealed class LocalizationPluralTests
{
    [Theory]
    [InlineData(0, PluralCategory.Many, PluralCategory.Other, PluralCategory.Other, PluralCategory.Many)]
    [InlineData(1, PluralCategory.One, PluralCategory.One, PluralCategory.One, PluralCategory.One)]
    [InlineData(2, PluralCategory.Few, PluralCategory.Other, PluralCategory.Few, PluralCategory.Few)]
    [InlineData(3, PluralCategory.Few, PluralCategory.Other, PluralCategory.Few, PluralCategory.Few)]
    [InlineData(4, PluralCategory.Few, PluralCategory.Other, PluralCategory.Few, PluralCategory.Few)]
    [InlineData(5, PluralCategory.Many, PluralCategory.Other, PluralCategory.Few, PluralCategory.Many)]
    [InlineData(9, PluralCategory.Many, PluralCategory.Other, PluralCategory.Few, PluralCategory.Many)]
    [InlineData(10, PluralCategory.Many, PluralCategory.Other, PluralCategory.Other, PluralCategory.Many)]
    [InlineData(11, PluralCategory.Many, PluralCategory.Other, PluralCategory.Other, PluralCategory.Many)]
    [InlineData(12, PluralCategory.Many, PluralCategory.Other, PluralCategory.Other, PluralCategory.Many)]
    [InlineData(14, PluralCategory.Many, PluralCategory.Other, PluralCategory.Other, PluralCategory.Many)]
    [InlineData(19, PluralCategory.Many, PluralCategory.Other, PluralCategory.Other, PluralCategory.Many)]
    [InlineData(20, PluralCategory.Many, PluralCategory.Other, PluralCategory.Other, PluralCategory.Many)]
    [InlineData(21, PluralCategory.One, PluralCategory.Other, PluralCategory.One, PluralCategory.Many)]
    [InlineData(22, PluralCategory.Few, PluralCategory.Other, PluralCategory.Few, PluralCategory.Few)]
    [InlineData(24, PluralCategory.Few, PluralCategory.Other, PluralCategory.Few, PluralCategory.Few)]
    [InlineData(25, PluralCategory.Many, PluralCategory.Other, PluralCategory.Few, PluralCategory.Many)]
    [InlineData(26, PluralCategory.Many, PluralCategory.Other, PluralCategory.Few, PluralCategory.Many)]
    [InlineData(30, PluralCategory.Many, PluralCategory.Other, PluralCategory.Other, PluralCategory.Many)]
    [InlineData(31, PluralCategory.One, PluralCategory.Other, PluralCategory.One, PluralCategory.Many)]
    [InlineData(101, PluralCategory.One, PluralCategory.Other, PluralCategory.One, PluralCategory.Many)]
    [InlineData(102, PluralCategory.Few, PluralCategory.Other, PluralCategory.Few, PluralCategory.Few)]
    [InlineData(111, PluralCategory.Many, PluralCategory.Other, PluralCategory.Other, PluralCategory.Many)]
    [InlineData(112, PluralCategory.Many, PluralCategory.Other, PluralCategory.Other, PluralCategory.Many)]
    [InlineData(121, PluralCategory.One, PluralCategory.Other, PluralCategory.One, PluralCategory.Many)]
    [InlineData(122, PluralCategory.Few, PluralCategory.Other, PluralCategory.Few, PluralCategory.Few)]
    public void PluralRules_MatchCldrTables(
        int count,
        PluralCategory ru,
        PluralCategory en,
        PluralCategory lt,
        PluralCategory pl)
    {
        Assert.Equal(ru, PluralRules.Select(GameLanguage.Ru, count));
        Assert.Equal(en, PluralRules.Select(GameLanguage.En, count));
        Assert.Equal(lt, PluralRules.Select(GameLanguage.Lt, count));
        Assert.Equal(pl, PluralRules.Select(GameLanguage.Pl, count));
    }

    [Fact]
    public void PluralRules_HandleFractionsAndNegativeNumbers()
    {
        Assert.Equal(PluralCategory.Other, PluralRules.Select(GameLanguage.Ru, 1.5m));
        Assert.Equal(PluralCategory.Other, PluralRules.Select(GameLanguage.En, 1.5m));
        Assert.Equal(PluralCategory.Many, PluralRules.Select(GameLanguage.Lt, 1.5m));
        Assert.Equal(PluralCategory.Other, PluralRules.Select(GameLanguage.Pl, 1.5m));

        Assert.Equal(PluralCategory.Other, PluralRules.Select(GameLanguage.Ru, 0.5m));
        Assert.Equal(PluralCategory.Many, PluralRules.Select(GameLanguage.Lt, 0.5m));
        Assert.Equal(PluralCategory.Other, PluralRules.Select(GameLanguage.Pl, 0.5m));

        Assert.Equal(PluralCategory.One, PluralRules.Select(GameLanguage.Ru, 1.0m));
        Assert.Equal(PluralCategory.One, PluralRules.Select(GameLanguage.En, 1.0m));
        Assert.Equal(PluralCategory.One, PluralRules.Select(GameLanguage.Pl, 1.0m));
        Assert.Equal(PluralCategory.One, PluralRules.Select(GameLanguage.Lt, 1.0m));

        Assert.Equal(PluralCategory.Few, PluralRules.Select(GameLanguage.Ru, -2m));
        Assert.Equal(PluralCategory.Other, PluralRules.Select(GameLanguage.En, -2m));
        Assert.Equal(PluralCategory.Few, PluralRules.Select(GameLanguage.Pl, -2m));
        Assert.Equal(PluralCategory.Few, PluralRules.Select(GameLanguage.Lt, -2m));
    }

    [Fact]
    public void PluralRules_SupportedCategories_ByLanguage()
    {
        Assert.Equal(new[] { PluralCategory.One, PluralCategory.Other },
            PluralRules.SupportedCategories(GameLanguage.En));
        Assert.Equal(
            new[] { PluralCategory.One, PluralCategory.Few, PluralCategory.Many, PluralCategory.Other },
            PluralRules.SupportedCategories(GameLanguage.Ru));
        Assert.True(PluralRules.IsCategorySupported(GameLanguage.Pl, PluralCategory.Many));
        Assert.False(PluralRules.IsCategorySupported(GameLanguage.En, PluralCategory.Few));
        Assert.False(PluralRules.IsCategorySupported(GameLanguage.En, (PluralCategory)99));
        Assert.Throws<ArgumentOutOfRangeException>(() => PluralRules.Select((GameLanguage)99, 1));
    }

    [Theory]
    [InlineData(1, "1 корабль")]
    [InlineData(2, "2 корабля")]
    [InlineData(5, "5 кораблей")]
    [InlineData(21, "21 корабль")]
    [InlineData(22, "22 корабля")]
    [InlineData(1.5, "1,5 корабля")]
    public void Service_GetPlural_RussianForms(double count, string expected)
    {
        var service = new LocalizationService(SampleLocalizationCatalog.Create(), GameLanguage.Ru);
        Assert.Equal(expected, service.GetPlural("hud.ships_count", (decimal)count));
    }

    [Fact]
    public void Service_GetPlural_AllLanguages_AndLocalizedCount()
    {
        var service = new LocalizationService(SampleLocalizationCatalog.Create(), GameLanguage.Ru);
        Assert.Equal("1\u00A0234 корабля", service.GetPlural("hud.ships_count", 1234));

        service.SetLanguage(GameLanguage.En);
        Assert.Equal("1 ship", service.GetPlural("hud.ships_count", 1));
        Assert.Equal("2 ships", service.GetPlural("hud.ships_count", 2));

        service.SetLanguage(GameLanguage.Lt);
        Assert.Equal("1 laivas", service.GetPlural("hud.ships_count", 1));
        Assert.Equal("2 laivai", service.GetPlural("hud.ships_count", 2));
        Assert.Equal("5 laivai", service.GetPlural("hud.ships_count", 5));
        Assert.Equal("10 laivų", service.GetPlural("hud.ships_count", 10));
        Assert.Equal("21 laivas", service.GetPlural("hud.ships_count", 21));
        Assert.Equal("1,5 laivo", service.GetPlural("hud.ships_count", 1.5m));

        service.SetLanguage(GameLanguage.Pl);
        Assert.Equal("1 statek", service.GetPlural("hud.ships_count", 1));
        Assert.Equal("2 statki", service.GetPlural("hud.ships_count", 2));
        Assert.Equal("5 statków", service.GetPlural("hud.ships_count", 5));
        Assert.Equal("21 statków", service.GetPlural("hud.ships_count", 21));
        Assert.Equal("22 statki", service.GetPlural("hud.ships_count", 22));
        Assert.Equal("1,5 statku", service.GetPlural("hud.ships_count", 1.5m));
    }

    [Fact]
    public void Service_GetPlural_IntegralDecimal_HasNoFractionDigits()
    {
        // Регрессия: 1.0m из decimal-арифметики печаталось как «1,0 корабль».
        var service = new LocalizationService(SampleLocalizationCatalog.Create(), GameLanguage.Ru);
        Assert.Equal("1 корабль", service.GetPlural("hud.ships_count", 1.0m));
        Assert.Equal("10 кораблей", service.GetPlural("hud.ships_count", 10.00m));
        Assert.Equal("1,5 корабля", service.GetPlural("hud.ships_count", 1.5m));
    }

    [Fact]
    public void Service_GetPlural_FallsBackToEnglishRules_AndOtherForm()
    {
        var builder = new LocalizationCatalogBuilder();
        builder.AddPlural("only.en", GameLanguage.En, PluralCategory.One, "{0} ship");
        builder.AddPlural("only.en", GameLanguage.En, PluralCategory.Other, "{0} ships");
        builder.AddPlural("partial.ru", GameLanguage.Ru, PluralCategory.Many, "{0} кораблей");
        builder.AddPlural("partial.ru", GameLanguage.Ru, PluralCategory.Other, "{0} корабля");
        builder.AddText("as.text", GameLanguage.En, "{0} items");
        builder.AddPlural("as.text", GameLanguage.Ru, PluralCategory.One, "{0} предмет");
        builder.AddPlural("as.text", GameLanguage.Ru, PluralCategory.Few, "{0} предмета");
        builder.AddPlural("as.text", GameLanguage.Ru, PluralCategory.Many, "{0} предметов");
        builder.AddPlural("as.text", GameLanguage.Ru, PluralCategory.Other, "{0} предмета");
        var service = new LocalizationService(builder.Build(), GameLanguage.Ru);

        Assert.Equal("1 ship", service.GetPlural("only.en", 1));
        Assert.Equal("2 ships", service.GetPlural("only.en", 2));

        // Few отсутствует — используется Other того же языка.
        Assert.Equal("2 корабля", service.GetPlural("partial.ru", 2));
        Assert.Equal("5 кораблей", service.GetPlural("partial.ru", 5));
        Assert.Equal(0, service.MissingKeys.Count);
    }

    [Fact]
    public void Service_GetPlural_SupportsExtraArguments_AndPluralFallback()
    {
        var builder = new LocalizationCatalogBuilder();
        builder.AddPlural("ui.items", GameLanguage.En, PluralCategory.One, "{0} item in {1}");
        builder.AddPlural("ui.items", GameLanguage.En, PluralCategory.Other, "{0} items in {1}");
        builder.AddPlural("ui.items", GameLanguage.Lt, PluralCategory.One, "{0} daiktas {1}");
        builder.AddPlural("ui.items", GameLanguage.Lt, PluralCategory.Few, "{0} daiktai {1}");
        builder.AddPlural("ui.items", GameLanguage.Lt, PluralCategory.Many, "{0} daikto {1}");
        builder.AddPlural("ui.items", GameLanguage.Lt, PluralCategory.Other, "{0} daiktų {1}");
        var service = new LocalizationService(builder.Build(), GameLanguage.Lt);

        Assert.Equal("3 daiktai sandėlyje", service.GetPlural("ui.items", 3, "sandėlyje"));
        Assert.Equal("10 daiktų sandėlyje", service.GetPlural("ui.items", 10, "sandėlyje"));

        service.SetLanguage(GameLanguage.Ru);
        Assert.Equal("2 items in hold", service.GetPlural("ui.items", 2, "hold"));

        Assert.Equal("[?missing.items]", service.GetPlural("missing.items", 2, "hold"));
        Assert.Contains(service.GetMissingKeys(),
            record => record is { Language: GameLanguage.Ru, Key: "missing.items", IsPlural: true });
    }
}
