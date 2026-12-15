using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Simulation.Missions;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Physics;

namespace DarkSpace.Core.Simulation;

/// <summary>
/// Детерминированная автонавигация к выбранной цели (планете или станции): разворот/выход из
/// тормозного конверта, автовключение суперкруиза с экономичным крейсерским ходом, торможение
/// к точке выхода, импульсный подход по тормозному профилю и остановка в безопасной точке стоянки
/// с нулевой относительной скоростью. Управляет только внутренними командами тяги/вращения ядра.
/// </summary>
public sealed partial class WorldSimulation
{
    /// <summary>Резерв топлива, который автонавигация обязана оставить после прибытия (масса; достаточно для торможения с MaxSpeed).</summary>
    public const double AutoNavFuelReserve = 2.0;

    /// <summary>Максимальная импульсная скорость подхода автонавигации, AU/с (экономичный подход).</summary>
    public const double AutoNavApproachSpeed = 0.006;

    /// <summary>Максимальная скорость выхода из тормозного конверта на импульсе (экономичный разгон), AU/с.</summary>
    public const double AutoNavDepartSpeed = 0.01;

    /// <summary>Запас к тормозному ускорению профиля подхода (0.8 — останавливаемся раньше точки стоянки).</summary>
    public const double AutoNavBrakeMargin = 0.8;

    /// <summary>Запас к тормозному ускорению суперкруиза при выходе (0.5 — тормозим заранее, без проскока).</summary>
    public const double AutoNavSupercruiseBrakeMargin = 0.5;

    /// <summary>Запас дистанции выхода из суперкруиза за нормальный тормозной конверт c_norm (AU).</summary>
    public const double AutoNavSupercruiseExitMargin = 0.02;

    /// <summary>Допуск относительной скорости для фиксации прибытия, AU/с.</summary>
    public const double AutoNavArrivalTolerance = 3.0e-5;

    /// <summary>Доля радиуса зоны захвата станции для точки стоянки автонавигации (0.8 · 0.05 = 0.04 AU).</summary>
    public const double AutoNavStationStandoffFraction = 0.8;

    /// <summary>Минимальный запас топлива сверх оценки, доля (15 %).</summary>
    public const double AutoNavFuelSafetyFactor = 1.15;

    /// <summary>Высота обходной точки суперкруиза над эклиптикой (выше z-размаха всех орбит), AU.</summary>
    public const double AutoNavDetourAltitude = 8.0;

    /// <summary>Множитель радиуса локального фрейма для точки захода «в хвост» (вне фрейма прибытия).</summary>
    public const double AutoNavGateFrameFactor = 4.0;

    /// <summary>Коэффициент наведения автопилота (совпадает с законом наведения тестового автопилота M0).</summary>
    private const double AutoNavSteerGain = 14.0;

    /// <summary>Порог малости управляющей разницы скорости при импульсном управлении, AU/с.</summary>
    private const double AutoNavSpeedDeadband = 1.0e-6;

    /// <summary>Порог выключения газа в суперкруизе (чтобы не жечь топливо на шум), AU/с.</summary>
    private const double AutoNavSupercruiseDeadband = 0.002;

    private bool _autoNavActive;
    private AutoNavPhase _autoNavPhase = AutoNavPhase.Idle;
    private string _autoNavReason = string.Empty;
    private NavigationTargetKind _autoNavTargetKind = NavigationTargetKind.None;
    private int _autoNavTargetBodyIndex = -1;
    private double _autoNavStartDistance;
    private double _autoNavDistance;
    private double _autoNavProgress;
    private double _autoNavEta;
    private double _autoNavFuelRequired;
    private bool _autoNavFuelSufficient = true;

    /// <summary>Временно отключает мягкий лимитер подлёта на импульсном подходе (автопилот сам держит тормозной профиль).</summary>
    private bool _autoNavLimiterBypass;

    // Обход препятствия в суперкруизе (автосброс у звезды/планеты на маршруте).
    private bool _autoNavDetourActive;
    private Vector3D _autoNavDetourPoint;

    // Стадийность импульсного подхода: 0 — маневрирование к точке захода/«хвосту»,
    // 1 — боковая обходная точка, 2 — терминальный заход на цель.
    private int _autoNavApproachStage;
    private bool _autoNavSideActive;
    private Vector3D _autoNavSideDirection;

    /// <summary>Активна ли автонавигация в данный момент.</summary>
    public bool AutoNavActive => _autoNavActive;

    /// <summary>Текущая фаза автонавигации.</summary>
    public AutoNavPhase AutoNavPhase => _autoNavPhase;

    /// <summary>Оценка топлива, необходимого автонавигации на оставшийся путь (с резервом), масса.</summary>
    public double AutoNavFuelRequired => _autoNavFuelRequired;

    /// <summary>Текущая точка стоянки автонавигации у планеты (центр-дистанция, AU): min(40R, 0.5·LocalFrameRadius).</summary>
    /// <param name="model">Модель системы.</param>
    /// <param name="bodyIndex">Индекс планеты.</param>
    public static double AutoNavPlanetStandoff(StarSystemModel model, int bodyIndex)
    {
        ArgumentNullException.ThrowIfNull(model);
        double approach = model.LandingApproachRadius(bodyIndex);
        double halfFrame = 0.5 * model.LocalFrameRadius(bodyIndex);
        return Math.Min(approach, halfFrame);
    }

    /// <summary>
    /// Точка стоянки автонавигации у станции, AU: min(0.8·StationCaptureRadius, 0.5·LocalFrameRadius(host)).
    /// Гарантированно внутри зоны guided capture (0.05 AU) и локального фрейма планеты-хозяина.
    /// </summary>
    /// <param name="model">Модель системы.</param>
    public static double AutoNavStationStandoff(StarSystemModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        if (model.Station is not { } station)
        {
            return AutoNavStationStandoffFraction * model.StationCaptureRadius;
        }

        return Math.Min(
            AutoNavStationStandoffFraction * model.StationCaptureRadius,
            0.5 * model.LocalFrameRadius(station.HostBodyIndex));
    }

