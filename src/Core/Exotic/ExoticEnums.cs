namespace DarkSpace.Core.Exotic;

/// <summary>Тип экзотического объекта в каталоге Phase 0.</summary>
public enum ExoticObjectKind
{
    /// <summary>Чёрная дыра Шварцшильда (без вращения и заряда).</summary>
    BlackHole,

    /// <summary>Пульсар — быстро вращающаяся нейтронная звезда с магнитными лучами.</summary>
    Pulsar,

    /// <summary>Магнетар — нейтронная звезда со сверхсильным магнитным полем.</summary>
    Magnetar,

    /// <summary>Кварковая (странная) звезда — сверхплотный остаток с кварковым ядром.</summary>
    QuarkStar,

    /// <summary>Газовый гигант с протяжённой атмосферой и зоной разрушения при заходе.</summary>
    GasGiant,

    /// <summary>Активная звезда главной последовательности с ветром и вспышками.</summary>
    ActiveStar,
}

/// <summary>Редкость экзотического объекта для генерации, карты и наград.</summary>
public enum ExoticRarity
{
    /// <summary>Обычная редкость.</summary>
    Common,

    /// <summary>Нерегулярная редкость.</summary>
    Uncommon,

    /// <summary>Редкий объект.</summary>
    Rare,

    /// <summary>Очень редкий объект.</summary>
    VeryRare,

    /// <summary>Уникальный/легендарный объект.</summary>
    Legendary,
}

/// <summary>Уровень опасности экзотического объекта или точки пространства рядом с ним.</summary>
public enum ExoticHazardLevel
{
    /// <summary>Опасности нет.</summary>
    None = 0,

    /// <summary>Слабая опасность: допустима кратковременная экспозиция.</summary>
    Low = 1,

    /// <summary>Умеренная опасность: требуется защита или уход с дистанции.</summary>
    Moderate = 2,

    /// <summary>Высокая опасность: без подготовки корпус или экипаж получат урон.</summary>
    High = 3,

    /// <summary>Критическая опасность: разрушение/гибель почти неизбежны.</summary>
    Critical = 4,

    /// <summary>Смертельная опасность: объект или зона уничтожают корабль.</summary>
    Lethal = 5,
}

/// <summary>Виды опасностей, действующих в точке пространства рядом с объектом.</summary>
[System.Flags]
public enum ExoticHazardFlags
{
    /// <summary>Опасностей нет.</summary>
    None = 0,

    /// <summary>Горизонт событий чёрной дыры.</summary>
    Horizon = 1 << 0,

    /// <summary>Приливное растяжение/спагеттификация.</summary>
    Spaghettification = 1 << 1,

    /// <summary>Ионизирующая радиация и доза.</summary>
    Radiation = 1 << 2,

    /// <summary>Термическая опасность (поверхность звезды или компактного объекта).</summary>
    Thermal = 1 << 3,

    /// <summary>Плотная атмосфера газового гиганта и сжатие.</summary>
    Atmosphere = 1 << 4,

    /// <summary>Звёздный ветер.</summary>
    StellarWind = 1 << 5,

    /// <summary>Активная вспышка звезды.</summary>
    Flare = 1 << 6,

    /// <summary>Сильное магнитное поле.</summary>
    Magnetic = 1 << 7,

    /// <summary>Повышенная гравитация (несколько g и выше).</summary>
    HighGravity = 1 << 8,
}
