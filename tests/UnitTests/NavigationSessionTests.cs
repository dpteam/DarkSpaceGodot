using System;
using System.Linq;
using DarkSpace.Core.Attractors;
using DarkSpace.Core.Data;
using DarkSpace.Core.Navigation;
using DarkSpace.Core.UniverseMap;
using Xunit;
using UniverseMapModel = DarkSpace.Core.UniverseMap.UniverseMap;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты навигационного сеанса, телеметрии, подсказок, сохранения и детерминизма.</summary>
public sealed class NavigationSessionTests
{
    private const ulong Seed = 0x51A7UL;

    private static (UniverseMapModel Map, UniverseNode Host, UniverseNode Neighbor) Fixture()
    {
        var map = new UniverseMapModel(Seed);
        UniverseNode galaxy = map.GetGalaxy(0)!;
        UniverseNode host = map.GetChildren(galaxy)[0];
        UniverseNode bubble = map.GetChildren(host)[0];
        UniverseNode neighbor = map.GetChildren(bubble)[0];
        return (map, host, neighbor);
    }

    private static NavigationIntent LocalPlanetIntent(int galaxy = 0, int system = 0, int body = 2)
    {
        var map = new UniverseMapModel(Seed);
        var order = new MapTravelOrder
        {
            Target = NavigationTarget.FromPlanet(galaxy, system, body, "Планета"),
            Capability = TravelCapabilityCatalog.Starter,
            GalaxyIndex = galaxy,
            SystemIndex = system,
            GameTime = 100.0,
        };
        TravelPlan plan = TravelPlanner.Plan(map, order);
        return NavigationIntent.FromOrder(order, plan);
    }

    private static NavigationIntent RemoteIntent(string source = "map")
    {
        var (map, host, neighbor) = Fixture();
        var order = new MapTravelOrder
        {
            Target = NavigationTarget.FromMapNode(neighbor),
            Capability = TravelCapabilityCatalog.Starter,
            ShipNodeId = host.Id,
            GalaxyIndex = 0,
            SystemIndex = host.SystemIndex,
            GameTime = 10.0,
            Source = source,
        };
        return NavigationIntent.FromOrder(order, TravelPlanner.Plan(map, order));
    }

    private static NavigationIntent CreativeIntent()
    {
        var map = new UniverseMapModel(Seed);
        var order = new MapTravelOrder
        {
            Target = NavigationTarget.FromMapNode(map.GetGalaxy(24)!),
            Capability = TravelCapabilityCatalog.Starter,
            GalaxyIndex = 0,
            SystemIndex = 0,
            Creative = true,
            GameTime = 5.0,
        };
        return NavigationIntent.FromOrder(order, TravelPlanner.Plan(map, order));
    }

    [Fact]
    public void Intent_FromOrder_BuildsDeterministicFields()
    {
        NavigationIntent a = RemoteIntent("visited");
        NavigationIntent b = RemoteIntent("visited");
        Assert.Equal(a.IntentId, b.IntentId);
        Assert.Equal("visited", a.Source);
        Assert.Equal("visited", b.Source);
        Assert.True(a.AutoPilot);
        Assert.False(a.Creative);
        Assert.Equal(10.0, a.IssuedAtGameTime);
        Assert.Contains("nav:", a.IntentId, StringComparison.Ordinal);
        Assert.Contains(a.Plan.AnchorKey, a.IntentId, StringComparison.Ordinal);
        Assert.Throws<ArgumentNullException>(() => NavigationIntent.FromOrder(null!, a.Plan));
        Assert.Throws<ArgumentNullException>(() => NavigationIntent.FromOrder(new MapTravelOrder
        {
            Target = NavigationTarget.None,
            Capability = TravelCapabilityCatalog.Starter,
        }, null!));
    }

    [Fact]
    public void Session_DeniedPlan_StartsDenied()
    {
        var map = new UniverseMapModel(Seed);
        var order = new MapTravelOrder { Target = NavigationTarget.None, Capability = TravelCapabilityCatalog.Starter };
        TravelPlan plan = TravelPlanner.Plan(map, order);
        var session = new NavigationSession(NavigationIntent.FromOrder(order, plan));
        Assert.Equal(NavigationSessionState.Denied, session.State);
        Assert.Equal(-1, session.CurrentStepIndex);
        Assert.Null(session.CurrentStep);
        Assert.False(session.Telemetry.Active);
        Assert.Equal(NavigationSessionState.Denied, session.Telemetry.State);
        Assert.False(session.AdvanceStep());
        Assert.Equal(NavigationSessionState.Denied, session.State);
    }

