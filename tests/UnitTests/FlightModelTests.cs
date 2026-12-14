using DarkSpace.Core.Data;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Physics;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты модели полёта: кватернионы ориентации, угловая динамика и тяга вдоль носа.
/// </summary>
/// <remarks>
/// Проверяются математические свойства (норма кватерниона, сохранение длины при повороте) и
/// игровые принципы Frontier: тяга идёт вдоль носа, вращение обладает инерцией и без стабилизаторов
/// сохраняет угловой момент.
/// </remarks>
public sealed class FlightModelTests
{
    private const double Dt = 1.0 / 120.0;

    // ---------- Кватернионы ----------

    [Fact]
    public void Quaternion_Rotate_PreservesLength()
    {
        var q = new Quaternion(0.5, 0.5, 0.5, 0.5); // норма 1
        var v = new Vector3D(3.0, -2.0, 5.0);
        double before = v.Length;
        double after = q.Rotate(v).Length;
        Assert.Equal(before, after, precision: 9);
    }

    [Fact]
    public void Quaternion_Identity_DoesNothing()
    {
        var v = new Vector3D(1.0, 2.0, 3.0);
        Assert.Equal(v, Quaternion.Identity.Rotate(v));
    }

    [Fact]
    public void Quaternion_Rotation90AboutZ_MapsXToY()
    {
        var q = Quaternion.FromAxisAngle(new Vector3D(0.0, 0.0, 1.0), Math.PI / 2.0);
        Vector3D r = q.Rotate(new Vector3D(1.0, 0.0, 0.0));
        Assert.Equal(0.0, r.X, precision: 9);
        Assert.Equal(1.0, r.Y, precision: 9);
        Assert.Equal(0.0, r.Z, precision: 9);
    }

    [Fact]
    public void Quaternion_Integrate_KeepsUnitLength()
    {
        Quaternion q = Quaternion.Identity;
        var omega = new Vector3D(0.7, -0.3, 0.5);
        for (int i = 0; i < 1000; i++)
        {
            q = q.Integrate(omega, Dt);
        }

        Assert.Equal(1.0, q.Length, precision: 9);
    }

    // ---------- Тяга вдоль носа ----------

    [Fact]
    public void NoseThrust_WithRotatedOrientation_AcceleratesAlongNose()
    {
        var sim = new WorldSimulation(1);

        // Разворачиваем корабль: нос уходит из исходного направления в сторону.
        var q = Quaternion.FromAxisAngle(new Vector3D(0.0, 0.0, 1.0), -Math.PI / 2.0);
        sim.InitializeShip(WorldSimulation.ShipSpawn, Vector3D.Zero, q, Vector3D.Zero);

        sim.Enqueue(new MoveCommand(1, 0, 1.0, 0.0, 0.0));
        for (int i = 0; i < 60; i++)
        {
            sim.Advance(Dt);
        }

        SimulationSnapshot s = sim.CaptureSnapshot();
        Vector3D nose = s.Orientation.Rotate(ShipAxes.Forward);
        Assert.True(s.Velocity.Length > 0);
        Assert.True(Vector3D.Dot(s.Velocity, nose) > 0, "Скорость должна быть направлена вдоль носа корабля.");
    }

    // ---------- Угловая динамика ----------

    [Fact]
    public void Rotation_ChangesOrientation()
    {
        var sim = new WorldSimulation(1);
        sim.InitializeShip(WorldSimulation.ShipSpawn, Vector3D.Zero);
        Quaternion start = sim.Orientation;

        sim.Enqueue(new RotateCommand(1, 0, 0.0, 0.0, 1.0)); // крен
        for (int i = 0; i < 30; i++)
        {
            sim.Advance(Dt);
        }

        Assert.NotEqual(start, sim.Orientation);
        Assert.True(sim.AngularVelocity.Length > 0);
    }

