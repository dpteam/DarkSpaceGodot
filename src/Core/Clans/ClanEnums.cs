using System;

namespace DarkSpace.Core.Clans;

/// <summary>Роль участника клана; порядок соответствует старшинству (меньше — старше).</summary>
public enum ClanRole
{
    /// <summary>Лидер клана: полный набор прав, единственный, кто может менять роли и распускать клан.</summary>
    Leader = 0,

    /// <summary>Офицер: приглашения, заявки, казна, профиль, сходки и покупки улучшений.</summary>
    Officer = 1,

    /// <summary>Мастер: общий склад, цели/проекты и базы.</summary>
    Master = 2,

    /// <summary>Боец: взносы, участие в целях, чат.</summary>
    Fighter = 3,

    /// <summary>Послушник: начальная роль нового участника; взносы, участие в целях, чат.</summary>
    Novice = 4,
}

/// <summary>Тип объединения игроков в лоре Dark Space.</summary>
public enum ClanKind
{
    /// <summary>Орден — дисциплина, летопись и устав.</summary>
    Order = 0,

    /// <summary>Братство — взаимопомощь и общие рейсы.</summary>
    Brotherhood = 1,

    /// <summary>Синдикат — торговля, казна и тихие сделки.</summary>
    Syndicate = 2,

    /// <summary>«Приход» — прихожане Архитектора с десятиной и сходками.</summary>
    Parish = 3,
}

/// <summary>Политика вступления в клан.</summary>
public enum ClanJoinPolicy
{
    /// <summary>Свободное вступление: любой игрок вне клана может войти напрямую.</summary>
    Open = 0,

    /// <summary>По заявке: офицер или лидер рассматривает заявку.</summary>
    Application = 1,

    /// <summary>Только по приглашению (или по действующему коду приглашения).</summary>
    InviteOnly = 2,

    /// <summary>Закрытый клан: новые участники не принимаются ни по приглашению, ни по коду.</summary>
    Closed = 3,
}

/// <summary>Права роли в клане.</summary>
[Flags]
public enum ClanPermission
{
    /// <summary>Нет прав.</summary>
    None = 0,

    /// <summary>Приглашать игроков.</summary>
    Invite = 1 << 0,

    /// <summary>Рассматривать заявки на вступление.</summary>
    ManageApplications = 1 << 1,

    /// <summary>Исключать участников младше своей роли.</summary>
    KickLower = 1 << 2,

    /// <summary>Менять название, тип, описание и эмблему клана.</summary>
    EditProfile = 1 << 3,

    /// <summary>Менять политику вступления.</summary>
    ManageJoinPolicy = 1 << 4,

    /// <summary>Снимать кредиты и ресурсы с клановой казны.</summary>
    WithdrawTreasury = 1 << 5,

    /// <summary>Управлять общим складом: выдача, резервы, снятие резервов.</summary>
    ManageStorage = 1 << 6,

    /// <summary>Создавать и отменять общие цели/проекты.</summary>
    ManageGoals = 1 << 7,

    /// <summary>Покупать улучшения/перки клана.</summary>
    ManageUpgrades = 1 << 8,

    /// <summary>Регистрировать и снимать ссылки на общие базы.</summary>
    ManageBases = 1 << 9,

    /// <summary>Назначать и снимать роли (кроме лидера).</summary>
    SetRoles = 1 << 10,

    /// <summary>Передавать лидерство.</summary>
    TransferLeadership = 1 << 11,

    /// <summary>Распускать клан.</summary>
    Disband = 1 << 12,

    /// <summary>Объявлять войну и завершать её.</summary>
    ManageDiplomacy = 1 << 13,

    /// <summary>Объявлять, завершать и отменять сходки клана.</summary>
    ManageMeetings = 1 << 14,

    /// <summary>Делать взносы в казну и на общий склад.</summary>
    Deposit = 1 << 15,

    /// <summary>Участвовать в общих целях и проектах.</summary>
    Contribute = 1 << 16,

    /// <summary>Писать в клановый чат.</summary>
    Chat = 1 << 17,
}

/// <summary>Код причины отказа или успеха операции клана.</summary>
public enum ClanErrorCode
{
    /// <summary>Успех.</summary>
    None = 0,

    /// <summary>Некорректный параметр запроса.</summary>
    InvalidParameter = 1,

    /// <summary>Клан с указанным идентификатором не найден.</summary>
    UnknownClan = 2,

    /// <summary>Тег не проходит валидацию (2–5 символов, буквы/цифры).</summary>
    TagInvalid = 3,

    /// <summary>Тег уже занят другим кланом.</summary>
    TagTaken = 4,

    /// <summary>Некорректное название клана.</summary>
    NameInvalid = 5,

    /// <summary>Некорректная эмблема или цвета.</summary>
    EmblemInvalid = 6,

    /// <summary>Слишком длинный или некорректный девиз.</summary>
    MottoInvalid = 7,

    /// <summary>Слишком длинное или некорректное описание.</summary>
    DescriptionInvalid = 8,

