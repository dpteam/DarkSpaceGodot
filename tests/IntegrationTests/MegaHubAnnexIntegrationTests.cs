using System;
using System.Collections.Generic;
using System.Linq;
using DarkSpace.Core.Seamless;
using DarkSpace.Core.Station.Mega;
using Xunit;

namespace DarkSpace.Tests.Integration;

public class MegaHubAnnexIntegrationTests
{
    private const ulong WorldSeed = 0x4F4459414C555441UL; // "ODYALUTA"

    [Fact]
    public void StartingStation_AnnexLayoutIsDeterministicAndTiedToSeamlessAnchors()
    {
        MegaStationPlan plan = StationMegaIntegration.ResolveStartingPlan(
            WorldSeed,
            7,
            StationMegaIntegration.StartingStationIndex,
            StationMegaIntegration.ConfigFor(lowSpec: true));
        MegaStationHubPlan hub = MegaStationHubAdapter.Build(plan);
        MegaStationSeamlessBinding binding = MegaStationSeamlessBinding.Create(plan);

        MegaHubLayout first = MegaHubLayoutBuilder.Build(plan, hub, binding);
        MegaHubLayout second = MegaHubLayoutBuilder.Build(plan, hub, binding);
        Assert.InRange(first.PocketCount, MegaHubLayoutBuilder.MinPocketCount, MegaHubLayoutBuilder.MaxPocketCount);
        Assert.Equal(first.PocketCount, first.DoorCount);
        Assert.Equal(first.PocketCount, first.Links.Count);
        Assert.True(first.IsWithinLowSpecBudget);

        var graph = new WorldAnchorGraph();
        int added = binding.RegisterAnchors(graph);
        Assert.True(added > 0);
        for (int i = 0; i < first.Pockets.Count; i++)
        {
            MegaHubPocketSpec a = first.Pockets[i];
            MegaHubPocketSpec b = second.Pockets[i];
            Assert.Equal(a.SiteId, b.SiteId);
            Assert.Equal(a.MegaRoomId, b.MegaRoomId);
            Assert.Equal(a.RoomAnchorValue, b.RoomAnchorValue);
            Assert.Equal(a.DoorCenter, b.DoorCenter);
            Assert.True(graph.Contains(new WorldAnchorId(a.RoomAnchorValue)));
            Assert.Equal(AnchorKind.InteriorRoom, graph.GetAnchor(new WorldAnchorId(a.RoomAnchorValue)).Kind);
            Assert.True(graph.Contains(new WorldAnchorId(a.ChunkAnchorValue)));
            Assert.True(a.LinkedHubAnchorValue != 0UL);
            Assert.NotEmpty(a.LinkedHubRoomCode);
        }

        Assert.Equal(plan.Decks.Count + plan.Rooms.Count + plan.Streaming.Chunks.Count + 3, added);
    }

