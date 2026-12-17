namespace DarkSpace.Core.Population;

/// <summary>Тип населённого места, для которого строится население.</summary>
public enum PopulationSiteKind
{
    /// <summary>Орбитальная или доковая станция.</summary>
    Station = 0,

    /// <summary>Город на поверхности/в куполе.</summary>
    City = 1,

    /// <summary>Поселение/деревня/племя/шахтёрский посёлок.</summary>
    Settlement = 2,

    /// <summary>Столица/крупный административный центр.</summary>
    Capital = 3,

    /// <summary>Небольшой аванпост/застава/форпост.</summary>
    Outpost = 4,

    /// <summary>Караван/мобильная торговая группа (кочующее население).</summary>
    Caravan = 5,
}

/// <summary>Условный размер населённого места (влияет на число рас, кварталов и слотов).</summary>
public enum PopulationSizeClass
{
    /// <summary>Маленькое поселение/аванпост: локальный состав.</summary>
    Small = 0,

    /// <summary>Среднее место: доминирующая раса и 1–2 меньшинства.</summary>
    Medium = 1,

    /// <summary>Крупное место: гарантированное многорасовое население.</summary>
    Large = 2,
}

/// <summary>Специализация станции (влияет на роли, фракции и миграцию).</summary>
public enum PopulationStationType
{
    /// <summary>Не задано (для городов/поселений/караванов).</summary>
    None = 0,

    /// <summary>Торговый узел.</summary>
    TradeHub = 1,

    /// <summary>Военная станция/база.</summary>
    Military = 2,

    /// <summary>Религиозная станция/обитель.</summary>
    Religious = 3,

    /// <summary>Шахтёрская/добывающая станция.</summary>
    Mining = 4,

    /// <summary>Научная станция.</summary>
    Research = 5,

    /// <summary>Фронтирная станция.</summary>
    Frontier = 6,

    /// <summary>Промышленная станция.</summary>
    Industrial = 7,

    /// <summary>Курортная/развлекательная станция.</summary>
    Resort = 8,
}

/// <summary>Характер атмосферы/среды места (влияет на маски и снаряжение населения).</summary>
public enum PopulationAtmosphere
{
    /// <summary>Пригодная для дыхания смесь.</summary>
    Breathable = 0,

    /// <summary>Разреженная атмосфера.</summary>
    Thin = 1,

    /// <summary>Токсичная атмосфера.</summary>
    Toxic = 2,

    /// <summary>Коррозионная/кислотная среда.</summary>
    Corrosive = 3,

    /// <summary>Вакуум/станция без общей атмосферы.</summary>
    Vacuum = 4,

    /// <summary>Высокое давление/плотная среда.</summary>
    HighPressure = 5,

    /// <summary>Подповерхностный/подводный купол.</summary>
    Subsurface = 6,

    /// <summary>Плазменная/энергетическая среда (газовые гиганты, короны).</summary>
    Plasma = 7,
}

/// <summary>Тип квартала/зоны населённого места.</summary>
public enum PopulationDistrictKind
{
    /// <summary>Доки/шлюзы/причалы.</summary>
    Docking = 0,

    /// <summary>Рынок/лавки.</summary>
    Market = 1,

    /// <summary>Жилой квартал.</summary>
    Residential = 2,

    /// <summary>Храм/молельня.</summary>
    Temple = 3,

    /// <summary>Посольский квартал.</summary>
    Embassy = 4,

    /// <summary>Торговый квартал/конторы.</summary>
    TradeQuarter = 5,

    /// <summary>Промышленная/ремонтная зона.</summary>
    Industrial = 6,

    /// <summary>Квартал диаспоры/переселенцев.</summary>
    HarborQuarters = 7,

    /// <summary>Транзитная зона/главный проход/ворота.</summary>
    Transit = 8,
}

/// <summary>Присутствие расы/группы в населённом месте (без «расовой иерархии»).</summary>
public enum PopulationPresence
{
    /// <summary>Местная/доминирующая община.</summary>
    Local = 0,

    /// <summary>Меньшинство.</summary>
    Minority = 1,

    /// <summary>Диаспора/квартал переселенцев.</summary>
    Diaspora = 2,

    /// <summary>Посольство/официальное представительство.</summary>
    Embassy = 3,

    /// <summary>Паломники.</summary>
    Pilgrim = 4,

    /// <summary>Сезонные мигранты/работники.</summary>
    Seasonal = 5,

    /// <summary>Торговые/караванные гости.</summary>
    Trader = 6,

    /// <summary>Редкие/уникальные визитёры.</summary>
    Rare = 7,

    /// <summary>Политически враждебная/криминальная группа (не по признаку расы).</summary>
    Hostile = 8,
}

/// <summary>Тип общинного анклава в населённом месте.</summary>
public enum PopulationEnclaveKind
{
    /// <summary>Квартал диаспоры.</summary>
    DiasporaQuarter = 0,

    /// <summary>Посольство.</summary>
    Embassy = 1,

    /// <summary>Храм/приход.</summary>
    Temple = 2,

    /// <summary>Рынок общины.</summary>
    Market = 3,

