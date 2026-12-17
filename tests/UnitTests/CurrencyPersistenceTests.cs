using System;
using System.Collections.Generic;
using System.IO;
using DarkSpace.Core.Data;
using DarkSpace.Core.Economy.Currencies;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты JSON-сохранения валют (схема 1), нормализации, валидации, миграции и песочницы.</summary>
public sealed class CurrencyPersistenceTests
{
    private static ArchicoinRules TestArchiRules() => new()
    {
        InitialRewardMinor = 1000L,
        HalvingIntervalBlocks = 2L,
        MaxSupplyMinor = 1_000_000L,
        MiningDifficultyBits = 0,
        MinimumTransactionFeeMinor = 10L,
        FeeBps = 100,
        StakerFeeShareBps = 5_000,
        MaxTransactionsPerBlock = 8,
        MaxMempoolTransactions = 8,
        MaxBlocks = 100,
    };

    private static CurrencyWorldState BuildRichWorld()
    {
        CurrencyWorldState world = CurrencyWorldState.Create(777UL, archicoinRules: TestArchiRules());
        CurrencyWallet player = CurrencyWallet.Create("player");
        CurrencyWallet trader = CurrencyWallet.Create("trader");
        Assert.True(world.AddWallet(player).Success);
        Assert.True(world.AddWallet(trader).Success);
        CurrencyExchangeService service = world.CreateExchangeService();
        Assert.True(service.Grant(player, "CRD", 1_000_000_00L, 1L, "старт").Success);
        CurrencyResult<ExchangeReceipt> exchanged = service.Exchange(
            player,
            "CRD",
            "RLC",
            100_000_00L,
            world.CreateContext(2, EconomyType.Religious, FactionType.OrderOfKeepers, 5),
            "обмен");
        Assert.True(exchanged.Success, exchanged.Message);
        Assert.True(service.Transfer(player, trader, "CRD", 1_000_00L, 12L, "перевод").Success);

        world.EpochDay = 360L;
        Assert.True(service.Quote("CRD", "ARC", world.CreateContext(3, EconomyType.Industrial, FactionType.EmpireOfDawn)).Success);
        Assert.True(service.Quote("RLC", "CRD", world.CreateContext(4, EconomyType.Military, FactionType.EmpireOfDawn)).Success);

        Assert.True(world.Archicoin.MineBlock("miner", 5L).Success);
        Assert.True(world.Archicoin.SubmitTransfer("miner", "alice", 100L, 50L, 6L).Success);
        Assert.True(world.Archicoin.MineBlock("miner", 6L).Success);
        Assert.True(world.Archicoin.SubmitStake("alice", 50L, 10L, 7L).Success);
        Assert.True(world.Archicoin.VerifyIntegrity().Success);
        return world;
    }

