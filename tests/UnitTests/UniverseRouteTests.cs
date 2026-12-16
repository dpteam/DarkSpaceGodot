using System;
using System.Collections.Generic;
using System.Linq;
using DarkSpace.Core.UniverseMap;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты технологий путешествий, формул маршрутов, гейтов и отказов.</summary>
public sealed class UniverseRouteTests
{
    private const ulong Seed = 0x51A7UL;

    [Fact]
    public void TravelMath_JumpsFuelEtaRisk_AreAnalytic()
    {
        Assert.Equal(0, UniverseTravelMath.JumpsFor(0.0, 12.0));
        Assert.Equal(0, UniverseTravelMath.JumpsFor(-5.0, 12.0));
        Assert.Equal(1, UniverseTravelMath.JumpsFor(1.0, 12.0));
        Assert.Equal(1, UniverseTravelMath.JumpsFor(12.0, 12.0));
        Assert.Equal(2, UniverseTravelMath.JumpsFor(12.0001, 12.0));
        Assert.Equal(9, UniverseTravelMath.JumpsFor(100.0, 12.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => UniverseTravelMath.JumpsFor(10.0, 0.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => UniverseTravelMath.JumpsFor(10.0, double.NaN));

        TravelCapability starter = TravelCapabilityCatalog.Starter.Normalized();
        Assert.Equal(30.0 + 120.0, UniverseTravelMath.EtaFor(12.0, 1, starter), 9);
        Assert.Equal(12.0, UniverseTravelMath.FuelFor(12.0, starter), 9);
        Assert.Equal(12.0, UniverseTravelMath.EffectiveDistanceFor(12.0, starter), 9);

        TravelCapability cheat = TravelCapabilityCatalog.LightCheat.Normalized();
        Assert.Equal(25.0 + 120.0, UniverseTravelMath.EtaFor(30.0, 1, cheat), 9);
        Assert.Equal(30.0 / 2.5, UniverseTravelMath.EffectiveDistanceFor(30.0, cheat), 9);
        Assert.Equal(15.0, UniverseTravelMath.FuelFor(30.0, cheat), 9);

        TravelCapability hack = TravelCapabilityCatalog.PhysicsHack.Normalized();
        Assert.Equal(120.0 + 10_000.0, UniverseTravelMath.EtaFor(5_000_000.0, 1, hack), 9);

        Assert.Equal(0.0, UniverseTravelMath.RiskFor(0, 0.5), 12);
        Assert.Equal(0.5, UniverseTravelMath.RiskFor(1, 0.5), 12);
        Assert.Equal(0.75, UniverseTravelMath.RiskFor(2, 0.5), 12);
        Assert.Equal(0.75, UniverseTravelMath.CombineRisk(0.5, 0.5), 12);
        Assert.Throws<ArgumentOutOfRangeException>(() => UniverseTravelMath.RiskFor(-1, 0.1));
        Assert.Throws<ArgumentOutOfRangeException>(() => UniverseTravelMath.RiskFor(1, 1.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => UniverseTravelMath.RiskFor(1, -0.1));
        Assert.Throws<ArgumentNullException>(() => UniverseTravelMath.EtaFor(1.0, 1, null!));
    }

    [Fact]
    public void Capability_Normalize_EnforcesLightSpeedLimit_UntilPhysicsHack()
    {
        var standard = new TravelCapability { Tech = JumpTech.Standard, SpeedC = 5.0, PathShortening = 9.0, JumpRangeLy = -4.0 };
        TravelCapability normalized = standard.Normalized();
        Assert.Equal(1.0, normalized.SpeedC);
        Assert.Equal(TravelCapability.MaxPathShortening, normalized.PathShortening);
        Assert.Equal(TravelCapability.MinJumpRangeLy, normalized.JumpRangeLy);

        var cheat = new TravelCapability { Tech = JumpTech.PartialLightCheat, SpeedC = 3.0, PathShortening = 2.5 };
        TravelCapability normalizedCheat = cheat.Normalized();
        Assert.Equal(1.0, normalizedCheat.SpeedC);
        Assert.Equal(2.5, normalizedCheat.PathShortening);
        Assert.False(cheat.Normalized().HasTech(JumpTech.PhysicsHack));
        Assert.True(cheat.Normalized().HasTech(JumpTech.PartialLightCheat));

        var hack = new TravelCapability { Tech = JumpTech.PhysicsHack, SpeedC = 5000.0, PathShortening = 2.5 };
        TravelCapability normalizedHack = hack.Normalized();
        Assert.Equal(5000.0, normalizedHack.SpeedC);
        Assert.Equal(1.0, normalizedHack.PathShortening);

        var broken = new TravelCapability
        {
            Tech = JumpTech.Standard,
            FuelCapacity = -10.0,
            FuelPerLy = 0.0,
            RiskPerJump = 2.0,
            MaxRisk = 5.0,
            FuelReserveFraction = 4.0,
            MaxTravelSeconds = -1.0,
            SchemaVersion = 99,
            JumpChargeSeconds = -5.0,
            SpeedC = double.NaN,
        };
        TravelCapability safe = broken.Normalized();
        Assert.Equal(0.0, safe.FuelCapacity);
        Assert.Equal(0.000001, safe.FuelPerLy);
        Assert.Equal(0.999, safe.RiskPerJump);
        Assert.Equal(1.0, safe.MaxRisk);
        Assert.Equal(0.9, safe.FuelReserveFraction);
        Assert.Null(safe.MaxTravelSeconds);
        Assert.Equal(TravelCapability.CurrentSchemaVersion, safe.SchemaVersion);
        Assert.Equal(0.0, safe.JumpChargeSeconds);
        Assert.Equal(0.01, safe.SpeedC);
        Assert.Throws<ArgumentOutOfRangeException>(() => new TravelCapability { Tech = (JumpTech)42 }.Normalized());

        Assert.Throws<ArgumentOutOfRangeException>(() => TravelCapabilityCatalog.For((JumpTech)42));
        Assert.Equal(TravelCapabilityCatalog.Starter, TravelCapabilityCatalog.For(JumpTech.Standard));
        Assert.Equal(TravelCapabilityCatalog.PhysicsHack, TravelCapabilityCatalog.For(JumpTech.PhysicsHack));
    }

    [Fact]
    public void StandardPlan_LocalNeighborRoute_HasExpectedCosts()
    {
        var map = new UniverseMap(Seed);
        UniverseNode star = map.GetSystem(0, 0)!;
        UniverseNode bubble = map.GetChildren(star)[0];
        UniverseNode target = map.GetChildren(bubble)[0];
        double distance = star.DistanceTo(target);

        UniverseRoutePlan plan = UniverseRoutePlanner.Plan(map, star.Id, target.Id, TravelCapabilityCatalog.Starter);
        Assert.True(plan.IsFeasible);
        Assert.Equal(RouteDenialReason.None, plan.DenialReason);
        Assert.False(plan.IsDenied);
        UniverseRoute route = Assert.IsType<UniverseRoute>(plan.Route);
        Assert.Equal(UniverseRouteScope.SameSystem, route.Scope);
        Assert.Equal(JumpTech.Standard, route.RequiredTech);
        Assert.Equal(2, route.Legs.Count);
        Assert.Equal(UniverseRouteLegKind.LocalStar, route.Legs[0].Kind);
        Assert.Equal(star.Id, route.Legs[0].FromId);
        Assert.Equal(bubble.Id, route.Legs[0].ToId);
        Assert.Equal(0.0, route.Legs[0].DistanceLy, 9);
        Assert.Equal(0, route.Legs[0].Jumps);
        Assert.Equal(target.Id, route.Legs[1].ToId);
        Assert.Equal(distance, route.Legs[1].DistanceLy, 9);

        int jumps = UniverseTravelMath.JumpsFor(distance, 12.0);
        Assert.Equal(distance, route.DistanceLy, 9);
        Assert.Equal(jumps, route.JumpCount);
        Assert.Equal(distance * 1.0, route.FuelCost, 9);
        Assert.Equal((jumps * 30.0) + (distance * 10.0), route.EtaSeconds, 9);
        Assert.Equal(1.0 - Math.Pow(1.0 - 0.004, jumps), route.Risk, 12);
        Assert.True(route.Risk > 0.0 && route.Risk < 0.35);
        Assert.False(string.IsNullOrWhiteSpace(plan.Message));
        Assert.Equal(plan.Legs.Count, route.Legs.Count);

        UniverseRoutePlan repeat = UniverseRoutePlanner.Plan(map, star.Id, target.Id, TravelCapabilityCatalog.Starter);
        Assert.Equal(route.Legs, repeat.Route!.Legs);
        Assert.Equal(route.EtaSeconds, repeat.Route.EtaSeconds);
        Assert.Equal(route.FuelCost, repeat.Route.FuelCost);
        Assert.Equal(plan.Message, repeat.Message);
        Assert.Equal(plan.Capability, repeat.Capability);
    }

    [Fact]
    public void PartialLightCheat_SpeedsUpRoute_WithoutLiftingLightLimit()
    {
        var map = new UniverseMap(Seed);
        UniverseNode star = map.GetSystem(0, 0)!;
        UniverseNode target = map.GetChildren(map.GetChildren(star)[0])[0];

        var baseline = new TravelCapability
        {
            Tech = JumpTech.Standard,
            FuelCapacity = 1000.0,
            FuelReserveFraction = 0.0,
            JumpChargeSeconds = 0.0,
            PathShortening = 1.0,
            SpeedC = 1.0,
        };
        var shortened = new TravelCapability
        {
            Tech = JumpTech.Standard,
            FuelCapacity = 1000.0,
            FuelReserveFraction = 0.0,
            JumpChargeSeconds = 0.0,
            PathShortening = 2.5,
            SpeedC = 1.0,
        };

        TravelCapability normalizedShortened = shortened.Normalized();
        Assert.Equal(1.0, normalizedShortened.SpeedC);
        Assert.Equal(2.5, normalizedShortened.PathShortening);

        UniverseRoutePlan basePlan = UniverseRoutePlanner.Plan(map, star.Id, target.Id, baseline);
        UniverseRoutePlan fastPlan = UniverseRoutePlanner.Plan(map, star.Id, target.Id, shortened);
        Assert.True(basePlan.IsFeasible);
        Assert.True(fastPlan.IsFeasible);
        Assert.Equal(basePlan.Route!.DistanceLy, fastPlan.Route!.DistanceLy, 9);
        Assert.Equal(basePlan.Route.FuelCost, fastPlan.Route.FuelCost, 9);
        Assert.Equal(1.0, fastPlan.Capability.SpeedC);
        Assert.Equal(basePlan.Route.EtaSeconds / 2.5, fastPlan.Route.EtaSeconds, 6);
    }

    [Fact]
    public void LightCheat_ReachesWholeGalaxy_WhileStarterRunsOutOfFuel()
    {
        var map = new UniverseMap(Seed);
        UniverseNode galaxy = map.GetGalaxy(0)!;
        IReadOnlyList<UniverseNode> systems = map.GetChildren(galaxy);
        UniverseNode farA = systems[0];
        UniverseNode farB = systems[0];
        double maxDistance = 0.0;
        for (int i = 0; i < systems.Count; i += 3)
        {
            for (int j = i + 1; j < systems.Count; j += 3)
            {
                double distance = systems[i].DistanceTo(systems[j]);
                if (distance > maxDistance)
                {
                    maxDistance = distance;
                    farA = systems[i];
                    farB = systems[j];
                }
            }
        }

        Assert.True(maxDistance > 150.0, $"Не нашлось далёкой пары систем в галактике 0 (максимум {maxDistance:F1} св. лет).");

        UniverseRoutePlan starterPlan = UniverseRoutePlanner.Plan(map, farA.Id, farB.Id, TravelCapabilityCatalog.Starter);
        Assert.True(starterPlan.IsDenied);
        Assert.Equal(RouteDenialReason.FuelInsufficient, starterPlan.DenialReason);
        Assert.Null(starterPlan.Route);
        Assert.Empty(starterPlan.Legs);
        Assert.Contains("топлив", starterPlan.Message, StringComparison.OrdinalIgnoreCase);

        UniverseRoutePlan cheatPlan = UniverseRoutePlanner.Plan(map, farA.Id, farB.Id, TravelCapabilityCatalog.LightCheat);
        Assert.True(cheatPlan.IsFeasible);
        UniverseRoute route = cheatPlan.Route!;
        Assert.Equal(UniverseRouteScope.SameGalaxy, route.Scope);
        Assert.Equal(JumpTech.Standard, route.RequiredTech);
        Assert.True(route.DistanceLy >= maxDistance - 1e-6);
        Assert.True(route.JumpCount > 1);
        Assert.True(route.FuelCost <= TravelCapabilityCatalog.LightCheat.FuelCapacity * (1.0 - TravelCapabilityCatalog.LightCheat.FuelReserveFraction));
        Assert.True(route.EtaSeconds > 0.0);
        Assert.True(route.Risk <= TravelCapabilityCatalog.LightCheat.MaxRisk);
        Assert.Equal(farA.Id, route.FromId);
        Assert.Equal(farB.Id, route.ToId);

        var hugeTankStarter = new TravelCapability
        {
            Tech = JumpTech.Standard,
            FuelCapacity = 1_000_000.0,
            FuelReserveFraction = 0.0,
            JumpChargeSeconds = 0.0,
        };
        UniverseRoutePlan slowPlan = UniverseRoutePlanner.Plan(map, farA.Id, farB.Id, hugeTankStarter);
        Assert.True(slowPlan.IsFeasible);
        Assert.True(route.EtaSeconds < slowPlan.Route!.EtaSeconds, "Частичный обман должен ускорять маршрут.");
    }

    [Fact]
    public void IntergalacticRoutes_RequirePhysicsHack_AndAreDeniedWithoutIt()
    {
        var map = new UniverseMap(Seed);
        UniverseNode starHome = map.GetSystem(0, 0)!;
        UniverseNode starSameGroup = map.GetSystem(12, 0)!;

        foreach (TravelCapability capability in new[] { TravelCapabilityCatalog.Starter, TravelCapabilityCatalog.LightCheat })
        {
            UniverseRoutePlan denied = UniverseRoutePlanner.Plan(map, starHome.Id, starSameGroup.Id, capability);
            Assert.True(denied.IsDenied);
            Assert.Equal(RouteDenialReason.TechLocked, denied.DenialReason);
            Assert.Null(denied.Route);
            Assert.Contains("Взлом физики", denied.Message);
        }

        UniverseRoutePlan hackPlan = UniverseRoutePlanner.Plan(
            map,
            starHome.Id,
            starSameGroup.Id,
            TravelCapabilityCatalog.PhysicsHack);
        Assert.True(hackPlan.IsFeasible);
        UniverseRoute route = hackPlan.Route!;
        Assert.Equal(UniverseRouteScope.SameGroup, route.Scope);
        Assert.Equal(JumpTech.PhysicsHack, route.RequiredTech);
        Assert.True(route.Legs.Count >= 4);
        Assert.Contains(route.Legs, l => l.Kind == UniverseRouteLegKind.Hierarchy);
        Assert.All(route.Legs, l => Assert.Equal(1, l.Jumps));
        Assert.Equal(starHome.Id, route.Legs[0].FromId);
        Assert.Equal(starSameGroup.Id, route.Legs[^1].ToId);
        Assert.True(route.DistanceLy > 1_000.0);
        Assert.True(route.EtaSeconds > 0.0);
        Assert.True(route.FuelCost < TravelCapabilityCatalog.PhysicsHack.FuelCapacity);
        Assert.True(route.Risk < TravelCapabilityCatalog.PhysicsHack.MaxRisk);
        Assert.True(route.Risk > 0.0);
    }

    [Fact]
    public void PhysicsHack_ReachesOtherCluster_AcrossUniverse()
    {
        var map = new UniverseMap(Seed);
        UniverseNode starCluster0 = map.GetSystem(0, 0)!;
        UniverseNode starCluster5 = map.GetSystem(10, 0)!;
        Assert.NotEqual(starCluster0.ClusterIndex, starCluster5.ClusterIndex);

        UniverseRoutePlan plan = UniverseRoutePlanner.Plan(
            map,
            starCluster0.Id,
            starCluster5.Id,
            TravelCapabilityCatalog.PhysicsHack);
        Assert.True(plan.IsFeasible);
        UniverseRoute route = plan.Route!;
        Assert.Equal(UniverseRouteScope.SameUniverse, route.Scope);
        Assert.Equal(JumpTech.PhysicsHack, route.RequiredTech);
        Assert.True(route.Legs.Count >= 6);
        Assert.Contains(route.Legs, l => l.FromId == map.Root.Id || l.ToId == map.Root.Id);
        Assert.True(route.DistanceLy > 1_000_000.0);
        Assert.True(route.FuelCost < TravelCapabilityCatalog.PhysicsHack.FuelCapacity * 0.95);
        Assert.True(route.EtaSeconds > 0.0);
        Assert.True(route.Risk < TravelCapabilityCatalog.PhysicsHack.MaxRisk);

        UniverseRoutePlan reverse = UniverseRoutePlanner.Plan(
            map,
            starCluster5.Id,
            starCluster0.Id,
            TravelCapabilityCatalog.PhysicsHack);
        Assert.True(reverse.IsFeasible);
        Assert.Equal(route.DistanceLy, reverse.Route!.DistanceLy, 3);
    }

    [Fact]
    public void Denials_CoverSameNodeUnknownFuelTimeRiskRangeNoPath()
    {
        var map = new UniverseMap(Seed);
        UniverseNode star = map.GetSystem(0, 0)!;
        UniverseNode target = map.GetChildren(map.GetChildren(star)[0])[0];

        UniverseRoutePlan same = UniverseRoutePlanner.Plan(map, star.Id, star.Id, TravelCapabilityCatalog.Starter);
        Assert.Equal(RouteDenialReason.SameNode, same.DenialReason);
        Assert.Equal(RouteDenialReason.SameNode, UniverseRoutePlanner.Plan(map, "u", "u", TravelCapabilityCatalog.Starter).DenialReason);

        UniverseRoutePlan unknownFrom = UniverseRoutePlanner.Plan(map, "bad-from", star.Id, TravelCapabilityCatalog.Starter);
        Assert.Equal(RouteDenialReason.UnknownNode, unknownFrom.DenialReason);
        Assert.Contains("Начальный", unknownFrom.Message);
        UniverseRoutePlan unknownTo = UniverseRoutePlanner.Plan(map, star.Id, "u/c0/g0/x0/s0/ls/n99", TravelCapabilityCatalog.Starter);
        Assert.Equal(RouteDenialReason.UnknownNode, unknownTo.DenialReason);
        Assert.Contains("Конечный", unknownTo.Message);
        Assert.Equal(RouteDenialReason.UnknownNode, UniverseRoutePlanner.Plan(map, "bad-same", "bad-same", TravelCapabilityCatalog.Starter).DenialReason);

        UniverseRoutePlan fuel = UniverseRoutePlanner.Plan(
            map,
            star.Id,
            target.Id,
            new TravelCapability { Tech = JumpTech.Standard, FuelCapacity = 1.0, FuelReserveFraction = 0.1 });
        Assert.Equal(RouteDenialReason.FuelInsufficient, fuel.DenialReason);

        UniverseRoutePlan time = UniverseRoutePlanner.Plan(
            map,
            star.Id,
            target.Id,
            new TravelCapability { Tech = JumpTech.Standard, MaxTravelSeconds = 1.0 });
        Assert.Equal(RouteDenialReason.TimeExceeded, time.DenialReason);

        UniverseRoutePlan risk = UniverseRoutePlanner.Plan(
            map,
            star.Id,
            target.Id,
            new TravelCapability { Tech = JumpTech.Standard, RiskPerJump = 0.5, MaxRisk = 0.2, FuelCapacity = 1000.0 });
        Assert.Equal(RouteDenialReason.RiskTooHigh, risk.DenialReason);

        UniverseRoutePlan range = UniverseRoutePlanner.Plan(
            map,
            star.Id,
            target.Id,
            new TravelCapability { Tech = JumpTech.Standard, JumpRangeLy = 0.1, FuelCapacity = 1000.0 });
        Assert.Equal(RouteDenialReason.RangeExceeded, range.DenialReason);
        Assert.Contains("прыжк", range.Message, StringComparison.OrdinalIgnoreCase);

        UniverseRoutePlan noPath = UniverseRoutePlanner.Plan(
            map,
            star.Id,
            map.GetSystem(10, 0)!.Id,
            TravelCapabilityCatalog.PhysicsHack,
            new UniverseRoutePlannerOptions { MaxExpandedNodes = 1 });
        Assert.Equal(RouteDenialReason.NoPath, noPath.DenialReason);

        Assert.All(new[] { same, unknownFrom, unknownTo, fuel, time, risk, range, noPath }, p =>
        {
            Assert.False(p.IsFeasible);
            Assert.True(p.IsDenied);
            Assert.Null(p.Route);
            Assert.NotEqual(RouteDenialReason.None, p.DenialReason);
            Assert.False(string.IsNullOrWhiteSpace(p.Message));
        });

        Assert.Throws<ArgumentNullException>(() => UniverseRoutePlanner.Plan(null!, star.Id, target.Id, TravelCapabilityCatalog.Starter));
        Assert.Throws<ArgumentNullException>(() => UniverseRoutePlanner.Plan(map, null!, target.Id, TravelCapabilityCatalog.Starter));
        Assert.Throws<ArgumentNullException>(() => UniverseRoutePlanner.Plan(map, star.Id, null!, TravelCapabilityCatalog.Starter));
        Assert.Throws<ArgumentNullException>(() => UniverseRoutePlanner.Plan(map, star.Id, target.Id, null!));
    }

    [Fact]
    public void PlannerOptions_AreNormalized()
    {
        var options = new UniverseRoutePlannerOptions { MaxExpandedNodes = 0, MaxJumpsPerLeg = -5 }.Normalized();
        Assert.Equal(1, options.MaxExpandedNodes);
        Assert.Equal(1, options.MaxJumpsPerLeg);
        Assert.Equal(UniverseRoutePlannerOptions.Default.MaxExpandedNodes, UniverseRoutePlannerOptions.Default.Normalized().MaxExpandedNodes);
        Assert.NotNull(UniverseRoutePlannerOptions.Default);
    }

    [Fact]
    public void Reachable_ExplainsWhereWeCanGoAndWhereNotYet()
    {
        var map = new UniverseMap(Seed);
        UniverseNode star = map.GetSystem(0, 0)!;
        UniverseNode galaxy = map.GetGalaxy(0)!;

        IReadOnlyList<UniverseDestinationStatus> fromStar = UniverseRoutePlanner.Reachable(map, star.Id, TravelCapabilityCatalog.Starter, 10);
        Assert.NotEmpty(fromStar);
        Assert.True(fromStar.Count <= 10);
        Assert.Contains(fromStar, s => s.IsReachable && s.DenialReason == RouteDenialReason.None && s.EtaSeconds > 0.0 && s.FuelCost > 0.0);
        Assert.Contains(fromStar, s => s.Level == UniverseMapLevel.System && s.IsReachable);
        Assert.All(fromStar, s => Assert.False(string.IsNullOrWhiteSpace(s.Name)));
        Assert.All(fromStar, s => Assert.False(string.IsNullOrWhiteSpace(s.Message)));
        Assert.Equal(fromStar.Select(s => s.NodeId).ToArray(), UniverseRoutePlanner.Reachable(map, star.Id, TravelCapabilityCatalog.Starter, 10).Select(s => s.NodeId).ToArray());
        double previous = -1.0;
        foreach (UniverseDestinationStatus status in fromStar)
        {
            Assert.True(status.DistanceLy >= previous);
            previous = status.DistanceLy;
        }

        IReadOnlyList<UniverseDestinationStatus> denied = UniverseRoutePlanner.Reachable(map, galaxy.Id, TravelCapabilityCatalog.Starter, 8);
        Assert.NotEmpty(denied);
        UniverseDestinationStatus deniedStatus = denied.First(s => !s.IsReachable);
        Assert.Equal(RouteDenialReason.TechLocked, deniedStatus.DenialReason);
        Assert.Equal(0.0, deniedStatus.EtaSeconds);
        Assert.Equal(0.0, deniedStatus.FuelCost);
        Assert.Contains("Взлом физики", deniedStatus.Message);

        IReadOnlyList<UniverseDestinationStatus> withHack = UniverseRoutePlanner.Reachable(map, galaxy.Id, TravelCapabilityCatalog.PhysicsHack, 8);
        UniverseDestinationStatus galaxyStatus = withHack.First(s => s.NodeId == deniedStatus.NodeId);
        Assert.True(galaxyStatus.IsReachable);
        Assert.True(galaxyStatus.EtaSeconds > 0.0);
        Assert.True(galaxyStatus.FuelCost > 0.0);

        Assert.Empty(UniverseRoutePlanner.Reachable(map, "bad-node", TravelCapabilityCatalog.Starter));
        Assert.Single(UniverseRoutePlanner.Reachable(map, star.Id, TravelCapabilityCatalog.Starter, 0));
        Assert.Throws<ArgumentNullException>(() => UniverseRoutePlanner.Reachable(null!, star.Id, TravelCapabilityCatalog.Starter));
        Assert.Throws<ArgumentNullException>(() => UniverseRoutePlanner.Reachable(map, star.Id, null!));
    }

    [Fact]
    public void RouteRules_DescribeTechAndDenials()
    {
        Assert.Equal(JumpTech.Standard, UniverseRouteRules.RequiredTechFor(UniverseRouteScope.SameSystem));
        Assert.Equal(JumpTech.Standard, UniverseRouteRules.RequiredTechFor(UniverseRouteScope.SameGalaxy));
        Assert.Equal(JumpTech.PhysicsHack, UniverseRouteRules.RequiredTechFor(UniverseRouteScope.SameGroup));
        Assert.Equal(JumpTech.PhysicsHack, UniverseRouteRules.RequiredTechFor(UniverseRouteScope.SameCluster));
        Assert.Equal(JumpTech.PhysicsHack, UniverseRouteRules.RequiredTechFor(UniverseRouteScope.SameUniverse));
        Assert.Throws<ArgumentOutOfRangeException>(() => UniverseRouteRules.RequiredTechFor((UniverseRouteScope)99));

        Assert.Contains("Взлом физики", UniverseRouteRules.DescribeTech(JumpTech.PhysicsHack));
        Assert.Contains("частичный обман", UniverseRouteRules.DescribeTech(JumpTech.PartialLightCheat));
        foreach (RouteDenialReason reason in Enum.GetValues<RouteDenialReason>())
        {
            Assert.False(string.IsNullOrWhiteSpace(UniverseRouteRules.DescribeDenial(reason)));
        }

        Assert.Throws<ArgumentOutOfRangeException>(() => UniverseRouteRules.DescribeTech((JumpTech)99));
        Assert.Throws<ArgumentOutOfRangeException>(() => UniverseRouteRules.DescribeDenial((RouteDenialReason)99));
    }
}