    [Fact]
    public void AngularMomentum_IsConserved_WithoutStabilizers()
    {
        // При отключённых стабилизаторах свободное вращение сохраняет угловую скорость (угловой момент).
        var sim = new WorldSimulation(1) { AngularAssistDamping = 0.0 };
        sim.InitializeShip(WorldSimulation.ShipSpawn, Vector3D.Zero);

        sim.Enqueue(new RotateCommand(1, 0, 0.4, 0.0, 0.0));
        sim.Advance(Dt);
        sim.Enqueue(new RotateCommand(1, 1, 0.0, 0.0, 0.0)); // отпускаем управление
        sim.Advance(Dt);

        Vector3D h0 = sim.AngularVelocity;
        Assert.True(h0.Length > 0);

        for (int i = 0; i < 500; i++)
        {
            sim.Advance(Dt);
        }

        Vector3D h1 = sim.AngularVelocity;
        Assert.Equal(h0.X, h1.X, precision: 9);
        Assert.Equal(h0.Y, h1.Y, precision: 9);
        Assert.Equal(h0.Z, h1.Z, precision: 9);
    }

    [Fact]
    public void Stabilizers_BringRotationToRest()
    {
        var sim = new WorldSimulation(1) { AngularAssistDamping = ShipPhysicsProfile.Default.AngularDamping };
        sim.InitializeShip(WorldSimulation.ShipSpawn, Vector3D.Zero);

        sim.Enqueue(new RotateCommand(1, 0, 0.5, 0.0, 0.0));
        for (int i = 0; i < 20; i++)
        {
            sim.Advance(Dt);
        }

        sim.Enqueue(new RotateCommand(1, 1, 0.0, 0.0, 0.0));
        for (int i = 0; i < 600; i++)
        {
            sim.Advance(Dt);
        }

        Assert.True(sim.AngularVelocity.Length < 0.01, "Стабилизаторы должны гасить вращение.");
    }

    [Fact]
    public void Determinism_FlightModel_IsStable()
    {
        Assert.Equal(RunFlight(), RunFlight());
    }

    // ---------- Эффективность осей и отклик ----------

    [Fact]
    public void Elite_ApproachGovernor_LimitsSpeedNearStation()
    {
        ulong seed = V2TestKit.FindWorldSeed(_ => true, requireStation: true);
        var sim = new WorldSimulation(seed);
        Assert.True(sim.SystemModel.HasStation);
        Vector3D station = sim.SystemModel.StationPosition(sim.SimTime);
        Vector3D host = sim.SystemModel.BodyPosition(sim.SystemModel.Station!.HostBodyIndex, sim.SimTime);
        Vector3D outward = (station - host).Normalized();
        // 0.01 AU от станции — внутри тормозного конверта (c_norm = 0.04444 AU), но вне дока.
        Vector3D start = station + (outward * 0.01);
        Vector3D tangent = Vector3D.Cross(outward, new Vector3D(0.0, 0.0, 1.0));
        tangent = tangent.Length > 1e-9 ? tangent.Normalized() : new Vector3D(1.0, 0.0, 0.0);
        V2TestKit.PlaceAt(sim, start, tangent, speed: 0.0);
        double limit = sim.SystemModel.SpeedLimitAt(start, sim.SimTime, ShipPhysicsProfile.Default.MaxSpeed);
        Assert.True(limit < ShipPhysicsProfile.Default.MaxSpeed);

        sim.Enqueue(new MoveCommand(1, 0, 1.0, 0.0, 0.0));
        for (int i = 0; i < 180; i++)
        {
            sim.Advance(Dt);
            SimulationSnapshot step = sim.CaptureSnapshot();
            if (!step.Destroyed && sim.SupercruiseActive == false)
            {
                double stepLimit = sim.SystemModel.SpeedLimitAt(step.Position, step.SimTime, ShipPhysicsProfile.Default.MaxSpeed);
                Assert.True(step.Speed <= stepLimit + (2.0 * ShipPhysicsProfile.Default.SpeedAcceleration * Dt) + 1e-9,
                    $"Лимитер пропустил скорость {step.Speed} выше предела {stepLimit}.");
            }
        }

        SimulationSnapshot snapshot = sim.CaptureSnapshot();
        Assert.False(snapshot.Destroyed);
        double finalLimit = sim.SystemModel.SpeedLimitAt(snapshot.Position, snapshot.SimTime, ShipPhysicsProfile.Default.MaxSpeed);
        Assert.True(limit < ShipPhysicsProfile.Default.MaxSpeed);
        Assert.True(finalLimit < ShipPhysicsProfile.Default.MaxSpeed);
        double tolerance = 2.0 * ShipPhysicsProfile.Default.SpeedAcceleration * Dt + 1e-9;
        // Корабль стартует с нуля и разгоняется F/m: к 1.5 с он либо уже на кривой, либо ещё нет,
        // но никогда не превышает локальный предел (проверялось на каждом тике выше).
        Assert.True(sim.Speed > 0.001);
        Assert.True(sim.Speed <= finalLimit + tolerance, $"speed={sim.Speed}, limit={finalLimit}");
        // За 1.5 с полной тяги F/m: Δv = v_e·ln(m₀/(m₀ − mdot·t)) = 0.54·ln(100/98.75) ≈ 0.0067925 AU/с
        // (ниже локального предела, поэтому лимитер ещё не ограничивает).
        double expectedDeltaV = ShipPhysicsProfile.Default.ExhaustVelocity * Math.Log(100.0 / 98.75);
        V2TestKit.Close(expectedDeltaV, sim.Speed, 1e-5, "разгон F/m по Циолковскому за 1.5 с");
    }