    [Fact]
    public void SaveState_RoundTrip_PreservesWalletsHistoryArchicoinAndFlags()
    {
        CurrencyWorldState world = BuildRichWorld();
        CurrencySaveState save = CurrencySaveState.FromState(world);
        Assert.False(save.Clamped);
        string json = CurrencySaveState.ToJson(save);
        Assert.Contains("\"schemaVersion\": 1", json, StringComparison.Ordinal);
        Assert.Contains("\"archicoin\"", json, StringComparison.Ordinal);
        Assert.Contains("\"rateHistory\"", json, StringComparison.Ordinal);

        CurrencySaveState loaded = CurrencySaveState.FromJson(json);
        Assert.False(loaded.Clamped);
        Assert.Equal(json, CurrencySaveState.ToJson(loaded));

        CurrencyWorldState restored = loaded.ToState();
        Assert.Equal(world.WorldSeed, restored.WorldSeed);
        Assert.Equal(world.EpochDay, restored.EpochDay);
        Assert.Equal(world.SandboxFlags, restored.SandboxFlags);
        Assert.Equal(world.Catalog.Count, restored.Catalog.Count);
        for (int i = 0; i < world.Catalog.Count; i++)
        {
            Assert.Equal(world.Catalog.Currencies[i].Code, restored.Catalog.Currencies[i].Code);
            Assert.Equal(world.Catalog.Currencies[i].Name, restored.Catalog.Currencies[i].Name);
            Assert.Equal(world.Catalog.Currencies[i].BaseCredits, restored.Catalog.Currencies[i].BaseCredits);
        }

        Assert.Equal(world.Wallets.Count, restored.Wallets.Count);
        for (int i = 0; i < world.Wallets.Count; i++)
        {
            CurrencyWallet expected = world.Wallets[i];
            CurrencyWallet actual = restored.Wallets[i];
            Assert.Equal(expected.Id, actual.Id);
            Assert.Equal(expected.IsSandbox, actual.IsSandbox);
            Assert.Equal(expected.SandboxFlags, actual.SandboxFlags);
            Assert.Equal(expected.LedgerHash, actual.LedgerHash);
            Assert.Equal(expected.Ledger.Count, actual.Ledger.Count);
            Assert.Equal(expected.Balances.Count, actual.Balances.Count);
            foreach (KeyValuePair<string, long> pair in expected.Balances)
            {
                Assert.Equal(pair.Value, actual.GetBalance(pair.Key));
            }

            Assert.True(actual.VerifyLedger());
        }

        Assert.Equal(world.RateHistory.Count, restored.RateHistory.Count);
        for (int i = 0; i < world.RateHistory.Count; i++)
        {
            Assert.Equal(world.RateHistory.Snapshots[i], restored.RateHistory.Snapshots[i]);
        }

        Assert.Equal(world.Archicoin.LedgerHash, restored.Archicoin.LedgerHash);
        Assert.Equal(world.Archicoin.Blocks.Count, restored.Archicoin.Blocks.Count);
        Assert.Equal(world.Archicoin.Mempool.Count, restored.Archicoin.Mempool.Count);
        Assert.Equal(world.Archicoin.MintedMinor, restored.Archicoin.MintedMinor);
        Assert.Equal(world.Archicoin.GetBalance("miner"), restored.Archicoin.GetBalance("miner"));
        Assert.Equal(world.Archicoin.GetStaked("alice"), restored.Archicoin.GetStaked("alice"));
        Assert.True(restored.Archicoin.VerifyIntegrity().Success);

        Assert.Equal(world.TradeLinks.Links.Count, restored.TradeLinks.Links.Count);
        Assert.Equal(world.Rules.BaseExchangeFeeBps, restored.Rules.BaseExchangeFeeBps);
        Assert.True(restored.Archicoin.MineBlock("miner", 8L).Success);
        Assert.Equal(45L, restored.Archicoin.GetBalance("alice"));
        Assert.Equal(50L, restored.Archicoin.GetStaked("alice"));
    }

    [Fact]
    public void FromJson_RejectsWrongSchemaContentAndBrokenJson()
    {
        InvalidDataException schemaError = Assert.Throws<InvalidDataException>(() =>
            CurrencySaveState.FromJson("{\"schemaVersion\":2,\"contentVersion\":1}"));
        Assert.Contains("схем", schemaError.Message, StringComparison.Ordinal);

        InvalidDataException contentError = Assert.Throws<InvalidDataException>(() =>
            CurrencySaveState.FromJson("{\"schemaVersion\":1,\"contentVersion\":99}"));
        Assert.Contains("контент", contentError.Message, StringComparison.Ordinal);

        Assert.False(CurrencySaveState.TryFromJson("{\"schemaVersion\":2,\"contentVersion\":1}", out CurrencySaveState? bad));
        Assert.Null(bad);
        Assert.False(CurrencySaveState.TryFromJson("{\"schemaVersion\":1,\"contentVersion\":99}", out CurrencySaveState? badContent));
        Assert.Null(badContent);

        Assert.Throws<ArgumentNullException>(() => CurrencySaveState.FromJson(null!));
        Assert.Throws<InvalidDataException>(() => CurrencySaveState.FromJson("   "));
        Assert.Throws<InvalidDataException>(() => CurrencySaveState.FromJson("{not json"));
        Assert.Throws<InvalidDataException>(() => CurrencySaveState.FromJson("42"));
        Assert.Throws<InvalidDataException>(() => CurrencySaveState.FromJson("{\"foo\":1}"));
        Assert.False(CurrencySaveState.TryFromJson(null, out CurrencySaveState? nullState));
        Assert.Null(nullState);
        Assert.False(CurrencySaveState.TryFromJson("", out CurrencySaveState? emptyState));
        Assert.Null(emptyState);
        Assert.False(CurrencySaveState.TryFromJson("{bad", out CurrencySaveState? brokenState));
        Assert.Null(brokenState);
        Assert.Throws<ArgumentNullException>(() => CurrencySaveState.ToJson(null!));
    }

