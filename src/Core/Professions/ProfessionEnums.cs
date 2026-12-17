namespace DarkSpace.Core.Professions;

/// <summary>Профессия пилота. Значение перечисления — стабильный идентификатор в JSON.</summary>
public enum ProfessionKind
{
    /// <summary>Повар: готовит лучше всех и чувствует ингредиенты.</summary>
    Cook = 0,

    /// <summary>Механик: ремонтирует техник, лучше управляет «Архи-16» и взламывает системы.</summary>
    Mechanic = 1,

    /// <summary>Пилот: навигация, полёт и выживание в кресле.</summary>
    Pilot = 2,

    /// <summary>Учёный: исследования, анализ и работа с приборами.</summary>
    Scientist = 3,

    /// <summary>Медик: лечение, антирад и полевые операции.</summary>
    Medic = 4,

    /// <summary>Солдат/охранник: бой, охрана и порядок любой ценой.</summary>
    Guard = 5,

    /// <summary>Торговец: цены, контракты и умение продать даже срань.</summary>
    Trader = 6,

    /// <summary>Инженер: корабли, станции, энергия и большие железки.</summary>
    Engineer = 7,

    /// <summary>Ксенобиолог: чужая флора, фауна и образцы, которые лучше не нюхать.</summary>
    Xenobiologist = 8,

    /// <summary>Священник/проповедник: вера, утешение и переговоры с очень странными людьми.</summary>
    Preacher = 9,

    /// <summary>Контрабандист: скрытность, серые схемы и груз без документов.</summary>
    Smuggler = 10,

    /// <summary>Рудокоп: порода, инструменты и очень много пыли.</summary>
    Miner = 11,

    /// <summary>Мусорщик: разбирает обломки и находит ценное там, где другие видят хлам.</summary>
    Scavenger = 12,
}

/// <summary>Навык профессии, который может прокачиваться опытом.</summary>
public enum ProfessionSkillKind
{
    /// <summary>Кулинария.</summary>
    Cooking = 0,

    /// <summary>Механика и ремонт.</summary>
    Mechanics = 1,

    /// <summary>Пилотирование.</summary>
    Piloting = 2,

    /// <summary>Наука.</summary>
    Science = 3,

    /// <summary>Медицина.</summary>
    Medicine = 4,

    /// <summary>Бой.</summary>
    Combat = 5,

    /// <summary>Торговля.</summary>
    Trade = 6,

    /// <summary>Инженерия.</summary>
    Engineering = 7,

    /// <summary>Ксенобиология.</summary>
    Xenobiology = 8,

    /// <summary>Теология и проповедь.</summary>
    Theology = 9,

    /// <summary>Скрытность.</summary>
    Stealth = 10,

    /// <summary>Добыча полезных ископаемых.</summary>
    Mining = 11,

    /// <summary>Выживание.</summary>
    Survival = 12,

    /// <summary>Компьютеры и «Архи-16».</summary>
    Computers = 13,
}

/// <summary>Прикладной талант профессии 0..1: влияет на бонусы в подсистемах.</summary>
public enum ProfessionAptitude
{
    /// <summary>Готовка.</summary>
    Cooking = 0,

    /// <summary>Ремонт.</summary>
    Repair = 1,

    /// <summary>Взлом и обход компьютеров.</summary>
    Hacking = 2,

    /// <summary>Пилотирование.</summary>
    Piloting = 3,

    /// <summary>Научные исследования.</summary>
    Science = 4,

    /// <summary>Медицина.</summary>
    Medicine = 5,

    /// <summary>Бой.</summary>
    Combat = 6,

    /// <summary>Торговля и скидки.</summary>
    Trade = 7,

    /// <summary>Инженерия.</summary>
    Engineering = 8,

    /// <summary>Ксенобиология.</summary>
    Xenobiology = 9,

    /// <summary>Проповедь и убеждение.</summary>
    Preaching = 10,

    /// <summary>Контрабанда.</summary>
    Smuggling = 11,

    /// <summary>Добыча.</summary>
    Mining = 12,

    /// <summary>Разбор обломков.</summary>
    Scavenging = 13,

    /// <summary>Работа с «Архи-16» и подобными компьютерами.</summary>
    Computers = 14,

    /// <summary>Выживание в опасной среде.</summary>
    Survival = 15,

