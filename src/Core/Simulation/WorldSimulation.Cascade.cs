using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Simulation.Missions;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Physics;

namespace DarkSpace.Core.Simulation;

/// <summary>
/// Внутрисистемный гиперпривод «Каскадёр»: зарядка 3.5 с (отменяемая), затем 3 быстрые стадии
/// каскадного транзита по безопасной траектории на высоте <see cref="CascadeTransitAltitude"/> AU
/// с непрерывной свип-проверкой столкновений, прибытие на безопасную оболочку у выбранной
/// планеты/станции с обнулением относительной скорости в локальном фрейме цели и кулдаун 10 с.
/// </summary>
public sealed partial class WorldSimulation
{
    /// <summary>Длительность зарядки «Каскадёра», игровые секунды.</summary>
    public const double CascadeChargeSeconds = 3.5;

    /// <summary>Число стадий каскадного транзита.</summary>
    public const int CascadeStageCount = 3;

    /// <summary>Длительность одной стадии транзита, игровые секунды (3 × 0.2 = 0.6 с).</summary>
    public const double CascadeStageDurationSeconds = 0.2;

    /// <summary>Кулдаун после завершения прыжка, игровые секунды.</summary>
    public const double CascadeCooldownSeconds = 10.0;

    /// <summary>Базовая стоимость прыжка «Каскадёра», масса топлива.</summary>
    public const double CascadeFuelBaseCost = 0.25;

    /// <summary>Стоимость прыжка на единицу расстояния до оболочки прибытия, масса/а.е.</summary>
    public const double CascadeFuelCostPerAu = 0.05;

    /// <summary>Стоимость каждой стадии транзита, масса/стадия.</summary>
    public const double CascadeFuelCostPerStage = 0.15;

    /// <summary>Минимальный зазор до поверхности любого тела/звезды/станции для запуска зарядки (масс-лок), AU.</summary>
    public const double CascadeMassLockClearance = 0.05;

    /// <summary>Высота транзитных стадий 1–2 над эклиптикой, AU (выше всех орбит 40·1.2 = 48 AU и их z-размаха).</summary>
    public const double CascadeTransitAltitude = 64.0;

    /// <summary>Минимальный зазор безопасной оболочки прибытия до поверхностей тел, AU (150 км).</summary>
    private const double CascadeShellSafetyMargin = 1.0e-6;

    private CascadeDrivePhase _cascadePhase = CascadeDrivePhase.Idle;
    private string _cascadeReason = string.Empty;
    private double _cascadeChargeElapsed;
    private double _cascadeStageElapsed;
    private double _cascadeCooldownRemaining;
    private double _cascadeFuelCost;
    private NavigationTargetKind _cascadeTargetKind = NavigationTargetKind.None;
    private int _cascadeTargetBodyIndex = -1;
    private int _cascadeSourceTargetIndex = -1;
    private int _cascadeArrivalFrameBody = -1;

    private Vector3D _cascadeStageStartPos = Vector3D.Zero;
    private Vector3D _cascadeStageEndPos = Vector3D.Zero;
    private Vector3D _cascadeArrivalPosition = Vector3D.Zero;
    private Vector3D _cascadeShellDirection = ShipAxes.Up;
    private double _cascadeShellStandoff;

    /// <summary>Текущая фаза «Каскадёра».</summary>
    public CascadeDrivePhase CascadePhase => _cascadePhase;

    /// <summary>Остаток кулдауна «Каскадёра», с.</summary>
    public double CascadeCooldownRemaining => _cascadeCooldownRemaining;

    /// <summary>Текущий/последний режим скорости (Impulse / Supercruise / Cascade).</summary>
    public FlightSpeedMode SpeedMode => _cascadePhase is CascadeDrivePhase.Charging
        or CascadeDrivePhase.Stage1 or CascadeDrivePhase.Stage2 or CascadeDrivePhase.Stage3
        ? FlightSpeedMode.Cascade
        : SupercruiseActive ? FlightSpeedMode.Supercruise : FlightSpeedMode.Impulse;

    /// <summary>Идёт ли зарядка или каскадный транзит (в это время обычные полётные команды заблокированы).</summary>
    public bool CascadeBusy => _cascadePhase is CascadeDrivePhase.Charging
        or CascadeDrivePhase.Stage1 or CascadeDrivePhase.Stage2 or CascadeDrivePhase.Stage3;

