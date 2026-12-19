using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using DarkSpace.Core.Station.Mega;
using DarkSpace.Core.Station.Nav;
using DarkSpace.Core.StationGen;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Навигация по станции: маршруты между палубами и комнатами, поиск службы/NPC/комнаты,
/// вызов лифта, детерминизм, отсутствие тупиков и waypoint-маршрут по реальной геометрии.
/// </summary>
public class StationNavigatorTests
{
    private const ulong BaseWorld = 0x51A7UL;

    private static MegaStationPlan Generate(int i, MegaStationTier tier = MegaStationTier.Grand)
    {
        ulong world = BaseWorld + ((ulong)i * 7919UL);
        return MegaStationGenerator.Generate(new MegaStationRequest
        {
            WorldSeed = world,
            GalaxyIndex = i % 4,
            SystemIndex = (i * 13) % 4096,
            StationIndex = i % 7,
            Tier = tier,
        });
    }

    private static string RouteFingerprint(StationRoutePlan plan)
    {
        var sb = new StringBuilder(256);
        sb.Append(plan.FromRoomId).Append('>').Append(plan.ToRoomId).Append('|')
            .Append(plan.Found).Append('|').Append(plan.DeckChanges).Append('|')
            .Append(plan.Meters.ToString("0.###", CultureInfo.InvariantCulture)).Append('|');
        foreach (int roomId in plan.RoomIds)
        {
            sb.Append(roomId).Append(',');
        }

        sb.Append('|');
        foreach (StationNavStep step in plan.Steps)
        {
            sb.Append(step.Kind).Append(':').Append(step.RoomId).Append(':').Append(step.LiftIndex).Append(',');
        }

        return sb.ToString();
    }

    private static string SearchFingerprint(IReadOnlyList<StationSearchHit> hits)
    {
        var sb = new StringBuilder(256);
        foreach (StationSearchHit hit in hits)
        {
            sb.Append(hit.RoomId).Append('/').Append(hit.Kind).Append('/').Append(hit.LiftIndex)
                .Append('/').Append(hit.Score).Append(';');
        }

        return sb.ToString();
    }

    [Fact]
    public void Navigator_RoutesAreDeterministicAndFollowRealConnections()
    {
        MegaStationPlan plan = Generate(301);
        StationNavigator first = StationNavigator.Create(plan);
        StationNavigator second = StationNavigator.Create(plan);
        int target = plan.Rooms.Count - 1;
        while (target > 0 && !first.IsRoomVisible(target))
        {
            target--;
        }

        StationRoutePlan a = first.PlanRoute(plan.EntryRoomId, target);
        StationRoutePlan b = second.PlanRoute(plan.EntryRoomId, target);

        Assert.True(a.Found, "Должен существовать маршрут из дока в последнюю комнату.");
        Assert.Equal(RouteFingerprint(a), RouteFingerprint(b));
        Assert.Equal(a.RoomIds[0], plan.EntryRoomId);
        Assert.Equal(a.RoomIds[^1], target);

        for (int i = 1; i < a.RoomIds.Count; i++)
        {
            bool connected = plan.Connections.Any(c =>
                (c.RoomAId == a.RoomIds[i - 1] && c.RoomBId == a.RoomIds[i])
                || (c.RoomAId == a.RoomIds[i] && c.RoomBId == a.RoomIds[i - 1]));
            Assert.True(connected, $"Шаг маршрута {a.RoomIds[i - 1]} → {a.RoomIds[i]} должен быть реальной связью.");
        }
    }

