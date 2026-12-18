using System;
using System.IO;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Economy.Currencies;

/// <summary>
/// Валютный кошелёк хаба станции: связывает кредиты игры (<c>GameContext.HubCredits</c> /
/// кредиты смены) с полноценным <see cref="CurrencyWallet"/> и ведёт журнал обмена,
/// реестр Архикоина и историю курсов в рамках одной сессии.
/// </summary>
/// <remarks>
/// <para>
/// Единственный источник истины по кредитам — игра (<c>double</c>, крупные единицы). Сессия
/// пересчитывает их в минорные единицы валюты <see cref="CurrencyCatalog.CreditsCode"/> и
/// фиксирует разницу в журнале (<see cref="TrySetCredits"/>): рост — начисление
/// (<see cref="WalletLedgerEntryKind.Grant"/>), уменьшение — перевод в кассу станции
/// (<see cref="WalletLedgerEntryKind.TransferOut"/>). Так журнал остаётся связным и
/// проверяемым (<see cref="CurrencyWallet.VerifyLedger"/>), а баланс кредитов на кошельке
/// всегда равен кошельку игры.
/// </para>
/// <para>
/// Класс — чистый C# без Godot: детерминирован от мирового сида, тестируется без движка.
/// Обмен идёт через <see cref="CurrencyExchangeService"/> (спред, комиссия, лимиты, защита
/// от арбитража); отказ сервиса не меняет ни кошелёк, ни журнал. Сохранение и восстановление —
/// через <see cref="CurrencySaveState"/> (схема 1, JSON), поэтому журнал, реестр Архикоина
/// и история курсов переживают перезапуск.
/// </para>
/// <para>
/// Бесшовный мир: сессия не привязана к сцене/уровню, ключ — мировой сид. Один кошелёк
/// продолжает жить в предрейсовом хабе, в доке и в полёте (кредиты смены подставляются
/// хостом через <see cref="TrySetCredits"/>), а контекст рынка строится по конкретной станции
/// (<see cref="CreateStationContext"/>), поэтому курсы читаются «на месте», без загрузки сцены.
/// </para>
/// </remarks>
public sealed class HubCurrencySession
{
    /// <summary>Идентификатор кошелька пилота (совпадает с адресом Архикоина).</summary>
    public const string PlayerWalletId = "hub_pilot";

    /// <summary>Идентификатор кошелька-кассы станции, куда уходят траты вне биржи.</summary>
    public const string StationTillWalletId = "station_till";

    /// <summary>Примечание стартового начисления кредитов в журнале.</summary>
    public const string StarterMemo = "hub:starter";

    /// <summary>Примечание сверки кредитов с кошельком игры в журнале.</summary>
    public const string SyncMemo = "hub:sync";

    /// <summary>Примечание обмена с биржи станции.</summary>
    public const string ExchangeMemo = "station:exchange";

    private readonly CurrencyExchangeService _service;

    private HubCurrencySession(CurrencyWorldState state, CurrencyWallet wallet, CurrencyExchangeService service)
    {
        State = state;
        Wallet = wallet;
        _service = service;
    }

    /// <summary>Состояние валютного модуля (каталог, кошельки, история, Архикоин).</summary>
    public CurrencyWorldState State { get; }

    /// <summary>Кошелёк пилота.</summary>
    public CurrencyWallet Wallet { get; }

    /// <summary>Сервис обмена и начислений этой сессии.</summary>
    public CurrencyExchangeService Service => _service;

    /// <summary>Каталог валют мира.</summary>
    public CurrencyCatalog Catalog => State.Catalog;

    /// <summary>Реестр Архикоина мира.</summary>
    public ArchicoinLedger Archicoin => State.Archicoin;

    /// <summary>История котировок, записанных сессией.</summary>
    public RateHistory History => State.RateHistory;

    /// <summary>Мировой сид вселенной.</summary>
    public ulong WorldSeed => State.WorldSeed;

    /// <summary>Текущий день мира сессии.</summary>
    public long EpochDay => State.EpochDay;

    /// <summary>Баланс кредитов на кошельке в минорных единицах (2 знака).</summary>
    public long CreditsMinor => Wallet.GetBalance(CurrencyCatalog.CreditsCode);

