using System.Globalization;
using DarkSpace.Core.Network;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Systems.Physics;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Регрессии фиксированных input replay и канонического digest снимков.</summary>
public sealed class SimulationReplayTests
{
    private const ulong Seed = 0x51A7UL;
    private const double Dt = 1.0 / 60.0;
    private const int Ticks = 660;

    // Reviewed fixture v5 (realistic scale AU/κ, darkspace-snapshot-v5, 12 decimals, Landing field).
    // Scenario: accelerate 60% for 5 s, pitch+roll 1..3 s, brake 60% for 5 s, coast 1 s.
    // Old v4 golden (variant C, SU units): e8b1b987e593fae67129462f08bdd52e46760ae307a3605bd2e11ed46c7844a8
    // New v5 golden was reviewed after tracing the scenario: the ship starts 20 km from the station
    // in the host planet's local frame, leaves that frame near tick ~55 (entering converts relative
    // speed to inertial by adding the planet's ~0.0148 AU/s orbital velocity — no artificial kick,
    // physical frame continuity), the approach limiter holds speed near 0.015 AU/s, and 5 s of
    // braking at 60% throttle (Δv ≈ 0.014 AU/s) leaves Speed ≈ 0.001060 AU/s; Fuel = 45.0 because
    // 10 s × 0.6 throttle × (0.45/0.54) = 5.0 mass is burned. Never update this literal automatically.
    private const string EliteGolden = "413e1644d1e697bd0806968b04cbaa3daf16f7644daac5b4ede5d49c3a23471d";

    [Theory]
    [InlineData(FlightMode.EliteAligned)]
    [InlineData(FlightMode.Newtonian)]
    public void Run_SameInputsMatchWireRoundTripAndManualSimulation(FlightMode mode)
    {
        ReplayCommand[] commands = FlightScript();
        ReplayResult first = SimulationReplay.Run(Seed, Dt, Ticks, commands, mode);
        ReplayResult second = SimulationReplay.Run(Seed, Dt, Ticks, commands, mode);
        var manual = new WorldSimulation(Seed) { FlightMode = mode };
        for (int tick = 0; tick < Ticks; tick++)
        {
            foreach (ReplayCommand entry in commands.Where(entry => entry.Tick == tick))
            {
                manual.Enqueue(CommandCodec.Decode(CommandCodec.Encode(entry.Command)));
            }

            manual.Advance(Dt);
        }

        Assert.Equal(first.SnapshotHash, second.SnapshotHash);
        Assert.Equal(first.SnapshotHash, SnapshotDigest.Compute(manual.CaptureSnapshot()));
        Assert.Equal(MessageCodec.EncodePayload(first.Snapshot), MessageCodec.EncodePayload(second.Snapshot));
        Assert.Equal(Ticks, first.Snapshot.Tick);
        Assert.Equal(Ticks * Dt, first.Snapshot.SimTime, precision: 10);
        Assert.Equal(1.0, first.Snapshot.Orientation.Length, precision: 12);
    }

    [Fact]
    public void EliteFlight_MatchesReviewedGolden()
    {
        ReplayResult result = SimulationReplay.Run(Seed, Dt, Ticks, FlightScript());
        Assert.True(result.SnapshotHash == EliteGolden,
            $"Observed golden v5: {result.SnapshotHash}; speed={result.Snapshot.Speed:R}; fuel={result.Snapshot.Fuel:R}; " +
            $"pos={result.Snapshot.Position}; landing={result.Snapshot.Landing.Phase}; destroyed={result.Snapshot.Destroyed}");
        // Reviewed V2 scenario values (see comment at EliteGolden): остаточная скорость после 5 с торможения
        // от ~0.015 AU/с (лимитер у планеты + непрерывный выход из локального фрейма), топливо 45.0.
        V2TestKit.Close(0.0010601398425966898, result.Snapshot.Speed, 1e-9);
        Assert.InRange(result.Snapshot.Speed, 0.0, ShipPhysicsProfile.Default.MaxSpeed);
        // 5 s at 60% + 5 s braking at 60%: burn = 10 * 0.6 * (0.45 / 0.54) = 5.0 → Fuel 45.0.
        Assert.Equal(45.0, result.Snapshot.Fuel, precision: 9);
        Assert.False(result.Snapshot.Supercruise);
        Assert.Equal(LandingPhase.None, result.Snapshot.Landing.Phase);
        Assert.False(result.Snapshot.Destroyed);
        Assert.NotEqual(WorldSimulation.ShipSpawn, result.Snapshot.Position);
    }

