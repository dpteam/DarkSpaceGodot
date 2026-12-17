namespace DarkSpace.Core.Sandbox;

/// <summary>Режим песочницы: выключена или включена для текущей сессии/сейва.</summary>
public enum SandboxMode
{
    /// <summary>Обычная игра: читерские функции и бесплатные операции запрещены.</summary>
    Off = 0,

    /// <summary>Песочница: разрешены функции, включённые в <see cref="SandboxRules"/>.</summary>
    On = 1,
}

/// <summary>
/// Роль игрока для админских/читерских функций. Порядок значений задаёт старшинство:
/// <see cref="Player"/> младше <see cref="Host"/>, <see cref="Host"/> младше <see cref="Admin"/>,
/// <see cref="Admin"/> младше <see cref="Developer"/>.
/// </summary>
public enum PlayerRole
{
    /// <summary>Обычный игрок: в сети не может включать песочницу и пользоваться читами.</summary>
    Player = 0,

    /// <summary>Хост комнаты: владелец серверной сессии, может включать песочницу по политике сервера.</summary>
    Host = 1,

    /// <summary>Администратор: включает песочницу по токену или белому списку.</summary>
    Admin = 2,

    /// <summary>Разработчик: полный доступ для отладки и QA.</summary>
    Developer = 3,
}

/// <summary>
/// Подфлаги песочницы. Каждый флаг включает одну группу читерских возможностей;
/// пресет <see cref="SandboxRules.Everything"/> включает все флаги сразу.
/// </summary>
[Flags]
public enum SandboxFeature
{
    /// <summary>Ничего не разрешено.</summary>
    None = 0,

    /// <summary>Бесплатные покупки в верфи, рынке, технологиях и ремонте (цена 0).</summary>
    FreePurchases = 1 << 0,

    /// <summary>Крафт без ресурсов и ингредиентов.</summary>
    FreeCrafting = 1 << 1,

    /// <summary>Все рецепты открыты с начала сессии.</summary>
    AllRecipes = 1 << 2,

    /// <summary>Все чертежи и схемы открыты с начала сессии.</summary>
    AllBlueprints = 1 << 3,

    /// <summary>Любые корабли, модули и улучшения доступны без условий и прогресса.</summary>
    AllShipsAndModules = 1 << 4,

    /// <summary>Любая сюжетная миссия или контракт доступны для выбора.</summary>
    AnyMission = 1 << 5,

    /// <summary>Спавн предметов в инвентарь/контейнер.</summary>
    SpawnItems = 1 << 6,

    /// <summary>Спавн кораблей в мире или гараже.</summary>
    SpawnShips = 1 << 7,

    /// <summary>Спавн NPC и экипажа.</summary>
    SpawnNpc = 1 << 8,

    /// <summary>Телепорт между системами, станциями и планетами.</summary>
    Teleport = 1 << 9,

    /// <summary>Свободные кредиты (в пределах лимита на одну выдачу).</summary>
    FreeCredits = 1 << 10,

    /// <summary>Свободный Архикоин (в пределах лимита на одну выдачу).</summary>
    FreeArchiCoin = 1 << 11,

    /// <summary>Отключение опасностей среды при посадке/вылазке.</summary>
    DisableHazards = 1 << 12,

    /// <summary>Отключение розыска и погонь.</summary>
    DisableWanted = 1 << 13,

    /// <summary>Отключение голода и жажды.</summary>
    DisableHunger = 1 << 14,

    /// <summary>Ускорение времени в пределах <see cref="SandboxRules.MaxTimeScale"/>.</summary>
    TimeAcceleration = 1 << 15,

    /// <summary>Отладочные оверлеи и служебные подсказки.</summary>
    DebugOverlays = 1 << 16,

    /// <summary>Все подфлаги песочницы.</summary>
    All = FreePurchases
        | FreeCrafting
        | AllRecipes
        | AllBlueprints
        | AllShipsAndModules
        | AnyMission
        | SpawnItems
        | SpawnShips
        | SpawnNpc
        | Teleport
        | FreeCredits
        | FreeArchiCoin
        | DisableHazards
        | DisableWanted
        | DisableHunger
        | TimeAcceleration
        | DebugOverlays,
}

