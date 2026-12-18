using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Simulation.Missions;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Physics;

namespace DarkSpace.Core.Simulation;

/// <summary>
/// Коридор подхода к планете: масштабируемое радиусом ограничение скорости сближения и
/// геометрическая оболочка, предотвращающая контакт с планетой для любого способа подлёта
/// (ручная тяга в Elite/Frontier, автонавигация, выход из суперкруиза, установка корабля командой).
/// </summary>
/// <remarks>
/// <para>
/// Математика коридора — в <see cref="PlanetApproachGuard"/>; здесь только применение к состоянию
/// корабля. Контур работает по скорости <b>сближения</b> (радиальной к центру тела), поэтому
/// касательный пролёт, орбита и уход от планеты не тормозятся. Ограничение авторитетно: тяга
/// корабля не может компенсировать сброс скорости (в отличие от мягкого лимитера подлёта, где
/// приращение тяги F/m₀ равно сбросу и скорость на полном газе не падает).
/// </para>
/// <para>
/// Корабль, автонавигация и суперкруиз не меняют команды: контур правит только скорость/позицию
/// внутри тика, поэтому снимок, digest, сеть и golden-сценарий не получают новых полей и не меняют
/// формат. Сид/время/культура не читаются — поведение детерминировано.
/// </para>
/// </remarks>
public sealed partial class WorldSimulation
{
    /// <summary>Текущее ограничение коридора подхода к планете, если оно активно.</summary>
    public PlanetApproachGuardResult ApproachGuard { get; private set; } = PlanetApproachGuardResult.None;

    /// <summary>
    /// <see langword="true"/>, если коридор подхода сейчас снижает скорость сближения с планетой.
    /// </summary>
    public bool ApproachGuardActive => ApproachGuard.Braking;

    /// <summary>Пауза между повторными уведомлениями коридора, с модельного времени (антиспам у оболочки).</summary>
    private const double ApproachNoticeCooldownSeconds = 5.0;

    private double _approachGuardNoticeTime = double.NegativeInfinity;
    private double _approachCorridorNoticeTime = double.NegativeInfinity;

    /// <summary>Сбрасывает уведомления коридора (новая смена/установка корабля/смена системы).</summary>
    private void ResetApproachGuard()
    {
        ApproachGuard = PlanetApproachGuardResult.None;
        _approachGuardNoticeTime = double.NegativeInfinity;
        _approachCorridorNoticeTime = double.NegativeInfinity;
    }

    /// <summary>
    /// Оценивает коридор подхода для скорости в активной системе отсчёта (как в снимке мира).
    /// </summary>
    /// <param name="activeVelocity">Скорость корабля в активном фрейме, AU/с.</param>
    /// <param name="timeSeconds">Модельное время, с.</param>
    /// <returns>Самое строгое ограничение по планетам системы.</returns>
    private PlanetApproachGuardResult EvaluatePlanetApproach(Vector3D activeVelocity, double timeSeconds)
    {
        if (!ApproachAssistEnabled || !ApproachCorridorEnabled || Destroyed)
        {
            return PlanetApproachGuardResult.None;
        }

        Vector3D frameVelocity = _frameBodyIndex >= 0 && _frameBodyIndex < SystemModel.BodyCount
            ? SystemModel.BodyVelocity(_frameBodyIndex, timeSeconds)
            : Vector3D.Zero;
        return PlanetApproachGuard.Evaluate(
            SystemModel,
            _position,
            activeVelocity + frameVelocity,
            timeSeconds,
            _profile.SpeedAcceleration,
            PlanetApproachGuard.ImpactSpeedLimit);
    }