    /// <summary>Возвращает тип выбранной цели по текущему <see cref="TargetBodyIndex"/>.</summary>
    private NavigationTargetKind SelectedTargetKind()
    {
        if (TargetBodyIndex == StationTargetIndex && SystemModel.HasStation)
        {
            return NavigationTargetKind.Station;
        }

        return TargetBodyIndex >= 0 && TargetBodyIndex < SystemModel.BodyCount
            ? NavigationTargetKind.Body
            : NavigationTargetKind.None;
    }

    private bool TryResolveNavigationTarget(
        NavigationTargetKind kind,
        int bodyIndex,
        double timeSeconds,
        out Vector3D position,
        out Vector3D velocity,
        out double standoff,
        out int arrivalFrameBody)
    {
        if (kind == NavigationTargetKind.Body && bodyIndex >= 0 && bodyIndex < SystemModel.BodyCount)
        {
            position = SystemModel.BodyPosition(bodyIndex, timeSeconds);
            velocity = SystemModel.BodyVelocity(bodyIndex, timeSeconds);
            standoff = AutoNavPlanetStandoff(SystemModel, bodyIndex);
            arrivalFrameBody = bodyIndex;
            return true;
        }

        if (kind == NavigationTargetKind.Station && SystemModel.Station is { } station)
        {
            position = SystemModel.StationPosition(timeSeconds);
            velocity = SystemModel.StationVelocity(timeSeconds);
            standoff = AutoNavStationStandoff(SystemModel);
            arrivalFrameBody = station.HostBodyIndex;
            return true;
        }

        position = Vector3D.Zero;
        velocity = Vector3D.Zero;
        standoff = 0.0;
        arrivalFrameBody = -1;
        return false;
    }

    /// <summary>Скорость фрейма прибытия в инерциальной системе (AU/с); для планеты — скорость планеты.</summary>
    private double AutoNavArrivalFrameSpeed(int arrivalFrameBody)
        => arrivalFrameBody >= 0 && arrivalFrameBody < SystemModel.BodyCount
            ? SystemModel.BodyVelocity(arrivalFrameBody, SimTime).Length
            : 0.0;

    /// <summary>
    /// Скорость цели относительно фрейма прибытия (AU/с): планета в собственном фрейме неподвижна,
    /// станция движется по орбите вокруг планеты-хозяина.
    /// </summary>
    private double AutoNavTargetFrameSpeed(NavigationTargetKind kind, Vector3D targetVelocity, int arrivalFrameBody)
    {
        if (kind != NavigationTargetKind.Station
            || arrivalFrameBody < 0
            || arrivalFrameBody >= SystemModel.BodyCount)
        {
            return 0.0;
        }

        return (targetVelocity - SystemModel.BodyVelocity(arrivalFrameBody, SimTime)).Length;
    }

    private string NavigationTargetName(NavigationTargetKind kind, int bodyIndex)
    {
        if (kind == NavigationTargetKind.Body && bodyIndex >= 0 && bodyIndex < SystemModel.BodyCount)
        {
            return SystemModel.Body(bodyIndex).Planet.Name;
        }

        if (kind == NavigationTargetKind.Station && SystemModel.HasStation)
        {
            return StationName;
        }

        return "—";
    }