    [Fact]
    public void Run_ChangedInputOrSeedChangesDigest()
    {
        ReplayCommand[] commands = FlightScript();
        ReplayResult baseline = SimulationReplay.Run(Seed, Dt, Ticks, commands);
        ReplayCommand[] changed = FlightScript();
        changed[1] = new ReplayCommand(60, new RotateCommand(1, 1, -0.4, 0.0, 0.25));

        Assert.NotEqual(baseline.SnapshotHash, SimulationReplay.Run(Seed, Dt, Ticks, changed).SnapshotHash);
        Assert.NotEqual(baseline.SnapshotHash, SimulationReplay.Run(Seed + 1, Dt, Ticks, commands).SnapshotHash);
        Assert.NotEqual(baseline.SnapshotHash,
            SimulationReplay.Run(Seed, Dt, Ticks, commands, FlightMode.Newtonian).SnapshotHash);
        Assert.NotEqual(baseline.SnapshotHash,
            SimulationReplay.Run(Seed, Dt, Ticks, commands,
                profile: ShipPhysicsProfile.Default with { TurnResponsiveness = 8.0 }).SnapshotHash);
    }

    [Fact]
    public void Run_SameTickPreservesEnqueueOrderNotSequenceOrder()
    {
        var accelerate = new ReplayCommand(0, new MoveCommand(1, 2, 1.0, 0.0));
        var brake = new ReplayCommand(0, new MoveCommand(1, 1, -1.0, 0.0));
        ReplayResult stopped = SimulationReplay.Run(Seed, Dt, 1, new[] { accelerate, brake });
        ReplayResult moving = SimulationReplay.Run(Seed, Dt, 1, new[] { brake, accelerate });

        Assert.Equal(0.0, stopped.Snapshot.Speed);
        Assert.True(moving.Snapshot.Speed > 0.0);
        Assert.NotEqual(stopped.SnapshotHash, moving.SnapshotHash);
    }

    [Fact]
    public void Run_AppliesCommandBeforeItsTickAndKeepsInputBetweenTicks()
    {
        var command = new ReplayCommand(1, new MoveCommand(1, 0, 1.0, 0.0));
        ReplayResult result = SimulationReplay.Run(Seed, Dt, 3, new[] { command });
        // Первый тик без тяги, затем два тика с тягой: F/m(t) чуть растёт по мере расхода топлива.
        double firstTick = ShipPhysicsProfile.Default.SpeedAcceleration * Dt;
        double expected = firstTick + (ShipPhysicsProfile.Default.Thrust / (100.0 - ShipPhysicsProfile.Default.MassFlowRate(ShipPhysicsProfile.Default.Thrust) * Dt)) * Dt;
        V2TestKit.Relative(expected, result.Snapshot.Speed, 1e-9);
        Assert.InRange(result.Snapshot.Speed, 2.0 * firstTick, 2.0 * firstTick * 1.001);
    }

