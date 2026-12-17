using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Economy.Currencies;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты детерминированной модели курсов, спреда, комиссий, инфляции, связей и арбитража.</summary>
public sealed class ExchangeRateTests
{
    private const ulong Seed = 123456UL;

    private static CurrencyMarketContext Context(
        EconomyType economy = EconomyType.Industrial,
        FactionType faction = FactionType.EmpireOfDawn,
        int system = 3,
        long epochDay = 100,
        ulong station = 0)
    {
        return new CurrencyMarketContext
        {
            WorldSeed = Seed,
            SystemIndex = system,
            StationId = station,
            Economy = economy,
            Faction = faction,
            EpochDay = epochDay,
        };
    }

    [Fact]
    public void Quote_IsDeterministicForSameInputs()
    {
        CurrencyCatalog catalog = CurrencyCatalog.CreateForWorld(Seed);
        TradeNetwork links = TradeNetwork.CreateForWorld(Seed);
        CurrencyMarketContext context = Context();
        CurrencyRules rules = new();

        CurrencyResult<ExchangeQuote> first = ExchangeRateEngine.Quote(catalog, "CRD", "RLC", context, links, rules);
        CurrencyResult<ExchangeQuote> second = ExchangeRateEngine.Quote(
            catalog, "CRD", "RLC", context.Clone(), links.Clone(), rules.Clone());
        Assert.True(first.Success);
        Assert.True(second.Success);
        Assert.Equal(first.Value, second.Value);

        CurrencyResult<ExchangeQuote> otherSeed = ExchangeRateEngine.Quote(
            catalog, "CRD", "RLC", new CurrencyMarketContext
            {
                WorldSeed = 999UL,
                SystemIndex = context.SystemIndex,
                Economy = context.Economy,
                Faction = context.Faction,
                EpochDay = context.EpochDay,
            },
            links,
            rules);
        Assert.True(otherSeed.Success);
        Assert.NotEqual(first.Value!.MidRate, otherSeed.Value!.MidRate);
    }

    [Fact]
    public void Quote_SameCurrency_IsIdentity()
    {
        CurrencyCatalog catalog = CurrencyCatalog.CreateBase();
        CurrencyResult<ExchangeQuote> result = ExchangeRateEngine.Quote(
            catalog, "CRD", "CRD", Context(), rules: new CurrencyRules());
        Assert.True(result.Success);
        ExchangeQuote quote = result.Value!;
        Assert.Equal(1m, quote.MidRate);
        Assert.Equal(1m, quote.EffectiveRate);
        Assert.Equal(0, quote.SpreadBps);
        Assert.Equal(0, quote.FeeBps);
    }

    [Fact]
    public void Quote_FixedRates_UseOnlyBaseValues()
    {
        CurrencyCatalog catalog = CurrencyCatalog.CreateBase();
        CurrencyResult<ExchangeQuote> result = ExchangeRateEngine.Quote(
            catalog,
            "CRD",
            "RLC",
            Context(),
            sandboxFlags: CurrencySandboxFlags.FixedRates | CurrencySandboxFlags.FreeExchange | CurrencySandboxFlags.NoFees);
        Assert.True(result.Success);
        ExchangeQuote quote = result.Value!;
        Assert.Equal(0.0004m, quote.MidRate);
        Assert.Equal(0.0004m, quote.EffectiveRate);
        Assert.Equal(0, quote.SpreadBps);
        Assert.Equal(0, quote.FeeBps);
        Assert.Equal(10000, quote.ValueFromBps);
        Assert.Equal(10000, quote.ValueToBps);
        Assert.Equal(10000, quote.InflationFromBps);
        Assert.Equal(10000, quote.InflationToBps);

        CurrencyResult<ExchangeQuote> archicoin = ExchangeRateEngine.Quote(
            catalog,
            "CRD",
            "ARC",
            Context(),
            sandboxFlags: CurrencySandboxFlags.FixedRates | CurrencySandboxFlags.FreeExchange);
        Assert.True(archicoin.Success);
        Assert.Equal(0.00004m, archicoin.Value!.MidRate);
    }

