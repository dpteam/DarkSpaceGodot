using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Inventory;
using DarkSpace.Core.Rover;
using DarkSpace.Core.Systems.Planets;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты движения ровера, рельефа, склонов, гравитации и детерминизма.</summary>
public sealed class RoverMovementTests
{
    [Fact]
    public void CreateState_Defaults_BaseCargo8Slots60Kg_Battery100()
    {
        RoverState state = RoverSystem.CreateState();

        Assert.Equal(8, state.CargoSlots);
        Assert.Equal(60.0, state.Cargo.MaxWeightKg);
        Assert.Equal(100.0, state.BatteryCapacity);
        Assert.Equal(100.0, state.BatteryCharge);
        Assert.Equal(100.0, state.BatteryPercent);
        Assert.Equal(100.0, state.HullPercent);
        Assert.Equal(RoverUpgrade.None, state.Upgrades);
        Assert.Equal(RoverCondition.Normal, state.Condition);
        Assert.True(state.Cargo.IsEmpty);
        Assert.Equal(0.0, state.X);
        Assert.Equal(0.0, state.Z);
        Assert.Equal(0.0, state.SpeedKmH);
        Assert.False(state.HeadlightsOn);
        Assert.Equal(0.0, state.ToolEnergyMax);
    }

    [Fact]
    public void IdleStep_RestsAtZero_IdleBatteryDrainOnly()
    {
        RoverContext context = RoverTestKit.CreateContext(PlanetType.Rocky);
        RoverState state = RoverSystem.CreateState();

        RoverStepResult result = RoverTestKit.StepMany(state, RoverInput.Idle, context, 120);

        Assert.True(result.Valid);
        Assert.Equal(0.0, state.X);
        Assert.Equal(0.0, state.Z);
        Assert.Equal(0.0, state.Y);
        Assert.Equal(0.0, state.SpeedKmH);
        Assert.Equal(0.0, state.HeadingDeg);
        Assert.Equal(0.0, state.PitchDeg);
        Assert.Equal(0.0, state.RollDeg);
        Assert.Equal(RoverCondition.Normal, state.Condition);
        RoverTestKit.Close(100.0 - (0.02 * 2.0), state.BatteryCharge, 1e-6);
        Assert.True(result.BatteryUsed > 0.0);
        Assert.Equal(0.0, result.BatteryRegen);
    }

    [Fact]
    public void Throttle_Accelerates_ThenBrakeStopsAndHoldsZero()
    {
        RoverContext context = RoverTestKit.CreateContext(PlanetType.Oceanic);
        RoverState state = RoverSystem.CreateState();
        double startBattery = state.BatteryCharge;

        RoverStepResult drive = RoverTestKit.StepMany(
            state,
            new RoverInput(1.0, 0.0, 0.0, false, false),
            context,
            60);
        double speedAfterOneSecond = state.SpeedKmH;
        double batteryAfterDrive = state.BatteryCharge;

        Assert.True(drive.Valid);
        Assert.True(speedAfterOneSecond > 8.0, $"Скорость после разгона: {speedAfterOneSecond}");
        Assert.True(speedAfterOneSecond <= 36.0);
        Assert.True(state.Z < 0.0, "Курс 0° — север, значит Z должен уменьшаться.");
        RoverTestKit.Close(0.0, state.X, 1e-9);
        Assert.True(batteryAfterDrive < startBattery);
        Assert.True(batteryAfterDrive < startBattery - 0.3, "Тяга должна расходовать батарею заметно сильнее простоя.");
        Assert.True(drive.DistanceKm > 0.0);
        Assert.True(drive.BatteryUsed > 0.0);

        RoverTestKit.StepMany(
            state,
            new RoverInput(0.0, 0.0, 1.0, false, false),
            context,
            120);
        Assert.Equal(0.0, state.SpeedKmH);
        double stoppedX = state.X;
        double stoppedZ = state.Z;

        RoverStepResult rest = RoverTestKit.StepMany(state, RoverInput.Idle, context, 30);
        Assert.Equal(0.0, state.SpeedKmH);
        Assert.Equal(stoppedX, state.X);
        Assert.Equal(stoppedZ, state.Z);
        Assert.Equal(0.0, rest.DistanceKm);
    }

