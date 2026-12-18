using System.Linq;
using DarkSpace.Core.Data;
using DarkSpace.Core.Network;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Simulation.Missions;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Physics;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты детерминированной автонавигации: прибытие к планете/станции, топливо, отмены и отказы.</summary>
public sealed class AutoNavTests
{
    private const double Dt = 1.0 / 60.0;
    private const ulong Seed = 0x571A7104UL;

    private static WorldSimulation NewStationSim()
    {
        (ulong seed, int systemIndex) = M0TestKit.StationWorld();
        var sim = new WorldSimulation(seed);
        sim.SetCurrentSystem(0, systemIndex);
        return sim;
    }

    private static WorldSimulation NewStationSim(ShipPhysicsProfile profile)
    {
        (ulong seed, int systemIndex) = M0TestKit.StationWorld();
        var sim = new WorldSimulation(seed, profile);
        sim.SetCurrentSystem(0, systemIndex);
        return sim;
    }

    private static MissionOffer FindOffer(WorldSimulation sim, MissionType type)
        => sim.CaptureSnapshot().MissionOffers.First(offer => offer.Type == type);

    private static SimulationSnapshot RunAutoUntilDone(WorldSimulation sim, double maxSeconds = 180.0)
    {
        int guard = (int)(maxSeconds / Dt);
        SimulationSnapshot snapshot = sim.CaptureSnapshot();
        while (guard-- > 0 && sim.AutoNavActive)
        {
            sim.Advance(Dt);
            snapshot = sim.CaptureSnapshot();
            Assert.False(snapshot.Destroyed, "Корабль не должен погибать во время автонавигации.");
        }

        Assert.False(sim.AutoNavActive, "Автонавигация не завершилась за отведённое время.");
        return snapshot;
    }

    private static double TargetRelativeSpeed(WorldSimulation sim, SimulationSnapshot snapshot, NavigationTargetKind kind, int bodyIndex)
    {
        Vector3D targetPos = kind == NavigationTargetKind.Station
            ? sim.SystemModel.StationPosition(snapshot.SimTime)
            : sim.SystemModel.BodyPosition(bodyIndex, snapshot.SimTime);
        Vector3D targetVel = kind == NavigationTargetKind.Station
            ? sim.SystemModel.StationVelocity(snapshot.SimTime)
            : sim.SystemModel.BodyVelocity(bodyIndex, snapshot.SimTime);
        int frameBody = sim.SystemModel.LocalFrameBodyAt(snapshot.Position, snapshot.SimTime);
        Vector3D frameVel = frameBody >= 0 ? sim.SystemModel.BodyVelocity(frameBody, snapshot.SimTime) : Vector3D.Zero;
        Vector3D targetActiveVelocity = targetVel - frameVel;
        Vector3D shipActiveVelocity = snapshot.Orientation.Rotate(ShipAxes.Forward) * snapshot.Speed;
        _ = targetPos;
        return (shipActiveVelocity - targetActiveVelocity).Length;
    }

