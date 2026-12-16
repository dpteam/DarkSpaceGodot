using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Generation;


namespace DarkSpace.Core.UniverseMap;

/// <summary>
/// Многоуровневая детерминированная карта мироздания Phase 0:
/// вселенная → скопления → местные группы → галактики → окрестности звёзд → системы.
/// </summary>
/// <remarks>
/// <para>
/// Карта — чистое ядро без движка, симуляции, снимка и сети. Она строится из мирового сида
/// (<see cref="WorldSeed"/>) и лениво материализует узлы по каноническому идентификатору
/// (<see cref="UniverseNodeId"/>). Существующие <c>GalaxyData</c> и <c>StarSystemData</c>
/// не изменяются: для 256 галактик карта хранит только производные координаты и имена.
/// </para>
/// <para>
/// Детерминизм: результат любого запроса зависит только от мирового сида, идентификатора узла
/// и параметров запроса — не от порядка обращений и не от культуры. Внутренние кэши ускоряют
/// повторные вызовы, но не меняют результат. Экземпляр не потокобезопасен: для параллельной
/// работы создавайте отдельную карту на поток с тем же сидом.
/// </para>
/// <para>
/// Иерархия узлов: у каталожной звезды родитель — галактика; её окрестности
/// (<see cref="UniverseNodeKind.LocalStars"/>) — дочерний узел-«пузырь», а сгенерированные
/// соседние звёзды — дети пузыря. Вложенность пузырей ограничена
/// <see cref="UniverseMapConfig.MaxNeighborhoodDepth"/> уровнями.
/// </para>
/// </remarks>
public sealed class UniverseMap
{
    private readonly Dictionary<string, UniverseNode> _nodes = new(StringComparer.Ordinal);
    private readonly Dictionary<string, IReadOnlyList<UniverseNode>> _childrenCache = new(StringComparer.Ordinal);
    private readonly Dictionary<string, IReadOnlyList<UniverseNode>> _neighborsCache = new(StringComparer.Ordinal);
    private readonly Dictionary<int, GalaxyData> _galaxyDataCache = new();
    private readonly Dictionary<int, UniverseGalaxyAnchorDescriptor> _anchorCache = new();
    private readonly Dictionary<int, IReadOnlyList<UniverseNode>> _systemsCache = new();
    private readonly UniverseClusterDescriptor[] _clusters;
    private readonly UniverseLocalGroupDescriptor[] _groups;

    /// <summary>Создаёт карту мироздания для мирового сида.</summary>
    /// <param name="worldSeed">Мировой сид (тот же, что используется галактиками и системами).</param>
    public UniverseMap(ulong worldSeed)
    {
        WorldSeed = worldSeed;
        _clusters = new UniverseClusterDescriptor[UniverseMapConfig.ClusterCount];
        _groups = new UniverseLocalGroupDescriptor[UniverseMapConfig.GroupCount];

        Root = Register(new UniverseNode(
            UniverseNodeId.RootId,
            null,
            UniverseMapLevel.Universe,
            UniverseNodeKind.Universe,
            "Вселенная",
            Vector3D.Zero,
            UniverseMapConfig.UniverseRadiusLy,
            UniverseCosmology.RootSeed(worldSeed),
            null,
            -1,
            -1,
            -1,
            -1,
            -1,
            0,
            false));

        for (int i = 0; i < _clusters.Length; i++)
        {
            _clusters[i] = UniverseCosmology.Cluster(worldSeed, i);
        }

        for (int i = 0; i < _groups.Length; i++)
        {
            _groups[i] = UniverseCosmology.Group(worldSeed, i);
        }
    }

    /// <summary>Мировой сид карты.</summary>
    public ulong WorldSeed { get; }

    /// <summary>Корневой узел (вся вселенная).</summary>
    public UniverseNode Root { get; }

    /// <summary>Дескрипторы скоплений галактик в порядке индексов.</summary>
    public IReadOnlyList<UniverseClusterDescriptor> Clusters => _clusters;

    /// <summary>Дескрипторы местных групп в порядке индексов.</summary>
    public IReadOnlyList<UniverseLocalGroupDescriptor> Groups => _groups;

    /// <summary>Возвращает узел по каноническому идентификатору или <see langword="null"/>, если он неизвестен.</summary>
    /// <param name="id">Канонический идентификатор узла.</param>
    /// <returns>Узел карты или <see langword="null"/> при некорректном/несуществующем идентификаторе.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="id"/> равен <see langword="null"/>.</exception>
    public UniverseNode? GetNode(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        if (_nodes.TryGetValue(id, out UniverseNode? cached))
        {
            return cached;
        }

        if (!UniverseNodeId.TryParse(id, out UniverseNodeAddress? address) || address is null)
        {
            return null;
        }

        return Materialize(address);
    }