    /// <summary>Стоимость прыжка «Каскадёра» для расстояния до оболочки прибытия (масса топлива).</summary>
    /// <param name="distanceAu">Расстояние от корабля до точки прибытия на оболочке, AU.</param>
    public static double CascadeFuelCost(double distanceAu)
        => CascadeFuelBaseCost
            + (CascadeFuelCostPerAu * Math.Max(0.0, distanceAu))
            + (CascadeFuelCostPerStage * CascadeStageCount);

    private bool IsCascadeInTransit => _cascadePhase is CascadeDrivePhase.Stage1
        or CascadeDrivePhase.Stage2 or CascadeDrivePhase.Stage3;

    private void ApplyCascadeDrive(SetCascadeDriveCommand command)
    {
        if (!command.Engage)
        {
            if (_cascadePhase == CascadeDrivePhase.Charging)
            {
                CancelCascade("cancelled", NoticeKind.Info);
            }
            else if (IsCascadeInTransit)
            {
                AddNotice(NoticeKind.Warning, "cascade-denied", "«Каскадёр»: прыжок уже выполняется, отмена невозможна.");
            }

            return;
        }

        if (_cascadePhase == CascadeDrivePhase.Charging)
        {
            return;
        }

        if (IsCascadeInTransit)
        {
            return;
        }

        if (_cascadePhase == CascadeDrivePhase.Cooldown && _cascadeCooldownRemaining > 1.0e-9)
        {
            DenyCascade(
                "cooldown",
                "«Каскадёр» остывает: осталось " + InvariantText.Number(_cascadeCooldownRemaining) + " с.");
            return;
        }

        if (Destroyed)
        {
            DenyCascade("destroyed", "корабль уничтожен.");
            return;
        }

        if (LandingPhase != LandingPhase.None)
        {
            DenyCascade("landing", "«Каскадёр» недоступен в посадке, на поверхности или на взлёте.");
            return;
        }

        if (DockedStation || DockedBodyIndex >= 0)
        {
            DenyCascade("docked", "«Каскадёр» недоступен в доке или на поверхности.");
            return;
        }

        if (_flightMode != FlightMode.EliteAligned)
        {
            DenyCascade("flight-mode", "«Каскадёр» работает только в ClassicElite.");
            return;
        }

        NavigationTargetKind kind = SelectedTargetKind();
        if (kind == NavigationTargetKind.None)
        {
            DenyCascade("no-target", "выберите цель (планету или станцию).");
            return;
        }

        int targetBody = kind == NavigationTargetKind.Body ? TargetBodyIndex : -1;
        double clearance = MinimumSurfaceClearance();
        if (clearance < CascadeMassLockClearance)
        {
            DenyCascade(
                "mass-lock",
                "гравитационный масс-лок: до ближайшей поверхности "
                + InvariantText.SmallDistance(clearance) + " а.е., нужно не меньше "
                + InvariantText.SmallDistance(CascadeMassLockClearance) + " а.е.");
            return;
        }

        double plannedEndTime = SimTime + CascadeChargeSeconds + (CascadeStageCount * CascadeStageDurationSeconds);
        if (!TryPlanCascadeArrival(kind, targetBody, plannedEndTime, out Vector3D arrival, out _, out _, out _))
        {
            DenyCascade("no-safe-shell", "не найдена безопасная оболочка прибытия у цели.");
            return;
        }

        double distance = (arrival - _position).Length;
        double cost = CascadeFuelCost(distance);
        _cascadeFuelCost = cost;
        _cascadeTargetKind = kind;
        _cascadeTargetBodyIndex = targetBody;
        if (Fuel + 1.0e-9 < cost)
        {
            _cascadeReason = "insufficient-fuel";
            _cascadePhase = CascadeDrivePhase.Idle;
            AddNotice(
                NoticeKind.Warning,
                "cascade-denied",
                "«Каскадёр»: недостаточно топлива. Нужно " + InvariantText.Number(cost)
                + " ед., есть " + InvariantText.Number(Fuel) + ".");
            return;
        }

        if (SupercruiseActive)
        {
            DisengageSupercruiseInternal();
        }

        _cascadePhase = CascadeDrivePhase.Charging;
        _cascadeReason = "charging";
        _cascadeChargeElapsed = 0.0;
        _cascadeStageElapsed = 0.0;
        _cascadeSourceTargetIndex = TargetBodyIndex;
        _thrustCommand = Vector3D.Zero;
        _rotationCommand = Vector3D.Zero;
        _autoNavLimiterBypass = false;
        AddNotice(
            NoticeKind.Info,
            "cascade-charging",
            "«Каскадёр»: зарядка " + InvariantText.Number(CascadeChargeSeconds) + " с. Цель — «"
            + NavigationTargetName(kind, targetBody) + "», цена " + InvariantText.Number(cost)
            + " ед. топлива. J — отмена.");
    }

