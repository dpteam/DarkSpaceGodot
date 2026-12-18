using DarkSpace.Core.Data;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Physics;
using DarkSpace.Core.Systems.Planets;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты отклика на столкновения: поверхности, разрушение, отскок, посадка, суперкруиз без туннелирования.</summary>
public sealed class CollisionResponseTests
{
    private static readonly ulong LandingWorldSeed = V2TestKit.FindWorldSeed(
        type => type != PlanetType.GasGiant && type != PlanetType.Ice,
        requireStation: true);

    [Fact]
    public void EliteAligned_FullThrottleNearSurface_BouncesWithoutAutoLanding_NotInside()
    {
        // Коридор подхода отключён: тест проверяет именно отклик на касание (отскок без авто-посадки)
        // под мягким лимитером подлёта. С включённым коридором контакт не наступает — см.
        // PlanetApproachGuardTests.
        var sim = new WorldSimulation(LandingWorldSeed) { ApproachCorridorEnabled = false };
        StarSystemModel model = sim.SystemModel;
        Assert.Equal(LandingPhase.None, sim.LandingPhase);
        Assert.NotEqual(PlanetType.GasGiant, model.Body(0).Planet.Type);

        double distance = 0.3 * model.LocalFrameRadius(0);
        (Vector3D start, Vector3D nose) = V2TestKit.PlanetNormalApproach(
            sim,
            0,
            clearance: distance - model.BodyRadius(0));
        V2TestKit.PlaceAt(sim, start, nose, speed: 0.0);
        sim.Enqueue(new MoveCommand(1, 0, 1.0, 0.0, 0.0));

        double minDistance = double.MaxValue;
        for (int tick = 0; tick < 360; tick++)
        {
            sim.Advance(V2TestKit.Dt60);
            SimulationSnapshot step = sim.CaptureSnapshot();
            double radiusNow = model.DistanceToBody(0, step.Position, step.SimTime);
            Assert.True(radiusNow >= model.BodyRadius(0) - 1e-12, "Корабль оказался внутри планеты.");
            // Авто-посадка «мягким касанием» без команды F отключена: контакт — только отскок.
            Assert.Equal(LandingPhase.None, step.Landing.Phase);
            Assert.Equal(-1, step.DockedBodyIndex);
            Assert.Equal(-1, step.Landing.BodyIndex);
            Assert.False(step.Destroyed);
            minDistance = Math.Min(minDistance, radiusNow);
        }

        Assert.False(sim.Destroyed, "Контакт под лимитером не должен разрушать корабль.");
        Assert.Equal(LandingPhase.None, sim.LandingPhase);
        Assert.Equal(-1, sim.DockedBodyIndex);
        double contactRadius = model.ContactRadius(0);
        Assert.True(minDistance <= contactRadius + 1e-9,
            $"Корабль должен был коснуться сферы контакта и отскочить: minDistance={minDistance:R}, contact={contactRadius:R}.");
        Assert.True(minDistance >= model.BodyRadius(0) - 1e-12);

        SimulationSnapshot snapshot = sim.CaptureSnapshot();
        Assert.Equal(LandingPhase.None, snapshot.Landing.Phase);
        Assert.Equal(-1, snapshot.Landing.BodyIndex);
        V2TestKit.Close(0.0, snapshot.Landing.Progress, 1e-15);
        Assert.Equal(0.0, snapshot.Landing.AltitudeKm, 12);
        Assert.Equal(0.0, snapshot.Landing.EntryHeat, 12);
    }

    [Fact]
    public void Newtonian_HighSpeedImpactOnPlanet_DestroysAndClampsToContactSphere()
    {
        var sim = new WorldSimulation(LandingWorldSeed) { FlightMode = FlightMode.Newtonian, ApproachAssistEnabled = false };
        StarSystemModel model = sim.SystemModel;
        (Vector3D start, Vector3D nose) = V2TestKit.PlanetNormalApproach(sim, 0, clearance: 0.02);
        Vector3D planetVelocity = model.BodyVelocity(0, sim.SimTime);
        sim.InitializeShip(start, planetVelocity + (nose * 0.02));

        int guard = 0;
        while (!sim.Destroyed && guard++ < 600)
        {
            sim.Advance(V2TestKit.Dt60);
        }

        Assert.True(sim.Destroyed);
        Assert.True(guard < 600);
        SimulationSnapshot snapshot = sim.CaptureSnapshot();
        Assert.Equal(LandingPhase.None, snapshot.Landing.Phase);
        Assert.Equal(-1, snapshot.DockedBodyIndex);
        double contact = model.ContactRadius(0);
        double distance = model.DistanceToBody(0, snapshot.Position, snapshot.SimTime);
        Assert.InRange(distance, contact * (1.0 - 1e-12), contact + 1e-8);
        Assert.Equal(0.0, snapshot.Speed, 12);
    }

