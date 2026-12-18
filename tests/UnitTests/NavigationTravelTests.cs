using System;
using System.Collections.Generic;
using System.Linq;
using DarkSpace.Core.Attractors;
using DarkSpace.Core.Data;
using DarkSpace.Core.MapUx;
using DarkSpace.Core.Navigation;
using DarkSpace.Core.UniverseMap;
using Xunit;
using UniverseMapModel = DarkSpace.Core.UniverseMap.UniverseMap;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты целей навигации, планировщика полёта, мультипрыжка, отказов и Креатива.</summary>
public sealed class NavigationTravelTests
{
    private const ulong Seed = 0x51A7UL;

    private static (UniverseMapModel Map, UniverseNode Galaxy, UniverseNode Host, UniverseNode Bubble, UniverseNode Neighbor) Fixture()
    {
        var map = new UniverseMapModel(Seed);
        UniverseNode galaxy = map.GetGalaxy(0)!;
        UniverseNode host = map.GetChildren(galaxy)[0];
        UniverseNode bubble = map.GetChildren(host)[0];
        UniverseNode neighbor = map.GetChildren(bubble)[0];
        return (map, galaxy, host, bubble, neighbor);
    }

    [Fact]
    public void Targets_Factories_BuildKindsIdsAndAnchors()
    {
        var map = new UniverseMapModel(Seed);
        UniverseNode system = map.GetSystem(0, 0)!;
        NavigationTarget mapNode = NavigationTarget.FromMapNode(system);
        Assert.Equal(NavigationTargetKind.MapNode, mapNode.Kind);
        Assert.Equal(system.Id, mapNode.NodeId);
        Assert.Equal("nav:node:" + system.Id, mapNode.AnchorKey);

        NavigationTarget sys = NavigationTarget.FromSystem(3, 7, "Сол");
        Assert.Equal(NavigationTargetKind.System, sys.Kind);
        Assert.Equal(NavigationTarget.SystemNodeId(3, 7), sys.NodeId);
        Assert.Equal("nav:system:3:7", sys.AnchorKey);
        Assert.Contains("/x3/s7", sys.NodeId!, StringComparison.Ordinal);

        NavigationTarget planet = NavigationTarget.FromPlanet(1, 2, 4, "Марс-2");
        Assert.Equal(NavigationTargetKind.Planet, planet.Kind);
        Assert.Equal("planet:1:2:4", planet.Id);
        Assert.Equal("nav:body:1:2:4", planet.AnchorKey);

        NavigationTarget body = NavigationTarget.FromBody(1, 2, 5, "Луна");
        Assert.Equal(NavigationTargetKind.Body, body.Kind);
        Assert.Equal("body:1:2:5", body.Id);

        NavigationTarget station = NavigationTarget.FromStation(1, 2, "Ковчег");
        Assert.Equal(NavigationTargetKind.Station, station.Kind);
        Assert.Equal("nav:station:1:2", station.AnchorKey);
        Assert.Equal("station:1:2", station.Id);

        var layer = new AttractorLayer(Seed);
        AttractorNode attractor = layer.FindBySigned(-17)!;
        NavigationTarget att = NavigationTarget.FromAttractor(attractor);
        Assert.Equal(NavigationTargetKind.Attractor, att.Kind);
        Assert.Equal(attractor.Id, att.Id);
        Assert.Equal(AttractorSeamless.AnchorStableKey(-17), att.AnchorKey);
        Assert.True(att.HasCoordinates);

        NavigationTarget neg = NavigationTarget.FromAttractorIndex(-5, "Тень");
        Assert.Equal(NavigationTargetKind.Attractor, neg.Kind);
        Assert.Equal("attractor:-5", neg.Id);

        NavigationTarget bad = NavigationTarget.FromAttractorIndex(-300);
        Assert.Equal(NavigationTargetKind.NegativeIndex, bad.Kind);
        Assert.False(bad.IsKnown);

        NavigationTarget coords = NavigationTarget.FromCoordinates("Точка", 1.5, -2.0, 3.25);
        Assert.Equal(NavigationTargetKind.Coordinates, coords.Kind);
        Assert.Equal("nav:coord:1.5,-2,3.25", coords.AnchorKey);
    }