    [Fact]
    public void Elite_ApproachGovernor_DoesNotApplyInNewtonian()
    {
        ulong seed = V2TestKit.FindWorldSeed(_ => true, requireStation: true);
        var sim = new WorldSimulation(seed) { FlightMode = FlightMode.Newtonian };
        Vector3D station = sim.SystemModel.StationPosition(sim.SimTime);
        Vector3D host = sim.SystemModel.BodyPosition(sim.SystemModel.Station!.HostBodyIndex, sim.SimTime);
        Vector3D outward = (station - host).Normalized();
        sim.InitializeShip(station + (outward * 0.02), Vector3D.Zero);

        sim.Enqueue(new MoveCommand(1, 0, 1.0, 0.0, 0.0));
        for (int i = 0; i < 60; i++) // 0.5 с при dt = 1/120
        {
            sim.Advance(Dt);
        }

        // В Newtonian ограничитель подлёта не режет скорость: a₀ = F/m₀ = 0.0045 AU/с², за 0.5 с ≈ 0.00225.
        Assert.False(sim.Destroyed);
        Assert.True(sim.Speed > 0.002, $"В Newtonian ограничитель подлёта не должен резать скорость (speed={sim.Speed:R}).");
    }

    [Fact]
    public void Quaternion_FromToRotation_AlignsDirections()
    {
        var from = ShipAxes.Forward;
        var to = new Vector3D(0.3, 0.5, -0.8);
        Quaternion q = Quaternion.FromToRotation(from, to);
        Vector3D rotated = q.Rotate(from);

        Assert.Equal(1.0, q.Length, precision: 12);
        Assert.Equal(to.Normalized().X, rotated.X, precision: 12);
        Assert.Equal(to.Normalized().Y, rotated.Y, precision: 12);
        Assert.Equal(to.Normalized().Z, rotated.Z, precision: 12);
    }

    [Fact]
    public void Quaternion_FromToRotation_HandlesOppositeAndParallel()
    {
        Assert.Equal(Quaternion.Identity, Quaternion.FromToRotation(ShipAxes.Forward, ShipAxes.Forward));
        Vector3D opposite = ShipAxes.Forward * -1.0;
        Quaternion q = Quaternion.FromToRotation(ShipAxes.Forward, opposite);
        Assert.Equal(1.0, q.Length, precision: 12);
        Assert.True(Vector3D.Dot(q.Rotate(ShipAxes.Forward), opposite) > 0.999,
            "Разворот на 180° должен совпасть с противоположным направлением.");
    }

    [Fact]
    public void GForce_IsReportedInSnapshot()
    {
        var sim = new WorldSimulation(1) { ApproachAssistEnabled = false };
        sim.InitializeShip(WorldSimulation.ShipSpawn, Vector3D.Zero);
        sim.Enqueue(new MoveCommand(1, 0, 1.0, 0.0));
        for (int i = 0; i < 30; i++)
        {
            sim.Advance(Dt);
        }

        Assert.True(sim.CaptureSnapshot().GForce.Length > 0.0,
            "При разгоне перегрузка должна быть ненулевой.");
    }

