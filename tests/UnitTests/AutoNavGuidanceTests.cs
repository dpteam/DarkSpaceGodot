using System;
using System.Collections.Generic;
using System.Linq;
using DarkSpace.Core.Data;
using DarkSpace.Core.Network;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Simulation.Missions;
using DarkSpace.Core.Systems.Physics;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Инварианты автонавигации на масштабе 1 SU: тормозная кривая, отсутствие проскока и столкновений,
/// отсутствие раскачки курса (демпфированный закон наведения) и детерминизм.
/// </summary>
public sealed class AutoNavGuidanceTests
{
    private const double Dt = 1.0 / 60.0;

    private static WorldSimulation NewStationSim()
    {
        (ulong seed, int systemIndex) = M0TestKit.StationWorld();
        var sim = new WorldSimulation(seed);
        sim.SetCurrentSystem(0, systemIndex);
        return sim;
    }

    private static double ShipSpeed(SimulationSnapshot snapshot) => snapshot.Speed;

    // ------------------------------------------------------------------ чистая математика

    [Fact]
    public void BrakingSpeed_InvertsStoppingDistance_AndKeepsMargin()
    {
        const double deceleration = 0.0045;
        const double margin = 0.8;
        foreach (double speed in new[] { 0.001, 0.006, 0.02, 0.05 })
        {
            double distance = AutoNavGuidance.StoppingDistance(speed, deceleration);
            Assert.Equal(speed * speed / (2.0 * deceleration), distance, 12);
            double allowed = AutoNavGuidance.BrakingSpeed(distance, deceleration, margin);
            Assert.True(allowed < speed, "с запасом 0.8 допустимая скорость ниже исходной.");
            Assert.True(allowed <= speed * Math.Sqrt(margin) + 1e-15);
        }

        Assert.Equal(0.0, AutoNavGuidance.BrakingSpeed(0.0, deceleration, margin));
        Assert.Equal(0.0, AutoNavGuidance.BrakingSpeed(-1.0, deceleration, margin));
        Assert.Equal(0.0, AutoNavGuidance.StoppingDistance(0.02, 0.0));
        Assert.True(AutoNavGuidance.BrakingSpeed(0.01, deceleration, margin)
            < AutoNavGuidance.BrakingSpeed(0.02, deceleration, margin));
    }

    [Fact]
    public void PathSpeed_IsLimitedByBrakingAndByTurnRate()
    {
        const double deceleration = 0.0045;
        const double turnRate = 1.064;
        // Вблизи точки стоянки решает тормозная кривая, вдали — предел по скорости поворота.
        double near = AutoNavGuidance.PathSpeed(
            remainingAu: 1.0e-3,
            distanceAu: 1.0e-2,
            deceleration,
            AutoNavGuidance.BrakeMargin,
            turnRate,
            AutoNavGuidance.TrackingRateFraction);
        Assert.Equal(AutoNavGuidance.BrakingSpeed(1.0e-3, deceleration, AutoNavGuidance.BrakeMargin), near, 15);

        double far = AutoNavGuidance.PathSpeed(
            remainingAu: 1.0e-2,
            distanceAu: 1.0e-2,
            deceleration,
            AutoNavGuidance.BrakeMargin,
            turnRate,
            AutoNavGuidance.TrackingRateFraction);
        Assert.Equal(
            AutoNavGuidance.TrackingSpeed(1.0e-2, turnRate, AutoNavGuidance.TrackingRateFraction),
            far,
            15);
        Assert.True(far <= 1.0e-2 * turnRate);
    }

    [Fact]
    public void CanStopBeforeSurface_UsesStoppingDistanceAndSafetyMargin()
    {
        const double deceleration = 0.0045;
        const double speed = 0.02;
        double stopping = AutoNavGuidance.StoppingDistance(speed, deceleration);
        Assert.True(AutoNavGuidance.CanStopBeforeSurface(speed, deceleration, stopping * 1.1, 0.0));
        Assert.False(AutoNavGuidance.CanStopBeforeSurface(speed, deceleration, stopping * 0.9, 0.0));
        Assert.False(AutoNavGuidance.CanStopBeforeSurface(speed, deceleration, stopping * 1.05, stopping * 0.2));
        Assert.True(AutoNavGuidance.CanStopBeforeSurface(0.0, deceleration, 0.0, 0.0));
    }

