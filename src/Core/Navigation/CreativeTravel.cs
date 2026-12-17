using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Data;
using DarkSpace.Core.UniverseMap;
using UniverseMapModel = DarkSpace.Core.UniverseMap.UniverseMap;

namespace DarkSpace.Core.Navigation;

/// <summary>Контракт креативного/песочного перехода к цели (без новых сцен и телепортов-сцен).</summary>
/// <param name="TargetId">Идентификатор цели.</param>
/// <param name="TargetKind">Вид цели.</param>
/// <param name="AnchorKey">Стабильный ключ якоря бесшовного мира.</param>
/// <param name="IsInstant">Мгновенный переход (иначе — бесплатный маршрут).</param>
/// <param name="RequiresSandbox">Требуется sandbox-состояние/команда хоста.</param>
/// <param name="SandboxCommand">Текст sandbox-команды/контракта для UI и документации.</param>
/// <param name="Message">Готовая строка-подсказка.</param>
public sealed record CreativeTravelTransition(
    string TargetId,
    NavigationTargetKind TargetKind,
    string AnchorKey,
    bool IsInstant,
    bool RequiresSandbox,
    string SandboxCommand,
    string Message);

/// <summary>
/// Креативный план полёта: бесплатный, мгновенный, игнорирует топливо/технологии/дальность.
/// Не мутирует мир: мгновенный переход описывается контрактом песочницы
/// (<see cref="SandboxCommandName"/>) и якорем бесшовного мира; применяет его хост/песочница
/// через существующие sandbox-команды/состояние (без новых сцен, загрузок и телепортов-сцен).
/// </summary>
public static class CreativeTravel
{
    /// <summary>Имя sandbox-контракта мгновенного перехода.</summary>
    public const string SandboxCommandName = "sandbox.teleport";

    /// <summary>Строит креативный план полёта (всегда бесплатный и без проверки топлива/технологий).</summary>
    /// <param name="map">Карта мироздания (для проверки узла; может быть <see langword="null"/> для целей без карты).</param>
    /// <param name="order">Заказ на полёт.</param>
    /// <returns>Креативный план.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="order"/> равен <see langword="null"/>.</exception>
    public static TravelPlan BuildPlan(UniverseMapModel? map, MapTravelOrder order)
    {
        ArgumentNullException.ThrowIfNull(order);
        NavigationTarget target = order.Target ?? NavigationTarget.None;
        if (target.Kind == NavigationTargetKind.None)
        {
            return TravelPlanner.Deny(target, string.Empty, NavigationDenialReason.NoTarget, "цель не выбрана", true);
        }

        if (!target.IsKnown || target.Kind == NavigationTargetKind.NegativeIndex)
        {
            return TravelPlanner.Deny(target, string.Empty, NavigationDenialReason.UnknownTarget, "цель неизвестна", true);
        }

        if (target.Kind is NavigationTargetKind.MapNode or NavigationTargetKind.System
            or NavigationTargetKind.Planet or NavigationTargetKind.Body or NavigationTargetKind.Station)
        {
            string? fromId = ResolveShipNodeId(map, order);
            if (map is not null && !target.TryResolveMapNodeId(map, out string? targetNodeId))
            {
                return TravelPlanner.Deny(target, fromId ?? string.Empty, NavigationDenialReason.UnknownTarget,
                    "узел цели не найден на карте мироздания", true);
            }

            if (fromId is not null && target.TryResolveMapNodeId(map!, out string? resolved)
                && string.Equals(fromId, resolved, StringComparison.Ordinal)
                && target.Kind is NavigationTargetKind.MapNode or NavigationTargetKind.System)
            {
                return TravelPlanner.Deny(target, fromId, NavigationDenialReason.SameLocation,
                    "цель совпадает с текущим узлом: «" + target.Name + "»", true);
            }
        }

        string anchor = target.StableKey();
        string command = BuildSandboxCommand(target);
        bool local = target.Kind is NavigationTargetKind.Planet or NavigationTargetKind.Body or NavigationTargetKind.Station
            || (order.GalaxyIndex >= 0 && target.GalaxyIndex == order.GalaxyIndex && target.SystemIndex == order.SystemIndex);
        double distance = target.HasCoordinates
            ? VectorDistance(order.ShipPositionLy, target.CoordinatesLy)
            : 0.0;
        var steps = new List<TravelStep>(2);
        if (local)
        {
            steps.Add(new TravelStep(0, TravelStepKind.Align, "Наведение на цель «" + target.Name + "»",
                "креатив: без топлива и ограничений", string.Empty, target.Id, 0.0, 0.0, 0.0, 0.0,
                "ЖМИ N — автопилот (без топлива)", true, 0));
            steps.Add(new TravelStep(1, TravelStepKind.CreativeInstant, "Мгновенно к цели «" + target.Name + "»",
                "контракт " + SandboxCommandName + ": " + command + " · якорь " + anchor,
                string.Empty, target.Id, 0.0, 0.0, 0.0, 0.0,
                "КРЕАТИВ: переход по контракту песочницы", true, 0));
        }
        else
        {
            steps.Add(new TravelStep(0, TravelStepKind.CreativeJump, "Креатив-прыжок к цели «" + target.Name + "»",
                "без топлива, технологии и риска · " + command,
                ResolveShipNodeId(map, order) ?? string.Empty, target.Id, distance, 0.0, 0.0, 0.0,
                "КРЕАТИВ: бесплатный прыжок к цели", true, 1));
            steps.Add(new TravelStep(1, TravelStepKind.CreativeInstant, "Мгновенный переход по якорю",
                "контракт " + SandboxCommandName + " · якорь " + anchor + " · без новых сцен",
                target.Id, target.Id, 0.0, 0.0, 0.0, 0.0,
                "КРЕАТИВ: мгновенный переход (sandbox-команда/состояние)", true, 0));
        }

        return new TravelPlan
        {
            Target = target,
            FromNodeId = ResolveShipNodeId(map, order) ?? string.Empty,
            IsFeasible = true,
            DenialReason = NavigationDenialReason.None,
            Message = "КРЕАТИВ: к цели «" + target.Name + "» · бесплатно и мгновенно · " + SandboxCommandName,
            DenialHint = string.Empty,
            Steps = steps,
            WaypointIds = Array.Empty<string>(),
            DistanceLy = distance,
            FuelCost = 0.0,
            EtaSeconds = 0.0,
            Risk = 0.0,
            JumpCount = local ? 0 : 1,
            RequiredTech = JumpTech.Standard,
            IsCreative = true,
            IsInstant = true,
            AnchorKey = anchor,
            SandboxCommand = command,
        };
    }

