using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Economy.Currencies;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты кошелька, журнала, атомарного обмена/переводов, комиссий, лимитов и песочницы.</summary>
public sealed class CurrencyExchangeTests
{
    private const ulong Seed = 123456UL;

    private static CurrencyMarketContext Context(ulong worldSeed = Seed, long epochDay = 100, int system = 3)
        => new()
        {
            WorldSeed = worldSeed,
            SystemIndex = system,
            Economy = EconomyType.Industrial,
            Faction = FactionType.EmpireOfDawn,
            EpochDay = epochDay,
        };

    private static (CurrencyWorldState World, CurrencyWallet Wallet, CurrencyExchangeService Service) CreateWorldWithPlayer(
        ulong seed = Seed,
        long grantCreditsMinor = 2_000_000_00L)
    {
        CurrencyWorldState world = CurrencyWorldState.Create(seed);
        CurrencyWallet wallet = CurrencyWallet.Create("player");
        Assert.True(world.AddWallet(wallet).Success);
        CurrencyExchangeService service = world.CreateExchangeService();
        if (grantCreditsMinor > 0)
        {
            CurrencyResult<GrantReceipt> grant = service.Grant(
                wallet, CurrencyCatalog.CreditsCode, grantCreditsMinor, 10L, "стартовый капитал");
            Assert.True(grant.Success, grant.Message);
        }

        return (world, wallet, service);
    }

    [Fact]
    public void Grant_WritesLedgerAndKeepsIntegrity()
    {
        var (_, wallet, service) = CreateWorldWithPlayer(grantCreditsMinor: 0);
        CurrencyResult<GrantReceipt> result = service.Grant(wallet, "CRD", 500_00, 5L, "  награда  ");
        Assert.True(result.Success);
        GrantReceipt receipt = result.Value!;
        Assert.Equal("CRD", receipt.Currency);
        Assert.Equal(500_00, receipt.AmountMinor);
        Assert.Equal(1, receipt.Sequence);
        Assert.False(receipt.Sandbox);
        Assert.Equal("награда", receipt.Memo);
        Assert.Equal(500_00, wallet.GetBalance("CRD"));
        Assert.Single(wallet.Ledger);
        Assert.Equal(WalletLedgerEntryKind.Grant, wallet.Ledger[0].Kind);
        Assert.Equal(500_00, wallet.Ledger[0].AmountMinor);
        Assert.Equal(CurrencyHash.ZeroHash, wallet.Ledger[0].PreviousHash);
        Assert.Equal(CurrencyHash.ComputeWalletEntryHash(wallet.Ledger[0]), wallet.Ledger[0].Hash);
        Assert.True(wallet.VerifyLedger());
        Assert.True(CurrencyHash.IsHexHash(wallet.LedgerHash));
        Assert.Equal(wallet.Ledger[0].Hash, wallet.LedgerHash);
    }