    /// <summary>Торговый квартал/контора.</summary>
    TradeQuarter = 4,
}

/// <summary>Отношение NPC/общины к игроку (без агрессии по умолчанию).</summary>
public enum PopulationAttitude
{
    /// <summary>Дружелюбное.</summary>
    Friendly = 0,

    /// <summary>Тёплое.</summary>
    Warm = 1,

    /// <summary>Нейтральное.</summary>
    Neutral = 2,

    /// <summary>Настороженное.</summary>
    Wary = 3,

    /// <summary>Прохладное.</summary>
    Cold = 4,

    /// <summary>Подозрительное.</summary>
    Suspicious = 5,

    /// <summary>Враждебное (политическое/криминальное).</summary>
    Hostile = 6,
}

/// <summary>Уровень детализации (LOD) населения в бесшовном мире.</summary>
public enum PopulationLod
{
    /// <summary>Активный NPC: полная карточка, расписание, диалог/торговля, близко к камере/игроку.</summary>
    Active = 0,

    /// <summary>Видимый NPC: полная внешность и реплики, но без активных взаимодействий.</summary>
    Visible = 1,

    /// <summary>Фоновый NPC: только краткая запись (раса/роль/якорь) для массовки/статистики.</summary>
    Background = 2,

    /// <summary>Не резидент: не генерируется и не хранится до приближения.</summary>
    Culled = 3,
}

/// <summary>Рабочая смена NPC.</summary>
public enum PopulationShift
{
    /// <summary>Рассвет/ранняя смена.</summary>
    Dawn = 0,

    /// <summary>Дневная смена.</summary>
    Day = 1,

    /// <summary>Вечерняя смена.</summary>
    Evening = 2,

    /// <summary>Ночная смена.</summary>
    Night = 3,

    /// <summary>Отдых/вне смены.</summary>
    Rest = 4,
}

/// <summary>Характер голоса NPC для TTS/процедурных блипов (данные без синтеза).</summary>
public enum PopulationVoiceCharacter
{
    /// <summary>Ровный нейтральный голос.</summary>
    Neutral = 0,

    /// <summary>Гулкий резонирующий.</summary>
    Resonant = 1,

    /// <summary>Низкий рычащий.</summary>
    Growl = 2,

    /// <summary>Тихий шёпот.</summary>
    Whisper = 3,

    /// <summary>Певучий/тянущий гласные.</summary>
    Chant = 4,

    /// <summary>Жужжащий/технический.</summary>
    Buzz = 5,

    /// <summary>Вибрирующий/переливчатый.</summary>
    Warble = 6,

    /// <summary>Щёлкающий.</summary>
    Click = 7,
}

/// <summary>Темп речи NPC.</summary>
public enum PopulationSpeechPace
{
    /// <summary>Медленный, размеренный.</summary>
    Slow = 0,

    /// <summary>Неторопливый.</summary>
    Measured = 1,

    /// <summary>Обычный.</summary>
    Normal = 2,

    /// <summary>Бодрый.</summary>
    Brisk = 3,

    /// <summary>Быстрый/строчащий.</summary>
    Rapid = 4,
}

/// <summary>Телосложение процедурной модели NPC.</summary>
public enum PopulationBodyBuild
{
    /// <summary>Худощавое.</summary>
    Slender = 0,

    /// <summary>Среднее.</summary>
    Average = 1,

    /// <summary>Плотное/широкое.</summary>
    Broad = 2,

    /// <summary>Массивное.</summary>
    Hulking = 3,

    /// <summary>Невысокое/компактное.</summary>
    Small = 4,

    /// <summary>Парящее/энергетическое.</summary>
    Floating = 5,
}

/// <summary>Тип поверхности тела/кожи для PS1-описателя внешности.</summary>
public enum PopulationSurfaceKind
{
    /// <summary>Гладкая кожа.</summary>
    Smooth = 0,

    /// <summary>Чешуя.</summary>
    Scaly = 1,

    /// <summary>Хитин.</summary>
    Chitin = 2,

    /// <summary>Мех/ворс.</summary>
    Fur = 3,

    /// <summary>Перья.</summary>
    Feathers = 4,

    /// <summary>Кристаллическая/минеральная поверхность.</summary>
    Crystalline = 5,

    /// <summary>Синтетическая/пластиковая оболочка.</summary>
    Synthetic = 6,

    /// <summary>Энергетическая/плазменная оболочка.</summary>
    Energy = 7,

    /// <summary>Мицелиальная/грибковая поверхность.</summary>
    Mycelial = 8,

    /// <summary>Влажная амфибийная кожа.</summary>
    Amphibian = 9,
}

/// <summary>Форма ушей/боковых органов.</summary>
public enum PopulationEarKind
{
    /// <summary>Нет выраженных ушей.</summary>
    None = 0,

    /// <summary>Круглые.</summary>
    Round = 1,

    /// <summary>Заострённые.</summary>
    Pointed = 2,

    /// <summary>Плавники.</summary>
    Fin = 3,

    /// <summary>Усики/антенны.</summary>
    Antennae = 4,

    /// <summary>Веерные гребни.</summary>
    Frills = 5,

