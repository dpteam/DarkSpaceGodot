using System;
using DarkSpace.Core.CharacterCreation;
using DarkSpace.Core.Data;
using DarkSpace.Core.Generation;
using DarkSpace.Core.Navigation;
using DarkSpace.Core.Network;
using DarkSpace.Core.Network.Net;
using DarkSpace.Core.Professions;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.UniverseMap;
using Xunit;
using NavigationTargetKind = DarkSpace.Core.Navigation.NavigationTargetKind;
using UniverseMapModel = DarkSpace.Core.UniverseMap.UniverseMap;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Регрессионные тесты контекста навигации: фактический креативный режим по плану старта,
/// разрешение локальных целей текущей системы (включая узел текущей системы) и смена системы
/// с немедленной публикацией снимка.
/// </summary>
public sealed class NavigationContextTests
{
    private const ulong Seed = 0x51A7UL;

    private static NewGameStartPlan StartPlan(NewGameMode mode)
        => CharacterCreationService.BuildStartPlan(
            new NewGameSetup
            {
                Nickname = "Тест",
                Profession = ProfessionKind.Pilot,
                Mode = mode,
            },
            Seed);

    [Fact]
    public void CreativeMode_UsesActualStartPlans_NotNavigationSessionPlan()
    {
        NewGameStartPlan normal = StartPlan(NewGameMode.Default);
        NewGameStartPlan creative = StartPlan(NewGameMode.Creative);

        Assert.False(NavigationContextRules.ResolveCreativeMode(null, null));
        Assert.False(NavigationContextRules.ResolveCreativeMode(normal, normal));
        Assert.False(NavigationContextRules.ResolveCreativeMode(normal, null));
        Assert.False(NavigationContextRules.ResolveCreativeMode(null, normal));
        Assert.True(NavigationContextRules.ResolveCreativeMode(creative, null));
        Assert.True(NavigationContextRules.ResolveCreativeMode(null, creative));
        Assert.True(NavigationContextRules.ResolveCreativeMode(creative, normal));
        Assert.True(NavigationContextRules.ResolveCreativeMode(normal, creative));
        Assert.True(NavigationContextRules.ResolveCreativeMode(creative, creative));
    }

    [Fact]
    public void CurrentSystemNode_ResolvesToStation_WhenStationExists()
    {
        var map = new UniverseMapModel(Seed);
        UniverseNode system = map.GetSystem(2, 3)!;
        var current = new NavigationCurrentSystem(2, 3, system.Name, BodyCount: 4, HasStation: true, StationName: "Ковчег", FirstBodyName: "Планета-1");
        var target = NavigationTarget.FromMapNode(system);

        Assert.True(NavigationContextRules.IsLocalTarget(target, current, system.Id));
        NavigationLocalResolution local = NavigationContextRules.ResolveLocalTarget(target, current, system.Id);

        Assert.True(local.IsLocal);
        Assert.True(local.IsCurrentSystemNode);
        Assert.True(local.HasConcreteTarget);
        Assert.True(local.IsStation);
        Assert.Equal(WorldSimulation.StationTargetIndex, local.TargetIndex);
        Assert.Equal(NavigationTargetKind.Station, local.Target.Kind);
        Assert.Equal(2, local.Target.GalaxyIndex);
        Assert.Equal(3, local.Target.SystemIndex);
        Assert.Contains("Ковчег", local.Target.Name, StringComparison.Ordinal);
        Assert.Contains("/tp station 2 3", CreativeTravel.BuildSandboxCommand(local.Target), StringComparison.Ordinal);
    }

    [Fact]
    public void CurrentSystemNode_ResolvesToFirstBody_WhenNoStation()
    {
        var map = new UniverseMapModel(Seed);
        NavigationTarget system = NavigationTarget.FromSystem(4, 5, "Система-5");
        var current = new NavigationCurrentSystem(4, 5, "Система-5", BodyCount: 3, HasStation: false, FirstBodyName: "Пыль-1");
        string nodeId = NavigationTarget.SystemNodeId(4, 5);

        Assert.True(NavigationContextRules.IsLocalTarget(system, current, nodeId));
        NavigationLocalResolution local = NavigationContextRules.ResolveLocalTarget(system, current, nodeId);

        Assert.True(local.IsLocal);
        Assert.True(local.IsCurrentSystemNode);
        Assert.True(local.HasConcreteTarget);
        Assert.False(local.IsStation);
        Assert.Equal(0, local.TargetIndex);
        Assert.Equal(NavigationTargetKind.Planet, local.Target.Kind);
        Assert.Equal(0, local.Target.BodyIndex);
        Assert.Contains("Пыль-1", local.Target.Name, StringComparison.Ordinal);
    }

