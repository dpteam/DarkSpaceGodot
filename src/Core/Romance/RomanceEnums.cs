namespace DarkSpace.Core.Romance;

/// <summary>Шкала романтического отношения (значение 0…1000).</summary>
public enum RomanceStat
{
    /// <summary>Симпатия: насколько человек приятен и желанен рядом.</summary>
    Affection = 0,

    /// <summary>Влечение: романтический/физический интерес без откровенных сцен.</summary>
    Attraction = 1,

    /// <summary>Доверие: готовность делиться личным и полагаться на партнёра.</summary>
    Trust = 2,

    /// <summary>Уважение: оценка поступков, компетентности и принципов.</summary>
    Respect = 3,

    /// <summary>Ревность: напряжение из-за внимания к другим и неопределённости.</summary>
    Jealousy = 4,

    /// <summary>Обида: накопленная боль от конфликтов, обид и разочарований.</summary>
    Grievance = 5,

    /// <summary>Страсть: сила романтического порыва и желания близости.</summary>
    Passion = 6,

    /// <summary>Привязанность: привычка, совместный быт и чувство «своего».</summary>
    Attachment = 7,
}

/// <summary>Стадия романтических отношений.</summary>
public enum RomanceStage
{
    /// <summary>Незнакомцы: контакта ещё не было.</summary>
    Stranger = 0,

    /// <summary>Знакомство: имя, пара фраз, вежливый интерес.</summary>
    Acquaintance = 1,

    /// <summary>Флирт: взаимные намёки и лёгкое влечение.</summary>
    Flirting = 2,

    /// <summary>Свидание: встречи наедине и осознанный интерес.</summary>
    Dating = 3,

    /// <summary>Пара: устойчивые отношения и договорённость об исключительности.</summary>
    Couple = 4,

    /// <summary>Помолвка: публичное обещание брака.</summary>
    Betrothed = 5,

    /// <summary>Брак: официальный союз, совместный быт и общие обязательства.</summary>
    Married = 6,

    /// <summary>Разрыв: отношения прекращены, остаётся обида.</summary>
    Estranged = 7,

    /// <summary>Вдовство: партнёр погиб, отношения сохраняются в памяти.</summary>
    Widowed = 8,
}

/// <summary>Тип цели романтического отношения.</summary>
public enum RomanceTargetKind
{
    /// <summary>NPC, житель мира.</summary>
    Npc = 0,

    /// <summary>Другой игрок в кооперативе.</summary>
    Player = 1,
}

/// <summary>Действие ухаживания или изменение отношений.</summary>
public enum RomanceActionKind
{
    /// <summary>Комплимент: тёплые слова без давления.</summary>
    Compliment = 0,

    /// <summary>Флирт: намёк, взгляд, лёгкая дерзость.</summary>
    Flirt = 1,

    /// <summary>Подарок: предмет из инвентаря или особый дар.</summary>
    Gift = 2,

    /// <summary>Свидание: встреча в выбранном месте и занятии.</summary>
    Date = 3,

    /// <summary>Помощь: дело, которое снижает напряжение и повышает доверие.</summary>
    Help = 4,

    /// <summary>Танец: совместное движение, проверка близости.</summary>
    Dance = 5,

    /// <summary>Поцелуй: шаг к физической близости по взаимному желанию.</summary>
    Kiss = 6,

    /// <summary>Предложение брака или партнёрства.</summary>
    Propose = 7,

    /// <summary>Разрыв отношений.</summary>
    Breakup = 8,

    /// <summary>Извинение: попытка закрыть обиду.</summary>
    Apology = 9,

    /// <summary>Письмо или сообщение с тёплым смыслом.</summary>
    Letter = 10,

    /// <summary>Совместный быт: переезд в каюту или на базу.</summary>
    Cohabit = 11,
}

/// <summary>Исход романтического действия.</summary>
public enum RomanceOutcome
{
    /// <summary>Успех: действие принято, отношения укрепились.</summary>
    Success = 0,

    /// <summary>Частичный успех: согласие с оговорками и меньшим эффектом.</summary>
    Partial = 1,

