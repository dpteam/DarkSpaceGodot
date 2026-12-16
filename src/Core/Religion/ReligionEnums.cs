namespace DarkSpace.Core.Religion;

/// <summary>Архетип религии: рамка верований, задающая пантеон, догматы и обряды.</summary>
public enum ReligionArchetype
{
    /// <summary>Монотеизм: единый Творец, строгий канон, личная ответственность.</summary>
    Monotheism = 0,

    /// <summary>Политеизм: сонм богов на каждый рейс и каждый промысел.</summary>
    Polytheism = 1,

    /// <summary>Анимизм: духи камня, металла, ветра и глубины.</summary>
    Animism = 2,

    /// <summary>Культ предков: мёртвые помнят долги и голосуют за живых.</summary>
    AncestorCult = 3,

    /// <summary>Культ Архитектора: Творец-инженер и вселенское православие.</summary>
    ArchitectCult = 4,

    /// <summary>Машинный культ: разум из шестерён и кода, плоть — временный корпус.</summary>
    MachineCult = 5,

    /// <summary>Культ пустоты: тишина за кормой отвечает, если слушать долго.</summary>
    VoidCult = 6,

    /// <summary>Научный атеизм: нет богов, есть законы и их непротиворечивость.</summary>
    ScientificAtheism = 7,

    /// <summary>Синкретизм: все пантеоны — диалекты одного молчания.</summary>
    Syncretism = 8,

    /// <summary>Мистерии: истина открывается ступенями, непосвящённым — притчи.</summary>
    MysteryCult = 9,

    /// <summary>Культ героев: капитанов обожествляют посмертно и зовут в бурю.</summary>
    HeroCult = 10,

    /// <summary>Путь паломника: вера в дороге, святыня там, где остановился.</summary>
    PilgrimWay = 11,
}

/// <summary>Вид сверхъестественной сущности пантеона.</summary>
public enum DeityKind
{
    /// <summary>Бог.</summary>
    God = 0,

    /// <summary>Богиня.</summary>
    Goddess = 1,

    /// <summary>Дух места или стихии.</summary>
    Spirit = 2,

    /// <summary>Святой заступник.</summary>
    Saint = 3,

    /// <summary>Обожествлённый предок.</summary>
    Ancestor = 4,

    /// <summary>Дух машины или протокола.</summary>
    MachineSpirit = 5,

    /// <summary>Пустота как сущность.</summary>
    Void = 6,

    /// <summary>Абстрактный принцип вместо бога (для атеизма и мистерий).</summary>
    Concept = 7,

    /// <summary>Пророк, чьи слова считаются волей высших.</summary>
    Prophet = 8,
}

/// <summary>Сфера влияния божества, духа или святого.</summary>
public enum DeityDomain
{
    /// <summary>Сотворение и ремонт мира.</summary>
    Creation = 0,

    /// <summary>Пустота, тишина и забытьё.</summary>
    Void = 1,

    /// <summary>Машины, протоколы и реакторы.</summary>
    Machines = 2,

    /// <summary>Исцеление и восстановление.</summary>
    Healing = 3,

    /// <summary>Война и защита.</summary>
    War = 4,

    /// <summary>Торговля, сделки и караваны.</summary>
    Trade = 5,

    /// <summary>Смерть и память о мёртвых.</summary>
    Death = 6,

    /// <summary>Знание, мануалы и расчёты.</summary>
    Knowledge = 7,

    /// <summary>Природа, биомы и погода.</summary>
    Nature = 8,

    /// <summary>Свет, звёзды и навигация.</summary>
    Light = 9,

    /// <summary>Удача, риск и случай.</summary>
    Fortune = 10,

    /// <summary>Время, сроки и календарь.</summary>
    Time = 11,

    /// <summary>Суд, розыск и приговор.</summary>
    Judgment = 12,
}

/// <summary>Вид религиозной организации.</summary>
public enum ReligionOrganizationKind
{
    /// <summary>Святилище: малая точка культа.</summary>
    Shrine = 0,

    /// <summary>Храм: основное здание прихода.</summary>
    Temple = 1,

    /// <summary>Собор: главный храм города или станции.</summary>
    Cathedral = 2,

    /// <summary>Монастырь: затвор, летопись и производство.</summary>
    Monastery = 3,

    /// <summary>Секта: узкий круг с жёсткими правилами.</summary>
    Sect = 4,

    /// <summary>Миссионерский орден: обращение и дальние рейсы.</summary>
    MissionaryOrder = 5,

    /// <summary>Семинария: обучение духовенства.</summary>
    Seminary = 6,

    /// <summary>Странноприимный дом: паломники, ночлег и слухи.</summary>
    PilgrimHouse = 7,
}

/// <summary>Ранг духовенства; порядок соответствует старшинству (меньше — младше).</summary>
public enum ClergyRank
{
    /// <summary>Послушник: учится и носит воду.</summary>
    Novice = 0,

