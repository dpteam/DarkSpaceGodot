using System;
using System.Collections.Generic;
using System.IO;
using DarkSpace.Core.Economy.Currencies;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты детерминированного реестра Архикоина: майнинг, халвинг, предел, газ, стейк и целостность.</summary>
public sealed class CurrencyArchicoinTests
{
    private static ArchicoinRules FastRules(long initialReward = 1000L, long halvingInterval = 2L, long maxSupply = 1_000_000L)
        => new()
        {
            InitialRewardMinor = initialReward,
            HalvingIntervalBlocks = halvingInterval,
            MaxSupplyMinor = maxSupply,
            MiningDifficultyBits = 0,
            MinimumTransactionFeeMinor = 0L,
            FeeBps = 0,
            MaxTransactionsPerBlock = 8,
            MaxMempoolTransactions = 16,
            MaxBlocks = 1000,
        };

    [Fact]
    public void Genesis_IsDeterministicAndValid()
    {
        ArchicoinLedger first = ArchicoinLedger.CreateGenesis(42UL);
        ArchicoinLedger second = ArchicoinLedger.CreateGenesis(42UL);
        ArchicoinLedger other = ArchicoinLedger.CreateGenesis(43UL);

        Assert.Single(first.Blocks);
        Assert.Equal(first.LedgerHash, second.LedgerHash);
        Assert.NotEqual(first.LedgerHash, other.LedgerHash);
        Assert.True(CurrencyHash.IsHexHash(first.LedgerHash));
        Assert.Equal(CurrencyHash.ZeroHash, first.Blocks[0].PreviousHash);
        Assert.Equal(0L, first.MintedMinor);
        Assert.Empty(first.Mempool);
        Assert.True(first.VerifyIntegrity().Success);
        Assert.Equal(500L * ArchicoinRules.CoinMinor, first.NextBlockRewardMinor);
    }

    [Fact]
    public void BlockReward_HalvesOnScheduleAndStopsAtZero()
    {
        var rules = new ArchicoinRules
        {
            InitialRewardMinor = 1000L,
            HalvingIntervalBlocks = 2L,
            MaxSupplyMinor = 100_000L,
        };
        Assert.Equal(0L, rules.BlockRewardMinor(0));
        Assert.Equal(1000L, rules.BlockRewardMinor(1));
        Assert.Equal(1000L, rules.BlockRewardMinor(2));
        Assert.Equal(500L, rules.BlockRewardMinor(3));
        Assert.Equal(500L, rules.BlockRewardMinor(4));
        Assert.Equal(250L, rules.BlockRewardMinor(5));
        Assert.Equal(125L, rules.BlockRewardMinor(7));
        Assert.Equal(0L, rules.BlockRewardMinor(1000));

        var defaults = new ArchicoinRules();
        Assert.Equal(500L * ArchicoinRules.CoinMinor, defaults.BlockRewardMinor(21_000));
        Assert.Equal(250L * ArchicoinRules.CoinMinor, defaults.BlockRewardMinor(21_001));
        Assert.Equal(125L * ArchicoinRules.CoinMinor, defaults.BlockRewardMinor(42_001));
        Assert.Equal(21_000_000L * ArchicoinRules.CoinMinor, defaults.MaxSupplyMinor);

        Assert.Equal(10L, new ArchicoinRules { MinimumTransactionFeeMinor = 10, FeeBps = 100 }.MinimumFeeFor(100));
        Assert.Equal(1000L, new ArchicoinRules { MinimumTransactionFeeMinor = 10, FeeBps = 100 }.MinimumFeeFor(100_000));
    }

    [Fact]
    public void Mining_FollowsHalvingAndEmitsDeterministically()
    {
        ArchicoinLedger ledger = ArchicoinLedger.CreateGenesis(7UL, FastRules());
        long[] expected = { 1000L, 1000L, 500L, 500L, 250L, 250L };
        long total = 0;
        for (int i = 0; i < expected.Length; i++)
        {
            CurrencyResult<ArchicoinBlock> mined = ledger.MineBlock("miner", i + 1);
            Assert.True(mined.Success, mined.Message);
            Assert.Equal(i + 1L, mined.Value!.Index);
            Assert.Equal(expected[i], mined.Value.RewardMinor);
            Assert.Equal(0L, mined.Value.FeesMinor);
            Assert.Empty(mined.Value.Transactions);
            Assert.True(CurrencyHash.MeetsDifficulty(mined.Value.Hash, 0));
            total += expected[i];
            Assert.Equal(total, ledger.MintedMinor);
            Assert.Equal(total, ledger.GetBalance("miner"));
        }

        Assert.Equal(3500L, ledger.MintedMinor);
        Assert.Equal(3500L, ledger.GetBalance("miner"));
        Assert.Equal(125L, ledger.NextBlockRewardMinor);
        Assert.Equal(7, ledger.Blocks.Count);
        Assert.True(ledger.VerifyIntegrity().Success);
        Assert.NotEqual(ledger.Blocks[0].Hash, ledger.Blocks[1].Hash);
        Assert.Equal(ledger.Blocks[2].Hash, ledger.Blocks[3].PreviousHash);
    }