    [Fact]
    public void Newtonian_HighSpeedImpactOnStar_DestroysEvenWithHugeTick()
    {
        var sim = new WorldSimulation(1234) { FlightMode = FlightMode.Newtonian };
        StarSystemModel model = sim.SystemModel;
        double radius = model.StarRadius;
        // Шаг 1 с при скорости 1 AU/с: отрезок 1 AU протыкает звезду насквозь — свип обязан поймать контакт.
        sim.InitializeShip(new Vector3D(radius + 0.1, 0.0, 0.0), new Vector3D(-1.0, 0.0, 0.0));
        sim.Advance(1.0);

        SimulationSnapshot snapshot = sim.CaptureSnapshot();
        Assert.True(snapshot.Destroyed);
        double distance = snapshot.Position.Length;
        double contact = radius + ScaleModelV2.HullClearanceAu;
        Assert.InRange(distance, radius, contact + 1e-8);
        Assert.Equal(LandingPhase.None, snapshot.Landing.Phase);
    }

    [Fact]
    public void Newtonian_ImpactOnGasGiant_Destroys_OnContactSphere()
    {
        ulong gasSeed = V2TestKit.FindWorldSeed(type => type == PlanetType.GasGiant, requireStation: false);
        var sim = new WorldSimulation(gasSeed) { FlightMode = FlightMode.Newtonian, ApproachAssistEnabled = false };
        StarSystemModel model = sim.SystemModel;
        Assert.Equal(PlanetType.GasGiant, model.Body(0).Planet.Type);

        (Vector3D start, Vector3D nose) = V2TestKit.PlanetNormalApproach(sim, 0, clearance: 0.05);
        Vector3D planetVelocity = model.BodyVelocity(0, sim.SimTime);
        sim.InitializeShip(start, planetVelocity + (nose * 0.02));

        int guard = 0;
        while (!sim.Destroyed && guard++ < 800)
        {
            sim.Advance(V2TestKit.Dt60);
        }

        Assert.True(sim.Destroyed);
        Assert.Equal(LandingPhase.None, sim.LandingPhase);
        double distance = model.DistanceToBody(0, sim.CaptureSnapshot().Position, sim.SimTime);
        double contact = model.ContactRadius(0);
        Assert.InRange(distance, contact * (1.0 - 1e-12), contact + 1e-8);
    }

    [Fact]
    public void Newtonian_MediumSpeedImpactOnPlanet_BouncesWithReducedSpeed()
    {
        var sim = new WorldSimulation(LandingWorldSeed) { FlightMode = FlightMode.Newtonian, ApproachAssistEnabled = false };
        StarSystemModel model = sim.SystemModel;
        // Стартуем в 300 км над контактной сферой: при поверхностной гравитации 0.18 AU/с²
        // прирост скорости за ~1 мс пренебрежим, поэтому скорость удара ≈ 0.002 AU/с
        // (между MaxTouchdown 5e-4 и CrashSpeed 5e-3) — должен произойти отскок.
        (Vector3D start, Vector3D nose) = V2TestKit.PlanetNormalApproach(sim, 0, clearance: 2.0e-6);
        Vector3D planetVelocity = model.BodyVelocity(0, sim.SimTime);
        Vector3D normal = nose * -1.0;
        sim.InitializeShip(start, planetVelocity + (nose * 0.002));

        const double smallDt = 1.0e-4;
        bool bounced = false;
        int guard = 0;
        while (!sim.Destroyed && guard++ < 400)
        {
            sim.Advance(smallDt);
            SimulationSnapshot step = sim.CaptureSnapshot();
            Vector3D radial = (step.Position - model.BodyPosition(0, step.SimTime)).Normalized();
            Vector3D relativeVelocity = step.Velocity - model.BodyVelocity(0, step.SimTime);
            double radialVelocity = Vector3D.Dot(relativeVelocity, radial);
            if (radialVelocity > 0.0 && Vector3D.Dot(relativeVelocity, normal) > 0.0)
            {
                bounced = true;
                Assert.False(step.Destroyed);
                Assert.Equal(LandingPhase.None, step.Landing.Phase);
                Assert.Equal(-1, step.DockedBodyIndex);
                Assert.True(relativeVelocity.Length < 0.002, "Отскок должен уменьшать скорость.");
                Assert.True(relativeVelocity.Length > 0.0001);
                double contact = model.ContactRadius(0);
                double distance = model.DistanceToBody(0, step.Position, step.SimTime);
                Assert.InRange(distance, contact * (1.0 - 1e-12), contact + 1e-7);
                break;
            }
        }

        Assert.True(bounced, "Ожидался отскок от поверхности планеты.");
    }