/// <summary>Категория цены, к которой применяется бесплатная покупка.</summary>
public enum SandboxPriceKind
{
    /// <summary>Товар на рынке станции.</summary>
    Commodity = 0,

    /// <summary>Корабль в верфи.</summary>
    Ship = 1,

    /// <summary>Модуль корабля или скафандра.</summary>
    Module = 2,

    /// <summary>Улучшение корабля или станции.</summary>
    Upgrade = 3,

    /// <summary>Технология в дереве исследований.</summary>
    Technology = 4,

    /// <summary>Ремонт корабля или модуля.</summary>
    Repair = 5,

    /// <summary>Прочая услуга станции.</summary>
    Service = 6,
}

/// <summary>Что именно выдаёт отладочный запрос <see cref="SandboxGrant"/>.</summary>
public enum SandboxGrantKind
{
    /// <summary>Предмет в инвентарь.</summary>
    Item = 0,

    /// <summary>Корабль в гараж или мир.</summary>
    Ship = 1,

    /// <summary>Модуль корабля/скафандра.</summary>
    Module = 2,

    /// <summary>Улучшение.</summary>
    Upgrade = 3,

    /// <summary>Кредиты.</summary>
    Credits = 4,

    /// <summary>Архикоин.</summary>
    ArchiCoin = 5,
}

/// <summary>Что именно спавнит отладочный запрос <see cref="SandboxSpawn"/>.</summary>
public enum SandboxSpawnKind
{
    /// <summary>Предмет.</summary>
    Item = 0,

    /// <summary>Корабль.</summary>
    Ship = 1,

    /// <summary>NPC или член экипажа.</summary>
    Npc = 2,
}

/// <summary>Куда именно телепортирует отладочный запрос <see cref="SandboxTeleport"/>.</summary>
public enum SandboxTeleportKind
{
    /// <summary>В звёздную систему (смена системы).</summary>
    System = 0,

    /// <summary>На станцию в целевой системе.</summary>
    Station = 1,

    /// <summary>На планету в целевой системе.</summary>
    Planet = 2,
}

/// <summary>Что именно открывает отладочный запрос <see cref="SandboxUnlock"/>.</summary>
public enum SandboxUnlockKind
{
    /// <summary>Один рецепт по идентификатору.</summary>
    Recipe = 0,

    /// <summary>Один чертёж по идентификатору.</summary>
    Blueprint = 1,

    /// <summary>Все рецепты сразу.</summary>
    AllRecipes = 2,

    /// <summary>Все чертежи сразу.</summary>
    AllBlueprints = 3,

    /// <summary>Весь контент: рецепты, чертежи, корабли и модули.</summary>
    AllContent = 4,
}

/// <summary>Вид комнаты: обычная или отдельная песочная.</summary>
public enum SandboxRoomKind
{
    /// <summary>Обычная комната без песочницы.</summary>
    Normal = 0,

    /// <summary>Отдельная песочная комната.</summary>
    Sandbox = 1,
}

/// <summary>Какие прогресс-системы учитываются или игнорируются в песочнице.</summary>
public enum SandboxProgressKind
{
    /// <summary>Достижения.</summary>
    Achievements = 0,

    /// <summary>Рейтинги и рекорды.</summary>
    Ratings = 1,

    /// <summary>События мира и A-Life.</summary>
    Events = 2,

    /// <summary>Награды и печати.</summary>
    Rewards = 3,

    /// <summary>Недельные сходки.</summary>
    WeeklyGatherings = 4,

    /// <summary>Доски почёта и таблицы лидеров.</summary>
    Leaderboards = 5,

    /// <summary>Сюжетные вехи.</summary>
    StoryMilestones = 6,
}

/// <summary>Почему операция песочницы запрещена или отклонена.</summary>
public enum SandboxDenialReason
{
    /// <summary>Отказа нет: операция разрешена.</summary>
    None = 0,

    /// <summary>Песочница выключена.</summary>
    SandboxDisabled = 1,

    /// <summary>Песочница уже включена.</summary>
    SandboxAlreadyActive = 2,

    /// <summary>Песочница ещё не включена.</summary>
    SandboxNotActive = 3,

    /// <summary>Роль игрока не имеет нужного права.</summary>
    RoleNotAllowed = 4,

    /// <summary>Политика сервера запрещает песочницу.</summary>
    ServerPolicyDisabled = 5,

