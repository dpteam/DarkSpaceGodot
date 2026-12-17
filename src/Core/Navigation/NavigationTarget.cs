using System;
using System.Globalization;
using DarkSpace.Core.Attractors;
using AttractorIndexValue = DarkSpace.Core.Attractors.AttractorIndex;
using DarkSpace.Core.Data;
using DarkSpace.Core.UniverseMap;
using UniverseMapModel = DarkSpace.Core.UniverseMap.UniverseMap;

namespace DarkSpace.Core.Navigation;

/// <summary>Вид цели навигации: от узла карты мироздания до координат и Аттрактора.</summary>
public enum NavigationTargetKind
{
    /// <summary>Цель не задана.</summary>
    None = 0,

    /// <summary>Узел карты мироздания (звезда, галактика, скопление и т. д.).</summary>
    MapNode = 1,

    /// <summary>Звёздная система по индексам галактики/системы.</summary>
    System = 2,

    /// <summary>Планета системы.</summary>
    Planet = 3,

    /// <summary>Тело/объект системы (станция, луна, пояс и т. п.).</summary>
    Body = 4,

    /// <summary>Станция системы.</summary>
    Station = 5,

    /// <summary>Аттрактор (инвертированная галактика −1…−256).</summary>
    Attractor = 6,

    /// <summary>Отрицательный индекс Аттрактора без сгенерированного узла.</summary>
    NegativeIndex = 7,

    /// <summary>Свободные координаты в световых годах.</summary>
    Coordinates = 8,
}

/// <summary>Причина отказа в полёте к выбранной цели.</summary>
public enum NavigationDenialReason
{
    /// <summary>Отказа нет.</summary>
    None = 0,

    /// <summary>Цель не выбрана.</summary>
    NoTarget = 1,

    /// <summary>Цель совпадает с текущим положением корабля.</summary>
    SameLocation = 2,

    /// <summary>Цель неизвестна/не найдена.</summary>
    UnknownTarget = 3,

    /// <summary>Не хватает топлива.</summary>
    NoFuel = 4,

    /// <summary>Нужна более высокая технология путешествий.</summary>
    TechLocked = 5,

    /// <summary>Слишком далеко для текущего двигателя.</summary>
    TooFar = 6,

    /// <summary>Превышен лимит прыжков на участке.</summary>
    RangeExceeded = 7,

    /// <summary>Цель заблокирована (закрыта/недоступна).</summary>
    Blocked = 8,

    /// <summary>Аттрактор без допуска Архитектора.</summary>
    AttractorLocked = 9,

    /// <summary>Путь не найден.</summary>
    NoPath = 10,

    /// <summary>Риск маршрута выше допустимого.</summary>
    RiskTooHigh = 11,

    /// <summary>Маршрут не укладывается в бюджет времени.</summary>
    TimeExceeded = 12,

    /// <summary>Некорректные параметры цели.</summary>
    InvalidTarget = 13,
}

/// <summary>
/// Единая цель навигации с карты/из списка мест: узел карты, система, планета, тело, станция,
/// Аттрактор, отрицательный индекс или координаты. Чистые данные без ссылок на мир.
/// </summary>
public sealed record NavigationTarget
{
    /// <summary>Вид цели.</summary>
    public NavigationTargetKind Kind { get; init; } = NavigationTargetKind.None;

    /// <summary>Канонический идентификатор цели (id узла, <c>attractor:-N</c>, ключ системы и т. п.).</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>Отображаемое имя цели.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Идентификатор узла карты мироздания (если есть).</summary>
    public string? NodeId { get; init; }

    /// <summary>Индекс галактики или −1.</summary>
    public int GalaxyIndex { get; init; } = -1;

    /// <summary>Индекс системы или −1.</summary>
    public int SystemIndex { get; init; } = -1;

    /// <summary>Индекс тела/планеты в системе или −1.</summary>
    public int BodyIndex { get; init; } = -1;

    /// <summary>Знаковый индекс Аттрактора (−1…−256) или 0.</summary>
    public int AttractorIndex { get; init; }

