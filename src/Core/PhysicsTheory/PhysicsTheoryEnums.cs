namespace DarkSpace.Core.PhysicsTheory;

/// <summary>Ветка древа исследований «Струнная физика».</summary>
public enum TheoryBranch
{
    /// <summary>Базовые струнные теории и их математический фундамент.</summary>
    Strings = 0,

    /// <summary>Суперструны, суперсимметрия и компактификация лишних измерений.</summary>
    Superstrings = 1,

    /// <summary>М-теория, браны и D-браны.</summary>
    MTheory = 2,

    /// <summary>Голографический принцип и голографические проекции.</summary>
    Holography = 3,

    /// <summary>Квантовая гравитация и её инженерные приложения.</summary>
    QuantumGravity = 4,
}

/// <summary>Игровые объекты, с которыми теория связана лорно и механически.</summary>
[Flags]
public enum TheoryLinkTarget
{
    /// <summary>Связей нет.</summary>
    None = 0,

    /// <summary>Чёрные дыры: горизонт, тень, термодинамика.</summary>
    BlackHole = 1 << 0,

    /// <summary>Червоточины и стабилизация горловины.</summary>
    Wormhole = 1 << 1,

    /// <summary>Пространственные аномалии и искажения метрики.</summary>
    Anomaly = 1 << 2,

    /// <summary>Браны и D-браны как объекты и источники полей.</summary>
    Brane = 1 << 3,

    /// <summary>Планеты-сироты (планемо) и дрейфующие тела.</summary>
    Planemo = 1 << 4,

    /// <summary>Двигатели и силовые установки.</summary>
    Engine = 1 << 5,

    /// <summary>Сканеры и приборы наблюдения.</summary>
    Scanner = 1 << 6,

    /// <summary>Мегаструктуры и крупные инженерные проекты.</summary>
    Megastructure = 1 << 7,
}

/// <summary>Флаги эффектов, которые открывают узлы древа «Струнная физика».</summary>
/// <remarks>
/// Флаги — только данные для будущих систем. Phase 0 не подключает их к
/// <c>WorldSimulation</c>, двигателям, щитам или снимку мира.
/// </remarks>
[Flags]
public enum TheoryEffectFlags
{
    /// <summary>Эффектов нет.</summary>
    None = 0,

    /// <summary>Частичный обман скорости света: ускорение пути без снятия предела.</summary>
    PartialLightSpeedCheat = 1 << 0,

    /// <summary>«Взлом физики»: снятие светового предела в игровой модели путешествий.</summary>
    PhysicsHack = 1 << 1,

    /// <summary>Гравитационный щит: ослабление внешней гравитации.</summary>
    GravityShield = 1 << 2,

    /// <summary>Приливный щит: ослабление приливных напряжений на корпусе.</summary>
    TidalShield = 1 << 3,

    /// <summary>Стабилизация горловины червоточины.</summary>
    WormholeStabilization = 1 << 4,

    /// <summary>Новые сканеры: струнные и брановые сенсоры.</summary>
    ScannerUpgrade = 1 << 5,

    /// <summary>Новые двигатели на струнных и брановых принципах.</summary>
    EngineUpgrade = 1 << 6,

    /// <summary>Мегаструктуры: крупные объекты, удерживаемые струнными полями.</summary>
    Megastructure = 1 << 7,

    /// <summary>Понимание браны как протяжённого объекта.</summary>
    BraneUnderstanding = 1 << 8,

    /// <summary>Понимание пространства Калаби—Яу и компактификации.</summary>
    CalabiYauUnderstanding = 1 << 9,

    /// <summary>Голографическое понимание: информация на границе объёма.</summary>
    HolographicInsight = 1 << 10,

    /// <summary>Единое поле: согласованный предел всех взаимодействий.</summary>
    UnifiedField = 1 << 11,
}

/// <summary>Уровень риска исследования или лабораторной работы.</summary>
public enum TheoryRiskLevel
{
    /// <summary>Риска нет.</summary>
    None = 0,

    /// <summary>Низкий риск: потери данных и мелкие сбои.</summary>
    Low = 1,

    /// <summary>Умеренный риск: травмы оборудования и аварии средней тяжести.</summary>
    Moderate = 2,

    /// <summary>Высокий риск: разрушение модуля и аномальные выбросы.</summary>
    High = 3,

    /// <summary>Экстремальный риск: потеря станции или локальный разрыв метрики.</summary>
    Extreme = 4,
}

/// <summary>Причина отказа при разблокировке узла древа исследований.</summary>
public enum TheoryUnlockFailure
{
    /// <summary>Отказа нет — узел разблокирован.</summary>
    None = 0,

    /// <summary>Узел с таким идентификатором отсутствует.</summary>
    UnknownNode = 1,

    /// <summary>Узел уже разблокирован.</summary>
    AlreadyUnlocked = 2,

    /// <summary>Не выполнены пререквизиты-узлы.</summary>
    PrerequisiteMissing = 3,

    /// <summary>Недостаточный уровень понимания связанной теории.</summary>
    UnderstandingTooLow = 4,

    /// <summary>Недостаточно кредитов.</summary>
    InsufficientCredits = 5,

    /// <summary>Недостаточно научных данных.</summary>
    InsufficientData = 6,

    /// <summary>Недостаточно артефактов.</summary>
    InsufficientArtifacts = 7,

    /// <summary>Недостаточно игрового времени на исследование.</summary>
    InsufficientTime = 8,
}

/// <summary>Вид научной лаборатории или мини-игры.</summary>
public enum TheoryLabKind
{
    /// <summary>Визуализация пространства Калаби—Яу.</summary>
    CalabiYauVisualization = 0,

    /// <summary>Струнный резонатор: настройка мод и резонанса.</summary>
    StringResonator = 1,

    /// <summary>Настройка браны и D-браны.</summary>
    BraneTuning = 2,

    /// <summary>Калибровка группы E₈.</summary>
    E8Calibration = 3,

    /// <summary>Подбор суперсимметричных пар.</summary>
    SupersymmetricPairs = 4,

    /// <summary>Голографическая проекция границы на объём.</summary>
    HolographicProjection = 5,
}