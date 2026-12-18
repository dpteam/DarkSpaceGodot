using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Simulation.Missions;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Physics;
using DarkSpace.Core.Systems.Planets;

namespace DarkSpace.Core.Simulation;

/// <summary>
/// Посадка, взлёт и контакт с поверхностью: детерминированные последовательности ядра.
/// </summary>
/// <remarks>
/// <para>
/// При κ = 52 596 свободное падение у поверхности Земли занимает ~1.3 тика, поэтому заход на посадку —
/// автопилот ядра: <see cref="ApplyDock"/> в коридоре 40·R запускает 8-секундное снижение
/// (Approach → Entry → Descent → Touchdown) к детерминированной площадке (<see cref="LandingSiteGenerator"/>),
/// <see cref="ApplyTakeOff"/> из фазы <see cref="LandingPhase.Landed"/> запускает 4-секундный взлёт до 40·R.
/// В фазах Descent/Takeoff позиция, ориентация, скорость и перегрузка полностью задаются таймлайном.
/// </para>
/// <para>
/// Авто-посадка «мягким касанием» без команды отключена: касание планеты в обычном полёте — отскок
/// или разрушение (см. <c>ResolvePlanetContact</c>). Единственный вход в <see cref="LandingPhase.Landed"/> —
/// завершение 8-секундного таймлайна после явной команды <see cref="DockCommand"/> в коридоре 40·R.
/// До точки невозврата (конец фазы Approach, 2 с) заход можно отменить повторной командой
/// <see cref="DockCommand"/>: топливо возвращается, корабль остаётся в текущей точке рельса.
/// </para>
/// </remarks>
public sealed partial class WorldSimulation
{
    private LandingPhase _landingPhase = LandingPhase.None;
    private int _landingBodyIndex = -1;
    private double _landingElapsed;
    private Vector3D _landingStartDir = Vector3D.Zero;
    private Vector3D _landingSiteDir = Vector3D.Zero;
    private LandingSite _landingSite;
    private double _landingStartClearanceAu;
    private Quaternion _landingInitialOrientation = Quaternion.Identity;
    private Quaternion _landingNadirOrientation = Quaternion.Identity;
    private Quaternion _landingLandedOrientation = Quaternion.Identity;
    private double _landingProgress;
    private double _landingAltitudeKm;
    private double _landingEntryHeat;
    private double _landingSurfaceGravityG;

    /// <summary>Текущая фаза посадки/взлёта (<see cref="LandingPhase.None"/> — обычный полёт).</summary>
    public LandingPhase LandingPhase => _landingPhase;

    /// <summary>Индекс планеты посадки/взлёта, либо -1.</summary>
    public int LandingBodyIndex => _landingBodyIndex;

    /// <summary>Прогресс последовательности посадки/взлёта [0, 1].</summary>
    public double LandingProgress => _landingProgress;

    /// <summary>Высота над посадочной площадкой, км.</summary>
    public double LandingAltitudeKm => _landingAltitudeKm;

    /// <summary>Нагрев обшивки [0, 1] (только при входе в атмосферу).</summary>
    public double LandingEntryHeat => _landingEntryHeat;

    /// <summary>Текущая посадочная площадка (или <see langword="null"/>, если посадка не активна).</summary>
    public LandingSite? CurrentLandingSite => _landingPhase == LandingPhase.None ? null : _landingSite;

    private void ResetLanding()
    {
        _expedition.LeaveSite();
        _landingPhase = LandingPhase.None;
        _landingBodyIndex = -1;
        _landingElapsed = 0.0;
        _landingStartDir = Vector3D.Zero;
        _landingSiteDir = Vector3D.Zero;
        _landingSite = default;
        _landingStartClearanceAu = 0.0;
        _landingInitialOrientation = Quaternion.Identity;
        _landingNadirOrientation = Quaternion.Identity;
        _landingLandedOrientation = Quaternion.Identity;
        _landingProgress = 0.0;
        _landingAltitudeKm = 0.0;
        _landingEntryHeat = 0.0;
        _landingSurfaceGravityG = 0.0;
    }

    /// <summary>Формирует наблюдаемое состояние посадки для снимка.</summary>
    private LandingSnapshot CaptureLandingSnapshot()
    {
        if (_landingPhase == LandingPhase.None)
        {
            return LandingSnapshot.None;
        }

        return new LandingSnapshot(
            _landingPhase,
            _landingBodyIndex,
            _landingProgress,
            _landingAltitudeKm,
            _landingEntryHeat,
            _landingSite.LatitudeDeg,
            _landingSite.LongitudeDeg,
            _landingSite.HeadingDeg,
            _landingSite.Kind,
            _landingSite.Seed,
            _landingSurfaceGravityG);
    }

