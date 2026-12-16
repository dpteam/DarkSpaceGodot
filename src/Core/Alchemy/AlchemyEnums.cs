namespace DarkSpace.Core.Alchemy;

/// <summary>
/// Первоэлемент алхимии Dark Space.
/// </summary>
/// <remarks>
/// Числовые значения фиксированы: они входят в сиды, JSON и таблицу сочетаний, поэтому
/// перестановка элементов сломала бы уже сгенерированные ресурсы.
/// </remarks>
public enum AlchemyElement
{
    /// <summary>Воздух — лёгкость, ветер, небесные явления.</summary>
    Air = 0,

    /// <summary>Земля — порода, руда, устойчивость.</summary>
    Earth = 1,

    /// <summary>Огонь — жар, горение, превращение.</summary>
    Fire = 2,

    /// <summary>Вода — растворение, течение, жизнь.</summary>
    Water = 3,

    /// <summary>Эфир — тонкая материя, связующее начало.</summary>
    Aether = 4,

    /// <summary>Металл — проводимость, прочность, холодная ковка.</summary>
    Metal = 5,

    /// <summary>Дерево — рост, волокно, органика.</summary>
    Wood = 6,

    /// <summary>Лёд — сохранение, кристаллизация, холод.</summary>
    Ice = 7,

    /// <summary>Свет — излучение, чистота, ясность.</summary>
    Light = 8,

    /// <summary>Пустота — поглощение, распад, отсутствие.</summary>
    Void = 9,

    /// <summary>Время — длительность, старение, эхо.</summary>
    Time = 10,

    /// <summary>Молния — разряд, энергия, мгновенный переход.</summary>
    Lightning = 11,
}

/// <summary>Свойства-теги первоэлемента и процедурного ресурса (битовая маска).</summary>
[Flags]
public enum ElementTag
{
    /// <summary>Тегов нет.</summary>
    None = 0,

    /// <summary>Летучесть: легко меняет форму и улетучивается.</summary>
    Volatile = 1,

    /// <summary>Устойчивость: держит форму и состав.</summary>
    Stable = 2,

    /// <summary>Коррозионная активность.</summary>
    Corrosive = 4,

    /// <summary>Излучение и свечение.</summary>
    Radiant = 8,

    /// <summary>Подземная, тяжёлая, «нижняя» природа.</summary>
    Chthonic = 16,

    /// <summary>Небесная, «верхняя» природа.</summary>
    Celestial = 32,

    /// <summary>Связь со временем и длительностью.</summary>
    Temporal = 64,

    /// <summary>Проводит энергию и ток.</summary>
    Conductive = 128,

    /// <summary>Токсичность и биологическая опасность.</summary>
    Toxic = 256,

    /// <summary>Сакральность, ритуальная ценность.</summary>
    Sacred = 512,

    /// <summary>Живая, растущая природа.</summary>
    Animate = 1024,
}

/// <summary>Алхимическая школа — способ работы с материей.</summary>
public enum AlchemySchool
{
    /// <summary>Трансмутация: замена одной стихии другой.</summary>
    Transmutation = 0,

    /// <summary>Редукция: сведение сложного к простому.</summary>
    Reduction = 1,

    /// <summary>Очистка: удаление примесей и повышение чистоты.</summary>
    Purification = 2,

    /// <summary>Разложение: распад сложного состава.</summary>
    Decomposition = 3,

    /// <summary>Синтез: соединение стихий в новое целое.</summary>
    Synthesis = 4,

    /// <summary>Резонанс: работа с эхом, светом и временем.</summary>
    Resonance = 5,
}

/// <summary>Итог алхимического опыта.</summary>
public enum AlchemyOutcome
{
    /// <summary>Опыт удался без побочных эффектов.</summary>
    Success = 0,

    /// <summary>Опыт удался, но с побочными эффектами.</summary>
    PartialSuccess = 1,

    /// <summary>Опыт не удался, но вызвал побочные эффекты.</summary>
    SideEffect = 2,

    /// <summary>Опыт не удался без дополнительных последствий.</summary>
    Failure = 3,

    /// <summary>Взрыв: опыт не удался и нанёс урон.</summary>
    Explosion = 4,
}

/// <summary>Агрегатное состояние процедурного ресурса.</summary>
public enum AlchemyForm
{
    /// <summary>Порошок или пыль.</summary>
    Powder = 0,

    /// <summary>Кристалл или друза.</summary>
    Crystal = 1,

    /// <summary>Жидкость, раствор, тинктура.</summary>
    Liquid = 2,

