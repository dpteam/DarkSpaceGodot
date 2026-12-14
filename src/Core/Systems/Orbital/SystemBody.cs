namespace DarkSpace.Core.Systems.Orbital;

using DarkSpace.Core.Data;

/// <summary>
/// Небесное тело звёздной системы: планета вместе со своей орбитой, радиусом и физическими параметрами V2.
/// </summary>
/// <param name="Index">Индекс планеты в системе.</param>
/// <param name="Orbit">Кеплеровы элементы орбиты (AU, радианы, секунды).</param>
/// <param name="Planet">Данные планеты.</param>
/// <param name="Radius">Радиус планеты в AU.</param>
/// <param name="Mu">Гравитационный параметр планеты μ_p = G·M_p (в игровых единицах κ²), AU³/с².</param>
/// <param name="MassSolar">Масса планеты в массах Солнца.</param>
public sealed record SystemBody(
    int Index,
    OrbitData Orbit,
    PlanetData Planet,
    double Radius,
    double Mu = 0.0,
    double MassSolar = 0.0);