    [Fact]
    public void Exchange_ComputesGrossFeeAndNetDeterministically()
    {
        var (_, wallet, service) = CreateWorldWithPlayer(grantCreditsMinor: 2_000_000_00L);
        CurrencyMarketContext context = Context();
        const long AmountMinor = 1_000_000_00L;

        CurrencyResult<ExchangeQuote> engineQuote = ExchangeRateEngine.Quote(
            service.Catalog, "CRD", "RLC", context, service.TradeLinks, service.Rules, service.SandboxFlags);
        Assert.True(engineQuote.Success);
        ExchangeQuote quote = engineQuote.Value!;

        CurrencyResult<ExchangeReceipt> result = service.Exchange(wallet, "CRD", "RLC", AmountMinor, context, "обмен");
        Assert.True(result.Success, result.Message);
        ExchangeReceipt receipt = result.Value!;
        CurrencyDefinition from = service.Catalog.Find("CRD")!;
        CurrencyDefinition to = service.Catalog.Find("RLC")!;
        decimal majorFrom = CurrencyMath.MinorToMajor(AmountMinor, from.Decimals);
        long expectedGross = CurrencyMath.MajorToMinor(majorFrom * quote.EffectiveRate, to.Decimals);
        long expectedFee = quote.FeeBps > 0 ? CurrencyMath.MulDivCeiling(expectedGross, quote.FeeBps, 10000L) : 0L;
        long expectedNet = expectedGross - expectedFee;

        Assert.Equal("CRD", receipt.FromCurrency);
        Assert.Equal("RLC", receipt.ToCurrency);
        Assert.Equal(AmountMinor, receipt.FromAmountMinor);
        Assert.Equal(expectedGross, receipt.GrossToMinor);
        Assert.Equal(expectedFee, receipt.FeeMinor);
        Assert.Equal(expectedNet, receipt.NetToMinor);
        Assert.True(receipt.FeeMinor > 0);
        Assert.True(receipt.NetToMinor < receipt.GrossToMinor);
        Assert.Equal(quote.MidRate, receipt.MidRate);
        Assert.Equal(quote.EffectiveRate, receipt.EffectiveRate);
        Assert.Equal(quote.SpreadBps, receipt.SpreadBps);
        Assert.Equal(quote.FeeBps, receipt.FeeBps);
        Assert.Equal(context.EpochDay, receipt.EpochDay);
        Assert.Equal("обмен", receipt.Memo);

        Assert.Equal(2_000_000_00L - AmountMinor, wallet.GetBalance("CRD"));
        Assert.Equal(expectedNet, wallet.GetBalance("RLC"));
        Assert.Equal(2, wallet.Ledger.Count);
        Assert.Equal(2, receipt.LedgerSequence);
        WalletLedgerEntry entry = wallet.Ledger[1];
        Assert.Equal(WalletLedgerEntryKind.Exchange, entry.Kind);
        Assert.Equal(-AmountMinor, entry.AmountMinor);
        Assert.Equal("RLC", entry.CounterCurrency);
        Assert.Equal(expectedNet, entry.CounterAmountMinor);
        Assert.Equal(expectedFee, entry.FeeMinor);
        Assert.Equal(quote.EffectiveRate, entry.Rate);
        Assert.Equal(wallet.Ledger[0].Hash, entry.PreviousHash);
        Assert.True(wallet.VerifyLedger());

        Assert.Equal(1, service.History.Count);
        RateSnapshot? latest = service.History.Latest("CRD", "RLC");
        Assert.NotNull(latest);
        Assert.Equal(receipt.MidRate, latest!.MidRate);
        Assert.Equal(receipt.EffectiveRate, latest.EffectiveRate);

        // Повторный обмен на том же кошельке идёт по тем же правилам, история растёт.
        CurrencyResult<ExchangeReceipt> again = service.Exchange(wallet, "CRD", "RLC", AmountMinor, context);
        Assert.True(again.Success, again.Message);
        Assert.Equal(receipt.NetToMinor, again.Value!.NetToMinor);
        Assert.Equal(2, service.History.Count);
        Assert.Equal(2 * expectedNet, wallet.GetBalance("RLC"));
        Assert.True(wallet.VerifyLedger());
    }