    private void ApplyAutoNavigate(SetAutoNavigateCommand command)
    {
        if (!command.Engage)
        {
            if (_autoNavActive)
            {
                AbortAutoNav("cancelled", NoticeKind.Info, addNotice: true);
            }

            return;
        }

        if (_autoNavActive)
        {
            return;
        }

        if (Destroyed)
        {
            DenyAutoNav("destroyed", "корабль уничтожен");
            return;
        }

        if (DockedStation || DockedBodyIndex >= 0 || LandingPhase != LandingPhase.None)
        {
            string code = LandingPhase != LandingPhase.None ? "landing" : "docked";
            DenyAutoNav(code, "корабль в доке/на поверхности/в посадке — сначала отстыкуйтесь или взлетите");
            return;
        }

        if (_flightMode != FlightMode.EliteAligned)
        {
            DenyAutoNav("flight-mode", "автонавигация работает только в ClassicElite");
            return;
        }

        if (CascadeBusy)
        {
            DenyAutoNav("cascade-active", "«Каскадёр» заряжается или выполняет прыжок");
            return;
        }

        NavigationTargetKind kind = SelectedTargetKind();
        if (kind == NavigationTargetKind.None)
        {
            DenyAutoNav("no-target", "цель не выбрана (T — планета, станция — SetTargetCommand со StationTargetIndex)");
            return;
        }

        NavigationTargetKind firstKind = kind;
        int firstBody = kind == NavigationTargetKind.Body ? TargetBodyIndex : -1;
        if (!TryResolveNavigationTarget(
                kind,
                firstBody,
                SimTime,
                out Vector3D targetPos,
                out Vector3D targetVel,
                out double standoff,
                out int arrivalFrameBody))
        {
            DenyAutoNav("no-target", "цель недоступна");
            return;
        }

        double distance = (targetPos - _position).Length;
        // Проверяем не мировую скорость цели (у планеты на тесной орбите она может быть
        // больше импульсного предела, хотя корабль летит внутри её локального фрейма, где
        // скорость относительная), а скорости, которые реально должен выдержать корабль:
        // скорость фрейма прибытия и относительную скорость станции в этом фрейме.
        double frameSpeed = AutoNavArrivalFrameSpeed(arrivalFrameBody);
        double targetRelSpeed = AutoNavTargetFrameSpeed(kind, targetVel, arrivalFrameBody);
        if (Math.Max(frameSpeed, targetRelSpeed) > _profile.MaxSpeed * 0.95)
        {
            DenyAutoNav("target-too-fast", "цель движется быстрее импульсного предела корабля");
            return;
        }

        double estimateTargetSpeed = frameSpeed + targetRelSpeed;
        double required = EstimateAutoNavFuel(distance, standoff, estimateTargetSpeed, kind, firstBody, useSupercruise: NeedsSupercruise(distance, standoff, kind, firstBody));
        if (Fuel + 1.0e-9 < required + AutoNavFuelReserve)
        {
            _autoNavTargetKind = firstKind;
            _autoNavTargetBodyIndex = firstBody;
            _autoNavDistance = distance;
            _autoNavProgress = 0.0;
            _autoNavEta = 0.0;
            _autoNavFuelRequired = required;
            _autoNavFuelSufficient = false;
            _autoNavReason = "insufficient-fuel";
            _autoNavPhase = AutoNavPhase.Denied;
            AddNotice(
                NoticeKind.Warning,
                "autonav-denied",
                "Автонавигация отклонена: недостаточно топлива. Нужно "
                + InvariantText.Number(required + AutoNavFuelReserve) + " ед. (включая резерв "
                + InvariantText.Number(AutoNavFuelReserve) + "), есть " + InvariantText.Number(Fuel) + ".");
            return;
        }

        _autoNavTargetKind = firstKind;
        _autoNavTargetBodyIndex = firstBody;
        _autoNavStartDistance = Math.Max(distance, standoff);
        _autoNavDistance = distance;
        _autoNavProgress = 0.0;
        _autoNavFuelRequired = required;
        _autoNavFuelSufficient = true;
        _autoNavReason = "engaged";
        _autoNavActive = true;
        _autoNavLimiterBypass = false;
        _autoNavDetourActive = false;
        _autoNavApproachStage = 0;
        _autoNavSideActive = false;

        double clearanceToTarget = distance - (kind == NavigationTargetKind.Station ? SystemModel.StationRadius : SystemModel.BodyRadius(TargetBodyIndex));
        bool far = clearanceToTarget > ExitClearance();
        if (far)
        {
            _autoNavPhase = SupercruiseActive ? AutoNavPhase.Cruise : AutoNavPhase.Align;
        }
        else
        {
            if (SupercruiseActive)
            {
                DisengageSupercruiseInternal();
            }

            _autoNavPhase = AutoNavPhase.Approach;
        }

        AddNotice(
            NoticeKind.Info,
            "autonav-engaged",
            "Автонавигация: цель — «" + NavigationTargetName(firstKind, firstBody) + "», дистанция "
            + InvariantText.Distance(distance) + " а.е., оценка топлива "
            + InvariantText.Number(required) + " ед. N — отмена.");
    }

    private void DenyAutoNav(string reason, string detail)
    {
        _autoNavActive = false;
        _autoNavPhase = AutoNavPhase.Denied;
        _autoNavReason = reason;
        _autoNavEta = 0.0;
        _autoNavLimiterBypass = false;
        AddNotice(NoticeKind.Warning, "autonav-denied", "Автонавигация недоступна: " + detail + ".");
    }

    private void AbortAutoNav(string reason, NoticeKind kind, bool addNotice = true)
    {
        _autoNavLimiterBypass = false;
        if (!_autoNavActive)
        {
            return;
        }

        _autoNavActive = false;
        _autoNavPhase = AutoNavPhase.Aborted;
        _autoNavReason = reason;
        _autoNavEta = 0.0;
        _autoNavDetourActive = false;
        _autoNavSideActive = false;
        _autoNavApproachStage = 0;
        _thrustCommand = Vector3D.Zero;
        _rotationCommand = Vector3D.Zero;
        if (addNotice)
        {
            AddNotice(kind, "autonav-aborted", "Автонавигация прервана: " + AutoNavReasonText(reason) + ".");
        }
    }

    private void ResetAutoNavState()
    {
        _autoNavActive = false;
        _autoNavPhase = AutoNavPhase.Idle;
        _autoNavReason = string.Empty;
        _autoNavTargetKind = NavigationTargetKind.None;
        _autoNavTargetBodyIndex = -1;
        _autoNavStartDistance = 0.0;
        _autoNavDistance = 0.0;
        _autoNavProgress = 0.0;
        _autoNavEta = 0.0;
        _autoNavFuelRequired = 0.0;
        _autoNavFuelSufficient = true;
        _autoNavLimiterBypass = false;
        _autoNavDetourActive = false;
        _autoNavDetourPoint = Vector3D.Zero;
        _autoNavApproachStage = 0;
        _autoNavSideActive = false;
        _autoNavSideDirection = Vector3D.Zero;
    }

    private static string AutoNavReasonText(string reason) => reason switch
    {
        "cancelled" => "отменена игроком",
        "manual-thrust" => "ручная тяга",
        "manual-rotation" => "ручное вращение",
        "manual-supercruise" => "ручное управление суперкруизом",
        "manual-cascade" => "ручное управление «Каскадёром»",
        "target-changed" => "смена цели",
        "target-invalid" => "цель потеряна",
        "docked" => "корабль состыкован",
        "dock-command" => "команда стыковки/посадки",
        "landing" => "посадка или взлёт",
        "destroyed" => "корабль уничтожен",
        "fuel-low" => "топливо на исходе — аварийное торможение",
        "fuel-empty" => "топливо закончилось",
        "system-changed" => "смена системы",
        "initialized" => "принудительная установка корабля",
        "cascade" => "запущен «Каскадёр»",
        "jump" => "межгалактический прыжок",
        "run-abandoned" => "смена прервана",
        _ => reason,
    };

    private double ExitClearance()
        => ScaleModelV2.BrakingEnvelopeClearance + AutoNavSupercruiseExitMargin;

