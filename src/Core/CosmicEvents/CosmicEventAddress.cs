using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Data;
using DarkSpace.Core.UniverseMap;

namespace DarkSpace.Core.CosmicEvents;

/// <summary>
/// Иерархический адрес космического события: вселенная → скопление → местная группа →
/// галактика → сектор → звёздная система → тело.
/// </summary>
/// <remarks>
/// <para>
/// Адрес — чистая неизменяемая запись без ссылок на карту и состояние мира. Уровни хранятся
/// индексами; отсутствующий уровень равен −1, поэтому один тип адреса покрывает событие
/// масштаба всей вселенной и событие на конкретной планете.
/// </para>
/// <para>
/// <see cref="SystemNodeId"/> совместим с каноническими идентификаторами
/// <see cref="UniverseNodeId"/> (для систем), а <see cref="CanonicalId"/> добавляет сектор и тело.
/// Координаты — приближённые центры уровней в световых годах: они детерминированно выводятся из
/// индексов и нужны для дистанции, задержки света и сортировки, а не для физики. При интеграции
/// с <c>UniverseMap</c> координаты заменяются реальными позициями узлов без изменения API.
/// </para>
/// </remarks>
public sealed record CosmicEventAddress
{
    /// <summary>Максимальный индекс скопления.</summary>
    public const int MaxClusterIndex = 15;

    /// <summary>Максимальный индекс местной группы.</summary>
    public const int MaxGroupIndex = 15;

    /// <summary>Максимальный индекс галактики (как в генераторе: 0–255).</summary>
    public const int MaxGalaxyIndex = 255;

    /// <summary>Максимальный индекс сектора внутри галактики.</summary>
    public const int MaxSectorIndex = 255;

    /// <summary>Максимальный индекс звёздной системы.</summary>
    public const int MaxSystemIndex = 4095;

    /// <summary>Максимальный индекс тела внутри системы.</summary>
    public const int MaxBodyIndex = 63;

    /// <summary>Максимальная длина имени системы/тела, символы.</summary>
    public const int MaxNameLength = 64;

    /// <summary>
    /// Создаёт адрес с проверкой иерархии. Если координаты не заданы, они выводятся из индексов.
    /// </summary>
    /// <param name="clusterIndex">Индекс скопления или −1.</param>
    /// <param name="groupIndex">Индекс местной группы или −1.</param>
    /// <param name="galaxyIndex">Индекс галактики или −1.</param>
    /// <param name="sectorIndex">Индекс сектора или −1.</param>
    /// <param name="systemIndex">Индекс системы или −1.</param>
    /// <param name="bodyIndex">Индекс тела или −1.</param>
    /// <param name="positionLy">Координаты центра в световых годах; <see langword="null"/> — приближённые.</param>
    /// <param name="systemName">Имя системы (необязательно).</param>
    /// <param name="bodyName">Имя тела (необязательно).</param>
    /// <exception cref="ArgumentOutOfRangeException">Если индекс вне диапазона или нарушена иерархия.</exception>
    public CosmicEventAddress(
        int clusterIndex,
        int groupIndex,
        int galaxyIndex,
        int sectorIndex,
        int systemIndex,
        int bodyIndex,
        Vector3D? positionLy = null,
        string? systemName = null,
        string? bodyName = null)
    {
        RequireRange(clusterIndex, MaxClusterIndex, nameof(clusterIndex));
        RequireRange(groupIndex, MaxGroupIndex, nameof(groupIndex));
        RequireRange(galaxyIndex, MaxGalaxyIndex, nameof(galaxyIndex));
        RequireRange(sectorIndex, MaxSectorIndex, nameof(sectorIndex));
        RequireRange(systemIndex, MaxSystemIndex, nameof(systemIndex));
        RequireRange(bodyIndex, MaxBodyIndex, nameof(bodyIndex));

        RequireParent(clusterIndex, groupIndex, nameof(groupIndex));
        RequireParent(groupIndex, galaxyIndex, nameof(galaxyIndex));
        RequireParent(galaxyIndex, sectorIndex, nameof(sectorIndex));
        RequireParent(galaxyIndex, systemIndex, nameof(systemIndex));
        RequireParent(systemIndex, bodyIndex, nameof(bodyIndex));

        ClusterIndex = clusterIndex;
        GroupIndex = groupIndex;
        GalaxyIndex = galaxyIndex;
        SectorIndex = sectorIndex;
        SystemIndex = systemIndex;
        BodyIndex = bodyIndex;
        SystemName = NormalizeName(systemName);
        BodyName = NormalizeName(bodyName);
        PositionLy = positionLy ?? ApproximatePosition(
            clusterIndex,
            groupIndex,
            galaxyIndex,
            sectorIndex,
            systemIndex,
            bodyIndex);
    }