    /// <summary>Координаты цели в световых годах (для Аттракторов и свободных координат).</summary>
    public Vector3D CoordinatesLy { get; init; } = Vector3D.Zero;

    /// <summary>Заданы ли координаты цели.</summary>
    public bool HasCoordinates { get; init; }

    /// <summary>Стабильный ключ якоря бесшовного мира.</summary>
    public string AnchorKey { get; init; } = string.Empty;

    /// <summary>Известна ли цель (для тумана неизвестного).</summary>
    public bool IsKnown { get; init; } = true;

    /// <summary>Цель заблокирована для обычного полёта.</summary>
    public bool IsLocked { get; init; }

    /// <summary>Причина блокировки (для интерфейса).</summary>
    public string LockReason { get; init; } = string.Empty;

    /// <summary>Пустая цель.</summary>
    public static NavigationTarget None { get; } = new();

    /// <summary>Строит цель по узлу карты мироздания.</summary>
    /// <param name="node">Узел карты.</param>
    /// <returns>Цель навигации.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="node"/> равен <see langword="null"/>.</exception>
    public static NavigationTarget FromMapNode(UniverseNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return new NavigationTarget
        {
            Kind = node.Kind == UniverseNodeKind.Universe || node.Kind == UniverseNodeKind.Cluster
                || node.Kind == UniverseNodeKind.LocalGroup || node.Kind == UniverseNodeKind.Galaxy
                || node.Kind == UniverseNodeKind.Star || node.Kind == UniverseNodeKind.LocalStars
                ? NavigationTargetKind.MapNode
                : NavigationTargetKind.System,
            Id = node.Id,
            Name = node.Name,
            NodeId = node.Id,
            GalaxyIndex = node.GalaxyIndex,
            SystemIndex = node.SystemIndex,
            AnchorKey = MapNodeAnchorKey(node.Id),
            IsKnown = true,
        };
    }

    /// <summary>Строит цель «звёздная система» по индексам галактики и системы.</summary>
    /// <param name="galaxyIndex">Индекс галактики 0…255.</param>
    /// <param name="systemIndex">Индекс системы.</param>
    /// <param name="name">Имя системы (может быть пустым).</param>
    /// <returns>Цель навигации.</returns>
    public static NavigationTarget FromSystem(int galaxyIndex, int systemIndex, string? name = null)
    {
        string nodeId = SystemNodeId(galaxyIndex, systemIndex);
        return new NavigationTarget
        {
            Kind = NavigationTargetKind.System,
            Id = nodeId,
            Name = string.IsNullOrWhiteSpace(name) ? "система " + systemIndex.ToString(CultureInfo.InvariantCulture) : name.Trim(),
            NodeId = nodeId,
            GalaxyIndex = galaxyIndex,
            SystemIndex = systemIndex,
            AnchorKey = SystemAnchorKey(galaxyIndex, systemIndex),
            IsKnown = true,
        };
    }

    /// <summary>Строит цель «планета системы».</summary>
    /// <param name="galaxyIndex">Индекс галактики.</param>
    /// <param name="systemIndex">Индекс системы.</param>
    /// <param name="bodyIndex">Индекс планеты/тела.</param>
    /// <param name="name">Имя планеты.</param>
    /// <returns>Цель навигации.</returns>
    public static NavigationTarget FromPlanet(int galaxyIndex, int systemIndex, int bodyIndex, string name)
        => BodyLike(NavigationTargetKind.Planet, galaxyIndex, systemIndex, bodyIndex, name);

    /// <summary>Строит цель «тело системы».</summary>
    /// <param name="galaxyIndex">Индекс галактики.</param>
    /// <param name="systemIndex">Индекс системы.</param>
    /// <param name="bodyIndex">Индекс тела.</param>
    /// <param name="name">Имя тела.</param>
    /// <returns>Цель навигации.</returns>
    public static NavigationTarget FromBody(int galaxyIndex, int systemIndex, int bodyIndex, string name)
        => BodyLike(NavigationTargetKind.Body, galaxyIndex, systemIndex, bodyIndex, name);