    private bool NeedsSupercruise(double distance, double standoff, NavigationTargetKind kind, int bodyIndex)
    {
        double radius = kind == NavigationTargetKind.Body && bodyIndex >= 0 && bodyIndex < SystemModel.BodyCount
            ? SystemModel.BodyRadius(bodyIndex)
            : SystemModel.StationRadius;
        return distance - radius > ExitClearance();
    }

    private double EstimateAutoNavFuel(
        double distance,
        double standoff,
        double targetWorldSpeed,
        NavigationTargetKind kind,
        int bodyIndex,
        bool useSupercruise)
    {
        double remaining = Math.Max(0.0, distance - standoff);
        if (remaining <= 1.0e-12)
        {
            return 0.0;
        }

        double fuel = 0.0;
        if (useSupercruise)
        {
            // Разгон 0→1 и торможение 1→AutoNavApproachSpeed при a_sc = 4 AU/с² ≈ 0.5 с полного газа;
            // крейсерский ход на нулевом газе топлива не тратит. Запас 2.5 с на доводку и коррекции.
            fuel += SupercruiseFuelRate * 2.5;
        }
        else
        {
            fuel += SupercruiseFuelRate * 0.0;
        }

        double deltaV = (2.0 * AutoNavApproachSpeed) + targetWorldSpeed + 0.004;
        if (!useSupercruise)
        {
            deltaV += Math.Min(_speed, _profile.MaxSpeed);
        }

        double mass = _profile.DryMass + Fuel;
        double dvFuel = mass * (1.0 - Math.Exp(-deltaV / _profile.ExhaustVelocity));
        fuel += dvFuel * AutoNavFuelSafetyFactor;
        _ = kind;
        _ = bodyIndex;
        return fuel;
    }