    /// <summary>Индекс скопления или −1.</summary>
    public int ClusterIndex { get; }

    /// <summary>Индекс местной группы или −1.</summary>
    public int GroupIndex { get; }

    /// <summary>Индекс галактики или −1.</summary>
    public int GalaxyIndex { get; }

    /// <summary>Индекс сектора или −1.</summary>
    public int SectorIndex { get; }

    /// <summary>Индекс звёздной системы или −1.</summary>
    public int SystemIndex { get; }

    /// <summary>Индекс тела или −1.</summary>
    public int BodyIndex { get; }

    /// <summary>Имя системы или пустая строка.</summary>
    public string SystemName { get; }

    /// <summary>Имя тела или пустая строка.</summary>
    public string BodyName { get; }

    /// <summary>Приближённые (или заданные) координаты центра в световых годах.</summary>
    public Vector3D PositionLy { get; }

    /// <summary>Уровень, на котором находится событие.</summary>
    public CosmicEventAddressLevel Level
    {
        get
        {
            if (BodyIndex >= 0)
            {
                return CosmicEventAddressLevel.Body;
            }

            if (SystemIndex >= 0)
            {
                return CosmicEventAddressLevel.System;
            }

            if (SectorIndex >= 0)
            {
                return CosmicEventAddressLevel.Sector;
            }

            if (GalaxyIndex >= 0)
            {
                return CosmicEventAddressLevel.Galaxy;
            }

            if (GroupIndex >= 0)
            {
                return CosmicEventAddressLevel.Group;
            }

            return ClusterIndex >= 0 ? CosmicEventAddressLevel.Cluster : CosmicEventAddressLevel.Universe;
        }
    }

    /// <summary>Совместимый идентификатор системы карты мироздания или <see langword="null"/>.</summary>
    public string? SystemNodeId => SystemIndex >= 0
        ? UniverseNodeId.System(ClusterIndex, GroupIndex, GalaxyIndex, SystemIndex)
        : null;

    /// <summary>Канонический идентификатор адреса (включая сектор и тело).</summary>
    public string CanonicalId
    {
        get
        {
            string id = UniverseNodeId.RootId;
            if (ClusterIndex >= 0)
            {
                id += "/c" + Index(ClusterIndex);
            }

            if (GroupIndex >= 0)
            {
                id += "/g" + Index(GroupIndex);
            }

            if (GalaxyIndex >= 0)
            {
                id += "/x" + Index(GalaxyIndex);
            }

            if (SectorIndex >= 0)
            {
                id += "/sec" + Index(SectorIndex);
            }

            if (SystemIndex >= 0)
            {
                id += "/s" + Index(SystemIndex);
            }

            if (BodyIndex >= 0)
            {
                id += "/b" + Index(BodyIndex);
            }

            return id;
        }
    }

    /// <summary>Адрес вселенной без вложенных уровней.</summary>
    public static CosmicEventAddress Universe() => new(-1, -1, -1, -1, -1, -1);

    /// <summary>Адрес скопления галактик.</summary>
    /// <param name="clusterIndex">Индекс скопления.</param>
    public static CosmicEventAddress Cluster(int clusterIndex)
        => new(clusterIndex, -1, -1, -1, -1, -1);

    /// <summary>Адрес местной группы.</summary>
    /// <param name="clusterIndex">Индекс скопления.</param>
    /// <param name="groupIndex">Индекс местной группы.</param>
    public static CosmicEventAddress Group(int clusterIndex, int groupIndex)
        => new(clusterIndex, groupIndex, -1, -1, -1, -1);

    /// <summary>Адрес галактики.</summary>
    /// <param name="clusterIndex">Индекс скопления.</param>
    /// <param name="groupIndex">Индекс местной группы.</param>
    /// <param name="galaxyIndex">Индекс галактики.</param>
    public static CosmicEventAddress Galaxy(int clusterIndex, int groupIndex, int galaxyIndex)
        => new(clusterIndex, groupIndex, galaxyIndex, -1, -1, -1);

    /// <summary>Адрес звёздной системы.</summary>
    /// <param name="clusterIndex">Индекс скопления.</param>
    /// <param name="groupIndex">Индекс местной группы.</param>
    /// <param name="galaxyIndex">Индекс галактики.</param>
    /// <param name="sectorIndex">Индекс сектора или −1.</param>
    /// <param name="systemIndex">Индекс системы.</param>
    /// <param name="systemName">Имя системы (необязательно).</param>
    public static CosmicEventAddress System(
        int clusterIndex,
        int groupIndex,
        int galaxyIndex,
        int sectorIndex,
        int systemIndex,
        string? systemName = null)
        => new(clusterIndex, groupIndex, galaxyIndex, sectorIndex, systemIndex, -1, null, systemName);

