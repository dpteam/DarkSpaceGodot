namespace DarkSpace.Core.Interaction;

/// <summary>Намерение игрока в разговоре с NPC.</summary>
public enum NpcChatIntent
{
    /// <summary>Намерение не распознано.</summary>
    Unknown = 0,

    /// <summary>Приветствие.</summary>
    Greeting = 1,

    /// <summary>Вопрос.</summary>
    Question = 2,

    /// <summary>Просьба о помощи.</summary>
    Help = 3,

    /// <summary>Торговля: покупка, продажа, цена, скидка.</summary>
    Trade = 4,

    /// <summary>Угроза.</summary>
    Threat = 5,

    /// <summary>Оскорбление.</summary>
    Insult = 6,

    /// <summary>Шутка.</summary>
    Joke = 7,

    /// <summary>Флирт.</summary>
    Flirt = 8,

    /// <summary>Комплимент.</summary>
    Compliment = 9,

    /// <summary>Извинение.</summary>
    Apology = 10,

    /// <summary>Знакомство/представление.</summary>
    Introduce = 11,

    /// <summary>Вопрос о дороге или месте.</summary>
    AskDirections = 12,

    /// <summary>Запрос новостей.</summary>
    News = 13,

    /// <summary>Запрос слухов.</summary>
    Rumors = 14,

    /// <summary>Предложение сделки, контракта или миссии.</summary>
    Offer = 15,

    /// <summary>Отказ.</summary>
    Refusal = 16,

    /// <summary>Команда: стой, иди, следуй, атакуй.</summary>
    Command = 17,
}

/// <summary>Язык введённого текста.</summary>
public enum ChatLanguage
{
    /// <summary>Язык не определён.</summary>
    Unknown = 0,

    /// <summary>Русский.</summary>
    Russian = 1,

    /// <summary>Английский.</summary>
    English = 2,

    /// <summary>Смешанный русско-английский текст.</summary>
    Mixed = 3,
}

/// <summary>Ступень веры игрока (локальная копия шкалы религии, без зависимости от модуля веры).</summary>
public enum InteractionFaithStance
{
    /// <summary>Фанатик.</summary>
    Zealot = 0,

    /// <summary>Набожный.</summary>
    Devout = 1,

    /// <summary>Соблюдающий.</summary>
    Observant = 2,

    /// <summary>Прохладный.</summary>
    Lukewarm = 3,

    /// <summary>Сомневающийся.</summary>
    Doubting = 4,

    /// <summary>Еретик.</summary>
    Heretical = 5,
}

/// <summary>Стиль голоса игрока, влияющий на реакцию NPC.</summary>
public enum VoiceStyle
{
    /// <summary>Спокойная речь.</summary>
    Calm = 0,

    /// <summary>Шёпот.</summary>
    Whisper = 1,

    /// <summary>Крик.</summary>
    Shout = 2,

    /// <summary>Смех.</summary>
    Laugh = 3,

    /// <summary>Рычание или агрессивный низкий тон.</summary>
    Growl = 4,
}

/// <summary>Культурная рамка интерпретации жестов.</summary>
public enum GestureCulture
{
    /// <summary>Фронтир: свободные колонисты и торговцы.</summary>
    Frontier = 0,

    /// <summary>Воинская культура: честь, сила, вызов.</summary>
    Martial = 1,

    /// <summary>Религиозная культура: обряд, святыни, смирение.</summary>
    Devout = 2,

    /// <summary>Торговая культура: сделка и выгода.</summary>
    Mercantile = 3,

    /// <summary>Кочевая культура: дорога, обычай, гость.</summary>
    Nomadic = 4,
}

/// <summary>Жест игрока.</summary>
public enum NpcGestureKind
{
    /// <summary>Махнуть рукой.</summary>
    Wave = 0,

    /// <summary>Указать направление.</summary>
    Point = 1,

    /// <summary>Поклониться.</summary>
    Bow = 2,

    /// <summary>Показать большой палец вверх.</summary>
    ThumbsUp = 3,

    /// <summary>Погрозить кулаком.</summary>
    Threaten = 4,

    /// <summary>Танец.</summary>
    Dance = 5,

    /// <summary>Крестное знамение.</summary>
    Cross = 6,

    /// <summary>Пожать плечами.</summary>
    Shrug = 7,

    /// <summary>Сесть.</summary>
    Sit = 8,

    /// <summary>Лечь.</summary>
    LieDown = 9,

    /// <summary>Отдать честь.</summary>
    Salute = 10,

    /// <summary>Протянуть или отдать предмет.</summary>
    GiveItem = 11,
}

/// <summary>Смысл жеста после культурной интерпретации.</summary>
public enum GestureMeaning
{
    /// <summary>Смысл не определён.</summary>
    None = 0,

    /// <summary>Приветствие.</summary>
    Greeting = 1,

    /// <summary>Уважение.</summary>
    Respect = 2,

    /// <summary>Дружелюбие.</summary>
    Friendly = 3,

    /// <summary>Оскорбление.</summary>
    Insult = 4,

    /// <summary>Угроза.</summary>
    Threat = 5,

    /// <summary>Священный или ритуальный жест.</summary>
    Sacred = 6,

    /// <summary>Насмешка.</summary>
    Mockery = 7,

