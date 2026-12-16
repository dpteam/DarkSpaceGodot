using System;
using System.Collections.Generic;

namespace DarkSpace.Core.UniverseMap;

/// <summary>Параметры поиска маршрута (бюджеты, защищающие от взрыва перебора).</summary>
public sealed class UniverseRoutePlannerOptions
{
    /// <summary>Максимальное число раскрытых узлов графа при поиске пути.</summary>
    public int MaxExpandedNodes { get; init; } = 2048;

    /// <summary>Максимальное число прыжков на одном участке маршрута.</summary>
    public int MaxJumpsPerLeg { get; init; } = 64;

    /// <summary>Параметры по умолчанию.</summary>
    public static UniverseRoutePlannerOptions Default { get; } = new();

    /// <summary>Возвращает нормализованную копию (бюджеты не меньше 1).</summary>
    public UniverseRoutePlannerOptions Normalized() => new()
    {
        MaxExpandedNodes = MaxExpandedNodes < 1 ? 1 : MaxExpandedNodes,
        MaxJumpsPerLeg = MaxJumpsPerLeg < 1 ? 1 : MaxJumpsPerLeg,
    };
}

/// <summary>Статус достижимости узла-цели из исходного узла при заданных характеристиках корабля.</summary>
/// <param name="NodeId">Идентификатор узла-цели.</param>
/// <param name="Name">Имя узла-цели.</param>
/// <param name="Level">Уровень масштаба узла-цели.</param>
/// <param name="DistanceLy">Расстояние от исходного узла, св. лет.</param>
/// <param name="IsReachable">Достижим ли узел.</param>
/// <param name="DenialReason">Причина отказа (<see cref="RouteDenialReason.None"/> при достижимости).</param>
/// <param name="EtaSeconds">Время маршрута, игровые секунды (0 при отказе).</param>
/// <param name="FuelCost">Расход топлива (0 при отказе).</param>
/// <param name="Message">Объяснение на русском языке.</param>
public sealed record UniverseDestinationStatus(
    string NodeId,
    string Name,
    UniverseMapLevel Level,
    double DistanceLy,
    bool IsReachable,
    RouteDenialReason DenialReason,
    double EtaSeconds,
    double FuelCost,
    string Message);

/// <summary>
/// Планировщик маршрутов по карте мироздания: поиск пути, стоимость, ETA, риски и гейты.
/// </summary>
/// <remarks>
/// <para>
/// Поиск — детерминированный алгоритм Дейкстры по графу карты (родитель, дети, соседи узла);
/// веса рёбер — евклидовы расстояния в световых годах. Ничья разрешается по ordinal-идентификатору
/// узла, поэтому результат не зависит от порядка обхода и культуры.
/// </para>
/// <para>
/// Гейты проверяются в фиксированном порядке: неизвестный узел → совпадение узлов → технология
/// (масштаб маршрута) → отсутствие пути → дальность (прыжков на участке больше лимита) → топливо
/// (с резервом) → время → риск. При отказе возвращается <see cref="UniverseRoutePlan"/> с причиной
/// и русским сообщением, без исключений.
/// </para>
/// </remarks>
public static class UniverseRoutePlanner
{
    private const double DistanceEpsilon = 1e-9;

