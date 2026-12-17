using System;

namespace DarkSpace.Core.CosmicEvents;

/// <summary>
/// Регион интереса для локальных событий: центр (галактика/сектор/система) и радиус в световых годах.
/// </summary>
/// <remarks>
/// Планировщик использует регион, чтобы отличить «где-то во вселенной» от «рядом с игроком»:
/// глобальные события генерируются без региона, локальные — внутри его галактики и соседних
/// секторов. Регион не влияет на глобальный поток событий.
/// </remarks>
public sealed record CosmicEventRegion
{
    /// <summary>
    /// Создаёт регион с проверкой адреса и радиуса.
    /// </summary>
    /// <param name="center">Центр региона (должен содержать хотя бы галактику).</param>
    /// <param name="radiusLy">Радиус интереса в световых годах (0..1e9).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="center"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Если центр не содержит галактику.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если радиус вне диапазона.</exception>
    public CosmicEventRegion(CosmicEventAddress center, double radiusLy = 2_000.0)
    {
        ArgumentNullException.ThrowIfNull(center);
        if (center.GalaxyIndex < 0)
        {
            throw new ArgumentException("Регион должен содержать хотя бы галактику.", nameof(center));
        }

        if (!double.IsFinite(radiusLy) || radiusLy < 0.0 || radiusLy > 1_000_000_000.0)
        {
            throw new ArgumentOutOfRangeException(nameof(radiusLy), radiusLy, "Радиус региона вне диапазона.");
        }

        Center = center;
        RadiusLy = radiusLy;
    }

    /// <summary>Центр региона.</summary>
    public CosmicEventAddress Center { get; }

    /// <summary>Радиус интереса, световые годы.</summary>
    public double RadiusLy { get; }

    /// <summary>Создаёт регион вокруг галактики.</summary>
    /// <param name="clusterIndex">Индекс скопления.</param>
    /// <param name="groupIndex">Индекс местной группы.</param>
    /// <param name="galaxyIndex">Индекс галактики.</param>
    /// <param name="radiusLy">Радиус интереса, световые годы.</param>
    public static CosmicEventRegion Galaxy(
        int clusterIndex,
        int groupIndex,
        int galaxyIndex,
        double radiusLy = 2_000.0)
        => new(CosmicEventAddress.Galaxy(clusterIndex, groupIndex, galaxyIndex), radiusLy);

    /// <summary>Создаёт регион вокруг звёздной системы.</summary>
    /// <param name="clusterIndex">Индекс скопления.</param>
    /// <param name="groupIndex">Индекс местной группы.</param>
    /// <param name="galaxyIndex">Индекс галактики.</param>
    /// <param name="sectorIndex">Индекс сектора или −1.</param>
    /// <param name="systemIndex">Индекс системы.</param>
    /// <param name="radiusLy">Радиус интереса, световые годы.</param>
    public static CosmicEventRegion System(
        int clusterIndex,
        int groupIndex,
        int galaxyIndex,
        int sectorIndex,
        int systemIndex,
        double radiusLy = 100.0)
        => new(CosmicEventAddress.System(clusterIndex, groupIndex, galaxyIndex, sectorIndex, systemIndex), radiusLy);
}
