using DarkSpace.Core.Network;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Systems.Physics;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты канонизации снимка v5: поле Landing, 12 знаков после запятой, TakeOffCommand в кодеке.</summary>
public sealed class DigestV5Tests
{
    private const ulong Seed = 0x51A7UL;

    [Fact]
    public void Digest_FormatVersionAndDecimalPlaces_AreV5()
    {
        Assert.Equal("darkspace-snapshot-v5", SnapshotDigest.FormatVersion);
        Assert.Equal(12, SnapshotDigest.DecimalPlaces);
        SimulationSnapshot snapshot = new WorldSimulation(Seed).CaptureSnapshot();
        Assert.Equal(LandingPhase.None, snapshot.Landing.Phase);
        Assert.Equal(-1, snapshot.Landing.BodyIndex);
        Assert.Matches("^[0-9a-f]{64}$", SnapshotDigest.Compute(snapshot));
    }

    [Fact]
    public void Digest_Quantization_DistinguishesMillimeterPosition_ButIgnoresUlp()
    {
        SimulationSnapshot snapshot = new WorldSimulation(Seed).CaptureSnapshot();
        string baseline = SnapshotDigest.Compute(snapshot);

        // Ошибка libm в младших битах double (Fuel ~50, ulp ~7e-15) не меняет hash при 12 знаках.
        Assert.Equal(baseline, SnapshotDigest.Compute(snapshot with { Fuel = Math.BitIncrement(snapshot.Fuel) }));

        // 1e-12 AU ≈ 0.15 м: 6 старых знаков (150 км) скрывали даже смещение на 1e-9 AU (0.15 км).
        Assert.NotEqual(baseline, SnapshotDigest.Compute(snapshot with
        {
            Position = new DarkSpace.Core.Data.Vector3D(snapshot.Position.X + 1e-9, snapshot.Position.Y, snapshot.Position.Z),
        }));
        Assert.NotEqual(baseline, SnapshotDigest.Compute(snapshot with
        {
            Position = new DarkSpace.Core.Data.Vector3D(snapshot.Position.X + 1e-11, snapshot.Position.Y, snapshot.Position.Z),
        }));
    }

    [Fact]
    public void Digest_DependsOnLandingField()
    {
        SimulationSnapshot snapshot = new WorldSimulation(Seed).CaptureSnapshot();
        string baseline = SnapshotDigest.Compute(snapshot);

        LandingSnapshot landed = new(
            LandingPhase.Landed,
            0,
            1.0,
            0.0,
            0.0,
            12.5,
            -45.25,
            90.0,
            LandingSiteKind.OpenGround,
            12345UL,
            1.0);
        Assert.NotEqual(baseline, SnapshotDigest.Compute(snapshot with { Landing = landed }));
        Assert.NotEqual(
            SnapshotDigest.Compute(snapshot with { Landing = landed }),
            SnapshotDigest.Compute(snapshot with { Landing = landed with { AltitudeKm = 0.5 } }));
        Assert.NotEqual(
            SnapshotDigest.Compute(snapshot with { Landing = landed }),
            SnapshotDigest.Compute(snapshot with { Landing = landed with { Phase = LandingPhase.Takeoff } }));
        Assert.NotEqual(
            SnapshotDigest.Compute(snapshot with { Landing = landed }),
            SnapshotDigest.Compute(snapshot with { Landing = landed with { SiteSeed = 12346UL } }));
    }

    [Fact]
    public void Digest_RejectsNonFiniteLandingValues()
    {
        SimulationSnapshot snapshot = new WorldSimulation(Seed).CaptureSnapshot();
        LandingSnapshot broken = LandingSnapshot.None with { AltitudeKm = double.NaN };
        Assert.Throws<ArgumentException>(() => SnapshotDigest.Compute(snapshot with { Landing = broken }));
    }

    [Fact]
    public void TakeOffCommand_RoundTripsThroughCodec_AndHasTakeOffType()
    {
        var command = new TakeOffCommand(7, 42);
        Assert.Equal(CommandType.TakeOff, command.Type);
        string json = CommandCodec.Encode(command);
        Assert.Contains("\"type\":\"TakeOff\"", json);
        Assert.Equal(command, CommandCodec.Decode(json));
    }

    [Fact]
    public void SnapshotPayload_RoundTripsLandingThroughMessageCodec()
    {
        SimulationSnapshot snapshot = new WorldSimulation(Seed).CaptureSnapshot();
        var landing = new LandingSnapshot(
            LandingPhase.Descent,
            0,
            0.25,
            100.0,
            0.4,
            10.0,
            20.0,
            30.0,
            LandingSiteKind.Pad,
            99UL,
            1.0);
        SimulationSnapshot withLanding = snapshot with { Landing = landing };
        string json = MessageCodec.EncodePayload(withLanding);
        SimulationSnapshot? decoded = MessageCodec.DecodePayload<SimulationSnapshot>(json);
        Assert.NotNull(decoded);
        Assert.Equal(landing, decoded!.Landing);
        Assert.Equal(SnapshotDigest.Compute(withLanding), SnapshotDigest.Compute(decoded));
    }

    [Fact]
    public void Snapshot_VelocityAndSpeed_AreInActiveFrame_AndDockedZero()
    {
        var sim = new WorldSimulation(Seed);
        SimulationSnapshot initial = sim.CaptureSnapshot();
        Assert.False(initial.Supercruise);
        Assert.Equal(0.0, initial.Speed, 12);
        // В локальном фрейме планеты-хозяина скорость относительная (0), позиция — мировая.
        Assert.True(initial.Position.Length > 0.1);
    }
}