    [Fact]
    public void AutoNav_FromSpawnToPlanet_ArrivesDeterministicallyAtStandoffWithZeroRelativeVelocity()
    {
        var first = NewStationSim();
        var second = NewStationSim();
        int target = FindOffer(first, MissionType.Delivery).TargetBodyIndex;
        double standoff = WorldSimulation.AutoNavPlanetStandoff(first.SystemModel, target);

        SimulationSnapshot Run(WorldSimulation sim)
        {
            long seq = 1;
            sim.Enqueue(new SetTargetCommand(1, seq++, target));
            sim.Enqueue(new SetAutoNavigateCommand(1, seq++, true));
            sim.Advance(Dt);
            SimulationSnapshot engaged = sim.CaptureSnapshot();
            Assert.True(engaged.AutoNav.Active);
            Assert.Equal(AutoNavPhase.Align, engaged.AutoNav.Phase);
            Assert.Equal(NavigationTargetKind.Body, engaged.AutoNav.TargetKind);
            Assert.Equal(target, engaged.AutoNav.TargetBodyIndex);
            Assert.Equal("engaged", engaged.AutoNav.Reason);
            Assert.True(engaged.AutoNav.FuelRequired > 0.0);
            Assert.True(engaged.AutoNav.FuelSufficient);
            Assert.Contains(engaged.Notices, n => n.Code == "autonav-engaged");

            double initialFuel = sim.Fuel;
            double startTime = sim.SimTime;
            SimulationSnapshot done = RunAutoUntilDone(sim, 180.0);
            double used = initialFuel - done.Fuel;
            Assert.Equal(AutoNavPhase.Arrived, done.AutoNav.Phase);
            Assert.Equal("arrived", done.AutoNav.Reason);
            Assert.False(done.AutoNav.Active);
            Assert.Equal(NavigationTargetKind.Body, done.AutoNav.TargetKind);
            Assert.Equal(target, done.AutoNav.TargetBodyIndex);
            Assert.Equal(1.0, done.AutoNav.Progress, 6);
            Assert.Equal(0.0, done.AutoNav.EtaSeconds, 12);
            Assert.Equal(0.0, done.AutoNav.FuelRequired, 12);
            Assert.True(done.AutoNav.FuelSufficient);
            Assert.Contains(done.Notices, n => n.Code == "autonav-arrived");
            Assert.Equal(FlightSpeedMode.Impulse, done.SpeedMode);

            double distance = sim.SystemModel.DistanceToBody(target, done.Position, done.SimTime);
            Assert.InRange(distance, standoff * 0.95, standoff * 1.03);
            Assert.True(distance <= first.SystemModel.LandingApproachRadius(target), "точка стоянки внутри коридора 40R");
            Assert.True(TargetRelativeSpeed(sim, done, NavigationTargetKind.Body, target) <= 5.0e-5,
                "относительная скорость у цели должна быть нулевой.");
            Assert.True(done.SimTime - startTime < 60.0, $"автонавигация заняла слишком много времени: {done.SimTime - startTime:F1} с");
            Assert.True(used <= engaged.AutoNav.FuelRequired, $"фактический расход {used:F3} должен укладываться в оценку {engaged.AutoNav.FuelRequired:F3}");
            Assert.True(done.Fuel >= WorldSimulation.AutoNavFuelReserve, "резерв топлива должен сохраниться");
            Assert.True(used < 0.15 * sim.MaxFuel, $"автонавигация должна быть экономичной, израсходовано {used:F3} из {sim.MaxFuel}");
            return done;
        }

        SimulationSnapshot a = Run(first);
        SimulationSnapshot b = Run(second);
        Assert.Equal(MessageCodec.EncodePayload(a), MessageCodec.EncodePayload(b));
        Assert.Equal(SnapshotDigest.Compute(a), SnapshotDigest.Compute(b));

        // Прибыв в точку стоянки (4R), можно сразу начинать посадку.
        first.Enqueue(new DockCommand(1, 1000));
        first.Advance(Dt);
        Assert.Equal(LandingPhase.Descent, first.LandingPhase);
    }

