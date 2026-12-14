using DarkSpace.Core.Data;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Physics;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты физических законов V2: игра проверяется не «по картинке», а по математическим инвариантам.
/// </summary>
/// <remarks>
/// Проверяются: второй закон Ньютона, уравнение vis-viva, скорость убегания, третий закон Кеплера,
/// сохранение удельной энергии и углового момента в центральном поле (velocity Verlet),
/// устойчивость круговой орбиты и ракетное уравнение Циолковского (численно и через WorldSimulation).
/// Масштаб V2: r0 = 0.4 и 1.0 AU вокруг G-звезды (T = 151.8 и 600 с).
/// </remarks>
public sealed class PhysicsLawsTests
{
    // ---------- Формулы (Astro) ----------

    [Fact]
    public void CircularSpeed_MatchesFormula()
    {
        double mu = 400.0;
        double r = 25.0;
        Assert.Equal(Math.Sqrt(mu / r), Astro.CircularSpeed(mu, r), precision: 9);
    }

    [Fact]
    public void EscapeSpeed_IsSqrt2TimesCircular()
    {
        double mu = 500.0;
        double r = 18.0;
        Assert.Equal(Math.Sqrt(2.0) * Astro.CircularSpeed(mu, r), Astro.EscapeSpeed(mu, r), precision: 9);
    }

    [Fact]
    public void VisViva_AtCircularRadius_EqualsCircularSpeed()
    {
        double mu = 300.0;
        double a = 20.0;
        Assert.Equal(Astro.CircularSpeed(mu, a), Astro.VisVivaSpeed(mu, a, a), precision: 9);
    }

    [Fact]
    public void VisViva_PeriapsisFasterThanApoapsis()
    {
        double mu = 300.0;
        const double a = 20.0;
        const double e = 0.3;
        double rPeri = a * (1.0 - e);
        double rApo = a * (1.0 + e);
        double vPeri = Astro.VisVivaSpeed(mu, rPeri, a);
        double vApo = Astro.VisVivaSpeed(mu, rApo, a);
        Assert.True(vPeri > vApo, "В перицентре тело движется быстрее, чем в апоцентре.");
    }

    [Fact]
    public void OrbitalPeriod_MatchesKeplerThirdLaw()
    {
        double mu = 250.0;
        double ratio = 0.0;
        for (double a = 5.0; a <= 60.0; a += 5.0)
        {
            double t = Astro.OrbitalPeriod(mu, a);
            double current = t * t / (a * a * a);
            if (ratio == 0.0)
            {
                ratio = current;
            }

            V2TestKit.Relative(ratio, current, 1e-12);
        }

        V2TestKit.Relative(4.0 * Math.PI * Math.PI / mu, ratio, 1e-12);
    }

    [Fact]
    public void RocketDeltaV_MatchesClosedForm()
    {
        double ve = 1000.0;
        double expected = ve * Math.Log(2.0);
        Assert.Equal(expected, Astro.RocketDeltaV(ve, 2.0, 1.0), precision: 6);
    }

    [Fact]
    public void MassFlowRate_MatchesFormula()
    {
        Assert.Equal(4.0, Astro.MassFlowRate(4000.0, 1000.0), precision: 9);
        Assert.Equal(0.45 / 0.54, Astro.MassFlowRate(0.45, 0.54), precision: 12);
    }