    /// <summary>
    /// Команда посадки на целевую планету: проверяет условия (не газовый гигант,
    /// топливо ≥ <see cref="LandingProfile.LandingFuelCost"/> + <see cref="LandingProfile.TakeoffFuelCost"/>
    /// — списание за посадку плюс неснижаемый запас на взлёт, дистанция ≤ 40·R, не в суперкруизе/доке/посадке)
    /// и запускает 8-секундное снижение со списанием <see cref="LandingProfile.LandingFuelCost"/> массы топлива.
    /// DockedBodyIndex выставляется только по завершении касания.
    /// Повторная команда во время ранней фазы Approach (до 2 с) отменяет заход с возвратом топлива;
    /// после точки невозврата команда отклоняется уведомлением.
    /// </summary>
    private void ApplyDock(DockCommand dock)
    {
        if (Destroyed || IsCascadeInTransit)
        {
            return;
        }

        if (_cascadePhase == CascadeDrivePhase.Charging)
        {
            CancelCascade("dock-command", NoticeKind.Info);
        }

        if (_autoNavActive)
        {
            AbortAutoNav("dock-command", NoticeKind.Warning, addNotice: true);
        }

        if (_landingPhase == LandingPhase.Descent)
        {
            if (_landingElapsed < LandingProfile.ApproachEnd - 1e-12)
            {
                CancelLanding();
            }
            else
            {
                AddNotice(
                    NoticeKind.Warning,
                    "planet-dock-busy",
                    "Заход на посадку уже прошёл точку невозврата: отмена невозможна.");
            }

            return;
        }

        if (_landingPhase != LandingPhase.None)
        {
            AddNotice(NoticeKind.Warning, "planet-dock-busy", "Посадка или взлёт уже выполняются.");
            return;
        }

        if (DockedBodyIndex >= 0)
        {
            AddNotice(NoticeKind.Warning, "planet-dock-busy", "Корабль уже на поверхности планеты.");
            return;
        }

        if (DockedStation)
        {
            AddNotice(NoticeKind.Warning, "planet-dock-busy", "Сначала отстыкуйтесь от станции.");
            return;
        }

        if (SupercruiseActive)
        {
            AddNotice(
                NoticeKind.Warning,
                "planet-dock-supercruise",
                "Посадка невозможна в суперкруизе: выключите суперкруиз (X).");
            return;
        }

        if (TargetBodyIndex < 0 || TargetBodyIndex >= SystemModel.BodyCount)
        {
            AddNotice(
                NoticeKind.Warning,
                "planet-dock-no-target",
                "Стыковка с планетой невозможна: выберите цель (T) и подлетите к ней.");
            return;
        }

        SystemBody body = SystemModel.Body(TargetBodyIndex);
        if (body.Planet.Type == PlanetType.GasGiant)
        {
            AddNotice(
                NoticeKind.Warning,
                "planet-dock-gas-giant",
                "Посадка невозможна: «" + body.Planet.Name + "» — газовый гигант.");
            return;
        }

        double fuelNeeded = LandingProfile.LandingFuelCost + LandingProfile.TakeoffFuelCost;
        if (Fuel + 1e-9 < fuelNeeded)
        {
            AddNotice(
                NoticeKind.Warning,
                "planet-dock-fuel",
                "Недостаточно топлива для посадки: нужно " + InvariantText.Number(fuelNeeded) + " ед., есть "
                + InvariantText.Number(Fuel) + ".");
            return;
        }

        double distance = SystemModel.DistanceToBody(TargetBodyIndex, _position, SimTime);
        double approachRadius = SystemModel.LandingApproachRadius(TargetBodyIndex);
        if (distance > approachRadius)
        {
            AddNotice(
                NoticeKind.Warning,
                "planet-dock-far",
                "Стыковка с планетой невозможна: до «" + body.Planet.Name + "» "
                + InvariantText.Distance(distance) + " а.е., нужно не больше "
                + InvariantText.SmallDistance(approachRadius) + " а.е. Подлетите ближе.");
            return;
        }

        Vector3D bodyPosition = SystemModel.BodyPosition(TargetBodyIndex, SimTime);
        Vector3D approach = _position - bodyPosition;
        Vector3D approachDir = approach.Length > 1e-9 ? approach.Normalized() : ShipAxes.Up;
        LandingSite site = LandingSiteGenerator.Resolve(body, approachDir);
        double clearance = Math.Max(0.0, approach.Length - body.Radius - site.ElevationAu);

        Vector3D heading = HeadingVector(site.Direction, site.HeadingDeg);
        _landingInitialOrientation = _orientation;
        _landingNadirOrientation = LookRotation(site.Direction * -1.0, heading);
        _landingLandedOrientation = LookRotation(heading, site.Direction);

        // Кинематика обнуляется автопилотом; посадка списывает LandingFuelCost (0.75 массы),
// неснижаемый резерв TakeoffFuelCost (1.25) остаётся на взлёт.
        ResetKinematics();
        Fuel = Math.Max(0.0, Fuel - LandingProfile.LandingFuelCost);
        _landingPhase = LandingPhase.Descent;
        _landingBodyIndex = TargetBodyIndex;
        _landingElapsed = 0.0;
        _landingStartDir = approachDir;
        _landingSite = site;
        _landingSiteDir = site.Direction;
        _landingStartClearanceAu = clearance;
        _landingProgress = 0.0;
        _landingAltitudeKm = clearance * ScaleModelV2.AuKm;
        _landingEntryHeat = 0.0;
        _landingSurfaceGravityG = body.Planet.Gravity;
        AddNotice(
            NoticeKind.Info,
            "landing-started",
            "Заход на посадку: «" + body.Planet.Name + "». Снижение "
            + InvariantText.Number(LandingProfile.DescentDuration) + " с.");
    }

