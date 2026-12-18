using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using DarkSpace.Core.Station.Mega;
using Xunit;

namespace DarkSpace.Tests.Unit;

public class MegaHubDistrictTests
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

    private static MegaHubLayout Pockets(MegaStationPlan plan, MegaHubLayoutOptions? options = null)
        => MegaHubLayoutBuilder.Build(plan, options);

    private static MegaHubDistrictPlan District(MegaStationPlan plan, MegaHubDistrictOptions? options = null)
        => MegaHubDistrictBuilder.Build(plan, options);

    private static string Fingerprint(MegaHubDistrictPlan plan)
    {
        var sb = new StringBuilder(8192);
        sb.Append(plan.Bounds.MinX).Append(',').Append(plan.Bounds.MaxX).Append(',')
            .Append(plan.Bounds.MinZ).Append(',').Append(plan.Bounds.MaxZ).Append('|')
            .Append(plan.LevelCount).Append('|').Append(plan.LevelHeightMeters).Append('\n');
        foreach (MegaHubSectionSpec section in plan.Sections)
        {
            sb.Append(section.Index).Append('|').Append(section.SectionId).Append('|').Append(section.Kind).Append('|')
                .Append(section.Rect.MinX).Append(',').Append(section.Rect.MaxX).Append(',')
                .Append(section.Rect.MinZ).Append(',').Append(section.Rect.MaxZ).Append('|')
                .Append(section.Level).Append('|').Append(section.FloorY).Append('|').Append(section.EndFloorY)
                .Append('|').Append(section.Height).Append('|').Append(section.Title).Append('|')
                .Append(section.DeckCode).Append('|').Append(section.MeshUnits).Append('\n');
        }

        foreach (MegaHubDistrictRoom room in plan.Rooms)
        {
            sb.Append(room.Index).Append('|').Append(room.SiteId).Append('|').Append(room.Level).Append('|')
                .Append(room.FloorY).Append('|').Append(room.Rect.MinX).Append(',').Append(room.Rect.MaxX).Append(',')
                .Append(room.Rect.MinZ).Append(',').Append(room.Rect.MaxZ).Append('|').Append(room.DoorSide)
                .Append('|').Append(room.CorridorId).Append('|').Append(room.DoorCenter).Append('|')
                .Append(room.DoorWidth).Append('|').Append(room.DoorHeight).Append('|').Append(room.MegaRoomId)
                .Append('|').Append(room.Kind).Append('|').Append(room.Code).Append('|').Append(room.Name).Append('|')
                .Append(room.SignText).Append('|').Append(room.DeckCode).Append('|').Append(room.DeckIndex).Append('|')
                .Append(room.MappingStatus).Append('|').Append(room.IsSecret).Append('|').Append(room.RoomAnchorValue)
                .Append('|').Append(room.ChunkAnchorValue).Append('|').Append(room.ChunkIndex).Append('|')
                .Append(room.AnchorStableKey).Append('|').Append(room.LightColor.R).Append(',')
                .Append(room.LightColor.G).Append(',').Append(room.LightColor.B).Append('|')
                .Append(room.LightLevelPercent).Append('|').Append(room.MeshUnits).Append('|').Append(room.SeedSalt)
                .Append('\n');
        }

        foreach (MegaHubDistrictLink link in plan.Links)
        {
            sb.Append(link.Index).Append('|').Append(link.FromId).Append('|').Append(link.ToId).Append('|')
                .Append(link.Kind).Append('|').Append(link.FromSide).Append('|').Append(link.ToSide).Append('|')
                .Append(link.CenterX).Append(',').Append(link.CenterZ).Append('|').Append(link.Width).Append('|')
                .Append(link.Height).Append('|').Append(link.FloorY).Append('\n');
        }

        foreach (MegaHubWayfindingSign sign in plan.Signs)
        {
            sb.Append(sign.Index).Append('|').Append(sign.SignId).Append('|').Append(sign.SectionId).Append('|')
                .Append(sign.Level).Append('|').Append(sign.X).Append(',').Append(sign.Y).Append(',')
                .Append(sign.Z).Append('|').Append(sign.YawDegrees).Append('|').Append(sign.Text).Append('\n');
        }

        return sb.ToString();
    }

    [Fact]
    public void District_IsDeterministicAndAddsRoomsBeyondCuratedPockets()
    {
        MegaStationPlan plan = Generate(141);
        MegaHubDistrictPlan first = District(plan);
        MegaHubDistrictPlan second = District(plan);
        MegaHubLayout pockets = Pockets(plan);

        Assert.Equal(Fingerprint(first), Fingerprint(second));
        Assert.Equal(MegaHubDistrictBuilder.MaxRoomCount, first.RoomCount);
        Assert.True(first.RoomCount > pockets.PocketCount);
        Assert.Equal(first.RoomCount, first.Directory.Count);
        Assert.Equal(first.RoomCount, first.Rooms.Select(room => room.MegaRoomId).Distinct().Count());
        Assert.Equal(first.RoomCount, first.Rooms.Select(room => room.Code).Distinct().Count());

        var pocketRooms = new HashSet<int>(pockets.Pockets.Select(pocket => pocket.MegaRoomId));
        Assert.All(first.Rooms, room => Assert.DoesNotContain(room.MegaRoomId, pocketRooms));
        Assert.All(first.Rooms, room => Assert.InRange(room.MegaRoomId, 0, plan.Rooms.Count - 1));
    }

    [Fact]
    public void District_DifferentSeedsProduceDifferentRoomAssignments()
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (int seed = 0; seed < 8; seed++)
        {
            MegaHubDistrictPlan district = District(Generate(150 + seed));
            seen.Add(string.Join(",", district.Rooms.Select(room => room.MegaRoomId)));
        }

        Assert.True(seen.Count > 1, "Район обязан зависеть от сида станции.");
    }

    [Fact]
    public void District_PlacementDoesNotOverlapLegacyHubPocketsOrItself()
    {
        MegaStationPlan plan = Generate(142);
        MegaHubLayout pockets = Pockets(plan);
        MegaHubDistrictPlan district = District(plan);
        MegaHubPocketRect bounds = district.Bounds;

        var occupied = new List<(string Id, MegaHubPocketRect Rect)>();
        foreach (MegaHubSectionSpec section in district.Sections)
        {
            Assert.True(section.Rect.IsValid(), section.SectionId);
            occupied.Add((section.SectionId, section.Rect));
        }

        foreach (MegaHubDistrictRoom room in district.Rooms)
        {
            Assert.True(room.Rect.IsValid(), room.SiteId);
            occupied.Add((room.SiteId, room.Rect));
        }

        for (int i = 0; i < occupied.Count; i++)
        {
            (string id, MegaHubPocketRect rect) = occupied[i];
            Assert.InRange(rect.MinX, bounds.MinX, bounds.MaxX);
            Assert.InRange(rect.MaxX, bounds.MinX, bounds.MaxX);
            Assert.InRange(rect.MinZ, bounds.MinZ, bounds.MaxZ);
            Assert.InRange(rect.MaxZ, bounds.MinZ, bounds.MaxZ);

            foreach (MegaHubPocketRect legacy in MegaHubDistrictBuilder.LegacyZoneRects)
            {
                Assert.False(rect.Overlaps(legacy), $"{id} пересекает legacy-зону хаба.");
            }

            foreach (MegaHubPocketSpec pocket in pockets.Pockets)
            {
                Assert.False(rect.Overlaps(pocket.Rect), $"{id} пересекает отсек {pocket.SiteId}.");
            }

            for (int j = i + 1; j < occupied.Count; j++)
            {
                Assert.False(rect.Overlaps(occupied[j].Rect), $"{id} пересекает {occupied[j].Id}.");
            }
        }
    }

    [Fact]
    public void District_WellKnownLegacyFootprintMatchesHubLayout()
    {
        Assert.Equal(11, MegaHubDistrictBuilder.LegacyZoneRects.Count);
        Assert.Contains(MegaHubDistrictBuilder.LegacyZoneRects, rect => rect.Equals(new MegaHubPocketRect(-6.0f, 6.0f, -7.0f, 5.0f)));
        Assert.Contains(MegaHubDistrictBuilder.LegacyZoneRects, rect => rect.Equals(new MegaHubPocketRect(11.4f, 18.2f, 5.6f, 11.4f)));
    }

    [Fact]
    public void District_EveryRoomHasExactlyOneWalkableDoorOntoItsCorridor()
    {
        MegaHubDistrictPlan district = District(Generate(143));

        Assert.Equal(district.RoomCount + 2, district.DoorCount);
        Assert.True(district.OpeningCount >= 5);
        Assert.Equal(district.Sections.Count + district.RoomCount, district.Signs.Count);

        foreach (MegaHubDistrictRoom room in district.Rooms)
        {
            List<MegaHubDistrictLink> doors = district.Links
                .Where(link => link.Kind == MegaHubDistrictLinkKind.RoomDoor
                    && string.Equals(link.ToId, room.SiteId, StringComparison.Ordinal)
                    && string.Equals(link.FromId, room.CorridorId, StringComparison.Ordinal))
                .ToList();
            Assert.Single(doors);
            MegaHubDistrictLink door = doors[0];
            Assert.Equal(room.DoorWidth, door.Width);
            Assert.Equal(room.DoorHeight, door.Height);
            Assert.Equal(room.FloorY, door.FloorY);
            Assert.Equal(room.DoorX, door.CenterX);
            Assert.Equal(room.DoorZ, door.CenterZ);
            Assert.Equal(MegaHubDistrictBuilder.CorridorSideFor(room), door.FromSide);
            Assert.Equal(room.DoorSide, door.ToSide);

            Assert.InRange(room.DoorWidth, MegaHubLayoutBuilder.MinDoorWidthMeters, MegaHubLayoutBuilder.MaxDoorWidthMeters);
            Assert.Equal(MegaHubDistrictBuilder.DoorHeightMeters, room.DoorHeight);

            MegaHubSectionSpec corridor = Assert.IsType<MegaHubSectionSpec>(district.FindSection(room.CorridorId));
            Assert.Equal(room.Level, corridor.Level);
            bool horizontal = room.DoorSide is MegaHubPocketSide.North or MegaHubPocketSide.South;
            float roomSideMin = horizontal ? room.Rect.MinX : room.Rect.MinZ;
            float roomSideMax = horizontal ? room.Rect.MaxX : room.Rect.MaxZ;
            Assert.InRange(room.DoorCenter - (room.DoorWidth * 0.5f), roomSideMin, roomSideMax);
            Assert.InRange(room.DoorCenter + (room.DoorWidth * 0.5f), roomSideMin, roomSideMax);

            float corridorSideMin = horizontal ? corridor.Rect.MinX : corridor.Rect.MinZ;
            float corridorSideMax = horizontal ? corridor.Rect.MaxX : corridor.Rect.MaxZ;
            Assert.InRange(room.DoorCenter - (room.DoorWidth * 0.5f), corridorSideMin, corridorSideMax);
            Assert.InRange(room.DoorCenter + (room.DoorWidth * 0.5f), corridorSideMin, corridorSideMax);

            // Дверь стоит на общей плоскости стены: комната начинается ровно на стене коридора.
            switch (room.DoorSide)
            {
                case MegaHubPocketSide.East:
                    Assert.Equal(corridor.Rect.MinX, room.Rect.MaxX);
                    break;
                case MegaHubPocketSide.West:
                    Assert.Equal(corridor.Rect.MaxX, room.Rect.MinX);
                    break;
                case MegaHubPocketSide.North:
                    Assert.Equal(corridor.Rect.MaxZ, room.Rect.MinZ);
                    break;
                default:
                    Assert.Equal(corridor.Rect.MinZ, room.Rect.MaxZ);
                    break;
            }
        }
    }

    [Fact]
    public void District_ConnectivityGraphReachesEverySectionAndRoom()
    {
        MegaHubDistrictPlan district = District(Generate(144));
        Assert.True(district.IsConnectedFrom("legacy:" + MegaHubDistrictBuilder.WestGateLegacyZoneId));
        Assert.True(district.IsConnectedFrom("legacy:" + MegaHubDistrictBuilder.EastGateLegacyZoneId));
        Assert.True(district.IsConnectedFrom("ring_south"));
        Assert.False(district.IsConnectedFrom("legacy:nowhere"));

        // Каждая секция района связана хотя бы одной связью: изолированных «комнат-пустышек» нет.
        foreach (MegaHubSectionSpec section in district.Sections)
        {
            Assert.Contains(district.Links, link =>
                string.Equals(link.FromId, section.SectionId, StringComparison.Ordinal)
                || string.Equals(link.ToId, section.SectionId, StringComparison.Ordinal));
        }

        // Кольцо соединено с залом двумя независимыми входами (канцелярия и кубрик).
        Assert.Contains(district.Links, link => link.Kind == MegaHubDistrictLinkKind.Gate
            && string.Equals(link.ToId, "legacy:mission_office", StringComparison.Ordinal));
        Assert.Contains(district.Links, link => link.Kind == MegaHubDistrictLinkKind.Gate
            && string.Equals(link.ToId, "legacy:crew_quarters", StringComparison.Ordinal));
    }

    [Fact]
    public void District_AnchorsMatchSeamlessBindingAndStayUnique()
    {
        MegaStationPlan plan = Generate(145);
        MegaStationHubPlan hub = MegaStationHubAdapter.Build(plan);
        MegaStationSeamlessBinding binding = MegaStationSeamlessBinding.Create(plan);
        MegaHubDistrictPlan district = MegaHubDistrictBuilder.Build(plan, hub, binding, Pockets(plan));

        var anchors = new HashSet<ulong>();
        foreach (MegaHubDistrictRoom room in district.Rooms)
        {
            Assert.Equal(binding.RoomAnchorId(room.MegaRoomId).Value, room.RoomAnchorValue);
            Assert.Equal(binding.RoomAnchors[room.MegaRoomId].StableKey, room.AnchorStableKey);
            Assert.True(anchors.Add(room.RoomAnchorValue));
            Assert.InRange(room.ChunkIndex, 0, plan.Streaming.Chunks.Count - 1);
            Assert.Equal(binding.ChunkAnchorId(room.ChunkIndex).Value, room.ChunkAnchorValue);
            Assert.Contains(room.MegaRoomId, plan.Streaming.Chunks[room.ChunkIndex].RoomIds);
            MegaHubRoomMapping mapping = hub.Rooms[room.MegaRoomId];
            Assert.Equal(mapping.Status, room.MappingStatus);
            Assert.Equal(mapping.Code, room.Code);
            Assert.Equal(mapping.Name, room.Name);
            Assert.False(string.IsNullOrWhiteSpace(room.SignText));
            Assert.False(string.IsNullOrWhiteSpace(room.DeckCode));
            Assert.InRange(room.LightLevelPercent, 1, 100);
        }

        Assert.NotEmpty(district.StreamingChunkIndices);
        Assert.All(district.StreamingChunkIndices, chunk => Assert.InRange(chunk, 0, plan.Streaming.Chunks.Count - 1));
    }

    [Fact]
    public void District_LowSpecBudgetsStayTightAndScaleWithQuality()
    {
        MegaStationPlan plan = Generate(146);
        MegaHubDistrictPlan low = District(plan);
        Assert.True(low.IsWithinLowSpecBudget);
        Assert.All(low.Rooms, room =>
            Assert.InRange(room.MeshUnits, 1, MegaHubDistrictBuilder.LowSpecMaxMeshUnitsPerRoom));
        Assert.InRange(low.TotalMeshUnits, 1, MegaHubDistrictBuilder.LowSpecMaxDistrictMeshUnits);
        Assert.All(low.Sections, section => Assert.InRange(section.MeshUnits, 1, 64));

        MegaHubDistrictPlan high = District(plan, new MegaHubDistrictOptions { LowSpec = false });
        Assert.True(high.TotalMeshUnits > low.TotalMeshUnits);
        Assert.All(high.Rooms, room => Assert.InRange(
            room.MeshUnits,
            MegaHubDistrictBuilder.LowSpecMaxMeshUnitsPerRoom,
            MegaHubDistrictBuilder.HighDetailMaxMeshUnitsPerRoom));
        Assert.InRange(high.TotalMeshUnits, 1, MegaHubDistrictBuilder.HighDetailMaxDistrictMeshUnits);
        Assert.Equal(low.RoomCount, high.RoomCount);
    }

    [Fact]
    public void District_UpperDeckIsReachedByWalkableRamp()
    {
        MegaHubDistrictPlan district = District(Generate(147));
        Assert.Equal(2, district.LevelCount);
        Assert.Equal(MegaHubDistrictBuilder.LevelHeightMeters, district.LevelHeightMeters);

        MegaHubSectionSpec ramp = Assert.Single(district.Sections, section => section.IsRamp);
        Assert.Equal(0.0f, ramp.FloorY);
        Assert.Equal(MegaHubDistrictBuilder.LevelHeightMeters, ramp.EndFloorY);
        float run = ramp.Rect.Width;
        float rise = ramp.EndFloorY - ramp.FloorY;
        float slopeDegrees = MathF.Atan2(rise, run) * 180.0f / MathF.PI;
        Assert.InRange(slopeDegrees, 5.0f, 40.0f);

        MegaHubSectionSpec gallery = Assert.IsType<MegaHubSectionSpec>(district.FindSection("gallery"));
        Assert.Equal(1, gallery.Level);
        Assert.Equal(MegaHubDistrictBuilder.LevelHeightMeters, gallery.FloorY);
        Assert.Equal(ramp.Rect.MaxX, gallery.Rect.MinX);
        Assert.Equal(ramp.Rect.MinZ, gallery.Rect.MinZ);
        Assert.Equal(ramp.Rect.MaxZ, gallery.Rect.MaxZ);

        Assert.Contains(district.Links, link => link.Kind == MegaHubDistrictLinkKind.RampFoot
            && string.Equals(link.ToId, ramp.SectionId, StringComparison.Ordinal));
        Assert.Contains(district.Links, link => link.Kind == MegaHubDistrictLinkKind.RampTop
            && string.Equals(link.ToId, gallery.SectionId, StringComparison.Ordinal));

        List<MegaHubDistrictRoom> upper = district.Rooms.Where(room => room.Level == 1).ToList();
        Assert.NotEmpty(upper);
        Assert.All(upper, room =>
        {
            Assert.Equal(MegaHubDistrictBuilder.LevelHeightMeters, room.FloorY);
            Assert.Equal("gallery", room.CorridorId);
        });
        Assert.All(district.Rooms.Where(room => room.Level == 0), room => Assert.Equal(0.0f, room.FloorY));
        Assert.All(district.Rooms, room => Assert.InRange(room.Level, 0, 1));
    }

    [Fact]
    public void District_UpperDeckCanBeDisabledForSingleLevelHubs()
    {
        MegaHubDistrictPlan flat = District(Generate(148), new MegaHubDistrictOptions { EnableUpperDeck = false });
        Assert.Equal(1, flat.LevelCount);
        Assert.DoesNotContain(flat.Sections, section => section.IsRamp);
        Assert.All(flat.Rooms, room => Assert.Equal(0, room.Level));
        Assert.Equal(MegaHubDistrictBuilder.GroundRoomSlotCount, flat.RoomCount);
        Assert.True(flat.IsWithinLowSpecBudget);
        Assert.True(flat.IsConnectedFrom("legacy:" + MegaHubDistrictBuilder.WestGateLegacyZoneId));
    }

    [Fact]
    public void District_WayfindingSignsCoverRoutesAndDoors()
    {
        MegaHubDistrictPlan district = District(Generate(149));
        Assert.Equal(district.Signs.Count, district.Signs.Select(sign => sign.SignId).Distinct().Count());
        Assert.All(district.Signs, sign =>
        {
            Assert.False(string.IsNullOrWhiteSpace(sign.SignId));
            Assert.False(string.IsNullOrWhiteSpace(sign.Text));
            Assert.True(IsAscii(sign.SignId), sign.SignId);
            Assert.InRange(sign.YawDegrees, -360.0f, 360.0f);
        });

        foreach (MegaHubDistrictRoom room in district.Rooms)
        {
            MegaHubWayfindingSign sign = Assert.Single(
                district.Signs,
                candidate => string.Equals(candidate.SectionId, room.SiteId, StringComparison.Ordinal));
            Assert.Equal("door_" + room.SiteId, sign.SignId);
            Assert.Equal(room.Code, sign.Text);
            Assert.Equal(room.Level, sign.Level);
            Assert.Equal(room.FloorY + 2.62f, sign.Y, 3);
        }

        foreach (MegaHubSectionSpec section in district.Sections)
        {
            Assert.Contains(district.Signs, sign => string.Equals(sign.SignId, "route_" + section.SectionId, StringComparison.Ordinal));
        }

        Assert.Contains(district.Signs, sign => sign.Level == 0);
        Assert.Contains(district.Signs, sign => sign.Level == 1);
        Assert.Contains(district.Signs, sign => sign.Text.Contains("ПАНДУС", StringComparison.Ordinal));
        Assert.Contains(district.Signs, sign => sign.Text.Contains("ГАЛЕРЕЯ", StringComparison.Ordinal));
    }

    [Fact]
    public void District_LegacyWallsCarryMatchingWalkableGateOpenings()
    {
        string? root = FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root), "Не найден корень репозитория (DarkSpace.sln).");
        string roomsSource = File.ReadAllText(Path.Combine(root!, "src", "Gameplay", "Station", "StationHubView.Rooms.cs"));
        MegaHubDistrictPlan district = District(Generate(151));

        List<MegaHubDistrictLink> gates = district.Links
            .Where(link => link.Kind == MegaHubDistrictLinkKind.Gate)
            .ToList();
        Assert.Equal(2, gates.Count);
        foreach (MegaHubDistrictLink gate in gates)
        {
            bool horizontal = gate.ToSide is MegaHubPocketSide.North or MegaHubPocketSide.South;
            float center = horizontal ? gate.CenterX : gate.CenterZ;
            float min = center - (gate.Width * 0.5f);
            float max = center + (gate.Width * 0.5f);
            string aperture = string.Create(
                CultureInfo.InvariantCulture,
                $"({min.ToString("0.0##", CultureInfo.InvariantCulture)}f, {max.ToString("0.0##", CultureInfo.InvariantCulture)}f, MegaHubDoorTop)");
            Assert.Contains(aperture, roomsSource, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void District_SectionWallsGetMatchingOpeningsForEveryPassageAndDoor()
    {
        MegaHubDistrictPlan district = District(Generate(155));
        foreach (MegaHubDistrictLink link in district.Links)
        {
            MegaHubSectionSpec? from = district.FindSection(link.FromId);
            if (from != null)
            {
                AssertOpening(district, from, link, link.FromSide);
            }

            MegaHubSectionSpec? to = district.FindSection(link.ToId);
            if (to != null)
            {
                AssertOpening(district, to, link, link.ToSide);
            }
        }

        // Полноразмерные проходы: проём занимает всю стену на всю высоту — стена не строится.
        AssertFullSideOpening(district, "ring_west", MegaHubPocketSide.South);
        AssertFullSideOpening(district, "ramp_landing", MegaHubPocketSide.North);
        AssertFullSideOpening(district, "ramp_landing", MegaHubPocketSide.East);
        AssertFullSideOpening(district, "gallery", MegaHubPocketSide.West);
        AssertFullSideOpening(district, "gate_west", MegaHubPocketSide.West);
        AssertFullSideOpening(district, "gate_east", MegaHubPocketSide.East);

        // Северная стена южного кольца прорезана только под две руки кольца, середина остаётся стеной.
        List<MegaHubWallOpening> ringNorth = district.WallOpenings("ring_south")
            .Where(opening => opening.Side == MegaHubPocketSide.North)
            .ToList();
        Assert.Equal(2, ringNorth.Count);
        Assert.All(ringNorth, opening => Assert.Equal(MegaHubDistrictBuilder.CorridorHeightMeters, opening.Top));
    }

    private static void AssertOpening(
        MegaHubDistrictPlan district,
        MegaHubSectionSpec section,
        MegaHubDistrictLink link,
        MegaHubPocketSide side)
    {
        bool horizontal = side is MegaHubPocketSide.North or MegaHubPocketSide.South;
        float center = horizontal ? link.CenterX : link.CenterZ;
        MegaHubWallOpening? found = null;
        foreach (MegaHubWallOpening opening in district.WallOpenings(section.SectionId))
        {
            if (opening.Side == side && MathF.Abs(((opening.Min + opening.Max) * 0.5f) - center) < 0.001f)
            {
                found = opening;
            }
        }

        Assert.True(found.HasValue, $"{section.SectionId}: нет проёма на стороне {side} для связи {link.Kind}.");
        MegaHubWallOpening aperture = found!.Value;
        Assert.Equal(link.Width, aperture.Max - aperture.Min, 3);
        Assert.Equal(link.Height, aperture.Top, 3);
        Assert.Equal(0.0f, aperture.Bottom, 3);
        float sideMin = horizontal ? section.Rect.MinX : section.Rect.MinZ;
        float sideMax = horizontal ? section.Rect.MaxX : section.Rect.MaxZ;
        Assert.InRange(aperture.Min, sideMin - 0.001f, sideMax + 0.001f);
        Assert.InRange(aperture.Max, sideMin - 0.001f, sideMax + 0.001f);
    }

    private static void AssertFullSideOpening(
        MegaHubDistrictPlan district,
        string sectionId,
        MegaHubPocketSide side)
    {
        MegaHubSectionSpec section = Assert.IsType<MegaHubSectionSpec>(district.FindSection(sectionId));
        bool horizontal = side is MegaHubPocketSide.North or MegaHubPocketSide.South;
        float min = horizontal ? section.Rect.MinX : section.Rect.MinZ;
        float max = horizontal ? section.Rect.MaxX : section.Rect.MaxZ;
        List<MegaHubWallOpening> openings = district.WallOpenings(sectionId)
            .Where(opening => opening.Side == side)
            .ToList();
        Assert.Contains(openings, opening =>
            MathF.Abs(opening.Min - min) < 0.01f
            && MathF.Abs(opening.Max - max) < 0.01f
            && opening.Top >= section.Height - 0.01f
            && opening.Bottom <= 0.01f);
    }

    [Fact]
    public void District_RejectsMisuseAndForeignBindings()
    {
        MegaStationPlan plan = Generate(152);
        MegaStationHubPlan hub = MegaStationHubAdapter.Build(plan);
        MegaHubLayout pockets = Pockets(plan);
        Assert.Throws<ArgumentNullException>(() => MegaHubDistrictBuilder.Build((MegaStationPlan)null!));
        Assert.Throws<ArgumentNullException>(() => MegaHubDistrictBuilder.Build(plan, null!, MegaStationSeamlessBinding.Create(plan), pockets));
        Assert.Throws<ArgumentNullException>(() => MegaHubDistrictBuilder.Build(plan, hub, null!, pockets));
        Assert.Throws<ArgumentNullException>(() => MegaHubDistrictBuilder.Build(plan, hub, MegaStationSeamlessBinding.Create(plan), null!));
        Assert.Throws<ArgumentException>(() => MegaHubDistrictBuilder.Build(
            plan,
            hub,
            MegaStationSeamlessBinding.Create(Generate(153)),
            pockets));
    }

    [Fact]
    public void District_FindZoneAndRoomHelpersResolveEverySlot()
    {
        MegaHubDistrictPlan district = District(Generate(154));
        foreach (MegaHubDistrictRoom room in district.Rooms)
        {
            Assert.Equal(room.ZoneId, district.FindZoneId(room.Rect.CenterX, room.Rect.CenterZ, room.Level));
            MegaHubDistrictRoom? found = district.FindRoomByCode(room.Code);
            Assert.NotNull(found);
            Assert.Equal(room.SiteId, found!.SiteId);
        }

        foreach (MegaHubSectionSpec section in district.Sections)
        {
            Assert.Equal(section.ZoneId, district.FindZoneId(section.Rect.CenterX, section.Rect.CenterZ, section.Level));
        }

        Assert.Equal(string.Empty, district.FindZoneId(1000.0f, 1000.0f, 0));
        Assert.Null(district.FindRoomByCode("NOPE-99"));
        Assert.Null(district.FindSection("nope"));
        Assert.StartsWith("mega:route:", district.Sections[0].ZoneId, StringComparison.Ordinal);
        Assert.StartsWith("mega:", district.Rooms[0].ZoneId, StringComparison.Ordinal);
    }

    [Fact]
    public void District_LegacyGateWallsAreNotDuplicatedByDistrictSections()
    {
        // Ворота в legacy-комнату — это её собственная стена: район не должен строить на той же
        // плоскости вторую перемычку/наличник (совпадающие грани → z-fighting и «двойная дверь»).
        MegaHubDistrictPlan district = District(Generate(156));
        List<MegaHubDistrictLink> gates = district.Links
            .Where(link => link.Kind == MegaHubDistrictLinkKind.Gate)
            .ToList();
        Assert.Equal(2, gates.Count);

        foreach (MegaHubDistrictLink gate in gates)
        {
            MegaHubSectionSpec? section = district.FindSection(gate.FromId);
            Assert.NotNull(section);
            MegaHubPocketSide gateSide = gate.FromSide;

            // Сторона ворот помечена планом, и это единственная «стена-в-стену» секции.
            Assert.True(district.IsLegacyGateSide(gate.FromId, gateSide));
            int marked = 0;
            foreach (MegaHubPocketSide side in new[]
                     {
                         MegaHubPocketSide.North, MegaHubPocketSide.South,
                         MegaHubPocketSide.West, MegaHubPocketSide.East,
                     })
            {
                if (district.IsLegacyGateSide(gate.FromId, side))
                {
                    marked++;
                    Assert.Equal(gateSide, side);
                }
            }

            Assert.Equal(1, marked);

            // Проём в стене ворот занимает всю её длину: всё, что там было бы построено, — дубликат.
            AssertSideFullyOpenAlongWall(district, section!, gateSide);

            // Стена legacy-комнаты вдоль того же направления шире ворот: она полностью закрывает
            // проём и перемычку, поэтому пропуск стены района не оставляет дыры.
            bool horizontal = gateSide is MegaHubPocketSide.North or MegaHubPocketSide.South;
            float gateMin = horizontal ? section!.Rect.MinX : section!.Rect.MinZ;
            float gateMax = horizontal ? section!.Rect.MaxX : section!.Rect.MaxZ;
            bool covered = MegaHubDistrictBuilder.LegacyZoneRects.Any(rect => horizontal
                ? rect.MinX <= gateMin + 0.001f && rect.MaxX >= gateMax - 0.001f
                : rect.MinZ <= gateMin + 0.001f && rect.MaxZ >= gateMax - 0.001f);
            Assert.True(covered, $"{gate.FromId}: стена legacy-комнаты не покрывает ворота целиком.");
        }

        // Прочие стены секций остаются стенами: без пометки «ворота» их строить нужно.
        foreach (MegaHubSectionSpec section in district.Sections)
        {
            int realWalls = 0;
            foreach (MegaHubPocketSide side in new[]
                     {
                         MegaHubPocketSide.North, MegaHubPocketSide.South,
                         MegaHubPocketSide.West, MegaHubPocketSide.East,
                     })
            {
                if (!district.IsLegacyGateSide(section.SectionId, side) && !HasFullSideOpening(district, section, side))
                {
                    realWalls++;
                }
            }

            Assert.True(realWalls > 0, $"{section.SectionId}: не осталось ни одной настоящей стены.");
        }

        // Нулевые/чужие идентификаторы не помечаются как ворота.
        Assert.False(district.IsLegacyGateSide(null, MegaHubPocketSide.East));
        Assert.False(district.IsLegacyGateSide(string.Empty, MegaHubPocketSide.East));
        Assert.False(district.IsLegacyGateSide("nope", MegaHubPocketSide.East));
    }

    /// <summary>Проём занимает всю длину стены (по низу стена не строится, остаётся только перемычка).</summary>
    private static void AssertSideFullyOpenAlongWall(
        MegaHubDistrictPlan district,
        MegaHubSectionSpec section,
        MegaHubPocketSide side)
    {
        bool horizontal = side is MegaHubPocketSide.North or MegaHubPocketSide.South;
        float min = horizontal ? section.Rect.MinX : section.Rect.MinZ;
        float max = horizontal ? section.Rect.MaxX : section.Rect.MaxZ;
        List<MegaHubWallOpening> openings = district.WallOpenings(section.SectionId)
            .Where(opening => opening.Side == side)
            .ToList();
        Assert.Contains(openings, opening =>
            MathF.Abs(opening.Min - min) < 0.01f && MathF.Abs(opening.Max - max) < 0.01f);
    }

    private static bool HasFullSideOpening(MegaHubDistrictPlan district, MegaHubSectionSpec section, MegaHubPocketSide side)
    {
        bool horizontal = side is MegaHubPocketSide.North or MegaHubPocketSide.South;
        float min = horizontal ? section.Rect.MinX : section.Rect.MinZ;
        float max = horizontal ? section.Rect.MaxX : section.Rect.MaxZ;
        foreach (MegaHubWallOpening opening in district.WallOpenings(section.SectionId))
        {
            if (opening.Side == side
                && MathF.Abs(opening.Min - min) < 0.01f
                && MathF.Abs(opening.Max - max) < 0.01f
                && opening.Top >= section.Height - 0.01f)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsAscii(string text)
    {
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] > 127)
            {
                return false;
            }
        }

        return true;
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
