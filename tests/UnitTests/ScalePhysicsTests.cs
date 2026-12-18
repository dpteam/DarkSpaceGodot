using System;
using System.Linq;
using DarkSpace.Core.Data;
using DarkSpace.Core.Generation;
using DarkSpace.Core.Network;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Physics;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Инварианты V2: профиль корабля (F/m, Циолковский, g₀ = 0.1816 AU/с²), тормозной лимитер,
/// локальный фрейм с непрерывной скоростью и детерминированный суперкруиз (1 AU/с, 4 AU/с²).
/// </summary>
public sealed class ScalePhysicsTests
{
    private const ulong Seed = 0x51A7UL;
    private const ulong StationSeed = 0x571A7104UL;
    private const double Dt = 1.0 / 60.0;

    private static StarSystemModel SyntheticModel(SpectralClass star, int planetCount, bool hasStation, ulong seed)
        => V2TestKit.Model(star, planetCount, hasStation, seed);

    private static int FindStationSystemIndex(ulong worldSeed)
    {
        GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(worldSeed, 0);
        for (int s = 0; s < galaxy.StarCount; s++)
        {
            if (StarSystemModel.Create(galaxy, s).HasStation)
            {
                return s;
            }
        }

        throw new Xunit.Sdk.XunitException("Не найдено системы со станцией для теста.");
    }

    // ---------- Профиль корабля ----------

    [Fact]
    public void ShipProfile_Defaults_MatchV2Scale()
    {
        ShipPhysicsProfile profile = ShipPhysicsProfile.Default;
        Assert.Equal(50.0, profile.DryMass);
        Assert.Equal(50.0, profile.FuelMass);
        Assert.Equal(0.45, profile.Thrust);
        Assert.Equal(0.54, profile.ExhaustVelocity);
        Assert.Equal(0.02, profile.MaxSpeed);
        Assert.Equal(0.0045, profile.SpeedAcceleration);
        Assert.Equal(ScaleModelV2.StandardGravity, GForce.StandardGravity);
        V2TestKit.Close(0.181601312229709, GForce.StandardGravity, 1e-12);
        Assert.Equal(6.0, GForce.WarningThreshold);
        Assert.Equal(9.0, GForce.CriticalThreshold);
        V2TestKit.Close(1.0, WorldSimulation.SupercruiseMaxSpeed, 1e-15);
        V2TestKit.Close(4.0, WorldSimulation.SupercruiseAcceleration, 1e-15);
        V2TestKit.Close(0.01, WorldSimulation.SupercruiseFuelRate, 1e-15);
    }

    [Fact]
    public void ShipProfile_DeltaVAndBurnDuration_MatchRocketEquation()
    {
        ShipPhysicsProfile profile = ShipPhysicsProfile.Default;
        V2TestKit.Close(0.37429947750237047, profile.DeltaVBudget, 1e-12, "Δv = v_e·ln2");
        V2TestKit.Close(0.45 / 0.54, profile.MassFlowRate(profile.Thrust), 1e-15, "mdot = F/v_e = 0.8333");
        V2TestKit.Close(60.0, profile.FuelMass / profile.MassFlowRate(profile.Thrust), 1e-9, "полный бак 60 с");
        V2TestKit.Close(0.0045, profile.Acceleration(profile.Thrust, profile.FuelMass), 1e-15, "a₀ = F/m₀");
        V2TestKit.Close(0.009, profile.Acceleration(profile.Thrust, 0.0), 1e-15, "пустой 0.009");

        double deltaVOverMaxSpeed = profile.DeltaVBudget / profile.MaxSpeed;
        Assert.InRange(deltaVOverMaxSpeed, 18.0, 19.0);
        double escapeInnerG = Astro.EscapeSpeed(ScaleModelV2.MuSun, 0.4);
        double deltaVOverEscape = profile.DeltaVBudget / escapeInnerG;
        Assert.InRange(deltaVOverEscape, 15.5, 16.5);

        double fullThrustG = profile.Thrust / profile.TotalMass / GForce.StandardGravity;
        V2TestKit.Close(0.0248, fullThrustG, 0.0002);
        double maxTurnG = profile.MaxAngularRate * profile.MaxSpeed / GForce.StandardGravity;
        V2TestKit.Close(0.1982, maxTurnG, 0.0005);
        Assert.True(maxTurnG < GForce.WarningThreshold);
    }

