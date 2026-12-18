using System;

namespace DarkSpace.Core.Rover;

/// <summary>Апгрейды ровера (битовая маска устанавливаемого оборудования).</summary>
[Flags]
public enum RoverUpgrade
{
    /// <summary>Апгрейдов нет.</summary>
    None = 0,

    /// <summary>Багажник: +8 слотов и +40 кг грузового отсека.</summary>
    CargoRack = 1 << 0,

    /// <summary>Шины повышенной проходимости: сцепление, устойчивость на склоне, меньше износа.</summary>
    Tires = 1 << 1,

    /// <summary>Фары: больше радиус света и меньше расход батареи.</summary>
    Headlights = 1 << 2,

    /// <summary>Буровая навеска: детерминированная добыча ресурсов биома.</summary>
    Drill = 1 << 3,

    /// <summary>Увеличенная батарея: +50 % ёмкости.</summary>
    Battery = 1 << 4,

    /// <summary>Все известные апгрейды.</summary>
    All = CargoRack | Tires | Headlights | Drill | Battery,
}

/// <summary>Текущее состояние (режим) ровера.</summary>
public enum RoverCondition
{
    /// <summary>Ровер исправен и управляется.</summary>
    Normal = 0,

    /// <summary>Батарея разряжена: тяга, фары и бур недоступны до зарядки.</summary>
    Unpowered = 1,

    /// <summary>Ровер застрял: газ впустую, скорость близка к нулю дольше порога.</summary>
    Stuck = 2,

    /// <summary>Ровер опрокинулся на крутом склоне; требуется восстановление.</summary>
    RolledOver = 3,

    /// <summary>Корпус разрушен (прочность 0); требуется ремонт.</summary>
    Wrecked = 4,
}

/// <summary>Код причины отказа или успеха операции ровера.</summary>
public enum RoverErrorCode
{
    /// <summary>Операция выполнена.</summary>
    None = 0,

    /// <summary>Некорректный параметр операции.</summary>
    InvalidParameter,

    /// <summary>Повреждённые или несовместимые данные сохранения.</summary>
    InvalidSaveData,

    /// <summary>Планета не сажается (газовый гигант).</summary>
    NotLandable,

    /// <summary>Не хватает заряда батареи.</summary>
    NoBattery,

    /// <summary>Буровая навеска не установлена.</summary>
    NoDrill,

    /// <summary>Буровая навеска изношена и требует ремонта.</summary>
    DrillBroken,

    /// <summary>Буфер энергии инструмента (бура) пуст.</summary>
    ToolDepleted,

    /// <summary>Бур работает только на стоянке.</summary>
    TooFast,

    /// <summary>Тип ресурса требует более высокий тир бура.</summary>
    TierTooLow,

    /// <summary>В грузовом отсеке нет свободного слота.</summary>
    CargoFull,

    /// <summary>Превышен лимит веса грузового отсека.</summary>
    TooHeavy,

    /// <summary>Показатель уже на максимуме.</summary>
    AlreadyAtMaximum,

    /// <summary>Не передано ни одного ремкомплекта.</summary>
    NoRepairKits,

    /// <summary>Апгрейд уже установлен.</summary>
    AlreadyInstalled,

    /// <summary>Неизвестный или некорректный набор апгрейдов.</summary>
    UnknownUpgrade,

    /// <summary>Ровер опрокинут: действие недоступно до восстановления.</summary>
    RolledOver,

    /// <summary>Корпус разрушен: действие недоступно до ремонта.</summary>
    Wrecked,

    /// <summary>Ровер ещё не выгружен на поверхность планеты.</summary>
    NotDeployed,

    /// <summary>Ровер уже выгружен на поверхность.</summary>
    AlreadyDeployed,

    /// <summary>Операция относится к другой планете, чем та, где находится ровер.</summary>
    WrongPlanet,

    /// <summary>Ровер не в зоне возврата к кораблю (нужно подъехать к площадке).</summary>
    NotAtShip,
}