    [Fact]
    public void GravityAndSurface_AffectAcceleration_TiresImproveClimb()
    {
        RoverContext rocky = RoverTestKit.CreateContext(PlanetType.Rocky);
        RoverContext oceanic = RoverTestKit.CreateContext(PlanetType.Oceanic);
        RoverState rockyState = RoverSystem.CreateState();
        RoverState oceanState = RoverSystem.CreateState();
        var throttle = new RoverInput(1.0, 0.0, 0.0, false, false);

        RoverTestKit.StepMany(rockyState, throttle, rocky, 30);
        RoverTestKit.StepMany(oceanState, throttle, oceanic, 30);

        Assert.True(oceanState.SpeedKmH > rockyState.SpeedKmH + 1.0,
            $"Земная гравитация должна давать больший разгон: rocky={rockyState.SpeedKmH}, oceanic={oceanState.SpeedKmH}");

        RoverState rockyTires = RoverSystem.CreateState();
        Assert.True(RoverSystem.ApplyUpgrade(rockyTires, RoverUpgrade.Tires).Success);
        RoverTestKit.StepMany(rockyTires, throttle, rocky, 30);
        Assert.True(rockyTires.SpeedKmH > rockyState.SpeedKmH,
            "Шины должны повышать сцепление и разгон на слабой гравитации.");

        double baseClimb = RoverSystem.GetMaxClimbableSlopeDeg(PlanetType.Rocky, RoverUpgrade.None);
        double tireClimb = RoverSystem.GetMaxClimbableSlopeDeg(PlanetType.Rocky, RoverUpgrade.Tires);
        Assert.True(tireClimb > baseClimb + 3.0);
        Assert.True(RoverSystem.GetMaxClimbableSlopeDeg(PlanetType.Ice) < baseClimb,
            "На льду предел уклона должен быть ниже, чем на камне.");
    }

    [Fact]
    public void Terrain_Sample_MatchesPlanetTerrain_AndFlatPad()
    {
        RoverContext context = RoverTestKit.CreateContext(PlanetType.Desert);
        RoverTerrainSample origin = RoverTerrain.Sample(context.Planet, context.Site, 0.0, 0.0, 0.0);

        RoverTestKit.Close(0.0, origin.HeightKm, 1e-12);
        RoverTestKit.Close(0.0, origin.SlopeDeg, 1e-9);
        RoverTestKit.Close(0.0, origin.PitchDeg, 1e-9);
        RoverTestKit.Close(0.0, origin.RollDeg, 1e-9);

        double x = 0.25;
        double z = -0.15;
        double expectedHeight = RoverTerrain.HeightKm(context.Planet, context.Site, x, z);
        RoverTerrainSample sample = RoverTerrain.Sample(context.Planet, context.Site, x, z, 45.0);
        RoverTestKit.Close(expectedHeight, sample.HeightKm, 1e-12);
        Assert.True(double.IsFinite(sample.SlopeDeg) && sample.SlopeDeg >= 0.0);
        Assert.True(sample.RadiusKm > 1000.0);

        RoverState state = RoverSystem.CreateState();
        state.X = x;
        state.Z = z;
        state.HeadingDeg = 45.0;
        RoverStepResult result = RoverSystem.Step(state, RoverInput.Idle, RoverTestKit.Tick, context);
        Assert.True(result.Valid);
        RoverTestKit.Close(expectedHeight, state.Y, 1e-12);
        RoverTestKit.Close(state.Y, result.TerrainHeightKm, 1e-12);
    }

    [Fact]
    public void SlopeSpeedLimit_ReducesWithSlope_TiresHelp()
    {
        double flat = RoverSystem.GetSlopeSpeedLimitKmH(0.0);
        double slope = RoverSystem.GetSlopeSpeedLimitKmH(20.0);
        double steep = RoverSystem.GetSlopeSpeedLimitKmH(80.0);
        double slopeTires = RoverSystem.GetSlopeSpeedLimitKmH(20.0, RoverUpgrade.Tires);

        Assert.Equal(36.0, flat);
        Assert.True(slope < flat);
        Assert.True(steep < slope);
        Assert.True(steep >= 36.0 * 0.35 - 1e-9);
        Assert.True(slopeTires > slope);
    }