    private void DenyCascade(string reason, string detail)
    {
        _cascadeReason = reason;
        AddNotice(NoticeKind.Warning, "cascade-denied", "«Каскадёр» недоступен: " + detail);
    }

    private void CancelCascade(string reason, NoticeKind kind)
    {
        if (_cascadePhase != CascadeDrivePhase.Charging)
        {
            return;
        }

        _cascadePhase = CascadeDrivePhase.Idle;
        _cascadeReason = reason;
        _cascadeChargeElapsed = 0.0;
        _cascadeStageElapsed = 0.0;
        _cascadeFuelCost = 0.0;
        _cascadeTargetKind = NavigationTargetKind.None;
        _cascadeTargetBodyIndex = -1;
        _cascadeArrivalFrameBody = -1;
        AddNotice(kind, "cascade-cancelled", "Зарядка «Каскадёра» отменена" + CascadeCancelSuffix(reason) + ".");
    }

    private static string CascadeCancelSuffix(string reason) => reason switch
    {
        "cancelled" => " игроком (топливо не потрачено)",
        "target-changed" => ": цель изменена",
        "dock-command" => ": команда стыковки/посадки",
        "mass-lock" => ": вход в зону масс-лока",
        "jump" => ": межгалактический прыжок",
        "system-changed" => ": смена системы",
        _ => ": " + reason,
    };

    private void ResetCascadeDrive(string reason = "")
    {
        _cascadePhase = CascadeDrivePhase.Idle;
        _cascadeReason = reason;
        _cascadeChargeElapsed = 0.0;
        _cascadeStageElapsed = 0.0;
        _cascadeCooldownRemaining = 0.0;
        _cascadeFuelCost = 0.0;
        _cascadeTargetKind = NavigationTargetKind.None;
        _cascadeTargetBodyIndex = -1;
        _cascadeSourceTargetIndex = -1;
        _cascadeArrivalFrameBody = -1;
        _cascadeShellStandoff = 0.0;
        _cascadeShellDirection = ShipAxes.Up;
        _cascadeStageStartPos = Vector3D.Zero;
        _cascadeStageEndPos = Vector3D.Zero;
        _cascadeArrivalPosition = Vector3D.Zero;
    }

    private void UpdateCascadeDrivePrePhysics(double deltaSeconds)
    {
        if (_cascadePhase == CascadeDrivePhase.Cooldown)
        {
            _cascadeCooldownRemaining = Math.Max(0.0, _cascadeCooldownRemaining - deltaSeconds);
            if (_cascadeCooldownRemaining <= 1.0e-12)
            {
                _cascadeCooldownRemaining = 0.0;
                _cascadePhase = CascadeDrivePhase.Idle;
                _cascadeReason = string.Empty;
                _cascadeFuelCost = 0.0;
                _cascadeTargetKind = NavigationTargetKind.None;
                _cascadeTargetBodyIndex = -1;
            }

            return;
        }

        if (_cascadePhase != CascadeDrivePhase.Charging)
        {
            return;
        }

        _thrustCommand = Vector3D.Zero;
        _rotationCommand = Vector3D.Zero;
        if (Destroyed)
        {
            ResetCascadeDrive("destroyed");
            return;
        }

        if (LandingPhase != LandingPhase.None || DockedStation || DockedBodyIndex >= 0)
        {
            CancelCascade("cancelled", NoticeKind.Warning);
            return;
        }

        if (MinimumSurfaceClearance() < CascadeMassLockClearance)
        {
            CancelCascade("mass-lock", NoticeKind.Warning);
            return;
        }

        _cascadeChargeElapsed += deltaSeconds;
        if (_cascadeChargeElapsed + 1.0e-12 >= CascadeChargeSeconds)
        {
            _cascadeChargeElapsed = CascadeChargeSeconds;
            StartCascadeJump();
        }
    }

