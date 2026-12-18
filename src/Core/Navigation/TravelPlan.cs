using System;
using System.Collections.Generic;
using DarkSpace.Core.Attractors;
using DarkSpace.Core.Data;
using DarkSpace.Core.MapUx;
using DarkSpace.Core.UniverseMap;
using UniverseMapModel = DarkSpace.Core.UniverseMap.UniverseMap;

namespace DarkSpace.Core.Navigation;

/// <summary>Тип шага плана полёта.</summary>
public enum TravelStepKind
{
    /// <summary>Межзвёздный/межгалактический прыжок.</summary>
    Jump = 0,

    /// <summary>Суперкруиз внутри системы.</summary>
    Supercruise = 1,

    /// <summary>Разворот/наведение на цель.</summary>
    Align = 2,

    /// <summary>Заход на посадку/стыковку.</summary>
    Approach = 3,

    /// <summary>Посадка на планету/тело.</summary>
    Land = 4,

    /// <summary>Стыковка со станцией.</summary>
    Dock = 5,

    /// <summary>Сканирование/осмотр цели.</summary>
    Scan = 6,

    /// <summary>Прибытие в точку.</summary>
    Arrive = 7,

    /// <summary>Креативный прыжок (без топлива и технологии).</summary>
    CreativeJump = 8,

    /// <summary>Креативный мгновенный переход по контракту песочницы/якоря.</summary>
    CreativeInstant = 9,
}

/// <summary>Один шаг плана полёта («прыжок → суперкруиз → посадка/стыковка/сканирование»).</summary>
/// <param name="Index">Порядковый номер шага (с 0).</param>
/// <param name="Kind">Тип шага.</param>
/// <param name="Title">Короткий заголовок шага.</param>
/// <param name="Detail">Подробность (дистанция, топливо, точки).</param>
/// <param name="FromId">Начальный узел/точка шага.</param>
/// <param name="ToId">Конечный узел/точка шага.</param>
/// <param name="DistanceLy">Дистанция шага, св. лет.</param>
/// <param name="FuelCost">Топливо шага, условные единицы.</param>
/// <param name="EtaSeconds">Время шага, игровые секунды.</param>
/// <param name="Risk">Риск шага [0; 1).</param>
/// <param name="Hint">Подсказка управления (например, «ЖМИ J»).</param>
/// <param name="IsCreative">Шаг креативного плана.</param>
/// <param name="Jumps">Число прыжков в шаге.</param>
public sealed record TravelStep(
    int Index,
    TravelStepKind Kind,
    string Title,
    string Detail,
    string FromId,
    string ToId,
    double DistanceLy,
    double FuelCost,
    double EtaSeconds,
    double Risk,
    string Hint,
    bool IsCreative = false,
    int Jumps = 0);

/// <summary>
/// Заказ на полёт с карты/из списка мест: цель, промежуточные точки, характеристики корабля,
/// текущее положение/топливо и режим Креатива. Не мутирует мир.
/// </summary>
public sealed record MapTravelOrder
{
    /// <summary>Цель полёта.</summary>
    public required NavigationTarget Target { get; init; }

    /// <summary>Промежуточные точки (канонические id узлов карты; последняя может совпадать с целью).</summary>
    public IReadOnlyList<string> WaypointIds { get; init; } = Array.Empty<string>();

    /// <summary>Характеристики корабля.</summary>
    public required TravelCapability Capability { get; init; }

    /// <summary>Креативный режим: бесплатно, мгновенно, без топлива/технологий.</summary>
    public bool Creative { get; init; }

    /// <summary>Текущий узел карты корабля (если известен).</summary>
    public string? ShipNodeId { get; init; }

    /// <summary>Индекс текущей галактики или −1.</summary>
    public int GalaxyIndex { get; init; } = -1;

    /// <summary>Индекс текущей системы или −1.</summary>
    public int SystemIndex { get; init; } = -1;

    /// <summary>Текущее топливо в баке; <see cref="double.NaN"/> — проверять только ёмкость бака.</summary>
    public double CurrentFuel { get; init; } = double.NaN;

