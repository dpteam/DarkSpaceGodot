using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Generation;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.UniverseMap;

/// <summary>Дескриптор скопления галактик (верхний уровень иерархии после вселенной).</summary>
/// <param name="Index">Индекс скопления.</param>
/// <param name="GroupCount">Количество местных групп в скоплении.</param>
/// <param name="Name">Процедурное имя скопления.</param>
/// <param name="PositionLy">Абсолютные координаты центра, св. лет.</param>
/// <param name="RadiusLy">Радиус на карте, св. лет.</param>
/// <param name="Seed">Производный сид скопления.</param>
public sealed record UniverseClusterDescriptor(
    int Index,
    int GroupCount,
    string Name,
    Vector3D PositionLy,
    double RadiusLy,
    ulong Seed);

/// <summary>Дескриптор местной группы галактик.</summary>
/// <param name="Index">Индекс группы.</param>
/// <param name="ClusterIndex">Индекс скопления-родителя.</param>
/// <param name="Name">Процедурное имя группы.</param>
/// <param name="PositionLy">Абсолютные координаты центра, св. лет.</param>
/// <param name="RadiusLy">Радиус на карте, св. лет.</param>
/// <param name="Seed">Производный сид группы.</param>
public sealed record UniverseLocalGroupDescriptor(
    int Index,
    int ClusterIndex,
    string Name,
    Vector3D PositionLy,
    double RadiusLy,
    ulong Seed);

/// <summary>Дескриптор положения галактики в иерархии карты мироздания.</summary>
/// <param name="GalaxyIndex">Индекс галактики (0–255).</param>
/// <param name="GroupIndex">Индекс местной группы.</param>
/// <param name="ClusterIndex">Индекс скопления.</param>
/// <param name="PositionLy">Абсолютные координаты центра галактики, св. лет.</param>
/// <param name="Seed">Производный сид привязки галактики к карте.</param>
public sealed record UniverseGalaxyAnchorDescriptor(
    int GalaxyIndex,
    int GroupIndex,
    int ClusterIndex,
    Vector3D PositionLy,
    ulong Seed);

/// <summary>
/// Детерминированная космология карты мироздания: положение скоплений, местных групп и галактик.
/// </summary>
/// <remarks>
/// <para>
/// Все функции детерминированы парой (worldSeed, индекс) и не зависят от порядка вызовов:
/// сид каждого узла выводится из <see cref="RootSeed"/> и его собственных индексов через
/// <see cref="SeedHelper"/>/<see cref="DeterministicRandom"/>. Результат не зависит от культуры.
/// </para>
/// <para>
/// Галактика с индексом <c>i</c> приписана к местной группе <c>i % GroupCount</c> и скоплению
/// <c>group / GroupsPerCluster</c>; галактика 0 (домашняя) находится в центре группы 0.
/// Существующие <c>GalaxyData</c> не изменяются: карта хранит только производные координаты.
/// </para>
/// </remarks>
public static class UniverseCosmology
{
    private const double MinClusterPlanarFactor = 0.3;
    private const double ClusterVerticalFactor = 0.25;
    private const double GroupOffsetMinFactor = 0.15;
    private const double GroupOffsetMaxFactor = 0.75;
    private const double GroupVerticalFactor = 0.3;
    private const double HomeGalaxyOffsetFactor = 0.04;
    private const double GalaxySpreadFactor = 0.85;
    private const double GalaxyMinRadiusFactor = 0.02;
    private const int PositionRoundingDigits = 3;

    /// <summary>Корневой производный сид карты мироздания.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <returns>Детерминированный сид подсистемы карты.</returns>
    public static ulong RootSeed(ulong worldSeed) => SeedHelper.Combine(worldSeed, "universe-map");