    /// <summary>Послушник-алтарник, допущенный к обрядам.</summary>
    Acolyte = 1,

    /// <summary>Жрец или священник прихода.</summary>
    Priest = 2,

    /// <summary>Старейшина: совет храма и хозяйство.</summary>
    Elder = 3,

    /// <summary>Епископ: надзор над несколькими храмами.</summary>
    Bishop = 4,

    /// <summary>Примас или настоятель: глава организации.</summary>
    Primate = 5,
}

/// <summary>Тип обряда или праздничного действия.</summary>
public enum RitualKind
{
    /// <summary>Молитва.</summary>
    Prayer = 0,

    /// <summary>Жертвоприношение (дары, топливо, свечи).</summary>
    Sacrifice = 1,

    /// <summary>Паломничество к святыне.</summary>
    Pilgrimage = 2,

    /// <summary>Пост и воздержание.</summary>
    Fast = 3,

    /// <summary>Праздник общины.</summary>
    Festival = 4,

    /// <summary>Посвящение и приём в общину.</summary>
    Initiation = 5,

    /// <summary>Свадьба.</summary>
    Wedding = 6,

    /// <summary>Похороны и поминовение.</summary>
    Funeral = 7,

    /// <summary>Инквизиция: дознание и очищение.</summary>
    Inquisition = 8,

    /// <summary>Крестный ход или процессия.</summary>
    Procession = 9,

    /// <summary>Десятина и сбор пожертвований.</summary>
    Tithe = 10,
}

/// <summary>Вид эффекта обряда.</summary>
public enum RitualEffectKind
{
    /// <summary>Мораль общины.</summary>
    Morale = 0,

    /// <summary>Здоровье участников.</summary>
    Health = 1,

    /// <summary>Репутация религии и игрока.</summary>
    Reputation = 2,

    /// <summary>Товары и припасы.</summary>
    Goods = 3,

    /// <summary>Набожность верующего.</summary>
    Piety = 4,

    /// <summary>Сомнение верующего.</summary>
    Doubt = 5,

    /// <summary>Внимание розыска.</summary>
    Wanted = 6,

    /// <summary>Святость организации.</summary>
    Sanctity = 7,

    /// <summary>Казна организации.</summary>
    Treasury = 8,
}

/// <summary>Ступень веры верующего по итоговой набожности.</summary>
public enum FaithStance
{
    /// <summary>Фанатик: вера определяет каждое решение.</summary>
    Zealot = 0,

    /// <summary>Набожный: обряды и десятина регулярны.</summary>
    Devout = 1,

    /// <summary>Соблюдающий: вера важна, но без крайностей.</summary>
    Observant = 2,

    /// <summary>Прохладный: вера по привычке.</summary>
    Lukewarm = 3,

    /// <summary>Сомневающийся: ритуалы под вопросом.</summary>
    Doubting = 4,

    /// <summary>Еретик: вера отвергнута или переписана.</summary>
    Heretical = 5,
}

/// <summary>Характер ереси верующего.</summary>
public enum HeresyKind
{
    /// <summary>Ереси нет.</summary>
    None = 0,

    /// <summary>Тайная ересь: сомнения скрываются.</summary>
    Secret = 1,

    /// <summary>Открытая ересь: верующий не скрывает взглядов.</summary>
    Open = 2,

    /// <summary>Раскольничья ересь: своя община и своя трактовка.</summary>
    Schismatic = 3,
}

/// <summary>Стойка одной религии по отношению к другой.</summary>
public enum ReligionRelationKind
{
    /// <summary>Союз и общие обряды.</summary>
    Allied = 0,

    /// <summary>Дружелюбие и обмен паломниками.</summary>
    Friendly = 1,

    /// <summary>Нейтралитет.</summary>
    Neutral = 2,

    /// <summary>Прохлада и подозрение.</summary>
    Cold = 3,

    /// <summary>Вражда и взаимные проклятия.</summary>
    Hostile = 4,

    /// <summary>Анафема: полное непризнание и охота на сторонников.</summary>
    Anathema = 5,
}

/// <summary>Реакция верующего или общины на игрока по поводу веры.</summary>
public enum FaithReactionKind
{
    /// <summary>Радушный приём.</summary>
    Welcome = 0,

    /// <summary>Любопытство.</summary>
    Curious = 1,

    /// <summary>Нейтралитет.</summary>
    Neutral = 2,

    /// <summary>Настороженность.</summary>
    Wary = 3,

    /// <summary>Подозрение.</summary>
    Suspicious = 4,

    /// <summary>Враждебность.</summary>
    Hostile = 5,

    /// <summary>Страх.</summary>
    Fearful = 6,

    /// <summary>Благоговение.</summary>
    Reverent = 7,

    /// <summary>Насмешка.</summary>
    Mocking = 8,
}

