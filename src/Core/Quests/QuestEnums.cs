using System;

namespace DarkSpace.Core.Quests;

/// <summary>Крупная категория задания (вкладка журнала и группа фильтра).</summary>
public enum QuestKind
{
    /// <summary>Сюжетная кампания и главы.</summary>
    Story = 0,

    /// <summary>Побочные цепочки и поручения.</summary>
    Side = 1,

    /// <summary>Личные поручения конкретного NPC/жителя.</summary>
    Personal = 2,

    /// <summary>Повторяемые активности и контракты-деятельности.</summary>
    Activity = 3,

    /// <summary>Сезонные и динамические события.</summary>
    Seasonal = 4,
}

/// <summary>Тип задания/активности: определяет род деятельности и подачу в журнале.</summary>
public enum QuestType
{
    /// <summary>Сюжетная глава кампании.</summary>
    Story = 0,

    /// <summary>Побочное задание.</summary>
    Side = 1,

    /// <summary>Личное поручение жителя или NPC.</summary>
    PersonalNpc = 2,

    /// <summary>Фракционное задание.</summary>
    Faction = 3,

    /// <summary>Религиозное задание и паломничество.</summary>
    Religion = 4,

    /// <summary>Расследование или тайна.</summary>
    Investigation = 5,

    /// <summary>Разведка и сканирование.</summary>
    Survey = 6,

    /// <summary>Доставка и курьерская работа.</summary>
    Delivery = 7,

    /// <summary>Сопровождение.</summary>
    Escort = 8,

    /// <summary>Охота на фауну, пиратов или конкретную цель.</summary>
    Bounty = 9,

    /// <summary>Спасение людей или имущества.</summary>
    Rescue = 10,

    /// <summary>Ремонт и утилизация обломков.</summary>
    Repair = 11,

    /// <summary>Дипломатия и переговоры.</summary>
    Diplomacy = 12,

    /// <summary>Крафт и сборка.</summary>
    Craft = 13,

    /// <summary>Кулинария и напитки.</summary>
    Cooking = 14,

    /// <summary>Торговля и рыночные заказы.</summary>
    Trade = 15,

    /// <summary>Археология и реликвии.</summary>
    Archaeology = 16,

    /// <summary>Исследование, фотоохота и любопытные места.</summary>
    Exploration = 17,

    /// <summary>Гонки, спидран и испытания на время.</summary>
    Race = 18,

    /// <summary>Сезонное или динамическое событие.</summary>
    Seasonal = 19,
}

/// <summary>Каталог QuestType: число значений (для валидации и тестов).</summary>
public static class QuestTypes
{
    /// <summary>Все определённые типы заданий.</summary>
    public static readonly QuestType[] All =
    {
        QuestType.Story,
        QuestType.Side,
        QuestType.PersonalNpc,
        QuestType.Faction,
        QuestType.Religion,
        QuestType.Investigation,
        QuestType.Survey,
        QuestType.Delivery,
        QuestType.Escort,
        QuestType.Bounty,
        QuestType.Rescue,
        QuestType.Repair,
        QuestType.Diplomacy,
        QuestType.Craft,
        QuestType.Cooking,
        QuestType.Trade,
        QuestType.Archaeology,
        QuestType.Exploration,
        QuestType.Race,
        QuestType.Seasonal,
    };

    /// <summary>Возвращает русское название типа для UI.</summary>
    /// <param name="type">Тип задания.</param>
    public static string Title(QuestType type) => type switch
    {
        QuestType.Story => "СЮЖЕТ",
        QuestType.Side => "ПОБОЧНОЕ",
        QuestType.PersonalNpc => "ЛИЧНОЕ",
        QuestType.Faction => "ФРАКЦИЯ",
        QuestType.Religion => "ПАЛОМНИЧЕСТВО",
        QuestType.Investigation => "РАССЛЕДОВАНИЕ",
        QuestType.Survey => "РАЗВЕДКА",
        QuestType.Delivery => "ДОСТАВКА",
        QuestType.Escort => "ЭСКОРТ",
        QuestType.Bounty => "ОХОТА",
        QuestType.Rescue => "СПАСЕНИЕ",
        QuestType.Repair => "РЕМОНТ",
        QuestType.Diplomacy => "ПЕРЕГОВОРЫ",
        QuestType.Craft => "КРАФТ",
        QuestType.Cooking => "КУЛИНАРИЯ",
        QuestType.Trade => "ТОРГОВЛЯ",
        QuestType.Archaeology => "АРХЕОЛОГИЯ",
        QuestType.Exploration => "ИССЛЕДОВАНИЕ",
        QuestType.Race => "ГОНКА",
        QuestType.Seasonal => "СЕЗОН",
        _ => "ЗАДАНИЕ",
    };