    [Fact]
    public void AutoNav_RoundTrip_Delivery_Undock_Planet_Land_TakeOff_Station_Dock_CompletesWithLargeFuelReserve()
    {
        WorldSimulation sim = M0TestKit.NewInStationSystem();
        M0TestKit.DockAtStation(sim);
        MissionOffer offer = FindOffer(sim, MissionType.Delivery);
        M0TestKit.Accept(sim, offer);
        double startFuel = sim.Fuel;
        long seq = 10;

        // Отход от станции вручную на один тик и передача управления автопилоту.
        sim.Enqueue(new MoveCommand(1, seq++, 1.0, 0.0, 0.0));
        sim.Advance(Dt);
        Assert.False(sim.DockedStation);
        sim.Enqueue(new MoveCommand(1, seq++, 0.0, 0.0, 0.0));
        sim.Enqueue(new SetAutoNavigateCommand(1, seq++, true));
        sim.Advance(Dt);
        Assert.True(sim.AutoNavActive);
        SimulationSnapshot arrivedPlanet = RunAutoUntilDone(sim, 120.0);
        Assert.Equal(AutoNavPhase.Arrived, arrivedPlanet.AutoNav.Phase);
        Assert.Equal(offer.TargetBodyIndex, arrivedPlanet.AutoNav.TargetBodyIndex);

        sim.Enqueue(new DockCommand(1, seq++));
        sim.Advance(Dt);
        Assert.Equal(LandingPhase.Descent, sim.LandingPhase);
        for (int i = 0; i < 480; i++)
        {
            sim.Advance(Dt);
        }

        Assert.Equal(LandingPhase.Landed, sim.LandingPhase);
        Assert.Equal(MissionStatus.ReadyToReport, sim.ActiveMission!.Status);

        sim.Enqueue(new TakeOffCommand(1, seq++));
        for (int i = 0; i < 240; i++)
        {
            sim.Advance(Dt);
        }

        Assert.Equal(LandingPhase.None, sim.LandingPhase);
        sim.Enqueue(new SetTargetCommand(1, seq++, WorldSimulation.StationTargetIndex));
        sim.Enqueue(new SetAutoNavigateCommand(1, seq++, true));
        sim.Advance(Dt);
        SimulationSnapshot engaged = sim.CaptureSnapshot();
        Assert.Equal(NavigationTargetKind.Station, engaged.AutoNav.TargetKind);
        Assert.Equal(-1, engaged.AutoNav.TargetBodyIndex);
        Assert.Equal(WorldSimulation.StationTargetIndex, sim.TargetBodyIndex);
        SimulationSnapshot arrivedStation = RunAutoUntilDone(sim, 180.0);
        Assert.Equal(AutoNavPhase.Arrived, arrivedStation.AutoNav.Phase);
        Assert.Equal(NavigationTargetKind.Station, arrivedStation.AutoNav.TargetKind);
        double stationDistance = sim.SystemModel.DistanceToStation(arrivedStation.Position, arrivedStation.SimTime);
        Assert.True(stationDistance <= sim.SystemModel.StationCaptureRadius, "точка стоянки внутри зоны захвата станции 0.05 AU");
        Assert.True(stationDistance <= WorldSimulation.AutoNavStationStandoff(sim.SystemModel) * 1.03);
        Assert.True(TargetRelativeSpeed(sim, arrivedStation, NavigationTargetKind.Station, -1) <= 5.0e-5);

        sim.Enqueue(new DockStationCommand(1, seq++));
        sim.Advance(Dt);
        SimulationSnapshot completed = sim.CaptureSnapshot();
        Assert.True(completed.DockedStation);
        Assert.Null(completed.Mission);
        Assert.Equal(1, completed.Run.MissionsCompleted);
        Assert.Equal(offer.RewardCredits, completed.Run.EarnedCredits, precision: 9);
        double used = startFuel - completed.Fuel;
        Assert.True(completed.Fuel >= 0.65 * sim.MaxFuel,
            $"после полного рейса с автонавигацией должен остаться запас ≥65 %: осталось {completed.Fuel:F2} из {sim.MaxFuel}");
        Assert.True(used < 0.35 * sim.MaxFuel, $"расход рейса {used:F2} слишком велик.");
        Assert.True(completed.Run.ElapsedSeconds < offer.DeadlineSeconds, "рейс укладывается в дедлайн контракта");
    }

    [Fact]
    public void AutoNav_FromSpawnToStation_ArrivesWithinCaptureZoneAndDocks()
    {
        WorldSimulation sim = NewStationSim();
        long seq = 1;
        sim.Enqueue(new SetTargetCommand(1, seq++, WorldSimulation.StationTargetIndex));
        sim.Enqueue(new SetAutoNavigateCommand(1, seq++, true));
        sim.Advance(Dt);
        SimulationSnapshot engaged = sim.CaptureSnapshot();
        Assert.True(engaged.AutoNav.Active);
        Assert.Equal(NavigationTargetKind.Station, engaged.AutoNav.TargetKind);
        double fuelBefore = sim.Fuel;
        SimulationSnapshot arrived = RunAutoUntilDone(sim, 30.0);
        Assert.Equal(AutoNavPhase.Arrived, arrived.AutoNav.Phase);
        double distance = sim.SystemModel.DistanceToStation(arrived.Position, arrived.SimTime);
        Assert.True(distance <= sim.SystemModel.StationCaptureRadius);
        Assert.True(TargetRelativeSpeed(sim, arrived, NavigationTargetKind.Station, -1) <= 5.0e-5);
        Assert.True(fuelBefore - arrived.Fuel < 0.5, "подлёт к станции из спавна почти бесплатен по топливу");
        Assert.True(arrived.SimTime < 10.0);

        sim.Enqueue(new DockStationCommand(1, seq++));
        sim.Advance(Dt);
        Assert.True(sim.DockedStation);
        SimulationSnapshot docked = sim.CaptureSnapshot();
        Assert.Equal(0.0, docked.Speed, 12);
        Assert.Equal(0.0, docked.Velocity.Length, 12);
    }

