using System;

namespace DarkSpace.Core.Economy.Currencies;

/// <summary>Квитанция успешного обмена валюты.</summary>
/// <param name="FromCurrency">Код проданной валюты.</param>
/// <param name="ToCurrency">Код купленной валюты.</param>
/// <param name="FromAmountMinor">Списано минорных единиц исходной валюты.</param>
/// <param name="GrossToMinor">Начислено до комиссии в минорных единицах целевой валюты.</param>
/// <param name="FeeMinor">Комиссия в минорных единицах целевой валюты.</param>
/// <param name="NetToMinor">Зачислено после комиссии в минорных единицах целевой валюты.</param>
/// <param name="MidRate">Средний курс сделки.</param>
/// <param name="EffectiveRate">Эффективный курс сделки (со спредом).</param>
/// <param name="SpreadBps">Спред сделки, б.п.</param>
/// <param name="FeeBps">Комиссия сделки, б.п.</param>
/// <param name="EpochDay">День мира сделки.</param>
/// <param name="LedgerSequence">Номер записи журнала кошелька.</param>
/// <param name="Memo">Примечание сделки.</param>
public sealed record ExchangeReceipt(
    string FromCurrency,
    string ToCurrency,
    long FromAmountMinor,
    long GrossToMinor,
    long FeeMinor,
    long NetToMinor,
    decimal MidRate,
    decimal EffectiveRate,
    int SpreadBps,
    int FeeBps,
    long EpochDay,
    int LedgerSequence,
    string Memo);

/// <summary>Квитанция успешного перевода между кошельками.</summary>
/// <param name="Currency">Код валюты перевода.</param>
/// <param name="AmountMinor">Сумма перевода в минорных единицах.</param>
/// <param name="FromWalletId">Кошелёк-отправитель.</param>
/// <param name="ToWalletId">Кошелёк-получатель.</param>
/// <param name="EpochDay">День мира перевода.</param>
/// <param name="FromSequence">Номер записи журнала отправителя.</param>
/// <param name="ToSequence">Номер записи журнала получателя.</param>
/// <param name="Memo">Примечание перевода.</param>
public sealed record TransferReceipt(
    string Currency,
    long AmountMinor,
    string FromWalletId,
    string ToWalletId,
    long EpochDay,
    int FromSequence,
    int ToSequence,
    string Memo);

/// <summary>Квитанция успешного начисления на кошелёк.</summary>
/// <param name="Currency">Код валюты.</param>
/// <param name="AmountMinor">Начисленная сумма в минорных единицах.</param>
/// <param name="EpochDay">День мира начисления.</param>
/// <param name="Sequence">Номер записи журнала кошелька.</param>
/// <param name="Sandbox">Было ли начисление песочным.</param>
/// <param name="Memo">Примечание начисления.</param>
public sealed record GrantReceipt(
    string Currency,
    long AmountMinor,
    long EpochDay,
    int Sequence,
    bool Sandbox,
    string Memo);

/// <summary>
/// Сервис обмена и переводов: котировки, атомарный обмен с комиссией и спредом,
/// переводы между кошельками и начисления. Ведёт историю курсов и следит за изоляцией песочницы.
/// </summary>
/// <remarks>
/// <para>
/// Любая операция сначала полностью проверяет входные данные, валюты, остаток, лимиты,
/// переполнение, котировку и защиту от арбитража, и только потом меняет кошельки и журналы.
/// При отказе кошельки и журналы не изменяются.
/// </para>
/// <para>
/// Сервис с ненулевыми <see cref="SandboxFlags"/> работает только с песочными кошельками;
/// обычный сервис — только с обычными. Смешивать их нельзя (код
/// <see cref="CurrencyErrorCode.SandboxRestricted"/>).
/// </para>
/// </remarks>
public sealed class CurrencyExchangeService
{
    private readonly CurrencyRules _rules;

