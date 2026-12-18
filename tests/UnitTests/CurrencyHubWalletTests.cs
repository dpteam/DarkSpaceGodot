using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Economy.Currencies;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты валютного кошелька хаба: привязка к кредитам игры, обмен через сервис,
/// отказы (недостаточно средств, лимиты, режимы), сохранение журнала и курсы станций.
/// </summary>
public sealed class CurrencyHubWalletTests
{
    private const ulong WorldSeed = 0x0DA2C0FFEEUL;
    private const long StartCreditsMinor = 5_000_000L;

    [Fact]
    public void Create_BindsGameCreditsToWallet_AndKeepsLedgerValid()
    {
        HubCurrencySession session = NewSession();

        Assert.Equal(StartCreditsMinor, session.CreditsMinor);
        Assert.Equal(StartCreditsMinor, session.Wallet.GetBalance(CurrencyCatalog.CreditsCode));
        Assert.Single(session.Wallet.Ledger);
        Assert.Equal(WalletLedgerEntryKind.Grant, session.Wallet.Ledger[0].Kind);
        Assert.True(session.Wallet.VerifyLedger());
        Assert.True(session.VerifyIntegrity(out string issue));
        Assert.Equal(string.Empty, issue);
    }

    [Fact]
    public void TrySetCredits_TracksGameWalletWithoutBreakingLedger()
    {
        HubCurrencySession session = NewSession();

        Assert.True(session.TrySetCredits(25_000L, 3L, out string spendError));
        Assert.Equal(string.Empty, spendError);
        Assert.Equal(25_000L, session.CreditsMinor);
        Assert.True(session.Wallet.VerifyLedger());
        Assert.Equal(WalletLedgerEntryKind.TransferOut, session.Wallet.Ledger[^1].Kind);
        CurrencyWallet? till = session.State.FindWallet(HubCurrencySession.StationTillWalletId);
        Assert.NotNull(till);
        Assert.Equal(StartCreditsMinor - 25_000L, till!.GetBalance(CurrencyCatalog.CreditsCode));

        Assert.True(session.TrySetCredits(40_000L, 4L, out _));
        Assert.Equal(40_000L, session.CreditsMinor);
        Assert.Equal(WalletLedgerEntryKind.Grant, session.Wallet.Ledger[^1].Kind);
        Assert.True(session.Wallet.VerifyLedger());
    }

    [Fact]
    public void TrySetCredits_RejectsInvalidBalances()
    {
        HubCurrencySession session = NewSession();

        Assert.False(session.TrySetCredits(-1L, 0L, out string negative));
        Assert.NotEqual(string.Empty, negative);
        Assert.Equal(StartCreditsMinor, session.CreditsMinor);

        Assert.False(session.TrySetCredits(CurrencyLimits.MaxAmountMinor + 1L, 0L, out string tooLarge));
        Assert.NotEqual(string.Empty, tooLarge);
        Assert.Equal(StartCreditsMinor, session.CreditsMinor);
        Assert.True(session.Wallet.VerifyLedger());
    }

    [Fact]
    public void Exchange_SpendsCreditsAndCreditsTargetCurrency()
    {
        HubCurrencySession session = NewSession();
        string target = FirstConvertibleCurrency(session, CurrencyCatalog.CreditsCode);
        CurrencyMarketContext context = StationContext(session);

        CurrencyResult<ExchangeReceipt> result = session.ExchangeCurrency(
            CurrencyCatalog.CreditsCode,
            target,
            10_000L,
            context);

        Assert.True(result.Success, result.Message);
        ExchangeReceipt receipt = Assert.IsType<ExchangeReceipt>(result.Value);
        Assert.Equal(CurrencyCatalog.CreditsCode, receipt.FromCurrency);
        Assert.Equal(target, receipt.ToCurrency);
        Assert.Equal(10_000L, receipt.FromAmountMinor);
        Assert.True(receipt.NetToMinor > 0L);
        Assert.Equal(StartCreditsMinor - 10_000L, session.CreditsMinor);
        Assert.Equal(receipt.NetToMinor, session.Wallet.GetBalance(target));
        Assert.Equal(WalletLedgerEntryKind.Exchange, session.Wallet.Ledger[^1].Kind);
        Assert.True(session.Wallet.VerifyLedger());
        Assert.True(session.VerifyIntegrity(out _));
        Assert.Equal(1, session.History.Count);
    }

    [Fact]
    public void Exchange_DeniesInsufficientFundsWithoutMutatingWallet()
    {
        HubCurrencySession session = NewSession();
        string target = FirstConvertibleCurrency(session, CurrencyCatalog.CreditsCode);
        int ledgerBefore = session.Wallet.Ledger.Count;

        CurrencyResult<ExchangeReceipt> result = session.ExchangeCurrency(
            CurrencyCatalog.CreditsCode,
            target,
            StartCreditsMinor + 1L,
            StationContext(session));

        Assert.False(result.Success);
        Assert.Equal(CurrencyErrorCode.InsufficientFunds, result.Code);
        Assert.Equal(StartCreditsMinor, session.CreditsMinor);
        Assert.Equal(0L, session.Wallet.GetBalance(target));
        Assert.Equal(ledgerBefore, session.Wallet.Ledger.Count);
    }