    [Fact]
    public void Run_ZeroTicksReturnsInitialState()
    {
        ReplayResult result = SimulationReplay.Run(Seed, Dt, 0, Array.Empty<ReplayCommand>());
        Assert.Equal(0, result.Snapshot.Tick);
        Assert.Equal(SnapshotDigest.Compute(new WorldSimulation(Seed).CaptureSnapshot()), result.SnapshotHash);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-1.0)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void Run_RejectsInvalidDt(double dt)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => SimulationReplay.Run(Seed, dt, 1, Array.Empty<ReplayCommand>()));
    }

    [Fact]
    public void Run_RejectsNegativeDurationAndUnknownMode()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => SimulationReplay.Run(Seed, Dt, -1, Array.Empty<ReplayCommand>()));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => SimulationReplay.Run(Seed, Dt, 1, Array.Empty<ReplayCommand>(), (FlightMode)99));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(2)]
    public void Run_RejectsCommandOutsideDuration(int tick)
    {
        var entry = new ReplayCommand(tick, new MoveCommand(1, 0, 1.0, 0.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => SimulationReplay.Run(Seed, Dt, 2, new[] { entry }));
    }

    [Fact]
    public void Run_RejectsUnorderedScheduleAndNulls()
    {
        var command = new MoveCommand(1, 0, 1.0, 0.0);
        Assert.Throws<ArgumentException>(() => SimulationReplay.Run(Seed, Dt, 2,
            new[] { new ReplayCommand(1, command), new ReplayCommand(0, command) }));
        Assert.Throws<ArgumentNullException>(() => SimulationReplay.Run(Seed, Dt, 2, null!));
        Assert.Throws<ArgumentNullException>(() => SimulationReplay.Run(Seed, Dt, 2, new ReplayCommand[] { null! }));
        Assert.Throws<ArgumentNullException>(() => SimulationReplay.Run(Seed, Dt, 2,
            new[] { new ReplayCommand(0, null!) }));
    }

    [Fact]
    public void Digest_IsIndependentOfDictionaryInsertionOrderAndCulture()
    {
        SimulationSnapshot original = new WorldSimulation(Seed).CaptureSnapshot();
        SimulationSnapshot first = original with
        {
            Cargo = new Dictionary<int, int> { [2] = 7, [10] = 3 },
            TradeCargo = new Dictionary<int, int> { [1] = 4, [0] = 2 },
        };
        SimulationSnapshot second = original with
        {
            Cargo = new Dictionary<int, int> { [10] = 3, [2] = 7 },
            TradeCargo = new Dictionary<int, int> { [0] = 2, [1] = 4 },
        };
        CultureInfo previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ru-RU");
            string russian = SnapshotDigest.Compute(first);
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
            Assert.Equal(russian, SnapshotDigest.Compute(second));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void Digest_PreservesArrayOrderAndQuantizesDoubles()
    {
        SimulationSnapshot snapshot = new WorldSimulation(Seed).CaptureSnapshot();
        string baseline = SnapshotDigest.Compute(snapshot);

        // Младшие биты double расходятся между платформами (libm), поэтому digest их не различает.
        Assert.Equal(baseline, SnapshotDigest.Compute(snapshot with { Fuel = Math.BitIncrement(snapshot.Fuel) }));
        // А значимое изменение должно менять hash.
        Assert.NotEqual(baseline, SnapshotDigest.Compute(snapshot with { Fuel = snapshot.Fuel + 1.0 }));
        Assert.NotEqual(SnapshotDigest.Compute(snapshot with { ChatLog = new[] { "a", "b" } }),
            SnapshotDigest.Compute(snapshot with { ChatLog = new[] { "b", "a" } }));
        Assert.Matches("^[0-9a-f]{64}$", baseline);
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void Digest_RejectsNonFiniteState(double value)
    {
        SimulationSnapshot snapshot = new WorldSimulation(Seed).CaptureSnapshot();
        Assert.Throws<ArgumentException>(() => SnapshotDigest.Compute(snapshot with { SimTime = value }));
    }

    [Fact]
    public void Digest_RejectsNullSnapshot()
    {
        Assert.Throws<ArgumentNullException>(() => SnapshotDigest.Compute(null!));
    }

    private static ReplayCommand[] FlightScript() => new[]
    {
        new ReplayCommand(0, new MoveCommand(1, 0, 0.6, 0.0)),
        new ReplayCommand(60, new RotateCommand(1, 1, 0.4, 0.0, 0.25)),
        new ReplayCommand(180, new RotateCommand(1, 2, 0.0, 0.0, 0.0)),
        new ReplayCommand(300, new MoveCommand(1, 3, -0.6, 0.0)),
        new ReplayCommand(600, new MoveCommand(1, 4, 0.0, 0.0)),
    };
}
