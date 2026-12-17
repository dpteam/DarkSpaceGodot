using System;

namespace DarkSpace.Core.Economy.Currencies;

/// <summary>Тип валюты в каталоге: определяет её роль и базовую волатильность.</summary>
public enum CurrencyKind
{
    /// <summary>Основная валюта (кредиты).</summary>
    Major = 0,

    /// <summary>Реликвии — дискретные ценности религиозных фракций.</summary>
    Relic = 1,

    /// <summary>Тёмные кристаллы — редкий ресурс опасных зон.</summary>
    Crystal = 2,

    /// <summary>Местная валюта мира или поселения.</summary>
    Local = 3,

    /// <summary>Валюта фракции.</summary>
    Faction = 4,

    /// <summary>Валюта конкретной станции.</summary>
    Station = 5,

    /// <summary>Криптовалюта (Архикоин).</summary>
    Crypto = 6,
}

/// <summary>Коды ошибок валютного модуля и Архикоина.</summary>
public enum CurrencyErrorCode
{
    /// <summary>Операция успешна.</summary>
    None = 0,

    /// <summary>Код валюты пустой или имеет недопустимый формат.</summary>
    InvalidCode = 1,

    /// <summary>Валюта отсутствует в каталоге.</summary>
    UnknownCurrency = 2,

    /// <summary>Сумма отрицательная, нулевая или недопустимого типа.</summary>
    InvalidAmount = 3,

    /// <summary>После комиссии не остаётся положительной суммы.</summary>
    AmountTooSmall = 4,

    /// <summary>Сумма превышает допустимый лимит модуля.</summary>
    AmountTooLarge = 5,

    /// <summary>Недостаточно средств на кошельке или счёте.</summary>
    InsufficientFunds = 6,

    /// <summary>Переполнение при арифметике сумм.</summary>
    Overflow = 7,

    /// <summary>Обмен валюты саму на себя не имеет смысла.</summary>
    SameCurrency = 8,

    /// <summary>Перевод на тот же кошелёк запрещён.</summary>
    SameWallet = 9,

    /// <summary>Валюта закрыта для обмена на кредиты.</summary>
    CurrencyNotConvertible = 10,

    /// <summary>Котировка не прошла проверку.</summary>
    InvalidQuote = 11,

    /// <summary>Курс заблокирован защитой от арбитража.</summary>
    ArbitrageBlocked = 12,

    /// <summary>Операция запрещена правилами изоляции песочницы.</summary>
    SandboxRestricted = 13,

    /// <summary>Контекст рынка некорректен.</summary>
    InvalidContext = 14,

    /// <summary>Кошелёк с таким идентификатором уже существует.</summary>
    DuplicateWallet = 15,

    /// <summary>Кошелёк не найден.</summary>
    WalletNotFound = 16,

    /// <summary>Цепочка реестра или журнала кошелька повреждена.</summary>
    InvalidLedger = 17,

    /// <summary>Состояние модуля или его сохранения некорректно.</summary>
    InvalidState = 18,

    /// <summary>Транзакция Архикоина некорректна.</summary>
    InvalidTransaction = 19,

    /// <summary>Комиссия ниже минимальной (газ).</summary>
    FeeTooLow = 20,

    /// <summary>Номер транзакции (nonce) не соответствует ожидаемому.</summary>
    InvalidNonce = 21,

    /// <summary>Пул неподтверждённых транзакций переполнен.</summary>
    MempoolFull = 22,

    /// <summary>Эмиссия Архикоина достигла предела.</summary>
    CapReached = 23,

    /// <summary>Адрес или идентификатор кошелька некорректен.</summary>
    InvalidAddress = 24,

    /// <summary>Блок реестра Архикоина некорректен.</summary>
    InvalidBlock = 25,
}

/// <summary>
/// Флаги песочницы для валютного модуля: экономические поблажки и изоляция прогресса.
/// </summary>
/// <remarks>
/// Любой ненулевой набор флагов переводит сервис обмена в песочный режим: он работает только
/// с песочными кошельками и не смешивает журналы с обычными. Флаги изоляции
/// (<see cref="IsolatedSave"/>, <see cref="SeparateLedger"/>, <see cref="NoAchievements"/>,
/// <see cref="NoLeaderboards"/>, <see cref="NoMarketImpact"/>) отключают влияние на прогресс.
/// </remarks>
[Flags]
public enum CurrencySandboxFlags
{
    /// <summary>Обычный режим без поблажек.</summary>
    None = 0,

