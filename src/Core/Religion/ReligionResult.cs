namespace DarkSpace.Core.Religion;

/// <summary>Результат операции религиозного модуля: успех/отказ, код причины и русский текст.</summary>
/// <param name="Success">Успешна ли операция.</param>
/// <param name="Code">Код причины (<see cref="ReligionErrorCode.None"/> при успехе).</param>
/// <param name="Message">Русский текст причины отказа (пустой при успехе).</param>
public sealed record ReligionResult(bool Success, ReligionErrorCode Code, string Message)
{
    /// <summary>Создаёт успешный результат.</summary>
    public static ReligionResult Ok() => new(true, ReligionErrorCode.None, string.Empty);

    /// <summary>Создаёт отказ с кодом и русским текстом причины.</summary>
    /// <param name="code">Код причины.</param>
    /// <param name="message">Текст причины.</param>
    public static ReligionResult Fail(ReligionErrorCode code, string message) => new(false, code, message);
}

/// <summary>Результат операции, возвращающий созданный или изменённый объект.</summary>
/// <typeparam name="T">Тип результата (ссылочный).</typeparam>
/// <param name="Success">Успешна ли операция.</param>
/// <param name="Code">Код причины (<see cref="ReligionErrorCode.None"/> при успехе).</param>
/// <param name="Message">Русский текст причины отказа (пустой при успехе).</param>
/// <param name="Value">Результат операции или <see langword="null"/> при отказе.</param>
public sealed record ReligionResult<T>(bool Success, ReligionErrorCode Code, string Message, T? Value)
    where T : class
{
    /// <summary>Создаёт успешный результат со значением.</summary>
    /// <param name="value">Результат операции.</param>
    public static ReligionResult<T> Ok(T value) => new(true, ReligionErrorCode.None, string.Empty, value);

    /// <summary>Создаёт отказ с кодом и русским текстом причины.</summary>
    /// <param name="code">Код причины.</param>
    /// <param name="message">Текст причины.</param>
    public static ReligionResult<T> Fail(ReligionErrorCode code, string message)
        => new(false, code, message, null);
}

/// <summary>Русские тексты отказов религиозного модуля (без зависимости от культуры).</summary>
public static class ReligionMessages
{
    /// <summary>Возвращает общий русский текст для кода ошибки.</summary>
    /// <param name="code">Код причины.</param>
    public static string For(ReligionErrorCode code) => code switch
    {
        ReligionErrorCode.None => string.Empty,
        ReligionErrorCode.InvalidParameter => "Некорректный параметр религиозной операции.",
        ReligionErrorCode.UnknownReligion => "Религия не найдена.",
        ReligionErrorCode.UnknownOrganization => "Религиозная организация не найдена.",
        ReligionErrorCode.UnknownRitual => "У этой веры нет такого обряда.",
        ReligionErrorCode.RitualNotAllowed => "Условия обряда не выполнены.",
        ReligionErrorCode.InsufficientPiety => "Верующий недостаточно набожен для этого обряда.",
        ReligionErrorCode.InsufficientFunds => "Не хватает кредитов на обряд или десятину.",
        ReligionErrorCode.InsufficientGoods => "Не хватает товаров и припасов для обряда.",
        ReligionErrorCode.WrongDay => "Обряд проводится только в праздничный день.",
        ReligionErrorCode.InsufficientSanctity => "Святости организации не хватает для обряда.",
        ReligionErrorCode.AlreadyPerformed => "Обряд уже проведён, кулдаун не истёк.",
        ReligionErrorCode.InvalidDeity => "Божество или его отношение заданы некорректно.",
        ReligionErrorCode.InvalidRelation => "Связь между религиями задана некорректно.",
        ReligionErrorCode.InvalidFaithProfile => "Профиль веры задан некорректно.",
        ReligionErrorCode.SchismNotAllowed => "Раскол невозможен: община слишком сплочена.",
        ReligionErrorCode.HeresyDetected => "Обнаружена ересь, требуется дознание.",
        _ => "Религиозная операция отклонена.",
    };

    /// <summary>Создаёт отказ с общим текстом для кода.</summary>
    /// <param name="code">Код причины.</param>
    public static ReligionResult Fail(ReligionErrorCode code) => ReligionResult.Fail(code, For(code));

    /// <summary>Создаёт отказ с уточнённым русским текстом.</summary>
    /// <param name="code">Код причины.</param>
    /// <param name="message">Уточнённый текст причины.</param>
    public static ReligionResult Fail(ReligionErrorCode code, string message)
        => ReligionResult.Fail(code, message);
}