    [Fact]
    public void CollisionMargin_ScalesWithRadius_AndHasFloor()
    {
        Assert.Equal(
            AutoNavGuidance.CollisionMarginMinimum,
            AutoNavGuidance.CollisionMargin(0.0),
            15);
        double planet = AutoNavGuidance.CollisionMargin(1.0e-4);
        Assert.True(planet > AutoNavGuidance.CollisionMarginMinimum);
        Assert.True(planet < AutoNavGuidance.CollisionMargin(2.0e-4));
    }

    [Fact]
    public void AlignmentSpeedFactor_IsFullWhenAligned_AndZeroWhenFar()
    {
        Assert.Equal(1.0, AutoNavGuidance.AlignmentSpeedFactor(1.0));
        Assert.Equal(0.0, AutoNavGuidance.AlignmentSpeedFactor(0.0));
        Assert.Equal(0.0, AutoNavGuidance.AlignmentSpeedFactor(-1.0));
        double mid = AutoNavGuidance.AlignmentSpeedFactor(0.95);
        Assert.InRange(mid, 0.0, 1.0);
        Assert.True(AutoNavGuidance.AlignmentSpeedFactor(0.97) > mid);
    }

    [Fact]
    public void HeadingCommand_IsZeroWhenAligned_AndPointsToTheTarget()
    {
        (double pitch, double yaw) = AutoNavGuidance.HeadingCommand(1.0, 0.0, 0.0, 0.0, 0.0, 1.8, 0.63);
        Assert.Equal(0.0, pitch);
        Assert.Equal(0.0, yaw);

        (pitch, yaw) = AutoNavGuidance.HeadingCommand(1.0, 0.2, 0.0, 0.0, 0.0, 1.8, 0.63);
        Assert.True(yaw > 0.0, "цель справа — положительное рыскание");
        Assert.Equal(0.0, pitch, 15);

        (pitch, yaw) = AutoNavGuidance.HeadingCommand(1.0, 0.0, 0.2, 0.0, 0.0, 1.8, 0.63);
        Assert.True(pitch > 0.0, "цель сверху — положительный тангаж");
        Assert.Equal(0.0, yaw, 15);

        (pitch, yaw) = AutoNavGuidance.HeadingCommand(-1.0, 0.0, 0.0, 0.0, 0.0, 1.8, 0.63);
        Assert.True(yaw > 0.0, "цель ровно позади — разворот рысканием");

        // Насыщение: команда не выходит за −1..1.
        (pitch, yaw) = AutoNavGuidance.HeadingCommand(0.0, 1.0, 0.0, 9.0, -9.0, 1.8, 0.63);
        Assert.InRange(pitch, -1.0, 1.0);
        Assert.InRange(yaw, -1.0, 1.0);
    }