    [Fact]
    public void FromJson_FixesNullCollectionsAndMaterializesGenesis()
    {
        CurrencySaveState state = CurrencySaveState.FromJson(
            "{\"schemaVersion\":1,\"contentVersion\":1,\"worldSeed\":7,\"epochDay\":0,\"rules\":null,\"catalog\":null,\"wallets\":null,\"rateHistory\":null,\"tradeLinks\":null,\"archicoin\":null}");
        Assert.True(state.Clamped);
        Assert.NotNull(state.Rules);
        Assert.Empty(state.Catalog);
        Assert.Empty(state.Wallets);
        Assert.Empty(state.RateHistory);
        Assert.Empty(state.TradeLinks);
        Assert.NotNull(state.Archicoin);
        Assert.Single(state.Archicoin.Blocks);
        Assert.True(state.Archicoin.Blocks[0].Index == 0L);
        Assert.Equal(7UL, state.WorldSeed);
        Assert.Empty(state.Validate());

        CurrencyWorldState restored = state.ToState();
        Assert.Equal(7UL, restored.WorldSeed);
        Assert.Single(restored.Archicoin.Blocks);
        Assert.True(restored.Archicoin.VerifyIntegrity().Success);

        CurrencySaveState minimal = CurrencySaveState.FromJson(
            "{\"schemaVersion\":1,\"contentVersion\":1,\"worldSeed\":11}");
        Assert.True(minimal.Clamped);
        Assert.Single(minimal.Archicoin.Blocks);
        Assert.NotNull(minimal.ToState());
    }