    /// <summary>Реснички/щупальца.</summary>
    Cilia = 6,
}

/// <summary>Украшение/орган на голове.</summary>
public enum PopulationHeadOrnament
{
    /// <summary>Нет.</summary>
    None = 0,

    /// <summary>Рога.</summary>
    Horns = 1,

    /// <summary>Гребень.</summary>
    Crest = 2,

    /// <summary>Усики/антенны.</summary>
    Antennae = 3,

    /// <summary>Ореол/энергетическое кольцо.</summary>
    Halo = 4,

    /// <summary>Костяные/броневые пластины.</summary>
    Plates = 5,

    /// <summary>Жаберные/кожные складки.</summary>
    Frills = 6,

    /// <summary>Корона/статусный венец.</summary>
    Crown = 7,
}

/// <summary>Маска/защита лица.</summary>
public enum PopulationMaskKind
{
    /// <summary>Нет.</summary>
    None = 0,

    /// <summary>Респиратор.</summary>
    Respirator = 1,

    /// <summary>Визор/очки.</summary>
    Visor = 2,

    /// <summary>Ритуальная маска.</summary>
    RitualMask = 3,

    /// <summary>Сварочная маска.</summary>
    WeldingMask = 4,

    /// <summary>Вуаль/тканевая повязка.</summary>
    Veil = 5,

    /// <summary>Кислородный ребризер.</summary>
    Rebreather = 6,
}

/// <summary>Тип одежды/формы NPC.</summary>
public enum PopulationOutfitKind
{
    /// <summary>Рабочий жилет.</summary>
    WorkVest = 0,

    /// <summary>Униформа.</summary>
    Uniform = 1,

    /// <summary>Роба.</summary>
    Robe = 2,

    /// <summary>Купеческое пальто.</summary>
    MerchantCoat = 3,

    /// <summary>Деловой костюм.</summary>
    Suit = 4,

    /// <summary>Плащ.</summary>
    Cloak = 5,

    /// <summary>Фартук.</summary>
    Apron = 6,

    /// <summary>Паломнические обмотки.</summary>
    PilgrimWrap = 7,

    /// <summary>Дипломатическое платье/одеяние.</summary>
    DiplomaticDress = 8,

    /// <summary>Броня/защитный комплект.</summary>
    Armor = 9,

    /// <summary>Утилитарный комбинезон.</summary>
    UtilitySuit = 10,

    /// <summary>Тяжёлый скафандр.</summary>
    Hardsuit = 11,
}

/// <summary>Особая (редкая) роль NPC, встречающаяся не в каждом слоте.</summary>
public enum PopulationNotableKind
{
    /// <summary>Обычный житель.</summary>
    None = 0,

    /// <summary>Посол/дипломат.</summary>
    Ambassador = 1,

    /// <summary>Настоятель/старший жрец.</summary>
    HighPriest = 2,

    /// <summary>Редкий уникальный визитёр.</summary>
    RareVisitor = 3,

    /// <summary>Контрабандист/серый посредник.</summary>
    Smuggler = 4,

    /// <summary>Ветеран/отставной офицер.</summary>
    Veteran = 5,

    /// <summary>Учёный/исследователь.</summary>
    Scholar = 6,

    /// <summary>Уличный артист/музыкант.</summary>
    Performer = 7,
}

/// <summary>Услуга, которую NPC/место предлагает игроку (как данные для интеграции).</summary>
public enum PopulationServiceKind
{
    /// <summary>Нет услуги.</summary>
    None = 0,

    /// <summary>Торговля/лавка.</summary>
    Trade = 1,

    /// <summary>Питание/бар.</summary>
    Board = 2,

    /// <summary>Слухи/новости.</summary>
    Rumors = 3,

    /// <summary>Медицинская помощь.</summary>
    Healing = 4,

    /// <summary>Ремонт/техобслуживание.</summary>
    Repair = 5,

    /// <summary>Проход/транспорт/билеты.</summary>
    Passage = 6,

    /// <summary>Благословение/обряд.</summary>
    Blessing = 7,

    /// <summary>Справка/навигация/информация.</summary>
    Information = 8,

    /// <summary>Выдача поручения/контракта.</summary>
    Quest = 9,
}

/// <summary>Тип якоря NPC внутри населённого места (для 3D-хаба/бесшовного мира).</summary>
public enum PopulationAnchorKind
{
    /// <summary>Стойка/прилавок.</summary>
    Counter = 0,

    /// <summary>Торговый лоток/палатка.</summary>
    Stall = 1,

    /// <summary>Рабочее место/терминал.</summary>
    Workstation = 2,

    /// <summary>Скамья/место ожидания.</summary>
    Bench = 3,

    /// <summary>Алтарь/молельное место.</summary>
    Shrine = 4,

    /// <summary>Шлюз/ворота.</summary>
    Gate = 5,

    /// <summary>Коридор/переход.</summary>
    Corridor = 6,

    /// <summary>Жилой отсек/квартира.</summary>
    Quarters = 7,

    /// <summary>Док/причал.</summary>
    Dockside = 8,

    /// <summary>Улица/площадь.</summary>
    Street = 9,
}
