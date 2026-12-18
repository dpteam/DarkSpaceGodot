namespace DarkSpace.Core.Simulation;

/// <summary>Тип игровой команды (интента), отправляемой клиентом на исполнение.</summary>
public enum CommandType
{
    /// <summary>Задать вектор тяги корабля.</summary>
    Move,

    /// <summary>Управлять ориентацией корабля (тангаж/рыскание/крен).</summary>
    Rotate,

    /// <summary>Назначить целевую планету в текущей системе.</summary>
    SetTarget,

    /// <summary>Стыковаться с целевой планетой (посадка), если корабль в радиусе.</summary>
    Dock,

    /// <summary>Стыковаться с космической станцией системы, если корабль в радиусе.</summary>
    DockStation,

    /// <summary>Купить товар на рынке станции (требует стыковки).</summary>
    BuyCommodity,

    /// <summary>Продать товар на рынке станции (требует стыковки).</summary>
    SellCommodity,

    /// <summary>Совершить прыжок через чёрную дыру в другую галактику.</summary>
    Jump,

    /// <summary>Купить предмет.</summary>
    BuyItem,

    /// <summary>Продать предмет.</summary>
    SellItem,

    /// <summary>Отправить сообщение в чат.</summary>
    Chat,

    /// <summary>Загрузить встроенную прошивку в бортовой ПК «Архитектор-16».</summary>
    ComputerLoad,

    /// <summary>Перезапустить загруженную прошивку бортового ПК.</summary>
    ComputerRun,

    /// <summary>Остановить бортовой ПК.</summary>
    ComputerStop,

    /// <summary>Включить или выключить детерминированный суперкруиз.</summary>
    SetSupercruise,

    /// <summary>Взлететь с поверхности планеты (из фазы Landed).</summary>
    TakeOff,

    /// <summary>Принять контракт с доски станции по абсолютному индексу предложения.</summary>
    AcceptMission,

    /// <summary>Расторгнуть активный контракт на станции.</summary>
    AbandonMission,

    /// <summary>Заправить корабль на станции до полного бака.</summary>
    Refuel,

    /// <summary>Запустить следующую смену («Ещё рейс») после закрытия «Полётного листа».</summary>
    NextRun,

    /// <summary>Досрочно прервать активную смену (статус Abandoned).</summary>
    AbandonRun,

    /// <summary>Включить или отменить детерминированную автонавигацию к выбранной цели.</summary>
    SetAutoNavigate,

    /// <summary>Запустить зарядку или отменить зарядку внутрисистемного гиперпривода «Каскадёр».</summary>
    SetCascadeDrive,

    /// <summary>Заказать позицию в буфете станции «здесь» или «с собой» (требует стыковки).</summary>
    BarOrder,

    /// <summary>Выйти на поверхность, вернуться в корабль или использовать снаряжение вылазки.</summary>
    Expedition,

    /// <summary>Передать управление движением на поверхности.</summary>
    SurfaceMove,

    /// <summary>Передать клавишу в телетерминал бортового ПК (печатный ASCII или служебный код).</summary>
    ComputerKey,

    /// <summary>Отстыковаться от станции и начать свободный полёт из дока.</summary>
    UndockStation,
}