    [Fact]
    public void EliteAligned_AcceleratesWithFOverM_AndDoesNotBurnFuelAtMaxSpeed()
    {
        var sim = new WorldSimulation(Seed) { ApproachAssistEnabled = false };
        sim.InitializeShip(WorldSimulation.ShipSpawn, Vector3D.Zero);
        sim.Enqueue(new MoveCommand(1, 0, 1.0, 0.0, 0.0));

        // 0 → MaxSpeed при F/m(t): v_e·ln(m0/m1) = MaxSpeed → m1 = 100·e^(−0.02/0.54).
        double expectedFuelAtMax = 50.0 - (100.0 * (1.0 - Math.Exp(-ShipPhysicsProfile.Default.MaxSpeed / ShipPhysicsProfile.Default.ExhaustVelocity)));
        int guard = 0;
        while (sim.Speed < ShipPhysicsProfile.Default.MaxSpeed - 1e-12 && guard++ < 1000)
        {
            sim.Advance(Dt);
        }

        Assert.True(guard < 1000);
        V2TestKit.Close(0.02, sim.Speed, 1e-12);
        // Дискретная схема (dt=1/60) отличается от непрерывной формулы Циолковского на O(dt) ~ 2.5e-4 массы.
        V2TestKit.Close(expectedFuelAtMax, sim.Fuel, 1e-3, "расход определяется Циолковским, а не фиксированным a₀");

        // На упоре MaxSpeed топливо не жжётся.
        double fuelAtCap = sim.Fuel;
        for (int i = 0; i < 120; i++)
        {
            sim.Advance(Dt);
        }

        V2TestKit.Close(fuelAtCap, sim.Fuel, 1e-12, "нет расхода топлива на упоре скорости");
        V2TestKit.Close(0.02, sim.Speed, 1e-12);
    }

    // ---------- Тормозной лимитер подлёта ----------

    [Fact]
    public void ApproachLimit_MatchesBrakingFormula_AndIsMonotonic()
    {
        StarSystemModel model = SyntheticModel(SpectralClass.G, 1, hasStation: false, seed: 777UL);
        double maxSpeed = ShipPhysicsProfile.Default.MaxSpeed;
        double bodyRadius = model.BodyRadius(0);
        Vector3D bodyPosition = model.BodyPosition(0, 0.0);
        Vector3D outward = bodyPosition.Length > 1e-9 ? bodyPosition.Normalized() : new Vector3D(1.0, 0.0, 0.0);
        double floor = ScaleModelV2.SurfaceFloorFactor * bodyRadius;

        double[] clearances = { 0.0, 1e-5, 1e-4, 1e-3, 0.01, 0.04444444444444445, 0.1, 1.0 };
        double previous = 0.0;
        foreach (double clearance in clearances)
        {
            Vector3D position = bodyPosition + (outward * (bodyRadius + clearance));
            double expected = Math.Min(maxSpeed, Math.Sqrt((floor * floor) + (2.0 * ScaleModelV2.ApproachDecel * clearance)));
            double actual = model.SpeedLimitAt(position, 0.0, maxSpeed);
            V2TestKit.Close(expected, actual, 1e-12, $"clearance={clearance}");
            Assert.True(actual >= previous - 1e-15, "Лимит должен монотонно расти с зазором.");
            previous = actual;
        }

        V2TestKit.Close(floor, model.SpeedLimitAt(bodyPosition, 0.0, maxSpeed), 1e-15, "у поверхности v_floor = 0.05R");
        V2TestKit.Close(maxSpeed, model.SpeedLimitAt(bodyPosition + (outward * (bodyRadius + 0.04444444)), 0.0, maxSpeed), 1e-8);
        V2TestKit.Close(maxSpeed, previous, 1e-15);
    }

    [Fact]
    public void ApproachLimit_IncludesStarClearance_WithSurfaceFloor()
    {
        StarSystemModel model = SyntheticModel(SpectralClass.G, 0, hasStation: false, seed: 42UL);
        Assert.Equal(0, model.BodyCount);
        double maxSpeed = ShipPhysicsProfile.Default.MaxSpeed;
        double starRadius = model.StarRadius;
        double floor = ScaleModelV2.SurfaceFloorFactor * starRadius;

        V2TestKit.Close(floor, model.SpeedLimitAt(new Vector3D(starRadius, 0.0, 0.0), 0.0, maxSpeed), 1e-15);
        V2TestKit.Close(floor, model.SpeedLimitAt(new Vector3D(starRadius * 0.5, 0.0, 0.0), 0.0, maxSpeed), 1e-15);
        double expectedAt001 = Math.Sqrt((floor * floor) + (2.0 * ScaleModelV2.ApproachDecel * 0.01));
        V2TestKit.Close(expectedAt001, model.SpeedLimitAt(new Vector3D(starRadius + 0.01, 0.0, 0.0), 0.0, maxSpeed), 1e-15);
        Assert.True(model.SpeedLimitAt(new Vector3D(starRadius + 0.01, 0.0, 0.0), 0.0, maxSpeed) < maxSpeed);
        V2TestKit.Close(maxSpeed, model.SpeedLimitAt(new Vector3D(starRadius + 0.0445, 0.0, 0.0), 0.0, maxSpeed), 1e-15);
    }

