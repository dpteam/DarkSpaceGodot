namespace DarkSpace.Core.Seamless;

/// <summary>Тип якоря в иерархии бесшовного мира.</summary>
public enum AnchorKind
{
    /// <summary>Корень звёздной системы (единственный корневой якорь графа).</summary>
    System = 0,

    /// <summary>Звезда системы.</summary>
    Star = 1,

    /// <summary>Планета (в том числе газовый гигант).</summary>
    Planet = 2,

    /// <summary>Луна/спутник планеты.</summary>
    Moon = 3,

    /// <summary>Орбитальная или планетная станция.</summary>
    Station = 4,

    /// <summary>Свободный корабль (полёт, посадка на поверхность, швартовка вне дока).</summary>
    Ship = 5,

    /// <summary>Корабль, пристыкованный к станции (локальный якорь относительно станции).</summary>
    DockedShip = 6,

    /// <summary>Помещение/отсек внутри корабля или станции.</summary>
    InteriorRoom = 7,

    /// <summary>Игрок/пешеход (в интерьере, на станции или на поверхности тела).</summary>
    Player = 8,

    /// <summary>Диковинка космоса (аномальный объект).</summary>
    Curiosity = 9,

    /// <summary>Экзотический объект/аномалия (отдельный класс LOD и стриминга).</summary>
    Exotic = 10,
}
