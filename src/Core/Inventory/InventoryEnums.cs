namespace DarkSpace.Core.Inventory;

/// <summary>Категория предмета в системе инвентаря и выживания.</summary>
public enum InventoryItemKind
{
    /// <summary>Оружие (в т.ч. базовые id 0–3).</summary>
    Weapon,

    /// <summary>Броня.</summary>
    Armor,

    /// <summary>Модуль корабля.</summary>
    ShipModule,

    /// <summary>Модуль скафандра (конвертор воздуха, фильтр, обогреватель, охладитель).</summary>
    SuitModule,

    /// <summary>Мультитул для добычи, сбора и сканирования.</summary>
    Multitool,

    /// <summary>Добываемый ресурс.</summary>
    Resource,

    /// <summary>Расходник (аптечка, батарея, кислородный картридж и т.п.).</summary>
    Consumable,

    /// <summary>Квестовый предмет: нельзя выбросить, подарить или упаковать.</summary>
    QuestItem,

    /// <summary>Подарочная коробка (хранит содержимое в реестре подарков).</summary>
    GiftBox,

    /// <summary>Реликвия.</summary>
    Relic,
}

/// <summary>Тир инструмента/оружия. Числовое значение — твёрдость/уровень.</summary>
public enum ToolTier
{
    /// <summary>Тир не задан (обычный предмет).</summary>
    None = 0,

    /// <summary>Mk-I — базовый инструмент.</summary>
    MkI = 1,

    /// <summary>Mk-II — бур и твёрдые породы.</summary>
    MkII = 2,

    /// <summary>Mk-III — редкоземы, обсидиан, расширенный скан.</summary>
    MkIII = 3,
}

/// <summary>Режим работы мультитула.</summary>
public enum ToolMode
{
    /// <summary>Режим не выбран.</summary>
    None = 0,

    /// <summary>Добыча породы/руды лазером.</summary>
    Mining = 1,

    /// <summary>Сбор флоры, воды, льда и образцов.</summary>
    Harvest = 2,

    /// <summary>Сканирование узлов и образцов.</summary>
    Scan = 3,

    /// <summary>Бур (нефть, метан, твёрдые породы), доступен с Mk-II.</summary>
    Drill = 4,
}

/// <summary>Тип контейнера/хранилища.</summary>
public enum StorageKind
{
    /// <summary>Личный инвентарь (скафандр + рюкзак).</summary>
    Personal = 0,

    /// <summary>Трюм корабля.</summary>
    ShipHold = 1,

    /// <summary>Трюм ровера.</summary>
    Rover = 2,
}

/// <summary>Код причины отказа или успеха операции инвентаря.</summary>
public enum InventoryErrorCode
{
    /// <summary>Операция выполнена.</summary>
    None = 0,

    /// <summary>Неизвестный идентификатор предмета.</summary>
    UnknownItem,

    /// <summary>Неположительное или некорректное количество.</summary>
    InvalidCount,

    /// <summary>Некорректный параметр операции.</summary>
    InvalidParameter,

    /// <summary>Индекс слота вне диапазона.</summary>
    SlotOutOfRange,

    /// <summary>Слот пуст.</summary>
    EmptySlot,

    /// <summary>В слоте недостаточно предметов.</summary>
    NotEnoughItems,

    /// <summary>Превышен лимит веса контейнера.</summary>
    TooHeavy,

    /// <summary>Нет свободного слота.</summary>
    NoFreeSlot,

    /// <summary>Достигнут лимит стака.</summary>
    StackLimitExceeded,

    /// <summary>Нельзя объединить несовместимые стаки.</summary>
    IncompatibleStack,

    /// <summary>Исходный и целевой слоты совпадают.</summary>
    SameSlot,

    /// <summary>Исходный и целевой контейнеры совпадают.</summary>
    SameContainer,

    /// <summary>Действие запрещено для квестового предмета.</summary>
    QuestItemRestricted,

    /// <summary>Предмет нельзя использовать.</summary>
    ItemNotUsable,

    /// <summary>Предмет нельзя положить в быстрый слот.</summary>
    ItemNotEquippable,

    /// <summary>Индекс быстрого слота вне диапазона 0..3.</summary>
    QuickSlotOutOfRange,

    /// <summary>Режим недоступен для экипированного мультитула.</summary>
    ToolModeUnavailable,

    /// <summary>Мультитул не экипирован.</summary>
    NoToolEquipped,