    [Fact]
    public void EconomyDemand_ValuesRelicsInReligiousAndCrystalsInPirateEconomies()
    {
        CurrencyCatalog catalog = CurrencyCatalog.CreateBase();
        CurrencyResult<ExchangeQuote> industrial = ExchangeRateEngine.Quote(
            catalog, "CRD", "RLC", Context(EconomyType.Industrial), rules: new CurrencyRules());
        CurrencyResult<ExchangeQuote> religious = ExchangeRateEngine.Quote(
            catalog, "CRD", "RLC", Context(EconomyType.Religious), rules: new CurrencyRules());
        Assert.True(industrial.Success && religious.Success);
        Assert.True(religious.Value!.ValueToBps > industrial.Value!.ValueToBps);
        // В религиозной экономике реликвия дороже => за кредит дают меньше реликвий.
        Assert.True(religious.Value.EffectiveRate < industrial.Value.EffectiveRate);

        CurrencyResult<ExchangeQuote> crystalIndustrial = ExchangeRateEngine.Quote(
            catalog, "CRD", "DRK", Context(EconomyType.Industrial), rules: new CurrencyRules());
        CurrencyResult<ExchangeQuote> crystalPirate = ExchangeRateEngine.Quote(
            catalog, "CRD", "DRK", Context(EconomyType.Pirate, FactionType.VoidSyndicate), rules: new CurrencyRules());
        Assert.True(crystalIndustrial.Success && crystalPirate.Success);
        Assert.True(crystalPirate.Value!.ValueToBps > crystalIndustrial.Value!.ValueToBps);
        Assert.True(crystalPirate.Value.EffectiveRate < crystalIndustrial.Value.EffectiveRate);
    }

    [Fact]
    public void FactionCurrency_IsMoreExpensiveAtHomeFaction()
    {
        CurrencyCatalog catalog = CurrencyCatalog.CreateForWorld(Seed);
        CurrencyDefinition? home = null;
        foreach (CurrencyDefinition definition in catalog.Currencies)
        {
            if (definition.Kind == CurrencyKind.Faction && definition.IssuerFaction == FactionType.VoidSyndicate)
            {
                home = definition;
                break;
            }
        }

        Assert.NotNull(home);
        CurrencyResult<ExchangeQuote> atHome = ExchangeRateEngine.Quote(
            catalog, "CRD", home!.Code, Context(faction: FactionType.VoidSyndicate), rules: new CurrencyRules());
        CurrencyResult<ExchangeQuote> abroad = ExchangeRateEngine.Quote(
            catalog, "CRD", home.Code, Context(faction: FactionType.EmpireOfDawn), rules: new CurrencyRules());
        Assert.True(atHome.Success && abroad.Success);
        Assert.True(atHome.Value!.ValueToBps > abroad.Value!.ValueToBps);
        Assert.True(atHome.Value.EffectiveRate < abroad.Value.EffectiveRate);
    }

    [Fact]
    public void Inflation_ReducesCurrencyValueOverTime()
    {
        CurrencyCatalog catalog = CurrencyCatalog.CreateBase();
        CurrencyResult<ExchangeQuote> start = ExchangeRateEngine.Quote(
            catalog, "CRD", "ARC", Context(epochDay: 0), rules: new CurrencyRules());
        CurrencyResult<ExchangeQuote> later = ExchangeRateEngine.Quote(
            catalog, "CRD", "ARC", Context(epochDay: 3600), rules: new CurrencyRules());
        Assert.True(start.Success && later.Success);
        Assert.Equal(10000, start.Value!.InflationToBps);
        Assert.True(later.Value!.InflationToBps < start.Value.InflationToBps);
        Assert.True(later.Value.InflationToBps >= 5000);

        // Инфляция предсказуемо смещает курс: ARC дешевеет относительно кредита.
        CurrencyResult<ExchangeQuote> reverseStart = ExchangeRateEngine.Quote(
            catalog, "ARC", "CRD", Context(epochDay: 0), rules: new CurrencyRules());
        CurrencyResult<ExchangeQuote> reverseLater = ExchangeRateEngine.Quote(
            catalog, "ARC", "CRD", Context(epochDay: 3600), rules: new CurrencyRules());
        Assert.True(reverseStart.Success && reverseLater.Success);
        Assert.True(reverseLater.Value!.ValueFromBps < reverseStart.Value!.ValueFromBps);
    }

    [Fact]
    public void TradeLinks_LowerSpreadAndTariffsRaiseFee()
    {
        CurrencyCatalog catalog = CurrencyCatalog.CreateForWorld(Seed);
        CurrencyMarketContext context = Context();
        CurrencyResult<ExchangeQuote> withoutLinks = ExchangeRateEngine.Quote(
            catalog, "CRD", "RLC", context, rules: new CurrencyRules());
        var freeNetwork = new TradeNetwork();
        freeNetwork.Add(context.SystemIndex, 4, 8000, 0);
        freeNetwork.Add(context.SystemIndex, 5, 4000, 0);
        CurrencyResult<ExchangeQuote> withLinks = ExchangeRateEngine.Quote(
            catalog, "CRD", "RLC", context, freeNetwork, new CurrencyRules());
        Assert.True(withoutLinks.Success && withLinks.Success);
        Assert.True(withLinks.Value!.SpreadBps < withoutLinks.Value!.SpreadBps);
        Assert.Equal(12000, withLinks.Value.TradeVolumeBps);
        Assert.Equal(0, withLinks.Value.TariffBps);

        var tariffNetwork = new TradeNetwork();
        tariffNetwork.Add(context.SystemIndex, 4, 8000, 300);
        tariffNetwork.Add(context.SystemIndex, 5, 4000, 150);
        CurrencyResult<ExchangeQuote> withTariff = ExchangeRateEngine.Quote(
            catalog, "CRD", "RLC", context, tariffNetwork, new CurrencyRules());
        Assert.True(withTariff.Success);
        Assert.Equal(250, withTariff.Value!.TariffBps);
        Assert.True(withTariff.Value.FeeBps > withLinks.Value.FeeBps);
        // Пошлина влияет на комиссию, а не на рыночную стоимость валюты.
        Assert.Equal(withLinks.Value.ValueFromBps, withTariff.Value.ValueFromBps);
    }

