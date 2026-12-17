using System;
using System.Collections.Generic;
using System.Text;
using DarkSpace.Core.Data;
using DarkSpace.Core.Economy.Currencies;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты каталога валют, локальных валют мира и детерминизма генерации.</summary>
public sealed class CurrencyCatalogTests
{
    private static string Describe(CurrencyCatalog catalog)
    {
        var builder = new StringBuilder();
        for (int i = 0; i < catalog.Count; i++)
        {
            CurrencyDefinition definition = catalog.Currencies[i];
            builder.Append(definition.Code).Append('|')
                .Append(definition.NumericId).Append('|')
                .Append(definition.Name).Append('|')
                .Append(definition.Symbol).Append('|')
                .Append(definition.Decimals).Append('|')
                .Append(definition.Kind).Append('|')
                .Append(definition.IssuerFaction?.ToString() ?? "-").Append('|')
                .Append(definition.IssuerSystem).Append('|')
                .Append(definition.IssuerStation).Append('|')
                .Append(definition.BaseCredits.ToString(System.Globalization.CultureInfo.InvariantCulture)).Append('|')
                .Append(definition.AnnualInflationBps).Append('|')
                .Append(definition.IsConvertibleToCredits).Append('|')
                .Append(definition.AcceptedBySectants).Append('\n');
        }

        return builder.ToString();
    }

    [Fact]
    public void BaseCatalog_ContainsCreditsRelicsDarkCrystalsAndArchicoin()
    {
        CurrencyCatalog catalog = CurrencyCatalog.CreateBase();
        Assert.Equal(4, catalog.Count);

        CurrencyDefinition? credits = catalog.Find("CRD");
        Assert.NotNull(credits);
        Assert.Equal(CurrencyKind.Major, credits!.Kind);
        Assert.Equal(2, credits.Decimals);
        Assert.Equal(1m, credits.BaseCredits);
        Assert.True(credits.IsConvertibleToCredits);
        Assert.Equal("CRD", credits.Code);
        Assert.NotEmpty(credits.Symbol);
        Assert.NotEmpty(credits.Name);

        CurrencyDefinition? relics = catalog.Find("rlc");
        Assert.NotNull(relics);
        Assert.Equal(CurrencyKind.Relic, relics!.Kind);
        Assert.Equal(FactionType.OrderOfKeepers, relics.IssuerFaction);
        Assert.Equal(2500m, relics.BaseCredits);

        CurrencyDefinition? crystals = catalog.Find("DRK");
        Assert.NotNull(crystals);
        Assert.Equal(CurrencyKind.Crystal, crystals!.Kind);
        Assert.Equal(1200m, crystals.BaseCredits);

        CurrencyDefinition? archicoin = catalog.Find("ARC");
        Assert.NotNull(archicoin);
        Assert.Equal(CurrencyKind.Crypto, archicoin!.Kind);
        Assert.Equal(8, archicoin.Decimals);
        Assert.True(archicoin.AcceptedBySectants);
        Assert.Equal(CurrencyCatalog.ArchicoinCode, archicoin.Code);
    }

    [Fact]
    public void WorldCatalog_SameSeed_IsIdenticalAndDifferentSeedDiffers()
    {
        CurrencyCatalog first = CurrencyCatalog.CreateForWorld(42UL);
        CurrencyCatalog second = CurrencyCatalog.CreateForWorld(42UL);
        CurrencyCatalog other = CurrencyCatalog.CreateForWorld(43UL);

        Assert.Equal(20, first.Count);
        Assert.Equal(Describe(first), Describe(second));
        Assert.NotEqual(Describe(first), Describe(other));
        Assert.Equal(CurrencyCatalog.CreditsCode, first.Currencies[0].Code);
        Assert.Equal(CurrencyCatalog.RelicsCode, first.Currencies[1].Code);
        Assert.Equal(CurrencyCatalog.DarkCrystalsCode, first.Currencies[2].Code);
        Assert.Equal(CurrencyCatalog.ArchicoinCode, first.Currencies[3].Code);
    }

