using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;

namespace DarkSpace.Core.Economy.Currencies;

/// <summary>
/// Детерминированный локальный реестр Архикоина: цепочка блоков с SHA-256, майнинг
/// с халвингом и пределом эмиссии, комиссии/газ, стейк и распределение комиссий.
/// </summary>
/// <remarks>
/// <para>
/// Реестр — локальный/хост-авторитетный (без сети и реальных денег). Генезис-блок создаётся
/// из мирового сида; каждый следующий блок добывается подбором nonce к хешу заголовка со
/// сложностью <see cref="ArchicoinRules.MiningDifficultyBits"/>. Награда за блок уменьшается
/// вдвое каждые <see cref="ArchicoinRules.HalvingIntervalBlocks"/> блоков и никогда не
/// превышает остаток предела эмиссии <see cref="ArchicoinRules.MaxSupplyMinor"/>.
/// </para>
/// <para>
/// Транзакции упорядочены по nonce отправителя; при майнинге выбираются по убыванию комиссии
/// (при равенстве — по идентификатору), что детерминированно. Часть комиссий блока получают
/// стейкеры пропорционально стейку на конец блока, остаток и «пыль» округления — майнер.
/// Стейк не создаёт новой эмиссии: все монеты появляются только из награды за блок.
/// </para>
/// </remarks>
public sealed class ArchicoinLedger
{
    private readonly ArchicoinRules _rules;
    private readonly List<ArchicoinBlock> _blocks = new();
    private readonly List<ArchicoinTransaction> _mempool = new();
    private readonly SortedDictionary<string, long> _balances = new(StringComparer.Ordinal);
    private readonly SortedDictionary<string, long> _staked = new(StringComparer.Ordinal);
    private readonly SortedDictionary<string, long> _nonces = new(StringComparer.Ordinal);

    private ArchicoinLedger(ArchicoinRules rules)
    {
        _rules = rules;
    }

    /// <summary>Копия правил реестра.</summary>
    public ArchicoinRules Rules => _rules.Clone();

    /// <summary>Блоки цепи, начиная с генезиса.</summary>
    public IReadOnlyList<ArchicoinBlock> Blocks => _blocks;

    /// <summary>Неподтверждённые транзакции пула в порядке добавления.</summary>
    public IReadOnlyList<ArchicoinTransaction> Mempool => _mempool;

    /// <summary>Балансы адресов (доступные монеты) в минорных единицах.</summary>
    public IReadOnlyDictionary<string, long> Balances => _balances;

    /// <summary>Застейканные суммы адресов в минорных единицах.</summary>
    public IReadOnlyDictionary<string, long> Staked => _staked;

    /// <summary>Подтверждённые номера транзакций (nonce) адресов.</summary>
    public IReadOnlyDictionary<string, long> Nonces => _nonces;

    /// <summary>Всего выпущено монет (сумма наград за блоки) в минорных единицах.</summary>
    public long MintedMinor { get; private set; }

    /// <summary>Хеш последнего блока (он же хеш реестра).</summary>
    public string LedgerHash => _blocks.Count == 0 ? CurrencyHash.ZeroHash : _blocks[^1].Hash;

    /// <summary>Награда, которую получит следующий блок с учётом халвинга и остатка предела эмиссии.</summary>
    public long NextBlockRewardMinor
    {
        get
        {
            long emission = _rules.BlockRewardMinor(_blocks.Count);
            long remaining = _rules.MaxSupplyMinor > MintedMinor ? _rules.MaxSupplyMinor - MintedMinor : 0L;
            return Math.Min(emission, remaining);
        }
    }

    /// <summary>Суммарно застейкано в минорных единицах.</summary>
    public long TotalStakedMinor
    {
        get
        {
            long total = 0;
            foreach (KeyValuePair<string, long> pair in _staked)
            {
                total = checked(total + pair.Value);
            }

            return total;
        }
    }

    /// <summary>Создаёт реестр с генезис-блоком по мировому сиду (без премайна).</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="rules">Правила реестра (<see langword="null"/> — по умолчанию).</param>
    public static ArchicoinLedger CreateGenesis(ulong worldSeed, ArchicoinRules? rules = null)
    {
        ArchicoinRules normalized = rules is null ? new ArchicoinRules() : rules.Clone();
        normalized.Normalize();
        var ledger = new ArchicoinLedger(normalized);
        string seedHex = worldSeed.ToString("x16", System.Globalization.CultureInfo.InvariantCulture);
        var genesis = new ArchicoinBlock
        {
            Index = 0,
            Tick = 0,
            PreviousHash = CurrencyHash.ZeroHash,
            Miner = "genesis:" + seedHex,
            Nonce = 0,
            DifficultyBits = 0,
            RewardMinor = 0,
            FeesMinor = 0,
            Transactions = new List<ArchicoinTransaction>(),
        };
        genesis.Hash = CurrencyHash.ComputeBlockHash(genesis);
        ledger._blocks.Add(genesis);
        return ledger;
    }

    /// <summary>Возвращает доступный баланс адреса (0 для неизвестного).</summary>
    /// <param name="address">Адрес.</param>
    public long GetBalance(string? address)
    {
        string normalized = NormalizeAddress(address);
        return _balances.TryGetValue(normalized, out long value) ? value : 0L;
    }

    /// <summary>Возвращает застейканную сумму адреса (0 для неизвестного).</summary>
    /// <param name="address">Адрес.</param>
    public long GetStaked(string? address)
    {
        string normalized = NormalizeAddress(address);
        return _staked.TryGetValue(normalized, out long value) ? value : 0L;
    }

