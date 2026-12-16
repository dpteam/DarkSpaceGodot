using DarkSpace.Core.Network;
using DarkSpace.Core.Simulation;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты канонизации снимка v7: поля систем полёта SpeedMode, CascadeDrive, AutoNav.</summary>
public sealed class DigestV7Tests
{
    private const ulong Seed = 0x51A7UL;

    [Fact]
    public void Digest_FormatVersion_IsV9_AndFlightFieldsAffectHash()
    {
        Assert.Equal("darkspace-snapshot-v9", SnapshotDigest.FormatVersion);
        Assert.Equal(12, SnapshotDigest.DecimalPlaces);
        SimulationSnapshot snapshot = new WorldSimulation(Seed).CaptureSnapshot();
        string baseline = SnapshotDigest.Compute(snapshot);

        // SpeedMode.
        Assert.NotEqual(baseline, SnapshotDigest.Compute(snapshot with { SpeedMode = FlightSpeedMode.Supercruise }));
        Assert.NotEqual(baseline, SnapshotDigest.Compute(snapshot with { SpeedMode = FlightSpeedMode.Cascade }));

        // CascadeDrive: каждая фаза/поле входит в hash.
        CascadeDriveSnapshot charging = CascadeDriveSnapshot.None with
        {
            Phase = CascadeDrivePhase.Charging,
            ChargeProgress = 0.5,
            TargetKind = NavigationTargetKind.Body,
            TargetBodyIndex = 2,
            FuelCost = 1.25,
            Reason = "charging",
        };
        Assert.NotEqual(baseline, SnapshotDigest.Compute(snapshot with { CascadeDrive = charging }));
        Assert.NotEqual(
            SnapshotDigest.Compute(snapshot with { CascadeDrive = charging }),
            SnapshotDigest.Compute(snapshot with { CascadeDrive = charging with { ChargeProgress = 0.75 } }));
        Assert.NotEqual(
            SnapshotDigest.Compute(snapshot with { CascadeDrive = charging }),
            SnapshotDigest.Compute(snapshot with { CascadeDrive = charging with { Phase = CascadeDrivePhase.Stage2, Stage = 2 } }));
        Assert.NotEqual(
            SnapshotDigest.Compute(snapshot with { CascadeDrive = charging }),
            SnapshotDigest.Compute(snapshot with { CascadeDrive = charging with { FuelCost = 1.5 } }));
        Assert.NotEqual(
            SnapshotDigest.Compute(snapshot with { CascadeDrive = charging }),
            SnapshotDigest.Compute(snapshot with { CascadeDrive = charging with { Reason = "other" } }));
        Assert.NotEqual(
            SnapshotDigest.Compute(snapshot with { CascadeDrive = charging }),
            SnapshotDigest.Compute(snapshot with
            {
                CascadeDrive = charging with { Phase = CascadeDrivePhase.Cooldown, CooldownRemainingSeconds = 7.5 },
            }));

        // AutoNav: все поля входят в hash.
        AutoNavSnapshot active = AutoNavSnapshot.None with
        {
            Active = true,
            Phase = AutoNavPhase.Cruise,
            TargetKind = NavigationTargetKind.Station,
            TargetBodyIndex = -1,
            DistanceAu = 2.5,
            Progress = 0.4,
            EtaSeconds = 12.0,
            FuelRequired = 1.75,
            FuelSufficient = true,
            Reason = "engaged",
        };
        Assert.NotEqual(baseline, SnapshotDigest.Compute(snapshot with { AutoNav = active }));
        Assert.NotEqual(
            SnapshotDigest.Compute(snapshot with { AutoNav = active }),
            SnapshotDigest.Compute(snapshot with { AutoNav = active with { Active = false } }));
        Assert.NotEqual(
            SnapshotDigest.Compute(snapshot with { AutoNav = active }),
            SnapshotDigest.Compute(snapshot with { AutoNav = active with { Phase = AutoNavPhase.Brake } }));
        Assert.NotEqual(
            SnapshotDigest.Compute(snapshot with { AutoNav = active }),
            SnapshotDigest.Compute(snapshot with { AutoNav = active with { TargetKind = NavigationTargetKind.Body, TargetBodyIndex = 3 } }));
        Assert.NotEqual(
            SnapshotDigest.Compute(snapshot with { AutoNav = active }),
            SnapshotDigest.Compute(snapshot with { AutoNav = active with { DistanceAu = 2.4 } }));
        Assert.NotEqual(
            SnapshotDigest.Compute(snapshot with { AutoNav = active }),
            SnapshotDigest.Compute(snapshot with { AutoNav = active with { Progress = 0.5 } }));
        Assert.NotEqual(
            SnapshotDigest.Compute(snapshot with { AutoNav = active }),
            SnapshotDigest.Compute(snapshot with { AutoNav = active with { EtaSeconds = 11.0 } }));
        Assert.NotEqual(
            SnapshotDigest.Compute(snapshot with { AutoNav = active }),
            SnapshotDigest.Compute(snapshot with { AutoNav = active with { FuelRequired = 2.0 } }));
        Assert.NotEqual(
            SnapshotDigest.Compute(snapshot with { AutoNav = active }),
            SnapshotDigest.Compute(snapshot with { AutoNav = active with { FuelSufficient = false } }));
        Assert.NotEqual(
            SnapshotDigest.Compute(snapshot with { AutoNav = active }),
            SnapshotDigest.Compute(snapshot with { AutoNav = active with { Reason = "arrived" } }));
    }