    [Fact]
    public void HeadingLoop_ConvergesWithoutOscillatingOrOvershooting()
    {
        // Модель внутреннего контура стабилизаторов из IntegrateRotation: угловая скорость
        // экспоненциально выходит на command·maxRate с откликом TurnResponsiveness.
        var profile = ShipPhysicsProfile.Default;
        double maxYawRate = profile.MaxAngularRate * profile.YawAuthority;
        double error = 1.2;       // рад, цель сильно сбоку
        double rate = 0.0;
        double previousError = error;
        double previousYaw = 0.0;
        int signFlips = 0;
        double minimalError = error;
        for (int i = 0; i < 240; i++)
        {
            (double _, double yaw) = AutoNavGuidance.HeadingCommand(
                Math.Cos(error),
                Math.Sin(error),
                0.0,
                0.0,
                rate,
                profile.MaxAngularRate * profile.PitchAuthority,
                maxYawRate);
            if (previousYaw * yaw < 0.0)
            {
                signFlips++;
            }

            previousYaw = yaw;
            double targetRate = yaw * maxYawRate;
            rate += (targetRate - rate) * (1.0 - Math.Exp(-profile.TurnResponsiveness * Dt));
            error = Math.Max(-0.5, error - (rate * Dt));
            minimalError = Math.Min(minimalError, error);
            Assert.True(error <= previousError + 1e-12,
                $"ошибка курса не должна расти (i={i}, error={error:E3}, prev={previousError:E3})");
            previousError = error;
        }

        Assert.True(Math.Abs(error) < 1.0e-3, $"курс должен сойтись, осталось {error:E3} рад");
        Assert.True(minimalError > -2.0e-3, $"перерегулирование недопустимо: {minimalError:E3} рад");
        Assert.InRange(signFlips, 0, 1);
    }

    [Fact]
    public void HeadingCommand_DeadbandKillsRudderJitterAtEquilibrium()
    {
        // Наведение с точностью лучше мёртвой зоны не дёргает руль даже при малой угловой скорости.
        (double pitch, double yaw) = AutoNavGuidance.HeadingCommand(
            Math.Cos(0.004),
            Math.Sin(0.004),
            0.0,
            0.0,
            0.0005,
            1.8,
            0.63);
        Assert.Equal(0.0, pitch);
        Assert.Equal(0.0, yaw);
    }

    // ------------------------------------------------------------------ интеграция в мире

    [Fact]
    public void AutoNav_FastInboundInsideBrakingEnvelope_IsDeniedInsteadOfCrashing()
    {
        WorldSimulation sim = NewStationSim();
        int target = sim.CaptureSnapshot().MissionOffers.First(o => o.Type == MissionType.Delivery).TargetBodyIndex;
        double radius = sim.SystemModel.BodyRadius(target);
        Vector3D bodyPosition = sim.SystemModel.BodyPosition(target, sim.SimTime);
        Vector3D outward = new Vector3D(0.0, 0.0, 1.0);
        // 0.005 а.е. (~30 радиусов) на полной импульсной скорости носом в планету: затормозить
        // физически нельзя (v²/2a = 0.044 а.е.), поэтому автопилот обязан отказать.
        V2TestKit.PlaceAt(sim, bodyPosition + (outward * (radius + 0.005)), outward * -1.0, ShipPhysicsProfile.Default.MaxSpeed);

        sim.Enqueue(new SetTargetCommand(1, 1, target));
        sim.Enqueue(new SetAutoNavigateCommand(1, 2, true));
        sim.Advance(Dt);
        SimulationSnapshot denied = sim.CaptureSnapshot();
        Assert.False(denied.AutoNav.Active);
        Assert.Equal(AutoNavPhase.Denied, denied.AutoNav.Phase);
        Assert.Equal("brake-distance", denied.AutoNav.Reason);
        Assert.Contains(denied.Notices, n => n.Code == "autonav-denied" && n.Text.Contains("тормозной путь"));

        // Отказ не запускает двигатель: скорость и топливо не меняются (кроме движения в фрейме).
        double fuelAfterDeny = denied.Fuel;
        for (int i = 0; i < 30; i++)
        {
            sim.Advance(Dt);
        }

        SimulationSnapshot later = sim.CaptureSnapshot();
        Assert.False(later.AutoNav.Active);
        Assert.Equal(fuelAfterDeny, later.Fuel, 9);
    }