    [Fact]
    public void GForce_ResetsOnNewSystem()
    {
        var sim = new WorldSimulation(1) { ApproachAssistEnabled = false };
        sim.InitializeShip(WorldSimulation.ShipSpawn, Vector3D.Zero);
        sim.Enqueue(new MoveCommand(1, 0, 1.0, 0.0));
        for (int i = 0; i < 30; i++)
        {
            sim.Advance(Dt);
        }

        sim.SetCurrentSystem(0, 1);
        Assert.Equal(0.0, sim.GForceMagnitude);
    }

    [Fact]
    public void Spawn_FacesPrimaryLandmark()
    {
        var sim = new WorldSimulation(1);
        Vector3D nose = sim.Orientation.Rotate(ShipAxes.Forward);
        Vector3D position = sim.CaptureSnapshot().Position;
        Vector3D target = sim.SystemModel.HasStation
            ? sim.SystemModel.StationPosition(0.0)
            : Vector3D.Zero;

        Assert.True(Vector3D.Dot(nose, (target - position).Normalized()) > 0.999,
            "На старте нос должен смотреть на станцию (или на звезду, если станции нет).");
        Assert.True((position - target).Length > SystemScale.StationRadius,
            "Корабль не должен спавниться внутри станции.");
    }

    [Fact]
    public void PositivePitch_RaisesNose()
    {
        var sim = new WorldSimulation(1);
        // Стартовая ориентация смотрит на звезду, поэтому «вверх» берём из локальной системы корабля.
        Vector3D upBefore = sim.Orientation.Rotate(ShipAxes.Up);
        double before = Vector3D.Dot(sim.Orientation.Rotate(ShipAxes.Forward), upBefore);

        sim.Enqueue(new RotateCommand(1, 0, 1.0, 0.0, 0.0));
        for (int i = 0; i < 30; i++)
        {
            sim.Advance(Dt);
        }

        double after = Vector3D.Dot(sim.Orientation.Rotate(ShipAxes.Forward), upBefore);
        Assert.True(after > before + 0.01,
            $"+pitch должен поднимать нос: dot {before:0.000} → {after:0.000}.");
    }

    [Fact]
    public void PositiveRoll_BanksRight()
    {
        var sim = new WorldSimulation(1);
        Vector3D rightBefore = sim.Orientation.Rotate(ShipAxes.Right);
        double before = Vector3D.Dot(sim.Orientation.Rotate(ShipAxes.Up), rightBefore);

        sim.Enqueue(new RotateCommand(1, 0, 0.0, 0.0, 1.0));
        for (int i = 0; i < 30; i++)
        {
            sim.Advance(Dt);
        }

        double after = Vector3D.Dot(sim.Orientation.Rotate(ShipAxes.Up), rightBefore);
        Assert.True(after > before + 0.01,
            $"+roll должен кренить вправо: dot {before:0.000} → {after:0.000}.");
    }

    [Fact]
    public void PositiveYaw_TurnsRight()
    {
        var sim = new WorldSimulation(1);
        Vector3D rightBefore = sim.Orientation.Rotate(ShipAxes.Right);
        double before = Vector3D.Dot(sim.Orientation.Rotate(ShipAxes.Forward), rightBefore);

        sim.Enqueue(new RotateCommand(1, 0, 0.0, 1.0, 0.0));
        for (int i = 0; i < 30; i++)
        {
            sim.Advance(Dt);
        }

        double after = Vector3D.Dot(sim.Orientation.Rotate(ShipAxes.Forward), rightBefore);
        Assert.True(after > before + 0.01,
            $"+yaw должен поворачивать вправо: dot {before:0.000} → {after:0.000}.");
    }