    /// <summary>Категория журнала по умолчанию для типа.</summary>
    /// <param name="type">Тип задания.</param>
    public static QuestKind DefaultKind(QuestType type) => type switch
    {
        QuestType.Story => QuestKind.Story,
        QuestType.PersonalNpc => QuestKind.Personal,
        QuestType.Seasonal => QuestKind.Seasonal,
        QuestType.Race or QuestType.Survey or QuestType.Craft or QuestType.Cooking or QuestType.Trade
            or QuestType.Exploration or QuestType.Delivery or QuestType.Bounty => QuestKind.Activity,
        _ => QuestKind.Side,
    };
}

/// <summary>Статус записи задания в журнале.</summary>
public enum QuestStatus
{
    /// <summary>Предложено игроку, ещё не принято.</summary>
    Offered = 0,

    /// <summary>Активно и выполняется.</summary>
    Active = 1,

    /// <summary>Все обязательные цели выполнены, нужен отчёт/сдача.</summary>
    ReadyToReturn = 2,

    /// <summary>Завершено успешно.</summary>
    Completed = 3,

    /// <summary>Провалено (срок, смерть цели, провал условия).</summary>
    Failed = 4,

    /// <summary>Отклонено или оставлено игроком.</summary>
    Abandoned = 5,

    /// <summary>Срок истёк.</summary>
    Expired = 6,

    /// <summary>Отложено игроком до лучших времён.</summary>
    Deferred = 7,

    /// <summary>Отказ NPC/игрока от предложения.</summary>
    Declined = 8,
}

/// <summary>Тип цели (объектива) задания.</summary>
public enum QuestObjectiveKind
{
    /// <summary>Посетить место/якорь.</summary>
    Visit = 0,

    /// <summary>Пристыковаться.</summary>
    Dock = 1,

    /// <summary>Приземлиться.</summary>
    Land = 2,

    /// <summary>Отсканировать цель.</summary>
    Scan = 3,

    /// <summary>Собрать предметы/образцы.</summary>
    Collect = 4,

    /// <summary>Доставить груз или сообщение.</summary>
    Deliver = 5,

    /// <summary>Поговорить с NPC.</summary>
    Talk = 6,

    /// <summary>Вернуться к NPC/заказчику с отчётом.</summary>
    Return = 7,

    /// <summary>Защитить точку/объект.</summary>
    Defend = 8,

    /// <summary>Сопроводить цель.</summary>
    Escort = 9,

    /// <summary>Построить/собрать объект.</summary>
    Build = 10,

    /// <summary>Приготовить блюдо.</summary>
    Cook = 11,

    /// <summary>Сварить напиток.</summary>
    Brew = 12,

    /// <summary>Сделать снимок.</summary>
    Photo = 13,

    /// <summary>Пройти гонку/маршрут.</summary>
    Race = 14,

    /// <summary>Уложиться в лимит времени.</summary>
    TimeTrial = 15,

    /// <summary>Провести расследование/найти улики.</summary>
    Investigate = 16,

    /// <summary>Сделать выбор (ветвление).</summary>
    Choice = 17,

    /// <summary>Спасти людей или имущество.</summary>
    Rescue = 18,

    /// <summary>Обезвредить цель/фауну/пиратов.</summary>
    Bounty = 19,
}

/// <summary>Тип места/якоря, к которому привязано задание.</summary>
public enum QuestLocationKind
{
    /// <summary>Любое место.</summary>
    Any = 0,

    /// <summary>Орбитальная станция или хаб.</summary>
    Station = 1,

    /// <summary>Город.</summary>
    City = 2,

    /// <summary>Поселение/племя.</summary>
    Settlement = 3,

    /// <summary>Поверхность планеты.</summary>
    PlanetSurface = 4,

    /// <summary>Орбита планеты.</summary>
    PlanetOrbit = 5,

    /// <summary>Звёздная система.</summary>
    StarSystem = 6,

    /// <summary>Руины/древний объект.</summary>
    Ruin = 7,

    /// <summary>Глубокий космос и аномалии.</summary>
    DeepSpace = 8,

    /// <summary>Рынок/торговая площадка.</summary>
    Market = 9,

    /// <summary>Храм/святыня.</summary>
    Temple = 10,

    /// <summary>Мастерская/верстак.</summary>
    Workshop = 11,
}

/// <summary>Культурная рамка, к которой привязано задание или NPC.</summary>
public enum QuestCulture
{
    /// <summary>Любая культура.</summary>
    Any = 0,