    [Fact]
    public void Mining_CapsSupplyAndAllowsZeroRewardBlocks()
    {
        ArchicoinRules rules = FastRules(initialReward: 1000L, halvingInterval: 2L, maxSupply: 2500L);
        ArchicoinLedger ledger = ArchicoinLedger.CreateGenesis(9UL, rules);
        long[] expected = { 1000L, 1000L, 500L, 0L, 0L };
        for (int i = 0; i < expected.Length; i++)
        {
            CurrencyResult<ArchicoinBlock> mined = ledger.MineBlock("miner", i + 1);
            Assert.True(mined.Success, mined.Message);
            Assert.Equal(expected[i], mined.Value!.RewardMinor);
        }

        Assert.Equal(2500L, ledger.MintedMinor);
        Assert.Equal(2500L, ledger.GetBalance("miner"));
        Assert.Equal(0L, ledger.NextBlockRewardMinor);
        Assert.True(ledger.VerifyIntegrity().Success);

        // После исчерпания эмиссии блоки всё ещё можно добывать, но награда нулевая.
        CurrencyResult<ArchicoinBlock> afterCap = ledger.MineBlock("miner", 10);
        Assert.True(afterCap.Success, afterCap.Message);
        Assert.Equal(0L, afterCap.Value!.RewardMinor);
        Assert.Equal(2500L, ledger.MintedMinor);
        Assert.True(ledger.VerifyIntegrity().Success);
    }

    [Fact]
    public void Mining_IsDeterministicForSameTransactionsAndTick()
    {
        ArchicoinRules rules = FastRules();
        ArchicoinLedger left = ArchicoinLedger.CreateGenesis(55UL, rules);
        ArchicoinLedger right = ArchicoinLedger.CreateGenesis(55UL, rules);
        ArchicoinLedger otherTick = ArchicoinLedger.CreateGenesis(55UL, rules);
        ArchicoinLedger otherMiner = ArchicoinLedger.CreateGenesis(55UL, rules);

        Assert.True(left.MineBlock("miner", 10).Success);
        Assert.True(right.MineBlock("miner", 10).Success);
        Assert.True(otherTick.MineBlock("miner", 11).Success);
        Assert.True(otherMiner.MineBlock("differ", 10).Success);

        Assert.Equal(left.LedgerHash, right.LedgerHash);
        Assert.Equal(left.Blocks[1].Hash, right.Blocks[1].Hash);
        Assert.NotEqual(left.LedgerHash, otherTick.LedgerHash);
        Assert.NotEqual(left.LedgerHash, otherMiner.LedgerHash);
    }