    [Fact]
    public void StationContact_HighSpeedDestroys_LowSpeedBounces()
    {
        ulong stationSeed = V2TestKit.FindWorldSeed(
            type => type != PlanetType.GasGiant && type != PlanetType.Ice,
            requireStation: true);
        StarSystemModel model = new WorldSimulation(stationSeed).SystemModel;
        StationData station = model.Station!;
        double contact = model.StationRadius + ScaleModelV2.HullClearanceAu;

        // Жёсткий удар: относительная скорость 0.002 AU/с > StationCrashSpeed (5e-4) → разрушение.
        var crash = new WorldSimulation(stationSeed) { FlightMode = FlightMode.Newtonian, ApproachAssistEnabled = false };
        Vector3D stationPosition = crash.SystemModel.StationPosition(crash.SimTime);
        Vector3D stationVelocity = crash.SystemModel.StationVelocity(crash.SimTime);
        Vector3D dir = (stationPosition - crash.SystemModel.BodyPosition(station.HostBodyIndex, crash.SimTime)).Normalized();
        crash.InitializeShip(stationPosition + (dir * (contact + 0.0005)), stationVelocity - (dir * 0.002));
        int guard = 0;
        while (!crash.Destroyed && guard++ < 400)
        {
            crash.Advance(V2TestKit.Dt60);
        }

        Assert.True(crash.Destroyed);
        double crashDistance = crash.SystemModel.DistanceToStation(crash.CaptureSnapshot().Position, crash.SimTime);
        Assert.InRange(crashDistance, contact * (1.0 - 1e-12), contact + 1e-6);

        // Мягкий контакт: относительная скорость 1e-4 AU/с < StationCrashSpeed → отскок без разрушения.
        var soft = new WorldSimulation(stationSeed) { FlightMode = FlightMode.Newtonian, ApproachAssistEnabled = false };
        Vector3D softStationPosition = soft.SystemModel.StationPosition(soft.SimTime);
        Vector3D softStationVelocity = soft.SystemModel.StationVelocity(soft.SimTime);
        Vector3D softDir = (softStationPosition - soft.SystemModel.BodyPosition(station.HostBodyIndex, soft.SimTime)).Normalized();
        soft.InitializeShip(softStationPosition + (softDir * (contact + 0.00001)), softStationVelocity - (softDir * 0.0001));
        bool bounced = false;
        guard = 0;
        while (!soft.Destroyed && guard++ < 200)
        {
            soft.Advance(V2TestKit.Dt60);
            SimulationSnapshot step = soft.CaptureSnapshot();
            Vector3D radial = (step.Position - soft.SystemModel.StationPosition(step.SimTime)).Normalized();
            Vector3D relativeVelocity = step.Velocity - soft.SystemModel.StationVelocity(step.SimTime);
            if (Vector3D.Dot(relativeVelocity, radial) > 0.0 && Vector3D.Dot(relativeVelocity, softDir) > 0.0)
            {
                bounced = true;
                Assert.False(step.Destroyed);
                double distance = soft.SystemModel.DistanceToStation(step.Position, step.SimTime);
                Assert.InRange(distance, contact * (1.0 - 1e-12), contact + 1e-7);
                Assert.True(relativeVelocity.Length < 0.0001);
                break;
            }
        }

        Assert.True(bounced, "Мягкий контакт со станцией должен давать отскок.");
    }

    [Fact]
    public void Supercruise_TowardPlanet_AutoBrakesAndDropsBeforeSurface_WithoutSpike()
    {
        var sim = new WorldSimulation(LandingWorldSeed);
        StarSystemModel model = sim.SystemModel;
        const double startClearance = 0.3;
        (Vector3D start, Vector3D nose) = V2TestKit.PlanetNormalApproach(sim, 0, clearance: startClearance);
        V2TestKit.PlaceAt(sim, start, nose, speed: 0.0);
        Assert.True(model.SpeedLimitAt(start, sim.SimTime, ShipPhysicsProfile.Default.MaxSpeed)
            >= ShipPhysicsProfile.Default.MaxSpeed);

        sim.Enqueue(new SetSupercruiseCommand(1, 0, true));
        sim.Enqueue(new MoveCommand(1, 1, 1.0, 0.0));
        int guard = 0;
        double minimumClearance = double.MaxValue;
        double maxG = 0.0;
        while ((sim.SupercruiseActive || guard == 0) && !sim.Destroyed && guard++ < 4000)
        {
            double previousClearance = model.DistanceToBody(0, sim.CaptureSnapshot().Position, sim.SimTime) - model.BodyRadius(0);
            sim.Advance(V2TestKit.Dt60);
            SimulationSnapshot step = sim.CaptureSnapshot();
            double clearance = model.DistanceToBody(0, step.Position, step.SimTime) - model.BodyRadius(0);
            minimumClearance = Math.Min(minimumClearance, clearance);
            maxG = Math.Max(maxG, step.GForce.Length);
            if (step.Supercruise)
            {
                double allowed = model.SupercruiseSpeedLimitAt(step.Position, step.SimTime);
                Assert.True(step.Speed <= allowed + 1e-9, $"Скорость {step.Speed} выше кривой {allowed}");
                // Шаг за тик не должен превышать разумный предел (нет телепорта/проскока).
                Assert.True(previousClearance - clearance < 0.02, "Шаг суперкруиза проскочил тормозную кривую.");
            }
        }

        Assert.False(sim.SupercruiseActive, "Суперкруиз должен автоматически сброситься до поверхности.");
        Assert.True(guard < 4000);
        SimulationSnapshot final = sim.CaptureSnapshot();
        Assert.False(final.Destroyed, "Автоторможение должно предотвратить удар о планету.");
        Assert.False(final.Supercruise);
        Assert.True(final.Speed <= ShipPhysicsProfile.Default.MaxSpeed + 1e-9);
        Assert.True(minimumClearance > 0.0, "Корабль не должен оказаться внутри планеты.");
        double finalClearance = model.DistanceToBody(0, final.Position, final.SimTime) - model.BodyRadius(0);
        Assert.InRange(finalClearance, 0.03, ScaleModelV2.BrakingEnvelopeClearance + 0.02);
        V2TestKit.Close(0.0, final.GForce.Length, 1e-12, "В тике автосброса нет скачка перегрузки");
        Assert.True(maxG <= 1e-9, $"GForce в суперкруизе должен быть нулевым, получено {maxG}");
    }