    [Fact]
    public void AutoNav_OffAxisApproach_ArrivesWithoutOvershootOrContact()
    {
        WorldSimulation sim = NewStationSim();
        int target = sim.CaptureSnapshot().MissionOffers.First(o => o.Type == MissionType.Delivery).TargetBodyIndex;
        double radius = sim.SystemModel.BodyRadius(target);
        double standoff = WorldSimulation.AutoNavPlanetStandoff(sim.SystemModel, target);
        Vector3D bodyPosition = sim.SystemModel.BodyPosition(target, sim.SimTime);
        Vector3D outward = new Vector3D(0.0, 0.0, 1.0);
        Vector3D tangent = new Vector3D(1.0, 0.0, 0.0);
        V2TestKit.PlaceAt(sim, bodyPosition + (outward * (radius + (standoff * 4.0))), tangent, 0.004);

        sim.Enqueue(new SetTargetCommand(1, 1, target));
        sim.Enqueue(new SetAutoNavigateCommand(1, 2, true));
        sim.Advance(Dt);
        Assert.True(sim.AutoNavActive);

        double minClearance = double.MaxValue;
        int guard = 60 * 180;
        SimulationSnapshot snapshot = sim.CaptureSnapshot();
        int previousPhase = (int)snapshot.AutoNav.Phase;
        int phaseChanges = 0;
        int headingSignFlips = 0;
        double previousYaw = 0.0;
        bool arrived = false;
        while (guard-- > 0)
        {
            sim.Advance(Dt);
            snapshot = sim.CaptureSnapshot();
            Assert.False(snapshot.Destroyed, "автопилот не должен разбивать корабль о планету.");
            minClearance = Math.Min(minClearance, sim.SystemModel.DistanceToBody(target, snapshot.Position, snapshot.SimTime) - radius);
            if ((int)snapshot.AutoNav.Phase != previousPhase)
            {
                phaseChanges++;
                previousPhase = (int)snapshot.AutoNav.Phase;
            }

            if (previousYaw * snapshot.Rotation.Y < 0.0 && Math.Abs(snapshot.Rotation.Y) > 0.05)
            {
                headingSignFlips++;
            }

            previousYaw = snapshot.Rotation.Y;
            if (!snapshot.AutoNav.Active)
            {
                arrived = snapshot.AutoNav.Phase == AutoNavPhase.Arrived;
                break;
            }
        }

        Assert.True(arrived, "автонавигация должна завершиться прибытием.");
        Assert.True(minClearance > 0.0, $"корабль не должен касаться поверхности: {minClearance:E3} а.е.");
        double distance = sim.SystemModel.DistanceToBody(target, snapshot.Position, snapshot.SimTime);
        Assert.InRange(distance, standoff * 0.95, standoff * 1.03);
        // Никакой раскачки курса: за весь подлёт единичные перекладки руля, а не лимит-цикл.
        Assert.InRange(headingSignFlips, 0, 6);
        // Гистерезис фаз: «Приближение/Торможение» не мигает каждый тик.
        Assert.InRange(phaseChanges, 1, 6);
        Assert.NotEqual("overshoot", snapshot.AutoNav.Reason);
    }

    [Fact]
    public void AutoNav_ApproachToPlanetFromSpawn_NeverEntersAnyContactSphere()
    {
        WorldSimulation sim = NewStationSim();
        int target = sim.CaptureSnapshot().MissionOffers.First(o => o.Type == MissionType.Delivery).TargetBodyIndex;
        sim.Enqueue(new SetTargetCommand(1, 1, target));
        sim.Enqueue(new SetAutoNavigateCommand(1, 2, true));
        sim.Advance(Dt);

        double minClearance = double.MaxValue;
        for (int i = 0; i < 60 * 180 && sim.AutoNavActive; i++)
        {
            sim.Advance(Dt);
            SimulationSnapshot snapshot = sim.CaptureSnapshot();
            Assert.False(snapshot.Destroyed);
            minClearance = Math.Min(
                minClearance,
                V2TestKit.MinimumClearance(sim.SystemModel, snapshot.Position, snapshot.SimTime));
        }

        SimulationSnapshot done = sim.CaptureSnapshot();
        Assert.Equal(AutoNavPhase.Arrived, done.AutoNav.Phase);
        Assert.True(minClearance > 0.0, $"подлёт не должен касаться тел: минимум {minClearance:E3} а.е.");
    }