    [Fact]
    public void Exchange_RejectsBadInputWithoutMutatingWallet()
    {
        var (_, wallet, service) = CreateWorldWithPlayer(grantCreditsMinor: 1_000_00L);
        CurrencyMarketContext context = Context();
        long creditsBefore = wallet.GetBalance("CRD");
        string hashBefore = wallet.LedgerHash;
        int ledgerBefore = wallet.Ledger.Count;

        void AssertUnchanged(CurrencyResult<ExchangeReceipt> result, CurrencyErrorCode expected)
        {
            Assert.False(result.Success);
            Assert.Equal(expected, result.Code);
            Assert.Null(result.Value);
            Assert.Equal(creditsBefore, wallet.GetBalance("CRD"));
            Assert.Equal(hashBefore, wallet.LedgerHash);
            Assert.Equal(ledgerBefore, wallet.Ledger.Count);
            Assert.True(wallet.VerifyLedger());
        }

        AssertUnchanged(service.Exchange(wallet, " ", "RLC", 100, context), CurrencyErrorCode.InvalidCode);
        AssertUnchanged(service.Exchange(wallet, "ZZZ", "RLC", 100, context), CurrencyErrorCode.UnknownCurrency);
        AssertUnchanged(service.Exchange(wallet, "CRD", "ZZZ", 100, context), CurrencyErrorCode.UnknownCurrency);
        AssertUnchanged(service.Exchange(wallet, "CRD", "CRD", 100, context), CurrencyErrorCode.SameCurrency);
        AssertUnchanged(service.Exchange(wallet, "CRD", "RLC", 0, context), CurrencyErrorCode.InvalidAmount);
        AssertUnchanged(service.Exchange(wallet, "CRD", "RLC", -5, context), CurrencyErrorCode.InvalidAmount);
        AssertUnchanged(service.Exchange(wallet, "CRD", "RLC", long.MaxValue, context), CurrencyErrorCode.AmountTooLarge);
        AssertUnchanged(
            service.Exchange(wallet, "CRD", "RLC", 1, context),
            CurrencyErrorCode.AmountTooSmall);
        AssertUnchanged(
            service.Exchange(wallet, "CRD", "RLC", creditsBefore + 1, context),
            CurrencyErrorCode.InsufficientFunds);
        AssertUnchanged(
            service.Exchange(wallet, "CRD", "RLC", 100, Context(worldSeed: 777UL)),
            CurrencyErrorCode.InvalidContext);
        AssertUnchanged(
            service.Exchange(wallet, "CRD", "RLC", 100, Context(system: -1)),
            CurrencyErrorCode.InvalidContext);
    }

    [Fact]
    public void Exchange_RespectsMaxExchangeRule_AndAmountTooSmallAfterFee()
    {
        CurrencyWorldState world = CurrencyWorldState.Create(Seed);
        CurrencyWallet wallet = CurrencyWallet.Create("player");
        Assert.True(world.AddWallet(wallet).Success);
        var rules = new CurrencyRules { MaxExchangeMinor = 1_000L };
        CurrencyExchangeService service = world.CreateExchangeService(rules);
        Assert.True(service.Grant(wallet, "CRD", 10_000L, 0L).Success);
        string hashBefore = wallet.LedgerHash;

        CurrencyResult<ExchangeReceipt> tooLarge = service.Exchange(wallet, "CRD", "RLC", 1_001L, Context());
        Assert.False(tooLarge.Success);
        Assert.Equal(CurrencyErrorCode.AmountTooLarge, tooLarge.Code);
        Assert.Equal(hashBefore, wallet.LedgerHash);

        // Комиссия съедает всю сумму: 1 единица валюты с точностью 0 при комиссии ~50%.
        var custom = new CurrencyCatalog();
        custom.Add(new CurrencyDefinition
        {
            Code = "AAA", Name = "Альфа", Decimals = 0, Kind = CurrencyKind.Local, BaseCredits = 1m, IsConvertibleToCredits = true,
        });
        custom.Add(new CurrencyDefinition
        {
            Code = "BBB", Name = "Бета", Decimals = 0, Kind = CurrencyKind.Local, BaseCredits = 1m, IsConvertibleToCredits = true,
        });
        var feeRules = new CurrencyRules { BaseExchangeFeeBps = 5_000, MaxExchangeFeeBps = 10_000 };
        var feeService = new CurrencyExchangeService(custom, Seed, feeRules);
        CurrencyWallet tiny = CurrencyWallet.Create("tiny");
        Assert.True(feeService.Grant(tiny, "AAA", 1L, 0L).Success);
        string tinyHash = tiny.LedgerHash;
        CurrencyResult<ExchangeReceipt> eaten = feeService.Exchange(tiny, "AAA", "BBB", 1L, Context());
        Assert.False(eaten.Success);
        Assert.Equal(CurrencyErrorCode.AmountTooSmall, eaten.Code);
        Assert.Equal(tinyHash, tiny.LedgerHash);
        Assert.Equal(1L, tiny.GetBalance("AAA"));
    }