    /// <summary>Отказ: предложение отклонено, но без катастрофы.</summary>
    Rejected = 2,

    /// <summary>Неловкость: момент упущен, вышло неуклюже.</summary>
    Awkward = 3,

    /// <summary>Оскорбление: действие задело и повысило обиду.</summary>
    Offended = 4,

    /// <summary>Недоступно: цель занята, спит или отсутствует.</summary>
    Unavailable = 5,

    /// <summary>Кулдаун: действие ещё нельзя повторить.</summary>
    OnCooldown = 6,

    /// <summary>Требование не выполнено: стадия, доверие или условия.</summary>
    RequirementFailed = 7,

    /// <summary>Заблокировано: получатель запретил романтические предложения.</summary>
    Blocked = 8,
}

/// <summary>Категория подарка.</summary>
public enum RomanceGiftKind
{
    /// <summary>Цветы.</summary>
    Flowers = 0,

    /// <summary>Сладости и выпечка.</summary>
    Sweets = 1,

    /// <summary>Украшение.</summary>
    Jewelry = 2,

    /// <summary>Артефакт или редкость.</summary>
    Artifact = 3,

    /// <summary>Книга или мануал.</summary>
    Book = 4,

    /// <summary>Напиток: вино, чай, редкий сок.</summary>
    Drink = 5,

    /// <summary>Музыка: запись, инструмент, плейлист.</summary>
    Music = 6,

    /// <summary>Ремесленная вещь, сделанная вручную.</summary>
    Craft = 7,

    /// <summary>Сувенир с дальней планеты.</summary>
    Souvenir = 8,

    /// <summary>Провизия: сытный паёк или деликатес.</summary>
    Provision = 9,
}

/// <summary>Вкус к подарку: насколько он нравится получателю.</summary>
public enum RomanceGiftTaste
{
    /// <summary>Обожает: лучший возможный подарок.</summary>
    Loves = 0,

    /// <summary>Нравится.</summary>
    Likes = 1,

    /// <summary>Нейтрально.</summary>
    Neutral = 2,

    /// <summary>Не нравится.</summary>
    Dislikes = 3,

    /// <summary>Раздражает: подарок воспринят как неуважение.</summary>
    Hates = 4,
}

/// <summary>Место свидания.</summary>
public enum RomanceVenueKind
{
    /// <summary>Бар или кабак.</summary>
    Bar = 0,

    /// <summary>Парк или оранжерея станции.</summary>
    Park = 1,

    /// <summary>Личная каюта.</summary>
    Cabin = 2,

    /// <summary>Поверхность планеты.</summary>
    Planet = 3,

    /// <summary>Корабль на орбите.</summary>
    Ship = 4,

    /// <summary>Рынок или торговая галерея.</summary>
    Market = 5,

    /// <summary>Храм или молельная комната.</summary>
    Temple = 6,

    /// <summary>Смотровая палуба.</summary>
    ObservationDeck = 7,
}

/// <summary>Занятие на свидании.</summary>
public enum RomanceActivityKind
{
    /// <summary>Разговор.</summary>
    Conversation = 0,

    /// <summary>Танец.</summary>
    Dance = 1,

    /// <summary>Наблюдение за звёздами.</summary>
    Stargazing = 2,

    /// <summary>Прогулка.</summary>
    Walk = 3,

    /// <summary>Совместная еда.</summary>
    Meal = 4,

    /// <summary>Музыка: слушать или играть.</summary>
    Music = 5,

    /// <summary>Игра или викторина.</summary>
    Game = 6,

    /// <summary>Тихое молчание рядом.</summary>
    Silence = 7,
}

/// <summary>Вид письма или сообщения.</summary>
public enum RomanceLetterKind
{
    /// <summary>Любовное письмо.</summary>
    LoveLetter = 0,

    /// <summary>Приглашение на встречу.</summary>
    Invitation = 1,

    /// <summary>Извинение.</summary>
    Apology = 2,

    /// <summary>Стихотворение или поэтическая записка.</summary>
    Poem = 3,

    /// <summary>Прощальное письмо при разрыве.</summary>
    Breakup = 4,
}

