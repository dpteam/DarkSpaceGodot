namespace DarkSpace.Core.Combat;

/// <summary>Энергетическая шина корабля (распределение пипсов как в Elite).</summary>
public enum PowerBus
{
    /// <summary>Двигатели: запас энергии РСУ/двигателей, уклонение и нагрузка двигателя.</summary>
    Eng = 0,

    /// <summary>Системы: щиты, захват цели и ECM.</summary>
    Sys = 1,

    /// <summary>Оружие: капаситор лазеров и пусковых установок.</summary>
    Wep = 2,
}

/// <summary>Сектор (дуга) щита корабля.</summary>
/// <remarks>
/// У кораблей с тремя секторами (<see cref="ShipCombatProfile.ShieldArcCount"/>=3) сектор
/// <see cref="Port"/> обозначает объединённый борт, а <see cref="Starboard"/> приводится к нему.
/// </remarks>
public enum ShieldArc
{
    /// <summary>Носовой сектор.</summary>
    Fore = 0,

    /// <summary>Кормовой сектор.</summary>
    Aft = 1,

    /// <summary>Левый борт (или объединённый борт для трёхсекторной схемы).</summary>
    Port = 2,

    /// <summary>Правый борт (для четырёхсекторной схемы).</summary>
    Starboard = 3,
}

/// <summary>Тип корабельного оружия.</summary>
public enum WeaponKind
{
    /// <summary>Импульсный лазер: одиночный выстрел с кулдауном, энергией и теплом.</summary>
    PulseLaser = 0,

    /// <summary>Луч: непрерывный урон, расход энергии и тепла в секунду.</summary>
    BeamLaser = 1,

    /// <summary>Пусковая установка ракет: запуск по захваченной цели с боезапасом.</summary>
    MissileLauncher = 2,
}

/// <summary>Тип урона боевого заряда.</summary>
public enum DamageKind
{
    /// <summary>Тепловой/лазерный урон.</summary>
    Thermal = 0,

    /// <summary>Взрывной урон ракет (сильнее проходит сквозь щит).</summary>
    Explosive = 1,
}

/// <summary>Фракция-владелец боевого профиля (лор Dark Space).</summary>
public enum CombatFaction
{
    /// <summary>Орден Хранителей — религиозные фанатики, хранители Мануалов.</summary>
    OrderOfKeepers = 0,

    /// <summary>Синдикат Пустоты — торговцы и контрабандисты.</summary>
    VoidSyndicate = 1,

    /// <summary>Свободные Кланы (пираты) — анархисты с «добровольной десятиной».</summary>
    FreeClans = 2,

    /// <summary>Архитектор и его бортовые системы «Архитектор-16» / «Око Архитектора».</summary>
    Architect = 3,
}

/// <summary>Тип команды боевой подсистемы корабля.</summary>
public enum CombatCommandKind
{
    /// <summary>Распределить пипсы энергии по шинам ENG/SYS/WEP.</summary>
    SetPowerDistribution = 0,

    /// <summary>Выстрелить из оружия (или переключить луч).</summary>
    FireWeapon = 1,

    /// <summary>Запустить ракету по захваченной цели.</summary>
    LaunchMissile = 2,

    /// <summary>Переключить ECM/контрмеры.</summary>
    ToggleEcm = 3,

    /// <summary>Выбрать цель (0 — снять цель).</summary>
    Aim = 4,
}

/// <summary>Причина отказа команды боевой подсистемы.</summary>
public enum CombatRejectReason
{
    /// <summary>Команда принята.</summary>
    None = 0,

    /// <summary>Некорректная команда.</summary>
    InvalidCommand = 1,

    /// <summary>Недопустимое распределение пипсов.</summary>
    InvalidPowerDistribution = 2,

    /// <summary>Неверный индекс оружия.</summary>
    InvalidWeaponIndex = 3,

    /// <summary>Оружие не того типа для данной команды.</summary>
    WrongWeaponType = 4,

    /// <summary>Цель не выбрана.</summary>
    NoTarget = 5,

    /// <summary>Недопустимый идентификатор цели.</summary>
    InvalidTarget = 6,

    /// <summary>Корабль уничтожен.</summary>
    ShipDestroyed = 7,

    /// <summary>Перегрев: оружие заблокировано до окончания блокировки.</summary>
    Overheated = 8,

    /// <summary>Оружие ещё перезаряжается.</summary>
    Cooldown = 9,

    /// <summary>Недостаточно энергии на шине WEP.</summary>
    NoEnergy = 10,

    /// <summary>Закончился боезапас.</summary>
    NoAmmo = 11,

    /// <summary>Цель вне сектора обстрела.</summary>
    OutsideFiringArc = 12,

    /// <summary>Цель слишком близко.</summary>
    TooClose = 13,

    /// <summary>Цель за пределами дальности.</summary>
    OutOfRange = 14,

    /// <summary>Нет захвата цели для ракетного пуска.</summary>
    NoLock = 15,

    /// <summary>Цель глушит захват (активен ECM).</summary>
    TargetJammed = 16,

    /// <summary>Нет зарядов контрмер.</summary>
    NoEcmCharges = 17,

    /// <summary>ECM ещё перезаряжается.</summary>
    EcmCooldown = 18,
}

/// <summary>Тип события боевого шага.</summary>
public enum CombatEventType
{
    /// <summary>Цель выбрана или снята.</summary>
    Aimed = 0,

    /// <summary>Распределение энергии изменено.</summary>
    PowerDistributionChanged = 1,

    /// <summary>Оружие выстрелило (импульс или старт луча).</summary>
    WeaponFired = 2,

    /// <summary>Луч включён.</summary>
    BeamStarted = 3,

    /// <summary>Луч выключен или прерван.</summary>
    BeamStopped = 4,

    /// <summary>Попадание оружия (сформирован пакет урона).</summary>
    WeaponHit = 5,

    /// <summary>Промах оружия.</summary>
    WeaponMissed = 6,

    /// <summary>Захват цели получен.</summary>
    LockAcquired = 7,

    /// <summary>Захват цели потерян.</summary>
    LockLost = 8,

    /// <summary>Ракета запущена.</summary>
    MissileLaunched = 9,

    /// <summary>Ракета попала (сформирован пакет урона).</summary>
    MissileHit = 10,

    /// <summary>Ракета промахнулась или была сорвана.</summary>
    MissileEvaded = 11,

    /// <summary>ECM/контрмеры активированы.</summary>
    EcmActivated = 12,

    /// <summary>ECM/контрмеры выключены или истекли.</summary>
    EcmDeactivated = 13,

    /// <summary>Щит сектора поглотил часть урона.</summary>
    ShieldHit = 14,

    /// <summary>Щит сектора пробит (опустился до нуля).</summary>
    ShieldDepleted = 15,

    /// <summary>Щит сектора восстановлен полностью.</summary>
    ShieldRestored = 16,

    /// <summary>Урон прошёл в корпус.</summary>
    HullHit = 17,

    /// <summary>Корабль уничтожен.</summary>
    ShipDestroyed = 18,

    /// <summary>Сработал перегрев и блокировка оружия.</summary>
    Overheated = 19,

    /// <summary>Блокировка после перегрева снята.</summary>
    OverheatEnded = 20,
}
