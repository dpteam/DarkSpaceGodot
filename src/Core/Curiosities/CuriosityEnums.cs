namespace DarkSpace.Core.Curiosities;

/// <summary>Категория диковинки: космический объект или аномальная планета.</summary>
public enum CuriosityKind
{
    /// <summary>Редкий аномальный объект в космосе (на кеплеровой орбите вокруг звезды).</summary>
    SpaceObject,

    /// <summary>Редкая аномалия на планете-хозяине (слой-дескриптор поверх <c>PlanetType</c>).</summary>
    PlanetAnomaly,
}

/// <summary>Редкость диковинки.</summary>
public enum CuriosityRarity
{
    /// <summary>Обычная диковинка — встречается чаще прочих, но не в каждой системе.</summary>
    Common,

    /// <summary>Редкая диковинка.</summary>
    Rare,

    /// <summary>Легендарная диковинка — единичные находки на множество систем.</summary>
    Legendary,
}

/// <summary>Уровень опасности диковинки при приближении и сканировании.</summary>
public enum CuriosityDanger
{
    /// <summary>Безвредна (или почти безвредна) для корабля.</summary>
    Harmless,

    /// <summary>Требует осторожности: возможны помехи, токсичные следы или неприятные сюрпризы.</summary>
    Caution,

    /// <summary>Опасна: приближение и сканирование могут повредить корабль.</summary>
    Dangerous,

    /// <summary>Смертельно опасна; исследовать только дистанционно.</summary>
    Lethal,
}

/// <summary>Эффект/награда при сканировании диковинки.</summary>
public enum CuriosityRewardKind
{
    /// <summary>Научные данные и записи в кодексе.</summary>
    ScienceData,

    /// <summary>Фрагмент лора: история мира, фракций или кораблей.</summary>
    LoreFragment,

    /// <summary>Навигационная подсказка: координаты, маршрут или ориентир.</summary>
    NavigationHint,

    /// <summary>Шутка или курьёзная находка без практической выгоды.</summary>
    Joke,
}

/// <summary>Привязка диковинки в пространстве звёздной системы.</summary>
public enum CuriosityAnchor
{
    /// <summary>Кеплерова орбита вокруг звезды системы (позиция вычисляется по времени).</summary>
    StarOrbit,

    /// <summary>Привязана к телу системы (<see cref="CuriosityInstance.HostBodyIndex"/>); позиция совпадает с позицией тела-хозяина.</summary>
    PlanetBody,
}