    [Fact]
    public void Transactions_OrderByFeeThenIdAndPayFeesToMiner()
    {
        ArchicoinRules rules = FastRules();
        rules.MaxTransactionsPerBlock = 4;
        rules.FeeBps = 0;
        rules.MinimumTransactionFeeMinor = 10L;
        ArchicoinLedger ledger = ArchicoinLedger.CreateGenesis(77UL, rules);
        Assert.True(ledger.MineBlock("miner", 1).Success);
        Assert.True(ledger.SubmitTransfer("miner", "bob", 200L, 20L, 2L, "bob").Success);
        Assert.True(ledger.SubmitTransfer("miner", "carol", 200L, 15L, 2L, "carol").Success);
        CurrencyResult<ArchicoinBlock> fundBlock = ledger.MineBlock("miner", 2);
        Assert.True(fundBlock.Success, fundBlock.Message);
        Assert.Equal(2, fundBlock.Value!.Transactions.Count);
        Assert.Equal(1600L, ledger.GetBalance("miner"));
        Assert.Equal(200L, ledger.GetBalance("bob"));
        Assert.Equal(200L, ledger.GetBalance("carol"));

        Assert.True(ledger.SubmitTransfer("bob", "dave", 50L, 30L, 3L, "низкая").Success);
        Assert.True(ledger.SubmitTransfer("carol", "erin", 50L, 70L, 3L, "высокая").Success);
        Assert.Equal(2, ledger.Mempool.Count);

        CurrencyResult<ArchicoinBlock> mined = ledger.MineBlock("miner", 3);
        Assert.True(mined.Success, mined.Message);
        Assert.Equal(2, mined.Value!.Transactions.Count);
        Assert.Equal(70L, mined.Value.Transactions[0].FeeMinor);
        Assert.Equal(30L, mined.Value.Transactions[1].FeeMinor);
        Assert.Equal(100L, mined.Value.FeesMinor);
        Assert.Empty(ledger.Mempool);
        Assert.Equal(120L, ledger.GetBalance("bob"));
        Assert.Equal(80L, ledger.GetBalance("carol"));
        Assert.Equal(50L, ledger.GetBalance("dave"));
        Assert.Equal(50L, ledger.GetBalance("erin"));
        Assert.Equal(2200L, ledger.GetBalance("miner"));
        Assert.Equal(2500L, ledger.MintedMinor);
        Assert.True(ledger.VerifyIntegrity().Success);
    }

    [Fact]
    public void Stake_DistributesFeesProRataAndConservesSupply()
    {
        var rules = new ArchicoinRules
        {
            InitialRewardMinor = 1000L,
            HalvingIntervalBlocks = 100L,
            MaxSupplyMinor = 1_000_000L,
            MiningDifficultyBits = 0,
            MinimumTransactionFeeMinor = 10L,
            FeeBps = 100,
            StakerFeeShareBps = 5_000,
            MaxTransactionsPerBlock = 4,
            MaxMempoolTransactions = 8,
            MaxBlocks = 100,
        };
        ArchicoinLedger ledger = ArchicoinLedger.CreateGenesis(101UL, rules);
        Assert.True(ledger.MineBlock("miner", 1).Success);

        CurrencyResult<ArchicoinTransaction> transfer = ledger.SubmitTransfer("miner", "alice", 400L, 50L, 2L);
        Assert.True(transfer.Success, transfer.Message);
        Assert.Equal(0L, transfer.Value!.Nonce);
        Assert.Equal(550L, ledger.AvailableBalance("miner"));
        Assert.Equal(0L, ledger.AvailableBalance("alice")); // входящий перевод ещё не подтверждён
        Assert.Equal(
            CurrencyErrorCode.InsufficientFunds,
            ledger.SubmitTransfer("alice", "bob", 10L, 10L, 2L).Code); // нельзя тратить неподтверждённый входящий

        Assert.True(ledger.MineBlock("miner", 2).Success);
        Assert.Equal(1600L, ledger.GetBalance("miner"));
        Assert.Equal(400L, ledger.GetBalance("alice"));
        Assert.Equal(0L, ledger.GetBalance("bob"));

        Assert.True(ledger.SubmitTransfer("miner", "bob", 100L, 100L, 3L).Success);
        Assert.True(ledger.SubmitStake("alice", 150L, 10L, 3L).Success);
        Assert.Equal(240L, ledger.AvailableBalance("alice"));

        CurrencyResult<ArchicoinBlock> block3 = ledger.MineBlock("miner", 3);
        Assert.True(block3.Success, block3.Message);
        Assert.Equal(110L, block3.Value!.FeesMinor);
        Assert.Equal(2, block3.Value.Transactions.Count);
        Assert.Equal(100L, block3.Value.Transactions[0].FeeMinor);

        // Комиссии: 110 * 50% = 55 стейкеру (весь стейк у alice), 55 майнеру; плюс награда 1000 майнеру.
        Assert.Equal(295L, ledger.GetBalance("alice"));
        Assert.Equal(150L, ledger.GetStaked("alice"));
        Assert.Equal(100L, ledger.GetBalance("bob"));
        Assert.Equal(2455L, ledger.GetBalance("miner"));
        Assert.Equal(3000L, ledger.MintedMinor);
        Assert.True(ledger.VerifyIntegrity().Success);

        // Вывод из стейка: alice получает 150 и платит комиссию 10; стейк обнуляется.
        CurrencyResult<ArchicoinTransaction> unstake = ledger.SubmitUnstake("alice", 150L, 10L, 4L);
        Assert.True(unstake.Success, unstake.Message);
        CurrencyResult<ArchicoinBlock> block4 = ledger.MineBlock("miner", 4);
        Assert.True(block4.Success, block4.Message);
        Assert.Equal(435L, ledger.GetBalance("alice"));
        Assert.Equal(0L, ledger.GetStaked("alice"));
        Assert.Equal(3465L, ledger.GetBalance("miner"));
        Assert.Equal(100L, ledger.GetBalance("bob"));
        Assert.Equal(4000L, ledger.MintedMinor);
        Assert.Empty(ledger.Mempool);
        Assert.True(ledger.VerifyIntegrity().Success);

        long sum = 0;
        foreach (KeyValuePair<string, long> pair in ledger.Balances)
        {
            sum += pair.Value;
        }

        Assert.Equal(ledger.MintedMinor, sum + ledger.TotalStakedMinor);

        Assert.Equal(CurrencyErrorCode.FeeTooLow, ledger.SubmitTransfer("miner", "bob", 10L, 5L, 5L).Code);
        Assert.Equal(CurrencyErrorCode.InvalidAmount, ledger.SubmitTransfer("miner", "bob", 0L, 10L, 5L).Code);
        Assert.Equal(CurrencyErrorCode.InvalidAmount, ledger.SubmitTransfer("miner", "bob", -5L, 10L, 5L).Code);
        Assert.Equal(CurrencyErrorCode.AmountTooLarge, ledger.SubmitTransfer("miner", "bob", long.MaxValue, 10L, 5L).Code);
        Assert.Equal(CurrencyErrorCode.InvalidTransaction, ledger.SubmitTransfer("miner", "miner", 10L, 10L, 5L).Code);
        Assert.Equal(CurrencyErrorCode.InvalidAddress, ledger.SubmitTransfer("miner", "bad address!", 10L, 10L, 5L).Code);
        Assert.Equal(CurrencyErrorCode.InvalidAddress, ledger.SubmitTransfer("bad address!", "miner", 10L, 10L, 5L).Code);
        Assert.Equal(CurrencyErrorCode.InsufficientFunds, ledger.SubmitTransfer("miner", "bob", 999_999L, 10_000L, 5L).Code);
        Assert.Equal(CurrencyErrorCode.InsufficientFunds, ledger.SubmitUnstake("alice", 1L, 10L, 5L).Code);
        Assert.Equal(CurrencyErrorCode.InvalidAmount, ledger.SubmitTransfer("miner", "bob", 10L, -1L, 5L).Code);
        Assert.Equal(CurrencyErrorCode.InvalidTransaction, ledger.SubmitTransfer("miner", "bob", 10L, 10L, -1L).Code);
        Assert.Equal(CurrencyErrorCode.InvalidAddress, ledger.MineBlock("bad address!", 5L).Code);
        Assert.Equal(CurrencyErrorCode.InvalidBlock, ledger.MineBlock("miner", -1L).Code);
    }

