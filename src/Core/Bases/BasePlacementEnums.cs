namespace DarkSpace.Core.Bases;

/// <summary>Поворот модуля на сетке участка (по часовой стрелке, шаг 90°).</summary>
public enum BaseRotation
{
    /// <summary>Без поворота.</summary>
    Deg0 = 0,

    /// <summary>Поворот на 90° по часовой стрелке.</summary>
    Deg90 = 1,

    /// <summary>Поворот на 180°.</summary>
    Deg180 = 2,

    /// <summary>Поворот на 270° по часовой стрелке.</summary>
    Deg270 = 3,
}

/// <summary>Режим редактора базы в панели строительства.</summary>
public enum BasePlacementMode
{
    /// <summary>Постройка нового модуля (призрак на сетке).</summary>
    Build = 0,

    /// <summary>Снос выбранного модуля.</summary>
    Demolish = 1,

    /// <summary>Апгрейд выбранного модуля до следующего тира.</summary>
    Upgrade = 2,
}

/// <summary>Код причины отказа или успеха размещения модуля.</summary>
public enum BasePlacementErrorCode
{
    /// <summary>Операция выполнена.</summary>
    None = 0,

    /// <summary>Некорректный параметр размещения.</summary>
    InvalidParameter,

    /// <summary>Неизвестный поворот.</summary>
    InvalidRotation,

    /// <summary>Слот/якорь вне диапазона участка.</summary>
    SlotOutOfRange,

    /// <summary>Слот пуст.</summary>
    SlotEmpty,

    /// <summary>Слот занят модулем.</summary>
    SlotOccupied,

    /// <summary>Неизвестный модуль или тир.</summary>
    UnknownModule,

    /// <summary>На площадке строить нельзя.</summary>
    SiteNotAllowed,

    /// <summary>Модуль несовместим с площадкой.</summary>
    ModuleIncompatible,

    /// <summary>Достигнут лимит модулей этого типа на базе.</summary>
    ModuleLimitReached,

    /// <summary>Очередь строительства заполнена.</summary>
    QueueFull,

    /// <summary>Не хватает ресурсов на складе.</summary>
    InsufficientResources,

    /// <summary>Футпринт выходит за границы сетки участка.</summary>
    OutOfBounds,

    /// <summary>Клетки футпринта заняты другим модулем.</summary>
    Collision,

    /// <summary>Уклон грунта превышает допуск модуля.</summary>
    SlopeTooSteep,

    /// <summary>Нет энергетической связи с работающим генератором.</summary>
    NoPowerLink,

    /// <summary>Нет связи с источником кислорода/жизнеобеспечения.</summary>
    NoOxygenLink,

    /// <summary>Модуль занят стройкой или апгрейдом.</summary>
    Busy,

    /// <summary>Модуль разрушен.</summary>
    ModuleDestroyed,

    /// <summary>Модуль уже максимального тира.</summary>
    MaxTierReached,
}