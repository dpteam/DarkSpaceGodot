namespace DarkSpace.Core.Shipyard;

/// <summary>Категория посадочного модуля корабля.</summary>
public enum ShipModuleCategory
{
    /// <summary>Корпус/шасси: задаёт класс, слоты, бюджеты и базовые ТТХ.</summary>
    Hull,

    /// <summary>Кабина: масса, броня, обзор/уклонение, дальность захвата.</summary>
    Cabin,

    /// <summary>Двигатель: тяга, скорость истечения, предельная скорость.</summary>
    Engine,

    /// <summary>Крылья: манёвренность, скорость, устойчивость.</summary>
    Wings,

    /// <summary>Навесное оборудование в универсальный слот.</summary>
    Utility,
}

/// <summary>Тип навесного оборудования.</summary>
public enum UtilityKind
{
    /// <summary>Грузовой контейнер: увеличивает трюм.</summary>
    Cargo,

    /// <summary>Подвесной топливный бак: увеличивает запас топлива.</summary>
    FuelTank,

    /// <summary>Сканер: дальность и скорость захвата цели.</summary>
    Scanner,

    /// <summary>Щитовой эмиттер: ёмкость и регенерация щитов.</summary>
    Shield,

    /// <summary>Оружейный модуль: добавляет оружейное гнездо в боевой профиль.</summary>
    Weapon,

    /// <summary>Буксирный захват.</summary>
    Tug,

    /// <summary>Буровая навеска.</summary>
    Drill,
}

/// <summary>Битовая маска допустимых типов навесного оборудования на корпусе.</summary>
[Flags]
public enum UtilityKindMask
{
    /// <summary>Нет допустимых типов.</summary>
    None = 0,

    /// <summary>Грузовые контейнеры.</summary>
    Cargo = 1 << 0,

    /// <summary>Топливные баки.</summary>
    FuelTank = 1 << 1,

    /// <summary>Сканеры.</summary>
    Scanner = 1 << 2,

    /// <summary>Щитовые эмиттеры.</summary>
    Shield = 1 << 3,

    /// <summary>Оружейные модули.</summary>
    Weapon = 1 << 4,

    /// <summary>Буксирные захваты.</summary>
    Tug = 1 << 5,

    /// <summary>Буровые навески.</summary>
    Drill = 1 << 6,

    /// <summary>Все типы навесного оборудования.</summary>
    All = Cargo | FuelTank | Scanner | Shield | Weapon | Tug | Drill,
}

/// <summary>Код ошибки или предупреждения редактора кораблей.</summary>
public enum ShipyardIssueCode
{
    /// <summary>Операция успешна, замечаний нет.</summary>
    None,

    /// <summary>Модуль с указанным идентификатором не найден.</summary>
    UnknownModule,

    /// <summary>Обязательный модуль слота не выбран.</summary>
    MissingModule,

    /// <summary>Модуль относится к другой категории.</summary>
    WrongModuleCategory,

    /// <summary>Модуль несовместим с выбранным корпусом.</summary>
    IncompatibleWithHull,

    /// <summary>Тип навесного оборудования не разрешён для корпуса.</summary>
    UtilityNotAllowed,

    /// <summary>Превышено число слотов навесного оборудования.</summary>
    UtilitySlotLimitExceeded,

    /// <summary>Сухая масса превышает бюджет корпуса.</summary>
    DryMassBudgetExceeded,

    /// <summary>Итоговая стоимость превышает бюджет корпуса.</summary>
    CostBudgetExceeded,

    /// <summary>Палитра окраски не найдена.</summary>
    UnknownPalette,

    /// <summary>Индекс цвета вне диапазона палитры.</summary>
    PaletteIndexOutOfRange,

    /// <summary>Эмблема/глиф не найдены.</summary>
    UnknownEmblem,

    /// <summary>Некорректная прочность корпуса.</summary>
    InvalidCondition,

    /// <summary>Индекс навесного модуля вне диапазона.</summary>
    InvalidUtilityIndex,

    /// <summary>Некорректный аргумент операции.</summary>
    InvalidArgument,

    /// <summary>Предупреждение: сухая масса близка к пределу корпуса.</summary>
    Overweight,

    /// <summary>Предупреждение: стартовое ускорение ниже рекомендуемого.</summary>
    ThrustDeficit,

    /// <summary>Предупреждение: манёвренность ниже рекомендуемой.</summary>
    ManeuverDeficit,

    /// <summary>Предупреждение: перекос компоновки нос/корма.</summary>
    LayoutImbalance,
}