    /// <summary>Предмет нельзя упаковать в подарок.</summary>
    NotGiftable,

    /// <summary>Подарок пуст (не выбрано содержимое или коробка пуста).</summary>
    GiftEmpty,

    /// <summary>Слишком длинная записка к подарку.</summary>
    GiftNoteTooLong,

    /// <summary>Подарок не помещается в инвентарь.</summary>
    GiftTooLarge,

    /// <summary>В слоте нет подарочной коробки.</summary>
    NotGiftBox,

    /// <summary>У получателя не хватает места для подарка.</summary>
    RecipientInventoryFull,

    /// <summary>Нельзя подарить подарок самому себе.</summary>
    CannotGiftToSelf,

    /// <summary>Содержимое подарочной коробки отсутствует в реестре.</summary>
    GiftContentsMissing,

    /// <summary>Неизвестный рецепт крафта.</summary>
    UnknownRecipe,

    /// <summary>Не хватает ингредиентов для крафта.</summary>
    MissingIngredients,

    /// <summary>Результат крафта не помещается в инвентарь.</summary>
    CraftOutputNoRoom,

    /// <summary>Показатель уже на максимуме (лечиться/заряжаться некуда).</summary>
    AlreadyAtMaximum,

    /// <summary>Контейнер недоступен.</summary>
    ContainerUnavailable,

    /// <summary>Повреждённые или несовместимые данные сохранения.</summary>
    InvalidSaveData,

    /// <summary>Планета не сажается (газовый гигант).</summary>
    NotLandable,
}

/// <summary>Тип погоды на поверхности планеты.</summary>
public enum WeatherKind
{
    /// <summary>Ясно.</summary>
    Clear,

    /// <summary>Пыльная/песчаная буря.</summary>
    DustStorm,

    /// <summary>Снежная метель.</summary>
    Snowstorm,

    /// <summary>Дождь.</summary>
    Rain,

    /// <summary>Кислотный дождь.</summary>
    AcidRain,

    /// <summary>Пепельный дождь/выброс вулкана.</summary>
    AshFall,

    /// <summary>Токсичный туман.</summary>
    ToxicFog,

    /// <summary>Радиационная буря.</summary>
    RadiationBurst,

    /// <summary>Аномальная буря экзотической планеты.</summary>
    ExoticAnomaly,
}

/// <summary>Вид обёртки подарочной коробки (косметика).</summary>
public enum GiftWrapKind
{
    /// <summary>Нейтральная обёртка.</summary>
    Neutral,

    /// <summary>Новогодняя обёртка.</summary>
    NewYear,

    /// <summary>Осенняя обёртка.</summary>
    Autumn,

    /// <summary>День рождения.</summary>
    Birthday,
}

/// <summary>Вид эффекта расходника/еды.</summary>
public enum ConsumableEffectKind
{
    /// <summary>Нет эффекта (предмет нельзя использовать).</summary>
    None = 0,

    /// <summary>Восстановление здоровья.</summary>
    Heal = 1,

    /// <summary>Восстановление запаса кислорода (секунды).</summary>
    Oxygen = 2,

    /// <summary>Восстановление энергии скафандра.</summary>
    Energy = 3,

    /// <summary>Снижение накопленной дозы радиации.</summary>
    AntiRadiation = 4,
}

/// <summary>Причина смерти/эвакуации на поверхности.</summary>
public enum SurvivalDeathCause
{
    /// <summary>Причина не определена.</summary>
    None = 0,

    /// <summary>Удушье (O2 = 0).</summary>
    Suffocation = 1,

    /// <summary>Переохлаждение.</summary>
    Hypothermia = 2,

    /// <summary>Перегрев.</summary>
    Hyperthermia = 3,

    /// <summary>Радиация.</summary>
    Radiation = 4,

    /// <summary>Токсины.</summary>
    Toxicity = 5,
}

/// <summary>Тип узла ресурсов на поверхности (для таблиц биомов и будущей генерации).</summary>
public enum ResourceNodeKind
{
    /// <summary>Камни/порода.</summary>
    Rock,

    /// <summary>Рудная жила.</summary>
    Vein,

    /// <summary>Жидкость (вода, нефть, кислоты).</summary>
    Liquid,

    /// <summary>Лес/флора.</summary>
    Forest,

    /// <summary>Газовый/метановый выход.</summary>
    Plume,

    /// <summary>Кристаллы/аномалия.</summary>
    Crystal,

    /// <summary>Жерло/выход газов.</summary>
    Vent,
}