    /// <summary>Положение корабля в световых годах (для свободных координат).</summary>
    public Vector3D ShipPositionLy { get; init; } = Vector3D.Zero;

    /// <summary>Включать автопилот после принятия заказа.</summary>
    public bool AutoPilot { get; init; } = true;

    /// <summary>Игровое время выдачи заказа (для детерминированного id/сессии).</summary>
    public double GameTime { get; init; }

    /// <summary>Источник заказа (например, <c>map</c> или <c>visited</c>).</summary>
    public string Source { get; init; } = "map";

    /// <summary>Прогресс Архитектора для допуска к Аттрактору; <see langword="null"/> — нулевой прогресс.</summary>
    public ArchitectProgress? ArchitectProgress { get; init; }

    /// <summary>Сгенерированный узел Аттрактора (если есть) для точной оценки риска/ETA.</summary>
    public AttractorNode? AttractorNode { get; init; }

    /// <summary>Мировой сид для креативного прибытия (порт-системы Аттракторов/координат).</summary>
    public ulong WorldSeed { get; init; }
}

/// <summary>Готовый план полёта к цели: шаги, суммарные топливо/ETA/риск и причина отказа.</summary>
public sealed record TravelPlan
{
    /// <summary>Цель плана.</summary>
    public required NavigationTarget Target { get; init; }

    /// <summary>Начальный узел карты (текущий узел корабля) или пустая строка.</summary>
    public string FromNodeId { get; init; } = string.Empty;

    /// <summary>Можно ли выполнить полёт.</summary>
    public bool IsFeasible { get; init; }

    /// <summary>Причина отказа (<see cref="NavigationDenialReason.None"/> при успехе).</summary>
    public NavigationDenialReason DenialReason { get; init; }

    /// <summary>Объяснение на русском языке.</summary>
    public string Message { get; init; } = string.Empty;

    /// <summary>Практическая подсказка к отказу или пустая строка.</summary>
    public string DenialHint { get; init; } = string.Empty;

    /// <summary>Шаги плана по порядку.</summary>
    public IReadOnlyList<TravelStep> Steps { get; init; } = Array.Empty<TravelStep>();

    /// <summary>Нормализованные точки маршрута.</summary>
    public IReadOnlyList<string> WaypointIds { get; init; } = Array.Empty<string>();

    /// <summary>Суммарная дистанция, св. лет.</summary>
    public double DistanceLy { get; init; }

    /// <summary>Суммарный расход топлива, условные единицы.</summary>
    public double FuelCost { get; init; }

    /// <summary>Суммарное время, игровые секунды.</summary>
    public double EtaSeconds { get; init; }

    /// <summary>Суммарный риск [0; 1).</summary>
    public double Risk { get; init; }

    /// <summary>Суммарное число прыжков.</summary>
    public int JumpCount { get; init; }

    /// <summary>Минимальная требуемая технология для маршрута.</summary>
    public JumpTech RequiredTech { get; init; } = JumpTech.Standard;

    /// <summary>Креативный план (бесплатный/мгновенный).</summary>
    public bool IsCreative { get; init; }

    /// <summary>Мгновенный переход (креатив/песочница).</summary>
    public bool IsInstant { get; init; }

    /// <summary>
    /// Креативная перестановка внутри текущей системы: цель уже здесь (система/узел/координаты),
    /// поэтому вместо отказа «цель совпадает с текущим положением» корабль бесплатно ставится
    /// в точку прибытия той же системы. Смена системы при этом не выполняется.
    /// </summary>
    public bool IsReposition { get; init; }

    /// <summary>Стабильный ключ якоря бесшовного мира для цели.</summary>
    public string AnchorKey { get; init; } = string.Empty;

    /// <summary>Сводка цепочки маршрута карты (для UI/тестов), если планировалась через карту.</summary>
    public MapUxRouteResult? Route { get; init; }

    /// <summary>Контракт sandbox-команды для мгновенного перехода (или пустая строка).</summary>
    public string SandboxCommand { get; init; } = string.Empty;

