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
/// Креатив без ограничений: перестановка в текущей системе вместо отказа «цель совпадает с текущим
/// положением», свободные координаты с системой прибытия, повторные переходы, чёрная дыра/Аттрактор
/// и активное действие в интерфейсе — всё бесплатно, мгновенно и без технологий.
/// </summary>
public sealed class CreativeFreeWarpTests
{
    private const ulong Seed = 0x51A7UL;

    [Fact]
    public void CurrentSystemNode_IsFreeReposition_NotSameLocationDenial()
    {
        var map = new UniverseMapModel(Seed);
        UniverseNode here = map.GetSystem(0, 0)!;
        NavigationTarget target = NavigationTarget.FromMapNode(here);

        TravelPlan plan = Warp(map, target, 0, 0);

        Assert.True(plan.IsFeasible, plan.Message);
        Assert.Equal(NavigationDenialReason.None, plan.DenialReason);
        Assert.False(plan.IsDenied);
        Assert.True(plan.IsCreative);
        Assert.True(plan.IsInstant);
        Assert.True(plan.IsReposition);
        Assert.Equal(CreativeTransitionKind.Local, plan.TransitionKind);
        Assert.Equal(0, plan.ArrivalGalaxyIndex);
        Assert.Equal(0, plan.ArrivalSystemIndex);
        Assert.Equal(0.0, plan.FuelCost, 9);
        Assert.Equal(0.0, plan.EtaSeconds, 9);
        Assert.Equal(0.0, plan.Risk, 9);
        Assert.Equal(0, plan.JumpCount);
        Assert.Single(plan.Steps);
        Assert.Equal(TravelStepKind.CreativeInstant, plan.Steps[0].Kind);
        Assert.True(plan.Steps[0].IsCreative);
        Assert.Contains("перестановка", plan.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("нельзя", plan.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("совпадает", plan.Message, StringComparison.Ordinal);
        Assert.Contains("перестановка", NavigationText.PlanSummary(plan), StringComparison.Ordinal);
    }

    [Fact]
    public void CurrentSystemByIndices_IsAlsoFreeReposition()
    {
        var map = new UniverseMapModel(Seed);
        NavigationTarget target = NavigationTarget.FromSystem(3, 2);

        TravelPlan plan = Warp(map, target, 3, 2);

        Assert.True(plan.IsFeasible, plan.Message);
        Assert.True(plan.IsReposition);
        Assert.Equal(3, plan.ArrivalGalaxyIndex);
        Assert.Equal(2, plan.ArrivalSystemIndex);
        Assert.True(NavigationActionRules.CanTravel(target, plan));
    }

    [Fact]
    public void LocalPlanetTarget_StaysLocalSelection_WithoutReposition()
    {
        var map = new UniverseMapModel(Seed);
        NavigationTarget planet = NavigationTarget.FromPlanet(0, 0, 2, "Локальная");

        TravelPlan plan = Warp(map, planet, 0, 0);

        Assert.True(plan.IsFeasible, plan.Message);
        Assert.False(plan.IsReposition);
        Assert.Equal(CreativeTransitionKind.Local, plan.TransitionKind);
        Assert.Equal(2, plan.Steps.Count);
        Assert.Equal(TravelStepKind.Align, plan.Steps[0].Kind);
        Assert.Equal(TravelStepKind.CreativeInstant, plan.Steps[1].Kind);
        Assert.Equal("/tp planet 0 0 2", plan.SandboxCommand);
        Assert.True(NavigationActionRules.CanTravel(planet, plan));
    }

    [Fact]
    public void FreeCoordinates_WarpToNearestSystem_WithoutFuelOrTech()
    {
        var map = new UniverseMapModel(Seed);
        NavigationTarget target = NavigationTarget.FromCoordinates("Прыжок", 12.0, -8.0, 3.0);

        TravelPlan plan = Warp(map, target, 0, 0, fuel: 0.0);

        Assert.True(plan.IsFeasible, plan.Message);
        Assert.True(plan.HasArrivalSystem);
        Assert.Equal(CreativeTransitionKind.Coordinates, plan.TransitionKind);
        Assert.InRange(plan.ArrivalGalaxyIndex, 0, UniverseMapConfig.GalaxyCount - 1);
        Assert.True(plan.ArrivalSystemIndex >= 0);
        Assert.Equal(0.0, plan.FuelCost, 9);
        Assert.Equal(0.0, plan.EtaSeconds, 9);
        Assert.Equal(0.0, plan.Risk, 9);
        Assert.Equal(1, plan.JumpCount);
        Assert.Equal(JumpTech.Standard, plan.RequiredTech);
        Assert.Contains(plan.Steps, step => step.Kind == TravelStepKind.CreativeJump);
        Assert.Contains(plan.Steps, step => step.Kind == TravelStepKind.CreativeInstant);
        Assert.True(NavigationActionRules.CanTravel(target, plan));
    }

    [Fact]
    public void CoordinatesInCurrentSystem_AreRepositionWithArrival()
    {
        var map = new UniverseMapModel(Seed);
        UniverseNode here = map.GetSystem(0, 0)!;
        NavigationTarget target = NavigationTarget.FromCoordinates(
            "Рядом",
            here.PositionLy.X,
            here.PositionLy.Y,
            here.PositionLy.Z);

        TravelPlan plan = Warp(map, target, 0, 0);

        Assert.True(plan.IsFeasible, plan.Message);
        Assert.True(plan.IsReposition);
        Assert.Equal(0, plan.ArrivalGalaxyIndex);
        Assert.Equal(0, plan.ArrivalSystemIndex);
        Assert.Equal(CreativeTransitionKind.Local, plan.TransitionKind);
        Assert.True(NavigationActionRules.CanTravel(target, plan));
    }

    [Fact]
    public void RepeatedWarps_AreIdentical_AndIdempotentAfterArrival()
    {
        var map = new UniverseMapModel(Seed);
        NavigationTarget target = NavigationTarget.FromMapNode(map.GetGalaxy(24)!);

        TravelPlan first = Warp(map, target, 0, 0);
        TravelPlan second = Warp(map, target, 0, 0);

        Assert.True(first.IsFeasible, first.Message);
        Assert.Equal(first.Message, second.Message);
        Assert.Equal(first.AnchorKey, second.AnchorKey);
        Assert.Equal(first.ArrivalGalaxyIndex, second.ArrivalGalaxyIndex);
        Assert.Equal(first.ArrivalSystemIndex, second.ArrivalSystemIndex);
        Assert.Equal(first.JumpCount, second.JumpCount);
        Assert.Equal(first.IsReposition, second.IsReposition);
        Assert.Equal(first.Steps.Count, second.Steps.Count);

        // Повторный переход уже из системы прибытия не отказывает: цель становится перестановкой.
        TravelPlan afterArrival = Warp(map, target, first.ArrivalGalaxyIndex, first.ArrivalSystemIndex);
        Assert.True(afterArrival.IsFeasible, afterArrival.Message);
        Assert.True(afterArrival.HasArrivalSystem);
        Assert.Equal(first.ArrivalGalaxyIndex, afterArrival.ArrivalGalaxyIndex);
        Assert.Equal(first.ArrivalSystemIndex, afterArrival.ArrivalSystemIndex);
        Assert.Equal(0, afterArrival.JumpCount);

        TravelPlan afterArrivalAgain = Warp(map, target, first.ArrivalGalaxyIndex, first.ArrivalSystemIndex);
        Assert.Equal(afterArrival.Message, afterArrivalAgain.Message);
        Assert.Equal(afterArrival.IsReposition, afterArrivalAgain.IsReposition);
    }

    [Fact]
    public void BlackHoleSystem_IsWarpable_Repeatedly()
    {
        var map = new UniverseMapModel(Seed);
        (int galaxyIndex, int systemIndex) = FindBlackHoleSystem(Seed);
        NavigationTarget target = NavigationTarget.FromSystem(galaxyIndex, systemIndex, "Чёрная дыра");

        TravelPlan plan = Warp(map, target, 0, 0);

        Assert.True(plan.IsFeasible, plan.Message);
        Assert.Equal(galaxyIndex, plan.ArrivalGalaxyIndex);
        Assert.Equal(systemIndex, plan.ArrivalSystemIndex);
        Assert.Equal(0.0, plan.FuelCost, 9);
        Assert.True(NavigationActionRules.CanTravel(target, plan));

        TravelPlan returnWarp = Warp(map, target, galaxyIndex, systemIndex);
        Assert.True(returnWarp.IsFeasible, returnWarp.Message);
        Assert.True(returnWarp.IsReposition);
        Assert.Equal(galaxyIndex, returnWarp.ArrivalGalaxyIndex);
        Assert.Equal(systemIndex, returnWarp.ArrivalSystemIndex);
    }

    [Fact]
    public void AttractorAndNegativeIndex_AreWarpable_WithoutArchitectGate()
    {
        var map = new UniverseMapModel(Seed);
        var layer = new AttractorLayer(Seed);
        AttractorNode node = layer.FindBySigned(-100)!;
        NavigationTarget target = NavigationTarget.FromAttractor(node);

        TravelPlan plan = Warp(map, target, 0, 0);

        Assert.True(plan.IsFeasible, plan.Message);
        Assert.Equal(CreativeTransitionKind.Attractor, plan.TransitionKind);
        Assert.True(plan.HasArrivalSystem);
        Assert.Equal("/tp attractor -100", plan.SandboxCommand);
        Assert.Equal(0.0, plan.FuelCost, 9);
        Assert.True(NavigationActionRules.CanTravel(target, plan));

        TravelPlan bare = Warp(map, NavigationTarget.FromAttractorIndex(-7), 0, 0);
        Assert.True(bare.IsFeasible, bare.Message);
        Assert.Equal(CreativeTransitionKind.Attractor, bare.TransitionKind);
        Assert.True(bare.HasArrivalSystem);

        TravelPlan returnWarp = Warp(map, target, plan.ArrivalGalaxyIndex, plan.ArrivalSystemIndex);
        Assert.True(returnWarp.IsFeasible, returnWarp.Message);
        Assert.Equal(plan.ArrivalGalaxyIndex, returnWarp.ArrivalGalaxyIndex);
        Assert.Equal(plan.ArrivalSystemIndex, returnWarp.ArrivalSystemIndex);
    }

    [Fact]
    public void EveryTargetKind_IsWarpableInCreative()
    {
        var map = new UniverseMapModel(Seed);
        UniverseNode cluster = map.GetChildren(map.Root)[0];
        UniverseNode group = map.GetChildren(cluster)[0];
        (int blackHoleGalaxy, int blackHoleSystem) = FindBlackHoleSystem(Seed);

        NavigationTarget[] targets =
        {
            NavigationTarget.FromMapNode(map.Root),
            NavigationTarget.FromMapNode(cluster),
            NavigationTarget.FromMapNode(group),
            NavigationTarget.FromMapNode(map.GetGalaxy(24)!),
            NavigationTarget.FromMapNode(map.GetSystem(24, 5)!),
            NavigationTarget.FromSystem(24, 5),
            NavigationTarget.FromSystem(blackHoleGalaxy, blackHoleSystem),
            NavigationTarget.FromPlanet(2, 7, 1, "Планета"),
            NavigationTarget.FromBody(2, 7, 0, "Тело"),
            NavigationTarget.FromStation(2, 7, "Станция"),
            NavigationTarget.FromAttractorIndex(-7),
            NavigationTarget.FromCoordinates("Точка", 12.0, -8.0, 3.0),
            NavigationTarget.FromMapNode(map.GetSystem(0, 0)!),
        };

        foreach (NavigationTarget target in targets)
        {
            TravelPlan plan = Warp(map, target, 0, 0);
            Assert.True(plan.IsFeasible, target.Kind + " «" + target.Name + "»: " + plan.Message);
            Assert.True(plan.IsInstant);
            Assert.True(plan.IsCreative);
            Assert.Equal(0.0, plan.FuelCost, 9);
            Assert.True(plan.HasArrivalSystem, target.Kind + " «" + target.Name + "» без системы прибытия");
            Assert.True(NavigationActionRules.CanTravel(target, plan), target.Kind + " «" + target.Name + "»: действие выключено");
        }
    }

    [Fact]
    public void UiActionRules_EnableCreativeWarp_AndKeepRealDenials()
    {
        var map = new UniverseMapModel(Seed);
        UniverseNode here = map.GetSystem(0, 0)!;
        NavigationTarget sameSystem = NavigationTarget.FromMapNode(here);
        TravelPlan reposition = Warp(map, sameSystem, 0, 0);

        Assert.True(NavigationActionRules.CanTravel(sameSystem, reposition));
        Assert.True(NavigationActionRules.CanTravelCreative(sameSystem, reposition, creativeMode: true));
        Assert.False(NavigationActionRules.CanTravelCreative(sameSystem, reposition, creativeMode: false));
        Assert.Equal("ПЕРЕСТАНОВКА СЮДА  [Enter]", NavigationActionRules.ActionLabel(reposition));

        Assert.False(NavigationActionRules.CanTravel(NavigationTarget.None, reposition));
        Assert.False(NavigationActionRules.CanTravel(sameSystem, null));
        Assert.False(NavigationActionRules.CanTravel(null, reposition));

        // Настоящая ошибка (системы с таким индексом нет) остаётся отказом и выключает действие.
        NavigationTarget invalid = NavigationTarget.FromSystem(0, 99_999);
        TravelPlan denied = Warp(map, invalid, 0, 0);
        Assert.False(denied.IsFeasible);
        Assert.Equal(NavigationDenialReason.UnknownTarget, denied.DenialReason);
        Assert.Contains("вне диапазона", denied.Message, StringComparison.Ordinal);
        Assert.False(NavigationActionRules.CanTravel(invalid, denied));
    }

    [Fact]
    public void SaveState_KeepsCreativeReposition()
    {
        var map = new UniverseMapModel(Seed);
        var order = new MapTravelOrder
        {
            Target = NavigationTarget.FromMapNode(map.GetSystem(0, 0)!),
            Capability = TravelCapabilityCatalog.Starter,
            GalaxyIndex = 0,
            SystemIndex = 0,
            Creative = true,
            WorldSeed = Seed,
        };
        TravelPlan plan = TravelPlanner.Plan(map, order);
        Assert.True(plan.IsReposition);

        var session = new NavigationSession(NavigationIntent.FromOrder(order, plan, "map"));
        string json = session.ToSaveState().ToJson();
        Assert.True(NavigationSession.TryRestore(json, out NavigationSession? restored, out string error), error);
        Assert.NotNull(restored);
        Assert.True(restored!.Plan.IsReposition);
        Assert.Equal(plan.ArrivalGalaxyIndex, restored.Plan.ArrivalGalaxyIndex);
        Assert.Equal(plan.ArrivalSystemIndex, restored.Plan.ArrivalSystemIndex);
    }

    [Fact]
    public void CreativeRepositionText_IsCultureIndependent()
    {
        var map = new UniverseMapModel(Seed);
        NavigationTarget target = NavigationTarget.FromMapNode(map.GetSystem(0, 0)!);
        System.Globalization.CultureInfo previous = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("ru-RU");
            TravelPlan first = Warp(map, target, 0, 0);
            System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("en-US");
            TravelPlan second = Warp(map, target, 0, 0);
            Assert.Equal(first.Message, second.Message);
            Assert.Equal(first.Steps[0].Detail, second.Steps[0].Detail);
            Assert.Equal(first.AnchorKey, second.AnchorKey);
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = previous;
        }
    }

    private static TravelPlan Warp(
        UniverseMapModel map,
        NavigationTarget target,
        int galaxyIndex,
        int systemIndex,
        double fuel = double.NaN)
        => TravelPlanner.Plan(map, new MapTravelOrder
        {
            Target = target,
            Capability = TravelCapabilityCatalog.Starter,
            GalaxyIndex = galaxyIndex,
            SystemIndex = systemIndex,
            CurrentFuel = fuel,
            Creative = true,
            WorldSeed = Seed,
        });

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