    /// <summary>Пытается получить узел по идентификатору без исключений.</summary>
    /// <param name="id">Идентификатор узла (может быть <see langword="null"/>).</param>
    /// <param name="node">Найденный узел или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если узел существует.</returns>
    public bool TryGetNode(string? id, out UniverseNode? node)
    {
        node = string.IsNullOrEmpty(id) ? null : GetNode(id);
        return node is not null;
    }

    /// <summary>Возвращает узел галактики по индексу или <see langword="null"/> вне диапазона.</summary>
    /// <param name="galaxyIndex">Индекс галактики (0–255).</param>
    public UniverseNode? GetGalaxy(int galaxyIndex)
        => galaxyIndex < 0 || galaxyIndex >= UniverseMapConfig.GalaxyCount ? null : GetGalaxyNode(galaxyIndex);

    /// <summary>Возвращает узел звёздной системы или <see langword="null"/>, если индексы вне диапазона.</summary>
    /// <param name="galaxyIndex">Индекс галактики (0–255).</param>
    /// <param name="systemIndex">Индекс системы внутри галактики.</param>
    public UniverseNode? GetSystem(int galaxyIndex, int systemIndex)
    {
        if (galaxyIndex < 0 || galaxyIndex >= UniverseMapConfig.GalaxyCount || systemIndex < 0)
        {
            return null;
        }

        UniverseNode? galaxy = GetGalaxyNode(galaxyIndex);
        if (galaxy is null)
        {
            return null;
        }

        IReadOnlyList<UniverseNode> systems = GetSystemNodes(galaxyIndex, galaxy);
        return systemIndex < systems.Count ? systems[systemIndex] : null;
    }

    /// <summary>Возвращает дочерние узлы в детерминированном порядке.</summary>
    /// <param name="node">Узел карты.</param>
    /// <returns>Дочерние узлы (для звезды — её окрестности, если глубина не превышена).</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="node"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Если узел принадлежит другой карте.</exception>
    public IReadOnlyList<UniverseNode> GetChildren(UniverseNode node)
    {
        UniverseNode canonical = EnsureNode(node);
        if (_childrenCache.TryGetValue(canonical.Id, out IReadOnlyList<UniverseNode>? cached))
        {
            return cached;
        }

        IReadOnlyList<UniverseNode> result = BuildChildren(canonical);
        _childrenCache[canonical.Id] = result;
        return result;
    }

    /// <summary>
    /// Возвращает соседей узла того же уровня: для звезды — каталожные звёзды её галактики
    /// в радиусе <see cref="UniverseMapConfig.NeighborQueryRadiusLy"/>, для галактики — галактики
    /// её группы, для группы — группы её скопления, для скопления — другие скопления.
    /// </summary>
    /// <param name="node">Узел карты.</param>
    /// <returns>Соседние узлы, отсортированные по расстоянию, затем по идентификатору.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="node"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Если узел принадлежит другой карте.</exception>
    public IReadOnlyList<UniverseNode> GetNeighbors(UniverseNode node)
    {
        UniverseNode canonical = EnsureNode(node);
        if (_neighborsCache.TryGetValue(canonical.Id, out IReadOnlyList<UniverseNode>? cached))
        {
            return cached;
        }

        IReadOnlyList<UniverseNode> result = BuildNeighbors(canonical);
        _neighborsCache[canonical.Id] = result;
        return result;
    }

    /// <summary>Возвращает цепочку предков узла от родителя до корня.</summary>
    /// <param name="node">Узел карты.</param>
    /// <returns>Предки в порядке от ближайшего к корню.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="node"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Если узел принадлежит другой карте.</exception>
    public IReadOnlyList<UniverseNode> GetAncestors(UniverseNode node)
    {
        UniverseNode canonical = EnsureNode(node);
        var result = new List<UniverseNode>();
        string? parentId = canonical.ParentId;
        while (parentId is not null)
        {
            UniverseNode? parent = GetNode(parentId);
            if (parent is null)
            {
                break;
            }

            result.Add(parent);
            parentId = parent.ParentId;
        }

        return result;
    }