    /// <summary>Вид креативного прибытия (<see cref="CreativeTransitionKind.None"/> для обычных планов).</summary>
    public CreativeTransitionKind TransitionKind { get; init; } = CreativeTransitionKind.None;

    /// <summary>Индекс галактики прибытия (креатив) или −1.</summary>
    public int ArrivalGalaxyIndex { get; init; } = -1;

    /// <summary>Индекс системы прибытия (креатив) или −1.</summary>
    public int ArrivalSystemIndex { get; init; } = -1;

    /// <summary>Имя системы прибытия (креатив) или пустая строка.</summary>
    public string ArrivalSystemName { get; init; } = string.Empty;

    /// <summary>Есть ли конкретная система прибытия (креативный переход на месте).</summary>
    public bool HasArrivalSystem => ArrivalGalaxyIndex >= 0 && ArrivalSystemIndex >= 0;

    /// <summary>Отказ (план невыполним).</summary>
    public bool IsDenied => !IsFeasible;
}

/// <summary>
/// Чистый планировщик полёта к выбранной цели: маршрут по карте/системе/координатам,
/// мультипрыжок, промежуточные точки, топливо/ETA/риск, шаги и причины отказа.
/// </summary>
public static class TravelPlanner
{
    private const double Epsilon = 1e-9;

    /// <summary>Строит план полёта по заказу.</summary>
    /// <param name="map">Карта мироздания.</param>
    /// <param name="order">Заказ на полёт.</param>
    /// <param name="options">Бюджеты планировщика карты или <see langword="null"/>.</param>
    /// <returns>План полёта (успех или отказ с причиной).</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="map"/> или <paramref name="order"/> равны <see langword="null"/>.</exception>
    public static TravelPlan Plan(UniverseMapModel map, MapTravelOrder order, UniverseRoutePlannerOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(order);
        if (order.Target is null || order.Target.Kind == NavigationTargetKind.None)
        {
            return Deny(order.Target ?? NavigationTarget.None, string.Empty, NavigationDenialReason.NoTarget,
                "цель не выбрана", order.Creative);
        }

        if (order.Creative)
        {
            return CreativeTravel.BuildPlan(map, order);
        }

        TravelCapability cap = (order.Capability ?? TravelCapabilityCatalog.Starter).Normalized();
        NavigationTarget target = order.Target;
        if (!target.IsKnown)
        {
            return Deny(target, string.Empty, NavigationDenialReason.UnknownTarget, "цель неизвестна", false);
        }

        if (target.IsLocked)
        {
            string reason = string.IsNullOrWhiteSpace(target.LockReason) ? "цель заблокирована" : target.LockReason;
            return Deny(target, string.Empty, NavigationDenialReason.Blocked, reason, false);
        }

        if (target.Kind is NavigationTargetKind.Attractor or NavigationTargetKind.NegativeIndex)
        {
            return PlanAttractor(map, order, target, cap);
        }

        if (target.Kind == NavigationTargetKind.Coordinates)
        {
            return PlanCoordinates(order, target, cap, options ?? UniverseRoutePlannerOptions.Default);
        }

        return PlanMapRoute(map, order, target, cap, options ?? UniverseRoutePlannerOptions.Default);
    }