    /// <summary>Скрытность и незаметность.</summary>
    Stealth = 16,
}

/// <summary>Категория товара, на которую профессия даёт скидку.</summary>
public enum ProfessionDiscountCategory
{
    /// <summary>Еда и напитки.</summary>
    Food = 0,

    /// <summary>Инструменты.</summary>
    Tools = 1,

    /// <summary>Медикаменты.</summary>
    Medicine = 2,

    /// <summary>Корабельные детали.</summary>
    ShipParts = 3,

    /// <summary>Компьютеры и электроника.</summary>
    Computers = 4,

    /// <summary>Оружие.</summary>
    Weapons = 5,

    /// <summary>Роскошь и подарки.</summary>
    Luxuries = 6,

    /// <summary>Контрабанда и серый рынок.</summary>
    Contraband = 7,
}

/// <summary>Уникальное взаимодействие профессии.</summary>
public enum ProfessionAbilityKind
{
    /// <summary>Тонкая настройка вкуса и качества блюда.</summary>
    CookingInsight = 0,

    /// <summary>Определение свежести и ядовитости ингредиентов.</summary>
    IngredientSense = 1,

    /// <summary>Взлом и перепрошивка «Архи-16».</summary>
    ComputerOverride = 2,

    /// <summary>Дешёвый ремонт техники.</summary>
    RepairBonus = 3,

    /// <summary>Бонус к навигационным расчётам.</summary>
    NavigationBonus = 4,

    /// <summary>Бонус к исследованиям.</summary>
    ResearchBonus = 5,

    /// <summary>Бонус к лечению.</summary>
    MedicalBonus = 6,

    /// <summary>Бонус к бою.</summary>
    CombatBonus = 7,

    /// <summary>Лучшие цены сделки.</summary>
    TradeBonus = 8,

    /// <summary>Бонус к инженерным работам.</summary>
    EngineeringBonus = 9,

    /// <summary>Бонус к анализу чужой биологии.</summary>
    XenobiologyBonus = 10,

    /// <summary>Бонус к проповеди и убеждению.</summary>
    PreachingBonus = 11,

    /// <summary>Бонус к скрытной перевозке груза.</summary>
    SmugglingBonus = 12,

    /// <summary>Бонус к добыче.</summary>
    MiningBonus = 13,

    /// <summary>Бонус к разбору обломков.</summary>
    ScavengeBonus = 14,
}

/// <summary>Сложность игры, влияющая на скорость прокачки профессии.</summary>
public enum GameDifficulty
{
    /// <summary>Лёгкая: ошибки прощаются, опыт идёт медленнее.</summary>
    Casual = 0,

    /// <summary>Обычная: эталонный баланс.</summary>
    Normal = 1,

    /// <summary>Сложная: опыт идёт быстрее.</summary>
    Hard = 2,

    /// <summary>Кошмар: опыт идёт максимально быстро, но и цена ошибки выше.</summary>
    Nightmare = 3,
}

/// <summary>Режим игры для правил прогрессии профессии.</summary>
public enum ProfessionGameMode
{
    /// <summary>Обычная игра: опыт начисляется.</summary>
    Story = 0,

    /// <summary>Песочница: прогрессия отключена, чтобы не смешивать с обычным сейвом.</summary>
    Sandbox = 1,
}

/// <summary>Причина сброса прогрессии профессии.</summary>
public enum ProfessionResetReason
{
    /// <summary>Игрок сбросил вручную.</summary>
    Manual = 0,

    /// <summary>Смерть персонажа.</summary>
    Death = 1,

    /// <summary>Новая игра.</summary>
    NewGame = 2,

    /// <summary>Сброс администратором или песочницей.</summary>
    Admin = 3,
}

/// <summary>Код отказа операции с профессией.</summary>
public enum ProfessionErrorCode
{
    /// <summary>Операция выполнена.</summary>
    None = 0,

    /// <summary>Профессия не выбрана.</summary>
    NotChosen = 1,

    /// <summary>Неизвестная профессия.</summary>
    UnknownProfession = 2,

    /// <summary>Некорректное количество опыта.</summary>
    InvalidAmount = 3,

    /// <summary>Достигнут предельный уровень.</summary>
    LevelCap = 4,

    /// <summary>Повреждённые или несовместимые данные сохранения.</summary>
    InvalidSaveData = 5,
}