using DarkSpace.Core.Data;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Simulation.Missions;
using DarkSpace.Core.Simulation.Run;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Physics;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Численная проверка выполнимости контракта за дедлайн с реальной физикой V2:
/// отход от станции, разгон/торможение лимитером, суперкруиз 1 AU/с, посадка 8 с,
/// взлёт 4 с, возврат на станцию и сдача. Без телепортов корабля.
/// </summary>
public sealed class RunFeasibilityTests
{
    private const double Dt = 1.0 / 60.0;
    private const double MaxSpeed = 0.02;

    private static double Steer(WorldSimulation sim, Vector3D targetWorld, ref long sequence, double gain = 14.0)
    {
        SimulationSnapshot snapshot = sim.CaptureSnapshot();
        Vector3D desired = targetWorld - snapshot.Position;
        if (desired.Length < 1e-12)
        {
            return 1.0;
        }

        desired = desired.Normalized();
        Vector3D nose = snapshot.Orientation.Rotate(ShipAxes.Forward);
        double dot = Vector3D.Dot(nose, desired);
        (double f, double r, double u) = ShipAxes.WorldToLocal(snapshot.Orientation, desired);
        double yaw = Math.Clamp(gain * r, -1.0, 1.0);
        double pitch = Math.Clamp(gain * u, -1.0, 1.0);
        if (f < 0.0 && Math.Abs(r) + Math.Abs(u) < 0.1)
        {
            yaw = 1.0;
        }

        sim.Enqueue(new RotateCommand(1, sequence++, pitch, yaw, 0.0));
        return dot;
    }

    private static double SteerToBody(WorldSimulation sim, int bodyIndex, ref long sequence, double gain = 14.0)
    {
        Vector3D target = sim.SystemModel.BodyPosition(bodyIndex, sim.SimTime);
        return Steer(sim, target, ref sequence, gain);
    }

    private static bool IsOutsideBrakingEnvelope(WorldSimulation sim)
    {
        SimulationSnapshot snapshot = sim.CaptureSnapshot();
        double limit = sim.SystemModel.SpeedLimitAt(snapshot.Position, snapshot.SimTime, MaxSpeed);
        return limit >= MaxSpeed - 1e-9;
    }

    private static void FlyOutUntilEnvelopeCleared(WorldSimulation sim, ref long sequence, double maxSeconds, string phase)
    {
        int guard = (int)(maxSeconds / Dt);
        while (guard-- > 0)
        {
            sim.Advance(Dt);
            SimulationSnapshot snapshot = sim.CaptureSnapshot();
            Assert.False(snapshot.Destroyed, $"{phase}: корабль уничтожен при отходе.");
            if (!snapshot.DockedStation && IsOutsideBrakingEnvelope(sim))
            {
                return;
            }
        }

        throw new Xunit.Sdk.XunitException($"{phase}: не удалось выйти из тормозного конверта за {maxSeconds} с.");
    }

    private static void BrakeToStop(WorldSimulation sim, ref long sequence)
    {
        sim.Enqueue(new MoveCommand(1, sequence++, -1.0, 0.0, 0.0));
        int guard = 1200;
        while (guard-- > 0 && sim.Speed > 1e-4)
        {
            sim.Advance(Dt);
        }

        Assert.True(sim.Speed <= 1e-4, $"Не удалось затормозить: speed={sim.Speed}");
        sim.Enqueue(new MoveCommand(1, sequence++, 0.0, 0.0, 0.0));
        sim.Advance(Dt);
    }

    private static void AlignToBody(WorldSimulation sim, int bodyIndex, ref long sequence)
    {
        int guard = 1200;
        while (guard-- > 0)
        {
            double dot = SteerToBody(sim, bodyIndex, ref sequence);
            if (dot > 0.9995)
            {
                return;
            }

            sim.Advance(Dt);
        }

        throw new Xunit.Sdk.XunitException("Не удалось навестись на планету.");
    }