    /// <summary>Некорректное имя игрока.</summary>
    PlayerNameInvalid = 9,

    /// <summary>Игрок уже состоит в клане.</summary>
    AlreadyInClan = 10,

    /// <summary>Игрок не состоит в указанном клане.</summary>
    NotMember = 11,

    /// <summary>У роли недостаточно прав для операции.</summary>
    PermissionDenied = 12,

    /// <summary>Достигнут лимит участников клана.</summary>
    ClanFull = 13,

    /// <summary>Целевой игрок не является участником клана.</summary>
    TargetNotMember = 14,

    /// <summary>Нельзя исключить лидера клана.</summary>
    CannotKickLeader = 15,

    /// <summary>Нельзя исключить самого себя.</summary>
    CannotKickSelf = 16,

    /// <summary>Цель операции старше или равна роли исполнителя.</summary>
    InsufficientRank = 17,

    /// <summary>Лидер не может выйти из клана без передачи лидерства или роспуска.</summary>
    CannotLeaveAsLeader = 18,

    /// <summary>Нельзя изменить роль лидера через назначение ролей.</summary>
    CannotChangeLeaderRole = 19,

    /// <summary>Нельзя назначить роль лидера через назначение ролей — используйте передачу лидерства.</summary>
    CannotAssignLeaderRole = 20,

    /// <summary>Неизвестная роль.</summary>
    RoleInvalid = 21,

    /// <summary>Приглашение не найдено.</summary>
    InviteNotFound = 22,

    /// <summary>Срок приглашения истёк.</summary>
    InviteExpired = 23,

    /// <summary>Приглашение этому игроку уже отправлено.</summary>
    InviteAlreadyExists = 24,

    /// <summary>Достигнут лимит ожидающих приглашений.</summary>
    InviteLimitReached = 25,

    /// <summary>Заявка не найдена.</summary>
    ApplicationNotFound = 26,

    /// <summary>Срок заявки истёк.</summary>
    ApplicationExpired = 27,

    /// <summary>Заявка от этого игрока уже рассматривается.</summary>
    ApplicationAlreadyExists = 28,

    /// <summary>Достигнут лимит ожидающих заявок.</summary>
    ApplicationLimitReached = 29,

    /// <summary>Слишком длинное сообщение заявки.</summary>
    ApplicationMessageTooLong = 30,

    /// <summary>Клан закрыт для вступления.</summary>
    JoinPolicyClosed = 31,

    /// <summary>Клан не принимает свободное вступление.</summary>
    JoinPolicyNotOpen = 32,

    /// <summary>Клан не принимает заявки (другая политика вступления).</summary>
    JoinPolicyNotApplication = 33,

    /// <summary>Неверный код приглашения.</summary>
    InvalidJoinCode = 34,

    /// <summary>Срок кода приглашения истёк.</summary>
    JoinCodeExpired = 35,

    /// <summary>Превышен лимит кредитов казны.</summary>
    TreasuryLimitExceeded = 36,

    /// <summary>В казне недостаточно кредитов.</summary>
    InsufficientTreasury = 37,

    /// <summary>На складе или в казне недостаточно ресурсов.</summary>
    InsufficientResources = 38,

    /// <summary>Превышен лимит хранения ресурса.</summary>
    TreasuryResourceLimitExceeded = 39,

    /// <summary>Некорректная сумма или количество.</summary>
    InvalidAmount = 40,

    /// <summary>Цель/проект не найдена.</summary>
    GoalNotFound = 41,

    /// <summary>Достигнут лимит активных целей.</summary>
    GoalLimitReached = 42,

    /// <summary>Цель уже завершена.</summary>
    GoalAlreadyCompleted = 43,

    /// <summary>Взнос превышает остаток до цели.</summary>
    GoalAmountExceedsRemaining = 44,

    /// <summary>Некорректные параметры цели.</summary>
    InvalidGoal = 45,

    /// <summary>Неизвестное улучшение.</summary>
    UnknownUpgrade = 46,

    /// <summary>Улучшение уже максимального уровня.</summary>
    UpgradeAlreadyMax = 47,

    /// <summary>На общем складе нет свободных слотов.</summary>
    StorageFull = 48,

    /// <summary>Превышен лимит веса общего склада.</summary>
    StorageWeightExceeded = 49,

    /// <summary>На общем складе недостаточно предметов.</summary>
    StorageNotEnough = 50,

    /// <summary>Часть предметов зарезервирована и недоступна для выдачи.</summary>
    StorageReserved = 51,

    /// <summary>Предмет уже хранится на складе с другим весом единицы.</summary>
    StorageStackMismatch = 52,

    /// <summary>Некорректный вес единицы предмета.</summary>
    StorageWeightInvalid = 53,

    /// <summary>База не найдена.</summary>
    BaseNotFound = 54,

    /// <summary>Контейнер базы уже зарегистрирован.</summary>
    BaseAlreadyRegistered = 55,