    [Fact]
    public void Navigator_CrossDeckRoutesUseRealLiftsWithMatchingStepCount()
    {
        MegaStationPlan plan = Generate(302);
        StationNavigator navigator = StationNavigator.Create(plan);
        int entryDeck = plan.Rooms[plan.EntryRoomId].DeckIndex;

        int farRoomId = -1;
        int farDeck = -1;
        for (int i = 0; i < plan.Rooms.Count; i++)
        {
            StationRoom room = plan.Rooms[i];
            if (!room.IsSecret && room.DeckIndex > farDeck)
            {
                farDeck = room.DeckIndex;
                farRoomId = room.Id;
            }
        }

        Assert.True(farRoomId >= 0 && farDeck > entryDeck, "Станция Grand должна иметь комнаты выше дока.");

        StationRoutePlan route = navigator.PlanRoute(plan.EntryRoomId, farRoomId);
        Assert.True(route.Found);
        Assert.True(route.DeckChanges > 0, "Маршрут между палубами обязан иметь смену палубы.");
        Assert.Equal(route.DeckChanges, route.LiftIndexes.Count);

        foreach (int liftIndex in route.LiftIndexes)
        {
            Assert.InRange(liftIndex, 0, navigator.Lifts.Count - 1);
            StationLiftSpec lift = navigator.Lifts[liftIndex];
            Assert.True(lift.DeckA != lift.DeckB, "Связь лифта обязана соединять разные палубы.");
            StationConnection? connection = plan.Connections.FirstOrDefault(c => c.Id == int.Parse(
                lift.LiftId.Substring("lift:".Length),
                CultureInfo.InvariantCulture));
            Assert.NotNull(connection);
            Assert.True(connection!.IsVertical);
        }

        // Шаги смены палубы совпадают с реальными лифтами маршрута и стоят в порядке прохода.
        StationNavStep[] liftSteps = route.Steps.Where(step => step.Kind == StationNavStepKind.Lift).ToArray();
        Assert.Equal(route.LiftIndexes.Count, liftSteps.Length);
        for (int i = 0; i < liftSteps.Length; i++)
        {
            Assert.Equal(route.LiftIndexes[i], liftSteps[i].LiftIndex);
        }

        Assert.Contains("см. палуб", route.Summary, StringComparison.Ordinal);
    }

    [Fact]
    public void Navigator_EveryPublicRoomIsReachableAndHasNoDeadEnds()
    {
        for (int i = 303; i < 308; i++)
        {
            MegaStationPlan plan = Generate(i);
            StationNavigator navigator = StationNavigator.Create(plan);

            List<string> issues = navigator.FindNavigationIssues();
            Assert.True(issues.Count == 0, $"Станция {i}: {string.Join("; ", issues)}");

            for (int roomId = 0; roomId < plan.Rooms.Count; roomId++)
            {
                if (!navigator.IsRoomVisible(roomId))
                {
                    continue;
                }

                StationRoutePlan route = navigator.PlanRoute(plan.EntryRoomId, roomId);
                Assert.True(route.Found, $"Станция {i}: нет маршрута из дока в комнату {roomId}.");
            }
        }
    }

    [Fact]
    public void Navigator_SearchFindsServiceRoomCodeAndNpcDeterministically()
    {
        MegaStationPlan plan = Generate(309);
        StationNavigator navigator = StationNavigator.Create(plan);

        StationRoom bar = plan.Rooms.First(room =>
            !room.IsSecret
            && room.Service == StationServiceKind.Food
            && room.Name.IndexOf("бар", System.StringComparison.OrdinalIgnoreCase) >= 0);
        IReadOnlyList<StationSearchHit> byService = navigator.Search("бар", 4);
        Assert.NotEmpty(byService);
        Assert.Contains(byService, hit => hit.RoomId == bar.Id);

        IReadOnlyList<StationSearchHit> byCode = navigator.Search(bar.Code.ToLowerInvariant(), 4);
        Assert.NotEmpty(byCode);
        Assert.Equal(bar.Id, byCode[0].RoomId);
        Assert.Equal(StationNavHitKind.Room, byCode[0].Kind);

        string again = SearchFingerprint(navigator.Search("бар", 4));
        Assert.Equal(again, SearchFingerprint(navigator.Search("БАР", 4)));

        StationRoom? npcRoom = plan.Rooms.FirstOrDefault(room =>
            !room.IsSecret && room.Slots.Any(slot => slot.Kind == SlotKind.Npc));
        if (npcRoom is not null)
        {
            StationSlot slot = npcRoom.Slots.First(s => s.Kind == SlotKind.Npc);
            IReadOnlyList<StationSearchHit> byNpc = navigator.Search(slot.Label, 6);
            Assert.Contains(byNpc, hit => hit.RoomId == npcRoom.Id && hit.Kind == StationNavHitKind.Npc);
        }

        Assert.Empty(navigator.Search("  ", 4));
        Assert.Empty(navigator.Search("нет-такой-службы", 4));
        Assert.All(navigator.Search("палуба", 3), hit => Assert.True(navigator.IsRoomVisible(hit.RoomId)));
    }