    [Fact]
    public void StartingStation_DistrictWrapsHubWithAnchoredRoomsOnTwoDecks()
    {
        MegaStationPlan plan = StationMegaIntegration.ResolveStartingPlan(
            WorldSeed,
            7,
            StationMegaIntegration.StartingStationIndex,
            StationMegaIntegration.ConfigFor(lowSpec: true));
        MegaStationHubPlan hub = MegaStationHubAdapter.Build(plan);
        MegaStationSeamlessBinding binding = MegaStationSeamlessBinding.Create(plan);
        MegaHubLayout pockets = MegaHubLayoutBuilder.Build(plan, hub, binding);
        MegaHubDistrictPlan first = MegaHubDistrictBuilder.Build(plan, hub, binding, pockets);
        MegaHubDistrictPlan second = MegaHubDistrictBuilder.Build(plan, hub, binding, pockets);

        Assert.Equal(MegaHubDistrictBuilder.MaxRoomCount, first.RoomCount);
        Assert.Equal(2, first.LevelCount);
        Assert.Equal(1, first.RampCount);
        Assert.Equal(first.RoomCount + 2, first.DoorCount);
        Assert.True(first.IsWithinLowSpecBudget);
        Assert.True(first.IsConnectedFrom("legacy:" + MegaHubDistrictBuilder.WestGateLegacyZoneId));
        Assert.True(first.IsConnectedFrom("legacy:" + MegaHubDistrictBuilder.EastGateLegacyZoneId));

        var graph = new WorldAnchorGraph();
        binding.RegisterAnchors(graph);
        var usedAnchors = new HashSet<ulong>(pockets.Pockets.Select(pocket => pocket.RoomAnchorValue));
        for (int i = 0; i < first.Rooms.Count; i++)
        {
            MegaHubDistrictRoom a = first.Rooms[i];
            MegaHubDistrictRoom b = second.Rooms[i];
            Assert.Equal(a.SiteId, b.SiteId);
            Assert.Equal(a.MegaRoomId, b.MegaRoomId);
            Assert.Equal(a.Code, b.Code);
            Assert.Equal(a.RoomAnchorValue, b.RoomAnchorValue);
            Assert.Equal(a.DoorCenter, b.DoorCenter);
            Assert.Equal(a.FloorY, b.FloorY);
            Assert.True(usedAnchors.Add(a.RoomAnchorValue));
            Assert.True(graph.Contains(new WorldAnchorId(a.RoomAnchorValue)));
            Assert.Equal(AnchorKind.InteriorRoom, graph.GetAnchor(new WorldAnchorId(a.RoomAnchorValue)).Kind);
            Assert.True(graph.Contains(new WorldAnchorId(a.ChunkAnchorValue)));
            Assert.NotEmpty(first.Directory);
            Assert.Equal(first.Rooms.Count, first.Directory.Count);
            Assert.NotEmpty(first.Signs);
        }
    }

    [Fact]
    public void StartingStation_AsBuiltSchemeConnectsHallToEveryRoomAndGalleryByRealPassages()
    {
        MegaStationPlan plan = StationMegaIntegration.ResolveStartingPlan(
            WorldSeed,
            7,
            StationMegaIntegration.StartingStationIndex,
            StationMegaIntegration.ConfigFor(lowSpec: true));
        MegaStationHubPlan hub = MegaStationHubAdapter.Build(plan);
        MegaStationSeamlessBinding binding = MegaStationSeamlessBinding.Create(plan);
        MegaHubLayout pockets = MegaHubLayoutBuilder.Build(plan, hub, binding);
        MegaHubDistrictPlan district = MegaHubDistrictBuilder.Build(plan, hub, binding, pockets);
        HubAsBuiltScheme scheme = HubAsBuiltSchemeBuilder.Build(plan, pockets, district);

        Assert.Equal(11, scheme.LegacyAreaCount);
        Assert.True(scheme.IsConnectedFrom(scheme.EntryAreaId));
        Assert.Empty(scheme.FindInvalidPassages());
        Assert.Empty(scheme.FindOverlappingAreas());
        Assert.Empty(scheme.FindDuplicatePassages());
        Assert.Empty(scheme.FindIsolatedAreas());
        Assert.Empty(scheme.FindCorridorDeadEnds());
        Assert.True(scheme.IsWithinLowSpecBudget);

        // Пеший проход капсулой из зала в каждую службу, каждый отсек и каждую комнату района,
        // включая верхнюю галерею по пандусу (никаких загрузок и телепортов по пути).
        foreach (HubAreaSpec area in scheme.Areas)
        {
            if (area.Kind is not (HubAreaKind.Room or HubAreaKind.Gallery))
            {
                continue;
            }

            HubCapsuleWalkResult walk = HubCapsuleWalk.Simulate(scheme, scheme.EntryAreaId, area.AreaId);
            Assert.True(walk.Success, area.AreaId + ": " + walk.FailureReason);
            Assert.Equal(area.AreaId, walk.Steps[^1].AreaId);
        }

        // Каждый якорь комнаты схемы совпадает с якорем района/отсека (единая иерархия мира).
        foreach (HubAreaSpec area in scheme.Areas.Where(area => area.MegaRoomId >= 0))
        {
            int megaRoomId = area.MegaRoomId;
            MegaHubDistrictRoom? districtRoom = district.Rooms.FirstOrDefault(room => room.MegaRoomId == megaRoomId);
            MegaHubPocketSpec? pocket = pockets.Pockets.FirstOrDefault(spec => spec.MegaRoomId == megaRoomId);
            ulong expected = districtRoom?.RoomAnchorValue ?? pocket?.RoomAnchorValue ?? 0UL;
            Assert.Equal(expected, area.AnchorValue);
        }
    }

