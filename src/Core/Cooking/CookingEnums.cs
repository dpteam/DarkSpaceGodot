namespace DarkSpace.Core.Cooking;

/// <summary>Категория ингредиента.</summary>
public enum IngredientCategory
{
    /// <summary>Растения, травы, коренья.</summary>
    Plant = 0,

    /// <summary>Мясо.</summary>
    Meat = 1,

    /// <summary>Рыба и морепродукты.</summary>
    Fish = 2,

    /// <summary>Грибы.</summary>
    Mushroom = 3,

    /// <summary>Специи и приправы.</summary>
    Spice = 4,

    /// <summary>Вода и другие жидкости.</summary>
    Water = 5,

    /// <summary>Лёд и замороженные компоненты.</summary>
    Ice = 6,

    /// <summary>Излишки и остатки готовой еды.</summary>
    Leftover = 7,

    /// <summary>Зерно и крупы.</summary>
    Grain = 8,

    /// <summary>Сладкие сиропы и подсластители.</summary>
    Sweetener = 9,

    /// <summary>Токсины и опасные выделения.</summary>
    Toxin = 10,

    /// <summary>Синтетическая еда и заменители.</summary>
    Synthetic = 11,
}

/// <summary>Теги ингредиента (битовая маска).</summary>
[System.Flags]
public enum IngredientTag
{
    /// <summary>Тегов нет.</summary>
    None = 0,

    /// <summary>Съедобно без обработки.</summary>
    Edible = 1 << 0,

    /// <summary>Требует термической обработки.</summary>
    Raw = 1 << 1,

    /// <summary>Ядовито или опасно.</summary>
    Poisonous = 1 << 2,

    /// <summary>Лечебные свойства.</summary>
    Medicinal = 1 << 3,

    /// <summary>Острое.</summary>
    Spicy = 1 << 4,

    /// <summary>Сладкое.</summary>
    Sweet = 1 << 5,

    /// <summary>Солёное.</summary>
    Salty = 1 << 6,

    /// <summary>Замороженное.</summary>
    Frozen = 1 << 7,

    /// <summary>Синтетическое происхождение.</summary>
    Synthetic = 1 << 8,

    /// <summary>Чужая биология.</summary>
    Alien = 1 << 9,

    /// <summary>Консервированное/долгого хранения.</summary>
    Preserved = 1 << 10,
}

/// <summary>Кухня или станция приготовления (битовая маска).</summary>
[System.Flags]
public enum CookingStation
{
    /// <summary>Станция не задана.</summary>
    None = 0,

    /// <summary>Костёр/полевая кухня.</summary>
    Campfire = 1 << 0,

    /// <summary>Камбуз корабля.</summary>
    ShipGalley = 1 << 1,

    /// <summary>Кухня станции.</summary>
    StationKitchen = 1 << 2,

    /// <summary>Кухня базы.</summary>
    BaseKitchen = 1 << 3,

    /// <summary>Все кухни.</summary>
    All = Campfire | ShipGalley | StationKitchen | BaseKitchen,
}

/// <summary>Качество приготовленного блюда.</summary>
public enum CookingQuality
{
    /// <summary>Полная срань: есть можно, но зачем.</summary>
    Disaster = 0,

    /// <summary>Нормально: съедобно и без сюрпризов.</summary>
    Normal = 1,

    /// <summary>Шедевр: ради такого стоит выйти из каюты.</summary>
    Masterpiece = 2,
}

/// <summary>Тип блюда.</summary>
public enum CookingCategory
{
    /// <summary>Суп/похлёбка.</summary>
    Soup = 0,

    /// <summary>Основное блюдо.</summary>
    Main = 1,

    /// <summary>Десерт.</summary>
    Dessert = 2,

    /// <summary>Напиток.</summary>
    Drink = 3,

    /// <summary>Заготовка/консервы.</summary>
    Preserve = 4,

    /// <summary>Экспериментальное блюдо.</summary>
    Experimental = 5,
}

/// <summary>Вид эффекта еды.</summary>
public enum CookingEffectKind
{
    /// <summary>Эффекта нет.</summary>
    None = 0,

    /// <summary>Лечение.</summary>
    Heal = 1,

    /// <summary>Положительный бафф.</summary>
    Buff = 2,

    /// <summary>Отрицательный дебафф.</summary>
    Debuff = 3,

    /// <summary>Отравление.</summary>
    Poison = 4,

    /// <summary>Настроение.</summary>
    Mood = 5,

    /// <summary>Восстановление воды/жажды.</summary>
    Hydration = 6,

    /// <summary>Согрев.</summary>
    Warmth = 7,

    /// <summary>Сопротивление радиации.</summary>
    RadiationResist = 8,
}

/// <summary>Код отказа приготовления.</summary>
public enum CookingFailureCode
{
    /// <summary>Операция выполнена.</summary>
    None = 0,

    /// <summary>Рецепт не задан или не найден.</summary>
    UnknownRecipe = 1,

    /// <summary>Нужная станция недоступна.</summary>
    StationMissing = 2,

    /// <summary>Недостаточный уровень кулинарии.</summary>
    SkillTooLow = 3,

    /// <summary>Нужный инструмент не указан.</summary>
    ToolMissing = 4,

    /// <summary>Не хватает ингредиентов.</summary>
    MissingIngredients = 5,

    /// <summary>Не хватает топлива.</summary>
    FuelNotEnough = 6,

    /// <summary>Все ингредиенты испорчены.</summary>
    SpoiledIngredients = 7,

    /// <summary>Нет участников готовки.</summary>
    NoParticipants = 8,

    /// <summary>Слишком много участников.</summary>
    TooManyParticipants = 9,

    /// <summary>Некорректная сессия.</summary>
    InvalidSession = 10,

    /// <summary>Превышен лимит ингредиентов.</summary>
    IngredientLimit = 11,

    /// <summary>Ингредиент не подходит по категории.</summary>
    WrongCategory = 12,

    /// <summary>Блюдо ещё не готово (не прошло требуемое время).</summary>
    NotReady = 13,
}

/// <summary>Место хранения еды.</summary>
public enum StorageKind
{
    /// <summary>Обычная кладовая.</summary>
    Pantry = 0,

    /// <summary>Шкафчик корабля (чуть прохладнее).</summary>
    ShipLocker = 1,

    /// <summary>Холодильник.</summary>
    Fridge = 2,

    /// <summary>Морозильник.</summary>
    Freezer = 3,
}

/// <summary>Роль участника кооп-готовки.</summary>
public enum CookingRole
{
    /// <summary>Шеф: отвечает за рецепт и качество.</summary>
    HeadChef = 0,

    /// <summary>Помощник: нарезка, смешивание, подача.</summary>
    Prep = 1,

    /// <summary>Посудомойщик: поддерживает порядок и бонус к скорости.</summary>
    Dishwasher = 2,
}

/// <summary>Статус контракта на готовку.</summary>
public enum CookingContractStatus
{
    /// <summary>Контракт ещё не выполнен.</summary>
    Pending = 0,

    /// <summary>Блюдо доставлено вовремя.</summary>
    Delivered = 1,

    /// <summary>Срок истёк.</summary>
    Expired = 2,

    /// <summary>Блюдо не соответствует условиям.</summary>
    Failed = 3,
}