    [Fact]
    public void Session_LocalPlanet_StepsAdvanceAndComplete()
    {
        var session = new NavigationSession(LocalPlanetIntent());
        Assert.Equal(NavigationSessionState.Active, session.State);
        Assert.Equal(0, session.CurrentStepIndex);
        Assert.NotNull(session.CurrentStep);
        Assert.Equal(TravelStepKind.Supercruise, session.CurrentStep!.Kind);
        Assert.False(session.AdvanceStep());
        Assert.Equal(1, session.CurrentStepIndex);
        Assert.False(session.AdvanceStep());
        Assert.Equal(2, session.CurrentStepIndex);
        Assert.True(session.AdvanceStep());
        Assert.Equal(NavigationSessionState.Completed, session.State);
        Assert.False(session.Telemetry.Active);
        Assert.Equal(1.0, session.Telemetry.Progress01, 9);
        Assert.True(session.AdvanceStep());
    }

    [Fact]
    public void Session_CancelAndCompleteAndDeny_UpdateState()
    {
        var a = new NavigationSession(LocalPlanetIntent());
        a.Complete();
        Assert.Equal(NavigationSessionState.Completed, a.State);
        Assert.Equal(2, a.CurrentStepIndex);

        var b = new NavigationSession(LocalPlanetIntent());
        b.Cancel();
        Assert.Equal(NavigationSessionState.Cancelled, b.State);
        Assert.False(b.Telemetry.Active);

        var c = new NavigationSession(LocalPlanetIntent());
        c.Deny();
        Assert.Equal(NavigationSessionState.Denied, c.State);
        Assert.Equal(NavigationSessionState.Denied, c.Telemetry.State);
    }

    [Fact]
    public void Session_LocalAlignedReading_ShowsSupercruiseAndAutopilotHints()
    {
        var session = new NavigationSession(LocalPlanetIntent());
        NavigationTelemetry t = session.Update(new NavigationReading
        {
            GalaxyIndex = 0,
            SystemIndex = 0,
            Fuel = 100.0,
            Forward = new Vector3D(1, 0, 0),
            TargetDirection = new Vector3D(1, 0, 0),
            DistanceAu = 2.0,
        });
        Assert.True(t.Active);
        Assert.Equal(0.0, t.AngleDegrees, 6);
        Assert.False(t.NeedsTurn);
        Assert.True(t.CanSupercruise);
        Assert.True(t.CanAutoPilot);
        Assert.False(t.CanJump);
        Assert.Equal(NavigationMarkerKind.Body, t.MarkerKind);
        Assert.Contains("X", t.Hint, StringComparison.Ordinal);
        Assert.Contains("N", t.Hint, StringComparison.Ordinal);
        Assert.Equal("Планета", t.TargetName);
        Assert.Equal(3, t.StepCount);
    }

    [Fact]
    public void Session_NeedsTurnBeyondThreshold()
    {
        var session = new NavigationSession(LocalPlanetIntent());
        NavigationTelemetry t = session.Update(new NavigationReading
        {
            GalaxyIndex = 0,
            SystemIndex = 0,
            Forward = new Vector3D(1, 0, 0),
            TargetDirection = new Vector3D(0, 1, 0),
        });
        Assert.True(t.NeedsTurn);
        Assert.InRange(t.AngleDegrees, 89.0, 91.0);
        Assert.Contains("РАЗВЕРНИСЬ", t.Hint, StringComparison.Ordinal);

        NavigationTelemetry small = session.Update(new NavigationReading
        {
            GalaxyIndex = 0,
            SystemIndex = 0,
            Forward = new Vector3D(1, 0, 0),
            TargetDirection = new Vector3D(1, 0.05, 0),
        });
        Assert.False(small.NeedsTurn);
        Assert.True(small.AngleDegrees < NavigationSession.TurnThresholdDegrees);
    }