    [Fact]
    public void Steering_MovesInArc_AndReversesTurn()
    {
        RoverContext context = RoverTestKit.CreateContext(PlanetType.Oceanic);
        RoverState forward = RoverSystem.CreateState();
        RoverStepResult result = RoverTestKit.StepMany(
            forward,
            new RoverInput(1.0, 0.5, 0.0, false, false),
            context,
            90);

        Assert.True(result.Valid);
        Assert.True(forward.HeadingDeg > 5.0 && forward.HeadingDeg < 180.0, $"Курс: {forward.HeadingDeg}");
        Assert.True(Math.Sqrt((forward.X * forward.X) + (forward.Z * forward.Z)) > 0.001);

        RoverState reverse = RoverSystem.CreateState();
        RoverTestKit.StepMany(reverse, new RoverInput(-0.5, 0.5, 0.0, false, false), context, 90);
        Assert.True(reverse.HeadingDeg > 180.0, $"При заднем ходе руль должен разворачивать в другую сторону: {reverse.HeadingDeg}");
        Assert.True(reverse.SpeedKmH < 0.0);
    }

    [Fact]
    public void Rollover_OnSteepSlope_DamagesAndBlocks_RecoverRestores()
    {
        RoverContext context = RoverTestKit.CreateContext(PlanetType.Oceanic);
        RoverConfig config = RoverConfig.Default with
        {
            RolloverSlopeDeg = 0.0,
            RolloverMinSpeedKmH = 0.1,
        };
        RoverState state = RoverSystem.CreateState(config);
        double hullBefore = state.HullPercent;

        RoverStepResult result = RoverTestKit.StepMany(
            state,
            new RoverInput(1.0, 0.0, 0.0, false, false),
            context,
            600,
            0.05,
            config);

        Assert.Equal(RoverCondition.RolledOver, state.Condition);
        Assert.Equal(0.0, state.SpeedKmH);
        Assert.True(state.HullPercent < hullBefore);
        Assert.True(result.Condition == RoverCondition.RolledOver);
        Assert.Equal(RoverCondition.RolledOver, state.Condition);

        double x = state.X;
        double z = state.Z;
        RoverTestKit.StepMany(state, new RoverInput(1.0, 0.0, 0.0, false, false), context, 60, 0.05, config);
        Assert.Equal(x, state.X);
        Assert.Equal(z, state.Z);
        Assert.Equal(RoverCondition.RolledOver, state.Condition);

        RoverResult recovered = RoverSystem.Recover(state, config);
        Assert.True(recovered.Success);
        Assert.Equal(RoverCondition.Normal, state.Condition);
        Assert.Equal(0.0, state.SpeedKmH);
    }

    [Fact]
    public void Boundary_ClampsAtSiteRadius_AndReturnToShip()
    {
        RoverConfig config = RoverConfig.Default with
        {
            SiteRadiusKm = 0.05,
            ShipReturnRadiusKm = 0.01,
        };
        RoverContext context = RoverTestKit.CreateContext(PlanetType.Rocky);
        RoverState state = RoverSystem.CreateState(config);

        RoverStepResult result = RoverTestKit.StepMany(
            state,
            new RoverInput(1.0, 0.0, 0.0, false, false),
            context,
            1000,
            RoverTestKit.Tick,
            config);

        Assert.True(state.DistanceFromShipKm <= config.SiteRadiusKm + 1e-9);
        Assert.True(result.BoundaryReached);
        Assert.Equal(0.0, state.SpeedKmH);
        Assert.False(RoverSystem.IsAtShip(state, config));

        RoverResult returned = RoverSystem.ReturnToShip(state, config);
        Assert.True(returned.Success);
        Assert.Equal(0.0, state.X);
        Assert.Equal(0.0, state.Z);
        Assert.Equal(0.0, state.HeadingDeg);
        Assert.True(RoverSystem.IsAtShip(state, config));
    }