    [Fact]
    public void Navigator_FindServiceReturnsNearestRoomAndHintIsStable()
    {
        MegaStationPlan plan = Generate(310);
        StationNavigator navigator = StationNavigator.Create(plan);

        StationSearchHit? medical = navigator.FindService(StationServiceKind.Medical, plan.EntryRoomId);
        Assert.NotNull(medical);
        StationRoom room = plan.Rooms[medical!.RoomId];
        Assert.True(room.HasService(StationServiceKind.Medical));

        StationRoutePlan route = navigator.PlanRoute(plan.EntryRoomId, medical.RoomId);
        Assert.True(route.Found);

        string hint = navigator.HintLine(route, plan.EntryRoomId, "МЕДБЛОК");
        Assert.Contains("МЕДБЛОК", hint, StringComparison.Ordinal);
        Assert.Equal(hint, navigator.HintLine(route, plan.EntryRoomId, "МЕДБЛОК"));

        StationRoutePlan sameRoom = navigator.PlanRoute(plan.EntryRoomId, plan.EntryRoomId);
        Assert.True(sameRoom.Found);
        Assert.Single(sameRoom.RoomIds);
        Assert.Null(navigator.NextStep(sameRoom, plan.EntryRoomId));
        Assert.Contains("ВЫ НА МЕСТЕ", navigator.HintLine(sameRoom, plan.EntryRoomId, null), StringComparison.Ordinal);
    }

    [Fact]
    public void Navigator_InvalidRoomsAndSecretsAreHiddenByDefault()
    {
        MegaStationPlan plan = Generate(311);
        StationNavigator navigator = StationNavigator.Create(plan);

        Assert.False(navigator.PlanRoute(-1, plan.EntryRoomId).Found);
        Assert.False(navigator.PlanRoute(plan.EntryRoomId, plan.Rooms.Count + 5).Found);
        Assert.False(navigator.IsRoomVisible(-3));

        for (int i = 0; i < plan.Rooms.Count; i++)
        {
            if (plan.Rooms[i].IsSecret)
            {
                Assert.False(navigator.IsRoomVisible(i), "Скрытая комната не должна быть целью без исследования.");
            }
        }

        StationNavigator withSecrets = StationNavigator.Create(plan, includeSecrets: true);
        Assert.True(withSecrets.Lifts.Count >= navigator.Lifts.Count);
    }

    [Fact]
    public void LiftDirector_CallRideAndDwellAreDeterministic()
    {
        MegaStationPlan plan = Generate(312);
        StationNavigator navigator = StationNavigator.Create(plan);
        StationLiftSpec lift = navigator.Lifts.First(spec => spec.DeckA != spec.DeckB);
        StationLiftDirector director = StationLiftDirector.Create(navigator.Lifts);

        StationLiftState idle = director.GetState(lift.Index);
        Assert.Equal(StationLiftPhase.Idle, idle.Phase);
        Assert.Equal(lift.DeckA, idle.CabinDeck);

        Assert.False(director.Call(-1, lift.DeckA));
        Assert.False(director.Call(lift.Index, 999));
        Assert.True(director.Call(lift.Index, lift.DeckB));

        StationLiftState toCall = director.GetState(lift.Index);
        Assert.Equal(StationLiftPhase.ToCall, toCall.Phase);
        Assert.Equal(lift.DeckB, toCall.TargetDeck);
        Assert.False(toCall.CanBoard);

        director.Advance(StationLiftDirector.TravelMilliseconds(lift.DeckA, lift.DeckB) + StationLiftDirector.DoorTransitionMilliseconds);
        StationLiftState arrived = director.GetState(lift.Index);
        Assert.Equal(StationLiftPhase.DoorsOpen, arrived.Phase);
        Assert.Equal(lift.DeckB, arrived.CabinDeck);
        Assert.True(arrived.CanBoard);

        Assert.True(director.Board(lift.Index, lift.DeckA));
        Assert.Equal(StationLiftPhase.ToTarget, director.GetState(lift.Index).Phase);
        director.Advance(StationLiftDirector.TravelMilliseconds(lift.DeckA, lift.DeckB) + StationLiftDirector.DoorTransitionMilliseconds);
        StationLiftState back = director.GetState(lift.Index);
        Assert.Equal(StationLiftPhase.DoorsOpen, back.Phase);
        Assert.Equal(lift.DeckA, back.CabinDeck);

        // Стоянка заканчивается детерминированно и кабина снова свободна.
        director.Advance(StationLiftDirector.DoorDwellMilliseconds);
        Assert.Equal(StationLiftPhase.Idle, director.GetState(lift.Index).Phase);

        StationLiftDirector copy = StationLiftDirector.Create(navigator.Lifts);
        copy.Call(lift.Index, lift.DeckB);
        copy.Advance(999);
        Assert.Equal(director.GetState(lift.Index).StatusLine.Length > 0, copy.GetState(lift.Index).StatusLine.Length > 0);
        Assert.Contains("кабина", copy.GetState(lift.Index).StatusLine, StringComparison.Ordinal);
    }