    [Fact]
    public void SpreadAndFee_AreWithinRulesAndPositiveByDefault()
    {
        CurrencyCatalog catalog = CurrencyCatalog.CreateForWorld(Seed);
        CurrencyRules rules = new();
        for (int system = 0; system < 12; system++)
        {
            CurrencyResult<ExchangeQuote> result = ExchangeRateEngine.Quote(
                catalog, "CRD", "ARC", Context(system: system), rules: rules);
            Assert.True(result.Success);
            ExchangeQuote quote = result.Value!;
            Assert.InRange(quote.SpreadBps, rules.MinSpreadBps, rules.MaxSpreadBps);
            Assert.InRange(quote.FeeBps, 0, rules.MaxExchangeFeeBps);
            Assert.True(quote.EffectiveRate > 0m);
            Assert.True(quote.EffectiveRate < quote.MidRate);
        }
    }

    [Fact]
    public void NormalQuotes_AreArbitrageFree_RoundTripAndTriangle()
    {
        CurrencyCatalog catalog = CurrencyCatalog.CreateForWorld(Seed);
        TradeNetwork links = TradeNetwork.CreateForWorld(Seed);
        CurrencyMarketContext context = Context();
        CurrencyRules rules = new();

        ArbitrageCheck roundTrip = ArbitrageGuard.Check(catalog, "CRD", "RLC", context, links, rules);
        Assert.True(roundTrip.IsSafe, roundTrip.Reason);
        Assert.True(roundTrip.Multiplier < 1m);

        ArbitrageCheck triangle = ArbitrageGuard.CheckTriangle(catalog, "CRD", "RLC", "DRK", context, links, rules);
        Assert.True(triangle.IsSafe, triangle.Reason);
        Assert.True(triangle.Multiplier < 1m);

        // Песочница без спреда и комиссий не создаёт прибыли: множитель ровно 1 с допуском.
        ArbitrageCheck free = ArbitrageGuard.Check(
            catalog,
            "CRD",
            "RLC",
            context,
            links,
            rules,
            CurrencySandboxFlags.FreeExchange | CurrencySandboxFlags.FixedRates);
        Assert.True(free.IsSafe, free.Reason);
        Assert.InRange(free.Multiplier, 1m - ArbitrageGuard.Tolerance, 1m + ArbitrageGuard.Tolerance);
    }

    [Fact]
    public void ArbitrageGuard_FlagsFabricatedProfitableQuotes()
    {
        const string From = "AAA";
        const string To = "BBB";
        ExchangeQuote forward = new(
            From, To, 2m, 2m, 0, 0, 10000, 10000, 10000, 10000, 0, 0, EconomyType.Industrial, 0, 0, CurrencySandboxFlags.None);
        ExchangeQuote reverse = new(
            To, From, 1m, 1m, 0, 0, 10000, 10000, 10000, 10000, 0, 0, EconomyType.Industrial, 0, 0, CurrencySandboxFlags.None);
        ArbitrageCheck check = ArbitrageGuard.CheckQuotes(forward, reverse);
        Assert.False(check.IsSafe);
        Assert.Equal(2m, check.Multiplier);
        Assert.NotEmpty(check.Reason);
    }