    [Fact]
    public void WorldCatalog_ProducesUniqueValidFactionStationAndLocalCurrencies()
    {
        CurrencyCatalog catalog = CurrencyCatalog.CreateForWorld(123456UL);
        var codes = new HashSet<string>(StringComparer.Ordinal);
        int factions = 0;
        int stations = 0;
        int locals = 0;
        int nonConvertible = 0;
        foreach (CurrencyDefinition definition in catalog.Currencies)
        {
            Assert.True(CurrencyDefinition.IsValidCode(definition.Code), definition.Code);
            Assert.True(codes.Add(definition.Code), "Дублирующийся код " + definition.Code);
            Assert.InRange(definition.Decimals, 0, CurrencyLimits.MaxDecimals);
            Assert.True(definition.BaseCredits >= 0.000001m);
            Assert.NotEmpty(definition.Name);
            Assert.NotEmpty(definition.Symbol);
            Assert.InRange(definition.AnnualInflationBps, 0, 100_000);
            switch (definition.Kind)
            {
                case CurrencyKind.Faction:
                    factions++;
                    Assert.NotNull(definition.IssuerFaction);
                    break;
                case CurrencyKind.Station:
                    stations++;
                    Assert.NotNull(definition.IssuerFaction);
                    Assert.True(definition.IssuerStation > 0);
                    break;
                case CurrencyKind.Local:
                    locals++;
                    Assert.Null(definition.IssuerFaction);
                    Assert.True(definition.IssuerSystem >= 0);
                    break;
            }

            if (!definition.IsConvertibleToCredits)
            {
                nonConvertible++;
            }
        }

        Assert.Equal(4, factions);
        Assert.Equal(8, stations);
        Assert.Equal(4, locals);
        Assert.Equal(20, catalog.Count);
        Assert.True(nonConvertible >= 1, "Ожидалась хотя бы одна замкнутая станционная валюта.");
    }

    [Fact]
    public void Catalog_AddRejectsDuplicatesAndBadCodes()
    {
        var catalog = new CurrencyCatalog();
        catalog.Add(new CurrencyDefinition { Code = "abc", Name = "Тест", Kind = CurrencyKind.Local, Decimals = 2 });
        Assert.NotNull(catalog.Find("ABC"));
        Assert.NotNull(catalog.Find(" abc "));

        Assert.Throws<ArgumentException>(() => catalog.Add(new CurrencyDefinition { Code = "ABC", Name = "Дубль" }));
        Assert.Throws<ArgumentException>(() => catalog.Add(new CurrencyDefinition { Code = "A", Name = "Короткий" }));
        Assert.Throws<ArgumentException>(() => catalog.Add(new CurrencyDefinition { Code = "ПЛОХО", Name = "Кириллица" }));
        Assert.Throws<ArgumentException>(() => catalog.Add(new CurrencyDefinition { Code = "TOO-LONG-CODE", Name = "Длинный" }));
        Assert.Throws<ArgumentNullException>(() => catalog.Add(null!));
    }

    [Fact]
    public void Catalog_Clone_IsIndependent()
    {
        CurrencyCatalog original = CurrencyCatalog.CreateBase();
        CurrencyCatalog copy = original.Clone();
        copy.Find("CRD")!.BaseCredits = 99m;
        Assert.Equal(1m, original.Find("CRD")!.BaseCredits);
        Assert.Equal(99m, copy.Find("CRD")!.BaseCredits);
    }

    [Fact]
    public void Definition_Format_UsesCurrencyPrecision()
    {
        CurrencyDefinition credits = CurrencyCatalog.CreateBase().Find("CRD")!;
        Assert.Equal("12.34 ₡", credits.Format(1234));
        CurrencyDefinition relics = CurrencyCatalog.CreateBase().Find("RLC")!;
        Assert.Equal("5 ✦", relics.Format(5));
        CurrencyDefinition archicoin = CurrencyCatalog.CreateBase().Find("ARC")!;
        Assert.Equal("1.00000000 ⧫", archicoin.Format(100_000_000));
    }
}