    /// <summary>Фронтир: вольные колонисты и торговцы.</summary>
    Frontier = 1,

    /// <summary>Воинская культура: честь, сила, вызов.</summary>
    Martial = 2,

    /// <summary>Религиозная культура: обряд, святыни, смирение.</summary>
    Devout = 3,

    /// <summary>Торговая культура: сделка и выгода.</summary>
    Mercantile = 4,

    /// <summary>Кочевая культура: дорога, обычай, гость.</summary>
    Nomadic = 5,

    /// <summary>Научная культура: данные и эксперимент.</summary>
    Scientific = 6,
}

/// <summary>Религиозная/мировоззренческая рамка задания.</summary>
public enum QuestFaith
{
    /// <summary>Любая вера или её отсутствие.</summary>
    Any = 0,

    /// <summary>Приход Великого Архитектора.</summary>
    Architect = 1,

    /// <summary>Орден Хранителей.</summary>
    Keepers = 2,

    /// <summary>Культ Пустоты/Синдиката.</summary>
    Void = 3,

    /// <summary>Культ предков.</summary>
    Ancestors = 4,

    /// <summary>Светский разум.</summary>
    Reason = 5,

    /// <summary>Паломническая вера.</summary>
    Pilgrim = 6,
}

/// <summary>Тема личного поручения жителя/NPC.</summary>
public enum PersonalQuestTheme
{
    /// <summary>Пропал человек или питомец.</summary>
    MissingPerson = 0,

    /// <summary>Долг или украденное имущество.</summary>
    Debt = 1,

    /// <summary>Мечта, требующая редкой вещи или поступка.</summary>
    Dream = 2,

    /// <summary>Обида и старый спор.</summary>
    Grudge = 3,

    /// <summary>Подарок для близкого человека.</summary>
    Gift = 4,

    /// <summary>Романтическое признание или свидание.</summary>
    Romance = 5,

    /// <summary>Паломничество и обряд.</summary>
    Faith = 6,

    /// <summary>Семейная реликвия.</summary>
    Family = 7,

    /// <summary>Починить сломанную вещь.</summary>
    Repair = 8,

    /// <summary>Семейный рецепт или редкое блюдо.</summary>
    Recipe = 9,

    /// <summary>Слух и тайна, которую нужно проверить.</summary>
    Rumor = 10,

    /// <summary>Спасение из беды.</summary>
    Rescue = 11,

    /// <summary>Тоска по дому и весточка родным.</summary>
    Homesick = 12,

    /// <summary>Соперничество и вызов.</summary>
    Rivalry = 13,
}

/// <summary>Повторяемость задания.</summary>
public enum QuestRepeatMode
{
    /// <summary>Уникальное, один раз.</summary>
    Unique = 0,

    /// <summary>Можно повторять после завершения/кулдауна.</summary>
    Repeatable = 1,

    /// <summary>Сезонное/динамическое, перегенерируется в сезон.</summary>
    Seasonal = 2,
}

/// <summary>Уровень риска задания (для карточки и предупреждений).</summary>
public enum QuestRiskLevel
{
    /// <summary>Без риска.</summary>
    None = 0,

    /// <summary>Низкий риск.</summary>
    Low = 1,

    /// <summary>Средний риск.</summary>
    Medium = 2,

    /// <summary>Высокий риск.</summary>
    High = 3,

    /// <summary>Крайний риск.</summary>
    Extreme = 4,
}

/// <summary>Сезон/фаза года для динамических активностей.</summary>
public enum QuestSeason
{
    /// <summary>Весна.</summary>
    Spring = 0,

    /// <summary>Лето.</summary>
    Summer = 1,

    /// <summary>Осень.</summary>
    Autumn = 2,

    /// <summary>Зима.</summary>
    Winter = 3,
}

/// <summary>Хелперы для перечислений квестов.</summary>
public static class QuestEnumText
{
    /// <summary>Проверяет, что значение перечисления определено.</summary>
    public static bool IsDefined<T>(T value) where T : struct, Enum => Enum.IsDefined(typeof(T), value);

    /// <summary>Русское название статуса для журнала.</summary>
    public static string StatusTitle(QuestStatus status) => status switch
    {
        QuestStatus.Offered => "доступно",
        QuestStatus.Active => "активно",
        QuestStatus.ReadyToReturn => "готово к сдаче",
        QuestStatus.Completed => "завершено",
        QuestStatus.Failed => "провалено",
        QuestStatus.Abandoned => "оставлено",
        QuestStatus.Expired => "срок истёк",
        QuestStatus.Deferred => "отложено",
        QuestStatus.Declined => "отклонено",
        _ => "неизвестно",
    };

