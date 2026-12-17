namespace DarkSpace.Core.Gifting;

/// <summary>Категория подарка для поселений, племён и NPC.</summary>
public enum GiftCategory
{
    /// <summary>Еда (приготовленная, пайки, съестные припасы).</summary>
    Food = 0,

    /// <summary>Фрукты, ягоды и собранные плоды.</summary>
    Fruit = 1,

    /// <summary>Вода и питьё.</summary>
    Water = 2,

    /// <summary>Сырьё и ресурсы (руда, древесина, камень, кристаллы).</summary>
    Resources = 3,

    /// <summary>Инструменты, приборы и снаряжение.</summary>
    Tools = 4,

    /// <summary>Украшения, бусы, металлические и каменные безделушки.</summary>
    Jewelry = 5,

    /// <summary>Ткань, волокно, одежда и тёплые материалы.</summary>
    Fabric = 6,

    /// <summary>Оружие и боевые припасы.</summary>
    Weapons = 7,

    /// <summary>Артефакты и реликвии.</summary>
    Artifacts = 8,

    /// <summary>Книги, записи, знания и чертежи.</summary>
    BooksKnowledge = 9,

    /// <summary>Игрушки и забавы.</summary>
    Toys = 10,

    /// <summary>Странные и непонятные предметы.</summary>
    StrangeItems = 11,
}

/// <summary>Итог вручения подарка поселению или NPC.</summary>
public enum GiftOutcome
{
    /// <summary>Подарок принят с благодарностью.</summary>
    Accepted = 0,

    /// <summary>Подарок принят с восторгом (максимальная уместность).</summary>
    Delighted = 1,

    /// <summary>Подарок принят, но получатель не понял, что с ним делать.</summary>
    Awkward = 2,

    /// <summary>Подарок отклонён без оскорбления.</summary>
    Refused = 3,

    /// <summary>Подарок сочтён оскорблением.</summary>
    Offended = 4,
}

/// <summary>Причина отказа или оскорбления (для Accepted/Delighted — <see cref="None"/>).</summary>
public enum GiftRefusalReason
{
    /// <summary>Причины нет: подарок принят.</summary>
    None = 0,

    /// <summary>В руинах или покинутом поселении некому принимать дар.</summary>
    NoInhabitants = 1,

    /// <summary>Некорректный подарок (нулевое количество или пустое имя).</summary>
    InvalidGift = 2,

    /// <summary>Скоропортящийся подарок испорчен.</summary>
    Spoiled = 3,

    /// <summary>Получатель настроен враждебно (репутация слишком низкая).</summary>
    Hostile = 4,

    /// <summary>Отношения недостаточно хороши для дара.</summary>
    LowReputation = 5,

    /// <summary>Подарок не подходит получателю по уровню, культуре или среде.</summary>
    PoorFit = 6,

    /// <summary>Подарок нарушает религиозный или культурный запрет.</summary>
    Taboo = 7,

    /// <summary>Воинственные получатели сочли «милостыню» оскорблением.</summary>
    WarlikeInsult = 8,
}

/// <summary>Технологическая полоса получателя для быстрых правил уместности.</summary>
public enum GiftTechBand
{
    /// <summary>Примитивный уровень: камень, бронза, племена.</summary>
    Primitive = 0,

    /// <summary>Развивающийся уровень: промышленность и информация.</summary>
    Developing = 1,

    /// <summary>Развитый уровень: межпланетные и звёздные поселения.</summary>
    Developed = 2,

    /// <summary>Уровень Архитектора: летающие города, орбитальные мегаструктуры.</summary>
    Transcendent = 3,
}

/// <summary>Условная религия/культ получателя (влияет на уместность дара).</summary>
public enum GiftReligion
{
    /// <summary>Нет выраженного культа.</summary>
    None = 0,

    /// <summary>Культ предков.</summary>
    Ancestors = 1,

    /// <summary>Почитание Великого Архитектора и его молчания.</summary>
    Architect = 2,

    /// <summary>Солярный культ: солнце, свет, тепло.</summary>
    Sun = 3,