    private static TravelPlan PlanMapRoute(
        UniverseMapModel map,
        MapTravelOrder order,
        NavigationTarget target,
        TravelCapability cap,
        UniverseRoutePlannerOptions options)
    {
        string? fromNodeId = ResolveShipNodeId(map, order);
        if (fromNodeId is null)
        {
            return Deny(target, string.Empty, NavigationDenialReason.UnknownTarget,
                "текущий узел корабля не определён (нужны индексы системы или id узла)", false);
        }

        if (!target.TryResolveMapNodeId(map, out string? targetNodeId) || targetNodeId is null)
        {
            return Deny(target, fromNodeId, NavigationDenialReason.UnknownTarget, "узел цели не найден на карте мироздания", false);
        }

        UniverseNode fromNode = map.GetNode(fromNodeId)!;
        UniverseNode toNode = map.GetNode(targetNodeId)!;
        if (string.Equals(fromNodeId, targetNodeId, StringComparison.Ordinal))
        {
            if (target.Kind is NavigationTargetKind.Planet or NavigationTargetKind.Body or NavigationTargetKind.Station)
            {
                // Планета/тело/станция в текущей системе: прыжки не нужны, только суперкруиз и посадка/стыковка.
                var localSteps = new List<TravelStep>();
                int localIndex = 0;
                AddArrivalSteps(localSteps, ref localIndex, target);
                return new TravelPlan
                {
                    Target = target,
                    FromNodeId = fromNodeId,
                    IsFeasible = true,
                    DenialReason = NavigationDenialReason.None,
                    Message = "можно лететь: внутри системы «" + toNode.Name + "» · " + NavigationText.PlanSummary(new TravelPlan
                    {
                        Target = target,
                        FromNodeId = fromNodeId,
                        IsFeasible = true,
                        Steps = localSteps,
                        AnchorKey = target.StableKey(),
                    }),
                    DenialHint = string.Empty,
                    Steps = localSteps,
                    WaypointIds = new[] { targetNodeId },
                    DistanceLy = 0.0,
                    FuelCost = 0.0,
                    EtaSeconds = 0.0,
                    Risk = 0.0,
                    JumpCount = 0,
                    RequiredTech = JumpTech.Standard,
                    IsCreative = false,
                    IsInstant = false,
                    AnchorKey = target.StableKey(),
                };
            }

            return Deny(target, fromNodeId, NavigationDenialReason.SameLocation,
                "цель совпадает с текущим узлом: «" + toNode.Name + "»", false);
        }

        var waypoints = new List<string>();
        if (order.WaypointIds is not null)
        {
            IReadOnlyList<string> sanitized = MapUxRoutePlanner.SanitizeWaypoints(order.WaypointIds);
            for (int i = 0; i < sanitized.Count; i++)
            {
                waypoints.Add(sanitized[i]);
            }
        }

        if (waypoints.Count == 0)
        {
            waypoints.Add(targetNodeId);
        }
        else if (!string.Equals(waypoints[^1], targetNodeId, StringComparison.Ordinal))
        {
            if (waypoints.Count >= MapUxRoutePlanner.MaxWaypoints)
            {
                waypoints[waypoints.Count - 1] = targetNodeId;
            }
            else
            {
                waypoints.Add(targetNodeId);
            }
        }

        MapUxRouteResult route = MapUxRoutePlanner.Plan(map, fromNodeId, waypoints, cap, options);
        if (route.IsEmpty)
        {
            return Deny(target, fromNodeId, NavigationDenialReason.NoTarget, "маршрут не задан: выберите цель", false);
        }

        if (!route.IsFeasible)
        {
            NavigationDenialReason denial = MapDenial(route.DenialReason);
            string hint = MapUxText.DenialHint(route.DenialReason);
            if (string.IsNullOrEmpty(hint))
            {
                hint = NavigationText.DenialHint(denial);
            }

            return Deny(target, fromNodeId, denial, route.Message, false, route, hint, RequiredTechFor(map, fromNode, toNode));
        }

        if (HasCurrentFuel(order) && route.FuelCost > order.CurrentFuel + Epsilon)
        {
            string message = "не хватает топлива: нужно " + NavigationText.Number(route.FuelCost) + " ед., в баке "
                + NavigationText.Number(order.CurrentFuel) + " ед.";
            return Deny(target, fromNodeId, NavigationDenialReason.NoFuel, message, false, route,
                NavigationText.DenialHint(NavigationDenialReason.NoFuel), RequiredTechFor(map, fromNode, toNode));
        }

        var steps = new List<TravelStep>();
        int index = 0;
        for (int s = 0; s < route.Steps.Count; s++)
        {
            MapUxRouteStep step = route.Steps[s];
            UniverseRoute? legRoute = step.Plan.Route;
            if (legRoute is null)
            {
                continue;
            }

            for (int l = 0; l < legRoute.Legs.Count; l++)
            {
                UniverseRouteLeg leg = legRoute.Legs[l];
                string fromName = map.GetNode(leg.FromId)?.Name ?? leg.FromId;
                string toName = map.GetNode(leg.ToId)?.Name ?? leg.ToId;
                string detail = "прыжков " + leg.Jumps.ToString(System.Globalization.CultureInfo.InvariantCulture)
                    + " · " + UniverseMapText.Distance(leg.DistanceLy)
                    + " · топливо " + UniverseMapText.Fuel(leg.FuelCost)
                    + " · " + UniverseMapText.Eta(leg.EtaSeconds);
                steps.Add(new TravelStep(
                    index++,
                    TravelStepKind.Jump,
                    "Прыжок: " + fromName + " → " + toName,
                    detail,
                    leg.FromId,
                    leg.ToId,
                    leg.DistanceLy,
                    leg.FuelCost,
                    leg.EtaSeconds,
                    leg.Risk,
                    "ЖМИ J — прыжок («Каскадёр»/гипердвигатель)",
                    false,
                    leg.Jumps));
            }
        }

        AddArrivalSteps(steps, ref index, target);

        JumpTech requiredTech = RequiredTechFor(map, fromNode, toNode);
        string feasibleMessage = "можно лететь: " + NavigationText.PlanSummary(new TravelPlan
        {
            Target = target,
            FromNodeId = fromNodeId,
            IsFeasible = true,
            Steps = steps,
            WaypointIds = route.WaypointIds,
            DistanceLy = route.DistanceLy,
            FuelCost = route.FuelCost,
            EtaSeconds = route.EtaSeconds,
            Risk = route.Risk,
            JumpCount = route.JumpCount,
            RequiredTech = requiredTech,
            AnchorKey = target.StableKey(),
        });
        return new TravelPlan
        {
            Target = target,
            FromNodeId = fromNodeId,
            IsFeasible = true,
            DenialReason = NavigationDenialReason.None,
            Message = feasibleMessage,
            DenialHint = string.Empty,
            Steps = steps,
            WaypointIds = route.WaypointIds,
            DistanceLy = route.DistanceLy,
            FuelCost = route.FuelCost,
            EtaSeconds = route.EtaSeconds,
            Risk = route.Risk,
            JumpCount = route.JumpCount,
            RequiredTech = requiredTech,
            IsCreative = false,
            IsInstant = false,
            AnchorKey = target.StableKey(),
            Route = route,
        };
    }