    [Fact]
    public void Exchange_RejectsNonConvertibleCurrency()
    {
        var catalog = new CurrencyCatalog();
        catalog.Add(new CurrencyDefinition
        {
            Code = "CRD", Name = "Кредиты", Decimals = 2, Kind = CurrencyKind.Major, BaseCredits = 1m, IsConvertibleToCredits = true,
        });
        catalog.Add(new CurrencyDefinition
        {
            Code = "CLS", Name = "Закрытая", Decimals = 0, Kind = CurrencyKind.Station, BaseCredits = 1m, IsConvertibleToCredits = false,
        });
        var service = new CurrencyExchangeService(catalog, Seed);
        CurrencyWallet wallet = CurrencyWallet.Create("player");
        Assert.True(service.Grant(wallet, "CLS", 10L, 0L).Success);
        string hashBefore = wallet.LedgerHash;

        CurrencyResult<ExchangeReceipt> result = service.Exchange(wallet, "CLS", "CRD", 10L, Context());
        Assert.False(result.Success);
        Assert.Equal(CurrencyErrorCode.CurrencyNotConvertible, result.Code);
        Assert.Equal(hashBefore, wallet.LedgerHash);
    }

    [Fact]
    public void Transfer_MovesFundsAtomicallyBetweenWallets()
    {
        var (world, player, service) = CreateWorldWithPlayer(grantCreditsMinor: 50_000_00L);
        CurrencyWallet trader = CurrencyWallet.Create("trader");
        Assert.True(world.AddWallet(trader).Success);

        CurrencyResult<TransferReceipt> result = service.Transfer(player, trader, "CRD", 1_000_00L, 55L, "  за товар  ");
        Assert.True(result.Success, result.Message);
        TransferReceipt receipt = result.Value!;
        Assert.Equal("CRD", receipt.Currency);
        Assert.Equal(1_000_00L, receipt.AmountMinor);
        Assert.Equal("player", receipt.FromWalletId);
        Assert.Equal("trader", receipt.ToWalletId);
        Assert.Equal(55L, receipt.EpochDay);
        Assert.Equal(2, receipt.FromSequence);
        Assert.Equal(1, receipt.ToSequence);
        Assert.Equal("за товар", receipt.Memo);
        Assert.Equal(49_000_00L, player.GetBalance("CRD"));
        Assert.Equal(1_000_00L, trader.GetBalance("CRD"));
        Assert.Equal(WalletLedgerEntryKind.TransferOut, player.Ledger[1].Kind);
        Assert.Equal(-1_000_00L, player.Ledger[1].AmountMinor);
        Assert.Equal("trader", player.Ledger[1].PeerWalletId);
        Assert.Equal(WalletLedgerEntryKind.TransferIn, trader.Ledger[0].Kind);
        Assert.Equal(1_000_00L, trader.Ledger[0].AmountMinor);
        Assert.Equal("player", trader.Ledger[0].PeerWalletId);
        Assert.True(player.VerifyLedger());
        Assert.True(trader.VerifyLedger());

        // Отказ: недостаточно средств — оба кошелька неизменны.
        string playerHash = player.LedgerHash;
        string traderHash = trader.LedgerHash;
        CurrencyResult<TransferReceipt> poor = service.Transfer(player, trader, "CRD", 1_000_000_00L, 56L);
        Assert.False(poor.Success);
        Assert.Equal(CurrencyErrorCode.InsufficientFunds, poor.Code);
        Assert.Equal(playerHash, player.LedgerHash);
        Assert.Equal(traderHash, trader.LedgerHash);

        Assert.Equal(CurrencyErrorCode.SameWallet, service.Transfer(player, player, "CRD", 100, 56L).Code);
        Assert.Equal(CurrencyErrorCode.UnknownCurrency, service.Transfer(player, trader, "ZZZ", 100, 56L).Code);
        Assert.Equal(CurrencyErrorCode.InvalidCode, service.Transfer(player, trader, " ", 100, 56L).Code);
        Assert.Equal(CurrencyErrorCode.InvalidAmount, service.Transfer(player, trader, "CRD", 0, 56L).Code);
        Assert.Equal(CurrencyErrorCode.InvalidAmount, service.Transfer(player, trader, "CRD", -1, 56L).Code);
        Assert.Equal(CurrencyErrorCode.InvalidAmount, service.Transfer(player, trader, "CRD", 100, -1L).Code);
        Assert.Equal(CurrencyErrorCode.AmountTooLarge, service.Transfer(player, trader, "CRD", long.MaxValue, 56L).Code);
        Assert.Equal(CurrencyErrorCode.InvalidAddress, CurrencyWallet.Restore("bad id!", false, CurrencySandboxFlags.None,
            new Dictionary<string, long>(), new List<WalletLedgerEntry>()).Code);
    }