    /// <summary>Обновляет состояние до шага физики: фазы, наведение и тягу автопилота.</summary>
    private void UpdateAutoNavigationPrePhysics(double deltaSeconds)
    {
        if (!_autoNavActive)
        {
            _autoNavLimiterBypass = false;
            return;
        }

        if (Destroyed)
        {
            AbortAutoNav("destroyed", NoticeKind.Warning, addNotice: true);
            return;
        }

        if (LandingPhase != LandingPhase.None)
        {
            AbortAutoNav("landing", NoticeKind.Warning, addNotice: true);
            return;
        }

        if (DockedStation || DockedBodyIndex >= 0)
        {
            AbortAutoNav("docked", NoticeKind.Warning, addNotice: true);
            return;
        }

        if (!TryResolveNavigationTarget(
                _autoNavTargetKind,
                _autoNavTargetBodyIndex,
                SimTime,
                out Vector3D targetPos,
                out Vector3D targetVel,
                out double standoff,
                out int arrivalFrameBody))
        {
            AbortAutoNav("target-invalid", NoticeKind.Warning, addNotice: true);
            return;
        }

        double distance = (targetPos - _position).Length;
        if (distance <= standoff * 1.02 && IsAutoNavRelativeVelocitySmall(targetVel, out _))
        {
            MarkAutoNavArrived(distance);
            return;
        }

        if (Fuel <= 1.0e-9)
        {
            EmergencyAutoNavBrake();
            return;
        }

        double targetRadius = _autoNavTargetKind == NavigationTargetKind.Body
            ? SystemModel.BodyRadius(_autoNavTargetBodyIndex)
            : SystemModel.StationRadius;
        double clearanceToTarget = distance - targetRadius;
        bool far = clearanceToTarget > ExitClearance();

        if (_autoNavPhase == AutoNavPhase.Align)
        {
            _autoNavLimiterBypass = false;
            if (!far)
            {
                _autoNavPhase = AutoNavPhase.Approach;
                _autoNavApproachStage = 0;
                _autoNavSideActive = false;
            }
            else if (SupercruiseActive)
            {
                _autoNavPhase = AutoNavPhase.Cruise;
            }
            else
            {
                double normalLimit = ApproachAssistEnabled
                    ? SystemModel.SpeedLimitAt(_position, SimTime, _profile.MaxSpeed)
                    : _profile.MaxSpeed;
                bool outsideEnvelope = normalLimit >= _profile.MaxSpeed - 1.0e-12;
                if (!outsideEnvelope)
                {
                    // Внутри тормозного конверта суперкруиз включать нельзя: сначала выходим из него
                    // по направлению от ближайшего тела/станции, не сжигая топливо на упоре лимитера.
                    // Пока нос не развёрнут наружу, не разгоняемся в сторону тела; входящую скорость гасим.
                    Vector3D outward = NearestBodyOutwardDirection();
                    SteerTowardWithDot(outward, out double outwardDot);
                    Vector3D nose = _orientation.Rotate(ShipAxes.Forward);
                    double radialOut = Vector3D.Dot(nose, outward);
                    double desired = Math.Min(AutoNavDepartSpeed, normalLimit);
                    if (outwardDot >= 0.92)
                    {
                        ApplyImpulseSpeedControl(desired, deltaSeconds);
                    }
                    else if (radialOut < 0.2 && _speed > 1.0e-6)
                    {
                        ApplyImpulseSpeedControl(0.0, deltaSeconds);
                    }
                    else
                    {
                        _thrustCommand = Vector3D.Zero;
                    }

                    return;
                }

                Vector3D alignPoint = targetPos;
                if (_autoNavDetourActive)
                {
                    if (_autoNavDetourPoint.Length <= 1.0e-9)
                    {
                        _autoNavDetourPoint = ComputeAutoNavDetourPoint();
                    }

                    alignPoint = _autoNavDetourPoint;
                }

                SteerTowardWithDot(alignPoint - _position, out double dot);
                _thrustCommand = Vector3D.Zero;
                if (dot > 0.999)
                {
                    EngageSupercruiseInternal();
                    _autoNavPhase = AutoNavPhase.Cruise;
                }

                return;
            }
        }

        if (_autoNavPhase == AutoNavPhase.Cruise)
        {
            if (!SupercruiseActive)
            {
                if (far && Fuel > 1.0e-9)
                {
                    // Суперкруиз автоматически сбросился у препятствия на маршруте (звезда/планета):
                    // выходим из конверта и уходим на обходную высоту, затем снова включаем суперкруиз.
                    _autoNavDetourActive = true;
                    _autoNavDetourPoint = Vector3D.Zero;
                    _autoNavPhase = AutoNavPhase.Align;
                    _autoNavLimiterBypass = false;
                    return;
                }

                _autoNavPhase = AutoNavPhase.Approach;
                _autoNavApproachStage = 0;
                _autoNavSideActive = false;
            }
            else
            {
                _autoNavLimiterBypass = false;
                Vector3D steerPoint = targetPos;
                if (_autoNavDetourActive)
                {
                    if (_autoNavDetourPoint.Length <= 1.0e-9)
                    {
                        _autoNavDetourPoint = ComputeAutoNavDetourPoint();
                    }

                    if ((_autoNavDetourPoint - _position).Length <= 0.5)
                    {
                        _autoNavDetourActive = false;
                    }
                    else
                    {
                        steerPoint = _autoNavDetourPoint;
                    }
                }

                SteerToward(steerPoint - _position);
                double exitClearance = ExitClearance();
                double excess = Math.Max(0.0, clearanceToTarget - exitClearance);
                double desired = Math.Min(
                    SupercruiseMaxSpeed,
                    Math.Sqrt(
                        (AutoNavApproachSpeed * AutoNavApproachSpeed)
                        + (2.0 * SupercruiseAcceleration * AutoNavSupercruiseBrakeMargin * excess)));
                double dv = desired - _supercruiseSpeed;
                if (Math.Abs(dv) <= AutoNavSupercruiseDeadband)
                {
                    _thrustCommand = Vector3D.Zero;
                }
                else
                {
                    double throttle = Math.Clamp(dv / (SupercruiseAcceleration * deltaSeconds), -1.0, 1.0);
                    _thrustCommand = new Vector3D(throttle, 0.0, 0.0);
                }

                if (!_autoNavDetourActive
                    && clearanceToTarget <= exitClearance
                    && _supercruiseSpeed <= AutoNavApproachSpeed + 0.004)
                {
                    DisengageSupercruiseInternal();
                    _thrustCommand = Vector3D.Zero;
                    _rotationCommand = Vector3D.Zero;
                    _autoNavPhase = AutoNavPhase.Approach;
                    _autoNavApproachStage = 0;
                    _autoNavSideActive = false;
                    _autoNavLimiterBypass = true;
                }

                return;
            }
        }

        if (_autoNavPhase is AutoNavPhase.Approach or AutoNavPhase.Brake)
        {
            _autoNavLimiterBypass = true;
            if (TryUpdateAutoNavStaging(arrivalFrameBody, targetPos, deltaSeconds))
            {
                return;
            }

            Vector3D frameVelocity = _frameBodyIndex >= 0
                ? SystemModel.BodyVelocity(_frameBodyIndex, SimTime)
                : Vector3D.Zero;
            Vector3D targetActiveVelocity = targetVel - frameVelocity;
            Vector3D toTarget = targetPos - _position;
            Vector3D u = distance > 1.0e-12 ? toTarget * (1.0 / distance) : ShipAxes.Up;
            double remaining = Math.Max(0.0, distance - standoff);
            double brakeProfile = Math.Sqrt(
                2.0 * _profile.SpeedAcceleration * AutoNavBrakeMargin * remaining);
            double vClose = Math.Min(AutoNavApproachSpeed, brakeProfile);
            Vector3D desiredVelocity = targetActiveVelocity + (u * vClose);
            double desiredSpeed = desiredVelocity.Length;
            if (desiredSpeed > _profile.MaxSpeed)
            {
                desiredVelocity *= _profile.MaxSpeed / desiredSpeed;
                desiredSpeed = _profile.MaxSpeed;
            }

            Vector3D desiredDirection = desiredVelocity.Length > 1.0e-12 ? desiredVelocity : u;
            SteerToward(desiredDirection);
            ApplyImpulseSpeedControl(desiredSpeed, deltaSeconds, bypassLimiter: true);

            double brakeDistance = (AutoNavApproachSpeed * AutoNavApproachSpeed)
                / (2.0 * _profile.SpeedAcceleration * AutoNavBrakeMargin);
            _autoNavPhase = remaining <= brakeDistance ? AutoNavPhase.Brake : AutoNavPhase.Approach;
        }
    }

    private Vector3D ComputeAutoNavDetourPoint()
    {
        double z = _position.Z >= 0.0
            ? Math.Max(AutoNavDetourAltitude, _position.Z + 2.0)
            : Math.Min(-AutoNavDetourAltitude, _position.Z - 2.0);
        return new Vector3D(_position.X, _position.Y, z);
    }