    [Fact]
    public void Normalize_DropsDuplicatesClampsValuesAndEnforcesLimits()
    {
        var save = new CurrencySaveState
        {
            WorldSeed = 5UL,
            EpochDay = -10L,
            SandboxFlags = (CurrencySandboxFlags)(1 << 20),
        };
        save.Catalog.Add(new CurrencyDefinition
        {
            Code = "crd",
            Name = "",
            Symbol = "",
            Decimals = 99,
            Kind = (CurrencyKind)99,
            BaseCredits = -5m,
            AnnualInflationBps = 999_999,
            IssuerFaction = (FactionType)99,
            IssuerSystem = -7,
        });
        save.Catalog.Add(new CurrencyDefinition { Code = "CRD", Name = "Дубль" });
        save.Catalog.Add(new CurrencyDefinition { Code = "??", Name = "Плохой" });
        for (int i = 0; i < CurrencyLimits.MaxCatalogCurrencies + 6; i++)
        {
            save.Catalog.Add(new CurrencyDefinition
            {
                Code = "X" + i.ToString("D3", System.Globalization.CultureInfo.InvariantCulture),
                Name = "Валюта " + i,
                Decimals = 2,
                Kind = CurrencyKind.Local,
                BaseCredits = 1m,
            });
        }

        var brokenWallet = new CurrencyWalletSave
        {
            Id = " player ",
            SandboxFlags = (CurrencySandboxFlags)(1 << 19),
            Balances = null!,
            Ledger = null!,
        };
        save.Wallets.Add(brokenWallet);
        save.Wallets.Add(new CurrencyWalletSave { Id = "player" });
        save.Wallets.Add(new CurrencyWalletSave { Id = " " });
        save.Wallets.Add(null!);
        for (int i = 0; i < CurrencyLimits.MaxWallets + 5; i++)
        {
            save.Wallets.Add(new CurrencyWalletSave { Id = "w" + i.ToString("D3", System.Globalization.CultureInfo.InvariantCulture) });
        }

        save.RateHistory = null!;
        save.TradeLinks = null!;
        save.Archicoin = null!;

        save.Normalize();

        Assert.True(save.Clamped);
        Assert.Equal(0L, save.EpochDay);
        Assert.Equal(CurrencySandboxFlags.None, save.SandboxFlags);
        Assert.Equal(CurrencyLimits.MaxCatalogCurrencies, save.Catalog.Count);
        CurrencyDefinition first = save.Catalog[0];
        Assert.Equal("CRD", first.Code);
        Assert.Equal("CRD", first.Name);
        Assert.Equal("CRD", first.Symbol);
        Assert.Equal(CurrencyLimits.MaxDecimals, first.Decimals);
        Assert.Equal(CurrencyKind.Local, first.Kind);
        Assert.Equal(0.000001m, first.BaseCredits);
        Assert.Equal(100_000, first.AnnualInflationBps);
        Assert.Null(first.IssuerFaction);
        Assert.Equal(-1, first.IssuerSystem);
        Assert.Equal(CurrencyLimits.MaxWallets, save.Wallets.Count);
        Assert.Equal("player", save.Wallets[0].Id);
        Assert.NotNull(save.Wallets[0].Balances);
        Assert.NotNull(save.Wallets[0].Ledger);
        Assert.Equal(CurrencySandboxFlags.None, save.Wallets[0].SandboxFlags);
        Assert.NotNull(save.RateHistory);
        Assert.NotNull(save.TradeLinks);
        Assert.NotNull(save.Archicoin);
        Assert.Single(save.Archicoin.Blocks);
        Assert.Empty(save.Validate());
        Assert.NotNull(save.ToState());
    }

    [Fact]
    public void Normalize_ClampsNegativeBalancesAndTrimsHistoryAndTradeLinks()
    {
        var save = new CurrencySaveState { WorldSeed = 3UL };
        save.Catalog.Add(new CurrencyDefinition { Code = "CRD", Name = "Кредиты", Decimals = 2, Kind = CurrencyKind.Major });
        save.Wallets.Add(new CurrencyWalletSave
        {
            Id = "player",
            Balances = new List<CurrencyBalanceSave>
            {
                new() { Currency = "crd", AmountMinor = -500L },
                new() { Currency = "crd", AmountMinor = 700L },
                new() { Currency = "bad!", AmountMinor = 10L },
                new() { Currency = "CRD", AmountMinor = CurrencyLimits.MaxAmountMinor + 10L },
                null!,
            },
            Ledger = new List<WalletLedgerEntry>(),
        });

        for (int i = 0; i < CurrencyLimits.MaxHistorySnapshots + 5; i++)
        {
            save.RateHistory.Add(new RateSnapshot(i + 10, 100L + i, "crd", "rlc", 0.0004m, 0.00039m, 50, 40, 1, EconomyType.Industrial));
        }

        save.RateHistory.Add(null!);
        save.RateHistory.Add(new RateSnapshot(1, 1, "ZZZ", "RLC", 1m, 1m, 0, 0, 0, EconomyType.Industrial));
        save.RateHistory.Add(new RateSnapshot(1, 1, "CRD", "RLC", 0m, 1m, 0, 0, 0, EconomyType.Industrial));

        save.TradeLinks.Add(null!);
        save.TradeLinks.Add(new TradeLink { FromSystem = 1, ToSystem = 1, VolumeBps = 100 });
        save.TradeLinks.Add(new TradeLink { FromSystem = 1, ToSystem = 2, VolumeBps = 99999, TariffBps = -10 });
        for (int i = 0; i < TradeNetwork.MaxLinks + 3; i++)
        {
            save.TradeLinks.Add(new TradeLink { FromSystem = 2, ToSystem = 3, VolumeBps = 100 });
        }

        save.Normalize();

        Assert.True(save.Clamped);
        CurrencyWalletSave wallet = save.Wallets[0];
        Assert.Single(wallet.Balances);
        Assert.Equal("CRD", wallet.Balances[0].Currency);
        Assert.Equal(0L, wallet.Balances[0].AmountMinor);

        Assert.Equal(CurrencyLimits.MaxHistorySnapshots, save.RateHistory.Count);
        Assert.Equal(1L, save.RateHistory[0].Sequence);
        Assert.Equal((long)CurrencyLimits.MaxHistorySnapshots, save.RateHistory[^1].Sequence);
        Assert.Equal("CRD", save.RateHistory[0].From);
        Assert.Equal("RLC", save.RateHistory[0].To);

        Assert.Equal(TradeNetwork.MaxLinks, save.TradeLinks.Count);
        Assert.Equal(10000, save.TradeLinks[0].VolumeBps);
        Assert.Equal(0, save.TradeLinks[0].TariffBps);
        Assert.Empty(save.Validate());
        Assert.NotNull(save.ToState());
    }

