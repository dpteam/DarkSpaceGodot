using System;
using System.Globalization;
using DarkSpace.Core.Data;
using DarkSpace.Core.Network;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Simulation.Missions;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Physics;
using DarkSpace.Core.Systems.Planets;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты коридора подхода к планетам (<see cref="PlanetApproachGuard"/>): масштаб с радиусом,
/// ручной полёт Elite/Newtonian, автонавигация, предупреждения и совместимость с посадкой.
/// </summary>
/// <remarks>
/// Регрессия бага «нет торможения перед планетой»: на полном газе приращение тяги F/m₀ равно
/// сбросу мягкого лимитера (<see cref="ShipPhysicsProfile.SpeedAcceleration"/>), поэтому скорость
/// не падала и корабль входил в контакт на 0.02 AU/с (вчетверо выше
/// <see cref="LandingProfile.CrashSpeed"/>) — разрушение. Коридор обязан снизить скорость
/// сближения и не пустить в оболочку планеты.
/// </remarks>
public sealed class PlanetApproachGuardTests
{
    private const double Dt = 1.0 / 60.0;

    private static readonly ulong LandingWorldSeed = V2TestKit.FindWorldSeed(
        type => type != PlanetType.GasGiant && type != PlanetType.Ice,
        requireStation: true);

    private static double Clearance(WorldSimulation sim, SimulationSnapshot snapshot, int bodyIndex = 0)
        => sim.SystemModel.DistanceToBody(bodyIndex, snapshot.Position, snapshot.SimTime)
            - sim.SystemModel.BodyRadius(bodyIndex);

    private static double ShellDistance(StarSystemModel model, int bodyIndex)
    {
        double radius = model.BodyRadius(bodyIndex);
        return radius + PlanetApproachGuard.CorridorClearance(radius);
    }

    /// <summary>Ставит корабль над планетой 0 внутри её локального фрейма с заданной скоростью к ней.</summary>
    private static WorldSimulation StartFrameApproach(
        double frameFactor,
        double speed,
        double throttle,
        out Vector3D nose,
        FlightMode mode = FlightMode.EliteAligned)
    {
        var sim = new WorldSimulation(LandingWorldSeed) { FlightMode = mode };
        StarSystemModel model = sim.SystemModel;
        (Vector3D start, Vector3D approachNose) = V2TestKit.PlanetNormalApproach(
            sim,
            0,
            clearance: frameFactor * model.LocalFrameRadius(0));
        nose = approachNose;
        V2TestKit.PlaceAt(sim, start, nose, speed);
        sim.Enqueue(new MoveCommand(1, 0, throttle, 0.0, 0.0));
        return sim;
    }

    // ---------- Чистая математика коридора ----------

    [Fact]
    public void CorridorClearance_ScalesWithRadius_AndHasHullFloor()
    {
        double earth = ScaleModelV2.EarthRadiusAu;
        double jupiter = ScaleModelV2.JupiterRadiusAu;
        V2TestKit.Close(
            PlanetApproachGuard.CorridorRadiusFactor * earth,
            PlanetApproachGuard.CorridorClearance(earth),
            1e-18);
        V2TestKit.Close(
            PlanetApproachGuard.CorridorRadiusFactor * jupiter,
            PlanetApproachGuard.CorridorClearance(jupiter),
            1e-18);
        Assert.True(PlanetApproachGuard.CorridorClearance(jupiter) > PlanetApproachGuard.CorridorClearance(earth));
        V2TestKit.Close(
            PlanetApproachGuard.CorridorHullFactor * ScaleModelV2.HullClearanceAu,
            PlanetApproachGuard.CorridorClearance(1.0e-9),
            1e-18,
            "у карликового тела оболочка не меньше 8 клиренсов корпуса");
        V2TestKit.Close(
            PlanetApproachGuard.CorridorHullFactor * ScaleModelV2.HullClearanceAu,
            PlanetApproachGuard.CorridorClearance(-1.0),
            1e-18,
            "отрицательный радиус прижимается к нулю, оболочка остаётся не меньше 8 клиренсов");
    }