    [Fact]
    public void StartingStation_ThirdDeckIsReachedByLiftAndStairsInCreatedHub()
    {
        // Тот же набор опций, что строит сам хаб (StationHubView.District.cs): три реальные палубы.
        var options = new MegaHubDistrictOptions
        {
            LowSpec = true,
            EnableUpperDeck = true,
            EnableThirdDeck = true,
        };
        MegaStationPlan plan = StationMegaIntegration.ResolveStartingPlan(
            WorldSeed,
            7,
            StationMegaIntegration.StartingStationIndex,
            StationMegaIntegration.ConfigFor(lowSpec: true));
        MegaStationHubPlan hub = MegaStationHubAdapter.Build(plan);
        MegaStationSeamlessBinding binding = MegaStationSeamlessBinding.Create(plan);
        MegaHubLayout pockets = MegaHubLayoutBuilder.Build(plan, hub, binding);
        MegaHubDistrictPlan district = MegaHubDistrictBuilder.Build(plan, hub, binding, pockets, options);
        HubAsBuiltScheme scheme = HubAsBuiltSchemeBuilder.Build(plan, pockets, district);

        Assert.Equal(3, district.LevelCount);
        Assert.Equal(MegaHubDistrictBuilder.MaxRoomCountWithThirdDeck, district.RoomCount);
        Assert.Equal(1, district.LiftCount);
        Assert.Equal(1, district.StairCount);
        Assert.True(district.IsWithinLowSpecBudget);
        Assert.Equal(3, scheme.LevelCount);
        Assert.True(scheme.IsConnectedFrom(scheme.EntryAreaId));
        Assert.True(scheme.IsWithinLowSpecBudget);
        Assert.Empty(scheme.FindInvalidPassages());
        Assert.Empty(scheme.FindOverlappingAreas());
        Assert.Empty(scheme.FindDuplicatePassages());
        Assert.Empty(scheme.FindIsolatedAreas());
        Assert.Empty(scheme.FindCorridorDeadEnds());

        // Пешком (капсулой) из зала достижима каждая комната, включая комнаты третьей палубы.
        foreach (HubAreaSpec area in scheme.Areas.Where(area => area.Kind is HubAreaKind.Room or HubAreaKind.Stairs))
        {
            HubCapsuleWalkResult walk = HubCapsuleWalk.Simulate(scheme, scheme.EntryAreaId, area.AreaId);
            Assert.True(walk.Success, area.AreaId + ": " + walk.FailureReason);
            Assert.Equal(area.AreaId, walk.Steps[^1].AreaId);
        }

        HubAreaSpec upperRoom = scheme.Areas.First(area => area.Kind == HubAreaKind.Room && area.Level == 2);
        List<string> route = scheme.Route(scheme.EntryAreaId, upperRoom.AreaId);
        Assert.Contains("mega:route:" + MegaHubDistrictBuilder.StairsSectionId, route);
        Assert.Contains("mega:route:" + MegaHubDistrictBuilder.UpperGallerySectionId, route);
        HubPassageSpec lift = Assert.Single(scheme.Passages, passage => passage.Kind == HubPassageKind.Lift);
        Assert.Equal(0.0f, lift.FloorY);
        Assert.Contains(scheme.Passages, passage => passage.Kind == HubPassageKind.Stair);

        // Якоря комнат третьей палубы — из той же бесшовной привязки станции.
        foreach (MegaHubDistrictRoom room in district.RoomsAtLevel(2))
        {
            Assert.Equal(binding.RoomAnchorId(room.MegaRoomId).Value, room.RoomAnchorValue);
            Assert.Equal(binding.ChunkAnchorId(room.ChunkIndex).Value, room.ChunkAnchorValue);
            Assert.False(string.IsNullOrWhiteSpace(room.AnchorStableKey));
        }
    }