    [Fact]
    public void Mempool_EnforcesCapacityAndClearsMinedTransactions()
    {
        ArchicoinRules rules = FastRules();
        rules.MaxMempoolTransactions = 1;
        rules.MinimumTransactionFeeMinor = 10L;
        ArchicoinLedger ledger = ArchicoinLedger.CreateGenesis(5UL, rules);
        Assert.True(ledger.MineBlock("miner", 1).Success);

        Assert.True(ledger.SubmitTransfer("miner", "alice", 10L, 10L, 2L).Success);
        Assert.Equal(CurrencyErrorCode.MempoolFull, ledger.SubmitTransfer("miner", "bob", 10L, 10L, 2L).Code);
        Assert.Equal(1, ledger.PendingCount("miner"));
        Assert.Equal(0, ledger.GetNonce("miner"));

        Assert.True(ledger.MineBlock("miner", 2).Success);
        Assert.Empty(ledger.Mempool);
        Assert.Equal(10L, ledger.GetBalance("alice"));
        Assert.Equal(1L, ledger.GetNonce("miner"));
        Assert.Equal(0L, ledger.GetNonce("alice"));
    }

    [Fact]
    public void Ledger_DetectsTamperedBlocksAndTransactions()
    {
        ArchicoinLedger ledger = ArchicoinLedger.CreateGenesis(31UL, FastRules());
        Assert.True(ledger.MineBlock("miner", 1).Success);
        Assert.True(ledger.SubmitTransfer("miner", "alice", 100L, 10L, 2L).Success);
        Assert.True(ledger.MineBlock("miner", 2).Success);
        Assert.True(ledger.VerifyIntegrity().Success);
        Assert.True(ledger.SubmitTransfer("miner", "bob", 50L, 10L, 3L).Success);

        // Подмена награды с пересчётом хеша (сложность 0) всё равно ловится переигровкой.
        ArchicoinSave forgedReward = ledger.ToSave();
        ArchicoinBlock forgedBlock = forgedReward.Blocks[1].Clone();
        forgedBlock.RewardMinor += 1;
        forgedBlock.Hash = CurrencyHash.ComputeBlockHash(forgedBlock);
        forgedReward.Blocks[1] = forgedBlock;
        Assert.Throws<InvalidDataException>(() => ArchicoinLedger.Restore(forgedReward));

        // Подмена суммы транзакции без пересчёта хешей ломает и хеш блока, и id транзакции.
        ArchicoinSave forgedTx = ledger.ToSave();
        forgedTx.Blocks[2].Transactions[0].AmountMinor += 1;
        Assert.Throws<InvalidDataException>(() => ArchicoinLedger.Restore(forgedTx));

        // Подмена пула неподтверждённых транзакций.
        ArchicoinSave forgedPool = ledger.ToSave();
        forgedPool.Mempool[0].AmountMinor += 1;
        Assert.Throws<InvalidDataException>(() => ArchicoinLedger.Restore(forgedPool));

        // Подмена хеша блока или разрыв цепочки.
        ArchicoinSave brokenChain = ledger.ToSave();
        brokenChain.Blocks[1].PreviousHash = CurrencyHash.ZeroHash;
        Assert.Throws<InvalidDataException>(() => ArchicoinLedger.Restore(brokenChain));

        // Живой реестр при подмене блока перестаёт проходить проверку целостности.
        ArchicoinLedger live = ArchicoinLedger.CreateGenesis(31UL, FastRules());
        Assert.True(live.MineBlock("miner", 1).Success);
        live.Blocks[1].RewardMinor += 5;
        CurrencyResult integrity = live.VerifyIntegrity();
        Assert.False(integrity.Success);
        Assert.Equal(CurrencyErrorCode.InvalidLedger, integrity.Code);
    }