    [Fact]
    public void LiftDirector_CallAtCurrentDeckOpensDoorsWithoutTravel()
    {
        MegaStationPlan plan = Generate(313);
        StationNavigator navigator = StationNavigator.Create(plan);
        StationLiftSpec lift = navigator.Lifts[0];
        StationLiftDirector director = StationLiftDirector.Create(navigator.Lifts);

        Assert.True(director.Call(lift.Index, lift.DeckA));
        StationLiftState state = director.GetState(lift.Index);
        Assert.Equal(StationLiftPhase.DoorsOpen, state.Phase);
        Assert.True(state.CanBoard);
        Assert.False(director.Board(lift.Index, lift.DeckA) && state.CabinDeck != lift.DeckA);
    }

    [Fact]
    public void HubWaypoints_FollowRealSchemeAndPickNextPoint()
    {
        MegaStationPlan plan = Generate(314);
        MegaHubLayout pockets = MegaHubLayoutBuilder.Build(plan);
        MegaHubDistrictPlan district = MegaHubDistrictBuilder.Build(plan);
        HubAsBuiltScheme scheme = HubAsBuiltSchemeBuilder.Build(plan, pockets, district);
        string target = scheme.Areas[^1].AreaId;

        IReadOnlyList<StationHubWaypoint> route = StationHubWaypoints.Build(scheme, scheme.EntryAreaId, target);
        Assert.True(route.Count > 1);
        Assert.Equal(scheme.EntryAreaId, route[0].AreaId);
        Assert.Equal(target, route[^1].AreaId);
        Assert.Equal(0f, route[0].DistanceMeters);

        float previous = -1f;
        foreach (StationHubWaypoint point in route)
        {
            Assert.True(point.DistanceMeters >= previous, "Расстояние waypoint обязано расти.");
            Assert.True(point.Y > 0f, "Маркер ставится над полом зоны.");
            previous = point.DistanceMeters;
        }

        StationHubWaypoint first = route[0];
        StationHubWaypoint? next = StationHubWaypoints.Next(route, first.X, first.Z, first.Level);
        Assert.NotNull(next);
        Assert.Equal(route[1].AreaId, next!.AreaId);

        // Вне маршрута выбирается ближайшая точка своего яруса.
        StationHubWaypoint? nearest = StationHubWaypoints.Next(route, route[^1].X, route[^1].Z, route[^1].Level);
        Assert.NotNull(nearest);

        Assert.Equal("ВОСТОК", StationHubWaypoints.DirectionLabel(0f, 0f, 3f, 1f));
        Assert.Equal("ЗАПАД", StationHubWaypoints.DirectionLabel(0f, 0f, -3f, 1f));
        Assert.Equal("ЮГ", StationHubWaypoints.DirectionLabel(0f, 0f, 0.5f, 2f));
        Assert.Equal("СЕВЕР", StationHubWaypoints.DirectionLabel(0f, 0f, 0.5f, -2f));
        Assert.Equal("•", StationHubWaypoints.DirectionLabel(0f, 0f, 0.1f, 0.1f));
    }

    [Fact]
    public void HubWaypoints_BuildReturnsEmptyForUnknownAreas()
    {
        MegaStationPlan plan = Generate(315);
        HubAsBuiltScheme scheme = HubAsBuiltSchemeBuilder.Build(
            plan,
            MegaHubLayoutBuilder.Build(plan),
            MegaHubDistrictBuilder.Build(plan));

        Assert.Empty(StationHubWaypoints.Build(scheme, "no-such-area", scheme.EntryAreaId));
        Assert.Empty(StationHubWaypoints.Build(scheme, scheme.EntryAreaId, "no-such-area"));
        Assert.Null(StationHubWaypoints.Next(Array.Empty<StationHubWaypoint>(), 0f, 0f, 0));
    }
}