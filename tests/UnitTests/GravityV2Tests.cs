using DarkSpace.Core.Data;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Physics;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты гравитации V2: звезда + планеты, velocity Verlet, инварианты, GForce.</summary>
public sealed class GravityV2Tests
{
    [Fact]
    public void GravitySolver_StarOnly_ApproximatesPointMass()
    {
        StarSystemModel model = V2TestKit.Model(SpectralClass.G, 0);
        Assert.Equal(0, model.BodyCount);
        Vector3D position = new(0.4, 0.0, 0.0);
        Vector3D inverseSquare = Astro.PointMassAcceleration(model.Mu, position);
        Vector3D solved = GravitySolver.Acceleration(model, position, 0.0);
        Vector3D expected = (position * -1.0) * (model.Mu / (position.Length * position.Length * position.Length));
        V2TestKit.Close(inverseSquare.X, expected.X, 1e-20);
        V2TestKit.Relative(inverseSquare.Length, expected.Length, 1e-12);
        // Сглаживание 1e-6 AU на 0.4 AU даёт ошибку (ε/r)²·3/2 = 9.375e-12.
        V2TestKit.Relative(inverseSquare.Length, solved.Length, 2e-11);
        V2TestKit.Close(0.0, solved.X - inverseSquare.X, 1e-14);
        V2TestKit.Close(0.0, solved.Y, 1e-15);
        V2TestKit.Close(0.0, solved.Z, 1e-15);
        Assert.True(solved.X < 0.0, "Гравитация направлена к звезде.");
    }

    [Fact]
    public void GravitySolver_IncludesPlanetContribution()
    {
        StarSystemModel model = V2TestKit.Model(SpectralClass.G, 1, seed: 31415UL);
        Vector3D planetPosition = model.BodyPosition(0, 5.0);
        Vector3D planetVelocity = model.BodyVelocity(0, 5.0);
        Vector3D normal = Vector3D.Cross(planetPosition, planetVelocity).Normalized();
        double distance = 20.0 * model.BodyRadius(0);
        Vector3D probe = planetPosition + (normal * distance);

        Vector3D total = GravitySolver.Acceleration(model, probe, 5.0);
        Vector3D star = GravitySolver.StarAcceleration(model, probe);
        Vector3D planetPart = total - star;
        double expectedMagnitude = model.BodyMu(0) / (distance * distance);
        V2TestKit.Relative(expectedMagnitude, planetPart.Length, 1e-3, "вклад планеты ≈ μ_p/d²");
        V2TestKit.Close(-1.0, Vector3D.Dot(planetPart.Normalized(), normal), 1e-6, "к планете");

        // Сумма звезды и планет = star + planet0 + ...: проверим на 3 планетах.
        StarSystemModel multi = V2TestKit.Model(SpectralClass.G, 3, seed: 2718UL);
        Vector3D point = new(0.9, 0.3, 0.2);
        Vector3D sum = Astro.SoftenedGravityAcceleration(multi.Mu, point, ScaleModelV2.GravitySoftening);
        for (int i = 0; i < multi.BodyCount; i++)
        {
            Vector3D delta = point - multi.BodyPosition(i, 2.5);
            sum += Astro.SoftenedGravityAcceleration(multi.BodyMu(i), delta, ScaleModelV2.GravitySoftening);
        }

        Vector3D solver = GravitySolver.Acceleration(multi, point, 2.5);
        V2TestKit.Close(sum.X, solver.X, 1e-18);
        V2TestKit.Close(sum.Y, solver.Y, 1e-18);
        V2TestKit.Close(sum.Z, solver.Z, 1e-18);
    }

