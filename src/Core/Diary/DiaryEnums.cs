namespace DarkSpace.Core.Diary;

/// <summary>Происхождение записи дневника.</summary>
public enum DiaryEntryKind
{
    /// <summary>Запись, которую игрок написал сам.</summary>
    Manual = 0,

    /// <summary>Запись, созданная автоматически из события мира.</summary>
    Auto = 1,
}

/// <summary>Важность записи (крупная шкала; точная оценка хранится отдельно в 0…100).</summary>
public enum DiaryImportance
{
    /// <summary>Мелочь: бытовая заметка, рутинная торговля.</summary>
    Trivial = 0,

    /// <summary>Небольшое событие: знакомство, находка, забавный случай.</summary>
    Minor = 1,

    /// <summary>Заметное событие: контракт, рекорд, опасность.</summary>
    Notable = 2,

    /// <summary>Крупное событие: гибель экипажа, война, артефакт.</summary>
    Major = 3,

    /// <summary>Историческое событие: секретная система, союз с Архитектором, конец смены.</summary>
    Historic = 4,
}

/// <summary>Тон («голос») дневника.</summary>
public enum DiaryTone
{
    /// <summary>Сухой бортовой журнал: факты, невозмутимость, редкая издевка.</summary>
    DryLog = 0,

    /// <summary>Дневник уставшего пилота: самоирония и усталость.</summary>
    TiredPilot = 1,

    /// <summary>Жёлтая газета: сенсации, восклицания, преувеличения.</summary>
    Tabloid = 2,

    /// <summary>Пропаганда: канцелярит, гордость, дисциплина и Архитектор.</summary>
    Propaganda = 3,

    /// <summary>Дневник от Архитектора: снисходительное величие, наблюдение свысока.</summary>
    Architect = 4,

    /// <summary>Пиратский базар: дерзость и грубоватый юмор без оскорблений.</summary>
    Pirate = 5,
}

/// <summary>«Болтливость» дневника: насколько охотно он фиксирует события.</summary>
public enum DiaryVerbosity
{
    /// <summary>Молчаливый: только действительно крупное и необычное.</summary>
    Quiet = 0,

    /// <summary>Обычный: баланс между летописью и шумом.</summary>
    Normal = 1,

    /// <summary>Болтливый: пишет почти всё заметное, включая мелочи.</summary>
    Gossipy = 2,
}

/// <summary>Настроение записи (краткосрочная эмоциональная окраска).</summary>
public enum DiaryMood
{
    /// <summary>Нейтральное.</summary>
    Neutral = 0,

    /// <summary>Веселье.</summary>
    Amused = 1,

    /// <summary>Напряжение.</summary>
    Tense = 2,

    /// <summary>Мрачное.</summary>
    Grim = 3,

    /// <summary>Благоговение.</summary>
    Awe = 4,

    /// <summary>Благодарность.</summary>
    Grateful = 5,

    /// <summary>Гордость.</summary>
    Proud = 6,

    /// <summary>Неловкость.</summary>
    Embarrassed = 7,
}

/// <summary>Тип события мира, которое дневник умеет превращать в запись.</summary>
public enum DiaryEventKind
{
    /// <summary>Новое знакомство или встреча.</summary>
    Meeting = 0,

    /// <summary>Гибель союзника.</summary>
    AllyDeath = 1,

    /// <summary>Гибель питомца или спутника.</summary>
    PetDeath = 2,

    /// <summary>Гибель члена экипажа.</summary>
    CrewDeath = 3,

    /// <summary>Редкая находка.</summary>
    RareFind = 4,

    /// <summary>Найден артефакт.</summary>
    Artifact = 5,

    /// <summary>Опасная ситуация.</summary>
    Danger = 6,

    /// <summary>Чудесное спасение.</summary>
    Rescue = 7,

    /// <summary>Заключён контракт.</summary>
    ContractSigned = 8,

    /// <summary>Провален контракт.</summary>
    ContractFailed = 9,

    /// <summary>Объявлена война.</summary>
    WarDeclared = 10,