    private void StartCascadeJump()
    {
        if (Fuel + 1.0e-9 < _cascadeFuelCost)
        {
            CascadeJumpFailed("insufficient-fuel", "недостаточно топлива для прыжка.");
            return;
        }

        double tEnd = SimTime + (CascadeStageCount * CascadeStageDurationSeconds);
        if (!TryPlanCascadeArrival(
                _cascadeTargetKind,
                _cascadeTargetBodyIndex,
                tEnd,
                out Vector3D arrival,
                out Vector3D shellDirection,
                out double standoff,
                out int frameBody))
        {
            CascadeJumpFailed("no-safe-shell", "не найдена безопасная оболочка прибытия у цели.");
            return;
        }

        Fuel = Math.Max(0.0, Fuel - _cascadeFuelCost);
        ResetLocalFrame();
        _cascadeArrivalPosition = arrival;
        _cascadeShellDirection = shellDirection;
        _cascadeShellStandoff = standoff;
        _cascadeArrivalFrameBody = frameBody;

        Vector3D waypoint1 = new(_position.X, _position.Y, CascadeTransitAltitude);
        Vector3D waypoint2 = new(arrival.X, arrival.Y, CascadeTransitAltitude);
        _cascadeStageStartPos = _position;
        _cascadeStageEndPos = waypoint1;
        _cascadeStageElapsed = 0.0;
        _cascadePhase = CascadeDrivePhase.Stage1;
        _cascadeReason = "jump";
        _thrustCommand = Vector3D.Zero;
        _rotationCommand = Vector3D.Zero;
        _gForce = Vector3D.Zero;
        _stageWaypoints = (waypoint1, waypoint2);
        AddNotice(
            NoticeKind.Info,
            "cascade-jump",
            "«Каскадёр»: каскад 1/3 — прыжок к цели «"
            + NavigationTargetName(_cascadeTargetKind, _cascadeTargetBodyIndex) + "».");
    }

    private (Vector3D Waypoint1, Vector3D Waypoint2) _stageWaypoints;

    private void CascadeJumpFailed(string reason, string detail)
    {
        ResetCascadeDrive(reason);
        AddNotice(NoticeKind.Warning, "cascade-denied", "«Каскадёр»: " + detail);
    }

    private void AdvanceCascadeTransit(double deltaSeconds)
    {
        double remaining = deltaSeconds;
        double consumed = 0.0;
        while (remaining > 1.0e-12 && IsCascadeInTransit)
        {
            double stageDuration = CascadeStageDurationSeconds;
            double leftInStage = stageDuration - _cascadeStageElapsed;
            double step = Math.Min(remaining, Math.Max(0.0, leftInStage));
            double progress0 = Math.Clamp(_cascadeStageElapsed / stageDuration, 0.0, 1.0);
            double progress1 = Math.Clamp((_cascadeStageElapsed + step) / stageDuration, 0.0, 1.0);
            Vector3D oldPosition = _cascadeStageStartPos + ((_cascadeStageEndPos - _cascadeStageStartPos) * progress0);
            Vector3D newPosition = _cascadeStageStartPos + ((_cascadeStageEndPos - _cascadeStageStartPos) * progress1);
            double t0 = SimTime + consumed;
            double t1 = t0 + step;

            if (step > 1.0e-15)
            {
                Vector3D shipVelocity = (newPosition - oldPosition) * (1.0 / step);
                Contact contact = CollisionSystem.FindEarliest(
                    SystemModel,
                    oldPosition,
                    newPosition,
                    shipVelocity,
                    t0,
                    t1);
                if (contact.Kind != ContactKind.None)
                {
                    // Маршрут не должен пересекать тела; если свип всё же нашёл контакт —
                    // не туннелируем: остаёмся в последней безопасной точке и прерываем прыжок.
                    ResetLocalFrame();
                    _position = oldPosition;
                    _velocity = Vector3D.Zero;
                    _speed = 0.0;
                    _angularVelocity = Vector3D.Zero;
                    _gForce = Vector3D.Zero;
                    _thrustCommand = Vector3D.Zero;
                    _rotationCommand = Vector3D.Zero;
                    ResetCascadeDrive("blocked");
                    AddNotice(
                        NoticeKind.Warning,
                        "cascade-denied",
                        "«Каскадёр»: маршрут заблокирован телом, прыжок прерван в безопасной точке.");
                    return;
                }

                _position = newPosition;
                _velocity = shipVelocity;
                _speed = shipVelocity.Length;
                _cascadeStageElapsed += step;
                remaining -= step;
                consumed += step;
            }
            else
            {
                _cascadeStageElapsed += step;
                remaining -= step;
                consumed += step;
            }

            if (_cascadeStageElapsed >= stageDuration - 1.0e-12)
            {
                _cascadeStageElapsed = stageDuration;
                if (_cascadePhase == CascadeDrivePhase.Stage1)
                {
                    _position = _cascadeStageEndPos;
                    _cascadeStageStartPos = _stageWaypoints.Waypoint1;
                    _cascadeStageEndPos = _stageWaypoints.Waypoint2;
                    _cascadePhase = CascadeDrivePhase.Stage2;
                    _cascadeStageElapsed = 0.0;
                }
                else if (_cascadePhase == CascadeDrivePhase.Stage2)
                {
                    _position = _cascadeStageEndPos;
                    _cascadeStageStartPos = _stageWaypoints.Waypoint2;
                    _cascadeStageEndPos = _cascadeArrivalPosition;
                    _cascadePhase = CascadeDrivePhase.Stage3;
                    _cascadeStageElapsed = 0.0;
                }
                else
                {
                    // Прибытие фиксируем на конец тика (Advance затем увеличит SimTime на deltaSeconds),
                    // чтобы точка оболочки совпадала с положением движущейся цели в снимке.
                    CompleteCascadeJump(SimTime + deltaSeconds);
                    return;
                }
            }
        }
    }