    [Fact]
    public void Session_SupercruiseAndAutoNavReadings_ChangeHints()
    {
        var session = new NavigationSession(LocalPlanetIntent());
        NavigationTelemetry super = session.Update(new NavigationReading
        {
            GalaxyIndex = 0,
            SystemIndex = 0,
            Supercruise = true,
            Forward = new Vector3D(1, 0, 0),
            TargetDirection = new Vector3D(1, 0, 0),
        });
        Assert.Contains("ЖМИ N", super.Hint, StringComparison.Ordinal);
        Assert.Contains("F", super.Hint, StringComparison.Ordinal);

        NavigationTelemetry auto = session.Update(new NavigationReading
        {
            GalaxyIndex = 0,
            SystemIndex = 0,
            Supercruise = true,
            AutoNavActive = true,
            Forward = new Vector3D(1, 0, 0),
            TargetDirection = new Vector3D(1, 0, 0),
        });
        Assert.True(auto.AutoPilotActive);
        Assert.True(auto.AutoPilotRequested);
        Assert.Contains("АВТОПИЛОТ ВЕДЁТ", auto.Hint, StringComparison.Ordinal);
        Assert.Contains("N", auto.Hint, StringComparison.Ordinal);
    }

    [Fact]
    public void Session_StationTarget_ShowsDockHintAndMarker()
    {
        var map = new UniverseMapModel(Seed);
        var order = new MapTravelOrder
        {
            Target = NavigationTarget.FromStation(0, 0, "Станция"),
            Capability = TravelCapabilityCatalog.Starter,
            GalaxyIndex = 0,
            SystemIndex = 0,
        };
        var session = new NavigationSession(NavigationIntent.FromOrder(order, TravelPlanner.Plan(map, order)));
        NavigationTelemetry start = session.Update(new NavigationReading
        {
            GalaxyIndex = 0,
            SystemIndex = 0,
            Forward = new Vector3D(1, 0, 0),
            TargetDirection = new Vector3D(1, 0, 0),
        });
        Assert.Equal(NavigationMarkerKind.Station, start.MarkerKind);
        Assert.Equal(TravelStepKind.Supercruise, session.CurrentStep!.Kind);
        session.AdvanceStep();
        session.AdvanceStep();
        Assert.Equal(TravelStepKind.Dock, session.CurrentStep!.Kind);
        NavigationTelemetry dock = session.Update(new NavigationReading
        {
            GalaxyIndex = 0,
            SystemIndex = 0,
            Supercruise = true,
            Forward = new Vector3D(1, 0, 0),
            TargetDirection = new Vector3D(1, 0, 0),
        });
        Assert.Contains("G", dock.Hint, StringComparison.Ordinal);
    }

    [Fact]
    public void Session_DockedStation_DisablesSupercruiseAndAutopilot()
    {
        var session = new NavigationSession(LocalPlanetIntent());
        NavigationTelemetry t = session.Update(new NavigationReading
        {
            GalaxyIndex = 0,
            SystemIndex = 0,
            DockedStation = true,
            Forward = new Vector3D(1, 0, 0),
            TargetDirection = new Vector3D(1, 0, 0),
        });
        Assert.False(t.CanSupercruise);
        Assert.False(t.CanAutoPilot);
    }

    [Fact]
    public void Session_RemoteTarget_ShowsJumpHint()
    {
        NavigationIntent intent = RemoteIntent();
        Assert.True(intent.Plan.IsFeasible, intent.Plan.Message);
        var session = new NavigationSession(intent);
        NavigationTelemetry t = session.Update(new NavigationReading
        {
            GalaxyIndex = 0,
            SystemIndex = 0,
            Forward = new Vector3D(1, 0, 0),
            TargetDirection = new Vector3D(1, 0, 0),
        });
        Assert.False(t.CanSupercruise);
        Assert.False(t.CanAutoPilot);
        Assert.True(t.CanJump);
        Assert.Equal(NavigationMarkerKind.System, t.MarkerKind);
        Assert.Contains("J", t.Hint, StringComparison.Ordinal);
        Assert.Contains("ПРЫЖОК", t.Hint, StringComparison.Ordinal);
        Assert.True(t.DistanceLy > 0.0);
        Assert.True(t.EtaSeconds > 0.0);
        Assert.True(t.Risk > 0.0);

        NavigationTelemetry turn = session.Update(new NavigationReading
        {
            GalaxyIndex = 0,
            SystemIndex = 0,
            Forward = new Vector3D(1, 0, 0),
            TargetDirection = new Vector3D(0, 1, 0),
        });
        Assert.True(turn.NeedsTurn);
        Assert.Contains("РАЗВЕРНИСЬ", turn.Hint, StringComparison.Ordinal);
    }

