using System;

namespace DarkSpace.Core.Bases;

/// <summary>Тип площадки для постройки базы.</summary>
public enum BaseSiteKind
{
    /// <summary>Орбитальная площадка вокруг небесного тела.</summary>
    Orbital = 0,

    /// <summary>Площадка на астероиде.</summary>
    Asteroid = 1,

    /// <summary>Площадка в точке Лагранжа системы.</summary>
    Lagrange = 2,

    /// <summary>Площадка на поверхности планеты.</summary>
    Planetary = 3,

    /// <summary>Звезда: строительство запрещено (используется только как отказ).</summary>
    Star = 4,
}

/// <summary>Битовая маска совместимых типов площадок для модуля.</summary>
[Flags]
public enum BaseSiteKindFlags
{
    /// <summary>Нет совместимых площадок.</summary>
    None = 0,

    /// <summary>Орбитальная площадка.</summary>
    Orbital = 1 << 0,

    /// <summary>Астероид.</summary>
    Asteroid = 1 << 1,

    /// <summary>Точка Лагранжа.</summary>
    Lagrange = 1 << 2,

    /// <summary>Поверхность планеты.</summary>
    Planetary = 1 << 3,

    /// <summary>Все космические площадки (орбита, астероид, точка Лагранжа).</summary>
    Space = Orbital | Asteroid | Lagrange,

    /// <summary>Все площадки, пригодные для строительства.</summary>
    All = Orbital | Asteroid | Lagrange | Planetary,
}

/// <summary>Размер участка базы (определяет число слотов и сетку).</summary>
public enum BaseSiteSize
{
    /// <summary>Малый участок: секция 2×2, 4 слота.</summary>
    Small = 0,

    /// <summary>Средний участок: секция 2×3, 6 слотов.</summary>
    Medium = 1,

    /// <summary>Большой участок: секция 3×3, 9 слотов.</summary>
    Large = 2,
}

/// <summary>Класс базы, производный от размера участка.</summary>
public enum BaseSiteClass
{
    /// <summary>Форпост (малый участок).</summary>
    Outpost = 0,

    /// <summary>Станция (средний участок).</summary>
    Station = 1,

    /// <summary>Цитадель (большой участок).</summary>
    Fortress = 2,
}

/// <summary>Тип модуля базы.</summary>
public enum BaseModuleType
{
    /// <summary>Генератор/реактор — вырабатывает энергию.</summary>
    Generator = 0,

    /// <summary>Склад — расширяет слоты и вес хранилища базы.</summary>
    Storage = 1,

    /// <summary>Фабрикатор — крафт по рецептам и переработка ресурсов.</summary>
    Fabricator = 2,

    /// <summary>Ангар/причал — док, ремонт, заправка.</summary>
    Hangar = 3,

    /// <summary>Жилой блок — экипаж и комфорт.</summary>
    Habitat = 4,

    /// <summary>Буровая — добыча ресурсов из жил площадки.</summary>
    Drill = 5,

    /// <summary>Защита — турели и щит.</summary>
    Defense = 6,

    /// <summary>Сенсор/связь — дальность обнаружения и коммуникаций.</summary>
    Sensor = 7,

    /// <summary>Медотсек — комфорт и медицинское обеспечение.</summary>
    Medbay = 8,

    /// <summary>Оранжерея — производство растительной еды (только планета).</summary>
    Greenhouse = 9,
}

/// <summary>Состояние модуля на базе.</summary>
public enum BaseModuleStatus
{
    /// <summary>Строится (ещё не работает).</summary>
    UnderConstruction = 0,

    /// <summary>Построен и работоспособен (питание учитывается отдельно).</summary>
    Operational = 1,

    /// <summary>Разрушен (прочность 0); нужен ремонт или снос.</summary>
    Destroyed = 2,
}

/// <summary>Вид опасности площадки.</summary>
public enum BaseHazardKind
{
    /// <summary>Нет опасности.</summary>
    None = 0,

    /// <summary>Метеоритный поток.</summary>
    MeteorShower = 1,

    /// <summary>Радиационный пояс.</summary>
    RadiationBelt = 2,

    /// <summary>Поле обломков.</summary>
    DebrisField = 3,

    /// <summary>Пиратские рейды.</summary>
    PirateRaid = 4,

