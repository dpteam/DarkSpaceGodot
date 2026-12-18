using System;
using DarkSpace.Core.Localization;
using Xunit;

namespace DarkSpace.Tests.Unit;

public sealed class LocalizationFormattingTests
{
    [Fact]
    public void FormatNumber_UsesLanguageSeparators_Deterministically()
    {
        Assert.Equal("1\u00A0234\u00A0567,50", LocalizationFormatter.FormatNumber(1234567.5m, GameLanguage.Ru, 2));
        Assert.Equal("1,234,567.50", LocalizationFormatter.FormatNumber(1234567.5m, GameLanguage.En, 2));
        Assert.Equal("1\u00A0234\u00A0567,50", LocalizationFormatter.FormatNumber(1234567.5m, GameLanguage.Lt, 2));
        Assert.Equal("1\u00A0234\u00A0567,50", LocalizationFormatter.FormatNumber(1234567.5m, GameLanguage.Pl, 2));

        Assert.Equal("-1\u00A0234,5", LocalizationFormatter.FormatNumber(-1234.5m, GameLanguage.Ru, 1));
        Assert.Equal("-1,234.5", LocalizationFormatter.FormatNumber(-1234.5m, GameLanguage.En, 1));
        Assert.Equal("999", LocalizationFormatter.FormatNumber(999m, GameLanguage.En));
        Assert.Equal("1\u00A0000", LocalizationFormatter.FormatNumber(1000m, GameLanguage.Pl));
        Assert.Equal(LocalizationFormatter.FormatNumber(42.125m, GameLanguage.Lt, 3),
            LocalizationFormatter.FormatNumber(42.125m, GameLanguage.Lt, 3));

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            LocalizationFormatter.FormatNumber(1m, GameLanguage.En, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            LocalizationFormatter.FormatNumber(1m, GameLanguage.En, LocalizationFormatter.MaxDecimalPlaces + 1));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            LocalizationFormatter.FormatNumber(1m, (GameLanguage)99));
    }

    [Fact]
    public void FormatCountAndPercent_UseLocalizedRules()
    {
        Assert.Equal("1\u00A0234", LocalizationFormatter.FormatCount(1234m, GameLanguage.Ru));
        Assert.Equal("1,234", LocalizationFormatter.FormatCount(1234m, GameLanguage.En));
        Assert.Equal("2,5", LocalizationFormatter.FormatCount(2.5m, GameLanguage.Ru));
        Assert.Equal("2.5", LocalizationFormatter.FormatCount(2.5m, GameLanguage.En));
        Assert.Equal("0", LocalizationFormatter.FormatCount(0m, GameLanguage.Pl));

        // Регрессия: масштаб decimal не делает число дробным — иначе форма единственного
        // числа печаталась как «1,0 корабль».
        Assert.Equal("1", LocalizationFormatter.FormatCount(1.0m, GameLanguage.Ru));
        Assert.Equal("10", LocalizationFormatter.FormatCount(10.00m, GameLanguage.En));
        Assert.Equal("1\u00A0234", LocalizationFormatter.FormatCount(1234.0m, GameLanguage.Ru));

        Assert.Equal("25,6\u00A0%", LocalizationFormatter.FormatPercent(0.256m, GameLanguage.Ru, 1));
        Assert.Equal("25%", LocalizationFormatter.FormatPercent(0.25m, GameLanguage.En));
        Assert.Equal("50\u00A0%", LocalizationFormatter.FormatPercent(0.5m, GameLanguage.Pl));
        Assert.Equal("12,5\u00A0%", LocalizationFormatter.FormatPercent(0.125m, GameLanguage.Lt, 1));
    }

    [Fact]
    public void FormatDate_AndDateTime_UseLanguagePatterns()
    {
        var date = new DateTime(2026, 12, 18, 9, 5, 0);
        Assert.Equal("18.12.2026", LocalizationFormatter.FormatDate(date, GameLanguage.Ru));
        Assert.Equal("12/18/2026", LocalizationFormatter.FormatDate(date, GameLanguage.En));
        Assert.Equal("2026-12-18", LocalizationFormatter.FormatDate(date, GameLanguage.Lt));
        Assert.Equal("18.12.2026", LocalizationFormatter.FormatDate(date, GameLanguage.Pl));

        Assert.Equal("18.12.2026 09:05", LocalizationFormatter.FormatDateTime(date, GameLanguage.Ru));
        Assert.Equal("12/18/2026 09:05", LocalizationFormatter.FormatDateTime(date, GameLanguage.En));
        Assert.Equal("2026-12-18 09:05", LocalizationFormatter.FormatDateTime(date, GameLanguage.Lt));
        Assert.Equal("18.12.2026 09:05", LocalizationFormatter.FormatDateTime(date, GameLanguage.Pl));
    }

    [Fact]
    public void FormatDateLong_AndMonthNames_UseGenitiveForms()
    {
        var date = new DateTime(2026, 12, 18);
        Assert.Equal("18 декабря 2026 г.", LocalizationFormatter.FormatDateLong(date, GameLanguage.Ru));
        Assert.Equal("December 18, 2026", LocalizationFormatter.FormatDateLong(date, GameLanguage.En));
        Assert.Equal("2026 m. gruodžio 18 d.", LocalizationFormatter.FormatDateLong(date, GameLanguage.Lt));
        Assert.Equal("18 grudnia 2026 r.", LocalizationFormatter.FormatDateLong(date, GameLanguage.Pl));

        Assert.Equal("декабря", LocalizationFormatter.GetMonthName(GameLanguage.Ru, 12, genitive: true));
        Assert.Equal("декабрь", LocalizationFormatter.GetMonthName(GameLanguage.Ru, 12, genitive: false));
        Assert.Equal("gruodžio", LocalizationFormatter.GetMonthName(GameLanguage.Lt, 12));
        Assert.Equal("gruodis", LocalizationFormatter.GetMonthName(GameLanguage.Lt, 12, genitive: false));
        Assert.Equal("grudnia", LocalizationFormatter.GetMonthName(GameLanguage.Pl, 12));
        Assert.Equal("grudzień", LocalizationFormatter.GetMonthName(GameLanguage.Pl, 12, genitive: false));
        Assert.Equal("December", LocalizationFormatter.GetMonthName(GameLanguage.En, 12));
        Assert.Equal("sausio", LocalizationFormatter.GetMonthName(GameLanguage.Lt, 1));
        Assert.Equal("stycznia", LocalizationFormatter.GetMonthName(GameLanguage.Pl, 1));

        Assert.Throws<ArgumentOutOfRangeException>(() => LocalizationFormatter.GetMonthName(GameLanguage.En, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => LocalizationFormatter.GetMonthName(GameLanguage.En, 13));
    }

    [Fact]
    public void FormatCurrency_UsesCreditsAndLanguageSymbols()
    {
        Assert.Equal("1\u00A0234,50 кр.", LocalizationFormatter.FormatCurrency(1234.5m, GameLanguage.Ru));
        Assert.Equal("1,234.50 CR", LocalizationFormatter.FormatCurrency(1234.5m, GameLanguage.En));
        Assert.Equal("1\u00A0234,50 kr.", LocalizationFormatter.FormatCurrency(1234.5m, GameLanguage.Lt));
        Assert.Equal("1\u00A0234,50 kr.", LocalizationFormatter.FormatCurrency(1234.5m, GameLanguage.Pl));
        Assert.Equal("-12 CR", LocalizationFormatter.FormatCurrency(-12m, GameLanguage.En, decimalPlaces: 0));
        Assert.Equal("1\u00A0234,50 кр.", LocalizationFormatter.FormatCurrency(
            1234.5m,
            GameLanguage.Ru,
            LocalizationCurrencies.Get("cr")));

        Assert.True(LocalizationCurrencies.TryGet("CR", out LocalizationCurrency credits));
        Assert.Equal("CR", credits.Code);
        Assert.Equal("кр.", credits.GetSymbol(GameLanguage.Ru));
        Assert.Null(credits.GetSymbol((GameLanguage)99));
        Assert.Throws<ArgumentException>(() => LocalizationCurrencies.Get("XX"));
    }
}