    [Fact]
    public void Session_CreativeRemote_HasContractAndCanJump()
    {
        var session = new NavigationSession(CreativeIntent());
        Assert.True(session.State == NavigationSessionState.Active || session.State == NavigationSessionState.Completed);
        NavigationTelemetry t = session.Update(new NavigationReading { GalaxyIndex = 0, SystemIndex = 0 });
        Assert.True(t.IsCreative);
        Assert.True(t.IsInstant);
        Assert.Contains("sandbox.teleport", t.SandboxContract, StringComparison.Ordinal);
        Assert.Contains("КРЕАТИВ", t.Hint, StringComparison.Ordinal);
        Assert.Equal(NavigationMarkerKind.System, t.MarkerKind);
        Assert.Equal(0.0, t.DistanceLy, 9);
        Assert.Equal(0.0, t.EtaSeconds, 9);
    }

    [Fact]
    public void Session_CreativeLocal_HasSandboxHintAndAutoPilot()
    {
        var map = new UniverseMapModel(Seed);
        var order = new MapTravelOrder
        {
            Target = NavigationTarget.FromPlanet(0, 0, 2, "Планета"),
            Capability = TravelCapabilityCatalog.Starter,
            GalaxyIndex = 0,
            SystemIndex = 0,
            Creative = true,
        };
        var session = new NavigationSession(NavigationIntent.FromOrder(order, TravelPlanner.Plan(map, order)));
        NavigationTelemetry t = session.Update(new NavigationReading
        {
            GalaxyIndex = 0,
            SystemIndex = 0,
            Forward = new Vector3D(1, 0, 0),
            TargetDirection = new Vector3D(1, 0, 0),
        });
        Assert.True(t.CanAutoPilot);
        Assert.Contains("КРЕАТИВ", t.Hint, StringComparison.Ordinal);
        Assert.Contains("N", t.Hint, StringComparison.Ordinal);
        Assert.False(t.CanJump);
    }

    [Fact]
    public void Session_DestroyedShip_DisablesActionsAndShowsHint()
    {
        var session = new NavigationSession(RemoteIntent());
        NavigationTelemetry t = session.Update(new NavigationReading
        {
            GalaxyIndex = 0,
            SystemIndex = 0,
            Destroyed = true,
        });
        Assert.False(t.CanJump);
        Assert.False(t.CanSupercruise);
        Assert.False(t.CanAutoPilot);
        Assert.Contains("УНИЧТОЖЕН", t.Hint, StringComparison.Ordinal);
    }

    [Fact]
    public void Session_MarkerKinds_CoverTargetTypes()
    {
        Assert.Equal(NavigationMarkerKind.Station, new NavigationSession(LocalStationIntent()).Telemetry.MarkerKind);
        var attractorLayer = new AttractorLayer(Seed);
        var attractorTarget = NavigationTarget.FromAttractor(attractorLayer.FindBySigned(-2)!);
        var attOrder = new MapTravelOrder { Target = attractorTarget, Capability = TravelCapabilityCatalog.Starter, Creative = true };
        var map = new UniverseMapModel(Seed);
        Assert.Equal(NavigationMarkerKind.Attractor, new NavigationSession(NavigationIntent.FromOrder(attOrder, TravelPlanner.Plan(map, attOrder))).Telemetry.MarkerKind);
        var coordsOrder = new MapTravelOrder
        {
            Target = NavigationTarget.FromCoordinates("Точка", 5, 0, 0),
            Capability = TravelCapabilityCatalog.Starter,
        };
        Assert.Equal(NavigationMarkerKind.Coordinates, new NavigationSession(NavigationIntent.FromOrder(coordsOrder, TravelPlanner.Plan(map, coordsOrder))).Telemetry.MarkerKind);
    }

    private static NavigationIntent LocalStationIntent()
    {
        var map = new UniverseMapModel(Seed);
        var order = new MapTravelOrder
        {
            Target = NavigationTarget.FromStation(0, 0, "Станция"),
            Capability = TravelCapabilityCatalog.Starter,
            GalaxyIndex = 0,
            SystemIndex = 0,
        };
        return NavigationIntent.FromOrder(order, TravelPlanner.Plan(map, order));
    }

    [Fact]
    public void Session_RemainingTotals_DecreaseAfterAdvance()
    {
        var session = new NavigationSession(LocalPlanetIntent());
        NavigationTelemetry first = session.Update(new NavigationReading { GalaxyIndex = 0, SystemIndex = 0 });
        session.AdvanceStep();
        NavigationTelemetry second = session.Update(new NavigationReading { GalaxyIndex = 0, SystemIndex = 0 });
        Assert.True(second.CurrentStepIndex == first.CurrentStepIndex + 1);
        Assert.Equal(1.0 / 3.0, second.Progress01 - first.Progress01, 9);
        Assert.Equal(NavigationSessionState.Active, second.State);
        Assert.Equal(3, second.StepCount);
    }