    [Fact]
    public void Exchange_DeniesInvalidTrades()
    {
        HubCurrencySession session = NewSession();
        CurrencyMarketContext context = StationContext(session);
        string target = FirstConvertibleCurrency(session, CurrencyCatalog.CreditsCode);

        CurrencyResult<ExchangeReceipt> same = session.ExchangeCurrency(
            CurrencyCatalog.CreditsCode,
            CurrencyCatalog.CreditsCode,
            1_000L,
            context);
        Assert.False(same.Success);
        Assert.Equal(CurrencyErrorCode.SameCurrency, same.Code);

        CurrencyResult<ExchangeReceipt> zero = session.ExchangeCurrency(
            CurrencyCatalog.CreditsCode,
            target,
            0L,
            context);
        Assert.False(zero.Success);
        Assert.Equal(CurrencyErrorCode.InvalidAmount, zero.Code);

        CurrencyResult<ExchangeReceipt> unknown = session.ExchangeCurrency(
            CurrencyCatalog.CreditsCode,
            "ZZZZ",
            1_000L,
            context);
        Assert.False(unknown.Success);
        Assert.Equal(CurrencyErrorCode.UnknownCurrency, unknown.Code);

        Assert.Equal(StartCreditsMinor, session.CreditsMinor);
        Assert.Equal(0, session.History.Count);
    }

    [Fact]
    public void Exchange_DeniesAmountAboveStationLimit()
    {
        HubCurrencySession session = NewSession();
        string target = FirstConvertibleCurrency(session, CurrencyCatalog.CreditsCode);
        session.Service.Rules.MaxExchangeMinor = 1_000L;

        CurrencyResult<ExchangeReceipt> result = session.ExchangeCurrency(
            CurrencyCatalog.CreditsCode,
            target,
            2_000L,
            StationContext(session));

        Assert.False(result.Success);
        Assert.Equal(CurrencyErrorCode.AmountTooLarge, result.Code);
        Assert.Equal(StartCreditsMinor, session.CreditsMinor);
    }

    [Fact]
    public void Exchange_DeniesSandboxMismatch()
    {
        HubCurrencySession session = NewSession();
        string target = FirstConvertibleCurrency(session, CurrencyCatalog.CreditsCode);
        var sandboxService = new CurrencyExchangeService(
            session.Catalog,
            WorldSeed,
            sandboxFlags: CurrencySandboxFlags.FreeExchange | CurrencySandboxFlags.NoMarketImpact);

        CurrencyResult<ExchangeReceipt> result = sandboxService.Exchange(
            session.Wallet,
            CurrencyCatalog.CreditsCode,
            target,
            1_000L,
            StationContext(session));

        Assert.False(result.Success);
        Assert.Equal(CurrencyErrorCode.SandboxRestricted, result.Code);
        Assert.Equal(StartCreditsMinor, session.CreditsMinor);
    }

    [Fact]
    public void StationContexts_ShowDifferentRatesPerStation()
    {
        HubCurrencySession session = NewSession();
        string target = FirstConvertibleCurrency(session, CurrencyCatalog.CreditsCode);
        CurrencyMarketContext agrarian = session.CreateStationContext(
            1,
            EconomyType.Agricultural,
            FactionType.EmpireOfDawn,
            11UL,
            2L);
        CurrencyMarketContext pirate = session.CreateStationContext(
            7,
            EconomyType.Pirate,
            FactionType.VoidSyndicate,
            22UL,
            2L);

        Assert.Equal(1, agrarian.SystemIndex);
        Assert.Equal(11UL, agrarian.StationId);
        Assert.Equal(7, pirate.SystemIndex);
        Assert.Equal(22UL, pirate.StationId);
        Assert.Equal(2L, agrarian.EpochDay);

        CurrencyResult<ExchangeQuote> first = session.Quote(CurrencyCatalog.CreditsCode, target, agrarian);
        CurrencyResult<ExchangeQuote> second = session.Quote(CurrencyCatalog.CreditsCode, target, pirate);

        Assert.True(first.Success, first.Message);
        Assert.True(second.Success, second.Message);
        Assert.NotEqual(first.Value!.MidRate, second.Value!.MidRate);
        Assert.Equal(1, first.Value.SystemIndex);
        Assert.Equal(7, second.Value.SystemIndex);
        Assert.Equal(2, session.History.Count);
    }