    /// <summary>
    /// Создаёт сессию по мировому сиду: каталог, торговые связи, генезис Архикоина и
    /// стартовое начисление кредитов на кошелёк пилота.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="creditsMinor">Стартовые кредиты в минорных единицах (0 — пустой кошелёк).</param>
    /// <param name="sandboxFlags">Флаги песочницы (ненулевые — песочный кошелёк).</param>
    /// <param name="epochDay">День мира для стартовой записи журнала.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если кредиты отрицательны или больше лимита валют.</exception>
    public static HubCurrencySession Create(
        ulong worldSeed,
        long creditsMinor,
        CurrencySandboxFlags sandboxFlags = CurrencySandboxFlags.None,
        long epochDay = 0L)
    {
        if (creditsMinor < 0L || creditsMinor > CurrencyLimits.MaxAmountMinor)
        {
            throw new ArgumentOutOfRangeException(nameof(creditsMinor), creditsMinor, "Недопустимый стартовый баланс кредитов.");
        }

        CurrencySandboxFlags flags = CurrencySandboxPolicy.Normalize(sandboxFlags);
        var state = CurrencyWorldState.Create(worldSeed, flags);
        bool sandbox = CurrencySandboxPolicy.IsSandbox(flags);
        CurrencyWallet wallet = CurrencyWallet.Create(PlayerWalletId, sandbox, flags);
        CurrencyResult<CurrencyWallet> added = state.AddWallet(wallet);
        if (!added.Success)
        {
            throw new InvalidOperationException("Кошелёк пилота не добавлен: " + added.Message);
        }

        var session = new HubCurrencySession(state, wallet, state.CreateExchangeService());
        session.State.EpochDay = Math.Max(0L, epochDay);
        if (creditsMinor > 0L)
        {
            CurrencyResult<GrantReceipt> grant = session._service.Grant(
                wallet,
                CurrencyCatalog.CreditsCode,
                creditsMinor,
                session.State.EpochDay,
                StarterMemo);
            if (!grant.Success)
            {
                throw new InvalidOperationException("Стартовые кредиты не начислены: " + grant.Message);
            }
        }

        return session;
    }

    /// <summary>Восстанавливает сессию из сохранённого состояния валют (строгая проверка).</summary>
    /// <param name="save">Состояние валют из сохранения.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="save"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если состояние повреждено или в нём нет кошелька пилота.</exception>
    public static HubCurrencySession Restore(CurrencySaveState save)
    {
        ArgumentNullException.ThrowIfNull(save);
        CurrencyWorldState state = save.ToState();
        CurrencyWallet? wallet = state.FindWallet(PlayerWalletId);
        if (wallet is null)
        {
            throw new InvalidDataException("В сохранении валют нет кошелька пилота «" + PlayerWalletId + "».");
        }

        return new HubCurrencySession(state, wallet, state.CreateExchangeService());
    }

    /// <summary>Пытается восстановить сессию из JSON без исключения.</summary>
    /// <param name="json">JSON, созданный <see cref="ToJson"/>.</param>
    /// <param name="session">Восстановленная сессия или <see langword="null"/> при ошибке.</param>
    /// <returns><see langword="true"/>, если JSON разобран, проверен и содержит кошелёк пилота.</returns>
    public static bool TryRestore(string? json, out HubCurrencySession? session)
    {
        session = null;
        if (!CurrencySaveState.TryFromJson(json, out CurrencySaveState? save) || save is null)
        {
            return false;
        }

        try
        {
            session = Restore(save);
            return true;
        }
        catch (InvalidDataException)
        {
            return false;
        }
    }

    /// <summary>Сериализует состояние сессии в JSON схемы 1 (журнал, курсы, Архикоин).</summary>
    public string ToJson() => CurrencySaveState.ToJson(CurrencySaveState.FromState(State));

    /// <summary>
    /// Сверяет баланс кредитов кошелька с кошельком игры, дописывая разницу в журнал.
    /// </summary>
    /// <param name="creditsMinor">Актуальные кредиты игры в минорных единицах.</param>
    /// <param name="epochDay">День мира для записи.</param>
    /// <param name="error">Причина отказа (пустая строка при успехе).</param>
    /// <returns><see langword="true"/>, если кошелёк совпадает с игрой или разница записана.</returns>
    public bool TrySetCredits(long creditsMinor, long epochDay, out string error)
    {
        error = string.Empty;
        if (creditsMinor < 0L)
        {
            error = "Кредиты не могут быть отрицательными.";
            return false;
        }

        if (creditsMinor > CurrencyLimits.MaxAmountMinor)
        {
            error = "Баланс кредитов превышает лимит валют.";
            return false;
        }

        long day = Math.Max(0L, epochDay);
        if (day > State.EpochDay)
        {
            State.EpochDay = day;
        }

        long current = CreditsMinor;
        if (current == creditsMinor)
        {
            return true;
        }

        if (creditsMinor > current)
        {
            CurrencyResult<GrantReceipt> grant = _service.Grant(
                Wallet,
                CurrencyCatalog.CreditsCode,
                creditsMinor - current,
                day,
                SyncMemo);
            if (!grant.Success)
            {
                error = grant.Message;
                return false;
            }

            return true;
        }

        CurrencyWallet? till = EnsureStationTill();
        if (till is null)
        {
            error = "Кошелёк-касса станции недоступен: список кошельков мира переполнен.";
            return false;
        }

        CurrencyResult<TransferReceipt> transfer = _service.Transfer(
            Wallet,
            till,
            CurrencyCatalog.CreditsCode,
            current - creditsMinor,
            day,
            SyncMemo);
        if (!transfer.Success)
        {
            error = transfer.Message;
            return false;
        }

        return true;
    }