    /// <summary>Определяет масштаб маршрута между двумя узлами.</summary>
    /// <param name="from">Начальный узел.</param>
    /// <param name="to">Конечный узел.</param>
    /// <returns>Масштаб маршрута: та же система, галактика, группа, скопление или вся вселенная.</returns>
    /// <exception cref="ArgumentNullException">Если любой из узлов равен <see langword="null"/>.</exception>
    public UniverseRouteScope GetScope(UniverseNode from, UniverseNode to)
    {
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(to);

        if (string.Equals(from.Id, to.Id, StringComparison.Ordinal))
        {
            return UniverseRouteScope.SameSystem;
        }

        if (from.ClusterIndex == to.ClusterIndex && from.GroupIndex == to.GroupIndex
            && from.GalaxyIndex == to.GalaxyIndex && from.GalaxyIndex >= 0)
        {
            if (from.SystemIndex == to.SystemIndex && from.SystemIndex >= 0)
            {
                return UniverseRouteScope.SameSystem;
            }

            return UniverseRouteScope.SameGalaxy;
        }

        if (from.ClusterIndex == to.ClusterIndex && from.GroupIndex == to.GroupIndex && from.GroupIndex >= 0)
        {
            return UniverseRouteScope.SameGroup;
        }

        if (from.ClusterIndex == to.ClusterIndex && from.ClusterIndex >= 0)
        {
            return UniverseRouteScope.SameCluster;
        }

        return UniverseRouteScope.SameUniverse;
    }

    /// <summary>
    /// Выбирает видимые узлы карты для окна обзора: узлы не крупнее уровня LOD в пределах
    /// видимого радиуса вокруг фокуса, в пределах бюджета <see cref="UniverseMapView.MaxNodes"/>.
    /// </summary>
    /// <param name="view">Параметры окна (уровень, радиус, бюджет).</param>
    /// <param name="focusId">Идентификатор фокусного узла; <see langword="null"/> — корень (вселенная).</param>
    /// <returns>Видимые узлы, отсортированные по расстоянию от фокуса, затем по идентификатору.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если уровень окна неизвестен.</exception>
    public IReadOnlyList<UniverseNode> CollectVisible(UniverseMapView view, string? focusId = null)
    {
        if (!Enum.IsDefined(typeof(UniverseMapLevel), view.Level))
        {
            throw new ArgumentOutOfRangeException(nameof(view), view.Level, "Неизвестный уровень карты мироздания.");
        }

        UniverseNode? focus = string.IsNullOrEmpty(focusId) ? Root : GetNode(focusId!);
        if (focus is null)
        {
            return Array.Empty<UniverseNode>();
        }

        int budget = view.MaxNodes < 1 ? 1 : view.MaxNodes;
        var result = new List<UniverseNode>();
        var explored = new HashSet<string>(StringComparer.Ordinal);
        var queued = new HashSet<string>(StringComparer.Ordinal);
        var frontier = new List<UniverseNode> { focus };
        queued.Add(focus.Id);
        int expansions = 0;
        int maxExpansions = (budget * 2) + 16;

        while (frontier.Count > 0 && expansions < maxExpansions)
        {
            int bestIndex = 0;
            double bestDistance = focus.DistanceTo(frontier[0]);
            for (int i = 1; i < frontier.Count; i++)
            {
                double distance = focus.DistanceTo(frontier[i]);
                if (distance < bestDistance - 1e-12
                    || (Math.Abs(distance - bestDistance) <= 1e-12
                        && string.CompareOrdinal(frontier[i].Id, frontier[bestIndex].Id) < 0))
                {
                    bestIndex = i;
                    bestDistance = distance;
                }
            }

            UniverseNode current = frontier[bestIndex];
            frontier.RemoveAt(bestIndex);
            if (!explored.Add(current.Id))
            {
                continue;
            }

            expansions++;
            if (IsVisible(current, focus, view) && result.Count < budget)
            {
                result.Add(current);
            }

            if (current.ParentId is not null)
            {
                UniverseNode? parent = GetNode(current.ParentId);
                if (parent is not null && queued.Add(parent.Id))
                {
                    frontier.Add(parent);
                }
            }

            IReadOnlyList<UniverseNode> children = GetChildren(current);
            for (int i = 0; i < children.Count; i++)
            {
                if (queued.Add(children[i].Id))
                {
                    frontier.Add(children[i]);
                }
            }
        }

        result.Sort((a, b) =>
        {
            int byDistance = focus.DistanceTo(a).CompareTo(focus.DistanceTo(b));
            return byDistance != 0 ? byDistance : string.CompareOrdinal(a.Id, b.Id);
        });
        return result;
    }