    [Fact]
    public void Targets_SystemNodeId_RejectsInvalidIndexes_AndMatchesMap()
    {
        var map = new UniverseMapModel(Seed);
        string id = NavigationTarget.SystemNodeId(5, 3);
        Assert.NotNull(map.GetNode(id));
        Assert.Throws<ArgumentOutOfRangeException>(() => NavigationTarget.SystemNodeId(-1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => NavigationTarget.SystemNodeId(256, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => NavigationTarget.SystemNodeId(0, -1));
        Assert.Equal("nav:node:u", NavigationTarget.MapNodeAnchorKey("u"));
        Assert.Equal("nav:system:1:2", NavigationTarget.SystemAnchorKey(1, 2));
    }

    [Fact]
    public void Planner_NoTarget_IsDeniedNoTarget()
    {
        var map = new UniverseMapModel(Seed);
        var order = new MapTravelOrder { Target = NavigationTarget.None, Capability = TravelCapabilityCatalog.Starter };
        TravelPlan plan = TravelPlanner.Plan(map, order);
        Assert.False(plan.IsFeasible);
        Assert.Equal(NavigationDenialReason.NoTarget, plan.DenialReason);
        Assert.Empty(plan.Steps);
        Assert.Contains("не выбрана", plan.Message, StringComparison.OrdinalIgnoreCase);
        Assert.NotEmpty(plan.DenialHint);
    }

    [Fact]
    public void Planner_LockedTarget_IsBlocked()
    {
        var map = new UniverseMapModel(Seed);
        UniverseNode neighbor = Fixture().Neighbor;
        var target = NavigationTarget.FromMapNode(neighbor) with { IsLocked = true, LockReason = "карантин" };
        TravelPlan plan = TravelPlanner.Plan(map, new MapTravelOrder
        {
            Target = target,
            Capability = TravelCapabilityCatalog.LightCheat,
            GalaxyIndex = 0,
            SystemIndex = neighbor.SystemIndex,
        });
        Assert.Equal(NavigationDenialReason.Blocked, plan.DenialReason);
        Assert.Contains("карантин", plan.Message, StringComparison.Ordinal);
        Assert.NotNull(plan.DenialHint);
    }

    [Fact]
    public void Planner_SameStarNode_IsSameLocation()
    {
        var map = new UniverseMapModel(Seed);
        var (_, _, host, _, _) = Fixture();
        TravelPlan plan = TravelPlanner.Plan(map, new MapTravelOrder
        {
            Target = NavigationTarget.FromMapNode(host),
            Capability = TravelCapabilityCatalog.Starter,
            ShipNodeId = host.Id,
        });
        Assert.Equal(NavigationDenialReason.SameLocation, plan.DenialReason);
        Assert.Contains("совпадает", plan.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Planner_LocalPlanet_ProducesSupercruiseApproachLandWithoutJumps()
    {
        var map = new UniverseMapModel(Seed);
        NavigationTarget planet = NavigationTarget.FromPlanet(0, 0, 2, "Локальная-II");
        TravelPlan plan = TravelPlanner.Plan(map, new MapTravelOrder
        {
            Target = planet,
            Capability = TravelCapabilityCatalog.Starter,
            GalaxyIndex = 0,
            SystemIndex = 0,
        });
        Assert.True(plan.IsFeasible, plan.Message);
        Assert.Equal(0, plan.JumpCount);
        Assert.Equal(0.0, plan.FuelCost, 9);
        Assert.Equal(0.0, plan.Risk, 9);
        Assert.Equal(3, plan.Steps.Count);
        Assert.Equal(TravelStepKind.Supercruise, plan.Steps[0].Kind);
        Assert.Equal(TravelStepKind.Approach, plan.Steps[1].Kind);
        Assert.Equal(TravelStepKind.Land, plan.Steps[2].Kind);
        Assert.Contains("F", plan.Steps[2].Hint, StringComparison.Ordinal);
        Assert.Equal(NavigationTargetKind.Planet, plan.Target.Kind);
    }

    [Fact]
    public void Planner_LocalStation_ProducesSupercruiseApproachDock()
    {
        var map = new UniverseMapModel(Seed);
        NavigationTarget station = NavigationTarget.FromStation(0, 0, "Орбитальная");
        TravelPlan plan = TravelPlanner.Plan(map, new MapTravelOrder
        {
            Target = station,
            Capability = TravelCapabilityCatalog.Starter,
            GalaxyIndex = 0,
            SystemIndex = 0,
        });
        Assert.True(plan.IsFeasible, plan.Message);
        Assert.Equal(3, plan.Steps.Count);
        Assert.Equal(TravelStepKind.Dock, plan.Steps[^1].Kind);
        Assert.Contains("G", plan.Steps[^1].Hint, StringComparison.Ordinal);
    }

    [Fact]
    public void Planner_NeighborStar_ProducesJumpFuelEtaRiskAndScan()
    {
        var map = new UniverseMapModel(Seed);
        var (_, _, host, _, neighbor) = Fixture();
        TravelPlan plan = TravelPlanner.Plan(map, new MapTravelOrder
        {
            Target = NavigationTarget.FromMapNode(neighbor),
            Capability = TravelCapabilityCatalog.Starter,
            ShipNodeId = host.Id,
        });
        Assert.True(plan.IsFeasible, plan.Message);
        Assert.False(plan.IsCreative);
        Assert.False(plan.IsInstant);
        Assert.True(plan.JumpCount > 0);
        Assert.True(plan.FuelCost > 0.0);
        Assert.True(plan.EtaSeconds > 0.0);
        Assert.True(plan.Risk > 0.0);
        Assert.Contains(plan.Steps, s => s.Kind == TravelStepKind.Jump);
        Assert.Equal(TravelStepKind.Scan, plan.Steps[^1].Kind);
        Assert.Equal(host.Id, plan.FromNodeId);
        Assert.Contains("можно лететь", plan.Message, StringComparison.Ordinal);
        Assert.NotNull(plan.Route);
        Assert.True(plan.Route!.IsFeasible);
        Assert.Equal(plan.FuelCost, plan.Route.FuelCost, 9);
        Assert.Equal(plan.JumpCount, plan.Route.JumpCount);
    }

    [Fact]
    public void Planner_MultiWaypointRoute_IncludesIntermediateNodes()
    {
        var map = new UniverseMapModel(Seed);
        var (_, _, host, bubble, neighbor) = Fixture();
        IReadOnlyList<UniverseNode> neighbors = map.GetChildren(bubble);
        UniverseNode first = neighbors[0];
        UniverseNode second = neighbors[1];
        TravelPlan plan = TravelPlanner.Plan(map, new MapTravelOrder
        {
            Target = NavigationTarget.FromMapNode(second),
            WaypointIds = new[] { first.Id, second.Id },
            Capability = TravelCapabilityCatalog.LightCheat,
            ShipNodeId = host.Id,
        });
        Assert.True(plan.IsFeasible, plan.Message);
        Assert.Equal(2, plan.WaypointIds.Count);
        Assert.Equal(first.Id, plan.WaypointIds[0]);
        Assert.Equal(second.Id, plan.WaypointIds[1]);
        Assert.True(plan.Steps.Count(s => s.Kind == TravelStepKind.Jump) >= 2);
        Assert.Equal(second.Id, plan.Steps.Last(s => s.Kind == TravelStepKind.Jump).ToId);
    }

    [Fact]
    public void Planner_LegacyRoute_ReportsSameNodeForUnrelatedSameSystem()
    {
        var map = new UniverseMapModel(Seed);
        var (_, _, host, _, _) = Fixture();
        var target = NavigationTarget.FromMapNode(host) with { IsKnown = false };
        TravelPlan plan = TravelPlanner.Plan(map, new MapTravelOrder
        {
            Target = target,
            Capability = TravelCapabilityCatalog.Starter,
            ShipNodeId = host.Id,
        });
        Assert.Equal(NavigationDenialReason.UnknownTarget, plan.DenialReason);
    }

    [Fact]
    public void Planner_FarSystem_StarterNoFuel_DeniedWithHint()
    {
        var map = new UniverseMapModel(Seed);
        var (_, galaxy, host, _, _) = Fixture();
        UniverseNode far = map.GetChildren(galaxy)[^1];
        TravelPlan plan = TravelPlanner.Plan(map, new MapTravelOrder
        {
            Target = NavigationTarget.FromMapNode(far),
            Capability = TravelCapabilityCatalog.Starter,
            ShipNodeId = host.Id,
        });
        Assert.False(plan.IsFeasible);
        Assert.Equal(NavigationDenialReason.NoFuel, plan.DenialReason);
        Assert.Contains("топлив", plan.Message, StringComparison.OrdinalIgnoreCase);
        Assert.NotEmpty(plan.DenialHint);
        Assert.NotNull(plan.Route);
        Assert.True(plan.Route!.IsFeasible == false);
        Assert.Empty(plan.Steps);
    }

    [Fact]
    public void Planner_OtherGalaxy_TechLocked_ThenPhysicsHackOpens()
    {
        var map = new UniverseMapModel(Seed);
        var (_, _, host, _, _) = Fixture();
        UniverseNode otherGalaxy = map.GetGalaxy(24)!;
        TravelPlan locked = TravelPlanner.Plan(map, new MapTravelOrder
        {
            Target = NavigationTarget.FromMapNode(otherGalaxy),
            Capability = TravelCapabilityCatalog.Starter,
            ShipNodeId = host.Id,
        });
        Assert.Equal(NavigationDenialReason.TechLocked, locked.DenialReason);
        Assert.Contains("технолог", locked.DenialHint, StringComparison.OrdinalIgnoreCase);

        TravelPlan cheat = TravelPlanner.Plan(map, new MapTravelOrder
        {
            Target = NavigationTarget.FromMapNode(otherGalaxy),
            Capability = TravelCapabilityCatalog.LightCheat,
            ShipNodeId = host.Id,
        });
        Assert.Equal(NavigationDenialReason.TechLocked, cheat.DenialReason);

        TravelPlan hack = TravelPlanner.Plan(map, new MapTravelOrder
        {
            Target = NavigationTarget.FromMapNode(otherGalaxy),
            Capability = TravelCapabilityCatalog.PhysicsHack,
            ShipNodeId = host.Id,
        });
        Assert.True(hack.IsFeasible, hack.Message);
        Assert.Equal(JumpTech.PhysicsHack, hack.RequiredTech);
        Assert.NotEmpty(hack.Steps);
    }

    [Fact]
    public void Planner_CurrentFuelShortfall_IsNoFuel()
    {
        var map = new UniverseMapModel(Seed);
        var (_, _, host, _, neighbor) = Fixture();
        TravelPlan plan = TravelPlanner.Plan(map, new MapTravelOrder
        {
            Target = NavigationTarget.FromMapNode(neighbor),
            Capability = TravelCapabilityCatalog.Starter,
            ShipNodeId = host.Id,
            CurrentFuel = 0.001,
        });
        Assert.Equal(NavigationDenialReason.NoFuel, plan.DenialReason);
        Assert.Contains("в баке", plan.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Planner_CurrentFuelEnough_IsFeasible()
    {
        var map = new UniverseMapModel(Seed);
        var (_, _, host, _, neighbor) = Fixture();
        TravelPlan plan = TravelPlanner.Plan(map, new MapTravelOrder
        {
            Target = NavigationTarget.FromMapNode(neighbor),
            Capability = TravelCapabilityCatalog.Starter,
            ShipNodeId = host.Id,
            CurrentFuel = 1000.0,
        });
        Assert.True(plan.IsFeasible, plan.Message);
    }

    [Fact]
    public void Planner_Coordinates_NearFeasible_FarTooFar_SameIsSameLocation()
    {
        var map = new UniverseMapModel(Seed);
        TravelCapability cap = TravelCapabilityCatalog.Starter;
        TravelPlan near = TravelPlanner.Plan(map, new MapTravelOrder
        {
            Target = NavigationTarget.FromCoordinates("Рядом", 8.0, 0.0, 0.0),
            Capability = cap,
            ShipPositionLy = Vector3D.Zero,
        });
        Assert.True(near.IsFeasible, near.Message);
        Assert.Equal(1, near.JumpCount);
        Assert.Equal(8.0, near.FuelCost, 9);
        Assert.Equal(2, near.Steps.Count);
        Assert.Equal(TravelStepKind.Jump, near.Steps[0].Kind);

        TravelPlan far = TravelPlanner.Plan(map, new MapTravelOrder
        {
            Target = NavigationTarget.FromCoordinates("Далеко", 10_000.0, 0.0, 0.0),
            Capability = cap,
            ShipPositionLy = Vector3D.Zero,
        });
        Assert.Equal(NavigationDenialReason.TooFar, far.DenialReason);
        Assert.Contains("далеко", far.Message, StringComparison.OrdinalIgnoreCase);

        TravelPlan same = TravelPlanner.Plan(map, new MapTravelOrder
        {
            Target = NavigationTarget.FromCoordinates("Здесь", 0.0, 0.0, 0.0),
            Capability = cap,
            ShipPositionLy = Vector3D.Zero,
        });
        Assert.Equal(NavigationDenialReason.SameLocation, same.DenialReason);
    }

    [Fact]
    public void Planner_Attractor_WithoutPermit_DeniedWithAttractorLocked()
    {
        var map = new UniverseMapModel(Seed);
        var layer = new AttractorLayer(Seed);
        AttractorNode node = layer.FindBySigned(-40)!;
        TravelPlan plan = TravelPlanner.Plan(map, new MapTravelOrder
        {
            Target = NavigationTarget.FromAttractor(node),
            Capability = TravelCapabilityCatalog.Starter,
            GalaxyIndex = 0,
            SystemIndex = 0,
            AttractorNode = node,
        });
        Assert.False(plan.IsFeasible);
        Assert.Equal(NavigationDenialReason.AttractorLocked, plan.DenialReason);
        Assert.Contains("Архитектор", plan.Message + plan.DenialHint, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Planner_Attractor_WithPermit_IsFeasible()
    {
        var map = new UniverseMapModel(Seed);
        var layer = new AttractorLayer(Seed);
        AttractorNode node = layer.FindBySigned(-3)!;
        var progress = new ArchitectProgress
        {
            HasArchitectLicense = true,
            DevelopmentLevel = 10,
            ResearchPoints = 1_000_000,
        };
        TravelPlan plan = TravelPlanner.Plan(map, new MapTravelOrder
        {
            Target = NavigationTarget.FromAttractor(node),
            Capability = TravelCapabilityCatalog.Starter,
            GalaxyIndex = 0,
            SystemIndex = 0,
            AttractorNode = node,
            ArchitectProgress = progress,
        });
        Assert.True(plan.IsFeasible, plan.Message);
        Assert.True(plan.Risk > 0.0);
        Assert.True(plan.EtaSeconds > 0.0);
        Assert.Equal(TravelStepKind.Jump, plan.Steps[0].Kind);
        Assert.Equal(TravelStepKind.Scan, plan.Steps[^1].Kind);
        Assert.Equal("attractor:-3", plan.Target.Id);
    }

    [Fact]
    public void Planner_AttractorInvalidIndex_IsUnknownOrInvalid()
    {
        var map = new UniverseMapModel(Seed);
        TravelPlan unknown = TravelPlanner.Plan(map, new MapTravelOrder
        {
            Target = NavigationTarget.FromAttractorIndex(-300),
            Capability = TravelCapabilityCatalog.Starter,
        });
        Assert.False(unknown.IsFeasible);
        Assert.Equal(NavigationDenialReason.UnknownTarget, unknown.DenialReason);

        TravelPlan invalid = TravelPlanner.Plan(map, new MapTravelOrder
        {
            Target = NavigationTarget.FromAttractorIndex(-2) with { AttractorIndex = 0, Id = "attractor:bad", IsKnown = true },
            Capability = TravelCapabilityCatalog.Starter,
        });
        Assert.False(invalid.IsFeasible);
        Assert.Equal(NavigationDenialReason.InvalidTarget, invalid.DenialReason);
    }

    [Fact]
    public void CreativeTravel_FarGalaxyAndUnpermittedAttractor_AreFreeInstant()
    {
        var map = new UniverseMapModel(Seed);
        UniverseNode host = Fixture().Host;
        UniverseNode otherGalaxy = map.GetGalaxy(24)!;
        TravelPlan galaxyPlan = TravelPlanner.Plan(map, new MapTravelOrder
        {
            Target = NavigationTarget.FromMapNode(otherGalaxy),
            Capability = TravelCapabilityCatalog.Starter,
            ShipNodeId = host.Id,
            Creative = true,
        });
        Assert.True(galaxyPlan.IsFeasible, galaxyPlan.Message);
        Assert.True(galaxyPlan.IsCreative);
        Assert.True(galaxyPlan.IsInstant);
        Assert.Equal(0.0, galaxyPlan.FuelCost, 9);
        Assert.Equal(0.0, galaxyPlan.EtaSeconds, 9);
        Assert.Equal(0.0, galaxyPlan.Risk, 9);
        Assert.Contains(galaxyPlan.Steps, s => s.Kind == TravelStepKind.CreativeJump);
        Assert.Contains(galaxyPlan.Steps, s => s.Kind == TravelStepKind.CreativeInstant);
        Assert.Contains("sandbox.teleport", galaxyPlan.Message, StringComparison.Ordinal);
        Assert.StartsWith("/tp node ", galaxyPlan.SandboxCommand, StringComparison.Ordinal);
        Assert.Contains("КРЕАТИВ", galaxyPlan.Message, StringComparison.Ordinal);

        var layer = new AttractorLayer(Seed);
        AttractorNode attractor = layer.FindBySigned(-100)!;
        TravelPlan attractorPlan = TravelPlanner.Plan(map, new MapTravelOrder
        {
            Target = NavigationTarget.FromAttractor(attractor),
            Capability = TravelCapabilityCatalog.Starter,
            Creative = true,
            AttractorNode = attractor,
        });
        Assert.True(attractorPlan.IsFeasible, attractorPlan.Message);
        Assert.True(attractorPlan.IsCreative);
        Assert.Equal("/tp attractor -100", attractorPlan.SandboxCommand);
    }

    [Fact]
    public void CreativeTravel_LocalTarget_HasAlignThenInstant_AndSameLocationIsFreeReposition()
    {
        var map = new UniverseMapModel(Seed);
        NavigationTarget planet = NavigationTarget.FromPlanet(0, 0, 2, "Локальная");
        TravelPlan local = TravelPlanner.Plan(map, new MapTravelOrder
        {
            Target = planet,
            Capability = TravelCapabilityCatalog.Starter,
            GalaxyIndex = 0,
            SystemIndex = 0,
            Creative = true,
        });
        Assert.True(local.IsFeasible);
        Assert.Equal(2, local.Steps.Count);
        Assert.Equal(TravelStepKind.Align, local.Steps[0].Kind);
        Assert.Equal(TravelStepKind.CreativeInstant, local.Steps[1].Kind);
        Assert.Equal("/tp planet 0 0 2", local.SandboxCommand);

        // Креатив не отказывает «цель совпадает с текущим положением»: это бесплатная
        // перестановка к точке прибытия в той же системе.
        UniverseNode system = map.GetSystem(0, 0)!;
        TravelPlan same = TravelPlanner.Plan(map, new MapTravelOrder
        {
            Target = NavigationTarget.FromMapNode(system),
            Capability = TravelCapabilityCatalog.Starter,
            GalaxyIndex = 0,
            SystemIndex = 0,
            Creative = true,
        });
        Assert.True(same.IsFeasible, same.Message);
        Assert.Equal(NavigationDenialReason.None, same.DenialReason);
        Assert.True(same.IsReposition);
        Assert.Equal(0, same.ArrivalGalaxyIndex);
        Assert.Equal(0, same.ArrivalSystemIndex);

        TravelPlan bad = TravelPlanner.Plan(map, new MapTravelOrder
        {
            Target = NavigationTarget.FromAttractorIndex(-300),
            Capability = TravelCapabilityCatalog.Starter,
            Creative = true,
        });
        Assert.Equal(NavigationDenialReason.UnknownTarget, bad.DenialReason);
    }

    [Fact]
    public void CreativeTravel_Transition_DescribesAnchorAndSandboxContract()
    {
        var map = new UniverseMapModel(Seed);
        var target = NavigationTarget.FromMapNode(map.GetGalaxy(5)!);
        MapTravelOrder order = new() { Target = target, Capability = TravelCapabilityCatalog.Starter, Creative = true };
        TravelPlan plan = TravelPlanner.Plan(map, order);
        CreativeTravelTransition transition = CreativeTravel.BuildTransition(order);
        Assert.True(transition.IsInstant);
        Assert.True(transition.RequiresSandbox);
        Assert.Equal(plan.AnchorKey, transition.AnchorKey);
        Assert.Equal("sandbox.teleport", CreativeTravel.SandboxCommandName);
        Assert.Contains("/tp node", transition.SandboxCommand, StringComparison.Ordinal);
        Assert.False(string.IsNullOrWhiteSpace(transition.Message));
        Assert.Throws<ArgumentNullException>(() => CreativeTravel.BuildPlan(map, null!));
        Assert.Throws<ArgumentNullException>(() => CreativeTravel.BuildTransition(null!));
    }

    [Fact]
    public void Planner_PlanIsDeterministicAndCultureIndependent()
    {
        var map = new UniverseMapModel(Seed);
        var (_, _, host, _, neighbor) = Fixture();
        var order = new MapTravelOrder
        {
            Target = NavigationTarget.FromMapNode(neighbor),
            Capability = TravelCapabilityCatalog.Starter,
            ShipNodeId = host.Id,
            GameTime = 42.5,
        };
        System.Globalization.CultureInfo previous = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("ru-RU");
            TravelPlan a = TravelPlanner.Plan(map, order);
            TravelPlan b = TravelPlanner.Plan(map, order);
            Assert.Equal(a.Message, b.Message);
            Assert.Equal(a.FuelCost, b.FuelCost, 9);
            Assert.Equal(a.EtaSeconds, b.EtaSeconds, 9);
            Assert.Equal(a.Risk, b.Risk, 9);
            Assert.Equal(a.Steps.Count, b.Steps.Count);
            for (int i = 0; i < a.Steps.Count; i++)
            {
                Assert.Equal(a.Steps[i].Title, b.Steps[i].Title);
                Assert.Equal(a.Steps[i].Detail, b.Steps[i].Detail);
            }

            string summary = NavigationText.PlanSummary(a);
            Assert.Contains(".", summary, StringComparison.Ordinal);
            Assert.DoesNotContain(",", summary.Replace("·", string.Empty, StringComparison.Ordinal), StringComparison.Ordinal);
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void Planner_Texts_CoverKindsStepsAndDenials()
    {
        foreach (NavigationTargetKind kind in Enum.GetValues<NavigationTargetKind>())
        {
            Assert.NotEmpty(NavigationText.TargetKind(kind));
        }

        foreach (NavigationDenialReason reason in Enum.GetValues<NavigationDenialReason>())
        {
            Assert.NotEmpty(NavigationText.Denial(reason));
            if (reason != NavigationDenialReason.None)
            {
                Assert.NotEmpty(NavigationText.DenialHint(reason));
            }
        }

        foreach (TravelStepKind kind in Enum.GetValues<TravelStepKind>())
        {
            Assert.NotEmpty(NavigationText.StepKind(kind));
        }

        var denied = new TravelPlan
        {
            Target = NavigationTarget.None,
            IsFeasible = false,
            DenialReason = NavigationDenialReason.NoFuel,
            DenialHint = "заправьтесь",
        };
        Assert.Contains("НЕЛЬЗЯ", NavigationText.PlanSummary(denied), StringComparison.Ordinal);
        Assert.Equal("12.5", NavigationText.Number(12.5));
    }
}