    /// <summary>Строит контракт креативного перехода к цели по заказу.</summary>
    /// <param name="order">Заказ на полёт.</param>
    /// <returns>Контракт перехода.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="order"/> равен <see langword="null"/>.</exception>
    public static CreativeTravelTransition BuildTransition(MapTravelOrder order)
    {
        ArgumentNullException.ThrowIfNull(order);
        NavigationTarget target = order.Target ?? NavigationTarget.None;
        string command = BuildSandboxCommand(target);
        return new CreativeTravelTransition(
            target.Id,
            target.Kind,
            target.StableKey(),
            true,
            true,
            command,
            "КРЕАТИВ · " + target.Name + " · " + SandboxCommandName + ": " + command
                + " · мгновенный переход по якорю «" + target.StableKey() + "» (без новых сцен/загрузок)");
    }

    /// <summary>Строит текст sandbox-команды/контракта для цели.</summary>
    /// <param name="target">Цель.</param>
    /// <returns>Строка команды.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="target"/> равен <see langword="null"/>.</exception>
    public static string BuildSandboxCommand(NavigationTarget target)
    {
        ArgumentNullException.ThrowIfNull(target);
        switch (target.Kind)
        {
            case NavigationTargetKind.Planet:
            case NavigationTargetKind.Body:
                return "/tp planet " + Inv(target.GalaxyIndex) + " " + Inv(target.SystemIndex) + " " + Inv(target.BodyIndex);
            case NavigationTargetKind.Station:
                return "/tp station " + Inv(target.GalaxyIndex) + " " + Inv(target.SystemIndex);
            case NavigationTargetKind.Attractor:
            case NavigationTargetKind.NegativeIndex:
                return "/tp attractor " + Inv(target.AttractorIndex);
            case NavigationTargetKind.Coordinates:
                return "/tp coords " + target.CoordinatesLy.X.ToString("0.###", CultureInfo.InvariantCulture)
                    + " " + target.CoordinatesLy.Y.ToString("0.###", CultureInfo.InvariantCulture)
                    + " " + target.CoordinatesLy.Z.ToString("0.###", CultureInfo.InvariantCulture);
            case NavigationTargetKind.MapNode:
            case NavigationTargetKind.System:
                if (target.GalaxyIndex >= 0 && target.SystemIndex >= 0)
                {
                    return "/tp system " + Inv(target.GalaxyIndex) + " " + Inv(target.SystemIndex);
                }

                return "/tp node " + (target.NodeId ?? target.Id);
            default:
                return string.Empty;
        }
    }

    private static string? ResolveShipNodeId(UniverseMapModel? map, MapTravelOrder order)
    {
        if (!string.IsNullOrWhiteSpace(order.ShipNodeId) && (map is null || map.GetNode(order.ShipNodeId) is not null))
        {
            return order.ShipNodeId;
        }

        if (order.GalaxyIndex >= 0 && order.SystemIndex >= 0 && order.GalaxyIndex < UniverseMapConfig.GalaxyCount)
        {
            string id = NavigationTarget.SystemNodeId(order.GalaxyIndex, order.SystemIndex);
            if (map is null || map.GetNode(id) is not null)
            {
                return id;
            }
        }

        return null;
    }

    private static double VectorDistance(Vector3D a, Vector3D b)
    {
        double dx = b.X - a.X;
        double dy = b.Y - a.Y;
        double dz = b.Z - a.Z;
        return Math.Sqrt((dx * dx) + (dy * dy) + (dz * dz));
    }

    private static string Inv(int value) => value.ToString(CultureInfo.InvariantCulture);
}