    private void CompleteCascadeJump(double completionTime)
    {
        if (!TryResolveNavigationTarget(
                _cascadeTargetKind,
                _cascadeTargetBodyIndex,
                completionTime,
                out Vector3D targetPosition,
                out _,
                out _,
                out _))
        {
            ResetCascadeDrive("target-invalid");
            return;
        }

        // Пересчитываем оболочку прибытия по фактическому положению движущейся цели на момент
        // завершения прыжка: направление и точка стоянки не должны быть устаревшими (особенно
        // для станции на орбите вокруг планеты-хозяина).
        if (!TryPlanCascadeArrival(
                _cascadeTargetKind,
                _cascadeTargetBodyIndex,
                completionTime,
                out Vector3D shellPosition,
                out Vector3D shellDirection,
                out double standoff,
                out int frameBody))
        {
            ResetCascadeDrive("no-safe-shell");
            return;
        }

        _cascadeArrivalPosition = shellPosition;
        _cascadeShellDirection = shellDirection;
        _cascadeShellStandoff = standoff;
        _cascadeArrivalFrameBody = frameBody;
        if (frameBody >= 0 && frameBody < SystemModel.BodyCount)
        {
            _frameBodyIndex = frameBody;
            _frameOffset = shellPosition - SystemModel.BodyPosition(frameBody, completionTime);
        }
        else
        {
            ResetLocalFrame();
        }

        _position = shellPosition;
        _velocity = Vector3D.Zero;
        _speed = 0.0;
        _supercruiseSpeed = 0.0;
        SupercruiseActive = false;
        _angularVelocity = Vector3D.Zero;
        _gForce = Vector3D.Zero;
        _thrustCommand = Vector3D.Zero;
        _rotationCommand = Vector3D.Zero;
        _orientation = LookRotation(targetPosition - shellPosition, ShipAxes.Up);
        _cascadePhase = CascadeDrivePhase.Cooldown;
        _cascadeReason = "arrived";
        _cascadeCooldownRemaining = CascadeCooldownSeconds;
        _cascadeChargeElapsed = 0.0;
        _cascadeStageElapsed = 0.0;
        _autoNavLimiterBypass = false;
        AddNotice(
            NoticeKind.Success,
            "cascade-arrived",
            "«Каскадёр»: прибытие к цели «"
            + NavigationTargetName(_cascadeTargetKind, _cascadeTargetBodyIndex)
            + "». Кулдаун " + InvariantText.Number(CascadeCooldownSeconds) + " с.");
    }

