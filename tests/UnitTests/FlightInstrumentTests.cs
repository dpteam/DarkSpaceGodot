using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Control;
using DarkSpace.Core.Systems.Physics;
using DarkSpace.Core.Systems.Power;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты перенесённых приборных и управляющих моделей.</summary>
public sealed class FlightInstrumentTests
{
    // ---------- ControlCurves ----------

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.05)]
    [InlineData(-0.1)]
    public void ControlCurve_InsideDeadZone_ReturnsZero(double value)
    {
        Assert.Equal(0.0, ControlCurves.Apply(value, deadZone: 0.12));
    }

    [Fact]
    public void ControlCurve_PreservesSignAndReachesFullRange()
    {
        Assert.Equal(1.0, ControlCurves.Apply(1.0, deadZone: 0.12, exponent: 2.0), precision: 9);
        Assert.Equal(-1.0, ControlCurves.Apply(-1.0, deadZone: 0.12, exponent: 2.0), precision: 9);
        Assert.True(ControlCurves.Apply(0.5) > 0.0);
        Assert.True(ControlCurves.Apply(-0.5) < 0.0);
    }

    [Fact]
    public void ControlCurve_IsMonotonic()
    {
        double previous = 0.0;
        for (int i = 0; i <= 20; i++)
        {
            double shaped = ControlCurves.Apply(i / 20.0);
            Assert.True(shaped >= previous, "Кривая должна монотонно расти.");
            previous = shaped;
        }
    }

    [Fact]
    public void ControlCurve_RejectsInvalidParameters()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ControlCurves.Apply(0.5, deadZone: 1.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => ControlCurves.Apply(0.5, deadZone: -0.1));
        Assert.Throws<ArgumentOutOfRangeException>(() => ControlCurves.Apply(0.5, exponent: 0.0));
    }

    [Fact]
    public void ThrottleCurve_IsCubicAndClamped()
    {
        Assert.Equal(0.0, ControlCurves.Throttle(0.0));
        Assert.Equal(1.0, ControlCurves.Throttle(1.0), precision: 9);
        Assert.Equal(0.125, ControlCurves.Throttle(0.5), precision: 9);
        Assert.Equal(1.0, ControlCurves.Throttle(5.0), precision: 9);
        Assert.Equal(0.0, ControlCurves.Throttle(-5.0));
    }

    [Fact]
    public void Approach_IsFrameRateIndependent()
    {
        double slow = 0.0;
        for (int i = 0; i < 60; i++)
        {
            slow = ControlCurves.Approach(slow, 1.0, responsePerSecond: 6.0, deltaSeconds: 1.0 / 60.0);
        }

        double fast = 0.0;
        for (int i = 0; i < 120; i++)
        {
            fast = ControlCurves.Approach(fast, 1.0, responsePerSecond: 6.0, deltaSeconds: 1.0 / 120.0);
        }

        Assert.Equal(slow, fast, precision: 6);
    }

    // ---------- GForce ----------

    [Fact]
    public void GForce_ForwardAcceleration_IsAlongShipForward()
    {
        Vector3D nose = ShipAxes.Forward;
        Vector3D accel = nose * GForce.StandardGravity;
        Vector3D g = GForce.Local(Quaternion.Identity, Vector3D.Zero, accel, Vector3D.Zero);

        Assert.Equal(1.0, g.Z, precision: 6);
        Assert.Equal(0.0, g.X, precision: 9);
        Assert.Equal(0.0, g.Y, precision: 9);
    }

    [Fact]
    public void GForce_TurnAtSpeed_ProducesCentripetalLoad()
    {
        // Разворот на скорости без линейного ускорения: перегрузка обязана быть ненулевой.
        Vector3D velocity = ShipAxes.Forward * 100.0;
        Vector3D omega = ShipAxes.Right * 0.5;
        double magnitude = GForce.Magnitude(Quaternion.Identity, velocity, Vector3D.Zero, omega);

        Assert.True(magnitude > 1.0,
            $"Центробежная перегрузка должна быть заметной, получено {magnitude:0.00} g.");
    }

    [Fact]
    public void GForce_ZeroState_IsZero()
    {
        Assert.Equal(0.0, GForce.Magnitude(Quaternion.Identity, Vector3D.Zero, Vector3D.Zero, Vector3D.Zero));
    }

    // ---------- AttitudeReadout ----------

    [Fact]
    public void Attitude_LevelFlight_HasZeroPitchAndRoll()
    {
        AttitudeReadout attitude = AttitudeReadout.FromOrientation(
            Quaternion.Identity,
            down: ShipAxes.Up * -1.0,
            north: ShipAxes.Forward);

        Assert.Equal(0.0, attitude.PitchRadians, precision: 9);
        Assert.Equal(0.0, attitude.RollRadians, precision: 9);
    }

    [Fact]
    public void Attitude_NoseUp_ReportsPositivePitch()
    {
        // +pitch поднимает нос; «низ» остаётся мировым.
        Quaternion q = Quaternion.FromAxisAngle(ShipAxes.Right, -0.4);
        AttitudeReadout attitude = AttitudeReadout.FromOrientation(q, down: new Vector3D(0.0, 0.0, -1.0), north: new Vector3D(0.0, -1.0, 0.0));

        Assert.True(attitude.PitchRadians > 0.1,
            $"Нос вверх должен давать положительный тангаж, получено {attitude.PitchRadians:0.000}.");
    }

    [Fact]
    public void Attitude_Bearing_IsNormalizedToDegrees()
    {
        AttitudeReadout attitude = AttitudeReadout.FromOrientation(
            Quaternion.Identity,
            down: ShipAxes.Up * -1.0,
            north: ShipAxes.Forward);

        Assert.InRange(attitude.BearingDegrees, 0.0, 360.0);
    }

    // ---------- PowerBudget ----------

    [Fact]
    public void Power_RequestBeyondAvailable_IsRejected()
    {
        var budget = new PowerBudget();
        budget.Add(new EnergyContainer(EnergyType.Battery, capacity: 10.0));

        Assert.True(budget.Request(EnergyType.Battery, 4.0));
        Assert.False(budget.Request(EnergyType.Battery, 7.0), "Сумма заявок не должна превышать запас.");
        Assert.True(budget.Request(EnergyType.Battery, 6.0));
    }

    [Fact]
    public void Power_Commit_DrainsProportionally()
    {
        var small = new EnergyContainer(EnergyType.Battery, capacity: 10.0);
        var large = new EnergyContainer(EnergyType.Battery, capacity: 90.0);
        var budget = new PowerBudget();
        budget.Add(small);
        budget.Add(large);

        budget.Request(EnergyType.Battery, 10.0);
        budget.Commit(1.0 / 60.0);

        Assert.Equal(9.0, small.Level, precision: 9);
        Assert.Equal(81.0, large.Level, precision: 9);
        Assert.Equal(90.0, budget.Available(EnergyType.Battery), precision: 9);
    }

    [Fact]
    public void Power_InactiveContainer_IsExcluded()
    {
        var active = new EnergyContainer(EnergyType.Fuel, capacity: 50.0);
        var disabled = new EnergyContainer(EnergyType.Fuel, capacity: 50.0) { Active = false };
        var budget = new PowerBudget();
        budget.Add(active);
        budget.Add(disabled);

        Assert.Equal(50.0, budget.Available(EnergyType.Fuel), precision: 9);
        Assert.Equal(50.0, budget.Capacity(EnergyType.Fuel), precision: 9);
    }

    [Fact]
    public void Power_Recharge_RespectsCapacity()
    {
        var container = new EnergyContainer(EnergyType.Battery, capacity: 10.0, rechargePerSecond: 5.0);
        var budget = new PowerBudget();
        budget.Add(container);

        budget.Request(EnergyType.Battery, 10.0);
        budget.Commit(1.0); // списали всё, затем зарядили 5

        Assert.Equal(5.0, container.Level, precision: 9);
        budget.Commit(10.0);
        Assert.Equal(10.0, container.Level, precision: 9);
    }

    [Fact]
    public void Power_RejectsInvalidInput()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new EnergyContainer(EnergyType.Fuel, capacity: 0.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new EnergyContainer(EnergyType.Fuel, capacity: 1.0, rechargePerSecond: -1.0));
        Assert.Throws<ArgumentNullException>(() => new PowerBudget().Add(null!));

        var budget = new PowerBudget();
        budget.Add(new EnergyContainer(EnergyType.Fuel, capacity: 1.0));
        Assert.False(budget.Request(EnergyType.Fuel, 0.0));
        Assert.False(budget.Request(EnergyType.Fuel, double.NaN));
    }
}
