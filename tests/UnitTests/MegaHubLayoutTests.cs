using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using DarkSpace.Core.Station.Mega;
using Xunit;

namespace DarkSpace.Tests.Unit;

public class MegaHubLayoutTests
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

    private static MegaHubLayout Layout(MegaStationPlan plan, int pockets = MegaHubLayoutBuilder.MaxPocketCount)
        => MegaHubLayoutBuilder.Build(plan, new MegaHubLayoutOptions(pockets));

    private static string Fingerprint(MegaHubLayout layout)
    {
        var sb = new StringBuilder(4096);
        sb.Append(layout.Bounds.MinX).Append(',').Append(layout.Bounds.MaxX).Append(',')
            .Append(layout.Bounds.MinZ).Append(',').Append(layout.Bounds.MaxZ).Append('\n');
        foreach (MegaHubPocketSpec pocket in layout.Pockets)
        {
            sb.Append(pocket.Index).Append('|').Append(pocket.SiteId).Append('|').Append(pocket.HubZoneId).Append('|')
                .Append(pocket.SharedSide).Append('|').Append(pocket.Rect.MinX).Append(',').Append(pocket.Rect.MaxX)
                .Append(',').Append(pocket.Rect.MinZ).Append(',').Append(pocket.Rect.MaxZ).Append('|')
                .Append(pocket.DoorCenter).Append('|').Append(pocket.DoorWidth).Append('|').Append(pocket.DoorHeight)
                .Append('|').Append(pocket.MegaRoomId).Append('|').Append(pocket.Kind).Append('|')
                .Append(pocket.Code).Append('|').Append(pocket.Name).Append('|').Append(pocket.SignText).Append('|')
                .Append(pocket.DeckCode).Append('|').Append(pocket.MappingStatus).Append('|').Append(pocket.IsSecret)
                .Append('|').Append(pocket.RoomAnchorValue).Append('|').Append(pocket.ChunkAnchorValue).Append('|')
                .Append(pocket.ChunkIndex).Append('|').Append(pocket.AnchorStableKey).Append('|')
                .Append(pocket.LinkedHubAnchorValue).Append('|').Append(pocket.LinkedHubRoomCode).Append('|')
                .Append(pocket.LightColor.R).Append(',').Append(pocket.LightColor.G).Append(',')
                .Append(pocket.LightColor.B).Append('|').Append(pocket.LightLevelPercent).Append('|')
                .Append(pocket.MeshUnits).Append('|').Append(pocket.SeedSalt).Append('\n');
        }

        foreach (MegaHubDirectoryEntry entry in layout.Directory)
        {
            sb.Append(entry.PocketIndex).Append('|').Append(entry.SiteId).Append('|').Append(entry.Code).Append('|')
                .Append(entry.Name).Append('|').Append(entry.DeckCode).Append('|').Append(entry.Status).Append('|')
                .Append(entry.AnchorStableKey).Append('\n');
        }

        return sb.ToString();
    }

    [Fact]
    public void Layout_IsDeterministicAndComesFromMegaPlan()
    {
        MegaStationPlan plan = Generate(41);
        MegaHubLayout first = Layout(plan);
        MegaHubLayout second = Layout(plan);

        Assert.Equal(Fingerprint(first), Fingerprint(second));
        Assert.Equal(MegaHubLayoutBuilder.MaxPocketCount, first.PocketCount);
        Assert.Equal(first.PocketCount, first.DoorCount);
        Assert.Equal(first.PocketCount, first.Links.Count);
        Assert.Equal(first.PocketCount, first.Directory.Count);
        Assert.InRange(first.PocketCount, MegaHubLayoutBuilder.MinPocketCount, MegaHubLayoutBuilder.MaxPocketCount);
        Assert.True(first.PublicPocketCount > 0);
        Assert.Equal(first.PublicPocketCount + first.SecretPocketCount, first.PocketCount);
    }

    [Fact]
    public void Layout_DifferentSeedsProduceDifferentRoomAssignments()
    {
        MegaHubLayout a = Layout(Generate(42));
        MegaHubLayout b = Layout(Generate(43));
        var roomsA = a.Pockets.Select(p => p.MegaRoomId).ToList();
        var roomsB = b.Pockets.Select(p => p.MegaRoomId).ToList();
        Assert.NotEqual(string.Join(",", roomsA), string.Join(",", roomsB));
        Assert.Equal(a.PocketCount, a.Pockets.Select(p => p.MegaRoomId).Distinct().Count());
        Assert.Equal(b.PocketCount, b.Pockets.Select(p => p.MegaRoomId).Distinct().Count());
    }

    [Fact]
    public void Layout_PlacementStaysInBoundsAndDoesNotOverlapLegacyHubOrPockets()
    {
        MegaHubLayout layout = Layout(Generate(44));
        MegaHubPocketRect bounds = layout.Bounds;
        Assert.InRange(bounds.MinX, -20.0f, 0.0f);
        Assert.InRange(bounds.MaxX, 10.0f, 24.0f);
        Assert.InRange(bounds.MinZ, -10.0f, 0.0f);
        Assert.InRange(bounds.MaxZ, 7.0f, 18.0f);

        var legacy = new List<MegaHubPocketRect>
        {
            new(-6.0f, 6.0f, -7.0f, 5.0f),
            new(-9.5f, -6.0f, -1.1f, 0.9f),
            new(-16.0f, -9.5f, -3.4f, 2.8f),
            new(-5.3f, -3.3f, 5.0f, 8.2f),
            new(-9.5f, 0.9f, 8.2f, 14.8f),
            new(3.4f, 5.6f, 5.0f, 8.0f),
            new(2.4f, 10.4f, 8.0f, 13.8f),
            new(6.0f, 9.0f, -2.1f, -0.1f),
            new(9.0f, 15.2f, -3.6f, 2.6f),
            new(12.0f, 14.0f, 2.6f, 5.6f),
            new(11.4f, 18.2f, 5.6f, 11.4f),
        };

        foreach (MegaHubPocketSpec pocket in layout.Pockets)
        {
            Assert.True(pocket.Rect.IsValid(), pocket.SiteId);
            Assert.InRange(pocket.Rect.MinX, bounds.MinX, bounds.MaxX);
            Assert.InRange(pocket.Rect.MaxX, bounds.MinX, bounds.MaxX);
            Assert.InRange(pocket.Rect.MinZ, bounds.MinZ, bounds.MaxZ);
            Assert.InRange(pocket.Rect.MaxZ, bounds.MinZ, bounds.MaxZ);
            foreach (MegaHubPocketRect room in legacy)
            {
                Assert.False(pocket.Rect.Overlaps(room), $"{pocket.SiteId} пересекает legacy-зону.");
            }
        }

        for (int i = 0; i < layout.Pockets.Count; i++)
        {
            for (int j = i + 1; j < layout.Pockets.Count; j++)
            {
                Assert.False(
                    layout.Pockets[i].Rect.Overlaps(layout.Pockets[j].Rect),
                    $"{layout.Pockets[i].SiteId} пересекает {layout.Pockets[j].SiteId}.");
            }
        }
    }

    [Fact]
    public void Layout_DoorwaysAreOpenSafeGapsInsideSharedCorridorWalls()
    {
        MegaHubLayout layout = Layout(Generate(45));
        var corridorSpans = new Dictionary<string, (float Min, float Max)>(StringComparer.Ordinal)
        {
            ["corridor_west"] = (-9.5f, -6.0f),
            ["corridor_chapel"] = (5.0f, 8.2f),
            ["corridor_bar"] = (5.0f, 8.0f),
            ["corridor_crew"] = (2.6f, 5.6f),
            ["corridor_east"] = (6.0f, 9.0f),
        };

        foreach (MegaHubPocketSpec pocket in layout.Pockets)
        {
            Assert.InRange(pocket.DoorWidth, MegaHubLayoutBuilder.MinDoorWidthMeters, MegaHubLayoutBuilder.MaxDoorWidthMeters);
            Assert.Equal(MegaHubLayoutBuilder.DoorHeightMeters, pocket.DoorHeight);
            (float min, float max) = corridorSpans[pocket.HubZoneId];
            Assert.InRange(pocket.DoorCenter - (pocket.DoorWidth * 0.5f), min, max);
            Assert.InRange(pocket.DoorCenter + (pocket.DoorWidth * 0.5f), min, max);

            bool horizontal = pocket.SharedSide is MegaHubPocketSide.North or MegaHubPocketSide.South;
            float pocketSideMin = horizontal ? pocket.Rect.MinX : pocket.Rect.MinZ;
            float pocketSideMax = horizontal ? pocket.Rect.MaxX : pocket.Rect.MaxZ;
            Assert.InRange(pocket.DoorCenter - (pocket.DoorWidth * 0.5f), pocketSideMin, pocketSideMax);
            Assert.InRange(pocket.DoorCenter + (pocket.DoorWidth * 0.5f), pocketSideMin, pocketSideMax);
            if (horizontal)
            {
                Assert.Equal(pocket.DoorCenter, pocket.DoorX);
                Assert.InRange(pocket.DoorX, pocket.Rect.MinX, pocket.Rect.MaxX);
                float wallZ = pocket.SharedSide == MegaHubPocketSide.North ? pocket.Rect.MinZ : pocket.Rect.MaxZ;
                Assert.Equal(wallZ, pocket.DoorZ);
                Assert.Equal(wallZ, pocket.SharedWallZ);
            }
            else
            {
                Assert.Equal(pocket.DoorCenter, pocket.DoorZ);
                Assert.InRange(pocket.DoorZ, pocket.Rect.MinZ, pocket.Rect.MaxZ);
                float wallX = pocket.SharedSide == MegaHubPocketSide.West ? pocket.Rect.MinX : pocket.Rect.MaxX;
                Assert.Equal(wallX, pocket.DoorX);
                Assert.Equal(wallX, pocket.SharedWallX);
            }
        }
    }

    [Fact]
    public void Layout_AnchorsMatchSeamlessBindingAndAreUnique()
    {
        MegaStationPlan plan = Generate(46);
        MegaStationHubPlan hub = MegaStationHubAdapter.Build(plan);
        MegaStationSeamlessBinding binding = MegaStationSeamlessBinding.Create(plan);
        MegaHubLayout layout = MegaHubLayoutBuilder.Build(plan, hub, binding);

        var anchorValues = new HashSet<ulong>();
        var roomIds = new HashSet<int>();
        foreach (MegaHubPocketSpec pocket in layout.Pockets)
        {
            Assert.True(roomIds.Add(pocket.MegaRoomId));
            Assert.Equal(binding.RoomAnchorId(pocket.MegaRoomId).Value, pocket.RoomAnchorValue);
            Assert.Equal(binding.RoomAnchors[pocket.MegaRoomId].StableKey, pocket.AnchorStableKey);
            Assert.True(anchorValues.Add(pocket.RoomAnchorValue));
            Assert.InRange(pocket.ChunkIndex, 0, plan.Streaming.Chunks.Count - 1);
            Assert.Equal(binding.ChunkAnchorId(pocket.ChunkIndex).Value, pocket.ChunkAnchorValue);
            Assert.Contains(pocket.MegaRoomId, plan.Streaming.Chunks[pocket.ChunkIndex].RoomIds);
            Assert.True(pocket.LinkedHubAnchorValue != 0UL, pocket.SiteId);
            Assert.False(string.IsNullOrEmpty(pocket.LinkedHubRoomCode));
            MegaHubAnnexLink link = layout.Links[pocket.Index];
            Assert.Equal(pocket.SiteId, link.SiteId);
            Assert.Equal(pocket.RoomAnchorValue, link.PocketAnchorValue);
            Assert.Equal(pocket.LinkedHubAnchorValue, link.HubAnchorValue);
            Assert.Equal(pocket.HubZoneId, link.HubZoneId);
            Assert.Contains(binding.RoomAnchors, anchor => anchor.AnchorId.Value == pocket.LinkedHubAnchorValue);

            MegaHubRoomMapping mapping = hub.Rooms[pocket.MegaRoomId];
            Assert.Equal(mapping.Status, pocket.MappingStatus);
            Assert.Equal(mapping.Code, pocket.Code);
            Assert.Equal(mapping.Name, pocket.Name);
            Assert.Equal(mapping.Status == MegaHubMappingStatus.Secret, pocket.IsSecret);
            Assert.False(string.IsNullOrWhiteSpace(pocket.SignText));
            Assert.False(string.IsNullOrWhiteSpace(pocket.DeckCode));
            Assert.InRange(pocket.LightLevelPercent, 1, 100);
        }

        Assert.Equal(plan.Rooms.Count(room => room.IsSecret) > 0, layout.SecretPocketCount > 0);
    }

    [Fact]
    public void Layout_LowSpecBudgetAndMeshUnitsStayTight()
    {
        MegaHubLayout low = Layout(Generate(47));
        Assert.True(low.IsWithinLowSpecBudget);
        Assert.All(low.Pockets, pocket =>
            Assert.InRange(pocket.MeshUnits, 1, MegaHubLayoutBuilder.LowSpecMaxMeshUnitsPerPocket));
        Assert.InRange(low.TotalMeshUnits, 1, low.PocketCount * MegaHubLayoutBuilder.LowSpecMaxMeshUnitsPerPocket);

        MegaHubLayout high = MegaHubLayoutBuilder.Build(
            Generate(47),
            new MegaHubLayoutOptions(MegaHubLayoutBuilder.MaxPocketCount) { LowSpec = false });
        Assert.All(high.Pockets, pocket => Assert.InRange(
            pocket.MeshUnits,
            40,
            MegaHubLayoutBuilder.HighDetailMaxMeshUnitsPerPocket));
        Assert.True(high.TotalMeshUnits > low.TotalMeshUnits);
    }

    [Fact]
    public void Layout_PocketCountOptionsAreRespectedAndValidated()
    {
        MegaStationPlan plan = Generate(48);
        MegaHubLayout six = Layout(plan, 6);
        Assert.Equal(6, six.PocketCount);
        Assert.Equal(6, six.Directory.Count);

        Assert.Throws<ArgumentOutOfRangeException>(() => Layout(plan, MegaHubLayoutBuilder.MinPocketCount - 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Layout(plan, MegaHubLayoutBuilder.MaxPocketCount + 1));
        Assert.Throws<ArgumentNullException>(() => MegaHubLayoutBuilder.Build((MegaStationPlan)null!));
        Assert.Throws<ArgumentNullException>(() => MegaHubLayoutBuilder.Build(plan, null!, MegaStationSeamlessBinding.Create(plan)));
        Assert.Throws<ArgumentNullException>(() => MegaHubLayoutBuilder.Build(plan, MegaStationHubAdapter.Build(plan), null!));
        Assert.Throws<ArgumentException>(() => MegaHubLayoutBuilder.Build(
            plan,
            MegaStationHubAdapter.Build(plan),
            MegaStationSeamlessBinding.Create(Generate(49))));
        Assert.Throws<ArgumentNullException>(() => MegaHubLayoutBuilder.FindPocket(null!, 0.0f, 0.0f));
    }

    [Fact]
    public void Layout_FindPocketResolvesPocketCentersAndRejectsOutside()
    {
        MegaHubLayout layout = Layout(Generate(50));
        foreach (MegaHubPocketSpec pocket in layout.Pockets)
        {
            MegaHubPocketSpec? found = MegaHubLayoutBuilder.FindPocket(layout, pocket.Rect.CenterX, pocket.Rect.CenterZ);
            Assert.NotNull(found);
            Assert.Equal(pocket.SiteId, found!.SiteId);
        }

        Assert.Null(MegaHubLayoutBuilder.FindPocket(layout, -1.75f, 0.9f));
        Assert.Null(MegaHubLayoutBuilder.FindPocket(layout, 100.0f, 100.0f));
    }

    [Fact]
    public void Layout_LegacyCorridorWallsHaveMatchingWalkableOpenings()
    {
        string? root = FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root), "Не найден корень репозитория (DarkSpace.sln).");
        string worldSource = File.ReadAllText(Path.Combine(root!, "src", "Gameplay", "Station", "StationHubView.World.cs"));
        MegaHubLayout layout = Layout(Generate(51));
        foreach (MegaHubPocketSpec pocket in layout.Pockets)
        {
            float min = pocket.DoorCenter - (pocket.DoorWidth * 0.5f);
            float max = pocket.DoorCenter + (pocket.DoorWidth * 0.5f);
            string aperture = string.Create(
                CultureInfo.InvariantCulture,
                $"({min.ToString("0.0##", CultureInfo.InvariantCulture)}f, {max.ToString("0.0##", CultureInfo.InvariantCulture)}f, MegaHubDoorTop)");
            Assert.Contains(aperture, worldSource, StringComparison.Ordinal);
        }
    }

    private static string? FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "DarkSpace.sln")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        return null;
    }
}