    [Fact]
    public void LimitsAndOverflow_AreRejectedBeforeMutation()
    {
        var (world, wallet, service) = CreateWorldWithPlayer(grantCreditsMinor: 0);
        CurrencyResult<GrantReceipt> maxGrant = service.Grant(wallet, "CRD", CurrencyLimits.MaxAmountMinor, 1L);
        Assert.True(maxGrant.Success, maxGrant.Message);
        string hashBefore = wallet.LedgerHash;

        CurrencyResult<GrantReceipt> overflowGrant = service.Grant(wallet, "CRD", 1L, 2L);
        Assert.False(overflowGrant.Success);
        Assert.Equal(CurrencyErrorCode.AmountTooLarge, overflowGrant.Code);
        Assert.Equal(hashBefore, wallet.LedgerHash);
        Assert.Equal(CurrencyLimits.MaxAmountMinor, wallet.GetBalance("CRD"));

        CurrencyResult<GrantReceipt> negativeGrant = service.Grant(wallet, "CRD", -10L, 2L);
        Assert.Equal(CurrencyErrorCode.InvalidAmount, negativeGrant.Code);

        // Получатель у предела: перевод отклоняется, отправитель не теряет деньги.
        CurrencyWallet receiver = CurrencyWallet.Create("receiver");
        Assert.True(world.AddWallet(receiver).Success);
        Assert.True(service.Grant(receiver, "CRD", CurrencyLimits.MaxAmountMinor, 1L).Success);
        CurrencyWallet sender = CurrencyWallet.Create("sender");
        Assert.True(world.AddWallet(sender).Success);
        Assert.True(service.Grant(sender, "CRD", 100L, 1L).Success);
        string senderHash = sender.LedgerHash;
        string receiverHash = receiver.LedgerHash;

        CurrencyResult<TransferReceipt> overflowTransfer = service.Transfer(sender, receiver, "CRD", 1L, 3L);
        Assert.False(overflowTransfer.Success);
        Assert.Equal(CurrencyErrorCode.AmountTooLarge, overflowTransfer.Code);
        Assert.Equal(senderHash, sender.LedgerHash);
        Assert.Equal(receiverHash, receiver.LedgerHash);
        Assert.Equal(100L, sender.GetBalance("CRD"));

        Assert.False(CurrencyMath.TryAdd(long.MaxValue, 1L, out _));
        Assert.False(CurrencyMath.TryAdd(long.MinValue, -1L, out _));
        Assert.True(CurrencyMath.TryAdd(5L, 7L, out long sum));
        Assert.Equal(12L, sum);
        Assert.Throws<OverflowException>(() => CurrencyMath.MajorToMinor(decimal.MaxValue, 2));
        Assert.Equal(1_500L, CurrencyMath.MulDivCeiling(1_000L, 150, 100L));
        Assert.Equal(1L, CurrencyMath.MulDivCeiling(1L, 1L, 10_000L));
        Assert.Equal(5L, CurrencyMath.MulDiv(10L, 5L, 10L));
        Assert.Throws<ArgumentOutOfRangeException>(() => CurrencyMath.MulDiv(1L, 1L, 0L));
    }

