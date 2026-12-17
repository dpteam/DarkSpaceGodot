namespace DarkSpace.Core.Naming;

/// <summary>
/// Вид постройки, мегаструктуры или иного объекта мира, для которого генерируется название.
/// </summary>
public enum StructureKind
{
    /// <summary>Здание (дом, барак, коробка, новостройка).</summary>
    Building = 0,

    /// <summary>Мегаструктура (пирамида, кольцо, сфера, цитадель).</summary>
    Megastructure = 1,

    /// <summary>Ферма, теплица, плантация или амбар.</summary>
    Farm = 2,

    /// <summary>Шахта, рудник, карьер или скважина.</summary>
    Mine = 3,

    /// <summary>Жилое поселение, купол, колония или общежитие.</summary>
    Habitat = 4,

    /// <summary>Завод, цех, комбинат или верфь.</summary>
    Factory = 5,

    /// <summary>Храм, собор, святилище или часовня.</summary>
    Temple = 6,

    /// <summary>Станция, причал, док, терминал или аванпост.</summary>
    Station = 7,

    /// <summary>Мост, переход, эстакада или виадук.</summary>
    Bridge = 8,

    /// <summary>Руины, развалины, обломки или остов.</summary>
    Ruin = 9,

    /// <summary>Башня, шпиль, маяк или колокольня.</summary>
    Tower = 10,

    /// <summary>Корабль, шаттл, ковчег, танкер или буксир.</summary>
    Ship = 11,

    /// <summary>Ориентир, памятник, обелиск, статуя или стела.</summary>
    Landmark = 12,
}