    /// <summary>Солнечная буря.</summary>
    SolarStorm = 5,

    /// <summary>Сейсмическая активность.</summary>
    Quake = 6,

    /// <summary>Токсичная атмосфера.</summary>
    ToxicAtmosphere = 7,

    /// <summary>Экстремальный холод.</summary>
    ExtremeCold = 8,

    /// <summary>Экстремальная жара.</summary>
    ExtremeHeat = 9,

    /// <summary>Ионный шторм.</summary>
    IonStorm = 10,
}

/// <summary>Способ задания координат/орбиты площадки как данных.</summary>
public enum BaseOrbitMode
{
    /// <summary>Кеплерова орбита (орбитальная база).</summary>
    Kepler = 0,

    /// <summary>Привязка к астероиду (локальный базис).</summary>
    AsteroidFixed = 1,

    /// <summary>Точка Лагранжа.</summary>
    LagrangePoint = 2,

    /// <summary>Точка на поверхности планеты (широта/долгота).</summary>
    PlanetarySurface = 3,
}

/// <summary>Тип задания в очереди строительства базы.</summary>
public enum BaseWorkOrderKind
{
    /// <summary>Постройка нового модуля.</summary>
    Construct = 0,

    /// <summary>Апгрейд существующего модуля до следующего тира.</summary>
    Upgrade = 1,
}

/// <summary>Код причины отказа или успеха операции базы.</summary>
public enum BaseErrorCode
{
    /// <summary>Операция выполнена.</summary>
    None = 0,

    /// <summary>На площадке строить нельзя (газовый гигант, звезда и т.п.).</summary>
    SiteNotAllowed,

    /// <summary>Некорректный параметр операции.</summary>
    InvalidParameter,

    /// <summary>Индекс слота вне диапазона.</summary>
    SlotOutOfRange,

    /// <summary>Слот уже занят модулем.</summary>
    SlotOccupied,

    /// <summary>Слот пуст.</summary>
    SlotEmpty,

    /// <summary>Неизвестный или неподдерживаемый модуль/тир.</summary>
    UnknownModule,

    /// <summary>Модуль несовместим с типом площадки.</summary>
    ModuleIncompatible,

    /// <summary>Достигнут лимит модулей этого типа на базе.</summary>
    ModuleLimitReached,

    /// <summary>Очередь строительства заполнена.</summary>
    QueueFull,

    /// <summary>Не хватает ресурсов на складе базы.</summary>
    InsufficientResources,

    /// <summary>Склад базы переполнен (слоты или вес).</summary>
    StorageFull,

    /// <summary>Неизвестный идентификатор предмета.</summary>
    UnknownItem,

    /// <summary>Некорректное количество.</summary>
    InvalidCount,

    /// <summary>В исходном контейнере недостаточно предметов.</summary>
    NotEnoughItems,

    /// <summary>Слот уже занят стройкой или апгрейдом.</summary>
    ModuleBusy,

    /// <summary>Модуль ещё строится.</summary>
    ModuleUnderConstruction,

    /// <summary>Модуль разрушен: сначала ремонт или снос.</summary>
    ModuleDestroyed,

    /// <summary>Модуль уже максимального тира.</summary>
    MaxTierReached,

    /// <summary>Модуль не повреждён.</summary>
    NotDamaged,

    /// <summary>Нет работающего ангара с питанием.</summary>
    HangarUnavailable,

    /// <summary>Нет работающего фабрикатора с питанием.</summary>
    FabricatorUnavailable,

    /// <summary>Неизвестный рецепт крафта/переработки.</summary>
    UnknownRecipe,

    /// <summary>Не хватает ингредиентов для крафта/переработки.</summary>
    MissingIngredients,

    /// <summary>Результат крафта не помещается на склад.</summary>
    CraftOutputNoRoom,

    /// <summary>Показатель уже на максимуме (полный бак и т.п.).</summary>
    AlreadyAtMaximum,

    /// <summary>База с таким ключом площадки уже зарегистрирована.</summary>
    BaseExists,

    /// <summary>База не найдена в реестре.</summary>
    BaseNotFound,

    /// <summary>Повреждённые или несовместимые данные сохранения.</summary>
    InvalidSaveData,
}
