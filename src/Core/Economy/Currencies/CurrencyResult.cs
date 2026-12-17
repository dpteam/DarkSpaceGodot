namespace DarkSpace.Core.Economy.Currencies;

/// <summary>Результат операции валютного модуля: успех/отказ, код причины и русский текст.</summary>
/// <param name="Success">Успешна ли операция.</param>
/// <param name="Code">Код причины (<see cref="CurrencyErrorCode.None"/> при успехе).</param>
/// <param name="Message">Русский текст причины отказа (пустой при успехе).</param>
public sealed record CurrencyResult(bool Success, CurrencyErrorCode Code, string Message)
{
    /// <summary>Создаёт успешный результат.</summary>
    public static CurrencyResult Ok() => new(true, CurrencyErrorCode.None, string.Empty);

    /// <summary>Создаёт отказ с кодом и русским текстом причины.</summary>
    /// <param name="code">Код причины.</param>
    /// <param name="message">Текст причины.</param>
    public static CurrencyResult Fail(CurrencyErrorCode code, string message) => new(false, code, message);
}

/// <summary>Результат операции, возвращающий созданный или изменённый объект.</summary>
/// <typeparam name="T">Тип результата (ссылочный).</typeparam>
/// <param name="Success">Успешна ли операция.</param>
/// <param name="Code">Код причины (<see cref="CurrencyErrorCode.None"/> при успехе).</param>
/// <param name="Message">Русский текст причины отказа (пустой при успехе).</param>
/// <param name="Value">Результат операции или <see langword="null"/> при отказе.</param>
public sealed record CurrencyResult<T>(bool Success, CurrencyErrorCode Code, string Message, T? Value)
    where T : class
{
    /// <summary>Создаёт успешный результат со значением.</summary>
    /// <param name="value">Результат операции.</param>
    public static CurrencyResult<T> Ok(T value) => new(true, CurrencyErrorCode.None, string.Empty, value);

    /// <summary>Создаёт отказ с кодом и русским текстом.</summary>
    /// <param name="code">Код причины.</param>
    /// <param name="message">Текст причины.</param>
    public static CurrencyResult<T> Fail(CurrencyErrorCode code, string message)
        => new(false, code, message, null);
}

/// <summary>Русские тексты отказов валютного модуля (без зависимости от культуры).</summary>
public static class CurrencyMessages
{
    /// <summary>Возвращает общий русский текст для кода ошибки.</summary>
    /// <param name="code">Код причины.</param>
    public static string For(CurrencyErrorCode code) => code switch
    {
        CurrencyErrorCode.None => string.Empty,
        CurrencyErrorCode.InvalidCode => "Код валюты пустой или имеет недопустимый формат.",
        CurrencyErrorCode.UnknownCurrency => "Валюта не найдена в каталоге.",
        CurrencyErrorCode.InvalidAmount => "Сумма должна быть положительной и конечной.",
        CurrencyErrorCode.AmountTooSmall => "Сумма слишком мала: после комиссии ничего не остаётся.",
        CurrencyErrorCode.AmountTooLarge => "Сумма превышает допустимый лимит операции.",
        CurrencyErrorCode.InsufficientFunds => "Недостаточно средств на кошельке.",
        CurrencyErrorCode.Overflow => "Переполнение при расчёте суммы.",
        CurrencyErrorCode.SameCurrency => "Нельзя обменять валюту саму на себя.",
        CurrencyErrorCode.SameWallet => "Нельзя перевести средства на тот же кошелёк.",
        CurrencyErrorCode.CurrencyNotConvertible => "Эта валюта не обменивается на кредиты.",
        CurrencyErrorCode.InvalidQuote => "Котировка не прошла проверку.",
        CurrencyErrorCode.ArbitrageBlocked => "Курс заблокирован защитой от арбитража.",
        CurrencyErrorCode.SandboxRestricted => "Операция запрещена правилами изоляции песочницы.",
        CurrencyErrorCode.InvalidContext => "Контекст рынка некорректен.",
        CurrencyErrorCode.DuplicateWallet => "Кошелёк с таким идентификатором уже существует.",
        CurrencyErrorCode.WalletNotFound => "Кошелёк не найден.",
        CurrencyErrorCode.InvalidLedger => "Цепочка реестра или журнала повреждена.",
        CurrencyErrorCode.InvalidState => "Состояние валютного модуля некорректно.",
        CurrencyErrorCode.InvalidTransaction => "Транзакция Архикоина некорректна.",
        CurrencyErrorCode.FeeTooLow => "Комиссия ниже минимальной (газ).",
        CurrencyErrorCode.InvalidNonce => "Номер транзакции не соответствует ожидаемому.",
        CurrencyErrorCode.MempoolFull => "Пул неподтверждённых транзакций переполнен.",
        CurrencyErrorCode.CapReached => "Эмиссия Архикоина достигла предела.",
        CurrencyErrorCode.InvalidAddress => "Адрес или идентификатор кошелька некорректен.",
        CurrencyErrorCode.InvalidBlock => "Блок реестра Архикоина некорректен.",
        _ => "Валютная операция отклонена.",
    };

    /// <summary>Создаёт отказ с общим текстом для кода.</summary>
    /// <param name="code">Код причины.</param>
    public static CurrencyResult Fail(CurrencyErrorCode code) => CurrencyResult.Fail(code, For(code));

    /// <summary>Создаёт отказ с кодом и уточнённым русским текстом.</summary>
    /// <param name="code">Код причины.</param>
    /// <param name="message">Уточнённый текст.</param>
    public static CurrencyResult Fail(CurrencyErrorCode code, string message)
        => CurrencyResult.Fail(code, message);

    /// <summary>Создаёт обобщённый отказ с кодом и общим русским текстом причины.</summary>
    /// <typeparam name="T">Тип значения результата.</typeparam>
    /// <param name="code">Код причины.</param>
    public static CurrencyResult<T> Fail<T>(CurrencyErrorCode code)
        where T : class => CurrencyResult<T>.Fail(code, For(code));

    /// <summary>Создаёт обобщённый отказ с кодом и уточнённым текстом.</summary>
    /// <typeparam name="T">Тип значения результата.</typeparam>
    /// <param name="code">Код причины.</param>
    /// <param name="message">Уточнённый текст.</param>
    public static CurrencyResult<T> Fail<T>(CurrencyErrorCode code, string message)
        where T : class => CurrencyResult<T>.Fail(code, message);
}