    /// <summary>Газ или дым.</summary>
    Gas = 3,

    /// <summary>Смола или бальзам.</summary>
    Resin = 4,

    /// <summary>Слиток или сплав.</summary>
    Ingot = 5,

    /// <summary>Эссенция, «сердце» вещества.</summary>
    Essence = 6,

    /// <summary>Плазма или энергетический вихрь.</summary>
    Plasma = 7,
}

/// <summary>Происхождение процедурного ресурса.</summary>
public enum AlchemyOrigin
{
    /// <summary>Планета как целое (кора, атмосфера, недра).</summary>
    Planet = 0,

    /// <summary>Конкретный биом планеты.</summary>
    Biome = 1,

    /// <summary>Руины и заброшенные постройки.</summary>
    Ruins = 2,

    /// <summary>Артефакт или аномалия.</summary>
    Artifact = 3,

    /// <summary>Глубокий космос, дрейф, обломки.</summary>
    DeepSpace = 4,

    /// <summary>Лаборатория или алхимическая мастерская.</summary>
    Laboratory = 5,
}

/// <summary>Редкость процедурного ресурса.</summary>
public enum AlchemyRarity
{
    /// <summary>Обычный ресурс.</summary>
    Common = 0,

    /// <summary>Необычный ресурс.</summary>
    Uncommon = 1,

    /// <summary>Редкий ресурс.</summary>
    Rare = 2,

    /// <summary>Эпический ресурс.</summary>
    Epic = 3,

    /// <summary>Легендарный ресурс.</summary>
    Legendary = 4,
}

/// <summary>Вид эффекта процедурного ресурса.</summary>
public enum AlchemyEffectKind
{
    /// <summary>Эффекта нет.</summary>
    None = 0,

    /// <summary>Восстановление энергии скафандра или устройства.</summary>
    EnergyRestore = 1,

    /// <summary>Снижение накопленной радиации.</summary>
    RadiationShield = 2,

    /// <summary>Лечение.</summary>
    Healing = 3,

    /// <summary>Токсичность (вред при использовании).</summary>
    Toxicity = 4,

    /// <summary>Сопротивление жаре.</summary>
    HeatResist = 5,

    /// <summary>Сопротивление холоду.</summary>
    ColdResist = 6,

    /// <summary>Бонус к крафту.</summary>
    CraftBonus = 7,

    /// <summary>Бонус к цене продажи.</summary>
    ValueBonus = 8,

    /// <summary>Нестабильность: риск побочного эффекта.</summary>
    Instability = 9,

    /// <summary>Свечение.</summary>
    Glow = 10,

    /// <summary>Искажение времени.</summary>
    TimeDilation = 11,

    /// <summary>Удача и находки.</summary>
    Luck = 12,
}

/// <summary>Типизированный код ошибки алхимии.</summary>
public enum AlchemyErrorCode
{
    /// <summary>Ошибки нет.</summary>
    None = 0,

    /// <summary>Неизвестный идентификатор первоэлемента.</summary>
    UnknownElement,

    /// <summary>Неизвестное правило сочетания.</summary>
    UnknownRule,

    /// <summary>Неизвестный рецепт.</summary>
    UnknownRecipe,

    /// <summary>Некорректный параметр операции.</summary>
    InvalidInput,

    /// <summary>Некорректное количество ингредиента.</summary>
    InvalidAmount,

    /// <summary>Некорректное окружение опыта.</summary>
    InvalidEnvironment,

    /// <summary>Катализатор не совпадает с требуемым.</summary>
    CatalystMismatch,

    /// <summary>Температура вне допустимого диапазона.</summary>
    TemperatureOutOfRange,

    /// <summary>Давление ниже требуемого.</summary>
    PressureTooLow,

    /// <summary>Недостаточно энергии.</summary>
    NotEnoughEnergy,

    /// <summary>Недостаточная чистота реагентов.</summary>
    InsufficientPurity,

    /// <summary>Не хватает ингредиентов для рецепта.</summary>
    MissingIngredients,

    /// <summary>Бросок опыта не удался.</summary>
    FailedRoll,

    /// <summary>Опыт закончился взрывом.</summary>
    Exploded,

    /// <summary>Достигнут лимит хранимых ресурсов.</summary>
    ResourceLimit,

    /// <summary>Ресурс с таким идентификатором уже известен.</summary>
    DuplicateResource,

    /// <summary>Повреждённые или несовместимые данные сохранения.</summary>
    InvalidSaveData,

    /// <summary>Неизвестный предмет инвентаря.</summary>
    UnknownItem,
}