    /// <summary>
    /// Импульсный заход в локальный фрейм прибытия: чтобы вход в фрейм не «выбросил» корабль
    /// из-за того, что в EliteAligned скорость всегда направлена вдоль носа, автопилот сначала
    /// выходит в точку «в хвосте» (на продолжении скорости фрейма прибытия позади цели, вне
    /// радиуса фрейма) с нулевой относительной скоростью, а затем заходит вдоль этой оси.
    /// Возвращает true, пока корабль ещё маневрирует к точке захода/обходной точке.
    /// </summary>
    private bool TryUpdateAutoNavStaging(int arrivalFrameBody, Vector3D targetPos, double deltaSeconds)
    {
        if (_autoNavApproachStage >= 2)
        {
            return false;
        }

        if (arrivalFrameBody < 0 || arrivalFrameBody >= SystemModel.BodyCount
            || _frameBodyIndex == arrivalFrameBody)
        {
            _autoNavApproachStage = 2;
            _autoNavSideActive = false;
            return false;
        }

        Vector3D frameVelocity = _frameBodyIndex >= 0
            ? SystemModel.BodyVelocity(_frameBodyIndex, SimTime)
            : Vector3D.Zero;
        Vector3D frameArrivalVelocity = SystemModel.BodyVelocity(arrivalFrameBody, SimTime);
        Vector3D relativeFrameVelocity = frameArrivalVelocity - frameVelocity;
        double relativeFrameSpeed = relativeFrameVelocity.Length;
        if (relativeFrameSpeed <= 1.0e-5)
        {
            _autoNavApproachStage = 2;
            _autoNavSideActive = false;
            return false;
        }

        double frameRadius = SystemModel.LocalFrameRadius(arrivalFrameBody);
        double gateDistance = AutoNavGateFrameFactor * frameRadius;
        if (gateDistance <= 1.0e-12)
        {
            _autoNavApproachStage = 2;
            _autoNavSideActive = false;
            return false;
        }

        Vector3D vHat = relativeFrameVelocity * (1.0 / relativeFrameSpeed);
        Vector3D frameCenter = SystemModel.BodyPosition(arrivalFrameBody, SimTime);
        if (_autoNavApproachStage == 0)
        {
            _autoNavSideActive = false;
            Vector3D gatePositionNow = ComputeAutoNavGatePosition(arrivalFrameBody, gateDistance, SimTime);
            if (!SegmentClearsSphere(_position, gatePositionNow, frameCenter, frameRadius * 1.05))
            {
                TryPickAutoNavSideRoute(
                    arrivalFrameBody,
                    targetPos,
                    frameCenter,
                    frameRadius,
                    gateDistance,
                    vHat,
                    gatePositionNow);
            }

            _autoNavApproachStage = 1;
        }

        Vector3D waypointPosition;
        Vector3D waypointVelocityActive;
        if (_autoNavSideActive)
        {
            waypointPosition = frameCenter + (_autoNavSideDirection * gateDistance);
            waypointVelocityActive = relativeFrameVelocity;
        }
        else
        {
            waypointPosition = ComputeAutoNavGatePosition(arrivalFrameBody, gateDistance, SimTime);
            const double gateDerivativeEpsilon = 0.01;
            Vector3D nextGate = ComputeAutoNavGatePosition(
                arrivalFrameBody,
                gateDistance,
                SimTime + gateDerivativeEpsilon);
            Vector3D gateVelocityActive = ((nextGate - waypointPosition) * (1.0 / gateDerivativeEpsilon)) - frameVelocity;
            waypointVelocityActive = gateVelocityActive;
        }

        Vector3D toWaypoint = waypointPosition - _position;
        double waypointDistance = toWaypoint.Length;
        Vector3D uWaypoint = waypointDistance > 1.0e-12 ? toWaypoint * (1.0 / waypointDistance) : ShipAxes.Up;
        Vector3D shipActiveVelocity = _orientation.Rotate(ShipAxes.Forward) * _speed;
        double relativeWaypointSpeed = (shipActiveVelocity - waypointVelocityActive).Length;
        double distanceTolerance = Math.Max(4.0e-5, 0.05 * gateDistance);
        if (waypointDistance <= distanceTolerance && relativeWaypointSpeed <= AutoNavArrivalTolerance * 8.0)
        {
            if (_autoNavSideActive)
            {
                _autoNavSideActive = false;
            }
            else
            {
                _autoNavApproachStage = 2;
                _autoNavLimiterBypass = true;
            }

            _thrustCommand = Vector3D.Zero;
            _rotationCommand = Vector3D.Zero;
            return true;
        }

        double vClose = Math.Min(
            AutoNavApproachSpeed,
            Math.Sqrt(2.0 * _profile.SpeedAcceleration * AutoNavBrakeMargin * Math.Max(0.0, waypointDistance)));
        Vector3D desiredVelocity = waypointVelocityActive + (uWaypoint * vClose);
        double desiredSpeed = desiredVelocity.Length;
        if (desiredSpeed > _profile.MaxSpeed)
        {
            desiredVelocity *= _profile.MaxSpeed / desiredSpeed;
            desiredSpeed = _profile.MaxSpeed;
        }

        Vector3D desiredDirection = desiredVelocity.Length > 1.0e-12 ? desiredVelocity : uWaypoint;
        SteerToward(desiredDirection);
        ApplyImpulseSpeedControl(desiredSpeed, deltaSeconds, bypassLimiter: true);
        return true;
    }

    private Vector3D ComputeAutoNavGatePosition(int arrivalFrameBody, double gateDistance, double timeSeconds)
    {
        Vector3D targetPosition = _autoNavTargetKind == NavigationTargetKind.Station
            ? SystemModel.StationPosition(timeSeconds)
            : SystemModel.BodyPosition(_autoNavTargetBodyIndex, timeSeconds);
        Vector3D frameVelocity = _frameBodyIndex >= 0
            ? SystemModel.BodyVelocity(_frameBodyIndex, timeSeconds)
            : Vector3D.Zero;
        Vector3D relativeFrameVelocity = SystemModel.BodyVelocity(arrivalFrameBody, timeSeconds) - frameVelocity;
        Vector3D vHat = relativeFrameVelocity.Length > 1.0e-12
            ? relativeFrameVelocity.Normalized()
            : ShipAxes.Up;
        return targetPosition - (vHat * gateDistance);
    }