    [Fact]
    public void AllowedClosingSpeed_FollowsBrakingKinematics_AndTapersWithClearance()
    {
        double a = ShipPhysicsProfile.Default.SpeedAcceleration;
        double limit = PlanetApproachGuard.ImpactSpeedLimit;
        double maxSpeed = ShipPhysicsProfile.Default.MaxSpeed;
        double corridor = PlanetApproachGuard.CorridorClearance(ScaleModelV2.EarthRadiusAu);

        V2TestKit.Close(
            limit,
            PlanetApproachGuard.AllowedClosingSpeed(corridor, corridor, a, limit),
            1e-18,
            "на оболочке коридора остаётся только остаток ImpactSpeedLimit");
        V2TestKit.Close(
            limit,
            PlanetApproachGuard.AllowedClosingSpeed(0.0, corridor, a, limit),
            1e-18,
            "внутри оболочки разрешённая скорость не растёт");
        V2TestKit.Close(
            Math.Sqrt((limit * limit) + (2.0 * a * 0.01)),
            PlanetApproachGuard.AllowedClosingSpeed(corridor + 0.01, corridor, a, limit),
            1e-18);

        // Монотонность по зазору: ближе — медленнее.
        double near = PlanetApproachGuard.AllowedClosingSpeed(corridor + 0.005, corridor, a, limit);
        double mid = PlanetApproachGuard.AllowedClosingSpeed(corridor + 0.01, corridor, a, limit);
        double far = PlanetApproachGuard.AllowedClosingSpeed(corridor + 0.02, corridor, a, limit);
        Assert.True(near < mid && mid < far);

        // Тормозной путь с MaxSpeed на масштабе 1 SU: v²/(2a) = 0.04444 AU ≫ радиуса Земли.
        double stopDistance = (maxSpeed * maxSpeed) / (2.0 * a);
        V2TestKit.Close(ScaleModelV2.BrakingEnvelopeClearance, stopDistance, 1e-15);
        V2TestKit.Close(
            Math.Sqrt((maxSpeed * maxSpeed) + (limit * limit)),
            PlanetApproachGuard.AllowedClosingSpeed(corridor + stopDistance, corridor, a, limit),
            1e-15,
            "с MaxSpeed на дистанции торможения разрешённая скорость ≈ MaxSpeed");
    }

    [Fact]
    public void ImpactSpeed_IsZeroWhenStoppable_AndMatchesKinematicsOtherwise()
    {
        double a = ShipPhysicsProfile.Default.SpeedAcceleration;
        double corridor = PlanetApproachGuard.CorridorClearance(ScaleModelV2.EarthRadiusAu);
        double closing = 0.01;
        double stopDistance = (closing * closing) / (2.0 * a);

        Assert.Equal(
            0.0,
            PlanetApproachGuard.ImpactSpeed(closing, corridor + stopDistance + 1e-6, corridor, a),
            precision: 12);
        V2TestKit.Close(0.0, PlanetApproachGuard.ImpactSpeed(0.0, corridor, corridor, a), 1e-18);
        V2TestKit.Close(
            Math.Sqrt((closing * closing) - (2.0 * a * 0.001)),
            PlanetApproachGuard.ImpactSpeed(closing, corridor + 0.001, corridor, a),
            1e-18);

        // Крупнее планета — оболочка дальше от центра, и при том же зазоре до поверхности
        // разрешённая скорость сближения та же: масштабируется именно зазор до оболочки.
        double earthCorridor = PlanetApproachGuard.CorridorClearance(ScaleModelV2.EarthRadiusAu);
        double jupiterCorridor = PlanetApproachGuard.CorridorClearance(ScaleModelV2.JupiterRadiusAu);
        Assert.True(jupiterCorridor > earthCorridor);
        V2TestKit.Close(
            PlanetApproachGuard.AllowedClosingSpeed(earthCorridor + 0.002, earthCorridor, a, 0.02),
            PlanetApproachGuard.AllowedClosingSpeed(jupiterCorridor + 0.002, jupiterCorridor, a, 0.02),
            1e-18);
    }