    [Fact]
    public void ApproachLimit_IncludesStation_WithDockSpeedFloor()
    {
        StarSystemModel model = SyntheticModel(SpectralClass.G, 1, hasStation: true, seed: 777UL);
        double maxSpeed = ShipPhysicsProfile.Default.MaxSpeed;
        Vector3D station = model.StationPosition(0.0);
        V2TestKit.Close(ScaleModelV2.StationDockSpeedAu, model.SpeedLimitAt(station, 0.0, maxSpeed), 1e-15);

        Vector3D dir = (station - model.BodyPosition(0, 0.0)).Normalized();
        double clearance = 0.01;
        Vector3D probe = station + (dir * (model.StationRadius + clearance));
        double expected = Math.Min(
            maxSpeed,
            Math.Sqrt((ScaleModelV2.StationDockSpeedAu * ScaleModelV2.StationDockSpeedAu)
                + (2.0 * ScaleModelV2.ApproachDecel * clearance)));
        // Планета-хозяин ближе к станции, чем звезда; её лимит на зазоре ~a_st+0.01 может быть выше/ниже,
        // поэтому проверяем, что итоговый лимит не выше станционного и совпадает с минимумом по телам.
        double actual = model.SpeedLimitAt(probe, 0.0, maxSpeed);
        Assert.True(actual <= expected + 1e-12);
        Assert.True(actual < maxSpeed);
    }

    [Fact]
    public void FollowingApproachLimitFromEnvelopeBoundaryToSurface_TakesAboutFourAndHalfSeconds()
    {
        var sim = new WorldSimulation(1);
        double maxSpeed = ShipPhysicsProfile.Default.MaxSpeed;
        double starRadius = sim.SystemModel.StarRadius;
        double envelope = ScaleModelV2.BrakingEnvelopeClearance;
        var start = new Vector3D(starRadius + envelope, 0.0, 0.0);
        Vector3D toStar = new Vector3D(-1.0, 0.0, 0.0);
        Quaternion orientation = Quaternion.FromToRotation(ShipAxes.Forward, toStar);
        sim.InitializeShip(start, toStar * maxSpeed, orientation, Vector3D.Zero);

        const double physicsDt = 1.0 / 1000.0;
        int guard = 0;
        while (!sim.Destroyed && sim.CaptureSnapshot().Position.Length - starRadius > 0.0 && guard++ < 12000)
        {
            sim.Advance(physicsDt);
        }

        Assert.True(sim.Destroyed, "У поверхности звезды свип-коллизия должна уничтожить корабль.");
        double expectedTime = (maxSpeed - (ScaleModelV2.SurfaceFloorFactor * starRadius)) / ScaleModelV2.ApproachDecel;
        V2TestKit.Close(expectedTime, sim.SimTime, 0.08);
        Assert.InRange(sim.SimTime, 4.25, 4.55);
    }

    // ---------- Локальная система отсчёта планеты ----------

    [Fact]
    public void LocalFrame_KeepsShipAtFixedOffsetFromPlanet_ForTenSeconds_EliteAligned()
    {
        var sim = new WorldSimulation(1234);
        StarSystemModel model = sim.SystemModel;
        Vector3D bodyPosition = model.BodyPosition(0, sim.SimTime);
        Vector3D normal = Vector3D.Cross(bodyPosition, model.BodyVelocity(0, sim.SimTime)).Normalized();
        double offset = 0.25 * model.LocalFrameRadius(0);
        Vector3D start = bodyPosition + (normal * offset);
        sim.InitializeShip(start, Vector3D.Zero);

        for (int i = 0; i < 600; i++)
        {
            sim.Advance(Dt);
        }

        SimulationSnapshot snapshot = sim.CaptureSnapshot();
        double distance = model.DistanceToBody(0, snapshot.Position, snapshot.SimTime);
        V2TestKit.Relative(offset, distance, 1e-9, "в локальном фрейме смещение от планеты сохраняется");
        Assert.True((snapshot.Position - start).Length > 0.01, "В локальном фрейме корабль движется вместе с планетой.");
        Assert.Equal(0.0, snapshot.Speed, 12);
        Assert.False(sim.Destroyed);
    }