    private bool TryPlanCascadeArrival(
        NavigationTargetKind kind,
        int bodyIndex,
        double timeSeconds,
        out Vector3D arrival,
        out Vector3D shellDirection,
        out double standoff,
        out int frameBody)
    {
        arrival = Vector3D.Zero;
        shellDirection = ShipAxes.Up;
        standoff = 0.0;
        frameBody = -1;
        if (!TryResolveNavigationTarget(kind, bodyIndex, timeSeconds, out Vector3D targetPos, out _, out double resolvedStandoff, out int resolvedFrame))
        {
            return false;
        }

        standoff = resolvedStandoff;
        frameBody = resolvedFrame;
        Vector3D baseDirection;
        if (kind == NavigationTargetKind.Station && SystemModel.Station is { } station)
        {
            Vector3D hostPos = SystemModel.BodyPosition(station.HostBodyIndex, timeSeconds);
            baseDirection = targetPos - hostPos;
            if (baseDirection.Length <= 1.0e-12)
            {
                baseDirection = ShipAxes.Up;
            }
        }
        else
        {
            baseDirection = targetPos.Length > 1.0e-12 ? targetPos : ShipAxes.Up;
        }

        baseDirection = baseDirection.Normalized();
        Vector3D[] candidates =
        {
            baseDirection,
            (baseDirection + (ShipAxes.Up * 0.5)).Normalized(),
            ShipAxes.Up,
            new Vector3D(0.0, 0.0, -1.0),
            new Vector3D(1.0, 0.0, 0.0),
            new Vector3D(-1.0, 0.0, 0.0),
            new Vector3D(0.0, 1.0, 0.0),
            new Vector3D(0.0, -1.0, 0.0),
        };
        foreach (Vector3D direction in candidates)
        {
            if (direction.Length <= 1.0e-9)
            {
                continue;
            }

            Vector3D candidate = targetPos + (direction.Normalized() * standoff);
            if (IsSafePoint(candidate, timeSeconds, CascadeShellSafetyMargin))
            {
                arrival = candidate;
                shellDirection = direction.Normalized();
                return true;
            }
        }

        return false;
    }

    private double MinimumSurfaceClearance()
    {
        double minimum = _position.Length - SystemModel.StarRadius;
        for (int i = 0; i < SystemModel.BodyCount; i++)
        {
            double clearance = SystemModel.DistanceToBody(i, _position, SimTime) - SystemModel.BodyRadius(i);
            if (clearance < minimum)
            {
                minimum = clearance;
            }
        }

        if (SystemModel.HasStation)
        {
            double clearance = SystemModel.DistanceToStation(_position, SimTime) - SystemModel.StationRadius;
            if (clearance < minimum)
            {
                minimum = clearance;
            }
        }

        return minimum;
    }

    private static bool IsSafePoint(Vector3D point, StarSystemModel model, double timeSeconds, double margin)
    {
        if (point.Length <= model.StarRadius + margin)
        {
            return false;
        }

        for (int i = 0; i < model.BodyCount; i++)
        {
            if (model.DistanceToBody(i, point, timeSeconds) <= model.BodyRadius(i) + margin)
            {
                return false;
            }
        }

        if (model.HasStation && model.DistanceToStation(point, timeSeconds) <= model.StationRadius + margin)
        {
            return false;
        }

        return true;
    }

    private bool IsSafePoint(Vector3D point, double timeSeconds, double margin)
        => IsSafePoint(point, SystemModel, timeSeconds, margin);

    private CascadeDriveSnapshot CaptureCascadeDriveSnapshot()
    {
        double chargeProgress = _cascadePhase == CascadeDrivePhase.Charging
            ? Math.Clamp(_cascadeChargeElapsed / CascadeChargeSeconds, 0.0, 1.0)
            : 0.0;
        int stage = _cascadePhase switch
        {
            CascadeDrivePhase.Stage1 => 1,
            CascadeDrivePhase.Stage2 => 2,
            CascadeDrivePhase.Stage3 => 3,
            _ => 0,
        };
        double stageProgress = stage > 0
            ? Math.Clamp(_cascadeStageElapsed / CascadeStageDurationSeconds, 0.0, 1.0)
            : 0.0;
        return new CascadeDriveSnapshot(
            _cascadePhase,
            chargeProgress,
            stage,
            stageProgress,
            _cascadeCooldownRemaining,
            CascadeCooldownSeconds,
            _cascadeTargetKind,
            _cascadeTargetBodyIndex,
            _cascadeFuelCost,
            _cascadeReason);
    }
}
