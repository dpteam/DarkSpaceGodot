namespace DarkSpace.Core.Pets;

/// <summary>Боевая/поведенческая роль питомца.</summary>
public enum PetArchetype
{
    /// <summary>Боец ближнего боя: высокий урон и агрессия.</summary>
    Brawler = 0,

    /// <summary>Защитник: щиты хозяина, перехват угроз.</summary>
    Guardian = 1,

    /// <summary>Поддержка: контроль, замедление, ослабление врагов.</summary>
    Support = 2,

    /// <summary>Разведчик: дальний обзор, метки, высокая скорость.</summary>
    Scout = 3,

    /// <summary>Отвлекающий: создаёт ложную цель и переключает врагов на себя.</summary>
    Decoy = 4,

    /// <summary>Трюкач: иллюзии, обманные манёвры, нестабильный урон.</summary>
    Trickster = 5,

    /// <summary>Танк: много здоровья и брони, принимает удар на себя.</summary>
    Tank = 6,

    /// <summary>Целитель: лечит хозяина и себя.</summary>
    Healer = 7,
}

/// <summary>Редкость питомца (влияет на шанс получения, цену и эволюцию).</summary>
public enum PetRarity
{
    /// <summary>Обычная.</summary>
    Common = 0,

    /// <summary>Необычная.</summary>
    Uncommon = 1,

    /// <summary>Редкая.</summary>
    Rare = 2,

    /// <summary>Легендарная.</summary>
    Legendary = 3,
}

/// <summary>Размер питомца (влияет на дистанцию следования и внешность).</summary>
public enum PetSize
{
    /// <summary>Крошечный.</summary>
    Tiny = 0,

    /// <summary>Маленький.</summary>
    Small = 1,

    /// <summary>Средний.</summary>
    Medium = 2,

    /// <summary>Крупный.</summary>
    Large = 3,
}

/// <summary>Черта характера питомца: влияет на поведение, настроение и привязанность.</summary>
public enum PetTrait
{
    /// <summary>Ленивый: медленнее ходит, держится дальше, хуже переносит усталость в играх.</summary>
    Lazy = 0,

    /// <summary>Пугливый: раньше убегает при низком здоровье, осторожнее в агрессии.</summary>
    Skittish = 1,

    /// <summary>Агрессивный: сильнее бьёт, быстрее перезаряжается, шире радиус агрессии.</summary>
    Aggressive = 2,

    /// <summary>Ворчливый: хуже набирает привязанность и настроение.</summary>
    Grumpy = 3,

    /// <summary>Игривый: быстрее бегает, больше радости и привязанности от игры.</summary>
    Playful = 4,

    /// <summary>Прожорливый: быстрее голодает, но еда сильнее поднимает настроение.</summary>
    Gluttonous = 5,

    /// <summary>Ревнивый: грустнеет, когда рядом с хозяином есть другие питомцы.</summary>
    Jealous = 6,
}

/// <summary>Команда игрока питомцу.</summary>
public enum PetCommand
{
    /// <summary>Следовать за хозяином.</summary>
    Follow = 0,

    /// <summary>Стоять на месте и отдыхать.</summary>
    Stay = 1,

    /// <summary>Атаковать указанную (или ближайшую в радиусе агрессии) цель.</summary>
    Attack = 2,

    /// <summary>Защищать хозяина: перехватывать угрозы рядом с ним.</summary>
    Defend = 3,

    /// <summary>Вернуться к хозяину и перейти к следованию.</summary>
    Return = 4,

    /// <summary>Поиграть с питомцем: настроение, привязанность, усталость.</summary>
    Play = 5,

    /// <summary>Покормить питомца (нужна еда в контексте).</summary>
    Feed = 6,

    /// <summary>Применить особую способность питомца.</summary>
    Special = 7,
}

/// <summary>Текущий режим поведения питомца.</summary>
public enum PetAiMode
{
    /// <summary>Следует за хозяином.</summary>
    Follow = 0,

    /// <summary>Стоит на месте и отдыхает.</summary>
    Stay = 1,

    /// <summary>Атакует выбранную цель.</summary>
    Attack = 2,

    /// <summary>Защищает хозяина, сам выбирает ближайшую угрозу рядом с ним.</summary>
    Defend = 3,

    /// <summary>Возвращается к хозяину по команде.</summary>
    Return = 4,

    /// <summary>Убегает к хозяину из-за низкого здоровья.</summary>
    Flee = 5,

    /// <summary>Без сознания (здоровье 0): не двигается и не выполняет команды.</summary>
    Downed = 6,
}

/// <summary>Вид эффекта способности питомца (данные для будущей интеграции в бой).</summary>
public enum PetEffectKind
{
    /// <summary>Урон по цели.</summary>
    Damage = 0,

    /// <summary>Щит на цель (поглощает урон в будущей интеграции).</summary>
    Shield = 1,

    /// <summary>Лечение цели.</summary>
    Heal = 2,

    /// <summary>Замедление цели: <c>Amount</c> — доля снижения скорости (0..1), <c>Duration</c> — секунды.</summary>
    Slow = 3,