    [Fact]
    public void Supercruise_LargeTick_DoesNotTunnelAndNeverEndsInsideBody()
    {
        // Звезда статична в инерциальной системе: даже при шаге 0.5 с (0.5 AU за тик)
        // свип-коллизия обязана поймать пересечение и не оставить корабль внутри звезды.
        var sim = new WorldSimulation(LandingWorldSeed);
        StarSystemModel model = sim.SystemModel;
        double clearance = 0.5;
        Vector3D start = new Vector3D(model.StarRadius + clearance, 0.0, 0.0);
        V2TestKit.PlaceAt(sim, start, new Vector3D(-1.0, 0.0, 0.0), speed: 0.0);
        Assert.True(model.SpeedLimitAt(start, sim.SimTime, ShipPhysicsProfile.Default.MaxSpeed)
            >= ShipPhysicsProfile.Default.MaxSpeed);
        sim.Enqueue(new SetSupercruiseCommand(1, 0, true));
        sim.Enqueue(new MoveCommand(1, 1, 1.0, 0.0));

        int guard = 0;
        while ((sim.SupercruiseActive || guard == 0) && !sim.Destroyed && guard++ < 30)
        {
            sim.Advance(0.5);
            SimulationSnapshot step = sim.CaptureSnapshot();
            double distance = step.Position.Length;
            Assert.True(distance >= model.StarRadius - 1e-12,
                $"Корабль внутри звезды после шага dt=0.5: distance={distance:E3}, R★={model.StarRadius:E3}");
            if (step.Destroyed)
            {
                break;
            }
        }

        SimulationSnapshot final = sim.CaptureSnapshot();
        Assert.False(final.Supercruise || sim.SupercruiseActive);
        Assert.True(final.Destroyed, "Проскок сквозь звезду на шаге dt=0.5 должен фиксироваться контактом.");
        double contact = model.StarRadius + ScaleModelV2.HullClearanceAu;
        Assert.InRange(final.Position.Length, model.StarRadius, contact + 1e-7);
    }

    [Fact]
    public void EliteAligned_HighSpeedLargeTick_IsCaughtBySweptCollision()
    {
        // Один тик длиной 1 с: при 0.02 AU/с шаг 0.0155 AU протыкает звезду насквозь;
        // свип-коллизия обязана остановить корабль на поверхности звезды.
        var sim = new WorldSimulation(LandingWorldSeed);
        StarSystemModel model = sim.SystemModel;
        double starRadius = model.StarRadius;
        double startDistance = starRadius + 0.015;
        V2TestKit.PlaceAt(sim, new Vector3D(startDistance, 0.0, 0.0), new Vector3D(-1.0, 0.0, 0.0),
            speed: ShipPhysicsProfile.Default.MaxSpeed);
        Assert.False(sim.Destroyed);

        sim.Advance(1.0);
        SimulationSnapshot snapshot = sim.CaptureSnapshot();
        Assert.True(snapshot.Destroyed, "Свип-коллизия должна поймать звезду даже при шаге 1 с.");
        double distance = snapshot.Position.Length;
        double contact = starRadius + ScaleModelV2.HullClearanceAu;
        Assert.InRange(distance, starRadius, contact + 1e-7);
        Assert.True(distance < startDistance - 0.01);
    }
}
