using System;

namespace DarkSpace.Core.SkyEvents;

/// <summary>Тип события в небе планеты.</summary>
/// <remarks>
/// Значения стабильны и входят в производный сид экземпляра: менять порядок/номера нельзя без
/// увеличения <see cref="SkyEventSeeds.RulesetVersion"/>.
/// </remarks>
public enum SkyEventKind
{
    /// <summary>Метеорный поток или серия звёздопадов.</summary>
    MeteorShower = 0,

    /// <summary>Одиночный яркий болид с ударной волной.</summary>
    Bolide = 1,

    /// <summary>Редкий пролетающий астероид.</summary>
    AsteroidPass = 2,

    /// <summary>Торговый корабль идёт по своим делам.</summary>
    ShipTrade = 3,

    /// <summary>Патрульный корабль обходит участок.</summary>
    ShipPatrol = 4,

    /// <summary>Пиратский корабль высматривает добычу.</summary>
    ShipPirate = 5,

    /// <summary>Корабль «Сектантов» с проповедью в эфире.</summary>
    ShipCult = 6,

    /// <summary>Спутник над головой.</summary>
    SatellitePass = 7,

    /// <summary>Станция системы видна над горизонтом.</summary>
    StationPass = 8,

    /// <summary>Северное сияние.</summary>
    Aurora = 9,

    /// <summary>Пылевая буря.</summary>
    DustStorm = 10,

    /// <summary>Кислотная буря.</summary>
    AcidStorm = 11,

    /// <summary>Прилив/приливная волна.</summary>
    TideSurge = 12,

    /// <summary>Затмение: тень спутника или соседней планеты.</summary>
    Eclipse = 13,

    /// <summary>Солнечная вспышка и радиационный фон.</summary>
    SolarFlare = 14,

    /// <summary>Падающие обломки.</summary>
    DebrisFall = 15,

    /// <summary>Спускаемая капсула.</summary>
    DescentCapsule = 16,
}

/// <summary>Категория события (для группировки в журнале и HUD).</summary>
public enum SkyEventCategory
{
    /// <summary>Метеорная активность.</summary>
    Meteor = 0,

    /// <summary>Рукотворный объект (корабли, спутники, станции, капсулы).</summary>
    Artificial = 1,

    /// <summary>Атмосферное явление (сияние, бури, прилив).</summary>
    Atmospheric = 2,

    /// <summary>Небесная механика (затмение, вспышка звезды).</summary>
    Celestial = 3,

    /// <summary>Падающие обломки.</summary>
    Debris = 4,
}

/// <summary>Редкость события (вес в детерминированном выборе и цвет в журнале).</summary>
public enum SkyEventRarity
{
    /// <summary>Частое.</summary>
    Common = 0,

    /// <summary>Нечастое.</summary>
    Uncommon = 1,

    /// <summary>Редкое.</summary>
    Rare = 2,

    /// <summary>Исключительное (раз в несколько смен).</summary>
    Exceptional = 3,
}

/// <summary>Тип последствий события для игрока и мира.</summary>
public enum SkyConsequenceKind
{
    /// <summary>Только визуал: смотреть и запоминать.</summary>
    VisualOnly = 0,

    /// <summary>Находка: обломки, капсула, след падения — можно осмотреть.</summary>
    Find = 1,

    /// <summary>Опасность: ударная волна, обстрел, обвал.</summary>
    Danger = 2,

    /// <summary>Помощь: сигнал бедствия, сброс груза, ремонтный дрон.</summary>
    Help = 3,

    /// <summary>Радиация: доза и предупреждение дозиметра.</summary>
    Radiation = 4,

    /// <summary>Шум: привлекает фауну и внимание.</summary>
    Noise = 5,
}

/// <summary>Где событие наблюдается: с поверхности или из орбитального полёта.</summary>
[Flags]
public enum SkyEventSite
{
    /// <summary>Нигде.</summary>
    None = 0,

    /// <summary>С поверхности планеты (небо над головой).</summary>
    Ground = 1 << 0,

    /// <summary>Из полёта/орбиты (околопланетное пространство).</summary>
    Orbit = 1 << 1,

    /// <summary>Везде.</summary>
    All = Ground | Orbit,
}

/// <summary>Маска типов планет, где событие возможно.</summary>
[Flags]
public enum SkyBiomeMask
{
    /// <summary>Нигде.</summary>
    None = 0,

    /// <summary>Каменистые миры.</summary>
    Rocky = 1 << 0,

    /// <summary>Газовые гиганты (только орбита).</summary>
    GasGiant = 1 << 1,

    /// <summary>Ледяные миры.</summary>
    Ice = 1 << 2,

    /// <summary>Океанические миры.</summary>
    Oceanic = 1 << 3,

    /// <summary>Вулканические миры.</summary>
    Volcanic = 1 << 4,

    /// <summary>Токсичные миры.</summary>
    Toxic = 1 << 5,

    /// <summary>Радиоактивные миры.</summary>
    Radioactive = 1 << 6,

    /// <summary>Пустынные миры.</summary>
    Desert = 1 << 7,

    /// <summary>Джунглевые миры.</summary>
    Jungle = 1 << 8,

    /// <summary>Экзотические миры.</summary>
    Exotic = 1 << 9,

    /// <summary>Все типы планет.</summary>
    All = Rocky | GasGiant | Ice | Oceanic | Volcanic | Toxic | Radioactive | Desert | Jungle | Exotic,
}

/// <summary>Роль пролетающего корабля (для HUD/журнала и будущих встреч).</summary>
public enum SkyEventShipRole
{
    /// <summary>Торговый корабль.</summary>
    Trade = 0,

    /// <summary>Патруль.</summary>
    Patrol = 1,

    /// <summary>Пираты.</summary>
    Pirate = 2,

    /// <summary>«Сектанты».</summary>
    Cult = 3,
}

/// <summary>Результат загрузки сохранённого состояния неба.</summary>
public enum SkyEventStateLoadStatus
{
    /// <summary>Данные целы и загружены как есть.</summary>
    Ok = 0,

    /// <summary>Данные загружены, но часть полей пришлось ограничить/выбросить.</summary>
    Repaired = 1,

    /// <summary>Пустая строка: возвращено пустое состояние.</summary>
    Empty = 2,

    /// <summary>Данные повреждены и не читаются: возвращено пустое состояние.</summary>
    Corrupt = 3,
}