    /// <summary>Нейтральный жест.</summary>
    Neutral = 8,

    /// <summary>Предложение обмена или подарок.</summary>
    Offer = 9,

    /// <summary>Неуважение.</summary>
    Disrespect = 10,

    /// <summary>Покорность или признание старшинства.</summary>
    Submission = 11,

    /// <summary>Указание направления.</summary>
    Direction = 12,
}

/// <summary>Источник жеста игрока.</summary>
public enum GestureSource
{
    /// <summary>Колесо эмоций.</summary>
    EmotionWheel = 0,

    /// <summary>Геймпад.</summary>
    Gamepad = 1,

    /// <summary>Тач-управление.</summary>
    Touch = 2,

    /// <summary>Распознавание мимики камерой.</summary>
    Camera = 3,

    /// <summary>Текстовая команда чата.</summary>
    Chat = 4,
}

/// <summary>Ситуация, в которой показан жест.</summary>
public enum GestureSituation
{
    /// <summary>Обычный разговор.</summary>
    Casual = 0,

    /// <summary>Торговая сделка.</summary>
    Trade = 1,

    /// <summary>Бой или прямая угроза.</summary>
    Combat = 2,

    /// <summary>Храм или святыня.</summary>
    Temple = 3,

    /// <summary>Похороны или поминовение.</summary>
    Funeral = 4,

    /// <summary>Официальная церемония.</summary>
    Formal = 5,
}

/// <summary>Источник взаимодействия для журнала состояния.</summary>
public enum NpcInteractionSource
{
    /// <summary>Текстовый чат.</summary>
    Chat = 0,

    /// <summary>Голос и интонация.</summary>
    Voice = 1,

    /// <summary>Жест.</summary>
    Gesture = 2,
}

/// <summary>Отладочная или читерская команда одиночного чата.</summary>
public enum InteractionCommandKind
{
    /// <summary>Команда не распознана.</summary>
    Unknown = 0,

    /// <summary><c>/help</c> — справка.</summary>
    Help = 1,

    /// <summary><c>/give</c> — выдать предмет или кредиты.</summary>
    Give = 2,

    /// <summary><c>/spawn</c> — заспавнить объект или NPC.</summary>
    Spawn = 3,

    /// <summary><c>/sandbox</c> — включить или выключить песочницу.</summary>
    Sandbox = 4,

    /// <summary><c>/mission</c> — выбрать миссию.</summary>
    Mission = 5,

    /// <summary><c>/tp</c> — телепорт.</summary>
    Teleport = 6,

    /// <summary><c>/weather</c> — сменить погоду.</summary>
    Weather = 7,

    /// <summary><c>/time</c> — изменить игровое время.</summary>
    Time = 8,

    /// <summary><c>/seed</c> — показать мировой сид.</summary>
    Seed = 9,

    /// <summary><c>/achievement</c> — выдать достижение.</summary>
    Achievement = 10,

    /// <summary><c>/clear</c> — очистить чат.</summary>
    Clear = 11,
}

/// <summary>Минимальный уровень доступа к команде.</summary>
public enum InteractionAccessLevel
{
    /// <summary>Обычный игрок.</summary>
    Player = 0,

    /// <summary>Хост комнаты.</summary>
    Host = 1,

    /// <summary>Администратор.</summary>
    Admin = 2,

    /// <summary>Разработчик.</summary>
    Developer = 3,
}

/// <summary>Роли актора в виде флагов (совместимы с <c>PlayerRole</c> песочницы).</summary>
[System.Flags]
public enum InteractionActorFlag
{
    /// <summary>Ролей нет.</summary>
    None = 0,

    /// <summary>Игрок.</summary>
    Player = 1 << 0,

    /// <summary>Хост.</summary>
    Host = 1 << 1,

    /// <summary>Администратор.</summary>
    Admin = 1 << 2,

    /// <summary>Разработчик.</summary>
    Developer = 1 << 3,
}

/// <summary>Статус выполнения команды.</summary>
public enum InteractionCommandStatus
{
    /// <summary>Команда отклонена.</summary>
    Denied = 0,

    /// <summary>Требуется подтверждение.</summary>
    ConfirmationRequired = 1,

    /// <summary>Команда разрешена (без выполнения в этой фазе).</summary>
    Allowed = 2,
}

/// <summary>Причина отказа команды.</summary>
public enum InteractionDenialReason
{
    /// <summary>Отказа нет.</summary>
    None = 0,

    /// <summary>Строка не является командой.</summary>
    NotACommand = 1,

    /// <summary>Неизвестная команда.</summary>
    UnknownCommand = 2,

    /// <summary>Неверные или недостающие аргументы.</summary>
    InvalidArguments = 3,

    /// <summary>Недостаточно прав роли.</summary>
    NotEnoughRights = 4,

    /// <summary>Песочница выключена.</summary>
    SandboxDisabled = 5,

    /// <summary>Функция песочницы не включена.</summary>
    FeatureNotAllowed = 6,

    /// <summary>Требуется подтверждение.</summary>
    ConfirmationRequired = 7,

    /// <summary>Превышен лимит.</summary>
    LimitExceeded = 8,

    /// <summary>Некорректная цель.</summary>
    InvalidTarget = 9,

    /// <summary>Операция изолирует прогресс/ачивки.</summary>
    ProgressIsolation = 10,
}