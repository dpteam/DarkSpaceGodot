namespace DarkSpace.Core.Data;

/// <summary>
/// Описание космической станции в звёздной системе.
/// </summary>
/// <remarks>
/// Начиная с V2 станция движется по кеплеровой орбите вокруг планеты-хозяина с гравитационным
/// параметром <see cref="HostMu"/>: большая полуось <see cref="OrbitRadius"/> (AU), наклонение
/// <see cref="Inclination"/>, долгота восходящего узла <see cref="LongitudeOfAscendingNode"/>,
/// фаза (средняя аномалия в эпоху) <see cref="OrbitPhase"/>, период <see cref="PeriodSeconds"/>
/// из третьего закона Кеплера.
/// </remarks>
/// <param name="Name">Название станции.</param>
/// <param name="Type">Тип станции.</param>
/// <param name="HostBodyIndex">Индекс планеты, вокруг которой обращается станция.</param>
/// <param name="OrbitRadius">Большая полуось орбиты станции вокруг планеты, AU.</param>
/// <param name="OrbitPhase">Начальная средняя аномалия (фаза) орбиты станции, в радианах.</param>
/// <param name="PeriodSeconds">Кеплеров период обращения станции вокруг планеты, в секундах.</param>
/// <param name="Faction">Контролирующая фракция.</param>
/// <param name="Economy">Тип экономики станции.</param>
/// <param name="Seed">Сид, из которого сгенерирована станция.</param>
public sealed record StationData(
    string Name,
    StationType Type,
    int HostBodyIndex,
    double OrbitRadius,
    double OrbitPhase,
    double PeriodSeconds,
    FactionType Faction,
    EconomyType Economy,
    ulong Seed)
{
    /// <summary>Наклонение орбиты станции относительно эклиптики, радианы.</summary>
    public double Inclination { get; init; }

    /// <summary>Долгота восходящего узла орбиты станции Ω, радианы.</summary>
    public double LongitudeOfAscendingNode { get; init; }

    /// <summary>Гравитационный параметр планеты-хозяина μ_host, AU³/с².</summary>
    public double HostMu { get; init; }
}