    private void TryPickAutoNavSideRoute(
        int arrivalFrameBody,
        Vector3D targetPos,
        Vector3D frameCenter,
        double frameRadius,
        double gateDistance,
        Vector3D vHat,
        Vector3D gatePosition)
    {
        Vector3D toShip = _position - frameCenter;
        Vector3D perpendicular = toShip - (vHat * Vector3D.Dot(toShip, vHat));
        if (perpendicular.Length <= 1.0e-12)
        {
            Vector3D fallbackAxis = Math.Abs(vHat.Z) < 0.9 ? new Vector3D(0.0, 0.0, 1.0) : new Vector3D(1.0, 0.0, 0.0);
            perpendicular = Vector3D.Cross(vHat, fallbackAxis);
        }

        if (perpendicular.Length <= 1.0e-12)
        {
            return;
        }

        perpendicular = perpendicular.Normalized();
        foreach (double sign in new[] { 1.0, -1.0 })
        {
            Vector3D candidateDirection = perpendicular * sign;
            Vector3D candidatePosition = frameCenter + (candidateDirection * gateDistance);
            if (SegmentClearsSphere(_position, candidatePosition, frameCenter, frameRadius * 1.05)
                && SegmentClearsSphere(candidatePosition, gatePosition, frameCenter, frameRadius * 1.05))
            {
                _autoNavSideDirection = candidateDirection;
                _autoNavSideActive = true;
                return;
            }
        }
    }

    private static bool SegmentClearsSphere(Vector3D start, Vector3D end, Vector3D center, double radius)
    {
        Vector3D d = end - start;
        double lengthSquared = Vector3D.Dot(d, d);
        if (lengthSquared <= 1.0e-30)
        {
            return (start - center).Length > radius;
        }

        double t = Math.Clamp(Vector3D.Dot(center - start, d) / lengthSquared, 0.0, 1.0);
        Vector3D closest = start + (d * t);
        return (closest - center).Length > radius;
    }

    /// <summary>Пост-шаг: проверка прибытия, метрики прогресса/ETA/топлива и аварийные условия.</summary>
    private void PostStepAutoNavigation()
    {
        if (!_autoNavActive)
        {
            return;
        }

        if (Destroyed)
        {
            AbortAutoNav("destroyed", NoticeKind.Warning, addNotice: true);
            return;
        }

        if (!TryResolveNavigationTarget(
                _autoNavTargetKind,
                _autoNavTargetBodyIndex,
                SimTime,
                out Vector3D targetPos,
                out Vector3D targetVel,
                out double standoff,
                out int arrivalFrameBody))
        {
            AbortAutoNav("target-invalid", NoticeKind.Warning, addNotice: true);
            return;
        }

        double distance = (targetPos - _position).Length;
        _autoNavDistance = distance;

        bool smallRelative = IsAutoNavRelativeVelocitySmall(targetVel, out double relativeSpeed);
        if (distance <= standoff * 1.02 && smallRelative)
        {
            MarkAutoNavArrived(distance);
            return;
        }

        double span = Math.Max(1.0e-12, _autoNavStartDistance - standoff);
        _autoNavProgress = Math.Clamp(1.0 - Math.Max(0.0, distance - standoff) / span, 0.0, 1.0);
        _autoNavEta = EstimateAutoNavEta(distance, standoff);
        bool useSupercruise = NeedsSupercruise(distance, standoff, _autoNavTargetKind, _autoNavTargetBodyIndex);
        double estimateTargetSpeed = AutoNavArrivalFrameSpeed(arrivalFrameBody)
            + AutoNavTargetFrameSpeed(_autoNavTargetKind, targetVel, arrivalFrameBody);
        _autoNavFuelRequired = EstimateAutoNavFuel(
            distance,
            standoff,
            estimateTargetSpeed,
            _autoNavTargetKind,
            _autoNavTargetBodyIndex,
            useSupercruise);
        _autoNavFuelSufficient = Fuel + 1.0e-9 >= _autoNavFuelRequired + AutoNavFuelReserve;
        _ = relativeSpeed;
    }

    private bool IsAutoNavRelativeVelocitySmall(Vector3D targetVelocityWorld, out double relativeSpeed)
    {
        Vector3D frameVelocity = _frameBodyIndex >= 0
            ? SystemModel.BodyVelocity(_frameBodyIndex, SimTime)
            : Vector3D.Zero;
        Vector3D targetActiveVelocity = targetVelocityWorld - frameVelocity;
        Vector3D shipActiveVelocity = _orientation.Rotate(ShipAxes.Forward) * _speed;
        relativeSpeed = (shipActiveVelocity - targetActiveVelocity).Length;
        return relativeSpeed <= AutoNavArrivalTolerance;
    }

    private void MarkAutoNavArrived(double distance)
    {
        _autoNavActive = false;
        _autoNavPhase = AutoNavPhase.Arrived;
        _autoNavReason = "arrived";
        _autoNavDistance = distance;
        _autoNavProgress = 1.0;
        _autoNavEta = 0.0;
        _autoNavFuelRequired = 0.0;
        _autoNavFuelSufficient = true;
        _autoNavLimiterBypass = false;
        _thrustCommand = Vector3D.Zero;
        _rotationCommand = Vector3D.Zero;
        AddNotice(
            NoticeKind.Success,
            "autonav-arrived",
            "Автонавигация: прибытие к цели «"
            + NavigationTargetName(_autoNavTargetKind, _autoNavTargetBodyIndex) + "». Остаток топлива: "
            + InvariantText.Number(Fuel) + " ед.");
    }