    /// <summary>Строит цель «станция системы».</summary>
    /// <param name="galaxyIndex">Индекс галактики.</param>
    /// <param name="systemIndex">Индекс системы.</param>
    /// <param name="name">Имя станции.</param>
    /// <returns>Цель навигации.</returns>
    public static NavigationTarget FromStation(int galaxyIndex, int systemIndex, string name)
    {
        string nodeId = SystemNodeId(galaxyIndex, systemIndex);
        return new NavigationTarget
        {
            Kind = NavigationTargetKind.Station,
            Id = "station:" + GalaxySystemToken(galaxyIndex, systemIndex),
            Name = string.IsNullOrWhiteSpace(name) ? "станция" : name.Trim(),
            NodeId = nodeId,
            GalaxyIndex = galaxyIndex,
            SystemIndex = systemIndex,
            AnchorKey = "nav:station:" + GalaxySystemToken(galaxyIndex, systemIndex),
            IsKnown = true,
        };
    }

    /// <summary>Строит цель по узлу Аттрактора.</summary>
    /// <param name="node">Узел Аттрактора.</param>
    /// <returns>Цель навигации.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="node"/> равен <see langword="null"/>.</exception>
    public static NavigationTarget FromAttractor(AttractorNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return new NavigationTarget
        {
            Kind = NavigationTargetKind.Attractor,
            Id = node.Id,
            Name = node.Name,
            AttractorIndex = node.SignedIndex,
            CoordinatesLy = new Vector3D(node.X, node.Y, node.Z),
            HasCoordinates = true,
            AnchorKey = AttractorSeamless.AnchorStableKey(node.SignedIndex),
            IsKnown = true,
        };
    }

    /// <summary>Строит цель по отрицательному индексу Аттрактора (без сгенерированного узла).</summary>
    /// <param name="signedIndex">Знаковый индекс −1…−256.</param>
    /// <param name="name">Имя (необязательно).</param>
    /// <returns>Цель навигации.</returns>
    public static NavigationTarget FromAttractorIndex(int signedIndex, string? name = null)
    {
        bool valid = AttractorIndexValue.TryFromSigned(signedIndex, out AttractorIndexValue index);
        string id = valid
            ? index.Id
            : "attractor:" + signedIndex.ToString(CultureInfo.InvariantCulture);
        return new NavigationTarget
        {
            Kind = valid ? NavigationTargetKind.Attractor : NavigationTargetKind.NegativeIndex,
            Id = id,
            Name = !string.IsNullOrWhiteSpace(name)
                ? name.Trim()
                : valid ? "Аттрактор −" + index.Ordinal.ToString(CultureInfo.InvariantCulture) : "неизвестный Аттрактор",
            AttractorIndex = signedIndex,
            AnchorKey = valid ? AttractorSeamless.AnchorStableKey(signedIndex) : "nav:attractor:" + signedIndex.ToString(CultureInfo.InvariantCulture),
            IsKnown = valid,
        };
    }

    /// <summary>Строит цель по свободным координатам в световых годах.</summary>
    /// <param name="name">Имя точки.</param>
    /// <param name="x">Координата X, св. лет.</param>
    /// <param name="y">Координата Y, св. лет.</param>
    /// <param name="z">Координата Z, св. лет.</param>
    /// <returns>Цель навигации.</returns>
    public static NavigationTarget FromCoordinates(string name, double x, double y, double z)
    {
        var point = new Vector3D(FiniteOrZero(x), FiniteOrZero(y), FiniteOrZero(z));
        string id = "coords:" + CoordinateToken(point);
        return new NavigationTarget
        {
            Kind = NavigationTargetKind.Coordinates,
            Id = id,
            Name = string.IsNullOrWhiteSpace(name) ? "координаты" : name.Trim(),
            CoordinatesLy = point,
            HasCoordinates = true,
            AnchorKey = "nav:coord:" + CoordinateToken(point),
            IsKnown = true,
        };
    }

