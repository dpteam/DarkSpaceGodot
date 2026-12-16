namespace DarkSpace.Core.Surface;

/// <summary>Тип интерактивной точки на процедурном участке поверхности планеты.</summary>
public enum SurfacePoiKind
{
    /// <summary>Кристаллический кластер (собираемый образец).</summary>
    Crystal = 0,

    /// <summary>Валун/породный обломок (собираемая проба).</summary>
    Rock = 1,

    /// <summary>Грузовой ящик (собираемая находка).</summary>
    Crate = 2,

    /// <summary>Маяк посадочной площадки (осматриваемый, не исчезает).</summary>
    Beacon = 3,
}

/// <summary>Жидкость/расплав на участке поверхности (для визуала и ограничения ходьбы).</summary>
public enum SurfaceLiquid
{
    /// <summary>Жидкости нет (каменистые, пустынные, ледяные, экзотические миры).</summary>
    None = 0,

    /// <summary>Вода/океан (океанические и джунглевые миры).</summary>
    Water = 1,

    /// <summary>Лава/расплав (вулканические миры).</summary>
    Lava = 2,

    /// <summary>Кислотные/токсичные разливы (токсичные и радиоактивные миры).</summary>
    Acid = 3,
}