    [Fact]
    public void Quote_RejectsBadInputsAndNonConvertibleCurrency()
    {
        CurrencyCatalog catalog = CurrencyCatalog.CreateForWorld(Seed);
        Assert.Equal(
            CurrencyErrorCode.InvalidCode,
            ExchangeRateEngine.Quote(catalog, " ", "CRD", Context()).Code);
        Assert.Equal(
            CurrencyErrorCode.UnknownCurrency,
            ExchangeRateEngine.Quote(catalog, "CRD", "ZZZ", Context()).Code);
        Assert.Equal(
            CurrencyErrorCode.UnknownCurrency,
            ExchangeRateEngine.Quote(catalog, "ZZZ", "CRD", Context()).Code);
        Assert.Equal(
            CurrencyErrorCode.InvalidContext,
            ExchangeRateEngine.Quote(catalog, "CRD", "RLC", Context(system: -1)).Code);
        Assert.Equal(
            CurrencyErrorCode.InvalidContext,
            ExchangeRateEngine.Quote(catalog, "CRD", "RLC", Context(epochDay: -5)).Code);
        Assert.Equal(
            CurrencyErrorCode.InvalidContext,
            ExchangeRateEngine.Quote(catalog, "CRD", "RLC", Context(economy: (EconomyType)99)).Code);
        Assert.Throws<ArgumentNullException>(() => ExchangeRateEngine.Quote(null!, "CRD", "RLC", Context()));
        Assert.Throws<ArgumentNullException>(() => ExchangeRateEngine.Quote(catalog, "CRD", "RLC", null!));

        var custom = new CurrencyCatalog();
        custom.Add(new CurrencyDefinition
        {
            Code = "CRD",
            Name = "Кредиты",
            Decimals = 2,
            Kind = CurrencyKind.Major,
            BaseCredits = 1m,
            IsConvertibleToCredits = true,
        });
        custom.Add(new CurrencyDefinition
        {
            Code = "CLS",
            Name = "Закрытая",
            Decimals = 0,
            Kind = CurrencyKind.Station,
            BaseCredits = 1m,
            IsConvertibleToCredits = false,
        });
        Assert.Equal(
            CurrencyErrorCode.CurrencyNotConvertible,
            ExchangeRateEngine.Quote(custom, "CRD", "CLS", Context()).Code);
    }

    [Fact]
    public void RateHistory_RecordsTrimsAndQueriesSnapshots()
    {
        CurrencyCatalog catalog = CurrencyCatalog.CreateBase();
        var service = new CurrencyExchangeService(catalog, Seed, tradeLinks: TradeNetwork.CreateForWorld(Seed));
        CurrencyMarketContext context = Context();

        CurrencyResult<ExchangeQuote> first = service.Quote("CRD", "RLC", context);
        Assert.True(first.Success);
        Assert.Equal(1, service.History.Count);
        RateSnapshot? latest = service.History.Latest("CRD", "RLC");
        Assert.NotNull(latest);
        Assert.Equal(1L, latest!.Sequence);
        Assert.Equal(first.Value!.MidRate, latest.MidRate);
        Assert.Equal(first.Value.EffectiveRate, latest.EffectiveRate);
        Assert.Equal(context.EpochDay, latest.EpochDay);
        Assert.Equal(context.SystemIndex, latest.SystemIndex);

        service.Quote("CRD", "RLC", Context(epochDay: 130));
        service.Quote("CRD", "RLC", Context(epochDay: 160));
        service.Quote("CRD", "DRK", Context(epochDay: 160));
        var series = service.History.Series("CRD", "RLC");
        Assert.Equal(3, series.Count);
        Assert.Equal(1L, series[0].Sequence);
        Assert.Equal(3L, series[2].Sequence);
        Assert.Equal(160L, service.History.Latest("CRD", "RLC")!.EpochDay);
        Assert.NotNull(service.History.Latest("CRD", "DRK"));
        Assert.Null(service.History.Latest("DRK", "RLC"));

        for (int i = 0; i < CurrencyLimits.MaxHistorySnapshots + 10; i++)
        {
            service.Quote("CRD", "CRD", context);
            ExchangeQuote fabricated = new(
                "CRD", "RLC", 1m + i, 1m + i, 50, 40, 10000, 10000, 10000, 10000, 0, i, EconomyType.Industrial, 0, 0,
                CurrencySandboxFlags.None);
            service.History.Add(fabricated);
        }

        Assert.Equal(CurrencyLimits.MaxHistorySnapshots, service.History.Count);
        Assert.True(service.History.Snapshots[^1].Sequence > CurrencyLimits.MaxHistorySnapshots);

        RateHistory copy = service.History.Clone();
        copy.Clear();
        Assert.Equal(CurrencyLimits.MaxHistorySnapshots, service.History.Count);
    }

    [Fact]
    public void TradeNetwork_ValidatesLinksAndClamps()
    {
        var network = new TradeNetwork();
        Assert.Throws<ArgumentNullException>(() => network.Add(null!));
        Assert.Throws<ArgumentException>(() => network.Add(1, 1));
        network.Add(new TradeLink { FromSystem = 2, ToSystem = 1, VolumeBps = 99999, TariffBps = -50 });
        Assert.Equal(10000, network.Links[0].VolumeBps);
        Assert.Equal(0, network.Links[0].TariffBps);
        Assert.Equal(10000, network.TotalVolumeBps(2));
        Assert.Equal(10000, network.TotalVolumeBps(1));
        Assert.Equal(0, network.TotalVolumeBps(7));
        Assert.Equal(0, network.WeightedTariffBps(7));
    }
}
