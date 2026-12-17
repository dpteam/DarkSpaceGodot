using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Economy.Currencies;

/// <summary>
/// Правила реестра Архикоина: предел эмиссии, награда за блок, халвинг, сложность,
/// минимальный газ, доля стейкеров и лимиты пула/блоков.
/// </summary>
/// <remarks>
/// По умолчанию: 21 000 000 Архикоинов, награда 500 AC за блок, халвинг каждые 21 000 блоков
/// (геометрическая сумма как раз даёт предел), сложность 8 ведущих нулевых бит SHA-256.
/// Все значения можно переопределить (например, в тестах или песочнице) и нормализовать
/// через <see cref="Normalize"/>.
/// </remarks>
public sealed class ArchicoinRules
{
    /// <summary>Минорных единиц в одном Архикоине (10^8).</summary>
    public const long CoinMinor = 100_000_000L;

    private const int MaxHalvings = 63;

    /// <summary>Предел эмиссии в минорных единицах (21 млн AC).</summary>
    public long MaxSupplyMinor { get; set; } = 21_000_000L * CoinMinor;

    /// <summary>Начальная награда за блок в минорных единицах (500 AC).</summary>
    public long InitialRewardMinor { get; set; } = 500L * CoinMinor;

    /// <summary>Интервал халвинга в блоках.</summary>
    public long HalvingIntervalBlocks { get; set; } = 21_000L;

    /// <summary>Сложность майнинга: число ведущих нулевых бит SHA-256 (0..24).</summary>
    public int MiningDifficultyBits { get; set; } = 8;

    /// <summary>Минимальная комиссия транзакции (газ), минорные единицы.</summary>
    public long MinimumTransactionFeeMinor { get; set; } = 100L;

    /// <summary>Дополнительная комиссия в базисных пунктах от суммы.</summary>
    public int FeeBps { get; set; } = 10;

    /// <summary>Доля комиссий блока, идущая стейкерам, в базисных пунктах (10000 = 100%).</summary>
    public int StakerFeeShareBps { get; set; } = 5_000;

    /// <summary>Максимум транзакций в одном блоке.</summary>
    public int MaxTransactionsPerBlock { get; set; } = 64;

    /// <summary>Максимум транзакций в пуле неподтверждённых.</summary>
    public int MaxMempoolTransactions { get; set; } = 128;

    /// <summary>Максимум блоков в реестре (защита сохранения от разрастания).</summary>
    public int MaxBlocks { get; set; } = 100_000;

    /// <summary>Нормализует правила в допустимые диапазоны.</summary>
    public void Normalize()
    {
        MaxSupplyMinor = Math.Clamp(MaxSupplyMinor, 0L, CurrencyLimits.MaxAmountMinor);
        InitialRewardMinor = Math.Clamp(InitialRewardMinor, 0L, CurrencyLimits.MaxAmountMinor);
        HalvingIntervalBlocks = Math.Clamp(HalvingIntervalBlocks, 1L, 10_000_000L);
        MiningDifficultyBits = Math.Clamp(MiningDifficultyBits, 0, 24);
        MinimumTransactionFeeMinor = Math.Clamp(MinimumTransactionFeeMinor, 0L, CurrencyLimits.MaxAmountMinor);
        FeeBps = Math.Clamp(FeeBps, 0, 5_000);
        StakerFeeShareBps = Math.Clamp(StakerFeeShareBps, 0, 10_000);
        MaxTransactionsPerBlock = Math.Clamp(MaxTransactionsPerBlock, 1, 256);
        MaxMempoolTransactions = Math.Clamp(MaxMempoolTransactions, 1, 2048);
        MaxBlocks = Math.Clamp(MaxBlocks, 1, 1_000_000);
    }