    [Fact]
    public void NullArguments_Throw()
    {
        var (_, wallet, service) = CreateWorldWithPlayer(grantCreditsMinor: 100L);
        Assert.Throws<ArgumentNullException>(() => service.Exchange(null!, "CRD", "RLC", 10, Context()));
        Assert.Throws<ArgumentNullException>(() => service.Exchange(wallet, "CRD", "RLC", 10, null!));
        Assert.Throws<ArgumentNullException>(() => service.Transfer(null!, wallet, "CRD", 10, 1L));
        Assert.Throws<ArgumentNullException>(() => service.Transfer(wallet, null!, "CRD", 10, 1L));
        Assert.Throws<ArgumentNullException>(() => service.Grant(null!, "CRD", 10, 1L));
        Assert.Throws<ArgumentNullException>(() => service.Quote("CRD", "RLC", null!));
        Assert.Throws<ArgumentNullException>(() => new CurrencyExchangeService(null!, Seed));
        Assert.Throws<ArgumentException>(() => CurrencyWallet.Create("bad id!"));
        Assert.Throws<ArgumentException>(() => CurrencyWallet.Create(" "));
        Assert.Throws<ArgumentException>(() => CurrencyWallet.Create(new string('a', CurrencyLimits.MaxIdLength + 1)));
    }

