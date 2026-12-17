using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Economy.Currencies;

/// <summary>Сохраняемый баланс кошелька по коду валюты.</summary>
public sealed class CurrencyBalanceSave
{
    /// <summary>Код валюты.</summary>
    public string Currency { get; set; } = string.Empty;

    /// <summary>Сумма в минорных единицах.</summary>
    public long AmountMinor { get; set; }
}

/// <summary>Сохраняемое представление кошелька: идентификатор, режим, балансы и журнал.</summary>
public sealed class CurrencyWalletSave
{
    /// <summary>Идентификатор кошелька.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Пометка песочного кошелька.</summary>
    public bool IsSandbox { get; set; }

    /// <summary>Флаги песочницы кошелька.</summary>
    public CurrencySandboxFlags SandboxFlags { get; set; }

    /// <summary>Балансы кошелька (отсортированы по коду при сохранении).</summary>
    public List<CurrencyBalanceSave> Balances { get; set; } = new();

    /// <summary>Журнал операций кошелька (append-only хеш-цепочка).</summary>
    public List<WalletLedgerEntry> Ledger { get; set; } = new();
}

/// <summary>
/// Сохраняемое состояние валютного модуля и Архикоина (DTO для сейва и сети, схема 1).
/// </summary>
/// <remarks>
/// <para>
/// JSON сериализуется в camelCase с инвариантной культурой; перечисления — строками camelCase.
/// При загрузке проверяются версия схемы (0 мигрирует в 1, остальные несовместимы) и версия
/// контента каталога, затем <see cref="Normalize"/> чинит null-коллекции, отбрасывает дубликаты
/// и ограничивает размеры, а <see cref="Validate"/> проверяет хеш-цепочки журналов, совпадение
/// балансов с журналами, каталог, историю курсов и целостность реестра Архикоина.
/// </para>
/// <para>
/// Любое нарушение целостности (подменённая запись журнала, блок, транзакция, отрицательные
/// поля) приводит к <see cref="InvalidDataException"/>; <c>TryFromJson</c> возвращает
/// <see langword="false"/> без исключений.
/// </para>
/// </remarks>
public sealed class CurrencySaveState
{
    /// <summary>Текущая версия схемы сохранения валютного модуля.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Максимальное число валют в сохранении.</summary>
    public const int MaxCatalogCurrencies = CurrencyLimits.MaxCatalogCurrencies;

    /// <summary>Максимальное число кошельков в сохранении.</summary>
    public const int MaxWallets = CurrencyLimits.MaxWallets;

    /// <summary>Максимальное число снимков истории курсов.</summary>
    public const int MaxSnapshots = CurrencyLimits.MaxHistorySnapshots;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>Версия схемы состояния.</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Версия контента валютного каталога.</summary>
    public int ContentVersion { get; set; } = CurrencySeeds.ContentVersion;

    /// <summary>Мировой сид вселенной.</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Абсолютный день мира.</summary>
    public long EpochDay { get; set; }

    /// <summary>Флаги песочницы мира.</summary>
    public CurrencySandboxFlags SandboxFlags { get; set; }

    /// <summary>Были ли при нормализации исправлены/отброшены данные.</summary>
    public bool Clamped { get; set; }

    /// <summary>Правила обмена мира.</summary>
    public CurrencyRules Rules { get; set; } = new();

    /// <summary>Каталог валют мира.</summary>
    public List<CurrencyDefinition> Catalog { get; set; } = new();

    /// <summary>Кошельки мира.</summary>
    public List<CurrencyWalletSave> Wallets { get; set; } = new();

    /// <summary>История курсов.</summary>
    public List<RateSnapshot> RateHistory { get; set; } = new();

    /// <summary>Сеть торговых связей мира.</summary>
    public List<TradeLink> TradeLinks { get; set; } = new();

    /// <summary>Реестр Архикоина.</summary>
    public ArchicoinSave Archicoin { get; set; } = new();

