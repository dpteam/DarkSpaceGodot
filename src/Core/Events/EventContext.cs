namespace DarkSpace.Core.Events;

/// <summary>
/// Внешний контекст розыгрыша события: где находится игрок и есть ли у него груз.
/// Задаётся снаружи (интегратором), директор событий сам мир не опрашивает.
/// </summary>
public readonly record struct EventContext
{
    /// <summary>Текущая локация игрока.</summary>
    public EventLocation Location { get; init; }

    /// <summary>Есть ли на борту груз (нужен для карт вроде «Груз поехал»).</summary>
    public bool HasCargo { get; init; }

    /// <summary>Количество единиц груза (отрицательные значения приводятся к 0).</summary>
    public int CargoUnits { get; init; }

    /// <summary>Создаёт контекст с нормализованными значениями.</summary>
    /// <param name="location">Локация.</param>
    /// <param name="hasCargo">Есть ли груз.</param>
    /// <param name="cargoUnits">Единицы груза.</param>
    public static EventContext At(EventLocation location, bool hasCargo = false, int cargoUnits = 0)
        => new()
        {
            Location = location,
            HasCargo = hasCargo,
            CargoUnits = cargoUnits < 0 ? 0 : cargoUnits,
        };

    /// <summary>Нормализует контекст: отрицательные единицы груза становятся нулём.</summary>
    public EventContext Normalize()
        => CargoUnits < 0 ? this with { CargoUnits = 0 } : this;

    /// <summary>Возвращает маску локации для контекста (или <see cref="EventLocationMask.None"/>).</summary>
    public EventLocationMask LocationMask => EventCatalog.ToMask(Location);
}
