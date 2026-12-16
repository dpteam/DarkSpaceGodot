namespace DarkSpace.Core.Npc;

/// <summary>Черта характера NPC (шкала 0…100).</summary>
public enum NpcTrait
{
    /// <summary>Агрессивность: склонность к конфликту и силе.</summary>
    Aggression = 0,

    /// <summary>Любопытство: интерес к новому, чужим и странному.</summary>
    Curiosity = 1,

    /// <summary>Жадность: тяга к выгоде, торгу и накоплению.</summary>
    Greed = 2,

    /// <summary>Религиозность: вера в Великого Архитектора и обряды.</summary>
    Piety = 3,

    /// <summary>Дисциплина: порядок, правила, субординация.</summary>
    Discipline = 4,

    /// <summary>Юмор: склонность шутить и воспринимать абсурд.</summary>
    Humor = 5,

    /// <summary>Лояльность: верность фракции, клану и своим.</summary>
    Loyalty = 6,

    /// <summary>Осторожность: склонность избегать риска.</summary>
    Caution = 7,

    /// <summary>Ксенофобия: недоверие к чужим расам и фракциям.</summary>
    Xenophobia = 8,

    /// <summary>Амбиции: желание расти в статусе и влиять на других.</summary>
    Ambition = 9,
}

/// <summary>Настроение NPC (краткосрочное состояние, влияет на реплики).</summary>
public enum NpcMood
{
    /// <summary>Спокойствие.</summary>
    Calm = 0,

    /// <summary>Веселье.</summary>
    Cheerful = 1,

    /// <summary>Настороженность.</summary>
    Wary = 2,

    /// <summary>Злость.</summary>
    Angry = 3,

    /// <summary>Страх.</summary>
    Afraid = 4,

    /// <summary>Скорбь.</summary>
    Grieving = 5,

    /// <summary>Благоговение.</summary>
    Awed = 6,

    /// <summary>Подозрение.</summary>
    Suspicious = 7,

    /// <summary>Усталость.</summary>
    Tired = 8,

    /// <summary>Надежда.</summary>
    Hopeful = 9,
}

/// <summary>Архетип NPC: профессия и социальная роль.</summary>
public enum NpcArchetype
{
    /// <summary>Грузчик/докер.</summary>
    Dockworker = 0,

    /// <summary>Торговец.</summary>
    Trader = 1,

    /// <summary>Паломник.</summary>
    Pilgrim = 2,

    /// <summary>Охрана/патруль.</summary>
    Guard = 3,

    /// <summary>Пират/рейдер.</summary>
    Pirate = 4,

    /// <summary>Инженер/техник.</summary>
    Engineer = 5,

    /// <summary>Бармен/содержатель заведения.</summary>
    Barkeep = 6,

    /// <summary>Учёный/исследователь.</summary>
    Scientist = 7,

    /// <summary>Колонист.</summary>
    Colonist = 8,

    /// <summary>Священник/проповедник.</summary>
    Priest = 9,

    /// <summary>Наёмник.</summary>
    Mercenary = 10,

    /// <summary>Контрабандист.</summary>
    Smuggler = 11,

    /// <summary>Медик.</summary>
    Medic = 12,

    /// <summary>Курьер.</summary>
    Courier = 13,
}

/// <summary>Тип поселения, в котором живёт NPC.</summary>
public enum SettlementKind
{
    /// <summary>Племя: примитивный уклад, устные обычаи.</summary>
    Tribe = 0,

    /// <summary>Город: ремесло, рынок, стража.</summary>
    Town = 1,

    /// <summary>Мегаполис: плотность, корпорации, анонимность.</summary>
    Megacity = 2,

    /// <summary>Купол: изоляция и жёсткие правила выживания.</summary>
    Dome = 3,

    /// <summary>Летающий город: высокие технологии и касты.</summary>
    FloatingCity = 4,

    /// <summary>Орбитальная станция.</summary>
    OrbitalStation = 5,

    /// <summary>Астероидная колония/шахта.</summary>
    AsteroidColony = 6,

    /// <summary>Руины: память о погибшем поселении.</summary>
    Ruin = 7,
}

/// <summary>Идеология NPC: политическая и культурная рамка убеждений.</summary>
public enum NpcIdeology
{
    /// <summary>Ортодоксальный Архитектор: обряды, иерархия, терпение.</summary>
    ArchitectOrthodox = 0,

    /// <summary>Архитектурный реформизм: вера через ремонт и обновление.</summary>
    ArchitectReformist = 1,

    /// <summary>Ортодоксальный Орден: знание под замком, ересь — преступление.</summary>
    KeeperOrthodox = 2,