    /// <summary>
    /// Публикует ограничение (для HUD/тестов) и пишет предупреждение в ленту, но не чаще раза в
    /// <see cref="ApproachNoticeCooldownSeconds"/> модельных секунд (антиспам при торможении).
    /// </summary>
    /// <param name="guard">Ограничение текущего тика.</param>
    private void PublishPlanetApproach(in PlanetApproachGuardResult guard)
    {
        ApproachGuard = guard;
        if (!guard.Braking)
        {
            return;
        }

        if (SimTime - _approachGuardNoticeTime < ApproachNoticeCooldownSeconds)
        {
            return;
        }

        _approachGuardNoticeTime = SimTime;
        string body = guard.BodyIndex >= 0 && guard.BodyIndex < SystemModel.BodyCount
            ? SystemModel.Body(guard.BodyIndex).Planet.Name
            : "планета";
        AddNotice(
            NoticeKind.Warning,
            "approach-guard",
            "КОРИДОР «" + body.ToUpperInvariant() + "»: скорость сближения "
            + InvariantText.Speed(guard.ClosingSpeedAu) + " выше безопасной "
            + InvariantText.Speed(guard.AllowedClosingSpeedAu) + " на зазоре "
            + InvariantText.Distance(guard.ClearanceAu) + " — торможение включено.");
    }

    /// <summary>
    /// Ограничивает модуль скалярной скорости (EliteAligned) так, чтобы скорость сближения с
    /// планетой не превышала разрешённую. Сброс считается от скорости <i>до</i> тяги и ограничен
    /// физическим тормозным ускорением, поэтому тяга не может его компенсировать, а перегрузка
    /// остаётся в пределах F/m (без скачка в HUD).
    /// </summary>
    /// <param name="startSpeed">Скорость до приращения тяги в этом тике, AU/с.</param>
    /// <param name="speed">Скорость после тяги и мягкого лимитера, AU/с.</param>
    /// <param name="deltaSeconds">Длительность тика, с.</param>
    /// <param name="deceleration">Доступное тормозное ускорение, AU/с².</param>
    /// <param name="guard">Ограничение коридора.</param>
    /// <returns>Скорость после ограничения, AU/с.</returns>
    private static double CapApproachSpeed(
        double startSpeed,
        double speed,
        double deltaSeconds,
        double deceleration,
        in PlanetApproachGuardResult guard)
    {
        if (!guard.Braking)
        {
            return speed;
        }

        double braked = Math.Min(speed, startSpeed) - (Math.Max(0.0, deceleration) * deltaSeconds);
        double floor = guard.AllowedClosingSpeedAu;
        return Math.Max(0.0, Math.Min(speed, Math.Max(floor, braked)));
    }

    /// <summary>
    /// Ограничивает инерциальную скорость (Newtonian/Frontier6DOF): из скорости сближения с планетой
    /// вычитается избыток, касательная составляющая сохраняется.
    /// </summary>
    /// <param name="position">Позиция корабля на конце тика, AU.</param>
    /// <param name="inertialVelocity">Инерциальная скорость корабля, AU/с.</param>
    /// <param name="timeSeconds">Модельное время позиции, с.</param>
    /// <param name="deltaSeconds">Длительность тика, с.</param>
    /// <param name="deceleration">Доступное тормозное ускорение, AU/с².</param>
    /// <param name="guard">Ограничение коридора.</param>
    /// <returns>Скорость после ограничения, AU/с.</returns>
    private Vector3D CapApproachVelocity(
        Vector3D position,
        Vector3D inertialVelocity,
        double timeSeconds,
        double deltaSeconds,
        double deceleration,
        in PlanetApproachGuardResult guard)
    {
        if (!guard.Braking || guard.BodyIndex < 0 || guard.BodyIndex >= SystemModel.BodyCount)
        {
            return inertialVelocity;
        }

        Vector3D relativePosition = position - SystemModel.BodyPosition(guard.BodyIndex, timeSeconds);
        double distance = relativePosition.Length;
        if (distance <= 1e-18)
        {
            return inertialVelocity;
        }

        Vector3D normal = relativePosition * (1.0 / distance);
        Vector3D bodyVelocity = SystemModel.BodyVelocity(guard.BodyIndex, timeSeconds);
        Vector3D relativeVelocity = inertialVelocity - bodyVelocity;
        double closing = -Vector3D.Dot(relativeVelocity, normal);
        double excess = closing - guard.AllowedClosingSpeedAu;
        if (excess <= 0.0)
        {
            return inertialVelocity;
        }

        // Сброс ограничен физическим тормозным ускорением: касательная составляющая сохраняется.
        double removal = Math.Min(excess, Math.Max(0.0, deceleration) * deltaSeconds);
        return relativeVelocity + (normal * removal) + bodyVelocity;
    }