    [Fact]
    public void Evaluate_BrakesOnlyClosingCourse_AndIsDeterministic()
    {
        StarSystemModel model = V2TestKit.Model(SpectralClass.G, 2);
        double radius = model.BodyRadius(0);
        Vector3D center = model.BodyPosition(0, 0.0);
        Vector3D bodyVelocity = model.BodyVelocity(0, 0.0);
        Vector3D normal = Vector3D.Cross(center, bodyVelocity).Normalized();
        double corridor = PlanetApproachGuard.CorridorClearance(radius);
        double clearance = corridor + 0.005;
        Vector3D position = center + (normal * (radius + clearance));
        double a = ShipPhysicsProfile.Default.SpeedAcceleration;
        double limit = PlanetApproachGuard.ImpactSpeedLimit;
        double allowed = PlanetApproachGuard.AllowedClosingSpeed(clearance, corridor, a, limit);

        // Удаление от планеты (обычный уход с орбиты) не тормозится.
        PlanetApproachGuardResult receding = PlanetApproachGuard.Evaluate(
            model,
            position,
            bodyVelocity + (normal * 0.02),
            0.0,
            a,
            limit);
        Assert.False(receding.Braking);
        Assert.Equal(-1, receding.BodyIndex);

        // Касательный ход (орбита, пролёт мимо) на полной скорости не тормозится.
        Vector3D tangent = Vector3D.Cross(normal, center).Normalized();
        PlanetApproachGuardResult tangential = PlanetApproachGuard.Evaluate(
            model,
            position,
            bodyVelocity + (tangent * 0.02),
            0.0,
            a,
            limit);
        Assert.False(tangential.Braking);

        // Сближение на безопасной скорости не тормозится.
        PlanetApproachGuardResult safe = PlanetApproachGuard.Evaluate(
            model,
            position,
            bodyVelocity - (normal * (allowed * 0.5)),
            0.0,
            a,
            limit);
        Assert.False(safe.Braking);

        // Сближение на полной скорости тормозится, причём детерминированно.
        Vector3D fastInbound = bodyVelocity - (normal * 0.02);
        PlanetApproachGuardResult closing = PlanetApproachGuard.Evaluate(model, position, fastInbound, 0.0, a, limit);
        Assert.True(closing.Braking);
        Assert.Equal(0, closing.BodyIndex);
        Assert.False(closing.CorridorHit);
        V2TestKit.Close(0.02, closing.ClosingSpeedAu, 1e-6);
        V2TestKit.Close(allowed, closing.AllowedClosingSpeedAu, 1e-15);
        Assert.Equal(closing, PlanetApproachGuard.Evaluate(model, position, fastInbound, 0.0, a, limit));
        Assert.Throws<ArgumentNullException>(
            () => PlanetApproachGuard.Evaluate(null!, position, fastInbound, 0.0, a, limit));
    }

    // ---------- Ручной полёт: EliteAligned ----------