    /// <summary>Раскол Ордена: мануалы должны быть открыты.</summary>
    KeeperSchism = 3,

    /// <summary>Прагматичный Синдикат: всё имеет цену.</summary>
    SyndicatePragmatist = 4,

    /// <summary>Воинственный Синдикат: контракт сильнее закона.</summary>
    SyndicateMilitant = 5,

    /// <summary>Имперский порядок: закон, флот, цивилизация.</summary>
    ImperialOrder = 6,

    /// <summary>Имперская экспансия: границы должны двигаться.</summary>
    ImperialExpansionist = 7,

    /// <summary>Анархист Свободных Кланов: никаких хозяев.</summary>
    FreeClanAnarchist = 8,

    /// <summary>Традиционалист Свободных Кланов: десятины и обычаи рейдов.</summary>
    FreeClanTraditionalist = 9,

    /// <summary>Светский прагматик: без веры, но с расчётом.</summary>
    SecularPragmatist = 10,

    /// <summary>Гильдейский прагматик: рынок важнее знамён и присяг.</summary>
    GuildPragmatist = 11,
}

/// <summary>Политическая стойка NPC или расы по отношению к другой фракции/расе.</summary>
public enum PoliticalStanceKind
{
    /// <summary>Союз.</summary>
    Allied = 0,

    /// <summary>Торговое партнёрство.</summary>
    Trade = 1,

    /// <summary>Нейтралитет.</summary>
    Neutral = 2,

    /// <summary>Прохлада/недоверие.</summary>
    Cold = 3,

    /// <summary>Вражда.</summary>
    Hostile = 4,

    /// <summary>Страх.</summary>
    Fear = 5,
}

/// <summary>Реакция NPC на игрока в конкретной ситуации.</summary>
public enum NpcReactionKind
{
    /// <summary>Приветствие.</summary>
    Greeting = 0,

    /// <summary>Дружелюбие.</summary>
    Friendly = 1,

    /// <summary>Деловая сдержанность.</summary>
    Businesslike = 2,

    /// <summary>Настороженность.</summary>
    Wary = 3,

    /// <summary>Подозрение.</summary>
    Suspicious = 4,

    /// <summary>Враждебность.</summary>
    Hostile = 5,

    /// <summary>Страх.</summary>
    Fearful = 6,

    /// <summary>Благоговение.</summary>
    Awed = 7,

    /// <summary>Насмешка.</summary>
    Mocking = 8,

    /// <summary>Скорбь.</summary>
    Grieving = 9,
}

/// <summary>Событие мира/игрока, на которое реагирует NPC.</summary>
public enum NpcEventKind
{
    /// <summary>Первая встреча.</summary>
    FirstMeeting = 0,

    /// <summary>Игрок помог.</summary>
    PlayerHelped = 1,

    /// <summary>Игрок обманул.</summary>
    PlayerCheated = 2,

    /// <summary>Игрок достал оружие.</summary>
    PlayerWeaponDrawn = 3,

    /// <summary>Игрок в розыске.</summary>
    PlayerWanted = 4,

    /// <summary>Бедствие.</summary>
    Disaster = 5,

    /// <summary>Праздник/сходка.</summary>
    Festival = 6,

    /// <summary>Блокада.</summary>
    Blockade = 7,

    /// <summary>Преступление рядом.</summary>
    Crime = 8,

    /// <summary>Игрок — герой фракции.</summary>
    PlayerFactionHero = 9,
}

/// <summary>Тон реплики NPC для UI/озвучки.</summary>
public enum NpcDialogueTone
{
    /// <summary>Нейтральный.</summary>
    Neutral = 0,

    /// <summary>Тёплый.</summary>
    Warm = 1,

    /// <summary>Сухой.</summary>
    Dry = 2,

    /// <summary>Агрессивный.</summary>
    Aggressive = 3,

    /// <summary>Испуганный.</summary>
    Fearful = 4,

    /// <summary>Благоговейный.</summary>
    Reverent = 5,

    /// <summary>Насмешливый.</summary>
    Wry = 6,
}

/// <summary>Тип межрасовых отношений (сводная ступень по счёту).</summary>
public enum RaceRelationKind
{
    /// <summary>Союз.</summary>
    Allied = 0,

    /// <summary>Торговля/партнёрство.</summary>
    Trade = 1,

    /// <summary>Нейтралитет.</summary>
    Neutral = 2,

    /// <summary>Прохлада.</summary>
    Cold = 3,

    /// <summary>Вражда.</summary>
    Hostile = 4,
}
