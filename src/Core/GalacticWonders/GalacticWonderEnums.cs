namespace DarkSpace.Core.GalacticWonders;

/// <summary>Тип двойной звезды по спектральным классам пары (адаптация шести типов Spore).</summary>
public enum BinaryStarType
{
    /// <summary>Пара красных карликов (M + M) — самая распространённая конфигурация.</summary>
    MM,

    /// <summary>Пара жёлтых карликов (G + G), аналог Солнца с компаньоном.</summary>
    GG,

    /// <summary>Пара голубых сверхгигантов (O + O) — редчайшая и самая опасная комбинация.</summary>
    OO,

    /// <summary>Красный карлик и жёлтый карлик (M + G).</summary>
    MG,

    /// <summary>Красный карлик и голубой сверхгигант (M + O).</summary>
    MO,

    /// <summary>Жёлтый карлик и голубой сверхгигант (G + O) — редкая контрастная пара.</summary>
    GO,
}

/// <summary>Вид редкого галактического объекта.</summary>
public enum WonderKind
{
    /// <summary>Двойная звезда одного из шести типов.</summary>
    BinaryStar = 0,

    /// <summary>Чёрная дыра с опасным горизонтом и приливной зоной.</summary>
    BlackHole = 1,

    /// <summary>Червоточина — проход к другой чёрной дыре без урона корпусу.</summary>
    Wormhole = 2,

    /// <summary>Протопланетный диск вокруг новорождённой звезды (реже — вокруг чёрной дыры).</summary>
    ProtoplanetaryDisk = 3,

    /// <summary>Центр галактики с особым существом и одноразовой наградой.</summary>
    GalacticCenter = 4,

    /// <summary>Комета — фоновый объект с хвостом и риском столкновения.</summary>
    Comet = 5,

    /// <summary>Астероидный пояс — фоновое кольцо обломков.</summary>
    AsteroidBelt = 6,

    /// <summary>Далёкая галактика на фоне — только наблюдение.</summary>
    DistantGalaxy = 7,

    /// <summary>Туманность на фоне — только наблюдение и навигационный ориентир.</summary>
    Nebula = 8,
}

/// <summary>Редкость редкого галактического объекта.</summary>
public enum WonderRarity
{
    /// <summary>Обычная фоновая находка.</summary>
    Common = 0,

    /// <summary>Нерегулярная находка.</summary>
    Uncommon = 1,

    /// <summary>Редкий объект.</summary>
    Rare = 2,

    /// <summary>Очень редкий объект.</summary>
    VeryRare = 3,

    /// <summary>Уникальный объект галактики.</summary>
    Unique = 4,
}

/// <summary>Уровень опасности редкого объекта.</summary>
public enum WonderHazardLevel
{
    /// <summary>Опасности нет.</summary>
    None = 0,

    /// <summary>Слабая опасность: допустима кратковременная экспозиция.</summary>
    Low = 1,

    /// <summary>Умеренная опасность: требуется осторожность.</summary>
    Moderate = 2,

    /// <summary>Высокая опасность: без подготовки возможен урон.</summary>
    High = 3,

    /// <summary>Критическая опасность: разрушение почти неизбежно.</summary>
    Critical = 4,

    /// <summary>Смертельная опасность: объект уничтожает корабль.</summary>
    Lethal = 5,
}

/// <summary>Виды опасностей редкого объекта (набор флагов).</summary>
[System.Flags]
public enum WonderHazardFlags
{
    /// <summary>Опасностей нет.</summary>
    None = 0,

    /// <summary>Сильная гравитация и приливы.</summary>
    Gravity = 1 << 0,

    /// <summary>Приливное растяжение и спагеттификация.</summary>
    Tidal = 1 << 1,

    /// <summary>Ионизирующая радиация.</summary>
    Radiation = 1 << 2,

    /// <summary>Термическая опасность.</summary>
    Thermal = 1 << 3,

    /// <summary>Риск столкновения с кометой или астероидом.</summary>
    Collision = 1 << 4,

    /// <summary>Нестабильный проход/червоточина.</summary>
    Wormhole = 1 << 5,

    /// <summary>Гравитационная аномалия центра галактики.</summary>
    GalacticCore = 1 << 6,
}

/// <summary>Вид награды за редкий объект.</summary>
public enum WonderRewardKind
{
    /// <summary>Награды нет.</summary>
    None = 0,

    /// <summary>Кредиты.</summary>
    Credits = 1,

    /// <summary>Научные данные.</summary>
    ScienceData = 2,

    /// <summary>Артефакт или реликвия.</summary>
    Artifact = 3,

    /// <summary>Топливо или газ.</summary>
    Fuel = 4,

    /// <summary>Редкий ресурс-пряность.</summary>
    Spice = 5,

    /// <summary>Достижение-маркер («Первооткрыватель»).</summary>
    Achievement = 6,

    /// <summary>Событие «конец игры».</summary>
    EndGame = 7,
}

/// <summary>Достижение-маркер, выдаваемое за редкие открытия.</summary>
public enum DiscoveryBadge
{
    /// <summary>Достижения нет.</summary>
    None = 0,

    /// <summary>«Первооткрыватель» — первый, кто обнаружил объект.</summary>
    Pioneer = 1,

    /// <summary>«Картограф ядра» — достиг центра галактики.</summary>
    CoreCartographer = 2,
}