    [Fact]
    public void SnapshotPayload_RoundTripsV7FlightFieldsThroughMessageCodec()
    {
        SimulationSnapshot snapshot = new WorldSimulation(Seed).CaptureSnapshot();
        SimulationSnapshot withFlight = snapshot with
        {
            SpeedMode = FlightSpeedMode.Cascade,
            CascadeDrive = new CascadeDriveSnapshot(
                CascadeDrivePhase.Stage2,
                0.0,
                2,
                0.35,
                0.0,
                WorldSimulation.CascadeCooldownSeconds,
                NavigationTargetKind.Body,
                1,
                1.25,
                "jump"),
            AutoNav = new AutoNavSnapshot(
                true,
                AutoNavPhase.Cruise,
                NavigationTargetKind.Body,
                1,
                3.25,
                0.25,
                8.5,
                2.5,
                true,
                "engaged"),
        };
        string json = MessageCodec.EncodePayload(withFlight);
        SimulationSnapshot? decoded = MessageCodec.DecodePayload<SimulationSnapshot>(json);
        Assert.NotNull(decoded);
        Assert.Equal(withFlight.SpeedMode, decoded!.SpeedMode);
        Assert.Equal(withFlight.CascadeDrive, decoded.CascadeDrive);
        Assert.Equal(withFlight.AutoNav, decoded.AutoNav);
        Assert.Equal(SnapshotDigest.Compute(withFlight), SnapshotDigest.Compute(decoded));
    }

    [Fact]
    public void Digest_DependsOnCooldownRemainingAndStageProgress()
    {
        SimulationSnapshot snapshot = new WorldSimulation(Seed).CaptureSnapshot();
        CascadeDriveSnapshot stage = CascadeDriveSnapshot.None with
        {
            Phase = CascadeDrivePhase.Stage3,
            Stage = 3,
            StageProgress = 0.1,
        };
        string first = SnapshotDigest.Compute(snapshot with { CascadeDrive = stage });
        Assert.NotEqual(
            first,
            SnapshotDigest.Compute(snapshot with { CascadeDrive = stage with { StageProgress = 0.9 } }));
        Assert.NotEqual(
            first,
            SnapshotDigest.Compute(snapshot with { CascadeDrive = stage with { Stage = 2 } }));
        CascadeDriveSnapshot cooldown = CascadeDriveSnapshot.None with
        {
            Phase = CascadeDrivePhase.Cooldown,
            CooldownRemainingSeconds = 10.0,
        };
        Assert.NotEqual(
            SnapshotDigest.Compute(snapshot with { CascadeDrive = cooldown }),
            SnapshotDigest.Compute(snapshot with
            {
                CascadeDrive = cooldown with { CooldownRemainingSeconds = 5.0 },
            }));
    }
}
