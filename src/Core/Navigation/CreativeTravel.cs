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
/// <param name="TransitionKind">Вид прибытия (система/порт галактики/порт Аттрактора/координаты).</param>
/// <param name="ArrivalGalaxyIndex">Индекс галактики прибытия или −1.</param>
/// <param name="ArrivalSystemIndex">Индекс системы прибытия или −1.</param>
/// <param name="ArrivalSystemName">Имя системы прибытия или пустая строка.</param>
public sealed record CreativeTravelTransition(
    string TargetId,
    NavigationTargetKind TargetKind,
    string AnchorKey,
    bool IsInstant,
    bool RequiresSandbox,
    string SandboxCommand,
    string Message,
    CreativeTransitionKind TransitionKind = CreativeTransitionKind.None,
    int ArrivalGalaxyIndex = -1,
    int ArrivalSystemIndex = -1,
    string ArrivalSystemName = "");

/// <summary>
/// Креативный план полёта: бесплатный, мгновенный, игнорирует топливо/технологии/дальность/допуск
/// Архитектора. Не мутирует мир: переход описывается контрактом песочницы
/// (<see cref="SandboxCommandName"/>) и конкретной системой прибытия
/// (<see cref="CreativeTransitionPlanner"/>); применяет его хост/песочница через существующие
/// sandbox-команды/состояние (без новых сцен, загрузок и телепортов-сцен).
/// В креативе нет отказа «цель совпадает с текущим положением»: система/узел/координаты в текущей
/// системе дают бесплатную перестановку к точке прибытия (<see cref="TravelPlan.IsReposition"/>),
/// а планета/тело/станция — обычный локальный выбор цели.
/// </summary>
public static class CreativeTravel
{
    /// <summary>Имя sandbox-контракта мгновенного перехода.</summary>
    public const string SandboxCommandName = "sandbox.teleport";

    /// <summary>Строит креативный план полёта (всегда бесплатный и без проверки топлива/технологий/гейтов).</summary>
    /// <param name="map">Карта мироздания (даёт мировой сид; может быть <see langword="null"/>).</param>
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

        ulong worldSeed = map?.WorldSeed ?? order.WorldSeed;
        CreativeTransition transition = CreativeTransitionPlanner.Plan(
            worldSeed,
            target,
            order.GalaxyIndex,
            order.SystemIndex);
        if (!transition.IsSupported)
        {
            return TravelPlanner.Deny(
                target,
                ResolveShipNodeId(map, order) ?? string.Empty,
                NavigationDenialReason.UnknownTarget,
                transition.Detail,
                true);
        }

        bool local = transition.Kind == CreativeTransitionKind.Local;