    [Fact]
    public void AllPlanetTypes_StepSucceeds_LandableOnly_GasGiantRejected()
    {
        foreach (PlanetType type in Enum.GetValues<PlanetType>())
        {
            RoverContext context = RoverTestKit.CreateContext(type);
            RoverState state = RoverSystem.CreateState();
            RoverStepResult result = RoverSystem.Step(
                state,
                new RoverInput(0.5, 0.1, 0.0, true, false),
                RoverTestKit.Tick,
                context);

            if (type == PlanetType.GasGiant)
            {
                Assert.False(result.Valid);
                Assert.Equal(RoverErrorCode.NotLandable, result.Drill.Code);
                Assert.Equal(0.0, state.X);
                Assert.Equal(0.0, state.Z);
                Assert.Equal(100.0, state.BatteryCharge);
                Assert.Null(RoverSystem.RollDrillResource(type, RoverTestKit.SiteSeed, 0.0, 0.0, ToolTier.MkII));
                continue;
            }

            Assert.True(result.Valid, $"Тип {type} должен быть проходим.");
            Assert.True(double.IsFinite(state.X));
            Assert.True(double.IsFinite(state.Z));
            Assert.True(double.IsFinite(state.Y));
            Assert.True(double.IsFinite(state.BatteryCharge));
            Assert.True(double.IsFinite(state.PitchDeg));
            Assert.True(double.IsFinite(state.RollDeg));
            Assert.True(result.SlopeDeg >= 0.0);
            Assert.NotEqual(RoverCondition.Wrecked, state.Condition);
            Assert.NotNull(RoverSystem.RollDrillResource(type, RoverTestKit.SiteSeed, 0.0, 0.0, ToolTier.MkII));
        }

        Assert.True(EnvironmentTable.IsLandable(PlanetType.Rocky));
        Assert.False(EnvironmentTable.IsLandable(PlanetType.GasGiant));
    }

    [Fact]
    public void Determinism_TwoRunsSameSeedAndInputs_AreIdentical()
    {
        RoverConfig config = RoverConfig.Default;
        RoverContext context = RoverTestKit.CreateContext(PlanetType.Desert, planetSeed: 777UL, siteSeed: 0xABCDEFUL);
        RoverState first = RoverSystem.CreateState(config);
        RoverState second = RoverSystem.CreateState(config);
        foreach (RoverState state in new[] { first, second })
        {
            Assert.True(RoverSystem.ApplyUpgrade(state, RoverUpgrade.Tires, config).Success);
            Assert.True(RoverSystem.ApplyUpgrade(state, RoverUpgrade.Headlights, config).Success);
            Assert.True(RoverSystem.ApplyUpgrade(state, RoverUpgrade.Drill, config).Success);
            Assert.True(RoverSystem.ApplyUpgrade(state, RoverUpgrade.CargoRack, config).Success);
            Assert.True(RoverSystem.AddCargo(state, ItemDefs.StoneId, 5).Success);
        }

        double usedFirst = 0.0;
        double usedSecond = 0.0;
        for (int tick = 0; tick < 600; tick++)
        {
            RoverInput input = ScriptedInput(tick);
            RoverStepResult a = RoverSystem.Step(first, input, RoverTestKit.Tick, context, config);
            RoverStepResult b = RoverSystem.Step(second, input, RoverTestKit.Tick, context, config);
            usedFirst += a.BatteryUsed;
            usedSecond += b.BatteryUsed;
            Assert.Equal(a.Valid, b.Valid);
            Assert.Equal(a.BatteryCharge, b.BatteryCharge);
        }

        Assert.Equal(first.X, second.X);
        Assert.Equal(first.Z, second.Z);
        Assert.Equal(first.Y, second.Y);
        Assert.Equal(first.HeadingDeg, second.HeadingDeg);
        Assert.Equal(first.SpeedKmH, second.SpeedKmH);
        Assert.Equal(first.PitchDeg, second.PitchDeg);
        Assert.Equal(first.RollDeg, second.RollDeg);
        Assert.Equal(first.BatteryCharge, second.BatteryCharge);
        Assert.Equal(first.HullPercent, second.HullPercent);
        Assert.Equal(first.ToolEnergy, second.ToolEnergy);
        Assert.Equal(first.DrillDurabilityPercent, second.DrillDurabilityPercent);
        Assert.Equal(first.DrillCycleCount, second.DrillCycleCount);
        Assert.Equal(first.Condition, second.Condition);
        Assert.Equal(usedFirst, usedSecond);
        Assert.Equal(
            RoverSystem.ToJson(first, config),
            RoverSystem.ToJson(second, config));
    }