    /// <summary>Русское название риска.</summary>
    public static string RiskTitle(QuestRiskLevel risk) => risk switch
    {
        QuestRiskLevel.None => "без риска",
        QuestRiskLevel.Low => "низкий риск",
        QuestRiskLevel.Medium => "средний риск",
        QuestRiskLevel.High => "высокий риск",
        QuestRiskLevel.Extreme => "крайний риск",
        _ => "риск",
    };

    /// <summary>Русское название культуры.</summary>
    public static string CultureTitle(QuestCulture culture) => culture switch
    {
        QuestCulture.Any => "любая",
        QuestCulture.Frontier => "фронтир",
        QuestCulture.Martial => "воинская",
        QuestCulture.Devout => "благочестивая",
        QuestCulture.Mercantile => "торговая",
        QuestCulture.Nomadic => "кочевая",
        QuestCulture.Scientific => "научная",
        _ => "культура",
    };

    /// <summary>Русское название веры.</summary>
    public static string FaithTitle(QuestFaith faith) => faith switch
    {
        QuestFaith.Any => "любая",
        QuestFaith.Architect => "Приход Архитектора",
        QuestFaith.Keepers => "Орден Хранителей",
        QuestFaith.Void => "Пустота",
        QuestFaith.Ancestors => "предки",
        QuestFaith.Reason => "разум",
        QuestFaith.Pilgrim => "паломничество",
        _ => "вера",
    };

    /// <summary>Русское название темы личного поручения.</summary>
    public static string ThemeTitle(PersonalQuestTheme theme) => theme switch
    {
        PersonalQuestTheme.MissingPerson => "пропажа",
        PersonalQuestTheme.Debt => "долг",
        PersonalQuestTheme.Dream => "мечта",
        PersonalQuestTheme.Grudge => "обида",
        PersonalQuestTheme.Gift => "подарок",
        PersonalQuestTheme.Romance => "романтика",
        PersonalQuestTheme.Faith => "вера",
        PersonalQuestTheme.Family => "семья",
        PersonalQuestTheme.Repair => "ремонт",
        PersonalQuestTheme.Recipe => "рецепт",
        PersonalQuestTheme.Rumor => "слух",
        PersonalQuestTheme.Rescue => "спасение",
        PersonalQuestTheme.Homesick => "тоска по дому",
        PersonalQuestTheme.Rivalry => "соперничество",
        _ => "поручение",
    };

    /// <summary>Русское название типа места.</summary>
    public static string LocationTitle(QuestLocationKind location) => location switch
    {
        QuestLocationKind.Any => "любое место",
        QuestLocationKind.Station => "станция",
        QuestLocationKind.City => "город",
        QuestLocationKind.Settlement => "поселение",
        QuestLocationKind.PlanetSurface => "поверхность планеты",
        QuestLocationKind.PlanetOrbit => "орбита планеты",
        QuestLocationKind.StarSystem => "звёздная система",
        QuestLocationKind.Ruin => "руины",
        QuestLocationKind.DeepSpace => "глубокий космос",
        QuestLocationKind.Market => "рынок",
        QuestLocationKind.Temple => "храм",
        QuestLocationKind.Workshop => "мастерская",
        _ => "место",
    };

    /// <summary>Русское название типа цели.</summary>
    public static string ObjectiveTitle(QuestObjectiveKind kind) => kind switch
    {
        QuestObjectiveKind.Visit => "посетить",
        QuestObjectiveKind.Dock => "стыковка",
        QuestObjectiveKind.Land => "посадка",
        QuestObjectiveKind.Scan => "сканировать",
        QuestObjectiveKind.Collect => "собрать",
        QuestObjectiveKind.Deliver => "доставить",
        QuestObjectiveKind.Talk => "поговорить",
        QuestObjectiveKind.Return => "вернуться с отчётом",
        QuestObjectiveKind.Defend => "защитить",
        QuestObjectiveKind.Escort => "сопроводить",
        QuestObjectiveKind.Build => "построить",
        QuestObjectiveKind.Cook => "приготовить",
        QuestObjectiveKind.Brew => "сварить",
        QuestObjectiveKind.Photo => "сфотографировать",
        QuestObjectiveKind.Race => "пройти трассу",
        QuestObjectiveKind.TimeTrial => "уложиться во время",
        QuestObjectiveKind.Investigate => "расследовать",
        QuestObjectiveKind.Choice => "сделать выбор",
        QuestObjectiveKind.Rescue => "спасти",
        QuestObjectiveKind.Bounty => "обезвредить",
        _ => "цель",
    };
}
