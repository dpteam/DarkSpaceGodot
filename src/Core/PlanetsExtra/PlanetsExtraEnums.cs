namespace DarkSpace.Core.PlanetsExtra;

/// <summary>Привязка планеты-сироты (планемо) к пространству.</summary>
public enum PlanemoAnchor
{
    /// <summary>Окраина системы: тело дрейфует за поясом планет, но остаётся в сфере тяготения звезды.</summary>
    SystemOutskirts = 0,

    /// <summary>Межзвёздный дрейф: свободное тело в межсистемном пространстве вне сферы Хилла звезды.</summary>
    InterstellarDrift = 1,
}

/// <summary>Тип атмосферы или её отсутствие у планеты-сироты.</summary>
public enum PlanemoAtmosphereKind
{
    /// <summary>Атмосферы нет: только пыль и микрометеориты.</summary>
    None = 0,

    /// <summary>Тонкая разреженная атмосфера (остатки когда-то плотной оболочки).</summary>
    Thin = 1,

    /// <summary>Ядовитая атмосфера с кислотами и органикой.</summary>
    Toxic = 2,

    /// <summary>Ледяная взвесь: кристаллы льда и метана в воздухе.</summary>
    Ice = 3,

    /// <summary>Лавовые испарения: перегретый газ и пепел.</summary>
    Lava = 4,

    /// <summary>Океан под коркой: замкнутая вода под ледяной или каменной оболочкой.</summary>
    SubsurfaceOcean = 5,

    /// <summary>Водородно-гелиевая оболочка субкоричневого карлика.</summary>
    HydrogenHelium = 6,

    /// <summary>Паровая оболочка из воды и серы над горячей коркой.</summary>
    Steam = 7,
}

/// <summary>Опасности планеты-сироты (набор флагов).</summary>
[System.Flags]
public enum PlanemoHazard
{
    /// <summary>Опасностей нет.</summary>
    None = 0,

    /// <summary>Экстремальный холод: без обогрева скафандр не держит.</summary>
    ExtremeCold = 1,

    /// <summary>Геотермальные зоны: гейзеры, трещины, горячие разломы.</summary>
    Geothermal = 2,

    /// <summary>Радиация: жёсткое излучение от ядра или от остатков топлива.</summary>
    Radiation = 4,

    /// <summary>Ядовитая атмосфера: фильтры расходуются ускоренно.</summary>
    ToxicAtmosphere = 8,

    /// <summary>Криовулканизм: выбросы льда и газовых струй.</summary>
    Cryovolcanism = 16,

    /// <summary>Крайне изрытая поверхность: обрывы, каверны, провалы.</summary>
    CrateredSurface = 32,

    /// <summary>Нестабильная кора: провалы и оползни при нагрузке.</summary>
    UnstableCrust = 64,

    /// <summary>Поле обломков: осколки и мусор на подлёте и орбите.</summary>
    DebrisField = 128,
}

/// <summary>Итог 50/50-броска планеты-сироты.</summary>
public enum PlanemoOutcome
{
    /// <summary>Полезная находка: ресурсы, артефакты, данные или контракт.</summary>
    Payload = 0,

    /// <summary>Пустышка или ловушка: лут отсутствует, опасность выше.</summary>
    Empty = 1,
}

/// <summary>Редкость планеты-сироты и её находок.</summary>
public enum PlanemoRarity
{
    /// <summary>Обычная находка.</summary>
    Common = 0,

    /// <summary>Редкая находка.</summary>
    Rare = 1,

    /// <summary>Легендарная находка.</summary>
    Legendary = 2,
}

/// <summary>Тип награды с планеты-сироты.</summary>
public enum PlanemoRewardKind
{
    /// <summary>Награды нет (пустышка).</summary>
    None = 0,

    /// <summary>Богатые руды и минералы.</summary>
    Minerals = 1,

    /// <summary>Артефакты неизвестного происхождения.</summary>
    Artifacts = 2,