    [Fact]
    public void EliteAligned_FrameEntryAtMaxSpeed_FullThrottle_BrakesAndNeverContacts()
    {
        // Воспроизведение бага: вход в локальный фрейм планеты на MaxSpeed (0.02 AU/с) на полном газу.
        // До фикса корабль разрушался о планету на 2–3 тике: тяга компенсировала мягкий лимитер.
        WorldSimulation sim = StartFrameApproach(0.3, ShipPhysicsProfile.Default.MaxSpeed, 1.0, out _);
        StarSystemModel model = sim.SystemModel;
        double shell = ShellDistance(model, 0);
        Xunit.Sdk.XunitException? failure = null;
        double minDistance = double.MaxValue;
        double speedBefore = sim.CaptureSnapshot().Speed;
        double speedAfterFirstGuardTick = double.NaN;
        bool guardEngaged = false;
        for (int tick = 0; tick < 900; tick++)
        {
            try
            {
                sim.Advance(Dt);
                SimulationSnapshot step = sim.CaptureSnapshot();
                Assert.False(step.Destroyed, $"корабль разрушен на тике {tick}");
                Assert.Equal(LandingPhase.None, step.Landing.Phase);
                double distance = model.DistanceToBody(0, step.Position, step.SimTime);
                minDistance = Math.Min(minDistance, distance);
                if (sim.ApproachGuardActive && double.IsNaN(speedAfterFirstGuardTick))
                {
                    guardEngaged = true;
                    speedAfterFirstGuardTick = step.Speed;
                    Assert.True(step.Speed < speedBefore, "коридор обязан снизить скорость на первом же тике");
                }
            }
            catch (Xunit.Sdk.XunitException exception)
            {
                failure = exception;
                break;
            }
        }

        Assert.Null(failure);
        Assert.True(guardEngaged, "коридор подхода должен включиться при сближении на полной скорости");
        Assert.False(sim.Destroyed);
        Assert.True(minDistance >= shell - 1e-9,
            $"корабль не должен входить в оболочку коридора: minDistance={minDistance:E6}, shell={shell:E6}");
        SimulationSnapshot final = sim.CaptureSnapshot();
        Assert.Equal(LandingPhase.None, final.Landing.Phase);
        Assert.Equal(-1, final.DockedBodyIndex);
        Assert.True(final.Speed < 1e-3, $"после остановки у оболочки скорость должна быть мала: {final.Speed:E3}");
        Assert.Contains(final.Notices, notice => notice.Code == "approach-guard" && notice.Kind == NoticeKind.Warning);
        Assert.Contains(
            final.Notices,
            notice => notice.Code == "approach-corridor" && notice.Kind == NoticeKind.Danger);
    }

    [Fact]
    public void EliteAligned_FullThrottleFromStandoff_DeceleratesAlongBrakingCurve()
    {
        // Полный газ всё время: скорость сначала растёт, затем коридор разворачивает её вниз к
        // оболочке. Тяга больше не удерживает скорость: каждый тик под коридором — не рост.
        WorldSimulation sim = StartFrameApproach(0.9, 0.0, 1.0, out _);
        StarSystemModel model = sim.SystemModel;
        double radius = model.BodyRadius(0);
        double corridor = PlanetApproachGuard.CorridorClearance(radius);
        double a = ShipPhysicsProfile.Default.SpeedAcceleration;
        double minClearance = double.MaxValue;
        double previousSpeed = 0.0;
        double peakSpeed = 0.0;
        bool sawDeceleration = false;
        for (int tick = 0; tick < 1800; tick++)
        {
            sim.Advance(Dt);
            SimulationSnapshot step = sim.CaptureSnapshot();
            Assert.False(step.Destroyed, $"корабль разрушен на тике {tick}");
            double clearance = Clearance(sim, step);
            minClearance = Math.Min(minClearance, clearance);
            peakSpeed = Math.Max(peakSpeed, step.Speed);
            if (sim.ApproachGuardActive)
            {
                Assert.True(step.Speed <= previousSpeed + 1e-12,
                    $"под коридором скорость не должна расти: {previousSpeed:E4} -> {step.Speed:E4}");
                Assert.True(step.Speed <= sim.ApproachGuard.AllowedClosingSpeedAu + (3.0 * a * Dt),
                    "скорость выше разрешённой кривой: speed=" + step.Speed.ToString("E4", CultureInfo.InvariantCulture)
                    + ", allowed=" + sim.ApproachGuard.AllowedClosingSpeedAu.ToString("E4", CultureInfo.InvariantCulture));
                if (step.Speed < previousSpeed - 1e-9)
                {
                    sawDeceleration = true;
                }
            }

            previousSpeed = step.Speed;
        }

        Assert.True(sawDeceleration, "должно быть видимое торможение под коридором");
        Assert.True(peakSpeed > 0.002, $"корабль должен был разогнаться до коридора: peak={peakSpeed:E4}");
        Assert.True(minClearance >= corridor - 1e-9,
            $"контакт с планетой не допускается: minClearance={minClearance:E6}, corridor={corridor:E6}");
        Assert.False(sim.Destroyed);
        Assert.Contains(sim.CaptureSnapshot().Notices, notice => notice.Code == "approach-guard");
    }