    /// <summary>Сериализует состояние в JSON camelCase (инвариантная культура).</summary>
    /// <param name="state">Состояние валютного модуля.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static string ToJson(CurrencySaveState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return JsonSerializer.Serialize(state, JsonOptions);
    }

    /// <summary>
    /// Разбирает, мигрирует (схема 0 → 1), нормализует и строго проверяет JSON состояния валют.
    /// </summary>
    /// <param name="json">JSON, созданный <see cref="ToJson"/>, или legacy-сохранение схемы 0.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст, повреждён, версия несовместима или нарушена целостность.</exception>
    public static CurrencySaveState FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустое сохранение валют.");
        }

        try
        {
            int schemaVersion = ReadSchemaVersion(json);
            if (schemaVersion == CurrencySaveMigrations.LegacySchemaVersion)
            {
                return CurrencySaveMigrations.MigrateV0ToV1(json);
            }

            if (schemaVersion != CurrentSchemaVersion)
            {
                throw new InvalidDataException(string.Create(
                    CultureInfo.InvariantCulture,
                    $"Несовместимая версия схемы валют: {schemaVersion}."));
            }

            CurrencySaveState? state = JsonSerializer.Deserialize<CurrencySaveState>(json, JsonOptions);
            if (state is null)
            {
                throw new InvalidDataException("Сохранение валют не содержит состояния.");
            }

            if (state.SchemaVersion != CurrentSchemaVersion)
            {
                throw new InvalidDataException(string.Create(
                    CultureInfo.InvariantCulture,
                    $"Несовместимая версия схемы валют: {state.SchemaVersion}."));
            }

            if (state.ContentVersion != CurrencySeeds.ContentVersion)
            {
                throw new InvalidDataException(string.Create(
                    CultureInfo.InvariantCulture,
                    $"Несовместимая версия контента валют: {state.ContentVersion}."));
            }

            state.Normalize();
            List<string> issues = state.Validate();
            if (issues.Count > 0)
            {
                throw new InvalidDataException("Сохранение валют повреждено: " + string.Join("; ", issues));
            }

            return state;
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Сохранение валют повреждено.", ex);
        }
        catch (NotSupportedException ex)
        {
            throw new InvalidDataException("Сохранение валют имеет неподдерживаемый формат.", ex);
        }
    }

    /// <summary>Пытается разобрать и проверить JSON без исключения.</summary>
    /// <param name="json">JSON состояния.</param>
    /// <param name="state">Нормализованное состояние или <see langword="null"/> при ошибке.</param>
    /// <returns><see langword="true"/>, если JSON разобран, мигрирован и прошёл проверку.</returns>
    public static bool TryFromJson(string? json, out CurrencySaveState? state)
    {
        state = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            state = FromJson(json);
            return true;
        }
        catch (InvalidDataException)
        {
            return false;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    /// <summary>Создаёт сохраняемое состояние из состояния мира (глубокая копия).</summary>
    /// <param name="state">Состояние валютного модуля.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static CurrencySaveState FromState(CurrencyWorldState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var save = new CurrencySaveState
        {
            SchemaVersion = CurrentSchemaVersion,
            ContentVersion = CurrencySeeds.ContentVersion,
            WorldSeed = state.WorldSeed,
            EpochDay = state.EpochDay,
            SandboxFlags = CurrencySandboxPolicy.Normalize(state.SandboxFlags),
            Rules = state.Rules is null ? new CurrencyRules() : state.Rules.Clone(),
            Archicoin = state.Archicoin is null ? new ArchicoinSave() : state.Archicoin.ToSave(),
        };

        if (state.Catalog is not null)
        {
            for (int i = 0; i < state.Catalog.Count; i++)
            {
                CurrencyDefinition? definition = state.Catalog.Currencies[i];
                if (definition is not null)
                {
                    save.Catalog.Add(definition.Clone());
                }
            }
        }

        if (state.Wallets is not null)
        {
            for (int i = 0; i < state.Wallets.Count; i++)
            {
                CurrencyWallet? wallet = state.Wallets[i];
                if (wallet is null)
                {
                    continue;
                }

                var walletSave = new CurrencyWalletSave
                {
                    Id = wallet.Id,
                    IsSandbox = wallet.IsSandbox,
                    SandboxFlags = wallet.SandboxFlags,
                };
                var codes = new List<string>(wallet.Balances.Keys);
                codes.Sort(StringComparer.Ordinal);
                for (int c = 0; c < codes.Count; c++)
                {
                    string code = codes[c];
                    walletSave.Balances.Add(new CurrencyBalanceSave
                    {
                        Currency = code,
                        AmountMinor = wallet.Balances[code],
                    });
                }

                for (int l = 0; l < wallet.Ledger.Count; l++)
                {
                    walletSave.Ledger.Add(wallet.Ledger[l].Clone());
                }

                save.Wallets.Add(walletSave);
            }
        }

        if (state.RateHistory is not null)
        {
            for (int i = 0; i < state.RateHistory.Count; i++)
            {
                save.RateHistory.Add(state.RateHistory.Snapshots[i]);
            }
        }

        if (state.TradeLinks is not null)
        {
            for (int i = 0; i < state.TradeLinks.Links.Count; i++)
            {
                save.TradeLinks.Add(state.TradeLinks.Links[i].Clone());
            }
        }

        save.Normalize();
        return save;
    }

    /// <summary>Восстанавливает состояние мира из сохраняемого представления со строгой проверкой.</summary>
    /// <returns>Новое нормализованное состояние валютного модуля.</returns>
    /// <exception cref="InvalidDataException">Если состояние повреждено или не прошло проверку.</exception>
    public CurrencyWorldState ToState()
    {
        Normalize();
        List<string> issues = Validate();
        if (issues.Count > 0)
        {
            throw new InvalidDataException("Сохранение валют повреждено: " + string.Join("; ", issues));
        }

        var state = new CurrencyWorldState
        {
            WorldSeed = WorldSeed,
            ContentVersion = CurrencySeeds.ContentVersion,
            EpochDay = EpochDay,
            SandboxFlags = CurrencySandboxPolicy.Normalize(SandboxFlags),
            Rules = Rules is null ? new CurrencyRules() : Rules.Clone(),
            RateHistory = new RateHistory(),
            Catalog = new CurrencyCatalog(),
            TradeLinks = new TradeNetwork(),
            Archicoin = ArchicoinLedger.Restore(Archicoin),
        };
        state.Rules.Normalize();

        try
        {
            for (int i = 0; i < Catalog.Count; i++)
            {
                state.Catalog.Add(Catalog[i].Clone());
            }
        }
        catch (ArgumentException ex)
        {
            throw new InvalidDataException("Каталог валют сохранения некорректен.", ex);
        }

        for (int i = 0; i < Wallets.Count; i++)
        {
            CurrencyWalletSave walletSave = Wallets[i];
            var balances = new Dictionary<string, long>(StringComparer.Ordinal);
            for (int b = 0; b < walletSave.Balances.Count; b++)
            {
                CurrencyBalanceSave balance = walletSave.Balances[b];
                balances[balance.Currency] = balance.AmountMinor;
            }

            CurrencyResult<CurrencyWallet> restored = CurrencyWallet.Restore(
                walletSave.Id,
                walletSave.IsSandbox,
                walletSave.SandboxFlags,
                balances,
                walletSave.Ledger);
            if (!restored.Success || restored.Value is null)
            {
                throw new InvalidDataException("Кошелёк сохранения повреждён: " + restored.Message);
            }

            CurrencyResult<CurrencyWallet> added = state.AddWallet(restored.Value);
            if (!added.Success || added.Value is null)
            {
                throw new InvalidDataException("Кошелёк сохранения не принят: " + added.Message);
            }
        }

        for (int i = 0; i < RateHistory.Count; i++)
        {
            state.RateHistory.AddSnapshot(RateHistory[i]);
        }

        for (int i = 0; i < TradeLinks.Count; i++)
        {
            try
            {
                state.TradeLinks.Add(TradeLinks[i].Clone());
            }
            catch (ArgumentException ex)
            {
                throw new InvalidDataException("Торговая связь сохранения некорректна.", ex);
            }
        }

        return state;
    }

    /// <summary>
    /// Нормализует состояние на месте: чинит null-коллекции, отбрасывает дубликаты и
    /// некорректные элементы, ограничивает размеры и согласует флаги песочницы.
    /// </summary>
    public void Normalize()
    {
        bool changed = false;

        if (EpochDay < 0L)
        {
            EpochDay = 0L;
            changed = true;
        }

        CurrencySandboxFlags normalizedFlags = CurrencySandboxPolicy.Normalize(SandboxFlags);
        if (normalizedFlags != SandboxFlags)
        {
            SandboxFlags = normalizedFlags;
            changed = true;
        }

        bool sandboxState = CurrencySandboxPolicy.IsSandbox(SandboxFlags);

        if (Rules is null)
        {
            Rules = new CurrencyRules();
            changed = true;
        }
        else
        {
            CurrencyRules before = Rules.Clone();
            Rules.Normalize();
            if (!RulesEqual(before, Rules))
            {
                changed = true;
            }
        }

        if (Catalog is null)
        {
            Catalog = new List<CurrencyDefinition>();
            changed = true;
        }

        var catalog = new List<CurrencyDefinition>();
        var codes = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < Catalog.Count; i++)
        {
            CurrencyDefinition? definition = Catalog[i];
            if (definition is null)
            {
                changed = true;
                continue;
            }

            if (definition.Normalize())
            {
                changed = true;
            }

            if (!CurrencyDefinition.IsValidCode(definition.Code) || !codes.Add(definition.Code))
            {
                changed = true;
                continue;
            }

            if (catalog.Count >= CurrencyLimits.MaxCatalogCurrencies)
            {
                changed = true;
                break;
            }

            catalog.Add(definition);
        }

        Catalog = catalog;

        if (Wallets is null)
        {
            Wallets = new List<CurrencyWalletSave>();
            changed = true;
        }

        var wallets = new List<CurrencyWalletSave>();
        var walletIds = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < Wallets.Count; i++)
        {
            CurrencyWalletSave? wallet = Wallets[i];
            if (wallet is null)
            {
                changed = true;
                continue;
            }

            string id = (wallet.Id ?? string.Empty).Trim();
            if (id.Length == 0 || id.Length > CurrencyLimits.MaxIdLength || !walletIds.Add(id))
            {
                changed = true;
                continue;
            }

            if (!string.Equals(id, wallet.Id, StringComparison.Ordinal))
            {
                wallet.Id = id;
                changed = true;
            }

            if (wallets.Count >= CurrencyLimits.MaxWallets)
            {
                changed = true;
                break;
            }

            if (sandboxState)
            {
                if (!wallet.IsSandbox)
                {
                    wallet.IsSandbox = true;
                    changed = true;
                }

                CurrencySandboxFlags walletFlags = CurrencySandboxPolicy.Normalize(wallet.SandboxFlags) | SandboxFlags;
                if (walletFlags != wallet.SandboxFlags)
                {
                    wallet.SandboxFlags = walletFlags;
                    changed = true;
                }
            }
            else
            {
                CurrencySandboxFlags walletFlags = wallet.IsSandbox
                    ? CurrencySandboxPolicy.Normalize(wallet.SandboxFlags)
                    : CurrencySandboxFlags.None;
                if (wallet.IsSandbox && walletFlags == CurrencySandboxFlags.None)
                {
                    walletFlags = DefaultSandboxWalletFlags;
                }

                if (walletFlags != wallet.SandboxFlags)
                {
                    wallet.SandboxFlags = walletFlags;
                    changed = true;
                }
            }

            if (wallet.Balances is null)
            {
                wallet.Balances = new List<CurrencyBalanceSave>();
                changed = true;
            }

            var balances = new List<CurrencyBalanceSave>();
            var balanceCodes = new HashSet<string>(StringComparer.Ordinal);
            for (int b = 0; b < wallet.Balances.Count; b++)
            {
                CurrencyBalanceSave? balance = wallet.Balances[b];
                if (balance is null)
                {
                    changed = true;
                    continue;
                }

                string code = CurrencyDefinition.NormalizeCode(balance.Currency);
                if (!CurrencyDefinition.IsValidCode(code) || !balanceCodes.Add(code))
                {
                    changed = true;
                    continue;
                }

                if (!string.Equals(code, balance.Currency, StringComparison.Ordinal))
                {
                    balance.Currency = code;
                    changed = true;
                }

                long amount = balance.AmountMinor;
                if (amount < 0L)
                {
                    amount = 0L;
                }
                else if (amount > CurrencyLimits.MaxAmountMinor)
                {
                    amount = CurrencyLimits.MaxAmountMinor;
                }

                if (amount != balance.AmountMinor)
                {
                    balance.AmountMinor = amount;
                    changed = true;
                }

                if (balances.Count >= CurrencyLimits.MaxCatalogCurrencies)
                {
                    changed = true;
                    break;
                }

                balances.Add(balance);
            }

            wallet.Balances = balances;

            if (wallet.Ledger is null)
            {
                wallet.Ledger = new List<WalletLedgerEntry>();
                changed = true;
            }

            var ledger = new List<WalletLedgerEntry>();
            for (int l = 0; l < wallet.Ledger.Count; l++)
            {
                WalletLedgerEntry? entry = wallet.Ledger[l];
                if (entry is null)
                {
                    changed = true;
                    continue;
                }

                if (ledger.Count >= CurrencyLimits.MaxLedgerEntriesPerWallet)
                {
                    changed = true;
                    break;
                }

                NormalizeLedgerEntry(entry, ref changed);
                ledger.Add(entry);
            }

            wallet.Ledger = ledger;
            wallets.Add(wallet);
        }

        Wallets = wallets;

        if (RateHistory is null)
        {
            RateHistory = new List<RateSnapshot>();
            changed = true;
        }

        var snapshots = new List<RateSnapshot>();
        for (int i = 0; i < RateHistory.Count; i++)
        {
            RateSnapshot? snapshot = RateHistory[i];
            if (snapshot is null)
            {
                changed = true;
                continue;
            }

            if (!NormalizeSnapshot(snapshot, snapshots.Count + 1, ref changed, out RateSnapshot? normalized)
                || normalized is null)
            {
                changed = true;
                continue;
            }

            snapshots.Add(normalized);
        }

        if (snapshots.Count > CurrencyLimits.MaxHistorySnapshots)
        {
            snapshots.RemoveRange(0, snapshots.Count - CurrencyLimits.MaxHistorySnapshots);
            changed = true;
            for (int i = 0; i < snapshots.Count; i++)
            {
                if (snapshots[i].Sequence != i + 1)
                {
                    snapshots[i] = snapshots[i] with { Sequence = i + 1 };
                    changed = true;
                }
            }
        }

        RateHistory = snapshots;

        if (TradeLinks is null)
        {
            TradeLinks = new List<TradeLink>();
            changed = true;
        }

        var links = new List<TradeLink>();
        for (int i = 0; i < TradeLinks.Count; i++)
        {
            TradeLink? link = TradeLinks[i];
            if (link is null)
            {
                changed = true;
                continue;
            }

            TradeLink clone = link.Clone();
            if (clone.Normalize())
            {
                changed = true;
            }

            if (clone.FromSystem == clone.ToSystem || clone.FromSystem < 0 || clone.ToSystem < 0)
            {
                changed = true;
                continue;
            }

            if (links.Count >= TradeNetwork.MaxLinks)
            {
                changed = true;
                break;
            }

            links.Add(clone);
        }

        TradeLinks = links;

        if (Archicoin is null)
        {
            Archicoin = new ArchicoinSave();
            changed = true;
        }

        if (Archicoin.Rules is null)
        {
            Archicoin.Rules = new ArchicoinRules();
            changed = true;
        }

        ArchicoinRules rulesBefore = Archicoin.Rules.Clone();
        Archicoin.Rules.Normalize();
        if (!ArchicoinRulesEqual(rulesBefore, Archicoin.Rules))
        {
            changed = true;
        }

        if (Archicoin.Blocks is null)
        {
            Archicoin.Blocks = new List<ArchicoinBlock>();
            changed = true;
        }

        if (Archicoin.Mempool is null)
        {
            Archicoin.Mempool = new List<ArchicoinTransaction>();
            changed = true;
        }

        if (Archicoin.Blocks.Count == 0)
        {
            ArchicoinSave genesis = ArchicoinLedger.CreateGenesis(WorldSeed, Archicoin.Rules).ToSave();
            Archicoin.Blocks = genesis.Blocks;
            changed = true;
        }
        else if (Archicoin.Blocks.Count > Archicoin.Rules.MaxBlocks)
        {
            Archicoin.Blocks.RemoveRange(
                Archicoin.Rules.MaxBlocks, Archicoin.Blocks.Count - Archicoin.Rules.MaxBlocks);
            changed = true;
        }

        for (int i = 0; i < Archicoin.Blocks.Count; i++)
        {
            ArchicoinBlock? block = Archicoin.Blocks[i];
            if (block is not null && block.Transactions is null)
            {
                block.Transactions = new List<ArchicoinTransaction>();
                changed = true;
            }
        }

        if (Archicoin.Mempool.Count > Archicoin.Rules.MaxMempoolTransactions)
        {
            Archicoin.Mempool.RemoveRange(
                Archicoin.Rules.MaxMempoolTransactions,
                Archicoin.Mempool.Count - Archicoin.Rules.MaxMempoolTransactions);
            changed = true;
        }

        Clamped = Clamped || changed;
    }

    /// <summary>
    /// Проверяет целостность состояния после нормализации: журналы кошельков, балансы,
    /// каталог, историю курсов, торговые связи и реестр Архикоина.
    /// </summary>
    /// <returns>Список проблем; пустой список означает корректное состояние.</returns>
    public List<string> Validate()
    {
        var issues = new List<string>();
        bool sandboxState = CurrencySandboxPolicy.IsSandbox(SandboxFlags);

        var catalogCodes = new HashSet<string>(StringComparer.Ordinal);
        if (Catalog is not null)
        {
            for (int i = 0; i < Catalog.Count; i++)
            {
                CurrencyDefinition? definition = Catalog[i];
                if (definition is null || !CurrencyDefinition.IsValidCode(definition.Code)
                    || !catalogCodes.Add(definition.Code))
                {
                    issues.Add("Каталог валют содержит некорректный или дублирующийся код.");
                }
            }
        }
        else
        {
            issues.Add("Каталог валют отсутствует.");
        }

        if (Wallets is not null)
        {
            for (int w = 0; w < Wallets.Count; w++)
            {
                CurrencyWalletSave? wallet = Wallets[w];
                if (wallet is null)
                {
                    issues.Add("Список кошельков содержит пустую запись.");
                    continue;
                }

                if (wallet.IsSandbox && !sandboxState)
                {
                    issues.Add("Песочный кошелёк '" + wallet.Id + "' найден в обычном состоянии мира.");
                }

                var balances = new Dictionary<string, long>(StringComparer.Ordinal);
                for (int b = 0; b < wallet.Balances.Count; b++)
                {
                    CurrencyBalanceSave? balance = wallet.Balances[b];
                    if (balance is null)
                    {
                        issues.Add("Баланс кошелька '" + wallet.Id + "' пуст.");
                        continue;
                    }

                    if (!catalogCodes.Contains(balance.Currency))
                    {
                        issues.Add("Валюта '" + balance.Currency + "' отсутствует в каталоге.");
                    }

                    balances[balance.Currency] = balance.AmountMinor;
                }

                for (int l = 0; l < wallet.Ledger.Count; l++)
                {
                    WalletLedgerEntry? entry = wallet.Ledger[l];
                    if (entry is null)
                    {
                        issues.Add("Журнал кошелька '" + wallet.Id + "' содержит пустую запись.");
                        continue;
                    }

                    if (entry.EpochDay < 0 || entry.FeeMinor < 0 || entry.Rate < 0m || entry.CounterAmountMinor < 0)
                    {
                        issues.Add("Запись журнала кошелька '" + wallet.Id + "' содержит отрицательные поля.");
                    }

                    if (!catalogCodes.Contains(entry.Currency)
                        || (entry.CounterCurrency.Length > 0 && !catalogCodes.Contains(entry.CounterCurrency)))
                    {
                        issues.Add("Запись журнала кошелька '" + wallet.Id + "' ссылается на валюту вне каталога.");
                    }
                }

                CurrencyResult<CurrencyWallet> restored = CurrencyWallet.Restore(
                    wallet.Id, wallet.IsSandbox, wallet.SandboxFlags, balances, wallet.Ledger);
                if (!restored.Success)
                {
                    issues.Add("Кошелёк '" + wallet.Id + "': " + restored.Message);
                }
            }
        }
        else
        {
            issues.Add("Список кошельков отсутствует.");
        }

        if (RateHistory is not null)
        {
            for (int i = 0; i < RateHistory.Count; i++)
            {
                RateSnapshot? snapshot = RateHistory[i];
                if (snapshot is null || snapshot.Sequence != i + 1)
                {
                    issues.Add("История курсов имеет разрыв нумерации.");
                    break;
                }
            }
        }
        else
        {
            issues.Add("История курсов отсутствует.");
        }

        if (TradeLinks is not null)
        {
            for (int i = 0; i < TradeLinks.Count; i++)
            {
                TradeLink? link = TradeLinks[i];
                if (link is null || link.FromSystem < 0 || link.ToSystem < 0 || link.FromSystem == link.ToSystem
                    || link.VolumeBps < 0 || link.VolumeBps > 10000 || link.TariffBps < 0 || link.TariffBps > 2500)
                {
                    issues.Add("Торговая связь сохранения некорректна.");
                    break;
                }
            }
        }
        else
        {
            issues.Add("Торговые связи отсутствуют.");
        }

        if (Archicoin is null)
        {
            issues.Add("Реестр Архикоина отсутствует.");
        }
        else
        {
            try
            {
                _ = ArchicoinLedger.Restore(Archicoin);
            }
            catch (InvalidDataException ex)
            {
                issues.Add("Реестр Архикоина: " + ex.Message);
            }
            catch (ArgumentException ex)
            {
                issues.Add("Реестр Архикоина: " + ex.Message);
            }
        }

        return issues;
    }

    private const CurrencySandboxFlags DefaultSandboxWalletFlags =
        CurrencySandboxFlags.IsolatedSave
        | CurrencySandboxFlags.SeparateLedger
        | CurrencySandboxFlags.NoAchievements
        | CurrencySandboxFlags.NoLeaderboards
        | CurrencySandboxFlags.NoMarketImpact;

    private static int ReadSchemaVersion(string json)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        if (document.RootElement.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException("Сохранение валют не содержит объекта состояния.");
        }

        bool hasLegacyMarker = false;
        foreach (JsonProperty property in document.RootElement.EnumerateObject())
        {
            if (string.Equals(property.Name, "schemaVersion", StringComparison.OrdinalIgnoreCase))
            {
                if (property.Value.ValueKind == JsonValueKind.Number && property.Value.TryGetInt32(out int number))
                {
                    return number;
                }

                if (property.Value.ValueKind == JsonValueKind.String
                    && int.TryParse(property.Value.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
                {
                    return parsed;
                }

                throw new InvalidDataException("Версия схемы сохранения валют имеет недопустимый формат.");
            }

            if (string.Equals(property.Name, "credits", StringComparison.OrdinalIgnoreCase)
                || string.Equals(property.Name, "worldSeed", StringComparison.OrdinalIgnoreCase))
            {
                hasLegacyMarker = true;
            }
        }

        if (hasLegacyMarker)
        {
            return CurrencySaveMigrations.LegacySchemaVersion;
        }

        throw new InvalidDataException("Сохранение валют не содержит версии схемы.");
    }

    private static void NormalizeLedgerEntry(WalletLedgerEntry entry, ref bool changed)
    {
        string currency = CurrencyDefinition.NormalizeCode(entry.Currency);
        if (!string.Equals(currency, entry.Currency, StringComparison.Ordinal))
        {
            entry.Currency = currency;
            changed = true;
        }

        string counter = CurrencyDefinition.NormalizeCode(entry.CounterCurrency);
        if (!string.Equals(counter, entry.CounterCurrency, StringComparison.Ordinal))
        {
            entry.CounterCurrency = counter;
            changed = true;
        }

        string peer = (entry.PeerWalletId ?? string.Empty).Trim();
        if (!string.Equals(peer, entry.PeerWalletId, StringComparison.Ordinal))
        {
            entry.PeerWalletId = peer;
            changed = true;
        }

        string memo = CurrencyWallet.NormalizeMemo(entry.Memo);
        if (!string.Equals(memo, entry.Memo, StringComparison.Ordinal))
        {
            entry.Memo = memo;
            changed = true;
        }
    }

    private static bool NormalizeSnapshot(
        RateSnapshot snapshot,
        long sequence,
        ref bool changed,
        out RateSnapshot? normalized)
    {
        string from = CurrencyDefinition.NormalizeCode(snapshot.From);
        string to = CurrencyDefinition.NormalizeCode(snapshot.To);
        if (!CurrencyDefinition.IsValidCode(from)
            || !CurrencyDefinition.IsValidCode(to)
            || string.Equals(from, to, StringComparison.Ordinal)
            || snapshot.MidRate <= 0m
            || snapshot.EffectiveRate <= 0m
            || snapshot.EffectiveRate > snapshot.MidRate * 2m
            || !Enum.IsDefined(typeof(EconomyType), snapshot.Economy))
        {
            normalized = null;
            return false;
        }

        long epochDay = Math.Max(0L, snapshot.EpochDay);
        int systemIndex = Math.Clamp(snapshot.SystemIndex, 0, 4095);
        int spread = Math.Clamp(snapshot.SpreadBps, 0, 10000);
        int fee = Math.Clamp(snapshot.FeeBps, 0, 10000);
        bool differs = snapshot.Sequence != sequence
            || epochDay != snapshot.EpochDay
            || systemIndex != snapshot.SystemIndex
            || spread != snapshot.SpreadBps
            || fee != snapshot.FeeBps
            || !string.Equals(from, snapshot.From, StringComparison.Ordinal)
            || !string.Equals(to, snapshot.To, StringComparison.Ordinal);
        if (differs)
        {
            changed = true;
        }

        normalized = new RateSnapshot(
            sequence,
            epochDay,
            from,
            to,
            snapshot.MidRate,
            snapshot.EffectiveRate,
            spread,
            fee,
            systemIndex,
            snapshot.Economy);
        return true;
    }

    private static bool RulesEqual(CurrencyRules left, CurrencyRules right)
        => left.MinSpreadBps == right.MinSpreadBps
            && left.MaxSpreadBps == right.MaxSpreadBps
            && left.BaseExchangeFeeBps == right.BaseExchangeFeeBps
            && left.MaxExchangeFeeBps == right.MaxExchangeFeeBps
            && left.MaxExchangeMinor == right.MaxExchangeMinor
            && left.MinRate == right.MinRate
            && left.MaxRate == right.MaxRate
            && left.InflationPeriodDays == right.InflationPeriodDays
            && left.MaxInflationShiftBps == right.MaxInflationShiftBps;

    private static bool ArchicoinRulesEqual(ArchicoinRules left, ArchicoinRules right)
        => left.MaxSupplyMinor == right.MaxSupplyMinor
            && left.InitialRewardMinor == right.InitialRewardMinor
            && left.HalvingIntervalBlocks == right.HalvingIntervalBlocks
            && left.MiningDifficultyBits == right.MiningDifficultyBits
            && left.MinimumTransactionFeeMinor == right.MinimumTransactionFeeMinor
            && left.FeeBps == right.FeeBps
            && left.StakerFeeShareBps == right.StakerFeeShareBps
            && left.MaxTransactionsPerBlock == right.MaxTransactionsPerBlock
            && left.MaxMempoolTransactions == right.MaxMempoolTransactions
            && left.MaxBlocks == right.MaxBlocks;
}
