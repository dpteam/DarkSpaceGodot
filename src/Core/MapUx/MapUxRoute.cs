using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.UniverseMap;
using UniverseMapModel = DarkSpace.Core.UniverseMap.UniverseMap;

namespace DarkSpace.Core.MapUx;

/// <summary>Один участок цепочки маршрута «текущий узел → точка 1 → точка 2 …».</summary>
/// <param name="Index">Порядковый номер участка (0 — первый).</param>
/// <param name="FromId">Идентификатор начального узла участка.</param>
/// <param name="FromName">Имя начального узла (или id, если узел не найден).</param>
/// <param name="ToId">Идентификатор точки маршрута.</param>
/// <param name="ToName">Имя конечного узла (или id).</param>
/// <param name="IsFeasible">Выполним ли участок.</param>
/// <param name="DenialReason">Причина отказа участка.</param>
/// <param name="Plan">Полный план участка из <see cref="UniverseRoutePlanner"/>.</param>
public sealed record MapUxRouteStep(
    int Index,
    string FromId,
    string FromName,
    string ToId,
    string ToName,
    bool IsFeasible,
    RouteDenialReason DenialReason,
    UniverseRoutePlan Plan);

/// <summary>Итог планирования цепочки маршрута с промежуточными точками.</summary>
/// <param name="WaypointIds">Нормализованные точки маршрута (без подряд идущих дубликатов).</param>
/// <param name="Steps">Участки до первой ошибки или все участки при успехе.</param>
/// <param name="IsFeasible">Выполнима ли вся цепочка.</param>
/// <param name="FailedStepIndex">Индекс провалившегося участка или −1.</param>
/// <param name="DenialReason">Причина отказа (для пустого маршрута — <see cref="RouteDenialReason.None"/>).</param>
/// <param name="DistanceLy">Суммарная дистанция выполнимых участков, св. лет.</param>
/// <param name="EtaSeconds">Суммарное время, игровые секунды.</param>
/// <param name="FuelCost">Суммарный расход топлива, условные единицы.</param>
/// <param name="Risk">Суммарный риск [0; 1) по формуле 1 − Π(1 − risk_i).</param>
/// <param name="JumpCount">Суммарное число прыжков.</param>
/// <param name="Message">Готовая строка-вердикт для интерфейса.</param>
public sealed record MapUxRouteResult(
    IReadOnlyList<string> WaypointIds,
    IReadOnlyList<MapUxRouteStep> Steps,
    bool IsFeasible,
    int FailedStepIndex,
    RouteDenialReason DenialReason,
    double DistanceLy,
    double EtaSeconds,
    double FuelCost,
    double Risk,
    int JumpCount,
    string Message)
{
    /// <summary>Маршрут не задан (нет ни одной точки).</summary>
    public bool IsEmpty => WaypointIds.Count == 0;
}

/// <summary>
/// Планировщик цепочки маршрута с промежуточными точками: каждый участок считается
/// детерминированным <see cref="UniverseRoutePlanner.Plan"/>, итоги суммируются, риск
/// комбинируется как 1 − Π(1 − risk_i). Пустая цепочка и ошибки не бросают исключений.
/// </summary>
public static class MapUxRoutePlanner
{
    /// <summary>Максимальное число промежуточных точек маршрута.</summary>
    public const int MaxWaypoints = 8;

    /// <summary>
    /// Нормализует список точек: отбрасывает пустые/некорректные по синтаксису id, подряд идущие
    /// дубликаты и ограничивает длину. Неизвестные карте узлы сохраняются, чтобы планировщик
    /// вернул понятный отказ <see cref="RouteDenialReason.UnknownNode"/>.
    /// </summary>
    /// <param name="waypoints">Исходные идентификаторы (могут быть <see langword="null"/>).</param>
    /// <returns>Список канонических id (не больше <see cref="MaxWaypoints"/>).</returns>
    public static IReadOnlyList<string> SanitizeWaypoints(IEnumerable<string?>? waypoints)
    {
        if (waypoints is null)
        {
            return Array.Empty<string>();
        }

        var result = new List<string>(MaxWaypoints);
        string? previous = null;
        foreach (string? raw in waypoints)
        {
            string? id = MapUxPreferences.SanitizeNodeId(raw);
            if (id is null)
            {
                continue;
            }

            if (string.Equals(id, previous, StringComparison.Ordinal))
            {
                continue;
            }

            result.Add(id);
            previous = id;
            if (result.Count >= MaxWaypoints)
            {
                break;
            }
        }

        return result;
    }