    [Fact]
    public void TamperedWalletLedgerBalanceOrArchicoin_IsRejectedOnLoad()
    {
        CurrencyWorldState world = BuildRichWorld();
        CurrencySaveState save = CurrencySaveState.FromState(world);
        CurrencyWalletSave playerSave = save.Wallets[0];
        Assert.Equal("player", playerSave.Id);

        // Подмена баланса.
        CurrencySaveState badBalance = CurrencySaveState.FromJson(CurrencySaveState.ToJson(save));
        CurrencyBalanceSave crdBalance = badBalance.Wallets[0].Balances.Find(b => b.Currency == "CRD")!;
        crdBalance.AmountMinor += 1;
        Assert.Throws<InvalidDataException>(() => CurrencySaveState.FromJson(CurrencySaveState.ToJson(badBalance)));

        // Подмена записи журнала без пересчёта хеш-цепочки.
        CurrencySaveState badLedger = CurrencySaveState.FromJson(CurrencySaveState.ToJson(save));
        badLedger.Wallets[0].Ledger[1].AmountMinor += 1;
        Assert.Throws<InvalidDataException>(() => CurrencySaveState.FromJson(CurrencySaveState.ToJson(badLedger)));

        // Подмена номера записи.
        CurrencySaveState badSequence = CurrencySaveState.FromJson(CurrencySaveState.ToJson(save));
        badSequence.Wallets[0].Ledger[0].Sequence = 99;
        Assert.Throws<InvalidDataException>(() => CurrencySaveState.FromJson(CurrencySaveState.ToJson(badSequence)));

        // Подмена блока Архикоина.
        CurrencySaveState badBlock = CurrencySaveState.FromJson(CurrencySaveState.ToJson(save));
        badBlock.Archicoin.Blocks[1].RewardMinor += 1;
        Assert.Throws<InvalidDataException>(() => CurrencySaveState.FromJson(CurrencySaveState.ToJson(badBlock)));

        // Валюта кошелька пропала из каталога.
        CurrencySaveState missingCurrency = CurrencySaveState.FromJson(CurrencySaveState.ToJson(save));
        missingCurrency.Catalog.RemoveAll(definition => definition.Code == "RLC");
        Assert.Throws<InvalidDataException>(() => CurrencySaveState.FromJson(CurrencySaveState.ToJson(missingCurrency)));

        Assert.False(CurrencySaveState.TryFromJson(CurrencySaveState.ToJson(badLedger), out _));
        Assert.False(CurrencySaveState.TryFromJson(CurrencySaveState.ToJson(badBlock), out _));
    }