    [Fact]
    public void AutoNav_RepeatedRun_IsDeterministicForOffAxisEngagement()
    {
        SimulationSnapshot Run()
        {
            WorldSimulation sim = NewStationSim();
            int target = sim.CaptureSnapshot().MissionOffers.First(o => o.Type == MissionType.Delivery).TargetBodyIndex;
            double radius = sim.SystemModel.BodyRadius(target);
            double standoff = WorldSimulation.AutoNavPlanetStandoff(sim.SystemModel, target);
            Vector3D bodyPosition = sim.SystemModel.BodyPosition(target, sim.SimTime);
            V2TestKit.PlaceAt(
                sim,
                bodyPosition + (new Vector3D(0.0, 0.0, 1.0) * (radius + (standoff * 5.0))),
                new Vector3D(0.0, 1.0, 0.0),
                0.003);
            sim.Enqueue(new SetTargetCommand(1, 1, target));
            sim.Enqueue(new SetAutoNavigateCommand(1, 2, true));
            sim.Advance(Dt);
            Assert.True(sim.AutoNavActive);
            for (int i = 0; i < 60 * 120 && sim.AutoNavActive; i++)
            {
                sim.Advance(Dt);
            }

            return sim.CaptureSnapshot();
        }

        SimulationSnapshot first = Run();
        SimulationSnapshot second = Run();
        Assert.Equal(AutoNavPhase.Arrived, first.AutoNav.Phase);
        Assert.Equal(AutoNavPhase.Arrived, second.AutoNav.Phase);
        Assert.Equal(MessageCodec.EncodePayload(first), MessageCodec.EncodePayload(second));
        Assert.Equal(SnapshotDigest.Compute(first), SnapshotDigest.Compute(second));
    }

    [Fact]
    public void AutoNav_BrakePhase_DoesNotChatterDuringCruiseToStation()
    {
        WorldSimulation sim = NewStationSim();
        sim.Enqueue(new SetTargetCommand(1, 1, WorldSimulation.StationTargetIndex));
        sim.Enqueue(new SetAutoNavigateCommand(1, 2, true));
        sim.Advance(Dt);
        int changes = 0;
        AutoNavPhase previous = sim.CaptureSnapshot().AutoNav.Phase;
        var phases = new List<AutoNavPhase> { previous };
        for (int i = 0; i < 60 * 120 && sim.AutoNavActive; i++)
        {
            sim.Advance(Dt);
            AutoNavPhase phase = sim.CaptureSnapshot().AutoNav.Phase;
            if (phase != previous)
            {
                changes++;
                phases.Add(phase);
                previous = phase;
            }
        }

        SimulationSnapshot done = sim.CaptureSnapshot();
        Assert.Equal(AutoNavPhase.Arrived, done.AutoNav.Phase);
        Assert.True(changes <= 4, $"фаза мигает: {string.Join(" → ", phases)}");
    }

    [Fact]
    public void AutoNav_FuelEstimate_CoversActualBurn()
    {
        WorldSimulation sim = NewStationSim();
        int target = sim.CaptureSnapshot().MissionOffers.First(o => o.Type == MissionType.Delivery).TargetBodyIndex;
        sim.Enqueue(new SetTargetCommand(1, 1, target));
        sim.Enqueue(new SetAutoNavigateCommand(1, 2, true));
        sim.Advance(Dt);
        double estimate = sim.CaptureSnapshot().AutoNav.FuelRequired;
        double startFuel = sim.Fuel;
        for (int i = 0; i < 60 * 180 && sim.AutoNavActive; i++)
        {
            sim.Advance(Dt);
        }

        double used = startFuel - sim.Fuel;
        Assert.Equal(AutoNavPhase.Arrived, sim.CaptureSnapshot().AutoNav.Phase);
        Assert.True(used <= estimate, $"расход {used:F3} не должен превышать оценку {estimate:F3}");
        Assert.True(ShipSpeed(sim.CaptureSnapshot()) < 5.0e-5);
    }
}