    /// <summary>
    /// Второй рубеж коридора: корабль не входит в оболочку вокруг планеты навстречу ей. Если за тик
    /// он всё же пересёк оболочку (большой шаг, вставка командой, вход в локальный фрейм), он
    /// прижимается к ней, а радиальная составляющая скорости снимается — контакт не наступает.
    /// Корабль, уже оказавшийся внутри оболочки (отмена посадки, установка командой), не
    /// выталкивается наружу: он лишь перестаёт снижаться на текущей высоте.
    /// </summary>
    /// <param name="shipStart">Позиция корабля в начале тика, AU.</param>
    /// <param name="t0">Время начала тика, с.</param>
    /// <param name="t1">Время конца тика, с.</param>
    /// <param name="inertialVelocity">Инерциальная скорость на конце тика, AU/с.</param>
    /// <returns>Инерциальная скорость после возможной коррекции, AU/с.</returns>
    private Vector3D EnforcePlanetApproachCorridor(
        Vector3D shipStart,
        double t0,
        double t1,
        Vector3D inertialVelocity)
    {
        if (!ApproachAssistEnabled || !ApproachCorridorEnabled || Destroyed)
        {
            return inertialVelocity;
        }

        for (int i = 0; i < SystemModel.BodyCount; i++)
        {
            double radius = SystemModel.BodyRadius(i);
            double shell = radius + PlanetApproachGuard.CorridorClearance(radius);
            Vector3D relativeStart = shipStart - SystemModel.BodyPosition(i, t0);
            Vector3D relativeEnd = _position - SystemModel.BodyPosition(i, t1);
            double barrier = Math.Min(shell, relativeStart.Length);
            if (barrier <= radius + ScaleModelV2.HullClearanceAu)
            {
                // Уже в контактной сфере: это случай свип-коллизии, а не коридора.
                continue;
            }

            Vector3D relativeVelocity = inertialVelocity - SystemModel.BodyVelocity(i, t1);
            if (!CollisionSystem.SweepSphere(
                    relativeStart,
                    relativeEnd - relativeStart,
                    barrier,
                    out _,
                    out Vector3D normal))
            {
                continue;
            }

            // Скорость сближения — по нормали точки входа в оболочку (а не по конечной позиции:
            // при большом шаге корабль может пройти центр тела и оказаться «уже удаляющимся»).
            double closing = Math.Max(0.0, -Vector3D.Dot(relativeVelocity, normal));
            if (closing <= 0.0)
            {
                // Удаление/касательный ход: коридор не мешает выйти из оболочки.
                continue;
            }

            _position = SystemModel.BodyPosition(i, t1) + (normal * (barrier + ContactSurfaceEpsilon));
            Vector3D tangential = relativeVelocity - (normal * Vector3D.Dot(relativeVelocity, normal));
            if (_flightMode == FlightMode.Newtonian)
            {
                _velocity = tangential + SystemModel.BodyVelocity(i, t1);
                _speed = _velocity.Length;
            }
            else
            {
                // В EliteAligned скорость всегда вдоль носа: остаётся только касательная часть.
                _speed = Math.Min(_speed, tangential.Length);
                _velocity = _orientation.Rotate(ShipAxes.Forward) * _speed;
            }

            SyncFrameOffsetAfterContact(t1);
            inertialVelocity = _flightMode == FlightMode.Newtonian
                ? _velocity
                : _velocity + (_frameBodyIndex >= 0 ? SystemModel.BodyVelocity(_frameBodyIndex, t1) : Vector3D.Zero);

            if (SimTime - _approachCorridorNoticeTime >= ApproachNoticeCooldownSeconds)
            {
                _approachCorridorNoticeTime = SimTime;
                AddNotice(
                    NoticeKind.Danger,
                    "approach-corridor",
                    "КОРИДОР «" + SystemModel.Body(i).Planet.Name.ToUpperInvariant()
                    + "»: контакт предотвращён на скорости "
                    + InvariantText.Speed(closing) + " — вход в оболочку остановлен (посадка — F).");
            }

            return inertialVelocity;
        }

        return inertialVelocity;
    }
}