    [Fact]
    public void MigrateV0ToV1_PreservesCreditsAndArchicoinInSchemaOne()
    {
        const string legacy = "{\"schemaVersion\":0,\"worldSeed\":42,\"credits\":1234.5,\"archicoin\":2}";
        CurrencySaveState migrated = CurrencySaveState.FromJson(legacy);
        Assert.Equal(CurrencySaveState.CurrentSchemaVersion, migrated.SchemaVersion);
        Assert.Equal(CurrencySeeds.ContentVersion, migrated.ContentVersion);
        Assert.Equal(42UL, migrated.WorldSeed);
        Assert.False(migrated.Clamped);
        Assert.Equal(CurrencySandboxFlags.None, migrated.SandboxFlags);
        Assert.Contains(migrated.Catalog, definition => definition.Code == CurrencyCatalog.CreditsCode);
        Assert.Contains(migrated.Catalog, definition => definition.Code == CurrencyCatalog.ArchicoinCode);
        Assert.Single(migrated.Wallets);
        CurrencyWalletSave walletSave = migrated.Wallets[0];
        Assert.Equal(CurrencySaveMigrations.MigratedWalletId, walletSave.Id);
        Assert.False(walletSave.IsSandbox);
        Assert.Equal(123_450L, BalanceOf(walletSave, "CRD"));
        Assert.Equal(2L * ArchicoinRules.CoinMinor, BalanceOf(walletSave, "ARC"));
        Assert.Equal(2, walletSave.Ledger.Count);
        Assert.All(walletSave.Ledger, entry => Assert.Equal(WalletLedgerEntryKind.Grant, entry.Kind));
        Assert.All(walletSave.Ledger, entry => Assert.Equal("migration:v0->v1", entry.Memo));
        Assert.Single(migrated.Archicoin.Blocks);
        Assert.Equal(0L, migrated.Archicoin.Blocks[0].Index);
        Assert.Empty(migrated.Validate());

        CurrencySaveState direct = CurrencySaveMigrations.MigrateV0ToV1(legacy);
        Assert.Equal(CurrencySaveState.ToJson(migrated), CurrencySaveState.ToJson(direct));

        CurrencyWorldState state = migrated.ToState();
        Assert.Equal(42UL, state.WorldSeed);
        CurrencyWallet wallet = state.Wallets[0];
        Assert.Equal(123_450L, wallet.GetBalance("CRD"));
        Assert.Equal(2L * ArchicoinRules.CoinMinor, wallet.GetBalance("ARC"));
        Assert.True(wallet.VerifyLedger());
        Assert.True(state.Archicoin.VerifyIntegrity().Success);

        string json = CurrencySaveState.ToJson(migrated);
        Assert.Equal(json, CurrencySaveState.ToJson(CurrencySaveState.FromJson(json)));
    }

    [Fact]
    public void MigrateV0_HandlesMissingSchemaAndStrings_AndRejectsInvalidLegacy()
    {
        CurrencySaveState missingSchema = CurrencySaveState.FromJson("{\"worldSeed\":5,\"credits\":\"12.5\"}");
        Assert.Equal(5UL, missingSchema.WorldSeed);
        Assert.Equal(1250L, BalanceOf(missingSchema.Wallets[0], "CRD"));
        Assert.Equal(0L, BalanceOf(missingSchema.Wallets[0], "ARC"));
        Assert.Single(missingSchema.Wallets[0].Ledger);

        CurrencySaveState emptyLegacy = CurrencySaveState.FromJson("{\"schemaVersion\":0,\"worldSeed\":9}");
        Assert.Equal(9UL, emptyLegacy.WorldSeed);
        Assert.Single(emptyLegacy.Wallets);
        Assert.Empty(emptyLegacy.Wallets[0].Ledger);
        Assert.Empty(emptyLegacy.Validate());
        Assert.NotNull(emptyLegacy.ToState());

        Assert.Throws<InvalidDataException>(() =>
            CurrencySaveState.FromJson("{\"schemaVersion\":0,\"worldSeed\":1,\"credits\":-1}"));
        Assert.Throws<InvalidDataException>(() =>
            CurrencySaveState.FromJson("{\"schemaVersion\":0,\"worldSeed\":1,\"credits\":10,\"archicoin\":-2}"));
        Assert.Throws<InvalidDataException>(() =>
            CurrencySaveState.FromJson("{\"schemaVersion\":0,\"worldSeed\":1,\"credits\":\"abc\"}"));
        Assert.Throws<InvalidDataException>(() =>
            CurrencySaveState.FromJson("{\"schemaVersion\":0,\"worldSeed\":-5,\"credits\":1}"));
        Assert.Throws<InvalidDataException>(() =>
            CurrencySaveState.FromJson("{\"schemaVersion\":0,\"worldSeed\":1,\"credits\":1e30}"));
        Assert.Throws<InvalidDataException>(() =>
            CurrencySaveState.FromJson("{\"schemaVersion\":2,\"worldSeed\":1,\"credits\":1}"));
        Assert.Throws<InvalidDataException>(() =>
            CurrencySaveMigrations.MigrateV0ToV1("[]"));
        Assert.False(CurrencySaveState.TryFromJson("{\"schemaVersion\":0,\"credits\":-1}", out _));
    }

