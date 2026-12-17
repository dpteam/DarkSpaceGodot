namespace DarkSpace.Core.Sectants;

/// <summary>Фаза эскалации Империи Сектантов по отношению к игроку.</summary>
public enum SectantPhase
{
    /// <summary>Игнорирование: корабли не реагируют, но и не доверяют.</summary>
    Ignore = 0,

    /// <summary>Кружение: разведчики ходят вокруг корабля игрока, держат дистанцию.</summary>
    Circle = 1,

    /// <summary>Атака: перехват и открытый огонь без объявления войны.</summary>
    Attack = 2,
}

/// <summary>Действие игрока по отношению к Империи Сектантов.</summary>
public enum SectantActionKind
{
    /// <summary>Применение оружия в их системе.</summary>
    WeaponUse = 0,

    /// <summary>Уничтожение корабля Сектантов.</summary>
    ShipDestroyed = 1,

    /// <summary>Похищение артефакта у Сектантов.</summary>
    ArtifactTheft = 2,

    /// <summary>Вторжение в закрытую систему без разрешения.</summary>
    Trespassing = 3,

    /// <summary>Помощь: доставка ресурсов, спасение экипажа, ремонт.</summary>
    Aid = 4,

    /// <summary>Проявление уважения: обряд, подношение, соблюдение табу.</summary>
    Respect = 5,

    /// <summary>Сканирование их корабля или базы.</summary>
    Probe = 6,
}

/// <summary>Исход отношений с Империей Сектантов.</summary>
public enum SectantOutcomeKind
{
    /// <summary>Исход ещё не наступил.</summary>
    None = 0,

    /// <summary>Империя уничтожена: знак «Искоренение зла», бонус всем.</summary>
    Eradicated = 1,

    /// <summary>Заключён союз: знак «Игра с огнём», штраф со всеми.</summary>
    Allied = 2,
}

/// <summary>Тип пиратской активности остатков уничтоженных империй.</summary>
public enum PirateActivityKind
{
    /// <summary>Мародёрство: разрушение города или поселения.</summary>
    RaidSettlement = 0,

    /// <summary>Грабёж ресурсов: трюмы, склады, конвои.</summary>
    RaidResources = 1,

    /// <summary>Грабёж пряности: редкий галактический ресурс.</summary>
    RaidSpice = 2,

    /// <summary>Грабёж артефактов: хранилища и частные коллекции.</summary>
    RaidArtifact = 3,

    /// <summary>Чёрный рынок: сделка вне закона.</summary>
    BlackMarketTrade = 4,

    /// <summary>Миграция: перенос базы и флота в другой сектор.</summary>
    Migration = 5,

    /// <summary>Респавн: восстановление флота после разгрома.</summary>
    Respawn = 6,
}

/// <summary>Раздел каталога знаков отличия.</summary>
public enum BadgeCategory
{
    /// <summary>Войны и конфликты.</summary>
    Wars = 0,

    /// <summary>Союзы и дипломатия.</summary>
    Alliances = 1,

    /// <summary>Открытия и находки.</summary>
    Discoveries = 2,

    /// <summary>Торговля и контрабанда.</summary>
    Trade = 3,

    /// <summary>Артефакты и коллекции.</summary>
    Artifacts = 4,

    /// <summary>Бои и защита.</summary>
    Combat = 5,

    /// <summary>Исследования и картография.</summary>
    Exploration = 6,

    /// <summary>Репутация и авторитет.</summary>
    Reputation = 7,

    /// <summary>Особые исключения: «Шулер», «Игра с огнём», «Искоренение зла», «Капитан».</summary>
    Special = 8,
}

/// <summary>Событие, за которое выдаётся знак отличия.</summary>
public enum BadgeEventKind
{
    /// <summary>Объявлена война.</summary>
    WarDeclared = 0,

    /// <summary>Заключён союз.</summary>
    AllianceFormed = 1,

    /// <summary>Сделано открытие.</summary>
    DiscoveryMade = 2,

    /// <summary>Закрыта торговая сделка.</summary>
    TradeDeal = 3,

    /// <summary>Найден артефакт.</summary>
    ArtifactFound = 4,

    /// <summary>Одержана победа в бою.</summary>
    CombatWon = 5,

    /// <summary>Исследована планета.</summary>
    PlanetExplored = 6,

    /// <summary>Достигнут рубеж репутации.</summary>
    ReputationMilestone = 7,

    /// <summary>Империя Сектантов уничтожена.</summary>
    SectantEradicated = 8,

    /// <summary>Заключён союз с Империей Сектантов.</summary>
    SectantAllied = 9,

    /// <summary>Пиратский флот разгромлен.</summary>
    PirateDefeated = 10,

    /// <summary>Использована запрещённая уловка или подлог.</summary>
    CheatUsed = 11,

    /// <summary>Игрок признан капитаном дальнего рейса.</summary>
    CaptainPromotion = 12,
}

/// <summary>Тип артефакта или инструмента изменения поверхности.</summary>
public enum ArtifactKind
{
    /// <summary>Научные фолианты.</summary>
    ScienceFolio = 0,

    /// <summary>Терраформер.</summary>
    Terraformer = 1,

    /// <summary>Инструмент окрашивания поверхности.</summary>
    SurfacePainter = 2,

    /// <summary>Реликвия Предтеч.</summary>
    Relic = 3,

    /// <summary>Обломок оружия Архитектора.</summary>
    WeaponFragment = 4,

    /// <summary>Навигационное ядро.</summary>
    NavigationCore = 5,

    /// <summary>Семя пряности.</summary>
    SpiceSeed = 6,
}

/// <summary>Что именно показывает радар над неисследованной планетой.</summary>
public enum RadarSignalKind
{
    /// <summary>Артефакт.</summary>
    Artifact = 0,

    /// <summary>Инструмент изменения или окрашивания поверхности.</summary>
    SurfaceTool = 1,

    /// <summary>Засада пиратов с радиопомехами.</summary>
    PirateAmbush = 2,
}

/// <summary>Кому принадлежит артефакт до кражи или находки.</summary>
public enum ArtifactOwnerKind
{
    /// <summary>Ничей: найден на неисследованной планете.</summary>
    Neutral = 0,

    /// <summary>Чужая империя или раса.</summary>
    Empire = 1,

    /// <summary>Империя Сектантов.</summary>
    Sectants = 2,

    /// <summary>Пираты.</summary>
    Pirates = 3,
}

/// <summary>Группа рас, по-разному оценивающая артефакты.</summary>
public enum RaceValuationGroup
{
    /// <summary>Учёные: платят вдвое за научные фолианты.</summary>
    Scientists = 0,

    /// <summary>Торговцы: ценят навигационные ядра и пряность.</summary>
    Traders = 1,

    /// <summary>Воины: ценят обломки оружия.</summary>
    Warriors = 2,

    /// <summary>Мистики: ценят реликвии.</summary>
    Mystics = 3,

    /// <summary>Коллекционеры: ценят всё редкое.</summary>
    Collectors = 4,

    /// <summary>Сектанты: ценят инструменты изменения мира.</summary>
    Sectants = 5,
}

/// <summary>Основное применение пряности.</summary>
public enum SpiceUseKind
{
    /// <summary>Колонии: ускоряют рост и терраформирование.</summary>
    Colonies = 0,

    /// <summary>Двигатели: повышают тягу и дальность прыжка.</summary>
    Engines = 1,

    /// <summary>Миссии: оплата контрактов и подкуп.</summary>
    Missions = 2,

    /// <summary>Контрабанда: запрещённый товар вне 17 базовых.</summary>
    Contraband = 3,
}