    /// <summary>Политика сервера не разрешает отдельные песочные комнаты.</summary>
    ServerPolicyNoSandboxRooms = 6,

    /// <summary>Клиент не может включить песочницу самовольно.</summary>
    ClientSelfEnableForbidden = 7,

    /// <summary>Нужен токен администратора.</summary>
    TokenRequired = 8,

    /// <summary>Токен администратора неверен.</summary>
    TokenInvalid = 9,

    /// <summary>Игрок не входит в белый список администраторов.</summary>
    NotAllowlisted = 10,

    /// <summary>Нужна причина операции.</summary>
    ReasonRequired = 11,

    /// <summary>Функция не включена в правила песочницы.</summary>
    FeatureNotAllowed = 12,

    /// <summary>Запрос превышает лимит песочницы.</summary>
    LimitExceeded = 13,

    /// <summary>Запрос структурно некорректен.</summary>
    InvalidRequest = 14,

    /// <summary>Не указан или неверен целевой объект.</summary>
    InvalidTarget = 15,

    /// <summary>Сумма/количество некорректны.</summary>
    InvalidAmount = 16,

    /// <summary>Количество некорректно.</summary>
    InvalidCount = 17,

    /// <summary>Индекс галактики/системы/планеты вне диапазона.</summary>
    InvalidIndex = 18,

    /// <summary>Песочный прогресс нельзя смешивать с обычным.</summary>
    ProgressIsolationViolation = 19,

    /// <summary>Сейв относится к другому пространству имён.</summary>
    SaveSpaceMismatch = 20,

    /// <summary>У сейва отсутствует метка песочницы.</summary>
    SaveFlagMissing = 21,

    /// <summary>Мировой сид сейва не совпадает с текущим.</summary>
    WorldSeedMismatch = 22,

    /// <summary>Сессия песочницы не совпадает с запрошенной.</summary>
    SessionMismatch = 23,

    /// <summary>Обычный сейв нельзя загрузить в песочнице.</summary>
    NormalSaveInSandbox = 24,

    /// <summary>Песочный сейв нельзя загрузить в обычной игре.</summary>
    SandboxSaveInNormal = 25,

    /// <summary>Достигнут серверный лимит песочных комнат/сессий.</summary>
    ServerLimitReached = 26,

    /// <summary>Неизвестная операция.</summary>
    UnknownOperation = 27,
}

/// <summary>Операция песочницы для журнала аудита и прав.</summary>
public enum SandboxOperationKind
{
    /// <summary>Неизвестная/повреждённая операция.</summary>
    UnknownOperation = 0,

    /// <summary>Включение песочницы.</summary>
    Enable = 1,

    /// <summary>Выключение песочницы.</summary>
    Disable = 2,

    /// <summary>Изменение набора правил/флагов.</summary>
    SetFeature = 3,

    /// <summary>Выдача предмета.</summary>
    GrantItem = 4,

    /// <summary>Выдача корабля.</summary>
    GrantShip = 5,

    /// <summary>Выдача модуля.</summary>
    GrantModule = 6,

    /// <summary>Выдача улучшения.</summary>
    GrantUpgrade = 7,

    /// <summary>Выдача кредитов.</summary>
    GrantCredits = 8,

    /// <summary>Выдача Архикоина.</summary>
    GrantArchiCoin = 9,

    /// <summary>Спавн предмета.</summary>
    SpawnItem = 10,

    /// <summary>Спавн корабля.</summary>
    SpawnShip = 11,

    /// <summary>Спавн NPC.</summary>
    SpawnNpc = 12,

    /// <summary>Открытие рецепта.</summary>
    UnlockRecipe = 13,

    /// <summary>Открытие чертежа.</summary>
    UnlockBlueprint = 14,

    /// <summary>Выбор сюжетной миссии/контракта.</summary>
    SelectMission = 15,

    /// <summary>Телепорт.</summary>
    Teleport = 16,

    /// <summary>Смена звёздной системы.</summary>
    ChangeSystem = 17,

    /// <summary>Настройка серверной политики.</summary>
    ConfigurePolicy = 18,

    /// <summary>Запись/выгрузка журнала аудита.</summary>
    AuditWrite = 19,

    /// <summary>Сброс состояния песочницы.</summary>
    Reset = 20,
}