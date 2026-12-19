namespace DarkSpace.Core.Station.Terminals;

/// <summary>
/// Действие интерактивного терминала/ПК в хабе станции.
/// </summary>
/// <remarks>
/// Значения стабильны: они попадают в идентификаторы интерактивов и в подсказки HUD,
/// поэтому переименование сломает сохранённые маршруты и тесты совместимости.
/// </remarks>
public enum HubTerminalAction
{
    /// <summary>Справочный киоск: факты о станции, правила и советы.</summary>
    Info,

    /// <summary>Банк/ATM: баланс, курсы и обмен валют (открывает существующую панель обмена).</summary>
    Bank,

    /// <summary>Доска вакансий и контрактов (открывает существующую доску контрактов).</summary>
    MissionBoard,

    /// <summary>Расписание рейсов: прилёты, отправления и статус шлюзов.</summary>
    FlightSchedule,

    /// <summary>Диагностика станции: подсистемы, жизнеобеспечение и сеть.</summary>
    Diagnostics,

    /// <summary>Новости/Галнет (открывает существующую читалку инопланетных СМИ).</summary>
    Media,

    /// <summary>Вендинг: снек-блоки и напитки за кредиты.</summary>
    Vending,

    /// <summary>Реестр кораблей: приписка, класс и экипаж.</summary>
    ShipRegistry,

    /// <summary>Навигация/карта станции (открывает существующую карту мега-хаба).</summary>
    NavigationMap,

    /// <summary>Профиль пилота: позывной, коды доступа и настройки.</summary>
    Profile,

    /// <summary>Терминал питомцев: питомник, уход и вакансии смотрителя.</summary>
    Pets,
}

/// <summary>
/// Зона хаба, к которой крепится корпус терминала.
/// </summary>
public enum HubTerminalZone
{
    /// <summary>Центральный зал ожидания.</summary>
    Concourse,

    /// <summary>Зал шлюза «ШЛЮЗ 3».</summary>
    GateHall,
}

/// <summary>
/// Требования станции, без которых терминал не показывается игроку.
/// </summary>
[System.Flags]
public enum HubTerminalRequirement
{
    /// <summary>Особых требований нет.</summary>
    None = 0,

    /// <summary>Нужен банковский узел/ATM.</summary>
    Banking = 1 << 0,

    /// <summary>Нужен вендинговый автомат.</summary>
    Vending = 1 << 1,

    /// <summary>Нужен питомник или передержка.</summary>
    Pets = 1 << 2,

    /// <summary>Нужен корабельный реестр.</summary>
    ShipRegistry = 1 << 3,

    /// <summary>Нужен доступ к Галнету.</summary>
    Galnet = 1 << 4,
}