        // В креативе «цель совпадает с текущим положением» — не отказ: система/узел/координаты
        // в текущей системе дают бесплатную перестановку к точке прибытия, а планета/тело/станция
        // остаются локальным выбором цели. Песочница не обязана ничего запрещать.
        bool reposition = local && IsRepositionTarget(target);
        string anchor = target.StableKey();
        string command = BuildSandboxCommand(target);
        string arrival = transition.ArrivalText;
        double distance = target.HasCoordinates
            ? VectorDistance(order.ShipPositionLy, target.CoordinatesLy)
            : 0.0;
        var steps = new List<TravelStep>(2);
        if (reposition)
        {
            steps.Add(new TravelStep(0, TravelStepKind.CreativeInstant,
                "Перестановка в системе «" + target.Name + "»",
                "точка прибытия: безопасная точка текущей системы · без топлива, технологий и гейтов · "
                + "якорь " + anchor,
                string.Empty, target.Id, 0.0, 0.0, 0.0, 0.0,
                "КРЕАТИВ: перестановка на месте", true, 0));
        }
        else if (local)
        {
            steps.Add(new TravelStep(0, TravelStepKind.Align, "Наведение на цель «" + target.Name + "»",
                "креатив: без топлива и ограничений", string.Empty, target.Id, 0.0, 0.0, 0.0, 0.0,
                "ЖМИ N — автопилот (без топлива)", true, 0));
            steps.Add(new TravelStep(1, TravelStepKind.CreativeInstant, "Мгновенно к цели «" + target.Name + "»",
                "цель в текущей системе: без топлива, технологий и гейтов · " + command + " · якорь " + anchor,
                string.Empty, target.Id, 0.0, 0.0, 0.0, 0.0,
                "КРЕАТИВ: цель в текущей системе (N — автопилот)", true, 0));
        }
        else
        {
            steps.Add(new TravelStep(0, TravelStepKind.CreativeJump, "Креатив-переход к цели «" + target.Name + "»",
                "без топлива, технологии, дальности и гейтов · " + command + " · прибытие " + arrival
                + " (" + transition.Detail + ")",
                ResolveShipNodeId(map, order) ?? string.Empty, target.Id, distance, 0.0, 0.0, 0.0,
                "КРЕАТИВ: бесплатный переход к цели", true, 1));
            steps.Add(new TravelStep(1, TravelStepKind.CreativeInstant, "Мгновенный переход по якорю",
                "контракт " + SandboxCommandName + " · якорь " + anchor + " · без новых сцен · прибытие "
                + arrival,
                target.Id, target.Id, 0.0, 0.0, 0.0, 0.0,
                "КРЕАТИВ: смена системы на месте (sandbox-команда/состояние)", true, 0));
        }

        string message = reposition
            ? "КРЕАТИВ: «" + target.Name + "» — вы уже здесь · свободная перестановка к точке прибытия"
                + " · прибытие " + arrival
            : "КРЕАТИВ: к цели «" + target.Name + "» · бесплатно и мгновенно · " + SandboxCommandName
                + " · прибытие " + arrival;

        return new TravelPlan
        {
            Target = target,
            FromNodeId = ResolveShipNodeId(map, order) ?? string.Empty,
            IsFeasible = true,
            DenialReason = NavigationDenialReason.None,
            Message = message,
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
            IsReposition = reposition,
            AnchorKey = anchor,
            SandboxCommand = command,
            TransitionKind = transition.Kind,
            ArrivalGalaxyIndex = transition.GalaxyIndex,
            ArrivalSystemIndex = transition.SystemIndex,
            ArrivalSystemName = transition.SystemName,
        };
    }

    /// <summary>
    /// Цель, для которой креатив делает перестановку внутри текущей системы: у системы/узла карты
    /// и у свободных координат нет конкретного тела для выбора, поэтому единственное осмысленное
    /// действие — бесплатно поставить корабль в точку прибытия (станция/безопасная точка).
    /// </summary>
    /// <param name="target">Цель навигации.</param>
    /// <returns><see langword="true"/>, если в текущей системе нужна перестановка, а не выбор тела.</returns>
    public static bool IsRepositionTarget(NavigationTarget target)
    {
        ArgumentNullException.ThrowIfNull(target);
        return target.Kind is NavigationTargetKind.MapNode or NavigationTargetKind.System
            or NavigationTargetKind.Coordinates;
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
        CreativeTransition transition = CreativeTransitionPlanner.Plan(
            order.WorldSeed,
            target,
            order.GalaxyIndex,
            order.SystemIndex);
        string arrival = transition.IsSupported ? " · прибытие " + transition.ArrivalText : string.Empty;
        return new CreativeTravelTransition(
            target.Id,
            target.Kind,
            target.StableKey(),
            true,
            true,
            command,
            "КРЕАТИВ · " + target.Name + " · " + SandboxCommandName + ": " + command
                + " · мгновенный переход по якорю «" + target.StableKey() + "» (без новых сцен/загрузок)"
                + arrival,
            transition.Kind,
            transition.GalaxyIndex,
            transition.SystemIndex,
            transition.SystemName);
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