    /// <summary>
    /// Команда взлёта: разрешена только в фазе <see cref="LandingPhase.Landed"/> при остатке топлива
    /// не менее <see cref="LandingProfile.TakeoffFuelCost"/>; списывает эту массу и запускает
    /// 4-секундный взлёт до высоты 40·R.
    /// </summary>
    private void ApplyTakeOff()
    {
        if (_expedition.Outside)
        {
            AddNotice(NoticeKind.Warning, "expedition-denied", "Сначала вернитесь в корабль.");
            return;
        }

        if (Destroyed || CascadeBusy || _landingPhase != LandingPhase.Landed)
        {
            return;
        }

        if (_autoNavActive)
        {
            AbortAutoNav("landing", NoticeKind.Warning, addNotice: true);
        }

        if (Fuel + 1e-9 < LandingProfile.TakeoffFuelCost)
        {
            return;
        }

        _expedition.LeaveSite();
        Fuel = Math.Max(0.0, Fuel - LandingProfile.TakeoffFuelCost);
        _landingPhase = LandingPhase.Takeoff;
        _landingElapsed = 0.0;
        _landingProgress = 0.0;
        _landingAltitudeKm = 0.0;
        _landingEntryHeat = 0.0;
        DockedBodyIndex = -1;
        DockedStation = false;
        _landingInitialOrientation = _orientation;
        _landingLandedOrientation = _orientation;
        ResetKinematics();
        AddNotice(NoticeKind.Info, "takeoff-started", "Взлёт: «" + SystemModel.Body(_landingBodyIndex).Planet.Name + "».");
    }

    /// <summary>Продвигает таймлайн снижения/взлёта на <paramref name="deltaSeconds"/>.</summary>
    private void AdvanceLanding(double deltaSeconds)
    {
        if (_landingBodyIndex < 0 || _landingBodyIndex >= SystemModel.BodyCount)
        {
            ResetLanding();
            return;
        }

        SystemBody body = SystemModel.Body(_landingBodyIndex);
        double t1 = SimTime + deltaSeconds;
        int bodyIndex = _landingBodyIndex;
        Vector3D bodyPosition = SystemModel.BodyPosition(bodyIndex, t1);
        double duration = _landingPhase == LandingPhase.Descent
            ? LandingProfile.DescentDuration
            : LandingProfile.TakeoffDuration;
        double t = Math.Min(_landingElapsed + deltaSeconds, duration);

        _velocity = Vector3D.Zero;
        _speed = 0.0;
        _angularVelocity = Vector3D.Zero;
        _gForce = Vector3D.Zero;
        _thrustCommand = Vector3D.Zero;
        _rotationCommand = Vector3D.Zero;

        if (_landingPhase == LandingPhase.Descent)
        {
            DescentSample sample = LandingProfile.SampleDescent(t, _landingStartClearanceAu, body.Radius, body.Planet.Type);
            Vector3D direction;
            if (t < LandingProfile.ApproachEnd)
            {
                double blend = LandingSmooth(t / LandingProfile.ApproachEnd);
                Vector3D blended = (_landingStartDir * (1.0 - blend)) + (_landingSiteDir * blend);
                direction = blended.Length > 1e-9 ? blended.Normalized() : _landingSiteDir;
                _orientation = Quaternion.Slerp(
                    _landingInitialOrientation,
                    _landingNadirOrientation,
                    LandingSmooth(t / LandingProfile.ApproachEnd));
            }
            else
            {
                direction = _landingSiteDir;
                _orientation = Quaternion.Slerp(
                    _landingNadirOrientation,
                    _landingLandedOrientation,
                    LandingSmooth((t - LandingProfile.ApproachEnd) / (duration - LandingProfile.ApproachEnd)));
            }

            _position = bodyPosition + (direction * (body.Radius + _landingSite.ElevationAu + sample.AltitudeAu));
            _landingProgress = sample.Progress;
            _landingAltitudeKm = sample.AltitudeKm;
            _landingEntryHeat = sample.EntryHeat;

            if (t >= duration - 1e-12)
            {
                CompleteLanding(bodyPosition);
            }
            else
            {
                _landingElapsed = t;
            }

            return;
        }

        TakeoffSample takeoff = LandingProfile.SampleTakeoff(t, body.Radius, body.Planet.Type);
        _position = bodyPosition + (_landingSiteDir * (body.Radius + _landingSite.ElevationAu + takeoff.AltitudeAu));
        _orientation = _landingLandedOrientation;
        _landingProgress = takeoff.Progress;
        _landingAltitudeKm = takeoff.AltitudeKm;
        _landingEntryHeat = 0.0;

        if (t >= duration - 1e-12)
        {
            CompleteTakeOff(bodyPosition, t1);
        }
        else
        {
            _landingElapsed = t;
        }
    }