    [Fact]
    public void Sandbox_IsolatesWalletsRatesAndFees()
    {
        CurrencySandboxFlags flags = CurrencySandboxFlags.FreeExchange
            | CurrencySandboxFlags.FixedRates
            | CurrencySandboxFlags.IsolatedSave
            | CurrencySandboxFlags.NoAchievements
            | CurrencySandboxFlags.NoLeaderboards
            | CurrencySandboxFlags.NoMarketImpact
            | CurrencySandboxFlags.SeparateLedger;
        Assert.True(CurrencySandboxPolicy.IsSandbox(flags));
        Assert.True(CurrencySandboxPolicy.IsIsolated(flags));
        Assert.True(CurrencySandboxPolicy.RequiresSeparateLedger(flags));
        Assert.True(CurrencySandboxPolicy.HasFreeExchange(flags));
        Assert.True(CurrencySandboxPolicy.HasNoFees(flags));
        Assert.True(CurrencySandboxPolicy.HasNoSpread(flags));
        Assert.True(CurrencySandboxPolicy.HasFixedRates(flags));
        Assert.False(CurrencySandboxPolicy.AllowsProgress(flags));
        Assert.False(CurrencySandboxPolicy.AllowsAchievements(flags));
        Assert.False(CurrencySandboxPolicy.AllowsLeaderboards(flags));
        Assert.False(CurrencySandboxPolicy.AllowsMarketImpact(flags));
        Assert.False(CurrencySandboxPolicy.AllowsFreeArchicoin(flags));

        Assert.True(CurrencySandboxPolicy.AllowsProgress(CurrencySandboxFlags.FreeExchange | CurrencySandboxFlags.NoFees));
        Assert.True(CurrencySandboxPolicy.AllowsLeaderboards(CurrencySandboxFlags.NoAchievements));
        Assert.False(CurrencySandboxPolicy.AllowsAchievements(CurrencySandboxFlags.NoAchievements));
        Assert.True(CurrencySandboxPolicy.AllowsMarketImpact(CurrencySandboxFlags.NoAchievements));
        Assert.True(CurrencySandboxPolicy.AllowsFreeArchicoin(CurrencySandboxFlags.FreeArchicoin));

        CurrencyWorldState world = CurrencyWorldState.Create(Seed, flags);
        CurrencyWallet sandboxWallet = CurrencyWallet.Create("sandbox-player", isSandbox: true, flags);
        Assert.True(sandboxWallet.IsSandbox);
        Assert.Equal(flags, sandboxWallet.SandboxFlags);
        CurrencyResult<CurrencyWallet> added = world.AddWallet(sandboxWallet);
        Assert.True(added.Success, added.Message);
        CurrencyWallet normalWallet = CurrencyWallet.Create("normal");
        Assert.Equal(CurrencyErrorCode.SandboxRestricted, world.AddWallet(normalWallet).Code);

        CurrencyExchangeService sandboxService = world.CreateExchangeService();
        Assert.True(sandboxService.IsSandbox);
        CurrencyResult<GrantReceipt> grant = sandboxService.Grant(sandboxWallet, "CRD", 1_000_00L, 1L);
        Assert.True(grant.Success, grant.Message);
        Assert.True(grant.Value!.Sandbox);
        Assert.Equal(WalletLedgerEntryKind.SandboxGrant, sandboxWallet.Ledger[0].Kind);

        CurrencyResult<ExchangeReceipt> exchange = sandboxService.Exchange(
            sandboxWallet, "CRD", "ARC", 1_000_00L, Context(epochDay: 100));
        Assert.True(exchange.Success, exchange.Message);
        Assert.Equal(0, exchange.Value!.SpreadBps);
        Assert.Equal(0, exchange.Value.FeeBps);
        Assert.Equal(0L, exchange.Value.FeeMinor);
        Assert.Equal(0.00004m, exchange.Value.MidRate);
        Assert.Equal(4_000_000L, exchange.Value.NetToMinor);
        Assert.Equal(0L, sandboxWallet.GetBalance("CRD"));
        Assert.Equal(4_000_000L, sandboxWallet.GetBalance("ARC"));
        Assert.True(sandboxWallet.VerifyLedger());

        // Фиксированный курс не зависит от дня/экономики/системы.
        CurrencyResult<ExchangeReceipt> fixedAgain = sandboxService.Exchange(
            sandboxWallet, "ARC", "CRD", 4_000_000L, Context(epochDay: 9_999, system: 11));
        Assert.True(fixedAgain.Success, fixedAgain.Message);
        Assert.Equal(1_000_00L, fixedAgain.Value!.NetToMinor);

        // Обычный сервис не трогает песочный кошелёк, песочный — обычный.
        var normalService = new CurrencyExchangeService(world.Catalog, Seed);
        Assert.False(normalService.IsSandbox);
        Assert.Equal(
            CurrencyErrorCode.SandboxRestricted,
            normalService.Grant(sandboxWallet, "CRD", 100L, 1L).Code);
        Assert.Equal(
            CurrencyErrorCode.SandboxRestricted,
            normalService.Exchange(sandboxWallet, "CRD", "ARC", 100L, Context()).Code);

        CurrencyWallet plain = CurrencyWallet.Create("plain");
        Assert.Equal(
            CurrencyErrorCode.SandboxRestricted,
            sandboxService.Grant(plain, "CRD", 100L, 1L).Code);
        Assert.Equal(
            CurrencyErrorCode.SandboxRestricted,
            sandboxService.Exchange(plain, "CRD", "ARC", 100L, Context()).Code);

        // Перевод между песочным и обычным кошельком запрещён.
        var mixedWorld = CurrencyWorldState.Create(Seed);
        CurrencyWallet a = CurrencyWallet.Create("a");
        CurrencyWallet b = CurrencyWallet.Create("b");
        Assert.True(mixedWorld.AddWallet(a).Success);
        Assert.True(mixedWorld.AddWallet(b).Success);
        CurrencyExchangeService plainService = mixedWorld.CreateExchangeService();
        Assert.True(plainService.Grant(a, "CRD", 10_000L, 1L).Success);
        CurrencyWallet sandboxB = CurrencyWallet.Create("sandbox-b", isSandbox: true, flags);
        Assert.Equal(CurrencyErrorCode.SandboxRestricted, plainService.Transfer(a, sandboxB, "CRD", 100L, 2L).Code);
        Assert.Equal(CurrencyErrorCode.SandboxRestricted, sandboxService.Transfer(sandboxWallet, a, "ARC", 100L, 2L).Code);
    }

