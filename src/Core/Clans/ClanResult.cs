namespace DarkSpace.Core.Clans;

/// <summary>Результат операции клана: успех/отказ, код причины и русский текст.</summary>
/// <param name="Success">Успешна ли операция.</param>
/// <param name="Code">Код причины (<see cref="ClanErrorCode.None"/> при успехе).</param>
/// <param name="Message">Русский текст причины отказа (пустой при успехе).</param>
public sealed record ClanResult(bool Success, ClanErrorCode Code, string Message)
{
    /// <summary>Создаёт успешный результат.</summary>
    public static ClanResult Ok() => new(true, ClanErrorCode.None, string.Empty);

    /// <summary>Создаёт отказ с кодом и русским текстом причины.</summary>
    /// <param name="code">Код причины.</param>
    /// <param name="message">Текст причины.</param>
    public static ClanResult Fail(ClanErrorCode code, string message) => new(false, code, message);
}

/// <summary>Результат операции клана, возвращающий созданный или изменённый объект.</summary>
/// <typeparam name="T">Тип результата (ссылочный).</typeparam>
/// <param name="Success">Успешна ли операция.</param>
/// <param name="Code">Код причины (<see cref="ClanErrorCode.None"/> при успехе).</param>
/// <param name="Message">Русский текст причины отказа (пустой при успехе).</param>
/// <param name="Value">Результат операции или <see langword="null"/> при отказе.</param>
public sealed record ClanResult<T>(bool Success, ClanErrorCode Code, string Message, T? Value)
    where T : class
{
    /// <summary>Создаёт успешный результат со значением.</summary>
    /// <param name="value">Результат операции.</param>
    public static ClanResult<T> Ok(T value) => new(true, ClanErrorCode.None, string.Empty, value);

    /// <summary>Создаёт отказ с кодом и русским текстом причины.</summary>
    /// <param name="code">Код причины.</param>
    /// <param name="message">Текст причины.</param>
    public static ClanResult<T> Fail(ClanErrorCode code, string message)
        => new(false, code, message, null);
}