    /// <summary>
    /// Кластеризует звёзды галактики по пространственным секторам (для будущей карты и стриминга).
    /// </summary>
    /// <param name="galaxy">Узел галактики.</param>
    /// <param name="cellSizeLy">Размер ячейки сетки, св. лет; по умолчанию <see cref="UniverseMapConfig.SectorSizeLy"/>.</param>
    /// <returns>Кластеры, отсортированные по координатам сектора (X, Y, Z).</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="galaxy"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Если узел не является галактикой этой карты.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если размер ячейки не положителен.</exception>
    public IReadOnlyList<UniverseSectorCluster> GetSectors(
        UniverseNode galaxy,
        double cellSizeLy = UniverseMapConfig.SectorSizeLy)
    {
        UniverseNode canonical = EnsureNode(galaxy);
        if (canonical.Kind != UniverseNodeKind.Galaxy)
        {
            throw new ArgumentException("Кластеризация по секторам поддерживается только для галактик.", nameof(galaxy));
        }

        if (!(cellSizeLy > 0.0) || double.IsInfinity(cellSizeLy))
        {
            throw new ArgumentOutOfRangeException(nameof(cellSizeLy), cellSizeLy, "Размер ячейки должен быть положительным.");
        }

        IReadOnlyList<UniverseNode> systems = GetChildren(canonical);
        var buckets = new Dictionary<UniverseSector, List<UniverseNode>>();
        for (int i = 0; i < systems.Count; i++)
        {
            UniverseNode system = systems[i];
            UniverseSector sector = UniverseSector.FromPosition(system.PositionLy, cellSizeLy);
            if (!buckets.TryGetValue(sector, out List<UniverseNode>? list))
            {
                list = new List<UniverseNode>();
                buckets[sector] = list;
            }

            list.Add(system);
        }

        var result = new List<UniverseSectorCluster>(buckets.Count);
        foreach (KeyValuePair<UniverseSector, List<UniverseNode>> pair in buckets)
        {
            UniverseSector sector = pair.Key;
            List<UniverseNode> list = pair.Value;
            double sumX = 0.0;
            double sumY = 0.0;
            double sumZ = 0.0;
            for (int i = 0; i < list.Count; i++)
            {
                sumX += list[i].PositionLy.X;
                sumY += list[i].PositionLy.Y;
                sumZ += list[i].PositionLy.Z;
            }

            var center = new Vector3D(sumX / list.Count, sumY / list.Count, sumZ / list.Count);
            double radius = 0.0;
            for (int i = 0; i < list.Count; i++)
            {
                double distance = list[i].DistanceTo(center);
                if (distance > radius)
                {
                    radius = distance;
                }
            }

            var ids = new string[list.Count];
            for (int i = 0; i < list.Count; i++)
            {
                ids[i] = list[i].Id;
            }

            Array.Sort(ids, StringComparer.Ordinal);
            result.Add(new UniverseSectorCluster(sector, list.Count, center, radius, ids));
        }

        result.Sort((a, b) =>
        {
            int byX = a.Sector.X.CompareTo(b.Sector.X);
            if (byX != 0)
            {
                return byX;
            }

            int byY = a.Sector.Y.CompareTo(b.Sector.Y);
            return byY != 0 ? byY : a.Sector.Z.CompareTo(b.Sector.Z);
        });
        return result;
    }

    /// <summary>Возвращает сектор, в котором находится узел.</summary>
    /// <param name="node">Узел карты.</param>
    /// <param name="cellSizeLy">Размер ячейки сетки, св. лет.</param>
    /// <returns>Сектор узла.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="node"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если размер ячейки не положителен.</exception>
    public UniverseSector GetSector(UniverseNode node, double cellSizeLy = UniverseMapConfig.SectorSizeLy)
    {
        ArgumentNullException.ThrowIfNull(node);
        return UniverseSector.FromPosition(node.PositionLy, cellSizeLy);
    }