    [Fact]
    public void AutoNav_ManualInputs_AbortPredictably()
    {
        int target = FindOffer(NewStationSim(), MissionType.Delivery).TargetBodyIndex;

        void Start(WorldSimulation sim, long seq = 10)
        {
            sim.Enqueue(new SetTargetCommand(1, seq++, target));
            sim.Enqueue(new SetAutoNavigateCommand(1, seq++, true));
            for (int i = 0; i < 10; i++)
            {
                sim.Advance(Dt);
            }

            Assert.True(sim.AutoNavActive);
        }

        // Ручная тяга (ненулевая).
        {
            WorldSimulation sim = NewStationSim();
            Start(sim);
            sim.Enqueue(new MoveCommand(1, 100, 0.5, 0.0, 0.0));
            sim.Advance(Dt);
            SimulationSnapshot s = sim.CaptureSnapshot();
            Assert.False(s.AutoNav.Active);
            Assert.Equal(AutoNavPhase.Aborted, s.AutoNav.Phase);
            Assert.Equal("manual-thrust", s.AutoNav.Reason);
            Assert.Contains(s.Notices, n => n.Code == "autonav-aborted");
        }

        // Нулевая команда тяги/вращения не прерывает автопилот.
        {
            WorldSimulation sim = NewStationSim();
            Start(sim);
            sim.Enqueue(new MoveCommand(1, 100, 0.0, 0.0, 0.0));
            sim.Enqueue(new RotateCommand(1, 101, 0.0, 0.0, 0.0));
            sim.Advance(Dt);
            Assert.True(sim.AutoNavActive);
        }

        // Ручное вращение.
        {
            WorldSimulation sim = NewStationSim();
            Start(sim);
            sim.Enqueue(new RotateCommand(1, 100, 0.2, 0.0, 0.0));
            sim.Advance(Dt);
            SimulationSnapshot s = sim.CaptureSnapshot();
            Assert.False(s.AutoNav.Active);
            Assert.Equal("manual-rotation", s.AutoNav.Reason);
        }

        // Ручное управление суперкруизом.
        {
            WorldSimulation sim = NewStationSim();
            Start(sim);
            sim.Enqueue(new SetSupercruiseCommand(1, 100, true));
            sim.Advance(Dt);
            SimulationSnapshot s = sim.CaptureSnapshot();
            Assert.False(s.AutoNav.Active);
            Assert.Equal("manual-supercruise", s.AutoNav.Reason);
        }

        // Ручное управление «Каскадёром».
        {
            WorldSimulation sim = NewStationSim();
            Start(sim);
            sim.Enqueue(new SetCascadeDriveCommand(1, 100, true));
            sim.Advance(Dt);
            SimulationSnapshot s = sim.CaptureSnapshot();
            Assert.False(s.AutoNav.Active);
            Assert.Equal("manual-cascade", s.AutoNav.Reason);
            // Команда «Каскадёра» при этом обрабатывается: внутри конверта она отклоняется по масс-локу.
            Assert.Equal(CascadeDrivePhase.Idle, s.CascadeDrive.Phase);
        }

        // Отмена командой Engage=false.
        {
            WorldSimulation sim = NewStationSim();
            Start(sim);
            double fuel = sim.Fuel;
            sim.Enqueue(new SetAutoNavigateCommand(1, 100, false));
            sim.Advance(Dt);
            SimulationSnapshot s = sim.CaptureSnapshot();
            Assert.False(s.AutoNav.Active);
            Assert.Equal(AutoNavPhase.Aborted, s.AutoNav.Phase);
            Assert.Equal("cancelled", s.AutoNav.Reason);
            Assert.Contains(s.Notices, n => n.Code == "autonav-aborted");
            Assert.True(s.Fuel >= fuel - 1e-9);
        }

        // Смена цели прерывает; повторная команда на ту же цель — нет.
        {
            WorldSimulation sim = NewStationSim();
            Start(sim);
            sim.Enqueue(new SetTargetCommand(1, 100, target));
            sim.Advance(Dt);
            Assert.True(sim.AutoNavActive, "повторная цель не должна прерывать автопилот.");

            int other = target == 0 ? 1 : 0;
            sim.Enqueue(new SetTargetCommand(1, 101, other));
            sim.Advance(Dt);
            SimulationSnapshot s = sim.CaptureSnapshot();
            Assert.False(s.AutoNav.Active);
            Assert.Equal("target-changed", s.AutoNav.Reason);
            Assert.Equal(other, s.TargetBodyIndex);
        }
    }