/// <summary>Событие, на которое реагирует верующий.</summary>
public enum FaithEventKind
{
    /// <summary>Первая встреча.</summary>
    FirstContact = 0,

    /// <summary>Игрок той же веры.</summary>
    SharedFaith = 1,

    /// <summary>Игрок заплатил десятину.</summary>
    PlayerTithed = 2,

    /// <summary>Игрок осквернил святыню.</summary>
    PlayerDesecrated = 3,

    /// <summary>Игрок в розыске.</summary>
    PlayerWanted = 4,

    /// <summary>Игрок — еретик с точки зрения верующего.</summary>
    PlayerHeretic = 5,

    /// <summary>Игрок вернулся из паломничества.</summary>
    PlayerPilgrim = 6,

    /// <summary>Игрок помог духовенству.</summary>
    PlayerHelpedClergy = 7,

    /// <summary>Праздничный день.</summary>
    FestivalDay = 8,
}

/// <summary>Тон реплики верующего для UI и озвучки.</summary>
public enum FaithTone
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

/// <summary>Тип религиозного праздника.</summary>
public enum HolidayKind
{
    /// <summary>Главный праздник веры.</summary>
    HighHolyDay = 0,

    /// <summary>Пост.</summary>
    Fast = 1,

    /// <summary>Праздник урожая, топлива или добычи.</summary>
    Harvest = 2,

    /// <summary>День памяти мёртвых и погибших экипажей.</summary>
    Remembrance = 3,

    /// <summary>Выход к святыне.</summary>
    Pilgrimage = 4,

    /// <summary>День посвящения послушников.</summary>
    Initiation = 5,

    /// <summary>Ночь мистерий и тайных чтений.</summary>
    Mystery = 6,
}

/// <summary>Вид события религиозной жизни для слухов, проповедей и летописи.</summary>
public enum ReligionEventKind
{
    /// <summary>Проповедь.</summary>
    Sermon = 0,

    /// <summary>Обращение нового верующего.</summary>
    Conversion = 1,

    /// <summary>Раскол и новая трактовка.</summary>
    Schism = 2,

    /// <summary>Скандал в духовенстве.</summary>
    Scandal = 3,

    /// <summary>Чудо или знамение.</summary>
    Miracle = 4,

    /// <summary>Инквизиция и дознание.</summary>
    Inquisition = 5,

    /// <summary>Паломничество.</summary>
    Pilgrimage = 6,

    /// <summary>Слух на рынке или в доке.</summary>
    Rumour = 7,

    /// <summary>Реформа обряда или устава.</summary>
    Reform = 8,
}

/// <summary>Политика организации по отношению к разыскиваемому игроку.</summary>
public enum WantedFaithPolicy
{
    /// <summary>Укрывают и не выдают.</summary>
    Shelter = 0,

    /// <summary>Нейтральны: не помогают и не мешают.</summary>
    Neutral = 1,

    /// <summary>Доносят страже и фракции.</summary>
    Report = 2,

    /// <summary>Сами ищут и выдают за награду.</summary>
    Hunt = 3,
}

/// <summary>Код причины отказа или успеха операции религиозного модуля.</summary>
public enum ReligionErrorCode
{
    /// <summary>Успех.</summary>
    None = 0,

    /// <summary>Некорректный параметр запроса.</summary>
    InvalidParameter = 1,

    /// <summary>Религия с указанным идентификатором не найдена.</summary>
    UnknownReligion = 2,

    /// <summary>Организация с указанным идентификатором не найдена.</summary>
    UnknownOrganization = 3,

    /// <summary>Обряда такого типа у религии нет.</summary>
    UnknownRitual = 4,

    /// <summary>Обряду не хватает условий (день, храм, участники).</summary>
    RitualNotAllowed = 5,

    /// <summary>Недостаточная набожность участника.</summary>
    InsufficientPiety = 6,

    /// <summary>Недостаточно кредитов.</summary>
    InsufficientFunds = 7,

    /// <summary>Недостаточно товаров или припасов.</summary>
    InsufficientGoods = 8,

    /// <summary>Обряду нужен праздничный день, а он не наступил.</summary>
    WrongDay = 9,

    /// <summary>Организация недостаточно свята для обряда.</summary>
    InsufficientSanctity = 10,

    /// <summary>Обряд уже проведён и кулдаун не истёк.</summary>
    AlreadyPerformed = 11,

    /// <summary>Некорректное божество или его отношение.</summary>
    InvalidDeity = 12,

    /// <summary>Некорректная связь между религиями.</summary>
    InvalidRelation = 13,

    /// <summary>Некорректный профиль веры.</summary>
    InvalidFaithProfile = 14,

    /// <summary>Раскол невозможен: нет оснований или религия слишком сплочена.</summary>
    SchismNotAllowed = 15,

    /// <summary>Ересь обнаружена и требует дознания.</summary>
    HeresyDetected = 16,
}
