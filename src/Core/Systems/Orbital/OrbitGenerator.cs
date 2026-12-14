using System.Collections.Generic;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Systems.Orbital;

/// <summary>
/// Процедурный генератор орбит планет звёздной системы (обёртка над <see cref="OrbitGeneratorV2"/>).
/// </summary>
/// <remarks>
/// Начиная с V2 орбиты строятся в реалистичном масштабе AU (0.3–40 AU) алгоритмом
/// <see cref="OrbitGeneratorV2"/>. Если <c>mu</c> не передан, используется гравитационный параметр
/// звезды системы <c>ScaleModelV2.StarMu(system.Star)</c>; прежняя константа 640 SU³/с² удалена.
/// </remarks>
public static class OrbitGenerator
{
    /// <summary>Гравитационный параметр по умолчанию для вызовов без системы (μ☉, AU³/с²).</summary>
    public const double DefaultGravitationalParameter = OrbitGeneratorV2.DefaultGravitationalParameter;

    /// <summary>Генерирует орбиты для всех планет системы.</summary>
    /// <param name="system">Звёздная система.</param>
    /// <param name="mu">Гравитационный параметр звезды; <see langword="null"/> — из спектрального класса системы.</param>
    /// <returns>Список орбит, по одной на каждую планету, в порядке возрастания полуоси.</returns>
    /// <exception cref="System.ArgumentNullException">Если <paramref name="system"/> равен <see langword="null"/>.</exception>
    public static IReadOnlyList<OrbitData> GenerateOrbits(StarSystemData system, double? mu = null)
        => OrbitGeneratorV2.GenerateOrbits(system, ResolveMu(system, mu));

    /// <summary>Генерирует орбиту одной планеты.</summary>
    /// <param name="system">Звёздная система.</param>
    /// <param name="planetIndex">Индекс планеты.</param>
    /// <param name="mu">Гравитационный параметр звезды; <see langword="null"/> — из спектрального класса системы.</param>
    /// <exception cref="System.ArgumentNullException">Если <paramref name="system"/> равен <see langword="null"/>.</exception>
    /// <exception cref="System.ArgumentOutOfRangeException">Если индекс вне диапазона.</exception>
    public static OrbitData GenerateOrbit(StarSystemData system, int planetIndex, double? mu = null)
        => OrbitGeneratorV2.GenerateOrbit(system, planetIndex, ResolveMu(system, mu));

    /// <summary>Вычисляет период обращения по третьему закону Кеплера: T = 2π·√(a³/μ).</summary>
    /// <param name="semiMajorAxis">Большая полуось.</param>
    /// <param name="mu">Гравитационный параметр звезды (по умолчанию μ☉).</param>
    /// <exception cref="System.ArgumentOutOfRangeException">Если полуось или μ не положительны.</exception>
    public static double ComputePeriod(double semiMajorAxis, double mu = DefaultGravitationalParameter)
        => OrbitGeneratorV2.ComputePeriod(semiMajorAxis, mu);

    private static double ResolveMu(StarSystemData system, double? mu)
    {
        System.ArgumentNullException.ThrowIfNull(system);
        return mu ?? ScaleModelV2.StarMu(system.Star);
    }
}
