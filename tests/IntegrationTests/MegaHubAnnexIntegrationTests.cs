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