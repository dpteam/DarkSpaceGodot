using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Physics;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Generation;

/// <summary>
/// Процедурный генератор космических станций V2: честная кеплерова орбита вокруг планеты-хозяина.
/// </summary>
/// <remarks>
/// <para>
/// Детерминирован по сиду системы (тег <c>"station-v2"</c>). Наличие станции задаётся флагом
/// <see cref="StarSystemData.HasStation"/>. Станция есть не во всех системах.
/// </para>
/// <para>
/// Орбита: желаемый период <c>T_target = 100 + 80·U(0,1)</c> с; большая полуось
/// <c>a = clamp(∛(T_target²·μ_host/(4π²)), 1.25·R_host, 0.5·R_Hill)</c>; фактический период
/// <c>T = 2π·√(a³/μ_host)</c>. Наклонение = наклонение орбиты планеты + 0.15·(−1..1) рад,
/// узел и фаза — из сида. Позиция/скорость считаются в <see cref="StarSystemModel"/> через
/// <see cref="OrbitalMechanics.PositionAt"/> и <see cref="OrbitalMechanics.VelocityAt"/>.
/// </para>
/// </remarks>
public static class StationGenerator
{
    /// <summary>Тег сида станции V2.</summary>
    public const string StationSeedTag = "station-v2";

    /// <summary>Минимальный желаемый период станции, с.</summary>
    public const double MinTargetPeriodSeconds = 100.0;

    /// <summary>Максимальный желаемый период станции, с.</summary>
    public const double MaxTargetPeriodSeconds = 180.0;

    /// <summary>Амплитуда отклонения наклонения орбиты станции от плоскости орбиты планеты, рад.</summary>
    public const double InclinationSpread = 0.15;

    private static readonly StationType[] Types =
    {
        StationType.Coriolis,
        StationType.Dodo,
        StationType.Torus,
        StationType.Icosahedral,
        StationType.Ocellus,
    };

    /// <summary>
    /// Генерирует станцию для системы (или <see langword="null"/>, если станции нет).
    /// </summary>
    /// <param name="system">Данные системы.</param>
    /// <param name="host">Планета-хозяин (орбита, тип, радиус и μ уже вычислены моделью V2).</param>
    /// <param name="muStar">Гравитационный параметр звезды, AU³/с² (для сферы Хилла).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="system"/> или <paramref name="host"/> равен <see langword="null"/>.</exception>
    public static StationData? GenerateStation(StarSystemData system, SystemBody host, double muStar)
    {
        ArgumentNullException.ThrowIfNull(system);
        ArgumentNullException.ThrowIfNull(host);

        if (!system.HasStation || system.PlanetCount == 0)
        {
            return null;
        }

        ulong seed = SeedHelper.Combine(system.Seed, StationSeedTag);
        var random = new DeterministicRandom(seed);

        StationType type = random.Pick(Types);
        double targetPeriod = MinTargetPeriodSeconds
            + ((MaxTargetPeriodSeconds - MinTargetPeriodSeconds) * random.NextDouble());
        double inclinationOffset = InclinationSpread * ((random.NextDouble() * 2.0) - 1.0);
        double node = random.NextDouble(0.0, Math.Tau);
        double phase = random.NextDouble(0.0, Math.Tau);
        string name = $"{NameGenerator.CityName(random)}-{system.Name}";

        double hostMu = host.Mu > 0.0 ? host.Mu : ScaleModelV2.PlanetMu(host.Planet.Type);
        double hill = ScaleModelV2.HillRadius(host.Orbit.SemiMajorAxis, host.Planet.Type, system.Star);
        double semiMajorAxis = ScaleModelV2.StationOrbitRadius(targetPeriod, hostMu, host.Radius, hill);
        double period = Astro.OrbitalPeriod(hostMu, semiMajorAxis);
        double inclination = host.Orbit.Inclination + inclinationOffset;

        return new StationData(
            name,
            type,
            host.Index,
            semiMajorAxis,
            Math.Round(phase, 6),
            period,
            system.ControllingFaction,
            system.Economy,
            seed)
        {
            Inclination = Math.Round(inclination, 6),
            LongitudeOfAscendingNode = Math.Round(node, 6),
            HostMu = hostMu,
        };
    }
}