    [Fact]
    public void Corridor_NeverContacts_EvenAfterStopWithThrottleHeld()
    {
        WorldSimulation sim = StartFrameApproach(0.3, ShipPhysicsProfile.Default.MaxSpeed, 1.0, out _);
        StarSystemModel model = sim.SystemModel;
        double shell = ShellDistance(model, 0);
        for (int tick = 0; tick < 360; tick++)
        {
            sim.Advance(Dt);
            SimulationSnapshot step = sim.CaptureSnapshot();
            Assert.False(step.Destroyed);
            double distance = model.DistanceToBody(0, step.Position, step.SimTime);
            Assert.True(distance >= shell - 1e-9,
                $"тик {tick}: корабль вошёл в оболочку коридора (distance={distance:E6}, shell={shell:E6})");
        }

        // Удержание газа у оболочки не «продавливает» коридор и не копит нарушения.
        SimulationSnapshot final = sim.CaptureSnapshot();
        Assert.Equal(LandingPhase.None, final.Landing.Phase);
        Assert.Equal(-1, final.DockedBodyIndex);
    }

    // ---------- Ручной полёт: Newtonian (Frontier 6DOF) ----------

    [Fact]
    public void Newtonian_HighSpeedApproach_IsStoppedByCorridor_NotDestroyed()
    {
        var sim = new WorldSimulation(LandingWorldSeed) { FlightMode = FlightMode.Newtonian };
        StarSystemModel model = sim.SystemModel;
        double radius = model.BodyRadius(0);
        double shell = ShellDistance(model, 0);
        (Vector3D start, Vector3D nose) = V2TestKit.PlanetNormalApproach(
            sim,
            0,
            clearance: 0.3 * model.LocalFrameRadius(0));
        Vector3D planetVelocity = model.BodyVelocity(0, sim.SimTime);
        sim.InitializeShip(
            start,
            planetVelocity + (nose * ShipPhysicsProfile.Default.MaxSpeed),
            Quaternion.FromToRotation(ShipAxes.Forward, nose),
            Vector3D.Zero);

        double minDistance = double.MaxValue;
        bool guardEngaged = false;
        for (int tick = 0; tick < 900; tick++)
        {
            sim.Advance(Dt);
            SimulationSnapshot step = sim.CaptureSnapshot();
            Assert.False(step.Destroyed, $"корабль разрушен на тике {tick} (Newtonian)");
            double distance = model.DistanceToBody(0, step.Position, step.SimTime);
            minDistance = Math.Min(minDistance, distance);
            guardEngaged |= sim.ApproachGuardActive;
        }

        Assert.True(guardEngaged, "коридор должен работать и в Newtonian");
        Assert.True(minDistance >= shell - 1e-9,
            $"корабль вошёл в оболочку коридора: minDistance={minDistance:E6}, shell={shell:E6}");
        Assert.Equal(LandingPhase.None, sim.LandingPhase);
    }

    [Fact]
    public void Newtonian_OrbitLikeTangentialPass_IsNotBraked()
    {
        // Тангенциальный проход на орбитальной скорости не является сближением: коридор молчит.
        var sim = new WorldSimulation(LandingWorldSeed) { FlightMode = FlightMode.Newtonian };
        StarSystemModel model = sim.SystemModel;
        Vector3D center = model.BodyPosition(0, sim.SimTime);
        Vector3D normal = Vector3D.Cross(center, model.BodyVelocity(0, sim.SimTime)).Normalized();
        Vector3D tangent = Vector3D.Cross(normal, center).Normalized();
        double radius = model.BodyRadius(0);
        double corridor = PlanetApproachGuard.CorridorClearance(radius);
        Vector3D position = center + (normal * (radius + (4.0 * corridor)));
        sim.InitializeShip(
            position,
            model.BodyVelocity(0, sim.SimTime) + (tangent * 0.01),
            Quaternion.FromToRotation(ShipAxes.Forward, tangent),
            Vector3D.Zero);

        for (int tick = 0; tick < 30; tick++)
        {
            sim.Advance(Dt);
            Assert.False(sim.ApproachGuardActive, "касательный ход не должен тормозиться коридором");
        }
    }