    [Fact]
    public void AutoNav_Denials_NoTarget_LowFuel_Mode_Docked_Landing_CascadeBusy()
    {
        int target = FindOffer(NewStationSim(), MissionType.Delivery).TargetBodyIndex;

        // Нет цели.
        {
            WorldSimulation sim = NewStationSim();
            sim.Enqueue(new SetAutoNavigateCommand(1, 1, true));
            sim.Advance(Dt);
            SimulationSnapshot s = sim.CaptureSnapshot();
            Assert.False(s.AutoNav.Active);
            Assert.Equal(AutoNavPhase.Denied, s.AutoNav.Phase);
            Assert.Equal("no-target", s.AutoNav.Reason);
            Assert.Contains(s.Notices, n => n.Code == "autonav-denied");
        }

        // Недостаточно топлива: отказ без движения и без расхода.
        {
            WorldSimulation sim = NewStationSim(ShipPhysicsProfile.Default with { FuelMass = 2.0 });
            sim.Enqueue(new SetTargetCommand(1, 1, target));
            sim.Enqueue(new SetAutoNavigateCommand(1, 2, true));
            Vector3D before = sim.CaptureSnapshot().Position;
            sim.Advance(Dt);
            SimulationSnapshot s = sim.CaptureSnapshot();
            Assert.False(s.AutoNav.Active);
            Assert.Equal(AutoNavPhase.Denied, s.AutoNav.Phase);
            Assert.Equal("insufficient-fuel", s.AutoNav.Reason);
            Assert.False(s.AutoNav.FuelSufficient);
            Assert.True(s.AutoNav.FuelRequired + WorldSimulation.AutoNavFuelReserve > s.Fuel);
            Assert.Equal(2.0, s.Fuel, 12);
            Assert.Equal(0.0, s.Speed, 12);
            Assert.Equal(0.0, s.Thrust.Length, 12);
            Assert.True((s.Position - before).Length < 0.001, "корабль остаётся на месте (в пределах движения фрейма).");
            Assert.Contains(s.Notices, n => n.Code == "autonav-denied" && n.Text.Contains("недостаточно топлива"));
        }

        // Newtonian.
        {
            var sim = new WorldSimulation(Seed) { FlightMode = FlightMode.Newtonian };
            sim.SetCurrentSystem(0, M0TestKit.StationWorld().SystemIndex);
            sim.Enqueue(new SetTargetCommand(1, 1, target));
            sim.Enqueue(new SetAutoNavigateCommand(1, 2, true));
            sim.Advance(Dt);
            SimulationSnapshot s = sim.CaptureSnapshot();
            Assert.False(s.AutoNav.Active);
            Assert.Equal("flight-mode", s.AutoNav.Reason);
        }

        // В доке.
        {
            WorldSimulation sim = M0TestKit.NewInStationSystem();
            M0TestKit.DockAtStation(sim);
            sim.Enqueue(new SetTargetCommand(1, 1, target));
            sim.Enqueue(new SetAutoNavigateCommand(1, 2, true));
            sim.Advance(Dt);
            SimulationSnapshot s = sim.CaptureSnapshot();
            Assert.False(s.AutoNav.Active);
            Assert.Equal("docked", s.AutoNav.Reason);
        }

        // На поверхности.
        {
            WorldSimulation sim = M0TestKit.NewInStationSystem();
            M0TestKit.LandOnBody(sim, target);
            sim.Enqueue(new SetAutoNavigateCommand(1, 5, true));
            sim.Advance(Dt);
            SimulationSnapshot s = sim.CaptureSnapshot();
            Assert.False(s.AutoNav.Active);
            Assert.Equal("landing", s.AutoNav.Reason);
        }

        // Занят «Каскадёр» (зарядка).
        {
            WorldSimulation sim = NewStationSim();
            V2TestKit.PlaceAt(sim, WorldSimulation.ShipSpawn, new Vector3D(0.0, 0.0, 1.0), 0.0);
            sim.Enqueue(new SetTargetCommand(1, 1, target));
            sim.Enqueue(new SetCascadeDriveCommand(1, 2, true));
            sim.Advance(Dt);
            Assert.Equal(CascadeDrivePhase.Charging, sim.CascadePhase);
            sim.Enqueue(new SetAutoNavigateCommand(1, 3, true));
            sim.Advance(Dt);
            SimulationSnapshot s = sim.CaptureSnapshot();
            Assert.False(s.AutoNav.Active);
            Assert.Equal("cascade-active", s.AutoNav.Reason);
        }
    }

