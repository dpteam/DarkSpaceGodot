namespace DarkSpace.Core.Wonders;

/// <summary>Пространство, к которому относится маленькое чудо.</summary>
public enum SmallWonderRealm
{
    /// <summary>Космос, орбита, полёт и карта системы.</summary>
    Space = 0,

    /// <summary>Станция, хаб и его жители.</summary>
    Station = 1,

    /// <summary>Посадка, поверхность планеты и вылазка.</summary>
    Surface = 2,
}

/// <summary>Редкость маленького чуда; задаёт вес при выборе на площадке.</summary>
public enum SmallWonderRarity
{
    /// <summary>Обычное чудо.</summary>
    Common = 0,

    /// <summary>Необычное чудо.</summary>
    Uncommon = 1,

    /// <summary>Редкое чудо.</summary>
    Rare = 2,

    /// <summary>Легендарное чудо.</summary>
    Legendary = 3,
}

/// <summary>Способ, которым игрок может обнаружить маленькое чудо.</summary>
public enum SmallWonderTriggerKind
{
    /// <summary>Автоматически срабатывает рядом с точкой интереса (с учётом выдержки).</summary>
    Proximity = 0,

    /// <summary>Требует явного сканирования в радиусе точки интереса.</summary>
    Scan = 1,

    /// <summary>Событие-наблюдение: хост сообщает о нём явно, позиция не важна.</summary>
    Observation = 2,
}

/// <summary>Вид награды за маленькое чудо. Награды только данные: никаких сцен, загрузок и телепортов.</summary>
public enum SmallWonderRewardKind
{
    /// <summary>Запись в журнале наблюдений.</summary>
    JournalNote = 0,

    /// <summary>Короткий фрагмент лора или подсказка.</summary>
    LoreFragment = 1,

    /// <summary>Косметическая отметка (цвет, блик, запись в коллекции).</summary>
    Cosmetic = 2,

    /// <summary>Коллекционная карточка «Эхо пилотов» / кадр наблюдения.</summary>
    CollectorCard = 3,

    /// <summary>Токен-сувенир для инвентаря или коллекции; без боевых характеристик.</summary>
    ItemToken = 4,

    /// <summary>Навигационная подсказка-текст.</summary>
    NavigationHint = 5,
}

/// <summary>Исход попытки запустить маленькое чудо.</summary>
public enum SmallWonderTriggerOutcome
{
    /// <summary>Чудо сработало.</summary>
    Triggered = 0,

    /// <summary>Чудо ещё на кулдауне.</summary>
    OnCooldown = 1,

    /// <summary>Одноразовое чудо уже израсходовано в этом мире.</summary>
    Consumed = 2,

    /// <summary>Показ чудес подавлен (бой, посадка, диалог, панель, «Тихий HUD»).</summary>
    Suppressed = 3,

    /// <summary>Цель вне радиуса срабатывания.</summary>
    OutOfRange = 4,

    /// <summary>Выдержка у точки интереса ещё не набрана.</summary>
    NotReady = 5,

    /// <summary>Чудо не поддерживает запрошенный способ срабатывания.</summary>
    WrongTrigger = 6,

    /// <summary>Чудо не найдено на текущей площадке.</summary>
    NotFound = 7,

    /// <summary>Площадка ещё не загружена.</summary>
    NoSite = 8,

    /// <summary>Игровое время идёт назад относительно журнала.</summary>
    TimeRegression = 9,
}
