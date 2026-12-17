using System;
using DarkSpace.Core.CosmicEvents;
using DarkSpace.Core.Data;
using DarkSpace.Core.UniverseMap;

namespace DarkSpace.Core.Secrets;

/// <summary>
/// Адрес секретной системы в иерархии мира: скопление → группа → галактика → скрытый сектор →
/// система из резерва индексов.
/// </summary>
/// <remarks>
/// <para>
/// Секретные системы живут в выделенном секторе <see cref="SecretSectorIndex"/> (255) и занимают
/// 64 резервных индекса систем (<see cref="SecretSystemIndexMin"/> … <see cref="MaxSystemIndex"/>).
/// Такой диапазон не пересекается с обычной генерацией, поэтому скрытые миры не отнимают номера
/// у процедурных систем и не ломают существующие миры.
/// </para>
/// <para>
/// Запись неизменяема и не хранит ссылок на карту. <see cref="ToAddress"/> возвращает
/// <see cref="CosmicEventAddress"/>, а <see cref="SystemNodeId"/> совместим с
/// <see cref="UniverseNodeId"/>, поэтому карта, события и сеть используют один и тот же адрес.
/// </para>
/// </remarks>
public sealed record SecretSystemLocation
{
    /// <summary>Скрытый сектор, отведённый под секретные системы.</summary>
    public const int SecretSectorIndex = 255;

    /// <summary>Первый резервный индекс системы.</summary>
    public const int SecretSystemIndexMin = 4032;

    /// <summary>Последний резервный индекс системы.</summary>
    public const int MaxSystemIndex = CosmicEventAddress.MaxSystemIndex;

    /// <summary>Количество слотов секретных систем (4032…4095).</summary>
    public const int MaxSecretSlots = MaxSystemIndex - SecretSystemIndexMin + 1;

    /// <summary>Максимальный индекс скопления.</summary>
    public const int MaxClusterIndex = CosmicEventAddress.MaxClusterIndex;

    /// <summary>Максимальный индекс местной группы.</summary>
    public const int MaxGroupIndex = CosmicEventAddress.MaxGroupIndex;

    /// <summary>Максимальный индекс галактики.</summary>
    public const int MaxGalaxyIndex = CosmicEventAddress.MaxGalaxyIndex;

    /// <summary>Создаёт адрес секретной системы с проверкой резервного диапазона.</summary>
    /// <param name="clusterIndex">Индекс скопления 0..15.</param>
    /// <param name="groupIndex">Индекс местной группы 0..15.</param>
    /// <param name="galaxyIndex">Индекс галактики 0..255.</param>
    /// <param name="systemIndex">Резервный индекс системы 4032..4095.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если индекс вне диапазона или система не в резерве.</exception>
    public SecretSystemLocation(
        int clusterIndex,
        int groupIndex,
        int galaxyIndex,
        int systemIndex)
    {
        RequireRange(clusterIndex, 0, MaxClusterIndex, nameof(clusterIndex));
        RequireRange(groupIndex, 0, MaxGroupIndex, nameof(groupIndex));
        RequireRange(galaxyIndex, 0, MaxGalaxyIndex, nameof(galaxyIndex));
        RequireRange(systemIndex, SecretSystemIndexMin, MaxSystemIndex, nameof(systemIndex));

        ClusterIndex = clusterIndex;
        GroupIndex = groupIndex;
        GalaxyIndex = galaxyIndex;
        SystemIndex = systemIndex;
    }

    /// <summary>Индекс скопления.</summary>
    public int ClusterIndex { get; }

    /// <summary>Индекс местной группы.</summary>
    public int GroupIndex { get; }

    /// <summary>Индекс галактики.</summary>
    public int GalaxyIndex { get; }

    /// <summary>Индекс системы из резервного диапазона.</summary>
    public int SystemIndex { get; }

    /// <summary>Скрытый сектор, в котором находится система.</summary>
    public int SectorIndex => SecretSectorIndex;

    /// <summary>Номер слота секрета 0..63.</summary>
    public int SecretSlot => SystemIndex - SecretSystemIndexMin;

    /// <summary>Совместимый идентификатор узла карты мироздания.</summary>
    public string SystemNodeId => UniverseNodeId.System(ClusterIndex, GroupIndex, GalaxyIndex, SystemIndex);

    /// <summary>Канонический идентификатор адреса (с сектором, без тела).</summary>
    public string CanonicalId => ToAddress().CanonicalId;