    /// <summary>Адрес тела внутри системы.</summary>
    /// <param name="clusterIndex">Индекс скопления.</param>
    /// <param name="groupIndex">Индекс местной группы.</param>
    /// <param name="galaxyIndex">Индекс галактики.</param>
    /// <param name="sectorIndex">Индекс сектора или −1.</param>
    /// <param name="systemIndex">Индекс системы.</param>
    /// <param name="bodyIndex">Индекс тела/планеты.</param>
    /// <param name="systemName">Имя системы (необязательно).</param>
    /// <param name="bodyName">Имя тела (необязательно).</param>
    public static CosmicEventAddress Body(
        int clusterIndex,
        int groupIndex,
        int galaxyIndex,
        int sectorIndex,
        int systemIndex,
        int bodyIndex,
        string? systemName = null,
        string? bodyName = null)
        => new(clusterIndex, groupIndex, galaxyIndex, sectorIndex, systemIndex, bodyIndex, null, systemName, bodyName);

    /// <summary>Расстояние до другого адреса в световых годах.</summary>
    /// <param name="other">Другой адрес.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="other"/> равен <see langword="null"/>.</exception>
    public double DistanceLyTo(CosmicEventAddress other)
    {
        ArgumentNullException.ThrowIfNull(other);
        double dx = PositionLy.X - other.PositionLy.X;
        double dy = PositionLy.Y - other.PositionLy.Y;
        double dz = PositionLy.Z - other.PositionLy.Z;
        return Math.Sqrt((dx * dx) + (dy * dy) + (dz * dz));
    }

    /// <summary>Находится ли другой адрес в той же звёздной системе.</summary>
    /// <param name="other">Другой адрес.</param>
    public bool IsSameSystem(CosmicEventAddress other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return ClusterIndex == other.ClusterIndex
            && GroupIndex == other.GroupIndex
            && GalaxyIndex == other.GalaxyIndex
            && SectorIndex == other.SectorIndex
            && SystemIndex == other.SystemIndex;
    }

    /// <summary>Полное имя адреса для новостей и журнала: все уровни через стрелку.</summary>
    public string FormatFull()
    {
        var parts = new List<string>(7) { "Вселенная" };
        if (ClusterIndex >= 0)
        {
            parts.Add("Скопление " + Index(ClusterIndex));
        }

        if (GroupIndex >= 0)
        {
            parts.Add("Группа " + Index(GroupIndex));
        }

        if (GalaxyIndex >= 0)
        {
            parts.Add("Галактика " + Index(GalaxyIndex));
        }

        if (SectorIndex >= 0)
        {
            parts.Add("Сектор " + Index(SectorIndex));
        }

        if (SystemIndex >= 0)
        {
            parts.Add("Система " + SystemLabel());
        }

        if (BodyIndex >= 0)
        {
            parts.Add("Тело " + BodyLabel());
        }

        return string.Join(" → ", parts);
    }

    /// <summary>Короткое имя адреса для строки новости/журнала.</summary>
    public string FormatShort()
    {
        var parts = new List<string>(6);
        if (GalaxyIndex >= 0)
        {
            parts.Add("Галактика " + Index(GalaxyIndex));
        }

        if (SectorIndex >= 0)
        {
            parts.Add("сектор " + Index(SectorIndex));
        }

        if (SystemIndex >= 0)
        {
            parts.Add("система " + SystemLabel());
        }

        if (BodyIndex >= 0)
        {
            parts.Add("тело " + BodyLabel());
        }

        if (ClusterIndex >= 0)
        {
            parts.Insert(0, "Скопление " + Index(ClusterIndex));
        }

        return parts.Count == 0 ? "Вселенная" : string.Join(" · ", parts);
    }

    /// <summary>Приближённые координаты центра адреса в световых годах.</summary>
    /// <param name="clusterIndex">Индекс скопления или −1.</param>
    /// <param name="groupIndex">Индекс местной группы или −1.</param>
    /// <param name="galaxyIndex">Индекс галактики или −1.</param>
    /// <param name="sectorIndex">Индекс сектора или −1.</param>
    /// <param name="systemIndex">Индекс системы или −1.</param>
    /// <param name="bodyIndex">Индекс тела или −1.</param>
    public static Vector3D ApproximatePosition(
        int clusterIndex,
        int groupIndex,
        int galaxyIndex,
        int sectorIndex,
        int systemIndex,
        int bodyIndex)
    {
        double c = Math.Max(0, clusterIndex);
        double g = Math.Max(0, groupIndex);
        double x = Math.Max(0, galaxyIndex);
        double sec = Math.Max(0, sectorIndex);
        double sys = Math.Max(0, systemIndex);
        double body = Math.Max(0, bodyIndex);

        // Разные оси с разными масштабами, чтобы уровни не лежали на одной прямой.
        double px = (c * 120_000_000.0) + (g * 4_000_000.0) + (x * 120_000.0)
            + (sec * 1_200.0) + (sys * 24.0) + (body * 0.01);
        double py = (c * -37_000_000.0) + (g * 2_300_000.0) + (x * -73_000.0)
            + (sec * 430.0) + (sys * -11.0) + (body * 0.003);
        double pz = (c * 61_000_000.0) + (g * -1_700_000.0) + (x * 41_000.0)
            + (sec * -290.0) + (sys * 7.0) + (body * 0.007);
        return new Vector3D(px, py, pz);
    }