    [Fact]
    public void Delivery_RealAutopilotRoundTrip_CompletesWellWithinDeadlineAndRunLimit()
    {
        WorldSimulation sim = M0TestKit.NewInStationSystem();
        M0TestKit.DockAtStation(sim);
        MissionOffer? found = null;
        foreach (MissionOffer candidate in sim.CaptureSnapshot().MissionOffers)
        {
            if (candidate.Type == MissionType.Delivery)
            {
                found = candidate;
                break;
            }
        }

        Assert.NotNull(found);
        MissionOffer offer = found!;
        M0TestKit.Accept(sim, offer);
        double acceptTime = sim.SimTime;
        double deadline = sim.ActiveMission!.DeadlineSimTime;
        long seq = 10;

        // 1. Отход от станции тягой вперёд до выхода из тормозного конверта.
        sim.Enqueue(new MoveCommand(1, seq++, 1.0, 0.0, 0.0));
        FlyOutUntilEnvelopeCleared(sim, ref seq, 30.0, "отход от станции");

        // 2. Торможение и наведение на планету в обычном полёте.
        BrakeToStop(sim, ref seq);
        AlignToBody(sim, offer.TargetBodyIndex, ref seq);

        // 3. Суперкруиз с непрерывным наведением до автосброса у планеты.
        Assert.True(IsOutsideBrakingEnvelope(sim));
        sim.Enqueue(new SetSupercruiseCommand(1, seq++, true));
        sim.Enqueue(new MoveCommand(1, seq++, 1.0, 0.0, 0.0));
        bool dropped = false;
        int cruiseGuard = 3600;
        while (cruiseGuard-- > 0)
        {
            SteerToBody(sim, offer.TargetBodyIndex, ref seq);
            sim.Advance(Dt);
            SimulationSnapshot snapshot = sim.CaptureSnapshot();
            Assert.False(snapshot.Destroyed, "Корабль уничтожен в суперкруизе.");
            if (!snapshot.Supercruise)
            {
                dropped = true;
                break;
            }
        }

        Assert.True(dropped, "Суперкруиз не выполнил автосброс у планеты.");
        Assert.True(sim.SupercruiseActive == false);

        // 4. Подход в обычном полёте до коридора 40R и посадка (8 с).
        double approachRadius = sim.SystemModel.LandingApproachRadius(offer.TargetBodyIndex);
        bool descentStarted = false;
        int approachGuard = 3600;
        while (approachGuard-- > 0)
        {
            SteerToBody(sim, offer.TargetBodyIndex, ref seq);
            SimulationSnapshot snapshot = sim.CaptureSnapshot();
            double distance = sim.SystemModel.DistanceToBody(offer.TargetBodyIndex, snapshot.Position, snapshot.SimTime);
            if (distance <= approachRadius * 0.8)
            {
                sim.Enqueue(new DockCommand(1, seq++));
                sim.Advance(Dt);
                descentStarted = sim.LandingPhase == LandingPhase.Descent;
                break;
            }

            sim.Advance(Dt);
            Assert.False(sim.Destroyed, "Корабль уничтожен на подходе к планете.");
        }

        Assert.True(descentStarted, "Не удалось войти в коридор посадки 40R.");
        double descentStart = sim.SimTime;
        for (int tick = 0; tick < 480; tick++)
        {
            sim.Advance(Dt);
        }

        Assert.Equal(LandingPhase.Landed, sim.LandingPhase);
        Assert.Equal(MissionStatus.ReadyToReport, sim.ActiveMission!.Status);
        double outboundSeconds = sim.SimTime - acceptTime;
        double descentSeconds = sim.SimTime - descentStart;
        Assert.InRange(descentSeconds, 7.9, 8.1);
        Assert.True(sim.SimTime < deadline, $"Прилёт к планете позже дедлайна: {outboundSeconds:F1} с.");

        // 5. Взлёт (4 с), наведение наружу от планеты и выход из конверта.
        sim.Enqueue(new TakeOffCommand(1, seq++));
        for (int tick = 0; tick < 240; tick++)
        {
            sim.Advance(Dt);
        }

        Assert.Equal(LandingPhase.None, sim.LandingPhase);
        int alignOutGuard = 1200;
        while (alignOutGuard-- > 0)
        {
            Vector3D bodyPosition = sim.SystemModel.BodyPosition(offer.TargetBodyIndex, sim.SimTime);
            Vector3D outward = (sim.CaptureSnapshot().Position - bodyPosition).Normalized();
            double dot = Steer(sim, sim.CaptureSnapshot().Position + outward, ref seq);
            if (dot > 0.999)
            {
                break;
            }

            sim.Advance(Dt);
        }

        sim.Enqueue(new MoveCommand(1, seq++, 1.0, 0.0, 0.0));
        FlyOutUntilEnvelopeCleared(sim, ref seq, 30.0, "взлёт и отход от планеты");

        // 6. Торможение, наведение на станцию, суперкруиз и стыковка (guided capture 0.05 AU).
        BrakeToStop(sim, ref seq);
        int alignStationGuard = 1200;
        while (alignStationGuard-- > 0)
        {
            Vector3D station = sim.SystemModel.StationPosition(sim.SimTime);
            double dot = Steer(sim, station, ref seq);
            if (dot > 0.999)
            {
                break;
            }

            sim.Advance(Dt);
        }

        sim.Enqueue(new SetSupercruiseCommand(1, seq++, true));
        sim.Enqueue(new MoveCommand(1, seq++, 1.0, 0.0, 0.0));
        int returnCruiseGuard = 3600;
        while (returnCruiseGuard-- > 0)
        {
            Vector3D station = sim.SystemModel.StationPosition(sim.SimTime);
            Steer(sim, station, ref seq);
            sim.Advance(Dt);
            SimulationSnapshot snapshot = sim.CaptureSnapshot();
            Assert.False(snapshot.Destroyed, "Корабль уничтожен на обратном пути.");
            if (!snapshot.Supercruise)
            {
                break;
            }
        }

        // После автосброса у планеты-хозяина расстояние до станции обычно уже в зоне 0.05 AU;
        // если нет — подходим в обычном полёте.
        bool docked = false;
        int dockGuard = 3600;
        while (dockGuard-- > 0)
        {
            SimulationSnapshot snapshot = sim.CaptureSnapshot();
            double distance = sim.SystemModel.DistanceToStation(snapshot.Position, snapshot.SimTime);
            if (distance <= sim.SystemModel.StationCaptureRadius * 0.98)
            {
                sim.Enqueue(new DockStationCommand(1, seq++));
                sim.Advance(Dt);
                docked = sim.DockedStation;
                break;
            }

            Vector3D station = sim.SystemModel.StationPosition(sim.SimTime);
            Steer(sim, station, ref seq);
            sim.Advance(Dt);
        }

        Assert.True(docked, "Не удалось состыковаться со станцией на обратном пути.");
        double roundTripSeconds = sim.SimTime - acceptTime;
        SimulationSnapshot completed = sim.CaptureSnapshot();
        Assert.Null(completed.Mission);
        Assert.Equal(1, completed.Run.MissionsCompleted);
        Assert.Equal(offer.RewardCredits, completed.Run.EarnedCredits, precision: 9);
        Assert.Equal(RunStatus.Active, completed.Run.Status);
        Assert.True(roundTripSeconds < offer.DeadlineSeconds,
            $"Полный рейс {roundTripSeconds:F1} с не уложился в дедлайн {offer.DeadlineSeconds:F0} с.");
        Assert.True(roundTripSeconds < WorldSimulation.RunTimeLimitSeconds,
            $"Полный рейс {roundTripSeconds:F1} с не уложился в смену 900 с.");
        // Топливный ребаланс (суперкруиз 0.01 массы/с, посадка 0.75, взлёт 1.25): ручной рейс
        // с посадкой и полным циклом разгон/торможение оставляет комфортный запас ≥ 35 % бака.
        Assert.True(completed.Fuel >= 0.35 * sim.MaxFuel,
            $"После ручного рейса должен остаться запас ≥35 %: осталось {completed.Fuel:F2} из {sim.MaxFuel}.");
        Assert.True(completed.Fuel > 0.0, "Топлива должно хватить на рейс без заправки.");
    }
}