    /// <summary>Бесплатный обмен: без спреда и комиссий.</summary>
    FreeExchange = 1 << 0,

    /// <summary>Нулевые комиссии обмена.</summary>
    NoFees = 1 << 1,

    /// <summary>Нулевой спред между курсами.</summary>
    NoSpread = 1 << 2,

    /// <summary>Фиксированные курсы без инфляции и рыночного шума.</summary>
    FixedRates = 1 << 3,

    /// <summary>Бесплатная выдача Архикоина (решает хост/песочница).</summary>
    FreeArchicoin = 1 << 4,

    /// <summary>Изолированный сейв: кошельки и реестры не попадают в обычный прогресс.</summary>
    IsolatedSave = 1 << 5,

    /// <summary>Достижения отключены для песочных операций.</summary>
    NoAchievements = 1 << 6,

    /// <summary>Рейтинги и таблицы лидеров отключены для песочных операций.</summary>
    NoLeaderboards = 1 << 7,

    /// <summary>Операции не влияют на рынок и мировую экономику.</summary>
    NoMarketImpact = 1 << 8,

    /// <summary>Отдельный журнал/реестр, не смешиваемый с обычными кошельками.</summary>
    SeparateLedger = 1 << 9,

    /// <summary>Все известные флаги песочницы.</summary>
    All = FreeExchange | NoFees | NoSpread | FixedRates | FreeArchicoin
        | IsolatedSave | NoAchievements | NoLeaderboards | NoMarketImpact | SeparateLedger,
}

/// <summary>Вид записи журнала кошелька.</summary>
public enum WalletLedgerEntryKind
{
    /// <summary>Начальная запись журнала.</summary>
    Genesis = 0,

    /// <summary>Начисление (награда, миграция, выдача).</summary>
    Grant = 1,

    /// <summary>Обмен валюты с комиссией.</summary>
    Exchange = 2,

    /// <summary>Списание при переводе на другой кошелёк.</summary>
    TransferOut = 3,

    /// <summary>Зачисление при переводе с другого кошелька.</summary>
    TransferIn = 4,

    /// <summary>Выдача в песочном режиме.</summary>
    SandboxGrant = 5,
}

/// <summary>Вид транзакции в реестре Архикоина.</summary>
public enum ArchicoinTransactionKind
{
    /// <summary>Перевод монет между адресатами.</summary>
    Transfer = 0,

    /// <summary>Постановка монет в стейк.</summary>
    Stake = 1,

    /// <summary>Вывод монет из стейка.</summary>
    Unstake = 2,
}

/// <summary>Числовые лимиты валютного модуля и Архикоина.</summary>
public static class CurrencyLimits
{
    /// <summary>Минимальная длина кода валюты.</summary>
    public const int MinCodeLength = 2;

    /// <summary>Максимальная длина кода валюты.</summary>
    public const int MaxCodeLength = 8;

    /// <summary>Максимум знаков после запятой у валюты.</summary>
    public const int MaxDecimals = 8;

    /// <summary>Максимальная сумма в минорных единицах за одну операцию.</summary>
    public const long MaxAmountMinor = 9_000_000_000_000_000L;

    /// <summary>Максимум валют в каталоге.</summary>
    public const int MaxCatalogCurrencies = 128;

    /// <summary>Максимум кошельков в одном сохранении.</summary>
    public const int MaxWallets = 64;

    /// <summary>Максимум записей журнала одного кошелька.</summary>
    public const int MaxLedgerEntriesPerWallet = 4096;

    /// <summary>Максимум снимков истории курсов.</summary>
    public const int MaxHistorySnapshots = 512;

    /// <summary>Максимальная длина идентификатора кошелька или адреса.</summary>
    public const int MaxIdLength = 64;

    /// <summary>Максимальная длина примечания к операции.</summary>
    public const int MaxMemoLength = 120;

    /// <summary>Минимальная длина названия валюты.</summary>
    public const int MaxNameLength = 48;

    /// <summary>Максимальная длина символа валюты.</summary>
    public const int MaxSymbolLength = 4;

    /// <summary>Максимальная длина описания валюты.</summary>
    public const int MaxDescriptionLength = 160;
}