    /// <summary>
    /// Возвращает ближайшие узлы-цели для запроса «куда можно, а куда пока нет»:
    /// соседей, родителя, окрестные звёзды и ближайшие системы/галактики в пределах масштаба узла.
    /// </summary>
    /// <param name="node">Исходный узел.</param>
    /// <param name="maxCount">Максимальное число целей (не меньше 1).</param>
    /// <returns>Узлы-цели, отсортированные по расстоянию, затем по идентификатору.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="node"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Если узел принадлежит другой карте.</exception>
    public IReadOnlyList<UniverseNode> GetTravelTargets(UniverseNode node, int maxCount = 16)
    {
        UniverseNode canonical = EnsureNode(node);
        int limit = maxCount < 1 ? 1 : maxCount;
        var candidates = new List<UniverseNode>();
        var seen = new HashSet<string>(StringComparer.Ordinal) { canonical.Id };

        void AddCandidate(UniverseNode? candidate)
        {
            if (candidate is not null && seen.Add(candidate.Id))
            {
                candidates.Add(candidate);
            }
        }

        switch (canonical.Kind)
        {
            case UniverseNodeKind.Star:
                IReadOnlyList<UniverseNode> starNeighbors = GetNeighbors(canonical);
                for (int i = 0; i < starNeighbors.Count; i++)
                {
                    AddCandidate(starNeighbors[i]);
                }

                AddCandidate(canonical.ParentId is null ? null : GetNode(canonical.ParentId));
                IReadOnlyList<UniverseNode> starChildren = GetChildren(canonical);
                for (int i = 0; i < starChildren.Count; i++)
                {
                    AddCandidate(starChildren[i]);
                    IReadOnlyList<UniverseNode> bubbleStars = GetChildren(starChildren[i]);
                    for (int j = 0; j < bubbleStars.Count; j++)
                    {
                        AddCandidate(bubbleStars[j]);
                    }
                }

                break;

            case UniverseNodeKind.LocalStars:
                AddCandidate(canonical.ParentId is null ? null : GetNode(canonical.ParentId));
                IReadOnlyList<UniverseNode> localStars = GetChildren(canonical);
                for (int i = 0; i < localStars.Count; i++)
                {
                    AddCandidate(localStars[i]);
                }

                break;

            case UniverseNodeKind.Galaxy:
                AddCandidate(canonical.ParentId is null ? null : GetNode(canonical.ParentId));
                IReadOnlyList<UniverseNode> siblingGalaxies = GetNeighbors(canonical);
                for (int i = 0; i < siblingGalaxies.Count; i++)
                {
                    AddCandidate(siblingGalaxies[i]);
                }

                IReadOnlyList<UniverseNode> galaxySystems = GetChildren(canonical);
                UniverseNode? nearestFirst = null;
                UniverseNode? nearestSecond = null;
                for (int i = 0; i < galaxySystems.Count; i++)
                {
                    UniverseNode system = galaxySystems[i];
                    if (nearestFirst is null || canonical.DistanceTo(system) < canonical.DistanceTo(nearestFirst))
                    {
                        nearestSecond = nearestFirst;
                        nearestFirst = system;
                    }
                    else if (nearestSecond is null || canonical.DistanceTo(system) < canonical.DistanceTo(nearestSecond))
                    {
                        nearestSecond = system;
                    }
                }

                AddCandidate(nearestFirst);
                AddCandidate(nearestSecond);
                break;

            case UniverseNodeKind.LocalGroup:
                AddCandidate(canonical.ParentId is null ? null : GetNode(canonical.ParentId));
                IReadOnlyList<UniverseNode> groupGalaxies = GetChildren(canonical);
                for (int i = 0; i < groupGalaxies.Count; i++)
                {
                    AddCandidate(groupGalaxies[i]);
                }

                IReadOnlyList<UniverseNode> siblingGroups = GetNeighbors(canonical);
                for (int i = 0; i < siblingGroups.Count; i++)
                {
                    AddCandidate(siblingGroups[i]);
                }

                break;

            default:
                AddCandidate(canonical.ParentId is null ? null : GetNode(canonical.ParentId));
                IReadOnlyList<UniverseNode> mainChildren = GetChildren(canonical);
                for (int i = 0; i < mainChildren.Count; i++)
                {
                    AddCandidate(mainChildren[i]);
                }

                IReadOnlyList<UniverseNode> mainNeighbors = GetNeighbors(canonical);
                for (int i = 0; i < mainNeighbors.Count; i++)
                {
                    AddCandidate(mainNeighbors[i]);
                }

                break;
        }

        candidates.Sort((a, b) =>
        {
            int byDistance = canonical.DistanceTo(a).CompareTo(canonical.DistanceTo(b));
            return byDistance != 0 ? byDistance : string.CompareOrdinal(a.Id, b.Id);
        });
        if (candidates.Count > limit)
        {
            candidates.RemoveRange(limit, candidates.Count - limit);
        }

        return candidates;
    }

    internal IReadOnlyList<UniverseNode> GetGalaxySystems(UniverseNode galaxy)
    {
        UniverseNode canonical = EnsureNode(galaxy);
        if (canonical.Kind != UniverseNodeKind.Galaxy || canonical.GalaxyIndex < 0)
        {
            return Array.Empty<UniverseNode>();
        }

        return GetSystemNodes(canonical.GalaxyIndex, canonical);
    }

    private static bool IsVisible(UniverseNode node, UniverseNode focus, UniverseMapView view)
    {
        if (node.Level < view.Level)
        {
            return false;
        }

        // Узлы окрестностей — служебные контейнеры; карта показывает сами звёзды.
        if (node.Kind == UniverseNodeKind.LocalStars)
        {
            return false;
        }

        return focus.DistanceTo(node) <= view.VisibleRadiusLy;
    }