    // ---------- Автонавигация ----------

    [Fact]
    public void AutoNav_HighSpeedClosingToPlanet_IsDenied_AndCorridorPreventsContact()
    {
        WorldSimulation sim = StartFrameApproach(0.3, ShipPhysicsProfile.Default.MaxSpeed, 0.0, out _);
        StarSystemModel model = sim.SystemModel;
        double shell = ShellDistance(model, 0);
        sim.Enqueue(new SetTargetCommand(1, 1, 0));
        sim.Enqueue(new SetAutoNavigateCommand(1, 2, true));
        sim.Advance(Dt);
        SimulationSnapshot denied = sim.CaptureSnapshot();
        Assert.False(denied.AutoNav.Active);
        Assert.Equal(AutoNavPhase.Denied, denied.AutoNav.Phase);
        Assert.Equal("brake-distance", denied.AutoNav.Reason);
        Assert.Contains(
            denied.Notices,
            notice => notice.Code == "autonav-denied" && notice.Text.Contains("тормозной путь"));

        // Игрок не сбавил газ и остался на ручном управлении: коридор обязан спасти корабль.
        sim.Enqueue(new MoveCommand(1, 3, 1.0, 0.0, 0.0));
        double minDistance = double.MaxValue;
        for (int tick = 0; tick < 900; tick++)
        {
            sim.Advance(Dt);
            SimulationSnapshot step = sim.CaptureSnapshot();
            Assert.False(step.Destroyed, $"корабль разрушен на тике {tick} после отказа автопилота");
            minDistance = Math.Min(minDistance, model.DistanceToBody(0, step.Position, step.SimTime));
        }

        Assert.True(minDistance >= shell - 1e-9,
            $"после отказа автопилота корабль вошёл в оболочку: minDistance={minDistance:E6}, shell={shell:E6}");
    }

    [Fact]
    public void AutoNav_NormalPlanetApproach_ArrivesWithoutCorridorHit()
    {
        (ulong seed, int systemIndex) = M0TestKit.StationWorld();
        var sim = new WorldSimulation(seed);
        sim.SetCurrentSystem(0, systemIndex);
        double standoff = WorldSimulation.AutoNavPlanetStandoff(sim.SystemModel, 0);
        sim.Enqueue(new SetTargetCommand(1, 1, 0));
        sim.Enqueue(new SetAutoNavigateCommand(1, 2, true));
        sim.Advance(Dt);
        Assert.True(sim.AutoNavActive, "автонавигация к планете должна включиться");
        int guard = (180 * 60) - 1;
        double minClearance = double.MaxValue;
        while (guard-- > 0 && sim.AutoNavActive)
        {
            sim.Advance(Dt);
            SimulationSnapshot step = sim.CaptureSnapshot();
            Assert.False(step.Destroyed, "автонавигация не должна разбивать корабль");
            minClearance = Math.Min(minClearance, Clearance(sim, step));
        }

        SimulationSnapshot done = sim.CaptureSnapshot();
        Assert.Equal(AutoNavPhase.Arrived, done.AutoNav.Phase);
        double distance = sim.SystemModel.DistanceToBody(0, done.Position, done.SimTime);
        Assert.InRange(distance, standoff * 0.95, standoff * 1.03);
        Assert.True(minClearance > PlanetApproachGuard.CorridorClearance(sim.SystemModel.BodyRadius(0)),
            $"штатный заход не должен доходить до оболочки коридора: minClearance={minClearance:E6}");
        Assert.DoesNotContain(done.Notices, notice => notice.Code == "approach-corridor");
    }

    // ---------- Совместимость с посадкой ----------