    [Fact]
    public void LocalPlanetBodyStation_ResolveToSimulationTargetIndexes()
    {
        var current = new NavigationCurrentSystem(1, 2, "Дом", BodyCount: 5, HasStation: true, StationName: "Орбита", FirstBodyName: "Планета-1");

        NavigationLocalResolution planet = NavigationContextRules.ResolveLocalTarget(
            NavigationTarget.FromPlanet(1, 2, 3, "Марс"),
            current);
        Assert.True(planet.IsLocal);
        Assert.False(planet.IsCurrentSystemNode);
        Assert.True(planet.HasConcreteTarget);
        Assert.Equal(3, planet.TargetIndex);
        Assert.Equal(NavigationTargetKind.Planet, planet.Target.Kind);

        NavigationLocalResolution body = NavigationContextRules.ResolveLocalTarget(
            NavigationTarget.FromBody(1, 2, 4, "Луна"),
            current);
        Assert.True(body.IsLocal);
        Assert.Equal(4, body.TargetIndex);
        Assert.Equal(NavigationTargetKind.Body, body.Target.Kind);

        NavigationLocalResolution station = NavigationContextRules.ResolveLocalTarget(
            NavigationTarget.FromStation(1, 2, "Орбита"),
            current);
        Assert.True(station.IsLocal);
        Assert.True(station.IsStation);
        Assert.Equal(WorldSimulation.StationTargetIndex, station.TargetIndex);
    }

    [Fact]
    public void LocalTarget_WithoutMatchingBodyOrStation_UsesSafeFallback()
    {
        var withStation = new NavigationCurrentSystem(1, 2, "Дом", BodyCount: 2, HasStation: true, StationName: "Орбита", FirstBodyName: "Планета-1");
        NavigationLocalResolution badBody = NavigationContextRules.ResolveLocalTarget(
            NavigationTarget.FromPlanet(1, 2, 99, "Нет-такой"),
            withStation);
        Assert.True(badBody.IsLocal);
        Assert.True(badBody.IsStation);
        Assert.Equal(WorldSimulation.StationTargetIndex, badBody.TargetIndex);

        var noStation = new NavigationCurrentSystem(1, 2, "Дом", BodyCount: 2, HasStation: false, FirstBodyName: "Планета-1");
        NavigationLocalResolution noStationTarget = NavigationContextRules.ResolveLocalTarget(
            NavigationTarget.FromStation(1, 2, "Нет-станции"),
            noStation);
        Assert.True(noStationTarget.IsLocal);
        Assert.False(noStationTarget.IsStation);
        Assert.Equal(0, noStationTarget.TargetIndex);
        Assert.Equal(NavigationTargetKind.Planet, noStationTarget.Target.Kind);

        var empty = new NavigationCurrentSystem(1, 2, "Пусто", BodyCount: 0, HasStation: false);
        NavigationLocalResolution none = NavigationContextRules.ResolveLocalTarget(
            NavigationTarget.FromMapNode(new UniverseMapModel(Seed).GetSystem(1, 2)!),
            empty,
            NavigationTarget.SystemNodeId(1, 2));
        Assert.True(none.IsLocal);
        Assert.True(none.IsCurrentSystemNode);
        Assert.False(none.HasConcreteTarget);
        Assert.Equal(NavigationContextRules.NoTargetIndex, none.TargetIndex);
    }

    [Fact]
    public void ForeignTargets_AreNotLocal_AndResolveToTargetSystem()
    {
        var map = new UniverseMapModel(Seed);
        UniverseNode home = map.GetSystem(0, 0)!;
        UniverseNode other = map.GetSystem(0, 1)!;
        var current = new NavigationCurrentSystem(0, 0, home.Name, BodyCount: 2, HasStation: false, FirstBodyName: "Планета-1");

        var otherNode = NavigationTarget.FromMapNode(other);
        Assert.False(NavigationContextRules.IsLocalTarget(otherNode, current, home.Id));
        NavigationLocalResolution resolution = NavigationContextRules.ResolveLocalTarget(otherNode, current, home.Id);
        Assert.False(resolution.IsLocal);
        Assert.False(resolution.HasConcreteTarget);
        Assert.Equal(otherNode, resolution.Target);
        Assert.True(NavigationContextRules.TryResolveTargetSystem(otherNode, out int galaxy, out int system));
        Assert.Equal(0, galaxy);
        Assert.Equal(1, system);
        Assert.True(NavigationContextRules.IsCrossSystemTarget(otherNode, 0, 0));

        var planet = NavigationTarget.FromPlanet(2, 7, 1, "Далеко");
        Assert.False(NavigationContextRules.IsLocalTarget(planet, current));
        Assert.True(NavigationContextRules.TryResolveTargetSystem(planet, out galaxy, out system));
        Assert.Equal(2, galaxy);
        Assert.Equal(7, system);
        Assert.False(NavigationContextRules.IsCrossSystemTarget(planet, 2, 7));

        Assert.False(NavigationContextRules.TryResolveTargetSystem(NavigationTarget.FromAttractorIndex(-5), out _, out _));
        Assert.False(NavigationContextRules.TryResolveTargetSystem(NavigationTarget.FromCoordinates("Точка", 1, 2, 3), out _, out _));
    }