    [Fact]
    public void StartingStation_DistrictAssignmentsVaryAcrossStationSeeds()
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (int seed = 0; seed < 8; seed++)
        {
            MegaStationPlan plan = StationMegaIntegration.ResolveStartingPlan(
                WorldSeed + (ulong)(seed * 104729),
                seed,
                StationMegaIntegration.StartingStationIndex,
                StationMegaIntegration.ConfigFor(lowSpec: true));
            MegaStationHubPlan hub = MegaStationHubAdapter.Build(plan);
            MegaStationSeamlessBinding binding = MegaStationSeamlessBinding.Create(plan);
            MegaHubLayout pockets = MegaHubLayoutBuilder.Build(plan, hub, binding);
            MegaHubDistrictPlan district = MegaHubDistrictBuilder.Build(plan, hub, binding, pockets);

            Assert.Equal(MegaHubDistrictBuilder.MaxRoomCount, district.RoomCount);
            Assert.True(district.IsWithinLowSpecBudget);
            Assert.True(district.IsConnectedFrom("legacy:" + MegaHubDistrictBuilder.WestGateLegacyZoneId));
            var pocketRooms = new HashSet<int>(pockets.Pockets.Select(pocket => pocket.MegaRoomId));
            Assert.All(district.Rooms, room => Assert.DoesNotContain(room.MegaRoomId, pocketRooms));
            Assert.Equal(district.Rooms.Count, district.Rooms.Select(room => room.MegaRoomId).Distinct().Count());
            seen.Add(string.Join(",", district.Rooms.Select(room => room.MegaRoomId)));
        }

        Assert.True(seen.Count > 1, "Комнаты района должны зависеть от сида станции.");
    }

    [Fact]
    public void StartingStation_DirectoryMatchesPocketsAndAnchorsAcrossSeeds()
    {
        var seenAssignments = new HashSet<string>(StringComparer.Ordinal);
        for (int seed = 0; seed < 8; seed++)
        {
            MegaStationPlan plan = StationMegaIntegration.ResolveStartingPlan(
                WorldSeed + (ulong)(seed * 104729),
                seed,
                StationMegaIntegration.StartingStationIndex,
                StationMegaIntegration.ConfigFor(lowSpec: true));
            MegaHubLayout layout = MegaHubLayoutBuilder.Build(plan);
            Assert.Equal(layout.PocketCount, layout.Directory.Count);
            for (int i = 0; i < layout.PocketCount; i++)
            {
                Assert.Equal(layout.Pockets[i].Code, layout.Directory[i].Code);
                Assert.Equal(layout.Pockets[i].SiteId, layout.Directory[i].SiteId);
                Assert.Equal(layout.Pockets[i].AnchorStableKey, layout.Directory[i].AnchorStableKey);
                Assert.False(string.IsNullOrWhiteSpace(layout.Pockets[i].SignText));
            }

            seenAssignments.Add(string.Join(",", layout.Pockets.Select(p => p.MegaRoomId)));
        }

        Assert.True(seenAssignments.Count > 1, "Отсеки должны зависеть от сида станции.");
    }
}