    /// <summary>Создаёт копию правил.</summary>
    public ArchicoinRules Clone() => new()
    {
        MaxSupplyMinor = MaxSupplyMinor,
        InitialRewardMinor = InitialRewardMinor,
        HalvingIntervalBlocks = HalvingIntervalBlocks,
        MiningDifficultyBits = MiningDifficultyBits,
        MinimumTransactionFeeMinor = MinimumTransactionFeeMinor,
        FeeBps = FeeBps,
        StakerFeeShareBps = StakerFeeShareBps,
        MaxTransactionsPerBlock = MaxTransactionsPerBlock,
        MaxMempoolTransactions = MaxMempoolTransactions,
        MaxBlocks = MaxBlocks,
    };

    /// <summary>
    /// Возвращает награду за блок на высоте <paramref name="blockHeight"/> с учётом халвинга
    /// (без учёта оставшегося предела эмиссии).
    /// </summary>
    /// <param name="blockHeight">Высота блока (генезис — 0, награды нет).</param>
    public long BlockRewardMinor(long blockHeight)
    {
        if (blockHeight <= 0 || InitialRewardMinor <= 0 || HalvingIntervalBlocks <= 0)
        {
            return 0;
        }

        // Блоки 1..HalvingIntervalBlocks получают полную награду, затем награда делится вдвое.
        long halvings = (blockHeight - 1L) / HalvingIntervalBlocks;
        if (halvings >= MaxHalvings)
        {
            return 0;
        }

        return InitialRewardMinor >> (int)halvings;
    }

    /// <summary>Минимальная комиссия для транзакции на сумму <paramref name="amountMinor"/>.</summary>
    /// <param name="amountMinor">Сумма транзакции в минорных единицах.</param>
    public long MinimumFeeFor(long amountMinor)
    {
        long baseFee = MinimumTransactionFeeMinor;
        if (amountMinor <= 0 || FeeBps <= 0)
        {
            return baseFee;
        }

        Int128 product = (Int128)amountMinor * FeeBps;
        Int128 fee = (product + 9999) / 10000;
        long proportional = fee > long.MaxValue ? long.MaxValue : (long)fee;
        return Math.Max(baseFee, proportional);
    }
}

/// <summary>Транзакция реестра Архикоина (перевод, стейк или вывод из стейка).</summary>
public sealed class ArchicoinTransaction
{
    /// <summary>Вид транзакции.</summary>
    public ArchicoinTransactionKind Kind { get; set; }

    /// <summary>Адрес отправителя.</summary>
    public string From { get; set; } = string.Empty;

    /// <summary>Адрес получателя (для перевода; для стейка/вывода пусто).</summary>
    public string To { get; set; } = string.Empty;

    /// <summary>Сумма в минорных единицах.</summary>
    public long AmountMinor { get; set; }

    /// <summary>Комиссия (газ) в минорных единицах.</summary>
    public long FeeMinor { get; set; }

    /// <summary>Порядковый номер транзакции отправителя (nonce).</summary>
    public long Nonce { get; set; }

    /// <summary>Тик/день подачи транзакции.</summary>
    public long Tick { get; set; }

    /// <summary>Примечание к транзакции.</summary>
    public string Memo { get; set; } = string.Empty;

    /// <summary>Детерминированный идентификатор транзакции (SHA-256 канонических полей).</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Создаёт транзакцию с вычисленным идентификатором.</summary>
    /// <param name="kind">Вид транзакции.</param>
    /// <param name="from">Адрес отправителя.</param>
    /// <param name="to">Адрес получателя (пусто для стейка/вывода).</param>
    /// <param name="amountMinor">Сумма.</param>
    /// <param name="feeMinor">Комиссия.</param>
    /// <param name="nonce">Номер транзакции отправителя.</param>
    /// <param name="tick">Тик подачи.</param>
    /// <param name="memo">Примечание.</param>
    public static ArchicoinTransaction Create(
        ArchicoinTransactionKind kind,
        string from,
        string to,
        long amountMinor,
        long feeMinor,
        long nonce,
        long tick,
        string? memo = null)
    {
        var transaction = new ArchicoinTransaction
        {
            Kind = kind,
            From = (from ?? string.Empty).Trim(),
            To = (to ?? string.Empty).Trim(),
            AmountMinor = amountMinor,
            FeeMinor = feeMinor,
            Nonce = nonce,
            Tick = tick,
            Memo = CurrencyWallet.NormalizeMemo(memo),
        };
        transaction.Id = transaction.ComputeId();
        return transaction;
    }