    [Fact]
    public void ResolvedCurrentSystemTarget_IsAcceptedByPlanner_WhenRawNodeWasSameLocation()
    {
        var map = new UniverseMapModel(Seed);
        UniverseNode system = map.GetSystem(0, 0)!;
        var current = new NavigationCurrentSystem(0, 0, system.Name, BodyCount: 2, HasStation: true, StationName: "Станция-0", FirstBodyName: "Планета-1");
        NavigationTarget raw = NavigationTarget.FromMapNode(system);
        TravelPlan rawPlan = TravelPlanner.Plan(map, new MapTravelOrder
        {
            Target = raw,
            Capability = TravelCapabilityCatalog.Starter,
            ShipNodeId = system.Id,
            GalaxyIndex = 0,
            SystemIndex = 0,
        });
        Assert.Equal(NavigationDenialReason.SameLocation, rawPlan.DenialReason);

        NavigationLocalResolution local = NavigationContextRules.ResolveLocalTarget(raw, current, system.Id);
        Assert.True(local.HasConcreteTarget);
        TravelPlan plan = TravelPlanner.Plan(map, new MapTravelOrder
        {
            Target = local.Target,
            Capability = TravelCapabilityCatalog.Starter,
            ShipNodeId = system.Id,
            GalaxyIndex = 0,
            SystemIndex = 0,
        });
        Assert.True(plan.IsFeasible, plan.Message);
        Assert.Equal(3, plan.Steps.Count);
        Assert.Equal(TravelStepKind.Dock, plan.Steps[^1].Kind);

        TravelPlan creative = TravelPlanner.Plan(map, new MapTravelOrder
        {
            Target = local.Target,
            Capability = TravelCapabilityCatalog.Starter,
            ShipNodeId = system.Id,
            GalaxyIndex = 0,
            SystemIndex = 0,
            Creative = true,
        });
        Assert.True(creative.IsFeasible, creative.Message);
        Assert.True(creative.IsCreative);
        Assert.Equal(2, creative.Steps.Count);
        Assert.Equal(TravelStepKind.Align, creative.Steps[0].Kind);
        Assert.Equal(TravelStepKind.CreativeInstant, creative.Steps[1].Kind);
    }

    [Fact]
    public void GameServer_SetCurrentSystem_PublishesNewSnapshotImmediately()
    {
        GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(Seed, 0);
        int targetSystem = Math.Min(1, galaxy.StarCount - 1);
        var server = new GameServer(Seed);
        LoopbackTransport.CreatePair(out LoopbackTransport clientEnd, out LoopbackTransport serverEnd);
        var client = new GameClient(clientEnd);
        server.AddConnection(1, serverEnd);
        long tickBefore = client.Latest!.Tick;

        server.SetCurrentSystem(0, targetSystem);

        Assert.NotNull(client.Latest);
        Assert.Equal(0, client.Latest!.GalaxyIndex);
        Assert.Equal(targetSystem, client.Latest.SystemIndex);
        Assert.Equal(tickBefore, client.Latest.Tick);
        Assert.Equal(-1, client.Latest.TargetBodyIndex);
    }

    [Fact]
    public void RoomHost_SetCurrentSystem_UpdatesLatestSnapshotWithoutAdvancingTick()
    {
        GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(Seed, 0);
        int targetSystem = Math.Min(1, galaxy.StarCount - 1);
        using var host = new RoomHost(Seed);
        Assert.True(host.StartGame());
        long tickBefore = host.LatestSnapshot!.Tick;

        host.SetCurrentSystem(0, targetSystem);

        Assert.NotNull(host.LatestSnapshot);
        Assert.Equal(0, host.LatestSnapshot!.GalaxyIndex);
        Assert.Equal(targetSystem, host.LatestSnapshot.SystemIndex);
        Assert.Equal(tickBefore, host.LatestSnapshot.Tick);
        Assert.False(host.LatestSnapshot.DockedStation);
    }
}
