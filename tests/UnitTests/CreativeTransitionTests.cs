using System;
using DarkSpace.Core.Attractors;
using DarkSpace.Core.Data;
using DarkSpace.Core.Generation;
using DarkSpace.Core.Navigation;
using DarkSpace.Core.UniverseMap;
using Xunit;
using UniverseMapModel = DarkSpace.Core.UniverseMap.UniverseMap;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты креативного прибытия: любая цель (система, чёрная дыра, галактика, Аттрактор,
/// отрицательный индекс, координаты) превращается в конкретную систему без гейтов и сцен.
/// </summary>
public sealed class CreativeTransitionTests
{
    private const ulong Seed = 0x51A7UL;

    [Fact]
    public void SystemTarget_IsExactSystem_AndDeterministic()
    {
        var map = new UniverseMapModel(Seed);
        UniverseNode other = map.GetSystem(24, 5)!;
        NavigationTarget target = NavigationTarget.FromMapNode(other);

        CreativeTransition first = CreativeTransitionPlanner.Plan(Seed, target, 0, 0);
        CreativeTransition second = CreativeTransitionPlanner.Plan(Seed, target, 0, 0);

        Assert.True(first.IsSupported);
        Assert.Equal(CreativeTransitionKind.System, first.Kind);
        Assert.Equal(24, first.GalaxyIndex);
        Assert.Equal(5, first.SystemIndex);
        Assert.Equal(other.Name, first.SystemName);
        Assert.Equal(first.GalaxyIndex, second.GalaxyIndex);
        Assert.Equal(first.SystemIndex, second.SystemIndex);
        Assert.True(first.IsCrossSystem(0, 0));
        Assert.Contains("галактика 24", first.ArrivalText, StringComparison.Ordinal);
    }

    [Fact]
    public void CurrentSystemTarget_IsLocalWithoutSwitch()
    {
        var map = new UniverseMapModel(Seed);
        NavigationTarget target = NavigationTarget.FromSystem(3, 2);
        CreativeTransition transition = CreativeTransitionPlanner.Plan(Seed, target, 3, 2);
        Assert.True(transition.IsSupported);
        Assert.Equal(CreativeTransitionKind.Local, transition.Kind);
        Assert.False(transition.IsCrossSystem(3, 2));
    }

    [Fact]
    public void BlackHoleSystem_IsExactFlyableSystem()
    {
        (int galaxyIndex, int systemIndex) = FindBlackHoleSystem(Seed);
        NavigationTarget target = NavigationTarget.FromSystem(galaxyIndex, systemIndex, "Чёрная дыра");
        CreativeTransition transition = CreativeTransitionPlanner.Plan(Seed, target, 0, 0);
        Assert.True(transition.IsSupported);
        Assert.Equal(CreativeTransitionKind.System, transition.Kind);
        Assert.Equal(galaxyIndex, transition.GalaxyIndex);
        Assert.Equal(systemIndex, transition.SystemIndex);
    }

    [Fact]
    public void GalaxyNode_ArrivesAtDeterministicPortSystem()
    {
        var map = new UniverseMapModel(Seed);
        UniverseNode galaxy = map.GetGalaxy(24)!;
        NavigationTarget target = NavigationTarget.FromMapNode(galaxy);

        CreativeTransition first = CreativeTransitionPlanner.Plan(Seed, target, 0, 0);
        CreativeTransition second = CreativeTransitionPlanner.Plan(Seed, target, 0, 0);

        Assert.True(first.IsSupported);
        Assert.Equal(CreativeTransitionKind.Galaxy, first.Kind);
        Assert.Equal(24, first.GalaxyIndex);
        GalaxyData data = GalaxyGenerator.GenerateGalaxy(Seed, 24);
        Assert.InRange(first.SystemIndex, 0, data.StarCount - 1);
        Assert.False(string.IsNullOrWhiteSpace(first.SystemName));
        Assert.Equal(first.ArrivalText, second.ArrivalText);
        Assert.Contains("порт галактики 24", first.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public void ClusterAndGroupNodes_ArriveInsideTheirScope()
    {
        var map = new UniverseMapModel(Seed);
        UniverseNode cluster = map.GetChildren(map.Root)[0];
        CreativeTransition clusterTransition = CreativeTransitionPlanner.Plan(
            Seed,
            NavigationTarget.FromMapNode(cluster),
            -1,
            -1);
        Assert.True(clusterTransition.IsSupported);
        Assert.Equal(CreativeTransitionKind.Galaxy, clusterTransition.Kind);
        Assert.Equal(cluster.ClusterIndex, UniverseCosmology.ClusterIndexForGalaxy(clusterTransition.GalaxyIndex));

        UniverseNode group = map.GetChildren(cluster)[0];
        CreativeTransition groupTransition = CreativeTransitionPlanner.Plan(
            Seed,
            NavigationTarget.FromMapNode(group),
            -1,
            -1);
        Assert.True(groupTransition.IsSupported);
        Assert.Equal(group.GroupIndex, UniverseCosmology.GroupIndexForGalaxy(groupTransition.GalaxyIndex));
    }

    [Fact]
    public void PlanetInForeignSystem_ResolvesArrivalSystem()
    {
        NavigationTarget planet = NavigationTarget.FromPlanet(2, 7, 3, "Дальняя");
        CreativeTransition transition = CreativeTransitionPlanner.Plan(Seed, planet, 0, 0);
        Assert.True(transition.IsSupported);
        Assert.Equal(CreativeTransitionKind.System, transition.Kind);
        Assert.Equal(2, transition.GalaxyIndex);
        Assert.Equal(7, transition.SystemIndex);
    }

    [Fact]
    public void Attractor_WithNodeCoordinates_HasPortSystem()
    {
        var layer = new AttractorLayer(Seed);
        AttractorNode node = layer.FindBySigned(-100)!;
        NavigationTarget target = NavigationTarget.FromAttractor(node);

        CreativeTransition transition = CreativeTransitionPlanner.Plan(Seed, target, 0, 0);
        Assert.True(transition.IsSupported);
        Assert.Equal(CreativeTransitionKind.Attractor, transition.Kind);
        Assert.InRange(transition.GalaxyIndex, 0, UniverseMapConfig.GalaxyCount - 1);
        GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(Seed, transition.GalaxyIndex);
        Assert.InRange(transition.SystemIndex, 0, galaxy.StarCount - 1);
        Assert.Equal(target.AnchorKey, transition.AnchorKey);
        Assert.Contains("порт Аттрактора −100", transition.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public void AttractorIndexWithoutGeneratedNode_IsSupported_ButOutOfRangeIsNot()
    {
        CreativeTransition supported = CreativeTransitionPlanner.Plan(
            Seed,
            NavigationTarget.FromAttractorIndex(-7),
            0,
            0);
        Assert.True(supported.IsSupported);
        Assert.Equal(CreativeTransitionKind.Attractor, supported.Kind);
        Assert.Equal(AttractorSeamless.AnchorStableKey(-7), supported.AnchorKey);

        CreativeTransition rejected = CreativeTransitionPlanner.Plan(
            Seed,
            NavigationTarget.FromAttractorIndex(-300),
            0,
            0);
        Assert.False(rejected.IsSupported);
        Assert.Contains("−1…−256", rejected.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public void CoordinatesAtKnownSystem_ResolveNearestSystem()
    {
        var map = new UniverseMapModel(Seed);
        UniverseNode system = map.GetSystem(0, 3)!;
        NavigationTarget target = NavigationTarget.FromCoordinates(
            "Точка",
            system.PositionLy.X,
            system.PositionLy.Y,
            system.PositionLy.Z);

        CreativeTransition transition = CreativeTransitionPlanner.Plan(Seed, target, 0, 0);
        Assert.True(transition.IsSupported);
        Assert.Equal(CreativeTransitionKind.Coordinates, transition.Kind);
        Assert.Equal(0, transition.GalaxyIndex);
        Assert.Equal(3, transition.SystemIndex);
    }

    [Fact]
    public void CoordinatesFarOutside_StillResolveToSystem()
    {
        NavigationTarget target = NavigationTarget.FromCoordinates("Глушь", 4_000_000.0, 900_000.0, -3_500_000.0);
        CreativeTransition transition = CreativeTransitionPlanner.Plan(Seed, target, 0, 0);
        Assert.True(transition.IsSupported);
        Assert.InRange(transition.GalaxyIndex, 0, UniverseMapConfig.GalaxyCount - 1);
        Assert.True(transition.SystemIndex >= 0);
    }

    [Fact]
    public void NullTarget_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => CreativeTransitionPlanner.Plan(Seed, null!, 0, 0));
    }

    [Fact]
    public void SessionSaveState_KeepsCreativeArrivalSystem()
    {
        var map = new UniverseMapModel(Seed);
        var order = new MapTravelOrder
        {
            Target = NavigationTarget.FromMapNode(map.GetGalaxy(24)!),
            Capability = TravelCapabilityCatalog.Starter,
            GalaxyIndex = 0,
            SystemIndex = 0,
            Creative = true,
            WorldSeed = Seed,
        };
        TravelPlan plan = TravelPlanner.Plan(map, order);
        Assert.True(plan.HasArrivalSystem);

        var session = new NavigationSession(NavigationIntent.FromOrder(order, plan, "map"));
        string json = session.ToSaveState().ToJson();
        Assert.True(NavigationSession.TryRestore(json, out NavigationSession? restored, out _));
        Assert.NotNull(restored);
        Assert.Equal(plan.TransitionKind, restored!.Plan.TransitionKind);
        Assert.Equal(plan.ArrivalGalaxyIndex, restored.Plan.ArrivalGalaxyIndex);
        Assert.Equal(plan.ArrivalSystemIndex, restored.Plan.ArrivalSystemIndex);
        Assert.Equal(plan.ArrivalSystemName, restored.Plan.ArrivalSystemName);
    }

    [Fact]
    public void CreativePlan_ForGalaxyAndAttractor_IsFreeInstantWithArrival_AndIgnoresFuel()
    {
        var map = new UniverseMapModel(Seed);
        UniverseNode galaxy = map.GetGalaxy(24)!;
        TravelPlan galaxyPlan = TravelPlanner.Plan(map, new MapTravelOrder
        {
            Target = NavigationTarget.FromMapNode(galaxy),
            Capability = TravelCapabilityCatalog.Starter,
            GalaxyIndex = 0,
            SystemIndex = 0,
            CurrentFuel = 0.0,
            Creative = true,
        });
        Assert.True(galaxyPlan.IsFeasible, galaxyPlan.Message);
        Assert.True(galaxyPlan.IsCreative);
        Assert.Equal(0.0, galaxyPlan.FuelCost, 9);
        Assert.Equal(CreativeTransitionKind.Galaxy, galaxyPlan.TransitionKind);
        Assert.True(galaxyPlan.HasArrivalSystem);
        Assert.Equal(24, galaxyPlan.ArrivalGalaxyIndex);
        Assert.Contains("sandbox.teleport", galaxyPlan.Message, StringComparison.Ordinal);
        Assert.Contains("прибытие", galaxyPlan.Message, StringComparison.Ordinal);
        Assert.All(galaxyPlan.Steps, step => Assert.True(step.IsCreative));

        var layer = new AttractorLayer(Seed);
        AttractorNode attractor = layer.FindBySigned(-256)!;
        TravelPlan attractorPlan = TravelPlanner.Plan(map, new MapTravelOrder
        {
            Target = NavigationTarget.FromAttractor(attractor),
            Capability = TravelCapabilityCatalog.Starter,
            GalaxyIndex = 0,
            SystemIndex = 0,
            CurrentFuel = 0.0,
            Creative = true,
            AttractorNode = attractor,
        });
        Assert.True(attractorPlan.IsFeasible, attractorPlan.Message);
        Assert.Equal(CreativeTransitionKind.Attractor, attractorPlan.TransitionKind);
        Assert.True(attractorPlan.HasArrivalSystem);
        Assert.Equal(0.0, attractorPlan.FuelCost, 9);
        Assert.Equal("/tp attractor -256", attractorPlan.SandboxCommand);
    }

    [Fact]
    public void CreativePlan_Coordinates_IsFreeInstantWithArrival()
    {
        var map = new UniverseMapModel(Seed);
        NavigationTarget target = NavigationTarget.FromCoordinates("Прыжок", 12.0, -8.0, 3.0);
        TravelPlan plan = TravelPlanner.Plan(map, new MapTravelOrder
        {
            Target = target,
            Capability = TravelCapabilityCatalog.Starter,
            GalaxyIndex = 0,
            SystemIndex = 0,
            Creative = true,
        });
        Assert.True(plan.IsFeasible, plan.Message);
        Assert.Equal(CreativeTransitionKind.Coordinates, plan.TransitionKind);
        Assert.True(plan.HasArrivalSystem);
        Assert.Equal(0.0, plan.FuelCost, 9);
        Assert.Equal(0.0, plan.Risk, 9);
    }

    [Fact]
    public void CreativePlan_PlanetInForeignSystem_CarriesArrivalForLocalSelection()
    {
        var map = new UniverseMapModel(Seed);
        TravelPlan plan = TravelPlanner.Plan(map, new MapTravelOrder
        {
            Target = NavigationTarget.FromPlanet(2, 7, 1, "Цель"),
            Capability = TravelCapabilityCatalog.Starter,
            GalaxyIndex = 0,
            SystemIndex = 0,
            Creative = true,
        });
        Assert.True(plan.IsFeasible, plan.Message);
        Assert.Equal(2, plan.ArrivalGalaxyIndex);
        Assert.Equal(7, plan.ArrivalSystemIndex);
        Assert.True(plan.IsInstant);
        Assert.Contains("/tp planet 2 7 1", plan.SandboxCommand, StringComparison.Ordinal);
    }

    [Fact]
    public void CreativePlan_UnknownKindIndexes_StillDeniesClearly()
    {
        var map = new UniverseMapModel(Seed);
        TravelPlan outOfRange = TravelPlanner.Plan(map, new MapTravelOrder
        {
            Target = NavigationTarget.FromSystem(0, 99_999),
            Capability = TravelCapabilityCatalog.Starter,
            GalaxyIndex = 0,
            SystemIndex = 0,
            Creative = true,
        });
        Assert.False(outOfRange.IsFeasible);
        Assert.Equal(NavigationDenialReason.UnknownTarget, outOfRange.DenialReason);
        Assert.Contains("вне диапазона", outOfRange.Message, StringComparison.Ordinal);
    }

    private static (int GalaxyIndex, int SystemIndex) FindBlackHoleSystem(ulong worldSeed)
    {
        GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(worldSeed, 0);
        for (int i = 0; i < galaxy.StarCount; i++)
        {
            if (StarSystemGenerator.GenerateSystem(galaxy, i).Star == SpectralClass.BlackHole)
            {
                return (0, i);
            }
        }

        throw new InvalidOperationException("В тестовой галактике нет чёрной дыры — проверьте генератор.");
    }
}