    /// <summary>
    /// Регрессия: подлёт к цели, чья орбитальная скорость в активном фрейме сопоставима с профилем
    /// подхода (полёт «вдогонку» за планетой со стороны внешней орбиты), раньше уходил в бесконечный
    /// вираж: корабль проходил рядом с целью, не мог сравнять скорость и жёг топливо без сближения,
    /// пока не кончится бак. Теперь сторож сближения снимает автопилот с внятным уведомлением и
    /// отдаёт штурвал игроку.
    /// </summary>
    [Fact]
    public void AutoNav_FlybyChaseWithoutClosing_IsAbortedByStallGuardInsteadOfOrbitingForever()
    {
        (ulong seed, int systemIndex) = M0TestKit.StationWorld();
        var sim = new WorldSimulation(seed);
        sim.SetCurrentSystem(0, systemIndex);
        const int target = 5;
        Assert.True(target < sim.SystemModel.BodyCount, "в тестовом мире есть планета 5");
        double standoff = WorldSimulation.AutoNavPlanetStandoff(sim.SystemModel, target);

        // Стартовое состояние из детерминированного фаззинга (точка вне локального фрейма цели,
        // курс сбоку от орбитальной скорости планеты, скорость выше крейсерской подхода).
        V2TestKit.PlaceAt(
            sim,
            new Vector3D(2.1566318470572736, -10.004299116337354, 0.62602),
            new Vector3D(0.518426, -0.8825000000000001, -0.96109),
            0.006633744);
        sim.Enqueue(new SetTargetCommand(1, 1, target));
        sim.Enqueue(new SetAutoNavigateCommand(1, 2, true));
        sim.Advance(Dt);
        Assert.True(sim.AutoNavActive, "автонавигация включается из этой точки");

        double minDistance = double.MaxValue;
        int ticks = 0;
        int limit = (int)(120.0 / Dt);
        while (ticks < limit && sim.AutoNavActive)
        {
            SimulationSnapshot s = sim.CaptureSnapshot();
            minDistance = Math.Min(minDistance, sim.SystemModel.DistanceToBody(target, s.Position, s.SimTime));
            sim.Advance(Dt);
            ticks++;
            Assert.False(sim.Destroyed, "автопилот не должен разбивать корабль");
        }

        SimulationSnapshot final = sim.CaptureSnapshot();
        Assert.False(sim.AutoNavActive, "автопилот обязан завершиться, а не кружить вокруг цели");
        Assert.Equal(AutoNavPhase.Aborted, final.AutoNav.Phase);
        Assert.Equal("no-progress", final.AutoNav.Reason);
        Assert.Contains(final.Notices, n => n.Code == "autonav-stalled");
        Assert.True(final.SimTime < 120.0, $"сторож должен снять автопилот раньше лимита: t={final.SimTime:F1}");
        // Корабль действительно подошёл к цели (сценарий «пролёт мимо»), но не остановился в точке стоянки.
        Assert.True(minDistance < 100.0 * standoff, $"подлёт состоялся: минимум {minDistance:F6} при стоянке {standoff:F6}");

        // После снятия автопилота топливо больше не жжётся в вираже.
        double fuelAtAbort = final.Fuel;
        for (int i = 0; i < 600; i++)
        {
            sim.Advance(Dt);
        }

        Assert.Equal(fuelAtAbort, sim.Fuel, 9);
    }

    /// <summary>
    /// Сторож сближения не должен ложно срабатывать на штатном подлёте: от спавна к цели контракта
    /// автопилот прибывает как раньше, без уведомлений «нет сближения».
    /// </summary>
    [Fact]
    public void AutoNav_RegularApproach_IsNotAbortedByStallGuard()
    {
        WorldSimulation sim = NewStationSim();
        int target = FindOffer(sim, MissionType.Delivery).TargetBodyIndex;
        sim.Enqueue(new SetTargetCommand(1, 1, target));
        sim.Enqueue(new SetAutoNavigateCommand(1, 2, true));
        sim.Advance(Dt);
        Assert.True(sim.AutoNavActive);

        SimulationSnapshot done = RunAutoUntilDone(sim, 180.0);
        Assert.Equal(AutoNavPhase.Arrived, done.AutoNav.Phase);
        Assert.Equal("arrived", done.AutoNav.Reason);
        Assert.DoesNotContain(done.Notices, n => n.Code == "autonav-stalled");
        Assert.DoesNotContain(done.Notices, n => n.Code == "autonav-aborted" && n.Text.Contains("нет сближения"));
    }
}
