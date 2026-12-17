namespace DarkSpace.Core.Biosphere;

/// <summary>Вид (архетип) флоры.</summary>
public enum FloraKind
{
    /// <summary>Хвойные деревья.</summary>
    Conifer = 0,

    /// <summary>Широколиственные деревья.</summary>
    Broadleaf = 1,

    /// <summary>Пальмы.</summary>
    Palm = 2,

    /// <summary>Гигантские папоротники.</summary>
    GiantFern = 3,

    /// <summary>Грибные деревья/грибы.</summary>
    Fungal = 4,

    /// <summary>Цветущие деревья/кусты.</summary>
    Flowering = 5,

    /// <summary>Кустарник (подлесок).</summary>
    Shrub = 6,

    /// <summary>Травы/осоки (подлесок).</summary>
    Grass = 7,

    /// <summary>Гипердерево (только гиперземли).</summary>
    HyperTree = 8,
}

/// <summary>Жизненная форма вида флоры.</summary>
public enum FloraForm
{
    /// <summary>Дерево (включая грибное/папоротниковое).</summary>
    Tree = 0,

    /// <summary>Кустарник подлеска.</summary>
    Shrub = 1,

    /// <summary>Папоротник/крупная трава.</summary>
    Fern = 2,

    /// <summary>Гриб (подлесок или грибное дерево).</summary>
    Fungus = 3,

    /// <summary>Травы/почвенный покров.</summary>
    Grass = 4,
}

/// <summary>Тип лесного патча/островка/коридора для стриминга и LOD.</summary>
public enum FloraPatchKind
{
    /// <summary>Роща (локальное скопление деревьев).</summary>
    Grove = 0,

    /// <summary>Поляна (без деревьев, с травой/цветами).</summary>
    Clearing = 1,

    /// <summary>Лесная тропа (полилиния, деревья по сторонам).</summary>
    Trail = 2,

    /// <summary>Опушка (кольцо опушечных видов вокруг поляны/тропы).</summary>
    ForestEdge = 3,

    /// <summary>Лесной островок в разреженном биоме.</summary>
    Island = 4,

    /// <summary>Лесной коридор между рощами.</summary>
    Corridor = 5,
}

/// <summary>Сезон года для палитры и модификаторов флоры.</summary>
public enum FloraSeason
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

/// <summary>Тир качества для бюджетов стриминга флоры и гиперэкосистем.</summary>
public enum FloraQualityTier
{
    /// <summary>Слабые устройства (LowSpec): минимум активных объектов.</summary>
    LowSpec = 0,

    /// <summary>Средний тир.</summary>
    Medium = 1,

    /// <summary>Обычный ПК (High).</summary>
    High = 2,
}

/// <summary>Уровень детализации (LOD) дерева при стриминге.</summary>
public enum FloraLodLevel
{
    /// <summary>Полная геометрия (ствол, ветви, крона, тень).</summary>
    High = 0,

    /// <summary>Упрощённая геометрия.</summary>
    Medium = 1,

    /// <summary>Низкополигональная крона/ствол.</summary>
    Low = 2,

    /// <summary>Билборд/импостор.</summary>
    Billboard = 3,
}

/// <summary>Класс массы планеты с учётом радиуса, массы и гравитации.</summary>
public enum PlanetMassClass
{
    /// <summary>Малая/карликовая планета.</summary>
    SubTerrestrial = 0,

    /// <summary>Обычная планета земного класса.</summary>
    Terrestrial = 1,

    /// <summary>Суперземля (по радиусу), но ещё не гиперземля.</summary>
    SuperEarth = 2,

    /// <summary>Гиперземля: суперземля с высокой массой и гравитацией.</summary>
    HyperEarth = 3,

    /// <summary>Ледяной гигант/субгигант (нет твёрдой поверхности).</summary>
    IceGiant = 4,

    /// <summary>Газовый гигант.</summary>
    GasGiant = 5,
}

/// <summary>Уровень риска гиперземли.</summary>
public enum HyperEarthRiskLevel
{
    /// <summary>Риск отсутствует (не гиперземля).</summary>
    None = 0,

    /// <summary>Умеренный риск.</summary>
    Moderate = 1,

    /// <summary>Высокий риск.</summary>
    High = 2,

    /// <summary>Экстремальный риск.</summary>
    Extreme = 3,
}

/// <summary>Роль яруса гипердерева.</summary>
public enum HyperTreeTierKind
{
    /// <summary>Корневые контрфорсы.</summary>
    RootButtress = 0,

    /// <summary>Нижний ярус кроны.</summary>
    LowerCanopy = 1,

    /// <summary>Средний ярус кроны.</summary>
    MidCanopy = 2,