    [Fact]
    public void VelocityVerlet_StarOnly_ConservesEnergyAngularMomentumAndRadius()
    {
        StarSystemModel model = V2TestKit.Model(SpectralClass.G, 0);
        double mu = model.Mu;
        double epsilon = ScaleModelV2.GravitySoftening;
        const double dt = 1.0 / 240.0;

        foreach (double r0 in new[] { 0.4, 1.0 })
        {
            var position = new Vector3D(0.0, 0.0, r0);
            double v0 = Astro.SoftenedCircularSpeed(mu, r0, epsilon);
            var velocity = new Vector3D(v0, 0.0, 0.0);
            Vector3D acceleration = GravitySolver.Acceleration(model, position, 0.0);

            double e0 = Astro.SoftenedSpecificEnergy(mu, epsilon, position, velocity);
            double h0 = Astro.SpecificAngularMomentum(position, velocity);
            double maxEnergyDrift = 0.0;
            double maxMomentumDrift = 0.0;
            double minRadius = r0;
            double maxRadius = r0;

            for (int step = 0; step < 24000; step++)
            {
                Vector3D halfVelocity = velocity + (acceleration * (dt * 0.5));
                position += halfVelocity * dt;
                acceleration = GravitySolver.Acceleration(model, position, (step + 1) * dt);
                velocity = halfVelocity + (acceleration * (dt * 0.5));

                double energy = Astro.SoftenedSpecificEnergy(mu, epsilon, position, velocity);
                double h = Astro.SpecificAngularMomentum(position, velocity);
                maxEnergyDrift = Math.Max(maxEnergyDrift, Math.Abs((energy - e0) / e0));
                maxMomentumDrift = Math.Max(maxMomentumDrift, Math.Abs((h - h0) / h0));
                double radius = position.Length;
                minRadius = Math.Min(minRadius, radius);
                maxRadius = Math.Max(maxRadius, radius);
            }

            Assert.True(maxEnergyDrift < 1e-8, $"r0={r0}: дрейф энергии {maxEnergyDrift:E3}");
            Assert.True(maxMomentumDrift < 1e-10, $"r0={r0}: дрейф момента {maxMomentumDrift:E3}");
            Assert.True(maxRadius < r0 * 1.0001 && minRadius > r0 * 0.9999,
                $"r0={r0}: радиус {minRadius:R}…{maxRadius:R}");
        }
    }

    [Theory]
    [InlineData(0.4)]
    [InlineData(1.0)]
    public void WorldSimulation_Newtonian_FreeFall_ConservesEnergyMomentumAndRadius(double r0)
    {
        var sim = new WorldSimulation(0x0FFE1CEUL) { FlightMode = FlightMode.Newtonian };
        double mu = sim.SystemModel.Mu;
        Vector3D position = new(0.0, 0.0, r0);
        double v = Astro.SoftenedCircularSpeed(mu, r0, WorldSimulation.GravitySoftening);
        sim.InitializeShip(position, new Vector3D(v, 0.0, 0.0));

        SimulationSnapshot start = sim.CaptureSnapshot();
        double e0 = Astro.SoftenedSpecificEnergy(mu, WorldSimulation.GravitySoftening, start.Position, start.Velocity);
        double h0 = Astro.SpecificAngularMomentum(start.Position, start.Velocity);
        double worstEnergy = 0.0;
        double worstMomentum = 0.0;
        double minRadius = double.MaxValue;
        double maxRadius = 0.0;

        const double dt = 1.0 / 240.0;
        for (int i = 0; i < 24000; i++)
        {
            sim.Advance(dt);
            SimulationSnapshot s = sim.CaptureSnapshot();
            Assert.False(s.Destroyed, "Круговая орбита не должна сталкиваться с телами на 100 с.");
            double e = Astro.SoftenedSpecificEnergy(mu, WorldSimulation.GravitySoftening, s.Position, s.Velocity);
            double h = Astro.SpecificAngularMomentum(s.Position, s.Velocity);
            worstEnergy = Math.Max(worstEnergy, Math.Abs((e - e0) / e0));
            worstMomentum = Math.Max(worstMomentum, Math.Abs((h - h0) / h0));
            double r = s.Position.Length;
            minRadius = Math.Min(minRadius, r);
            maxRadius = Math.Max(maxRadius, r);
        }

        // Планетная гравитация — слабое возмущение (μ_p/μ★ ~ 1e-6), поэтому допуск 1 % с запасом.
        Assert.True(worstEnergy < 0.01, $"r0={r0}: энергия дрейфует на {worstEnergy:P2}");
        Assert.True(worstMomentum < 1e-3, $"r0={r0}: момент дрейфует на {worstMomentum:P2}");
        Assert.True(maxRadius < r0 * 1.02 && minRadius > r0 * 0.98,
            $"r0={r0}: радиус {minRadius:R}…{maxRadius:R}");
    }