    [Fact]
    public void LocalFrame_IsNotUsedInNewtonian_PlanetMovesAwayFromShip()
    {
        var sim = new WorldSimulation(1234) { FlightMode = FlightMode.Newtonian };
        StarSystemModel model = sim.SystemModel;
        Vector3D bodyPosition = model.BodyPosition(0, sim.SimTime);
        Vector3D planetVelocity = model.BodyVelocity(0, sim.SimTime);
        Vector3D normal = Vector3D.Cross(bodyPosition, planetVelocity).Normalized();
        double offset = 0.25 * model.LocalFrameRadius(0);
        Vector3D start = bodyPosition + (normal * offset);
        // Скорость выше скорости убегания от планеты на этой дистанции, чтобы не упасть на неё.
        sim.InitializeShip(start, planetVelocity + (normal * 0.005));

        for (int i = 0; i < 600; i++)
        {
            sim.Advance(Dt);
        }

        SimulationSnapshot snapshot = sim.CaptureSnapshot();
        double distance = model.DistanceToBody(0, snapshot.Position, snapshot.SimTime);
        Assert.True(distance > 10.0 * offset,
            $"В Newtonian локального фрейма нет: планета и корабль расходятся, distance={distance:E3}.");
        Assert.False(sim.Destroyed);
    }

    [Fact]
    public void LocalFrame_KeepsShipNearMovingStationHost_ForTenSeconds()
    {
        int systemIndex = FindStationSystemIndex(StationSeed);
        var sim = new WorldSimulation(StationSeed);
        sim.SetCurrentSystem(0, systemIndex);
        StarSystemModel model = sim.SystemModel;
        StationData station = model.Station!;
        Vector3D stationStart = model.StationPosition(sim.SimTime);
        Vector3D hostStart = model.BodyPosition(station.HostBodyIndex, sim.SimTime);
        Vector3D outward = (stationStart - hostStart).Normalized();
        double initialOffset = (stationStart - hostStart).Length;

        // Точка чуть дальше дока станции (вне сферы станции), но внутри локального фрейма хозяина.
        Vector3D start = stationStart + (outward * (model.StationDockRadius * 2.0));
        sim.InitializeShip(start, Vector3D.Zero);

        for (int i = 0; i < 600; i++)
        {
            sim.Advance(Dt);
        }

        SimulationSnapshot snapshot = sim.CaptureSnapshot();
        double hostDistance = model.DistanceToBody(station.HostBodyIndex, snapshot.Position, snapshot.SimTime);
        Assert.True(hostDistance <= model.LocalFrameRadius(station.HostBodyIndex));
        V2TestKit.Relative(initialOffset + (model.StationDockRadius * 2.0), hostDistance, 1e-9);
        Assert.True((snapshot.Position - start).Length > 0.001,
            "Корабль рядом со станцией должен следовать за планетой-хозяином.");
        Assert.Equal(0.0, snapshot.Speed, 12);
        Assert.False(snapshot.Supercruise);
        Assert.False(snapshot.DockedStation);
        Assert.False(sim.Destroyed);
    }

    private static double ExpectedAfterLimiter(StarSystemModel model, Vector3D position, double time, double speed, double dt)
    {
        // Лимитер подлёта: v ← max(limit, v − a·dt), если v > limit.
        double limit = model.SpeedLimitAt(position, time, ShipPhysicsProfile.Default.MaxSpeed);
        if (speed > limit)
        {
            return Math.Max(limit, speed - (ShipPhysicsProfile.Default.SpeedAcceleration * dt));
        }

        return speed;
    }