    private void EmergencyAutoNavBrake()
    {
        // Аварийное торможение остатком резерва: автопилот снимается, корабль гасит скорость
        // до нуля тягой назад, пока хватает топлива (резерва 2.0 массы достаточно для торможения с MaxSpeed).
        bool supercruise = SupercruiseActive;
        if (supercruise)
        {
            DisengageSupercruiseInternal();
        }

        string reason = Fuel <= 1.0e-9 ? "fuel-empty" : "fuel-low";
        _autoNavActive = false;
        _autoNavPhase = AutoNavPhase.Aborted;
        _autoNavReason = reason;
        _autoNavEta = 0.0;
        _autoNavFuelSufficient = false;
        _autoNavLimiterBypass = false;
        _rotationCommand = Vector3D.Zero;
        _thrustCommand = _speed > 1.0e-4 && Fuel > 0.0 ? new Vector3D(-1.0, 0.0, 0.0) : Vector3D.Zero;
        AddNotice(
            NoticeKind.Warning,
            "autonav-aborted",
            "Автонавигация прервана: " + AutoNavReasonText(reason) + ".");
    }

    private double EstimateAutoNavEta(double distance, double standoff)
    {
        double remaining = Math.Max(0.0, distance - standoff);
        bool useSupercruise = NeedsSupercruise(distance, standoff, _autoNavTargetKind, _autoNavTargetBodyIndex);
        double eta;
        if (useSupercruise && (_autoNavPhase == AutoNavPhase.Cruise || _autoNavPhase == AutoNavPhase.Align))
        {
            eta = 1.0
                + (remaining / SupercruiseMaxSpeed)
                + (ExitClearance() / AutoNavApproachSpeed);
        }
        else
        {
            eta = 0.5 + (remaining / AutoNavApproachSpeed);
        }

        return Math.Min(9999.0, Math.Max(0.0, eta));
    }

    private void SteerToward(Vector3D worldDirection)
    {
        Vector3D nose = _orientation.Rotate(ShipAxes.Forward);
        Vector3D desired = worldDirection.Length > 1.0e-12 ? worldDirection.Normalized() : nose;
        (double f, double r, double u) = ShipAxes.WorldToLocal(_orientation, desired);
        double yaw = Math.Clamp(AutoNavSteerGain * r, -1.0, 1.0);
        double pitch = Math.Clamp(AutoNavSteerGain * u, -1.0, 1.0);
        if (f < 0.0 && Math.Abs(r) + Math.Abs(u) < 0.1)
        {
            yaw = 1.0;
        }

        _rotationCommand = new Vector3D(pitch, yaw, 0.0);
    }

    private void SteerTowardWithDot(Vector3D worldDirection, out double dot)
    {
        Vector3D nose = _orientation.Rotate(ShipAxes.Forward);
        Vector3D desired = worldDirection.Length > 1.0e-12 ? worldDirection.Normalized() : nose;
        dot = Vector3D.Dot(nose, desired);
        (double _, double r, double u) = ShipAxes.WorldToLocal(_orientation, desired);
        double yaw = Math.Clamp(AutoNavSteerGain * r, -1.0, 1.0);
        double pitch = Math.Clamp(AutoNavSteerGain * u, -1.0, 1.0);
        if (dot < 0.0 && Math.Abs(r) + Math.Abs(u) < 0.1)
        {
            yaw = 1.0;
        }

        _rotationCommand = new Vector3D(pitch, yaw, 0.0);
    }

    /// <summary>Управляет импульсной скоростью пропорционально разнице (за один тик, с мёртвой зоной).</summary>
    private void ApplyImpulseSpeedControl(double desiredSpeed, double deltaSeconds, bool bypassLimiter = false)
    {
        if (desiredSpeed > _profile.MaxSpeed)
        {
            desiredSpeed = _profile.MaxSpeed;
        }

        if (desiredSpeed < 0.0)
        {
            desiredSpeed = 0.0;
        }

        if (!bypassLimiter && ApproachAssistEnabled)
        {
            double limit = SystemModel.SpeedLimitAt(_position, SimTime, _profile.MaxSpeed);
            desiredSpeed = Math.Min(desiredSpeed, limit);
        }

        double diff = desiredSpeed - _speed;
        if (Math.Abs(diff) <= AutoNavSpeedDeadband || Fuel <= 0.0)
        {
            _thrustCommand = Vector3D.Zero;
            return;
        }

        double acceleration = _profile.Acceleration(_profile.Thrust, Fuel);
        if (acceleration <= 0.0)
        {
            _thrustCommand = Vector3D.Zero;
            return;
        }

        double throttle = Math.Clamp(diff / (acceleration * deltaSeconds), -1.0, 1.0);
        _thrustCommand = new Vector3D(throttle, 0.0, 0.0);
    }

    private Vector3D NearestBodyOutwardDirection()
    {
        double bestClearance = _position.Length - SystemModel.StarRadius;
        Vector3D bestNormal = _position.Length > 1.0e-12 ? _position.Normalized() : ShipAxes.Up;

        for (int i = 0; i < SystemModel.BodyCount; i++)
        {
            Vector3D bodyPosition = SystemModel.BodyPosition(i, SimTime);
            Vector3D relative = _position - bodyPosition;
            double clearance = relative.Length - SystemModel.BodyRadius(i);
            if (clearance < bestClearance)
            {
                bestClearance = clearance;
                bestNormal = relative.Length > 1.0e-12 ? relative.Normalized() : ShipAxes.Up;
            }
        }

        if (SystemModel.HasStation)
        {
            Vector3D stationPosition = SystemModel.StationPosition(SimTime);
            Vector3D relative = _position - stationPosition;
            double clearance = relative.Length - SystemModel.StationRadius;
            if (clearance < bestClearance)
            {
                bestClearance = clearance;
                bestNormal = relative.Length > 1.0e-12 ? relative.Normalized() : ShipAxes.Up;
            }
        }

        return bestNormal;
    }

    private AutoNavSnapshot CaptureAutoNavSnapshot() => new(
        _autoNavActive,
        _autoNavPhase,
        _autoNavTargetKind,
        _autoNavTargetBodyIndex,
        _autoNavDistance,
        _autoNavProgress,
        _autoNavEta,
        _autoNavFuelRequired,
        _autoNavFuelSufficient,
        _autoNavReason);
}