    /// <summary>Культ Пустоты и дальнего космоса.</summary>
    Void = 4,

    /// <summary>Культ машин и механизмов.</summary>
    Machine = 5,
}

/// <summary>Тип атмосферы получателя (влияет на ценность еды, воды и тканей).</summary>
public enum GiftAtmosphere
{
    /// <summary>Вакуум или почти безвоздушное тело.</summary>
    Vacuum = 0,

    /// <summary>Тонкая разреженная атмосфера.</summary>
    Thin = 1,

    /// <summary>Пригодная для дыхания атмосфера.</summary>
    Breathable = 2,

    /// <summary>Плотная атмосфера экзотического или иного типа.</summary>
    Dense = 3,

    /// <summary>Токсичная или агрессивная атмосфера.</summary>
    Toxic = 4,

    /// <summary>Сверхплотная атмосфера газового гиганта.</summary>
    Supercritical = 5,
}

/// <summary>Вид ответного дара.</summary>
public enum ReciprocalGiftKind
{
    /// <summary>Ожерелье (может быть редким коллекционным).</summary>
    Necklace = 0,

    /// <summary>Амулет (может быть редким коллекционным).</summary>
    Amulet = 1,

    /// <summary>Фрукты и плоды.</summary>
    Fruit = 2,

    /// <summary>Травы и растения.</summary>
    Herbs = 3,

    /// <summary>Местная поделка.</summary>
    Craft = 4,

    /// <summary>Тотем.</summary>
    Totem = 5,

    /// <summary>Рецепт (ссылка на кулинарный рецепт).</summary>
    Recipe = 6,

    /// <summary>Карта окрестностей.</summary>
    Map = 7,

    /// <summary>Слух или сплетня.</summary>
    Rumor = 8,

    /// <summary>Чертёж или схема.</summary>
    Blueprint = 9,

    /// <summary>Технология или готовое устройство.</summary>
    Technology = 10,

    /// <summary>Товары и ресурсы.</summary>
    Goods = 11,
}

/// <summary>Способ вручения ответного дара при визите.</summary>
public enum ReciprocalGiftDelivery
{
    /// <summary>Дар приносят прямо к кораблю.</summary>
    ToShip = 0,

    /// <summary>Дар выкладывают у входа в поселение.</summary>
    AtEntrance = 1,

    /// <summary>Дар передают в руки.</summary>
    InHands = 2,
}

/// <summary>Событие журнала получателя (данные для дневника/СМИ/отношений).</summary>
public enum GiftLedgerEventKind
{
    /// <summary>Подарок предложен (без изменения состояния).</summary>
    Offered = 0,

    /// <summary>Подарок принят.</summary>
    Accepted = 1,

    /// <summary>Подарок принят с восторгом.</summary>
    Delighted = 2,

    /// <summary>Подарок принят с непониманием.</summary>
    Awkward = 3,

    /// <summary>Подарок отклонён.</summary>
    Refused = 4,

    /// <summary>Подарок сочтён оскорблением.</summary>
    Offended = 5,

    /// <summary>Ответный дар поставлен в очередь.</summary>
    Queued = 6,

    /// <summary>Ответный дар получен.</summary>
    Collected = 7,

    /// <summary>Память о подарках забыта из-за долгого отсутствия.</summary>
    Forgotten = 8,

    /// <summary>Отношения ухудшились, и память о дарах сброшена.</summary>
    RelationsWorsened = 9,
}

/// <summary>Речевой стиль получателя для шаблонов реакций.</summary>
public enum GiftReactionStyle
{
    /// <summary>Примитивное племя или стойбище.</summary>
    Primitive = 0,

    /// <summary>Развитое светское поселение.</summary>
    Developed = 1,

    /// <summary>Воинственный уклад (касты, военная экономика, тревога).</summary>
    Warlike = 2,

    /// <summary>Теократия и религиозный уклад.</summary>
    Devout = 3,

    /// <summary>Гильдии и корпорации.</summary>
    Mercantile = 4,

    /// <summary>Кочевники и вольные караваны.</summary>
    Nomad = 5,
}