/// <summary>Вид «сердечного» поручения.</summary>
public enum RomanceQuestKind
{
    /// <summary>Найти и подарить особый предмет.</summary>
    GiftHunt = 0,

    /// <summary>Организовать совместный ужин.</summary>
    Dinner = 1,

    /// <summary>Помочь в опасной ситуации.</summary>
    Rescue = 2,

    /// <summary>Сохранить общий секрет.</summary>
    Secret = 3,

    /// <summary>Получить благословение или разрешение.</summary>
    Blessing = 4,
}

/// <summary>Условная вера/уклад, влияющий на романтические реакции.</summary>
public enum RomanceFaithKind
{
    /// <summary>Ортодоксальный культ Великого Архитектора: обряд, сдержанность, семья.</summary>
    ArchitectOrthodox = 0,

    /// <summary>Реформистский Архитектор: вера через ремонт и обновление.</summary>
    ArchitectReformist = 1,

    /// <summary>Сектанты: закрытая община, недоверие к чужим.</summary>
    Sectant = 2,

    /// <summary>Племенной уклад: обычаи рода, танцы, обмен дарами.</summary>
    Tribal = 3,

    /// <summary>Орден Хранителей: знание, формальность, письма.</summary>
    Keeper = 4,

    /// <summary>Светский прагматик: без обрядов, но с уважением к личному выбору.</summary>
    Secular = 5,

    /// <summary>Вольные рейдеры: дерзость, свобода, ревность.</summary>
    Raider = 6,
}

/// <summary>Культурный уклад, влияющий на темп и публичность ухаживания.</summary>
public enum RomanceCultureKind
{
    /// <summary>Мегаполис: анонимность и быстрый темп.</summary>
    Metropolitan = 0,

    /// <summary>Орбитальная станция: теснота и слухи.</summary>
    Station = 1,

    /// <summary>Фронтир: практичность и выживание.</summary>
    Frontier = 2,

    /// <summary>Племенная культура: род, обряд, старшие.</summary>
    Tribal = 3,

    /// <summary>Корпоративная культура: статус и осторожность.</summary>
    Corporate = 4,

    /// <summary>Кочевая культура: дорога и свобода.</summary>
    Nomad = 5,
}

/// <summary>Профессия участника отношений (влияет на совместимость и подарки).</summary>
public enum RomanceProfessionKind
{
    /// <summary>Пилот.</summary>
    Pilot = 0,

    /// <summary>Повар.</summary>
    Cook = 1,

    /// <summary>Механик.</summary>
    Mechanic = 2,

    /// <summary>Учёный.</summary>
    Scientist = 3,

    /// <summary>Медик.</summary>
    Medic = 4,

    /// <summary>Солдат или охранник.</summary>
    Soldier = 5,

    /// <summary>Торговец.</summary>
    Trader = 6,

    /// <summary>Инженер.</summary>
    Engineer = 7,

    /// <summary>Ксенобиолог.</summary>
    Xenobiologist = 8,

    /// <summary>Священник или проповедник.</summary>
    Priest = 9,

    /// <summary>Контрабандист.</summary>
    Smuggler = 10,

    /// <summary>Рудокоп.</summary>
    Miner = 11,
}

/// <summary>Реакция NPC на романтическое действие.</summary>
public enum RomanceReactionKind
{
    /// <summary>В восторге.</summary>
    Delighted = 0,

    /// <summary>Польщён и рад.</summary>
    Pleased = 1,

    /// <summary>Смущён, но не против.</summary>
    Flustered = 2,

    /// <summary>Осторожен: нужно время или условия.</summary>
    Cautious = 3,

    /// <summary>Задет или оскорблён.</summary>
    Offended = 4,

    /// <summary>Отказывает прямо.</summary>
    Refused = 5,
}

/// <summary>Риск, который несёт романтическое действие.</summary>
public enum RomanceRiskKind
{
    /// <summary>Риск отказа.</summary>
    Rejection = 0,

    /// <summary>Риск ревности при свидетелях или втором партнёре.</summary>
    Jealousy = 1,