    /// <summary>Верхний ярус кроны.</summary>
    UpperCanopy = 3,

    /// <summary>Ходовая платформа (ветвь/уступ).</summary>
    Platform = 4,

    /// <summary>Висячий сад (эпифиты).</summary>
    HangingGarden = 5,
}

/// <summary>Тип полости/пещеры в стволе гипердерева.</summary>
public enum HyperTreeCavityKind
{
    /// <summary>Дупло/полость.</summary>
    Hollow = 0,

    /// <summary>Гнездо крупной фауны.</summary>
    Nest = 1,

    /// <summary>Цистерна с водой.</summary>
    Cistern = 2,

    /// <summary>Грот с ресурсами.</summary>
    Grotto = 3,

    /// <summary>Улей/колония симбионтов.</summary>
    Hive = 4,
}

/// <summary>Роль гигантского существа.</summary>
public enum GiantFaunaRole
{
    /// <summary>Травоядное.</summary>
    Herbivore = 0,

    /// <summary>Хищник.</summary>
    Predator = 1,

    /// <summary>Падальщик.</summary>
    Scavenger = 2,
}

/// <summary>Поведение стада гигантских существ.</summary>
public enum HerdBehavior
{
    /// <summary>Одиночка.</summary>
    Solitary = 0,

    /// <summary>Небольшая группа/семья.</summary>
    Family = 1,

    /// <summary>Стадо.</summary>
    Herd = 2,

    /// <summary>Стая (хищники).</summary>
    Pack = 3,

    /// <summary>Мигрирующее стадо.</summary>
    MigratoryHerd = 4,
}

/// <summary>Паттерн миграции гигантской фауны.</summary>
public enum MigrationPattern
{
    /// <summary>Оседлый вид.</summary>
    Sedentary = 0,

    /// <summary>Сезонная миграция.</summary>
    Seasonal = 1,

    /// <summary>Кочевой вид.</summary>
    Nomadic = 2,

    /// <summary>Возвратная миграция по кругу.</summary>
    RoundTrip = 3,
}

/// <summary>Тип оазиса на дюнной планете.</summary>
public enum OasisKind
{
    /// <summary>Природный оазис (источник/водоём/пальмы).</summary>
    Natural = 0,

    /// <summary>Рукотворный оазис под куполом (поселение/база).</summary>
    Domed = 1,
}

/// <summary>Источник воды оазиса.</summary>
public enum OasisWaterSource
{
    /// <summary>Природный источник.</summary>
    Spring = 0,

    /// <summary>Грунтовый водоносный горизонт.</summary>
    Aquifer = 1,

    /// <summary>Конденсатор/сборщик влаги купола.</summary>
    Condenser = 2,

    /// <summary>Артезианская скважина под куполом.</summary>
    ArtesianWell = 3,
}

/// <summary>Функции/удобства оазиса (флаги).</summary>
[System.Flags]
public enum OasisFeature
{
    /// <summary>Нет функций.</summary>
    None = 0,

    /// <summary>Питьевая вода/водоём.</summary>
    Water = 1 << 0,

    /// <summary>Сады/огороды.</summary>
    Garden = 1 << 1,

    /// <summary>Тень (пальмы/навесы/купол).</summary>
    Shade = 1 << 2,

    /// <summary>Торговля.</summary>
    Trade = 1 << 3,

    /// <summary>Контракты/заказы.</summary>
    Contracts = 1 << 4,

    /// <summary>Укрытие/ночлег.</summary>
    Shelter = 1 << 5,

    /// <summary>Медицинский пункт.</summary>
    Clinic = 1 << 6,

    /// <summary>Посадочная площадка.</summary>
    LandingPad = 1 << 7,

    /// <summary>Притяжение фракций (представительство/гарнизон).</summary>
    FactionHub = 1 << 8,

    /// <summary>Остановка караванов.</summary>
    CaravanStop = 1 << 9,
}

/// <summary>Событие/активность оазиса.</summary>
public enum OasisEventKind
{
    /// <summary>Торговля водой.</summary>
    WaterTrade = 0,

    /// <summary>Отдых каравана.</summary>
    CaravanRest = 1,

    /// <summary>Исследовательский контракт/заказ на сад.</summary>
    ResearchContract = 2,

    /// <summary>Сбор урожая/фиников (сезонная ярмарка).</summary>
    HarvestFestival = 3,

    /// <summary>Паломничество к воде.</summary>
    Pilgrimage = 4,

    /// <summary>Рационирование воды в засуху.</summary>
    DroughtRationing = 5,

    /// <summary>Риск рейда/нападения.</summary>
    RaidRisk = 6,

    /// <summary>Наём охотников/проводников.</summary>
    CaravanEscort = 7,
}