    /// <summary>Обломки и утиль для переработки.</summary>
    Salvage = 3,

    /// <summary>Научные данные для лабораторий и станций.</summary>
    ScienceData = 4,

    /// <summary>Запас топлива или газа.</summary>
    FuelDepot = 5,

    /// <summary>Зацепка для будущего контракта.</summary>
    ContractLead = 6,
}

/// <summary>Тип процедурной структуры или руины на поверхности.</summary>
public enum StructureKind
{
    /// <summary>Заброшенное здание.</summary>
    AbandonedBuilding = 0,

    /// <summary>Заледеневшая руина.</summary>
    FrozenRuin = 1,

    /// <summary>Сгоревшая или обугленная руина.</summary>
    BurntRuin = 2,

    /// <summary>Заросшая руина.</summary>
    OvergrownRuin = 3,

    /// <summary>Шахта или штольня.</summary>
    Mine = 4,

    /// <summary>Ударный кратер с аномалиями.</summary>
    Crater = 5,

    /// <summary>Поле обломков техники.</summary>
    Wreckage = 6,

    /// <summary>Маяк или ретранслятор.</summary>
    Beacon = 7,

    /// <summary>Храм или святилище.</summary>
    Temple = 8,

    /// <summary>Лаборатория или исследовательский модуль.</summary>
    Laboratory = 9,

    /// <summary>Аванпост или блокпост.</summary>
    Outpost = 10,

    /// <summary>Запечатанное хранилище.</summary>
    Vault = 11,
}

/// <summary>Состояние структуры.</summary>
public enum StructureCondition
{
    /// <summary>Целое: сохранилось почти полностью.</summary>
    Intact = 0,

    /// <summary>Повреждённое: есть прорехи и обрушения.</summary>
    Damaged = 1,

    /// <summary>Руинированное: остались стены и каркас.</summary>
    Ruined = 2,

    /// <summary>Обрушенное: вход завален, внутри пустоты.</summary>
    Collapsed = 3,

    /// <summary>Погребённое: скрыто под грунтом, льдом или пеплом.</summary>
    Buried = 4,
}

/// <summary>Тип лута структуры.</summary>
public enum StructureLootKind
{
    /// <summary>Лута нет.</summary>
    None = 0,

    /// <summary>Металлолом и утиль.</summary>
    Scrap = 1,

    /// <summary>Ресурсы биома (по таблице биомных ресурсов).</summary>
    Minerals = 2,

    /// <summary>Научные данные и записи.</summary>
    ScienceData = 3,

    /// <summary>Артефакты и реликвии.</summary>
    Artifacts = 4,

    /// <summary>Снабжение: вода, еда, расходники.</summary>
    Supplies = 5,
}

/// <summary>Опасности структуры (набор флагов).</summary>
[System.Flags]
public enum StructureHazard
{
    /// <summary>Опасностей нет.</summary>
    None = 0,

    /// <summary>Риск обрушения перекрытий.</summary>
    Collapse = 1,

    /// <summary>Ядовитые споры и плесень.</summary>
    ToxicSpores = 2,

    /// <summary>Радиационный фон.</summary>
    Radiation = 4,

    /// <summary>Экстремальный холод внутри.</summary>
    ExtremeCold = 8,

    /// <summary>Экстремальный жар и пепел.</summary>
    ExtremeHeat = 16,

    /// <summary>Местные хищники.</summary>
    Predators = 32,

    /// <summary>Автоматическая защита или мины.</summary>
    AutomatedDefense = 64,

    /// <summary>Неустойчивый грунт вокруг.</summary>
    UnstableGround = 128,
}

/// <summary>Тип поселения по уровню развития и среде.</summary>
public enum SettlementKind
{
    /// <summary>Племя или стойбище примитивной расы.</summary>
    Tribal = 0,

    /// <summary>Современный город.</summary>
    ModernCity = 1,

    /// <summary>Мегаполис космического уровня.</summary>
    SpacerMegacity = 2,