    private void CompleteLanding(Vector3D bodyPosition)
    {
        int bodyIndex = _landingBodyIndex;
        _landingPhase = LandingPhase.Landed;
        _expedition.Land(SystemModel.Body(bodyIndex).Planet, CaptureLandingSnapshot());
        DockedBodyIndex = bodyIndex;
        DockedStation = false;
        _dockOffset = _landingSiteDir * (SystemModel.BodyRadius(bodyIndex) + _landingSite.ElevationAu);
        _position = bodyPosition + _dockOffset;
        _orientation = _landingLandedOrientation;
        _landingElapsed = LandingProfile.DescentDuration;
        _landingProgress = 1.0;
        _landingAltitudeKm = 0.0;
        _landingEntryHeat = 0.0;
        _velocity = Vector3D.Zero;
        _speed = 0.0;
        _angularVelocity = Vector3D.Zero;
        _gForce = Vector3D.Zero;
        _thrustCommand = Vector3D.Zero;
        _rotationCommand = Vector3D.Zero;
        ResetLocalFrame();
        AddNotice(
            NoticeKind.Success,
            "landed",
            "Посадка выполнена: «" + SystemModel.Body(bodyIndex).Planet.Name + "». F — взлёт.");
        OnLandedOnBody(bodyIndex);
    }

    private void CompleteTakeOff(Vector3D bodyPosition, double t1)
    {
        int bodyIndex = _landingBodyIndex;
        double radius = SystemModel.BodyRadius(bodyIndex);
        Vector3D releasePosition = bodyPosition + (_landingSiteDir * (ScaleModelV2.LandingApproachFactor * radius));
        _position = releasePosition;
        _orientation = _landingLandedOrientation;
        DockedBodyIndex = -1;
        DockedStation = false;
        _dockOffset = Vector3D.Zero;
        _landingPhase = LandingPhase.None;
        _landingBodyIndex = -1;
        _landingElapsed = 0.0;
        _landingProgress = 0.0;
        _landingAltitudeKm = 0.0;
        _landingEntryHeat = 0.0;
        _landingStartClearanceAu = 0.0;
        _landingStartDir = Vector3D.Zero;
        _landingSiteDir = Vector3D.Zero;
        _landingSite = default;
        _landingSurfaceGravityG = 0.0;
        _velocity = Vector3D.Zero;
        _speed = 0.0;
        _angularVelocity = Vector3D.Zero;
        _gForce = Vector3D.Zero;
        _thrustCommand = Vector3D.Zero;
        _rotationCommand = Vector3D.Zero;
        ResetLocalFrame();

        // Точка 40R может лежать внутри локального фрейма планеты (для хозяина станции он
        // max(2.5·a_st, 8R) ≫ 40R): тогда корабль сразу привязан к фрейму с нулевой относительной
        // скоростью и не получает скачок скорости планеты на следующем тике.
        if (_flightMode == FlightMode.EliteAligned)
        {
            AttachLocalFrameAtCurrentPosition(t1);
        }

        AddNotice(NoticeKind.Info, "takeoff-complete", "Взлёт выполнен.");
    }