    [Fact]
    public void Save_RoundTrip_PreservesBlocksBalancesStakesAndMempool()
    {
        ArchicoinRules rules = new()
        {
            InitialRewardMinor = 1000L,
            HalvingIntervalBlocks = 10L,
            MaxSupplyMinor = 1_000_000L,
            MiningDifficultyBits = 0,
            MinimumTransactionFeeMinor = 10L,
            FeeBps = 100,
            StakerFeeShareBps = 5_000,
            MaxTransactionsPerBlock = 8,
            MaxMempoolTransactions = 8,
            MaxBlocks = 100,
        };
        ArchicoinLedger ledger = ArchicoinLedger.CreateGenesis(63UL, rules);
        Assert.True(ledger.MineBlock("miner", 1).Success);
        Assert.True(ledger.MineBlock("miner", 2).Success);
        Assert.True(ledger.SubmitStake("miner", 500L, 20L, 3L).Success);
        Assert.True(ledger.MineBlock("miner", 3).Success);
        Assert.True(ledger.SubmitTransfer("miner", "alice", 100L, 20L, 4L).Success);

        ArchicoinSave save = ledger.ToSave();
        ArchicoinLedger restored = ArchicoinLedger.Restore(save);

        Assert.Equal(ledger.Blocks.Count, restored.Blocks.Count);
        Assert.Equal(ledger.LedgerHash, restored.LedgerHash);
        Assert.Equal(ledger.MintedMinor, restored.MintedMinor);
        Assert.Equal(ledger.Mempool.Count, restored.Mempool.Count);
        Assert.Equal(ledger.GetBalance("miner"), restored.GetBalance("miner"));
        Assert.Equal(ledger.GetStaked("miner"), restored.GetStaked("miner"));
        Assert.Equal(ledger.GetNonce("miner"), restored.GetNonce("miner"));
        Assert.Equal(ledger.TotalStakedMinor, restored.TotalStakedMinor);
        Assert.True(restored.VerifyIntegrity().Success);

        Assert.True(restored.MineBlock("miner", 4).Success);
        Assert.Empty(restored.Mempool);
        Assert.Equal(100L, restored.GetBalance("alice"));
        Assert.True(restored.VerifyIntegrity().Success);
    }
}