    [Fact]
    public void Session_AutoNavProgress_AdvancesBySimTime()
    {
        var map = new UniverseMapModel(Seed);
        var (_, _, neighbor) = Fixture();
        var (m, host, _) = Fixture();
        var order = new MapTravelOrder
        {
            Target = NavigationTarget.FromMapNode(neighbor),
            Capability = TravelCapabilityCatalog.LightCheat,
            ShipNodeId = host.Id,
            GalaxyIndex = 0,
            SystemIndex = 0,
            GameTime = 50.0,
        };
        var session = new NavigationSession(NavigationIntent.FromOrder(order, TravelPlanner.Plan(m, order)));
        double eta = session.Plan.EtaSeconds;
        NavigationTelemetry t = session.Update(new NavigationReading
        {
            GalaxyIndex = 0,
            SystemIndex = 0,
            SimTime = 50.0 + (eta * 0.5),
            AutoNavActive = true,
        });
        Assert.True(t.Progress01 > 0.4);
        Assert.True(t.Progress01 < 0.8);
        Assert.True(t.DistanceLy < session.Plan.DistanceLy || session.Plan.DistanceLy == 0.0);
    }

    [Fact]
    public void Session_NullArguments_Throw()
    {
        Assert.Throws<ArgumentNullException>(() => new NavigationSession(null!));
        var session = new NavigationSession(LocalPlanetIntent());
        Assert.Throws<ArgumentNullException>(() => session.Update(null!));
    }

