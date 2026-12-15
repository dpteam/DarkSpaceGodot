namespace DarkSpace.Core.Curiosities;

/// <summary>Запись журнала открытий о найденной и просканированной диковинке.</summary>
public sealed record CuriosityDiscoveryEntry
{
    /// <summary>Идентификатор экземпляра диковинки.</summary>
    public ulong Id { get; init; }

    /// <summary>Идентификатор типа из каталога.</summary>
    public string TypeId { get; init; } = string.Empty;

    /// <summary>Имя экземпляра на момент открытия.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Категория диковинки.</summary>
    public CuriosityKind Kind { get; init; }

    /// <summary>Редкость диковинки.</summary>
    public CuriosityRarity Rarity { get; init; }

    /// <summary>Индекс галактики.</summary>
    public int GalaxyIndex { get; init; }

    /// <summary>Индекс системы.</summary>
    public int SystemIndex { get; init; }

    /// <summary>Индекс планеты-хозяина; −1 для орбитальных объектов.</summary>
    public int HostBodyIndex { get; init; } = -1;

    /// <summary>Игровая секунда первого открытия/сканирования.</summary>
    public long DiscoveredAtSecond { get; init; }

    /// <summary>Сколько раз диковинка сканировалась (включая первое открытие).</summary>
    public int ScanCount { get; init; }

    /// <summary>Игровая секунда последнего сканирования.</summary>
    public long LastScanSecond { get; init; }
}