    /// <summary>Создаёт адрес события для этой системы.</summary>
    /// <param name="systemName">Имя системы (необязательно).</param>
    public CosmicEventAddress ToAddress(string? systemName = null)
        => CosmicEventAddress.System(
            ClusterIndex,
            GroupIndex,
            GalaxyIndex,
            SecretSectorIndex,
            SystemIndex,
            systemName);

    /// <summary>Создаёт адрес тела внутри секретной системы.</summary>
    /// <param name="bodyIndex">Индекс тела 0..63.</param>
    /// <param name="systemName">Имя системы (необязательно).</param>
    /// <param name="bodyName">Имя тела (необязательно).</param>
    public CosmicEventAddress ToBodyAddress(int bodyIndex, string? systemName = null, string? bodyName = null)
        => CosmicEventAddress.Body(
            ClusterIndex,
            GroupIndex,
            GalaxyIndex,
            SecretSectorIndex,
            SystemIndex,
            bodyIndex,
            systemName,
            bodyName);

    /// <summary>Расстояние до произвольного адреса мира в световых годах.</summary>
    /// <param name="observer">Адрес наблюдателя.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="observer"/> равен <see langword="null"/>.</exception>
    public double DistanceLyTo(CosmicEventAddress observer)
    {
        ArgumentNullException.ThrowIfNull(observer);
        return ToAddress().DistanceLyTo(observer);
    }

    /// <summary>Вектор направления от наблюдателя к системе (в световых годах, без нормализации).</summary>
    /// <param name="observer">Адрес наблюдателя.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="observer"/> равен <see langword="null"/>.</exception>
    public Vector3D DirectionFrom(CosmicEventAddress observer)
    {
        ArgumentNullException.ThrowIfNull(observer);
        Vector3D target = ToAddress().PositionLy;
        Vector3D origin = observer.PositionLy;
        return target - origin;
    }

    /// <summary>
    /// Детерминированно выбирает адрес системы для слота секрета.
    /// </summary>
    /// <param name="root">Корневой сид <see cref="SecretSystemSeeds.Root"/>.</param>
    /// <param name="slot">Номер слота 0..63.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если слот вне диапазона.</exception>
    public static SecretSystemLocation Resolve(ulong root, int slot)
    {
        RequireRange(slot, 0, MaxSecretSlots - 1, nameof(slot));

        ulong hash = SecretSystemSeeds.For(root, 0UL, SecretSystemSeeds.PurposeLocation, slot);
        int galaxy = (int)(hash % (ulong)(MaxGalaxyIndex + 1));
        int cluster = (int)((hash >> 8) % (ulong)(MaxClusterIndex + 1));
        int group = (int)((hash >> 12) % (ulong)(MaxGroupIndex + 1));
        return new SecretSystemLocation(cluster, group, galaxy, SecretSystemIndexMin + slot);
    }

    /// <summary>Проверяет, является ли адрес события адресом секретной системы.</summary>
    /// <param name="address">Адрес события или <see langword="null"/>.</param>
    public static bool IsSecretAddress(CosmicEventAddress? address)
    {
        if (address == null)
        {
            return false;
        }

        return address.SectorIndex == SecretSectorIndex
            && address.SystemIndex >= SecretSystemIndexMin
            && address.SystemIndex <= MaxSystemIndex;
    }

    /// <summary>Пытается собрать локацию из идентификатора узла карты.</summary>
    /// <param name="nodeId">Идентификатор вида <c>u/c0/g0/x1/s4032</c>.</param>
    /// <param name="location">Разобранная локация или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если узел корректен и попадает в резерв секретов.</returns>
    public static bool TryFromNodeId(string? nodeId, out SecretSystemLocation? location)
    {
        location = null;
        if (string.IsNullOrWhiteSpace(nodeId) || !UniverseNodeId.TryParse(nodeId, out UniverseNodeAddress? parsed))
        {
            return false;
        }

        if (parsed == null || parsed.SystemIndex < SecretSystemIndexMin || parsed.SystemIndex > MaxSystemIndex)
        {
            return false;
        }

        try
        {
            location = new SecretSystemLocation(
                parsed.ClusterIndex,
                parsed.GroupIndex,
                parsed.GalaxyIndex,
                parsed.SystemIndex);
            return true;
        }
        catch (ArgumentOutOfRangeException)
        {
            location = null;
            return false;
        }
    }

    /// <inheritdoc />
    public override string ToString() => CanonicalId;

    private static void RequireRange(int value, int min, int max, string parameterName)
    {
        if (value < min || value > max)
        {
            throw new ArgumentOutOfRangeException(
                parameterName,
                value,
                $"Индекс должен быть в диапазоне {min}..{max}.");
        }
    }
}