    /// <summary>Страх: цель теряет контроль/бежит; <c>Duration</c> — секунды.</summary>
    Fear = 4,

    /// <summary>Метка на цели: повышенный получаемый урон; <c>Amount</c> — доля бонуса, <c>Duration</c> — секунды.</summary>
    Mark = 5,

    /// <summary>Отвлечение: переключает цель врага на питомца/его приманку.</summary>
    Taunt = 6,
}

/// <summary>Получатель эффекта способности.</summary>
public enum PetEffectTarget
{
    /// <summary>Сам питомец.</summary>
    Self = 0,

    /// <summary>Хозяин питомца.</summary>
    Owner = 1,

    /// <summary>Конкретный враг (<c>TargetId</c> — идентификатор угрозы).</summary>
    Hostile = 2,

    /// <summary>Все враги в радиусе (в результате раскрывается в отдельные эффекты по врагам).</summary>
    AllHostiles = 3,
}

/// <summary>Откуда получен питомец.</summary>
public enum PetSourceKind
{
    /// <summary>Яйцо/кладка в мире.</summary>
    Egg = 0,

    /// <summary>Находка/потеряшка на планете или станции.</summary>
    StrayFind = 1,

    /// <summary>Покупка на станции.</summary>
    StationPurchase = 2,

    /// <summary>Награда за задание.</summary>
    MissionReward = 3,

    /// <summary>Спасение питомца из беды.</summary>
    Rescue = 4,
}

/// <summary>Тип события шага питомца (для журнала/HUD/звука).</summary>
public enum PetEventType
{
    /// <summary>Команда принята.</summary>
    CommandAccepted = 0,

    /// <summary>Команда отклонена.</summary>
    CommandRejected = 1,

    /// <summary>Режим поведения изменён.</summary>
    ModeChanged = 2,

    /// <summary>Питомец телепортировался к хозяину из-за отставания.</summary>
    Teleported = 3,

    /// <summary>Базовая атака.</summary>
    BasicAttack = 4,

    /// <summary>Использована особая способность.</summary>
    SpecialUsed = 5,

    /// <summary>Сработал инстинкт бегства при низком здоровье.</summary>
    FleeTriggered = 6,

    /// <summary>Питомец добежал до хозяина и перестал убегать.</summary>
    FleeEnded = 7,

    /// <summary>Питомец вернулся к хозяину по команде.</summary>
    Returned = 8,

    /// <summary>Питомца покормили.</summary>
    Fed = 9,

    /// <summary>Питомец поиграл.</summary>
    Played = 10,

    /// <summary>Активна приманка/отвлечение.</summary>
    DecoyStarted = 11,

    /// <summary>Приманка/отвлечение закончились.</summary>
    DecoyEnded = 12,
}

/// <summary>Причина отказа команды питомца.</summary>
public enum PetRejectReason
{
    /// <summary>Команда принята.</summary>
    None = 0,

    /// <summary>Питомец без сознания.</summary>
    Downed = 1,

    /// <summary>Слишком низкая привязанность для боевой команды.</summary>
    LowAffection = 2,

    /// <summary>Нет подходящей цели.</summary>
    NoTarget = 3,

    /// <summary>Цель не найдена среди угроз.</summary>
    InvalidTarget = 4,

    /// <summary>Цель вне дальности способности.</summary>
    OutOfRange = 5,

    /// <summary>У питомца нет особой способности.</summary>
    NoSpecial = 6,

    /// <summary>Способность ещё перезаряжается.</summary>
    Cooldown = 7,

    /// <summary>Питомец слишком устал для способности.</summary>
    Exhausted = 8,

    /// <summary>Нет еды для кормления.</summary>
    NoFood = 9,

    /// <summary>Питомец слишком устал играть.</summary>
    TooTired = 10,

    /// <summary>Неизвестная/некорректная команда.</summary>
    InvalidCommand = 11,
}

/// <summary>Итог попытки добавить питомца в коллекцию.</summary>
public enum PetAcquireOutcome
{
    /// <summary>Питомец добавлен в коллекцию.</summary>
    Acquired = 0,

    /// <summary>Питомец с таким идентификатором уже есть.</summary>
    AlreadyOwned = 1,

    /// <summary>Коллекция заполнена (1 активный + питомник).</summary>
    RosterFull = 2,

    /// <summary>Некорректные данные предложения (нулевой сид).</summary>
    Invalid = 3,

    /// <summary>Вид питомца неизвестен каталогу.</summary>
    Unknown = 4,
}

/// <summary>Итог попытки эволюции питомца.</summary>
public enum PetEvolutionOutcome
{
    /// <summary>Эволюция произошла.</summary>
    Evolved = 0,

    /// <summary>Уровень ещё недостаточен.</summary>
    NotEligible = 1,

    /// <summary>У этого вида нет следующей формы (или она уже достигнута).</summary>
    NoEvolution = 2,

    /// <summary>Питомец с таким сидом не найден.</summary>
    Unknown = 3,
}