    /// <summary>Строит цель по посещённому месту (для возврата).</summary>
    /// <param name="place">Посещённое место.</param>
    /// <returns>Цель навигации.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="place"/> равен <see langword="null"/>.</exception>
    public static NavigationTarget FromVisitedPlace(VisitedPlace place)
    {
        ArgumentNullException.ThrowIfNull(place);
        if (place.Kind == VisitedPlaceKind.Attractor || place.AttractorIndex != 0)
        {
            NavigationTarget target = FromAttractorIndex(place.AttractorIndex, place.Name);
            return target with
            {
                AnchorKey = string.IsNullOrWhiteSpace(place.AnchorKey) ? target.AnchorKey : place.AnchorKey,
            };
        }

        if (place.GalaxyIndex >= 0 && place.SystemIndex >= 0)
        {
            NavigationTarget target = place.Kind switch
            {
                VisitedPlaceKind.Planet => FromPlanet(place.GalaxyIndex, place.SystemIndex, place.BodyIndex, place.Name),
                VisitedPlaceKind.Station => FromStation(place.GalaxyIndex, place.SystemIndex, place.Name),
                VisitedPlaceKind.System => FromSystem(place.GalaxyIndex, place.SystemIndex, place.Name),
                _ => place.BodyIndex >= 0
                    ? FromBody(place.GalaxyIndex, place.SystemIndex, place.BodyIndex, place.Name)
                    : string.IsNullOrWhiteSpace(place.SystemNodeId)
                        ? FromSystem(place.GalaxyIndex, place.SystemIndex, place.Name)
                        : FromSystem(place.GalaxyIndex, place.SystemIndex, place.Name),
            };
            return target with
            {
                NodeId = string.IsNullOrWhiteSpace(place.SystemNodeId) ? target.NodeId : place.SystemNodeId,
                AnchorKey = string.IsNullOrWhiteSpace(place.AnchorKey) ? target.AnchorKey : place.AnchorKey,
            };
        }

        if (!string.IsNullOrWhiteSpace(place.SystemNodeId))
        {
            return new NavigationTarget
            {
                Kind = NavigationTargetKind.System,
                Id = place.SystemNodeId,
                Name = place.Name,
                NodeId = place.SystemNodeId,
                AnchorKey = string.IsNullOrWhiteSpace(place.AnchorKey) ? MapNodeAnchorKey(place.SystemNodeId) : place.AnchorKey,
                IsKnown = true,
            };
        }

        return FromCoordinates(place.Name, place.X, place.Y, place.Z);
    }

    /// <summary>Возвращает канонический id узла системы для индексов галактики и системы.</summary>
    /// <param name="galaxyIndex">Индекс галактики 0…255.</param>
    /// <param name="systemIndex">Индекс системы (неотрицательный).</param>
    /// <returns>Строковый id вида <c>u/c0/g0/x0/s0</c>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если индексы отрицательны или галактика вне диапазона.</exception>
    public static string SystemNodeId(int galaxyIndex, int systemIndex)
    {
        if (galaxyIndex < 0 || galaxyIndex >= UniverseMapConfig.GalaxyCount)
        {
            throw new ArgumentOutOfRangeException(nameof(galaxyIndex), galaxyIndex, "Индекс галактики вне диапазона.");
        }

        if (systemIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(systemIndex), systemIndex, "Индекс системы не может быть отрицательным.");
        }

