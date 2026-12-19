using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using DarkSpace.Core.Station.Mega;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Многоярусный хаб: третья палуба, шахта лифта, лестница, достижимость комнат, отсутствие двойных
/// стен/дыр, детерминизм плана и схемы, движение кабины и правила LOD.
/// </summary>
public class HubMultideckTests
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

    private static MegaHubDistrictOptions ThirdDeck(bool lowSpec = true)
        => new() { LowSpec = lowSpec, EnableUpperDeck = true, EnableThirdDeck = true };

    private static MegaHubDistrictPlan District(MegaStationPlan plan, MegaHubDistrictOptions? options = null)
        => MegaHubDistrictBuilder.Build(plan, options ?? ThirdDeck());

    private static string DistrictFingerprint(MegaHubDistrictPlan plan)
    {
        var sb = new StringBuilder(16384);
        sb.Append(plan.LevelCount).Append('|').Append(plan.Bounds.MinX).Append(',').Append(plan.Bounds.MaxX)
            .Append(',').Append(plan.Bounds.MinZ).Append(',').Append(plan.Bounds.MaxZ).Append('\n');
        foreach (MegaHubSectionSpec section in plan.Sections)
        {
            sb.Append(section.SectionId).Append('|').Append(section.Kind).Append('|').Append(section.Level).Append('|')
                .Append(section.FloorY).Append('|').Append(section.EndFloorY).Append('|')
                .Append(section.Rect.MinX).Append(',').Append(section.Rect.MaxX).Append(',')
                .Append(section.Rect.MinZ).Append(',').Append(section.Rect.MaxZ).Append('\n');
        }

        foreach (MegaHubDistrictRoom room in plan.Rooms)
        {
            sb.Append(room.SiteId).Append('|').Append(room.Level).Append('|').Append(room.FloorY).Append('|')
                .Append(room.Rect.MinX).Append(',').Append(room.Rect.MaxX).Append(',')
                .Append(room.Rect.MinZ).Append(',').Append(room.Rect.MaxZ).Append('|')
                .Append(room.MegaRoomId).Append('|').Append(room.Code).Append('|').Append(room.CorridorId).Append('\n');
        }

        foreach (MegaHubDistrictLink link in plan.Links)
        {
            sb.Append(link.FromId).Append('|').Append(link.ToId).Append('|').Append(link.Kind).Append('|')
                .Append(link.CenterX).Append(',').Append(link.CenterZ).Append('|').Append(link.Width).Append('|')
                .Append(link.Height).Append('|').Append(link.FloorY).Append('\n');
        }

        return sb.ToString();
    }

    private static HubAsBuiltScheme Scheme(MegaStationPlan plan, MegaHubDistrictPlan district, out MegaHubLayout pockets)
    {
        pockets = MegaHubLayoutBuilder.Build(plan);
        return HubAsBuiltSchemeBuilder.Build(plan, pockets, district);
    }

    [Fact]
    public void District_ThirdDeckIsBuiltWithLiftAndStairs()
    {
        MegaStationPlan plan = Generate(301);
        MegaHubDistrictPlan district = District(plan);

        Assert.Equal(3, district.LevelCount);
        Assert.Equal(MegaHubDistrictBuilder.LevelHeightMeters * 2.0f, MegaHubDistrictBuilder.ThirdDeckFloorY, 3);
        Assert.Equal(1, district.LiftCount);
        Assert.Equal(1, district.StairCount);

        MegaHubSectionSpec groundLobby = Assert.IsType<MegaHubSectionSpec>(
            district.FindSection(MegaHubDistrictBuilder.LiftLobbyGroundSectionId));
        Assert.Equal(0, groundLobby.Level);
        Assert.Equal(0.0f, groundLobby.FloorY);

        MegaHubSectionSpec upperLobby = Assert.IsType<MegaHubSectionSpec>(
            district.FindSection(MegaHubDistrictBuilder.LiftLobbyUpperSectionId));
        Assert.Equal(1, upperLobby.Level);
        Assert.Equal(MegaHubDistrictBuilder.LevelHeightMeters, upperLobby.FloorY);
        Assert.Equal(groundLobby.Rect, upperLobby.Rect);

        MegaHubSectionSpec stairs = Assert.IsType<MegaHubSectionSpec>(
            district.FindSection(MegaHubDistrictBuilder.StairsSectionId));
        Assert.True(stairs.IsStairs);
        Assert.Equal(1, stairs.Level);
        Assert.Equal(MegaHubDistrictBuilder.LevelHeightMeters, stairs.FloorY);
        Assert.Equal(MegaHubDistrictBuilder.ThirdDeckFloorY, stairs.EndFloorY);
        float slopeDegrees = MathF.Atan2(stairs.EndFloorY - stairs.FloorY, stairs.Rect.Depth) * 180.0f / MathF.PI;
        Assert.InRange(slopeDegrees, 5.0f, 46.0f);

        MegaHubSectionSpec landing = Assert.IsType<MegaHubSectionSpec>(
            district.FindSection(MegaHubDistrictBuilder.UpperLandingSectionId));
        Assert.Equal(2, landing.Level);
        Assert.Equal(MegaHubDistrictBuilder.ThirdDeckFloorY, landing.FloorY);

        MegaHubSectionSpec gallery = Assert.IsType<MegaHubSectionSpec>(
            district.FindSection(MegaHubDistrictBuilder.UpperGallerySectionId));
        Assert.Equal(2, gallery.Level);
        Assert.Equal(stairs.Rect.MaxZ, gallery.Rect.MinZ);
        Assert.Equal(gallery.Rect.MaxX, landing.Rect.MinX);
        Assert.Equal(gallery.Rect.MinZ, landing.Rect.MinZ);
        Assert.Equal(gallery.Rect.MaxZ, landing.Rect.MaxZ);

        List<MegaHubDistrictRoom> thirdDeckRooms = district.RoomsAtLevel(2);
        Assert.Equal(MegaHubDistrictBuilder.ThirdDeckRoomSlotCount, thirdDeckRooms.Count);
        Assert.All(thirdDeckRooms, room =>
        {
            Assert.Equal(MegaHubDistrictBuilder.ThirdDeckFloorY, room.FloorY);
            Assert.Equal(MegaHubDistrictBuilder.UpperGallerySectionId, room.CorridorId);
            Assert.Equal(MegaHubPocketSide.North, room.DoorSide);
            Assert.Equal(gallery.Rect.MaxZ, room.Rect.MinZ);
            Assert.Equal(MegaHubDistrictBuilder.DoorHeightMeters, room.DoorHeight);
        });

        Assert.Equal(MegaHubDistrictBuilder.MaxRoomCountWithThirdDeck, district.RoomCount);
        Assert.Equal(district.RoomCount, district.Rooms.Select(room => room.MegaRoomId).Distinct().Count());
        Assert.Equal(district.RoomCount, district.Rooms.Select(room => room.Code).Distinct().Count());
        Assert.Equal(district.Sections.Count + district.RoomCount, district.Signs.Count);
        Assert.True(district.IsWithinLowSpecBudget);
    }

    [Fact]
    public void District_ThirdDeckStaysInsideBoundsWithoutOverlapsOnItsLevel()
    {
        MegaStationPlan plan = Generate(302);
        MegaHubDistrictPlan district = District(plan);
        MegaHubPocketRect bounds = district.Bounds;

        for (int level = 0; level < district.LevelCount; level++)
        {
            var rects = new List<(string Id, MegaHubPocketRect Rect)>();
            foreach (MegaHubSectionSpec section in district.SectionsAtLevel(level))
            {
                Assert.True(section.Rect.IsValid(), section.SectionId);
                rects.Add((section.SectionId, section.Rect));
            }

            foreach (MegaHubDistrictRoom room in district.RoomsAtLevel(level))
            {
                Assert.True(room.Rect.IsValid(), room.SiteId);
                rects.Add((room.SiteId, room.Rect));
            }

            for (int i = 0; i < rects.Count; i++)
            {
                (string id, MegaHubPocketRect rect) = rects[i];
                Assert.InRange(rect.MinX, bounds.MinX, bounds.MaxX);
                Assert.InRange(rect.MaxX, bounds.MinX, bounds.MaxX);
                Assert.InRange(rect.MinZ, bounds.MinZ, bounds.MaxZ);
                Assert.InRange(rect.MaxZ, bounds.MinZ, bounds.MaxZ);

                foreach (MegaHubPocketRect legacy in MegaHubDistrictBuilder.LegacyZoneRects)
                {
                    Assert.False(rect.Overlaps(legacy), $"{id} пересекает legacy-зону хаба.");
                }

                for (int j = i + 1; j < rects.Count; j++)
                {
                    Assert.False(rect.Overlaps(rects[j].Rect), $"{id} пересекает {rects[j].Id} на ярусе {level}.");
                }
            }
        }

        // Площадки лифта стоят друг над другом — это единственное разрешённое совпадение в плане.
        MegaHubSectionSpec groundLobby = Assert.IsType<MegaHubSectionSpec>(
            district.FindSection(MegaHubDistrictBuilder.LiftLobbyGroundSectionId));
        MegaHubSectionSpec upperLobby = Assert.IsType<MegaHubSectionSpec>(
            district.FindSection(MegaHubDistrictBuilder.LiftLobbyUpperSectionId));
        Assert.Equal(groundLobby.Rect, upperLobby.Rect);
        Assert.NotEqual(groundLobby.Level, upperLobby.Level);
    }

    [Fact]
    public void District_ThirdDeckKeepsPerDeckLowSpecBudget()
    {
        MegaStationPlan plan = Generate(303);
        MegaHubDistrictPlan low = District(plan);
        Assert.True(low.IsWithinLowSpecBudget);
        for (int level = 0; level < low.LevelCount; level++)
        {
            Assert.InRange(low.LevelMeshUnits(level), 1, MegaHubDistrictBuilder.LowSpecMaxDistrictMeshUnits);
        }

        Assert.All(low.Rooms, room =>
            Assert.InRange(room.MeshUnits, 1, MegaHubDistrictBuilder.LowSpecMaxMeshUnitsPerRoom));
        Assert.All(low.Sections, section =>
            Assert.InRange(section.MeshUnits, 1, MegaHubDistrictBuilder.LowSpecMaxSectionMeshUnits));

        MegaHubDistrictPlan high = District(plan, ThirdDeck(lowSpec: false));
        Assert.True(high.IsWithinLowSpecBudget);
        Assert.Equal(low.RoomCount, high.RoomCount);
        Assert.True(high.TotalMeshUnits > low.TotalMeshUnits);

        HubAsBuiltScheme highScheme = HubAsBuiltSchemeBuilder.Build(
            plan,
            MegaHubLayoutBuilder.Build(plan),
            high);
        Assert.False(highScheme.IsLowSpec);
        Assert.True(highScheme.IsWithinLowSpecBudget);
    }

    [Fact]
    public void District_ThirdDeckCanBeDisabledForTwoDeckHubs()
    {
        MegaStationPlan plan = Generate(304);
        MegaHubDistrictPlan twoDecks = MegaHubDistrictBuilder.Build(plan, new MegaHubDistrictOptions
        {
            LowSpec = true,
            EnableUpperDeck = true,
            EnableThirdDeck = false,
        });

        Assert.Equal(2, twoDecks.LevelCount);
        Assert.Equal(MegaHubDistrictBuilder.MaxRoomCount, twoDecks.RoomCount);
        Assert.Equal(0, twoDecks.StairCount);
        Assert.Equal(0, twoDecks.LiftCount);
        Assert.Null(twoDecks.FindSection(MegaHubDistrictBuilder.UpperGallerySectionId));
        Assert.True(twoDecks.IsWithinLowSpecBudget);
        Assert.All(twoDecks.Rooms, room => Assert.InRange(room.Level, 0, 1));
    }

    [Fact]
    public void Scheme_ThirdDeckIsConnectedAndWalkableFromTheHall()
    {
        MegaStationPlan plan = Generate(305);
        MegaHubDistrictPlan district = District(plan);
        HubAsBuiltScheme scheme = Scheme(plan, district, out MegaHubLayout pockets);

        Assert.Equal(3, scheme.LevelCount);
        Assert.True(scheme.IsConnectedFrom(scheme.EntryAreaId));
        Assert.True(scheme.IsWithinLowSpecBudget);
        Assert.Empty(scheme.FindInvalidPassages());
        Assert.Empty(scheme.FindOverlappingAreas());
        Assert.Empty(scheme.FindDuplicatePassages());
        Assert.Empty(scheme.FindIsolatedAreas());
        Assert.Empty(scheme.FindCorridorDeadEnds());

        Assert.Equal(
            11 + pockets.PocketCount + district.Sections.Count + district.Rooms.Count,
            scheme.Areas.Count);
        Assert.Equal(10 + pockets.PocketCount + district.Links.Count, scheme.Passages.Count);

        HubAreaSpec upperRoom = scheme.Areas.First(area =>
            area.Kind == HubAreaKind.Room
            && area.Level == 2
            && area.MegaRoomId >= 0);
        List<string> route = scheme.Route(scheme.EntryAreaId, upperRoom.AreaId);
        Assert.NotEmpty(route);
        Assert.Contains("mega:route:" + MegaHubDistrictBuilder.LiftLobbyGroundSectionId, route);
        Assert.Contains("mega:route:" + MegaHubDistrictBuilder.LiftLobbyUpperSectionId, route);
        Assert.Contains("mega:route:" + MegaHubDistrictBuilder.StairsSectionId, route);

        List<HubPassageSpec> routePassages = new();
        for (int i = 1; i < route.Count; i++)
        {
            HubPassageSpec? passage = scheme.FindPassage(route[i - 1], route[i]);
            Assert.NotNull(passage);
            routePassages.Add(passage!);
        }

        Assert.Contains(routePassages, passage => passage.Kind == HubPassageKind.Lift);
        Assert.Contains(routePassages, passage => passage.Kind == HubPassageKind.Stair);

        HubCapsuleWalkResult walk = HubCapsuleWalk.Simulate(scheme, scheme.EntryAreaId, upperRoom.AreaId);
        Assert.True(walk.Success, walk.FailureReason);
        Assert.Equal(route.Count, walk.Steps.Count);
        Assert.Equal(2, walk.Steps[^1].Level);
        Assert.Contains(walk.Steps, step => step.Level == 2);
    }

    [Fact]
    public void Scheme_EveryThirdDeckRoomIsReachableByTheCapsule()
    {
        MegaStationPlan plan = Generate(306);
        MegaHubDistrictPlan district = District(plan);
        HubAsBuiltScheme scheme = Scheme(plan, district, out _);

        int visited = 0;
        foreach (HubAreaSpec area in scheme.Areas)
        {
            if (area.Kind != HubAreaKind.Room)
            {
                continue;
            }

            HubCapsuleWalkResult walk = HubCapsuleWalk.Simulate(scheme, scheme.EntryAreaId, area.AreaId);
            Assert.True(walk.Success, area.AreaId + ": " + walk.FailureReason);
            Assert.InRange(walk.Steps[^1].Level, 0, 2);
            visited++;
        }

        int thirdDeckRooms = scheme.Areas.Count(area => area.Kind == HubAreaKind.Room && area.Level == 2);
        Assert.Equal(MegaHubDistrictBuilder.ThirdDeckRoomSlotCount, thirdDeckRooms);
        Assert.True(visited >= MegaHubDistrictBuilder.MaxRoomCountWithThirdDeck);
    }

    [Fact]
    public void Scheme_ThirdDeckWallsHaveNoDuplicatesOrHoles()
    {
        MegaStationPlan plan = Generate(307);
        MegaHubDistrictPlan district = District(plan);
        HubAsBuiltScheme scheme = Scheme(plan, district, out _);

        // Каждый горизонтальный проём (кроме лифта) совпадает с проёмом в стене секции.
        foreach (MegaHubDistrictLink link in district.Links)
        {
            if (link.Kind == MegaHubDistrictLinkKind.Lift)
            {
                continue;
            }

            MegaHubSectionSpec? from = district.FindSection(link.FromId);
            if (from != null)
            {
                AssertOpeningMatches(district, from, link, link.FromSide);
            }

            MegaHubSectionSpec? to = district.FindSection(link.ToId);
            if (to != null)
            {
                AssertOpeningMatches(district, to, link, link.ToSide);
            }
        }

        // Лифт не режет стены площадок: ствол и створки строит отдельная геометрия шахты.
        List<HubPassageSpec> liftPassages = scheme.Passages
            .Where(passage => passage.Kind == HubPassageKind.Lift)
            .ToList();
        Assert.Single(liftPassages);
        Assert.All(liftPassages, passage =>
        {
            Assert.Equal(0.0f, passage.FloorY);
            Assert.True(passage.Width >= HubCapsuleWalk.CapsuleRadiusMeters * 2.0f);
            Assert.True(passage.Height >= HubCapsuleWalk.CapsuleHeightMeters);
        });
        Assert.DoesNotContain(
            district.WallOpenings(MegaHubDistrictBuilder.LiftLobbyUpperSectionId),
            opening => opening.Side == MegaHubPocketSide.North);

        // У каждой секции района остаётся хотя бы одна настоящая стена: «дыр» на все четыре стороны нет.
        foreach (MegaHubSectionSpec section in district.Sections)
        {
            int fullOpenSides = 0;
            foreach (MegaHubPocketSide side in new[]
                     {
                         MegaHubPocketSide.North, MegaHubPocketSide.South,
                         MegaHubPocketSide.West, MegaHubPocketSide.East,
                     })
            {
                if (!district.IsLegacyGateSide(section.SectionId, side) && HasFullSideOpening(district, section, side))
                {
                    fullOpenSides++;
                }
            }

            Assert.True(fullOpenSides < 4, $"{section.SectionId}: секция открыта на все четыре стороны.");
        }

        Assert.Equal(scheme.DoorCount, scheme.Passages.Count(passage =>
            passage.Kind is HubPassageKind.Door or HubPassageKind.Gate));
    }

    [Fact]
    public void Scheme_ThirdDeckIsDeterministic()
    {
        MegaStationPlan plan = Generate(308);
        MegaHubDistrictPlan first = District(plan);
        MegaHubDistrictPlan second = District(plan);
        Assert.Equal(DistrictFingerprint(first), DistrictFingerprint(second));

        MegaHubLayout pockets = MegaHubLayoutBuilder.Build(plan);
        HubAsBuiltScheme firstScheme = HubAsBuiltSchemeBuilder.Build(plan, pockets, first);
        HubAsBuiltScheme secondScheme = HubAsBuiltSchemeBuilder.Build(plan, pockets, second);
        Assert.Equal(SchemeFingerprint(firstScheme), SchemeFingerprint(secondScheme));
        Assert.Equal(3, firstScheme.LevelCount);

        // Соседний сид меняет набор комнат третьего яруса, но план остаётся связным.
        MegaStationPlan otherPlan = Generate(309);
        MegaHubDistrictPlan otherDistrict = District(otherPlan);
        Assert.NotEqual(DistrictFingerprint(first), DistrictFingerprint(otherDistrict));
        HubAsBuiltScheme otherScheme = HubAsBuiltSchemeBuilder.Build(
            otherPlan,
            MegaHubLayoutBuilder.Build(otherPlan),
            otherDistrict);
        Assert.True(otherScheme.IsConnectedFrom(otherScheme.EntryAreaId));
        Assert.Empty(otherScheme.FindInvalidPassages());
    }

    [Fact]
    public void LiftMotion_IsDeterministicAndStopsExactlyAtEveryFloor()
    {
        var lift = new MegaHubLiftMotion(new[] { 0.0f, MegaHubDistrictBuilder.LevelHeightMeters });
        Assert.Equal(2, lift.Stops.Count);
        Assert.True(lift.IsDockedAt(0));
        Assert.False(lift.IsMoving);

        lift.CallTo(1);
        Assert.True(lift.IsMoving);

        const float dt = 1.0f / 60.0f;
        var trace = new List<float>(256);
        int guard = 0;
        while (lift.IsMoving && guard++ < 1000)
        {
            lift.Advance(dt);
            trace.Add(lift.PositionY);
        }

        Assert.Equal(MegaHubDistrictBuilder.LevelHeightMeters, lift.PositionY, 5);
        Assert.True(lift.IsDockedAt(1));
        Assert.False(lift.IsMoving);
        Assert.Equal(1, lift.CurrentStop);
        for (int i = 1; i < trace.Count; i++)
        {
            Assert.True(trace[i] >= trace[i - 1], "кабина не должна дёргаться вниз по дороге наверх");
        }

        // Тот же порядок вызовов и шагов — та же высота на каждом кадре (детерминизм).
        var repeat = new MegaHubLiftMotion(new[] { 0.0f, MegaHubDistrictBuilder.LevelHeightMeters });
        repeat.CallTo(1);
        for (int i = 0; i < trace.Count; i++)
        {
            repeat.Advance(dt);
            Assert.Equal(trace[i], repeat.PositionY);
        }

        lift.CallTo(0);
        guard = 0;
        while (lift.IsMoving && guard++ < 1000)
        {
            lift.Advance(dt);
        }

        Assert.Equal(0.0f, lift.PositionY);
        Assert.True(lift.IsDockedAt(0));

        lift.CallTo(1);
        lift.Reset();
        Assert.Equal(0.0f, lift.PositionY);
        Assert.False(lift.IsMoving);
    }

    [Fact]
    public void LiftMotion_RejectsBrokenStopsAndCalls()
    {
        Assert.Throws<ArgumentNullException>(() => new MegaHubLiftMotion(null!));
        Assert.Throws<ArgumentException>(() => new MegaHubLiftMotion(Array.Empty<float>()));
        Assert.Throws<ArgumentException>(() => new MegaHubLiftMotion(new[] { 3.6f, 0.0f }));
        Assert.Throws<ArgumentException>(() => new MegaHubLiftMotion(new[] { 0.0f, 3.6f }, 0.0f));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MegaHubLiftMotion(new[] { 0.0f, 3.6f }, 1.0f, 5));

        var lift = new MegaHubLiftMotion(new[] { 0.0f, 3.6f });
        Assert.Throws<ArgumentOutOfRangeException>(() => lift.CallTo(9));
        Assert.Throws<ArgumentOutOfRangeException>(() => lift.CallTo(-1));

        // Отрицательный шаг времени и NaN не двигают кабину.
        lift.CallTo(1);
        lift.Advance(-1.0f);
        lift.Advance(float.NaN);
        Assert.Equal(0.0f, lift.PositionY);
    }

    [Fact]
    public void DeckLod_UsesDistanceThresholdsAndDeckSeparation()
    {
        MegaHubLodState near = MegaHubDeckLod.Evaluate(1.0f, 1.0f, 0, 0.0f, 0.0f, 0);
        Assert.Equal(MegaHubLodLevel.Full, near.Level);
        Assert.True(near.ShowDecor);
        Assert.True(near.ShowLabels);
        Assert.True(near.ShowLamps);
        Assert.Equal(MathF.Sqrt(2.0f), near.DistanceMeters, 4);

        MegaHubLodState mid = MegaHubDeckLod.Evaluate(
            MegaHubDeckLod.FullDetailRadiusMeters + 2.0f, 0.0f, 0, 0.0f, 0.0f, 0);
        Assert.Equal(MegaHubLodLevel.Reduced, mid.Level);
        Assert.True(mid.ShowDecor);
        Assert.False(mid.ShowLabels);
        Assert.False(mid.ShowLamps);

        MegaHubLodState far = MegaHubDeckLod.Evaluate(
            MegaHubDeckLod.ReducedDetailRadiusMeters + 5.0f, 0.0f, 0, 0.0f, 0.0f, 0);
        Assert.Equal(MegaHubLodLevel.Minimal, far.Level);
        Assert.False(far.ShowDecor);

        // Ярусы разнесены по высоте: комната на третьей палубе под игроком считается дальше.
        MegaHubLodState samePlan = MegaHubDeckLod.Evaluate(17.5f, 0.0f, 2, 0.0f, 0.0f, 0);
        Assert.Equal(MegaHubLodLevel.Reduced, samePlan.Level);
        float deckDelta = 2.0f * MegaHubDeckLod.DeckHeightMeters;
        Assert.Equal(MathF.Sqrt((17.5f * 17.5f) + (deckDelta * deckDelta)), samePlan.DistanceMeters, 3);

        // Одинаковые входы — одинаковый ответ.
        MegaHubLodState repeat = MegaHubDeckLod.Evaluate(17.5f, 0.0f, 2, 0.0f, 0.0f, 0);
        Assert.Equal(samePlan, repeat);
    }

    [Fact]
    public void Hub_SceneBuildsThirdDeckTransitAndLod()
    {
        string districtSource = ReadSource("src/Gameplay/Station/StationHubView.District.cs");
        Assert.Contains("EnableThirdDeck = true", districtSource, StringComparison.Ordinal);
        Assert.Contains("BuildMegaHubTransit(district)", districtSource, StringComparison.Ordinal);
        Assert.Contains("BuildDistrictStairs(", districtSource, StringComparison.Ordinal);
        Assert.Contains("AddInclinedCollider(", districtSource, StringComparison.Ordinal);

        string transitSource = ReadSource("src/Gameplay/Station/StationHubView.Transit.cs");
        Assert.Contains("new MegaHubLiftMotion(", transitSource, StringComparison.Ordinal);
        Assert.Contains("AnimatableBody3D", transitSource, StringComparison.Ordinal);
        Assert.Contains("SyncToPhysics = true", transitSource, StringComparison.Ordinal);
        Assert.Contains("MegaHubDeckLod.Evaluate(", transitSource, StringComparison.Ordinal);
        Assert.Contains("HubInteractableKind.LiftCall", transitSource, StringComparison.Ordinal);
        Assert.Contains("MegaLiftInteractablePrefix", transitSource, StringComparison.Ordinal);

        string playerSource = ReadSource("src/Gameplay/Station/StationHubView.Player.cs");
        Assert.Contains("AdvanceHubTransit(", playerSource, StringComparison.Ordinal);

        string interactableSource = ReadSource("src/Gameplay/Station/HubInteractable.cs");
        Assert.Contains("LiftCall", interactableSource, StringComparison.Ordinal);

        // Новые файлы не тянут запрещённые источники случайности в игровую логику.
        Assert.DoesNotContain("DateTime.Now", transitSource, StringComparison.Ordinal);
        Assert.DoesNotContain("Guid.NewGuid", transitSource, StringComparison.Ordinal);
    }

    private static string SchemeFingerprint(HubAsBuiltScheme scheme)
    {
        var sb = new StringBuilder(16384);
        sb.Append(scheme.LevelCount).Append('|').Append(scheme.EntryAreaId).Append('\n');
        foreach (HubAreaSpec area in scheme.Areas)
        {
            sb.Append(area.AreaId).Append('|').Append(area.Kind).Append('|').Append(area.Level).Append('|')
                .Append(area.FloorY).Append('|').Append(area.Rect.MinX).Append(',').Append(area.Rect.MaxX)
                .Append(',').Append(area.Rect.MinZ).Append(',').Append(area.Rect.MaxZ).Append('\n');
        }

        foreach (HubPassageSpec passage in scheme.Passages)
        {
            sb.Append(passage.PassageId).Append('|').Append(passage.FromAreaId).Append('|')
                .Append(passage.ToAreaId).Append('|').Append(passage.Kind).Append('|')
                .Append(passage.CenterX).Append(',').Append(passage.CenterZ).Append('|')
                .Append(passage.Width).Append('|').Append(passage.Height).Append('|').Append(passage.FloorY)
                .Append('\n');
        }

        return sb.ToString();
    }

    private static void AssertOpeningMatches(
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
    }

    private static bool HasFullSideOpening(
        MegaHubDistrictPlan district,
        MegaHubSectionSpec section,
        MegaHubPocketSide side)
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

    private static string ReadSource(string relativePath)
    {
        string repoRoot = FindRepoRoot();
        string path = Path.Combine(repoRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
        Assert.True(File.Exists(path), "Не найден файл: " + path);
        return File.ReadAllText(path);
    }

    private static string FindRepoRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "DarkSpace.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Не найден корень репозитория от " + AppContext.BaseDirectory);
    }
}