    [Fact]
    public void Stuck_SustainedWheelSlip_SetsCondition_RecoverClears()
    {
        RoverConfig config = RoverConfig.Default with { BaseGrip = 0.01 };
        RoverContext context = RoverTestKit.CreateContext(PlanetType.Rocky);
        RoverState state = RoverSystem.CreateState(config);
        var throttle = new RoverInput(1.0, 0.0, 0.0, false, false);

        RoverStepResult result = RoverTestKit.StepMany(state, throttle, context, 180, RoverTestKit.Tick, config);

        Assert.Equal(RoverCondition.Stuck, state.Condition);
        Assert.True(result.Stuck);
        Assert.Equal(0.0, state.SpeedKmH);
        Assert.Equal(0.0, state.X);
        Assert.False(string.IsNullOrWhiteSpace(result.Message));
        Assert.True(state.StuckTimerSeconds >= config.StuckSeconds);

        RoverResult recover = RoverSystem.Recover(state, config);
        Assert.True(recover.Success);
        Assert.Equal(RoverCondition.Normal, state.Condition);
        Assert.Equal(0.0, state.StuckTimerSeconds);
    }

    [Fact]
    public void InvalidDt_Throws_NonFiniteInputSanitized()
    {
        RoverContext context = RoverTestKit.CreateContext(PlanetType.Rocky);
        RoverState state = RoverSystem.CreateState();

        Assert.Throws<ArgumentOutOfRangeException>(() => RoverSystem.Step(state, RoverInput.Idle, 0.0, context));
        Assert.Throws<ArgumentOutOfRangeException>(() => RoverSystem.Step(state, RoverInput.Idle, -0.1, context));
        Assert.Throws<ArgumentOutOfRangeException>(() => RoverSystem.Step(state, RoverInput.Idle, double.NaN, context));
        Assert.Throws<ArgumentOutOfRangeException>(() => RoverSystem.Step(state, RoverInput.Idle, 10.0, context));
        Assert.Throws<ArgumentNullException>(() => RoverSystem.Step(null!, RoverInput.Idle, RoverTestKit.Tick, context));
        Assert.Throws<ArgumentNullException>(() => RoverSystem.Step(state, RoverInput.Idle, RoverTestKit.Tick, null!));

        RoverStepResult result = RoverSystem.Step(
            state,
            new RoverInput(double.NaN, double.PositiveInfinity, double.NegativeInfinity, false, false),
            RoverTestKit.Tick,
            context);
        Assert.True(result.Valid);
        Assert.Equal(0.0, state.X);
        Assert.Equal(0.0, state.Z);
        Assert.Equal(0.0, state.SpeedKmH);
        Assert.True(double.IsFinite(state.BatteryCharge));
    }

    [Fact]
    public void Terrain_GasGiant_Throws()
    {
        RoverContext context = RoverTestKit.CreateContext(PlanetType.GasGiant);

        Assert.Throws<ArgumentOutOfRangeException>(() => RoverTerrain.HeightKm(context.Planet, context.Site, 0.0, 0.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => RoverTerrain.Sample(context.Planet, context.Site, 0.0, 0.0, 0.0));
    }

    private static RoverInput ScriptedInput(int tick)
    {
        int phase = tick % 240;
        double throttle = phase < 120 ? 0.8 : phase < 180 ? -0.4 : 0.0;
        double steer = Math.Sin(tick * 0.05) * 0.6;
        double brake = phase >= 195 && phase < 215 ? 1.0 : 0.0;
        bool lights = (tick / 30) % 2 == 0;
        bool drill = phase >= 220 && phase < 240;
        return new RoverInput(throttle, steer, brake, lights, drill);
    }
}