    /// <summary>База используется активными резервами.</summary>
    BaseInUse = 56,

    /// <summary>Достигнут лимит баз клана.</summary>
    BaseLimitReached = 57,

    /// <summary>Некорректные параметры базы.</summary>
    BaseInvalid = 58,

    /// <summary>Резерв не найден.</summary>
    ReserveNotFound = 59,

    /// <summary>Достигнут лимит резервов склада.</summary>
    ReserveLimitReached = 60,

    /// <summary>Пустое сообщение чата.</summary>
    ChatEmpty = 61,

    /// <summary>Слишком длинное сообщение чата.</summary>
    ChatTooLong = 62,

    /// <summary>Сходка не найдена.</summary>
    MeetingNotFound = 63,

    /// <summary>Достигнут лимит активных сходок.</summary>
    MeetingLimitReached = 64,

    /// <summary>Сходка уже завершена, отменена или истекла.</summary>
    MeetingNotActive = 65,

    /// <summary>Некорректные параметры сходки.</summary>
    MeetingInvalid = 66,

    /// <summary>Война не найдена.</summary>
    WarNotFound = 67,

    /// <summary>Между кланами уже идёт активная война.</summary>
    WarAlreadyActive = 68,

    /// <summary>Клан не может объявить войну самому себе.</summary>
    WarSelf = 69,

    /// <summary>Война уже завершена или отменена.</summary>
    WarNotActive = 70,

    /// <summary>Игрок не участвует в этой войне.</summary>
    WarNotParticipant = 71,

    /// <summary>Некорректные параметры войны.</summary>
    WarInvalid = 72,
}

/// <summary>Тип записи в журнале казны.</summary>
public enum ClanTransactionKind
{
    /// <summary>Взнос кредитов.</summary>
    DepositCredits = 0,

    /// <summary>Снятие кредитов.</summary>
    WithdrawCredits = 1,

    /// <summary>Расход кредитов.</summary>
    Expense = 2,

    /// <summary>Взнос ресурсов.</summary>
    DepositResource = 3,

    /// <summary>Снятие ресурсов.</summary>
    WithdrawResource = 4,

    /// <summary>Взнос в общую цель из казны/склада.</summary>
    GoalContribution = 5,

    /// <summary>Системная награда за завершённую цель.</summary>
    GoalReward = 6,

    /// <summary>Покупка улучшения клана.</summary>
    UpgradePurchase = 7,

    /// <summary>Награда за завершённую сходку.</summary>
    MeetingReward = 8,

    /// <summary>Награда за победу в войне.</summary>
    WarReward = 9,

    /// <summary>Корректировка/иная операция.</summary>
    Adjustment = 10,
}

/// <summary>Вид общей цели/проекта клана.</summary>
public enum ClanGoalKind
{
    /// <summary>Накопить кредиты из клановой казны.</summary>
    Credits = 0,

    /// <summary>Накопить ресурс (itemId) с общего склада.</summary>
    Resource = 1,

    /// <summary>Накопить очки открытий/исследований участников.</summary>
    Discovery = 2,
}

/// <summary>Вид эффекта улучшения клана.</summary>
public enum ClanUpgradeEffectKind
{
    /// <summary>Дополнительные слоты участников.</summary>
    MemberSlots = 0,

    /// <summary>Дополнительные слоты общего склада.</summary>
    StorageSlots = 1,

    /// <summary>Дополнительный лимит веса общего склада, кг.</summary>
    StorageWeightKg = 2,

    /// <summary>Скидка участникам клана на рынке, процент.</summary>
    MarketDiscountPercent = 3,

    /// <summary>Бонус к начисляемым очкам клана, процент.</summary>
    ClanPointsPercent = 4,
}

/// <summary>Тип ссылки на общую базу/контейнер клана.</summary>
public enum ClanBaseKind
{
    /// <summary>Орбитальная или доковая станция.</summary>
    Station = 0,

    /// <summary>Аутпост/форпост.</summary>
    Outpost = 1,

    /// <summary>Корабль/мобильная база.</summary>
    Ship = 2,

    /// <summary>Планетная база.</summary>
    Planet = 3,
}

/// <summary>Статус клановой сходки.</summary>
public enum ClanMeetingStatus
{
    /// <summary>Объявлена, ожидает начала.</summary>
    Scheduled = 0,

    /// <summary>Идёт в текущий игровой момент.</summary>
    Active = 1,

    /// <summary>Завершена с записью счёта и награды.</summary>
    Completed = 2,

    /// <summary>Отменена организатором.</summary>
    Cancelled = 3,

    /// <summary>Истекла по тикам без завершения.</summary>
    Expired = 4,
}

/// <summary>Статус клановой войны.</summary>
public enum ClanWarStatus
{
    /// <summary>Идёт активная война.</summary>
    Active = 0,

    /// <summary>Завершена с подсчётом победителя и наград.</summary>
    Finished = 1,

    /// <summary>Отменена (например, роспуском одного из кланов).</summary>
    Cancelled = 2,
}