    private static TravelPlan PlanAttractor(
        UniverseMapModel map,
        MapTravelOrder order,
        NavigationTarget target,
        TravelCapability cap)
    {
        int signed = target.AttractorIndex != 0 ? target.AttractorIndex : ParseAttractorSigned(target.Id);
        if (signed == 0 || !AttractorIndex.TryFromSigned(signed, out _))
        {
            return Deny(target, string.Empty, NavigationDenialReason.InvalidTarget,
                "некорректный индекс Аттрактора: " + signed.ToString(System.Globalization.CultureInfo.InvariantCulture), false);
        }

        ArchitectProgress progress = order.ArchitectProgress ?? new ArchitectProgress();
        ArchitectGateResult gate = ArchitectGate.Evaluate(progress, signed, false);
        if (!gate.Allowed)
        {
            return Deny(target, ResolveShipNodeId(map, order) ?? string.Empty, NavigationDenialReason.AttractorLocked,
                gate.Message, false, null, gate.Warning, JumpTech.Standard);
        }

        int ordinal = AttractorIndex.FromSigned(signed).Ordinal;
        int jumpsEstimate;
        double risk;
        double entryCost = ArchitectGate.EntryCostCredits(signed);
        if (order.AttractorNode is { } node && node.SignedIndex == signed)
        {
            AttractorTravelEstimate estimate = AttractorRouteEstimator.Estimate(node, progress, false);
            jumpsEstimate = estimate.Jumps;
            risk = estimate.Risk;
            entryCost = estimate.EntryCostCredits;
        }
        else
        {
            // Если узла под рукой нет — детерминированная оценка по тем же формулам, что у оценщика.
            jumpsEstimate = 1 + (ordinal / 32);
            risk = Math.Round(Math.Clamp(ordinal / 256.0 * 0.25, 0.0, 0.99), 3);
        }

        double eta = Math.Round((jumpsEstimate * 25.0) + (ordinal * 1.8), 1);
        double fuel = jumpsEstimate * Math.Max(1.0, cap.FuelPerLy);
        double distance = OrderDistance(order.ShipPositionLy, target.CoordinatesLy);
        if (HasCurrentFuel(order) && fuel > order.CurrentFuel + Epsilon)
        {
            return Deny(target, ResolveShipNodeId(map, order) ?? string.Empty, NavigationDenialReason.NoFuel,
                "не хватает топлива до Аттрактора: нужно " + NavigationText.Number(fuel) + " ед.", false);
        }

        var steps = new List<TravelStep>
        {
            new(0, TravelStepKind.Jump, "Прыжок к Аттрактору −" + ordinal.ToString(System.Globalization.CultureInfo.InvariantCulture),
                "прыжков " + jumpsEstimate.ToString(System.Globalization.CultureInfo.InvariantCulture)
                + " · риск " + UniverseMapText.Risk(risk) + " · вход " + entryCost.ToString(System.Globalization.CultureInfo.InvariantCulture) + " оч.",
                ResolveShipNodeId(map, order) ?? string.Empty, target.Id, distance, fuel, eta, risk,
                "ЖМИ J — прыжок к Аттрактору", false, jumpsEstimate),
            new(1, TravelStepKind.Scan, "Вход и сканирование аномалий Аттрактора",
                gate.Warning,
                target.Id, target.Id, 0.0, 0.0, 0.0, 0.0,
                "Z — скан аномалий · держитесь подальше от разлома", false, 0),
        };

        return new TravelPlan
        {
            Target = target,
            FromNodeId = ResolveShipNodeId(map, order) ?? string.Empty,
            IsFeasible = true,
            DenialReason = NavigationDenialReason.None,
            Message = "можно лететь к Аттрактору −" + AttractorIndex.FromSigned(signed).Ordinal.ToString(System.Globalization.CultureInfo.InvariantCulture)
                + ": риск " + UniverseMapText.Risk(risk) + " · " + UniverseMapText.Eta(eta),
            Steps = steps,
            WaypointIds = Array.Empty<string>(),
            DistanceLy = distance,
            FuelCost = fuel,
            EtaSeconds = eta,
            Risk = risk,
            JumpCount = jumpsEstimate,
            RequiredTech = JumpTech.Standard,
            AnchorKey = target.StableKey(),
        };
    }

