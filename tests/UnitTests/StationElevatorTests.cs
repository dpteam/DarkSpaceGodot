using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using DarkSpace.Core.Station.Elevator;
using DarkSpace.Core.Station.Mega;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Лифт станции: детерминированный план остановок на всех палубах, модель вызовов/дверей/движения,
/// маршруты до любой палубы и подключение лифтового холла к схеме хаба.
/// </summary>
public class StationElevatorTests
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

    private static StationElevatorPlan Elevator(MegaStationPlan plan, StationElevatorOptions? options = null)
        => StationElevatorPlanner.Build(plan, MegaStationSeamlessBinding.Create(plan), options);

    private static string Fingerprint(StationElevatorPlan plan)
    {
        var sb = new StringBuilder(4096);
        sb.Append(plan.ShaftId).Append('|').Append(plan.ShaftCode).Append('|')
            .Append(plan.DeckHeightMeters.ToString("R", CultureInfo.InvariantCulture)).Append('|')
            .Append(plan.StartDeckIndex).Append('\n');
        foreach (ElevatorDeckStop stop in plan.Decks)
        {
            sb.Append(stop.DeckIndex).Append('|').Append(stop.Code).Append('|').Append(stop.Name).Append('|')
                .Append(stop.Theme).Append('|').Append(stop.ThemeLabel).Append('|')
                .Append(stop.FloorY.ToString("R", CultureInfo.InvariantCulture)).Append('|')
                .Append(stop.IsSecret).Append('|').Append(stop.AnchorValue).Append('|')
                .Append(stop.AnchorStableKey).Append('|').Append(stop.ElevatorRoomId).Append('|');
            for (int i = 0; i < stop.RoomCodes.Count; i++)
            {
                sb.Append(stop.RoomCodes[i]).Append(',');
            }

            sb.Append('\n');
        }

        return sb.ToString();
    }

    private static bool TickUntil(StationElevatorModel model, Func<StationElevatorModel, bool> condition, double maxSeconds = 180.0)
    {
        const double dt = 1.0 / 60.0;
        int steps = (int)Math.Ceiling(maxSeconds / dt);
        for (int i = 0; i < steps; i++)
        {
            model.Tick(dt);
            if (condition(model))
            {
                return true;
            }
        }

        return false;
    }

    [Fact]
    public void Elevator_HasStopOnEveryMegaDeck()
    {
        for (int i = 0; i < 6; i++)
        {
            MegaStationPlan plan = Generate(400 + i);
            StationElevatorPlan elevator = Elevator(plan);
            Assert.Equal(plan.Decks.Count, elevator.DeckCount);
            for (int d = 0; d < plan.Decks.Count; d++)
            {
                StationDeck deck = plan.Decks[d];
                ElevatorDeckStop stop = elevator.Decks[d];
                Assert.Equal(deck.Index, stop.DeckIndex);
                Assert.Equal(deck.Code, stop.Code);
                Assert.Equal(deck.Name, stop.Name);
                Assert.Equal(deck.Index * elevator.DeckHeightMeters, stop.FloorY, 6);
                Assert.True(stop.HasPublicRooms);
                Assert.NotEmpty(stop.RoomCodes);
            }
        }
    }

    [Fact]
    public void Elevator_IsDeterministicAndUsesDeckAnchors()
    {
        MegaStationPlan plan = Generate(77);
        MegaStationSeamlessBinding binding = MegaStationSeamlessBinding.Create(plan);
        StationElevatorPlan first = StationElevatorPlanner.Build(plan, binding);
        StationElevatorPlan second = StationElevatorPlanner.Build(plan, binding);
        Assert.Equal(Fingerprint(first), Fingerprint(second));
        for (int d = 0; d < first.Decks.Count; d++)
        {
            ElevatorDeckStop stop = first.Decks[d];
            Assert.Equal(binding.DeckAnchorId(d).Value, stop.AnchorValue);
            Assert.Equal(binding.DeckAnchors[d].StableKey, stop.AnchorStableKey);
            Assert.False(string.IsNullOrWhiteSpace(stop.AnchorStableKey));
        }
    }

    [Fact]
    public void Elevator_CallFromLanding_ArrivesAndOpensDoors()
    {
        MegaStationPlan plan = Generate(12);
        StationElevatorPlan elevator = Elevator(plan);
        int target = elevator.DeckCount - 1;
        var model = new StationElevatorModel(elevator);

        Assert.True(model.Call(target));
        Assert.True(TickUntil(model, m => m.CurrentDeckIndex == target && m.State == ElevatorMotionState.Open && m.IsDoorOpen));
        Assert.Equal(ElevatorMotionState.Open, model.State);
        Assert.Equal(elevator.Decks[target].FloorY, model.CarY, 6);
        Assert.Empty(model.PendingCalls);

        // Двери закрываются сами и модель возвращается в покой (нет застревания).
        Assert.True(model.Settle());
        Assert.Equal(ElevatorMotionState.Idle, model.State);
        Assert.Equal(0.0, model.DoorOpenFraction, 6);
    }

    [Fact]
    public void Elevator_SelectEveryDeck_RidesWithoutStuck()
    {
        MegaStationPlan plan = Generate(55);
        StationElevatorPlan elevator = Elevator(plan);
        for (int deck = 0; deck < elevator.DeckCount; deck++)
        {
            var model = new StationElevatorModel(elevator);
            Assert.True(model.SelectDeck(deck));
            if (deck == 0)
            {
                Assert.True(TickUntil(model, m => m.IsDoorOpen && m.State == ElevatorMotionState.Open));
            }
            else
            {
                Assert.True(TickUntil(model, m => m.CurrentDeckIndex == deck && m.IsDoorOpen));
            }

            Assert.Equal(deck, model.CurrentDeckIndex);
            Assert.Equal(elevator.Decks[deck].FloorY, model.CarY, 6);
            Assert.True(model.Settle());
            Assert.Equal(ElevatorMotionState.Idle, model.State);
            Assert.Equal(-1, model.TargetDeckIndex);
        }
    }

    [Fact]
    public void Elevator_TourAllDecks_CompletesAndDoesNotStick()
    {
        MegaStationPlan plan = Generate(91, MegaStationTier.Megastructure);
        StationElevatorPlan elevator = Elevator(plan);
        var model = new StationElevatorModel(elevator);
        int trips = 0;
        for (int deck = 0; deck < elevator.DeckCount; deck++)
        {
            Assert.True(model.SelectDeck(deck));
            Assert.True(TickUntil(model, m => m.IsDoorOpen && m.State == ElevatorMotionState.Open));
            Assert.Equal(deck, model.CurrentDeckIndex);
            Assert.True(model.Settle());
            Assert.Equal(ElevatorMotionState.Idle, model.State);
            trips++;
        }

        Assert.Equal(elevator.DeckCount, trips);
        Assert.Equal(elevator.DeckCount - 1, model.CompletedTrips);
        Assert.Empty(model.PendingCalls);
    }

    [Fact]
    public void Elevator_HallCalls_AreServedDeterministically()
    {
        MegaStationPlan plan = Generate(23);
        StationElevatorPlan elevator = Elevator(plan);
        int last = elevator.DeckCount - 1;
        var model = new StationElevatorModel(elevator);
        Assert.True(model.Call(last));
        Assert.True(model.Call(2));
        Assert.True(model.Call(elevator.DeckCount / 2));

        var visited = new List<int>();
        const double dt = 1.0 / 60.0;
        for (int i = 0; i < 60 * 400; i++)
        {
            int before = model.CurrentDeckIndex;
            StationElevatorModel m = model;
            m.Tick(dt);
            if (m.CurrentDeckIndex != before)
            {
                visited.Add(m.CurrentDeckIndex);
            }

            if (m.PendingCalls.Count == 0 && m.State == ElevatorMotionState.Idle)
            {
                break;
            }
        }

        Assert.Empty(model.PendingCalls);
        Assert.Contains(last, visited);
        Assert.Contains(2, visited);
        Assert.Contains(elevator.DeckCount / 2, visited);
    }

    [Fact]
    public void Elevator_SameCallSequence_ProducesIdenticalSnapshots()
    {
        MegaStationPlan plan = Generate(301);
        StationElevatorPlan elevator = Elevator(plan);
        var a = new StationElevatorModel(elevator);
        var b = new StationElevatorModel(elevator);
        const double dt = 1.0 / 60.0;

        a.Call(elevator.DeckCount - 1);
        b.Call(elevator.DeckCount - 1);
        for (int i = 0; i < 240; i++)
        {
            a.Tick(dt);
            b.Tick(dt);
            Assert.Equal(a.Snapshot(), b.Snapshot());
        }

        a.SelectDeck(1);
        b.SelectDeck(1);
        for (int i = 0; i < 2400; i++)
        {
            a.Tick(dt);
            b.Tick(dt);
            Assert.Equal(a.Snapshot(), b.Snapshot());
            Assert.Equal(BitConverter.DoubleToInt64Bits(a.CarY), BitConverter.DoubleToInt64Bits(b.CarY));
            Assert.Equal(BitConverter.DoubleToInt64Bits(a.DoorOpenFraction), BitConverter.DoubleToInt64Bits(b.DoorOpenFraction));
        }
    }

    [Fact]
    public void Elevator_DoorsCanBeOpenedAndClosedAtStop()
    {
        MegaStationPlan plan = Generate(33);
        StationElevatorPlan elevator = Elevator(plan);
        var model = new StationElevatorModel(elevator);
        Assert.True(model.OpenDoors());
        Assert.True(TickUntil(model, m => m.IsDoorOpen));
        Assert.True(model.CloseDoors());
        Assert.True(TickUntil(model, m => m.DoorOpenFraction <= 0.0));
        Assert.False(model.IsMoving);
    }

    [Fact]
    public void Routing_ReachesAnyDeckFromEntry()
    {
        for (int seed = 0; seed < 6; seed++)
        {
            MegaStationPlan plan = Generate(600 + seed);
            StationElevatorPlan elevator = Elevator(plan);
            Assert.Empty(StationElevatorRouting.FindUnreachableDecks(plan, elevator));
            for (int deck = 0; deck < plan.Decks.Count; deck++)
            {
                ElevatorJourney journey = StationElevatorRouting.Plan(plan, elevator, plan.EntryRoomId, deck);
                Assert.True(journey.Success, $"seed {seed}, deck {deck}: {journey.Reason}");
                Assert.NotEmpty(journey.WalkRoomIds);
                Assert.Equal(plan.Rooms[plan.EntryRoomId].DeckIndex, journey.BoardDeckIndex);
                Assert.Equal(deck, journey.ExitDeckIndex);
                Assert.True(journey.TargetRoomId >= 0 || journey.RideDeckCount > 0);
                if (journey.TargetRoomId >= 0)
                {
                    Assert.Equal(deck, plan.Rooms[journey.TargetRoomId].DeckIndex);
                }

                Assert.True(journey.ExitRoomIds.Count > 0 || journey.TargetRoomId < 0);
                Assert.Equal(Math.Abs(deck - journey.BoardDeckIndex), journey.RideDeckCount);
            }
        }
    }

    [Fact]
    public void Routing_ReachesAnyDeckFromAnotherDeck()
    {
        MegaStationPlan plan = Generate(712);
        StationElevatorPlan elevator = Elevator(plan);
        int startDeck = Math.Min(2, plan.Decks.Count - 1);
        int startRoom = -1;
        foreach (int roomId in plan.Decks[startDeck].RoomIds)
        {
            if (!plan.Rooms[roomId].IsSecret)
            {
                startRoom = roomId;
                break;
            }
        }

        Assert.True(startRoom >= 0);
        for (int deck = 0; deck < plan.Decks.Count; deck++)
        {
            ElevatorJourney journey = StationElevatorRouting.Plan(plan, elevator, startRoom, deck);
            Assert.True(journey.Success, $"deck {deck}: {journey.Reason}");
            if (journey.TargetRoomId >= 0)
            {
                Assert.Equal(deck, plan.Rooms[journey.TargetRoomId].DeckIndex);
            }
        }
    }

    [Fact]
    public void District_ElevatorLobbyIsOptionalAndConnectedWhenEnabled()
    {
        MegaStationPlan plan = Generate(141);

        MegaHubDistrictPlan without = MegaHubDistrictBuilder.Build(plan);
        Assert.Null(without.FindSection(MegaHubDistrictBuilder.ElevatorLobbySectionId));

        var options = new MegaHubDistrictOptions { LowSpec = true, EnableElevator = true };
        MegaHubDistrictPlan with = MegaHubDistrictBuilder.Build(plan, options);
        MegaHubSectionSpec lobby = Assert.IsType<MegaHubSectionSpec>(with.FindSection(MegaHubDistrictBuilder.ElevatorLobbySectionId));
        Assert.True(lobby.IsLobby);
        Assert.Equal(MegaHubSectionSides.West, lobby.SkipWalls);
        Assert.True(with.IsConnectedFrom("ring_east"));
        Assert.True(with.IsWithinLowSpecBudget);

        bool linked = false;
        foreach (MegaHubDistrictLink link in with.Links)
        {
            if (link.FromId == "ring_east" && link.ToId == MegaHubDistrictBuilder.ElevatorLobbySectionId)
            {
                linked = true;
                Assert.Equal(MegaHubDistrictBuilder.ElevatorLobbyMaxX, link.CenterX, 4);
                Assert.Equal(MegaHubDistrictBuilder.ElevatorLobbyDoorCenterZ, link.CenterZ, 4);
            }
        }

        Assert.True(linked);
        Assert.Equal(without.RoomCount, with.RoomCount);
    }

    [Fact]
    public void Scheme_WithElevatorLobby_IsConnectedAndValid()
    {
        MegaStationPlan plan = Generate(171);
        MegaHubLayout pockets = MegaHubLayoutBuilder.Build(plan);
        MegaHubDistrictPlan district = MegaHubDistrictBuilder.Build(
            plan,
            new MegaHubDistrictOptions { LowSpec = true, EnableElevator = true });
        HubAsBuiltScheme scheme = HubAsBuiltSchemeBuilder.Build(plan, pockets, district);

        HubAreaSpec? lobby = scheme.FindArea("mega:route:" + MegaHubDistrictBuilder.ElevatorLobbySectionId);
        HubAreaSpec lobbyArea = Assert.IsType<HubAreaSpec>(lobby);
        Assert.Equal(HubAreaKind.Room, lobbyArea.Kind);
        Assert.True(scheme.IsConnectedFrom(scheme.EntryAreaId));
        Assert.Empty(scheme.FindInvalidPassages());
        Assert.Empty(scheme.FindIsolatedAreas());
        Assert.Empty(scheme.FindCorridorDeadEnds());
        Assert.NotEmpty(scheme.Route("concourse", lobbyArea.AreaId));
        HubCapsuleWalkResult walk = HubCapsuleWalk.Simulate(scheme, "concourse", lobbyArea.AreaId);
        Assert.True(walk.Success, walk.FailureReason);
    }
}