    /// <summary>Создаёт сервис обмена для мира.</summary>
    /// <param name="catalog">Каталог валют мира.</param>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="rules">Правила обмена (копируются и нормализуются; <see langword="null"/> — по умолчанию).</param>
    /// <param name="tradeLinks">Сеть торговых связей (копируется; <see langword="null"/> — без связей).</param>
    /// <param name="sandboxFlags">Флаги песочницы (ненулевые включают песочный режим).</param>
    /// <param name="history">Внешняя история курсов (принимается во владение; <see langword="null"/> — новая).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="catalog"/> равен <see langword="null"/>.</exception>
    public CurrencyExchangeService(
        CurrencyCatalog catalog,
        ulong worldSeed,
        CurrencyRules? rules = null,
        TradeNetwork? tradeLinks = null,
        CurrencySandboxFlags sandboxFlags = CurrencySandboxFlags.None,
        RateHistory? history = null)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        Catalog = catalog;
        WorldSeed = worldSeed;
        _rules = rules is null ? new CurrencyRules() : rules.Clone();
        _rules.Normalize();
        TradeLinks = tradeLinks?.Clone();
        SandboxFlags = CurrencySandboxPolicy.Normalize(sandboxFlags);
        History = history ?? new RateHistory();
    }

    /// <summary>Каталог валют сервиса.</summary>
    public CurrencyCatalog Catalog { get; }

    /// <summary>Мировой сид вселенной.</summary>
    public ulong WorldSeed { get; }

    /// <summary>Нормализованная копия правил обмена.</summary>
    public CurrencyRules Rules => _rules;

    /// <summary>Копия сети торговых связей или <see langword="null"/>.</summary>
    public TradeNetwork? TradeLinks { get; }

    /// <summary>Флаги песочницы сервиса.</summary>
    public CurrencySandboxFlags SandboxFlags { get; }

    /// <summary>Работает ли сервис в песочном режиме.</summary>
    public bool IsSandbox => CurrencySandboxPolicy.IsSandbox(SandboxFlags);

    /// <summary>История котировок, записанных сервисом.</summary>
    public RateHistory History { get; }

    /// <summary>
    /// Возвращает котировку обмена и записывает её снимок в <see cref="History"/>.
    /// </summary>
    /// <param name="from">Код исходной валюты.</param>
    /// <param name="to">Код целевой валюты.</param>
    /// <param name="context">Контекст рынка; мировой сид должен совпадать с сидом сервиса.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="context"/> равен <see langword="null"/>.</exception>
    public CurrencyResult<ExchangeQuote> Quote(string from, string to, CurrencyMarketContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.WorldSeed != WorldSeed)
        {
            return CurrencyMessages.Fail<ExchangeQuote>(
                CurrencyErrorCode.InvalidContext, "Контекст рынка относится к другому мировому сиду.");
        }

        CurrencyResult<ExchangeQuote> result = ExchangeRateEngine.Quote(
            Catalog, from, to, context, TradeLinks, _rules, SandboxFlags);
        if (result.Success && result.Value is not null
            && !string.Equals(result.Value.From, result.Value.To, StringComparison.Ordinal))
        {
            History.Add(result.Value);
        }

        return result;
    }

    /// <summary>
    /// Атомарно обменивает валюту на кошельке по детерминированному курсу со спредом и комиссией.
    /// </summary>
    /// <param name="wallet">Кошелёк, с которого списывается исходная валюта.</param>
    /// <param name="from">Код исходной валюты.</param>
    /// <param name="to">Код целевой валюты.</param>
    /// <param name="amountMinor">Сумма в минорных единицах исходной валюты.</param>
    /// <param name="context">Контекст рынка.</param>
    /// <param name="memo">Необязательное примечание.</param>
    /// <returns>Квитанция обмена или отказ; при отказе кошелёк не изменяется.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="wallet"/> или <paramref name="context"/> равны <see langword="null"/>.</exception>
    public CurrencyResult<ExchangeReceipt> Exchange(
        CurrencyWallet wallet,
        string from,
        string to,
        long amountMinor,
        CurrencyMarketContext context,
        string? memo = null)
    {
        ArgumentNullException.ThrowIfNull(wallet);
        ArgumentNullException.ThrowIfNull(context);

        if (wallet.IsSandbox != IsSandbox)
        {
            return CurrencyMessages.Fail<ExchangeReceipt>(
                CurrencyErrorCode.SandboxRestricted,
                wallet.IsSandbox
                    ? "Песочный кошелёк нельзя обслуживать обычным обменом."
                    : "Обычный кошелёк нельзя обслуживать песочным обменом.");
        }

        if (context.WorldSeed != WorldSeed)
        {
            return CurrencyMessages.Fail<ExchangeReceipt>(
                CurrencyErrorCode.InvalidContext, "Контекст рынка относится к другому мировому сиду.");
        }

        if (string.IsNullOrWhiteSpace(from) || string.IsNullOrWhiteSpace(to))
        {
            return CurrencyMessages.Fail<ExchangeReceipt>(CurrencyErrorCode.InvalidCode);
        }

        CurrencyDefinition? fromDefinition = Catalog.Find(from);
        if (fromDefinition is null)
        {
            return CurrencyMessages.Fail<ExchangeReceipt>(
                CurrencyErrorCode.UnknownCurrency, "Исходная валюта не найдена: " + from.Trim() + ".");
        }

        CurrencyDefinition? toDefinition = Catalog.Find(to);
        if (toDefinition is null)
        {
            return CurrencyMessages.Fail<ExchangeReceipt>(
                CurrencyErrorCode.UnknownCurrency, "Целевая валюта не найдена: " + to.Trim() + ".");
        }

        if (string.Equals(fromDefinition.Code, toDefinition.Code, StringComparison.Ordinal))
        {
            return CurrencyMessages.Fail<ExchangeReceipt>(CurrencyErrorCode.SameCurrency);
        }

        if (!fromDefinition.IsConvertibleToCredits || !toDefinition.IsConvertibleToCredits)
        {
            return CurrencyMessages.Fail<ExchangeReceipt>(CurrencyErrorCode.CurrencyNotConvertible);
        }

        if (amountMinor <= 0)
        {
            return CurrencyMessages.Fail<ExchangeReceipt>(
                CurrencyErrorCode.InvalidAmount, "Сумма обмена должна быть положительной.");
        }

        if (amountMinor > _rules.MaxExchangeMinor || amountMinor > CurrencyLimits.MaxAmountMinor)
        {
            return CurrencyMessages.Fail<ExchangeReceipt>(
                CurrencyErrorCode.AmountTooLarge, "Сумма обмена превышает лимит операции.");
        }

        if (wallet.GetBalance(fromDefinition.Code) < amountMinor)
        {
            return CurrencyMessages.Fail<ExchangeReceipt>(CurrencyErrorCode.InsufficientFunds);
        }

        if (!wallet.HasLedgerCapacity(1))
        {
            return CurrencyMessages.Fail<ExchangeReceipt>(
                CurrencyErrorCode.InvalidState, "Журнал кошелька переполнен.");
        }

        CurrencyResult<ExchangeQuote> quoteResult = ExchangeRateEngine.Quote(
            Catalog, fromDefinition.Code, toDefinition.Code, context, TradeLinks, _rules, SandboxFlags);
        if (!quoteResult.Success || quoteResult.Value is null)
        {
            return CurrencyMessages.Fail<ExchangeReceipt>(
                quoteResult.Code, string.IsNullOrEmpty(quoteResult.Message) ? CurrencyMessages.For(quoteResult.Code) : quoteResult.Message);
        }

        ExchangeQuote quote = quoteResult.Value;
        ArbitrageCheck arbitrage = ArbitrageGuard.Check(
            Catalog, fromDefinition.Code, toDefinition.Code, context, TradeLinks, _rules, SandboxFlags);
        if (!arbitrage.IsSafe)
        {
            return CurrencyMessages.Fail<ExchangeReceipt>(
                CurrencyErrorCode.ArbitrageBlocked,
                string.IsNullOrEmpty(arbitrage.Reason) ? CurrencyMessages.For(CurrencyErrorCode.ArbitrageBlocked) : arbitrage.Reason);
        }

        decimal majorFrom = CurrencyMath.MinorToMajor(amountMinor, fromDefinition.Decimals);
        decimal majorTo = majorFrom * quote.EffectiveRate;
        long grossToMinor;
        try
        {
            grossToMinor = CurrencyMath.MajorToMinor(majorTo, toDefinition.Decimals);
        }
        catch (OverflowException)
        {
            return CurrencyMessages.Fail<ExchangeReceipt>(CurrencyErrorCode.Overflow);
        }

        if (grossToMinor <= 0)
        {
            return CurrencyMessages.Fail<ExchangeReceipt>(
                CurrencyErrorCode.AmountTooSmall, "Сумма слишком мала для обмена в целевую валюту.");
        }

        if (grossToMinor > CurrencyLimits.MaxAmountMinor)
        {
            return CurrencyMessages.Fail<ExchangeReceipt>(
                CurrencyErrorCode.AmountTooLarge, "Результат обмена превышает лимит суммы.");
        }

        long feeMinor = 0;
        if (quote.FeeBps > 0)
        {
            try
            {
                feeMinor = CurrencyMath.MulDivCeiling(grossToMinor, quote.FeeBps, 10000L);
            }
            catch (OverflowException)
            {
                return CurrencyMessages.Fail<ExchangeReceipt>(CurrencyErrorCode.Overflow);
            }
        }

        long netToMinor = grossToMinor - feeMinor;
        if (netToMinor <= 0)
        {
            return CurrencyMessages.Fail<ExchangeReceipt>(
                CurrencyErrorCode.AmountTooSmall, "Комиссия съедает всю сумму обмена.");
        }

        long currentTo = wallet.GetBalance(toDefinition.Code);
        if (!CurrencyMath.TryAdd(currentTo, netToMinor, out long updatedTo) || updatedTo < 0)
        {
            return CurrencyMessages.Fail<ExchangeReceipt>(CurrencyErrorCode.Overflow);
        }

        if (updatedTo > CurrencyLimits.MaxAmountMinor)
        {
            return CurrencyMessages.Fail<ExchangeReceipt>(
                CurrencyErrorCode.AmountTooLarge, "Баланс целевой валюты превысит лимит.");
        }

        string normalizedMemo = CurrencyWallet.NormalizeMemo(memo);
        wallet.ApplyDelta(fromDefinition.Code, -amountMinor);
        wallet.ApplyDelta(toDefinition.Code, netToMinor);
        WalletLedgerEntry entry = wallet.AppendLedger(
            WalletLedgerEntryKind.Exchange,
            context.EpochDay,
            fromDefinition.Code,
            -amountMinor,
            toDefinition.Code,
            netToMinor,
            feeMinor,
            quote.EffectiveRate,
            string.Empty,
            normalizedMemo);
        History.Add(quote);
        return CurrencyResult<ExchangeReceipt>.Ok(new ExchangeReceipt(
            fromDefinition.Code,
            toDefinition.Code,
            amountMinor,
            grossToMinor,
            feeMinor,
            netToMinor,
            quote.MidRate,
            quote.EffectiveRate,
            quote.SpreadBps,
            quote.FeeBps,
            context.EpochDay,
            entry.Sequence,
            entry.Memo));
    }

    /// <summary>
    /// Атомарно переводит валюту между двумя кошельками без комиссии.
    /// </summary>
    /// <param name="fromWallet">Кошелёк-отправитель.</param>
    /// <param name="toWallet">Кошелёк-получатель.</param>
    /// <param name="currency">Код валюты перевода.</param>
    /// <param name="amountMinor">Сумма в минорных единицах.</param>
    /// <param name="epochDay">День мира.</param>
    /// <param name="memo">Необязательное примечание.</param>
    /// <returns>Квитанция перевода или отказ; при отказе оба кошелька не изменяются.</returns>
    /// <exception cref="ArgumentNullException">Если любой из кошельков равен <see langword="null"/>.</exception>
    public CurrencyResult<TransferReceipt> Transfer(
        CurrencyWallet fromWallet,
        CurrencyWallet toWallet,
        string currency,
        long amountMinor,
        long epochDay,
        string? memo = null)
    {
        ArgumentNullException.ThrowIfNull(fromWallet);
        ArgumentNullException.ThrowIfNull(toWallet);

        if (fromWallet.IsSandbox != IsSandbox || toWallet.IsSandbox != IsSandbox)
        {
            return CurrencyMessages.Fail<TransferReceipt>(
                CurrencyErrorCode.SandboxRestricted,
                "Перевод возможен только между кошельками одного режима (обычный или песочный).");
        }

        if (ReferenceEquals(fromWallet, toWallet)
            || string.Equals(fromWallet.Id, toWallet.Id, StringComparison.Ordinal))
        {
            return CurrencyMessages.Fail<TransferReceipt>(CurrencyErrorCode.SameWallet);
        }

        if (string.IsNullOrWhiteSpace(currency))
        {
            return CurrencyMessages.Fail<TransferReceipt>(CurrencyErrorCode.InvalidCode);
        }

        CurrencyDefinition? definition = Catalog.Find(currency);
        if (definition is null)
        {
            return CurrencyMessages.Fail<TransferReceipt>(
                CurrencyErrorCode.UnknownCurrency, "Валюта не найдена: " + currency.Trim() + ".");
        }

        if (amountMinor <= 0)
        {
            return CurrencyMessages.Fail<TransferReceipt>(
                CurrencyErrorCode.InvalidAmount, "Сумма перевода должна быть положительной.");
        }

        if (amountMinor > _rules.MaxExchangeMinor || amountMinor > CurrencyLimits.MaxAmountMinor)
        {
            return CurrencyMessages.Fail<TransferReceipt>(
                CurrencyErrorCode.AmountTooLarge, "Сумма перевода превышает лимит операции.");
        }

        if (epochDay < 0)
        {
            return CurrencyMessages.Fail<TransferReceipt>(
                CurrencyErrorCode.InvalidAmount, "День мира не может быть отрицательным.");
        }

        if (fromWallet.GetBalance(definition.Code) < amountMinor)
        {
            return CurrencyMessages.Fail<TransferReceipt>(CurrencyErrorCode.InsufficientFunds);
        }

        if (!fromWallet.HasLedgerCapacity(1) || !toWallet.HasLedgerCapacity(1))
        {
            return CurrencyMessages.Fail<TransferReceipt>(
                CurrencyErrorCode.InvalidState, "Журнал одного из кошельков переполнен.");
        }

        long currentTo = toWallet.GetBalance(definition.Code);
        if (!CurrencyMath.TryAdd(currentTo, amountMinor, out long updatedTo) || updatedTo < 0)
        {
            return CurrencyMessages.Fail<TransferReceipt>(CurrencyErrorCode.Overflow);
        }

        if (updatedTo > CurrencyLimits.MaxAmountMinor)
        {
            return CurrencyMessages.Fail<TransferReceipt>(
                CurrencyErrorCode.AmountTooLarge, "Баланс получателя превысит лимит.");
        }

        string normalizedMemo = CurrencyWallet.NormalizeMemo(memo);
        fromWallet.ApplyDelta(definition.Code, -amountMinor);
        toWallet.ApplyDelta(definition.Code, amountMinor);
        WalletLedgerEntry outEntry = fromWallet.AppendLedger(
            WalletLedgerEntryKind.TransferOut,
            epochDay,
            definition.Code,
            -amountMinor,
            string.Empty,
            0,
            0,
            0m,
            toWallet.Id,
            normalizedMemo);
        WalletLedgerEntry inEntry = toWallet.AppendLedger(
            WalletLedgerEntryKind.TransferIn,
            epochDay,
            definition.Code,
            amountMinor,
            string.Empty,
            0,
            0,
            0m,
            fromWallet.Id,
            normalizedMemo);
        return CurrencyResult<TransferReceipt>.Ok(new TransferReceipt(
            definition.Code,
            amountMinor,
            fromWallet.Id,
            toWallet.Id,
            epochDay,
            outEntry.Sequence,
            inEntry.Sequence,
            normalizedMemo));
    }

    /// <summary>
    /// Начисляет валюту на кошелёк (награда, миграция или песочная выдача) с записью в журнал.
    /// </summary>
    /// <param name="wallet">Кошелёк-получатель.</param>
    /// <param name="currency">Код валюты.</param>
    /// <param name="amountMinor">Сумма в минорных единицах.</param>
    /// <param name="epochDay">День мира.</param>
    /// <param name="memo">Необязательное примечание.</param>
    /// <returns>Квитанция начисления или отказ; при отказе кошелёк не изменяется.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="wallet"/> равен <see langword="null"/>.</exception>
    public CurrencyResult<GrantReceipt> Grant(
        CurrencyWallet wallet,
        string currency,
        long amountMinor,
        long epochDay,
        string? memo = null)
    {
        ArgumentNullException.ThrowIfNull(wallet);

        if (wallet.IsSandbox != IsSandbox)
        {
            return CurrencyMessages.Fail<GrantReceipt>(
                CurrencyErrorCode.SandboxRestricted,
                "Начисление возможно только на кошелёк того же режима (обычный или песочный).");
        }

        if (string.IsNullOrWhiteSpace(currency))
        {
            return CurrencyMessages.Fail<GrantReceipt>(CurrencyErrorCode.InvalidCode);
        }

        CurrencyDefinition? definition = Catalog.Find(currency);
        if (definition is null)
        {
            return CurrencyMessages.Fail<GrantReceipt>(
                CurrencyErrorCode.UnknownCurrency, "Валюта не найдена: " + currency.Trim() + ".");
        }

        if (amountMinor <= 0)
        {
            return CurrencyMessages.Fail<GrantReceipt>(
                CurrencyErrorCode.InvalidAmount, "Сумма начисления должна быть положительной.");
        }

        if (amountMinor > CurrencyLimits.MaxAmountMinor)
        {
            return CurrencyMessages.Fail<GrantReceipt>(
                CurrencyErrorCode.AmountTooLarge, "Сумма начисления превышает лимит.");
        }

        if (epochDay < 0)
        {
            return CurrencyMessages.Fail<GrantReceipt>(
                CurrencyErrorCode.InvalidAmount, "День мира не может быть отрицательным.");
        }

        if (!wallet.HasLedgerCapacity(1))
        {
            return CurrencyMessages.Fail<GrantReceipt>(
                CurrencyErrorCode.InvalidState, "Журнал кошелька переполнен.");
        }

        long current = wallet.GetBalance(definition.Code);
        if (!CurrencyMath.TryAdd(current, amountMinor, out long updated) || updated < 0)
        {
            return CurrencyMessages.Fail<GrantReceipt>(CurrencyErrorCode.Overflow);
        }

        if (updated > CurrencyLimits.MaxAmountMinor)
        {
            return CurrencyMessages.Fail<GrantReceipt>(
                CurrencyErrorCode.AmountTooLarge, "Баланс кошелька превысит лимит.");
        }

        string normalizedMemo = CurrencyWallet.NormalizeMemo(memo);
        wallet.ApplyDelta(definition.Code, amountMinor);
        WalletLedgerEntry entry = wallet.AppendLedger(
            wallet.IsSandbox ? WalletLedgerEntryKind.SandboxGrant : WalletLedgerEntryKind.Grant,
            epochDay,
            definition.Code,
            amountMinor,
            string.Empty,
            0,
            0,
            0m,
            string.Empty,
            normalizedMemo);
        return CurrencyResult<GrantReceipt>.Ok(new GrantReceipt(
            definition.Code,
            amountMinor,
            epochDay,
            entry.Sequence,
            wallet.IsSandbox,
            entry.Memo));
    }
}