    /// <summary>Строит план маршрута между двумя узлами карты.</summary>
    /// <param name="map">Карта мироздания.</param>
    /// <param name="fromId">Идентификатор начального узла.</param>
    /// <param name="toId">Идентификатор конечного узла.</param>
    /// <param name="capability">Характеристики корабля (нормализуются внутри).</param>
    /// <param name="options">Бюджеты поиска; <see langword="null"/> — значения по умолчанию.</param>
    /// <returns>План маршрута: готовый маршрут или отказ с причиной.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="map"/>, <paramref name="fromId"/>, <paramref name="toId"/> или <paramref name="capability"/> равны <see langword="null"/>.</exception>
    public static UniverseRoutePlan Plan(
        UniverseMap map,
        string fromId,
        string toId,
        TravelCapability capability,
        UniverseRoutePlannerOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(fromId);
        ArgumentNullException.ThrowIfNull(toId);
        ArgumentNullException.ThrowIfNull(capability);

        TravelCapability cap = capability.Normalized();
        UniverseRoutePlannerOptions limits = (options ?? UniverseRoutePlannerOptions.Default).Normalized();

        if (string.Equals(fromId, toId, StringComparison.Ordinal))
        {
            UniverseNode? same = map.GetNode(fromId);
            if (same is null)
            {
                return Deny(fromId, toId, RouteDenialReason.UnknownNode, "Начальный узел не найден на карте мироздания.", cap);
            }

            return Deny(fromId, toId, RouteDenialReason.SameNode, UniverseRouteRules.DescribeDenial(RouteDenialReason.SameNode), cap);
        }

        UniverseNode? from = map.GetNode(fromId);
        if (from is null)
        {
            return Deny(fromId, toId, RouteDenialReason.UnknownNode, "Начальный узел не найден на карте мироздания.", cap);
        }

        UniverseNode? to = map.GetNode(toId);
        if (to is null)
        {
            return Deny(fromId, toId, RouteDenialReason.UnknownNode, "Конечный узел не найден на карте мироздания.", cap);
        }

        UniverseRouteScope scope = map.GetScope(from, to);
        JumpTech requiredTech = UniverseRouteRules.RequiredTechFor(scope);
        if (!cap.HasTech(requiredTech))
        {
            string text = UniverseRouteRules.DescribeDenial(RouteDenialReason.TechLocked)
                + " Требуется технология " + UniverseRouteRules.DescribeTech(requiredTech) + ".";
            return Deny(fromId, toId, RouteDenialReason.TechLocked, text, cap);
        }

        List<UniverseNode>? path = FindPath(map, from, to, limits);
        if (path is null)
        {
            return Deny(fromId, toId, RouteDenialReason.NoPath, UniverseRouteRules.DescribeDenial(RouteDenialReason.NoPath), cap);
        }

        var legs = new List<UniverseRouteLeg>(path.Count - 1);
        double totalDistance = 0.0;
        long totalJumps = 0;
        double totalFuel = 0.0;
        double totalEta = 0.0;
        double totalRisk = 0.0;

        for (int i = 0; i < path.Count - 1; i++)
        {
            UniverseNode a = path[i];
            UniverseNode b = path[i + 1];
            double distance = a.DistanceTo(b);
            int jumps = UniverseTravelMath.JumpsFor(distance, cap.JumpRangeLy);
            if (jumps > limits.MaxJumpsPerLeg)
            {
                string text = UniverseRouteRules.DescribeDenial(RouteDenialReason.RangeExceeded)
                    + " Участок " + a.Name + " → " + b.Name + ": " + jumps.ToString(System.Globalization.CultureInfo.InvariantCulture)
                    + " прыжков при лимите " + limits.MaxJumpsPerLeg.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".";
                return Deny(fromId, toId, RouteDenialReason.RangeExceeded, text, cap);
            }

            double effectiveDistance = UniverseTravelMath.EffectiveDistanceFor(distance, cap);
            double fuel = UniverseTravelMath.FuelFor(distance, cap);
            double eta = UniverseTravelMath.EtaFor(distance, jumps, cap);
            double risk = UniverseTravelMath.RiskFor(jumps, cap.RiskPerJump);

            legs.Add(new UniverseRouteLeg(
                a.Id,
                b.Id,
                ClassifyLeg(a, b),
                distance,
                effectiveDistance,
                jumps,
                fuel,
                eta,
                risk));
            totalDistance += distance;
            totalJumps += jumps;
            totalFuel += fuel;
            totalEta += eta;
            totalRisk = UniverseTravelMath.CombineRisk(totalRisk, risk);
        }

        double usableFuel = cap.FuelCapacity * (1.0 - cap.FuelReserveFraction);
        if (totalFuel > usableFuel + DistanceEpsilon)
        {
            return Deny(fromId, toId, RouteDenialReason.FuelInsufficient, UniverseRouteRules.DescribeDenial(RouteDenialReason.FuelInsufficient), cap);
        }

        if (cap.MaxTravelSeconds is { } maxTravel && totalEta > maxTravel + DistanceEpsilon)
        {
            return Deny(fromId, toId, RouteDenialReason.TimeExceeded, UniverseRouteRules.DescribeDenial(RouteDenialReason.TimeExceeded), cap);
        }

        if (totalRisk > cap.MaxRisk + DistanceEpsilon)
        {
            return Deny(fromId, toId, RouteDenialReason.RiskTooHigh, UniverseRouteRules.DescribeDenial(RouteDenialReason.RiskTooHigh), cap);
        }

        int jumpsTotal = totalJumps > int.MaxValue ? int.MaxValue : (int)totalJumps;
        var route = new UniverseRoute(
            from.Id,
            to.Id,
            scope,
            requiredTech,
            legs,
            totalDistance,
            jumpsTotal,
            totalFuel,
            totalEta,
            totalRisk);
        return new UniverseRoutePlan(from.Id, to.Id, true, RouteDenialReason.None, UniverseRouteRules.DescribeDenial(RouteDenialReason.None), route, cap);
    }

