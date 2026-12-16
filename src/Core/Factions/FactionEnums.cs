using System;

namespace DarkSpace.Core.Factions;

/// <summary>Идентификатор фракции в каталоге Phase 0 «Фракции и политика».</summary>
public enum FactionId
{
    /// <summary>«Орден Хранителей» — хранители Технических Мануалов и противники «ереси знания».</summary>
    OrderOfKeepers = 0,

    /// <summary>«Синдикат Пустоты» — торговцы, контрабандисты и посредники.</summary>
    VoidSyndicate = 1,

    /// <summary>«Империя Зари» — милитаристы, порядок и экспансия.</summary>
    EmpireOfDawn = 2,

    /// <summary>«Приход Великого Архитектора» (Вселенское Православие) — культ и паломники.</summary>
    GreatArchitectCult = 3,

    /// <summary>«Гильдия вольных торговцев» — караванщики и рыночные посредники.</summary>
    FreeTradersGuild = 4,

    /// <summary>«Ржавые» (Свободные Кланы) — пираты, рейдеры и вольные капитаны.</summary>
    RustRaiders = 5,
}

/// <summary>Ступень репутации фракции (пороговая шкала −1000…+1000).</summary>
public enum ReputationTier
{
    /// <summary>Ненависть: −1000…−600.</summary>
    Hated = 0,

    /// <summary>Враждебность: −599…−200.</summary>
    Hostile = 1,

    /// <summary>Недоверие: −199…−1.</summary>
    Unfriendly = 2,

    /// <summary>Нейтралитет: 0…199.</summary>
    Neutral = 3,

    /// <summary>Дружелюбие: 200…599.</summary>
    Friendly = 4,

    /// <summary>Почёт: 600…1000.</summary>
    Honored = 5,
}

/// <summary>Стиль поведения фракции в мире (торговля, патрули, пиратство, миссии, паломничество).</summary>
[Flags]
public enum FactionBehaviorFlags
{
    /// <summary>Поведение не задано.</summary>
    None = 0,

    /// <summary>Торговая фракция: караваны, рынки, посредники.</summary>
    Trade = 1,

    /// <summary>Патрульная фракция: кордоны, досмотры, охрана коридоров.</summary>
    Patrol = 2,

    /// <summary>Пиратская фракция: рейды, дань, чёрный рынок.</summary>
    Piracy = 4,

    /// <summary>Фракция выдаёт миссии и кампании.</summary>
    Missions = 8,

    /// <summary>Паломническая фракция: трафик пилигримов, обряды и реликвии.</summary>
    Pilgrimage = 16,
}

/// <summary>Политическая стойка межфракционных отношений.</summary>
public enum FactionRelationStance
{
    /// <summary>Вражда: отношение не выше −300.</summary>
    Hostile = -1,

    /// <summary>Нейтралитет: отношение между −299 и +299.</summary>
    Neutral = 0,

    /// <summary>Союз: отношение не ниже +300.</summary>
    Allied = 1,
}

/// <summary>Тип фракционной кампании/цели из каталога.</summary>
public enum FactionCampaignKind
{
    /// <summary>Торговая кампания: ярмарки, караваны, аукционы.</summary>
    Trade = 0,

    /// <summary>Оборона или укрепление.</summary>
    Defense = 1,

    /// <summary>Помощь, посты, гуманитарные конвои.</summary>
    Relief = 2,

    /// <summary>Рейды, сезон пиратства, сбор дани.</summary>
    Raid = 3,

    /// <summary>Паломничество и религиозная деятельность.</summary>
    Pilgrimage = 4,

    /// <summary>Политическая кампания: амнистия, реформы, раскол.</summary>
    Politics = 5,

    /// <summary>Промышленная или снабженческая кампания.</summary>
    Industry = 6,
}

/// <summary>Тип политического события фракций.</summary>
public enum FactionEventType
{
    /// <summary>Забастовка: остановка доков/погрузки.</summary>
    Strike = 0,

    /// <summary>Выборы и смена лидера фракции.</summary>
    Election = 1,

    /// <summary>Схизма/раскол внутри фракции.</summary>
    Schism = 2,

    /// <summary>Пиратский налёт и требования дани.</summary>
    PirateRaid = 3,

    /// <summary>Блокада системы и перекрытие торговых коридоров.</summary>
    Blockade = 4,

    /// <summary>Введение новых пошлин.</summary>
    Tariff = 5,

    /// <summary>Золотая лихорадка и всплеск спроса на металлы.</summary>
    GoldRush = 6,
}