    /// <summary>
    /// Разбирает канонический идентификатор адреса (<c>u/c0/g0/x1/sec2/s3/b4</c>).
    /// </summary>
    /// <param name="id">Идентификатор адреса.</param>
    /// <param name="address">Разобранный адрес или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если идентификатор синтаксически корректен.</returns>
    public static bool TryParse(string? id, out CosmicEventAddress? address)
    {
        address = null;
        if (string.IsNullOrWhiteSpace(id) || id.Length > 128)
        {
            return false;
        }

        string[] tokens = id.Split('/');
        if (tokens.Length == 0 || !string.Equals(tokens[0], UniverseNodeId.RootId, StringComparison.Ordinal))
        {
            return false;
        }

        int cluster = -1;
        int group = -1;
        int galaxy = -1;
        int sector = -1;
        int system = -1;
        int body = -1;
        int position = 1;

        if (!TryConsume(tokens, ref position, "c", out cluster))
        {
            return false;
        }

        if (!TryConsume(tokens, ref position, "g", out group))
        {
            return false;
        }

        if (!TryConsume(tokens, ref position, "x", out galaxy))
        {
            return false;
        }

        if (!TryConsume(tokens, ref position, "sec", out sector))
        {
            return false;
        }

        if (!TryConsume(tokens, ref position, "s", out system))
        {
            return false;
        }

        if (!TryConsume(tokens, ref position, "b", out body))
        {
            return false;
        }

        if (position != tokens.Length)
        {
            return false;
        }

        try
        {
            address = new CosmicEventAddress(cluster, group, galaxy, sector, system, body);
            return true;
        }
        catch (ArgumentOutOfRangeException)
        {
            address = null;
            return false;
        }
    }

    /// <inheritdoc />
    public override string ToString() => CanonicalId;

    private string SystemLabel()
        => string.IsNullOrEmpty(SystemName) ? Index(SystemIndex) : SystemName;

    private string BodyLabel()
        => string.IsNullOrEmpty(BodyName) ? Index(BodyIndex) : BodyName;

    private static bool TryConsume(string[] tokens, ref int position, string prefix, out int value)
    {
        value = -1;
        if (position >= tokens.Length)
        {
            return true;
        }

        string token = tokens[position];
        if (!token.StartsWith(prefix, StringComparison.Ordinal))
        {
            return true;
        }

        // «s» не должен съедать «sec»: более длинный префикс проверяется первым.
        if (prefix.Length == 1 && token.Length > 1 && token[1] == 'e')
        {
            return true;
        }

        string digits = token.Substring(prefix.Length);
        if (!TryParseIndex(digits, out value))
        {
            return false;
        }

        position++;
        return true;
    }

    private static bool TryParseIndex(string digits, out int value)
    {
        value = -1;
        if (digits.Length == 0 || digits.Length > 6)
        {
            return false;
        }

        if (digits.Length > 1 && digits[0] == '0')
        {
            return false;
        }

        for (int i = 0; i < digits.Length; i++)
        {
            if (digits[i] is < '0' or > '9')
            {
                return false;
            }
        }

        return int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out value) && value >= 0;
    }

    private static string Index(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string NormalizeName(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        string trimmed = value.Trim();
        return trimmed.Length <= MaxNameLength ? trimmed : trimmed.Substring(0, MaxNameLength);
    }

    private static void RequireRange(int value, int max, string parameterName)
    {
        if (value < -1 || value > max)
        {
            throw new ArgumentOutOfRangeException(
                parameterName,
                value,
                $"Индекс должен быть в диапазоне −1..{max}.");
        }
    }

    private static void RequireParent(int parent, int child, string parameterName)
    {
        if (child >= 0 && parent < 0)
        {
            throw new ArgumentOutOfRangeException(
                parameterName,
                child,
                "Уровень адреса не может существовать без родительского уровня.");
        }
    }
}