        int group = galaxyIndex % UniverseMapConfig.GroupCount;
        int cluster = group / UniverseMapConfig.GroupsPerCluster;
        return UniverseNodeId.System(cluster, group, galaxyIndex, systemIndex);
    }

    /// <summary>Стабильный ключ якоря узла карты.</summary>
    /// <param name="nodeId">Идентификатор узла.</param>
    /// <returns>Ключ якоря.</returns>
    public static string MapNodeAnchorKey(string nodeId) => "nav:node:" + nodeId;

    /// <summary>Стабильный ключ якоря системы.</summary>
    /// <param name="galaxyIndex">Индекс галактики.</param>
    /// <param name="systemIndex">Индекс системы.</param>
    /// <returns>Ключ якоря.</returns>
    public static string SystemAnchorKey(int galaxyIndex, int systemIndex)
        => "nav:system:" + GalaxySystemToken(galaxyIndex, systemIndex);

    /// <summary>
    /// Определяет id узла карты для цели (если цель привязана к карте/системе).
    /// </summary>
    /// <param name="map">Карта мироздания для проверки существования узла.</param>
    /// <param name="nodeId">Найденный id узла или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если узел найден на карте.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="map"/> равен <see langword="null"/>.</exception>
    public bool TryResolveMapNodeId(UniverseMapModel map, out string? nodeId)
    {
        ArgumentNullException.ThrowIfNull(map);
        nodeId = null;
        if (Kind is NavigationTargetKind.None or NavigationTargetKind.Attractor or NavigationTargetKind.NegativeIndex
            || Kind == NavigationTargetKind.Coordinates)
        {
            return false;
        }

        string? candidate = NodeId;
        if (string.IsNullOrWhiteSpace(candidate) && GalaxyIndex >= 0 && SystemIndex >= 0
            && GalaxyIndex < UniverseMapConfig.GalaxyCount)
        {
            candidate = SystemNodeId(GalaxyIndex, SystemIndex);
        }

        if (string.IsNullOrWhiteSpace(candidate) || map.GetNode(candidate) is null)
        {
            return false;
        }

        nodeId = candidate;
        return true;
    }

    /// <summary>Канонический строковый ключ цели (для IntentId, посещённых мест и логов).</summary>
    /// <returns>Детерминированный ключ.</returns>
    public string StableKey()
    {
        if (!string.IsNullOrWhiteSpace(AnchorKey))
        {
            return AnchorKey;
        }

        return Kind switch
        {
            NavigationTargetKind.MapNode => MapNodeAnchorKey(NodeId ?? Id),
            NavigationTargetKind.System => !string.IsNullOrWhiteSpace(NodeId) ? MapNodeAnchorKey(NodeId) : SystemAnchorKey(GalaxyIndex, SystemIndex),
            NavigationTargetKind.Planet or NavigationTargetKind.Body => "nav:body:" + GalaxySystemToken(GalaxyIndex, SystemIndex) + ":" + BodyIndex.ToString(CultureInfo.InvariantCulture),
            NavigationTargetKind.Station => "nav:station:" + GalaxySystemToken(GalaxyIndex, SystemIndex),
            NavigationTargetKind.Attractor or NavigationTargetKind.NegativeIndex => AttractorIndex != 0
                ? AttractorSeamless.AnchorStableKey(AttractorIndex)
                : "nav:attractor:" + AttractorIndex.ToString(CultureInfo.InvariantCulture),
            NavigationTargetKind.Coordinates => "nav:coord:" + CoordinateToken(CoordinatesLy),
            _ => Id,
        };
    }

    private static NavigationTarget BodyLike(NavigationTargetKind kind, int galaxyIndex, int systemIndex, int bodyIndex, string name)
    {
        string nodeId = SystemNodeId(galaxyIndex, systemIndex);
        string token = GalaxySystemToken(galaxyIndex, systemIndex) + ":" + bodyIndex.ToString(CultureInfo.InvariantCulture);
        return new NavigationTarget
        {
            Kind = kind,
            Id = (kind == NavigationTargetKind.Planet ? "planet:" : "body:") + token,
            Name = string.IsNullOrWhiteSpace(name) ? (kind == NavigationTargetKind.Planet ? "планета" : "тело") : name.Trim(),
            NodeId = nodeId,
            GalaxyIndex = galaxyIndex,
            SystemIndex = systemIndex,
            BodyIndex = bodyIndex,
            AnchorKey = "nav:body:" + token,
            IsKnown = true,
        };
    }

    private static string GalaxySystemToken(int galaxyIndex, int systemIndex)
        => galaxyIndex.ToString(CultureInfo.InvariantCulture) + ":" + systemIndex.ToString(CultureInfo.InvariantCulture);

    private static string CoordinateToken(Vector3D point)
        => point.X.ToString("0.###", CultureInfo.InvariantCulture) + ","
            + point.Y.ToString("0.###", CultureInfo.InvariantCulture) + ","
            + point.Z.ToString("0.###", CultureInfo.InvariantCulture);

    private static double FiniteOrZero(double value)
        => double.IsNaN(value) || double.IsInfinity(value) ? 0.0 : value;
}