    [Fact]
    public void PointMassAcceleration_IsInverseSquare_AndPointsToMass()
    {
        Vector3D acceleration = Astro.PointMassAcceleration(ScaleModelV2.MuSun, new Vector3D(1.0, 0.0, 0.0));
        V2TestKit.Close(-ScaleModelV2.MuSun, acceleration.X, 1e-18);
        V2TestKit.Close(0.0, acceleration.Y, 1e-20);
        V2TestKit.Close(0.0, acceleration.Z, 1e-20);
        Vector3D far = Astro.PointMassAcceleration(ScaleModelV2.MuSun, new Vector3D(0.0, 2.0, 0.0));
        V2TestKit.Close(ScaleModelV2.MuSun / 4.0, far.Length, 1e-18);
        Assert.Equal(Vector3D.Zero, Astro.PointMassAcceleration(1.0, Vector3D.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => Astro.SoftenedGravityAcceleration(1.0, new Vector3D(1.0, 0.0, 0.0), -0.1));
    }

    [Fact]
    public void HillRadius_MatchesDefinition()
    {
        double mu = 1.0;
        double hill = Astro.HillRadius(1.0, 3.0034896e-6 * 1.0, 1.0);
        V2TestKit.Close(Math.Cbrt(3.0034896e-6 / (3.0 * (1.0 + 3.0034896e-6))), hill, 1e-15);
        Assert.Throws<ArgumentOutOfRangeException>(() => Astro.HillRadius(0.0, 1.0, 1.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Astro.HillRadius(1.0, -1.0, 1.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Astro.HillRadius(1.0, 1.0, 0.0));
        Assert.True(mu > 0.0);
    }

    [Fact]
    public void GravityAcceleration_FollowsInverseSquareOutsideSoftening()
    {
        double mu = 400.0;
        const double softening = 1.0;
        const double r = 100.0;
        Vector3D a = Astro.SoftenedGravityAcceleration(mu, new Vector3D(0.0, 0.0, r), softening);
        double expected = mu / (r * r);
        Assert.Equal(expected, a.Length, precision: 4);
    }

    // ---------- Динамика (численный интегратор) ----------

    [Fact]
    public void RocketEquation_NumericIntegration_MatchesClosedForm()
    {
        // Численно интегрируем разгон в вакууме и сравниваем достигнутую Δv с формулой Циолковского.
        ShipPhysicsProfile profile = ShipPhysicsProfile.Default;
        const double dt = 1e-3;

        double velocity = 0.0;
        double fuel = profile.FuelMass;
        while (fuel > 0.0)
        {
            velocity += profile.Acceleration(profile.Thrust, fuel) * dt;
            fuel = Math.Max(0.0, fuel - (profile.MassFlowRate(profile.Thrust) * dt));
        }

        double expected = Astro.RocketDeltaV(profile.ExhaustVelocity, profile.TotalMass, profile.DryMass);
        Assert.Equal(expected, velocity, expected * 1e-3);
        V2TestKit.Close(0.37429947750237047, expected, 1e-9);
    }

    [Fact]
    public void RemainingDeltaV_AtFullFuel_EqualsBudget()
    {
        ShipPhysicsProfile profile = ShipPhysicsProfile.Default;
        Assert.Equal(profile.DeltaVBudget, profile.RemainingDeltaV(profile.FuelMass), precision: 12);
    }

    [Fact]
    public void FreeFall_ConservesSpecificEnergyAndAngularMomentum_At04And1Au()
    {
        var sim = new WorldSimulation(0x0FFE1CEUL) { FlightMode = FlightMode.Newtonian };
        double mu = sim.SystemModel.Mu;

        foreach (double r0 in new[] { 0.4, 1.0 })
        {
            double v = Astro.SoftenedCircularSpeed(mu, r0, WorldSimulation.GravitySoftening);
            sim.InitializeShip(new Vector3D(0.0, 0.0, r0), new Vector3D(v, 0.0, 0.0));
            SimulationSnapshot start = sim.CaptureSnapshot();
            double e0 = Energy(start, mu);
            double h0 = Astro.SpecificAngularMomentum(start.Position, start.Velocity);
            double worstEnergy = 0.0;
            double worstMomentum = 0.0;

            const double dt = 1.0 / 240.0;
            for (int i = 0; i < 24000; i++) // 100 секунд
            {
                sim.Advance(dt);
                SimulationSnapshot s = sim.CaptureSnapshot();
                double e = Energy(s, mu);
                double h = Astro.SpecificAngularMomentum(s.Position, s.Velocity);
                worstEnergy = Math.Max(worstEnergy, Math.Abs((e - e0) / e0));
                worstMomentum = Math.Max(worstMomentum, Math.Abs((h - h0) / h0));
            }

            // Планеты дают малое возмущение (μ_p/μ★ ~ 1e-6); velocity Verlet сохраняет энергию на ~1e-5.
            Assert.True(worstEnergy < 0.01, $"r0={r0}: удельная энергия дрейфует на {worstEnergy:P2}, ожидалось < 1%.");
            Assert.True(worstMomentum < 1e-3, $"r0={r0}: угловой момент дрейфует на {worstMomentum:P2}, ожидалось < 0.1%.");
        }
    }

    [Fact]
    public void CircularOrbit_RadiusStaysStable()
    {
        var sim = new WorldSimulation(0x0FFE1CEUL) { FlightMode = FlightMode.Newtonian };
        double mu = sim.SystemModel.Mu;
        const double r0 = 0.4;
        double v = Astro.SoftenedCircularSpeed(mu, r0, WorldSimulation.GravitySoftening);
        sim.InitializeShip(new Vector3D(0.0, 0.0, r0), new Vector3D(v, 0.0, 0.0));

        double min = double.MaxValue;
        double max = 0.0;
        const double dt = 1.0 / 240.0;
        for (int i = 0; i < 24000; i++)
        {
            sim.Advance(dt);
            double r = sim.CaptureSnapshot().Position.Length;
            min = Math.Min(min, r);
            max = Math.Max(max, r);
        }

        Assert.True(max < r0 * 1.02 && min > r0 * 0.98,
            $"Радиус круговой орбиты должен держаться в пределах 2% (min={min:R}, max={max:R}, r0={r0}).");
    }

    [Fact]
    public void BoundOrbit_HasNegativeEnergy()
    {
        var sim = new WorldSimulation(0x0FFE1CEUL) { FlightMode = FlightMode.Newtonian };
        double mu = sim.SystemModel.Mu;
        const double r0 = 0.4;
        double v = 0.5 * Astro.SoftenedCircularSpeed(mu, r0, WorldSimulation.GravitySoftening);
        sim.InitializeShip(new Vector3D(0.0, 0.0, r0), new Vector3D(v, 0.0, 0.0));
        Assert.True(Energy(sim.CaptureSnapshot(), mu) < 0.0, "Связанная орбита должна иметь отрицательную удельную энергию.");
    }

    [Fact]
    public void EscapeOrbit_HasNonNegativeEnergy_AndEscapes()
    {
        var sim = new WorldSimulation(0x0FFE1CEUL) { FlightMode = FlightMode.Newtonian, ApproachAssistEnabled = false };
        double mu = sim.SystemModel.Mu;
        const double r0 = 0.4;
        double v = 2.0 * Astro.EscapeSpeed(mu, r0);
        sim.InitializeShip(new Vector3D(0.0, 0.0, r0), new Vector3D(v, 0.0, 0.0));
        Assert.True(Energy(sim.CaptureSnapshot(), mu) >= 0.0, "Орбита убегания должна иметь неотрицательную энергию.");

        const double dt = 1.0 / 240.0;
        for (int i = 0; i < 12000; i++) // 50 секунд
        {
            sim.Advance(dt);
        }

        double r = sim.CaptureSnapshot().Position.Length;
        Assert.True(r > r0 * 2.0, $"Тело с энергией ≥ 0 должно удаляться от звезды (r={r:R}).");
    }

    [Fact]
    public void WorldSimulation_EliteAligned_ThrustDeltaV_FollowsTsiolkovsky_NoBurnAtCap()
    {
        var sim = new WorldSimulation(0x0FFE1CEUL) { ApproachAssistEnabled = false };
        sim.InitializeShip(WorldSimulation.ShipSpawn, Vector3D.Zero);
        sim.Enqueue(new MoveCommand(1, 0, 1.0, 0.0, 0.0));

        for (int i = 0; i < 3600; i++) // 60 с полной тяги
        {
            sim.Advance(1.0 / 60.0);
        }

        SimulationSnapshot snapshot = sim.CaptureSnapshot();
        // Достигнут MaxSpeed (0.02) задолго до выгорания бака, дальше топливо не расходуется.
        V2TestKit.Close(ShipPhysicsProfile.Default.MaxSpeed, snapshot.Speed, 1e-12);
        double expectedFuel = 50.0 - (100.0 * (1.0 - Math.Exp(-ShipPhysicsProfile.Default.MaxSpeed / ShipPhysicsProfile.Default.ExhaustVelocity)));
        // Дискретная схема (dt=1/60) отличается от непрерывной формулы Циолковского на O(dt) ~ 2.5e-4 массы.
        V2TestKit.Close(expectedFuel, snapshot.Fuel, 1e-3);
        Assert.True(snapshot.Fuel > 35.0, "На упоре MaxSpeed топливо не должно выгорать полностью.");
        Assert.False(snapshot.Destroyed);
    }

    private static double Energy(SimulationSnapshot s, double mu)
        => Astro.SoftenedSpecificEnergy(mu, WorldSimulation.GravitySoftening, s.Position, s.Velocity);
}