    [Fact]
    public void CorridorStop_ThenDockCommand_LandsAndTakesOffNormally()
    {
        WorldSimulation sim = StartFrameApproach(0.3, ShipPhysicsProfile.Default.MaxSpeed, 1.0, out _);
        StarSystemModel model = sim.SystemModel;
        double radius = model.BodyRadius(0);
        double shell = ShellDistance(model, 0);
        for (int tick = 0; tick < 120; tick++)
        {
            sim.Advance(Dt);
        }

        SimulationSnapshot stopped = sim.CaptureSnapshot();
        Assert.False(stopped.Destroyed);
        double distanceAtStop = model.DistanceToBody(0, stopped.Position, stopped.SimTime);
        Assert.InRange(distanceAtStop, shell - 1e-9, radius + (10.0 * PlanetApproachGuard.CorridorClearance(radius)));

        // Коридор лежит глубоко внутри коридора посадки 40R: F (DockCommand) по-прежнему запускает снижение.
        Assert.True(distanceAtStop <= model.LandingApproachRadius(0));
        sim.Enqueue(new SetTargetCommand(1, 10, 0));
        sim.Enqueue(new DockCommand(1, 11));
        sim.Advance(Dt);
        Assert.Equal(LandingPhase.Descent, sim.LandingPhase);
        for (int tick = 0; tick < 480; tick++)
        {
            sim.Advance(Dt);
        }

        SimulationSnapshot landed = sim.CaptureSnapshot();
        Assert.False(landed.Destroyed);
        Assert.Equal(LandingPhase.Landed, landed.Landing.Phase);
        Assert.Equal(0, landed.DockedBodyIndex);

        sim.Enqueue(new TakeOffCommand(1, 12));
        sim.Advance(Dt);
        Assert.Equal(LandingPhase.Takeoff, sim.LandingPhase);
        for (int tick = 0; tick < 240 + 5; tick++)
        {
            sim.Advance(Dt);
        }

        SimulationSnapshot lifted = sim.CaptureSnapshot();
        Assert.Equal(LandingPhase.None, lifted.Landing.Phase);
        Assert.False(lifted.Destroyed);
        V2TestKit.Close(
            40.0 * radius,
            model.DistanceToBody(0, lifted.Position, lifted.SimTime),
            1e-9,
            "взлёт возвращает корабль на 40R — вне оболочки коридора");
    }

    // ---------- Отключаемость и детерминизм ----------

    [Fact]
    public void CorridorDisabled_ByEitherSwitch_RestoresLegacyCrash()
    {
        // A: ApproachCorridorEnabled = false — коридор выключен, старое поведение (разрушение) возвращается.
        WorldSimulation off = StartFrameApproach(0.3, ShipPhysicsProfile.Default.MaxSpeed, 1.0, out _);
        off.ApproachCorridorEnabled = false;
        int guard = 0;
        while (!off.Destroyed && guard++ < 600)
        {
            off.Advance(Dt);
        }

        Assert.True(off.Destroyed, "без коридора полный ход в планету по-прежнему разрушает корабль");

        // B: ApproachAssistEnabled = false выключает и мягкий лимитер, и коридор.
        WorldSimulation assistOff = StartFrameApproach(0.3, ShipPhysicsProfile.Default.MaxSpeed, 1.0, out _);
        assistOff.ApproachAssistEnabled = false;
        guard = 0;
        while (!assistOff.Destroyed && guard++ < 600)
        {
            assistOff.Advance(Dt);
        }

        Assert.True(assistOff.Destroyed);
    }

    [Fact]
    public void CorridorBraking_IsDeterministic_SameDigestTwice()
    {
        static (SimulationSnapshot Snapshot, string Digest) Run()
        {
            WorldSimulation sim = StartFrameApproach(0.3, ShipPhysicsProfile.Default.MaxSpeed, 1.0, out _);
            for (int tick = 0; tick < 240; tick++)
            {
                sim.Advance(Dt);
            }

            SimulationSnapshot snapshot = sim.CaptureSnapshot();
            return (snapshot, SnapshotDigest.Compute(snapshot));
        }

        (SimulationSnapshot firstSnapshot, string firstDigest) = Run();
        (SimulationSnapshot secondSnapshot, string secondDigest) = Run();
        Assert.Equal(firstDigest, secondDigest);
        Assert.Equal(MessageCodec.EncodePayload(firstSnapshot), MessageCodec.EncodePayload(secondSnapshot));
    }
}