    /// <summary>Купольное поселение в экстремальных условиях.</summary>
    DomeHabitat = 3,

    /// <summary>Летающее поселение в атмосфере газового гиганта.</summary>
    FloatingCity = 4,

    /// <summary>Орбитальная колония.</summary>
    OrbitalColony = 5,

    /// <summary>Астероидная колония или станция в поясе.</summary>
    AsteroidColony = 6,

    /// <summary>Руины покинутого поселения.</summary>
    RuinedSettlement = 7,
}

/// <summary>Технологический уровень поселения.</summary>
public enum SettlementTechLevel
{
    /// <summary>Каменный век: копья, огонь, община.</summary>
    Stone = 0,

    /// <summary>Бронза и первые города.</summary>
    Bronze = 1,

    /// <summary>Промышленность: пар, заводы, радио.</summary>
    Industrial = 2,

    /// <summary>Информационный уровень: сети, орбита, спутники.</summary>
    Information = 3,

    /// <summary>Межпланетный уровень: свои корабли и колонии в системе.</summary>
    Interplanetary = 4,

    /// <summary>Звёздный уровень: межзвёздные перелёты.</summary>
    Stellar = 5,

    /// <summary>Уровень «Архитектора»: технологии, неотличимые от природы.</summary>
    Architect = 6,
}

/// <summary>Культурный уклад поселения.</summary>
public enum SettlementCulture
{
    /// <summary>Кланы и родовая иерархия.</summary>
    Clan = 0,

    /// <summary>Гильдии мастеров и ремесленников.</summary>
    Guild = 1,

    /// <summary>Теократия и культ.</summary>
    Theocracy = 2,

    /// <summary>Корпоративный уклад и контракты.</summary>
    Corporate = 3,

    /// <summary>Коллектив или улей.</summary>
    Collective = 4,

    /// <summary>Кастовая система.</summary>
    Caste = 5,

    /// <summary>Кочевники и караваны.</summary>
    Nomadic = 6,
}

/// <summary>Тип реакции местных на игрока.</summary>
public enum SettlementReactionKind
{
    /// <summary>Племена: «что вы за демоны».</summary>
    Primitives = 0,

    /// <summary>Развитые: «инопланетяне, сфоткать и выложить в соцсеть».</summary>
    AwedNatives = 1,

    /// <summary>Военные: «нас атакуют, в бой!».</summary>
    MilitaryAlarm = 2,

    /// <summary>Торговцы: сделка важнее чудес.</summary>
    Traders = 3,

    /// <summary>Учёные: образец важнее безопасности.</summary>
    Scientists = 4,

    /// <summary>Пилигримы: ищут знак и волю Архитектора.</summary>
    Pilgrims = 5,

    /// <summary>Контрабандисты: «тебя здесь не было».</summary>
    Smugglers = 6,

    /// <summary>Бюрократы: форма, карантин, печать.</summary>
    Bureaucrats = 7,
}

/// <summary>Отношение местных к игроку.</summary>
public enum SettlementDisposition
{
    /// <summary>Страх.</summary>
    Fearful = 0,

    /// <summary>Любопытство.</summary>
    Curious = 1,

    /// <summary>Дружелюбие.</summary>
    Friendly = 2,

    /// <summary>Настороженность.</summary>
    Wary = 3,

    /// <summary>Враждебность.</summary>
    Hostile = 4,
}

/// <summary>Тон реплики местного жителя.</summary>
public enum DialogueTone
{
    /// <summary>Любопытный.</summary>
    Curious = 0,

    /// <summary>Испуганный.</summary>
    Fearful = 1,

    /// <summary>Враждебный.</summary>
    Hostile = 2,

    /// <summary>Дружелюбный.</summary>
    Friendly = 3,

    /// <summary>Настороженный.</summary>
    Wary = 4,

    /// <summary>Жадный.</summary>
    Greedy = 5,

    /// <summary>Благоговейный.</summary>
    Reverent = 6,
}