    /// <summary>
    /// Отменяет заход на посадку до точки невозврата: возвращает списанное топливо, оставляет корабль
    /// в текущей точке рельса с текущей ориентацией и нулевой относительной скоростью, после чего
    /// со следующего тика снова работает обычная физика полёта.
    /// </summary>
    private void CancelLanding()
    {
        int bodyIndex = _landingBodyIndex;
        string planetName = bodyIndex >= 0 && bodyIndex < SystemModel.BodyCount
            ? SystemModel.Body(bodyIndex).Planet.Name
            : "?";
        Vector3D position = _position;
        Quaternion orientation = _orientation;
        ResetLanding();
        ResetKinematics();
        _position = position;
        _orientation = orientation;
        Fuel = Math.Min(MaxFuel, Fuel + LandingProfile.LandingFuelCost);
        if (_flightMode == FlightMode.EliteAligned)
        {
            // Корабль уже в зоне планеты: привязываем к её фрейму с нулевой относительной скоростью,
            // иначе первый тик полёта получил бы скачок скорости из-за скорости планеты.
            AttachLocalFrameAtCurrentPosition(SimTime);
        }

        AddNotice(
            NoticeKind.Info,
            "landing-cancelled",
            "Заход на посадку отменён: «" + planetName + "». Топливо возвращено.");
    }

    /// <summary>Горизонтальный единичный вектор курса на поверхности планеты (0° — север, 90° — восток).</summary>
    private static Vector3D HeadingVector(Vector3D up, double headingDeg)
    {
        Vector3D upDirection = up.Length > 1e-12 ? up.Normalized() : ShipAxes.Up;
        Vector3D east = Vector3D.Cross(new Vector3D(0.0, 0.0, 1.0), upDirection);
        east = east.Length > 1e-6 ? east.Normalized() : new Vector3D(1.0, 0.0, 0.0);
        Vector3D north = Vector3D.Cross(upDirection, east).Normalized();
        double angle = headingDeg * (Math.PI / 180.0);
        return ((north * Math.Cos(angle)) + (east * Math.Sin(angle))).Normalized();
    }

    /// <summary>
    /// Строит ориентацию корабля: локальный Forward → <paramref name="forward"/>, локальный Up → <paramref name="up"/>
    /// (ортонормируется). В базисе ядра (Right, Up, Forward) = (+X, +Z, −Y).
    /// </summary>
    private static Quaternion LookRotation(Vector3D forward, Vector3D up)
    {
        Vector3D f = forward.Length > 1e-12 ? forward.Normalized() : ShipAxes.Forward;
        Vector3D u = up - (f * Vector3D.Dot(up, f));
        if (u.Length <= 1e-12)
        {
            Vector3D fallback = Math.Abs(f.Z) < 0.9 ? new Vector3D(0.0, 0.0, 1.0) : new Vector3D(1.0, 0.0, 0.0);
            u = fallback - (f * Vector3D.Dot(fallback, f));
        }

        u = u.Normalized();
        Vector3D r = Vector3D.Cross(u, f);

        // Столбцы матрицы поворота: локальный Right (X) → r, локальный Y (= −Forward) → −f, локальный Up (Z) → u.
        double m00 = r.X, m01 = -f.X, m02 = u.X;
        double m10 = r.Y, m11 = -f.Y, m12 = u.Y;
        double m20 = r.Z, m21 = -f.Z, m22 = u.Z;

        double trace = m00 + m11 + m22;
        Quaternion q;
        if (trace > 0.0)
        {
            double s = Math.Sqrt(trace + 1.0) * 2.0;
            q = new Quaternion(0.25 * s, (m21 - m12) / s, (m02 - m20) / s, (m10 - m01) / s);
        }
        else if (m00 > m11 && m00 > m22)
        {
            double s = Math.Sqrt(1.0 + m00 - m11 - m22) * 2.0;
            q = new Quaternion((m21 - m12) / s, 0.25 * s, (m01 + m10) / s, (m02 + m20) / s);
        }
        else if (m11 > m22)
        {
            double s = Math.Sqrt(1.0 + m11 - m00 - m22) * 2.0;
            q = new Quaternion((m02 - m20) / s, (m01 + m10) / s, 0.25 * s, (m12 + m21) / s);
        }
        else
        {
            double s = Math.Sqrt(1.0 + m22 - m00 - m11) * 2.0;
            q = new Quaternion((m10 - m01) / s, (m02 + m20) / s, (m12 + m21) / s, 0.25 * s);
        }

        return q.Normalized();
    }

    private static double LandingSmooth(double u)
    {
        double x = Math.Clamp(u, 0.0, 1.0);
        return x * x * (3.0 - (2.0 * x));
    }
}