    /// <summary>Вычисляет канонический идентификатор по текущим полям.</summary>
    public string ComputeId()
        => CurrencyHash.Sha256Hex(CurrencyHash.TransactionPayload(
            Kind, From ?? string.Empty, To ?? string.Empty, AmountMinor, FeeMinor, Nonce, Tick, Memo ?? string.Empty));

    /// <summary>Создаёт глубокую копию транзакции.</summary>
    public ArchicoinTransaction Clone() => new()
    {
        Kind = Kind,
        From = From,
        To = To,
        AmountMinor = AmountMinor,
        FeeMinor = FeeMinor,
        Nonce = Nonce,
        Tick = Tick,
        Memo = Memo,
        Id = Id,
    };
}

/// <summary>Блок реестра Архикоина с хешем заголовка и списком транзакций.</summary>
public sealed class ArchicoinBlock
{
    /// <summary>Высота блока (генезис — 0).</summary>
    public long Index { get; set; }

    /// <summary>Тик/день мира, в который добыт блок.</summary>
    public long Tick { get; set; }

    /// <summary>Хеш предыдущего блока.</summary>
    public string PreviousHash { get; set; } = string.Empty;

    /// <summary>Адрес майнера/валидатора.</summary>
    public string Miner { get; set; } = string.Empty;

    /// <summary>Подобранный nonce.</summary>
    public ulong Nonce { get; set; }

    /// <summary>Сложность блока (ведущие нулевые биты).</summary>
    public int DifficultyBits { get; set; }

    /// <summary>Эмиссия (награда за блок) в минорных единицах.</summary>
    public long RewardMinor { get; set; }

    /// <summary>Суммарные комиссии транзакций блока в минорных единицах.</summary>
    public long FeesMinor { get; set; }

    /// <summary>Транзакции блока в порядке применения.</summary>
    public List<ArchicoinTransaction> Transactions { get; set; } = new();

    /// <summary>Хеш блока (SHA-256 заголовка и идентификаторов транзакций).</summary>
    public string Hash { get; set; } = string.Empty;

    /// <summary>Создаёт глубокую копию блока.</summary>
    public ArchicoinBlock Clone()
    {
        var copy = new ArchicoinBlock
        {
            Index = Index,
            Tick = Tick,
            PreviousHash = PreviousHash,
            Miner = Miner,
            Nonce = Nonce,
            DifficultyBits = DifficultyBits,
            RewardMinor = RewardMinor,
            FeesMinor = FeesMinor,
            Hash = Hash,
            Transactions = new List<ArchicoinTransaction>(Transactions?.Count ?? 0),
        };
        if (Transactions is not null)
        {
            for (int i = 0; i < Transactions.Count; i++)
            {
                if (Transactions[i] is not null)
                {
                    copy.Transactions.Add(Transactions[i].Clone());
                }
            }
        }

        return copy;
    }
}

/// <summary>Сохраняемое представление реестра Архикоина: правила, блоки и пул транзакций.</summary>
public sealed class ArchicoinSave
{
    /// <summary>Правила реестра.</summary>
    public ArchicoinRules Rules { get; set; } = new();

    /// <summary>Блоки цепи, начиная с генезиса.</summary>
    public List<ArchicoinBlock> Blocks { get; set; } = new();

    /// <summary>Неподтверждённые транзакции пула.</summary>
    public List<ArchicoinTransaction> Mempool { get; set; } = new();
}