    [Fact]
    public void SaveState_RoundTrip_PreservesSessionAndCultureIndependentJson()
    {
        var original = new NavigationSession(RemoteIntent("visited"));
        original.AdvanceStep();
        NavigationSaveState save = original.ToSaveState();
        string json = save.ToJson();
        Assert.Contains("\"schemaVersion\":1", json, StringComparison.Ordinal);
        Assert.Contains("\"currentStepIndex\":1", json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"$type\"", json, StringComparison.Ordinal);

        System.Globalization.CultureInfo previous = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("ru-RU");
            NavigationSaveState parsed = NavigationSaveState.FromJson(json);
            NavigationSession restored = NavigationSession.Restore(parsed);
            Assert.Equal(original.State, restored.State);
            Assert.Equal(original.CurrentStepIndex, restored.CurrentStepIndex);
            Assert.Equal(original.Intent.IntentId, restored.Intent.IntentId);
            Assert.Equal(original.Intent.Source, restored.Intent.Source);
            Assert.Equal(original.Plan.Steps.Count, restored.Plan.Steps.Count);
            Assert.Equal(original.Plan.FuelCost, restored.Plan.FuelCost, 9);
            Assert.Equal(original.Plan.AnchorKey, restored.Plan.AnchorKey);
            Assert.Equal(original.Intent.Target.Kind, restored.Intent.Target.Kind);
            Assert.Equal(original.Intent.Target.Name, restored.Intent.Target.Name);
            Assert.Equal(original.Intent.Target.NodeId, restored.Intent.Target.NodeId);
            Assert.Equal(save.ToJson(), parsed.ToJson());
            Assert.True(NavigationSession.TryRestore(json, out NavigationSession? session, out string error));
            Assert.Empty(error);
            Assert.NotNull(session);
            Assert.Equal(1, session!.CurrentStepIndex);
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void SaveState_CreativeRoundTrip_KeepsSandboxContractAndInstant()
    {
        var original = new NavigationSession(CreativeIntent());
        string json = original.ToSaveState().ToJson();
        Assert.Contains("sandbox.teleport", json, StringComparison.Ordinal);
        Assert.True(NavigationSession.TryRestore(json, out NavigationSession? restored, out _));
        Assert.NotNull(restored);
        Assert.Equal(original.State, restored!.State);
        Assert.True(restored.Plan.IsCreative);
        Assert.True(restored.Plan.IsInstant);
        Assert.StartsWith("/tp ", restored.Plan.SandboxCommand, StringComparison.Ordinal);
        Assert.Equal(NavigationMarkerKind.System, restored.Telemetry.MarkerKind);
    }

    [Fact]
    public void SaveState_BrokenJson_RejectedSafely()
    {
        Assert.Throws<ArgumentNullException>(() => NavigationSaveState.FromJson(null!));
        Assert.Throws<System.IO.InvalidDataException>(() => NavigationSaveState.FromJson(""));
        Assert.Throws<System.IO.InvalidDataException>(() => NavigationSaveState.FromJson("   "));
        Assert.Throws<System.IO.InvalidDataException>(() => NavigationSaveState.FromJson("{not json"));
        Assert.Throws<System.IO.InvalidDataException>(() => NavigationSaveState.FromJson("null"));
        Assert.Throws<System.IO.InvalidDataException>(() => NavigationSaveState.FromJson("{\"schemaVersion\":99}"));
        Assert.False(NavigationSaveState.TryFromJson("", out NavigationSaveState? state, out string error));
        Assert.Null(state);
        Assert.NotEmpty(error);
        Assert.False(NavigationSession.TryRestore("{broken", out NavigationSession? session, out string restoreError));
        Assert.Null(session);
        Assert.NotEmpty(restoreError);
    }

    [Fact]
    public void SaveState_Normalize_ClampsFieldsStepsAndState()
    {
        var raw = new NavigationSaveState
        {
            SchemaVersion = 99,
            State = (NavigationSessionState)777,
            CurrentStepIndex = 99,
            IssuedAtGameTime = double.NaN,
            Target = new NavigationSaveTarget { Kind = (NavigationTargetKind)999, Id = "x" },
            Plan = new NavigationSavePlan
            {
                IsFeasible = true,
                DenialReason = (NavigationDenialReason)999,
                RequiredTech = (JumpTech)999,
                DistanceLy = -5.0,
                FuelCost = double.NaN,
                EtaSeconds = -1.0,
                Risk = 5.0,
                JumpCount = -3,
            },
            Steps = new List<NavigationSaveStep>
            {
                null!,
                new NavigationSaveStep { Kind = (TravelStepKind)999 },
                new NavigationSaveStep { Kind = TravelStepKind.Jump, DistanceLy = -1.0, Risk = -2.0, Jumps = -5 },
            },
        };
        NavigationSaveState normalized = raw.Normalize(out NavigationSaveReport report);
        Assert.Equal(NavigationSaveState.CurrentSchemaVersion, normalized.SchemaVersion);
        Assert.True(report.SchemaClamped);
        Assert.Equal(NavigationDenialReason.InvalidTarget, normalized.Plan.DenialReason);
        Assert.Equal(JumpTech.Standard, normalized.Plan.RequiredTech);
        Assert.Equal(0.0, normalized.Plan.DistanceLy, 9);
        Assert.Equal(0.0, normalized.Plan.FuelCost, 9);
        Assert.Equal(1.0, normalized.Plan.Risk, 9);
        Assert.Equal(0, normalized.Plan.JumpCount);
        Assert.Single(normalized.Steps);
        Assert.Equal(0.0, normalized.Steps[0].DistanceLy, 9);
        Assert.Equal(0.0, normalized.Steps[0].Risk, 9);
        Assert.Equal(0, normalized.Steps[0].Jumps);
        Assert.Equal(0, normalized.CurrentStepIndex);
        Assert.True(report.DroppedSteps >= 2);
        Assert.Equal(NavigationSessionState.Denied, normalized.State);
        Assert.NotNull(normalized.Clamped());
    }

    [Fact]
    public void SaveState_ActiveWithInfeasiblePlan_NormalizedToDenied()
    {
        var raw = new NavigationSaveState
        {
            State = NavigationSessionState.Active,
            Target = new NavigationSaveTarget { Kind = NavigationTargetKind.System, Id = "u", Name = "Система" },
            Plan = new NavigationSavePlan { IsFeasible = false, DenialReason = NavigationDenialReason.NoFuel },
            Steps = new List<NavigationSaveStep>(),
            CurrentStepIndex = 0,
        };
        NavigationSaveState normalized = raw.Normalize(out NavigationSaveReport report);
        Assert.Equal(NavigationSessionState.Denied, normalized.State);
        Assert.True(report.StateNormalized || report.StepIndexClamped);
        Assert.Equal(-1, normalized.CurrentStepIndex);
    }

    [Fact]
    public void SaveState_DeterministicSerialization()
    {
        var state = new NavigationSession(RemoteIntent()).ToSaveState();
        Assert.Equal(state.ToJson(), state.ToJson());
        NavigationSaveState parsed = NavigationSaveState.FromJson(state.ToJson());
        Assert.Equal(state.ToJson(), parsed.Clamped().ToJson());
    }
}