    [Fact]
    public void LocalFrame_Entering_SubtractsFrameBodyVelocity_WithoutKick()
    {
        // Тест про кинематику преобразования фрейма: коридор подхода отключён, иначе полный ход
        // 0.01 AU/с в планету с 2.7e-3 AU тормозится (тормозной путь 0.011 AU) и корабль не догоняет тело.
        // Мягкий лимитер подлёта (ApproachAssistEnabled) остаётся включён — от него зависит ожидание ниже.
        var sim = new WorldSimulation(1234) { ApproachCorridorEnabled = false };
        StarSystemModel model = sim.SystemModel;
        double frameRadius = model.LocalFrameRadius(0);
        Vector3D planetPosition = model.BodyPosition(0, sim.SimTime);
        Vector3D normal = Vector3D.Cross(planetPosition, model.BodyVelocity(0, sim.SimTime)).Normalized();
        double speed = 0.01;
        Vector3D start = planetPosition + (normal * (frameRadius * 1.2));
        V2TestKit.PlaceAt(sim, start, normal * -1.0, speed);
        Assert.Equal(0.01, sim.Speed, 12);

        bool crossed = false;
        for (int tick = 0; tick < 120; tick++)
        {
            SimulationSnapshot beforeSnapshot = sim.CaptureSnapshot();
            double before = sim.Speed;
            double timeBefore = sim.SimTime;
            double distanceAtTickStart = model.DistanceToBody(0, beforeSnapshot.Position, timeBefore);
            bool entersOnThisTick = distanceAtTickStart <= frameRadius;
            Vector3D nose = sim.Orientation.Rotate(ShipAxes.Forward);
            sim.Advance(Dt);
            if (!entersOnThisTick)
            {
                continue;
            }

            crossed = true;
            SimulationSnapshot snapshot = sim.CaptureSnapshot();
            double converted = Math.Min(
                ShipPhysicsProfile.Default.MaxSpeed,
                (nose * before - model.BodyVelocity(0, timeBefore)).Length);
            double expectedSpeed = ExpectedAfterLimiter(model, beforeSnapshot.Position, timeBefore, converted, Dt);
            V2TestKit.Close(expectedSpeed, snapshot.Speed, 1e-9,
                "вход в фрейм: v_rel = |v_inertial − v_тела|, затем лимитер подлёта");
            // Старое поведение (без вычитания скорости тела) оставило бы скорость ≈ speed − a·dt.
            double naive = ExpectedAfterLimiter(model, beforeSnapshot.Position, timeBefore, before, Dt);
            Assert.True(Math.Abs(expectedSpeed - naive) > 1e-3,
                $"Преобразование фрейма должно менять скорость на скорость тела: expected={expectedSpeed}, naive={naive}");
            break;
        }

        Assert.True(crossed, "Корабль не вошёл в локальный фрейм планеты.");
    }

    [Fact]
    public void LocalFrame_Exiting_AddsFrameBodyVelocity_WithoutKick()
    {
        var sim = new WorldSimulation(1234);
        StarSystemModel model = sim.SystemModel;
        double frameRadius = model.LocalFrameRadius(0);
        Vector3D planetPosition = model.BodyPosition(0, sim.SimTime);
        Vector3D normal = Vector3D.Cross(planetPosition, model.BodyVelocity(0, sim.SimTime)).Normalized();
        double relativeSpeed = 0.008;
        Vector3D start = planetPosition + (normal * (frameRadius * 0.9));
        V2TestKit.PlaceAt(sim, start, normal, relativeSpeed);

        bool crossed = false;
        for (int tick = 0; tick < 200; tick++)
        {
            SimulationSnapshot beforeSnapshot = sim.CaptureSnapshot();
            double before = sim.Speed;
            double timeBefore = sim.SimTime;
            double distanceAtTickStart = model.DistanceToBody(0, beforeSnapshot.Position, timeBefore);
            bool exitsOnThisTick = distanceAtTickStart > frameRadius;
            Vector3D nose = sim.Orientation.Rotate(ShipAxes.Forward);
            sim.Advance(Dt);
            if (!exitsOnThisTick)
            {
                continue;
            }

            crossed = true;
            SimulationSnapshot snapshot = sim.CaptureSnapshot();
            double converted = Math.Min(
                ShipPhysicsProfile.Default.MaxSpeed,
                (nose * before + model.BodyVelocity(0, timeBefore)).Length);
            double expectedSpeed = ExpectedAfterLimiter(model, beforeSnapshot.Position, timeBefore, converted, Dt);
            V2TestKit.Close(expectedSpeed, snapshot.Speed, 1e-9,
                "выход из фрейма: v_inertial = |v_rel + v_тела|, затем лимитер подлёта");
            double naive = ExpectedAfterLimiter(model, beforeSnapshot.Position, timeBefore, before, Dt);
            Assert.True(Math.Abs(expectedSpeed - naive) > 1e-3,
                $"Преобразование фрейма должно менять скорость на скорость тела: expected={expectedSpeed}, naive={naive}");
            break;
        }

        Assert.True(crossed, "Корабль не вышел из локального фрейма планеты.");
    }

