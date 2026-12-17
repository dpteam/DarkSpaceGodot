using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Economy.Currencies;

/// <summary>Запись журнала кошелька, связанная хешем с предыдущей записью.</summary>
public sealed class WalletLedgerEntry
{
    /// <summary>Порядковый номер записи в журнале кошелька (с 1).</summary>
    public int Sequence { get; set; }

    /// <summary>День мира на момент операции.</summary>
    public long EpochDay { get; set; }

    /// <summary>Вид операции.</summary>
    public WalletLedgerEntryKind Kind { get; set; }

    /// <summary>Код валюты, в которой изменился баланс кошелька.</summary>
    public string Currency { get; set; } = string.Empty;

    /// <summary>Изменение баланса в минорных единицах валюты <see cref="Currency"/> (знаковое).</summary>
    public long AmountMinor { get; set; }

    /// <summary>Код второй валюты обмена (пусто для не-обменных операций).</summary>
    public string CounterCurrency { get; set; } = string.Empty;

    /// <summary>Сумма второй валюты обмена в минорных единицах (0 для не-обменных операций).</summary>
    public long CounterAmountMinor { get; set; }

    /// <summary>Комиссия операции в минорных единицах целевой/рабочей валюты.</summary>
    public long FeeMinor { get; set; }

    /// <summary>Курс обмена (0 для не-обменных операций).</summary>
    public decimal Rate { get; set; }

    /// <summary>Идентификатор второго кошелька перевода (пусто для остальных операций).</summary>
    public string PeerWalletId { get; set; } = string.Empty;

    /// <summary>Примечание к операции.</summary>
    public string Memo { get; set; } = string.Empty;

    /// <summary>Хеш предыдущей записи журнала.</summary>
    public string PreviousHash { get; set; } = string.Empty;

    /// <summary>Хеш этой записи (SHA-256 канонических полей).</summary>
    public string Hash { get; set; } = string.Empty;

    /// <summary>Создаёт глубокую копию записи.</summary>
    public WalletLedgerEntry Clone() => new()
    {
        Sequence = Sequence,
        EpochDay = EpochDay,
        Kind = Kind,
        Currency = Currency,
        AmountMinor = AmountMinor,
        CounterCurrency = CounterCurrency,
        CounterAmountMinor = CounterAmountMinor,
        FeeMinor = FeeMinor,
        Rate = Rate,
        PeerWalletId = PeerWalletId,
        Memo = Memo,
        PreviousHash = PreviousHash,
        Hash = Hash,
    };
}

/// <summary>
/// Кошелёк игрока/станции: балансы по кодам валют в минорных единицах и журнал операций
/// с хеш-цепочкой.
/// </summary>
/// <remarks>
/// <para>
/// Кошелёк не мутируется из UI напрямую: изменения выполняет
/// <see cref="CurrencyExchangeService"/> (атомарно после полной проверки). Балансы хранятся
/// в целых минорных единицах, чтобы не зависеть от плавающей точки.
/// </para>
/// <para>
/// Журнал — append-only цепочка: каждая запись содержит хеш предыдущей, а сумма изменений
/// <see cref="WalletLedgerEntry.AmountMinor"/> по каждой валюте обязана совпадать с балансом.
/// <see cref="VerifyLedger"/> проверяет обе цепочки инвариантов.
/// </para>
/// </remarks>
public sealed class CurrencyWallet
{
    private readonly Dictionary<string, long> _balances = new(StringComparer.Ordinal);
    private readonly List<WalletLedgerEntry> _ledger = new();

    private CurrencyWallet()
    {
    }

    /// <summary>Идентификатор кошелька (уникальный в мире).</summary>
    public string Id { get; private set; } = string.Empty;

    /// <summary>Пометка песочного кошелька: обслуживается только песочным сервисом.</summary>
    public bool IsSandbox { get; private set; }

    /// <summary>Флаги песочницы, закреплённые за кошельком.</summary>
    public CurrencySandboxFlags SandboxFlags { get; private set; }

    /// <summary>Текущие ненулевые балансы по кодам валют.</summary>
    public IReadOnlyDictionary<string, long> Balances => _balances;

    /// <summary>Журнал операций кошелька в порядке добавления.</summary>
    public IReadOnlyList<WalletLedgerEntry> Ledger => _ledger;

    /// <summary>Хеш последней записи журнала или нулевой хеш для пустого журнала.</summary>
    public string LedgerHash => _ledger.Count == 0 ? CurrencyHash.ZeroHash : _ledger[^1].Hash;

    /// <summary>Проверяет корректность идентификатора кошелька или адреса Архикоина.</summary>
    /// <param name="id">Проверяемый идентификатор.</param>
    public static bool IsValidId(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return false;
        }