    /// <summary>Генерирует дескриптор скопления галактик.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="clusterIndex">Индекс скопления (0 … <see cref="UniverseMapConfig.ClusterCount"/>−1).</param>
    /// <returns>Детерминированный дескриптор скопления.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если индекс вне диапазона.</exception>
    public static UniverseClusterDescriptor Cluster(ulong worldSeed, int clusterIndex)
    {
        if (clusterIndex < 0 || clusterIndex >= UniverseMapConfig.ClusterCount)
        {
            throw new ArgumentOutOfRangeException(
                nameof(clusterIndex),
                clusterIndex,
                $"Индекс скопления должен быть в диапазоне 0–{UniverseMapConfig.ClusterCount - 1}.");
        }

        ulong seed = SeedHelper.Combine(RootSeed(worldSeed), "cluster", (ulong)(uint)clusterIndex);
        var random = new DeterministicRandom(seed);
        string name = "Скопление " + NameGenerator.GalaxyName(random);

        double planarRadius = random.NextDouble(MinClusterPlanarFactor, 1.0) * UniverseMapConfig.ClusterSpreadLy;
        double angle = random.NextDouble(0.0, Math.Tau);
        double vertical = random.NextDouble(-ClusterVerticalFactor, ClusterVerticalFactor) * UniverseMapConfig.ClusterSpreadLy;
        var position = new Vector3D(
            Round(Math.Cos(angle) * planarRadius),
            Round(vertical),
            Round(Math.Sin(angle) * planarRadius));

        return new UniverseClusterDescriptor(
            clusterIndex,
            UniverseMapConfig.GroupsPerCluster,
            name,
            position,
            UniverseMapConfig.ClusterRadiusLy,
            seed);
    }

    /// <summary>Генерирует дескриптор местной группы галактик.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="groupIndex">Индекс группы (0 … <see cref="UniverseMapConfig.GroupCount"/>−1).</param>
    /// <returns>Детерминированный дескриптор группы.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если индекс вне диапазона.</exception>
    public static UniverseLocalGroupDescriptor Group(ulong worldSeed, int groupIndex)
    {
        if (groupIndex < 0 || groupIndex >= UniverseMapConfig.GroupCount)
        {
            throw new ArgumentOutOfRangeException(
                nameof(groupIndex),
                groupIndex,
                $"Индекс группы должен быть в диапазоне 0–{UniverseMapConfig.GroupCount - 1}.");
        }

        int clusterIndex = groupIndex / UniverseMapConfig.GroupsPerCluster;
        UniverseClusterDescriptor cluster = Cluster(worldSeed, clusterIndex);
        ulong seed = SeedHelper.Combine(RootSeed(worldSeed), "group", (ulong)(uint)groupIndex);
        var random = new DeterministicRandom(seed);
        string name = "Группа " + NameGenerator.GalaxyName(random);

        double radius = random.NextDouble(GroupOffsetMinFactor, GroupOffsetMaxFactor) * UniverseMapConfig.ClusterRadiusLy;
        double angle = random.NextDouble(0.0, Math.Tau);
        double vertical = random.NextDouble(-GroupVerticalFactor, GroupVerticalFactor) * radius;
        double planar = Math.Sqrt(Math.Max(0.0, (radius * radius) - (vertical * vertical)));
        var position = new Vector3D(
            Round(cluster.PositionLy.X + (Math.Cos(angle) * planar)),
            Round(cluster.PositionLy.Y + vertical),
            Round(cluster.PositionLy.Z + (Math.Sin(angle) * planar)));

        return new UniverseLocalGroupDescriptor(
            groupIndex,
            clusterIndex,
            name,
            position,
            UniverseMapConfig.GroupRadiusLy,
            seed);
    }

    /// <summary>Возвращает индекс местной группы, к которой приписана галактика.</summary>
    /// <param name="galaxyIndex">Индекс галактики (0–255).</param>
    /// <returns>Индекс группы 0 … <see cref="UniverseMapConfig.GroupCount"/>−1.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если индекс галактики вне диапазона.</exception>
    public static int GroupIndexForGalaxy(int galaxyIndex)
    {
        RequireGalaxyIndex(galaxyIndex);
        return galaxyIndex % UniverseMapConfig.GroupCount;
    }