    [Fact]
    public void LocalFrame_DoesNotProduceGForceSpike_OnBoundaryCrossing()
    {
        var sim = new WorldSimulation(1234);
        StarSystemModel model = sim.SystemModel;
        double frameRadius = model.LocalFrameRadius(0);
        Vector3D planetPosition = model.BodyPosition(0, sim.SimTime);
        Vector3D normal = Vector3D.Cross(planetPosition, model.BodyVelocity(0, sim.SimTime)).Normalized();
        V2TestKit.PlaceAt(sim, planetPosition + (normal * (frameRadius * 1.1)), normal * -1.0, 0.01);

        for (int tick = 0; tick < 120; tick++)
        {
            sim.Advance(Dt);
            SimulationSnapshot snapshot = sim.CaptureSnapshot();
            Assert.True(snapshot.GForce.Length < 1.0,
                $"Скачок перегрузки при пересечении границы фрейма: {snapshot.GForce.Length} g");
        }
    }

    // ---------- Суперкруиз ----------

    [Fact]
    public void Supercruise_AcceleratesToMaxInQuarterSecond_AndCoversExactPath()
    {
        var sim = new WorldSimulation(Seed);
        V2TestKit.PlaceAt(sim, WorldSimulation.ShipSpawn, new Vector3D(0.0, 0.0, 1.0), 0.0);
        sim.Enqueue(new SetSupercruiseCommand(1, 0, true));
        sim.Enqueue(new MoveCommand(1, 1, 1.0, 0.0));

        for (int i = 0; i < 15; i++) // 0.25 с
        {
            sim.Advance(Dt);
        }

        SimulationSnapshot quarter = sim.CaptureSnapshot();
        Assert.True(quarter.Supercruise);
        V2TestKit.Close(1.0, quarter.Speed, 1e-12);
        V2TestKit.Close(1.0, quarter.Velocity.Length, 1e-12);
        V2TestKit.Close(0.125, (quarter.Position - WorldSimulation.ShipSpawn).Length, 1e-11, "путь разгона v²/(2a) = 0.125 AU");
        V2TestKit.Close(50.0 - (WorldSimulation.SupercruiseFuelRate * 0.25), quarter.Fuel, 1e-12);

        for (int i = 0; i < 15; i++) // ещё 0.25 с, всего 0.5 с
        {
            sim.Advance(Dt);
        }

        SimulationSnapshot half = sim.CaptureSnapshot();
        V2TestKit.Close(0.375, (half.Position - WorldSimulation.ShipSpawn).Length, 1e-10, "0.5 с = 0.375 AU");
        V2TestKit.Close(1.0, half.Speed, 1e-12);
        V2TestKit.Close(50.0 - (WorldSimulation.SupercruiseFuelRate * 0.5), half.Fuel, 1e-12);
        Vector3D nose = half.Orientation.Rotate(ShipAxes.Forward);
        V2TestKit.Close(1.0, Vector3D.Dot(half.Velocity.Normalized(), nose), 1e-12);
    }

    [Fact]
    public void Supercruise_BurnsFuelProportionalToThrottle()
    {
        var sim = new WorldSimulation(Seed);
        V2TestKit.PlaceAt(sim, WorldSimulation.ShipSpawn, new Vector3D(0.0, 0.0, 1.0), 0.0);
        sim.Enqueue(new SetSupercruiseCommand(1, 0, true));
        sim.Enqueue(new MoveCommand(1, 1, 0.25, 0.0));
        for (int i = 0; i < 120; i++) // 2 с на 25 % газа
        {
            sim.Advance(Dt);
        }

        SimulationSnapshot snapshot = sim.CaptureSnapshot();
        Assert.True(snapshot.Supercruise);
        V2TestKit.Close(WorldSimulation.SupercruiseMaxSpeed, snapshot.Speed, 1e-12);
        V2TestKit.Close(50.0 - (WorldSimulation.SupercruiseFuelRate * 0.25 * 2.0), snapshot.Fuel, 1e-12);
    }

    [Fact]
    public void Supercruise_EngageIsRejectedInsideEnvelope()
    {
        var sim = new WorldSimulation(Seed);
        double starRadius = sim.SystemModel.StarRadius;
        sim.InitializeShip(new Vector3D(starRadius + 0.02, 0.0, 0.0), Vector3D.Zero);
        Assert.True(sim.SystemModel.SpeedLimitAt(sim.CaptureSnapshot().Position, sim.SimTime, ShipPhysicsProfile.Default.MaxSpeed)
            < ShipPhysicsProfile.Default.MaxSpeed);

        sim.Enqueue(new SetSupercruiseCommand(1, 0, true));
        sim.Advance(Dt);

        Assert.False(sim.SupercruiseActive);
        Assert.False(sim.CaptureSnapshot().Supercruise);
    }