    /// <summary>
    /// Обменивает валюту на кошельке пилота по детерминированному курсу станции.
    /// </summary>
    /// <param name="from">Код исходной валюты.</param>
    /// <param name="to">Код целевой валюты.</param>
    /// <param name="amountMinor">Сумма в минорных единицах исходной валюты.</param>
    /// <param name="context">Контекст рынка станции (система/экономика/фракция/день).</param>
    /// <param name="memo">Необязательное примечание (по умолчанию <see cref="ExchangeMemo"/>).</param>
    /// <returns>Квитанция обмена или отказ; при отказе кошелёк и журнал не меняются.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="context"/> равен <see langword="null"/>.</exception>
    public CurrencyResult<ExchangeReceipt> ExchangeCurrency(
        string from,
        string to,
        long amountMinor,
        CurrencyMarketContext context,
        string? memo = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        return _service.Exchange(
            Wallet,
            from,
            to,
            amountMinor,
            context,
            string.IsNullOrWhiteSpace(memo) ? ExchangeMemo : memo);
    }

    /// <summary>Возвращает котировку обмена и записывает снимок в историю курсов.</summary>
    /// <param name="from">Код исходной валюты.</param>
    /// <param name="to">Код целевой валюты.</param>
    /// <param name="context">Контекст рынка станции.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="context"/> равен <see langword="null"/>.</exception>
    public CurrencyResult<ExchangeQuote> Quote(string from, string to, CurrencyMarketContext context)
        => _service.Quote(from, to, context);

    /// <summary>Начисляет валюту на кошелёк пилота (награда, компенсация, песочная выдача).</summary>
    /// <param name="currency">Код валюты.</param>
    /// <param name="amountMinor">Сумма в минорных единицах.</param>
    /// <param name="epochDay">День мира.</param>
    /// <param name="memo">Необязательное примечание.</param>
    public CurrencyResult<GrantReceipt> Grant(string currency, long amountMinor, long epochDay, string? memo = null)
        => _service.Grant(Wallet, currency, amountMinor, epochDay, memo);

    /// <summary>Добывает следующий блок Архикоина на адрес кошелька пилота.</summary>
    /// <param name="tick">Тик/день мира для блока.</param>
    /// <returns>Добытый блок или отказ; при отказе реестр не меняется.</returns>
    public CurrencyResult<ArchicoinBlock> MineArchicoinBlock(long tick)
        => State.Archicoin.MineBlock(Wallet.Id, Math.Max(0L, tick));

    /// <summary>
    /// Строит контекст рынка конкретной станции: курсы читаются «на месте» и попадают
    /// в историю с системой/экономикой/фракцией/днём.
    /// </summary>
    /// <param name="systemIndex">Индекс системы станции.</param>
    /// <param name="economy">Тип экономики станции.</param>
    /// <param name="faction">Доминирующая фракция системы.</param>
    /// <param name="stationId">Стабильный идентификатор станции (0 — без привязки).</param>
    /// <param name="epochDay">День мира; меньше текущего дня сессии не откатывает её назад.</param>
    public CurrencyMarketContext CreateStationContext(
        int systemIndex,
        EconomyType economy,
        FactionType faction,
        ulong stationId,
        long epochDay)
    {
        long day = Math.Max(0L, epochDay);
        if (day > State.EpochDay)
        {
            State.EpochDay = day;
        }

        return State.CreateContext(systemIndex, economy, faction, stationId);
    }

    /// <summary>Проверяет целостность журнала кошелька и реестра Архикоина.</summary>
    /// <param name="issue">Описание первой найденной проблемы (пустая строка при успехе).</param>
    /// <returns><see langword="true"/>, если журнал и реестр связны.</returns>
    public bool VerifyIntegrity(out string issue)
    {
        if (!Wallet.VerifyLedger())
        {
            issue = "Хеш-цепочка или балансы журнала кошелька нарушены.";
            return false;
        }

        CurrencyResult chain = Archicoin.VerifyIntegrity();
        if (!chain.Success)
        {
            issue = chain.Message;
            return false;
        }

        issue = string.Empty;
        return true;
    }

    private CurrencyWallet? EnsureStationTill()
    {
        CurrencyWallet? existing = State.FindWallet(StationTillWalletId);
        if (existing is not null)
        {
            return existing;
        }

        CurrencyWallet till = CurrencyWallet.Create(StationTillWalletId, Wallet.IsSandbox, Wallet.SandboxFlags);
        CurrencyResult<CurrencyWallet> added = State.AddWallet(till);
        return added.Success ? added.Value : null;
    }
}