    private UniverseNode EnsureNode(UniverseNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        UniverseNode? canonical = GetNode(node.Id);
        if (canonical is null || !canonical.Equals(node))
        {
            throw new ArgumentException("Узел не принадлежит этой карте мироздания.", nameof(node));
        }

        return canonical;
    }

    private UniverseNode Register(UniverseNode node)
    {
        if (_nodes.TryGetValue(node.Id, out UniverseNode? existing))
        {
            return existing;
        }

        _nodes[node.Id] = node;
        return node;
    }

    private UniverseNode? Materialize(UniverseNodeAddress address)
    {
        if (address.IsRoot)
        {
            return Root;
        }

        if (address.ClusterIndex < 0 || address.ClusterIndex >= UniverseMapConfig.ClusterCount)
        {
            return null;
        }

        UniverseNode cluster = GetClusterNode(address.ClusterIndex);
        if (address.GroupIndex < 0)
        {
            return cluster;
        }

        if (address.GroupIndex >= UniverseMapConfig.GroupCount
            || (address.GroupIndex / UniverseMapConfig.GroupsPerCluster) != address.ClusterIndex)
        {
            return null;
        }

        UniverseNode group = GetGroupNode(address.GroupIndex);
        if (address.GalaxyIndex < 0)
        {
            return group;
        }

        if (address.GalaxyIndex >= UniverseMapConfig.GalaxyCount
            || UniverseCosmology.GroupIndexForGalaxy(address.GalaxyIndex) != address.GroupIndex)
        {
            return null;
        }

        UniverseNode galaxy = GetGalaxyNode(address.GalaxyIndex);
        if (address.SystemIndex < 0)
        {
            return galaxy;
        }

        UniverseNode? node = GetSystem(address.GalaxyIndex, address.SystemIndex);
        if (node is null)
        {
            return null;
        }

        for (int i = 0; i < address.NeighborPath.Count; i++)
        {
            if (node.NeighborDepth >= UniverseMapConfig.MaxNeighborhoodDepth)
            {
                return null;
            }

            node = GetLocalStarsNode(node);
            node = GetNeighborNode(node, address.NeighborPath[i]);
            if (node is null)
            {
                return null;
            }
        }

        if (address.EndsWithLocalStars)
        {
            if (node.NeighborDepth >= UniverseMapConfig.MaxNeighborhoodDepth)
            {
                return null;
            }

            node = GetLocalStarsNode(node);
        }

        return node;
    }

    private UniverseNode GetClusterNode(int clusterIndex)
    {
        UniverseClusterDescriptor descriptor = _clusters[clusterIndex];
        return Register(new UniverseNode(
            UniverseNodeId.Cluster(clusterIndex),
            Root.Id,
            UniverseMapLevel.Clusters,
            UniverseNodeKind.Cluster,
            descriptor.Name,
            descriptor.PositionLy,
            descriptor.RadiusLy,
            descriptor.Seed,
            null,
            clusterIndex,
            -1,
            -1,
            -1,
            -1,
            0,
            false));
    }

    private UniverseNode GetGroupNode(int groupIndex)
    {
        UniverseLocalGroupDescriptor descriptor = _groups[groupIndex];
        return Register(new UniverseNode(
            UniverseNodeId.Group(descriptor.ClusterIndex, groupIndex),
            UniverseNodeId.Cluster(descriptor.ClusterIndex),
            UniverseMapLevel.LocalGroup,
            UniverseNodeKind.LocalGroup,
            descriptor.Name,
            descriptor.PositionLy,
            descriptor.RadiusLy,
            descriptor.Seed,
            null,
            descriptor.ClusterIndex,
            groupIndex,
            -1,
            -1,
            -1,
            0,
            false));
    }

    private UniverseGalaxyAnchorDescriptor GetAnchor(int galaxyIndex)
    {
        if (_anchorCache.TryGetValue(galaxyIndex, out UniverseGalaxyAnchorDescriptor? cached))
        {
            return cached;
        }

        UniverseGalaxyAnchorDescriptor anchor = UniverseCosmology.Galaxy(WorldSeed, galaxyIndex);
        _anchorCache[galaxyIndex] = anchor;
        return anchor;
    }

    private GalaxyData GetGalaxyData(int galaxyIndex)
    {
        if (_galaxyDataCache.TryGetValue(galaxyIndex, out GalaxyData? cached))
        {
            return cached;
        }

        GalaxyData data = GalaxyGenerator.GenerateGalaxy(WorldSeed, galaxyIndex);
        _galaxyDataCache[galaxyIndex] = data;
        return data;
    }