    [Fact]
    public void Supercruise_EngageIsRejectedWhileDockedAtStation()
    {
        int systemIndex = FindStationSystemIndex(StationSeed);
        var sim = new WorldSimulation(StationSeed);
        sim.SetCurrentSystem(0, systemIndex);
        Vector3D station = sim.SystemModel.StationPosition(sim.SimTime);
        sim.InitializeShip(station, Vector3D.Zero);

        sim.Enqueue(new DockStationCommand(1, 0));
        sim.Enqueue(new SetSupercruiseCommand(1, 1, true));
        sim.Advance(Dt);

        Assert.True(sim.DockedStation);
        Assert.False(sim.SupercruiseActive);
    }

    [Fact]
    public void Supercruise_EngageIsRejectedWithZeroFuelInNewtonianAndWhenDestroyed()
    {
        var noFuel = new WorldSimulation(Seed, ShipPhysicsProfile.Default with { FuelMass = 0.0 });
        V2TestKit.PlaceAt(noFuel, WorldSimulation.ShipSpawn, new Vector3D(0.0, 0.0, 1.0), 0.0);
        noFuel.Enqueue(new SetSupercruiseCommand(1, 0, true));
        noFuel.Advance(Dt);
        Assert.False(noFuel.SupercruiseActive);

        var newtonian = new WorldSimulation(Seed) { FlightMode = FlightMode.Newtonian };
        V2TestKit.PlaceAt(newtonian, WorldSimulation.ShipSpawn, new Vector3D(0.0, 0.0, 1.0), 0.0);
        newtonian.Enqueue(new SetSupercruiseCommand(1, 0, true));
        newtonian.Advance(Dt);
        Assert.False(newtonian.SupercruiseActive);

        // Разрушение: жёсткий удар о звезду на большом шаге, затем попытка включить суперкруиз.
        var destroyed = new WorldSimulation(1234);
        double starRadius = destroyed.SystemModel.StarRadius;
        V2TestKit.PlaceAt(destroyed, new Vector3D(starRadius + 0.1, 0.0, 0.0), new Vector3D(-1.0, 0.0, 0.0), 0.02);
        destroyed.Advance(10.0);
        Assert.True(destroyed.Destroyed);
        destroyed.InitializeShip(WorldSimulation.ShipSpawn, Vector3D.Zero);
        destroyed.Enqueue(new SetSupercruiseCommand(1, 1, true));
        destroyed.Advance(Dt);
        Assert.False(destroyed.SupercruiseActive);
    }

    [Fact]
    public void Supercruise_DisengageCommand_ReturnsToNormalSpeed()
    {
        var sim = new WorldSimulation(Seed);
        V2TestKit.PlaceAt(sim, WorldSimulation.ShipSpawn, new Vector3D(0.0, 0.0, 1.0), 0.0);
        sim.Enqueue(new SetSupercruiseCommand(1, 0, true));
        sim.Enqueue(new MoveCommand(1, 1, 1.0, 0.0));
        for (int i = 0; i < 60; i++)
        {
            sim.Advance(Dt);
        }

        V2TestKit.Close(1.0, sim.Speed, 1e-12);
        Assert.True(sim.SupercruiseActive);

        sim.Enqueue(new SetSupercruiseCommand(1, 2, false));
        sim.Advance(Dt);

        SimulationSnapshot snapshot = sim.CaptureSnapshot();
        Assert.False(snapshot.Supercruise);
        V2TestKit.Close(ShipPhysicsProfile.Default.MaxSpeed, snapshot.Speed, 1e-12);
        V2TestKit.Close(ShipPhysicsProfile.Default.MaxSpeed, snapshot.Velocity.Length, 1e-12);
        Assert.True(snapshot.GForce.Length < 1.0, "Ручное выключение не даёт спайка перегрузки.");
    }

    [Fact]
    public void Supercruise_AutoDropsWhenFuelIsEmpty_WithoutSpike()
    {
        var sim = new WorldSimulation(Seed, ShipPhysicsProfile.Default with { FuelMass = 0.1 });
        V2TestKit.PlaceAt(sim, WorldSimulation.ShipSpawn, new Vector3D(0.0, 0.0, 1.0), 0.0);
        sim.Enqueue(new SetSupercruiseCommand(1, 0, true));
        sim.Enqueue(new MoveCommand(1, 1, 1.0, 0.0));

        int guard = 0;
        do
        {
            sim.Advance(Dt);
            SimulationSnapshot step = sim.CaptureSnapshot();
            Assert.True(step.GForce.Length < 1e-12, "В суперкруизе и тике автосброса перегрузка не скачет.");
            guard++;
        }
        while (sim.SupercruiseActive && guard < 1000);

        Assert.False(sim.SupercruiseActive);
        Assert.True(guard < 1000, "Суперкруиз должен автоматически сброситься при Fuel == 0.");
        SimulationSnapshot snapshot = sim.CaptureSnapshot();
        Assert.False(snapshot.Supercruise);
        V2TestKit.Close(0.0, snapshot.Fuel, 1e-12);
        V2TestKit.Close(ShipPhysicsProfile.Default.MaxSpeed, snapshot.Speed, 1e-12);
        Assert.True(snapshot.Position.Z > WorldSimulation.ShipSpawn.Z);
    }