    [Fact]
    public void Pitch_IsStrongerThanYaw_LikeClassicElite()
    {
        double pitchAngle = TurnAngle(pitch: 1.0, yaw: 0.0);
        double yawAngle = TurnAngle(pitch: 0.0, yaw: 1.0);

        Assert.True(pitchAngle > yawAngle * 2.0,
            $"Тангаж должен быть заметно сильнее рыскания: pitch={pitchAngle:0.000}, yaw={yawAngle:0.000}.");
        Assert.True(yawAngle > 0.0);
    }

    [Fact]
    public void Stabilizers_ReachCommandedTurnRateQuickly()
    {
        var sim = new WorldSimulation(1);
        sim.Enqueue(new RotateCommand(1, 0, 1.0, 0.0, 0.0));
        for (int i = 0; i < 60; i++) // 0.5 с
        {
            sim.Advance(Dt);
        }

        double expected = ShipPhysicsProfile.Default.MaxAngularRate * ShipPhysicsProfile.Default.PitchAuthority;
        Assert.InRange(sim.AngularVelocity.Length, expected * 0.99, expected * 1.001);
    }

    [Fact]
    public void Stabilizers_StopRotationPromptly_WhenControlReleased()
    {
        var sim = new WorldSimulation(1);
        sim.Enqueue(new RotateCommand(1, 0, 1.0, 0.0, 0.0));
        for (int i = 0; i < 30; i++)
        {
            sim.Advance(Dt);
        }

        sim.Enqueue(new RotateCommand(1, 1, 0.0, 0.0, 0.0));
        for (int i = 0; i < 60; i++) // ещё 0.5 с
        {
            sim.Advance(Dt);
        }

        Assert.True(sim.AngularVelocity.Length < 0.01, "Стабилизаторы должны быстро гасить вращение.");
    }

    private static double TurnAngle(double pitch, double yaw)
    {
        var sim = new WorldSimulation(1);
        Vector3D start = sim.Orientation.Rotate(ShipAxes.Forward);
        sim.Enqueue(new RotateCommand(1, 0, pitch, yaw, 0.0));
        for (int i = 0; i < 120; i++)
        {
            sim.Advance(Dt);
        }

        Vector3D end = sim.Orientation.Rotate(ShipAxes.Forward);
        return Math.Acos(Math.Clamp(Vector3D.Dot(start, end), -1.0, 1.0));
    }

    // ---------- Элитовская модель ----------

    [Fact]
    public void Elite_SpeedIsCappedAtMax()
    {
        // Approach assist у станции ограничивает скорость ниже MaxSpeed — отключаем его,
        // чтобы проверить именно глобальный предел 4 SU/с.
        var sim = new WorldSimulation(1) { ApproachAssistEnabled = false };
        sim.InitializeShip(WorldSimulation.ShipSpawn, Vector3D.Zero);
        Assert.Equal(FlightMode.EliteAligned, sim.FlightMode);

        sim.Enqueue(new MoveCommand(1, 0, 1.0, 0.0, 0.0));
        for (int i = 0; i < 2000; i++)
        {
            sim.Advance(1.0 / 60.0);
        }

        V2TestKit.Close(ShipPhysicsProfile.Default.MaxSpeed, sim.CaptureSnapshot().Speed, 1e-12);
        Assert.False(sim.Destroyed);
    }

    [Fact]
    public void Elite_NoThrust_SpeedStaysConstant()
    {
        var sim = new WorldSimulation(1) { ApproachAssistEnabled = false };
        sim.InitializeShip(WorldSimulation.ShipSpawn, Vector3D.Zero);

        sim.Enqueue(new MoveCommand(1, 0, 1.0, 0.0, 0.0));
        for (int i = 0; i < 60; i++)
        {
            sim.Advance(1.0 / 60.0);
        }

        double speed = sim.CaptureSnapshot().Speed;
        Assert.True(speed > 0.001);

        // Отпускаем тягу — в вакууме (элитовская модель) скорость сохраняется.
        sim.Enqueue(new MoveCommand(1, 1, 0.0, 0.0, 0.0));
        for (int i = 0; i < 300; i++)
        {
            sim.Advance(1.0 / 60.0);
        }

        V2TestKit.Close(speed, sim.CaptureSnapshot().Speed, 1e-12);
    }