    private UniverseNode GetGalaxyNode(int galaxyIndex)
    {
        UniverseGalaxyAnchorDescriptor anchor = GetAnchor(galaxyIndex);
        GalaxyData data = GetGalaxyData(galaxyIndex);
        return Register(new UniverseNode(
            UniverseNodeId.Galaxy(anchor.ClusterIndex, anchor.GroupIndex, galaxyIndex),
            UniverseNodeId.Group(anchor.ClusterIndex, anchor.GroupIndex),
            UniverseMapLevel.Galaxy,
            UniverseNodeKind.Galaxy,
            data.Name,
            anchor.PositionLy,
            UniverseMapConfig.GalaxyRadiusLy,
            data.Seed,
            null,
            anchor.ClusterIndex,
            anchor.GroupIndex,
            galaxyIndex,
            -1,
            -1,
            0,
            false));
    }

    private IReadOnlyList<UniverseNode> GetSystemNodes(int galaxyIndex, UniverseNode galaxy)
    {
        if (_systemsCache.TryGetValue(galaxyIndex, out IReadOnlyList<UniverseNode>? cached))
        {
            return cached;
        }

        GalaxyData data = GetGalaxyData(galaxyIndex);
        var list = new List<UniverseNode>(data.StarCount);
        for (int i = 0; i < data.StarCount; i++)
        {
            StarSystemData system = StarSystemGenerator.GenerateSystem(data, i);
            var position = new Vector3D(
                Math.Round(galaxy.PositionLy.X + (system.X * UniverseMapConfig.GalacticUnitLy), 3),
                Math.Round(galaxy.PositionLy.Y + (system.Y * UniverseMapConfig.GalacticUnitLy), 3),
                Math.Round(galaxy.PositionLy.Z + (system.Z * UniverseMapConfig.GalacticUnitLy), 3));
            UniverseNode node = Register(new UniverseNode(
                UniverseNodeId.System(galaxy.ClusterIndex, galaxy.GroupIndex, galaxyIndex, i),
                galaxy.Id,
                UniverseMapLevel.System,
                UniverseNodeKind.Star,
                system.Name,
                position,
                UniverseMapConfig.SystemRadiusLy,
                system.Seed,
                system.Star,
                galaxy.ClusterIndex,
                galaxy.GroupIndex,
                galaxyIndex,
                i,
                -1,
                0,
                false));
            list.Add(node);
        }

        _systemsCache[galaxyIndex] = list;
        return list;
    }

    private UniverseNode GetLocalStarsNode(UniverseNode host)
    {
        ulong seed = LocalStarGenerator.BubbleSeed(host.Seed);
        return Register(new UniverseNode(
            UniverseNodeId.LocalStars(host.Id),
            host.Id,
            UniverseMapLevel.LocalStars,
            UniverseNodeKind.LocalStars,
            "Окрестности " + host.Name,
            host.PositionLy,
            UniverseMapConfig.LocalStarsRadiusLy,
            seed,
            null,
            host.ClusterIndex,
            host.GroupIndex,
            host.GalaxyIndex,
            host.SystemIndex,
            host.NeighborIndex,
            host.NeighborDepth,
            host.IsDerived));
    }

    private UniverseNode? GetNeighborNode(UniverseNode localStars, int neighborIndex)
    {
        if (localStars.Kind != UniverseNodeKind.LocalStars || neighborIndex < 0
            || neighborIndex >= UniverseMapConfig.LocalStarCount)
        {
            return null;
        }

        LocalStar star = LocalStarGenerator.Generate(localStars.Seed, neighborIndex, localStars.PositionLy);
        return Register(new UniverseNode(
            UniverseNodeId.Neighbor(localStars.Id, neighborIndex),
            localStars.Id,
            UniverseMapLevel.System,
            UniverseNodeKind.Star,
            star.Name,
            star.PositionLy,
            UniverseMapConfig.SystemRadiusLy,
            star.Seed,
            star.Star,
            localStars.ClusterIndex,
            localStars.GroupIndex,
            localStars.GalaxyIndex,
            localStars.SystemIndex,
            neighborIndex,
            localStars.NeighborDepth + 1,
            true));
    }