    /// <summary>
    /// Строит маршрут от текущего узла через промежуточные точки к последней цели.
    /// При отказе возвращает индекс и причину первого проблемного участка и суммы по
    /// уже выполнимым участкам (без исключений).
    /// </summary>
    /// <param name="map">Карта мироздания.</param>
    /// <param name="fromId">Текущий узел корабля.</param>
    /// <param name="waypointIds">Точки маршрута в порядке посещения.</param>
    /// <param name="capability">Характеристики корабля.</param>
    /// <param name="options">Бюджеты планировщика или <see langword="null"/>.</param>
    /// <returns>Результат цепочки маршрутов.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="map"/>, <paramref name="fromId"/> или <paramref name="capability"/> равны <see langword="null"/>.</exception>
    public static MapUxRouteResult Plan(
        UniverseMapModel map,
        string fromId,
        IReadOnlyList<string?>? waypointIds,
        TravelCapability capability,
        UniverseRoutePlannerOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(fromId);
        ArgumentNullException.ThrowIfNull(capability);

        TravelCapability cap = capability.Normalized();
        IReadOnlyList<string> waypoints = SanitizeWaypoints(waypointIds);
        if (waypoints.Count == 0)
        {
            return new MapUxRouteResult(
                Array.Empty<string>(),
                Array.Empty<MapUxRouteStep>(),
                false,
                -1,
                RouteDenialReason.None,
                0.0,
                0.0,
                0.0,
                0.0,
                0,
                "маршрут не задан: выберите цель и нажмите Enter или R");
        }

        var steps = new List<MapUxRouteStep>(waypoints.Count);
        string currentId = fromId;
        double distance = 0.0;
        double eta = 0.0;
        double fuel = 0.0;
        double risk = 0.0;
        int jumps = 0;
        bool feasible = true;
        int failedStep = -1;
        RouteDenialReason denial = RouteDenialReason.None;
        string message = string.Empty;

        for (int i = 0; i < waypoints.Count; i++)
        {
            string targetId = waypoints[i];
            UniverseRoutePlan plan = UniverseRoutePlanner.Plan(map, currentId, targetId, cap, options);
            UniverseNode? fromNode = map.GetNode(currentId);
            UniverseNode? toNode = map.GetNode(targetId);
            string fromName = fromNode?.Name ?? currentId;
            string toName = toNode?.Name ?? targetId;
            bool stepFeasible = plan.IsFeasible && plan.Route is not null;
            var step = new MapUxRouteStep(
                i,
                currentId,
                fromName,
                targetId,
                toName,
                stepFeasible,
                plan.DenialReason,
                plan);
            steps.Add(step);

            if (!stepFeasible)
            {
                feasible = false;
                failedStep = i;
                denial = plan.DenialReason;
                message = "участок " + (i + 1).ToString(CultureInfo.InvariantCulture)
                    + " «" + fromName + "» → «" + toName + "»: " + UniverseMapText.Denial(plan.DenialReason);
                string hint = MapUxText.DenialHint(plan.DenialReason);
                if (hint.Length > 0)
                {
                    message += ". " + hint;
                }

                break;
            }

            UniverseRoute route = plan.Route!;
            distance += route.DistanceLy;
            eta += route.EtaSeconds;
            fuel += route.FuelCost;
            jumps += route.JumpCount;
            risk = 1.0 - ((1.0 - risk) * (1.0 - Math.Clamp(route.Risk, 0.0, 1.0)));
            currentId = targetId;
        }

        if (feasible)
        {
            message = "маршрут: "
                + waypoints.Count.ToString(CultureInfo.InvariantCulture) + " точк. · "
                + UniverseMapText.Distance(distance) + " · "
                + UniverseMapText.Eta(eta) + " · топливо "
                + UniverseMapText.Fuel(fuel) + " · риск "
                + UniverseMapText.Risk(risk);
        }

        return new MapUxRouteResult(
            waypoints,
            steps,
            feasible,
            failedStep,
            denial,
            distance,
            eta,
            fuel,
            risk,
            jumps,
            message);
    }

    /// <summary>Добавляет точку в конец списка, если её ещё нет рядом и лимит не достигнут.</summary>
    /// <param name="waypoints">Текущий список точек (изменяется).</param>
    /// <param name="nodeId">Добавляемый узел.</param>
    /// <returns><see langword="true"/>, если точка добавлена.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="waypoints"/> равен <see langword="null"/>.</exception>
    public static bool TryAddWaypoint(IList<string> waypoints, string? nodeId)
    {
        ArgumentNullException.ThrowIfNull(waypoints);
        string? id = MapUxPreferences.SanitizeNodeId(nodeId);
        if (id is null || waypoints.Count >= MaxWaypoints)
        {
            return false;
        }

        string? last = waypoints.Count > 0 ? waypoints[waypoints.Count - 1] : null;
        if (string.Equals(id, last, StringComparison.Ordinal))
        {
            return false;
        }

        waypoints.Add(id);
        return true;
    }
}