    [Fact]
    public void Supercruise_ReplayWithCodecRoundTrip_IsDeterministic()
    {
        ReplayCommand[] commands =
        {
            new(0, new SetSupercruiseCommand(1, 0, true)),
            new(0, new MoveCommand(1, 1, 1.0, 0.0)),
            new(120, new MoveCommand(1, 2, 0.0, 0.0)),
            new(180, new SetSupercruiseCommand(1, 3, false)),
            new(240, new MoveCommand(1, 4, 1.0, 0.0)),
        };

        SimulationSnapshot first = RunSupercruiseManual(commands, out string firstHash);
        SimulationSnapshot second = RunSupercruiseManual(commands, out string secondHash);

        Assert.Equal(firstHash, secondHash);
        Assert.Equal(SnapshotDigest.Compute(first), firstHash);
        Assert.Equal(MessageCodec.EncodePayload(first), MessageCodec.EncodePayload(second));
        Assert.False(first.Supercruise);
        Assert.Equal(300, first.Tick);

        ReplayResult replayA = SimulationReplay.Run(Seed, Dt, 300, commands);
        ReplayResult replayB = SimulationReplay.Run(Seed, Dt, 300, commands);
        Assert.Equal(replayA.SnapshotHash, replayB.SnapshotHash);
        Assert.Equal(MessageCodec.EncodePayload(replayA.Snapshot), MessageCodec.EncodePayload(replayB.Snapshot));
    }

    [Fact]
    public void Supercruise_ChangesSnapshotAndDigest_ComparedToNormalFlight()
    {
        SimulationSnapshot cruise = RunShortFlight(engageSupercruise: true, out string cruiseHash);
        SimulationSnapshot normal = RunShortFlight(engageSupercruise: false, out string normalHash);

        Assert.NotEqual(cruiseHash, normalHash);
        Assert.True(cruise.Supercruise);
        Assert.False(normal.Supercruise);
        V2TestKit.Close(1.0, cruise.Speed, 1e-12);
        Assert.InRange(normal.Speed, 0.0040, 0.0046);
    }

    [Fact]
    public void Digest_V9_DependsOnSupercruiseField()
    {
        Assert.Equal("darkspace-snapshot-v9", SnapshotDigest.FormatVersion);
        Assert.Equal(12, SnapshotDigest.DecimalPlaces);
        SimulationSnapshot snapshot = new WorldSimulation(Seed).CaptureSnapshot();
        Assert.False(snapshot.Supercruise);
        Assert.NotEqual(
            SnapshotDigest.Compute(snapshot),
            SnapshotDigest.Compute(snapshot with { Supercruise = true }));
    }

    private static SimulationSnapshot RunShortFlight(bool engageSupercruise, out string hash)
    {
        var sim = new WorldSimulation(Seed) { ApproachAssistEnabled = false };
        V2TestKit.PlaceAt(sim, WorldSimulation.ShipSpawn, new Vector3D(0.0, 0.0, 1.0), 0.0);
        sim.Enqueue(new SetSupercruiseCommand(1, 0, engageSupercruise));
        sim.Enqueue(new MoveCommand(1, 1, 1.0, 0.0));
        for (int i = 0; i < 60; i++)
        {
            sim.Advance(Dt);
        }

        SimulationSnapshot snapshot = sim.CaptureSnapshot();
        hash = SnapshotDigest.Compute(snapshot);
        return snapshot;
    }

    private static SimulationSnapshot RunSupercruiseManual(ReplayCommand[] commands, out string hash)
    {
        var sim = new WorldSimulation(Seed);
        V2TestKit.PlaceAt(sim, WorldSimulation.ShipSpawn, new Vector3D(0.0, 0.0, 1.0), 0.0);
        for (int tick = 0; tick < 300; tick++)
        {
            foreach (ReplayCommand entry in commands.Where(entry => entry.Tick == tick))
            {
                sim.Enqueue(CommandCodec.Decode(CommandCodec.Encode(entry.Command)));
            }

            sim.Advance(Dt);
        }

        SimulationSnapshot snapshot = sim.CaptureSnapshot();
        hash = SnapshotDigest.Compute(snapshot);
        return snapshot;
    }
}
