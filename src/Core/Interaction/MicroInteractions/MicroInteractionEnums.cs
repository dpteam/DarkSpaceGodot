namespace DarkSpace.Core.Interaction.MicroInteractions;

/// <summary>Где живёт микро-взаимодействие: станция, корабль или поверхность планеты.</summary>
public enum MicroInteractionContext
{
    /// <summary>Станция и её общие отсеки.</summary>
    Station = 0,

    /// <summary>Корабль: кокпит, кубрик, шлюз, трюм.</summary>
    Ship = 1,

    /// <summary>Поверхность планеты и площадка вокруг корабля.</summary>
    Surface = 2,
}

/// <summary>Как игрок активирует мелочь: нажатие, стук, посадка, взгляд или пассивная близость.</summary>
public enum MicroInteractionTriggerKind
{
    /// <summary>Обычное действие «использовать» по клавише взаимодействия.</summary>
    Interact = 0,

    /// <summary>Стук/звонок: короткое нажатие без удержания.</summary>
    Knock = 1,

    /// <summary>Присесть/сесть на предмет.</summary>
    Sit = 2,

    /// <summary>Задержать взгляд на объекте, не меняя позицию игрока.</summary>
    Gaze = 3,

    /// <summary>Подсказка появляется от близости; активация всё равно требует подтверждения.</summary>
    Proximity = 4,
}

/// <summary>Частота повторения микро-взаимодействия.</summary>
public enum MicroInteractionFrequency
{
    /// <summary>Повторяемо; ограничение задаёт только кулдаун.</summary>
    Repeatable = 0,

    /// <summary>Один раз за визит (визит открывает вызывающий слой через <c>BeginVisit</c>).</summary>
    OncePerVisit = 1,

    /// <summary>Один раз на сохранение/мир — навсегда.</summary>
    OneShot = 2,
}

/// <summary>Причина отказа микро-взаимодействия.</summary>
public enum MicroInteractionDenialReason
{
    /// <summary>Отказа нет: действие выполнено.</summary>
    None = 0,

    /// <summary>Идентификатор не найден в каталоге.</summary>
    UnknownInteraction = 1,

    /// <summary>Действие принадлежит другому контексту (станция/корабль/поверхность).</summary>
    WrongContext = 2,

    /// <summary>Некорректные входные данные: пустой id, NaN/бесконечность или отрицательная дистанция.</summary>
    InvalidInput = 3,

    /// <summary>Цель вне радиуса взаимодействия.</summary>
    TooFar = 4,

    /// <summary>Кулдаун ещё не истёк.</summary>
    Cooldown = 5,

    /// <summary>Действие уже выполнено в текущем визите.</summary>
    UsedThisVisit = 6,

    /// <summary>Одноразовое действие уже израсходовано.</summary>
    AlreadyUsed = 7,
}

/// <summary>Доступность подсказки о микро-взаимодействии.</summary>
public enum MicroInteractionHintAvailability
{
    /// <summary>Действие доступно прямо сейчас.</summary>
    Ready = 0,

    /// <summary>Действие на кулдауне.</summary>
    CoolingDown = 1,

    /// <summary>Действие уже сделано в текущем визите.</summary>
    UsedThisVisit = 2,

    /// <summary>Одноразовое действие уже израсходовано навсегда.</summary>
    AlreadyUsed = 3,
}

/// <summary>Результат загрузки JSON-состояния микро-взаимодействий.</summary>
public enum MicroInteractionStateLoadStatus
{
    /// <summary>Состояние загружено без исправлений.</summary>
    Ok = 0,

    /// <summary>JSON пуст — создано новое состояние.</summary>
    Empty = 1,

    /// <summary>JSON повреждён — создано новое состояние.</summary>
    Corrupt = 2,

    /// <summary>Состояние загружено, но поля пришлось клампить или чистить.</summary>
    Repaired = 3,
}

/// <summary>Вид крошечной награды за микро-взаимодействие.</summary>
public enum MicroRewardKind
{
    /// <summary>Награды нет, только текст.</summary>
    None = 0,

    /// <summary>Атмосферная строка без механики.</summary>
    Flavor = 1,

    /// <summary>Подсказка/ориентир для игрока.</summary>
    Insight = 2,

    /// <summary>Настроение/уют: аддитивный счётчик в состоянии модуля.</summary>
    Mood = 3,

    /// <summary>Социальный отклик: флаг для чата, репутации или дневника.</summary>
    Social = 4,

    /// <summary>Косметика: наклейка, пятно, подпись; хранится как стабильный id.</summary>
    Cosmetic = 5,

    /// <summary>Расходник: интент для инвентаря, ядро его не мутирует.</summary>
    Consumable = 6,

    /// <summary>Коллекционный предмет/диковинка; интент для слоя коллекций.</summary>
    Curio = 7,
}