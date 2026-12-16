namespace DarkSpace.Core.Law;

/// <summary>Причина розыска (правонарушение, за которое начисляются доказательства).</summary>
public enum WantedReason
{
    /// <summary>Выстрел из оружия без разрешения (станция, док, охраняемая зона).</summary>
    UnauthorizedFire = 0,

    /// <summary>Нападение на гражданского NPC (попадание, но не смерть).</summary>
    NpcAssault = 1,

    /// <summary>Убийство NPC.</summary>
    NpcMurder = 2,

    /// <summary>Нападение на охрану/патруль.</summary>
    GuardAssault = 3,

    /// <summary>Повреждение станционного имущества.</summary>
    PropertyDamage = 4,

    /// <summary>Найденный запрещённый товар (контрабанда при досмотре).</summary>
    Contraband = 5,

    /// <summary>Выявленная контрабандная перевозка/сделка.</summary>
    Smuggling = 6,

    /// <summary>Пиратство: нападение на гражданский корабль.</summary>
    Piracy = 7,

    /// <summary>Уничтожение чужого корабля.</summary>
    ShipDestroyed = 8,

    /// <summary>Попытка/факт подкупа (в том числе провалившаяся).</summary>
    BriberyAttempt = 9,

    /// <summary>Подделка или смена транспондера без разрешения.</summary>
    TransponderForgery = 10,

    /// <summary>Проникновение в закрытую зону или несанкционированная стыковка.</summary>
    Trespassing = 11,

    /// <summary>Побег из-под стражи.</summary>
    PrisonEscape = 12,

    /// <summary>Ложный сигнал бедствия.</summary>
    FalseDistressCall = 13,

    /// <summary>Сопротивление при задержании/погоне (в том числе провал попытки скрыться).</summary>
    ResistingArrest = 14,
}

/// <summary>Тип доказательства, которым подтверждён розыск.</summary>
public enum WantedEvidenceKind
{
    /// <summary>Показания свидетеля.</summary>
    Witness = 0,

    /// <summary>Запись камеры наблюдения.</summary>
    Camera = 1,

    /// <summary>Скан корабельного сканера/досмотра.</summary>
    ShipScanner = 2,

    /// <summary>Запись в станционном журнале.</summary>
    StationLog = 3,

    /// <summary>Рапорт фракции (патруль, донесение, ордер).</summary>
    FactionReport = 4,
}

/// <summary>Категория свидетеля правонарушения.</summary>
public enum WitnessKind
{
    /// <summary>Свидетелей нет.</summary>
    None = 0,

    /// <summary>Случайный гражданский.</summary>
    Civilian = 1,

    /// <summary>Грузчик/докер.</summary>
    Dockworker = 2,

    /// <summary>Охрана станции или патруль.</summary>
    Guard = 3,

    /// <summary>Офицер/представитель администрации.</summary>
    Officer = 4,

    /// <summary>Пилот другого корабля.</summary>
    Pilot = 5,

    /// <summary>Дрон наблюдения.</summary>
    Drone = 6,
}

/// <summary>Место совершения правонарушения.</summary>
public enum LawAreaKind
{
    /// <summary>Интерьер станции (коридоры, бары, технические уровни).</summary>
    StationInterior = 0,

    /// <summary>Док/шлюз станции.</summary>
    StationDock = 1,

    /// <summary>Космос внутри системы.</summary>
    SystemSpace = 2,

    /// <summary>Поверхность планеты.</summary>
    PlanetSurface = 3,

    /// <summary>Поселение (племя, город, купол, летающий город).</summary>
    Settlement = 4,

    /// <summary>Глубокий космос вне юрисдикции (укрытие, аномалия, пустота).</summary>
    DeepSpace = 5,
}

/// <summary>Тип юрисдикции: определяет строгость закона и способы сброса розыска.</summary>
public enum LawJurisdictionKind
{
    /// <summary>Столичные/центральные миры: строгий закон, много камер и патрулей.</summary>
    CoreWorld = 0,

    /// <summary>Корпоративная территория: закон через контракты и службу безопасности.</summary>
    Corporate = 1,

    /// <summary>Фронтир: закон есть, но медленный и договороспособный.</summary>
    Frontier = 2,

    /// <summary>Пиратская гавань: свои правила, часть преступлений не считается преступлением.</summary>
    PirateHaven = 3,