    [Fact]
    public void SandboxWithoutFlags_DefaultsToIsolatedWallet()
    {
        CurrencyWallet wallet = CurrencyWallet.Create("sandbox", isSandbox: true);
        Assert.True(wallet.IsSandbox);
        Assert.True(wallet.SandboxFlags.HasFlag(CurrencySandboxFlags.IsolatedSave));
        Assert.True(wallet.SandboxFlags.HasFlag(CurrencySandboxFlags.SeparateLedger));
        Assert.False(CurrencySandboxPolicy.AllowsProgress(wallet.SandboxFlags));

        CurrencyWallet normal = CurrencyWallet.Create("normal", false, CurrencySandboxFlags.FreeExchange);
        Assert.False(normal.IsSandbox);
        Assert.Equal(CurrencySandboxFlags.None, normal.SandboxFlags);
    }

    [Fact]
    public void Wallet_RestoreAndVerifyLedger_DetectTamperingAndMismatch()
    {
        var (_, wallet, service) = CreateWorldWithPlayer(grantCreditsMinor: 1_000_000_00L);
        Assert.True(service.Exchange(wallet, "CRD", "ARC", 100_000_00L, Context()).Success);
        Assert.True(wallet.VerifyLedger());
        Assert.Equal(2, wallet.Ledger.Count);

        var balances = new Dictionary<string, long>();
        foreach (KeyValuePair<string, long> pair in wallet.Balances)
        {
            balances[pair.Key] = pair.Value;
        }

        var ledger = new List<WalletLedgerEntry>();
        foreach (WalletLedgerEntry entry in wallet.Ledger)
        {
            ledger.Add(entry.Clone());
        }

        CurrencyResult<CurrencyWallet> restored = CurrencyWallet.Restore(
            wallet.Id, wallet.IsSandbox, wallet.SandboxFlags, balances, ledger);
        Assert.True(restored.Success, restored.Message);
        Assert.Equal(wallet.LedgerHash, restored.Value!.LedgerHash);
        Assert.Equal(wallet.GetBalance("CRD"), restored.Value.GetBalance("CRD"));

        // Подмена суммы в записи ломает хеш-цепочку.
        var tampered = new List<WalletLedgerEntry>();
        foreach (WalletLedgerEntry entry in wallet.Ledger)
        {
            tampered.Add(entry.Clone());
        }

        tampered[0].AmountMinor += 1;
        Assert.False(CurrencyWallet.VerifyChain(tampered));
        CurrencyResult<CurrencyWallet> broken = CurrencyWallet.Restore(
            wallet.Id, wallet.IsSandbox, wallet.SandboxFlags, balances, tampered);
        Assert.False(broken.Success);
        Assert.Equal(CurrencyErrorCode.InvalidLedger, broken.Code);

        // Подмена баланса при целом журнале тоже отклоняется.
        var wrongBalances = new Dictionary<string, long>(balances);
        wrongBalances["CRD"] += 1;
        CurrencyResult<CurrencyWallet> mismatch = CurrencyWallet.Restore(
            wallet.Id, wallet.IsSandbox, wallet.SandboxFlags, wrongBalances, ledger);
        Assert.False(mismatch.Success);
        Assert.Equal(CurrencyErrorCode.InvalidLedger, mismatch.Code);

        var negativeBalances = new Dictionary<string, long> { ["CRD"] = -1L };
        CurrencyResult<CurrencyWallet> negative = CurrencyWallet.Restore(
            wallet.Id, wallet.IsSandbox, wallet.SandboxFlags, negativeBalances, new List<WalletLedgerEntry>());
        Assert.False(negative.Success);
        Assert.Equal(CurrencyErrorCode.InvalidState, negative.Code);

        CurrencyWallet clone = wallet.Clone();
        Assert.Equal(wallet.LedgerHash, clone.LedgerHash);
        Assert.NotSame(wallet.Ledger[0], clone.Ledger[0]);
    }
}