/// <summary>Русские тексты отказов кланового модуля (без зависимости от культуры).</summary>
public static class ClanMessages
{
    /// <summary>Возвращает общий русский текст для кода ошибки.</summary>
    /// <param name="code">Код причины.</param>
    public static string For(ClanErrorCode code) => code switch
    {
        ClanErrorCode.None => string.Empty,
        ClanErrorCode.InvalidParameter => "Некорректный параметр операции.",
        ClanErrorCode.UnknownClan => "Клан не найден.",
        ClanErrorCode.TagInvalid => "Тег клана должен состоять из 2–5 букв или цифр.",
        ClanErrorCode.TagTaken => "Этот тег уже занят другим кланом.",
        ClanErrorCode.NameInvalid => "Название клана должно содержать от 2 до 40 символов.",
        ClanErrorCode.EmblemInvalid => "Эмблема или цвета клана заданы некорректно.",
        ClanErrorCode.MottoInvalid => "Девиз клана слишком длинный.",
        ClanErrorCode.DescriptionInvalid => "Описание клана слишком длинное.",
        ClanErrorCode.PlayerNameInvalid => "Имя игрока пустое или слишком длинное.",
        ClanErrorCode.AlreadyInClan => "Игрок уже состоит в клане.",
        ClanErrorCode.NotMember => "Игрок не состоит в этом клане.",
        ClanErrorCode.PermissionDenied => "У вашей роли недостаточно прав для этого действия.",
        ClanErrorCode.ClanFull => "В клане нет свободных мест.",
        ClanErrorCode.TargetNotMember => "Целевой игрок не состоит в клане.",
        ClanErrorCode.CannotKickLeader => "Нельзя исключить лидера клана.",
        ClanErrorCode.CannotKickSelf => "Нельзя исключить самого себя.",
        ClanErrorCode.InsufficientRank => "Нельзя выполнить действие над участником равного или более высокого ранга.",
        ClanErrorCode.CannotLeaveAsLeader => "Лидер не может выйти из клана: передайте лидерство или распустите клан.",
        ClanErrorCode.CannotChangeLeaderRole => "Нельзя изменить роль лидера через назначение ролей.",
        ClanErrorCode.CannotAssignLeaderRole => "Роль лидера назначается только через передачу лидерства.",
        ClanErrorCode.RoleInvalid => "Неизвестная роль клана.",
        ClanErrorCode.InviteNotFound => "Приглашение не найдено.",
        ClanErrorCode.InviteExpired => "Срок приглашения истёк.",
        ClanErrorCode.InviteAlreadyExists => "Приглашение этому игроку уже отправлено.",
        ClanErrorCode.InviteLimitReached => "Достигнут лимит ожидающих приглашений.",
        ClanErrorCode.ApplicationNotFound => "Заявка не найдена.",
        ClanErrorCode.ApplicationExpired => "Срок заявки истёк.",
        ClanErrorCode.ApplicationAlreadyExists => "Заявка от этого игрока уже рассматривается.",
        ClanErrorCode.ApplicationLimitReached => "Достигнут лимит ожидающих заявок.",
        ClanErrorCode.ApplicationMessageTooLong => "Сообщение заявки слишком длинное.",
        ClanErrorCode.JoinPolicyClosed => "Клан закрыт для вступления.",
        ClanErrorCode.JoinPolicyNotOpen => "Клан не принимает свободное вступление.",
        ClanErrorCode.JoinPolicyNotApplication => "Клан не принимает заявки на вступление.",
        ClanErrorCode.InvalidJoinCode => "Неверный код приглашения.",
        ClanErrorCode.JoinCodeExpired => "Срок кода приглашения истёк.",
        ClanErrorCode.TreasuryLimitExceeded => "Превышен лимит кредитов казны.",
        ClanErrorCode.InsufficientTreasury => "В казне недостаточно кредитов.",
        ClanErrorCode.InsufficientResources => "Недостаточно ресурсов.",
        ClanErrorCode.TreasuryResourceLimitExceeded => "Превышен лимит хранения ресурса.",
        ClanErrorCode.InvalidAmount => "Некорректная сумма или количество.",
        ClanErrorCode.GoalNotFound => "Цель клана не найдена.",
        ClanErrorCode.GoalLimitReached => "Достигнут лимит активных целей клана.",
        ClanErrorCode.GoalAlreadyCompleted => "Цель уже завершена.",
        ClanErrorCode.GoalAmountExceedsRemaining => "Взнос превышает остаток до завершения цели.",
        ClanErrorCode.InvalidGoal => "Некорректные параметры цели.",
        ClanErrorCode.UnknownUpgrade => "Неизвестное улучшение клана.",
        ClanErrorCode.UpgradeAlreadyMax => "Улучшение уже достигло максимального уровня.",
        ClanErrorCode.StorageFull => "На общем складе нет свободных слотов.",
        ClanErrorCode.StorageWeightExceeded => "Превышен лимит веса общего склада.",
        ClanErrorCode.StorageNotEnough => "На общем складе недостаточно предметов.",
        ClanErrorCode.StorageReserved => "Часть предметов зарезервирована и недоступна для выдачи.",
        ClanErrorCode.StorageStackMismatch => "Этот предмет уже хранится с другим весом единицы.",
        ClanErrorCode.StorageWeightInvalid => "Вес единицы предмета должен быть неотрицательным конечным числом.",
        ClanErrorCode.BaseNotFound => "База клана не найдена.",
        ClanErrorCode.BaseAlreadyRegistered => "Этот контейнер уже зарегистрирован как база клана.",
        ClanErrorCode.BaseInUse => "База используется активными резервами склада.",
        ClanErrorCode.BaseLimitReached => "Достигнут лимит баз клана.",
        ClanErrorCode.BaseInvalid => "Некорректные параметры базы клана.",
        ClanErrorCode.ReserveNotFound => "Резерв склада не найден.",
        ClanErrorCode.ReserveLimitReached => "Достигнут лимит резервов склада.",
        ClanErrorCode.ChatEmpty => "Сообщение чата не может быть пустым.",
        ClanErrorCode.ChatTooLong => "Сообщение чата слишком длинное.",
        ClanErrorCode.MeetingNotFound => "Сходка не найдена.",
        ClanErrorCode.MeetingLimitReached => "Достигнут лимит активных сходок.",
        ClanErrorCode.MeetingNotActive => "Сходка уже завершена, отменена или истекла.",
        ClanErrorCode.MeetingInvalid => "Некорректные параметры сходки.",
        ClanErrorCode.WarNotFound => "Война не найдена.",
        ClanErrorCode.WarAlreadyActive => "Между кланами уже идёт активная война.",
        ClanErrorCode.WarSelf => "Клан не может объявить войну самому себе.",
        ClanErrorCode.WarNotActive => "Война уже завершена или отменена.",
        ClanErrorCode.WarNotParticipant => "Игрок не участвует в этой войне.",
        ClanErrorCode.WarInvalid => "Некорректные параметры войны.",
        _ => "Операция клана отклонена.",
    };

    /// <summary>Создаёт отказ с общим текстом для кода.</summary>
    /// <param name="code">Код причины.</param>
    public static ClanResult Fail(ClanErrorCode code) => ClanResult.Fail(code, For(code));

    /// <summary>Создаёт отказ с уточнённым русским текстом.</summary>
    /// <param name="code">Код причины.</param>
    /// <param name="message">Уточнённый текст причины.</param>
    public static ClanResult Fail(ClanErrorCode code, string message) => ClanResult.Fail(code, message);
}