    /// <summary>
    /// Строит сводку «куда можно, а куда пока нет» из узла по ближайшим целям карты.
    /// </summary>
    /// <param name="map">Карта мироздания.</param>
    /// <param name="fromId">Идентификатор исходного узла.</param>
    /// <param name="capability">Характеристики корабля.</param>
    /// <param name="maxDestinations">Максимальное число целей (не меньше 1).</param>
    /// <param name="options">Бюджеты поиска; <see langword="null"/> — значения по умолчанию.</param>
    /// <returns>Статусы целей; пустой список, если исходный узел не найден.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="map"/>, <paramref name="fromId"/> или <paramref name="capability"/> равны <see langword="null"/>.</exception>
    public static IReadOnlyList<UniverseDestinationStatus> Reachable(
        UniverseMap map,
        string fromId,
        TravelCapability capability,
        int maxDestinations = 16,
        UniverseRoutePlannerOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(fromId);
        ArgumentNullException.ThrowIfNull(capability);

        UniverseNode? from = map.GetNode(fromId);
        if (from is null)
        {
            return Array.Empty<UniverseDestinationStatus>();
        }

        int limit = maxDestinations < 1 ? 1 : maxDestinations;
        IReadOnlyList<UniverseNode> targets = map.GetTravelTargets(from, limit);
        var result = new List<UniverseDestinationStatus>(targets.Count);
        for (int i = 0; i < targets.Count; i++)
        {
            UniverseNode target = targets[i];
            UniverseRoutePlan plan = Plan(map, from.Id, target.Id, capability, options);
            double eta = plan.Route?.EtaSeconds ?? 0.0;
            double fuel = plan.Route?.FuelCost ?? 0.0;
            result.Add(new UniverseDestinationStatus(
                target.Id,
                target.Name,
                target.Level,
                from.DistanceTo(target),
                plan.IsFeasible,
                plan.DenialReason,
                eta,
                fuel,
                plan.Message));
        }

        return result;
    }

    private static UniverseRoutePlan Deny(string fromId, string toId, RouteDenialReason reason, string message, TravelCapability capability)
        => new(fromId, toId, false, reason, message, null, capability);

    private static UniverseRouteLegKind ClassifyLeg(UniverseNode from, UniverseNode to)
    {
        if (from.Kind == UniverseNodeKind.LocalStars || to.Kind == UniverseNodeKind.LocalStars || from.IsDerived || to.IsDerived)
        {
            return UniverseRouteLegKind.LocalStar;
        }

        return from.Kind == UniverseNodeKind.Star && to.Kind == UniverseNodeKind.Star
            ? UniverseRouteLegKind.Interstellar
            : UniverseRouteLegKind.Hierarchy;
    }

    private static List<UniverseNode>? FindPath(
        UniverseMap map,
        UniverseNode from,
        UniverseNode to,
        UniverseRoutePlannerOptions limits)
    {
        // В граф маршрута включаются только иерархические цепочки концов и их «малые» ветви:
        // раскрывать все 400 систем каждой галактики нельзя (взрыв перебора), поэтому дети
        // галактик/звёзд/окрестностей добавляются только те, что лежат на цепочках from/to.
        var chainNodes = new HashSet<string>(StringComparer.Ordinal) { from.Id, to.Id };
        var endpointChildren = new Dictionary<string, List<UniverseNode>>(StringComparer.Ordinal);
        AddEndpointChain(map, from, chainNodes, endpointChildren);
        AddEndpointChain(map, to, chainNodes, endpointChildren);

        var distances = new Dictionary<string, double>(StringComparer.Ordinal) { [from.Id] = 0.0 };
        var previous = new Dictionary<string, string>(StringComparer.Ordinal);
        var queue = new PriorityQueue<string, (double Distance, string Id)>(PriorityComparer.Instance);
        queue.Enqueue(from.Id, (0.0, from.Id));
        int expanded = 0;
        bool found = false;

        while (queue.TryDequeue(out string? currentId, out (double Distance, string Id) priority))
        {
            if (!distances.TryGetValue(currentId, out double known) || priority.Distance > known + DistanceEpsilon)
            {
                continue;
            }

            if (string.Equals(currentId, to.Id, StringComparison.Ordinal))
            {
                found = true;
                break;
            }

            if (expanded >= limits.MaxExpandedNodes)
            {
                break;
            }

            expanded++;
            UniverseNode? current = map.GetNode(currentId);
            if (current is null)
            {
                continue;
            }

            List<(UniverseNode Node, double Distance)> edges = BuildEdges(map, current, chainNodes, endpointChildren);
            for (int i = 0; i < edges.Count; i++)
            {
                UniverseNode next = edges[i].Node;
                double candidate = known + edges[i].Distance;
                if (!distances.TryGetValue(next.Id, out double existing) || candidate < existing - DistanceEpsilon)
                {
                    distances[next.Id] = candidate;
                    previous[next.Id] = currentId;
                    queue.Enqueue(next.Id, (candidate, next.Id));
                }
            }
        }

        if (!found)
        {
            return null;
        }

        var path = new List<UniverseNode>();
        string? cursor = to.Id;
        int guard = 0;
        while (cursor is not null && guard <= limits.MaxExpandedNodes + 2)
        {
            UniverseNode? node = map.GetNode(cursor);
            if (node is null)
            {
                return null;
            }

            path.Add(node);
            if (string.Equals(cursor, from.Id, StringComparison.Ordinal))
            {
                break;
            }

            if (!previous.TryGetValue(cursor, out string? parentId))
            {
                return null;
            }

            cursor = parentId;
            guard++;
        }

        path.Reverse();
        return path.Count > 0 && string.Equals(path[0].Id, from.Id, StringComparison.Ordinal) ? path : null;
    }