        string trimmed = id.Trim();
        if (trimmed.Length == 0 || trimmed.Length > CurrencyLimits.MaxIdLength)
        {
            return false;
        }

        for (int i = 0; i < trimmed.Length; i++)
        {
            char c = trimmed[i];
            if (char.IsLetterOrDigit(c))
            {
                continue;
            }

            if (c is '_' or '-' or '.' or ':' or '@' or '#')
            {
                continue;
            }

            return false;
        }

        return true;
    }

    /// <summary>Нормализует примечание: обрезает пробелы и ограничивает длину.</summary>
    /// <param name="memo">Исходное примечание или <see langword="null"/>.</param>
    public static string NormalizeMemo(string? memo)
    {
        if (string.IsNullOrEmpty(memo))
        {
            return string.Empty;
        }

        string trimmed = memo.Trim();
        return trimmed.Length > CurrencyLimits.MaxMemoLength
            ? trimmed[..CurrencyLimits.MaxMemoLength]
            : trimmed;
    }

    /// <summary>Создаёт новый пустой кошелёк.</summary>
    /// <param name="id">Идентификатор кошелька (1–64 символа).</param>
    /// <param name="isSandbox">Пометка песочного кошелька.</param>
    /// <param name="sandboxFlags">Флаги песочницы; у песочного кошелька без флагов включается изоляция по умолчанию.</param>
    /// <exception cref="ArgumentException">Если идентификатор кошелька некорректен.</exception>
    public static CurrencyWallet Create(
        string id,
        bool isSandbox = false,
        CurrencySandboxFlags sandboxFlags = CurrencySandboxFlags.None)
    {
        if (!IsValidId(id))
        {
            throw new ArgumentException("Идентификатор кошелька должен состоять из 1–64 букв, цифр или _-.:@#.", nameof(id));
        }

        CurrencySandboxFlags flags = CurrencySandboxPolicy.Normalize(sandboxFlags);
        if (isSandbox && flags == CurrencySandboxFlags.None)
        {
            flags = CurrencySandboxFlags.IsolatedSave
                | CurrencySandboxFlags.SeparateLedger
                | CurrencySandboxFlags.NoAchievements
                | CurrencySandboxFlags.NoLeaderboards
                | CurrencySandboxFlags.NoMarketImpact;
        }
        else if (!isSandbox)
        {
            flags = CurrencySandboxFlags.None;
        }

        return new CurrencyWallet
        {
            Id = id.Trim(),
            IsSandbox = isSandbox,
            SandboxFlags = flags,
        };
    }

    /// <summary>Возвращает баланс валюты в минорных единицах (0, если валюты нет на кошельке).</summary>
    /// <param name="code">Код валюты.</param>
    public long GetBalance(string? code)
    {
        string normalized = CurrencyDefinition.NormalizeCode(code);
        if (normalized.Length == 0)
        {
            return 0;
        }

        return _balances.TryGetValue(normalized, out long amount) ? amount : 0;
    }

    /// <summary>Проверяет хеш-цепочку журнала и совпадение балансов с суммой записей.</summary>
    /// <returns><see langword="true"/>, если журнал и балансы согласованы.</returns>
    public bool VerifyLedger()
    {
        if (!VerifyChain(_ledger))
        {
            return false;
        }

        if (!TryComputeBalances(_ledger, out Dictionary<string, long>? computed) || computed is null)
        {
            return false;
        }

        foreach (KeyValuePair<string, long> pair in _balances)
        {
            if (pair.Value < 0)
            {
                return false;
            }

            long expected = computed.TryGetValue(pair.Key, out long amount) ? amount : 0L;
            if (pair.Value != expected)
            {
                return false;
            }
        }

        foreach (KeyValuePair<string, long> pair in computed)
        {
            if (pair.Value != 0 && !_balances.ContainsKey(pair.Key))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Создаёт глубокую копию кошелька.</summary>
    public CurrencyWallet Clone()
    {
        var copy = new CurrencyWallet
        {
            Id = Id,
            IsSandbox = IsSandbox,
            SandboxFlags = SandboxFlags,
        };
        foreach (KeyValuePair<string, long> pair in _balances)
        {
            copy._balances[pair.Key] = pair.Value;
        }

        for (int i = 0; i < _ledger.Count; i++)
        {
            copy._ledger.Add(_ledger[i].Clone());
        }

        return copy;
    }

    /// <summary>
    /// Восстанавливает кошелёк из сохранённых балансов и журнала с проверкой целостности.
    /// </summary>
    /// <param name="id">Идентификатор кошелька.</param>
    /// <param name="isSandbox">Пометка песочного кошелька.</param>
    /// <param name="sandboxFlags">Флаги песочницы.</param>
    /// <param name="balances">Сохранённые балансы (код → минорные единицы).</param>
    /// <param name="ledger">Сохранённый журнал операций.</param>
    /// <returns>Восстановленный кошелёк или отказ с кодом <see cref="CurrencyErrorCode.InvalidLedger"/>.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="balances"/> или <paramref name="ledger"/> равны <see langword="null"/>.</exception>
    public static CurrencyResult<CurrencyWallet> Restore(
        string id,
        bool isSandbox,
        CurrencySandboxFlags sandboxFlags,
        IReadOnlyDictionary<string, long> balances,
        IReadOnlyList<WalletLedgerEntry> ledger)
    {
        ArgumentNullException.ThrowIfNull(balances);
        ArgumentNullException.ThrowIfNull(ledger);

        if (!IsValidId(id))
        {
            return CurrencyMessages.Fail<CurrencyWallet>(CurrencyErrorCode.InvalidAddress);
        }

        var clonedEntries = new List<WalletLedgerEntry>(ledger.Count);
        for (int i = 0; i < ledger.Count; i++)
        {
            WalletLedgerEntry? entry = ledger[i];
            if (entry is null)
            {
                return CurrencyMessages.Fail<CurrencyWallet>(
                    CurrencyErrorCode.InvalidLedger, "Журнал кошелька содержит пустую запись.");
            }

            clonedEntries.Add(entry.Clone());
        }

        if (!VerifyChain(clonedEntries))
        {
            return CurrencyMessages.Fail<CurrencyWallet>(
                CurrencyErrorCode.InvalidLedger, "Хеш-цепочка журнала кошелька повреждена.");
        }

        if (!TryComputeBalances(clonedEntries, out Dictionary<string, long>? computed) || computed is null)
        {
            return CurrencyMessages.Fail<CurrencyWallet>(
                CurrencyErrorCode.InvalidLedger, "Не удалось пересчитать балансы по журналу кошелька.");
        }

        var normalizedBalances = new Dictionary<string, long>(StringComparer.Ordinal);
        foreach (KeyValuePair<string, long> pair in balances)
        {
            if (pair.Value < 0)
            {
                return CurrencyMessages.Fail<CurrencyWallet>(
                    CurrencyErrorCode.InvalidState, "Отрицательный баланс кошелька недопустим.");
            }

            string code = CurrencyDefinition.NormalizeCode(pair.Key);
            if (!CurrencyDefinition.IsValidCode(code))
            {
                return CurrencyMessages.Fail<CurrencyWallet>(
                    CurrencyErrorCode.InvalidCode, "Некорректный код валюты в балансе кошелька.");
            }

            if (!normalizedBalances.TryAdd(code, pair.Value))
            {
                return CurrencyMessages.Fail<CurrencyWallet>(
                    CurrencyErrorCode.InvalidState, "Дублирующийся код валюты в балансе кошелька.");
            }
        }

        foreach (KeyValuePair<string, long> pair in computed)
        {
            if (pair.Value != 0 && (!normalizedBalances.TryGetValue(pair.Key, out long saved) || saved != pair.Value))
            {
                return CurrencyMessages.Fail<CurrencyWallet>(
                    CurrencyErrorCode.InvalidLedger, "Баланс кошелька не совпадает с суммой записей журнала.");
            }
        }

        foreach (KeyValuePair<string, long> pair in normalizedBalances)
        {
            long expected = computed.TryGetValue(pair.Key, out long amount) ? amount : 0L;
            if (pair.Value != expected)
            {
                return CurrencyMessages.Fail<CurrencyWallet>(
                    CurrencyErrorCode.InvalidLedger, "Баланс кошелька не совпадает с суммой записей журнала.");
            }
        }

        CurrencySandboxFlags flags = CurrencySandboxPolicy.Normalize(sandboxFlags);
        if (!isSandbox)
        {
            flags = CurrencySandboxFlags.None;
        }

        var wallet = new CurrencyWallet
        {
            Id = id.Trim(),
            IsSandbox = isSandbox,
            SandboxFlags = flags,
        };
        foreach (KeyValuePair<string, long> pair in normalizedBalances)
        {
            if (pair.Value != 0)
            {
                wallet._balances[pair.Key] = pair.Value;
            }
        }

        wallet._ledger.AddRange(clonedEntries);
        return CurrencyResult<CurrencyWallet>.Ok(wallet);
    }

    /// <summary>Проверяет только хеш-цепочку записей журнала (без балансов).</summary>
    /// <param name="entries">Записи журнала.</param>
    public static bool VerifyChain(IReadOnlyList<WalletLedgerEntry>? entries)
    {
        if (entries is null)
        {
            return false;
        }

        string previous = CurrencyHash.ZeroHash;
        for (int i = 0; i < entries.Count; i++)
        {
            WalletLedgerEntry? entry = entries[i];
            if (entry is null
                || entry.Sequence != i + 1
                || !string.Equals(entry.PreviousHash, previous, StringComparison.Ordinal)
                || !string.Equals(entry.Hash, CurrencyHash.ComputeWalletEntryHash(entry), StringComparison.Ordinal))
            {
                return false;
            }

            previous = entry.Hash;
        }

        return true;
    }

    /// <summary>Пересчитывает балансы по записям журнала.</summary>
    /// <param name="entries">Записи журнала.</param>
    /// <param name="balances">Итоговые балансы или <see langword="null"/> при переполнении/ошибке.</param>
    public static bool TryComputeBalances(
        IReadOnlyList<WalletLedgerEntry>? entries,
        out Dictionary<string, long>? balances)
    {
        balances = null;
        if (entries is null)
        {
            return false;
        }

        var result = new Dictionary<string, long>(StringComparer.Ordinal);
        for (int i = 0; i < entries.Count; i++)
        {
            WalletLedgerEntry? entry = entries[i];
            if (entry is null)
            {
                return false;
            }

            string code = CurrencyDefinition.NormalizeCode(entry.Currency);
            if (!CurrencyDefinition.IsValidCode(code))
            {
                return false;
            }

            long current = result.TryGetValue(code, out long amount) ? amount : 0L;
            if (!CurrencyMath.TryAdd(current, entry.AmountMinor, out long updated) || updated < 0)
            {
                return false;
            }

            result[code] = updated;

            // Обмен зачисляет вторую валюту на этот же кошелёк (CounterCurrency/CounterAmountMinor).
            if (!string.IsNullOrEmpty(entry.CounterCurrency))
            {
                string counter = CurrencyDefinition.NormalizeCode(entry.CounterCurrency);
                if (!CurrencyDefinition.IsValidCode(counter) || entry.CounterAmountMinor < 0)
                {
                    return false;
                }

                if (entry.CounterAmountMinor > 0)
                {
                    long counterCurrent = result.TryGetValue(counter, out long counterAmount) ? counterAmount : 0L;
                    if (!CurrencyMath.TryAdd(counterCurrent, entry.CounterAmountMinor, out long counterUpdated)
                        || counterUpdated < 0)
                    {
                        return false;
                    }

                    result[counter] = counterUpdated;
                }
            }
        }

        balances = result;
        return true;
    }

    internal long ApplyDelta(string code, long delta)
    {
        string normalized = CurrencyDefinition.NormalizeCode(code);
        long current = GetBalance(normalized);
        if (!CurrencyMath.TryAdd(current, delta, out long updated) || updated < 0)
        {
            throw new OverflowException("Баланс кошелька вышел за допустимые границы.");
        }

        if (updated == 0)
        {
            _balances.Remove(normalized);
        }
        else
        {
            _balances[normalized] = updated;
        }

        return updated;
    }

    internal WalletLedgerEntry AppendLedger(
        WalletLedgerEntryKind kind,
        long epochDay,
        string currency,
        long amountMinor,
        string counterCurrency,
        long counterAmountMinor,
        long feeMinor,
        decimal rate,
        string peerWalletId,
        string memo)
    {
        if (_ledger.Count >= CurrencyLimits.MaxLedgerEntriesPerWallet)
        {
            throw new InvalidOperationException("Журнал кошелька переполнен.");
        }

        var entry = new WalletLedgerEntry
        {
            Sequence = _ledger.Count + 1,
            EpochDay = epochDay,
            Kind = kind,
            Currency = CurrencyDefinition.NormalizeCode(currency),
            AmountMinor = amountMinor,
            CounterCurrency = CurrencyDefinition.NormalizeCode(counterCurrency),
            CounterAmountMinor = counterAmountMinor,
            FeeMinor = feeMinor,
            Rate = rate,
            PeerWalletId = (peerWalletId ?? string.Empty).Trim(),
            Memo = NormalizeMemo(memo),
            PreviousHash = LedgerHash,
        };
        entry.Hash = CurrencyHash.ComputeWalletEntryHash(entry);
        _ledger.Add(entry);
        return entry;
    }

    internal bool HasLedgerCapacity(int required = 1)
        => _ledger.Count + required <= CurrencyLimits.MaxLedgerEntriesPerWallet;
}