    /// <summary>Возвращает индекс скопления, к которому приписана галактика.</summary>
    /// <param name="galaxyIndex">Индекс галактики (0–255).</param>
    /// <returns>Индекс скопления.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если индекс галактики вне диапазона.</exception>
    public static int ClusterIndexForGalaxy(int galaxyIndex)
        => GroupIndexForGalaxy(galaxyIndex) / UniverseMapConfig.GroupsPerCluster;

    /// <summary>Генерирует положение галактики в её местной группе.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="galaxyIndex">Индекс галактики (0–255).</param>
    /// <returns>Детерминированная привязка галактики к карте.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если индекс галактики вне диапазона.</exception>
    public static UniverseGalaxyAnchorDescriptor Galaxy(ulong worldSeed, int galaxyIndex)
    {
        RequireGalaxyIndex(galaxyIndex);
        int groupIndex = GroupIndexForGalaxy(galaxyIndex);
        int clusterIndex = groupIndex / UniverseMapConfig.GroupsPerCluster;
        UniverseLocalGroupDescriptor group = Group(worldSeed, groupIndex);

        ulong seed = SeedHelper.Combine(RootSeed(worldSeed), "galaxy-anchor", (ulong)(uint)galaxyIndex);
        var random = new DeterministicRandom(seed);

        double angle = random.NextDouble(0.0, Math.Tau);
        double offset;
        if (galaxyIndex == 0)
        {
            // Домашняя галактика — в центре своей группы, чтобы окрестности были предсказуемы.
            offset = HomeGalaxyOffsetFactor * UniverseMapConfig.GroupRadiusLy;
        }
        else
        {
            double volumeFraction = random.NextDouble(GalaxyMinRadiusFactor, 1.0);
            offset = GalaxySpreadFactor * UniverseMapConfig.GroupRadiusLy * Math.Sqrt(volumeFraction);
        }

        double vertical = random.NextDouble(-0.2, 0.2) * offset;
        double planar = Math.Sqrt(Math.Max(0.0, (offset * offset) - (vertical * vertical)));
        var position = new Vector3D(
            Round(group.PositionLy.X + (Math.Cos(angle) * planar)),
            Round(group.PositionLy.Y + vertical),
            Round(group.PositionLy.Z + (Math.Sin(angle) * planar)));

        return new UniverseGalaxyAnchorDescriptor(galaxyIndex, groupIndex, clusterIndex, position, seed);
    }

    /// <summary>Все галактики, приписанные к местной группе, в порядке возрастания индекса.</summary>
    /// <param name="groupIndex">Индекс местной группы.</param>
    /// <returns>Список индексов галактик; пустой при некорректном индексе группы.</returns>
    public static int[] GalaxiesInGroup(int groupIndex)
    {
        if (groupIndex < 0 || groupIndex >= UniverseMapConfig.GroupCount)
        {
            return Array.Empty<int>();
        }

        int count = ((UniverseMapConfig.GalaxyCount - 1 - groupIndex) / UniverseMapConfig.GroupCount) + 1;
        var result = new int[count];
        for (int i = 0; i < count; i++)
        {
            result[i] = groupIndex + (i * UniverseMapConfig.GroupCount);
        }

        return result;
    }

    private static void RequireGalaxyIndex(int galaxyIndex)
    {
        if (galaxyIndex < 0 || galaxyIndex >= UniverseMapConfig.GalaxyCount)
        {
            throw new ArgumentOutOfRangeException(
                nameof(galaxyIndex),
                galaxyIndex,
                $"Индекс галактики должен быть в диапазоне 0–{UniverseMapConfig.GalaxyCount - 1}.");
        }
    }

    private static double Round(double value) => Math.Round(value, PositionRoundingDigits);
}