    private static TravelPlan PlanCoordinates(
        MapTravelOrder order,
        NavigationTarget target,
        TravelCapability cap,
        UniverseRoutePlannerOptions options)
    {
        double distance = OrderDistance(order.ShipPositionLy, target.CoordinatesLy);
        if (!(distance > Epsilon))
        {
            return Deny(target, string.Empty, NavigationDenialReason.SameLocation,
                "цель совпадает с текущим положением корабля", false);
        }

        UniverseRoutePlannerOptions limits = options.Normalized();
        int jumps = UniverseTravelMath.JumpsFor(distance, cap.JumpRangeLy);
        if (jumps > limits.MaxJumpsPerLeg)
        {
            return Deny(target, string.Empty, NavigationDenialReason.TooFar,
                "слишком далеко: " + jumps.ToString(System.Globalization.CultureInfo.InvariantCulture)
                + " прыжков при лимите " + limits.MaxJumpsPerLeg.ToString(System.Globalization.CultureInfo.InvariantCulture),
                false);
        }

        double fuel = UniverseTravelMath.FuelFor(distance, cap);
        double usable = cap.FuelCapacity * (1.0 - cap.FuelReserveFraction);
        if (fuel > usable + Epsilon)
        {
            return Deny(target, string.Empty, NavigationDenialReason.NoFuel,
                "не хватает топлива: нужно " + NavigationText.Number(fuel) + " ед., доступно " + NavigationText.Number(usable) + " ед.",
                false, null, NavigationText.DenialHint(NavigationDenialReason.NoFuel), JumpTech.Standard);
        }

        if (HasCurrentFuel(order) && fuel > order.CurrentFuel + Epsilon)
        {
            return Deny(target, string.Empty, NavigationDenialReason.NoFuel,
                "не хватает топлива: нужно " + NavigationText.Number(fuel) + " ед., в баке " + NavigationText.Number(order.CurrentFuel) + " ед.",
                false);
        }

        double eta = UniverseTravelMath.EtaFor(distance, jumps, cap);
        double risk = UniverseTravelMath.RiskFor(jumps, cap.RiskPerJump);
        if (risk > cap.MaxRisk + Epsilon)
        {
            return Deny(target, string.Empty, NavigationDenialReason.RiskTooHigh, "риск маршрута выше допустимого", false);
        }

        var steps = new List<TravelStep>
        {
            new(0, TravelStepKind.Jump, "Прыжок к координатам " + target.Name,
                "прыжков " + jumps.ToString(System.Globalization.CultureInfo.InvariantCulture)
                + " · " + UniverseMapText.Distance(distance) + " · топливо " + UniverseMapText.Fuel(fuel),
                string.Empty, target.Id, distance, fuel, eta, risk,
                "ЖМИ J — прыжок к точке", false, jumps),
            new(1, TravelStepKind.Scan, "Осмотр точки", "координаты " + target.AnchorKey, target.Id, target.Id, 0.0, 0.0, 0.0, 0.0,
                "Z — скан", false, 0),
        };

        return new TravelPlan
        {
            Target = target,
            FromNodeId = string.Empty,
            IsFeasible = true,
            DenialReason = NavigationDenialReason.None,
            Message = "можно лететь к точке: " + UniverseMapText.Distance(distance) + " · " + UniverseMapText.Eta(eta),
            Steps = steps,
            WaypointIds = Array.Empty<string>(),
            DistanceLy = distance,
            FuelCost = fuel,
            EtaSeconds = eta,
            Risk = risk,
            JumpCount = jumps,
            RequiredTech = JumpTech.Standard,
            AnchorKey = target.StableKey(),
        };
    }