    private IReadOnlyList<UniverseNode> BuildChildren(UniverseNode node)
    {
        switch (node.Kind)
        {
            case UniverseNodeKind.Universe:
            {
                var list = new List<UniverseNode>(UniverseMapConfig.ClusterCount);
                for (int i = 0; i < UniverseMapConfig.ClusterCount; i++)
                {
                    list.Add(GetClusterNode(i));
                }

                return list;
            }

            case UniverseNodeKind.Cluster:
            {
                var list = new List<UniverseNode>(UniverseMapConfig.GroupsPerCluster);
                int start = node.ClusterIndex * UniverseMapConfig.GroupsPerCluster;
                for (int i = 0; i < UniverseMapConfig.GroupsPerCluster; i++)
                {
                    list.Add(GetGroupNode(start + i));
                }

                return list;
            }

            case UniverseNodeKind.LocalGroup:
            {
                int[] galaxyIndices = UniverseCosmology.GalaxiesInGroup(node.GroupIndex);
                var list = new List<UniverseNode>(galaxyIndices.Length);
                for (int i = 0; i < galaxyIndices.Length; i++)
                {
                    list.Add(GetGalaxyNode(galaxyIndices[i]));
                }

                return list;
            }

            case UniverseNodeKind.Galaxy:
                return GetSystemNodes(node.GalaxyIndex, node);

            case UniverseNodeKind.Star:
            {
                if (node.NeighborDepth >= UniverseMapConfig.MaxNeighborhoodDepth)
                {
                    return Array.Empty<UniverseNode>();
                }

                return new[] { GetLocalStarsNode(node) };
            }

            case UniverseNodeKind.LocalStars:
            {
                var list = new List<UniverseNode>(UniverseMapConfig.LocalStarCount);
                for (int i = 0; i < UniverseMapConfig.LocalStarCount; i++)
                {
                    UniverseNode? neighbor = GetNeighborNode(node, i);
                    if (neighbor is not null)
                    {
                        list.Add(neighbor);
                    }
                }

                return list;
            }

            default:
                return Array.Empty<UniverseNode>();
        }
    }

    private IReadOnlyList<UniverseNode> BuildNeighbors(UniverseNode node)
    {
        switch (node.Kind)
        {
            case UniverseNodeKind.Star:
            {
                var pairs = new List<(UniverseNode Node, double Distance)>();
                if (node.GalaxyIndex < 0)
                {
                    return Array.Empty<UniverseNode>();
                }

                IReadOnlyList<UniverseNode> systems = GetSystemNodes(node.GalaxyIndex, GetGalaxyNode(node.GalaxyIndex));
                for (int i = 0; i < systems.Count; i++)
                {
                    UniverseNode other = systems[i];
                    if (string.Equals(other.Id, node.Id, StringComparison.Ordinal))
                    {
                        continue;
                    }

                    double distance = node.DistanceTo(other);
                    if (distance <= UniverseMapConfig.NeighborQueryRadiusLy)
                    {
                        pairs.Add((other, distance));
                    }
                }

                pairs.Sort((a, b) =>
                {
                    int byDistance = a.Distance.CompareTo(b.Distance);
                    return byDistance != 0 ? byDistance : string.CompareOrdinal(a.Node.Id, b.Node.Id);
                });
                var starResult = new UniverseNode[pairs.Count];
                for (int i = 0; i < pairs.Count; i++)
                {
                    starResult[i] = pairs[i].Node;
                }

                return starResult;
            }

            case UniverseNodeKind.Galaxy:
            {
                int[] galaxyIndices = UniverseCosmology.GalaxiesInGroup(node.GroupIndex);
                var list = new List<UniverseNode>(galaxyIndices.Length);
                for (int i = 0; i < galaxyIndices.Length; i++)
                {
                    if (galaxyIndices[i] != node.GalaxyIndex)
                    {
                        list.Add(GetGalaxyNode(galaxyIndices[i]));
                    }
                }

                SortByDistance(node, list);
                return list;
            }

            case UniverseNodeKind.LocalGroup:
            {
                var list = new List<UniverseNode>(UniverseMapConfig.GroupsPerCluster - 1);
                int start = node.ClusterIndex * UniverseMapConfig.GroupsPerCluster;
                for (int i = 0; i < UniverseMapConfig.GroupsPerCluster; i++)
                {
                    int groupIndex = start + i;
                    if (groupIndex != node.GroupIndex)
                    {
                        list.Add(GetGroupNode(groupIndex));
                    }
                }

                SortByDistance(node, list);
                return list;
            }

            case UniverseNodeKind.Cluster:
            {
                var list = new List<UniverseNode>(UniverseMapConfig.ClusterCount - 1);
                for (int i = 0; i < UniverseMapConfig.ClusterCount; i++)
                {
                    if (i != node.ClusterIndex)
                    {
                        list.Add(GetClusterNode(i));
                    }
                }

                SortByDistance(node, list);
                return list;
            }

            case UniverseNodeKind.Universe:
                return GetChildren(node);

            default:
                return Array.Empty<UniverseNode>();
        }
    }

    private static void SortByDistance(UniverseNode origin, List<UniverseNode> nodes)
    {
        nodes.Sort((a, b) =>
        {
            int byDistance = origin.DistanceTo(a).CompareTo(origin.DistanceTo(b));
            return byDistance != 0 ? byDistance : string.CompareOrdinal(a.Id, b.Id);
        });
    }
}