    /// <summary>Риск сплетен и слухов.</summary>
    Scandal = 2,

    /// <summary>Риск разрыва из-за обиды.</summary>
    Breakup = 3,

    /// <summary>Риск религиозного оскорбления.</summary>
    ReligiousOffense = 4,

    /// <summary>Риск раскрытия личного секрета.</summary>
    SecretExposure = 5,
}

/// <summary>Настройка приватности романтических предложений.</summary>
public enum RomancePrivacy
{
    /// <summary>Никто не может предлагать.</summary>
    Nobody = 0,

    /// <summary>Только друзья.</summary>
    Friends = 1,

    /// <summary>Только члены экипажа.</summary>
    Crew = 2,

    /// <summary>Все, кто не заблокирован.</summary>
    Everyone = 3,
}

/// <summary>Степень социальной связи для проверки приватности.</summary>
public enum RomanceSocialTie
{
    /// <summary>Незнакомец.</summary>
    Stranger = 0,

    /// <summary>Знакомый.</summary>
    Acquaintance = 1,

    /// <summary>Друг.</summary>
    Friend = 2,

    /// <summary>Член экипажа.</summary>
    Crew = 3,
}

/// <summary>Вид кооперативного романтического предложения.</summary>
public enum RomanceInviteKind
{
    /// <summary>Предложение ухаживания.</summary>
    Courtship = 0,

    /// <summary>Предложение обмена подарком.</summary>
    Gift = 1,

    /// <summary>Приглашение на свидание.</summary>
    Date = 2,

    /// <summary>Предложение парного титула.</summary>
    PairTitle = 3,

    /// <summary>Предложение разрыва отношений.</summary>
    Breakup = 4,
}

/// <summary>Состояние кооперативного приглашения.</summary>
public enum RomanceInviteState
{
    /// <summary>Ожидает ответа.</summary>
    Pending = 0,

    /// <summary>Принято.</summary>
    Accepted = 1,

    /// <summary>Отклонено без последствий.</summary>
    Declined = 2,

    /// <summary>Заблокировано получателем.</summary>
    Blocked = 3,

    /// <summary>Истекло по времени.</summary>
    Expired = 4,

    /// <summary>Отменено отправителем.</summary>
    Cancelled = 5,
}

/// <summary>Источник изменения романтического состояния.</summary>
public enum RomanceSource
{
    /// <summary>Начальное состояние из сида.</summary>
    Seed = 0,

    /// <summary>Романтическое действие.</summary>
    Action = 1,

    /// <summary>Подарок.</summary>
    Gift = 2,

    /// <summary>Свидание.</summary>
    Date = 3,

    /// <summary>Течение времени.</summary>
    Time = 4,

    /// <summary>Конфликт или ссора.</summary>
    Conflict = 5,

    /// <summary>Кооперативное взаимодействие.</summary>
    Coop = 6,

    /// <summary>Брак.</summary>
    Marriage = 7,

    /// <summary>Вдовство.</summary>
    Widowhood = 8,
}

/// <summary>Вид конфликта в отношениях.</summary>
public enum RomanceConflictKind
{
    /// <summary>Недостаток внимания.</summary>
    Neglect = 0,

    /// <summary>Ревность к другому.</summary>
    Jealousy = 1,

    /// <summary>Публичная сцена.</summary>
    PublicScene = 2,

    /// <summary>Нарушенное обещание.</summary>
    BrokenPromise = 3,

    /// <summary>Появление соперника.</summary>
    Rival = 4,
}

/// <summary>Причина разрыва для текста и последствий.</summary>
public enum RomanceBreakupReason
{
    /// <summary>Остыли чувства.</summary>
    DriftedApart = 0,

    /// <summary>Изменил или предал.</summary>
    Betrayal = 1,

    /// <summary>Не сошлись характерами.</summary>
    Incompatible = 2,

    /// <summary>Ревность и скандалы.</summary>
    Jealousy = 3,

    /// <summary>Разные дороги.</summary>
    DifferentPaths = 4,

    /// <summary>Религиозные или культурные запреты.</summary>
    FaithConflict = 5,
}