    /// <summary>Заключён мир.</summary>
    PeaceSigned = 11,

    /// <summary>Заключён союз.</summary>
    Alliance = 12,

    /// <summary>Предательство.</summary>
    Betrayal = 13,

    /// <summary>Достижение или значок.</summary>
    Achievement = 14,

    /// <summary>Посещение секретной системы.</summary>
    SecretSystem = 15,

    /// <summary>Забавный случай.</summary>
    FunnyIncident = 16,

    /// <summary>Покупка корабля.</summary>
    ShipPurchase = 17,

    /// <summary>Потеря корабля.</summary>
    ShipLoss = 18,

    /// <summary>Личный рекорд.</summary>
    PersonalRecord = 19,

    /// <summary>Кооперативное событие.</summary>
    CoopEvent = 20,

    /// <summary>Крупная торговая сделка.</summary>
    Trade = 21,

    /// <summary>Открытие или исследование.</summary>
    Discovery = 22,

    /// <summary>Аномалия или странность космоса.</summary>
    Anomaly = 23,
}

/// <summary>Итог события мира.</summary>
public enum DiaryEventOutcome
{
    /// <summary>Нейтральный исход.</summary>
    Neutral = 0,

    /// <summary>Хороший исход.</summary>
    Good = 1,

    /// <summary>Плохой исход.</summary>
    Bad = 2,
}

/// <summary>Источник события мира (для фильтров и интеграции).</summary>
public enum DiaryEventSource
{
    /// <summary>Общий мир или A-Life.</summary>
    World = 0,

    /// <summary>Космическое событие.</summary>
    CosmicEvent = 1,

    /// <summary>NPC и знакомства.</summary>
    Npc = 2,

    /// <summary>Достижения и награды.</summary>
    Rewards = 3,

    /// <summary>Питомцы и спутники.</summary>
    Companion = 4,

    /// <summary>Контракты и миссии.</summary>
    Contract = 5,

    /// <summary>Торговля и экономика.</summary>
    Trade = 6,

    /// <summary>Кооперативная игра.</summary>
    Coop = 7,

    /// <summary>Бой и опасность.</summary>
    Combat = 8,

    /// <summary>Исследование и находки.</summary>
    Exploration = 9,

    /// <summary>Системные события игры.</summary>
    System = 10,

    /// <summary>Ручная запись игрока.</summary>
    Manual = 11,
}

/// <summary>Итог попытки автозаписи.</summary>
public enum DiaryWriteStatus
{
    /// <summary>Запись создана.</summary>
    Written = 0,

    /// <summary>Дневник отключён в настройках.</summary>
    Disabled = 1,

    /// <summary>Событие уже записано (дедуп по отпечатку).</summary>
    Duplicate = 2,

    /// <summary>Для этого типа события ещё не истёк кулдаун.</summary>
    Cooldown = 3,

    /// <summary>Превышен лимит записей за час.</summary>
    RateLimited = 4,

    /// <summary>Событие признано скучным и отсечено.</summary>
    NotInteresting = 5,

    /// <summary>Событие некорректно.</summary>
    Invalid = 6,
}

/// <summary>Статус загрузки дневника из JSON.</summary>
public enum DiaryLoadStatus
{
    /// <summary>Загружено без исправлений.</summary>
    Ok = 0,

    /// <summary>Загружено с клампами и отброшенными записями.</summary>
    Repaired = 1,

    /// <summary>Данных не было — создан пустой дневник.</summary>
    Empty = 2,

    /// <summary>JSON повреждён.</summary>
    Corrupt = 3,
}

/// <summary>Порядок сортировки выборки записей.</summary>
public enum DiarySortOrder
{
    /// <summary>Сначала новые.</summary>
    NewestFirst = 0,

    /// <summary>Сначала старые.</summary>
    OldestFirst = 1,

    /// <summary>Сначала важные; при равенстве — новые.</summary>
    ImportanceFirst = 2,

    /// <summary>По заголовку (порядковое сравнение без учёта культуры).</summary>
    TitleFirst = 3,
}