    private static void AddArrivalSteps(List<TravelStep> steps, ref int index, NavigationTarget target)
    {
        switch (target.Kind)
        {
            case NavigationTargetKind.Planet:
            case NavigationTargetKind.Body:
                steps.Add(new TravelStep(index++, TravelStepKind.Supercruise, "Суперкруиз к цели «" + target.Name + "»",
                    "внутрисистемный перелёт", target.NodeId ?? string.Empty, target.Id, 0.0, 0.0, 0.0, 0.0,
                    "ЖМИ X — суперкруиз", false, 0));
                steps.Add(new TravelStep(index++, TravelStepKind.Approach, "Заход на посадку",
                    "снижение к поверхности", target.Id, target.Id, 0.0, 0.0, 0.0, 0.0,
                    "ЖМИ N — автопилот", false, 0));
                steps.Add(new TravelStep(index++, TravelStepKind.Land, "Посадка",
                    "F — посадка у поверхности", target.Id, target.Id, 0.0, 0.0, 0.0, 0.0,
                    "ЖМИ F — посадка", false, 0));
                break;
            case NavigationTargetKind.Station:
                steps.Add(new TravelStep(index++, TravelStepKind.Supercruise, "Суперкруиз к станции «" + target.Name + "»",
                    "внутрисистемный перелёт", target.NodeId ?? string.Empty, target.Id, 0.0, 0.0, 0.0, 0.0,
                    "ЖМИ X — суперкруиз", false, 0));
                steps.Add(new TravelStep(index++, TravelStepKind.Approach, "Заход на стыковку",
                    "сближение со станцией", target.Id, target.Id, 0.0, 0.0, 0.0, 0.0,
                    "ЖМИ N — автопилот", false, 0));
                steps.Add(new TravelStep(index++, TravelStepKind.Dock, "Стыковка",
                    "G — стыковка в зоне захвата", target.Id, target.Id, 0.0, 0.0, 0.0, 0.0,
                    "ЖМИ G — стыковка", false, 0));
                break;
            default:
                steps.Add(new TravelStep(index++, TravelStepKind.Scan, "Сканирование и осмотр цели «" + target.Name + "»",
                    "прибытие в систему/точку", target.Id, target.Id, 0.0, 0.0, 0.0, 0.0,
                    "Z — скан · карта Tab", false, 0));
                break;
        }
    }