    /// <summary>Возвращает подтверждённый nonce адреса (0 для нового адреса).</summary>
    /// <param name="address">Адрес.</param>
    public long GetNonce(string? address)
    {
        string normalized = NormalizeAddress(address);
        return _nonces.TryGetValue(normalized, out long value) ? value : 0L;
    }

    /// <summary>Число неподтверждённых транзакций адреса в пуле.</summary>
    /// <param name="address">Адрес.</param>
    public int PendingCount(string? address)
    {
        string normalized = NormalizeAddress(address);
        int count = 0;
        for (int i = 0; i < _mempool.Count; i++)
        {
            if (string.Equals(_mempool[i].From, normalized, StringComparison.Ordinal))
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>
    /// Доступный баланс с учётом неподтверждённых исходящих транзакций пула.
    /// </summary>
    /// <param name="address">Адрес.</param>
    public long AvailableBalance(string? address)
    {
        string normalized = NormalizeAddress(address);
        if (normalized.Length == 0)
        {
            return 0L;
        }

        var balances = new SortedDictionary<string, long>(_balances, StringComparer.Ordinal);
        var staked = new SortedDictionary<string, long>(_staked, StringComparer.Ordinal);
        var nonces = new SortedDictionary<string, long>(_nonces, StringComparer.Ordinal);
        for (int i = 0; i < _mempool.Count; i++)
        {
            if (!TryValidatePendingTransaction(_mempool[i], _rules, balances, staked, nonces, out _, out _))
            {
                return GetBalance(normalized);
            }
        }

        return balances.TryGetValue(normalized, out long value) ? value : 0L;
    }

    /// <summary>
    /// Ставит перевод в пул неподтверждённых транзакций с проверкой адресов, суммы, газа и остатка.
    /// </summary>
    /// <param name="from">Адрес отправителя.</param>
    /// <param name="to">Адрес получателя.</param>
    /// <param name="amountMinor">Сумма перевода в минорных единицах.</param>
    /// <param name="feeMinor">Комиссия (газ) в минорных единицах.</param>
    /// <param name="tick">Тик/день подачи.</param>
    /// <param name="memo">Необязательное примечание.</param>
    /// <returns>Созданная транзакция с назначенным nonce или отказ.</returns>
    public CurrencyResult<ArchicoinTransaction> SubmitTransfer(
        string from,
        string to,
        long amountMinor,
        long feeMinor,
        long tick,
        string? memo = null)
        => Submit(ArchicoinTransactionKind.Transfer, from, to, amountMinor, feeMinor, tick, memo);

    /// <summary>Ставит постановку монет в стейк в пул неподтверждённых транзакций.</summary>
    /// <param name="from">Адрес владельца.</param>
    /// <param name="amountMinor">Сумма стейка в минорных единицах.</param>
    /// <param name="feeMinor">Комиссия (газ) в минорных единицах.</param>
    /// <param name="tick">Тик/день подачи.</param>
    /// <param name="memo">Необязательное примечание.</param>
    public CurrencyResult<ArchicoinTransaction> SubmitStake(
        string from,
        long amountMinor,
        long feeMinor,
        long tick,
        string? memo = null)
        => Submit(ArchicoinTransactionKind.Stake, from, string.Empty, amountMinor, feeMinor, tick, memo);

    /// <summary>Ставит вывод монет из стейка в пул неподтверждённых транзакций.</summary>
    /// <param name="from">Адрес владельца.</param>
    /// <param name="amountMinor">Сумма вывода в минорных единицах.</param>
    /// <param name="feeMinor">Комиссия (газ) в минорных единицах.</param>
    /// <param name="tick">Тик/день подачи.</param>
    /// <param name="memo">Необязательное примечание.</param>
    public CurrencyResult<ArchicoinTransaction> SubmitUnstake(
        string from,
        long amountMinor,
        long feeMinor,
        long tick,
        string? memo = null)
        => Submit(ArchicoinTransactionKind.Unstake, from, string.Empty, amountMinor, feeMinor, tick, memo);

    private CurrencyResult<ArchicoinTransaction> Submit(
        ArchicoinTransactionKind kind,
        string from,
        string to,
        long amountMinor,
        long feeMinor,
        long tick,
        string? memo)
    {
        string normalizedFrom = NormalizeAddress(from);
        string normalizedTo = NormalizeAddress(to);
        if (!CurrencyWallet.IsValidId(normalizedFrom))
        {
            return CurrencyMessages.Fail<ArchicoinTransaction>(
                CurrencyErrorCode.InvalidAddress, "Адрес отправителя некорректен.");
        }

        if (kind == ArchicoinTransactionKind.Transfer)
        {
            if (!CurrencyWallet.IsValidId(normalizedTo))
            {
                return CurrencyMessages.Fail<ArchicoinTransaction>(
                    CurrencyErrorCode.InvalidAddress, "Адрес получателя некорректен.");
            }

            if (string.Equals(normalizedFrom, normalizedTo, StringComparison.Ordinal))
            {
                return CurrencyMessages.Fail<ArchicoinTransaction>(
                    CurrencyErrorCode.InvalidTransaction, "Отправитель и получатель совпадают.");
            }
        }

        if (amountMinor <= 0)
        {
            return CurrencyMessages.Fail<ArchicoinTransaction>(
                CurrencyErrorCode.InvalidAmount, "Сумма транзакции должна быть положительной.");
        }

        if (amountMinor > CurrencyLimits.MaxAmountMinor)
        {
            return CurrencyMessages.Fail<ArchicoinTransaction>(CurrencyErrorCode.AmountTooLarge);
        }

        if (feeMinor < 0 || feeMinor > CurrencyLimits.MaxAmountMinor)
        {
            return CurrencyMessages.Fail<ArchicoinTransaction>(
                CurrencyErrorCode.InvalidAmount, "Комиссия транзакции некорректна.");
        }

        long minimumFee = _rules.MinimumFeeFor(amountMinor);
        if (feeMinor < minimumFee)
        {
            return CurrencyMessages.Fail<ArchicoinTransaction>(
                CurrencyErrorCode.FeeTooLow,
                "Комиссия ниже минимальной: нужно не меньше " + minimumFee.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".");
        }

        if (tick < 0)
        {
            return CurrencyMessages.Fail<ArchicoinTransaction>(
                CurrencyErrorCode.InvalidTransaction, "Тик транзакции не может быть отрицательным.");
        }

        if (_mempool.Count >= _rules.MaxMempoolTransactions)
        {
            return CurrencyMessages.Fail<ArchicoinTransaction>(CurrencyErrorCode.MempoolFull);
        }

        if (_blocks.Count >= _rules.MaxBlocks)
        {
            return CurrencyMessages.Fail<ArchicoinTransaction>(
                CurrencyErrorCode.InvalidState, "Реестр Архикоина достиг лимита блоков.");
        }

        var balances = new SortedDictionary<string, long>(_balances, StringComparer.Ordinal);
        var staked = new SortedDictionary<string, long>(_staked, StringComparer.Ordinal);
        var nonces = new SortedDictionary<string, long>(_nonces, StringComparer.Ordinal);
        for (int i = 0; i < _mempool.Count; i++)
        {
            if (!TryValidatePendingTransaction(_mempool[i], _rules, balances, staked, nonces, out CurrencyErrorCode pendingCode, out string pendingError))
            {
                return CurrencyMessages.Fail<ArchicoinTransaction>(
                    pendingCode == CurrencyErrorCode.None ? CurrencyErrorCode.InvalidState : pendingCode,
                    "Пул транзакций несогласован: " + pendingError);
            }
        }

        long nonce = nonces.TryGetValue(normalizedFrom, out long currentNonce) ? currentNonce : 0L;
        ArchicoinTransaction transaction = ArchicoinTransaction.Create(
            kind, normalizedFrom, normalizedTo, amountMinor, feeMinor, nonce, tick, memo);
        if (!TryValidatePendingTransaction(transaction, _rules, balances, staked, nonces, out CurrencyErrorCode code, out string error))
        {
            return CurrencyMessages.Fail<ArchicoinTransaction>(code, error);
        }

        _mempool.Add(transaction);
        return CurrencyResult<ArchicoinTransaction>.Ok(transaction);
    }

    /// <summary>
    /// Добывает следующий блок: отбирает транзакции пула, начисляет награду с халвингом,
    /// распределяет комиссии стейкерам и майнеру и подбирает nonce под сложность.
    /// </summary>
    /// <param name="minerAddress">Адрес майнера (получает награду и долю комиссий).</param>
    /// <param name="tick">Тик/день мира для блока.</param>
    /// <returns>Добытый блок или отказ; при отказе реестр не изменяется.</returns>
    public CurrencyResult<ArchicoinBlock> MineBlock(string minerAddress, long tick)
    {
        string miner = NormalizeAddress(minerAddress);
        if (!CurrencyWallet.IsValidId(miner))
        {
            return CurrencyMessages.Fail<ArchicoinBlock>(
                CurrencyErrorCode.InvalidAddress, "Адрес майнера некорректен.");
        }

        if (tick < 0)
        {
            return CurrencyMessages.Fail<ArchicoinBlock>(
                CurrencyErrorCode.InvalidBlock, "Тик блока не может быть отрицательным.");
        }

        if (_blocks.Count == 0)
        {
            return CurrencyMessages.Fail<ArchicoinBlock>(
                CurrencyErrorCode.InvalidLedger, "В реестре нет генезис-блока.");
        }

        if (_blocks.Count >= _rules.MaxBlocks)
        {
            return CurrencyMessages.Fail<ArchicoinBlock>(
                CurrencyErrorCode.InvalidState, "Реестр Архикоина достиг лимита блоков.");
        }

        var balances = new SortedDictionary<string, long>(_balances, StringComparer.Ordinal);
        var staked = new SortedDictionary<string, long>(_staked, StringComparer.Ordinal);
        var nonces = new SortedDictionary<string, long>(_nonces, StringComparer.Ordinal);

        var candidates = new List<ArchicoinTransaction>(_mempool);
        candidates.Sort((left, right) =>
        {
            int byFee = right.FeeMinor.CompareTo(left.FeeMinor);
            return byFee != 0 ? byFee : string.CompareOrdinal(left.Id, right.Id);
        });

        var accepted = new List<ArchicoinTransaction>();
        long totalFees = 0;
        for (int i = 0; i < candidates.Count && accepted.Count < _rules.MaxTransactionsPerBlock; i++)
        {
            ArchicoinTransaction candidate = candidates[i];
            if (!TryApplyTransaction(candidate, _rules, balances, staked, nonces, out _, out _))
            {
                continue;
            }

            if (!CurrencyMath.TryAdd(totalFees, candidate.FeeMinor, out totalFees))
            {
                return CurrencyMessages.Fail<ArchicoinBlock>(CurrencyErrorCode.Overflow);
            }

            accepted.Add(candidate);
        }

        if (!TryDistributeFees(totalFees, balances, staked, _rules.StakerFeeShareBps, out long minerFeeShare, out CurrencyErrorCode feeCode, out string feeError))
        {
            return CurrencyMessages.Fail<ArchicoinBlock>(feeCode, feeError);
        }

        long emission = _rules.BlockRewardMinor(_blocks.Count);
        long remaining = _rules.MaxSupplyMinor > MintedMinor ? _rules.MaxSupplyMinor - MintedMinor : 0L;
        long reward = Math.Min(emission, remaining);
        if (!TryCredit(balances, miner, reward, out long minerAfterReward)
            || !TryCreditBalance(minerAfterReward, minerFeeShare, out long minerFinal))
        {
            return CurrencyMessages.Fail<ArchicoinBlock>(CurrencyErrorCode.Overflow);
        }

        SetBalance(balances, miner, minerFinal);
        long newMinted = MintedMinor;
        if (!CurrencyMath.TryAdd(newMinted, reward, out newMinted) || newMinted > _rules.MaxSupplyMinor)
        {
            return CurrencyMessages.Fail<ArchicoinBlock>(CurrencyErrorCode.CapReached);
        }

        var block = new ArchicoinBlock
        {
            Index = _blocks.Count,
            Tick = tick,
            PreviousHash = LedgerHash,
            Miner = miner,
            Nonce = 0,
            DifficultyBits = _rules.MiningDifficultyBits,
            RewardMinor = reward,
            FeesMinor = totalFees,
            Transactions = accepted,
            Hash = string.Empty,
        };

        bool mined = false;
        ulong nonce = 0;
        while (true)
        {
            block.Nonce = nonce;
            string hash = CurrencyHash.ComputeBlockHash(block);
            if (CurrencyHash.MeetsDifficulty(hash, block.DifficultyBits))
            {
                block.Hash = hash;
                mined = true;
                break;
            }

            if (nonce == ulong.MaxValue)
            {
                break;
            }

            nonce++;
        }

        if (!mined)
        {
            return CurrencyMessages.Fail<ArchicoinBlock>(
                CurrencyErrorCode.InvalidBlock, "Не удалось подобрать nonce блока.");
        }

        _blocks.Add(block);
        if (accepted.Count > 0)
        {
            var included = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < accepted.Count; i++)
            {
                included.Add(accepted[i].Id);
            }

            _mempool.RemoveAll(transaction => included.Contains(transaction.Id));
        }

        ReplaceState(balances, staked, nonces);
        MintedMinor = newMinted;
        return CurrencyResult<ArchicoinBlock>.Ok(block);
    }

    /// <summary>
    /// Проверяет целостность реестра: хеш-цепочку, сложность, переигранные транзакции,
    /// эмиссию, балансы, стейк и пул транзакций.
    /// </summary>
    public CurrencyResult VerifyIntegrity()
    {
        if (!TryReplay(_rules, _blocks, out ArchicoinLedger? rebuilt, out string error) || rebuilt is null)
        {
            return CurrencyMessages.Fail(CurrencyErrorCode.InvalidLedger, error);
        }

        if (!string.Equals(rebuilt.LedgerHash, LedgerHash, StringComparison.Ordinal)
            || rebuilt.MintedMinor != MintedMinor
            || !DictionariesEqual(rebuilt._balances, _balances)
            || !DictionariesEqual(rebuilt._staked, _staked)
            || !DictionariesEqual(rebuilt._nonces, _nonces))
        {
            return CurrencyMessages.Fail(
                CurrencyErrorCode.InvalidLedger, "Состояние реестра не совпадает с переигранной цепочкой блоков.");
        }

        var balances = new SortedDictionary<string, long>(_balances, StringComparer.Ordinal);
        var staked = new SortedDictionary<string, long>(_staked, StringComparer.Ordinal);
        var nonces = new SortedDictionary<string, long>(_nonces, StringComparer.Ordinal);
        for (int i = 0; i < _mempool.Count; i++)
        {
            if (!TryValidatePendingTransaction(_mempool[i], _rules, balances, staked, nonces, out _, out string mempoolError))
            {
                return CurrencyMessages.Fail(
                    CurrencyErrorCode.InvalidLedger, "Пул транзакций повреждён: " + mempoolError);
            }
        }

        return CurrencyResult.Ok();
    }

    /// <summary>Создаёт сохраняемое представление реестра (глубокие копии).</summary>
    public ArchicoinSave ToSave()
    {
        var save = new ArchicoinSave
        {
            Rules = _rules.Clone(),
            Blocks = new List<ArchicoinBlock>(_blocks.Count),
            Mempool = new List<ArchicoinTransaction>(_mempool.Count),
        };
        for (int i = 0; i < _blocks.Count; i++)
        {
            save.Blocks.Add(_blocks[i].Clone());
        }

        for (int i = 0; i < _mempool.Count; i++)
        {
            save.Mempool.Add(_mempool[i].Clone());
        }

        return save;
    }

    /// <summary>
    /// Восстанавливает реестр из сохранения с полной проверкой цепочки, переигровкой
    /// состояния и проверкой пула транзакций.
    /// </summary>
    /// <param name="save">Сохранённый реестр.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="save"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если цепочка, блоки, пул или эмиссия повреждены.</exception>
    public static ArchicoinLedger Restore(ArchicoinSave save)
    {
        ArgumentNullException.ThrowIfNull(save);
        ArchicoinRules rules = save.Rules is null ? new ArchicoinRules() : save.Rules.Clone();
        rules.Normalize();
        if (!TryReplay(rules, save.Blocks, out ArchicoinLedger? ledger, out string error) || ledger is null)
        {
            throw new InvalidDataException("Реестр Архикоина повреждён: " + error);
        }

        if (save.Mempool is not null)
        {
            if (save.Mempool.Count > rules.MaxMempoolTransactions)
            {
                throw new InvalidDataException("Пул транзакций Архикоина превышает лимит.");
            }

            var balances = new SortedDictionary<string, long>(ledger._balances, StringComparer.Ordinal);
            var staked = new SortedDictionary<string, long>(ledger._staked, StringComparer.Ordinal);
            var nonces = new SortedDictionary<string, long>(ledger._nonces, StringComparer.Ordinal);
            for (int i = 0; i < save.Mempool.Count; i++)
            {
                ArchicoinTransaction? transaction = save.Mempool[i];
                if (transaction is null)
                {
                    throw new InvalidDataException("Пул транзакций Архикоина содержит пустую запись.");
                }

                if (!TryValidatePendingTransaction(transaction, rules, balances, staked, nonces, out _, out string mempoolError))
                {
                    throw new InvalidDataException("Транзакция пула Архикоина повреждена: " + mempoolError);
                }

                ledger._mempool.Add(transaction.Clone());
            }
        }

        return ledger;
    }

    private static bool TryReplay(
        ArchicoinRules rules,
        IReadOnlyList<ArchicoinBlock>? blocks,
        out ArchicoinLedger? ledger,
        out string error)
    {
        ledger = null;
        error = string.Empty;
        if (blocks is null || blocks.Count == 0)
        {
            error = "реестр пуст (нет генезис-блока).";
            return false;
        }

        if (blocks.Count > rules.MaxBlocks)
        {
            error = "число блоков превышает лимит.";
            return false;
        }

        var balances = new SortedDictionary<string, long>(StringComparer.Ordinal);
        var staked = new SortedDictionary<string, long>(StringComparer.Ordinal);
        var nonces = new SortedDictionary<string, long>(StringComparer.Ordinal);
        long minted = 0;
        string previousHash = CurrencyHash.ZeroHash;
        var clonedBlocks = new List<ArchicoinBlock>(blocks.Count);

        for (int i = 0; i < blocks.Count; i++)
        {
            ArchicoinBlock? block = blocks[i];
            if (block is null)
            {
                error = "блок " + i.ToString(System.Globalization.CultureInfo.InvariantCulture) + " отсутствует.";
                return false;
            }

            if (block.Index != i)
            {
                error = "нарушен порядок блоков на высоте " + i.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".";
                return false;
            }

            if (!string.Equals(block.PreviousHash, previousHash, StringComparison.Ordinal))
            {
                error = "разорвана хеш-цепочка на блоке " + i.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".";
                return false;
            }

            if (!CurrencyWallet.IsValidId(block.Miner))
            {
                error = "некорректный адрес майнера в блоке " + i.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".";
                return false;
            }

            if (block.Transactions is null)
            {
                error = "список транзакций блока отсутствует.";
                return false;
            }

            string expectedHash = CurrencyHash.ComputeBlockHash(block);
            if (!string.Equals(block.Hash, expectedHash, StringComparison.Ordinal))
            {
                error = "хеш блока " + i.ToString(System.Globalization.CultureInfo.InvariantCulture) + " не совпадает с заголовком.";
                return false;
            }

            if (i == 0)
            {
                if (block.RewardMinor != 0 || block.FeesMinor != 0 || block.Transactions.Count != 0 || block.DifficultyBits != 0)
                {
                    error = "генезис-блок некорректен.";
                    return false;
                }
            }
            else
            {
                if (block.Tick < 0)
                {
                    error = "отрицательный тик блока.";
                    return false;
                }

                if (block.DifficultyBits != rules.MiningDifficultyBits
                    || !CurrencyHash.MeetsDifficulty(block.Hash, block.DifficultyBits))
                {
                    error = "сложность блока " + i.ToString(System.Globalization.CultureInfo.InvariantCulture) + " не выполнена.";
                    return false;
                }

                if (block.Transactions.Count > rules.MaxTransactionsPerBlock)
                {
                    error = "в блоке слишком много транзакций.";
                    return false;
                }

                long fees = 0;
                for (int t = 0; t < block.Transactions.Count; t++)
                {
                    ArchicoinTransaction? transaction = block.Transactions[t];
                    if (transaction is null)
                    {
                        error = "пустая транзакция в блоке.";
                        return false;
                    }

                    if (!TryApplyTransaction(transaction, rules, balances, staked, nonces, out _, out string transactionError))
                    {
                        error = "блок " + i.ToString(System.Globalization.CultureInfo.InvariantCulture) + ": " + transactionError;
                        return false;
                    }

                    if (!CurrencyMath.TryAdd(fees, transaction.FeeMinor, out fees))
                    {
                        error = "переполнение комиссий блока.";
                        return false;
                    }
                }

                if (fees != block.FeesMinor)
                {
                    error = "сумма комиссий блока не совпадает с транзакциями.";
                    return false;
                }

                if (!TryDistributeFees(fees, balances, staked, rules.StakerFeeShareBps, out long minerShare, out _, out string feeError))
                {
                    error = feeError;
                    return false;
                }

                long emission = rules.BlockRewardMinor(i);
                long remaining = rules.MaxSupplyMinor > minted ? rules.MaxSupplyMinor - minted : 0L;
                long expectedReward = Math.Min(emission, remaining);
                if (block.RewardMinor != expectedReward)
                {
                    error = "награда блока не соответствует халвингу или пределу эмиссии.";
                    return false;
                }

                if (!TryAddBalance(balances, block.Miner, expectedReward + minerShare))
                {
                    error = "переполнение баланса майнера.";
                    return false;
                }

                minted += expectedReward;
                if (minted > rules.MaxSupplyMinor)
                {
                    error = "эмиссия превысила предел.";
                    return false;
                }
            }

            previousHash = block.Hash;
            clonedBlocks.Add(block.Clone());
        }

        Int128 total = 0;
        foreach (KeyValuePair<string, long> pair in balances)
        {
            total += pair.Value;
        }

        foreach (KeyValuePair<string, long> pair in staked)
        {
            total += pair.Value;
        }

        if (total != minted)
        {
            error = "сумма балансов и стейка не равна выпущенным монетам.";
            return false;
        }

        var built = new ArchicoinLedger(rules);
        built._blocks.AddRange(clonedBlocks);
        foreach (KeyValuePair<string, long> pair in balances)
        {
            built._balances[pair.Key] = pair.Value;
        }

        foreach (KeyValuePair<string, long> pair in staked)
        {
            built._staked[pair.Key] = pair.Value;
        }

        foreach (KeyValuePair<string, long> pair in nonces)
        {
            built._nonces[pair.Key] = pair.Value;
        }

        built.MintedMinor = minted;
        ledger = built;
        return true;
    }

    private static bool ValidateTransactionCommon(
        [NotNullWhen(true)] ArchicoinTransaction? transaction,
        ArchicoinRules rules,
        SortedDictionary<string, long> nonces,
        out string from,
        out string to,
        out long nextNonce,
        out CurrencyErrorCode code,
        out string error)
    {
        from = string.Empty;
        to = string.Empty;
        nextNonce = 0L;
        code = CurrencyErrorCode.None;
        error = string.Empty;
        if (transaction is null)
        {
            code = CurrencyErrorCode.InvalidTransaction;
            error = "транзакция отсутствует.";
            return false;
        }

        if (!Enum.IsDefined(typeof(ArchicoinTransactionKind), transaction.Kind))
        {
            code = CurrencyErrorCode.InvalidTransaction;
            error = "неизвестный вид транзакции.";
            return false;
        }

        from = transaction.From ?? string.Empty;
        to = transaction.To ?? string.Empty;
        string memo = transaction.Memo ?? string.Empty;
        if (!CurrencyWallet.IsValidId(from))
        {
            code = CurrencyErrorCode.InvalidAddress;
            error = "адрес отправителя некорректен.";
            return false;
        }

        if (!string.Equals(from, transaction.From, StringComparison.Ordinal)
            || !string.Equals(to, transaction.To, StringComparison.Ordinal)
            || !string.Equals(memo, CurrencyWallet.NormalizeMemo(memo), StringComparison.Ordinal))
        {
            code = CurrencyErrorCode.InvalidTransaction;
            error = "поля транзакции не канонизированы.";
            return false;
        }

        if (!string.Equals(transaction.Id, transaction.ComputeId(), StringComparison.Ordinal))
        {
            code = CurrencyErrorCode.InvalidTransaction;
            error = "идентификатор транзакции не совпадает с содержимым.";
            return false;
        }

        if (transaction.AmountMinor <= 0)
        {
            code = CurrencyErrorCode.InvalidAmount;
            error = "сумма транзакции должна быть положительной.";
            return false;
        }

        if (transaction.AmountMinor > CurrencyLimits.MaxAmountMinor
            || transaction.FeeMinor < 0
            || transaction.FeeMinor > CurrencyLimits.MaxAmountMinor)
        {
            code = CurrencyErrorCode.AmountTooLarge;
            error = "сумма или комиссия транзакции вне лимита.";
            return false;
        }

        long minimumFee = rules.MinimumFeeFor(transaction.AmountMinor);
        if (transaction.FeeMinor < minimumFee)
        {
            code = CurrencyErrorCode.FeeTooLow;
            error = "комиссия ниже минимальной (" + minimumFee.ToString(System.Globalization.CultureInfo.InvariantCulture) + ").";
            return false;
        }

        if (transaction.Tick < 0)
        {
            code = CurrencyErrorCode.InvalidTransaction;
            error = "тик транзакции не может быть отрицательным.";
            return false;
        }

        long expectedNonce = nonces.TryGetValue(from, out long currentNonce) ? currentNonce : 0L;
        if (transaction.Nonce != expectedNonce)
        {
            code = CurrencyErrorCode.InvalidNonce;
            error = "ожидался nonce " + expectedNonce.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".";
            return false;
        }

        if (!CurrencyMath.TryAdd(expectedNonce, 1L, out nextNonce))
        {
            code = CurrencyErrorCode.Overflow;
            error = "переполнение номера транзакции.";
            return false;
        }

        return true;
    }

    private static bool TryApplyTransaction(
        ArchicoinTransaction? transaction,
        ArchicoinRules rules,
        SortedDictionary<string, long> balances,
        SortedDictionary<string, long> staked,
        SortedDictionary<string, long> nonces,
        out CurrencyErrorCode code,
        out string error)
    {
        if (!ValidateTransactionCommon(
                transaction, rules, nonces, out string from, out string to, out long nextNonce, out code, out error))
        {
            return false;
        }

        long fromBalance = balances.TryGetValue(from, out long fromValue) ? fromValue : 0L;
        long fromStaked = staked.TryGetValue(from, out long stakedValue) ? stakedValue : 0L;
        switch (transaction.Kind)
        {
            case ArchicoinTransactionKind.Transfer:
            {
                if (!CurrencyWallet.IsValidId(to))
                {
                    code = CurrencyErrorCode.InvalidAddress;
                    error = "адрес получателя некорректен.";
                    return false;
                }

                if (string.Equals(from, to, StringComparison.Ordinal))
                {
                    code = CurrencyErrorCode.InvalidTransaction;
                    error = "отправитель и получатель совпадают.";
                    return false;
                }

                if (!CurrencyMath.TryAdd(transaction.AmountMinor, transaction.FeeMinor, out long debit)
                    || fromBalance < debit)
                {
                    code = CurrencyErrorCode.InsufficientFunds;
                    error = "недостаточно монет для перевода и комиссии.";
                    return false;
                }

                long toBalance = balances.TryGetValue(to, out long toValue) ? toValue : 0L;
                if (!CurrencyMath.TryAdd(toBalance, transaction.AmountMinor, out long newTo)
                    || newTo > CurrencyLimits.MaxAmountMinor)
                {
                    code = CurrencyErrorCode.Overflow;
                    error = "переполнение баланса получателя.";
                    return false;
                }

                SetBalance(balances, from, fromBalance - debit);
                SetBalance(balances, to, newTo);
                break;
            }

            case ArchicoinTransactionKind.Stake:
            {
                if (to.Length != 0)
                {
                    code = CurrencyErrorCode.InvalidTransaction;
                    error = "у стейка не должно быть получателя.";
                    return false;
                }

                if (!CurrencyMath.TryAdd(transaction.AmountMinor, transaction.FeeMinor, out long debit)
                    || fromBalance < debit)
                {
                    code = CurrencyErrorCode.InsufficientFunds;
                    error = "недостаточно монет для стейка и комиссии.";
                    return false;
                }

                if (!CurrencyMath.TryAdd(fromStaked, transaction.AmountMinor, out long newStaked)
                    || newStaked > CurrencyLimits.MaxAmountMinor)
                {
                    code = CurrencyErrorCode.Overflow;
                    error = "переполнение стейка.";
                    return false;
                }

                SetBalance(balances, from, fromBalance - debit);
                SetStaked(staked, from, newStaked);
                break;
            }

            case ArchicoinTransactionKind.Unstake:
            {
                if (to.Length != 0)
                {
                    code = CurrencyErrorCode.InvalidTransaction;
                    error = "у вывода из стейка не должно быть получателя.";
                    return false;
                }

                if (fromStaked < transaction.AmountMinor)
                {
                    code = CurrencyErrorCode.InsufficientFunds;
                    error = "недостаточно монет в стейке.";
                    return false;
                }

                if (fromBalance < transaction.FeeMinor)
                {
                    code = CurrencyErrorCode.InsufficientFunds;
                    error = "не хватает монет для комиссии вывода из стейка.";
                    return false;
                }

                if (!CurrencyMath.TryAdd(fromBalance, transaction.AmountMinor, out long credited)
                    || !CurrencyMath.TryAdd(credited, -transaction.FeeMinor, out long newBalance)
                    || newBalance > CurrencyLimits.MaxAmountMinor)
                {
                    code = CurrencyErrorCode.Overflow;
                    error = "переполнение баланса при выводе из стейка.";
                    return false;
                }

                SetStaked(staked, from, fromStaked - transaction.AmountMinor);
                SetBalance(balances, from, newBalance);
                break;
            }

            default:
                code = CurrencyErrorCode.InvalidTransaction;
                error = "неизвестный вид транзакции.";
                return false;
        }

        nonces[from] = nextNonce;
        return true;
    }

    /// <summary>
    /// Проверяет транзакцию по правилам пула: неподтверждённые входящие переводы не считаются
    /// доступными для траты, а поставленный в пул стейк не доступен для вывода до подтверждения.
    /// </summary>
    private static bool TryValidatePendingTransaction(
        ArchicoinTransaction? transaction,
        ArchicoinRules rules,
        SortedDictionary<string, long> spendableBalances,
        SortedDictionary<string, long> spendableStaked,
        SortedDictionary<string, long> nonces,
        out CurrencyErrorCode code,
        out string error)
    {
        if (!ValidateTransactionCommon(
                transaction, rules, nonces, out string from, out string to, out long nextNonce, out code, out error))
        {
            return false;
        }

        long fromBalance = spendableBalances.TryGetValue(from, out long fromValue) ? fromValue : 0L;
        long fromStaked = spendableStaked.TryGetValue(from, out long stakedValue) ? stakedValue : 0L;
        switch (transaction.Kind)
        {
            case ArchicoinTransactionKind.Transfer:
            {
                if (!CurrencyWallet.IsValidId(to))
                {
                    code = CurrencyErrorCode.InvalidAddress;
                    error = "адрес получателя некорректен.";
                    return false;
                }

                if (string.Equals(from, to, StringComparison.Ordinal))
                {
                    code = CurrencyErrorCode.InvalidTransaction;
                    error = "отправитель и получатель совпадают.";
                    return false;
                }

                if (!CurrencyMath.TryAdd(transaction.AmountMinor, transaction.FeeMinor, out long debit)
                    || fromBalance < debit)
                {
                    code = CurrencyErrorCode.InsufficientFunds;
                    error = "недостаточно монет для перевода и комиссии.";
                    return false;
                }

                // Входящий перевод не зачисляется в доступный баланс до подтверждения блоком.
                SetBalance(spendableBalances, from, fromBalance - debit);
                break;
            }

            case ArchicoinTransactionKind.Stake:
            {
                if (to.Length != 0)
                {
                    code = CurrencyErrorCode.InvalidTransaction;
                    error = "у стейка не должно быть получателя.";
                    return false;
                }

                if (!CurrencyMath.TryAdd(transaction.AmountMinor, transaction.FeeMinor, out long debit)
                    || fromBalance < debit)
                {
                    code = CurrencyErrorCode.InsufficientFunds;
                    error = "недостаточно монет для стейка и комиссии.";
                    return false;
                }

                SetBalance(spendableBalances, from, fromBalance - debit);
                break;
            }

            case ArchicoinTransactionKind.Unstake:
            {
                if (to.Length != 0)
                {
                    code = CurrencyErrorCode.InvalidTransaction;
                    error = "у вывода из стейка не должно быть получателя.";
                    return false;
                }

                if (fromStaked < transaction.AmountMinor)
                {
                    code = CurrencyErrorCode.InsufficientFunds;
                    error = "недостаточно монет в стейке.";
                    return false;
                }

                if (fromBalance < transaction.FeeMinor)
                {
                    code = CurrencyErrorCode.InsufficientFunds;
                    error = "не хватает монет для комиссии вывода из стейка.";
                    return false;
                }

                if (!CurrencyMath.TryAdd(fromBalance, transaction.AmountMinor, out long credited)
                    || !CurrencyMath.TryAdd(credited, -transaction.FeeMinor, out long newBalance)
                    || newBalance > CurrencyLimits.MaxAmountMinor)
                {
                    code = CurrencyErrorCode.Overflow;
                    error = "переполнение баланса при выводе из стейка.";
                    return false;
                }

                SetStaked(spendableStaked, from, fromStaked - transaction.AmountMinor);
                SetBalance(spendableBalances, from, newBalance);
                break;
            }

            default:
                code = CurrencyErrorCode.InvalidTransaction;
                error = "неизвестный вид транзакции.";
                return false;
        }

        nonces[from] = nextNonce;
        return true;
    }

    private static bool TryDistributeFees(
        long totalFees,
        SortedDictionary<string, long> balances,
        SortedDictionary<string, long> staked,
        int stakerShareBps,
        out long minerShare,
        out CurrencyErrorCode code,
        out string error)
    {
        code = CurrencyErrorCode.None;
        error = string.Empty;
        minerShare = totalFees;
        if (totalFees <= 0)
        {
            return true;
        }

        if (stakerShareBps <= 0)
        {
            return true;
        }

        Int128 totalStaked = 0;
        foreach (KeyValuePair<string, long> pair in staked)
        {
            totalStaked += pair.Value;
        }

        if (totalStaked <= 0)
        {
            return true;
        }

        Int128 pool = ((Int128)totalFees * stakerShareBps) / 10000;
        if (pool <= 0)
        {
            return true;
        }

        long stakerPool = (long)pool;
        long distributed = 0;
        foreach (KeyValuePair<string, long> pair in staked)
        {
            if (pair.Value <= 0)
            {
                continue;
            }

            long reward = (long)((Int128)stakerPool * pair.Value / totalStaked);
            if (reward <= 0)
            {
                continue;
            }

            if (!TryAddBalance(balances, pair.Key, reward))
            {
                code = CurrencyErrorCode.Overflow;
                error = "переполнение при распределении комиссий стейкерам.";
                return false;
            }

            distributed += reward;
        }

        long dust = stakerPool - distributed;
        minerShare = totalFees - stakerPool + dust;
        return true;
    }

    private static bool TryCredit(
        SortedDictionary<string, long> balances,
        string address,
        long amount,
        out long updated)
    {
        updated = 0;
        if (amount < 0)
        {
            return false;
        }

        long current = balances.TryGetValue(address, out long value) ? value : 0L;
        return CurrencyMath.TryAdd(current, amount, out updated) && updated <= CurrencyLimits.MaxAmountMinor;
    }

    private static bool TryCreditBalance(long current, long amount, out long updated)
    {
        updated = 0;
        if (amount < 0)
        {
            return false;
        }

        return CurrencyMath.TryAdd(current, amount, out updated) && updated <= CurrencyLimits.MaxAmountMinor;
    }

    private static bool TryAddBalance(SortedDictionary<string, long> balances, string address, long amount)
    {
        if (!TryCredit(balances, address, amount, out long updated))
        {
            return false;
        }

        SetBalance(balances, address, updated);
        return true;
    }

    private static void SetBalance(SortedDictionary<string, long> balances, string address, long value)
    {
        if (value == 0)
        {
            balances.Remove(address);
        }
        else
        {
            balances[address] = value;
        }
    }

    private static void SetStaked(SortedDictionary<string, long> staked, string address, long value)
    {
        if (value == 0)
        {
            staked.Remove(address);
        }
        else
        {
            staked[address] = value;
        }
    }

    private static string NormalizeAddress(string? address)
        => string.IsNullOrWhiteSpace(address) ? string.Empty : address.Trim();

    private static bool DictionariesEqual(
        SortedDictionary<string, long> left,
        SortedDictionary<string, long> right)
    {
        if (left.Count != right.Count)
        {
            return false;
        }

        foreach (KeyValuePair<string, long> pair in left)
        {
            if (!right.TryGetValue(pair.Key, out long other) || other != pair.Value)
            {
                return false;
            }
        }

        return true;
    }

    private void ReplaceState(
        SortedDictionary<string, long> balances,
        SortedDictionary<string, long> staked,
        SortedDictionary<string, long> nonces)
    {
        _balances.Clear();
        foreach (KeyValuePair<string, long> pair in balances)
        {
            _balances[pair.Key] = pair.Value;
        }

        _staked.Clear();
        foreach (KeyValuePair<string, long> pair in staked)
        {
            _staked[pair.Key] = pair.Value;
        }

        _nonces.Clear();
        foreach (KeyValuePair<string, long> pair in nonces)
        {
            _nonces[pair.Key] = pair.Value;
        }
    }
}
