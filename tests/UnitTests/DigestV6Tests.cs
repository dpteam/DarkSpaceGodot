using DarkSpace.Core.Data;
using DarkSpace.Core.Network;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Simulation.Missions;
using DarkSpace.Core.Simulation.Run;
using DarkSpace.Core.Systems.Physics;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты канонизации снимка v6: поля смены «Смена», контракты, уведомления, репутация, лимит трюма.</summary>
public sealed class DigestV6Tests
{
    private const ulong Seed = 0x51A7UL;

    [Fact]
    public void Digest_FormatVersionAndDecimalPlaces_AreV9WithDefaultFlightAndBuffetFields()
    {
        Assert.Equal("darkspace-snapshot-v9", SnapshotDigest.FormatVersion);
        Assert.Equal(12, SnapshotDigest.DecimalPlaces);
        SimulationSnapshot snapshot = new WorldSimulation(Seed).CaptureSnapshot();
        Assert.Equal(LandingPhase.None, snapshot.Landing.Phase);
        Assert.Equal(-1, snapshot.Landing.BodyIndex);
        Assert.Equal(RunStatus.Active, snapshot.Run.Status);
        Assert.Equal(0, snapshot.Run.RunIndex);
        Assert.Equal(900.0, snapshot.Run.TimeRemainingSeconds, precision: 12);
        Assert.Null(snapshot.Mission);
        Assert.Equal(3, snapshot.MissionOffers.Count);
        Assert.Single(snapshot.Notices);
        Assert.Equal(4, snapshot.Reputation.Count);
        Assert.Equal(WorldSimulation.TradeCargoCapacity, snapshot.TradeCargoCapacity);
        Assert.Equal(FlightSpeedMode.Impulse, snapshot.SpeedMode);
        Assert.Equal(CascadeDrivePhase.Idle, snapshot.CascadeDrive.Phase);
        Assert.False(snapshot.AutoNav.Active);
        Assert.Equal(AutoNavPhase.Idle, snapshot.AutoNav.Phase);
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
            Position = new Vector3D(snapshot.Position.X + 1e-9, snapshot.Position.Y, snapshot.Position.Z),
        }));
        Assert.NotEqual(baseline, SnapshotDigest.Compute(snapshot with
        {
            Position = new Vector3D(snapshot.Position.X + 1e-11, snapshot.Position.Y, snapshot.Position.Z),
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
    public void Digest_DependsOnAllM0RunFields()
    {
        SimulationSnapshot snapshot = new WorldSimulation(Seed).CaptureSnapshot();
        string baseline = SnapshotDigest.Compute(snapshot);
        MissionOffer offer = snapshot.MissionOffers[0];

        // RunSnapshot.
        Assert.NotEqual(baseline, SnapshotDigest.Compute(snapshot with
        {
            Run = snapshot.Run with { TimeRemainingSeconds = snapshot.Run.TimeRemainingSeconds - 1.0 },
        }));
        Assert.NotEqual(baseline, SnapshotDigest.Compute(snapshot with
        {
            Run = snapshot.Run with { Status = RunStatus.QuotaMet },
        }));
        Assert.NotEqual(baseline, SnapshotDigest.Compute(snapshot with
        {
            Run = snapshot.Run with { EarnedCredits = 500.0 },
        }));
        Assert.NotEqual(baseline, SnapshotDigest.Compute(snapshot with
        {
            Run = snapshot.Run with { RunIndex = 1 },
        }));

        // MissionOffer list (order preserved, changes noticed).
        Assert.NotEqual(baseline, SnapshotDigest.Compute(snapshot with
        {
            MissionOffers = new[] { offer with { RewardCredits = offer.RewardCredits + 1 } },
        }));
        SimulationSnapshot swapped = snapshot with
        {
            MissionOffers = new[]
            {
                snapshot.MissionOffers[1],
                snapshot.MissionOffers[0],
                snapshot.MissionOffers[2],
            },
        };
        Assert.NotEqual(baseline, SnapshotDigest.Compute(swapped));

        // MissionState.
        var mission = new MissionState(offer, MissionStatus.InTransit, 0.0, 150.0, 0.0);
        Assert.NotEqual(baseline, SnapshotDigest.Compute(snapshot with { Mission = mission }));
        Assert.NotEqual(
            SnapshotDigest.Compute(snapshot with { Mission = mission }),
            SnapshotDigest.Compute(snapshot with { Mission = mission with { Status = MissionStatus.ReadyToReport } }));
        Assert.NotEqual(
            SnapshotDigest.Compute(snapshot with { Mission = mission }),
            SnapshotDigest.Compute(snapshot with { Mission = mission with { ProgressSeconds = 1.5 } }));

        // Notices.
        var notice = new SimulationNotice(2, NoticeKind.Warning, "test", "Проверка.");
        Assert.NotEqual(baseline, SnapshotDigest.Compute(snapshot with { Notices = new[] { notice } }));
        Assert.NotEqual(
            SnapshotDigest.Compute(snapshot with { Notices = new[] { notice } }),
            SnapshotDigest.Compute(snapshot with { Notices = new[] { notice with { Id = 3 } } }));
        Assert.NotEqual(
            SnapshotDigest.Compute(snapshot with { Notices = new[] { notice } }),
            SnapshotDigest.Compute(snapshot with { Notices = new[] { notice with { Kind = NoticeKind.Danger } } }));

        // Reputation.
        var reputation = new Dictionary<FactionType, int>
        {
            [FactionType.EmpireOfDawn] = 1,
            [FactionType.VoidSyndicate] = 0,
            [FactionType.OrderOfKeepers] = 0,
            [FactionType.FreeClans] = 0,
        };
        Assert.NotEqual(baseline, SnapshotDigest.Compute(snapshot with { Reputation = reputation }));

        // TradeCargoCapacity.
        Assert.NotEqual(baseline, SnapshotDigest.Compute(snapshot with
        {
            TradeCargoCapacity = snapshot.TradeCargoCapacity - 1,
        }));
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
    public void SnapshotPayload_RoundTripsMissionNoticesOffersAndReputationThroughMessageCodec()
    {
        SimulationSnapshot snapshot = new WorldSimulation(Seed).CaptureSnapshot();
        SimulationSnapshot withGameplay = snapshot with
        {
            Mission = new MissionState(snapshot.MissionOffers[0], MissionStatus.ReadyToReport, 12.5, 162.5, 0.0),
            Notices = new[]
            {
                new SimulationNotice(1, NoticeKind.Info, "run-started", "Смена открыта."),
                new SimulationNotice(2, NoticeKind.Success, "mission-ready", "Готово к сдаче."),
            },
            Reputation = new Dictionary<FactionType, int>
            {
                [FactionType.EmpireOfDawn] = 8,
                [FactionType.VoidSyndicate] = -5,
                [FactionType.OrderOfKeepers] = 0,
                [FactionType.FreeClans] = 3,
            },
            Run = snapshot.Run with { EarnedCredits = 640.0, MissionsCompleted = 1, ReputationDelta = 8 },
        };
        string json = MessageCodec.EncodePayload(withGameplay);
        SimulationSnapshot? decoded = MessageCodec.DecodePayload<SimulationSnapshot>(json);
        Assert.NotNull(decoded);
        Assert.Equal(withGameplay.Mission, decoded!.Mission);
        Assert.Equal(withGameplay.Notices, decoded.Notices);
        Assert.Equal(withGameplay.MissionOffers, decoded.MissionOffers);
        Assert.Equal(withGameplay.Reputation.Count, decoded.Reputation.Count);
        foreach (KeyValuePair<FactionType, int> pair in withGameplay.Reputation)
        {
            Assert.Equal(pair.Value, decoded.Reputation[pair.Key]);
        }

        Assert.Equal(withGameplay.Run, decoded.Run);
        Assert.Equal(SnapshotDigest.Compute(withGameplay), SnapshotDigest.Compute(decoded));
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