    /// <summary>Беззаконие: розыск почти не ведётся.</summary>
    Lawless = 4,

    /// <summary>Карантинная зона: досмотры и сканирование усилены.</summary>
    Quarantine = 5,
}

/// <summary>Флаги реакции правоохранительной системы на текущий уровень розыска.</summary>
[System.Flags]
public enum WantedResponseFlags
{
    /// <summary>Реакции нет.</summary>
    None = 0,

    /// <summary>Патрули сканируют корабль/игрока.</summary>
    PatrolScan = 1,

    /// <summary>Охрана/патруль выходит на связь и требует объяснений.</summary>
    Hail = 2,

    /// <summary>Назначается штраф.</summary>
    Fine = 4,

    /// <summary>Начинается погоня.</summary>
    Pursuit = 8,

    /// <summary>Конфискация груза/имущества.</summary>
    Confiscation = 16,

    /// <summary>Задержание и тюрьма.</summary>
    Arrest = 32,

    /// <summary>Огонь без предупреждения.</summary>
    LethalForce = 64,
}

/// <summary>Способ сброса розыска.</summary>
public enum WantedResetMethod
{
    /// <summary>Естественное затухание во времени.</summary>
    Time = 0,

    /// <summary>Укрытие в тихом месте (глубокий космос, схрон, дальняя станция).</summary>
    Hideout = 1,

    /// <summary>Взятка должностному лицу/патрулю.</summary>
    Bribe = 2,

    /// <summary>Смена транспондера (новая личность корабля).</summary>
    TransponderSwap = 3,

    /// <summary>Уход во фронтир/пиратские/беззаконные системы.</summary>
    FrontierExit = 4,

    /// <summary>Отбывание срока в тюрьме.</summary>
    PrisonSentence = 5,

    /// <summary>Амнистия у фракции с высокой репутацией.</summary>
    Amnesty = 6,
}

/// <summary>Итог попытки сбросить розыск.</summary>
public enum WantedResetStatus
{
    /// <summary>Розыск сброшен.</summary>
    Applied = 0,

    /// <summary>Условия не выполнены (нельзя применить способ).</summary>
    Rejected = 1,

    /// <summary>Попытка выполнена, но провалилась (риск реализован).</summary>
    Failed = 2,

    /// <summary>Способ на кулдауне.</summary>
    Cooldown = 3,

    /// <summary>Не хватает кредитов.</summary>
    NotEnoughCredits = 4,

    /// <summary>Нет оснований: розыск уже сброшен или амнистия недоступна.</summary>
    NotEligible = 5,
}

/// <summary>Тип станционного инцидента для правил «выстрел → паника/штраф/охрана».</summary>
public enum StationIncidentKind
{
    /// <summary>Выстрел/разряд оружия на станции.</summary>
    WeaponDischarged = 0,

    /// <summary>Попадание в NPC.</summary>
    NpcHit = 1,

    /// <summary>Убийство NPC.</summary>
    NpcKilled = 2,

    /// <summary>Повреждение имущества станции.</summary>
    PropertyDamage = 3,

    /// <summary>Найден запрещённый товар.</summary>
    ContrabandFound = 4,

    /// <summary>Нападение на охрану.</summary>
    GuardAssault = 5,

    /// <summary>Несанкционированная стыковка/шлюз.</summary>
    UnauthorizedDocking = 6,
}

/// <summary>Состояние заключения игрока.</summary>
public enum PrisonStatus
{
    /// <summary>На свободе.</summary>
    Free = 0,

    /// <summary>Под стражей до истечения срока.</summary>
    Detained = 1,

    /// <summary>Сбежал (срок не отбыт, розыск усилен).</summary>
    Escaped = 2,

    /// <summary>Освобождён после отбытия срока.</summary>
    Released = 3,
}

/// <summary>Статус записи инцидента в системе розыска.</summary>
public enum WantedIncidentStatus
{
    /// <summary>Инцидент записан и повысил розыск.</summary>
    Recorded = 0,

    /// <summary>Инцидент проигнорирован юрисдикцией (нет свидетелей/камер, беззаконие).</summary>
    Suppressed = 1,

    /// <summary>Инцидент записан, но юрисдикция смягчила тяжесть.</summary>
    Mitigated = 2,
}