    [Fact]
    public void Elite_VelocityIsAlignedWithNose()
    {
        var sim = new WorldSimulation(1);
        sim.InitializeShip(WorldSimulation.ShipSpawn, Vector3D.Zero);
        sim.Enqueue(new RotateCommand(1, 0, 0.3, 0.2, 0.4));
        sim.Enqueue(new MoveCommand(1, 1, 1.0, 0.0, 0.0));
        for (int i = 0; i < 200; i++)
        {
            sim.Advance(1.0 / 60.0);
        }

        SimulationSnapshot s = sim.CaptureSnapshot();
        Vector3D nose = s.Orientation.Rotate(ShipAxes.Forward);
        Assert.True(s.Velocity.Length > 0);
        // Скорость строго вдоль носа (параллельна).
        double cos = Vector3D.Dot(s.Velocity.Normalized(), nose);
        Assert.Equal(1.0, cos, precision: 6);
    }

    [Fact]
    public void Elite_Turning_KeepsSpeedButChangesDirection()
    {
        // Ограничитель подлёта выключаем: тест про чистую кинематику разворота.
        var sim = new WorldSimulation(1) { ApproachAssistEnabled = false };
        sim.InitializeShip(WorldSimulation.ShipSpawn, Vector3D.Zero);

        // Разгон.
        sim.Enqueue(new MoveCommand(1, 0, 1.0, 0.0, 0.0));
        for (int i = 0; i < 120; i++)
        {
            sim.Advance(1.0 / 60.0);
        }

        SimulationSnapshot before = sim.CaptureSnapshot();
        Vector3D dirBefore = before.Velocity.Normalized();
        double speedBefore = before.Speed;
        Assert.True(speedBefore > 0);

        // Отпускаем тягу (иначе скорость растёт до MaxSpeed) и разворачиваемся
        // тангажом (крен задаёт только «банк», направление меняет тангаж).
        sim.Enqueue(new MoveCommand(1, 1, 0.0, 0.0, 0.0));
        sim.Enqueue(new RotateCommand(1, 2, 1.0, 0.0, 0.0));
        for (int i = 0; i < 120; i++)
        {
            sim.Advance(1.0 / 60.0);
        }

        SimulationSnapshot after = sim.CaptureSnapshot();
        Vector3D dirAfter = after.Velocity.Normalized();

        V2TestKit.Close(speedBefore, after.Speed, 1e-12); // скорость та же
        Assert.True(Vector3D.Dot(dirBefore, dirAfter) < 0.999, "Направление движения должно измениться после разворота.");
    }

    [Fact]
    public void Elite_LateralThrust_IsIgnored()
    {
        var sim = new WorldSimulation(1);
        sim.Enqueue(new MoveCommand(1, 0, 0.0, 1.0, 1.0)); // только боковые/вертикальные
        for (int i = 0; i < 120; i++)
        {
            sim.Advance(1.0 / 60.0);
        }

        Assert.Equal(0.0, sim.CaptureSnapshot().Speed, precision: 9);
    }

    private static string RunFlight()
    {
        var sim = new WorldSimulation(0x51A7UL) { ApproachAssistEnabled = false };
        sim.InitializeShip(WorldSimulation.ShipSpawn, Vector3D.Zero);
        sim.Enqueue(new RotateCommand(1, 0, -0.3, 0.2, 0.1));
        sim.Enqueue(new MoveCommand(1, 1, 0.8, 0.1, -0.2));
        for (int i = 0; i < 200; i++)
        {
            sim.Advance(Dt);
            if (i == 100)
            {
                sim.Enqueue(new RotateCommand(1, 2, 0.0, 0.0, 0.0));
            }
        }

        SimulationSnapshot s = sim.CaptureSnapshot();
        return $"{s.Tick}|{s.Position.X:0.0000},{s.Position.Y:0.0000},{s.Position.Z:0.0000}|" +
               $"{s.Orientation.X:0.0000},{s.Orientation.Y:0.0000},{s.Orientation.Z:0.0000},{s.Orientation.W:0.0000}|" +
               $"{s.Velocity.Length:0.0000}";
    }
}