    [Fact]
    public void SandboxSave_PreservesFlagsAndIsolatesWallets()
    {
        CurrencySandboxFlags flags = CurrencySandboxFlags.FreeExchange
            | CurrencySandboxFlags.FixedRates
            | CurrencySandboxFlags.NoFees
            | CurrencySandboxFlags.NoSpread
            | CurrencySandboxFlags.IsolatedSave
            | CurrencySandboxFlags.NoAchievements
            | CurrencySandboxFlags.NoLeaderboards
            | CurrencySandboxFlags.NoMarketImpact
            | CurrencySandboxFlags.SeparateLedger;
        CurrencyWorldState world = CurrencyWorldState.Create(99UL, flags);
        CurrencyWallet sandboxWallet = CurrencyWallet.Create("sandbox-player", isSandbox: true, flags);
        Assert.True(world.AddWallet(sandboxWallet).Success);
        CurrencyExchangeService service = world.CreateExchangeService();
        Assert.True(service.Grant(sandboxWallet, "CRD", 10_000_00L, 1L, "песочница").Success);
        Assert.True(service.Exchange(
            sandboxWallet, "CRD", "ARC", 1_000_00L, world.CreateContext(0, EconomyType.Industrial, FactionType.EmpireOfDawn)).Success);

        CurrencySaveState save = CurrencySaveState.FromState(world);
        string json = CurrencySaveState.ToJson(save);
        CurrencySaveState loaded = CurrencySaveState.FromJson(json);
        Assert.Equal(flags, loaded.SandboxFlags);
        Assert.True(loaded.Wallets[0].IsSandbox);
        Assert.Equal(flags, loaded.Wallets[0].SandboxFlags);
        CurrencyWorldState restored = loaded.ToState();
        Assert.Equal(flags, restored.SandboxFlags);
        Assert.True(restored.Wallets[0].IsSandbox);
        Assert.Equal(flags, restored.Wallets[0].SandboxFlags);
        Assert.True(restored.Wallets[0].VerifyLedger());
        Assert.Equal(4_000_000L, restored.Wallets[0].GetBalance("ARC"));

        // Песочный кошелёк в обычном сохранении отклоняется.
        CurrencyWorldState normalWorld = CurrencyWorldState.Create(99UL);
        CurrencyWallet normalWallet = CurrencyWallet.Create("player");
        Assert.True(normalWorld.AddWallet(normalWallet).Success);
        CurrencySaveState forged = CurrencySaveState.FromState(normalWorld);
        forged.Wallets[0].IsSandbox = true;
        forged.Wallets[0].SandboxFlags = flags;
        Assert.Throws<InvalidDataException>(() => forged.ToState());

        // Глобальные флаги песочницы при нормализации распространяются на кошельки.
        CurrencySaveState marked = CurrencySaveState.FromState(normalWorld);
        marked.SandboxFlags = flags;
        marked.Normalize();
        Assert.True(marked.Clamped);
        Assert.True(marked.Wallets[0].IsSandbox);
        Assert.Equal(flags, marked.Wallets[0].SandboxFlags);
        Assert.Empty(marked.Validate());
        Assert.NotNull(marked.ToState());
    }

    private static long BalanceOf(CurrencyWalletSave wallet, string code)
        => wallet.Balances.Find(balance => balance.Currency == code)?.AmountMinor ?? 0L;
}