    [Fact]
    public void WorldSimulation_Newtonian_PlanetGravityPullsShipTowardPlanet()
    {
        var sim = new WorldSimulation(1234) { FlightMode = FlightMode.Newtonian, ApproachAssistEnabled = false };
        (Vector3D start, _) = V2TestKit.PlanetNormalApproach(sim, 0, clearance: 0.05);
        Vector3D normal = (start - sim.SystemModel.BodyPosition(0, sim.SimTime)).Normalized();
        sim.InitializeShip(start, Vector3D.Zero);

        for (int i = 0; i < 30; i++)
        {
            sim.Advance(1.0 / 30.0);
        }

        SimulationSnapshot snapshot = sim.CaptureSnapshot();
        Assert.False(snapshot.Destroyed);
        Vector3D planetVelocity = sim.SystemModel.BodyVelocity(0, snapshot.SimTime);
        Vector3D relativeVelocity = snapshot.Velocity - planetVelocity;
        Assert.True(Vector3D.Dot(relativeVelocity, normal * -1.0) > 0.0,
            "Гравитация планеты должна ускорять корабль к её центру.");
    }

    [Fact]
    public void WorldSimulation_DriftAndPlausibility_NoNaNs()
    {
        var sim = new WorldSimulation(0x0FFE1CEUL) { FlightMode = FlightMode.Newtonian };
        double mu = sim.SystemModel.Mu;
        const double r0 = 0.4;
        double v = Astro.SoftenedCircularSpeed(mu, r0, WorldSimulation.GravitySoftening);
        sim.InitializeShip(new Vector3D(0.0, 0.0, r0), new Vector3D(v, 0.0, 0.0));
        for (int i = 0; i < 600; i++)
        {
            sim.Advance(1.0 / 60.0);
        }

        SimulationSnapshot s = sim.CaptureSnapshot();
        Assert.True(double.IsFinite(s.Position.X) && double.IsFinite(s.Velocity.X) && double.IsFinite(s.Speed));
        Assert.True(s.Position.Length > 0.2 && s.Position.Length < 1.0);
    }

    [Fact]
    public void WorldSimulation_Newtonian_ThrustIsFOverM_AndFreeFallGForceIsZero()
    {
        var sim = new WorldSimulation(4242) { FlightMode = FlightMode.Newtonian, ApproachAssistEnabled = false };
        sim.InitializeShip(WorldSimulation.ShipSpawn, Vector3D.Zero);

        // Свободное падение (без тяги) не даёт перегрузки.
        sim.Advance(1.0 / 60.0);
        V2TestKit.Close(0.0, sim.CaptureSnapshot().GForce.Length, 1e-12, "свободное падение = 0 g");

        sim.Enqueue(new MoveCommand(1, 2, 1.0, 0.0, 0.0));
        sim.Advance(1.0 / 60.0);
        SimulationSnapshot after = sim.CaptureSnapshot();
        double expected = ShipPhysicsProfile.Default.Thrust / (ShipPhysicsProfile.Default.DryMass + sim.Fuel)
            / GForce.StandardGravity;
        V2TestKit.Relative(expected, after.GForce.Length, 1e-5, "GForce = (F/m)/g₀");
        Assert.True(expected > 0.02 && expected < 0.03, "Полная тяга ≈ 0.0248 g");
    }

    [Fact]
    public void WorldSimulation_Newtonian_ThrustDeltaV_MatchesTsiolkovsky()
    {
        var sim = new WorldSimulation(0x0FFE1CEUL) { FlightMode = FlightMode.Newtonian, ApproachAssistEnabled = false };
        sim.InitializeShip(WorldSimulation.ShipSpawn, Vector3D.Zero);
        sim.Enqueue(new MoveCommand(1, 1, 1.0, 0.0, 0.0));

        // Полный бак: mdot = F/v_e = 0.8333 массы/с → 60 с = 3600 тиков по 1/60.
        for (int i = 0; i < 3600; i++)
        {
            sim.Advance(1.0 / 60.0);
        }

        SimulationSnapshot snapshot = sim.CaptureSnapshot();
        V2TestKit.Close(0.0, snapshot.Fuel, 1e-9, "топливо выработано полностью");
        Vector3D nose = snapshot.Orientation.Rotate(ShipAxes.Forward);
        double achievedDeltaV = Vector3D.Dot(snapshot.Velocity, nose);
        double expected = ShipPhysicsProfile.Default.DeltaVBudget;
        V2TestKit.Relative(expected, achievedDeltaV, 1e-3, "Δv через WorldSimulation.Advance");

        // Гравитация звезды на 52 AU ортогональна носу и не влияет на продольную скорость.
        V2TestKit.Close(0.37429947750237047, expected, 1e-9);
    }
}