    internal static TravelPlan Deny(
        NavigationTarget target,
        string fromNodeId,
        NavigationDenialReason reason,
        string message,
        bool creative,
        MapUxRouteResult? route = null,
        string? hint = null,
        JumpTech requiredTech = JumpTech.Standard)
    {
        string text = string.IsNullOrWhiteSpace(message) ? NavigationText.Denial(reason) : message;
        string denialHint = hint ?? NavigationText.DenialHint(reason);
        return new TravelPlan
        {
            Target = target,
            FromNodeId = fromNodeId,
            IsFeasible = false,
            DenialReason = reason,
            Message = "нельзя: " + text,
            DenialHint = denialHint,
            Steps = Array.Empty<TravelStep>(),
            WaypointIds = Array.Empty<string>(),
            RequiredTech = requiredTech,
            IsCreative = creative,
            AnchorKey = target.StableKey(),
            Route = route,
        };
    }

    private static NavigationDenialReason MapDenial(RouteDenialReason reason) => reason switch
    {
        RouteDenialReason.None => NavigationDenialReason.None,
        RouteDenialReason.SameNode => NavigationDenialReason.SameLocation,
        RouteDenialReason.UnknownNode => NavigationDenialReason.UnknownTarget,
        RouteDenialReason.TechLocked => NavigationDenialReason.TechLocked,
        RouteDenialReason.NoPath => NavigationDenialReason.NoPath,
        RouteDenialReason.RangeExceeded => NavigationDenialReason.RangeExceeded,
        RouteDenialReason.FuelInsufficient => NavigationDenialReason.NoFuel,
        RouteDenialReason.TimeExceeded => NavigationDenialReason.TimeExceeded,
        RouteDenialReason.RiskTooHigh => NavigationDenialReason.RiskTooHigh,
        _ => NavigationDenialReason.InvalidTarget,
    };

    private static JumpTech RequiredTechFor(UniverseMapModel map, UniverseNode from, UniverseNode to)
    {
        UniverseRouteScope scope = map.GetScope(from, to);
        return UniverseRouteRules.RequiredTechFor(scope);
    }

    private static string? ResolveShipNodeId(UniverseMapModel map, MapTravelOrder order)
    {
        if (!string.IsNullOrWhiteSpace(order.ShipNodeId) && map.GetNode(order.ShipNodeId) is not null)
        {
            return order.ShipNodeId;
        }

        if (order.GalaxyIndex >= 0 && order.SystemIndex >= 0 && order.GalaxyIndex < UniverseMapConfig.GalaxyCount)
        {
            string id = NavigationTarget.SystemNodeId(order.GalaxyIndex, order.SystemIndex);
            if (map.GetNode(id) is not null)
            {
                return id;
            }
        }

        return null;
    }

    private static bool HasCurrentFuel(MapTravelOrder order)
        => !double.IsNaN(order.CurrentFuel) && !double.IsInfinity(order.CurrentFuel) && order.CurrentFuel >= 0.0;

    private static double OrderDistance(Vector3D from, Vector3D to)
    {
        double dx = to.X - from.X;
        double dy = to.Y - from.Y;
        double dz = to.Z - from.Z;
        return Math.Sqrt((dx * dx) + (dy * dy) + (dz * dz));
    }

    private static int ParseAttractorSigned(string id)
    {
        return AttractorIndex.TryParse(id, out AttractorIndex index) ? index.Signed : 0;
    }
}