/// <summary>Категория планеты в духе Spore: бесплодная, обитаемая или особая.</summary>
public enum PlanetTier
{
    /// <summary>T0 — бесплодная планета без экосистемы.</summary>
    T0 = 0,

    /// <summary>T1 — простейшая экосистема (микробы, лишайники).</summary>
    T1 = 1,

    /// <summary>T2 — развитая биосфера (растения и животные).</summary>
    T2 = 2,

    /// <summary>T3 — полноценная экосистема, пригодная для колонизации.</summary>
    T3 = 3,

    /// <summary>Особая планета: родная, кубическая, сказочная, газовый гигант и т. п.</summary>
    Special = 4,
}

/// <summary>Подтип категории планеты.</summary>
public enum PlanetClassSubtype
{
    /// <summary>T0: ледяная планета.</summary>
    Ice = 0,

    /// <summary>T0: лавовая планета.</summary>
    Lava = 1,

    /// <summary>T0: каменная планета.</summary>
    Rocky = 2,

    /// <summary>T0: водяная планета без жизни.</summary>
    Water = 3,

    /// <summary>T0: плутоническая планета (холодный каменный шар).</summary>
    Plutonian = 4,

    /// <summary>T0: засушливая планета.</summary>
    Arid = 5,

    /// <summary>T0: кипящая планета с горячей атмосферой.</summary>
    Boiling = 6,

    /// <summary>T0: тающая планета с расплавленной коркой.</summary>
    Melting = 7,

    /// <summary>T1: микробная экосистема.</summary>
    Microbial = 8,

    /// <summary>T2: развитая биосфера.</summary>
    Biosphere = 9,

    /// <summary>T3: цивилизованный мир с полной экосистемой.</summary>
    Civilized = 10,

    /// <summary>Особая: родная планета игрока/расы.</summary>
    Homeworld = 11,

    /// <summary>Особая: кубическая планета.</summary>
    Cube = 12,

    /// <summary>Особая: сказочная планета одного из десяти видов.</summary>
    FairyTale = 13,

    /// <summary>Особая: планета без ресурса-пряности.</summary>
    Spiceless = 14,

    /// <summary>Особая: «сохранённая игра» — отголосок другого мира.</summary>
    SaveGameEcho = 15,

    /// <summary>Особая: спутник (малая площадь, гибнет с хозяином).</summary>
    Moon = 16,

    /// <summary>Особая: газовый гигант одного из четырёх цветов.</summary>
    GasGiant = 17,

    /// <summary>Особая: планета-приключение, заменяющая ближайшую неисследованную T0.</summary>
    Adventure = 18,

    /// <summary>Особая: Земля (секретная Солнечная система).</summary>
    Earth = 19,

    /// <summary>Особая: планета без знака этапа.</summary>
    NoStageSign = 20,
}

/// <summary>Вид сказочной планеты (десять вариантов).</summary>
public enum FairyTaleKind
{
    /// <summary>Конфетная планета.</summary>
    Candy = 0,

    /// <summary>Кристаллическая планета.</summary>
    Crystal = 1,

    /// <summary>Грибная планета.</summary>
    Fungal = 2,

    /// <summary>Планета-механизм.</summary>
    Clockwork = 3,

    /// <summary>Океан из облаков.</summary>
    CloudOcean = 4,

    /// <summary>Поющая планета.</summary>
    Musical = 5,

    /// <summary>Светящаяся планета.</summary>
    Luminous = 6,

    /// <summary>Зеркальная планета.</summary>
    Mirror = 7,

    /// <summary>Живая планета.</summary>
    Living = 8,

    /// <summary>Бледная планета-призрак.</summary>
    Pale = 9,
}

/// <summary>Цветовая палитра газового гиганта (четыре варианта).</summary>
public enum GasGiantPalette
{
    /// <summary>Красный газовый гигант.</summary>
    Red = 0,

    /// <summary>Синий газовый гигант.</summary>
    Blue = 1,

    /// <summary>Зелёный газовый гигант.</summary>
    Green = 2,

    /// <summary>Фиолетовый газовый гигант.</summary>
    Purple = 3,
}

/// <summary>Стадия протопланетного диска.</summary>
public enum ProtoplanetaryDiskStage
{
    /// <summary>Газовое облако: диск ещё не сформировался.</summary>
    GasCloud = 0,

    /// <summary>Пылевой диск: пыль и газ вращаются вокруг звезды.</summary>
    DustDisk = 1,

    /// <summary>Планетезимали: слипание пыли в крупные тела.</summary>
    Planetesimal = 2,

    /// <summary>Протопланеты: в диске уже есть зародыши планет.</summary>
    Protoplanet = 3,

    /// <summary>Коллапс: диск вот-вот превратится в звёздную систему.</summary>
    Collapse = 4,
}

/// <summary>Тип атмосферы категории планеты.</summary>
public enum PlanetAtmosphereKind
{
    /// <summary>Атмосферы нет (вакуум).</summary>
    None = 0,

    /// <summary>Тонкая разреженная атмосфера.</summary>
    Thin = 1,

    /// <summary>Пригодная для дыхания азотно-кислородная атмосфера.</summary>
    Breathable = 2,

    /// <summary>Токсичная атмосфера с кислотами и серой.</summary>
    Toxic = 3,

    /// <summary>Плотная водородно-гелиевая атмосфера газового гиганта.</summary>
    Dense = 4,

    /// <summary>Паровая атмосфера над горячей коркой.</summary>
    Steam = 5,
}