    [Fact]
    public void MineArchicoinBlock_CreditsMinerAndKeepsChainValid()
    {
        HubCurrencySession session = NewSession();
        int blocksBefore = session.Archicoin.Blocks.Count;

        CurrencyResult<ArchicoinBlock> mined = session.MineArchicoinBlock(session.EpochDay);

        Assert.True(mined.Success, mined.Message);
        ArchicoinBlock block = Assert.IsType<ArchicoinBlock>(mined.Value);
        Assert.Equal(blocksBefore, block.Index);
        Assert.True(block.RewardMinor > 0L);
        Assert.True(session.Archicoin.GetBalance(HubCurrencySession.PlayerWalletId) >= block.RewardMinor);
        Assert.Equal(blocksBefore + 1, session.Archicoin.Blocks.Count);
        Assert.True(session.VerifyIntegrity(out string issue));
        Assert.Equal(string.Empty, issue);
    }

    [Fact]
    public void SessionJson_RoundTripsWalletLedgerRatesAndArchicoin()
    {
        HubCurrencySession session = NewSession();
        string target = FirstConvertibleCurrency(session, CurrencyCatalog.CreditsCode);
        Assert.True(session.ExchangeCurrency(
            CurrencyCatalog.CreditsCode,
            target,
            10_000L,
            StationContext(session)).Success);
        Assert.True(session.MineArchicoinBlock(session.EpochDay).Success);
        session.TrySetCredits(77_777L, 5L, out _);

        string json = session.ToJson();
        Assert.False(string.IsNullOrWhiteSpace(json));

        Assert.True(HubCurrencySession.TryRestore(json, out HubCurrencySession? restored));
        Assert.NotNull(restored);
        Assert.Equal(session.WorldSeed, restored!.WorldSeed);
        Assert.Equal(session.CreditsMinor, restored.CreditsMinor);
        Assert.Equal(77_777L, restored.CreditsMinor);
        Assert.Equal(session.Wallet.GetBalance(target), restored.Wallet.GetBalance(target));
        Assert.Equal(session.Wallet.LedgerHash, restored.Wallet.LedgerHash);
        Assert.Equal(session.Wallet.Ledger.Count, restored.Wallet.Ledger.Count);
        Assert.Equal(session.Archicoin.LedgerHash, restored.Archicoin.LedgerHash);
        Assert.Equal(session.History.Count, restored.History.Count);
        Assert.True(restored.VerifyIntegrity(out string issue));
        Assert.Equal(string.Empty, issue);

        // Восстановленная сессия продолжает работать с тем же журналом.
        Assert.True(restored.ExchangeCurrency(
            CurrencyCatalog.CreditsCode,
            target,
            1_000L,
            restored.CreateStationContext(3, EconomyType.Industrial, FactionType.FreeClans, 33UL, 6L)).Success);
        Assert.True(restored.Wallet.VerifyLedger());
    }

    [Fact]
    public void SessionJson_RejectsCorruptedOrForeignState()
    {
        Assert.False(HubCurrencySession.TryRestore(null, out HubCurrencySession? missing));
        Assert.Null(missing);
        Assert.False(HubCurrencySession.TryRestore("{ not json", out HubCurrencySession? broken));
        Assert.Null(broken);

        // Валидный JSON, но без кошелька пилота: сессия его не принимает.
        var empty = new CurrencySaveState { WorldSeed = WorldSeed };
        Assert.Throws<InvalidDataException>(() => HubCurrencySession.Restore(empty));
    }

    [Fact]
    public void SessionJson_SurvivesInvalidLedgerTampering()
    {
        HubCurrencySession session = NewSession();
        CurrencySaveState save = CurrencySaveState.FromJson(session.ToJson());
        Assert.Single(save.Wallets);
        save.Wallets[0].Balances[0].AmountMinor += 1L;

        Assert.False(HubCurrencySession.TryRestore(CurrencySaveState.ToJson(save), out HubCurrencySession? tampered));
        Assert.Null(tampered);
    }

    private static HubCurrencySession NewSession()
        => HubCurrencySession.Create(WorldSeed, StartCreditsMinor);

    private static CurrencyMarketContext StationContext(HubCurrencySession session)
        => session.CreateStationContext(3, EconomyType.Industrial, FactionType.FreeClans, 42UL, 1L);

    private static string FirstConvertibleCurrency(HubCurrencySession session, string except)
    {
        CurrencyDefinition? cheapest = null;
        for (int i = 0; i < session.Catalog.Count; i++)
        {
            CurrencyDefinition definition = session.Catalog.Currencies[i];
            if (!definition.IsConvertibleToCredits || string.Equals(definition.Code, except, StringComparison.Ordinal))
            {
                continue;
            }

            if (cheapest is null || definition.BaseCredits < cheapest.BaseCredits)
            {
                cheapest = definition;
            }
        }

        return cheapest?.Code
            ?? throw new InvalidOperationException("В каталоге нет второй конвертируемой валюты.");
    }
}