    private static void AddEndpointChain(
        UniverseMap map,
        UniverseNode endpoint,
        HashSet<string> chainNodes,
        Dictionary<string, List<UniverseNode>> endpointChildren)
    {
        UniverseNode? cursor = endpoint;
        int guard = 0;
        while (cursor is not null && guard < 32)
        {
            chainNodes.Add(cursor.Id);
            if (cursor.ParentId is not null)
            {
                if (!endpointChildren.TryGetValue(cursor.ParentId, out List<UniverseNode>? list))
                {
                    list = new List<UniverseNode>(2);
                    endpointChildren[cursor.ParentId] = list;
                }

                if (!list.Contains(cursor))
                {
                    list.Add(cursor);
                }

                cursor = map.GetNode(cursor.ParentId);
            }
            else
            {
                cursor = null;
            }

            guard++;
        }
    }

    private static List<(UniverseNode Node, double Distance)> BuildEdges(
        UniverseMap map,
        UniverseNode node,
        HashSet<string> chainNodes,
        Dictionary<string, List<UniverseNode>> endpointChildren)
    {
        var edges = new List<(UniverseNode Node, double Distance)>();
        var seen = new HashSet<string>(StringComparer.Ordinal) { node.Id };

        void AddEdge(UniverseNode? candidate)
        {
            if (candidate is null || !seen.Add(candidate.Id))
            {
                return;
            }

            edges.Add((candidate, node.DistanceTo(candidate)));
        }

        if (node.ParentId is not null)
        {
            AddEdge(map.GetNode(node.ParentId));
        }

        bool expandAllChildren = node.Kind == UniverseNodeKind.Universe
            || node.Kind == UniverseNodeKind.Cluster
            || node.Kind == UniverseNodeKind.LocalGroup;
        if (expandAllChildren)
        {
            IReadOnlyList<UniverseNode> children = map.GetChildren(node);
            for (int i = 0; i < children.Count; i++)
            {
                AddEdge(children[i]);
            }
        }
        else if (endpointChildren.TryGetValue(node.Id, out List<UniverseNode>? chainChildren))
        {
            for (int i = 0; i < chainChildren.Count; i++)
            {
                if (chainNodes.Contains(chainChildren[i].Id))
                {
                    AddEdge(chainChildren[i]);
                }
            }
        }

        if (node.Kind == UniverseNodeKind.Star)
        {
            IReadOnlyList<UniverseNode> neighbors = map.GetNeighbors(node);
            for (int i = 0; i < neighbors.Count; i++)
            {
                AddEdge(neighbors[i]);
            }
        }

        return edges;
    }

    private sealed class PriorityComparer : IComparer<(double Distance, string Id)>
    {
        public static PriorityComparer Instance { get; } = new();

        public int Compare((double Distance, string Id) x, (double Distance, string Id) y)
        {
            int byDistance = x.Distance.CompareTo(y.Distance);
            return byDistance != 0 ? byDistance : string.CompareOrdinal(x.Id, y.Id);
        }
    }
}
